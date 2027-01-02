using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Palco 3D dedicado com RenderTexture transparente para exibir a Nave selecionada em 3D flutuando
    /// à direita no Menu Exclusivo da Nave (<see cref="ShipEquipmentModalView"/>),
    /// seguindo exatamente a mesma lógica isolada do <see cref="Hero3DInspectionStage"/>.
    /// </summary>
    public sealed class Ship3DInspectionStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(1700f, -6000f, 500f);
        public const int StageTextureWidth = 1600;
        public const int StageTextureHeight = 760;
        public const float DefaultYawDegrees = -34f;
        public const float DefaultPitchDegrees = 10f;
        public const float DefaultCamDistance = 5.15f;
        private const float MinCamDistance = 2.60f;
        private const float MaxCamDistance = 8.20f;
        private const float TurntableY = -0.98f;

        private GameObject _stageRoot;
        private Camera _stageCam;
        private Transform _shipPivot;
        private Transform _turntableRoot;
        private Transform _outerCompassPivot;
        private GameObject _shipModel;
        private Vfx.HangarIdleJetTurbineController _idleTurbines;
        private string _displayedShipId = "";
        private readonly List<Material> _shipRuntimeMats = new List<Material>();
        private readonly List<Material> _stageRuntimeMats = new List<Material>();
        private readonly List<LineRenderer> _turntableRings = new List<LineRenderer>();
        private readonly List<Color> _turntableBaseColors = new List<Color>();
        private RenderTexture _renderTex;
        private Light _keyLight;
        private Light _rimLight;
        private Light _fillLight;
        private Light _bounceLight;
        private readonly List<Light> _suppressedSceneLights = new List<Light>(16);
        private bool _stageLightsActive;
        private bool _savedFogEnabled;
        private AmbientMode _savedAmbientMode;
        private Color _savedAmbientLight;
        private Color _savedAmbientSkyColor;
        private Color _savedAmbientEquatorColor;
        private Color _savedAmbientGroundColor;
        private float _savedAmbientIntensity;
        private Material _savedSkybox;
        private DefaultReflectionMode _savedDefaultReflectionMode;
        private Texture _savedCustomReflectionTexture;
        private float _savedReflectionIntensity;

        private float _yawDegrees = DefaultYawDegrees;
        private float _pitchDegrees = DefaultPitchDegrees;
        private float _camDistance = DefaultCamDistance;
        private float _autoSpinSpeed = 12f;
        private float _compassYaw;
        private float _equipPulseRemaining;
        private bool _stageVisible;

        private const float EquipPulseDuration = 0.62f;
        private const float BaseRimIntensity = 1.65f;
        private const float RimPulseBoost = 0.85f;
        private const float BaseBounceIntensity = 0.62f;
        private const float BouncePulseBoost = 0.45f;
        private static readonly Color BaseRimColor = new Color(0.52f, 0.82f, 1.00f);
        private static readonly Color BaseBounceColor = new Color(0.36f, 0.62f, 0.86f);
        private static readonly Color PulseRimColor = new Color(1.00f, 0.82f, 0.28f);

        public RenderTexture StageTexture => _renderTex;
        public GameObject ShipModel => _shipModel;
        public Transform ShipPivot => _shipPivot;
        public Camera StageCamera => _stageCam;
        public bool IsStageVisible => _stageVisible;
        public float CurrentYawDegrees => _yawDegrees;
        public float CurrentPitchDegrees => _pitchDegrees;
        public float CurrentZoomDistance => _camDistance;
        public int CurrentZoomPercent => Mathf.RoundToInt((DefaultCamDistance / Mathf.Max(0.1f, _camDistance)) * 100f);

        public void EnsureBuilt()
        {
            EnsureRenderTexture();
            if (_stageRoot != null) return;
            BuildStudioRig();
        }

        public void SetDisplayedShip(PlayableShipDefinition def)
        {
            EnsureBuilt();
            def = def ?? PlayableShipCatalog.Get(PlayableShipCatalog.SovereignShipId);
            if (_shipModel != null && string.Equals(_displayedShipId, def.ShipId, System.StringComparison.OrdinalIgnoreCase))
                return;

            ClearShipModel();

            _displayedShipId = def.ShipId;
            _shipModel = PlayableShipVisualHelper.InstantiateFittedShip(
                def,
                _shipPivot,
                targetRadius: 1.75f,
                lockedHologram: false,
                disableShadows: true,
                createdMaterialsOut: _shipRuntimeMats);

            _idleTurbines = Vfx.HangarIdleJetTurbineController.AttachToFittedShip(
                _shipModel,
                def,
                targetRadius: 1.75f,
                hologramDim: false,
                includePointLight: false,
                includeParticles: true,
                globalIntensity: 0.80f,
                localSimSpace: true,
                ldrSafeStage: true);

            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            if (_stageVisible) RenderSingleFrame();
        }

        public void SetStageVisible(bool visible)
        {
            _stageVisible = visible;
            if (visible) EnsureBuilt();
            if (_stageRoot != null) _stageRoot.SetActive(visible);
            if (_stageCam != null) _stageCam.enabled = visible;
            if (visible) RenderSingleFrame();
        }

        public void AddOrbitDelta(float deltaX, float deltaY)
        {
            _yawDegrees += deltaX * 0.45f;
            _pitchDegrees = Mathf.Clamp(_pitchDegrees + deltaY * 0.30f, -24f, 40f);
            _autoSpinSpeed = 0f;
            ApplyCameraTransform();
            UpdateShipPose(Application.isPlaying ? Time.unscaledTime : 0f);
            if (!Application.isPlaying) RenderSingleFrame();
        }

        public void AddZoomDelta(float scrollDeltaY)
        {
            if (Mathf.Approximately(scrollDeltaY, 0f)) return;
            _camDistance = Mathf.Clamp(_camDistance + scrollDeltaY * 0.14f, MinCamDistance, MaxCamDistance);
            ApplyCameraTransform();
            if (!Application.isPlaying) RenderSingleFrame();
        }

        public void ResetOrbit()
        {
            _yawDegrees = DefaultYawDegrees;
            _pitchDegrees = DefaultPitchDegrees;
            _camDistance = DefaultCamDistance;
            _autoSpinSpeed = 12f;
            ApplyCameraTransform();
            UpdateShipPose(0f);
            if (_stageVisible && !Application.isPlaying) RenderSingleFrame();
        }

        private void ApplyCameraTransform()
        {
            if (_stageCam == null || _stageRoot == null) return;
            float pitchRad = _pitchDegrees * Mathf.Deg2Rad;
            float camY = Mathf.Sin(pitchRad) * _camDistance + 0.08f;
            float camZ = Mathf.Cos(pitchRad) * _camDistance;
            _stageCam.transform.localPosition = new Vector3(0f, camY, camZ);
            _stageCam.transform.LookAt(_stageRoot.transform.position + new Vector3(0f, -0.06f, 0f), Vector3.up);
        }

        public void TriggerEquipPulse()
        {
            _equipPulseRemaining = EquipPulseDuration;
            if (!Application.isPlaying) RenderSingleFrame();
        }

        private bool BeginStageLights()
        {
            if (_stageLightsActive) return false;
            _stageLightsActive = true;
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);

            _savedFogEnabled = RenderSettings.fog;
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientLight = RenderSettings.ambientLight;
            _savedAmbientSkyColor = RenderSettings.ambientSkyColor;
            _savedAmbientEquatorColor = RenderSettings.ambientEquatorColor;
            _savedAmbientGroundColor = RenderSettings.ambientGroundColor;
            _savedAmbientIntensity = RenderSettings.ambientIntensity;
            _savedSkybox = RenderSettings.skybox;
            _savedDefaultReflectionMode = RenderSettings.defaultReflectionMode;
            _savedCustomReflectionTexture = RenderSettings.customReflectionTexture;
            _savedReflectionIntensity = RenderSettings.reflectionIntensity;

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.17f, 0.23f);
            RenderSettings.ambientEquatorColor = new Color(0.09f, 0.10f, 0.13f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.035f, 0.045f);
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Vfx.HangarShipStudioEnvironment.GetOrCreateHangarStudioCubemap();
            RenderSettings.reflectionIntensity = 0.78f;

            _suppressedSceneLights.Clear();
            var sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < sceneLights.Length; i++)
            {
                var l = sceneLights[i];
                if (l == null || !l.enabled)
                    continue;
                if (_stageRoot != null && l.transform.IsChildOf(_stageRoot.transform))
                    continue;
                l.enabled = false;
                _suppressedSceneLights.Add(l);
            }
            return true;
        }

        private void EndStageLights()
        {
            if (!_stageLightsActive) return;
            _stageLightsActive = false;

            RenderSettings.fog = _savedFogEnabled;
            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientLight = _savedAmbientLight;
            RenderSettings.ambientSkyColor = _savedAmbientSkyColor;
            RenderSettings.ambientEquatorColor = _savedAmbientEquatorColor;
            RenderSettings.ambientGroundColor = _savedAmbientGroundColor;
            RenderSettings.ambientIntensity = _savedAmbientIntensity;
            RenderSettings.skybox = _savedSkybox;
            RenderSettings.defaultReflectionMode = _savedDefaultReflectionMode;
            RenderSettings.customReflectionTexture = _savedCustomReflectionTexture;
            RenderSettings.reflectionIntensity = _savedReflectionIntensity;

            for (int i = 0; i < _suppressedSceneLights.Count; i++)
            {
                var l = _suppressedSceneLights[i];
                if (l != null) l.enabled = true;
            }
            _suppressedSceneLights.Clear();
        }

        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam) BeginStageLights();
            else Ui3DStageIsolation.ExcludeStageLayerFromWorldCamera(cam, _stageCam);
        }

        private void OnEndCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam) EndStageLights();
        }

        public void RenderSingleFrame()
        {
            if (_stageCam == null || _renderTex == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            bool wasEnabled = _stageCam.enabled;
            bool ownedLights = BeginStageLights();
            _stageCam.enabled = true;
            try { _stageCam.Render(); }
            finally
            {
                _stageCam.enabled = wasEnabled;
                if (ownedLights) EndStageLights();
            }
        }

        private void Update()
        {
            if (!_stageVisible || _stageRoot == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Time.unscaledTime;
            if (_autoSpinSpeed > 0f)
                _yawDegrees += _autoSpinSpeed * dt;
            else
                _autoSpinSpeed = Mathf.MoveTowards(_autoSpinSpeed, 8f, dt * 1.5f);

            _compassYaw -= dt * 5.5f;
            if (_outerCompassPivot != null)
                _outerCompassPivot.localRotation = Quaternion.Euler(0f, _compassYaw, 0f);

            UpdateShipPose(t);

            float env = 0f;
            if (_equipPulseRemaining > 0f)
            {
                _equipPulseRemaining = Mathf.Max(0f, _equipPulseRemaining - dt);
                env = Mathf.Sin((_equipPulseRemaining / EquipPulseDuration) * Mathf.PI);
                if (_rimLight != null)
                {
                    _rimLight.intensity = BaseRimIntensity + env * RimPulseBoost;
                    _rimLight.color = Color.Lerp(BaseRimColor, PulseRimColor, env * 0.85f);
                }
                if (_bounceLight != null)
                {
                    _bounceLight.intensity = BaseBounceIntensity + env * BouncePulseBoost;
                    _bounceLight.color = Color.Lerp(BaseBounceColor, PulseRimColor, env * 0.80f);
                }
                if (_turntableRoot != null)
                {
                    float s = 1f + env * 0.06f;
                    _turntableRoot.localScale = new Vector3(s, 1f, s);
                }
                if (_equipPulseRemaining <= 0f)
                {
                    if (_rimLight != null) { _rimLight.intensity = BaseRimIntensity; _rimLight.color = BaseRimColor; }
                    if (_bounceLight != null) { _bounceLight.intensity = BaseBounceIntensity; _bounceLight.color = BaseBounceColor; }
                    if (_turntableRoot != null) _turntableRoot.localScale = Vector3.one;
                }
            }

            float breathe = 0.86f + 0.14f * Mathf.Sin(t * 2.1f);
            for (int i = 0; i < _turntableRings.Count; i++)
            {
                var ring = _turntableRings[i];
                if (ring == null) continue;
                Color baseCol = _turntableBaseColors[i];
                Color c = env > 0f ? Color.Lerp(baseCol, PulseRimColor, env * 0.90f) : baseCol;
                c.a = Mathf.Clamp01(c.a * (env > 0f ? (1f + env * 0.55f) : breathe));
                ring.startColor = c;
                ring.endColor = c;
            }
        }

        private void UpdateShipPose(float t)
        {
            if (_shipPivot == null) return;
            // Mantém o casco 100% nivelado na horizontal (pitch fica somente na câmera orbital — nunca entorta a nave)
            float hoverY = Application.isPlaying ? Mathf.Sin(t * 1.65f) * 0.08f : 0f;
            float gentleRoll = Application.isPlaying ? Mathf.Sin(t * 1.05f) * 1.2f : 0f;
            _shipPivot.localPosition = new Vector3(0f, hoverY, 0f);
            _shipPivot.localRotation = Quaternion.Euler(0f, _yawDegrees, gentleRoll);
        }

        private void EnsureRenderTexture()
        {
            if (_renderTex != null) return;
            _renderTex = CreateStageRenderTexture(StageTextureWidth, StageTextureHeight);
        }

        private static RenderTexture CreateStageRenderTexture(int width, int height)
        {
            int w = Mathf.Max(64, width);
            int h = Mathf.Max(64, height);
            int msaa = 1;
            var d4 = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
            if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d4) == 4) msaa = 4;
            else
            {
                var d2 = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { msaaSamples = 2 };
                if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d2) == 2) msaa = 2;
            }
            var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = msaa,
                useMipMap = false,
                autoGenerateMips = false
            };
            var rt = new RenderTexture(desc)
            {
                name = "Ship3DInspectionStage_RT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            rt.Create();
            return rt;
        }

        /// <summary>
        /// Calcula dimensões do RenderTexture preservando exatamente o aspecto real do viewport (zero corte lateral ou letterbox).
        /// </summary>
        public static bool TryComputeStageTextureSize(float widthPx, float heightPx, out int texWidth, out int texHeight)
        {
            texWidth = StageTextureWidth;
            texHeight = StageTextureHeight;
            if (float.IsNaN(widthPx) || float.IsNaN(heightPx) || widthPx < 64f || heightPx < 64f)
                return false;

            float aspect = Mathf.Clamp(widthPx / heightPx, 0.50f, 3.60f);
            int targetW = Mathf.Clamp(Mathf.RoundToInt(widthPx * 1.45f), 640, 1920);
            int targetH = Mathf.RoundToInt(targetW / aspect);
            if (targetH > 1080)
            {
                targetH = 1080;
                targetW = Mathf.Clamp(Mathf.RoundToInt(targetH * aspect), 320, 1920);
            }
            else if (targetH < 320)
            {
                targetH = 320;
                targetW = Mathf.Clamp(Mathf.RoundToInt(targetH * aspect), 320, 1920);
            }

            texWidth = Mathf.Max(64, targetW);
            texHeight = Mathf.Max(64, targetH);
            return true;
        }

        /// <summary>
        /// Adapta dinamicamente o RenderTexture ao aspecto real do palco full-bleed (sem paredes laterais cortando a nave 3D).
        /// </summary>
        public bool ResizeToViewport(float widthPx, float heightPx)
        {
            if (!TryComputeStageTextureSize(widthPx, heightPx, out int targetW, out int targetH))
                return false;
            if (_renderTex != null && Mathf.Abs(_renderTex.width - targetW) <= 12 && Mathf.Abs(_renderTex.height - targetH) <= 12)
                return false;

            var old = _renderTex;
            _renderTex = CreateStageRenderTexture(targetW, targetH);
            if (_stageCam != null)
            {
                _stageCam.targetTexture = _renderTex;
                _stageCam.allowMSAA = _renderTex.antiAliasing > 1;
                _stageCam.ResetAspect();
            }
            if (old != null)
            {
                old.Release();
                if (Application.isPlaying) Destroy(old);
                else DestroyImmediate(old);
            }

            if (_stageVisible) RenderSingleFrame();
            return true;
        }

        private void BuildStudioRig()
        {
            _stageRoot = new GameObject("Ship3DInspectionStageRoot");
            _stageRoot.transform.position = StageOrigin;

            _shipPivot = new GameObject("FloatingShipPivot").transform;
            _shipPivot.SetParent(_stageRoot.transform, false);

            var defaultDef = PlayableShipCatalog.Get(PlayableShipCatalog.SovereignShipId);
            _displayedShipId = defaultDef.ShipId;
            _shipModel = PlayableShipVisualHelper.InstantiateFittedShip(
                defaultDef,
                _shipPivot,
                targetRadius: 1.75f,
                lockedHologram: false,
                disableShadows: true,
                createdMaterialsOut: _shipRuntimeMats);

            _idleTurbines = Vfx.HangarIdleJetTurbineController.AttachToFittedShip(
                _shipModel,
                defaultDef,
                targetRadius: 1.75f,
                hologramDim: false,
                includePointLight: false,
                includeParticles: true,
                globalIntensity: 0.80f,
                localSimSpace: true,
                ldrSafeStage: true);

            // Mesa holográfica giratória multicamada alinhada à doca seca 3D (bg_ship_drydock_bay.png)
            _turntableRoot = new GameObject("ShipHoloTurntableRoot").transform;
            _turntableRoot.SetParent(_stageRoot.transform, false);
            _turntableRoot.localPosition = new Vector3(0f, TurntableY, 0f);
            _turntableRings.Clear();
            _turntableBaseColors.Clear();

            _outerCompassPivot = new GameObject("OuterCompassPivot").transform;
            _outerCompassPivot.SetParent(_turntableRoot, false);

            var lineShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            AddHoloRing(_outerCompassPivot, "OuterCompassRing", 1.72f, 0.016f, 64, new Color(0.28f, 0.86f, 1.00f, 0.42f), lineShader);
            AddHoloRing(_turntableRoot, "MidGlowHaloRing", 1.48f, 0.036f, 64, new Color(0.20f, 0.90f, 1.00f, 0.82f), lineShader);
            AddHoloRing(_turntableRoot, "InnerPulseRing", 1.10f, 0.022f, 48, new Color(0.96f, 0.78f, 0.34f, 0.62f), lineShader);

            // 8 traços radiais de bússola orbital (4 cardinais maiores + 4 diagonais)
            for (int tIdx = 0; tIdx < 8; tIdx++)
            {
                bool cardinal = (tIdx % 2) == 0;
                float a = (tIdx / 8f) * Mathf.PI * 2f;
                float r0 = cardinal ? 1.50f : 1.62f;
                float r1 = cardinal ? 1.90f : 1.80f;
                Color tickCol = cardinal
                    ? new Color(0.98f, 0.82f, 0.38f, 0.72f)
                    : new Color(0.28f, 0.90f, 1.00f, 0.46f);
                AddHoloSegment(
                    _outerCompassPivot,
                    "CompassTick_" + tIdx,
                    new Vector3(Mathf.Cos(a) * r0, 0f, Mathf.Sin(a) * r0),
                    new Vector3(Mathf.Cos(a) * r1, 0f, Mathf.Sin(a) * r1),
                    cardinal ? 0.024f : 0.014f,
                    tickCol,
                    lineShader);
            }

            // Iluminação de estúdio cinema 3 pontos + rebote suave de piso calibrada para LDR (allowHDR = false)
            _keyLight = AddStageLight("ShipKeyLight", new Vector3(4.2f, 5.0f, 4.4f), new Color(1.00f, 0.94f, 0.85f), 2.15f, 26f);
            _rimLight = AddStageLight("ShipRimLight", new Vector3(-4.4f, 2.4f, -3.8f), BaseRimColor, BaseRimIntensity, 26f);
            _fillLight = AddStageLight("ShipFillLight", new Vector3(1.8f, -1.2f, 4.4f), new Color(0.48f, 0.60f, 0.80f), 0.55f, 22f);
            _bounceLight = AddStageLight("ShipTurntableBounceLight", new Vector3(0f, -2.0f, 0.8f), BaseBounceColor, BaseBounceIntensity, 10f);

            var camGo = new GameObject("Ship3DStageCamera");
            camGo.transform.SetParent(_stageRoot.transform, false);
            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _stageCam.fieldOfView = 30f;
            _stageCam.nearClipPlane = 0.1f;
            _stageCam.farClipPlane = 30f;
            _stageCam.targetTexture = _renderTex;
            _stageCam.allowHDR = false;
            _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderShadows = false;
            Ui3DStageIsolation.IsolateCamera(_stageCam);
            _stageCam.enabled = false;

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            ApplyCameraTransform();

            UpdateShipPose(0f);
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            _stageRoot.SetActive(false);
        }

        private Light AddStageLight(string name, Vector3 localPos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            Ui3DStageIsolation.IsolateLight(l);
            return l;
        }

        private void AddHoloRing(Transform parent, string name, float radius, float width, int segs, Color col, Shader shader)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = width;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (shader != null)
            {
                var mat = new Material(shader) { name = "Mat_" + name };
                _stageRuntimeMats.Add(mat);
                lr.sharedMaterial = mat;
            }
            lr.startColor = col;
            lr.endColor = col;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            _turntableRings.Add(lr);
            _turntableBaseColors.Add(col);
        }

        private void AddHoloSegment(Transform parent, string name, Vector3 from, Vector3 to, float width, Color col, Shader shader)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.widthMultiplier = width;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (shader != null)
            {
                var mat = new Material(shader) { name = "Mat_" + name };
                _stageRuntimeMats.Add(mat);
                lr.sharedMaterial = mat;
            }
            lr.startColor = col;
            lr.endColor = col;
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            _turntableRings.Add(lr);
            _turntableBaseColors.Add(col);
        }

        private static void FitShipModel(GameObject model, float targetRadius)
        {
            model.transform.localScale = Vector3.one;
            model.transform.localPosition = Vector3.zero;
            var mfs = model.GetComponentsInChildren<MeshFilter>(true);
            bool hasBounds = false;
            Bounds b = default;
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i] == null || mfs[i].sharedMesh == null) continue;
                var mb = mfs[i].sharedMesh.bounds;
                if (!hasBounds) { b = mb; hasBounds = true; }
                else b.Encapsulate(mb);
            }
            if (!hasBounds) return;
            float maxExt = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));
            if (maxExt > 0.0001f)
            {
                float s = targetRadius / maxExt;
                model.transform.localScale = Vector3.one * s;
                model.transform.localPosition = -b.center * s;
            }
        }

        private static void ApplyShipStudioMaterial(GameObject model)
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (litShader == null) return;
            var mat = new Material(litShader) { name = "Mat_ShipStage_CosmicBase" };
            var albedo = Resources.Load<Texture2D>("Textures/Ships/ship_cosmic_base_albedo");
            var normal = Resources.Load<Texture2D>("Textures/Ships/ship_cosmic_base_normal");
            var metallic = Resources.Load<Texture2D>("Textures/Ships/ship_cosmic_base_metallic");
            var emissive = Resources.Load<Texture2D>("Textures/Ships/ship_cosmic_base_emissive");

            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_MainTex", albedo);
                mat.SetColor("_BaseColor", Color.white);
            }
            else mat.SetColor("_BaseColor", new Color(0.84f, 0.90f, 0.98f, 1f));

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallic != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 0.92f);
                mat.SetFloat("_Smoothness", 0.68f);
            }
            else
            {
                mat.SetFloat("_Metallic", 0.35f);
                mat.SetFloat("_Smoothness", 0.60f);
            }
            if (emissive != null)
            {
                mat.SetTexture("_EmissionMap", emissive);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.white * 0.68f);
            }

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null)
                {
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }

        private void ClearShipModel()
        {
            if (_idleTurbines != null)
            {
                var turbineGo = _idleTurbines.gameObject;
                _idleTurbines = null;
                if (Application.isPlaying) Destroy(turbineGo);
                else DestroyImmediate(turbineGo);
            }
            if (_shipModel != null)
            {
                if (Application.isPlaying) Destroy(_shipModel);
                else DestroyImmediate(_shipModel);
                _shipModel = null;
            }
            for (int i = 0; i < _shipRuntimeMats.Count; i++)
            {
                if (_shipRuntimeMats[i] == null) continue;
                if (Application.isPlaying) Destroy(_shipRuntimeMats[i]);
                else DestroyImmediate(_shipRuntimeMats[i]);
            }
            _shipRuntimeMats.Clear();
        }

        private void OnDestroy()
        {
            EndStageLights();
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            ClearShipModel();
            for (int i = 0; i < _stageRuntimeMats.Count; i++)
            {
                if (_stageRuntimeMats[i] == null) continue;
                if (Application.isPlaying) Destroy(_stageRuntimeMats[i]);
                else DestroyImmediate(_stageRuntimeMats[i]);
            }
            _stageRuntimeMats.Clear();
            _turntableRings.Clear();
            _turntableBaseColors.Clear();
            if (_stageRoot != null)
            {
                if (Application.isPlaying) Destroy(_stageRoot);
                else DestroyImmediate(_stageRoot);
                _stageRoot = null;
            }
            if (_renderTex != null)
            {
                _renderTex.Release();
                if (Application.isPlaying) Destroy(_renderTex);
                else DestroyImmediate(_renderTex);
                _renderTex = null;
            }
        }
    }
}
