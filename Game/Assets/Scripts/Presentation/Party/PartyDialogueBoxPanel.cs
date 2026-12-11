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
            catcherBtn.onClick.AddListener(() => AdvanceRequested?.Invoke());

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
            var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = false; hl.childControlHeight = false;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            PartyUiKit.Keycap(hints, "F", 34f);
            HintLabel(hints, "Avançar");
            PartyUiKit.Keycap(hints, "Clique", 34f);
            HintLabel(hints, "  ");
            PartyUiKit.Keycap(hints, "Esc", 34f);
            HintLabel(hints, "Pular");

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

        /// <summary>Mostra uma fala (index/total para o contador).</summary>
        public void ShowLine(Chapter01DialogueLine line, int index, int total)
        {
            if (line == null) return;
            if (!IsOpen) Open();
            CurrentSpeaker = line.Speaker ?? "";
            _fullText = line.Text ?? "";
            _visibleChars = 0f;
            _counterText.text = total > 0 ? $"{index + 1}/{total}" : "";

            bool narrator = line.Speaker == "Crônicas de ANU";
            bool isValerius = IsValeriusLine(line);
            bool isHero = !narrator && !isValerius;

            Texture leftTex = isValerius
                ? (_valeriusTex ?? CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false))
                : null;
            Texture rightTex = isHero
                ? (CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false) ?? _heroTex ?? CharacterPortraitView.LoadPreferred("hero"))
                : null;

            _leftPortrait.gameObject.SetActive(isValerius);
            _rightPortrait.gameObject.SetActive(isHero);
            ApplyPortrait(_leftRaw, _leftFallback, leftTex, "V");
            ApplyPortrait(_rightRaw, _rightFallback, rightTex, string.IsNullOrEmpty(_heroName) ? "K" : _heroName.Substring(0, 1));

            _namePlate.gameObject.SetActive(true);
            _nameText.text = narrator ? "Crônicas de ANU" : CurrentSpeaker;
            Color accent = narrator
                ? GlobalCosmicChatTheme.NarratorAccentIndigo
                : (isValerius ? GlobalCosmicChatTheme.MentorAccentGold : GlobalCosmicChatTheme.HeroAccentCyan);
            _boxChrome?.SetAccent(accent);
            if (_namePlateBorder != null)
                _namePlateBorder.color = new Color(accent.r, accent.g, accent.b, 0.90f);
            _nameText.color = narrator
                ? GlobalCosmicChatTheme.SpeakerGoldText
                : (isValerius ? GlobalCosmicChatTheme.SpeakerGoldText : GlobalCosmicChatTheme.SpeakerCyanText);
            var npRt = _namePlate;
            if (isHero)
            {
                npRt.anchorMin = npRt.anchorMax = new Vector2(1f, 1f);
                npRt.pivot = new Vector2(1f, 0.5f);
                npRt.anchoredPosition = new Vector2(-240f, 0f);
            }
            else if (isValerius)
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
            float l = isValerius ? 250f : 70f, r = isHero ? 250f : 70f;
            if (narrator) { l = 120f; r = 120f; }
            bodyRt.offsetMin = new Vector2(l, 58f);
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

        private void Update()
        {
            if (!IsOpen) return;
            TickTypewriter(Time.unscaledDeltaTime);
            if (Time.unscaledTime - _openedAt < 0.25f) return;
            if (DesktopInputRouter.WasCloseModalPressed())
            {
                SkipRequested?.Invoke();
                return;
            }
            if (DesktopInputRouter.WasInteractOrConfirmPressed())
                AdvanceRequested?.Invoke();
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
