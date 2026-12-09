using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Coach visual AAA para tutoriais interativos (inspirado em Genshin Impact / Diablo IV / BG3):
    /// - Recorte de foco ("spotlight") com 4 cortinas periféricas + vinheta suave de desfoque/escurecimento
    ///   ao redor do elemento-alvo real da UI (ou de um retângulo lógico do HUD).
    /// - No modo interativo (<see cref="BlockOutside"/> = true), cliques fora do alvo são bloqueados e pulsam o foco,
    ///   enquanto o buraco do spotlight fica 100% clicável para o jogador PRATICAR direto no botão real.
    /// - Setinha/mãozinha animada (usa o cursor oficial do jogo em <see cref="GameCursorTheme.HandCursorPath"/> com
    ///   fallback vetorial nítido) apontando para o objetivo com animação de clique + ondas expansivas.
    /// - Posicionamento inteligente automático para acoplar o cartão compacto ao lado do alvo sem cobri-lo.
    /// </summary>
    public sealed class TutorialSpotlightCoach : VisualElement
    {
        public const string ElementName = "pd_tutorial_spotlight_coach";
        public const string PointerName = "pd_tutorial_pointer_hand";
        public const string RingName = "pd_tutorial_focus_ring";

        private readonly VisualElement _scrimTop;
        private readonly VisualElement _scrimBottom;
        private readonly VisualElement _scrimLeft;
        private readonly VisualElement _scrimRight;
        private readonly VisualElement _fxCanvas;
        private readonly VisualElement _pointerHost;
        private readonly Image _pointerImg;
        private readonly VisualElement _pointerVectorFallback;

        private bool _blockOutside = true;
        private float _dimAlpha = 0.74f;
        private float _padding = 8f;
        private Color _accent = CosmicTheme.Gold;
        private Color _accentSecondary = CosmicTheme.Cyan;

        private VisualElement _targetElement;
        private Rect _explicitTargetRect;
        private bool _hasExplicitRect;
        private bool _hasSpotlight;

        private Rect _currentRect;
        private Rect _desiredRect;
        private bool _rectInitialized;

        private VisualElement _calloutCard;
        private bool _autoPlaceCallout;
        private float _calloutPreferredWidth = 376f;

        private float _nudgeTime = -10f;
        private float _successTime = -10f;
        private float _lastTickTime;
        private IVisualElementScheduledItem _tick;

        private Texture2D _handTex;
        private bool _triedLoadHand;

        /// <summary>True = cliques fora do spotlight são bloqueados (tutorial de modal prático); False = mundo livre.</summary>
        public bool BlockOutside
        {
            get => _blockOutside;
            set
            {
                _blockOutside = value;
                ApplyCurtainPicking();
            }
        }

        /// <summary>Opacidade do escurecimento/desfoque periférico ao redor do objetivo (0..0.92).</summary>
        public float DimAlpha
        {
            get => _dimAlpha;
            set
            {
                _dimAlpha = Mathf.Clamp(value, 0f, 0.92f);
                ApplyCurtainColors();
                _fxCanvas?.MarkDirtyRepaint();
            }
        }

        public Color Accent
        {
            get => _accent;
            set
            {
                _accent = value;
                _fxCanvas?.MarkDirtyRepaint();
            }
        }

        public bool HasActiveSpotlight => _hasSpotlight;
        public Rect CurrentSpotlightRect => _currentRect;
        public VisualElement PointerElement => _pointerHost;

        public TutorialSpotlightCoach(bool blockOutside = true, float dimAlpha = 0.74f)
        {
            name = ElementName;
            _blockOutside = blockOutside;
            _dimAlpha = Mathf.Clamp(dimAlpha, 0f, 0.92f);

            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            style.overflow = Overflow.Visible;

            _scrimTop = CreateCurtain("SpotlightScrimTop");
            _scrimBottom = CreateCurtain("SpotlightScrimBottom");
            _scrimLeft = CreateCurtain("SpotlightScrimLeft");
            _scrimRight = CreateCurtain("SpotlightScrimRight");
            Add(_scrimTop);
            Add(_scrimBottom);
            Add(_scrimLeft);
            Add(_scrimRight);

            _fxCanvas = new VisualElement
            {
                name = RingName,
                pickingMode = PickingMode.Ignore
            };
            _fxCanvas.style.position = Position.Absolute;
            _fxCanvas.style.left = 0;
            _fxCanvas.style.top = 0;
            _fxCanvas.style.right = 0;
            _fxCanvas.style.bottom = 0;
            _fxCanvas.style.overflow = Overflow.Visible;
            _fxCanvas.generateVisualContent += PaintSpotlightFx;
            Add(_fxCanvas);

            _pointerHost = new VisualElement
            {
                name = PointerName,
                pickingMode = PickingMode.Ignore
            };
            _pointerHost.style.position = Position.Absolute;
            _pointerHost.style.width = 52;
            _pointerHost.style.height = 52;
            _pointerHost.style.overflow = Overflow.Visible;
            _pointerHost.style.display = DisplayStyle.None;

            _pointerImg = new Image
            {
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _pointerImg.style.width = Length.Percent(100);
            _pointerImg.style.height = Length.Percent(100);
            _pointerHost.Add(_pointerImg);

            _pointerVectorFallback = new VisualElement { pickingMode = PickingMode.Ignore };
            _pointerVectorFallback.style.position = Position.Absolute;
            _pointerVectorFallback.style.left = 0;
            _pointerVectorFallback.style.top = 0;
            _pointerVectorFallback.style.right = 0;
            _pointerVectorFallback.style.bottom = 0;
            _pointerVectorFallback.generateVisualContent += PaintVectorCursorArrow;
            _pointerHost.Add(_pointerVectorFallback);

            Add(_pointerHost);

            ApplyCurtainPicking();
            ApplyCurtainColors();
            EnsurePointerArt();

            RegisterCallback<AttachToPanelEvent>(_ => StartAnimation());
            RegisterCallback<DetachFromPanelEvent>(_ => StopAnimation());
            RegisterCallback<GeometryChangedEvent>(_ => SyncImmediate());
        }

        /// <summary>Anexa um cartão flutuante para ser posicionado automaticamente ao lado do spotlight.</summary>
        public void BindCalloutCard(VisualElement card, float preferredWidth = 376f)
        {
            _calloutCard = card;
            _calloutPreferredWidth = Mathf.Max(260f, preferredWidth);
            _autoPlaceCallout = card != null;
        }

        /// <summary>Aponta o spotlight e a setinha para um VisualElement real da tela.</summary>
        public void FocusElement(VisualElement target, float padding = 8f, Color? accent = null)
        {
            _targetElement = target;
            _hasExplicitRect = false;
            _padding = Mathf.Max(0f, padding);
            if (accent.HasValue) _accent = accent.Value;
            _hasSpotlight = target != null;
            EnsurePointerArt();
            StartAnimation();
            SyncTargetRect(immediate: !_rectInitialized);
        }

        /// <summary>Aponta o spotlight e a setinha para um retângulo lógico (ex.: docks do HUD uGUI).</summary>
        public void FocusRect(Rect localRect, float padding = 6f, Color? accent = null)
        {
            _targetElement = null;
            _explicitTargetRect = localRect;
            _hasExplicitRect = localRect.width > 4f && localRect.height > 4f;
            _padding = Mathf.Max(0f, padding);
            if (accent.HasValue) _accent = accent.Value;
            _hasSpotlight = _hasExplicitRect;
            EnsurePointerArt();
            StartAnimation();
            SyncTargetRect(immediate: !_rectInitialized);
        }

        /// <summary>Remove o spotlight (esconde cortinas, anel e setinha).</summary>
        public void ClearFocus()
        {
            _targetElement = null;
            _hasExplicitRect = false;
            _hasSpotlight = false;
            _rectInitialized = false;
            SetCurtainsVisible(false);
            if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
            _fxCanvas?.MarkDirtyRepaint();
        }

        /// <summary>Dispara um pulso verde-dourado de conclusão quando o jogador executa a ação prática.</summary>
        public void FlashSuccess()
        {
            _successTime = Time.realtimeSinceStartup;
            _fxCanvas?.MarkDirtyRepaint();
        }

        /// <summary>Dispara um leve aviso visual quando o jogador clica fora da área destacada.</summary>
        public void TriggerOutsideNudge()
        {
            _nudgeTime = Time.realtimeSinceStartup;
            _fxCanvas?.MarkDirtyRepaint();
        }

        /// <summary>Recalcula imediatamente posição das cortinas, setinha e cartão acoplado.</summary>
        public void SyncImmediate()
        {
            SyncTargetRect(immediate: true);
        }

        private VisualElement CreateCurtain(string curtainName)
        {
            var el = new VisualElement { name = curtainName };
            el.style.position = Position.Absolute;
            el.style.display = DisplayStyle.None;
            el.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (!_blockOutside) return;
                evt.StopPropagation();
                TriggerOutsideNudge();
            });
            el.RegisterCallback<ClickEvent>(evt =>
            {
                if (!_blockOutside) return;
                evt.StopPropagation();
            });
            return el;
        }

        private void ApplyCurtainPicking()
        {
            var mode = _blockOutside ? PickingMode.Position : PickingMode.Ignore;
            if (_scrimTop != null) _scrimTop.pickingMode = mode;
            if (_scrimBottom != null) _scrimBottom.pickingMode = mode;
            if (_scrimLeft != null) _scrimLeft.pickingMode = mode;
            if (_scrimRight != null) _scrimRight.pickingMode = mode;
        }

        private void ApplyCurtainColors()
        {
            var c = new Color(0.008f, 0.014f, 0.032f, _dimAlpha);
            if (_scrimTop != null) _scrimTop.style.backgroundColor = c;
            if (_scrimBottom != null) _scrimBottom.style.backgroundColor = c;
            if (_scrimLeft != null) _scrimLeft.style.backgroundColor = c;
            if (_scrimRight != null) _scrimRight.style.backgroundColor = c;
        }

        private void SetCurtainsVisible(bool show)
        {
            var d = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (_scrimTop != null) _scrimTop.style.display = d;
            if (_scrimBottom != null) _scrimBottom.style.display = d;
            if (_scrimLeft != null) _scrimLeft.style.display = d;
            if (_scrimRight != null) _scrimRight.style.display = d;
        }

        private void EnsurePointerArt()
        {
            if (!_triedLoadHand)
            {
                _triedLoadHand = true;
                _handTex = Resources.Load<Texture2D>(GameCursorTheme.HandCursorPath)
                           ?? Resources.Load<Texture2D>(GameCursorTheme.ArrowCursorPath);
            }

            if (_handTex != null)
            {
                _pointerImg.image = _handTex;
                _pointerImg.style.display = DisplayStyle.Flex;
                _pointerVectorFallback.style.display = DisplayStyle.None;
            }
            else
            {
                _pointerImg.style.display = DisplayStyle.None;
                _pointerVectorFallback.style.display = DisplayStyle.Flex;
            }
        }

        private void StartAnimation()
        {
            if (panel == null) return;
            _lastTickTime = Time.realtimeSinceStartup;
            if (_tick == null)
                _tick = schedule.Execute(OnTick).Every(16);
            else
                _tick.Resume();
        }

        private void StopAnimation()
        {
            _tick?.Pause();
        }

        private void OnTick()
        {
            if (panel == null || resolvedStyle.display == DisplayStyle.None)
                return;
            SyncTargetRect(immediate: false);
        }

        private void SyncTargetRect(bool immediate)
        {
            float vw = layout.width;
            float vh = layout.height;
            if (float.IsNaN(vw) || float.IsNaN(vh) || vw < 10f || vh < 10f)
                return;

            if (!_hasSpotlight)
            {
                SetCurtainsVisible(false);
                if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
                _fxCanvas?.MarkDirtyRepaint();
                return;
            }

            if (TryResolveTargetRect(vw, vh, out Rect resolved))
            {
                _desiredRect = ClampSpotlightRect(ExpandRect(resolved, _padding), vw, vh);
                if (immediate || !_rectInitialized)
                {
                    _currentRect = _desiredRect;
                    _rectInitialized = true;
                }
                else
                {
                    float now = Time.realtimeSinceStartup;
                    float dt = Mathf.Clamp(now - _lastTickTime, 0.001f, 0.08f);
                    _lastTickTime = now;
                    float k = 1f - Mathf.Exp(-15f * dt);
                    _currentRect = new Rect(
                        Mathf.Lerp(_currentRect.x, _desiredRect.x, k),
                        Mathf.Lerp(_currentRect.y, _desiredRect.y, k),
                        Mathf.Lerp(_currentRect.width, _desiredRect.width, k),
                        Mathf.Lerp(_currentRect.height, _desiredRect.height, k));
                }

                ApplyCurtainRects(_currentRect, vw, vh);
                UpdateAnimatedPointer(_currentRect, vw, vh);
                if (_autoPlaceCallout && _calloutCard != null)
                    PositionCalloutCard(_currentRect, vw, vh);
            }
            else
            {
                // Fallback seguro caso o elemento alvo ainda não tenha layout calculado no frame atual.
                SetCurtainsVisible(true);
                _scrimTop.style.left = 0; _scrimTop.style.top = 0; _scrimTop.style.width = vw; _scrimTop.style.height = vh;
                _scrimBottom.style.width = 0; _scrimBottom.style.height = 0;
                _scrimLeft.style.width = 0; _scrimLeft.style.height = 0;
                _scrimRight.style.width = 0; _scrimRight.style.height = 0;
                if (_pointerHost != null) _pointerHost.style.display = DisplayStyle.None;
            }

            _fxCanvas?.MarkDirtyRepaint();
        }

        private bool TryResolveTargetRect(float vw, float vh, out Rect rect)
        {
            if (_hasExplicitRect)
            {
                rect = _explicitTargetRect;
                return rect.width > 4f && rect.height > 4f;
            }

            if (_targetElement == null || _targetElement.panel == null)
            {
                rect = default;
                return false;
            }

            Rect wb = _targetElement.worldBound;
            if (float.IsNaN(wb.width) || float.IsNaN(wb.height) || wb.width < 4f || wb.height < 4f)
            {
                rect = default;
                return false;
            }

            Vector2 tl = this.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
            Vector2 br = this.WorldToLocal(new Vector2(wb.xMax, wb.yMax));
            rect = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
            return rect.width > 4f && rect.height > 4f;
        }

        public static Rect ExpandRect(Rect r, float pad)
        {
            return new Rect(r.x - pad, r.y - pad, r.width + pad * 2f, r.height + pad * 2f);
        }

        public static Rect ClampSpotlightRect(Rect r, float vw, float vh)
        {
            float xMin = Mathf.Clamp(r.xMin, 2f, Mathf.Max(2f, vw - 8f));
            float yMin = Mathf.Clamp(r.yMin, 2f, Mathf.Max(2f, vh - 8f));
            float xMax = Mathf.Clamp(r.xMax, xMin + 6f, vw - 2f);
            float yMax = Mathf.Clamp(r.yMax, yMin + 6f, vh - 2f);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private void ApplyCurtainRects(Rect hole, float vw, float vh)
        {
            SetCurtainsVisible(true);

            // Top curtain: largura total acima do spotlight
            _scrimTop.style.left = 0f;
            _scrimTop.style.top = 0f;
            _scrimTop.style.width = vw;
            _scrimTop.style.height = Mathf.Max(0f, hole.yMin);

            // Bottom curtain: largura total abaixo do spotlight
            _scrimBottom.style.left = 0f;
            _scrimBottom.style.top = hole.yMax;
            _scrimBottom.style.width = vw;
            _scrimBottom.style.height = Mathf.Max(0f, vh - hole.yMax);

            // Left curtain: faixa entre yMin..yMax à esquerda
            _scrimLeft.style.left = 0f;
            _scrimLeft.style.top = hole.yMin;
            _scrimLeft.style.width = Mathf.Max(0f, hole.xMin);
            _scrimLeft.style.height = Mathf.Max(0f, hole.height);

            // Right curtain: faixa entre yMin..yMax à direita
            _scrimRight.style.left = hole.xMax;
            _scrimRight.style.top = hole.yMin;
            _scrimRight.style.width = Mathf.Max(0f, vw - hole.xMax);
            _scrimRight.style.height = Mathf.Max(0f, hole.height);
        }

        /// <summary>
        /// Calcula o ponto de toque da setinha/mãozinha na borda mais natural do alvo
        /// (com movimento de clique suave + escala de toque).
        /// </summary>
        private Vector2 ComputePointerAnchor(Rect hole, float vw, float vh)
        {
            float px = Mathf.Lerp(hole.xMin, hole.xMax, 0.72f);
            float py = Mathf.Lerp(hole.yMin, hole.yMax, 0.68f);
            if (hole.xMax > vw - 86f)
                px = Mathf.Lerp(hole.xMin, hole.xMax, 0.36f);
            if (hole.yMax > vh - 86f)
                py = Mathf.Lerp(hole.yMin, hole.yMax, 0.36f);
            return new Vector2(px, py);
        }

        private void UpdateAnimatedPointer(Rect hole, float vw, float vh)
        {
            if (_pointerHost == null) return;
            _pointerHost.style.display = DisplayStyle.Flex;

            float t = Time.realtimeSinceStartup;
            float cycle = Mathf.Repeat(t / 1.45f, 1f);
            // Curva AAA: aproxima (0..0.38) -> clica/afunda (0.38..0.54) -> recua suave (0.54..1.0)
            float tap;
            if (cycle < 0.38f)
                tap = Mathf.SmoothStep(0f, 1f, cycle / 0.38f);
            else if (cycle < 0.56f)
                tap = 1f;
            else
                tap = 1f - Mathf.SmoothStep(0f, 1f, (cycle - 0.56f) / 0.44f);

            float pressDip = (cycle >= 0.36f && cycle <= 0.54f)
                ? Mathf.Sin(((cycle - 0.36f) / 0.18f) * Mathf.PI)
                : 0f;

            float nudge = Mathf.Clamp01(1f - (t - _nudgeTime) / 0.45f);
            Vector2 anchor = ComputePointerAnchor(hole, vw, vh);

            // A mãozinha oficial tem a ponta do dedo no canto superior esquerdo (~6,7px de 128px).
            // Deslocamos na diagonal sudeste para recuar e mergulhar exatamente no ponto de clique!
            float pullDist = (1f - tap) * 18f + nudge * 5f * Mathf.Sin(t * 28f);
            float x = anchor.x + pullDist - 4f;
            float y = anchor.y + pullDist - 4f;

            x = Mathf.Clamp(x, 6f, vw - 54f);
            y = Mathf.Clamp(y, 6f, vh - 54f);

            float sc = 1f - 0.13f * pressDip + 0.06f * nudge;
            _pointerHost.style.left = x;
            _pointerHost.style.top = y;
            _pointerHost.style.scale = new Scale(new Vector3(sc, sc, 1f));
        }

        /// <summary>
        /// Posiciona o cartão compacto de explicação ao lado do spotlight (direita, esquerda, abaixo ou acima),
        /// garantindo zero sobreposição sobre o objetivo destacado e mantendo-o dentro da tela.
        /// </summary>
        public static Rect ComputeBestCardPosition(Rect hole, float cardW, float cardH, float vw, float vh, float gap = 22f, float margin = 18f)
        {
            cardW = Mathf.Min(cardW, Mathf.Max(220f, vw - margin * 2f));
            cardH = Mathf.Min(cardH, Mathf.Max(130f, vh - margin * 2f));

            float spaceRight = vw - hole.xMax - margin - gap;
            float spaceLeft = hole.xMin - margin - gap;
            float spaceBottom = vh - hole.yMax - margin - gap;
            float spaceTop = hole.yMin - margin - gap;

            float x, y;
            if (spaceRight >= cardW)
            {
                x = hole.xMax + gap;
                y = Mathf.Clamp(hole.center.y - cardH * 0.5f, margin, vh - margin - cardH);
            }
            else if (spaceLeft >= cardW)
            {
                x = hole.xMin - gap - cardW;
                y = Mathf.Clamp(hole.center.y - cardH * 0.5f, margin, vh - margin - cardH);
            }
            else if (spaceBottom >= cardH)
            {
                x = Mathf.Clamp(hole.center.x - cardW * 0.5f, margin, vw - margin - cardW);
                y = hole.yMax + gap;
            }
            else if (spaceTop >= cardH)
            {
                x = Mathf.Clamp(hole.center.x - cardW * 0.5f, margin, vw - margin - cardW);
                y = hole.yMin - gap - cardH;
            }
            else
            {
                // Fallback: escolhe o quadrante mais aberto
                if (spaceRight >= spaceLeft)
                    x = Mathf.Clamp(hole.xMax + gap, margin, vw - margin - cardW);
                else
                    x = Mathf.Clamp(hole.xMin - gap - cardW, margin, vw - margin - cardW);
                y = Mathf.Clamp(hole.yMin > vh * 0.5f ? margin : vh - margin - cardH, margin, vh - margin - cardH);
            }

            return new Rect(x, y, cardW, cardH);
        }

        private void PositionCalloutCard(Rect hole, float vw, float vh)
        {
            float cardW = _calloutPreferredWidth;
            float cardH = _calloutCard.layout.height;
            if (float.IsNaN(cardH) || cardH < 90f) cardH = 220f;

            Rect cardRect = ComputeBestCardPosition(hole, cardW, cardH, vw, vh);
            _calloutCard.style.position = Position.Absolute;
            _calloutCard.style.left = cardRect.x;
            _calloutCard.style.top = cardRect.y;
            _calloutCard.style.width = cardRect.width;
        }

        private void PaintSpotlightFx(MeshGenerationContext ctx)
        {
            if (!_hasSpotlight || !_rectInitialized) return;
            var p = ctx.painter2D;
            float vw = layout.width;
            float vh = layout.height;
            if (vw < 10f || vh < 10f) return;

            Rect hole = _currentRect;
            float t = Time.realtimeSinceStartup;
            float breathe = 0.5f + 0.5f * Mathf.Sin(t * 2.8f);
            float nudge = Mathf.Clamp01(1f - (t - _nudgeTime) / 0.5f);
            float success = Mathf.Clamp01(1f - (t - _successTime) / 0.55f);

            Color activeAccent = success > 0.01f
                ? Color.Lerp(_accent, new Color(0.24f, 0.92f, 0.68f, 1f), success)
                : _accent;

            // 1. Vinheta suave de desfoque/profundidade ao redor do recorte (simula depth-of-field nas bordas do furo)
            const int featherLayers = 6;
            for (int i = 0; i < featherLayers; i++)
            {
                float k = (i + 1f) / featherLayers;
                float expand = 2f + k * 24f;
                float a = _dimAlpha * 0.20f * (1f - k * 0.72f);
                Rect fr = new Rect(hole.x - expand * 0.35f, hole.y - expand * 0.35f, hole.width + expand * 0.7f, hole.height + expand * 0.7f);
                p.strokeColor = new Color(0.008f, 0.014f, 0.032f, a);
                p.lineWidth = 4f + k * 10f;
                p.lineJoin = LineJoin.Round;
                StrokeRect(p, fr);
            }

            // 2. Halo contido de foco (dourado/ciano) + pulso de atenção
            for (int g = 3; g >= 1; g--)
            {
                float gw = 2.5f + g * 3.2f + nudge * 4f;
                float ga = (0.045f + 0.035f * breathe + 0.14f * nudge) * (1f - (g - 1f) * 0.28f);
                p.strokeColor = CosmicTheme.WithAlpha(activeAccent, ga);
                p.lineWidth = gw;
                p.lineJoin = LineJoin.Round;
                StrokeRect(p, hole);
            }

            // 3. Borda limpa de foco (1.8px)
            p.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(activeAccent, Color.white, 0.18f + 0.25f * nudge), 0.88f + 0.12f * breathe);
            p.lineWidth = 1.8f;
            p.lineJoin = LineJoin.Round;
            StrokeRect(p, hole);

            // 4. Cantoneiras animadas (mira AAA que respira suavemente ao redor do alvo)
            float bOff = 4.5f + (1f - breathe) * 3.5f + nudge * 3f;
            float arm = Mathf.Clamp(Mathf.Min(hole.width, hole.height) * 0.24f, 12f, 24f);
            p.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(activeAccent, Color.white, 0.28f), 0.92f);
            p.lineWidth = 2.4f;
            p.lineCap = LineCap.Round;
            DrawCornerBrackets(p, new Rect(hole.x - bOff, hole.y - bOff, hole.width + bOff * 2f, hole.height + bOff * 2f), arm);

            // 5. Onda expansiva de clique na ponta da setinha/mãozinha
            Vector2 anchor = ComputePointerAnchor(hole, vw, vh);
            float cycle = Mathf.Repeat(t / 1.45f, 1f);
            if (cycle >= 0.38f && cycle <= 0.92f)
            {
                float rk = (cycle - 0.38f) / 0.54f;
                float radius = 6f + rk * 26f;
                float alpha = (1f - rk) * (1f - rk) * 0.65f;
                p.strokeColor = CosmicTheme.WithAlpha(_accentSecondary, alpha);
                p.lineWidth = 2.0f * (1f - rk * 0.5f);
                p.BeginPath();
                p.Arc(anchor, radius, 0f, 360f);
                p.Stroke();

                if (rk < 0.65f)
                {
                    float r2 = 3f + (rk / 0.65f) * 14f;
                    p.strokeColor = CosmicTheme.WithAlpha(activeAccent, (1f - rk / 0.65f) * 0.55f);
                    p.lineWidth = 1.3f;
                    p.BeginPath();
                    p.Arc(anchor, r2, 0f, 360f);
                    p.Stroke();
                }
            }

            // 6. Pulso verde-dourado de conclusão da prática
            if (success > 0.01f)
            {
                float exp = (1f - success) * 28f;
                Rect sr = new Rect(hole.x - exp, hole.y - exp, hole.width + exp * 2f, hole.height + exp * 2f);
                p.strokeColor = new Color(0.24f, 0.94f, 0.68f, success * 0.72f);
                p.lineWidth = 2.6f * success;
                StrokeRect(p, sr);
            }

            // 7. Linha-guia sutil conectando o cartão de explicação ao alvo destacado
            if (_autoPlaceCallout && _calloutCard != null && _calloutCard.resolvedStyle.display != DisplayStyle.None)
            {
                Rect cb = _calloutCard.layout;
                if (!float.IsNaN(cb.width) && cb.width > 20f && cb.height > 20f)
                {
                    Vector2 from = ClosestPointOnRectBorder(cb, hole.center);
                    Vector2 to = ClosestPointOnRectBorder(hole, cb.center);
                    if (Vector2.Distance(from, to) > 8f)
                    {
                        p.strokeColor = CosmicTheme.WithAlpha(activeAccent, 0.42f);
                        p.lineWidth = 1.5f;
                        p.lineCap = LineCap.Round;
                        p.BeginPath();
                        p.MoveTo(from);
                        p.LineTo(to);
                        p.Stroke();

                        p.fillColor = CosmicTheme.WithAlpha(Color.Lerp(activeAccent, Color.white, 0.3f), 0.90f);
                        p.BeginPath();
                        p.Arc(to, 3.6f, 0f, 360f);
                        p.Fill();
                    }
                }
            }
        }

        /// <summary>Fallback vetorial nítido (cursor estilo seta AAA dourada/ciano) se a textura da luva não existir.</summary>
        private static void PaintVectorCursorArrow(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            // Sombra escura
            p.fillColor = new Color(0.02f, 0.03f, 0.08f, 0.72f);
            p.BeginPath();
            p.MoveTo(new Vector2(6f, 6f));
            p.LineTo(new Vector2(14f, 39f));
            p.LineTo(new Vector2(22f, 29f));
            p.LineTo(new Vector2(34f, 41f));
            p.LineTo(new Vector2(40f, 35f));
            p.LineTo(new Vector2(28f, 23f));
            p.LineTo(new Vector2(39f, 17f));
            p.ClosePath();
            p.Fill();

            // Corpo metálico ciano-dourado
            p.fillColor = new Color(0.95f, 0.84f, 0.50f, 1f);
            p.strokeColor = new Color(0.22f, 0.88f, 1f, 0.95f);
            p.lineWidth = 1.6f;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(4f, 4f));
            p.LineTo(new Vector2(12f, 36f));
            p.LineTo(new Vector2(20f, 26f));
            p.LineTo(new Vector2(32f, 38f));
            p.LineTo(new Vector2(37f, 33f));
            p.LineTo(new Vector2(25f, 21f));
            p.LineTo(new Vector2(36f, 15f));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        private static void StrokeRect(Painter2D p, Rect r)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Stroke();
        }

        private static void DrawCornerBrackets(Painter2D p, Rect r, float arm)
        {
            // Top-Left
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin + arm));
            p.LineTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMin + arm, r.yMin));
            p.Stroke();
            // Top-Right
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMax - arm, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin + arm));
            p.Stroke();
            // Bottom-Right
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMax, r.yMax - arm));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMax - arm, r.yMax));
            p.Stroke();
            // Bottom-Left
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + arm, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax - arm));
            p.Stroke();
        }

        private static Vector2 ClosestPointOnRectBorder(Rect r, Vector2 toward)
        {
            Vector2 c = r.center;
            Vector2 d = toward - c;
            if (d.sqrMagnitude < 0.001f) return c;
            float hw = r.width * 0.5f;
            float hh = r.height * 0.5f;
            float tx = Mathf.Abs(d.x) > 0.001f ? hw / Mathf.Abs(d.x) : float.MaxValue;
            float ty = Mathf.Abs(d.y) > 0.001f ? hh / Mathf.Abs(d.y) : float.MaxValue;
            float t = Mathf.Min(tx, ty);
            return c + d * t;
        }
    }
}
