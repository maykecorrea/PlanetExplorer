using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.World;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Menus NÃO pausam o mundo (t536u, estilo ARPG online). Aqui só a leitura do estado de UI e o fechamento
    /// dos menus; a regra pura está em <see cref="MenuWorldRules"/>. Veja Game/Docs/NO_PAUSE_MENUS.md.
    /// </summary>
    public sealed partial class KharDunSceneRuntimeController
    {
        private const string SoftMenuGateOwner = "khardun-scene-soft-menus";
        private bool _menuWorldWasFrozen;

        /// <summary>Estado de UI desta frame (ver <see cref="MenuWorldRules.Evaluate"/>).</summary>
        public MenuWorldState MenuWorld { get; private set; }

        /// <summary>O mundo está congelado por uma exceção (cutscene/loading/tutorial/evento roteirizado)?</summary>
        public bool IsWorldFrozenByUi => MenuWorld.FreezeWorld;

        private MenuWorldInputs ReadMenuWorldInputs(bool tutorialConfirm)
        {
            var gameplayUi = GetComponent<GameplayUiRuntime>();
            bool partyDialogue = PartyUiInputGate.Has("dialogue");
            bool joinModal = PartyUiInputGate.Has("join-modal");
            bool aiTutorial = PartyUiInputGate.Has("ai-tutorial");
            return new MenuWorldInputs
            {
                CutsceneVideo = CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying,
                SlowMoDilemma = SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.IsActive,
                MapLoading = MapTransitionLoadingController.IsAnyTransitioning,
                KnightIntro = _knightIntro != null && _knightIntro.IsBlockingInput,
                PillarPuzzle = _pillarPuzzle != null && _pillarPuzzle.IsBlockingInput,
                TutorialConfirm = tutorialConfirm,
                PartyJoinModal = joinModal,
                PartyAiTutorial = aiTutorial,
                BalloonDialogue = _balloonDialogue != null && _balloonDialogue.IsActive,

                Shop = _dwarfShopPanel != null && _dwarfShopPanel.IsVisibleOrClosing,
                SaveSlots = _saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing,
                ChestLoot = _chestLootModal != null && _chestLootModal.IsVisibleOrClosing,
                CharacterSheet = gameplayUi != null && gameplayUi.IsGameplayMenuOpen(),
                Bestiary = false, // coberto por IsGameplayMenuOpen (ficha/bestiário/diário)
                Journal = false,

                Settings = gameplayUi != null && gameplayUi.IsSettingsOpen(),
                ShortcutsMenu = HudShortcutsMenu.IsAnyBlockingInput,
                PartyDialogue = partyDialogue,
                // Qualquer outro dono do portão da party (painel da IA do parceiro…) trava o input, mas não o mundo.
                PartyAiPanel = PartyUiInputGate.IsBlocking && !partyDialogue && !joinModal && !aiTutorial
            };
        }

        /// <summary>Fecha loja, saves, loot do baú e painéis exclusivos (ficha, bestiário, diário, configurações).</summary>
        public void CloseGameplayMenus()
        {
            if (_dwarfShopPanel != null && _dwarfShopPanel.IsVisibleOrClosing) _dwarfShopPanel.Close();
            if (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing) _saveSlotsPanel.Close();
            if (_chestLootModal != null && _chestLootModal.IsVisibleOrClosing) _chestLootModal.Close();
            var gameplayUi = GetComponent<GameplayUiRuntime>();
            if (gameplayUi != null) gameplayUi.CloseAllExclusivePanels();
        }

        /// <summary>
        /// Avalia a UI deste frame, liga os portões de input e fecha menus quando preciso (herói caído; cutscene que começa).
        /// Devolve o estado final.
        /// </summary>
        private MenuWorldState UpdateMenuWorldGate(bool tutorialConfirm)
        {
            var state = MenuWorldRules.Evaluate(ReadMenuWorldInputs(tutorialConfirm));

            bool heroDown = _worldCombat != null && _worldCombat.IsHeroDown;
            bool freezeStarted = state.FreezeWorld && !_menuWorldWasFrozen;
            if (MenuWorldRules.ShouldCloseMenusOnHeroDown(heroDown, state) || (freezeStarted && state.AnyMenuOpen))
            {
                // Herói caído não compra poção; cutscene que começa não fica com a loja por baixo.
                CloseGameplayMenus();
            }
            _menuWorldWasFrozen = state.FreezeWorld;

            // Modal "duro" (trava todo input) e portão "mole" (só ponteiro/confirmar; skills seguem valendo).
            UIInputBlocker.SetModalOpen(ModalGateOwner, state.LockAllInput);
            UIInputBlocker.SetSoftMenuOpen(SoftMenuGateOwner, state.SoftMenuOnly);
            MenuWorld = state;
            return state;
        }
    }
}
