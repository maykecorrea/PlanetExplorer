using System;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Fábrica UI Toolkit do tema cósmico. Cada peça nasce com aura/energia/cosmos (regra do Mayke):
    /// painel de vidro cósmico, selo, chip de recurso com o ícone real, botão de energia, slot de item com glow
    /// da raridade, título com brilho, filete neon e animação de entrada. Classes USS: Resources/UI/CosmicNeon.uss (folha única).
    /// </summary>
    public static class CosmicUi
    {
        public const string PanelClass = "pd-cosmic-panel";
        public const string BadgeClass = "pd-cosmic-badge";
        public const string ChipClass = "pd-cosmic-chip";
        public const string ButtonClass = "pd-cosmic-btn";
        public const string SlotClass = "pd-cosmic-slot";
        public const string TitleClass = "pd-cosmic-title";
        public const string DividerClass = "pd-cosmic-divider";
        public const string ResourceIconClass = "pd-cosmic-res-icon";

        public static TextShadow Glow(Color c, float blur = 6f, float alpha = 0.75f)
        {
            // Brilho limpo e contido: dá profundidade sem estourar halo neon sobre a tipografia.
            float cleanBlur = Mathf.Clamp(blur * 0.50f, 1.5f, 5.5f);
            float cleanAlpha = Mathf.Clamp(alpha * 0.36f, 0.08f, 0.34f);
            return new TextShadow { offset = new Vector2(0f, 1f), blurRadius = cleanBlur, color = CosmicTheme.WithAlpha(c, cleanAlpha) };
        }

        public static VisualElement Panel(Color accent, string name = null)
        {
            var p = new VisualElement { name = name ?? "CosmicPanel" };
            p.AddToClassList(PanelClass);
            SetPadding(p, CosmicTheme.Space16, CosmicTheme.Space16);
            CosmicAuraFrame.Wrap(p, CosmicSurface.Panel, accent);
            return p;
        }

        public static Label Title(string text, Color color, int size = CosmicTheme.FontTitle)
        {
            var l = new Label(text);
            l.AddToClassList(TitleClass);
            l.style.fontSize = size;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = color;
            l.style.letterSpacing = 1.5f;
            l.style.textShadow = Glow(color, 6f, 0.55f);
            l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingTop = l.style.paddingBottom = 0;
            return l;
        }

        /// <summary>
        /// Selo pequeno (raridade, tier, nível): vidro tingido + borda/aura da cor. O texto fica num Label filho
        /// (TextElement desenha o texto antes dos filhos; a aura precisa ficar atrás do texto).
        /// </summary>
        public static VisualElement Badge(string text, Color accent, out Label label, int size = 12)
        {
            var b = new VisualElement { name = "CosmicBadge" };
            b.AddToClassList(BadgeClass);
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.flexShrink = 0;
            SetPadding(b, 4f, 12f);
            var f = CosmicAuraFrame.Wrap(b, CosmicSurface.Badge, accent);
            f.Chamfer = CosmicTheme.ChamferBadge;
            label = new Label(text) { name = "BadgeText", pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.letterSpacing = 0.8f;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.marginTop = label.style.marginBottom = label.style.marginLeft = label.style.marginRight = 0;
            label.style.paddingTop = label.style.paddingBottom = label.style.paddingLeft = label.style.paddingRight = 0;
            b.Add(label);
            RecolorBadge(b, accent);
            return b;
        }

        public static void RecolorBadge(VisualElement b, Color accent)
        {
            if (b == null) return;
            var label = b.Q<Label>("BadgeText");
            if (label != null)
            {
                label.style.color = Color.Lerp(accent, Color.white, 0.14f);
                label.style.textShadow = Glow(accent, 4f, 0.42f);
            }
            var f = CosmicSkin.Get(b);
            if (f != null) f.Accent = accent;
        }

        /// <summary>Ícone real do projeto. Ícones com fundo preto viram medalhão redondo com anel de luz.</summary>
        public static VisualElement ResourceIcon(string resourcePath, float size, Color ring)
        {
            var host = new VisualElement { name = "ResIcon" };
            host.AddToClassList(ResourceIconClass);
            host.style.width = size;
            host.style.height = size;
            host.style.flexShrink = 0;
            var tex = CosmicTheme.LoadIcon(resourcePath);
            if (CosmicTheme.IconHasOpaqueBackground(resourcePath))
            {
                float rad = size * 0.5f;
                host.style.borderTopLeftRadius = host.style.borderTopRightRadius = rad;
                host.style.borderBottomLeftRadius = host.style.borderBottomRightRadius = rad;
                host.style.overflow = Overflow.Hidden;
                host.style.borderTopWidth = host.style.borderBottomWidth = host.style.borderLeftWidth = host.style.borderRightWidth = 1.5f;
                host.style.borderTopColor = host.style.borderBottomColor = host.style.borderLeftColor = host.style.borderRightColor = CosmicTheme.WithAlpha(ring, 0.72f);
                host.style.backgroundColor = Color.black;
            }
            if (tex != null)
            {
                host.style.backgroundImage = new StyleBackground(tex);
                host.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            return host;
        }

        /// <summary>Chip de recurso: ícone real (size px) + valor, tooltip com o nome.</summary>
        public static VisualElement ResourceChip(string iconPath, string valueText, string tooltip, Color accent, out Label valueLabel, float iconSize = 36f)
        {
            var chip = new VisualElement { name = "ResChip" };
            chip.AddToClassList(ChipClass);
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.paddingLeft = CosmicTheme.Space8;
            chip.style.paddingRight = CosmicTheme.Space12;
            chip.style.paddingTop = chip.style.paddingBottom = CosmicTheme.Space4;
            chip.tooltip = tooltip;
            CosmicAuraFrame.Wrap(chip, CosmicSurface.Badge, accent).Chamfer = 9f;
            var icon = ResourceIcon(iconPath, iconSize, accent);
            icon.style.marginRight = CosmicTheme.Space8;
            chip.Add(icon);
            valueLabel = new Label(valueText);
            valueLabel.style.fontSize = 15;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.color = Color.Lerp(accent, Color.white, 0.14f);
            valueLabel.style.textShadow = Glow(accent, 4f, 0.45f);
            valueLabel.style.marginTop = valueLabel.style.marginBottom = 0;
            valueLabel.style.paddingTop = valueLabel.style.paddingBottom = 0;
            chip.Add(valueLabel);
            AddHoverAura(chip);
            return chip;
        }

        /// <summary>Botão de energia (gradiente da cor + faixa de brilho + aura). Texto escuro em cores claras.</summary>
        public static Button EnergyButton(string text, Color accent, Action onClick, float height = 40f)
        {
            var b = new Button(() => onClick?.Invoke()) { text = "" };
            b.AddToClassList(ButtonClass);
            b.style.height = height;
            b.style.paddingLeft = b.style.paddingRight = 24;
            b.style.paddingTop = b.style.paddingBottom = 0;
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            ClearBorderWidth(b);
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 0;
            CosmicAuraFrame.Wrap(b, CosmicSurface.Energy, accent).Chamfer = CosmicTheme.ChamferButton;
            var label = new Label(text) { name = "BtnLabel", pickingMode = PickingMode.Ignore };
            label.style.fontSize = 14;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.letterSpacing = 1.2f;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.marginTop = label.style.marginBottom = 0;
            float lum = accent.r * 0.3f + accent.g * 0.59f + accent.b * 0.11f;
            label.style.color = lum > 0.55f ? CosmicTheme.TextOnGold : CosmicTheme.TextTitle;
            if (lum <= 0.55f) label.style.textShadow = Glow(accent, 4f, 0.5f);
            b.Add(label);
            AddHoverAura(b, pressScale: true);
            return b;
        }

        public static string ButtonText(Button b) => b?.Q<Label>("BtnLabel")?.text ?? b?.text;

        /// <summary>Slot de item com arte de slot da raridade (loot_slot_tier*) sobre o brilho radial + ícone.</summary>
        public static VisualElement ItemSlot(Texture2D icon, EquipmentRarityTier tier, float size)
        {
            Color rc = CosmicTheme.RarityColor(tier);
            var slot = new VisualElement { name = "CosmicItemSlot" };
            slot.AddToClassList(SlotClass);
            slot.style.width = size;
            slot.style.height = size;
            slot.style.flexShrink = 0;
            slot.style.justifyContent = Justify.Center;
            slot.style.alignItems = Align.Center;
            var f = CosmicAuraFrame.Wrap(slot, CosmicSurface.Slot, rc);
            f.Chamfer = Mathf.Round(size * 0.14f);
            var art = OrnateUiFrames.Load(OrnateUiFrames.ItemSlotResourcePathFor(tier));
            if (art != null)
            {
                var frame = new VisualElement { name = "SlotArt", pickingMode = PickingMode.Ignore };
                frame.style.position = Position.Absolute;
                frame.style.left = frame.style.top = frame.style.right = frame.style.bottom = 0;
                frame.style.backgroundImage = new StyleBackground(art);
                frame.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                frame.style.opacity = 0.55f;
                slot.Add(frame);
            }
            var img = new VisualElement { name = "SlotIcon", pickingMode = PickingMode.Ignore };
            float inner = size * 0.92f;   // arte do item preenche o slot (4% de folga por lado)
            img.style.width = inner;
            img.style.height = inner;
            if (icon != null)
            {
                img.style.backgroundImage = new StyleBackground(icon);
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            else
            {
                img.style.alignItems = Align.Center;
                img.style.justifyContent = Justify.Center;
                img.Add(CosmicOurosIcon(inner * 0.72f));
            }
            slot.Add(img);
            return slot;
        }

        /// <summary>
        /// Emblema oficial AAA do Símbolo de Ouros Cósmico (filigrana ouro real + núcleo cristalino ciano)
        /// usado em cabeçalhos de modais e brasões em vez de caracteres ◈ / ✦ / ◆.
        /// </summary>
        public static VisualElement CosmicOurosIcon(float size, string name = null)
        {
            var tex = CosmicTheme.LoadIcon(CosmicTheme.IconCosmicOurosEmblem);
            if (tex != null)
            {
                var img = new Image
                {
                    name = string.IsNullOrEmpty(name) ? "cosmic_ouros_emblem_icon" : name,
                    image = tex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                img.style.width = size;
                img.style.height = size;
                img.style.flexShrink = 0;
                return img;
            }

            var fallback = new Label("✦")
            {
                name = string.IsNullOrEmpty(name) ? "cosmic_ouros_emblem_icon" : name,
                pickingMode = PickingMode.Ignore
            };
            fallback.style.fontSize = size * 0.65f;
            fallback.style.color = CosmicTheme.Gold;
            fallback.style.unityTextAlign = TextAnchor.MiddleCenter;
            fallback.style.flexShrink = 0;
            return fallback;
        }

        /// <summary>
        /// Imagem estática oficial da moeda 3D de Soberanos (SOB) — anel facetado de obsidiana,
        /// circuitos de ouro antigo e núcleo estelar ciano — sem rotação 3D para HUD e cabeçalhos.
        /// </summary>
        public static VisualElement SovereignCoin3DIcon(float size = 28f, string name = null)
        {
            var tex = CosmicTheme.LoadIcon(CosmicTheme.IconSovereignCoin3D)
                ?? CosmicTheme.LoadIcon(CosmicTheme.IconSovereigns);
            var img = new Image
            {
                name = string.IsNullOrEmpty(name) ? "sovereign_coin_3d_icon" : name,
                image = tex,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            img.style.width = size;
            img.style.height = size;
            img.style.flexShrink = 0;
            return img;
        }

        public static VisualElement Divider(Color accent, float height = 12f)
        {
            var d = new VisualElement { name = "CosmicDivider", pickingMode = PickingMode.Ignore };
            d.AddToClassList(DividerClass);
            d.style.height = height;
            d.style.alignSelf = Align.Stretch;
            CosmicSkin.Attach(d, CosmicSurface.Divider, accent).GlowPad = 0f;
            return d;
        }

        /// <summary>Hover: aura sobe (e leve escala). Press: afunda 3%.</summary>
        public static void AddHoverAura(VisualElement e, bool pressScale = false)
        {
            e.RegisterCallback<PointerEnterEvent>(_ => SetHover(e, 1f));
            e.RegisterCallback<PointerLeaveEvent>(_ => { SetHover(e, 0f); if (pressScale) e.style.scale = new Scale(Vector3.one); });
            if (pressScale)
            {
                e.RegisterCallback<PointerDownEvent>(_ => e.style.scale = new Scale(new Vector3(0.97f, 0.97f, 1f)), TrickleDown.TrickleDown);
                e.RegisterCallback<PointerUpEvent>(_ => e.style.scale = new Scale(Vector3.one), TrickleDown.TrickleDown);
            }
        }

        private static void SetHover(VisualElement e, float v)
        {
            var f = CosmicSkin.Get(e);
            if (f != null) f.Hover = v;
            if (v > 0f) e.AddToClassList("pd-cosmic-hover"); else e.RemoveFromClassList("pd-cosmic-hover");
        }

        /// <summary>Entrada: fade + desce 16px + escala 0.96→1 (OutBack). Sem animação no modo leve.</summary>
        public static void EnterAnimation(VisualElement e, float delayMs = 0f, float fromY = -16f)
        {
            if (e == null) return;
            if (HudUiKit.CheapMotion)
            {
                e.style.opacity = 1f;
                e.style.translate = new Translate(0, 0);
                e.style.scale = new Scale(Vector3.one);
                return;
            }
            e.style.opacity = 0f;
            e.style.translate = new Translate(0, fromY);
            float start = -1f;
            float dur = CosmicTheme.EnterMs / 1000f;
            float delay = delayMs / 1000f;
            IVisualElementScheduledItem item = null;
            item = e.schedule.Execute(() =>
            {
                float now = Time.realtimeSinceStartup;
                if (start < 0f) start = now + delay;
                float k = Mathf.Clamp01((now - start) / dur);
                if (now < start) return;
                float ease = OutBack(k);
                e.style.opacity = Mathf.Clamp01(k * 1.6f);
                e.style.translate = new Translate(0, fromY * (1f - ease));
                float s = 0.96f + 0.04f * ease;
                e.style.scale = new Scale(new Vector3(s, s, 1f));
                if (k >= 1f) item?.Pause();
            }).Every(16);
        }

        private static float OutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        public static void SetPadding(VisualElement e, float v, float h)
        {
            e.style.paddingTop = e.style.paddingBottom = v;
            e.style.paddingLeft = e.style.paddingRight = h;
        }

        public const string IconUiFullscreenExpand = "Textures/UI/Icons/icon_ui_fullscreen_expand";
        public const string IconUiFullscreenCollapse = "Textures/UI/Icons/icon_ui_fullscreen_collapse";
        public const string IconUiWarningOverload = "Textures/UI/Icons/icon_ui_warning_overload";
        public const string IconUiKeyRecover = "Textures/UI/Icons/icon_ui_key_recover";
        public const string IconUiOrbitSpin = "Textures/UI/Icons/icon_ui_orbit_spin";
        public const string IconUiLaunchShip = "Textures/UI/Icons/icon_ui_launch_ship";
        public const string IconUiChatToggle = "Textures/UI/Icons/icon_ui_chat_toggle";
        public const string IconUiChatHide = "Textures/UI/Icons/icon_ui_chat_hide";

        public static VisualElement CreateInlineImageIcon(string iconResourcePath, float sizePx = 16f, string elementName = "UiInlineIcon")
        {
            var tex = string.IsNullOrEmpty(iconResourcePath) ? null : CosmicTheme.LoadIcon(iconResourcePath);
            if (tex == null) return null;
            var icon = new VisualElement { name = elementName, pickingMode = PickingMode.Ignore };
            icon.style.width = sizePx;
            icon.style.height = sizePx;
            icon.style.flexShrink = 0;
            icon.style.backgroundImage = new StyleBackground(tex);
            icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            return icon;
        }

        /// <summary>
        /// Preenche um botão UI Toolkit com ícone PNG real + rótulo limpo (zero emoji/glifo Unicode que vira quadrado □).
        /// Atualiza in-place quando chamado novamente (ex.: alternância Tela Cheia / Restaurar Abas).
        /// </summary>
        public static void SetButtonIconAndText(
            Button btn,
            string iconResourcePath,
            string labelText,
            float iconSizePx = 15f,
            float gapPx = 6f)
        {
            if (btn == null) return;
            btn.text = "";
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.Center;

            var iconEl = btn.Q<VisualElement>("pd_btn_png_icon");
            var tex = string.IsNullOrEmpty(iconResourcePath) ? null : CosmicTheme.LoadIcon(iconResourcePath);
            if (tex != null)
            {
                if (iconEl == null)
                {
                    iconEl = new VisualElement { name = "pd_btn_png_icon", pickingMode = PickingMode.Ignore };
                    iconEl.style.flexShrink = 0;
                    iconEl.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    btn.Insert(0, iconEl);
                }
                iconEl.style.display = DisplayStyle.Flex;
                iconEl.style.width = iconSizePx;
                iconEl.style.height = iconSizePx;
                iconEl.style.marginRight = gapPx;
                iconEl.style.backgroundImage = new StyleBackground(tex);
            }
            else if (iconEl != null)
            {
                iconEl.style.display = DisplayStyle.None;
            }

            var lbl = btn.Q<Label>("pd_btn_png_label");
            if (lbl == null)
            {
                lbl = new Label { name = "pd_btn_png_label", pickingMode = PickingMode.Ignore };
                lbl.AddToClassList("pd-btn-png-label");
                lbl.style.marginTop = lbl.style.marginBottom = lbl.style.marginLeft = lbl.style.marginRight = 0;
                lbl.style.paddingTop = lbl.style.paddingBottom = lbl.style.paddingLeft = lbl.style.paddingRight = 0;
                lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                // Não fixa whiteSpace inline: permite que USS/chamadores escolham wrap (.pc-btn, .tn-btn, AureaNexo)
                // ou linha única com reticências em botões compactos de altura fixa.
                lbl.style.flexShrink = 1f;
                lbl.style.minWidth = 0f;
                lbl.style.overflow = Overflow.Hidden;
                lbl.style.textOverflow = TextOverflow.Ellipsis;
                btn.Add(lbl);
            }
            if (btn.ClassListContains("pd-settings-styled"))
                lbl.AddToClassList("pd-settings-styled");
            lbl.text = labelText ?? "";
        }

        public static void ClearBorderWidth(VisualElement e)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 0;
        }
    }
}
