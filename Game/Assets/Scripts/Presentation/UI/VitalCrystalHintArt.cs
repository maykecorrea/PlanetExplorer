using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Sprites procedurais dos toasts de cristal. Tokens copiados de
    /// <c>feat/ui-cosmic-theme</c> (<c>CosmicTheme.uss</c>), que ainda não
    /// está em main — reuso por valor, sem puxar a branch nem criar conflito.
    /// O HUD de combate é UGUI, então a pele vive aqui e não em USS.
    /// </summary>
    public static class VitalCrystalHintArt
    {
        public static readonly Color Void = new Color(0.016f, 0.024f, 0.059f, 1f);
        public static readonly Color GlassTop = new Color(19f / 255f, 22f / 255f, 50f / 255f, 0.90f);
        public static readonly Color GlassBottom = new Color(6f / 255f, 8f / 255f, 23f / 255f, 0.94f);
        public static readonly Color Cyan = new Color(0x36 / 255f, 0xE0 / 255f, 1f, 1f);
        public static readonly Color Violet = new Color(0x8A / 255f, 0x5C / 255f, 1f, 1f);
        public static readonly Color Magenta = new Color(0xE2 / 255f, 0x55 / 255f, 1f, 1f);
        public static readonly Color Gold = new Color(1f, 0xD3 / 255f, 0x6B / 255f, 1f);
        public static readonly Color Life = new Color(1f, 0x3B / 255f, 0x5C / 255f, 1f);
        public static readonly Color Mana = new Color(0x4F / 255f, 0x9B / 255f, 1f, 1f);
        public static readonly Color BaseEmerald = new Color(0x36 / 255f, 0xE8 / 255f, 0x92 / 255f, 1f);
        public static readonly Color TextTitle = new Color(0xEA / 255f, 0xF7 / 255f, 1f, 1f);
        public static readonly Color TextBody = new Color(0xC4 / 255f, 0xD2 / 255f, 0xEC / 255f, 1f);
        public static readonly Color TextMuted = new Color(0x8A / 255f, 0x97 / 255f, 0xB8 / 255f, 1f);

        public const int Space8 = 8;
        public const int Space12 = 12;
        public const int Space16 = 16;

        public static Color NeonOf(CrystalHintKind kind)
        {
            switch (kind)
            {
                case CrystalHintKind.Life: return Life;
                case CrystalHintKind.BaseRest: return BaseEmerald;
                default: return Cyan;
            }
        }

        public static Color NeonDeepOf(CrystalHintKind kind)
        {
            switch (kind)
            {
                case CrystalHintKind.Life: return Magenta;
                case CrystalHintKind.BaseRest: return Gold;
                default: return Mana;
            }
        }

        public static string PotionResourcePath(CrystalHintKind kind) =>
            kind == CrystalHintKind.Life ? "Textures/UI/Items/pot_heal" : "Textures/UI/Items/pot_mana";

        /// <summary>
        /// Aplica o ícone oficial da poção (pot_heal.png / pot_mana.png) ou o emblema esmeralda-ouro
        /// da Base de cura (CrystalHintKind.BaseRest).
        /// </summary>
        public static void ApplyPotionIcon(RawImage raw, CrystalHintKind kind)
        {
            if (raw == null) return;
            if (kind == CrystalHintKind.BaseRest)
            {
                var baseSp = Cached("icon-base-rest", MakeBaseHealIcon);
                raw.enabled = baseSp != null;
                if (baseSp != null)
                {
                    raw.texture = baseSp.texture;
                    raw.uvRect = new Rect(0f, 0f, 1f, 1f);
                    raw.color = Color.white;
                }
                return;
            }

            var src = Resources.Load<Texture2D>(PotionResourcePath(kind));
            if (src == null)
            {
                raw.enabled = false;
                return;
            }

            string cacheKey = "icon-" + kind;
            if (!Cache.TryGetValue(cacheKey, out var sp) || sp == null)
            {
                var prepared = PrepareIconTexture(src);
                sp = Simple(prepared, prepared.width, prepared.height);
                Cache[cacheKey] = sp;
            }

            raw.enabled = true;
            raw.texture = sp.texture;
            raw.uvRect = TightUv(sp.texture);
            raw.color = Color.white;
        }

        static Texture2D PrepareIconTexture(Texture2D src)
        {
            int w = src.width, h = src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
                name = "PD_VitalCrystalIcon"
            };
            dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            dst.Apply(false, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            var px = dst.GetPixels();
            float avgA = 0f;
            for (int i = 0; i < px.Length; i++) avgA += px[i].a;
            avgA /= Mathf.Max(1, px.Length);
            if (avgA >= 0.98f)
            {
                // JPG (ou PNG opaco): recorta o fundo preto.
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                    float a = Smooth01((lum - 0.03f) / 0.09f);
                    c.a *= a;
                    px[i] = c;
                }
                dst.SetPixels(px);
                dst.Apply(false, false);
            }

            return dst;
        }

        static Rect TightUv(Texture tex)
        {
            if (tex == null) return new Rect(0f, 0f, 1f, 1f);
            var readable = tex as Texture2D;
            if (readable == null) return new Rect(0.22f, 0.06f, 0.56f, 0.88f);
            var px = readable.GetPixels();
            int w = readable.width, h = readable.height;
            int minX = w, minY = h, maxX = 0, maxY = 0;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[y * w + x].a < 0.08f) continue;
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
            }
            if (maxX <= minX || maxY <= minY) return new Rect(0.22f, 0.06f, 0.56f, 0.88f);
            float padX = (maxX - minX + 1) * 0.10f;
            float padY = (maxY - minY + 1) * 0.08f;
            float x0 = Mathf.Clamp01((minX - padX) / w);
            float y0 = Mathf.Clamp01((minY - padY) / h);
            float x1 = Mathf.Clamp01((maxX + 1 + padX) / w);
            float y1 = Mathf.Clamp01((maxY + 1 + padY) / h);
            // Mantém o UV quadrado para não achatar o frasco no engaste circular.
            float side = Mathf.Max(x1 - x0, y1 - y0);
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            x0 = Mathf.Clamp01(cx - side * 0.5f);
            y0 = Mathf.Clamp01(cy - side * 0.5f);
            if (x0 + side > 1f) x0 = 1f - side;
            if (y0 + side > 1f) y0 = 1f - side;
            return new Rect(x0, y0, side, side);
        }

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        static string KindKey(CrystalHintKind kind) =>
            kind == CrystalHintKind.Life ? "life" : (kind == CrystalHintKind.BaseRest ? "base" : "mana");

        public static Sprite Glass(CrystalHintKind kind) =>
            Cached("glass-" + KindKey(kind),
                () => MakeGlass(NeonOf(kind), NeonDeepOf(kind)));

        public static Sprite Glow(CrystalHintKind kind) =>
            Cached("glow-" + KindKey(kind),
                () => MakeGlow(NeonOf(kind), NeonDeepOf(kind)));

        public static Sprite Crystal(CrystalHintKind kind) =>
            Cached("crystal-" + KindKey(kind),
                () => MakeCrystal(NeonOf(kind)));

        public static Sprite CheckFrame(CrystalHintKind kind) =>
            Cached("check-" + KindKey(kind),
                () => MakeDiamond(NeonOf(kind), filled: false));

        public static Sprite CheckFill(CrystalHintKind kind) =>
            Cached("checkfill-" + KindKey(kind),
                () => MakeDiamond(NeonOf(kind), filled: true));

        static Sprite MakeBaseHealIcon()
        {
            const int s = 64;
            var tex = NewTex(s, s);
            var px = new Color[s * s];
            float c = (s - 1) * 0.5f;
            float r = s * 0.44f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r + 2f) continue;

                    float body = 1f - Smooth01((d - r) / 1.5f);
                    float rim = Mathf.Exp(-Mathf.Abs(d - r + 1.5f) * 0.85f);
                    // Cruz de cura central esmeralda-ouro luminosa
                    bool inCrossV = Mathf.Abs(dx) <= 5.5f && Mathf.Abs(dy) <= 15f;
                    bool inCrossH = Mathf.Abs(dy) <= 5.5f && Mathf.Abs(dx) <= 15f;
                    bool inCross = inCrossV || inCrossH;

                    Color col = Color.Lerp(GlassBottom, BaseEmerald, 0.24f);
                    col = Color.Lerp(col, Gold, rim * 0.85f);
                    if (inCross)
                    {
                        float centerGlow = 1f - Mathf.Clamp01(d / 18f);
                        col = Color.Lerp(BaseEmerald, Color.white, 0.35f + centerGlow * 0.45f);
                    }
                    col.a = Mathf.Clamp01(body * 0.96f);
                    px[y * s + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return Simple(tex, s, s);
        }

        public static Sprite Spark() => Cached("spark", MakeSpark);

        public static Sprite CircleMask() => Cached("circle", MakeCircle);

        static Sprite Cached(string key, System.Func<Sprite> bake)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            s = bake();
            Cache[key] = s;
            return s;
        }

        static Sprite MakeGlass(Color neon, Color neonDeep)
        {
            const int w = 256, h = 128, chamfer = 22, pad = 2;
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float bx = w * 0.5f - pad, by = h * 0.5f - pad;

            for (int y = 0; y < h; y++)
            {
                float tTop = h <= 1 ? 1f : y / (float)(h - 1);
                var glass = Color.Lerp(GlassBottom, GlassTop, tTop);
                float sheen = tTop * tTop * tTop * 0.38f;
                for (int x = 0; x < w; x++)
                {
                    float sdf = ChamferSdf(x + 0.5f, y + 0.5f, cx, cy, bx, by, chamfer);
                    if (sdf > 1.8f) continue;

                    float body = 1f - Smooth01(sdf / 1.35f);
                    float edge = Mathf.Exp(-Mathf.Abs(sdf) * 2.45f);
                    float inner = sdf < 0f ? Mathf.Exp(sdf * 0.22f) * 0.40f : 0f;

                    // Poeira cósmica estática (as partículas animadas somam por cima).
                    float n = Fract(Mathf.Sin(x * 12.9898f + y * 4.1414f) * 43758.5453f);
                    float star = (n > 0.987f && sdf < -6f) ? (n - 0.987f) / 0.013f * 0.55f : 0f;

                    float gems = CornerGem(x + 0.5f, y + 0.5f, cx, cy, bx, by, chamfer);

                    var c = glass;
                    c.r += sheen * 0.32f + inner * neon.r * 0.45f + star * 0.85f + gems * Gold.r * 0.80f;
                    c.g += sheen * 0.36f + inner * neon.g * 0.45f + star * 0.90f + gems * Gold.g * 0.80f;
                    c.b += sheen * 0.44f + inner * neon.b * 0.45f + star * 1.00f + gems * Gold.b * 0.45f;
                    c.a = Mathf.Clamp01(body * (glass.a + edge * 0.20f + gems * 0.15f));

                    if (edge > 0.12f)
                    {
                        float e = Mathf.Clamp01(edge);
                        c.r = Mathf.Lerp(c.r, neon.r, e * 0.88f);
                        c.g = Mathf.Lerp(c.g, neon.g, e * 0.88f);
                        c.b = Mathf.Lerp(c.b, neon.b, e * 0.88f);
                    }

                    // Halo externo fino na cor profunda (magenta / mana).
                    if (sdf > 0.35f && sdf < 1.7f)
                    {
                        float k = 1f - Mathf.Abs(sdf - 0.95f) / 0.70f;
                        if (k > 0f)
                        {
                            c.r = Mathf.Lerp(c.r, neonDeep.r, k * 0.55f);
                            c.g = Mathf.Lerp(c.g, neonDeep.g, k * 0.55f);
                            c.b = Mathf.Lerp(c.b, neonDeep.b, k * 0.55f);
                            c.a = Mathf.Max(c.a, k * 0.72f);
                        }
                    }

                    px[y * w + x] = new Color(
                        Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a));
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return Sliced(tex, w, h, 36);
        }

        static Sprite MakeGlow(Color neon, Color neonDeep)
        {
            const int w = 256, h = 128;
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs(x - cx) / Mathf.Max(1f, cx);
                    float ny = Mathf.Abs(y - cy) / Mathf.Max(1f, cy);
                    // Placa larga, não cápsula: queda rápida nas pontas, suave em Y.
                    float d = nx * nx * nx * nx * 1.15f + ny * ny * 1.05f;
                    float a = Mathf.Exp(-d * 3.6f) * 0.42f;
                    if (a < 0.004f) continue;
                    var c = Color.Lerp(neonDeep, neon, Mathf.Clamp01(1f - ny));
                    px[y * w + x] = new Color(c.r, c.g, c.b, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return Simple(tex, w, h);
        }

        static Sprite MakeCrystal(Color neon)
        {
            const int w = 72, h = 84;
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float rx = w * 0.36f, ry = h * 0.44f;
            const float k = 0.30f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px_ = (x + 0.5f) - cx;
                    float py_ = (y + 0.5f) - cy;
                    float sdf = CrystalSdf(px_, py_, rx, ry, k);
                    // Glow externo suave da runa.
                    float halo = Mathf.Exp(-Mathf.Max(0f, sdf) * 0.55f) * 0.38f;
                    if (sdf > 8f && halo < 0.01f) continue;

                    float body = 1f - Smooth01(sdf / 1.2f);
                    float edge = Mathf.Exp(-Mathf.Abs(sdf) * 2.6f);
                    // Faceta estreita, centro escuro para a tecla caber.
                    float facet = Mathf.Exp(-Mathf.Abs(px_) / (rx * 0.38f)) * 0.22f * Mathf.Max(0f, -sdf);
                    float tip = Mathf.Exp(-Mathf.Max(0f, ry - 6f - py_) * 0.35f) * 0.30f * body;

                    var c = new Color(0.05f, 0.07f, 0.14f, 0f);
                    c.r += (0.07f + facet * 0.55f + tip) * body + edge * neon.r + halo * neon.r;
                    c.g += (0.08f + facet * 0.65f + tip) * body + edge * neon.g + halo * neon.g;
                    c.b += (0.16f + facet * 0.85f + tip) * body + edge * neon.b + halo * neon.b;
                    c.a = Mathf.Clamp01(body * 0.94f + edge * 0.25f + halo);
                    px[y * w + x] = new Color(
                        Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), c.a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return Simple(tex, w, h);
        }

        static Sprite MakeDiamond(Color neon, bool filled)
        {
            const int w = 36, h = 36;
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float rx = w * 0.36f, ry = h * 0.36f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sdf = ((Mathf.Abs(x + 0.5f - cx) / rx) + (Mathf.Abs(y + 0.5f - cy) / ry) - 1f) * rx;
                    if (sdf > 2.2f) continue;
                    float body = 1f - Smooth01(sdf / 1.15f);
                    float edge = Mathf.Exp(-Mathf.Abs(sdf) * 3.1f);
                    float halo = Mathf.Exp(-Mathf.Max(0f, sdf) * 0.9f) * 0.28f;
                    Color baseCol = filled
                        ? Color.Lerp(neon, Color.white, 0.18f)
                        : new Color(0.05f, 0.06f, 0.14f, 1f);
                    var c = baseCol;
                    c.r = Mathf.Clamp01(c.r * body + edge * neon.r + halo * neon.r);
                    c.g = Mathf.Clamp01(c.g * body + edge * neon.g + halo * neon.g);
                    c.b = Mathf.Clamp01(c.b * body + edge * neon.b + halo * neon.b);
                    c.a = Mathf.Clamp01(body * (filled ? 0.92f : 0.90f) + edge * 0.3f + halo);
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return Simple(tex, w, h);
        }

        static Sprite MakeSpark()
        {
            const int w = 16;
            var tex = NewTex(w, w);
            var px = new Color[w * w];
            float c = (w - 1) * 0.5f;
            for (int y = 0; y < w; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) + 0.0001f;
                    float axis = Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy));
                    float d = Mathf.Min(r, axis * 1.7f + r * 0.22f);
                    float a = Mathf.Max(0f, 1f - d / (w * 0.48f));
                    a *= a;
                    if (a < 0.02f) continue;
                    px[y * w + x] = new Color(0.90f, 0.96f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return Simple(tex, w, w);
        }

        static Sprite MakeCircle()
        {
            const int w = 64;
            var tex = NewTex(w, w);
            var px = new Color[w * w];
            float c = (w - 1) * 0.5f, r = w * 0.48f;
            for (int y = 0; y < w; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = 1f - Smooth01((d - (r - 1.2f)) / 1.6f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return Simple(tex, w, w);
        }

        static float ChamferSdf(float x, float y, float cx, float cy, float bx, float by, float chamfer)
        {
            float px = Mathf.Abs(x - cx);
            float py = Mathf.Abs(y - cy);
            float dBox = Mathf.Max(px - bx, py - by);
            float dDiag = (px + py) - (bx + by - chamfer);
            return Mathf.Max(dBox, dDiag);
        }

        static float CrystalSdf(float px, float py, float rx, float ry, float k)
        {
            px = Mathf.Abs(px);
            py = Mathf.Abs(py);
            float dTop = py - ry;
            float dSide = px - rx;
            float dSlope = py - ry + (1f - k) * ry / Mathf.Max(0.001f, rx) * px;
            return Mathf.Max(dTop, Mathf.Max(dSide, dSlope));
        }

        static float CornerGem(float x, float y, float cx, float cy, float bx, float by, float chamfer)
        {
            float best = 0f;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                float mx = cx + sx * (bx - chamfer * 0.5f);
                float my = cy + sy * (by - chamfer * 0.5f);
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(mx, my));
                if (d < 5.4f) best = Mathf.Max(best, (1f - d / 5.4f) * (1f - d / 5.4f));
            }

            return best;
        }

        static Texture2D NewTex(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
                name = "PD_VitalCrystalHint"
            };
            return tex;
        }

        static Sprite Sliced(Texture2D tex, int w, int h, int slice)
        {
            var sp = Sprite.Create(
                tex,
                new Rect(0f, 0f, w, h),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(slice, slice, slice, slice));
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        static Sprite Simple(Texture2D tex, int w, int h)
        {
            var sp = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float Fract(float v) => v - Mathf.Floor(v);
    }
}
