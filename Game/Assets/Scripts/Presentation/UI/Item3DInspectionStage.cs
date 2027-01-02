using PlanetDiscover.Core.Combat;
using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.UI
{
    public enum Item3DLightingPreset
    {
        StudioNeutral = 0, // Estúdio escuro neutro de alto contraste (estilo vitrine PBR)
        CosmicCyan = 1,    // Iluminação cósmica ciano-dourada de Planet Discover
        ForgeWarm = 2      // Iluminação quente âmbar de bigorna/forja
    }

    /// <summary>
    /// Palco 3D de estúdio dedicado (offscreen <see cref="RenderTexture"/> MSAA transparente) para apresentar
    /// qualquer item 3D do jogo ao passar o mouse ou inspecionar — substituindo a imagem 2D sempre que houver modelo 3D.
    ///
    /// Recursos AAA:
    /// - Órbita esférica livre 360° no eixo horizontal (Yaw) + inclinação vertical completa de <c>-88°</c> até <c>+88°</c>
    ///   (permitindo olhar perfeitamente **por baixo** ou **por cima** do item!) + Zoom suave por scroll;
    /// - Iluminação de estúdio 4 pontos isolada via <see cref="RenderPipelineManager"/> (Key + Rim + Fill + Under-Bounce),
    ///   nunca vazando luz direcional para o mundo nem herdando neblina/sombras da cena principal;
    /// - Auto-enquadramento por <see cref="Bounds"/> reais: centraliza e normaliza qualquer item 3D (anel, poção, espada,
    ///   machado, escudo, armadura ou prato) sem cortar bordas;
    /// - Vincula automaticamente texturas PBR externas (<c>Textures/{Items,Equipment,Weapons}/&lt;key&gt;_{albedo,normal,emissive}</c>)
    ///   quando o FBX não embutir material URP completo;
    /// - Desliga câmera e luzes automaticamente quando oculto (custo 0 ms em gameplay).
    /// </summary>
    public sealed class Item3DInspectionStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(2900f, -6000f, 500f);
        public const int StageTextureSize = 768;
        public const int StageTextureWidth = 1024;
        public const int StageTextureHeight = 720;
        public const float DefaultYawDegrees = -28f;
        public const float DefaultPitchDegrees = 12f;
        public const float UndersidePitchDegrees = -68f;
        public const float TopViewPitchDegrees = 62f;
        public const float MinPitchDegrees = -88f;
        public const float MaxPitchDegrees = 88f;
        public const float DefaultCamDistance = 2.48f;
        public const float MinCamDistance = 1.45f;
        public const float MaxCamDistance = 4.90f;
        public const float TargetModelExtentMeters = 1.90f;

        private static Item3DInspectionStage _instance;
        public static Item3DInspectionStage Instance
        {
            get
            {
                if (_instance == null)
                {
                    var host = new GameObject("Item3DInspectionStage_Host");
                    if (Application.isPlaying) DontDestroyOnLoad(host);
                    _instance = host.AddComponent<Item3DInspectionStage>();
                }
                return _instance;
            }
        }

        private GameObject _stageRoot;
        private Camera _stageCam;
        private Transform _itemPivot;
        private GameObject _currentModel;
        private RenderTexture _renderTex;
        private Light _keyLight;
        private Light _rimLight;
        private Light _fillLight;
        private Light _underBounceLight;
        private readonly List<Light> _suppressedSceneLights = new List<Light>(8);
        private bool _stageLightsActive;
        private bool _savedFogEnabled;

        private string _activeItemId = "";
        private string _activeOwnerKey = "";
        private string _activeModelPath = "";

        /// <summary>Unidade dona do item exibido na UI (Espada do Destino: borboleta só no Kael). Null = mochila/loja.</summary>
        public static CombatUnitState UiHolderContext;

        private static void ApplyHolderModelOverride(ref ResolvedItem3DModel resolved)
        {
            string path = KaelButterflySwordVisual.ResolveModelOverride(resolved.ItemId, UiHolderContext, KaelButterflySwordVisual.ProtagonistIsFemale());
            if (string.IsNullOrEmpty(path)) return;
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return;
            int slash = path.LastIndexOf('/');
            resolved = new ResolvedItem3DModel(resolved.ItemId, path, slash >= 0 ? path.Substring(slash + 1) : path, prefab, isProceduralMock: false, mockShape: resolved.MockShape, itemDef: resolved.ItemDef);
        }
        private bool _activeIsMock;
        private Item3DLightingPreset _lightingPreset = Item3DLightingPreset.StudioNeutral;
        private bool _stageVisible;
        private bool _autoSpinEnabled = true;

        private float _yawDeg = DefaultYawDegrees;
        private float _pitchDeg = DefaultPitchDegrees;
        private float _camDistance = DefaultCamDistance;
        private float _targetYawDeg = DefaultYawDegrees;
        private float _targetPitchDeg = DefaultPitchDegrees;
        private float _targetCamDistance = DefaultCamDistance;
        private float _autoSpinPauseTimer;

        // Enquadramento automático (esfera envolvente + FOV/aspect): ver Item3DFraming
        public const float StageFieldOfView = 34f;
        private float _fitDistance = DefaultCamDistance;
        private float _minCamDistance = MinCamDistance;
        private float _maxCamDistance = MaxCamDistance;
        private float _boundsRadius;
        private Vector3 _boundsExtents;
        private float _displayAspect;
        private bool _displayCrop;

        private readonly List<Material> _ownedRuntimeMaterials = new List<Material>(8);

        public RenderTexture StageTexture { get { EnsureBuilt(); return _renderTex; } }
        public string ActiveItemId => _activeItemId;
        public string ActiveOwnerKey => _activeOwnerKey;
        public bool IsCurrentModelMock => _activeIsMock;
        public bool IsStageVisible => _stageVisible;
        public bool AutoSpinEnabled => _autoSpinEnabled;
        public float YawDegrees => _yawDeg;
        public float PitchDegrees => _pitchDeg;
        public float CameraDistance => _camDistance;
        /// <summary>Distância em que a esfera envolvente do item atual cabe com ~12% de margem (zoom 1×).</summary>
        public float FitDistance => _fitDistance;
        public float MinCameraDistance => _minCamDistance;
        public float MaxCameraDistance => _maxCamDistance;
        public float BoundingRadius => _boundsRadius;
        /// <summary>Fração vertical (0 = topo, 1 = base) do RenderTexture onde fica o chão, logo abaixo do item.</summary>
        public float FloorFractionInTexture => _boundsRadius > 0f
            ? Item3DFraming.ComputeFloorFraction(_boundsExtents, DefaultPitchDegrees, _fitDistance, StageFieldOfView)
            : Item3DFraming.FloorFallbackFraction;
        public float TextureAspect => (float)StageTextureWidth / StageTextureHeight;
        public Item3DLightingPreset LightingPreset => _lightingPreset;
        public GameObject CurrentModelObject => _currentModel;

        public void EnsureBuilt()
        {
            EnsureRenderTexture();
            if (_stageRoot != null) return;
            BuildStudioRig();
        }

        /// <summary>
        /// Exibe um item no palco 3D caso ele seja elegível para vitrine 3D na UI (Armas, Armaduras em geral e Pets)
        /// e possua modelo 3D resolvido. Retorna <c>false</c> para anéis, colares, poções, comidas e itens comuns
        /// (para a UI manter a imagem 2D limpa).
        /// </summary>
        public bool TryShowItem(ItemDefinition def, string ownerKey, bool resetPoseIfChanged = true)
        {
            if (def == null || !Item3DModelResolver.IsEligibleForUi3DPreview(def) || !Item3DModelResolver.TryResolve(def, out var resolved))
                return false;

            ApplyHolderModelOverride(ref resolved);
            EnsureBuilt();
            _activeOwnerKey = ownerKey ?? "";

            bool changed = !string.Equals(_activeItemId, resolved.ItemId, StringComparison.OrdinalIgnoreCase) || _currentModel == null
                || !string.Equals(_activeModelPath, resolved.ResourcePath ?? "", StringComparison.OrdinalIgnoreCase);
            _activeModelPath = resolved.ResourcePath ?? "";
            if (changed)
            {
                SpawnItemModel(resolved);
                _activeItemId = resolved.ItemId;
                if (resetPoseIfChanged)
                    ResetOrbit(immediate: true);
            }

            SetStageVisible(true);
            return true;
        }

        public bool TryShowItem(string itemId, string ownerKey, bool resetPoseIfChanged = true)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            var def = ItemCatalog.Get(itemId);
            if (def != null) return TryShowItem(def, ownerKey, resetPoseIfChanged);
            if (!Item3DModelResolver.IsEligibleForUi3DPreview(itemId) || !Item3DModelResolver.TryResolve(itemId, out var resolved))
                return false;

            ApplyHolderModelOverride(ref resolved);
            EnsureBuilt();
            _activeOwnerKey = ownerKey ?? "";
            bool changed = !string.Equals(_activeItemId, resolved.ItemId, StringComparison.OrdinalIgnoreCase) || _currentModel == null
                || !string.Equals(_activeModelPath, resolved.ResourcePath ?? "", StringComparison.OrdinalIgnoreCase);
            _activeModelPath = resolved.ResourcePath ?? "";
            if (changed)
            {
                SpawnItemModel(resolved);
                _activeItemId = resolved.ItemId;
                if (resetPoseIfChanged)
                    ResetOrbit(immediate: true);
            }
            SetStageVisible(true);
            return true;
        }

        /// <summary>Libera o palco 3D somente se o chamador ainda for o dono ativo (evita apagar outro modal aberto).</summary>
        public void ReleaseOwner(string ownerKey)
        {
            if (string.IsNullOrEmpty(ownerKey) || string.Equals(_activeOwnerKey, ownerKey, StringComparison.Ordinal))
            {
                _activeOwnerKey = "";
                SetStageVisible(false);
            }
        }

        /// <summary>Versão segura para limpeza/fechamento de modais: não cria a instância do palco se ela ainda não existir.</summary>
        public static void ReleaseOwnerIfExists(string ownerKey)
        {
            if (_instance != null)
                _instance.ReleaseOwner(ownerKey);
        }

        public void SetStageVisible(bool visible)
        {
            _stageVisible = visible;
            if (visible) EnsureBuilt();
            if (_stageRoot != null) _stageRoot.SetActive(visible);
            if (_stageCam != null) _stageCam.enabled = visible;
            if (visible) RenderSingleFrame();
        }

        /// <summary>Arraste de mouse / teclado: gira 360° (Yaw) e inclina de -88° (por baixo) até +88° (por cima).</summary>
        public void AddOrbitDelta(float deltaX, float deltaY)
        {
            _targetYawDeg -= deltaX * 0.55f;
            _targetPitchDeg = Mathf.Clamp(_targetPitchDeg + deltaY * 0.45f, MinPitchDegrees, MaxPitchDegrees);
            _autoSpinPauseTimer = 3.2f;
            if (!Application.isPlaying)
            {
                _yawDeg = _targetYawDeg;
                _pitchDeg = _targetPitchDeg;
                ApplyTransformImmediate();
                RenderSingleFrame();
            }
        }

        public void AddZoomDelta(float scrollDeltaY)
        {
            if (Mathf.Approximately(scrollDeltaY, 0f)) return;
            float zoomStep = 0.22f * (_fitDistance / DefaultCamDistance);
            _targetCamDistance = Mathf.Clamp(_targetCamDistance + scrollDeltaY * zoomStep, _minCamDistance, _maxCamDistance);
            if (!Application.isPlaying)
            {
                _camDistance = _targetCamDistance;
                ApplyTransformImmediate();
                RenderSingleFrame();
            }
        }

        public void SetAutoSpin(bool enabled)
        {
            _autoSpinEnabled = enabled;
            if (enabled) _autoSpinPauseTimer = 0f;
        }

        public void ToggleAutoSpin() => SetAutoSpin(!_autoSpinEnabled);

        /// <summary>Alterna entre ângulo padrão e visão inferior (<c>-68°</c>) para inspecionar a parte de baixo do item.</summary>
        public void ToggleUndersideView()
        {
            bool alreadyUnder = _targetPitchDeg < -35f;
            _targetPitchDeg = alreadyUnder ? DefaultPitchDegrees : UndersidePitchDegrees;
            _autoSpinPauseTimer = 4.0f;
            if (!Application.isPlaying)
            {
                _pitchDeg = _targetPitchDeg;
                ApplyTransformImmediate();
                RenderSingleFrame();
            }
        }

        public void SnapToTopView()
        {
            _targetPitchDeg = TopViewPitchDegrees;
            _autoSpinPauseTimer = 4.0f;
            if (!Application.isPlaying)
            {
                _pitchDeg = _targetPitchDeg;
                ApplyTransformImmediate();
                RenderSingleFrame();
            }
        }

        public void ResetOrbit(bool immediate = false)
        {
            _targetYawDeg = DefaultYawDegrees;
            _targetPitchDeg = DefaultPitchDegrees;
            _targetCamDistance = _fitDistance;
            _autoSpinPauseTimer = 0f;
            if (immediate || !Application.isPlaying)
            {
                _yawDeg = _targetYawDeg;
                _pitchDeg = _targetPitchDeg;
                _camDistance = _targetCamDistance;
                ApplyTransformImmediate();
                if (_stageVisible) RenderSingleFrame();
            }
        }

        public void CycleLightingPreset()
        {
            int next = ((int)_lightingPreset + 1) % 3;
            ApplyLightingPreset((Item3DLightingPreset)next);
        }

        public void ApplyLightingPreset(Item3DLightingPreset preset)
        {
            _lightingPreset = preset;
            if (_keyLight == null) return;
            switch (preset)
            {
                case Item3DLightingPreset.CosmicCyan:
                    _keyLight.color = new Color(0.92f, 0.97f, 1.00f);
                    _keyLight.intensity = 2.25f;
                    _rimLight.color = new Color(0.24f, 0.90f, 1.00f);
                    _rimLight.intensity = 2.35f;
                    _fillLight.color = new Color(0.68f, 0.78f, 1.00f);
                    _fillLight.intensity = 1.05f;
                    _underBounceLight.color = new Color(0.42f, 0.88f, 1.00f);
                    _underBounceLight.intensity = 1.25f;
                    break;
                case Item3DLightingPreset.ForgeWarm:
                    _keyLight.color = new Color(1.00f, 0.90f, 0.74f);
                    _keyLight.intensity = 2.35f;
                    _rimLight.color = new Color(1.00f, 0.68f, 0.28f);
                    _rimLight.intensity = 2.25f;
                    _fillLight.color = new Color(0.76f, 0.84f, 0.96f);
                    _fillLight.intensity = 0.95f;
                    _underBounceLight.color = new Color(1.00f, 0.62f, 0.24f);
                    _underBounceLight.intensity = 1.30f;
                    break;
                default: // StudioNeutral (estúdio PBR neutro nítido sem estourar cores)
                    _keyLight.color = new Color(1.00f, 0.98f, 0.95f);
                    _keyLight.intensity = 2.20f;
                    _rimLight.color = new Color(0.70f, 0.90f, 1.00f);
                    _rimLight.intensity = 1.85f;
                    _fillLight.color = new Color(0.84f, 0.90f, 0.98f);
                    _fillLight.intensity = 1.05f;
                    _underBounceLight.color = new Color(0.82f, 0.90f, 0.98f);
                    _underBounceLight.intensity = 1.15f;
                    break;
            }
            if (!Application.isPlaying && _stageVisible) RenderSingleFrame();
        }

        private bool IsOwnStageLight(Light l) => l == _keyLight || l == _rimLight || l == _fillLight || l == _underBounceLight;

        private bool BeginStageLights()
        {
            if (_stageLightsActive) return false;
            _stageLightsActive = true;
            _savedFogEnabled = RenderSettings.fog;
            RenderSettings.fog = false;
            _suppressedSceneLights.Clear();
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);

            var sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < sceneLights.Length; i++)
            {
                var l = sceneLights[i];
                if (l == null || !l.enabled || l.type != LightType.Directional || IsOwnStageLight(l))
                    continue;
                l.enabled = false;
                _suppressedSceneLights.Add(l);
            }

            if (_keyLight != null) _keyLight.enabled = true;
            if (_rimLight != null) _rimLight.enabled = true;
            if (_fillLight != null) _fillLight.enabled = true;
            if (_underBounceLight != null) _underBounceLight.enabled = true;
            return true;
        }

        private void EndStageLights()
        {
            if (!_stageLightsActive) return;
            _stageLightsActive = false;
            RenderSettings.fog = _savedFogEnabled;

            if (_keyLight != null) _keyLight.enabled = false;
            if (_rimLight != null) _rimLight.enabled = false;
            if (_fillLight != null) _fillLight.enabled = false;
            if (_underBounceLight != null) _underBounceLight.enabled = false;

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

            if (_autoSpinPauseTimer > 0f)
                _autoSpinPauseTimer = Mathf.Max(0f, _autoSpinPauseTimer - dt);
            else if (_autoSpinEnabled)
                _targetYawDeg += 18f * dt;

            float smooth = 1f - Mathf.Exp(-14f * dt);
            _yawDeg = Mathf.Lerp(_yawDeg, _targetYawDeg, smooth);
            _pitchDeg = Mathf.Lerp(_pitchDeg, _targetPitchDeg, smooth);
            _camDistance = Mathf.Lerp(_camDistance, _targetCamDistance, smooth);

            ApplyTransformImmediate();
        }

        private void ApplyTransformImmediate()
        {
            if (_itemPivot != null)
            {
                float hoverY = Application.isPlaying ? Mathf.Sin(Time.unscaledTime * 1.9f) * 0.032f : 0f;
                _itemPivot.localPosition = new Vector3(0f, hoverY, 0f);
                // Ordem Pitch (X) + Yaw (Y) permite girar 360° e olhar perfeitamente por baixo (-88°) ou por cima (+88°)
                _itemPivot.localRotation = Quaternion.Euler(_pitchDeg, 0f, 0f) * Quaternion.Euler(0f, _yawDeg, 0f);
            }

            if (_stageCam != null && _stageRoot != null)
            {
                _stageCam.transform.localPosition = new Vector3(0f, 0.02f, _camDistance);
                _stageCam.transform.LookAt(_stageRoot.transform.position, Vector3.up);
            }
        }

        private void OnDestroy()
        {
            EndStageLights();
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            ClearCurrentModel();
            if (_renderTex != null)
            {
                _renderTex.Release();
                if (Application.isPlaying) Destroy(_renderTex);
                else DestroyImmediate(_renderTex);
                _renderTex = null;
            }
            if (_stageRoot != null)
            {
                if (Application.isPlaying) Destroy(_stageRoot);
                else DestroyImmediate(_stageRoot);
                _stageRoot = null;
            }
            if (_instance == this) _instance = null;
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
                name = "Item3DInspectionStage_RT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _renderTex.Create();
        }

        private void BuildStudioRig()
        {
            _stageRoot = new GameObject("Item3DInspectionStageRoot");
            if (Application.isPlaying) DontDestroyOnLoad(_stageRoot);
            _stageRoot.transform.position = StageOrigin;

            _itemPivot = new GameObject("ItemTurntablePivot").transform;
            _itemPivot.SetParent(_stageRoot.transform, false);

            // Câmera ortogonal/teleobjetiva de estúdio (FOV 34°, fundo transparente para o gradiente da UI brilhar atrás)
            var camGo = new GameObject("Item3DStudioCamera");
            camGo.transform.SetParent(_stageRoot.transform, false);
            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _stageCam.fieldOfView = StageFieldOfView;
            _stageCam.nearClipPlane = 0.05f;
            _stageCam.farClipPlane = 18f;
            _stageCam.allowHDR = true;
            _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;
            _stageCam.targetTexture = _renderTex;
            _stageCam.depth = -48f;
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderShadows = false;
            Ui3DStageIsolation.IsolateCamera(_stageCam);
            _stageCam.enabled = false;

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            // Iluminação 4 pontos de estúdio (ligadas APENAS durante o pass da câmera do item — zero vazamento no mundo!)
            _keyLight = CreateStudioLight("ItemStudio_KeyLight", new Vector3(36f, -148f, 0f), 2.20f, Color.white);
            _rimLight = CreateStudioLight("ItemStudio_RimLight", new Vector3(18f, 38f, 0f), 1.85f, new Color(0.70f, 0.90f, 1.00f));
            _fillLight = CreateStudioLight("ItemStudio_FillLight", new Vector3(14f, 138f, 0f), 1.05f, new Color(0.84f, 0.90f, 0.98f));
            _underBounceLight = CreateStudioLight("ItemStudio_UnderBounceLight", new Vector3(-68f, 15f, 0f), 1.15f, new Color(0.82f, 0.90f, 0.98f));

            ApplyLightingPreset(_lightingPreset);
            ApplyTransformImmediate();
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            _stageRoot.SetActive(false);
        }

        private Light CreateStudioLight(string name, Vector3 euler, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.localRotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
            Ui3DStageIsolation.IsolateLight(l);
            l.enabled = false;
            return l;
        }

        private void ClearCurrentModel()
        {
            if (_currentModel != null)
            {
                if (Application.isPlaying) Destroy(_currentModel);
                else DestroyImmediate(_currentModel);
                _currentModel = null;
            }
            for (int i = 0; i < _ownedRuntimeMaterials.Count; i++)
            {
                if (_ownedRuntimeMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_ownedRuntimeMaterials[i]);
                else DestroyImmediate(_ownedRuntimeMaterials[i]);
            }
            _ownedRuntimeMaterials.Clear();
        }

        private void SpawnItemModel(ResolvedItem3DModel resolved)
        {
            ClearCurrentModel();
            if (!resolved.IsValid || _itemPivot == null) return;

            _activeIsMock = resolved.IsProceduralMock;
            // Mede os bounds SEMPRE com o pivô na pose neutra (o AABB do mundo depende da rotação do turntable).
            _itemPivot.localPosition = Vector3.zero;
            _itemPivot.localRotation = Quaternion.identity;

            if (resolved.Prefab != null)
            {
                bool spawnTwinPair = resolved.ItemDef != null
                    && resolved.ItemDef.AttachToBothSides
                    && resolved.ItemDef.EquipSlot == EquipmentSlot.Weapon;
                if (spawnTwinPair)
                {
                    _currentModel = new GameObject("Item3D_" + resolved.ItemId);
                    _currentModel.transform.SetParent(_itemPivot, false);
                    _currentModel.transform.localPosition = Vector3.zero;
                    _currentModel.transform.localRotation = Quaternion.identity;
                    _currentModel.transform.localScale = Vector3.one;

                    Quaternion baseRot = Item3DViewerOrientationRules.ResolveDisplayRotation(resolved.ResourcePath, resolved.AssetKey, resolved.ItemId);
                    var a = Instantiate(resolved.Prefab, _currentModel.transform);
                    a.name = "TwinA";
                    a.transform.localPosition = Vector3.zero;
                    a.transform.localRotation = baseRot * Quaternion.Euler(0f, -10f, 0f);
                    a.transform.localScale = Vector3.one;

                    // Mede os bounds reais do prefab unitário para separar o par proporcionalmente (evita sobreposição ou corte fora da câmera)
                    var singleBoundsList = new List<Bounds>(8);
                    CollectRendererBounds(a, singleBoundsList);
                    Vector3 singleSize = new Vector3(0.4f, 0.25f, 0.12f);
                    if (singleBoundsList.Count > 0)
                    {
                        Bounds sb = singleBoundsList[0];
                        for (int bi = 1; bi < singleBoundsList.Count; bi++) sb.Encapsulate(singleBoundsList[bi]);
                        if (sb.size.sqrMagnitude > 1e-6f) singleSize = sb.size;
                    }
                    float maxDim = Mathf.Max(singleSize.x, Mathf.Max(singleSize.y, singleSize.z));
                    float ox = Mathf.Max(singleSize.x * 0.14f, maxDim * 0.12f);
                    float oy = Mathf.Max(singleSize.y * 0.24f, maxDim * 0.14f);
                    float oz = Mathf.Max(singleSize.z * 0.70f, maxDim * 0.16f);
                    a.transform.localPosition = new Vector3(-ox, oy, -oz);

                    var b = Instantiate(resolved.Prefab, _currentModel.transform);
                    b.name = "TwinB";
                    b.transform.localPosition = new Vector3(ox, -oy, oz);
                    b.transform.localRotation = baseRot * Quaternion.Euler(0f, 10f, 0f);
                    b.transform.localScale = Vector3.one;
                }
                else
                {
                    _currentModel = Instantiate(resolved.Prefab, _itemPivot);
                    _currentModel.name = "Item3D_" + resolved.ItemId;
                    _currentModel.transform.localPosition = Vector3.zero;
                    // Pistolas: cano horizontal / coronha para baixo (Item3DViewerOrientationRules); demais itens como importados.
                    _currentModel.transform.localRotation = Item3DViewerOrientationRules.ResolveDisplayRotation(resolved.ResourcePath, resolved.AssetKey, resolved.ItemId);
                    _currentModel.transform.localScale = Vector3.one;
                }

                // Remove colisores, scripts de combate ou animators que possam mover o modelo fora do palco
                Item3DMockFactory.StripPhysicsComponents(_currentModel);
                BindExternalPbrMaterialsIfAvailable(_currentModel, resolved.AssetKey, resolved.ResourcePath, resolved.ItemDef);
                if (string.Equals(resolved.ItemId, "wpn_leg_grao_arquiteto", StringComparison.OrdinalIgnoreCase))
                    LavaBladeLook.Apply(_currentModel);
            }
            else
            {
                _currentModel = Item3DMockFactory.CreateItemMock(resolved.ItemDef, resolved.ItemId, _itemPivot);
                foreach (var r in _currentModel.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            FitAndCenterModel(_currentModel, TargetModelExtentMeters);
            MeasureCurrentModel();
            RefitCamera(resetZoom: true);
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            ApplyTransformImmediate();
        }

        /// <summary>Mede a esfera envolvente do modelo já escalado/centralizado no pivô.</summary>
        private void MeasureCurrentModel()
        {
            _boundsRadius = 0f;
            _boundsExtents = Vector3.zero;
            if (_currentModel == null) return;
            var list = new List<Bounds>(16);
            CollectRendererBounds(_currentModel, list);
            Vector3 pivotWorld = _itemPivot != null ? _itemPivot.position : Vector3.zero;
            if (!Item3DFraming.TryComputeSphere(list, out Vector3 centerWorld, out float radius)) return;
            // O modelo foi centralizado no pivô; qualquer resíduo vira folga no raio (a esfera gira em torno do pivô).
            _boundsRadius = radius + Vector3.Distance(centerWorld, pivotWorld);
            Bounds all = list[0];
            for (int i = 1; i < list.Count; i++) all.Encapsulate(list[i]);
            _boundsExtents = all.extents;
        }

        /// <summary>
        /// Recalcula distância de enquadramento, faixa de zoom e planos near/far.
        /// Chamado ao trocar de item, ao mudar o formato do viewport (tooltip/tela cheia) e no reset.
        /// </summary>
        private void RefitCamera(bool resetZoom)
        {
            if (_boundsRadius <= 0f) return;
            const float hoverBob = 0.032f;
            float prevFit = Mathf.Max(0.0001f, _fitDistance);
            float ratio = resetZoom ? 1f : _targetCamDistance / prevFit;

            _fitDistance = Item3DFraming.ComputeFitDistance(_boundsRadius + hoverBob, StageFieldOfView, TextureAspect, _displayAspect, _displayCrop);
            Item3DFraming.ComputeZoomRange(_fitDistance, out _minCamDistance, out _maxCamDistance);
            _targetCamDistance = Mathf.Clamp(_fitDistance * ratio, _minCamDistance, _maxCamDistance);
            if (resetZoom || !Application.isPlaying) _camDistance = _targetCamDistance;
            else _camDistance = Mathf.Clamp(_camDistance / prevFit * _fitDistance, _minCamDistance, _maxCamDistance);

            if (_stageCam != null)
            {
                Item3DFraming.ComputeClipPlanes(_minCamDistance, _maxCamDistance, _boundsRadius + hoverBob, out float near, out float far);
                _stageCam.nearClipPlane = near;
                _stageCam.farClipPlane = far;
            }
        }

        /// <summary>
        /// Informa o formato do retângulo onde o RenderTexture é exibido (viewport do tooltip, tela cheia, forja).
        /// Reenquadra se o aspect/modo de corte mudou, preservando o zoom relativo do jogador.
        /// </summary>
        public void SetDisplayInfo(float displayAspect, bool cropToFill)
        {
            if (displayAspect <= 0.01f || float.IsNaN(displayAspect) || float.IsInfinity(displayAspect)) return;
            if (Mathf.Abs(displayAspect - _displayAspect) < 0.01f && cropToFill == _displayCrop) return;
            _displayAspect = displayAspect;
            _displayCrop = cropToFill;
            if (_boundsRadius <= 0f) return;
            RefitCamera(resetZoom: false);
            ApplyTransformImmediate();
            if (_stageVisible) RenderSingleFrame();
        }

        /// <summary>Volta ao enquadramento ideal (zoom 1×) mantendo yaw/pitch (ex.: ao abrir a tela cheia).</summary>
        public void ReframeToFit()
        {
            if (_boundsRadius <= 0f) return;
            RefitCamera(resetZoom: true);
            ApplyTransformImmediate();
            if (_stageVisible) RenderSingleFrame();
        }

        /// <summary>
        /// Aplica multiplicador de distância relativo ao enquadramento padrão (&lt; 1 aproxima o modelo 3D para preencher melhor a vitrine).
        /// Mantido automaticamente se o viewport mudar de tamanho (<see cref="SetDisplayInfo"/>).
        /// </summary>
        public void SetZoomMultiplier(float multiplier)
        {
            if (_boundsRadius <= 0f || _fitDistance <= 0.0001f) return;
            float clampedRatio = Mathf.Clamp(multiplier, Item3DFraming.MinZoomRatio, Item3DFraming.MaxZoomRatio);
            _targetCamDistance = Mathf.Clamp(_fitDistance * clampedRatio, _minCamDistance, _maxCamDistance);
            _camDistance = _targetCamDistance;
            ApplyTransformImmediate();
            if (_stageVisible) RenderSingleFrame();
        }

        private static void CollectRendererBounds(GameObject model, List<Bounds> into)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                into.Add(r.bounds);
            }
        }

        private static bool IsWearableEquipmentSlot(ItemDefinition itemDef, string baseAssetKey)
        {
            if (itemDef != null)
            {
                switch (itemDef.EquipSlot)
                {
                    case EquipmentSlot.Headpiece:
                    case EquipmentSlot.Armor:
                    case EquipmentSlot.Gloves:
                    case EquipmentSlot.Forearm:
                    case EquipmentSlot.Arm:
                    case EquipmentSlot.LegShinKnee:
                    case EquipmentSlot.Feet:
                        return true;
                }
            }
            if (string.IsNullOrEmpty(baseAssetKey)) return false;
            return baseAssetKey.StartsWith("elm_", StringComparison.OrdinalIgnoreCase)
                || baseAssetKey.StartsWith("arm_", StringComparison.OrdinalIgnoreCase)
                || baseAssetKey.StartsWith("luv_", StringComparison.OrdinalIgnoreCase)
                || baseAssetKey.StartsWith("cal_", StringComparison.OrdinalIgnoreCase)
                || baseAssetKey.StartsWith("bot_", StringComparison.OrdinalIgnoreCase);
        }

        private void BindExternalPbrMaterialsIfAvailable(
            GameObject inst,
            string assetKey,
            string resourcePath = null,
            ItemDefinition itemDef = null)
        {
            if (inst == null) return;
            string rawLookup = !string.IsNullOrEmpty(resourcePath) ? resourcePath : assetKey;
            assetKey = PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder.ExtractBaseAssetKey(assetKey);
            if (string.IsNullOrEmpty(assetKey) && !string.IsNullOrEmpty(resourcePath))
                assetKey = PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder.ExtractBaseAssetKey(resourcePath);
            if (string.IsNullOrEmpty(assetKey)) return;

            // 0. Equipamentos vestíveis (elmo/armadura/luvas/calça/botas): delega ao EquipmentPbrMaterialBinder
            // para preservar separação multi-slot (ArmorPlate / UnderSuit / ArmorTrim) e materiais CAD nativos!
            if (IsWearableEquipmentSlot(itemDef, assetKey)
                && PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder.ApplyExternalPbrOrPreserveNative(
                    inst, rawLookup, disableShadows: true, emissionIntensity: 1.45f))
            {
                return;
            }

            // 1. Pets: vincula o atlas oficial em Textures/Pets/*_atlas com Metallic/Smoothness próprios do pet
            bool isPetAtlas = PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder.TryResolvePetAtlas(
                rawLookup, out Texture2D petAtlas, out float petMetallic, out float petSmoothness);
            if (!isPetAtlas && itemDef != null && itemDef.EquipSlot == EquipmentSlot.Pet && !string.IsNullOrEmpty(itemDef.VisualAssetId))
            {
                isPetAtlas = PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder.TryResolvePetAtlas(
                    "pet_" + itemDef.VisualAssetId, out petAtlas, out petMetallic, out petSmoothness);
            }

            Texture2D albedo = isPetAtlas
                ? petAtlas
                : LoadFirstTexture(
                    $"Textures/Pets/PBR/{assetKey}_albedo",
                    $"Textures/Currency/{assetKey}_albedo",
                    $"Textures/Items/{assetKey}_albedo",
                    $"Textures/Items/{assetKey}_diffuse",
                    $"Textures/Equipment/{assetKey}_albedo",
                    $"Textures/Weapons/{assetKey}_albedo",
                    $"Textures/Weapons/{assetKey}_texture_diffuse");

            Texture2D normal = isPetAtlas ? null : LoadFirstTexture(
                $"Textures/Pets/PBR/{assetKey}_normal",
                $"Textures/Currency/{assetKey}_normal",
                $"Textures/Items/{assetKey}_normal",
                $"Textures/Equipment/{assetKey}_normal",
                $"Textures/Weapons/{assetKey}_normal",
                $"Textures/Weapons/{assetKey}_texture_normal");

            Texture2D metallic = isPetAtlas ? null : LoadFirstTexture(
                $"Textures/Pets/PBR/{assetKey}_metallic",
                $"Textures/Currency/{assetKey}_metallic",
                $"Textures/Items/{assetKey}_metallic",
                $"Textures/Equipment/{assetKey}_metallic",
                $"Textures/Weapons/{assetKey}_metallic");

            Texture2D emissive = isPetAtlas ? null : LoadFirstTexture(
                $"Textures/Pets/PBR/{assetKey}_emissive",
                $"Textures/Currency/{assetKey}_emissive",
                $"Textures/Items/{assetKey}_emissive",
                $"Textures/Equipment/{assetKey}_emissive",
                $"Textures/Weapons/{assetKey}_emissive");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit")
                ?? Resources.Load<Material>("HD2D_LitTemplate")?.shader
                ?? Shader.Find("Standard");
            var renderers = inst.GetComponentsInChildren<Renderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;

                var existing = r.sharedMaterial;
                bool needsExternalPbr = albedo != null || existing == null || existing.shader == null
                    || existing.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!needsExternalPbr) continue;

                var mat = new Material(urpLit) { name = "Mat_Item3DPreview_" + assetKey };
                if (albedo != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
                }
                if (normal != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normal);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (emissive != null && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emissive);
                    mat.SetColor("_EmissionColor", new Color(1.45f, 1.45f, 1.45f, 1f));
                }
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", metallic);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1.0f);
                }
                else
                {
                    float matMetal = isPetAtlas ? petMetallic : 0.32f;
                    float matSmooth = isPetAtlas ? petSmoothness : 0.52f;
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", matMetal);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", matSmooth);
                }

                _ownedRuntimeMaterials.Add(mat);

                var slotMats = r.sharedMaterials;
                if (slotMats == null || slotMats.Length <= 1)
                {
                    r.sharedMaterial = mat;
                }
                else
                {
                    var assigned = new Material[slotMats.Length];
                    for (int m = 0; m < assigned.Length; m++)
                        assigned[m] = mat;
                    r.sharedMaterials = assigned;
                }
            }
        }

        private static Texture2D LoadFirstTexture(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                if (string.IsNullOrEmpty(paths[i])) continue;
                var t = Resources.Load<Texture2D>(paths[i]);
                if (t != null) return t;
            }
            return null;
        }

        private static void FitAndCenterModel(GameObject model, float targetExtent)
        {
            var list = new List<Bounds>(16);
            CollectRendererBounds(model, list);
            if (list.Count == 0) return;
            Bounds bounds = list[0];
            for (int i = 1; i < list.Count; i++) bounds.Encapsulate(list[i]);

            float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (maxDim < 0.0001f) maxDim = 1f;
            float scale = targetExtent / maxDim;
            model.transform.localScale = Vector3.one * scale;

            // Recalcula após escalar para centralizar perfeitamente no pivô (rotação 360° e visão inferior sem desvio!)
            list.Clear();
            CollectRendererBounds(model, list);
            if (list.Count == 0) return;
            bounds = list[0];
            for (int i = 1; i < list.Count; i++) bounds.Encapsulate(list[i]);

            Vector3 pivotWorld = model.transform.parent != null ? model.transform.parent.position : Vector3.zero;
            Vector3 offsetWorld = bounds.center - pivotWorld;
            model.transform.position -= offsetWorld;
        }
    }
}
