using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Fases do ciclo mecânico natural do Vagão da Mina Planetária:
    /// 1) EnterEmpty: Entra vazio pelos trilhos para dentro da galeria escura da montanha
    /// 2) MiningInside: Aguarda brevemente lá dentro enquanto os mineradores carregam (com vibração da montanha e giro do exaustor)
    /// 3) ExitFull: Sai cheio de minério e cristais brilhantes até a estação de basculamento frontal
    /// 4) RollAndDump: Inclina/rola lateralmente (+68°) sobre a calha e despeja a carga no chão
    /// 5) ResetToIdle: Desvira a caçamba vazia (e acrescenta +1 unidade `ore_pile_unit` na pilha piramidal ao lado!)
    /// </summary>
    public enum MineCartCyclePhase
    {
        EnterEmpty = 0,
        MiningInside = 1,
        ExitFull = 2,
        RollAndDump = 3,
        ResetToIdle = 4
    }

    /// <summary>
    /// Controlador de movimento mecânico natural de TODOS os prédios da Base e Fontes de Recursos,
    /// mais a lógica de empilhamento piramidal 3D da Pilha de Minério (`ore_pile_unit`):
    /// - Mina Planetária (`planetary_mine`): ciclo completo do carrinho entrando vazio -> saindo cheio ->
    ///   rolando/tombando -> jogando um bloco `ore_pile_unit` que faz a pilha crescer camada por camada!
    ///   Além disso, gira continuamente a turbina de exaustão e a roldana do guindaste.
    /// - Base Hub (`base_hub`): rotação suave de varredura do prato de radar + pulsação harmônica do núcleo de quartzo/plasma.
    /// - Celeiro Cósmico (`barn_building`): respiração/oscilação suave do reator criogênico e cristais aquecedores.
    /// - Prédio do Hangar das Naves (`starship_pad`): levitação/idle de manutenção da nave estacionada + giro do radar da torre de controle.
    /// - Fábrica de Naves (`starship_factory` / `barracks_factory`): rotação do anel magnético de montagem (`Factory_DynamicAssemblyRing`),
    ///   articulação dos 2 braços robóticos de solda a laser (`Factory_DynamicWelderArm_Left/Right`) e flutuação do chassi da nave em construção.
    /// - Fontes dos 2 Recursos (`resource_source_metals` & `resource_source_organics`): giro e pulsação vertical do cabeçote extrator a laser
    ///   e do núcleo bio-orgânico flutuante.
    /// </summary>
    public class BaseBuildingMotionAndPileController : MonoBehaviour
    {
        public const int MaxStackedOreUnits = 14; // Pirâmide 3x3 (9 na base) + 2x2 (4 no meio) + 1 no topo = 14 blocos!
        public const float FullMineCycleDurationSeconds = 6.0f;

        public string BuildingId;
        public bool IsActiveMiningOrProducing = true;

        public MineCartCyclePhase CurrentCartPhase { get; private set; } = MineCartCyclePhase.EnterEmpty;
        public int CurrentStackedOreCount { get; private set; }
        public int CompletedDumpCycles { get; private set; }

        private float _cycleTimer;
        private Transform _cartBody;
        private Transform _cartOreLoad;
        private Transform _exhaustFan;
        private Transform _cranePulley;

        private Transform _factoryRing;
        private Transform _welderLeft;
        private Transform _welderRight;
        private Transform _prototypeShip;

        private Transform _dynamicHeadOrCore;
        private Vector3 _nativeCoreScale = Vector3.one;
        private Transform _capturedScaleTarget;
        private Transform _orePileRoot;
        private GameObject _oreUnitPrefab;
        private readonly List<Transform> _spawnedOreUnits = new List<Transform>();

        // Posições pré-calculadas da Pirâmide de Empilhamento (Base 3x3 = 9, Meio 2x2 = 4, Topo = 1 -> 14 unidades!)
        private static readonly Vector3[] PyramidStackOffsets = BuildPyramidStackOffsets();

        private static Vector3[] BuildPyramidStackOffsets()
        {
            var list = new List<Vector3>(MaxStackedOreUnits);
            // Camada 1 (Chão, Y=0.0m): grade 3x3 (9 blocos)
            for (int iz = -1; iz <= 1; iz++)
            {
                for (int ix = -1; ix <= 1; ix++)
                {
                    list.Add(new Vector3(ix * 0.25f, 0.00f, iz * 0.24f));
                }
            }
            // Camada 2 (Meio, Y=0.18m): grade 2x2 (4 blocos apoiados nos vãos da base!)
            float[] halfOffsets = { -0.13f, 0.13f };
            for (int iz = 0; iz < 2; iz++)
            {
                for (int ix = 0; ix < 2; ix++)
                {
                    list.Add(new Vector3(halfOffsets[ix], 0.18f, halfOffsets[iz]));
                }
            }
            // Camada 3 (Ápice da Pirâmide, Y=0.36m): 1 bloco no topo!
            list.Add(new Vector3(0.0f, 0.36f, 0.0f));
            return list.ToArray();
        }

        public static Vector3 GetStackSlotLocalOffset(int stackIndex)
        {
            int clamped = Mathf.Clamp(stackIndex, 0, PyramidStackOffsets.Length - 1);
            return PyramidStackOffsets[clamped];
        }

        /// <summary>
        /// Calcula o estado exato do vagão da mina (posição no trilho Z, ângulo de rolagem de despejo,
        /// se a caçamba está carregada e quantos ciclos completos já despejaram na pilha) para um tempo t.
        /// Método puro testável diretamente em EditMode!
        /// </summary>
        public static void EvaluateMineCartCycle(
            float elapsedSeconds,
            out MineCartCyclePhase phase,
            out float localRailOffset,
            out float dumpRollAngleDegrees,
            out bool isCartLoadedWithOre,
            out int completedDumps)
        {
            if (elapsedSeconds < 0f) elapsedSeconds = 0f;
            completedDumps = Mathf.FloorToInt(elapsedSeconds / FullMineCycleDurationSeconds);
            float t = (elapsedSeconds % FullMineCycleDurationSeconds) / FullMineCycleDurationSeconds; // 0..1

            // Trilho vai da boca frontal/estação de despejo (0.0m relativo ao pivô do vagão) até o fundo da caverna (+0.98m para dentro!)
            if (t < 0.25f)
            {
                // Fase 1 (0.00..0.25): Carrinho entra VAZIO para dentro da mina
                phase = MineCartCyclePhase.EnterEmpty;
                float u = Mathf.SmoothStep(0f, 1f, t / 0.25f);
                localRailOffset = Mathf.Lerp(0.0f, 0.96f, u);
                dumpRollAngleDegrees = 0f;
                isCartLoadedWithOre = false;
            }
            else if (t < 0.42f)
            {
                // Fase 2 (0.25..0.42): Carregando lá dentro da galeria
                phase = MineCartCyclePhase.MiningInside;
                localRailOffset = 0.96f;
                dumpRollAngleDegrees = 0f;
                isCartLoadedWithOre = (t >= 0.34f);
            }
            else if (t < 0.72f)
            {
                // Fase 3 (0.42..0.72): Carrinho sai CHEIO de minério e cristais até a frente
                phase = MineCartCyclePhase.ExitFull;
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.42f) / 0.30f);
                localRailOffset = Mathf.Lerp(0.96f, 0.0f, u);
                dumpRollAngleDegrees = 0f;
                isCartLoadedWithOre = true;
            }
            else if (t < 0.88f)
            {
                // Fase 4 (0.72..0.88): Carrinho ROLA / BASCULA lateralmente (+68 graus) jogando o minério no chão!
                phase = MineCartCyclePhase.RollAndDump;
                localRailOffset = 0.0f;
                float u = Mathf.Sin(((t - 0.72f) / 0.16f) * Mathf.PI * 0.5f);
                dumpRollAngleDegrees = Mathf.Lerp(0f, 68f, u);
                // No auge da tombada (u > 0.75), a carga sai do vagão e vira +1 unidade na pilha do chão!
                isCartLoadedWithOre = (u < 0.75f);
            }
            else
            {
                // Fase 5 (0.88..1.00): Desvira a caçamba vazia de volta para os trilhos
                phase = MineCartCyclePhase.ResetToIdle;
                localRailOffset = 0.0f;
                float u = (t - 0.88f) / 0.12f;
                dumpRollAngleDegrees = Mathf.Lerp(68f, 0f, u);
                isCartLoadedWithOre = false;
            }
        }

        private static readonly Dictionary<string, int> _persistedOrePileByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public string PersistenceKey = string.Empty;

        public static void ClearPersistedPiles() => _persistedOrePileByKey.Clear();

        public void SetPersistenceKey(string key)
        {
            PersistenceKey = string.IsNullOrWhiteSpace(key) ? string.Empty : key.Trim();
            if (!string.IsNullOrWhiteSpace(PersistenceKey) && IsMineBuilding && _orePileRoot != null)
            {
                if (_persistedOrePileByKey.TryGetValue(PersistenceKey, out int savedCount) && savedCount > 0)
                    SetOrePileCount(savedCount);
            }
        }

        private bool IsMineBuilding => _cartBody != null || string.Equals(BuildingId, "planetary_mine", StringComparison.OrdinalIgnoreCase);

        private void Awake()
        {
            BindSubMeshes();
        }

        public void BindSubMeshes()
        {
            _cartBody = FindChildContains(transform, "Mine_DynamicCart_Body");
            _cartOreLoad = FindChildContains(transform, "Mine_DynamicCart_OreLoad");
            _exhaustFan = FindChildContains(transform, "Mine_DynamicExhaustFan");
            _cranePulley = FindChildContains(transform, "Mine_DynamicCranePulley");

            _factoryRing = FindChildContains(transform, "Factory_DynamicAssemblyRing");
            _welderLeft = FindChildContains(transform, "Factory_DynamicWelderArm_Left");
            _welderRight = FindChildContains(transform, "Factory_DynamicWelderArm_Right");
            _prototypeShip = FindChildContains(transform, "Factory_DynamicPrototypeShip");

            _dynamicHeadOrCore = FindChildContains(transform, "DynamicExtractorHead")
                              ?? FindChildContains(transform, "DynamicBioCore")
                              ?? FindChildContains(transform, "QuartzAndPlasmaCore")
                              ?? FindChildContains(transform, "HoloTrimAndCrystals");
            if (_dynamicHeadOrCore != null && _capturedScaleTarget != _dynamicHeadOrCore)
            {
                _nativeCoreScale = _dynamicHeadOrCore.localScale;
                _capturedScaleTarget = _dynamicHeadOrCore;
            }

            // Cria OrePileStackRoot SOMENTE na Mina Planetária (evita poluir outros prédios/rochas!)
            if (IsMineBuilding)
            {
                if (_orePileRoot == null)
                {
                    var pileGo = new GameObject("OrePileStackRoot");
                    _orePileRoot = pileGo.transform;
                    _orePileRoot.SetParent(transform, false);
                    _orePileRoot.localPosition = new Vector3(0.78f, 0.02f, -1.05f);
                }

                if (_oreUnitPrefab == null)
                {
                    _oreUnitPrefab = Resources.Load<GameObject>("Models/Props/ore_pile_unit")
                                  ?? Resources.Load<GameObject>("Models/ore_pile_unit");
                }

                // Restaura a pilha persistida somente quando PersistenceKey foi explicitamente definida
                if (!string.IsNullOrWhiteSpace(PersistenceKey)
                    && _persistedOrePileByKey.TryGetValue(PersistenceKey, out int savedCount)
                    && savedCount > 0)
                    SetOrePileCount(savedCount);
            }
        }

        /// <summary>Chamado quando um bot coletor Warcraft recolhe 1 carga da pilha da mina para levar ao QG.</summary>
        public bool ConsumeOneOreUnit()
        {
            if (!IsMineBuilding || CurrentStackedOreCount <= 0) return false;
            SetOrePileCount(CurrentStackedOreCount - 1);
            return true;
        }

        private static Transform FindChildContains(Transform root, string token)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return t;
            }
            return null;
        }

        private void Update()
        {
            StepMotion(Time.deltaTime);
        }

        public void StepMotion(float dt)
        {
            if (!IsActiveMiningOrProducing || dt <= 0f) return;
            _cycleTimer += dt;

            // 1. MINA PLANETÁRIA: Ciclo do Vagão + Roldana + Exaustor + Crescimento da Pilha de Minério!
            if (IsMineBuilding)
            {
                EvaluateMineCartCycle(
                    _cycleTimer,
                    out var phase,
                    out float railOff,
                    out float rollDeg,
                    out bool loaded,
                    out int dumps);

                CurrentCartPhase = phase;

                // Incrementa +1 bloco na pirâmide a cada novo ciclo de despejo concluído (sem resetar se um coletor retirou blocos)
                if (dumps > CompletedDumpCycles)
                {
                    int deltaDumps = dumps - CompletedDumpCycles;
                    CompletedDumpCycles = dumps;
                    SetOrePileCount(Mathf.Min(MaxStackedOreUnits, CurrentStackedOreCount + deltaDumps));
                }

                if (_cartBody != null)
                {
                    _cartBody.localPosition = new Vector3(0f, 0.06f, -1.06f + railOff);
                    _cartBody.localRotation = Quaternion.Euler(0f, 0f, -rollDeg);
                }
                if (_cartOreLoad != null)
                {
                    _cartOreLoad.gameObject.SetActive(loaded);
                }
                if (_exhaustFan != null)
                {
                    _exhaustFan.Rotate(Vector3.up, 240f * dt, Space.Self);
                }
                if (_cranePulley != null)
                {
                    float pulleySpeed = (phase == MineCartCyclePhase.EnterEmpty) ? -180f : (phase == MineCartCyclePhase.ExitFull ? 180f : 0f);
                    _cranePulley.Rotate(Vector3.right, pulleySpeed * dt, Space.Self);
                }
            }

            // 2. FÁBRICA DE NAVES / ESTALEIRO: Anel Magnético + 2 Braços Soldadores + Protótipo Levitando
            if (_factoryRing != null)
                _factoryRing.Rotate(Vector3.forward, 65f * dt, Space.Self);

            if (_welderLeft != null)
                _welderLeft.localRotation = Quaternion.Euler(Mathf.Sin(_cycleTimer * 3.2f) * 18f, 0f, Mathf.Cos(_cycleTimer * 2.4f) * 14f);

            if (_welderRight != null)
                _welderRight.localRotation = Quaternion.Euler(-Mathf.Sin(_cycleTimer * 3.2f) * 18f, 0f, -Mathf.Cos(_cycleTimer * 2.4f) * 14f);

            if (_prototypeShip != null)
                _prototypeShip.localPosition = new Vector3(0f, 0.76f + Mathf.Sin(_cycleTimer * 2.0f) * 0.05f, -0.15f);

            // 3. FONTES DE RECURSOS, BASE HUB, CELEIRO & HANGAR: Movimento Harmônico Natural
            if (_dynamicHeadOrCore != null)
            {
                _dynamicHeadOrCore.Rotate(Vector3.up, 48f * dt, Space.Self);
                float pulse = 1.0f + Mathf.Sin(_cycleTimer * 2.8f) * 0.04f;
                _dynamicHeadOrCore.localScale = _nativeCoreScale * pulse;
            }
        }

        public void SetOrePileCount(int count)
        {
            if (_orePileRoot == null) return;
            int target = Mathf.Clamp(count, 0, MaxStackedOreUnits);
            while (_spawnedOreUnits.Count < target)
            {
                if (_oreUnitPrefab == null)
                    break;

                int idx = _spawnedOreUnits.Count;
                Vector3 localPos = GetStackSlotLocalOffset(idx);
                Quaternion localRot = Quaternion.Euler(0f, (idx * 67f) % 360f, 0f);

                GameObject unitGo = Instantiate(_oreUnitPrefab, _orePileRoot);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(unitGo, "ore_pile_unit");
                unitGo.name = $"OrePileUnit_{idx + 1}";
                unitGo.transform.localPosition = localPos;
                unitGo.transform.localRotation = localRot;
                _spawnedOreUnits.Add(unitGo.transform);
            }

            for (int i = 0; i < _spawnedOreUnits.Count; i++)
            {
                if (_spawnedOreUnits[i] != null)
                    _spawnedOreUnits[i].gameObject.SetActive(i < target);
            }

            CurrentStackedOreCount = target;
            if (!string.IsNullOrWhiteSpace(PersistenceKey))
                _persistedOrePileByKey[PersistenceKey] = target;
        }
    }
}
