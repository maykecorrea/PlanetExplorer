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
    ///   executando <c>Idle_Authored_*</c>, rotação 360° (arraste, slider curvo e RS.x) e zoom Corpo↔Rosto (Scroll / RS.y);
    /// - Simulador ao vivo <c>&lt; Traje Base #1A1D24 | Armadura G1 | Preview G5 &gt;</c> e preview das 22 Classes;
    /// - Navegação completa Teclado/Mouse + Gamepad (<see cref="DesktopInputRouter"/>: LB/RB, D-Pad/LS, RS, Y traje, X nome).
    /// </summary>
    public sealed class AvatarCreationScreenController : MonoBehaviour
    {
        public const string ResourceDir = "UI/CharacterCreation/";
        public const string StyleSheetResource = "UI/CharacterCreation/AvatarCreationScreen";

        private enum FocusedColumn { Bodies = 0, Classes = 1 }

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
            CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael,
            PreferredSaveSlot = 1
        };

        private AvatarPreviewAttireMode _attireMode = AvatarPreviewAttireMode.BaseUndersuit;
        private FocusedColumn _focusedCol = FocusedColumn.Bodies;
        private bool _zoomFace;
        private bool _isConfirmPopupOpen;
        private bool _isTreeModalOpen;
        private bool _isDraggingStage;
        private bool _isDraggingSlider;
        private float _lastDragX;
        private float _lastStageClickTime;
        private float _gamepadNavCooldown;
        private int _cosmicNameSeed = 17;

        // Referências de UI
        private VisualElement _leftModal;
        private VisualElement _rightModal;
        private Button _slotBadgeBtn;
        private Button _maleToggleBtn;
        private Button _femaleToggleBtn;
        private Label _genderCaptionLbl;
        private readonly Dictionary<string, Button> _bodySlotButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private Button _allyKaelBtn;
        private Button _allyAeliraBtn;
        private Image _stageImage;
        private Button _zoomPillBtn;
        private VisualElement _orbitTrack;
        private VisualElement _orbitThumb;
        private readonly Dictionary<string, Button> _classCardButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private readonly List<VisualElement[]> _statBarSegments = new List<VisualElement[]>(4);
        private Label _classSummaryLbl;
        private Label _attireModeLbl;
        private TextField _nameField;
        private Label _nameStatusLbl;
        private Button _ctaBtn;
        private VisualElement _confirmScrim;
        private Label _confirmSummaryName;
        private Label _confirmSummaryBody;
        private Label _confirmSummaryClass;
        private Label _confirmSummaryAlly;
        private VisualElement _treeScrim;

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

        public VisualElement RootElement => _root;
        public AvatarCustomizationData CurrentDraft => _draft;
        public AvatarPreviewAttireMode CurrentAttireMode => _attireMode;
        public bool IsConfirmPopupOpen => _isConfirmPopupOpen;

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
            _root.Add(stageBg);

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

            // 4. Placa de título superior + controles de topo (Slot 1..4 e botão [X])
            var plaque = new VisualElement { name = "cc_top_plaque", pickingMode = PickingMode.Ignore };
            plaque.AddToClassList("cc-top-plaque");
            var titleLbl = new Label(T("DESPERTAR DO ÉTER — CRIAÇÃO DE AVATAR")) { name = "cc_title_label", pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("cc-top-title");
            var subLbl = new Label(T("Lute ao lado do herdeiro real de ANU em Khar-Dûn")) { name = "cc_subtitle_label", pickingMode = PickingMode.Ignore };
            subLbl.AddToClassList("cc-top-subtitle");
            plaque.Add(titleLbl);
            plaque.Add(subLbl);
            _root.Add(plaque);

            var topBar = new VisualElement { name = "cc_top_controls", pickingMode = PickingMode.Ignore };
            topBar.AddToClassList("cc-top-bar-controls");
            _slotBadgeBtn = new Button(CycleSaveSlot) { name = "cc_save_slot_badge", text = "SLOT 1 / 4" };
            _slotBadgeBtn.AddToClassList("cc-slot-badge");
            topBar.Add(_slotBadgeBtn);

            var closeBtn = new Button(HandleBackOrClose) { name = "cc_close_btn", text = _texCloseX != null ? "" : "✕" };
            closeBtn.AddToClassList("cc-close-btn");
            if (_texCloseX != null)
            {
                closeBtn.style.backgroundImage = new StyleBackground(_texCloseX);
                closeBtn.style.backgroundColor = Color.clear;
                closeBtn.style.borderTopWidth = 0; closeBtn.style.borderBottomWidth = 0;
                closeBtn.style.borderLeftWidth = 0; closeBtn.style.borderRightWidth = 0;
            }
            topBar.Add(closeBtn);
            _root.Add(topBar);

            // Legenda de controles Desktop + Gamepad
            var hintLbl = new Label("[LB/RB] Painel · [D-Pad/LS] Selecionar · [RS / Arraste] Girar 360° · [Scroll / RS↕] Zoom · [Y] Traje · [X] Nome · [ESC/B] Voltar")
            {
                name = "cc_controls_hint",
                pickingMode = PickingMode.Ignore
            };
            hintLbl.AddToClassList("cc-controls-hint");
            _root.Add(hintLbl);

            // 5. Popups: Modal de Confirmação + Árvore das 22 Classes
            _confirmScrim = BuildConfirmationPopup();
            _confirmScrim.style.display = DisplayStyle.None;
            _root.Add(_confirmScrim);

            _treeScrim = BuildTwentyTwoClassTreeModal();
            _treeScrim.style.display = DisplayStyle.None;
            _root.Add(_treeScrim);

            RefreshAllVisuals(respawnStage: false);
            return _root;
        }

        public void SetStage(Hero3DInspectionStage stage)
        {
            _stage = stage;
            if (_stage != null && _root != null && _root.resolvedStyle.display != DisplayStyle.None)
            {
                _stage.SetStageVisible(true);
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
            _isTreeModalOpen = false;
            if (_confirmScrim != null) _confirmScrim.style.display = DisplayStyle.None;
            if (_treeScrim != null) _treeScrim.style.display = DisplayStyle.None;

            if (_stage != null)
            {
                _stage.SetStageVisible(true);
                RefreshAllVisuals(respawnStage: true);
            }
            else
            {
                RefreshAllVisuals(respawnStage: false);
            }
        }

        public void OnPanelClosed()
        {
            _isDraggingStage = false;
            _isDraggingSlider = false;
            _stage?.SetStageVisible(false);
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
            if (_zoomPillBtn != null)
                _zoomPillBtn.text = _zoomFace ? "🔍 " + T("CORPO INTEIRO") : "🔍 " + T("ZOOM ROSTO");
        }

        public void OpenConfirmationModal()
        {
            if (!AvatarCustomizationData.ValidateDisplayName(_draft.DisplayName, out string clean, out _))
                return;
            _draft.DisplayName = clean;
            _draft.Sanitize();

            var bodySpec = AvatarPresetCatalog.Get(_draft.BodyPresetId);
            var classSpec = AvatarPresetCatalog.GetStarterClass(_draft.ArcanaClassId);
            if (_confirmSummaryName != null) _confirmSummaryName.text = $"✦ Avatar (Slot PT 1): {_draft.DisplayName}";
            if (_confirmSummaryBody != null) _confirmSummaryBody.text = $"✦ Corpo: {(bodySpec != null ? bodySpec.DisplayLabelPt : _draft.BodyPresetId)} ({_draft.TargetHeightMeters:F2} m)";
            if (_confirmSummaryClass != null) _confirmSummaryClass.text = $"✦ Classe G1: {classSpec.TitlePt}  ·  Save Slot {_draft.PreferredSaveSlot}";
            if (_confirmSummaryAlly != null) _confirmSummaryAlly.text = $"✦ Aliado Canônico (Slot PT 2): {_draft.CanonicalAllyId} — {T("Portador da Espada do Destino (0/7)")}";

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
                _slotBadgeBtn.text = $"SLOT {_draft.PreferredSaveSlot} / 4";
        }

        private void HandleBackOrClose()
        {
            if (_isTreeModalOpen)
            {
                _isTreeModalOpen = false;
                if (_treeScrim != null) _treeScrim.style.display = DisplayStyle.None;
                return;
            }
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
            if (_stage != null && _stage.IsStageVisible && _stageImage != null)
            {
                if (_stageImage.image != _stage.StageTexture)
                    _stageImage.image = _stage.StageTexture;
                _stageImage.MarkDirtyRepaint();
                SyncOrbitThumbPosition();
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_gamepadNavCooldown > 0f)
                _gamepadNavCooldown = Mathf.Max(0f, _gamepadNavCooldown - dt);

            bool typingName = _nameField != null && _nameField.panel?.focusController?.focusedElement == _nameField;
            var kb = Keyboard.current;
            var gp = Gamepad.current;

            // Rotação 360° & Zoom pelo Analógico Direito (RS)
            Vector2 rs = DesktopInputRouter.GetRightStickVector();
            if (_stage != null && !_isConfirmPopupOpen && !_isTreeModalOpen)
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

            if (_isTreeModalOpen) return;

            // LB / RB ou TAB alterna foco entre Modal Esquerdo (14 Corpos) e Modal Direito (Classes)
            if ((gp != null && (gp.leftShoulder.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame))
                || (!typingName && kb != null && kb.tabKey.wasPressedThisFrame))
            {
                _focusedCol = _focusedCol == FocusedColumn.Bodies ? FocusedColumn.Classes : FocusedColumn.Bodies;
                RefreshFocusHighlight();
            }

            // Y (Triângulo): alterna simulador de traje (< Base | G1 | G5 >)
            if (gp != null && gp.buttonNorth.wasPressedThisFrame)
                CycleAttirePreview(+1);

            // X (Quadrado): gera nome cósmico sugerido
            if (gp != null && gp.buttonWest.wasPressedThisFrame)
                GenerateSuggestedCosmicName();

            // Start: abre modal de confirmação
            if (gp != null && gp.startButton.wasPressedThisFrame)
                OpenConfirmationModal();

            // D-Pad / Analógico Esquerdo navega pelos 14 corpos ou pelas 2 classes G1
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

            var hdr = new Label(T("IDENTIDADE FÍSICA (14 CORPOS)"));
            hdr.AddToClassList("cc-section-header");
            _leftModal.Add(hdr);

            // Toggle circular M / F
            var gRow = new VisualElement();
            gRow.AddToClassList("cc-gender-row");
            _maleToggleBtn = new Button(() => SelectGenderArchetype(AvatarGenderArchetype.Male)) { name = "cc_toggle_male", text = "♂" };
            _maleToggleBtn.AddToClassList("cc-gender-toggle");
            _femaleToggleBtn = new Button(() => SelectGenderArchetype(AvatarGenderArchetype.Female)) { name = "cc_toggle_female", text = "♀" };
            _femaleToggleBtn.AddToClassList("cc-gender-toggle");
            gRow.Add(_maleToggleBtn);
            gRow.Add(_femaleToggleBtn);
            _leftModal.Add(gRow);

            _genderCaptionLbl = new Label(T("MASCULINO (1,82 m)"));
            _genderCaptionLbl.AddToClassList("cc-gender-caption");
            _leftModal.Add(_genderCaptionLbl);

            // Grade 2x7: Coluna esquerda M01..M07 | Coluna direita F01..F07
            var grid = new VisualElement { name = "cc_body_grid_2x7" };
            grid.AddToClassList("cc-body-grid");
            _bodySlotButtons.Clear();

            for (int r = 0; r < 7; r++)
            {
                AddBodySlotButton(grid, AvatarPresetCatalog.AllPresets[r]);      // M01..M07
                AddBodySlotButton(grid, AvatarPresetCatalog.AllPresets[r + 7]);  // F01..F07
            }
            _leftModal.Add(grid);

            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("cc-divider");
            if (_texDivAstrolabe != null) div.style.backgroundImage = new StyleBackground(_texDivAstrolabe);
            _leftModal.Add(div);

            // Seletor do Aliado Canônico no Slot PT 2 (Kael ou Aelira)
            var allyHdr = new Label(T("ALIADO CANÔNICO · SLOT PT 2"));
            allyHdr.AddToClassList("cc-section-header");
            allyHdr.style.fontSize = 11.5f;
            allyHdr.style.marginBottom = 4;
            _leftModal.Add(allyHdr);

            var allyRow = new VisualElement();
            allyRow.AddToClassList("cc-ally-row");
            _allyKaelBtn = new Button(() => SelectCanonicalAlly(AvatarCustomizationData.CanonicalAllyKael)) { name = "cc_ally_kael_btn", text = "★ KAEL" };
            _allyKaelBtn.AddToClassList("cc-ally-btn");
            _allyAeliraBtn = new Button(() => SelectCanonicalAlly(AvatarCustomizationData.CanonicalAllyAelira)) { name = "cc_ally_aelira_btn", text = "★ AELIRA" };
            _allyAeliraBtn.AddToClassList("cc-ally-btn");
            allyRow.Add(_allyKaelBtn);
            allyRow.Add(_allyAeliraBtn);
            _leftModal.Add(allyRow);

            var allyNote = new Label(T("Portador da Espada do Destino (0/7)"));
            allyNote.AddToClassList("cc-ally-note");
            _leftModal.Add(allyNote);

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

            var portraitTex = Resources.Load<Texture2D>(spec.PortraitResourcePath)
                              ?? CharacterPortraitView.LoadPlayerTexture(spec.FallbackPortraitId, spec.Gender == AvatarGenderArchetype.Female);
            if (portraitTex != null)
            {
                var img = new Image { image = portraitTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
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

            // Palco 3D Interativo (arraste 360° + scroll/duplo-clique zoom)
            var viewport = new VisualElement { name = "cc_stage_3d_viewport", pickingMode = PickingMode.Position };
            viewport.AddToClassList("cc-stage-viewport");

            _stageImage = new Image { name = "cc_stage_3d_image", scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Position };
            _stageImage.AddToClassList("cc-stage-3d-img");
            viewport.Add(_stageImage);

            _zoomPillBtn = new Button(ToggleBodyFaceZoom) { name = "cc_zoom_toggle_btn", text = "🔍 " + T("ZOOM ROSTO") };
            _zoomPillBtn.AddToClassList("cc-zoom-pill");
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

            // Trilha curva de rotação 360°
            _orbitTrack = new VisualElement { name = "cc_orbit_360_slider", pickingMode = PickingMode.Position };
            _orbitTrack.AddToClassList("cc-orbit-track");
            if (_texOrbitSlider != null) _orbitTrack.style.backgroundImage = new StyleBackground(_texOrbitSlider);
            _orbitThumb = new VisualElement { name = "cc_orbit_thumb", pickingMode = PickingMode.Ignore };
            _orbitThumb.AddToClassList("cc-orbit-thumb");
            _orbitTrack.Add(_orbitThumb);

            _orbitTrack.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                _isDraggingSlider = true;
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
            nameRow.Add(rndBtn);
            footer.Add(nameRow);

            _nameStatusLbl = new Label(T("DIGITE O NOME DO AVATAR (3–16)")) { name = "cc_name_status_lbl" };
            _nameStatusLbl.AddToClassList("cc-name-status");
            footer.Add(_nameStatusLbl);

            _ctaBtn = new Button(OpenConfirmationModal) { name = "cc_start_journey_cta", text = T("INICIAR JORNADA") };
            _ctaBtn.AddToClassList("cc-cta-btn");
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
            if (_texSideModal != null)
            {
                _rightModal.style.backgroundImage = new StyleBackground(_texSideModal);
                _rightModal.style.backgroundColor = Color.clear;
                _rightModal.style.borderTopWidth = 0; _rightModal.style.borderBottomWidth = 0;
                _rightModal.style.borderLeftWidth = 0; _rightModal.style.borderRightWidth = 0;
            }

            var hdr = new Label(T("CLASSE ARCANA INICIAL (G1)"));
            hdr.AddToClassList("cc-section-header");
            _rightModal.Add(hdr);

            // Cards das 2 Classes Iniciais G1 (Sucateiro & Bio-Alquimista)
            var cardsRow = new VisualElement();
            cardsRow.AddToClassList("cc-class-cards-row");
            _classCardButtons.Clear();

            for (int i = 0; i < AvatarPresetCatalog.StarterClasses.Length; i++)
            {
                var spec = AvatarPresetCatalog.StarterClasses[i];
                string cid = spec.ClassId;
                var card = new Button(() => SelectStarterClass(cid)) { name = "cc_starter_class_" + cid };
                card.AddToClassList("cc-class-card");

                var iconTex = Resources.Load<Texture2D>("Textures/UI/Professions/Cards/card_" + cid);
                if (iconTex != null)
                {
                    var img = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.height = 76;
                    img.style.width = Length.Percent(100);
                    card.Add(img);
                }

                var tLbl = new Label(spec.TitlePt) { pickingMode = PickingMode.Ignore };
                tLbl.AddToClassList("cc-class-card-title");
                var rLbl = new Label(T(spec.RoleTagPt)) { pickingMode = PickingMode.Ignore };
                rLbl.AddToClassList("cc-class-card-role");
                card.Add(tLbl);
                card.Add(rLbl);

                _classCardButtons[cid] = card;
                cardsRow.Add(card);
            }
            _rightModal.Add(cardsRow);

            // Botão preview árvore das 22 Classes (G1→G5)
            var treeBtn = new Button(() =>
            {
                _isTreeModalOpen = true;
                if (_treeScrim != null) _treeScrim.style.display = DisplayStyle.Flex;
            })
            {
                name = "cc_open_22_classes_tree_btn",
                text = T("VER EVOLUÇÕES: 22 CLASSES G1→G5")
            };
            treeBtn.AddToClassList("cc-tree-btn");
            if (_texSecNormal != null)
            {
                treeBtn.style.backgroundImage = new StyleBackground(_texSecNormal);
                treeBtn.style.backgroundColor = Color.clear;
                treeBtn.style.borderTopWidth = 0; treeBtn.style.borderBottomWidth = 0;
                treeBtn.style.borderLeftWidth = 0; treeBtn.style.borderRightWidth = 0;
            }
            _rightModal.Add(treeBtn);

            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("cc-divider");
            if (_texDivDiamond != null) div.style.backgroundImage = new StyleBackground(_texDivDiamond);
            _rightModal.Add(div);

            // 4 Barras de Status Segmentadas + resumo tático de 2 linhas
            var statsBox = new VisualElement { name = "cc_class_stats_box" };
            statsBox.AddToClassList("cc-stats-box");
            _statBarSegments.Clear();
            string[] statTitles =
            {
                T("VIDA / RESISTÊNCIA"),
                T("PODER FÍSICO"),
                T("SINERGIA DE ÉTER"),
                T("MOBILIDADE")
            };
            for (int s = 0; s < statTitles.Length; s++)
            {
                var row = new VisualElement();
                row.AddToClassList("cc-stat-row");
                var lbl = new Label(statTitles[s]);
                lbl.AddToClassList("cc-stat-lbl");
                row.Add(lbl);

                var segRow = new VisualElement();
                segRow.AddToClassList("cc-stat-segments");
                var segs = new VisualElement[8];
                for (int k = 0; k < 8; k++)
                {
                    var seg = new VisualElement();
                    seg.AddToClassList("cc-stat-seg");
                    segs[k] = seg;
                    segRow.Add(seg);
                }
                _statBarSegments.Add(segs);
                row.Add(segRow);
                statsBox.Add(row);
            }

            _classSummaryLbl = new Label("") { name = "cc_class_summary_lbl" };
            _classSummaryLbl.AddToClassList("cc-class-summary");
            statsBox.Add(_classSummaryLbl);
            _rightModal.Add(statsBox);

            // Simulador ao vivo de Armadura 3D (< Base #1A1D24 | Armadura G1 | Preview G5 >)
            var attireBox = new VisualElement { name = "cc_attire_simulator_box" };
            attireBox.AddToClassList("cc-attire-box");
            var attireTitle = new Label(T("SIMULADOR DE ARMADURA 3D"));
            attireTitle.AddToClassList("cc-section-header");
            attireTitle.style.fontSize = 11.5f;
            attireTitle.style.marginBottom = 2;
            attireBox.Add(attireTitle);

            var attireRow = new VisualElement();
            attireRow.AddToClassList("cc-attire-row");
            var prevBtn = new Button(() => CycleAttirePreview(-1)) { name = "cc_attire_prev_btn", text = "◂" };
            prevBtn.AddToClassList("cc-attire-arrow");
            _attireModeLbl = new Label(T("TRAJE BASE (#1A1D24)")) { name = "cc_attire_mode_lbl" };
            _attireModeLbl.AddToClassList("cc-attire-label");
            var nextBtn = new Button(() => CycleAttirePreview(+1)) { name = "cc_attire_next_btn", text = "▸" };
            nextBtn.AddToClassList("cc-attire-arrow");
            attireRow.Add(prevBtn);
            attireRow.Add(_attireModeLbl);
            attireRow.Add(nextBtn);
            attireBox.Add(attireRow);
            _rightModal.Add(attireBox);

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

            var title = new Label(T("CONFIRMAR PACTO DO ÉTER"));
            title.AddToClassList("cc-confirm-title");
            popup.Add(title);

            var box = new VisualElement();
            box.AddToClassList("cc-confirm-summary");
            _confirmSummaryName = new Label(); _confirmSummaryName.AddToClassList("cc-confirm-line");
            _confirmSummaryBody = new Label(); _confirmSummaryBody.AddToClassList("cc-confirm-line");
            _confirmSummaryClass = new Label(); _confirmSummaryClass.AddToClassList("cc-confirm-line");
            _confirmSummaryAlly = new Label(); _confirmSummaryAlly.AddToClassList("cc-confirm-line");
            box.Add(_confirmSummaryName);
            box.Add(_confirmSummaryBody);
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
            revBtn.style.width = Length.Percent(44);
            revBtn.style.height = 46;

            var okBtn = new Button(ConfirmPactAndStart)
            {
                name = "cc_confirm_accept_btn",
                text = T("CONFIRMAR PACTO")
            };
            okBtn.AddToClassList("cc-cta-btn");
            okBtn.style.width = Length.Percent(52);
            okBtn.style.height = 46;

            row.Add(revBtn);
            row.Add(okBtn);
            popup.Add(row);
            scrim.Add(popup);
            return scrim;
        }

        private VisualElement BuildTwentyTwoClassTreeModal()
        {
            var scrim = new VisualElement { name = "cc_22_classes_tree_scrim" };
            scrim.AddToClassList("cc-modal-scrim");

            var win = new VisualElement { name = "cc_22_classes_tree_window" };
            win.AddToClassList("cc-confirm-popup");
            win.style.width = 920;
            win.style.maxHeight = 680;

            var title = new Label(T("ÁRVORE DAS 22 CLASSES ARCANAS (G1→G5)"));
            title.AddToClassList("cc-confirm-title");
            win.Add(title);

            var cols = new VisualElement();
            cols.style.flexDirection = FlexDirection.Row;
            cols.style.justifyContent = Justify.SpaceBetween;
            cols.style.marginBottom = 14;

            foreach (ArcanaProfessionGroup grp in new[] { ArcanaProfessionGroup.Ordem, ArcanaProfessionGroup.Equilibrio, ArcanaProfessionGroup.Caos })
            {
                var c = new VisualElement();
                c.style.width = Length.Percent(32);
                c.style.backgroundColor = new Color(0.03f, 0.06f, 0.11f, 0.90f);
                c.style.paddingLeft = 10; c.style.paddingRight = 10;
                c.style.paddingTop = 10; c.style.paddingBottom = 10;
                c.style.borderTopLeftRadius = 8; c.style.borderTopRightRadius = 8;
                c.style.borderBottomLeftRadius = 8; c.style.borderBottomRightRadius = 8;

                var gLbl = new Label(ArcanaProfessionCatalog.GroupTitlePt(grp));
                gLbl.style.fontSize = 13;
                gLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                gLbl.style.color = new Color(0.96f, 0.84f, 0.52f);
                gLbl.style.marginBottom = 6;
                c.Add(gLbl);

                var list = ArcanaProfessionCatalog.GetByGroup(grp);
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    var row = new Label($"G{p.UnlockTier} · {p.RoleTitlePt}");
                    row.style.fontSize = 11.5f;
                    row.style.color = p.UnlockTier == 1
                        ? new Color(0.36f, 0.96f, 1.00f)
                        : new Color(0.84f, 0.90f, 0.96f);
                    row.style.marginBottom = 4;
                    c.Add(row);
                }
                cols.Add(c);
            }
            win.Add(cols);

            var closeBtn = new Button(() =>
            {
                _isTreeModalOpen = false;
                scrim.style.display = DisplayStyle.None;
            })
            {
                text = T("REVISAR")
            };
            closeBtn.AddToClassList("cc-tree-btn");
            closeBtn.style.height = 40;
            win.Add(closeBtn);
            scrim.Add(win);
            return scrim;
        }

        // ------------------------------------------------------------------
        // REFRESH VISUAL & HELPERS
        // ------------------------------------------------------------------
        private void RefreshAllVisuals(bool respawnStage)
        {
            // Gênero toggles
            bool fem = _draft.IsFemale;
            _maleToggleBtn?.EnableInClassList("cc-gender-toggle--active", !fem);
            _femaleToggleBtn?.EnableInClassList("cc-gender-toggle--active", fem);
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

            // Classes G1 + 4 barras de status
            var classSpec = AvatarPresetCatalog.GetStarterClass(_draft.ArcanaClassId);
            foreach (var kv in _classCardButtons)
                kv.Value.EnableInClassList("cc-class-card--selected", string.Equals(kv.Key, classSpec.ClassId, StringComparison.OrdinalIgnoreCase));

            float[] barValues = { classSpec.BarVitality, classSpec.BarPhysicalPower, classSpec.BarAetherSynergy, classSpec.BarMobility };
            for (int b = 0; b < _statBarSegments.Count && b < barValues.Length; b++)
            {
                int lit = Mathf.RoundToInt(barValues[b] * _statBarSegments[b].Length);
                for (int k = 0; k < _statBarSegments[b].Length; k++)
                    _statBarSegments[b][k].EnableInClassList("cc-stat-seg--filled", k < lit);
            }
            if (_classSummaryLbl != null)
                _classSummaryLbl.text = $"{T(classSpec.WeaponSummaryPt)}\n{T(classSpec.StarterSkillSummaryPt)}";

            // Simulador de armadura 3D
            if (_attireModeLbl != null)
            {
                _attireModeLbl.text = _attireMode switch
                {
                    AvatarPreviewAttireMode.StarterG1Armor => T("ARMADURA INICIAL G1"),
                    AvatarPreviewAttireMode.MasterG5Preview => T("PREVIEW MESTRE G5"),
                    _ => T("TRAJE BASE (#1A1D24)")
                };
            }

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
        }

        private void ApplySliderPointerX(float localX)
        {
            if (_orbitTrack == null || _stage == null) return;
            float w = _orbitTrack.layout.width > 20f ? _orbitTrack.layout.width : 310f;
            float t = Mathf.Clamp01(localX / w);
            _stage.SetYawAbsolute((t - 0.5f) * 360f);
            SyncOrbitThumbPosition();
        }

        private void SyncOrbitThumbPosition()
        {
            if (_orbitTrack == null || _orbitThumb == null || _stage == null) return;
            float w = _orbitTrack.layout.width > 20f ? _orbitTrack.layout.width : 310f;
            float t = Mathf.Clamp01((_stage.CurrentYawDegrees + 180f) / 360f);
            float archY = Mathf.Sin(t * Mathf.PI) * -9f;
            _orbitThumb.style.left = t * (w - 18f);
            _orbitThumb.style.top = 14f + archY;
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
        }
    }
}
