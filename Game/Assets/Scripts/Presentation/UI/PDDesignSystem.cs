using System;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum PDButtonStyle
    {
        Gold,
        Sapphire,
        Neutral,
        Danger,
        Ghost
    }

    /// <summary>
    /// Biblioteca Global de Componentes & Harmonização Visual AAA do Planet Discover
    /// (inspirada em Tailwind CSS + Glassmorphism Espacial sobre Unity 6 UI Toolkit).
    /// Garante paleta única, contraste 100% legível e zero modais "crus" em TODO o jogo!
    /// </summary>
    public static class PDDesignSystem
    {
        // Paleta oficial única (calibrada para elegância sem estourar brilho)
        public static readonly Color BgBackdrop = new Color(0f, 0f, 0f, 0.80f);
        public static readonly Color BgGlass = new Color(0.020f, 0.020f, 0.020f, 0.94f);
        public static readonly Color BgSubtle = new Color(0.038f, 0.038f, 0.038f, 0.86f);
        public static readonly Color BgInput = new Color(0f, 0f, 0f, 0.98f);

        public static readonly Color GoldPrimary = new Color(0.894f, 0.737f, 0.322f, 1.00f);
        public static readonly Color GoldHover = new Color(0.957f, 0.824f, 0.431f, 1.00f);
        public static readonly Color GoldTitle = new Color(0.965f, 0.886f, 0.627f, 1.00f);
        public static readonly Color GoldBorder = new Color(0.839f, 0.698f, 0.329f, 0.72f);
        public static readonly Color GoldTextDark = new Color(0.031f, 0.047f, 0.094f, 1.00f);

        public static readonly Color CyanAccent = new Color(0.353f, 0.847f, 0.961f, 1.00f);
        public static readonly Color SapphireBg = new Color(0.162f, 0.162f, 0.162f, 0.95f);
        public static readonly Color SapphireHover = new Color(0.231f, 0.231f, 0.231f, 1.00f);
        public static readonly Color SapphireBorder = new Color(0.329f, 0.761f, 0.933f, 0.75f);

        public static readonly Color NeutralBg = new Color(0.045f, 0.045f, 0.045f, 0.92f);
        public static readonly Color NeutralHover = new Color(0.075f, 0.075f, 0.075f, 0.98f);
        public static readonly Color NeutralBorder = new Color(0.380f, 0.506f, 0.680f, 0.46f);

        public static readonly Color DangerBg = new Color(0.494f, 0.102f, 0.141f, 0.92f);
        public static readonly Color DangerHover = new Color(0.659f, 0.141f, 0.188f, 0.98f);
        public static readonly Color DangerBorder = new Color(0.973f, 0.443f, 0.443f, 0.72f);

        public static readonly Color TextPrimary = new Color(0.949f, 0.965f, 0.988f, 1.00f);
        public static readonly Color TextMuted = new Color(0.706f, 0.776f, 0.871f, 1.00f);
        public static readonly Color Emerald = new Color(0.431f, 0.906f, 0.718f, 1.00f);
        public static readonly Color Rose = new Color(0.988f, 0.647f, 0.647f, 1.00f);

        // ---- Tipos de dano das skills (painel, tooltips e números flutuantes usam SEMPRE estes tokens) ----
        /// <summary>Físico: âmbar quente (aço aquecido / ATK).</summary>
        public static readonly Color DamagePhysical = new Color(1.000f, 0.690f, 0.220f, 1.00f);   // #FFB038
        /// <summary>Mágico: azul-violeta arcano (MAG).</summary>
        public static readonly Color DamageMagical = new Color(0.498f, 0.545f, 1.000f, 1.00f);    // #7F8BFF
        /// <summary>Misto: rosa-coral, a mistura de âmbar quente + violeta frio (ATK e MAG).</summary>
        public static readonly Color DamageMixed = new Color(1.000f, 0.373f, 0.635f, 1.00f);      // #FF5FA2
        /// <summary>Cura usa a mesma menta dos números de cura; Suporte, um cinza-azulado neutro.</summary>
        public static readonly Color DamageHeal = new Color(0.302f, 1.000f, 0.776f, 1.00f);       // #4DFFC6
        public static readonly Color DamageSupport = new Color(0.690f, 0.769f, 0.871f, 1.00f);    // #B0C4DE

        public static Color DamageTypeColor(SkillDamageType type)
        {
            switch (type)
            {
                case SkillDamageType.Physical: return DamagePhysical;
                case SkillDamageType.Magical: return DamageMagical;
                case SkillDamageType.Mixed: return DamageMixed;
                case SkillDamageType.Heal: return DamageHeal;
                default: return DamageSupport;
            }
        }

        /// <summary>Fundo escuro do chip do tipo (mesmo matiz, bem escurecido).</summary>
        public static Color DamageTypeFill(SkillDamageType type)
        {
            Color c = DamageTypeColor(type);
            return new Color(c.r * 0.14f + 0.02f, c.g * 0.14f + 0.02f, c.b * 0.14f + 0.03f, 0.94f);
        }

        public static Color DamageTypeBorder(SkillDamageType type)
        {
            Color c = DamageTypeColor(type);
            return new Color(c.r, c.g, c.b, 0.66f);
        }

        public static void SetUniformBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
            el.style.borderRightWidth = width;
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }

        public static void SetUniformRadius(VisualElement el, float radius)
        {
            el.style.borderTopLeftRadius = radius;
            el.style.borderTopRightRadius = radius;
            el.style.borderBottomLeftRadius = radius;
            el.style.borderBottomRightRadius = radius;
        }

        public static void SetPadding(VisualElement el, float vertical, float horizontal)
        {
            el.style.paddingTop = vertical;
            el.style.paddingBottom = vertical;
            el.style.paddingLeft = horizontal;
            el.style.paddingRight = horizontal;
        }

        /// <summary>
        /// Cria um Modal Backdrop 100% fullscreen + Janela Glassmorphism responsiva + Cabeçalho padronizado com botão Fechar.
        /// </summary>
        public static (VisualElement Backdrop, VisualElement Window, VisualElement Body) CreateModalShell(
            string kickerText,
            string titleText,
            string subtitleText,
            float maxWidthPx,
            Action onClose)
        {
            var backdrop = new VisualElement();
            backdrop.AddToClassList("pd-modal-backdrop");
            backdrop.pickingMode = PickingMode.Position;
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.top = 0;
            backdrop.style.right = 0;
            backdrop.style.bottom = 0;
            backdrop.style.width = Length.Percent(100);
            backdrop.style.height = Length.Percent(100);
            backdrop.style.backgroundColor = BgBackdrop;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.alignItems = Align.Center;
            SetPadding(backdrop, 16, 16);

            var window = new VisualElement();
            window.AddToClassList("pd-glass");
            window.style.width = Length.Percent(100);
            // Folga suave (+7%) na largura máxima para acomodar letras um pouco maiores sem cortar nem distorcer
            window.style.maxWidth = Mathf.Round(maxWidthPx * 1.07f);
            window.style.maxHeight = Length.Percent(94);
            window.style.backgroundColor = BgGlass;
            SetUniformBorder(window, 1.5f, GoldBorder);
            window.style.borderTopWidth = 2;
            window.style.borderTopColor = CyanAccent;
            SetUniformRadius(window, 12);
            SetPadding(window, 16, 22);

            // Efeito de luz ambiental bem suave atrás da janela do modal (backlight cósmico sutil)
            AttachSoftModalBacklight(backdrop, window);

            // Header padronizado
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.FlexStart;
            header.style.marginBottom = 6;
            header.style.flexShrink = 0;

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexShrink = 1;
            titleCol.style.paddingRight = 12;

            if (!string.IsNullOrEmpty(kickerText))
            {
                var kicker = new Label(kickerText);
                kicker.style.fontSize = 11.5f;
                kicker.style.letterSpacing = 1.6f;
                kicker.style.color = CyanAccent;
                kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
                kicker.style.marginBottom = 2;
                titleCol.Add(kicker);
            }

            var title = new Label(titleText);
            title.AddToClassList("pd-title");
            title.style.fontSize = 22;
            title.style.color = GoldTitle;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleCol.Add(title);

            if (!string.IsNullOrEmpty(subtitleText))
            {
                var sub = new Label(subtitleText);
                sub.style.fontSize = 11;
                sub.style.color = TextMuted;
                sub.style.marginTop = 2;
                sub.style.whiteSpace = WhiteSpace.Normal;
                titleCol.Add(sub);
            }
            header.Add(titleCol);

            if (onClose != null)
            {
                var closeBtn = CreateButton("✕  FECHAR", PDButtonStyle.Neutral, onClose, height: 30f);
                closeBtn.style.fontSize = 11.5f;
                closeBtn.style.marginBottom = 0;
                closeBtn.style.flexShrink = 0;
                header.Add(closeBtn);
            }
            window.Add(header);
            window.Add(CreateDivider());

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Column;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;
            window.Add(body);

            backdrop.Add(window);
            // Abrir/fechar com o mesmo fade + zoom dos painéis exclusivos: o fade vai no backdrop, o zoom na janela
            PanelTransitionAnimator.SetZoomTarget(backdrop, window);
            return (backdrop, window, body);
        }

        public static VisualElement CreateDivider()
        {
            var line = new VisualElement();
            line.AddToClassList("pd-divider-gold");
            line.style.height = 1;
            line.style.width = Length.Percent(100);
            line.style.backgroundColor = new Color(0.84f, 0.70f, 0.33f, 0.30f);
            line.style.marginTop = 4;
            line.style.marginBottom = 10;
            line.style.flexShrink = 0;
            return line;
        }

        public static VisualElement CreateSectionCard(string sectionTitle = null)
        {
            var box = new VisualElement();
            box.AddToClassList("pd-glass-subtle");
            box.style.backgroundColor = BgSubtle;
            SetUniformBorder(box, 1f, new Color(0.38f, 0.52f, 0.72f, 0.32f));
            SetUniformRadius(box, 9);
            SetPadding(box, 11, 14);
            box.style.marginBottom = 10;

            if (!string.IsNullOrEmpty(sectionTitle))
            {
                var lbl = new Label(sectionTitle.ToUpperInvariant());
                lbl.style.fontSize = 10.5f;
                lbl.style.letterSpacing = 1.3f;
                lbl.style.color = CyanAccent;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.marginBottom = 8;
                box.Add(lbl);
            }
            return box;
        }

        public static Button CreateButton(string text, PDButtonStyle styleVariant, Action onClick, float height = 38f)
        {
            var btn = new Button(onClick) { text = text };
            ApplyButtonStyle(btn, styleVariant, height);
            return btn;
        }

        public static void ApplyButtonStyle(Button btn, PDButtonStyle variant, float height = 38f)
        {
            if (btn == null) return;
            Color bg, bgHover, fg, border, borderHover;
            string css;

            switch (variant)
            {
                case PDButtonStyle.Gold:
                    css = "pd-btn-gold";
                    bg = GoldPrimary; bgHover = GoldHover; fg = GoldTextDark;
                    border = new Color(1f, 0.95f, 0.75f, 1f); borderHover = Color.white;
                    break;
                case PDButtonStyle.Sapphire:
                    css = "pd-btn-sapphire";
                    bg = SapphireBg; bgHover = SapphireHover; fg = TextPrimary;
                    border = SapphireBorder; borderHover = CyanAccent;
                    break;
                case PDButtonStyle.Danger:
                    css = "pd-btn-danger";
                    bg = DangerBg; bgHover = DangerHover; fg = new Color(1f, 0.92f, 0.94f, 1f);
                    border = DangerBorder; borderHover = Rose;
                    break;
                case PDButtonStyle.Ghost:
                    css = "pd-btn-ghost";
                    bg = new Color(0f, 0f, 0f, 0f); bgHover = new Color(0.35f, 0.85f, 0.96f, 0.14f); fg = TextMuted;
                    border = new Color(0f, 0f, 0f, 0f); borderHover = new Color(0.35f, 0.85f, 0.96f, 0.40f);
                    break;
                default:
                    css = "pd-btn-neutral";
                    bg = NeutralBg; bgHover = NeutralHover; fg = TextMuted;
                    border = NeutralBorder; borderHover = SapphireBorder;
                    break;
            }

            btn.AddToClassList(css);
            btn.style.backgroundImage = StyleKeyword.None;
            btn.style.backgroundColor = bg;
            btn.style.color = fg;
            btn.style.height = height;
            btn.style.fontSize = height >= 42f ? 14 : 13;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            SetUniformBorder(btn, 1f, border);
            SetUniformRadius(btn, 7);
            SetPadding(btn, 0, 14);
            btn.style.marginBottom = 6;

            btn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                if (HasCustomBackgroundArt(btn))
                {
                    btn.style.backgroundColor = Color.clear;
                    SetUniformBorder(btn, 0f, Color.clear);
                    SetUniformRadius(btn, 0f);
                    btn.style.unityBackgroundImageTintColor = new Color(1.08f, 1.05f, 0.98f, 1f);
                    return;
                }
                btn.style.backgroundColor = bgHover;
                SetUniformBorder(btn, 1f, borderHover);
                if (variant == PDButtonStyle.Neutral || variant == PDButtonStyle.Ghost)
                    btn.style.color = TextPrimary;
            });
            btn.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                if (HasCustomBackgroundArt(btn))
                {
                    btn.style.backgroundColor = Color.clear;
                    SetUniformBorder(btn, 0f, Color.clear);
                    SetUniformRadius(btn, 0f);
                    btn.style.unityBackgroundImageTintColor = Color.white;
                    return;
                }
                btn.style.backgroundColor = bg;
                SetUniformBorder(btn, 1f, border);
                btn.style.color = fg;
            });
        }

        public static bool HasCustomBackgroundArt(VisualElement el)
        {
            if (el == null) return false;
            if (el.ClassListContains("pd-has-art-bg")
                || el.ClassListContains("pd-frame-btn-gold")
                || el.ClassListContains("pd-frame-btn-ghost")
                || el.ClassListContains("pd-frame-keycap")
                || el.ClassListContains("pd-frame-card"))
                return true;
            var bi = el.style.backgroundImage;
            if (bi.keyword == StyleKeyword.Undefined)
            {
                var v = bi.value;
                if (v.texture != null || v.sprite != null || v.vectorImage != null || v.renderTexture != null)
                    return true;
            }
            return false;
        }

        public static void ApplyTabPillStyle(Button btn, bool active)
        {
            if (btn == null) return;
            btn.RemoveFromClassList("pd-tab-pill");
            btn.RemoveFromClassList("pd-tab-pill-active");
            btn.AddToClassList(active ? "pd-tab-pill-active" : "pd-tab-pill");
            btn.style.backgroundImage = StyleKeyword.None;
            btn.style.height = 34;
            btn.style.fontSize = 13;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Hidden;
            SetPadding(btn, 0, 14);
            SetUniformRadius(btn, 7);
            btn.style.marginRight = 6;

            if (active)
            {
                btn.style.backgroundColor = new Color(0.89f, 0.74f, 0.32f, 0.22f);
                btn.style.color = GoldTitle;
                SetUniformBorder(btn, 1.5f, GoldPrimary);
            }
            else
            {
                btn.style.backgroundColor = new Color(0.030f, 0.030f, 0.030f, 0.80f);
                btn.style.color = TextMuted;
                SetUniformBorder(btn, 1f, new Color(0.34f, 0.46f, 0.64f, 0.35f));
            }
        }

        public static (VisualElement Row, Slider Slider, Label ValueLabel) CreateSliderRow(
            string labelText,
            float min,
            float max,
            float initialValue,
            Func<float, string> formatter,
            Action<float> onChanged)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Column;
            row.style.marginBottom = 10;

            var topLine = new VisualElement();
            topLine.style.flexDirection = FlexDirection.Row;
            topLine.style.alignItems = Align.Center;
            topLine.style.justifyContent = Justify.SpaceBetween;
            topLine.style.marginBottom = 2;

            var lbl = new Label(labelText);
            lbl.style.color = TextPrimary;
            lbl.style.fontSize = 12;
            lbl.style.flexGrow = 1;
            lbl.style.flexShrink = 1;
            lbl.style.minWidth = 0;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.paddingRight = 10;
            topLine.Add(lbl);

            var slider = new Slider(min, max) { value = Mathf.Clamp(initialValue, min, max) };
            slider.style.width = Length.Percent(100);
            slider.style.minHeight = 22;
            slider.style.marginLeft = 0;
            slider.style.marginRight = 0;
            slider.style.marginTop = 0;
            slider.style.marginBottom = 0;

            var valLbl = new Label(formatter != null ? formatter(slider.value) : $"{slider.value:0}");
            valLbl.style.flexShrink = 0;
            valLbl.style.whiteSpace = WhiteSpace.NoWrap;
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            valLbl.style.color = GoldTitle;
            valLbl.style.fontSize = 12;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            topLine.Add(valLbl);

            row.Add(topLine);
            row.Add(slider);

            slider.RegisterValueChangedCallback(evt =>
            {
                valLbl.text = formatter != null ? formatter(evt.newValue) : $"{evt.newValue:0}";
                onChanged?.Invoke(evt.newValue);
            });

            return (row, slider, valLbl);
        }

        public static (VisualElement Row, Button ToggleBtn) CreateToggleRow(
            string labelText,
            string descText,
            bool initialState,
            Action<bool> onChanged)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginBottom = 8;
            row.style.paddingBottom = 7;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(0.36f, 0.50f, 0.70f, 0.16f);

            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Column;
            left.style.flexGrow = 1;
            left.style.flexShrink = 1;
            left.style.minWidth = 0;
            left.style.paddingRight = 12;

            var lbl = new Label(labelText);
            lbl.style.color = TextPrimary;
            lbl.style.fontSize = 12;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            left.Add(lbl);

            if (!string.IsNullOrEmpty(descText))
            {
                var desc = new Label(descText);
                desc.style.color = TextMuted;
                desc.style.fontSize = 10.5f;
                desc.style.marginTop = 1;
                desc.style.whiteSpace = WhiteSpace.Normal;
                left.Add(desc);
            }
            row.Add(left);

            bool state = initialState;
            Button btn = null;
            void RefreshBtn()
            {
                btn.text = state ? "ATIVADO" : "DESATIVADO";
                btn.style.backgroundImage = StyleKeyword.None;
                btn.style.backgroundColor = state ? new Color(0.10f, 0.42f, 0.34f, 0.92f) : NeutralBg;
                btn.style.color = state ? Emerald : TextMuted;
                SetUniformBorder(btn, 1f, state ? Emerald : NeutralBorder);
            }

            btn = new Button(() =>
            {
                state = !state;
                RefreshBtn();
                onChanged?.Invoke(state);
            });
            btn.style.width = 120;
            btn.style.minWidth = 120;
            btn.style.height = 30;
            btn.style.flexShrink = 0;
            btn.style.fontSize = 11;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Hidden;
            SetPadding(btn, 0, 10);
            SetUniformRadius(btn, 6);
            RefreshBtn();
            row.Add(btn);

            return (row, btn);
        }

        public const string SoftModalBacklightName = "pd_modal_soft_backlight";

        /// <summary>
        /// Anexa um efeito de luz ambiental bem suave (backlight cósmico difuso) atrás de qualquer modal.
        /// Idempotente, zero custo por frame e 100% click-through (<see cref="PickingMode.Ignore"/>).
        /// Quando <paramref name="framedWindow"/> é informado, o halo envolve exatamente as bordas da janela
        /// vazando suavemente sobre o backdrop; quando nulo, aplica luz indireta suave atrás do próprio painel.
        /// </summary>
        public static VisualElement AttachSoftModalBacklight(
            VisualElement host,
            VisualElement framedWindow = null,
            Color? primaryTint = null,
            Color? secondaryTint = null)
        {
            if (host == null) return null;
            var existing = host.Q<VisualElement>(SoftModalBacklightName);
            if (existing != null) return existing;

            Color cPrimary = primaryTint ?? new Color(0.28f, 0.78f, 1.00f, 1f);
            Color cSecondary = secondaryTint ?? new Color(0.56f, 0.36f, 0.96f, 1f);

            var glowLayer = new VisualElement
            {
                name = SoftModalBacklightName,
                pickingMode = PickingMode.Ignore
            };
            glowLayer.style.position = Position.Absolute;
            glowLayer.style.left = 0;
            glowLayer.style.top = 0;
            glowLayer.style.right = 0;
            glowLayer.style.bottom = 0;

            glowLayer.generateVisualContent += ctx =>
            {
                Rect full = glowLayer.contentRect;
                if (full.width < 16f || full.height < 16f) return;

                if (framedWindow != null && framedWindow.layout.width > 16f && framedWindow.layout.height > 16f)
                {
                    var p = ctx.painter2D;
                    Rect wr = framedWindow.layout;
                    // Halo retangular suave apenas em torno das 4 bordas externas do modal (sem círculos no fundo)
                    const int layers = 6;
                    const float maxSpread = 28f;
                    for (int i = layers - 1; i >= 0; i--)
                    {
                        float t = (i + 1f) / layers;
                        float spread = maxSpread * t;
                        float falloff = (1f - t) * (1f - t);
                        float alpha = 0.006f + falloff * 0.036f;
                        Color tint = Color.Lerp(cPrimary, cSecondary, t * 0.55f);
                        p.fillColor = new Color(tint.r, tint.g, tint.b, alpha);
                        DrawRoundedRectPath(
                            p,
                            wr.x - spread,
                            wr.y - spread,
                            wr.width + spread * 2f,
                            wr.height + spread * 2f,
                            16f + spread * 0.45f);
                        p.Fill();
                    }
                }
            };

            if (framedWindow != null)
            {
                framedWindow.RegisterCallback<GeometryChangedEvent>(_ => glowLayer.MarkDirtyRepaint());
            }
            host.RegisterCallback<GeometryChangedEvent>(_ => glowLayer.MarkDirtyRepaint());
            host.Insert(0, glowLayer);
            return glowLayer;
        }

        private static void DrawRoundedRectPath(Painter2D p, float x, float y, float w, float h, float radius)
        {
            float r = Mathf.Clamp(radius, 0f, Mathf.Min(w, h) * 0.5f);
            p.BeginPath();
            p.MoveTo(new Vector2(x + r, y));
            p.LineTo(new Vector2(x + w - r, y));
            p.ArcTo(new Vector2(x + w, y), new Vector2(x + w, y + r), r);
            p.LineTo(new Vector2(x + w, y + h - r));
            p.ArcTo(new Vector2(x + w, y + h), new Vector2(x + w - r, y + h), r);
            p.LineTo(new Vector2(x + r, y + h));
            p.ArcTo(new Vector2(x, y + h), new Vector2(x, y + h - r), r);
            p.LineTo(new Vector2(x, y + r));
            p.ArcTo(new Vector2(x, y), new Vector2(x + r, y), r);
            p.ClosePath();
        }

        public const string TypoBoostedClass = "pd-typo-boosted";
        public const string TypoFixedClass = "pd-typo-fixed";

        /// <summary>
        /// Eleva suavemente o tamanho (+1 a +2 px proporcional) e o peso (Bold + micro-sombra de nitidez)
        /// das letras em todo o menu, sem explodir nem distorcer os containers.
        /// 100% idempotente via classe <see cref="TypoBoostedClass"/> (nunca acumula 2×).
        /// </summary>
        public static void BoostMenuTypography(VisualElement root)
        {
            if (root == null) return;
            foreach (var te in root.Query<TextElement>().ToList())
            {
                if (te == null || te.ClassListContains(TypoBoostedClass) || te.ClassListContains(TypoFixedClass))
                    continue;
                if (te.GetFirstAncestorOfType<TextField>() != null) continue;

                te.AddToClassList(TypoBoostedClass);

                // Promove letras finas para negrito nítido em todo o menu (preservando itálico quando houver)
                if (te.style.unityFontStyleAndWeight.keyword == StyleKeyword.Null
                    || te.style.unityFontStyleAndWeight.value == FontStyle.Normal)
                {
                    te.style.unityFontStyleAndWeight = FontStyle.Bold;
                }
                else if (te.style.unityFontStyleAndWeight.value == FontStyle.Italic)
                {
                    te.style.unityFontStyleAndWeight = FontStyle.BoldAndItalic;
                }

                // Aumenta tamanho suavemente por faixa apenas quando definido inline (os sem inline já sobem pelo USS global)
                if (te.style.fontSize.keyword == StyleKeyword.Undefined && te.style.fontSize.value.unit == LengthUnit.Pixel)
                {
                    float cur = te.style.fontSize.value.value;
                    if (cur > 0f && cur <= 20.5f)
                    {
                        float bump = cur <= 10.5f ? 1.8f : (cur <= 14.5f ? 1.5f : 1.0f);
                        // Micro-badges de 1-3 caracteres (ex.: "1/5", "+", "✕", "Nv.2") ganham boost menor para não estourar caixas fixas
                        string raw = te.text ?? "";
                        if (raw.Length <= 4 && cur <= 11f)
                            bump = 0.8f;
                        te.style.fontSize = Mathf.Min(22f, cur + bump);
                    }
                }

                // Micro-sombra sutil para dar mais peso e nitidez sobre fundos translúcidos (sem borrar)
                if (te.style.textShadow.keyword == StyleKeyword.Null)
                {
                    te.style.textShadow = new TextShadow
                    {
                        offset = new Vector2(0f, 1f),
                        blurRadius = 2f,
                        color = new Color(0f, 0f, 0f, 0.58f)
                    };
                }
            }
        }

        /// <summary>
        /// Varredura global de harmonização aplicada automaticamente em TODOS os modais registrados no
        /// UIThemeAndPanelManager — corrige na hora textos pretos invisíveis, inputs crus e botões sem estilo
        /// em qualquer painel legado do projeto, além de aplicar o efeito de luz ambiental bem suave atrás dos modais!
        /// </summary>
        public static void HarmonizePanelTree(VisualElement root)
        {
            if (root == null) return;
            if (root.ClassListContains("pd-shop-clean") || root.Q(className: "pd-shop-clean") != null)
                return;

            // 0) Luz ambiental bem suave atrás de qualquer modal/backdrop registrado (1×, idempotente)
            if (root.ClassListContains("pd-modal-backdrop") || root.ClassListContains("pd-fullscreen-modal-overlay"))
            {
                VisualElement innerWindow = root.Q(className: "pd-glass") ?? root.Q(className: "pd-panel");
                bool isFullScreen = innerWindow != null && innerWindow.ClassListContains("pd-fullscreen-character-panel");
                if (isFullScreen)
                    AttachSoftModalBacklight(innerWindow, null);
                else
                    AttachSoftModalBacklight(root, innerWindow);
            }
            else if (root.ClassListContains("pd-panel"))
            {
                AttachSoftModalBacklight(root, null);
            }
            else
            {
                var nestedBackdrop = root.Q(className: "pd-modal-backdrop");
                if (nestedBackdrop != null)
                {
                    VisualElement innerWindow = nestedBackdrop.Q(className: "pd-glass") ?? nestedBackdrop.Q(className: "pd-panel");
                    AttachSoftModalBacklight(nestedBackdrop, innerWindow);
                }
            }

            // 0.5) Tipografia mais nítida, levemente maior e mais grossa em todo o menu (idempotente)
            BoostMenuTypography(root);

            // 0.6) Regra global: fundo atrás de TODO texto 100% opaco (mantém molduras/arte; ver SolidTextBackdrop)
            SolidTextBackdrop.Watch(root);

            // 1) TextFields: garante contraste branco sobre fundo escuro em 100% dos modais
            foreach (var tf in root.Query<TextField>().ToList())
            {
                if (tf.labelElement != null && tf.labelElement.style.color.keyword == StyleKeyword.Null)
                    tf.labelElement.style.color = TextMuted;

                var inputBox = tf.Q(className: "unity-base-text-field__input") ?? tf.Q("unity-text-input");
                if (inputBox != null)
                {
                    if (inputBox.style.backgroundColor.keyword == StyleKeyword.Null)
                        inputBox.style.backgroundColor = BgInput;
                    inputBox.style.color = TextPrimary;
                    foreach (var te in inputBox.Query<TextElement>().ToList())
                        te.style.color = TextPrimary;
                }
            }

            // 2) Botões legados sem cor explícita (evita texto preto invisível em cima de fundo escuro!)
            foreach (var btn in root.Query<Button>().ToList())
            {
                if (btn.style.color.keyword == StyleKeyword.Null &&
                    !btn.ClassListContains("pd-btn-gold") &&
                    !btn.ClassListContains("pd-btn-primary") &&
                    !btn.ClassListContains("pd-tw-btn") &&
                    !btn.ClassListContains("pd-tw-tab") &&
                    !btn.ClassListContains("pd-settings-styled"))
                {
                    btn.style.color = TextPrimary;
                }
            }

            // 3) Labels sem cor explícita dentro de modais escuros
            foreach (var lbl in root.Query<Label>().ToList())
            {
                bool insideStyledButton = lbl.parent is Button pb && (
                    pb.ClassListContains("pd-settings-styled") ||
                    pb.ClassListContains("pd-btn-gold") ||
                    pb.ClassListContains("pd-btn-primary"));
                if (lbl.style.color.keyword == StyleKeyword.Null &&
                    lbl.name != "pd_btn_png_label" &&
                    !insideStyledButton &&
                    !lbl.ClassListContains("pd-title") &&
                    !lbl.ClassListContains("pd-subtitle") &&
                    !lbl.ClassListContains("pd-gold-accent") &&
                    !lbl.ClassListContains("pd-cyan-accent") &&
                    !lbl.ClassListContains("pd-settings-styled"))
                {
                    lbl.style.color = TextPrimary;
                }
            }

            // 4) Toggles e campos numéricos/dropdowns legados sem cor explícita
            foreach (var tog in root.Query<Toggle>().ToList())
            {
                if (tog.labelElement != null && tog.labelElement.style.color.keyword == StyleKeyword.Null)
                    tog.labelElement.style.color = TextPrimary;
            }
            foreach (var dd in root.Query<DropdownField>().ToList())
            {
                if (dd.labelElement != null && dd.labelElement.style.color.keyword == StyleKeyword.Null)
                    dd.labelElement.style.color = TextMuted;
                dd.style.color = TextPrimary;
            }
        }
    }
}
