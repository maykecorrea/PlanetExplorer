using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Paleta, escala de espaçamento e recursos compartilhados da moldura cósmica neon
    /// (uGUI: <see cref="CosmicNeonGraphic"/> · UI Toolkit: <see cref="CosmicNeonFrameElement"/> + CosmicNeon.uss).
    /// Uma fonte de verdade: qualquer painel novo usa estas cores/medidas e fica igual aos demais.
    /// </summary>
    public static class CosmicNeonTheme
    {
        public const string ShaderResource = "Shaders/UI/UI_CosmicNeon";
        public const string ShaderName = "UI/PD/CosmicNeon";
        public const string UssResource = "UI/CosmicNeon";

        // Paleta (#0A0F24 vidro · #36E0FF ciano · #8A5CFF violeta)
        public static readonly Color Glass = new Color(0.039f, 0.059f, 0.141f, 0.92f);
        public static readonly Color GlassDeep = new Color(0.020f, 0.030f, 0.080f, 0.96f);
        public static readonly Color NeonCyan = new Color(0.212f, 0.878f, 1.000f, 1f);
        public static readonly Color NeonViolet = new Color(0.541f, 0.361f, 1.000f, 1f);
        public static readonly Color TextTitle = new Color(0.918f, 0.969f, 1.000f, 1f);   // #EAF7FF (= CosmicTheme.TextTitle)
        public static readonly Color TextBody = new Color(0.769f, 0.824f, 0.925f, 1f);    // #C4D2EC (= CosmicTheme.TextBody)
        public static readonly Color TextMuted = new Color(0.541f, 0.592f, 0.722f, 1f);   // #8A97B8 (= CosmicTheme.TextMuted)
        public static readonly Color TextKey = new Color(0.86f, 0.97f, 1.00f, 1f);
        public static readonly Color TextAccent = new Color(0.55f, 0.92f, 1.00f, 1f);

        // Escala 8 / 12 / 16 (lei do Mayke: tudo sob medida)
        public const float PadS = 8f;
        public const float PadM = 12f;
        public const float PadL = 16f;

        public const float PulsePeriodSeconds = 6f;
        public const float PanelChamfer = 14f;
        public const float PanelGlowPad = 18f;
        public const float TitleBarHeight = 40f;

        public static Color NeonAt(float t) => Color.Lerp(NeonCyan, NeonViolet, Mathf.Clamp01(t));

        static Material _material;
        static Texture2D _starfield;

        /// <summary>Material único compartilhado (todos os CosmicNeonGraphic batem no mesmo draw call).</summary>
        public static Material SharedMaterial
        {
            get
            {
                if (_material != null) return _material;
                var shader = Resources.Load<Shader>(ShaderResource);
                if (shader == null) shader = Shader.Find(ShaderName);
                if (shader == null) return null;
                _material = new Material(shader) { name = "PD_CosmicNeon_Shared", hideFlags = HideFlags.DontSave };
                _material.SetColor("_NeonA", NeonCyan);
                _material.SetColor("_NeonB", NeonViolet);
                _material.SetColor("_Glass", Glass);
                _material.SetFloat("_PulsePeriod", PulsePeriodSeconds);
                return _material;
            }
        }

        /// <summary>Desliga/religa a animação (perfil leve). Não aloca.</summary>
        public static void SetAnimated(bool animated)
        {
            var m = SharedMaterial;
            if (m != null) m.SetFloat("_AnimSpeed", animated ? 1f : 0f);
        }

        /// <summary>
        /// Textura de campo estelar/nebulosa procedural (gerada uma vez, 256², repetível) para os painéis UI Toolkit,
        /// que não usam o shader uGUI. Determinística (semente fixa) — sem arte de IA.
        /// </summary>
        public static Texture2D Starfield
        {
            get
            {
                if (_starfield != null) return _starfield;
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = "PD_CosmicStarfield",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave
                };
                var px = new Color32[n * n];
                var rng = new System.Random(20261129);
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / (float)n, v = y / (float)n;
                        float neb = TileNoise(u * 3f, v * 3f, 3) * 0.6f + TileNoise(u * 7f, v * 7f, 7) * 0.4f;
                        float neb2 = TileNoise(u * 5f + 0.37f, v * 5f + 0.11f, 5);
                        float vio = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.95f, neb));
                        float cya = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 1.0f, neb2));
                        float r = NeonViolet.r * vio * 0.55f + NeonCyan.r * cya * 0.3f;
                        float g = NeonViolet.g * vio * 0.55f + NeonCyan.g * cya * 0.3f;
                        float b = NeonViolet.b * vio * 0.55f + NeonCyan.b * cya * 0.3f;
                        float a = Mathf.Clamp01(vio * 0.16f + cya * 0.10f);
                        px[y * n + x] = new Color(r, g, b, a);
                    }
                }
                for (int i = 0; i < 150; i++)
                {
                    int sx = rng.Next(n), sy = rng.Next(n);
                    float br = 0.35f + (float)rng.NextDouble() * 0.65f;
                    bool big = rng.NextDouble() < 0.12;
                    Plot(px, n, sx, sy, br);
                    if (big)
                    {
                        Plot(px, n, sx + 1, sy, br * 0.45f); Plot(px, n, sx - 1, sy, br * 0.45f);
                        Plot(px, n, sx, sy + 1, br * 0.45f); Plot(px, n, sx, sy - 1, br * 0.45f);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, false);
                _starfield = tex;
                return _starfield;
            }
        }

        static void Plot(Color32[] px, int n, int x, int y, float br)
        {
            x = (x % n + n) % n; y = (y % n + n) % n;
            var c = (Color)px[y * n + x];
            float a = Mathf.Clamp01(Mathf.Max(c.a, br * 0.85f));
            px[y * n + x] = new Color(Mathf.Lerp(c.r, 0.85f, br), Mathf.Lerp(c.g, 0.93f, br), Mathf.Lerp(c.b, 1f, br), a);
        }

        static float TileHash(int x, int y, int period)
        {
            x = (x % period + period) % period;
            y = (y % period + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263) ^ 0x9E3779B9u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }

        static float TileNoise(float x, float y, int period)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = TileHash(ix, iy, period), b = TileHash(ix + 1, iy, period);
            float c = TileHash(ix, iy + 1, period), d = TileHash(ix + 1, iy + 1, period);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static Texture2D _lineGradient;
        static Texture2D _glowStrip;

        /// <summary>Linha neon horizontal (ciano→violeta, pontas esmaecidas, núcleo claro no centro). 256×1.</summary>
        public static Texture2D LineGradient
        {
            get
            {
                if (_lineGradient != null) return _lineGradient;
                const int w = 256;
                var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false)
                { name = "PD_NeonLine", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    var c = NeonAt(u);
                    float center = Mathf.Exp(-Mathf.Pow((u - 0.5f) * 3.2f, 2f));
                    c = Color.Lerp(c, new Color(0.95f, 0.99f, 1f), center * 0.45f);
                    c.a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.12f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.12f));
                    tex.SetPixel(x, 0, c);
                }
                tex.Apply(false, false);
                _lineGradient = tex;
                return tex;
            }
        }

        /// <summary>Halo vertical (alfa máximo embaixo, some para cima) para glow de abas/sublinhados. 4×32, branco.</summary>
        public static Texture2D GlowStrip
        {
            get
            {
                if (_glowStrip != null) return _glowStrip;
                // halo 2D: gaussiana vertical centrada na linha + pontas que somem (nada de faixa chapada)
                const int w = 64, h = 16;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { name = "PD_NeonGlowStrip", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h * 2f - 1f;    // -1..1, linha no centro
                    float vy = Mathf.Exp(-v * v * 5.5f);
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w;
                        float ends = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.22f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.22f));
                        float centre = 0.55f + 0.45f * Mathf.Exp(-(u - 0.5f) * (u - 0.5f) * 6f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, vy * ends * centre));
                    }
                }
                tex.Apply(false, false);
                _glowStrip = tex;
                return tex;
            }
        }
    }
}
