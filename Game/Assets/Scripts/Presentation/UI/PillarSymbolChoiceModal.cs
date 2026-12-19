using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal emoldurado do Pilar do Enigma: mostra os 4 símbolos e pergunta "Qual você quer ativar?".
    /// Molduras do Mayke já no projeto, carregadas por OrnateUiFrames.Load (as mesmas do login/HUD): frame_login_glass_card, frame_card_slot, btn_login_gold_primary,
    /// btn_primary_9slice e tema global AAA (<see cref="GlobalCosmicChatTheme"/> + layout <see cref="PartyDialogueBoxPanel"/>).
    /// Ícones: icon_pillar_* (feat/hud-art) ou glifo desenhado por código.
    /// uGUI próprio (não usa ExclusivePanelId). Teclas: 1–4 escolhe, Esc/Botão Dir. fecha, clique nos cartões.
    /// Também mostra a fala do parceiro Valerius Korr ("Deixa que eu resolvo.") na nova barra de diálogo AAA.
    /// </summary>
    public sealed class PillarSymbolChoiceModal : MonoBehaviour
    {
        public const string ArtGlassCard = "Textures/UI/Login/frame_login_glass_card";
        public const string ArtCardSlot = "Textures/UI/panels/frame_card_slot";
        public const string ArtGoldButton = "Textures/UI/Login/btn_login_gold_primary";
        public const string ArtCancelButton = "Textures/UI/panels/btn_primary_9slice";
        public const string ArtDialogueBox = "Textures/UI/panels/bg_dialogue_box";
        public const string ArtPartnerPortrait = "Textures/UI/Portraits/grao_arquiteto_lamina";
        public const float DialogueCharsPerSecond = PartyDialogueBoxPanel.CharsPerSecond;

        private Canvas _canvas;
        private GameObject _modalRoot, _tabletRoot, _dialogueRoot;
        private RectTransform _dialogueBox, _dialogueNamePlate, _dialoguePortraitRoot;
        private CanvasGroup _dialogueGroup;
        private GlobalCosmicChatTheme.UguiChatChrome _dialogueChrome;
        private RawImage _dialoguePortraitRaw;
        private Text _dialoguePortraitFallback;
        private Text _title, _attempts, _dialogueName, _dialogueText;
        private readonly Image[] _cardHighlights = new Image[4];
        private readonly RawImage[] _icons = new RawImage[4];
        private Action<CavernPillarSymbol> _onChoose;
        private Action _onCancel;
        private Action _onTabletClose;
        private float _dialogueTimer;
        private float _dialogueOpenedAt;
        private float _dialogueFade;
        private string _dialogueFullText = "";
        private float _dialogueVisibleChars;
        private Action _onDialogueDone;
        private Font _font;
        private int _hover = -1;
        private float _openedAt;
        private float _tabletOpenedAt;

        public bool IsOpen => (_modalRoot != null && _modalRoot.activeSelf) || (_tabletRoot != null && _tabletRoot.activeSelf);
        public bool IsTabletOpen => _tabletRoot != null && _tabletRoot.activeSelf;
        public bool IsDialogueShowing => _dialogueRoot != null && _dialogueRoot.activeSelf;
        public bool IsDialogueTyping => _dialogueVisibleChars < _dialogueFullText.Length;
        public Canvas Canvas => _canvas;

        public void EnsureBuilt()
        {
            if (_canvas != null) return;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cgo = new GameObject("PillarPuzzleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 320;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            BuildModal(cgo.transform);
            BuildTabletModal(cgo.transform);
            BuildDialogue(cgo.transform);
            _modalRoot.SetActive(false);
            _tabletRoot.SetActive(false);
            _dialogueRoot.SetActive(false);
        }

        private static Texture2D LoadArt(string path) => OrnateUiFrames.Load(path);

        private void BuildModal(Transform parent)
        {
            _modalRoot = NewRect("PillarModal", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = _modalRoot.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.015f, 0.04f, 0.72f);

            var card = NewRect("Card", _modalRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060f, 640f));
            AddFrame(card, ArtGlassCard, new Color(0.035f, 0.055f, 0.10f, 0.97f));

            _title = AddText(card.transform, "Title", "PILAR DO ENIGMA", 30, FontStyle.Bold, new Color(1f, 0.86f, 0.46f), new Vector2(0f, 236f), new Vector2(900f, 46f));
            AddText(card.transform, "Question", KharDunPillarPuzzleData.ModalQuestion, 40, FontStyle.Bold, new Color(0.88f, 0.97f, 1f), new Vector2(0f, 180f), new Vector2(900f, 56f));
            _attempts = AddText(card.transform, "Attempts", "", 19, FontStyle.Normal, new Color(0.75f, 0.84f, 0.95f), new Vector2(0f, 136f), new Vector2(900f, 30f));

            for (int i = 0; i < 4; i++)
            {
                var sym = (CavernPillarSymbol)i;
                float x = -363f + i * 242f;
                var slot = NewRect("Symbol_" + i, card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -10f), new Vector2(214f, 236f));
                var hi = slot.AddComponent<Image>();
                hi.color = new Color(0.30f, 0.85f, 1f, 0f);
                _cardHighlights[i] = hi;
                var frame = NewRect("Frame", slot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                AddFrame(frame, ArtCardSlot, new Color(0.06f, 0.09f, 0.15f, 1f));
                var iconGo = NewRect("Icon", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(150f, 150f));
                var icon = iconGo.AddComponent<RawImage>();
                var art = PillarSymbolArt.Icon(sym);
                icon.texture = art != null ? art : PillarSymbolArt.Glyph(sym);
                icon.color = art != null ? Color.white : PillarActivationGlow.CyanWhite;
                icon.raycastTarget = false;
                _icons[i] = icon;
                AddText(slot.transform, "Name", KharDunPillarPuzzleData.SymbolName(sym), 20, FontStyle.Bold, new Color(1f, 0.9f, 0.62f), new Vector2(0f, -78f), new Vector2(200f, 28f));
                AddText(slot.transform, "Key", "[" + (i + 1) + "]  " + KharDunPillarPuzzleData.SymbolGlyph(sym), 17, FontStyle.Normal, new Color(0.7f, 0.85f, 1f), new Vector2(0f, -104f), new Vector2(200f, 24f));
                var btn = slot.AddComponent<Button>();
                btn.targetGraphic = hi;
                int idx = i;
                btn.onClick.AddListener(() => Pick(idx));
                var trig = slot.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => _hover = idx);
                trig.triggers.Add(enter);
                var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => { if (_hover == idx) _hover = -1; });
                trig.triggers.Add(exit);
            }

            var hint = AddText(card.transform, "Hint", "Dica: Ative na ordem da Placa do chão (1º NE → 2º SE → 3º NW → 4º SW) para desbloquear o caminho.", 18, FontStyle.Italic, new Color(0.72f, 0.80f, 0.92f), new Vector2(0f, -178f), new Vector2(940f, 30f));
            hint.raycastTarget = false;

            var cancel = NewRect("Cancel", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -248f), new Vector2(280f, 64f));
            var cimg = AddFrame(cancel, ArtCancelButton, new Color(0.12f, 0.16f, 0.24f, 1f));
            AddText(cancel.transform, "Label", "CANCELAR  [Esc]", 20, FontStyle.Bold, new Color(0.92f, 0.95f, 1f), Vector2.zero, new Vector2(270f, 60f));
            var cb = cancel.AddComponent<Button>();
            cb.targetGraphic = cimg;
            cb.onClick.AddListener(Cancel);
        }

        private void BuildTabletModal(Transform parent)
        {
            _tabletRoot = NewRect("TabletInscriptionModal", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = _tabletRoot.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.015f, 0.04f, 0.72f);

            var card = NewRect("Card", _tabletRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 620f));
            AddFrame(card, ArtGlassCard, new Color(0.035f, 0.055f, 0.10f, 0.97f));

            AddText(card.transform, "Title", "PLACA DA CAVERNA · SÍMBOLOS DOS PILARES", 28, FontStyle.Bold, new Color(1f, 0.86f, 0.46f), new Vector2(0f, 224f), new Vector2(960f, 44f));
            AddText(card.transform, "OrderInstruction", KharDunPillarPuzzleData.TabletOrderInstruction, 36, FontStyle.Bold, new Color(0.56f, 0.95f, 1f), new Vector2(0f, 168f), new Vector2(960f, 52f));
            AddText(card.transform, "Subtitle", "Ative os 4 pilares da praça exatamente nesta sequência para materializar a Ponte de Cristal:", 18, FontStyle.Normal, new Color(0.78f, 0.86f, 0.96f), new Vector2(0f, 124f), new Vector2(960f, 30f));

            string[] stepLabels = { "1º Nordeste (NE)", "2º Sudeste (SE)", "3º Noroeste (NW)", "4º Sudoeste (SW)" };
            var solution = KharDunPillarPuzzleData.Solution;
            for (int i = 0; i < 4; i++)
            {
                var sym = solution[i];
                float x = -363f + i * 242f;
                var slot = NewRect("Step_" + i, card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -12f), new Vector2(214f, 236f));
                AddFrame(slot, ArtCardSlot, new Color(0.06f, 0.09f, 0.15f, 1f));
                AddText(slot.transform, "OrderTag", stepLabels[i], 15, FontStyle.Bold, new Color(0.56f, 0.95f, 1f), new Vector2(0f, 94f), new Vector2(200f, 24f));

                var iconGo = NewRect("Icon", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(138f, 138f));
                var icon = iconGo.AddComponent<RawImage>();
                var art = PillarSymbolArt.Icon(sym);
                icon.texture = art != null ? art : PillarSymbolArt.Glyph(sym);
                icon.color = art != null ? Color.white : PillarActivationGlow.CyanWhite;
                icon.raycastTarget = false;

                AddText(slot.transform, "Name", KharDunPillarPuzzleData.SymbolName(sym), 19, FontStyle.Bold, new Color(1f, 0.9f, 0.62f), new Vector2(0f, -78f), new Vector2(200f, 26f));
                AddText(slot.transform, "Glyph", "[" + KharDunPillarPuzzleData.SymbolGlyph(sym) + "]", 16, FontStyle.Normal, new Color(0.72f, 0.86f, 1f), new Vector2(0f, -102f), new Vector2(200f, 22f));

                if (i < 3)
                    AddText(card.transform, "Arrow_" + i, "→", 26, FontStyle.Bold, new Color(1f, 0.86f, 0.46f), new Vector2(x + 121f, -12f), new Vector2(36f, 36f));
            }

            var okBtn = NewRect("CloseTablet", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -228f), new Vector2(320f, 64f));
            var bImg = AddFrame(okBtn, ArtGoldButton, new Color(0.14f, 0.20f, 0.28f, 1f));
            AddText(okBtn.transform, "Label", "ENTENDIDO  [Esc / F]", 20, FontStyle.Bold, new Color(1f, 0.94f, 0.78f), Vector2.zero, new Vector2(300f, 58f));
            var btn = okBtn.AddComponent<Button>();
            btn.targetGraphic = bImg;
            btn.onClick.AddListener(CloseTabletInscription);
        }

        private int _lastDialogueAdvanceFrame = -1;

        private void BuildDialogue(Transform parent)
        {
            // Raiz em tela cheia com CanvasGroup (mesma linguagem cinematográfica do PartyDialogueBoxPanel)
            _dialogueRoot = NewRect("PartnerLine", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _dialogueGroup = _dialogueRoot.AddComponent<CanvasGroup>();

            // Clique em qualquer lugar completa a digitação e depois avança (com trava de frame contra disparo duplo)
            var clickCatcher = PartyUiKit.Solid(_dialogueRoot.transform, "ClickCatcher", new Color(0f, 0f, 0f, 0.001f));
            clickCatcher.raycastTarget = true;
            var catcherBtn = clickCatcher.gameObject.AddComponent<Button>();
            catcherBtn.transition = Selectable.Transition.None;
            catcherBtn.onClick.AddListener(HandleDialogueAdvanceInput);

            // Faixa escura inferior sutil para destacar a caixa acima do HUD de combate
            var bottomShade = PartyUiKit.Solid(_dialogueRoot.transform, "LetterboxBottom", new Color(0f, 0f, 0f, 0.62f));
            PartyUiKit.Place((RectTransform)bottomShade.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 300f));

            // Caixa principal — Tema Global AAA Cósmico-Obsidiana (mesmo padrão da nova barra PartyDialogueBoxPanel)
            _dialogueBox = PartyUiKit.Place(
                PartyUiKit.Rect(_dialogueRoot.transform, "DialogueBox"),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 52f), new Vector2(1180f, 232f));
            _dialogueChrome = GlobalCosmicChatTheme.ApplyToUguiBox(
                _dialogueBox,
                existingBgImage: null,
                accent: GlobalCosmicChatTheme.MentorAccentGold,
                frameInset: -12f,
                framePpuMultiplier: 2.8f,
                compact: false,
                insertBehindChildren: false);

            // Corpo do texto com fonte oficial e suporte a typewriter sem pulo de linha
            _dialogueText = PartyUiKit.Label(_dialogueBox, "Line", "", PartyUiKit.BodyFont, 26,
                GlobalCosmicChatTheme.BodyWhiteText, TextAnchor.MiddleLeft);
            _dialogueText.resizeTextForBestFit = true;
            _dialogueText.resizeTextMinSize = 18;
            _dialogueText.resizeTextMaxSize = 26;
            _dialogueText.lineSpacing = 1.15f;
            PartyUiKit.Stretch((RectTransform)_dialogueText.transform, 256f, 58f, 64f, 48f);
            GlobalCosmicChatTheme.StyleUguiText(_dialogueText, isSpeaker: false, isHint: false, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);

            // Dicas de tecla estilizadas (keycaps pd-frame-keycap iguais ao PartyDialogueBoxPanel)
            var hints = PartyUiKit.Place(
                PartyUiKit.Rect(_dialogueBox, "Hints"),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(440f, 40f));
            var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = false;
            hl.childControlHeight = false;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            PartyUiKit.Keycap(hints, "F", 34f);
            AddDialogueHintLabel(hints, "Avançar");
            PartyUiKit.Keycap(hints, "Clique", 34f);

            // Retrato SEM moldura do Valerius Korr (recorte oficial com alpha + borda inferior suave)
            _dialoguePortraitRoot = PartyUiKit.Place(
                PartyUiKit.Rect(_dialogueBox, "PortraitLeft"),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(118f, 30f), new Vector2(236f, 252f));
            var portraitMask = _dialoguePortraitRoot.gameObject.AddComponent<RectMask2D>();
            portraitMask.softness = new Vector2Int(10, 46);
            var portraitInner = PartyUiKit.Stretch(PartyUiKit.Rect(_dialoguePortraitRoot, "Inner"));
            _dialoguePortraitRaw = portraitInner.gameObject.AddComponent<RawImage>();
            _dialoguePortraitRaw.raycastTarget = false;
            _dialoguePortraitRaw.color = Color.white;
            _dialoguePortraitFallback = PartyUiKit.Label(portraitInner, "Initial", "", PartyUiKit.TitleFont, 72,
                PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_dialoguePortraitFallback.transform);
            RefreshPartnerPortrait();

            // Placa flutuante obsidiana-ouro com o nome do falante na borda superior esquerda (padrão PartyDialogueBoxPanel)
            _dialogueNamePlate = PartyUiKit.Place(
                PartyUiKit.Rect(_dialogueBox, "NamePlate"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(240f, 0f), new Vector2(380f, 52f));
            GlobalCosmicChatTheme.CreateSlicedLayer(_dialogueNamePlate, "NamePlateShadow", GlobalCosmicChatTheme.DeepShadowSprite, new Color(0f, 0f, 0f, 0.85f), -12f);
            GlobalCosmicChatTheme.CreateSlicedLayer(_dialogueNamePlate, "NamePlateBorder", GlobalCosmicChatTheme.RoundedSprite,
                new Color(GlobalCosmicChatTheme.MentorAccentGold.r, GlobalCosmicChatTheme.MentorAccentGold.g, GlobalCosmicChatTheme.MentorAccentGold.b, 0.90f), -2f);
            GlobalCosmicChatTheme.CreateSlicedLayer(_dialogueNamePlate, "NamePlateBody", GlobalCosmicChatTheme.DeepBlackCssBodySprite, Color.white, 0f);
            _dialogueName = PartyUiKit.Label(_dialogueNamePlate, "Name", KharDunPillarPuzzleData.PartnerName,
                PartyUiKit.TitleFont, 22, GlobalCosmicChatTheme.SpeakerGoldText, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_dialogueName.transform, 24f, 2f, 24f, 2f);
            GlobalCosmicChatTheme.StyleUguiText(_dialogueName, isSpeaker: true);
        }

        private static void AddDialogueHintLabel(Transform parent, string label)
        {
            var t = PartyUiKit.Label(parent, "H", label, PartyUiKit.BodyFont, 15, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            ((RectTransform)t.transform).sizeDelta = new Vector2(12f + label.Length * 9f, 34f);
        }

        private void RefreshPartnerPortrait()
        {
            if (_dialoguePortraitRaw == null) return;
            Texture2D faceTex = CharacterPortraitView.LoadPreferred(PartyDialogueBoxPanel.ValeriusStoryPortraitKey)
                ?? CharacterPortraitView.LoadForDialogueSpeaker(PartyDialogueBoxPanel.ValeriusStoryPortraitKey, KharDunPillarPuzzleData.PartnerName, fallbackToHero: false)
                ?? Resources.Load<Texture2D>(CharacterPortraitCatalog.ResourcePathForPortraitId(CharacterPortraitCatalog.ValeriusPortraitId))
                ?? LoadArt(ArtPartnerPortrait);
            CharacterPortraitView.ApplyUnstretched(_dialoguePortraitRaw, faceTex);
            _dialoguePortraitRaw.color = faceTex != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            if (_dialoguePortraitFallback != null)
                _dialoguePortraitFallback.text = faceTex != null ? "" : "V";
        }

        public void Open(int pillarIndex, int currentSymbol, int wrongAttempts, Action<CavernPillarSymbol> onChoose, Action onCancel)
        {
            EnsureBuilt();
            UguiEventSystemBootstrap.Ensure();
            if (_tabletRoot != null) _tabletRoot.SetActive(false);
            _onChoose = onChoose;
            _onCancel = onCancel;
            string[] names = { "1º Nordeste (NE)", "2º Sudeste (SE)", "3º Noroeste (NW)", "4º Sudoeste (SW)" };
            _title.text = "PILAR DO ENIGMA · " + (pillarIndex >= 0 && pillarIndex < 4 ? names[pillarIndex] : "");
            _attempts.text = wrongAttempts > 0
                ? $"Combinações erradas: {wrongAttempts}/{KharDunPillarPuzzleData.AttemptsBeforePartnerSolves}"
                : "Escolha o símbolo deste pilar. Ative os 4 na ordem para desbloquear o caminho.";
            for (int i = 0; i < 4; i++)
                _cardHighlights[i].color = new Color(0.30f, 0.85f, 1f, i == currentSymbol ? 0.28f : 0f);
            _hover = -1;
            _openedAt = Time.unscaledTime;
            _modalRoot.SetActive(true);
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiOpenModal, 0.7f);
        }

        public void OpenTabletInscription(Action onClosed = null)
        {
            EnsureBuilt();
            UguiEventSystemBootstrap.Ensure();
            if (_modalRoot != null) _modalRoot.SetActive(false);
            _onTabletClose = onClosed;
            _tabletOpenedAt = Time.unscaledTime;
            _tabletRoot.SetActive(true);
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiOpenModal, 0.7f);
        }

        public void CloseTabletInscription()
        {
            if (_tabletRoot != null) _tabletRoot.SetActive(false);
            var cb = _onTabletClose;
            _onTabletClose = null;
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.65f);
            cb?.Invoke();
        }

        public void Close()
        {
            if (_modalRoot != null) _modalRoot.SetActive(false);
            if (_tabletRoot != null) _tabletRoot.SetActive(false);
            if (_dialogueRoot != null && _dialogueRoot.activeSelf)
            {
                _dialogueRoot.SetActive(false);
                if (Application.isPlaying) VoiceLineService.Instance?.Stop();
            }
            _onChoose = null;
            _onCancel = null;
            _onTabletClose = null;
            _onDialogueDone = null;
        }

        private void Pick(int idx)
        {
            if (!IsOpen) return;
            var cb = _onChoose;
            Close();
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiClick, 0.8f);
            cb?.Invoke((CavernPillarSymbol)idx);
        }

        private void Cancel()
        {
            if (!IsOpen) return;
            var cb = _onCancel;
            Close();
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.7f);
            cb?.Invoke();
        }

        public void ShowPartnerLine(string line, float seconds, Action onDone)
        {
            EnsureBuilt();
            UguiEventSystemBootstrap.Ensure();
            RefreshPartnerPortrait();
            _dialogueFullText = "“" + (line ?? "") + "”";
            _dialogueTimer = Mathf.Max(0.4f, seconds);
            _dialogueOpenedAt = Time.unscaledTime;
            _onDialogueDone = onDone;
            _dialogueRoot.SetActive(true);

            if (Application.isPlaying)
            {
                _dialogueFade = 0f;
                if (_dialogueGroup != null) _dialogueGroup.alpha = 0f;
                _dialogueVisibleChars = 0f;
                _dialogueText.text = "<color=#00000000>" + _dialogueFullText + "</color>";
                string charId = VoiceLineService.ResolveCharacterId(
                    KharDunPillarPuzzleData.PartnerName,
                    PartyDialogueBoxPanel.ValeriusStoryPortraitKey,
                    heroIsFemale: false);
                VoiceLineService.EnsureGlobal()?.PlayLine(charId, line ?? "", null);
            }
            else
            {
                // EditMode / capturas em batch: visível e completo no mesmo frame sem depender de Update()
                _dialogueFade = 1f;
                if (_dialogueGroup != null) _dialogueGroup.alpha = 1f;
                _dialogueVisibleChars = _dialogueFullText.Length;
                _dialogueText.text = _dialogueFullText;
            }
        }

        /// <summary>Avança o typewriter em EditMode/testes ou em runtime.</summary>
        public void TickDialogueVisuals(float dt)
        {
            if (!IsDialogueShowing) return;
            if (_dialogueFade < 1f)
            {
                _dialogueFade = Mathf.Min(1f, _dialogueFade + dt / 0.18f);
                if (_dialogueGroup != null) _dialogueGroup.alpha = _dialogueFade;
            }
            _dialogueChrome?.TickPulse(Time.unscaledTime, _dialogueFade);
            if (_dialogueVisibleChars < _dialogueFullText.Length)
            {
                _dialogueVisibleChars = Mathf.Min(_dialogueFullText.Length, _dialogueVisibleChars + dt * DialogueCharsPerSecond);
                int n = Mathf.FloorToInt(_dialogueVisibleChars);
                _dialogueText.text = n >= _dialogueFullText.Length
                    ? _dialogueFullText
                    : _dialogueFullText.Substring(0, n) + "<color=#00000000>" + _dialogueFullText.Substring(n) + "</color>";
            }
        }

        private void HandleDialogueAdvanceInput()
        {
            if (!IsDialogueShowing) return;
            if (Time.frameCount == _lastDialogueAdvanceFrame) return;
            if (Application.isPlaying && Time.unscaledTime - _dialogueOpenedAt < 0.22f) return;
            _lastDialogueAdvanceFrame = Time.frameCount;

            if (IsDialogueTyping)
            {
                _dialogueVisibleChars = _dialogueFullText.Length;
                _dialogueText.text = _dialogueFullText;
                return;
            }
            FinishPartnerDialogue();
        }

        private void FinishPartnerDialogue()
        {
            if (!IsDialogueShowing) return;
            _dialogueRoot.SetActive(false);
            if (Application.isPlaying) VoiceLineService.Instance?.Stop();
            var cb = _onDialogueDone;
            _onDialogueDone = null;
            cb?.Invoke();
        }

        private void OnDisable()
        {
            if (Application.isPlaying && IsDialogueShowing)
                VoiceLineService.Instance?.Stop();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (_tabletRoot != null && _tabletRoot.activeSelf)
            {
                if (Time.unscaledTime - _tabletOpenedAt > 0.16f)
                {
                    bool close = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                                 || (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame);
                    if (close) CloseTabletInscription();
                }
                return;
            }
            if (_modalRoot != null && _modalRoot.activeSelf)
            {
                for (int i = 0; i < 4; i++)
                {
                    float a = _cardHighlights[i].color.a;
                    _cardHighlights[i].color = new Color(0.30f, 0.85f, 1f, _hover == i ? 0.36f : Mathf.Min(a, 0.28f));
                }
                if (kb != null && Time.unscaledTime - _openedAt > 0.1f)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick(0);
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick(1);
                    else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Pick(2);
                    else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Pick(3);
                    else if (kb.escapeKey.wasPressedThisFrame) Cancel();
                }
                var ms = Mouse.current;
                if (ms != null && ms.rightButton.wasPressedThisFrame) Cancel();
            }
            if (IsDialogueShowing)
            {
                float dt = Time.unscaledDeltaTime;
                TickDialogueVisuals(dt);
                _dialogueTimer -= dt;
                bool advanceKey = kb != null && (kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame);
                if (advanceKey)
                    HandleDialogueAdvanceInput();
                else if (_dialogueTimer <= 0f)
                    FinishPartnerDialogue();
            }
        }

        // ===== helpers uGUI =====
        private static GameObject NewRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return go;
        }

        /// <summary>Arte da moldura (RawImage esticada) ou cor sólida se a PNG não estiver no projeto.</summary>
        private static Graphic AddFrame(GameObject go, string artPath, Color fallback)
        {
            var tex = LoadArt(artPath);
            if (tex != null)
            {
                var raw = go.AddComponent<RawImage>();
                raw.texture = tex;
                raw.color = Color.white;
                return raw;
            }
            var img = go.AddComponent<Image>();
            img.color = fallback;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(1f, 0.8f, 0.35f, 0.85f);
            o.effectDistance = new Vector2(2f, -2f);
            return img;
        }

        private Text AddText(Transform parent, string name, string text, int size, FontStyle style, Color color, Vector2 pos, Vector2 dims)
        {
            var go = NewRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, dims);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        /// <summary>Capturas: troca para câmera (renderizável num RenderTexture em batchmode).</summary>
        public void UseCameraForCapture(Camera cam)
        {
            EnsureBuilt();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = cam;
            _canvas.planeDistance = 1f;
        }
    }
}
