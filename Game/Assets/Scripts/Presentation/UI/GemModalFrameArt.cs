using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Arte procedural do Modal Único de Gemas (Santuário de Lapidação): moldura dourada dupla com cantos
    /// em filigrana, brasão central, divisores ornamentais entre colunas, painéis com gradiente vertical e
    /// brilho (shimmer) correndo pela borda. Tudo desenhado com Painter2D + malha com cor por vértice —
    /// sem texturas de outras telas, nítido de 1280x720 a 4K.
    /// </summary>
    public static class GemModalFrameArt
    {
        public static readonly Color Gold = new Color(0.88f, 0.72f, 0.40f, 1f);
        public static readonly Color GoldDeep = new Color(0.55f, 0.42f, 0.20f, 1f);
        public static readonly Color Cyan = new Color(0.38f, 0.90f, 1f, 1f);
        public static readonly Color Violet = new Color(0.70f, 0.48f, 1f, 1f);

        public static Rect LocalRect(VisualElement el) => new Rect(0f, 0f, el.layout.width, el.layout.height);

        // ------------------------------------------------------------------ MOLDURA ÚNICA
        public static void PaintFrame(MeshGenerationContext ctx, Rect r, float t)
        {
            if (ctx == null || r.width < 60f || r.height < 60f || float.IsNaN(r.width)) return;
            FillVerticalGradient(ctx, Inset(r, 3f),
                new Color(0.040f, 0.058f, 0.104f, 0.97f),
                new Color(0.016f, 0.022f, 0.046f, 0.985f));

            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;

            // Borda externa dourada + filete interno
            p.lineWidth = 2.4f;
            p.strokeColor = Gold;
            RoundRect(p, Inset(r, 1.5f), 11f);
            p.Stroke();
            p.lineWidth = 1f;
            p.strokeColor = WithA(GoldDeep, 0.85f);
            RoundRect(p, Inset(r, 6.5f), 7f);
            p.Stroke();
            p.strokeColor = WithA(Cyan, 0.16f);
            RoundRect(p, Inset(r, 9f), 6f);
            p.Stroke();

            // Cantos em filigrana
            PaintCorner(p, new Vector2(r.xMin, r.yMin), 1f, 1f);
            PaintCorner(p, new Vector2(r.xMax, r.yMin), -1f, 1f);
            PaintCorner(p, new Vector2(r.xMin, r.yMax), 1f, -1f);
            PaintCorner(p, new Vector2(r.xMax, r.yMax), -1f, -1f);

            // Brasão no topo e na base
            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 2.2f);
            PaintCrest(p, new Vector2(r.center.x, r.yMin + 1.5f), 11f, pulse);
            PaintCrest(p, new Vector2(r.center.x, r.yMax - 1.5f), 7f, pulse);

            // Shimmer: brilho ciano correndo pela borda superior e inferior
            float span = Mathf.Max(80f, r.width * 0.14f);
            float u = Mathf.Repeat(t * 0.11f, 1.25f) - 0.125f;
            float x0 = r.xMin + 18f + u * (r.width - 36f);
            ShimmerSegment(p, new Vector2(x0 - span * 0.5f, r.yMin + 1.5f), new Vector2(x0 + span * 0.5f, r.yMin + 1.5f));
            float x1 = r.xMax - 18f - u * (r.width - 36f);
            ShimmerSegment(p, new Vector2(x1 - span * 0.5f, r.yMax - 1.5f), new Vector2(x1 + span * 0.5f, r.yMax - 1.5f));
        }

        private static void ShimmerSegment(Painter2D p, Vector2 a, Vector2 b)
        {
            const int steps = 8;
            for (int i = 0; i < steps; i++)
            {
                float f0 = i / (float)steps, f1 = (i + 1) / (float)steps;
                float mid = (f0 + f1) * 0.5f;
                float alpha = Mathf.Sin(mid * Mathf.PI);
                p.lineWidth = 2.6f;
                p.strokeColor = WithA(Color.Lerp(Cyan, Color.white, 0.35f), 0.85f * alpha);
                p.BeginPath();
                p.MoveTo(Vector2.Lerp(a, b, f0));
                p.LineTo(Vector2.Lerp(a, b, f1));
                p.Stroke();
            }
        }

        private static void PaintCorner(Painter2D p, Vector2 c, float sx, float sy)
        {
            float L = 34f;
            p.lineWidth = 2f;
            p.strokeColor = Gold;
            p.BeginPath();
            p.MoveTo(c + new Vector2(sx * 4f, sy * L));
            p.LineTo(c + new Vector2(sx * 4f, sy * 4f));
            p.LineTo(c + new Vector2(sx * L, sy * 4f));
            p.Stroke();
            p.lineWidth = 1f;
            p.strokeColor = WithA(Gold, 0.55f);
            p.BeginPath();
            p.MoveTo(c + new Vector2(sx * 12f, sy * (L - 10f)));
            p.LineTo(c + new Vector2(sx * 12f, sy * 12f));
            p.LineTo(c + new Vector2(sx * (L - 10f), sy * 12f));
            p.Stroke();
            Diamond(p, c + new Vector2(sx * 12f, sy * 12f), 4.2f, Gold, Color.Lerp(Gold, Color.white, 0.5f));
            Diamond(p, c + new Vector2(sx * L, sy * 4f), 2.6f, Gold, Gold);
            Diamond(p, c + new Vector2(sx * 4f, sy * L), 2.6f, Gold, Gold);
        }

        private static void PaintCrest(Painter2D p, Vector2 c, float size, float pulse)
        {
            p.lineWidth = 1.4f;
            p.strokeColor = Gold;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-size * 4f, 0f));
            p.LineTo(c + new Vector2(size * 4f, 0f));
            p.Stroke();
            Diamond(p, c, size, new Color(0.06f, 0.08f, 0.14f, 1f), Gold);
            Diamond(p, c, size * 0.48f, Color.Lerp(Cyan, Color.white, 0.25f * pulse), WithA(Color.white, 0.6f));
            Diamond(p, c + new Vector2(-size * 1.7f, 0f), size * 0.32f, Gold, Gold);
            Diamond(p, c + new Vector2(size * 1.7f, 0f), size * 0.32f, Gold, Gold);
        }

        // ------------------------------------------------------------------ DIVISOR ENTRE COLUNAS
        public static void PaintColumnDivider(MeshGenerationContext ctx, Rect r, float t)
        {
            if (ctx == null || r.height < 40f || float.IsNaN(r.height)) return;
            var p = ctx.painter2D;
            float x = r.center.x;
            const int segs = 24;
            for (int i = 0; i < segs; i++)
            {
                float f0 = i / (float)segs, f1 = (i + 1) / (float)segs;
                float a = Mathf.Sin(((f0 + f1) * 0.5f) * Mathf.PI);
                p.lineWidth = 1.2f;
                p.strokeColor = WithA(Gold, 0.15f + 0.6f * a);
                p.BeginPath();
                p.MoveTo(new Vector2(x, Mathf.Lerp(r.yMin + 10f, r.yMax - 10f, f0)));
                p.LineTo(new Vector2(x, Mathf.Lerp(r.yMin + 10f, r.yMax - 10f, f1)));
                p.Stroke();
            }
            // feixe de energia que sobe e desce
            float u = 0.5f + 0.5f * Mathf.Sin(t * 0.9f);
            float y = Mathf.Lerp(r.yMin + 40f, r.yMax - 40f, u);
            for (int i = 0; i < 6; i++)
            {
                float a = 1f - i / 6f;
                p.lineWidth = 2.2f;
                p.strokeColor = WithA(Cyan, 0.55f * a);
                p.BeginPath();
                p.MoveTo(new Vector2(x, y - 6f * i));
                p.LineTo(new Vector2(x, y - 6f * (i + 1)));
                p.Stroke();
                p.BeginPath();
                p.MoveTo(new Vector2(x, y + 6f * i));
                p.LineTo(new Vector2(x, y + 6f * (i + 1)));
                p.Stroke();
            }
            Diamond(p, new Vector2(x, r.center.y), 6.5f, new Color(0.06f, 0.08f, 0.14f, 1f), Gold);
            Diamond(p, new Vector2(x, r.center.y), 3f, Cyan, Cyan);
            Diamond(p, new Vector2(x, r.yMin + 14f), 3.4f, Gold, Gold);
            Diamond(p, new Vector2(x, r.yMax - 14f), 3.4f, Gold, Gold);
            Diamond(p, new Vector2(x, Mathf.Lerp(r.yMin, r.yMax, 0.25f)), 2.2f, Gold, Gold);
            Diamond(p, new Vector2(x, Mathf.Lerp(r.yMin, r.yMax, 0.75f)), 2.2f, Gold, Gold);
        }

        // ------------------------------------------------------------------ PAINEL DE COLUNA
        public static void PaintPane(MeshGenerationContext ctx, Rect r, Color accent)
        {
            if (ctx == null || r.width < 20f || r.height < 20f || float.IsNaN(r.width)) return;
            FillVerticalGradient(ctx, Inset(r, 1f),
                new Color(0.060f + accent.r * 0.03f, 0.082f + accent.g * 0.03f, 0.140f + accent.b * 0.03f, 0.78f),
                new Color(0.022f, 0.030f, 0.058f, 0.66f));
            var p = ctx.painter2D;
            p.lineWidth = 1f;
            p.strokeColor = WithA(accent, 0.22f);
            RoundRect(p, Inset(r, 0.5f), 8f);
            p.Stroke();
            // reflexo superior
            p.lineWidth = 1.4f;
            p.strokeColor = WithA(Color.Lerp(accent, Color.white, 0.4f), 0.35f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + 18f, r.yMin + 1.2f));
            p.LineTo(new Vector2(r.xMax - 18f, r.yMin + 1.2f));
            p.Stroke();
        }

        // ------------------------------------------------------------------ PRIMITIVAS
        public static void FillVerticalGradient(MeshGenerationContext ctx, Rect r, Color top, Color bottom)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            var mesh = ctx.Allocate(4, 6);
            Color32 ct = top, cb = bottom;
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMin, Vertex.nearZ), tint = ct });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMin, Vertex.nearZ), tint = ct });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMax, Vertex.nearZ), tint = cb });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMax, Vertex.nearZ), tint = cb });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
            mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);
        }

        public static void Diamond(Painter2D p, Vector2 c, float s, Color fill, Color stroke)
        {
            p.BeginPath();
            p.MoveTo(c + new Vector2(0f, -s));
            p.LineTo(c + new Vector2(s, 0f));
            p.LineTo(c + new Vector2(0f, s));
            p.LineTo(c + new Vector2(-s, 0f));
            p.ClosePath();
            p.fillColor = fill;
            p.Fill();
            p.lineWidth = 1f;
            p.strokeColor = stroke;
            p.Stroke();
        }

        public static void RoundRect(Painter2D p, Rect r, float rad)
        {
            rad = Mathf.Min(rad, r.width * 0.5f, r.height * 0.5f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + rad, r.yMin));
            p.LineTo(new Vector2(r.xMax - rad, r.yMin));
            p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + rad), rad);
            p.LineTo(new Vector2(r.xMax, r.yMax - rad));
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - rad, r.yMax), rad);
            p.LineTo(new Vector2(r.xMin + rad, r.yMax));
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - rad), rad);
            p.LineTo(new Vector2(r.xMin, r.yMin + rad));
            p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + rad, r.yMin), rad);
            p.ClosePath();
        }

        public static Rect Inset(Rect r, float d) => new Rect(r.x + d, r.y + d, Mathf.Max(0f, r.width - 2f * d), Mathf.Max(0f, r.height - 2f * d));
        public static Color WithA(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        /// <summary>Classes responsivas por largura real do modal (UI Toolkit não tem media query).</summary>
        public static void ApplyResponsiveClasses(VisualElement root, float width)
        {
            if (root == null || float.IsNaN(width) || width <= 0f) return;
            root.EnableInClassList("pd-gw--compact", width < 1320f);
            root.EnableInClassList("pd-gw--tight", width < 1080f);
            root.EnableInClassList("pd-gw--wide", width >= 2000f);
        }
    }
}
