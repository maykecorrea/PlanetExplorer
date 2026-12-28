using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Caixa de diálogo cinematográfica (Diablo IV): faixas de cinema, caixa com a moldura bg_dialogue_box,
    /// retrato 3D vivo SEM moldura de quem fala (Valerius à esquerda, herói à direita, narrador sem retrato), placa com o nome
    /// e texto em máquina de escrever. Clique/F/Enter completa a fala e depois avança; Esc pula o diálogo.
    /// O input do herói fica pausado e o cursor aparece (PartyUiInputGate).
    /// </summary>
    public sealed class PartyDialogueBoxPanel : MonoBehaviour
    {
        public const float CharsPerSecond = 52f;
        public const int SortingOrder = 270;

        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }
        public bool IsTyping => _visibleChars < _fullText.Length;
        public string CurrentSpeaker { get; private set; } = "";
        public string CurrentText => _fullText;

        public event Action AdvanceRequested;
        public event Action SkipRequested;

        private RectTransform _root, _box, _leftPortrait, _rightPortrait, _namePlate;
        private RawImage _leftRaw, _rightRaw;
        private Text _nameText, _bodyText, _counterText, _leftFallback, _rightFallback;
        private GlobalCosmicChatTheme.UguiChatChrome _boxChrome;
        private Image _namePlateBorder;
        private CanvasGroup _group;
        private string _fullText = "";
        private float _visibleChars;
        private float _fade;
        private string _heroName = "Kael";
        private Texture _valeriusTex, _heroTex;

        public void Build(Transform host)
        {
            if (Canvas != null) return;
            Canvas = PartyUiKit.CreateCanvas(host, "PartyDialogueCanvas", SortingOrder);
            _root = PartyUiKit.Stretch(PartyUiKit.Rect(Canvas.transform, "DialogueRoot"));
            _group = _root.gameObject.AddComponent<CanvasGroup>();

            // Clique em qualquer lugar avança (como nos RPGs de console)
            var clickCatcher = PartyUiKit.Solid(_root, "ClickCatcher", new Color(0f, 0f, 0f, 0.001f));
            clickCatcher.raycastTarget = true;
            var catcherBtn = clickCatcher.gameObject.AddComponent<Button>();
            catcherBtn.transition = Selectable.Transition.None;
            catcherBtn.onClick.AddListener(() =>
            {
                if (_hasActiveChoices) { CompleteTyping(); return; }
                AdvanceRequested?.Invoke();
            });

            // Faixas de cinema
            var top = PartyUiKit.Solid(_root, "LetterboxTop", new Color(0f, 0f, 0f, 0.86f));
            PartyUiKit.Place((RectTransform)top.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 92));
            var bottom = PartyUiKit.Solid(_root, "LetterboxBottom", new Color(0f, 0f, 0f, 0.78f));
            PartyUiKit.Place((RectTransform)bottom.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 330));

            // Caixa — Tema Global AAA Cósmico-Obsidiana (corpo preto profundo + sombra/halo CSS + moldura 9-slice)
            _box = PartyUiKit.Place(PartyUiKit.Rect(_root, "DialogueBox"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 46f), new Vector2(1180f, 236f));
            _boxChrome = GlobalCosmicChatTheme.ApplyToUguiBox(
                _box,
                existingBgImage: null,
                accent: GlobalCosmicChatTheme.MentorAccentGold,
                frameInset: -12f,
                framePpuMultiplier: 2.8f,
                compact: false,
                insertBehindChildren: false);

            _bodyText = PartyUiKit.Label(_box, "Body", "", PartyUiKit.BodyFont, 25, GlobalCosmicChatTheme.BodyWhiteText, TextAnchor.UpperLeft);
            // falas longas (a 1ª de Valerius tem ~230 caracteres) encolhem em vez de cortar; o resto invisível do
            // typewriter entra na medida, então o tamanho não "pula" enquanto digita
            _bodyText.resizeTextForBestFit = true;
            _bodyText.resizeTextMinSize = 17;
            _bodyText.resizeTextMaxSize = 25;
            PartyUiKit.Stretch((RectTransform)_bodyText.transform, 250, 58, 250, 46);
            _bodyText.lineSpacing = 1.12f;
            GlobalCosmicChatTheme.StyleUguiText(_bodyText, isSpeaker: false, isHint: false, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);

            _counterText = PartyUiKit.Label(_box, "Counter", "", PartyUiKit.BodyFont, 15, GlobalCosmicChatTheme.HintIceText, TextAnchor.MiddleRight);
            PartyUiKit.Place((RectTransform)_counterText.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -18), new Vector2(120, 26));
            GlobalCosmicChatTheme.StyleUguiText(_counterText, isSpeaker: false, isHint: true);

            // Dicas de tecla (pd-frame-keycap)
            var hints = PartyUiKit.Place(PartyUiKit.Rect(_box, "Hints"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(560f, 40f));
            _hintsRt = hints;
            var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = false; hl.childControlHeight = false;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            PartyUiKit.Keycap(hints, "F", 34f);
            HintLabel(hints, PlanetDiscover.Core.LocalizationCatalog.T("Avançar", "Advance"));
            PartyUiKit.Keycap(hints, PlanetDiscover.Core.LocalizationCatalog.T("Clique", "Click"), 34f);
            HintLabel(hints, "  ");
            PartyUiKit.Keycap(hints, "Esc", 34f);
            HintLabel(hints, PlanetDiscover.Core.LocalizationCatalog.T("Pular", "Skip"));

            _leftPortrait = BuildPortrait(_box, "PortraitLeft", true, out _leftRaw, out _leftFallback);
            _rightPortrait = BuildPortrait(_box, "PortraitRight", false, out _rightRaw, out _rightFallback);

            _namePlate = PartyUiKit.Place(PartyUiKit.Rect(_box, "NamePlate"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(240f, 0f), new Vector2(380f, 52f));
            GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateShadow", GlobalCosmicChatTheme.DeepShadowSprite, new Color(0f, 0f, 0f, 0.85f), -12f);
            _namePlateBorder = GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateBorder", GlobalCosmicChatTheme.RoundedSprite,
                new Color(GlobalCosmicChatTheme.MentorAccentGold.r, GlobalCosmicChatTheme.MentorAccentGold.g, GlobalCosmicChatTheme.MentorAccentGold.b, 0.90f), -2f);
            GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateBody", GlobalCosmicChatTheme.DeepBlackCssBodySprite, Color.white, 0f);
            _nameText = PartyUiKit.Label(_namePlate, "Name", "", PartyUiKit.TitleFont, 22, GlobalCosmicChatTheme.SpeakerGoldText, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_nameText.transform, 24, 2, 24, 2);
            GlobalCosmicChatTheme.StyleUguiText(_nameText, isSpeaker: true);

            Canvas.gameObject.SetActive(false);
        }

        private static void HintLabel(Transform parent, string s)
        {
            var t = PartyUiKit.Label(parent, "H", s, PartyUiKit.BodyFont, 15, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            ((RectTransform)t.transform).sizeDelta = new Vector2(s.Trim().Length == 0 ? 10 : 12 + s.Length * 9, 34);
        }

        /// <summary>
        /// Retrato SEM moldura (regra do Mayke): o busto renderizado da malha do próprio personagem, com fundo
        /// transparente, recortado com borda suave (RectMask2D com softness) — nada de caixa/quadro em volta.
        /// </summary>
        private static RectTransform BuildPortrait(RectTransform box, string name, bool left, out RawImage raw, out Text fallback)
        {
            var rt = PartyUiKit.Place(PartyUiKit.Rect(box, name),
                new Vector2(left ? 0f : 1f, 0.5f), new Vector2(left ? 0f : 1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(left ? 118f : -118f, 30f), new Vector2(236f, 252f));
            var mask = rt.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(10, 46);
            var inner = PartyUiKit.Stretch(PartyUiKit.Rect(rt, "Inner"));
            raw = inner.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = Color.white;
            fallback = PartyUiKit.Label(inner, "Initial", "", PartyUiKit.TitleFont, 72, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)fallback.transform);
            return rt;
        }

        /// <summary>A fala é do Valerius? (chave de retrato da história "valerius_korr", id do parceiro ou o nome.)</summary>
        public static bool IsValeriusLine(Chapter01DialogueLine line)
        {
            if (line == null || line.Speaker == "Crônicas de ANU") return false;
            string k = line.PortraitKey ?? "";
            return k == PartyCompanionIds.ValeriusLegendaryId || k == ValeriusStoryPortraitKey
                   || (line.Speaker ?? "").StartsWith("Valerius", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Chave de retrato usada pelas falas da história (Chapter01KharDunState).</summary>
        public const string ValeriusStoryPortraitKey = "valerius_korr";

        public RawImage LeftPortraitImage => _leftRaw;
        public RawImage RightPortraitImage => _rightRaw;
        public RectTransform LeftPortrait => _leftPortrait;
        public RectTransform RightPortrait => _rightPortrait;

        public void SetPortraits(Texture valerius, Texture hero, string heroName)
        {
            _valeriusTex = valerius;
            _heroTex = hero;
            if (!string.IsNullOrWhiteSpace(heroName)) _heroName = heroName;
        }

        private float _openedAt;

        /// <summary>Capturas/testes em EditMode: termina o fade de entrada.</summary>
        public void SnapVisible()
        {
            _fade = 1f;
            if (_group != null) _group.alpha = 1f;
        }

        public void Open()
        {
            _openedAt = Time.unscaledTime; // a tecla que fechou o vídeo/abriu o encontro não avança nem pula a 1ª fala
            IsOpen = true;
            Canvas.gameObject.SetActive(true);
            _fade = 0f;
            _group.alpha = 0f;
            PartyUiInputGate.Set("dialogue", true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            VoiceLineService.Instance?.Stop();
            Canvas.gameObject.SetActive(false);
            PartyUiInputGate.Set("dialogue", false);
        }

        private static bool IsHeroLine(Chapter01DialogueLine line, string heroName)
        {
            if (line == null) return false;
            string k = (line.PortraitKey ?? "").Trim();
            if (string.Equals(k, "hero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(k, "protagonist", StringComparison.OrdinalIgnoreCase)
                || string.Equals(k, "player", StringComparison.OrdinalIgnoreCase))
                return true;
            if (IsValeriusLine(line)) return false;
            if (!string.IsNullOrEmpty(k)) return false;
            string sp = (line.Speaker ?? "").Trim();
            if (string.IsNullOrEmpty(sp)) return false;
            if (!string.IsNullOrEmpty(heroName) && sp.StartsWith(heroName, StringComparison.OrdinalIgnoreCase)) return true;
            return sp.StartsWith("Kael", StringComparison.OrdinalIgnoreCase)
                || sp.StartsWith("Aelira", StringComparison.OrdinalIgnoreCase)
                || sp.StartsWith("Herói", StringComparison.OrdinalIgnoreCase)
                || sp.StartsWith("Hero", StringComparison.OrdinalIgnoreCase);
        }

        private Transform _choicesRoot;
        private Transform _choicesVerticalRoot;
        private RectTransform _hintsRt;
        private bool _hasActiveChoices;

        /// <summary>
        /// Abre o modal cinematográfico AAA do Koor com botões de escolha (usado em diálogos interativos das Fases 3–6 e NPCs):
        /// retrato sem moldura à esquerda, placa flutuante de nome, máquina de escrever anti-pulo (52 chars/s), voz e botões
        /// estilizados logo abaixo do texto. Quando há 3 ou mais escolhas, empilha verticalmente para evitar truncamento.
        /// </summary>
        public void ShowInteractiveDialogue(
            string speaker,
            string portraitKey,
            string body,
            System.Collections.Generic.IList<(string Label, Action OnClick)> choices,
            Action onClose,
            string closeLabel = null)
        {
            if (!IsOpen) Open();
            EnsureChoicesRoot();
            ClearChoices();

            int choiceCount = choices != null ? choices.Count : 0;
            bool hasChoices = choiceCount > 0;
            bool useVerticalStack = choiceCount >= 3;
            int totalButtons = choiceCount + 1;
            const float vBtnHeight = 36f;
            const float vBtnSpacing = 6f;
            float vStackHeight = useVerticalStack ? (totalButtons * vBtnHeight + (totalButtons - 1) * vBtnSpacing) : 48f;
            float choicesAreaHeight = useVerticalStack ? (vStackHeight + 24f) : 78f;

            _hasActiveChoices = true;
            _onInteractiveClosed = onClose;
            if (_box != null)
            {
                float boxH = useVerticalStack
                    ? Mathf.Max(360f, 224f + vStackHeight)
                    : (hasChoices ? 328f : 268f);
                _box.sizeDelta = new Vector2(1180f, boxH);
            }

            if (useVerticalStack && _choicesVerticalRoot != null)
            {
                var vrt = (RectTransform)_choicesVerticalRoot;
                vrt.offsetMin = new Vector2(250f, 14f);
                vrt.offsetMax = new Vector2(-46f, 14f + vStackHeight);
            }

            var line = new Chapter01DialogueLine
            {
                Speaker = speaker ?? "",
                PortraitKey = portraitKey ?? "",
                Text = body ?? ""
            };
            ShowLineInternal(line, 0, 0, hasChoicesArea: true, choicesAreaBottomPad: choicesAreaHeight);

            Transform activeParent = useVerticalStack ? _choicesVerticalRoot : _choicesRoot;
            if (choices != null)
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    var captured = choices[i].OnClick;
                    AddChoiceButton(activeParent, choices[i].Label, () => captured?.Invoke(), isClose: false, isStacked: useVerticalStack);
                }
            }
            AddChoiceButton(
                activeParent,
                string.IsNullOrEmpty(closeLabel) ? PlanetDiscover.Core.LocalizationCatalog.T("Fechar [Esc]", "Close [Esc]") : closeLabel,
                () => { Close(); onClose?.Invoke(); },
                isClose: true,
                isStacked: useVerticalStack);

            if (_choicesRoot != null) _choicesRoot.gameObject.SetActive(!useVerticalStack);
            if (_choicesVerticalRoot != null) _choicesVerticalRoot.gameObject.SetActive(useVerticalStack);
            if (_hintsRt != null) _hintsRt.gameObject.SetActive(false);
        }

        private void EnsureChoicesRoot()
        {
            if (_box == null) return;
            if (_choicesRoot == null)
            {
                var go = new GameObject("InteractiveChoices", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                go.transform.SetParent(_box, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.offsetMin = new Vector2(250f, 18f);
                rt.offsetMax = new Vector2(-46f, 66f);
                var hlg = go.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 12f;
                hlg.childAlignment = TextAnchor.MiddleRight;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = true;
                _choicesRoot = go.transform;
                go.SetActive(false);
            }
            if (_choicesVerticalRoot == null)
            {
                var go = new GameObject("InteractiveChoicesVertical", typeof(RectTransform), typeof(VerticalLayoutGroup));
                go.transform.SetParent(_box, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.offsetMin = new Vector2(250f, 14f);
                rt.offsetMax = new Vector2(-46f, 176f);
                var vlg = go.GetComponent<VerticalLayoutGroup>();
                vlg.spacing = 6f;
                vlg.childAlignment = TextAnchor.LowerCenter;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
                _choicesVerticalRoot = go.transform;
                go.SetActive(false);
            }
        }

        private void ClearChoices()
        {
            if (_choicesRoot != null)
            {
                for (int i = _choicesRoot.childCount - 1; i >= 0; i--)
                    Destroy(_choicesRoot.GetChild(i).gameObject);
            }
            if (_choicesVerticalRoot != null)
            {
                for (int i = _choicesVerticalRoot.childCount - 1; i >= 0; i--)
                    Destroy(_choicesVerticalRoot.GetChild(i).gameObject);
            }
        }

        private void AddChoiceButton(Transform parent, string label, Action onClick, bool isClose, bool isStacked)
        {
            if (parent == null) return;
            var go = new GameObject("ChoiceBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            if (isStacked)
            {
                le.minWidth = 240f;
                le.minHeight = 36f;
                le.preferredHeight = 36f;
                le.flexibleWidth = 1f;
            }
            else
            {
                le.minWidth = isClose ? 154f : 200f;
                le.preferredHeight = 44f;
                le.flexibleWidth = isClose ? 0f : 1f;
            }
            var img = go.GetComponent<Image>();
            img.color = isClose ? new Color(0.16f, 0.06f, 0.09f, 0.94f) : new Color(0.06f, 0.14f, 0.26f, 0.96f);
            var outl = go.AddComponent<Outline>();
            outl.effectColor = isClose ? new Color(0.88f, 0.36f, 0.44f, 0.85f) : new Color(0.94f, 0.78f, 0.36f, 0.88f);
            outl.effectDistance = new Vector2(1.5f, -1.5f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var lbl = PartyUiKit.Label(go.transform, "Lbl", label ?? "", PartyUiKit.BodyFont, isStacked ? 15 : 16,
                isClose ? new Color(1.00f, 0.86f, 0.88f, 1f) : new Color(1.00f, 0.96f, 0.84f, 1f),
                TextAnchor.MiddleCenter, FontStyle.Bold);
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 11;
            lbl.resizeTextMaxSize = isStacked ? 15 : 16;
            PartyUiKit.Stretch((RectTransform)lbl.transform, 14, 2, 14, 2);
        }

        /// <summary>Mostra uma fala (index/total para o contador).</summary>
        public void ShowLine(Chapter01DialogueLine line, int index, int total)
        {
            _hasActiveChoices = false;
            if (_choicesRoot != null) _choicesRoot.gameObject.SetActive(false);
            if (_choicesVerticalRoot != null) _choicesVerticalRoot.gameObject.SetActive(false);
            if (_hintsRt != null) _hintsRt.gameObject.SetActive(true);
            if (_box != null) _box.sizeDelta = new Vector2(1180f, 236f);
            ShowLineInternal(line, index, total, hasChoicesArea: false);
        }

        private void ShowLineInternal(Chapter01DialogueLine line, int index, int total, bool hasChoicesArea, float choicesAreaBottomPad = 78f)
        {
            if (line == null) return;
            if (!IsOpen) Open();
            CurrentSpeaker = line.Speaker ?? "";
            _fullText = line.Text ?? "";
            _visibleChars = 0f;
            _counterText.text = total > 0 ? $"{index + 1}/{total}" : "";

            bool narrator = string.Equals(line.Speaker, "Crônicas de ANU", StringComparison.OrdinalIgnoreCase)
                || string.Equals(line.Speaker, "Chronicles of ANU", StringComparison.OrdinalIgnoreCase)
                || string.Equals(line.PortraitKey, "narrator", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(line.Speaker);
            bool isValerius = IsValeriusLine(line);
            bool isHero = !narrator && IsHeroLine(line, _heroName);
            bool isNpcLeft = !narrator && !isHero;

            Texture leftTex = isNpcLeft
                ? (isValerius && _valeriusTex != null
                    ? _valeriusTex
                    : CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false))
                : null;
            Texture rightTex = isHero
                ? (CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false) ?? _heroTex ?? CharacterPortraitView.LoadPreferred("hero"))
                : null;

            _leftPortrait.gameObject.SetActive(isNpcLeft);
            _rightPortrait.gameObject.SetActive(isHero);
            string npcInit = !string.IsNullOrWhiteSpace(CurrentSpeaker) ? CurrentSpeaker.Trim().Substring(0, 1).ToUpperInvariant() : "V";
            ApplyPortrait(_leftRaw, _leftFallback, leftTex, npcInit);
            ApplyPortrait(_rightRaw, _rightFallback, rightTex, string.IsNullOrEmpty(_heroName) ? "K" : _heroName.Substring(0, 1));

            _namePlate.gameObject.SetActive(true);
            _nameText.text = narrator ? PlanetDiscover.Core.LocalizationCatalog.T("Crônicas de ANU", "Chronicles of ANU") : CurrentSpeaker;
            Color accent = narrator
                ? GlobalCosmicChatTheme.NarratorAccentIndigo
                : (isNpcLeft ? GlobalCosmicChatTheme.MentorAccentGold : GlobalCosmicChatTheme.HeroAccentCyan);
            _boxChrome?.SetAccent(accent);
            if (_namePlateBorder != null)
                _namePlateBorder.color = new Color(accent.r, accent.g, accent.b, 0.90f);
            _nameText.color = narrator
                ? GlobalCosmicChatTheme.SpeakerGoldText
                : (isNpcLeft ? GlobalCosmicChatTheme.SpeakerGoldText : GlobalCosmicChatTheme.SpeakerCyanText);
            var npRt = _namePlate;
            if (isHero)
            {
                npRt.anchorMin = npRt.anchorMax = new Vector2(1f, 1f);
                npRt.pivot = new Vector2(1f, 0.5f);
                npRt.anchoredPosition = new Vector2(-240f, 0f);
            }
            else if (isNpcLeft)
            {
                npRt.anchorMin = npRt.anchorMax = new Vector2(0f, 1f);
                npRt.pivot = new Vector2(0f, 0.5f);
                npRt.anchoredPosition = new Vector2(240f, 0f);
            }
            else
            {
                npRt.anchorMin = npRt.anchorMax = new Vector2(0.5f, 1f);
                npRt.pivot = new Vector2(0.5f, 0.5f);
                npRt.anchoredPosition = Vector2.zero;
            }

            var bodyRt = (RectTransform)_bodyText.transform;
            float l = isNpcLeft ? 250f : 70f, r = isHero ? 250f : 70f;
            if (narrator) { l = 120f; r = 120f; }
            float bottomPad = hasChoicesArea ? choicesAreaBottomPad : 58f;
            bodyRt.offsetMin = new Vector2(l, bottomPad);
            bodyRt.offsetMax = new Vector2(-r, -46f);
            _bodyText.fontStyle = narrator ? FontStyle.Italic : FontStyle.Normal;
            _bodyText.alignment = narrator ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            _bodyText.color = GlobalCosmicChatTheme.BodyWhiteText;
            _bodyText.text = "";

            if (Application.isPlaying)
            {
                bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                string charId = VoiceLineService.ResolveCharacterId(line.Speaker, line.PortraitKey, heroIsFemale);
                VoiceLineService.EnsureGlobal()?.PlayLine(charId, line.Text, line.VideoCueId);
            }
        }

        private static void ApplyPortrait(RawImage raw, Text fallback, Texture tex, string initial)
        {
            CharacterPortraitView.ApplyUnstretched(raw, tex);
            raw.color = tex != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            fallback.text = tex != null ? "" : initial;
        }

        /// <summary>Completa a fala que está sendo digitada (1º clique) — devolve true se havia texto pendente.</summary>
        public bool CompleteTyping()
        {
            if (!IsTyping) return false;
            _visibleChars = _fullText.Length;
            _bodyText.text = _fullText;
            return true;
        }

        public void TickTypewriter(float dt)
        {
            if (!IsOpen) return;
            if (_fade < 1f)
            {
                _fade = Mathf.Min(1f, _fade + dt / 0.18f);
                _group.alpha = _fade;
            }
            _boxChrome?.TickPulse(Time.unscaledTime, _fade);
            if (_visibleChars < _fullText.Length)
            {
                _visibleChars = Mathf.Min(_fullText.Length, _visibleChars + dt * CharsPerSecond);
                int n = Mathf.FloorToInt(_visibleChars);
                // a parte que ainda não apareceu ocupa espaço invisível: as linhas não pulam durante a digitação
                _bodyText.text = n >= _fullText.Length ? _fullText
                    : _fullText.Substring(0, n) + "<color=#00000000>" + _fullText.Substring(n) + "</color>";
            }
        }

        private Action _onInteractiveClosed;

        private void Update()
        {
            if (!IsOpen) return;
            TickTypewriter(Time.unscaledDeltaTime);
            if (Time.unscaledTime - _openedAt < 0.25f) return;
            if (DesktopInputRouter.WasCloseModalPressed())
            {
                if (_hasActiveChoices)
                {
                    var cb = _onInteractiveClosed;
                    _onInteractiveClosed = null;
                    Close();
                    cb?.Invoke();
                    return;
                }
                SkipRequested?.Invoke();
                return;
            }
            if (DesktopInputRouter.WasInteractOrConfirmPressed())
            {
                if (_hasActiveChoices) { CompleteTyping(); return; }
                AdvanceRequested?.Invoke();
            }
        }

        private void OnDisable()
        {
            if (IsOpen)
            {
                VoiceLineService.Instance?.Stop();
                PartyUiInputGate.Set("dialogue", false);
            }
        }
    }
}
