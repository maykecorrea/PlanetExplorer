using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Diálogo em balões de fala presos à cabeça de quem fala (Herói × Anão / Valerius Korr), com faixas de cinema,
    /// texto datilografado, Enter/F/Espaço/clique para avançar e Esc para pular.
    /// Visual AAA cósmico-neon: corpo preto profundo com efeito CSS de profundidade nas bordas (sombra externa difusa +
    /// aura neon respirante + vinheta interna profunda), texto branco puro de alto contraste e artes personalizadas
    /// de moldura do balão (<c>Textures/UI/Dialogue/dialogue_balloon_cosmic_frame</c>) e do medalhão de perfil
    /// (<c>Textures/UI/Dialogue/dialogue_portrait_cosmic_frame</c>).
    /// </summary>
    public sealed class SpeechBalloonDialogueOverlay : MonoBehaviour
    {
        public const string RootName = "SpeechBalloonDialogueCanvas";
        public const string CustomBalloonFrameResourcePath = GlobalCosmicChatTheme.BalloonFrameResourcePath;
        public const string CustomPortraitFrameResourcePath = GlobalCosmicChatTheme.PortraitFrameResourcePath;

        private const float MaxTextWidth = 600f;
        private const float PadX = 34f, PadTop = 52f, PadBottom = 42f;
        private const float TailHeight = 28f;
        private const float PortraitSize = 104f;
        private const float PortraitPadRight = 18f;

        // Paleta unificada do tema global cósmico-obsidiana
        private static Color PureDeepBlackFill => GlobalCosmicChatTheme.PureDeepBlackFill;
        private static Color HeroAccentCyan => GlobalCosmicChatTheme.HeroAccentCyan;
        private static Color MentorAccentGold => GlobalCosmicChatTheme.MentorAccentGold;
        private static Color NarratorAccentIndigo => GlobalCosmicChatTheme.NarratorAccentIndigo;

        /// <summary>Algum diálogo em balão está aberto (o mapa trava o input enquanto isso).</summary>
        public static bool AnyActive { get; private set; }

        public bool IsActive => _seq != null && !_seq.IsFinished;
        public SpeechBalloonSequence Sequence => _seq;

        /// <summary>Terminou (true = pulado com Esc). Dispara uma vez por diálogo.</summary>
        public event Action<bool> Finished;

        private SpeechBalloonSequence _seq;
        private Func<EncounterSpeakerRole, Vector3?> _anchor;
        private Camera _cam;
        private Action<bool> _onFinished;
        private Canvas _canvas;
        private RectTransform _canvasRt, _balloon, _tailShadow, _tailBorder, _tail, _portraitFrame, _speakerDividerRt;
        private RawImage _portraitRaw;
        private Image _outerDepthShadow, _outerNeonHalo, _bg, _border, _customFrameImg, _portraitHaloImg, _portraitCustomRimImg, _speakerDividerImg, _tailBorderImg;
        private Text _name, _text, _hint;
        private RectTransform _barTop, _barBottom;
        private Color _activeAccent = GlobalCosmicChatTheme.HeroAccentCyan;
        private int _shownIndex = -1;
        private float _popT;
        private float _pulseT;
        private int _ignoreInputFrames;
        private float _barsT;

        public static SpeechBalloonDialogueOverlay Ensure(Transform owner)
        {
            var existing = owner != null ? owner.GetComponentInChildren<SpeechBalloonDialogueOverlay>(true) : null;
            if (existing != null) return existing;
            var go = new GameObject(RootName);
            if (owner != null) go.transform.SetParent(owner, false);
            return go.AddComponent<SpeechBalloonDialogueOverlay>();
        }

        /// <summary>
        /// Abre o diálogo. <paramref name="headAnchor"/> devolve o ponto (mundo) acima da cabeça de quem fala, ou null
        /// (narrador / ator ausente → legenda no topo). <paramref name="captureCamera"/> = desenhar no espaço da câmera
        /// (capturas em batch); no jogo fica em overlay para não passar pelo pós-processamento.
        /// </summary>
        public void Begin(IList<Chapter01DialogueLine> lines, Func<EncounterSpeakerRole, Vector3?> headAnchor, Camera cam,
            Action<bool> onFinished, bool captureCamera = false)
        {
            BuildUi(captureCamera ? cam : null);
            _anchor = headAnchor;
            _cam = cam;
            _onFinished = onFinished;
            _seq = new SpeechBalloonSequence(lines);
            _seq.Start();
            _shownIndex = -1;
            _ignoreInputFrames = 2; // a tecla que fechou o vídeo não pula a 1ª fala
            _barsT = 0f;
            _pulseT = 0f;
            if (_seq.IsFinished) { Complete(false); return; }
            _canvas.gameObject.SetActive(true);
            AnyActive = true;
            Refresh(0f);
        }

        /// <summary>Avança/pula por código (testes, botão).</summary>
        public void AdvanceLine() { if (IsActive && _seq.Advance()) Complete(false); }
        public void SkipAll() { if (IsActive && _seq.Skip()) Complete(true); }

        /// <summary>Capturas em batch (sem player loop): reaplica o CanvasScaler e o layout já com a câmera/RT final.</summary>
        public void ForceLayoutForCapture()
        {
            if (_canvas == null) return;
            var scaler = _canvas.GetComponent<CanvasScaler>();
            if (scaler != null) { scaler.enabled = false; scaler.enabled = true; }
            Canvas.ForceUpdateCanvases();
            if (IsActive) Refresh(0f);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Simula tempo (capturas em batch): datilografa e reposiciona sem depender de Update.</summary>
        public void Simulate(float dt) { if (IsActive) { _seq.Tick(dt); _barsT += dt; Refresh(dt); } }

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

        private void LateUpdate()
        {
            if (IsActive) Position(); // depois da câmera se mexer
        }

        private static bool SkipPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && (gp.buttonEast.wasPressedThisFrame || gp.startButton.wasPressedThisFrame);
        }

        private static bool AdvancePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                               kb.spaceKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame)) return true;
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasPressedThisFrame;
        }

        private void Complete(bool skipped)
        {
            AnyActive = false;
            VoiceLineService.Instance?.Stop();
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            var cb = _onFinished;
            _onFinished = null;
            cb?.Invoke(skipped);
            Finished?.Invoke(skipped);
        }

        private void OnDisable()
        {
            if (IsActive)
            {
                AnyActive = false;
                VoiceLineService.Instance?.Stop();
                _seq.Skip();
                if (_canvas != null) _canvas.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ layout
        private void Refresh(float dt)
        {
            var line = _seq.Current;
            if (line == null) return;
            var role = ValeriusEncounterDialogue.RoleOf(line);
            if (_shownIndex != _seq.Index)
            {
                _shownIndex = _seq.Index;
                _popT = 0f;
                _activeAccent = role == EncounterSpeakerRole.Mentor
                    ? MentorAccentGold
                    : (role == EncounterSpeakerRole.Narrator ? NarratorAccentIndigo : HeroAccentCyan);

                _name.text = role == EncounterSpeakerRole.Narrator ? "" : line.Speaker.ToUpperInvariant();
                _name.color = role == EncounterSpeakerRole.Mentor
                    ? new Color(1.00f, 0.84f, 0.42f, 1f)
                    : new Color(0.42f, 0.94f, 1.00f, 1f);
                _text.color = Color.white;
                _text.fontStyle = role == EncounterSpeakerRole.Narrator ? FontStyle.Italic : FontStyle.Normal;

                if (_speakerDividerImg != null)
                {
                    _speakerDividerImg.gameObject.SetActive(role != EncounterSpeakerRole.Narrator);
                    _speakerDividerImg.color = new Color(_activeAccent.r, _activeAccent.g, _activeAccent.b, 0.85f);
                }
                if (_tailBorderImg != null)
                    _tailBorderImg.color = new Color(_activeAccent.r, _activeAccent.g, _activeAccent.b, 0.92f);
                if (_border != null)
                    _border.color = new Color(_activeAccent.r, _activeAccent.g, _activeAccent.b, 0.88f);
                if (_portraitHaloImg != null)
                    _portraitHaloImg.color = new Color(_activeAccent.r, _activeAccent.g, _activeAccent.b, 0.34f);

                Texture2D portraitTex = role == EncounterSpeakerRole.Narrator
                    ? null
                    : CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: role == EncounterSpeakerRole.Hero);
                bool hasPortrait = portraitTex != null && _portraitFrame != null && _portraitRaw != null;
                if (_portraitFrame != null)
                {
                    _portraitFrame.gameObject.SetActive(hasPortrait);
                    if (hasPortrait)
                    {
                        CharacterPortraitView.ApplyUnstretched(_portraitRaw, portraitTex);
                        _portraitRaw.color = Color.white;
                    }
                }
                SizeBalloonFor(line.Text, role, hasPortrait);
                _hint.text = _seq.IsLastLine ? "[Enter] fechar    [Esc] pular" : "[Enter] continuar    [Esc] pular";
                if (Application.isPlaying)
                {
                    bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                    string charId = VoiceLineService.ResolveCharacterId(line.Speaker, line.PortraitKey, heroIsFemale);
                    VoiceLineService.EnsureGlobal()?.PlayLine(charId, line.Text, line.VideoCueId);
                }
            }

            // Pulso suave estilo CSS na aura externa das bordas (60 FPS)
            _pulseT += dt;
            if (_outerNeonHalo != null)
            {
                float breath = 0.24f + 0.08f * Mathf.Sin(_pulseT * 2.4f);
                _outerNeonHalo.color = new Color(_activeAccent.r, _activeAccent.g, _activeAccent.b, breath);
            }

            _text.text = line.Text.Substring(0, _seq.VisibleChars);
            _hint.enabled = _seq.IsLineFullyRevealed;
            _popT = Mathf.Min(1f, _popT + dt / 0.14f);
            float s = Mathf.Lerp(0.88f, 1f, 1f - (1f - _popT) * (1f - _popT));
            _balloon.localScale = new Vector3(s, s, 1f);
            float bars = Mathf.Clamp01(_barsT / 0.35f);
            _barTop.sizeDelta = new Vector2(0f, 84f * bars);
            _barBottom.sizeDelta = new Vector2(0f, 84f * bars);
            Position();
        }

        private void SizeBalloonFor(string full, EncounterSpeakerRole role, bool hasPortrait = false)
        {
            var settings = _text.GetGenerationSettings(new Vector2(MaxTextWidth, 0f));
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            float oneLine = _text.cachedTextGeneratorForLayout.GetPreferredWidth(full, settings) / _text.pixelsPerUnit;
            float w = Mathf.Clamp(oneLine + 4f, 260f, MaxTextWidth);
            settings = _text.GetGenerationSettings(new Vector2(w, 0f));
            float h = _text.cachedTextGeneratorForLayout.GetPreferredHeight(full, settings) / _text.pixelsPerUnit;
            bool narrator = role == EncounterSpeakerRole.Narrator;
            float top = narrator ? 30f : PadTop;
            float leftPad = hasPortrait ? PadX + PortraitSize + PortraitPadRight : PadX;
            float totalHeight = Mathf.Max(h + top + PadBottom, hasPortrait ? PortraitSize + 46f : 116f);
            _balloon.sizeDelta = new Vector2(w + leftPad + PadX, totalHeight);

            var nrt = _name.rectTransform;
            nrt.offsetMin = new Vector2(leftPad, -42f);
            nrt.offsetMax = new Vector2(-PadX, -14f);

            if (_speakerDividerRt != null)
            {
                _speakerDividerRt.offsetMin = new Vector2(leftPad, -46f);
                _speakerDividerRt.offsetMax = new Vector2(-PadX, -44f);
            }

            var trt = _text.rectTransform;
            trt.offsetMin = new Vector2(leftPad, PadBottom);
            trt.offsetMax = new Vector2(-PadX, -top);

            bool showTail = !narrator;
            _tail.gameObject.SetActive(showTail);
            _tailBorder.gameObject.SetActive(showTail);
            if (_tailShadow != null) _tailShadow.gameObject.SetActive(showTail);
        }

        private void Position()
        {
            var line = _seq?.Current;
            if (line == null || _canvasRt == null) return;
            var role = ValeriusEncounterDialogue.RoleOf(line);
            Vector2 canvasSize = _canvasRt.rect.size;
            Vector2 size = _balloon.sizeDelta;
            float margin = 30f;
            float barH = _barTop.sizeDelta.y;
            Vector2 pos;
            float tailX = 0f;
            Vector3? world = role == EncounterSpeakerRole.Narrator ? null : _anchor?.Invoke(role);
            bool anchored = false;
            if (world.HasValue && _cam != null)
            {
                Vector3 sp = _cam.WorldToScreenPoint(world.Value);
                if (sp.z > 0.1f)
                {
                    var uiCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, sp, uiCam, out Vector2 local))
                    {
                        // pivot do balão = centro-baixo; o rabicho aponta para a cabeça
                        float minX = -canvasSize.x * 0.5f + margin + size.x * 0.5f;
                        float maxX = canvasSize.x * 0.5f - margin - size.x * 0.5f;
                        float minY = -canvasSize.y * 0.5f + margin + barH;
                        float maxY = canvasSize.y * 0.5f - margin - barH - size.y;
                        pos = new Vector2(Mathf.Clamp(local.x, minX, maxX), Mathf.Clamp(local.y + TailHeight, minY, maxY));
                        tailX = Mathf.Clamp(local.x - pos.x, -size.x * 0.5f + 46f, size.x * 0.5f - 46f);
                        anchored = true;
                        _balloon.anchoredPosition = pos;
                    }
                }
            }
            if (!anchored)
            {
                _balloon.anchoredPosition = new Vector2(0f, canvasSize.y * 0.5f - barH - margin - size.y);
            }
            _tail.anchoredPosition = new Vector2(tailX, 2f);
            _tailBorder.anchoredPosition = new Vector2(tailX, -1f);
            if (_tailShadow != null) _tailShadow.anchoredPosition = new Vector2(tailX, -6f);

            bool showTail = anchored && role != EncounterSpeakerRole.Narrator;
            _tail.gameObject.SetActive(showTail);
            _tailBorder.gameObject.SetActive(showTail);
            if (_tailShadow != null) _tailShadow.gameObject.SetActive(showTail);
        }

        // ------------------------------------------------------------------ build
        private void BuildUi(Camera captureCam)
        {
            if (_canvas == null)
            {
                var cGo = new GameObject("BalloonCanvas");
                cGo.transform.SetParent(transform, false);
                _canvas = cGo.AddComponent<Canvas>();
                var scaler = cGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                _canvasRt = (RectTransform)cGo.transform;
                Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                _barTop = Bar(cGo.transform, "LetterboxTop", true);
                _barBottom = Bar(cGo.transform, "LetterboxBottom", false);

                var b = new GameObject("Balloon", typeof(RectTransform));
                b.transform.SetParent(cGo.transform, false);
                _balloon = (RectTransform)b.transform;
                _balloon.anchorMin = _balloon.anchorMax = new Vector2(0.5f, 0.5f);
                _balloon.pivot = new Vector2(0.5f, 0f);

                // 1. Sombra CSS profunda externa (box-shadow: 0 18px 48px rgba(0,0,0,0.94))
                _outerDepthShadow = PanelWithSprite(_balloon, "OuterCssDepthShadow", DeepShadowSprite, new Color(0f, 0f, 0f, 0.94f), -32f);
                var shRt = (RectTransform)_outerDepthShadow.transform;
                shRt.offsetMin = new Vector2(-30f, -38f);
                shRt.offsetMax = new Vector2(30f, 22f);

                // 2. Aura neon respirante CSS nas bordas (box-shadow: 0 0 32px rgba(accent, 0.28))
                _outerNeonHalo = PanelWithSprite(_balloon, "OuterCssNeonHalo", DeepShadowSprite, new Color(HeroAccentCyan.r, HeroAccentCyan.g, HeroAccentCyan.b, 0.28f), -22f);

                // 3. Rabicho preto profundo com borda neon e sombra
                _tailShadow = Tail(_balloon, "TailShadow", new Color(0f, 0f, 0f, 0.72f), 46f, 34f, out _);
                _tailBorder = Tail(_balloon, "TailBorder", HeroAccentCyan, 40f, 30f, out _tailBorderImg);

                // 4. Borda CSS fina luminosa de apoio (fallback e brilho de profundidade sob a arte)
                _border = PanelWithSprite(_balloon, "Border", RoundedSprite, new Color(HeroAccentCyan.r, HeroAccentCyan.g, HeroAccentCyan.b, 0.88f), -2.5f);

                // 5. Corpo PRETO PROFUNDO com efeito CSS interno (inset box-shadow + brilho especular nas bordas)
                _bg = PanelWithSprite(_balloon, "Body", DeepBlackCssBodySprite, Color.white, 0f);
                _tail = Tail(_balloon, "Tail", PureDeepBlackFill, 32f, 25f, out _);

                // 6. Arte personalizada AAA da moldura do chat (9-slice global sem distorção nos cantos)
                var balloonFrame = GlobalCosmicChatTheme.BalloonFrameSprite;
                if (balloonFrame != null)
                {
                    _customFrameImg = PanelWithSprite(_balloon, "CustomCosmicBorderFrame", balloonFrame, Color.white, -13f);
                    _customFrameImg.pixelsPerUnitMultiplier = 3.2f;
                }

                // 7. Medalhão de perfil personalizado (fundo preto profundo + retrato recortado + moldura global AAA)
                var pfGo = new GameObject("SpeakerPortraitFrame", typeof(RectTransform));
                pfGo.transform.SetParent(_balloon, false);
                _portraitFrame = (RectTransform)pfGo.transform;
                _portraitFrame.anchorMin = new Vector2(0f, 0.5f);
                _portraitFrame.anchorMax = new Vector2(0f, 0.5f);
                _portraitFrame.pivot = new Vector2(0f, 0.5f);
                _portraitFrame.anchoredPosition = new Vector2(PadX - 4f, 2f);
                _portraitFrame.sizeDelta = new Vector2(PortraitSize, PortraitSize);

                _portraitHaloImg = PanelWithSprite(_portraitFrame, "SpeakerPortraitHalo", DeepShadowSprite, new Color(HeroAccentCyan.r, HeroAccentCyan.g, HeroAccentCyan.b, 0.34f), -12f);

                var pfBack = PanelWithSprite(_portraitFrame, "SpeakerPortraitBack", DeepBlackCssBodySprite, Color.white, 6f);
                pfBack.raycastTarget = false;

                var maskGo = new GameObject("SpeakerPortraitMask", typeof(RectTransform), typeof(RectMask2D));
                maskGo.transform.SetParent(_portraitFrame, false);
                var maskRt = (RectTransform)maskGo.transform;
                maskRt.anchorMin = Vector2.zero;
                maskRt.anchorMax = Vector2.one;
                maskRt.offsetMin = new Vector2(11f, 11f);
                maskRt.offsetMax = new Vector2(-11f, -11f);
                var rMask = maskGo.GetComponent<RectMask2D>();
                rMask.softness = new Vector2Int(5, 5);

                var prGo = new GameObject("SpeakerPortraitPhoto", typeof(RectTransform));
                prGo.transform.SetParent(maskRt, false);
                var prRt = (RectTransform)prGo.transform;
                prRt.anchorMin = Vector2.zero;
                prRt.anchorMax = Vector2.one;
                prRt.offsetMin = Vector2.zero;
                prRt.offsetMax = Vector2.zero;
                _portraitRaw = prGo.AddComponent<RawImage>();
                _portraitRaw.raycastTarget = false;

                var portraitFrame = GlobalCosmicChatTheme.PortraitFrameSprite;
                if (portraitFrame != null)
                {
                    var rimGo = new GameObject("SpeakerPortraitCustomRim", typeof(RectTransform), typeof(Image));
                    rimGo.transform.SetParent(_portraitFrame, false);
                    var rimRt = (RectTransform)rimGo.transform;
                    rimRt.anchorMin = Vector2.zero;
                    rimRt.anchorMax = Vector2.one;
                    rimRt.offsetMin = Vector2.zero;
                    rimRt.offsetMax = Vector2.zero;
                    _portraitCustomRimImg = rimGo.GetComponent<Image>();
                    _portraitCustomRimImg.sprite = portraitFrame;
                    _portraitCustomRimImg.type = Image.Type.Simple;
                    _portraitCustomRimImg.preserveAspect = true;
                    _portraitCustomRimImg.color = Color.white;
                    _portraitCustomRimImg.raycastTarget = false;
                }
                _portraitFrame.gameObject.SetActive(false);

                // 8. Nome do falante + linha divisória neon degradê
                _name = MakeText(_balloon, "Speaker", font, 20, FontStyle.Bold, TextAnchor.UpperLeft);
                var nrt = _name.rectTransform;
                nrt.anchorMin = new Vector2(0f, 1f); nrt.anchorMax = new Vector2(1f, 1f); nrt.pivot = new Vector2(0f, 1f);
                nrt.offsetMin = new Vector2(PadX, -42f); nrt.offsetMax = new Vector2(-PadX, -14f);
                var nSh = _name.gameObject.AddComponent<Shadow>();
                nSh.effectColor = new Color(0f, 0f, 0f, 0.95f);
                nSh.effectDistance = new Vector2(1.5f, -1.5f);

                var divGo = new GameObject("SpeakerDivider", typeof(RectTransform), typeof(Image));
                divGo.transform.SetParent(_balloon, false);
                _speakerDividerRt = (RectTransform)divGo.transform;
                _speakerDividerRt.anchorMin = new Vector2(0f, 1f);
                _speakerDividerRt.anchorMax = new Vector2(1f, 1f);
                _speakerDividerRt.pivot = new Vector2(0f, 1f);
                _speakerDividerRt.offsetMin = new Vector2(PadX, -46f);
                _speakerDividerRt.offsetMax = new Vector2(-PadX, -44f);
                _speakerDividerImg = divGo.GetComponent<Image>();
                _speakerDividerImg.sprite = DividerGradientSprite;
                _speakerDividerImg.type = Image.Type.Simple;
                _speakerDividerImg.color = new Color(HeroAccentCyan.r, HeroAccentCyan.g, HeroAccentCyan.b, 0.85f);
                _speakerDividerImg.raycastTarget = false;

                // 9. Texto principal em BRANCO PURO de altíssimo contraste sobre fundo preto profundo
                _text = MakeText(_balloon, "Line", font, 24, FontStyle.Normal, TextAnchor.UpperLeft);
                _text.color = GlobalCosmicChatTheme.BodyWhiteText;
                _text.lineSpacing = 1.12f;
                var trt = _text.rectTransform;
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
                GlobalCosmicChatTheme.StyleUguiText(_text, isSpeaker: false, isHint: false, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);

                // 10. Dica de teclas nítida em branco-gelo/ciano no canto inferior direito
                _hint = MakeText(_balloon, "Hint", font, 14, FontStyle.Bold, TextAnchor.LowerRight);
                var hrt = _hint.rectTransform;
                hrt.anchorMin = new Vector2(0f, 0f); hrt.anchorMax = new Vector2(1f, 0f); hrt.pivot = new Vector2(1f, 0f);
                hrt.offsetMin = new Vector2(PadX, 14f); hrt.offsetMax = new Vector2(-24f, 34f);
                GlobalCosmicChatTheme.StyleUguiText(_hint, isSpeaker: false, isHint: true);
            }
            if (captureCam != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = captureCam;
                _canvas.planeDistance = Mathf.Max(captureCam.nearClipPlane + 0.05f, 0.5f);
            }
            else
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 260;
            }
        }

        private static RectTransform Bar(Transform parent, string name, bool top)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.88f);
            img.raycastTarget = false;
            return rt;
        }

        private static Image PanelWithSprite(RectTransform parent, string name, Sprite sprite, Color c, float inset)
            => GlobalCosmicChatTheme.CreateSlicedLayer(parent, name, sprite, c, inset);

        private static RectTransform Tail(RectTransform parent, string name, Color c, float w, float h, out Image img)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            img = go.GetComponent<Image>();
            img.sprite = TriangleSprite;
            img.color = c;
            img.raycastTarget = false;
            return rt;
        }

        private static Text MakeText(RectTransform parent, string name, Font font, int size, FontStyle style, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static Sprite DeepBlackCssBodySprite => GlobalCosmicChatTheme.DeepBlackCssBodySprite;
        private static Sprite DeepShadowSprite => GlobalCosmicChatTheme.DeepShadowSprite;
        private static Sprite DividerGradientSprite => GlobalCosmicChatTheme.DividerGradientSprite;
        private static Sprite RoundedSprite => GlobalCosmicChatTheme.RoundedSprite;
        private static Sprite TriangleSprite => GlobalCosmicChatTheme.TailTriangleSprite;
    }
}
