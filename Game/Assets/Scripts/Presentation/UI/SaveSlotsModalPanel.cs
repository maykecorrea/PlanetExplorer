using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal Cósmico AAA dos 4 Slots Independentes de Save (Checkpoint &amp; Atalho F5):
    /// - UI Toolkit + folha de estilos dedicada (<c>Resources/UI/SaveSlotsModal.uss</c>) + VFX Painter2D ao vivo;
    /// - Molduras metálicas esculpidas exclusivas em <c>Resources/Textures/UI/SaveSlots/</c> (cofre, cartões ativo/idle,
    ///   medalhão de retrato, emblema astrolábio de checkpoint e moldura âmbar de confirmação);
    /// - Tipografia personalizada (<c>PlanetDiscoverCosmicTitle</c> + <c>PlanetDiscoverRunic</c>), retratos 2D por slot,
    ///   formatação limpa de locais/datas via <see cref="SaveSlotTextFormatter"/> e feedback visual de pulso ao salvar/carregar;
    /// - Preserva 100% das regras de teclado/controle (<see cref="SaveSlotSelection"/> e <see cref="SaveOverwritePrompt"/>)
    ///   e o sortingOrder 9960 abaixo do <see cref="CheckpointBannerUI"/> (9970).
    /// </summary>
    public sealed partial class SaveSlotsModalPanel : MonoBehaviour
    {
        public const int ModalSortingOrder = 9960;
        public const string StyleSheetResource = "UI/SaveSlotsModal";
        public const string BackdropArtResource = "Textures/UI/SaveSlots/bg_saveslots_chronicle_vault";
        public const string ModalFrameArtResource = "Textures/UI/SaveSlots/frame_saveslots_modal_cosmic";
        public const string ConfirmFrameArtResource = "Textures/UI/SaveSlots/frame_saveslot_confirm_modal";
        public const string CardSelectedFrameArtResource = "Textures/UI/SaveSlots/frame_saveslot_card_selected";
        public const string CardIdleFrameArtResource = "Textures/UI/SaveSlots/frame_saveslot_card_idle";
        public const string PortraitMedallionArtResource = "Textures/UI/SaveSlots/frame_saveslot_portrait_medallion";
        public const string ChronicleEmblemArtResource = "Textures/UI/SaveSlots/icon_saveslots_chronicle_emblem";

        private const float CloseAnimationDuration = 0.15f;
        private const float BurstAnimationDuration = 0.65f;

        private enum ModalMode
        {
            CheckpointSlots,
            LoadGameCatalog
        }

        private sealed class SlotCardBinding
        {
            public int SlotIndex;
            public SaveSlotSummary Summary;
            public VisualElement Card;
            public VisualElement FrameArt;
            public VisualElement VfxLayer;
            public Button SaveButton;
            public Button LoadButton;
            public Button DeleteButton;
        }

        private enum ConfirmMode
        {
            None,
            Overwrite,
            Delete
        }

        private ModalMode _modalMode = ModalMode.CheckpointSlots;
        private GameSession _session;
        private string _checkpointLocationLabel = "Khar-Dûn · Checkpoint";
        private Action _onClosed;
        private Action<string, int, SaveSlotSummary> _onCatalogLoadSelected;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;

        private Texture2D _vaultBgTex;
        private Texture2D _modalFrameTex;
        private Texture2D _confirmFrameTex;
        private Texture2D _cardSelectedFrameTex;
        private Texture2D _cardIdleFrameTex;
        private Texture2D _emblemTex;

        private VisualElement _backdrop;
        private VisualElement _window;
        private VisualElement _windowVfxLayer;
        private VisualElement _emblemHalo;
        private VisualElement _slotsList;
        private Label _kickerLabel;
        private Label _titleLabel;
        private Label _activeLocLabel;
        private Label _counterLabel;
        private VisualElement _statusDot;
        private Label _statusLabel;
        private Label _saveKeyHintLabel;

        private VisualElement _confirmScrim;
        private VisualElement _confirmBox;
        private Label _confirmKickerLabel;
        private Label _confirmTitleLabel;
        private Label _confirmPreviewLabel;
        private Label _confirmHintLabel;
        private Button _confirmYesBtn;
        private Button _confirmNoBtn;

        private readonly SaveSlotSelection _selection = new SaveSlotSelection(4);
        private readonly SaveOverwritePrompt _overwrite = new SaveOverwritePrompt();
        private ConfirmMode _confirmMode = ConfirmMode.None;
        private int _pendingDeleteSlot;
        private string _pendingDeleteSlotName;
        private readonly List<int> _slotIndexByRow = new List<int>(4);
        private readonly List<bool> _slotExistsByRow = new List<bool>(4);
        private readonly List<string> _slotNameByRow = new List<string>(16);
        private readonly List<SlotCardBinding> _cardBindings = new List<SlotCardBinding>(4);

        private bool _built;
        private bool _isOpen;
        private bool _isClosing;
        private float _closeTimer;
        private int _openedFrame = -1;

        private IVisualElementScheduledItem _vfxTicker;
        private float _vfxTime;
        private int _burstRowIndex = -1;
        private float _burstTimer = -1f;
        private bool _burstIsLoad;

        /// <summary>Estado lógico: fechando já é falso (a animação de saída não conta).</summary>
        public bool IsOpen => _isOpen;

        /// <summary>Aberto ou ainda fazendo a animação de saída (0,15 s): use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _isOpen || _isClosing;

        /// <summary>Indica se o modal está operando no catálogo cronológico de carregamento.</summary>
        public bool IsLoadCatalogMode => _modalMode == ModalMode.LoadGameCatalog;

        public void Open(GameSession session, string locationLabel, Action onClosed = null)
        {
            if (session == null) return;
            _modalMode = ModalMode.CheckpointSlots;
            _onCatalogLoadSelected = null;
            _pendingDeleteSlotName = null;
            _session = session;
            _checkpointLocationLabel = string.IsNullOrWhiteSpace(locationLabel) ? "Khar-Dûn · Checkpoint" : locationLabel;
            _onClosed = onClosed;

            EnsureUi();
            if (_backdrop == null) return;

            ClearPendingConfirm();
            _openedFrame = Time.frameCount; // Enter/F que abriu o painel (interagir com o checkpoint) não pode salvar no mesmo quadro
            _isClosing = false;
            _closeTimer = 0f;
            _isOpen = true;
            _burstRowIndex = -1;
            _burstTimer = -1f;

            VpsSaveSync.AnySyncCompleted -= HandleCloudSyncCompleted;
            VpsSaveSync.AnySyncCompleted += HandleCloudSyncCompleted;

            _backdrop.RemoveFromClassList("pd-save-backdrop--closing");
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);

            if (_window != null)
            {
                _window.RemoveFromClassList("pd-save-window--closing");
                if (Application.isPlaying && !PerformanceProfile.IsLowSpec)
                {
                    _window.AddToClassList("pd-save-window--entering");
                    _window.schedule.Execute(() => _window?.RemoveFromClassList("pd-save-window--entering")).ExecuteLater(16);
                }
                else
                {
                    _window.RemoveFromClassList("pd-save-window--entering");
                }
            }

            if (_kickerLabel != null)
                _kickerLabel.text = "✦  ARQUIVO CRONOMÉTRICO  ·  4 SLOTS INDEPENDENTES  ✦";
            if (_titleLabel != null)
                _titleLabel.text = "CHECKPOINT · CRÔNICAS DE SAVE";

            string cleanLocation = SaveSlotTextFormatter.FormatLocation(_checkpointLocationLabel);
            if (_activeLocLabel != null) _activeLocLabel.text = cleanLocation;

            RefreshSlots(pickDefaultSelection: true);
            SetStatus($"Checkpoint sincronizado  ·  {cleanLocation}", StatusTone.Info);
            GameCursorTheme.SetUiPointerRequired("save-slots", true);
            SfxBus.RaisePanel("save-slots", true);
            StartVfxLoop();
        }

        private void HandleCloudSyncCompleted()
        {
            if (!_isOpen || _session == null) return;
            if (IsLoadCatalogMode) RefreshLoadGameCatalog(false);
            else RefreshSlots(false);
            SetStatus("Saves sincronizados com a nuvem.", StatusTone.Success);
        }

        private void ClearPendingConfirm()
        {
            if (_overwrite.IsOpen) _overwrite.Cancel();
            _confirmMode = ConfirmMode.None;
            _pendingDeleteSlot = 0;
            _pendingDeleteSlotName = null;
            HideConfirmDialog();
        }

        public void Close()
        {
            ClearPendingConfirm();
            VpsSaveSync.AnySyncCompleted -= HandleCloudSyncCompleted;
            bool wasOpen = _isOpen;
            _isOpen = false;
            GameCursorTheme.SetUiPointerRequired("save-slots", false);

            if (_backdrop != null)
            {
                if (Application.isPlaying && !PerformanceProfile.IsLowSpec && wasOpen)
                {
                    _isClosing = true;
                    _closeTimer = CloseAnimationDuration;
                    _backdrop.AddToClassList("pd-save-backdrop--closing");
                    _window?.AddToClassList("pd-save-window--closing");
                }
                else
                {
                    FinishHideImmediate();
                }
            }
            else
            {
                _isClosing = false;
                _closeTimer = 0f;
            }

            if (wasOpen) SfxBus.RaisePanel("save-slots", false);
            if (!SaveLoadAlertModal.IsAnyOpen)
                GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = false;

            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        private void FinishHideImmediate()
        {
            _isClosing = false;
            _closeTimer = 0f;
            StopVfxLoop();
            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                _backdrop.RemoveFromClassList("pd-save-backdrop--closing");
                _window?.RemoveFromClassList("pd-save-window--closing");
                UIInputBlocker.UnregisterPickArea(_backdrop);
            }
        }

        private enum StatusTone
        {
            Info,
            Success,
            Warning
        }

        private void SetStatus(string message, StatusTone tone = StatusTone.Info)
        {
            if (_statusLabel != null)
                _statusLabel.text = SaveSlotTextFormatter.FormatStatusMessage(message);

            if (_statusDot != null)
            {
                _statusDot.RemoveFromClassList("pd-save-status-dot--ok");
                _statusDot.RemoveFromClassList("pd-save-status-dot--warn");
                if (tone == StatusTone.Success) _statusDot.AddToClassList("pd-save-status-dot--ok");
                else if (tone == StatusTone.Warning) _statusDot.AddToClassList("pd-save-status-dot--warn");
            }

            UpdateSelectedKeyHint();
        }

        private void UpdateSelectedKeyHint()
        {
            if (_saveKeyHintLabel == null) return;
            if (IsLoadCatalogMode)
            {
                _saveKeyHintLabel.text = "Carregar selecionado";
                return;
            }
            int slot = _selection.Index < _slotIndexByRow.Count ? _slotIndexByRow[_selection.Index] : _selection.Index + 1;
            _saveKeyHintLabel.text = $"Salvar no Slot {slot}";
        }

        /// <summary>Caminho único do SALVAR AQUI e do Enter/F: slot vazio grava direto; ocupado pede "Sobrescrever Slot N?".</summary>
        private void RequestSave(int slotIdx)
        {
            int row = _slotIndexByRow.IndexOf(slotIdx);
            if (row >= 0)
            {
                _selection.Select(row);
                ApplySelectionVisual();
            }

            bool exists = row >= 0 ? (row < _slotExistsByRow.Count && _slotExistsByRow[row]) : SlotExistsInSession(slotIdx);
            if (SaveOverwritePrompt.RequiresConfirmation(exists))
            {
                _confirmMode = ConfirmMode.Overwrite;
                _pendingDeleteSlot = 0;
                _overwrite.Ask(slotIdx);
                ShowConfirmDialog(slotIdx, ConfirmMode.Overwrite);
                return;
            }
            CommitSave(slotIdx);
        }

        private void RequestDelete(int slotIdx)
        {
            int row = _slotIndexByRow.IndexOf(slotIdx);
            bool exists = row >= 0 ? (row < _slotExistsByRow.Count && _slotExistsByRow[row]) : SlotExistsInSession(slotIdx);
            if (!exists) return;

            if (row >= 0)
            {
                _selection.Select(row);
                ApplySelectionVisual();
            }
            if (_overwrite.IsOpen) _overwrite.Cancel();
            _confirmMode = ConfirmMode.Delete;
            _pendingDeleteSlot = slotIdx;
            ShowConfirmDialog(slotIdx, ConfirmMode.Delete);
        }

        private bool SlotExistsInSession(int slotIdx)
        {
            if (_session == null) return false;
            var summaries = _session.ListManualSaveSlots();
            for (int i = 0; i < summaries.Length; i++)
                if (summaries[i].SlotIndex == slotIdx) return summaries[i].Exists;
            return false;
        }

        private SaveSlotSummary FindSlotSummary(int slotIdx)
        {
            for (int i = 0; i < _cardBindings.Count; i++)
                if (_cardBindings[i].SlotIndex == slotIdx) return _cardBindings[i].Summary;
            if (_session != null)
            {
                var all = _session.ListManualSaveSlots();
                for (int i = 0; i < all.Length; i++)
                    if (all[i].SlotIndex == slotIdx) return all[i];
            }
            return null;
        }

        private void CommitSave(int slotIdx)
        {
            if (_session == null) return;
            ClearPendingConfirm();
            string activeScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrWhiteSpace(activeScene))
                _session.CurrentSaveSceneName = activeScene;
            // Salvar não cura (HP/MP só dormindo no acampamento/nave/Base, com cura ou poção)
            var res = _session.SaveToManualSlot(slotIdx, _checkpointLocationLabel);
            int row = _slotIndexByRow.IndexOf(slotIdx);
            if (row >= 0) _selection.Select(row);
            RefreshSlots(pickDefaultSelection: false);
            bool ok = res != null && res.Ok;
            SetStatus(res != null ? res.Message : $"Slot {slotIdx} salvo.", ok ? StatusTone.Success : StatusTone.Warning);
            if (ok) TriggerCardBurst(_slotIndexByRow.IndexOf(slotIdx), isLoad: false);
            SfxBus.RaiseSaved(ok);
            SaveLoadAlertModal.ShowSaveResult(ok, slotIdx, res?.Message, FindSlotSummary(slotIdx), _checkpointLocationLabel);
        }

        private void CommitDelete(int slotIdx)
        {
            if (_session == null || slotIdx < 1) return;
            ClearPendingConfirm();
            var res = _session.DeleteManualSlot(slotIdx);
            bool ok = res != null && res.Ok;
            RefreshSlots(pickDefaultSelection: false);
            SetStatus(res != null ? res.Message : $"Slot {slotIdx} removido.", ok ? StatusTone.Success : StatusTone.Warning);
            SfxBus.RaiseSaved(ok);
        }

        private void LoadSlot(int slotIdx)
        {
            if (_session == null) return;
            bool keepWorldRefreshSuppressed = false;
            GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = true;
            try
            {
                var res = _session.LoadFromManualSlot(slotIdx);
                bool ok = res != null && res.Ok;
                if (ok)
                {
                    GameInputBindings.LoadForAccount(_session.ActiveAccountId);
                    GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
                    if (_session.Journey != null)
                        GameSettingsManager.SetHeroGender(_session.Journey.HeroIsFemale ? HeroProtagonistGender.Female : HeroProtagonistGender.Male);
                    KharDunSceneRuntimeController.SharedPhase1Session = _session;
                }
                int row = _slotIndexByRow.IndexOf(slotIdx);
                if (row >= 0) _selection.Select(row);
                RefreshSlots(pickDefaultSelection: false);
                SetStatus(res != null ? res.Message : $"Slot {slotIdx} carregado.", ok ? StatusTone.Success : StatusTone.Warning);
                if (ok) TriggerCardBurst(_slotIndexByRow.IndexOf(slotIdx), isLoad: true);
                SfxBus.RaiseSaved(ok);

                Action onAlertDismissed = null;
                if (ok && Application.isPlaying)
                {
                    var loadedSession = _session;
                    onAlertDismissed = () => RouteSceneAfterManualSlotLoad(loadedSession);
                }

                var alertModal = SaveLoadAlertModal.ShowLoadResult(
                    ok,
                    slotIdx,
                    res?.Message,
                    FindSlotSummary(slotIdx),
                    _session.CurrentSaveLocationLabel ?? _checkpointLocationLabel,
                    onDismissed: onAlertDismissed);

                if (onAlertDismissed != null && alertModal != null && alertModal.IsOpen)
                {
                    keepWorldRefreshSuppressed = true;
                }
                else if (onAlertDismissed != null)
                {
                    // Se o alerta falhou ao abrir em PlayMode, roteia imediatamente para nao reter o flag nem perder PendingRestoreSpaceFlightState.
                    onAlertDismissed();
                }
            }
            finally
            {
                if (!keepWorldRefreshSuppressed)
                    GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = false;
            }
        }

        private void RouteSceneAfterManualSlotLoad(GameSession loadedSession)
        {
            try
            {
                if (loadedSession == null || !Application.isPlaying) return;
                Close();
                KharDunSceneRuntimeController.SharedPhase1Session = loadedSession;
                GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = false;

                if (loadedSession.CurrentMode == GameModeState.SpaceFlight3D)
                {
                    GameBootstrapController.PendingCrossScenePlanetResume = true;
                    GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
                    GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = true;

                    bool inPlanetDiscover = string.Equals(
                        SceneManager.GetActiveScene().name,
                        "PlanetDiscover",
                        StringComparison.OrdinalIgnoreCase);
                    if (inPlanetDiscover)
                    {
                        var bootstrap = FindFirstObjectByType<GameBootstrapController>();
                        if (bootstrap != null && ReferenceEquals(bootstrap.Session, loadedSession))
                        {
                            bootstrap.ActivateLoadedSpaceFlightSessionInPlace();
                            return;
                        }
                    }

                    if (Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
                    {
                        if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "cosmic_universe_map", loadedSession))
                        {
                            GameBootstrapController.PendingCrossScenePlanetResume = false;
                            GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = false;
                            GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
                        }
                    }
                    else
                    {
                        GameBootstrapController.PendingCrossScenePlanetResume = false;
                        GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = false;
                        GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
                    }
                    return;
                }

                GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = false;
                GameSession.PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
                if (GameBootstrapController.ResolveTargetSceneForSession(loadedSession, out string targetScene, out string loadingMapId)
                    && !string.IsNullOrWhiteSpace(targetScene)
                    && Application.CanStreamedLevelBeLoaded(targetScene))
                {
                    MapTransitionLoadingController.TransitionToScene(targetScene, loadingMapId, loadedSession);
                }
                else if (!string.Equals(SceneManager.GetActiveScene().name, "PlanetDiscover", StringComparison.OrdinalIgnoreCase)
                    && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
                {
                    GameBootstrapController.PendingCrossScenePlanetResume = true;
                    MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "terra_nova", loadedSession);
                }
            }
            finally
            {
                GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = false;
            }
        }

        private void ConfirmPendingDialog()
        {
            if (_confirmMode == ConfirmMode.Delete)
            {
                int slotToDelete = _pendingDeleteSlot;
                string slotNameToDelete = _pendingDeleteSlotName;
                if (IsLoadCatalogMode && (!string.IsNullOrWhiteSpace(slotNameToDelete) || slotToDelete >= 1))
                    CommitDeleteCatalogEntry(slotNameToDelete, slotToDelete);
                else if (slotToDelete >= 1)
                    CommitDelete(slotToDelete);
                else
                    ClearPendingConfirm();
                return;
            }
            if (!_overwrite.TryConfirm(out int slotIdx)) return;
            CommitSave(slotIdx);
        }

        private void CancelPendingDialog()
        {
            if (_confirmMode == ConfirmMode.Delete)
            {
                int slot = _pendingDeleteSlot;
                bool wasCatalog = IsLoadCatalogMode;
                ClearPendingConfirm();
                SetStatus(wasCatalog && slot == 0 ? "Exclusão do save cancelada" : $"Exclusão do Slot {slot} cancelada", StatusTone.Warning);
                return;
            }
            if (!_overwrite.IsOpen) return;
            int ovSlot = _overwrite.SlotIndex;
            ClearPendingConfirm();
            SetStatus($"Sobrescrita do Slot {ovSlot} cancelada", StatusTone.Warning);
        }

        private void TriggerCardBurst(int rowIndex, bool isLoad)
        {
            if (rowIndex < 0 || rowIndex >= _cardBindings.Count) return;
            _burstRowIndex = rowIndex;
            _burstTimer = 0f;
            _burstIsLoad = isLoad;
            _cardBindings[rowIndex].VfxLayer?.MarkDirtyRepaint();
        }

        private void Update()
        {
            if (_isClosing)
            {
                _closeTimer -= Time.unscaledDeltaTime;
                if (_closeTimer <= 0f)
                    FinishHideImmediate();
                return;
            }

            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();

            if (Time.frameCount <= _openedFrame) return; // ignora o quadro em que o painel abriu (e o Enter/F que o abriu)

            // Enquanto o Modal Alert AAA de Salvar/Carregar estiver aberto (ou no quadro em que fechou),
            // cede o teclado para ele (impede ESC/ENTER/F de vazar para os slots por baixo).
            if (SaveLoadAlertModal.IsAnyOpen || Time.frameCount <= SaveLoadAlertModal.LastDismissedFrame)
                return;

            // Confirmação (sobrescrita ou exclusão): ESC cancela SÓ o diálogo (o painel continua aberto); Enter/F confirma.
            if (_confirmMode != ConfirmMode.None || _overwrite.IsOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed()) { CancelPendingDialog(); return; }
                if (DesktopInputRouter.WasInteractOrConfirmPressed()) { ConfirmPendingDialog(); return; }
                return;
            }

            if (DesktopInputRouter.WasCloseModalPressed())
            {
                Close();
                return;
            }

            var kb = Keyboard.current;
            var gp = Gamepad.current;
            int delta = 0;
            if ((kb != null && kb.upArrowKey.wasPressedThisFrame) || (gp != null && gp.dpad.up.wasPressedThisFrame)) delta = -1;
            else if ((kb != null && kb.downArrowKey.wasPressedThisFrame) || (gp != null && gp.dpad.down.wasPressedThisFrame)) delta = 1;
            if (delta != 0)
            {
                _selection.Move(delta);
                ApplySelectionVisual();
                if (IsLoadCatalogMode)
                {
                    if (_cardBindings.Count > 0)
                        SetStatus("Save selecionado", StatusTone.Info);
                }
                else
                {
                    int slot = _selection.Index < _slotIndexByRow.Count ? _slotIndexByRow[_selection.Index] : _selection.Index + 1;
                    SetStatus($"Slot {slot} selecionado", StatusTone.Info);
                }
            }

            if (DesktopInputRouter.WasInteractOrConfirmPressed())
            {
                if (IsLoadCatalogMode)
                {
                    if (_selection.Index >= 0
                        && _selection.Index < _slotNameByRow.Count
                        && _selection.Index < _slotIndexByRow.Count
                        && _selection.Index < _cardBindings.Count)
                    {
                        _onCatalogLoadSelected?.Invoke(
                            _slotNameByRow[_selection.Index],
                            _slotIndexByRow[_selection.Index],
                            _cardBindings[_selection.Index].Summary);
                    }
                }
                else if (_selection.Index < _slotIndexByRow.Count)
                {
                    RequestSave(_slotIndexByRow[_selection.Index]);
                }
            }
        }

        private void OnDisable()
        {
            if (!SaveLoadAlertModal.IsAnyOpen)
                GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = false;
        }

        private void OnDestroy()
        {
            if (!SaveLoadAlertModal.IsAnyOpen)
                GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = false;
            VpsSaveSync.AnySyncCompleted -= HandleCloudSyncCompleted;
            StopVfxLoop();
            GameCursorTheme.SetUiPointerRequired("save-slots", false);
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            if (_document != null && _document.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_document.rootVisualElement);
            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
                _docGo = null;
                _document = null;
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }
            _built = false;
            _isOpen = false;
            _isClosing = false;
        }

        private void EnsureUi()
        {
            if (_built && _backdrop != null && _docGo != null) return;

            UguiEventSystemBootstrap.Ensure();
            LoadVisualAssets();

            _docGo = new GameObject("SaveSlots4_UIDoc");
            if (gameObject.scene.IsValid())
                SceneManager.MoveGameObjectToScene(_docGo, gameObject.scene);
            _docGo.SetActive(false);

            _document = _docGo.AddComponent<UIDocument>();
            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null
                ? Instantiate(sharedPs)
                : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null) _panelSettings.themeStyleSheet = defaultTheme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = ModalSortingOrder;
            _document.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            var docRoot = _document.rootVisualElement;
            if (docRoot == null) return;
            docRoot.pickingMode = PickingMode.Ignore;
            docRoot.style.width = Length.Percent(100);
            docRoot.style.height = Length.Percent(100);
            UIInputBlocker.RegisterPanelRoot(docRoot);

            if (_sheet != null && !docRoot.styleSheets.Contains(_sheet))
                docRoot.styleSheets.Add(_sheet);

            _backdrop = new VisualElement { name = "SaveSlotsCosmicBackdrop", pickingMode = PickingMode.Position };
            _backdrop.AddToClassList("pd-save-backdrop");
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.style.display = DisplayStyle.None;
            if (_sheet != null) _backdrop.styleSheets.Add(_sheet);
            ApplyBodyFont(_backdrop);

            // Janela principal cósmica
            _window = new VisualElement { name = "SaveSlotsCosmicWindow", pickingMode = PickingMode.Position };
            _window.AddToClassList("pd-save-window");

            var bgShell = new VisualElement { name = "VaultBgShell", pickingMode = PickingMode.Ignore };
            bgShell.AddToClassList("pd-save-window-bg-shell");

            if (_vaultBgTex != null)
            {
                var bgArt = new VisualElement { name = "VaultBgArt", pickingMode = PickingMode.Ignore };
                bgArt.AddToClassList("pd-save-window-bg-art");
                bgArt.style.backgroundImage = new StyleBackground(_vaultBgTex);
                bgShell.Add(bgArt);
            }

            var bgScrim = new VisualElement { name = "VaultBgScrim", pickingMode = PickingMode.Ignore };
            bgScrim.AddToClassList("pd-save-window-bg-scrim");
            bgShell.Add(bgScrim);

            _windowVfxLayer = new VisualElement { name = "VaultAmbientVfx", pickingMode = PickingMode.Ignore };
            _windowVfxLayer.AddToClassList("pd-save-window-vfx");
            _windowVfxLayer.generateVisualContent += OnGenerateWindowVfx;
            bgShell.Add(_windowVfxLayer);
            _window.Add(bgShell);

            // Área segura responsiva: 100% dentro da abertura transparente da moldura (jamais corta topo/rodapé/laterais!)
            var safeContent = new VisualElement { name = "SaveSlotsSafeContent", pickingMode = PickingMode.Ignore };
            safeContent.AddToClassList("pd-save-safe-content");

            // Cabeçalho ornamental
            safeContent.Add(BuildHeader());

            // Divisor cristalino
            safeContent.Add(BuildDivider());

            // ScrollView vertical responsivo (exibe os 4 cartões sem scroll em 16:9 e rola suavemente em telas compactas)
            var slotsScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "SaveSlotsScroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto
            };
            slotsScroll.AddToClassList("pd-save-slots-scroll");

            // Lista dos 4 cartões de crônica
            _slotsList = new VisualElement { name = "SaveSlotsList", pickingMode = PickingMode.Ignore };
            _slotsList.AddToClassList("pd-save-slots-list");
            slotsScroll.Add(_slotsList);
            safeContent.Add(slotsScroll);

            // Rodapé com status e keycaps táteis
            safeContent.Add(BuildFooter());

            _window.Add(safeContent);

            // Moldura metálica ornamental por cima do contorno (pickingMode Ignore para não bloquear cliques)
            if (_modalFrameTex != null)
            {
                var frameArt = new VisualElement { name = "VaultModalFrameArt", pickingMode = PickingMode.Ignore };
                frameArt.AddToClassList("pd-save-window-frame-art");
                frameArt.style.backgroundImage = new StyleBackground(_modalFrameTex);
                _window.Add(frameArt);
            }

            _backdrop.Add(_window);

            // Diálogo de confirmação AAA (Sobrescrita e Exclusão)
            BuildConfirmDialog(_backdrop);

            docRoot.Add(_backdrop);
            _built = true;
        }

        private void LoadVisualAssets()
        {
            if (_sheet == null) _sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (_vaultBgTex == null) _vaultBgTex = Resources.Load<Texture2D>(BackdropArtResource);
            if (_modalFrameTex == null) _modalFrameTex = Resources.Load<Texture2D>(ModalFrameArtResource);
            if (_confirmFrameTex == null) _confirmFrameTex = Resources.Load<Texture2D>(ConfirmFrameArtResource);
            if (_cardSelectedFrameTex == null) _cardSelectedFrameTex = Resources.Load<Texture2D>(CardSelectedFrameArtResource);
            if (_cardIdleFrameTex == null) _cardIdleFrameTex = Resources.Load<Texture2D>(CardIdleFrameArtResource);
            if (_emblemTex == null) _emblemTex = Resources.Load<Texture2D>(ChronicleEmblemArtResource);
        }

        private VisualElement BuildHeader()
        {
            var header = new VisualElement { name = "SaveSlotsHeader", pickingMode = PickingMode.Ignore };
            header.AddToClassList("pd-save-header");

            var left = new VisualElement { pickingMode = PickingMode.Ignore };
            left.AddToClassList("pd-save-header-left");

            var emblemHost = new VisualElement { pickingMode = PickingMode.Ignore };
            emblemHost.AddToClassList("pd-save-emblem-host");
            _emblemHalo = new VisualElement { pickingMode = PickingMode.Ignore };
            _emblemHalo.AddToClassList("pd-save-emblem-halo");
            emblemHost.Add(_emblemHalo);

            var emblemIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            emblemIcon.AddToClassList("pd-save-emblem-icon");
            if (_emblemTex != null) emblemIcon.style.backgroundImage = new StyleBackground(_emblemTex);
            emblemHost.Add(emblemIcon);
            left.Add(emblemHost);

            var titleStack = new VisualElement { pickingMode = PickingMode.Ignore };
            titleStack.AddToClassList("pd-save-title-stack");

            var kicker = new Label("✦  ARQUIVO CRONOMÉTRICO  ·  4 SLOTS INDEPENDENTES  ✦") { pickingMode = PickingMode.Ignore };
            kicker.AddToClassList("pd-save-kicker");
            _kickerLabel = kicker;
            titleStack.Add(kicker);

            var title = new Label("CHECKPOINT · CRÔNICAS DE SAVE") { name = "SaveSlotsTitle", pickingMode = PickingMode.Ignore };
            title.AddToClassList("pd-save-title");
            ApplyTitleFont(title);
            _titleLabel = title;
            titleStack.Add(title);

            var locRow = new VisualElement { pickingMode = PickingMode.Ignore };
            locRow.AddToClassList("pd-save-active-loc-row");
            var locPill = new VisualElement { pickingMode = PickingMode.Ignore };
            locPill.AddToClassList("pd-save-active-loc-pill");
            var locDot = new VisualElement { pickingMode = PickingMode.Ignore };
            locDot.AddToClassList("pd-save-active-loc-dot");
            locPill.Add(locDot);
            _activeLocLabel = new Label("Khar-Dûn · Checkpoint") { pickingMode = PickingMode.Ignore };
            _activeLocLabel.AddToClassList("pd-save-active-loc-text");
            locPill.Add(_activeLocLabel);
            locRow.Add(locPill);
            titleStack.Add(locRow);

            left.Add(titleStack);
            header.Add(left);

            var right = new VisualElement { pickingMode = PickingMode.Ignore };
            right.AddToClassList("pd-save-header-right");

            var counterPill = new VisualElement { pickingMode = PickingMode.Ignore };
            counterPill.AddToClassList("pd-save-counter-pill");
            _counterLabel = new Label("0 / 4 OCUPADOS") { pickingMode = PickingMode.Ignore };
            _counterLabel.AddToClassList("pd-save-counter-text");
            counterPill.Add(_counterLabel);
            right.Add(counterPill);

            var closeBtn = new Button(Close) { name = "BtnClose", text = "✕  FECHAR [ESC]", focusable = false };
            closeBtn.AddToClassList("pd-save-close-btn");
            right.Add(closeBtn);

            header.Add(right);
            return header;
        }

        private static VisualElement BuildDivider()
        {
            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("pd-save-divider");
            var wingL = new VisualElement { pickingMode = PickingMode.Ignore }; wingL.AddToClassList("pd-save-divider-wing");
            var cyanL = new VisualElement { pickingMode = PickingMode.Ignore }; cyanL.AddToClassList("pd-save-divider-cyan");
            var gem = new VisualElement { pickingMode = PickingMode.Ignore }; gem.AddToClassList("pd-save-divider-gem");
            var cyanR = new VisualElement { pickingMode = PickingMode.Ignore }; cyanR.AddToClassList("pd-save-divider-cyan");
            var wingR = new VisualElement { pickingMode = PickingMode.Ignore }; wingR.AddToClassList("pd-save-divider-wing");
            div.Add(wingL); div.Add(cyanL); div.Add(gem); div.Add(cyanR); div.Add(wingR);
            return div;
        }

        private VisualElement BuildFooter()
        {
            var footer = new VisualElement { name = "SaveSlotsFooter", pickingMode = PickingMode.Ignore };
            footer.AddToClassList("pd-save-footer");

            var statusBar = new VisualElement { pickingMode = PickingMode.Ignore };
            statusBar.AddToClassList("pd-save-status-bar");
            _statusDot = new VisualElement { pickingMode = PickingMode.Ignore };
            _statusDot.AddToClassList("pd-save-status-dot");
            statusBar.Add(_statusDot);
            _statusLabel = new Label("") { name = "StatusText", pickingMode = PickingMode.Ignore };
            _statusLabel.AddToClassList("pd-save-status-text");
            statusBar.Add(_statusLabel);
            footer.Add(statusBar);

            var hints = new VisualElement { pickingMode = PickingMode.Ignore };
            hints.AddToClassList("pd-save-hints-row");
            hints.Add(BuildKeyHint("↑ ↓", "Escolher Slot", out _));
            hints.Add(BuildKeyHint("ENTER / F", "Salvar no Slot 1", out _saveKeyHintLabel));
            hints.Add(BuildKeyHint("ESC", "Fechar", out _));
            footer.Add(hints);

            return footer;
        }

        private static VisualElement BuildKeyHint(string keyText, string actionText, out Label actionLabel)
        {
            var item = new VisualElement { pickingMode = PickingMode.Ignore };
            item.AddToClassList("pd-save-hint-item");
            var cap = new Label(keyText) { pickingMode = PickingMode.Ignore };
            cap.AddToClassList("pd-save-keycap");
            item.Add(cap);
            actionLabel = new Label(actionText) { pickingMode = PickingMode.Ignore };
            actionLabel.AddToClassList("pd-save-hint-label");
            item.Add(actionLabel);
            return item;
        }

        private void BuildConfirmDialog(VisualElement parent)
        {
            _confirmScrim = new VisualElement { name = "OverwriteConfirm", pickingMode = PickingMode.Position };
            _confirmScrim.AddToClassList("pd-save-confirm-scrim");
            _confirmScrim.style.display = DisplayStyle.None;

            _confirmBox = new VisualElement { name = "ConfirmBox", pickingMode = PickingMode.Position };
            _confirmBox.AddToClassList("pd-save-confirm-box");

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-save-confirm-bg");
            _confirmBox.Add(bg);

            _confirmKickerLabel = new Label("✦  CONFIRMAÇÃO CRONOMÉTRICA  ✦") { pickingMode = PickingMode.Ignore };
            _confirmKickerLabel.AddToClassList("pd-save-confirm-kicker");
            _confirmBox.Add(_confirmKickerLabel);

            _confirmTitleLabel = new Label("SOBRESCREVER SLOT 1?") { name = "Question", pickingMode = PickingMode.Ignore };
            _confirmTitleLabel.AddToClassList("pd-save-confirm-title");
            ApplyTitleFont(_confirmTitleLabel);
            _confirmBox.Add(_confirmTitleLabel);

            var preview = new VisualElement { pickingMode = PickingMode.Ignore };
            preview.AddToClassList("pd-save-confirm-preview");
            _confirmPreviewLabel = new Label("") { pickingMode = PickingMode.Ignore };
            _confirmPreviewLabel.AddToClassList("pd-save-confirm-preview-text");
            preview.Add(_confirmPreviewLabel);
            _confirmBox.Add(preview);

            _confirmHintLabel = new Label("[ENTER / F] confirmar sobrescrita   ·   [ESC] cancelar") { pickingMode = PickingMode.Ignore };
            _confirmHintLabel.AddToClassList("pd-save-confirm-hint");
            _confirmBox.Add(_confirmHintLabel);

            var actions = new VisualElement { pickingMode = PickingMode.Ignore };
            actions.AddToClassList("pd-save-confirm-actions");

            _confirmYesBtn = new Button(ConfirmPendingDialog) { name = "BtnYes", text = "✦  SOBRESCREVER", focusable = false };
            _confirmYesBtn.AddToClassList("pd-save-confirm-btn");
            _confirmYesBtn.AddToClassList("pd-save-confirm-btn--yes");
            actions.Add(_confirmYesBtn);

            _confirmNoBtn = new Button(CancelPendingDialog) { name = "BtnNo", text = "✕  CANCELAR", focusable = false };
            _confirmNoBtn.AddToClassList("pd-save-confirm-btn");
            _confirmNoBtn.AddToClassList("pd-save-confirm-btn--no");
            actions.Add(_confirmNoBtn);

            _confirmBox.Add(actions);

            Texture2D confirmFrame = _confirmFrameTex != null ? _confirmFrameTex : _modalFrameTex;
            if (confirmFrame != null)
            {
                var frame = new VisualElement { pickingMode = PickingMode.Ignore };
                frame.AddToClassList("pd-save-confirm-frame-art");
                frame.style.backgroundImage = new StyleBackground(confirmFrame);
                _confirmBox.Add(frame);
            }

            _confirmScrim.Add(_confirmBox);
            parent.Add(_confirmScrim);
        }

        private void ShowConfirmDialog(int slotIdx, ConfirmMode mode, string overrideSlotName = null)
        {
            if (_confirmScrim == null) return;
            bool isDelete = mode == ConfirmMode.Delete;
            bool isNamedSave = isDelete && slotIdx == 0;

            if (_confirmKickerLabel != null)
                _confirmKickerLabel.text = isDelete
                    ? (isNamedSave ? "✦  EXCLUSÃO PERMANENTE DE SAVE  ✦" : "✦  EXCLUSÃO PERMANENTE DE SLOT  ✦")
                    : "✦  CONFIRMAÇÃO CRONOMÉTRICA  ✦";
            if (_confirmTitleLabel != null)
                _confirmTitleLabel.text = isDelete
                    ? (isNamedSave ? "APAGAR SAVE?" : $"APAGAR SLOT {slotIdx}?")
                    : $"SOBRESCREVER SLOT {slotIdx}?";
            if (_confirmHintLabel != null)
                _confirmHintLabel.text = isDelete
                    ? "[ENTER / F] confirmar exclusão   ·   [ESC] cancelar"
                    : "[ENTER / F] confirmar sobrescrita   ·   [ESC] cancelar";

            if (_confirmYesBtn != null)
            {
                _confirmYesBtn.text = isDelete
                    ? (isNamedSave ? "✕  APAGAR" : "✕  APAGAR SLOT")
                    : "✦  SOBRESCREVER";
                _confirmYesBtn.EnableInClassList("pd-save-confirm-btn--danger", isDelete);
                _confirmYesBtn.EnableInClassList("pd-save-confirm-btn--yes", !isDelete);
            }

            if (_confirmPreviewLabel != null)
            {
                SlotCardBinding match = null;
                if (!string.IsNullOrEmpty(overrideSlotName))
                {
                    for (int i = 0; i < _cardBindings.Count; i++)
                    {
                        var summary = _cardBindings[i].Summary;
                        if (summary != null && string.Equals(summary.SlotName, overrideSlotName, StringComparison.OrdinalIgnoreCase))
                        {
                            match = _cardBindings[i];
                            break;
                        }
                    }
                }
                if (match == null)
                {
                    for (int i = 0; i < _cardBindings.Count; i++)
                        if (_cardBindings[i].SlotIndex == slotIdx) { match = _cardBindings[i]; break; }
                }

                if (match != null && match.Summary != null && match.Summary.Exists)
                {
                    string loc = SaveSlotTextFormatter.FormatLocation(match.Summary.LocationLabel);
                    string ts = SaveSlotTextFormatter.FormatTimestamp(match.Summary.SavedAtIso);
                    string prefix = isDelete ? "Será removido:" : "Registro atual:";
                    _confirmPreviewLabel.text = $"{prefix} {match.Summary.HeroName} (Nv.{match.Summary.HeroLevel})\n{loc}  ·  {ts}";
                }
                else
                {
                    _confirmPreviewLabel.text = isDelete
                        ? (isNamedSave
                            ? "O registro salvo selecionado será apagado permanentemente."
                            : $"O registro salvo no Slot {slotIdx} será apagado permanentemente.")
                        : $"O registro anterior do Slot {slotIdx} será substituído pelo progresso atual.";
                }
            }

            _confirmScrim.style.display = DisplayStyle.Flex;
            _confirmScrim.BringToFront();
            if (_confirmBox != null)
            {
                if (Application.isPlaying && !PerformanceProfile.IsLowSpec)
                {
                    _confirmBox.AddToClassList("pd-save-confirm-box--entering");
                    _confirmBox.schedule.Execute(() => _confirmBox?.RemoveFromClassList("pd-save-confirm-box--entering")).ExecuteLater(16);
                }
                else
                {
                    _confirmBox.RemoveFromClassList("pd-save-confirm-box--entering");
                }
            }
        }

        private void HideConfirmDialog()
        {
            if (_confirmScrim != null)
                _confirmScrim.style.display = DisplayStyle.None;
        }

        private bool IsActiveCampaignSlot(SaveSlotSummary s)
        {
            if (_session == null || s == null || !s.Exists) return false;
            string currentCampaign = LocalJsonSaveRepository.SanitizeCampaignId(_session.CampaignId);
            string slotCampaign = LocalJsonSaveRepository.SanitizeCampaignId(s.CampaignId);
            if (!string.IsNullOrEmpty(currentCampaign) && !string.IsNullOrEmpty(slotCampaign))
                return string.Equals(currentCampaign, slotCampaign, StringComparison.OrdinalIgnoreCase);
            return _session.ActiveSaveSlot == s.SlotIndex && s.SlotIndex >= 1;
        }

        private void RefreshSlots(bool pickDefaultSelection = false)
        {
            if (_session == null || _slotsList == null) return;

            _slotsList.Clear();
            _slotIndexByRow.Clear();
            _slotExistsByRow.Clear();
            _slotNameByRow.Clear();
            _cardBindings.Clear();

            var summaries = _session.ListManualSaveSlots();
            var exists = new bool[summaries.Length];
            int occupiedCount = 0;
            for (int k = 0; k < summaries.Length; k++)
            {
                exists[k] = summaries[k].Exists;
                if (exists[k]) occupiedCount++;
            }

            if (_counterLabel != null)
                _counterLabel.text = $"{occupiedCount} / {summaries.Length} OCUPADOS";

            if (pickDefaultSelection) _selection.PickDefault(exists);

            for (int rowIndex = 0; rowIndex < summaries.Length; rowIndex++)
            {
                var s = summaries[rowIndex];
                int capturedRow = rowIndex;
                int slotIdx = s.SlotIndex;
                bool isCurrentCampaign = IsActiveCampaignSlot(s);

                var card = new VisualElement { name = $"SlotRow_{slotIdx}", pickingMode = PickingMode.Position };
                card.AddToClassList("pd-save-card");
                if (!s.Exists) card.AddToClassList("pd-save-card--empty");
                if (isCurrentCampaign) card.AddToClassList("pd-save-card--active-campaign");

                // Fundo de vidro interno contido estritamente dentro das bordas chanfradas do cartão
                var cardBg = new VisualElement { pickingMode = PickingMode.Ignore };
                cardBg.AddToClassList("pd-save-card-bg");
                card.Add(cardBg);

                // Camada Painter2D interna (brilho de seleção + onda de choque ao salvar/carregar)
                var vfxLayer = new VisualElement { pickingMode = PickingMode.Ignore };
                vfxLayer.AddToClassList("pd-save-card-vfx");
                vfxLayer.generateVisualContent += ctx => OnGenerateCardVfx(ctx, capturedRow);
                card.Add(vfxLayer);

                // Coluna 1: Índice Romano + Código do Slot
                var indexCol = new VisualElement { pickingMode = PickingMode.Ignore };
                indexCol.AddToClassList("pd-save-slot-index-col");
                var romanLbl = new Label(SaveSlotTextFormatter.ToRoman(slotIdx)) { pickingMode = PickingMode.Ignore };
                romanLbl.AddToClassList("pd-save-slot-roman");
                ApplyTitleFont(romanLbl);
                indexCol.Add(romanLbl);
                var codeLbl = new Label(SaveSlotTextFormatter.FormatSlotCode(slotIdx)) { pickingMode = PickingMode.Ignore };
                codeLbl.AddToClassList("pd-save-slot-code");
                indexCol.Add(codeLbl);
                card.Add(indexCol);

                var indicatorBar = new VisualElement { pickingMode = PickingMode.Ignore };
                indicatorBar.AddToClassList("pd-save-slot-indicator-bar");
                card.Add(indicatorBar);

                // Coluna 2: Medalhão 2D do Herói (ou emblema astrolábio em slot vazio)
                card.Add(BuildPortraitMedallion(s));

                // Coluna 3: Hierarquia Tipográfica Personalizada
                card.Add(BuildSlotInfoColumn(s, isCurrentCampaign));

                // Coluna 4: Ações SALVAR / CARREGAR / APAGAR
                var actionsCol = new VisualElement { pickingMode = PickingMode.Ignore };
                actionsCol.AddToClassList("pd-save-actions-col");

                var btnSave = new Button(() => RequestSave(slotIdx))
                {
                    name = "BtnSave",
                    text = s.Exists ? "✦  SALVAR" : "✦  GRAVAR",
                    focusable = false
                };
                btnSave.AddToClassList("pd-save-btn");
                btnSave.AddToClassList("pd-save-btn--save");
                actionsCol.Add(btnSave);

                var btnLoad = new Button(() =>
                {
                    if (!s.Exists) return;
                    LoadSlot(slotIdx);
                })
                {
                    name = "BtnLoad",
                    text = "CARREGAR",
                    focusable = false
                };
                btnLoad.AddToClassList("pd-save-btn");
                btnLoad.AddToClassList(s.Exists ? "pd-save-btn--load" : "pd-save-btn--disabled");
                btnLoad.SetEnabled(s.Exists);
                actionsCol.Add(btnLoad);

                var btnDelete = new Button(() =>
                {
                    if (!s.Exists) return;
                    RequestDelete(slotIdx);
                })
                {
                    name = "BtnDelete",
                    text = "✕",
                    tooltip = s.Exists ? $"Apagar Slot {slotIdx}" : "Slot vazio",
                    focusable = false
                };
                btnDelete.AddToClassList("pd-save-btn");
                btnDelete.AddToClassList(s.Exists ? "pd-save-btn--delete" : "pd-save-btn--delete-disabled");
                btnDelete.SetEnabled(s.Exists);
                actionsCol.Add(btnDelete);

                card.Add(actionsCol);

                // Moldura ornamental dedicada (1040×124 nativa) por cima das bordas do cartão
                var frameArt = new VisualElement { pickingMode = PickingMode.Ignore };
                frameArt.AddToClassList("pd-save-card-frame-art");
                if (_cardIdleFrameTex != null)
                    frameArt.style.backgroundImage = new StyleBackground(_cardIdleFrameTex);
                card.Add(frameArt);

                // Clique ou hover no cartão atualiza a seleção suavemente
                card.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    if (_selection.Index != capturedRow)
                    {
                        _selection.Select(capturedRow);
                        ApplySelectionVisual();
                        UpdateSelectedKeyHint();
                    }
                });

                _slotsList.Add(card);
                _slotIndexByRow.Add(slotIdx);
                _slotExistsByRow.Add(s.Exists);
                _cardBindings.Add(new SlotCardBinding
                {
                    SlotIndex = slotIdx,
                    Summary = s,
                    Card = card,
                    FrameArt = frameArt,
                    VfxLayer = vfxLayer,
                    SaveButton = btnSave,
                    LoadButton = btnLoad,
                    DeleteButton = btnDelete
                });
            }

            ApplySelectionVisual();
            UpdateSelectedKeyHint();
        }

        private VisualElement BuildPortraitMedallion(SaveSlotSummary s)
        {
            var wrap = new VisualElement { name = "SlotPortrait", pickingMode = PickingMode.Ignore };
            wrap.AddToClassList("pd-save-portrait-wrap");

            if (s.Exists)
            {
                Texture2D portrait = ResolveSlotPortrait(s);
                if (portrait != null)
                {
                    var img = new Image
                    {
                        name = "SlotPortraitImg",
                        image = portrait,
                        scaleMode = ScaleMode.ScaleToFit,
                        pickingMode = PickingMode.Ignore
                    };
                    img.AddToClassList("pd-save-portrait-img");
                    wrap.Add(img);
                }
                else if (_emblemTex != null)
                {
                    var fallback = new VisualElement { pickingMode = PickingMode.Ignore };
                    fallback.AddToClassList("pd-save-portrait-empty-icon");
                    fallback.style.backgroundImage = new StyleBackground(_emblemTex);
                    fallback.style.opacity = 0.9f;
                    wrap.Add(fallback);
                }
            }
            else if (_emblemTex != null)
            {
                var emptyIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                emptyIcon.AddToClassList("pd-save-portrait-empty-icon");
                emptyIcon.style.backgroundImage = new StyleBackground(_emblemTex);
                wrap.Add(emptyIcon);
            }

            return wrap;
        }

        private static VisualElement BuildSlotInfoColumn(SaveSlotSummary s, bool isCurrentCampaign)
        {
            var col = new VisualElement { name = "Info", pickingMode = PickingMode.Ignore };
            col.AddToClassList("pd-save-info-col");

            var nameRow = new VisualElement { pickingMode = PickingMode.Ignore };
            nameRow.AddToClassList("pd-save-name-row");

            if (s.Exists)
            {
                string heroDisplay = string.IsNullOrWhiteSpace(s.HeroName) ? "Viajante Cósmico" : s.HeroName;
                var nameLbl = new Label(heroDisplay) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("pd-save-hero-name");
                ApplyTitleFont(nameLbl);
                nameRow.Add(nameLbl);

                if (s.HeroLevel > 0)
                {
                    var lvPill = new VisualElement { name = "SlotLevelBadge", pickingMode = PickingMode.Ignore };
                    lvPill.AddToClassList("pd-save-level-pill");
                    var lvText = new Label($"NV.{s.HeroLevel}") { pickingMode = PickingMode.Ignore };
                    lvText.AddToClassList("pd-save-level-pill-text");
                    lvPill.Add(lvText);
                    nameRow.Add(lvPill);
                }

                if (isCurrentCampaign)
                    nameRow.Add(BuildCrestPill("✦ JOGO ATUAL", "pd-save-crest-pill--active", "pd-save-crest-text--active"));

                if (s.KorrLoyaltyEarned)
                    nameRow.Add(BuildCrestPill("★ LEALDADE KORR", "pd-save-crest-pill--loyalty", "pd-save-crest-text--loyalty"));
                else if (s.KorrCityAbandoned)
                    nameRow.Add(BuildCrestPill("◆ CIDADE ABANDONADA", "pd-save-crest-pill--abandoned", "pd-save-crest-text--abandoned"));

                col.Add(nameRow);

                var locRow = new VisualElement { pickingMode = PickingMode.Ignore };
                locRow.AddToClassList("pd-save-location-row");
                var glyph = CosmicUi.CosmicOurosIcon(16f, "save_slot_location_ouros");
                glyph.AddToClassList("pd-save-location-glyph");
                locRow.Add(glyph);
                var locLbl = new Label(SaveSlotTextFormatter.FormatLocation(s.LocationLabel)) { pickingMode = PickingMode.Ignore };
                locLbl.AddToClassList("pd-save-location-text");
                locRow.Add(locLbl);
                col.Add(locRow);

                var metaRow = new VisualElement { pickingMode = PickingMode.Ignore };
                metaRow.AddToClassList("pd-save-meta-row");

                metaRow.Add(BuildMetaChip($"◆  {SaveSlotTextFormatter.FormatTimestamp(s.SavedAtIso)}", isGold: false));

                if (s.SquadCount > 0)
                    metaRow.Add(BuildMetaChip(s.SquadCount == 1 ? "✦  1 HERÓI" : $"✦  {s.SquadCount} HERÓIS", isGold: false));

                if (s.CosmicDay > 0)
                    metaRow.Add(BuildMetaChip($"✦  DIA {s.CosmicDay}", isGold: false));

                if (s.Gold > 0)
                    metaRow.Add(BuildMetaChip($"✦  {s.Gold.ToString("N0", CultureInfo.InvariantCulture)}", isGold: true));

                col.Add(metaRow);
            }
            else
            {
                var emptyTitle = new Label("CRÔNICA VAZIA") { pickingMode = PickingMode.Ignore };
                emptyTitle.AddToClassList("pd-save-hero-name--empty");
                ApplyTitleFont(emptyTitle);
                nameRow.Add(emptyTitle);
                nameRow.Add(BuildCrestPill("SLOT DISPONÍVEL", "pd-save-crest-pill--empty", "pd-save-crest-text--empty"));
                col.Add(nameRow);

                var desc = new Label("Selecione e clique em GRAVAR (ou ENTER / F) para selar seu progresso neste slot.")
                {
                    pickingMode = PickingMode.Ignore
                };
                desc.AddToClassList("pd-save-empty-desc");
                col.Add(desc);
            }

            return col;
        }

        private static VisualElement BuildCrestPill(string text, string pillClass, string textClass)
        {
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.AddToClassList("pd-save-crest-pill");
            pill.AddToClassList(pillClass);
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList(textClass);
            pill.Add(lbl);
            return pill;
        }

        private static VisualElement BuildMetaChip(string text, bool isGold)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("pd-save-meta-chip");
            if (isGold) chip.AddToClassList("pd-save-meta-chip--gold");
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("pd-save-meta-text");
            if (isGold) lbl.AddToClassList("pd-save-meta-text--gold");
            chip.Add(lbl);
            return chip;
        }

        private void ApplySelectionVisual()
        {
            for (int i = 0; i < _cardBindings.Count; i++)
            {
                var b = _cardBindings[i];
                bool selected = i == _selection.Index;
                b.Card.EnableInClassList("pd-save-card--selected", selected);
                Texture2D frameTex = selected
                    ? (_cardSelectedFrameTex != null ? _cardSelectedFrameTex : _cardIdleFrameTex)
                    : _cardIdleFrameTex;
                if (b.FrameArt != null && frameTex != null)
                    b.FrameArt.style.backgroundImage = new StyleBackground(frameTex);
                b.VfxLayer?.MarkDirtyRepaint();
            }
            UpdateSelectedKeyHint();
        }

        private static Texture2D ResolveSlotPortrait(SaveSlotSummary s)
        {
            if (s == null || !s.Exists) return null;

            bool leaderIsAvatar = string.IsNullOrWhiteSpace(s.HeroUnitId)
                || string.Equals(s.HeroUnitId, PlanetDiscover.Core.Characters.AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase);
            if (leaderIsAvatar && !string.IsNullOrWhiteSpace(s.AvatarBodyPresetId))
            {
                string avatarPortraitId = CharacterPortraitCatalog.AvatarPortraitIdForPreset(s.AvatarBodyPresetId, s.HeroIsFemale);
                var byAvatar = CharacterPortraitView.LoadPreferred(avatarPortraitId);
                if (byAvatar != null) return byAvatar;
            }

            if (!string.IsNullOrWhiteSpace(s.HeroUnitId))
            {
                string unitAsset = CharacterPortraitCatalog.ResolveAssetName(s.HeroUnitId, s.HeroPortraitId, s.HeroIsFemale);
                var byUnit = CharacterPortraitView.LoadPreferred(unitAsset);
                if (byUnit != null) return byUnit;
            }

            if (!string.IsNullOrWhiteSpace(s.HeroName))
            {
                string nameAsset = CharacterPortraitCatalog.ResolveAssetName(s.HeroName, s.HeroPortraitId, s.HeroIsFemale);
                var byName = CharacterPortraitView.LoadPreferred(nameAsset);
                if (byName != null) return byName;
            }

            if (!string.IsNullOrWhiteSpace(s.HeroPortraitId))
            {
                var byPlayer = CharacterPortraitView.LoadPreferredPlayer(s.HeroPortraitId, s.HeroIsFemale);
                if (byPlayer != null) return byPlayer;
            }

            return CharacterPortraitView.LoadForDialogueSpeaker(s.HeroPortraitId, s.HeroName, fallbackToHero: true);
        }

        private static void ApplyTitleFont(VisualElement el)
        {
            if (el == null) return;
            var f = CosmicNameStyle.DisplayFont;
            if (f != null)
                el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        }

        private static void ApplyBodyFont(VisualElement el)
        {
            if (el == null) return;
            var f = PartyUiKit.BodyFont;
            if (f != null)
                el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        }

        // ---------------- VFX Painter2D ao vivo (30 Hz, zero alocações) ----------------

        private void StartVfxLoop()
        {
            if (!Application.isPlaying || PerformanceProfile.IsLowSpec || _backdrop == null) return;
            if (_vfxTicker == null)
                _vfxTicker = _backdrop.schedule.Execute(TickVfx).Every(33);
            else
                _vfxTicker.Resume();
        }

        private void StopVfxLoop()
        {
            _vfxTicker?.Pause();
        }

        private void TickVfx()
        {
            if (!_isOpen && !_isClosing) return;
            _vfxTime += 0.033f;

            if (_emblemHalo != null)
            {
                float haloScale = 1f + Mathf.Sin(_vfxTime * 2.4f) * 0.06f;
                _emblemHalo.style.scale = new Scale(new Vector3(haloScale, haloScale, 1f));
                _emblemHalo.style.opacity = 0.65f + Mathf.Sin(_vfxTime * 2.4f) * 0.25f;
            }

            _windowVfxLayer?.MarkDirtyRepaint();

            if (_selection.Index >= 0 && _selection.Index < _cardBindings.Count)
                _cardBindings[_selection.Index].VfxLayer?.MarkDirtyRepaint();

            if (_burstTimer >= 0f && _burstRowIndex >= 0 && _burstRowIndex < _cardBindings.Count)
            {
                _burstTimer += 0.033f;
                _cardBindings[_burstRowIndex].VfxLayer?.MarkDirtyRepaint();
                if (_burstTimer >= BurstAnimationDuration)
                {
                    int finishedRow = _burstRowIndex;
                    _burstTimer = -1f;
                    _burstRowIndex = -1;
                    if (finishedRow >= 0 && finishedRow < _cardBindings.Count)
                        _cardBindings[finishedRow].VfxLayer?.MarkDirtyRepaint();
                }
            }
        }

        private void OnGenerateWindowVfx(MeshGenerationContext ctx)
        {
            Rect r = _windowVfxLayer.contentRect;
            if (r.width < 16f || r.height < 16f) return;

            var p = ctx.painter2D;
            float t = _vfxTime;

            // 1) Halo aurora ciano/ouro suave no topo (atrás do cabeçalho)
            float cx = r.width * 0.5f;
            float topY = 58f;
            for (int ring = 0; ring < 3; ring++)
            {
                float rx = 240f + ring * 115f;
                float ry = 42f + ring * 18f;
                float alpha = (0.065f - ring * 0.018f) * (0.85f + 0.15f * Mathf.Sin(t * 1.8f + ring));
                p.fillColor = ring == 0
                    ? new Color(0.28f, 0.86f, 1.00f, alpha)
                    : new Color(0.95f, 0.78f, 0.34f, alpha * 0.75f);
                p.BeginPath();
                const int segs = 28;
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    Vector2 pt = new Vector2(cx + Mathf.Cos(a) * rx, topY + Mathf.Sin(a) * ry);
                    if (s == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.ClosePath();
                p.Fill();
            }

            // 2) Varredura luminosa fina percorrendo as bordas internas superior e inferior
            float sweep = Mathf.Repeat(t * 0.22f, 1f);
            float sx = Mathf.Lerp(40f, r.width - 40f, sweep);
            float sweepHalf = 140f;
            p.lineWidth = 2f;
            p.strokeColor = new Color(0.45f, 0.92f, 1.00f, 0.48f);
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Max(20f, sx - sweepHalf), 2f));
            p.LineTo(new Vector2(Mathf.Min(r.width - 20f, sx + sweepHalf), 2f));
            p.Stroke();

            float sxBot = Mathf.Lerp(r.width - 40f, 40f, sweep);
            p.strokeColor = new Color(0.98f, 0.82f, 0.38f, 0.42f);
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Max(20f, sxBot - sweepHalf), r.height - 2f));
            p.LineTo(new Vector2(Mathf.Min(r.width - 20f, sxBot + sweepHalf), r.height - 2f));
            p.Stroke();

            // 3) Poeira estelar flutuante discreta (16 pontos determinísticos, zero alocação)
            const int moteCount = 16;
            for (int i = 0; i < moteCount; i++)
            {
                float seedA = (i * 0.3713f) % 1f;
                float seedB = (i * 0.6180f) % 1f;
                float mx = r.width * (0.04f + seedA * 0.92f) + Mathf.Sin(t * (0.55f + seedB * 0.4f) + i) * 10f;
                float my = r.height * Mathf.Repeat(seedB - t * (0.015f + (i % 4) * 0.004f), 1f);
                float tw = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(t * (2.1f + (i % 5) * 0.4f) + i * 1.7f));
                float radius = (i % 3 == 0) ? 2.1f : 1.3f;
                p.fillColor = (i % 2 == 0)
                    ? new Color(0.46f, 0.92f, 1.00f, 0.34f * tw)
                    : new Color(1.00f, 0.86f, 0.48f, 0.32f * tw);
                p.BeginPath();
                p.Arc(new Vector2(mx, my), radius, 0f, 360f);
                p.Fill();
            }
        }

        private void OnGenerateCardVfx(MeshGenerationContext ctx, int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _cardBindings.Count) return;
            var layer = _cardBindings[rowIndex].VfxLayer;
            if (layer == null) return;
            Rect r = layer.contentRect;
            if (r.width < 12f || r.height < 12f) return;

            var p = ctx.painter2D;
            bool selected = rowIndex == _selection.Index;
            float t = _vfxTime;

            if (selected)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.1f);

                // Aura quente dourada suave no lado esquerdo (atrás do medalhão e índice romano)
                p.fillColor = new Color(0.98f, 0.78f, 0.30f, 0.06f + pulse * 0.045f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(r.width * 0.36f, 0f));
                p.LineTo(new Vector2(r.width * 0.24f, r.height));
                p.LineTo(new Vector2(0f, r.height));
                p.ClosePath();
                p.Fill();

                // Reflexo diagonal de vidro cósmico deslizando suavemente sobre o cartão selecionado
                float sheenPos = Mathf.Repeat(t * 0.34f, 1.6f) - 0.3f;
                if (sheenPos > -0.25f && sheenPos < 1.25f)
                {
                    float x0 = r.width * sheenPos;
                    float band = 86f;
                    p.fillColor = new Color(0.75f, 0.95f, 1.00f, 0.055f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(x0, 0f));
                    p.LineTo(new Vector2(x0 + band, 0f));
                    p.LineTo(new Vector2(x0 + band - 42f, r.height));
                    p.LineTo(new Vector2(x0 - 42f, r.height));
                    p.ClosePath();
                    p.Fill();
                }

                // Filamento energético fino superior e inferior
                p.lineWidth = 1.6f;
                p.strokeColor = new Color(1.00f, 0.86f, 0.42f, 0.42f + pulse * 0.28f);
                p.BeginPath();
                p.MoveTo(new Vector2(28f, 3f));
                p.LineTo(new Vector2(r.width - 28f, 3f));
                p.Stroke();
            }

            // Onda de choque luminosa ao salvar ou carregar este slot
            if (_burstRowIndex == rowIndex && _burstTimer >= 0f && _burstTimer < BurstAnimationDuration)
            {
                float progress = Mathf.Clamp01(_burstTimer / BurstAnimationDuration);
                float inv = 1f - progress;
                Color primary = _burstIsLoad
                    ? new Color(0.32f, 0.90f, 1.00f, 1f)
                    : new Color(0.28f, 0.96f, 0.72f, 1f);
                Color gold = new Color(1.00f, 0.88f, 0.46f, 1f);

                // Flash suave no cartão
                p.fillColor = new Color(primary.r, primary.g, primary.b, 0.26f * inv * inv);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(r.width, 0f));
                p.LineTo(new Vector2(r.width, r.height));
                p.LineTo(new Vector2(0f, r.height));
                p.ClosePath();
                p.Fill();

                // Feixe de luz expandindo da esquerda para a direita
                float waveX = r.width * progress;
                float bandW = 110f * inv + 24f;
                p.fillColor = new Color(gold.r, gold.g, gold.b, 0.34f * inv);
                p.BeginPath();
                p.MoveTo(new Vector2(waveX - bandW * 0.5f, 0f));
                p.LineTo(new Vector2(waveX + bandW * 0.5f, 0f));
                p.LineTo(new Vector2(waveX + bandW * 0.3f, r.height));
                p.LineTo(new Vector2(waveX - bandW * 0.7f, r.height));
                p.ClosePath();
                p.Fill();

                // Contorno energizado pulsante
                p.lineWidth = 2.6f * inv + 0.8f;
                p.strokeColor = new Color(primary.r, primary.g, primary.b, 0.88f * inv);
                p.BeginPath();
                p.MoveTo(new Vector2(6f, 4f));
                p.LineTo(new Vector2(r.width - 6f, 4f));
                p.LineTo(new Vector2(r.width - 6f, r.height - 4f));
                p.LineTo(new Vector2(6f, r.height - 4f));
                p.ClosePath();
                p.Stroke();
            }
        }
    }
}
