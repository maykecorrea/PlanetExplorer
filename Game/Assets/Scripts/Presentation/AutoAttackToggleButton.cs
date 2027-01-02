using System;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Botão AAA do Medalhão da ESPADA CÓSMICA de Ataque Automático no trilho direito do HUD
    /// (acima do dock de atalhos de poção <see cref="HudSideItemsDock"/>, em todas as cenas do jogo).
    /// - <b>OFF</b>: medalhão cósmico Anunnaki esculpido + espada lendária de prata-estelar e ouro em repouso
    ///   (zero círculo vazio!) + pílula traduzida no idioma ativo.
    /// - <b>ON</b>: a espada entra em combustão viva com <b>Fogo Tricolor Cósmico AAA</b> em 60 FPS:
    ///   Dourado Solar (<c>#FFD54A</c>/<c>#FFAE22</c> no núcleo da lâmina), Rosa/Magenta Cósmico
    ///   (<c>#FF44B4</c>/<c>#E034FF</c> nas línguas intermediárias) e Azul/Ciano Elétrico
    ///   (<c>#2ED4FF</c>/<c>#4A7CFF</c> nas pontas incandescentes e aura etérea), combinando o shader
    ///   <c>UI/AutoAttackTricolorFlame</c>, anéis rúnicos astrolábio contra-rotativos, 28 faíscas/brasas
    ///   tricolores animadas sem alocação GC e pílula pulsante traduzida ao vivo nos 7 idiomas oficiais
    ///   (<see cref="AutoAttackLocalizationCatalog"/>).
    /// </summary>
    public sealed class AutoAttackToggleButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public const string ButtonName = "AutoAttackToggleButton";
        public const string IconResource = "Textures/UI/Hud/icon_auto_attack_sword_aaa";
        public const string MedallionFrameResource = "Textures/UI/Hud/frame_auto_attack_medallion_aaa";
        public const string LegacyIconResource = "Textures/UI/Hud/icon_auto_attack_cosmic";
        public const string FlameShaderResource = "Shaders/UI/UI_AutoAttackTricolorFlame";
        public const string FlameShaderName = "UI/AutoAttackTricolorFlame";

        public const float Size = 74f;
        /// <summary>Altura extra (px lógicos) reservada acima do dock: folga + medalhão 74px + pílula + folga.</summary>
        public const float GapAboveDock = 14f;
        public const float ReservedHeight = GapAboveDock + Size + 20f;

        /// <summary>Quantidade de faíscas/brasas tricolores (Dourado + Rosa + Azul) animadas em 60 FPS.</summary>
        public const int EmberCount = 28;

        // Paleta oficial AAA do Fogo Tricolor Cósmico
        public static readonly Color FlameGoldCore = new Color(1.000f, 0.835f, 0.290f, 1f);      // #FFD54A
        public static readonly Color FlameGoldAmber = new Color(1.000f, 0.682f, 0.133f, 1f);     // #FFAE22
        public static readonly Color FlamePinkCosmic = new Color(1.000f, 0.267f, 0.706f, 1f);    // #FF44B4
        public static readonly Color FlameMagentaArcane = new Color(0.878f, 0.204f, 1.000f, 1f); // #E034FF
        public static readonly Color FlameBlueElectric = new Color(0.180f, 0.831f, 1.000f, 1f);  // #2ED4FF
        public static readonly Color FlameBlueSapphire = new Color(0.290f, 0.486f, 1.000f, 1f);  // #4A7CFF

        private const float FlameQuadOverhangPx = 22f;
        private const float ShaderPadValue = 0.22f;

        private static readonly int IdAnimTime = Shader.PropertyToID("_AnimTime");
        private static readonly int IdFlameIntensity = Shader.PropertyToID("_FlameIntensity");
        private static readonly int IdIgniteBurst = Shader.PropertyToID("_IgniteBurst");
        private static readonly int IdHover = Shader.PropertyToID("_Hover");
        private static readonly int IdPad = Shader.PropertyToID("_Pad");

        private static Sprite _cachedRunicRingSprite;
        private static Sprite _cachedEmberSparkSprite;
        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;

        private struct EmberSlot
        {
            public Image Graphic;
            public RectTransform Rect;
            public float Phase;
            public float Speed;
            public float StartAlong;
            public float LateralOffset;
            public float DriftFreq;
            public float DriftAmp;
            public float RiseHeight;
            public int ColorBand; // 0 = Dourado, 1 = Rosa/Magenta, 2 = Azul/Ciano
        }

        private CanvasGroup _group;
        private Image _auraBlue, _auraPink, _auraGold;
        private Image _runicRingOuter, _runicRingInner;
        private Image _ringOuter, _ringPulse;
        private RawImage _medallionFrame, _swordIcon;
        private Material _flameMaterial;
        private Image _pillGlow, _statusPillBg;
        private Outline _pillOutline;
        private RectTransform _statusPillRect, _tooltipRect;
        private GameObject _tooltip;
        private Text _tooltipText, _statusPillText;
        private Font _latinFont;
        private EmberSlot[] _embers;

        private bool _hover;
        private bool _wasEnabled;
        private float _flameIntensity;
        private float _igniteBurst;
        private float _animTime;
        private GameLanguage _appliedLanguage = (GameLanguage)(-1);
        private bool _appliedEnabledForTooltip;
        private bool _built;
        private Transform _canvasRoot;

        // ===== Introspecção pública para QA / Testes EditMode =====
        public bool IsDockedInActionBar { get; private set; }
        public RawImage SwordIcon => _swordIcon;
        public RawImage MedallionFrame => _medallionFrame;
        public Text StatusPillText => _statusPillText;
        public Text TooltipText => _tooltipText;
        public Material FlameMaterial => _flameMaterial;
        public RectTransform RunicRingRect => _runicRingOuter != null ? _runicRingOuter.rectTransform : null;
        public bool HasSwordTexture => _swordIcon != null && _swordIcon.texture != null;
        public bool HasMedallionTexture => _medallionFrame != null && _medallionFrame.texture != null;
        public bool HasFlameShader => _flameMaterial != null && _flameMaterial.shader != null;
        public float FlameIntensity => _flameIntensity;
        public float IgniteBurst => _igniteBurst;
        public int ActiveEmberCount => _embers != null ? _embers.Length : 0;
        public GameLanguage AppliedLanguage => _appliedLanguage;

        public static AutoAttackToggleButton EnsureAbovePotionDock(Transform canvasRoot, Font font)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.GetComponentInChildren<AutoAttackToggleButton>(true);
            if (existing != null)
            {
                existing._canvasRoot = canvasRoot;
                existing.ApplyPlacement();
                return existing;
            }
            var go = new GameObject(ButtonName, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(canvasRoot, false);
            var b = go.AddComponent<AutoAttackToggleButton>();
            b._canvasRoot = canvasRoot;
            b._latinFont = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont
                ?? font
                ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            b._group = go.GetComponent<CanvasGroup>();
            b.Build();
            b.ApplyPlacement();
            return b;
        }

        private void OnEnable()
        {
            GameSettingsManager.EnsureLoaded();
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            AutoAttackToggleState.Changed -= HandleAutoAttackChanged;
            AutoAttackToggleState.Changed += HandleAutoAttackChanged;
            HudSafeArea.Changed -= ApplyPlacement;
            HudSafeArea.Changed += ApplyPlacement;
            Canvas.willRenderCanvases -= EnforceLocalizedLabelsBeforeRender;
            Canvas.willRenderCanvases += EnforceLocalizedLabelsBeforeRender;

            if (_built)
            {
                ApplyPlacement();
                SyncLocalization(force: true);
                Refresh(Time.unscaledTime, 0f);
            }
        }

        private void OnDisable()
        {
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            AutoAttackToggleState.Changed -= HandleAutoAttackChanged;
            HudSafeArea.Changed -= ApplyPlacement;
            Canvas.willRenderCanvases -= EnforceLocalizedLabelsBeforeRender;
        }

        private void OnDestroy()
        {
            if (_flameMaterial != null)
            {
                if (Application.isPlaying) Destroy(_flameMaterial);
                else DestroyImmediate(_flameMaterial);
                _flameMaterial = null;
            }
        }

        private void HandleSettingsChanged()
        {
            SyncLocalization(force: true);
        }

        private void HandleAutoAttackChanged(bool enabled)
        {
            if (enabled)
                _igniteBurst = 1f;
            SyncLocalization(force: true);
        }

        private void EnforceLocalizedLabelsBeforeRender()
        {
            if (!_built) return;
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            string expectedPill = AutoAttackLocalizationCatalog.GetButtonLabel(lang);
            if (_statusPillText != null && !string.Equals(_statusPillText.text, expectedPill, StringComparison.Ordinal))
                _statusPillText.text = expectedPill;

            if (_tooltip != null && _tooltip.activeSelf && _tooltipText != null)
            {
                string expectedTip = AutoAttackLocalizationCatalog.GetTooltip(lang, AutoAttackToggleState.Enabled);
                if (!string.Equals(_tooltipText.text, expectedTip, StringComparison.Ordinal))
                    _tooltipText.text = expectedTip;
            }
        }

        private CompactSceneVitalsAndClassBarHud FindCompactHudOnCanvas()
        {
            Transform scope = _canvasRoot;
            if (scope == null)
            {
                var canvas = GetComponentInParent<Canvas>();
                scope = canvas != null ? canvas.transform : transform.parent;
            }
            if (scope == null) return null;
            return scope.GetComponent<CompactSceneVitalsAndClassBarHud>()
                ?? scope.GetComponentInChildren<CompactSceneVitalsAndClassBarHud>(true)
                ?? scope.GetComponentInParent<CompactSceneVitalsAndClassBarHud>();
        }

        private void ApplyPlacement()
        {
            var rt = (RectTransform)transform;
            var compactHud = FindCompactHudOnCanvas();
            if (compactHud != null && compactHud.UnifiedPotionHost != null)
            {
                IsDockedInActionBar = true;
                if (compactHud.LeftMedallionHost != null)
                {
                    if (transform.parent != compactHud.LeftMedallionHost)
                        transform.SetParent(compactHud.LeftMedallionHost, false);
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = Vector2.zero;
                    if (_tooltipRect != null)
                    {
                        _tooltipRect.anchorMin = _tooltipRect.anchorMax = new Vector2(0.5f, 1f);
                        _tooltipRect.pivot = new Vector2(0.5f, 0f);
                        _tooltipRect.anchoredPosition = new Vector2(0f, 125f);
                        EnsureTooltipSortingOrder(docked: true);
                    }
                    if (_group != null)
                    {
                        _group.alpha = 1f;
                        _group.blocksRaycasts = true;
                        _group.interactable = true;
                    }
                }
                else if (_group != null)
                {
                    // Zona segura sem barra de combate (ex.: Nave-Mãe): oculta o medalhão de Auto-Ataque sem deixá-lo solto à direita
                    _group.alpha = 0f;
                    _group.blocksRaycasts = false;
                    _group.interactable = false;
                }
                return;
            }

            IsDockedInActionBar = false;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            float inset = HudSafeArea.RightInset;
            // Centro da coluna de slots do dock (compatível 1:1 com HudRightRailStyle.AutoAttackRect)
            float cx = HudRightRailStyle.RightMargin + inset + Mathf.Max(HudRightRailStyle.DockWidth, Size) * 0.5f;
            rt.anchoredPosition = new Vector2(-cx + Size * 0.5f, HudRightRailStyle.DockBottom + HudRightRailStyle.DockHeight + GapAboveDock + 6f);
            if (_tooltipRect != null)
            {
                _tooltipRect.anchorMin = _tooltipRect.anchorMax = new Vector2(0f, 0.5f);
                _tooltipRect.pivot = new Vector2(1f, 0.5f);
                _tooltipRect.anchoredPosition = new Vector2(-12f, 0f);
                EnsureTooltipSortingOrder(docked: false);
            }
            if (_group != null)
            {
                bool yield = HudRightRailStyle.YieldsToSidebar(inset);
                _group.alpha = yield ? 0f : 1f;
                _group.blocksRaycasts = !yield;
                _group.interactable = !yield;
            }
        }

        private Canvas _tooltipCanvas;

        private void EnsureTooltipSortingOrder(bool docked)
        {
            if (_tooltip == null) return;
            if (!docked)
            {
                if (_tooltipCanvas != null && _tooltipCanvas.overrideSorting)
                    _tooltipCanvas.overrideSorting = false;
                return;
            }
            if (_tooltipCanvas == null)
                _tooltipCanvas = _tooltip.GetComponent<Canvas>();
            if (_tooltipCanvas == null)
                _tooltipCanvas = _tooltip.AddComponent<Canvas>();

            int baseOrder = 110;
            var parentCanvas = _canvasRoot != null
                ? _canvasRoot.GetComponentInParent<Canvas>()
                : (transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null);
            if (parentCanvas != null)
                baseOrder = parentCanvas.sortingOrder;

            _tooltipCanvas.overrideSorting = true;
            _tooltipCanvas.sortingOrder = baseOrder + 25;
        }

        private void Build()
        {
            if (_built) return;
            _built = true;

            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(Size, Size);

            // 1. Aura atmosférica tricolor externa (Azul Elétrico + Rosa Cósmico + Dourado Solar)
            _auraBlue = HudRightRailStyle.AddImage(rt, "TricolorAuraBlue", HudRightRailStyle.GlowRing, new Color(FlameBlueElectric.r, FlameBlueElectric.g, FlameBlueElectric.b, 0f), sliced: false);
            HudRightRailStyle.Stretch(_auraBlue, -26f);

            _auraPink = HudRightRailStyle.AddImage(rt, "TricolorAuraPink", HudRightRailStyle.GlowRing, new Color(FlamePinkCosmic.r, FlamePinkCosmic.g, FlamePinkCosmic.b, 0f), sliced: false);
            HudRightRailStyle.Stretch(_auraPink, -18f);

            _auraGold = HudRightRailStyle.AddImage(rt, "TricolorAuraGold", HudRightRailStyle.GlowDot, new Color(FlameGoldCore.r, FlameGoldCore.g, FlameGoldCore.b, 0f), sliced: false);
            HudRightRailStyle.Stretch(_auraGold, -12f);

            // 2. Anéis rúnicos astrolábio contra-rotativos (giram em 60 FPS quando ativado)
            var runicSprite = GetOrCreateRunicRingSprite();
            _runicRingOuter = HudRightRailStyle.AddImage(rt, "RunicRingOuter", runicSprite, new Color(FlameGoldCore.r, FlameGoldCore.g, FlameGoldCore.b, 0f), sliced: false);
            HudRightRailStyle.Stretch(_runicRingOuter, -13f);

            _runicRingInner = HudRightRailStyle.AddImage(rt, "RunicRingInner", runicSprite, new Color(FlameBlueElectric.r, FlameBlueElectric.g, FlameBlueElectric.b, 0f), sliced: false);
            HudRightRailStyle.Stretch(_runicRingInner, -4f);

            // 3. Onda expansiva de pulso rúnico
            _ringPulse = HudRightRailStyle.AddImage(rt, "PulseRing", HudRightRailStyle.GlowRing, new Color(FlamePinkCosmic.r, FlamePinkCosmic.g, FlamePinkCosmic.b, 0f), sliced: false);
            HudRightRailStyle.Stretch(_ringPulse, -8f);

            // 4. Base obsidiana clicável (RaycastTarget generoso cobrindo todo o medalhão)
            var disc = HudRightRailStyle.AddImage(rt, "HitDisc", HudRightRailStyle.GlowDot, new Color(0.025f, 0.038f, 0.088f, 0.94f), sliced: false);
            HudRightRailStyle.Stretch(disc, 2f);
            disc.raycastTarget = true;

            // 5. Moldura esculpida Anunnaki do Medalhão (frame_auto_attack_medallion_aaa.png)
            var medallionTex = Resources.Load<Texture2D>(MedallionFrameResource);
            var medallionGo = new GameObject("MedallionFrame", typeof(RectTransform), typeof(RawImage));
            medallionGo.transform.SetParent(rt, false);
            _medallionFrame = medallionGo.GetComponent<RawImage>();
            _medallionFrame.texture = medallionTex;
            _medallionFrame.raycastTarget = false;
            _medallionFrame.color = medallionTex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            HudRightRailStyle.Stretch(_medallionFrame, -1f);

            // Aro luminoso sutil sobre a borda do medalhão
            _ringOuter = HudRightRailStyle.AddImage(rt, "MedallionRimGlow", HudRightRailStyle.GlowRing, new Color(0.42f, 0.84f, 1f, 0.34f), sliced: false);
            HudRightRailStyle.Stretch(_ringOuter, -6f);

            // 6. Espada Cósmica AAA com Shader HLSL de Fogo Tricolor (UI/AutoAttackTricolorFlame)
            var swordTex = Resources.Load<Texture2D>(IconResource) ?? Resources.Load<Texture2D>(LegacyIconResource);
            var swordGo = new GameObject("CosmicSwordFlameIcon", typeof(RectTransform), typeof(RawImage));
            swordGo.transform.SetParent(rt, false);
            _swordIcon = swordGo.GetComponent<RawImage>();
            _swordIcon.texture = swordTex;
            _swordIcon.raycastTarget = false;
            _swordIcon.color = swordTex != null ? Color.white : new Color(1f, 1f, 1f, 0f);

            _flameMaterial = CreateFlameMaterial();
            if (_flameMaterial != null)
            {
                _flameMaterial.SetFloat(IdPad, ShaderPadValue);
                _flameMaterial.SetFloat(IdFlameIntensity, AutoAttackToggleState.Enabled ? 1f : 0f);
                _swordIcon.material = _flameMaterial;
                // Quad expandido em +22px cada lado permite às chamas Dourado/Rosa/Azul subirem além do medalhão sem corte!
                HudRightRailStyle.Stretch(_swordIcon, -FlameQuadOverhangPx);
            }
            else
            {
                // Fallback seguro caso shader não carregue (modo headless): mantém a espada perfeitamente encaixada no medalhão
                HudRightRailStyle.Stretch(_swordIcon, 4f);
            }

            // 7. Pool pré-alocado de 28 faíscas/brasas tricolores animadas em 60 FPS (zero GC!)
            BuildEmberPool(rt);

            // 8. Pílula AAA com tradução ao vivo nos 7 idiomas (NUNCA travada em "AUTO ON"!)
            _pillGlow = HudRightRailStyle.AddImage(rt, "StatusPillGlow", HudRightRailStyle.GlowRim, new Color(FlamePinkCosmic.r, FlamePinkCosmic.g, FlamePinkCosmic.b, 0f));
            HudRightRailStyle.Place(_pillGlow, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(102f, 28f));
            _pillGlow.raycastTarget = false;

            _statusPillBg = HudRightRailStyle.AddImage(rt, "AutoStatusPill", HudRightRailStyle.Chip, new Color(0.035f, 0.065f, 0.145f, 0.96f));
            _statusPillRect = HudRightRailStyle.Place(_statusPillBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(92f, 20f));
            _statusPillBg.raycastTarget = false;
            _pillOutline = _statusPillBg.gameObject.AddComponent<Outline>();
            _pillOutline.effectColor = new Color(0.45f, 0.78f, 0.96f, 0.72f);
            _pillOutline.effectDistance = new Vector2(1f, -1f);

            _statusPillText = HudRightRailStyle.AddText(_statusPillBg.transform, "AutoPillLabel", _latinFont, "", 10, new Color(0.84f, 0.94f, 1f, 0.96f), TextAnchor.MiddleCenter);
            _statusPillText.resizeTextForBestFit = false;
            HudRightRailStyle.Stretch(_statusPillText, 3f);

            // Interação de clique & hover
            var btn = disc.gameObject.AddComponent<Button>();
            btn.targetGraphic = disc;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OnClick);
            var relay = disc.gameObject.AddComponent<HoverRelay>();
            relay.Owner = this;

            // 9. Tooltip flutuante localizado acima do dock (quando acoplado) ou à esquerda do medalhão (trilho direito)
            var tipBg = HudRightRailStyle.AddImage(rt, "Tooltip", HudRightRailStyle.Chip, new Color(0.04f, 0.075f, 0.16f, 0.97f));
            tipBg.raycastTarget = false;
            _tooltipRect = HudRightRailStyle.Place(tipBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(268f, 28f));
            var tipOl = tipBg.gameObject.AddComponent<Outline>();
            tipOl.effectColor = new Color(FlameGoldCore.r, FlameGoldCore.g, FlameGoldCore.b, 0.72f);
            tipOl.effectDistance = new Vector2(1f, -1f);

            _tooltipText = HudRightRailStyle.AddText(tipBg.transform, "Label", _latinFont, "", 11, HudRightRailStyle.NeonCyan, TextAnchor.MiddleCenter);
            _tooltipText.resizeTextForBestFit = false;
            HudRightRailStyle.Stretch(_tooltipText, 6f);
            _tooltip = tipBg.gameObject;
            _tooltip.transform.SetAsLastSibling();
            _tooltip.SetActive(false);

            bool initOn = AutoAttackToggleState.Enabled;
            _wasEnabled = initOn;
            _flameIntensity = initOn ? 1f : 0f;
            SyncLocalization(force: true);
            Refresh(Time.unscaledTime, 0f);
        }

        private void BuildEmberPool(Transform parent)
        {
            var containerGo = new GameObject("TricolorEmbers", typeof(RectTransform));
            containerGo.transform.SetParent(parent, false);
            HudRightRailStyle.Stretch(containerGo.transform, 0f);

            var sparkSprite = GetOrCreateEmberSparkSprite();
            _embers = new EmberSlot[EmberCount];

            for (int i = 0; i < EmberCount; i++)
            {
                // Distribuição determinística via golden-ratio hash (zero System.Random / zero alocação)
                float h1 = Frac(Mathf.Sin((i + 1) * 12.9898f) * 43758.5453f);
                float h2 = Frac(Mathf.Sin((i + 1) * 78.2330f + 1.7f) * 24634.6345f);
                float h3 = Frac(Mathf.Sin((i + 1) * 39.4250f + 4.3f) * 19384.2341f);
                float h4 = Frac(Mathf.Sin((i + 1) * 91.1170f + 8.1f) * 51823.7712f);

                var img = HudRightRailStyle.AddImage(containerGo.transform, "Ember_" + i, sparkSprite, new Color(1f, 1f, 1f, 0f), sliced: false);
                var ert = img.rectTransform;
                ert.anchorMin = ert.anchorMax = ert.pivot = new Vector2(0.5f, 0.5f);

                int band = i % 3; // equilíbrio exato entre Dourado (0), Rosa/Magenta (1) e Azul/Ciano (2)
                float baseSz = band == 0
                    ? Mathf.Lerp(4.2f, 8.2f, h3)
                    : (band == 1 ? Mathf.Lerp(4.5f, 8.8f, h3) : Mathf.Lerp(3.8f, 7.6f, h3));

                ert.sizeDelta = new Vector2(baseSz, baseSz);

                _embers[i] = new EmberSlot
                {
                    Graphic = img,
                    Rect = ert,
                    Phase = (i / (float)EmberCount) + h1 * 0.15f,
                    Speed = Mathf.Lerp(0.58f, 1.32f, h2),
                    StartAlong = Mathf.Lerp(-0.35f, 0.92f, h4), // ao longo da espada diagonal (mais denso na lâmina)
                    LateralOffset = (h1 - 0.5f) * 14f,
                    DriftFreq = Mathf.Lerp(2.4f, 5.2f, h3),
                    DriftAmp = Mathf.Lerp(4.5f, 12.5f, h2),
                    RiseHeight = Mathf.Lerp(28f, 54f, h4),
                    ColorBand = band
                };
            }
        }

        private void OnClick()
        {
            var compactHud = FindCompactHudOnCanvas();
            var session = compactHud != null ? compactHud.Session : null;
            Transform modalRoot = _canvasRoot != null
                ? _canvasRoot
                : (GetComponentInParent<Canvas>()?.rootCanvas?.transform ?? transform.root);

            if (session != null && session.PlayerSquad != null && session.PlayerSquad.Count > 0 && modalRoot != null)
            {
                if (AutoAttackRotationModal.IsOpen)
                    AutoAttackRotationModal.CloseCurrent();
                else
                    AutoAttackRotationModal.Open(modalRoot, _latinFont, session);
                PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("auto_attack_modal", AutoAttackRotationModal.IsOpen);
                return;
            }

            QuickToggleAutoAttack();
        }

        private void QuickToggleAutoAttack()
        {
            bool on = AutoAttackToggleState.Toggle();
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("auto_attack", on);
            if (on)
                _igniteBurst = 1f;
            SyncLocalization(force: true);
            Refresh(Time.unscaledTime, 0f);
        }

        private void Update()
        {
            ApplyPlacement();
            float dt = Time.unscaledDeltaTime;
            _animTime = Time.unscaledTime;
            SyncLocalization(force: false);
            Refresh(_animTime, dt);
        }

        private void LateUpdate()
        {
            EnforceLocalizedLabelsBeforeRender();
        }

        /// <summary>
        /// Permite a testes EditMode avançar determinísticamente o estado visual, shader, anel rúnico,
        /// partículas tricolores e tradução sem depender do loop de PlayMode.
        /// </summary>
        public void ForceSyncVisualsForTests(float simulatedTime, float deltaTime = 0.016f)
        {
            _animTime = simulatedTime;
            SyncLocalization(force: true);
            Refresh(simulatedTime, deltaTime);
        }

        private void SyncLocalization(bool force)
        {
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            bool enabled = AutoAttackToggleState.Enabled;

            if (!force && lang == _appliedLanguage && enabled == _appliedEnabledForTooltip)
            {
                EnforceLocalizedLabelsBeforeRender();
                return;
            }

            _appliedLanguage = lang;
            _appliedEnabledForTooltip = enabled;

            Font activeFont = ResolveFontForLanguage(lang);

            if (_statusPillText != null)
            {
                if (_statusPillText.font != activeFont && activeFont != null)
                    _statusPillText.font = activeFont;
                _statusPillText.fontSize = AutoAttackLocalizationCatalog.GetPreferredPillFontSize(lang);
                _statusPillText.text = AutoAttackLocalizationCatalog.GetButtonLabel(lang);
            }

            if (_statusPillRect != null)
            {
                float pillW = AutoAttackLocalizationCatalog.GetPreferredPillWidth(lang);
                _statusPillRect.sizeDelta = new Vector2(pillW, 20f);
                if (_pillGlow != null)
                    _pillGlow.rectTransform.sizeDelta = new Vector2(pillW + 10f, 28f);
            }

            if (_tooltipText != null)
            {
                if (_tooltipText.font != activeFont && activeFont != null)
                    _tooltipText.font = activeFont;
                _tooltipText.text = AutoAttackLocalizationCatalog.GetTooltip(lang, enabled);
            }

            if (_tooltipRect != null)
                _tooltipRect.sizeDelta = new Vector2(AutoAttackLocalizationCatalog.GetPreferredTooltipWidth(lang), 28f);
        }

        private void Refresh(float t, float dt)
        {
            bool on = AutoAttackToggleState.Enabled;
            if (on && !_wasEnabled)
                _igniteBurst = 1f;
            _wasEnabled = on;

            // Transição suave de ignição/extinção do fogo tricolor
            float targetFlame = on ? 1f : 0f;
            if (dt > 0f)
            {
                float rate = on ? 9.5f : 7.5f;
                _flameIntensity = Mathf.MoveTowards(_flameIntensity, targetFlame, dt * rate);
                if (_igniteBurst > 0f)
                    _igniteBurst = Mathf.Max(0f, _igniteBurst - dt * 2.2f);
            }
            else
            {
                _flameIntensity = targetFlame;
            }

            float f = _flameIntensity;
            var rt = (RectTransform)transform;
            float targetScale = _hover
                ? (on ? 1.09f : 1.06f)
                : (on ? 1.03f + 0.022f * Mathf.Sin(t * 5.2f) : 1.0f);
            rt.localScale = dt > 0f
                ? Vector3.Lerp(rt.localScale, Vector3.one * targetScale, Mathf.Clamp01(dt * 14f))
                : Vector3.one * targetScale;

            // 1. Atualiza o Shader HLSL de Fogo Tricolor na Espada Cósmica
            if (_flameMaterial != null)
            {
                _flameMaterial.SetFloat(IdAnimTime, t);
                _flameMaterial.SetFloat(IdFlameIntensity, f);
                _flameMaterial.SetFloat(IdIgniteBurst, _igniteBurst);
                _flameMaterial.SetFloat(IdHover, _hover ? 1f : 0f);
            }

            // Respiração sutil da espada + iluminação
            if (_swordIcon != null && _swordIcon.texture != null)
            {
                float bobY = f > 0.01f ? Mathf.Sin(t * 4.4f) * 1.4f * f : 0f;
                _swordIcon.rectTransform.anchoredPosition = new Vector2(0f, bobY);
                float tilt = f > 0.01f ? Mathf.Sin(t * 3.1f) * 2.2f * f : (_hover ? 2.5f : 0f);
                _swordIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
                _swordIcon.color = Color.white;
            }

            if (_medallionFrame != null && _medallionFrame.texture != null)
            {
                _medallionFrame.color = Color.Lerp(
                    _hover ? Color.white : new Color(0.92f, 0.94f, 0.98f, 1f),
                    new Color(1.00f, 0.96f, 0.88f, 1f),
                    f);
            }

            // 2. Auras atmosféricas tricolores (Azul Elétrico externo + Rosa Cósmico médio + Dourado Solar interno)
            float waveBlue = 0.5f + 0.5f * Mathf.Sin(t * 3.6f);
            float wavePink = 0.5f + 0.5f * Mathf.Sin(t * 4.7f + 2.094f);
            float waveGold = 0.5f + 0.5f * Mathf.Sin(t * 6.1f + 4.188f);

            if (_auraBlue != null)
            {
                float a = f > 0.01f
                    ? (0.34f + 0.24f * waveBlue + 0.25f * _igniteBurst) * f
                    : (_hover ? 0.22f : 0f);
                _auraBlue.color = new Color(FlameBlueElectric.r, FlameBlueElectric.g, FlameBlueElectric.b, Mathf.Clamp01(a));
                float s = 1f + 0.06f * waveBlue * f;
                _auraBlue.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (_auraPink != null)
            {
                float a = (0.36f + 0.26f * wavePink + 0.22f * _igniteBurst) * f;
                _auraPink.color = new Color(FlamePinkCosmic.r, FlamePinkCosmic.g, FlamePinkCosmic.b, Mathf.Clamp01(a));
                float s = 1f + 0.05f * wavePink * f;
                _auraPink.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (_auraGold != null)
            {
                float a = (0.30f + 0.22f * waveGold + 0.30f * _igniteBurst) * f;
                _auraGold.color = new Color(FlameGoldCore.r, FlameGoldCore.g, FlameGoldCore.b, Mathf.Clamp01(a));
            }

            // 3. Anéis rúnicos astrolábio contra-rotativos no medalhão
            Color tricolorCycleA = EvaluateTricolorCycle(t * 0.45f);
            Color tricolorCycleB = EvaluateTricolorCycle(t * 0.45f + 0.38f);

            if (_runicRingOuter != null)
            {
                float rotOuter = -(t * (f > 0.01f ? 42f : 8f)) % 360f;
                _runicRingOuter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotOuter);
                float a = f > 0.01f ? (0.72f + 0.22f * waveGold) * f : (_hover ? 0.28f : 0f);
                _runicRingOuter.color = new Color(tricolorCycleA.r, tricolorCycleA.g, tricolorCycleA.b, Mathf.Clamp01(a));
            }
            if (_runicRingInner != null)
            {
                float rotInner = (t * 64f) % 360f;
                _runicRingInner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotInner);
                float a = (0.58f + 0.24f * waveBlue) * f;
                _runicRingInner.color = new Color(tricolorCycleB.r, tricolorCycleB.g, tricolorCycleB.b, Mathf.Clamp01(a));
            }

            // 4. Aro de borda + Onda pulsante tricolor
            if (_ringOuter != null)
            {
                Color rimCol = f > 0.01f
                    ? Color.Lerp(FlameGoldCore, FlamePinkCosmic, 0.25f + 0.25f * wavePink)
                    : new Color(0.42f, 0.84f, 1f, 1f);
                rimCol.a = f > 0.01f ? (0.82f + 0.16f * waveGold) * f : (_hover ? 0.72f : 0.28f);
                _ringOuter.color = rimCol;
            }
            if (_ringPulse != null)
            {
                if (f > 0.01f)
                {
                    float p = Frac(t * 0.82f);
                    _ringPulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.94f, 1.46f, p);
                    Color pc = EvaluateTricolorBand(p);
                    pc.a = (1f - p) * (1f - p) * 0.78f * f;
                    _ringPulse.color = pc;
                }
                else
                {
                    _ringPulse.rectTransform.localScale = Vector3.one;
                    _ringPulse.color = new Color(FlamePinkCosmic.r, FlamePinkCosmic.g, FlamePinkCosmic.b, 0f);
                }
            }

            // 5. Faíscas/brasas tricolores em 60 FPS (Dourado + Rosa + Azul)
            UpdateEmbers(t, f);

            // 6. Pílula de texto traduzido com brilho tricolor pulsante quando ON
            if (_pillGlow != null)
            {
                Color pg = Color.Lerp(FlamePinkCosmic, FlameBlueElectric, waveBlue);
                pg.a = (0.48f + 0.34f * waveGold) * f;
                _pillGlow.color = pg;
            }
            if (_statusPillBg != null)
            {
                Color offBg = new Color(0.032f, 0.058f, 0.135f, 0.94f);
                Color onBg = Color.Lerp(new Color(0.14f, 0.06f, 0.26f, 0.98f), new Color(0.18f, 0.09f, 0.32f, 0.98f), wavePink);
                _statusPillBg.color = Color.Lerp(offBg, onBg, f);
            }
            if (_pillOutline != null)
            {
                Color offOl = _hover ? new Color(0.45f, 0.90f, 1f, 0.92f) : new Color(0.48f, 0.76f, 0.94f, 0.65f);
                Color onOl = Color.Lerp(FlameGoldCore, Color.Lerp(FlamePinkCosmic, FlameBlueElectric, waveBlue), 0.42f);
                onOl.a = 0.96f;
                _pillOutline.effectColor = Color.Lerp(offOl, onOl, f);
            }
            if (_statusPillText != null)
            {
                Color offTxt = _hover ? new Color(0.92f, 0.97f, 1f, 1f) : new Color(0.80f, 0.90f, 0.98f, 0.94f);
                Color onTxt = Color.Lerp(new Color(1.00f, 0.89f, 0.52f, 1f), new Color(1.00f, 0.98f, 0.88f, 1f), 0.35f + 0.35f * waveGold);
                _statusPillText.color = Color.Lerp(offTxt, onTxt, f);
            }
        }

        private void UpdateEmbers(float t, float flame)
        {
            if (_embers == null) return;
            for (int i = 0; i < _embers.Length; i++)
            {
                ref var e = ref _embers[i];
                if (e.Graphic == null) continue;
                if (flame <= 0.005f)
                {
                    if (e.Graphic.color.a > 0.001f)
                        e.Graphic.color = new Color(1f, 1f, 1f, 0f);
                    continue;
                }

                float life = Frac(e.Phase + t * e.Speed);
                // Origem ao longo da espada diagonal (-18,-18) -> (+20,+20)
                float baseX = e.StartAlong * 20f + e.LateralOffset * 0.45f;
                float baseY = e.StartAlong * 18f - 4f;

                float sway = Mathf.Sin(t * e.DriftFreq + e.Phase * 19.3f) * e.DriftAmp * (0.35f + 0.65f * life);
                float x = baseX + sway + life * 5.5f;
                float y = baseY + life * e.RiseHeight;

                e.Rect.anchoredPosition = new Vector2(x, y);

                float scale = Mathf.Lerp(1.15f, 0.25f, life) * (0.82f + 0.25f * Mathf.Sin(t * 9.5f + i));
                e.Rect.localScale = new Vector3(scale, scale * 1.25f, 1f);
                e.Rect.localRotation = Quaternion.Euler(0f, 0f, sway * -1.8f);

                // Fade-in rápido no nascimento e fade-out suave no topo
                float alphaEnv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(life / 0.14f))
                               * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((life - 0.52f) / 0.48f)));
                float twinkle = 0.72f + 0.28f * Mathf.Sin(t * (7.5f + e.DriftFreq) + i * 2.1f);

                // Cor tricolor: cada brasa pertence a uma das 3 faixas e esfria suavemente do dourado -> rosa -> azul!
                Color c = EvaluateEmberColor(e.ColorBand, life);
                c.a = Mathf.Clamp01(alphaEnv * twinkle * 0.96f * flame);
                e.Graphic.color = c;
            }
        }

        /// <summary>
        /// Cor de uma brasa tricolor conforme faixa (<c>0</c> = Dourado Solar, <c>1</c> = Rosa/Magenta, <c>2</c> = Azul/Ciano)
        /// e tempo de vida normalizado (<c>0..1</c>).
        /// </summary>
        public static Color EvaluateEmberColor(int colorBand, float life01)
        {
            float l = Mathf.Clamp01(life01);
            switch (colorBand % 3)
            {
                case 0:
                    return Color.Lerp(Color.Lerp(FlameGoldCore, Color.white, 0.35f), FlamePinkCosmic, l * 0.55f);
                case 1:
                    return Color.Lerp(FlamePinkCosmic, FlameMagentaArcane, l * 0.75f);
                default:
                    return Color.Lerp(FlameBlueElectric, FlameBlueSapphire, l * 0.70f);
            }
        }

        /// <summary>Ciclo contínuo suave entre Dourado Solar → Rosa/Magenta Cósmico → Azul Elétrico → Dourado.</summary>
        public static Color EvaluateTricolorCycle(float phase01)
        {
            float p = Frac(phase01) * 3f;
            if (p < 1f) return Color.Lerp(FlameGoldCore, FlamePinkCosmic, p);
            if (p < 2f) return Color.Lerp(FlamePinkCosmic, FlameBlueElectric, p - 1f);
            return Color.Lerp(FlameBlueElectric, FlameGoldCore, p - 2f);
        }

        /// <summary>Rampa linear do pulso (0 = Dourado Solar, 0.5 = Rosa Cósmico, 1 = Azul Elétrico).</summary>
        public static Color EvaluateTricolorBand(float t01)
        {
            float t = Mathf.Clamp01(t01);
            return t < 0.5f
                ? Color.Lerp(FlameGoldCore, FlamePinkCosmic, t * 2f)
                : Color.Lerp(FlamePinkCosmic, FlameBlueElectric, (t - 0.5f) * 2f);
        }

        private Font ResolveFontForLanguage(GameLanguage lang)
        {
            if (!AutoAttackLocalizationCatalog.RequiresUnicodeFallbackFont(lang))
                return _latinFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                    _cachedCjkFont = TryCreateOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" });
                return _cachedCjkFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                    _cachedArabicFont = TryCreateOsFont(new[] { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans" });
                return _cachedArabicFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return _latinFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Font TryCreateOsFont(string[] candidates)
        {
            try
            {
                var f = Font.CreateDynamicFontFromOSFont(candidates, 14);
                if (f != null) return f;
            }
            catch
            {
                // Ambiente headless/CI sem fontes OS registradas cai com segurança em LegacyRuntime.ttf
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static Material CreateFlameMaterial()
        {
            var sh = Resources.Load<Shader>(FlameShaderResource) ?? Shader.Find(FlameShaderName);
            if (sh == null) return null;
            return new Material(sh) { name = "PD_AutoAttackTricolorFlame_Inst" };
        }

        /// <summary>
        /// Gera proceduralmente (em cache estático) um anel rúnico astrolábio 128×128 RGBA com
        /// arcos chanfrados, 8 marcadores cardeais losangulares e 24 traços estelares — borda 100% limpa.
        /// </summary>
        private static Sprite GetOrCreateRunicRingSprite()
        {
            if (_cachedRunicRingSprite != null) return _cachedRunicRingSprite;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_AutoAttack_RunicRing"
            };
            var px = new Color[n * n];
            float c = n * 0.5f;
            float rOuter = 54.5f;
            float rInner = 46.5f;

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - c;
                float dy = y + 0.5f - c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx); // -pi..pi

                // Arco principal descontínuo (4 segmentos celestiais elegantes)
                float arcMod = Mathf.Abs(Mathf.Sin(ang * 2f));
                float arcMask = Mathf.SmoothStep(0.16f, 0.34f, arcMod);
                float dOuter = Mathf.Abs(r - rOuter);
                float ringA = (1f - Mathf.Clamp01((dOuter - 0.8f) / 1.4f)) * arcMask;
                float glowOuter = Mathf.Exp(-dOuter / 2.8f) * 0.40f * arcMask;

                // Anel tracejado interno de 24 runas estelares
                float tickWave = 0.5f + 0.5f * Mathf.Cos(ang * 24f);
                float dInner = Mathf.Abs(r - rInner);
                float ticks = (1f - Mathf.Clamp01((dInner - 1.6f) / 1.2f)) * Mathf.SmoothStep(0.62f, 0.92f, tickWave) * 0.78f;

                // 8 pontas losangulares nos eixos cardeais e ordinais
                float octAng = Mathf.Repeat(ang + Mathf.PI / 8f, Mathf.PI / 4f) - Mathf.PI / 8f;
                float tangDist = Mathf.Abs(octAng) * r;
                float radDist = Mathf.Abs(r - (rOuter + 1.5f));
                float diamond = 1f - Mathf.Clamp01((tangDist * 1.15f + radDist * 0.95f - 2.6f) / 1.6f);

                float edgeMask = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c - 2.5f - r) / 5.5f));
                float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(ringA, glowOuter), Mathf.Max(ticks, diamond * 0.95f)) * edgeMask);
                px[y * n + x] = new Color(1f, 1f, 1f, alpha);
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _cachedRunicRingSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _cachedRunicRingSprite.name = tex.name;
            return _cachedRunicRingSprite;
        }

        /// <summary>
        /// Gera proceduralmente (em cache estático) um sprite 32×32 de faísca/brasa estelar com núcleo
        /// incandescente e cauda vertical suave (branco puro para tingimento tricolor limpo).
        /// </summary>
        private static Sprite GetOrCreateEmberSparkSprite()
        {
            if (_cachedEmberSparkSprite != null) return _cachedEmberSparkSprite;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_AutoAttack_EmberSpark"
            };
            var px = new Color[n * n];
            float c = n * 0.5f;

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float nx = (x + 0.5f - c) / (c - 1.5f);
                float ny = (y + 0.5f - c) / (c - 1.5f);
                // Forma de lágrima/estrela ascendente com brilho radial aveludado
                float stretchY = ny < 0f ? ny * 0.72f : ny * 1.18f;
                float dist = Mathf.Sqrt(nx * nx + stretchY * stretchY);
                float core = Mathf.Exp(-dist * dist * 11.5f);
                float halo = Mathf.Exp(-dist * 3.8f) * 0.55f;
                float star = Mathf.Exp(-(Mathf.Abs(nx) * 5.2f + Mathf.Abs(ny) * 2.4f)) * 0.45f;
                float edgeFade = Mathf.SmoothStep(1.0f, 0.72f, Mathf.Sqrt(nx * nx + ny * ny));
                float a = Mathf.Clamp01((core + halo + star) * edgeFade);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _cachedEmberSparkSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _cachedEmberSparkSprite.name = tex.name;
            return _cachedEmberSparkSprite;
        }

        private static float Frac(float x) => x - Mathf.Floor(x);

        public void OnPointerEnter(PointerEventData e) => SetHover(true);
        public void OnPointerExit(PointerEventData e) => SetHover(false);

        private void SetHover(bool h)
        {
            _hover = h;
            if (_tooltip != null)
            {
                if (h)
                    SyncLocalization(force: true);
                _tooltip.SetActive(h);
                if (h)
                    EnsureTooltipSortingOrder(IsDockedInActionBar);
            }
        }

        private sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            public AutoAttackToggleButton Owner;
            public void OnPointerEnter(PointerEventData e) { if (Owner != null) Owner.SetHover(true); }
            public void OnPointerExit(PointerEventData e) { if (Owner != null) Owner.SetHover(false); }
            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData != null && eventData.button == PointerEventData.InputButton.Right)
                    Owner?.QuickToggleAutoAttack();
            }
        }
    }
}
