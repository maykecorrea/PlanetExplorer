using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Sprites 9-slice gerados por código (sem arte reaproveitada) no estilo sci-fantasia azul-escuro + ouro do
    /// design system: moldura ornamentada com cantos chanfrados e gemas, placa preenchida, contorno oco, brilho suave
    /// e linha em degradê. Gerados uma vez e cacheados; todos usam 100 ppu (o Image.Sliced respeita a borda em unidades de tela).
    /// </summary>
    public static class PdProceduralUiSprites
    {
        public const float OrnateFrameBorder = 40f;
        public const float PlateBorder = 18f;

        private static Sprite _frame, _plateFill, _plateBorder, _glow, _hLine, _vSheen;

        public static Sprite OrnateFrame => _frame != null ? _frame : (_frame = BuildFrame());
        /// <summary>Placa sólida chanfrada em tons de cinza (tingir com Image.color); leve degradê vertical.</summary>
        public static Sprite PlateFill => _plateFill != null ? _plateFill : (_plateFill = BuildPlate(false));
        /// <summary>Contorno oco chanfrado (branco, tingir) com brilho interno suave.</summary>
        public static Sprite PlateBorderSprite => _plateBorder != null ? _plateBorder : (_plateBorder = BuildPlate(true));
        /// <summary>Halo externo: colocar atrás da placa, 10 px maior que ela em cada lado.</summary>
        public static Sprite SoftGlow => _glow != null ? _glow : (_glow = BuildGlow());
        /// <summary>Linha horizontal que some nas pontas (divisor).</summary>
        public static Sprite FadeLine => _hLine != null ? _hLine : (_hLine = BuildHLine());
        /// <summary>Brilho vertical (opaco em cima, transparente embaixo) para dar volume a painéis.</summary>
        public static Sprite TopSheen => _vSheen != null ? _vSheen : (_vSheen = BuildSheen());

        public static void ResetForTests()
        {
            _frame = _plateFill = _plateBorder = _glow = _hLine = _vSheen = null;
        }

        // ---------------------------------------------------------------- helpers
        private static float EdgeDist(int x, int y, int w, int h, float chamfer)
        {
            float dx = Mathf.Min(x + 0.5f, w - x - 0.5f);
            float dy = Mathf.Min(y + 0.5f, h - y - 0.5f);
            return Mathf.Min(Mathf.Min(dx, dy), (dx + dy - chamfer) * 0.70711f);
        }

        private static Texture2D NewTex(int w, int h, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            return t;
        }

        private static Sprite ToSprite(Texture2D t, Color32[] px, float border, string name)
        {
            t.SetPixels32(px);
            t.Apply(false, false);
            var sp = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sp.name = name;
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Color Over(Color under, Color over)
        {
            float a = over.a + under.a * (1f - over.a);
            if (a <= 0.0001f) return new Color(0, 0, 0, 0);
            var rgb = (new Vector3(over.r, over.g, over.b) * over.a + new Vector3(under.r, under.g, under.b) * under.a * (1f - over.a)) / a;
            return new Color(rgb.x, rgb.y, rgb.z, a);
        }

        private static float Band(float d, float a, float b)
        {
            // cobertura antialiased de d dentro de [a,b]
            return Mathf.Clamp01(d - a + 0.5f) * Mathf.Clamp01(b - d + 0.5f);
        }

        // ---------------------------------------------------------------- moldura ornamentada
        private static Sprite BuildFrame()
        {
            const int S = 96;
            const float chamfer = 15f;
            var px = new Color32[S * S];
            var goldDark = new Color(0.46f, 0.32f, 0.10f);
            var goldLight = new Color(1f, 0.89f, 0.50f);
            var bronze = new Color(0.14f, 0.09f, 0.04f);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = EdgeDist(x, y, S, S, chamfer);
                float dx = Mathf.Min(x + 0.5f, S - x - 0.5f);
                float dy = Mathf.Min(y + 0.5f, S - y - 0.5f);
                float cover = Mathf.Clamp01(d + 0.5f);
                if (cover <= 0f) { px[y * S + x] = new Color32(0, 0, 0, 0); continue; }

                // interior azul-marinho profundo
                var c = new Color(0.026f, 0.042f, 0.090f, 0.975f);
                if (d > 6.4f && d < 17f)
                {
                    float k = Mathf.Clamp01((d - 6.4f) / 10.6f);
                    var bev = Color.Lerp(new Color(0.17f, 0.36f, 0.58f), new Color(0.026f, 0.042f, 0.090f), Mathf.Sqrt(k));
                    c = new Color(bev.r, bev.g, bev.b, 0.975f);
                }
                float sheen = 0.5f + 0.5f * Mathf.Cos((x + y) * 0.085f);
                var gold = Color.Lerp(goldDark, goldLight, sheen);
                c = Over(c, new Color(bronze.r, bronze.g, bronze.b, Band(d, 0f, 1.2f)));
                c = Over(c, new Color(gold.r, gold.g, gold.b, Band(d, 1.2f, 4.2f)));
                c = Over(c, new Color(0.03f, 0.04f, 0.08f, Band(d, 4.2f, 5.3f)));
                c = Over(c, new Color(0.62f, 0.47f, 0.20f, 0.85f * Band(d, 5.3f, 6.5f)));

                // colchetes dourados nos cantos (linha dupla recuada)
                float lineA = Band(dx, 10f, 11.8f) * Mathf.Clamp01((36f - dy) / 8f) * Mathf.Clamp01((dy - 9f) / 2f + 0.5f);
                float lineB = Band(dy, 10f, 11.8f) * Mathf.Clamp01((36f - dx) / 8f) * Mathf.Clamp01((dx - 9f) / 2f + 0.5f);
                float br = Mathf.Max(lineA, lineB);
                if (br > 0f) c = Over(c, new Color(goldLight.r, goldLight.g, goldLight.b, 0.9f * br));

                // gema ciano no vértice chanfrado
                float gx = Mathf.Abs(dx - 14.5f), gy = Mathf.Abs(dy - 14.5f);
                float gd = gx + gy;
                if (gd < 8.5f)
                {
                    float ring = Mathf.Clamp01(8.5f - gd) * Mathf.Clamp01(gd - 5.2f + 0.5f);
                    float core = Mathf.Clamp01(5.4f - gd);
                    var cyan = Color.Lerp(new Color(0.20f, 0.62f, 0.90f), new Color(0.80f, 1f, 1f), Mathf.Clamp01(1f - gd / 5f));
                    c = Over(c, new Color(gold.r, gold.g, gold.b, ring));
                    c = Over(c, new Color(cyan.r, cyan.g, cyan.b, core));
                }
                c.a *= cover;
                px[y * S + x] = c;
            }
            return ToSprite(NewTex(S, S, "pd_proc_ornate_frame"), px, OrnateFrameBorder, "pd_proc_ornate_frame");
        }

        // ---------------------------------------------------------------- placa / contorno
        private static Sprite BuildPlate(bool hollow)
        {
            const int S = 48;
            const float chamfer = 9f;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = EdgeDist(x, y, S, S, chamfer);
                float cover = Mathf.Clamp01(d + 0.5f);
                Color c;
                if (!hollow)
                {
                    float g = Mathf.Lerp(0.74f, 1f, y / (float)(S - 1));
                    c = new Color(g, g, g, cover);
                }
                else
                {
                    float line = Band(d, 0f, 2.2f);
                    float glow = d > 2.2f ? 0.30f * Mathf.Clamp01(1f - (d - 2.2f) / 8f) : 0f;
                    c = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(line, glow)) * cover);
                }
                px[y * S + x] = c;
            }
            string n = hollow ? "pd_proc_plate_border" : "pd_proc_plate_fill";
            return ToSprite(NewTex(S, S, n), px, PlateBorder, n);
        }

        private static Sprite BuildGlow()
        {
            const int S = 48;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = EdgeDist(x, y, S, S, 16f);
                float a = d <= 0f ? 0f : (d < 10f ? Mathf.Pow(d / 10f, 2.2f) : 0.9f);
                px[y * S + x] = new Color(1f, 1f, 1f, a);
            }
            return ToSprite(NewTex(S, S, "pd_proc_glow"), px, 22f, "pd_proc_glow");
        }

        private static Sprite BuildHLine()
        {
            const int W = 128, H = 4;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)(W - 1);
                float a = Mathf.Sin(u * Mathf.PI);
                a = Mathf.Pow(a, 0.6f);
                float v = (y == 1 || y == 2) ? 1f : 0.35f;
                px[y * W + x] = new Color(1f, 1f, 1f, a * v);
            }
            var t = NewTex(W, H, "pd_proc_hline");
            t.SetPixels32(px); t.Apply(false, false);
            var sp = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "pd_proc_hline"; sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Sprite BuildSheen()
        {
            const int W = 4, H = 64;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float t = y / (float)(H - 1); // 0 = embaixo
                px[y * W + x] = new Color(1f, 1f, 1f, Mathf.Pow(t, 2.4f));
            }
            var tex = NewTex(W, H, "pd_proc_sheen");
            tex.SetPixels32(px); tex.Apply(false, false);
            var sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "pd_proc_sheen"; sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }
    }
}
