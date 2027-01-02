using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Fonte de minimapa para o planeta Vael-Mora (2000×2000 m, [-500..+1500]) no mesmo componente oficial
    /// <see cref="KharDunHudMinimap"/> usado em Khar-Dûn — garantindo 100% de paridade UI/UX em solo.
    /// </summary>
    internal sealed class VaelMoraMinimapSceneSource : IKharDunMinimapSource, IKharDunExtraBeamTargetsSource, IKharDunHabitatMapSource, IKharDunFastTravelSource, IKharDunMapWalkTargetSource
    {
        private readonly VaelMoraSceneRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public VaelMoraMinimapSceneSource(VaelMoraSceneRuntimeController ctrl)
        {
            _ctrl = ctrl;
            // Ímpar (251) mantém a célula central (125,125) exatamente em (500,500), preservando as 4 pontes centrais (~7.97 m/célula; <= 2048 px com ppc=7).
            const int cells = 251;
            const float origin = VaelMoraLayout.OuterWorldOrigin;
            const float tileMeters = VaelMoraLayout.OuterWorldSize / cells;
            _nav = new WalkGridNavGraph(
                cells,
                cells,
                tileMeters,
                0.5f,
                walkable: (gx, gy) =>
                {
                    float wx = origin + (gx + 0.5f) * tileMeters;
                    float wz = origin + ((cells - 1) - gy + 0.5f) * tileMeters;
                    var p = new VmVec2(wx, wz);
                    if (!VaelMoraLayout.IsInsideOuterWorld(p)) return false;
                    if (VaelMoraLayout.IsAcidWater(p, eastShortcutOpen: _ctrl != null && _ctrl.Progress != null && _ctrl.Progress.EastBridgeShortcutOpen)) return false;
                    if (VaelMoraLayout.IsChasm(p)) return false;
                    return true;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = origin + (gx + 0.5f) * tileMeters;
                    float wz = origin + ((cells - 1) - gy + 0.5f) * tileMeters;
                    var p = new VmVec2(wx, wz);
                    if (VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) <= VaelMoraLayout.TempleHallRadius) return 2;
                    if (VmVec2.Distance(p, VaelMoraLayout.Center) <= VaelMoraLayout.GateIslandRadius) return 1;
                    return 0;
                },
                originX: origin,
                originZ: origin);
        }

        public WalkGridNavGraph Nav => _nav;

        public string ZoneTitle
        {
            get
            {
                if (_ctrl == null || _ctrl.Hero == null) return "VAEL-MORA";
                var z = VaelMoraLayout.ZoneAt(new VmVec2(_ctrl.Hero.position.x, _ctrl.Hero.position.z));
                foreach (var def in VaelMoraLayout.Zones)
                {
                    if (def.Zone == z)
                        return LocalizationCatalog.T(def.NamePt, def.NameEn, GameSettingsManager.CurrentLanguage).ToUpperInvariant();
                }
                return "VAEL-MORA";
            }
        }

        public bool IsCave => _ctrl != null && _ctrl.Mode == VmMode.Abyss;
        public Transform Hero => _ctrl != null ? _ctrl.Hero : null;
        public Transform Partner => (_ctrl != null && _ctrl.Valerius != null && _ctrl.Valerius.gameObject.activeInHierarchy) ? _ctrl.Valerius : null;
        public float CameraYawDegrees => _ctrl != null && Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;

        public void CollectExtraBeamTargets(List<Transform> into)
        {
            if (into == null || _ctrl == null) return;
            if (_ctrl.IsAureliaActiveInParty && _ctrl.Aurelia != null && _ctrl.Aurelia.gameObject.activeInHierarchy && !into.Contains(_ctrl.Aurelia))
                into.Add(_ctrl.Aurelia);
        }

        public void CollectHabitatLabels(List<HabitatMapLabel> into)
        {
            _ctrl?.HabitatDirector?.CollectHabitatLabels(into);
        }

        public void CollectFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (into == null) return;
            var lang = GameSettingsManager.CurrentLanguage;
            var prog = _ctrl != null ? _ctrl.Progress : null;
            bool outpost = prog != null && prog.ScannerOutpostActivated;
            bool aurelia = prog != null && prog.AureliaRecruited;
            bool bridge = prog != null && prog.EastBridgeShortcutOpen;
            bool temple = prog != null && (prog.RingAwakened || prog.TempleSolved || prog.EastBridgeShortcutOpen);
            bool ruins = prog != null && (prog.RuinsPrismRelicOpened || prog.HasAcidImmunity || prog.EastBridgeShortcutOpen || prog.GateOpened);
            into.Add(new FastTravelMapPoint
            {
                CheckpointId = "margem",
                Label = LocalizationCatalog.T("Margem dos Destroços", "Wreckage Shore", lang),
                WorldX = VaelMoraLayout.RestPoint.X,
                WorldZ = VaelMoraLayout.RestPoint.Z,
                Unlocked = true
            });
            into.Add(new FastTravelMapPoint
            {
                CheckpointId = "portao",
                Label = LocalizationCatalog.T("Portão de Luz", "Gate of Light", lang),
                WorldX = VaelMoraLayout.Center.X,
                WorldZ = VaelMoraLayout.Center.Z - 10f,
                Unlocked = outpost || aurelia
            });
            into.Add(new FastTravelMapPoint
            {
                CheckpointId = "bosque",
                Label = LocalizationCatalog.T("Bosque de Vidro", "Glass Grove", lang),
                WorldX = VaelMoraLayout.GlassForestSwallowedDrone.X,
                WorldZ = VaelMoraLayout.GlassForestSwallowedDrone.Z,
                Unlocked = aurelia || bridge
            });
            into.Add(new FastTravelMapPoint
            {
                CheckpointId = "ruinas",
                Label = LocalizationCatalog.T("Ruínas Afundadas", "Sunken Ruins", lang),
                WorldX = VaelMoraLayout.RuinsHouseCheckpoint.X,
                WorldZ = VaelMoraLayout.RuinsHouseCheckpoint.Z,
                Unlocked = ruins
            });
            into.Add(new FastTravelMapPoint
            {
                CheckpointId = "templo",
                Label = LocalizationCatalog.T("Templo do Pêndulo", "Temple of the Pendulum", lang),
                WorldX = VaelMoraLayout.TemplePortico.X,
                WorldZ = VaelMoraLayout.TemplePortico.Z,
                Unlocked = temple
            });
        }

        public bool TryFastTravelTo(string checkpointId)
        {
            return _ctrl != null && _ctrl.TryFastTravelToVaelMoraPoint(checkpointId);
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            return _ctrl != null && _ctrl.TryNavigateToWorldPoint(worldX, worldZ, _nav);
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_ctrl != null)
                return _ctrl.TryGetActiveWalkDestination(out worldX, out worldZ);
            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null || _ctrl == null) return;

            // Base / Ponto de descanso na Margem dos Destroços
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Base,
                WorldX = VaelMoraLayout.RestPoint.X,
                WorldZ = VaelMoraLayout.RestPoint.Z,
                Label = "BASE"
            });

            // Checkpoint 3D dentro da casa hexagonal das Ruínas Afundadas
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Checkpoint,
                WorldX = VaelMoraLayout.RuinsHouseCheckpoint.X,
                WorldZ = VaelMoraLayout.RuinsHouseCheckpoint.Z,
                Label = "CHECKPOINT"
            });

            // Companheira Aurelia (apenas se ativa no grupo ou aguardando encontro)
            if (_ctrl.Aurelia != null && _ctrl.Aurelia.gameObject.activeInHierarchy)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Ally,
                    WorldX = _ctrl.Aurelia.position.x,
                    WorldZ = _ctrl.Aurelia.position.z
                });
            }

            var p = _ctrl.Progress;
            var lang = GameSettingsManager.CurrentLanguage;
            bool gateIntroDone = p != null && (p.GateArrivalDialogueSeen || p.KeysOwned > 0 || p.GateOpened);
            bool treeDone = p != null && p.HasKey(VaelMoraGuardian.GiganteArvore);
            bool serpentDone = p != null && p.HasKey(VaelMoraGuardian.SerpenteTresCabecas);
            bool slimeDone = p != null && p.HasKey(VaelMoraGuardian.SlimeCosmico);

            // Bosses principais de Vael-Mora:
            // Após chegar ao Portão de Luz, marca os 2 primeiros chefes (Árvore Ancestral + Serpente Cósmica) simultaneamente no mapa (sem névoa, presos na borda)!
            // Depois que a Serpente libera a Pele de Névoa (ou ambos os 2 primeiros caem), marca o Slime Colossal (Glob) no Abismo!
            if (!treeDone)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Boss,
                    WorldX = VaelMoraLayout.GiantTreeArena.X,
                    WorldZ = VaelMoraLayout.GiantTreeArena.Z,
                    Label = gateIntroDone ? LocalizationCatalog.T("ÁRVORE", "TREE", lang) : null,
                    AlwaysVisible = gateIntroDone
                });
            }
            if (!serpentDone)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Boss,
                    WorldX = VaelMoraLayout.SerpentAltar.X,
                    WorldZ = VaelMoraLayout.SerpentAltar.Z,
                    Label = gateIntroDone ? LocalizationCatalog.T("SERPENTE", "SERPENT", lang) : null,
                    AlwaysVisible = gateIntroDone
                });
            }

            bool showSlimeBoss = gateIntroDone && !slimeDone && (serpentDone || (p != null && p.HasAcidImmunity));
            if (showSlimeBoss)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Boss,
                    WorldX = VaelMoraLayout.AbyssDivePoint.X,
                    WorldZ = VaelMoraLayout.AbyssDivePoint.Z,
                    Label = LocalizationCatalog.T("SLIME · GLOB", "SLIME · GLOB", lang),
                    AlwaysVisible = true
                });
            }
            else if (!slimeDone)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Exit,
                    WorldX = VaelMoraLayout.AbyssDivePoint.X,
                    WorldZ = VaelMoraLayout.AbyssDivePoint.Z
                });
            }

            // Objetivo principal (bússola dourada + rota A* no minimapa) dinâmico conforme a progressão
            if (p != null && (p.VaelDefeated || p.Chapter02Completed))
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = VaelMoraLayout.LandingShip.X,
                    WorldZ = VaelMoraLayout.LandingShip.Z,
                    Label = LocalizationCatalog.T("NAVE-MÃE", "MOTHERSHIP", lang)
                });
            }
            else if (p != null && !p.ScannerOutpostActivated)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = VaelMoraLayout.ScannerOutpost.X,
                    WorldZ = VaelMoraLayout.ScannerOutpost.Z,
                    Label = LocalizationCatalog.T("SCANNER", "SCANNER", lang)
                });
            }
            else if (p != null && !p.AureliaRecruited)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = VaelMoraLayout.AureliaEncounterSpot.X,
                    WorldZ = VaelMoraLayout.AureliaEncounterSpot.Z,
                    Label = "AURELIA SOLIS"
                });
            }
            else if (!gateIntroDone)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = VaelMoraLayout.Center.X,
                    WorldZ = VaelMoraLayout.Center.Z,
                    Label = LocalizationCatalog.T("PORTÃO DE LUZ", "GATE OF LIGHT", lang)
                });
            }
            else if (!treeDone || !serpentDone)
            {
                // Guia a trilha dourada até o mais próximo entre os 2 primeiros chefes enquanto AMBOS ficam marcados como AlwaysVisible
                Vector3 hp = _ctrl.Hero != null ? _ctrl.Hero.position : new Vector3(VaelMoraLayout.Center.X, 0f, VaelMoraLayout.Center.Z);
                float dTree = !treeDone ? Vector2.Distance(new Vector2(hp.x, hp.z), new Vector2(VaelMoraLayout.GiantTreeArena.X, VaelMoraLayout.GiantTreeArena.Z)) : float.MaxValue;
                float dSerp = !serpentDone ? Vector2.Distance(new Vector2(hp.x, hp.z), new Vector2(VaelMoraLayout.SerpentAltar.X, VaelMoraLayout.SerpentAltar.Z)) : float.MaxValue;
                bool pickTree = !treeDone && (serpentDone || dTree <= dSerp);
                var goal = pickTree ? VaelMoraLayout.GiantTreeArena : VaelMoraLayout.SerpentAltar;
                string label = pickTree
                    ? LocalizationCatalog.T("BOSS: ÁRVORE ANCESTRAL", "BOSS: ANCESTRAL TREE", lang)
                    : LocalizationCatalog.T("BOSS: SERPENTE CÓSMICA", "BOSS: COSMIC SERPENT", lang);
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = goal.X,
                    WorldZ = goal.Z,
                    Label = label
                });
            }
            else if (!slimeDone)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = VaelMoraLayout.AbyssDivePoint.X,
                    WorldZ = VaelMoraLayout.AbyssDivePoint.Z,
                    Label = LocalizationCatalog.T("BOSS: SLIME GLOB (ABISMO)", "BOSS: SLIME GLOB (ABYSS)", lang)
                });
            }
            else
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = VaelMoraLayout.Center.X,
                    WorldZ = VaelMoraLayout.Center.Z,
                    Label = p != null && p.GateOpened
                        ? LocalizationCatalog.T("ENTRAR NO PORTÃO", "ENTER GATE", lang)
                        : LocalizationCatalog.T("PORTÃO DE LUZ (3/3)", "GATE OF LIGHT (3/3)", lang)
                });
            }
        }
    }

    public sealed partial class VaelMoraSceneRuntimeController
    {
        private Canvas _unifiedHudCanvas;
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private CombatTargetHeaderHud _vmTargetHeader;
        private KharDunHudMinimap _vmMinimap;
        private VaelMoraMinimapSceneSource _vmMinimapSource;
        private HudQuestTrackerCard _vmQuestTracker;
        private HudSideItemsDock _vmItemsDock;
        private SaveSlotsModalPanel _vmSaveSlots;
        private bool _unifiedHudBuilt;
        private int _lastSyncedSessionHp = -1;
        private int _lastSyncedSessionMaxHp = -1;

        public bool IsVaelMoraMenuOpen { get; private set; }
        public HudQuestTrackerCard QuestTracker => _vmQuestTracker;

        private void EnsureUnifiedGroundHud()
        {
            if (_unifiedHudBuilt) return;
            _unifiedHudBuilt = true;

            if (Session == null)
                Session = KharDunSceneRuntimeController.SharedPhase1Session;
            if (Session != null)
                KharDunSceneRuntimeController.SharedPhase1Session = Session;

            // Garante sincronia inicial limpa entre _heroUnit, Valerius/Aurelia e Session.PlayerSquad
            if (Session != null && Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 && Session.PlayerSquad[0] != null)
            {
                _heroUnit = Session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
                _heroHp = Mathf.Clamp(_heroUnit.CurrentHp, 1, Mathf.Max(1, _heroUnit.MaxHp));
                _lastSyncedSessionHp = _heroUnit.CurrentHp;
                _lastSyncedSessionMaxHp = _heroUnit.MaxHp;
            }
            EnsureVaelMoraPartySquad();
            BindVaelMoraSessionStateChanged();
            SyncVaelMoraActivePartyInWorld();

            Font font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;

            var cGo = new GameObject("VaelMoraUnifiedHudCanvas");
            cGo.transform.SetParent(transform, false);
            _unifiedHudCanvas = cGo.AddComponent<Canvas>();
            _unifiedHudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _unifiedHudCanvas.sortingOrder = 100;
            if (cGo.GetComponent<GraphicRaycaster>() == null) cGo.AddComponent<GraphicRaycaster>();
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1) Cartão do Herói (topo-esquerdo) + Barras Líquidas de HP/MP/EXP + 8 Skills da Classe (rodapé)
            _unifiedCompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                              ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            _unifiedCompactHud.Initialize(cGo.transform, Session, font, showSkillSlots: true);

            // 2) Barra de Alvo / Boss no topo central (mesmo componente AAA da Fase 1)
            _vmTargetHeader = gameObject.GetComponent<CombatTargetHeaderHud>()
                           ?? gameObject.AddComponent<CombatTargetHeaderHud>();
            _vmTargetHeader.Initialize(cGo.transform, font);
            _vmTargetHeader.Hide();

            // 3) Trilho Direito Completo: Minimapa + Rastreador Cósmico AAA de Missões + Dock Lateral de Itens/Poções
            LowHpBloodOverlay.Ensure().BindSession(Session);

            _vmMinimapSource = new VaelMoraMinimapSceneSource(this);
            _vmMinimap = KharDunHudMinimap.Build(cGo.transform, font, _vmMinimapSource);
            _vmMinimap?.SetHabitatMapSource(_vmMinimapSource);
            _vmMinimap?.SetFastTravelSource(_vmMinimapSource);
            _vmMinimap?.SetMapWalkTargetSource(_vmMinimapSource);
            _vmMinimap?.SetTeleportToShipHandler(
                ReturnToMotherShipFromVaelMora,
                () => Session?.Journey != null && Session.Journey.IsBeamToMotherShipUnlocked);
            _vmQuestTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                cGo.transform,
                Session,
                font,
                onOpenJournal: () => GameplayUiRuntime.Ensure(gameObject, Session)?.ToggleJournal(Session, CurrentObjective()),
                onClaimFeedback: msg => _hud?.Toast(msg, 3f),
                sceneObjectiveFallbackProvider: CurrentObjective);
            _vmItemsDock = HudSideItemsDock.Build(cGo.transform, font, Session, BuildVaelMoraShortcutHost, msg => _hud?.Toast(msg, 3f));

            // Conecta o aviso único de vida baixa à revelação da Base no minimapa (idêntico a Khar-Dûn)
            var hints = _unifiedCompactHud.CrystalHints;
            if (hints != null)
            {
                hints.OnBaseHealRevealRequested -= RevealVaelMoraBaseOnMinimapFromLowHp;
                hints.OnBaseHealRevealRequested += RevealVaelMoraBaseOnMinimapFromLowHp;
                if (GameSettingsManager.BaseHealHintTriggeredOnce)
                    RevealVaelMoraBaseOnMinimapFromLowHp();
            }

            // 4) Overlay de Combate no Mundo (barras compactas 74x9, anéis no chão, cursor espada) + Party HUD + Controle IA [Y] + Prompt [F] flutuante
            EnsureSurfaceCombatOverlay();
            EnsureVaelMoraPartyUiAndPrompt(cGo.transform, font);

            // 5) Modais completos do jogo ([I] Ficha/Inventário, [C] Ficha, [K] Skills, [J] Missões, [Y] IA Party, [ESC] Config, [F5] Save; Bestiário via menu/UI)
            if (_vmSaveSlots == null)
                _vmSaveSlots = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            GameplayUiRuntime.Ensure(gameObject, Session);
            var menu = cGo.GetComponentInChildren<HudShortcutsMenu>(true) ?? FindFirstObjectByType<HudShortcutsMenu>();
            menu?.SetHostFactory(BuildVaelMoraShortcutHost);

            // 6) Áudio global + Rádio Cósmica (mesmo padrão da Fase 1 — faixa dinâmica por zona/boss)
            if (Application.isPlaying)
            {
                var bgm = PlanetDiscover.Presentation.Audio.GameAudioManager.EnsureGlobal();
                PlanetDiscover.Presentation.Audio.GameAudioManager.EnsureAudioListener(_cam);
                bgm?.SetBgmSuspended(false);
                SyncVaelMoraBgmTrack(force: true);
                _audio?.SetBgmDucking(bgm != null);
                if (bgm != null)
                {
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }
            }

            // Oculta a barrinha verde provisória e textos soltos/cortados do VaelMoraHud legado, e sobe a caixa de diálogo acima da barra de skills
            _hud?.EnableUnifiedHudMode();
        }

        private void RevealVaelMoraBaseOnMinimapFromLowHp()
        {
            _vmMinimap?.RevealAndMarkBase(VaelMoraLayout.RestPoint.X, VaelMoraLayout.RestPoint.Z);
        }

        private GameplayShortcutHost BuildVaelMoraShortcutHost()
        {
            var ui = GameplayUiRuntime.Ensure(gameObject, Session);
            var host = ui.BuildHost(
                Session,
                CurrentObjective(),
                toggleMap: () => _vmMinimap?.ToggleExpanded(),
                quickSave: () =>
                {
                    if (Session == null) return;
                    SaveVaelMoraProgressToSession();
                    if (_vmSaveSlots == null) _vmSaveSlots = gameObject.AddComponent<SaveSlotsModalPanel>();
                    _vmSaveSlots.Open(Session, "Vael-Mora · Save Rápido");
                },
                cycleMinimap: () => _vmMinimap?.CycleMode(),
                tryCloseLegacy: () =>
                {
                    if (_vmMinimap != null && _vmMinimap.CloseExpandedIfOpen())
                        return true;
                    if (_vmAiPanel != null && _vmAiPanel.IsOpen)
                    {
                        _vmAiPanel.Close();
                        return true;
                    }
                    if (_vmSaveSlots != null && _vmSaveSlots.IsVisibleOrClosing)
                    {
                        _vmSaveSlots.Close();
                        return true;
                    }
                    return false;
                });
            host.TogglePartyAi = ToggleVaelMoraPartnerAiPanel;
            return host;
        }

        /// <summary>
        /// Lê todos os atalhos universais do jogo ([I], [C], [K], [F6], [J], [M], [N], [Y], [F5], [ESC])
        /// e mantém o UIInputBlocker alinhado com os modais abertos (exatamente como em Khar-Dûn).
        /// </summary>
        private void PollUnifiedShortcutsAndMenuGate()
        {
            if (!_unifiedHudBuilt) return;

            bool blockedByNarrative = BossVideoBlocking || Mode == VmMode.Dead || Mode == VmMode.DiveTransition || Mode == VmMode.Tribunal;
            if (!blockedByNarrative && !PartyUiInputGate.IsBlocking)
            {
                GameplayShortcutRouter.Poll(BuildVaelMoraShortcutHost());
            }

            var ui = GetComponent<GameplayUiRuntime>();
            bool gameplayMenu = ui != null && ui.IsGameplayMenuOpen();
            bool settingsOpen = ui != null && ui.IsSettingsOpen();
            bool saveOpen = _vmSaveSlots != null && _vmSaveSlots.IsVisibleOrClosing;
            bool aiPanelOpen = _vmAiPanel != null && _vmAiPanel.IsOpen;
            bool shortcutsOpen = HudShortcutsMenu.IsAnyBlockingInput;
            bool dialogueOpen = Mode == VmMode.Dialogue || Mode == VmMode.Tribunal || (_hud != null && _hud.DialogueVisible);

            UIInputBlocker.SetSoftMenuOpen("VaelMora_GameplayMenu", gameplayMenu || shortcutsOpen || aiPanelOpen);
            UIInputBlocker.SetModalOpen("VaelMora_HardModal", settingsOpen || saveOpen || BossVideoBlocking);

            IsVaelMoraMenuOpen = gameplayMenu || settingsOpen || saveOpen || aiPanelOpen || shortcutsOpen || MapTransitionLoadingController.IsAnyTransitioning || dialogueOpen;
        }

        private void TickUnifiedGroundHud()
        {
            if (!_unifiedHudBuilt) return;

            // Sincronização bidirecional 1:1 de HP entre _heroHp e Session.PlayerSquad[0]
            // (corrige o bug antigo de dividir por 1000f e preserva curas vindas do Dock de Poções [R]/[T]/[G]/[V] e do Inventário [I]).
            var hero = (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0) ? Session.PlayerSquad[0] : null;
            if (hero != null && hero.MaxHp > 0)
            {
                if (_heroUnit != hero)
                    _heroUnit = hero;

                // Se MaxHp mudou (ex.: subiu de nível ou equipou armadura/anel na ficha), ajusta _heroHp proporcionalmente ou para o novo máximo
                if (_lastSyncedSessionMaxHp > 0 && hero.MaxHp != _lastSyncedSessionMaxHp)
                {
                    if (hero.CurrentHp >= hero.MaxHp)
                        _heroHp = hero.MaxHp;
                    else
                        _heroHp = Mathf.Clamp(_heroHp * ((float)hero.MaxHp / _lastSyncedSessionMaxHp), 1f, hero.MaxHp);
                    _lastSyncedSessionMaxHp = hero.MaxHp;
                    _lastSyncedSessionHp = Mathf.RoundToInt(_heroHp);
                }

                // Se a Session foi curada externamente (poção no Dock lateral, item na bolsa, etc.), puxa a cura para _heroHp!
                if (_lastSyncedSessionHp >= 0 && hero.CurrentHp != _lastSyncedSessionHp)
                {
                    int extDelta = hero.CurrentHp - _lastSyncedSessionHp;
                    if (extDelta > 0 && _hero != null)
                        FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 1.4f, extDelta, DamagePopupKind.Heal);
                    _heroHp = Mathf.Clamp(hero.CurrentHp, 0f, hero.MaxHp);
                }

                int syncedHp = Mathf.Clamp(Mathf.RoundToInt(_heroHp), 0, hero.MaxHp);
                if (hero.CurrentHp != syncedHp)
                    hero.CurrentHp = syncedHp;

                _lastSyncedSessionHp = hero.CurrentHp;
                _lastSyncedSessionMaxHp = hero.MaxHp;
            }

            RefreshVaelMoraPartyHud();
        }

        private static readonly string[] HealPotionFallbackIds =
        {
            "pot_heal",
            "pot_heal_t2",
            "pot_heal_high",
            "pot_heal_t3",
            "pot_heal_t4",
            "pot_heal_t5",
            "pot_heal_t6"
        };

        private bool TryUseSessionPotion()
        {
            if (HudConsumableQuickBar.DidConsumeInputThisFrame)
                return true;

            if (_vmItemsDock != null && _vmItemsDock.TryUse(0))
                return true;

            var hero = (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0) ? Session.PlayerSquad[0] : _heroUnit;
            if (Session != null && hero != null)
            {
                for (int i = 0; i < HealPotionFallbackIds.Length; i++)
                {
                    string id = HealPotionFallbackIds[i];
                    if (HudConsumableQuickBar.CountOf(Session, id) <= 0) continue;
                    bool ok = PlanetDiscover.Core.Items.ConsumableAndFoodRules.UseMedicalItem(
                        id, hero, Session.MedicalBackpack, Session.Inventory, false, out string msg);
                    if (ok)
                    {
                        HudConsumableQuickBar.MarkInputConsumedThisFrame();
                        _heroHp = Mathf.Clamp(hero.CurrentHp, 0f, hero.MaxHp);
                        _lastSyncedSessionHp = hero.CurrentHp;
                        _hud?.Toast(!string.IsNullOrEmpty(msg) ? msg : LocalizationCatalog.T("Poção usada!", "Potion used!", Lang), 1.8f);
                        return true;
                    }
                    if (!string.IsNullOrEmpty(msg) && !msg.StartsWith("Sem ", StringComparison.Ordinal))
                        break;
                }
            }
            return false;
        }

        private void ClearVaelMoraInputGates()
        {
            UIInputBlocker.SetSoftMenuOpen("VaelMora_GameplayMenu", false);
            UIInputBlocker.SetModalOpen("VaelMora_HardModal", false);
            PartyUiInputGate.Set("ai-panel", false);
            GameCursorTheme.SetSoftwareCursorDesired(false);
            GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
        }
    }
}
