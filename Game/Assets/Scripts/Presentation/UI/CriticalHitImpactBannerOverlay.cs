using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Overlay hardcore AAA de Golpe Crítico (uGUI, Screen Space Overlay, sem raycast):
    /// - Carrega e exibe a arte exclusiva localizada no idioma ativo do jogo (<see cref="GameLanguage"/>:
    ///   EN, BR, PT, CH, FR, AL, AR) em <c>Resources/Textures/UI/Combat/crit_hit_banner_{lang}.png</c>.
    /// - Executa coreografia hardcore de 4 estágios (Slam + Fade-In explosivo → Rebound + Micro-Shake →
    ///   Hold energizado → Razor-Stretch Fade-Out) com afterimage fantasma e flash de lâmina.
    /// - Totalmente não bloqueante (zero GraphicRaycaster, <c>raycastTarget = false</c>) e respeita
    ///   configuração de popups, cutscenes, rewind e telas de carregamento.
    /// </summary>
    public sealed class CriticalHitImpactBannerOverlay : MonoBehaviour
    {
        private static CriticalHitImpactBannerOverlay _instance;

        public const float BannerWidthRefPx = 270f;
        public const float BannerHeightRefPx = 135f;
        public const float FlashWidthRefPx = 360f;
        public const float FlashHeightRefPx = 70f;

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _stageAnchor;
        private RawImage _flashImage;
        private RawImage _ghostImage;
        private RawImage _mainImage;
        private Text _positionalSubtitleText;
        private Outline _positionalSubtitleOutline;
        private Texture2D _flashTexture;
        private bool _built;

        private readonly Dictionary<string, Texture2D> _bannerCache = new Dictionary<string, Texture2D>(24);

        private bool _playing;
        private float _elapsed;
        private float _lastTriggerUnscaledTime = -999f;
        private int _comboCount;
        private bool _isHeadshot;
        private bool _flipAngle;
        private RelativeArc? _activeAttackArc;
        private bool _loadedDedicatedArcBanner;
        private GameLanguage _activeLanguage = GameLanguage.EN;
        private CriticalHitBannerFrame _lastFrame;

        public static CriticalHitImpactBannerOverlay Instance => _instance;
        public bool IsBuilt => _built;
        public bool IsPlaying => _playing;
        public int ComboCount => _comboCount;
        public GameLanguage ActiveLanguage => _activeLanguage;
        public RelativeArc? ActiveAttackArc => _activeAttackArc;
        public string PositionalSubtitleText => _positionalSubtitleText != null ? _positionalSubtitleText.text : string.Empty;
        public CriticalHitBannerFrame LastFrame => _lastFrame;
        public Canvas OverlayCanvas => _canvas;
        public RawImage MainBannerImage => _mainImage;
        public RawImage GhostBannerImage => _ghostImage;
        public RawImage FlashStreakImage => _flashImage;
        public Texture ActiveBannerTexture => _mainImage != null ? _mainImage.texture : null;
        public bool BlocksRaycasts =>
            (_mainImage != null && _mainImage.raycastTarget)
            || (_ghostImage != null && _ghostImage.raycastTarget)
            || (_flashImage != null && _flashImage.raycastTarget)
            || (_positionalSubtitleText != null && _positionalSubtitleText.raycastTarget)
            || GetComponentInChildren<GraphicRaycaster>(true) != null;

        public static CriticalHitImpactBannerOverlay Ensure()
        {
            if (_instance != null)
            {
                _instance.EnsureBuilt();
                return _instance;
            }
            var existing = FindFirstObjectByType<CriticalHitImpactBannerOverlay>();
            if (existing != null)
            {
                _instance = existing;
                existing.EnsureBuilt();
                return existing;
            }
            var go = new GameObject("CriticalHitImpactBannerOverlay");
            _instance = go.AddComponent<CriticalHitImpactBannerOverlay>();
            _instance.EnsureBuilt();
            return _instance;
        }

        /// <summary>
        /// Dispara o impacto hardcore de Golpe Crítico no idioma atual do jogo (ou em <paramref name="languageOverride"/>),
        /// carregando a arte dedicada para Frente (<c>crit_hit_banner_*</c>), Flanco (<c>crit_hit_flank_*</c>) ou Traseiro (<c>crit_hit_back_*</c>).
        /// </summary>
        public static void TriggerCritical(
            bool isHeadshot = false,
            GameLanguage? languageOverride = null,
            RelativeArc? attackArc = null)
        {
            bool showPopups = CombatLogicSettings.Active == null || CombatLogicSettings.Active.ShowDamagePopups;
            bool suppressed = CriticalHitImpactBannerRules.ShouldSuppress(
                showPopups,
                CutsceneVideoOverlayController.AnyPlaying,
                TimeLoopRewindOverlay.IsPlaying,
                MapTransitionLoadingController.IsAnyTransitioning,
                IsInterfaceMenuOpen());
            if (suppressed) return;

            var overlay = Ensure();
            if (overlay == null) return;
            GameLanguage lang = languageOverride ?? GameSettingsManager.CurrentLanguage;
            overlay.PlayNow(lang, isHeadshot, Time.unscaledTime, attackArc);
        }

        public static void ResetForTests()
        {
            var found = _instance != null ? _instance : FindFirstObjectByType<CriticalHitImpactBannerOverlay>();
            _instance = null;
            if (found == null) return;
            var go = found.gameObject;
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        /// <summary>
        /// true quando qualquer menu/modal de interface está aberto: estado central <see cref="MenuOpenState"/>
        /// (painéis exclusivos: ficha/inventário, habilidades, loja/ferreiro, configurações…, modais de cena e mapa grande)
        /// ou menu de gameplay "soft" (atalhos/IA em cenas unificadas).
        /// </summary>
        public static bool IsInterfaceMenuOpen()
        {
            if (MenuOpenState.IsAnyFullMenuOpen) return true;
            try { return PlanetDiscover.Presentation.Input.UIInputBlocker.IsSoftMenuOpen; }
            catch { return false; }
        }

        /// <summary>Camada atual do canvas do banner (diagnóstico/testes).</summary>
        public int CurrentSortingOrder => _canvas != null ? _canvas.sortingOrder : CriticalHitImpactBannerRules.SortingOrder;

        private void ApplyMenuLayerOrder(bool menuOpen)
        {
            if (_canvas == null) return;
            int want = CriticalHitImpactBannerRules.ResolveSortingOrder(menuOpen);
            if (_canvas.sortingOrder != want) _canvas.sortingOrder = want;
        }

        public void PlayNow(GameLanguage language, bool isHeadshot, float unscaledTime, RelativeArc? attackArc = null)
        {
            EnsureBuilt();
            bool menuOpen = IsInterfaceMenuOpen();
            ApplyMenuLayerOrder(menuOpen);
            if (menuOpen)
            {
                // Não dispara novo banner de crítico por cima de menu aberto.
                HideImmediate();
                return;
            }
            float sinceLast = unscaledTime - _lastTriggerUnscaledTime;

            // Coalesce multi-crit AoE no mesmo frame: prioriza Back > Flank > Front e headshot
            if (_playing && CriticalHitImpactBannerRules.ShouldCoalesce(sinceLast))
            {
                if (isHeadshot) _isHeadshot = true;
                bool arcUpgraded = false;
                if (attackArc.HasValue && (!_activeAttackArc.HasValue || (int)attackArc.Value > (int)_activeAttackArc.Value))
                {
                    _activeAttackArc = attackArc;
                    arcUpgraded = true;
                }
                if (_activeLanguage != language || arcUpgraded)
                    ApplyLanguageTexture(language, _activeAttackArc);
                ApplyPositionalSubtitle(language);
                return;
            }

            _comboCount = CriticalHitImpactBannerRules.ComputeNextComboCount(_comboCount, sinceLast);
            _lastTriggerUnscaledTime = unscaledTime;
            _isHeadshot = isHeadshot;
            _activeAttackArc = attackArc;
            _flipAngle = (_comboCount % 2) == 0;
            _elapsed = 0f;
            _playing = true;

            ApplyLanguageTexture(language, _activeAttackArc);
            ApplyPositionalSubtitle(language);
            ApplyFrame(CriticalHitImpactBannerRules.Evaluate(0.001f, _comboCount, _isHeadshot, _flipAngle));
        }

        /// <summary>Avança a animação determinísticamente para testes EditMode / captura.</summary>
        public CriticalHitBannerFrame PreviewTick(float elapsedSeconds)
        {
            EnsureBuilt();
            _elapsed = elapsedSeconds;
            var frame = CriticalHitImpactBannerRules.Evaluate(_elapsed, Mathf.Max(1, _comboCount), _isHeadshot, _flipAngle);
            _playing = frame.Active;
            ApplyFrame(frame);
            return frame;
        }

        public Texture2D ResolveBannerTexture(GameLanguage language)
            => ResolveBannerTexture(language, null);

        public Texture2D ResolveBannerTexture(GameLanguage language, RelativeArc? attackArc)
            => ResolveBannerTextureInternal(language, attackArc, out _);

        private Texture2D ResolveBannerTextureInternal(GameLanguage language, RelativeArc? attackArc, out bool loadedDedicatedArcArt)
        {
            loadedDedicatedArcArt = false;
            string primaryPath = CriticalHitImpactBannerRules.GetBannerResourcePath(language, attackArc);
            var loaded = LoadCachedBannerTexture(primaryPath);
            if (loaded != null)
            {
                loadedDedicatedArcArt = attackArc == RelativeArc.Back || attackArc == RelativeArc.Flank;
                return loaded;
            }

            if (language != GameLanguage.EN)
            {
                string enArcPath = CriticalHitImpactBannerRules.GetBannerResourcePath(GameLanguage.EN, attackArc);
                loaded = LoadCachedBannerTexture(enArcPath);
                if (loaded != null)
                {
                    loadedDedicatedArcArt = attackArc == RelativeArc.Back || attackArc == RelativeArc.Flank;
                    return loaded;
                }
            }

            if (attackArc == RelativeArc.Back || attackArc == RelativeArc.Flank)
            {
                string basePath = CriticalHitImpactBannerRules.GetBannerResourcePath(language);
                loaded = LoadCachedBannerTexture(basePath);
                if (loaded != null) return loaded;
                if (language != GameLanguage.EN)
                    return LoadCachedBannerTexture(CriticalHitImpactBannerRules.GetBannerResourcePath(GameLanguage.EN));
            }
            return null;
        }

        private Texture2D LoadCachedBannerTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_bannerCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null)
                _bannerCache[resourcePath] = loaded;
            return loaded;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_flashTexture != null)
            {
                if (Application.isPlaying) Destroy(_flashTexture);
                else DestroyImmediate(_flashTexture);
                _flashTexture = null;
            }
        }

        private void Update()
        {
            if (!_built) return;

            // Menu/modal de interface aberto (ficha/inventário, habilidades, mercador/ferreiro, pausa, diálogo, mapa grande…):
            // o banner de crítico nunca pode aparecer por cima — esconde o ativo e rebaixa a camada para trás dos menus.
            bool menuOpen = IsInterfaceMenuOpen();
            ApplyMenuLayerOrder(menuOpen);
            if (menuOpen)
            {
                if (_playing || (_canvas != null && _canvas.enabled)) HideImmediate();
                return;
            }
            if (!_playing) return;

            bool showPopups = CombatLogicSettings.Active == null || CombatLogicSettings.Active.ShowDamagePopups;
            bool suppressed = CriticalHitImpactBannerRules.ShouldSuppress(
                showPopups,
                CutsceneVideoOverlayController.AnyPlaying,
                TimeLoopRewindOverlay.IsPlaying,
                MapTransitionLoadingController.IsAnyTransitioning,
                menuOpen);
            if (suppressed)
            {
                HideImmediate();
                return;
            }

            _elapsed += Time.unscaledDeltaTime;
            var frame = CriticalHitImpactBannerRules.Evaluate(_elapsed, _comboCount, _isHeadshot, _flipAngle);
            if (!frame.Active)
            {
                HideImmediate();
                return;
            }
            ApplyFrame(frame);
        }

        private void HideImmediate()
        {
            _playing = false;
            _lastFrame = default;
            if (_canvas != null && _canvas.enabled)
                _canvas.enabled = false;
        }

        private void ApplyLanguageTexture(GameLanguage language, RelativeArc? attackArc = null)
        {
            _activeLanguage = language;
            var tex = ResolveBannerTextureInternal(language, attackArc, out _loadedDedicatedArcBanner);
            if (_mainImage != null) _mainImage.texture = tex;
            if (_ghostImage != null) _ghostImage.texture = tex;
        }

        private static Font _cachedCjkSubFont;
        private static Font _cachedArabicSubFont;

        private static Font ResolveSubtitleFont(GameLanguage language)
        {
            if (language == GameLanguage.CH)
            {
                if (_cachedCjkSubFont == null)
                {
                    try { _cachedCjkSubFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" }, 28); }
                    catch { _cachedCjkSubFont = null; }
                }
                return _cachedCjkSubFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (language == GameLanguage.AR)
            {
                if (_cachedArabicSubFont == null)
                {
                    try { _cachedArabicSubFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans" }, 28); }
                    catch { _cachedArabicSubFont = null; }
                }
                return _cachedArabicSubFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont
                   ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void ApplyPositionalSubtitle(GameLanguage language)
        {
            if (_positionalSubtitleText == null) return;
            // Quando a arte exclusiva de Flanco (crit_hit_flank_*) ou Traseiro (crit_hit_back_*) já está carregada,
            // ela própria traz a tipografia hardcore completa — evitamos texto duplicado abaixo.
            if (!_activeAttackArc.HasValue || _loadedDedicatedArcBanner)
            {
                _positionalSubtitleText.text = string.Empty;
                _positionalSubtitleText.enabled = false;
                return;
            }
            var font = ResolveSubtitleFont(language);
            if (font != null && _positionalSubtitleText.font != font)
                _positionalSubtitleText.font = font;
            var spec = PositionalAttackTagRules.ResolveTag(_activeAttackArc.Value, true, _isHeadshot, language);
            _positionalSubtitleText.text = spec.BannerSubtitle;
            if (_positionalSubtitleOutline != null)
                _positionalSubtitleOutline.effectColor = new Color(spec.GlowR, spec.GlowG, spec.GlowB, 0.85f);
        }

        private void ApplyFrame(CriticalHitBannerFrame frame)
        {
            _lastFrame = frame;
            if (_canvas == null || _stageAnchor == null) return;

            bool hasTex = _mainImage != null && _mainImage.texture != null;
            bool visible = frame.Active && (frame.MainAlpha > 0.002f || frame.GhostAlpha > 0.002f || frame.FlashAlpha > 0.002f);
            if (_canvas.enabled != visible)
                _canvas.enabled = visible;
            if (!visible) return;

            float hudAlpha = HudUiKit.CombatUiAlpha;

            // Posição com micro-shake hardcore + drift ascendente suave
            _stageAnchor.anchoredPosition = new Vector2(frame.ShakeOffsetX, frame.DriftY + frame.ShakeOffsetY);

            // Acento direcional sutil no flash/ghost para distinguir BACK CRITICAL (rubi-ouro) e FLANK CRITICAL (ciano-ouro)
            Color flashTint = new Color(1.00f, 0.86f, 0.42f, 1f);
            Color ghostTint = new Color(1.00f, 0.45f, 0.14f, 1f);
            if (_activeAttackArc == RelativeArc.Back)
            {
                flashTint = new Color(1.00f, 0.40f, 0.30f, 1f);
                ghostTint = new Color(1.00f, 0.22f, 0.28f, 1f);
            }
            else if (_activeAttackArc == RelativeArc.Flank)
            {
                flashTint = new Color(0.45f, 0.94f, 1.00f, 1f);
                ghostTint = new Color(0.22f, 0.84f, 1.00f, 1f);
            }

            // Camada 1: Flash incandescente horizontal atrás do emblema
            if (_flashImage != null)
            {
                float fa = Mathf.Clamp01(frame.FlashAlpha * hudAlpha);
                _flashImage.enabled = fa > 0.003f;
                if (_flashImage.enabled)
                {
                    _flashImage.color = new Color(flashTint.r, flashTint.g, flashTint.b, fa);
                    var frt = _flashImage.rectTransform;
                    frt.localScale = new Vector3(frame.FlashScaleX, frame.FlashScaleY, 1f);
                    frt.localRotation = Quaternion.Euler(0f, 0f, frame.RotationDegrees * 0.65f);
                }
            }

            // Camada 2: Afterimage fantasma explodindo para fora no slam
            if (_ghostImage != null)
            {
                float ga = hasTex ? Mathf.Clamp01(frame.GhostAlpha * hudAlpha) : 0f;
                _ghostImage.enabled = ga > 0.003f;
                if (_ghostImage.enabled)
                {
                    _ghostImage.color = new Color(ghostTint.r, ghostTint.g, ghostTint.b, ga);
                    var grt = _ghostImage.rectTransform;
                    grt.localScale = new Vector3(frame.GhostScale, frame.GhostScale, 1f);
                    grt.localRotation = Quaternion.Euler(0f, 0f, frame.RotationDegrees);
                }
            }

            // Camada 3: Arte principal localizada com Slam, Rebound, Hold e Razor-Stretch Fade-Out
            if (_mainImage != null)
            {
                float ma = hasTex ? Mathf.Clamp01(frame.MainAlpha * hudAlpha) : 0f;
                _mainImage.enabled = ma > 0.003f;
                if (_mainImage.enabled)
                {
                    // Brilho branco-dourado nos primeiros 90ms do slam para sensação de impacto puro
                    float impactFlash = _elapsed < 0.09f ? (1f - _elapsed / 0.09f) * 0.18f : 0f;
                    _mainImage.color = new Color(1f, 1f - impactFlash * 0.05f, 1f - impactFlash * 0.15f, ma);
                    var mrt = _mainImage.rectTransform;
                    mrt.localScale = new Vector3(frame.ScaleX, frame.ScaleY, 1f);
                    mrt.localRotation = Quaternion.Euler(0f, 0f, frame.RotationDegrees);
                }
            }

            // Camada 4: Selo direcional localizado (FRONT / FLANK / BACK CRITICAL) abaixo do emblema
            if (_positionalSubtitleText != null)
            {
                bool showSub = _activeAttackArc.HasValue && !string.IsNullOrEmpty(_positionalSubtitleText.text);
                float sa = showSub ? Mathf.Clamp01(frame.MainAlpha * hudAlpha) : 0f;
                _positionalSubtitleText.enabled = sa > 0.003f;
                if (_positionalSubtitleText.enabled)
                {
                    var spec = PositionalAttackTagRules.ResolveTag(_activeAttackArc.Value, true, _isHeadshot, _activeLanguage);
                    _positionalSubtitleText.color = new Color(spec.TextR, spec.TextG, spec.TextB, sa);
                    if (_positionalSubtitleOutline != null)
                        _positionalSubtitleOutline.effectColor = new Color(spec.GlowR, spec.GlowG, spec.GlowB, sa * 0.88f);
                    var srt = _positionalSubtitleText.rectTransform;
                    float sScale = Mathf.Lerp(1f, frame.ScaleX, 0.55f);
                    srt.localScale = new Vector3(sScale, Mathf.Lerp(1f, frame.ScaleY, 0.55f), 1f);
                    srt.localRotation = Quaternion.Euler(0f, 0f, frame.RotationDegrees * 0.45f);
                }
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;

            _canvas = GetComponent<Canvas>();
            if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CriticalHitImpactBannerRules.SortingOrder;
            _canvas.overrideSorting = true;
            _canvas.pixelPerfect = false;
            _canvas.enabled = false;

            _scaler = GetComponent<CanvasScaler>();
            if (_scaler == null) _scaler = gameObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920f, 1080f);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = 0.5f;

            // Sem GraphicRaycaster: jamais intercepta cliques de combate ou menus.
            var strayRaycaster = GetComponent<GraphicRaycaster>();
            if (strayRaycaster != null)
            {
                if (Application.isPlaying) Destroy(strayRaycaster);
                else DestroyImmediate(strayRaycaster);
            }

            // Âncora no terço superior central (y = 71% — abaixo do toast/barra de chefe e acima do herói/barra do alvo)
            var anchorGo = new GameObject("CriticalHitBannerAnchor", typeof(RectTransform));
            anchorGo.transform.SetParent(transform, false);
            _stageAnchor = (RectTransform)anchorGo.transform;
            _stageAnchor.anchorMin = new Vector2(0.5f, 0.71f);
            _stageAnchor.anchorMax = new Vector2(0.5f, 0.71f);
            _stageAnchor.pivot = new Vector2(0.5f, 0.5f);
            _stageAnchor.sizeDelta = new Vector2(BannerWidthRefPx, BannerHeightRefPx);
            _stageAnchor.anchoredPosition = Vector2.zero;

            _flashTexture = CreateImpactSlashFlashTexture();
            _flashImage = CreateLayer("ImpactSlashFlash", FlashWidthRefPx, FlashHeightRefPx, _flashTexture);
            _ghostImage = CreateLayer("CritBannerGhost", BannerWidthRefPx, BannerHeightRefPx, null);
            _mainImage = CreateLayer("CritBannerMain", BannerWidthRefPx, BannerHeightRefPx, null);

            var subGo = new GameObject("CritPositionalSubtitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            subGo.transform.SetParent(_stageAnchor, false);
            var subRt = (RectTransform)subGo.transform;
            subRt.anchorMin = new Vector2(0.5f, 0.5f);
            subRt.anchorMax = new Vector2(0.5f, 0.5f);
            subRt.pivot = new Vector2(0.5f, 0.5f);
            subRt.sizeDelta = new Vector2(320f, 26f);
            subRt.anchoredPosition = new Vector2(0f, -50f);

            _positionalSubtitleText = subGo.GetComponent<Text>();
            _positionalSubtitleText.font = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont
                ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _positionalSubtitleText.fontSize = 15;
            _positionalSubtitleText.fontStyle = FontStyle.BoldAndItalic;
            _positionalSubtitleText.alignment = TextAnchor.MiddleCenter;
            _positionalSubtitleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _positionalSubtitleText.verticalOverflow = VerticalWrapMode.Overflow;
            _positionalSubtitleText.raycastTarget = false;
            _positionalSubtitleText.enabled = false;

            _positionalSubtitleOutline = subGo.AddComponent<Outline>();
            _positionalSubtitleOutline.effectDistance = new Vector2(1.2f, -1.2f);
            _positionalSubtitleOutline.effectColor = new Color(1f, 0.30f, 0.22f, 0.85f);

            var subShadow = subGo.AddComponent<Shadow>();
            subShadow.effectDistance = new Vector2(0f, -1.5f);
            subShadow.effectColor = new Color(0.03f, 0.02f, 0.06f, 0.92f);

            _built = true;
        }

        private RawImage CreateLayer(string layerName, float width, float height, Texture texture)
        {
            var go = new GameObject(layerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(_stageAnchor, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = Vector2.zero;

            var img = go.GetComponent<RawImage>();
            img.texture = texture;
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        private static Texture2D CreateImpactSlashFlashTexture()
        {
            const int W = 128;
            const int H = 48;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "CritImpactSlashFlash_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float ny = (y / (float)(H - 1)) * 2f - 1f;
                for (int x = 0; x < W; x++)
                {
                    float nx = (x / (float)(W - 1)) * 2f - 1f;
                    // Feixe de plasma elíptico rasgado com núcleo incandescente branco-dourado
                    float core = Mathf.Exp(-(nx * nx * 2.4f + ny * ny * 18.0f));
                    float halo = Mathf.Exp(-(nx * nx * 1.4f + ny * ny * 4.5f)) * 0.55f;
                    float a = Mathf.Clamp01(core + halo);
                    float edgeFade = Mathf.Clamp01((1f - Mathf.Abs(nx)) * 3.5f) * Mathf.Clamp01((1f - Mathf.Abs(ny)) * 3.5f);
                    a *= edgeFade;

                    byte r = 255;
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(175f, 255f, Mathf.Clamp01(core * 1.4f)));
                    byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(70f, 245f, Mathf.Clamp01(core * 1.6f)));
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * W + x] = new Color32(r, g, b, ab);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
