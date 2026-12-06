using System.IO;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>t536u: abrir loja/inventário/ficha/mapa/bestiário/baú NÃO pausa o mundo (estilo ARPG online).</summary>
    public sealed class MenuNoPauseTests
    {
        private float _timeScaleBefore;
        private const float Late = 100f;

        [SetUp]
        public void SetUp()
        {
            _timeScaleBefore = Time.timeScale;
            Time.timeScale = 1f;
            UIInputBlocker.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScaleBefore;
            UIInputBlocker.ResetForTests();
        }

        private static MenuWorldInputs[] GameplayMenus() => new[]
        {
            new MenuWorldInputs { Shop = true },
            new MenuWorldInputs { SaveSlots = true },
            new MenuWorldInputs { ChestLoot = true },
            new MenuWorldInputs { CharacterSheet = true },
            new MenuWorldInputs { Bestiary = true },
            new MenuWorldInputs { Journal = true },
            new MenuWorldInputs { Settings = true },
            new MenuWorldInputs { ShortcutsMenu = true },
            new MenuWorldInputs { PartyDialogue = true },
            new MenuWorldInputs { PartyAiPanel = true },
            new MenuWorldInputs { Shop = true, CharacterSheet = true, Journal = true },
        };

        [Test]
        public void OpeningShop_DoesNotTouchTimeScale_AndDoesNotFreezeWorld()
        {
            var st = MenuWorldRules.Evaluate(new MenuWorldInputs { Shop = true });
            UIInputBlocker.SetSoftMenuOpen("test-shop", st.SoftMenuOnly);

            Assert.AreEqual(1f, Time.timeScale, 1e-6f, "Abrir a loja não pode mexer no Time.timeScale.");
            Assert.IsTrue(st.AnyMenuOpen);
            Assert.IsFalse(st.FreezeWorld, "Loja aberta não congela o mundo.");
            Assert.IsTrue(UIInputBlocker.IsSoftMenuOpen);
        }

        [Test]
        public void AnyGameplayMenu_KeepsWorldTicking_AiCombatSpawnsStatus()
        {
            foreach (var m in GameplayMenus())
            {
                var st = MenuWorldRules.Evaluate(m);
                Assert.IsTrue(st.AnyMenuOpen);
                Assert.IsFalse(st.FreezeWorld);
                Assert.IsTrue(MenuWorldRules.ShouldTickWorld(st), "IA/combate/spawns/status seguem com menu aberto.");
            }
            Assert.IsTrue(MenuWorldRules.ShouldTickWorld(MenuWorldRules.Evaluate(default)), "Sem menu: mundo roda.");
        }

        [Test]
        public void WorldTickLoop_WithShopOpen_AdvancesEveryFrame()
        {
            // Mesmo laço do Update da cena: uma "IA" simulada só avança quando ShouldTickWorld.
            var st = MenuWorldRules.Evaluate(new MenuWorldInputs { Shop = true, CharacterSheet = true });
            int aiTicks = 0, frozenTicks = 0;
            var frozen = MenuWorldRules.Evaluate(new MenuWorldInputs { CutsceneVideo = true, Shop = true });
            for (int f = 0; f < 120; f++)
            {
                if (MenuWorldRules.ShouldTickWorld(st)) aiTicks++;
                if (MenuWorldRules.ShouldTickWorld(frozen)) frozenTicks++;
            }
            Assert.AreEqual(120, aiTicks);
            Assert.AreEqual(0, frozenTicks);
        }

        [Test]
        public void DocumentedExceptions_StillFreezeTheWorld()
        {
            var cases = new[]
            {
                new MenuWorldInputs { CutsceneVideo = true },
                new MenuWorldInputs { SlowMoDilemma = true },
                new MenuWorldInputs { MapLoading = true },
                new MenuWorldInputs { KnightIntro = true },
                new MenuWorldInputs { PillarPuzzle = true },
                new MenuWorldInputs { TutorialConfirm = true },
                new MenuWorldInputs { PartyJoinModal = true },
                new MenuWorldInputs { PartyAiTutorial = true },
                new MenuWorldInputs { BalloonDialogue = true },
            };
            foreach (var c in cases)
            {
                var st = MenuWorldRules.Evaluate(c);
                Assert.IsTrue(st.FreezeWorld);
                Assert.IsTrue(st.LockAllInput);
                Assert.IsFalse(MenuWorldRules.ShouldTickWorld(st));
            }
        }

        [Test]
        public void SoftMenuOnly_KeepsSkillKeys_ButBlocksPointerAndConfirm()
        {
            var g = new UIInputGateState();
            g.SetSoft("shop", true, 10, Late, false);
            Assert.IsFalse(g.IsModalOpen);
            Assert.IsTrue(g.IsSoftMenuOpen);
            Assert.IsFalse(g.AreGameplayKeysBlocked(11, Late), "Hotbar/Espaço seguem valendo com a loja aberta.");
            Assert.IsTrue(g.AreConfirmKeysBlocked(11, Late), "Enter/F são do menu.");
            Assert.IsTrue(g.IsWorldPointerBlocked(12, Late, true, true, overUi: false), "Clique com menu aberto não vira andar/atacar.");
        }

        [Test]
        public void HardModal_StillBlocksEverything_AndSoftCloseSwallowsPointerBriefly()
        {
            var g = new UIInputGateState();
            g.Open("dialogue");
            Assert.IsTrue(g.AreGameplayKeysBlocked(1, Late));
            g.Close("dialogue", 2, Late, false);

            g.SetSoft("shop", true, 20, Late, false);
            g.SetSoft("shop", false, 21, Late, pointerHeld: true);
            Assert.IsFalse(g.IsSoftMenuOpen);
            Assert.IsTrue(g.IsWorldPointerBlocked(22, Late, false, true, false), "O clique que fechou o menu não vira andar.");
        }

        [Test]
        public void SoftGate_StaticApi_IsIdempotentAndResets()
        {
            UIInputBlocker.SetSoftMenuOpen("a", true);
            UIInputBlocker.SetSoftMenuOpen("a", true);
            Assert.IsTrue(UIInputBlocker.IsSoftMenuOpen);
            UIInputBlocker.SetSoftMenuOpen("a", false);
            Assert.IsFalse(UIInputBlocker.IsSoftMenuOpen);
            UIInputBlocker.SetSoftMenuOpen("b", true);
            UIInputBlocker.ResetForTests();
            Assert.IsFalse(UIInputBlocker.IsSoftMenuOpen);
        }

        [Test]
        public void SettingsAndDialogue_KeepWorldRunning_ButLockAllInput()
        {
            foreach (var m in new[] { new MenuWorldInputs { Settings = true }, new MenuWorldInputs { PartyDialogue = true } })
            {
                var st = MenuWorldRules.Evaluate(m);
                Assert.IsFalse(st.FreezeWorld);
                Assert.IsTrue(st.LockAllInput, "Rebind/diálogo não deixa tecla de jogo passar.");
                Assert.IsFalse(st.SoftMenuOnly);
            }
        }

        [Test]
        public void HeroDown_ClosesRunningMenus_ButNotFrozenCinematics()
        {
            var shop = MenuWorldRules.Evaluate(new MenuWorldInputs { Shop = true });
            Assert.IsTrue(MenuWorldRules.ShouldCloseMenusOnHeroDown(true, shop));
            Assert.IsFalse(MenuWorldRules.ShouldCloseMenusOnHeroDown(false, shop));
            Assert.IsFalse(MenuWorldRules.ShouldCloseMenusOnHeroDown(true, MenuWorldRules.Evaluate(default)));
            Assert.IsFalse(MenuWorldRules.ShouldCloseMenusOnHeroDown(true, MenuWorldRules.Evaluate(new MenuWorldInputs { CutsceneVideo = true })));
        }

        [Test]
        public void HeroManualInput_IsIgnoredWithAnyMenuOpen()
        {
            Assert.IsTrue(MenuWorldRules.ShouldIgnoreManualHeroInput(MenuWorldRules.Evaluate(new MenuWorldInputs { Shop = true })));
            Assert.IsFalse(MenuWorldRules.ShouldIgnoreManualHeroInput(MenuWorldRules.Evaluate(default)));
        }

        // ---- Contratos de código: ninguém além da Pausa Tática [Z] zera o timeScale; o Update da cena roda o Tick ----

        private static string Src(string rel)
        {
            string path = Path.Combine(Application.dataPath, "Scripts", "Presentation", rel);
            Assert.IsTrue(File.Exists(path), path);
            return File.ReadAllText(path);
        }

        [Test]
        public void OnlyTacticalPause_SetsTimeScaleToZero()
        {
            foreach (var f in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(f);
                bool zeroes = text.Contains("Time.timeScale = 0f;") || text.Contains("Time.timeScale = 0;");
                if (!zeroes) continue;
                Assert.IsTrue(f.EndsWith("KharDunWorldCombatController.GenesisBoss.cs"),
                    $"{Path.GetFileName(f)} zera o Time.timeScale: só a Pausa Tática [Z] explícita pode pausar o mundo.");
            }
            StringAssert.Contains("Time.timeScale = 0f;", Src("KharDunWorldCombatController.GenesisBoss.cs"), "Pausa Tática [Z] continua pausando.");
        }

        [Test]
        public void ScenesUpdate_TicksWorldCombat_WhenOnlyMenusAreOpen()
        {
            string src = Src("KharDunSceneRuntimeController.cs");
            int gate = src.IndexOf("MenuWorldRules.ShouldTickWorld(menuWorld)", System.StringComparison.Ordinal);
            int tick = src.IndexOf("_worldCombat?.Tick(dt);", System.StringComparison.Ordinal);
            Assert.Greater(gate, 0, "Update precisa decidir por MenuWorldRules, não por 'qualquer modal'.");
            Assert.Greater(tick, gate, "O Tick de combate/IA vem depois do portão e não é pulado por menus.");
            StringAssert.DoesNotContain("modalBlocking", src, "O retorno antecipado por 'qualquer modal' foi removido.");
            StringAssert.Contains("IsWorldFrozenByUi", Src("Party/PartyCompanionDirector.cs"), "Parceiro só congela nas exceções.");
        }

        [Test]
        public void Space_NeverActivatesFocusedButton_AndStillAttacksWithMenuOpen()
        {
            Assert.IsFalse(UiSubmitKeyRules.DoesSpaceActivateFocusedButton(menuOpen: true, buttonFocused: true));
            Assert.IsFalse(UiSubmitKeyRules.DoesSpaceActivateFocusedButton(menuOpen: false, buttonFocused: true));
            Assert.IsTrue(UiSubmitKeyRules.DoesSpaceAttackWhileMenuOpen(menuOpen: true, buttonFocused: true, textFieldFocused: false),
                "Com menu aberto e botão focado, Espaço ataca — e não ativa o botão.");
            Assert.IsFalse(UiSubmitKeyRules.DoesSpaceAttackWhileMenuOpen(menuOpen: true, buttonFocused: true, textFieldFocused: true),
                "Digitando no campo de busca, Espaço não ataca.");
            Assert.IsFalse(UiSubmitKeyRules.IsKeyboardUiSubmit(Key.Space));
            Assert.IsTrue(UiSubmitKeyRules.IsKeyboardUiSubmit(Key.Enter));
            Assert.IsTrue(UiSubmitKeyRules.IsKeyboardUiSubmit(Key.NumpadEnter));
        }

        [Test]
        public void DefaultSubmitUsageBinding_IsTreatedAsSpaceSubmit_GamepadIsNot()
        {
            Assert.IsTrue(UiSubmitKeyRules.IsSpaceSubmitBindingPath("*/{Submit}"));
            Assert.IsTrue(UiSubmitKeyRules.IsSpaceSubmitBindingPath("<Keyboard>/space"));
            Assert.IsTrue(UiSubmitKeyRules.IsSpaceSubmitBindingPath("<Keyboard>/{Submit}"));
            Assert.IsFalse(UiSubmitKeyRules.IsSpaceSubmitBindingPath("<Keyboard>/enter"));
            Assert.IsFalse(UiSubmitKeyRules.IsSpaceSubmitBindingPath("<Keyboard>/numpadEnter"));
            Assert.IsFalse(UiSubmitKeyRules.IsSpaceSubmitBindingPath("<Gamepad>/buttonSouth"));
            Assert.IsFalse(UiSubmitKeyRules.IsSpaceSubmitBindingPath("<Gamepad>/{Submit}"));
            Assert.IsTrue(UiSubmitKeyRules.SubmitBindingsExcludeSpaceAndIncludeEnter(new[]
            {
                "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth"
            }));
            Assert.IsFalse(UiSubmitKeyRules.SubmitBindingsExcludeSpaceAndIncludeEnter(new[] { "*/{Submit}" }));
            Assert.IsFalse(UiSubmitKeyRules.SubmitBindingsExcludeSpaceAndIncludeEnter(new[] { "<Keyboard>/space", "<Keyboard>/enter" }));
        }

        [Test]
        public void EventSystem_SubmitAction_ExcludesSpace_IncludesEnter()
        {
            bool existedBefore = UguiEventSystemBootstrap.CountAll() > 0;
            GameObject created = null;
            try
            {
                var go = UguiEventSystemBootstrap.Ensure();
                if (!existedBefore) created = go;
                var module = go.GetComponent<InputSystemUIInputModule>();
                Assert.IsNotNull(module);
                var paths = UiSubmitKeyRules.GetSubmitBindingPaths(module);
                Assert.IsTrue(UiSubmitKeyRules.SubmitBindingsExcludeSpaceAndIncludeEnter(paths),
                    "Submit após Ensure não pode incluir Espaço nem */{Submit}. Paths: " + string.Join(", ", paths));
                // Segunda chamada continua idempotente
                UguiEventSystemBootstrap.Ensure();
                paths = UiSubmitKeyRules.GetSubmitBindingPaths(go.GetComponent<InputSystemUIInputModule>());
                Assert.IsTrue(UiSubmitKeyRules.SubmitBindingsExcludeSpaceAndIncludeEnter(paths));
            }
            finally
            {
                if (created != null) Object.DestroyImmediate(created);
            }
        }

        [Test]
        public void CharacterSheet_SkillLevelUp_DoesNotCloseOnSpace()
        {
            string src = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.cs"));
            int i = src.IndexOf("IsSkillLevelUpModalOpen", System.StringComparison.Ordinal);
            Assert.Greater(i, 0);
            int j = src.IndexOf("IsProfessionUnlockPopupOpen", i, System.StringComparison.Ordinal);
            Assert.Greater(j, i);
            string block = src.Substring(i, j - i);
            StringAssert.DoesNotContain("spaceKey", block, "Espaço não fecha o popup de skill (senão ativa UI e ataca).");
            StringAssert.Contains("enterKey", block, "Enter continua confirmando o popup.");
        }
    }
}
