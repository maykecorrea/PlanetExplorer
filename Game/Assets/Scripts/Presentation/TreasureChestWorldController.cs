using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador 3D Plug & Play dos Baús do Tesouro no mapa:
    /// - Baú Comum (fechadinho · 1x): `Resources/Models/Props/treasure_chest_anu.fbx`
    /// - Super Baú do Tesouro (3x · drop 100% Chefe / 1% General): `Resources/Models/Props/super_treasure_chest_anu.fbx`
    /// - Cada baú possui BoxCollider clicável + TreasureChestInteractable3D (balanço lateral + brilho + partículas)
    ///   e dispara automaticamente a abertura da Tela de Loot do Baú no clímax do brilho!
    /// </summary>
    public sealed class TreasureChestWorldController : MonoBehaviour
    {
        public static readonly string[] CustomChestResourcePaths =
        {
            "Models/Props/treasure_chest_anu",
            "Models/KharDun/treasure_chest_anu",
            "Models/Stage01Props/treasure_chest_anu",
            "Models/Chapter01/treasure_chest_anu"
        };

        public static readonly string[] SuperChestResourcePaths =
        {
            "Models/Props/super_treasure_chest_anu",
            "Models/KharDun/super_treasure_chest_anu"
        };

        public static readonly string[] OpenChestResourcePaths =
        {
            "Models/Props/" + TreasureChestCatalog.CommonOpenChestModelName,
            "Models/KharDun/" + TreasureChestCatalog.CommonOpenChestModelName
        };

        /// <summary>Baú comum articulado (fechado + tampa com dobradiça): o "aberto" é o MESMO baú.</summary>
        public static readonly string[] HingedChestResourcePaths =
        {
            "Models/Props/" + TreasureChestModelFit.CommonHingedChestModelName
        };

        public const float RetiringChestCleanupDelaySeconds = 4.5f;

        private readonly struct RetiringChestEntry
        {
            public readonly GameObject GameObject;
            public readonly float DestroyAtUnscaledTime;

            public RetiringChestEntry(GameObject gameObject, float destroyAtUnscaledTime)
            {
                GameObject = gameObject;
                DestroyAtUnscaledTime = destroyAtUnscaledTime;
            }
        }

        private Transform _root;
        private string _activePlanetId = "";
        private readonly Dictionary<string, GameObject> _chestObjects = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TreasureChestInteractable3D> _interactables = new Dictionary<string, TreasureChestInteractable3D>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, RetiringChestEntry> _retiringChests = new Dictionary<string, RetiringChestEntry>(StringComparer.OrdinalIgnoreCase);
        private List<string> _expiredRetiringIds;

        public void EnsureRoot(Transform parent)
        {
            if (_root == null)
            {
                var existing = parent != null ? parent.Find("TreasureChestsRoot") : null;
                _root = existing != null ? existing : new GameObject("TreasureChestsRoot").transform;
                if (parent != null && _root.parent != parent)
                    _root.SetParent(parent, false);
            }
        }

        public TreasureChestInteractable3D GetInteractable(string chestId)
        {
            if (string.IsNullOrWhiteSpace(chestId)) return null;
            return _interactables.TryGetValue(chestId, out var it) ? it : null;
        }

        public IEnumerable<TreasureChestInteractable3D> GetActiveInteractables() => _interactables.Values;

        /// <summary>
        /// Inicia a animação de balançar para os lados + explodir brilho no baú 3D indicado;
        /// se o baú não existir em cena, invoca onClimax imediatamente como fallback seguro.
        /// </summary>
        public bool IsAnyChestOpeningAnimationPlaying()
        {
            foreach (var kv in _interactables)
            {
                if (kv.Value != null && kv.Value.IsOpeningAnimationPlaying)
                    return true;
            }
            return false;
        }

        public bool TryStartChestOpenAnimation(string chestId, Action onClimax)
        {
            if (IsAnyChestOpeningAnimationPlaying())
                return false;
            if (_interactables.TryGetValue(chestId, out var interactable) && interactable != null)
            {
                return interactable.TriggerShakeAndGlowOpen(onClimax);
            }
            onClimax?.Invoke();
            return true;
        }

        public void SyncWithSession(GameSession session, bool visible)
            => SyncWithSession(session, visible, planetIdOverride: null, includeStaticPlanetChests: true, groundYSampler: null, playSkyDropOnNewDynamic: false);

        public void SyncWithSession(
            GameSession session,
            bool visible,
            string planetIdOverride,
            bool includeStaticPlanetChests = true,
            Func<Vector3, float, float> groundYSampler = null,
            bool playSkyDropOnNewDynamic = false)
        {
            EnsureRoot(transform);
            if (!visible || session == null)
            {
                if (_root != null) _root.gameObject.SetActive(false);
                return;
            }

            _root.gameObject.SetActive(true);
            string planetId = !string.IsNullOrWhiteSpace(planetIdOverride)
                ? planetIdOverride
                : (session.IsInChapter01KharDun
                    ? "planet_khardun"
                    : (session.ActivePlanet != null ? session.ActivePlanet.PlanetId : "planet_terra_verde"));

            if (!string.Equals(_activePlanetId, planetId, StringComparison.OrdinalIgnoreCase))
            {
                if (includeStaticPlanetChests)
                    RebuildStaticChestsForPlanet(planetId, groundYSampler);
                else
                    ClearAllChests();
                _activePlanetId = planetId;
            }

            // 1) Atualiza estado Aberto / Fechado dos baús fixos do planeta (apenas quando este controlador é dono deles)
            var staticChests = includeStaticPlanetChests
                ? TreasureChestCatalog.GetChestsForPlanet(planetId)
                : new List<TreasureChestWorldNode>();
            for (int i = 0; i < staticChests.Count; i++)
            {
                var c = staticChests[i];
                bool opened = session.TreasureChests != null && session.TreasureChests.IsOpened(c.ChestId);
                if (_interactables.TryGetValue(c.ChestId, out var inter) && inter != null)
                {
                    if (!opened && inter.IsOpened && !inter.IsOpeningAnimationPlaying)
                        inter.RevertFailedOpen();
                    else
                        inter.SetOpenedVisual(opened);
                }
            }

            // 2) Sincroniza Super Baús dinâmicos dropados por Chefes (100%) e Generais (1%)!
            var dynamicChests = session.TreasureChests != null
                ? session.TreasureChests.GetPendingDynamicChestsForPlanet(planetId)
                : null;

            var activeDynamicIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (dynamicChests != null)
            {
                GameObject superPrefab = LoadSuperChestPrefab();
                GameObject commonPrefab = LoadCustomChestPrefab();
                for (int i = 0; i < dynamicChests.Count; i++)
                {
                    var node = dynamicChests[i];
                    if (node == null || string.IsNullOrWhiteSpace(node.ChestId)) continue;
                    activeDynamicIds.Add(node.ChestId);
                    if (!_chestObjects.ContainsKey(node.ChestId))
                    {
                        if (_retiringChests.TryGetValue(node.ChestId, out var oldRetiring))
                        {
                            DestroyChestObject(oldRetiring.GameObject);
                            _retiringChests.Remove(node.ChestId);
                        }
                        var spawned = SpawnChestInstance(node, node.Kind == TreasureChestKind.Super ? superPrefab : commonPrefab, i, groundYSampler);
                        if (playSkyDropOnNewDynamic && spawned != null && node.IsDynamicDrop && node.Kind == TreasureChestKind.Super)
                            spawned.TriggerSkyDropArrival();
                    }
                    else if (_interactables.TryGetValue(node.ChestId, out var existingInter)
                             && existingInter != null
                             && existingInter.IsOpened
                             && !existingInter.IsOpeningAnimationPlaying)
                    {
                        // Backend manteve o baú dinâmico pendente (ex.: TryOpenTreasureChest retornou !res.Ok).
                        existingInter.RevertFailedOpen();
                    }
                }
            }

            // Remove baús dinâmicos já coletados (após terminarem a animação de abertura)
            var toRemove = new List<string>();
            foreach (var kv in _interactables)
            {
                var inter = kv.Value;
                if (inter == null) { toRemove.Add(kv.Key); continue; }
                bool isStatic = false;
                for (int s = 0; s < staticChests.Count; s++)
                {
                    if (string.Equals(staticChests[s].ChestId, kv.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        isStatic = true;
                        break;
                    }
                }
                if (!isStatic && !activeDynamicIds.Contains(kv.Key) && !inter.IsOpeningAnimationPlaying)
                {
                    toRemove.Add(kv.Key);
                }
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                string id = toRemove[i];
                _interactables.TryGetValue(id, out var inter);
                _chestObjects.TryGetValue(id, out var go);
                _interactables.Remove(id);
                _chestObjects.Remove(id);

                if (go == null) continue;

                // Se acabou de abrir (clímax concluído), adia a destruição para que tampa articulada e névoa dourada renderizem;
                // remove do dicionário e desabilita colisores imediatamente para bloquear nova interação e prompt [F].
                if (!_retiringChests.ContainsKey(id) && inter != null && inter.IsOpened)
                {
                    float now = Time.unscaledTime;
                    float destroyAt = inter.OpenedTimestamp >= 0f
                        ? inter.OpenedTimestamp + RetiringChestCleanupDelaySeconds
                        : now + RetiringChestCleanupDelaySeconds;
                    if (destroyAt > now)
                    {
                        DisableChestColliders(go);
                        _retiringChests[id] = new RetiringChestEntry(go, destroyAt);
                        continue;
                    }
                }

                DestroyChestObject(go);
            }
        }

        private void Update()
        {
            if (_retiringChests.Count == 0) return;
            float now = Time.unscaledTime;
            if (_expiredRetiringIds == null) _expiredRetiringIds = new List<string>();
            else _expiredRetiringIds.Clear();

            foreach (var kv in _retiringChests)
            {
                if (kv.Value.GameObject == null || now >= kv.Value.DestroyAtUnscaledTime)
                    _expiredRetiringIds.Add(kv.Key);
            }

            for (int i = 0; i < _expiredRetiringIds.Count; i++)
            {
                string id = _expiredRetiringIds[i];
                if (_retiringChests.TryGetValue(id, out var entry))
                {
                    DestroyChestObject(entry.GameObject);
                    _retiringChests.Remove(id);
                }
            }
        }

        private void OnDestroy()
        {
            ClearAllChests(fromOnDestroy: true);
        }

        private void ClearAllChests(bool fromOnDestroy = false)
        {
            foreach (var kv in _chestObjects)
            {
                DestroyChestObject(kv.Value, fromOnDestroy);
            }
            _chestObjects.Clear();
            _interactables.Clear();

            foreach (var kv in _retiringChests)
            {
                DestroyChestObject(kv.Value.GameObject, fromOnDestroy);
            }
            _retiringChests.Clear();
        }

        private void DestroyChestObject(GameObject go, bool fromOnDestroy = false)
        {
            if (go == null) return;
            if (Application.isPlaying)
                Destroy(go);
            else if (!fromOnDestroy || !go.transform.IsChildOf(transform))
                DestroyImmediate(go);
        }

        private static void DisableChestColliders(GameObject go)
        {
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }
        }

        private void RebuildStaticChestsForPlanet(string planetId, Func<Vector3, float, float> groundYSampler = null)
        {
            ClearAllChests();

            GameObject commonPrefab = LoadCustomChestPrefab();
            GameObject superPrefab = LoadSuperChestPrefab();
            var chests = TreasureChestCatalog.GetChestsForPlanet(planetId);

            for (int i = 0; i < chests.Count; i++)
            {
                var node = chests[i];
                var prefab = node.Kind == TreasureChestKind.Super ? superPrefab : commonPrefab;
                SpawnChestInstance(node, prefab, i, groundYSampler);
            }
        }

        private TreasureChestInteractable3D SpawnChestInstance(
            TreasureChestWorldNode node,
            GameObject prefab,
            int index,
            Func<Vector3, float, float> groundYSampler = null)
        {
            bool isSuper = node.Kind == TreasureChestKind.Super;
            var go = new GameObject(isSuper ? $"SuperTreasureChest_{node.ChestId}" : $"TreasureChest_{node.ChestId}");
            go.transform.SetParent(_root, false);
            float spawnY = groundYSampler != null
                ? groundYSampler(new Vector3(node.WorldX, node.WorldY, node.WorldZ), node.WorldY)
                : node.WorldY;
            go.transform.position = new Vector3(node.WorldX, spawnY, node.WorldZ);
            _ = index;
            go.transform.rotation = Quaternion.Euler(0f, TreasureChestApproachFacing.DefaultCameraFacingYawDegrees, 0f);

            // Pivot filho exclusivo para o balanço lateral (esquerda ↔ direita) não interferir na posição base
            var visualPivot = new GameObject("ChestVisualPivot").transform;
            visualPivot.SetParent(go.transform, false);
            visualPivot.localPosition = Vector3.zero;
            visualPivot.localRotation = Quaternion.identity;

            Transform proceduralLid = null;
            Transform closedMesh = null;
            if (prefab != null)
            {
                var inst = Instantiate(prefab, visualPivot);
                inst.name = isSuper ? "SuperChestMesh" : "CommonChestMesh";
                inst.transform.localPosition = Vector3.zero;
                // Preserva a rotação intrínseca do prefab FBX (ex.: super_treasure_chest_anu traz -90° em X no root
                // para ficar em pé; zerar para Quaternion.identity tombava o baú de lado e enterrava metade no chão!).
                inst.transform.localRotation = Quaternion.Euler(0f, TreasureChestApproachFacing.ModelFrontYawOffsetDegrees, 0f)
                    * prefab.transform.localRotation;
                TreasureChestModelFit.ApplyUniformWorldScale(inst.transform, TreasureChestModelFit.WorldScaleFor(node.Kind));
                TreasureChestModelFit.SeatModelBaseOnFloor(inst.transform, visualPivot);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(
                    inst,
                    isSuper ? "super_treasure_chest_anu" : TreasureChestCatalog.CommonClosedChestModelName);
                closedMesh = inst.transform;
            }
            else
            {
                proceduralLid = BuildProceduralFallbackChest(visualPivot, isSuper);
            }

            Transform openMesh = null;
            if (!isSuper && TreasureChestCatalog.HasDedicatedOpenWorldModel(node.Kind))
            {
                openMesh = AttachOpenChestModel(visualPivot, closedMesh);
            }

            // Collider clicável generoso para o jogador clicar com o mouse facilmente!
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, isSuper ? 0.72f : 0.56f, 0f);
            col.size = isSuper ? new Vector3(1.65f, 1.55f, 1.40f) : new Vector3(1.35f, 1.18f, 1.05f);
            // Colisor do tamanho real do baú (fechado == aberto); os valores acima ficam só p/ o fallback procedural.
            if (closedMesh != null)
                TreasureChestModelFit.FitBoxCollider(col, closedMesh);

            // Luz convidativa (dourado-ciano no Comum; brilho solar intenso no Super Baú!)
            var lightGo = new GameObject("ChestGlowLight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, isSuper ? 1.65f : 1.35f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = isSuper ? new Color(1.00f, 0.82f, 0.24f) : new Color(0.55f, 0.90f, 1.00f);
            light.intensity = isSuper ? 5.6f : 3.2f;
            light.range = isSuper ? 8.5f : 6.5f;

            // Sistema de partículas de brilho no clímax do balanço
            var ps = CreateChestGlowBurstParticles(go.transform, isSuper);

            var interactable = go.AddComponent<TreasureChestInteractable3D>();
            interactable.Configure(node.ChestId, node.Kind, node.DisplayName, visualPivot, proceduralLid, light, ps);
            interactable.BindModelRoots(closedMesh, openMesh);

            _chestObjects[node.ChestId] = go;
            _interactables[node.ChestId] = interactable;
            return interactable;
        }

        private static ParticleSystem CreateChestGlowBurstParticles(Transform parent, bool isSuper)
        {
            var psGo = new GameObject("ChestGlowBurstVFX");
            psGo.transform.SetParent(parent, false);
            psGo.transform.localPosition = new Vector3(0f, isSuper ? 0.85f : 1.0f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.85f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, isSuper ? 4.8f : 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, isSuper ? 0.12f : 0.10f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.00f, 0.92f, 0.62f), new Color(1.00f, 0.72f, 0.30f));
            main.gravityModifier = -0.35f;
            main.maxParticles = isSuper ? 70 : 40;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.05f, isSuper ? (short)24 : (short)14),
                new ParticleSystem.Burst(0.42f, isSuper ? (short)36 : (short)20)
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = isSuper ? 0.55f : 0.40f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.25f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(fade);

            var renderer = psGo.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                // Fagulha dourada procedural (núcleo + halo HDR), nada de quadrado chapado.
                renderer.sharedMaterial = ChestGoldMistVfx.GetSparkMaterial();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return ps;
        }

        private static Transform BuildProceduralFallbackChest(Transform parent, bool isSuper)
        {
            var baseBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseBox.name = "ChestBase";
            baseBox.transform.SetParent(parent, false);
            baseBox.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            baseBox.transform.localScale = isSuper ? new Vector3(1.35f, 0.82f, 0.92f) : new Vector3(1.15f, 0.72f, 0.78f);
            RemoveCollider(baseBox);
            ApplyChestColor(baseBox,
                isSuper ? new Color(0.88f, 0.90f, 0.94f) : new Color(0.14f, 0.16f, 0.24f),
                isSuper ? new Color(0.28f, 0.22f, 0.05f) : new Color(0.05f, 0.08f, 0.14f));

            var lidPivot = new GameObject("ChestLidPivot").transform;
            lidPivot.SetParent(parent, false);
            lidPivot.localPosition = new Vector3(0f, isSuper ? 0.77f : 0.72f, isSuper ? -0.46f : -0.39f);

            var lidBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lidBox.name = "ChestLid";
            lidBox.transform.SetParent(lidPivot, false);
            lidBox.transform.localPosition = new Vector3(0f, 0.15f, isSuper ? 0.46f : 0.39f);
            lidBox.transform.localScale = isSuper ? new Vector3(1.40f, 0.34f, 0.96f) : new Vector3(1.20f, 0.30f, 0.82f);
            RemoveCollider(lidBox);
            ApplyChestColor(lidBox, new Color(0.95f, 0.76f, 0.24f), new Color(0.35f, 0.24f, 0.04f));

            var lockGem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lockGem.name = "ChestLockGem";
            lockGem.transform.SetParent(parent, false);
            lockGem.transform.localPosition = new Vector3(0f, 0.62f, isSuper ? 0.48f : 0.41f);
            lockGem.transform.localScale = new Vector3(0.24f, 0.26f, 0.08f);
            RemoveCollider(lockGem);
            Color gemCol = isSuper ? new Color(1.00f, 0.84f, 0.26f) : new Color(0.24f, 0.90f, 1.00f);
            ApplyChestColor(lockGem, gemCol, gemCol * 1.6f);

            return lidPivot;
        }

        public static GameObject LoadCustomChestPrefab()
        {
            for (int i = 0; i < CustomChestResourcePaths.Length; i++)
            {
                var prefab = Resources.Load<GameObject>(CustomChestResourcePaths[i]);
                if (prefab != null) return prefab;
            }
            return null;
        }

        public static GameObject LoadSuperChestPrefab()
        {
            for (int i = 0; i < SuperChestResourcePaths.Length; i++)
            {
                var prefab = Resources.Load<GameObject>(SuperChestResourcePaths[i]);
                if (prefab != null) return prefab;
            }
            return null;
        }

        public static GameObject LoadHingedChestPrefab()
        {
            for (int i = 0; i < HingedChestResourcePaths.Length; i++)
            {
                var prefab = Resources.Load<GameObject>(HingedChestResourcePaths[i]);
                if (prefab != null) return prefab;
            }
            return null;
        }

        public static GameObject LoadOpenChestPrefab()
        {
            for (int i = 0; i < OpenChestResourcePaths.Length; i++)
            {
                var prefab = Resources.Load<GameObject>(OpenChestResourcePaths[i]);
                if (prefab != null) return prefab;
            }
            return null;
        }

        /// <summary>
        /// Anexa o modelo aberto (baú comum) como irmão do mesh fechado, na mesma escala/orientação.
        /// Super Baú: não faz nada (não há modelo aberto).
        /// </summary>
        public static Transform AttachOpenChestModel(Transform visualRoot, Transform closedMesh)
        {
            if (visualRoot == null) return null;
            var hinged = LoadHingedChestPrefab();
            if (hinged != null)
                return AttachHingedChestModel(visualRoot, closedMesh, hinged);
            var prefab = LoadOpenChestPrefab();
            if (prefab == null) return null;

            var inst = UnityEngine.Object.Instantiate(prefab, visualRoot);
            inst.name = "CommonChestMeshOpen";
            if (closedMesh != null)
            {
                // Mesmo pai e mesma pose local do fechado → mesma escala-mundo, sem pulo na troca.
                TreasureChestModelFit.MatchPose(inst.transform, closedMesh);
            }
            else
            {
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.Euler(0f, TreasureChestApproachFacing.ModelFrontYawOffsetDegrees, 0f)
                    * prefab.transform.localRotation;
                TreasureChestModelFit.ApplyUniformWorldScale(inst.transform, TreasureChestModelFit.CommonWorldScale);
            }
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(
                inst, TreasureChestCatalog.CommonOpenChestModelName);
            inst.SetActive(false);
            return inst.transform;
        }

        /// <summary>
        /// "Aberto" = o próprio baú fechado articulado (base + tampa na dobradiça + forro + pilha de tesouro).
        /// Base e tampa usam o MESMO material do fechado em cena; o forro e o interior usam materiais próprios e a pilha usa o material do tesouro.
        /// Com a tampa a 0° é idêntico ao fechado: a troca é invisível e a tampa anima abrindo.
        /// </summary>
        private static Material _lidLinerMaterial;
        private static Material _chestInteriorMaterial;
        public static Material LoadLidLinerMaterial()
        {
            if (_lidLinerMaterial == null) _lidLinerMaterial = Resources.Load<Material>(ChestLidHinge.LinerMaterialResourcePath);
            return _lidLinerMaterial;
        }

        public static Material GetChestInteriorMaterial()
        {
            if (_chestInteriorMaterial != null) return _chestInteriorMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var mat = new Material(shader) { name = "PD_ChestInteriorMatte" };
            var dark = new Color(0.08f, 0.06f, 0.045f, 1f);
            mat.color = dark;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dark);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.08f);
            _chestInteriorMaterial = mat;
            return _chestInteriorMaterial;
        }

        public static Transform AttachHingedChestModel(Transform visualRoot, Transform closedMesh, GameObject hingedPrefab)
        {
            var inst = UnityEngine.Object.Instantiate(hingedPrefab, visualRoot);
            inst.name = "CommonChestMeshOpen";
            if (closedMesh != null)
                TreasureChestModelFit.MatchPose(inst.transform, closedMesh);
            else
            {
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.Euler(0f, TreasureChestApproachFacing.ModelFrontYawOffsetDegrees, 0f)
                    * hingedPrefab.transform.localRotation;
                TreasureChestModelFit.ApplyUniformWorldScale(inst.transform, TreasureChestModelFit.CommonWorldScale);
            }

            Material closedMat = null;
            if (closedMesh != null)
            {
                var cr = closedMesh.GetComponentInChildren<Renderer>(true);
                if (cr != null) closedMat = cr.sharedMaterial;
            }
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (r.name.StartsWith(ChestLidHinge.LootNamePrefix, StringComparison.Ordinal))
                {
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(r.gameObject, TreasureChestCatalog.CommonOpenChestModelName);
                    continue;
                }
                if (r.name == ChestLidHinge.LinerName)
                {
                    var linerMat = LoadLidLinerMaterial();
                    if (linerMat != null) { r.sharedMaterial = linerMat; continue; }
                }
                if (r.name == ChestLidHinge.InteriorName)
                {
                    var interiorMat = GetChestInteriorMaterial();
                    if (interiorMat != null) r.sharedMaterial = interiorMat;
                    continue;
                }
                if (closedMat != null) r.sharedMaterial = closedMat;
                else AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(r.gameObject, TreasureChestCatalog.CommonClosedChestModelName);
            }
            ChestLidHinge.Setup(inst.transform);
            inst.SetActive(false);
            return inst.transform;
        }

        public static void TryAttachOpenModel(TreasureChestInteractable3D interactable)
        {
            if (interactable == null) return;
            if (!TreasureChestCatalog.HasDedicatedOpenWorldModel(interactable.ChestKind)) return;
            if (interactable.OpenModelRoot != null) return;

            var visual = interactable.VisualRoot != null ? interactable.VisualRoot : interactable.transform;
            Transform closed = interactable.ClosedModelRoot;
            if (closed == null)
                closed = FindExistingClosedMesh(visual);
            if (closed == null)
            {
                // Socket_Chest_* da cena: o fechado é um prefab de cenário solto perto do socket.
                // O socket adota ele (mesma escala-mundo do aberto) para a troca não dar pulo nem ficar 2 baús.
                var sceneClosed = TreasureChestModelFit.FindSceneClosedChestNear(visual.position);
                if (sceneClosed != null)
                    closed = TreasureChestModelFit.AdoptSceneClosedModel(visual, sceneClosed, interactable.ChestKind);
            }
            var open = AttachOpenChestModel(visual, closed);
            if (open == null) return;
            interactable.BindModelRoots(closed, open);
            FitInteractColliderToModel(interactable);
        }

        /// <summary>Colisor (clique + bloqueio) do socket/baú ajustado ao tamanho real do modelo fechado.</summary>
        public static bool FitInteractColliderToModel(TreasureChestInteractable3D interactable)
        {
            if (interactable == null) return false;
            var col = interactable.GetComponent<BoxCollider>();
            Transform model = interactable.ClosedModelRoot != null ? interactable.ClosedModelRoot : interactable.OpenModelRoot;
            return col != null && model != null && TreasureChestModelFit.FitBoxCollider(col, model);
        }

        private static Transform FindExistingClosedMesh(Transform visual)
        {
            if (visual == null) return null;
            var named = visual.Find("CommonChestMesh");
            if (named != null) return named;
            for (int i = 0; i < visual.childCount; i++)
            {
                var c = visual.GetChild(i);
                if (TreasureChestModelFit.IsClosedCommonChestName(c.name)) return c;
            }
            var filters = visual.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i] == null) continue;
                if (filters[i].name == "CommonChestMeshOpen") continue;
                if (IsUnderOpenModel(filters[i].transform, visual)) continue;
                return filters[i].transform;
            }
            return visual.GetComponent<MeshFilter>() != null ? visual : null;
        }

        private static bool IsUnderOpenModel(Transform t, Transform stop)
        {
            for (var p = t; p != null && p != stop; p = p.parent)
                if (p.name == "CommonChestMeshOpen") return true;
            return false;
        }

        private static void RemoveCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        private static void ApplyChestColor(GameObject go, Color baseCol, Color emissionCol)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (shader == null) return;
            var mat = new Material(shader);
            mat.color = baseCol;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.65f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.68f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionCol);
            }
            r.sharedMaterial = mat;
        }
    }
}
