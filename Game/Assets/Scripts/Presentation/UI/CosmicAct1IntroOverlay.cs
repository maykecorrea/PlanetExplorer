using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Overlay UI Toolkit cinematográfico do Ato 1 do Cosmos ("Chegar até a Nave-Mãe"):
    /// 1) Modal emoldurado da Missão 1 (arte de fundo da Ponte ANU, moldura 9-slice dedicada, tipografia limpa e botão Iniciar Missão);
    /// 2) Sequência de diálogo espacial formatado entre o Esquadrão Aliado e o Herói antes do combate começar.
    /// </summary>
    public sealed class CosmicAct1IntroOverlay : MonoBehaviour
    {
        private const string ModalOwnerKey = "CosmicAct1IntroOverlay";
        private const string InvulnerableOwnerId = "cosmic-act1-intro";
        private const string BgAct1BridgePath = "Textures/UI/SpaceCombat/bg_act1_bridge_mission";
        private const string FrameAct1ModalPath = "Textures/UI/SpaceCombat/frame_act1_mission_modal";
        private const string IconLaunchPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string IconFactionAnuPath = "Textures/UI/SpaceCombat/Icons/icon_faction_anu";

        private GameObject _docGo;
        private UIDocument _doc;
        private PanelSettings _panelSettings;
        private VisualElement _root;

        // Modal da Missão 1
        private VisualElement _missionModalBackdrop;
        private Label _badgeLabel;
        private Label _titleLabel;
        private Label _bodyLabel;
        private Button _startBtn;
        private Action _onMissionAccepted;

        // Diálogo formatado no espaço
        private VisualElement _dialogueBar;
        private Label _speakerBadge;
        private Label _dialogueText;
        private Label _continueHint;

        private (string Speaker, string Text, Color Accent)[] _dialogueLines;
        private int _dialogueIndex;
        private float _dialogueLineTimer;
        private float _dialogueMinAdvanceTimer;
        private Action _onDialogueFinished;
        private bool _dialogueActive;

        public bool IsMissionModalOpen => _missionModalBackdrop != null && _missionModalBackdrop.style.display == DisplayStyle.Flex;
        public bool IsDialogueActive => _dialogueActive;
        public bool IsAnyOverlayActive => IsMissionModalOpen || IsDialogueActive;

        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en, GameSettingsManager.CurrentLanguage);

        public static CosmicAct1IntroOverlay Ensure(Transform parent = null)
        {
            var existing = FindFirstObjectByType<CosmicAct1IntroOverlay>();
            if (existing != null) return existing;
            var go = new GameObject("CosmicAct1IntroOverlay");
            if (parent != null) go.transform.SetParent(parent, false);
            return go.AddComponent<CosmicAct1IntroOverlay>();
        }

        private void EnsureDocumentBuilt()
        {
            if (_root != null) return;

            _docGo = new GameObject("CosmicAct1IntroOverlay_UIDoc");
            _docGo.transform.SetParent(transform, false);
            _doc = _docGo.AddComponent<UIDocument>();
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = 260;
            _doc.panelSettings = _panelSettings;

            _root = _doc.rootVisualElement;
            _root.style.position = Position.Absolute;
            _root.style.left = 0; _root.style.top = 0; _root.style.right = 0; _root.style.bottom = 0;
            _root.pickingMode = PickingMode.Ignore;

            BuildMission1Modal();
            BuildDialogueBar();
        }

        private void BuildMission1Modal()
        {
            _missionModalBackdrop = new VisualElement { name = "CosmicAct1MissionModalBackdrop" };
            _missionModalBackdrop.style.position = Position.Absolute;
            _missionModalBackdrop.style.left = 0; _missionModalBackdrop.style.top = 0;
            _missionModalBackdrop.style.right = 0; _missionModalBackdrop.style.bottom = 0;
            _missionModalBackdrop.style.backgroundColor = new Color(0.01f, 0.03f, 0.08f, 0.56f);
            _missionModalBackdrop.style.alignItems = Align.Center;
            _missionModalBackdrop.style.justifyContent = Justify.Center;
            _missionModalBackdrop.style.display = DisplayStyle.None;

            var outerFrame = new VisualElement { name = "Mission1OuterFrame" };
            outerFrame.style.width = Length.Percent(92);
            outerFrame.style.maxWidth = 960;
            outerFrame.style.maxHeight = Length.Percent(90);
            outerFrame.style.flexDirection = FlexDirection.Column;
            outerFrame.style.paddingLeft = 0; outerFrame.style.paddingRight = 0;
            outerFrame.style.paddingTop = 0; outerFrame.style.paddingBottom = 0;
            outerFrame.style.backgroundColor = Color.clear;
            SetBorder(outerFrame, 0f, Color.clear);
            SetRadius(outerFrame, 0f);
            outerFrame.style.overflow = Overflow.Hidden;

            // Inset interior backing + art by 10px so nothing leaks outside the PNG's 2.3px transparent margin / chamfered corners.
            var interiorFill = new VisualElement { name = "Mission1InteriorBacking", pickingMode = PickingMode.Ignore };
            interiorFill.style.position = Position.Absolute;
            interiorFill.style.left = 10; interiorFill.style.right = 10;
            interiorFill.style.top = 10; interiorFill.style.bottom = 10;
            interiorFill.style.backgroundColor = new Color(0.03f, 0.07f, 0.14f, 0.96f);
            interiorFill.style.overflow = Overflow.Hidden;

            var bgTex = Resources.Load<Texture2D>(BgAct1BridgePath);
            if (bgTex != null)
            {
                var bgArt = new VisualElement { pickingMode = PickingMode.Ignore };
                bgArt.style.position = Position.Absolute;
                bgArt.style.left = 0; bgArt.style.right = 0; bgArt.style.top = 0; bgArt.style.bottom = 0;
                bgArt.style.backgroundImage = new StyleBackground(bgTex);
                bgArt.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                bgArt.style.opacity = 0.42f;
                interiorFill.Add(bgArt);
            }
            outerFrame.Add(interiorFill);

            var innerFrame = new VisualElement { name = "Mission1InnerFrame" };
            innerFrame.style.marginLeft = 10; innerFrame.style.marginRight = 10;
            innerFrame.style.marginTop = 10; innerFrame.style.marginBottom = 10;
            innerFrame.style.paddingLeft = 46; innerFrame.style.paddingRight = 46;
            innerFrame.style.paddingTop = 36; innerFrame.style.paddingBottom = 36;
            innerFrame.style.backgroundColor = new Color(0.03f, 0.07f, 0.15f, 0.80f);
            innerFrame.style.flexDirection = FlexDirection.Column;
            innerFrame.style.alignItems = Align.Center;
            innerFrame.style.flexShrink = 1;
            innerFrame.style.minHeight = 0;
            innerFrame.style.overflow = Overflow.Hidden;
            SetBorder(innerFrame, 0f, Color.clear);
            SetRadius(innerFrame, 0f);

            var badgeRow = new VisualElement();
            badgeRow.style.flexDirection = FlexDirection.Row;
            badgeRow.style.alignItems = Align.Center;
            badgeRow.style.flexShrink = 0;
            badgeRow.style.maxWidth = Length.Percent(100);
            badgeRow.style.backgroundColor = new Color(0.22f, 0.16f, 0.04f, 0.90f);
            badgeRow.style.paddingLeft = 14; badgeRow.style.paddingRight = 14;
            badgeRow.style.paddingTop = 5; badgeRow.style.paddingBottom = 5;
            badgeRow.style.marginBottom = 14;
            SetBorder(badgeRow, 1f, new Color(0.95f, 0.78f, 0.34f, 0.82f));
            SetRadius(badgeRow, 12f);

            var anuIcon = CosmicUi.CreateInlineImageIcon(IconFactionAnuPath, 16f, "act1_anu_badge_icon");
            if (anuIcon != null) { anuIcon.style.marginRight = 6; badgeRow.Add(anuIcon); }

            _badgeLabel = new Label();
            _badgeLabel.style.fontSize = 14;
            _badgeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _badgeLabel.style.color = new Color(1.00f, 0.86f, 0.42f, 1f);
            badgeRow.Add(_badgeLabel);
            innerFrame.Add(badgeRow);

            _titleLabel = new Label();
            _titleLabel.style.fontSize = 32;
            _titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLabel.style.whiteSpace = WhiteSpace.Normal;
            _titleLabel.style.flexShrink = 0;
            _titleLabel.style.color = new Color(0.88f, 0.98f, 1.00f, 1f);
            _titleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _titleLabel.style.marginBottom = 8;
            innerFrame.Add(_titleLabel);

            var divider = new VisualElement();
            divider.style.width = Length.Percent(58);
            divider.style.maxWidth = 460;
            divider.style.height = 2;
            divider.style.flexShrink = 0;
            divider.style.backgroundColor = new Color(0.24f, 0.88f, 1.00f, 0.65f);
            divider.style.marginBottom = 18;
            innerFrame.Add(divider);

            var bodyScroll = new ScrollView(ScrollViewMode.Vertical) { name = "Mission1BodyScroll" };
            bodyScroll.style.width = Length.Percent(100);
            bodyScroll.style.flexGrow = 0;
            bodyScroll.style.flexShrink = 1;
            bodyScroll.style.minHeight = 0;
            bodyScroll.style.marginBottom = 22;
            bodyScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            bodyScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;

            var objBox = new VisualElement();
            objBox.style.width = Length.Percent(100);
            objBox.style.paddingLeft = 20; objBox.style.paddingRight = 20;
            objBox.style.paddingTop = 16; objBox.style.paddingBottom = 16;
            objBox.style.backgroundColor = new Color(0.02f, 0.05f, 0.11f, 0.90f);
            objBox.style.marginBottom = 0;
            SetBorder(objBox, 1f, new Color(0.24f, 0.88f, 1.00f, 0.42f));
            SetRadius(objBox, 8f);

            _bodyLabel = new Label();
            _bodyLabel.style.fontSize = 16;
            _bodyLabel.style.whiteSpace = WhiteSpace.Normal;
            _bodyLabel.style.color = new Color(0.84f, 0.92f, 0.98f, 1f);
            _bodyLabel.style.unityTextAlign = TextAnchor.UpperLeft;
            objBox.Add(_bodyLabel);
            bodyScroll.Add(objBox);
            innerFrame.Add(bodyScroll);

            _startBtn = new Button(AcceptMission1) { name = "Mission1ConfirmButton" };
            _startBtn.style.minWidth = 260;
            _startBtn.style.maxWidth = Length.Percent(88);
            _startBtn.style.height = 52;
            _startBtn.style.paddingLeft = 24;
            _startBtn.style.paddingRight = 24;
            _startBtn.style.flexShrink = 0;
            _startBtn.style.fontSize = 18;
            _startBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _startBtn.style.color = new Color(0.03f, 0.07f, 0.12f, 1f);
            _startBtn.style.backgroundColor = new Color(0.96f, 0.80f, 0.32f, 1f);
            SetBorder(_startBtn, 2f, new Color(1.00f, 0.95f, 0.72f, 1f));
            SetRadius(_startBtn, 10f);
            innerFrame.Add(_startBtn);

            outerFrame.Add(innerFrame);

            var frameTex = Resources.Load<Texture2D>(FrameAct1ModalPath);
            if (frameTex != null)
            {
                var frameEl = new VisualElement { name = "Mission1Frame9Slice", pickingMode = PickingMode.Ignore };
                frameEl.style.position = Position.Absolute;
                frameEl.style.left = 0; frameEl.style.right = 0; frameEl.style.top = 0; frameEl.style.bottom = 0;
                frameEl.style.backgroundImage = new StyleBackground(frameTex);
                frameEl.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                frameEl.style.unitySliceLeft = 206;
                frameEl.style.unitySliceRight = 206;
                frameEl.style.unitySliceTop = 178;
                frameEl.style.unitySliceBottom = 178;
                frameEl.style.unitySliceScale = 0.26f;
                outerFrame.Add(frameEl);
            }

            _missionModalBackdrop.Add(outerFrame);
            _root.Add(_missionModalBackdrop);
            RefreshLocalizedTexts();
        }

        private void RefreshLocalizedTexts()
        {
            if (_badgeLabel != null)
                _badgeLabel.text = T("MISSÃO 1  ·  ATO I DO COSMOS", "MISSION 1  ·  COSMIC ACT I");
            if (_titleLabel != null)
                _titleLabel.text = T("PROTEGER A NAVE-MÃE", "PROTECT THE MOTHERSHIP");
            if (_bodyLabel != null)
                _bodyLabel.text = T(
                    "A Nave-Mãe Planetária já está sob ataque de uma frota mista Arconte (Caças Foice do Vazio, Lanças-Relâmpago, Dreadnoughts de Cerco e um Leviatã Batedor)!\n\n" +
                    "OBJETIVO PRINCIPAL:\n" +
                    "• Proteja os escudos e o casco da Nave-Mãe (ela já está contra-atacando);\n" +
                    "• Abata pessoalmente 10 naves inimigas para cumprir a missão;\n" +
                    "• Após a vitória, atraque na Nave-Mãe Planetária.",
                    "The Planetary MotherShip is already under assault by a mixed Archon fleet (Void Scythes, Lightning Lances, Siege Dreadnoughts and a Scout Leviathan)!\n\n" +
                    "MAIN OBJECTIVE:\n" +
                    "• Protect the MotherShip's shields and hull (she is already returning fire);\n" +
                    "• Personally destroy 10 hostile ships to win the mission;\n" +
                    "• After victory, dock at the Planetary MotherShip.");
            if (_startBtn != null)
                CosmicUi.SetButtonIconAndText(_startBtn, IconLaunchPath, T("INICIAR DEFESA", "START DEFENSE"), 20f, 8f);
            if (_speakerBadge != null && !_dialogueActive)
                _speakerBadge.text = T("ESQUADRÃO ALIADO ANU", "ANU ALLIED SQUADRON");
            if (_continueHint != null)
                _continueHint.text = T("[ESPAÇO / CLIQUE] CONTINUAR ▸", "[SPACE / CLICK] CONTINUE ▸");
        }

        private void BuildDialogueBar()
        {
            var dialogueHost = new VisualElement { name = "CosmicAct1DialogueHost", pickingMode = PickingMode.Ignore };
            dialogueHost.style.position = Position.Absolute;
            dialogueHost.style.left = 0;
            dialogueHost.style.right = 0;
            dialogueHost.style.top = 0;
            dialogueHost.style.bottom = 54;
            dialogueHost.style.paddingLeft = Length.Percent(10);
            dialogueHost.style.paddingRight = Length.Percent(10);
            dialogueHost.style.flexDirection = FlexDirection.Column;
            dialogueHost.style.justifyContent = Justify.FlexEnd;
            dialogueHost.style.alignItems = Align.Center;

            _dialogueBar = new VisualElement { name = "CosmicAct1DialogueBar" };
            _dialogueBar.style.position = Position.Relative;
            _dialogueBar.style.width = Length.Percent(100);
            _dialogueBar.style.maxWidth = 1280;
            _dialogueBar.style.maxHeight = Length.Percent(34);
            _dialogueBar.style.alignSelf = Align.Center;
            _dialogueBar.style.overflow = Overflow.Hidden;
            _dialogueBar.style.paddingLeft = 26; _dialogueBar.style.paddingRight = 26;
            _dialogueBar.style.paddingTop = 18; _dialogueBar.style.paddingBottom = 18;
            _dialogueBar.style.backgroundColor = new Color(0.03f, 0.07f, 0.15f, 0.92f);
            _dialogueBar.style.flexDirection = FlexDirection.Column;
            _dialogueBar.style.display = DisplayStyle.None;
            SetBorder(_dialogueBar, 2f, new Color(0.28f, 0.90f, 1.00f, 0.90f));
            SetRadius(_dialogueBar, 12f);

            var bgTex = Resources.Load<Texture2D>(BgAct1BridgePath);
            if (bgTex != null)
            {
                var bg = new VisualElement { pickingMode = PickingMode.Ignore };
                bg.style.position = Position.Absolute;
                bg.style.left = 0; bg.style.right = 0; bg.style.top = 0; bg.style.bottom = 0;
                bg.style.backgroundImage = new StyleBackground(bgTex);
                bg.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                bg.style.opacity = 0.24f;
                SetRadius(bg, 10f);
                _dialogueBar.Add(bg);
            }

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.flexWrap = Wrap.Wrap;
            topRow.style.flexShrink = 0;
            topRow.style.marginBottom = 8;

            var speakerRow = new VisualElement();
            speakerRow.style.flexDirection = FlexDirection.Row;
            speakerRow.style.alignItems = Align.Center;
            var spIcon = CosmicUi.CreateInlineImageIcon(IconFactionAnuPath, 16f, "act1_dlg_anu_icon");
            if (spIcon != null) { spIcon.style.marginRight = 6; speakerRow.Add(spIcon); }
            _speakerBadge = new Label(T("ESQUADRÃO ALIADO ANU", "ANU ALLIED SQUADRON"));
            _speakerBadge.style.fontSize = 14;
            _speakerBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _speakerBadge.style.color = new Color(0.32f, 0.94f, 1.00f, 1f);
            speakerRow.Add(_speakerBadge);
            topRow.Add(speakerRow);

            _continueHint = new Label(T("[ESPAÇO / CLIQUE] CONTINUAR ▸", "[SPACE / CLICK] CONTINUE ▸"));
            _continueHint.style.fontSize = 12;
            _continueHint.style.flexShrink = 0;
            _continueHint.style.color = new Color(0.75f, 0.85f, 0.95f, 0.82f);
            topRow.Add(_continueHint);
            _dialogueBar.Add(topRow);

            _dialogueText = new Label("");
            _dialogueText.style.fontSize = 21;
            _dialogueText.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dialogueText.style.whiteSpace = WhiteSpace.Normal;
            _dialogueText.style.flexShrink = 1;
            _dialogueText.style.color = new Color(0.95f, 0.98f, 1.00f, 1f);
            _dialogueBar.Add(_dialogueText);

            _dialogueBar.RegisterCallback<ClickEvent>(_ =>
            {
                if (_dialogueActive && _dialogueMinAdvanceTimer <= 0f)
                    AdvanceDialogue();
            });

            dialogueHost.Add(_dialogueBar);
            _root.Add(dialogueHost);
        }

        public void ShowMission1Modal(Action onAccepted)
        {
            EnsureDocumentBuilt();
            RefreshLocalizedTexts();
            _onMissionAccepted = onAccepted;
            _dialogueActive = false;
            if (_dialogueBar != null) _dialogueBar.style.display = DisplayStyle.None;
            if (_missionModalBackdrop != null) _missionModalBackdrop.style.display = DisplayStyle.Flex;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.IntroDialogue);
        }

        private void AcceptMission1()
        {
            if (_missionModalBackdrop != null) _missionModalBackdrop.style.display = DisplayStyle.None;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            var cb = _onMissionAccepted;
            _onMissionAccepted = null;
            try
            {
                cb?.Invoke();
            }
            finally
            {
                if (!_dialogueActive)
                    InvulnerabilityGuard.Release(InvulnerableOwnerId);
            }
        }

        public void StartInSpaceDialogue(string heroDisplayName, Action onFinished)
        {
            EnsureDocumentBuilt();
            RefreshLocalizedTexts();
            string hero = string.IsNullOrWhiteSpace(heroDisplayName) ? "KAEL" : heroDisplayName.Trim().ToUpperInvariant();
            _dialogueLines = new[]
            {
                (T("PONTE DA NAVE-MÃE ANU", "ANU MOTHERSHIP BRIDGE"),
                 T("\"Escudos sob fogo pesado de várias classes Arconte! Nossas torres estão revidando!\"",
                   "\"Shields under heavy fire from multiple Archon classes! Our turrets are returning fire!\""),
                 new Color(0.28f, 0.92f, 1.00f, 1f)),
                (hero + " · ANU-00",
                 T("\"Deixem comigo! Vou abater dez naves inimigas e proteger a Nave-Mãe!\"",
                   "\"Leave it to me! I'll take down ten hostile ships and protect the MotherShip!\""),
                 new Color(1.00f, 0.84f, 0.34f, 1f))
            };
            _dialogueIndex = 0;
            _dialogueActive = true;
            _onDialogueFinished = onFinished;
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.IntroDialogue);
            ShowCurrentDialogueLine();
        }

        private void ShowCurrentDialogueLine()
        {
            if (_dialogueLines == null || _dialogueIndex < 0 || _dialogueIndex >= _dialogueLines.Length)
            {
                FinishDialogue();
                return;
            }
            var line = _dialogueLines[_dialogueIndex];
            _speakerBadge.text = line.Speaker;
            _speakerBadge.style.color = line.Accent;
            SetBorder(_dialogueBar, 2f, line.Accent);
            _dialogueText.text = line.Text;
            _dialogueBar.style.display = DisplayStyle.Flex;
            _dialogueMinAdvanceTimer = 0.55f;
            _dialogueLineTimer = _dialogueIndex == 0 ? 3.2f : 2.4f;
        }

        private void AdvanceDialogue()
        {
            _dialogueIndex++;
            if (_dialogueLines == null || _dialogueIndex >= _dialogueLines.Length)
                FinishDialogue();
            else
                ShowCurrentDialogueLine();
        }

        private void FinishDialogue()
        {
            _dialogueActive = false;
            if (_dialogueBar != null) _dialogueBar.style.display = DisplayStyle.None;
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            var cb = _onDialogueFinished;
            _onDialogueFinished = null;
            cb?.Invoke();
        }

        public void HideAll()
        {
            _dialogueActive = false;
            _onMissionAccepted = null;
            _onDialogueFinished = null;
            if (_missionModalBackdrop != null) _missionModalBackdrop.style.display = DisplayStyle.None;
            if (_dialogueBar != null) _dialogueBar.style.display = DisplayStyle.None;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
        }

        private void Update()
        {
            if (!_dialogueActive) return;
            float dt = Time.unscaledDeltaTime;
            if (_dialogueMinAdvanceTimer > 0f) _dialogueMinAdvanceTimer -= dt;
            _dialogueLineTimer -= dt;

            var kb = Keyboard.current;
            bool keyAdvance = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame);
            if ((_dialogueMinAdvanceTimer <= 0f && keyAdvance) || _dialogueLineTimer <= 0f)
                AdvanceDialogue();
        }

        private void OnDisable()
        {
            HideAll();
        }

        private void OnDestroy()
        {
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }
        }

        private static void SetBorder(VisualElement el, float width, Color col)
        {
            el.style.borderLeftWidth = width; el.style.borderRightWidth = width;
            el.style.borderTopWidth = width; el.style.borderBottomWidth = width;
            el.style.borderLeftColor = col; el.style.borderRightColor = col;
            el.style.borderTopColor = col; el.style.borderBottomColor = col;
        }

        private static void SetRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r; el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r; el.style.borderBottomRightRadius = r;
        }
    }
}
