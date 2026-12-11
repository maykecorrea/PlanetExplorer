using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum SaveLoadOperation
    {
        Save = 0,
        Load = 1
    }

    /// <summary>
    /// Dados estruturados do Modal Alert AAA de Salvar / Carregar Jogo (sucesso ou erro).
    /// Mantido em classe pura para testes unitários EditMode e formatação consistente em PT-BR/EN.
    /// </summary>
    public sealed class SaveLoadAlertPayload
    {
        public SaveLoadOperation Operation;
        public bool Success;
        public int SlotIndex;
        public string Kicker;
        public string Title;
        public string Message;
        public string SlotBadge;
        public string HeroLine;
        public string DetailLine;
        public string ActionButtonLabel;
        public string KeyHintLabel;
    }

    /// <summary>
    /// Modal Alert Cósmico AAA para feedback imediato ao Salvar ou Carregar um jogo (Sucesso ou Falha):
    /// - Arte dedicada em <c>Resources/Textures/UI/SaveSlots/</c>: molduras metálicas esculpidas distintas para
    ///   Sucesso (<c>frame_saveload_alert_success</c>) e Erro (<c>frame_saveload_alert_error</c>), e brasões
    ///   cristalinos luminosos (<c>icon_saveload_success_crest</c> e <c>icon_saveload_error_crest</c>);
    /// - VFX Painter2D ao vivo (30 Hz): explosão radial de raios estelares e ondas de choque na abertura,
    ///   anéis astrolábio giratórios atrás do brasão e partículas cósmicas / brasas flutuantes;
    /// - SortingOrder 9985 (sempre acima de <see cref="SaveSlotsModalPanel"/> 9960 e <see cref="CheckpointBannerUI"/> 9970);
    /// - Funciona tanto sobre o painel de 4 slots quanto em chamadas globais (Menu de Opções / Tela Inicial)
    ///   com fechamento limpo por clique ou [ENTER / ESPAÇO / F / ESC] sem vazar input no mesmo frame.
    /// </summary>
    public sealed class SaveLoadAlertModal : MonoBehaviour
    {
        public const int ModalSortingOrder = 9985;
        public const string StyleSheetResource = "UI/SaveLoadAlertModal";
        public const string SuccessFrameArtResource = "Textures/UI/SaveSlots/frame_saveload_alert_success";
        public const string ErrorFrameArtResource = "Textures/UI/SaveSlots/frame_saveload_alert_error";
        public const string SuccessCrestArtResource = "Textures/UI/SaveSlots/icon_saveload_success_crest";
        public const string ErrorCrestArtResource = "Textures/UI/SaveSlots/icon_saveload_error_crest";

        private const float CloseAnimationDuration = 0.16f;
        private const float EntryBurstDuration = 0.85f;

        private static SaveLoadAlertModal _instance;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;

        private Texture2D _successFrameTex;
        private Texture2D _errorFrameTex;
        private Texture2D _successCrestTex;
        private Texture2D _errorCrestTex;

        private VisualElement _scrim;
        private VisualElement _vfxLayer;
        private VisualElement _window;
        private VisualElement _frameArt;
        private VisualElement _crestAura;
        private VisualElement _crestIcon;
        private Label _kickerLabel;
        private Label _titleLabel;
        private Label _messageLabel;
        private VisualElement _telemetryBox;
        private VisualElement _telemetryTop;
        private Label _slotPillLabel;
        private Label _heroPillLabel;
        private Label _detailLabel;
        private Button _actionButton;
        private Label _keyHintLabel;

        private SaveLoadAlertPayload _activePayload;
        private Action _onDismissed;
        private bool _built;
        private bool _isOpen;
        private bool _isClosing;
        private float _closeTimer;
        private int _openedFrame = -1;

        private IVisualElementScheduledItem _vfxTicker;
        private float _vfxTime;

        public bool IsOpen => _isOpen;
        public bool IsVisibleOrClosing => _isOpen || _isClosing;

        /// <summary>True enquanto qualquer Modal Alert de Save/Load estiver aberto ou fechando.</summary>
        public static bool IsAnyOpen => _instance != null && _instance.IsVisibleOrClosing;

        /// <summary>Frame em que o último alerta foi dispensado (impede ESC/ENTER de vazar ao painel de trás).</summary>
        public static int LastDismissedFrame { get; private set; } = -999;

        /// <summary>
        /// Constrói um payload AAA formatado, localizado (PT-BR / EN) e sanitizado via <see cref="SaveSlotTextFormatter"/>.
        /// </summary>
        public static SaveLoadAlertPayload BuildPayload(
            SaveLoadOperation operation,
            bool success,
            int slotIndex,
            string rawMessage,
            SaveSlotSummary summary = null,
            string fallbackLocationLabel = null,
            bool? portugueseOverride = null)
        {
            bool pt = portugueseOverride ?? LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            bool isSave = operation == SaveLoadOperation.Save;

            string kicker;
            string title;
            string buttonLabel;
            if (success)
            {
                kicker = isSave
                    ? (pt ? "✦  CRÔNICA SINCRONIZADA  ✦" : "✦  CHRONICLE SYNCHRONIZED  ✦")
                    : (pt ? "✦  MEMÓRIA RESTAURADA  ✦" : "✦  MEMORY RESTORED  ✦");
                title = isSave
                    ? (pt ? "JOGO SALVO COM SUCESSO!" : "GAME SAVED SUCCESSFULLY!")
                    : (pt ? "JOGO CARREGADO COM SUCESSO!" : "GAME LOADED SUCCESSFULLY!");
                buttonLabel = isSave
                    ? (pt ? "✦  CONTINUAR" : "✦  CONTINUE")
                    : (pt ? "✦  CONTINUAR JORNADA" : "✦  RESUME JOURNEY");
            }
            else
            {
                kicker = pt ? "⚠  ALERTA DE SINCRONIZAÇÃO  ⚠" : "⚠  SYNCHRONIZATION ALERT  ⚠";
                title = isSave
                    ? (pt ? "NÃO FOI POSSÍVEL SALVAR" : "FAILED TO SAVE GAME")
                    : (pt ? "NÃO FOI POSSÍVEL CARREGAR" : "FAILED TO LOAD GAME");
                buttonLabel = pt ? "✕  ENTENDIDO" : "✕  UNDERSTOOD";
            }

            string cleanMsg = !string.IsNullOrWhiteSpace(rawMessage)
                ? SaveSlotTextFormatter.FormatStatusMessage(rawMessage)
                : (success
                    ? (isSave
                        ? (pt ? "Seu progresso foi gravado com segurança no cofre crônico." : "Your progress has been securely archived in the chronicle vault.")
                        : (pt ? "O registro salvo foi restaurado integralmente." : "Your saved chronicle has been fully restored."))
                    : (isSave
                        ? (pt ? "Ocorreu um erro ao gravar os dados deste slot. Tente novamente." : "An error occurred while writing this save slot. Please try again.")
                        : (pt ? "Não foi possível ler os dados deste slot ou ele ainda está vazio." : "Unable to read this save slot or it is still empty.")));

            string slotBadge = slotIndex >= 1
                ? $"{SaveSlotTextFormatter.FormatSlotCode(slotIndex)}  ·  {SaveSlotTextFormatter.ToRoman(slotIndex)}"
                : (pt ? "CHECKPOINT" : "CHECKPOINT");

            string heroLine = string.Empty;
            string detailLine = string.Empty;

            if (success)
            {
                if (summary != null && summary.Exists)
                {
                    string hName = string.IsNullOrWhiteSpace(summary.HeroName) ? (pt ? "Herói" : "Hero") : summary.HeroName;
                    string lvlPrefix = pt ? "Nv." : "Lv.";
                    heroLine = $"{hName}  ·  {lvlPrefix} {Mathf.Max(1, summary.HeroLevel)}";

                    string cleanLoc = SaveSlotTextFormatter.FormatLocation(
                        !string.IsNullOrWhiteSpace(summary.LocationLabel) ? summary.LocationLabel : fallbackLocationLabel);
                    string cleanTs = SaveSlotTextFormatter.FormatTimestamp(summary.SavedAtIso);
                    detailLine = !string.IsNullOrWhiteSpace(cleanTs)
                        ? $"◈  {cleanLoc}   ·   ◷  {cleanTs}"
                        : $"◈  {cleanLoc}";
                }
                else
                {
                    string cleanLoc = SaveSlotTextFormatter.FormatLocation(fallbackLocationLabel);
                    heroLine = pt ? "Progresso Sincronizado" : "Progress Synchronized";
                    detailLine = $"◈  {cleanLoc}";
                }
            }
            else
            {
                heroLine = isSave
                    ? (pt ? "Gravação não concluída" : "Save could not be completed")
                    : (pt ? "Carregamento interrompido" : "Load could not be completed");
                detailLine = isSave
                    ? (pt ? "Verifique o slot selecionado ou tente salvar novamente em outro slot livre."
                          : "Check the selected slot or try saving again in another available slot.")
                    : (pt ? "Escolha um slot ocupado ou salve seu progresso atual antes de carregar."
                          : "Choose an occupied slot or save your current progress before loading.");
            }

            string keyHint = pt
                ? "[ENTER / ESPAÇO / ESC]  fechar alerta"
                : "[ENTER / SPACE / ESC]  dismiss alert";

            return new SaveLoadAlertPayload
            {
                Operation = operation,
                Success = success,
                SlotIndex = slotIndex,
                Kicker = kicker,
                Title = title,
                Message = cleanMsg,
                SlotBadge = slotBadge,
                HeroLine = heroLine,
                DetailLine = detailLine,
                ActionButtonLabel = buttonLabel,
                KeyHintLabel = keyHint
            };
        }

        /// <summary>Exibe o Modal Alert AAA globalmente (criando o host sob demanda).</summary>
        public static SaveLoadAlertModal Show(SaveLoadAlertPayload payload, Action onDismissed = null)
        {
            if (payload == null) return null;
            var inst = EnsureInstance();
            if (inst == null) return null;
            inst.ShowInternal(payload, onDismissed);
            return inst;
        }

        public static SaveLoadAlertModal ShowSaveResult(
            bool success,
            int slotIndex,
            string rawMessage,
            SaveSlotSummary summary = null,
            string fallbackLocationLabel = null,
            Action onDismissed = null)
        {
            return Show(BuildPayload(SaveLoadOperation.Save, success, slotIndex, rawMessage, summary, fallbackLocationLabel), onDismissed);
        }

        public static SaveLoadAlertModal ShowLoadResult(
            bool success,
            int slotIndex,
            string rawMessage,
            SaveSlotSummary summary = null,
            string fallbackLocationLabel = null,
            Action onDismissed = null)
        {
            return Show(BuildPayload(SaveLoadOperation.Load, success, slotIndex, rawMessage, summary, fallbackLocationLabel), onDismissed);
        }

        public static void DismissIfOpen()
        {
            if (_instance != null && _instance.IsOpen)
                _instance.Dismiss();
        }

        private static SaveLoadAlertModal EnsureInstance()
        {
            if (_instance != null) return _instance;
            var existing = FindFirstObjectByType<SaveLoadAlertModal>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }
            var host = new GameObject("SaveLoadAlertModal_Host");
            if (Application.isPlaying)
                DontDestroyOnLoad(host);
            _instance = host.AddComponent<SaveLoadAlertModal>();
            return _instance;
        }

        private void ShowInternal(SaveLoadAlertPayload payload, Action onDismissed)
        {
            _activePayload = payload;
            _onDismissed = onDismissed;

            EnsureUi();
            if (_scrim == null || _window == null) return;

            _openedFrame = Time.frameCount;
            _isClosing = false;
            _closeTimer = 0f;
            _isOpen = true;
            _vfxTime = 0f;

            ApplyPayloadToView(payload);

            _scrim.RemoveFromClassList("pd-sl-scrim--closing");
            _scrim.style.display = DisplayStyle.Flex;
            _scrim.BringToFront();
            UIInputBlocker.RegisterPickArea(_scrim);

            _window.RemoveFromClassList("pd-sl-window--closing");
            if (Application.isPlaying && !PerformanceProfile.IsLowSpec)
            {
                _scrim.AddToClassList("pd-sl-scrim--entering");
                _window.AddToClassList("pd-sl-window--entering");
                _window.schedule.Execute(() =>
                {
                    _scrim?.RemoveFromClassList("pd-sl-scrim--entering");
                    _window?.RemoveFromClassList("pd-sl-window--entering");
                }).ExecuteLater(16);
            }
            else
            {
                _scrim.RemoveFromClassList("pd-sl-scrim--entering");
                _window.RemoveFromClassList("pd-sl-window--entering");
            }

            GameCursorTheme.SetUiPointerRequired("save-load-alert", true);
            SfxBus.RaisePanel("save-load-alert", true);
            StartVfxLoop();
            _vfxLayer?.MarkDirtyRepaint();
        }

        public void Dismiss()
        {
            if (!_isOpen) return;
            _isOpen = false;
            LastDismissedFrame = Time.frameCount;
            GameCursorTheme.SetUiPointerRequired("save-load-alert", false);
            SfxBus.RaisePanel("save-load-alert", false);

            if (_scrim != null && Application.isPlaying && !PerformanceProfile.IsLowSpec)
            {
                _isClosing = true;
                _closeTimer = CloseAnimationDuration;
                _scrim.AddToClassList("pd-sl-scrim--closing");
                _window?.AddToClassList("pd-sl-window--closing");
            }
            else
            {
                FinishHideImmediate();
            }

            var cb = _onDismissed;
            _onDismissed = null;
            cb?.Invoke();
        }

        private void FinishHideImmediate()
        {
            _isClosing = false;
            _closeTimer = 0f;
            StopVfxLoop();
            if (_scrim != null)
            {
                _scrim.style.display = DisplayStyle.None;
                _scrim.RemoveFromClassList("pd-sl-scrim--closing");
                _scrim.RemoveFromClassList("pd-sl-scrim--entering");
                _window?.RemoveFromClassList("pd-sl-window--closing");
                _window?.RemoveFromClassList("pd-sl-window--entering");
                UIInputBlocker.UnregisterPickArea(_scrim);
            }
        }

        private void ApplyPayloadToView(SaveLoadAlertPayload p)
        {
            _window.RemoveFromClassList("pd-sl-window--save-ok");
            _window.RemoveFromClassList("pd-sl-window--load-ok");
            _window.RemoveFromClassList("pd-sl-window--error");

            _actionButton.RemoveFromClassList("pd-sl-btn--save-ok");
            _actionButton.RemoveFromClassList("pd-sl-btn--load-ok");
            _actionButton.RemoveFromClassList("pd-sl-btn--error");

            if (!p.Success)
            {
                _window.AddToClassList("pd-sl-window--error");
                _actionButton.AddToClassList("pd-sl-btn--error");
            }
            else if (p.Operation == SaveLoadOperation.Load)
            {
                _window.AddToClassList("pd-sl-window--load-ok");
                _actionButton.AddToClassList("pd-sl-btn--load-ok");
            }
            else
            {
                _window.AddToClassList("pd-sl-window--save-ok");
                _actionButton.AddToClassList("pd-sl-btn--save-ok");
            }

            Texture2D frameTex = p.Success ? _successFrameTex : _errorFrameTex;
            if (_frameArt != null)
            {
                _frameArt.style.backgroundImage = frameTex != null ? new StyleBackground(frameTex) : StyleKeyword.None;
                _frameArt.style.display = frameTex != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            Texture2D crestTex = p.Success ? _successCrestTex : _errorCrestTex;
            if (_crestIcon != null)
                _crestIcon.style.backgroundImage = crestTex != null ? new StyleBackground(crestTex) : StyleKeyword.None;

            if (_kickerLabel != null) _kickerLabel.text = p.Kicker ?? string.Empty;
            if (_titleLabel != null) _titleLabel.text = p.Title ?? string.Empty;
            if (_messageLabel != null) _messageLabel.text = p.Message ?? string.Empty;
            if (_slotPillLabel != null)
            {
                _slotPillLabel.text = p.SlotBadge ?? string.Empty;
                _slotPillLabel.style.display = string.IsNullOrWhiteSpace(p.SlotBadge) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_heroPillLabel != null)
            {
                _heroPillLabel.text = p.HeroLine ?? string.Empty;
                _heroPillLabel.style.display = string.IsNullOrWhiteSpace(p.HeroLine) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_detailLabel != null)
            {
                _detailLabel.text = p.DetailLine ?? string.Empty;
                _detailLabel.style.display = string.IsNullOrWhiteSpace(p.DetailLine) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_telemetryBox != null)
            {
                bool hasAny = !string.IsNullOrWhiteSpace(p.SlotBadge) || !string.IsNullOrWhiteSpace(p.HeroLine) || !string.IsNullOrWhiteSpace(p.DetailLine);
                _telemetryBox.style.display = hasAny ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_actionButton != null) _actionButton.text = p.ActionButtonLabel ?? "CONTINUAR";
            if (_keyHintLabel != null) _keyHintLabel.text = p.KeyHintLabel ?? string.Empty;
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

            if (!_isOpen) return;
            if (Time.frameCount <= _openedFrame) return;

            var kb = Keyboard.current;
            bool spacePressed = kb != null && kb.spaceKey.wasPressedThisFrame;
            if (DesktopInputRouter.WasCloseModalPressed()
                || DesktopInputRouter.WasInteractOrConfirmPressed()
                || spacePressed)
            {
                Dismiss();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            StopVfxLoop();
            GameCursorTheme.SetUiPointerRequired("save-load-alert", false);
            if (_scrim != null)
            {
                UIInputBlocker.UnregisterPickArea(_scrim);
                _scrim.RemoveFromHierarchy();
                _scrim = null;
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
            if (_built && _scrim != null && _docGo != null) return;

            UguiEventSystemBootstrap.Ensure();
            LoadVisualAssets();

            _docGo = new GameObject("SaveLoadAlertModal_UIDoc");
            if (Application.isPlaying)
                DontDestroyOnLoad(_docGo);
            else if (gameObject.scene.IsValid())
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

            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("pd-sl-root");
            if (_sheet != null) root.styleSheets.Add(_sheet);
            UIInputBlocker.RegisterPanelRoot(root);

            _scrim = new VisualElement { name = "SaveLoadAlertScrim", pickingMode = PickingMode.Position };
            _scrim.AddToClassList("pd-sl-scrim");
            _scrim.style.display = DisplayStyle.None;
            // Clique fora do cartão também fecha o alerta de forma confortável
            _scrim.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == _scrim && Time.frameCount > _openedFrame)
                    Dismiss();
            });
            root.Add(_scrim);

            _vfxLayer = new VisualElement { name = "SaveLoadAlertVfx", pickingMode = PickingMode.Ignore };
            _vfxLayer.AddToClassList("pd-sl-vfx-layer");
            _vfxLayer.generateVisualContent += OnGenerateAlertVfx;
            _scrim.Add(_vfxLayer);

            _window = new VisualElement { name = "SaveLoadAlertWindow", pickingMode = PickingMode.Position };
            _window.AddToClassList("pd-sl-window");
            _scrim.Add(_window);

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-sl-bg");
            _window.Add(bg);

            var innerGlow = new VisualElement { pickingMode = PickingMode.Ignore };
            innerGlow.AddToClassList("pd-sl-inner-glow");
            _window.Add(innerGlow);

            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            content.AddToClassList("pd-sl-content");

            _kickerLabel = new Label("") { name = "AlertKicker", pickingMode = PickingMode.Ignore };
            _kickerLabel.AddToClassList("pd-sl-kicker");
            ApplyBodyFont(_kickerLabel);
            content.Add(_kickerLabel);

            var crestWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            crestWrap.AddToClassList("pd-sl-crest-wrap");
            _crestAura = new VisualElement { pickingMode = PickingMode.Ignore };
            _crestAura.AddToClassList("pd-sl-crest-aura");
            crestWrap.Add(_crestAura);
            _crestIcon = new VisualElement { name = "AlertCrestIcon", pickingMode = PickingMode.Ignore };
            _crestIcon.AddToClassList("pd-sl-crest-icon");
            crestWrap.Add(_crestIcon);
            content.Add(crestWrap);

            _titleLabel = new Label("") { name = "AlertTitle", pickingMode = PickingMode.Ignore };
            _titleLabel.AddToClassList("pd-sl-title");
            ApplyTitleFont(_titleLabel);
            content.Add(_titleLabel);

            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("pd-sl-divider");
            var wingL = new VisualElement { pickingMode = PickingMode.Ignore }; wingL.AddToClassList("pd-sl-divider-wing");
            var beamL = new VisualElement { pickingMode = PickingMode.Ignore }; beamL.AddToClassList("pd-sl-divider-beam");
            var gem = new VisualElement { pickingMode = PickingMode.Ignore }; gem.AddToClassList("pd-sl-divider-gem");
            var beamR = new VisualElement { pickingMode = PickingMode.Ignore }; beamR.AddToClassList("pd-sl-divider-beam");
            var wingR = new VisualElement { pickingMode = PickingMode.Ignore }; wingR.AddToClassList("pd-sl-divider-wing");
            div.Add(wingL); div.Add(beamL); div.Add(gem); div.Add(beamR); div.Add(wingR);
            content.Add(div);

            _messageLabel = new Label("") { name = "AlertMessage", pickingMode = PickingMode.Ignore };
            _messageLabel.AddToClassList("pd-sl-message");
            ApplyBodyFont(_messageLabel);
            content.Add(_messageLabel);

            _telemetryBox = new VisualElement { name = "AlertTelemetry", pickingMode = PickingMode.Ignore };
            _telemetryBox.AddToClassList("pd-sl-telemetry");
            _telemetryTop = new VisualElement { pickingMode = PickingMode.Ignore };
            _telemetryTop.AddToClassList("pd-sl-telemetry-top");
            _slotPillLabel = new Label("") { name = "AlertSlotPill", pickingMode = PickingMode.Ignore };
            _slotPillLabel.AddToClassList("pd-sl-slot-pill");
            ApplyBodyFont(_slotPillLabel);
            _telemetryTop.Add(_slotPillLabel);
            _heroPillLabel = new Label("") { name = "AlertHeroPill", pickingMode = PickingMode.Ignore };
            _heroPillLabel.AddToClassList("pd-sl-hero-pill");
            ApplyBodyFont(_heroPillLabel);
            _telemetryTop.Add(_heroPillLabel);
            _telemetryBox.Add(_telemetryTop);

            _detailLabel = new Label("") { name = "AlertDetailLine", pickingMode = PickingMode.Ignore };
            _detailLabel.AddToClassList("pd-sl-detail-line");
            ApplyBodyFont(_detailLabel);
            _telemetryBox.Add(_detailLabel);
            content.Add(_telemetryBox);

            var actions = new VisualElement { pickingMode = PickingMode.Ignore };
            actions.AddToClassList("pd-sl-actions");
            _actionButton = new Button(Dismiss) { name = "BtnAlertOk", text = "✦  CONTINUAR", focusable = false };
            _actionButton.AddToClassList("pd-sl-btn");
            ApplyBodyFont(_actionButton);
            actions.Add(_actionButton);

            _keyHintLabel = new Label("") { name = "AlertKeyHint", pickingMode = PickingMode.Ignore };
            _keyHintLabel.AddToClassList("pd-sl-keyhint");
            ApplyBodyFont(_keyHintLabel);
            actions.Add(_keyHintLabel);
            content.Add(actions);

            _window.Add(content);

            _frameArt = new VisualElement { name = "AlertFrameArt", pickingMode = PickingMode.Ignore };
            _frameArt.AddToClassList("pd-sl-frame-art");
            _window.Add(_frameArt);

            _built = true;
        }

        private void LoadVisualAssets()
        {
            if (_sheet == null) _sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (_successFrameTex == null) _successFrameTex = Resources.Load<Texture2D>(SuccessFrameArtResource);
            if (_errorFrameTex == null) _errorFrameTex = Resources.Load<Texture2D>(ErrorFrameArtResource);
            if (_successCrestTex == null) _successCrestTex = Resources.Load<Texture2D>(SuccessCrestArtResource);
            if (_errorCrestTex == null) _errorCrestTex = Resources.Load<Texture2D>(ErrorCrestArtResource);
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

        // ---------------- VFX Cósmico AAA em Painter2D (30 Hz) ----------------

        private void StartVfxLoop()
        {
            if (!Application.isPlaying || PerformanceProfile.IsLowSpec || _scrim == null) return;
            if (_vfxTicker == null)
                _vfxTicker = _scrim.schedule.Execute(TickVfx).Every(33);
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

            if (_crestAura != null)
            {
                float pulse = 1f + Mathf.Sin(_vfxTime * 3.4f) * 0.08f;
                _crestAura.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
                _crestAura.style.opacity = 0.62f + Mathf.Sin(_vfxTime * 3.4f) * 0.28f;
            }
            if (_crestIcon != null)
            {
                float pop = _vfxTime < 0.35f
                    ? Mathf.Lerp(0.76f, 1.04f, _vfxTime / 0.35f)
                    : 1f + Mathf.Sin(_vfxTime * 2.2f) * 0.025f;
                _crestIcon.style.scale = new Scale(new Vector3(pop, pop, 1f));
            }

            _vfxLayer?.MarkDirtyRepaint();
        }

        private void OnGenerateAlertVfx(MeshGenerationContext ctx)
        {
            if (_vfxLayer == null || _activePayload == null) return;
            Rect r = _vfxLayer.contentRect;
            if (r.width < 32f || r.height < 32f) return;

            var p = ctx.painter2D;
            float t = _vfxTime;
            bool ok = _activePayload.Success;
            bool isLoad = _activePayload.Operation == SaveLoadOperation.Load;

            Color primary = !ok
                ? new Color(1.00f, 0.34f, 0.24f, 1f)
                : (isLoad ? new Color(0.30f, 0.88f, 1.00f, 1f) : new Color(0.24f, 0.96f, 0.72f, 1f));
            Color secondary = !ok
                ? new Color(1.00f, 0.68f, 0.24f, 1f)
                : new Color(1.00f, 0.86f, 0.42f, 1f);

            Vector2 center = new Vector2(r.width * 0.5f, r.height * 0.5f);

            // 1) Halo cósmico radial atrás do modal
            float breathe = 0.88f + 0.12f * Mathf.Sin(t * 2.3f);
            for (int ring = 0; ring < 3; ring++)
            {
                float rx = (340f + ring * 105f) * breathe;
                float ry = (210f + ring * 72f) * breathe;
                float a = (0.12f - ring * 0.032f);
                p.fillColor = ring == 1
                    ? new Color(secondary.r, secondary.g, secondary.b, a * 0.72f)
                    : new Color(primary.r, primary.g, primary.b, a);
                p.BeginPath();
                const int segs = 36;
                for (int s = 0; s <= segs; s++)
                {
                    float ang = (s / (float)segs) * Mathf.PI * 2f;
                    Vector2 pt = new Vector2(center.x + Mathf.Cos(ang) * rx, center.y + Mathf.Sin(ang) * ry);
                    if (s == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.ClosePath();
                p.Fill();
            }

            // 2) Explosão cósmica de raios de luz atrás do modal (mais intensa na abertura, permanece radiante)
            float burst = Mathf.Clamp01(1f - t / EntryBurstDuration);
            int rayCount = ok ? 16 : 12;
            float baseRot = t * (ok ? 0.16f : -0.10f);
            for (int i = 0; i < rayCount; i++)
            {
                float ang = baseRot + (i / (float)rayCount) * Mathf.PI * 2f;
                float halfSpread = (i % 2 == 0) ? 0.055f : 0.030f;
                float len = (i % 2 == 0 ? 485f : 385f) * (0.94f + 0.28f * burst + 0.04f * Mathf.Sin(t * 2.7f + i));
                Color rc = (i % 2 == 0) ? primary : secondary;
                float alpha = (0.045f + 0.13f * burst * burst) * (i % 2 == 0 ? 1f : 0.8f);

                p.fillColor = new Color(rc.r, rc.g, rc.b, alpha);
                p.BeginPath();
                p.MoveTo(center);
                p.LineTo(center + new Vector2(Mathf.Cos(ang - halfSpread) * len, Mathf.Sin(ang - halfSpread) * len * 0.66f));
                p.LineTo(center + new Vector2(Mathf.Cos(ang + halfSpread) * len, Mathf.Sin(ang + halfSpread) * len * 0.66f));
                p.ClosePath();
                p.Fill();
            }

            // 3) Ondas de choque energéticas expandindo na abertura
            if (t < EntryBurstDuration)
            {
                float prog = Mathf.Clamp01(t / EntryBurstDuration);
                float easeOut = 1f - (1f - prog) * (1f - prog);
                float inv = 1f - prog;

                p.lineWidth = 4.5f * inv + 1f;
                p.strokeColor = new Color(primary.r, primary.g, primary.b, 0.78f * inv);
                p.BeginPath();
                p.Arc(center, Mathf.Lerp(110f, 470f, easeOut), 0f, 360f);
                p.Stroke();

                if (prog > 0.12f)
                {
                    float p2 = Mathf.Clamp01((prog - 0.12f) / 0.88f);
                    float e2 = 1f - (1f - p2) * (1f - p2);
                    p.lineWidth = 2.8f * (1f - p2) + 0.6f;
                    p.strokeColor = new Color(secondary.r, secondary.g, secondary.b, 0.65f * (1f - p2));
                    p.BeginPath();
                    p.Arc(center, Mathf.Lerp(85f, 420f, e2), 0f, 360f);
                    p.Stroke();
                }
            }

            // 4) Anéis astrolábio contínuos sutis girando ao redor da janela
            p.lineWidth = 1.4f;
            p.strokeColor = new Color(secondary.r, secondary.g, secondary.b, 0.22f);
            float arcStart = (t * 24f) % 360f;
            p.BeginPath();
            p.Arc(center, 396f, arcStart, arcStart + 58f);
            p.Stroke();
            p.BeginPath();
            p.Arc(center, 396f, arcStart + 180f, arcStart + 238f);
            p.Stroke();

            // 5) Partículas estelares / brasas irradiando em volta do alerta
            const int moteCount = 24;
            for (int i = 0; i < moteCount; i++)
            {
                float angle = (i * 2.39996f) + t * (ok ? 0.18f : -0.14f);
                float phase = Mathf.Repeat(t * (0.24f + (i % 5) * 0.045f) + i * 0.19f, 1f);
                float radX = Mathf.Lerp(180f, 520f, phase);
                float radY = Mathf.Lerp(115f, 330f, phase);
                float fade = Mathf.Sin(phase * Mathf.PI);
                float size = (i % 3 == 0) ? 2.8f : 1.7f;
                Color mc = (i % 2 == 0) ? primary : secondary;
                p.fillColor = new Color(mc.r, mc.g, mc.b, 0.62f * fade);
                p.BeginPath();
                p.Arc(new Vector2(center.x + Mathf.Cos(angle) * radX, center.y + Mathf.Sin(angle) * radY), size, 0f, 360f);
                p.Fill();
            }
        }
    }
}
