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
        private readonly float _seed;
        private VisualElement _owner;
        private IVisualElementScheduledItem _tick;
        private static readonly List<Vector2> _poly = new List<Vector2>(16);
        private static readonly List<Vector2> _clipA = new List<Vector2>(24);
        private static readonly List<Vector2> _clipB = new List<Vector2>(24);
        private static readonly List<Vector2> _perim = new List<Vector2>(128);

        public CosmicSurface Surface { get => _surface; set { _surface = value; Dirty(); } }
        public Color Accent { get => _accent; set { _accent = value; Dirty(); } }
        public Color Accent2 { get => _accent2; set { _accent2 = value; Dirty(); } }
        public float Chamfer { get => _chamfer; set { _chamfer = Mathf.Max(0f, value); Dirty(); } }
        public float GlowPad { get => _glowPad; set { _glowPad = Mathf.Max(0f, value); Dirty(); } }
        public float Hover { get => _hover; set { value = Mathf.Clamp01(value); if (!Mathf.Approximately(value, _hover)) { _hover = value; Dirty(); } } }
        public bool Animated { get; set; } = !HudUiKit.CheapMotion;
        /// <summary>Só aura + borda neon + gemas, sem o vidro: para caixas que já têm arte (imagem de fundo do Flow).</summary>
        public bool FrameOnly { get => _frameOnly; set { _frameOnly = value; Dirty(); } }
        private bool _frameOnly;
        /// <summary>Fundo obsidiana bem escuro (quase preto) sem a faixa cinza clara de reflexo no topo.</summary>
        public bool DeepObsidianFill { get => _deepObsidianFill; set { _deepObsidianFill = value; Dirty(); } }
        private bool _deepObsidianFill;
        public VisualElement Owner => _owner;

        public CosmicSkin(CosmicSurface surface, Color accent, float seed = 0f)
        {
            _surface = surface;
            _accent = accent;
            _chamfer = CosmicTheme.DefaultChamfer(surface);
            _glowPad = CosmicTheme.DefaultGlow(surface);
            _seed = seed != 0f ? seed : Random.Range(0.1f, 9.9f);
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
            if (!Animated || _owner == null) return;
            int ms = _surface == CosmicSurface.Badge ? CosmicTheme.RepaintMs * 2 : CosmicTheme.RepaintMs;
            if (_tick == null) _tick = _owner.schedule.Execute(() => { if (_owner.resolvedStyle.display != DisplayStyle.None) _owner.MarkDirtyRepaint(); }).Every(ms);
            else _tick.Resume();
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

        /// <summary>Desenha a superfície em <paramref name="r"/> (a aura vaza GlowPad para fora).</summary>
        public void Paint(Painter2D p2, Rect r)
        {
            if (r.width < 2f || r.height < 2f) return;
            float t = Animated ? Now : 0f;
            float cham = CosmicTheme.ClampChamfer(_chamfer, r.width, r.height);
            p2.lineJoin = LineJoin.Miter;
            p2.lineCap = LineCap.Butt;

            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 1.7f + _seed);
            float head = Mathf.Repeat(t * CosmicTheme.CometSpeed + _seed * 0.1f, 1f);

            if (_surface == CosmicSurface.Divider) { DrawDivider(p2, r, t); return; }

            BuildChamfer(_poly, r, cham);

            float glowK = _surface == CosmicSurface.Badge ? 0.55f : (_surface == CosmicSurface.Energy ? 0.85f : 0.7f);
            float glowAmt = glowK * (0.55f + 0.25f * pulse + 0.4f * _hover);
            const int layers = 6;
            if (_glowPad > 0.5f)
            {
                for (int k = layers; k >= 1; k--)
                {
                    float w = _glowPad * 2f * k / layers;
                    float a = glowAmt * 0.11f * (1f - (k - 1f) / layers);
                    p2.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(_accent, _accent2, 0.25f), a);
                    p2.lineWidth = w;
                    StrokePoly(p2, _poly);
                }
            }

            if (_frameOnly) { }
            else if (_surface == CosmicSurface.Energy) DrawEnergyFill(p2, r, t);
            else DrawGlassFill(p2, r, t, pulse);

            DrawBorder(p2, r, cham, t, head);

            if ((_surface == CosmicSurface.Panel || _surface == CosmicSurface.Slot) && cham > 5f)
                DrawGems(p2, r, cham, t);
        }

        // ───────────────────────────── desenho ─────────────────────────────

        private static float Now => Time.realtimeSinceStartup;

        private void DrawGlassFill(Painter2D p2, Rect r, float t, float pulse)
        {
            Color top = _deepObsidianFill ? new Color(0.009f, 0.012f, 0.022f, 0.97f) : CosmicTheme.GlassTop;
            Color bot = _deepObsidianFill ? new Color(0.004f, 0.006f, 0.013f, 0.99f) : CosmicTheme.GlassBottom;
            if (_surface == CosmicSurface.Badge)
            {
                if (_deepObsidianFill)
                {
                    top = Color.Lerp(top, _accent * 0.14f, 0.28f); top.a = 0.95f;
                    bot = Color.Lerp(bot, _accent * 0.08f, 0.28f); bot.a = 0.97f;
                }
                else
                {
                    top = Color.Lerp(top, _accent * 0.32f, 0.45f); top.a = 0.88f;
                    bot = Color.Lerp(bot, _accent * 0.22f, 0.45f); bot.a = 0.90f;
                }
            }
            // Gradiente vertical em fatias.
            const int slices = 10;
            for (int s = 0; s < slices; s++)
            {
                float y0 = r.yMin + r.height * s / slices;
                float y1 = r.yMin + r.height * (s + 1) / slices + 0.6f;
                ClipY(_poly, y0, y1, _clipA);
                if (_clipA.Count < 3) continue;
                p2.fillColor = Color.Lerp(top, bot, (s + 0.5f) / slices);
                FillPoly(p2, _clipA);
            }

            float minSide = Mathf.Min(r.width, r.height);
            // Nebulosa: manchas suaves concêntricas que derivam devagar (dentro do chanfro).
            if (_surface != CosmicSurface.Badge)
            {
                for (int b = 0; b < 3; b++)
                {
                    float ph = _seed * 3.1f + b * 2.1f;
                    float cx = r.xMin + r.width * (0.22f + 0.56f * (0.5f + 0.5f * Mathf.Sin(t * 0.05f + ph)));
                    float cy = r.yMin + r.height * (0.25f + 0.5f * (0.5f + 0.5f * Mathf.Cos(t * 0.04f + ph * 1.3f)));
                    float maxR = Mathf.Min(cx - r.xMin, r.xMax - cx, cy - r.yMin, r.yMax - cy) * 0.92f;
                    float rad = Mathf.Min(minSide * (0.38f + 0.12f * b), maxR);
                    if (rad < 6f) continue;
                    Color nc = b % 2 == 0 ? _accent2 : _accent;
                    // 12 camadas bem fracas = degradê suave (4 camadas fortes davam anéis/bandas visíveis).
                    const int rings = 12;
                    for (int ring = rings; ring >= 1; ring--)
                    {
                        float k = ring / (float)rings;
                        p2.fillColor = CosmicTheme.WithAlpha(nc, 0.0085f);
                        p2.BeginPath();
                        p2.Arc(new Vector2(cx, cy), rad * Mathf.Sqrt(k), 0f, 360f);
                        p2.Fill();
                    }
                }
            }

            // Slot: brilho radial da raridade.
            if (_surface == CosmicSurface.Slot)
            {
                var c = r.center;
                float rad = minSide * 0.5f;
                for (int ring = 10; ring >= 1; ring--)
                {
                    p2.fillColor = CosmicTheme.WithAlpha(_accent, 0.036f * (0.8f + 0.4f * pulse + 0.4f * _hover));
                    p2.BeginPath();
                    p2.Arc(c, rad * Mathf.Sqrt(ring / 10f), 0f, 360f);
                    p2.Fill();
                }
            }

            // Estrelas cintilando.
            if (_surface != CosmicSurface.Badge)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(r.width * r.height / 2600f), 4, 46);
                for (int i = 0; i < n; i++)
                {
                    float hx = Hash(i * 1.7f + _seed), hy = Hash(i * 3.3f + _seed * 2f), hz = Hash(i * 5.9f + _seed * 3f);
                    var sp = new Vector2(r.xMin + 8f + hx * (r.width - 16f), r.yMin + 8f + hy * (r.height - 16f));
                    float tw = 0.45f + 0.55f * Mathf.Sin(t * (1.2f + hz * 2.6f) + hz * 40f);
                    float rad = 0.55f + hz * 0.9f;
                    p2.fillColor = new Color(0.86f, 0.93f, 1f, Mathf.Clamp01(0.25f + 0.6f * tw));
                    p2.BeginPath();
                    p2.Arc(sp, rad, 0f, 360f);
                    p2.Fill();
                    if (hz > 0.86f)
                    {
                        float fl = 3.5f + 2.5f * tw;
                        p2.strokeColor = new Color(0.8f, 0.92f, 1f, 0.35f * tw);
                        p2.lineWidth = 0.7f;
                        p2.BeginPath(); p2.MoveTo(sp - new Vector2(fl, 0f)); p2.LineTo(sp + new Vector2(fl, 0f)); p2.Stroke();
                        p2.BeginPath(); p2.MoveTo(sp - new Vector2(0f, fl)); p2.LineTo(sp + new Vector2(0f, fl)); p2.Stroke();
                    }
                }
            }

            // Reflexo de vidro no topo + rim light interno (omitido no modo DeepObsidianFill para manter preto limpo sem faixa cinza).
            if (!_deepObsidianFill)
                DrawSheen(p2, r, 0.42f, 0.040f + 0.02f * _hover);
            p2.strokeColor = CosmicTheme.WithAlpha(_accent, 0.12f + 0.08f * _hover);
            p2.lineWidth = 6f;
            StrokePoly(p2, _poly);
            if (_surface == CosmicSurface.Panel)
            {
                float inset = 5f;
                var ri = new Rect(r.xMin + inset, r.yMin + inset, r.width - 2f * inset, r.height - 2f * inset);
                BuildChamfer(_clipB, ri, Mathf.Max(0f, CosmicTheme.ClampChamfer(_chamfer, r.width, r.height) - inset * 0.6f));
                p2.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(_accent, _accent2, 0.5f), 0.28f);
                p2.lineWidth = 1f;
                StrokePoly(p2, _clipB);
            }
        }

        private void DrawEnergyFill(Painter2D p2, Rect r, float t)
        {
            Color hi = Color.Lerp(_accent, Color.white, 0.30f) * (1f + 0.15f * _hover);
            Color lo = _accent * 0.60f;
            hi.a = lo.a = 0.98f;
            const int slices = 10;
            for (int s = 0; s < slices; s++)
            {
                float y0 = r.yMin + r.height * s / slices;
                float y1 = r.yMin + r.height * (s + 1) / slices + 0.6f;
                ClipY(_poly, y0, y1, _clipA);
                if (_clipA.Count < 3) continue;
                p2.fillColor = Color.Lerp(hi, lo, (s + 0.5f) / slices);
                FillPoly(p2, _clipA);
            }
            // Faixa de energia diagonal correndo (2 camadas: halo + núcleo).
            float span = r.width + 120f;
            float bx = r.xMin - 60f + Mathf.Repeat(t * 0.33f + _seed * 0.1f, 1f) * span;
            DrawBand(p2, r, bx, 26f, new Color(1f, 1f, 1f, 0.14f));
            DrawBand(p2, r, bx, 9f, new Color(1f, 1f, 1f, 0.30f));
            // Brilho de vidro no topo.
            DrawSheen(p2, r, 0.50f, 0.12f);
        }

        /// <summary>Reflexo de vidro que some aos poucos (fatias com alfa decrescente): sem linha dura no meio.</summary>
        private void DrawSheen(Painter2D p2, Rect r, float frac, float alphaTop)
        {
            const int slices = 6;
            float h = r.height * frac;
            for (int s = 0; s < slices; s++)
            {
                float y0 = r.yMin + h * s / slices;
                float y1 = r.yMin + h * (s + 1) / slices + 0.5f;
                ClipY(_poly, y0, y1, _clipA);
                if (_clipA.Count < 3) continue;
                float k = 1f - (s + 0.5f) / slices;
                p2.fillColor = new Color(1f, 1f, 1f, alphaTop * k * k * 1.6f);
                FillPoly(p2, _clipA);
            }
        }

        private void DrawBand(Painter2D p2, Rect r, float centerX, float halfW, Color c)
        {
            float slant = r.height * 0.55f;
            // Faixa = região entre duas retas inclinadas; recorta no chanfro.
            Copy(_poly, _clipA);
            ClipHalfPlane(_clipA, new Vector2(1f, slant / r.height), centerX - halfW + slant * (r.yMin / r.height), true, _clipB);
            ClipHalfPlane(_clipB, new Vector2(1f, slant / r.height), centerX + halfW + slant * (r.yMin / r.height), false, _clipA);
            if (_clipA.Count < 3) return;
            p2.fillColor = c;
            FillPoly(p2, _clipA);
        }

        private void DrawBorder(Painter2D p2, Rect r, float cham, float t, float head)
        {
            BuildChamfer(_poly, r, cham);
            SamplePerimeter(_poly, 84, _perim);
            int n = _perim.Count;
            if (n < 2) return;
            float bw = _surface == CosmicSurface.Panel ? 1.6f : 1.25f;
            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 1.7f + _seed);
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                Vector2 a = _perim[i], b = _perim[(i + 1) % n];
                Color rim = Color.Lerp(_accent, _accent2, 0.5f + 0.5f * Mathf.Sin(u * 12.566f + t * 0.6f));
                if (_surface == CosmicSurface.Energy || _surface == CosmicSurface.Slot) rim = Color.Lerp(_accent, rim, 0.35f);
                if (_surface == CosmicSurface.Energy) rim = Color.Lerp(rim, Color.white, 0.45f);
                float run = Mathf.Max(Comet(u, head), Comet(u, Mathf.Repeat(head + 0.5f, 1f)));
                Color hot = Color.Lerp(rim, Color.white, 0.7f);
                if (run > 0.02f)
                {
                    p2.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(rim, hot, 0.5f), 0.30f * run);
                    p2.lineWidth = bw + 6f * run;
                    p2.lineCap = LineCap.Round;
                    p2.BeginPath(); p2.MoveTo(a); p2.LineTo(b); p2.Stroke();
                }
                p2.lineCap = LineCap.Round;
                p2.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(rim, hot, run), pulse);
                p2.lineWidth = bw + run * 0.8f;
                p2.BeginPath(); p2.MoveTo(a); p2.LineTo(b); p2.Stroke();
            }
            p2.lineCap = LineCap.Butt;
        }

        private void DrawGems(Painter2D p2, Rect r, float cham, float t)
        {
            float gr = _surface == CosmicSurface.Panel ? 4.4f : 3.4f;
            float h = cham * 0.5f;
            var pts = new[]
            {
                new Vector2(r.xMin + h, r.yMin + h), new Vector2(r.xMax - h, r.yMin + h),
                new Vector2(r.xMax - h, r.yMax - h), new Vector2(r.xMin + h, r.yMax - h)
            };
            for (int k = 0; k < 4; k++)
            {
                float gp = 0.6f + 0.4f * Mathf.Sin(t * 2.2f + k * 1.57f);
                Diamond(p2, pts[k], gr * 2.4f, CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.16f * gp));
                Diamond(p2, pts[k], gr * 1.6f, CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.22f * gp));
                Diamond(p2, pts[k], gr, Color.Lerp(CosmicTheme.Gold, Color.white, 0.35f * gp));
            }
            if (_surface == CosmicSurface.Panel && r.width > 120f)
            {
                var top = new Vector2(r.center.x, r.yMin);
                Diamond(p2, top, 12f, CosmicTheme.WithAlpha(_accent, 0.18f));
                Diamond(p2, top, 5f, Color.Lerp(_accent, Color.white, 0.5f));
                var bot = new Vector2(r.center.x, r.yMax);
                Diamond(p2, bot, 9f, CosmicTheme.WithAlpha(_accent2, 0.18f));
                Diamond(p2, bot, 3.6f, Color.Lerp(_accent2, Color.white, 0.4f));
            }
        }

        private void DrawDivider(Painter2D p2, Rect r, float t)
        {
            float cy = r.center.y;
            const int segs = 40;
            float head = Mathf.Repeat(t * 0.25f + _seed, 1f);
            for (int i = 0; i < segs; i++)
            {
                float u0 = (float)i / segs, u1 = (float)(i + 1) / segs;
                float um = (u0 + u1) * 0.5f;
                float fade = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(um * 2f - 1f)), 1.4f);
                float run = Comet(um, head);
                Color c = Color.Lerp(Color.Lerp(_accent, _accent2, um), Color.white, run * 0.7f);
                p2.strokeColor = CosmicTheme.WithAlpha(c, fade * (0.85f + run));
                p2.lineWidth = 1.2f + run;
                p2.BeginPath();
                p2.MoveTo(new Vector2(Mathf.Lerp(r.xMin, r.xMax, u0), cy));
                p2.LineTo(new Vector2(Mathf.Lerp(r.xMin, r.xMax, u1), cy));
                p2.Stroke();
            }
            Diamond(p2, r.center, 9f, CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.22f));
            Diamond(p2, r.center, 4f, CosmicTheme.Gold);
        }

        // ───────────────────────────── geometria ─────────────────────────────

        private static float Comet(float u, float head)
        {
            float d = Mathf.Repeat(head - u, 1f);
            float tail = Mathf.Clamp01(1f - d / 0.16f);
            return tail * tail * tail;
        }

        private static float Hash(float x)
        {
            float s = Mathf.Sin(x * 127.1f + 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        private static void Diamond(Painter2D p2, Vector2 c, float r, Color col)
        {
            p2.fillColor = col;
            p2.BeginPath();
            p2.MoveTo(c + new Vector2(0f, -r));
            p2.LineTo(c + new Vector2(r, 0f));
            p2.LineTo(c + new Vector2(0f, r));
            p2.LineTo(c + new Vector2(-r, 0f));
            p2.ClosePath();
            p2.Fill();
        }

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

        private static void Copy(List<Vector2> src, List<Vector2> dst)
        {
            dst.Clear();
            dst.AddRange(src);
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
