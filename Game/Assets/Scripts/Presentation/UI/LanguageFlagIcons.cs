using System.Collections.Generic;
using PlanetDiscover.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Gera e mantém em cache as bandeiras oficiais nítidas (96×64, supersampled 2×2)
    /// de cada país correspondente aos 7 idiomas de <see cref="GameLanguage"/>:
    /// - BR: Brasil
    /// - EN: Estados Unidos (USA)
    /// - PT: Portugal
    /// - FR: França
    /// - AL: Alemanha
    /// - CH: China
    /// - AR: Emirados Árabes Unidos (UAE)
    /// Compatível tanto com UI Toolkit (<see cref="VisualElement"/>) quanto com uGUI (<see cref="Sprite"/>).
    /// </summary>
    public static class LanguageFlagIcons
    {
        public const int TextureWidth = 96;
        public const int TextureHeight = 64;

        private static readonly Dictionary<GameLanguage, Texture2D> CachedTextures = new Dictionary<GameLanguage, Texture2D>();
        private static readonly Dictionary<GameLanguage, Sprite> CachedSprites = new Dictionary<GameLanguage, Sprite>();

        public static string GetCountryCode(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "br";
                case GameLanguage.EN: return "us";
                case GameLanguage.PT: return "pt";
                case GameLanguage.FR: return "fr";
                case GameLanguage.AL: return "de";
                case GameLanguage.CH: return "cn";
                case GameLanguage.AR: return "ae";
                default: return "br";
            }
        }

        public static Texture2D GetFlagTexture(GameLanguage language)
        {
            if (CachedTextures.TryGetValue(language, out var existing) && existing != null)
                return existing;

            string code = GetCountryCode(language);
            var custom = Resources.Load<Texture2D>("Textures/UI/Flags/flag_" + code);
            if (custom != null)
            {
                CachedTextures[language] = custom;
                return custom;
            }

            var generated = GenerateFlagTexture(language);
            CachedTextures[language] = generated;
            return generated;
        }

        public static Sprite GetFlagSprite(GameLanguage language)
        {
            if (CachedSprites.TryGetValue(language, out var existing) && existing != null)
                return existing;

            var tex = GetFlagTexture(language);
            if (tex == null) return null;

            var sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            sprite.name = "Sprite_Flag_" + language;
            CachedSprites[language] = sprite;
            return sprite;
        }

        /// <summary>
        /// Cria um <see cref="VisualElement"/> de bandeira com cantos arredondados e moldura sutil para UI Toolkit.
        /// </summary>
        public static VisualElement CreateToolkitFlag(GameLanguage language, float width = 26f, float height = 17f, float marginRight = 8f)
        {
            var el = new VisualElement
            {
                name = "LangFlag_" + language,
                pickingMode = PickingMode.Ignore
            };
            el.AddToClassList("pd-lang-flag");
            el.style.width = width;
            el.style.height = height;
            el.style.minWidth = width;
            el.style.minHeight = height;
            el.style.flexShrink = 0;
            el.style.marginRight = marginRight;
            el.style.backgroundImage = new StyleBackground(GetFlagTexture(language));
            el.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));

            const float radius = 3f;
            el.style.borderTopLeftRadius = radius;
            el.style.borderTopRightRadius = radius;
            el.style.borderBottomLeftRadius = radius;
            el.style.borderBottomRightRadius = radius;

            Color rim = new Color(1f, 1f, 1f, 0.28f);
            el.style.borderTopWidth = 1f;
            el.style.borderBottomWidth = 1f;
            el.style.borderLeftWidth = 1f;
            el.style.borderRightWidth = 1f;
            el.style.borderTopColor = rim;
            el.style.borderBottomColor = rim;
            el.style.borderLeftColor = rim;
            el.style.borderRightColor = rim;
            el.style.overflow = Overflow.Hidden;
            return el;
        }

        private static Texture2D GenerateFlagTexture(GameLanguage language)
        {
            var tex = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false)
            {
                name = "Tex_Flag_" + language,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };

            var pixels = new Color[TextureWidth * TextureHeight];
            // Supersampling 2×2 para diagonais, estrelas e círculos suaves
            float[] offsets = { 0.25f, 0.75f };

            for (int y = 0; y < TextureHeight; y++)
            {
                for (int x = 0; x < TextureWidth; x++)
                {
                    Color acc = Color.clear;
                    for (int sy = 0; sy < 2; sy++)
                    {
                        // vTop: 0 no topo da bandeira, 1 na base
                        float vTop = 1f - ((y + offsets[sy]) / TextureHeight);
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float u = (x + offsets[sx]) / TextureWidth;
                            acc += SampleFlag(language, u, vTop);
                        }
                    }

                    Color col = acc * 0.25f;
                    // Leve brilho acetinado superior para acabamento de UI premium
                    float sheen = Mathf.Lerp(0.05f, -0.03f, 1f - ((y + 0.5f) / TextureHeight));
                    col.r = Mathf.Clamp01(col.r + sheen);
                    col.g = Mathf.Clamp01(col.g + sheen);
                    col.b = Mathf.Clamp01(col.b + sheen);
                    col.a = 1f;

                    pixels[y * TextureWidth + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Color SampleFlag(GameLanguage language, float u, float vTop)
        {
            switch (language)
            {
                case GameLanguage.BR: return SampleBrazil(u, vTop);
                case GameLanguage.EN: return SampleUsa(u, vTop);
                case GameLanguage.PT: return SamplePortugal(u, vTop);
                case GameLanguage.FR: return SampleFrance(u);
                case GameLanguage.AL: return SampleGermany(vTop);
                case GameLanguage.CH: return SampleChina(u, vTop);
                case GameLanguage.AR: return SampleUae(u, vTop);
                default: return SampleBrazil(u, vTop);
            }
        }

        // 1) BRASIL (Verde + Losango Amarelo + Globo Azul + Faixa Branca)
        private static Color SampleBrazil(float u, float vTop)
        {
            Color green = new Color(0.00f, 0.61f, 0.23f, 1f);
            Color yellow = new Color(1.00f, 0.87f, 0.00f, 1f);
            Color blue = new Color(0.00f, 0.15f, 0.46f, 1f);
            Color white = new Color(0.98f, 0.99f, 1.00f, 1f);

            const float aspect = (float)TextureWidth / TextureHeight; // 1.5
            float dx = (u - 0.5f) * aspect;
            float dy = vTop - 0.5f;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);

            if (dist <= 0.245f)
            {
                // Faixa equatorial branca levemente arqueada ("Ordem e Progresso")
                float arcCenterY = 0.54f + 0.28f * (dx + 0.05f) * (dx + 0.05f) - 0.06f;
                if (Mathf.Abs(vTop - arcCenterY) <= 0.032f)
                    return white;
                return blue;
            }

            float diamond = Mathf.Abs(u - 0.5f) / 0.41f + Mathf.Abs(vTop - 0.5f) / 0.39f;
            if (diamond <= 1f)
                return yellow;

            return green;
        }

        // 2) ESTADOS UNIDOS (13 Listras Vermelhas/Brancas + Cantão Azul com Estrelas)
        private static Color SampleUsa(float u, float vTop)
        {
            Color red = new Color(0.70f, 0.13f, 0.20f, 1f);
            Color white = new Color(0.97f, 0.97f, 0.99f, 1f);
            Color navy = new Color(0.24f, 0.23f, 0.43f, 1f);

            float cantonH = 7f / 13f;
            if (u <= 0.42f && vTop <= cantonH)
            {
                // Grade de estrelas brancas (5 colunas × 4 linhas + 4 colunas × 3 linhas intercaladas)
                float cu = u / 0.42f;
                float cv = vTop / cantonH;
                if (cu > 0.08f && cu < 0.92f && cv > 0.10f && cv < 0.90f)
                {
                    for (int row = 0; row < 7; row++)
                    {
                        bool odd = (row & 1) == 1;
                        int cols = odd ? 4 : 5;
                        float ry = 0.14f + row * (0.72f / 6f);
                        if (Mathf.Abs(cv - ry) > 0.055f) continue;
                        for (int col = 0; col < cols; col++)
                        {
                            float rx = odd
                                ? 0.21f + col * (0.58f / 3f)
                                : 0.12f + col * (0.76f / 4f);
                            float sdx = (cu - rx) * 1.15f;
                            float sdy = cv - ry;
                            if (sdx * sdx + sdy * sdy <= 0.0014f)
                                return white;
                        }
                    }
                }
                return navy;
            }

            int stripe = Mathf.Clamp(Mathf.FloorToInt(vTop * 13f), 0, 12);
            return (stripe % 2 == 0) ? red : white;
        }

        // 3) PORTUGAL (2/5 Verde à esquerda, 3/5 Vermelho à direita + Esfera Armilar Dourada & Escudo)
        private static Color SamplePortugal(float u, float vTop)
        {
            Color green = new Color(0.00f, 0.40f, 0.00f, 1f);
            Color red = new Color(0.88f, 0.04f, 0.08f, 1f);
            Color gold = new Color(1.00f, 0.80f, 0.00f, 1f);
            Color white = new Color(0.98f, 0.98f, 1.00f, 1f);
            Color quinaBlue = new Color(0.00f, 0.22f, 0.65f, 1f);

            const float aspect = (float)TextureWidth / TextureHeight;
            const float seamU = 0.40f;
            float dx = (u - seamU) * aspect;
            float dy = vTop - 0.5f;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);

            // Escudo central (vermelho externo + branco interno + quinas azuis)
            if (Mathf.Abs(dx) <= 0.105f && dy >= -0.115f && dy <= 0.125f)
            {
                bool shieldBottomRound = dy <= 0.04f || (dx * dx + (dy - 0.04f) * (dy - 0.04f) <= 0.108f * 0.108f);
                if (shieldBottomRound)
                {
                    bool innerWhite = Mathf.Abs(dx) <= 0.068f && dy >= -0.078f && dy <= 0.082f
                                      && (dy <= 0.025f || (dx * dx + (dy - 0.025f) * (dy - 0.025f) <= 0.070f * 0.070f));
                    if (innerWhite)
                    {
                        if ((Mathf.Abs(dx) <= 0.016f && Mathf.Abs(dy) <= 0.052f) ||
                            (Mathf.Abs(dy) <= 0.016f && Mathf.Abs(dx) <= 0.046f))
                        {
                            if (Mathf.Abs(dx) <= 0.014f && Mathf.Abs(dy) <= 0.014f) return quinaBlue;
                            if (Mathf.Abs(Mathf.Abs(dx) - 0.032f) <= 0.012f && Mathf.Abs(dy) <= 0.013f) return quinaBlue;
                            if (Mathf.Abs(Mathf.Abs(dy) - 0.036f) <= 0.012f && Mathf.Abs(dx) <= 0.013f) return quinaBlue;
                        }
                        return white;
                    }
                    return red;
                }
            }

            // Esfera armilar dourada
            if (dist <= 0.225f)
            {
                if (dist >= 0.175f || Mathf.Abs(dy) <= 0.020f || Mathf.Abs(dx) <= 0.020f || Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(dy)) <= 0.022f)
                    return gold;
            }

            return u < seamU ? green : red;
        }

        // 4) FRANÇA (Tricolor vertical: Azul, Branco, Vermelho)
        private static Color SampleFrance(float u)
        {
            if (u < 1f / 3f) return new Color(0.00f, 0.15f, 0.48f, 1f);
            if (u < 2f / 3f) return new Color(0.97f, 0.98f, 0.99f, 1f);
            return new Color(0.93f, 0.16f, 0.22f, 1f);
        }

        // 5) ALEMANHA (Tricolor horizontal: Preto, Vermelho, Dourado)
        private static Color SampleGermany(float vTop)
        {
            if (vTop < 1f / 3f) return new Color(0.09f, 0.09f, 0.11f, 1f);
            if (vTop < 2f / 3f) return new Color(0.87f, 0.04f, 0.08f, 1f);
            return new Color(1.00f, 0.81f, 0.00f, 1f);
        }

        // 6) CHINA (Fundo Vermelho + 1 Estrela Dourada Grande + 4 Estrelas Menores em Arco)
        private static Color SampleChina(float u, float vTop)
        {
            Color red = new Color(0.93f, 0.11f, 0.15f, 1f);
            Color gold = new Color(1.00f, 0.92f, 0.04f, 1f);

            const float aspect = (float)TextureWidth / TextureHeight;
            float px = u * aspect;
            float py = vTop;

            // Estrela principal no cantão superior esquerdo (grade oficial 30×20)
            if (IsInsideFivePointStar(px, py, 0.25f, 0.25f, 0.145f, -Mathf.PI * 0.5f))
                return gold;

            // 4 estrelas menores em arco
            if (IsInsideFivePointStar(px, py, 0.50f, 0.10f, 0.048f, -0.95f)) return gold;
            if (IsInsideFivePointStar(px, py, 0.60f, 0.20f, 0.048f, -0.45f)) return gold;
            if (IsInsideFivePointStar(px, py, 0.60f, 0.35f, 0.048f, 0.05f)) return gold;
            if (IsInsideFivePointStar(px, py, 0.50f, 0.45f, 0.048f, 0.55f)) return gold;

            return red;
        }

        // 7) EMIRADOS ÁRABES UNIDOS — UAE (Faixa vertical vermelha à esquerda + Verde / Branco / Preto)
        private static Color SampleUae(float u, float vTop)
        {
            if (u < 0.25f) return new Color(0.92f, 0.06f, 0.10f, 1f);
            if (vTop < 1f / 3f) return new Color(0.00f, 0.49f, 0.21f, 1f);
            if (vTop < 2f / 3f) return new Color(0.97f, 0.98f, 0.99f, 1f);
            return new Color(0.08f, 0.08f, 0.10f, 1f);
        }

        private static bool IsInsideFivePointStar(float px, float py, float cx, float cy, float outerRadius, float rotationRad)
        {
            float dx = px - cx;
            float dy = py - cy;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > outerRadius) return false;
            float innerRadius = outerRadius * 0.382f;
            if (r <= innerRadius) return true;

            float angle = Mathf.Atan2(dy, dx) - rotationRad;
            const float sector = Mathf.PI * 2f / 5f;
            const float halfSector = sector * 0.5f;
            angle %= sector;
            if (angle < 0f) angle += sector;
            float a = Mathf.Abs(angle - halfSector); // halfSector na ponta externa, 0 no vale interno

            // Interpolação polar exata da borda reta entre o vale interno (a=0, r=inner) e a ponta externa (a=halfSector, r=outer)
            float x0 = innerRadius;
            float y0 = 0f;
            float x1 = outerRadius * Mathf.Cos(halfSector);
            float y1 = outerRadius * Mathf.Sin(halfSector);

            float dirX = Mathf.Cos(a);
            float dirY = Mathf.Sin(a);
            float edgeDx = x1 - x0;
            float edgeDy = y1 - y0;
            float denom = dirX * edgeDy - dirY * edgeDx;
            if (Mathf.Abs(denom) < 1e-5f) return false;
            float maxR = (x0 * edgeDy - y0 * edgeDx) / denom;
            return r <= maxR;
        }
    }
}
