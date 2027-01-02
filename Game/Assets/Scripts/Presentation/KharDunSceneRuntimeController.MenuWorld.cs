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
            bool partyDialogueOpen = _party != null && _party.Dialogue != null && _party.Dialogue.IsOpen;
            bool joinModalOpen = _party != null && _party.JoinModal != null && _party.JoinModal.IsOpen;
            bool aiTutorialOpen = _party != null && _party.TutorialOverlay != null && _party.TutorialOverlay.IsOpen;
            bool aiPanelOpen = _party != null && _party.AiPanel != null && _party.AiPanel.IsOpen;
            bool balloonOpen = _balloonDialogue != null && _balloonDialogue.IsActive;
            bool hotbarPickerOpen = SkillHotbarPickerModal.IsOpen;
            bool autoRotationOpen = AutoAttackRotationModal.IsOpen;

            if (PartyUiInputGate.Has("dialogue") && !partyDialogueOpen) PartyUiInputGate.Set("dialogue", false);
            if (PartyUiInputGate.Has("join-modal") && !joinModalOpen) PartyUiInputGate.Set("join-modal", false);
            if (PartyUiInputGate.Has("ai-tutorial") && !aiTutorialOpen) PartyUiInputGate.Set("ai-tutorial", false);
            if (PartyUiInputGate.Has("ai-panel") && !aiPanelOpen) PartyUiInputGate.Set("ai-panel", false);
            if (PartyUiInputGate.Has("speech_dialogue") && !balloonOpen && !SpeechBalloonDialogueOverlay.AnyActive)
                PartyUiInputGate.Set("speech_dialogue", false);
            if (PartyUiInputGate.Has(SkillHotbarPickerModal.GateOwner) && !hotbarPickerOpen)
                PartyUiInputGate.Set(SkillHotbarPickerModal.GateOwner, false);
            if (PartyUiInputGate.Has(AutoAttackRotationModal.GateOwner) && !autoRotationOpen)
                PartyUiInputGate.Set(AutoAttackRotationModal.GateOwner, false);

            bool partyDialogue = PartyUiInputGate.Has("dialogue") && partyDialogueOpen;
            bool joinModal = PartyUiInputGate.Has("join-modal") && joinModalOpen;
            bool aiTutorial = PartyUiInputGate.Has("ai-tutorial") && aiTutorialOpen;
            bool partyAiPanel = (PartyUiInputGate.Has("ai-panel") && aiPanelOpen)
                                || (PartyUiInputGate.Has(SkillHotbarPickerModal.GateOwner) && hotbarPickerOpen)
                                || (PartyUiInputGate.Has(AutoAttackRotationModal.GateOwner) && autoRotationOpen);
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
                BalloonDialogue = balloonOpen,

                Shop = _dwarfShopPanel != null && _dwarfShopPanel.IsVisibleOrClosing,
                SaveSlots = _saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing,
                ChestLoot = _chestLootModal != null && _chestLootModal.IsVisibleOrClosing,
                CharacterSheet = gameplayUi != null && gameplayUi.IsGameplayMenuOpen(),
                Bestiary = false, // coberto por IsGameplayMenuOpen (ficha/bestiário/diário)
                Journal = false,

                Settings = gameplayUi != null && gameplayUi.IsSettingsOpen(),
                ShortcutsMenu = HudShortcutsMenu.IsAnyBlockingInput,
                PartyDialogue = partyDialogue,
                // Só bloqueia se o painel da IA, o seletor de hotbar ou a rotação de auto-ataque estiverem realmente abertos (nunca por dono órfão).
                PartyAiPanel = partyAiPanel
            };
        }

        /// <summary>Fecha loja, saves, loot do baú e painéis exclusivos (ficha, bestiário, diário, configurações).</summary>
        public void CloseGameplayMenus()
        {
            if (_dwarfShopPanel != null && _dwarfShopPanel.IsVisibleOrClosing) _dwarfShopPanel.Close();
            if (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing) _saveSlotsPanel.Close();
            if (_chestLootModal != null && _chestLootModal.IsVisibleOrClosing) _chestLootModal.Close();
            if (AutoAttackRotationModal.IsOpen) AutoAttackRotationModal.CloseCurrent();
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
