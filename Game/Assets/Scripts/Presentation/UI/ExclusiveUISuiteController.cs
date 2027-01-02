using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Market;
using PlanetDiscover.Core.Security;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

using PlanetDiscover.Presentation.Input;
namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Coordenador central da suíte de 14 Painéis Exclusivos em Unity 6 UI Toolkit (USS/CSS)
    /// + Palco 3D Real no Pedestal + Motor FFXI RT + Micro-UX de Feedback AAA.
    /// </summary>
    public sealed class ExclusiveUISuiteController : MonoBehaviour
    {
        public UIThemeAndPanelManager ThemeManager { get; private set; }
        public StartupLanguageSelectionPanel StartupLanguage { get; private set; }
        public LoginAndMainMenuPanel LoginAndMenu { get; private set; }
        public RpgPreBattlePanels PreBattle { get; private set; }
        public FFXICombatAndAdminPanels CombatPanels { get; private set; }
        public GalacticAndOnlinePanels GalacticPanels { get; private set; }
        public SplitCharacterModalPanel SplitCharacterModal { get; private set; }
        public BestiaryCodexPanel BestiaryCodex { get; private set; }
        public DwarfMerchantAndBlacksmithModal DwarfModal { get; private set; }
        public TreasureChestLootModalPanel ChestLootModal { get; private set; }
        public SettingsModalPanel SettingsModal { get; private set; }
        public CheckpointBannerUI CheckpointBanner { get; private set; }
        public Hero3DInspectionStage HeroStage3D { get; private set; }
        public MountShowcase3DStage MountStage3D { get; private set; }
        public MountShowcasePanel MountShowcase { get; private set; }
        public GlobalMarketPanel GlobalMarket { get; private set; }
        public CombatFloatingFeedbackController Feedback { get; private set; }
        public VoiceLineService VoiceService { get; private set; }
        public RealTimeTacticalCombatEngine FFXIEngine { get; private set; }
        public CosmicWorld3DPlatformController CosmicPlatform3D { get; private set; }
        public PartyAssetPreloader PartyPreloader { get; private set; }
        public MapTransitionLoadingController MapLoading { get; private set; }

        private GameBootstrapController _bootstrap;
        private float _uiRefreshTimer;
        private VisualElement _class3DSwitcherDrawer;
        private VisualElement _quickDockWrapper;
        private Button _quickDockToggleBtn;
        private readonly List<VisualElement> _devOnlyDockElements = new List<VisualElement>();
        public int RegisteredClassSwitcherButtonCount { get; private set; }
        public int RegisteredDevOnlyDockElementCount => _devOnlyDockElements.Count;

        public void Initialize(GameBootstrapController bootstrap = null, bool deferHeavyBoot = false)
        {
            _bootstrap = bootstrap;

            ThemeManager = gameObject.AddComponent<UIThemeAndPanelManager>();
            ThemeManager.EnsureInitialized();

            Feedback = gameObject.AddComponent<CombatFloatingFeedbackController>();
            Feedback.Initialize(ThemeManager);

            HeroStage3D = gameObject.AddComponent<Hero3DInspectionStage>();
            if (!deferHeavyBoot)
                HeroStage3D.EnsureBuilt();

            MountStage3D = gameObject.AddComponent<MountShowcase3DStage>();
            if (!deferHeavyBoot)
                MountStage3D.Initialize();

            MountShowcase = gameObject.AddComponent<MountShowcasePanel>();
            MountShowcase.Initialize(ThemeManager, MountStage3D, _bootstrap?.Session, deferBuild: deferHeavyBoot);
            if (deferHeavyBoot)
                ThemeManager.RegisterLazyPanel(ExclusivePanelId.MountShowcase, () => MountShowcase.EnsurePanelBuilt());

            GlobalMarket = gameObject.AddComponent<GlobalMarketPanel>();
            GlobalMarket.Initialize(ThemeManager, _bootstrap?.Session, deferBuild: deferHeavyBoot);
            if (deferHeavyBoot)
                ThemeManager.RegisterLazyPanel(ExclusivePanelId.GlobalMarket, () => GlobalMarket.EnsurePanelBuilt());

            CosmicPlatform3D = gameObject.AddComponent<CosmicWorld3DPlatformController>();
            CosmicPlatform3D.Initialize(null, Feedback, deferBuild3D: deferHeavyBoot);

            VoiceService = VoiceLineService.EnsureGlobal();
            FFXIEngine = BuildStarterFFXICombatEngine();

            StartupLanguage = gameObject.AddComponent<StartupLanguageSelectionPanel>();
            StartupLanguage.Initialize(ThemeManager);

            LoginAndMenu = gameObject.AddComponent<LoginAndMainMenuPanel>();
            LoginAndMenu.SetHeroInspectionStage(HeroStage3D);
            LoginAndMenu.Initialize(ThemeManager);

            PreBattle = gameObject.AddComponent<RpgPreBattlePanels>();
            PreBattle.Initialize(ThemeManager, null, null, HeroStage3D, Feedback);
            if (_bootstrap != null && _bootstrap.Session != null)
            {
                PreBattle.BindPartyGroup(_bootstrap.Session.Party, () => _bootstrap.OnPartyCompositionChanged());
                PreBattle.BindSession(_bootstrap.Session);
            }

            CombatPanels = gameObject.AddComponent<FFXICombatAndAdminPanels>();
            CombatPanels.Initialize(ThemeManager, FFXIEngine);

            GalacticPanels = gameObject.AddComponent<GalacticAndOnlinePanels>();
            GalacticPanels.Initialize(ThemeManager, VoiceService);

            BestiaryCodex = gameObject.AddComponent<BestiaryCodexPanel>();
            BestiaryCodex.Initialize(ThemeManager, _bootstrap?.Session?.Bestiary, deferBuild: deferHeavyBoot);
            if (deferHeavyBoot)
                ThemeManager.RegisterLazyPanel(ExclusivePanelId.BestiaryCodex, () => BestiaryCodex.EnsurePanelBuilt());
            if (_bootstrap?.Session != null)
            {
                GalacticPanels.BindBestiaryState(_bootstrap.Session.Bestiary);
                GalacticPanels.BindGameSession(_bootstrap.Session);
                _bootstrap.Session.OnBestiaryMonsterDiscovered += HandleBestiaryMonsterDiscovered;
            }

            SplitCharacterModal = gameObject.AddComponent<SplitCharacterModalPanel>();
            var starterHero = _bootstrap?.Session?.PlayerSquad?.Count > 0 ? _bootstrap.Session.PlayerSquad[0] : null;
            var starterInv = _bootstrap?.Session?.Inventory;
            SplitCharacterModal.Initialize(ThemeManager, HeroStage3D, Feedback, VoiceService, starterHero, starterInv);

            DwarfModal = gameObject.AddComponent<DwarfMerchantAndBlacksmithModal>();
            DwarfModal.Initialize(ThemeManager, _bootstrap?.Session, Feedback, deferBuild: deferHeavyBoot);
            if (deferHeavyBoot)
                ThemeManager.RegisterLazyPanel(ExclusivePanelId.DwarfMerchantAndBlacksmith, () => DwarfModal.EnsurePanelBuilt());

            ChestLootModal = gameObject.AddComponent<TreasureChestLootModalPanel>();
            ChestLootModal.Initialize(ThemeManager, deferBuild: deferHeavyBoot);
            if (deferHeavyBoot)
                ThemeManager.RegisterLazyPanel(ExclusivePanelId.TreasureChestLootModal, () => ChestLootModal.EnsurePanelBuilt());

            SettingsModal = gameObject.AddComponent<SettingsModalPanel>();
            SettingsModal.Initialize(ThemeManager);
            SettingsModal.OnReturnToMainMenuRequested += () =>
            {
                _bootstrap?.PrepareReturnToMainMenuInPlace();
                LoginAndMenu?.SyncActiveAccountForMainMenu();
                LoginAndMenu?.RefreshContinueButtonAvailability(_bootstrap?.Session?.HasAnySavedGame() ?? false);
            };
            SettingsModal.OnLogoutRequested += () => LoginAndMenu?.PerformExternalLogout();
            SettingsModal.OnReviewTutorialRequested += () =>
            {
                var overlay = GameplayTutorialOverlay.Ensure(gameObject, ThemeManager, _bootstrap?.Session);
                overlay?.OpenSummaryOnly();
            };

            CheckpointBanner = gameObject.AddComponent<CheckpointBannerUI>();
            CheckpointBanner.Initialize(ThemeManager);
            if (_bootstrap?.Session?.CheckpointVault != null)
                _bootstrap.Session.CheckpointVault.OnCheckpointDiscSaved += OnCheckpointSavedHandler;

            BuildQuickLauncherDock();
            WirePanelCallbacks();

            // Pré-carregador inteligente (carrega SOMENTE a Party ativa + mapa atual) e Telas de Loading exclusivas por mapa!
            PartyPreloader = gameObject.AddComponent<PartyAssetPreloader>();
            MapLoading = gameObject.AddComponent<MapTransitionLoadingController>();
            MapLoading.Initialize(ThemeManager, PartyPreloader);
            if (!deferHeavyBoot && _bootstrap?.Session != null)
            {
                string initialMap = _bootstrap.Session.ActivePlanet != null
                    ? _bootstrap.Session.ActivePlanet.PlanetId
                    : "planet_terra_verde";
                PartyPreloader.PreloadPartySyncImmediate(_bootstrap.Session, initialMap);
            }
        }

        private static RealTimeTacticalCombatEngine BuildStarterFFXICombatEngine()
        {
            var eng = new RealTimeTacticalCombatEngine(new System.Random(119));
            eng.AddCombatant(new FFXICombatant { UnitId = "hero", Name = "Kael", IsPlayerTeam = true, Role = TrustAiRole.PlayerControlled, Tp = 1400 });
            eng.AddCombatant(new FFXICombatant { UnitId = "trust_tank", Name = "Bastião IA", IsPlayerTeam = true, Role = TrustAiRole.Tank });
            eng.AddCombatant(new FFXICombatant { UnitId = "trust_heal", Name = "Luminar IA", IsPlayerTeam = true, Role = TrustAiRole.Healer });
            eng.AddCombatant(new FFXICombatant { UnitId = "trust_supp", Name = "Maestro IA", IsPlayerTeam = true, Role = TrustAiRole.Support });
            eng.AddCombatant(new FFXICombatant { UnitId = "trust_dd", Name = "Espectro IA", IsPlayerTeam = true, Role = TrustAiRole.DamageDealer, Tp = 1200, PreferredWeaponSkillId = "ws_blade_shun" });
            eng.AddCombatant(new FFXICombatant { UnitId = "trust_mb", Name = "Arcanista IA", IsPlayerTeam = true, Role = TrustAiRole.MagicBurster });
            eng.AddCombatant(new FFXICombatant { UnitId = "boss_void", Name = "Arquiteto do Éter", IsPlayerTeam = false, Role = TrustAiRole.MonsterEnemy, MaxHp = 45000, CurrentHp = 45000 });
            return eng;
        }

        private void BuildQuickLauncherDock()
        {
            // Layout Limpo Aion 2: os 16 botões de atalho rápido ficam recolhidos dentro de um único botão discreto
            // ("≡ PAINÉIS") acima do chat no canto inferior esquerdo, sem cobrir a Lista da Party no topo esquerdo!
            var wrapper = new VisualElement();
            _quickDockWrapper = wrapper;
            wrapper.style.position = Position.Absolute;
            wrapper.style.left = 12;
            wrapper.style.bottom = 172;
            wrapper.style.flexDirection = FlexDirection.Column;
            wrapper.style.alignItems = Align.FlexStart;

            var dock = new VisualElement();
            dock.style.flexDirection = FlexDirection.Row;
            dock.style.flexWrap = Wrap.Wrap;
            dock.style.maxWidth = 520;
            dock.style.marginBottom = 6;
            dock.style.paddingTop = 6;
            dock.style.paddingBottom = 6;
            dock.style.paddingLeft = 6;
            dock.style.paddingRight = 6;
            dock.style.backgroundColor = new Color(0.049f, 0.049f, 0.049f, 0.90f);
            dock.style.display = DisplayStyle.None;
            PanelTransitionAnimator.SetSelfZoom(dock); // o próprio dock faz fade + zoom + subida

            _quickDockToggleBtn = new Button(() =>
            {
                // estado lógico (não lê style.display: durante o fechamento animado o display ainda é Flex)
                if (PanelTransitionAnimator.IsLogicalOpen(dock)) PanelTransitionAnimator.Hide(dock);
                else PanelTransitionAnimator.Show(dock);
            })
            {
                text = "PAINÉIS"
            };
            _quickDockToggleBtn.AddToClassList("pd-btn-secondary");
            _quickDockToggleBtn.style.height = 24;
            _quickDockToggleBtn.style.fontSize = 10;
            _quickDockToggleBtn.style.opacity = 0.78f;

            _devOnlyDockElements.Clear();

            // Painéis de Produto Limpo (Apenas telas modernas padronizadas AAA — telas legadas duplicadas movidas p/ DEV!)
            AddDockButton(dock, "FICHA / INV 10x8 / SKILLS", ExclusivePanelId.SplitCharacterModal);
            AddDockButton(dock, "BESTIÁRIO", ExclusivePanelId.BestiaryCodex);
            AddDockButton(dock, "MERCADO", ExclusivePanelId.GlobalMarket);
            AddDockButton(dock, "ANÃO: LOJA & FERREIRO", ExclusivePanelId.DwarfMerchantAndBlacksmith);
            AddDockButton(dock, "MAPA ESTELAR", ExclusivePanelId.StarMapTrade);
            AddDockButton(dock, "HANGAR", ExclusivePanelId.HangarFleet);
            var combatLogicDockBtn = new Button(() =>
            {
                bool fromMenu = ThemeManager != null && ThemeManager.IsBlockingFrontendScreenOpen;
                SettingsModal?.OpenCombatLogic(returnToMainMenu: fromMenu);
            }) { text = "✦ LÓGICA DE COMBATE" };
            PDDesignSystem.ApplyButtonStyle(combatLogicDockBtn, PDButtonStyle.Gold, height: 28f);
            combatLogicDockBtn.style.fontSize = 11;
            combatLogicDockBtn.style.marginRight = 4;
            dock.Add(combatLogicDockBtn);

            var settingsDockBtn = new Button(() =>
            {
                bool fromMenu = ThemeManager != null && ThemeManager.IsBlockingFrontendScreenOpen;
                SettingsModal?.Open(returnToMainMenu: fromMenu);
            }) { text = "CONFIGURAÇÕES" };
            PDDesignSystem.ApplyButtonStyle(settingsDockBtn, PDButtonStyle.Neutral, height: 28f);
            settingsDockBtn.style.fontSize = 11;
            settingsDockBtn.style.marginRight = 4;
            dock.Add(settingsDockBtn);

            // Painéis Legados / Exclusivos de MODO DEV / ADM (ocultos por padrão; tecla F10 ou Ctrl+Shift+D)
            RegisterDevDockElement(AddDockButton(dock, "[DEV] GRUPO & TRUSTS (Legado)", ExclusivePanelId.PartyAndTrusts));
            RegisterDevDockElement(AddDockButton(dock, "[DEV] CLASSES & DIVINDADES (Legado)", ExclusivePanelId.ClassesAndDeities));
            RegisterDevDockElement(AddDockButton(dock, "[DEV] ARMAS TIER 1-5 (Legado)", ExclusivePanelId.EquipmentAndGearSwap));
            RegisterDevDockElement(AddDockButton(dock, "[DEV] LOGIN / MENU", ExclusivePanelId.Login));
            RegisterDevDockElement(AddDockButton(dock, "[DEV] COMBATE FFXI", ExclusivePanelId.FFXICombatHUD));
            RegisterDevDockElement(AddDockButton(dock, "[DEV] ADM COMBATE", ExclusivePanelId.CombatAdmin));
            RegisterDevDockElement(AddDockButton(dock, "[DEV] DIÁLOGO VOZ", ExclusivePanelId.StoryDialogue));

            var vicBtn = new Button(() =>
            {
                var sampleCrystal = new CrystalDropPayload
                {
                    FallenUnitId = "leg_paladina",
                    FallenName = "Paladina Solar",
                    WasLegendaryHero = true,
                    LegendaryWeaponId = "wpn_leg_paladina_solar",
                    LegendaryUniqueSkillId = "skill_leg_supernova_sagrada"
                };
                sampleCrystal.RegularLootItemIds.Add("pot_heal");
                var rewards = WeaponTierAndCrystalLootSystem.ResolveBattleRewards(3, 4, new[] { sampleCrystal }, true, null, null);
                CombatPanels.ShowVictoryRewards(rewards);
                Feedback.ShowToast("VITÓRIA! HERANÇA LENDÁRIA COLETADA!", CombatFeedbackStyle.AchievementToast);
            }) { text = "[DEV] VITÓRIA (4 PILARES)" };
            vicBtn.AddToClassList("pd-btn-secondary");
            vicBtn.style.height = 28;
            vicBtn.style.fontSize = 11;
            vicBtn.style.marginRight = 4;
            dock.Add(vicBtn);
            RegisterDevDockElement(vicBtn);

            // Botão Dourado DEV para abrir o Seletor Instantâneo de TODAS as Classes & Heróis 3D andando no mapa!
            var class3DBtn = new Button(ToggleLive3DCharacterClassSwitcher)
            {
                text = "[DEV] TROCAR PERSONAGEM 3D / CLASSES (34)"
            };
            class3DBtn.AddToClassList("pd-btn-gold");
            class3DBtn.style.height = 28;
            class3DBtn.style.fontSize = 11;
            class3DBtn.style.marginRight = 4;
            dock.Add(class3DBtn);
            RegisterDevDockElement(class3DBtn);

            // Botão DEV de 1 Clique para pular direto pro Capítulo I — Khar-Dûn
            var ch01Btn = new Button(() =>
            {
                ThemeManager.CloseAll();
                _bootstrap?.EnterChapter01KharDunCampaign();
            })
            {
                text = "✦ [DEV] CAPÍTULO 1 — KHAR-DÛN (MAPA 1 & 2)"
            };
            ch01Btn.AddToClassList("pd-btn-gold");
            ch01Btn.style.height = 28;
            ch01Btn.style.fontSize = 11;
            ch01Btn.style.marginRight = 4;
            dock.Add(ch01Btn);
            RegisterDevDockElement(ch01Btn);

            // Botão DEV para embarcar direto na Nave-Mãe
            var shipDevBtn = new Button(() =>
            {
                ThemeManager.CloseAll();
                _bootstrap?.EnterMotherShipHub();
            })
            {
                text = "[DEV] NAVE-MÃE (HUB)"
            };
            shipDevBtn.AddToClassList("pd-btn-gold");
            shipDevBtn.style.height = 28;
            shipDevBtn.style.fontSize = 11;
            shipDevBtn.style.marginRight = 4;
            dock.Add(shipDevBtn);
            RegisterDevDockElement(shipDevBtn);

            // Botão DEV para entrar direto no Cenário Branco de Testes (Colinas em Cubo + 3 Monstros + Party 1–5)!
            var whiteboxBtn = new Button(() =>
            {
                ThemeManager.CloseAll();
                _bootstrap?.EnterWhiteboxCombatTestArena();
            })
            {
                text = "[DEV] ARENA BRANCA (TESTE · 3 MONSTROS)"
            };
            whiteboxBtn.AddToClassList("pd-btn-gold");
            whiteboxBtn.style.height = 28;
            whiteboxBtn.style.fontSize = 11;
            whiteboxBtn.style.marginRight = 4;
            dock.Add(whiteboxBtn);
            RegisterDevDockElement(whiteboxBtn);

            wrapper.Add(dock);
            wrapper.Add(_quickDockToggleBtn);
            ThemeManager.Root.Add(wrapper);
            BuildLive3DCharacterClassSwitcherDrawer();

            DevModeController.OnDevModeChanged -= HandleDevModeChanged;
            DevModeController.OnDevModeChanged += HandleDevModeChanged;
            RefreshDevModeVisibility();
        }

        private void RegisterDevDockElement(VisualElement el)
        {
            if (el == null) return;
            _devOnlyDockElements.Add(el);
            DevModeController.ApplyDevVisibility(el);
        }

        private void HandleDevModeChanged(bool enabled)
        {
            RefreshDevModeVisibility();
            if (!enabled)
            {
                if (_class3DSwitcherDrawer != null)
                    PanelTransitionAnimator.Hide(_class3DSwitcherDrawer);
                if (ThemeManager != null && ThemeManager.ActivePanel == ExclusivePanelId.CombatAdmin)
                    ThemeManager.CloseAll();
            }
        }

        public void RefreshDevModeVisibility()
        {
            for (int i = 0; i < _devOnlyDockElements.Count; i++)
                DevModeController.ApplyDevVisibility(_devOnlyDockElements[i]);

            if (_quickDockToggleBtn != null)
                _quickDockToggleBtn.text = DevModeController.IsDevModeEnabled ? "PAINÉIS [DEV]" : "PAINÉIS";
        }

        public void ToggleLive3DCharacterClassSwitcher()
        {
            if (_class3DSwitcherDrawer == null) return;
            if (!DevModeController.IsDevModeEnabled)
            {
                PanelTransitionAnimator.Hide(_class3DSwitcherDrawer);
                Feedback?.ShowToast($"Seletor DEV de 34 Classes oculto. Pressione {DevModeController.DevShortcutLabel} para Modo DEV.", CombatFeedbackStyle.CriticalDamage);
                return;
            }
            // estado lógico (não lê style.display: durante o fechamento animado o display ainda é Flex)
            if (PanelTransitionAnimator.IsLogicalOpen(_class3DSwitcherDrawer)) PanelTransitionAnimator.Hide(_class3DSwitcherDrawer);
            else PanelTransitionAnimator.Show(_class3DSwitcherDrawer);
        }

        private void BuildLive3DCharacterClassSwitcherDrawer()
        {
            _class3DSwitcherDrawer = new VisualElement();
            _class3DSwitcherDrawer.AddToClassList("pd-panel");
            _class3DSwitcherDrawer.style.position = Position.Absolute;
            _class3DSwitcherDrawer.style.left = 14;
            _class3DSwitcherDrawer.style.top = 118;
            _class3DSwitcherDrawer.style.width = 430;
            _class3DSwitcherDrawer.style.maxHeight = 560;
            _class3DSwitcherDrawer.style.paddingTop = 10;
            _class3DSwitcherDrawer.style.paddingBottom = 10;
            _class3DSwitcherDrawer.style.paddingLeft = 12;
            _class3DSwitcherDrawer.style.paddingRight = 12;
            _class3DSwitcherDrawer.style.display = DisplayStyle.None;
            PanelTransitionAnimator.SetSelfZoom(_class3DSwitcherDrawer); // gaveta inteira faz fade + zoom + subida
            ThemeManager.ApplyArtIfPresent(_class3DSwitcherDrawer, "frame_panel_main");

            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 8;

            var title = new Label("SELETOR 3D AO VIVO — TODAS AS CLASSES & HERÓIS");
            title.AddToClassList("pd-subtitle");
            title.style.color = new Color(1.0f, 0.86f, 0.36f);
            headerRow.Add(title);

            var closeBtn = new Button(() => PanelTransitionAnimator.Hide(_class3DSwitcherDrawer)) { text = "✕" };
            closeBtn.AddToClassList("pd-btn-secondary");
            closeBtn.style.width = 28;
            closeBtn.style.height = 24;
            headerRow.Add(closeBtn);
            _class3DSwitcherDrawer.Add(headerRow);

            var hint = new Label("Clique em qualquer classe para trocar o personagem 3D imediatamente e andar pelo mapa (WASD / Setas / Clique):");
            hint.style.fontSize = 11;
            hint.style.color = new Color(0.75f, 0.88f, 1.0f);
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.marginBottom = 8;
            _class3DSwitcherDrawer.Add(hint);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.maxHeight = 460;

            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;

            var allCharacters = new (string ProfileId, string Label)[]
            {
                ("hero_prince_anu",        "★ Príncipe de ANU"),
                ("hero_princess_anu",      "★ Princesa de ANU"),
                ("sucateiro",              "00. Sucateiro"),
                ("bio_alquimista",         "01. Bio-Alquimista"),
                ("luminar",                "02. Luminar"),
                ("terraformador",          "03. Terraformador"),
                ("vanguarda",              "04. Vanguarda"),
                ("emissario",              "05. Emissário"),
                ("sintetizador",           "06. Sintetizador"),
                ("lancador_orbital",       "07. Lançador Orbital"),
                ("cibermonge",             "08. Cibermonge"),
                ("psionico",               "09. Psiônico"),
                ("cronomante_estelar",     "10. Cronomante Estelar"),
                ("ronin_cristal",          "11. Ronin de Cristal"),
                ("saqueador",              "12. Saqueador"),
                ("cavaleiro_vazio",        "13. Cavaleiro do Vazio"),
                ("oraculo_quantico",       "14. Oráculo Quântico"),
                ("arcanista_plasma",       "15. Arcanista de Plasma"),
                ("atirador_fotons",        "16. Atirador de Fótons"),
                ("tecela_neon",            "17. Tecelã de Neon"),
                ("espectro_fase",          "18. Espectro de Fase"),
                ("invocador_cosmico",      "19. Invocador Cósmico"),
                ("holografico",            "20. Holográfico"),
                ("nucleo_primordial",      "21. Núcleo Primordial"),
                ("paladina_solar",         "L1. Angelica Solis"),
                ("grao_arquiteto_lamina",    "L2. Valerius Korr"),
                ("engenheiro_balistico",   "L3. Dante Ferros"),
                ("inquisidor_psionico",    "L4. Lucien Vey"),
                ("hibrida_draconica",      "L5. Nyra Astria"),
                ("quebradora_sistemas",    "L6. Rhea Voss"),
                ("mercenario_dimensional", "L7. Kieran Ashvale"),
                ("gemea_celeste",          "L8A. Selene Vaelor"),
                ("gemeo_abissal",          "L8B. Noxian Vaelor"),
                ("corsario_estelar",       "L9. Darian Locke")
            };

            RegisteredClassSwitcherButtonCount = 0;
            foreach (var entry in allCharacters)
            {
                string pid = entry.ProfileId;
                string lbl = entry.Label;
                var b = new Button(() => SelectPlayable3DCharacterClass(pid, lbl))
                {
                    text = lbl
                };
                b.AddToClassList(pid.StartsWith("hero_") || pid.StartsWith("cavaleiro") ? "pd-btn-gold" : "pd-btn-secondary");
                b.style.width = 192;
                b.style.height = 28;
                b.style.fontSize = 11;
                b.style.marginRight = 4;
                b.style.marginBottom = 4;
                grid.Add(b);
                RegisteredClassSwitcherButtonCount++;
            }

            scroll.Add(grid);
            _class3DSwitcherDrawer.Add(scroll);
            ThemeManager.Root.Add(_class3DSwitcherDrawer);
        }

        public void SelectPlayable3DCharacterClass(string profileId, string displayLabel)
        {
            GameSettingsManager.SetActiveCharacterProfileOverride(profileId);
            var motionProfile = CharacterActionProfileCatalog.GetProfile(profileId);

            if (HeroStage3D != null && motionProfile != null)
            {
                var leaderUnit = _bootstrap?.Session?.PlayerSquad != null && _bootstrap.Session.PlayerSquad.Count > 0
                    ? _bootstrap.Session.PlayerSquad[0]
                    : null;
                HeroStage3D.SpawnOrRefreshHeroModelForProfile(motionProfile.ModelResourcePath, profileId, leaderUnit);
            }

            // Fecha qualquer painel fullscreen para deixar o mapa 3D livre para caminhar
            ThemeManager?.CloseAll();

            // Pré-carrega imediatamente somente o personagem selecionado + Party ativa (descartando o resto da RAM)
            if (PartyPreloader != null && _bootstrap?.Session != null)
            {
                string curMap = _bootstrap.Session.IsInChapter01KharDun
                    ? (_bootstrap.Session.Chapter01.CurrentMap == PlanetDiscover.Core.Story.Chapter01MapId.Map2_KharDunCavern ? "chapter01_khardun_cavern" : "chapter01_khardun_surface")
                    : (_bootstrap.Session.ActivePlanet?.PlanetId ?? "planet_terra_verde");
                PartyPreloader.PreloadPartySyncImmediate(_bootstrap.Session, curMap);
            }

            // Atualiza imediatamente o modelo 3D vivo no mapa planetário
            var surfaceRenderer = FindFirstObjectByType<PlanetSurfaceRenderer>();
            if (surfaceRenderer != null && _bootstrap != null && _bootstrap.Session != null)
            {
                surfaceRenderer.EnsureOrSwapLiveHeroModel(_bootstrap.Session, _bootstrap.Session.ActiveGrid);
            }

            Feedback?.ShowToast(
                $"✦ PERSONAGEM 3D ATIVO: {displayLabel} (Ande com WASD / Setas para ver o movimento!)",
                CombatFeedbackStyle.AchievementToast);
        }

        private Button AddDockButton(VisualElement dock, string label, ExclusivePanelId id)
        {
            var btn = new Button(() =>
            {
                if (id == ExclusivePanelId.EquipmentAndGearSwap)
                    HeroStage3D?.RenderSingleFrame();
                if (id == ExclusivePanelId.GlobalMarket)
                    GlobalMarket?.SetSession(_bootstrap?.Session);
                ThemeManager.ToggleExclusive(id);
                CombatPanels?.RefreshLiveCombatData();
            }) { text = label };
            btn.AddToClassList("pd-btn-secondary");
            btn.style.height = 28;
            btn.style.fontSize = 11;
            btn.style.marginRight = 4;
            dock.Add(btn);
            return btn;
        }

        private void HandleCloudSavesSynced()
        {
            if (this == null || LoginAndMenu == null || _bootstrap == null || _bootstrap.Session == null) return;
            LoginAndMenu.RefreshContinueButtonAvailability(_bootstrap.Session.HasAnySavedGame());
        }

        private void WirePanelCallbacks()
        {
            PlanetDiscover.Backend.VpsSaveSync.AnySyncCompleted -= HandleCloudSavesSynced;
            PlanetDiscover.Backend.VpsSaveSync.AnySyncCompleted += HandleCloudSavesSynced;
            if (StartupLanguage != null)
            {
                StartupLanguage.OnLanguageConfirmed += lang => _bootstrap?.OnStartupLanguageConfirmed(lang);
            }
            LoginAndMenu.OnAccountAuthenticated += (account, userRepo) =>
            {
                _bootstrap?.OnUserAccountAuthenticated(account, userRepo);
                MountShowcase?.SetSession(_bootstrap?.Session);
                GlobalMarket?.SetSession(_bootstrap?.Session);
            };
            LoginAndMenu.OnLoginConfirmed += (playerId, displayName, onlineMode) =>
            {
                if (_bootstrap?.Session != null)
                {
                    _bootstrap.Session.ActiveAccountId = playerId;
                    PlanetDiscover.Presentation.Input.GameInputBindings.LoadForAccount(playerId);
                    LoginAndMenu.RefreshContinueButtonAvailability(_bootstrap.Session.HasAnySavedGame());
                    MountShowcase?.SetSession(_bootstrap.Session);
                    GlobalMarket?.SetSession(_bootstrap.Session);
                }
            };
            LoginAndMenu.OnLogoutRequested += () =>
            {
                if (_bootstrap?.Session != null)
                {
                    _bootstrap.Session.ResetCampaignIdentityForNewGame();
                    _bootstrap.Session.ActiveAccountId = PlanetDiscover.Presentation.Input.InputBindingMap.DefaultAccountId;
                }
                MountShowcase?.SetSession(_bootstrap?.Session);
                GlobalMarket?.SetSession(_bootstrap?.Session);
                KharDunSceneRuntimeController.SharedPhase1Session = null;
            };
            LoginAndMenu.OnContinueGameClicked += () => _bootstrap?.ContinueSavedJourney();
            LoginAndMenu.OnLoadGameClicked += () => _bootstrap?.OpenLoadGameMenuFromMainMenu();
            LoginAndMenu.OnAvatarCustomizationConfirmed += data =>
                _bootstrap?.ConfirmNewGameAvatarCreation(data);
            LoginAndMenu.OnHeroCreationConfirmed += (heroName, isFemale) =>
                _bootstrap?.ConfirmNewGameHeroCreation(heroName, isFemale, LoginAndMenu.SelectedPortraitId);
            LoginAndMenu.OnStartPrologueVideoRequested += () => _bootstrap?.PlayPrologueVideoAndStartChapter01();
            LoginAndMenu.OnPrologueFinishedStartChapter01 += () => _bootstrap?.CompletePrologueAndStartChapter01();
            LoginAndMenu.OnOpenSettingsClicked += () =>
            {
                if (SettingsModal != null)
                    SettingsModal.Open(returnToMainMenu: true);
                else
                    _bootstrap?.OpenSettingsFromMenu();
            };
            LoginAndMenu.OnOpenMountShowcaseClicked += () =>
            {
                MountShowcase?.SetSession(_bootstrap?.Session);
                MountShowcase?.OpenShowcase(_bootstrap?.Session?.Inventory?.EquippedMountId);
            };
            if (MountShowcase != null)
            {
                MountShowcase.OnCloseRequested += () => ThemeManager?.OpenExclusive(ExclusivePanelId.MainMenu);
                MountShowcase.OnTestInFieldRequested += (mountId, flight) =>
                {
                    ThemeManager?.CloseAll();
                    _bootstrap?.EnterMountTestArena(mountId, flight);
                };
            }
            if (GlobalMarket != null)
            {
                GlobalMarket.OnCloseRequested += () => ThemeManager?.CloseAll();
            }
            if (SplitCharacterModal != null)
            {
                SplitCharacterModal.OnOpenGlobalMarketClicked += () => OpenGlobalMarket(MarketCategory.All, 0);
            }
            LoginAndMenu.OnEnterWhiteboxTestArenaClicked += () =>
            {
                ThemeManager.CloseAll();
                _bootstrap?.EnterWhiteboxCombatTestArena();
            };
            GalacticPanels.OnTravelPlanetRequested += pid =>
            {
                ThemeManager.CloseAll();
                if (_bootstrap != null)
                {
                    _bootstrap.SelectPlanetOnMap(pid);
                    _bootstrap.LaunchSpaceFlight3D();
                }
            };
            GalacticPanels.OnDialogueContinueClicked += () =>
            {
                if (_bootstrap?.Session != null && _bootstrap.Session.IsInChapter01KharDun && _bootstrap.Session.Chapter01.HasActiveDialogue)
                    _bootstrap.AdvanceChapter01DialogueUI();
                else
                    ThemeManager.CloseAll();
            };
        }

        /// <summary>
        /// Painéis que mostram o palco 3D do herói (RenderTexture do <see cref="Hero3DInspectionStage"/>). Este Update liga/desliga
        /// a câmera do palco a cada frame pelo painel ativo: se a Criação de Personagem não estiver aqui, a câmera é desligada
        /// logo depois do <c>SetStageVisible(true)</c> da própria tela e o RT só tem o 1º quadro (idle "travado" em pose estática).
        /// </summary>
        public static bool PanelUsesHeroStage(ExclusivePanelId id)
            => id == ExclusivePanelId.EquipmentAndGearSwap
               || id == ExclusivePanelId.SplitCharacterModal
               || id == ExclusivePanelId.HeroCreation;

        public static bool PanelUsesMountShowcaseStage(ExclusivePanelId id)
            => id == ExclusivePanelId.MountShowcase;

        private void Update()
        {
            if (FFXIEngine != null && (ThemeManager.ActivePanel == ExclusivePanelId.FFXICombatHUD || ThemeManager.ActivePanel == ExclusivePanelId.CombatAdmin))
            {
                FFXIEngine.Tick(Time.deltaTime);
                _uiRefreshTimer += Time.deltaTime;
                if (_uiRefreshTimer >= 0.25f)
                {
                    _uiRefreshTimer = 0f;
                    CombatPanels.RefreshLiveCombatData();
                }
            }

            bool showHeroStage = PanelUsesHeroStage(ThemeManager.ActivePanel);
            HeroStage3D?.SetStageVisible(showHeroStage);

            bool showMountStage = PanelUsesMountShowcaseStage(ThemeManager.ActivePanel);
            MountStage3D?.SetStageVisible(showMountStage);

            if (_quickDockWrapper != null && ThemeManager != null)
            {
                bool hideDock = !DevModeController.IsDevModeEnabled ||
                                ThemeManager.ActivePanel == ExclusivePanelId.LanguageSelection ||
                                ThemeManager.ActivePanel == ExclusivePanelId.Login ||
                                ThemeManager.ActivePanel == ExclusivePanelId.MainMenu ||
                                ThemeManager.ActivePanel == ExclusivePanelId.MountShowcase ||
                                ThemeManager.ActivePanel == ExclusivePanelId.HeroCreation ||
                                ThemeManager.ActivePanel == ExclusivePanelId.PrologueIntro ||
                                ThemeManager.ActivePanel == ExclusivePanelId.Settings ||
                                CutsceneVideoOverlayController.AnyPlaying ||
                                (MapLoading != null && MapLoading.IsTransitioning) ||
                                (_bootstrap != null && _bootstrap.ShouldSuppressPlanetaryWorldAndHud());
                _quickDockWrapper.style.display = hideDock ? DisplayStyle.None : DisplayStyle.Flex;
            }

            if (DevModeController.PollDevHotkeyToggle())
            {
                Feedback?.ShowToast(
                    DevModeController.IsDevModeEnabled
                        ? $"MODO DEV / ADM ATIVADO ({DevModeController.DevShortcutLabel})"
                        : "MODO DEV / ADM OCULTADO — Fluxo Limpo de Jogador",
                    CombatFeedbackStyle.AchievementToast,
                    2.6f);
            }

            // O Bestiário abre apenas pela UI/menu (sem atalho de teclado [B]). Esc é lido somente em GameplayShortcutRouter.Poll
            // para evitar fechar um painel e abrir as configurações no mesmo frame.
        }

        public void ToggleBestiaryCodex()
        {
            if (ThemeManager == null) return;
            if (ThemeManager.ActivePanel == ExclusivePanelId.BestiaryCodex)
            {
                ThemeManager.CloseAll();
            }
            else
            {
                BestiaryCodex?.BindDiscoveryState(_bootstrap?.Session?.Bestiary);
                ThemeManager.OpenExclusive(ExclusivePanelId.BestiaryCodex);
            }
        }

        public void OpenGlobalMarket(MarketCategory initialCategory = MarketCategory.All, int initialTab = 0)
        {
            if (GlobalMarket == null) return;
            GlobalMarket.SetSession(_bootstrap?.Session);
            GlobalMarket.OpenMarket(initialCategory, initialTab);
        }

        private void HandleBestiaryMonsterDiscovered(string speciesId, string monsterName)
        {
            BestiaryCodex?.RefreshAll();
            GalacticPanels?.RefreshStarMapPlanetPreview();
            Feedback?.ShowToast($"BESTIÁRIO REVELADO: {monsterName}!", CombatFeedbackStyle.AchievementToast, 2.4f);
        }

        private void OnCheckpointSavedHandler(CheckpointDiscNode disc, int saveVersion)
        {
            var session = _bootstrap?.Session;
            var lang = session != null ? session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
            int slot = session != null ? session.ActiveSaveSlot : 0;
            string label = slot >= 1
                ? PlanetDiscover.Core.LocalizationCatalog.T($"JOGO SALVO · Slot {slot}", $"GAME SAVED · Slot {slot}", lang)
                : PlanetDiscover.Core.LocalizationCatalog.T("JOGO SALVO · Checkpoint", "GAME SAVED · Checkpoint", lang);
            CheckpointBanner?.ShowBanner(label);
        }

        private void OnDestroy()
        {
            PlanetDiscover.Backend.VpsSaveSync.AnySyncCompleted -= HandleCloudSavesSynced;
            DevModeController.OnDevModeChanged -= HandleDevModeChanged;
            if (_bootstrap?.Session != null)
            {
                _bootstrap.Session.OnBestiaryMonsterDiscovered -= HandleBestiaryMonsterDiscovered;
                if (_bootstrap.Session.CheckpointVault != null)
                    _bootstrap.Session.CheckpointVault.OnCheckpointDiscSaved -= OnCheckpointSavedHandler;
            }
        }
    }
}
