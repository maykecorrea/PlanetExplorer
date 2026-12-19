using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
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

        private const float BannerWidthRefPx = 580f;
        private const float BannerHeightRefPx = 290f;
        private const float FlashWidthRefPx = 760f;
        private const float FlashHeightRefPx = 150f;

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _stageAnchor;
        private RawImage _flashImage;
        private RawImage _ghostImage;
        private RawImage _mainImage;
        private Texture2D _flashTexture;
        private bool _built;

        private readonly Dictionary<GameLanguage, Texture2D> _bannerCache = new Dictionary<GameLanguage, Texture2D>(8);

        private bool _playing;
        private float _elapsed;
        private float _lastTriggerUnscaledTime = -999f;
        private int _comboCount;
        private bool _isHeadshot;
        private bool _flipAngle;
        private GameLanguage _activeLanguage = GameLanguage.EN;
        private CriticalHitBannerFrame _lastFrame;

        public static CriticalHitImpactBannerOverlay Instance => _instance;
        public bool IsBuilt => _built;
        public bool IsPlaying => _playing;
        public int ComboCount => _comboCount;
        public GameLanguage ActiveLanguage => _activeLanguage;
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
        /// Dispara o impacto hardcore de Golpe Crítico no idioma atual do jogo (ou em <paramref name="languageOverride"/>).
        /// </summary>
        public static void TriggerCritical(bool isHeadshot = false, GameLanguage? languageOverride = null)
        {
            bool showPopups = CombatLogicSettings.Active == null || CombatLogicSettings.Active.ShowDamagePopups;
            bool suppressed = CriticalHitImpactBannerRules.ShouldSuppress(
                showPopups,
                CutsceneVideoOverlayController.AnyPlaying,
                TimeLoopRewindOverlay.IsPlaying,
                MapTransitionLoadingController.IsAnyTransitioning);
            if (suppressed) return;

            var overlay = Ensure();
            if (overlay == null) return;
            GameLanguage lang = languageOverride ?? GameSettingsManager.CurrentLanguage;
            overlay.PlayNow(lang, isHeadshot, Time.unscaledTime);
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

        public void PlayNow(GameLanguage language, bool isHeadshot, float unscaledTime)
        {
            EnsureBuilt();
            float sinceLast = unscaledTime - _lastTriggerUnscaledTime;

            // Coalesce multi-crit AoE no mesmo frame: apenas intensifica se headshot ou idioma mudou
            if (_playing && CriticalHitImpactBannerRules.ShouldCoalesce(sinceLast))
            {
                if (isHeadshot) _isHeadshot = true;
                if (_activeLanguage != language) ApplyLanguageTexture(language);
                return;
            }

            _comboCount = CriticalHitImpactBannerRules.ComputeNextComboCount(_comboCount, sinceLast);
            _lastTriggerUnscaledTime = unscaledTime;
            _isHeadshot = isHeadshot;
            _flipAngle = (_comboCount % 2) == 0;
            _elapsed = 0f;
            _playing = true;

            ApplyLanguageTexture(language);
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
        {
            if (_bannerCache.TryGetValue(language, out var cached) && cached != null)
                return cached;

            string path = CriticalHitImpactBannerRules.GetBannerResourcePath(language);
            var loaded = Resources.Load<Texture2D>(path);
            if (loaded == null && language != GameLanguage.EN)
                loaded = Resources.Load<Texture2D>(CriticalHitImpactBannerRules.GetBannerResourcePath(GameLanguage.EN));

            if (loaded != null)
                _bannerCache[language] = loaded;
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
            if (!_built || !_playing) return;

            bool showPopups = CombatLogicSettings.Active == null || CombatLogicSettings.Active.ShowDamagePopups;
            bool suppressed = CriticalHitImpactBannerRules.ShouldSuppress(
                showPopups,
                CutsceneVideoOverlayController.AnyPlaying,
                TimeLoopRewindOverlay.IsPlaying,
                MapTransitionLoadingController.IsAnyTransitioning);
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

        private void ApplyLanguageTexture(GameLanguage language)
        {
            _activeLanguage = language;
            var tex = ResolveBannerTexture(language);
            if (_mainImage != null) _mainImage.texture = tex;
            if (_ghostImage != null) _ghostImage.texture = tex;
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

            // Camada 1: Flash incandescente horizontal atrás do emblema
            if (_flashImage != null)
            {
                float fa = Mathf.Clamp01(frame.FlashAlpha * hudAlpha);
                _flashImage.enabled = fa > 0.003f;
                if (_flashImage.enabled)
                {
                    _flashImage.color = new Color(1.00f, 0.86f, 0.42f, fa);
                    var frt = _flashImage.rectTransform;
                    frt.localScale = new Vector3(frame.FlashScaleX, frame.FlashScaleY, 1f);
                    frt.localRotation = Quaternion.Euler(0f, 0f, frame.RotationDegrees * 0.65f);
                }
            }

            // Camada 2: Afterimage fantasma crimson-gold explodindo para fora no slam
            if (_ghostImage != null)
            {
                float ga = hasTex ? Mathf.Clamp01(frame.GhostAlpha * hudAlpha) : 0f;
                _ghostImage.enabled = ga > 0.003f;
                if (_ghostImage.enabled)
                {
                    _ghostImage.color = new Color(1.00f, 0.45f, 0.14f, ga);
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

            // Âncora no terço superior central (y = 74% — abaixo da barra de alvo/chefe e acima do herói/hotbar)
            var anchorGo = new GameObject("CriticalHitBannerAnchor", typeof(RectTransform));
            anchorGo.transform.SetParent(transform, false);
            _stageAnchor = (RectTransform)anchorGo.transform;
            _stageAnchor.anchorMin = new Vector2(0.5f, 0.74f);
            _stageAnchor.anchorMax = new Vector2(0.5f, 0.74f);
            _stageAnchor.pivot = new Vector2(0.5f, 0.5f);
            _stageAnchor.sizeDelta = new Vector2(BannerWidthRefPx, BannerHeightRefPx);
            _stageAnchor.anchoredPosition = Vector2.zero;

            _flashTexture = CreateImpactSlashFlashTexture();
            _flashImage = CreateLayer("ImpactSlashFlash", FlashWidthRefPx, FlashHeightRefPx, _flashTexture);
            _ghostImage = CreateLayer("CritBannerGhost", BannerWidthRefPx, BannerHeightRefPx, null);
            _mainImage = CreateLayer("CritBannerMain", BannerWidthRefPx, BannerHeightRefPx, null);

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
