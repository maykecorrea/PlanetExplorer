using System;
using System.Globalization;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Barra de Conjuração (Casting Time) AAA do Jogador, ancorada acima do dock inferior central
    /// (<see cref="CompactSceneVitalsAndClassBarHud"/>):
    /// - Reutiliza o shader <c>UI/TargetVitalBarModern</c> + moldura chanfrada 9-slice <c>hud_target_hp_frame_modern</c>,
    ///   mantendo fallback completo <see cref="Image.Type.Filled"/> sincronizado para testes headless.
    /// - Ícone da habilidade resolvido via <see cref="CombatSkillIconResolver.Resolve"/> (compatível com todos os 56+ ícones M3b1).
    /// - Exibe nome, progresso suave, tempo restante, selo de modo de movimento (<c>ENRAIZADO</c> / <c>SUPER ARMADURA</c> / <c>35% VEL.</c>),
    ///   shimmer/tremor de pushback (<c>+0.15s</c>), flash dourado de liberação e flash carmesim de interrupção com auto-ocultação.
    /// - Totalmente não-bloqueante (<c>raycastTarget = false</c>, <c>CanvasGroup.blocksRaycasts = false</c>).
    /// </summary>
    public sealed class PlayerCastBarHud : MonoBehaviour
    {
        public const float DefaultWidth = 404f;
        public const float DefaultHeight = 48f;
        public const float DefaultOffsetAboveDockY = 26f;

        private const string ModernFrameResource = "Textures/UI/hud_header/hud_target_hp_frame_modern";
        private const string ModernBarMaterialResource = "UI/TargetVitalBarModern";
        private const string ModernBarShaderName = "UI/TargetVitalBarModern";

        private const float FrameNativeHeight = 164f;
        private const float FrameBorderL = 350f;
        private const float FrameBorderR = 350f;
        private const float FrameBorderT = 38f;
        private const float FrameBorderB = 38f;
        private const float CavityInsetL = 35f;
        private const float CavityInsetR = 35f;
        private const float CavityInsetT = 34f;
        private const float CavityInsetB = 34f;

        private const float IconSize = 40f;
        private const float BarLeftX = 48f;
        private const float BarWidth = 352f;
        private const float BarHeight = 26f;

        private const float PushbackFlashDuration = 0.24f;
        private const float PushbackShakeDuration = 0.18f;
        private const float PushbackCueDuration = 0.55f;
        private const float CompleteHoldSeconds = 0.06f;
        private const float CompleteFadeSeconds = 0.18f;
        private const float InterruptHoldSeconds = 0.16f;
        private const float InterruptFadeSeconds = 0.26f;

        private static readonly Color TroughColor = new Color(0.03f, 0.045f, 0.095f, 0.94f);
        private static readonly Color GoldenCompleteColor = new Color(1.00f, 0.86f, 0.36f, 1f);
        private static readonly Color CrimsonInterruptColor = new Color(0.96f, 0.22f, 0.26f, 1f);
        private static readonly Color PushbackShimmerColor = new Color(1.00f, 0.58f, 0.24f, 1f);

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
        private static readonly int IdLowPulse = Shader.PropertyToID("_LowPulse");
        private static readonly int IdAnimTime = Shader.PropertyToID("_AnimTime");
        private static readonly int IdCheap = Shader.PropertyToID("_Cheap");
        private static readonly int IdRectAspect = Shader.PropertyToID("_RectAspect");

        private static Sprite _cachedModernFrameSprite;

        private struct SchoolPalette
        {
            public Color Primary;
            public Color Deep;
            public Color Highlight;
            public Color Rim;
        }

        private GameObject _root;
        private RectTransform _rootRt;
        private CanvasGroup _canvasGroup;
        private RectTransform _shakeContainerRt;
        private Font _font;
        private bool _built;

        private RawImage _iconRaw;
        private Outline _iconOutline;
        private Text _skillNameText;
        private GameObject _badgeRoot;
        private Image _badgeBg;
        private Text _badgeText;
        private Image _fillImage;
        private Image _liquidImage;
        private Material _liquidMat;
        private Image _flashOverlay;
        private RectTransform _sparkRt;
        private Image _sparkImage;
        private Text _timerText;
        private Text _pushbackCueText;

        private string _currentSkillId = "";
        private string _currentCastSchool = "";
        private float _progress01;
        private float _remainingSeconds;
        private float _totalCastSeconds;
        private int _pushbackCount;
        private CastStatePhase _displayPhase = CastStatePhase.Idle;
        private CastMovementMode _movementMode = CastMovementMode.Full;
        private SchoolPalette _activePalette;

        private float _animTime;
        private float _flashTimer;
        private float _flashDuration;
        private Color _flashTint = GoldenCompleteColor;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeAmplitude;
        private float _pushbackCueTimer;
        private float _fadeHoldRemaining;
        private float _fadeElapsed;
        private float _fadeDuration;
        private bool _fadingOut;

        public bool IsVisible => _root != null && _root.activeSelf;
        public bool IsCasting => _displayPhase == CastStatePhase.Channeling || _displayPhase == CastStatePhase.Releasing;
        public string CurrentSkillId => _currentSkillId;
        public string DisplayedSkillName => _skillNameText != null ? _skillNameText.text : "";
        public string DisplayedTimerText => _timerText != null ? _timerText.text : "";
        public string DisplayedStateBadge => _badgeText != null ? _badgeText.text : "";
        public float Progress01 => _progress01;
        public float RemainingSeconds => _remainingSeconds;
        public float TotalCastSeconds => _totalCastSeconds;
        public int PushbackCount => _pushbackCount;
        public CastStatePhase DisplayPhase => _displayPhase;
        public CastMovementMode MovementMode => _movementMode;
        public RectTransform RootRect => _rootRt;
        public Texture DisplayedIconTexture => _iconRaw != null ? _iconRaw.texture : null;
        public float DisplayedFillAmount => _fillImage != null ? _fillImage.fillAmount : _progress01;

        public static PlayerCastBarHud Build(RectTransform parent, Font font = null)
        {
            var go = new GameObject("PlayerCastBarHud", typeof(RectTransform), typeof(CanvasGroup));
            if (parent != null)
                go.transform.SetParent(parent, false);
            var hud = go.AddComponent<PlayerCastBarHud>();
            hud.AttachTo(parent, font);
            hud.Hide();
            return hud;
        }

        /// <summary>Ancora (ou re-parenta) a barra de conjuração acima do dock/canvas informado. Idempotente.</summary>
        public void AttachTo(RectTransform parent, Font font = null)
        {
            if (font != null)
                _font = font;
            else if (_font == null)
                _font = PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (!_built)
            {
                BuildVisualHierarchy(parent);
                _built = true;
            }
            else if (parent != null && _rootRt != null && _rootRt.parent != parent)
            {
                _rootRt.SetParent(parent, false);
                ConfigureRootAnchor(_rootRt);
            }
        }

        public void BeginCastDisplay(
            string skillId,
            string displayName,
            float totalCastSeconds,
            CastMovementMode movementMode = CastMovementMode.Full,
            string castSchool = "",
            string ownerClassId = null,
            Texture2D iconOverride = null)
        {
            EnsureBuiltFallback();

            _currentSkillId = skillId ?? "";
            _currentCastSchool = castSchool ?? "";
            _totalCastSeconds = SanitizeNonNegative(totalCastSeconds);
            _remainingSeconds = _totalCastSeconds;
            _progress01 = _totalCastSeconds <= 0.0001f ? 1f : 0f;
            _pushbackCount = 0;
            _movementMode = movementMode;
            _displayPhase = CastStatePhase.Channeling;

            _flashTimer = 0f;
            _flashDuration = 0f;
            _shakeTimer = 0f;
            _shakeDuration = 0f;
            _shakeAmplitude = 0f;
            _pushbackCueTimer = 0f;
            _fadeHoldRemaining = 0f;
            _fadeElapsed = 0f;
            _fadeDuration = 0f;
            _fadingOut = false;

            _activePalette = ResolveSchoolPalette(_currentCastSchool);
            ApplyPaletteToVisuals(_activePalette);

            if (_skillNameText != null)
            {
                string title = !string.IsNullOrWhiteSpace(displayName) ? displayName.Trim() : _currentSkillId;
                _skillNameText.text = LocalizationCatalog.IsEnglishActive ? LocalizationCatalog.TranslateText(title) : title;
            }

            if (_iconRaw != null)
            {
                Texture2D tex = iconOverride != null ? iconOverride : CombatSkillIconResolver.Resolve(_currentSkillId, ownerClassId);
                _iconRaw.texture = tex;
                _iconRaw.color = tex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            }

            ApplyMovementBadge(movementMode);
            if (_pushbackCueText != null)
            {
                _pushbackCueText.text = "";
                _pushbackCueText.color = new Color(PushbackShimmerColor.r, PushbackShimmerColor.g, PushbackShimmerColor.b, 0f);
            }

            if (_shakeContainerRt != null)
                _shakeContainerRt.anchoredPosition = Vector2.zero;

            if (_root != null && !_root.activeSelf)
                _root.SetActive(true);
            if (_canvasGroup != null)
                _canvasGroup.alpha = 1f;

            RefreshBarVisuals();
            UpdateTimerTextChanneling();
        }

        public void BeginCastDisplay(ActiveCastState state, string displayName, string ownerClassId = null)
        {
            if (state == null || state.Phase == CastStatePhase.Idle)
            {
                Hide();
                return;
            }

            string sid = !string.IsNullOrEmpty(state.SkillId)
                ? state.SkillId
                : (state.Spec != null ? state.Spec.SkillId : "");
            CastMovementMode mode = state.Spec != null ? state.Spec.MovementMode : CastMovementMode.Full;
            string school = state.Spec != null ? state.Spec.CastAnimationSchool : "";

            BeginCastDisplay(sid, displayName, state.TotalCastSeconds, mode, school, ownerClassId);
            UpdateCastDisplay(state);
        }

        public void UpdateCastDisplay(float progress01, float remainingSeconds, float totalCastSeconds = -1f)
        {
            if (_displayPhase != CastStatePhase.Channeling && _displayPhase != CastStatePhase.Releasing)
                return;

            _progress01 = SanitizeProgress01(progress01);
            _remainingSeconds = SanitizeNonNegative(remainingSeconds);
            if (!float.IsNaN(totalCastSeconds) && !float.IsInfinity(totalCastSeconds) && totalCastSeconds >= 0f)
                _totalCastSeconds = totalCastSeconds;

            RefreshBarVisuals();
            UpdateTimerTextChanneling();
        }

        public void UpdateCastDisplay(ActiveCastState state)
        {
            if (state == null || state.Phase == CastStatePhase.Idle)
            {
                Hide();
                return;
            }

            if (state.Phase == CastStatePhase.Interrupted)
            {
                if (_displayPhase != CastStatePhase.Interrupted)
                    InterruptCastDisplay(state.CancelReason);
                return;
            }

            if (state.Phase == CastStatePhase.Completed)
            {
                if (_displayPhase != CastStatePhase.Completed)
                    CompleteCastDisplay();
                return;
            }

            _displayPhase = state.Phase;
            if (state.PushbacksApplied > _pushbackCount)
            {
                float pbSec = state.Spec != null ? state.Spec.PushbackPerHitSeconds : SkillCastRules.DefaultPushbackSeconds;
                NotifyPushback(pbSec, state.PushbacksApplied);
            }

            UpdateCastDisplay(state.Progress01, state.RemainingSeconds, state.TotalCastSeconds);
        }

        /// <summary>Dispara shimmer âmbar-avermelhado de pushback + micro-tremor amortecido + indicação breve "+0.15s".</summary>
        public void NotifyPushback(float pushbackSeconds = SkillCastRules.DefaultPushbackSeconds, int totalPushbacks = 0)
        {
            if (!IsCasting) return;

            float safePb = SanitizeNonNegative(pushbackSeconds);
            if (safePb <= 0.0001f) safePb = SkillCastRules.DefaultPushbackSeconds;

            _pushbackCount = totalPushbacks > _pushbackCount ? totalPushbacks : (_pushbackCount + 1);
            _flashTint = PushbackShimmerColor;
            _flashDuration = PushbackFlashDuration;
            _flashTimer = PushbackFlashDuration;

            _shakeDuration = PushbackShakeDuration;
            _shakeTimer = PushbackShakeDuration;
            _shakeAmplitude = 3.6f;

            _pushbackCueTimer = PushbackCueDuration;
            if (_pushbackCueText != null)
            {
                _pushbackCueText.text = "+" + safePb.ToString("0.00", CultureInfo.InvariantCulture) + "s";
                _pushbackCueText.color = PushbackShimmerColor;
            }
            RefreshBarVisuals();
        }

        /// <summary>Preenche em 100%, dispara flash dourado de liberação e faz fade-out suave (~0,24s).</summary>
        public void CompleteCastDisplay()
        {
            EnsureBuiltFallback();

            _displayPhase = CastStatePhase.Completed;
            _progress01 = 1f;
            _remainingSeconds = 0f;

            _flashTint = GoldenCompleteColor;
            _flashDuration = CompleteHoldSeconds + CompleteFadeSeconds;
            _flashTimer = _flashDuration;

            _fadeHoldRemaining = CompleteHoldSeconds;
            _fadeDuration = CompleteFadeSeconds;
            _fadeElapsed = 0f;
            _fadingOut = true;

            if (_root != null && !_root.activeSelf)
                _root.SetActive(true);
            if (_canvasGroup != null)
                _canvasGroup.alpha = 1f;

            ApplyPaletteToVisuals(new SchoolPalette
            {
                Primary = GoldenCompleteColor,
                Deep = new Color(0.76f, 0.50f, 0.10f, 1f),
                Highlight = new Color(1f, 0.98f, 0.82f, 1f),
                Rim = GoldenCompleteColor
            });

            if (_timerText != null)
            {
                _timerText.text = LocalizationCatalog.IsEnglishActive ? "RELEASE!" : "CONJURAÇÃO!";
                _timerText.color = new Color(1f, 0.97f, 0.78f, 1f);
            }

            RefreshBarVisuals();
        }

        /// <summary>Flash carmesim, micro-tremor e rótulo "INTERROMPIDO"/"INTERRUPTED", seguido de fade-out suave (~0,42s).</summary>
        public void InterruptCastDisplay(string reason = "")
        {
            EnsureBuiltFallback();

            _displayPhase = CastStatePhase.Interrupted;
            _remainingSeconds = 0f;

            _flashTint = CrimsonInterruptColor;
            _flashDuration = 0.28f;
            _flashTimer = 0.28f;

            _shakeDuration = 0.26f;
            _shakeTimer = 0.26f;
            _shakeAmplitude = 5.0f;

            _fadeHoldRemaining = InterruptHoldSeconds;
            _fadeDuration = InterruptFadeSeconds;
            _fadeElapsed = 0f;
            _fadingOut = true;

            if (_root != null && !_root.activeSelf)
                _root.SetActive(true);
            if (_canvasGroup != null)
                _canvasGroup.alpha = 1f;

            ApplyPaletteToVisuals(new SchoolPalette
            {
                Primary = CrimsonInterruptColor,
                Deep = new Color(0.50f, 0.06f, 0.10f, 1f),
                Highlight = new Color(1f, 0.68f, 0.70f, 1f),
                Rim = CrimsonInterruptColor
            });

            if (_timerText != null)
            {
                bool en = LocalizationCatalog.IsEnglishActive;
                string label = en ? "INTERRUPTED" : "INTERROMPIDO";
                if (!string.IsNullOrWhiteSpace(reason))
                {
                    string r = reason.Trim().ToLowerInvariant();
                    if (r == "dodge" || r == "cancel" || r == "cancelled")
                        label = en ? "CANCELLED" : "CANCELADO";
                }
                _timerText.text = label;
                _timerText.color = new Color(1f, 0.78f, 0.78f, 1f);
            }

            RefreshBarVisuals();
        }

        /// <summary>Oculta imediatamente e limpa todo estado para Idle (zero temporizadores pendentes).</summary>
        public void Hide()
        {
            _displayPhase = CastStatePhase.Idle;
            _currentSkillId = "";
            _currentCastSchool = "";
            _progress01 = 0f;
            _remainingSeconds = 0f;
            _totalCastSeconds = 0f;
            _pushbackCount = 0;
            _movementMode = CastMovementMode.Full;

            _flashTimer = 0f;
            _flashDuration = 0f;
            _shakeTimer = 0f;
            _shakeDuration = 0f;
            _shakeAmplitude = 0f;
            _pushbackCueTimer = 0f;
            _fadeHoldRemaining = 0f;
            _fadeElapsed = 0f;
            _fadeDuration = 0f;
            _fadingOut = false;

            if (_shakeContainerRt != null)
                _shakeContainerRt.anchoredPosition = Vector2.zero;
            if (_fillImage != null)
                _fillImage.fillAmount = 0f;
            if (_flashOverlay != null)
                _flashOverlay.color = new Color(1f, 1f, 1f, 0f);
            if (_pushbackCueText != null)
                _pushbackCueText.text = "";
            if (_canvasGroup != null)
                _canvasGroup.alpha = 0f;
            if (_root != null && _root.activeSelf)
                _root.SetActive(false);
        }

        /// <summary>Avança animações, tremor amortecido, cue de pushback e fade-out (também chamado no Update).</summary>
        public void Tick(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f)
                dt = 0f;
            if (!IsVisible && _displayPhase == CastStatePhase.Idle)
                return;

            bool cheap = HudUiKit.CheapMotion;
            _animTime += dt;

            if (_flashTimer > 0f)
                _flashTimer = Mathf.Max(0f, _flashTimer - dt);

            if (_pushbackCueTimer > 0f)
            {
                _pushbackCueTimer = Mathf.Max(0f, _pushbackCueTimer - dt);
                if (_pushbackCueText != null)
                {
                    float a = Mathf.Clamp01(_pushbackCueTimer / PushbackCueDuration);
                    _pushbackCueText.color = new Color(PushbackShimmerColor.r, PushbackShimmerColor.g, PushbackShimmerColor.b, a);
                    if (_pushbackCueTimer <= 0.0001f)
                        _pushbackCueText.text = "";
                }
            }

            if (_shakeTimer > 0f && _shakeContainerRt != null)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
                if (cheap || _shakeTimer <= 0.0001f)
                {
                    _shakeContainerRt.anchoredPosition = Vector2.zero;
                }
                else
                {
                    float norm = _shakeDuration > 0.0001f ? (_shakeTimer / _shakeDuration) : 0f;
                    float amp = _shakeAmplitude * norm * norm;
                    float sx = Mathf.Sin(_animTime * 68f) * amp;
                    float sy = Mathf.Cos(_animTime * 54f) * (amp * 0.35f);
                    _shakeContainerRt.anchoredPosition = new Vector2(sx, sy);
                }
            }

            if (_fadingOut)
            {
                if (_fadeHoldRemaining > 0f)
                {
                    _fadeHoldRemaining -= dt;
                    if (_fadeHoldRemaining < 0f)
                    {
                        _fadeElapsed += -_fadeHoldRemaining;
                        _fadeHoldRemaining = 0f;
                    }
                }
                else
                {
                    _fadeElapsed += dt;
                }

                float fadeNorm = _fadeDuration > 0.0001f ? Mathf.Clamp01(_fadeElapsed / _fadeDuration) : 1f;
                if (_canvasGroup != null)
                    _canvasGroup.alpha = cheap ? (fadeNorm >= 1f ? 0f : 1f) : (1f - fadeNorm);

                if (fadeNorm >= 1f)
                {
                    Hide();
                    return;
                }
            }

            RefreshBarVisuals();
        }

        private void Update()
        {
            Tick(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (_liquidMat != null)
            {
                if (Application.isPlaying) Destroy(_liquidMat);
                else DestroyImmediate(_liquidMat);
                _liquidMat = null;
            }
        }

        private void EnsureBuiltFallback()
        {
            if (_built) return;
            AttachTo(transform.parent as RectTransform, _font);
        }

        private void BuildVisualHierarchy(RectTransform parent)
        {
            _root = gameObject;
            _rootRt = GetComponent<RectTransform>();
            if (_rootRt == null)
                _rootRt = gameObject.AddComponent<RectTransform>();
            if (parent != null && _rootRt.parent != parent)
                _rootRt.SetParent(parent, false);

            ConfigureRootAnchor(_rootRt);

            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.alpha = 0f;

            var shakeGo = new GameObject("ShakeContainer", typeof(RectTransform));
            shakeGo.transform.SetParent(transform, false);
            _shakeContainerRt = (RectTransform)shakeGo.transform;
            Stretch(_shakeContainerRt, 0f, 0f);

            // 1. Medalhão do ícone da skill à esquerda (40x40)
            var iconFrameGo = new GameObject("SkillIconFrame", typeof(RectTransform), typeof(Image));
            iconFrameGo.transform.SetParent(_shakeContainerRt, false);
            var iconFrameRt = (RectTransform)iconFrameGo.transform;
            iconFrameRt.anchorMin = iconFrameRt.anchorMax = new Vector2(0f, 0f);
            iconFrameRt.pivot = new Vector2(0f, 0f);
            iconFrameRt.anchoredPosition = new Vector2(0f, 2f);
            iconFrameRt.sizeDelta = new Vector2(IconSize, IconSize);
            var iconBg = iconFrameGo.GetComponent<Image>();
            iconBg.color = new Color(0.03f, 0.045f, 0.10f, 0.94f);
            iconBg.raycastTarget = false;
            _iconOutline = iconFrameGo.AddComponent<Outline>();
            _iconOutline.effectColor = new Color(0.35f, 0.90f, 1f, 0.92f);
            _iconOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var iconGo = new GameObject("SkillIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(iconFrameGo.transform, false);
            Stretch((RectTransform)iconGo.transform, 2f, 2f);
            _iconRaw = iconGo.GetComponent<RawImage>();
            _iconRaw.raycastTarget = false;
            _iconRaw.color = new Color(1f, 1f, 1f, 0f);

            // 2. Linha superior: Nome da Habilidade (esq.) + Selo de Movimento (dir.)
            var headerGo = new GameObject("HeaderRow", typeof(RectTransform));
            headerGo.transform.SetParent(_shakeContainerRt, false);
            var headerRt = (RectTransform)headerGo.transform;
            headerRt.anchorMin = headerRt.anchorMax = new Vector2(0f, 1f);
            headerRt.pivot = new Vector2(0f, 1f);
            headerRt.anchoredPosition = new Vector2(BarLeftX, 0f);
            headerRt.sizeDelta = new Vector2(BarWidth, 18f);

            _skillNameText = CreateLabel(headerGo.transform, "SkillName", "", 13, FontStyle.Bold,
                new Color(0.98f, 0.95f, 0.86f, 1f), TextAnchor.MiddleLeft);
            if (PartyUiKit.TitleFont != null) _skillNameText.font = PartyUiKit.TitleFont;
            var nameRt = _skillNameText.rectTransform;
            nameRt.anchorMin = new Vector2(0f, 0f);
            nameRt.anchorMax = new Vector2(0.68f, 1f);
            nameRt.offsetMin = new Vector2(2f, 0f);
            nameRt.offsetMax = Vector2.zero;
            _skillNameText.horizontalOverflow = HorizontalWrapMode.Overflow;

            _badgeRoot = new GameObject("MovementBadge", typeof(RectTransform), typeof(Image));
            _badgeRoot.transform.SetParent(headerGo.transform, false);
            var badgeRt = (RectTransform)_badgeRoot.transform;
            badgeRt.anchorMin = badgeRt.anchorMax = new Vector2(1f, 0.5f);
            badgeRt.pivot = new Vector2(1f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(0f, 0f);
            badgeRt.sizeDelta = new Vector2(114f, 16f);
            _badgeBg = _badgeRoot.GetComponent<Image>();
            _badgeBg.color = new Color(0.14f, 0.08f, 0.16f, 0.88f);
            _badgeBg.raycastTarget = false;
            var badgeOutline = _badgeRoot.AddComponent<Outline>();
            badgeOutline.effectColor = new Color(0.85f, 0.72f, 0.36f, 0.80f);
            badgeOutline.effectDistance = new Vector2(1f, -1f);

            _badgeText = CreateLabel(_badgeRoot.transform, "BadgeLabel", "", 9, FontStyle.Bold,
                new Color(1f, 0.90f, 0.58f, 1f), TextAnchor.MiddleCenter);
            Stretch(_badgeText.rectTransform, 3f, 0f);
            _badgeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _badgeRoot.SetActive(false);

            // 3. Trilho da barra de conjuração (352x26) com cavidade RectMask2D + shader UI/TargetVitalBarModern + fallback Filled
            var barFrameGo = new GameObject("CastBarFrame", typeof(RectTransform));
            barFrameGo.transform.SetParent(_shakeContainerRt, false);
            var barFrameRt = (RectTransform)barFrameGo.transform;
            barFrameRt.anchorMin = barFrameRt.anchorMax = new Vector2(0f, 0f);
            barFrameRt.pivot = new Vector2(0f, 0f);
            barFrameRt.anchoredPosition = new Vector2(BarLeftX, 2f);
            barFrameRt.sizeDelta = new Vector2(BarWidth, BarHeight);

            var maskHostGo = new GameObject("BarMaskHost", typeof(RectTransform), typeof(RectMask2D));
            maskHostGo.transform.SetParent(barFrameGo.transform, false);
            var maskHostRt = (RectTransform)maskHostGo.transform;
            maskHostRt.anchorMin = Vector2.zero;
            maskHostRt.anchorMax = Vector2.one;
            float ratio = BarHeight / FrameNativeHeight;
            maskHostRt.offsetMin = new Vector2(CavityInsetL * ratio, CavityInsetB * ratio);
            maskHostRt.offsetMax = new Vector2(-CavityInsetR * ratio, -CavityInsetT * ratio);

            var troughGo = new GameObject("FallbackTrough", typeof(RectTransform), typeof(Image));
            troughGo.transform.SetParent(maskHostGo.transform, false);
            Stretch((RectTransform)troughGo.transform, 0f, 0f);
            var troughImg = troughGo.GetComponent<Image>();
            troughImg.color = TroughColor;
            troughImg.raycastTarget = false;

            var fillGo = new GameObject("CastFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(maskHostGo.transform, false);
            Stretch((RectTransform)fillGo.transform, 0f, 0f);
            _fillImage = fillGo.GetComponent<Image>();
            _fillImage.sprite = HudUiKit.WhiteSprite;
            _fillImage.type = Image.Type.Filled;
            _fillImage.fillMethod = Image.FillMethod.Horizontal;
            _fillImage.fillOrigin = 0;
            _fillImage.fillAmount = 0f;
            _fillImage.color = new Color(0.28f, 0.90f, 1f, 1f);
            _fillImage.raycastTarget = false;

            var liquidGo = new GameObject("ModernLiquidFill", typeof(RectTransform), typeof(Image));
            liquidGo.transform.SetParent(maskHostGo.transform, false);
            Stretch((RectTransform)liquidGo.transform, 0f, 0f);
            _liquidImage = liquidGo.GetComponent<Image>();
            _liquidImage.sprite = HudUiKit.WhiteSprite;
            _liquidImage.type = Image.Type.Simple;
            _liquidImage.color = Color.white;
            _liquidImage.raycastTarget = false;

            _liquidMat = CreateModernBarMaterial();
            if (_liquidMat != null)
            {
                _liquidImage.material = _liquidMat;
                troughImg.enabled = false;
                _fillImage.enabled = false;
            }
            else
            {
                _liquidImage.gameObject.SetActive(false);
            }

            // Brilho sutil na borda frontal do progresso
            var sparkGo = new GameObject("LeadingEdgeSpark", typeof(RectTransform), typeof(Image));
            sparkGo.transform.SetParent(maskHostGo.transform, false);
            _sparkRt = (RectTransform)sparkGo.transform;
            _sparkRt.anchorMin = new Vector2(0f, 0f);
            _sparkRt.anchorMax = new Vector2(0f, 1f);
            _sparkRt.pivot = new Vector2(0.5f, 0.5f);
            _sparkRt.sizeDelta = new Vector2(6f, 0f);
            _sparkImage = sparkGo.GetComponent<Image>();
            _sparkImage.color = new Color(1f, 1f, 1f, 0.78f);
            _sparkImage.raycastTarget = false;

            var flashGo = new GameObject("FlashOverlay", typeof(RectTransform), typeof(Image));
            flashGo.transform.SetParent(maskHostGo.transform, false);
            Stretch((RectTransform)flashGo.transform, 0f, 0f);
            _flashOverlay = flashGo.GetComponent<Image>();
            _flashOverlay.color = new Color(1f, 0.96f, 0.82f, 0f);
            _flashOverlay.raycastTarget = false;

            // Moldura 9-slice reutilizada do CombatTargetHeaderHud
            var ornateGo = new GameObject("OrnateModernFrame", typeof(RectTransform), typeof(Image));
            ornateGo.transform.SetParent(barFrameGo.transform, false);
            Stretch((RectTransform)ornateGo.transform, 0f, 0f);
            var ornateImg = ornateGo.GetComponent<Image>();
            ornateImg.raycastTarget = false;
            Sprite frameSprite = LoadModernFrameSprite();
            if (frameSprite != null)
            {
                ornateImg.sprite = frameSprite;
                ornateImg.type = Image.Type.Sliced;
                ornateImg.pixelsPerUnitMultiplier = FrameNativeHeight / BarHeight;
                ornateImg.color = Color.white;
            }
            else
            {
                ornateImg.color = new Color(0.24f, 0.28f, 0.36f, 0.32f);
                var border = ornateGo.AddComponent<Outline>();
                border.effectColor = new Color(0.84f, 0.72f, 0.38f, 0.85f);
                border.effectDistance = new Vector2(1.2f, -1.2f);
            }

            // Texto de tempo restante / estado + aviso breve de pushback
            _timerText = CreateLabel(barFrameGo.transform, "TimerText", "", 11, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter);
            Stretch(_timerText.rectTransform, 8f, 0f);

            _pushbackCueText = CreateLabel(barFrameGo.transform, "PushbackCue", "", 10, FontStyle.Bold,
                new Color(PushbackShimmerColor.r, PushbackShimmerColor.g, PushbackShimmerColor.b, 0f), TextAnchor.MiddleRight);
            Stretch(_pushbackCueText.rectTransform, 8f, 0f);
        }

        private static void ConfigureRootAnchor(RectTransform rt)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, DefaultOffsetAboveDockY);
            rt.sizeDelta = new Vector2(DefaultWidth, DefaultHeight);
        }

        private void ApplyMovementBadge(CastMovementMode mode)
        {
            if (_badgeRoot == null || _badgeText == null) return;
            if (mode == CastMovementMode.Full)
            {
                _badgeText.text = "";
                _badgeRoot.SetActive(false);
                return;
            }

            bool en = LocalizationCatalog.IsEnglishActive;
            switch (mode)
            {
                case CastMovementMode.Rooted:
                    _badgeText.text = en ? "ROOTED" : "ENRAIZADO";
                    _badgeText.color = new Color(1.00f, 0.76f, 0.62f, 1f);
                    if (_badgeBg != null) _badgeBg.color = new Color(0.26f, 0.08f, 0.10f, 0.90f);
                    break;
                case CastMovementMode.SuperArmorRooted:
                    _badgeText.text = en ? "SUPER ARMOR" : "SUPER ARMADURA";
                    _badgeText.color = new Color(1.00f, 0.92f, 0.56f, 1f);
                    if (_badgeBg != null) _badgeBg.color = new Color(0.24f, 0.17f, 0.06f, 0.92f);
                    break;
                case CastMovementMode.SlowWalk35:
                    _badgeText.text = en ? "SLOW WALK" : "35% VEL.";
                    _badgeText.color = new Color(0.68f, 0.96f, 1.00f, 1f);
                    if (_badgeBg != null) _badgeBg.color = new Color(0.06f, 0.16f, 0.24f, 0.90f);
                    break;
            }
            _badgeRoot.SetActive(true);
        }

        private void ApplyPaletteToVisuals(SchoolPalette pal)
        {
            if (_fillImage != null)
                _fillImage.color = pal.Primary;
            if (_iconOutline != null)
                _iconOutline.effectColor = new Color(pal.Rim.r, pal.Rim.g, pal.Rim.b, 0.92f);
            if (_sparkImage != null)
                _sparkImage.color = new Color(pal.Highlight.r, pal.Highlight.g, pal.Highlight.b, 0.85f);
            if (_liquidMat != null)
            {
                _liquidMat.SetColor(IdBgColor, TroughColor);
                _liquidMat.SetColor(IdLiquidColor, pal.Primary);
                _liquidMat.SetColor(IdLiquidDeep, pal.Deep);
                _liquidMat.SetColor(IdLiquidHi, pal.Highlight);
                _liquidMat.SetColor(IdGhostColor, pal.Rim);
                _liquidMat.SetFloat(IdRectAspect, BarWidth / BarHeight);
            }
        }

        private void RefreshBarVisuals()
        {
            float fill = SanitizeProgress01(_progress01);
            if (_fillImage != null)
                _fillImage.fillAmount = fill;

            float flash01 = _flashDuration > 0.0001f ? Mathf.Clamp01(_flashTimer / _flashDuration) : 0f;
            if (_flashOverlay != null)
                _flashOverlay.color = new Color(_flashTint.r, _flashTint.g, _flashTint.b, flash01 * 0.55f);

            if (_sparkRt != null && _sparkImage != null)
            {
                bool showSpark = IsCasting && fill > 0.01f && fill < 0.995f;
                _sparkImage.enabled = showSpark;
                if (showSpark)
                {
                    _sparkRt.anchorMin = new Vector2(fill, 0f);
                    _sparkRt.anchorMax = new Vector2(fill, 1f);
                    _sparkRt.anchoredPosition = Vector2.zero;
                }
            }

            if (_liquidMat != null)
            {
                bool cheap = HudUiKit.CheapMotion;
                _liquidMat.SetFloat(IdFill, fill);
                _liquidMat.SetFloat(IdGhostFill, fill);
                _liquidMat.SetFloat(IdSlosh, IsCasting && !cheap ? 0.14f : 0f);
                _liquidMat.SetFloat(IdSloshPhase, _animTime * 4.5f);
                _liquidMat.SetFloat(IdFlash, flash01);
                _liquidMat.SetFloat(IdLowPulse, _displayPhase == CastStatePhase.Interrupted ? 1f : 0f);
                _liquidMat.SetFloat(IdAnimTime, _animTime);
                _liquidMat.SetFloat(IdCheap, cheap ? 1f : 0f);
            }
        }

        private void UpdateTimerTextChanneling()
        {
            if (_timerText == null) return;
            _timerText.color = Color.white;
            string rem = _remainingSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            if (_totalCastSeconds > 0.01f)
            {
                string tot = _totalCastSeconds.ToString("0.0", CultureInfo.InvariantCulture);
                _timerText.text = rem + "s / " + tot + "s";
            }
            else
            {
                _timerText.text = rem + "s";
            }
        }

        private Text CreateLabel(Transform parent, string name, string text, int size, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.02f, 0.05f, 0.90f);
            outline.effectDistance = new Vector2(1f, -1f);

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
            shadow.effectDistance = new Vector2(0f, -1.2f);
            return t;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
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
                _cachedModernFrameSprite.name = "PD_PlayerCastBarFrame9Slice";
                return _cachedModernFrameSprite;
            }
            return Resources.Load<Sprite>(ModernFrameResource);
        }

        private static Material CreateModernBarMaterial()
        {
            var src = Resources.Load<Material>(ModernBarMaterialResource);
            if (src != null) return new Material(src) { name = "PD_PlayerCastBarModern_Inst" };

            var sh = Resources.Load<Shader>("Shaders/UI/UI_TargetVitalBarModern")
                     ?? Shader.Find(ModernBarShaderName);
            if (sh == null) return null;
            return new Material(sh) { name = "PD_PlayerCastBarModern_Inst" };
        }

        private static SchoolPalette ResolveSchoolPalette(string castSchool)
        {
            string s = string.IsNullOrWhiteSpace(castSchool) ? "" : castSchool.Trim();
            if (string.Equals(s, "ChronoAstrolabe", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0x48E5FF, 0x165E8A, 0xFFE07D, 0x62ECFF);
            if (string.Equals(s, "PlasmaNova", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0xA64DFF, 0x4A1580, 0xFF5EA8, 0xC47DFF);
            if (string.Equals(s, "SolarSanctuary", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0xFFD24D, 0x8F5A0E, 0xFFF3B8, 0xFFE07A);
            if (string.Equals(s, "PsionicDominion", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0x6B8CFF, 0x26388C, 0x78F5FF, 0x8EA8FF);
            if (string.Equals(s, "NeonPhantomDance", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0xFF47C2, 0x7A145A, 0x47F0FF, 0xFF7AD6);
            if (string.Equals(s, "PhotonPrecision", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0x3CE8FF, 0x0F5E78, 0xE0FAFF, 0x70F0FF);
            if (string.Equals(s, "AlchemyThrow", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0x3CE87A, 0x126630, 0xB8FF66, 0x76F59F);
            if (string.Equals(s, "VanguardSeismic", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0xFF8A2B, 0x7D330A, 0xFFD166, 0xFFA654);
            if (string.Equals(s, "BladeIaidoSlash", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0x88D4FF, 0x2A5B82, 0xFFFFFF, 0xB0E3FF);
            if (string.Equals(s, "OrbitalDive", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0xFF5C38, 0x7C1B0D, 0xFFD066, 0xFF886B);
            if (string.Equals(s, "CosmicSummon", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0xC26BFF, 0x511C82, 0xFFDF7A, 0xD699FF);
            if (string.Equals(s, "CyberMonkChi", StringComparison.OrdinalIgnoreCase))
                return MakePalette(0x36F5B8, 0x0E6B4F, 0xFFE570, 0x75FAD0);

            return MakePalette(0x48E5FF, 0x165E8A, 0xFFE07D, 0x75EEFF);
        }

        private static SchoolPalette MakePalette(int primaryHex, int deepHex, int hiHex, int rimHex)
        {
            return new SchoolPalette
            {
                Primary = Hex(primaryHex),
                Deep = Hex(deepHex),
                Highlight = Hex(hiHex),
                Rim = Hex(rimHex)
            };
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        private static float SanitizeNonNegative(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || v < 0f) return 0f;
            return v;
        }

        private static float SanitizeProgress01(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return 0f;
            return Mathf.Clamp01(v);
        }
    }
}
