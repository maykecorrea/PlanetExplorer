using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// Instalador e relógio da "Nave Viva" (Nave-Mãe): reator de cristais com energia fluindo, mapa holográfico 3D real
    /// na Ponte, telas/indicadores/anéis de luz vivos, tripulação nos postos e correção do Checkpoint tombado.
    /// Fica no mesmo GameObject do MotherShipInteriorRuntimeController. Qualidade: PC = completo; Mobile/modo leve = reduzido.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MotherShipAliveFx : MonoBehaviour
    {
        public const string CheckpointModelName = "Socket_L2_ShipCheckpoint_Model3D";
        public const float CheckpointUprightHeight = 1.85f;
        /// <summary>Centro vertical exato da esfera Aether em base_checkpoint_anu.fbx (z=2,6519 / H=3,2000).</summary>
        public const float CheckpointOrbHeightFraction = 0.8287f;
        /// <summary>Diâmetro da casca de energia (cobre concentricamente a esfera Aether de 0,2924×H sem cortar durante o pulso).</summary>
        public const float CheckpointOrbAuraDiamFraction = 0.33f;

        private Transform _checkpointEnergyOrbitA;
        private Transform _checkpointEnergyOrbitB;
        private Transform _checkpointOrbAura;
        private float _checkpointOrbBaseDiam = 0.56f;
        private Light _checkpointEnergyLight;

        private MotherShipInteriorRuntimeController _ctrl;
        private ReactorEnergyFx _reactor;
        private StarMapHologramFx _holo;
        private ShipConsolesAndTrimFx _consoles;
        private BridgeSpaceWindowVideoFx _spaceWindow;
        private MotherShipCrewDirector _crew;
        private GameObject _fxRoot;
        private GameObject _deck3VfxRoot;
        private Light _deck3KitchenGlowLight;
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private static readonly Dictionary<MotherShipDeckLevel, Cubemap> _cachedDeckCubemaps = new Dictionary<MotherShipDeckLevel, Cubemap>();
        private bool _built;
        private readonly StringBuilder _log = new StringBuilder();

        public ShipAliveTier Tier { get; private set; } = ShipAliveTier.High;
        public ReactorEnergyFx Reactor => _reactor;
        public StarMapHologramFx Hologram => _holo;
        public ShipConsolesAndTrimFx Consoles => _consoles;
        public BridgeSpaceWindowVideoFx SpaceWindow => _spaceWindow;
        public MotherShipCrewDirector Crew => _crew;

        private static float? _captureTime;
        private static MotherShipAliveFx _last;

        public static MotherShipAliveFx Install(MotherShipInteriorRuntimeController ctrl, GameSession session, bool forceAllCrew = false)
        {
            if (ctrl == null) return null;
            var fx = ctrl.GetComponent<MotherShipAliveFx>() ?? ctrl.gameObject.AddComponent<MotherShipAliveFx>();
            fx.Build(ctrl, session, forceAllCrew);
            return fx;
        }

        /// <summary>Para o harness de captura em batch (EditMode): instala com todos os tripulantes visíveis.</summary>
        public static string InstallForCapture(MotherShipInteriorRuntimeController ctrl)
        {
            var fx = Install(ctrl, new GameSession(), forceAllCrew: true);
            return fx != null ? fx._log.ToString() : "null";
        }

        public static void SetCaptureTime(float t)
        {
            _captureTime = t;
            Shader.SetGlobalFloat(ShipAliveKit.ShipTimeId, t);
            if (_last != null)
            {
                _last.TickAll(t);
                _last._reactor?.SimulateForCapture(t);
            }
        }

        public static string DescribeForCapture() => _last != null ? _last._log.ToString() : "";

        private static GameObject FindObjectIncludingInactive(string targetName)
        {
            var found = GameObject.Find(targetName);
            if (found != null) return found;
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tr != null && string.Equals(tr.name, targetName, System.StringComparison.Ordinal))
                    return tr.gameObject;
            }
            return null;
        }

        private static GameObject ResolveRoom(GameObject explicitRoom, GameObject deckParent, string roomName)
        {
            if (explicitRoom != null) return explicitRoom;
            if (deckParent != null)
            {
                var tr = deckParent.transform.Find(roomName);
                if (tr != null) return tr.gameObject;
            }
            return FindObjectIncludingInactive(roomName);
        }

        private void Build(MotherShipInteriorRuntimeController ctrl, GameSession session, bool forceAllCrew)
        {
            if (_built) return;
            _built = true;
            _last = this;
            MotherShipRuntimeBlockers.ClearOwnerPrefix(MotherShipCrewDirector.BlockerOwnerPrefix);
            _ctrl = ctrl;
            Tier = ShipAliveKit.ResolveTier(PerformanceProfile.IsLowSpec, QualitySettings.GetQualityLevel(), QualitySettings.names.Length);
            _log.AppendLine($"ShipAlive tier={Tier} quality={QualitySettings.GetQualityLevel()}/{QualitySettings.names.Length} lowSpec={PerformanceProfile.IsLowSpec}");

            // Usa busca incluindo inativos + referência explícita do controlador: se o jogador entrar no Deck 1 ou 3 primeiro, SwitchToDeck já desativou os outros Room3D.
            var deck1 = FindObjectIncludingInactive("Deck1_Cockpit_Bridge");
            var deck2 = FindObjectIncludingInactive("Deck2_EngineRoom_And_DwarfBay");
            var deck3 = FindObjectIncludingInactive("Deck3_Kitchen_And_CrewQuarters");
            var room1 = ResolveRoom(ctrl != null ? ctrl.Deck1RoomRoot : null, deck1, "mothership_deck1_cockpit_Room3D");
            var room2 = ResolveRoom(ctrl != null ? ctrl.Deck2RoomRoot : null, deck2, "mothership_deck2_engineroom_Room3D");
            var room3 = ResolveRoom(ctrl != null ? ctrl.Deck3RoomRoot : null, deck3, "mothership_deck3_quarters_Room3D");
            _fxRoot = new GameObject("MotherShip_AliveFx");

            try { _reactor = new ReactorEnergyFx(deck2 != null ? deck2.transform : _fxRoot.transform, room2, Tier); _log.AppendLine($"reactor ok crystalsMPB={_reactor.CrystalRendererCount} {_reactor.CrystalDiagnostics}"); }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] reator: " + ex); }
            try
            {
                _holo = new StarMapHologramFx(deck1 != null ? deck1.transform : _fxRoot.transform, session?.Galaxy, Tier, room1);
                _log.AppendLine($"hologram ok planets={_holo.Planets.Count} tex={_holo.TexturedPlanetCount} rings={_holo.RingedPlanetCount} moons={_holo.MoonCount} lanes={_holo.HyperlaneCount} current={_holo.CurrentPlanetId}");
            }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] holomapa: " + ex); }
            try
            {
                Vector3 bridgeCamPos = (_ctrl != null && _ctrl.Deck1CameraPos != null)
                    ? _ctrl.Deck1CameraPos.position
                    : new Vector3(-31.4f, 2.0f, 9.0f);
                _spaceWindow = new BridgeSpaceWindowVideoFx(deck1 != null ? deck1.transform : _fxRoot.transform, room1, bridgeCamPos);
                _log.AppendLine($"spaceWindow ok {_spaceWindow.Diagnostics}");
            }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] spaceWindow: " + ex); }
            try
            {
                _consoles = new ShipConsolesAndTrimFx(_fxRoot.transform, new[] { room1, room2, room3 }, Tier);
                _log.AppendLine($"consoles ok screens={_consoles.ScreenCount} indicators={_consoles.IndicatorCount}");
            }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] consoles: " + ex); }

            GameObject cp = null;
            try
            {
                cp = FindObjectIncludingInactive(CheckpointModelName);
                if (cp == null && _ctrl != null)
                {
                    _ctrl.EnsureShipCheckpointVisualReady();
                    cp = FindObjectIncludingInactive(CheckpointModelName);
                }
                if (cp != null)
                {
                    if (!cp.activeSelf) cp.SetActive(true);
                    bool changed = FixCheckpointUpright(cp, CheckpointUprightHeight);
                    var b = ComputeWorldBounds(cp);
                    _log.AppendLine($"checkpoint fixed={changed} rot={cp.transform.localEulerAngles} size={b.size} minY={b.min.y:F3} center={b.center}");
                    Transform fxParent = cp.transform.parent != null
                        ? cp.transform.parent
                        : (deck2 != null ? deck2.transform : _fxRoot.transform);
                    AddCheckpointBaseGlow(cp, fxParent);
                }
                else
                {
                    Debug.LogWarning("[ShipAlive] checkpoint 3D não encontrado: " + CheckpointModelName);
                }
            }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] checkpoint: " + ex); }

            try { _crew = new MotherShipCrewDirector(_fxRoot.transform, session, ctrl, forceAllCrew, _log); }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] tripulação: " + ex); _log.AppendLine("crew FAIL " + ex.Message); }

            try
            {
                if (deck1 != null)
                    AttachDeckReflectionProbe(deck1.transform, MotherShipDeckLevel.Level1_Cockpit, new Vector3(MotherShipInteriorGridData.Deck1OffsetX, 2.8f, 0.0f), new Vector3(18f, 8f, 20f), 1.45f);
                if (deck2 != null)
                    AttachDeckReflectionProbe(deck2.transform, MotherShipDeckLevel.Level2_EngineRoom, new Vector3(MotherShipInteriorGridData.Deck2OffsetX, 3.0f, 5.5f), new Vector3(13f, 9f, 34f), 1.55f);
                if (deck3 != null)
                {
                    AttachDeckReflectionProbe(deck3.transform, MotherShipDeckLevel.Level3_CrewQuarters, new Vector3(MotherShipInteriorGridData.Deck3OffsetX, 2.8f, 1.5f), new Vector3(13f, 8f, 26f), 1.35f);
                    BuildDeck3CozyLifeFx(deck3.transform);
                }
                _log.AppendLine("deckProbes+deck3Vfx ok");
            }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] deckProbes/deck3Vfx: " + ex); }

            if (cp != null) RegisterCheckpointBlocker(cp);

            TickAll(_captureTime ?? Time.time);
        }

        /// <summary>Base do checkpoint vira obstáculo na máscara de caminhada (herói e pet contornam); valida junto com a tripulação do deck 2.</summary>
        private void RegisterCheckpointBlocker(GameObject cp)
        {
            var b = ComputeWorldBounds(cp);
            Vector3 anchor = (b.size.sqrMagnitude > 1e-4f) ? b.center : (cp.transform.parent != null ? cp.transform.parent.position : cp.transform.position);
            const MotherShipDeckLevel deck = MotherShipDeckLevel.Level2_EngineRoom;
            var nav = MotherShipInteriorGridData.GetNavBounds(deck);
            var pts = new System.Collections.Generic.List<Vector3>();
            if (_crew != null)
                foreach (var pc in _crew.Placed) if (pc.Resolved && pc.Actor != null && pc.Station.Deck == deck) pts.Add(new Vector3(pc.ResolvedXZ.x, 0f, pc.ResolvedXZ.y));
            pts.Add(new Vector3(anchor.x, 0f, anchor.z));
            CrewStationResolver.ValidatePathsStayOpen(nav, MotherShipCrewDirector.PathSeeds(deck), pts, CrewStationResolver.CheckpointBlockerHalfSize, out int sealedCells, out int seedsLost);
            _log.AppendLine($"checkpoint blocker at=({anchor.x:F2},{anchor.z:F2}) deck2+tripulação celulasIsoladas={sealedCells} sementesPerdidas={seedsLost}");
            MotherShipRuntimeBlockers.AddWorldDisc(deck, nav.OffsetX, MotherShipCrewDirector.BlockerOwnerPrefix + "checkpoint", anchor.x, anchor.z, CrewStationResolver.CheckpointBlockerHalfSize);
        }

        // ---------------- Checkpoint tombado ----------------

        /// <summary>Pura: o modelo está deitado se a maior dimensão não é a vertical (pilar octogonal em pé tem Y maior).</summary>
        public static bool IsLyingDown(Vector3 size)
        {
            return size.z > size.y * 1.08f || size.x > size.y * 1.08f;
        }

        /// <summary>
        /// O FBX base_checkpoint_anu (bakeAxisConversion) chega com o eixo de altura em Z (topo com o orbe em -Z):
        /// gira +90° em X para ficar em pé, reescala para a altura final e apoia a base no chão do socket.
        /// Usa bounds geométricos exatos dos MeshFilters (nunca Renderer.bounds obsoleto/zero) para impedir teleporte
        /// ou escala inválida. Idempotente.
        /// </summary>
        public static bool FixCheckpointUpright(GameObject model, float targetHeight)
        {
            if (model == null) return false;
            bool changed = false;

            if (!model.activeSelf)
            {
                model.SetActive(true);
                changed = true;
            }
            var mrs = model.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i] != null && !mrs[i].enabled)
                {
                    mrs[i].enabled = true;
                    changed = true;
                }
            }

            // Protege contra escala nula/corrompida herdada antes de calcular proporção
            Vector3 ls = model.transform.localScale;
            if (!IsFinite(ls.x) || !IsFinite(ls.y) || !IsFinite(ls.z)
                || Mathf.Abs(ls.x) < 1e-4f || Mathf.Abs(ls.y) < 1e-4f || Mathf.Abs(ls.z) < 1e-4f)
            {
                model.transform.localScale = Vector3.one;
                changed = true;
            }

            if (!TryComputeWorldBounds(model, out var b) || b.size.sqrMagnitude < 1e-5f)
                return changed;

            if (IsLyingDown(b.size))
            {
                model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * model.transform.localRotation;
                changed = true;
                TryComputeWorldBounds(model, out b);
                if (IsLyingDown(b.size))
                {
                    model.transform.localRotation = Quaternion.Euler(0f, 0f, 90f) * model.transform.localRotation;
                    TryComputeWorldBounds(model, out b);
                }
            }

            if (b.size.y > 0.01f && Mathf.Abs(b.size.y - targetHeight) > 0.02f)
            {
                float ratio = Mathf.Clamp(targetHeight / b.size.y, 0.02f, 50f);
                model.transform.localScale *= ratio;
                changed = true;
                TryComputeWorldBounds(model, out b);
            }

            var parent = model.transform.parent;
            Vector3 targetAnchor = parent != null ? parent.position : model.transform.position;
            float groundY = parent != null ? parent.position.y : b.min.y;
            Vector3 centerOffset = new Vector3(
                parent != null ? targetAnchor.x - b.center.x : 0f,
                groundY - b.min.y,
                parent != null ? targetAnchor.z - b.center.z : 0f);

            if (IsFinite(centerOffset.x) && IsFinite(centerOffset.y) && IsFinite(centerOffset.z)
                && centerOffset.sqrMagnitude > 1e-6f)
            {
                model.transform.position += centerOffset;
                changed = true;
            }
            return changed;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        /// <summary>
        /// Resolve a posição central em espaço de mundo e o diâmetro da casca de energia da esfera Aether
        /// do Checkpoint (<c>base_checkpoint_anu.fbx</c>). Quando o Mesh é legível, mede diretamente o submesh
        /// do material <c>Aether</c>; caso contrário usa a fração exata medida do FBX (<see cref="CheckpointOrbHeightFraction"/>).
        /// </summary>
        public static Vector3 ResolveCheckpointOrbWorldPosition(GameObject cp, Vector3 baseCenter, float monumentHeight, out float auraDiam)
        {
            float h = monumentHeight > 0.05f ? monumentHeight : CheckpointUprightHeight;
            auraDiam = Mathf.Max(0.46f, h * CheckpointOrbAuraDiamFraction);
            Vector3 fallbackPos = new Vector3(baseCenter.x, baseCenter.y + h * CheckpointOrbHeightFraction, baseCenter.z);
            if (cp == null) return fallbackPos;

            bool hasOrb = false;
            Bounds orbBounds = default;
            var mfs = cp.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                var mf = mfs[i];
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                var mesh = mf.sharedMesh;
                int subCount = Mathf.Min(mesh.subMeshCount, mats.Length);
                Vector3[] verts = null;
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;

                for (int s = 0; s < subCount; s++)
                {
                    var mat = mats[s];
                    if (mat == null || mat.name.IndexOf("aether", System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    if (verts == null) verts = mesh.vertices;
                    if (verts == null || verts.Length == 0) break;

                    var tris = mesh.GetTriangles(s);
                    for (int t = 0; t < tris.Length; t++)
                    {
                        int idx = tris[t];
                        if ((uint)idx >= (uint)verts.Length) continue;
                        Vector3 wp = l2w.MultiplyPoint3x4(verts[idx]);
                        if (!hasOrb) { orbBounds = new Bounds(wp, Vector3.zero); hasOrb = true; }
                        else orbBounds.Encapsulate(wp);
                    }
                }
            }

            if (hasOrb
                && orbBounds.size.y > 0.05f
                && orbBounds.size.y < h * 0.65f
                && orbBounds.center.y > baseCenter.y + h * 0.55f
                && Vector2.Distance(new Vector2(orbBounds.center.x, orbBounds.center.z), new Vector2(baseCenter.x, baseCenter.z)) <= 1.0f)
            {
                float measuredDiam = Mathf.Max(orbBounds.size.x, Mathf.Max(orbBounds.size.y, orbBounds.size.z));
                auraDiam = Mathf.Max(0.46f, measuredDiam * 1.13f);
                return orbBounds.center;
            }

            return fallbackPos;
        }

        private void AddCheckpointBaseGlow(GameObject cp, Transform parent)
        {
            if (parent == null) return;
            var existingFx = parent.Find("Checkpoint_VisualFxRoot") ?? parent.Find("Checkpoint_BaseRings");
            if (existingFx != null)
            {
                if (!existingFx.gameObject.activeSelf) existingFx.gameObject.SetActive(true);
                return;
            }

            var fxGroup = new GameObject("Checkpoint_VisualFxRoot").transform;
            fxGroup.SetParent(parent, false);
            fxGroup.localPosition = Vector3.zero;
            fxGroup.localRotation = Quaternion.identity;

            var b = ComputeWorldBounds(cp);
            Vector3 socketPos = cp != null && cp.transform.parent != null
                ? cp.transform.parent.position
                : (cp != null ? cp.transform.position : parent.position);
            bool validBounds = b.size.y >= 0.35f && Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(socketPos.x, socketPos.z)) <= 2.0f;
            Vector3 baseCenter = validBounds ? new Vector3(b.center.x, b.min.y, b.center.z) : socketPos;
            float monumentHeight = validBounds ? b.size.y : CheckpointUprightHeight;
            float baseSize = validBounds ? Mathf.Max(b.size.x, b.size.z) : 1.35f;
            Vector3 orbPos = ResolveCheckpointOrbWorldPosition(cp, baseCenter, monumentHeight, out float orbDiam);

            // 1) Anéis de energia holográfica no piso (maior e mais vivo)
            var mat = ShipAliveKit.Energy("Checkpoint_BaseRings", new Color(0.20f, 1.35f, 2.20f, 1f), new Color(2.60f, 1.85f, 0.65f, 1f), 2f, speed: 0.42f, sharp: 2.3f, baseLevel: 0.55f, alpha: 0.95f);
            mat.SetVector("_Rings", new Vector4(0.58f, 0.80f, 0.94f, 0f));
            mat.SetFloat("_RingWidth", 0.035f);
            mat.SetFloat("_Comets", 3f);
            float floorSize = Mathf.Max(1.65f, baseSize * 2.15f);
            ShipAliveKit.MeshObject("Checkpoint_BaseRings", fxGroup, ShipAliveKit.FlatQuad(floorSize, floorSize, "CheckpointRings"), mat, new Vector3(baseCenter.x, baseCenter.y + 0.015f, baseCenter.z));

            // 2) Casca de energia ciano pulsante envolvendo concentricamente o orbe central (usa ShipAliveEnergy garantido em Resources)
            var auraGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            auraGo.name = "Checkpoint_OrbEnergyAura";
            if (auraGo.TryGetComponent<Collider>(out var auraCol)) DestroyImmediate(auraCol);
            auraGo.transform.SetParent(fxGroup, false);
            auraGo.transform.position = orbPos;
            _checkpointOrbBaseDiam = orbDiam;
            auraGo.transform.localScale = Vector3.one * orbDiam;
            var auraMat = ShipAliveKit.Energy("Mat_CheckpointOrbAura", new Color(0.18f, 1.05f, 1.45f, 1f), new Color(0.95f, 2.10f, 2.60f, 1f), 3f, speed: 0.55f, freq: 2.8f, sharp: 4.5f, alpha: 0.48f, endFade: 0.02f, noise: 0.35f);
            auraMat.SetFloat("_FresnelPow", 2.4f);
            var auraMr = auraGo.GetComponent<MeshRenderer>();
            if (auraMr != null)
            {
                auraMr.sharedMaterial = auraMat;
                auraMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                auraMr.receiveShadows = false;
            }
            _checkpointOrbAura = auraGo.transform;

            // 3) Dois anéis orbitais de plasma girando em eixos cruzados ao redor do orbe
            _checkpointEnergyOrbitA = CreateCheckpointEnergyRing(fxGroup, "Checkpoint_EnergyRingA", orbPos, orbDiam * 0.78f, new Color(0.22f, 0.96f, 1.00f, 0.95f), 0.028f);
            _checkpointEnergyOrbitB = CreateCheckpointEnergyRing(fxGroup, "Checkpoint_EnergyRingB", orbPos, orbDiam * 0.94f, new Color(1.00f, 0.82f, 0.30f, 0.90f), 0.022f);
            _checkpointEnergyOrbitA.localRotation = Quaternion.Euler(28f, 0f, 18f);
            _checkpointEnergyOrbitB.localRotation = Quaternion.Euler(-34f, 45f, -24f);

            // 4) Partículas ascendentes de energia ciano/dourada (usa ShipAliveEnergy modo softdot garantido em build)
            var psGo = new GameObject("Checkpoint_EnergyParticles");
            psGo.transform.SetParent(fxGroup, false);
            psGo.transform.position = new Vector3(baseCenter.x, baseCenter.y + 0.15f, baseCenter.z);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 1.9f;
            main.startSpeed = 0.85f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.24f, 0.95f, 1.0f, 0.95f), new Color(1.0f, 0.84f, 0.36f, 0.90f));
            main.maxParticles = 42;
            var emission = ps.emission;
            emission.rateOverTime = 18f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(0.32f, baseSize * 0.55f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var psRenderer = psGo.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                var pMat = ShipAliveKit.Energy("Mat_CheckpointEnergySparks", new Color(0.45f, 1.35f, 1.95f, 1f), new Color(2.0f, 1.65f, 0.75f, 1f), 1f, alpha: 0.95f);
                psRenderer.sharedMaterial = pMat;
            }

            // 5) Luz pontual ciano pulsante iluminando o Save Point e o piso ao redor
            var lightGo = new GameObject("Checkpoint_EnergyLight");
            lightGo.transform.SetParent(fxGroup, false);
            lightGo.transform.position = orbPos;
            _checkpointEnergyLight = lightGo.AddComponent<Light>();
            _checkpointEnergyLight.type = LightType.Point;
            _checkpointEnergyLight.color = new Color(0.24f, 0.92f, 1.00f);
            _checkpointEnergyLight.intensity = 3.2f;
            _checkpointEnergyLight.range = 5.5f;
            _checkpointEnergyLight.shadows = LightShadows.None;
        }

        private static Transform CreateCheckpointEnergyRing(Transform parent, string name, Vector3 center, float radius, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = width;
            lr.sharedMaterial = ShipAliveKit.Energy(name + "_Mat", color * 1.4f, color * 2.2f, 0f, speed: 0.7f, freq: 2f, sharp: 3f, baseLevel: 0.55f, alpha: color.a, edgeFade: 0.6f, endFade: 0f, noise: 0.15f);
            lr.startColor = Color.white;
            lr.endColor = Color.white;
            const int segs = 40;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            return go.transform;
        }

        /// <summary>
        /// Calcula AABB em espaço de mundo diretamente a partir dos <see cref="MeshFilter.sharedMesh"/> e
        /// <see cref="Transform.localToWorldMatrix"/> — imune a <see cref="Renderer.bounds"/> obsoleto ou zerado em objetos recém-movidos/reativados.
        /// </summary>
        public static bool TryComputeWorldBounds(GameObject go, out Bounds result)
        {
            result = new Bounds(go != null ? go.transform.position : Vector3.zero, Vector3.zero);
            if (go == null) return false;

            bool hasAny = false;
            var mfs = go.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                var mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var lb = mf.sharedMesh.bounds;
                if (lb.size.sqrMagnitude < 1e-8f) continue;

                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                Vector3 c = lb.center;
                Vector3 e = lb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 wp = l2w.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                    if (!hasAny) { result = new Bounds(wp, Vector3.zero); hasAny = true; }
                    else result.Encapsulate(wp);
                }
            }

            if (hasAny) return true;

            var rs = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (r.bounds.size.sqrMagnitude < 1e-8f) continue;
                if (!hasAny) { result = r.bounds; hasAny = true; }
                else result.Encapsulate(r.bounds);
            }
            return hasAny;
        }

        private static Bounds ComputeWorldBounds(GameObject go)
        {
            return TryComputeWorldBounds(go, out var b) ? b : new Bounds(go != null ? go.transform.position : Vector3.zero, Vector3.zero);
        }

        // ---------------- relógio ----------------

        private void Update()
        {
            if (!_built) return;
            float t = _captureTime ?? Time.time;
            TickAll(t);
        }

        private void TickAll(float t)
        {
            Shader.SetGlobalFloat(ShipAliveKit.ShipTimeId, t);
            var deck = _ctrl != null ? _ctrl.ActiveDeck : MotherShipDeckLevel.Level2_EngineRoom;
            bool capture = _captureTime.HasValue;
            _reactor?.Tick(t, capture || deck == MotherShipDeckLevel.Level2_EngineRoom);
            if (_holo != null && (capture || deck == MotherShipDeckLevel.Level1_Cockpit))
                _holo.Tick(t, ResolveCameraPos());
            _spaceWindow?.Tick(Time.unscaledDeltaTime, !capture && deck == MotherShipDeckLevel.Level1_Cockpit);
            _consoles?.Tick(t);
            if (_checkpointEnergyOrbitA != null)
                _checkpointEnergyOrbitA.localRotation = Quaternion.Euler(28f + Mathf.Sin(t * 1.4f) * 10f, t * 85f, 18f);
            if (_checkpointEnergyOrbitB != null)
                _checkpointEnergyOrbitB.localRotation = Quaternion.Euler(-34f, -t * 62f, -24f + Mathf.Cos(t * 1.1f) * 12f);
            if (_checkpointOrbAura != null)
            {
                float pulse = 1f + Mathf.Sin(t * 3.2f) * 0.055f;
                _checkpointOrbAura.localScale = Vector3.one * (_checkpointOrbBaseDiam * pulse);
            }
            if (_checkpointEnergyLight != null)
                _checkpointEnergyLight.intensity = 2.8f + Mathf.Sin(t * 3.2f) * 0.75f;
            if (_deck3VfxRoot != null)
            {
                bool showDeck3 = capture || deck == MotherShipDeckLevel.Level3_CrewQuarters;
                if (_deck3VfxRoot.activeSelf != showDeck3)
                    _deck3VfxRoot.SetActive(showDeck3);
            }
            if (_deck3KitchenGlowLight != null)
                _deck3KitchenGlowLight.intensity = 3.2f + Mathf.Sin(t * 2.1f) * 0.30f;
        }

        // ---------------- IBL Metálico por Deck & Vida do Deck 3 ----------------

        public static ReflectionProbe AttachDeckReflectionProbe(
            Transform parent,
            MotherShipDeckLevel deck,
            Vector3 worldPos,
            Vector3 boxSize,
            float intensity)
        {
            if (parent == null) return null;
            string probeName = $"Deck{(int)deck}_ReflectionProbe";
            Transform existing = parent.Find(probeName);
            ReflectionProbe probe;
            if (existing != null)
            {
                probe = existing.GetComponent<ReflectionProbe>() ?? existing.gameObject.AddComponent<ReflectionProbe>();
            }
            else
            {
                var go = new GameObject(probeName);
                go.transform.SetParent(parent, false);
                probe = go.AddComponent<ReflectionProbe>();
            }

            probe.transform.position = worldPos;
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            probe.customBakedTexture = GetOrCreateDeckCubemap(deck);
            probe.size = boxSize;
            probe.intensity = intensity;
            probe.boxProjection = true;
            probe.importance = 5;
            probe.blendDistance = 1.5f;
            return probe;
        }

        public static Cubemap GetOrCreateDeckCubemap(MotherShipDeckLevel deck)
        {
            if (_cachedDeckCubemaps.TryGetValue(deck, out var cached) && cached != null)
                return cached;

            const int size = 64;
            TextureFormat fmt = SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf)
                ? TextureFormat.RGBAHalf
                : TextureFormat.RGBA32;

            var cube = new Cubemap(size, fmt, mipChain: true)
            {
                name = $"MotherShip_Deck{(int)deck}_MetallicCubemap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };

            var pixels = new Color[size * size];
            for (int f = 0; f < 6; f++)
            {
                var face = (CubemapFace)f;
                for (int y = 0; y < size; y++)
                {
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float u = ((x + 0.5f) / size) * 2f - 1f;
                        Vector3 dir = CubeFaceDirection(face, u, v).normalized;
                        pixels[y * size + x] = EvaluateDeckRadiance(deck, dir);
                    }
                }
                cube.SetPixels(pixels, face);
            }

            cube.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            _cachedDeckCubemaps[deck] = cube;
            return cube;
        }

        private static Vector3 CubeFaceDirection(CubemapFace face, float u, float v)
        {
            float vy = -v;
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, vy, -u);
                case CubemapFace.NegativeX: return new Vector3(-1f, vy, u);
                case CubemapFace.PositiveY: return new Vector3(u, 1f, v);
                case CubemapFace.NegativeY: return new Vector3(u, -1f, -v);
                case CubemapFace.PositiveZ: return new Vector3(u, vy, 1f);
                default:                    return new Vector3(-u, vy, -1f);
            }
        }

        private static Color EvaluateDeckRadiance(MotherShipDeckLevel deck, Vector3 d)
        {
            if (deck == MotherShipDeckLevel.Level1_Cockpit)
            {
                Color zenith = new Color(0.10f, 0.17f, 0.28f, 1f);
                Color horizon = new Color(0.08f, 0.13f, 0.20f, 1f);
                Color nadir = new Color(0.03f, 0.06f, 0.10f, 1f);
                Color col = d.y >= 0f
                    ? Color.Lerp(horizon, zenith, Mathf.Pow(d.y, 0.65f))
                    : Color.Lerp(horizon, nadir, Mathf.Pow(-d.y, 0.55f));

                // Faixas frias branco-ciano do teto da Ponte
                if (d.y > 0.50f)
                {
                    float strip = SmoothDeckBand(Mathf.Abs(d.x), 0.14f, 0.06f) * SmoothDeckBand(Mathf.Abs(d.z), 0.90f, 0.20f);
                    col += new Color(1.85f, 2.35f, 3.00f, 0f) * strip * Mathf.Clamp01((d.y - 0.50f) / 0.24f) * 0.72f;
                }
                // Brilho ciano do mapa holográfico no centro e janela estelar em +X
                float winDot = Mathf.Clamp01(Vector3.Dot(d, new Vector3(0.95f, 0.08f, 0.0f).normalized));
                col += new Color(0.32f, 0.96f, 1.85f, 0f) * Mathf.Pow(winDot, 4.5f) * 0.65f;
                float holoDot = Mathf.Clamp01(Vector3.Dot(d, new Vector3(0.0f, -0.35f, -0.94f).normalized));
                col += new Color(0.24f, 1.45f, 1.95f, 0f) * Mathf.Pow(holoDot, 6.0f) * 0.58f;
                col.a = 1f;
                return col;
            }

            if (deck == MotherShipDeckLevel.Level2_EngineRoom)
            {
                Color zenith = new Color(0.09f, 0.14f, 0.21f, 1f);
                Color horizon = new Color(0.08f, 0.11f, 0.16f, 1f);
                Color nadir = new Color(0.03f, 0.05f, 0.08f, 1f);
                Color col = d.y >= 0f
                    ? Color.Lerp(horizon, zenith, Mathf.Pow(d.y, 0.65f))
                    : Color.Lerp(horizon, nadir, Mathf.Pow(-d.y, 0.55f));

                if (d.y > 0.48f)
                {
                    float stripL = SmoothDeckBand(Mathf.Abs(d.x + 0.35f), 0.10f, 0.05f);
                    float stripR = SmoothDeckBand(Mathf.Abs(d.x - 0.35f), 0.10f, 0.05f);
                    col += new Color(1.75f, 2.25f, 2.85f, 0f) * Mathf.Clamp01(stripL + stripR) * Mathf.Clamp01((d.y - 0.48f) / 0.24f) * 0.68f;
                }
                // Núcleo ciano do reator em -Z e rebote quente da forja do anão em -X
                float reactorDot = Mathf.Clamp01(Vector3.Dot(d, new Vector3(0.0f, 0.02f, -1.0f)));
                col += new Color(0.32f, 1.85f, 2.55f, 0f) * Mathf.Pow(reactorDot, 5.0f) * 0.90f;
                float forgeDot = Mathf.Clamp01(Vector3.Dot(d, new Vector3(-0.96f, -0.05f, 0.25f).normalized));
                col += new Color(2.15f, 1.05f, 0.34f, 0f) * Mathf.Pow(forgeDot, 6.0f) * 0.68f;
                col.a = 1f;
                return col;
            }

            // Deck 3: Cozinha, Refeitório e Cabines — reflexo metálico quente e aconchegante
            {
                Color zenith = new Color(0.18f, 0.15f, 0.13f, 1f);
                Color horizon = new Color(0.13f, 0.11f, 0.10f, 1f);
                Color nadir = new Color(0.06f, 0.05f, 0.05f, 1f);
                Color col = d.y >= 0f
                    ? Color.Lerp(horizon, zenith, Mathf.Pow(d.y, 0.65f))
                    : Color.Lerp(horizon, nadir, Mathf.Pow(-d.y, 0.55f));

                if (d.y > 0.50f)
                {
                    float pendant = SmoothDeckBand(Mathf.Abs(d.x), 0.22f, 0.10f);
                    col += new Color(2.35f, 1.80f, 1.12f, 0f) * pendant * Mathf.Clamp01((d.y - 0.50f) / 0.26f) * 0.72f;
                }
                // Bancada iluminada quente em +X e cabines calmas em -X
                float kitchenDot = Mathf.Clamp01(Vector3.Dot(d, new Vector3(0.95f, -0.02f, 0.28f).normalized));
                col += new Color(2.10f, 1.38f, 0.68f, 0f) * Mathf.Pow(kitchenDot, 4.5f) * 0.62f;
                float cabinDot = Mathf.Clamp01(Vector3.Dot(d, new Vector3(-0.95f, 0.05f, -0.22f).normalized));
                col += new Color(0.65f, 0.78f, 1.05f, 0f) * Mathf.Pow(cabinDot, 5.0f) * 0.28f;
                col.a = 1f;
                return col;
            }
        }

        private static float SmoothDeckBand(float dist, float halfWidth, float softness)
        {
            float t = Mathf.Clamp01((halfWidth + softness - dist) / Mathf.Max(0.001f, softness));
            return t * t * (3f - 2f * t);
        }

        private void BuildDeck3CozyLifeFx(Transform deck3Parent)
        {
            if (deck3Parent == null) return;
            Transform existing = deck3Parent.Find("Deck3_CozyLifeVfx");
            if (existing != null)
            {
                _deck3VfxRoot = existing.gameObject;
                return;
            }

            var root = new GameObject("Deck3_CozyLifeVfx");
            root.transform.SetParent(deck3Parent, false);
            _deck3VfxRoot = root;
            float d3X = MotherShipInteriorGridData.Deck3OffsetX;

            Shader softShader = Resources.Load<Shader>("Shaders/VFX/PD_SoftSteamParticle")
                             ?? Shader.Find("PlanetDiscover/VFX/SoftSteamParticle")
                             ?? Shader.Find("Sprites/Default");

            if (softShader != null)
            {
                // 1) Vapor quente suave da ilha da cozinha (Deck3_KitchenCounterIsland em local X 2.05..4.40, Z 4.45..8.10)
                var steamMat = new Material(softShader) { name = "Mat_Deck3_KitchenSteam" };
                if (steamMat.HasProperty("_BaseMap")) steamMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                if (steamMat.HasProperty("_BaseColor")) steamMat.SetColor("_BaseColor", new Color(1.00f, 0.94f, 0.86f, 0.26f));
                if (steamMat.HasProperty("_Softness")) steamMat.SetFloat("_Softness", 2.0f);
                if (steamMat.HasProperty("_WispStrength")) steamMat.SetFloat("_WispStrength", 1.0f);
                steamMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 16;
                _ownedMaterials.Add(steamMat);

                CreateDeck3SteamEmitter(root.transform, "Deck3_KitchenSteamPrimary", new Vector3(d3X + 3.15f, 1.18f, 6.15f), 7.5f, 0.36f, steamMat);
                CreateDeck3SteamEmitter(root.transform, "Deck3_KitchenSteamSecondary", new Vector3(d3X + 3.35f, 1.18f, 7.15f), 4.5f, 0.24f, steamMat);

                // 2) Poeira dourada aconchegante flutuando pelo refeitório/lounge
                var moteMat = new Material(softShader) { name = "Mat_Deck3_LoungeDustMotes" };
                if (moteMat.HasProperty("_BaseMap")) moteMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                if (moteMat.HasProperty("_BaseColor")) moteMat.SetColor("_BaseColor", new Color(1.00f, 0.90f, 0.68f, 0.44f));
                if (moteMat.HasProperty("_Softness")) moteMat.SetFloat("_Softness", 2.6f);
                if (moteMat.HasProperty("_WispStrength")) moteMat.SetFloat("_WispStrength", 0f);
                moteMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 18;
                _ownedMaterials.Add(moteMat);

                var moteGo = new GameObject("Deck3_LoungeDustMotesPs");
                moteGo.transform.SetParent(root.transform, false);
                moteGo.transform.position = new Vector3(d3X + 0.20f, 2.50f, 1.80f);
                var motePs = moteGo.AddComponent<ParticleSystem>();
                var mm = motePs.main;
                mm.loop = true;
                mm.playOnAwake = true;
                mm.prewarm = true;
                mm.simulationSpace = ParticleSystemSimulationSpace.World;
                mm.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 11.0f);
                mm.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.11f);
                mm.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.058f);
                mm.maxParticles = Tier == ShipAliveTier.Low ? 32 : 64;
                mm.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.00f, 0.90f, 0.68f, 0.65f),
                    new Color(1.00f, 0.80f, 0.56f, 0.42f));
                var me = motePs.emission;
                me.rateOverTime = Tier == ShipAliveTier.Low ? 4.0f : 7.5f;
                var ms = motePs.shape;
                ms.enabled = true;
                ms.shapeType = ParticleSystemShapeType.Box;
                ms.scale = new Vector3(8.6f, 3.8f, 14.5f);
                var mv = motePs.velocityOverLifetime;
                mv.enabled = true;
                mv.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
                mv.y = new ParticleSystem.MinMaxCurve(-0.04f, 0.07f);
                mv.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
                var mc = motePs.colorOverLifetime;
                mc.enabled = true;
                var mg = new Gradient();
                mg.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.70f, 0.78f), new GradientAlphaKey(0f, 1f) });
                mc.color = mg;
                var mpsr = moteGo.GetComponent<ParticleSystemRenderer>();
                if (mpsr != null)
                {
                    mpsr.sharedMaterial = moteMat;
                    mpsr.renderMode = ParticleSystemRenderMode.Billboard;
                    mpsr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mpsr.receiveShadows = false;
                }
            }

            // 3) Luz quente sutil sobre a bancada da cozinha dando contraste acogedor ao inox/metais
            var glowGo = new GameObject("Deck3_KitchenWarmGlow");
            glowGo.transform.SetParent(root.transform, false);
            glowGo.transform.position = new Vector3(d3X + 3.05f, 2.05f, 6.10f);
            _deck3KitchenGlowLight = glowGo.AddComponent<Light>();
            _deck3KitchenGlowLight.type = LightType.Point;
            _deck3KitchenGlowLight.color = new Color(1.00f, 0.78f, 0.48f);
            _deck3KitchenGlowLight.intensity = 3.2f;
            _deck3KitchenGlowLight.range = 7.5f;
            _deck3KitchenGlowLight.shadows = LightShadows.None;
        }

        private void CreateDeck3SteamEmitter(Transform parent, string objName, Vector3 worldPos, float rate, float radius, Material mat)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.26f, 0.54f);
            main.gravityModifier = -0.025f;
            main.maxParticles = Tier == ShipAliveTier.Low ? 14 : 28;
            main.startColor = Color.white;

            var em = ps.emission;
            em.rateOverTime = Tier == ShipAliveTier.Low ? rate * 0.55f : rate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f), new Keyframe(0.45f, 1.32f), new Keyframe(1f, 1.90f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1.00f, 0.96f, 0.90f), 0f), new GradientColorKey(new Color(0.95f, 0.90f, 0.85f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.22f), new GradientAlphaKey(0.28f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = mat;
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
        }

        private Vector3 ResolveCameraPos()
        {
            if (_ctrl != null && _ctrl.ShipCamera != null && Application.isPlaying) return _ctrl.ShipCamera.transform.position;
            if (_ctrl != null && _ctrl.Deck1CameraPos != null) return _ctrl.Deck1CameraPos.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position : new Vector3(-31.4f, 2f, 9f);
        }

        private void OnDestroy()
        {
            _spaceWindow?.Dispose();
            _reactor?.RestoreCrystalMaterials();
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_ownedMaterials[i]);
                else DestroyImmediate(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
            MotherShipRuntimeBlockers.ClearOwnerPrefix(MotherShipCrewDirector.BlockerOwnerPrefix);
            if (_last == this) _last = null;
        }
    }
}
