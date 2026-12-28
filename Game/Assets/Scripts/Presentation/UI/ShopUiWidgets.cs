using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Ícones vetoriais da Loja desenhados com Painter2D (sem fonte, sem desalinhamento de glifo).</summary>
    internal enum ShopGlyphKind
    {
        Minus = 0,
        Plus = 1,
        Search = 2,
        Chevron = 3,
        Coin = 4,
        Diamond = 5
    }

    /// <summary>Utilidades visuais compartilhadas pelos widgets da Loja (paleta, formas chanfradas, labels limpas).</summary>
    internal static class ShopUi
    {
        public static readonly Color Gold = new Color(0.96f, 0.81f, 0.42f, 1f);
        public static readonly Color GoldBright = new Color(1f, 0.92f, 0.62f, 1f);
        public static readonly Color GoldDark = new Color(0.55f, 0.42f, 0.18f, 1f);
        public static readonly Color Bronze = new Color(0.57f, 0.48f, 0.31f, 1f);
        public static readonly Color Teal = new Color(0.32f, 0.94f, 0.98f, 1f);
        public static readonly Color TealDark = new Color(0.05f, 0.22f, 0.25f, 1f);
        public static readonly Color Jade = new Color(0.42f, 0.94f, 0.64f, 1f);
        public static readonly Color Danger = new Color(1f, 0.42f, 0.40f, 1f);
        public static readonly Color TextMain = new Color(0.96f, 0.93f, 0.86f, 1f);
        public static readonly Color TextMuted = new Color(0.72f, 0.70f, 0.64f, 1f);

        /// <summary>Label sem margem/padding herdados (fonte comum de glifos tortos), já marcada como localizada.</summary>
        public static Label MakeLabel(string text, float size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var l = new Label(text ?? string.Empty) { pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            ZeroBox(l);
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.unityTextAlign = align;
            return l;
        }

        public static void ZeroBox(VisualElement el)
        {
            el.style.marginLeft = 0; el.style.marginRight = 0; el.style.marginTop = 0; el.style.marginBottom = 0;
            el.style.paddingLeft = 0; el.style.paddingRight = 0; el.style.paddingTop = 0; el.style.paddingBottom = 0;
        }

        public static void SetText(Label l, string text)
        {
            if (l == null) return;
            l.userData = PreLocalizedText.Marker;
            l.text = text ?? string.Empty;
        }

        public static void Border(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width; el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width; el.style.borderRightWidth = width;
            el.style.borderTopColor = color; el.style.borderBottomColor = color;
            el.style.borderLeftColor = color; el.style.borderRightColor = color;
        }

        public static void Radius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r; el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r; el.style.borderBottomRightRadius = r;
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
        public static Color Mul(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);
        public static Color Lerp(Color a, Color b, float t) => Color.Lerp(a, b, t);

        /// <summary>Caminho de retângulo com cantos chanfrados (bisel).</summary>
        public static void ChamferPath(Painter2D p, Rect r, float c)
        {
            c = Mathf.Min(c, Mathf.Min(r.width, r.height) * 0.5f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + c, r.yMin));
            p.LineTo(new Vector2(r.xMax - c, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin + c));
            p.LineTo(new Vector2(r.xMax, r.yMax - c));
            p.LineTo(new Vector2(r.xMax - c, r.yMax));
            p.LineTo(new Vector2(r.xMin + c, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax - c));
            p.LineTo(new Vector2(r.xMin, r.yMin + c));
            p.ClosePath();
        }

        public static Rect Inset(Rect r, float d) => new Rect(r.x + d, r.y + d, Mathf.Max(0f, r.width - d * 2f), Mathf.Max(0f, r.height - d * 2f));

        /// <summary>Estimativa conservadora da largura (px) de um texto em negrito na fonte PlanetDiscoverRunic (Montserrat).</summary>
        public static float EstimateBoldTextWidth(string text, float fontSize)
        {
            if (string.IsNullOrEmpty(text) || fontSize <= 0f) return 0f;
            float units = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == ' ') units += 0.30f;
                else if (ch == 'i' || ch == 'l' || ch == 'I' || ch == '1' || ch == '!' || ch == '.' || ch == ',' || ch == ':' || ch == ';' || ch == '|' || ch == '\'' || ch == '\u00B7' || ch == '(' || ch == ')' || ch == '[' || ch == ']')
                    units += 0.36f;
                else if (ch == 'M' || ch == 'W' || ch == 'm' || ch == 'w' || ch == '@' || ch == '%' || ch == '#' || ch == '&')
                    units += 0.98f;
                else if (char.IsUpper(ch)) units += 0.78f;
                else if (char.IsDigit(ch) || ch == '+') units += 0.64f;
                else units += 0.60f;
            }
            return units * fontSize * 1.12f;
        }

        /// <summary>Calcula o maior fontSize em [minSize, baseSize] cuja largura estimada caiba em availWidth.</summary>
        public static float ComputeFittedFontSize(string text, float baseSize, float minSize, float availWidth)
        {
            if (string.IsNullOrEmpty(text) || availWidth <= 1f) return baseSize;
            float est = EstimateBoldTextWidth(text, baseSize);
            if (est <= availWidth) return baseSize;
            float scaled = baseSize * (availWidth / est);
            return Mathf.Clamp(scaled, minSize, baseSize);
        }

        /// <summary>Barra fina de progresso (trilho + preenchimento) para estoque, mochila e afinidade.</summary>
        public static VisualElement MakeBar(float width, float height, float ratio01, Color fill, Color track)
        {
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            if (width > 0f) bar.style.width = width;
            bar.style.height = height;
            bar.style.backgroundColor = track;
            bar.style.overflow = Overflow.Hidden;
            Radius(bar, height * 0.5f);
            var f = new VisualElement { pickingMode = PickingMode.Ignore, name = "ShopBarFill" };
            f.style.height = Length.Percent(100);
            f.style.width = Length.Percent(Mathf.Clamp01(ratio01) * 100f);
            f.style.backgroundColor = fill;
            Radius(f, height * 0.5f);
            bar.Add(f);
            return bar;
        }
    }

    /// <summary>Ícone vetorial (−, +, lupa, seta, moeda de Soberano, losango) perfeitamente centrado no seu quadrado.</summary>
    internal sealed class ShopGlyph : VisualElement
    {
        private ShopGlyphKind _kind;
        private Color _tint;

        public ShopGlyph(ShopGlyphKind kind, float size, Color tint)
        {
            _kind = kind;
            _tint = tint;
            pickingMode = PickingMode.Ignore;
            style.width = size;
            style.height = size;
            style.flexShrink = 0;
            generateVisualContent += Draw;
        }

        public void SetTint(Color tint)
        {
            _tint = tint;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (s <= 2f) return;
            var p = ctx.painter2D;
            Vector2 c = new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = _tint;
            p.fillColor = _tint;

            switch (_kind)
            {
                case ShopGlyphKind.Minus:
                {
                    p.lineWidth = Mathf.Max(2f, s * 0.13f);
                    float half = s * 0.30f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - half, c.y));
                    p.LineTo(new Vector2(c.x + half, c.y));
                    p.Stroke();
                    break;
                }
                case ShopGlyphKind.Plus:
                {
                    p.lineWidth = Mathf.Max(2f, s * 0.13f);
                    float half = s * 0.30f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - half, c.y));
                    p.LineTo(new Vector2(c.x + half, c.y));
                    p.MoveTo(new Vector2(c.x, c.y - half));
                    p.LineTo(new Vector2(c.x, c.y + half));
                    p.Stroke();
                    break;
                }
                case ShopGlyphKind.Search:
                {
                    p.lineWidth = Mathf.Max(1.6f, s * 0.11f);
                    float rad = s * 0.27f;
                    Vector2 lens = new Vector2(c.x - s * 0.08f, c.y - s * 0.08f);
                    p.BeginPath();
                    p.Arc(lens, rad, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(new Vector2(lens.x + rad * 0.72f, lens.y + rad * 0.72f));
                    p.LineTo(new Vector2(c.x + s * 0.34f, c.y + s * 0.34f));
                    p.Stroke();
                    break;
                }
                case ShopGlyphKind.Chevron:
                {
                    p.lineWidth = Mathf.Max(1.8f, s * 0.14f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - s * 0.24f, c.y - s * 0.10f));
                    p.LineTo(new Vector2(c.x, c.y + s * 0.14f));
                    p.LineTo(new Vector2(c.x + s * 0.24f, c.y - s * 0.10f));
                    p.Stroke();
                    break;
                }
                case ShopGlyphKind.Diamond:
                {
                    float d = s * 0.42f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x, c.y - d));
                    p.LineTo(new Vector2(c.x + d, c.y));
                    p.LineTo(new Vector2(c.x, c.y + d));
                    p.LineTo(new Vector2(c.x - d, c.y));
                    p.ClosePath();
                    p.Fill();
                    break;
                }
                case ShopGlyphKind.Coin:
                {
                    float rad = s * 0.5f - 0.5f;
                    // corpo da moeda (escurece nas bordas) + aro + anel interno + losango central
                    p.fillColor = ShopUi.Mul(_tint, 0.62f);
                    p.BeginPath();
                    p.Arc(c, rad, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                    p.fillColor = _tint;
                    p.BeginPath();
                    p.Arc(new Vector2(c.x - rad * 0.05f, c.y - rad * 0.07f), rad * 0.88f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                    p.lineWidth = Mathf.Max(1f, s * 0.07f);
                    p.strokeColor = ShopUi.Mul(_tint, 0.55f);
                    p.BeginPath();
                    p.Arc(c, rad * 0.64f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                    p.fillColor = ShopUi.Mul(_tint, 0.62f);
                    float d = rad * 0.30f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x, c.y - d));
                    p.LineTo(new Vector2(c.x + d, c.y));
                    p.LineTo(new Vector2(c.x, c.y + d));
                    p.LineTo(new Vector2(c.x - d, c.y));
                    p.ClosePath();
                    p.Fill();
                    break;
                }
            }
        }
    }

    /// <summary>Base de qualquer controle clicável da Loja: hover, pressionado, desabilitado e clique seguro.</summary>
    internal abstract class ShopPressable : VisualElement
    {
        protected bool Hover;
        protected bool Pressed;
        private bool _interactive = true;

        public Action Clicked;

        public bool Interactive
        {
            get => _interactive;
            set
            {
                if (_interactive == value) return;
                _interactive = value;
                if (!value) { Hover = false; Pressed = false; }
                StateChanged();
            }
        }

        protected ShopPressable()
        {
            RegisterCallback<MouseEnterEvent>(_ => { Hover = true; StateChanged(); });
            RegisterCallback<MouseLeaveEvent>(_ => { Hover = false; Pressed = false; StateChanged(); });
            RegisterCallback<MouseDownEvent>(e =>
            {
                if (e.button != 0 || !_interactive) return;
                Pressed = true;
                StateChanged();
            });
            RegisterCallback<MouseUpEvent>(e =>
            {
                if (!Pressed) return;
                Pressed = false;
                StateChanged();
            });
            RegisterCallback<ClickEvent>(e =>
            {
                e.StopPropagation();   // não seleciona o card por baixo
                if (_interactive) Clicked?.Invoke();
            });
            generateVisualContent += DrawFrame;
        }

        protected void StateChanged()
        {
            OnStateChanged();
            MarkDirtyRepaint();
        }

        protected virtual void OnStateChanged() { }
        protected abstract void DrawFrame(MeshGenerationContext ctx);
    }

    /// <summary>Botão quadrado do stepper (− / +) com glifo vetorial centralizado.</summary>
    internal sealed class ShopGlyphButton : ShopPressable
    {
        private readonly ShopGlyph _glyph;

        public ShopGlyphButton(ShopGlyphKind kind, float size)
        {
            style.width = size;
            style.height = size;
            style.flexShrink = 0;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            _glyph = new ShopGlyph(kind, size * 0.62f, ShopUi.TextMain);
            Add(_glyph);
            OnStateChanged();
        }

        protected override void OnStateChanged()
        {
            if (_glyph == null) return;
            if (!Interactive) _glyph.SetTint(new Color(0.46f, 0.46f, 0.46f, 0.7f));
            else if (Pressed) _glyph.SetTint(ShopUi.Teal);
            else if (Hover) _glyph.SetTint(ShopUi.GoldBright);
            else _glyph.SetTint(ShopUi.TextMain);
        }

        protected override void DrawFrame(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (r.width < 4f || r.height < 4f) return;
            var p = ctx.painter2D;
            Color fill, border;
            if (!Interactive) { fill = new Color(0.07f, 0.08f, 0.09f, 0.75f); border = new Color(0.30f, 0.28f, 0.22f, 0.7f); }
            else if (Pressed) { fill = new Color(0.04f, 0.10f, 0.12f, 1f); border = ShopUi.Teal; }
            else if (Hover) { fill = new Color(0.12f, 0.20f, 0.23f, 1f); border = ShopUi.Gold; }
            else { fill = new Color(0.10f, 0.12f, 0.15f, 0.98f); border = ShopUi.Bronze; }

            p.lineJoin = LineJoin.Round;
            ShopUi.ChamferPath(p, ShopUi.Inset(r, 1f), 4f);
            p.fillColor = fill;
            p.Fill();
            if (Interactive && !Pressed)
            {
                // brilho de bisel na metade superior
                ShopUi.ChamferPath(p, new Rect(r.x + 2.5f, r.y + 2.5f, r.width - 5f, r.height * 0.42f), 3f);
                p.fillColor = new Color(1f, 1f, 1f, Hover ? 0.10f : 0.05f);
                p.Fill();
            }
            ShopUi.ChamferPath(p, ShopUi.Inset(r, 1f), 4f);
            p.strokeColor = border;
            p.lineWidth = 1.6f;
            p.Stroke();
        }
    }

    /// <summary>Chip pequeno estilizado (ex.: MÁX) com texto exatamente centrado dentro do bisel.</summary>
    internal sealed class ShopChip : ShopPressable
    {
        private readonly VisualElement _content;
        private readonly Label _label;

        public ShopChip(string text, float height, float minWidth)
        {
            ShopUi.ZeroBox(this);
            style.height = height;
            style.minWidth = minWidth;
            style.flexShrink = 0;
            style.overflow = Overflow.Hidden;

            _content = new VisualElement { pickingMode = PickingMode.Ignore };
            _content.style.flexDirection = FlexDirection.Row;
            _content.style.flexGrow = 1;
            _content.style.flexShrink = 1;
            _content.style.minWidth = 0;
            _content.style.alignItems = Align.Center;
            _content.style.justifyContent = Justify.Center;
            _content.style.paddingLeft = 10;
            _content.style.paddingRight = 10;
            _content.style.overflow = Overflow.Hidden;
            Add(_content);

            _label = ShopUi.MakeLabel(text, 11f, ShopUi.TextMain, true, TextAnchor.MiddleCenter);
            _label.style.whiteSpace = WhiteSpace.NoWrap;
            _label.style.overflow = Overflow.Hidden;
            _label.style.textOverflow = TextOverflow.Ellipsis;
            _label.style.flexShrink = 1;
            _label.style.minWidth = 0;
            _content.Add(_label);
            OnStateChanged();
        }

        public void SetLeadingElement(VisualElement el)
        {
            if (el == null) return;
            _content.Insert(0, el);
        }

        public void SetText(string text) => ShopUi.SetText(_label, text);

        protected override void OnStateChanged()
        {
            if (_label == null) return;
            _label.style.color = !Interactive ? new Color(0.5f, 0.5f, 0.5f, 0.7f)
                : (Pressed ? ShopUi.Teal : (Hover ? ShopUi.GoldBright : new Color(0.86f, 0.92f, 0.96f, 1f)));
        }

        protected override void DrawFrame(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (r.width < 4f || r.height < 4f) return;
            var p = ctx.painter2D;
            Color fill = !Interactive ? new Color(0.07f, 0.08f, 0.09f, 0.7f)
                : (Pressed ? new Color(0.03f, 0.10f, 0.13f, 1f) : (Hover ? new Color(0.10f, 0.22f, 0.26f, 1f) : new Color(0.08f, 0.15f, 0.19f, 0.98f)));
            Color border = !Interactive ? new Color(0.30f, 0.28f, 0.22f, 0.7f)
                : (Pressed ? ShopUi.Teal : (Hover ? ShopUi.Gold : ShopUi.WithAlpha(ShopUi.Teal, 0.55f)));
            p.lineJoin = LineJoin.Round;
            ShopUi.ChamferPath(p, ShopUi.Inset(r, 1f), 4f);
            p.fillColor = fill;
            p.Fill();
            ShopUi.ChamferPath(p, ShopUi.Inset(r, 1f), 4f);
            p.strokeColor = border;
            p.lineWidth = 1.4f;
            p.Stroke();
        }
    }

    internal enum ShopActionLook
    {
        Buy = 0,
        Sell = 1,
        Neutral = 2
    }

    /// <summary>
    /// Botão de ação AAA (COMPRAR / VENDER / RECOMPRAR / VENDER SUCATA): bisel chanfrado dourado,
    /// núcleo ciano-petróleo (ou jade na venda), brilho superior, ícone da moeda, padding real interno
    /// ao bisel, auto-ajuste de fonte para idiomas longos (AL/FR/EN/PT) e reticências apenas como último recurso.
    /// </summary>
    internal sealed class ShopActionButton : ShopPressable
    {
        private readonly ShopActionLook _look;
        private readonly VisualElement _content;
        private readonly Label _label;
        private readonly ShopGlyph _coin;
        private readonly float _baseFontSize;
        private readonly float _minFontSize;
        private readonly float _padX;
        private readonly float _coinChrome;
        private float _maxWidthHint;
        private bool _autoGrowToHint;

        internal Label TextLabel => _label;
        internal VisualElement ContentBox => _content;
        internal float HorizontalPadding => _padX;

        public ShopActionButton(ShopActionLook look, string text, float height, float fontSize, bool showCoin)
        {
            _look = look;
            _baseFontSize = fontSize;
            _minFontSize = Mathf.Max(9.5f, fontSize - 3.5f);
            _padX = height <= 40f ? 16f : 14f;

            // Padding zero na raiz: garante que contentRect em DrawFrame coincida 100% com o bisel externo.
            ShopUi.ZeroBox(this);
            style.height = height;
            style.flexShrink = 0;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Stretch;
            style.justifyContent = Justify.Center;
            style.overflow = Overflow.Hidden;

            _content = new VisualElement { pickingMode = PickingMode.Ignore, name = "ShopActionContent" };
            _content.style.flexDirection = FlexDirection.Row;
            _content.style.flexGrow = 1;
            _content.style.flexShrink = 1;
            _content.style.minWidth = 0;
            _content.style.alignItems = Align.Center;
            _content.style.justifyContent = Justify.Center;
            _content.style.paddingLeft = _padX;
            _content.style.paddingRight = _padX;
            _content.style.overflow = Overflow.Hidden;
            Add(_content);

            if (showCoin)
            {
                float coinSize = Mathf.Min(fontSize + 5.5f, Mathf.Max(14f, height - 16f));
                const float coinGap = 7f;
                _coinChrome = coinSize + coinGap;
                _coin = new ShopGlyph(ShopGlyphKind.Coin, coinSize, ShopUi.Gold);
                _coin.style.marginRight = coinGap;
                _coin.style.flexShrink = 0;
                _content.Add(_coin);
            }
            else
            {
                _coinChrome = 0f;
            }

            _label = ShopUi.MakeLabel(text, fontSize, ShopUi.TextMain, true, TextAnchor.MiddleCenter);
            _label.style.whiteSpace = WhiteSpace.NoWrap;
            _label.style.overflow = Overflow.Hidden;
            _label.style.textOverflow = TextOverflow.Ellipsis;
            _label.style.flexShrink = 1;
            _label.style.minWidth = 0;
            _content.Add(_label);

            RegisterCallback<GeometryChangedEvent>(_ => RefitLabelFont());
            OnStateChanged();
        }

        public void SetMaxWidthHint(float maxWidth, bool autoGrowToHint = false)
        {
            _maxWidthHint = maxWidth > 0f ? maxWidth : 0f;
            _autoGrowToHint = autoGrowToHint;
            RefitLabelFont();
        }

        public void SetText(string text)
        {
            ShopUi.SetText(_label, text);
            RefitLabelFont();
        }

        private void RefitLabelFont()
        {
            if (_label == null) return;
            float limitW = 0f;
            if (_autoGrowToHint && _maxWidthHint > 0f)
            {
                limitW = _maxWidthHint;
                if (parent != null && !float.IsNaN(parent.contentRect.width) && parent.contentRect.width > 40f)
                {
                    float siblingW = 0f;
                    for (int i = 0; i < parent.childCount; i++)
                    {
                        var ch = parent[i];
                        if (ch == this || ch.style.display == DisplayStyle.None) continue;
                        float cw = !float.IsNaN(ch.layout.width) && ch.layout.width > 0f ? ch.layout.width : 0f;
                        float ml = ch.style.marginLeft.keyword == StyleKeyword.Undefined && ch.style.marginLeft.value.unit == LengthUnit.Pixel ? ch.style.marginLeft.value.value : 0f;
                        float mr = ch.style.marginRight.keyword == StyleKeyword.Undefined && ch.style.marginRight.value.unit == LengthUnit.Pixel ? ch.style.marginRight.value.value : 0f;
                        siblingW += cw + ml + mr;
                    }
                    float freeW = parent.contentRect.width - siblingW;
                    if (freeW > 60f)
                        limitW = Mathf.Min(_maxWidthHint, freeW);
                }
            }
            else
            {
                float lw = layout.width;
                if (!float.IsNaN(lw) && lw > 8f)
                    limitW = _maxWidthHint > 0f ? Mathf.Min(lw, _maxWidthHint) : lw;
                else if (_maxWidthHint > 0f)
                    limitW = _maxWidthHint;
            }

            if (limitW <= 0f) return;

            float availForText = limitW - (_padX * 2f + _coinChrome + 4f);
            float target = ShopUi.ComputeFittedFontSize(_label.text, _baseFontSize, _minFontSize, availForText);
            if (Mathf.Abs(_label.style.fontSize.value.value - target) > 0.25f)
                _label.style.fontSize = target;
        }

        protected override void OnStateChanged()
        {
            if (_label == null) return;
            if (!Interactive)
            {
                _label.style.color = new Color(0.62f, 0.62f, 0.60f, 0.85f);
                _coin?.SetTint(new Color(0.55f, 0.50f, 0.36f, 0.7f));
            }
            else
            {
                _label.style.color = Pressed ? new Color(0.84f, 0.95f, 0.96f, 1f) : (Hover ? Color.white : new Color(1f, 0.97f, 0.88f, 1f));
                _coin?.SetTint(Hover ? ShopUi.GoldBright : ShopUi.Gold);
            }
            _content.style.translate = new Translate(0f, Pressed && Interactive ? 1f : 0f);
        }

        protected override void DrawFrame(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (r.width < 8f || r.height < 8f) return;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;

            Color core, lit, accent;
            switch (_look)
            {
                case ShopActionLook.Sell:
                    core = new Color(0.07f, 0.24f, 0.17f, 1f); lit = new Color(0.20f, 0.52f, 0.34f, 1f); accent = ShopUi.Jade; break;
                case ShopActionLook.Neutral:
                    core = new Color(0.16f, 0.13f, 0.09f, 1f); lit = new Color(0.40f, 0.31f, 0.16f, 1f); accent = ShopUi.Gold; break;
                default:
                    core = new Color(0.05f, 0.23f, 0.26f, 1f); lit = new Color(0.14f, 0.52f, 0.56f, 1f); accent = ShopUi.Teal; break;
            }

            Color border = ShopUi.Gold;
            float glow = 0f;
            if (!Interactive)
            {
                core = new Color(0.10f, 0.11f, 0.12f, 0.92f);
                lit = new Color(0.18f, 0.19f, 0.20f, 0.92f);
                accent = new Color(0.40f, 0.40f, 0.38f, 0.5f);
                border = new Color(0.36f, 0.33f, 0.26f, 0.85f);
            }
            else if (Pressed)
            {
                core = ShopUi.Mul(core, 0.78f);
                lit = ShopUi.Mul(lit, 0.62f);
                border = ShopUi.GoldBright;
            }
            else if (Hover)
            {
                core = ShopUi.Lerp(core, lit, 0.30f);
                lit = ShopUi.Lerp(lit, Color.white, 0.14f);
                border = ShopUi.GoldBright;
                glow = 0.38f;
            }

            float chamfer = Mathf.Clamp(r.height * 0.22f, 5f, 11f);

            if (glow > 0f)
            {
                ShopUi.ChamferPath(p, ShopUi.Inset(r, 1.5f), chamfer);
                p.strokeColor = ShopUi.WithAlpha(accent, glow);
                p.lineWidth = 4f;
                p.Stroke();
            }

            // corpo
            ShopUi.ChamferPath(p, ShopUi.Inset(r, 2f), chamfer);
            p.fillColor = core;
            p.Fill();

            // brilho superior (gradiente simulado em 2 faixas)
            if (!Pressed)
            {
                Rect top = new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height * 0.46f);
                ShopUi.ChamferPath(p, top, Mathf.Max(2f, chamfer - 3f));
                p.fillColor = ShopUi.WithAlpha(lit, Interactive ? 0.55f : 0.35f);
                p.Fill();
                Rect topSoft = new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height * 0.22f);
                ShopUi.ChamferPath(p, topSoft, Mathf.Max(2f, chamfer - 3f));
                p.fillColor = new Color(1f, 1f, 1f, Interactive ? 0.10f : 0.04f);
                p.Fill();
            }

            // sombra inferior
            Rect bottom = new Rect(r.x + 4f, r.y + r.height * 0.66f, r.width - 8f, r.height * 0.34f - 4f);
            if (bottom.height > 1f)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(bottom.xMin, bottom.yMin));
                p.LineTo(new Vector2(bottom.xMax, bottom.yMin));
                p.LineTo(new Vector2(bottom.xMax - chamfer * 0.6f, bottom.yMax));
                p.LineTo(new Vector2(bottom.xMin + chamfer * 0.6f, bottom.yMax));
                p.ClosePath();
                p.fillColor = new Color(0f, 0f, 0f, 0.20f);
                p.Fill();
            }

            // filete interno fino na cor de destaque
            ShopUi.ChamferPath(p, ShopUi.Inset(r, 5f), Mathf.Max(2f, chamfer - 3f));
            p.strokeColor = ShopUi.WithAlpha(accent, Interactive ? 0.55f : 0.25f);
            p.lineWidth = 1f;
            p.Stroke();

            // moldura dourada externa
            ShopUi.ChamferPath(p, ShopUi.Inset(r, 1f), chamfer);
            p.strokeColor = border;
            p.lineWidth = 2f;
            p.Stroke();
        }
    }
}
