using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aura vermelha suave e pulsante nas bordas da tela (uGUI, Screen Space Overlay, sem raycast) enquanto o herói está em
    /// combate e um painel em tela cheia está aberto (inventário, ficha, diário, loja...). O combate controlador alimenta o
    /// estado por <see cref="Drive"/> a cada frame; se o sinal para de chegar, a aura some com fade.
    /// </summary>
    public sealed class CombatEdgeAuraOverlay : MonoBehaviour
    {
        private static CombatEdgeAuraOverlay _instance;
        private const float SignalStaleSeconds = 0.5f;

        private Canvas _canvas;
        private Image _image;
        private Sprite _sprite;
        private Texture2D _tex;
        private bool _built;
        private float _visibility;
        private float _lastPulse;
        private float _lastAlpha;
        private bool _wantVisible;
        private bool _suppress;
        private float _lastDriveTime = -999f;
        private float _lastScreenH = -1f;

        public static CombatEdgeAuraOverlay Instance => _instance;
        public bool IsBuilt => _built;
        public float Visibility => _visibility;
        public float LastAlpha => _lastAlpha;
        public Image OverlayImage => _image;
        public Canvas OverlayCanvas => _canvas;

        public static CombatEdgeAuraOverlay Ensure()
        {
            if (_instance != null) { _instance.EnsureBuilt(); return _instance; }
            var existing = FindFirstObjectByType<CombatEdgeAuraOverlay>();
            if (existing != null) { _instance = existing; existing.EnsureBuilt(); return existing; }
            var go = new GameObject("CombatEdgeAuraOverlay");
            _instance = go.AddComponent<CombatEdgeAuraOverlay>();
            _instance.EnsureBuilt();
            return _instance;
        }

        /// <summary>Chamado todo frame pelo combate: <paramref name="inCombat"/> = HeroCombatReadyRules.IsInCombat.</summary>
        public static void Drive(bool inCombat, bool fullScreenPanelOpen, bool heroDead)
        {
            bool show = CombatEdgeAuraRules.ShouldShow(inCombat, fullScreenPanelOpen, heroDead, suppress: false);
            if (!show && _instance == null) return; // nada a esconder: não cria o overlay à toa
            var o = Ensure();
            o._wantVisible = show;
            o._lastDriveTime = Time.unscaledTime;
        }

        public static void ResetForTests()
        {
            _instance = FindFirstObjectByType<CombatEdgeAuraOverlay>();
            if (_instance == null) return;
            var go = _instance.gameObject;
            _instance = null;
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
        }

        /// <summary>Avança a aura sem depender do Update (testes EditMode e captura).</summary>
        public void PreviewTick(bool wantVisible, float unscaledTime, float dt, bool snapHide = false)
        {
            EnsureBuilt();
            Apply(wantVisible, unscaledTime, dt, snapHide);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_sprite != null) { if (Application.isPlaying) Destroy(_sprite); else DestroyImmediate(_sprite); }
            if (_tex != null) { if (Application.isPlaying) Destroy(_tex); else DestroyImmediate(_tex); }
        }

        private void Update()
        {
            if (!_built) return;
            float now = Time.unscaledTime;
            bool fresh = now - _lastDriveTime <= SignalStaleSeconds;
            bool video = CutsceneVideoOverlayController.AnyPlaying;
            bool rewind = TimeLoopRewindOverlay.IsPlaying;
            bool loading = MapTransitionLoadingController.IsAnyTransitioning;
            Apply(_wantVisible && fresh && !video && !rewind && !loading, now, Time.unscaledDeltaTime, video || rewind || loading);
        }

        private void Apply(bool wantVisible, float unscaledTime, float dt, bool snapHide)
        {
            _visibility = CombatEdgeAuraRules.StepVisibility(_visibility, wantVisible, snapHide, dt);
            _lastPulse = _visibility > 0.001f ? CombatEdgeAuraRules.ComputePulse(unscaledTime) : 0f;
            _lastAlpha = CombatEdgeAuraRules.ImageAlpha(_lastPulse, _visibility);
            if (_image == null || _canvas == null) return;
            bool show = _visibility > 0.001f && _lastAlpha > 0.001f;
            if (_canvas.enabled != show) _canvas.enabled = show;
            var c = CombatEdgeAuraRules.AuraColor;
            c.a = show ? _lastAlpha : 0f;
            _image.color = c;
            if (show && !Mathf.Approximately(_lastScreenH, Screen.height))
            {
                _lastScreenH = Screen.height;
                _image.pixelsPerUnitMultiplier = CombatEdgeAuraRules.PixelsPerUnitMultiplier(Screen.height);
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _canvas = GetComponent<Canvas>();
            if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = CombatEdgeAuraRules.SortingOrder;
            _canvas.overrideSorting = true;
            _canvas.pixelPerfect = false;
            // Sem GraphicRaycaster: nunca intercepta cliques do inventário.
            var stray = GetComponent<GraphicRaycaster>();
            if (stray != null) { if (Application.isPlaying) Destroy(stray); else DestroyImmediate(stray); }

            int n = CombatEdgeAuraRules.TextureSize;
            _tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "CombatEdgeAura_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(CombatEdgeAuraRules.EdgeAlpha(x, y, n)) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            _tex.SetPixels32(px);
            _tex.Apply(false, true);
            float b = CombatEdgeAuraRules.TextureBorder;
            _sprite = Sprite.Create(_tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
            _sprite.name = "CombatEdgeAura_Sprite";
            _sprite.hideFlags = HideFlags.HideAndDontSave;

            var imgGo = new GameObject("Aura", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            imgGo.transform.SetParent(transform, false);
            var rt = (RectTransform)imgGo.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            _image = imgGo.GetComponent<Image>();
            _image.sprite = _sprite;
            _image.type = Image.Type.Sliced;
            _image.fillCenter = false;
            _image.raycastTarget = false;
            _image.pixelsPerUnitMultiplier = CombatEdgeAuraRules.PixelsPerUnitMultiplier(Mathf.Max(1, Screen.height));
            _image.color = new Color(CombatEdgeAuraRules.AuraColor.r, CombatEdgeAuraRules.AuraColor.g, CombatEdgeAuraRules.AuraColor.b, 0f);
            _canvas.enabled = false;
            _built = true;
        }
    }
}
