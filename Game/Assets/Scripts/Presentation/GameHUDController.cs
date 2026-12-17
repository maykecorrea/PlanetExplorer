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
        private const int HalfTiles = 40;
        private const int GridSpan = HalfTiles * 2 + 1; // 81×81 tiles centrados em (0, 0)
        private const int StructureScanRadius = 36;

        private readonly GameBootstrapController _ctrl;
        private readonly Transform _fallbackHeroAnchor;
        private WalkGridNavGraph _nav;
        private string _bakedPlanetId = "";

        public TerraNovaMinimapSceneSource(GameBootstrapController ctrl, Transform fallbackHeroAnchor)
        {
            _ctrl = ctrl;
            _fallbackHeroAnchor = fallbackHeroAnchor;
            RebuildNavGraph();
        }

        private void EnsureNavGraphForActivePlanet()
        {
            string pid = _ctrl?.Session?.ActivePlanet?.PlanetId ?? "planet_terra_verde";
            if (_nav != null && string.Equals(pid, _bakedPlanetId, StringComparison.Ordinal))
                return;
            RebuildNavGraph();
        }

        private void RebuildNavGraph()
        {
            var grid = _ctrl?.Session?.ActiveGrid;
            _bakedPlanetId = _ctrl?.Session?.ActivePlanet?.PlanetId ?? "planet_terra_verde";
            float tileMeters = PlanetSurfaceRenderer.TileScale;
            float origin = (-HalfTiles - 0.5f) * tileMeters;

            _nav = new WalkGridNavGraph(
                GridSpan,
                GridSpan,
                tileMeters,
                PlanetSurfaceRenderer.HeightStep,
                walkable: (gx, gy) =>
                {
                    if (grid == null) return true;
                    int tx = gx - HalfTiles;
                    int tz = HalfTiles - gy;
                    return grid.IsWalkable(tx, tz);
                },
                elevationSteps: (gx, gy) =>
                {
                    if (grid == null) return 0;
                    int tx = gx - HalfTiles;
                    int tz = HalfTiles - gy;
                    var cell = grid.PeekTile(tx, tz);
                    return Mathf.Clamp(Mathf.RoundToInt(cell.Height), 0, 8);
                },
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
                int centerX = Mathf.Clamp(Mathf.RoundToInt(s.HeroWorldX), -HalfTiles, HalfTiles);
                int centerZ = Mathf.Clamp(Mathf.RoundToInt(s.HeroWorldZ), -HalfTiles, HalfTiles);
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
                            hasBaseMarker = true;
                            into.Add(new KharDunHudMinimap.Marker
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
                            into.Add(new KharDunHudMinimap.Marker
                            {
                                Kind = KharDunHudMinimap.MarkerKind.Exit,
                                WorldX = wx,
                                WorldZ = wz,
                                Label = string.Equals(bid, "hangar_building", StringComparison.OrdinalIgnoreCase) ? "HANGAR" : "NAVE"
                            });
                        }
                        else
                        {
                            into.Add(new KharDunHudMinimap.Marker
                            {
                                Kind = KharDunHudMinimap.MarkerKind.Checkpoint,
                                WorldX = wx,
                                WorldZ = wz
                            });
                        }
                    }
                }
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
    /// Minimapa Holográfico com Teletransporte à Nave-Mãe + Feed de Saque + Dock Lateral de Consumíveis +
    /// Prompt [F] 3D Flutuante + Modais de Colônia/Sistemas.
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        private GameBootstrapController _ctrl;
        private Font _font;

        private GameObject _hudCanvasObj;
        private GameObject _combatBar;
        private GameObject _orbitalPanel;
        private GameObject _drawerPanel;
        private Transform _drawerContent;
        private Text _drawerTitle;
        private Text _combatOrderText;
        private Text _orbitalDetailText;
        private Text _pauseBtnText;
        private Text _sigSkillBtnText;
        private RawImage _sigSkillBtnIcon;
        private Transform _combatSkillSlotsRow;
        private string _lastSkillSlotsSignature;
        private RawImage _arenaWsBtnIcon;
        private GameObject _forfeitPvpBtn;
        private GameObject _freeRoamArenaPanel;
        private GameObject _arenaRow3SandboxDev;
        private GameObject _orbitalSkipDevBtn;
        private Text _freeRoamArenaStatusText;
        private Text _freeRoamPauseText;
        private Text _stormArcBtnText;
        private Text _stormJudgmentBtnText;

        private TerraNovaMinimapSceneSource _minimapSource;
        private Transform _heroMinimapAnchor;
        private VitalCrystalHintOverlay _lowHpHints;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private float _partyHudRefreshTimer;

        private HudTab _openTab = HudTab.None;
        private int _missionSubTab; // 0 = História Principal, 1 = Secundárias & Classes, 2 = Diárias
        public CharacterSheetModal CharacterModal { get; private set; }
        public CompactSceneVitalsAndClassBarHud CompactHud { get; private set; }
        public KharDunHudMinimap UnifiedMinimap { get; private set; }
        public HudSideItemsDock SideItemsDock { get; private set; }
        public HudPartyFrame PartyFrame { get; private set; }
        public PartnerAiControlPanel PartnerAiPanel { get; private set; }
        public CombatTargetHeaderHud TargetHeaderHud { get; private set; }
        public Transform HudCanvasRoot => _hudCanvasObj != null ? _hudCanvasObj.transform : null;

        public void Initialize(GameBootstrapController controller)
        {
            _ctrl = controller;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 16);

            EnsureEventSystem();
            BuildCanvasHierarchy();
            RefreshAll();
        }

        private static void EnsureEventSystem()
        {
            // Um único caminho: reaproveita o EventSystem que já existir (o da cena ou o que o painel de saves criou).
            UguiEventSystemBootstrap.Ensure();
        }

        public void SetGameplayHudVisible(bool visible)
        {
            if (_hudCanvasObj != null && _hudCanvasObj.activeSelf != visible)
                _hudCanvasObj.SetActive(visible);
            if (CompactHud != null)
                CompactHud.enabled = visible;
            if (!visible)
            {
                _worldPrompt.Tick(null, Vector3.zero, null, false, 1f);
                if (PartnerAiPanel != null && PartnerAiPanel.IsOpen)
                    PartnerAiPanel.Close();
            }
        }

        public bool IsGameplayHudVisible => _hudCanvasObj != null && _hudCanvasObj.activeSelf;

        private void OnDestroy()
        {
            if (_lowHpHints != null)
                _lowHpHints.OnBaseHealRevealRequested -= RevealBaseOnMinimapFromLowHp;
            _worldPrompt.Dispose();
        }

        private void Update()
        {
            if (!IsGameplayHudVisible || _ctrl == null || _ctrl.Session == null) return;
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
            //    Topo-esquerdo: Cartão do Herói (Retrato + Nome + Nível + Relógio Cósmico + Recursos + Fome/Sede + Buffs)
            //    Rodapé-esquerdo: Barra Cósmica de EXP
            //    Rodapé-central: Barras Líquidas de HP/MP + 8 Skills da Classe + Menu de Atalhos
            CompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                         ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            CompactHud.Initialize(canvasGo.transform, session, _font, showSkillSlots: true);

            // 2) Barra de Alvo / Boss no topo central (ativa apenas durante combate)
            TargetHeaderHud = gameObject.GetComponent<CombatTargetHeaderHud>()
                              ?? gameObject.AddComponent<CombatTargetHeaderHud>();
            TargetHeaderHud.Initialize(canvasGo.transform, _font);
            TargetHeaderHud.Hide();

            // 3) Trilho Direito Padrão: Minimapa Holográfico + Botão Teletransporte Nave-Mãe + Feed de Saque + Dock Consumíveis
            LootFeedOverlay.Ensure();
            LootFeedOverlay.ConfigureRightColumn(LootFeedLayout.Top, LootFeedLayout.DefaultBottomReserve);
            LowHpBloodOverlay.Ensure().BindSession(session);

            var anchorGo = new GameObject("TerraNovaHeroMinimapAnchor");
            anchorGo.transform.SetParent(transform, false);
            _heroMinimapAnchor = anchorGo.transform;
            _minimapSource = new TerraNovaMinimapSceneSource(_ctrl, _heroMinimapAnchor);
            UnifiedMinimap = KharDunHudMinimap.Build(canvasGo.transform, _font, _minimapSource);
            UnifiedMinimap?.SetTeleportToShipHandler(() => _ctrl?.ReturnToMotherShipScene());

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

            // 6) Modais de Sistemas / Combate Orbital / Ficha + Atalhos Universais
            BuildBottomCombatBar(canvasGo.transform);
            BuildFreeRoamArenaPanel(canvasGo.transform);
            BuildOrbitalMarshalPanel(canvasGo.transform);
            BuildSideDrawer(canvasGo.transform);

            if (session != null)
                GameplayUiRuntime.Ensure(gameObject, session);
            var shortcutsMenu = canvasGo.GetComponentInChildren<HudShortcutsMenu>(true) ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(() => _ctrl != null ? _ctrl.BuildShortcutHost() : null);

            CharacterModal = gameObject.AddComponent<CharacterSheetModal>();
            CharacterModal.Initialize(_ctrl, canvasGo.transform, _font);

            RefreshPartyHud(force: true);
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
                : (!string.IsNullOrWhiteSpace(squad[0].Name) ? squad[0].Name.Trim() : LocalizationCatalog.T("Portador", "Bearer", GameSettingsManager.CurrentLanguage));

            int start = includeLeader ? 0 : 1;
            for (int i = start; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u == null) continue;
                bool isLeader = i == 0;
                bool isProtag = PartyLeaderSwitchRules.IsProtagonistUnit(u);
                string portraitKey = PartyPortraitResolver.ResolveKey(u, heroPortraitId, female, s.Avatar, i);
                string name = isProtag ? heroName : (!string.IsNullOrWhiteSpace(u.Name) ? u.Name.Trim() : PartyCompanionIds.ValeriusDisplayName);
                string role = isProtag
                    ? ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(female)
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
                    Hunger01 = u.Hunger01,
                    Thirst01 = u.Thirst01,
                    HasSurvivalData = true,
                    DiedFromSurvival = u.DiedFromStarvationOrDehydration,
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
            bool hasTarget = canShow && _ctrl.TryGetNearbyInteractableWorldPosition(out Vector3 worldPos, out string label);
            string promptText = hasTarget ? WorldInteractPromptView.CurrentInteractText(label, socketIsName: false) : "";
            _worldPrompt.SetAccentOverride(null);
            _worldPrompt.Tick(Camera.main, hasTarget ? worldPos : Vector3.zero, promptText, hasTarget, dt);
        }

        private void BuildBottomCombatBar(Transform root)
        {
            _combatBar = CreatePanel(root, "CombatBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1240f, 162f), new Color(0.032f, 0.050f, 0.102f, 0.95f));

            _combatOrderText = CreateText(_combatBar.transform, "CTOrder", "Barra CT...", 16, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.76f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -4f));

            // Linha Dinâmica de Skills da Unidade Ativa (Ícones 256×256 únicos clicáveis diretamente na barra de combate!)
            var skillRow = new GameObject("CombatSkillSlotsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            skillRow.transform.SetParent(_combatBar.transform, false);
            var srt = (RectTransform)skillRow.transform;
            srt.anchorMin = new Vector2(0f, 0.36f);
            srt.anchorMax = new Vector2(1f, 0.76f);
            srt.offsetMin = new Vector2(12f, 3f);
            srt.offsetMax = new Vector2(-12f, -3f);
            var shl = skillRow.GetComponent<HorizontalLayoutGroup>();
            shl.spacing = 6f;
            shl.childForceExpandWidth = true;
            shl.childForceExpandHeight = true;
            _combatSkillSlotsRow = skillRow.transform;

            var actions = new GameObject("CombatActions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actions.transform.SetParent(_combatBar.transform, false);
            var rt = (RectTransform)actions.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0.36f);
            rt.offsetMin = new Vector2(12f, 6f);
            rt.offsetMax = new Vector2(-12f, -2f);
            var hl = actions.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            CreateSkillIconButton(actions.transform, "Modo: Mover", "action_move", new Color(0.18f, 0.38f, 0.62f), () => _ctrl.SetCombatActionMode("move", null));
            CreateSkillIconButton(actions.transform, "Golpe Tático", "skill_basic_strike", new Color(0.58f, 0.22f, 0.18f), () => _ctrl.SetCombatActionMode("skill", "skill_basic_strike"));
            var sigBtn = CreateSkillIconButton(actions.transform, "Skill Classe/Sub", "skill_basic_strike", new Color(0.45f, 0.20f, 0.58f), () => _ctrl.SelectUnitSignatureSkill(), out _sigSkillBtnIcon);
            _sigSkillBtnText = sigBtn.GetComponentInChildren<Text>();
            CreateSkillIconButton(actions.transform, "Mochila / Poção", "action_potion_bag", new Color(0.18f, 0.48f, 0.34f), () => _ctrl.OpenCharacterModal(_ctrl.ActiveCombatUnitId));
            CreateSkillIconButton(actions.transform, "Trocar Unidade (Tab)", "action_switch_unit", new Color(0.24f, 0.28f, 0.36f), () => _ctrl.CycleActiveCombatUnit());
            CreateSkillIconButton(actions.transform, "Esperar (CT=40)", "action_wait", new Color(0.24f, 0.24f, 0.28f), () => _ctrl.WaitActiveUnit());
            _forfeitPvpBtn = CreateButton(actions.transform, "Sair PvP", new Color(0.44f, 0.12f, 0.18f), () => _ctrl.ForfeitPvP()).gameObject;

            _combatBar.SetActive(false);
        }

        private void BuildFreeRoamArenaPanel(Transform root)
        {
            _freeRoamArenaPanel = CreatePanel(root, "FreeRoamArenaFFXIBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(1280f, 246f), new Color(0.05f, 0.08f, 0.14f, 0.94f));

            _freeRoamArenaStatusText = CreateText(_freeRoamArenaPanel.transform, "ArenaStatusTxt", "Arena Livre 360° (FFXI + FFT)", 14, TextAnchor.UpperLeft,
                new Vector2(0f, 0.64f), new Vector2(1f, 1f), new Vector2(14f, 4f), new Vector2(-14f, -6f));
            _freeRoamArenaStatusText.color = new Color(0.92f, 0.96f, 1.0f);

            var row1 = new GameObject("ArenaRow1", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row1.transform.SetParent(_freeRoamArenaPanel.transform, false);
            var r1 = (RectTransform)row1.transform;
            r1.anchorMin = new Vector2(0f, 0.42f);
            r1.anchorMax = new Vector2(1f, 0.64f);
            r1.offsetMin = new Vector2(10f, 2f);
            r1.offsetMax = new Vector2(-10f, -2f);
            var hl1 = row1.GetComponent<HorizontalLayoutGroup>();
            hl1.spacing = 6f; hl1.childForceExpandWidth = true; hl1.childForceExpandHeight = true;

            var pBtn = CreateSkillIconButton(row1.transform, "Pausa (Espaço)", "action_pause", new Color(0.46f, 0.32f, 0.12f), () => _ctrl.ToggleFreeRoamArenaPause());
            _freeRoamPauseText = pBtn.GetComponentInChildren<Text>();
            CreateSkillIconButton(row1.transform, "[1] Weapon Skill", "ws_savage_blade", new Color(0.62f, 0.22f, 0.16f), () => _ctrl.TriggerArenaWeaponSkill("ws_savage_blade"), out _arenaWsBtnIcon);
            CreateSkillIconButton(row1.transform, "[2] Magia Fogo", "arc_fire", new Color(0.54f, 0.20f, 0.42f), () => _ctrl.TriggerArenaMagic(ElementType.Fire));
            CreateSkillIconButton(row1.transform, "[4] Sneak+Trick", "action_sneak_trick", new Color(0.24f, 0.40f, 0.56f), () => _ctrl.TriggerArenaSneakTrick());
            CreateSkillIconButton(row1.transform, "[5] Utsusemi (4x)", "action_utsusemi", new Color(0.22f, 0.34f, 0.54f), () => _ctrl.TriggerArenaUtsusemi());
            CreateSkillIconButton(row1.transform, "High Jump", "action_high_jump", new Color(0.32f, 0.36f, 0.22f), () => _ctrl.TriggerArenaJump(false));
            CreateSkillIconButton(row1.transform, "[6] Rollback", "action_rollback", new Color(0.18f, 0.48f, 0.46f), () => _ctrl.TriggerArenaRollback());
            CreateSkillIconButton(row1.transform, "Slow→Stop", "action_slow_stop", new Color(0.36f, 0.24f, 0.56f), () => _ctrl.TriggerArenaSlowStop());

            var row2 = new GameObject("ArenaRow2", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row2.transform.SetParent(_freeRoamArenaPanel.transform, false);
            var r2 = (RectTransform)row2.transform;
            r2.anchorMin = new Vector2(0f, 0.20f);
            r2.anchorMax = new Vector2(1f, 0.42f);
            r2.offsetMin = new Vector2(10f, 2f);
            r2.offsetMax = new Vector2(-10f, -2f);
            var hl2 = row2.GetComponent<HorizontalLayoutGroup>();
            hl2.spacing = 6f; hl2.childForceExpandWidth = true; hl2.childForceExpandHeight = true;

            CreateSkillIconButton(row2.transform, "GearSwap: TP Set", "action_gearswap_tp", new Color(0.24f, 0.38f, 0.24f), () => _ctrl.SwapArenaGearSet(EquipsetContext.TpEngaged));
            CreateSkillIconButton(row2.transform, "[3] DT (-50% Dano)", "action_gearswap_dt", new Color(0.58f, 0.36f, 0.10f), () => _ctrl.SwapArenaGearSet(EquipsetContext.DamageTaken));
            CreateSkillIconButton(row2.transform, "[7] Empurrão/Queda", "action_knockback", new Color(0.54f, 0.30f, 0.14f), () => _ctrl.TriggerArenaKnockback());
            var arcBtn = CreateSkillIconButton(row2.transform, "⚡ Arco Fractal", "arc_thun", new Color(0.16f, 0.34f, 0.62f), () => _ctrl.TriggerArenaStormSkill("storm_fractal_arc"));
            _stormArcBtnText = arcBtn.GetComponentInChildren<Text>();
            CreateSkillIconButton(row2.transform, "🌀 Orbe Vórtice", "arc_bliz", new Color(0.20f, 0.38f, 0.68f), () => _ctrl.TriggerArenaStormSkill("storm_vortex_orb"));
            var judgBtn = CreateSkillIconButton(row2.transform, "⛈ Juízo Celestial", "arc_thun", new Color(0.26f, 0.24f, 0.68f), () => _ctrl.TriggerArenaStormSkill("storm_sky_judgment"));
            _stormJudgmentBtnText = judgBtn.GetComponentInChildren<Text>();
            CreateSkillIconButton(row2.transform, "⚡ Campo Tempestade", "arc_thun", new Color(0.34f, 0.18f, 0.62f), () => _ctrl.TriggerArenaStormSkill("storm_sovereign_field"));
            CreateButton(row2.transform, "Recuar da Arena", new Color(0.46f, 0.14f, 0.18f), () => _ctrl.RetreatFromFreeRoamArena());

            // 3ª Barra: Gerenciador de Party (1–5 Membros) + Atalhos do Cenário Branco de Testes (DEV-only)!
            var row3 = new GameObject("ArenaRow3_PartyAndSandbox", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _arenaRow3SandboxDev = row3;
            row3.transform.SetParent(_freeRoamArenaPanel.transform, false);
            var r3 = (RectTransform)row3.transform;
            r3.anchorMin = new Vector2(0f, 0f);
            r3.anchorMax = new Vector2(1f, 0.20f);
            r3.offsetMin = new Vector2(10f, 4f);
            r3.offsetMax = new Vector2(-10f, -2f);
            var hl3 = row3.GetComponent<HorizontalLayoutGroup>();
            hl3.spacing = 6f; hl3.childForceExpandWidth = true; hl3.childForceExpandHeight = true;

            CreateButton(row3.transform, "Party -1 Membro", new Color(0.28f, 0.22f, 0.36f), () => _ctrl.AdjustPartySize(-1));
            CreateButton(row3.transform, "Party +1 Membro (Máx 5)", new Color(0.18f, 0.42f, 0.56f), () => _ctrl.AdjustPartySize(+1));
            CreateButton(row3.transform, "Montar Party (1–5)", new Color(0.22f, 0.36f, 0.52f), () => _ctrl.OpenPartyManagementPanel());
            CreateButton(row3.transform, "Subir Cubo +3.0m (Queda)", new Color(0.42f, 0.34f, 0.14f), () => _ctrl.TeleportLeaderToWhiteboxCubeHill(6.8f, 2.5f, "Colina Cubo Leste (+3.0m)"));
            CreateButton(row3.transform, "Subir Torre +4.5m", new Color(0.52f, 0.26f, 0.14f), () => _ctrl.TeleportLeaderToWhiteboxCubeHill(-7.5f, 6.5f, "Torre Cubo Alta (+4.5m)"));
            CreateSkillIconButton(row3.transform, "Monk (3.5m+) / Espada", "action_monk_toggle", new Color(0.44f, 0.24f, 0.46f), () => _ctrl.ToggleArenaLeaderMonkMode());
            CreateButton(row3.transform, "Resetar 3 Monstros", new Color(0.16f, 0.44f, 0.34f), () => _ctrl.EnterWhiteboxCombatTestArena());

            _freeRoamArenaPanel.SetActive(false);
        }

        private void BuildOrbitalMarshalPanel(Transform root)
        {
            _orbitalPanel = CreatePanel(root, "OrbitalMarshalPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(980f, 156f), new Color(0.06f, 0.08f, 0.16f, 0.94f));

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

            CreateButton(row.transform, "Configurar Frota (Hangar)", new Color(0.22f, 0.32f, 0.50f), () => ToggleTab(HudTab.Hangar));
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
            _drawerBackdrop.GetComponent<Image>().color = new Color(0.01f, 0.015f, 0.035f, 0.62f);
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
            _drawerPanel.GetComponent<Image>().color = new Color(0.035f, 0.05f, 0.095f, 0.97f);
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
            himg.color = new Color(0.10f, 0.13f, 0.22f, 0.95f);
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

            var closeBtn = CreateButton(header.transform, "✕", new Color(0.52f, 0.16f, 0.18f, 0.95f), () => ToggleTab(HudTab.None),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-52f, -20f), new Vector2(-12f, 20f));
            var cb = closeBtn.colors;
            cb.highlightedColor = new Color(1f, 0.55f, 0.55f);
            cb.pressedColor = new Color(0.7f, 0.25f, 0.25f);
            closeBtn.colors = cb;
            var closeLbl = closeBtn.GetComponentInChildren<Text>();
            if (closeLbl != null) { closeLbl.fontSize = 20; closeLbl.fontStyle = FontStyle.Bold; }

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
            const string msg = "🌍 Tela da Base Planetária reservada! Conquiste seu 1º planeta na galáxia para desbloquear Colônia & Produção.";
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
            if (_openTab != tab)
            {
                _openTab = tab;
                SetSystemsModalOpen(true);
            }
            RefreshDrawerContent();
        }

        public void ToggleTab(HudTab tab)
        {
            if (tab != HudTab.None && _openTab != tab && IsPlanetaryBaseTabBlocked(tab))
            {
                NotifyPlanetaryBaseLocked();
                return;
            }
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
            if (_ctrl == null || _ctrl.Session == null) return;
            var s = _ctrl.Session;

            if (CompactHud != null)
                CompactHud.Refresh(s);
            if (UnifiedMinimap != null)
                UnifiedMinimap.Rebake(force: false);
            if (SideItemsDock != null)
                SideItemsDock.Bind(s, () => _ctrl != null ? _ctrl.BuildShortcutHost() : null, ShowSurfaceToast);
            RefreshPartyHud(force: true);

            bool isBattleMode = s.CurrentMode == GameModeState.TacticalCombat || s.CurrentMode == GameModeState.PvPArena;
            bool isFreeArena = s.CurrentMode == GameModeState.FreeRoamArenaCombat && s.ArenaCombat != null;
            // O HUD Unificado AAA (CompactSceneVitalsAndClassBarHud) substitui visualmente as antigas caixas retangulares _combatBar e _freeRoamArenaPanel!
            _combatBar.SetActive(false);
            if (_freeRoamArenaPanel != null) _freeRoamArenaPanel.SetActive(false);
            if (_arenaRow3SandboxDev != null) _arenaRow3SandboxDev.SetActive(s.IsWhiteboxSandboxArena && DevModeController.IsDevModeEnabled);
            if (_orbitalSkipDevBtn != null) _orbitalSkipDevBtn.SetActive(DevModeController.IsDevModeEnabled);
            if (_forfeitPvpBtn != null) _forfeitPvpBtn.SetActive(s.CurrentMode == GameModeState.PvPArena);
            if (_orbitalPanel != null) _orbitalPanel.SetActive(s.CurrentMode == GameModeState.OrbitalCombat);
            RefreshInteractPrompt();

            if (isFreeArena)
            {
                var arena = s.ArenaCombat;
                var hero = arena.Get(s.ArenaLeaderUnitId);
                var target = arena.Get(s.ArenaSelectedTargetId) ?? arena.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));
                if (_freeRoamPauseText != null)
                    _freeRoamPauseText.text = arena.IsTacticalPaused ? "PAUSADO (Espaço)" : "Tempo Real (Espaço)";
                if (_arenaWsBtnIcon != null && hero != null)
                {
                    string wsKey = hero.EffectiveIsMonk ? "ws_victory_smite" : (!string.IsNullOrEmpty(hero.PreferredWeaponSkillId) ? hero.PreferredWeaponSkillId : "ws_savage_blade");
                    _arenaWsBtnIcon.texture = CombatSkillIconResolver.Resolve(wsKey, hero.ArcanaClassId);
                }

                string heroLine = hero != null
                    ? $"{hero.Name} · HP {hero.CurrentHp}/{hero.MaxHp} · MP {hero.CurrentMp}/{hero.MaxMp} · TP {hero.Tp}/3000 · MovePts {hero.MovePoints:0.0}/{hero.MaxMovePoints:0.0} · Set: {hero.GearSwap.ActiveContext}" +
                      (hero.UtsusemiShadows > 0 ? $" · Sombras:{hero.UtsusemiShadows}" : "") +
                      (hero.QuantumRollback.IsActive ? $" · Rollback:{hero.QuantumRollback.RemainingSeconds:0}s" : "")
                    : "Herói indisponível";

                string posLine = (hero != null && target != null)
                    ? BuildArenaPositioningLine(arena, hero, target)
                    : "Posicionamento Tático: aguarde alvo";

                string enemyLine = target != null
                    ? $"Alvo: {target.Name} · HP {ArenaHpDisplay.Displayed(target)}/{target.MaxHp} · TP {target.Tp}/3000{(target.CurrentHp <= target.MaxHp * 0.25f ? " [!<25% TP MOVE!]" : "")}" +
                      $" · Ódio Top: {target.Enmity.GetTopHateUnitId() ?? "Nenhum"}" +
                      (target.SkillchainState.IsMagicBurstOpen ? $" · ★ MAGIC BURST [{target.SkillchainState.LastFormedSkillchain}] ({target.SkillchainState.MagicBurstWindowRemaining:0.0}s)!" : "")
                    : "Sem alvo vivo";

                string partyTag = s.Party != null ? $" · {s.Party.BuildSummaryLine()}" : "";
                string modeTag = s.IsWhiteboxSandboxArena ? "🧪 CENÁRIO BRANCO (COLINAS CUBO)" : "ARENA LIVRE 360°";
                if (_freeRoamArenaStatusText != null)
                    _freeRoamArenaStatusText.text = $"{modeTag} (WASD = Mover) · {posLine}{partyTag}\n{heroLine}\n{enemyLine}";

                if (TargetHeaderHud != null)
                    TargetHeaderHud.RefreshForArena(arena, s.ArenaLeaderUnitId, s.ArenaSelectedTargetId);

                // Destaque visual de COMBO! nos botões quando Campo Amplificador ou Orbe Detonável está ativo!
                bool hasFieldBuff = hero != null && arena.FieldEntities.IsUnitEmpoweredByField(hero, out _);
                bool hasDetonatableOrb = arena.FieldEntities.HasDetonatableOrbForTeam(true, out _);
                if (_stormArcBtnText != null)
                    _stormArcBtnText.text = hasFieldBuff ? "⚡ Arco [COMBO +35%!]" : "⚡ Arco Fractal";
                if (_stormJudgmentBtnText != null)
                    _stormJudgmentBtnText.text = hasDetonatableOrb ? "⛈ Juízo [DETONAR ORBE!]" : "⛈ Juízo Celestial";
            }
            else if (isBattleMode && TargetHeaderHud != null)
            {
                TargetHeaderHud.RefreshForTacticalCombat(s.Combat, null, _ctrl.ActiveCombatUnitId);
            }
            else if (TargetHeaderHud != null)
            {
                TargetHeaderHud.Hide();
            }

            if (isBattleMode)
            {
                if (_pauseBtnText != null)
                    _pauseBtnText.text = s.Combat.IsTacticalPaused ? "PAUSADO (Espaço)" : "Tempo Real (Espaço)";
                if (_sigSkillBtnText != null)
                {
                    var selSk = JobCatalog.GetSkill(_ctrl.SelectedCombatSkillId);
                    _sigSkillBtnText.text = _ctrl.CombatActionMode == "skill" && selSk != null
                        ? $"{selSk.Name} (MP {selSk.MpCost})"
                        : "Ciclar Skill";
                    if (_sigSkillBtnIcon != null)
                    {
                        var activeU = s.Combat.Units.Find(u => u.UnitId == _ctrl.ActiveCombatUnitId && u.IsAlive);
                        _sigSkillBtnIcon.texture = CombatSkillIconResolver.Resolve(
                            selSk != null ? selSk.Id : "skill_basic_strike",
                            activeU?.ArcanaClassId);
                    }
                }
                RefreshTacticalSkillSlotsRow(s);

                var parts = new List<string>();
                foreach (var u in s.Combat.Units)
                {
                    if (!u.IsAlive) continue;
                    string marker = u.UnitId == _ctrl.ActiveCombatUnitId ? "*" : "";
                    parts.Add($"{marker}{u.Name}: HP {u.CurrentHp}/{u.MaxHp} CT {(int)u.ChargeTime}%");
                }
                _combatOrderText.text = string.Join("  |  ", parts);
            }

            if (s.CurrentMode == GameModeState.OrbitalCombat && s.ActiveOrbitalBattle != null && _orbitalDetailText != null)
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

            if (_drawerPanel.activeSelf) RefreshDrawerContent();
            if (CharacterModal != null && CharacterModal.IsOpen) CharacterModal.Refresh();
        }

        private void RefreshDrawerContent()
        {
            if (_drawerContent == null) return;
            foreach (Transform c in _drawerContent) Destroy(c.gameObject);

            var s = _ctrl.Session;
            switch (_openTab)
            {
                case HudTab.InventoryCraft:
                    var activeHero = s.PlayerSquad.Find(x => x.UnitId == _ctrl.SelectedJobsUnitId) ?? s.PlayerSquad[0];
                    _drawerTitle.text = $"Inventário ({s.Inventory.Stacks.Count}/{s.Inventory.MaxSlots}) & Equipamentos";
                    AddDrawerLabel($"Mochila Médica Nv.{s.MedicalBackpack.Tier} [{s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity} itens de cura] · Alvo: {activeHero.Name}");
                    foreach (var mb in s.MedicalBackpack.StoredItems)
                    {
                        var mbDef = ItemCatalog.Get(mb.ItemId);
                        string mid = mb.ItemId;
                        CreateButton(_drawerContent, $"Usar da Mochila: {mbDef?.Name ?? mid} (×{mb.Quantity}) em {activeHero.Name}",
                            new Color(0.18f, 0.44f, 0.30f), () => _ctrl.UseMedicalItemOnUnit(activeHero.UnitId, mid));
                    }

                    AddDrawerLabel("─── Itens no Inventário ───");
                    foreach (var st in s.Inventory.Stacks)
                    {
                        var def = ItemCatalog.Get(st.ItemId);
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
                            CreateButton(_drawerContent, $"  Guardar 1x na Mochila ({s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity})",
                                new Color(0.18f, 0.42f, 0.36f), () => _ctrl.StoreMedicalItem(sid, 1));
                        }
                        else if (def != null && def.IsMedicalSupply)
                        {
                            CreateButton(_drawerContent, $"  Guardar 1x na Mochila ({s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity})",
                                new Color(0.18f, 0.42f, 0.36f), () => _ctrl.StoreMedicalItem(sid, 1));
                        }
                    }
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
                    foreach (var u in s.PlayerSquad)
                    {
                        string uid = u.UnitId;
                        bool sel = uid == _ctrl.SelectedJobsUnitId;
                        CreateButton(_drawerContent,
                            $"{(sel ? "▶ " : "")}{u.Name} · Nv.{u.Level} · {JobCatalog.Get(u.ActiveJob).Name}",
                            sel ? new Color(0.24f, 0.44f, 0.62f) : new Color(0.18f, 0.22f, 0.30f),
                            () => _ctrl.SelectJobsUnit(uid));
                    }

                    var unit = s.PlayerSquad.Find(x => x.UnitId == _ctrl.SelectedJobsUnitId) ?? s.PlayerSquad[0];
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
                        {
                            int mins = Mathf.FloorToInt(pb.RemainingSeconds / 60f);
                            int secs = Mathf.FloorToInt(pb.RemainingSeconds % 60f);
                            AddDrawerLabel($"  ◆ {pb.Name} [{mins:00}:{secs:00} · {pb.RemainingCombats} comb.] → {pb.BuildCompactSummary()}");
                        }
                    }

                    if (unit.ActiveFoodBuffs != null && unit.ActiveFoodBuffs.Count > 0)
                    {
                        AddDrawerLabel("─── Buffs de Comida Ativos ───");
                        foreach (var fb in unit.ActiveFoodBuffs)
                            AddDrawerLabel($"  ★ {fb.Name} ({fb.RemainingCombats} combates / {fb.RemainingDays} dias)");
                    }

                    AddDrawerLabel($"─── Classes Arcanas Desbloqueadas ({s.SideQuests.UnlockedArcanaClassIds.Count}/22) ───");
                    foreach (var clsId in s.SideQuests.UnlockedArcanaClassIds)
                    {
                        string cId = clsId;
                        bool isCur = string.Equals(unit.ArcanaClassId, cId, StringComparison.OrdinalIgnoreCase);
                        CreateButton(_drawerContent, isCur ? $"★ Classe Ativa: {cId}" : $"  Equipar Classe Arcana: {cId}",
                            isCur ? new Color(0.20f, 0.48f, 0.36f) : new Color(0.22f, 0.28f, 0.44f),
                            () => _ctrl.SwitchUnitArcanaClass(unit.UnitId, cId));
                    }

                    AddDrawerLabel("─── Árvore de Classes (Tier 1 → Tier 4) ───");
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
                                equipped ? new Color(0.20f, 0.48f, 0.30f) : new Color(0.26f, 0.32f, 0.42f),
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
                    var mine = s.ResourceMine.GetOrCreateMine(activePlanet.PlanetId);
                    var workers = s.ResourceMine.GetWorkersOnPlanet(activePlanet.PlanetId);
                    int maxWorkers = s.ResourceMine.GetMaxWorkersForMine(mine.MineLevel);

                    AddDrawerLabel($"═══ Mina de {activePlanet.Name} (Nv.{mine.MineLevel}/5) ═══");
                    AddDrawerLabel($"Raridade: {ResourceMineSystem.GetRarityDisplayName(activePlanet.Rarity)} · Monstros Defendendo: {ResourceMineSystem.GetDefenderMonsterCount(activePlanet.Rarity, activePlanet.DangerLevel)}");
                    AddDrawerLabel($"Produz na Mina: {ResourceMineSystem.FormatPlanetResources(activePlanet.AvailableResources)}");
                    AddDrawerLabel($"Estoque Global: Metais {s.ResourceMine.Metals} | Mat. Orgânica {s.ResourceMine.OrganicMatter} | Minerais {s.ResourceMine.Minerals}");
                    AddDrawerLabel($"Mineradores Ativos no Planeta: {workers.Count}/{maxWorkers}");

                    CreateButton(_drawerContent, $"Contratar Robô Minerador ({s.ResourceMine.GetRecruitCostGold(MinerKind.Robot):N0} SOB) — Bônus Metais/Minerais",
                        new Color(0.20f, 0.42f, 0.54f), () => _ctrl.RecruitMiner(MinerKind.Robot));
                    CreateButton(_drawerContent, $"Contratar Ser Bio-Minerador ({s.ResourceMine.GetRecruitCostGold(MinerKind.Being):N0} SOB) — Bônus Mat. Orgânica/Minerais",
                        new Color(0.20f, 0.48f, 0.32f), () => _ctrl.RecruitMiner(MinerKind.Being));
                    CreateButton(_drawerContent, $"Evoluir Mina de {activePlanet.Name} [Nv.{mine.MineLevel}/5] → {200 * mine.MineLevel:N0} SOB",
                        new Color(0.44f, 0.34f, 0.18f), () => _ctrl.UpgradePlanetMine());
                    CreateButton(_drawerContent, "Minerar Manualmente na Mina Agora (-2 Energia)",
                        new Color(0.36f, 0.28f, 0.46f), () => _ctrl.MineDirectlyNow());

                    foreach (var w in workers)
                    {
                        AddDrawerLabel($"  • {w.Name} ({(w.Kind == MinerKind.Robot ? "Robô" : "Ser")}) · Eficiência {(int)(w.Efficiency * 100)}%");
                    }

                    AddDrawerLabel("─── Módulos da Base & Nave ───");
                    CreateButton(_drawerContent, "Cozinha da Base (Cozinhar Alimentos & Banquetes Especiais)",
                        new Color(0.54f, 0.36f, 0.14f), () => _ctrl.OpenBaseKitchenModal());
                    CreateButton(_drawerContent, "Administração da Nave (Gerenciar Itens & Skills)",
                        new Color(0.14f, 0.44f, 0.62f), () => _ctrl.OpenGroundBaseShipArsenalModal());
                    foreach (var kv in BaseUpgradeManager.Catalog)
                    {
                        var mod = kv.Key;
                        var def = kv.Value;
                        int lv = s.Upgrades.GetLevel(mod);
                        var (gold, met, org, min) = s.Upgrades.GetNextUpgradeCost(mod);
                        CreateButton(_drawerContent, $"{def.Name} [Nv.{lv}/{def.MaxLevel}] → {gold:N0} SOB + {met}M/{org}O/{min}Min",
                            new Color(0.24f, 0.34f, 0.44f), () => _ctrl.UpgradeBase(mod));
                    }
                    break;

                case HudTab.TradeAndDiplomacy:
                    var planet = s.ActivePlanet;
                    bool discount = s.Events.IsNomadMerchantActive;
                    var standing = s.Trade.GetStanding(planet.ControllingFaction);
                    string facLabel = TradeDiplomacyEngine.GetFactionDisplayName(planet.ControllingFaction);
                    string dipLabel = TradeDiplomacyEngine.GetDiplomaticTierLabel(s.Trade.GetDiplomaticTier(planet.ControllingFaction));
                    _drawerTitle.text = $"Mercado: {planet.Name} · {facLabel} (Rep {standing.Reputation} · {dipLabel})";
                    CreateButton(_drawerContent, $"Presente Diplomático (50 SOB → +2 Rep {facLabel})",
                        new Color(0.32f, 0.24f, 0.44f), () => _ctrl.SendDiplomaticGift());
                    if (!standing.HasTradePact)
                    {
                        CreateButton(_drawerContent, $"Assinar Pacto Comercial ({TradeDiplomacyEngine.TradePactSignCostSovereigns} SOB · Req. Rep {TradeDiplomacyEngine.MinReputationForTradePact}+)",
                            new Color(0.48f, 0.36f, 0.14f), () => _ctrl.SignFactionTradePact(planet.ControllingFaction));
                    }

                    AddDrawerLabel("─── Comprar Sementes, Poções de Buff & Suprimentos ───");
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

                    AddDrawerLabel("─── Vender Colheitas / Produtos / Minérios ───");
                    foreach (var st in s.Inventory.Stacks)
                    {
                        var def = ItemCatalog.Get(st.ItemId);
                        if (def == null || def.Category == ItemCategory.Seed || !def.CanSell) continue; // históricos/Pets nunca à venda
                        int sell = s.Trade.GetSellPrice(st.ItemId, st.Quality, planet);
                        string sid = st.ItemId;
                        var qual = st.Quality;
                        CreateButton(_drawerContent, $"Vender 1x {def.Name} [{qual}] — +{sell:N0} SOB",
                            new Color(0.46f, 0.34f, 0.16f), () => _ctrl.SellMarketItem(sid, qual));
                    }

                    AddDrawerLabel("─── Contratos Comerciais Interplanetários ───");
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
                    _drawerTitle.text = $"Crônicas & Missões  ·  ✦ Pó de Estrela: {s.CrystalDust}";
                    CreateButton(_drawerContent, $"{(_missionSubTab == 0 ? "▶ " : "")}1. História Principal (Crônicas de ANU)",
                        _missionSubTab == 0 ? new Color(0.56f, 0.38f, 0.14f) : new Color(0.20f, 0.24f, 0.32f),
                        () => { _missionSubTab = 0; RefreshAll(); });
                    CreateButton(_drawerContent, $"{(_missionSubTab == 1 ? "▶ " : "")}2. Secundárias & Classes ({s.SideQuests.UnlockedArcanaClassIds.Count}/22)",
                        _missionSubTab == 1 ? new Color(0.22f, 0.44f, 0.56f) : new Color(0.20f, 0.24f, 0.32f),
                        () => { _missionSubTab = 1; RefreshAll(); });
                    CreateButton(_drawerContent, $"{(_missionSubTab == 2 ? "▶ " : "")}3. Diárias · Pó de Estrela ({s.DailyMissions.ClaimedCountToday}/{s.DailyMissions.TodayMissions.Count})",
                        _missionSubTab == 2 ? new Color(0.36f, 0.22f, 0.54f) : new Color(0.20f, 0.24f, 0.32f),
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
                            CreateButton(_drawerContent, "[DEV] 🐉 Wyrm Abissal na Arena Livre 360°",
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
                                    (ms.SelectedChapterStance == ChapterConsequenceStance.ShortcutAtCost ? "▶ " : "") + spec.ShortcutOptionLabel,
                                    ms.SelectedChapterStance == ChapterConsequenceStance.ShortcutAtCost ? new Color(0.56f, 0.24f, 0.16f) : new Color(0.36f, 0.20f, 0.18f),
                                    () => _ctrl.SelectMainStoryStance(ChapterConsequenceStance.ShortcutAtCost));

                                CreateButton(_drawerContent,
                                    (ms.SelectedChapterStance == ChapterConsequenceStance.CompassionBrutalHorde ? "▶ " : "") + spec.CompassionOptionLabel,
                                    ms.SelectedChapterStance == ChapterConsequenceStance.CompassionBrutalHorde ? new Color(0.66f, 0.16f, 0.22f) : new Color(0.42f, 0.16f, 0.24f),
                                    () => _ctrl.SelectMainStoryStance(ChapterConsequenceStance.CompassionBrutalHorde));

                                CreateButton(_drawerContent,
                                    (ms.SelectedChapterStance == ChapterConsequenceStance.AwakenedThirdWay ? "▶ " : "") + spec.ThirdWayOptionLabel,
                                    ms.SelectedChapterStance == ChapterConsequenceStance.AwakenedThirdWay ? new Color(0.18f, 0.48f, 0.56f) : new Color(0.18f, 0.32f, 0.40f),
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
                                    (!ms.PlayAsAngelicaSolisBearer ? "▶ " : "") + $"Manter {ms.ProtagonistCustomName} como [Portador] (Angelica transfere a Chama)",
                                    !ms.PlayAsAngelicaSolisBearer ? new Color(0.24f, 0.46f, 0.34f) : new Color(0.22f, 0.30f, 0.36f),
                                    () => _ctrl.ChooseChapter2BearerIdentity(false));
                                CreateButton(_drawerContent,
                                    (ms.PlayAsAngelicaSolisBearer ? "▶ " : "") + "Assumir Angelica Solis como [Portador] (Mesmo inventário & história linear)",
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
                                AddDrawerLabel($"  † {fallen.AnchorNpcName}: {fallen.NoteOrEpitaph}");
                        }

                        if (ms.UnlockedLifeLessons.Count > 0)
                        {
                            AddDrawerLabel($"─── Códice da Borboleta ({ms.UnlockedLifeLessons.Count} Lições) ───");
                            foreach (var lesson in ms.UnlockedLifeLessons)
                                AddDrawerLabel($"  ◈ {lesson.LessonTitle}{(lesson.AwakenedViaThirdWay ? " [DESPERTO]" : "")}");
                        }
                    }
                    else if (_missionSubTab == 1)
                    {
                        AddDrawerLabel($"─── Missões Secundárias & Desbloqueio de Classes ({s.SideQuests.CompletedQuestIds.Count}/{SideQuestCatalog.AllQuests.Count}) ───");
                        foreach (var sq in SideQuestCatalog.AllQuests)
                        {
                            var st = SideQuestCatalog.GetStatus(s.SideQuests, sq.QuestId, s.MainStory.CurrentChapterIndex);
                            if (st == SideQuestStatus.Completed) continue;

                            string sqId = sq.QuestId;
                            var activeEntry = s.SideQuests.AcceptedQuests.Find(a => a.QuestId == sqId);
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

                        foreach (var dm in s.DailyMissions.TodayMissions)
                        {
                            string tId = dm.TemplateId;
                            string statusTag = dm.Claimed ? "[RESGATADA]" : (dm.IsReadyToClaim ? "[PRONTA!]" : $"[{dm.CurrentCount}/{dm.TargetCount}]");
                            AddDrawerLabel($"• {dm.Title} {statusTag} — {dm.Description}");
                            AddDrawerLabel($"  Recompensa: +{dm.RewardCrystalDust} Pó de Estrela · +{dm.RewardGold:N0} SOB · +{dm.RewardJp} JP");
                            if (dm.IsReadyToClaim)
                            {
                                CreateButton(_drawerContent, $"  ★ Resgatar {dm.Title} (+{dm.RewardCrystalDust} Pó de Estrela)",
                                    new Color(0.36f, 0.22f, 0.58f), () => _ctrl.ClaimDailyMission(tId));
                            }
                        }

                        if (s.DailyMissions.FullCompletionChestClaimed)
                        {
                            AddDrawerLabel("★ Baú Cósmico Diário 5/5 já resgatado hoje! Volte amanhã para renovar.");
                        }
                        else if (s.DailyMissions.IsFullChestReady)
                        {
                            CreateButton(_drawerContent, "★ ABRIR BAÚ CÓSMICO DIÁRIO 5/5 (+150 Pó de Estrela + 500 SOB + Elixir Supremo!)",
                                new Color(0.58f, 0.42f, 0.12f), () => _ctrl.ClaimDailyCompletionChest());
                        }
                        else
                        {
                            AddDrawerLabel($"Baú Cósmico Diário: resgate todas as 5 diárias ({s.DailyMissions.ClaimedCountToday}/{s.DailyMissions.TodayMissions.Count}).");
                        }
                    }
                    break;

                case HudTab.PvPArena:
                    var prof = s.PvPProfile;
                    _drawerTitle.text = $"Modo PvP · {prof.RankTitle} (ELO {prof.EloRating})";
                    AddDrawerLabel($"Jogador: {prof.DisplayName} · V {prof.Wins} / D {prof.Losses} · Sequência: {prof.WinStreak}");

                    CreateButton(_drawerContent,
                        _ctrl.PvPBalancedLevel10 ? "Regras: Nv.10 Balanceado (Clique p/ Livre)" : "Regras: Nível Livre da História (Clique p/ Nv.10)",
                        new Color(0.22f, 0.30f, 0.42f), () => _ctrl.TogglePvPBalancedRules());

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
                        new Color(0.24f, 0.28f, 0.36f), () => _ctrl.OnlineClient.FetchLeaderboard());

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
                        CreateButton(_drawerContent, $"Subir p/ {hLv + 1}º Andar do Hangar ({450 * hLv:N0} SOB + {18 * hLv}M/{8 * hLv}O/{14 * hLv}Min)",
                            new Color(0.46f, 0.24f, 0.56f), () => _ctrl.UpgradeHangarFloor());
                    }

                    // Construção das 3 Naves de Combate
                    foreach (CombatShipRole role in Enum.GetValues(typeof(CombatShipRole)))
                    {
                        var (met, org, min, g, secs, lbl) = HangarFleetManager.GetCombatShipBuildCost(role);
                        CombatShipRole capturedRole = role;
                        CreateButton(_drawerContent, $"Construir {lbl} ({g:N0} SOB + {met}M/{org}O/{min}Min · {secs:0}s)",
                            new Color(0.18f, 0.42f, 0.56f), () => _ctrl.BuildCombatShipInHangar(capturedRole));
                    }

                    if (s.Hangar.ProductionQueue.Count > 0)
                    {
                        AddDrawerLabel("─── Fila de Construção do Hangar ───");
                        foreach (var ord in s.Hangar.ProductionQueue)
                            AddDrawerLabel($"  ⏳ {ord.ShipName}: {ord.RemainingSeconds:0.0}s restantes");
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
                            ship.AssignedToMarshalFleet ? new Color(0.24f, 0.46f, 0.30f) : new Color(0.28f, 0.30f, 0.38f),
                            () => _ctrl.ToggleMarshalShipAssignment(sid));

                        if (ship.UpgradeTier < 3)
                        {
                            var (um, uo, umin, ug) = HangarFleetManager.GetShipUpgradeCost(ship.UpgradeTier);
                            CreateButton(_drawerContent, $"  Upgrade Tier {ship.UpgradeTier + 1} ({ug:N0} SOB + {um}M/{uo}O/{umin}Min)",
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

        private void AddDrawerLabel(string text)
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
            if (text != null && (text.StartsWith("═") || text.StartsWith("─")))
            {
                txt.color = new Color(0.98f, 0.82f, 0.48f);
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
            }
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

        private Button CreateSkillIconButton(Transform parent, string label, string skillIdOrActionKey, Color bgColor, Action onClick)
        {
            return CreateSkillIconButton(parent, label, skillIdOrActionKey, bgColor, onClick, out _);
        }

        private Button CreateSkillIconButton(Transform parent, string label, string skillIdOrActionKey, Color bgColor, Action onClick, out RawImage iconImage, string arcanaFallback = null)
        {
            var go = new GameObject("SkillBtn_" + skillIdOrActionKey, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 42f;
            go.GetComponent<Image>().color = bgColor;

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            // Moldura esquerda com o ícone único 256×256 da habilidade
            var iconFrame = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
            iconFrame.transform.SetParent(go.transform, false);
            var frt = (RectTransform)iconFrame.transform;
            frt.anchorMin = new Vector2(0f, 0.5f);
            frt.anchorMax = new Vector2(0f, 0.5f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.anchoredPosition = new Vector2(5f, 0f);
            frt.sizeDelta = new Vector2(34f, 34f);
            iconFrame.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.15f, 0.92f);

            var iconGo = new GameObject("SkillIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(iconFrame.transform, false);
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(2f, 2f);
            irt.offsetMax = new Vector2(-2f, -2f);
            iconImage = iconGo.GetComponent<RawImage>();
            iconImage.texture = CombatSkillIconResolver.Resolve(skillIdOrActionKey, arcanaFallback);
            iconImage.color = Color.white;

            var txt = CreateText(go.transform, "Label", label, 13, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(44f, 2f), new Vector2(-6f, -2f));
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 10;
            txt.resizeTextMaxSize = 14;
            return btn;
        }

        private void RefreshTacticalSkillSlotsRow(GameSession s)
        {
            if (_combatSkillSlotsRow == null || s == null || s.Combat == null) return;
            var activeUnit = s.Combat.Units.Find(u => u.UnitId == _ctrl.ActiveCombatUnitId && u.IsAlive)
                          ?? s.Combat.Units.Find(u => u.IsPlayerTeam && u.IsAlive);
            if (activeUnit == null) return;

            var usable = new List<SkillDefinition>();
            if (activeUnit.UnlockedSkillIds != null)
            {
                foreach (var sid in activeUnit.UnlockedSkillIds)
                {
                    var sk = JobCatalog.GetSkill(sid);
                    if (sk == null || sk.Kind != SkillKind.Active) continue;
                    bool allowed = sk.Id == "skill_basic_strike" || sk.Id == "skill_revive_spark"
                        || sk.OwnerJob == activeUnit.ActiveJob || sk.OwnerJob == activeUnit.SecondaryJob
                        || (activeUnit.GraduatedSpecialSkillIds != null && activeUnit.GraduatedSpecialSkillIds.Contains(sk.Id));
                    if (allowed && !usable.Exists(x => x.Id == sk.Id))
                        usable.Add(sk);
                }
            }

            // Inclui também skills exclusivas da Classe Arcana / Lendária do personagem
            if (!string.IsNullOrEmpty(activeUnit.ArcanaClassId))
            {
                var arc = AetherChroniclesCatalog.GetClass(activeUnit.ArcanaClassId);
                if (arc != null && arc.ActiveSkills != null)
                {
                    foreach (var ask in arc.ActiveSkills)
                    {
                        var sk = JobCatalog.GetSkill(ask.Id);
                        if (sk != null && !usable.Exists(x => x.Id == sk.Id))
                            usable.Add(sk);
                    }
                }
            }

            if (usable.Count > 8) usable.RemoveRange(8, usable.Count - 8);

            string sig = $"{activeUnit.UnitId}|{_ctrl.CombatActionMode}|{_ctrl.SelectedCombatSkillId}|{activeUnit.CurrentMp}|{usable.Count}";
            if (string.Equals(_lastSkillSlotsSignature, sig, StringComparison.Ordinal))
                return;
            _lastSkillSlotsSignature = sig;

            for (int i = _combatSkillSlotsRow.childCount - 1; i >= 0; i--)
            {
                var child = _combatSkillSlotsRow.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            foreach (var sk in usable)
            {
                string capturedId = sk.Id;
                bool isSel = _ctrl.CombatActionMode == "skill" && string.Equals(_ctrl.SelectedCombatSkillId, capturedId, StringComparison.OrdinalIgnoreCase);
                bool canAfford = activeUnit.CurrentMp >= sk.MpCost && !activeUnit.IsSkillOnCooldown(capturedId);
                Color btnColor = isSel
                    ? new Color(0.64f, 0.42f, 0.12f, 0.98f)
                    : (canAfford ? new Color(0.14f, 0.22f, 0.36f, 0.94f) : new Color(0.16f, 0.14f, 0.18f, 0.78f));

                string label = sk.MpCost > 0 ? $"{sk.Name}\nMP {sk.MpCost}" : sk.Name;
                CreateSkillIconButton(
                    _combatSkillSlotsRow,
                    label,
                    capturedId,
                    btnColor,
                    () => _ctrl.SetCombatActionMode("skill", capturedId),
                    out _,
                    activeUnit.ArcanaClassId);
            }
        }

        private static string BuildArenaPositioningLine(RealTimeTacticalCombatEngine arena, FFXICombatant hero, FFXICombatant target)
        {
            var adv = arena.EvaluateTacticalAdvantage(hero, target);
            float effRange = arena.GetEffectiveAttackRange(hero, target);
            string vertLock = (!hero.IsRangedArchetype && !adv.CanMeleeReachVertically) ? " [BLOQUEIO VERTICAL!]" : "";
            int critPct = (int)Math.Round(adv.EstimatedCritChance * 100f);
            int headPct = (int)Math.Round(adv.EstimatedHeadshotChance * 100f);
            return $"Alt {hero.ElevationY:+0.0;-0.0;0.0}m (Pulo {hero.JumpHeight:0.1}m) vs Alvo {target.ElevationY:+0.0;-0.0;0.0}m · Alc {effRange:0.1}m · [{adv.SummaryTag} · Crit {critPct}% · 🎯 Cabeça {headPct}%]{vertLock}";
        }
    }
}
