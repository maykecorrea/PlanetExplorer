using PlanetDiscover.Backend;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Overlay de sangue em tela cheia (uGUI, Screen Space Overlay): estágio sutil de aviso (HP ≤ 22%, sai > 25%)
    /// e pulso carmesim crítico lub-dub (HP ≤ 12%, sai > 14%), bem transparente, sem bloquear cliques.
    /// Some em morte, rewind, cutscene/vídeo, loading e menus/modais em tela cheia.
    /// </summary>
    public sealed class LowHpBloodOverlay : MonoBehaviour
    {
        private static LowHpBloodOverlay _instance;

        private Canvas _canvas;
        private RectTransform _root;
        private RectTransform _imageRt;
        private Image _image;
        private AspectRatioFitter _fitter;
        private Sprite _sprite;
        private bool _built;

        private bool _latched;
        private bool _warningLatched;
        private float _visibility;
        private float _warningVisibility;
        private float _lastPulse;
        private float _lastAlpha;
        private GameSession _boundSession;
        private bool _previewMode;
        private float _previewHp = 1f;
        private float _previewTime;
        private bool _previewSuppress;
        private bool _previewSnapHide;
        private LowHpBloodOverlayRules.VitalsSource _lastSource = LowHpBloodOverlayRules.VitalsSource.OnFoot;
        private SpaceFlightWorld3DController _shipCtrl;
        private float _nextShipCtrlScan;

        public bool IsBuilt => _built;
        public bool IsLatched => _latched;
        public bool IsWarningLatched => _warningLatched;
        public float Visibility => _visibility;
        public float WarningVisibility => _warningVisibility;
        public float LastPulse => _lastPulse;
        public float LastAlpha => _lastAlpha;
        public Image OverlayImage => _image;
        public Canvas OverlayCanvas => _canvas;
        public bool BlocksRaycasts =>
            (_image != null && _image.raycastTarget) || GetComponentInChildren<GraphicRaycaster>(true) != null;

        public static LowHpBloodOverlay Instance => _instance;

        public static LowHpBloodOverlay Ensure()
        {
            if (_instance != null)
            {
                _instance.EnsureBuilt();
                return _instance;
            }

            var existing = FindFirstObjectByType<LowHpBloodOverlay>();
            if (existing != null)
            {
                _instance = existing;
                existing.EnsureBuilt();
                return existing;
            }

            var go = new GameObject("LowHpBloodOverlay");
            _instance = go.AddComponent<LowHpBloodOverlay>();
            _instance.EnsureBuilt();
            return _instance;
        }

        public static void ResetForTests()
        {
            _instance = FindFirstObjectByType<LowHpBloodOverlay>();
            if (_instance == null) return;
            var go = _instance.gameObject;
            _instance = null;
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        public void BindSession(GameSession session)
        {
            _boundSession = session;
            _previewMode = false;
        }

        /// <summary>Dirige o overlay sem GameSession (testes EditMode e captura).</summary>
        public void PreviewTick(float hpPercent, float unscaledTime, float dt, bool suppress = false, bool snapHide = false)
        {
            EnsureBuilt();
            _previewMode = true;
            _previewHp = hpPercent;
            _previewTime = unscaledTime;
            _previewSuppress = suppress;
            _previewSnapHide = snapHide;
            ApplyTick(hpPercent, unscaledTime, dt, suppress, snapHide);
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
        }

        private void Update()
        {
            if (!_built) return;
            if (_previewMode)
            {
                ApplyTick(_previewHp, _previewTime, Time.unscaledDeltaTime, _previewSuppress, _previewSnapHide);
                return;
            }

            var session = _boundSession ?? ResolveSession();

            // Modo nave: a vida que importa é o CASCO da nave, nunca o HP do personagem a pé.
            bool menuOpen = MenuOpenState.IsAnyFullMenuOpen;
            if (TryResolveShipHull(session, out bool shipMode, out float hullPct, out bool hullReady))
            {
                SwitchSource(LowHpBloodOverlayRules.VitalsSource.ShipHull);
                bool vVideo = CutsceneVideoOverlayController.AnyPlaying;
                bool vRewind = TimeLoopRewindOverlay.IsPlaying;
                bool vLoading = MapTransitionLoadingController.IsAnyTransitioning;
                bool vSnap = vVideo || vRewind || vLoading || menuOpen;
                bool vSuppress = LowHpBloodOverlayRules.ShouldSuppress(!hullReady, false, vVideo, vRewind, vLoading, menuOpen);
                ApplyTick(hullReady ? hullPct : 1f, Time.unscaledTime, Time.unscaledDeltaTime, vSuppress, vSnap || !hullReady);
                return;
            }
            if (shipMode)
            {
                // Modo nave sem controlador pronto: não usa HP do herói; apaga o overlay.
                SwitchSource(LowHpBloodOverlayRules.VitalsSource.ShipHull);
                ApplyTick(1f, Time.unscaledTime, Time.unscaledDeltaTime, suppress: true, snapHide: true);
                return;
            }
            SwitchSource(LowHpBloodOverlayRules.VitalsSource.OnFoot);

            if (session == null || !TryResolveControlledVitals(session, out int curHp, out int maxHp, out bool dead))
            {
                ApplyTick(1f, Time.unscaledTime, Time.unscaledDeltaTime, suppress: true, snapHide: true);
                return;
            }

            float hp = LowHpBloodOverlayRules.HpPercent(curHp, maxHp);
            bool video = CutsceneVideoOverlayController.AnyPlaying;
            bool rewind = TimeLoopRewindOverlay.IsPlaying;
            bool loading = MapTransitionLoadingController.IsAnyTransitioning;
            bool snap = video || rewind || loading || menuOpen;
            bool suppress = LowHpBloodOverlayRules.ShouldSuppress(false, dead, video, rewind, loading, menuOpen);
            ApplyTick(hp, Time.unscaledTime, Time.unscaledDeltaTime, suppress, snap);
        }

        /// <summary>Ao trocar herói ↔ nave zera trava/fade para o estado de uma fonte não vazar na outra.</summary>
        private void SwitchSource(LowHpBloodOverlayRules.VitalsSource src)
        {
            if (src == _lastSource) return;
            _lastSource = src;
            _latched = false;
            _warningLatched = false;
            _visibility = 0f;
            _warningVisibility = 0f;
            _lastAlpha = 0f;
            _lastPulse = 0f;
            ApplyVisuals();
        }

        /// <summary>
        /// Detecta o modo nave (SpaceFlight3D / controlador 3D ativo) e lê o casco atual em 0..1.
        /// Retorna true somente quando o casco é legível.
        /// </summary>
        private bool TryResolveShipHull(GameSession session, out bool shipMode, out float hullPct, out bool hullReady)
        {
            hullPct = 1f;
            hullReady = false;
            if (_shipCtrl == null && Time.unscaledTime >= _nextShipCtrlScan)
            {
                _nextShipCtrlScan = Time.unscaledTime + 0.5f;
                _shipCtrl = FindFirstObjectByType<SpaceFlightWorld3DController>();
            }
            bool ctrlActive = _shipCtrl != null && _shipCtrl.IsActive;
            bool modeShip = session != null && session.CurrentMode == GameModeState.SpaceFlight3D;
            shipMode = ctrlActive || modeShip;
            if (!shipMode) return false;
            if (_shipCtrl == null || _shipCtrl.CombatState == null) return false;
            var stats = _shipCtrl.CurrentStats;
            hullPct = LowHpBloodOverlayRules.HullPercent(_shipCtrl.CombatState.CurrentHullHp, stats.MaxHullHp);
            hullReady = true;
            return true;
        }

        private void ApplyTick(float hpPercent, float unscaledTime, float dt, bool suppress, bool snapHide)
        {
            _warningLatched = LowHpBloodOverlayRules.ShouldLatchWarning(hpPercent, _warningLatched);
            _latched = LowHpBloodOverlayRules.ShouldLatchCritical(hpPercent, _latched);
            bool wantWarning = _warningLatched && !suppress;
            bool wantCritical = _latched && !suppress;
            _warningVisibility = LowHpBloodOverlayRules.StepVisibility(_warningVisibility, wantWarning, snapHide, dt);
            _visibility = LowHpBloodOverlayRules.StepVisibility(_visibility, wantCritical, snapHide, dt);

            float critPulse = wantCritical || _visibility > 0.001f
                ? LowHpBloodOverlayRules.ComputePulse(unscaledTime, LowHpBloodOverlayRules.PulseRate(hpPercent))
                : 0f;
            float warnPulse = wantWarning || _warningVisibility > 0.001f
                ? LowHpBloodOverlayRules.ComputePulse(unscaledTime, LowHpBloodOverlayRules.WarningPulseRate)
                : 0f;
            float critAlpha = LowHpBloodOverlayRules.ImageAlpha(critPulse, _visibility);
            float warnAlpha = LowHpBloodOverlayRules.WarningImageAlpha(warnPulse, _warningVisibility);

            _lastPulse = (wantCritical || _visibility > 0.001f) ? critPulse : warnPulse;
            _lastAlpha = Mathf.Max(critAlpha, warnAlpha);
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (_image == null || _canvas == null) return;
            bool show = (_visibility > 0.001f || _warningVisibility > 0.001f) && _lastAlpha > 0.001f;
            if (_canvas.enabled != show) _canvas.enabled = show;
            var c = _image.color;
            c.r = 1f;
            c.g = 1f;
            c.b = 1f;
            c.a = show ? _lastAlpha : 0f;
            _image.color = c;
            if (show) FitCover();
        }

        private void FitCover()
        {
            if (_imageRt == null || _root == null) return;
            float texW = _sprite != null ? _sprite.rect.width : 2048f;
            float texH = _sprite != null ? _sprite.rect.height : 1143f;
            if (texH <= 0.01f) return;
            if (_fitter != null)
            {
                float aspect = texW / texH;
                if (!Mathf.Approximately(_fitter.aspectRatio, aspect))
                    _fitter.aspectRatio = aspect;
            }

            var parent = _root.rect.size;
            Vector2 cover = LowHpBloodOverlayRules.CoverSize(texW, texH, parent.x, parent.y);
            if (cover.x <= 0.01f || cover.y <= 0.01f) return;
            if (_fitter == null)
            {
                _imageRt.anchorMin = _imageRt.anchorMax = new Vector2(0.5f, 0.5f);
                _imageRt.pivot = new Vector2(0.5f, 0.5f);
                _imageRt.anchoredPosition = Vector2.zero;
                _imageRt.sizeDelta = cover;
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;

            _canvas = GetComponent<Canvas>();
            if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = LowHpBloodOverlayRules.SortingOrder;
            _canvas.pixelPerfect = false;
            _canvas.overrideSorting = true;

            // Sem GraphicRaycaster: o overlay nunca intercepta cliques da HUD / Pausa Tática.
            var stray = GetComponent<GraphicRaycaster>();
            if (stray != null)
            {
                if (Application.isPlaying) Destroy(stray);
                else DestroyImmediate(stray);
            }

            _root = gameObject.GetComponent<RectTransform>();
            if (_root == null) _root = gameObject.AddComponent<RectTransform>();
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;

            var imgGo = new GameObject("BloodOverlayImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            imgGo.transform.SetParent(transform, false);
            _imageRt = imgGo.GetComponent<RectTransform>();
            _imageRt.anchorMin = Vector2.zero;
            _imageRt.anchorMax = Vector2.one;
            _imageRt.offsetMin = Vector2.zero;
            _imageRt.offsetMax = Vector2.zero;
            _image = imgGo.GetComponent<Image>();
            _image.raycastTarget = false;
            _image.maskable = false;
            _image.preserveAspect = false;
            _image.type = Image.Type.Simple;
            _image.color = new Color(1f, 1f, 1f, 0f);

            _sprite = LoadSprite();
            if (_sprite != null)
            {
                _image.sprite = _sprite;
                _fitter = imgGo.AddComponent<AspectRatioFitter>();
                _fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                float h = _sprite.rect.height > 0f ? _sprite.rect.height : 1f;
                _fitter.aspectRatio = _sprite.rect.width / h;
            }

            _canvas.enabled = false;
            _built = true;
            FitCover();
        }

        private static Sprite LoadSprite()
        {
            var sprite = Resources.Load<Sprite>(LowHpBloodOverlayRules.TextureResourcePath);
            if (sprite != null) return sprite;
            var tex = Resources.Load<Texture2D>(LowHpBloodOverlayRules.TextureResourcePath);
            if (tex == null) return null;
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect);
        }

        public static GameSession ResolveSession()
        {
            if (KharDunSceneRuntimeController.SharedPhase1Session != null)
                return KharDunSceneRuntimeController.SharedPhase1Session;
            var khar = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (khar != null && khar.Session != null) return khar.Session;
            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null && boot.Session != null) return boot.Session;
            return null;
        }

        /// <summary>
        /// Vida do herói controlado: na arena 360° lê o combatente FFXI do líder;
        /// no mundo / tático lê <c>PlayerSquad[0]</c>.
        /// </summary>
        public static bool TryResolveControlledVitals(GameSession session, out int currentHp, out int maxHp, out bool isDead)
        {
            currentHp = 1;
            maxHp = 1;
            isDead = false;
            if (session == null) return false;

            if (session.CurrentMode == GameModeState.FreeRoamArenaCombat && session.ArenaCombat != null)
            {
                var arena = session.ArenaCombat.Get(session.ArenaLeaderUnitId)
                            ?? session.ArenaCombat.Combatants.Find(c => c.IsPlayerTeam);
                if (arena != null)
                {
                    currentHp = arena.CurrentHp;
                    maxHp = arena.MaxHp;
                    isDead = arena.CurrentHp <= 0 || !arena.IsAlive;
                    return true;
                }
            }

            if (session.PlayerSquad == null || session.PlayerSquad.Count == 0 || session.PlayerSquad[0] == null)
                return false;
            var unit = session.PlayerSquad[0];
            currentHp = unit.CurrentHp;
            maxHp = unit.MaxHp;
            isDead = unit.CurrentHp <= 0 || !unit.IsAlive;
            return true;
        }
    }
}
