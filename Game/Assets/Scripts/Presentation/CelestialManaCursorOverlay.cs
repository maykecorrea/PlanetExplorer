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
        public const int TrailMaxPoints = 16;
        public const float TrailSpeedThreshold = 720f;
        public const float TrailFadeSeconds = 0.15f;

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
        private CelestialManaTrailRibbon _ribbon;
        private readonly Vector2[] _trailPts = new Vector2[TrailMaxPoints];
        private readonly float[] _trailTimes = new float[TrailMaxPoints];
        private int _trailCount;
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
            _ribbon = trailRoot.AddComponent<CelestialManaTrailRibbon>();
            _ribbon.raycastTarget = false;
            _trailCount = 0;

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
                _cursorImg.color = Color.white;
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
                _mat.SetFloat("_Px", 1f / Mathf.Max(1f, display));
                _mat.SetColor("_CoreColor", GameCursorTheme.CoreMana);
                _mat.SetColor("_AccentColor", GameCursorTheme.AccentMana);
                _mat.SetColor("_Color", Color.white);
            }
            if (_cursorImg != null)
                _cursorImg.color = Color.white;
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
            if (_cursorImg != null) _cursorImg.color = Color.white;
            if (_mat != null)
            {
                _mat.SetColor("_Color", Color.white);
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
            if (_ribbon == null) return;
            bool auraOn = _appliedAura;
            if (!auraOn)
            {
                ClearTrailPoints();
                _ribbon.HideRibbon();
                return;
            }

            // A ponta é sempre o ponto 0; os demais envelhecem e somem em TrailFadeSeconds.
            if (_trailCount == 0)
            {
                _trailPts[0] = pos;
                _trailTimes[0] = t;
                _trailCount = 1;
            }
            else if ((pos - _trailPts[0]).sqrMagnitude >= 2.25f && dt > 0f)
            {
                int n = Mathf.Min(_trailCount + 1, TrailMaxPoints);
                for (int i = n - 1; i >= 1; i--)
                {
                    _trailPts[i] = _trailPts[i - 1];
                    _trailTimes[i] = _trailTimes[i - 1];
                }
                _trailPts[0] = pos;
                _trailTimes[0] = t;
                _trailCount = n;
            }
            else
            {
                _trailPts[0] = pos;
                _trailTimes[0] = t;
            }

            int keep = 0;
            for (int i = 0; i < _trailCount; i++)
            {
                float age = t - _trailTimes[i];
                if (i == 0 || (age >= 0f && age <= TrailFadeSeconds))
                {
                    if (keep != i)
                    {
                        _trailPts[keep] = _trailPts[i];
                        _trailTimes[keep] = _trailTimes[i];
                    }
                    keep++;
                }
            }
            _trailCount = keep;

            Color core = GameCursorTheme.CoreMana;
            Color accent = GameCursorTheme.AccentMana;
            if (_appliedHover == CursorHoverKind.Attack)
            {
                core = new Color(1f, 0.36f, 0.08f, 1f);
                accent = new Color(1f, 0.72f, 0.16f, 1f);
            }
            else if (_appliedHover == CursorHoverKind.Interact)
            {
                core = new Color(0.45f, 0.97f, 1f, 1f);
                accent = new Color(0.55f, 0.72f, 1f, 1f);
            }

            float speed = vel.magnitude;
            // Fita curta: mais visível quando o mouse corre, some em 0,15 s.
            float speedK = Mathf.Clamp01(speed / TrailSpeedThreshold);
            _ribbon.SetRibbon(
                _trailPts, _trailTimes, _trailCount, t, TrailFadeSeconds,
                Color.Lerp(core, accent, 0.3f), speedK,
                EventCamera());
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
            ClearTrailPoints();
            if (_ribbon != null) _ribbon.HideRibbon();
            _hasLast = false;
            _velocity = Vector2.zero;
        }

        private void ClearTrailPoints()
        {
            _trailCount = 0;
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

    /// <summary>
    /// Fita suave do rastro, desenhada a partir da ponta. Não usa a sprite da espada.
    /// </summary>
    internal sealed class CelestialManaTrailRibbon : MaskableGraphic
    {
        private const int Max = CelestialManaCursorOverlay.TrailMaxPoints;
        private readonly Vector2[] _local = new Vector2[Max];
        private readonly float[] _alpha = new float[Max];
        private int _count;
        private float _halfWidth = 4.5f;

        public override Texture mainTexture => s_WhiteTexture;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void HideRibbon()
        {
            if (_count == 0) return;
            _count = 0;
            SetVerticesDirty();
        }

        public void SetRibbon(
            Vector2[] screenPts, float[] times, int count, float now, float fade,
            Color color, float speedK, Camera eventCam)
        {
            var rt = rectTransform;
            int n = 0;
            if (count >= 2 && rt != null)
            {
                for (int i = 0; i < count && n < Max; i++)
                {
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                            rt, screenPts[i], eventCam, out var local))
                        continue;
                    float age = now - times[i];
                    float k = i == 0 ? 1f : Mathf.Clamp01(1f - age / Mathf.Max(1e-4f, fade));
                    // Devagar quase some; no movimento rápido fica uma fita curta e legível.
                    float a = k * k * Mathf.Lerp(0.16f, 0.72f, speedK);
                    if (a < 0.02f && i > 0) continue;
                    _local[n] = local;
                    _alpha[n] = a;
                    n++;
                }
            }
            _count = n;
            this.color = color;
            SetVerticesDirty();
            // Camera.Render no executeMethod não espera o rebuild tardio do Canvas.
            Rebuild(CanvasUpdate.PreRender);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_count < 2) return;

            for (int i = 0; i < _count - 1; i++)
            {
                Vector2 a = _local[i];
                Vector2 b = _local[i + 1];
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 0.25f) continue;
                Vector2 n = new Vector2(-d.y, d.x) / len;
                float w0 = _halfWidth * Mathf.Lerp(1f, 0.25f, i / (float)Mathf.Max(1, _count - 1));
                float w1 = _halfWidth * Mathf.Lerp(1f, 0.25f, (i + 1) / (float)Mathf.Max(1, _count - 1));
                Color32 c0 = (Color32)new Color(color.r, color.g, color.b, _alpha[i]);
                Color32 c1 = (Color32)new Color(color.r, color.g, color.b, _alpha[i + 1]);

                // 3 faixas: bordas com alpha 0 para a fita ficar macia, sem recorte quadrado.
                AddSoftSeg(vh, a, b, n, w0, w1, c0, c1);
            }
        }

        private void AddSoftSeg(
            VertexHelper vh, Vector2 a, Vector2 b, Vector2 n,
            float w0, float w1, Color32 c0, Color32 c1)
        {
            Color32 z0 = c0; z0.a = 0;
            Color32 z1 = c1; z1.a = 0;
            int start = vh.currentVertCount;
            vh.AddVert(a - n * w0, z0, Vector2.zero);
            vh.AddVert(a, c0, Vector2.zero);
            vh.AddVert(a + n * w0, z0, Vector2.zero);
            vh.AddVert(b - n * w1, z1, Vector2.zero);
            vh.AddVert(b, c1, Vector2.zero);
            vh.AddVert(b + n * w1, z1, Vector2.zero);
            vh.AddTriangle(start + 0, start + 1, start + 4);
            vh.AddTriangle(start + 0, start + 4, start + 3);
            vh.AddTriangle(start + 1, start + 2, start + 5);
            vh.AddTriangle(start + 1, start + 5, start + 4);
        }
    }
}
