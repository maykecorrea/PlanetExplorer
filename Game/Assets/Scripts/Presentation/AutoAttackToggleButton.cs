using System;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Botão redondo da ESPADA CÓSMICA (t812u). Clique liga/desliga o modo ATAQUE AUTOMÁTICO
    /// (<see cref="AutoAttackToggleState"/>). Ligado: anel dourado/violeta pulsante + brilho.
    /// t823u: fica ACIMA do dock de atalhos de poção (ITENS, canto inferior-direito), centrado na coluna de slots,
    /// em toda cena que monta o <see cref="HudSideItemsDock"/> (Khar-Dûn, Cidade do Koor, Vael-Mora, Sonhos, Nave-Mãe).
    /// O feed de loot reserva <see cref="ReservedHeight"/> a mais embaixo para não cobrir o botão.
    /// </summary>
    public sealed class AutoAttackToggleButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public const string ButtonName = "AutoAttackToggleButton";
        public const string IconResource = "Textures/UI/Hud/icon_auto_attack_cosmic";
        public const float Size = 74f;

        private Image _ringOuter, _ringPulse, _glow, _statusPillBg;
        private RawImage _icon;
        private GameObject _tooltip;
        private Text _tooltipText, _statusPillText;
        private Font _font;
        private bool _hover;

        /// <summary>Altura extra (px lógicos) reservada acima do dock: folga + medalhão 74px + pílula + folga.</summary>
        public const float GapAboveDock = 14f;
        public const float ReservedHeight = GapAboveDock + Size + 20f;

        private CanvasGroup _group;

        public static AutoAttackToggleButton EnsureAbovePotionDock(Transform canvasRoot, Font font)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.Find(ButtonName);
            if (existing != null) return existing.GetComponent<AutoAttackToggleButton>();
            var go = new GameObject(ButtonName, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(canvasRoot, false);
            var b = go.AddComponent<AutoAttackToggleButton>();
            b._font = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont ?? font;
            b._group = go.GetComponent<CanvasGroup>();
            b.Build();
            b.ApplyPlacement();
            return b;
        }

        private void ApplyPlacement()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            float inset = HudSafeArea.RightInset;
            // centro da coluna de slots do dock (deslocado ligeiramente para dentro se o medalhão for mais largo que o dock)
            float cx = HudRightRailStyle.RightMargin + inset + Mathf.Max(HudRightRailStyle.DockWidth, Size) * 0.5f;
            rt.anchoredPosition = new Vector2(-cx + Size * 0.5f, HudRightRailStyle.DockBottom + HudRightRailStyle.DockHeight + GapAboveDock + 6f);
            if (_group != null)
            {
                bool yield = HudRightRailStyle.YieldsToSidebar(inset);
                _group.alpha = yield ? 0f : 1f;
                _group.blocksRaycasts = !yield;
                _group.interactable = !yield;
            }
        }

        private void Build()
        {
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(Size, Size);

            // Aura externa vibrante quando Ataque Automático está ligado
            _glow = HudRightRailStyle.AddImage(rt, "ActiveGlow", HudRightRailStyle.GlowRing, new Color(0.62f, 0.36f, 1f, 0f), sliced: false);
            HudRightRailStyle.Stretch(_glow, -20f);

            // Base clicável generosa sob o medalhão AAA
            var disc = HudRightRailStyle.AddImage(rt, "Disc", HudRightRailStyle.GlowDot, new Color(0.02f, 0.04f, 0.10f, 0.88f), sliced: false);
            HudRightRailStyle.Stretch(disc, 2f);
            disc.raycastTarget = true;

            // Arte AAA esculpida do medalhão de Ataque Automático (ouro + obsidiana + espada celestial)
            var tex = Resources.Load<Texture2D>(IconResource);
            var iconGo = new GameObject("CosmicSwordIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(rt, false);
            _icon = iconGo.GetComponent<RawImage>();
            _icon.texture = tex;
            _icon.raycastTarget = false;
            _icon.color = tex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            HudRightRailStyle.Stretch(_icon, -2f);

            _ringOuter = HudRightRailStyle.AddImage(rt, "Ring", HudRightRailStyle.GlowRing, new Color(0.40f, 0.86f, 1f, 0.45f), sliced: false);
            HudRightRailStyle.Stretch(_ringOuter, -6f);
            _ringPulse = HudRightRailStyle.AddImage(rt, "PulseRing", HudRightRailStyle.GlowRing, new Color(1f, 0.82f, 0.40f, 0f), sliced: false);
            HudRightRailStyle.Stretch(_ringPulse, -6f);

            // Etiqueta nítida "AUTO" / "AUTO ON" acoplada na base do medalhão para leitura instantânea
            _statusPillBg = HudRightRailStyle.AddImage(rt, "AutoStatusPill", HudRightRailStyle.Chip, new Color(0.04f, 0.09f, 0.20f, 0.96f));
            HudRightRailStyle.Place(_statusPillBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(68f, 18f));
            _statusPillBg.raycastTarget = false;
            var pillOutline = _statusPillBg.gameObject.AddComponent<Outline>();
            pillOutline.effectColor = new Color(0.95f, 0.78f, 0.36f, 0.75f);
            pillOutline.effectDistance = new Vector2(1f, -1f);
            _statusPillText = HudRightRailStyle.AddText(_statusPillBg.transform, "AutoPillLabel", _font, "AUTO", 10, new Color(0.84f, 0.94f, 1f, 0.96f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_statusPillText, 1f);

            var btn = disc.gameObject.AddComponent<Button>();
            btn.targetGraphic = disc;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OnClick);
            var relay = disc.gameObject.AddComponent<HoverRelay>();
            relay.Owner = this;

            var tipBg = HudRightRailStyle.AddImage(rt, "Tooltip", HudRightRailStyle.Chip, new Color(0.05f, 0.09f, 0.18f, 0.97f));
            HudRightRailStyle.Place(tipBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(238f, 26f));
            _tooltipText = HudRightRailStyle.AddText(tipBg.transform, "Label", _font, "", 11, HudRightRailStyle.NeonCyan, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_tooltipText, 4f);
            _tooltip = tipBg.gameObject;
            _tooltip.SetActive(false);
            Refresh();
        }

        private void OnClick()
        {
            bool on = AutoAttackToggleState.Toggle();
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("auto_attack", on);
            if (_tooltipText != null) _tooltipText.text = TooltipLabel();
        }

        private string TooltipLabel()
        {
            return AutoAttackToggleState.Enabled
                ? PlanetDiscover.Core.LocalizationCatalog.T("ATAQUE AUTOMÁTICO: LIGADO [ESPAÇO]", "AUTO-ATTACK: ON [SPACE]", GameSettingsManager.CurrentLanguage)
                : PlanetDiscover.Core.LocalizationCatalog.T("ATAQUE AUTOMÁTICO: DESLIGADO [ESPAÇO]", "AUTO-ATTACK: OFF [SPACE]", GameSettingsManager.CurrentLanguage);
        }

        private void Update()
        {
            ApplyPlacement();
            Refresh();
        }

        private void Refresh()
        {
            bool on = AutoAttackToggleState.Enabled;
            float t = Time.unscaledTime;
            var rt = (RectTransform)transform;
            float targetScale = _hover ? 1.07f : (on ? 1.02f + 0.02f * Mathf.Sin(t * 4.5f) : 1.0f);
            rt.localScale = Vector3.Lerp(rt.localScale, Vector3.one * targetScale, Mathf.Clamp01(Time.unscaledDeltaTime * 14f));

            if (_ringOuter != null)
                _ringOuter.color = on ? new Color(1f, 0.82f, 0.36f, 0.96f) : new Color(0.40f, 0.86f, 1f, _hover ? 0.85f : 0.42f);
            if (_ringPulse != null)
            {
                if (on)
                {
                    float p = (t * 0.9f) % 1f;
                    _ringPulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.42f, p);
                    float a = (1f - p) * 0.78f;
                    _ringPulse.color = new Color(0.72f, 0.48f, 1f, a);
                }
                else
                {
                    _ringPulse.rectTransform.localScale = Vector3.one;
                    _ringPulse.color = new Color(1f, 0.82f, 0.40f, 0f);
                }
            }
            if (_glow != null)
                _glow.color = on ? new Color(0.62f, 0.40f, 1f, 0.42f + 0.28f * (0.5f + 0.5f * Mathf.Sin(t * 5f))) : (_hover ? new Color(0.32f, 0.84f, 1f, 0.22f) : new Color(0.62f, 0.36f, 1f, 0f));
            if (_icon != null && _icon.texture != null)
                _icon.color = on ? Color.white * (1.06f + 0.12f * Mathf.Sin(t * 5f)) : (_hover ? Color.white : new Color(0.88f, 0.92f, 0.98f, 0.96f));
            if (_statusPillBg != null)
                _statusPillBg.color = on ? new Color(0.18f, 0.10f, 0.36f, 0.98f) : new Color(0.04f, 0.09f, 0.20f, 0.94f);
            if (_statusPillText != null)
            {
                _statusPillText.text = on ? "AUTO ON" : "AUTO";
                _statusPillText.color = on ? new Color(1.00f, 0.88f, 0.46f, 1f) : new Color(0.76f, 0.90f, 1f, 0.92f);
            }
        }

        public void OnPointerEnter(PointerEventData e) => SetHover(true);
        public void OnPointerExit(PointerEventData e) => SetHover(false);

        private void SetHover(bool h)
        {
            _hover = h;
            if (_tooltip != null)
            {
                if (h && _tooltipText != null) _tooltipText.text = TooltipLabel();
                _tooltip.SetActive(h);
            }
        }

        private sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public AutoAttackToggleButton Owner;
            public void OnPointerEnter(PointerEventData e) { if (Owner != null) Owner.SetHover(true); }
            public void OnPointerExit(PointerEventData e) { if (Owner != null) Owner.SetHover(false); }
        }
    }
}
