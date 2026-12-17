using System;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Botão clicável de alternância de Câmera no trilho direito do HUD — posicionado ao lado esquerdo do minimapa
    /// (logo abaixo do botão Star Trek de retorno à Nave-Mãe, ou ao lado do cabeçalho de Crônicas na Nave-Mãe),
    /// deixando o espaço abaixo do minimapa 100% livre para o Rastreador Cósmico AAA de Missões:
    /// - Modo 1 (<see cref="CameraFollowMode.FluidAutoFollow"/>): Câmera Fluida Automática (enquadramento cinematográfico
    ///   e rotação suave acompanhando o personagem);
    /// - Modo 2 (<see cref="CameraFollowMode.FreeManual"/>): Câmera Livre 360° (o jogador gira manualmente).
    /// Ao clicar, alterna instantaneamente e persiste em <see cref="GameSettingsManager"/>.
    /// </summary>
    public sealed class HudCameraModeToggleButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public const string ButtonName = "HudCameraModeToggleButton";
        public const string IconResource = "Textures/UI/Hud/icon_camera_mode_cosmic";
        public const float Size = 54f;
        public const float TopOffset = HudRightRailStyle.CameraToggleTop; // 72 px (ao lado esquerdo do minimapa, abaixo do BeamToShip)
        public const float RightOffsetBesideMinimap = HudRightRailStyle.CameraToggleRightOffset; // 366 px

        private CanvasGroup _group;
        private Image _ringOuter, _glow, _pillBg;
        private RawImage _icon;
        private Text _pillText, _tooltipText;
        private GameObject _tooltip;
        private Font _font;
        private bool _hover;

        public static HudCameraModeToggleButton EnsureBesideMinimap(Transform canvasRoot, Font font) =>
            EnsureBelowLootTab(canvasRoot, font);

        public static HudCameraModeToggleButton EnsureBelowLootTab(Transform canvasRoot, Font font)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.Find(ButtonName);
            if (existing != null)
            {
                var found = existing.GetComponent<HudCameraModeToggleButton>();
                found?.ApplyPlacement();
                return found;
            }
            var go = new GameObject(ButtonName, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(canvasRoot, false);
            var b = go.AddComponent<HudCameraModeToggleButton>();
            b._font = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont ?? font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            b._group = go.GetComponent<CanvasGroup>();
            b.Build();
            b.ApplyPlacement();
            return b;
        }

        public void RefreshPlacement() => ApplyPlacement();

        private void Start()
        {
            ApplyPlacement();
        }

        private void ApplyPlacement()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            float inset = HudSafeArea.RightInset;
            bool hasMinimap = transform.parent != null && transform.parent.Find(KharDunHudMinimap.RootName) != null;
            if (hasMinimap)
            {
                rt.anchoredPosition = new Vector2(-(RightOffsetBesideMinimap + inset), -TopOffset);
            }
            else
            {
                // Cenas sem minimapa (ex.: Nave-Mãe): ancora ao lado esquerdo do cabeçalho largo das Crônicas de ANU
                float wideRightOffset = 12f + HudQuestTrackerCard.DefaultWidth + 14f;
                rt.anchoredPosition = new Vector2(-(wideRightOffset + inset), -(HudQuestTrackerCard.TopOffset + 8f));
            }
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

            _glow = HudRightRailStyle.AddImage(rt, "CamGlow", HudRightRailStyle.GlowRing, new Color(0.24f, 0.88f, 1f, 0f), sliced: false);
            HudRightRailStyle.Stretch(_glow, -12f);

            var disc = HudRightRailStyle.AddImage(rt, "CamDisc", HudRightRailStyle.GlowDot, new Color(0.025f, 0.052f, 0.115f, 0.92f), sliced: false);
            HudRightRailStyle.Stretch(disc, 1f);
            disc.raycastTarget = true;

            var tex = Resources.Load<Texture2D>(IconResource);
            var iconGo = new GameObject("CamLensIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(rt, false);
            _icon = iconGo.GetComponent<RawImage>();
            _icon.texture = tex;
            _icon.raycastTarget = false;
            _icon.color = tex != null ? Color.white : new Color(0.6f, 0.92f, 1f, 0.85f);
            HudRightRailStyle.Stretch(_icon, -1f);

            _ringOuter = HudRightRailStyle.AddImage(rt, "CamRing", HudRightRailStyle.GlowRing, new Color(0.38f, 0.88f, 1f, 0.55f), sliced: false);
            HudRightRailStyle.Stretch(_ringOuter, -5f);

            _pillBg = HudRightRailStyle.AddImage(rt, "CamModePill", HudRightRailStyle.Chip, new Color(0.04f, 0.09f, 0.20f, 0.96f));
            HudRightRailStyle.Place(_pillBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(66f, 16f));
            _pillBg.raycastTarget = false;
            var pillOl = _pillBg.gameObject.AddComponent<Outline>();
            pillOl.effectColor = new Color(0.95f, 0.80f, 0.38f, 0.72f);
            pillOl.effectDistance = new Vector2(1f, -1f);
            _pillText = HudRightRailStyle.AddText(_pillBg.transform, "CamPillLbl", _font, "CAM AUTO", 9, new Color(0.86f, 0.98f, 1f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_pillText, 1f);

            var btn = disc.gameObject.AddComponent<Button>();
            btn.targetGraphic = disc;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OnClick);
            var relay = disc.gameObject.AddComponent<HoverRelay>();
            relay.Owner = this;

            var tipBg = HudRightRailStyle.AddImage(rt, "CamTooltip", HudRightRailStyle.Chip, new Color(0.04f, 0.08f, 0.18f, 0.97f));
            HudRightRailStyle.Place(tipBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(268f, 34f));
            _tooltipText = HudRightRailStyle.AddText(tipBg.transform, "TipLbl", _font, "", 10, HudRightRailStyle.NeonCyan, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_tooltipText, 4f);
            _tooltip = tipBg.gameObject;
            _tooltip.SetActive(false);

            Refresh();
        }

        private void OnClick()
        {
            var next = GameSettingsManager.ToggleCameraFollowMode();
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("camera_mode", next == CameraFollowMode.FluidAutoFollow);
            Refresh();
            if (_tooltipText != null) _tooltipText.text = TooltipLabel();
        }

        private static string TooltipLabel()
        {
            bool auto = GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow;
            return auto
                ? "Câmera Fluida Automática: ATIVA (clique → Câmera Livre)"
                : "Câmera Livre 360°: ATIVA (clique → Câmera Fluida Automática)";
        }

        private void OnEnable()
        {
            GameSettingsManager.EnsureLoaded();
            GameSettingsManager.OnCameraFollowModeChanged -= HandleModeChanged;
            GameSettingsManager.OnCameraFollowModeChanged += HandleModeChanged;
            HudSafeArea.Changed -= ApplyPlacement;
            HudSafeArea.Changed += ApplyPlacement;
            ApplyPlacement();
            Refresh();
        }

        private void OnDisable()
        {
            GameSettingsManager.OnCameraFollowModeChanged -= HandleModeChanged;
            HudSafeArea.Changed -= ApplyPlacement;
        }

        private void HandleModeChanged(CameraFollowMode _) => Refresh();

        private void Refresh()
        {
            bool auto = GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow;
            if (_ringOuter != null)
                _ringOuter.color = auto ? new Color(0.32f, 0.94f, 1.00f, 0.92f) : new Color(0.95f, 0.78f, 0.36f, 0.72f);
            if (_icon != null)
                _icon.color = auto ? Color.white : new Color(0.86f, 0.90f, 0.98f, 0.92f);
            if (_pillBg != null)
                _pillBg.color = auto ? new Color(0.05f, 0.24f, 0.36f, 0.96f) : new Color(0.16f, 0.12f, 0.05f, 0.96f);
            if (_pillText != null)
            {
                _pillText.text = auto ? "CAM AUTO" : "CAM LIVRE";
                _pillText.color = auto ? new Color(0.84f, 0.99f, 1f, 1f) : new Color(1.00f, 0.88f, 0.56f, 1f);
            }
        }

        private void Update()
        {
            if (_group != null && _group.alpha <= 0.01f) return;
            bool auto = GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow;
            float targetScale = _hover ? 1.08f : 1.0f;
            transform.localScale = Vector3.Lerp(transform.localScale, new Vector3(targetScale, targetScale, 1f), Mathf.Clamp01(Time.unscaledDeltaTime * 14f));
            if (_glow != null)
            {
                float pulse = auto ? (0.28f + 0.16f * Mathf.Sin(Time.unscaledTime * 3.2f)) : 0f;
                _glow.color = new Color(0.24f, 0.90f, 1.00f, _hover ? Mathf.Max(pulse, 0.45f) : pulse);
            }
        }

        public void OnPointerEnter(PointerEventData _)
        {
            _hover = true;
            if (_tooltipText != null) _tooltipText.text = TooltipLabel();
            if (_tooltip != null) _tooltip.SetActive(true);
        }

        public void OnPointerExit(PointerEventData _)
        {
            _hover = false;
            if (_tooltip != null) _tooltip.SetActive(false);
        }

        private sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public HudCameraModeToggleButton Owner;
            public void OnPointerEnter(PointerEventData e) => Owner?.OnPointerEnter(e);
            public void OnPointerExit(PointerEventData e) => Owner?.OnPointerExit(e);
        }
    }
}
