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
        public const float Size = 58f;
        public const float TopOffset = HudRightRailStyle.CameraToggleTop; // 72 px (ao lado esquerdo do minimapa, abaixo do BeamToShip)
        public const float RightOffsetBesideMinimap = HudRightRailStyle.CameraToggleRightOffset; // 366 px

        private static Sprite _cachedCameraSprite;
        private static Sprite _cachedReticleSprite;
        private static Sprite _cachedGlintSprite;

        private CanvasGroup _group;
        private Image _ringOuter, _glow, _pillBg, _iconImg, _reticleImg, _glintImg;
        private Text _pillText, _tooltipText;
        private GameObject _tooltip;
        private Font _font;
        private bool _hover;
        private float _clickPulse;
        private KharDunHudMinimap _cachedMinimap;
        private float _minimapCheckTimer;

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
            Transform minimapTr = transform.parent != null ? transform.parent.Find(KharDunHudMinimap.RootName) : null;
            _cachedMinimap = minimapTr != null ? minimapTr.GetComponent<KharDunHudMinimap>() : null;
            if (minimapTr != null)
            {
                rt.anchoredPosition = new Vector2(-(RightOffsetBesideMinimap + inset), -TopOffset);
            }
            else
            {
                // Cenas sem minimapa (ex.: Nave-Mãe): ancora ao lado esquerdo do cabeçalho largo das Crônicas de ANU
                float wideRightOffset = 12f + HudQuestTrackerCard.DefaultWidth + 14f;
                rt.anchoredPosition = new Vector2(-(wideRightOffset + inset), -(HudQuestTrackerCard.TopOffset + 8f));
            }
            ApplyVisibility(inset);
        }

        private bool ShouldSuppressVisibility(float inset)
        {
            if (HudRightRailStyle.YieldsToSidebar(inset)) return true;
            if (MenuOpenState.IsAnyFullMenuOpen || MenuOpenState.BigMapOpen) return true;
            if (_cachedMinimap != null)
            {
                var mode = _cachedMinimap.Mode;
                if (mode == KharDunMinimapMode.Hidden || mode == KharDunMinimapMode.Expanded)
                    return true;
            }
            return false;
        }

        private void ApplyVisibility(float inset)
        {
            if (_group == null) return;
            bool hide = ShouldSuppressVisibility(inset);
            _group.alpha = hide ? 0f : 1f;
            _group.blocksRaycasts = !hide;
            _group.interactable = !hide;
            if (hide)
            {
                _hover = false;
                if (_tooltip != null && _tooltip.activeSelf)
                    _tooltip.SetActive(false);
            }
        }

        private static Sprite ResolveCameraIconSprite()
        {
            if (_cachedCameraSprite != null) return _cachedCameraSprite;
            var sp = Resources.Load<Sprite>(IconResource);
            if (sp != null)
            {
                _cachedCameraSprite = sp;
                return sp;
            }
            var tex = Resources.Load<Texture2D>(IconResource);
            if (tex != null)
            {
                _cachedCameraSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                return _cachedCameraSprite;
            }
            _cachedCameraSprite = BuildProceduralFallbackCameraSprite();
            return _cachedCameraSprite;
        }

        private static Sprite GetReticleRingSprite()
        {
            if (_cachedReticleSprite != null) return _cachedReticleSprite;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (S - 1) * 0.5f;
            var cols = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;
                    // 4 arcos ópticos segmentados + 4 marquinhas cardeais (retícula holográfica AAA)
                    float mod90 = ang % 90f;
                    bool inArc = mod90 >= 14f && mod90 <= 74f;
                    bool inTick = mod90 < 4.5f || mod90 > 85.5f;
                    float ringA = Mathf.Exp(-Mathf.Pow((r - 0.87f) / 0.042f, 2f)) * (inArc ? 1f : 0.16f);
                    float tickA = (inTick && r >= 0.78f && r <= 0.96f) ? 0.95f : 0f;
                    float outerHalo = Mathf.Exp(-Mathf.Pow((r - 0.87f) / 0.11f, 2f)) * (inArc ? 0.28f : 0.05f);
                    float a = Mathf.Clamp01(Mathf.Max(ringA, tickA) + outerHalo);
                    cols[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(false, true);
            _cachedReticleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return _cachedReticleSprite;
        }

        private static Sprite GetLensGlintSprite()
        {
            if (_cachedGlintSprite != null) return _cachedGlintSprite;
            const int S = 96;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (S - 1) * 0.5f;
            var cols = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;
                    // Crescente especular suave percorrendo a lente
                    float arcDist = Mathf.Abs(Mathf.DeltaAngle(ang, 48f));
                    float arcMask = Mathf.Clamp01(1f - arcDist / 42f);
                    float radial = Mathf.Exp(-Mathf.Pow((r - 0.36f) / 0.10f, 2f));
                    float sparkle = Mathf.Exp(-((dx - 0.20f) * (dx - 0.20f) + (dy - 0.20f) * (dy - 0.20f)) / 0.018f);
                    float a = Mathf.Clamp01(arcMask * radial * 0.85f + sparkle * 0.72f);
                    cols[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(false, true);
            _cachedGlintSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return _cachedGlintSprite;
        }

        private static Sprite BuildProceduralFallbackCameraSprite()
        {
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (S - 1) * 0.5f;
            var cols = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (r <= 0.94f)
                    {
                        float rim = r > 0.82f ? 1f : 0f;
                        c = rim > 0.5f ? new Color(0.78f, 0.64f, 0.32f, 1f) : new Color(0.06f, 0.10f, 0.16f, 0.96f);
                        bool body = Mathf.Abs(nx) <= 0.56f && ny >= -0.34f && ny <= 0.28f;
                        bool prism = Mathf.Abs(nx) <= 0.24f && ny >= 0.24f && ny <= 0.44f;
                        if (body || prism) c = new Color(0.16f, 0.22f, 0.30f, 1f);
                        float lr = Mathf.Sqrt(nx * nx + (ny + 0.02f) * (ny + 0.02f));
                        if (lr <= 0.27f) c = new Color(0.84f, 0.70f, 0.34f, 1f);
                        if (lr <= 0.21f) c = Color.Lerp(new Color(0.08f, 0.45f, 0.62f, 1f), new Color(0.45f, 0.96f, 1f, 1f), 1f - lr / 0.21f);
                    }
                    cols[y * S + x] = c;
                }
            }
            tex.SetPixels(cols);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        private void Build()
        {
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(Size, Size);

            // Halo externo respirando conforme o modo (Ciano AUTO / Ouro LIVRE)
            _glow = HudRightRailStyle.AddImage(rt, "CamGlow", HudRightRailStyle.GlowDot, new Color(0.20f, 0.88f, 1f, 0.26f), sliced: false);
            HudRightRailStyle.Stretch(_glow, -13f);

            // Disco circular de clique (obsidiana translúcida, zero cantos quadrados)
            var disc = HudRightRailStyle.AddImage(rt, "CamDisc", HudRightRailStyle.GlowDot, new Color(0.025f, 0.052f, 0.115f, 0.92f), sliced: false);
            HudRightRailStyle.Stretch(disc, 2f);
            disc.raycastTarget = true;

            // Retícula holográfica rotativa ao redor do medalhão da câmera
            _reticleImg = HudRightRailStyle.AddImage(rt, "CamHoloreticle", GetReticleRingSprite(), new Color(0.32f, 0.94f, 1f, 0.85f), sliced: false);
            _reticleImg.raycastTarget = false;
            HudRightRailStyle.Stretch(_reticleImg, -7f);

            // Ícone AAA da câmera cósmica (Sprite RGBA com alpha real — nunca quadrado branco!)
            _iconImg = HudRightRailStyle.AddImage(rt, "CamLensIcon", ResolveCameraIconSprite(), Color.white, sliced: false);
            _iconImg.preserveAspect = true;
            _iconImg.raycastTarget = false;
            HudRightRailStyle.Stretch(_iconImg, 1f);

            // Reflexo óptico animado girando suavemente na lente da câmera
            _glintImg = HudRightRailStyle.AddImage(rt, "CamLensGlint", GetLensGlintSprite(), new Color(0.65f, 0.98f, 1f, 0.52f), sliced: false);
            _glintImg.raycastTarget = false;
            HudRightRailStyle.Stretch(_glintImg, 6f);

            _ringOuter = HudRightRailStyle.AddImage(rt, "CamRing", HudRightRailStyle.GlowRing, new Color(0.38f, 0.88f, 1f, 0.65f), sliced: false);
            _ringOuter.raycastTarget = false;
            HudRightRailStyle.Stretch(_ringOuter, -3f);

            _pillBg = HudRightRailStyle.AddImage(rt, "CamModePill", HudRightRailStyle.Chip, new Color(0.04f, 0.09f, 0.20f, 0.96f));
            HudRightRailStyle.Place(_pillBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(68f, 16f));
            _pillBg.raycastTarget = false;
            var pillOl = _pillBg.gameObject.AddComponent<Outline>();
            pillOl.effectColor = new Color(0.95f, 0.80f, 0.38f, 0.78f);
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
            HudRightRailStyle.Place(tipBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(284f, 36f));
            _tooltipText = HudRightRailStyle.AddText(tipBg.transform, "TipLbl", _font, "", 10, HudRightRailStyle.NeonCyan, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_tooltipText, 4f);
            _tooltip = tipBg.gameObject;
            _tooltip.SetActive(false);

            Refresh();
        }

        private void OnClick()
        {
            var next = GameSettingsManager.ToggleCameraFollowMode();
            _clickPulse = 1f;
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("camera_mode", next == CameraFollowMode.FluidAutoFollow);
            Refresh();
            if (_tooltipText != null) _tooltipText.text = TooltipLabel();
        }

        private static string TooltipLabel()
        {
            bool auto = GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow;
            return auto
                ? "Câmera Inteligente Automática: ATIVA (clique → Câmera Livre)"
                : "Câmera Livre 360° Inteligente: ATIVA (clique → Automática)";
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
            Color accent = auto ? new Color(0.30f, 0.94f, 1.00f, 1f) : new Color(0.98f, 0.80f, 0.34f, 1f);
            if (_ringOuter != null)
                _ringOuter.color = new Color(accent.r, accent.g, accent.b, auto ? 0.88f : 0.78f);
            if (_reticleImg != null)
                _reticleImg.color = new Color(accent.r, accent.g, accent.b, auto ? 0.86f : 0.72f);
            if (_iconImg != null)
            {
                if (_iconImg.sprite == null) _iconImg.sprite = ResolveCameraIconSprite();
                _iconImg.color = auto ? Color.white : new Color(0.96f, 0.94f, 0.88f, 0.98f);
            }
            if (_pillBg != null)
                _pillBg.color = auto ? new Color(0.05f, 0.24f, 0.36f, 0.96f) : new Color(0.18f, 0.13f, 0.05f, 0.96f);
            if (_pillText != null)
            {
                _pillText.text = auto ? "CAM AUTO" : "CAM LIVRE";
                _pillText.color = auto ? new Color(0.84f, 0.99f, 1f, 1f) : new Color(1.00f, 0.88f, 0.56f, 1f);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_cachedMinimap == null && transform.parent != null)
            {
                _minimapCheckTimer -= dt;
                if (_minimapCheckTimer <= 0f)
                {
                    _minimapCheckTimer = 1.0f;
                    Transform minimapTr = transform.parent.Find(KharDunHudMinimap.RootName);
                    if (minimapTr != null)
                        _cachedMinimap = minimapTr.GetComponent<KharDunHudMinimap>();
                }
            }
            ApplyVisibility(HudSafeArea.RightInset);
            if (_group != null && _group.alpha <= 0.01f) return;
            float t = Time.unscaledTime;
            bool auto = GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow;

            if (_clickPulse > 0f)
                _clickPulse = Mathf.Max(0f, _clickPulse - dt * 3.8f);

            float targetScale = (_hover ? 1.10f : 1.0f) + _clickPulse * 0.14f;
            transform.localScale = Vector3.Lerp(transform.localScale, new Vector3(targetScale, targetScale, 1f), Mathf.Clamp01(dt * 15f));

            Color accent = auto ? new Color(0.24f, 0.92f, 1.00f, 1f) : new Color(0.98f, 0.78f, 0.30f, 1f);
            float breath = 0.5f + 0.5f * Mathf.Sin(t * (auto ? 3.2f : 2.1f));

            if (_glow != null)
            {
                float a = Mathf.Lerp(auto ? 0.16f : 0.10f, auto ? 0.36f : 0.24f, breath) + (_hover ? 0.22f : 0f) + _clickPulse * 0.35f;
                _glow.color = new Color(accent.r, accent.g, accent.b, Mathf.Clamp01(a));
            }

            if (_reticleImg != null)
            {
                float rotSpeed = (_hover ? 58f : (auto ? 26f : 14f)) + _clickPulse * 140f;
                _reticleImg.rectTransform.Rotate(0f, 0f, -rotSpeed * dt);
                float ra = Mathf.Lerp(0.62f, 0.96f, breath) + (_hover ? 0.12f : 0f);
                _reticleImg.color = new Color(accent.r, accent.g, accent.b, Mathf.Clamp01(ra));
            }

            if (_glintImg != null)
            {
                float glintRot = (_hover ? 72f : 32f) * dt;
                _glintImg.rectTransform.Rotate(0f, 0f, glintRot);
                float ga = Mathf.Lerp(0.28f, 0.68f, 0.5f + 0.5f * Mathf.Sin(t * 4.4f)) + (_hover ? 0.18f : 0f) + _clickPulse * 0.30f;
                _glintImg.color = new Color(
                    Mathf.Lerp(accent.r, 1f, 0.55f),
                    Mathf.Lerp(accent.g, 1f, 0.55f),
                    Mathf.Lerp(accent.b, 1f, 0.55f),
                    Mathf.Clamp01(ga));
            }
        }

        public void OnPointerEnter(PointerEventData _)
        {
            if (_group != null && _group.alpha <= 0.01f) return;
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
