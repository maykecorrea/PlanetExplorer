using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI.CharacterCreation
{
    /// <summary>
    /// Tela AAA de Criação de Avatar (14 Corpos M01..M07 / F01..F07 + Separação PT1 Avatar / PT2 Kael ou Aelira):
    /// - Sprites textless 9-Slice em <c>Resources/UI/CharacterCreation/</c> com fallback limpo em USS;
    /// - Tradução dinâmica nos 7 idiomas via <see cref="LocalizationCatalog.TranslateText"/>;
    /// - Palco 3D central sempre DESARMADO (<see cref="Hero3DInspectionStage.ShowWeaponsOnStage"/> = false + <c>ClearWeapons()</c>),
    ///   executando o idle oficial por gênero (<c>Idle_Parado_Masculino</c> / <c>Idle_Parado_Feminino</c>), rotação 360° (arraste, slider curvo e RS.x) e zoom Corpo↔Rosto (Scroll / RS.y);
    /// - Navegação completa Teclado/Mouse + Gamepad (<see cref="DesktopInputRouter"/>: LB/RB, D-Pad/LS, RS, X nome).
    /// </summary>
    public sealed class AvatarCreationScreenController : MonoBehaviour
    {
        public const string ResourceDir = "UI/CharacterCreation/";
        public const string StyleSheetResource = "UI/CharacterCreation/AvatarCreationScreen";

        private enum FocusedColumn { Bodies = 0, Skills = 1, Classes = 2 }

        private VisualElement _root;
        private Hero3DInspectionStage _stage;
        private Action<AvatarCustomizationData> _onConfirmed;
        private Action _onBackRequested;

        private readonly AvatarCustomizationData _draft = new AvatarCustomizationData
        {
            IsConfigured = true,
            BodyPresetId = AvatarCustomizationData.DefaultBodyPresetMale,
            GenderArchetype = AvatarGenderArchetype.Male,
            DisplayName = "Orion",
            ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
            ClonePathId = ClonePathCatalog.PathSolId,
            CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael,
            PreferredSaveSlot = 1
        };

        private AvatarPreviewAttireMode _attireMode = AvatarPreviewAttireMode.BaseUndersuit;
        private FocusedColumn _focusedCol = FocusedColumn.Bodies;
        private bool _zoomFace;
        private bool _isConfirmPopupOpen;
        private bool _isDraggingStage;
        private bool _isDraggingSlider;
        private float _lastDragX;
        private float _lastStageClickTime;
        private float _gamepadNavCooldown;
        private int _cosmicNameSeed = 17;

        // Referências de UI
        private VisualElement _leftModal;
        private VisualElement _rightModal;
        private AvatarCreationSkillAlertView _skillAlertView;
        private Button _slotBadgeBtn;
        private Button _maleToggleBtn;
        private Button _femaleToggleBtn;
        private GenderSymbolIconElement _maleSymbolIcon;
        private GenderSymbolIconElement _femaleSymbolIcon;
        private Label _genderCaptionLbl;
        private readonly Dictionary<string, Button> _bodySlotButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private Button _allyKaelBtn;
        private Button _allyAeliraBtn;
        private Image _stageImage;
        private VisualElement _stageBg;
        private float _appliedEnvZoomScale = -1f;
        private float _appliedEnvZoomOffsetPx = float.NaN;
        private Button _zoomPillBtn;
        private Label _zoomPillLabel;
        private VisualElement _orbitTrack;
        private Orbit360DialElement _orbitDial;
        private Label _orbitDegBadge;
        private VisualElement _orbitThumb;
        private readonly Dictionary<string, Button> _clonePathButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private Label _clonePathDescLbl;
        private VisualElement _clonePathSkillsStrip;
        private Label _clonePathUltLbl;
        private readonly Dictionary<string, Button> _classCardButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, VisualElement> _classCardFrameOverlays = new Dictionary<string, VisualElement>(StringComparer.OrdinalIgnoreCase);
        private readonly List<VisualElement[]> _statBarSegments = new List<VisualElement[]>(4);
        private readonly List<Label> _statValueLabels = new List<Label>(4);
        private readonly List<CosmicEnergyBarElement> _statEnergyBars = new List<CosmicEnergyBarElement>(4);
        private Label _classSummaryLbl;
        private Label _kitWeaponValueLbl;
        private Label _kitSkillValueLbl;
        private Label _evoStripLbl;
        private Label _statsSkillsPointerLbl;
        private float _uiPulseTime;
        private TextField _nameField;
        private Label _nameStatusLbl;
        private Button _ctaBtn;
        private VisualElement _confirmScrim;
        private Label _confirmSummaryName;
        private Label _confirmSummaryBody;
        private Label _confirmSummaryPath;
        private Label _confirmSummaryClass;
        private Label _confirmSummaryAlly;

        // Sprites carregados de Resources/UI/CharacterCreation/ (nulos se ainda ausentes -> fallback USS)
        private Texture2D _texBgStage;
        private Texture2D _texOuterFrame;
        private Texture2D _texSideModal;
        private Texture2D _texConfirmPopup;
        private Texture2D _texNameInput;
        private Texture2D _texSlotNormal;
        private Texture2D _texSlotHover;
        private Texture2D _texSlotSelected;
        private Texture2D _texToggleIdle;
        private Texture2D _texToggleActive;
        private Texture2D _texCtaNormal;
        private Texture2D _texCtaHover;
        private Texture2D _texSecNormal;
        private Texture2D _texSecHover;
        private Texture2D _texDivDiamond;
        private Texture2D _texDivAstrolabe;
        private Texture2D _texOrbitSlider;
        private Texture2D _texCloseX;
        private Texture2D _texSubPanelCosmic;
        private Texture2D _texClassCardIdle;
        private Texture2D _texClassCardSelected;

        public VisualElement RootElement => _root;
        public AvatarCustomizationData CurrentDraft => _draft;
        public AvatarPreviewAttireMode CurrentAttireMode => _attireMode;
        public bool IsConfirmPopupOpen => _isConfirmPopupOpen;
        public AvatarCreationSkillAlertView SkillAlertView => _skillAlertView;

        private static string T(string ptBr) => LocalizationCatalog.TranslateText(ptBr);

        public VisualElement Build(
            Hero3DInspectionStage stage,
            Action<AvatarCustomizationData> onConfirmed,
            Action onBackRequested)
        {
            _stage = stage;
            _onConfirmed = onConfirmed;
            _onBackRequested = onBackRequested;

            LoadSprites();

            _root = new VisualElement { name = "AvatarCreationScreenRoot" };
            _root.AddToClassList("cc-root");
            var sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (sheet != null) _root.styleSheets.Add(sheet);

            // 1. Fundo de palco 3D / observatório astrolábio
            var stageBg = new VisualElement { name = "cc_stage_bg", pickingMode = PickingMode.Ignore };
            stageBg.AddToClassList("cc-stage-bg");
            if (_texBgStage != null) stageBg.style.backgroundImage = new StyleBackground(_texBgStage);
            // O zoom "voa a câmera": o cenário (pedestal/anel/observatório) escala junto com o dolly da câmera 3D
            stageBg.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50), 0f);
            _stageBg = stageBg;
            _root.Add(stageBg);

            // 1.5 Camada full-screen do RenderTexture 3D alinhada 1:1 com o centro do disco luminoso em bg_char_creation_stage.png
            var stage3DLayer = new VisualElement { name = "cc_stage_3d_layer", pickingMode = PickingMode.Ignore };
            stage3DLayer.AddToClassList("cc-stage-3d-layer");
            _stageImage = new Image { name = "cc_stage_3d_image", scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _stageImage.AddToClassList("cc-stage-3d-img");
            stage3DLayer.Add(_stageImage);
            _root.Add(stage3DLayer);

            // 2. Layout principal 3 zonas (Modal Esq | Palco 3D + Rodapé | Modal Dir)
            var mainLayout = new VisualElement { name = "cc_main_layout" };
            mainLayout.AddToClassList("cc-main-layout");
            mainLayout.Add(BuildLeftIdentityModal());
            mainLayout.Add(BuildCenterStageAndFooter());
            mainLayout.Add(BuildRightClassAndArmorModal());
            _root.Add(mainLayout);

            // 3. Moldura externa 9-Slice (pickingMode: Ignore para nunca bloquear cliques)
            var outerFrame = new VisualElement { name = "cc_outer_margins_frame", pickingMode = PickingMode.Ignore };
            outerFrame.AddToClassList("cc-outer-frame");
            if (_texOuterFrame != null) outerFrame.style.backgroundImage = new StyleBackground(_texOuterFrame);
            _root.Add(outerFrame);

            // 4. Placa gravada do título superior + subtítulo suspenso limpo + controles de topo (Slot 1..4 e [X])
            var plaque = new VisualElement { name = "cc_top_plaque", pickingMode = PickingMode.Ignore };
            plaque.AddToClassList("cc-top-plaque");

            var titleSlot = new VisualElement { pickingMode = PickingMode.Ignore };
            titleSlot.AddToClassList("cc-top-title-slot");
            var titleLbl = new Label(T("DESPERTAR DO ÉTER — CRIAÇÃO DE AVATAR")) { name = "cc_title_label", pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("cc-top-title");
            titleSlot.Add(titleLbl);
            plaque.Add(titleSlot);

            var subPill = new VisualElement { pickingMode = PickingMode.Ignore };
            subPill.AddToClassList("cc-top-subtitle-pill");
            var subLbl = new Label(T("Lute ao lado do herdeiro real de ANU em Khar-Dûn")) { name = "cc_subtitle_label", pickingMode = PickingMode.Ignore };
            subLbl.AddToClassList("cc-top-subtitle");
            subPill.Add(subLbl);
            plaque.Add(subPill);
            _root.Add(plaque);

            var topBar = new VisualElement { name = "cc_top_controls", pickingMode = PickingMode.Ignore };
            topBar.AddToClassList("cc-top-bar-controls");
            _slotBadgeBtn = new Button(CycleSaveSlot) { name = "cc_save_slot_badge", text = "✦ SLOT 1 / 4" };
            _slotBadgeBtn.AddToClassList("cc-slot-badge");
            _slotBadgeBtn.AddToClassList("pd-has-art-bg");
            _slotBadgeBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (_texSecNormal != null)
            {
                _slotBadgeBtn.style.backgroundImage = new StyleBackground(_texSecNormal);
                _slotBadgeBtn.style.backgroundColor = Color.clear;
                _slotBadgeBtn.style.borderTopWidth = 0; _slotBadgeBtn.style.borderBottomWidth = 0;
                _slotBadgeBtn.style.borderLeftWidth = 0; _slotBadgeBtn.style.borderRightWidth = 0;
            }
            _slotBadgeBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (_texSecHover != null) _slotBadgeBtn.style.backgroundImage = new StyleBackground(_texSecHover);
            });
            _slotBadgeBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_texSecNormal != null) _slotBadgeBtn.style.backgroundImage = new StyleBackground(_texSecNormal);
            });
            topBar.Add(_slotBadgeBtn);

            var closeBtn = new Button(HandleBackOrClose) { name = "cc_close_btn", text = _texCloseX != null ? "" : "X" };
            closeBtn.AddToClassList("cc-close-btn");
            closeBtn.AddToClassList("pd-has-art-bg");
            closeBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (_texCloseX != null)
            {
                closeBtn.style.backgroundImage = new StyleBackground(_texCloseX);
                closeBtn.style.backgroundColor = Color.clear;
                closeBtn.style.borderTopWidth = 0; closeBtn.style.borderBottomWidth = 0;
                closeBtn.style.borderLeftWidth = 0; closeBtn.style.borderRightWidth = 0;
            }
            topBar.Add(closeBtn);
            _root.Add(topBar);

            // Legenda de controles Desktop + Gamepad (zero glifos não suportados)
            var hintLbl = new Label("[LB/RB] Painel  ·  [D-Pad/LS] Selecionar  ·  [RS / Arraste] Girar 360°  ·  [Scroll / RS] Zoom  ·  [X] Nome  ·  [ESC/B] Voltar")
            {
                name = "cc_controls_hint",
                pickingMode = PickingMode.Ignore
            };
            hintLbl.AddToClassList("cc-controls-hint");
            _root.Add(hintLbl);

            // 4.5 Dock Externa Vertical de Habilidades (FORA do Modal Direito) + Modal Alert Cósmico AAA no Hover
            _skillAlertView = new AvatarCreationSkillAlertView(_root);

            // 5. Popups: Modal de Confirmação
            _confirmScrim = BuildConfirmationPopup();
            _confirmScrim.style.display = DisplayStyle.None;
            _root.Add(_confirmScrim);

            _root.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                ApplyPedestalFraming();
                _skillAlertView?.SyncDockLayout(_rightModal);
            });
            _rightModal?.RegisterCallback<GeometryChangedEvent>(_ => _skillAlertView?.SyncDockLayout(_rightModal));

            RefreshAllVisuals(respawnStage: false);
            _skillAlertView?.SyncDockLayout(_rightModal);
            return _root;
        }

        /// <summary>
        /// Calcula as frações verticais (do topo do RenderTexture 3D) de cabeça e pés para plantar o avatar
        /// exatamente no centro do disco luminoso de <c>bg_char_creation_stage.png</c> (16:9 com scale-and-crop)
        /// em qualquer resolução (4:3, 16:10, 16:9, 21:9).
        /// </summary>
        public static void ComputePedestalFramingForViewport(float width, float height, out float headViewportFromTop, out float feetViewportFromTop)
        {
            const float BgAspect = 16f / 9f;
            const float DefaultHeadY = 0.145f;
            const float DefaultPedestalFeetY = 0.758f;

            if (width <= 1f || height <= 1f || float.IsNaN(width) || float.IsNaN(height))
            {
                headViewportFromTop = DefaultHeadY;
                feetViewportFromTop = DefaultPedestalFeetY;
                return;
            }

            float aspect = width / height;
            if (aspect <= BgAspect)
            {
                headViewportFromTop = DefaultHeadY;
                feetViewportFromTop = DefaultPedestalFeetY;
                return;
            }

            // Em telas ultrawide (> 16:9), scale-and-crop amplia verticalmente o fundo em torno do centro (0.5)
            float vScale = aspect / BgAspect;
            feetViewportFromTop = Mathf.Clamp(0.5f + (DefaultPedestalFeetY - 0.5f) * vScale, 0.73f, 0.86f);
            headViewportFromTop = Mathf.Clamp(0.5f + (DefaultHeadY - 0.5f) * vScale, 0.08f, feetViewportFromTop - 0.45f);
        }

        /// <summary>
        /// Zoom de câmera real: em vez de só o herói crescer no RenderTexture (parecendo "voar" para a tela),
        /// o cenário 2D de fundo recebe a mesma ampliação/deslocamento do dolly da câmera no plano dos pés,
        /// então pedestal, anel astrolábio e observatório aproximam junto — é a câmera que voa.
        /// </summary>
        private void SyncEnvironmentWithCameraZoom()
        {
            if (_stageBg == null || _stage == null) return;
            if (!_stage.TryGetEnvironmentZoomTransform(out float scale, out float offsetV))
            {
                scale = 1f;
                offsetV = 0f;
            }
            scale = Mathf.Clamp(scale, 1f, 4f);
            float h = _stageBg.resolvedStyle.height;
            if (float.IsNaN(h) || h <= 1f) h = _root != null ? _root.resolvedStyle.height : Screen.height;
            if (float.IsNaN(h) || h <= 1f) h = Screen.height;
            float offsetPx = offsetV * h;
            if (Mathf.Abs(scale - _appliedEnvZoomScale) < 0.0005f && Mathf.Abs(offsetPx - _appliedEnvZoomOffsetPx) < 0.25f)
                return;
            _appliedEnvZoomScale = scale;
            _appliedEnvZoomOffsetPx = offsetPx;
            _stageBg.style.scale = new Scale(new Vector3(scale, scale, 1f));
            _stageBg.style.translate = new Translate(0f, offsetPx, 0f);
        }

        private void ResetEnvironmentZoom()
        {
            _appliedEnvZoomScale = -1f;
            _appliedEnvZoomOffsetPx = float.NaN;
            if (_stageBg == null) return;
            _stageBg.style.scale = new Scale(Vector3.one);
            _stageBg.style.translate = new Translate(0f, 0f, 0f);
        }

        private void ApplyPedestalFraming()
        {
            if (_stage == null || _root == null) return;
            float w = _root.resolvedStyle.width;
            float h = _root.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 1f) w = Screen.width;
            if (float.IsNaN(h) || h <= 1f) h = Screen.height;
            ComputePedestalFramingForViewport(w, h, out float headV, out float feetV);
            _stage.SetViewportFraming(headV, feetV);
        }

        public void SetStage(Hero3DInspectionStage stage)
        {
            _stage = stage;
            if (_stage != null && _root != null && _root.resolvedStyle.display != DisplayStyle.None)
            {
                _stage.SetZoomOutLimit(Hero3DInspectionStage.DefaultZoomFactor);
                _stage.SetStageVisible(true);
                ApplyPedestalFraming();
                RefreshAllVisuals(respawnStage: true);
            }
        }

        public void SetDisplayName(string displayName)
        {
            _draft.DisplayName = displayName ?? string.Empty;
            if (_nameField != null)
                _nameField.SetValueWithoutNotify(_draft.DisplayName);
            RefreshNameValidation();
        }

        public void OnPanelOpened()
        {
            _isConfirmPopupOpen = false;
            if (_confirmScrim != null) _confirmScrim.style.display = DisplayStyle.None;
            _skillAlertView?.HideSkillAlert();

            if (_stage != null)
            {
                _stage.SetZoomOutLimit(Hero3DInspectionStage.DefaultZoomFactor);
                _stage.SetStageVisible(true);
                ApplyPedestalFraming();
                RefreshAllVisuals(respawnStage: true);
            }
            else
            {
                RefreshAllVisuals(respawnStage: false);
            }
            _skillAlertView?.SyncDockLayout(_rightModal);
        }

        public void OnPanelClosed()
        {
            _isDraggingStage = false;
            _isDraggingSlider = false;
            _skillAlertView?.HideSkillAlert();
            _stage?.ResetDefaultViewportFraming();
            _stage?.ResetCameraOrbit();
            _stage?.SetZoomOutLimit(Hero3DInspectionStage.MaxZoomFactor);
            _stage?.SetStageVisible(false);
            ResetEnvironmentZoom();
        }

        public void SelectBodyPreset(string presetId)
        {
            var spec = AvatarPresetCatalog.Get(presetId);
            if (spec == null) return;
            _draft.BodyPresetId = spec.PresetId;
            _draft.GenderArchetype = spec.Gender;
            RefreshAllVisuals(respawnStage: true);
        }

        public void SelectGenderArchetype(AvatarGenderArchetype gender)
        {
            if (_draft.GenderArchetype == gender) return;
            string num = _draft.BodyPresetId.Length >= 3 ? _draft.BodyPresetId.Substring(1) : "01";
            string target = (gender == AvatarGenderArchetype.Female ? "F" : "M") + num;
            SelectBodyPreset(AvatarPresetCatalog.Exists(target) ? target : (gender == AvatarGenderArchetype.Female ? "F01" : "M01"));
        }

        public void SelectStarterClass(string classId)
        {
            _draft.ArcanaClassId = AvatarCustomizationData.NormalizeStarterClassId(classId);
            RefreshAllVisuals(respawnStage: true);
        }

        public void SelectClonePath(string pathId)
        {
            _draft.ClonePathId = ClonePathCatalog.NormalizePathId(pathId);
            RefreshAllVisuals(respawnStage: false);
        }

        public void SelectCanonicalAlly(string allyId)
        {
            _draft.CanonicalAllyId = AvatarCustomizationData.NormalizeCanonicalAllyId(allyId);
            RefreshAllVisuals(respawnStage: false);
        }

        public void CycleAttirePreview(int delta)
        {
            int next = ((int)_attireMode + delta + 3) % 3;
            _attireMode = (AvatarPreviewAttireMode)next;
            RefreshAllVisuals(respawnStage: true);
        }

        public void GenerateSuggestedCosmicName()
        {
            _cosmicNameSeed += 7;
            string name = AvatarPresetCatalog.GenerateCosmicName(_draft.IsFemale, _cosmicNameSeed);
            _draft.DisplayName = name;
            if (_nameField != null)
                _nameField.SetValueWithoutNotify(name);
            RefreshNameValidation();
        }

        public void ToggleBodyFaceZoom()
        {
            _zoomFace = !_zoomFace;
            _stage?.SetFocusBodyOrFace(_zoomFace);
            if (_zoomPillLabel != null)
                _zoomPillLabel.text = _zoomFace ? T("CORPO INTEIRO") : T("ZOOM ROSTO");
        }

        public void OpenConfirmationModal()
        {
            if (!AvatarCustomizationData.ValidateDisplayName(_draft.DisplayName, out string clean, out _))
                return;
            _draft.DisplayName = clean;
            _draft.Sanitize();
            _skillAlertView?.HideSkillAlert();

            var bodySpec = AvatarPresetCatalog.Get(_draft.BodyPresetId);
            var classSpec = AvatarPresetCatalog.GetStarterClass(_draft.ArcanaClassId);
            var pathDef = ClonePathCatalog.GetPath(_draft.ClonePathId);
            string ultName = pathDef != null && ClonePathCatalog.TryGetSkill(pathDef.UltimateSkillId, out var ultSk) ? ultSk.TitlePt : "";
            if (_confirmSummaryName != null) _confirmSummaryName.text = $"✦ Avatar (Líder Solo): {_draft.DisplayName}";
            if (_confirmSummaryBody != null) _confirmSummaryBody.text = $"✦ Corpo: {(bodySpec != null ? bodySpec.DisplayLabelPt : _draft.BodyPresetId)} ({_draft.TargetHeightMeters:F2} m)";
            if (_confirmSummaryPath != null && pathDef != null)
                _confirmSummaryPath.text = $"✦ Raiz do Clone (7 Skills): {T(pathDef.TitlePt)}  ·  Ultimate AoE: {T(ultName)}";
            if (_confirmSummaryClass != null) _confirmSummaryClass.text = $"✦ Classe G1: {classSpec.TitlePt}  ·  Save Slot {_draft.PreferredSaveSlot}";
            if (_confirmSummaryAlly != null) _confirmSummaryAlly.text = $"✦ Herdeiro da Crônica (NPC / Eventos): {_draft.CanonicalAllyId} — {T("Portador da Espada do Destino (0/7)")}";

            _isConfirmPopupOpen = true;
            if (_confirmScrim != null) _confirmScrim.style.display = DisplayStyle.Flex;
        }

        public void ConfirmPactAndStart()
        {
            if (!AvatarCustomizationData.ValidateDisplayName(_draft.DisplayName, out string clean, out _))
                return;
            _draft.DisplayName = clean;
            _draft.Sanitize();
            _draft.IsConfigured = true;
            _isConfirmPopupOpen = false;
            if (_confirmScrim != null) _confirmScrim.style.display = DisplayStyle.None;
            OnPanelClosed();
            _onConfirmed?.Invoke(_draft.Clone());
        }

        private void CycleSaveSlot()
        {
            _draft.PreferredSaveSlot = (_draft.PreferredSaveSlot % 4) + 1;
            if (_slotBadgeBtn != null)
                _slotBadgeBtn.text = $"✦ SLOT {_draft.PreferredSaveSlot} / 4";
        }

        private void HandleBackOrClose()
        {
            if (_isConfirmPopupOpen)
            {
                _isConfirmPopupOpen = false;
                if (_confirmScrim != null) _confirmScrim.style.display = DisplayStyle.None;
                return;
            }
            OnPanelClosed();
            _onBackRequested?.Invoke();
        }

        // ------------------------------------------------------------------
        // UPDATE: Gamepad + Teclado + Repaint contínuo do RenderTexture 3D
        // ------------------------------------------------------------------
        private void Update()
        {
            if (_root == null || _root.panel == null || _root.resolvedStyle.display == DisplayStyle.None)
                return;

            DesktopInputRouter.PollActiveDeviceAndRumble();
            // Painel ativo: a câmera do palco precisa ficar ligada para o idle animar (o ExclusiveUISuiteController também a mantém).
            if (_stage != null && !_stage.IsStageVisible) _stage.SetStageVisible(true);
            if (_stage != null && _stage.IsStageVisible && _stageImage != null)
            {
                if (_stageImage.image != _stage.StageTexture)
                    _stageImage.image = _stage.StageTexture;
                _stageImage.MarkDirtyRepaint();
                SyncOrbitThumbPosition();
                SyncEnvironmentWithCameraZoom();
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _uiPulseTime += dt;
            for (int i = 0; i < _statEnergyBars.Count; i++)
                _statEnergyBars[i]?.TickPulse(_uiPulseTime);
            _skillAlertView?.TickFx(_uiPulseTime);
            if (_gamepadNavCooldown > 0f)
                _gamepadNavCooldown = Mathf.Max(0f, _gamepadNavCooldown - dt);

            bool typingName = _nameField != null && _nameField.panel?.focusController?.focusedElement == _nameField;
            var kb = Keyboard.current;
            var gp = Gamepad.current;

            // Rotação 360° & Zoom pelo Analógico Direito (RS)
            Vector2 rs = DesktopInputRouter.GetRightStickVector();
            if (_stage != null && !_isConfirmPopupOpen)
            {
                if (Mathf.Abs(rs.x) > 0.05f)
                    _stage.RotateCharacter(rs.x * 160f * dt);
                if (Mathf.Abs(rs.y) > 0.12f)
                    _stage.ZoomCamera(-rs.y * 10f * dt);
            }

            // Cancelar / Voltar (ESC ou Gamepad B)
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame))
            {
                HandleBackOrClose();
                return;
            }

            if (_isConfirmPopupOpen)
            {
                if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame)))
                {
                    ConfirmPactAndStart();
                }
                return;
            }

            // LB / RB ou TAB alterna foco entre Modal Esquerdo (14 Corpos), Dock de Habilidades e Modal Direito (Classes)
            bool lbPressed = gp != null && gp.leftShoulder.wasPressedThisFrame;
            bool rbOrTabPressed = (gp != null && gp.rightShoulder.wasPressedThisFrame)
                || (!typingName && kb != null && kb.tabKey.wasPressedThisFrame);
            if (lbPressed || rbOrTabPressed)
            {
                int dir = lbPressed ? -1 : 1;
                _focusedCol = (FocusedColumn)(((int)_focusedCol + dir + 3) % 3);
                RefreshFocusHighlight();
            }

            // Navegação por teclado (Setas Cima/Baixo) na Dock Externa de Habilidades
            if (!typingName && kb != null && _focusedCol == FocusedColumn.Skills)
            {
                if (kb.upArrowKey.wasPressedThisFrame)
                    _skillAlertView?.StepSelectedSkillIndex(-1);
                else if (kb.downArrowKey.wasPressedThisFrame)
                    _skillAlertView?.StepSelectedSkillIndex(+1);
            }

            // X (Quadrado): gera nome cósmico sugerido
            if (gp != null && gp.buttonWest.wasPressedThisFrame)
                GenerateSuggestedCosmicName();

            // Start: abre modal de confirmação
            if (gp != null && gp.startButton.wasPressedThisFrame)
                OpenConfirmationModal();

            // D-Pad / Analógico Esquerdo navega pelos 14 corpos, pela lista externa de habilidades ou pelas 2 classes G1
            if (gp != null && _gamepadNavCooldown <= 0f)
            {
                Vector2 nav = DesktopInputRouter.ApplyRadialDeadzone(gp.leftStick.ReadValue(), 0.35f);
                Vector2 dpad = gp.dpad.ReadValue();
                if (dpad.sqrMagnitude > nav.sqrMagnitude) nav = dpad;

                if (nav.sqrMagnitude > 0.25f)
                {
                    _gamepadNavCooldown = 0.20f;
                    if (_focusedCol == FocusedColumn.Bodies)
                    {
                        StepBodyGridSelection(Mathf.Abs(nav.x) > Mathf.Abs(nav.y) ? (nav.x > 0 ? 1 : -1) : 0,
                                              Mathf.Abs(nav.y) >= Mathf.Abs(nav.x) ? (nav.y > 0 ? -1 : 1) : 0);
                    }
                    else if (_focusedCol == FocusedColumn.Skills)
                    {
                        int dy = nav.y > 0.15f ? -1 : (nav.y < -0.15f ? 1 : 0);
                        if (dy != 0) _skillAlertView?.StepSelectedSkillIndex(dy);
                    }
                    else
                    {
                        string nextClass = string.Equals(_draft.ArcanaClassId, AvatarCustomizationData.StarterClassSucateiro, StringComparison.OrdinalIgnoreCase)
                            ? AvatarCustomizationData.StarterClassBioAlquimista
                            : AvatarCustomizationData.StarterClassSucateiro;
                        SelectStarterClass(nextClass);
                    }
                }
            }
        }

        private void StepBodyGridSelection(int dx, int dy)
        {
            bool female = _draft.IsFemale;
            int row = 0;
            if (_draft.BodyPresetId.Length >= 3 && int.TryParse(_draft.BodyPresetId.Substring(1), out int parsed))
                row = Mathf.Clamp(parsed - 1, 0, 6);

            if (dx != 0) female = !female;
            if (dy != 0) row = (row + dy + 7) % 7;

            string nextId = (female ? "F" : "M") + (row + 1).ToString("D2");
            SelectBodyPreset(nextId);
        }

        // ------------------------------------------------------------------
        // CONSTRUÇÃO DAS 3 ZONAS + POPUPS
        // ------------------------------------------------------------------
        public void SetAttirePreviewMode(AvatarPreviewAttireMode mode)
        {
            if (_attireMode == mode) return;
            _attireMode = mode;
            RefreshAllVisuals(respawnStage: true);
        }

        private static string FormatCompactCardRole(string classId, string fallbackTranslatedRole)
        {
            if (string.Equals(classId, AvatarCustomizationData.StarterClassSucateiro, StringComparison.OrdinalIgnoreCase))
                return T("Linha de Frente · Sucata");
            if (string.Equals(classId, AvatarCustomizationData.StarterClassBioAlquimista, StringComparison.OrdinalIgnoreCase))
                return T("Catalisador · Suporte");
            if (string.IsNullOrWhiteSpace(fallbackTranslatedRole)) return string.Empty;
            int sep = fallbackTranslatedRole.IndexOf('·');
            return sep >= 0 && sep + 1 < fallbackTranslatedRole.Length
                ? fallbackTranslatedRole.Substring(sep + 1).Trim()
                : fallbackTranslatedRole.Trim();
        }

        private static string StripSummaryPrefix(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            int idx = text.IndexOf(':');
            return idx >= 0 && idx + 1 < text.Length ? text.Substring(idx + 1).Trim() : text.Trim();
        }

        private void ApplyFramedSubPanelStyle(VisualElement el)
        {
            if (el == null) return;
            el.AddToClassList("cc-subpanel-framed");
            if (_texSubPanelCosmic != null)
            {
                el.style.backgroundImage = new StyleBackground(_texSubPanelCosmic);
                el.style.backgroundColor = Color.clear;
                el.style.borderTopWidth = 0; el.style.borderBottomWidth = 0;
                el.style.borderLeftWidth = 0; el.style.borderRightWidth = 0;
            }
        }

        private VisualElement BuildLeftIdentityModal()
        {
            _leftModal = new VisualElement { name = "cc_left_identity_modal" };
            _leftModal.AddToClassList("cc-side-modal");
            if (_texSideModal != null)
            {
                _leftModal.style.backgroundImage = new StyleBackground(_texSideModal);
                _leftModal.style.backgroundColor = Color.clear;
                _leftModal.style.borderTopWidth = 0; _leftModal.style.borderBottomWidth = 0;
                _leftModal.style.borderLeftWidth = 0; _leftModal.style.borderRightWidth = 0;
            }

            // Faixa gravada do cabeçalho (exatamente dentro da banda superior 0..60px de ui_modal_side_vertical.png)
            var headerBand = new VisualElement { pickingMode = PickingMode.Ignore };
            headerBand.AddToClassList("cc-modal-header-band");
            var hdr = new Label(T("IDENTIDADE FÍSICA (14 CORPOS)")) { pickingMode = PickingMode.Ignore };
            hdr.AddToClassList("cc-section-header");
            headerBand.Add(hdr);
            _leftModal.Add(headerBand);

            var body = new VisualElement { name = "cc_left_modal_body" };
            body.AddToClassList("cc-modal-body");

            var topControls = new VisualElement { style = { flexShrink = 0 } };
            // Toggle circular M / F com símbolos vetoriais Painter2D (zero dependência de glifo da fonte)
            var gRow = new VisualElement();
            gRow.AddToClassList("cc-gender-row");
            _maleToggleBtn = new Button(() => SelectGenderArchetype(AvatarGenderArchetype.Male)) { name = "cc_toggle_male", text = "" };
            _maleToggleBtn.AddToClassList("cc-gender-toggle");
            _maleToggleBtn.AddToClassList("pd-has-art-bg");
            _maleSymbolIcon = new GenderSymbolIconElement(isFemale: false) { name = "cc_gender_icon_male", pickingMode = PickingMode.Ignore };
            _maleSymbolIcon.AddToClassList("cc-gender-symbol-canvas");
            _maleToggleBtn.Add(_maleSymbolIcon);

            _femaleToggleBtn = new Button(() => SelectGenderArchetype(AvatarGenderArchetype.Female)) { name = "cc_toggle_female", text = "" };
            _femaleToggleBtn.AddToClassList("cc-gender-toggle");
            _femaleToggleBtn.AddToClassList("pd-has-art-bg");
            _femaleSymbolIcon = new GenderSymbolIconElement(isFemale: true) { name = "cc_gender_icon_female", pickingMode = PickingMode.Ignore };
            _femaleSymbolIcon.AddToClassList("cc-gender-symbol-canvas");
            _femaleToggleBtn.Add(_femaleSymbolIcon);

            gRow.Add(_maleToggleBtn);
            gRow.Add(_femaleToggleBtn);
            topControls.Add(gRow);

            _genderCaptionLbl = new Label(T("MASCULINO (1,82 m)"));
            _genderCaptionLbl.AddToClassList("cc-gender-caption");
            topControls.Add(_genderCaptionLbl);

            // Sub-cabeçalhos das 2 colunas fixas (M01..M07 à esquerda | F01..F07 à direita)
            var colHdrs = new VisualElement { pickingMode = PickingMode.Ignore };
            colHdrs.AddToClassList("cc-body-col-headers");
            var mColHdr = new Label("✦ M01 — M07") { pickingMode = PickingMode.Ignore };
            mColHdr.AddToClassList("cc-body-col-hdr");
            var fColHdr = new Label("✦ F01 — F07") { pickingMode = PickingMode.Ignore };
            fColHdr.AddToClassList("cc-body-col-hdr");
            colHdrs.Add(mColHdr);
            colHdrs.Add(fColHdr);
            topControls.Add(colHdrs);
            body.Add(topControls);

            // Grade 2x7 real e simétrica (7 linhas explícitas de 2 colunas — nunca quebra em 3 colunas)
            var grid = new VisualElement { name = "cc_body_grid_2x7" };
            grid.AddToClassList("cc-body-grid");
            _bodySlotButtons.Clear();

            for (int r = 0; r < 7; r++)
            {
                var pairRow = new VisualElement();
                pairRow.AddToClassList("cc-body-pair-row");
                AddBodySlotButton(pairRow, AvatarPresetCatalog.AllPresets[r]);      // M01..M07
                AddBodySlotButton(pairRow, AvatarPresetCatalog.AllPresets[r + 7]);  // F01..F07
                grid.Add(pairRow);
            }
            body.Add(grid);

            var allySection = new VisualElement { name = "cc_ally_section" };
            allySection.AddToClassList("cc-ally-section");

            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("cc-divider");
            if (_texDivAstrolabe != null) div.style.backgroundImage = new StyleBackground(_texDivAstrolabe);
            allySection.Add(div);

            // Seletor do Herdeiro da Crônica (NPC / Aliado Sazonal de Eventos: Kael ou Aelira)
            var allyHdr = new Label(T("HERDEIRO DA CRÔNICA · EVENTOS"));
            allyHdr.AddToClassList("cc-subpanel-title");
            allySection.Add(allyHdr);

            var allyRow = new VisualElement();
            allyRow.AddToClassList("cc-ally-row");
            _allyKaelBtn = new Button(() => SelectCanonicalAlly(AvatarCustomizationData.CanonicalAllyKael)) { name = "cc_ally_kael_btn", text = "★ KAEL" };
            _allyKaelBtn.AddToClassList("cc-ally-btn");
            _allyKaelBtn.AddToClassList("pd-has-art-bg");
            _allyKaelBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            _allyAeliraBtn = new Button(() => SelectCanonicalAlly(AvatarCustomizationData.CanonicalAllyAelira)) { name = "cc_ally_aelira_btn", text = "★ AELIRA" };
            _allyAeliraBtn.AddToClassList("cc-ally-btn");
            _allyAeliraBtn.AddToClassList("pd-has-art-bg");
            _allyAeliraBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            allyRow.Add(_allyKaelBtn);
            allyRow.Add(_allyAeliraBtn);
            allySection.Add(allyRow);

            var allyNote = new Label(T("NPC da História · Entra na PT em eventos"));
            allyNote.AddToClassList("cc-ally-note");
            allySection.Add(allyNote);

            body.Add(allySection);
            _leftModal.Add(body);
            return _leftModal;
        }

        private void AddBodySlotButton(VisualElement grid, AvatarBodyPresetSpec spec)
        {
            string capturedId = spec.PresetId;
            var btn = new Button(() => SelectBodyPreset(capturedId))
            {
                name = "cc_body_slot_" + spec.PresetId,
                tooltip = $"{spec.DisplayLabelPt} ({spec.TargetHeightMeters:F2} m) — {spec.LineageTagPt}"
            };
            btn.AddToClassList("cc-body-slot");
            btn.AddToClassList("pd-has-art-bg");

            var portraitTex = Resources.Load<Texture2D>(spec.PortraitResourcePath)
                              ?? CharacterPortraitView.LoadPlayerTexture(spec.FallbackPortraitId, spec.Gender == AvatarGenderArchetype.Female);
            if (portraitTex != null)
            {
                var img = new Image { image = portraitTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                img.AddToClassList("cc-body-slot-portrait");
                btn.Add(img);
            }

            var tag = new Label(spec.PresetId) { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("cc-body-slot-tag");
            btn.Add(tag);

            btn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!string.Equals(_draft.BodyPresetId, capturedId, StringComparison.OrdinalIgnoreCase) && _texSlotHover != null)
                    btn.style.backgroundImage = new StyleBackground(_texSlotHover);
            });
            btn.RegisterCallback<PointerLeaveEvent>(_ => ApplyBodySlotTexture(btn, capturedId));

            _bodySlotButtons[spec.PresetId] = btn;
            grid.Add(btn);
        }

        private VisualElement BuildCenterStageAndFooter()
        {
            var col = new VisualElement { name = "cc_center_column" };
            col.AddToClassList("cc-center-column");

            // Palco 3D Interativo (área transparente de arraste 360° + scroll/duplo-clique zoom sobre cc_stage_3d_layer)
            var viewport = new VisualElement { name = "cc_stage_3d_viewport", pickingMode = PickingMode.Position };
            viewport.AddToClassList("cc-stage-viewport");

            // Botão Zoom Rosto / Corpo Inteiro com retículo vetorial Painter2D (zero emoji quebrado)
            _zoomPillBtn = new Button(ToggleBodyFaceZoom) { name = "cc_zoom_toggle_btn", text = "" };
            _zoomPillBtn.AddToClassList("cc-zoom-pill");
            _zoomPillBtn.AddToClassList("pd-has-art-bg");
            if (_texSecNormal != null)
            {
                _zoomPillBtn.style.backgroundImage = new StyleBackground(_texSecNormal);
                _zoomPillBtn.style.backgroundColor = Color.clear;
                _zoomPillBtn.style.borderTopWidth = 0; _zoomPillBtn.style.borderBottomWidth = 0;
                _zoomPillBtn.style.borderLeftWidth = 0; _zoomPillBtn.style.borderRightWidth = 0;
            }
            var zoomIcon = new ZoomReticleIconElement { name = "cc_zoom_reticle_icon", pickingMode = PickingMode.Ignore };
            zoomIcon.AddToClassList("cc-zoom-icon-canvas");
            _zoomPillLabel = new Label(T("ZOOM ROSTO")) { name = "cc_zoom_toggle_lbl", pickingMode = PickingMode.Ignore };
            _zoomPillLabel.AddToClassList("cc-zoom-pill-lbl");
            _zoomPillBtn.Add(zoomIcon);
            _zoomPillBtn.Add(_zoomPillLabel);
            _zoomPillBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (_texSecHover != null) _zoomPillBtn.style.backgroundImage = new StyleBackground(_texSecHover);
            });
            _zoomPillBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_texSecNormal != null) _zoomPillBtn.style.backgroundImage = new StyleBackground(_texSecNormal);
            });
            viewport.Add(_zoomPillBtn);

            viewport.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target is Button || evt.button != 0) return;
                float now = Time.realtimeSinceStartup;
                if (now - _lastStageClickTime < 0.30f)
                {
                    _lastStageClickTime = 0f;
                    ToggleBodyFaceZoom();
                    return;
                }
                _lastStageClickTime = now;
                _isDraggingStage = true;
                _lastDragX = evt.position.x;
                viewport.CapturePointer(evt.pointerId);
            });
            viewport.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_isDraggingStage) return;
                float dx = evt.position.x - _lastDragX;
                _lastDragX = evt.position.x;
                _stage?.RotateCharacter(-dx * 0.55f);
            });
            viewport.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isDraggingStage) return;
                _isDraggingStage = false;
                if (viewport.HasPointerCapture(evt.pointerId)) viewport.ReleasePointer(evt.pointerId);
            });
            viewport.RegisterCallback<WheelEvent>(evt =>
            {
                _stage?.ZoomCamera(evt.delta.y);
                evt.StopPropagation();
            });
            col.Add(viewport);

            // Dial Curvo Astrolábio 360° em Painter2D (trilha ouro + arco ciano ao vivo + cristal móvel + ângulo)
            _orbitTrack = new VisualElement { name = "cc_orbit_360_slider", pickingMode = PickingMode.Position };
            _orbitTrack.AddToClassList("cc-orbit-track");
            _orbitDial = new Orbit360DialElement { name = "cc_orbit_dial_canvas", pickingMode = PickingMode.Ignore };
            _orbitDial.AddToClassList("cc-orbit-dial-canvas");
            _orbitTrack.Add(_orbitDial);

            _orbitDegBadge = new Label("◂ 0° ▸") { name = "cc_orbit_deg_badge", pickingMode = PickingMode.Ignore };
            _orbitDegBadge.AddToClassList("cc-orbit-deg-badge");
            _orbitTrack.Add(_orbitDegBadge);

            _orbitThumb = new VisualElement { name = "cc_orbit_thumb", pickingMode = PickingMode.Ignore };
            _orbitThumb.AddToClassList("cc-orbit-thumb");
            _orbitTrack.Add(_orbitThumb);

            _orbitTrack.RegisterCallback<PointerEnterEvent>(_ => _orbitDial?.SetHovered(true));
            _orbitTrack.RegisterCallback<PointerLeaveEvent>(_ => _orbitDial?.SetHovered(false));
            _orbitTrack.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                _isDraggingSlider = true;
                _orbitDial?.SetHovered(true);
                _orbitTrack.CapturePointer(evt.pointerId);
                ApplySliderPointerX(evt.localPosition.x);
            });
            _orbitTrack.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (_isDraggingSlider) ApplySliderPointerX(evt.localPosition.x);
            });
            _orbitTrack.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isDraggingSlider) return;
                _isDraggingSlider = false;
                _orbitDial?.SetHovered(false);
                if (_orbitTrack.HasPointerCapture(evt.pointerId)) _orbitTrack.ReleasePointer(evt.pointerId);
            });
            col.Add(_orbitTrack);

            // Rodapé: Campo de Nome Unicode (3–16) + Gerador Cósmico + CTA Primário
            var footer = new VisualElement { name = "cc_footer_box" };
            footer.AddToClassList("cc-footer-box");

            var nameRow = new VisualElement { name = "cc_name_input_frame" };
            nameRow.AddToClassList("cc-name-row");
            if (_texNameInput != null)
            {
                nameRow.style.backgroundImage = new StyleBackground(_texNameInput);
                nameRow.style.backgroundColor = Color.clear;
                nameRow.style.borderTopWidth = 0; nameRow.style.borderBottomWidth = 0;
                nameRow.style.borderLeftWidth = 0; nameRow.style.borderRightWidth = 0;
            }

            _nameField = new TextField { name = "cc_avatar_name_field", value = _draft.DisplayName, maxLength = AvatarCustomizationData.MaxDisplayNameLength };
            _nameField.AddToClassList("cc-name-input");
            _nameField.RegisterValueChangedCallback(evt =>
            {
                _draft.DisplayName = evt.newValue ?? "";
                RefreshNameValidation();
            });
            nameRow.Add(_nameField);

            var rndBtn = new Button(GenerateSuggestedCosmicName) { name = "cc_random_name_btn", text = "✦", tooltip = T("GERAR NOME CÓSMICO") };
            rndBtn.AddToClassList("cc-random-name-btn");
            rndBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            nameRow.Add(rndBtn);
            footer.Add(nameRow);

            _nameStatusLbl = new Label(T("DIGITE O NOME DO AVATAR (3–16)")) { name = "cc_name_status_lbl" };
            _nameStatusLbl.AddToClassList("cc-name-status");
            footer.Add(_nameStatusLbl);

            _ctaBtn = new Button(OpenConfirmationModal) { name = "cc_start_journey_cta", text = T("INICIAR JORNADA") };
            _ctaBtn.AddToClassList("cc-cta-btn");
            _ctaBtn.AddToClassList("pd-has-art-bg");
            _ctaBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (_texCtaNormal != null)
            {
                _ctaBtn.style.backgroundImage = new StyleBackground(_texCtaNormal);
                _ctaBtn.style.backgroundColor = Color.clear;
                _ctaBtn.style.borderTopWidth = 0; _ctaBtn.style.borderBottomWidth = 0;
                _ctaBtn.style.borderLeftWidth = 0; _ctaBtn.style.borderRightWidth = 0;
            }
            _ctaBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (_ctaBtn.enabledSelf && _texCtaHover != null)
                    _ctaBtn.style.backgroundImage = new StyleBackground(_texCtaHover);
            });
            _ctaBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_texCtaNormal != null)
                    _ctaBtn.style.backgroundImage = new StyleBackground(_texCtaNormal);
            });
            footer.Add(_ctaBtn);
            col.Add(footer);

            return col;
        }

        private VisualElement BuildRightClassAndArmorModal()
        {
            _rightModal = new VisualElement { name = "cc_right_class_modal" };
            _rightModal.AddToClassList("cc-side-modal");
            _rightModal.AddToClassList("cc-side-modal--right");
            if (_texSideModal != null)
            {
                _rightModal.style.backgroundImage = new StyleBackground(_texSideModal);
                _rightModal.style.backgroundColor = Color.clear;
                _rightModal.style.borderTopWidth = 0; _rightModal.style.borderBottomWidth = 0;
                _rightModal.style.borderLeftWidth = 0; _rightModal.style.borderRightWidth = 0;
            }

            // 1. Cabeçalho perfeitamente encaixado na faixa gravada superior de ui_modal_side_vertical.png
            var headerBand = new VisualElement { pickingMode = PickingMode.Ignore };
            headerBand.AddToClassList("cc-modal-header-band");
            var hdr = new Label(T("RAIZ DO CLONE & CLASSE (G1)")) { pickingMode = PickingMode.Ignore };
            hdr.AddToClassList("cc-section-header");
            headerBand.Add(hdr);
            _rightModal.Add(headerBand);

            var bodyScroll = new ScrollView(ScrollViewMode.Vertical) { name = "cc_right_modal_scroll" };
            bodyScroll.AddToClassList("cc-right-scroll");
            bodyScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            bodyScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            bodyScroll.mouseWheelScrollSize = 48f;

            var body = new VisualElement { name = "cc_right_modal_body" };
            body.AddToClassList("cc-modal-body");
            body.AddToClassList("cc-modal-body--right");
            body.style.overflow = Overflow.Visible;

            // 1.5 Seletor AAA dos 3 Caminhos da Raiz de Habilidades do Personagem Principal (Sol · Vazio · Eterno)
            var pathSection = new VisualElement { name = "cc_clone_path_section" };
            pathSection.AddToClassList("cc-clone-path-section");

            var pathHdr = new Label(T("✦ ESCOLHA SEU CAMINHO (7 SKILLS + ULTIMATE AoE)")) { name = "cc_clone_path_header", pickingMode = PickingMode.Ignore };
            pathHdr.AddToClassList("cc-subpanel-title");
            pathSection.Add(pathHdr);

            var pathRow = new VisualElement { name = "cc_clone_path_row" };
            pathRow.AddToClassList("cc-clone-path-row");
            _clonePathButtons.Clear();

            ClonePathCatalog.EnsureInitialized();
            var allClonePaths = ClonePathCatalog.AllPaths;
            for (int p = 0; p < allClonePaths.Count; p++)
            {
                var pdef = allClonePaths[p];
                string pid = pdef.PathId;
                string suffix = pdef.Path == CloneOriginPath.Void ? "vazio" : (pdef.Path == CloneOriginPath.Eternal ? "eterno" : "sol");
                string shortTitle = pdef.Path == CloneOriginPath.Void ? T("VAZIO") : (pdef.Path == CloneOriginPath.Eternal ? T("ETERNO") : T("SOL"));

                var pCard = new Button(() => SelectClonePath(pid))
                {
                    name = "cc_clone_path_" + pid,
                    tooltip = $"{T(pdef.TitlePt)} — {T(pdef.DescriptionPt)}"
                };
                pCard.AddToClassList("cc-path-card");
                pCard.AddToClassList("cc-path-card--" + suffix);
                pCard.AddToClassList("pd-has-art-bg");

                var crestTex = Resources.Load<Texture2D>(pdef.CrestResourcePath);
                if (crestTex != null)
                {
                    var crestImg = new Image { image = crestTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    crestImg.AddToClassList("cc-path-crest");
                    pCard.Add(crestImg);
                }

                var pTitle = new Label(shortTitle) { pickingMode = PickingMode.Ignore };
                pTitle.AddToClassList("cc-path-card-title");
                var pTag = new Label(T(pdef.RoleTagPt)) { pickingMode = PickingMode.Ignore };
                pTag.AddToClassList("cc-path-card-tag");
                pCard.Add(pTitle);
                pCard.Add(pTag);

                _clonePathButtons[pid] = pCard;
                pathRow.Add(pCard);
            }
            pathSection.Add(pathRow);

            var pathPreview = new VisualElement { name = "cc_clone_path_preview_box" };
            pathPreview.AddToClassList("cc-path-preview-box");
            _clonePathDescLbl = new Label("") { name = "cc_clone_path_desc_lbl", pickingMode = PickingMode.Ignore };
            _clonePathDescLbl.AddToClassList("cc-path-preview-desc");
            pathPreview.Add(_clonePathDescLbl);

            _clonePathSkillsStrip = new VisualElement { name = "cc_clone_path_skills_strip" };
            _clonePathSkillsStrip.AddToClassList("cc-path-skills-strip");
            pathPreview.Add(_clonePathSkillsStrip);

            _clonePathUltLbl = new Label("") { name = "cc_clone_path_ult_lbl", pickingMode = PickingMode.Ignore };
            _clonePathUltLbl.AddToClassList("cc-path-ult-strip");
            pathPreview.Add(_clonePathUltLbl);

            pathSection.Add(pathPreview);
            body.Add(pathSection);

            var divPath = new VisualElement { pickingMode = PickingMode.Ignore };
            divPath.AddToClassList("cc-divider");
            if (_texDivAstrolabe != null) divPath.style.backgroundImage = new StyleBackground(_texDivAstrolabe);
            body.Add(divPath);

            var classHdr = new Label(T("CLASSE ARCANA INICIAL (G1)")) { pickingMode = PickingMode.Ignore };
            classHdr.AddToClassList("cc-subpanel-title");
            body.Add(classHdr);

            // 2. Cartões Tarô Full-Bleed AAA das 2 Classes Iniciais (proporção 2:3 ampliada, ZERO corte na moldura!)
            var cardsRow = new VisualElement { name = "cc_class_cards_row" };
            cardsRow.AddToClassList("cc-class-cards-row");
            _classCardButtons.Clear();
            _classCardFrameOverlays.Clear();

            for (int i = 0; i < AvatarPresetCatalog.StarterClasses.Length; i++)
            {
                var spec = AvatarPresetCatalog.StarterClasses[i];
                string cid = spec.ClassId;
                var card = new Button(() => SelectStarterClass(cid)) { name = "cc_starter_class_" + cid };
                card.AddToClassList("cc-class-card");
                card.AddToClassList("pd-has-art-bg");

                // Janela de arte full-bleed (ScaleAndCrop) + vinheta suave em Painter2D
                var artClip = new VisualElement { pickingMode = PickingMode.Ignore };
                artClip.AddToClassList("cc-class-card-art-clip");

                var iconTex = Resources.Load<Texture2D>("Textures/UI/Professions/Cards/card_" + cid);
                if (iconTex != null)
                {
                    var img = new Image { image = iconTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    img.AddToClassList("cc-class-card-portrait");
                    artClip.Add(img);
                }

                var dimLayer = new VisualElement { pickingMode = PickingMode.Ignore };
                dimLayer.AddToClassList("cc-class-card-dim");
                artClip.Add(dimLayer);

                var scrim = new ClassCardGradientScrimElement { pickingMode = PickingMode.Ignore };
                scrim.AddToClassList("cc-class-card-scrim");
                artClip.Add(scrim);
                card.Add(artClip);

                // Selo de Grau + Arcano no topo esquerdo (zero colisão com o título no rodapé)
                string arcanaPillText = string.Equals(cid, AvatarCustomizationData.StarterClassSucateiro, StringComparison.OrdinalIgnoreCase)
                    ? T("G1 · 0 O LOUCO")
                    : T("G1 · I O MAGO");
                var gradePill = new Label(arcanaPillText) { pickingMode = PickingMode.Ignore };
                gradePill.AddToClassList("cc-class-card-grade-pill");
                card.Add(gradePill);

                // Bloco inferior estruturado (título em 1 linha + subtítulo limpo abaixo, zero sobreposição)
                var caption = new VisualElement { pickingMode = PickingMode.Ignore };
                caption.AddToClassList("cc-class-card-caption");
                var tLbl = new Label(T(spec.TitlePt)) { pickingMode = PickingMode.Ignore };
                tLbl.AddToClassList("cc-class-card-title");
                var rLbl = new Label(FormatCompactCardRole(cid, T(spec.RoleTagPt))) { pickingMode = PickingMode.Ignore };
                rLbl.AddToClassList("cc-class-card-role");
                caption.Add(tLbl);
                caption.Add(rLbl);
                card.Add(caption);

                // Moldura esculpida AAA (troca ao vivo entre frame_cc_class_card_idle e frame_cc_class_card_selected)
                var frameOverlay = new VisualElement { name = "cc_card_frame_" + cid, pickingMode = PickingMode.Ignore };
                frameOverlay.AddToClassList("cc-class-card-frame-overlay");
                card.Add(frameOverlay);

                _classCardButtons[cid] = card;
                _classCardFrameOverlays[cid] = frameOverlay;
                cardsRow.Add(card);
            }
            body.Add(cardsRow);

            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("cc-divider");
            if (_texDivDiamond != null) div.style.backgroundImage = new StyleBackground(_texDivDiamond);
            body.Add(div);

            // 4. Console AAA de Atributos (Barras de Energia Chanfradas em Painter2D) + Kit Tático + Trilha G1→G5
            var statsBox = new VisualElement { name = "cc_class_stats_box" };
            statsBox.AddToClassList("cc-stats-box");
            ApplyFramedSubPanelStyle(statsBox);

            _statBarSegments.Clear();
            _statValueLabels.Clear();
            _statEnergyBars.Clear();

            string[] statTitles =
            {
                T("VIDA / RESISTÊNCIA"),
                T("PODER FÍSICO"),
                T("SINERGIA DE ÉTER"),
                T("MOBILIDADE")
            };
            Color[] statColorsA =
            {
                new Color(0.14f, 0.88f, 0.62f, 1f), // Esmeralda Vital
                new Color(0.98f, 0.58f, 0.16f, 1f), // Âmbar Solar
                new Color(0.08f, 0.84f, 1.00f, 1f), // Ciano Etérico
                new Color(0.60f, 0.46f, 1.00f, 1f)  // Violeta Astral
            };
            Color[] statColorsB =
            {
                new Color(0.56f, 1.00f, 0.84f, 1f),
                new Color(1.00f, 0.88f, 0.48f, 1f),
                new Color(0.64f, 1.00f, 1.00f, 1f),
                new Color(0.86f, 0.78f, 1.00f, 1f)
            };

            for (int s = 0; s < statTitles.Length; s++)
            {
                var row = new VisualElement();
                row.AddToClassList("cc-stat-row");

                var hdrRow = new VisualElement();
                hdrRow.AddToClassList("cc-stat-header");
                var lbl = new Label(statTitles[s]);
                lbl.AddToClassList("cc-stat-lbl");
                var valLbl = new Label("0");
                valLbl.AddToClassList("cc-stat-val");
                valLbl.style.color = statColorsB[s];
                hdrRow.Add(lbl);
                hdrRow.Add(valLbl);
                row.Add(hdrRow);
                _statValueLabels.Add(valLbl);

                var barHost = new VisualElement();
                barHost.AddToClassList("cc-stat-bar-host");

                var energyBar = new CosmicEnergyBarElement(statColorsA[s], statColorsB[s], s * 0.75f)
                {
                    name = "cc_stat_energy_bar_" + s,
                    pickingMode = PickingMode.Ignore
                };
                energyBar.AddToClassList("cc-stat-bar-canvas");
                barHost.Add(energyBar);
                _statEnergyBars.Add(energyBar);

                // Mantém segmentos semânticos sincronizados para compatibilidade de testes/USS fallback
                var segRow = new VisualElement { pickingMode = PickingMode.Ignore };
                segRow.AddToClassList("cc-stat-segments");
                var segs = new VisualElement[8];
                for (int k = 0; k < 8; k++)
                {
                    var seg = new VisualElement { pickingMode = PickingMode.Ignore };
                    seg.AddToClassList("cc-stat-seg");
                    segs[k] = seg;
                    segRow.Add(seg);
                }
                _statBarSegments.Add(segs);
                barHost.Add(segRow);

                row.Add(barHost);
                statsBox.Add(row);
            }

            var hairline = new VisualElement { pickingMode = PickingMode.Ignore };
            hairline.AddToClassList("cc-hairline");
            statsBox.Add(hairline);

            // Arsenal Principal com emblema visual limpo (as habilidades reais da classe ficam na Dock Externa à esquerda!)
            var wpnRow = new VisualElement { name = "cc_kit_weapon_row" };
            wpnRow.AddToClassList("cc-kit-row");
            var wpnBadge = new Label("★") { pickingMode = PickingMode.Ignore };
            wpnBadge.AddToClassList("cc-kit-badge");
            var wpnCol = new VisualElement();
            wpnCol.AddToClassList("cc-kit-text-col");
            var wpnTag = new Label(T("ARMA PRINCIPAL")) { pickingMode = PickingMode.Ignore };
            wpnTag.AddToClassList("cc-kit-tag");
            _kitWeaponValueLbl = new Label("") { name = "cc_kit_weapon_val", pickingMode = PickingMode.Ignore };
            _kitWeaponValueLbl.AddToClassList("cc-kit-value");
            wpnCol.Add(wpnTag);
            wpnCol.Add(_kitWeaponValueLbl);
            wpnRow.Add(wpnBadge);
            wpnRow.Add(wpnCol);
            statsBox.Add(wpnRow);

            // Trilha rápida de evolução da classe selecionada (em linha limpa e bem espaçada)
            _evoStripLbl = new Label("") { name = "cc_evolution_path_strip", pickingMode = PickingMode.Ignore };
            _evoStripLbl.AddToClassList("cc-evo-strip");
            statsBox.Add(_evoStripLbl);

            // Apontador discreto conectando o console de atributos à Dock Externa de Habilidades ao lado
            _statsSkillsPointerLbl = new Label(AvatarCreationSkillCatalogHelper.TranslateUi("stats_skills_pointer"))
            {
                name = "cc_stats_skills_pointer",
                pickingMode = PickingMode.Ignore
            };
            _statsSkillsPointerLbl.AddToClassList("cc-stats-skills-pointer");
            statsBox.Add(_statsSkillsPointerLbl);

            // Mantidos ocultos apenas para integridade de referências/testes legados (habilidades agora vivem na Dock Externa!)
            _kitSkillValueLbl = new Label("") { name = "cc_kit_skill_val", pickingMode = PickingMode.Ignore };
            _kitSkillValueLbl.AddToClassList("cc-class-summary");
            statsBox.Add(_kitSkillValueLbl);

            _classSummaryLbl = new Label("") { name = "cc_class_summary_lbl" };
            _classSummaryLbl.AddToClassList("cc-class-summary");
            statsBox.Add(_classSummaryLbl);

            body.Add(statsBox);
            bodyScroll.Add(body);
            _rightModal.Add(bodyScroll);
            return _rightModal;
        }

        private VisualElement BuildConfirmationPopup()
        {
            var scrim = new VisualElement { name = "cc_confirm_scrim" };
            scrim.AddToClassList("cc-modal-scrim");

            var popup = new VisualElement { name = "cc_confirm_popup" };
            popup.AddToClassList("cc-confirm-popup");
            if (_texConfirmPopup != null)
            {
                popup.style.backgroundImage = new StyleBackground(_texConfirmPopup);
                popup.style.backgroundColor = Color.clear;
                popup.style.borderTopWidth = 0; popup.style.borderBottomWidth = 0;
                popup.style.borderLeftWidth = 0; popup.style.borderRightWidth = 0;
            }

            var title = new Label(T("CONFIRMAR PERSONAGEM")) { name = "cc_confirm_title_lbl" };
            title.AddToClassList("cc-confirm-title");
            popup.Add(title);

            var box = new VisualElement { name = "cc_confirm_summary_box" };
            box.AddToClassList("cc-confirm-summary");
            ApplyFramedSubPanelStyle(box);
            _confirmSummaryName = new Label(); _confirmSummaryName.AddToClassList("cc-confirm-line");
            _confirmSummaryBody = new Label(); _confirmSummaryBody.AddToClassList("cc-confirm-line");
            _confirmSummaryPath = new Label { name = "cc_confirm_summary_path" }; _confirmSummaryPath.AddToClassList("cc-confirm-line");
            _confirmSummaryClass = new Label(); _confirmSummaryClass.AddToClassList("cc-confirm-line");
            _confirmSummaryAlly = new Label(); _confirmSummaryAlly.AddToClassList("cc-confirm-line");
            box.Add(_confirmSummaryName);
            box.Add(_confirmSummaryBody);
            box.Add(_confirmSummaryPath);
            box.Add(_confirmSummaryClass);
            box.Add(_confirmSummaryAlly);
            popup.Add(box);

            var row = new VisualElement();
            row.AddToClassList("cc-confirm-actions");
            var revBtn = new Button(() =>
            {
                _isConfirmPopupOpen = false;
                scrim.style.display = DisplayStyle.None;
            })
            {
                name = "cc_confirm_review_btn",
                text = T("REVISAR")
            };
            revBtn.AddToClassList("cc-tree-btn");
            revBtn.AddToClassList("pd-has-art-bg");
            revBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            revBtn.style.width = Length.Percent(44);
            revBtn.style.height = 46;
            if (_texSecNormal != null)
            {
                revBtn.style.backgroundImage = new StyleBackground(_texSecNormal);
                revBtn.style.backgroundColor = Color.clear;
                revBtn.style.borderTopWidth = 0; revBtn.style.borderBottomWidth = 0;
                revBtn.style.borderLeftWidth = 0; revBtn.style.borderRightWidth = 0;
            }
            revBtn.RegisterCallback<PointerEnterEvent>(_ => { if (_texSecHover != null) revBtn.style.backgroundImage = new StyleBackground(_texSecHover); });
            revBtn.RegisterCallback<PointerLeaveEvent>(_ => { if (_texSecNormal != null) revBtn.style.backgroundImage = new StyleBackground(_texSecNormal); });

            var okBtn = new Button(ConfirmPactAndStart)
            {
                name = "cc_confirm_accept_btn",
                text = T("CONFIRMAR E INICIAR")
            };
            okBtn.AddToClassList("cc-cta-btn");
            okBtn.AddToClassList("pd-has-art-bg");
            okBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            okBtn.style.width = Length.Percent(52);
            okBtn.style.height = 46;
            if (_texCtaNormal != null)
            {
                okBtn.style.backgroundImage = new StyleBackground(_texCtaNormal);
                okBtn.style.backgroundColor = Color.clear;
                okBtn.style.borderTopWidth = 0; okBtn.style.borderBottomWidth = 0;
                okBtn.style.borderLeftWidth = 0; okBtn.style.borderRightWidth = 0;
            }
            okBtn.RegisterCallback<PointerEnterEvent>(_ => { if (_texCtaHover != null) okBtn.style.backgroundImage = new StyleBackground(_texCtaHover); });
            okBtn.RegisterCallback<PointerLeaveEvent>(_ => { if (_texCtaNormal != null) okBtn.style.backgroundImage = new StyleBackground(_texCtaNormal); });

            row.Add(revBtn);
            row.Add(okBtn);
            popup.Add(row);
            scrim.Add(popup);
            return scrim;
        }

        // ------------------------------------------------------------------
        // REFRESH VISUAL & HELPERS
        // ------------------------------------------------------------------
        private void RefreshAllVisuals(bool respawnStage)
        {
            // Gênero toggles + ícones vetoriais Painter2D
            bool fem = _draft.IsFemale;
            _maleToggleBtn?.EnableInClassList("cc-gender-toggle--active", !fem);
            _femaleToggleBtn?.EnableInClassList("cc-gender-toggle--active", fem);
            _maleSymbolIcon?.SetActive(!fem);
            _femaleSymbolIcon?.SetActive(fem);
            ApplyToggleTexture(_maleToggleBtn, !fem);
            ApplyToggleTexture(_femaleToggleBtn, fem);
            if (_genderCaptionLbl != null)
                _genderCaptionLbl.text = fem ? T("FEMININO (1,72 m)") : T("MASCULINO (1,82 m)");

            // 14 Body slots
            foreach (var kv in _bodySlotButtons)
            {
                bool sel = string.Equals(kv.Key, _draft.BodyPresetId, StringComparison.OrdinalIgnoreCase);
                kv.Value.EnableInClassList("cc-body-slot--selected", sel);
                ApplyBodySlotTexture(kv.Value, kv.Key);
            }

            // Aliado canônico (Kael / Aelira)
            bool allyAelira = _draft.CanonicalAllyIsFemale;
            _allyKaelBtn?.EnableInClassList("cc-ally-btn--active", !allyAelira);
            _allyAeliraBtn?.EnableInClassList("cc-ally-btn--active", allyAelira);
            ApplySecondaryButtonTex(_allyKaelBtn, !allyAelira);
            ApplySecondaryButtonTex(_allyAeliraBtn, allyAelira);

            // Raiz do Clone (3 Caminhos: Sol / Vazio / Eterno) + prévia visual das 7 skills e Ultimate AoE
            var clonePath = ClonePathCatalog.GetPath(_draft.ClonePathId);
            if (clonePath != null)
            {
                _draft.ClonePathId = clonePath.PathId;
                foreach (var kv in _clonePathButtons)
                {
                    bool isSel = string.Equals(kv.Key, clonePath.PathId, StringComparison.OrdinalIgnoreCase);
                    kv.Value.EnableInClassList("cc-path-card--selected", isSel);
                }
                if (_clonePathDescLbl != null)
                    _clonePathDescLbl.text = $"{T(clonePath.TitlePt)} — {T(clonePath.DescriptionPt)}";

                if (_clonePathSkillsStrip != null)
                {
                    _clonePathSkillsStrip.Clear();
                    for (int si = 0; si < clonePath.Skills.Count; si++)
                    {
                        var sk = clonePath.Skills[si];
                        int slot1Based = si + 1;
                        var slotEl = new VisualElement
                        {
                            name = "cc_clone_path_skill_icon_" + si,
                            focusable = true
                        };
                        slotEl.AddToClassList("cc-path-skill-mini");
                        if (sk.IsCapstone)
                            slotEl.AddToClassList("cc-path-skill-mini--ult");
                        var skTex = CombatSkillIconResolver.Resolve(sk.SkillId) ?? Resources.Load<Texture2D>(sk.ThumbnailResourcePath);
                        if (skTex != null)
                        {
                            slotEl.style.backgroundImage = new StyleBackground(skTex);
                            slotEl.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                        }
                        var capturedPath = clonePath;
                        var capturedSk = sk;
                        slotEl.RegisterCallback<PointerEnterEvent>(_ =>
                        {
                            var cardData = AvatarCreationSkillCatalogHelper.BuildClonePathSkillData(capturedPath, capturedSk, slot1Based);
                            _skillAlertView?.ShowSkillAlert(cardData, slotEl);
                        });
                        slotEl.RegisterCallback<PointerLeaveEvent>(_ => _skillAlertView?.HideSkillAlert(capturedSk.SkillId));
                        slotEl.RegisterCallback<FocusInEvent>(_ =>
                        {
                            var cardData = AvatarCreationSkillCatalogHelper.BuildClonePathSkillData(capturedPath, capturedSk, slot1Based);
                            _skillAlertView?.ShowSkillAlert(cardData, slotEl);
                        });
                        slotEl.RegisterCallback<FocusOutEvent>(_ => _skillAlertView?.HideSkillAlert(capturedSk.SkillId));
                        _clonePathSkillsStrip.Add(slotEl);
                    }
                }

                if (_clonePathUltLbl != null)
                {
                    string ultTitle = ClonePathCatalog.TryGetSkill(clonePath.UltimateSkillId, out var ultSk) ? T(ultSk.TitlePt) : "";
                    _clonePathUltLbl.text = $"★ ULTIMATE AoE: {ultTitle}";
                }
            }

            // Classes G1 + molduras AAA dos cartões + 4 barras de energia Painter2D
            var classSpec = AvatarPresetCatalog.GetStarterClass(_draft.ArcanaClassId);
            foreach (var kv in _classCardButtons)
            {
                bool isSel = string.Equals(kv.Key, classSpec.ClassId, StringComparison.OrdinalIgnoreCase);
                kv.Value.EnableInClassList("cc-class-card--selected", isSel);
                if (_classCardFrameOverlays.TryGetValue(kv.Key, out var overlay) && overlay != null)
                {
                    Texture2D frameTex = isSel ? _texClassCardSelected : _texClassCardIdle;
                    if (frameTex != null)
                        overlay.style.backgroundImage = new StyleBackground(frameTex);
                }
            }

            float[] barValues = { classSpec.BarVitality, classSpec.BarPhysicalPower, classSpec.BarAetherSynergy, classSpec.BarMobility };
            for (int b = 0; b < _statBarSegments.Count && b < barValues.Length; b++)
            {
                float norm = Mathf.Clamp01(barValues[b]);
                int lit = Mathf.RoundToInt(norm * _statBarSegments[b].Length);
                for (int k = 0; k < _statBarSegments[b].Length; k++)
                    _statBarSegments[b][k].EnableInClassList("cc-stat-seg--filled", k < lit);
                if (b < _statValueLabels.Count && _statValueLabels[b] != null)
                    _statValueLabels[b].text = Mathf.RoundToInt(norm * 100f).ToString();
                if (b < _statEnergyBars.Count && _statEnergyBars[b] != null)
                    _statEnergyBars[b].SetValue(norm);
            }

            string weaponTranslated = T(classSpec.WeaponSummaryPt);
            string skillTranslated = T(classSpec.StarterSkillSummaryPt);
            if (_classSummaryLbl != null)
                _classSummaryLbl.text = $"{weaponTranslated}\n{skillTranslated}";
            if (_kitWeaponValueLbl != null)
                _kitWeaponValueLbl.text = StripSummaryPrefix(weaponTranslated);
            if (_kitSkillValueLbl != null)
                _kitSkillValueLbl.text = StripSummaryPrefix(skillTranslated);
            if (_evoStripLbl != null)
            {
                bool isSucateiro = string.Equals(classSpec.ClassId, AvatarCustomizationData.StarterClassSucateiro, StringComparison.OrdinalIgnoreCase);
                _evoStripLbl.text = isSucateiro
                    ? T("G1 Sucateiro  ▸  G2 Vanguarda · Saqueador  ▸  G5 Núcleo")
                    : T("G1 Bio-Alquimista  ▸  G2 Luminar · Terraformador  ▸  G5 Oráculo");
            }
            if (_statsSkillsPointerLbl != null)
                _statsSkillsPointerLbl.text = AvatarCreationSkillCatalogHelper.TranslateUi("stats_skills_pointer");

            // Atualiza a Dock Externa Vertical de Habilidades com as skills reais da classe selecionada
            _skillAlertView?.RefreshForClass(classSpec.ClassId);
            _skillAlertView?.SyncDockLayout(_rightModal);

            RefreshNameValidation();
            RefreshFocusHighlight();

            if (respawnStage && _stage != null)
            {
                _stage.SpawnCustomAvatarPreview(_draft, _attireMode);
                if (_stageImage != null)
                    _stageImage.image = _stage.StageTexture;
            }
        }

        private void RefreshNameValidation()
        {
            bool ok = AvatarCustomizationData.ValidateDisplayName(_draft.DisplayName, out _, out string errKey);
            if (_ctaBtn != null)
            {
                _ctaBtn.SetEnabled(ok);
                _ctaBtn.EnableInClassList("cc-cta-btn--disabled", !ok);
            }
            if (_nameStatusLbl != null)
            {
                if (ok)
                {
                    _nameStatusLbl.text = $"✦ {_draft.DisplayName.Trim()} · OK";
                    _nameStatusLbl.style.color = new Color(0.45f, 0.96f, 0.72f);
                }
                else
                {
                    _nameStatusLbl.text = T("DIGITE O NOME DO AVATAR (3–16)");
                    _nameStatusLbl.style.color = errKey == "avatar_name_invalid_chars"
                        ? new Color(1.00f, 0.44f, 0.44f)
                        : new Color(0.95f, 0.78f, 0.42f);
                }
            }
        }

        private void RefreshFocusHighlight()
        {
            _leftModal?.EnableInClassList("cc-side-modal--focused", _focusedCol == FocusedColumn.Bodies);
            _rightModal?.EnableInClassList("cc-side-modal--focused", _focusedCol == FocusedColumn.Classes);
            _skillAlertView?.SetDockFocused(_focusedCol == FocusedColumn.Skills);
        }

        private void ApplySliderPointerX(float localX)
        {
            if (_orbitTrack == null || _stage == null) return;
            float w = _orbitTrack.layout.width > 20f ? _orbitTrack.layout.width : 344f;
            float pad = 22f;
            float t = Mathf.Clamp01((localX - pad) / Mathf.Max(10f, w - pad * 2f));
            _stage.SetYawAbsolute((t - 0.5f) * 360f);
            SyncOrbitThumbPosition();
        }

        private void SyncOrbitThumbPosition()
        {
            if (_orbitTrack == null || _stage == null) return;
            float w = _orbitTrack.layout.width > 20f ? _orbitTrack.layout.width : 344f;
            float yaw = Mathf.Repeat(_stage.CurrentYawDegrees + 180f, 360f) - 180f;
            float t = Mathf.Clamp01((yaw + 180f) / 360f);
            _orbitDial?.SetNormalized(t);
            if (_orbitDegBadge != null)
            {
                int deg = Mathf.RoundToInt(yaw);
                _orbitDegBadge.text = deg == 0 ? "◂ 0° ▸" : (deg > 0 ? $"◂ +{deg}° ▸" : $"◂ {deg}° ▸");
            }
            if (_orbitThumb != null)
            {
                float archY = Mathf.Sin(t * Mathf.PI) * -9f;
                _orbitThumb.style.left = t * (w - 18f);
                _orbitThumb.style.top = 14f + archY;
            }
        }

        private void ApplyBodySlotTexture(Button btn, string presetId)
        {
            bool sel = string.Equals(_draft.BodyPresetId, presetId, StringComparison.OrdinalIgnoreCase);
            Texture2D tex = sel ? _texSlotSelected : _texSlotNormal;
            if (tex != null)
            {
                btn.style.backgroundImage = new StyleBackground(tex);
                btn.style.backgroundColor = Color.clear;
                btn.style.borderTopWidth = 0; btn.style.borderBottomWidth = 0;
                btn.style.borderLeftWidth = 0; btn.style.borderRightWidth = 0;
            }
        }

        private void ApplyToggleTexture(Button btn, bool active)
        {
            if (btn == null) return;
            Texture2D tex = active ? _texToggleActive : _texToggleIdle;
            if (tex != null)
            {
                btn.style.backgroundImage = new StyleBackground(tex);
                btn.style.backgroundColor = Color.clear;
                btn.style.borderTopWidth = 0; btn.style.borderBottomWidth = 0;
                btn.style.borderLeftWidth = 0; btn.style.borderRightWidth = 0;
            }
        }

        private void ApplySecondaryButtonTex(Button btn, bool active)
        {
            if (btn == null) return;
            Texture2D tex = active ? _texSecHover : _texSecNormal;
            if (tex != null)
            {
                btn.style.backgroundImage = new StyleBackground(tex);
                btn.style.backgroundColor = Color.clear;
                btn.style.borderTopWidth = 0; btn.style.borderBottomWidth = 0;
                btn.style.borderLeftWidth = 0; btn.style.borderRightWidth = 0;
            }
        }

        private void LoadSprites()
        {
            _texBgStage = Resources.Load<Texture2D>(ResourceDir + "bg_char_creation_stage");
            _texOuterFrame = Resources.Load<Texture2D>(ResourceDir + "ui_outer_screen_margins");
            _texSideModal = Resources.Load<Texture2D>(ResourceDir + "ui_modal_side_vertical");
            _texConfirmPopup = Resources.Load<Texture2D>(ResourceDir + "modal_confirm_popup");
            _texNameInput = Resources.Load<Texture2D>(ResourceDir + "input_hero_name");
            _texSlotNormal = Resources.Load<Texture2D>(ResourceDir + "slot_body_normal");
            _texSlotHover = Resources.Load<Texture2D>(ResourceDir + "slot_body_hover");
            _texSlotSelected = Resources.Load<Texture2D>(ResourceDir + "slot_body_selected");
            _texToggleIdle = Resources.Load<Texture2D>(ResourceDir + "toggle_circle_idle");
            _texToggleActive = Resources.Load<Texture2D>(ResourceDir + "toggle_circle_active");
            _texCtaNormal = Resources.Load<Texture2D>(ResourceDir + "btn_cta_normal");
            _texCtaHover = Resources.Load<Texture2D>(ResourceDir + "btn_cta_hover");
            _texSecNormal = Resources.Load<Texture2D>(ResourceDir + "btn_secondary_normal");
            _texSecHover = Resources.Load<Texture2D>(ResourceDir + "btn_secondary_hover");
            _texDivDiamond = Resources.Load<Texture2D>(ResourceDir + "divider_diamond");
            _texDivAstrolabe = Resources.Load<Texture2D>(ResourceDir + "divider_astrolabe");
            _texOrbitSlider = Resources.Load<Texture2D>(ResourceDir + "slider_orbit_360");
            _texCloseX = Resources.Load<Texture2D>(ResourceDir + "btn_close_x");
            _texSubPanelCosmic = Resources.Load<Texture2D>(ResourceDir + "frame_cc_subpanel_cosmic");
            _texClassCardIdle = Resources.Load<Texture2D>(ResourceDir + "frame_cc_class_card_idle");
            _texClassCardSelected = Resources.Load<Texture2D>(ResourceDir + "frame_cc_class_card_selected");
        }

        // ------------------------------------------------------------------
        // ELEMENTOS PAINTER2D AAA (VINHETA, BARRAS, SÍMBOLOS M/F, RETÍCULO ZOOM E DIAL 360°)
        // ------------------------------------------------------------------
        private sealed class ClassCardGradientScrimElement : VisualElement
        {
            public ClassCardGradientScrimElement()
            {
                generateVisualContent += OnGenerate;
            }

            private void OnGenerate(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 1f || r.height <= 1f) return;
                var p = mgc.painter2D;

                // Gradiente vertical suave em 10 faixas (zero borda dura sobre a arte do retrato)
                const int steps = 10;
                float bandH = r.height / steps;
                for (int i = 0; i < steps; i++)
                {
                    float t = (i + 1f) / steps;
                    float alpha = Mathf.Pow(t, 1.55f) * 0.96f;
                    p.fillColor = new Color(0.015f, 0.035f, 0.075f, alpha);
                    p.BeginPath();
                    p.MoveTo(new Vector2(0f, i * bandH));
                    p.LineTo(new Vector2(r.width, i * bandH));
                    p.LineTo(new Vector2(r.width, (i + 1) * bandH + 0.6f));
                    p.LineTo(new Vector2(0f, (i + 1) * bandH + 0.6f));
                    p.ClosePath();
                    p.Fill();
                }

                // Filete sutil ouro-ciano acima da legenda
                float lineY = r.height * 0.34f;
                p.strokeColor = new Color(0.88f, 0.74f, 0.40f, 0.34f);
                p.lineWidth = 1f;
                p.BeginPath();
                p.MoveTo(new Vector2(r.width * 0.14f, lineY));
                p.LineTo(new Vector2(r.width * 0.86f, lineY));
                p.Stroke();
            }
        }

        private sealed class CosmicEnergyBarElement : VisualElement
        {
            private readonly Color _colorStart;
            private readonly Color _colorEnd;
            private readonly float _phaseOffset;
            private float _value = 0.5f;
            private float _pulseTime;

            public CosmicEnergyBarElement(Color colorStart, Color colorEnd, float phaseOffset)
            {
                _colorStart = colorStart;
                _colorEnd = colorEnd;
                _phaseOffset = phaseOffset;
                generateVisualContent += OnGenerate;
            }

            public void SetValue(float normalized)
            {
                float clamped = Mathf.Clamp01(normalized);
                if (Mathf.Approximately(_value, clamped)) return;
                _value = clamped;
                MarkDirtyRepaint();
            }

            public void TickPulse(float t)
            {
                _pulseTime = t;
                MarkDirtyRepaint();
            }

            private void OnGenerate(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 4f || r.height <= 2f) return;
                var p = mgc.painter2D;

                const int segCount = 8;
                const float gap = 3.5f;
                const float slant = 3.2f;
                float usableW = r.width - slant - gap * (segCount - 1);
                if (usableW <= 8f) return;
                float segW = usableW / segCount;
                float exactFill = _value * segCount;
                float pulse = 0.5f + 0.5f * Mathf.Sin(_pulseTime * 3.1f + _phaseOffset);

                // Trilha metálica rebaixada
                p.fillColor = new Color(0.02f, 0.05f, 0.10f, 0.88f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, r.height));
                p.LineTo(new Vector2(slant, 0f));
                p.LineTo(new Vector2(r.width, 0f));
                p.LineTo(new Vector2(r.width - slant, r.height));
                p.ClosePath();
                p.Fill();

                for (int i = 0; i < segCount; i++)
                {
                    float x0 = i * (segW + gap);
                    float x1 = x0 + segW;
                    float fill = Mathf.Clamp01(exactFill - i);
                    float tCol = (i + 0.5f) / segCount;

                    // Célula vazia metálica
                    p.fillColor = new Color(0.09f, 0.17f, 0.26f, 0.72f);
                    DrawParallelogram(p, x0, x1, 1f, r.height - 1f, slant);

                    if (fill > 0.02f)
                    {
                        float fx1 = Mathf.Lerp(x0, x1, fill);
                        Color baseCol = Color.Lerp(_colorStart, _colorEnd, tCol);
                        bool isLeading = (exactFill - i) > 0.02f && (exactFill - i) <= 1.08f;
                        float glowBoost = isLeading ? (0.14f + 0.18f * pulse) : (0.04f * pulse);
                        Color lit = new Color(
                            Mathf.Clamp01(baseCol.r + glowBoost),
                            Mathf.Clamp01(baseCol.g + glowBoost),
                            Mathf.Clamp01(baseCol.b + glowBoost),
                            0.98f);

                        // Halo suave em volta da célula acesa
                        p.fillColor = new Color(baseCol.r, baseCol.g, baseCol.b, isLeading ? 0.32f + 0.14f * pulse : 0.20f);
                        DrawParallelogram(p, x0 - 0.8f, fx1 + 0.8f, 0f, r.height, slant);

                        // Corpo luminoso chanfrado
                        p.fillColor = lit;
                        DrawParallelogram(p, x0, fx1, 1.2f, r.height - 1.2f, slant);

                        // Brilho especular superior (efeito vidro/plasma AAA)
                        p.fillColor = new Color(1f, 1f, 1f, isLeading ? 0.52f : 0.34f);
                        DrawParallelogram(p, x0 + 0.6f, fx1 - 0.4f, 1.4f, Mathf.Min(3.4f, r.height * 0.38f), slant * 0.45f);
                    }
                }
            }

            private static void DrawParallelogram(Painter2D p, float x0, float x1, float yTop, float yBot, float slant)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(x0, yBot));
                p.LineTo(new Vector2(x0 + slant, yTop));
                p.LineTo(new Vector2(x1 + slant, yTop));
                p.LineTo(new Vector2(x1, yBot));
                p.ClosePath();
                p.Fill();
            }
        }

        private sealed class GenderSymbolIconElement : VisualElement
        {
            private readonly bool _isFemale;
            private bool _active;

            public GenderSymbolIconElement(bool isFemale)
            {
                _isFemale = isFemale;
                generateVisualContent += OnGenerate;
            }

            public void SetActive(bool active)
            {
                if (_active == active) return;
                _active = active;
                MarkDirtyRepaint();
            }

            private void OnGenerate(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 4f || r.height <= 4f) return;
                var p = mgc.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;

                float s = Mathf.Min(r.width, r.height);
                Vector2 mid = new Vector2(r.width * 0.5f, r.height * 0.5f);
                Color glow = _active ? new Color(0.28f, 0.94f, 1.00f, 0.48f) : new Color(0.86f, 0.72f, 0.38f, 0.22f);
                Color stroke = _active ? new Color(0.95f, 0.99f, 1.00f, 1f) : new Color(0.84f, 0.88f, 0.94f, 0.86f);

                DrawSymbol(p, mid, s, glow, 4.6f);
                DrawSymbol(p, mid, s, stroke, 2.2f);
            }

            private void DrawSymbol(Painter2D p, Vector2 mid, float s, Color col, float lw)
            {
                p.strokeColor = col;
                p.lineWidth = lw;

                if (!_isFemale)
                {
                    // Marte (♂): círculo inferior-esquerdo + haste 45° + ponta de flecha
                    float rad = s * 0.24f;
                    Vector2 c = mid + new Vector2(-s * 0.08f, s * 0.09f);
                    p.BeginPath();
                    p.Arc(c, rad, 0f, 360f);
                    p.Stroke();

                    Vector2 start = c + new Vector2(rad * 0.71f, -rad * 0.71f);
                    Vector2 tip = mid + new Vector2(s * 0.32f, -s * 0.32f);
                    p.BeginPath();
                    p.MoveTo(start);
                    p.LineTo(tip);
                    p.MoveTo(tip + new Vector2(-s * 0.20f, 0f));
                    p.LineTo(tip);
                    p.LineTo(tip + new Vector2(0f, s * 0.20f));
                    p.Stroke();
                }
                else
                {
                    // Vênus (♀): círculo superior + haste vertical + barra horizontal
                    float rad = s * 0.24f;
                    Vector2 c = mid + new Vector2(0f, -s * 0.12f);
                    p.BeginPath();
                    p.Arc(c, rad, 0f, 360f);
                    p.Stroke();

                    float stemTop = c.y + rad;
                    float stemBot = mid.y + s * 0.37f;
                    float crossY = Mathf.Lerp(stemTop, stemBot, 0.56f);
                    float crossHalf = s * 0.18f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x, stemTop));
                    p.LineTo(new Vector2(c.x, stemBot));
                    p.MoveTo(new Vector2(c.x - crossHalf, crossY));
                    p.LineTo(new Vector2(c.x + crossHalf, crossY));
                    p.Stroke();
                }
            }
        }

        private sealed class ZoomReticleIconElement : VisualElement
        {
            public ZoomReticleIconElement()
            {
                generateVisualContent += OnGenerate;
            }

            private void OnGenerate(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 4f || r.height <= 4f) return;
                var p = mgc.painter2D;
                p.lineCap = LineCap.Round;

                float s = Mathf.Min(r.width, r.height);
                Vector2 c = new Vector2(r.width * 0.44f, r.height * 0.44f);
                float rad = s * 0.30f;

                // Halo ciano suave
                p.strokeColor = new Color(0.25f, 0.92f, 1.00f, 0.40f);
                p.lineWidth = 3.4f;
                p.BeginPath();
                p.Arc(c, rad, 0f, 360f);
                p.Stroke();

                // Lente + cabo da lupa sci-fi + ponto central
                p.strokeColor = new Color(0.76f, 0.98f, 1.00f, 1f);
                p.lineWidth = 1.8f;
                p.BeginPath();
                p.Arc(c, rad, 0f, 360f);
                p.Stroke();

                Vector2 h0 = c + new Vector2(rad * 0.72f, rad * 0.72f);
                Vector2 h1 = c + new Vector2(s * 0.46f, s * 0.46f);
                p.BeginPath();
                p.MoveTo(h0);
                p.LineTo(h1);
                p.Stroke();

                p.fillColor = new Color(0.98f, 0.86f, 0.48f, 0.95f);
                p.BeginPath();
                p.Arc(c, 1.6f, 0f, 360f);
                p.Fill();
            }
        }

        private sealed class Orbit360DialElement : VisualElement
        {
            private float _t = 0.5f;
            private bool _hovered;

            public Orbit360DialElement()
            {
                generateVisualContent += OnGenerate;
            }

            public void SetNormalized(float t)
            {
                float c = Mathf.Clamp01(t);
                if (Mathf.Approximately(_t, c)) return;
                _t = c;
                MarkDirtyRepaint();
            }

            public void SetHovered(bool hovered)
            {
                if (_hovered == hovered) return;
                _hovered = hovered;
                MarkDirtyRepaint();
            }

            private static Vector2 EvalArcPoint(float u, float xLeft, float xRight, float yBase, float archLift)
            {
                float x = Mathf.Lerp(xLeft, xRight, u);
                float y = yBase - Mathf.Sin(u * Mathf.PI) * archLift;
                return new Vector2(x, y);
            }

            private void OnGenerate(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 30f || r.height <= 12f) return;
                var p = mgc.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;

                float pad = 22f;
                float xL = pad;
                float xR = r.width - pad;
                float yBase = 24f;
                float archLift = 12f;
                const int samples = 28;

                // 1. Sombra / base obsidiana do arco astrolábio
                p.strokeColor = new Color(0.02f, 0.05f, 0.10f, 0.92f);
                p.lineWidth = 12f;
                p.BeginPath();
                for (int i = 0; i <= samples; i++)
                {
                    Vector2 pt = EvalArcPoint(i / (float)samples, xL, xR, yBase, archLift);
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.Stroke();

                // 2. Filete metálico dourado externo do arco
                p.strokeColor = new Color(0.84f, 0.69f, 0.36f, _hovered ? 0.92f : 0.72f);
                p.lineWidth = 5.4f;
                p.BeginPath();
                for (int i = 0; i <= samples; i++)
                {
                    Vector2 pt = EvalArcPoint(i / (float)samples, xL, xR, yBase, archLift);
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.Stroke();

                // 3. Canaleta interna escura
                p.strokeColor = new Color(0.05f, 0.11f, 0.18f, 0.96f);
                p.lineWidth = 3.2f;
                p.BeginPath();
                for (int i = 0; i <= samples; i++)
                {
                    Vector2 pt = EvalArcPoint(i / (float)samples, xL, xR, yBase, archLift);
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.Stroke();

                // 4. Marcações de grau (13 divisões ao longo do astrolábio)
                for (int k = 0; k <= 12; k++)
                {
                    float u = k / 12f;
                    Vector2 pt = EvalArcPoint(u, xL, xR, yBase, archLift);
                    bool major = (k == 0 || k == 6 || k == 12);
                    float tickLen = major ? 5.5f : 3.2f;
                    p.strokeColor = major ? new Color(0.95f, 0.82f, 0.48f, 0.88f) : new Color(0.76f, 0.68f, 0.46f, 0.50f);
                    p.lineWidth = major ? 1.5f : 1.0f;
                    p.BeginPath();
                    p.MoveTo(pt + new Vector2(0f, -tickLen - 2.6f));
                    p.LineTo(pt + new Vector2(0f, -2.6f));
                    p.Stroke();
                }

                // 5. Trilha luminosa ciano do centro (0°) até o ângulo atual
                float uStart = Mathf.Min(0.5f, _t);
                float uEnd = Mathf.Max(0.5f, _t);
                if (uEnd - uStart > 0.004f)
                {
                    p.strokeColor = new Color(0.24f, 0.92f, 1.00f, _hovered ? 0.55f : 0.36f);
                    p.lineWidth = 6.2f;
                    p.BeginPath();
                    for (int i = 0; i <= 16; i++)
                    {
                        float u = Mathf.Lerp(uStart, uEnd, i / 16f);
                        Vector2 pt = EvalArcPoint(u, xL, xR, yBase, archLift);
                        if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                    }
                    p.Stroke();

                    p.strokeColor = new Color(0.52f, 0.98f, 1.00f, 0.98f);
                    p.lineWidth = 2.6f;
                    p.BeginPath();
                    for (int i = 0; i <= 16; i++)
                    {
                        float u = Mathf.Lerp(uStart, uEnd, i / 16f);
                        Vector2 pt = EvalArcPoint(u, xL, xR, yBase, archLift);
                        if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                    }
                    p.Stroke();
                }

                // 6. Cristal diamante móvel no ponto exato do arco
                Vector2 thumb = EvalArcPoint(_t, xL, xR, yBase, archLift);
                float rx = _hovered ? 8.5f : 7.5f;
                float ry = _hovered ? 10.5f : 9.2f;

                // Halo do cristal
                p.fillColor = new Color(0.26f, 0.94f, 1.00f, _hovered ? 0.42f : 0.26f);
                p.BeginPath();
                p.Arc(thumb, ry * 1.15f, 0f, 360f);
                p.Fill();

                // Engaste dourado do diamante
                p.fillColor = new Color(0.92f, 0.76f, 0.38f, 1f);
                p.BeginPath();
                p.MoveTo(thumb + new Vector2(0f, -ry));
                p.LineTo(thumb + new Vector2(rx, 0f));
                p.LineTo(thumb + new Vector2(0f, ry));
                p.LineTo(thumb + new Vector2(-rx, 0f));
                p.ClosePath();
                p.Fill();

                // Núcleo cristal ciano brilhante
                p.fillColor = new Color(0.36f, 0.95f, 1.00f, 1f);
                p.BeginPath();
                p.MoveTo(thumb + new Vector2(0f, -ry * 0.66f));
                p.LineTo(thumb + new Vector2(rx * 0.66f, 0f));
                p.LineTo(thumb + new Vector2(0f, ry * 0.66f));
                p.LineTo(thumb + new Vector2(-rx * 0.66f, 0f));
                p.ClosePath();
                p.Fill();

                // Brilho especular central branco
                p.fillColor = new Color(1f, 1f, 1f, 0.92f);
                p.BeginPath();
                p.MoveTo(thumb + new Vector2(0f, -ry * 0.32f));
                p.LineTo(thumb + new Vector2(rx * 0.28f, -ry * 0.04f));
                p.LineTo(thumb + new Vector2(0f, ry * 0.20f));
                p.LineTo(thumb + new Vector2(-rx * 0.28f, -ry * 0.04f));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
