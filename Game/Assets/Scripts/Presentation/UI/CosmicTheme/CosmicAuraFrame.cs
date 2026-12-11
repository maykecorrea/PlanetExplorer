using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Pele cósmica desenhada com Painter2D (UI Toolkit, sem shader): aura em camadas, vidro com gradiente,
    /// nebulosa, estrelas cintilando, borda neon chanfrada com gradiente ciano↔violeta e 2 cometas correndo,
    /// gemas douradas nos chanfros; <see cref="CosmicSurface.Energy"/> = botão com gradiente e faixa de brilho.
    ///
    /// <see cref="Attach"/> NÃO cria filhos: o desenho entra no generateVisualContent do próprio elemento, ANTES
    /// do texto (Label/Button continuam com o texto por cima) e atrás dos filhos. Código que faz Clear()/indexa
    /// filhos não é afetado. A aura vaza <see cref="GlowPad"/> para fora do retângulo sem mudar o layout.
    /// </summary>
    public sealed class CosmicSkin
    {
        public const string SkinnedClass = "pd-cosmic-skinned";
        private static readonly ConditionalWeakTable<VisualElement, CosmicSkin> _skins = new ConditionalWeakTable<VisualElement, CosmicSkin>();

        private CosmicSurface _surface;
        private Color _accent;
        private Color _accent2 = CosmicTheme.Violet;
        private float _chamfer;
        private float _glowPad;
        private float _hover;
        private VisualElement _owner;
        private IVisualElementScheduledItem _tick;
        private static readonly List<Vector2> _poly = new List<Vector2>(16);
        private static readonly List<Vector2> _clipA = new List<Vector2>(24);
        private static readonly List<Vector2> _clipB = new List<Vector2>(24);

        public CosmicSurface Surface { get => _surface; set { _surface = value; Dirty(); } }
        public Color Accent { get => _accent; set { _accent = value; Dirty(); } }
        public Color Accent2 { get => _accent2; set { _accent2 = value; Dirty(); } }
        public float Chamfer { get => _chamfer; set { _chamfer = Mathf.Max(0f, value); Dirty(); } }
        public float GlowPad { get => _glowPad; set { _glowPad = Mathf.Max(0f, value); Dirty(); } }
        public float Hover { get => _hover; set { value = Mathf.Clamp01(value); if (!Mathf.Approximately(value, _hover)) { _hover = value; Dirty(); } } }
        public bool Animated { get; set; } = !HudUiKit.CheapMotion;
        /// <summary>Só borda limpa, sem preenchimento: para caixas que já têm arte (imagem de fundo do Flow).</summary>
        public bool FrameOnly { get => _frameOnly; set { _frameOnly = value; Dirty(); } }
        private bool _frameOnly;
        /// <summary>Fundo obsidiana bem escuro (quase preto) sem a faixa cinza clara de reflexo no topo.</summary>
        public bool DeepObsidianFill { get => _deepObsidianFill; set { _deepObsidianFill = value; Dirty(); } }
        private bool _deepObsidianFill;
        /// <summary>Quando true, preserva o vínculo CosmicSkin mas delega 100% do visual a molduras/artes 2D personalizadas.</summary>
        public bool SuppressDraw { get => _suppressDraw; set { _suppressDraw = value; Dirty(); } }
        private bool _suppressDraw;
        public VisualElement Owner => _owner;

        public CosmicSkin(CosmicSurface surface, Color accent, float seed = 0f)
        {
            _surface = surface;
            _accent = accent;
            _chamfer = CosmicTheme.DefaultChamfer(surface);
            _glowPad = CosmicTheme.DefaultGlow(surface);
        }

        private void Dirty() => _owner?.MarkDirtyRepaint();

        public static CosmicSkin Get(VisualElement e)
        {
            return e != null && _skins.TryGetValue(e, out var s) ? s : null;
        }

        /// <summary>Pinta a pele no próprio elemento (antes do texto/filhos) e anima a ~30 fps enquanto estiver no painel.</summary>
        public static CosmicSkin Attach(VisualElement e, CosmicSurface surface, Color accent)
        {
            if (e == null) return null;
            var existing = Get(e);
            if (existing != null) { existing._surface = surface; existing._accent = accent; existing.Dirty(); return existing; }
            var skin = new CosmicSkin(surface, accent) { _owner = e };
            _skins.Add(e, skin);
            // Prepend: o desenho da pele roda antes do texto do TextElement.
            var previous = e.generateVisualContent;
            e.generateVisualContent = skin.DrawOwner;
            if (previous != null) e.generateVisualContent += previous;
            e.AddToClassList(SkinnedClass);
            e.style.overflow = Overflow.Visible;
            StripFlatBox(e);
            e.RegisterCallback<AttachToPanelEvent>(_ => skin.StartTick());
            e.RegisterCallback<DetachFromPanelEvent>(_ => skin._tick?.Pause());
            if (e.panel != null) skin.StartTick();
            e.MarkDirtyRepaint();
            return skin;
        }

        internal void BindOwner(VisualElement e) { _owner = e; }

        internal void StartTick()
        {
            // Estilo clean arquitetural: sem animações pesadas em loop (zero repaint constante a 30fps).
            _tick?.Pause();
        }

        /// <summary>Zera fundo e borda planos inline (o desenho passa a ser da pele).</summary>
        public static void StripFlatBox(VisualElement e)
        {
            if (e == null) return;
            var clear = new Color(0f, 0f, 0f, 0f);
            e.style.backgroundColor = clear;
            e.style.borderTopColor = clear;
            e.style.borderBottomColor = clear;
            e.style.borderLeftColor = clear;
            e.style.borderRightColor = clear;
        }

        private void DrawOwner(MeshGenerationContext ctx)
        {
            var e = ctx.visualElement ?? _owner;
            if (e == null) return;
            var size = e.layout.size;
            if (float.IsNaN(size.x) || float.IsNaN(size.y)) return;
            Paint(ctx.painter2D, new Rect(0f, 0f, size.x, size.y));
        }

        /// <summary>Desenha a superfície limpa em <paramref name="r"/> (vidro escuro sutil, borda fina e sombra suave).</summary>
        public void Paint(Painter2D p2, Rect r)
        {
            if (_suppressDraw || r.width < 2f || r.height < 2f) return;
            float cham = CosmicTheme.ClampChamfer(_chamfer, r.width, r.height);
            p2.lineJoin = LineJoin.Miter;
            p2.lineCap = LineCap.Butt;

            if (_surface == CosmicSurface.Divider) { DrawDivider(p2, r, 0f); return; }

            BuildChamfer(_poly, r, cham);

            // Sombra arquitetural discreta (sem halo neon estourado).
            if (_glowPad > 0.5f && !_frameOnly)
            {
                float shW = Mathf.Min(_glowPad * 0.9f, 6f);
                p2.strokeColor = new Color(0.004f, 0.008f, 0.020f, 0.34f);
                p2.lineWidth = shW;
                StrokePoly(p2, _poly);
            }

            if (_frameOnly) { }
            else if (_surface == CosmicSurface.Energy) DrawEnergyFill(p2, r, 0f);
            else DrawGlassFill(p2, r, 0f, 0f);

            DrawBorder(p2, r, cham, 0f, 0f);
        }

        // ───────────────────────────── desenho ─────────────────────────────

        private void DrawGlassFill(Painter2D p2, Rect r, float t, float pulse)
        {
            // Vidro escuro clean e uniforme (gradiente vertical sutil, sem bolas, faixas diagonais ou estrelas).
            Color top = _deepObsidianFill ? new Color(0.036f, 0.050f, 0.088f, 0.95f) : new Color(0.052f, 0.072f, 0.122f, 0.94f);
            Color bot = _deepObsidianFill ? new Color(0.018f, 0.025f, 0.048f, 0.98f) : new Color(0.028f, 0.040f, 0.074f, 0.97f);

            if (_surface == CosmicSurface.Badge)
            {
                float hoverBoost = 0.04f + 0.08f * _hover;
                top = Color.Lerp(top, _accent, hoverBoost); top.a = 0.92f;
                bot = Color.Lerp(bot, _accent, hoverBoost * 0.45f); bot.a = 0.95f;
            }
            else if (_hover > 0.001f)
            {
                top = Color.Lerp(top, _accent, 0.045f * _hover); top.a = _deepObsidianFill ? 0.96f : 0.95f;
            }

            const int slices = 8;
            for (int s = 0; s < slices; s++)
            {
                float y0 = r.yMin + r.height * s / slices;
                float y1 = r.yMin + r.height * (s + 1) / slices + 0.6f;
                ClipY(_poly, y0, y1, _clipA);
                if (_clipA.Count < 3) continue;
                float k = (s + 0.5f) / slices;
                p2.fillColor = Color.Lerp(top, bot, k);
                FillPoly(p2, _clipA);
            }

            // Linha interna superior ultra-sutil para sensação de vidro lapidado.
            if (r.width > 24f && r.height > 16f)
            {
                float inset = Mathf.Max(chamferInset(r), 4f);
                p2.strokeColor = new Color(1f, 1f, 1f, 0.055f + 0.035f * _hover);
                p2.lineWidth = 1f;
                p2.BeginPath();
                p2.MoveTo(new Vector2(r.xMin + inset, r.yMin + 1.2f));
                p2.LineTo(new Vector2(r.xMax - inset, r.yMin + 1.2f));
                p2.Stroke();
            }
        }

        private float chamferInset(Rect r) => CosmicTheme.ClampChamfer(_chamfer, r.width, r.height) + 2f;

        private void DrawEnergyFill(Painter2D p2, Rect r, float t)
        {
            // Gradiente acetinado limpo e sofisticado (sem listras brancas diagonais).
            Color hi = Color.Lerp(_accent, Color.white, 0.12f + 0.08f * _hover);
            Color mid = Color.Lerp(_accent, Color.white, 0.04f * _hover) * 0.92f;
            Color lo = _accent * (0.76f + 0.06f * _hover);
            hi.a = mid.a = lo.a = 0.98f;
            const int slices = 10;
            for (int s = 0; s < slices; s++)
            {
                float y0 = r.yMin + r.height * s / slices;
                float y1 = r.yMin + r.height * (s + 1) / slices + 0.6f;
                ClipY(_poly, y0, y1, _clipA);
                if (_clipA.Count < 3) continue;
                float k = (s + 0.5f) / slices;
                p2.fillColor = k < 0.45f
                    ? Color.Lerp(hi, mid, k / 0.45f)
                    : Color.Lerp(mid, lo, (k - 0.45f) / 0.55f);
                FillPoly(p2, _clipA);
            }

            // Filete fino de luz no topo (acabamento acetinado clean).
            if (r.width > 24f && r.height > 14f)
            {
                float inset = chamferInset(r);
                p2.strokeColor = new Color(1f, 0.99f, 0.94f, 0.28f + 0.14f * _hover);
                p2.lineWidth = 1.1f;
                p2.BeginPath();
                p2.MoveTo(new Vector2(r.xMin + inset, r.yMin + 1.2f));
                p2.LineTo(new Vector2(r.xMax - inset, r.yMin + 1.2f));
                p2.Stroke();
            }
        }

        private void DrawBorder(Painter2D p2, Rect r, float cham, float t, float head)
        {
            BuildChamfer(_poly, r, cham);
            if (_poly.Count < 3) return;

            float bw = _surface == CosmicSurface.Panel ? 1.15f : 1.0f;
            Color borderColor;
            if (_surface == CosmicSurface.Energy)
            {
                borderColor = CosmicTheme.WithAlpha(Color.Lerp(_accent, Color.white, 0.34f), 0.72f + 0.22f * _hover);
            }
            else if (_surface == CosmicSurface.Panel)
            {
                float a = Mathf.Clamp01((_deepObsidianFill ? 0.34f : 0.42f) + 0.28f * _hover);
                borderColor = CosmicTheme.WithAlpha(_accent, a);
            }
            else
            {
                float a = Mathf.Clamp01(0.36f + 0.36f * _hover);
                borderColor = CosmicTheme.WithAlpha(_accent, a);
            }

            p2.lineJoin = LineJoin.Miter;
            p2.strokeColor = borderColor;
            p2.lineWidth = bw;
            StrokePoly(p2, _poly);
        }

        private void DrawDivider(Painter2D p2, Rect r, float t)
        {
            float cy = r.center.y;
            const int segs = 32;
            for (int i = 0; i < segs; i++)
            {
                float u0 = (float)i / segs, u1 = (float)(i + 1) / segs;
                float um = (u0 + u1) * 0.5f;
                float fade = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(um * 2f - 1f)), 1.6f);
                p2.strokeColor = CosmicTheme.WithAlpha(_accent, fade * 0.32f);
                p2.lineWidth = 1.0f;
                p2.BeginPath();
                p2.MoveTo(new Vector2(Mathf.Lerp(r.xMin, r.xMax, u0), cy));
                p2.LineTo(new Vector2(Mathf.Lerp(r.xMin, r.xMax, u1), cy));
                p2.Stroke();
            }
        }

        // ───────────────────────────── geometria ─────────────────────────────

        public static void BuildChamfer(List<Vector2> pts, Rect r, float c)
        {
            pts.Clear();
            if (c <= 0.01f)
            {
                pts.Add(new Vector2(r.xMin, r.yMin)); pts.Add(new Vector2(r.xMax, r.yMin));
                pts.Add(new Vector2(r.xMax, r.yMax)); pts.Add(new Vector2(r.xMin, r.yMax));
                return;
            }
            pts.Add(new Vector2(r.xMin + c, r.yMin)); pts.Add(new Vector2(r.xMax - c, r.yMin));
            pts.Add(new Vector2(r.xMax, r.yMin + c)); pts.Add(new Vector2(r.xMax, r.yMax - c));
            pts.Add(new Vector2(r.xMax - c, r.yMax)); pts.Add(new Vector2(r.xMin + c, r.yMax));
            pts.Add(new Vector2(r.xMin, r.yMax - c)); pts.Add(new Vector2(r.xMin, r.yMin + c));
        }

        private static void FillPoly(Painter2D p2, List<Vector2> pts)
        {
            p2.BeginPath();
            p2.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++) p2.LineTo(pts[i]);
            p2.ClosePath();
            p2.Fill();
        }

        private static void StrokePoly(Painter2D p2, List<Vector2> pts)
        {
            p2.BeginPath();
            p2.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++) p2.LineTo(pts[i]);
            p2.ClosePath();
            p2.Stroke();
        }

        /// <summary>Recorte do polígono convexo entre duas linhas horizontais.</summary>
        public static void ClipY(List<Vector2> src, float y0, float y1, List<Vector2> dst)
        {
            ClipHalfPlane(src, new Vector2(0f, 1f), y0, true, _clipB);
            ClipHalfPlane(_clipB, new Vector2(0f, 1f), y1, false, dst);
        }

        /// <summary>Sutherland–Hodgman contra dot(n,p) ≥ d (keepAbove) ou ≤ d.</summary>
        public static void ClipHalfPlane(List<Vector2> src, Vector2 n, float d, bool keepAbove, List<Vector2> dst)
        {
            var tmp = ReferenceEquals(src, dst) ? new List<Vector2>(src) : src;
            dst.Clear();
            int count = tmp.Count;
            if (count == 0) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = tmp[i], b = tmp[(i + 1) % count];
                float da = Vector2.Dot(n, a) - d, db = Vector2.Dot(n, b) - d;
                if (!keepAbove) { da = -da; db = -db; }
                bool ina = da >= 0f, inb = db >= 0f;
                if (ina) dst.Add(a);
                if (ina != inb)
                {
                    float k = da / (da - db);
                    dst.Add(a + (b - a) * k);
                }
            }
        }

        public static void SamplePerimeter(List<Vector2> poly, int samples, List<Vector2> dst)
        {
            dst.Clear();
            int n = poly.Count;
            if (n < 2) return;
            float total = 0f;
            for (int i = 0; i < n; i++) total += Vector2.Distance(poly[i], poly[(i + 1) % n]);
            if (total <= 0f) return;
            float step = total / samples;
            int seg = 0;
            float segStart = 0f;
            float segLen = Vector2.Distance(poly[0], poly[1 % n]);
            for (int s = 0; s < samples; s++)
            {
                float dist = s * step;
                while (dist > segStart + segLen && seg < n - 1)
                {
                    segStart += segLen;
                    seg++;
                    segLen = Vector2.Distance(poly[seg], poly[(seg + 1) % n]);
                }
                float k = segLen > 0f ? (dist - segStart) / segLen : 0f;
                dst.Add(Vector2.Lerp(poly[seg], poly[(seg + 1) % n], Mathf.Clamp01(k)));
            }
        }
    }

    /// <summary>Elemento independente com uma <see cref="CosmicSkin"/> (ex.: filete, fundo absoluto). Ignora o mouse.</summary>
    public sealed class CosmicAuraFrame : VisualElement
    {
        public const string UssClass = "pd-cosmic-aura";
        public CosmicSkin Skin { get; }

        public CosmicAuraFrame(CosmicSurface surface, Color accent)
        {
            name = "CosmicAura";
            AddToClassList(UssClass);
            pickingMode = PickingMode.Ignore;
            Skin = new CosmicSkin(surface, accent);
            Skin.BindOwner(this);
            generateVisualContent += ctx => Skin.Paint(ctx.painter2D, new Rect(0f, 0f, layout.width, layout.height));
            RegisterCallback<AttachToPanelEvent>(_ => Skin.StartTick());
        }

        /// <summary>Atalho: pele no próprio host (sem criar filhos). Mantido com este nome para as outras telas.</summary>
        public static CosmicSkin Wrap(VisualElement host, CosmicSurface surface, Color accent, float chamfer = -1f, float glow = -1f)
        {
            var s = CosmicSkin.Attach(host, surface, accent);
            if (s == null) return null;
            if (chamfer >= 0f) s.Chamfer = chamfer;
            if (glow >= 0f) s.GlowPad = glow;
            return s;
        }
    }
}
