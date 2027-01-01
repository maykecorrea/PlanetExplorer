using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    public enum HudTab
    {
        None = 0,
        InventoryCraft = 1,
        JobsAndExp = 2,
        BaseUpgrades = 3,
        TradeAndDiplomacy = 4,
        Animals = 5,
        StoryCampaign = 6,
        PvPArena = 7,
        Hangar = 8
    }

    /// <summary>
    /// Fonte de minimapa oficial de Terra Nova / planetas colonizáveis no mesmo componente holográfico
    /// <see cref="KharDunHudMinimap"/> usado em Khar-Dûn, Vael-Mora e Mundo dos Sonhos — 100% de paridade UI/UX.
    /// </summary>
    internal sealed class TerraNovaMinimapSceneSource : IKharDunMinimapSource
    {
        private const int HalfTiles = 160;
        private const int GridSpan = HalfTiles * 2 + 1; // 321×321 tiles centrados em (0, 0) (~513.6m × 513.6m a 1.60m/tile)
        private const int StructureScanRadius = 120;
        private const int StructureCacheMoveThresholdTiles = 6;
        private const float StructureCacheRefreshSeconds = 1.0f;

        private readonly GameBootstrapController _ctrl;
        private readonly Transform _fallbackHeroAnchor;
        private WalkGridNavGraph _nav;
        private string _bakedPlanetId = "";
        private int _bakedModifiedChunks = -1;
        private readonly List<KharDunHudMinimap.Marker> _cachedStructMarkers = new List<KharDunHudMinimap.Marker>(64);
        private bool _cachedHasBaseMarker;
        private string _structCachePlanetId = "";
        private int _structCacheCenterX = int.MinValue;
        private int _structCacheCenterZ = int.MinValue;
        private int _structCacheLoadedChunks = -1;
        private int _structCacheModifiedChunks = -1;
        private float _nextStructScanTime;

        public TerraNovaMinimapSceneSource(GameBootstrapController ctrl, Transform fallbackHeroAnchor)
        {
            _ctrl = ctrl;
            _fallbackHeroAnchor = fallbackHeroAnchor;
            RebuildNavGraph();
        }

        private void EnsureNavGraphForActivePlanet()
        {
            string pid = _ctrl?.Session?.ActivePlanet?.PlanetId ?? "planet_terra_verde";
            var grid = _ctrl?.Session?.ActiveGrid;
            if (_nav != null
                && string.Equals(pid, _bakedPlanetId, StringComparison.Ordinal)
                && (grid == null || grid.ModifiedChunkCount == _bakedModifiedChunks))
                return;
            RebuildNavGraph();
        }

        private void RebuildNavGraph()
        {
            var grid = _ctrl?.Session?.ActiveGrid;
            _bakedPlanetId = _ctrl?.Session?.ActivePlanet?.PlanetId ?? "planet_terra_verde";
            _structCachePlanetId = "";
            _cachedStructMarkers.Clear();
            _cachedHasBaseMarker = false;
            float tileMeters = PlanetSurfaceRenderer.TileScale;
            float origin = (-HalfTiles - 0.5f) * tileMeters;

            int cellCount = GridSpan * GridSpan;
            var walkArr = new bool[cellCount];
            var elevArr = new byte[cellCount];
            if (grid == null)
            {
                for (int i = 0; i < cellCount; i++)
                {
                    walkArr[i] = true;
                    elevArr[i] = 0;
                }
                _bakedModifiedChunks = -1;
            }
            else
            {
                for (int gy = 0; gy < GridSpan; gy++)
                {
                    int tz = HalfTiles - gy;
                    int rowOffset = gy * GridSpan;
                    for (int gx = 0; gx < GridSpan; gx++)
                    {
                        int tx = gx - HalfTiles;
                        var cell = grid.PeekTile(tx, tz);
                        int idx = rowOffset + gx;
                        walkArr[idx] = cell.IsWalkable();
                        elevArr[idx] = (byte)Mathf.Clamp(Mathf.RoundToInt(cell.Height), 0, 8);
                    }
                }
                _bakedModifiedChunks = grid.ModifiedChunkCount;
            }

            _nav = new WalkGridNavGraph(
                GridSpan,
                GridSpan,
                tileMeters,
                PlanetSurfaceRenderer.HeightStep,
                walkable: (gx, gy) => walkArr[gy * GridSpan + gx],
                elevationSteps: (gx, gy) => elevArr[gy * GridSpan + gx],
                originX: origin,
                originZ: origin);
        }

        public WalkGridNavGraph Nav
        {
            get
            {
                EnsureNavGraphForActivePlanet();
                return _nav;
            }
        }

        public string ZoneTitle
        {
            get
            {
                var p = _ctrl?.Session?.ActivePlanet;
                if (p != null && !string.IsNullOrWhiteSpace(p.Name))
                    return p.Name.ToUpperInvariant();
                return "TERRA NOVA";
            }
        }

        public bool IsCave => _ctrl?.Session != null
                              && _ctrl.Session.IsInChapter01KharDun
                              && _ctrl.Session.Chapter01 != null
                              && _ctrl.Session.Chapter01.CurrentMap == Chapter01MapId.Map2_KharDunCavern;

        public Transform Hero
        {
            get
            {
                var live = _ctrl != null ? _ctrl.LiveHeroTransform : null;
                if (live != null) return live;
                if (_fallbackHeroAnchor != null && _ctrl?.Session != null)
                {
                    _fallbackHeroAnchor.position = PlanetSurfaceRenderer.TileToWorldPos(
                        _ctrl.Session.HeroWorldX, _ctrl.Session.HeroWorldZ, 0f);
                    _fallbackHeroAnchor.rotation = Quaternion.Euler(0f, _ctrl.Session.HeroYawDegrees, 0f);
                }
                return _fallbackHeroAnchor;
            }
        }

        public Transform Partner => null;

        public float CameraYawDegrees => Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;

        public bool TryGetBaseWorldPosition(out float worldX, out float worldZ)
        {
            worldX = 0f;
            worldZ = 0f;
            var grid = _ctrl?.Session?.ActiveGrid;
            if (grid == null) return false;

            for (int tz = -StructureScanRadius; tz <= StructureScanRadius; tz++)
            {
                for (int tx = -StructureScanRadius; tx <= StructureScanRadius; tx++)
                {
                    var cell = grid.PeekTile(tx, tz);
                    if (cell.Structure != null && string.Equals(cell.Structure.BuildingId, "base_hub", StringComparison.OrdinalIgnoreCase))
                    {
                        worldX = tx * PlanetSurfaceRenderer.TileScale;
                        worldZ = tz * PlanetSurfaceRenderer.TileScale;
                        return true;
                    }
                }
            }
            return true;
        }

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null || _ctrl?.Session == null) return;
            var s = _ctrl.Session;
            var grid = s.ActiveGrid;

            bool hasBaseMarker = false;
            if (grid != null)
            {
                string pid = s.ActivePlanet?.PlanetId ?? "planet_terra_verde";
                int centerX = Mathf.Clamp(Mathf.RoundToInt(s.HeroWorldX), -HalfTiles, HalfTiles);
                int centerZ = Mathf.Clamp(Mathf.RoundToInt(s.HeroWorldZ), -HalfTiles, HalfTiles);
                int loadedChunks = grid.LoadedChunkCount;
                int modifiedChunks = grid.ModifiedChunkCount;
                float now = Application.isPlaying ? Time.unscaledTime : 0f;

                // Evita 58k chamadas PeekTile/s a 10 Hz no raio 120; re-varre ao trocar planeta, mover, alterar chunks ou a cada 1s em PlayMode.
                bool needsRescan = !Application.isPlaying
                                   || !string.Equals(pid, _structCachePlanetId, StringComparison.Ordinal)
                                   || Math.Abs(centerX - _structCacheCenterX) >= StructureCacheMoveThresholdTiles
                                   || Math.Abs(centerZ - _structCacheCenterZ) >= StructureCacheMoveThresholdTiles
                                   || loadedChunks != _structCacheLoadedChunks
                                   || modifiedChunks != _structCacheModifiedChunks
                                   || now >= _nextStructScanTime;

                if (needsRescan)
                {
                    _structCachePlanetId = pid;
                    _structCacheCenterX = centerX;
                    _structCacheCenterZ = centerZ;
                    _structCacheLoadedChunks = loadedChunks;
                    _structCacheModifiedChunks = modifiedChunks;
                    _nextStructScanTime = now + StructureCacheRefreshSeconds;
                    _cachedStructMarkers.Clear();
                    _cachedHasBaseMarker = false;

                    int minX = Mathf.Max(-HalfTiles, centerX - StructureScanRadius);
                    int maxX = Mathf.Min(HalfTiles, centerX + StructureScanRadius);
                    int minZ = Mathf.Max(-HalfTiles, centerZ - StructureScanRadius);
                    int maxZ = Mathf.Min(HalfTiles, centerZ + StructureScanRadius);

                    var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int tz = minZ; tz <= maxZ; tz++)
                    {
                        for (int tx = minX; tx <= maxX; tx++)
                        {
                            var cell = grid.PeekTile(tx, tz);
                            if (cell.Structure == null || cell.Structure.Kind == StructureKind.None) continue;
                            string bid = cell.Structure.BuildingId ?? "";
                            if (string.IsNullOrEmpty(bid) || bid == "bridge") continue;

                            string dedupKey = bid + "_" + (tx / 3) + "_" + (tz / 3);
                            if (!seenIds.Add(dedupKey)) continue;

                            float wx = tx * PlanetSurfaceRenderer.TileScale;
                            float wz = tz * PlanetSurfaceRenderer.TileScale;
                            if (string.Equals(bid, "base_hub", StringComparison.OrdinalIgnoreCase))
                            {
                                _cachedHasBaseMarker = true;
                                _cachedStructMarkers.Add(new KharDunHudMinimap.Marker
                                {
                                    Kind = KharDunHudMinimap.MarkerKind.Base,
                                    WorldX = wx,
                                    WorldZ = wz,
                                    Label = "BASE"
                                });
                            }
                            else if (string.Equals(bid, "hangar_building", StringComparison.OrdinalIgnoreCase)
                                     || string.Equals(bid, "starship_pad", StringComparison.OrdinalIgnoreCase))
                            {
                                _cachedStructMarkers.Add(new KharDunHudMinimap.Marker
                                {
                                    Kind = KharDunHudMinimap.MarkerKind.Exit,
                                    WorldX = wx,
                                    WorldZ = wz,
                                    Label = string.Equals(bid, "hangar_building", StringComparison.OrdinalIgnoreCase) ? "HANGAR" : "NAVE"
                                });
                            }
                            else
                            {
                                _cachedStructMarkers.Add(new KharDunHudMinimap.Marker
                                {
                                    Kind = KharDunHudMinimap.MarkerKind.Checkpoint,
                                    WorldX = wx,
                                    WorldZ = wz
                                });
                            }
                        }
                    }
                }

                hasBaseMarker = _cachedHasBaseMarker;
                for (int i = 0; i < _cachedStructMarkers.Count; i++)
                    into.Add(_cachedStructMarkers[i]);
            }

            if (!hasBaseMarker && !s.IsActivePlanetConquered)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = 0f,
                    WorldZ = 0f,
                    Label = LocalizationCatalog.T("POUSAR NAVE-MÃE", "LAND MOTHERSHIP", GameSettingsManager.CurrentLanguage)
                });
            }

            // Baús de tesouro ainda fechados neste planeta
            string planetId = s.IsInChapter01KharDun
                ? "planet_khardun"
                : (s.ActivePlanet != null ? s.ActivePlanet.PlanetId : "planet_terra_verde");
            var chests = TreasureChestCatalog.GetChestsForPlanet(planetId);
            if (chests != null)
            {
                int added = 0;
                for (int i = 0; i < chests.Count && added < 24; i++)
                {
                    var ch = chests[i];
                    if (ch == null) continue;
                    if (s.TreasureChests != null && s.TreasureChests.IsOpened(ch.ChestId)) continue;
                    into.Add(new KharDunHudMinimap.Marker
                    {
                        Kind = KharDunHudMinimap.MarkerKind.Chest,
                        WorldX = ch.WorldX,
                        WorldZ = ch.WorldZ
                    });
                    added++;
                }
            }

            // Unidades em combate tático/arena
            if ((s.CurrentMode == GameModeState.TacticalCombat || s.CurrentMode == GameModeState.PvPArena)
                && s.Combat != null && s.Combat.Units != null)
            {
                for (int i = 0; i < s.Combat.Units.Count; i++)
                {
                    var u = s.Combat.Units[i];
                    if (u == null || !u.IsAlive) continue;
                    into.Add(new KharDunHudMinimap.Marker
                    {
                        Kind = u.IsPlayerTeam ? KharDunHudMinimap.MarkerKind.Ally : KharDunHudMinimap.MarkerKind.Enemy,
                        WorldX = u.Position.X * PlanetSurfaceRenderer.TileScale,
                        WorldZ = u.Position.Z * PlanetSurfaceRenderer.TileScale
                    });
                }
            }
            else if (s.CurrentMode == GameModeState.FreeRoamArenaCombat
                     && s.ArenaCombat != null && s.ArenaCombat.Combatants != null)
            {
                for (int i = 0; i < s.ArenaCombat.Combatants.Count; i++)
                {
                    var c = s.ArenaCombat.Combatants[i];
                    if (c == null || !c.IsAlive) continue;
                    into.Add(new KharDunHudMinimap.Marker
                    {
                        Kind = c.IsPlayerTeam ? KharDunHudMinimap.MarkerKind.Ally : KharDunHudMinimap.MarkerKind.Enemy,
                        WorldX = c.PositionX * PlanetSurfaceRenderer.TileScale,
                        WorldZ = c.PositionZ * PlanetSurfaceRenderer.TileScale
                    });
                }
            }
        }
    }

    /// <summary>
    /// Interface unificada AAA de Terra Nova e planetas colonizáveis (100% paridade com Khar-Dûn, Vael-Mora e Mundo dos Sonhos):
    /// Cartão do Herói (topo-esquerdo) + Party Frame + Barra Líquida HP/MP/EXP + 8 Skills da Classe + Atalhos +
    /// Minimapa Holográfico com Teletransporte à Nave-Mãe + Rastreador AAA de Missões (abaixo do minimapa) +
    /// Dock Lateral de Consumíveis + Prompt [F] 3D Flutuante + Modais de Colônia/Sistemas.
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        private GameBootstrapController _ctrl;
        private Font _font;

        private const string IconCloseResourcePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";

        private GameObject _hudCanvasObj;
        private GameObject _compactHudRoot;
        private GameObject _orbitalPanel;
        private GameObject _drawerPanel;
        private Transform _drawerContent;
        private Text _drawerTitle;
        private Text _orbitalDetailText;
        private GameObject _orbitalSkipDevBtn;

        private TerraNovaMinimapSceneSource _minimapSource;
        private Transform _heroMinimapAnchor;
        private VitalCrystalHintOverlay _lowHpHints;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private float _partyHudRefreshTimer;

        private HudTab _openTab = HudTab.None;
        private int _missionSubTab; // 0 = História Principal, 1 = Secundárias & Classes, 2 = Diárias
        private bool _hudBuilt;
        public CompactSceneVitalsAndClassBarHud CompactHud { get; private set; }
        public KharDunHudMinimap UnifiedMinimap { get; private set; }
        public HudQuestTrackerCard QuestTrackerCard { get; private set; }
        public HudSideItemsDock SideItemsDock { get; private set; }
        public HudPartyFrame PartyFrame { get; private set; }
        public PartnerAiControlPanel PartnerAiPanel { get; private set; }
        public CombatTargetHeaderHud TargetHeaderHud { get; private set; }
        public Transform HudCanvasRoot => _hudCanvasObj != null ? _hudCanvasObj.transform : null;
        public WalkGridNavGraph ActiveMinimapNav => _minimapSource?.Nav;

        public void Initialize(GameBootstrapController controller, bool deferBuild = false)
        {
            _ctrl = controller;
            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 16);

            EnsureEventSystem();
            if (!deferBuild)
                EnsureHudBuilt();
        }

        private void EnsureHudBuilt()
        {
            if (_hudBuilt) return;
            _hudBuilt = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            BuildCanvasHierarchy();
            if (Application.isPlaying)
                Debug.Log($"[Boot] HUD.LazyBuild: {sw.ElapsedMilliseconds} ms");
            RefreshAll();
        }

        private static void EnsureEventSystem()
        {
            // Um único caminho: reaproveita o EventSystem que já existir (o da cena ou o que o painel de saves criou).
            UguiEventSystemBootstrap.Ensure();
        }

        private void SyncCompactHudVisibility(bool gameplayVisible, bool isOrbital)
        {
            bool showCompact = gameplayVisible && !isOrbital;
            if (_compactHudRoot != null && _compactHudRoot.activeSelf != showCompact)
                _compactHudRoot.SetActive(showCompact);
            if (CompactHud != null && CompactHud.enabled != showCompact)
                CompactHud.enabled = showCompact;
        }

        public void SetGameplayHudVisible(bool visible)
        {
            if (visible && !_hudBuilt)
                EnsureHudBuilt();
            if (!visible && !_hudBuilt)
                return;
            if (_hudCanvasObj != null && _hudCanvasObj.activeSelf != visible)
                _hudCanvasObj.SetActive(visible);
            bool isOrbital = _ctrl?.Session != null && _ctrl.Session.CurrentMode == GameModeState.OrbitalCombat;
            SyncCompactHudVisibility(visible, isOrbital);
            if (!visible)
            {
                _worldPrompt.Tick(null, Vector3.zero, null, false, 1f);
                if (UnifiedMinimap != null && UnifiedMinimap.Mode == KharDunMinimapMode.Expanded)
                    UnifiedMinimap.SetMode(KharDunMinimapMode.Corner);
                if (PartnerAiPanel != null && PartnerAiPanel.IsOpen)
                    PartnerAiPanel.Close();
            }
        }

        public bool IsGameplayHudVisible => _hudCanvasObj != null && _hudCanvasObj.activeSelf;

        private void OnDestroy()
        {
            if (_lowHpHints != null)
                _lowHpHints.OnBaseHealRevealRequested -= RevealBaseOnMinimapFromLowHp;
            if (PartyFrame != null)
                PartyFrame.Clicked -= TogglePartnerAiPanel;
            PlanetDiscover.Presentation.Input.UIInputBlocker.SetModalOpen("HudSystemsModal", false);
            GameCursorTheme.SetUiPointerRequired("HudSystemsModal", false);
            _worldPrompt.Dispose();
        }

        private void Update()
        {
            if (!IsGameplayHudVisible || _ctrl == null || _ctrl.Session == null) return;
            SyncCompactHudVisibility(true, _ctrl.Session.CurrentMode == GameModeState.OrbitalCombat);
            RefreshPartyHud(force: false);
            UpdateWorldInteractPrompt(Time.unscaledDeltaTime);
        }

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("TerraNovaUnifiedHudCanvas");
            _hudCanvasObj = canvasGo;
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var session = _ctrl != null ? _ctrl.Session : null;

            // 1) HUD Unificado Padrão AAA (idêntico a Khar-Dûn, Vael-Mora e Mundo dos Sonhos):
            //    Encapsulado em CompactHudLayer para ocultar limpo durante Combate Orbital.
            _compactHudRoot = new GameObject("CompactHudLayer", typeof(RectTransform));
            _compactHudRoot.transform.SetParent(canvasGo.transform, false);
            var compactRt = (RectTransform)_compactHudRoot.transform;
            compactRt.anchorMin = Vector2.zero;
            compactRt.anchorMax = Vector2.one;
            compactRt.offsetMin = Vector2.zero;
            compactRt.offsetMax = Vector2.zero;

            CompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                         ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            CompactHud.Initialize(_compactHudRoot.transform, session, _font, showSkillSlots: true);

            // 2) Barra de Alvo / Boss no topo central (ativa apenas durante combate)
            TargetHeaderHud = gameObject.GetComponent<CombatTargetHeaderHud>()
                              ?? gameObject.AddComponent<CombatTargetHeaderHud>();
            TargetHeaderHud.Initialize(canvasGo.transform, _font);
            TargetHeaderHud.Hide();

            // 3) Trilho Direito Padrão AAA: Minimapa Holográfico + Teletransporte Nave-Mãe +
            //    Rastreador Cósmico de Missões abaixo do Minimapa + Dock de Consumíveis & Câmera
            LowHpBloodOverlay.Ensure().BindSession(session);

            var anchorGo = new GameObject("TerraNovaHeroMinimapAnchor");
            anchorGo.transform.SetParent(transform, false);
            _heroMinimapAnchor = anchorGo.transform;
            _minimapSource = new TerraNovaMinimapSceneSource(_ctrl, _heroMinimapAnchor);
            UnifiedMinimap = KharDunHudMinimap.Build(canvasGo.transform, _font, _minimapSource);
            UnifiedMinimap?.SetTeleportToShipHandler(
                () => _ctrl?.ReturnToMotherShipScene(),
                () => _ctrl?.Session?.Journey != null && _ctrl.Session.Journey.IsBeamToMotherShipUnlocked);

            QuestTrackerCard = HudQuestTrackerCard.MountBelowMinimapRightRail(
                canvasGo.transform,
                session,
                _font,
                onOpenJournal: () => _ctrl?.BuildShortcutHost()?.ToggleJournal?.Invoke(),
                onClaimFeedback: ShowSurfaceToast,
                sceneObjectiveFallbackProvider: BuildTerraNovaSceneObjectiveFallback);

            SideItemsDock = HudSideItemsDock.Build(
                canvasGo.transform,
                _font,
                session,
                () => _ctrl != null ? _ctrl.BuildShortcutHost() : null,
                ShowSurfaceToast);

            // Conecta o aviso único de vida baixa à revelação da Base no minimapa (idêntico a Khar-Dûn e Vael-Mora)
            var hints = CompactHud.CrystalHints;
            if (hints != null && hints != _lowHpHints)
            {
                if (_lowHpHints != null) _lowHpHints.OnBaseHealRevealRequested -= RevealBaseOnMinimapFromLowHp;
                _lowHpHints = hints;
                _lowHpHints.OnBaseHealRevealRequested += RevealBaseOnMinimapFromLowHp;
            }
            if (GameSettingsManager.BaseHealHintTriggeredOnce)
                RevealBaseOnMinimapFromLowHp();

            // 4) Barra Lateral da Party padrão (logo abaixo do cartão do herói) + Controle de IA [Y]
            PartyFrame = HudPartyFrame.Build(canvasGo.transform);
            PartyFrame.Clicked += TogglePartnerAiPanel;

            PartnerAiPanel = gameObject.GetComponent<PartnerAiControlPanel>()
                             ?? gameObject.AddComponent<PartnerAiControlPanel>();
            PartnerAiPanel.Build(transform);
            PartnerAiPanel.SettingsChanged += _ => RefreshPartyHud(force: true);

            // 5) Prompt [F] 3D Flutuante oficial (sobre a construção/baú no mundo — sem caixa fixa colidindo com a barra de skills!)
            _worldPrompt.Ensure(canvasGo.transform, _font, () =>
            {
                if (_ctrl == null || _ctrl.Session == null || _ctrl.IsAnyOverlayOrBuildMenuOpen) return;
                _ctrl.TryOpenNearbyTreasureChest();
                _ctrl.InteractWithNearbyBuilding();
            });

            // 6) Modais de Sistemas de Colônia / Combate Orbital + Atalhos Universais
            //    (Toda a interface legada UGUI — barra superior, minimapa antigo, CombatBar, FreeRoamArenaBar e CharacterSheetModal — foi removida!)
            BuildOrbitalMarshalPanel(canvasGo.transform);
            BuildSideDrawer(canvasGo.transform);

            var shortcutsMenu = canvasGo.GetComponentInChildren<HudShortcutsMenu>(true) ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(() => _ctrl != null ? _ctrl.BuildShortcutHost() : null);

            RefreshPartyHud(force: true);
        }

        private string BuildTerraNovaSceneObjectiveFallback()
        {
            var s = _ctrl?.Session;
            if (s == null || s.ActivePlanet == null) return "";
            var rec = s.ActivePlanetConquestRecord;
            if (rec == null) return "";
            if (!rec.IsConquered)
                return PlanetConquestManager.GetNextObjectiveText(s.ActivePlanet, rec);
            return LocalizationCatalog.T(
                $"Colônia {s.ActivePlanet.Name} ativa (Nv.{rec.ColonyLevel}). Aperte [B] para construir ou evoluir a base.",
                $"{s.ActivePlanet.Name} colony active (Lv.{rec.ColonyLevel}). Press [B] to build or upgrade your base.",
                GameSettingsManager.CurrentLanguage);
        }

        private void RevealBaseOnMinimapFromLowHp()
        {
            if (UnifiedMinimap == null || _minimapSource == null) return;
            if (_minimapSource.TryGetBaseWorldPosition(out float bx, out float bz))
                UnifiedMinimap.RevealAndMarkBase(bx, bz);
        }

        private void ShowSurfaceToast(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return;
            if (_ctrl?.ExclusiveUI?.Feedback != null)
                _ctrl.ExclusiveUI.Feedback.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.4f);
            else
                _ctrl?.Session?.Log(msg);
        }

        public void TogglePartnerAiPanel()
        {
            if (!_hudBuilt) EnsureHudBuilt();
            if (PartnerAiPanel == null || _ctrl?.Session == null) return;
            if (PartnerAiPanel.IsOpen)
            {
                PartnerAiPanel.Close();
                return;
            }
            var settings = _ctrl.Session.Chapter01Trilogy?.PartnerAi ?? new PartnerAiSettings();
            PartnerAiPanel.Open(settings, BuildPartyMemberViews(includeLeader: true));
        }

        public bool TryClosePartnerAiPanel()
        {
            if (PartnerAiPanel != null && PartnerAiPanel.IsOpen)
            {
                PartnerAiPanel.Close();
                return true;
            }
            return false;
        }

        private List<PartyMemberView> BuildPartyMemberViews(bool includeLeader)
        {
            var list = new List<PartyMemberView>(4);
            var s = _ctrl?.Session;
            var squad = s?.PlayerSquad;
            if (squad == null || squad.Count == 0) return list;

            bool female = s.Journey != null && s.Journey.HeroIsFemale;
            string heroPortraitId = s.HeroPortraitId;
            string heroName = !string.IsNullOrWhiteSpace(s.Journey?.HeroName)
                ? s.Journey.HeroName.Trim()
                : (squad[0] != null && !string.IsNullOrWhiteSpace(squad[0].Name)
                    ? squad[0].Name.Trim()
                    : LocalizationCatalog.T("Portador", "Bearer", GameSettingsManager.CurrentLanguage));

            int start = includeLeader ? 0 : 1;
            for (int i = start; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u == null) continue;
                bool isLeader = i == 0;
                bool isProtag = PartyLeaderSwitchRules.IsProtagonistUnit(u);
                bool unitFemale = PartyLeaderSwitchRules.ResolveUnitIsFemale(u, female);
                string portraitKey = PartyPortraitResolver.ResolveKey(u, heroPortraitId, unitFemale, s.Avatar, i);
                string name = isProtag ? heroName : (!string.IsNullOrWhiteSpace(u.Name) ? u.Name.Trim() : PartyCompanionIds.ValeriusDisplayName);
                string role = isProtag
                    ? ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(unitFemale)
                    : (!string.IsNullOrWhiteSpace(u.ArcanaClassId) ? PartyCompanionLore.Title(u.ArcanaClassId) : u.ActiveJob.ToString());
                if (isLeader) role = LocalizationCatalog.T("Líder", "Leader", GameSettingsManager.CurrentLanguage) + " · " + role;

                Texture portraitTex = CharacterPortraitView.LoadForDialogueSpeaker(portraitKey, name, fallbackToHero: false);
                string roleIcon = PartyLeaderSwitchRules.ResolveRoleIconForUnit(u);

                list.Add(new PartyMemberView
                {
                    MemberId = !string.IsNullOrWhiteSpace(u.UnitId) ? u.UnitId : ("member_" + i),
                    Name = name,
                    Role = role,
                    Hp = Mathf.Max(0, u.CurrentHp),
                    MaxHp = Mathf.Max(1, u.MaxHp),
                    Mp = Mathf.Max(0, u.CurrentMp),
                    MaxMp = Mathf.Max(1, u.MaxMp),
                    IsLeader = isLeader,
                    IsDowned = u.IsDowned || u.CurrentHp <= 0,
                    Portrait = portraitTex,
                    PortraitKey = portraitKey,
                    RoleIcon = roleIcon,
                    Hunger01 = isLeader ? u.Hunger01 : 1f,
                    Thirst01 = isLeader ? u.Thirst01 : 1f,
                    HasSurvivalData = isLeader,
                    DiedFromSurvival = isLeader && u.DiedFromStarvationOrDehydration,
                    Level = u.Level,
                    Buffs = HudPartyFrame.CollectBuffs(u)
                });
            }
            return list;
        }

        private void RefreshPartyHud(bool force)
        {
            if (PartyFrame == null || _ctrl?.Session == null) return;
            if (!force)
            {
                _partyHudRefreshTimer -= Time.unscaledDeltaTime;
                if (_partyHudRefreshTimer > 0f) return;
            }
            _partyHudRefreshTimer = 0.14f;

            var settings = _ctrl.Session.Chapter01Trilogy?.PartnerAi ?? new PartnerAiSettings();
            var companions = BuildPartyMemberViews(includeLeader: false);
            bool show = companions.Count > 0 && IsGameplayHudVisible && _ctrl.Session.CurrentMode != GameModeState.OrbitalCombat;
            PartyFrame.SetVisible(show);
            if (show)
                PartyFrame.Refresh(companions, settings.Mode);

            if (PartnerAiPanel != null && PartnerAiPanel.IsOpen)
                PartnerAiPanel.RefreshMembers(BuildPartyMemberViews(includeLeader: true));
        }

        private void UpdateWorldInteractPrompt(float dt)
        {
            if (_ctrl == null || _ctrl.Session == null) return;
            bool canShow = IsGameplayHudVisible
                           && _ctrl.Session.CurrentMode == GameModeState.FarmAndExplore
                           && !_ctrl.IsAnyOverlayOrBuildMenuOpen;
            Vector3 worldPos = Vector3.zero;
            string label = "";
            bool hasTarget = canShow && _ctrl.TryGetNearbyInteractableWorldPosition(out worldPos, out label);
            string promptText = hasTarget ? WorldInteractPromptView.CurrentInteractText(label, socketIsName: false) : "";
            _worldPrompt.SetAccentOverride(null);
            _worldPrompt.Tick(Camera.main, hasTarget ? worldPos : Vector3.zero, promptText, hasTarget, dt);
        }

        private void BuildOrbitalMarshalPanel(Transform root)
        {
            _orbitalPanel = CreatePanel(root, "OrbitalMarshalPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(980f, 156f), new Color(0.055f, 0.050f, 0.042f, 0.94f));

            _orbitalDetailText = CreateText(_orbitalPanel.transform, "OrbitalDetail", "Órbita do Planeta...", 17, TextAnchor.UpperLeft,
                new Vector2(0f, 0.38f), new Vector2(1f, 1f), new Vector2(16f, 4f), new Vector2(-16f, -10f));

            var row = new GameObject("OrbitalButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(_orbitalPanel.transform, false);
            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0.38f);
            rt.offsetMin = new Vector2(12f, 8f);
            rt.offsetMax = new Vector2(-12f, -4f);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            CreateButton(row.transform, "Configurar Frota (Hangar)", new Color(0.32f, 0.27f, 0.18f), () => ToggleTab(HudTab.Hangar));
            CreateButton(row.transform, "Assistir Batalha 3D (Autônoma)", new Color(0.20f, 0.50f, 0.36f), () => _ctrl.StartOrbitalSimulation3D());
            _orbitalSkipDevBtn = CreateButton(row.transform, "[DEV] Pular Direto p/ Resultado", new Color(0.56f, 0.32f, 0.16f), () => _ctrl.SkipOrbitalToResult()).gameObject;
            _orbitalSkipDevBtn.SetActive(DevModeController.IsDevModeEnabled);
            CreateButton(row.transform, "Pousar no Planeta / Concluir", new Color(0.28f, 0.44f, 0.64f), () => _ctrl.ConfirmOrbitalLandingOrRetreat());

            _orbitalPanel.SetActive(false);
        }

        private GameObject _drawerBackdrop;

        /// <summary>
        /// Painéis de sistema (Missões/Crônicas, Inventário, Jobs, Base, Comércio, Animais, PvP, Hangar) num modal
        /// central único: fundo escurecido (clique fora fecha), moldura dourada dupla, faixa de cabeçalho,
        /// botão fechar e [ESC]. Âncoras proporcionais = responsivo de 1280×720 a ultrawide.
        /// Substitui a gaveta lateral crua do layout antigo.
        /// </summary>
        private void BuildSideDrawer(Transform root)
        {
            _drawerBackdrop = new GameObject("SystemsModalBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            _drawerBackdrop.transform.SetParent(root, false);
            var brt = (RectTransform)_drawerBackdrop.transform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            _drawerBackdrop.GetComponent<Image>().color = new Color(0.025f, 0.022f, 0.018f, 0.66f);
            var bbtn = _drawerBackdrop.GetComponent<Button>();
            bbtn.transition = Selectable.Transition.None;
            bbtn.onClick.AddListener(() => ToggleTab(HudTab.None));
            _drawerBackdrop.SetActive(false);

            _drawerPanel = new GameObject("SystemsModal", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
            _drawerPanel.transform.SetParent(root, false);
            var prt = (RectTransform)_drawerPanel.transform;
            prt.anchorMin = new Vector2(0.22f, 0.09f);
            prt.anchorMax = new Vector2(0.78f, 0.91f);
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;
            _drawerPanel.GetComponent<Image>().color = new Color(0.055f, 0.050f, 0.042f, 0.97f);
            var outline = _drawerPanel.GetComponent<Outline>();
            outline.effectColor = new Color(0.86f, 0.68f, 0.30f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            var shadow = _drawerPanel.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(0f, -10f);

            // Filete interno ciano (segunda moldura)
            var inner = new GameObject("InnerFrame", typeof(RectTransform), typeof(Image), typeof(Outline));
            inner.transform.SetParent(_drawerPanel.transform, false);
            var irt = (RectTransform)inner.transform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(6f, 6f);
            irt.offsetMax = new Vector2(-6f, -6f);
            var iimg = inner.GetComponent<Image>();
            iimg.color = new Color(0f, 0f, 0f, 0f);
            iimg.raycastTarget = false;
            var iol = inner.GetComponent<Outline>();
            iol.effectColor = new Color(0.30f, 0.80f, 0.95f, 0.35f);
            iol.effectDistance = new Vector2(1f, -1f);

            // Faixa de cabeçalho
            var header = new GameObject("HeaderBand", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(_drawerPanel.transform, false);
            var hrt = (RectTransform)header.transform;
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.offsetMin = new Vector2(8f, -62f);
            hrt.offsetMax = new Vector2(-8f, -8f);
            var himg = header.GetComponent<Image>();
            himg.color = new Color(0.11f, 0.095f, 0.075f, 0.96f);
            himg.raycastTarget = false;
            var accent = new GameObject("HeaderAccent", typeof(RectTransform), typeof(Image));
            accent.transform.SetParent(header.transform, false);
            var art = (RectTransform)accent.transform;
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(1f, 0f);
            art.pivot = new Vector2(0.5f, 0f);
            art.sizeDelta = new Vector2(0f, 2f);
            var aimg = accent.GetComponent<Image>();
            aimg.color = new Color(0.86f, 0.68f, 0.30f, 0.9f);
            aimg.raycastTarget = false;

            _drawerTitle = CreateText(header.transform, "DrawerTitle", "Painel", 24, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-70f, 0f));
            _drawerTitle.color = new Color(0.98f, 0.88f, 0.62f);
            _drawerTitle.fontStyle = FontStyle.Bold;
            _drawerTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _drawerTitle.resizeTextForBestFit = true;
            _drawerTitle.resizeTextMinSize = 14;
            _drawerTitle.resizeTextMaxSize = 24;

            var closeTex = Resources.Load<Texture2D>(IconCloseResourcePath);
            var closeBtn = CreateButton(header.transform, closeTex != null ? "" : "X", new Color(0.52f, 0.16f, 0.18f, 0.95f), () => ToggleTab(HudTab.None),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-52f, -20f), new Vector2(-12f, 20f));
            closeBtn.gameObject.name = "Btn_Close";
            var cb = closeBtn.colors;
            cb.highlightedColor = new Color(1f, 0.55f, 0.55f);
            cb.pressedColor = new Color(0.7f, 0.25f, 0.25f);
            closeBtn.colors = cb;
            var closeLbl = closeBtn.GetComponentInChildren<Text>();
            if (closeLbl != null)
            {
                closeLbl.fontSize = 18;
                closeLbl.fontStyle = FontStyle.Bold;
                if (closeTex != null) closeLbl.enabled = false;
            }
            if (closeTex != null)
            {
                var iconGo = new GameObject("CloseIcon", typeof(RectTransform), typeof(RawImage));
                iconGo.transform.SetParent(closeBtn.transform, false);
                var iconRt = (RectTransform)iconGo.transform;
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = Vector2.zero;
                iconRt.sizeDelta = new Vector2(20f, 20f);
                var iconImg = iconGo.GetComponent<RawImage>();
                iconImg.texture = closeTex;
                iconImg.color = Color.white;
                iconImg.raycastTarget = false;
            }

            var scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(_drawerPanel.transform, false);
            var srt = (RectTransform)scrollGo.transform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.offsetMin = new Vector2(22f, 18f);
            srt.offsetMax = new Vector2(-22f, -74f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var crt = (RectTransform)contentGo.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;
            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 8f;
            vl.padding = new RectOffset(4, 4, 4, 12);
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = crt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;

            _drawerContent = contentGo.transform;
            _drawerPanel.SetActive(false);
        }

        public void RefreshInteractPrompt()
        {
            if (!_hudBuilt) return;
            UpdateWorldInteractPrompt(0f);
        }

        private bool IsPlanetaryBaseTabBlocked(HudTab tab)
        {
            if (tab != HudTab.BaseUpgrades && tab != HudTab.Animals)
                return false;
            if (_ctrl?.Session == null)
                return false;
            return !_ctrl.Session.CanAccessPlanetaryBase(DevModeController.IsDevModeEnabled);
        }

        private void NotifyPlanetaryBaseLocked()
        {
            const string msg = "Tela da Base Planetária reservada! Conquiste seu 1º planeta na galáxia para desbloquear Colônia & Produção.";
            _ctrl?.Session?.Log(msg);
            _ctrl?.ExclusiveUI?.Feedback?.ShowToast(msg, PlanetDiscover.Presentation.UI.CombatFeedbackStyle.AchievementToast, 3.2f);
        }

        public void OpenTabIfClosed(HudTab tab)
        {
            if (tab == HudTab.None) return;
            if (IsPlanetaryBaseTabBlocked(tab))
            {
                NotifyPlanetaryBaseLocked();
                return;
            }
            if (!_hudBuilt) EnsureHudBuilt();
            if (_openTab != tab)
            {
                _openTab = tab;
                SetSystemsModalOpen(true);
            }
            RefreshDrawerContent();
        }

        public void ToggleTab(HudTab tab)
        {
            if (tab == HudTab.None && !_hudBuilt) return;
            if (tab != HudTab.None && _openTab != tab && IsPlanetaryBaseTabBlocked(tab))
            {
                NotifyPlanetaryBaseLocked();
                return;
            }
            if (tab != HudTab.None && !_hudBuilt) EnsureHudBuilt();
            _openTab = (_openTab == tab || tab == HudTab.None) ? HudTab.None : tab;
            SetSystemsModalOpen(_openTab != HudTab.None);
            RefreshDrawerContent();
        }

        public bool IsSystemsModalOpen => _drawerPanel != null && _drawerPanel.activeSelf;

        private void SetSystemsModalOpen(bool open)
        {
            if (_drawerBackdrop != null)
            {
                _drawerBackdrop.SetActive(open);
                if (open) _drawerBackdrop.transform.SetAsLastSibling();
            }
            if (_drawerPanel != null)
            {
                _drawerPanel.SetActive(open);
                if (open) _drawerPanel.transform.SetAsLastSibling();
            }
            PlanetDiscover.Presentation.Input.UIInputBlocker.SetModalOpen("HudSystemsModal", open);
            GameCursorTheme.SetUiPointerRequired("HudSystemsModal", open);
        }


        public void RefreshAll()
        {
            if (!_hudBuilt) return;
            if (_ctrl == null || _ctrl.Session == null) return;
            var s = _ctrl.Session;

            bool isOrbital = s.CurrentMode == GameModeState.OrbitalCombat;
            SyncCompactHudVisibility(IsGameplayHudVisible, isOrbital);
            if (CompactHud != null && IsGameplayHudVisible && !isOrbital)
                CompactHud.Refresh(s);
            if (UnifiedMinimap != null)
                UnifiedMinimap.Rebake(force: false);
            if (QuestTrackerCard != null)
                QuestTrackerCard.Refresh(s);
            if (SideItemsDock != null)
                SideItemsDock.Bind(s, () => _ctrl != null ? _ctrl.BuildShortcutHost() : null, ShowSurfaceToast);
            RefreshPartyHud(force: true);

            bool isBattleMode = s.CurrentMode == GameModeState.TacticalCombat || s.CurrentMode == GameModeState.PvPArena;
            bool isFreeArena = s.CurrentMode == GameModeState.FreeRoamArenaCombat && s.ArenaCombat != null;
            if (_orbitalSkipDevBtn != null) _orbitalSkipDevBtn.SetActive(DevModeController.IsDevModeEnabled);
            if (_orbitalPanel != null) _orbitalPanel.SetActive(isOrbital);
            RefreshInteractPrompt();

            if (isFreeArena && TargetHeaderHud != null)
            {
                TargetHeaderHud.RefreshForArena(s.ArenaCombat, s.ArenaLeaderUnitId, s.ArenaSelectedTargetId);
            }
            else if (isBattleMode && TargetHeaderHud != null)
            {
                TargetHeaderHud.RefreshForTacticalCombat(s.Combat, null, _ctrl.ActiveCombatUnitId);
            }
            else if (TargetHeaderHud != null)
            {
                TargetHeaderHud.Hide();
            }

            if (isOrbital && s.ActiveOrbitalBattle != null && _orbitalDetailText != null)
            {
                var ob = s.ActiveOrbitalBattle;
                int pAlive = ob.Actors.FindAll(a => a.IsPlayerFleet && a.IsAlive).Count;
                int eAlive = ob.Actors.FindAll(a => !a.IsPlayerFleet && a.IsAlive).Count;
                string phaseTxt = ob.Phase == OrbitalBattlePhase.MarshalBriefing
                    ? "MARECHAL: Configure suas naves no Hangar e inicie a simulação 3D ou pule para o resultado!"
                    : ob.Phase == OrbitalBattlePhase.Simulating3D
                        ? $"COMBATE AUTÔNOMO 3D EM ANDAMENTO ({ob.ElapsedSeconds:0.0}s)..."
                        : (ob.PlayerVictory ? "VITÓRIA ORBITAL! Pouso em terra liberado!" : "DERROTA ORBITAL! Frota recuando...");
                _orbitalDetailText.text = $"Órbita de {ob.TargetPlanetName} · Aliadas Vivas: {pAlive} vs Inimigas Vivas: {eAlive}\n" +
                                          $"Triângulo: Caça (Infantaria) > Bombardeiro (Tanque) > Artilharia (Longo Alcance) > Caça\n{phaseTxt}";
            }

            if (_drawerPanel != null && _drawerPanel.activeSelf) RefreshDrawerContent();
        }

        private void RefreshDrawerContent()
        {
            if (_drawerContent == null) return;
            foreach (Transform c in _drawerContent) Destroy(c.gameObject);

            var s = _ctrl != null ? _ctrl.Session : null;
            if (s == null) return;
            switch (_openTab)
            {
                case HudTab.InventoryCraft:
                    if (s.Inventory == null || s.PlayerSquad == null || s.PlayerSquad.Count == 0) break;
                    s.Inventory.MigratePetsFromBag();
                    s.Inventory.MigrateFarmItemsFromBag();
                    s.Inventory.MigrateHistoricalItemsFromBag();
                    var activeHero = s.PlayerSquad.Find(x => x != null && x.UnitId == _ctrl.SelectedJobsUnitId)
                                     ?? s.PlayerSquad.Find(x => x != null);
                    if (activeHero == null) break;
                    int regularBagStackCount = CountRegularBagStacks(s.Inventory);
                    _drawerTitle.text = $"Inventário ({regularBagStackCount}/{s.Inventory.MaxSlots}) & Equipamentos";
                    if (s.MedicalBackpack != null)
                    {
                        AddDrawerLabel($"Mochila Médica Nv.{s.MedicalBackpack.Tier} [{s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity} itens de cura] · Alvo: {activeHero.Name}");
                        foreach (var mb in s.MedicalBackpack.StoredItems)
                        {
                            var mbDef = ResolveCatalogItem(mb.ItemId);
                            string mid = mb.ItemId;
                            CreateButton(_drawerContent, $"Usar da Mochila: {mbDef?.Name ?? mid} (×{mb.Quantity}) em {activeHero.Name}",
                                new Color(0.18f, 0.44f, 0.30f), () => _ctrl.UseMedicalItemOnUnit(activeHero.UnitId, mid));
                        }
                    }

                    AddDrawerLabel("─── Itens no Inventário ───");
                    foreach (var st in s.Inventory.Stacks)
                    {
                        if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                        var def = ResolveCatalogItem(st.ItemId);
                        if (IsZeroSpaceCompartmentItem(st.ItemId, def)) continue;
                        AddDrawerLabel($"• {def?.Name ?? st.ItemId} [{st.Quality}] ×{st.Quantity}");
                        string sid = st.ItemId;
                        if (def != null && def.EquipSlot == EquipmentSlot.Backpack)
                        {
                            CreateButton(_drawerContent, $"  Equipar {def.Name} ({def.BackpackCapacity} itens)",
                                new Color(0.28f, 0.42f, 0.24f), () => _ctrl.EquipBackpack(sid));
                        }
                        else if (def != null && def.Category == ItemCategory.Equipment)
                        {
                            CreateButton(_drawerContent, $"  Equipar em {activeHero.Name} [{EquipmentManager.GetSlotDisplayName(def.EquipSlot)}]",
                                new Color(0.24f, 0.38f, 0.56f), () => _ctrl.EquipUnitItem(activeHero.UnitId, sid));
                        }
                        else if (def != null && def.Category == ItemCategory.Food)
                        {
                            CreateButton(_drawerContent, $"  Comer Buff ({activeHero.Name}): {def.Name}",
                                new Color(0.46f, 0.30f, 0.16f), () => _ctrl.EatFoodBuffOnUnit(activeHero.UnitId, sid));
                        }
                        else if (def != null && PotionBuffSystem.IsBuffPotion(sid))
                        {
                            CreateButton(_drawerContent, $"  Beber Poção Buff ({activeHero.Name}): {def.Name}",
                                new Color(0.28f, 0.22f, 0.56f), () => _ctrl.DrinkBuffPotionOnUnit(activeHero.UnitId, sid));
                            if (s.MedicalBackpack != null)
                            {
                                CreateButton(_drawerContent, $"  Guardar 1x na Mochila ({s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity})",
                                    new Color(0.18f, 0.42f, 0.36f), () => _ctrl.StoreMedicalItem(sid, 1));
                            }
                        }
                        else if (def != null && def.IsMedicalSupply && s.MedicalBackpack != null)
                        {
                            CreateButton(_drawerContent, $"  Guardar 1x na Mochila ({s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity})",
                                new Color(0.18f, 0.42f, 0.36f), () => _ctrl.StoreMedicalItem(sid, 1));
                        }
                    }

                    if (s.Inventory.HistoricalStacks != null && s.Inventory.HistoricalStacks.Count > 0)
                    {
                        bool addedHistoricalHeader = false;
                        for (int i = 0; i < s.Inventory.HistoricalStacks.Count; i++)
                        {
                            var hst = s.Inventory.HistoricalStacks[i];
                            if (hst == null || hst.Quantity <= 0 || string.IsNullOrEmpty(hst.ItemId)) continue;
                            var hdef = ItemCatalog.Get(hst.ItemId) ?? ItemCatalog.Get(hst.ItemId.ToLowerInvariant());
                            if (hdef == null || hdef.Category != ItemCategory.Equipment || hdef.EquipSlot == EquipmentSlot.None) continue;

                            if (!addedHistoricalHeader)
                            {
                                AddDrawerLabel("─── Equipamentos Históricos (0 kg · 0 espaços) ───");
                                addedHistoricalHeader = true;
                            }

                            AddDrawerLabel($"• {hdef.Name} [{hst.Quality}] ×{hst.Quantity}");
                            string hsid = hdef.Id;
                            if (hdef.EquipSlot == EquipmentSlot.Backpack)
                            {
                                CreateButton(_drawerContent, $"  Equipar {hdef.Name} ({hdef.BackpackCapacity} itens)",
                                    new Color(0.28f, 0.42f, 0.24f), () => _ctrl.EquipBackpack(hsid));
                            }
                            else
                            {
                                CreateButton(_drawerContent, $"  Equipar em {activeHero.Name} [{EquipmentManager.GetSlotDisplayName(hdef.EquipSlot)}]",
                                    new Color(0.46f, 0.22f, 0.38f), () => _ctrl.EquipUnitItem(activeHero.UnitId, hsid));
                            }
                        }
                    }

                    RenderExclusivePetsDrawerSection(s, activeHero);

                    AddDrawerLabel("─── Cozinha Unificada (Mesma da Nave-Mãe) ───");
                    CreateButton(_drawerContent, "Abrir Cozinha da Base (Cozinhar Alimentos & Buffs)",
                        new Color(0.54f, 0.36f, 0.14f), () => _ctrl.OpenBaseKitchenModal());
                    AddDrawerLabel("─── Receitas (Forja / Cozinha / Lab) ───");
                    foreach (var r in CraftingEngine.Recipes)
                    {
                        var resDef = ItemCatalog.Get(r.ResultItemId);
                        string recId = r.RecipeId;
                        string baseTag = r.RequiresMainBasePlanet ? " [SÓ BASE]" : "";
                        CreateButton(_drawerContent, $"Fabricar {r.ResultQuantity}x {resDef?.Name} (Nv.{r.RequiredArmoryLevel}{baseTag})",
                            r.RequiresMainBasePlanet ? new Color(0.42f, 0.26f, 0.48f) : new Color(0.20f, 0.34f, 0.48f),
                            () => _ctrl.CraftRecipe(recId));
                    }
                    break;

                case HudTab.JobsAndExp:
                    _drawerTitle.text = "Árvore de Classes · Jobs, EXP & JP";
                    if (s.PlayerSquad == null || s.PlayerSquad.Count == 0)
                    {
                        AddDrawerLabel("Nenhum integrante disponível no esquadrão.");
                        break;
                    }
                    foreach (var u in s.PlayerSquad)
                    {
                        if (u == null) continue;
                        string uid = u.UnitId;
                        bool sel = uid == _ctrl.SelectedJobsUnitId;
                        CreateButton(_drawerContent,
                            $"{(sel ? "> " : "")}{u.Name} · Nv.{u.Level} · {JobCatalog.Get(u.ActiveJob).Name}",
                            sel ? new Color(0.24f, 0.44f, 0.62f) : new Color(0.22f, 0.19f, 0.15f),
                            () => _ctrl.SelectJobsUnit(uid));
                    }

                    var unit = s.PlayerSquad.Find(x => x != null && x.UnitId == _ctrl.SelectedJobsUnitId)
                               ?? s.PlayerSquad.Find(x => x != null);
                    if (unit == null) break;
                    string passiveName = string.IsNullOrEmpty(unit.EquippedPassiveId)
                        ? "Nenhuma"
                        : (JobCatalog.GetSkill(unit.EquippedPassiveId)?.Name ?? unit.EquippedPassiveId);
                    AddDrawerLabel($"EXP {unit.Experience}/{ExperienceSystem.XpForNextLevel(unit.Level)} · Sub: {JobCatalog.Get(unit.SecondaryJob).Name} · Passiva: {passiveName}");
                    AddDrawerLabel($"HP {unit.CurrentHp}/{unit.MaxHp} · MP {unit.CurrentMp}/{unit.MaxMp} · ATK {unit.EffectiveAtk} · MAG (Int) {unit.EffectiveMag} · DEF {unit.EffectiveDef} · SPD {unit.EffectiveSpeed} · {AttackSpeedRules.ShortPt} {AttackSpeedRules.Format(AttackSpeedRules.AttacksPerSecond(unit), PlanetDiscover.Core.GameLanguage.BR)} · Crit +{(int)(unit.BonusCritChance * 100)}%");

                    AddDrawerLabel("─── Equipamentos (Armas, Armaduras & Acessórios) ───");
                    foreach (var eqSlot in EquipmentManager.CharacterArmorAndAccessorySlots)
                    {
                        string eqId = EquipmentManager.GetEquippedItemId(unit, eqSlot);
                        if (string.IsNullOrEmpty(eqId))
                        {
                            AddDrawerLabel($"  • {EquipmentManager.GetSlotDisplayName(eqSlot)}: [Vazio]");
                        }
                        else
                        {
                            var eqDef = ItemCatalog.Get(eqId);
                            EquipmentSlot capturedSlot = eqSlot;
                            CreateButton(_drawerContent, $"Desequipar {EquipmentManager.GetSlotDisplayName(eqSlot)}: {eqDef?.Name ?? eqId}",
                                new Color(0.32f, 0.28f, 0.22f), () => _ctrl.UnequipUnitSlot(unit.UnitId, capturedSlot));
                        }
                    }

                    if (unit.ActivePotionBuffs != null && unit.ActivePotionBuffs.Count > 0)
                    {
                        AddDrawerLabel("─── Buffs de Poções Ativos ───");
                        foreach (var pb in unit.ActivePotionBuffs)
                            AddDrawerLabel($"  - {pb.Name} [{PotionBuffSystem.FormatLiveCountdown(pb.RemainingSeconds)}] -> {pb.BuildCompactSummary()}");
                    }

                    if (unit.ActiveFoodBuffs != null && unit.ActiveFoodBuffs.Count > 0)
                    {
                        AddDrawerLabel("─── Buffs de Comida Ativos ───");
                        foreach (var fb in unit.ActiveFoodBuffs)
                            AddDrawerLabel($"  ★ {fb.Name} [{PotionBuffSystem.FormatLiveCountdown(fb.RemainingSeconds)}]");
                    }

                    var unlockedArcanaClasses = s.SideQuests?.UnlockedArcanaClassIds;
                    int unlockedArcanaCount = unlockedArcanaClasses != null ? unlockedArcanaClasses.Count : 0;
                    AddDrawerLabel($"─── Classes Arcanas Desbloqueadas ({unlockedArcanaCount}/22) ───");
                    if (unlockedArcanaClasses != null)
                    {
                        foreach (var clsId in unlockedArcanaClasses)
                        {
                            string cId = clsId;
                            bool isCur = string.Equals(unit.ArcanaClassId, cId, StringComparison.OrdinalIgnoreCase);
                            CreateButton(_drawerContent, isCur ? $"★ Classe Ativa: {cId}" : $"  Equipar Classe Arcana: {cId}",
                                isCur ? new Color(0.20f, 0.48f, 0.36f) : new Color(0.30f, 0.24f, 0.16f),
                                () => _ctrl.SwitchUnitArcanaClass(unit.UnitId, cId));
                        }
                    }

                    AddDrawerLabel("─── Árvore de Classes (Tier 1 -> Tier 4) ───");
                    foreach (JobType jt in Enum.GetValues(typeof(JobType)))
                    {
                        var jDef = JobCatalog.Get(jt);
                        var prog = unit.GetOrCreateJobProgress(jt);
                        bool unlocked = ExperienceSystem.IsJobUnlocked(unit, jt, out string missing);
                        string badge = prog.IsMastered ? " [MESTRE]" : "";
                        string statusLine = unlocked
                            ? $"T{jDef.Tier} {jDef.Name} · Nv.{prog.JobLevel} · {prog.AvailableJp} JP{badge}"
                            : $"[BLOQ] T{jDef.Tier} {jDef.Name} — {missing}";

                        AddDrawerLabel(statusLine);
                        if (unlocked)
                        {
                            JobType capturedJob = jt;
                            if (unit.ActiveJob != jt)
                            {
                                CreateButton(_drawerContent, $"  Definir Primária: {jDef.Name}",
                                    new Color(0.24f, 0.36f, 0.56f), () => _ctrl.SwitchUnitJob(unit.UnitId, capturedJob));
                            }
                            if (unit.ActiveJob != jt && unit.SecondaryJob != jt)
                            {
                                CreateButton(_drawerContent, $"  Definir Secundária (Sub-Job): {jDef.Name}",
                                    new Color(0.28f, 0.24f, 0.48f), () => _ctrl.SetUnitSecondaryJob(unit.UnitId, capturedJob));
                            }
                        }
                    }

                    AddDrawerLabel($"─── Habilidades de {JobCatalog.Get(unit.ActiveJob).Name} & Passivas ───");
                    foreach (var sk in JobCatalog.Skills)
                    {
                        if (sk.JpCost == 0) continue;
                        if (sk.OwnerJob != unit.ActiveJob && sk.OwnerJob != unit.SecondaryJob && !unit.UnlockedSkillIds.Contains(sk.Id))
                            continue;

                        string sid = sk.Id;
                        bool learned = unit.UnlockedSkillIds.Contains(sid);
                        if (!learned)
                        {
                            CreateButton(_drawerContent, $"Aprender {sk.Name} ({JobCatalog.Get(sk.OwnerJob).Name}) — {sk.JpCost} JP",
                                new Color(0.28f, 0.34f, 0.20f), () => _ctrl.UnlockSkillForUnit(unit.UnitId, sid));
                        }
                        else if (sk.Kind == SkillKind.Passive)
                        {
                            bool equipped = unit.EquippedPassiveId == sid;
                            CreateButton(_drawerContent, equipped ? $"Passiva Equipada: {sk.Name}" : $"Equipar Passiva: {sk.Name}",
                                equipped ? new Color(0.20f, 0.48f, 0.30f) : new Color(0.32f, 0.26f, 0.18f),
                                () => _ctrl.EquipPassiveForUnit(unit.UnitId, sid));
                        }
                        else
                        {
                            AddDrawerLabel($"  ✓ {sk.Name} (MP {sk.MpCost}) — {sk.Description}");
                        }
                    }
                    break;

                case HudTab.BaseUpgrades:
                    _drawerTitle.text = "Mina Planetária, Base & Nave";
                    var activePlanet = s.ActivePlanet;
                    if (activePlanet == null)
                    {
                        AddDrawerLabel("Nenhum planeta ativo selecionado.");
                        break;
                    }
                    if (s.ResourceMine == null)
                    {
                        AddDrawerLabel("Sistema de mina planetária indisponível.");
                        break;
                    }
                    bool planetConquered = s.IsActivePlanetConquered;
                    string activePlanetId = activePlanet.PlanetId;
                    bool canUpgradeBase = BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(activePlanetId, s.PlanetConquest);
                    bool canManageColony = canUpgradeBase || DevModeController.IsDevModeEnabled;
                    var mine = s.ResourceMine.GetOrCreateMine(activePlanetId);
                    var workers = s.ResourceMine.GetWorkersOnPlanet(activePlanetId);
                    int maxWorkers = s.ResourceMine.GetMaxWorkersForMine(mine.MineLevel);

                    if (!canManageColony)
                    {
                        AddDrawerLabel($"[BLOQUEADO] Conquiste {activePlanet.Name} via Conquista Planetária antes de gerenciar a mina e evoluir a base.");
                    }

                    AddDrawerLabel($"═══ Mina de {activePlanet.Name} (Nv.{mine.MineLevel}/5) ═══");
                    AddDrawerLabel($"Raridade: {ResourceMineSystem.GetRarityDisplayName(activePlanet.Rarity)} · Monstros Defendendo: {ResourceMineSystem.GetDefenderMonsterCount(activePlanet.Rarity, activePlanet.DangerLevel)}");
                    AddDrawerLabel($"Produz na Mina: {ResourceMineSystem.FormatPlanetResources(activePlanet.AvailableResources)}");
                    AddDrawerLabel($"Estoque Global: Metais {s.ResourceMine.Metals} | Mat. Orgânica {s.ResourceMine.OrganicMatter} | Minerais {s.ResourceMine.Minerals}");
                    AddDrawerLabel($"Mineradores Ativos no Planeta: {workers.Count}/{maxWorkers}");

                    var (robSob, robMet, robOrg, robMin) = s.ResourceMine.GetRecruitCost(MinerKind.Robot);
                    var (bioSob, bioMet, bioOrg, bioMin) = s.ResourceMine.GetRecruitCost(MinerKind.Being);
                    var (upgSob, upgMet, _, upgMin) = s.ResourceMine.GetUpgradeMineCost(mine.MineLevel);

                    bool workersFull = workers.Count >= maxWorkers;
                    bool recruitDisabled = !canManageColony || workersFull;

                    var robBtn = CreateButton(_drawerContent,
                        !canManageColony
                            ? $"Contratar Robô Coletor [Conquiste {activePlanet.Name}]"
                            : workersFull
                                ? $"Contratar Robô Coletor [Limite {workers.Count}/{maxWorkers}]"
                                : $"Contratar Robô Coletor Warcraft ({robSob:N0} SOB · {robMet}M/{robMin}Min) — Rover/Drone",
                        recruitDisabled ? new Color(0.18f, 0.17f, 0.15f, 0.85f) : new Color(0.20f, 0.42f, 0.54f),
                        recruitDisabled ? (Action)null : () => _ctrl.RecruitMiner(MinerKind.Robot));
                    if (recruitDisabled) SetButtonDisabledStyle(robBtn);

                    var bioBtn = CreateButton(_drawerContent,
                        !canManageColony
                            ? $"Contratar Golem Bio-Minerador [Conquiste {activePlanet.Name}]"
                            : workersFull
                                ? $"Contratar Golem Bio-Minerador [Limite {workers.Count}/{maxWorkers}]"
                                : $"Contratar Golem Bio-Minerador ({bioSob:N0} SOB · {bioOrg}O/{bioMin}Min) — Orgânico/Min",
                        recruitDisabled ? new Color(0.18f, 0.17f, 0.15f, 0.85f) : new Color(0.20f, 0.48f, 0.32f),
                        recruitDisabled ? (Action)null : () => _ctrl.RecruitMiner(MinerKind.Being));
                    if (recruitDisabled) SetButtonDisabledStyle(bioBtn);

                    bool mineMaxed = mine.MineLevel >= 5;
                    bool mineBtnDisabled = mineMaxed || !canManageColony;
                    var mineBtn = CreateButton(_drawerContent,
                        mineMaxed
                            ? $"Mina de {activePlanet.Name} no Nível Máximo [Nv.{mine.MineLevel}/5]"
                            : !canManageColony
                                ? $"Evoluir Mina de {activePlanet.Name} [Conquiste o planeta primeiro]"
                                : $"Evoluir Mina de {activePlanet.Name} [Nv.{mine.MineLevel}/5] -> {upgSob:N0} SOB + {upgMet}M/{upgMin}Min",
                        mineBtnDisabled ? new Color(0.18f, 0.17f, 0.15f, 0.85f) : new Color(0.44f, 0.34f, 0.18f),
                        mineBtnDisabled ? (Action)null : () => _ctrl.UpgradePlanetMine());
                    if (mineBtnDisabled) SetButtonDisabledStyle(mineBtn);
                    CreateButton(_drawerContent, "Minerar Manualmente na Mina Agora (-2 Energia)",
                        new Color(0.36f, 0.28f, 0.20f), () => _ctrl.MineDirectlyNow());

                    foreach (var w in workers)
                    {
                        AddDrawerLabel($"  - {w.Name} ({(w.Kind == MinerKind.Robot ? "Robô Coletor" : "Golem Bio")}) · Eficiência {(int)(w.Efficiency * 100)}%");
                    }

                    AddDrawerLabel("--- Guerra de Conquista & Módulos da Base ---");
                    bool isOriginPlanet = string.Equals(activePlanetId, PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase)
                                          || TerraNovaOrbitalEntryRules.IsKharDunPlanetId(activePlanetId);
                    bool isNonRtsSecret = TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(activePlanetId)
                                          || (SecretPlanetSceneCatalog.TryGetByPlanetId(activePlanetId, out var secSpec)
                                              && secSpec != null && !secSpec.SupportsPlanetaryConquestRts);
                    bool conquestDisabled = planetConquered || isOriginPlanet || isNonRtsSecret;
                    string conquestLabel = planetConquered
                        ? $"Conquista Concluída — {activePlanet.Name} é sua colônia!"
                        : (isOriginPlanet || isNonRtsSecret)
                            ? $"Conquista Planetária indisponível em {activePlanet.Name}"
                            : "Conquista Planetária (Modo StarCraft: Base ANU vs Base Arconde)";
                    var conquestBtn = CreateButton(_drawerContent, conquestLabel,
                        conquestDisabled ? new Color(0.18f, 0.17f, 0.15f, 0.85f) : new Color(0.56f, 0.22f, 0.18f),
                        conquestDisabled ? (Action)null : () =>
                        {
                            ToggleTab(HudTab.None);
                            _ctrl.OpenPlanetaryConquestBriefing(activePlanetId);
                        });
                    if (conquestDisabled) SetButtonDisabledStyle(conquestBtn);
                    CreateButton(_drawerContent, "Cozinha da Base (Cozinhar Alimentos & Banquetes Especiais)",
                        new Color(0.54f, 0.36f, 0.14f), () => _ctrl.OpenBaseKitchenModal());
                    CreateButton(_drawerContent, "Administração da Nave (Gerenciar Itens & Skills)",
                        new Color(0.14f, 0.44f, 0.62f), () => _ctrl.OpenGroundBaseShipArsenalModal());
                    AddDrawerLabel(BuildFarmStockpileSummaryLabel(s.Inventory, includeBarnSupplies: false));
                    CreateButton(_drawerContent, "Abrir Inventário Exclusivo da Fazenda",
                        new Color(0.32f, 0.28f, 0.16f), OpenExclusiveFarmInventoryFromHud);
                    if (s.Upgrades != null)
                    {
                        foreach (var kv in BaseUpgradeManager.Catalog)
                        {
                            var mod = kv.Key;
                            var def = kv.Value;
                            int lv = s.Upgrades.GetLevel(mod);
                            bool maxed = def.MaxLevel > 0 && lv >= def.MaxLevel;
                            var activeOrder = s.Upgrades.GetActiveUpgrade(mod);
                            if (activeOrder != null)
                            {
                                int pct = Mathf.Clamp(Mathf.RoundToInt(activeOrder.Progress01 * 100f), 0, 100);
                                int totalRem = Mathf.Max(0, Mathf.CeilToInt(activeOrder.RemainingSeconds));
                                string remText = totalRem >= 60
                                    ? $"{totalRem / 60}m {(totalRem % 60):00}s"
                                    : $"{totalRem}s";
                                AddDrawerLabel($"  {def.Name} [Nv.{lv} -> Nv.{activeOrder.TargetLevel}] · Em andamento: {remText} ({pct}%)");
                                var cancelBtn = CreateButton(_drawerContent,
                                    $"Cancelar Evolução: {def.Name} (Reembolso 75%)",
                                    canManageColony ? new Color(0.52f, 0.16f, 0.14f) : new Color(0.18f, 0.17f, 0.15f, 0.85f),
                                    canManageColony ? (Action)(() => _ctrl.CancelBaseModuleUpgrade(mod)) : null);
                                if (!canManageColony) SetButtonDisabledStyle(cancelBtn);
                                continue;
                            }

                            var (gold, met, org, min) = s.Upgrades.GetNextUpgradeCost(mod);
                            float durSec = BaseUpgradeManager.GetUpgradeDurationSeconds(lv + 1);
                            int totalDur = Mathf.Max(0, Mathf.CeilToInt(durSec));
                            string durText = totalDur >= 60
                                ? (totalDur % 60 > 0 ? $"{totalDur / 60}m {(totalDur % 60):00}s" : $"{totalDur / 60}m")
                                : $"{totalDur}s";
                            bool upgDisabled = maxed || !canManageColony;
                            string upgLabel = maxed
                                ? $"{def.Name} [Nv.{lv}/{def.MaxLevel} — MÁXIMO]"
                                : !canManageColony
                                    ? $"{def.Name} [Nv.{lv}/{def.MaxLevel}] (Conquiste o planeta)"
                                    : org > 0
                                        ? $"{def.Name} [Nv.{lv}/{def.MaxLevel}] -> {gold:N0} SOB + {met}M/{org}O/{min}Min ({durText})"
                                        : $"{def.Name} [Nv.{lv}/{def.MaxLevel}] -> {gold:N0} SOB + {met}M/{min}Min ({durText})";
                            var upgBtn = CreateButton(_drawerContent, upgLabel,
                                upgDisabled ? new Color(0.18f, 0.17f, 0.15f, 0.85f) : new Color(0.42f, 0.34f, 0.18f),
                                upgDisabled ? (Action)null : () => _ctrl.UpgradeBase(mod));
                            if (upgDisabled) SetButtonDisabledStyle(upgBtn);
                        }
                    }
                    break;

                case HudTab.TradeAndDiplomacy:
                    var planet = s.ActivePlanet;
                    if (planet == null)
                    {
                        AddDrawerLabel("Nenhum planeta ativo selecionado.");
                        break;
                    }
                    bool discount = s.Events.IsNomadMerchantActive;
                    var standing = s.Trade.GetStanding(planet.ControllingFaction);
                    string facLabel = TradeDiplomacyEngine.GetFactionDisplayName(planet.ControllingFaction);
                    string dipLabel = TradeDiplomacyEngine.GetDiplomaticTierLabel(s.Trade.GetDiplomaticTier(planet.ControllingFaction));
                    _drawerTitle.text = $"Mercado: {planet.Name} · {facLabel} (Rep {standing.Reputation} · {dipLabel})";
                    CreateButton(_drawerContent, $"Presente Diplomático (50 SOB -> +2 Rep {facLabel})",
                        new Color(0.32f, 0.24f, 0.44f), () => _ctrl.SendDiplomaticGift());
                    if (!standing.HasTradePact)
                    {
                        CreateButton(_drawerContent, $"Assinar Pacto Comercial ({TradeDiplomacyEngine.TradePactSignCostSovereigns} SOB · Req. Rep {TradeDiplomacyEngine.MinReputationForTradePact}+)",
                            new Color(0.48f, 0.36f, 0.14f), () => _ctrl.SignFactionTradePact(planet.ControllingFaction));
                    }

                    AddDrawerLabel("--- Comprar Sementes, Poções de Buff & Suprimentos ---");
                    string[] shopIds =
                    {
                        "seed_turnip", "seed_moonwheat", "seed_solarpepper", "seed_crystalberry",
                        "item_animal_feed", "item_warp_fuel", "pot_heal",
                        "pot_fury_t1", "pot_arcane_t1", "pot_iron_t1", "pot_haste_t1",
                        "pot_crit_t1", "pot_vital_regen", "pot_panacea", "pot_xp_boost", "pot_crystal_luck"
                    };
                    foreach (var sid in shopIds)
                    {
                        int price = s.Trade.GetBuyPrice(sid, planet, discount);
                        string itemId = sid;
                        CreateButton(_drawerContent, $"Comprar {ItemCatalog.Get(sid)?.Name} — {price:N0} SOB",
                            new Color(0.18f, 0.38f, 0.28f), () => _ctrl.BuyMarketItem(itemId));
                    }

                    AddDrawerLabel("--- Vender Colheitas / Produtos / Minérios ---");
                    AppendMarketSellButtons(s.Inventory, planet);

                    AddDrawerLabel("--- Contratos Comerciais Interplanetários ---");
                    foreach (var c in s.Trade.ActiveContracts)
                    {
                        if (c.Completed) continue;
                        string cid = c.ContractId;
                        var reqDef = ItemCatalog.Get(c.RequiredItemId);
                        CreateButton(_drawerContent, $"Entregar {c.RequiredQuantity}x {reqDef?.Name} em {c.TargetPlanetId} (+{c.RewardSovereigns:N0} SOB · +{c.RewardCrystalDust} Pó de Estrela)",
                            new Color(0.22f, 0.40f, 0.50f), () => _ctrl.CompleteTradeContract(cid));
                    }
                    break;

                case HudTab.Animals:
                    _drawerTitle.text = $"Celeiro ({s.Livestock.Animals.Count}/{s.Livestock.MaxCapacity(s.Upgrades.BarnLevel)})";
                    AddDrawerLabel(BuildFarmStockpileSummaryLabel(s.Inventory, includeBarnSupplies: true));
                    CreateButton(_drawerContent, "Abrir Inventário Exclusivo da Fazenda",
                        new Color(0.16f, 0.46f, 0.30f), OpenExclusiveFarmInventoryFromHud);
                    CreateButton(_drawerContent, "Comprar Moowarp (220 SOB)", new Color(0.22f, 0.40f, 0.28f), () => _ctrl.BuyAnimal(AnimalSpecies.Moowarp));
                    CreateButton(_drawerContent, "Comprar Galinha-Cristal (130 SOB)", new Color(0.22f, 0.40f, 0.28f), () => _ctrl.BuyAnimal(AnimalSpecies.CrystalHen));
                    CreateButton(_drawerContent, "Comprar Ovelha Nebulosa (280 SOB)", new Color(0.22f, 0.40f, 0.28f), () => _ctrl.BuyAnimal(AnimalSpecies.NebulaSheep));

                    foreach (var a in s.Livestock.Animals)
                    {
                        string aid = a.InstanceId;
                        AddDrawerLabel($"{a.Name} ({a.Species}) · Fome {a.Hunger}% · Afeição {a.Affection}% {(a.IsSick ? "[DOENTE]" : "")}");
                        CreateButton(_drawerContent, $"Alimentar / Carinho / Coletar ({a.Name})",
                            new Color(0.36f, 0.30f, 0.18f), () => _ctrl.CareAndCollectAnimal(aid));
                    }
                    break;

                case HudTab.StoryCampaign:
                    int dailyTotalHeader = s.DailyMissions?.TodayMissions != null ? s.DailyMissions.TodayMissions.Count : 0;
                    int dailyClaimedHeader = s.DailyMissions != null ? s.DailyMissions.ClaimedCountToday : 0;
                    int unlockedArcanaHeader = s.SideQuests?.UnlockedArcanaClassIds != null ? s.SideQuests.UnlockedArcanaClassIds.Count : 0;
                    _drawerTitle.text = $"Crônicas & Missões  ·  ✦ Pó de Estrela: {s.CrystalDust}";
                    CreateButton(_drawerContent, $"{(_missionSubTab == 0 ? "> " : "")}1. História Principal (Crônicas de ANU)",
                        _missionSubTab == 0 ? new Color(0.56f, 0.38f, 0.14f) : new Color(0.24f, 0.21f, 0.16f),
                        () => { _missionSubTab = 0; RefreshAll(); });
                    CreateButton(_drawerContent, $"{(_missionSubTab == 1 ? "> " : "")}2. Secundárias & Classes ({unlockedArcanaHeader}/22)",
                        _missionSubTab == 1 ? new Color(0.44f, 0.34f, 0.18f) : new Color(0.24f, 0.21f, 0.16f),
                        () => { _missionSubTab = 1; RefreshAll(); });
                    CreateButton(_drawerContent, $"{(_missionSubTab == 2 ? "> " : "")}3. Diárias · Pó de Estrela ({dailyClaimedHeader}/{dailyTotalHeader})",
                        _missionSubTab == 2 ? new Color(0.48f, 0.28f, 0.16f) : new Color(0.24f, 0.21f, 0.16f),
                        () => { _missionSubTab = 2; RefreshAll(); });

                    if (_missionSubTab == 0)
                    {
                        var ms = s.MainStory;
                        var ch = MainStoryChroniclesCatalog.GetCurrentChapter(ms);
                        AddDrawerLabel($"Portador: {ms.ActiveBearerName} · Espada do Destino: {ms.SwordFragmentsCollected}/{MainStoryChroniclesCatalog.TotalSwordFragments} Fragmentos · Lendários: {ms.RecruitedLegendaryIds.Count}/9");
                        AddDrawerLabel($"Vidas Salvas (Epílogo): {ms.SavedAnchorNpcs.Count} · Cicatrizes no Memorial: {ms.FallenAnchorMemorial.Count} · Lições da Borboleta: {ms.UnlockedLifeLessons.Count}");
                        if (DevModeController.IsDevModeEnabled)
                        {
                            CreateButton(_drawerContent, "[DEV] ✦ Arena Livre 360° (Patrulha)",
                                new Color(0.18f, 0.44f, 0.58f), () => _ctrl.StartFreeRoamArenaBattle(false));
                            CreateButton(_drawerContent, "[DEV] Wyrm Abissal na Arena Livre 360°",
                                new Color(0.62f, 0.16f, 0.22f), () => _ctrl.StartFreeRoamArenaBattle(true));
                        }

                        if (ch == null)
                        {
                            AddDrawerLabel("★ CRÔNICAS DE ANU CONCLUÍDAS — A ESPIRAL DA BORBOLETA!");
                            if (!string.IsNullOrEmpty(ms.EpilogueMonumentId))
                                AddDrawerLabel($"Monumento no Mirante do Porto Livre: {ms.EpilogueMonumentId}");
                        }
                        else
                        {
                            var (cCurr, cReq, cReady) = MainStoryChroniclesCatalog.GetChapterProgress(ms, s.GetHighestBaseUpgradeLevel(), s.Story.VisitedPlanetIds);
                            AddDrawerLabel($"═══ {ch.ActLabel}: {ch.Title} ═══");
                            AddDrawerLabel($"Mundo: {ch.WorldName} · Fases: {ch.BoardSequenceSummary}");
                            if (!string.IsNullOrEmpty(ch.SwordFragmentName))
                                AddDrawerLabel($"Relíquia / Fragmento: {ch.SwordFragmentName}");
                            AddDrawerLabel($"{ch.SpeakerName}: \"{ch.OpeningDialogue}\"");
                            if (!string.IsNullOrEmpty(ch.LifeLessonTitle))
                                AddDrawerLabel($"Espelho da Consciência — {ch.LifeLessonTitle}: \"{ch.LifeLessonTeaching}\"");

                            AddDrawerLabel($"Objetivo Linear: {ch.ObjectiveSummary} ({cCurr}/{cReq})");
                            AddDrawerLabel($"Recompensa Base: +{ch.RewardCrystalDust} Pó de Estrela · +{ch.RewardGold:N0} SOB · +{ch.RewardXp} XP/JP");

                            // Enigma Integrado do Capítulo (desbloqueia Terceira Via!)
                            if (!string.IsNullOrEmpty(ch.PuzzleTitle))
                            {
                                if (!ms.ChapterPuzzleSolved)
                                {
                                    CreateButton(_drawerContent, $"Resolver Enigma: {ch.PuzzleTitle} (Libera Terceira Via)",
                                        new Color(0.22f, 0.38f, 0.56f), () => _ctrl.SolveMainStoryPuzzle());
                                }
                                else
                                {
                                    AddDrawerLabel($"✓ Enigma '{ch.PuzzleTitle}' resolvido — Terceira Via disponível!");
                                }
                            }

                            // Dilema de Peso Real (Atalho 1.0x [Mata Âncora] vs Provação Compaixão 2.5x–3.0x [Salva Âncora] vs Terceira Via)
                            if (ch.AnchorSpec != null)
                            {
                                var spec = ch.AnchorSpec;
                                AddDrawerLabel($"─── Dilema de Peso Real: {spec.AnchorNpcName} ({spec.RoleTitle}) ───");
                                AddDrawerLabel(spec.DilemmaSummary);
                                AddDrawerLabel($"Postura Atual: {ms.SelectedChapterStance} · Horda Vencida: {(ms.ChapterHordeCleared ? "SIM" : "NÃO")}");

                                CreateButton(_drawerContent,
                                    (ms.SelectedChapterStance == ChapterConsequenceStance.ShortcutAtCost ? "> " : "") + spec.ShortcutOptionLabel,
                                    ms.SelectedChapterStance == ChapterConsequenceStance.ShortcutAtCost ? new Color(0.56f, 0.24f, 0.16f) : new Color(0.36f, 0.20f, 0.18f),
                                    () => _ctrl.SelectMainStoryStance(ChapterConsequenceStance.ShortcutAtCost));

                                CreateButton(_drawerContent,
                                    (ms.SelectedChapterStance == ChapterConsequenceStance.CompassionBrutalHorde ? "> " : "") + spec.CompassionOptionLabel,
                                    ms.SelectedChapterStance == ChapterConsequenceStance.CompassionBrutalHorde ? new Color(0.66f, 0.16f, 0.22f) : new Color(0.42f, 0.16f, 0.24f),
                                    () => _ctrl.SelectMainStoryStance(ChapterConsequenceStance.CompassionBrutalHorde));

                                CreateButton(_drawerContent,
                                    (ms.SelectedChapterStance == ChapterConsequenceStance.AwakenedThirdWay ? "> " : "") + spec.ThirdWayOptionLabel,
                                    ms.SelectedChapterStance == ChapterConsequenceStance.AwakenedThirdWay ? new Color(0.48f, 0.36f, 0.16f) : new Color(0.30f, 0.25f, 0.18f),
                                    () => _ctrl.SelectMainStoryStance(ChapterConsequenceStance.AwakenedThirdWay));

                                int expectedEnemies = MainStoryChroniclesCatalog.GetExpectedEncounterEnemyCount(ch, ms.SelectedChapterStance);
                                string battleLabel = ms.SelectedChapterStance == ChapterConsequenceStance.CompassionBrutalHorde
                                    ? $"ENFRENTAR HORDA BRUTAL {spec.HordeEnemyMultiplier:0.0}× ({expectedEnemies} Monstros + {spec.ChapterBossName} em Fúria!)"
                                    : ms.SelectedChapterStance == ChapterConsequenceStance.AwakenedThirdWay
                                        ? $"Iniciar Batalha da Terceira Via ({expectedEnemies} Guardiões de Elite)"
                                        : $"Desafiar {spec.ChapterBossName} ({expectedEnemies} inimigos)";

                                CreateButton(_drawerContent, battleLabel,
                                    ms.SelectedChapterStance == ChapterConsequenceStance.CompassionBrutalHorde
                                        ? new Color(0.72f, 0.12f, 0.14f)
                                        : new Color(0.58f, 0.20f, 0.18f),
                                    () => _ctrl.StartMainStoryBossBattle());
                            }

                            // Troca Cosmética de [Portador] no Capítulo II (Sem ramificar a história!)
                            if (ch.TriggersSovereignSacrifice)
                            {
                                AddDrawerLabel("─── Sacrifício Soberano (Troca Cosmética de [Portador]) ───");
                                CreateButton(_drawerContent,
                                    (!ms.PlayAsAngelicaSolisBearer ? "> " : "") + $"Manter {ms.ProtagonistCustomName} como [Portador] (Angelica transfere a Chama)",
                                    !ms.PlayAsAngelicaSolisBearer ? new Color(0.38f, 0.34f, 0.18f) : new Color(0.26f, 0.23f, 0.18f),
                                    () => _ctrl.ChooseChapter2BearerIdentity(false));
                                CreateButton(_drawerContent,
                                    (ms.PlayAsAngelicaSolisBearer ? "> " : "") + "Assumir Angelica Solis como [Portador] (Mesmo inventário & história linear)",
                                    ms.PlayAsAngelicaSolisBearer ? new Color(0.56f, 0.42f, 0.16f) : new Color(0.32f, 0.28f, 0.20f),
                                    () => _ctrl.ChooseChapter2BearerIdentity(true));
                            }

                            // Conclusão do Capítulo (com opções cosméticas quando houver, ex: Monumento do Epílogo no Cap. X)
                            if (cReady && (ch.AnchorSpec == null || ms.SelectedChapterStance != ChapterConsequenceStance.None))
                            {
                                if (ch.CosmeticChoices != null && ch.CosmeticChoices.Count > 0)
                                {
                                    AddDrawerLabel("Escolha sua Assinatura Cosmética para selar este ato:");
                                    foreach (var opt in ch.CosmeticChoices)
                                    {
                                        string oid = opt.OptionId;
                                        CreateButton(_drawerContent, $"★ Concluir {ch.ActLabel} — {opt.Label}",
                                            new Color(0.20f, 0.52f, 0.30f), () => _ctrl.ClaimMainStoryChapter(oid));
                                    }
                                }
                                else
                                {
                                    CreateButton(_drawerContent, $"★ Concluir {ch.ActLabel} & Avançar na Corrente Causal",
                                        new Color(0.20f, 0.52f, 0.30f), () => _ctrl.ClaimMainStoryChapter());
                                }
                            }
                        }

                        if (ms.SavedAnchorNpcs.Count > 0)
                        {
                            AddDrawerLabel($"─── Vidas Salvas para o Porto Livre ({ms.SavedAnchorNpcs.Count}) ───");
                            foreach (var saved in ms.SavedAnchorNpcs)
                                AddDrawerLabel($"  ✦ {saved.AnchorNpcName}: {saved.NoteOrEpitaph}");
                        }

                        if (ms.FallenAnchorMemorial.Count > 0)
                        {
                            AddDrawerLabel($"─── Memorial de Pedra de ANU ({ms.FallenAnchorMemorial.Count} Cicatrizes) ───");
                            foreach (var fallen in ms.FallenAnchorMemorial)
                                AddDrawerLabel($"  - {fallen.AnchorNpcName}: {fallen.NoteOrEpitaph}");
                        }

                        if (ms.UnlockedLifeLessons.Count > 0)
                        {
                            AddDrawerLabel($"─── Códice da Borboleta ({ms.UnlockedLifeLessons.Count} Lições) ───");
                            foreach (var lesson in ms.UnlockedLifeLessons)
                                AddDrawerLabel($"  {lesson.LessonTitle}{(lesson.AwakenedViaThirdWay ? " [DESPERTO]" : "")}");
                        }
                    }
                    else if (_missionSubTab == 1)
                    {
                        var sideQuests = s.SideQuests;
                        int completedSideCount = sideQuests?.CompletedQuestIds != null ? sideQuests.CompletedQuestIds.Count : 0;
                        AddDrawerLabel($"─── Missões Secundárias & Desbloqueio de Classes ({completedSideCount}/{SideQuestCatalog.AllQuests.Count}) ───");
                        if (sideQuests == null || sideQuests.CompletedQuestIds == null || sideQuests.AcceptedQuests == null)
                        {
                            AddDrawerLabel("Sistema de missões secundárias indisponível.");
                            break;
                        }
                        int currentChapterIndex = s.MainStory != null ? s.MainStory.CurrentChapterIndex : 0;
                        foreach (var sq in SideQuestCatalog.AllQuests)
                        {
                            if (sq == null) continue;
                            var st = SideQuestCatalog.GetStatus(sideQuests, sq.QuestId, currentChapterIndex);
                            if (st == SideQuestStatus.Completed) continue;

                            string sqId = sq.QuestId;
                            var activeEntry = sideQuests.AcceptedQuests.Find(a => a != null && a.QuestId == sqId);
                            int prog = activeEntry != null ? activeEntry.Progress : 0;
                            string unlockTag = !string.IsNullOrEmpty(sq.UnlocksClassDisplayName) ? $" ★ LIBERA {sq.UnlocksClassDisplayName}" : "";
                            AddDrawerLabel($"• {sq.Title}{unlockTag}");
                            AddDrawerLabel($"  {sq.ObjectiveSummary} ({prog}/{sq.RequiredCount}) · +{sq.RewardCrystalDust} Pó de Estrela · +{sq.RewardGold:N0} SOB");

                            if (st == SideQuestStatus.Available)
                            {
                                CreateButton(_drawerContent, $"  Aceitar Missão ({sq.GiverName})",
                                    new Color(0.22f, 0.38f, 0.54f), () => _ctrl.AcceptSideQuest(sqId));
                            }
                            else if (st == SideQuestStatus.Active)
                            {
                                CreateButton(_drawerContent, $"  Rastrear no Minimapa ({prog}/{sq.RequiredCount})",
                                    new Color(0.32f, 0.32f, 0.22f), () => _ctrl.TrackSideQuest(sqId));
                            }
                            else if (st == SideQuestStatus.ReadyToClaim)
                            {
                                CreateButton(_drawerContent, $"  ★ RESGATAR RECOMPENSA{(unlockTag.Length > 0 ? " & DESBLOQUEAR CLASSE" : "")}!",
                                    new Color(0.18f, 0.54f, 0.28f), () => _ctrl.ClaimSideQuest(sqId));
                            }
                            else if (st == SideQuestStatus.Locked)
                            {
                                AddDrawerLabel($"  [Bloqueada — requer Cap. {sq.RequiredStoryChapter} da História]");
                            }
                        }
                    }
                    else if (_missionSubTab == 2)
                    {
                        DailyMissionSystem.EnsureBoardForDay(s.DailyMissions, s.Clock.Day, s.Galaxy.GalaxySeed);
                        AddDrawerLabel($"═══ Missões Diárias — Dia {s.Clock.Day} ═══");
                        AddDrawerLabel($"Pó de Estrela: {s.CrystalDust} · Sequência: {s.DailyMissions.DailyStreakDays} dia(s) (Bônus +{Mathf.RoundToInt((s.DailyMissions.StreakCrystalDustMultiplier - 1f) * 100f)}%)");

                        var todayMissions = s.DailyMissions.TodayMissions;
                        int totalDailyMissions = todayMissions != null ? todayMissions.Count : 0;
                        var dailyLeader = s.PlayerSquad != null && s.PlayerSquad.Count > 0 ? s.PlayerSquad[0] : null;
                        float potionDustMult = dailyLeader != null ? dailyLeader.PotionCrystalDustMultiplier : 1.0f;
                        float missionDustMult = s.DailyMissions.StreakCrystalDustMultiplier * potionDustMult;
                        int missionBonusPct = Mathf.RoundToInt((missionDustMult - 1f) * 100f);
                        string missionBonusTag = missionBonusPct > 0
                            ? (potionDustMult > 1.001f ? $" (+{missionBonusPct}% seq./poção)" : $" (+{missionBonusPct}% seq.)")
                            : "";
                        if (todayMissions != null)
                        {
                            foreach (var dm in todayMissions)
                            {
                                if (dm == null) continue;
                                string tId = dm.TemplateId;
                                int dmDust = Math.Max(1, (int)Math.Round(dm.RewardCrystalDust * missionDustMult));
                                string statusTag = dm.Claimed ? "[RESGATADA]" : (dm.IsReadyToClaim ? "[PRONTA!]" : $"[{dm.CurrentCount}/{dm.TargetCount}]");
                                AddDrawerLabel($"• {dm.Title} {statusTag} — {dm.Description}");
                                AddDrawerLabel($"  Recompensa: +{dmDust} Pó de Estrela{missionBonusTag} · +{dm.RewardGold:N0} SOB · +{dm.RewardJp} JP");
                                if (dm.IsReadyToClaim)
                                {
                                    CreateButton(_drawerContent, $"  ★ Resgatar {dm.Title} (+{dmDust} Pó de Estrela)",
                                        new Color(0.36f, 0.22f, 0.58f), () => _ctrl.ClaimDailyMission(tId));
                                }
                            }
                        }

                        if (s.DailyMissions.FullCompletionChestClaimed)
                        {
                            AddDrawerLabel($"★ Baú Cósmico Diário {totalDailyMissions}/{totalDailyMissions} já resgatado hoje! Volte amanhã para renovar.");
                        }
                        else if (s.DailyMissions.IsFullChestReady)
                        {
                            // GameSession.ClaimDailyCompletionChest() increments DailyStreakDays before applying StreakCrystalDustMultiplier.
                            int nextChestStreakDays = Math.Max(0, s.DailyMissions.DailyStreakDays) + 1;
                            float chestStreakMult = 1.0f + Math.Min(0.50f, nextChestStreakDays * 0.10f);
                            float chestDustMult = chestStreakMult * potionDustMult;
                            int chestDust = (int)Math.Round(DailyMissionSystem.DailyChestBaseCrystalDust * chestDustMult);
                            int chestBonusPct = Mathf.RoundToInt((chestDustMult - 1f) * 100f);
                            string chestBonusTag = chestBonusPct > 0
                                ? (potionDustMult > 1.001f ? $" [+{chestBonusPct}% bônus seq./poção]" : $" [bônus seq. +{chestBonusPct}%]")
                                : "";
                            CreateButton(_drawerContent,
                                $"★ ABRIR BAÚ CÓSMICO DIÁRIO {totalDailyMissions}/{totalDailyMissions} (+{chestDust} Pó de Estrela{chestBonusTag} + {DailyMissionSystem.DailyChestBaseGold} SOB + Elixir Supremo!)",
                                new Color(0.58f, 0.42f, 0.12f), () => _ctrl.ClaimDailyCompletionChest());
                        }
                        else
                        {
                            AddDrawerLabel($"Baú Cósmico Diário: resgate todas as {totalDailyMissions} diárias ({s.DailyMissions.ClaimedCountToday}/{totalDailyMissions}).");
                        }
                    }
                    break;

                case HudTab.PvPArena:
                    var prof = s.PvPProfile;
                    _drawerTitle.text = $"Modo PvP · {prof.RankTitle} (ELO {prof.EloRating})";
                    AddDrawerLabel($"Jogador: {prof.DisplayName} · V {prof.Wins} / D {prof.Losses} · Sequência: {prof.WinStreak}");

                    CreateButton(_drawerContent,
                        _ctrl.PvPBalancedLevel10 ? "Regras: Nv.10 Balanceado (Clique p/ Livre)" : "Regras: Nível Livre da História (Clique p/ Nv.10)",
                        new Color(0.32f, 0.26f, 0.18f), () => _ctrl.TogglePvPBalancedRules());

                    AddDrawerLabel("─── Modos de Batalha PvP ───");
                    CreateButton(_drawerContent, "Duelo Rankeado (vs Esquadrão IA Tático)",
                        new Color(0.52f, 0.18f, 0.28f), () => _ctrl.StartPvPRankedBot());
                    CreateButton(_drawerContent, "PvP Local 2 Jogadores (Hotseat Mesmo PC)",
                        new Color(0.26f, 0.34f, 0.58f), () => _ctrl.StartPvPHotseat());

                    AddDrawerLabel("─── Nuvem & Ranking (Servidor :4180) ───");
                    CreateButton(_drawerContent, "Salvar Progresso na Nuvem",
                        new Color(0.32f, 0.28f, 0.16f), () => _ctrl.OnlineClient.SaveToCloud());
                    CreateButton(_drawerContent, "Carregar Progresso da Nuvem",
                        new Color(0.26f, 0.24f, 0.18f), () => _ctrl.OnlineClient.LoadFromCloud());
                    CreateButton(_drawerContent, "Atualizar Ranking Global",
                        new Color(0.28f, 0.24f, 0.18f), () => _ctrl.OnlineClient.FetchLeaderboard());

                    if (_ctrl.CachedLeaderboard.Count > 0)
                    {
                        AddDrawerLabel("─── Top Ranking Global ───");
                        foreach (var row in _ctrl.CachedLeaderboard)
                            AddDrawerLabel($"  {row.name} · ELO {row.elo} ({row.wins}V/{row.losses}D)");
                    }
                    break;

                case HudTab.Hangar:
                    _drawerTitle.text = $"Hangar da Base ({s.Hangar.HangarLevel}º Andar) · Pátio {s.Hangar.UsedPadSquares}/{s.Hangar.MaxPadSquares} quad.";
                    AddDrawerLabel("Controle de Frota, Criação e Reparo de Naves (Planeta Base)");
                    CreateButton(_drawerContent, "Entrar no Interior 3D do Hangar (Exploração 360°)",
                        new Color(0.10f, 0.50f, 0.68f), () => _ctrl.EnterHangar360Scene());
                    AddDrawerLabel("Triângulo: Caça (Inf.) > Bombardeiro (Tanque) > Artilharia (Longo Alc.) > Caça");

                    // Seção de Reparo da Nave-Mãe & Frota (exclusiva do Hangar na Base)
                    AddDrawerLabel("─── Reparo de Frota & Nave-Mãe ───");
                    int flagshipDmg = Mathf.Clamp(s.Hangar.FlagshipStructuralDamagePercent, 0, 100);
                    int flagshipIntegrity = 100 - flagshipDmg;
                    AddDrawerLabel($"Nave-Mãe: Casco {flagshipIntegrity}% {(flagshipDmg > 0 ? $"(Dano Estrutural: -{flagshipDmg}%)" : "(100% Íntegra)")}  ·  Naves danificadas: {s.Hangar.DamagedCombatShipCount}");

                    if (flagshipDmg > 0)
                    {
                        var (fMet, fSov) = s.Hangar.GetFlagshipRepairCost();
                        CreateButton(_drawerContent, $"Reparar Casco da Nave-Mãe ({fMet}M + {fSov:N0} SOB)",
                            new Color(0.62f, 0.36f, 0.14f), () => _ctrl.RepairFlagshipInHangar());
                    }

                    var (allMet, allSov, damagedCount, includesFlagship) = s.Hangar.GetFullFleetRepairSummary();
                    if ((includesFlagship && damagedCount > 0) || damagedCount > 1)
                    {
                        CreateButton(_drawerContent, $"Reparar Toda a Frota ({allMet}M + {allSov:N0} SOB)",
                            new Color(0.18f, 0.54f, 0.38f), () => _ctrl.RepairEntireFleetInHangar());
                    }

                    AddDrawerLabel("─── Administração da Nave (Itens & Skills · Compras na Forja) ───");
                    CreateButton(_drawerContent, "Administração da Nave (Gerenciar Itens & Skills)",
                        new Color(0.14f, 0.44f, 0.62f), () => _ctrl.OpenGroundBaseShipArsenalModal());

                    AddDrawerLabel("─── Expansão & Criação de Frota ───");
                    if (s.Hangar.HangarLevel < 3)
                    {
                        int hLv = s.Hangar.HangarLevel;
                        CreateButton(_drawerContent, $"Subir p/ {hLv + 1}º Andar do Hangar ({450 * hLv:N0} SOB + {18 * hLv}M/{14 * hLv}Min)",
                            new Color(0.46f, 0.24f, 0.56f), () => _ctrl.UpgradeHangarFloor());
                    }

                    // Construção das 3 Naves de Combate
                    foreach (CombatShipRole role in Enum.GetValues(typeof(CombatShipRole)))
                    {
                        var (met, _, min, g, secs, lbl) = HangarFleetManager.GetCombatShipBuildCost(role);
                        CombatShipRole capturedRole = role;
                        CreateButton(_drawerContent, $"Construir {lbl} ({g:N0} SOB + {met}M/{min}Min · {secs:0}s)",
                            new Color(0.18f, 0.42f, 0.56f), () => _ctrl.BuildCombatShipInHangar(capturedRole));
                    }

                    if (s.Hangar.ProductionQueue.Count > 0)
                    {
                        AddDrawerLabel("─── Fila de Construção do Hangar ───");
                        foreach (var ord in s.Hangar.ProductionQueue)
                            AddDrawerLabel($"  {ord.ShipName}: {ord.RemainingSeconds:0.0}s restantes");
                    }

                    AddDrawerLabel("─── Naves no Hangar (Upgrades & Equipamentos) ───");
                    foreach (var ship in s.Hangar.CombatShips)
                    {
                        if (ship.IsDestroyed) continue;
                        string sid = ship.ShipId;
                        string wName = string.IsNullOrEmpty(ship.EquippedWeaponId) ? "Sem Arma" : (ItemCatalog.Get(ship.EquippedWeaponId)?.Name ?? ship.EquippedWeaponId);
                        string aName = string.IsNullOrEmpty(ship.EquippedArmorId) ? "Sem Casco" : (ItemCatalog.Get(ship.EquippedArmorId)?.Name ?? ship.EquippedArmorId);
                        string mName = string.IsNullOrEmpty(ship.EquippedModuleId) ? "Sem Módulo" : (ItemCatalog.Get(ship.EquippedModuleId)?.Name ?? ship.EquippedModuleId);

                        AddDrawerLabel($"★ {ship.Name} · {OrbitalBattleSimulation.GetRoleDisplayName(ship.Role)} [Tier {ship.UpgradeTier}/3]");
                        AddDrawerLabel($"   HP {ship.EffectiveCurrentHp}/{ship.MaxHp} | ATK {ship.AttackPower} | DEF {ship.DefensePower} | SPD {ship.Speed} | [{(ship.AssignedToMarshalFleet ? "NA FROTA" : "RESERVA")}]");
                        AddDrawerLabel($"   Equip: {wName} / {aName} / {mName}");

                        if (ship.EffectiveCurrentHp < ship.MaxHp)
                        {
                            var (rMet, rSov) = HangarFleetManager.GetCombatShipRepairCost(ship);
                            CreateButton(_drawerContent, $"  Reparar {ship.Name} ({rMet}M + {rSov:N0} SOB)",
                                new Color(0.62f, 0.36f, 0.14f), () => _ctrl.RepairCombatShipInHangar(sid));
                        }

                        CreateButton(_drawerContent, ship.AssignedToMarshalFleet ? $"  Recolher {ship.Name} p/ Reserva" : $"  Enviar {ship.Name} p/ Frota Marechal",
                            ship.AssignedToMarshalFleet ? new Color(0.36f, 0.32f, 0.18f) : new Color(0.24f, 0.21f, 0.17f),
                            () => _ctrl.ToggleMarshalShipAssignment(sid));

                        if (ship.UpgradeTier < 3)
                        {
                            var (um, _, umin, ug) = HangarFleetManager.GetShipUpgradeCost(ship.UpgradeTier);
                            CreateButton(_drawerContent, $"  Upgrade Tier {ship.UpgradeTier + 1} ({ug:N0} SOB + {um}M/{umin}Min)",
                                new Color(0.46f, 0.34f, 0.16f), () => _ctrl.UpgradeShipInHangar(sid));
                        }

                        // Botões para equipar partes de nave disponíveis no inventário
                        foreach (var st in s.Inventory.Stacks)
                        {
                            var pDef = ItemCatalog.Get(st.ItemId);
                            if (pDef == null || (pDef.EquipSlot != EquipmentSlot.ShipWeapon &&
                                                 pDef.EquipSlot != EquipmentSlot.ShipArmor &&
                                                 pDef.EquipSlot != EquipmentSlot.ShipModule))
                                continue;
                            string partId = st.ItemId;
                            CreateButton(_drawerContent, $"  Equipar {pDef.Name} em {ship.Name}",
                                new Color(0.22f, 0.34f, 0.48f), () => _ctrl.EquipPartOnHangarShip(sid, partId));
                        }
                    }
                    break;
            }
        }

        private sealed class MarketSellEntry
        {
            public string ItemId;
            public ItemQuality Quality;
            public ItemDefinition Def;
            public int Quantity;
        }

        private static string BuildFarmStockpileSummaryLabel(InventorySystem inv, bool includeBarnSupplies)
        {
            int totalQty = inv != null ? inv.TotalFarmItemQuantity : 0;
            int varieties = inv != null ? inv.DistinctFarmVarietyCount : 0;
            if (includeBarnSupplies)
            {
                int feedQty = inv != null ? inv.GetCount("item_animal_feed") : 0;
                int tonicQty = inv != null ? inv.GetCount("item_medkit") : 0;
                return $"Estoque da Fazenda: {totalQty} itens ({varieties} tipos · 0 kg na mochila) · Ração: {feedQty} · Tônico: {tonicQty}";
            }
            return $"Estoque da Fazenda: {totalQty} itens ({varieties} tipos · 0 kg na mochila)";
        }

        private sealed class HudDrawerPetEntry
        {
            public ItemDefinition Def;
            public bool EquippedOnActiveHero;
            public int OtherOwnerCount;
            public string OtherOwnerName;
            public int StoredCount;
        }

        private static ItemDefinition ResolveCatalogItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string clean = itemId.Trim();
            return ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
        }

        private static bool IsZeroSpaceCompartmentItem(string itemId, ItemDefinition def = null)
        {
            var resolved = def ?? ResolveCatalogItem(itemId);
            return HistoricalItemRules.IsPet(resolved)
                || InventorySystem.IsPetItem(itemId)
                || InventorySystem.IsFarmItem(resolved)
                || InventorySystem.IsFarmItem(itemId)
                || InventorySystem.IsHistoricalItem(resolved)
                || InventorySystem.IsHistoricalItem(itemId);
        }

        private static int CountRegularBagStacks(InventorySystem inv)
        {
            if (inv?.Stacks == null) return 0;
            int count = 0;
            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var st = inv.Stacks[i];
                if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                var def = ResolveCatalogItem(st.ItemId);
                if (IsZeroSpaceCompartmentItem(st.ItemId, def)) continue;
                count++;
            }
            return count;
        }

        private void RenderExclusivePetsDrawerSection(GameSession session, CombatUnitState activeHero)
        {
            if (session?.Inventory == null) return;

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            var entriesById = new Dictionary<string, HudDrawerPetEntry>(StringComparer.OrdinalIgnoreCase);

            HudDrawerPetEntry GetOrCreateEntry(ItemDefinition def)
            {
                if (!entriesById.TryGetValue(def.Id, out var entry))
                {
                    entry = new HudDrawerPetEntry { Def = def };
                    entriesById[def.Id] = entry;
                }
                return entry;
            }

            if (activeHero != null && !string.IsNullOrWhiteSpace(activeHero.EquippedPetId))
            {
                var eqDef = ResolveCatalogItem(activeHero.EquippedPetId);
                if (eqDef != null && HistoricalItemRules.IsPet(eqDef))
                    GetOrCreateEntry(eqDef).EquippedOnActiveHero = true;
            }

            var squadUnits = new List<CombatUnitState>();
            if (session.PlayerSquad != null)
            {
                for (int i = 0; i < session.PlayerSquad.Count; i++)
                {
                    var u = session.PlayerSquad[i];
                    if (u != null && !squadUnits.Contains(u)) squadUnits.Add(u);
                }
            }
            if (session.ReserveSquad != null)
            {
                for (int i = 0; i < session.ReserveSquad.Count; i++)
                {
                    var u = session.ReserveSquad[i];
                    if (u != null && !squadUnits.Contains(u)) squadUnits.Add(u);
                }
            }

            for (int i = 0; i < squadUnits.Count; i++)
            {
                var u = squadUnits[i];
                if (u == null || ReferenceEquals(u, activeHero) || string.IsNullOrWhiteSpace(u.EquippedPetId)) continue;
                var otherDef = ResolveCatalogItem(u.EquippedPetId);
                if (otherDef == null || !HistoricalItemRules.IsPet(otherDef)) continue;
                var entry = GetOrCreateEntry(otherDef);
                entry.OtherOwnerCount++;
                if (string.IsNullOrEmpty(entry.OtherOwnerName))
                    entry.OtherOwnerName = !string.IsNullOrWhiteSpace(u.Name) ? u.Name.Trim() : (u.UnitId ?? "-");
            }

            var inv = session.Inventory;
            if (inv.OwnedPetIds != null)
            {
                for (int i = 0; i < inv.OwnedPetIds.Count; i++)
                {
                    var pdef = ResolveCatalogItem(inv.OwnedPetIds[i]);
                    if (pdef == null || !HistoricalItemRules.IsPet(pdef)) continue;
                    GetOrCreateEntry(pdef).StoredCount++;
                }
            }

            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count; i++)
                {
                    var st = inv.Stacks[i];
                    if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                    var pdef = ResolveCatalogItem(st.ItemId);
                    if (pdef == null || !HistoricalItemRules.IsPet(pdef)) continue;
                    GetOrCreateEntry(pdef).StoredCount += st.Quantity;
                }
            }

            var entries = new List<HudDrawerPetEntry>(entriesById.Values);
            entries.Sort((a, b) =>
            {
                if (a.EquippedOnActiveHero != b.EquippedOnActiveHero)
                    return a.EquippedOnActiveHero ? -1 : 1;
                bool aHasStored = a.StoredCount > 0;
                bool bHasStored = b.StoredCount > 0;
                if (aHasStored != bHasStored)
                    return aHasStored ? -1 : 1;
                int tierCmp = ((int)b.Def.RarityTier).CompareTo((int)a.Def.RarityTier);
                if (tierCmp != 0) return tierCmp;
                return string.Compare(a.Def.Name ?? a.Def.Id, b.Def.Name ?? b.Def.Id, StringComparison.OrdinalIgnoreCase);
            });

            int totalOwnedPets = entries.Count;
            var headerLbl = AddDrawerLabel($"─── {PetsTabLocalization.GetHudDrawerPetsSectionHeader(lang, totalOwnedPets)} ───");
            if (lang != GameLanguage.BR && headerLbl != null)
                PreLocalizedText.Mark(headerLbl);

            var openPetsBtn = CreateButton(
                _drawerContent,
                PetsTabLocalization.GetOpenPetsTabButtonLabel(lang),
                new Color(0.54f, 0.40f, 0.14f),
                OpenExclusivePetsFromHud);
            if (lang != GameLanguage.BR && openPetsBtn != null)
            {
                var openBtnTxt = openPetsBtn.GetComponentInChildren<Text>();
                if (openBtnTxt != null) PreLocalizedText.Mark(openBtnTxt);
            }

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                string petName = PetsTabLocalization.ResolveLocalizedPetDisplayName(entry.Def, lang);
                if (string.IsNullOrWhiteSpace(petName))
                    petName = entry.Def.Name ?? entry.Def.Id;

                string statusLine;
                if (entry.EquippedOnActiveHero && entry.StoredCount > 0)
                    statusLine = $"• {petName} [{PetsTabLocalization.GetEquippedBadge(lang)} · ×{entry.StoredCount + 1}]";
                else if (entry.EquippedOnActiveHero)
                    statusLine = $"• {petName} [{PetsTabLocalization.GetEquippedBadge(lang)}]";
                else if (entry.OtherOwnerCount > 0 && entry.StoredCount > 0)
                    statusLine = $"• {petName} [{PetsTabLocalization.GetSpareCopyAvailableBadge(lang, entry.StoredCount, entry.OtherOwnerName)}]";
                else if (entry.OtherOwnerCount > 0)
                    statusLine = $"• {petName} [{PetsTabLocalization.GetEquippedOnOtherBadge(lang, entry.OtherOwnerName)}]";
                else
                    statusLine = $"• {petName} ×{entry.StoredCount}";

                var petLbl = AddDrawerLabel(statusLine);
                if (lang != GameLanguage.BR && petLbl != null)
                    PreLocalizedText.Mark(petLbl);

                if (activeHero != null && entry.EquippedOnActiveHero)
                {
                    var unequipBtn = CreateButton(
                        _drawerContent,
                        $"  {PetsTabLocalization.GetUnequipButtonLabel(lang)}: {petName}",
                        new Color(0.42f, 0.24f, 0.24f),
                        () => _ctrl.UnequipUnitSlot(activeHero.UnitId, EquipmentSlot.Pet));
                    if (lang != GameLanguage.BR && unequipBtn != null)
                    {
                        var btnTxt = unequipBtn.GetComponentInChildren<Text>();
                        if (btnTxt != null) PreLocalizedText.Mark(btnTxt);
                    }
                }
                else if (activeHero != null && entry.StoredCount > 0)
                {
                    string pid = entry.Def.Id;
                    var equipBtn = CreateButton(
                        _drawerContent,
                        $"  {PetsTabLocalization.GetEquipButtonLabel(lang)} ({activeHero.Name}): {petName}",
                        new Color(0.46f, 0.34f, 0.16f),
                        () => _ctrl.EquipUnitItem(activeHero.UnitId, pid));
                    if (lang != GameLanguage.BR && equipBtn != null)
                    {
                        var btnTxt = equipBtn.GetComponentInChildren<Text>();
                        if (btnTxt != null) PreLocalizedText.Mark(btnTxt);
                    }
                }
            }
        }

        private void OpenExclusivePetsFromHud()
        {
            var modal = SplitCharacterModalPanel.Instance ?? _ctrl?.ExclusiveUI?.SplitCharacterModal;
            if (modal == null)
            {
                ShowSurfaceToast(PetsTabLocalization.GetOpenPetsTabButtonLabel(GameSettingsManager.CurrentLanguage));
                return;
            }

            modal.EnsureInitialized();
            if (_ctrl?.Session != null)
            {
                modal.SetSession(_ctrl.Session);
                modal.SetMedicalBackpack(_ctrl.Session.MedicalBackpack);
                var squad = _ctrl.Session.PlayerSquad;
                if (squad != null && squad.Count > 0)
                {
                    var selectedUnit = squad.Find(x => x != null && x.UnitId == _ctrl.SelectedJobsUnitId) ?? squad[0];
                    if (selectedUnit != null)
                        modal.SetUnit(selectedUnit);
                }
            }
            if (_openTab != HudTab.None)
                ToggleTab(HudTab.None);

            if (modal.IsOpen)
                modal.SelectTab(CharacterModalTab.Pets);
            else
                modal.Open(CharacterModalTab.Pets);
        }

        private void OpenExclusiveFarmInventoryFromHud()
        {
            var modal = SplitCharacterModalPanel.Instance ?? _ctrl?.ExclusiveUI?.SplitCharacterModal;
            if (modal == null)
            {
                ShowSurfaceToast("Inventário Exclusivo da Fazenda indisponível no momento.");
                return;
            }

            if (_ctrl?.Session != null)
            {
                modal.SetSession(_ctrl.Session);
                modal.SetMedicalBackpack(_ctrl.Session.MedicalBackpack);
            }
            if (_openTab != HudTab.None)
                ToggleTab(HudTab.None);

            if (SplitCharacterModalPanel.Instance != null)
                SplitCharacterModalPanel.Instance?.OpenFarmInventory();
            else
                modal.OpenFarmInventory();
        }

        private void AppendMarketSellButtons(InventorySystem inv, PlanetNode planet)
        {
            if (inv == null || planet == null || _ctrl?.Session?.Trade == null) return;
            inv.EnsureGridSynchronized();

            var aggregated = new List<MarketSellEntry>();
            var indexByKey = new Dictionary<string, int>(StringComparer.Ordinal);
            AccumulateMarketSellEntries(inv.Stacks, aggregated, indexByKey);
            AccumulateMarketSellEntries(inv.FarmStacks, aggregated, indexByKey);

            for (int i = 0; i < aggregated.Count; i++)
            {
                var entry = aggregated[i];
                int sell = _ctrl.Session.Trade.GetSellPrice(entry.ItemId, entry.Quality, planet);
                if (sell <= 0) continue;
                string sid = entry.ItemId;
                var qual = entry.Quality;
                CreateButton(_drawerContent, $"Vender 1x {entry.Def.Name} [{qual}] (×{entry.Quantity}) — +{sell:N0} SOB",
                    new Color(0.46f, 0.34f, 0.16f), () => _ctrl.SellMarketItem(sid, qual));
            }
        }

        private static void AccumulateMarketSellEntries(
            List<ItemStack> source,
            List<MarketSellEntry> aggregated,
            Dictionary<string, int> indexByKey)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                var st = source[i];
                if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                var def = ItemCatalog.Get(st.ItemId);
                if (def == null || def.Category == ItemCategory.Seed || !def.CanSell) continue; // históricos/Pets nunca à venda

                string key = st.ItemId + "|" + ((int)st.Quality).ToString();
                if (indexByKey.TryGetValue(key, out int existingIdx))
                {
                    long sum = (long)aggregated[existingIdx].Quantity + st.Quantity;
                    aggregated[existingIdx].Quantity = sum > int.MaxValue ? int.MaxValue : (int)sum;
                }
                else
                {
                    indexByKey[key] = aggregated.Count;
                    aggregated.Add(new MarketSellEntry
                    {
                        ItemId = st.ItemId,
                        Quality = st.Quality,
                        Def = def,
                        Quantity = st.Quantity
                    });
                }
            }
        }

        private Text AddDrawerLabel(string text)
        {
            var go = new GameObject("Lbl", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(_drawerContent, false);
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = 24f;
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = 16;
            txt.lineSpacing = 1.1f;
            txt.color = new Color(0.85f, 0.90f, 0.96f);
            txt.text = text;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            if (text != null && (text.StartsWith("═") || text.StartsWith("─") || text.StartsWith("---")))
            {
                txt.color = new Color(0.98f, 0.82f, 0.48f);
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
            }
            return txt;
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = bgColor;
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var txt = go.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = Color.white;
            txt.text = content;
            return txt;
        }

        private Button CreateButton(Transform parent, string label, Color bgColor, Action onClick,
            Vector2? anchorMin = null, Vector2? anchorMax = null, Vector2? offsetMin = null, Vector2? offsetMax = null)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 34f;

            if (anchorMin.HasValue)
            {
                var rt = (RectTransform)go.transform;
                rt.anchorMin = anchorMin.Value;
                rt.anchorMax = anchorMax.Value;
                rt.offsetMin = offsetMin.Value;
                rt.offsetMax = offsetMax.Value;
            }

            go.GetComponent<Image>().color = bgColor;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var lbl = CreateText(go.transform, "Label", label, 15, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                new Vector2(6f, 2f), new Vector2(-6f, -2f));
            lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 11;
            lbl.resizeTextMaxSize = 15;
            return btn;
        }

        private static void SetButtonDisabledStyle(Button btn)
        {
            if (btn == null) return;
            btn.interactable = false;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = new Color(0.18f, 0.17f, 0.15f, 0.85f);
            var lbl = btn.GetComponentInChildren<Text>();
            if (lbl != null) lbl.color = new Color(0.68f, 0.65f, 0.58f, 0.90f);
        }
    }
}
