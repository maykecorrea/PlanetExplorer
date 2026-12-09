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

            // Profundidade arquitetural: sombra obsidiana suave atrás do frame antes do rim cósmico.
            if (_glowPad > 0.5f && !_frameOnly)
            {
                float shW = Mathf.Min(_glowPad * 1.1f, 12f);
                p2.strokeColor = new Color(0.004f, 0.008f, 0.022f, 0.36f);
                p2.lineWidth = shW;
                StrokePoly(p2, _poly);
                p2.strokeColor = new Color(0.004f, 0.008f, 0.022f, 0.18f);
                p2.lineWidth = shW * 1.65f;
                StrokePoly(p2, _poly);
            }

            // Aura externa contida, profunda e limpa (sem névoa neon estourada).
            float glowK = _surface == CosmicSurface.Badge ? 0.24f
                        : (_surface == CosmicSurface.Energy ? 0.44f
                        : (_surface == CosmicSurface.Slot ? 0.32f : 0.36f));
            float glowAmt = glowK * (0.58f + 0.16f * pulse + 0.46f * _hover);
            const int layers = 4;
            if (_glowPad > 0.5f)
            {
                Color rimAuraCol = Color.Lerp(_accent, _accent2, 0.35f) * 0.86f;
                for (int k = layers; k >= 1; k--)
                {
                    float frac = k / (float)layers;
                    float fall = 1f - (k - 1f) / layers;
                    float w = _glowPad * 1.15f * frac;
                    float a = glowAmt * 0.052f * fall * fall;
                    p2.strokeColor = CosmicTheme.WithAlpha(rimAuraCol, a);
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
            // Vidro obsidiana profundo com gradiente rico e subtom sutil da cor de destaque (sem manchas/bolas borradas).
            Color top = _deepObsidianFill ? new Color(0.014f, 0.020f, 0.044f, 0.97f) : CosmicTheme.GlassTop;
            Color mid = _deepObsidianFill ? new Color(0.008f, 0.012f, 0.028f, 0.985f) : Color.Lerp(CosmicTheme.GlassTop, CosmicTheme.GlassBottom, 0.55f);
            Color bot = _deepObsidianFill ? new Color(0.004f, 0.006f, 0.016f, 0.995f) : CosmicTheme.GlassBottom;

            if (_surface == CosmicSurface.Badge)
            {
                float tintK = _deepObsidianFill ? 0.16f : 0.24f;
                float hoverBoost = 1f + 0.45f * _hover;
                top = Color.Lerp(top, _accent * (0.18f * hoverBoost), tintK); top.a = 0.95f;
                mid = Color.Lerp(mid, _accent * (0.10f * hoverBoost), tintK); mid.a = 0.97f;
                bot = Color.Lerp(bot, _accent2 * 0.08f, tintK * 0.7f); bot.a = 0.98f;
            }
            else
            {
                float topTint = _deepObsidianFill ? 0.07f : 0.11f;
                float botTint = _deepObsidianFill ? 0.05f : 0.09f;
                top = Color.Lerp(top, _accent * 0.24f, topTint + 0.06f * _hover); top.a = _deepObsidianFill ? 0.97f : 0.94f;
                bot = Color.Lerp(bot, _accent2 * 0.20f, botTint); bot.a = _deepObsidianFill ? 0.995f : 0.97f;
            }

            // Gradiente vertical profundo em 12 fatias suaves (3 pontos: topo -> núcleo -> abismo).
            const int slices = 12;
            for (int s = 0; s < slices; s++)
            {
                float y0 = r.yMin + r.height * s / slices;
                float y1 = r.yMin + r.height * (s + 1) / slices + 0.6f;
                ClipY(_poly, y0, y1, _clipA);
                if (_clipA.Count < 3) continue;
                float k = (s + 0.5f) / slices;
                p2.fillColor = k < 0.45f
                    ? Color.Lerp(top, mid, k / 0.45f)
                    : Color.Lerp(mid, bot, (k - 0.45f) / 0.55f);
                FillPoly(p2, _clipA);
            }

            // Flow interno atmosférico: faixas diagonais suaves e profundas deslizando no vidro (sem círculos borrados).
            if (_surface == CosmicSurface.Panel && r.width > 90f && r.height > 70f)
            {
                float span = r.width + r.height * 0.9f + 160f;
                float flow1 = r.xMin - 80f + Mathf.Repeat(t * 0.065f + _seed * 0.13f, 1f) * span;
                float flow2 = r.xMin - 80f + Mathf.Repeat(t * 0.042f + _seed * 0.37f + 0.52f, 1f) * span;
                float bandA = _deepObsidianFill ? 0.020f : 0.030f;
                DrawBand(p2, r, flow1, Mathf.Clamp(r.width * 0.14f, 24f, 96f), CosmicTheme.WithAlpha(_accent, bandA));
                DrawBand(p2, r, flow2, Mathf.Clamp(r.width * 0.11f, 20f, 76f), CosmicTheme.WithAlpha(_accent2, bandA * 0.85f));
            }

            // Micro-estrelas limpas e discretas (sem cruzes estouradas).
            if (_surface == CosmicSurface.Panel)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(r.width * r.height / 5800f), 3, 22);
                for (int i = 0; i < n; i++)
                {
                    float hx = Hash(i * 1.7f + _seed), hy = Hash(i * 3.3f + _seed * 2f), hz = Hash(i * 5.9f + _seed * 3f);
                    var sp = new Vector2(r.xMin + 10f + hx * (r.width - 20f), r.yMin + 10f + hy * (r.height - 20f));
                    float tw = 0.5f + 0.5f * Mathf.Sin(t * (0.85f + hz * 1.4f) + hz * 40f);
                    float rad = 0.45f + hz * 0.45f;
                    p2.fillColor = new Color(0.80f, 0.90f, 1f, Mathf.Clamp01(0.08f + 0.18f * tw));
                    p2.BeginPath();
                    p2.Arc(sp, rad, 0f, 360f);
                    p2.Fill();
                }
            }

            // Reflexo sutil no topo (muito contido) + vinheta interna escura para profundidade real.
            if (!_deepObsidianFill)
                DrawSheen(p2, r, 0.30f, 0.018f + 0.012f * _hover);

            // Sombra interna junto à borda: afunda o vidro e destaca o filete de energia sem ofuscar.
            p2.strokeColor = new Color(0.003f, 0.005f, 0.014f, 0.52f);
            p2.lineWidth = 3.2f;
            StrokePoly(p2, _poly);

            // Filete de bisel interno limpo (vidro duplo arquitetural).
            float inset = _surface == CosmicSurface.Panel ? 4.5f : 3.2f;
            if (r.width > inset * 4f && r.height > inset * 4f)
            {
                var ri = new Rect(r.xMin + inset, r.yMin + inset, r.width - 2f * inset, r.height - 2f * inset);
                BuildChamfer(_clipB, ri, Mathf.Max(0f, CosmicTheme.ClampChamfer(_chamfer, r.width, r.height) - inset * 0.65f));
                float bevelA = _surface == CosmicSurface.Panel ? (0.16f + 0.06f * _hover) : (0.09f + 0.08f * _hover);
                p2.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(_accent, _accent2, 0.45f), bevelA);
                p2.lineWidth = 0.85f;
                StrokePoly(p2, _clipB);
            }
        }

        private void DrawEnergyFill(Painter2D p2, Rect r, float t)
        {
            // Gradiente metálico/joia profundo e intenso (menos esbranquiçado, mais saturado e elegante).
            Color hi = Color.Lerp(_accent, Color.white, 0.10f) * (0.90f + 0.10f * _hover);
            Color mid = _accent * (0.76f + 0.08f * _hover);
            Color lo = _accent * 0.42f;
            hi.a = mid.a = lo.a = 0.98f;
            const int slices = 12;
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
            // Fluxo líquido diagonal suave e contínuo (menos branco estourado, mais brilho acetinado).
            float span = r.width + 140f;
            float bx = r.xMin - 70f + Mathf.Repeat(t * 0.24f + _seed * 0.1f, 1f) * span;
            Color sheenCol = Color.Lerp(_accent, Color.white, 0.72f);
            DrawBand(p2, r, bx, 30f, CosmicTheme.WithAlpha(sheenCol, 0.07f));
            DrawBand(p2, r, bx, 10f, CosmicTheme.WithAlpha(sheenCol, 0.15f));
            // Bisel luminoso fino na borda superior.
            DrawSheen(p2, r, 0.30f, 0.048f);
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
                p2.fillColor = new Color(0.92f, 0.96f, 1f, alphaTop * k * k * 1.4f);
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
            SamplePerimeter(_poly, 96, _perim);
            int n = _perim.Count;
            if (n < 2) return;
            float bw = _surface == CosmicSurface.Panel ? 1.35f : 1.10f;
            float baseAlpha = (_surface == CosmicSurface.Panel ? 0.72f : 0.62f) + 0.24f * _hover;
            float breathe = 0.92f + 0.08f * Mathf.Sin(t * 1.35f + _seed);
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                Vector2 a = _perim[i], b = _perim[(i + 1) % n];
                float wave = 0.5f + 0.5f * Mathf.Sin(u * 12.566f - t * 0.75f + _seed);
                Color rim = Color.Lerp(_accent, _accent2, wave);
                if (_surface == CosmicSurface.Energy || _surface == CosmicSurface.Slot) rim = Color.Lerp(_accent, rim, 0.30f);
                if (_surface == CosmicSurface.Energy) rim = Color.Lerp(rim, Color.white, 0.16f);

                // Fluxo contínuo de cauda longa (2 ondas harmônicas opostas) em vez de pontos brancos estourados.
                float flow = Mathf.Max(Comet(u, head), Comet(u, Mathf.Repeat(head + 0.5f, 1f)) * 0.58f);
                Color baseRim = rim * (0.78f + 0.18f * _hover);
                Color flowCore = Color.Lerp(rim, Color.white, 0.26f);

                if (flow > 0.03f)
                {
                    p2.strokeColor = CosmicTheme.WithAlpha(rim, (0.14f + 0.06f * _hover) * flow);
                    p2.lineWidth = bw + 2.4f * flow;
                    p2.lineCap = LineCap.Round;
                    p2.BeginPath(); p2.MoveTo(a); p2.LineTo(b); p2.Stroke();
                }

                p2.lineCap = LineCap.Round;
                float segA = Mathf.Clamp01(baseAlpha * breathe + flow * 0.30f);
                p2.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(baseRim, flowCore, flow * 0.85f), segA);
                p2.lineWidth = bw + flow * 0.45f;
                p2.BeginPath(); p2.MoveTo(a); p2.LineTo(b); p2.Stroke();
            }
            p2.lineCap = LineCap.Butt;
        }

        private void DrawGems(Painter2D p2, Rect r, float cham, float t)
        {
            float gr = _surface == CosmicSurface.Panel ? 3.4f : 2.6f;
            float h = cham * 0.5f;
            var pts = new[]
            {
                new Vector2(r.xMin + h, r.yMin + h), new Vector2(r.xMax - h, r.yMin + h),
                new Vector2(r.xMax - h, r.yMax - h), new Vector2(r.xMin + h, r.yMax - h)
            };
            Color deepGold = Color.Lerp(CosmicTheme.GoldDeep, CosmicTheme.Gold, 0.65f);
            for (int k = 0; k < 4; k++)
            {
                float gp = 0.65f + 0.35f * Mathf.Sin(t * 1.6f + k * 1.57f);
                Diamond(p2, pts[k], gr * 1.85f, CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.08f * gp));
                Diamond(p2, pts[k], gr, Color.Lerp(deepGold, Color.white, 0.16f * gp));
            }
            if (_surface == CosmicSurface.Panel && r.width > 120f)
            {
                var top = new Vector2(r.center.x, r.yMin);
                Diamond(p2, top, 7.5f, CosmicTheme.WithAlpha(_accent, 0.09f));
                Diamond(p2, top, 3.4f, Color.Lerp(_accent, Color.white, 0.22f));
                var bot = new Vector2(r.center.x, r.yMax);
                Diamond(p2, bot, 6.2f, CosmicTheme.WithAlpha(_accent2, 0.09f));
                Diamond(p2, bot, 2.8f, Color.Lerp(_accent2, Color.white, 0.18f));
            }
        }

        private void DrawDivider(Painter2D p2, Rect r, float t)
        {
            float cy = r.center.y;
            const int segs = 48;
            float head = Mathf.Repeat(t * 0.18f + _seed, 1f);
            for (int i = 0; i < segs; i++)
            {
                float u0 = (float)i / segs, u1 = (float)(i + 1) / segs;
                float um = (u0 + u1) * 0.5f;
                float fade = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(um * 2f - 1f)), 1.5f);
                float flow = Comet(um, head);
                Color grad = Color.Lerp(_accent, _accent2, um) * 0.85f;
                Color c = Color.Lerp(grad, Color.Lerp(grad, Color.white, 0.30f), flow);
                p2.strokeColor = CosmicTheme.WithAlpha(c, fade * (0.55f + 0.40f * flow));
                p2.lineWidth = 1.05f + flow * 0.55f;
                p2.BeginPath();
                p2.MoveTo(new Vector2(Mathf.Lerp(r.xMin, r.xMax, u0), cy));
                p2.LineTo(new Vector2(Mathf.Lerp(r.xMin, r.xMax, u1), cy));
                p2.Stroke();
            }
            Diamond(p2, r.center, 6.5f, CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.11f));
            Diamond(p2, r.center, 3.2f, Color.Lerp(CosmicTheme.GoldDeep, CosmicTheme.Gold, 0.72f));
        }

        // ───────────────────────────── geometria ─────────────────────────────

        private static float Comet(float u, float head)
        {
            // Cauda longa e fluida com entrada macia (sem pico agudo branco).
            float d = Mathf.Repeat(head - u, 1f);
            if (d > 0.34f) return 0f;
            float norm = 1f - d / 0.34f;
            float lead = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 0.045f));
            return norm * norm * (0.35f + 0.65f * lead);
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
