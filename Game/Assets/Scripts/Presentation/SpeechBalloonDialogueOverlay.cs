using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Overlay unificado de diálogo cinematográfico AAA no padrão oficial do diálogo do Koor
    /// (<see cref="PartyDialogueBoxPanel"/> + <see cref="GlobalCosmicChatTheme"/>):
    /// faixas de cinema, caixa cósmica inferior 1180×236 com fundo nebulosa + moldura 9-slice + crista estelar,
    /// placa flutuante com o nome do falante (NPC/Mentor/Anão à esquerda em ouro; Herói à direita em ciano; Narrador ao centro),
    /// retrato sem moldura com recorte suave (<c>RectMask2D</c>), máquina de escrever anti-pulo (52 chars/s),
    /// contador 1/N, dicas de teclas ([F] Avançar [Clique] · [Esc] Pular) e voz sincronizada.
    /// Mantém a API pública histórica (<c>Ensure</c>, <c>Begin</c>, <c>AdvanceLine</c>, <c>SkipAll</c>,
    /// <c>ForceLayoutForCapture</c>, <c>Simulate</c>, <c>AnyActive</c>) para compatibilidade com cenas e testes.
    /// </summary>
    public sealed class SpeechBalloonDialogueOverlay : MonoBehaviour
    {
        public const string RootName = "SpeechBalloonDialogueCanvas";
        public const string CustomBalloonFrameResourcePath = GlobalCosmicChatTheme.BalloonFrameResourcePath;
        public const string CustomPortraitFrameResourcePath = GlobalCosmicChatTheme.PortraitFrameResourcePath;
        public const int SortingOrder = PartyDialogueBoxPanel.SortingOrder;

        /// <summary>Algum diálogo cinematográfico está aberto (o mapa trava o input enquanto isso).</summary>
        public static bool AnyActive { get; private set; }

        public bool IsActive => _seq != null && !_seq.IsFinished;
        public SpeechBalloonSequence Sequence => _seq;

        /// <summary>Terminou (true = pulado com Esc). Dispara uma vez por diálogo.</summary>
        public event Action<bool> Finished;

        private SpeechBalloonSequence _seq;
        private Action<bool> _onFinished;
        private Canvas _canvas;
        private CanvasGroup _group;
        private RectTransform _root, _box, _leftPortrait, _rightPortrait, _namePlate;
        private RawImage _leftRaw, _rightRaw;
        private Text _nameText, _bodyText, _counterText, _leftFallback, _rightFallback;
        private Text _advanceHintText, _clickKeyText, _skipHintText;
        private GlobalCosmicChatTheme.UguiChatChrome _boxChrome;
        private Image _namePlateBorder;
        private RectTransform _barTop, _barBottom;

        private string _heroName = "Kael";
        private string _fullText = "";
        private string _expectedNameText = "";
        private string _expectedBodyText = "";
        private bool _preLocalized;
        private GameLanguage? _appliedFontLanguage;
        private int _shownIndex = -1;
        private float _fade;
        private float _barsT;
        private int _ignoreInputFrames;
        private string _invulnerableOwnerId;
        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;
        private string InvulnerableOwnerId => _invulnerableOwnerId ??= $"speech-balloon-dialogue-{Unity67IdCompat.LegacyInstanceId(this)}";

        private void ReleaseInvulnerability()
        {
            if (_invulnerableOwnerId != null)
                InvulnerabilityGuard.Release(_invulnerableOwnerId);
        }

        public static SpeechBalloonDialogueOverlay Ensure(Transform owner)
        {
            var existing = owner != null ? owner.GetComponentInChildren<SpeechBalloonDialogueOverlay>(true) : null;
            if (existing != null) return existing;
            var go = new GameObject(RootName);
            if (owner != null) go.transform.SetParent(owner, false);
            return go.AddComponent<SpeechBalloonDialogueOverlay>();
        }

        /// <summary>
        /// Abre o diálogo unificado no modal inferior cinematográfico do Koor.
        /// <paramref name="headAnchor"/> é aceito por compatibilidade de assinatura.
        /// </summary>
        public void Begin(IList<Chapter01DialogueLine> lines, Func<EncounterSpeakerRole, Vector3?> headAnchor, Camera cam,
            Action<bool> onFinished, bool captureCamera = false, bool preLocalized = false)
        {
            BuildUi(captureCamera ? cam : null);
            _preLocalized = preLocalized;
            _expectedNameText = "";
            _expectedBodyText = "";
            _onFinished = onFinished;
            _seq = new SpeechBalloonSequence(lines);
            _seq.Start();
            _shownIndex = -1;
            _ignoreInputFrames = 2;
            _fade = 0f;
            _barsT = 0f;
            _heroName = GameSettingsManager.HeroGender == HeroProtagonistGender.Female ? "Aelira" : "Kael";
            if (_seq.IsFinished) { Complete(false); return; }
            _canvas.gameObject.SetActive(true);
            AnyActive = true;
            PartyUiInputGate.Set("speech_dialogue", true);
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.IntroDialogue, persistAcrossScenes: false);
            Canvas.willRenderCanvases -= HandleWillRenderCanvases;
            if (_preLocalized)
                Canvas.willRenderCanvases += HandleWillRenderCanvases;
            try
            {
                Refresh(0f);
            }
            catch
            {
                Canvas.willRenderCanvases -= HandleWillRenderCanvases;
                _preLocalized = false;
                AnyActive = false;
                VoiceLineService.Instance?.Stop();
                PartyUiInputGate.Set("speech_dialogue", false);
                _seq?.Skip();
                if (_canvas != null) _canvas.gameObject.SetActive(false);
                ReleaseInvulnerability();
                throw;
            }
        }

        /// <summary>Avança em 2 passos (1º completa a digitação da fala; 2º vai para a próxima fala).</summary>
        public void AdvanceLine()
        {
            if (!IsActive) return;
            if (_seq.Advance()) Complete(false);
            else Refresh(0f);
        }

        public void SkipAll()
        {
            if (IsActive && _seq.Skip()) Complete(true);
        }

        /// <summary>Capturas em batch (sem player loop): reaplica o CanvasScaler e estabiliza o fade.</summary>
        public void ForceLayoutForCapture()
        {
            if (_canvas == null) return;
            _fade = 1f;
            if (_group != null) _group.alpha = 1f;
            var scaler = _canvas.GetComponent<CanvasScaler>();
            if (scaler != null) { scaler.enabled = false; scaler.enabled = true; }
            Canvas.ForceUpdateCanvases();
            if (IsActive) Refresh(0f);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Simula tempo (capturas em batch e testes EditMode).</summary>
        public void Simulate(float dt)
        {
            if (!IsActive) return;
            _seq.Tick(dt);
            _barsT += dt;
            Refresh(dt);
        }

        private void Update()
        {
            if (!IsActive) return;
            float dt = Time.unscaledDeltaTime;
            if (_ignoreInputFrames > 0) _ignoreInputFrames--;
            else
            {
                if (SkipPressed()) { SkipAll(); return; }
                if (AdvancePressed()) { AdvanceLine(); if (!IsActive) return; }
            }
            _seq.Tick(dt);
            _barsT += dt;
            Refresh(dt);
        }

        private static bool SkipPressed()
        {
            if (DesktopInputRouter.WasCloseModalPressed()) return true;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && (gp.buttonEast.wasPressedThisFrame || gp.startButton.wasPressedThisFrame);
        }

        private static bool AdvancePressed()
        {
            if (DesktopInputRouter.WasInteractOrConfirmPressed()) return true;
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                               kb.spaceKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasPressedThisFrame;
        }

        private void HandleWillRenderCanvases()
        {
            if (!_preLocalized || !IsActive) return;
            if (_nameText != null && !string.Equals(_nameText.text, _expectedNameText, StringComparison.Ordinal))
                _nameText.text = _expectedNameText;
            if (_bodyText != null && !string.Equals(_bodyText.text, _expectedBodyText, StringComparison.Ordinal))
                _bodyText.text = _expectedBodyText;
        }

        private void Complete(bool skipped)
        {
            Canvas.willRenderCanvases -= HandleWillRenderCanvases;
            _preLocalized = false;
            AnyActive = false;
            VoiceLineService.Instance?.Stop();
            PartyUiInputGate.Set("speech_dialogue", false);
            ReleaseInvulnerability();
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            var cb = _onFinished;
            _onFinished = null;
            cb?.Invoke(skipped);
            Finished?.Invoke(skipped);
        }

        private void OnDisable()
        {
            Canvas.willRenderCanvases -= HandleWillRenderCanvases;
            _preLocalized = false;
            if (IsActive)
            {
                AnyActive = false;
                VoiceLineService.Instance?.Stop();
                PartyUiInputGate.Set("speech_dialogue", false);
                _seq.Skip();
                if (_canvas != null) _canvas.gameObject.SetActive(false);
            }
            ReleaseInvulnerability();
        }

        private void OnDestroy()
        {
            Canvas.willRenderCanvases -= HandleWillRenderCanvases;
            _preLocalized = false;
            if (IsActive)
            {
                AnyActive = false;
                VoiceLineService.Instance?.Stop();
                PartyUiInputGate.Set("speech_dialogue", false);
                _seq?.Skip();
            }
            ReleaseInvulnerability();
        }

        private static bool IsHeroRole(Chapter01DialogueLine line, EncounterSpeakerRole role)
        {
            if (line == null) return false;
            string key = (line.PortraitKey ?? "").Trim();
            if (string.Equals(key, "hero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "protagonist", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "player", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrEmpty(key)
                && !string.Equals(key, "narrator", StringComparison.OrdinalIgnoreCase))
                return false;
            return role == EncounterSpeakerRole.Hero;
        }

        private void Refresh(float dt)
        {
            var line = _seq?.Current;
            if (line == null) return;

            GameLanguage activeLang = GameSettingsManager.CurrentLanguage;
            ApplyLanguageFonts(activeLang);
            string localizedNarrator = LocalizationCatalog.T("Crônicas de ANU", "Chronicles of ANU", activeLang);

            var role = ValeriusEncounterDialogue.RoleOf(line);
            bool narrator = role == EncounterSpeakerRole.Narrator
                || string.Equals((line.PortraitKey ?? "").Trim(), "narrator", StringComparison.OrdinalIgnoreCase)
                || string.Equals(line.Speaker, "Crônicas de ANU", StringComparison.OrdinalIgnoreCase)
                || string.Equals(line.Speaker, "Chronicles of ANU", StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(localizedNarrator)
                    && string.Equals(line.Speaker, localizedNarrator, StringComparison.OrdinalIgnoreCase));
            bool isHero = !narrator && IsHeroRole(line, role);
            bool isNpcLeft = !narrator && !isHero;

            if (_shownIndex != _seq.Index)
            {
                _shownIndex = _seq.Index;
                _fullText = line.Text ?? "";
                int total = _seq.Count;
                _counterText.text = total > 0 ? $"{_seq.Index + 1}/{total}" : "";

                Texture leftTex = isNpcLeft
                    ? CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false)
                    : null;
                Texture rightTex = isHero
                    ? (CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false)
                        ?? CharacterPortraitView.LoadPreferred("hero"))
                    : null;

                _leftPortrait.gameObject.SetActive(isNpcLeft);
                _rightPortrait.gameObject.SetActive(isHero);
                string npcInitial = !string.IsNullOrWhiteSpace(line.Speaker) ? line.Speaker.Trim().Substring(0, 1).ToUpperInvariant() : "N";
                string heroInitial = !string.IsNullOrWhiteSpace(_heroName) ? _heroName.Substring(0, 1).ToUpperInvariant() : "K";
                ApplyPortrait(_leftRaw, _leftFallback, leftTex, npcInitial);
                ApplyPortrait(_rightRaw, _rightFallback, rightTex, heroInitial);

                _namePlate.gameObject.SetActive(true);
                _expectedNameText = narrator ? localizedNarrator : (line.Speaker ?? "");
                _nameText.text = _expectedNameText;
                Color accent = narrator
                    ? GlobalCosmicChatTheme.NarratorAccentIndigo
                    : (isNpcLeft ? GlobalCosmicChatTheme.MentorAccentGold : GlobalCosmicChatTheme.HeroAccentCyan);
                _boxChrome?.SetAccent(accent);
                if (_namePlateBorder != null)
                    _namePlateBorder.color = new Color(accent.r, accent.g, accent.b, 0.90f);
                _nameText.color = narrator
                    ? GlobalCosmicChatTheme.SpeakerGoldText
                    : (isNpcLeft ? GlobalCosmicChatTheme.SpeakerGoldText : GlobalCosmicChatTheme.SpeakerCyanText);

                if (isHero)
                {
                    _namePlate.anchorMin = _namePlate.anchorMax = new Vector2(1f, 1f);
                    _namePlate.pivot = new Vector2(1f, 0.5f);
                    _namePlate.anchoredPosition = new Vector2(-240f, 0f);
                }
                else if (isNpcLeft)
                {
                    _namePlate.anchorMin = _namePlate.anchorMax = new Vector2(0f, 1f);
                    _namePlate.pivot = new Vector2(0f, 0.5f);
                    _namePlate.anchoredPosition = new Vector2(240f, 0f);
                }
                else
                {
                    _namePlate.anchorMin = _namePlate.anchorMax = new Vector2(0.5f, 1f);
                    _namePlate.pivot = new Vector2(0.5f, 0.5f);
                    _namePlate.anchoredPosition = Vector2.zero;
                }

                var bodyRt = (RectTransform)_bodyText.transform;
                float l = isNpcLeft ? 250f : 70f;
                float r = isHero ? 250f : 70f;
                if (narrator) { l = 120f; r = 120f; }
                bodyRt.offsetMin = new Vector2(l, 58f);
                bodyRt.offsetMax = new Vector2(-r, -46f);
                _bodyText.fontStyle = narrator ? FontStyle.Italic : FontStyle.Normal;
                _bodyText.alignment = narrator ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
                _bodyText.color = GlobalCosmicChatTheme.BodyWhiteText;

                if (Application.isPlaying)
                {
                    bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                    string charId = VoiceLineService.ResolveCharacterId(line.Speaker, line.PortraitKey, heroIsFemale);
                    VoiceLineService.EnsureGlobal()?.PlayLine(charId, line.Text, line.VideoCueId);
                }
            }
            else if (_preLocalized && _nameText != null && !string.Equals(_nameText.text, _expectedNameText, StringComparison.Ordinal))
            {
                _nameText.text = _expectedNameText;
            }

            if (_fade < 1f)
            {
                _fade = Mathf.Min(1f, _fade + Mathf.Max(dt, 0.001f) / 0.18f);
                if (_group != null) _group.alpha = _fade;
            }
            _boxChrome?.TickPulse(Time.unscaledTime, _fade);

            float bars = Mathf.Clamp01(_barsT / 0.28f);
            if (_barTop != null) _barTop.sizeDelta = new Vector2(0f, 92f * bars);
            if (_barBottom != null) _barBottom.sizeDelta = new Vector2(0f, 330f * bars);

            // Typewriter anti-pulo idêntico ao diálogo do Koor (PartyDialogueBoxPanel)
            int vis = Mathf.Clamp(_seq.VisibleChars, 0, _fullText.Length);
            _expectedBodyText = vis >= _fullText.Length
                ? _fullText
                : _fullText.Substring(0, vis) + "<color=#00000000>" + _fullText.Substring(vis) + "</color>";
            _bodyText.text = _expectedBodyText;
        }

        private void ApplyLanguageFonts(GameLanguage lang)
        {
            if (_appliedFontLanguage == lang) return;
            _appliedFontLanguage = lang;

            Font titleFont = ResolveFontForLanguage(lang, PartyUiKit.TitleFont);
            Font bodyFont = ResolveFontForLanguage(lang, PartyUiKit.BodyFont);

            if (_nameText != null) _nameText.font = titleFont;
            if (_leftFallback != null) _leftFallback.font = titleFont;
            if (_rightFallback != null) _rightFallback.font = titleFont;
            if (_bodyText != null) _bodyText.font = bodyFont;
            if (_advanceHintText != null) _advanceHintText.font = bodyFont;
            if (_clickKeyText != null) _clickKeyText.font = bodyFont;
            if (_skipHintText != null) _skipHintText.font = bodyFont;

            var (advanceLabel, clickLabel, skipLabel) = GetHintLabels(lang);
            ApplyHintLabel(_advanceHintText, advanceLabel, lang);
            ApplyClickKeycap(_clickKeyText, clickLabel, lang);
            ApplyHintLabel(_skipHintText, skipLabel, lang);

            var hintsRt = _advanceHintText != null
                ? _advanceHintText.transform.parent as RectTransform
                : (_skipHintText != null ? _skipHintText.transform.parent as RectTransform : null);
            if (hintsRt != null)
                LayoutRebuilder.MarkLayoutForRebuild(hintsRt);
        }

        private static (string advance, string click, string skip) GetHintLabels(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return ("Next", "Click", "Skip");
                case GameLanguage.PT: return ("Avançar", "Clique", "Saltar");
                case GameLanguage.FR: return ("Suivant", "Clic", "Passer");
                case GameLanguage.AL: return ("Weiter", "Klick", "Überspr.");
                case GameLanguage.CH: return ("继续", "点击", "跳过");
                case GameLanguage.AR: return ("التالي", "انقر", "تخطي");
                default: return ("Avançar", "Clique", "Pular");
            }
        }

        private static float MeasureHintLabelWidth(string text, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) return 10f;
            float perChar = lang == GameLanguage.CH ? 18f : (lang == GameLanguage.AR ? 12f : 10f);
            return Mathf.Max(56f, 16f + text.Length * perChar);
        }

        private static float MeasureHintKeycapWidth(string text, GameLanguage lang, float minWidth = 34f)
        {
            if (string.IsNullOrEmpty(text)) return minWidth;
            float perChar = lang == GameLanguage.CH ? 18f : (lang == GameLanguage.AR ? 13f : 11f);
            return Mathf.Max(minWidth, 20f + text.Length * perChar);
        }

        private static void ApplyHintLabel(Text label, string text, GameLanguage lang)
        {
            if (label == null) return;
            label.text = text;
            var rt = label.transform as RectTransform;
            if (rt != null)
                rt.sizeDelta = new Vector2(MeasureHintLabelWidth(text, lang), 34f);
        }

        private static void ApplyClickKeycap(Text clickText, string text, GameLanguage lang)
        {
            if (clickText == null) return;
            clickText.text = text;
            var pillRt = clickText.transform.parent as RectTransform;
            if (pillRt == null) return;
            float width = MeasureHintKeycapWidth(text, lang, 34f);
            pillRt.sizeDelta = new Vector2(width, 34f);
            var le = pillRt.GetComponent<LayoutElement>();
            if (le != null)
                le.preferredWidth = width;
        }

        private static Font ResolveFontForLanguage(GameLanguage lang, Font latinFallback)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                    _cachedCjkFont = TryCreateOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" }, 24);
                return _cachedCjkFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                    _cachedArabicFont = TryCreateOsFont(new[] { "Segoe UI", "Tahoma", "Noto Sans Arabic", "DejaVu Sans", "Arial" }, 24);
                return _cachedArabicFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return latinFallback ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Font TryCreateOsFont(string[] candidates, int size)
        {
            try
            {
                var font = Font.CreateDynamicFontFromOSFont(candidates, size);
                if (font != null) return font;
            }
            catch
            {
                // Ambiente headless/CI sem fontes OS registradas cai com segurança em LegacyRuntime.ttf
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void BuildUi(Camera captureCam)
        {
            if (_canvas == null)
            {
                _canvas = PartyUiKit.CreateCanvas(transform, "UnifiedDialogueCanvas", SortingOrder);
                _root = PartyUiKit.Stretch(PartyUiKit.Rect(_canvas.transform, "DialogueRoot"));
                _group = _root.gameObject.AddComponent<CanvasGroup>();

                // Clique em qualquer lugar completa/avança a fala (mesma lógica do Koor)
                var clickCatcher = PartyUiKit.Solid(_root, "ClickCatcher", new Color(0f, 0f, 0f, 0.001f));
                clickCatcher.raycastTarget = true;
                var catcherBtn = clickCatcher.gameObject.AddComponent<Button>();
                catcherBtn.transition = Selectable.Transition.None;
                catcherBtn.onClick.AddListener(() =>
                {
                    if (_ignoreInputFrames <= 0) AdvanceLine();
                });

                // Faixas cinematográficas superior e inferior
                var top = PartyUiKit.Solid(_root, "LetterboxTop", new Color(0f, 0f, 0f, 0.86f));
                _barTop = PartyUiKit.Place((RectTransform)top.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 92));
                var bottom = PartyUiKit.Solid(_root, "LetterboxBottom", new Color(0f, 0f, 0f, 0.78f));
                _barBottom = PartyUiKit.Place((RectTransform)bottom.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 330));

                // Caixa principal — exatamente igual ao modal AAA do Koor (PartyDialogueBoxPanel)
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
                _bodyText.supportRichText = true;
                _bodyText.resizeTextForBestFit = true;
                _bodyText.resizeTextMinSize = 17;
                _bodyText.resizeTextMaxSize = 25;
                PartyUiKit.Stretch((RectTransform)_bodyText.transform, 250, 58, 250, 46);
                _bodyText.lineSpacing = 1.12f;
                GlobalCosmicChatTheme.StyleUguiText(_bodyText, isSpeaker: false, isHint: false, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);

                _counterText = PartyUiKit.Label(_box, "Counter", "", PartyUiKit.BodyFont, 15, GlobalCosmicChatTheme.HintIceText, TextAnchor.MiddleRight);
                PartyUiKit.Place((RectTransform)_counterText.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -18), new Vector2(120, 26));
                GlobalCosmicChatTheme.StyleUguiText(_counterText, isSpeaker: false, isHint: true);

                // Dicas de teclas no estilo keycap do Koor
                var hints = PartyUiKit.Place(PartyUiKit.Rect(_box, "Hints"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 14f), new Vector2(580f, 40f));
                var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.spacing = 8;
                hl.childAlignment = TextAnchor.MiddleCenter;
                hl.childControlWidth = false;
                hl.childControlHeight = false;
                hl.childForceExpandWidth = false;
                hl.childForceExpandHeight = false;
                var initialHints = GetHintLabels(GameSettingsManager.CurrentLanguage);
                PartyUiKit.Keycap(hints, "F", 34f);
                _advanceHintText = HintLabel(hints, initialHints.advance);
                var clickKeyRt = PartyUiKit.Keycap(hints, initialHints.click, 34f);
                _clickKeyText = clickKeyRt != null ? clickKeyRt.GetComponentInChildren<Text>(true) : null;
                HintLabel(hints, "  ");
                PartyUiKit.Keycap(hints, "Esc", 34f);
                _skipHintText = HintLabel(hints, initialHints.skip);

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
                _appliedFontLanguage = null;
            }

            if (captureCam != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = captureCam;
                _canvas.planeDistance = 1f;
            }
            else
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            _canvas.sortingOrder = SortingOrder;
        }

        private static Text HintLabel(Transform parent, string s)
        {
            var t = PartyUiKit.Label(parent, "H", s, PartyUiKit.BodyFont, 15, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            ((RectTransform)t.transform).sizeDelta = new Vector2(MeasureHintLabelWidth(s, GameSettingsManager.CurrentLanguage), 34f);
            return t;
        }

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

        private static void ApplyPortrait(RawImage raw, Text fallback, Texture tex, string initial)
        {
            CharacterPortraitView.ApplyUnstretched(raw, tex);
            raw.color = tex != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            fallback.text = tex != null ? "" : initial;
        }
    }
}
