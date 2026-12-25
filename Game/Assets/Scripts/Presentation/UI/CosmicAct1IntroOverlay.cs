using System;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Overlay UI Toolkit cinematográfico do Ato 1 do Cosmos ("Chegar até a Nave-Mãe"):
    /// 1) Modal emoldurado da Missão 1 (com moldura dupla dourada/ciano, tipografia limpa e botão Iniciar Missão);
    /// 2) Sequência de diálogo espacial formatado entre o Esquadrão Aliado e o Herói antes do combate começar.
    /// </summary>
    public sealed class CosmicAct1IntroOverlay : MonoBehaviour
    {
        private const string ModalOwnerKey = "CosmicAct1IntroOverlay";

        private GameObject _docGo;
        private UIDocument _doc;
        private PanelSettings _panelSettings;
        private VisualElement _root;

        // Modal da Missão 1
        private VisualElement _missionModalBackdrop;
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
            _missionModalBackdrop.style.backgroundColor = new Color(0.01f, 0.03f, 0.08f, 0.32f);
            _missionModalBackdrop.style.alignItems = Align.Center;
            _missionModalBackdrop.style.justifyContent = Justify.Center;
            _missionModalBackdrop.style.display = DisplayStyle.None;

            // Moldura externa dourada ornamentada
            var outerFrame = new VisualElement { name = "Mission1OuterFrame" };
            outerFrame.style.width = 760;
            outerFrame.style.paddingLeft = 8; outerFrame.style.paddingRight = 8;
            outerFrame.style.paddingTop = 8; outerFrame.style.paddingBottom = 8;
            outerFrame.style.backgroundColor = new Color(0.03f, 0.07f, 0.14f, 0.94f);
            SetBorder(outerFrame, 2.5f, new Color(0.95f, 0.78f, 0.34f, 0.95f));
            SetRadius(outerFrame, 14f);

            // Moldura interna ciano neon
            var innerFrame = new VisualElement { name = "Mission1InnerFrame" };
            innerFrame.style.paddingLeft = 34; innerFrame.style.paddingRight = 34;
            innerFrame.style.paddingTop = 28; innerFrame.style.paddingBottom = 28;
            innerFrame.style.backgroundColor = new Color(0.04f, 0.09f, 0.18f, 0.96f);
            innerFrame.style.flexDirection = FlexDirection.Column;
            innerFrame.style.alignItems = Align.Center;
            SetBorder(innerFrame, 1.5f, new Color(0.24f, 0.88f, 1.00f, 0.78f));
            SetRadius(innerFrame, 10f);

            // Selo superior da Missão
            var badge = new Label(PlanetDiscover.Core.LocalizationCatalog.T("✦  MISSÃO 1  ·  ATO I DO COSMOS  ✦", "✦  MISSION 1  ·  COSMIC ACT I  ✦"));
            badge.style.fontSize = 14;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.color = new Color(1.00f, 0.86f, 0.42f, 1f);
            badge.style.backgroundColor = new Color(0.22f, 0.16f, 0.04f, 0.85f);
            badge.style.paddingLeft = 16; badge.style.paddingRight = 16;
            badge.style.paddingTop = 5; badge.style.paddingBottom = 5;
            badge.style.marginBottom = 14;
            SetBorder(badge, 1f, new Color(0.95f, 0.78f, 0.34f, 0.80f));
            SetRadius(badge, 12f);
            innerFrame.Add(badge);

            // Título principal
            var title = new Label(PlanetDiscover.Core.LocalizationCatalog.T("PROTEGER A NAVE-MÃE", "PROTECT THE MOTHERSHIP"));
            title.style.fontSize = 32;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.88f, 0.98f, 1.00f, 1f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 8;
            innerFrame.Add(title);

            // Linha divisória ciano-dourada
            var divider = new VisualElement();
            divider.style.width = 420;
            divider.style.height = 2;
            divider.style.backgroundColor = new Color(0.24f, 0.88f, 1.00f, 0.65f);
            divider.style.marginBottom = 18;
            innerFrame.Add(divider);

            // Caixa de objetivo formatada
            var objBox = new VisualElement();
            objBox.style.width = Length.Percent(100);
            objBox.style.paddingLeft = 20; objBox.style.paddingRight = 20;
            objBox.style.paddingTop = 16; objBox.style.paddingBottom = 16;
            objBox.style.backgroundColor = new Color(0.02f, 0.05f, 0.11f, 0.90f);
            objBox.style.marginBottom = 22;
            SetBorder(objBox, 1f, new Color(0.24f, 0.88f, 1.00f, 0.42f));
            SetRadius(objBox, 8f);

            var body = new Label(PlanetDiscover.Core.LocalizationCatalog.T(
                "A Nave-Mãe Planetária já está sob ataque de uma frota mista Arconte (Caças Foice do Vazio, Lanças-Relâmpago, Dreadnoughts de Cerco e um Leviatã Batedor)!\n\n" +
                "OBJETIVO PRINCIPAL:\n" +
                "• Proteja os escudos e o casco da Nave-Mãe (ela já está contra-atacando);\n" +
                "• Abata pessoalmente 10 naves inimigas para cumprir a missão;\n" +
                "• Após a vitória, atraque na Nave-Mãe Planetária.",
                "The Planetary MotherShip is already under assault by a mixed Archon fleet (Void Scythes, Lightning Lances, Siege Dreadnoughts and a Scout Leviathan)!\n\n" +
                "MAIN OBJECTIVE:\n" +
                "• Protect the MotherShip's shields and hull (she is already returning fire);\n" +
                "• Personally destroy 10 hostile ships to win the mission;\n" +
                "• After victory, dock at the Planetary MotherShip."));
            body.style.fontSize = 16;
            body.style.whiteSpace = WhiteSpace.Normal;
            body.style.color = new Color(0.84f, 0.92f, 0.98f, 1f);
            body.style.unityTextAlign = TextAnchor.UpperLeft;
            objBox.Add(body);
            innerFrame.Add(objBox);

            // Botão Iniciar Defesa
            var startBtn = new Button(AcceptMission1) { name = "Mission1ConfirmButton" };
            startBtn.text = PlanetDiscover.Core.LocalizationCatalog.T("✦  INICIAR DEFESA  ✦", "✦  START DEFENSE  ✦");
            startBtn.style.width = 300;
            startBtn.style.height = 52;
            startBtn.style.fontSize = 18;
            startBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            startBtn.style.color = new Color(0.03f, 0.07f, 0.12f, 1f);
            startBtn.style.backgroundColor = new Color(0.96f, 0.80f, 0.32f, 1f);
            SetBorder(startBtn, 2f, new Color(1.00f, 0.95f, 0.72f, 1f));
            SetRadius(startBtn, 10f);
            innerFrame.Add(startBtn);

            outerFrame.Add(innerFrame);
            _missionModalBackdrop.Add(outerFrame);
            _root.Add(_missionModalBackdrop);
        }

        private void BuildDialogueBar()
        {
            _dialogueBar = new VisualElement { name = "CosmicAct1DialogueBar" };
            _dialogueBar.style.position = Position.Absolute;
            _dialogueBar.style.left = Length.Percent(18);
            _dialogueBar.style.right = Length.Percent(18);
            _dialogueBar.style.bottom = 54;
            _dialogueBar.style.paddingLeft = 26; _dialogueBar.style.paddingRight = 26;
            _dialogueBar.style.paddingTop = 18; _dialogueBar.style.paddingBottom = 18;
            _dialogueBar.style.backgroundColor = new Color(0.03f, 0.07f, 0.15f, 0.92f);
            _dialogueBar.style.flexDirection = FlexDirection.Column;
            _dialogueBar.style.display = DisplayStyle.None;
            SetBorder(_dialogueBar, 2f, new Color(0.28f, 0.90f, 1.00f, 0.90f));
            SetRadius(_dialogueBar, 12f);

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 8;

            _speakerBadge = new Label(PlanetDiscover.Core.LocalizationCatalog.T("ESQUADRÃO ALIADO ANU", "ANU ALLIED SQUADRON"));
            _speakerBadge.style.fontSize = 14;
            _speakerBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _speakerBadge.style.color = new Color(0.32f, 0.94f, 1.00f, 1f);
            topRow.Add(_speakerBadge);

            _continueHint = new Label(PlanetDiscover.Core.LocalizationCatalog.T("[ESPAÇO / CLIQUE] CONTINUAR ▸", "[SPACE / CLICK] CONTINUE ▸"));
            _continueHint.style.fontSize = 12;
            _continueHint.style.color = new Color(0.75f, 0.85f, 0.95f, 0.82f);
            topRow.Add(_continueHint);
            _dialogueBar.Add(topRow);

            _dialogueText = new Label("");
            _dialogueText.style.fontSize = 21;
            _dialogueText.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dialogueText.style.whiteSpace = WhiteSpace.Normal;
            _dialogueText.style.color = new Color(0.95f, 0.98f, 1.00f, 1f);
            _dialogueBar.Add(_dialogueText);

            _dialogueBar.RegisterCallback<ClickEvent>(_ =>
            {
                if (_dialogueActive && _dialogueMinAdvanceTimer <= 0f)
                    AdvanceDialogue();
            });

            _root.Add(_dialogueBar);
        }

        public void ShowMission1Modal(Action onAccepted)
        {
            EnsureDocumentBuilt();
            _onMissionAccepted = onAccepted;
            _dialogueActive = false;
            if (_dialogueBar != null) _dialogueBar.style.display = DisplayStyle.None;
            if (_missionModalBackdrop != null) _missionModalBackdrop.style.display = DisplayStyle.Flex;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
        }

        private void AcceptMission1()
        {
            if (_missionModalBackdrop != null) _missionModalBackdrop.style.display = DisplayStyle.None;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            var cb = _onMissionAccepted;
            _onMissionAccepted = null;
            cb?.Invoke();
        }

        public void StartInSpaceDialogue(string heroDisplayName, Action onFinished)
        {
            EnsureDocumentBuilt();
            string hero = string.IsNullOrWhiteSpace(heroDisplayName) ? "KAEL" : heroDisplayName.Trim().ToUpperInvariant();
            _dialogueLines = new[]
            {
                (PlanetDiscover.Core.LocalizationCatalog.T("PONTE DA NAVE-MÃE ANU", "ANU MOTHERSHIP BRIDGE"),
                 PlanetDiscover.Core.LocalizationCatalog.T("\"Escudos sob fogo pesado de várias classes Arconte! Nossas torres estão revidando!\"", "\"Shields under heavy fire from multiple Archon classes! Our turrets are returning fire!\""),
                 new Color(0.28f, 0.92f, 1.00f, 1f)),
                (hero + " · ANU-00",
                 PlanetDiscover.Core.LocalizationCatalog.T("\"Deixem comigo! Vou abater dez naves inimigas e proteger a Nave-Mãe!\"", "\"Leave it to me! I'll take down ten hostile ships and protect the MotherShip!\""),
                 new Color(1.00f, 0.84f, 0.34f, 1f))
            };
            _dialogueIndex = 0;
            _dialogueActive = true;
            _onDialogueFinished = onFinished;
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
            _speakerBadge.text = "✦ " + line.Speaker;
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

        private void OnDestroy()
        {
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
