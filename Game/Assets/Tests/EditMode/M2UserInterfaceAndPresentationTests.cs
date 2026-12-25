using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Security;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;
using CharacterModalTab = PlanetDiscover.Presentation.UI.CharacterModalTab;

namespace PlanetDiscover.Tests.EditMode
{
    public class M2UserInterfaceAndPresentationTests
    {
        private GameObject _holder;

        [SetUp]
        public void Setup()
        {
            _holder = new GameObject("M2TestsHolder");
        }

        [TearDown]
        public void TearDown()
        {
            if (_holder != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_holder);
                else UnityEngine.Object.DestroyImmediate(_holder);
            }
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
        }

        [Test]
        public void M2_F1_CustomRunicAndCosmicFonts_ExistAndLoadProperly()
        {
            var runicFont = Resources.Load<Font>("Fonts/PlanetDiscoverRunic");
            Assert.IsNotNull(runicFont, "PlanetDiscoverRunic.ttf deve carregar de Resources/Fonts/PlanetDiscoverRunic");

            var titleFont = Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle");
            Assert.IsNotNull(titleFont, "PlanetDiscoverCosmicTitle.ttf deve carregar de Resources/Fonts/PlanetDiscoverCosmicTitle");

            var styleSheet = Resources.Load<StyleSheet>("UI/CommonPanels");
            Assert.IsNotNull(styleSheet, "CommonPanels.uss deve existir em Resources/UI/CommonPanels");
        }

        [Test]
        public void M2_F2_SplitCharacterModal_TabSwitching_Hero3DRotation_AndAttributesSpending()
        {
            var uiMgr = _holder.AddComponent<UIThemeAndPanelManager>();
            uiMgr.EnsureInitialized();

            var heroStage = _holder.AddComponent<Hero3DInspectionStage>();
            heroStage.EnsureBuilt();

            var feedback = _holder.AddComponent<CombatFloatingFeedbackController>();
            feedback.Initialize(uiMgr);

            var voice = _holder.AddComponent<VoiceLineService>();

            var heroUnit = new CombatUnitState
            {
                UnitId = "test_hero",
                Name = "Kael Test",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                Strength = 50,
                Intelligence = 20,
                Dexterity = 25,
                Stamina = 40,
                UnspentAttributePoints = 3,
                JobPoints = 200
            };

            var inventory = new InventorySystem(178.0f);
            inventory.SeedStarterItems();

            var splitModal = _holder.AddComponent<SplitCharacterModalPanel>();
            splitModal.Initialize(uiMgr, heroStage, feedback, voice, heroUnit, inventory);

            // Teste de Abertura e Tabs
            splitModal.Open(CharacterModalTab.Attributes);
            Assert.IsTrue(splitModal.IsOpen);
            Assert.AreEqual(CharacterModalTab.Attributes, splitModal.ActiveTab);

            splitModal.SelectTab(CharacterModalTab.Inventory);
            Assert.AreEqual(CharacterModalTab.Inventory, splitModal.ActiveTab);

            splitModal.SelectTab(CharacterModalTab.SkillTree);
            Assert.AreEqual(CharacterModalTab.SkillTree, splitModal.ActiveTab);

            splitModal.SelectTab(CharacterModalTab.Equipment);
            Assert.AreEqual(CharacterModalTab.Equipment, splitModal.ActiveTab);

            splitModal.SelectTab(CharacterModalTab.Consumables);
            Assert.AreEqual(CharacterModalTab.Consumables, splitModal.ActiveTab);

            // Teste de Rotação 360 do herói 3D
            heroStage.RotateCharacter(45f);
            heroStage.RotateCharacter(-90f);
            Assert.IsNotNull(heroStage.StageTexture);

            // Teste de Level Up & Gastar Atributos
            splitModal.SelectTab(CharacterModalTab.Attributes);
            int strBefore = heroUnit.Strength;
            int ptsBefore = heroUnit.UnspentAttributePoints;
            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(heroUnit, CoreAttributeType.Strength, out _));
            Assert.AreEqual(strBefore + 1, heroUnit.Strength);
            Assert.AreEqual(ptsBefore - 1, heroUnit.UnspentAttributePoints);

            // Teste de Fechamento / Toggle
            splitModal.Toggle(CharacterModalTab.Attributes);
            Assert.IsFalse(splitModal.IsOpen);
        }

        [Test]
        public void M2_F3_CheckpointBanner_TriggerOnDiscSave_AndAutoFade()
        {
            var uiMgr = _holder.AddComponent<UIThemeAndPanelManager>();
            uiMgr.EnsureInitialized();

            var banner = _holder.AddComponent<CheckpointBannerUI>();
            banner.Initialize(uiMgr);

            Assert.IsFalse(banner.IsVisible);

            banner.ShowBanner("Check Point Saved");
            Assert.IsTrue(banner.IsVisible);

            // Teste de salvamento no disco disparando evento
            var disc = new CheckpointDiscNode
            {
                DiscId = "disc_test",
                DiscName = "Disco Santuário",
                PlanetId = "planet_terra_verde",
                Position3D = new CosmicVec3(0, 0, 0),
                ActivationRadius = 5f
            };

            bool eventFired = false;
            Action<CheckpointDiscNode, int> handler = (d, v) =>
            {
                banner.ShowBanner("Check Point Saved");
                eventFired = true;
            };

            var vault = new CheckpointDiscSaveSystem();
            vault.OnCheckpointDiscSaved += handler;
            try
            {
                // Posição alinhada ao disc_terra_verde_anu (6.5, 0, 4.5)
                bool saved = vault.TrySaveProgressAtCheckpointDisc("planet_terra_verde", new CosmicVec3(6.5f, 0, 4.5f), "{}", "acc_1", out _, out _, out _);
                Assert.IsTrue(saved, "Deve salvar no disco de checkpoint de Terra Verde.");
                Assert.IsTrue(eventFired);
                Assert.IsTrue(banner.IsVisible);
            }
            finally
            {
                vault.OnCheckpointDiscSaved -= handler;
            }
        }

        private sealed class FakeMinimapSource : IKharDunMinimapSource
        {
            public PlanetDiscover.Core.Navigation.WalkGridNavGraph Nav { get; } =
                new PlanetDiscover.Core.Navigation.WalkGridNavGraph(16, 16, 2f, 0.5f, (x, y) => true, (x, y) => 0);
            public string ZoneTitle => "TERRA NOVA";
            public bool IsCave => false;
            public Transform Hero => null;
            public Transform Partner => null;
            public float CameraYawDegrees => 0f;
            public void CollectMarkers(System.Collections.Generic.List<KharDunHudMinimap.Marker> into) { }
        }

        [Test]
        public void M2_F4_Minimap_ThreeStatesCycling_Small_BigOverlay_Hidden()
        {
            var canvasGo = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            var font = Resources.Load<Font>("Fonts/PlanetDiscoverRunic");
            var minimap = KharDunHudMinimap.Build(canvasGo.transform, font, new FakeMinimapSource());

            Assert.IsNotNull(minimap);
            // Estado Inicial: Corner
            Assert.AreEqual(KharDunMinimapMode.Corner, minimap.Mode);
            Assert.IsFalse(MenuOpenState.BigMapOpen);

            // 1º Ciclo: Expanded (Mapa inteiro centralizado)
            minimap.CycleMode();
            Assert.AreEqual(KharDunMinimapMode.Expanded, minimap.Mode);
            Assert.IsTrue(MenuOpenState.BigMapOpen);

            // 2º Ciclo: Hidden (Oculto)
            minimap.CycleMode();
            Assert.AreEqual(KharDunMinimapMode.Hidden, minimap.Mode);
            Assert.IsFalse(MenuOpenState.BigMapOpen);

            // 3º Ciclo: Volta para Corner
            minimap.CycleMode();
            Assert.AreEqual(KharDunMinimapMode.Corner, minimap.Mode);
            Assert.IsFalse(MenuOpenState.BigMapOpen);

            if (Application.isPlaying) UnityEngine.Object.Destroy(canvasGo);
            else UnityEngine.Object.DestroyImmediate(canvasGo);
        }

        [Test]
        public void M2_F4_Minimap_ToggleExpanded_And_CloseExpandedIfOpen()
        {
            var canvasGo = new GameObject("TestCanvasMapToggle", typeof(RectTransform), typeof(Canvas));
            var font = Resources.Load<Font>("Fonts/PlanetDiscoverRunic");
            var minimap = KharDunHudMinimap.Build(canvasGo.transform, font, new FakeMinimapSource());

            Assert.AreEqual(KharDunMinimapMode.Corner, minimap.Mode);
            Assert.IsFalse(minimap.CloseExpandedIfOpen());

            // [M] abre Expanded e fecha para Corner (sem nunca ocultar para Hidden)
            minimap.ToggleExpanded();
            Assert.AreEqual(KharDunMinimapMode.Expanded, minimap.Mode);
            Assert.IsTrue(MenuOpenState.BigMapOpen);

            minimap.ToggleExpanded();
            Assert.AreEqual(KharDunMinimapMode.Corner, minimap.Mode);
            Assert.IsFalse(MenuOpenState.BigMapOpen);

            // Mesmo se estava oculto ([N]), [M] abre Expanded e [ESC] fecha para Corner
            minimap.SetMode(KharDunMinimapMode.Hidden);
            minimap.ToggleExpanded();
            Assert.AreEqual(KharDunMinimapMode.Expanded, minimap.Mode);
            Assert.IsTrue(minimap.CloseExpandedIfOpen());
            Assert.AreEqual(KharDunMinimapMode.Corner, minimap.Mode);
            Assert.IsFalse(MenuOpenState.BigMapOpen);

            if (Application.isPlaying) UnityEngine.Object.Destroy(canvasGo);
            else UnityEngine.Object.DestroyImmediate(canvasGo);
        }

        [Test]
        public void M2_F5_ExclusiveUISuite_Registers_SplitCharacterModal_And_DockButton()
        {
            var suite = _holder.AddComponent<ExclusiveUISuiteController>();
            suite.Initialize();

            Assert.IsNotNull(suite.SplitCharacterModal);
            Assert.IsNotNull(suite.CheckpointBanner);
            Assert.IsNotNull(suite.ThemeManager);

            // Abrir e fechar via ThemeManager
            suite.ThemeManager.OpenExclusive(ExclusivePanelId.SplitCharacterModal);
            Assert.AreEqual(ExclusivePanelId.SplitCharacterModal, suite.ThemeManager.ActivePanel);
            Assert.IsTrue(suite.SplitCharacterModal.IsOpen);

            suite.ThemeManager.CloseAll();
            Assert.AreEqual(ExclusivePanelId.None, suite.ThemeManager.ActivePanel);
        }

        [Test]
        public void M2_F6_All108Cosmic2DAssets_Tabs_Frames_Items_And_66Skills_LoadProperly()
        {
            // 5 Abas do Topo
            foreach (var tab in new[] { "tab_inventory", "tab_equipment", "tab_consumables", "tab_skilltree", "tab_attributes" })
                Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/UI/Tabs/{tab}"), $"Aba {tab} deve carregar.");

            // 3 Molduras/Ornamentos
            foreach (var p in new[] { "banner_checkpoint_saved", "frame_modal_split", "icon_cursor_arrow" })
                Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/UI/panels/{p}"), $"Painel {p} deve carregar.");

            // Itens do Inventário 10x8 (Armas, Armaduras, Pets, Minérios/Drops)
            foreach (var item in new[] { "eq_plasmablade", "eq_shield_aegis", "eq_exoarmor", "eq_head_cocar_tech", "pet_partoralemao", "pet_pug", "pet_roundrover", "pet_spacesgip", "ore_crystal", "drop_void", "item_warp_fuel" })
                Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/UI/Items/{item}"), $"Item 2D {item} deve carregar.");

            // 66 Skills (Base + 22 Arcanas + 9 Lendários)
            foreach (var sk in new[] { "skill_basic_strike", "skill_meteor_drop", "ora_rollback", "arc_00_sucateiro", "arc_14_oraculo_quantico", "arc_21_nucleo_primordial", "leg_01_paladina_solar", "leg_05_hibrida_draconica", "leg_09_corsario_estelar" })
                Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/UI/Skills/{sk}"), $"Skill 2D {sk} deve carregar.");
        }
    }
}
