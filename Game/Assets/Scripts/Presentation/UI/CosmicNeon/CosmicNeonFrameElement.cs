using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Moldura cósmica neon para UI Toolkit (mesma linguagem do shader uGUI UI/PD/CosmicNeon):
    /// vidro escuro chanfrado com nebulosa/estrelas, aresta 1,5 px ciano→violeta, bloom suave por camadas,
    /// ornamentos facetados nos cantos e um pulso de luz percorrendo a borda a cada ~6 s.
    /// Desenho vetorial (Painter2D); a animação só redesenha ESTE elemento a ~30 Hz enquanto ele está visível
    /// (pontos do contorno em array fixo → sem alocação por frame).
    /// Uso: <c>var frame = CosmicNeonFrameElement.Wrap(window)</c> ou <c>new CosmicNeonFrameElement(Mode.Panel)</c> como fundo absoluto.
    /// </summary>
    public sealed class CosmicNeonFrameElement : VisualElement
    {
        public enum Mode { Panel, Card }

        public const string UssClass = "pd-neon-frame";
        public const int RepaintIntervalMs = 33;

        readonly Mode _mode;
        readonly VisualElement _stars;
        readonly Vector2[] _poly = new Vector2[8];
        readonly float[] _cum = new float[9];
        IVisualElementScheduledItem _tick;
        float _chamfer;

        public float Chamfer { get => _chamfer; set { _chamfer = Mathf.Max(0f, value); MarkDirtyRepaint(); } }
        public bool Animated { get; set; } = true;
        float _highlight;
        public float Highlight { get => _highlight; set { if (!Mathf.Approximately(_highlight, value)) { _highlight = value; MarkDirtyRepaint(); } } }

        public CosmicNeonFrameElement() : this(Mode.Panel) { }

        public CosmicNeonFrameElement(Mode mode)
        {
            _mode = mode;
            _chamfer = mode == Mode.Panel ? CosmicNeonTheme.PanelChamfer : 8f;
            AddToClassList(UssClass);
            AddToClassList(mode == Mode.Panel ? "pd-neon-frame--panel" : "pd-neon-frame--card");
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;

            // campo estelar procedural recortado por raio (inset 4 → nunca vaza o chanfro)
            _stars = new VisualElement { pickingMode = PickingMode.Ignore, name = "NeonStars" };
            _stars.style.position = Position.Absolute;
            float inset = mode == Mode.Panel ? 4f : 3f;
            _stars.style.left = inset; _stars.style.top = inset; _stars.style.right = inset; _stars.style.bottom = inset;
            float r = mode == Mode.Panel ? 12f : 6f;
            _stars.style.borderTopLeftRadius = r; _stars.style.borderTopRightRadius = r;
            _stars.style.borderBottomLeftRadius = r; _stars.style.borderBottomRightRadius = r;
            _stars.style.backgroundImage = new StyleBackground(CosmicNeonTheme.Starfield);
            _stars.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            _stars.style.backgroundSize = new BackgroundSize(256f, 256f);
            _stars.style.opacity = mode == Mode.Panel ? 1f : 0.55f;
            Add(_stars);

            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(_ => StartTicking());
            RegisterCallback<DetachFromPanelEvent>(_ => StopTicking());
        }

        /// <summary>Coloca a moldura como primeiro filho (fundo) do elemento e o marca como janela neon.</summary>
        public static CosmicNeonFrameElement Wrap(VisualElement host, Mode mode = Mode.Panel)
        {
            var f = new CosmicNeonFrameElement(mode);
            host.AddToClassList(mode == Mode.Panel ? "pd-neon-window" : "pd-neon-card");
            host.Insert(0, f);
            return f;
        }

        void StartTicking()
        {
            if (_mode != Mode.Panel) return;
            if (_tick == null) _tick = schedule.Execute(Tick).Every(RepaintIntervalMs);
            else _tick.Resume();
        }

        void StopTicking() => _tick?.Pause();

        void Tick()
        {
            if (!Animated || panel == null) return;
            for (VisualElement e = this; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.opacity <= 0.001f) return;
            MarkDirtyRepaint();
        }

        void BuildPoly(Rect r, float c)
        {
            float x0 = r.xMin, y0 = r.yMin, x1 = r.xMax, y1 = r.yMax;
            _poly[0] = new Vector2(x0 + c, y0); _poly[1] = new Vector2(x1 - c, y0);
            _poly[2] = new Vector2(x1, y0 + c); _poly[3] = new Vector2(x1, y1 - c);
            _poly[4] = new Vector2(x1 - c, y1); _poly[5] = new Vector2(x0 + c, y1);
            _poly[6] = new Vector2(x0, y1 - c); _poly[7] = new Vector2(x0, y0 + c);
            _cum[0] = 0f;
            for (int i = 0; i < 8; i++) _cum[i + 1] = _cum[i] + Vector2.Distance(_poly[i], _poly[(i + 1) & 7]);
        }

        void PathPoly(Painter2D p)
        {
            p.BeginPath();
            p.MoveTo(_poly[0]);
            for (int i = 1; i < 8; i++) p.LineTo(_poly[i]);
            p.ClosePath();
        }

        Vector2 PointAt(float s)
        {
            float L = _cum[8];
            s = Mathf.Repeat(s, L);
            for (int i = 0; i < 8; i++)
            {
                if (s <= _cum[i + 1])
                {
                    float seg = _cum[i + 1] - _cum[i];
                    float t = seg > 0.001f ? (s - _cum[i]) / seg : 0f;
                    return Vector2.Lerp(_poly[i], _poly[(i + 1) & 7], t);
                }
            }
            return _poly[0];
        }

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (rect.width < 8f || rect.height < 8f) return;
            var p = ctx.painter2D;
            float c = Mathf.Min(_chamfer, Mathf.Min(rect.width, rect.height) * 0.25f);
            bool panelMode = _mode == Mode.Panel;
            float t = Time.realtimeSinceStartup;
            Color cyan = CosmicNeonTheme.NeonCyan, violet = CosmicNeonTheme.NeonViolet;

            float hl = Mathf.Clamp01(Highlight);
            EnsureGradients(rect, hl);
            float[] widths = panelMode ? BloomPanel : BloomCard;

            // 1) bloom externo em camadas (fora da forma, atrás de tudo)
            BuildPoly(new Rect(rect.x + 0.75f, rect.y + 0.75f, rect.width - 1.5f, rect.height - 1.5f), c);
            p.lineJoin = LineJoin.Miter;
            for (int i = 0; i < widths.Length; i++)
            {
                p.lineWidth = widths[i];
                p.strokeFillGradient = _gBloom[i];
                PathPoly(p);
                p.Stroke();
            }

            // 2) vidro (gradiente vertical azul-marinho profundo)
            p.fillGradient = _gGlass;
            PathPoly(p);
            p.Fill();

            // 3) bisel interno (segunda linha, bem fraca)
            BuildPoly(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, rect.height - 10f), Mathf.Max(0f, c - 2f));
            p.lineWidth = 1f;
            p.strokeFillGradient = _gBevel;
            PathPoly(p);
            p.Stroke();

            // 4) aresta neon nítida
            BuildPoly(new Rect(rect.x + 0.75f, rect.y + 0.75f, rect.width - 1.5f, rect.height - 1.5f), c);
            p.lineWidth = 1.5f;
            p.strokeFillGradient = _gEdge;
            PathPoly(p);
            p.Stroke();

            if (!panelMode) return;

            // 5) ornamentos facetados: chanfros mais grossos, linha paralela interna, losango cravado e traços de acento
            for (int k = 0; k < 4; k++)
            {
                Vector2 a0 = _poly[(k * 2 + 7) & 7], a1 = _poly[(k * 2) & 7];   // chanfro do canto k
                Vector2 mid = (a0 + a1) * 0.5f;
                Vector2 inward = (rect.center - mid).normalized;
                Color cc = k == 0 ? cyan : k == 2 ? violet : Color.Lerp(cyan, violet, 0.5f);
                p.lineWidth = 2.6f;
                p.strokeColor = WithA(Color.Lerp(cc, Color.white, 0.25f), 0.95f);
                p.BeginPath(); p.MoveTo(a0); p.LineTo(a1); p.Stroke();
                // faceta: triângulo translúcido entre o chanfro e a paralela interna
                Vector2 b0 = a0 + inward * 7.5f, b1 = a1 + inward * 7.5f;
                p.fillColor = WithA(cc, 0.16f);
                p.BeginPath(); p.MoveTo(a0); p.LineTo(a1); p.LineTo(b1); p.LineTo(b0); p.ClosePath(); p.Fill();
                p.lineWidth = 1f;
                p.strokeColor = WithA(cc, 0.75f);
                p.BeginPath(); p.MoveTo(b0); p.LineTo(b1); p.Stroke();
                // losango sobre o chanfro + halo
                float d = 4.2f;
                p.fillColor = WithA(cc, 0.22f);
                Diamond(p, mid, d + 3f); p.Fill();
                p.fillColor = WithA(Color.Lerp(cc, Color.white, 0.55f), 1f);
                Diamond(p, mid, d); p.Fill();
                // traços seguindo as arestas a partir do chanfro (4 u para dentro)
                p.lineWidth = 1f;
                p.strokeColor = WithA(cc, 0.6f);
                Vector2 e0 = (a0 - _poly[(k * 2 + 6) & 7]).normalized;   // direção da aresta que chega em a0
                Vector2 e1 = (a1 - _poly[(k * 2 + 1) & 7]).normalized;   // direção da aresta que sai de a1 (invertida)
                Vector2 n0 = new Vector2(-e0.y, e0.x); if (Vector2.Dot(n0, rect.center - a0) < 0f) n0 = -n0;
                Vector2 n1 = new Vector2(-e1.y, e1.x); if (Vector2.Dot(n1, rect.center - a1) < 0f) n1 = -n1;
                p.BeginPath(); p.MoveTo(a0 + n0 * 4f - e0 * 3f); p.LineTo(a0 + n0 * 4f - e0 * 34f); p.Stroke();
                p.BeginPath(); p.MoveTo(a1 + n1 * 4f - e1 * 3f); p.LineTo(a1 + n1 * 4f - e1 * 34f); p.Stroke();
            }

            // 6) pulso de luz percorrendo a borda (~6 s) + eco oposto mais fraco
            float L = _cum[8];
            float pos = Mathf.Repeat(t / CosmicNeonTheme.PulsePeriodSeconds, 1f) * L;
            DrawPulse(p, pos, Mathf.Min(90f, L * 0.06f), 1f);
            DrawPulse(p, pos + L * 0.5f, Mathf.Min(60f, L * 0.04f), 0.4f);
        }

        void DrawPulse(Painter2D p, float s, float half, float k)
        {
            const int steps = 10;
            for (int layer = 0; layer < 3; layer++)
            {
                float w = layer == 0 ? 9f : layer == 1 ? 4.5f : 1.8f;
                float a = (layer == 0 ? 0.10f : layer == 1 ? 0.22f : 0.95f) * k;
                for (int i = 0; i < steps; i++)
                {
                    float u0 = -1f + 2f * i / steps, u1 = -1f + 2f * (i + 1) / steps;
                    float fall = Mathf.Exp(-Mathf.Pow((u0 + u1) * 0.5f * 1.8f, 2f));
                    p.lineWidth = w;
                    p.lineCap = LineCap.Round;
                    p.strokeColor = new Color(0.86f, 0.98f, 1f, a * fall);
                    p.BeginPath();
                    p.MoveTo(PointAt(s + u0 * half));
                    p.LineTo(PointAt(s + u1 * half));
                    p.Stroke();
                }
            }
            p.lineCap = LineCap.Butt;
        }

        static void Diamond(Painter2D p, Vector2 c, float r)
        {
            p.BeginPath();
            p.MoveTo(c + new Vector2(0f, -r)); p.LineTo(c + new Vector2(r, 0f));
            p.LineTo(c + new Vector2(0f, r)); p.LineTo(c + new Vector2(-r, 0f));
            p.ClosePath();
        }


        readonly FillGradient[] _gBloom = new FillGradient[3];
        FillGradient _gGlass, _gBevel, _gEdge;
        Rect _gRect = new Rect(-1f, -1f, -1f, -1f);
        float _gHl = -1f;

        /// <summary>Gradientes só são refeitos quando o tamanho ou o destaque mudam (o pulso não aloca).</summary>
        void EnsureGradients(Rect rect, float hl)
        {
            if (rect == _gRect && Mathf.Approximately(hl, _gHl)) return;
            _gRect = rect; _gHl = hl;
            bool panelMode = _mode == Mode.Panel;
            Color cyan = CosmicNeonTheme.NeonCyan, violet = CosmicNeonTheme.NeonViolet;
            var a = new Vector2(rect.xMin, rect.yMin);
            var b = new Vector2(rect.xMax, rect.yMax);
            float[] alphas = panelMode ? BloomPanelA : BloomCardA;
            for (int i = 0; i < alphas.Length; i++)
            {
                float k = alphas[i] * (panelMode ? 1f : 0.5f + hl);
                _gBloom[i] = FillGradient.MakeLinearGradient(WithA(cyan, k), WithA(violet, k), a, b, AddressMode.Clamp);
            }
            var top = panelMode ? new Color(0.055f, 0.078f, 0.18f, 0.93f) : new Color(0.05f, 0.075f, 0.17f, 0.80f);
            var bot = panelMode ? new Color(0.020f, 0.030f, 0.080f, 0.95f) : new Color(0.02f, 0.03f, 0.075f, 0.84f);
            if (!panelMode && hl > 0f) { top = Color.Lerp(top, new Color(0.08f, 0.13f, 0.28f, 0.88f), hl); }
            _gGlass = FillGradient.MakeLinearGradient(top, bot, new Vector2(rect.center.x, rect.yMin), new Vector2(rect.center.x, rect.yMax), AddressMode.Clamp);
            _gBevel = FillGradient.MakeLinearGradient(WithA(cyan, panelMode ? 0.16f : 0.10f), WithA(violet, panelMode ? 0.12f : 0.08f), a, b, AddressMode.Clamp);
            float edgeA = panelMode ? 0.92f : 0.50f + 0.50f * hl;
            _gEdge = FillGradient.MakeLinearGradient(WithA(cyan, edgeA), WithA(violet, edgeA), a, b, AddressMode.Clamp);
        }

        static Color WithA(Color c, float a) { c.a = a; return c; }

        static readonly float[] BloomPanel = { 16f, 9f, 4.5f };
        static readonly float[] BloomPanelA = { 0.035f, 0.07f, 0.16f };
        static readonly float[] BloomCard = { 7f, 3.5f };
        static readonly float[] BloomCardA = { 0.05f, 0.12f };
    }

    /// <summary>Linha neon com halo (sublinhado de título, base de aba). Duas camadas de textura procedural.</summary>
    public sealed class CosmicNeonLineElement : VisualElement
    {
        public const string UssClass = "pd-neon-line";

        readonly VisualElement _glow;
        readonly VisualElement _core;

        public CosmicNeonLineElement(float glowHeight = 10f)
        {
            AddToClassList(UssClass);
            pickingMode = PickingMode.Ignore;
            style.height = 1.5f;
            style.flexShrink = 0;
            style.overflow = Overflow.Visible;
            _glow = new VisualElement { pickingMode = PickingMode.Ignore, name = "Glow" };
            _glow.style.position = Position.Absolute;
            _glow.style.left = 0; _glow.style.right = 0;
            _glow.style.top = 0.75f - glowHeight * 0.5f;   // halo centrado na linha
            _glow.style.height = glowHeight;
            _glow.style.backgroundImage = new StyleBackground(CosmicNeonTheme.GlowStrip);
            _glow.style.unityBackgroundImageTintColor = new Color(0.30f, 0.80f, 1f, 0.55f);
            Add(_glow);
            _core = new VisualElement { pickingMode = PickingMode.Ignore, name = "Core" };
            _core.style.position = Position.Absolute;
            _core.style.left = 0; _core.style.right = 0; _core.style.top = 0; _core.style.bottom = 0;
            _core.style.backgroundImage = new StyleBackground(CosmicNeonTheme.LineGradient);
            Add(_core);
        }

        public void SetGlow(float alpha) =>
            _glow.style.unityBackgroundImageTintColor = new Color(0.30f, 0.80f, 1f, Mathf.Clamp01(alpha));
    }
}
