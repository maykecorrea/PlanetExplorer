using System;
using System.Collections.Generic;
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
    /// - VFX Cósmico AAA em GPU (30 Hz): duas camadas contra-rotantes de nebulosa volumétrica + campo vivo
    ///   de 76 partículas texturizadas (22 faíscas-cometa radiais na abertura, 38 brasas/bokeh flutuantes e
    ///   16 estrelas cintilantes de 4 pontas) atrás do modal — zero elipses chapadas;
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
        public const string SuccessAuraArtResource = "Textures/UI/SaveSlots/vfx_saveload_aura_success";
        public const string ErrorAuraArtResource = "Textures/UI/SaveSlots/vfx_saveload_aura_error";
        public const string ParticleOrbArtResource = "Textures/UI/SaveSlots/vfx_saveload_particle_orb";
        public const string ParticleStarArtResource = "Textures/UI/SaveSlots/vfx_saveload_particle_star";
        public const string ParticleStreakArtResource = "Textures/UI/SaveSlots/vfx_saveload_particle_streak";

        private const float CloseAnimationDuration = 0.16f;
        private const float EntryBurstDuration = 1.25f;
        private const int BurstStreakCount = 22;
        private const int OrbEmberCount = 38;
        private const int StarFlareCount = 16;

        private enum AlertParticleKind
        {
            BurstStreak = 0,
            OrbEmber = 1,
            StarFlare = 2
        }

        private sealed class AlertParticleNode
        {
            public AlertParticleKind Kind;
            public VisualElement El;
            public float BaseAngle;
            public float StartRx;
            public float StartRy;
            public float Travel;
            public float RiseSpeed;
            public float DriftAmp;
            public float DriftFreq;
            public float PhaseOffset;
            public float CycleSpeed;
            public float BaseSize;
            public float SpinSpeed;
            public float BaseAlpha;
            public int ColorSlot; // 0 = primary, 1 = secondary, 2 = starlight core
        }

        private static SaveLoadAlertModal _instance;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;

        private Texture2D _successFrameTex;
        private Texture2D _errorFrameTex;
        private Texture2D _successCrestTex;
        private Texture2D _errorCrestTex;
        private Texture2D _successAuraTex;
        private Texture2D _errorAuraTex;
        private Texture2D _particleOrbTex;
        private Texture2D _particleStarTex;
        private Texture2D _particleStreakTex;

        private VisualElement _scrim;
        private VisualElement _vfxLayer;
        private VisualElement _nebulaPrimary;
        private VisualElement _nebulaSecondary;
        private VisualElement _particleField;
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
        private QuantumLiquidMetalButtonFx _actionFx;
        private Label _keyHintLabel;

        private readonly List<AlertParticleNode> _particles = new List<AlertParticleNode>(BurstStreakCount + OrbEmberCount + StarFlareCount);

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
                kicker = pt ? "✦  ALERTA DE SINCRONIZAÇÃO  ✦" : "✦  SYNCHRONIZATION ALERT  ✦";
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
                ? $"{SaveSlotTextFormatter.FormatSlotCode(slotIndex)} · {SaveSlotTextFormatter.ToRoman(slotIndex)}"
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
                        ? $"◆  {cleanLoc}  ·  {cleanTs}"
                        : $"◆  {cleanLoc}";
                }
                else
                {
                    string cleanLoc = SaveSlotTextFormatter.FormatLocation(fallbackLocationLabel);
                    heroLine = pt ? "Progresso Sincronizado" : "Progress Synchronized";
                    detailLine = $"◆  {cleanLoc}";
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
            if (_onDismissed != null && !ReferenceEquals(_onDismissed, onDismissed)
                && GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad)
            {
                GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = false;
            }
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
            UpdateAmbientVisuals(0f);
            StartVfxLoop();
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

            ApplyBackdropAuraAndParticlePalette(p);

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
            if (_actionFx != null)
            {
                _actionFx.Text = p.ActionButtonLabel ?? "CONTINUAR";
                _actionFx.SetActive(p.Success && p.Operation == SaveLoadOperation.Load);
            }
            else if (_actionButton != null)
            {
                _actionButton.text = p.ActionButtonLabel ?? "CONTINUAR";
            }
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
            bool wasActiveInstance = _instance == this;
            if (wasActiveInstance) _instance = null;
            if (_onDismissed != null)
            {
                _onDismissed = null;
                if (wasActiveInstance || !IsAnyOpen)
                    GameBootstrapController.SuppressWorldRefreshDuringManualSlotLoad = false;
            }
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
            BuildCosmicParticleBackdrop(_vfxLayer);
            _scrim.Add(_vfxLayer);

            _window = new VisualElement { name = "SaveLoadAlertWindow", pickingMode = PickingMode.Position };
            _window.AddToClassList("pd-sl-window");
            _scrim.Add(_window);

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-sl-bg");
            _window.Add(bg);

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
            if (_particleOrbTex != null)
                _crestAura.style.backgroundImage = new StyleBackground(_particleOrbTex);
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
            _actionFx = QuantumLiquidMetalButtonFx.Attach(_actionButton);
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
            if (_successAuraTex == null) _successAuraTex = Resources.Load<Texture2D>(SuccessAuraArtResource);
            if (_errorAuraTex == null) _errorAuraTex = Resources.Load<Texture2D>(ErrorAuraArtResource);
            if (_particleOrbTex == null) _particleOrbTex = Resources.Load<Texture2D>(ParticleOrbArtResource);
            if (_particleStarTex == null) _particleStarTex = Resources.Load<Texture2D>(ParticleStarArtResource);
            if (_particleStreakTex == null) _particleStreakTex = Resources.Load<Texture2D>(ParticleStreakArtResource);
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

        // ---------------- Nebulosa Volumétrica & Campo de Partículas AAA (30 Hz) ----------------

        private void BuildCosmicParticleBackdrop(VisualElement host)
        {
            _particles.Clear();

            // 1) Duas camadas de nebulosa volumétrica cósmica AAA (suavizadas nas bordas, zero elipses chapadas!)
            _nebulaPrimary = new VisualElement { name = "AlertCosmicNebulaPrimary", pickingMode = PickingMode.Ignore };
            _nebulaPrimary.AddToClassList("pd-sl-nebula-primary");
            host.Add(_nebulaPrimary);

            _nebulaSecondary = new VisualElement { name = "AlertCosmicNebulaSecondary", pickingMode = PickingMode.Ignore };
            _nebulaSecondary.AddToClassList("pd-sl-nebula-secondary");
            host.Add(_nebulaSecondary);

            // 2) Âncora central (0,0 no centro exato do modal) para as 76 partículas texturizadas em GPU
            _particleField = new VisualElement { name = "AlertCosmicParticleField", pickingMode = PickingMode.Ignore };
            _particleField.AddToClassList("pd-sl-particle-field");
            host.Add(_particleField);

            // 2a) 22 faíscas-cometa radiais de abertura (explosão luminosa suave saindo de trás da moldura)
            for (int i = 0; i < BurstStreakCount; i++)
            {
                float h1 = Hash01(i * 17 + 3);
                float h2 = Hash01(i * 31 + 11);
                float angle = (i / (float)BurstStreakCount) * Mathf.PI * 2f + (h1 - 0.5f) * 0.24f;
                float w = Mathf.Lerp(42f, 96f, h2);
                float h = Mathf.Lerp(10f, 18f, h1);

                var el = CreateParticleElement(_particleStreakTex, w, h);
                _particleField.Add(el);
                _particles.Add(new AlertParticleNode
                {
                    Kind = AlertParticleKind.BurstStreak,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(235f, 325f, h1),
                    StartRy = Mathf.Lerp(145f, 205f, h2),
                    Travel = Mathf.Lerp(155f, 295f, Hash01(i * 43 + 7)),
                    BaseSize = w,
                    PhaseOffset = h1 * 0.14f,
                    BaseAlpha = Mathf.Lerp(0.68f, 0.96f, h2),
                    ColorSlot = i % 3
                });
            }

            // 2b) 38 brasas cósmicas & bokeh luminosos flutuando continuamente ao redor do modal
            for (int i = 0; i < OrbEmberCount; i++)
            {
                float h1 = Hash01(i * 23 + 5);
                float h2 = Hash01(i * 37 + 13);
                float h3 = Hash01(i * 53 + 19);
                float size = (i % 7 == 0) ? Mathf.Lerp(26f, 40f, h1) : Mathf.Lerp(9f, 22f, h2);
                float angle = (i * 2.399963f) + (h3 - 0.5f) * 0.35f;

                var el = CreateParticleElement(_particleOrbTex, size, size);
                _particleField.Add(el);
                _particles.Add(new AlertParticleNode
                {
                    Kind = AlertParticleKind.OrbEmber,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(290f, 465f, h1),
                    StartRy = Mathf.Lerp(175f, 295f, h2),
                    Travel = Mathf.Lerp(55f, 155f, h3),
                    RiseSpeed = Mathf.Lerp(32f, 92f, h2),
                    DriftAmp = Mathf.Lerp(14f, 34f, h1),
                    DriftFreq = Mathf.Lerp(1.1f, 2.5f, h3),
                    PhaseOffset = h3,
                    CycleSpeed = Mathf.Lerp(0.14f, 0.29f, h1),
                    BaseSize = size,
                    BaseAlpha = (i % 7 == 0) ? Mathf.Lerp(0.32f, 0.50f, h2) : Mathf.Lerp(0.58f, 0.94f, h1),
                    ColorSlot = i % 3
                });
            }

            // 2c) 16 estrelas cintilantes de 4 pontas (flares aether nos cantos e perímetro da moldura)
            for (int i = 0; i < StarFlareCount; i++)
            {
                float h1 = Hash01(i * 29 + 41);
                float h2 = Hash01(i * 47 + 61);
                float size = Mathf.Lerp(22f, 46f, h1);
                float angle = (i / (float)StarFlareCount) * Mathf.PI * 2f + (h2 - 0.5f) * 0.32f;

                var el = CreateParticleElement(_particleStarTex, size, size);
                _particleField.Add(el);
                _particles.Add(new AlertParticleNode
                {
                    Kind = AlertParticleKind.StarFlare,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(345f, 520f, h1),
                    StartRy = Mathf.Lerp(215f, 330f, h2),
                    DriftAmp = Mathf.Lerp(8f, 20f, h2),
                    DriftFreq = Mathf.Lerp(0.75f, 1.45f, h1),
                    PhaseOffset = h2 * Mathf.PI * 2f,
                    CycleSpeed = Mathf.Lerp(1.4f, 2.7f, h1),
                    BaseSize = size,
                    SpinSpeed = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(6f, 18f, h2),
                    BaseAlpha = Mathf.Lerp(0.65f, 0.98f, h1),
                    ColorSlot = (i % 2 == 0) ? 2 : 1
                });
            }
        }

        private static VisualElement CreateParticleElement(Texture2D tex, float width, float height)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("pd-sl-particle");
            el.style.width = width;
            el.style.height = height;
            el.style.left = -width * 0.5f;
            el.style.top = -height * 0.5f;
            if (tex != null)
                el.style.backgroundImage = new StyleBackground(tex);
            el.style.opacity = 0f;
            return el;
        }

        private void ApplyBackdropAuraAndParticlePalette(SaveLoadAlertPayload p)
        {
            bool ok = p == null || p.Success;
            bool isLoad = p != null && p.Operation == SaveLoadOperation.Load;

            Texture2D auraTex = ok ? _successAuraTex : _errorAuraTex;
            Color primary = !ok
                ? new Color(1.00f, 0.34f, 0.24f, 1f)
                : (isLoad ? new Color(0.36f, 0.90f, 1.00f, 1f) : new Color(0.28f, 0.98f, 0.78f, 1f));
            Color secondary = !ok
                ? new Color(1.00f, 0.66f, 0.28f, 1f)
                : new Color(1.00f, 0.87f, 0.48f, 1f);
            Color starlight = !ok
                ? new Color(1.00f, 0.88f, 0.72f, 1f)
                : new Color(0.92f, 0.99f, 1.00f, 1f);

            Color nebulaTint = !ok
                ? new Color(1.00f, 0.88f, 0.84f, 1f)
                : (isLoad ? new Color(0.92f, 0.98f, 1.00f, 1f) : new Color(0.84f, 1.00f, 0.93f, 1f));

            if (_nebulaPrimary != null)
            {
                _nebulaPrimary.style.backgroundImage = auraTex != null ? new StyleBackground(auraTex) : StyleKeyword.None;
                _nebulaPrimary.style.unityBackgroundImageTintColor = nebulaTint;
            }
            if (_nebulaSecondary != null)
            {
                _nebulaSecondary.style.backgroundImage = auraTex != null ? new StyleBackground(auraTex) : StyleKeyword.None;
                _nebulaSecondary.style.unityBackgroundImageTintColor = secondary;
            }
            if (_crestAura != null)
            {
                if (_particleOrbTex != null)
                    _crestAura.style.backgroundImage = new StyleBackground(_particleOrbTex);
                _crestAura.style.unityBackgroundImageTintColor = primary;
            }

            for (int i = 0; i < _particles.Count; i++)
            {
                var node = _particles[i];
                Color c = node.ColorSlot == 0 ? primary : (node.ColorSlot == 1 ? secondary : starlight);
                node.El.style.unityBackgroundImageTintColor = c;
            }
        }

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
            UpdateAmbientVisuals(_vfxTime);
        }

        private void UpdateAmbientVisuals(float t)
        {
            bool ok = _activePayload == null || _activePayload.Success;
            float entryPop = t < 0.55f ? Mathf.SmoothStep(0.80f, 1.03f, t / 0.55f) : 1f;

            // 1) Brasão com brilho radial orgânico suave
            if (_crestAura != null)
            {
                float pulse = 1f + Mathf.Sin(t * 2.8f) * 0.09f;
                _crestAura.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
                _crestAura.style.opacity = 0.54f + Mathf.Sin(t * 2.8f) * 0.22f;
            }
            if (_crestIcon != null)
            {
                float pop = t < 0.35f
                    ? Mathf.Lerp(0.76f, 1.04f, t / 0.35f)
                    : 1f + Mathf.Sin(t * 2.2f) * 0.024f;
                _crestIcon.style.scale = new Scale(new Vector3(pop, pop, 1f));
            }

            // 2) Nebulosa volumétrica respirando e girando lentamente atrás do modal (parallax em 2 camadas)
            if (_nebulaPrimary != null)
            {
                float sc = entryPop * (1.00f + 0.045f * Mathf.Sin(t * 1.15f));
                _nebulaPrimary.style.scale = new Scale(new Vector3(sc, sc, 1f));
                _nebulaPrimary.style.rotate = new Rotate(Angle.Degrees(t * (ok ? 1.4f : -1.1f)));
                _nebulaPrimary.style.opacity = (0.86f + 0.12f * Mathf.Sin(t * 1.5f)) * Mathf.Clamp01(t / 0.28f + 0.35f);
            }
            if (_nebulaSecondary != null)
            {
                float sc2 = entryPop * (1.03f + 0.055f * Mathf.Cos(t * 0.92f));
                _nebulaSecondary.style.scale = new Scale(new Vector3(sc2, sc2, 1f));
                _nebulaSecondary.style.rotate = new Rotate(Angle.Degrees(180f - t * (ok ? 1.1f : -0.85f)));
                _nebulaSecondary.style.opacity = (0.34f + 0.14f * Mathf.Sin(t * 1.9f + 1.1f)) * Mathf.Clamp01(t / 0.35f + 0.25f);
            }

            // 3) 76 partículas cósmicas texturizadas (faíscas de abertura + brasas/bokeh subindo + estrelas 4 pontas)
            for (int i = 0; i < _particles.Count; i++)
            {
                var p = _particles[i];
                if (p.Kind == AlertParticleKind.BurstStreak)
                {
                    float localT = t - p.PhaseOffset;
                    if (localT <= 0f || localT >= EntryBurstDuration)
                    {
                        p.El.style.opacity = 0f;
                        continue;
                    }
                    float u = Mathf.Clamp01(localT / EntryBurstDuration);
                    float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                    float cos = Mathf.Cos(p.BaseAngle);
                    float sin = Mathf.Sin(p.BaseAngle);
                    float x = cos * (p.StartRx + p.Travel * easeOut);
                    float y = sin * (p.StartRy + p.Travel * 0.68f * easeOut);
                    float fadeIn = Mathf.Clamp01(u / 0.12f);
                    float fadeOut = 1f - Mathf.SmoothStep(0.32f, 1.0f, u);
                    float sx = Mathf.Lerp(1.25f, 0.38f, easeOut);
                    float sy = Mathf.Lerp(1.05f, 0.55f, easeOut);

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.rotate = new Rotate(Angle.Degrees(p.BaseAngle * Mathf.Rad2Deg));
                    p.El.style.scale = new Scale(new Vector3(sx, sy, 1f));
                    p.El.style.opacity = p.BaseAlpha * fadeIn * fadeOut;
                }
                else if (p.Kind == AlertParticleKind.OrbEmber)
                {
                    float phase = Mathf.Repeat(t * p.CycleSpeed + p.PhaseOffset, 1f);
                    float cos = Mathf.Cos(p.BaseAngle);
                    float sin = Mathf.Sin(p.BaseAngle);
                    float outward = phase * p.Travel;
                    float sway = Mathf.Sin(t * p.DriftFreq + p.PhaseOffset * 9.42f) * p.DriftAmp;
                    float x = cos * (p.StartRx + outward) + sway;
                    float y = sin * (p.StartRy + outward * 0.62f) - phase * p.RiseSpeed;
                    float lifeFade = Mathf.Sin(phase * Mathf.PI);
                    float twinkle = 0.72f + 0.28f * Mathf.Sin(t * (p.DriftFreq * 2.4f) + i);
                    float sc = Mathf.Lerp(0.62f, 1.12f, lifeFade);

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * lifeFade * twinkle;
                }
                else // StarFlare
                {
                    float angle = p.BaseAngle + t * (ok ? 0.035f : -0.028f);
                    float driftX = Mathf.Cos(t * p.DriftFreq + p.PhaseOffset) * p.DriftAmp;
                    float driftY = Mathf.Sin(t * p.DriftFreq * 0.85f + p.PhaseOffset) * p.DriftAmp;
                    float x = Mathf.Cos(angle) * p.StartRx + driftX;
                    float y = Mathf.Sin(angle) * p.StartRy + driftY;
                    float twinkle = 0.5f + 0.5f * Mathf.Sin(t * p.CycleSpeed + p.PhaseOffset);
                    float sharpTwinkle = twinkle * twinkle;
                    float sc = 0.55f + 0.65f * sharpTwinkle;

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.rotate = new Rotate(Angle.Degrees(t * p.SpinSpeed + p.PhaseOffset * 20f));
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * (0.20f + 0.80f * sharpTwinkle);
                }
            }

            // 4) Botão "Continuar Jornada" em metal líquido quântico (só ativo no alerta azul de Load)
            _actionFx?.Tick(t);
        }

        private static float Hash01(int seed)
        {
            unchecked
            {
                uint n = (uint)seed * 747796405u + 2891336453u;
                n = ((n >> ((int)((n >> 28) + 4u))) ^ n) * 277803737u;
                n = (n >> 22) ^ n;
                return (n & 0x00FFFFFFu) / 16777215f;
            }
        }
    }
}
