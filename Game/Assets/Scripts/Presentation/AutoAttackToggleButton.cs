using System;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Botão redondo da ESPADA CÓSMICA ao lado esquerdo do minimapa (t812u). Clique liga/desliga o modo
    /// ATAQUE AUTOMÁTICO (<see cref="AutoAttackToggleState"/>). Ligado: anel dourado/violeta pulsante + brilho.
    /// Fica logo abaixo do botão de teletransporte à Nave-Mãe; existe em toda cena que monta o minimapa do trilho
    /// direito (Khar-Dûn, Cidade do Koor, Vael-Mora, Sonhos).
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

        public static AutoAttackToggleButton Ensure(RectTransform minimapRoot, Font font)
        {
            if (minimapRoot == null) return null;
            var existing = minimapRoot.Find(ButtonName);
            if (existing != null) return existing.GetComponent<AutoAttackToggleButton>();
            var go = new GameObject(ButtonName, typeof(RectTransform));
            go.transform.SetParent(minimapRoot, false);
            var b = go.AddComponent<AutoAttackToggleButton>();
            b._font = font;
            b.Build();
            return b;
        }

        private void Build()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-HudRightRailStyle.BeamButtonGap, -2f - HudRightRailStyle.BeamButtonSize - 10f);
            rt.sizeDelta = new Vector2(Size, Size);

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
            HudRightRailStyle.Place(tipBg, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(210f, 22f));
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
