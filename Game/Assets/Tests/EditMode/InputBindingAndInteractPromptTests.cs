using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation.Input;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Tests.EditMode
{
    public class InputBindingAndInteractPromptTests
    {
        [SetUp]
        public void SetUp()
        {
            GameInputBindings.UseStore(new MemoryInputBindingStore(), "test_acc");
        }

        [TearDown]
        public void TearDown()
        {
            GameInputBindings.UseStore(new MemoryInputBindingStore(), InputBindingMap.DefaultAccountId);
        }

        [Test]
        public void TeclaH_EReservadaParaDetonarMinas_EInventarioFicaNoI()
        {
            var map = new InputBindingMap();
            Assert.AreEqual(Key.I, map.GetKey(GameInputAction.Inventory));
            foreach (GameInputAction action in System.Enum.GetValues(typeof(GameInputAction)))
                Assert.AreNotEqual(Key.H, map.GetKey(action), "H é só da Detonação Remota de Minas: " + action);
            Assert.AreEqual("I", map.KeycapOf(GameInputAction.Inventory));

            var legado = new InputBindingMap();
            legado.LoadJson("{\"accountId\":\"legado\",\"keys\":{\"Inventory\":\"H\",\"Consumables\":\"H\"}}");
            Assert.AreEqual(Key.I, legado.GetKey(GameInputAction.Inventory));
            Assert.AreEqual(Key.F6, legado.GetKey(GameInputAction.Consumables));
        }

        [Test]
        public void Defaults_MatchTheRealGameKeys()
        {
            var map = new InputBindingMap();
            Assert.AreEqual(Key.W, map.GetKey(GameInputAction.MoveForward));
            Assert.AreEqual(Key.A, map.GetKey(GameInputAction.MoveLeft));
            Assert.AreEqual(Key.S, map.GetKey(GameInputAction.MoveBack));
            Assert.AreEqual(Key.D, map.GetKey(GameInputAction.MoveRight));
            Assert.AreEqual(Key.F, map.GetKey(GameInputAction.Interact));
            Assert.AreEqual(Key.Enter, map.GetKey(GameInputAction.Confirm));
            Assert.AreEqual(Key.Escape, map.GetKey(GameInputAction.Cancel));
            Assert.AreEqual(Key.Space, map.GetKey(GameInputAction.Attack));
            Assert.AreEqual(Key.Backquote, map.GetKey(GameInputAction.Jump));
            Assert.AreEqual(Key.Digit1, map.GetKey(GameInputAction.Skill1));
            Assert.AreEqual(Key.Digit2, map.GetKey(GameInputAction.Skill2));
            Assert.AreEqual(Key.Digit3, map.GetKey(GameInputAction.Skill3));
            Assert.AreEqual(Key.Digit4, map.GetKey(GameInputAction.Skill4));
            Assert.AreEqual(Key.R, map.GetKey(GameInputAction.Potion));
            Assert.AreEqual(Key.T, map.GetKey(GameInputAction.ManaPotion));
            Assert.AreEqual(Key.Q, map.GetKey(GameInputAction.CameraLeft));
            Assert.AreEqual(Key.E, map.GetKey(GameInputAction.CameraRight));
            Assert.AreEqual(Key.LeftShift, map.GetKey(GameInputAction.Sprint));
            Assert.AreEqual(Key.LeftAlt, map.GetKey(GameInputAction.SprintDodge));
            Assert.AreEqual(Key.LeftAlt, map.GetKey(GameInputAction.Walk));
            Assert.AreEqual(Key.I, map.GetKey(GameInputAction.Inventory));
            Assert.AreEqual(Key.C, map.GetKey(GameInputAction.CharacterSheet));
            Assert.AreEqual(Key.K, map.GetKey(GameInputAction.SkillTree));
            Assert.AreEqual(Key.P, map.GetKey(GameInputAction.Attributes));
            Assert.AreEqual(Key.O, map.GetKey(GameInputAction.Equipment));
            Assert.AreEqual(Key.F6, map.GetKey(GameInputAction.Consumables));
            Assert.AreEqual(Key.None, map.GetKey(GameInputAction.Bestiary));
            Assert.AreEqual("Clique", map.KeycapOf(GameInputAction.Bestiary));
            Assert.AreEqual(Key.J, map.GetKey(GameInputAction.Journal));
            Assert.AreEqual(Key.M, map.GetKey(GameInputAction.Map));
            Assert.AreEqual(Key.F5, map.GetKey(GameInputAction.QuickSave));

            var legadoBestiary = new InputBindingMap();
            legadoBestiary.LoadJson("{\"accountId\":\"legado_best\",\"keys\":{\"Bestiary\":\"B\"}}");
            Assert.AreEqual(Key.None, legadoBestiary.GetKey(GameInputAction.Bestiary));
            Assert.AreEqual("F", map.KeycapOf(GameInputAction.Interact));
            Assert.AreEqual("Espaço", map.KeycapOf(GameInputAction.Attack));
            Assert.AreEqual("'/~", map.KeycapOf(GameInputAction.Jump));
            Assert.AreEqual("Shift", map.KeycapOf(GameInputAction.Sprint));
            Assert.AreEqual("Alt", map.KeycapOf(GameInputAction.SprintDodge));
            Assert.AreEqual("Esc", map.KeycapOf(GameInputAction.Cancel));
        }

        [Test]
        public void Rebind_Interact_ToU_UpdatesKeycap()
        {
            // G já é "Combo da arma" na superfície (conflito legítimo). H = Itens, Y = PartyAI; U está livre.
            var map = new InputBindingMap();
            Assert.IsFalse(map.TryRebind(GameInputAction.Interact, Key.G, out var gConflict));
            Assert.AreEqual(GameInputAction.WeaponCombo, gConflict);
            Assert.IsTrue(map.TryRebind(GameInputAction.Interact, Key.U, out _));
            Assert.AreEqual(Key.U, map.GetKey(GameInputAction.Interact));
            Assert.AreEqual("U", map.KeycapOf(GameInputAction.Interact));
            Assert.AreEqual("[U] Abrir Baú", InputBindingMap.FormatInteractPrompt(map.KeycapOf(GameInputAction.Interact), "Abrir Baú"));
        }

        [Test]
        public void Rebind_Conflict_InSameContext_IsDetected_AndSwapWorks()
        {
            var map = new InputBindingMap();
            Assert.IsFalse(map.TryRebind(GameInputAction.Interact, Key.E, out var conflict), "E já é câmera direita no mesmo contexto de mundo.");
            Assert.AreEqual(GameInputAction.CameraRight, conflict);
            Assert.AreEqual(Key.F, map.GetKey(GameInputAction.Interact), "não aplica o rebind antes da confirmação");

            map.TakeAndGiveBack(GameInputAction.Interact, Key.E, conflict);
            Assert.AreEqual(Key.E, map.GetKey(GameInputAction.Interact));
            Assert.AreEqual(Key.F, map.GetKey(GameInputAction.CameraRight));
        }

        [Test]
        public void SameKey_InDisjointContexts_IsNotAConflict()
        {
            var map = new InputBindingMap();
            // X: Raízes da Gênese (combate) e Agachar (superfície) — contextos disjuntos não conflitam.
            Assert.IsFalse(InputBindingMap.ContextsOverlap(GameInputAction.GenesisRoots, GameInputAction.Crouch));
            Assert.IsTrue(map.TryRebind(GameInputAction.Crouch, Key.X, out _));
            Assert.AreEqual(Key.X, map.GetKey(GameInputAction.GenesisRoots));
            Assert.AreEqual(Key.X, map.GetKey(GameInputAction.Crouch));

            // Migração de contas salvas no layout anterior (Jump=Space com Attack=None ou Space) → devolve Auto-Ataque para Space e move Jump para Backquote ('/~).
            map.LoadJson("{\"keys\":{\"Attack\":\"None\",\"Jump\":\"Space\"}}");
            Assert.AreEqual(Key.Space, map.GetKey(GameInputAction.Attack));
            Assert.AreEqual(Key.Backquote, map.GetKey(GameInputAction.Jump));

            map.LoadJson("{\"keys\":{\"Attack\":\"Space\",\"Jump\":\"Space\"}}");
            Assert.AreEqual(Key.Space, map.GetKey(GameInputAction.Attack));
            Assert.AreEqual(Key.Backquote, map.GetKey(GameInputAction.Jump));
        }

        [Test]
        public void Persistence_IsPerAccount()
        {
            var store = new MemoryInputBindingStore();
            GameInputBindings.UseStore(store, "acc_a");
            Assert.IsTrue(GameInputBindings.TryRebind(GameInputAction.Interact, Key.U, out _));
            Assert.AreEqual(Key.U, GameInputBindings.GetKey(GameInputAction.Interact));

            GameInputBindings.LoadForAccount("acc_b");
            Assert.AreEqual(Key.F, GameInputBindings.GetKey(GameInputAction.Interact), "conta nova começa no padrão");

            GameInputBindings.LoadForAccount("acc_a");
            Assert.AreEqual(Key.U, GameInputBindings.GetKey(GameInputAction.Interact), "a conta A lembra o rebind");

            GameInputBindings.RestoreDefaultsAndSave();
            Assert.AreEqual(Key.F, GameInputBindings.GetKey(GameInputAction.Interact));
            GameInputBindings.LoadForAccount("acc_a");
            Assert.AreEqual(Key.F, GameInputBindings.GetKey(GameInputAction.Interact));
        }

        [Test]
        public void Prompt_ShowsConfiguredKey_AndHidesWhenGateIsFalse()
        {
            var map = new InputBindingMap();
            Assert.AreEqual("[F] Abrir Baú", WorldInteractPromptLogic.Format(map.KeycapOf(GameInputAction.Interact), WorldInteractPromptLogic.VerbForSocket("Socket_Chest_North")));
            map.TryRebind(GameInputAction.Interact, Key.U, out _);
            Assert.AreEqual("[U] Abrir Baú", WorldInteractPromptLogic.Format(map.KeycapOf(GameInputAction.Interact), "Abrir Baú"));
            Assert.AreEqual("Falar", WorldInteractPromptLogic.VerbForSocket("Socket_NPC_DwarfMerchant"));
            Assert.AreEqual("Ativar Checkpoint", WorldInteractPromptLogic.VerbForSocket("Socket_Checkpoint_Camp"));
            Assert.AreEqual("Descansar", WorldInteractPromptLogic.VerbForSocket("Socket_Camp_Hearth"));
            Assert.AreEqual("Entrar", WorldInteractPromptLogic.VerbForSocket("Socket_CaveEntrance_Arch"));
            Assert.IsTrue(WorldInteractPromptLogic.ShouldShow(hasTarget: true, canShowInteractPrompt: true));
            Assert.IsFalse(WorldInteractPromptLogic.ShouldShow(hasTarget: true, canShowInteractPrompt: false), "API CanShowInteractPrompt: baú aberto some o prompt");
            Assert.IsFalse(WorldInteractPromptLogic.ShouldShow(hasTarget: false, canShowInteractPrompt: true));
        }

        [Test]
        public void Catalog_CoversEveryEnumValue()
        {
            foreach (GameInputAction action in System.Enum.GetValues(typeof(GameInputAction)))
            {
                var info = InputBindingMap.InfoOf(action);
                Assert.AreEqual(action, info.Action, "faltou a ação no catálogo: " + action);
                Assert.IsFalse(string.IsNullOrEmpty(info.Label));
            }
        }

        [Test]
        public void LogoutThenChangeAccount_ReloadsBindingsForTheNewAccount()
        {
            var store = new MemoryInputBindingStore();
            GameInputBindings.UseStore(store, "acc_a");
            Assert.IsTrue(GameInputBindings.TryRebind(GameInputAction.Interact, Key.U, out _));
            Assert.AreEqual(Key.U, GameInputBindings.GetKey(GameInputAction.Interact));

            GameInputBindings.LoadForAccount(InputBindingMap.DefaultAccountId);
            Assert.AreEqual(InputBindingMap.DefaultAccountId, GameInputBindings.AccountId);
            Assert.AreEqual(Key.F, GameInputBindings.GetKey(GameInputAction.Interact),
                "logout / trocar conta recarrega a conta default (padrão)");

            GameInputBindings.LoadForAccount("acc_b");
            Assert.AreEqual(Key.F, GameInputBindings.GetKey(GameInputAction.Interact), "conta B começa no padrão");

            GameInputBindings.LoadForAccount("acc_a");
            Assert.AreEqual(Key.U, GameInputBindings.GetKey(GameInputAction.Interact),
                "a conta A preserva o rebind depois do logout");
        }

        [Test]
        public void LoadFromSaveSlot_DoesNotChangeAccountId_AndLoadForAccountKeepsBinds()
        {
            // GameSaveSnapshot não grava ActiveAccountId; DeserializeFromJson não troca a conta.
            // ContinueSavedJourney e SaveSlotsModalPanel chamam LoadForAccount após um load bem-sucedido
            // para garantir o serviço alinhado ao id da sessão (idempotente).
            var session = new GameSession();
            session.ActiveAccountId = "acc_slot";
            var store = new MemoryInputBindingStore();
            GameInputBindings.UseStore(store, session.ActiveAccountId);
            // U, não Y: Y é o padrão de PartyAI no mesmo contexto (feat/party-join c3aadf8).
            Assert.IsTrue(GameInputBindings.TryRebind(GameInputAction.Interact, Key.U, out _));

            string accountBefore = session.ActiveAccountId;
            GameInputBindings.LoadForAccount(session.ActiveAccountId);
            Assert.AreEqual(accountBefore, session.ActiveAccountId);
            Assert.AreEqual("acc_slot", GameInputBindings.AccountId);
            Assert.AreEqual(Key.U, GameInputBindings.GetKey(GameInputAction.Interact));
        }

        [Test]
        public void WorldInteractPromptModal_ParsesTitleAndChips_SelectsTheme_AndBuildsCustomModal()
        {
            // 1. Assets dedicados do modal personalizado de interação carregam de Resources
            Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.UIElements.StyleSheet>(PlanetDiscover.Presentation.UI.WorldInteractPromptView.StyleSheetResource),
                "WorldInteractPromptModal.uss precisa existir em Resources/UI/.");
            Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Texture2D>(PlanetDiscover.Presentation.UI.WorldInteractPromptView.FrameArtResource),
                "hud_frame_interact_prompt.png precisa existir em Resources/Textures/UI/Hud/.");

            // 2. Parser separa tecla, título limpo e chips estruturados (sem esticar uma única linha gigante!)
            PlanetDiscover.Presentation.UI.WorldInteractPromptView.ParsePromptText(
                "[F] Quarto do Capitão (Dormir · 100% HP/MP · Mundo dos Sonhos)",
                out string keycap, out string title, out string[] chips);
            Assert.AreEqual("F", keycap);
            Assert.AreEqual("Quarto do Capitão", title);
            Assert.AreEqual(3, chips.Length);
            Assert.AreEqual("Dormir", chips[0]);
            Assert.AreEqual("100% HP/MP", chips[1]);
            Assert.AreEqual("Mundo dos Sonhos", chips[2]);

            // 3. Paletas temáticas automáticas
            Assert.AreEqual("pd-wip-card--dream", PlanetDiscover.Presentation.UI.WorldInteractPromptView.ResolveThemeClass("[F] Quarto do Capitão (Dormir)"));
            Assert.AreEqual("pd-wip-card--rest", PlanetDiscover.Presentation.UI.WorldInteractPromptView.ResolveThemeClass("[F] Cozinha Cósmica"));
            Assert.AreEqual("pd-wip-card--loot", PlanetDiscover.Presentation.UI.WorldInteractPromptView.ResolveThemeClass("[F] Abrir Baú"));
            Assert.AreEqual("pd-wip-card--forge", PlanetDiscover.Presentation.UI.WorldInteractPromptView.ResolveThemeClass("[F] Anão Ferreiro"));
            Assert.AreEqual("pd-wip-card--portal", PlanetDiscover.Presentation.UI.WorldInteractPromptView.ResolveThemeClass("[F] Teletransporte Quântico"));

            // 4. Montagem do modal flutuante personalizado + descarte limpo
            var hostGo = new UnityEngine.GameObject("WorldInteractPromptTestHost");
            var camGo = new UnityEngine.GameObject("WorldInteractPromptTestCam");
            try
            {
                var cam = camGo.AddComponent<UnityEngine.Camera>();
                cam.transform.position = new UnityEngine.Vector3(0f, 2f, -6f);
                cam.transform.LookAt(UnityEngine.Vector3.zero);

                var view = new PlanetDiscover.Presentation.UI.WorldInteractPromptView();
                view.Ensure(hostGo.transform, null, () => { });
                Assert.IsTrue(view.HasCustomModalBuilt, "Modal personalizado AAA de interação [F] deve ser montado com moldura exclusiva.");

                view.Tick(cam, UnityEngine.Vector3.zero, "[F] Quarto do Capitão (Dormir · 100% HP/MP · Mundo dos Sonhos)", true, 0.25f);
                Assert.IsTrue(view.IsVisible);
                Assert.AreEqual("F", view.CurrentParsedKeycap);
                Assert.AreEqual("Quarto do Capitão", view.CurrentParsedTitle);
                Assert.AreEqual(3, view.CurrentParsedChipCount);

                view.Dispose();
                Assert.IsFalse(view.HasCustomModalBuilt);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }
    }
}
