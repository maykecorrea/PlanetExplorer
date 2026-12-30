using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Overlay UI Toolkit cinematográfico do Ato 1 do Cosmos ("Chegar até a Nave-Mãe"):
    /// 1) Modal emoldurado da Missão 1 (arte de fundo da Ponte ANU, moldura 9-slice dedicada, retrato do Capitão Alden Vance, tipografia limpa e botão Iniciar Missão);
    /// 2) Sequência de diálogo espacial formatado entre a Ponte da Nave-Mãe (Capitão Alden Vance) e o Herói antes do combate começar.
    /// </summary>
    public sealed class CosmicAct1IntroOverlay : MonoBehaviour
    {
        private const string ModalOwnerKey = "CosmicAct1IntroOverlay";
        private const string InvulnerableOwnerId = "cosmic-act1-intro";
        private const string BgAct1BridgePath = "Textures/UI/SpaceCombat/bg_act1_bridge_mission";
        private const string FrameAct1ModalPath = "Textures/UI/SpaceCombat/frame_act1_mission_modal";
        private const string IconLaunchPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string IconFactionAnuPath = "Textures/UI/SpaceCombat/Icons/icon_faction_anu";
        private const float CaptainPortraitFallbackAspect = 640f / 853f;

        private GameObject _docGo;
        private UIDocument _doc;
        private PanelSettings _panelSettings;
        private VisualElement _root;

        // Modal da Missão 1
        private VisualElement _missionModalBackdrop;
        private VisualElement _modalPortraitCol;
        private VisualElement _modalPortraitDivider;
        private VisualElement _modalPortraitStage;
        private Image _modalCaptainPortrait;
        private Label _modalCaptainNameLabel;
        private Label _modalCaptainRoleLabel;
        private Texture2D _modalPortraitTex;
        private Label _badgeLabel;
        private Label _titleLabel;
        private Label _bodyLabel;
        private Button _startBtn;
        private Action _onMissionAccepted;

        // Diálogo formatado no espaço
        private VisualElement _dialogueBar;
        private VisualElement _dialoguePortraitSlot;
        private Image _dialoguePortraitImg;
        private VisualElement _dialogueContentCol;
        private Texture2D _dialoguePortraitTex;
        private Label _speakerBadge;
        private Label _speakerSubtitle;
        private Label _dialogueText;
        private Label _continueHint;

        private (string Speaker, string Text, Color Accent, CaptainExpressionKind Expression)[] _dialogueLines;
        private int _dialogueIndex;
        private float _dialogueLineTimer;
        private float _dialogueMinAdvanceTimer;
        private Action _onDialogueFinished;
        private bool _dialogueActive;
        private string _heroDisplayName;
        private bool _settingsSubscribed;

        public bool IsMissionModalOpen => _missionModalBackdrop != null && _missionModalBackdrop.style.display == DisplayStyle.Flex;
        public bool IsDialogueActive => _dialogueActive;
        public bool IsAnyOverlayActive => IsMissionModalOpen || IsDialogueActive;

        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en, GameSettingsManager.CurrentLanguage);
        private static string CurrentLangCode => GameSettingsManager.CurrentLanguage.ToString();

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
            _missionModalBackdrop.style.backgroundColor = new Color(0.029f, 0.029f, 0.029f, 0.56f);
            _missionModalBackdrop.style.alignItems = Align.Center;
            _missionModalBackdrop.style.justifyContent = Justify.Center;
            _missionModalBackdrop.style.display = DisplayStyle.None;

            var outerFrame = new VisualElement { name = "Mission1OuterFrame" };
            outerFrame.style.width = Length.Percent(92);
            outerFrame.style.maxWidth = 1120;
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
            interiorFill.style.backgroundColor = new Color(0.067f, 0.067f, 0.067f, 0.96f);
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
            innerFrame.style.paddingTop = 34; innerFrame.style.paddingBottom = 34;
            innerFrame.style.backgroundColor = new Color(0.067f, 0.067f, 0.067f, 0.80f);
            innerFrame.style.flexDirection = FlexDirection.Row;
            innerFrame.style.alignItems = Align.Stretch;
            innerFrame.style.flexShrink = 1;
            innerFrame.style.minHeight = 0;
            innerFrame.style.overflow = Overflow.Hidden;
            SetBorder(innerFrame, 0f, Color.clear);
            SetRadius(innerFrame, 0f);

            // Coluna esquerda: retrato 2D AAA do Capitão Alden Vance (zero borda externa -> zero borda dupla)
            _modalPortraitCol = new VisualElement { name = "Mission1CaptainColumn", pickingMode = PickingMode.Ignore };
            _modalPortraitCol.style.width = 276;
            _modalPortraitCol.style.flexShrink = 0;
            _modalPortraitCol.style.marginRight = 24;
            _modalPortraitCol.style.flexDirection = FlexDirection.Column;
            _modalPortraitCol.style.justifyContent = Justify.FlexEnd;
            _modalPortraitCol.style.alignItems = Align.Stretch;
            _modalPortraitCol.style.overflow = Overflow.Hidden;
            SetBorder(_modalPortraitCol, 0f, Color.clear);

            _modalPortraitStage = new VisualElement { name = "Mission1CaptainPortraitStage", pickingMode = PickingMode.Ignore };
            _modalPortraitStage.style.flexGrow = 1;
            _modalPortraitStage.style.flexShrink = 1;
            _modalPortraitStage.style.minHeight = 290;
            _modalPortraitStage.style.position = Position.Relative;
            _modalPortraitStage.style.overflow = Overflow.Hidden;
            SetBorder(_modalPortraitStage, 0f, Color.clear);

            _modalCaptainPortrait = new Image
            {
                name = "Mission1CaptainPortrait",
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _modalCaptainPortrait.style.position = Position.Absolute;
            _modalCaptainPortrait.style.left = 0;
            _modalCaptainPortrait.style.bottom = 0;
            _modalCaptainPortrait.style.width = Length.Percent(100);
            _modalCaptainPortrait.style.height = Length.Percent(100);
            _modalPortraitStage.Add(_modalCaptainPortrait);
            _modalPortraitStage.RegisterCallback<GeometryChangedEvent>(_ =>
                FitPortraitFlushBottom(_modalPortraitStage, _modalCaptainPortrait, _modalPortraitTex, padTop: 6f, padSide: 4f));
            _modalPortraitCol.Add(_modalPortraitStage);

            var nameplate = new VisualElement { name = "Mission1CaptainNameplate", pickingMode = PickingMode.Ignore };
            nameplate.style.flexShrink = 0;
            nameplate.style.paddingLeft = 12; nameplate.style.paddingRight = 12;
            nameplate.style.paddingTop = 8; nameplate.style.paddingBottom = 8;
            nameplate.style.backgroundColor = new Color(0.048f, 0.048f, 0.048f, 0.90f);
            nameplate.style.borderTopWidth = 2f;
            nameplate.style.borderTopColor = new Color(0.28f, 0.92f, 1.00f, 0.85f);
            nameplate.style.borderLeftWidth = 0f;
            nameplate.style.borderRightWidth = 0f;
            nameplate.style.borderBottomWidth = 0f;

            _modalCaptainNameLabel = new Label { name = "Mission1CaptainName", pickingMode = PickingMode.Ignore };
            _modalCaptainNameLabel.style.fontSize = 13;
            _modalCaptainNameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _modalCaptainNameLabel.style.color = new Color(0.98f, 0.86f, 0.44f, 1f);
            _modalCaptainNameLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _modalCaptainNameLabel.style.whiteSpace = WhiteSpace.Normal;
            nameplate.Add(_modalCaptainNameLabel);

            _modalCaptainRoleLabel = new Label { name = "Mission1CaptainRole", pickingMode = PickingMode.Ignore };
            _modalCaptainRoleLabel.style.fontSize = 11;
            _modalCaptainRoleLabel.style.color = new Color(0.76f, 0.90f, 0.98f, 0.88f);
            _modalCaptainRoleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _modalCaptainRoleLabel.style.whiteSpace = WhiteSpace.Normal;
            _modalCaptainRoleLabel.style.marginTop = 2;
            nameplate.Add(_modalCaptainRoleLabel);
            _modalPortraitCol.Add(nameplate);
            innerFrame.Add(_modalPortraitCol);

            _modalPortraitDivider = new VisualElement { name = "Mission1CaptainDivider", pickingMode = PickingMode.Ignore };
            _modalPortraitDivider.style.width = 1;
            _modalPortraitDivider.style.flexShrink = 0;
            _modalPortraitDivider.style.marginRight = 24;
            _modalPortraitDivider.style.marginTop = 8;
            _modalPortraitDivider.style.marginBottom = 8;
            _modalPortraitDivider.style.backgroundColor = new Color(0.24f, 0.88f, 1.00f, 0.28f);
            innerFrame.Add(_modalPortraitDivider);

            // Coluna direita: briefing tático da Missão 1
            var briefingCol = new VisualElement { name = "Mission1BriefingColumn" };
            briefingCol.style.flexGrow = 1;
            briefingCol.style.flexShrink = 1;
            briefingCol.style.minWidth = 0;
            briefingCol.style.minHeight = 0;
            briefingCol.style.flexDirection = FlexDirection.Column;
            briefingCol.style.alignItems = Align.Center;
            briefingCol.style.justifyContent = Justify.Center;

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
            briefingCol.Add(badgeRow);

            _titleLabel = new Label();
            _titleLabel.style.fontSize = 30;
            _titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLabel.style.whiteSpace = WhiteSpace.Normal;
            _titleLabel.style.flexShrink = 0;
            _titleLabel.style.color = new Color(0.88f, 0.98f, 1.00f, 1f);
            _titleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _titleLabel.style.marginBottom = 8;
            briefingCol.Add(_titleLabel);

            var divider = new VisualElement();
            divider.style.width = Length.Percent(58);
            divider.style.maxWidth = 460;
            divider.style.height = 2;
            divider.style.flexShrink = 0;
            divider.style.backgroundColor = new Color(0.24f, 0.88f, 1.00f, 0.65f);
            divider.style.marginBottom = 18;
            briefingCol.Add(divider);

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
            objBox.style.backgroundColor = new Color(0.048f, 0.048f, 0.048f, 0.90f);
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
            briefingCol.Add(bodyScroll);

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
            briefingCol.Add(_startBtn);

            innerFrame.Add(briefingCol);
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
            string langCode = CurrentLangCode;
            ApplyModalCaptainPortrait(langCode);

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
                _speakerBadge.text = CaptainAldenVanceCatalog.ResolveDisplayName(langCode);
            if (_speakerSubtitle != null && !_dialogueActive)
            {
                _speakerSubtitle.text = CaptainAldenVanceCatalog.ResolveRoleSubtitle(langCode);
                _speakerSubtitle.style.display = DisplayStyle.Flex;
            }
            if (_continueHint != null)
                _continueHint.text = T("[ESPAÇO / CLIQUE] CONTINUAR ▸", "[SPACE / CLICK] CONTINUE ▸");
        }

        private void ApplyModalCaptainPortrait(string langCode)
        {
            _modalPortraitTex = LoadTexture(CaptainAldenVanceCatalog.ResolvePortraitResource(CaptainExpressionKind.Alert));
            bool hasPortrait = _modalPortraitTex != null;
            if (_modalPortraitCol != null)
                _modalPortraitCol.style.display = hasPortrait ? DisplayStyle.Flex : DisplayStyle.None;
            if (_modalPortraitDivider != null)
                _modalPortraitDivider.style.display = hasPortrait ? DisplayStyle.Flex : DisplayStyle.None;
            if (_modalCaptainPortrait != null)
            {
                _modalCaptainPortrait.image = _modalPortraitTex;
                if (hasPortrait && _modalPortraitStage != null)
                    FitPortraitFlushBottom(_modalPortraitStage, _modalCaptainPortrait, _modalPortraitTex, padTop: 6f, padSide: 4f);
            }
            if (_modalCaptainNameLabel != null)
                _modalCaptainNameLabel.text = CaptainAldenVanceCatalog.ResolveDisplayName(langCode);
            if (_modalCaptainRoleLabel != null)
                _modalCaptainRoleLabel.text = CaptainAldenVanceCatalog.ResolveRoleSubtitle(langCode);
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
            _dialogueBar.style.paddingLeft = 0; _dialogueBar.style.paddingRight = 0;
            _dialogueBar.style.paddingTop = 0; _dialogueBar.style.paddingBottom = 0;
            _dialogueBar.style.backgroundColor = new Color(0.067f, 0.067f, 0.067f, 0.92f);
            _dialogueBar.style.flexDirection = FlexDirection.Row;
            _dialogueBar.style.alignItems = Align.Stretch;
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

            // Slot sem borda do retrato do Capitão Alden Vance (colado à base da barra -> zero borda dupla)
            _dialoguePortraitSlot = new VisualElement { name = "CosmicAct1DialoguePortraitSlot", pickingMode = PickingMode.Ignore };
            _dialoguePortraitSlot.style.width = 132;
            _dialoguePortraitSlot.style.minHeight = 148;
            _dialoguePortraitSlot.style.flexShrink = 0;
            _dialoguePortraitSlot.style.marginLeft = 14;
            _dialoguePortraitSlot.style.marginRight = 0;
            _dialoguePortraitSlot.style.position = Position.Relative;
            _dialoguePortraitSlot.style.overflow = Overflow.Hidden;
            _dialoguePortraitSlot.style.display = DisplayStyle.None;
            SetBorder(_dialoguePortraitSlot, 0f, Color.clear);

            _dialoguePortraitImg = new Image
            {
                name = "CosmicAct1DialoguePortrait",
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _dialoguePortraitImg.style.position = Position.Absolute;
            _dialoguePortraitImg.style.left = 0;
            _dialoguePortraitImg.style.bottom = 0;
            _dialoguePortraitImg.style.width = Length.Percent(100);
            _dialoguePortraitImg.style.height = Length.Percent(100);
            _dialoguePortraitSlot.Add(_dialoguePortraitImg);
            _dialoguePortraitSlot.RegisterCallback<GeometryChangedEvent>(_ =>
                FitPortraitFlushBottom(_dialoguePortraitSlot, _dialoguePortraitImg, _dialoguePortraitTex, padTop: 8f, padSide: 2f));
            _dialogueBar.Add(_dialoguePortraitSlot);

            _dialogueContentCol = new VisualElement { name = "CosmicAct1DialogueContent", pickingMode = PickingMode.Ignore };
            _dialogueContentCol.style.flexGrow = 1;
            _dialogueContentCol.style.flexShrink = 1;
            _dialogueContentCol.style.minWidth = 0;
            _dialogueContentCol.style.flexDirection = FlexDirection.Column;
            _dialogueContentCol.style.justifyContent = Justify.Center;
            _dialogueContentCol.style.paddingLeft = 26; _dialogueContentCol.style.paddingRight = 26;
            _dialogueContentCol.style.paddingTop = 16; _dialogueContentCol.style.paddingBottom = 16;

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
            speakerRow.style.flexShrink = 1;
            speakerRow.style.minWidth = 0;
            var spIcon = CosmicUi.CreateInlineImageIcon(IconFactionAnuPath, 16f, "act1_dlg_anu_icon");
            if (spIcon != null) { spIcon.style.marginRight = 8; spIcon.style.flexShrink = 0; speakerRow.Add(spIcon); }

            var speakerTextCol = new VisualElement { pickingMode = PickingMode.Ignore };
            speakerTextCol.style.flexDirection = FlexDirection.Column;
            speakerTextCol.style.justifyContent = Justify.Center;
            speakerTextCol.style.flexShrink = 1;
            speakerTextCol.style.minWidth = 0;

            string langCode = CurrentLangCode;
            _speakerBadge = new Label(CaptainAldenVanceCatalog.ResolveDisplayName(langCode));
            _speakerBadge.style.fontSize = 15;
            _speakerBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _speakerBadge.style.whiteSpace = WhiteSpace.Normal;
            _speakerBadge.style.color = new Color(0.32f, 0.94f, 1.00f, 1f);
            speakerTextCol.Add(_speakerBadge);

            _speakerSubtitle = new Label(CaptainAldenVanceCatalog.ResolveRoleSubtitle(langCode))
            {
                name = "CosmicAct1SpeakerSubtitle",
                pickingMode = PickingMode.Ignore
            };
            _speakerSubtitle.style.fontSize = 11;
            _speakerSubtitle.style.whiteSpace = WhiteSpace.Normal;
            _speakerSubtitle.style.marginTop = 1;
            _speakerSubtitle.style.color = new Color(0.76f, 0.88f, 0.96f, 0.88f);
            _speakerSubtitle.style.display = DisplayStyle.None;
            speakerTextCol.Add(_speakerSubtitle);

            speakerRow.Add(speakerTextCol);
            topRow.Add(speakerRow);

            _continueHint = new Label(T("[ESPAÇO / CLIQUE] CONTINUAR ▸", "[SPACE / CLICK] CONTINUE ▸"));
            _continueHint.style.fontSize = 12;
            _continueHint.style.flexShrink = 0;
            _continueHint.style.marginLeft = 12;
            _continueHint.style.color = new Color(0.75f, 0.85f, 0.95f, 0.82f);
            topRow.Add(_continueHint);
            _dialogueContentCol.Add(topRow);

            _dialogueText = new Label("");
            _dialogueText.style.fontSize = 21;
            _dialogueText.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dialogueText.style.whiteSpace = WhiteSpace.Normal;
            _dialogueText.style.flexShrink = 1;
            _dialogueText.style.color = new Color(0.95f, 0.98f, 1.00f, 1f);
            _dialogueContentCol.Add(_dialogueText);
            _dialogueBar.Add(_dialogueContentCol);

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

        private void BuildDialogueLines()
        {
            string hero = string.IsNullOrWhiteSpace(_heroDisplayName) ? "KAEL" : _heroDisplayName.Trim().ToUpperInvariant();
            _dialogueLines = new[]
            {
                (T("PONTE DA NAVE-MÃE ANU", "ANU MOTHERSHIP BRIDGE"),
                 T("\"Escudos sob fogo pesado de várias classes Arconte! Nossas torres estão revidando!\"",
                   "\"Shields under heavy fire from multiple Archon classes! Our turrets are returning fire!\""),
                 new Color(0.28f, 0.92f, 1.00f, 1f),
                 CaptainExpressionKind.Alert),
                (hero + " · ANU-00",
                 T("\"Deixem comigo! Vou abater dez naves inimigas e proteger a Nave-Mãe!\"",
                   "\"Leave it to me! I'll take down ten hostile ships and protect the MotherShip!\""),
                 new Color(1.00f, 0.84f, 0.34f, 1f),
                 CaptainExpressionKind.Idle)
            };
        }

        private void SubscribeSettings()
        {
            if (_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            _settingsSubscribed = true;
        }

        private void UnsubscribeSettings()
        {
            if (!_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            _settingsSubscribed = false;
        }

        private void HandleSettingsChanged()
        {
            if (!IsAnyOverlayActive) return;
            RefreshLocalizedTexts();
            if (_dialogueActive)
            {
                BuildDialogueLines();
                ShowCurrentDialogueLine(resetTimers: false);
            }
        }

        private void OnEnable()
        {
            SubscribeSettings();
        }

        public void StartInSpaceDialogue(string heroDisplayName, Action onFinished)
        {
            EnsureDocumentBuilt();
            SubscribeSettings();
            RefreshLocalizedTexts();
            _heroDisplayName = heroDisplayName;
            BuildDialogueLines();
            _dialogueIndex = 0;
            _dialogueActive = true;
            _onDialogueFinished = onFinished;
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.IntroDialogue);
            ShowCurrentDialogueLine(resetTimers: true);
        }

        private void ShowCurrentDialogueLine(bool resetTimers = true)
        {
            if (_dialogueLines == null || _dialogueIndex < 0 || _dialogueIndex >= _dialogueLines.Length)
            {
                FinishDialogue();
                return;
            }
            var line = _dialogueLines[_dialogueIndex];
            bool isBridgeSpeaker = CaptainAldenVanceCatalog.IsMothershipBridgeSpeaker(line.Speaker);
            string langCode = CurrentLangCode;
            if (isBridgeSpeaker)
            {
                _speakerBadge.text = CaptainAldenVanceCatalog.ResolveDisplayName(langCode);
                if (_speakerSubtitle != null)
                {
                    _speakerSubtitle.text = CaptainAldenVanceCatalog.ResolveRoleSubtitle(langCode);
                    _speakerSubtitle.style.display = DisplayStyle.Flex;
                }

                string portraitPath = CaptainAldenVanceCatalog.ResolvePortraitResource(line.Expression);
                _dialoguePortraitTex = LoadTexture(portraitPath) ?? LoadTexture(CaptainAldenVanceCatalog.PortraitIdleResource);
                bool showPortrait = _dialoguePortraitTex != null;
                if (_dialoguePortraitImg != null)
                    _dialoguePortraitImg.image = _dialoguePortraitTex;
                if (_dialoguePortraitSlot != null)
                    _dialoguePortraitSlot.style.display = showPortrait ? DisplayStyle.Flex : DisplayStyle.None;
                if (_dialogueContentCol != null)
                    _dialogueContentCol.style.paddingLeft = showPortrait ? 18f : 26f;
                if (showPortrait && _dialoguePortraitSlot != null && _dialoguePortraitImg != null)
                    FitPortraitFlushBottom(_dialoguePortraitSlot, _dialoguePortraitImg, _dialoguePortraitTex, padTop: 8f, padSide: 2f);
            }
            else
            {
                _speakerBadge.text = line.Speaker;
                if (_speakerSubtitle != null)
                    _speakerSubtitle.style.display = DisplayStyle.None;
                _dialoguePortraitTex = null;
                if (_dialoguePortraitImg != null)
                    _dialoguePortraitImg.image = null;
                if (_dialoguePortraitSlot != null)
                    _dialoguePortraitSlot.style.display = DisplayStyle.None;
                if (_dialogueContentCol != null)
                    _dialogueContentCol.style.paddingLeft = 26f;
            }

            _speakerBadge.style.color = line.Accent;
            SetBorder(_dialogueBar, 2f, line.Accent);
            _dialogueText.text = line.Text;
            _dialogueBar.style.display = DisplayStyle.Flex;
            if (resetTimers)
            {
                _dialogueMinAdvanceTimer = 0.55f;
                _dialogueLineTimer = _dialogueIndex == 0 ? 3.2f : 2.4f;
            }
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
            UnsubscribeSettings();
            HideAll();
        }

        private void OnDestroy()
        {
            UnsubscribeSettings();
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

        private static Texture2D LoadTexture(string resourcePath)
        {
            return string.IsNullOrEmpty(resourcePath) ? null : Resources.Load<Texture2D>(resourcePath);
        }

        private static void FitPortraitFlushBottom(VisualElement stage, Image img, Texture2D tex, float padTop = 8f, float padSide = 4f)
        {
            if (stage == null || img == null) return;
            float w = stage.contentRect.width;
            float h = stage.contentRect.height;
            if (w <= 2f || h <= 2f) return;

            float availW = Mathf.Max(1f, w - padSide * 2f);
            float availH = Mathf.Max(1f, h - padTop);
            float aspect = (tex != null && tex.height > 0) ? (float)tex.width / tex.height : CaptainPortraitFallbackAspect;
            if (aspect <= 0.01f) aspect = CaptainPortraitFallbackAspect;

            float fitW, fitH;
            if (availW / availH > aspect)
            {
                fitH = availH;
                fitW = availH * aspect;
            }
            else
            {
                fitW = availW;
                fitH = availW / aspect;
            }

            img.style.left = (w - fitW) * 0.5f;
            img.style.bottom = 0f;
            img.style.top = StyleKeyword.Auto;
            img.style.right = StyleKeyword.Auto;
            img.style.width = fitW;
            img.style.height = fitH;
        }
    }
}
