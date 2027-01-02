using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Um único lugar para atalhos de interface (abas da ficha, missões, mapa, salvar, configurações).
    /// GameBootstrap, Khar-Dûn e a Nave-Mãe chamam <see cref="Poll"/> — nada de tecla hardcoded
    /// nem dois listeners no mesmo frame. O Bestiário abre apenas pela UI/menu (sem atalho de teclado [B]).
    /// </summary>
    public static class GameplayShortcutRouter
    {
        public static readonly GameInputAction[] CharacterTabActions =
        {
            GameInputAction.Inventory,
            GameInputAction.Equipment,
            GameInputAction.Consumables,
            GameInputAction.SkillTree,
            GameInputAction.CharacterSheet,
            GameInputAction.Attributes
        };

        /// <summary>Pressionar de novo a tecla da aba já aberta fecha a barra. Trocar de tecla só troca a aba.</summary>
        public static bool ClosesOnSameTab(bool isOpen, UI.CharacterModalTab active, UI.CharacterModalTab requested)
        {
            return isOpen && active == requested;
        }

        public static bool TryMapToCharacterTab(GameInputAction action, out UI.CharacterModalTab tab)
        {
            switch (action)
            {
                case GameInputAction.Inventory:
                    tab = UI.CharacterModalTab.Inventory;
                    return true;
                case GameInputAction.Equipment:
                    tab = UI.CharacterModalTab.Equipment;
                    return true;
                case GameInputAction.Consumables:
                    tab = UI.CharacterModalTab.Consumables;
                    return true;
                case GameInputAction.SkillTree:
                    tab = UI.CharacterModalTab.SkillTree;
                    return true;
                case GameInputAction.CharacterSheet:
                case GameInputAction.Attributes:
                    tab = UI.CharacterModalTab.Attributes;
                    return true;
                default:
                    tab = default;
                    return false;
            }
        }

        /// <summary>
        /// Ações que o menu Atalhos pode disparar com um clique (abrir painel). O resto só mostra a ajuda,
        /// para não gastar poção, atacar ou andar sem querer.
        /// </summary>
        public static bool IsSafeToInvokeFromMenu(GameInputAction action)
        {
            switch (action)
            {
                case GameInputAction.Inventory:
                case GameInputAction.Equipment:
                case GameInputAction.Consumables:
                case GameInputAction.SkillTree:
                case GameInputAction.CharacterSheet:
                case GameInputAction.Attributes:
                case GameInputAction.Bestiary:
                case GameInputAction.Journal:
                case GameInputAction.Map:
                case GameInputAction.Minimap:
                case GameInputAction.QuickSave:
                case GameInputAction.Cancel:
                case GameInputAction.PartyAI:
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryInvokeSafe(GameplayShortcutHost host, GameInputAction action)
        {
            if (host == null || !IsSafeToInvokeFromMenu(action)) return false;
            if (TryMapToCharacterTab(action, out var tab))
            {
                host.ToggleCharacterTab?.Invoke(tab);
                return true;
            }
            switch (action)
            {
                case GameInputAction.Bestiary:
                    host.ToggleBestiary?.Invoke();
                    return true;
                case GameInputAction.Journal:
                    host.ToggleJournal?.Invoke();
                    return true;
                case GameInputAction.Map:
                    host.ToggleMap?.Invoke();
                    return true;
                case GameInputAction.Minimap:
                    host.CycleMinimap?.Invoke();
                    return true;
                case GameInputAction.QuickSave:
                    host.QuickSave?.Invoke();
                    return true;
                case GameInputAction.Cancel:
                    host.OpenSettings?.Invoke();
                    return true;
                case GameInputAction.PartyAI:
                    if (host.TogglePartyAi == null) return false;
                    host.TogglePartyAi();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Último host passado a <see cref="Poll"/> (a cena ativa). Usado por cliques do HUD, ex.: cartão do herói.</summary>
        public static GameplayShortcutHost LastPolledHost { get; private set; }

        /// <summary>
        /// Clique no cartão do herói (canto superior esquerdo): abre/fecha a ficha do herói — mesma ação da tecla
        /// <see cref="GameInputAction.CharacterSheet"/> (C). False se nenhuma cena registrou host ainda.
        /// </summary>
        public static bool RequestHeroMenu()
        {
            var host = LastPolledHost;
            if (host == null || host.BlocksShortcuts) return false;
            return TryInvokeSafe(host, GameInputAction.CharacterSheet);
        }

        public static void ResetForTests() => LastPolledHost = null;

        /// <summary>Só para testes/captura: registra um host sem passar pelo Poll.</summary>
        public static void SetHostForTests(GameplayShortcutHost host) => LastPolledHost = host;

        public static bool Poll(GameplayShortcutHost host)
        {
            if (host == null) return false;
            LastPolledHost = host;
            if (host.BlocksShortcuts) return false;
            // Guia do chat aberto: o [ESC] é dele (pula o guia) e não pode abrir Configurações no mesmo frame.
            if (UI.GlobalChatTutorial.ConsumesCancelNow && GameInputBindings.WasPressed(GameInputAction.Cancel)) return false;
            // Modal de morte aberto: o [ESC] é dele (fecha o modal) e não abre Configurações no mesmo frame.
            if (UI.DeathRewindNoticeDriver.ConsumesCancelNow && GameInputBindings.WasPressed(GameInputAction.Cancel)) return false;
            // Modal de morte espacial aberto: escolha explícita obrigatória; [ESC] não abre Configurações.
            if (UIInputBlocker.IsModalOpenFor(UI.SpaceDeathModalOverlay.InputGateOwner) && GameInputBindings.WasPressed(GameInputAction.Cancel)) return false;
            if (UI.HudShortcutsMenu.TryConsumeCancel()) return true;

            // Bloqueia [I]/[C]/[O]/[K]/[P]/[F6]/[J]/[M]/[N]/[F5]/[Y] e Gamepad Select/Start enquanto um
            // menu de contexto de item, sub-modal ou modal bloqueante está aberto — sem usar IsModalOpen puro,
            // pois cenas como a Nave-Mãe marcam o modal raiz da Ficha como dono de IsModalOpen e ainda
            // dependem de [I]/[C]/[O]/[K] para fechar/trocar abas quando nenhum sub-modal está aberto.
            const string itemContextMenuModalOwnerId = "split-character-item-context-menu";
            bool blockPanelShortcuts =
                UIInputBlocker.IsModalOpenFor(itemContextMenuModalOwnerId)
                || UI.Item3DFullInspectorModal.IsAnyOpen
                || UI.PotionActivationAlertModal.IsAnyOpen
                || Time.frameCount <= UI.PotionActivationAlertModal.LastDismissedFrame
                || UI.ClanManagementModalPanel.IsAnyOpen
                || UI.DeathRewindNoticeDriver.ConsumesCancelNow
                || UIInputBlocker.IsModalOpenFor(UI.SpaceDeathModalOverlay.InputGateOwner)
                || UIInputBlocker.IsModalOpenFor(UI.CosmicMapPathMinigameOverlay.ModalOwnerKey)
                || UI.SkillHotbarPickerModal.IsOpen
                || UI.LevelUpPointsTutorial.IsMandatoryActive
                || UIInputBlocker.IsModalOpenFor("GlobalOnlineChatInput")
                || GameInputBindings.IsListening
                || GameInputBindings.IsTextInputFocused();

            if (!blockPanelShortcuts)
            {
                for (int i = 0; i < CharacterTabActions.Length; i++)
                {
                    var action = CharacterTabActions[i];
                    if (!GameInputBindings.WasPressed(action)) continue;
                    if (!TryMapToCharacterTab(action, out var tab)) continue;
                    host.ToggleCharacterTab?.Invoke(tab);
                    return true;
                }

                var gp = Gamepad.current;
                if (gp != null && gp.selectButton.wasPressedThisFrame)
                {
                    host.ToggleCharacterTab?.Invoke(UI.CharacterModalTab.Inventory);
                    return true;
                }

                if (GameInputBindings.WasPressed(GameInputAction.Journal))
                {
                    host.ToggleJournal?.Invoke();
                    return true;
                }

                if (GameInputBindings.WasPressed(GameInputAction.Map))
                {
                    host.ToggleMap?.Invoke();
                    return true;
                }

                if (GameInputBindings.WasPressed(GameInputAction.Minimap))
                {
                    host.CycleMinimap?.Invoke();
                    return true;
                }

                if (GameInputBindings.WasPressed(GameInputAction.QuickSave)
                    || (gp != null && gp.startButton.wasPressedThisFrame))
                {
                    host.QuickSave?.Invoke();
                    return true;
                }

                // Controle da IA dos parceiros (Y por padrão). Só cenas com party preenchem TogglePartyAi.
                if (host.TogglePartyAi != null && GameInputBindings.WasPressed(GameInputAction.PartyAI))
                {
                    host.TogglePartyAi();
                    return true;
                }
            }

            if (GameInputBindings.WasPressed(GameInputAction.Cancel))
            {
                // Guia de pontos do nível 2 aberto: o [ESC] é dele (pula o guia) e não abre Configurações no mesmo frame.
                if (UI.LevelUpPointsTutorial.ConsumesCancelNow) return false;
                if (UI.DeathRewindNoticeDriver.ConsumesCancelNow) return false;
                if (UIInputBlocker.IsModalOpenFor(UI.SpaceDeathModalOverlay.InputGateOwner)) return false;
                if (UI.PotionActivationAlertModal.IsAnyOpen)
                {
                    UI.PotionActivationAlertModal.DismissIfOpen();
                    return true;
                }
                if (Time.frameCount <= UI.PotionActivationAlertModal.LastDismissedFrame)
                    return true;
                if (host.TryCloseSubModal != null && host.TryCloseSubModal())
                    return true;

                if (host.Theme != null &&
                    host.Theme.ActivePanel != UI.ExclusivePanelId.None &&
                    !host.Theme.IsBlockingFrontendScreenOpen)
                {
                    if (host.Theme.IsPanelOpen(UI.ExclusivePanelId.Settings) && host.Settings != null)
                        host.Settings.CloseSettings();
                    else
                        host.Theme.CloseAll();
                    return true;
                }

                if (host.TryCloseLegacyMenus != null && host.TryCloseLegacyMenus())
                    return true;

                host.OpenSettings?.Invoke();
                return true;
            }

            return false;
        }
    }

    /// <summary>Alvos de um Poll: cada cena preenche só o que ela tem.</summary>
    public sealed class GameplayShortcutHost
    {
        public UI.UIThemeAndPanelManager Theme;
        public UI.SettingsModalPanel Settings;
        public bool BlocksShortcuts;
        public Action<UI.CharacterModalTab> ToggleCharacterTab;
        public Action ToggleBestiary;
        public Action ToggleJournal;
        public Action ToggleMap;
        public Action CycleMinimap;
        public Action QuickSave;
        /// <summary>Abre/fecha o Controle da IA dos parceiros (null = cena sem party).</summary>
        public Action TogglePartyAi;
        /// <summary>Fecha um sub-modal aberto dentro de um painel (ex.: Escolher Slot de Uso Rápido) sem fechar o menu inteiro.</summary>
        public Func<bool> TryCloseSubModal;
        public Func<bool> TryCloseLegacyMenus;
        public Action OpenSettings;
    }
}
