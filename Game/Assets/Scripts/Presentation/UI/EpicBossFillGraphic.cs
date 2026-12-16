using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Preenchimento texturizado da barra épica de Boss (t806u, polimento):
    /// gradiente vertical carmesim escuro → vermelho-sangue, bisel interno (sombra nas bordas, chanfro claro),
    /// brilho especular no topo, ruído líquido/brasas procedural rolando devagar e reflexo aceso na ponta do HP.
    /// Textura gerada em código (tileável em X), desenhada por um RawImage recortado na fração de vida —
    /// sem shader próprio, um único draw por barra.
    /// </summary>
    public sealed class EpicBossFillGraphic : MonoBehaviour
    {
        private const int TexW = 256, TexH = 64;
        public float Fill = 1f;
        public float ScrollSpeed = 0.045f;
        /// <summary>0..1: esquenta a cor (vida baixa).</summary>
        public float Heat;

        private RawImage _raw;
        private RectTransform _rt;
        private Image _glint;
        private Image _glintGlow;
        private static Texture2D _tex;

        public static EpicBossFillGraphic Create(Transform fillParent)
        {
            var go = new GameObject("EpicBossFill", typeof(RectTransform));
            go.transform.SetParent(fillParent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0f, 0.5f);
            var fx = go.AddComponent<EpicBossFillGraphic>();
            fx.Build();
            return fx;
        }

        private void Build()
        {
            _rt = (RectTransform)transform;
            _raw = gameObject.AddComponent<RawImage>();
            _raw.texture = FillTexture();
            _raw.raycastTarget = false;

            // Reflexo da ponta: linha clara + halo suave
            var glowGo = new GameObject("EdgeGlow", typeof(RectTransform));
            glowGo.transform.SetParent(transform, false);
            var gr = (RectTransform)glowGo.transform;
            gr.anchorMin = new Vector2(1f, -0.15f); gr.anchorMax = new Vector2(1f, 1.15f);
            gr.sizeDelta = new Vector2(34f, 0f); gr.anchoredPosition = Vector2.zero;
            _glintGlow = glowGo.AddComponent<Image>();
            _glintGlow.sprite = GlowSprite();
            _glintGlow.color = new Color(1f, 0.55f, 0.35f, 0.55f);
            _glintGlow.raycastTarget = false;

            var lineGo = new GameObject("EdgeGlint", typeof(RectTransform));
            lineGo.transform.SetParent(transform, false);
            var lr = (RectTransform)lineGo.transform;
            lr.anchorMin = new Vector2(1f, 0f); lr.anchorMax = new Vector2(1f, 1f);
            lr.sizeDelta = new Vector2(3.5f, 0f); lr.anchoredPosition = new Vector2(-1f, 0f);
            _glint = lineGo.AddComponent<Image>();
            _glint.sprite = GlintSprite();
            _glint.color = new Color(1f, 0.92f, 0.78f, 0.95f);
            _glint.raycastTarget = false;
        }

        private void LateUpdate()
        {
            float f = Mathf.Clamp01(Fill);
            if (_rt != null) _rt.anchorMax = new Vector2(f, 1f);
            if (_raw != null)
            {
                // a textura fica presa à barra inteira (não estica quando a vida cai) e rola devagar
                _raw.uvRect = new Rect(Time.unscaledTime * ScrollSpeed, 0f, Mathf.Max(0.0001f, f) * 1.6f, 1f);
                _raw.color = Color.Lerp(Color.white, new Color(1f, 0.86f, 0.62f, 1f), Mathf.Clamp01(Heat) * 0.8f);
                _raw.enabled = f > 0.001f;
            }
            bool showEdge = f > 0.01f && f < 0.999f;
            float pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 4.2f);
            if (_glint != null) { _glint.enabled = f > 0.01f; _glint.color = new Color(1f, 0.92f, 0.78f, (showEdge ? 0.95f : 0.6f) * pulse); }
            if (_glintGlow != null) { _glintGlow.enabled = f > 0.01f; _glintGlow.color = new Color(1f, 0.5f + 0.2f * Heat, 0.3f, 0.5f * pulse); }
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Ruído de valor tileável em X com período <paramref name="px"/> células.</summary>
        private static float Noise(float x, float y, int px, int py)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % px) + px) % px, xb = (((x0 + 1) % px) + px) % px;
            float a = Mathf.Lerp(Hash(xa, y0), Hash(xb, y0), fx);
            float b = Mathf.Lerp(Hash(xa, y0 + 1), Hash(xb, y0 + 1), fx);
            return Mathf.Lerp(a, b, fy);
        }

        public static Texture2D FillTexture()
        {
            if (_tex != null) return _tex;
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                name = "epic_boss_fill_liquid",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            var px = new Color32[TexW * TexH];
            // paleta vertical (v: 0 base, 1 topo)
            var bottom = new Color(0.20f, 0.008f, 0.035f);
            var mid = new Color(0.56f, 0.035f, 0.08f);
            var upper = new Color(0.80f, 0.09f, 0.12f);
            for (int y = 0; y < TexH; y++)
            {
                float v = (y + 0.5f) / TexH;
                Color baseC = v < 0.5f ? Color.Lerp(bottom, mid, v / 0.5f) : Color.Lerp(mid, upper, (v - 0.5f) / 0.5f);
                for (int x = 0; x < TexW; x++)
                {
                    float u = (x + 0.5f) / TexW;
                    // líquido/brasas: fbm com domínio esticado na horizontal (veios que correm pela barra)
                    float n = 0f, amp = 0.55f, freq = 1f;
                    for (int o = 0; o < 4; o++)
                    {
                        int cells = 4 << o;
                        n += amp * Noise(u * cells + o * 3.1f, v * (cells * 0.5f) * 1.2f + o * 7.7f, cells, 64);
                        amp *= 0.5f; freq *= 2f;
                    }
                    float veins = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(n - 0.5f) * 3.2f), 2f); // veios claros
                    float ember = Mathf.Pow(Mathf.Clamp01((n - 0.62f) / 0.25f), 2f);
                    Color c = baseC * (0.62f + 0.72f * n);
                    c = Color.Lerp(c, new Color(1f, 0.36f, 0.16f), veins * 0.42f);
                    c = Color.Lerp(c, new Color(1f, 0.66f, 0.25f), ember * 0.55f);

                    // bisel interno: sombra encostada nas bordas de cima/baixo, chanfro claro logo dentro
                    float edge = Mathf.Min(v, 1f - v);
                    if (edge < 0.06f) c *= Mathf.Lerp(0.45f, 1f, edge / 0.06f);
                    else if (edge < 0.13f) c *= Mathf.Lerp(1.18f, 1f, (edge - 0.06f) / 0.07f);
                    // brilho especular no topo (faixa de vidro)
                    if (v > 0.62f && v < 0.90f)
                    {
                        float g = Mathf.Sin((v - 0.62f) / 0.28f * Mathf.PI);
                        c = Color.Lerp(c, new Color(1f, 0.78f, 0.70f), 0.30f * g);
                    }
                    // leve escurecimento vertical inferior (profundidade)
                    if (v < 0.3f) c *= Mathf.Lerp(0.85f, 1f, v / 0.3f);

                    px[y * TexW + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            _tex = tex;
            return tex;
        }

        private static Sprite _glow, _glintSprite;
        private static Sprite GlowSprite()
        {
            if (_glow != null) return _glow;
            const int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "epic_boss_edge_glow", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x + 0.5f) / w * 2f - 1f, ny = (y + 0.5f) / h * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny * 0.6f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply(false, true);
            _glow = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return _glow;
        }

        private static Sprite GlintSprite()
        {
            if (_glintSprite != null) return _glintSprite;
            const int w = 8, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "epic_boss_edge_glint", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                float vy = (y + 0.5f) / h;
                float a = Mathf.Clamp01(1f - nx);
                a *= Mathf.Clamp01(Mathf.Min(vy, 1f - vy) * 6f + 0.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply(false, true);
            _glintSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return _glintSprite;
        }

        /// <summary>Gradiente vertical para o rastro de dano: âmbar escuro → dourado, mais claro no meio-alto.</summary>
        public static Sprite TrailGradientSprite()
        {
            if (_trail != null) return _trail;
            const int h = 64;
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false) { name = "epic_boss_trail_gradient", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                Color c = v < 0.55f
                    ? Color.Lerp(new Color(0.30f, 0.14f, 0.03f), new Color(0.66f, 0.38f, 0.09f), v / 0.55f)
                    : Color.Lerp(new Color(0.66f, 0.38f, 0.09f), new Color(0.84f, 0.58f, 0.20f), (v - 0.55f) / 0.45f);
                if (v > 0.7f && v < 0.9f) c = Color.Lerp(c, new Color(1f, 0.9f, 0.6f), 0.25f * Mathf.Sin((v - 0.7f) / 0.2f * Mathf.PI));
                float edge = Mathf.Min(v, 1f - v);
                if (edge < 0.06f) c *= Mathf.Lerp(0.55f, 1f, edge / 0.06f);
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply(false, true);
            _trail = Sprite.Create(tex, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f));
            return _trail;
        }
        private static Sprite _trail;

        /// <summary>Gradiente dourado da barra de postura.</summary>
        public static Sprite GoldGradientSprite()
        {
            if (_gold != null) return _gold;
            const int h = 32;
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false) { name = "epic_boss_posture_gold", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                Color c = v < 0.5f
                    ? Color.Lerp(new Color(0.55f, 0.32f, 0.06f), new Color(0.95f, 0.70f, 0.22f), v / 0.5f)
                    : Color.Lerp(new Color(0.95f, 0.70f, 0.22f), new Color(1f, 0.93f, 0.62f), (v - 0.5f) / 0.5f);
                if (v > 0.62f && v < 0.86f) c = Color.Lerp(c, Color.white, 0.25f);
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply(false, true);
            _gold = Sprite.Create(tex, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f));
            return _gold;
        }
        private static Sprite _gold;
    }
}
