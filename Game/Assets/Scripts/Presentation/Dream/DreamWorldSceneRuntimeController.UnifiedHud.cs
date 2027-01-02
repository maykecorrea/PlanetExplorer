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
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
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
        public WalkGridNavGraph Nav => _dreamMinimapSource?.Nav;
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

        private sealed class DreamSpecterPoisonDot
        {
            public Transform EchoTransform;
            public PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor Jackpot;
            public float RemainingSeconds;
            public float TickTimer;
            public int TickDamage;
        }

        private VoidSpecterSummonDirector _dreamSpecterDirector;
        private VoidSpecterHostAdapter _dreamSpecterAdapter;
        private readonly List<(Transform Transform, Vector3 Position)> _dreamSpecterEchoPosScratch = new List<(Transform Transform, Vector3 Position)>(8);
        private readonly Dictionary<Transform, int> _dreamSpecterIdByTransform = new Dictionary<Transform, int>(16);
        private readonly Dictionary<int, Transform> _dreamSpecterTransformById = new Dictionary<int, Transform>(16);
        private readonly HashSet<Transform> _dreamSpecterCollectedEchoes = new HashSet<Transform>();
        private readonly List<DreamSpecterPoisonDot> _dreamSpecterPoisonDots = new List<DreamSpecterPoisonDot>(8);
        private PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor _dreamJackpotProxyTarget;
        private int _dreamNextSpecterTargetId = 1;
        private const int DreamJackpotProxyId = -9001;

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

        private sealed class DreamMapWalkTargetAdapter : IKharDunMapWalkTargetSource
        {
            private readonly DreamWorldSceneRuntimeController _ctrl;

            public DreamMapWalkTargetAdapter(DreamWorldSceneRuntimeController ctrl)
            {
                _ctrl = ctrl;
            }

            public bool TryNavigateToWorldPoint(float worldX, float worldZ)
            {
                return _ctrl != null && _ctrl.TryNavigateToWorldPoint(worldX, worldZ);
            }

            public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
            {
                if (_ctrl != null)
                    return _ctrl.TryGetActiveWalkDestination(out worldX, out worldZ);
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
        }

        /// <summary>
        /// Navega o heroi via A* (_nav.FindPathWorld) ate um ponto clicado no mapa [M].
        /// Nao rejeita quando MenuOpenState.BigMapOpen estiver ativo (o minimapa chama antes de fechar [M]).
        /// </summary>
        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            if (!Ready || _waking || IsBeamingToMotherShip || _deathT >= 0f || _hero == null || _heroHp <= 0f)
                return false;
            if (_talkT >= 0f || _pendingTeleport != null || _pendingFallSafePos.HasValue)
                return false;

            var ui = GetComponent<GameplayUiRuntime>();
            if (ui != null && (ui.IsGameplayMenuOpen() || ui.IsSettingsOpen()))
                return false;
            if ((_dreamSaveSlots != null && _dreamSaveSlots.IsVisibleOrClosing)
                || (_dreamAiPanel != null && _dreamAiPanel.IsOpen)
                || HudShortcutsMenu.IsAnyBlockingInput
                || MapTransitionLoadingController.IsAnyTransitioning)
                return false;

            var nav = Nav;
            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav, worldX, worldZ, MapDoubleClickWalkRules.DefaultSnapRadiusCells, out float rx, out float rz))
                return false;

            Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
            _mapWalkPath.Clear();
            bool found = nav.FindPathWorld(
                heroFeet.x, heroFeet.z, rx, rz, _mapWalkPath, MapDoubleClickWalkRules.DefaultSnapRadiusCells);
            if (!found || _mapWalkPath.Count == 0)
            {
                _mapWalkPath.Clear();
                _mapWalkPath.Add(new NavPoint(rx, heroFeet.y, rz, 0, 0));
            }
            else
            {
                int last = _mapWalkPath.Count - 1;
                NavPoint tail = _mapWalkPath[last];
                tail.X = rx;
                tail.Z = rz;
                _mapWalkPath[last] = tail;
            }

            _mapWalkIndex = 0;
            const float waypointAdvanceMeters = 0.85f;
            while (_mapWalkIndex < _mapWalkPath.Count - 1
                   && MapDoubleClickWalkRules.HasArrivedXZ(
                       heroFeet.x, heroFeet.z,
                       _mapWalkPath[_mapWalkIndex].X, _mapWalkPath[_mapWalkIndex].Z,
                       waypointAdvanceMeters))
            {
                _mapWalkIndex++;
            }

            _mapWalkDestX = rx;
            _mapWalkDestZ = rz;
            _hasMapWalkTarget = true;
            _mapWalkStuckTimer = 0f;
            _mapWalkLastX = heroFeet.x;
            _mapWalkLastZ = heroFeet.z;
            _mapWalkProgressInitialized = true;

            _dreamAutoHuntChain = false;
            _dreamTargetEcho = null;
            _dreamTargetJackpot = null;
            _dreamExplicitClickedEcho = false;
            ResetDreamStuckTracker();
            return true;
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (!_hasMapWalkTarget || _waking || IsBeamingToMotherShip || _deathT >= 0f || _hero == null || _heroHp <= 0f)
            {
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
            worldX = _mapWalkDestX;
            worldZ = _mapWalkDestZ;
            return true;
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
            _dreamMinimap?.SetMapWalkTargetSource(new DreamMapWalkTargetAdapter(this));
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

            // 5) Modais completos do jogo ([I], [C], [E], [K], [J], [M], [N], [Y], [F5], [ESC])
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
                bool mpPaused = IsDreamMenuOpen || UIInputBlocker.AreGameplayKeysBlocked;
                if (_deathT < 0f)
                {
                    // Regen passiva de MP: líder + companheiros ativos; pausa em menus/transição.
                    var mpSquad = _session.PlayerSquad;
                    for (int mi = 0; mi < mpSquad.Count; mi++)
                    {
                        if (mpSquad[mi] == null) continue;
                        mpSquad[mi].TickGlobalCooldown(mpPaused ? 0f : dt);
                        mpSquad[mi].TickPassiveManaRegen(mpPaused ? 0f : dt);
                    }
                    PotionBuffSystem.TickPotionBuffs(_session.PlayerSquad, mpPaused ? 0f : dt);
                }
                if (!mpPaused && hero.SkillCooldowns != null)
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

            if (_deathT >= 0f || _waking || IsBeamingToMotherShip)
            {
                ClearDreamVoidSpecters();
            }
            else if (_dreamSpecterDirector != null)
            {
                if (!IsDreamMenuOpen && !UIInputBlocker.AreGameplayKeysBlocked)
                    TickDreamSpecterPoisonDots(dt);
                _dreamSpecterDirector.Tick(dt, GetOrCreateDreamSpecterAdapter());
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

            if (hero.IsOnGlobalCooldown) return false;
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
            if (nearestEcho != null && !slot.IsHeal && !slot.IsSelfOrPartyBuff)
            {
                Vector3 toEcho = nearestEcho.position - heroFeet;
                toEcho.y = 0f;
                if (toEcho.sqrMagnitude > 0.001f)
                    _hero.rotation = Quaternion.LookRotation(toEcho.normalized, Vector3.up);
            }

            if (VoidSpecterSummonRules.IsVoidSpecterSkill(slot.SkillId))
            {
                Vector3 heroFwd = _hero.forward;
                heroFwd.y = 0f;
                if (heroFwd.sqrMagnitude < 0.001f) heroFwd = Vector3.forward;
                heroFwd.Normalize();

                Vector3 spawnPos = heroFeet + heroFwd * 1.85f;
                spawnPos = CombatLineOfSightAndDetour.ClampPointBeforeWall(heroFeet, spawnPos, _hero);
                if (!SampleWalkableFloor(spawnPos + Vector3.up * 2.5f, out float spawnGroundY, 10f))
                {
                    spawnPos = heroFeet + heroFwd * 0.9f;
                    spawnGroundY = SampleDreamSpecterGroundY(spawnPos);
                }
                spawnPos.y = spawnGroundY;

                _heroAnim?.PlaySkillChoreography(slot.SkillId, spawnPos, 0.72f);

                bool isAscended = hero.IsSkillTranscended(slot.SkillId);
                float duration = VoidSpecterSummonRules.ResolveDurationForUnit(hero, slot.SkillId);
                float effPower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(hero, slot.PowerMultiplier, slot.SkillId);

                _dreamSpecterDirector = VoidSpecterSummonDirector.EnsureForScene(gameObject.scene);
                _dreamSpecterDirector.SpawnSpecter(
                    spawnPos,
                    duration,
                    effPower,
                    isAscended,
                    GetOrCreateDreamSpecterAdapter(),
                    triggerPortalChoreography: true,
                    playSpawnSfx: false);

                SfxEventRouter.TryPlayBestRef(SfxSkillResolver.SummonSpawnRefs(slot.SkillId), heroFeet);
                string ptToast = $"Espectro do Vazio invocado por {duration:0}s!";
                string enToast = $"Void Specter summoned for {duration:0}s!";
                _hud?.Toast(LocalizationCatalog.T(ptToast, enToast, GameSettingsManager.CurrentLanguage), 2.2f);
                return true;
            }

            if (slot.IsHeal || slot.IsSelfOrPartyBuff)
            {
                float mult = Mathf.Max(0.25f, slot.PowerMultiplier > 0f ? slot.PowerMultiplier : 1.0f);
                _heroAnim?.PlaySkillChoreography(slot.SkillId, _hero.position + _hero.forward * 1.2f, 0.72f);
                AetherMagicArtEffect3DController.PlaySkillEffect(slot.SkillId, _hero.position + Vector3.up * 1.0f, _hero.position + Vector3.up * 1.0f, this);

                if (slot.IsHeal)
                {
                    int healAmt = Mathf.Max(15, Mathf.RoundToInt((hero.EffectiveMag * 1.4f + 15f) * mult));
                    _heroHp = Mathf.Clamp(_heroHp + healAmt, 0f, hero.MaxHp);
                    hero.CurrentHp = Mathf.Clamp(Mathf.RoundToInt(_heroHp), 0, hero.MaxHp);
                    _dreamLastSyncedSessionHp = hero.CurrentHp;
                    FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 1.45f, healAmt, DamagePopupKind.Heal);
                }

                if (slot.IsSelfOrPartyBuff && hero.ActivePotionBuffs != null)
                {
                    string buffId = "dream_skill_buff_" + slot.SkillId;
                    ActivePotionBuff buff = null;
                    for (int bi = 0; bi < hero.ActivePotionBuffs.Count; bi++)
                    {
                        var b = hero.ActivePotionBuffs[bi];
                        if (b != null && string.Equals(b.PotionId, buffId, StringComparison.OrdinalIgnoreCase))
                        {
                            buff = b;
                            break;
                        }
                    }
                    if (buff == null)
                    {
                        buff = new ActivePotionBuff
                        {
                            PotionId = buffId,
                            Name = !string.IsNullOrWhiteSpace(slot.DisplayName) ? slot.DisplayName : slot.ShortLabel,
                            Category = PotionBuffCategory.CosmicElixir,
                            Tier = 1
                        };
                        hero.ActivePotionBuffs.Add(buff);
                    }
                    buff.TotalSeconds = 12f;
                    buff.RemainingSeconds = 12f;
                    buff.BonusAtkPercent = 0.15f;
                    buff.BonusMagPercent = 0.15f;
                    buff.DamageReductionPct = 0.15f;

                    string buffLabel = LocalizationCatalog.T("FORTALECIDO", "BUFFED", GameSettingsManager.CurrentLanguage);
                    FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 1.9f, 0, DamagePopupKind.Status, false, false, buffLabel);
                    _hud?.Toast(
                        !string.IsNullOrWhiteSpace(slot.DisplayName)
                            ? LocalizationCatalog.T($"{slot.DisplayName} ativo (12s)!", $"{slot.DisplayName} active (12s)!", GameSettingsManager.CurrentLanguage)
                            : LocalizationCatalog.T("Bônus ativo (12s)!", "Buff active (12s)!", GameSettingsManager.CurrentLanguage),
                        1.8f);
                }
                return true;
            }

            Vector3 targetPos = nearestEcho != null ? nearestEcho.position : (_hero.position + _hero.forward * 3.2f);
            _heroAnim?.PlaySkillChoreography(slot.SkillId, targetPos, 0.72f);
            AetherMagicArtEffect3DController.PlaySkillEffect(slot.SkillId, _hero.position + Vector3.up * 1.0f, targetPos + Vector3.up * 0.8f, this);

            if (_nightmare != null)
            {
                float powerMult = Mathf.Max(0.25f, slot.PowerMultiplier > 0f ? slot.PowerMultiplier : 1.0f);
                bool isMagical = slot.DamageType == SkillDamageType.Magical
                    || (slot.DamageType == SkillDamageType.Mixed && hero.EffectiveMag >= hero.EffectiveAtk);
                float offensiveStat = slot.DamageType == SkillDamageType.Mixed
                    ? Mathf.Max(hero.EffectiveAtk, hero.EffectiveMag) * 0.95f
                    : (isMagical ? hero.EffectiveMag * 1.05f : hero.EffectiveAtk * 0.85f);
                float dmg = Mathf.Max(DreamNightmare.HeroAttackDamage * 1.1f, offensiveStat) * powerMult;
                float strikeRange = nearestEcho != null ? Mathf.Max(5.8f, Vector3.Distance(heroFeet, nearestEcho.position) + 1.0f) : 5.8f;
                int hits = _nightmare.ApplySkillStrike(heroFeet, _hero.forward, Mathf.Min(18.5f, strikeRange), dmg, 135f);
                if (hits > 0)
                {
                    PlanetDiscover.Core.World.RelativeArc? echoArc = nearestEcho != null
                        ? PlanetDiscover.Core.Combat.TacticalTerrainRules.ComputeArc(heroFeet.x, heroFeet.z, nearestEcho.position.x, nearestEcho.position.z, nearestEcho.eulerAngles.y)
                        : (PlanetDiscover.Core.World.RelativeArc?)null;
                    DamagePopupKind popupKind = FloatingDamageNumberSystem.ResolveKindFromHit(slot.SkillId, slot.Element, isMagical);
                    FloatingDamageNumberSystem.Spawn(targetPos + Vector3.up * 1.3f, Mathf.RoundToInt(dmg), popupKind, attackArc: echoArc);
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
            ClearMapWalkTarget();
            ClearDreamVoidSpecters();
            UnregisterDreamHotbarCaster();
            UIInputBlocker.SetSoftMenuOpen("DreamWorld_GameplayMenu", false);
            UIInputBlocker.SetModalOpen("DreamWorld_HardModal", false);
            PartyUiInputGate.Set("ai-panel", false);
        }

        private void ClearDreamVoidSpecters()
        {
            if (_dreamSpecterDirector != null)
                _dreamSpecterDirector.ClearAll(false);
            _dreamSpecterPoisonDots.Clear();
            _dreamSpecterIdByTransform.Clear();
            _dreamSpecterTransformById.Clear();
            _dreamSpecterCollectedEchoes.Clear();
            _dreamJackpotProxyTarget = null;
        }

        private float SampleDreamSpecterGroundY(Vector3 pos)
        {
            float fallback = _hero != null ? (_hero.position.y - _heroFoot) : pos.y;
            if (SampleWalkableFloor(pos + Vector3.up * 2.5f, out float walkableY, 12f))
                return walkableY;
            float? g = SampleGround(pos + Vector3.up * 2.5f, 14f);
            return g.HasValue ? g.Value : fallback;
        }

        private VoidSpecterHostAdapter GetOrCreateDreamSpecterAdapter()
        {
            if (_dreamSpecterAdapter != null)
                return _dreamSpecterAdapter;

            _dreamSpecterAdapter = new VoidSpecterHostAdapter
            {
                GetHeroFeetPos = () => _hero != null ? (_hero.position - Vector3.up * _heroFoot) : Vector3.zero,
                GetHeroForward = () => _hero != null ? _hero.forward : Vector3.forward,
                SampleGroundY = SampleDreamSpecterGroundY,
                HasLineClear = (from, to) => CombatLineOfSightAndDetour.HasCombatLineOfSight(from, to, _hero, null),
                IsPausedOrDead = () => !Ready || _waking || IsBeamingToMotherShip || _deathT >= 0f || _hero == null || _heroHp <= 0f || IsDreamMenuOpen || UIInputBlocker.AreGameplayKeysBlocked,
                GetHeroUnit = () => (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null,
                CollectTargets = CollectDreamSpecterTargets,
                ResolveLiveTargetPos = ResolveDreamSpecterLiveTargetPos,
                OnBoltImpact = HandleDreamSpecterBoltImpact
            };
            return _dreamSpecterAdapter;
        }

        private int GetOrAssignDreamSpecterTargetId(Transform t)
        {
            if (t == null) return 0;
            if (_dreamSpecterIdByTransform.TryGetValue(t, out int existing))
            {
                _dreamSpecterTransformById[existing] = t;
                return existing;
            }
            int id = _dreamNextSpecterTargetId++;
            _dreamSpecterIdByTransform[t] = id;
            _dreamSpecterTransformById[id] = t;
            return id;
        }

        private void CollectDreamSpecterTargets(List<VoidSpecterTargetProxy> into)
        {
            if (into == null) return;

            if (_nightmare != null)
            {
                _dreamSpecterEchoPosScratch.Clear();
                _dreamSpecterCollectedEchoes.Clear();
                _nightmare.CollectAliveEchoes(_dreamSpecterEchoPosScratch);
                for (int i = 0; i < _dreamSpecterEchoPosScratch.Count; i++)
                {
                    var echoEntry = _dreamSpecterEchoPosScratch[i];
                    Transform echoTf = echoEntry.Transform;
                    if (echoTf == null || !_nightmare.IsEchoAlive(echoTf) || !_dreamSpecterCollectedEchoes.Add(echoTf))
                        continue;

                    int id = GetOrAssignDreamSpecterTargetId(echoTf);
                    if (id == 0) continue;

                    into.Add(new VoidSpecterTargetProxy
                    {
                        Id = id,
                        Payload = echoTf,
                        Position = echoEntry.Position,
                        BodyRadius = 0.65f,
                        IsBoss = false
                    });
                }
            }

            var jackpot = PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveInScene(gameObject.scene);
            if (jackpot != null && jackpot.IsTargetable)
            {
                _dreamJackpotProxyTarget = jackpot;
                into.Add(new VoidSpecterTargetProxy
                {
                    Id = DreamJackpotProxyId,
                    Payload = jackpot,
                    Position = jackpot.WorldPosition,
                    BodyRadius = PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters,
                    IsBoss = false
                });
            }
            else
            {
                _dreamJackpotProxyTarget = null;
            }
        }

        private Vector3? ResolveDreamSpecterLiveTargetPos(int targetId)
        {
            if (targetId == DreamJackpotProxyId)
            {
                return _dreamJackpotProxyTarget != null && _dreamJackpotProxyTarget.IsTargetable
                    ? _dreamJackpotProxyTarget.WorldPosition
                    : (Vector3?)null;
            }

            if (_dreamSpecterTransformById.TryGetValue(targetId, out Transform echoTf)
                && echoTf != null
                && _nightmare != null
                && _nightmare.IsEchoAlive(echoTf))
            {
                return echoTf.position;
            }
            return null;
        }

        private void HandleDreamSpecterBoltImpact(
            VoidSpecterTargetProxy proxy,
            float boltPowerMult,
            bool isOvercharge,
            int shotNumber,
            Vector3 specterPos,
            Vector3 impactPos)
        {
            if (!Ready || _waking || IsBeamingToMotherShip || _deathT >= 0f) return;

            var hero = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0) ? _session.PlayerSquad[0] : null;
            float heroStat = hero != null ? Mathf.Max(hero.EffectiveAtk, hero.EffectiveMag) * 0.72f : 0f;
            float baseDreamStat = Mathf.Max(DreamNightmare.HeroAttackDamage * 1.15f, heroStat);
            float dmg = Mathf.Max(12f, baseDreamStat * Mathf.Max(0.4f, boltPowerMult));
            int dmgInt = Mathf.Max(1, Mathf.RoundToInt(dmg));
            int dotTickDmg = Mathf.Max(5, Mathf.RoundToInt(dmg * 0.22f));

            if (proxy.Payload is PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor jackpot && jackpot != null)
            {
                if (!jackpot.IsTargetable) return;
                int dealt = jackpot.ApplyDamage(dmgInt, isOvercharge);
                if (dealt > 0)
                {
                    FloatingDamageNumberSystem.Spawn(
                        jackpot.WorldPosition + Vector3.up * 1.45f,
                        dealt,
                        DamagePopupKind.TypeMagical,
                        isCritical: isOvercharge);
                    if (jackpot.IsTargetable)
                        ApplyOrRefreshDreamSpecterPoison(null, jackpot, dotTickDmg, jackpot.WorldPosition);
                }
                return;
            }

            Transform echoTf = proxy.Payload as Transform;
            if (echoTf == null && _dreamSpecterTransformById.TryGetValue(proxy.Id, out Transform mapped))
                echoTf = mapped;

            if (echoTf != null && _nightmare != null && _nightmare.IsEchoAlive(echoTf))
            {
                var echoArc = PlanetDiscover.Core.Combat.TacticalTerrainRules.ComputeArc(
                    specterPos.x, specterPos.z, echoTf.position.x, echoTf.position.z, echoTf.eulerAngles.y);
                if (_nightmare.ApplyRangedHeroHit(echoTf, specterPos, dmg))
                {
                    FloatingDamageNumberSystem.Spawn(
                        echoTf.position + Vector3.up * 1.45f,
                        dmgInt,
                        DamagePopupKind.TypeMagical,
                        isCritical: isOvercharge,
                        attackArc: echoArc);
                    if (_nightmare.IsEchoAlive(echoTf))
                        ApplyOrRefreshDreamSpecterPoison(echoTf, null, dotTickDmg, echoTf.position);
                }
            }
        }

        private void ApplyOrRefreshDreamSpecterPoison(
            Transform echoTf,
            PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor jackpot,
            int tickDamage,
            Vector3 targetPos)
        {
            for (int i = 0; i < _dreamSpecterPoisonDots.Count; i++)
            {
                var existing = _dreamSpecterPoisonDots[i];
                if ((echoTf != null && existing.EchoTransform == echoTf)
                    || (jackpot != null && existing.Jackpot == jackpot))
                {
                    existing.RemainingSeconds = 8.0f;
                    existing.TickDamage = Mathf.Max(existing.TickDamage, tickDamage);
                    return;
                }
            }

            _dreamSpecterPoisonDots.Add(new DreamSpecterPoisonDot
            {
                EchoTransform = echoTf,
                Jackpot = jackpot,
                RemainingSeconds = 8.0f,
                TickTimer = 1.6f,
                TickDamage = Mathf.Max(4, tickDamage)
            });

            string poisonLabel = LocalizationCatalog.T("VENENO", "POISON", GameSettingsManager.CurrentLanguage);
            FloatingDamageNumberSystem.Spawn(targetPos + Vector3.up * 1.95f, 0, DamagePopupKind.Poison, false, false, poisonLabel);
            SfxEventRouter.TryPlayBestRef(
                SfxSkillResolver.StatusApplyRefs(ClonePathCatalog.VazInvocarEspectro, StatusEffectType.Poison),
                targetPos,
                0.72f);
        }

        private void TickDreamSpecterPoisonDots(float dt)
        {
            if (dt <= 0f || _dreamSpecterPoisonDots.Count == 0) return;

            for (int i = _dreamSpecterPoisonDots.Count - 1; i >= 0; i--)
            {
                var dot = _dreamSpecterPoisonDots[i];
                if (dot.EchoTransform != null)
                {
                    if (_nightmare == null || !_nightmare.IsEchoAlive(dot.EchoTransform))
                    {
                        _dreamSpecterPoisonDots.RemoveAt(i);
                        continue;
                    }
                }
                else if (dot.Jackpot == null || !dot.Jackpot.IsTargetable)
                {
                    _dreamSpecterPoisonDots.RemoveAt(i);
                    continue;
                }

                dot.RemainingSeconds -= dt;
                if (dot.RemainingSeconds <= 0f)
                {
                    _dreamSpecterPoisonDots.RemoveAt(i);
                    continue;
                }

                dot.TickTimer -= dt;
                if (dot.TickTimer > 0f)
                    continue;
                dot.TickTimer += 1.6f;

                if (dot.EchoTransform != null)
                {
                    Vector3 pos = dot.EchoTransform.position;
                    if (_nightmare.ApplyDotDamage(dot.EchoTransform, dot.TickDamage))
                    {
                        FloatingDamageNumberSystem.Spawn(pos + Vector3.up * 1.35f, dot.TickDamage, DamagePopupKind.Poison, mergeTicks: true);
                        string tickRef = SfxSkillResolver.StatusTickRef(StatusEffectType.Poison);
                        if (!string.IsNullOrEmpty(tickRef))
                            SfxEventRouter.TryPlayRef(tickRef, pos, 0.55f);
                    }
                }
                else if (dot.Jackpot != null && dot.Jackpot.IsTargetable)
                {
                    Vector3 pos = dot.Jackpot.WorldPosition;
                    int dealt = dot.Jackpot.ApplyDamage(dot.TickDamage, false);
                    if (dealt > 0)
                    {
                        FloatingDamageNumberSystem.Spawn(pos + Vector3.up * 1.35f, dealt, DamagePopupKind.Poison, mergeTicks: true);
                        string tickRef = SfxSkillResolver.StatusTickRef(StatusEffectType.Poison);
                        if (!string.IsNullOrEmpty(tickRef))
                            SfxEventRouter.TryPlayRef(tickRef, pos, 0.55f);
                    }
                }
            }
        }
    }
}
