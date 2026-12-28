using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Barra de Vida Moderna AAA do Monstro / Chefe no Topo Central da Tela:
    /// - Layout limpo e flutuante (ZERO caixa/sombra escura retangular atrás da barra).
    /// - Barra encorpada/grossa com moldura metálica chanfrada 9-slice (<c>hud_target_hp_frame_modern</c>)
    ///   e cavidade interna perfeitamente recortada por <see cref="RectMask2D"/>.
    /// - Brasão exclusivo de Nível da criatura (<c>hud_target_level_crest</c>) acoplado ao LADO DIREITO da barra.
    /// - Efeito visual moderno e realista via shader <c>UI/TargetVitalBarModern</c> + <see cref="DelayedVitalBarModel"/>
    ///   + <see cref="LiquidVitalFxModel"/>:
    ///     * Queda de vida suave com inércia física (menisco/onda viscosa reagindo à velocidade do dano)
    ///     * Trilha fantasma âmbar-dourada com espera curta e escoamento suave
    ///     * Brilho especular de vidro + varredura sedosa + flash local limpo na fronteira do dano
    ///     * Tremidinha amortecida + pulso rítmico sutil abaixo de 25% HP
    /// - Mini-barra azul "Alvo do Alvo" (Target-of-Target / Top Aggro) à direita do brasão de nível, ligada à EnmityTable.
    /// </summary>
    public sealed class CombatTargetHeaderHud : MonoBehaviour
    {
        public const string ModernFrameResource = "Textures/UI/hud_header/hud_target_hp_frame_modern";
        public const string LevelCrestResource = "Textures/UI/hud_header/hud_target_level_crest";
        public const string ModernBarMaterialResource = "UI/TargetVitalBarModern";
        public const string ModernBarShaderName = "UI/TargetVitalBarModern";

        // Dimensões nativas medidas de hud_target_hp_frame_modern.png (1024×164, cavidade simétrica 37/37/36/36)
        private const float FrameNativeWidth = 1024f;
        private const float FrameNativeHeight = 164f;
        private const float FrameBorderL = 350f;
        private const float FrameBorderR = 350f;
        private const float FrameBorderT = 38f;
        private const float FrameBorderB = 38f;
        private const float CavityInsetL = 35f;
        private const float CavityInsetR = 35f;
        private const float CavityInsetT = 34f;
        private const float CavityInsetB = 34f;

        private const float RootWidth = 544f;
        private const float RootHeight = 92f;
        private const float NormalBarLeft = 20f;
        private const float NormalBarWidth = 440f;
        private const float NormalBarHeight = 42f;
        private const float BossBarLeft = 14f;
        private const float BossBarWidth = 456f;
        private const float BossBarHeight = 44f;
        private const float BarTopOffset = -26f;

        private GameObject _rootPanel;
        private RectTransform _shakeContainerRect;
        private Vector2 _shakeBaseAnchoredPos;

        private RectTransform _barFrameRect;
        private RectTransform _barMaskHostRect;
        private Image _ornateFrameOverlay;
        private Sprite _modernFrameSprite;
        private Sprite _levelCrestSprite;

        private RectTransform _levelBadgeRect;
        private Image _levelBadgeBg;
        private Text _levelCaptionText;
        private Text _levelBadgeText;
        private RectTransform _nameRect;
        private Text _nameText;
        private RectTransform _distRect;
        private Text _distText;
        private Text _bossStarText;
        private RawImage _targetPortrait;
        private Image _targetPortraitMask;
        private RectTransform _targetPortraitRt;
        private string _portraitBoundId;

        private Image _hpLiquidImage;
        private Material _hpLiquidMat;
        private Image _hpFillImage;
        private Image _damageTrailImage;
        private Image _hitFlashOverlayImage;
        private Text _hpNumbersText;

        public const string CastBarFrameResource = "Textures/UI/Abilities/Cavern/vfx_cavern_cast_frame";
        public const string VaelMoraCastBarFrameResource = "Textures/UI/Abilities/VaelMora/ui_vm_cast_frame";
        private GameObject _telegraphBarBg;
        private RectTransform _telegraphBarRect;
        private Image _telegraphFillImage;
        private Image _telegraphFrameOverlay;
        private GameObject _telegraphIconRoot;
        private RawImage _telegraphIconImg;
        private Text _telegraphLabelText;
        private string _activeCastFramePath;
        private static readonly Dictionary<string, Sprite> _castFrameSpriteCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Texture2D> _castIconTexCache = new Dictionary<string, Texture2D>();
        private RectTransform _debuffRowRect;
        private RectTransform _statusSummaryRect;
        private Text _statusSummaryText;

        private sealed class StatusSquareSlot
        {
            public GameObject Root;
            public Image BorderBg;
            public Outline FrameOutline;
            public RawImage IconImg;
            public Image TimerPillBg;
            public Text TimerText;
        }
        private readonly List<StatusSquareSlot> _statusSquareSlots = new List<StatusSquareSlot>(8);
        private readonly List<ActiveStatusEffect> _sortedStatusScratch = new List<ActiveStatusEffect>(8);
        private static readonly Dictionary<StatusEffectType, Texture2D> _debuffHudTexCache = new Dictionary<StatusEffectType, Texture2D>();

        // Aliado Focado / Target-of-Target colado à direita do brasão de nível (EM AZUL)
        private GameObject _totPanel;
        private Text _totLevelText;
        private Text _totNameText;
        private Image _totLiquidImage;
        private Material _totLiquidMat;
        private Image _totHpTrailImage;
        private Image _totHpFillImage;
        private Image _totHitFlashOverlay;
        private Text _totHpNumbersText;
        private Text _totCrestBadgeText;

        // Modelos físicos suaves (queda realista + menisco/slosh + rastro fantasma)
        private readonly DelayedVitalBarModel _hpBarModel = new DelayedVitalBarModel(1f)
        {
            FrontSharpness = 9.5f,
            HoldSeconds = 0.34f,
            DrainPerSecond = 0.22f,
            DrainGapBoost = 2.35f
        };
        private readonly LiquidVitalFxModel _hpFxModel = new LiquidVitalFxModel();

        private readonly DelayedVitalBarModel _allyBarModel = new DelayedVitalBarModel(1f)
        {
            FrontSharpness = 10.5f,
            HoldSeconds = 0.32f,
            DrainPerSecond = 0.25f,
            DrainGapBoost = 2.2f
        };
        private readonly LiquidVitalFxModel _allyFxModel = new LiquidVitalFxModel();

        private string _lastTargetId;
        private int _lastTargetHp = -1;
        private bool _isBossStyle;

        private string _lastAllyId;
        private int _lastAllyHp = -1;
        private float _allyHitFlashTimer;

        // Estado das animações de impacto (tremidinha suave + flash localizado)
        private float _hitShakeTimer;
        private float _hitShakeDuration = 0.24f;
        private float _hitShakeAmplitude = 4.2f;
        private float _hitFlashTimer;
        private float _hitFlashDuration = 0.18f;
        private Color _hitFlashColor = new Color(1f, 0.95f, 0.84f, 0.72f);

        private Color _curLiquidPrimary;
        private Color _curLiquidDeep;
        private Color _curLiquidHi;

        private static Sprite _cachedModernFrameSprite;
        private static Sprite _cachedLevelCrestSprite;
        private static Sprite _circleSprite;

        // Shader property IDs
        private static readonly int IdFill = Shader.PropertyToID("_Fill");
        private static readonly int IdGhostFill = Shader.PropertyToID("_GhostFill");
        private static readonly int IdBgColor = Shader.PropertyToID("_BgColor");
        private static readonly int IdLiquidColor = Shader.PropertyToID("_LiquidColor");
        private static readonly int IdLiquidDeep = Shader.PropertyToID("_LiquidDeep");
        private static readonly int IdLiquidHi = Shader.PropertyToID("_LiquidHi");
        private static readonly int IdGhostColor = Shader.PropertyToID("_GhostColor");
        private static readonly int IdSlosh = Shader.PropertyToID("_Slosh");
        private static readonly int IdSloshPhase = Shader.PropertyToID("_SloshPhase");
        private static readonly int IdFlash = Shader.PropertyToID("_Flash");
        private static readonly int IdHealShimmer = Shader.PropertyToID("_HealShimmer");
        private static readonly int IdHealPreview = Shader.PropertyToID("_HealPreview");
        private static readonly int IdLowPulse = Shader.PropertyToID("_LowPulse");
        private static readonly int IdAnimTime = Shader.PropertyToID("_AnimTime");
        private static readonly int IdCheap = Shader.PropertyToID("_Cheap");
        private static readonly int IdRectAspect = Shader.PropertyToID("_RectAspect");

        // Paletas limpas e modernas
        private static readonly Color NormalPrimary = new Color(0.86f, 0.14f, 0.22f, 1f);
        private static readonly Color NormalDeep = new Color(0.32f, 0.03f, 0.08f, 1f);
        private static readonly Color NormalHi = new Color(1.00f, 0.54f, 0.46f, 1f);
        private static readonly Color NormalGhost = new Color(0.98f, 0.74f, 0.30f, 0.88f);
        private static readonly Color NormalTrough = new Color(0.055f, 0.030f, 0.046f, 0.92f);

        private static readonly Color LowPrimary = new Color(0.98f, 0.16f, 0.16f, 1f);
        private static readonly Color LowDeep = new Color(0.40f, 0.02f, 0.05f, 1f);
        private static readonly Color LowHi = new Color(1.00f, 0.62f, 0.42f, 1f);

        private static readonly Color BossPrimary = new Color(0.92f, 0.26f, 0.14f, 1f);
        private static readonly Color BossDeep = new Color(0.36f, 0.05f, 0.04f, 1f);
        private static readonly Color BossHi = new Color(1.00f, 0.78f, 0.38f, 1f);
        private static readonly Color BossGhost = new Color(1.00f, 0.88f, 0.46f, 0.92f);
        private static readonly Color BossTrough = new Color(0.065f, 0.034f, 0.030f, 0.94f);

        private static readonly Color AllyBlueBorder = new Color(0.32f, 0.78f, 1.00f, 0.90f);
        private static readonly Color AllyBlueNameColor = new Color(0.62f, 0.90f, 1.00f, 1f);
        private static readonly Color AllyBlueBarColor = new Color(0.14f, 0.62f, 0.98f, 1f);
        private static readonly Color AllyBlueDeep = new Color(0.04f, 0.18f, 0.42f, 1f);
        private static readonly Color AllyBlueHi = new Color(0.56f, 0.90f, 1.00f, 1f);
        private static readonly Color AllyBlueGhost = new Color(0.74f, 0.94f, 1.00f, 0.86f);
        private static readonly Color AllyTrough = new Color(0.03f, 0.06f, 0.12f, 0.90f);

        public bool IsVisible => _rootPanel != null && _rootPanel.activeSelf;
        public bool IsHitShaking => _hitShakeTimer > 0.001f;
        public bool IsHitFlashing => _hitFlashTimer > 0.001f;
        public bool TargetOfTargetVisible => _totPanel != null && _totPanel.activeSelf;
        public bool IsCastBarVisible => _telegraphBarBg != null && _telegraphBarBg.activeSelf;
        public bool IsCastIconVisible => _telegraphIconRoot != null && _telegraphIconRoot.activeSelf;
        public string DisplayedCastLabel => _telegraphLabelText != null ? _telegraphLabelText.text : "";
        public int ActiveDebuffBadgeCount { get; private set; }
        public string DisplayedStatusSummary => _statusSummaryText != null ? _statusSummaryText.text : "";
        public Color FocusedAllyBarColor => _totHpFillImage != null ? _totHpFillImage.color : Color.clear;
        public string DisplayedTargetName => _nameText != null ? _nameText.text : "";
        public string DisplayedHpText => _hpNumbersText != null ? _hpNumbersText.text : "";
        public string DisplayedAggroHolderName => _totNameText != null ? _totNameText.text : "";
        public string FocusedAllyUnitId { get; private set; }

        public static bool AnyHeaderVisible { get; private set; }
        public static float ActiveHeaderBottomReferenceY { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticHeaderState()
        {
            AnyHeaderVisible = false;
            ActiveHeaderBottomReferenceY = 0f;
        }

        /// <summary>Calcula (em pixels de referência 1080p) a base inferior ocupada pelo header de alvo + cast + debuffs + resumo.</summary>
        public static float ComputeHeaderBottomReferenceY(bool isVisible, bool isBoss, bool hasCastBar, int debuffCount, bool hasStatusSummary)
        {
            if (!isVisible) return 0f;
            const float rootTopMargin = 10f;
            float barHeight = isBoss ? BossBarHeight : NormalBarHeight;
            float barBottomFromRootTop = Mathf.Abs(BarTopOffset) + barHeight; // 68 (normal) / 70 (boss)
            float crestBottomFromRootTop = Mathf.Abs(BarTopOffset) + barHeight * 0.5f + (isBoss ? 33f : 30f); // 77 / 81
            float bottom = Mathf.Max(barBottomFromRootTop, crestBottomFromRootTop);
            float belowY = Mathf.Abs(BarTopOffset) + barHeight + 6f;
            if (hasCastBar)
                bottom = Mathf.Max(bottom, belowY + 22f);
            float debuffY = hasCastBar ? (belowY + 30f) : (belowY + 2f);
            if (debuffCount > 0)
                bottom = Mathf.Max(bottom, debuffY + 26f);
            if (hasStatusSummary)
                bottom = Mathf.Max(bottom, debuffY + 32f + 18f);
            return rootTopMargin + bottom;
        }

        private void SyncStaticHeaderBounds()
        {
            bool vis = IsVisible;
            AnyHeaderVisible = vis;
            ActiveHeaderBottomReferenceY = ComputeHeaderBottomReferenceY(
                vis,
                _isBossStyle,
                IsCastBarVisible,
                ActiveDebuffBadgeCount,
                _statusSummaryText != null && _statusSummaryText.gameObject.activeInHierarchy && !string.IsNullOrEmpty(_statusSummaryText.text));
        }

        // Reset de AnyHeaderVisible / ActiveHeaderBottomReferenceY ocorre no OnDestroy() principal.

        // Propriedades diagnósticas para validação automatizada do layout moderno
        public bool HasBackdropShadow => _shakeContainerRect != null && _shakeContainerRect.Find("Backdrop") != null;
        public float BarFrameWidth => _barFrameRect != null ? _barFrameRect.sizeDelta.x : 0f;
        public float BarFrameHeight => _barFrameRect != null ? _barFrameRect.sizeDelta.y : 0f;
        public bool HasNameDistanceOverlap
        {
            get
            {
                if (_nameRect == null || _distRect == null) return false;
                float nameRight = _nameRect.anchoredPosition.x + _nameRect.sizeDelta.x * (1f - _nameRect.pivot.x);
                float distLeft = _distRect.anchoredPosition.x - _distRect.sizeDelta.x * _distRect.pivot.x;
                return nameRight > distLeft - 2f;
            }
        }
        public bool HasLevelCrestSprite => _levelBadgeBg != null && _levelBadgeBg.sprite != null;
        public bool HasModernFrameSprite => _ornateFrameOverlay != null && _ornateFrameOverlay.sprite != null;
        public bool HasModernLiquidShader => _hpLiquidMat != null;
        public float DisplayedFrontHpPct => _hpBarModel.Front;
        public float DisplayedGhostHpPct => _hpBarModel.Ghost;
        public bool IsLevelBadgeOnRightSide
        {
            get
            {
                if (_levelBadgeRect == null || _barFrameRect == null) return false;
                float barCenterX = _barFrameRect.anchoredPosition.x + _barFrameRect.sizeDelta.x * 0.5f;
                float crestCenterX = RootWidth + _levelBadgeRect.anchoredPosition.x;
                return _levelBadgeRect.anchorMin.x >= 0.99f && crestCenterX > barCenterX;
            }
        }

        public void SetFocusedAlly(string allyUnitId)
        {
            FocusedAllyUnitId = allyUnitId ?? "";
        }

        public void Initialize(Transform canvasRoot, Font font)
        {
            if (_rootPanel != null) return;
            font = font ?? PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;

            // Container mestre fixo no topo central — 100% transparente (sem caixa/sombra cinza ao fundo!)
            var rootGo = new GameObject("CombatTargetHeaderHud", typeof(RectTransform));
            rootGo.transform.SetParent(canvasRoot, false);
            var rt = (RectTransform)rootGo.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -10f);
            rt.sizeDelta = new Vector2(RootWidth, RootHeight);
            _rootPanel = rootGo;

            // Sub-container de impacto (tremidinha suave + micro-punch orgânico)
            var shakeGo = new GameObject("TargetShakeContainer", typeof(RectTransform));
            shakeGo.transform.SetParent(rootGo.transform, false);
            _shakeContainerRect = (RectTransform)shakeGo.transform;
            _shakeContainerRect.anchorMin = Vector2.zero;
            _shakeContainerRect.anchorMax = Vector2.one;
            _shakeContainerRect.offsetMin = Vector2.zero;
            _shakeContainerRect.offsetMax = Vector2.zero;
            _shakeBaseAnchoredPos = _shakeContainerRect.anchoredPosition;

            // Carrega as novas artes limpas e modernas (moldura 9-slice + brasão exclusivo de nível)
            _modernFrameSprite = LoadModernFrameSprite();
            _levelCrestSprite = LoadLevelCrestSprite();

            // 1. Retrato circular opcional à esquerda (nunca colide com o nível, que agora fica na direita!)
            var portraitGo = new GameObject("TargetPortrait", typeof(RectTransform), typeof(Image), typeof(Mask));
            portraitGo.transform.SetParent(_shakeContainerRect, false);
            _targetPortraitRt = (RectTransform)portraitGo.transform;
            _targetPortraitRt.anchorMin = new Vector2(0f, 1f);
            _targetPortraitRt.anchorMax = new Vector2(0f, 1f);
            _targetPortraitRt.pivot = new Vector2(0.5f, 0.5f);
            _targetPortraitRt.anchoredPosition = new Vector2(-10f, BarTopOffset - NormalBarHeight * 0.5f);
            _targetPortraitRt.sizeDelta = new Vector2(52f, 52f);
            _targetPortraitMask = portraitGo.GetComponent<Image>();
            _targetPortraitMask.sprite = MakeCircleSprite();
            _targetPortraitMask.color = Color.white;
            _targetPortraitMask.raycastTarget = false;
            var mask = portraitGo.GetComponent<Mask>();
            mask.showMaskGraphic = false;

            var picGo = new GameObject("Pic", typeof(RectTransform), typeof(RawImage));
            picGo.transform.SetParent(portraitGo.transform, false);
            Stretch(picGo.transform, 0f, 0f);
            _targetPortrait = picGo.GetComponent<RawImage>();
            _targetPortrait.raycastTarget = false;
            _targetPortrait.color = Color.white;
            portraitGo.SetActive(false);

            // 2. Linha superior limpa e flutuante: Nome da Criatura à esquerda + Distância à direita (ZERO sobreposição!)
            var nameGo = new GameObject("TargetName", typeof(RectTransform));
            nameGo.transform.SetParent(_shakeContainerRect, false);
            _nameRect = (RectTransform)nameGo.transform;
            _nameRect.anchorMin = new Vector2(0f, 1f);
            _nameRect.anchorMax = new Vector2(0f, 1f);
            _nameRect.pivot = new Vector2(0f, 1f);
            _nameRect.anchoredPosition = new Vector2(NormalBarLeft + 10f, -1f);
            _nameRect.sizeDelta = new Vector2(NormalBarWidth - 96f, 24f);
            _nameText = CreateLabel(nameGo.transform, "NameTxt", "Alvo", font, 16, TextAnchor.MiddleLeft, new Color(1.0f, 0.90f, 0.84f));
            _nameText.fontStyle = FontStyle.Bold;
            _nameText.resizeTextForBestFit = true;
            _nameText.resizeTextMinSize = 11;
            _nameText.resizeTextMaxSize = 16;
            _nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _nameText.verticalOverflow = VerticalWrapMode.Truncate;
            AddCrispTextContour(_nameText.gameObject, 1.15f);

            var distGo = new GameObject("TargetDistance", typeof(RectTransform));
            distGo.transform.SetParent(_shakeContainerRect, false);
            _distRect = (RectTransform)distGo.transform;
            _distRect.anchorMin = new Vector2(0f, 1f);
            _distRect.anchorMax = new Vector2(0f, 1f);
            _distRect.pivot = new Vector2(1f, 1f);
            _distRect.anchoredPosition = new Vector2(NormalBarLeft + NormalBarWidth - 6f, -3f);
            _distRect.sizeDelta = new Vector2(74f, 20f);
            _distText = CreateLabel(distGo.transform, "DistTxt", "0,0m", font, 12, TextAnchor.MiddleRight, new Color(0.88f, 0.94f, 1.00f, 0.96f));
            _distText.fontStyle = FontStyle.Bold;
            _distText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _distText.verticalOverflow = VerticalWrapMode.Truncate;
            AddCrispTextContour(_distText.gameObject, 0.95f);

            // 3. Barra Principal de HP — mais grossa, moderna, com cavidade mascarada e shader líquido suave
            var barFrame = new GameObject("HpBarFrame", typeof(RectTransform));
            barFrame.transform.SetParent(_shakeContainerRect, false);
            _barFrameRect = (RectTransform)barFrame.transform;
            _barFrameRect.anchorMin = new Vector2(0f, 1f);
            _barFrameRect.anchorMax = new Vector2(0f, 1f);
            _barFrameRect.pivot = new Vector2(0f, 1f);
            _barFrameRect.anchoredPosition = new Vector2(NormalBarLeft, BarTopOffset);
            _barFrameRect.sizeDelta = new Vector2(NormalBarWidth, NormalBarHeight);

            // Cavidade interna recortada exatamente na janela transparente da moldura 9-slice
            var maskHost = new GameObject("BarMaskHost", typeof(RectTransform), typeof(RectMask2D));
            maskHost.transform.SetParent(barFrame.transform, false);
            _barMaskHostRect = (RectTransform)maskHost.transform;
            _barMaskHostRect.anchorMin = Vector2.zero;
            _barMaskHostRect.anchorMax = Vector2.one;
            ApplyBarCavityInsets(NormalBarWidth, NormalBarHeight);

            // Fallback limpo (usado automaticamente se o shader não carregar em ambiente headless)
            var fallbackBg = new GameObject("FallbackTrough", typeof(RectTransform), typeof(Image));
            fallbackBg.transform.SetParent(maskHost.transform, false);
            Stretch(fallbackBg.transform, 0f, 0f);
            var fbImg = fallbackBg.GetComponent<Image>();
            fbImg.color = NormalTrough;
            fbImg.raycastTarget = false;

            var trailGo = new GameObject("DamageTrailFill", typeof(RectTransform), typeof(Image));
            trailGo.transform.SetParent(maskHost.transform, false);
            Stretch(trailGo.transform, 0f, 0f);
            _damageTrailImage = trailGo.GetComponent<Image>();
            _damageTrailImage.sprite = HudUiKit.WhiteSprite;
            _damageTrailImage.color = NormalGhost;
            _damageTrailImage.type = Image.Type.Filled;
            _damageTrailImage.fillMethod = Image.FillMethod.Horizontal;
            _damageTrailImage.fillAmount = 1f;
            _damageTrailImage.raycastTarget = false;

            var fillGo = new GameObject("HpFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(maskHost.transform, false);
            Stretch(fillGo.transform, 0f, 0f);
            _hpFillImage = fillGo.GetComponent<Image>();
            _hpFillImage.sprite = HudUiKit.WhiteSprite;
            _hpFillImage.color = NormalPrimary;
            _hpFillImage.type = Image.Type.Filled;
            _hpFillImage.fillMethod = Image.FillMethod.Horizontal;
            _hpFillImage.fillAmount = 1f;
            _hpFillImage.raycastTarget = false;

            // Camada principal moderna com shader fluido/suave (UI/TargetVitalBarModern)
            var liquidGo = new GameObject("ModernLiquidFill", typeof(RectTransform), typeof(Image));
            liquidGo.transform.SetParent(maskHost.transform, false);
            Stretch(liquidGo.transform, 0f, 0f);
            _hpLiquidImage = liquidGo.GetComponent<Image>();
            _hpLiquidImage.sprite = HudUiKit.WhiteSprite;
            _hpLiquidImage.type = Image.Type.Simple;
            _hpLiquidImage.color = Color.white;
            _hpLiquidImage.raycastTarget = false;

            _hpLiquidMat = CreateModernBarMaterial();
            if (_hpLiquidMat != null)
            {
                _hpLiquidImage.material = _hpLiquidMat;
                // O shader já desenha cavidade + trilha fantasma + líquido + flash com recorte chanfrado limpo!
                fbImg.enabled = false;
                _damageTrailImage.enabled = false;
                _hpFillImage.enabled = false;
            }
            else
            {
                _hpLiquidImage.gameObject.SetActive(false);
            }

            // Overlay sutil de impacto para fallback sem shader
            var flashGo = new GameObject("HitFlashOverlay", typeof(RectTransform), typeof(Image));
            flashGo.transform.SetParent(maskHost.transform, false);
            Stretch(flashGo.transform, 0f, 0f);
            _hitFlashOverlayImage = flashGo.GetComponent<Image>();
            _hitFlashOverlayImage.color = new Color(1f, 0.96f, 0.88f, 0f);
            _hitFlashOverlayImage.raycastTarget = false;
            if (_hpLiquidMat != null)
                _hitFlashOverlayImage.enabled = false;

            // Moldura moderna 9-slice envolvendo a cavidade sem cortar nem esticar os chanfros laterais
            var artGo = new GameObject("OrnateModernFrame", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(barFrame.transform, false);
            Stretch(artGo.transform, 0f, 0f);
            _ornateFrameOverlay = artGo.GetComponent<Image>();
            _ornateFrameOverlay.raycastTarget = false;
            if (_modernFrameSprite != null)
            {
                _ornateFrameOverlay.sprite = _modernFrameSprite;
                _ornateFrameOverlay.type = Image.Type.Sliced;
                _ornateFrameOverlay.pixelsPerUnitMultiplier = FrameNativeHeight / NormalBarHeight;
                _ornateFrameOverlay.color = Color.white;
            }
            else
            {
                _ornateFrameOverlay.color = new Color(0.18f, 0.20f, 0.24f, 0.92f);
            }

            // Números de HP centralizados dentro da barra grossa (alta legibilidade, zero overflow)
            var numGo = new GameObject("HpNumHost", typeof(RectTransform));
            numGo.transform.SetParent(barFrame.transform, false);
            var numRt = (RectTransform)numGo.transform;
            numRt.anchorMin = Vector2.zero;
            numRt.anchorMax = Vector2.one;
            numRt.offsetMin = new Vector2(14f, 2f);
            numRt.offsetMax = new Vector2(-14f, -2f);
            _hpNumbersText = CreateLabel(numGo.transform, "HpNumTxt", "", font, 13, TextAnchor.MiddleCenter, new Color(1f, 0.99f, 0.97f, 0.98f));
            _hpNumbersText.fontStyle = FontStyle.Bold;
            _hpNumbersText.resizeTextForBestFit = true;
            _hpNumbersText.resizeTextMinSize = 10;
            _hpNumbersText.resizeTextMaxSize = 13;
            _hpNumbersText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hpNumbersText.verticalOverflow = VerticalWrapMode.Truncate;
            AddCrispTextContour(_hpNumbersText.gameObject, 1.15f);

            // 4. Brasão Exclusivo de Nível da Criatura — NO LADO DIREITO da barra!
            var badgeGo = new GameObject("LevelBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(_shakeContainerRect, false);
            _levelBadgeRect = (RectTransform)badgeGo.transform;
            _levelBadgeRect.anchorMin = new Vector2(1f, 1f);
            _levelBadgeRect.anchorMax = new Vector2(1f, 1f);
            _levelBadgeRect.pivot = new Vector2(0.5f, 0.5f);
            _levelBadgeRect.anchoredPosition = new Vector2(-56f, BarTopOffset - NormalBarHeight * 0.5f);
            _levelBadgeRect.sizeDelta = new Vector2(60f, 60f);

            _levelBadgeBg = badgeGo.GetComponent<Image>();
            _levelBadgeBg.raycastTarget = false;
            if (_levelCrestSprite != null)
            {
                _levelBadgeBg.sprite = _levelCrestSprite;
                _levelBadgeBg.preserveAspect = true;
                _levelBadgeBg.color = Color.white;
            }
            else
            {
                _levelBadgeBg.color = new Color(0.11f, 0.13f, 0.18f, 0.96f);
                var fallbackOutline = badgeGo.AddComponent<Outline>();
                fallbackOutline.effectColor = new Color(0.84f, 0.72f, 0.44f, 0.95f);
                fallbackOutline.effectDistance = new Vector2(1.4f, -1.4f);
            }

            // Micro-rótulo "NV" no topo interno do brasão
            var lvCapGo = new GameObject("LvCaption", typeof(RectTransform));
            lvCapGo.transform.SetParent(badgeGo.transform, false);
            var lvCapRt = (RectTransform)lvCapGo.transform;
            lvCapRt.anchorMin = new Vector2(0.15f, 0.62f);
            lvCapRt.anchorMax = new Vector2(0.85f, 0.84f);
            lvCapRt.offsetMin = Vector2.zero;
            lvCapRt.offsetMax = Vector2.zero;
            _levelCaptionText = CreateLabel(lvCapGo.transform, "LvCapTxt", "NV", font, 8, TextAnchor.MiddleCenter, new Color(0.88f, 0.78f, 0.54f, 0.92f));
            _levelCaptionText.fontStyle = FontStyle.Bold;

            // Número do nível centralizado com destaque cristalino dentro do brasão
            var lvValGo = new GameObject("LvValueHost", typeof(RectTransform));
            lvValGo.transform.SetParent(badgeGo.transform, false);
            var lvValRt = (RectTransform)lvValGo.transform;
            lvValRt.anchorMin = new Vector2(0.10f, 0.16f);
            lvValRt.anchorMax = new Vector2(0.90f, 0.68f);
            lvValRt.offsetMin = Vector2.zero;
            lvValRt.offsetMax = Vector2.zero;
            _levelBadgeText = CreateLabel(lvValGo.transform, "LvTxt", "1", font, 17, TextAnchor.MiddleCenter, new Color(1.00f, 0.97f, 0.88f));
            _levelBadgeText.fontStyle = FontStyle.Bold;
            AddCrispTextContour(_levelBadgeText.gameObject, 1.0f);

            // Estrela dourada de Chefe coroando o topo do brasão quando isBoss == true
            var starGo = new GameObject("BossStar", typeof(RectTransform));
            starGo.transform.SetParent(badgeGo.transform, false);
            var strt = (RectTransform)starGo.transform;
            strt.anchorMin = new Vector2(0.5f, 1f);
            strt.anchorMax = new Vector2(0.5f, 1f);
            strt.pivot = new Vector2(0.5f, 0.25f);
            strt.anchoredPosition = new Vector2(0f, 3f);
            strt.sizeDelta = new Vector2(24f, 22f);
            _bossStarText = CreateLabel(starGo.transform, "StarTxt", "★", font, 15, TextAnchor.MiddleCenter, new Color(1.0f, 0.82f, 0.30f));
            AddCrispTextContour(_bossStarText.gameObject, 1.0f);
            starGo.SetActive(false);

            // 5. Barra AAA de Habilidade / Cast do Monstro (moldura cósmica + ícone dedicado da skill + barra luminosa)
            _telegraphBarBg = new GameObject("TelegraphBar", typeof(RectTransform), typeof(Image));
            _telegraphBarBg.transform.SetParent(_shakeContainerRect, false);
            _telegraphBarRect = (RectTransform)_telegraphBarBg.transform;
            _telegraphBarRect.anchorMin = new Vector2(0f, 1f);
            _telegraphBarRect.anchorMax = new Vector2(0f, 1f);
            _telegraphBarRect.pivot = new Vector2(0f, 1f);
            _telegraphBarRect.anchoredPosition = new Vector2(NormalBarLeft + 34f, BarTopOffset - NormalBarHeight - 4f);
            _telegraphBarRect.sizeDelta = new Vector2(NormalBarWidth - 68f, 22f);
            var tbImg = _telegraphBarBg.GetComponent<Image>();
            tbImg.color = new Color(0.05f, 0.04f, 0.08f, 0.94f);
            tbImg.raycastTarget = false;
            var tbOut = _telegraphBarBg.AddComponent<Outline>();
            tbOut.effectColor = new Color(0.42f, 0.92f, 0.68f, 0.72f);
            tbOut.effectDistance = new Vector2(1f, -1f);

            var tfGo = new GameObject("TelegraphFill", typeof(RectTransform), typeof(Image));
            tfGo.transform.SetParent(_telegraphBarBg.transform, false);
            Stretch(tfGo.transform, 2f, 2f);
            _telegraphFillImage = tfGo.GetComponent<Image>();
            _telegraphFillImage.sprite = HudUiKit.WhiteSprite;
            _telegraphFillImage.color = new Color(1.0f, 0.72f, 0.18f, 0.96f);
            _telegraphFillImage.type = Image.Type.Filled;
            _telegraphFillImage.fillMethod = Image.FillMethod.Horizontal;
            _telegraphFillImage.raycastTarget = false;

            // Moldura personalizada AAA sobre a barra de conjuração (troca dinamicamente entre Vael-Mora e Caverna)
            var defaultFrameSp = LoadCastFrameSprite(CastBarFrameResource) ?? LoadCastFrameSprite(VaelMoraCastBarFrameResource);
            if (defaultFrameSp != null)
            {
                var cfGo = new GameObject("TelegraphCastFrame", typeof(RectTransform), typeof(Image));
                cfGo.transform.SetParent(_telegraphBarBg.transform, false);
                var cfrt = (RectTransform)cfGo.transform;
                cfrt.anchorMin = Vector2.zero;
                cfrt.anchorMax = Vector2.one;
                cfrt.offsetMin = new Vector2(-34f, -11f);
                cfrt.offsetMax = new Vector2(34f, 11f);
                _telegraphFrameOverlay = cfGo.GetComponent<Image>();
                _telegraphFrameOverlay.sprite = defaultFrameSp;
                _telegraphFrameOverlay.type = Image.Type.Simple;
                _telegraphFrameOverlay.preserveAspect = false;
                _telegraphFrameOverlay.raycastTarget = false;
                _activeCastFramePath = CastBarFrameResource;
                tbOut.enabled = false;
            }

            // Medalhão quadrado com ícone 2D da habilidade do monstro acoplado à esquerda da barra de cast
            _telegraphIconRoot = new GameObject("TelegraphSkillIcon", typeof(RectTransform), typeof(Image));
            _telegraphIconRoot.transform.SetParent(_telegraphBarBg.transform, false);
            var icRt = (RectTransform)_telegraphIconRoot.transform;
            icRt.anchorMin = new Vector2(0f, 0.5f);
            icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(1f, 0.5f);
            icRt.anchoredPosition = new Vector2(-10f, 0f);
            icRt.sizeDelta = new Vector2(30f, 30f);
            var icBg = _telegraphIconRoot.GetComponent<Image>();
            icBg.color = new Color(0.06f, 0.08f, 0.12f, 0.96f);
            icBg.raycastTarget = false;
            var icOut = _telegraphIconRoot.AddComponent<Outline>();
            icOut.effectColor = new Color(0.45f, 0.96f, 0.68f, 0.92f);
            icOut.effectDistance = new Vector2(1.2f, -1.2f);
            var icRawGo = new GameObject("Tex", typeof(RectTransform), typeof(RawImage));
            icRawGo.transform.SetParent(_telegraphIconRoot.transform, false);
            Stretch(icRawGo.transform, 1f, 1f);
            _telegraphIconImg = icRawGo.GetComponent<RawImage>();
            _telegraphIconImg.raycastTarget = false;
            _telegraphIconRoot.SetActive(false);

            _telegraphLabelText = CreateLabel(_telegraphBarBg.transform, "TelegraphTxt", "", font, 11, TextAnchor.MiddleCenter, Color.white);
            _telegraphLabelText.fontStyle = FontStyle.Bold;
            AddCrispTextContour(_telegraphLabelText.gameObject, 1.0f);
            _telegraphBarBg.SetActive(false);

            // 6. Fileira AAA de ícones de Debuffs logo abaixo da barra de vida (com aro elemental + contador nítido no rodapé)
            var badgesRow = new GameObject("DebuffSquareBadgesRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            badgesRow.transform.SetParent(_shakeContainerRect, false);
            _debuffRowRect = (RectTransform)badgesRow.transform;
            _debuffRowRect.anchorMin = new Vector2(0f, 1f);
            _debuffRowRect.anchorMax = new Vector2(0f, 1f);
            _debuffRowRect.pivot = new Vector2(0.5f, 1f);
            _debuffRowRect.anchoredPosition = new Vector2(NormalBarLeft + NormalBarWidth * 0.5f, BarTopOffset - NormalBarHeight - 6f);
            _debuffRowRect.sizeDelta = new Vector2(316f, 30f);
            var bhl = badgesRow.GetComponent<HorizontalLayoutGroup>();
            bhl.spacing = 6f;
            bhl.childAlignment = TextAnchor.MiddleCenter;
            bhl.childControlWidth = false;
            bhl.childControlHeight = false;

            for (int i = 0; i < EnemyCombatBarRules.MaxHeaderDebuffSlots; i++)
            {
                var sq = new GameObject($"DebuffSq_{i}", typeof(RectTransform), typeof(Image));
                sq.transform.SetParent(badgesRow.transform, false);
                var sqrt = (RectTransform)sq.transform;
                sqrt.sizeDelta = new Vector2(28f, 28f);
                var sqBg = sq.GetComponent<Image>();
                sqBg.color = new Color(0.05f, 0.04f, 0.09f, 0.94f);
                sqBg.raycastTarget = false;
                var sqOut = sq.AddComponent<Outline>();
                sqOut.effectColor = new Color(0.86f, 0.34f, 0.36f, 0.92f);
                sqOut.effectDistance = new Vector2(1.35f, -1.35f);

                var icGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icGo.transform.SetParent(sq.transform, false);
                Stretch(icGo.transform, 1.5f, 1.5f);
                var rImg = icGo.GetComponent<RawImage>();
                rImg.raycastTarget = false;

                // Faixa escura sutil no rodapé do ícone para o tempo restante não obstruir a arte do debuff
                var pillGo = new GameObject("TimerStrip", typeof(RectTransform), typeof(Image));
                pillGo.transform.SetParent(sq.transform, false);
                var pillRt = (RectTransform)pillGo.transform;
                pillRt.anchorMin = new Vector2(0f, 0f);
                pillRt.anchorMax = new Vector2(1f, 0f);
                pillRt.pivot = new Vector2(0.5f, 0f);
                pillRt.anchoredPosition = Vector2.zero;
                pillRt.sizeDelta = new Vector2(0f, 12f);
                var pillImg = pillGo.GetComponent<Image>();
                pillImg.color = new Color(0.02f, 0.02f, 0.05f, 0.80f);
                pillImg.raycastTarget = false;

                var tmTxt = CreateLabel(pillGo.transform, "Sec", "", font, 10, TextAnchor.MiddleCenter, Color.white);
                tmTxt.fontStyle = FontStyle.Bold;
                AddCrispTextContour(tmTxt.gameObject, 0.85f);

                sq.SetActive(false);
                _statusSquareSlots.Add(new StatusSquareSlot
                {
                    Root = sq,
                    BorderBg = sqBg,
                    FrameOutline = sqOut,
                    IconImg = rImg,
                    TimerPillBg = pillImg,
                    TimerText = tmTxt
                });
            }

            // Linha de nomes/tempos dos debuffs ativos (ou sinergias da Arena) logo abaixo dos ícones
            var stGo = new GameObject("DebuffSummary", typeof(RectTransform));
            stGo.transform.SetParent(_shakeContainerRect, false);
            _statusSummaryRect = (RectTransform)stGo.transform;
            _statusSummaryRect.anchorMin = new Vector2(0f, 1f);
            _statusSummaryRect.anchorMax = new Vector2(0f, 1f);
            _statusSummaryRect.pivot = new Vector2(0.5f, 1f);
            _statusSummaryRect.anchoredPosition = new Vector2(NormalBarLeft + NormalBarWidth * 0.5f, BarTopOffset - NormalBarHeight - 38f);
            _statusSummaryRect.sizeDelta = new Vector2(540f, 20f);
            _statusSummaryText = CreateLabel(stGo.transform, "StatusTxt", "", font, 11, TextAnchor.MiddleCenter, new Color(0.92f, 0.96f, 1.0f));
            _statusSummaryText.fontStyle = FontStyle.Bold;
            AddCrispTextContour(_statusSummaryText.gameObject, 0.95f);

            // 7. Mini-Painel "Alvo do Alvo" (Target-of-Target / Aliado Focado) à direita do brasão de nível
            BuildTargetOfTargetPanel(rootGo.transform, font);

            _curLiquidPrimary = NormalPrimary;
            _curLiquidDeep = NormalDeep;
            _curLiquidHi = NormalHi;
            PushTargetShaderColors(NormalPrimary, NormalDeep, NormalHi, NormalGhost, NormalTrough);

            _rootPanel.SetActive(false);
        }

        private void BuildTargetOfTargetPanel(Transform parent, Font font)
        {
            // Painel flutuante limpo do aliado focado/aggro (sem caixa escura pesada, em azul-safira moderno)
            _totPanel = new GameObject("FocusedAllyBluePanel", typeof(RectTransform));
            _totPanel.transform.SetParent(parent, false);
            var trt = (RectTransform)_totPanel.transform;
            trt.anchorMin = new Vector2(1f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(8f, -12f);
            trt.sizeDelta = new Vector2(214f, 54f);

            // Nome do aliado em azul-celeste nítido flutuando acima da barra
            var nameGo = new GameObject("TotName", typeof(RectTransform));
            nameGo.transform.SetParent(_totPanel.transform, false);
            var nrt = (RectTransform)nameGo.transform;
            nrt.anchorMin = new Vector2(0f, 1f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.pivot = new Vector2(0f, 1f);
            nrt.anchoredPosition = new Vector2(6f, 0f);
            nrt.sizeDelta = new Vector2(-42f, 20f);
            _totNameText = CreateLabel(nameGo.transform, "TotNameTxt", "Aliado", font, 13, TextAnchor.MiddleLeft, AllyBlueNameColor);
            _totNameText.fontStyle = FontStyle.Bold;
            AddCrispTextContour(_totNameText.gameObject, 1.0f);

            // Escudinho discreto ao lado do nome
            var crestGo = new GameObject("TotCenterCrest", typeof(RectTransform));
            crestGo.transform.SetParent(_totPanel.transform, false);
            var crt = (RectTransform)crestGo.transform;
            crt.anchorMin = new Vector2(1f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 1f);
            crt.anchoredPosition = new Vector2(-36f, -1f);
            crt.sizeDelta = new Vector2(20f, 20f);
            _totCrestBadgeText = CreateLabel(crestGo.transform, "CrestGlyph", "✦", font, 11, TextAnchor.MiddleCenter, AllyBlueNameColor);
            AddCrispTextContour(_totCrestBadgeText.gameObject, 0.9f);

            // Barra de Vida AZUL moderna do aliado focado
            var barBg = new GameObject("TotHpBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(_totPanel.transform, false);
            var bgrt = (RectTransform)barBg.transform;
            bgrt.anchorMin = new Vector2(0f, 1f);
            bgrt.anchorMax = new Vector2(1f, 1f);
            bgrt.pivot = new Vector2(0f, 1f);
            bgrt.anchoredPosition = new Vector2(4f, -22f);
            bgrt.sizeDelta = new Vector2(-34f, 22f);
            var totBgImg = barBg.GetComponent<Image>();
            totBgImg.color = AllyTrough;
            totBgImg.raycastTarget = false;
            var barOut = barBg.AddComponent<Outline>();
            barOut.effectColor = AllyBlueBorder;
            barOut.effectDistance = new Vector2(1.1f, -1.1f);

            var trail = new GameObject("TotHpTrail", typeof(RectTransform), typeof(Image));
            trail.transform.SetParent(barBg.transform, false);
            Stretch(trail.transform, 1f, 1f);
            _totHpTrailImage = trail.GetComponent<Image>();
            _totHpTrailImage.sprite = HudUiKit.WhiteSprite;
            _totHpTrailImage.color = AllyBlueGhost;
            _totHpTrailImage.type = Image.Type.Filled;
            _totHpTrailImage.fillMethod = Image.FillMethod.Horizontal;
            _totHpTrailImage.fillAmount = 1f;
            _totHpTrailImage.raycastTarget = false;

            var fill = new GameObject("TotHpFill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(barBg.transform, false);
            Stretch(fill.transform, 1f, 1f);
            _totHpFillImage = fill.GetComponent<Image>();
            _totHpFillImage.sprite = HudUiKit.WhiteSprite;
            _totHpFillImage.color = AllyBlueBarColor;
            _totHpFillImage.type = Image.Type.Filled;
            _totHpFillImage.fillMethod = Image.FillMethod.Horizontal;
            _totHpFillImage.fillAmount = 1f;
            _totHpFillImage.raycastTarget = false;

            var totLiqGo = new GameObject("TotModernLiquid", typeof(RectTransform), typeof(Image));
            totLiqGo.transform.SetParent(barBg.transform, false);
            Stretch(totLiqGo.transform, 1f, 1f);
            _totLiquidImage = totLiqGo.GetComponent<Image>();
            _totLiquidImage.sprite = HudUiKit.WhiteSprite;
            _totLiquidImage.type = Image.Type.Simple;
            _totLiquidImage.color = Color.white;
            _totLiquidImage.raycastTarget = false;
            _totLiquidMat = CreateModernBarMaterial();
            if (_totLiquidMat != null)
            {
                _totLiquidImage.material = _totLiquidMat;
                _totLiquidMat.SetColor(IdBgColor, AllyTrough);
                _totLiquidMat.SetColor(IdLiquidColor, AllyBlueBarColor);
                _totLiquidMat.SetColor(IdLiquidDeep, AllyBlueDeep);
                _totLiquidMat.SetColor(IdLiquidHi, AllyBlueHi);
                _totLiquidMat.SetColor(IdGhostColor, AllyBlueGhost);
                _totLiquidMat.SetFloat(IdRectAspect, 8.5f);
                _totHpTrailImage.enabled = false;
                _totHpFillImage.enabled = false;
            }
            else
            {
                _totLiquidImage.gameObject.SetActive(false);
            }

            var flash = new GameObject("TotHitFlash", typeof(RectTransform), typeof(Image));
            flash.transform.SetParent(barBg.transform, false);
            Stretch(flash.transform, 0f, 0f);
            _totHitFlashOverlay = flash.GetComponent<Image>();
            _totHitFlashOverlay.color = new Color(0.85f, 0.98f, 1f, 0f);
            _totHitFlashOverlay.raycastTarget = false;
            if (_totLiquidMat != null)
                _totHitFlashOverlay.enabled = false;

            _totHpNumbersText = CreateLabel(barBg.transform, "TotHpNum", "", font, 11, TextAnchor.MiddleCenter, Color.white);
            _totHpNumbersText.fontStyle = FontStyle.Bold;
            AddCrispTextContour(_totHpNumbersText.gameObject, 0.95f);

            // Mini brasão de nível do aliado também à direita (coerente com o alvo!)
            var lvGo = new GameObject("TotLvBadge", typeof(RectTransform), typeof(Image));
            lvGo.transform.SetParent(_totPanel.transform, false);
            var lrt = (RectTransform)lvGo.transform;
            lrt.anchorMin = new Vector2(1f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = new Vector2(-15f, -33f);
            lrt.sizeDelta = new Vector2(34f, 34f);
            var lvImg = lvGo.GetComponent<Image>();
            lvImg.raycastTarget = false;
            if (_levelCrestSprite != null)
            {
                lvImg.sprite = _levelCrestSprite;
                lvImg.preserveAspect = true;
                lvImg.color = new Color(0.76f, 0.92f, 1.0f, 1f);
            }
            else
            {
                lvImg.color = new Color(0.08f, 0.14f, 0.24f, 0.96f);
                var lvOut = lvGo.AddComponent<Outline>();
                lvOut.effectColor = AllyBlueBorder;
                lvOut.effectDistance = new Vector2(1f, -1f);
            }
            _totLevelText = CreateLabel(lvGo.transform, "TotLv", "1", font, 11, TextAnchor.MiddleCenter, Color.white);
            _totLevelText.fontStyle = FontStyle.Bold;
            AddCrispTextContour(_totLevelText.gameObject, 0.9f);

            _totPanel.SetActive(false);
        }

        private void ApplyBarCavityInsets(float barWidth, float barHeight)
        {
            if (_barMaskHostRect == null) return;
            float scale = barHeight / FrameNativeHeight;
            float inL = CavityInsetL * scale;
            float inR = CavityInsetR * scale;
            float inT = CavityInsetT * scale;
            float inB = CavityInsetB * scale;
            _barMaskHostRect.offsetMin = new Vector2(inL, inB);
            _barMaskHostRect.offsetMax = new Vector2(-inR, -inT);

            if (_hpLiquidMat != null)
            {
                float innerW = Mathf.Max(8f, barWidth - inL - inR);
                float innerH = Mathf.Max(4f, barHeight - inT - inB);
                _hpLiquidMat.SetFloat(IdRectAspect, innerW / innerH);
            }
        }

        private void ApplyTargetLayoutGeometry(bool isBoss, bool telegraphVisible)
        {
            float barLeft = isBoss ? BossBarLeft : NormalBarLeft;
            float barWidth = isBoss ? BossBarWidth : NormalBarWidth;
            float barHeight = isBoss ? BossBarHeight : NormalBarHeight;
            float barCenterY = BarTopOffset - barHeight * 0.5f;

            if (_barFrameRect != null)
            {
                _barFrameRect.anchoredPosition = new Vector2(barLeft, BarTopOffset);
                _barFrameRect.sizeDelta = new Vector2(barWidth, barHeight);
                ApplyBarCavityInsets(barWidth, barHeight);
            }

            if (_ornateFrameOverlay != null)
            {
                if (_ornateFrameOverlay.type == Image.Type.Sliced)
                    _ornateFrameOverlay.pixelsPerUnitMultiplier = FrameNativeHeight / barHeight;
                _ornateFrameOverlay.color = isBoss ? new Color(1.08f, 0.96f, 0.80f, 1f) : Color.white;
            }

            if (_levelBadgeRect != null)
            {
                float crestSize = isBoss ? 66f : 60f;
                float barRightEdge = barLeft + barWidth;
                float crestCenterX = barRightEdge + crestSize * 0.36f;
                _levelBadgeRect.anchoredPosition = new Vector2(crestCenterX - RootWidth, barCenterY);
                _levelBadgeRect.sizeDelta = new Vector2(crestSize, crestSize);
            }

            if (_levelBadgeBg != null && _levelCrestSprite != null)
                _levelBadgeBg.color = isBoss ? new Color(1.08f, 0.95f, 0.78f, 1f) : Color.white;

            if (_targetPortraitRt != null)
                _targetPortraitRt.anchoredPosition = new Vector2(barLeft - 30f, barCenterY);

            if (_nameRect != null)
            {
                _nameRect.anchoredPosition = new Vector2(barLeft + 10f, -1f);
                _nameRect.sizeDelta = new Vector2(barWidth - 96f, 24f);
            }

            if (_distRect != null)
                _distRect.anchoredPosition = new Vector2(barLeft + barWidth - 6f, -3f);

            float belowY = BarTopOffset - barHeight - 6f;
            if (_telegraphBarRect != null)
            {
                _telegraphBarRect.anchoredPosition = new Vector2(barLeft + 34f, belowY);
                _telegraphBarRect.sizeDelta = new Vector2(barWidth - 68f, 22f);
            }

            float debuffY = telegraphVisible ? (belowY - 30f) : (belowY - 2f);
            if (_debuffRowRect != null)
                _debuffRowRect.anchoredPosition = new Vector2(barLeft + barWidth * 0.5f, debuffY);

            if (_statusSummaryRect != null)
                _statusSummaryRect.anchoredPosition = new Vector2(barLeft + barWidth * 0.5f, debuffY - 32f);
        }

        /// <summary>
        /// Dispara imediatamente feedback físico suave (tremidinha amortecida + flash localizado na borda + onda líquida).
        /// </summary>
        public void TriggerHitFeedback(int damageAmount, bool isCritical = false)
        {
            _hitShakeDuration = isCritical ? 0.30f : 0.22f;
            _hitShakeTimer = _hitShakeDuration;
            _hitShakeAmplitude = isCritical ? 6.4f : Mathf.Clamp(2.8f + damageAmount * 0.003f, 3.0f, 5.2f);

            _hitFlashDuration = isCritical ? 0.22f : 0.16f;
            _hitFlashTimer = _hitFlashDuration;
            _hitFlashColor = isCritical
                ? new Color(1.0f, 0.90f, 0.48f, 0.85f)
                : new Color(1.0f, 0.96f, 0.90f, 0.72f);

            if (_hitFlashOverlayImage != null && _hitFlashOverlayImage.enabled)
                _hitFlashOverlayImage.color = _hitFlashColor;
        }

        public void RefreshForArena(RealTimeTacticalCombatEngine arena, string leaderUnitId, string selectedTargetId = null)
        {
            if (_rootPanel == null) return;
            if (arena == null)
            {
                _rootPanel.SetActive(false);
                SyncStaticHeaderBounds();
                return;
            }

            var leader = arena.Get(leaderUnitId);
            FFXICombatant target = null;
            if (!string.IsNullOrEmpty(selectedTargetId))
                target = arena.Get(selectedTargetId);
            if ((target == null || !ArenaHpDisplay.IsDisplayedAlive(target) || target.IsPlayerTeam) && leader != null && !string.IsNullOrEmpty(leader.EngagedTargetId))
                target = arena.Get(leader.EngagedTargetId);
            if (target == null || !ArenaHpDisplay.IsDisplayedAlive(target) || target.IsPlayerTeam)
                target = arena.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));

            if (target == null)
            {
                _rootPanel.SetActive(false);
                SyncStaticHeaderBounds();
                return;
            }

            float distM = leader != null ? RealTimeTacticalCombatEngine.Distance2D(leader, target) * PlanetSurfaceRenderer.TileScale : 0f;
            float elevDelta = leader != null ? (target.ElevationY - leader.ElevationY) : 0f;
            bool isBoss = target.MaxHp >= 10000 || target.HasTailSpikeFlail || (!string.IsNullOrEmpty(target.Name) && (target.Name.Contains("Chefe") || target.Name.Contains("Colosso") || target.Name.Contains("Hidra") || target.Name.Contains("Wyrm") || target.Name.Contains("Arquiteto")));

            FFXICombatant allyToShow = null;
            if (!string.IsNullOrEmpty(FocusedAllyUnitId))
                allyToShow = arena.Get(FocusedAllyUnitId);
            if (allyToShow == null || !allyToShow.IsPlayerTeam || !allyToShow.IsAlive)
            {
                string topHateId = target.Enmity != null
                    ? target.Enmity.GetTopHateUnitId(id =>
                    {
                        var u = arena.Get(id);
                        return u != null && u.IsPlayerTeam && u.IsAlive;
                    })
                    : null;
                allyToShow = !string.IsNullOrEmpty(topHateId) ? arena.Get(topHateId) : null;
                if (allyToShow == null || !allyToShow.IsPlayerTeam || !allyToShow.IsAlive)
                {
                    if (leader != null && leader.IsPlayerTeam && leader.IsAlive)
                        allyToShow = leader;
                    else
                        allyToShow = arena.Combatants.Find(c => c != null && c.IsPlayerTeam && c.IsAlive);
                }
            }

            string allyId = allyToShow != null ? allyToShow.UnitId : null;
            string aggroName = allyToShow != null ? allyToShow.Name : null;
            int aggroLv = allyToShow != null ? Mathf.Max(1, allyToShow.Level) : 1;
            int allyCurHp = allyToShow != null ? allyToShow.CurrentHp : 0;
            int allyMaxHp = allyToShow != null ? Math.Max(1, allyToShow.MaxHp) : 1;

            bool showTelegraph = target.ActiveTelegraph != null && target.ActiveTelegraph.RemainingSeconds > 0f && target.ActiveTelegraph.Skill != null;
            ApplyCoreTargetVisuals(target.UnitId, target.Name, Mathf.Max(1, target.Level), ArenaHpDisplay.Displayed(target), target.MaxHp, distM, elevDelta, isBoss,
                allyId, aggroName, aggroLv, allyCurHp, allyMaxHp, showTelegraph);

            if (showTelegraph)
            {
                var teleSkill = target.ActiveTelegraph.Skill;
                _telegraphBarBg.SetActive(true);
                float totalSec = Mathf.Max(0.2f, teleSkill.TelegraphSeconds);
                float castPct = 1f - Mathf.Clamp01(target.ActiveTelegraph.RemainingSeconds / totalSec);
                _telegraphFillImage.fillAmount = castPct;
                Color baseC = ResolveArenaTelegraphColor(teleSkill.Element);
                if (target.ActiveTelegraph.RemainingSeconds <= 0.35f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 24f);
                    baseC = Color.Lerp(baseC, Color.white, 0.32f * pulse);
                }
                _telegraphFillImage.color = baseC;
                _telegraphLabelText.text = $"{teleSkill.DisplayName} ({target.ActiveTelegraph.RemainingSeconds:0.0}s)";

                if (_telegraphIconRoot != null && _telegraphIconImg != null)
                {
                    Texture2D icTex = ResolveArenaTelegraphIconTexture(teleSkill);
                    _telegraphIconRoot.SetActive(icTex != null);
                    if (icTex != null)
                    {
                        _telegraphIconImg.texture = icTex;
                        var icOut = _telegraphIconRoot.GetComponent<Outline>();
                        if (icOut != null) icOut.effectColor = new Color(baseC.r, baseC.g, baseC.b, 0.95f);
                    }
                }
            }
            else
            {
                _telegraphBarBg.SetActive(false);
                if (_telegraphIconRoot != null) _telegraphIconRoot.SetActive(false);
            }

            RefreshStatusSquareBadges(target.Statuses, english: false);

            var tags = new List<string>(4);
            if (target.SkillchainState != null && target.SkillchainState.IsMagicBurstOpen)
                tags.Add("<color=#FFE066>[MAGIC BURST!]</color>");
            if (arena.FieldEntities.HasDetonatableOrbForTeam(true, out _))
                tags.Add("<color=#7CC8FF>[ORBE DETONÁVEL!]</color>");
            if (leader != null && arena.FieldEntities.IsUnitEmpoweredByField(leader, out _))
                tags.Add("<color=#C699FF>[CAMPO +35%!]</color>");

            if (tags.Count > 0)
                _statusSummaryText.text = string.Join("  ", tags);
            else
                _statusSummaryText.text = EnemyCombatBarRules.FormatStatusSummaryRichText(_sortedStatusScratch, maxEntries: 4, english: false);
            SyncStaticHeaderBounds();
        }

        public void RefreshForTacticalCombat(TacticalCombatEngine combat, string selectedEnemyId = null, string activeAllyId = null)
        {
            if (_rootPanel == null) return;
            if (combat == null || combat.Units == null)
            {
                _rootPanel.SetActive(false);
                SyncStaticHeaderBounds();
                return;
            }

            CombatUnitState target = null;
            if (!string.IsNullOrEmpty(selectedEnemyId))
                target = combat.Units.Find(u => u.UnitId == selectedEnemyId && !u.IsPlayerTeam && u.IsAlive);
            if (target == null)
                target = combat.Units.Find(u => !u.IsPlayerTeam && u.IsAlive);

            if (target == null)
            {
                _rootPanel.SetActive(false);
                SyncStaticHeaderBounds();
                return;
            }

            CombatUnitState ally = null;
            if (!string.IsNullOrEmpty(FocusedAllyUnitId))
                ally = combat.Units.Find(u => u.UnitId == FocusedAllyUnitId && u.IsPlayerTeam && u.IsAlive);
            if (ally == null)
                ally = combat.Units.Find(u => u.UnitId == activeAllyId && u.IsPlayerTeam && u.IsAlive)
                       ?? combat.Units.Find(u => u.IsPlayerTeam && u.IsAlive);
            float distM = ally != null
                ? Vector2.Distance(new Vector2(ally.Position.X, ally.Position.Z), new Vector2(target.Position.X, target.Position.Z)) * PlanetSurfaceRenderer.TileScale
                : 0f;
            bool isBoss = target.MaxHp >= 500 || target.UnitId.Contains("boss");

            ApplyCoreTargetVisuals(target.UnitId, target.Name, Mathf.Max(1, target.Level), target.CurrentHp, target.MaxHp, distM, 0f, isBoss,
                ally?.UnitId, ally?.Name, ally != null ? Mathf.Max(1, ally.Level) : 1,
                ally != null ? ally.CurrentHp : 0, ally != null ? Math.Max(1, ally.MaxHp) : 1, false);
            _telegraphBarBg.SetActive(false);
            if (_telegraphIconRoot != null) _telegraphIconRoot.SetActive(false);

            RefreshStatusSquareBadges(target.Statuses, english: false);
            _statusSummaryText.text = EnemyCombatBarRules.FormatStatusSummaryRichText(_sortedStatusScratch, maxEntries: 4, english: false);
            SyncStaticHeaderBounds();
        }

        private void RefreshStatusSquareBadges(List<ActiveStatusEffect> statuses, bool english = false)
        {
            ActiveDebuffBadgeCount = 0;
            EnemyCombatBarRules.CollectActiveStatusesForHud(statuses, _sortedStatusScratch, _statusSquareSlots.Count, debuffsOnly: false);

            int count = _sortedStatusScratch.Count;
            if (_debuffRowRect != null)
                _debuffRowRect.gameObject.SetActive(count > 0);

            for (int i = 0; i < count; i++)
            {
                var st = _sortedStatusScratch[i];
                var sq = _statusSquareSlots[i];
                sq.Root.SetActive(true);
                ActiveDebuffBadgeCount++;

                Texture2D tex = LoadDebuffSigilTexture(st.Type);
                sq.IconImg.texture = tex;
                Color rim = AetherStatusVfx3DController.GetDebuffOverheadColor(st.Type);
                bool expiring = st.RemainingSeconds <= 2.0f;
                float rimAlpha = expiring ? (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f))) : 0.96f;

                sq.IconImg.color = tex != null
                    ? new Color(1f, 1f, 1f, expiring ? (0.72f + 0.28f * rimAlpha) : 1f)
                    : new Color(rim.r * 0.60f, rim.g * 0.60f, rim.b * 0.60f, 0.92f);
                sq.BorderBg.color = new Color(rim.r * 0.16f, rim.g * 0.16f, rim.b * 0.16f, 0.95f);
                if (sq.FrameOutline != null)
                    sq.FrameOutline.effectColor = new Color(rim.r, rim.g, rim.b, rimAlpha);

                int secs = Mathf.CeilToInt(Mathf.Max(1f, st.RemainingSeconds));
                sq.TimerText.text = secs + "s";
                sq.TimerText.color = expiring ? new Color(1f, 0.78f, 0.44f, 1f) : Color.white;
            }
            for (int i = count; i < _statusSquareSlots.Count; i++)
                _statusSquareSlots[i].Root.SetActive(false);
        }

        public static Texture2D LoadDebuffSigilTexture(StatusEffectType type)
        {
            if (_debuffHudTexCache.TryGetValue(type, out var cached))
                return cached;
            string low = type.ToString().ToLowerInvariant();
            var tex = StatusEffectIconCatalog.LoadTexture(type)
                   ?? Resources.Load<Texture2D>($"Textures/VFX/Debuffs/sigil_{low}")
                   ?? Resources.Load<Texture2D>($"Textures/UI/StatusEffects/sigil_{low}");
            _debuffHudTexCache[type] = tex;
            return tex;
        }

        public void RefreshForWorldTarget(
            string targetId,
            string targetName,
            int level,
            int currentHp,
            int maxHp,
            float distanceMeters,
            bool isBoss,
            string aggroHolderName = null,
            int aggroHolderLevel = 1,
            float aggroHolderHpPct = 1f,
            List<ActiveStatusEffect> statuses = null,
            string activeCastName = null,
            float activeCastRemaining = 0f,
            float activeCastDuration = 0f,
            string activeCastIconResource = null,
            Color? activeCastColor = null,
            bool english = false)
        {
            if (_rootPanel == null) return;
            if (string.IsNullOrEmpty(targetId) || maxHp <= 0)
            {
                _rootPanel.SetActive(false);
                SyncStaticHeaderBounds();
                return;
            }
            int allyMax = 100;
            int allyCur = Mathf.RoundToInt(Mathf.Clamp01(aggroHolderHpPct) * allyMax);
            bool showCast = !string.IsNullOrEmpty(activeCastName) && activeCastRemaining > 0.01f && activeCastDuration > 0.05f;
            ApplyCoreTargetVisuals(targetId, targetName, Mathf.Max(1, level), currentHp, maxHp, distanceMeters, 0f, isBoss,
                aggroHolderName, aggroHolderName, aggroHolderLevel, allyCur, allyMax, showCast, english);

            if (showCast && _telegraphBarBg != null)
            {
                _telegraphBarBg.SetActive(true);
                float castPct = 1f - Mathf.Clamp01(activeCastRemaining / Mathf.Max(0.1f, activeCastDuration));
                _telegraphFillImage.fillAmount = castPct;
                Color baseC = activeCastColor ?? new Color(1.0f, 0.72f, 0.18f, 0.96f);
                if (activeCastRemaining <= 0.35f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 24f);
                    baseC = Color.Lerp(baseC, Color.white, 0.32f * pulse);
                }
                _telegraphFillImage.color = baseC;
                _telegraphLabelText.text = $"{activeCastName}  ({activeCastRemaining:0.0}s)";

                // Seleciona automaticamente a moldura AAA de Vael-Mora (cristal turquesa/ouro) ou da Caverna
                if (_telegraphFrameOverlay != null)
                {
                    string desiredFrame = VaelMoraMobCombatRules.ResolveCastFrameResource(activeCastIconResource, CastBarFrameResource);
                    if (_activeCastFramePath != desiredFrame)
                    {
                        var sp = LoadCastFrameSprite(desiredFrame) ?? LoadCastFrameSprite(CastBarFrameResource);
                        if (sp != null)
                        {
                            _telegraphFrameOverlay.sprite = sp;
                            _activeCastFramePath = desiredFrame;
                        }
                    }
                }

                if (_telegraphIconRoot != null && _telegraphIconImg != null)
                {
                    Texture2D icTex = LoadCastIconTexture(activeCastIconResource);
                    _telegraphIconRoot.SetActive(icTex != null);
                    if (icTex != null)
                    {
                        _telegraphIconImg.texture = icTex;
                        var icOut = _telegraphIconRoot.GetComponent<Outline>();
                        if (icOut != null) icOut.effectColor = new Color(baseC.r, baseC.g, baseC.b, 0.95f);
                    }
                }
            }
            else if (_telegraphBarBg != null)
            {
                _telegraphBarBg.SetActive(false);
                if (_telegraphIconRoot != null) _telegraphIconRoot.SetActive(false);
            }

            RefreshStatusSquareBadges(statuses, english);
            _statusSummaryText.text = EnemyCombatBarRules.FormatStatusSummaryRichText(_sortedStatusScratch, maxEntries: 4, english: english);
            SyncStaticHeaderBounds();
        }

        private static Sprite LoadCastFrameSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_castFrameSpriteCache.TryGetValue(resourcePath, out var cached) && cached != null) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            var sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            _castFrameSpriteCache[resourcePath] = sp;
            return sp;
        }

        private static Texture2D LoadCastIconTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_castIconTexCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            _castIconTexCache[resourcePath] = tex;
            return tex;
        }

        private static Color ResolveArenaTelegraphColor(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire: return new Color(1.00f, 0.44f, 0.16f, 0.96f);
                case ElementType.Ice:
                case ElementType.Water: return new Color(0.28f, 0.78f, 1.00f, 0.96f);
                case ElementType.Earth: return new Color(0.46f, 0.88f, 0.34f, 0.96f);
                case ElementType.Lightning: return new Color(0.70f, 0.50f, 1.00f, 0.96f);
                case ElementType.Light: return new Color(1.00f, 0.88f, 0.38f, 0.96f);
                case ElementType.Dark:
                case ElementType.Cosmic: return new Color(0.88f, 0.34f, 1.00f, 0.96f);
                default: return new Color(1.00f, 0.72f, 0.18f, 0.96f);
            }
        }

        private static Texture2D ResolveArenaTelegraphIconTexture(MonsterSkillDefinition skill)
        {
            if (skill == null) return null;

            if (!string.IsNullOrEmpty(skill.SkillId))
            {
                var direct = LoadCastIconTexture("Textures/UI/Skills/Monsters/icon_" + skill.SkillId);
                if (direct != null) return direct;
            }

            if (!string.IsNullOrEmpty(skill.VfxCueId))
            {
                var cueTex = LoadCastIconTexture("Textures/UI/Skills/" + skill.VfxCueId);
                if (cueTex != null) return cueTex;
            }

            if (skill.InflictsStatus != StatusEffectType.None)
            {
                var stTex = LoadDebuffSigilTexture(skill.InflictsStatus);
                if (stTex != null) return stTex;
            }

            if (skill.InflictsSelfStatus != StatusEffectType.None)
            {
                var selfTex = LoadDebuffSigilTexture(skill.InflictsSelfStatus);
                if (selfTex != null) return selfTex;
            }

            string elemFallback;
            switch (skill.Element)
            {
                case ElementType.Fire: elemFallback = "Textures/UI/Skills/arc_fire"; break;
                case ElementType.Ice: elemFallback = "Textures/UI/StatusEffects/fx_stop"; break;
                case ElementType.Water: elemFallback = "Textures/UI/StatusEffects/fx_float"; break;
                case ElementType.Earth: elemFallback = "Textures/UI/StatusEffects/fx_poison"; break;
                case ElementType.Lightning: elemFallback = "Textures/UI/Skills/arc_thun"; break;
                case ElementType.Wind: elemFallback = "Textures/UI/Skills/mon_spin"; break;
                case ElementType.Light: elemFallback = "Textures/UI/Skills/lum_holy"; break;
                case ElementType.Dark: elemFallback = "Textures/UI/Skills/arc_death"; break;
                case ElementType.Cosmic: elemFallback = "Textures/UI/StatusEffects/fx_pressagio"; break;
                default: elemFallback = "Textures/UI/Skills/skill_basic_strike"; break;
            }

            return LoadCastIconTexture(elemFallback) ?? LoadCastIconTexture("Textures/UI/Skills/skill_basic_strike");
        }

        private void ApplyCoreTargetVisuals(
            string targetId,
            string targetName,
            int level,
            int currentHp,
            int maxHp,
            float distanceMeters,
            float elevDelta,
            bool isBoss,
            string allyId,
            string aggroName,
            int aggroLv,
            int allyCurHp,
            int allyMaxHp,
            bool telegraphVisible,
            bool english = false)
        {
            _rootPanel.SetActive(true);
            _isBossStyle = isBoss;
            ApplyTargetLayoutGeometry(isBoss, telegraphVisible);

            float hpPct = maxHp > 0 ? Mathf.Clamp01((float)currentHp / maxHp) : 0f;
            bool switchedTarget = _lastTargetId != targetId;
            if (switchedTarget)
            {
                _lastTargetId = targetId;
                _lastTargetHp = currentHp;
                _hpBarModel.Snap(hpPct);
                _hpFxModel.Snap(hpPct);
                _curLiquidPrimary = isBoss ? BossPrimary : (hpPct <= 0.25f ? LowPrimary : NormalPrimary);
                _curLiquidDeep = isBoss ? BossDeep : (hpPct <= 0.25f ? LowDeep : NormalDeep);
                _curLiquidHi = isBoss ? BossHi : (hpPct <= 0.25f ? LowHi : NormalHi);
            }
            else if (_lastTargetHp > currentHp && currentHp >= 0)
            {
                int dmgTaken = _lastTargetHp - currentHp;
                bool bigHit = maxHp > 0 && (float)dmgTaken / maxHp >= 0.08f;
                TriggerHitFeedback(dmgTaken, bigHit);
                _lastTargetHp = currentHp;
                _hpBarModel.SetTarget(hpPct);
            }
            else
            {
                _lastTargetHp = currentHp;
                _hpBarModel.SetTarget(hpPct);
            }

            _levelBadgeText.text = level.ToString();
            _levelBadgeText.fontSize = level >= 100 ? 14 : 17;
            _levelBadgeText.color = isBoss ? new Color(1.00f, 0.88f, 0.44f) : new Color(1.00f, 0.97f, 0.90f);
            if (_levelCaptionText != null)
                _levelCaptionText.color = isBoss ? new Color(1.00f, 0.82f, 0.36f, 0.96f) : new Color(0.84f, 0.78f, 0.62f, 0.90f);

            _nameText.text = EnemyCombatBarRules.FormatBossDisplayName(targetName);
            BindTargetPortrait(targetId, targetName);
            _nameText.color = isBoss ? new Color(1.00f, 0.46f, 0.36f) : new Color(1.00f, 0.88f, 0.82f);

            string elevTag = Mathf.Abs(elevDelta) >= 0.4f ? (elevDelta > 0f ? $" ↑{elevDelta:0.0}m" : $" ↓{Mathf.Abs(elevDelta):0.0}m") : "";
            _distText.text = $"{distanceMeters:0.0}m{elevTag}";
            if (_bossStarText != null) _bossStarText.transform.parent.gameObject.SetActive(isBoss);

            _hpNumbersText.text = EnemyCombatBarRules.FormatBossHpText(currentHp, maxHp, english);

            if (switchedTarget)
            {
                PushTargetShaderColors(_curLiquidPrimary, _curLiquidDeep, _curLiquidHi,
                    isBoss ? BossGhost : NormalGhost, isBoss ? BossTrough : NormalTrough);
                SyncTargetBarVisuals();
            }

            if (_totPanel != null)
            {
                bool showTot = !string.IsNullOrEmpty(aggroName);
                _totPanel.SetActive(showTot);
                if (showTot)
                {
                    float allyPct = allyMaxHp > 0 ? Mathf.Clamp01((float)allyCurHp / allyMaxHp) : 0f;
                    bool switchedAlly = _lastAllyId != allyId;
                    if (switchedAlly)
                    {
                        _lastAllyId = allyId;
                        _lastAllyHp = allyCurHp;
                        _allyBarModel.Snap(allyPct);
                        _allyFxModel.Snap(allyPct);
                    }
                    else if (_lastAllyHp > allyCurHp && allyCurHp >= 0)
                    {
                        _allyHitFlashTimer = 0.20f;
                        _lastAllyHp = allyCurHp;
                        _allyBarModel.SetTarget(allyPct);
                    }
                    else
                    {
                        _lastAllyHp = allyCurHp;
                        _allyBarModel.SetTarget(allyPct);
                    }

                    _totLevelText.text = aggroLv.ToString();
                    _totNameText.text = aggroName;
                    _totNameText.color = AllyBlueNameColor;
                    _totHpFillImage.color = AllyBlueBarColor;
                    if (_totHpNumbersText != null)
                        _totHpNumbersText.text = $"{Mathf.RoundToInt(allyPct * 100f)}%";
                    if (_totCrestBadgeText != null)
                        _totCrestBadgeText.text = !string.IsNullOrEmpty(FocusedAllyUnitId) && FocusedAllyUnitId == allyId ? "★" : "✦";

                    if (switchedAlly)
                        SyncAllyBarVisuals();
                }
            }
        }

        public void Hide()
        {
            if (_rootPanel != null) _rootPanel.SetActive(false);
            SyncStaticHeaderBounds();
        }

        private void Update()
        {
            if (_rootPanel == null || !_rootPanel.activeSelf)
            {
                if (AnyHeaderVisible) SyncStaticHeaderBounds();
                return;
            }
            SyncStaticHeaderBounds();
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            bool cheap = HudUiKit.CheapMotion;

            // 1. Física suave da vida do alvo (queda orgânica + rastro fantasma + menisco/slosh realista)
            _hpBarModel.Cheap = cheap;
            _hpBarModel.Step(dt);
            _hpFxModel.Step(_hpBarModel, dt, cheap);

            // Transição suave de cor conforme o HP cai (normal -> crítico < 25% ou paleta de Boss)
            Color desiredPrimary = _isBossStyle
                ? (_hpBarModel.Front <= 0.25f ? LowPrimary : BossPrimary)
                : (_hpBarModel.Front <= 0.25f ? LowPrimary : NormalPrimary);
            Color desiredDeep = _isBossStyle
                ? (_hpBarModel.Front <= 0.25f ? LowDeep : BossDeep)
                : (_hpBarModel.Front <= 0.25f ? LowDeep : NormalDeep);
            Color desiredHi = _isBossStyle
                ? (_hpBarModel.Front <= 0.25f ? LowHi : BossHi)
                : (_hpBarModel.Front <= 0.25f ? LowHi : NormalHi);

            float colorBlend = 1f - Mathf.Exp(-7.5f * dt);
            _curLiquidPrimary = Color.Lerp(_curLiquidPrimary, desiredPrimary, colorBlend);
            _curLiquidDeep = Color.Lerp(_curLiquidDeep, desiredDeep, colorBlend);
            _curLiquidHi = Color.Lerp(_curLiquidHi, desiredHi, colorBlend);

            PushTargetShaderColors(_curLiquidPrimary, _curLiquidDeep, _curLiquidHi,
                _isBossStyle ? BossGhost : NormalGhost, _isBossStyle ? BossTrough : NormalTrough);
            SyncTargetBarVisuals();

            // 2. Física suave da barra azul do aliado focado
            if (_totPanel != null && _totPanel.activeSelf)
            {
                _allyBarModel.Cheap = cheap;
                _allyBarModel.Step(dt);
                _allyFxModel.Step(_allyBarModel, dt, cheap);
                SyncAllyBarVisuals();
            }

            if (_allyHitFlashTimer > 0f)
            {
                _allyHitFlashTimer = Mathf.Max(0f, _allyHitFlashTimer - dt);
                if (_totHitFlashOverlay != null && _totHitFlashOverlay.enabled)
                {
                    float ap = _allyHitFlashTimer / 0.20f;
                    _totHitFlashOverlay.color = new Color(0.86f, 0.98f, 1.0f, ap * 0.72f);
                }
            }
            else if (_totHitFlashOverlay != null && _totHitFlashOverlay.enabled && _totHitFlashOverlay.color.a > 0f)
            {
                _totHitFlashOverlay.color = new Color(0.86f, 0.98f, 1.0f, 0f);
            }

            // 3. Tremidinha amortecida + micro-punch orgânico no impacto
            if (_shakeContainerRect != null)
            {
                if (_hitShakeTimer > 0f)
                {
                    _hitShakeTimer = Mathf.Max(0f, _hitShakeTimer - dt);
                    float progress = _hitShakeDuration > 0f ? (_hitShakeTimer / _hitShakeDuration) : 0f;
                    float decay = progress * progress;
                    float t = (_hitShakeDuration - _hitShakeTimer) * 54f;
                    float dx = Mathf.Sin(t) * _hitShakeAmplitude * decay;
                    float dy = Mathf.Cos(t * 1.4f) * (_hitShakeAmplitude * 0.40f) * decay;
                    _shakeContainerRect.anchoredPosition = _shakeBaseAnchoredPos + new Vector2(dx, dy);

                    float punch = 1f + 0.018f * decay;
                    _shakeContainerRect.localScale = new Vector3(punch, punch, 1f);
                }
                else
                {
                    _shakeContainerRect.anchoredPosition = _shakeBaseAnchoredPos;
                    _shakeContainerRect.localScale = Vector3.one;
                }
            }

            // 4. Flash de impacto limpo (concentrado na fronteira do dano via shader; fallback suave sem shader)
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
                float p = _hitFlashDuration > 0f ? (_hitFlashTimer / _hitFlashDuration) : 0f;
                if (_hpLiquidMat != null)
                {
                    _hpLiquidMat.SetFloat(IdFlash, Mathf.Max(_hpFxModel.Flash, p));
                }
                else if (_hitFlashOverlayImage != null)
                {
                    Color c = _hitFlashColor;
                    c.a = Mathf.Clamp01(p * 0.55f);
                    _hitFlashOverlayImage.color = c;
                }
            }
            else if (_hitFlashOverlayImage != null && _hitFlashOverlayImage.enabled && _hitFlashOverlayImage.color.a > 0f)
            {
                _hitFlashOverlayImage.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        private void PushTargetShaderColors(Color primary, Color deep, Color hi, Color ghost, Color trough)
        {
            if (_hpLiquidMat == null) return;
            _hpLiquidMat.SetColor(IdBgColor, trough);
            _hpLiquidMat.SetColor(IdLiquidColor, primary);
            _hpLiquidMat.SetColor(IdLiquidDeep, deep);
            _hpLiquidMat.SetColor(IdLiquidHi, hi);
            _hpLiquidMat.SetColor(IdGhostColor, ghost);
        }

        private void SyncTargetBarVisuals()
        {
            if (_hpFillImage != null)
            {
                _hpFillImage.fillAmount = _hpBarModel.Front;
                _hpFillImage.color = _curLiquidPrimary;
            }
            if (_damageTrailImage != null)
                _damageTrailImage.fillAmount = _hpBarModel.Ghost;

            if (_hpLiquidMat != null)
            {
                _hpLiquidMat.SetFloat(IdFill, _hpBarModel.Front);
                _hpLiquidMat.SetFloat(IdGhostFill, _hpBarModel.Ghost);
                _hpLiquidMat.SetFloat(IdHealPreview, _hpBarModel.HealPreviewActive ? 1f : 0f);
                _hpLiquidMat.SetFloat(IdSlosh, _hpFxModel.Slosh);
                _hpLiquidMat.SetFloat(IdSloshPhase, _hpFxModel.SloshPhase);
                _hpLiquidMat.SetFloat(IdFlash, _hpFxModel.Flash);
                _hpLiquidMat.SetFloat(IdHealShimmer, _hpFxModel.HealShimmer);
                _hpLiquidMat.SetFloat(IdLowPulse, _hpFxModel.LowPulse);
                _hpLiquidMat.SetFloat(IdAnimTime, _hpFxModel.AnimTime);
                _hpLiquidMat.SetFloat(IdCheap, _hpBarModel.Cheap ? 1f : 0f);
            }
        }

        private void SyncAllyBarVisuals()
        {
            if (_totHpFillImage != null)
                _totHpFillImage.fillAmount = _allyBarModel.Front;
            if (_totHpTrailImage != null)
                _totHpTrailImage.fillAmount = _allyBarModel.Ghost;

            if (_totLiquidMat != null)
            {
                _totLiquidMat.SetFloat(IdFill, _allyBarModel.Front);
                _totLiquidMat.SetFloat(IdGhostFill, _allyBarModel.Ghost);
                _totLiquidMat.SetFloat(IdHealPreview, _allyBarModel.HealPreviewActive ? 1f : 0f);
                _totLiquidMat.SetFloat(IdSlosh, _allyFxModel.Slosh);
                _totLiquidMat.SetFloat(IdSloshPhase, _allyFxModel.SloshPhase);
                _totLiquidMat.SetFloat(IdFlash, Mathf.Max(_allyFxModel.Flash, _allyHitFlashTimer / 0.20f));
                _totLiquidMat.SetFloat(IdHealShimmer, _allyFxModel.HealShimmer);
                _totLiquidMat.SetFloat(IdLowPulse, _allyFxModel.LowPulse);
                _totLiquidMat.SetFloat(IdAnimTime, _allyFxModel.AnimTime);
                _totLiquidMat.SetFloat(IdCheap, _allyBarModel.Cheap ? 1f : 0f);
            }
        }

        private static Sprite LoadModernFrameSprite()
        {
            if (_cachedModernFrameSprite != null) return _cachedModernFrameSprite;
            var tex = Resources.Load<Texture2D>(ModernFrameResource);
            if (tex != null)
            {
                _cachedModernFrameSprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(FrameBorderL, FrameBorderB, FrameBorderR, FrameBorderT));
                _cachedModernFrameSprite.name = "PD_TargetHpFrameModern9Slice";
                return _cachedModernFrameSprite;
            }
            return Resources.Load<Sprite>(ModernFrameResource);
        }

        private static Sprite LoadLevelCrestSprite()
        {
            if (_cachedLevelCrestSprite != null) return _cachedLevelCrestSprite;
            var tex = Resources.Load<Texture2D>(LevelCrestResource);
            if (tex != null)
            {
                _cachedLevelCrestSprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                _cachedLevelCrestSprite.name = "PD_TargetLevelCrest";
                return _cachedLevelCrestSprite;
            }
            return Resources.Load<Sprite>(LevelCrestResource);
        }

        private static Material CreateModernBarMaterial()
        {
            var src = Resources.Load<Material>(ModernBarMaterialResource);
            if (src != null) return new Material(src) { name = "PD_TargetVitalBarModern_Inst" };

            var sh = Resources.Load<Shader>("Shaders/UI/UI_TargetVitalBarModern")
                     ?? Shader.Find(ModernBarShaderName);
            if (sh == null) return null;
            return new Material(sh) { name = "PD_TargetVitalBarModern_Inst" };
        }

        private void OnDestroy()
        {
            if (IsVisible || AnyHeaderVisible)
            {
                AnyHeaderVisible = false;
                ActiveHeaderBottomReferenceY = 0f;
            }
            DestroyMaterialSafe(ref _hpLiquidMat);
            DestroyMaterialSafe(ref _totLiquidMat);
        }

        private static void DestroyMaterialSafe(ref Material mat)
        {
            if (mat == null) return;
            if (Application.isPlaying) Destroy(mat);
            else DestroyImmediate(mat);
            mat = null;
        }

        private void BindTargetPortrait(string targetId, string targetName)
        {
            if (_targetPortrait == null || _targetPortraitRt == null) return;
            string key = (targetId ?? "") + "|" + (targetName ?? "");
            if (_portraitBoundId != key)
            {
                _portraitBoundId = key;
                _targetPortrait.texture = ResolveTargetPortrait(targetId, targetName);
            }
            bool has = _targetPortrait.texture != null;
            _targetPortraitRt.gameObject.SetActive(has);
        }

        /// <summary>
        /// Retrato do monstro no quadro de alvo/chefe: bestiário por id ou nome, ou
        /// <c>Textures/UI/Bestiary/khardun_lava_crab</c> quando o alvo é o caranguejo de lava.
        /// </summary>
        public static Texture2D ResolveTargetPortrait(string targetId, string targetName)
        {
            MonsterBestiaryCodex.EnsureInitialized();
            if (!string.IsNullOrEmpty(targetId))
            {
                int hashIdx = targetId.IndexOf('#');
                string speciesLookup = hashIdx > 0 ? targetId.Substring(0, hashIdx) : targetId;
                var entry = MonsterBestiaryCodex.GetCodexEntry(speciesLookup);
                var tex = LoadBestiaryPortrait(entry);
                if (tex != null) return tex;

                string fallbackPath = MonsterBestiaryCodex.ResolvePortraitFallbackPath(speciesLookup);
                if (!string.IsNullOrEmpty(fallbackPath))
                {
                    tex = Resources.Load<Texture2D>(fallbackPath);
                    if (tex != null) return tex;
                }

                tex = Resources.Load<Texture2D>("Textures/UI/Bestiary/" + speciesLookup);
                if (tex != null) return tex;
            }
            if (!string.IsNullOrEmpty(targetName))
            {
                var all = MonsterBestiaryCodex.AllCodexEntries;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!string.Equals(all[i].Name, targetName, StringComparison.OrdinalIgnoreCase)) continue;
                    var tex = LoadBestiaryPortrait(all[i]);
                    if (tex != null) return tex;
                    string fb = MonsterBestiaryCodex.ResolvePortraitFallbackPath(all[i].SpeciesId);
                    if (!string.IsNullOrEmpty(fb))
                    {
                        tex = Resources.Load<Texture2D>(fb);
                        if (tex != null) return tex;
                    }
                }
            }
            if (LooksLikeLavaCrab(targetId, targetName))
                return Resources.Load<Texture2D>("Textures/UI/Bestiary/khardun_lava_crab");
            string low = ((targetId ?? "") + " " + (targetName ?? "")).ToLowerInvariant();
            if (low.Contains("cavern_veneno") || low.Contains("aracnideoveneno") || low.Contains("matriarca abissal") || low.Contains("venom matriarch"))
                return Resources.Load<Texture2D>("Textures/UI/Bestiary/vaelmora_aracnideovenenocaverna");
            if (low.Contains("cavern_osseo") || low.Contains("aracnideoosseo") || low.Contains("aracnídeo ósseo") || low.Contains("bone stalker"))
                return Resources.Load<Texture2D>("Textures/UI/Bestiary/vaelmora_aracnideoosseo");
            return null;
        }

        private static Texture2D LoadBestiaryPortrait(BestiaryMonsterEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.PortraitResourcePath)) return null;
            return Resources.Load<Texture2D>(entry.PortraitResourcePath);
        }

        public static bool LooksLikeLavaCrab(string targetId, string targetName)
        {
            string s = ((targetId ?? "") + " " + (targetName ?? "")).ToLowerInvariant();
            return s.Contains("khardun_lava_crab")
                || s.Contains("caranguejo de lava")
                || s.Contains("monster_devorador_crosta")
                || s.Contains("devorador_crosta");
        }

        private static Sprite MakeCircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var cx = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cx) * (y - cx));
                float a = Mathf.Clamp01((cx - 0.6f - d) + 1f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, false);
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            return _circleSprite;
        }

        private static void Stretch(Transform tr, float padX, float padY)
        {
            var rt = (RectTransform)tr;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void AddCrispTextContour(GameObject go, float dist)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.02f, 0.04f, 0.88f);
            outline.effectDistance = new Vector2(dist, -dist);

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(0f, -dist * 1.1f);
        }

        private static Text CreateLabel(Transform parent, string name, string text, Font font, int fontSize, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch(go.transform, 0f, 0f);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = anchor;
            t.color = color;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
