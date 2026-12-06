using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Ícones de traço neon gerados em código (SDF rasterizado uma única vez por ícone, 96², cache estático).
    /// Gradiente ciano→violeta com núcleo claro e halo suave — mesma linguagem da moldura cósmica.
    /// Nada de imagem gerada por IA: cada ícone é uma lista de linhas, arcos, círculos e polígonos.
    /// </summary>
    public static class CosmicNeonIcons
    {
        public const int Size = 96;

        public const string Move = "move", Walk = "walk", Sprint = "sprint", CameraLeft = "cam_left", CameraRight = "cam_right",
            Interact = "interact", Confirm = "confirm", Menu = "menu", Attack = "attack", Skills = "skills", Potion = "potion",
            Jump = "jump", Dodge = "dodge", Crouch = "crouch", Combo = "combo", Ship = "ship",
            Inventory = "inventory", Sheet = "sheet", SkillTree = "skill_tree", Attributes = "attributes", Equipment = "equipment",
            Consumables = "consumables", Bestiary = "bestiary", Journal = "journal", Map = "map", Minimap = "minimap",
            Save = "save", PartyAI = "party_ai", Cycle = "cycle", ChevronsLeft = "chev_left", ChevronsRight = "chev_right";

        public static readonly string[] All =
        {
            Move, Walk, Sprint, CameraLeft, CameraRight, Interact, Confirm, Menu, Attack, Skills, Potion, Jump, Dodge, Crouch,
            Combo, Ship, Inventory, Sheet, SkillTree, Attributes, Equipment, Consumables, Bestiary, Journal, Map,
            Minimap, Save, PartyAI, Cycle, ChevronsLeft, ChevronsRight
        };

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        struct Seg { public Vector2 A, B; public float W; }
        struct Disc { public Vector2 C; public float R; }
        struct Tri { public Vector2 A, B, C; }

        sealed class Builder
        {
            public readonly List<Seg> Segs = new List<Seg>(32);
            public readonly List<Disc> Discs = new List<Disc>(8);
            public readonly List<Tri> Tris = new List<Tri>(8);
            public float W = 0.062f;

            public Builder L(float x0, float y0, float x1, float y1, float w = -1f)
            {
                Segs.Add(new Seg { A = new Vector2(x0, y0), B = new Vector2(x1, y1), W = w > 0f ? w : W });
                return this;
            }
            public Builder Poly(bool closed, params float[] xy)
            {
                for (int i = 0; i + 3 < xy.Length; i += 2) L(xy[i], xy[i + 1], xy[i + 2], xy[i + 3]);
                if (closed && xy.Length >= 6) L(xy[xy.Length - 2], xy[xy.Length - 1], xy[0], xy[1]);
                return this;
            }
            public Builder Arc(float cx, float cy, float rx, float ry, float a0Deg, float a1Deg, int steps = 24)
            {
                float a0 = a0Deg * Mathf.Deg2Rad, a1 = a1Deg * Mathf.Deg2Rad;
                Vector2 prev = new Vector2(cx + Mathf.Cos(a0) * rx, cy + Mathf.Sin(a0) * ry);
                for (int i = 1; i <= steps; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)steps);
                    var p = new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry);
                    L(prev.x, prev.y, p.x, p.y);
                    prev = p;
                }
                return this;
            }
            public Builder Circle(float cx, float cy, float r) => Arc(cx, cy, r, r, 0f, 360f, 36);
            public Builder Dot(float cx, float cy, float r) { Discs.Add(new Disc { C = new Vector2(cx, cy), R = r }); return this; }
            public Builder Fill(float ax, float ay, float bx, float by, float cx, float cy)
            {
                Tris.Add(new Tri { A = new Vector2(ax, ay), B = new Vector2(bx, by), C = new Vector2(cx, cy) });
                return this;
            }
            /// <summary>Ponta de seta cheia em (x,y) apontando na direção (dx,dy).</summary>
            public Builder Head(float x, float y, float dx, float dy, float len = 0.13f, float wid = 0.10f)
            {
                var d = new Vector2(dx, dy).normalized;
                var n = new Vector2(-d.y, d.x);
                var tip = new Vector2(x, y);
                var b = tip - d * len;
                Fill(tip.x, tip.y, b.x + n.x * wid, b.y + n.y * wid, b.x - n.x * wid, b.y - n.y * wid);
                return this;
            }
        }

        public static Texture2D Get(string id)
        {
            if (string.IsNullOrEmpty(id)) id = Interact;
            if (Cache.TryGetValue(id, out var t) && t != null) return t;
            var b = new Builder();
            Draw(id, b);
            t = Rasterize(id, b);
            Cache[id] = t;
            return t;
        }

        // Coordenadas 0..1, y para baixo.
        static void Draw(string id, Builder b)
        {
            switch (id)
            {
                case Move:
                    b.L(0.5f, 0.24f, 0.5f, 0.76f).L(0.24f, 0.5f, 0.76f, 0.5f);
                    b.Head(0.5f, 0.12f, 0, -1).Head(0.5f, 0.88f, 0, 1).Head(0.12f, 0.5f, -1, 0).Head(0.88f, 0.5f, 1, 0);
                    b.Circle(0.5f, 0.5f, 0.07f);
                    break;
                case Walk:
                    b.W = 0.07f;
                    b.Arc(0.36f, 0.62f, 0.08f, 0.14f, 0, 360, 24).Dot(0.36f, 0.40f, 0.045f);
                    b.Arc(0.64f, 0.40f, 0.08f, 0.14f, 0, 360, 24).Dot(0.64f, 0.18f, 0.045f);
                    b.L(0.18f, 0.88f, 0.82f, 0.88f, 0.04f);
                    break;
                case Sprint:
                    b.Poly(false, 0.40f, 0.22f, 0.64f, 0.5f, 0.40f, 0.78f).Poly(false, 0.60f, 0.22f, 0.84f, 0.5f, 0.60f, 0.78f);
                    b.L(0.10f, 0.36f, 0.30f, 0.36f, 0.045f).L(0.04f, 0.5f, 0.32f, 0.5f, 0.045f).L(0.10f, 0.64f, 0.30f, 0.64f, 0.045f);
                    break;
                case CameraLeft:
                    b.Arc(0.5f, 0.54f, 0.30f, 0.30f, -60f, 200f, 30).Head(0.20f, 0.42f, -0.25f, 1f);
                    b.Arc(0.5f, 0.54f, 0.11f, 0.07f, 0, 360, 20).Dot(0.5f, 0.54f, 0.035f);
                    break;
                case CameraRight:
                    b.Arc(0.5f, 0.54f, 0.30f, 0.30f, -20f, 240f, 30).Head(0.80f, 0.42f, 0.25f, 1f);
                    b.Arc(0.5f, 0.54f, 0.11f, 0.07f, 0, 360, 20).Dot(0.5f, 0.54f, 0.035f);
                    break;
                case Interact:
                    b.Circle(0.5f, 0.5f, 0.17f).Dot(0.5f, 0.5f, 0.06f);
                    b.L(0.5f, 0.08f, 0.5f, 0.22f).L(0.5f, 0.78f, 0.5f, 0.92f).L(0.08f, 0.5f, 0.22f, 0.5f).L(0.78f, 0.5f, 0.92f, 0.5f);
                    b.L(0.22f, 0.22f, 0.29f, 0.29f, 0.045f).L(0.78f, 0.22f, 0.71f, 0.29f, 0.045f).L(0.22f, 0.78f, 0.29f, 0.71f, 0.045f).L(0.78f, 0.78f, 0.71f, 0.71f, 0.045f);
                    break;
                case Confirm:
                    b.Circle(0.5f, 0.5f, 0.36f).Poly(false, 0.32f, 0.52f, 0.45f, 0.65f, 0.70f, 0.37f);
                    break;
                case Menu:
                    b.L(0.24f, 0.32f, 0.76f, 0.32f).L(0.24f, 0.5f, 0.76f, 0.5f).L(0.24f, 0.68f, 0.76f, 0.68f);
                    break;
                case Attack:
                    b.L(0.24f, 0.76f, 0.80f, 0.20f, 0.07f).Head(0.86f, 0.14f, 1f, -1f, 0.10f, 0.05f);
                    b.L(0.20f, 0.56f, 0.44f, 0.80f).L(0.14f, 0.86f, 0.26f, 0.74f, 0.08f);
                    break;
                case Skills:
                    b.Fill(0.5f, 0.08f, 0.58f, 0.42f, 0.42f, 0.42f).Fill(0.5f, 0.92f, 0.58f, 0.58f, 0.42f, 0.58f);
                    b.Fill(0.08f, 0.5f, 0.42f, 0.42f, 0.42f, 0.58f).Fill(0.92f, 0.5f, 0.58f, 0.42f, 0.58f, 0.58f);
                    b.Dot(0.5f, 0.5f, 0.10f).Dot(0.80f, 0.20f, 0.04f).Dot(0.20f, 0.80f, 0.03f);
                    break;
                case Potion:
                    b.Arc(0.5f, 0.64f, 0.24f, 0.24f, -55f, 235f, 30);
                    b.L(0.36f, 0.45f, 0.40f, 0.36f).L(0.64f, 0.45f, 0.60f, 0.36f);
                    b.L(0.40f, 0.36f, 0.40f, 0.20f).L(0.60f, 0.36f, 0.60f, 0.20f).L(0.36f, 0.16f, 0.64f, 0.16f, 0.07f);
                    b.L(0.34f, 0.66f, 0.66f, 0.66f, 0.045f).Dot(0.45f, 0.75f, 0.04f).Dot(0.57f, 0.72f, 0.03f);
                    break;
                case Jump:
                    b.L(0.5f, 0.66f, 0.5f, 0.22f).Head(0.5f, 0.10f, 0, -1);
                    b.L(0.16f, 0.86f, 0.84f, 0.86f, 0.05f).Arc(0.5f, 0.86f, 0.18f, 0.08f, 180f, 360f, 16);
                    break;
                case Dodge:
                    b.Arc(0.46f, 0.62f, 0.32f, 0.30f, 200f, 335f, 24).Head(0.78f, 0.50f, 0.45f, 0.9f);
                    b.L(0.10f, 0.30f, 0.30f, 0.30f, 0.04f).L(0.16f, 0.42f, 0.32f, 0.42f, 0.04f);
                    b.L(0.18f, 0.86f, 0.82f, 0.86f, 0.045f);
                    break;
                case Crouch:
                    b.Poly(false, 0.28f, 0.30f, 0.5f, 0.50f, 0.72f, 0.30f).Poly(false, 0.28f, 0.50f, 0.5f, 0.70f, 0.72f, 0.50f);
                    b.L(0.16f, 0.86f, 0.84f, 0.86f, 0.05f);
                    break;
                case Combo:
                    b.L(0.18f, 0.62f, 0.38f, 0.30f, 0.06f).L(0.36f, 0.78f, 0.64f, 0.26f, 0.065f).L(0.56f, 0.88f, 0.88f, 0.18f, 0.07f);
                    b.Dot(0.88f, 0.18f, 0.04f);
                    break;
                case Ship:
                    b.Poly(true, 0.5f, 0.10f, 0.74f, 0.50f, 0.5f, 0.42f, 0.26f, 0.50f);
                    b.L(0.5f, 0.52f, 0.5f, 0.70f).Head(0.5f, 0.80f, 0, 1, 0.11f, 0.09f);
                    b.L(0.16f, 0.90f, 0.84f, 0.90f, 0.05f);
                    break;
                case Inventory:
                    b.Poly(true, 0.24f, 0.38f, 0.76f, 0.38f, 0.82f, 0.86f, 0.18f, 0.86f);
                    b.Arc(0.5f, 0.38f, 0.14f, 0.18f, 180f, 360f, 18);
                    b.L(0.34f, 0.56f, 0.66f, 0.56f, 0.045f);
                    break;
                case Sheet:
                    b.Circle(0.5f, 0.32f, 0.15f).Arc(0.5f, 0.92f, 0.30f, 0.36f, 180f, 360f, 26);
                    break;
                case SkillTree:
                    b.Circle(0.5f, 0.20f, 0.09f).Circle(0.24f, 0.74f, 0.09f).Circle(0.76f, 0.74f, 0.09f).Dot(0.5f, 0.74f, 0.05f);
                    b.L(0.5f, 0.29f, 0.5f, 0.69f, 0.045f).L(0.46f, 0.28f, 0.29f, 0.66f, 0.045f).L(0.54f, 0.28f, 0.71f, 0.66f, 0.045f);
                    break;
                case Attributes:
                    b.L(0.28f, 0.82f, 0.28f, 0.56f, 0.10f).L(0.5f, 0.82f, 0.5f, 0.36f, 0.10f).L(0.72f, 0.82f, 0.72f, 0.18f, 0.10f);
                    b.L(0.14f, 0.88f, 0.86f, 0.88f, 0.04f);
                    break;
                case Equipment:
                    b.Poly(true, 0.5f, 0.10f, 0.80f, 0.22f, 0.76f, 0.56f, 0.5f, 0.90f, 0.24f, 0.56f, 0.20f, 0.22f);
                    b.L(0.5f, 0.24f, 0.5f, 0.74f, 0.045f).L(0.32f, 0.42f, 0.68f, 0.42f, 0.045f);
                    break;
                case Consumables:
                    b.Poly(true, 0.5f, 0.12f, 0.84f, 0.30f, 0.5f, 0.48f, 0.16f, 0.30f);
                    b.Poly(false, 0.16f, 0.30f, 0.16f, 0.70f, 0.5f, 0.88f, 0.84f, 0.70f, 0.84f, 0.30f).L(0.5f, 0.48f, 0.5f, 0.88f);
                    break;
                case Bestiary:
                    b.Poly(false, 0.5f, 0.26f, 0.12f, 0.18f, 0.12f, 0.78f, 0.5f, 0.86f, 0.88f, 0.78f, 0.88f, 0.18f, 0.5f, 0.26f);
                    b.L(0.5f, 0.26f, 0.5f, 0.86f, 0.045f);
                    b.Dot(0.31f, 0.48f, 0.05f).Dot(0.69f, 0.48f, 0.05f);
                    break;
                case Journal:
                    b.Poly(false, 0.28f, 0.20f, 0.80f, 0.20f).Poly(false, 0.20f, 0.80f, 0.72f, 0.80f);
                    b.L(0.28f, 0.20f, 0.28f, 0.80f).L(0.72f, 0.20f, 0.72f, 0.80f);
                    b.Arc(0.80f, 0.27f, 0.07f, 0.07f, -90f, 90f, 10).Arc(0.20f, 0.73f, 0.07f, 0.07f, 90f, 270f, 10);
                    b.L(0.38f, 0.38f, 0.62f, 0.38f, 0.04f).L(0.38f, 0.50f, 0.62f, 0.50f, 0.04f).L(0.38f, 0.62f, 0.54f, 0.62f, 0.04f);
                    break;
                case Map:
                    b.Circle(0.5f, 0.5f, 0.22f).Arc(0.5f, 0.5f, 0.42f, 0.13f, 160f, 380f, 30);
                    b.Dot(0.84f, 0.18f, 0.04f).Dot(0.16f, 0.84f, 0.03f);
                    break;
                case Minimap:
                    b.Circle(0.5f, 0.5f, 0.36f).Circle(0.5f, 0.5f, 0.18f);
                    b.L(0.5f, 0.5f, 0.76f, 0.26f, 0.05f).Dot(0.5f, 0.5f, 0.05f).Dot(0.34f, 0.64f, 0.04f);
                    break;
                case Save:
                    b.Poly(true, 0.18f, 0.18f, 0.70f, 0.18f, 0.82f, 0.30f, 0.82f, 0.82f, 0.18f, 0.82f);
                    b.Poly(false, 0.32f, 0.18f, 0.32f, 0.38f, 0.62f, 0.38f, 0.62f, 0.18f);
                    b.Poly(true, 0.30f, 0.56f, 0.70f, 0.56f, 0.70f, 0.82f, 0.30f, 0.82f);
                    break;
                case PartyAI:
                    b.Poly(true, 0.28f, 0.28f, 0.72f, 0.28f, 0.72f, 0.72f, 0.28f, 0.72f).Dot(0.5f, 0.5f, 0.08f);
                    for (int i = 0; i < 3; i++)
                    {
                        float k = 0.38f + i * 0.12f;
                        b.L(k, 0.12f, k, 0.26f, 0.04f).L(k, 0.74f, k, 0.88f, 0.04f).L(0.12f, k, 0.26f, k, 0.04f).L(0.74f, k, 0.88f, k, 0.04f);
                    }
                    break;
                case Cycle:
                    b.Arc(0.5f, 0.5f, 0.30f, 0.30f, 200f, 340f, 18).Head(0.78f, 0.62f, 0.25f, 1f, 0.12f, 0.09f);
                    b.Arc(0.5f, 0.5f, 0.30f, 0.30f, 20f, 160f, 18).Head(0.22f, 0.38f, -0.25f, -1f, 0.12f, 0.09f);
                    break;
                case ChevronsLeft:
                    b.W = 0.085f;
                    b.Poly(false, 0.50f, 0.20f, 0.22f, 0.5f, 0.50f, 0.80f).Poly(false, 0.80f, 0.20f, 0.52f, 0.5f, 0.80f, 0.80f);
                    break;
                case ChevronsRight:
                    b.W = 0.085f;
                    b.Poly(false, 0.50f, 0.20f, 0.78f, 0.5f, 0.50f, 0.80f).Poly(false, 0.20f, 0.20f, 0.48f, 0.5f, 0.20f, 0.80f);
                    break;
                default:
                    b.Circle(0.5f, 0.5f, 0.3f);
                    break;
            }
        }

        static Texture2D NewIconTexture(string id) => new Texture2D(Size, Size, TextureFormat.RGBA32, true)
        {
            name = "PD_NeonIcon_" + id,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 1,
            hideFlags = HideFlags.DontSave
        };

        static Texture2D Rasterize(string id, Builder b)
        {
            var tex = NewIconTexture(id);
            var px = new Color32[Size * Size];
            RasterRows(b, px, 0, Size);
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        static void RasterRows(Builder b, Color32[] px, int y0, int y1)
        {
            const int n = Size;
            float inv = 1f / n;
            float aa = 1.1f * inv;
            Color cA = CosmicNeonTheme.NeonCyan, cB = CosmicNeonTheme.NeonViolet;
            for (int y = y0; y < y1; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) * inv, 1f - (y + 0.5f) * inv); // y para baixo no desenho
                    float d = 10f;
                    for (int i = 0; i < b.Segs.Count; i++)
                    {
                        var s = b.Segs[i];
                        d = Mathf.Min(d, DistSeg(p, s.A, s.B) - s.W * 0.5f);
                    }
                    for (int i = 0; i < b.Discs.Count; i++)
                        d = Mathf.Min(d, Vector2.Distance(p, b.Discs[i].C) - b.Discs[i].R);
                    for (int i = 0; i < b.Tris.Count; i++)
                        d = Mathf.Min(d, DistTri(p, b.Tris[i]));
                    float core = Mathf.Clamp01(0.5f - d / aa);
                    float glow = Mathf.Exp(-Mathf.Max(d, 0f) / 0.045f) * 0.42f;
                    float a = Mathf.Max(core, glow);
                    float g = Mathf.Clamp01(p.y * 0.85f + p.x * 0.25f - 0.05f);
                    Color c = Color.Lerp(cA, cB, g);
                    float white = core * 0.42f * (1f - Mathf.Clamp01(-d / (0.02f)) * 0f);
                    c = Color.Lerp(c, new Color(0.94f, 0.99f, 1f), white);
                    c.a = a;
                    px[y * n + x] = c;
                }
            }
        }

        /// <summary>Todos os ícones já estão no cache.</summary>
        public static bool AllWarm { get { foreach (var id in All) if (!Cache.TryGetValue(id, out var t) || t == null) return false; return true; } }

        /// <summary>
        /// Pré-rasteriza (t563u) os ícones de <see cref="All"/> sob a tela de loading, algumas linhas por vez, sem passar
        /// do orçamento <paramref name="budgetMs"/> (ms, lido a cada passo) por frame — os mesmos pixels de <see cref="Get"/>, que depois é só consulta.
        /// </summary>
        public static System.Collections.IEnumerator WarmAllSliced(Func<double> budgetMs)
        {
            var frame = System.Diagnostics.Stopwatch.StartNew();
            foreach (var id in All)
            {
                if (Cache.TryGetValue(id, out var have) && have != null) continue;
                var b = new Builder();
                Draw(id, b);
                var px = new Color32[Size * Size];
                for (int y = 0; y < Size; y += 8)
                {
                    RasterRows(b, px, y, Mathf.Min(Size, y + 8));
                    if (frame.Elapsed.TotalMilliseconds >= budgetMs()) { yield return null; frame.Restart(); }
                }
                if (Cache.TryGetValue(id, out have) && have != null) continue; // alguém pediu no meio
                var tex = NewIconTexture(id);
                tex.SetPixels32(px);
                tex.Apply(true, false);
                Cache[id] = tex;
                if (frame.Elapsed.TotalMilliseconds >= budgetMs()) { yield return null; frame.Restart(); }
            }
        }

        static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        static float DistTri(Vector2 p, Tri t)
        {
            float d = Mathf.Min(DistSeg(p, t.A, t.B), Mathf.Min(DistSeg(p, t.B, t.C), DistSeg(p, t.C, t.A)));
            float s1 = Cross(t.B - t.A, p - t.A), s2 = Cross(t.C - t.B, p - t.B), s3 = Cross(t.A - t.C, p - t.C);
            bool inside = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
            return inside ? -d : d;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
