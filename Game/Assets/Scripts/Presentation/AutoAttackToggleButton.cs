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
        public const float Size = 50f;

        private Image _ringOuter, _ringPulse, _glow;
        private RawImage _icon;
        private GameObject _tooltip;
        private Text _tooltipText;
        private Font _font;
        private bool _hover;

        /// <summary>Altura extra (px lógicos) reservada acima do dock: folga + botão + folga.</summary>
        public const float GapAboveDock = 12f;
        public const float ReservedHeight = GapAboveDock + Size + 10f;

        private CanvasGroup _group;

        public static AutoAttackToggleButton EnsureAbovePotionDock(Transform canvasRoot, Font font)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.Find(ButtonName);
            if (existing != null) return existing.GetComponent<AutoAttackToggleButton>();
            var go = new GameObject(ButtonName, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(canvasRoot, false);
            var b = go.AddComponent<AutoAttackToggleButton>();
            b._font = font;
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
            // centro da coluna de slots do dock (o dock encosta a RightMargin da borda direita)
            float cx = HudRightRailStyle.RightMargin + inset + HudRightRailStyle.DockWidth * 0.5f;
            rt.anchoredPosition = new Vector2(-cx + Size * 0.5f, HudRightRailStyle.DockBottom + HudRightRailStyle.DockHeight + GapAboveDock);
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
            var rt0 = (RectTransform)transform;
            rt0.sizeDelta = new Vector2(Size, Size);

            _glow = HudRightRailStyle.AddImage(rt, "ActiveGlow", HudRightRailStyle.GlowRing, new Color(0.62f, 0.36f, 1f, 0f), sliced: false);
            HudRightRailStyle.Stretch(_glow, -16f);

            var disc = HudRightRailStyle.AddImage(rt, "Disc", HudRightRailStyle.GlowDot, new Color(0.02f, 0.03f, 0.09f, 0.92f), sliced: false);
            HudRightRailStyle.Stretch(disc, 2f);
            disc.raycastTarget = true;

            var tex = Resources.Load<Texture2D>(IconResource);
            var iconGo = new GameObject("CosmicSwordIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(rt, false);
            _icon = iconGo.GetComponent<RawImage>();
            _icon.texture = tex;
            _icon.raycastTarget = false;
            _icon.color = tex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            HudRightRailStyle.Stretch(_icon, -3f);

            _ringOuter = HudRightRailStyle.AddImage(rt, "Ring", HudRightRailStyle.GlowRing, new Color(0.40f, 0.86f, 1f, 0.55f), sliced: false);
            HudRightRailStyle.Stretch(_ringOuter, -4f);
            _ringPulse = HudRightRailStyle.AddImage(rt, "PulseRing", HudRightRailStyle.GlowRing, new Color(1f, 0.82f, 0.40f, 0f), sliced: false);
            HudRightRailStyle.Stretch(_ringPulse, -4f);

            var btn = disc.gameObject.AddComponent<Button>();
            btn.targetGraphic = disc;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OnClick);
            var relay = disc.gameObject.AddComponent<HoverRelay>();
            relay.Owner = this;

            var tipBg = HudRightRailStyle.AddImage(rt, "Tooltip", HudRightRailStyle.Chip, new Color(0.95f, 0.98f, 1f, 0.96f));
            HudRightRailStyle.Place(tipBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(210f, 22f));
            _tooltipText = HudRightRailStyle.AddText(tipBg.transform, "Label", _font, "", 10, HudRightRailStyle.NeonCyan, TextAnchor.MiddleCenter);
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
                ? PlanetDiscover.Core.LocalizationCatalog.T("ATAQUE AUTOMÁTICO: LIGADO", "AUTO-ATTACK: ON", GameSettingsManager.CurrentLanguage)
                : PlanetDiscover.Core.LocalizationCatalog.T("ATAQUE AUTOMÁTICO: DESLIGADO", "AUTO-ATTACK: OFF", GameSettingsManager.CurrentLanguage);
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
            if (_ringOuter != null)
                _ringOuter.color = on ? new Color(1f, 0.80f, 0.36f, 0.95f) : new Color(0.40f, 0.86f, 1f, _hover ? 0.85f : 0.55f);
            if (_ringPulse != null)
            {
                if (on)
                {
                    float p = (t * 0.9f) % 1f;
                    _ringPulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.38f, p);
                    float a = (1f - p) * 0.75f;
                    _ringPulse.color = new Color(0.72f, 0.46f, 1f, a);
                }
                else
                {
                    _ringPulse.rectTransform.localScale = Vector3.one;
                    _ringPulse.color = new Color(1f, 0.82f, 0.40f, 0f);
                }
            }
            if (_glow != null)
                _glow.color = on ? new Color(0.62f, 0.36f, 1f, 0.35f + 0.25f * (0.5f + 0.5f * Mathf.Sin(t * 5f))) : new Color(0.62f, 0.36f, 1f, 0f);
            if (_icon != null && _icon.texture != null)
                _icon.color = on ? Color.white * (1.05f + 0.12f * Mathf.Sin(t * 5f)) : (_hover ? Color.white : new Color(0.86f, 0.90f, 0.98f, 0.95f));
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
