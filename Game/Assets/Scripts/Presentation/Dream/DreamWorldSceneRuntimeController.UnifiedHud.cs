using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Fonte de minimapa oficial para o Mundo dos Sonhos (~448×448 m centrados na origem) no mesmo
    /// componente holográfico <see cref="KharDunHudMinimap"/> usado no mundo real (Khar-Dûn e Vael-Mora).
    /// </summary>
    internal sealed class DreamMinimapSceneSource : IKharDunMinimapSource
    {
        private readonly DreamWorldSceneRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;
        private readonly List<Vector3> _echoPositions = new List<Vector3>(8);

        public DreamMinimapSceneSource(DreamWorldSceneRuntimeController ctrl)
        {
            _ctrl = ctrl;
            const int cells = 112;
            const float tileMeters = 4.0f;
            const float origin = -220f;
            _nav = new WalkGridNavGraph(
                cells,
                cells,
                tileMeters,
                0.5f,
                walkable: (gx, gy) =>
                {
                    float wx = origin + (gx + 0.5f) * tileMeters;
                    float wz = origin + ((cells - 1) - gy + 0.5f) * tileMeters;
                    return IsPointOnDreamWalkableGeometry(wx, wz, out _);
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = origin + (gx + 0.5f) * tileMeters;
                    float wz = origin + ((cells - 1) - gy + 0.5f) * tileMeters;
                    IsPointOnDreamWalkableGeometry(wx, wz, out int elev);
                    return elev;
                },
                originX: origin,
                originZ: origin);
        }

        private static bool IsPointOnDreamWalkableGeometry(float wx, float wz, out int elev)
        {
            elev = 0;
            if (InCircle(wx, wz, DreamWorldBuilder.Hearth, 21f)) { elev = 1; return true; }
            if (InCircle(wx, wz, DreamWorldBuilder.Hourglass, 32f)) { elev = 2; return true; }
            if (InCircle(wx, wz, DreamWorldBuilder.Hourglass + new Vector3(-44f, 0f, 18f), 9.5f)) { elev = 3; return true; }
            if (InCircle(wx, wz, DreamWorldBuilder.Hourglass + new Vector3(40f, 0f, 26f), 7.5f)) { elev = 1; return true; }
            if (InCircle(wx, wz, DreamWorldBuilder.Library, 27f)) { elev = 2; return true; }
            if (InCircle(wx, wz, DreamWorldBuilder.Doors, 36f)) { elev = 1; return true; }
            if (InCircle(wx, wz, DreamWorldBuilder.Sea, 34f)) { elev = 0; return true; }
            if (InCircle(wx, wz, DreamWorldBuilder.SkyIsle, 13.5f)) { elev = 3; return true; }
            if (InCircle(wx, wz, DreamWorldBuilder.Cocoon, 24f)) { elev = 3; return true; }

            // Pontes entre as ilhas principais
            if (NearSegment(wx, wz, DreamWorldBuilder.Hearth + new Vector3(0f, 0f, 16f), DreamWorldBuilder.Hourglass + new Vector3(0f, 0f, -26f), 3.6f)) { elev = 1; return true; }
            if (NearSegment(wx, wz, DreamWorldBuilder.Hearth + new Vector3(16f, 0f, 2f), DreamWorldBuilder.Library + new Vector3(-22f, 0f, 0f), 3.6f)) { elev = 1; return true; }
            if (NearSegment(wx, wz, DreamWorldBuilder.Hearth + new Vector3(-16f, 0f, 0f), DreamWorldBuilder.Doors + new Vector3(30f, 0f, 0f), 3.6f)) { elev = 1; return true; }
            if (NearSegment(wx, wz, DreamWorldBuilder.Hearth + new Vector3(0f, 0f, -16f), DreamWorldBuilder.Sea + new Vector3(0f, 0f, 28f), 3.6f)) { elev = 0; return true; }
            if (NearSegment(wx, wz, DreamWorldBuilder.Hourglass + new Vector3(-28f, 0f, 10f), DreamWorldBuilder.Hourglass + new Vector3(-37f, 0f, 16f), 3.2f)) { elev = 2; return true; }
            return false;
        }

        private static bool InCircle(float wx, float wz, Vector3 center, float radius)
        {
            float dx = wx - center.x;
            float dz = wz - center.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        private static bool NearSegment(float wx, float wz, Vector3 a, Vector3 b, float halfWidth)
        {
            float vx = b.x - a.x, vz = b.z - a.z;
            float lenSq = vx * vx + vz * vz;
            if (lenSq < 1e-4f) return false;
            float t = Mathf.Clamp01(((wx - a.x) * vx + (wz - a.z) * vz) / lenSq);
            float px = a.x + vx * t;
            float pz = a.z + vz * t;
            float dx = wx - px, dz = wz - pz;
            return dx * dx + dz * dz <= halfWidth * halfWidth;
        }

        public WalkGridNavGraph Nav => _nav;

        public string ZoneTitle => _ctrl != null ? _ctrl.GetActiveDreamZoneTitle() : "MUNDO DOS SONHOS";

        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.Hero : null;
        public Transform Partner => _ctrl != null ? _ctrl.Partner : null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.Cam != null ? _ctrl.Cam.transform.eulerAngles.y : 0f;

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null || _ctrl == null || _ctrl.World == null) return;

            // 1) Lar do Sonho (ponto central)
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Base,
                WorldX = DreamWorldBuilder.Hearth.x,
                WorldZ = DreamWorldBuilder.Hearth.z,
                Label = LocalizationCatalog.T("LAR", "HEARTH", GameSettingsManager.CurrentLanguage)
            });

            // 2) Ecos de Pesadelo vivos
            _echoPositions.Clear();
            _ctrl.CollectNightmareEchoPositions(_echoPositions);
            for (int i = 0; i < _echoPositions.Count; i++)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Enemy,
                    WorldX = _echoPositions[i].x,
                    WorldZ = _echoPositions[i].z
                });
            }

            // 3) Casulo / objetivos não-baú
            var interactables = _ctrl.World.Interactables;
            for (int i = 0; i < interactables.Count; i++)
            {
                var it = interactables[i];
                if (it == null || it.Consumed || it.T == null || !it.T.gameObject.activeInHierarchy) continue;
                if (it.T.name.StartsWith("DreamChest_", StringComparison.Ordinal)) continue;
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = it.T.position.x,
                    WorldZ = it.T.position.z
                });
            }

            // 4) Portais/teleportes ativos
            var tps = _ctrl.World.Teleporters;
            for (int i = 0; i < tps.Count; i++)
            {
                var tp = tps[i];
                if (tp == null || !tp.Enabled || !tp.gameObject.activeInHierarchy) continue;
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Exit,
                    WorldX = tp.transform.position.x,
                    WorldZ = tp.transform.position.z
                });
            }

            // 5) Até 36 baús fechados mais próximos do herói (evita estourar o pool de 64 marcadores com ~350 baús!)
            Vector3 heroPos = _ctrl.Hero != null ? _ctrl.Hero.position : DreamWorldBuilder.Hearth;
            _nearestChests.Clear();
            for (int i = 0; i < interactables.Count; i++)
            {
                var it = interactables[i];
                if (it == null || it.Consumed || it.T == null || !it.T.gameObject.activeInHierarchy) continue;
                if (!it.T.name.StartsWith("DreamChest_", StringComparison.Ordinal)) continue;
                float dx = it.T.position.x - heroPos.x;
                float dz = it.T.position.z - heroPos.z;
                _nearestChests.Add((dx * dx + dz * dz, it.T.position.x, it.T.position.z));
            }
            _nearestChests.Sort((a, b) => a.distSq.CompareTo(b.distSq));
            int limit = Mathf.Min(36, _nearestChests.Count);
            for (int i = 0; i < limit; i++)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Chest,
                    WorldX = _nearestChests[i].x,
                    WorldZ = _nearestChests[i].z
                });
            }
        }

        private readonly List<(float distSq, float x, float z)> _nearestChests = new List<(float, float, float)>(384);
    }

    public sealed partial class DreamWorldSceneRuntimeController
    {
        private Canvas _dreamUnifiedCanvas;
        private CompactSceneVitalsAndClassBarHud _dreamCompactHud;
        private KharDunHudMinimap _dreamMinimap;
        private DreamMinimapSceneSource _dreamMinimapSource;
        private HudQuestTrackerCard _dreamQuestTracker;
        private HudSideItemsDock _dreamItemsDock;
        private HudPartyFrame _dreamPartyFrame;
        private PartnerAiControlPanel _dreamAiPanel;
        private SaveSlotsModalPanel _dreamSaveSlots;
        private readonly WorldInteractPromptView _dreamWorldPrompt = new WorldInteractPromptView();
        private Func<int, bool> _dreamHotbarCaster;

        private bool _dreamUnifiedHudBuilt;
        private float _dreamPartyHudRefreshTimer;
        private int _dreamLastSyncedSessionHp = -1;
        private int _dreamLastSyncedSessionMaxHp = -1;
        private string _activeDreamRegionTitle = "";
        private DreamInteractable _focusedDreamInteractable;
        private SurrealTeleporter _focusedDreamTeleporter;

        public bool IsDreamMenuOpen { get; private set; }
        public HudQuestTrackerCard QuestTracker => _dreamQuestTracker;

        internal string GetActiveDreamZoneTitle()
        {
            if (!string.IsNullOrWhiteSpace(_activeDreamRegionTitle))
                return _activeDreamRegionTitle.ToUpperInvariant();
            return LocalizationCatalog.T("MUNDO DOS SONHOS", "DREAM WORLD", GameSettingsManager.CurrentLanguage);
        }

        internal void CollectNightmareEchoPositions(List<Vector3> into)
        {
            _nightmare?.CollectAlivePositions(into);
        }

        private string BuildDreamObjectiveSummary()
        {
            return Tier == DreamTier.Pesadelo
                ? LocalizationCatalog.T("Sobreviva ao Pesadelo e encontre baús oníricos antes de acordar.", "Survive the Nightmare and find dream chests before waking.", GameSettingsManager.CurrentLanguage)
                : LocalizationCatalog.T("Explore as ilhas do Mundo dos Sonhos e colete recompensas oníricas.", "Explore the Dream World islands and collect dream rewards.", GameSettingsManager.CurrentLanguage);
        }

        private void EnsureDreamUnifiedHud()
        {
            if (_dreamUnifiedHudBuilt) return;
            _dreamUnifiedHudBuilt = true;

            if (_session == null)
                _session = DreamWorldDirector.Session ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;

            // Sincroniza HP inicial do herói da sessão com o Mundo dos Sonhos
            var heroUnit = (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null;
            if (heroUnit != null && heroUnit.MaxHp > 0)
            {
                if (heroUnit.CurrentHp <= 0) heroUnit.CurrentHp = heroUnit.MaxHp;
                _heroHp = Mathf.Clamp(heroUnit.CurrentHp, 1, heroUnit.MaxHp);
                _dreamLastSyncedSessionHp = heroUnit.CurrentHp;
                _dreamLastSyncedSessionMaxHp = heroUnit.MaxHp;
            }
            if (_partner != null)
            {
                _session.Chapter01Trilogy?.EnsurePartyData();
                _session.EnsureValeriusKorrInPlayerSquad();
            }

            Font font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;

            var cGo = new GameObject("DreamUnifiedHudCanvas");
            cGo.transform.SetParent(transform, false);
            _dreamUnifiedCanvas = cGo.AddComponent<Canvas>();
            _dreamUnifiedCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _dreamUnifiedCanvas.sortingOrder = 100;
            if (cGo.GetComponent<GraphicRaycaster>() == null) cGo.AddComponent<GraphicRaycaster>();
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1) Cartão do Herói (topo-esquerdo) + Barras Líquidas HP/MP/EXP + 8 Skills da Classe + Botão ATALHOS (rodapé)
            _dreamCompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                            ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            _dreamCompactHud.Initialize(cGo.transform, _session, font, showSkillSlots: true);

            // 2) Trilho Direito Oficial: Minimapa Holográfico + Rastreador Cósmico AAA de Missões + Dock Lateral de Poções/Itens + Sangue HP Baixo
            LowHpBloodOverlay.Ensure().BindSession(_session);

            _dreamMinimapSource = new DreamMinimapSceneSource(this);
            _dreamMinimap = KharDunHudMinimap.Build(cGo.transform, font, _dreamMinimapSource);
            _dreamMinimap?.SetTeleportToShipHandler(
                TeleportToMotherShipFromDream,
                canTeleport: () => !_waking && !IsBeamingToMotherShip && _deathT < 0f && !MapTransitionLoadingController.IsAnyTransitioning
                    && _session?.Journey != null && _session.Journey.IsBeamToMotherShipUnlocked);
            _dreamQuestTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                cGo.transform,
                _session,
                font,
                onOpenJournal: () => GameplayUiRuntime.Ensure(gameObject, _session)?.ToggleJournal(_session, BuildDreamObjectiveSummary()),
                onClaimFeedback: msg => _hud?.Toast(msg, 3f),
                sceneObjectiveFallbackProvider: BuildDreamObjectiveSummary);
            _dreamItemsDock = HudSideItemsDock.Build(cGo.transform, font, _session, BuildDreamShortcutHost, msg => _hud?.Toast(msg, 3f));

            // 3) Prompt [F] flutuante oficial no mundo 3D (idêntico a Khar-Dûn e Vael-Mora)
            _dreamWorldPrompt.Ensure(cGo.transform, font, TryTriggerFocusedDreamInteractable);

            // 4) Barra da Party (Valerius Korr abaixo do cartão do herói) + Painel IA dos Parceiros ([Y])
            if (_dreamPartyFrame == null)
            {
                _dreamPartyFrame = HudPartyFrame.Build(cGo.transform);
                _dreamPartyFrame.Clicked += ToggleDreamPartnerAiPanel;
            }
            if (_dreamAiPanel == null)
            {
                _dreamAiPanel = gameObject.GetComponent<PartnerAiControlPanel>() ?? gameObject.AddComponent<PartnerAiControlPanel>();
                _dreamAiPanel.Build(transform);
                _dreamAiPanel.SettingsChanged += _ => RefreshDreamPartyHud(force: true);
            }
            RefreshDreamPartyHud(force: true);

            // 5) Modais completos do jogo ([I], [C], [E], [K], [B], [J], [M], [N], [Y], [F5], [ESC])
            if (_dreamSaveSlots == null)
                _dreamSaveSlots = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            GameplayUiRuntime.Ensure(gameObject, _session);
            var menu = cGo.GetComponentInChildren<HudShortcutsMenu>(true) ?? FindFirstObjectByType<HudShortcutsMenu>();
            menu?.SetHostFactory(BuildDreamShortcutHost);

            // 6) Registro da Hotbar 1-8 (cliques e teclas 1..8)
            _dreamHotbarCaster ??= TryCastDreamSkillSlot;
            SkillHotbarInput.Register(_dreamHotbarCaster);

            // 7) Rádio Cósmica visível no padrão do mundo real
            if (Application.isPlaying)
            {
                var bgm = PlanetDiscover.Presentation.Audio.GameAudioManager.EnsureGlobal();
                PlanetDiscover.Presentation.Audio.GameAudioManager.EnsureAudioListener(_cam);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    bgm.PlayBgm(PlanetDiscover.Presentation.Audio.GameBgmTrack.DreamWorld, immediate: false);
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }
            }

            // 8) Harmoniza o DreamHud (Console do Sono + Acordar no topo-centro, sem sobrepor Cartão/Minimapa/Barra)
            if (_hud != null)
            {
                _hud.EnableUnifiedHudMode();
                _hud.SuppressLegacyPrompt = true;
            }
        }

        private void UnregisterDreamHotbarCaster()
        {
            if (_dreamHotbarCaster != null)
                SkillHotbarInput.Unregister(_dreamHotbarCaster);
        }

        private GameplayShortcutHost BuildDreamShortcutHost()
        {
            var ui = GameplayUiRuntime.Ensure(gameObject, _session);
            string objective = BuildDreamObjectiveSummary();

            var host = ui.BuildHost(
                _session,
                objective,
                toggleMap: () => _dreamMinimap?.ToggleExpanded(),
                quickSave: () =>
                {
                    if (_session == null) return;
                    if (_dreamSaveSlots == null) _dreamSaveSlots = gameObject.AddComponent<SaveSlotsModalPanel>();
                    _dreamSaveSlots.Open(_session, LocalizationCatalog.T("Mundo dos Sonhos · Save", "Dream World · Save", GameSettingsManager.CurrentLanguage));
                },
                cycleMinimap: () => _dreamMinimap?.CycleMode(),
                tryCloseLegacy: () =>
                {
                    if (_dreamMinimap != null && _dreamMinimap.CloseExpandedIfOpen())
                        return true;
                    if (_dreamAiPanel != null && _dreamAiPanel.IsOpen)
                    {
                        _dreamAiPanel.Close();
                        return true;
                    }
                    if (_dreamSaveSlots != null && _dreamSaveSlots.IsVisibleOrClosing)
                    {
                        _dreamSaveSlots.Close();
                        return true;
                    }
                    return false;
                });
            host.TogglePartyAi = ToggleDreamPartnerAiPanel;
            return host;
        }

        public void ToggleDreamPartnerAiPanel()
        {
            if (_dreamAiPanel == null) return;
            if (_dreamAiPanel.IsOpen)
            {
                _dreamAiPanel.Close();
                return;
            }
            var settings = _session?.Chapter01Trilogy?.PartnerAi ?? new PartnerAiSettings();
            var members = BuildDreamPartyMemberViews(includeLeader: true);
            if (members.Count <= 1)
            {
                _hud?.Toast(LocalizationCatalog.T("Nenhum parceiro no grupo.", "No partner in the party.", GameSettingsManager.CurrentLanguage), 2f);
                return;
            }
            GetComponent<GameplayUiRuntime>()?.CloseAllExclusivePanels();
            _dreamAiPanel.Open(settings, members);
        }

        private List<PartyMemberView> BuildDreamPartyMemberViews(bool includeLeader)
        {
            var list = new List<PartyMemberView>(4);
            var squad = _session?.PlayerSquad;
            if (squad == null || squad.Count == 0) return list;

            bool female = _session?.Journey != null && _session.Journey.HeroIsFemale;
            string heroPortraitId = _session != null
                ? _session.HeroPortraitId
                : CharacterPortraitCatalog.SanitizePortraitId(null, female);
            string heroName = !string.IsNullOrWhiteSpace(_session?.Journey?.HeroName)
                ? _session.Journey.HeroName.Trim()
                : (!string.IsNullOrWhiteSpace(squad[0].Name) ? squad[0].Name.Trim() : LocalizationCatalog.T("Portador", "Bearer", GameSettingsManager.CurrentLanguage));

            int start = includeLeader ? 0 : 1;
            for (int i = start; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u == null) continue;
                bool isLeader = i == 0;
                bool isProtag = PartyLeaderSwitchRules.IsProtagonistUnit(u);
                string portraitKey = PlanetDiscover.Presentation.UI.PartyPortraitResolver.ResolveKey(u, heroPortraitId, female, _session?.Avatar, i);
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
                    Hunger01 = isLeader ? u.Hunger01 : 1f,
                    Thirst01 = isLeader ? u.Thirst01 : 1f,
                    HasSurvivalData = isLeader,
                    DiedFromSurvival = isLeader && u.DiedFromStarvationOrDehydration,
                    Level = u != null ? u.Level : 0,
                    Buffs = PlanetDiscover.Presentation.Party.HudPartyFrame.CollectBuffs(u)
                });
            }
            return list;
        }

        private void RefreshDreamPartyHud(bool force = false)
        {
            if (_dreamPartyFrame == null) return;
            if (!force)
            {
                _dreamPartyHudRefreshTimer -= Time.unscaledDeltaTime;
                if (_dreamPartyHudRefreshTimer > 0f) return;
            }
            _dreamPartyHudRefreshTimer = 0.14f;

            var settings = _session?.Chapter01Trilogy?.PartnerAi ?? new PartnerAiSettings();
            var companions = BuildDreamPartyMemberViews(includeLeader: false);
            bool show = _partner != null && companions.Count > 0 && !_waking && !IsBeamingToMotherShip;
            _dreamPartyFrame.SetVisible(show);
            if (show)
                _dreamPartyFrame.Refresh(companions, settings.Mode);

            if (_dreamAiPanel != null && _dreamAiPanel.IsOpen)
                _dreamAiPanel.RefreshMembers(BuildDreamPartyMemberViews(includeLeader: true));
        }

        private void PollDreamUnifiedShortcutsAndMenuGate()
        {
            if (!_dreamUnifiedHudBuilt) return;

            DesktopInputRouter.PollActiveDeviceAndRumble();

            bool blockedByNarrative = _waking || IsBeamingToMotherShip || _deathT >= 0f || MapTransitionLoadingController.IsAnyTransitioning;
            if (!blockedByNarrative && !PartyUiInputGate.IsBlocking)
            {
                GameplayShortcutRouter.Poll(BuildDreamShortcutHost());
            }

            var ui = GetComponent<GameplayUiRuntime>();
            bool gameplayMenu = ui != null && ui.IsGameplayMenuOpen();
            bool settingsOpen = ui != null && ui.IsSettingsOpen();
            bool saveOpen = _dreamSaveSlots != null && _dreamSaveSlots.IsVisibleOrClosing;
            bool aiPanelOpen = _dreamAiPanel != null && _dreamAiPanel.IsOpen;
            bool shortcutsOpen = HudShortcutsMenu.IsAnyBlockingInput;

            UIInputBlocker.SetSoftMenuOpen("DreamWorld_GameplayMenu", gameplayMenu || shortcutsOpen || aiPanelOpen);
            UIInputBlocker.SetModalOpen("DreamWorld_HardModal", settingsOpen || saveOpen);

            IsDreamMenuOpen = gameplayMenu || settingsOpen || saveOpen || aiPanelOpen || shortcutsOpen || MapTransitionLoadingController.IsAnyTransitioning;

            if (!IsDreamMenuOpen && !blockedByNarrative && !UIInputBlocker.AreGameplayKeysBlocked)
            {
                int slot = SkillHotbarInput.TryReadPressedSlot();
                if (slot >= 0)
                    TryCastDreamSkillSlot(slot);

                if (GameInputBindings.WasPressed(GameInputAction.Potion))
                    TryUseDreamSessionPotion();
            }
        }

        private void TickDreamUnifiedHud(float dt)
        {
            if (!_dreamUnifiedHudBuilt) return;

            var hero = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null;
            if (hero != null && hero.MaxHp > 0)
            {
                if (_deathT < 0f)
                {
                    // Regen passiva de MP: líder + companheiros ativos; pausa em menus/transição.
                    bool mpPaused = IsDreamMenuOpen || UIInputBlocker.AreGameplayKeysBlocked;
                    var mpSquad = _session.PlayerSquad;
                    for (int mi = 0; mi < mpSquad.Count; mi++)
                    {
                        if (mpSquad[mi] == null) continue;
                        mpSquad[mi].TickGlobalCooldown(dt);
                        mpSquad[mi].TickPassiveManaRegen(mpPaused ? 0f : dt);
                    }
                    PotionBuffSystem.TickPotionBuffs(_session.PlayerSquad, dt);
                }
                if (hero.SkillCooldowns != null)
                {
                    for (int i = hero.SkillCooldowns.Count - 1; i >= 0; i--)
                    {
                        var cd = hero.SkillCooldowns[i];
                        if (cd == null) { hero.SkillCooldowns.RemoveAt(i); continue; }
                        cd.RemainingSeconds = Mathf.Max(0f, cd.RemainingSeconds - dt);
                        if (cd.RemainingSeconds <= 0.001f) hero.SkillCooldowns.RemoveAt(i);
                    }
                }

                if (_dreamLastSyncedSessionMaxHp > 0 && hero.MaxHp != _dreamLastSyncedSessionMaxHp)
                {
                    if (hero.CurrentHp >= hero.MaxHp)
                        _heroHp = hero.MaxHp;
                    else
                        _heroHp = Mathf.Clamp(_heroHp * ((float)hero.MaxHp / _dreamLastSyncedSessionMaxHp), 1f, hero.MaxHp);
                    _dreamLastSyncedSessionMaxHp = hero.MaxHp;
                    _dreamLastSyncedSessionHp = Mathf.RoundToInt(_heroHp);
                }

                if (_dreamLastSyncedSessionHp >= 0 && hero.CurrentHp != _dreamLastSyncedSessionHp)
                {
                    int extDelta = hero.CurrentHp - _dreamLastSyncedSessionHp;
                    if (extDelta > 0 && _hero != null)
                        FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 1.4f, extDelta, DamagePopupKind.Heal);
                    _heroHp = Mathf.Clamp(hero.CurrentHp, 0f, hero.MaxHp);
                }

                int syncedHp = Mathf.Clamp(Mathf.RoundToInt(_heroHp), 0, hero.MaxHp);
                if (hero.CurrentHp != syncedHp)
                    hero.CurrentHp = syncedHp;

                _dreamLastSyncedSessionHp = hero.CurrentHp;
                _dreamLastSyncedSessionMaxHp = hero.MaxHp;

                if (_hero != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_hero.gameObject, hero, _session?.Avatar);
            }

            RefreshDreamPartyHud();
        }

        private bool TryCastDreamSkillSlot(int slotIndex)
        {
            if (!Ready || _waking || IsBeamingToMotherShip || _deathT >= 0f || _hero == null) return false;
            if (IsDreamMenuOpen || UIInputBlocker.AreGameplayKeysBlocked) return false;

            var hero = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null;
            if (hero == null) return false;

            var slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(hero, null, null, null);
            if (slots == null || slotIndex < 0 || slotIndex >= slots.Count) return false;
            var slot = slots[slotIndex];
            if (slot == null || !slot.HasSkill) return false;

            if (hero.GetEffectiveSkillCooldown(slot.SkillId) > 0.05f) return false;
            if (hero.CurrentMp < slot.MpCost)
            {
                _hud?.Toast(LocalizationCatalog.T("MP insuficiente.", "Not enough MP.", GameSettingsManager.CurrentLanguage), 1.5f);
                return false;
            }

            hero.CurrentMp = Mathf.Max(0, hero.CurrentMp - slot.MpCost);
            float cd = slot.CooldownTotalSeconds > 0f ? slot.CooldownTotalSeconds : 2.0f;
            hero.SetSkillCooldown(slot.SkillId, cd);
            hero.TriggerGlobalCooldown();

            Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
            Transform nearestEcho = _nightmare != null ? _nightmare.FindNearestAliveEcho(heroFeet, 18.0f) : null;
            if (nearestEcho != null)
            {
                Vector3 toEcho = nearestEcho.position - heroFeet;
                toEcho.y = 0f;
                if (toEcho.sqrMagnitude > 0.001f)
                    _hero.rotation = Quaternion.LookRotation(toEcho.normalized, Vector3.up);
            }

            Vector3 targetPos = nearestEcho != null ? nearestEcho.position : (_hero.position + _hero.forward * 3.2f);
            _heroAnim?.PlaySkillChoreography(slot.SkillId, targetPos, 0.72f);
            AetherMagicArtEffect3DController.PlaySkillEffect(slot.SkillId, _hero.position + Vector3.up * 1.0f, targetPos + Vector3.up * 0.8f, this);

            if (_nightmare != null)
            {
                float dmg = Mathf.Max(DreamNightmare.HeroAttackDamage * 1.35f, hero.EffectiveAtk * 0.85f);
                float strikeRange = nearestEcho != null ? Mathf.Max(5.8f, Vector3.Distance(heroFeet, nearestEcho.position) + 1.0f) : 5.8f;
                int hits = _nightmare.ApplySkillStrike(heroFeet, _hero.forward, Mathf.Min(18.5f, strikeRange), dmg, 135f);
                if (hits > 0)
                {
                    PlanetDiscover.Core.World.RelativeArc? echoArc = nearestEcho != null
                        ? PlanetDiscover.Core.Combat.TacticalTerrainRules.ComputeArc(heroFeet.x, heroFeet.z, nearestEcho.position.x, nearestEcho.position.z, nearestEcho.eulerAngles.y)
                        : (PlanetDiscover.Core.World.RelativeArc?)null;
                    FloatingDamageNumberSystem.Spawn(targetPos + Vector3.up * 1.3f, Mathf.RoundToInt(dmg), DamagePopupKind.Cosmic, attackArc: echoArc);
                }
            }
            return true;
        }

        private bool TryUseDreamSessionPotion()
        {
            if (HudConsumableQuickBar.DidConsumeInputThisFrame)
                return true;
            if (_dreamItemsDock != null && _dreamItemsDock.TryUse(0))
                return true;

            var hero = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null;
            if (_session != null && hero != null)
            {
                bool ok = ConsumableAndFoodRules.UseMedicalItem("pot_heal", hero, _session.MedicalBackpack, _session.Inventory, false, out string msg)
                    || ConsumableAndFoodRules.UseMedicalItem("pot_heal_t2", hero, _session.MedicalBackpack, _session.Inventory, false, out msg);
                if (ok)
                {
                    HudConsumableQuickBar.MarkInputConsumedThisFrame();
                    _heroHp = Mathf.Clamp(hero.CurrentHp, 0f, hero.MaxHp);
                    _dreamLastSyncedSessionHp = hero.CurrentHp;
                    _hud?.Toast(!string.IsNullOrEmpty(msg) ? msg : LocalizationCatalog.T("Poção usada!", "Potion used!", GameSettingsManager.CurrentLanguage), 1.8f);
                    return true;
                }
            }
            return false;
        }

        private void UpdateDreamWorldPrompt(float dt)
        {
            if (!_dreamUnifiedHudBuilt) return;
            bool show = !IsDreamMenuOpen && !_waking && !IsBeamingToMotherShip && _talkT < 0f && (_focusedDreamTeleporter != null || _focusedDreamInteractable != null);
            string text = null;
            Vector3 worldPos = Vector3.zero;
            if (show)
            {
                if (_focusedDreamTeleporter != null)
                {
                    text = "[F] " + (_pt ? _focusedDreamTeleporter.PromptPt : _focusedDreamTeleporter.PromptEn);
                    worldPos = _focusedDreamTeleporter.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset;
                }
                else if (_focusedDreamInteractable != null && _focusedDreamInteractable.T != null)
                {
                    text = "[F] " + (_pt ? _focusedDreamInteractable.PromptPt : _focusedDreamInteractable.PromptEn);
                    worldPos = _focusedDreamInteractable.T.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset;
                }
            }
            _dreamWorldPrompt.Tick(_cam != null ? _cam : Camera.main, worldPos, text, show && !string.IsNullOrEmpty(text), dt);
        }

        private void TryTriggerFocusedDreamInteractable()
        {
            if (IsDreamMenuOpen || _waking || IsBeamingToMotherShip || _talkT >= 0f) return;
            if (_focusedDreamTeleporter != null)
            {
                var lines = DreamLines.VaseLines;
                _hud?.ShowLine(L(lines[UnityEngine.Random.Range(0, lines.Length)]), DreamWorldRules.VaseLineSeconds + 0.2f);
                _talkT = 0f;
                _talkingTp = _focusedDreamTeleporter;
            }
            else if (_focusedDreamInteractable != null)
            {
                UseInteractable(_focusedDreamInteractable);
            }
        }

        private void PushDreamChestToLootFeed(DreamChestReward rw)
        {
            if (!_dreamUnifiedHudBuilt) return;
            List<RolledDropResult> drops = null;
            if (!string.IsNullOrEmpty(rw.ItemId) && rw.ItemCount > 0)
            {
                drops = new List<RolledDropResult>(1)
                {
                    new RolledDropResult { ItemId = rw.ItemId, Quantity = rw.ItemCount, RarityTier = EquipmentRarityTier.Rare }
                };
            }
            LootFeedOverlay.PresentKill(drops, xp: 0, gold: rw.Gold, crystalDust: rw.CrystalDust);
        }

        public void TeleportToMotherShipFromDream()
        {
            if (_waking) return;
            _waking = true;
            LockExitForBeamToMotherShip();
            Time.timeScale = 1f;
            ClearDreamInputGates();
            _nightmare?.Clear();
            DreamWorldState.End();
            DreamWorldState.ClearTicket();
            KharDunSceneRuntimeController.PendingDreamReturn = default;
            if (_session == null) _session = DreamWorldDirector.Session ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            _session.ConsumePendingRestoreExactSavedPose();
            _session.EnterMotherShipDeck(PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit);
            _session.CurrentSaveLocationLabel = "Nave-Mãe — Deck 1 (Ponte de Comando)";
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _hud?.Toast(LocalizationCatalog.T("Teletransportando para a Nave-Mãe...", "Beaming up to the Mothership...", GameSettingsManager.CurrentLanguage), 2.8f);
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("Scene_MotherShip_Base"))
            {
                if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Scene_MotherShip_Base");
            }
        }

        private void ClearDreamInputGates()
        {
            UnregisterDreamHotbarCaster();
            UIInputBlocker.SetSoftMenuOpen("DreamWorld_GameplayMenu", false);
            UIInputBlocker.SetModalOpen("DreamWorld_HardModal", false);
            PartyUiInputGate.Set("ai-panel", false);
        }
    }
}
