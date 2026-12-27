using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.UI.PlanetaryConquest;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Orquestrador da partida RTS / Conquista Planetária: monta o campo (terreno texturizado, luz, pós, decoração),
    /// sincroniza Base ANU vs Base Arconde + ondas LoL + naves aéreas + coletores Warcraft e abre o Modal AAA de Upgrades/Tropas.
    /// </summary>
    public sealed partial class SquadBattleController : MonoBehaviour
    {
        public const int WorldLayer = 29;

        public static SquadBattleController Active { get; private set; }
        public SquadBattleSession Session { get; private set; }

        private SquadBattleSim _simOverride;
        private SquadMapLayout _mapOverride;
        private SquadAiDirector _aiOverride;
        private SquadSelection _selectionOverride;
        private List<int> _heroIdsOverride;
        private readonly List<SquadEvent> _frameEventsOverride = new List<SquadEvent>();
        private float _simAccumulator;
        private bool _isSiegeDefense;

        private SquadBattleSim Sim => _simOverride != null ? _simOverride : (Session != null ? Session.Sim : null);
        private SquadMapLayout ActiveMap => _mapOverride != null ? _mapOverride : (Session != null ? Session.Map : null);
        private SquadSelection ActiveSelection => _selectionOverride != null ? _selectionOverride : (Session != null ? Session.Selection : null);
        private List<int> ActiveHeroIds => _heroIdsOverride != null ? _heroIdsOverride : (Session != null ? Session.HeroIds : null);
        private List<SquadEvent> ActiveFrameEvents => _simOverride != null ? _frameEventsOverride : Session.FrameEvents;
        private SquadFaction Human => Sim != null ? Sim.HumanFaction : SquadFaction.Expedition;

        private const string TnRtsLaneTilePath = "Models/TerraNova/tn_rts_lane_tile";
        private const string TnRtsCliffRidgePath = "Models/TerraNova/tn_rts_cliff_ridge";
        private const string TnRtsBoulderClusterPath = "Models/TerraNova/tn_rts_boulder_cluster";
        private const string TnRtsCommandMarkerPath = "Models/TerraNova/tn_rts_command_marker";
        private const string TnRtsEnergyBoltPath = "Models/TerraNova/tn_rts_energy_bolt";
        private const string TnRtsAscensionPillarPath = "Models/TerraNova/tn_rts_ascension_pillar";

        private sealed class RelayVisual
        {
            public int RelayId;
            public GameObject Root;
            public MeshRenderer[] PillarRenderers;
            public MeshRenderer RingRenderer;
            public MeshRenderer ProgressRenderer;
            public Transform ProgressTransform;
            public Material PillarMat;
            public Material RingMat;
            public Material ProgressMat;
        }

        private SquadRtsCamera _cam;
        private SquadHud _hud;
        private TerraNovaRtsHudOverlay _terraNovaHud;
        private PlanetaryConquestBaseUpgradeModalView _conquestModal;
        private bool _conquestModalWasOpen;
        private SquadFogAndMinimap _fog;
        private Transform _world, _unitsRoot, _fxRoot, _decorRoot;
        private Texture2D _groundTex;
        private bool _ownsGroundTex;
        private Material _groundMat;
        private readonly Dictionary<int, SquadEntityView> _views = new Dictionary<int, SquadEntityView>();
        private readonly List<SquadEntityView> _dying = new List<SquadEntityView>();
        private readonly List<(GameObject go, int tx, int tz)> _decor = new List<(GameObject, int, int)>();
        private readonly List<FxItem> _fx = new List<FxItem>();
        private readonly List<RelayVisual> _relayVisuals = new List<RelayVisual>();
        private GameObject _hazardTelegraphGo;
        private MeshRenderer _hazardTelegraphRenderer;
        private Material _hazardTelegraphMat;
        private MaterialPropertyBlock _fxMpb;
        private float _panelTimer, _fogTimer, _miniTimer, _decorTimer;
        private bool _ended;
        private int _lastSelectionVersion = -1;
        private Vector3? _lastAlertPos;
        private GameObject _rallyMarker;

        private bool AnyModalOpen => (_hud != null && _hud.ModalOpen) || (_conquestModal != null && _conquestModal.IsOpen);

        private sealed class FxItem
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public float T, Life;
            public Action<FxItem, float> Tick;
            public Action OnExpire;
            public Vector3 A, B;
            public Color Color;
        }

        public void Init(IList<string> partyIds, string protagonistName, SquadAiDifficulty difficulty)
        {
            var session = new SquadBattleSession(partyIds, protagonistName, difficulty);
            _simOverride = null;
            _mapOverride = null;
            _aiOverride = null;
            _selectionOverride = null;
            _heroIdsOverride = null;
            _isSiegeDefense = false;
            InitWithActiveState(session, "Fenda de Aurora - destrua todas as construções do Império Arconde!");
        }

        public void InitPlanetaryConquest(string planetId, string planetName, int planetTier, IList<string> partyIds, string protagonistName, SquadAiDifficulty difficulty)
        {
            InitPlanetaryConquestForPlanet(null, planetId, planetName, planetTier, partyIds, protagonistName, difficulty, 0, false);
        }

        public void InitPlanetaryConquestForPlanet(
            PlanetNode planet,
            string planetId,
            string planetName,
            int planetTier,
            IList<string> partyIds,
            string protagonistName,
            SquadAiDifficulty difficulty,
            int initialBonusSupply,
            bool isSiegeDefense)
        {
            SquadPlanetTheaterSpec theater = planet != null
                ? SquadPlanetTheaterCatalog.GetForPlanet(planet)
                : SquadPlanetTheaterCatalog.GetForPlanetId(
                    planetId,
                    dangerLevel: Mathf.Max(1, planetTier),
                    displayName: planetName);
            var map = SquadMapCatalog.LayoutForTheater(theater);
            var sim = new SquadBattleSim(map.WidthTiles, map.HeightTiles, 1337);
            sim.InitialBonusSupplyExpedition = Math.Max(0, initialBonusSupply);

            var heroes = new List<SquadHeroDef>();
            var ids = partyIds != null && partyIds.Count > 0 ? partyIds : (IList<string>)SquadHeroFactory.DefaultPartyIds;
            foreach (var id in ids)
            {
                if (heroes.Count >= 3) break;
                var h = SquadHeroFactory.BuildFromParty(id, SquadFaction.Expedition, protagonistName);
                if (h != null) heroes.Add(h);
            }

            List<int> heroIds = planet != null
                ? SquadMapCatalog.BuildForPlanet(sim, planet, heroes)
                : SquadMapCatalog.BuildForPlanet(sim, theater, heroes);

            sim.InitialBonusSupplyExpedition = Math.Max(0, initialBonusSupply);
            sim.RecomputeSupply();
            sim.Events.Clear();
            sim.TacticalEvents.Clear();

            Session = null;
            _simOverride = sim;
            _mapOverride = map;
            _aiOverride = new SquadAiDirector(sim, SquadFaction.Void, difficulty);
            _selectionOverride = new SquadSelection(SquadFaction.Expedition);
            _heroIdsOverride = heroIds;
            _simAccumulator = 0f;
            _isSiegeDefense = isSiegeDefense;

            string pName = planet != null && !string.IsNullOrWhiteSpace(planet.Name)
                ? planet.Name
                : (string.IsNullOrWhiteSpace(planetName) ? theater.PlanetNamePt : planetName);
            if (string.IsNullOrWhiteSpace(pName)) pName = "Planeta Hostil";

            string intro = isSiegeDefense
                ? $"DEFESA DE {pName.ToUpperInvariant()} - expulse o cerco Arconde para restaurar 100% dos tributos!"
                : $"CONQUISTA DE {pName.ToUpperInvariant()} - destrua a Cidadela Arconde (NE) para liberar o MODO BASE!";

            InitWithActiveState(null, intro);
        }

        private void InitWithActiveState(SquadBattleSession session, string introAlert)
        {
            Active = this;
            Session = session;
            _fxMpb = new MaterialPropertyBlock();
            BuildWorld();
            foreach (var e in Sim.Entities) EnsureView(e);
            var start = ActiveMap.ExpeditionStart;
            _cam = SquadRtsCamera.Create(transform, new Vector3(start.X + 8f, 0f, start.Z + 8f), ActiveMap.WorldSize);
            _cam.Cam.cullingMask = 1 << WorldLayer;
            SquadRtsCamera.CreatePostVolume(transform);
            EnsureEventSystem();
            _hud = SquadHud.Create(transform);
            _conquestModal = PlanetaryConquestBaseUpgradeModalView.Create(transform);
            _conquestModal.OnRequestBuildStructure = bid =>
            {
                BeginPlace(bid);
                _panelTimer = 0f;
            };
            _conquestModal.OnRequestVisitArchonBase = () =>
            {
                if (!SquadBattleLauncher.LaunchArchonBase())
                    _hud?.PushAlert("Fortaleza Arconde indisponivel neste momento (verifique Scene_ArchonBase no BuildSettings).", new Color(1f, 0.72f, 0.45f));
            };
            _heroFreeMoveEnabled = Sim.IsTerraNovaMode;
            _terraNovaHud = TerraNovaRtsHudOverlay.Create(_hud.Root);
            BindTerraNovaOverlay();
            _hud.MinimapImage.texture = _fog.MinimapTexture;
            _hud.OnHeroCardClicked = OnHeroCard;
            _hud.OnSelectionCardClicked = id => { ActiveSelection.SetSingle(id); };
            _hud.OnQueueSlotClicked = OnQueueSlot;
            _hud.OnIdleWorkerClicked = SelectIdleWorker;
            _hud.OnSelectArmyClicked = SelectAllCombatArmy;
            _hud.OnQuickBuildClicked = OpenQuickBuildMenu;
            _hud.OnGlobalQueueLeftClicked = item => { if (_cam != null) _cam.FlyTo(ToWorld(item.BuildingPos)); };
            _hud.OnGlobalQueueRightClicked = item =>
            {
                var b = Sim.GetAlive(item.BuildingId);
                if (b != null && b.IsBuilding && b.Faction == Human)
                {
                    Sim.CancelProduction(b, item.QueueIndex);
                    _panelTimer = 0f;
                }
            };
            _hud.OnMenuClicked = OpenPauseMenu;
            _hud.OnOpenConquestModal = OpenConquestCommandModal;
            _hud.OnOrbitalStrikeClicked = BeginOrbitalStrikeMode;
            _hud.OnAttackMoveClicked = BeginAttackMoveMode;
            _hud.OnControlGroupClicked = RecallControlGroup;
            _hud.PushAlert(introAlert);
            _hud.PushAlert("Atalhos: [F4/Z] Exercito | [.] Ocioso | [B] Construir | [O] Orbital | [A] Atq-Mover | Ctrl+1..9 | [U][T][Y][K][G]", new Color(0.65f, 1f, 0.85f));
            if (ActiveHeroIds.Count > 0) ActiveSelection.SetSingle(ActiveHeroIds[0]);
            SetLayerRecursive(gameObject, WorldLayer, includeUi: false);
            if (Application.isPlaying)
                InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "SquadBattleController.Conquest");
        }

        public void OpenConquestCommandModal(int tabIndex)
        {
            if (_ended || _conquestModal == null) return;
            if (_hud != null && _hud.ModalOpen) _hud.HideModal();
            var tab = (ConquestCommandModalTab)Mathf.Clamp(tabIndex, 0, 4);
            _conquestModal.Open(Sim, Human, tab);
            _conquestModalWasOpen = true;
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            if (_conquestModal != null && _conquestModal.IsOpen)
                _conquestModal.Close();
            DestroyPlacementVisuals();
            if (_fog != null)
            {
                _fog.Dispose();
                _fog = null;
            }
            if (_groundMat != null)
            {
                SquadVisualKit.SafeDestroy(_groundMat);
                _groundMat = null;
            }
            foreach (var rv in _relayVisuals)
            {
                if (rv.PillarMat != null) SquadVisualKit.SafeDestroy(rv.PillarMat);
                if (rv.RingMat != null) SquadVisualKit.SafeDestroy(rv.RingMat);
                if (rv.ProgressMat != null) SquadVisualKit.SafeDestroy(rv.ProgressMat);
            }
            _relayVisuals.Clear();
            if (_hazardTelegraphMat != null)
            {
                SquadVisualKit.SafeDestroy(_hazardTelegraphMat);
                _hazardTelegraphMat = null;
            }
            if (_ownsGroundTex && _groundTex != null)
            {
                SquadVisualKit.SafeDestroy(_groundTex);
            }
            _groundTex = null;
            _ownsGroundTex = false;
        }

        private static void EnsureEventSystem()
        {
            PlanetDiscover.Presentation.UI.UguiEventSystemBootstrap.Ensure();
        }

        public static void SetLayerRecursive(GameObject go, int layer, bool includeUi = true)
        {
            if (go == null) return;
            if (!includeUi && go.GetComponent<RectTransform>() != null) return;
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer, includeUi);
        }

        // ── Mundo ────────────────────────────────────────────────────

        private static Color ToColor(SquadRgbFloat rgb, float a = 1f) => new Color(rgb.R, rgb.G, rgb.B, a);

        private void BuildWorld()
        {
            _world = new GameObject("World").transform; _world.SetParent(transform, false);
            _unitsRoot = new GameObject("Entities").transform; _unitsRoot.SetParent(_world, false);
            _fxRoot = new GameObject("Fx").transform; _fxRoot.SetParent(_world, false);
            _decorRoot = new GameObject("Decor").transform; _decorRoot.SetParent(_world, false);
            float size = ActiveMap.WorldSize;
            var palette = Sim.ActiveTheater != null ? Sim.ActiveTheater.Palette : null;

            // Terreno: textura dedicada se existir (Resources/Textures/SquadBattle/Ground_FendaDeAurora), senão procedural,
            // tingida com a paleta cromática do SquadPlanetTheaterSpec para diferenciar cada bioma/teatro.
            var custom = Resources.Load<Texture2D>("Textures/SquadBattle/Ground_FendaDeAurora");
            _groundTex = BuildGroundTextureSafe(custom, out _ownsGroundTex);
            _groundMat = new Material(SquadVisualKit.LitShader) { name = "SquadGround" };
            var groundTexToUse = custom != null ? custom : _groundTex;
            _groundMat.SetTexture("_BaseMap", groundTexToUse);
            _groundMat.mainTexture = groundTexToUse;
            Color groundTint = palette != null
                ? Color.Lerp(Color.white, ToColor(palette.Ground) * 1.65f, 0.52f)
                : Color.white;
            groundTint.a = 1f;
            _groundMat.SetColor("_BaseColor", groundTint);
            if (_groundMat.HasProperty("_Smoothness")) _groundMat.SetFloat("_Smoothness", 0.12f);
            SquadVisualKit.CreateQuadObject(
                "Ground",
                _world,
                new Vector3(size * 0.5f, -0.008f, size * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(size, size, 1f),
                _groundMat,
                castShadows: false,
                receiveShadows: true);

            // Saia escura além do mapa
            Color skirtColor = palette != null ? ToColor(palette.Fog) * 0.45f : new Color(0.05f, 0.07f, 0.08f);
            skirtColor.a = 1f;
            SquadVisualKit.CreateQuadObject(
                "Skirt",
                _world,
                new Vector3(size * 0.5f, -0.05f, size * 0.5f),
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(size * 4f, size * 4f, 1f),
                SquadVisualKit.Lit(skirtColor, 0f, 0.05f),
                castShadows: false,
                receiveShadows: false);

            // Lajes de estrada AAA (tn_rts_lane_tile, topo rigorosamente em Y <= 0.00m para nunca ocluir anéis Y=0.04m nem névoa Y=0.35m)
            SpawnRtsLaneFlagstones();

            // Luz e atmosfera guiadas pela paleta do teatro planetário
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(_world, false);
            sun.type = LightType.Directional;
            sun.color = palette != null ? Color.Lerp(new Color(1f, 0.93f, 0.82f), ToColor(palette.Light), 0.72f) : new Color(1f, 0.93f, 0.82f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.cullingMask = 1 << WorldLayer;
            sun.transform.rotation = Quaternion.Euler(52f, 28f, 0f);
            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.transform.SetParent(_world, false);
            rim.type = LightType.Directional;
            rim.color = palette != null ? Color.Lerp(new Color(0.45f, 0.6f, 1f), ToColor(palette.Crystal), 0.40f) : new Color(0.45f, 0.6f, 1f);
            rim.intensity = 0.35f;
            rim.shadows = LightShadows.None;
            rim.cullingMask = 1 << WorldLayer;
            rim.transform.rotation = Quaternion.Euler(30f, 220f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = palette != null ? Color.Lerp(new Color(0.42f, 0.5f, 0.62f), ToColor(palette.Light), 0.40f) : new Color(0.42f, 0.5f, 0.62f);
            RenderSettings.ambientEquatorColor = palette != null ? Color.Lerp(new Color(0.32f, 0.36f, 0.38f), ToColor(palette.Fog), 0.50f) : new Color(0.32f, 0.36f, 0.38f);
            RenderSettings.ambientGroundColor = palette != null ? Color.Lerp(new Color(0.14f, 0.13f, 0.14f), ToColor(palette.Ground), 0.45f) : new Color(0.14f, 0.13f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = palette != null ? ToColor(palette.Fog) : new Color(0.05f, 0.07f, 0.11f);
            RenderSettings.fogStartDistance = 86f;
            RenderSettings.fogEndDistance = 215f;
            RenderSettings.skybox = null;

            // Decoração AAA (árvores, cordilheiras de basalto tn_rts_cliff_ridge, afloramentos tn_rts_boulder_cluster e cristais)
            var tree = Resources.Load<GameObject>("Models/Props/tree");
            var crystal = Resources.Load<GameObject>("Models/Props/CrystalCluster");
            var cliffPrefab = Resources.Load<GameObject>(TnRtsCliffRidgePath);
            var boulderPrefab = Resources.Load<GameObject>(TnRtsBoulderClusterPath);
            Color rockCol = palette != null ? ToColor(palette.Rock) : new Color(0.24f, 0.23f, 0.27f);
            var rockMat = SquadVisualKit.Lit(rockCol, 0.05f, 0.18f);
            int k = 0;
            foreach (var d in ActiveMap.Decor)
            {
                GameObject go;
                if (d.Kind == "tree" && tree != null)
                {
                    go = Instantiate(tree, _decorRoot);
                    foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    go.transform.position = new Vector3(d.Pos.X, 0f, d.Pos.Z);
                    go.transform.rotation = Quaternion.Euler(0f, d.YawDeg, 0f);
                    SquadVisualKit.FitToHeight(go.transform, 5.5f * d.Scale);
                }
                else
                {
                    k++;
                    var propPrefab = d.Kind == "cliff" ? (cliffPrefab ?? boulderPrefab) : (boulderPrefab ?? cliffPrefab);
                    if (propPrefab != null)
                    {
                        go = Instantiate(propPrefab, _decorRoot);
                        go.name = d.Kind + "_" + k;
                        foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                        go.transform.position = new Vector3(d.Pos.X, 0f, d.Pos.Z);
                        go.transform.rotation = Quaternion.Euler(0f, d.YawDeg, 0f);
                        float targetH = (d.Kind == "cliff" ? 3.8f : 2.0f) * Mathf.Clamp(d.Scale, 0.6f, 2.2f);
                        SquadVisualKit.FitToHeight(go.transform, targetH);
                    }
                    else
                    {
                        float s = d.Scale;
                        go = SquadVisualKit.CreateFallbackMeshObject(
                            d.Kind + "_" + k,
                            _decorRoot,
                            new Vector3(d.Pos.X, 0f, d.Pos.Z),
                            new Vector3(s * 2.0f, s * (d.Kind == "cliff" ? 2.6f : 1.3f), s * 1.8f),
                            rockMat);
                        go.transform.rotation = Quaternion.Euler(0f, d.YawDeg, 0f);
                    }

                    if (d.Kind == "cliff" && crystal != null && (k % 3 == 0))
                    {
                        var c = Instantiate(crystal, go.transform);
                        foreach (var col in c.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                        c.transform.localPosition = new Vector3(0.45f, 0.45f, -0.35f);
                        SquadVisualKit.FitToHeight(c.transform, 1.6f);
                    }
                }
                SetLayerRecursive(go, WorldLayer);
                _decor.Add((go, Sim.Grid.TileX(d.Pos.X), Sim.Grid.TileZ(d.Pos.Z)));
            }

            // Relés Táticos 3D (reutilizando modelos/cristais existentes) + telegraph de Perigo de Bioma
            BuildRelayVisuals();
            BuildBiomeHazardTelegraphVisual();

            _fog = new SquadFogAndMinimap(Sim, Human, custom != null && custom.isReadable ? custom : _groundTex, _world);
            var markerPrefab = Resources.Load<GameObject>(TnRtsCommandMarkerPath);
            if (markerPrefab != null)
            {
                _rallyMarker = Instantiate(markerPrefab, _world);
                _rallyMarker.name = "RallyMarker";
                foreach (var col in _rallyMarker.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
            }
            else
            {
                _rallyMarker = SquadVisualKit.CreateFallbackMeshObject("RallyMarker", _world, Vector3.zero, new Vector3(0.35f, 2.2f, 0.35f),
                    SquadVisualKit.Lit(SquadVisualKit.ExpeditionColor, 0f, 0.6f, SquadVisualKit.ExpeditionColor));
            }
            SetLayerRecursive(_rallyMarker, WorldLayer);
            _rallyMarker.SetActive(false);
        }

        private void BuildRelayVisuals()
        {
            _relayVisuals.Clear();
            if (Sim == null || Sim.Relays == null || Sim.Relays.Count == 0) return;
            var pillarPrefab = Resources.Load<GameObject>(TnRtsAscensionPillarPath);
            var crystalPrefab = Resources.Load<GameObject>("Models/Props/CrystalCluster");
            for (int i = 0; i < Sim.Relays.Count; i++)
            {
                var r = Sim.Relays[i];
                var root = new GameObject($"ControlRelay_{r.Id}");
                root.transform.SetParent(_world, false);
                root.transform.position = ToWorld(r.Pos);

                Color neutralCol = new Color(1f, 0.82f, 0.28f, 1f);
                var pillarMat = new Material(SquadVisualKit.Lit(neutralCol, 0.25f, 0.85f, neutralCol * 1.4f)) { name = $"RelayPillar_{r.Id}" };
                GameObject pillarGo;
                if (pillarPrefab != null)
                {
                    pillarGo = Instantiate(pillarPrefab, root.transform);
                    pillarGo.name = "RelayPillar";
                    foreach (var col in pillarGo.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    SquadVisualKit.FitToHeight(pillarGo.transform, 4.2f);
                }
                else if (crystalPrefab != null)
                {
                    pillarGo = Instantiate(crystalPrefab, root.transform);
                    pillarGo.name = "RelayCrystal";
                    foreach (var col in pillarGo.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    SquadVisualKit.FitToHeight(pillarGo.transform, 3.6f);
                }
                else
                {
                    pillarGo = SquadVisualKit.CreateFallbackMeshObject("RelayCore", root.transform, Vector3.zero, new Vector3(1.1f, 3.8f, 1.1f), pillarMat);
                }

                var renderers = pillarGo.GetComponentsInChildren<MeshRenderer>(true);
                for (int ri = 0; ri < renderers.Length; ri++)
                {
                    if (renderers[ri] == null) continue;
                    int slots = Math.Max(1, renderers[ri].sharedMaterials != null ? renderers[ri].sharedMaterials.Length : 1);
                    var mats = new Material[slots];
                    for (int si = 0; si < slots; si++) mats[si] = pillarMat;
                    renderers[ri].sharedMaterials = mats;
                }

                float diameter = Mathf.Max(4f, r.CaptureRadius * 2f);
                var ringMat = SquadVisualKit.CreateOwnedTransparent(new Color(neutralCol.r, neutralCol.g, neutralCol.b, 0.65f), SquadVisualKit.RingTexture, true, 12);
                var ringGo = SquadVisualKit.GroundQuad("CaptureZoneRing", root.transform, diameter, ringMat, 0.045f);
                var progMat = SquadVisualKit.CreateOwnedTransparent(new Color(neutralCol.r, neutralCol.g, neutralCol.b, 0.90f), SquadVisualKit.RingTexture, true, 13);
                var progGo = SquadVisualKit.GroundQuad("CaptureProgressRing", root.transform, 1f, progMat, 0.055f);
                progGo.transform.localScale = new Vector3(2f, 2f, 1f);

                SetLayerRecursive(root, WorldLayer);
                _relayVisuals.Add(new RelayVisual
                {
                    RelayId = r.Id,
                    Root = root,
                    PillarRenderers = renderers,
                    RingRenderer = ringGo.GetComponent<MeshRenderer>(),
                    ProgressRenderer = progGo.GetComponent<MeshRenderer>(),
                    ProgressTransform = progGo.transform,
                    PillarMat = pillarMat,
                    RingMat = ringMat,
                    ProgressMat = progMat
                });
            }
        }

        private void BuildBiomeHazardTelegraphVisual()
        {
            _hazardTelegraphMat = SquadVisualKit.CreateOwnedTransparent(new Color(1f, 0.42f, 0.16f, 0.85f), SquadVisualKit.RingTexture, true, 16);
            _hazardTelegraphGo = SquadVisualKit.GroundQuad("BiomeHazardTelegraph", _fxRoot, 1f, _hazardTelegraphMat, 0.075f);
            SetLayerRecursive(_hazardTelegraphGo, WorldLayer);
            _hazardTelegraphGo.SetActive(false);
            _hazardTelegraphRenderer = _hazardTelegraphGo.GetComponent<MeshRenderer>();
        }

        private void SyncRelayVisuals(float dt)
        {
            if (Sim == null || Sim.Relays == null) return;
            for (int i = 0; i < _relayVisuals.Count; i++)
            {
                var rv = _relayVisuals[i];
                SquadControlRelay relay = null;
                for (int ri = 0; ri < Sim.Relays.Count; ri++)
                {
                    if (Sim.Relays[ri].Id == rv.RelayId) { relay = Sim.Relays[ri]; break; }
                }
                if (relay == null || rv.Root == null) continue;

                Color targetCol;
                if (relay.Contested) targetCol = new Color(1f, 0.86f, 0.25f, 1f);
                else if (relay.Owner == Human) targetCol = new Color(0.28f, 1f, 0.72f, 1f);
                else if (relay.Owner != SquadFaction.Neutral) targetCol = new Color(1f, 0.24f, 0.36f, 1f);
                else if (relay.CapturingFaction == Human) targetCol = Color.Lerp(new Color(1f, 0.82f, 0.28f, 1f), new Color(0.28f, 1f, 0.72f, 1f), relay.CaptureProgress01);
                else if (relay.CapturingFaction != SquadFaction.Neutral) targetCol = Color.Lerp(new Color(1f, 0.82f, 0.28f, 1f), new Color(1f, 0.24f, 0.36f, 1f), relay.CaptureProgress01);
                else targetCol = new Color(1f, 0.82f, 0.28f, 1f);

                rv.PillarMat.SetColor("_BaseColor", targetCol);
                if (rv.PillarMat.HasProperty("_EmissionColor"))
                    rv.PillarMat.SetColor("_EmissionColor", targetCol * (relay.Contested ? 2.4f : 1.5f));
                rv.RingMat.SetColor("_BaseColor", new Color(targetCol.r, targetCol.g, targetCol.b, relay.Contested ? 0.90f : 0.62f));
                rv.ProgressMat.SetColor("_BaseColor", new Color(targetCol.r, targetCol.g, targetCol.b, 0.92f));

                float progDiameter = Mathf.Lerp(2.4f, Mathf.Max(4f, relay.CaptureRadius * 2f), Mathf.Clamp01(relay.CaptureProgress01));
                float pulse = relay.Contested ? (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 10f)) : 1f;
                rv.ProgressTransform.localScale = new Vector3(progDiameter * pulse, progDiameter * pulse, 1f);
            }
        }

        private void SyncBiomeHazardVisual(float dt)
        {
            if (_hazardTelegraphGo == null || Sim == null) return;
            bool active = Sim.BiomeHazardTelegraphActive && Sim.ActiveHazardKind != SquadBiomeHazardKind.None;
            if (_hazardTelegraphGo.activeSelf != active) _hazardTelegraphGo.SetActive(active);
            if (!active) return;

            _hazardTelegraphGo.transform.position = new Vector3(Sim.BiomeHazardTelegraphPos.X, 0.075f, Sim.BiomeHazardTelegraphPos.Z);
            float t = Sim.BiomeHazardTelegraphTotal > 0.01f
                ? 1f - Mathf.Clamp01(Sim.BiomeHazardTelegraphRemaining / Sim.BiomeHazardTelegraphTotal)
                : 0.5f;
            float size = Mathf.Max(3f, Sim.ActiveHazardRadius * 2f) * Mathf.Lerp(0.85f, 1.08f, t);
            _hazardTelegraphGo.transform.localScale = new Vector3(size, size, 1f);
            Color hc = HazardColor(Sim.ActiveHazardKind);
            float alpha = 0.55f + 0.40f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f));
            ApplyFxAlpha(_hazardTelegraphRenderer, hc, alpha);
        }

        private static Color HazardColor(SquadBiomeHazardKind kind)
        {
            switch (kind)
            {
                case SquadBiomeHazardKind.MagmaPulse: return new Color(1f, 0.36f, 0.12f, 1f);
                case SquadBiomeHazardKind.IonicTide: return new Color(0.28f, 0.90f, 1f, 1f);
                case SquadBiomeHazardKind.SporeStorm: return new Color(0.42f, 0.96f, 0.36f, 1f);
                case SquadBiomeHazardKind.AetherFissure: return new Color(0.82f, 0.46f, 1f, 1f);
                default: return new Color(1f, 0.65f, 0.25f, 1f);
            }
        }

        private void SpawnRtsLaneFlagstones()
        {
            var lanePrefab = Resources.Load<GameObject>(TnRtsLaneTilePath);
            if (lanePrefab == null || ActiveMap == null) return;

            var laneRoot = new GameObject("RtsLaneFlagstones").transform;
            laneRoot.SetParent(_world, false);
            float world = ActiveMap.WorldSize;
            var a = ActiveMap.ExpeditionStart;
            var b = ActiveMap.VoidStart;
            var waypoints = new[]
            {
                new Vector3(a.X, 0f, a.Z),
                new Vector3(b.X, 0f, b.Z),
                new Vector3(world * 0.5f, 0f, world * 0.5f),
                new Vector3(Mathf.Lerp(a.X, b.X, 0.25f), 0f, Mathf.Lerp(a.Z, b.Z, 0.25f)),
                new Vector3(Mathf.Lerp(a.X, b.X, 0.75f), 0f, Mathf.Lerp(a.Z, b.Z, 0.75f)),
                new Vector3(world * 0.18f, 0f, world * 0.78f),
                new Vector3(world * 0.78f, 0f, world * 0.18f),
            };
            for (int i = 0; i < waypoints.Length; i++)
            {
                var tile = Instantiate(lanePrefab, laneRoot);
                tile.name = "LaneFlagstone_" + i;
                foreach (var col in tile.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                // tn_rts_lane_tile tem topo rigorosamente em Y = 0.00m (Y ∈ [-0.12, 0.00]) -> +8 mm acima do Ground (-0.008m) e abaixo dos anéis (0.025m/0.04m)
                tile.transform.position = new Vector3(waypoints[i].x, 0.000f, waypoints[i].z);
                tile.transform.rotation = Quaternion.Euler(0f, i < 5 ? 45f : 0f, 0f);
                SetLayerRecursive(tile, WorldLayer);
            }
        }

        private Texture2D BuildGroundTextureSafe(Texture2D custom, out bool ownsTexture)
        {
            if (custom != null && custom.isReadable)
            {
                ownsTexture = false;
                return custom;
            }
            ownsTexture = true;
            return SquadVisualKit.BuildGroundTexture(Sim, ActiveMap, 1024);
        }

        private SquadEntityView EnsureView(SquadEntity e)
        {
            if (e == null || _views.ContainsKey(e.Id)) return null;
            var v = SquadEntityView.Create(e, _unitsRoot);
            if (v.Anim != null) v.Anim.UseUnscaledTime = true;
            SetLayerRecursive(v.gameObject, WorldLayer);
            _views[e.Id] = v;
            return v;
        }

        // ── Loop ─────────────────────────────────────────────────────

        private void Update()
        {
            if (Sim == null) return;
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            bool paused = AnyModalOpen || _ended;
            if (_simOverride != null)
            {
                _frameEventsOverride.Clear();
                if (!paused)
                {
                    _simAccumulator += dt;
                    int guard = 0;
                    while (_simAccumulator >= SquadBattleSim.FixedStep && guard++ < 12)
                    {
                        _simAccumulator -= SquadBattleSim.FixedStep;
                        _simOverride.Tick(SquadBattleSim.FixedStep);
                        _aiOverride?.Tick(SquadBattleSim.FixedStep);
                        _frameEventsOverride.AddRange(_simOverride.Events);
                        _simOverride.Events.Clear();
                        _aiOverride?.OnEventsCleared();
                    }
                    ActiveSelection.Prune(_simOverride);
                }
            }
            else if (Session != null)
            {
                Session.Paused = paused;
                Session.Advance(dt);
            }
            foreach (var ev in ActiveFrameEvents) HandleEvent(ev);
            if (Sim.TacticalEvents.Count > 0)
            {
                for (int i = 0; i < Sim.TacticalEvents.Count; i++)
                    HandleTacticalEvent(Sim.TacticalEvents[i]);
                Sim.TacticalEvents.Clear();
            }
            SyncViews(dt);
            SyncRelayVisuals(dt);
            SyncBiomeHazardVisual(dt);
            TickFx(dt);
            if (!_ended) TickInput(dt);
            RefreshQueuedBuildMarkers();
            UpdateRallyBeam();
            _cam.Tick(dt, _hud.IsPointerOverHud(MousePos()), !AnyModalOpen);
            RefreshHud(dt);
            _conquestModalWasOpen = _conquestModal != null && _conquestModal.IsOpen;
        }

        private void HandleTacticalEvent(SquadTacticalEvent ev)
        {
            var at = ToWorld(ev.Point);
            switch (ev.Type)
            {
                case SquadTacticalEventType.RelayCaptured:
                {
                    Color col = ev.Faction == Human ? new Color(0.28f, 1f, 0.72f) : new Color(1f, 0.24f, 0.36f);
                    SpawnPillar(at, col);
                    SpawnRing(at, col, Mathf.Max(6f, ev.Radius * 1.4f), 0.9f);
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z));
                    _lastAlertPos = at;
                    if (!string.IsNullOrEmpty(ev.Text)) _hud?.PushAlert(ev.Text, col);
                    break;
                }
                case SquadTacticalEventType.RelayNeutralized:
                {
                    Color col = new Color(1f, 0.84f, 0.30f);
                    SpawnRing(at, col, Mathf.Max(5f, ev.Radius), 0.75f);
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z));
                    if (!string.IsNullOrEmpty(ev.Text)) _hud?.PushAlert(ev.Text, col);
                    break;
                }
                case SquadTacticalEventType.OrbitalStrikeTelegraph:
                {
                    Color col = ev.Faction == Human ? new Color(0.35f, 0.96f, 1f) : new Color(1f, 0.32f, 0.42f);
                    SpawnRing(at, col, Mathf.Max(6f, ev.Radius * 2f), SquadBattleSim.OrbitalStrikeTelegraphSeconds);
                    SpawnPillar(at, col);
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z));
                    _lastAlertPos = at;
                    _hud?.PushAlert(ev.Faction == Human ? "[ORBITAL] Feixe travado! Impacto em 1.8s." : "[ALERTA] Ataque orbital inimigo detectado!", col);
                    break;
                }
                case SquadTacticalEventType.OrbitalStrikeImpact:
                {
                    Color col = ev.Faction == Human ? new Color(0.45f, 0.96f, 1f) : new Color(1f, 0.30f, 0.28f);
                    SpawnPillar(at, Color.white);
                    SpawnRing(at, col, Mathf.Max(10f, ev.Radius * 2.4f), 1.0f);
                    SpawnBurst(at + Vector3.up * 2.5f, col, Mathf.Max(8f, ev.Radius * 1.4f), 0.95f);
                    break;
                }
                case SquadTacticalEventType.BiomeHazardTelegraph:
                {
                    Color hc = HazardColor(ev.HazardKind);
                    _fog?.Ping(new Vector2(ev.Point.X, ev.Point.Z));
                    if (!string.IsNullOrEmpty(ev.Text)) _hud?.PushAlert(ev.Text, hc);
                    break;
                }
                case SquadTacticalEventType.BiomeHazardStrike:
                {
                    Color hc = HazardColor(ev.HazardKind);
                    SpawnPillar(at, hc);
                    SpawnRing(at, hc, Mathf.Max(7f, ev.Radius * 2.1f), 0.85f);
                    SpawnBurst(at + Vector3.up * 1.8f, hc, Mathf.Max(5f, ev.Radius * 1.1f), 0.75f);
                    break;
                }
            }
        }

        private void SyncViews(float dt)
        {
            foreach (var e in Sim.Entities)
            {
                if (!_views.TryGetValue(e.Id, out var v))
                {
                    if (e.IsHero && e.HeroDead) continue;
                    v = EnsureView(e);
                    if (v == null) continue;
                }
                if (e.IsHero && e.HeroDead) continue;
                bool visible = Sim.IsVisibleTo(Human, e);
                v.SetVisible(visible);
                if (e.IsBuilding || e.IsResource)
                {
                    bool live = e.Faction == Human || Sim.IsTileVisible(Human, Sim.Grid.TileX(e.Pos.X), Sim.Grid.TileZ(e.Pos.Z));
                    v.SetMemoryTint(visible && !live);
                }
                v.SetSelected(ActiveSelection.Selected.Contains(e.Id));
                v.Sync(e, dt, false);
            }
            for (int i = _dying.Count - 1; i >= 0; i--)
            {
                if (_dying[i] == null || !_dying[i].TickDeath(dt)) { if (_dying[i] != null) Destroy(_dying[i].gameObject); _dying.RemoveAt(i); }
            }
            _decorTimer -= dt;
            if (_decorTimer <= 0f)
            {
                _decorTimer = 0.3f;
                foreach (var d in _decor) if (d.go != null) { bool on = !Sim.FogEnabled || Sim.Fog.IsExplored(Human, d.tx, d.tz); if (d.go.activeSelf != on) d.go.SetActive(on); }
            }
        }

        private void RemoveView(int id, bool animateDeath)
        {
            if (!_views.TryGetValue(id, out var v)) return;
            _views.Remove(id);
            if (v == null) return;
            if (animateDeath) { v.BeginDeath(); _dying.Add(v); }
            else Destroy(v.gameObject);
        }

        // ── Eventos → efeitos ────────────────────────────────────────

        private void HandleEvent(SquadEvent ev)
        {
            switch (ev.Type)
            {
                case SquadEventType.Spawned:
                    EnsureView(Sim.Get(ev.SourceId));
                    break;
                case SquadEventType.Died:
                {
                    var e = Sim.Get(ev.SourceId);
                    bool wasResource = e == null && ev.Faction == SquadFaction.Neutral && _views.TryGetValue(ev.SourceId, out var rv) && rv.Kind == SquadEntityKind.Resource;
                    if (_views.TryGetValue(ev.SourceId, out var dv) && dv.Kind == SquadEntityKind.Building) SpawnBurst(ToWorld(ev.Point) + Vector3.up * 2f, new Color(1f, 0.55f, 0.2f), 6f, 0.9f);
                    RemoveView(ev.SourceId, !wasResource);
                    if (e != null && e.IsHero && e.Faction == Human) _hud.PushAlert(e.NamePt + " caiu! Renasce no Bastião em " + Mathf.CeilToInt(e.ReviveTimer) + " s.", new Color(1f, 0.5f, 0.45f));
                    break;
                }
                case SquadEventType.Attack:
                {
                    var src = Sim.Get(ev.SourceId);
                    if (src == null) break;
                    if (_views.TryGetValue(src.Id, out var sv) && src.IsUnitLike) sv.TriggerAttack(src);
                    bool seen = Sim.IsVisibleTo(Human, src) || Sim.IsTileVisible(Human, Sim.Grid.TileX(ev.Point.X), Sim.Grid.TileZ(ev.Point.Z));
                    if (!seen) break;
                    float yOff = src.IsBuilding ? src.Building.ModelHeight * 0.9f : (src.IsFlying ? Mathf.Max(5f, src.Unit.FlightAltitude) : 1.2f);
                    var from = sv != null ? sv.transform.position + Vector3.up * yOff : ToWorld(src.Pos) + Vector3.up * yOff;
                    var to = ToWorld(ev.Point) + Vector3.up * 1f;
                    var col = SquadVisualKit.FactionColor(src.Faction);
                    bool heavy = (src.Unit != null && src.Unit.SplashRadius > 0f) || (src.IsBuilding && SquadStructureUpgradeRules.TowerSplashRadius(src.StructureLevel) > 0f);
                    if (ev.Amount == 1) SpawnProjectile(from, to, col, heavy);
                    else SpawnBurst(to, col, 0.9f, 0.18f);
                    break;
                }
                case SquadEventType.Cast:
                {
                    var src = Sim.Get(ev.SourceId);
                    if (src == null) break;
                    var at = ToWorld(ev.Point);
                    if (_views.TryGetValue(src.Id, out var cv)) cv.TriggerCast(ev.Text, at);
                    if (!Sim.IsVisibleTo(Human, src)) break;
                    if (ev.Amount < 0) { SpawnBurst(at + Vector3.up, new Color(0.5f, 1f, 0.6f), 1.2f, 0.45f); break; }
                    SquadAbilityDef a = null;
                    if (src.Hero != null && ev.Amount < src.Hero.Abilities.Count)
                        a = src.Hero.Abilities[ev.Amount];
                    else if (src.Unit != null && src.Unit.UnitAbilities != null && ev.Amount < src.Unit.UnitAbilities.Length)
                        a = src.Unit.UnitAbilities[ev.Amount];
                    if (a == null) break;
                    float castY = src.IsFlying ? Mathf.Max(5f, src.Unit.FlightAltitude) : 1.4f;
                    switch (a.Kind)
                    {
                        case SquadAbilityKind.AreaDamage: SpawnRing(at, new Color(1f, 0.55f, 0.25f), Mathf.Max(2.2f, a.Radius * 2f), 0.6f); SpawnBurst(at + Vector3.up, new Color(1f, 0.7f, 0.3f), Mathf.Max(1.6f, a.Radius), 0.5f); break;
                        case SquadAbilityKind.Heal: SpawnRing(ToWorld(src.Pos), new Color(0.4f, 1f, 0.55f), Mathf.Max(2.4f, a.Radius * 2f), 0.8f); break;
                        case SquadAbilityKind.Rally: SpawnRing(ToWorld(src.Pos), SquadVisualKit.ExpeditionAccent, (a.Radius + 2f) * 2f, 0.8f); break;
                        case SquadAbilityKind.Stun: SpawnBurst(at + Vector3.up * 1.5f, new Color(0.7f, 0.8f, 1f), 1.8f, 0.5f); break;
                        default: SpawnProjectile(ToWorld(src.Pos) + Vector3.up * castY, at + Vector3.up, SquadVisualKit.FactionAccent(src.Faction) * 1.5f, true); break;
                    }
                    if (src.IsHero && src.Faction == Human) _hud.PushAlert(src.NamePt + ": " + a.NamePt, new Color(0.85f, 0.9f, 1f));
                    break;
                }
                case SquadEventType.LevelUp:
                {
                    var h = Sim.Get(ev.SourceId);
                    if (h == null) break;
                    SpawnPillar(ToWorld(h.Pos), new Color(1f, 0.85f, 0.35f));
                    if (h.Faction == Human)
                    {
                        string unlock = "";
                        if (h.Hero != null) foreach (var ab in h.Hero.Abilities) if (ab.RequiredHeroLevel == ev.Amount) unlock = "  Nova habilidade: " + ab.NamePt + "!";
                        _hud.PushAlert(h.NamePt + " alcançou o nível " + ev.Amount + "!" + unlock, new Color(1f, 0.85f, 0.35f));
                    }
                    break;
                }
                case SquadEventType.StructureUpgraded:
                    SpawnPillar(ToWorld(ev.Point), ev.Faction == Human ? new Color(1f, 0.86f, 0.32f) : new Color(0.95f, 0.25f, 0.55f));
                    if (ev.Faction == Human) _hud.PushAlert("UPGRADE: " + ev.Text, new Color(1f, 0.88f, 0.42f));
                    break;
                case SquadEventType.WaveSpawned:
                    if (ev.Faction == Human) _hud.PushAlert("" + ev.Text, new Color(0.55f, 0.96f, 1f));
                    break;
                case SquadEventType.BuildingComplete:
                    if (ev.Faction == Human) _hud.PushAlert("Construção concluída: " + ev.Text, new Color(0.6f, 1f, 0.75f));
                    break;
                case SquadEventType.ResearchComplete:
                    if (ev.Faction == Human) _hud.PushAlert("Pesquisa concluída: " + ev.Text + " (nível " + ev.Amount + ")", new Color(0.6f, 0.9f, 1f));
                    break;
                case SquadEventType.Alert:
                    if (ev.Faction == Human) _hud.PushAlert(ev.Text, new Color(1f, 0.75f, 0.45f));
                    break;
                case SquadEventType.UnderAttack:
                    if (ev.Faction == Human) { _hud.PushAlert(ev.Text + "  (Espaço para ir até lá)", new Color(1f, 0.4f, 0.4f)); _fog.Ping(new Vector2(ev.Point.X, ev.Point.Z)); _lastAlertPos = ToWorld(ev.Point); }
                    break;
                case SquadEventType.HeroRevived:
                    RemoveView(ev.SourceId, false);
                    EnsureView(Sim.Get(ev.SourceId));
                    if (ev.Faction == Human) _hud.PushAlert(ev.Text + " voltou ao campo de batalha!", new Color(1f, 0.85f, 0.35f));
                    break;
                case SquadEventType.Victory:
                case SquadEventType.Defeat:
                    ShowEndScreen(ev.Type == SquadEventType.Victory);
                    break;
            }
        }

        private static Vector3 ToWorld(Vec2 p) => new Vector3(p.X, 0f, p.Z);

        // Efeitos leves (tempo não escalado, MaterialPropertyBlock zero-leak e OnExpire garantido)
        private FxItem AddFx(GameObject go, float life, Action<FxItem, float> tick, Action onExpire = null)
        {
            SetLayerRecursive(go, WorldLayer);
            go.transform.SetParent(_fxRoot, true);
            var f = new FxItem { Go = go, Renderer = go.GetComponentInChildren<MeshRenderer>(), Life = life, Tick = tick, OnExpire = onExpire };
            _fx.Add(f);
            return f;
        }

        private void TickFx(float dt)
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var f = _fx[i];
                f.T += dt;
                if (f.Go == null || f.T >= f.Life)
                {
                    var expireCb = f.OnExpire;
                    f.OnExpire = null;
                    if (f.Go != null) Destroy(f.Go);
                    _fx.RemoveAt(i);
                    expireCb?.Invoke();
                    continue;
                }
                f.Tick?.Invoke(f, Mathf.Clamp01(f.T / Mathf.Max(0.001f, f.Life)));
            }
        }

        private void ApplyFxAlpha(MeshRenderer mr, Color baseColor, float alpha)
        {
            if (mr == null) return;
            if (_fxMpb == null) _fxMpb = new MaterialPropertyBlock();
            var cc = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(alpha));
            mr.GetPropertyBlock(_fxMpb);
            _fxMpb.SetColor("_BaseColor", cc);
            _fxMpb.SetColor("_Color", cc);
            mr.SetPropertyBlock(_fxMpb);
        }

        private void SpawnProjectile(Vector3 from, Vector3 to, Color c, bool heavy)
        {
            var boltPrefab = Resources.Load<GameObject>(TnRtsEnergyBoltPath);
            GameObject go;
            float s = heavy ? 1.55f : 0.75f;
            if (boltPrefab != null)
            {
                go = Instantiate(boltPrefab);
                go.name = "RtsEnergyBolt";
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                go.transform.position = from;
                go.transform.localScale = Vector3.one * s;
                var projMat = SquadVisualKit.Lit(c, 0f, 0.9f, c * 4f);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r == null) continue;
                    int slotCount = Math.Max(1, r.sharedMaterials != null ? r.sharedMaterials.Length : 1);
                    var mats = new Material[slotCount];
                    for (int mi = 0; mi < slotCount; mi++) mats[mi] = projMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                go = SquadVisualKit.CreateFallbackMeshObject("RtsEnergyBolt", _fxRoot, from, new Vector3(0.28f * s, 0.28f * s, 0.95f * s), SquadVisualKit.Lit(c, 0f, 0.9f, c * 4f));
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            float life = Mathf.Clamp(Vector3.Distance(from, to) / (heavy ? 18f : 40f), 0.08f, 0.6f);
            Action onImpact = heavy ? () => SpawnBurst(to, c, 2.5f, 0.45f) : (Action)null;
            var f = AddFx(go, life, (fx, t) =>
            {
                var p = Vector3.Lerp(fx.A, fx.B, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * (fx.Color.a > 0.9f ? 2.5f : 0.3f);
                fx.Go.transform.LookAt(p + (fx.B - fx.A));
                fx.Go.transform.position = p;
            }, onImpact);
            f.A = from; f.B = to; f.Color = new Color(c.r, c.g, c.b, heavy ? 1f : 0.5f);
        }

        private void SpawnBurst(Vector3 at, Color c, float size, float life)
        {
            var go = new GameObject("Burst");
            go.transform.position = at;
            var q = SquadVisualKit.GroundQuad("Flash", go.transform, 1f, SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.9f), SquadVisualKit.GlowTexture, true, 20), 0f);
            q.transform.localRotation = Quaternion.identity;
            var f = AddFx(go, life, (fx, t) =>
            {
                if (_cam != null) fx.Go.transform.rotation = _cam.transform.rotation;
                float k = size * (0.4f + t * 0.9f);
                fx.Go.transform.localScale = new Vector3(k, k, k);
                ApplyFxAlpha(fx.Renderer, fx.Color, 0.9f * (1f - t));
            });
            f.Color = c;
        }

        private void SpawnRing(Vector3 at, Color c, float size, float life)
        {
            var go = new GameObject("Ring");
            go.transform.position = at + Vector3.up * 0.06f;
            SquadVisualKit.GroundQuad("R", go.transform, 1f, SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 1f), SquadVisualKit.RingTexture, true, 20), 0f);
            var f = AddFx(go, life, (fx, t) =>
            {
                float k = size * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(t));
                fx.Go.transform.localScale = new Vector3(k, 1f, k);
                ApplyFxAlpha(fx.Renderer, fx.Color, 1f - t);
            });
            f.Color = c;
        }

        private void SpawnPillar(Vector3 at, Color c)
        {
            var pillarPrefab = Resources.Load<GameObject>(TnRtsAscensionPillarPath);
            var mat = SquadVisualKit.Transparent(new Color(c.r, c.g, c.b, 0.65f), SquadVisualKit.GlowTexture, true, 15);
            GameObject go;
            if (pillarPrefab != null)
            {
                go = Instantiate(pillarPrefab);
                go.name = "AscensionPillar";
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                go.transform.position = at;
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null) continue;
                    int slotCount = Math.Max(1, mr.sharedMaterials != null ? mr.sharedMaterials.Length : 1);
                    var mats = new Material[slotCount];
                    for (int mi = 0; mi < slotCount; mi++) mats[mi] = mat;
                    mr.sharedMaterials = mats;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                go = SquadVisualKit.CreateFallbackMeshObject("AscensionPillar", _fxRoot, at, new Vector3(1.2f, 4.5f, 1.2f), mat);
            }
            var f = AddFx(go, 1.4f, (fx, t) =>
            {
                float w = Mathf.Lerp(1.1f, 0.25f, t);
                fx.Go.transform.localScale = new Vector3(w, 1.0f + t * 0.65f, w);
                fx.Go.transform.Rotate(0f, 95f * Time.unscaledDeltaTime, 0f, Space.Self);
                ApplyFxAlpha(fx.Renderer, fx.Color, 0.65f * (1f - t));
            });
            f.Color = c;
            SpawnRing(at, c, 5f, 1f);
        }

        public void SpawnOrderMarker(Vector3 at, Color c) => SpawnRing(at, c, 1.8f, 0.45f);

        // ── HUD ─────────────────────────────────────────────────────

        private void RefreshHud(float dt)
        {
            var p = Sim.Player(Human);
            int idle = 0;
            foreach (var e in Sim.Entities) if (e.Faction == Human && e.IsWorker && e.Order.Type == SquadOrderType.None) idle++;
            int armyCount = SquadTechTreeAndCounterRules.GetAllCombatUnitIds(Sim, Human).Count;
            _hud.SetResources(p.Minerals, p.Metals, p.SupplyUsed, p.SupplyCap, Sim.Time, idle, armyCount);

            string laneStr = p.WaveConfig.FocusLane == SquadLaneId.All ? "3 Rotas"
                : p.WaveConfig.FocusLane == SquadLaneId.Top ? "Topo"
                : p.WaveConfig.FocusLane == SquadLaneId.Bot ? "Baixo" : "Meio";
            _hud.SetWaveStatus(p.WaveConfig.AutoWavesEnabled, p.WaveConfig.WavesDispatched + 1, p.WaveConfig.WaveTimer, laneStr);
            _hud.SetTacticalStatus(Sim, Human, ActiveSelection, IsAttackMoveModeActive, IsOrbitalStrikeModeActive);
            _hud.SetGlobalProductionQueue(SquadTechTreeAndCounterRules.BuildGlobalProductionQueue(Sim, Human));
            if (_terraNovaHud != null) _terraNovaHud.Refresh(Sim, Human, _heroFreeMoveEnabled, dt);

            // Barras de vida flutuantes
            _hud.BeginBars();
            bool showAll = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.altKey.isPressed;
            foreach (var e in Sim.Entities)
            {
                if (e.IsResource || !e.Alive) continue;
                bool sel = ActiveSelection.Selected.Contains(e.Id);
                if (!showAll && !sel && e.Hp >= e.MaxHp - 0.5f && !e.IsHero && !(e.IsBuilding && e.UnderConstruction)) continue;
                if (!Sim.IsVisibleTo(Human, e) || !_views.TryGetValue(e.Id, out var v)) continue;
                var sp = _cam.Cam.WorldToScreenPoint(v.TopPosition);
                if (sp.z < 0f || sp.x < -50 || sp.x > Screen.width + 50 || sp.y < -50 || sp.y > Screen.height + 50) continue;
                var col = e.Faction == Human ? Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.3f, 0.95f, 0.4f), e.Hp01) : e.Faction == SquadFaction.Neutral ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.25f, 0.35f);
                if (e.IsBuilding && e.UnderConstruction) col = new Color(0.5f, 0.75f, 1f);
                float w = e.IsBuilding ? 40f + e.Footprint * 18f : e.IsHero ? 70f : 44f;
                _hud.DrawBar(new Vector2(sp.x, sp.y), w, e.IsBuilding && e.UnderConstruction ? e.BuildProgress : e.Hp01, col);
            }
            _hud.EndBars();

            _panelTimer -= dt;
            if (_panelTimer <= 0f || _lastSelectionVersion != ActiveSelection.Version)
            {
                _panelTimer = 0.12f;
                _lastSelectionVersion = ActiveSelection.Version;
                RefreshSelectionPanel();
                _hud.SetCommands(BuildCommands());
                RefreshHeroCards();
                RefreshRallyMarker();
            }
            _fogTimer -= dt;
            if (_fogTimer <= 0f) { _fogTimer = 0.08f; _fog.UpdateFog(0.08f); }
            _miniTimer -= dt;
            if (_miniTimer <= 0f)
            {
                _miniTimer = 0.2f;
                _fog.UpdateMinimap(_cam, ActiveSelection.Selected);
                _hud.SetMinimapRelays(Sim.Relays, ActiveMap.WorldSize, Human);
            }
        }

        private void RefreshRallyMarker()
        {
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            bool show = prim != null && prim.IsBuilding && prim.Faction == Human && prim.HasRally && prim.Building.Trains.Length > 0;
            _rallyMarker.SetActive(show);
            if (show) _rallyMarker.transform.position = ToWorld(prim.RallyPoint);
        }

        private void RefreshHeroCards()
        {
            var cards = new List<SquadHeroCardData>();
            foreach (var id in ActiveHeroIds)
            {
                var h = Sim.Get(id);
                if (h == null) continue;
                int lvl = h.Level;
                int cur = SquadCombatRules.HeroXpThresholds[Mathf.Clamp(lvl - 1, 0, 9)];
                int next = lvl >= SquadCombatRules.MaxHeroLevel ? cur : SquadCombatRules.HeroXpThresholds[lvl];
                cards.Add(new SquadHeroCardData
                {
                    EntityId = id, Name = h.NamePt, Level = lvl, Hp01 = h.Hp01, Mp01 = h.MaxMana > 0 ? h.Mana / h.MaxMana : 0f,
                    Xp01 = next > cur ? (h.Xp - cur) / (float)(next - cur) : 1f, Dead = h.HeroDead, ReviveSeconds = h.ReviveTimer,
                    Selected = ActiveSelection.Selected.Contains(id),
                });
            }
            _hud.SetHeroCards(cards);
        }

        private static string AttackTypePt(SquadAttackType t)
        {
            switch (t) { case SquadAttackType.Pierce: return "Perfurante"; case SquadAttackType.Siege: return "Cerco"; case SquadAttackType.Magic: return "Mágico"; case SquadAttackType.Chaos: return "Caos"; case SquadAttackType.Hero: return "Herói"; default: return "Normal"; }
        }

        private static string ArmorTypePt(SquadArmorType t)
        {
            switch (t) { case SquadArmorType.Light: return "Leve"; case SquadArmorType.Heavy: return "Pesada"; case SquadArmorType.Fortified: return "Fortificada"; case SquadArmorType.Hero: return "Herói"; case SquadArmorType.Unarmored: return "Sem armadura"; default: return "Média"; }
        }

        private static string Initials(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            var parts = name.Split(' ');
            return parts.Length > 1 && parts[1].Length > 0 ? (parts[0].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant() : name.Substring(0, Math.Min(2, name.Length)).ToUpperInvariant();
        }

        private void RefreshSelectionPanel()
        {
            var sel = ActiveSelection;
            var ids = new List<int>();
            foreach (var id in sel.Selected) if (Sim.GetAlive(id) != null) ids.Add(id);
            if (ids.Count == 0) { _hud.ShowNothing(); return; }
            if (ids.Count > 1)
            {
                var items = new List<(int, string, float, bool)>();
                var prim = sel.Primary(Sim, _subgroup);
                var ents = new List<SquadEntity>();
                foreach (var id in ids) ents.Add(Sim.Get(id));
                ents.Sort((a, b) => SquadSelection.SortKey(a).CompareTo(SquadSelection.SortKey(b)));
                foreach (var e in ents) items.Add((e.Id, e.IsHero ? e.NamePt + "\nNv " + e.Level : e.NamePt, e.Hp01, prim != null && e.RoleKey == prim.RoleKey));
                _hud.ShowMulti(items);
                return;
            }
            var en = Sim.Get(ids[0]);
            Texture portrait = null;
            if (en.Unit != null && !string.IsNullOrEmpty(en.Unit.PortraitPath))
                portrait = Resources.Load<Texture2D>(en.Unit.PortraitPath);
            if (portrait == null && en.Building != null && !string.IsNullOrEmpty(en.Building.ThumbnailPath))
                portrait = Resources.Load<Texture2D>(en.Building.ThumbnailPath);
            if (portrait == null)
                portrait = Resources.Load<Texture2D>("UI/SquadBattle/Portraits/" + (en.IsHero ? "hero_" + en.Hero?.HeroId : en.DefId));

            string hpText = en.IsResource ? "Restante: " + en.ResourceAmount + " / " + en.ResourceMax : "Vida " + Mathf.CeilToInt(en.Hp) + " / " + Mathf.CeilToInt(en.MaxHp) + (en.MaxMana > 0 ? "   Mana " + Mathf.FloorToInt(en.Mana) + " / " + Mathf.FloorToInt(en.MaxMana) : "");
            string stats;
            var queue = new List<(string, float)>();
            float xp01 = -1f;
            if (en.IsResource) stats = en.ResourceType == PlanetResourceType.Metals ? "Veio de metal: Robôs Mineradores extraem metal e levam até a base." : en.ResourceType == PlanetResourceType.OrganicMatter ? "Nódulo de Matéria Orgânica: Robôs Mineradores extraem matéria orgânica e entregam na base." : "Campo de minerais: Robôs Mineradores extraem minerais e levam até a base.";
            else if (en.IsBuilding)
            {
                int dmg = Sim.EffectiveDamage(en);
                float rng = Sim.AttackRangeOf(en);
                stats = $"Nível {en.StructureLevel}/{SquadStructureUpgradeRules.MaxLevel}  |  {en.Building.DescriptionPt}\nArmadura {Sim.EffectiveArmor(en):0} (Fortificada)" + (dmg > 0 ? $"   Dano {dmg}   Alcance {rng:0.#}" : "") + (en.Building.SupplyProvided > 0 ? $"   +{en.Building.SupplyProvided} suprimento" : "");
                if (en.UnderConstruction) stats = "Em construção: " + Mathf.RoundToInt(en.BuildProgress * 100f) + "%\n" + stats;
                foreach (var item in en.Production)
                {
                    string nm = item.IsUpgrade ? (SquadCatalog.Upgrade(item.Id)?.NamePt ?? item.Id) : (SquadCatalog.Unit(item.Id)?.NamePt ?? item.Id);
                    queue.Add((nm, item.Progress01));
                }
            }
            else
            {
                var u = en.Unit;
                string atkHint = SquadTechTreeAndCounterRules.AttackCounterSummaryPt(u.AttackType);
                string armHint = SquadTechTreeAndCounterRules.ArmorStrengthSummaryPt(u.ArmorType);
                stats = "Dano " + Sim.EffectiveDamage(en) + " (" + AttackTypePt(u.AttackType) + ")   Armadura " + Sim.EffectiveArmor(en).ToString("0.#") + " (" + ArmorTypePt(u.ArmorType) + ")\nAlcance " + u.AttackRange.ToString("0.#") + "   Velocidade " + u.MoveSpeed.ToString("0.#") + (u.IsFlying ? "   AÉREA" : "") + (en.IsWorker && en.Carry > 0 ? "   Carregando " + en.Carry : "") + $"\n{atkHint} | {armHint}";
                if (en.IsHero)
                {
                    int lvl = en.Level;
                    int cur = SquadCombatRules.HeroXpThresholds[Mathf.Clamp(lvl - 1, 0, 9)];
                    int next = lvl >= SquadCombatRules.MaxHeroLevel ? cur : SquadCombatRules.HeroXpThresholds[lvl];
                    xp01 = next > cur ? (en.Xp - cur) / (float)(next - cur) : 1f;
                    stats = "Campeão nível " + lvl + "   XP " + en.Xp + (next > cur ? " / " + next : " (máx.)") + "\n" + stats;
                }
                else stats += "\n" + u.DescriptionPt;
                if (en.Faction == SquadFaction.Neutral) stats += "\nCriatura nível " + u.Level + " - XP para campeões e cristais de recompensa.";
            }
            string title = en.IsHero ? en.NamePt + "  -  " + (en.Faction == Human ? "Campeão da Party" : "General Arconde") : en.NamePt;
            if (!en.IsResource && en.Faction != Human) title += en.Faction == SquadFaction.Neutral ? "  (neutro)" : "  (Arconde)";
            _hud.ShowSingle(title, Initials(en.NamePt), portrait, en.IsResource ? (en.ResourceMax > 0 ? en.ResourceAmount / (float)en.ResourceMax : 0f) : en.Hp01, hpText,
                en.MaxMana > 0 ? en.Mana / en.MaxMana : -1f, xp01, stats, en.Faction == Human ? queue : null);
        }

        // ── Fim de jogo (Vitória / Derrota RTS com SquadMatchReport) ─

        private void ShowEndScreen(bool victory)
        {
            if (_ended) return;
            _ended = true;
            if (_conquestModal != null && _conquestModal.IsOpen) _conquestModal.Close();

            var report = Sim.BuildMatchReport(Human);
            int metals = report.RewardMetals;
            int minerals = report.RewardMinerals;
            int organic = report.RewardOrganic;
            int s = Mathf.FloorToInt(report.DurationSeconds);
            string pName = !string.IsNullOrEmpty(report.PlanetNamePt)
                ? report.PlanetNamePt
                : (string.IsNullOrEmpty(Sim.TargetPlanetName) ? "Fenda de Aurora" : Sim.TargetPlanetName);

            string headline = _isSiegeDefense
                ? (victory
                    ? $"CERCO ARCONDE EXPULSO EM {pName.ToUpperInvariant()}! Tributos restaurados para 100%."
                    : $"As forças Arcondes mantêm o cerco em {pName}. Reorganize sua defesa e tente novamente.")
                : Sim.IsTerraNovaMode
                ? (victory ? "TERRA NOVA CONQUISTADA! A Base Inimiga foi destruída - Renda Passiva de Minerais & Matéria Orgânica por hora ATIVADA!" : "A Base ANU caiu em Terra Nova. Reorganize seus Robôs Mineradores, Soldados e Heróis!")
                : Sim.IsPlanetaryConquestMode
                ? (victory ? $"A Cidadela Arconde de {pName} foi destruída! Modo Base & Coletores Warcraft LIBERADOS!" : $"A Cidadela ANU caiu em {pName}. Reorganize suas 22 Classes, Monstros e Naves!")
                : (victory ? "O Império Arconde foi expulso da Fenda de Aurora!" : "O Bastião ANU caiu na Fenda de Aurora.");

            string passiveNote = (Sim.IsTerraNovaMode && victory && !_isSiegeDefense)
                ? "\n<color=#52f295>Renda Passiva Permanente Desbloqueada:</color>  +120 Minerais/hora  |  +80 Matéria Orgânica/hora enquanto joga!"
                : "";

            string body = headline +
                $"\n\nDuração: {s / 60} min {s % 60:00} s" +
                $"\nTropas treinadas: {report.TroopsTrained}   Inimigos derrotados: {report.Kills}   Perdas: {report.Losses}" +
                $"\nCreeps eliminados: {report.CreepsKilled}   Generais Arcondes: {report.GeneralsDefeated}" +
                $"\nRelés capturados: {report.RelaysCaptured}   Relés mantidos no fim: {report.RelaysHeldAtEnd}" +
                $"\n\n<color=#ffd77a>Recompensas:</color>  +{report.RewardSovereigns} SOB   +{metals} Metais   +{minerals} Minerais   +{organic} Orgânicos   +{report.RewardCrystalDust} Pó" +
                passiveNote;

            string modalTitle = _isSiegeDefense
                ? (victory ? "COLÔNIA DEFENDIDA" : "CERCO ATIVO")
                : (victory ? "VITÓRIA RTS" : "DERROTA RTS");

            if (victory && Sim.IsPlanetaryConquestMode && !_isSiegeDefense)
            {
                _hud.ShowModal(modalTitle, body,
                    ("FUNDAR BASE", () => SquadBattleLauncher.Exit(true, metals, minerals, organic, true, report, autoFoundBase: true)),
                    ("VOLTAR AO MAPA ESTELAR", () => SquadBattleLauncher.Exit(true, metals, minerals, organic, true, report, autoFoundBase: false)));
            }
            else
            {
                _hud.ShowModal(modalTitle, body,
                    ("VOLTAR AO MAPA ESTELAR", () => SquadBattleLauncher.Exit(true, metals, minerals, organic, victory, report)));
            }
        }

        private void BindTerraNovaOverlay()
        {
            if (_terraNovaHud == null) return;
            if (Sim.TerraNovaTutorial != null)
            {
                Sim.TerraNovaTutorial.OnStepChanged += next =>
                {
                    if (next == TerraNovaTutorialStep.Completed)
                        _hud.PushAlert("[RTS] TUTORIAL CONCLUÍDO! Batalha RTS ao vivo - destrua a Base Inimiga!", new Color(0.45f, 1f, 0.65f));
                    else
                        _hud.PushAlert("[OBJETIVO] " + Sim.TerraNovaTutorial.StepTitle, new Color(1f, 0.88f, 0.45f));
                };
            }
            _terraNovaHud.OnEstablishOrUpgradeBase = () =>
            {
                bool ok = Sim.TryQuickEstablishOrUpgradeBase(Human, out string msg);
                _hud.PushAlert(msg, ok ? new Color(0.55f, 1f, 0.72f) : new Color(1f, 0.55f, 0.45f));
                var b = Sim.GetMainBase(Human);
                if (ok && b != null) SpawnPillar(ToWorld(b.Pos), new Color(1f, 0.86f, 0.35f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnTrainMinerRobot = () =>
            {
                bool ok = Sim.TryQuickTrainMinerRobot(Human, out string msg);
                _hud.PushAlert(msg, ok ? new Color(0.45f, 1f, 0.78f) : new Color(1f, 0.55f, 0.45f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnTrainSoldier = () =>
            {
                bool ok = Sim.TryQuickTrainSoldier(Human, out string msg);
                _hud.PushAlert(msg, ok ? new Color(0.55f, 0.90f, 1f) : new Color(1f, 0.55f, 0.45f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnUpgradeDefenseTower = () =>
            {
                bool ok = Sim.TryQuickBuildDefenseTower(Human, out string msg);
                _hud.PushAlert(msg, ok ? new Color(0.75f, 0.90f, 1f) : new Color(1f, 0.55f, 0.45f));
                _panelTimer = 0f;
            };
            _terraNovaHud.OnTroopsAttackEnemyBase = () =>
            {
                Sim.CommandBaseTroopsAttackEnemyBase(Human);
                var eb = Sim.GetEnemyMainBase(Human);
                if (eb != null) SpawnOrderMarker(ToWorld(eb.Pos), new Color(1f, 0.3f, 0.3f));
            };
            _terraNovaHud.OnTroopsDefendBase = () =>
            {
                Sim.CommandBaseTroopsDefendBase(Human);
                var mb = Sim.GetMainBase(Human);
                if (mb != null) SpawnOrderMarker(ToWorld(mb.Pos + new Vec2(10f, 10f)), new Color(0.45f, 0.85f, 1f));
            };
            _terraNovaHud.OnTroopsFollowHero = () =>
            {
                int leadId = ActiveHeroIds.Count > 0 ? ActiveHeroIds[0] : 0;
                Sim.CommandBaseTroopsFollowHero(Human, leadId);
                var h = Sim.GetAlive(leadId);
                if (h != null) SpawnOrderMarker(ToWorld(h.Pos), new Color(0.88f, 0.65f, 1f));
            };
            _terraNovaHud.OnToggleHeroFreeMove = () =>
            {
                _heroFreeMoveEnabled = !_heroFreeMoveEnabled;
                _hud.PushAlert(_heroFreeMoveEnabled ? "[WASD] Movimento Livre do Esquadrão de Heróis ATIVADO!" : "Modo Clássico RTS para Heróis ativado.", new Color(0.55f, 1f, 0.78f));
            };
            _terraNovaHud.OnFreePlaceBuilding = buildingId =>
            {
                BeginPlace(buildingId);
                _panelTimer = 0f;
            };
            _terraNovaHud.OnSkipTutorial = () =>
            {
                Sim.TerraNovaTutorial?.Skip();
                _hud.PushAlert("Tutorial pulado - Batalha RTS completa iniciada!", new Color(1f, 0.86f, 0.45f));
            };
        }

        private void OpenPauseMenu()
        {
            if (_ended) return;
            if (_conquestModal != null && _conquestModal.IsOpen) { _conquestModal.Close(); return; }
            if (_hud.ModalOpen) { _hud.HideModal(); return; }
            string mapLabel = Sim.IsPlanetaryConquestMode ? $"Conquista de {Sim.TargetPlanetName}" : "Batalha de Esquadrão - Fenda de Aurora";
            _hud.ShowModal("PAUSA", mapLabel + "\n\nDestrua a Cidadela Arconde usando suas 22 Classes + Heróis Únicos, Monstros, Naves Aéreas, Torres Evoluíveis e Coletores Warcraft.",
                ("Continuar", () => _hud.HideModal()),
                ("Controles", ShowHelp),
                ("Desistir", () => SquadBattleLauncher.Exit(false, 0, 0, 0, false)));
        }

        private void ShowHelp()
        {
            _hud.ShowModal("CONTROLES - CONQUISTA PLANETÁRIA",
                "[U] Upgrades (Nv.1->5)  |  [T] 22 Classes & 13 Únicos  |  [Y] Monstros & Naves\n" +
                "[K] Árvore Tech, Presets & Economia  |  [G] Base Arconde & Generais\n" +
                "[F4]/[Z] Todo Exército  |  [.] Coletor Ocioso  |  [B] Construir (auto-coletor)\n" +
                "[R] Reparar (no coletor)  |  [X] Cancelar Obra (75%)  |  [Space] Ciclar alertas\n" +
                "[O] Ataque Orbital  |  [A] Atacar-Mover  |  Shift: enfileirar ordens/obras\n" +
                "Campeões: F1 / F2 / F3 (2x centraliza)   Q W E R: habilidades\n" +
                "Ctrl+1..9 salva grupo (1..9 seleciona)  |  Alt: todas barras de vida\n" +
                "Esc: fechar modal / pausa  |  F11: ajuda",
                ("Voltar", OpenPauseMenuFromHelp));
        }

        private void OpenPauseMenuFromHelp() { _hud.HideModal(); OpenPauseMenu(); }
    }
}
