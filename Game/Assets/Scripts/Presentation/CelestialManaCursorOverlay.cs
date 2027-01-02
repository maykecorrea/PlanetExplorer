using PlanetDiscover.Presentation.Input;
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
        /// <summary>Opcional em testes/capturas: força um modo visual específico (null = automático).</summary>
        public static CursorVisualMode? PreviewVisualMode;
        /// <summary>Opcional em testes/capturas: se &gt;= 0, força o pulso suave de luz azul ao clicar (0–1).</summary>
        public static float PreviewClickPulse = -1f;

        private Canvas _canvas;
        private RectTransform _cursorRt;
        private RawImage _cursorImg;
        private Material _mat;
        private Texture2D _tex;
        private readonly Vector2[] _trailPts = new Vector2[TrailMaxPoints];
        private readonly float[] _trailTimes = new float[TrailMaxPoints];
        private int _trailCount;
        private readonly RectTransform[] _segRt = new RectTransform[TrailMaxPoints - 1];
        private readonly RawImage[] _segImg = new RawImage[TrailMaxPoints - 1];
        private Texture2D _ribbonTex;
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
        private CursorVisualMode _appliedVisualMode = (CursorVisualMode)(-1);
        private float _clickScale = 1f;
        private float _clickPulse;
        private bool _wasLeftHeld;
        private bool _hasContextualOverride;
        private Texture2D _overrideTex;
        private Vector2 _overrideHotspot;
        private Color _overrideTint = Color.white;
        private bool _overrideDirty;

        public CursorVisualMode ActiveVisualMode => _appliedVisualMode;
        public bool IsHidingOsCursor => _hidingOsCursor;
        public bool HasContextualCursorOverride => _hasContextualOverride && _overrideTex != null;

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
            {
                GameCursorTheme.PrewarmCursorTextures();
                Build();
            }
            SubscribeSettings(true);
        }

        /// <summary>
        /// Self-heal: reabilita o GameObject raiz e o componente Canvas do overlay de cursor
        /// caso alguma suspensao de cena ou controlador externo o tenha desabilitado.
        /// </summary>
        public static void EnsureCursorCanvasEnabled()
        {
            if (Instance == null) return;
            if (!Instance.gameObject.activeSelf)
                Instance.gameObject.SetActive(true);
            Instance.EnsureBuilt();
            if (Instance._canvas != null && !Instance._canvas.enabled)
                Instance._canvas.enabled = true;
        }

        /// <summary>
        /// Sobrepoe temporariamente a textura/hotspot/cor da aura do cursor (ex.: cursores contextuais RTS)
        /// dentro do mesmo overlay por software, sem disputar Cursor.visible.
        /// </summary>
        public static void SetContextualCursorOverride(Texture2D tex, Vector2 hotspot, Color tint)
        {
            if (tex == null)
            {
                ClearContextualCursorOverride();
                return;
            }
            Ensure();
            if (Instance == null) return;
            Instance.ApplyContextualOverrideInternal(tex, hotspot, tint);
        }

        /// <summary>Remove a sobreposicao contextual e restaura o cursor padrao no proximo quadro/imediatamente.</summary>
        public static void ClearContextualCursorOverride()
        {
            if (Instance == null) return;
            Instance.ClearContextualOverrideInternal();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!Application.isPlaying) return;
            if (!hasFocus)
            {
                RestoreOsCursorIfNeeded();
                _hasLast = false;
            }
            else
            {
                EnsureBuilt();
                if (_canvas != null && !_canvas.enabled)
                    _canvas.enabled = true;
            }
            GameCursorTheme.OnApplicationFocus(hasFocus);
        }

        /// <summary>Remove o singleton (testes / captura). Não aloca depois de morto.</summary>
        public static void TearDownForTests()
        {
            PreviewTime = -1f;
            PreviewPosition = null;
            PreviewVelocity = new Vector2(float.NaN, float.NaN);
            PreviewForceVisible = false;
            PreviewVisualMode = null;
            PreviewClickPulse = -1f;
            if (Instance == null) return;
            Instance._clickPulse = 0f;
            Instance._wasLeftHeld = false;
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
            if (_ribbonTex != null)
            {
                if (Application.isPlaying) Destroy(_ribbonTex);
                else DestroyImmediate(_ribbonTex);
                _ribbonTex = null;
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
            _canvas.enabled = true;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            scaler.referencePixelsPerUnit = 100f;

            // Segmentos no canvas, atrás da espada, no mesmo espaço da ponta
            // (um RectTransform esticado no meio quebrava o WorldPoint no Camera.Render).
            _ribbonTex = MakeRibbonTexture();
            for (int i = 0; i < _segRt.Length; i++)
            {
                var g = new GameObject("Ribbon" + i, typeof(RectTransform));
                g.transform.SetParent(canvasGo.transform, false);
                _segRt[i] = (RectTransform)g.transform;
                _segRt[i].anchorMin = _segRt[i].anchorMax = Vector2.zero;
                _segRt[i].pivot = new Vector2(0.5f, 0.5f);
                _segImg[i] = g.AddComponent<RawImage>();
                _segImg[i].texture = _ribbonTex;
                _segImg[i].raycastTarget = false;
                g.SetActive(false);
            }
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
                _mat = null;
                RestoreOsCursorIfNeeded();
                if (_shader != null && !_shader.isSupported)
                {
                    Debug.LogError($"[CelestialManaCursor] Shader '{_shader.name}' não é suportado neste hardware/API gráfica (isSupported=false; possível erro de compilação ou FallBack UI/Default) — a aura não pode cair no RawImage estático.");
                }
                else
                {
                    Debug.LogError("[CelestialManaCursor] Shader UI/CelestialManaCursor ausente — a aura não pode cair no RawImage estático.");
                }
            }
            LayoutCursor();
            ApplyAuraFlag(true);
            ApplyHover(true);
            if (_hasContextualOverride && _overrideTex != null)
                ApplyContextualOverrideVisuals(true);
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
            ApplyVisualMode(CursorVisualMode.Combat, force: true);
        }

        private void ApplyVisualMode(CursorVisualMode mode, bool force)
        {
            if (!force && mode == _appliedVisualMode) return;
            _appliedVisualMode = mode;

            float display = GameCursorTheme.DisplaySizeForMode(mode);
            float pad = GameCursorTheme.PaddingForMode(mode);
            float size = GameCursorTheme.OverlaySize(display, pad);
            Vector2 tipUv = GameCursorTheme.TipUvForMode(mode);
            bool isMenuParticles = GameCursorTheme.IsMenuParticleMode(mode);

            _tex = GameCursorTheme.LoadCursorTextureForMode(mode);
            if (_cursorImg != null)
            {
                _cursorImg.texture = _tex;
                _cursorImg.color = Color.white;
            }

            if (_cursorRt != null)
            {
                _cursorRt.sizeDelta = new Vector2(size, size);
                _cursorRt.pivot = GameCursorTheme.OverlayPivot(display, pad, tipUv);
                _cursorRt.anchorMin = _cursorRt.anchorMax = Vector2.zero;
            }

            _appliedPad = GameCursorTheme.OverlayPadUv(display, pad);
            if (_mat != null)
            {
                _mat.SetFloat("_Pad", _appliedPad);
                _mat.SetFloat("_Px", 1f / Mathf.Max(1f, display));
                _mat.SetFloat("_SizePx", size);
                _mat.SetColor("_Color", Color.white);
                _mat.SetFloat("_MenuParticles", isMenuParticles ? 1f : 0f);
                _mat.SetFloat("_ClickPulse", PreviewClickPulse >= 0f ? Mathf.Clamp01(PreviewClickPulse) : _clickPulse);

                // Paleta harmônica da aura por contexto:
                // Combate / Movimento = ciano/violeta celestial | Mão UI = azul-celeste/safira etéreo (combina com a gema da luva) | Interação = ciano/ouro luminoso
                switch (mode)
                {
                    case CursorVisualMode.Combat:
                        _mat.SetColor("_CoreColor", GameCursorTheme.CoreMana);
                        _mat.SetColor("_AccentColor", GameCursorTheme.AccentMana);
                        break;
                    case CursorVisualMode.UiHand:
                        _mat.SetColor("_CoreColor", new Color(0.34f, 0.84f, 1.00f, 1f));
                        _mat.SetColor("_AccentColor", new Color(0.20f, 0.48f, 1.00f, 1f));
                        break;
                    case CursorVisualMode.UiHandGrab:
                        _mat.SetColor("_CoreColor", new Color(0.48f, 0.90f, 1.00f, 1f));
                        _mat.SetColor("_AccentColor", new Color(0.28f, 0.56f, 1.00f, 1f));
                        break;
                    case CursorVisualMode.Interact:
                        _mat.SetColor("_CoreColor", new Color(0.45f, 0.96f, 1.00f, 1f));
                        _mat.SetColor("_AccentColor", new Color(0.96f, 0.78f, 0.36f, 1f));
                        break;
                    default: // Move
                        _mat.SetColor("_CoreColor", GameCursorTheme.CoreMana);
                        _mat.SetColor("_AccentColor", GameCursorTheme.AccentMana);
                        break;
                }
            }
        }

        private void ApplyContextualOverrideInternal(Texture2D tex, Vector2 hotspot, Color tint)
        {
            if (_hasContextualOverride
                && ReferenceEquals(_overrideTex, tex)
                && _overrideHotspot == hotspot
                && _overrideTint == tint)
                return;

            _hasContextualOverride = true;
            _overrideTex = tex;
            _overrideHotspot = hotspot;
            _overrideTint = tint;
            _overrideDirty = true;
            _appliedVisualMode = (CursorVisualMode)(-1);
            _appliedHover = (CursorHoverKind)(-1);

            if (_cursorRt != null && _cursorImg != null)
                ApplyContextualOverrideVisuals(true);
        }

        private void ClearContextualOverrideInternal()
        {
            if (!_hasContextualOverride && _overrideTex == null) return;
            _hasContextualOverride = false;
            _overrideTex = null;
            _overrideHotspot = Vector2.zero;
            _overrideTint = Color.white;
            _overrideDirty = false;
            _appliedVisualMode = (CursorVisualMode)(-1);
            _appliedHover = (CursorHoverKind)(-1);

            if (_cursorRt != null && _cursorImg != null)
            {
                bool leftHeld = Application.isPlaying
                    && UnityEngine.InputSystem.Mouse.current != null
                    && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
                CursorVisualMode mode = ResolveCurrentMode(_lastPos, leftHeld);
                ApplyVisualMode(mode, true);
                ApplyHover(true);
            }
        }

        private void ApplyContextualOverrideVisuals(bool force)
        {
            if (!_hasContextualOverride || _overrideTex == null) return;
            if (!force && !_overrideDirty && _cursorImg != null && ReferenceEquals(_cursorImg.texture, _overrideTex))
                return;
            _overrideDirty = false;

            float display = GameCursorTheme.SwordDisplaySize;
            float pad = GameCursorTheme.AuraPadding;
            float size = GameCursorTheme.OverlaySize(display, pad);
            float w = Mathf.Max(1f, _overrideTex.width);
            float h = Mathf.Max(1f, _overrideTex.height);
            Vector2 tipUv = new Vector2(
                Mathf.Clamp01(_overrideHotspot.x / w),
                Mathf.Clamp01(_overrideHotspot.y / h));

            if (_cursorImg != null)
            {
                _cursorImg.texture = _overrideTex;
                _cursorImg.color = Color.white;
            }

            if (_cursorRt != null)
            {
                _cursorRt.sizeDelta = new Vector2(size, size);
                _cursorRt.pivot = GameCursorTheme.OverlayPivot(display, pad, tipUv);
                _cursorRt.anchorMin = _cursorRt.anchorMax = Vector2.zero;
            }

            _appliedPad = GameCursorTheme.OverlayPadUv(display, pad);
            if (_mat != null)
            {
                _mat.SetFloat("_Pad", _appliedPad);
                _mat.SetFloat("_Px", 1f / Mathf.Max(1f, display));
                _mat.SetFloat("_SizePx", size);
                _mat.SetColor("_Color", Color.white);
                bool isNeutralWhite = _overrideTint.r >= 0.99f && _overrideTint.g >= 0.99f && _overrideTint.b >= 0.99f;
                Color core = isNeutralWhite ? GameCursorTheme.CoreMana : new Color(_overrideTint.r, _overrideTint.g, _overrideTint.b, 1f);
                Color accent = isNeutralWhite
                    ? GameCursorTheme.AccentMana
                    : Color.Lerp(core, new Color(core.r * 0.65f, core.g * 0.65f, core.b * 0.85f, 1f), 0.35f);
                _mat.SetColor("_CoreColor", core);
                _mat.SetColor("_AccentColor", accent);
                _mat.SetFloat("_HoverKind", 0f);
                _mat.SetFloat("_MenuParticles", 0f);
                _mat.SetFloat("_ClickPulse", 0f);
            }
        }

        private CursorVisualMode ResolveCurrentMode(Vector2 screenPos, bool leftHeld)
        {
            if (PreviewVisualMode.HasValue)
                return PreviewVisualMode.Value;

            // Compatibilidade com testes e capturas antigas de EditMode da espada
            if (PreviewForceVisible && !Application.isPlaying)
                return CursorVisualMode.Combat;

            bool overUi = Application.isPlaying && UIInputBlocker.IsPointerOverUi(screenPos);
            return GameCursorTheme.ResolveVisualMode(
                GameCursorTheme.IsUiPointerRequired,
                overUi,
                GameCursorTheme.SoftwareCursorDesired,
                GameCursorTheme.HoverKind,
                GameCursorTheme.IsUiDragging,
                leftHeld);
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
                    RestoreOsCursorIfNeeded();
                    SetShown(false);
                    _hasLast = false;
                    return;
                }
                pos = mouse.position.ReadValue();
            }

            if (!HasAuraMaterial)
            {
                RestoreOsCursorIfNeeded();
                SetShown(false);
                _hasLast = false;
                return;
            }

            bool want = ShouldShowOverlay(PreviewForceVisible, Cursor.visible, _hidingOsCursor, Cursor.lockState,
                GameCursorTheme.IsUiPointerRequired, GameCursorTheme.SoftwareCursorDesired);
            if (!want)
            {
                SetShown(false);
                RestoreOsCursorIfNeeded();
                _hasLast = false;
                return;
            }

            bool leftHeld = Application.isPlaying && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
            CursorVisualMode mode = ResolveCurrentMode(pos, leftHeld);
            if (_hasContextualOverride && _overrideTex != null)
            {
                ApplyContextualOverrideVisuals(false);
            }
            else
            {
                if (_hasContextualOverride && _overrideTex == null)
                {
                    _hasContextualOverride = false;
                    _overrideDirty = false;
                    _appliedVisualMode = (CursorVisualMode)(-1);
                    _appliedHover = (CursorHoverKind)(-1);
                }
                ApplyVisualMode(mode, false);
                ApplyHover(false);
            }

            if (_cursorImg == null || _cursorImg.texture == null)
            {
                RestoreOsCursorIfNeeded();
                SetShown(false);
                _hasLast = false;
                return;
            }

            SetShown(true);
            HideOsCursorInPlay();
            ApplyAuraFlag(false);

            // Micro-press tátil ao clicar (sensação nítida estilo RPG AAA)
            float targetClickScale = leftHeld ? 0.90f : 1.0f;
            _clickScale = dt > 0f ? Mathf.MoveTowards(_clickScale, targetClickScale, dt * 8.5f) : targetClickScale;
            if (_cursorRt != null)
                _cursorRt.localScale = new Vector3(_clickScale, _clickScale, 1f);

            // Pulso suave de luz azul ao clicar/segurar no modo menu (override contextual mantém 0).
            bool activeOverride = _hasContextualOverride && _overrideTex != null;
            bool isMenuParticles = !activeOverride && GameCursorTheme.IsMenuParticleMode(mode);
            if (isMenuParticles)
            {
                if (leftHeld && !_wasLeftHeld)
                {
                    _clickPulse = 1f;
                }
                else
                {
                    float targetFloor = leftHeld ? 0.32f : 0f;
                    _clickPulse = dt > 0f ? Mathf.MoveTowards(_clickPulse, targetFloor, dt * 2.2f) : targetFloor;
                }
            }
            else
            {
                _clickPulse = dt > 0f ? Mathf.MoveTowards(_clickPulse, 0f, dt * 2.2f) : 0f;
            }
            _wasLeftHeld = leftHeld;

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
                float effectivePulse = activeOverride
                    ? 0f
                    : (PreviewClickPulse >= 0f ? Mathf.Clamp01(PreviewClickPulse) : _clickPulse);
                _mat.SetFloat("_AnimTime", t);
                _mat.SetVector("_Velocity", new Vector4(vel.x, vel.y, 0f, 0f));
                _mat.SetFloat("_MenuParticles", isMenuParticles ? 1f : 0f);
                _mat.SetFloat("_ClickPulse", effectivePulse);
            }

            UpdateTrail(pos, vel, t, dt);
        }

        private static Texture2D MakeRibbonTexture()
        {
            const int w = 16, h = 8;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.name = "PD_CursorTrailRibbon";
            for (int y = 0; y < h; y++)
            {
                float v = 1f - Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f;
                v = v * v;
                var c = new Color(1f, 1f, 1f, v);
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, c);
            }
            tex.Apply(false, false);
            return tex;
        }

        private void UpdateTrail(Vector2 pos, Vector2 vel, float t, float dt)
        {
            bool auraOn = _appliedAura;
            if (!auraOn)
            {
                ClearTrailPoints();
                HideRibbonSegs();
                return;
            }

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

            // A fita visível é a do shader (via _Velocity), que entra no Camera.Render.
            HideRibbonSegs();
        }

        private void SetShown(bool shown)
        {
            if (_canvas == null) return;
            if (shown && !_canvas.enabled)
                _canvas.enabled = true;
            if (_canvas.gameObject.activeSelf != shown)
                _canvas.gameObject.SetActive(shown);
        }

        public bool IsShown => _canvas != null && _canvas.enabled && _canvas.gameObject.activeSelf;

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
            HideRibbonSegs();
            _hasLast = false;
            _velocity = Vector2.zero;
        }

        private void ClearTrailPoints()
        {
            _trailCount = 0;
        }

        private void HideRibbonSegs()
        {
            if (_segRt == null) return;
            for (int i = 0; i < _segRt.Length; i++)
            {
                if (_segRt[i] != null && _segRt[i].gameObject.activeSelf)
                    _segRt[i].gameObject.SetActive(false);
            }
        }

        private void HideOsCursorInPlay()
        {
            if (!Application.isPlaying) return;
            if (!HasAuraMaterial || _cursorImg == null || _cursorImg.texture == null)
            {
                RestoreOsCursorIfNeeded();
                return;
            }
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
            // Fomos nós que escondemos o cursor do SO: devolve-o sempre (a menos que alguém tenha travado o mouse de propósito).
            // Antes só devolvia com UI aberta -> ao sair do combate (SoftwareCursorDesired=false) os dois sumiam (bug da Nave).
            if (Application.isPlaying && ShouldRestoreOsCursor(Cursor.lockState))
                Cursor.visible = true;
        }

        /// <summary>
        /// Regra pura (testável) de visibilidade do overlay. "Cursor.visible" sozinho é autorreferente: o próprio overlay
        /// esconde o cursor do SO enquanto desenha a espada, então no quadro seguinte ele lia false e se apagava,
        /// deixando a tela sem cursor nenhum (ex.: Nave-Mãe com o Mapa Estelar aberto, vindo do combate).
        /// Se fomos nós que escondemos o cursor do SO e ninguém travou o mouse, o jogo ainda quer um ponteiro.
        /// </summary>
        public static bool ShouldShowOverlay(bool forceVisible, bool osCursorVisible, bool overlayIsHidingOsCursor,
            CursorLockMode lockState, bool uiPointerRequired, bool softwareCursorDesired)
        {
            if (forceVisible || uiPointerRequired || softwareCursorDesired) return true;
            if (osCursorVisible) return true;
            return overlayIsHidingOsCursor && lockState != CursorLockMode.Locked;
        }

        /// <summary>Regra pura: ao apagar o overlay, devolve o cursor do SO salvo se o mouse não estiver travado.</summary>
        public static bool ShouldRestoreOsCursor(CursorLockMode lockState) => lockState != CursorLockMode.Locked;
    }
}
