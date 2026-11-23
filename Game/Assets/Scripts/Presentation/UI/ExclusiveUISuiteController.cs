using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Security;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Coordenador central da suíte de 14 Painéis Exclusivos em Unity 6 UI Toolkit (USS/CSS)
    /// + Palco 3D Real no Pedestal + Motor FFXI RT + Micro-UX de Feedback AAA.
    /// </summary>
    public sealed class ExclusiveUISuiteController : MonoBehaviour
    {
        public UIThemeAndPanelManager ThemeManager { get; private set; }
        public LoginAndMainMenuPanel LoginAndMenu { get; private set; }
        public RpgPreBattlePanels PreBattle { get; private set; }
        public FFXICombatAndAdminPanels CombatPanels { get; private set; }
        public GalacticAndOnlinePanels GalacticPanels { get; private set; }
        public SplitCharacterModalPanel SplitCharacterModal { get; private set; }
        public CheckpointBannerUI CheckpointBanner { get; private set; }
        public Hero3DInspectionStage HeroStage3D { get; private set; }
        public CombatFloatingFeedbackController Feedback { get; private set; }
        public VoiceLineService VoiceService { get; private set; }
        public RealTimeTacticalCombatEngine FFXIEngine { get; private set; }
        public CosmicWorld3DPlatformController CosmicPlatform3D { get; private set; }

        private GameBootstrapController _bootstrap;
        private float _uiRefreshTimer;
        private VisualElement _class3DSwitcherDrawer;
        public int RegisteredClassSwitcherButtonCount { get; private set; }

        public void Initialize(GameBootstrapController bootstrap = null)
        {
            _bootstrap = bootstrap;

            ThemeManager = gameObject.AddComponent<UIThemeAndPanelManager>();
            ThemeManager.EnsureInitialized();

            Feedback = gameObject.AddComponent<CombatFloatingFeedbackController>();
            Feedback.Initialize(ThemeManager);

            HeroStage3D = gameObject.AddComponent<Hero3DInspectionStage>();
            HeroStage3D.EnsureBuilt();

            CosmicPlatform3D = gameObject.AddComponent<CosmicWorld3DPlatformController>();
            CosmicPlatform3D.Initialize(null, Feedback);

            VoiceService = gameObject.AddComponent<VoiceLineService>();
            FFXIEngine = BuildStarterFFXICombatEngine();

            LoginAndMenu = gameObject.AddComponent<LoginAndMainMenuPanel>();
            LoginAndMenu.Initialize(ThemeManager);

            PreBattle = gameObject.AddComponent<RpgPreBattlePanels>();
            PreBattle.Initialize(ThemeManager, null, null, HeroStage3D, Feedback);
            if (_bootstrap != null && _bootstrap.Session != null)
            {
                PreBattle.BindPartyGroup(_bootstrap.Session.Party, () => _bootstrap.OnPartyCompositionChanged());
            }

            CombatPanels = gameObject.AddComponent<FFXICombatAndAdminPanels>();
            CombatPanels.Initialize(ThemeManager, FFXIEngine);

            GalacticPanels = gameObject.AddComponent<GalacticAndOnlinePanels>();
            GalacticPanels.Initialize(ThemeManager, VoiceService);

            SplitCharacterModal = gameObject.AddComponent<SplitCharacterModalPanel>();
            var starterHero = _bootstrap?.Session?.PlayerSquad?.Count > 0 ? _bootstrap.Session.PlayerSquad[0] : null;
            var starterInv = _bootstrap?.Session?.Inventory;
            SplitCharacterModal.Initialize(ThemeManager, HeroStage3D, Feedback, VoiceService, starterHero, starterInv);

            CheckpointBanner = gameObject.AddComponent<CheckpointBannerUI>();
            CheckpointBanner.Initialize(ThemeManager);
            if (_bootstrap?.Session?.CheckpointVault != null)
                _bootstrap.Session.CheckpointVault.OnCheckpointDiscSaved += OnCheckpointSavedHandler;

            BuildQuickLauncherDock();
            WirePanelCallbacks();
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
            var dock = new VisualElement();
            dock.style.position = Position.Absolute;
            dock.style.left = 14;
            dock.style.top = 82;
            dock.style.flexDirection = FlexDirection.Row;
            dock.style.flexWrap = Wrap.Wrap;

            AddDockButton(dock, "LOGIN", ExclusivePanelId.Login);
            AddDockButton(dock, "GRUPO & TRUSTS", ExclusivePanelId.PartyAndTrusts);
            AddDockButton(dock, "CLASSES 1-100 & DIVINDADES", ExclusivePanelId.ClassesAndDeities);
            AddDockButton(dock, "HERÓI 3D & ARMAS TIER 1-5", ExclusivePanelId.EquipmentAndGearSwap);
            AddDockButton(dock, "COMBATE FFXI", ExclusivePanelId.FFXICombatHUD);
            AddDockButton(dock, "ADM COMBATE", ExclusivePanelId.CombatAdmin);
            AddDockButton(dock, "HANGAR", ExclusivePanelId.HangarFleet);
            AddDockButton(dock, "MAPA ESTELAR", ExclusivePanelId.StarMapTrade);
            AddDockButton(dock, "DIÁLOGO VOZ", ExclusivePanelId.StoryDialogue);
            AddDockButton(dock, "PVP ONLINE", ExclusivePanelId.PvPArena);
            AddDockButton(dock, "FICHA / INV 10x8 / SKILLS", ExclusivePanelId.SplitCharacterModal);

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
            }) { text = "VITÓRIA (4 PILARES)" };
            vicBtn.AddToClassList("pd-btn-secondary");
            vicBtn.style.height = 28;
            vicBtn.style.fontSize = 11;
            vicBtn.style.marginRight = 4;
            dock.Add(vicBtn);

            // Botão Dourado para abrir o Seletor Instantâneo de TODAS as Classes & Heróis 3D andando no mapa!
            var class3DBtn = new Button(ToggleLive3DCharacterClassSwitcher)
            {
                text = "🎭 TROCAR PERSONAGEM 3D / CLASSES (34)"
            };
            class3DBtn.AddToClassList("pd-btn-gold");
            class3DBtn.style.height = 28;
            class3DBtn.style.fontSize = 11;
            class3DBtn.style.marginRight = 4;
            dock.Add(class3DBtn);

            // Botão de 1 Clique para entrar direto no Cenário Branco de Testes (Colinas em Cubo + 3 Monstros + Party 1–5)!
            var whiteboxBtn = new Button(() =>
            {
                ThemeManager.CloseAll();
                _bootstrap?.EnterWhiteboxCombatTestArena();
            })
            {
                text = "🧪 ARENA BRANCA (TESTE · 3 MONSTROS)"
            };
            whiteboxBtn.AddToClassList("pd-btn-gold");
            whiteboxBtn.style.height = 28;
            whiteboxBtn.style.fontSize = 11;
            whiteboxBtn.style.marginRight = 4;
            dock.Add(whiteboxBtn);

            ThemeManager.Root.Add(dock);
            BuildLive3DCharacterClassSwitcherDrawer();
        }

        public void ToggleLive3DCharacterClassSwitcher()
        {
            if (_class3DSwitcherDrawer == null) return;
            bool isHidden = _class3DSwitcherDrawer.style.display == DisplayStyle.None;
            _class3DSwitcherDrawer.style.display = isHidden ? DisplayStyle.Flex : DisplayStyle.None;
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

            var closeBtn = new Button(() => _class3DSwitcherDrawer.style.display = DisplayStyle.None) { text = "✕" };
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
                HeroStage3D.SpawnOrRefreshHeroModel(motionProfile.ModelResourcePath, "Weapons/void_greatsword");
            }

            // Fecha qualquer painel fullscreen para deixar o mapa 3D livre para caminhar
            ThemeManager?.CloseAll();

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

        private void AddDockButton(VisualElement dock, string label, ExclusivePanelId id)
        {
            var btn = new Button(() =>
            {
                if (id == ExclusivePanelId.EquipmentAndGearSwap)
                    HeroStage3D?.RenderSingleFrame();
                ThemeManager.ToggleExclusive(id);
                CombatPanels?.RefreshLiveCombatData();
            }) { text = label };
            btn.AddToClassList("pd-btn-secondary");
            btn.style.height = 28;
            btn.style.fontSize = 11;
            btn.style.marginRight = 4;
            dock.Add(btn);
        }

        private void WirePanelCallbacks()
        {
            LoginAndMenu.OnEnterWhiteboxTestArenaClicked += () =>
            {
                ThemeManager.CloseAll();
                _bootstrap?.EnterWhiteboxCombatTestArena();
            };
            LoginAndMenu.OnOpenPvPClicked += () => ThemeManager.OpenExclusive(ExclusivePanelId.PvPArena);
            GalacticPanels.OnTravelPlanetRequested += pid => _bootstrap?.SelectPlanetOnMap(pid);
            GalacticPanels.OnPvPMatchmakeRequested += code => _bootstrap?.StartPvPOnline(code);
        }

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

            if (ThemeManager.ActivePanel == ExclusivePanelId.EquipmentAndGearSwap || ThemeManager.ActivePanel == ExclusivePanelId.SplitCharacterModal)
            {
                HeroStage3D?.RenderSingleFrame();
            }

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && ThemeManager.ActivePanel != ExclusivePanelId.None)
            {
                ThemeManager.CloseAll();
            }
        }

        private void OnCheckpointSavedHandler(CheckpointDiscNode disc, int saveVersion)
        {
            CheckpointBanner?.ShowBanner("Check Point Saved");
        }

        private void OnDestroy()
        {
            if (_bootstrap?.Session?.CheckpointVault != null)
                _bootstrap.Session.CheckpointVault.OnCheckpointDiscSaved -= OnCheckpointSavedHandler;
        }
    }
}
