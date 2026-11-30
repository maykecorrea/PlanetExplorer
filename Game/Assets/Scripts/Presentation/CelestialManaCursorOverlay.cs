using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Cursor de espada em overlay de tela, com aura de mana celestial animada (shader + rastro curto).
    /// Fica acima de toda a UI (sorting 32000), esconde o cursor do SO enquanto está visível,
    /// e não aloca por quadro. Nasce sozinho em Play.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(32000)]
    public sealed class CelestialManaCursorOverlay : MonoBehaviour
    {
        public const int TrailGhosts = 8;
        public const float TrailSpeedThreshold = 720f;
        public const float TrailFadeSeconds = 0.16f;

        public static CelestialManaCursorOverlay Instance { get; private set; }

        /// <summary>Se &gt;= 0, o shader e o rastro usam este tempo (captura / testes) em vez de Time.unscaledTime.</summary>
        public static float PreviewTime = -1f;
        /// <summary>Se definido, o overlay ignora o mouse e fica neste ponto de tela.</summary>
        public static Vector2? PreviewPosition;
        /// <summary>Velocidade simulada (px/s) para o rastro na captura. NaN = usar o movimento real.</summary>
        public static Vector2 PreviewVelocity = new Vector2(float.NaN, float.NaN);
        /// <summary>Força o overlay visível (captura em EditMode, sem Play).</summary>
        public static bool PreviewForceVisible;

        private Canvas _canvas;
        private RectTransform _cursorRt;
        private RawImage _cursorImg;
        private Material _mat;
        private Texture2D _tex;
        private readonly RectTransform[] _trailRt = new RectTransform[TrailGhosts];
        private readonly RawImage[] _trailImg = new RawImage[TrailGhosts];
        private readonly Vector2[] _trailPos = new Vector2[TrailGhosts];
        private readonly float[] _trailBirth = new float[TrailGhosts];
        private int _trailIndex;
        private Vector2 _lastPos;
        private float _lastTime;
        private Vector2 _velocity;
        private bool _hasLast;
        private bool _hidingOsCursor;
        private bool _subscribed;
        private Shader _shader;
        private float _appliedPad = -1f;
        private bool _appliedAura = true;
        private CursorHoverKind _appliedHover = (CursorHoverKind)(-1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!Application.isPlaying) return;
            Ensure();
        }

        public static CelestialManaCursorOverlay Ensure()
        {
            if (Instance == null)
            {
                var go = new GameObject("PD_CelestialManaCursor");
                if (Application.isPlaying)
                    Object.DontDestroyOnLoad(go);
                var created = go.AddComponent<CelestialManaCursorOverlay>();
                // Em batchmode/-executeMethod o Awake pode não rodar; não dependemos dele.
                if (Instance == null)
                    Instance = created;
            }
            if (Instance != null)
                Instance.EnsureBuilt();
            return Instance;
        }

        /// <summary>Garante canvas e quad da espada, mesmo se o Awake do EditMode não tiver rodado.</summary>
        private void EnsureBuilt()
        {
            if (_canvas == null || _cursorRt == null)
                Build();
            SubscribeSettings(true);
        }

        /// <summary>Remove o singleton (testes / captura). Não aloca depois de morto.</summary>
        public static void TearDownForTests()
        {
            PreviewTime = -1f;
            PreviewPosition = null;
            PreviewVelocity = new Vector2(float.NaN, float.NaN);
            PreviewForceVisible = false;
            if (Instance == null) return;
            var go = Instance.gameObject;
            Instance = null;
            Object.DestroyImmediate(go);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Build();
            SubscribeSettings(true);
        }

        private void OnDestroy()
        {
            SubscribeSettings(false);
            if (Instance == this) Instance = null;
            if (_mat != null)
            {
                if (Application.isPlaying) Destroy(_mat);
                else DestroyImmediate(_mat);
                _mat = null;
            }
            RestoreOsCursorIfNeeded();
        }

        private void SubscribeSettings(bool on)
        {
            if (on)
            {
                if (_subscribed) return;
                GameSettingsManager.OnSettingsChanged += OnSettingsChanged;
                _subscribed = true;
            }
            else if (_subscribed)
            {
                GameSettingsManager.OnSettingsChanged -= OnSettingsChanged;
                _subscribed = false;
            }
        }

        private void OnSettingsChanged()
        {
            ApplyAuraFlag(true);
        }

        private void Build()
        {
            if (_canvas != null && _cursorRt != null) return;
            for (int i = transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(transform.GetChild(i).gameObject);
            _canvas = null;
            _cursorRt = null;

            _tex = GameCursorTheme.LoadSoftwareCursorTexture();
            _shader = GameCursorTheme.LoadAuraShader();

            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = GameCursorTheme.OverlaySortingOrder;
            _canvas.pixelPerfect = true;
            _canvas.overrideSorting = true;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            scaler.referencePixelsPerUnit = 100f;

            var trailRoot = new GameObject("Trail", typeof(RectTransform));
            trailRoot.transform.SetParent(canvasGo.transform, false);
            Stretch(trailRoot.GetComponent<RectTransform>());
            for (int i = 0; i < TrailGhosts; i++)
            {
                var g = new GameObject("Ghost" + i, typeof(RectTransform));
                g.transform.SetParent(trailRoot.transform, false);
                _trailRt[i] = (RectTransform)g.transform;
                _trailImg[i] = g.AddComponent<RawImage>();
                _trailImg[i].texture = _tex;
                _trailImg[i].raycastTarget = false;
                _trailImg[i].color = new Color(GameCursorTheme.CoreMana.r, GameCursorTheme.CoreMana.g, GameCursorTheme.CoreMana.b, 0f);
                _trailRt[i].gameObject.SetActive(false);
                _trailBirth[i] = -10f;
            }

            var cursorGo = new GameObject("Sword", typeof(RectTransform));
            cursorGo.transform.SetParent(canvasGo.transform, false);
            _cursorRt = (RectTransform)cursorGo.transform;
            _cursorImg = cursorGo.AddComponent<RawImage>();
            _cursorImg.texture = _tex;
            _cursorImg.raycastTarget = false;
            if (GameCursorTheme.IsAuraShader(_shader))
            {
                _mat = new Material(_shader) { name = "PD_CelestialManaCursor_Runtime" };
                _cursorImg.material = _mat;
                for (int i = 0; i < TrailGhosts; i++)
                    _trailImg[i].material = _mat;
            }
            else
            {
                Debug.LogError("[CelestialManaCursor] Shader UI/CelestialManaCursor ausente — a aura não pode cair no RawImage estático.");
            }
            LayoutCursor();
            ApplyAuraFlag(true);
            ApplyHover(true);
            _canvas.gameObject.SetActive(false);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        private void LayoutCursor()
        {
            float display = GameCursorTheme.SwordDisplaySize;
            float pad = GameCursorTheme.AuraPadding;
            float size = GameCursorTheme.OverlaySize(display, pad);
            _cursorRt.sizeDelta = new Vector2(size, size);
            _cursorRt.pivot = GameCursorTheme.OverlayPivot(display, pad, GameCursorTheme.SwordTipUv);
            _cursorRt.anchorMin = _cursorRt.anchorMax = Vector2.zero;
            _appliedPad = GameCursorTheme.OverlayPadUv(display, pad);
            if (_mat != null)
            {
                _mat.SetFloat("_Pad", _appliedPad);
                _mat.SetColor("_CoreColor", GameCursorTheme.CoreMana);
                _mat.SetColor("_AccentColor", GameCursorTheme.AccentMana);
            }
            for (int i = 0; i < TrailGhosts; i++)
            {
                _trailRt[i].sizeDelta = new Vector2(size, size);
                _trailRt[i].pivot = _cursorRt.pivot;
                _trailRt[i].anchorMin = _trailRt[i].anchorMax = Vector2.zero;
            }
        }

        private void ApplyAuraFlag(bool force)
        {
            bool on = true;
            try
            {
                GameSettingsManager.EnsureLoaded();
                on = GameSettingsManager.CursorManaAuraEnabled;
            }
            catch { on = true; }
            if (!force && on == _appliedAura) return;
            _appliedAura = on;
            if (_mat != null) _mat.SetFloat("_Aura", on ? 1f : 0f);
        }

        private void ApplyHover(bool force)
        {
            var kind = GameCursorTheme.HoverKind;
            if (!force && kind == _appliedHover) return;
            _appliedHover = kind;
            Color tint = GameCursorTheme.TintFor(kind);
            if (_cursorImg != null) _cursorImg.color = tint;
            if (_mat != null)
            {
                _mat.SetColor("_Color", tint);
                _mat.SetFloat("_HoverKind", (float)kind);
            }
        }

        private void LateUpdate()
        {
            Tick(Time.unscaledDeltaTime, Time.unscaledTime);
        }

        /// <summary>Passo do overlay (Play e captura). Sem alocação.</summary>
        public void Tick(float dt, float unscaledTime)
        {
            EnsureBuilt();
            if (_cursorRt == null || _canvas == null) return;
            float t = PreviewTime >= 0f ? PreviewTime : unscaledTime;
            Vector2 pos;
            if (PreviewPosition.HasValue) pos = PreviewPosition.Value;
            else
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse == null)
                {
                    SetShown(false);
                    return;
                }
                pos = mouse.position.ReadValue();
            }

            bool want = PreviewForceVisible
                        || Cursor.visible
                        || GameCursorTheme.IsUiPointerRequired
                        || GameCursorTheme.SoftwareCursorDesired;
            if (!want)
            {
                SetShown(false);
                RestoreOsCursorIfNeeded();
                _hasLast = false;
                return;
            }

            SetShown(true);
            HideOsCursorInPlay();
            ApplyAuraFlag(false);
            ApplyHover(false);

            // Teleporte (captura/teste): não herda velocidade nem rastro do salto.
            if (_hasLast && (pos - _lastPos).sqrMagnitude > 200f * 200f)
                ClearTrail();

            ApplyScreenPosition(_cursorRt, pos);

            Vector2 vel;
            if (!float.IsNaN(PreviewVelocity.x)) vel = PreviewVelocity;
            else if (_hasLast)
            {
                float step = Mathf.Max(1e-4f, t - _lastTime);
                vel = (pos - _lastPos) / step;
            }
            else vel = _velocity;
            _velocity = vel;
            _lastPos = pos;
            _lastTime = t;
            _hasLast = true;

            if (_mat != null)
            {
                _mat.SetFloat("_AnimTime", t);
                _mat.SetVector("_Velocity", new Vector4(vel.x, vel.y, 0f, 0f));
            }

            UpdateTrail(pos, vel, t, dt);
        }

        private void UpdateTrail(Vector2 pos, Vector2 vel, float t, float dt)
        {
            bool auraOn = _appliedAura;
            float speed = vel.magnitude;
            if (auraOn && speed >= TrailSpeedThreshold && dt > 0f)
            {
                _trailIndex = (_trailIndex + 1) % TrailGhosts;
                _trailPos[_trailIndex] = pos;
                _trailBirth[_trailIndex] = t;
            }

            Color core = GameCursorTheme.CoreMana;
            for (int i = 0; i < TrailGhosts; i++)
            {
                float age = t - _trailBirth[i];
                if (!auraOn || _trailBirth[i] < 0f || age < 0f || age > TrailFadeSeconds)
                {
                    if (_trailRt[i].gameObject.activeSelf)
                        _trailRt[i].gameObject.SetActive(false);
                    continue;
                }
                if (!_trailRt[i].gameObject.activeSelf)
                    _trailRt[i].gameObject.SetActive(true);
                float k = 1f - age / TrailFadeSeconds;
                ApplyScreenPosition(_trailRt[i], _trailPos[i]);
                // Rastro curto e fraco — só ajuda quando o mouse corre.
                float a = 0.48f * k * k;
                _trailImg[i].color = new Color(core.r, core.g, core.b, a);
            }
        }

        private void SetShown(bool shown)
        {
            if (_canvas != null && _canvas.gameObject.activeSelf != shown)
                _canvas.gameObject.SetActive(shown);
        }

        public bool IsShown => _canvas != null && _canvas.gameObject.activeSelf;

        /// <summary>True só quando o material do shader de mana está de fato no RawImage.</summary>
        public bool HasAuraMaterial =>
            _mat != null && _cursorImg != null && _cursorImg.material == _mat
            && GameCursorTheme.IsAuraShader(_mat.shader);

        public Material AuraMaterial => _mat;

        /// <summary>
        /// Captura: o canvas passa a ScreenSpaceCamera para entrar no Camera.Render.
        /// No jogo continua Overlay (sorting 32000). Tick converte o ponto nos dois modos.
        /// </summary>
        public void SetRenderCamera(Camera cam)
        {
            EnsureBuilt();
            if (_canvas == null) return;
            if (cam != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = cam;
                _canvas.planeDistance = 0.5f;
                _canvas.pixelPerfect = false;
            }
            else
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.worldCamera = null;
                _canvas.pixelPerfect = true;
            }
            _canvas.sortingOrder = GameCursorTheme.OverlaySortingOrder;
            _canvas.overrideSorting = true;
        }

        /// <summary>Ponta da espada (pivô) em pixels de tela, origem embaixo à esquerda.</summary>
        public Vector2 TipScreenPosition()
        {
            if (_cursorRt == null) return Vector2.zero;
            Camera eventCam = EventCamera();
            return RectTransformUtility.WorldToScreenPoint(eventCam, _cursorRt.position);
        }

        private Camera EventCamera()
        {
            if (_canvas == null) return null;
            if (_canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return _canvas.worldCamera;
        }

        /// <summary>
        /// Coloca o pivô (ponta da espada) no pixel de tela. Não usar
        /// ScreenPointToLocalPointInRectangle + anchoredPosition: o ponto local
        /// nasce no pivô do pai (centro do canvas) e os anchors da espada são (0,0),
        /// o que deslocava a ponta por metade da tela (ex.: 400 px num game view 640×480).
        /// </summary>
        private void ApplyScreenPosition(RectTransform rt, Vector2 screenPos)
        {
            if (rt == null) return;
            var parent = rt.parent as RectTransform;
            if (parent != null &&
                RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, screenPos, EventCamera(), out var world))
            {
                rt.position = world;
                return;
            }
            rt.position = new Vector3(screenPos.x, screenPos.y, 0f);
        }

        /// <summary>Apaga os fantasmas do rastro (teleporte ou início de captura).</summary>
        public void ClearTrail()
        {
            for (int i = 0; i < TrailGhosts; i++)
            {
                _trailBirth[i] = -10f;
                if (_trailRt[i] != null && _trailRt[i].gameObject.activeSelf)
                    _trailRt[i].gameObject.SetActive(false);
            }
            _hasLast = false;
            _velocity = Vector2.zero;
        }

        private void HideOsCursorInPlay()
        {
            if (!Application.isPlaying) return;
            if (!Cursor.visible && Cursor.lockState == CursorLockMode.None)
            {
                _hidingOsCursor = true;
                return;
            }
            Cursor.visible = false;
            _hidingOsCursor = true;
        }

        private void RestoreOsCursorIfNeeded()
        {
            if (!_hidingOsCursor) return;
            _hidingOsCursor = false;
            if (Application.isPlaying && GameCursorTheme.IsUiPointerRequired)
                Cursor.visible = true;
        }
    }
}
