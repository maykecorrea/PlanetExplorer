using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Botão AAA "AUTO EVOLUÇÃO" do Inspetor Tático (largura total): emblema vetorial próprio (anel orbital + chevrons de
    /// subida + faísca), halo pulsante, reflexo diagonal varrendo o botão e borda que respira (ciano em Manual, dourado quando
    /// um destino está ativo). Auto-contido: anima por <c>schedule</c> do próprio elemento (pausa fora do painel), sem texturas.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private sealed class AutoEvolutionIconElement : VisualElement
        {
            public float Phase;
            public bool Active;
            public AutoEvolutionIconElement()
            {
                pickingMode = PickingMode.Ignore;
                style.width = 38; style.height = 38; style.flexShrink = 0;
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext mgc)
            {
                var p = mgc.painter2D;
                var r = contentRect;
                if (r.width < 4f) return;
                var c = new Vector2(r.width * 0.5f, r.height * 0.5f);
                float R = Mathf.Min(r.width, r.height) * 0.5f - 2f;
                Color main = Active ? new Color(1f, 0.84f, 0.42f, 1f) : new Color(0.38f, 0.92f, 1f, 1f);
                Color soft = new Color(main.r, main.g, main.b, 0.30f);

                // disco de vidro
                p.fillColor = new Color(0.02f, 0.06f, 0.14f, 0.92f);
                p.BeginPath(); p.Arc(c, R, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                // anel base
                p.lineWidth = 1.5f; p.strokeColor = soft;
                p.BeginPath(); p.Arc(c, R, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();
                // arcos orbitais girando
                p.lineWidth = 2.2f; p.strokeColor = main; p.lineCap = LineCap.Round;
                float a0 = Phase * 140f;
                p.BeginPath(); p.Arc(c, R, Angle.Degrees(a0), Angle.Degrees(a0 + 70f)); p.Stroke();
                p.BeginPath(); p.Arc(c, R, Angle.Degrees(a0 + 180f), Angle.Degrees(a0 + 250f)); p.Stroke();

                // chevrons de subida (dois), com leve ondulação ascendente
                p.lineWidth = 2.6f; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
                float bob = Mathf.Sin(Phase * 3.2f) * 1.4f;
                for (int i = 0; i < 2; i++)
                {
                    float y = c.y + 4.5f - i * 6.5f + bob;
                    float w = 7.5f - i * 1.0f;
                    p.strokeColor = i == 0 ? new Color(main.r, main.g, main.b, 0.62f) : main;
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - w, y));
                    p.LineTo(new Vector2(c.x, y - w * 0.75f));
                    p.LineTo(new Vector2(c.x + w, y));
                    p.Stroke();
                }
                // faísca de 4 pontas no canto superior direito
                float sp = 0.65f + 0.35f * Mathf.Sin(Phase * 5f);
                var sc = new Vector2(c.x + R * 0.62f, c.y - R * 0.62f);
                float sl = 3.8f * sp;
                p.fillColor = Color.white;
                p.BeginPath();
                p.MoveTo(new Vector2(sc.x, sc.y - sl)); p.LineTo(new Vector2(sc.x + sl * 0.28f, sc.y - sl * 0.28f));
                p.LineTo(new Vector2(sc.x + sl, sc.y)); p.LineTo(new Vector2(sc.x + sl * 0.28f, sc.y + sl * 0.28f));
                p.LineTo(new Vector2(sc.x, sc.y + sl)); p.LineTo(new Vector2(sc.x - sl * 0.28f, sc.y + sl * 0.28f));
                p.LineTo(new Vector2(sc.x - sl, sc.y)); p.LineTo(new Vector2(sc.x - sl * 0.28f, sc.y - sl * 0.28f));
                p.ClosePath(); p.Fill();
            }
        }

        /// <summary>Botão AUTO EVOLUÇÃO de largura total, com visual próprio e brilho animado. Mesmo clique de antes.</summary>
        private Button BuildAutoEvolutionButton(string btnName, bool active, string destinyTitle, Action onClick)
        {
            var btn = new Button(() => onClick?.Invoke()) { name = btnName, text = string.Empty };
            btn.AddToClassList(SolidTextBackdrop.SkipClass);
            btn.style.flexGrow = 1; btn.style.flexShrink = 0; btn.style.flexBasis = Length.Percent(100);
            btn.style.height = 54;
            btn.style.marginTop = 6; btn.style.marginBottom = 6; btn.style.marginLeft = 3; btn.style.marginRight = 3;
            btn.style.paddingLeft = 0; btn.style.paddingRight = 0; btn.style.paddingTop = 0; btn.style.paddingBottom = 0;
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.overflow = Overflow.Visible;
            btn.style.backgroundColor = new Color(0.03f, 0.07f, 0.16f, 1f);
            btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius = 10;
            btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 10;
            btn.style.borderTopWidth = btn.style.borderBottomWidth = 1.5f;
            btn.style.borderLeftWidth = btn.style.borderRightWidth = 1.5f;

            Color accent = active ? new Color(1f, 0.82f, 0.38f, 1f) : new Color(0.30f, 0.88f, 1f, 1f);

            // halo externo pulsante
            var glow = new VisualElement { pickingMode = PickingMode.Ignore };
            glow.AddToClassList(SolidTextBackdrop.SkipClass);
            glow.style.position = Position.Absolute;
            glow.style.left = -5; glow.style.right = -5; glow.style.top = -5; glow.style.bottom = -5;
            glow.style.borderTopLeftRadius = glow.style.borderTopRightRadius = 14;
            glow.style.borderBottomLeftRadius = glow.style.borderBottomRightRadius = 14;
            glow.style.backgroundColor = new Color(accent.r, accent.g, accent.b, 0.10f);
            btn.Add(glow);

            // área recortada: fundo em faixas + reflexo diagonal
            var clip = new VisualElement { pickingMode = PickingMode.Ignore };
            clip.AddToClassList(SolidTextBackdrop.SkipClass);
            clip.style.position = Position.Absolute;
            clip.style.left = 0; clip.style.right = 0; clip.style.top = 0; clip.style.bottom = 0;
            clip.style.overflow = Overflow.Hidden;
            clip.style.borderTopLeftRadius = clip.style.borderTopRightRadius = 9;
            clip.style.borderBottomLeftRadius = clip.style.borderBottomRightRadius = 9;
            var lightBand = new VisualElement { pickingMode = PickingMode.Ignore };
            lightBand.AddToClassList(SolidTextBackdrop.SkipClass);
            lightBand.style.position = Position.Absolute;
            lightBand.style.left = 0; lightBand.style.right = 0; lightBand.style.top = 0;
            lightBand.style.height = Length.Percent(46);
            lightBand.style.backgroundColor = new Color(accent.r, accent.g, accent.b, 0.10f);
            clip.Add(lightBand);
            var rim = new VisualElement { pickingMode = PickingMode.Ignore };
            rim.AddToClassList(SolidTextBackdrop.SkipClass);
            rim.style.position = Position.Absolute;
            rim.style.left = Length.Percent(6); rim.style.right = Length.Percent(6); rim.style.bottom = 1; rim.style.height = 2;
            rim.style.backgroundColor = new Color(accent.r, accent.g, accent.b, 0.85f);
            clip.Add(rim);
            var sheen = new VisualElement { pickingMode = PickingMode.Ignore };
            sheen.AddToClassList(SolidTextBackdrop.SkipClass);
            sheen.style.position = Position.Absolute;
            sheen.style.width = 46; sheen.style.top = -30; sheen.style.height = 120;
            sheen.style.rotate = new Rotate(Angle.Degrees(20f));
            sheen.style.backgroundColor = new Color(1f, 1f, 1f, 0.13f);
            clip.Add(sheen);
            btn.Add(clip);

            var icon = new AutoEvolutionIconElement { Active = active };
            icon.style.marginLeft = 14; icon.style.marginRight = 12;
            btn.Add(icon);

            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            col.style.justifyContent = Justify.Center;
            var main = new Label("AUTO EVOLUÇÃO") { pickingMode = PickingMode.Ignore };
            main.AddToClassList(SolidTextBackdrop.SkipClass);
            main.style.fontSize = 15; main.style.unityFontStyleAndWeight = FontStyle.Bold;
            main.style.letterSpacing = 2.4f;
            main.style.color = active ? new Color(1f, 0.93f, 0.68f) : new Color(0.90f, 0.98f, 1f);
            main.style.whiteSpace = WhiteSpace.NoWrap; main.style.overflow = Overflow.Hidden; main.style.textOverflow = TextOverflow.Ellipsis;
            main.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 6f, color = new Color(accent.r * 0.3f, accent.g * 0.3f, accent.b * 0.3f, 0.95f) };
            var sub = new Label(active ? ("ATIVA · " + destinyTitle) : "MANUAL · TOQUE PARA ESCOLHER O DESTINO") { pickingMode = PickingMode.Ignore };
            sub.AddToClassList(SolidTextBackdrop.SkipClass);
            sub.style.fontSize = 10; sub.style.letterSpacing = 1f; sub.style.marginTop = 2;
            sub.style.color = new Color(accent.r, accent.g, accent.b, 0.86f);
            sub.style.whiteSpace = WhiteSpace.NoWrap; sub.style.overflow = Overflow.Hidden; sub.style.textOverflow = TextOverflow.Ellipsis;
            col.Add(main); col.Add(sub);
            btn.Add(col);

            var arrow = new Label("›") { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList(SolidTextBackdrop.SkipClass);
            arrow.style.fontSize = 28; arrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            arrow.style.color = accent; arrow.style.marginRight = 16; arrow.style.flexShrink = 0;
            btn.Add(arrow);

            bool hover = false; float hv = 0f; float t0 = Time.realtimeSinceStartup;
            btn.RegisterCallback<PointerEnterEvent>(_ => hover = true);
            btn.RegisterCallback<PointerLeaveEvent>(_ => hover = false);
            btn.schedule.Execute(() =>
            {
                if (btn.panel == null) return;
                float t = Time.realtimeSinceStartup - t0;
                hv = Mathf.MoveTowards(hv, hover ? 1f : 0f, 0.12f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.2f);
                float k = Mathf.Clamp01(0.45f + 0.55f * pulse + hv * 0.4f);
                Color bc = Color.Lerp(new Color(accent.r, accent.g, accent.b, 0.55f), Color.Lerp(accent, Color.white, 0.55f), k);
                btn.style.borderTopColor = btn.style.borderBottomColor = bc;
                btn.style.borderLeftColor = btn.style.borderRightColor = bc;
                glow.style.backgroundColor = new Color(accent.r, accent.g, accent.b, 0.06f + 0.14f * pulse + 0.10f * hv);
                float cycle = Mathf.Repeat(t * 0.38f, 1.6f);
                float w = Mathf.Max(100f, btn.layout.width);
                sheen.style.left = Mathf.Lerp(-80f, w + 40f, Mathf.Clamp01(cycle));
                sheen.style.opacity = cycle <= 1f ? 1f : 0f;
                icon.Phase = t;
                icon.MarkDirtyRepaint();
            }).Every(33);
            return btn;
        }
    }
}
