using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.UI
{
    public enum AceShipCameraPreset
    {
        HeroThreeQuarter = 0,
        SideProfile = 1,
        TopTactical = 2,
        AfterburnerRear = 3
    }

    /// <summary>
    /// Palco 3D Full-HD estilo **Ace Combat AAA** para o painel de Seleção de Naves do Hangar:
    /// - RenderTexture 16:9 transparente (`1600×900` MSAA) para fundir perfeitamente a nave 3D sobre o fundo do Hangar.
    /// - 4 presets cinematográficos de câmera (`HERO 3/4`, `PERFIL`, `TOPO`, `TURBINAS`) + órbita livre 360° + zoom.
    /// - 3 anéis holográficos giratórios sob a nave + iluminação 4 pontos cinematográfica (Key frio + Rim ciano/assinatura + Âmbar aviação + Fill inferior).
    /// - Transição suave de entrada, pulso de ignição dourado ao equipar/desbloquear e modo holograma tático para naves bloqueadas.
    /// </summary>
    public sealed class HangarShipSelect3DStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(2300f, -6000f, 500f);
        public const int StageTextureWidth = 1600;
        public const int StageTextureHeight = 900;
        private const float MinCamDistance = 3.20f;
        private const float MaxCamDistance = 10.20f;
        private const float PulseDuration = 0.65f;

        private GameObject _stageRoot;
        private Camera _stageCam;
        private Transform _shipPivot;
        private Transform _ringOuter;
        private Transform _ringInner;
        private GameObject _shipModel;
        private Vfx.HangarIdleJetTurbineController _idleTurbines;
        private RenderTexture _renderTex;

        private Light _keyLight;
        private Light _rimAccentLight;
        private Light _amberSideLight;
        private Light _underFillLight;

        private readonly List<Light> _suppressedSceneLights = new List<Light>(8);
        private readonly List<Material> _shipMaterials = new List<Material>();
        private readonly List<Material> _stageMaterials = new List<Material>();
        private LineRenderer _innerRingLr;

        private bool _stageLightsActive;
        private bool _savedFogEnabled;
        private AmbientMode _savedAmbientMode;
        private Color _savedAmbientSky;
        private Color _savedAmbientEquator;
        private Color _savedAmbientGround;
        private float _savedAmbientIntensity;
        private Material _savedSkybox;
        private DefaultReflectionMode _savedReflMode;
        private Texture _savedReflTex;
        private float _savedReflIntensity;
        private bool _stageVisible;

        private string _loadedShipId = "";
        private bool _loadedLockedState;
        private Color _activeAccent = new Color(0.24f, 0.88f, 1.00f);

        private float _yawDegrees = -34f;
        private float _targetYawDegrees = -34f;
        private float _pitchDegrees = 14f;
        private float _targetPitchDegrees = 14f;
        private float _camDistance = MaxCamDistance;
        private float _targetCamDistance = MaxCamDistance;
        private float _entryOffsetZ;
        private float _entryRollDeg;
        private float _pulseRemaining;
        private bool _autoSpinEnabled = true;
        private float _manualPauseTimer;
        private AceShipCameraPreset _activePreset = AceShipCameraPreset.HeroThreeQuarter;

        public RenderTexture StageTexture => _renderTex;
        public GameObject ShipModel => _shipModel;
        public bool IsStageVisible => _stageVisible;
        public string LoadedShipId => _loadedShipId;
        public bool IsShowingLockedState => _loadedLockedState;
        public float CurrentYawDegrees => _yawDegrees;
        public float CurrentPitchDegrees => _pitchDegrees;
        public float CurrentZoomNormalized => Mathf.InverseLerp(MaxCamDistance, MinCamDistance, _camDistance);
        public bool AutoSpinEnabled => _autoSpinEnabled;
        public AceShipCameraPreset ActivePreset => _activePreset;

        public void EnsureBuilt()
        {
            EnsureRenderTexture();
            if (_stageRoot != null) return;
            BuildStudioRig();
        }

        public void SetStageVisible(bool visible)
        {
            _stageVisible = visible;
            if (visible) EnsureBuilt();
            if (_stageRoot != null) _stageRoot.SetActive(visible);
            if (_stageCam != null) _stageCam.enabled = visible;
            if (visible) RenderSingleFrame();
        }

        public void ShowShip(PlayableShipDefinition def, bool isLocked, bool triggerSweep = true)
        {
            EnsureBuilt();
            def = def ?? PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);

            bool sameVisual = string.Equals(_loadedShipId, def.ShipId, System.StringComparison.OrdinalIgnoreCase)
                           && _loadedLockedState == isLocked
                           && (isLocked || _shipModel != null);

            _activeAccent = isLocked
                ? new Color(0.95f, 0.36f, 0.42f, 1f)
                : new Color(def.AccentR, def.AccentG, def.AccentB, 1f);
            UpdateAccentVisuals();

            if (!sameVisual)
            {
                ClearShipModel();
                _loadedShipId = def.ShipId;
                _loadedLockedState = isLocked;

                // Nave bloqueada NÃO exibe malha 3D nem propulsores (mantém o chassi secreto até o desbloqueio!)
                if (!isLocked)
                {
                    _shipModel = PlayableShipVisualHelper.InstantiateFittedShip(
                        def,
                        _shipPivot,
                        targetRadius: def.StageTargetRadius,
                        lockedHologram: false,
                        disableShadows: true,
                        createdMaterialsOut: _shipMaterials);

                    _idleTurbines = Vfx.HangarIdleJetTurbineController.AttachToFittedShip(
                        _shipModel,
                        def,
                        targetRadius: def.StageTargetRadius,
                        hologramDim: false,
                        includePointLight: true,
                        includeParticles: true,
                        globalIntensity: 1.0f,
                        localSimSpace: true,
                        ldrSafeStage: true);

                    if (_idleTurbines != null)
                    {
                        var turbineLights = _idleTurbines.GetComponentsInChildren<Light>(true);
                        for (int i = 0; i < turbineLights.Length; i++)
                            Ui3DStageIsolation.IsolateLight(turbineLights[i]);
                    }
                    Ui3DStageIsolation.SetLayerRecursive(_stageRoot);

                    if (triggerSweep)
                    {
                        _entryOffsetZ = -1.15f;
                        _entryRollDeg = -11f;
                        _pulseRemaining = PulseDuration * 0.65f;
                    }
                }
                else
                {
                    _entryOffsetZ = 0f;
                    _entryRollDeg = 0f;
                    _pulseRemaining = 0f;
                }
            }

            UpdatePose(Application.isPlaying ? Time.unscaledTime : 0f, 0f);
            if (_stageVisible) RenderSingleFrame();
        }

        public void ApplyCameraPreset(AceShipCameraPreset preset, bool instant = false)
        {
            _activePreset = preset;
            switch (preset)
            {
                case AceShipCameraPreset.SideProfile:
                    _targetYawDegrees = 90f;
                    _targetPitchDegrees = 5f;
                    _targetCamDistance = MaxCamDistance;
                    _autoSpinEnabled = false;
                    break;
                case AceShipCameraPreset.TopTactical:
                    _targetYawDegrees = -16f;
                    _targetPitchDegrees = 54f;
                    _targetCamDistance = MaxCamDistance;
                    _autoSpinEnabled = false;
                    break;
                case AceShipCameraPreset.AfterburnerRear:
                    _targetYawDegrees = 152f;
                    _targetPitchDegrees = 12f;
                    _targetCamDistance = 8.40f;
                    _autoSpinEnabled = false;
                    break;
                case AceShipCameraPreset.HeroThreeQuarter:
                default:
                    _targetYawDegrees = -34f;
                    _targetPitchDegrees = 14f;
                    _targetCamDistance = MaxCamDistance;
                    _autoSpinEnabled = true;
                    break;
            }

            if (instant || !Application.isPlaying)
            {
                _yawDegrees = _targetYawDegrees;
                _pitchDegrees = _targetPitchDegrees;
                _camDistance = _targetCamDistance;
                ApplyCameraTransform();
                UpdatePose(0f, 0f);
                if (_stageVisible) RenderSingleFrame();
            }
        }

        public void ToggleAutoSpin()
        {
            _autoSpinEnabled = !_autoSpinEnabled;
            _manualPauseTimer = 0f;
        }

        public void AddOrbitDelta(float deltaX, float deltaY)
        {
            _targetYawDegrees += deltaX * 0.44f;
            _yawDegrees = _targetYawDegrees;
            _targetPitchDegrees = Mathf.Clamp(_targetPitchDegrees - deltaY * 0.30f, -24f, 66f);
            _pitchDegrees = _targetPitchDegrees;
            _manualPauseTimer = 3.5f;
            ApplyCameraTransform();
            UpdatePose(Application.isPlaying ? Time.unscaledTime : 0f, 0f);
            if (!Application.isPlaying && _stageVisible) RenderSingleFrame();
        }

        public void AddZoomDelta(float scrollDeltaY)
        {
            if (Mathf.Approximately(scrollDeltaY, 0f)) return;
            _targetCamDistance = Mathf.Clamp(_targetCamDistance + scrollDeltaY * 0.22f, MinCamDistance, MaxCamDistance);
            if (!Application.isPlaying)
            {
                _camDistance = _targetCamDistance;
                ApplyCameraTransform();
                if (_stageVisible) RenderSingleFrame();
            }
        }

        public void TriggerIgnitionPulse()
        {
            _pulseRemaining = PulseDuration;
            if (!Application.isPlaying && _stageVisible) RenderSingleFrame();
        }

        private void Update()
        {
            if (!_stageVisible || _stageRoot == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (_manualPauseTimer > 0f)
                _manualPauseTimer = Mathf.Max(0f, _manualPauseTimer - dt);
            else if (_autoSpinEnabled)
                _targetYawDegrees += 12.5f * dt;

            float lerpRate = Mathf.Clamp01(dt * 8.5f);
            _yawDegrees = Mathf.Lerp(_yawDegrees, _targetYawDegrees, lerpRate);
            _pitchDegrees = Mathf.Lerp(_pitchDegrees, _targetPitchDegrees, lerpRate);
            _camDistance = Mathf.Lerp(_camDistance, _targetCamDistance, lerpRate);
            _entryOffsetZ = Mathf.Lerp(_entryOffsetZ, 0f, Mathf.Clamp01(dt * 7.5f));
            _entryRollDeg = Mathf.Lerp(_entryRollDeg, 0f, Mathf.Clamp01(dt * 7.5f));

            ApplyCameraTransform();
            UpdatePose(Time.unscaledTime, dt);

            if (_pulseRemaining > 0f)
            {
                _pulseRemaining = Mathf.Max(0f, _pulseRemaining - dt);
                float env = Mathf.Sin((_pulseRemaining / PulseDuration) * Mathf.PI);
                if (_idleTurbines != null)
                {
                    _idleTurbines.SetIdleIntensityMultiplier(1.0f + env * 0.55f);
                    _idleTurbines.SetThrottleAndBoost(1.0f + env * 0.45f, env * 0.65f);
                }
                if (_rimAccentLight != null)
                {
                    _rimAccentLight.intensity = 1.75f + env * 0.90f;
                    _rimAccentLight.color = Color.Lerp(_activeAccent, new Color(1.00f, 0.86f, 0.34f), env * 0.75f);
                }
                if (_pulseRemaining <= 0f)
                {
                    if (_idleTurbines != null)
                    {
                        _idleTurbines.SetIdleIntensityMultiplier(1.0f);
                        _idleTurbines.SetThrottleAndBoost(1.0f, 0.0f);
                    }
                    UpdateAccentVisuals();
                }
            }
        }

        private void UpdatePose(float t, float dt)
        {
            if (_shipPivot != null)
            {
                float hoverY = Mathf.Sin(t * 1.55f) * 0.11f;
                float gentleRoll = Mathf.Sin(t * 1.05f) * 2.4f + _entryRollDeg;
                _shipPivot.localPosition = new Vector3(0f, hoverY + 0.16f, _entryOffsetZ);
                _shipPivot.localRotation = Quaternion.Euler(0f, _yawDegrees, gentleRoll);
            }

            if (_ringOuter != null) _ringOuter.Rotate(Vector3.up, 7.5f * dt, Space.Self);
            if (_ringInner != null) _ringInner.Rotate(Vector3.up, -14.0f * dt, Space.Self);
        }

        private void ApplyCameraTransform()
        {
            if (_stageCam == null || _stageRoot == null) return;
            float pitchRad = _pitchDegrees * Mathf.Deg2Rad;
            float camY = Mathf.Sin(pitchRad) * _camDistance + 0.18f;
            float camZ = Mathf.Cos(pitchRad) * _camDistance;
            _stageCam.transform.localPosition = new Vector3(0f, camY, camZ);
            _stageCam.transform.LookAt(_stageRoot.transform.position + new Vector3(0f, 0.04f, 0f), Vector3.up);
        }

        private void UpdateAccentVisuals()
        {
            if (_rimAccentLight != null)
            {
                _rimAccentLight.color = _activeAccent;
                _rimAccentLight.intensity = 1.75f;
            }
            if (_innerRingLr != null)
            {
                Color c = new Color(_activeAccent.r, _activeAccent.g, _activeAccent.b, 0.85f);
                _innerRingLr.startColor = c;
                _innerRingLr.endColor = c;
            }
        }

        private void EnsureRenderTexture()
        {
            if (_renderTex != null) return;
            int msaa = 1;
            var d4 = new RenderTextureDescriptor(StageTextureWidth, StageTextureHeight, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
            if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d4) == 4) msaa = 4;
            else
            {
                var d2 = new RenderTextureDescriptor(StageTextureWidth, StageTextureHeight, RenderTextureFormat.ARGB32, 24) { msaaSamples = 2 };
                if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(d2) == 2) msaa = 2;
            }
            var desc = new RenderTextureDescriptor(StageTextureWidth, StageTextureHeight, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = msaa,
                useMipMap = false,
                autoGenerateMips = false
            };
            _renderTex = new RenderTexture(desc)
            {
                name = "HangarAceShipSelect3D_RT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _renderTex.Create();
        }

        private void BuildStudioRig()
        {
            _stageRoot = new GameObject("HangarAceShipSelect3DStageRoot");
            _stageRoot.transform.position = StageOrigin;

            _shipPivot = new GameObject("AceShipTurntablePivot").transform;
            _shipPivot.SetParent(_stageRoot.transform, false);

            // Anéis holográficos estilo Ace Combat sob a nave (girando em sentidos opostos)
            _ringOuter = BuildHoloRing("AceTurntableRingOuter", 2.38f, 0.030f, new Color(0.18f, 0.86f, 1.00f, 0.62f), 72, -1.16f, out _);
            _ringInner = BuildHoloRing("AceTurntableRingInner", 1.72f, 0.042f, new Color(0.24f, 0.90f, 1.00f, 0.86f), 56, -1.14f, out _innerRingLr);
            BuildHoloRing("AceTurntableRingCore", 0.92f, 0.020f, new Color(1.00f, 0.76f, 0.24f, 0.45f), 40, -1.13f, out _);

            // Iluminação cinematográfica 4 pontos estilo estúdio Hollywood (Key quente suave + Rim assinatura + Contra-luz champanhe + Bounce inferior)
            _keyLight = AddStageLight("AceKeyLight", new Vector3(3.8f, 5.2f, 4.4f), new Color(1.00f, 0.95f, 0.88f), 2.35f, 26f);
            _rimAccentLight = AddStageLight("AceRimAccentLight", new Vector3(-4.4f, 2.2f, -3.6f), _activeAccent, 1.75f, 26f);
            _amberSideLight = AddStageLight("AceAmberRimLight", new Vector3(4.2f, 1.4f, -2.8f), new Color(0.96f, 0.74f, 0.44f), 1.05f, 24f);
            _underFillLight = AddStageLight("AceDeckBounceLight", new Vector3(0.0f, -3.2f, 2.8f), new Color(0.28f, 0.76f, 1.00f), 0.68f, 20f);

            var camGo = new GameObject("AceShip3DStageCamera");
            camGo.transform.SetParent(_stageRoot.transform, false);
            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _stageCam.fieldOfView = 32f;
            _stageCam.nearClipPlane = 0.1f;
            _stageCam.farClipPlane = 40f;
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
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            _stageRoot.SetActive(false);
        }

        private Transform BuildHoloRing(string ringName, float radius, float width, Color color, int segments, float localY, out LineRenderer lrOut)
        {
            var go = new GameObject(ringName);
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.localPosition = new Vector3(0f, localY, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = width;
            var mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            _stageMaterials.Add(mat);
            lr.material = mat;
            lr.startColor = color;
            lr.endColor = color;
            lr.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            lrOut = lr;
            return go.transform;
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

        private bool BeginStageLights()
        {
            if (_stageLightsActive) return false;
            _stageLightsActive = true;
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            _savedFogEnabled = RenderSettings.fog;
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientSky = RenderSettings.ambientSkyColor;
            _savedAmbientEquator = RenderSettings.ambientEquatorColor;
            _savedAmbientGround = RenderSettings.ambientGroundColor;
            _savedAmbientIntensity = RenderSettings.ambientIntensity;
            _savedSkybox = RenderSettings.skybox;
            _savedReflMode = RenderSettings.defaultReflectionMode;
            _savedReflTex = RenderSettings.customReflectionTexture;
            _savedReflIntensity = RenderSettings.reflectionIntensity;

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.15f, 0.18f, 0.24f);
            RenderSettings.ambientEquatorColor = new Color(0.09f, 0.10f, 0.13f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.035f, 0.045f);
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Vfx.HangarShipStudioEnvironment.GetOrCreateHangarStudioCubemap();
            RenderSettings.reflectionIntensity = 0.80f;
            _suppressedSceneLights.Clear();

            var sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < sceneLights.Length; i++)
            {
                var l = sceneLights[i];
                if (l == null || !l.enabled) continue;
                if (_stageRoot != null && l.transform.IsChildOf(_stageRoot.transform)) continue;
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
            RenderSettings.ambientSkyColor = _savedAmbientSky;
            RenderSettings.ambientEquatorColor = _savedAmbientEquator;
            RenderSettings.ambientGroundColor = _savedAmbientGround;
            RenderSettings.ambientIntensity = _savedAmbientIntensity;
            RenderSettings.skybox = _savedSkybox;
            RenderSettings.defaultReflectionMode = _savedReflMode;
            RenderSettings.customReflectionTexture = _savedReflTex;
            RenderSettings.reflectionIntensity = _savedReflIntensity;
            for (int i = 0; i < _suppressedSceneLights.Count; i++)
            {
                if (_suppressedSceneLights[i] != null)
                    _suppressedSceneLights[i].enabled = true;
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

        private void ClearShipModel()
        {
            _idleTurbines = null;
            if (_shipModel != null)
            {
                if (Application.isPlaying) Destroy(_shipModel);
                else DestroyImmediate(_shipModel);
                _shipModel = null;
            }
            for (int i = 0; i < _shipMaterials.Count; i++)
            {
                if (_shipMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_shipMaterials[i]);
                else DestroyImmediate(_shipMaterials[i]);
            }
            _shipMaterials.Clear();
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            EndStageLights();
            ClearShipModel();

            for (int i = 0; i < _stageMaterials.Count; i++)
            {
                if (_stageMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_stageMaterials[i]);
                else DestroyImmediate(_stageMaterials[i]);
            }
            _stageMaterials.Clear();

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
