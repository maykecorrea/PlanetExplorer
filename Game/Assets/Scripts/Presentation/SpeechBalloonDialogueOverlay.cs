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
    /// Diálogo em balões de fala presos à cabeça de quem fala (Herói × Valerius Korr), com faixas de cinema,
    /// texto datilografado, Enter/F/Espaço/clique para avançar e Esc para pular. Tudo gerado em runtime (uGUI),
    /// sem arte nova: moldura obsidiana com filete dourado no estilo do HUD.
    /// </summary>
    public sealed class SpeechBalloonDialogueOverlay : MonoBehaviour
    {
        public const string RootName = "SpeechBalloonDialogueCanvas";
        private const float MaxTextWidth = 600f;
        private const float PadX = 26f, PadTop = 44f, PadBottom = 34f;
        private const float TailHeight = 26f;
        private const float PortraitSize = 86f;
        private const float PortraitPadRight = 18f;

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
        private RectTransform _canvasRt, _balloon, _tail, _tailBorder, _portraitFrame;
        private RawImage _portraitRaw;
        private Image _bg, _border;
        private Text _name, _text, _hint;
        private RectTransform _barTop, _barBottom;
        private int _shownIndex = -1;
        private float _popT;
        private int _ignoreInputFrames;
        private float _barsT;
        private static Sprite _rounded, _triangle;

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
                _name.text = role == EncounterSpeakerRole.Narrator ? "" : line.Speaker.ToUpperInvariant();
                _name.color = role == EncounterSpeakerRole.Mentor ? new Color(1f, 0.74f, 0.36f) : new Color(0.62f, 0.9f, 1f);
                _text.fontStyle = role == EncounterSpeakerRole.Narrator ? FontStyle.Italic : FontStyle.Normal;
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
            _text.text = line.Text.Substring(0, _seq.VisibleChars);
            _hint.enabled = _seq.IsLineFullyRevealed;
            _popT = Mathf.Min(1f, _popT + dt / 0.14f);
            float s = Mathf.Lerp(0.86f, 1f, 1f - (1f - _popT) * (1f - _popT));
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
            float w = Mathf.Clamp(oneLine + 2f, 220f, MaxTextWidth);
            settings = _text.GetGenerationSettings(new Vector2(w, 0f));
            float h = _text.cachedTextGeneratorForLayout.GetPreferredHeight(full, settings) / _text.pixelsPerUnit;
            bool narrator = role == EncounterSpeakerRole.Narrator;
            float top = narrator ? 26f : PadTop;
            float leftPad = hasPortrait ? PadX + PortraitSize + PortraitPadRight : PadX;
            float totalHeight = Mathf.Max(h + top + PadBottom, hasPortrait ? PortraitSize + 36f : 0f);
            _balloon.sizeDelta = new Vector2(w + leftPad + PadX, totalHeight);
            var nrt = _name.rectTransform;
            nrt.offsetMin = new Vector2(leftPad, -40f);
            nrt.offsetMax = new Vector2(-PadX, -12f);
            var trt = _text.rectTransform;
            trt.offsetMin = new Vector2(leftPad, PadBottom);
            trt.offsetMax = new Vector2(-PadX, -top);
            _tail.gameObject.SetActive(!narrator);
            _tailBorder.gameObject.SetActive(!narrator);
        }

        private void Position()
        {
            var line = _seq?.Current;
            if (line == null || _canvasRt == null) return;
            var role = ValeriusEncounterDialogue.RoleOf(line);
            Vector2 canvasSize = _canvasRt.rect.size;
            Vector2 size = _balloon.sizeDelta;
            float margin = 24f;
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
                        tailX = Mathf.Clamp(local.x - pos.x, -size.x * 0.5f + 34f, size.x * 0.5f - 34f);
                        anchored = true;
                        _balloon.anchoredPosition = pos;
                    }
                }
            }
            if (!anchored)
            {
                _balloon.anchoredPosition = new Vector2(0f, canvasSize.y * 0.5f - barH - margin - size.y);
            }
            _tail.anchoredPosition = new Vector2(tailX, 3f);
            _tailBorder.anchoredPosition = new Vector2(tailX, 0f);
            if (!anchored) { _tail.gameObject.SetActive(false); _tailBorder.gameObject.SetActive(false); }
            else if (role != EncounterSpeakerRole.Narrator) { _tail.gameObject.SetActive(true); _tailBorder.gameObject.SetActive(true); }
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

                _tailBorder = Tail(_balloon, "TailBorder", new Color(0.80f, 0.62f, 0.33f, 1f), 40f, 30f);
                _border = Panel(_balloon, "Border", new Color(0.80f, 0.62f, 0.33f, 1f), -3f);
                _bg = Panel(_balloon, "Body", new Color(0.055f, 0.05f, 0.065f, 0.95f), 0f);
                var inner = Panel(_balloon, "InnerGlow", new Color(1f, 0.78f, 0.45f, 0.06f), 6f);
                inner.raycastTarget = false;
                _tail = Tail(_balloon, "Tail", new Color(0.055f, 0.05f, 0.065f, 0.95f), 32f, 25f);

                var pfGo = new GameObject("SpeakerPortraitFrame", typeof(RectTransform));
                pfGo.transform.SetParent(_balloon, false);
                _portraitFrame = (RectTransform)pfGo.transform;
                _portraitFrame.anchorMin = new Vector2(0f, 0.5f);
                _portraitFrame.anchorMax = new Vector2(0f, 0.5f);
                _portraitFrame.pivot = new Vector2(0f, 0.5f);
                _portraitFrame.anchoredPosition = new Vector2(PadX - 4f, 4f);
                _portraitFrame.sizeDelta = new Vector2(PortraitSize, PortraitSize);
                var pfBg = pfGo.AddComponent<Image>();
                pfBg.sprite = RoundedSprite;
                pfBg.type = Image.Type.Sliced;
                pfBg.color = new Color(0.80f, 0.62f, 0.33f, 0.9f);
                pfBg.raycastTarget = false;
                var prGo = new GameObject("SpeakerPortraitPhoto", typeof(RectTransform));
                prGo.transform.SetParent(_portraitFrame, false);
                var prRt = (RectTransform)prGo.transform;
                prRt.anchorMin = Vector2.zero;
                prRt.anchorMax = Vector2.one;
                prRt.offsetMin = new Vector2(3f, 3f);
                prRt.offsetMax = new Vector2(-3f, -3f);
                _portraitRaw = prGo.AddComponent<RawImage>();
                _portraitRaw.raycastTarget = false;
                _portraitFrame.gameObject.SetActive(false);

                _name = MakeText(_balloon, "Speaker", font, 19, FontStyle.Bold, TextAnchor.UpperLeft);
                var nrt = _name.rectTransform;
                nrt.anchorMin = new Vector2(0f, 1f); nrt.anchorMax = new Vector2(1f, 1f); nrt.pivot = new Vector2(0f, 1f);
                nrt.offsetMin = new Vector2(PadX, -40f); nrt.offsetMax = new Vector2(-PadX, -12f);

                _text = MakeText(_balloon, "Line", font, 25, FontStyle.Normal, TextAnchor.UpperLeft);
                _text.color = new Color(0.95f, 0.92f, 0.86f);
                _text.lineSpacing = 1.08f;
                var trt = _text.rectTransform;
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
                var sh = _text.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
                sh.effectDistance = new Vector2(1.5f, -1.5f);

                _hint = MakeText(_balloon, "Hint", font, 15, FontStyle.Normal, TextAnchor.LowerRight);
                _hint.color = new Color(0.85f, 0.72f, 0.48f, 0.85f);
                var hrt = _hint.rectTransform;
                hrt.anchorMin = new Vector2(0f, 0f); hrt.anchorMax = new Vector2(1f, 0f); hrt.pivot = new Vector2(1f, 0f);
                hrt.offsetMin = new Vector2(PadX, 8f); hrt.offsetMax = new Vector2(-16f, 28f);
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

        private static Image Panel(RectTransform parent, string name, Color c, float inset)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
            var img = go.GetComponent<Image>();
            img.sprite = RoundedSprite;
            img.type = Image.Type.Sliced;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform Tail(RectTransform parent, string name, Color c, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            var img = go.GetComponent<Image>();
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

        /// <summary>Retângulo arredondado 64×64 (raio 18) com borda de 9-slice: canto liso em qualquer tamanho.</summary>
        private static Sprite RoundedSprite
        {
            get
            {
                if (_rounded != null) return _rounded;
                const int n = 64; const float r = 18f;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "PD_BalloonRounded" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _rounded = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
                _rounded.name = "PD_BalloonRounded";
                return _rounded;
            }
        }

        /// <summary>Triângulo apontando para baixo (rabicho do balão), com borda suavizada.</summary>
        private static Sprite TriangleSprite
        {
            get
            {
                if (_triangle != null) return _triangle;
                const int w = 64, h = 48;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "PD_BalloonTail" };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // ponta em (w*0.42, 0) — levemente torta, como balão desenhado; base no topo
                    float t = (y + 0.5f) / h;
                    float tipX = w * 0.42f;
                    float left = Mathf.Lerp(tipX, 0f, t), right = Mathf.Lerp(tipX, w, t);
                    float dist = Mathf.Min(x + 0.5f - left, right - (x + 0.5f));
                    byte a = (byte)(Mathf.Clamp01(dist + 0.5f) * 255f);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _triangle = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), 100f, 0, SpriteMeshType.FullRect);
                _triangle.name = "PD_BalloonTail";
                return _triangle;
            }
        }
    }
}
