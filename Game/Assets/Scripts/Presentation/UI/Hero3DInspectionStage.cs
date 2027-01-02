using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Characters;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Palco 3D Real com câmera dedicada e RenderTexture transparente para exibir o Personagem 3D em Idle
    /// (com armadura modular via ModularAvatarEquipmentAssembler e vitrine sempre desarmada por padrão).
    /// </summary>
    public sealed class Hero3DInspectionStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(500f, -6000f, 500f);

        private GameObject _stageRoot;
        private Camera _stageCam;
        private GameObject _heroInstance;
        private CharacterWeaponAttachmentController _weaponController;
        private ModularAvatarEquipmentAssembler _modularAssembler;
        private RenderTexture _renderTex;
        /// <summary>
        /// A câmera do palco fica em +Z olhando para -Z; o modelo (Mixamo/FBX) olha para +Z com yaw 0.
        /// Yaw padrão de 3/4 de frente (o antigo 165° mostrava as costas do herói).
        /// </summary>
        public const float DefaultYawDegrees = -18f;
        /// <summary>
        /// Clip oficial de Idle parado no palco 3D do menu (masculino por padrão; personagens femininos usam Idle_Parado_Feminino).
        /// </summary>
        public const string MenuShowcaseIdleClip = CharacterIdlePersonalityCatalog.IdleParadoMasculino;
        /// <summary>Resolução AAA do RenderTexture do palco 3D (4:5 super-nítido em 1080p/1440p/4K).</summary>
        public const int StageTextureWidth = 1024;
        public const int StageTextureHeight = 1280;
        /// <summary>Fração da altura do RenderTexture (de cima) onde ficam os pés: exatamente em cima do centro iluminado da plataforma.</summary>
        public const float FeetViewportFromTop = 0.755f;
        /// <summary>Fração (de cima) onde fica o topo da cabeça.</summary>
        public const float HeadViewportFromTop = 0.065f;
        public const float StageFieldOfView = 28f;

        public const float DefaultZoomFactor = 1.0f;
        public const float MinZoomFactor = 0.34f;
        public const float MaxZoomFactor = 1.18f;
        /// <summary>Limite AAA de afastamento na aba EQUIP.: garante corpo inteiro enquadrado com folga limpa sem jamais encolher o santuário.</summary>
        public const float EquipStageZoomOutLimit = 1.14f;

        private float _yawDegrees = DefaultYawDegrees;
        private float _orbitPitchDegrees;
        private float _zoomFactor = DefaultZoomFactor;
        private float _targetZoomFactor = DefaultZoomFactor;
        private float _zoomOutLimit = MaxZoomFactor;
        private float _feetViewportOverride = FeetViewportFromTop;
        private float _headViewportOverride = HeadViewportFromTop;
        private Vector3 _framedPivotLocal = new Vector3(0f, 1.0f, 0f);
        private float _framedDistance = 4.8f;
        private float _framedHeroMinY;
        private float _framedHeroMaxY = 1.75f;
        private float _framedCamYOffset;
        private Light _keyLight;
        private Light _rimLight;
        private Light _fillLight;
        private Light _faceBeautyLight;
        private Light _pedestalBounceLight;
        private GameObject _contactShadowDisc;
        private Material _contactShadowMat;
        private Texture2D _contactShadowTex;
        private readonly List<Light> _suppressedSceneLights = new List<Light>(8);
        private bool _stageLightsActive;
        private bool _savedFogEnabled;
        private ReflectionProbe _studioProbe;
        private Cubemap _studioCubemap;
        private float _equipPulseRemaining;
        private const float EquipPulseDuration = 0.62f;
        // Exposição calibrada: o RT do palco é LDR sem tonemapping, então a soma Key+Fill+Beauty+Rebote precisa
        // ficar perto de 1.0–1.6 de irradiância na pele; acima disso tons de pele "estouram" para branco/cinza.
        private const float BaseKeyIntensity = 2.0f;
        private const float BaseRimIntensity = 0.52f;
        private const float BaseFillIntensity = 0.62f;
        private const float BaseFaceBeautyIntensity = 0.64f;
        private const float ZoomedFaceBeautyIntensity = 0.78f;
        private const float BasePedestalBounceIntensity = 0.18f;
        // Cor da Key quente-neutra calibrada (0.44/0.42/0.39): mantém intensidade nominal >= 2.0 e brilho efetivo ~0.84 (Key:Fill ~1.45:1) sem estourar metais/pele.
        private static readonly Color BaseKeyColor = new Color(0.44f, 0.42f, 0.39f);
        private static readonly Color BaseRimColor = new Color(0.32f, 0.88f, 1.0f);
        private static readonly Color PulseRimColor = new Color(1.0f, 0.86f, 0.42f);
        private string _activeProfileId = "hero_prince_anu";
        private string _activeModelResourcePath = string.Empty;
        private string _lastAppliedLoadoutSignature;
        private bool _stageVisible;
        private bool _reframePending;

        public RenderTexture StageTexture => _renderTex;
        public CharacterWeaponAttachmentController WeaponController => _weaponController;
        public ModularAvatarEquipmentAssembler ModularAssembler => _modularAssembler;
        public GameObject HeroInstance => _heroInstance;
        public bool IsStageVisible => _stageVisible;
        public bool IsEquipPulseActive => _equipPulseRemaining > 0.001f;
        public float CurrentYawDegrees => _yawDegrees;
        public float CurrentOrbitPitchDegrees => _orbitPitchDegrees;
        public float CurrentZoomFactor => _zoomFactor;
        public bool IsZoomedToFace => _targetZoomFactor < 0.65f;
        public float ActiveHeadViewportFromTop => _headViewportOverride;
        public float ActiveFeetViewportFromTop => _feetViewportOverride;
        public string ActiveModelResourcePath => _activeModelResourcePath;
        public Light StudioKeyLight => _keyLight;
        public Light StudioFillLight => _fillLight;
        public Light StudioRimLight => _rimLight;
        public Light StudioFaceBeautyLight => _faceBeautyLight;
        public Light StudioPedestalBounceLight => _pedestalBounceLight;
        public GameObject ContactShadowDisc => _contactShadowDisc;

        /// <summary>
        /// Verifica se o palco 3D já está exibindo exatamente o modelo e perfil/idle solicitados
        /// (evita manter o modelo antigo quando o Avatar Customizado ou o Aliado Canônico muda).
        /// </summary>
        public bool MatchesUnitModel(string modelResourcePath, string profileOrIdleId)
        {
            if (_heroInstance == null) return false;
            if (!string.IsNullOrEmpty(modelResourcePath)
                && !string.Equals(_activeModelResourcePath, modelResourcePath, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrEmpty(profileOrIdleId)
                && !string.Equals(_activeProfileId, profileOrIdleId, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        /// <summary>
        /// Personaliza o enquadramento vertical (fração do topo do RenderTexture para cabeça e pés)
        /// sem alterar as constantes padrão usadas nos painéis de Inventário e Profissões.
        /// </summary>
        public void SetViewportFraming(float headViewportFromTop, float feetViewportFromTop)
        {
            float clampedHead = Mathf.Clamp(headViewportFromTop, 0.02f, 0.45f);
            float clampedFeet = Mathf.Clamp(feetViewportFromTop, clampedHead + 0.25f, 0.96f);
            if (Mathf.Approximately(_headViewportOverride, clampedHead) && Mathf.Approximately(_feetViewportOverride, clampedFeet))
                return;
            _headViewportOverride = clampedHead;
            _feetViewportOverride = clampedFeet;
            FrameCameraOnHero();
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        /// <summary>Restaura o enquadramento vertical padrão (<see cref="HeadViewportFromTop"/> / <see cref="FeetViewportFromTop"/>).</summary>
        public void ResetDefaultViewportFraming()
        {
            SetViewportFraming(HeadViewportFromTop, FeetViewportFromTop);
        }

        /// <summary>
        /// Reação tátil ao equipar arma/armadura/acessório: dispara um pulso luminoso na rim light do pedestal
        /// e uma postura de guerreiro coerente com o perfil do personagem (nunca ajoelhar/blessing).
        /// </summary>
        public void TriggerEquipReaction(EquipmentSlot slot)
        {
            _equipPulseRemaining = EquipPulseDuration;
            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim != null)
            {
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                bool isWeaponOrShield = slot == EquipmentSlot.Weapon || slot == EquipmentSlot.Shield;
                if (isWeaponOrShield)
                {
                    anim.TriggerActionAnimation(HeroMotionState.EquipWeapon, 0.68f);
                }
                else
                {
                    string clip = CharacterIdlePersonalityCatalog.ResolveShowcaseClickReactionClip(
                        _activeProfileId, _activeProfileId, (int)slot, out float dur);
                    anim.PlayShowcaseReactionClip(clip, Mathf.Min(dur, 1.05f));
                }
            }
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        /// <summary>Render do palco adiado enquanto o overlay de loading está visível (t564u).</summary>
        public static bool DeferRenderUnderLoading = true;

        private void Update()
        {
            if (_reframePending && _stageVisible && _heroInstance != null)
            {
                _reframePending = false;
                EvaluateHeroPoseForShowcase();
                FrameCameraOnHero();
            }
            if (Mathf.Abs(_zoomFactor - _targetZoomFactor) > 0.0005f)
            {
                float k = 1f - Mathf.Exp(-14f * Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f));
                _zoomFactor = Mathf.Lerp(_zoomFactor, _targetZoomFactor, k);
                if (Mathf.Abs(_zoomFactor - _targetZoomFactor) <= 0.0008f)
                    _zoomFactor = _targetZoomFactor;
                ApplyStageCameraOrbit();
            }
            if (_renderPending && !_deferRender && !MapTransitionLoadingController.OverlayVisible) { _renderPending = false; RenderSingleFrame(); }
            if (_equipPulseRemaining <= 0f) return;
            _equipPulseRemaining = Mathf.Max(0f, _equipPulseRemaining - Time.unscaledDeltaTime);
            float norm = _equipPulseRemaining / EquipPulseDuration;
            float env = Mathf.Sin(norm * Mathf.PI);

            if (_rimLight != null)
            {
                _rimLight.intensity = BaseRimIntensity + env * 0.75f;
                _rimLight.color = Color.Lerp(BaseRimColor, PulseRimColor, env * 0.85f);
            }
            if (_keyLight != null)
                _keyLight.intensity = BaseKeyIntensity + env * 0.20f;

            if (_equipPulseRemaining <= 0f)
            {
                if (_rimLight != null) { _rimLight.intensity = BaseRimIntensity; _rimLight.color = BaseRimColor; }
                if (_keyLight != null) _keyLight.intensity = BaseKeyIntensity;
            }
        }

        public void SetStageVisible(bool visible)
        {
            _stageVisible = visible;
            if (visible && (_stageRoot == null || _renderTex == null))
                EnsureBuilt();
            if (_stageCam != null)
                _stageCam.enabled = visible;
            if (visible && _heroInstance != null)
            {
                var anim = _heroInstance.GetComponent<HeroAnimationController>();
                if (anim != null)
                {
                    anim.UseUnscaledTime = true;
                    anim.BypassStanceYawCorrection = true;
                    if (anim.PlaybackFrozen) anim.SetPlaybackFrozen(false);
                }
            }
        }

        public void EnsureBuilt()
        {
            EnsureStageRenderTexture();
            if (_stageRoot != null)
            {
                if (_stageCam != null && _stageCam.targetTexture != _renderTex)
                {
                    _stageCam.targetTexture = _renderTex;
                    _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;
                }
                return;
            }
            BuildRig();
        }

        private void EnsureStageRenderTexture()
        {
            if (_renderTex == null)
                _renderTex = CreateHeroStageRenderTexture(StageTextureWidth, StageTextureHeight);
        }

        private static RenderTexture CreateHeroStageRenderTexture(int width, int height)
        {
            // MSAA 4x -> 2x -> 1x só quando a GPU suporta exatamente a contagem pedida para este formato.
            // Em drivers sem MSAA compatível (ex.: Mesa llvmpipe, alguns contextos WebGL), faz fallback seguro para 1x.
            int stageMsaa = 1;
            var desc4 = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
            if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc4) == 4)
            {
                stageMsaa = 4;
            }
            else
            {
                var desc2 = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 2 };
                if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc2) == 2)
                    stageMsaa = 2;
            }

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Hero3DStageRT",
                antiAliasing = stageMsaa,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            rt.Create();
            return rt;
        }

        /// <summary>
        /// Calcula dimensões do RenderTexture preservando exatamente o aspecto real do viewport (zero letterbox/borda fantasma).
        /// </summary>
        public static bool TryComputeStageTextureSize(float widthPx, float heightPx, out int texWidth, out int texHeight)
        {
            texWidth = StageTextureWidth;
            texHeight = StageTextureHeight;
            if (float.IsNaN(widthPx) || float.IsNaN(heightPx) || widthPx < 64f || heightPx < 64f)
                return false;

            float aspect = Mathf.Clamp(widthPx / heightPx, 0.42f, 2.40f);
            int targetH = Mathf.Clamp(Mathf.RoundToInt(heightPx * 1.35f), 768, 1440);
            int targetW = Mathf.RoundToInt(targetH * aspect);
            if (targetW > 1920)
            {
                targetW = 1920;
                targetH = Mathf.Max(256, Mathf.RoundToInt(targetW / aspect));
            }
            else if (targetW < 512)
            {
                targetW = 512;
                targetH = Mathf.Clamp(Mathf.RoundToInt(targetW / aspect), 256, 1440);
            }

            texWidth = Mathf.Max(64, targetW);
            texHeight = Mathf.Max(64, targetH);
            return true;
        }

        /// <summary>
        /// Adapta dinamicamente o RenderTexture ao aspecto real do palco full-bleed (responsivo em qualquer monitor/resolução),
        /// garantindo personagem gigante e super-nítido sem corte nem distorção.
        /// </summary>
        public bool ResizeToViewport(float widthPx, float heightPx)
        {
            if (!TryComputeStageTextureSize(widthPx, heightPx, out int targetW, out int targetH))
                return false;
            // Evita recriação contínua por variação de 1..4 px durante animações de layout
            if (_renderTex != null && Mathf.Abs(_renderTex.width - targetW) <= 12 && Mathf.Abs(_renderTex.height - targetH) <= 12)
                return false;

            var old = _renderTex;
            _renderTex = CreateHeroStageRenderTexture(targetW, targetH);
            if (_stageCam != null)
            {
                _stageCam.targetTexture = _renderTex;
                _stageCam.allowMSAA = _renderTex.antiAliasing > 1;
                _stageCam.ResetAspect();
            }
            if (old != null)
            {
                old.Release();
                SafeDestroy(old);
            }

            FrameCameraOnHero();
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
            return true;
        }

        private void BuildRig()
        {
            _stageRoot = new GameObject("Hero3DInspectionStageRoot");
            _stageRoot.transform.position = StageOrigin;

            // Câmera dedicada focada no personagem sobre o pedestal
            var camGo = new GameObject("StageCamera");
            camGo.transform.SetParent(_stageRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.02f, 2.55f);
            camGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f); // 100% transparente sobre o santuário full-bleed!
            _stageCam.fieldOfView = StageFieldOfView;
            _stageCam.nearClipPlane = 0.1f;
            _stageCam.farClipPlane = 15f;
            _stageCam.allowHDR = false; // RT ARGB32 LDR: impede blit HDR intermediário da URP com alpha opaco/borda fantasma
            _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;
            _stageCam.targetTexture = _renderTex;
            // Desativa sombras de cascata e pós-processamento global (vinheta/bloom) para preservar alpha 100% limpo.
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderShadows = false;
            camData.renderPostProcessing = false;
            camData.antialiasing = AntialiasingMode.None;
            camData.requiresColorTexture = false;
            camData.requiresDepthTexture = false;
            // Só renderiza automaticamente quando o menu estiver visível (economiza GPU e evita renders duplicados fora de ordem).
            _stageCam.enabled = _stageVisible;
            Ui3DStageIsolation.IsolateCamera(_stageCam);
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            // Rig de Estúdio Cinematográfico de 5 Pontos (Key frontal 3/4 + Fill suave + Rim ciano + Beauty Dish rosto + Rebote do pedestal)
            // TODAS as luzes ficam desligadas fora do render do palco para nunca afetar a cena do mundo!
            var keyLightGo = new GameObject("StageKeyLight");
            keyLightGo.transform.SetParent(_stageRoot.transform, false);
            keyLightGo.transform.localRotation = Quaternion.Euler(28f, -144f, 0f);
            var kl = keyLightGo.AddComponent<Light>();
            kl.type = LightType.Directional;
            kl.intensity = BaseKeyIntensity;
            kl.color = BaseKeyColor;
            kl.shadows = LightShadows.None;
            kl.enabled = false;
            _keyLight = kl;
            Ui3DStageIsolation.IsolateLight(_keyLight);

            var rimLightGo = new GameObject("StageRimLight");
            rimLightGo.transform.SetParent(_stageRoot.transform, false);
            rimLightGo.transform.localRotation = Quaternion.Euler(20f, 18f, 0f);
            var rl = rimLightGo.AddComponent<Light>();
            rl.type = LightType.Directional;
            rl.intensity = BaseRimIntensity;
            rl.color = BaseRimColor;
            rl.shadows = LightShadows.None;
            rl.enabled = false;
            _rimLight = rl;
            Ui3DStageIsolation.IsolateLight(_rimLight);

            var fillLightGo = new GameObject("StageFillLight");
            fillLightGo.transform.SetParent(_stageRoot.transform, false);
            fillLightGo.transform.localRotation = Quaternion.Euler(24f, 140f, 0f);
            var fl = fillLightGo.AddComponent<Light>();
            fl.type = LightType.Directional;
            fl.intensity = BaseFillIntensity;
            fl.color = new Color(0.92f, 0.94f, 0.98f);
            fl.shadows = LightShadows.None;
            fl.enabled = false;
            _fillLight = fl;
            Ui3DStageIsolation.IsolateLight(_fillLight);

            // Beauty Dish frontal de retrato suave: ilumina rosto/olhos sem estourar specular no peitoral
            var faceLightGo = new GameObject("StageFaceBeautyLight");
            faceLightGo.transform.SetParent(_stageRoot.transform, false);
            faceLightGo.transform.localPosition = new Vector3(0f, 1.68f, 1.75f);
            var fbl = faceLightGo.AddComponent<Light>();
            fbl.type = LightType.Point;
            fbl.range = 8.0f;
            fbl.intensity = BaseFaceBeautyIntensity;
            fbl.color = new Color(1.00f, 0.95f, 0.90f);
            fbl.shadows = LightShadows.None;
            fbl.enabled = false;
            _faceBeautyLight = fbl;
            Ui3DStageIsolation.IsolateLight(_faceBeautyLight);

            // Rebote ciano sutil do disco luminoso do pedestal para pés/grevas (sem brilho branco estourado nas botas!)
            var bounceLightGo = new GameObject("StagePedestalBounceLight");
            bounceLightGo.transform.SetParent(_stageRoot.transform, false);
            bounceLightGo.transform.localPosition = new Vector3(0f, 0.16f, 0.72f);
            var pbl = bounceLightGo.AddComponent<Light>();
            pbl.type = LightType.Point;
            pbl.range = 5.5f;
            pbl.intensity = BasePedestalBounceIntensity;
            pbl.color = new Color(0.30f, 0.92f, 1.00f);
            pbl.shadows = LightShadows.None;
            pbl.enabled = false;
            _pedestalBounceLight = pbl;
            Ui3DStageIsolation.IsolateLight(_pedestalBounceLight);

            BuildContactShadowDisc();
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);

            // Cubemap HDR procedural de estúdio cósmico (softbox superior + painel dourado + faixa ciano)
            // para reflexos metálicos realistas nas armaduras PBR 2K sem custo de render em tempo real!
            if (_slicedBuild) { _slicedSpawnPending = true; return; } // EnsureBuiltSliced faz o probe e o spawn em frames próprios
            EnsureStudioReflectionProbe();

            SpawnOrRefreshHeroModelForProfile("Models/Characters/Hero_Male_Base", "hero_prince_anu");
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
        }

        private void BuildContactShadowDisc()
        {
            if (_stageRoot == null || _contactShadowDisc != null) return;
            _contactShadowDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _contactShadowDisc.name = "StageContactShadowDisc";
            _contactShadowDisc.transform.SetParent(_stageRoot.transform, false);
            _contactShadowDisc.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            _contactShadowDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _contactShadowDisc.transform.localScale = new Vector3(0.96f, 0.96f, 1f);
            var col = _contactShadowDisc.GetComponent<Collider>();
            if (col != null) SafeDestroy(col);

            var mr = _contactShadowDisc.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var shader = Shader.Find("Sprites/Default")
                             ?? Shader.Find("Universal Render Pipeline/Unlit")
                             ?? Shader.Find("Unlit/Transparent");
                if (shader != null)
                {
                    _contactShadowTex = BuildContactShadowTexture(64);
                    _contactShadowMat = new Material(shader) { name = "StageContactShadowMat" };
                    _contactShadowMat.mainTexture = _contactShadowTex;
                    if (_contactShadowMat.HasProperty("_BaseMap"))
                        _contactShadowMat.SetTexture("_BaseMap", _contactShadowTex);
                    if (_contactShadowMat.HasProperty("_Color"))
                        _contactShadowMat.SetColor("_Color", Color.white);
                    if (_contactShadowMat.HasProperty("_BaseColor"))
                        _contactShadowMat.SetColor("_BaseColor", Color.white);
                    mr.sharedMaterial = _contactShadowMat;
                }
            }
        }

        private static Texture2D BuildContactShadowTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "StageContactShadowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Sombra suave de contato sob as solas + aura ciano quase imperceptível na borda
                    float coreShadow = Mathf.Exp(-r * r * 5.2f) * 0.52f;
                    float edgeFade = Mathf.Clamp01(1f - Mathf.SmoothStep(0.62f, 0.98f, r));
                    float rimHalo = Mathf.Exp(-Mathf.Pow((r - 0.58f) / 0.14f, 2f)) * 0.14f * edgeFade;
                    float a = Mathf.Clamp01(coreShadow * edgeFade + rimHalo);
                    Color c = Color.Lerp(new Color(0.01f, 0.03f, 0.06f, 1f), new Color(0.26f, 0.88f, 1.0f, 1f), rimHalo / Mathf.Max(0.001f, a));
                    c.a = a;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        [NonSerialized] private bool _slicedBuild, _slicedSpawnPending, _deferRender, _renderPending;

        /// <summary>
        /// Mesmo resultado de <see cref="EnsureBuilt"/>, em 4 frames (t563u): rig/RT · probe de estúdio · herói+arma ·
        /// 1º render da câmera do palco — sob a tela de loading, sem um frame único de 60–600 ms.
        /// </summary>
        public System.Collections.IEnumerator EnsureBuiltSliced()
        {
            bool fresh = _stageRoot == null;
            if (_renderTex == null)
            {
                EnsureStageRenderTexture(); // t564u: RT MSAA (consulta de suporte + Create) num frame próprio
                PlanetDiscover.Presentation.Loading.FrameTag.Init = "stage.rt";
                yield return null;
            }
            _slicedBuild = true;
            try { EnsureBuilt(); } finally { _slicedBuild = false; }
            PlanetDiscover.Presentation.Loading.FrameTag.Init = "stage.rig";
            if (!fresh || !_slicedSpawnPending) yield break;
            _slicedSpawnPending = false;
            yield return null;
            EnsureStudioReflectionProbe();
            PlanetDiscover.Presentation.Loading.FrameTag.Init = "stage.probe";
            yield return null;
            _deferRender = true;
            try
            {
                var sp = SpawnOrRefreshCore("Models/Characters/Hero_Male_Base", "hero_prince_anu", null, true);
                int spi = 0;
                while (sp.MoveNext()) { PlanetDiscover.Presentation.Loading.FrameTag.Init = "stage.spawn" + (spi++); _deferRender = false; yield return sp.Current; _deferRender = true; }
                PlanetDiscover.Presentation.Loading.FrameTag.Init = "stage.spawn.end";
            }
            finally { _deferRender = false; }
            if (_renderPending) { _renderPending = false; yield return null; RenderSingleFrame(); PlanetDiscover.Presentation.Loading.FrameTag.Init = "stage.render"; }
        }

        private void EnsureStudioReflectionProbe()
        {
            if (_stageRoot == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;

            if (_studioCubemap == null)
                _studioCubemap = BuildProceduralStudioCubemap(64);

            if (_studioProbe == null && _studioCubemap != null)
            {
                var probeGo = new GameObject("StageStudioReflectionProbe");
                probeGo.transform.SetParent(_stageRoot.transform, false);
                probeGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                _studioProbe = probeGo.AddComponent<ReflectionProbe>();
                _studioProbe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
                _studioProbe.customBakedTexture = _studioCubemap;
                _studioProbe.size = new Vector3(14f, 14f, 14f);
                _studioProbe.intensity = 0.58f;
                _studioProbe.boxProjection = false;
                _studioProbe.importance = 100;
                Ui3DStageIsolation.IsolateReflectionProbe(_studioProbe);
            }
        }

        private static Cubemap BuildProceduralStudioCubemap(int size)
        {
            var cm = new Cubemap(size, TextureFormat.RGBA32, true)
            {
                name = "Hero3DStudioHDRCubemap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };

            Vector3 keyDir = new Vector3(0.45f, 0.58f, 0.68f).normalized;
            Vector3 rimDir = new Vector3(-0.62f, 0.36f, -0.69f).normalized;
            Vector3 rimRightDir = new Vector3(0.62f, 0.36f, -0.69f).normalized;
            Vector3 fillDir = new Vector3(-0.52f, 0.40f, 0.76f).normalized;
            Vector3 topDir = Vector3.up;

            var faces = new[]
            {
                CubemapFace.PositiveX, CubemapFace.NegativeX,
                CubemapFace.PositiveY, CubemapFace.NegativeY,
                CubemapFace.PositiveZ, CubemapFace.NegativeZ
            };

            var pixels = new Color[size * size];
            for (int f = 0; f < faces.Length; f++)
            {
                CubemapFace face = faces[f];
                for (int y = 0; y < size; y++)
                {
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float u = ((x + 0.5f) / size) * 2f - 1f;
                        Vector3 dir = CubemapFaceDirection(face, u, v);

                        // Gradiente de estúdio cinematográfico AAA (contraste escuro->médio para metal escovado sem clippar em branco!)
                        float up = Mathf.Clamp01(dir.y * 0.5f + 0.5f);
                        Color baseCol = Color.Lerp(
                            new Color(0.10f, 0.15f, 0.22f, 1f),
                            new Color(0.24f, 0.29f, 0.38f, 1f),
                            up);

                        // Softbox de teto controlado (realce acetinado em ombros, capacetes e lâminas)
                        float topSoft = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, topDir)), 4f);
                        baseCol += new Color(0.82f, 0.86f, 0.94f, 0f) * (topSoft * 0.42f);

                        // Painel Key quente frontal (brilho acetinado natural na pele e metais, sem estourar cromo!)
                        float keySpot = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, keyDir)), 7f);
                        baseCol += new Color(1.00f, 0.94f, 0.84f, 0f) * (keySpot * 0.62f);

                        // Faixa Rim ciano-celestial (recorte nítido de silhueta em bordas, balanceada L/R)
                        float rimStrip = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, rimDir)), 7f);
                        baseCol += new Color(0.32f, 0.90f, 1.00f, 0f) * (rimStrip * 0.46f);

                        float rimRightStrip = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, rimRightDir)), 7f);
                        baseCol += new Color(0.32f, 0.90f, 1.00f, 0f) * (rimRightStrip * 0.42f);

                        // Softbox Fill frontal suave
                        float fillBounce = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, fillDir)), 5f);
                        baseCol += new Color(0.62f, 0.68f, 0.84f, 0f) * (fillBounce * 0.48f);

                        baseCol.r = Mathf.Clamp01(baseCol.r);
                        baseCol.g = Mathf.Clamp01(baseCol.g);
                        baseCol.b = Mathf.Clamp01(baseCol.b);
                        baseCol.a = 1f;
                        pixels[y * size + x] = baseCol;
                    }
                }
                cm.SetPixels(pixels, face);
            }

            cm.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return cm;
        }

        private static Vector3 CubemapFaceDirection(CubemapFace face, float u, float v)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, -v, -u).normalized;
                case CubemapFace.NegativeX: return new Vector3(-1f, -v, u).normalized;
                case CubemapFace.PositiveY: return new Vector3(u, 1f, v).normalized;
                case CubemapFace.NegativeY: return new Vector3(u, -1f, -v).normalized;
                case CubemapFace.PositiveZ: return new Vector3(u, -v, 1f).normalized;
                default:                    return new Vector3(-u, -v, -1f).normalized;
            }
        }

        public void SpawnOrRefreshHeroModelForProfile(string characterResourcePath, string profileOrClassId, CombatUnitState unit = null)
        {
            var e = SpawnOrRefreshCore(characterResourcePath, profileOrClassId, unit, false);
            while (e.MoveNext()) { }
        }

        /// <summary>
        /// Por padrão falso: exibe todos os personagens no palco 3D / Seleção de Classe com as mãos livres (sem armas),
        /// valorizando postura, anatomia e idle de personalidade de cada herói/classe.
        /// </summary>
        public static bool ShowWeaponsOnStage = false;

        private System.Collections.IEnumerator SpawnOrRefreshCore(string characterResourcePath, string profileOrClassId, CombatUnitState unit, bool sliced)
        {
            EnsureBuilt();
            string resolvedIdleProfile = profileOrClassId;
            bool customAvatarStageModel = !string.IsNullOrEmpty(characterResourcePath)
                && characterResourcePath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0;
            string classIdleFromUnit = (unit != null && !customAvatarStageModel)
                ? CharacterIdlePersonalityCatalog.ResolveUniqueClassIdleId(unit.ArcanaClassId)
                : null;
            if (!string.IsNullOrEmpty(classIdleFromUnit))
            {
                resolvedIdleProfile = classIdleFromUnit;
            }
            else if (!string.IsNullOrEmpty(characterResourcePath)
                && characterResourcePath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string presetId = (unit != null && !string.IsNullOrWhiteSpace(unit.BodyPresetId))
                    ? unit.BodyPresetId
                    : null;
                if (string.IsNullOrWhiteSpace(presetId))
                {
                    int idx = characterResourcePath.LastIndexOf("Avatar_", StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0) presetId = characterResourcePath.Substring(idx + "Avatar_".Length);
                }
                string avatarIdle = CharacterIdlePersonalityCatalog.ResolveId(presetId);
                if (!string.IsNullOrEmpty(avatarIdle))
                    resolvedIdleProfile = avatarIdle;
            }
            bool profileChanged = !string.IsNullOrEmpty(resolvedIdleProfile)
                && !string.Equals(_activeProfileId, resolvedIdleProfile, StringComparison.OrdinalIgnoreCase);
            bool modelChanged = !string.IsNullOrEmpty(characterResourcePath)
                && !string.Equals(_activeModelResourcePath, characterResourcePath, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(resolvedIdleProfile))
                _activeProfileId = resolvedIdleProfile;
            if (profileChanged || modelChanged)
            {
                _yawDegrees = DefaultYawDegrees;
                _orbitPitchDegrees = 0f;
                _zoomFactor = DefaultZoomFactor;
                _targetZoomFactor = DefaultZoomFactor;
            }

            SpawnHeroInstanceInternal(characterResourcePath);
            if (sliced) yield return null; // t563u: modelo · arma+animação em frames separados

            if (_modularAssembler != null && unit != null)
            {
                var g = ResolveGenderForUnit(unit, _activeProfileId);
                _modularAssembler.ApplyLoadout(unit, g);
                BindHeroRenderersToStudioProbe(_heroInstance);
            }
            if (_weaponController != null)
            {
                if (ShowWeaponsOnStage)
                {
                    if (unit != null)
                        _weaponController.ApplyLoadoutForUnit(unit, _activeProfileId);
                    else
                        _weaponController.ApplyLoadoutForProfile(_activeProfileId);
                }
                else
                {
                    _weaponController.ClearWeapons();
                }
                BindHeroRenderersToStudioProbe(_heroInstance);
            }
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim != null)
            {
                anim.AutoSyncArcanaClassFromSession = false;
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                anim.SetFootPlantingEnabled(false);
                anim.ApplyProfile(
                    !string.IsNullOrEmpty(profileOrClassId) ? profileOrClassId : _activeProfileId,
                    combatStance: false,
                    preferredIdleClipOverride: customAvatarStageModel ? CustomAvatarStageRelaxedClip() : ShowcaseIdleClipFor(_activeProfileId));
                if (_weaponController != null)
                {
                    bool hasShield = ShowWeaponsOnStage
                        && !string.IsNullOrEmpty(_weaponController.ActiveLeftModelPath)
                        && _weaponController.ActiveLeftIsShield;
                    string motionPath = !string.IsNullOrEmpty(_weaponController.ActiveRightModelPath)
                        ? _weaponController.ActiveRightModelPath
                        : (!hasShield ? _weaponController.ActiveLeftModelPath : null);
                    anim.ApplyWeaponMotionStyle(
                        ShowWeaponsOnStage
                            ? WeaponMotionStyleCatalog.ResolveStyleForWeapon(motionPath, hasShield)
                            : WeaponMotionStyle.UnarmedOrFist,
                        refreshCurrentClip: false);
                }
                PlayStageIdleForCurrentModel(anim, 0.25f);
            }
            EvaluateHeroPoseForShowcase();
            FrameCameraOnHero();
            _reframePending = Application.isPlaying;
            RenderSingleFrame();
        }

        /// <summary>
        /// Avalia imediatamente o PlayableGraph + Animator + camada de pose/IK autorada (<see cref="CharacterIdlePersonalityDriver"/>)
        /// ANTES do enquadramento da câmera (em PlayMode e EditMode), garantindo pés, ombros e cabeça já na pose oficial de estúdio.
        /// </summary>
        private void EvaluateHeroPoseForShowcase()
        {
            if (_heroInstance == null) return;
            var anim = _heroInstance.GetComponent<HeroAnimationController>();
            var animator = _heroInstance.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.SetFootPlantingEnabled(false);
                anim.EvaluateImmediateForShowcase(0.02f);
            }
            else if (animator != null)
            {
                animator.Update(0.02f);
            }
            var idleDriver = _heroInstance != null ? _heroInstance.GetComponent<CharacterIdlePersonalityDriver>() : null;
            if (idleDriver != null && idleDriver.enabled)
                idleDriver.ApplyNow(0f);
            GroundHeroSolesToStageFloor(idleDriver);
        }

        /// <summary>
        /// Planta as solas reais do personagem exatamente sobre o plano Y=0 do palco (onde repousa a sombra de contato),
        /// evitando que avatares ou clips com pelve deslocada flutuem acima do disco do pedestal.
        /// </summary>
        private void GroundHeroSolesToStageFloor(CharacterIdlePersonalityDriver idleDriver)
        {
            if (_heroInstance == null || _stageRoot == null) return;
            if (idleDriver != null && idleDriver.Personality != null && idleDriver.Personality.LevitateMeters > 0.001f)
                return;

            Vector3 lp = _heroInstance.transform.localPosition;
            if (float.IsNaN(lp.y) || float.IsInfinity(lp.y) || Mathf.Abs(lp.y) > 1.5f)
            {
                lp.y = 0f;
                _heroInstance.transform.localPosition = lp;
            }

            if (!TryGetHumanoidSkeletonVerticalBounds(_heroInstance, _stageRoot.transform, out float skelMinY, out _, out _, out _))
                return;

            float targetFloorY = _modularAssembler != null ? _modularAssembler.ActiveSoleThickness : 0f;
            float deltaY = Mathf.Clamp(targetFloorY - skelMinY, -1.0f, 1.0f);
            if (Mathf.Abs(deltaY) > 0.002f)
            {
                lp = _heroInstance.transform.localPosition;
                lp.y += deltaY;
                _heroInstance.transform.localPosition = lp;
            }
        }

        /// <summary>
        /// Atualiza ao vivo a armadura modular 3D no pedestal giratório imediatamente após equipar ou desequipar
        /// no Inventário / Aba de Equipamentos (mantendo a vitrine desarmada quando ShowWeaponsOnStage == false).
        /// </summary>
        public void RefreshEquippedLoadout(CombatUnitState unit)
        {
            if (unit == null) return;
            if (_stageVisible && (_stageRoot == null || _renderTex == null))
                EnsureBuilt();
            if (_heroInstance == null) return;
            string desiredClassIdle = CharacterIdlePersonalityCatalog.ResolveUniqueClassIdleId(unit.ArcanaClassId);
            if (!string.IsNullOrEmpty(desiredClassIdle)
                && !string.Equals(_activeProfileId, desiredClassIdle, StringComparison.OrdinalIgnoreCase))
            {
                _activeProfileId = desiredClassIdle;
            }
            string sig = BuildLoadoutSignature(unit, _activeProfileId)
                         + "|" + unit.EquippedHeadpieceId + "|" + unit.EquippedArmorId + "|"
                         + unit.EquippedArmId + "|" + unit.EquippedForearmId + "|"
                         + unit.EquippedGlovesId + "|" + unit.EquippedLegShinKneeId + "|" + unit.EquippedFeetId;
            bool sameLoadout = string.Equals(_lastAppliedLoadoutSignature, sig, StringComparison.Ordinal);

            if (!sameLoadout)
            {
                if (_weaponController == null)
                {
                    _weaponController = _heroInstance.GetComponent<CharacterWeaponAttachmentController>()
                                        ?? _heroInstance.AddComponent<CharacterWeaponAttachmentController>();
                }
                if (_modularAssembler == null)
                {
                    _modularAssembler = _heroInstance.GetComponent<ModularAvatarEquipmentAssembler>()
                                        ?? _heroInstance.AddComponent<ModularAvatarEquipmentAssembler>();
                }

                // Aplica armadura modular primeiro para já propagar gloveOuterRadiusOffset ao escudo se ShowWeaponsOnStage estiver ativo
                _modularAssembler.ApplyLoadout(unit, ResolveGenderForUnit(unit, _activeProfileId));

                if (ShowWeaponsOnStage)
                    _weaponController.ApplyLoadoutForUnit(unit, _activeProfileId);
                else
                    _weaponController.ClearWeapons();

                BindHeroRenderersToStudioProbe(_heroInstance);
                Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
                _lastAppliedLoadoutSignature = sig;
            }

            var anim = _heroInstance.GetComponent<HeroAnimationController>();
            if (anim != null)
            {
                anim.AutoSyncArcanaClassFromSession = false;
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                if (!sameLoadout && _weaponController != null)
                {
                    bool hasShield = ShowWeaponsOnStage
                        && !string.IsNullOrEmpty(_weaponController.ActiveLeftModelPath)
                        && _weaponController.ActiveLeftIsShield;
                    string motionPath = !string.IsNullOrEmpty(_weaponController.ActiveRightModelPath)
                        ? _weaponController.ActiveRightModelPath
                        : (!hasShield ? _weaponController.ActiveLeftModelPath : null);
                    anim.ApplyWeaponMotionStyle(
                        ShowWeaponsOnStage
                            ? WeaponMotionStyleCatalog.ResolveStyleForWeapon(motionPath, hasShield)
                            : WeaponMotionStyle.UnarmedOrFist,
                        refreshCurrentClip: false);
                }
                string expectedStageIdle = IsCustomAvatarStageModel ? CustomAvatarStageRelaxedClip() : ShowcaseIdleClipFor(_activeProfileId);
                if (anim.CurrentState == HeroMotionState.IdleOrStop &&
                    !string.Equals(anim.ActiveClipResourceName, expectedStageIdle, StringComparison.OrdinalIgnoreCase))
                {
                    PlayStageIdleForCurrentModel(anim, 0.1f);
                }
            }

            if (!sameLoadout)
            {
                EvaluateHeroPoseForShowcase();
                FrameCameraOnHero();
                if (!Application.isPlaying || !_stageVisible)
                    RenderSingleFrame();
            }
        }

        /// <summary>True quando o modelo do palco é um corpo de Avatar Customizado (Avatar_M01..M07 / Avatar_F01..F07).</summary>
        private bool IsCustomAvatarStageModel =>
            !string.IsNullOrEmpty(_activeModelResourcePath)
            && _activeModelResourcePath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Idle relaxado do gênero para o corpo customizado do palco (braços retos para baixo).</summary>
        private string CustomAvatarStageRelaxedClip()
        {
            bool female = _activeModelResourcePath.IndexOf("Avatar_F", StringComparison.OrdinalIgnoreCase) >= 0;
            return female ? CharacterIdlePersonalityCatalog.IdleParadoFeminino : CharacterIdlePersonalityCatalog.UnarmedIdle;
        }

        /// <summary>
        /// Palco 3D (Equipamento / Ficha / Inspeção / Criação): corpo customizado fica no idle relaxado do gênero,
        /// nunca na postura autorada da classe (ex.: Idle_Authored_sucateiro com o braço direito dobrado).
        /// </summary>
        private void PlayCustomAvatarRelaxedStageIdle(HeroAnimationController anim, float initialPoseSeconds)
        {
            anim.AutoSyncArcanaClassFromSession = false;
            anim.BypassStanceYawCorrection = true;
            var driver = _heroInstance != null ? _heroInstance.GetComponent<CharacterIdlePersonalityDriver>() : null;
            if (driver != null) driver.enabled = false;
            anim.PlayMenuShowcaseIdle(CustomAvatarStageRelaxedClip(), initialPoseSeconds);
        }

        /// <summary>Idle do palco: corpo customizado = relaxado do gênero; demais personagens = postura do perfil.</summary>
        private void PlayStageIdleForCurrentModel(HeroAnimationController anim, float initialPoseSeconds)
        {
            if (IsCustomAvatarStageModel)
                PlayCustomAvatarRelaxedStageIdle(anim, initialPoseSeconds);
            else
                PlayShowcaseIdle(anim, initialPoseSeconds);
        }

        /// <summary>Fallback heroico limpo do palco (evita Idle_Parado_Masculino que estica os braços para frente/lados no frame 173).</summary>
        private static string ResolveCleanShowcaseFallbackClip(string profileOrClassId) =>
            CharacterIdlePersonalityCatalog.IsFemaleCharacterId(profileOrClassId)
                ? CharacterIdlePersonalityCatalog.IdleParadoFeminino
                : CharacterIdlePersonalityCatalog.UnarmedIdle;

        /// <summary>Clip do idle do palco para o personagem: postura da classe/personalidade ou idle heroico limpo com braços relaxados.</summary>
        public static string ShowcaseIdleClipFor(string profileOrClassId)
        {
            string clip = CharacterIdlePersonalityCatalog.GetIdleClip(profileOrClassId);
            if (string.IsNullOrEmpty(clip)
                || string.Equals(clip, CharacterIdlePersonalityCatalog.IdleParadoMasculino, StringComparison.OrdinalIgnoreCase))
            {
                return ResolveCleanShowcaseFallbackClip(profileOrClassId);
            }
            return clip;
        }

        /// <summary>Idle heroico limpo do personagem no pedestal (braços relaxados, nunca esticados à frente como zumbi).</summary>
        private void PlayShowcaseIdle(HeroAnimationController anim, float initialPoseSeconds)
        {
            anim.AutoSyncArcanaClassFromSession = false;
            anim.BypassStanceYawCorrection = true;
            if (!anim.PlayPersonalityIdle(_activeProfileId, initialPoseSeconds, fullLayer: true))
                anim.PlayMenuShowcaseIdle(ResolveCleanShowcaseFallbackClip(_activeProfileId), initialPoseSeconds);
        }

        private static string BuildLoadoutSignature(CombatUnitState unit, string profileId)
        {
            if (unit == null) return profileId ?? string.Empty;
            return $"{profileId}|{unit.ArcanaClassId}|{unit.UnitId}|{unit.EquippedWeaponId}|{unit.EquippedShieldOrOffhandId}";
        }

        public int PreviewWeaponComboSwing()
        {
            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim == null) return 0;
            int step = anim.TriggerWeaponComboAttack();
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
            return step;
        }

        public void SpawnOrRefreshHeroModel(string characterResourcePath, string weaponResourcePath)
        {
            EnsureBuilt();
            if (!string.IsNullOrWhiteSpace(characterResourcePath))
            {
                string fileName = System.IO.Path.GetFileNameWithoutExtension(characterResourcePath);
                string resolved = CharacterIdlePersonalityCatalog.ResolveId(fileName);
                _activeProfileId = !string.IsNullOrWhiteSpace(resolved) ? resolved : fileName;
            }
            SpawnHeroInstanceInternal(characterResourcePath);
            AttachWeaponToRightHand(weaponResourcePath);
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim != null)
            {
                anim.AutoSyncArcanaClassFromSession = false;
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                PlayStageIdleForCurrentModel(anim, 0.25f);
            }
            EvaluateHeroPoseForShowcase();
            FrameCameraOnHero();
            _reframePending = Application.isPlaying;
            RenderSingleFrame();
        }

        private void SpawnHeroInstanceInternal(string characterResourcePath)
        {
            // Desativa e desvincula IMEDIATAMENTE o modelo anterior antes do Destroy (que em PlayMode só ocorre no fim do frame),
            // evitando que o herói principal (Kael) continue sendo renderizado sobre o modelo 3D da Classe no RenderSingleFrame()!
            if (_heroInstance != null)
            {
                _heroInstance.SetActive(false);
                _heroInstance.transform.SetParent(null, false);
                SafeDestroy(_heroInstance);
                _heroInstance = null;
            }
            if (_stageRoot != null)
            {
                for (int i = _stageRoot.transform.childCount - 1; i >= 0; i--)
                {
                    var child = _stageRoot.transform.GetChild(i);
                    if (child != null && (child.name == "StageHero3D" || child.name == "StageHeroFallback"))
                    {
                        child.gameObject.SetActive(false);
                        child.SetParent(null, false);
                        SafeDestroy(child.gameObject);
                    }
                }
            }
            _weaponController = null;
            _lastAppliedLoadoutSignature = null;

            var prefab = Resources.Load<GameObject>(characterResourcePath)
                         ?? Resources.Load<GameObject>("Models/" + characterResourcePath)
                         ?? Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");

            _activeModelResourcePath = characterResourcePath ?? string.Empty;

            if (prefab != null)
            {
                _heroInstance = Instantiate(prefab, _stageRoot.transform);
                _heroInstance.name = "StageHero3D";
                _heroInstance.transform.localPosition = Vector3.zero;
                _heroInstance.transform.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
                foreach (var col in _heroInstance.GetComponentsInChildren<Collider>(true))
                    SafeDestroy(col);
                foreach (var rb in _heroInstance.GetComponentsInChildren<Rigidbody>(true))
                    SafeDestroy(rb);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_heroInstance, characterResourcePath);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(_heroInstance);
                BindHeroRenderersToStudioProbe(_heroInstance);
            }
            else
            {
                // Fallback seguro caso executado em teste sem FBX carregado
                _heroInstance = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                _heroInstance.name = "StageHeroFallback";
                var col = _heroInstance.GetComponent<Collider>();
                if (col != null) SafeDestroy(col);
                _heroInstance.transform.SetParent(_stageRoot.transform, false);
                _heroInstance.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            }

            _weaponController = _heroInstance.GetComponent<CharacterWeaponAttachmentController>()
                                ?? _heroInstance.AddComponent<CharacterWeaponAttachmentController>();
            _modularAssembler = _heroInstance.GetComponent<ModularAvatarEquipmentAssembler>()
                                ?? _heroInstance.AddComponent<ModularAvatarEquipmentAssembler>();
            _modularAssembler.SourceModelResourcePath = _activeModelResourcePath;
            _modularAssembler.IndexSkeletonIfNeeded(force: true);
            var anim = _heroInstance.GetComponent<HeroAnimationController>();
            if (anim == null && _heroInstance.GetComponentInChildren<Animator>() != null)
                anim = _heroInstance.AddComponent<HeroAnimationController>();
            if (anim != null)
            {
                anim.AutoSyncArcanaClassFromSession = false;
                anim.UseUnscaledTime = true;
                anim.SetFootPlantingEnabled(false);
            }
        }

        private static AvatarGenderArchetype ResolveGenderForUnit(CombatUnitState unit, string profileId)
        {
            if (unit != null && !string.IsNullOrEmpty(unit.BodyPresetId))
                return unit.BodyPresetId.StartsWith("F", StringComparison.OrdinalIgnoreCase)
                    ? AvatarGenderArchetype.Female
                    : AvatarGenderArchetype.Male;
            if (!string.IsNullOrEmpty(profileId))
            {
                string low = profileId.ToLowerInvariant();
                if (low.Contains("female") || low.Contains("princess") || low.Contains("aelira") || low.StartsWith("f0"))
                    return AvatarGenderArchetype.Female;
            }
            return AvatarGenderArchetype.Male;
        }

        /// <summary>
        /// Exibe o Avatar Customizado (14 corpos M01..F07) na Tela de Criação com a Classe G1 selecionada,
        /// simulando ao vivo Traje Base (#1A1D24), Armadura G1 ou Preview G5, sempre DESARMADO (ShowWeaponsOnStage=false + ClearWeapons),
        /// aplicando a postura idle única da classe selecionada (com fallback no idle natural do corpo).
        /// </summary>
        public void SpawnCustomAvatarPreview(AvatarCustomizationData data, AvatarPreviewAttireMode attireMode)
        {
            if (data == null) return;
            EnsureBuilt();

            string classId = AvatarCustomizationData.NormalizeStarterClassId(data.ArcanaClassId);
            var classSpec = AvatarPresetCatalog.GetStarterClass(classId);

            // Resolve modelo do corpo base (Avatar_M01..F07) com fallback limpo para o modelo existente da classe/herói
            string modelPath = data.BodyModelResourcePath;
            bool usingCustomAvatarBody = Resources.Load<GameObject>(modelPath) != null;
            if (!usingCustomAvatarBody)
            {
                if (attireMode == AvatarPreviewAttireMode.MasterG5Preview && !string.IsNullOrEmpty(classSpec.PreviewG5ClassModelId))
                    modelPath = ResolveClassShowcaseResourcePath(classSpec.PreviewG5ClassModelId, data.IsFemale);
                else if (attireMode == AvatarPreviewAttireMode.StarterG1Armor)
                    modelPath = ResolveClassShowcaseResourcePath(classId, data.IsFemale);
                else
                    modelPath = data.IsFemale ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base";
            }

            // Tela de Criação de Personagem: o avatar (M01..M07 / F01..F07) fica SEMPRE no idle natural relaxado
            // por gênero, com os dois braços soltos ao lado do corpo. A postura autorada da classe (ex.:
            // Idle_Authored_sucateiro, com o braço direito dobrado e a mão no quadril) NÃO é usada aqui —
            // ela continua valendo para o personagem em jogo e nos demais palcos.
            string avatarIdleId = CharacterIdlePersonalityCatalog.ResolveId(data.BodyPresetId);
            _activeProfileId = !string.IsNullOrEmpty(avatarIdleId) ? avatarIdleId : classId;
            string creationIdleClip = data.IsFemale
                ? CharacterIdlePersonalityCatalog.IdleParadoFeminino
                : CharacterIdlePersonalityCatalog.UnarmedIdle;
            SpawnHeroInstanceInternal(modelPath);

            // Regra inviolável de vitrine: sempre desarmada (ShowWeaponsOnStage = false + ClearWeapons)
            ShowWeaponsOnStage = false;
            _weaponController?.ClearWeapons();

            _modularAssembler?.ApplyPreviewAttire(classId, data.GenderArchetype, attireMode);
            BindHeroRenderersToStudioProbe(_heroInstance);
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);

            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim != null)
            {
                anim.AutoSyncArcanaClassFromSession = false;
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                anim.SetFootPlantingEnabled(false);
                anim.ApplyProfile(
                    classId,
                    combatStance: false,
                    preferredIdleClipOverride: creationIdleClip);
                anim.ApplyWeaponMotionStyle(WeaponMotionStyle.UnarmedOrFist, refreshCurrentClip: false);
                // Sem PlayPersonalityIdle: nenhum driver de personalidade/classe reescreve a pose do avatar na criação.
                var creationIdleDriver = _heroInstance.GetComponent<CharacterIdlePersonalityDriver>();
                if (creationIdleDriver != null) creationIdleDriver.enabled = false;
                anim.PlayMenuShowcaseIdle(creationIdleClip, 0.25f);
            }

            EvaluateHeroPoseForShowcase();
            FrameCameraOnHero();
            _reframePending = Application.isPlaying;
            RenderSingleFrame();
        }

        private static string ResolveClassShowcaseResourcePath(string classId, bool isFemale)
        {
            if (string.Equals(classId, "sucateiro", StringComparison.OrdinalIgnoreCase))
                return "Models/Characters/Classes/Class_00_Sucateiro";
            if (string.Equals(classId, "bio_alquimista", StringComparison.OrdinalIgnoreCase))
                return "Models/Characters/Classes/Class_01_BioAlquimista";
            if (string.Equals(classId, "vanguarda", StringComparison.OrdinalIgnoreCase))
                return "Models/Characters/Classes/Class_04_Vanguarda";
            if (string.Equals(classId, "nucleo_primordial", StringComparison.OrdinalIgnoreCase))
                return "Models/Characters/Classes/Class_21_NucleoPrimordial";
            return isFemale ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base";
        }

        public void SetYawAbsolute(float yawDegrees)
        {
            _yawDegrees = Mathf.Repeat(yawDegrees + 180f, 360f) - 180f;
            if (_heroInstance != null)
                _heroInstance.transform.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        /// <summary>Alterna suavemente entre enquadramento Corpo Inteiro (1.0) e Close no Rosto (0.42).</summary>
        public void SetFocusBodyOrFace(bool focusFace)
        {
            _targetZoomFactor = focusFace ? 0.42f : DefaultZoomFactor;
            if (!Application.isPlaying)
            {
                _zoomFactor = _targetZoomFactor;
                ApplyStageCameraOrbit();
                RenderSingleFrame();
            }
        }

        public void AttachWeaponToRightHand(string weaponResourcePath, string offHandResourcePath = null, bool isOffhandShield = false)
        {
            if (_heroInstance == null) return;
            if (_weaponController == null)
            {
                _weaponController = _heroInstance.GetComponent<CharacterWeaponAttachmentController>()
                                    ?? _heroInstance.AddComponent<CharacterWeaponAttachmentController>();
            }
            _weaponController.AttachWeapons(weaponResourcePath, offHandResourcePath, isOffhandShield);
            BindHeroRenderersToStudioProbe(_heroInstance);
        }

        public void RotateCharacter(float deltaDegrees)
        {
            OrbitCamera(deltaDegrees, 0f);
        }

        /// <summary>Órbita livre 2D no palco 3D do menu (yaw 360° + pitch vertical suave em qualquer direção).</summary>
        public void OrbitCamera(float deltaYawDegrees, float deltaPitchDegrees)
        {
            _yawDegrees = (_yawDegrees + deltaYawDegrees) % 360f;
            if (Mathf.Abs(deltaPitchDegrees) > 0.0001f)
                _orbitPitchDegrees = Mathf.Clamp(_orbitPitchDegrees + deltaPitchDegrees, -24f, 34f);

            if (_heroInstance != null)
                _heroInstance.transform.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
            if (_stageCam != null && Mathf.Abs(deltaPitchDegrees) > 0.0001f)
                ApplyStageCameraOrbit();
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        /// <summary>
        /// Zoom suave com a rodinha do mouse sobre o palco 3D (wheelDeltaY &lt; 0 = aproximar, wheelDeltaY &gt; 0 = afastar).
        /// Ao aproximar, eleva suavemente o foco da câmera para o tronco/rosto do personagem.
        /// </summary>
        public void ZoomCamera(float wheelDeltaY)
        {
            if (float.IsNaN(wheelDeltaY) || float.IsInfinity(wheelDeltaY) || Mathf.Abs(wheelDeltaY) < 0.0001f)
                return;
            float steps = Mathf.Sign(wheelDeltaY) * Mathf.Clamp(Mathf.Abs(wheelDeltaY) / 3f, 0.35f, 2.5f);
            _targetZoomFactor = Mathf.Clamp(_targetZoomFactor * Mathf.Pow(1.10f, steps), MinZoomFactor, _zoomOutLimit);
            if (!Application.isPlaying || !_stageVisible)
            {
                _zoomFactor = _targetZoomFactor;
                ApplyStageCameraOrbit();
                RenderSingleFrame();
            }
        }

        /// <summary>Restaura a orientação frontal oficial (yaw 3/4 + pitch reto 0° + zoom 1×).</summary>
        public void ResetCameraOrbit()
        {
            _yawDegrees = DefaultYawDegrees;
            _orbitPitchDegrees = 0f;
            _zoomFactor = DefaultZoomFactor;
            _targetZoomFactor = DefaultZoomFactor;
            if (_heroInstance != null)
                _heroInstance.transform.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
            ApplyStageCameraOrbit();
            if (!Application.isPlaying || !_stageVisible)
                RenderSingleFrame();
        }

        private void BindHeroRenderersToStudioProbe(GameObject root)
        {
            if (root == null || _stageRoot == null) return;
            Transform anchor = _studioProbe != null ? _studioProbe.transform : _stageRoot.transform;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
                r.probeAnchor = anchor;
            }
        }

        private bool IsOwnStageLight(Light l)
        {
            return l == _keyLight || l == _rimLight || l == _fillLight || l == _faceBeautyLight || l == _pedestalBounceLight;
        }

        /// <summary>
        /// Isola a iluminação da câmera do palco: desliga temporariamente luzes direcionais externas da cena
        /// (ex.: sol em contraluz de PlanetDiscover.unity) e liga o rig de estúdio de 5 pontos para que
        /// StageKeyLight seja sempre a MainLight frontal da URP.
        /// </summary>
        private bool BeginStageLights()
        {
            if (_stageLightsActive) return false;
            _stageLightsActive = true;
            _savedFogEnabled = RenderSettings.fog;
            RenderSettings.fog = false;
            _suppressedSceneLights.Clear();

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
            if (_faceBeautyLight != null) _faceBeautyLight.enabled = true;
            if (_pedestalBounceLight != null) _pedestalBounceLight.enabled = true;
            Ui3DStageIsolation.SetLayerRecursive(_stageRoot);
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
            if (_faceBeautyLight != null) _faceBeautyLight.enabled = false;
            if (_pedestalBounceLight != null) _pedestalBounceLight.enabled = false;

            for (int i = 0; i < _suppressedSceneLights.Count; i++)
            {
                var l = _suppressedSceneLights[i];
                if (l != null) l.enabled = true;
            }
            _suppressedSceneLights.Clear();
        }

        public void RenderSingleFrame()
        {
            if (_deferRender) { _renderPending = true; return; }
            // t564u: com o loading na tela o RT não aparece — o 1º render do palco (SSAO/Copy Color) fica para depois
            // que o overlay fechar (Update), fora dos frames do vídeo.
            if (DeferRenderUnderLoading && Application.isPlaying && MapTransitionLoadingController.OverlayVisible) { _renderPending = true; return; }
            if (_stageVisible && (_stageRoot == null || _renderTex == null))
                EnsureBuilt();
            if (_stageCam == null || _renderTex == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            bool ownedLights = BeginStageLights();
            // Render manual (edit mode/batch ou logo após trocar de herói): garante a camada do idle único aplicada (idempotente).
            var idleDriver = _heroInstance != null ? _heroInstance.GetComponent<CharacterIdlePersonalityDriver>() : null;
            if (idleDriver != null && idleDriver.enabled) idleDriver.ApplyNow(0f);
            try { _stageCam.Render(); }
            finally
            {
                if (ownedLights) EndStageLights();
            }
        }

        // A URP chama beginCameraRendering antes do culling: as luzes de estúdio valem só para a câmera do palco.
        private void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
                BeginStageLights();
            else
                Ui3DStageIsolation.ExcludeStageLayerFromWorldCamera(cam, _stageCam);
        }

        private void OnEndCameraRendering(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
                EndStageLights();
        }

        public float YawDegrees => _yawDegrees;
        public float OrbitPitchDegrees => _orbitPitchDegrees;
        public float ZoomFactor => _zoomFactor;
        public float TargetZoomFactor => _targetZoomFactor;
        public string ActiveProfileId => _activeProfileId;
        public Camera StageCamera => _stageCam;

        private static bool IsFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
            !float.IsNaN(v.y) && !float.IsInfinity(v.y) &&
            !float.IsNaN(v.z) && !float.IsInfinity(v.z);

        /// <summary>
        /// Enquadra a câmera no herói pelos bounds reais do corpo (SkinnedMeshRenderer): pés no centro do
        /// disco do pedestal (<see cref="ActiveFeetViewportFromTop"/>) e cabeça perto do topo, centrado em X,
        /// garantindo folga horizontal para ombreiras/capas largas (ex.: Valerius Korr) e travas anti-clipping
        /// para que a câmera NUNCA entre dentro da malha ou derive para o infinito.
        /// </summary>
        public void FrameCameraOnHero()
        {
            if (_stageCam == null || _heroInstance == null || _stageRoot == null) return;
            if (!TryGetBodyBounds(_heroInstance, _stageRoot.transform, out Vector3 min, out Vector3 max)
                || !IsFinite(min) || !IsFinite(max))
            {
                min = new Vector3(-0.38f, 0f, -0.25f);
                max = new Vector3(0.38f, 1.80f, 0.25f);
            }

            float height = Mathf.Clamp(max.y - min.y, 0.85f, 2.75f);
            float t = Mathf.Tan(0.5f * StageFieldOfView * Mathf.Deg2Rad);
            float feetV = _feetViewportOverride;
            float headV = _headViewportOverride;
            float span = Mathf.Clamp01(feetV - headV);
            // Câmera reta (sem pitch): v = 0.5 - (y - camY) / (2 d t)
            float dVert = height / (2f * t * Mathf.Max(0.15f, span));
            float aspect = (_renderTex != null && _renderTex.height > 0)
                ? ((float)_renderTex.width / _renderTex.height)
                : ((float)StageTextureWidth / StageTextureHeight);
            float bodyWidth = Mathf.Clamp(max.x - min.x, 0.35f, 1.55f);
            float dHoriz = bodyWidth / (2f * t * aspect * 0.86f);
            float d = Mathf.Clamp(Mathf.Max(dVert, dHoriz), 1.90f, 7.20f);
            float safeMinY = Mathf.Clamp(min.y, -0.50f, 0.50f);
            float camY = safeMinY + (feetV - 0.5f) * 2f * d * t;
            float camX = Mathf.Clamp(0.5f * (min.x + max.x), -0.60f, 0.60f);
            float frontZ = Mathf.Clamp(max.z, 0f, 0.55f);
            _framedPivotLocal = new Vector3(camX, camY, frontZ * 0.5f);
            _framedDistance = d;
            _framedHeroMinY = safeMinY;
            _framedHeroMaxY = safeMinY + height;
            _framedCamYOffset = 0f;
            ApplyStageCameraOrbit();
        }

        private void ComputeOrbitPivotAndDistance(float zoomFactor, out Vector3 pivot, out float dist)
        {
            float maxZoom = Mathf.Max(DefaultZoomFactor, _zoomOutLimit);
            float zoom = Mathf.Clamp(zoomFactor, MinZoomFactor, maxZoom);
            dist = Mathf.Max(0.45f, _framedDistance * zoom);
            pivot = _framedPivotLocal;
            if (zoom < DefaultZoomFactor)
            {
                // Ao aproximar (zoom < 1), eleva suavemente o foco vertical para busto/rosto em vez da cintura
                float closeT = Mathf.Clamp01((DefaultZoomFactor - zoom) / (DefaultZoomFactor - MinZoomFactor));
                float upperBodyY = Mathf.Lerp(_framedHeroMinY, _framedHeroMaxY, 0.72f);
                pivot.y = Mathf.Lerp(_framedPivotLocal.y, upperBodyY, closeT * 0.85f);
            }
            else if (zoom > DefaultZoomFactor && maxZoom > DefaultZoomFactor + 0.001f)
            {
                // Ao afastar (zoom > 1), centraliza suavemente o corpo inteiro no santuário mantendo pés e cabeça intactos
                float outT = Mathf.Clamp01((zoom - DefaultZoomFactor) / (maxZoom - DefaultZoomFactor));
                float bodyCenterY = Mathf.Lerp(_framedHeroMinY, _framedHeroMaxY, 0.50f);
                pivot.y = Mathf.Lerp(_framedPivotLocal.y, bodyCenterY, outT * 0.16f);
            }
        }

        private void ApplyStageCameraOrbit()
        {
            if (_stageCam == null) return;
            ComputeOrbitPivotAndDistance(_zoomFactor, out Vector3 pivot, out float dist);

            if (Mathf.Abs(_orbitPitchDegrees) < 0.01f)
            {
                _stageCam.transform.localPosition = new Vector3(pivot.x, pivot.y, pivot.z + dist);
                _stageCam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            else
            {
                Quaternion rot = Quaternion.Euler(_orbitPitchDegrees, 180f, 0f);
                _stageCam.transform.localPosition = pivot - (rot * Vector3.forward) * dist;
                _stageCam.transform.localRotation = rot;
            }
            _stageCam.nearClipPlane = 0.05f;
            _stageCam.farClipPlane = dist + 8f;
            if (_faceBeautyLight != null)
            {
                float zoomFaceT = Mathf.Clamp01((0.65f - _zoomFactor) / (0.65f - MinZoomFactor));
                float smoothFaceT = zoomFaceT * zoomFaceT * (3f - 2f * zoomFaceT);
                _faceBeautyLight.intensity = Mathf.Lerp(BaseFaceBeautyIntensity, ZoomedFaceBeautyIntensity, smoothFaceT);
            }
        }

        /// <summary>
        /// Limite de afastamento do zoom (padrão <see cref="MaxZoomFactor"/>). Telas com cenário 2D atrás do
        /// RenderTexture (ex.: Criação de Avatar) travam em <see cref="DefaultZoomFactor"/> para que o cenário
        /// acompanhe a câmera sem nunca revelar bordas.
        /// </summary>
        public void SetZoomOutLimit(float maxZoomFactor)
        {
            _zoomOutLimit = Mathf.Clamp(maxZoomFactor, DefaultZoomFactor, MaxZoomFactor);
            if (_targetZoomFactor > _zoomOutLimit) _targetZoomFactor = _zoomOutLimit;
            if (_zoomFactor > _zoomOutLimit)
            {
                _zoomFactor = _zoomOutLimit;
                ApplyStageCameraOrbit();
            }
        }

        public float ZoomOutLimit => _zoomOutLimit;

        /// <summary>
        /// Transformação 2D equivalente ao dolly da câmera no plano dos pés do herói (z = 0), relativa ao
        /// enquadramento padrão (zoom 1×). Aplicada ao cenário de fundo, faz o zoom "voar a câmera" pelo palco
        /// inteiro (pedestal, anel e observatório crescem junto) em vez de o personagem voar sozinho para a tela.
        /// <paramref name="scale"/>: ampliação em torno do centro do viewport; <paramref name="offsetViewportY"/>:
        /// deslocamento vertical em frações da altura do viewport (positivo = para baixo).
        /// </summary>
        public bool TryGetEnvironmentZoomTransform(out float scale, out float offsetViewportY)
        {
            scale = 1f;
            offsetViewportY = 0f;
            if (_stageCam == null) return false;

            ComputeOrbitPivotAndDistance(DefaultZoomFactor, out Vector3 pivot0, out float dist0);
            ComputeOrbitPivotAndDistance(_zoomFactor, out Vector3 pivot, out float dist);
            float planeDist0 = Mathf.Max(0.2f, pivot0.z + dist0);
            float planeDist = Mathf.Max(0.2f, pivot.z + dist);
            float t = Mathf.Tan(0.5f * StageFieldOfView * Mathf.Deg2Rad);
            if (t <= 0.0001f) return false;

            // v = 0.5 - (y - camY) / (2 D t)  =>  v' = 0.5 + s (v0 - 0.5) + (camY' - camY0) / (2 D' t)
            scale = planeDist0 / planeDist;
            offsetViewportY = (pivot.y - pivot0.y) / (2f * planeDist * t);
            if (float.IsNaN(scale) || float.IsInfinity(scale) || float.IsNaN(offsetViewportY) || float.IsInfinity(offsetViewportY))
            {
                scale = 1f;
                offsetViewportY = 0f;
                return false;
            }
            return true;
        }

        /// <summary>Expõe os bounds reais do corpo do herói no espaço do palco (usado pelo enquadramento e testes EditMode).</summary>
        public bool TryGetHeroBodyBounds(out Vector3 min, out Vector3 max)
        {
            min = Vector3.zero;
            max = Vector3.zero;
            if (_heroInstance == null || _stageRoot == null) return false;
            return TryGetBodyBounds(_heroInstance, _stageRoot.transform, out min, out max);
        }

        private static bool IsBodyRenderer(Renderer r)
        {
            if (r == null || !r.enabled) return false;
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
            for (Transform cur = r.transform; cur != null; cur = cur.parent)
            {
                string n = cur.name ?? string.Empty;
                if (string.Equals(n, ModularAvatarEquipmentAssembler.EquippedMeshesRootName, StringComparison.Ordinal) ||
                    n.StartsWith("ModularSocket_", StringComparison.Ordinal) ||
                    n.StartsWith("EquippedWeapon_", StringComparison.Ordinal) ||
                    n.StartsWith("EquippedShield_", StringComparison.Ordinal) ||
                    n.StartsWith("EquippedBow_", StringComparison.Ordinal) ||
                    n.IndexOf("WeaponBladeAura", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("WeaponCombatHiltAura", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("SwingTrail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("SwingEchoRibbon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("StageContactShadowDisc", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
                if (string.Equals(n, "StageHero3D", StringComparison.Ordinal) || string.Equals(n, "StageHeroFallback", StringComparison.Ordinal))
                    break;
            }
            return true;
        }

        internal static bool TryGetHumanoidSkeletonVerticalBounds(GameObject hero, Transform space, out float minY, out float maxY, out float centerX, out float maxZ)
        {
            minY = 0f; maxY = 0f; centerX = 0f; maxZ = 0f;
            var animator = hero != null ? hero.GetComponentInChildren<Animator>(true) : null;
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
                return false;

            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var lFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            var lToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            var rToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
            if (head == null || (lFoot == null && rFoot == null))
                return false;

            float low = float.PositiveInfinity;
            void SampleFoot(Transform t, float soleMargin)
            {
                if (t == null) return;
                float y = space.InverseTransformPoint(t.position).y - soleMargin;
                if (y < low) low = y;
            }
            SampleFoot(lToes, 0.025f);
            SampleFoot(rToes, 0.025f);
            SampleFoot(lFoot, 0.085f);
            SampleFoot(rFoot, 0.085f);

            Vector3 headLocal = space.InverseTransformPoint(head.position);
            Vector3 hipsLocal = hips != null ? space.InverseTransformPoint(hips.position) : headLocal;
            minY = low;
            maxY = headLocal.y + 0.22f; // coroa do crânio / elmo acima do osso Head
            centerX = 0.5f * (headLocal.x + hipsLocal.x);
            maxZ = Mathf.Max(headLocal.z, hipsLocal.z) + 0.25f;
            return (maxY - minY) > 0.6f;
        }

        private static bool TryGetBodyBounds(GameObject hero, Transform space, out Vector3 min, out Vector3 max)
        {
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            bool any = false;
            void Add(Vector3 world)
            {
                var local = space.InverseTransformPoint(world);
                if (!any) { lo = local; hi = local; any = true; }
                else { lo = Vector3.Min(lo, local); hi = Vector3.Max(hi, local); }
            }

            // Vértices reais do corpo na pose atual (os bounds do SkinnedMeshRenderer são folgados e
            // deixariam os pés flutuando acima do disco).
            // IMPORTANTE: BakeMesh(baked, true) grava vértices no espaço local do SkinnedMeshRenderer já
            // ajustados para sua escala — portanto a transformação para mundo PRECISA usar localToWorldMatrix
            // (e não tr.position + tr.rotation * v, que ignora lossyScale = 100 em FBXs como Legendary_02_ValeriusKorr!).
            var skinned = hero.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var baked = new Mesh();
            try
            {
                foreach (var smr in skinned)
                {
                    if (!IsBodyRenderer(smr) || smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                    baked.Clear();
                    smr.BakeMesh(baked, true);
                    var verts = baked.vertices;
                    int stride = Mathf.Max(1, verts.Length / 4000);
                    Matrix4x4 l2w = smr.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i += stride)
                        Add(l2w.MultiplyPoint3x4(verts[i]));
                }
            }
            finally
            {
                if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
            }

            // Guarda de sanidade: se BakeMesh falhar (ou for pulado por isReadable:0 nos 14 avatares) ou divergir do
            // esqueleto Humanoid real, ancora o piso diretamente na sola anatômica (skelMinY) para que bounds folgados
            // ou caixas anti-culling 3x3x3 de armaduras modulares NUNCA façam os pés flutuarem acima do pedestal.
            bool hasSkel = TryGetHumanoidSkeletonVerticalBounds(hero, space, out float skelMinY, out float skelMaxY, out float skelCenterX, out float skelMaxZ);
            float bakedH = any ? (hi.y - lo.y) : 0f;
            float skelH = hasSkel ? (skelMaxY - skelMinY) : 0f;
            bool bakedAnomalous = !any || (hasSkel && skelH > 0.6f && (bakedH < skelH * 0.45f || bakedH > skelH * 2.6f));

            if (bakedAnomalous)
            {
                lo = Vector3.zero; hi = Vector3.zero; any = false;
                foreach (var r in hero.GetComponentsInChildren<Renderer>(true))
                {
                    if (!IsBodyRenderer(r)) continue;
                    var b = r.bounds;
                    if (b.size.sqrMagnitude < 1e-6f) continue;
                    Add(b.min);
                    Add(b.max);
                }

                float fallbackH = any ? (hi.y - lo.y) : 0f;
                if (hasSkel)
                {
                    if (!any || fallbackH < skelH * 0.45f || fallbackH > skelH * 1.45f)
                    {
                        lo = new Vector3(skelCenterX - 0.36f, skelMinY, -0.25f);
                        hi = new Vector3(skelCenterX + 0.36f, skelMaxY, skelMaxZ);
                        any = true;
                    }
                    else
                    {
                        // Mesmo quando r.bounds tem altura plausível, fixa a sola no pé real (skelMinY) e limita
                        // largura/topo inflados de SkinnedMeshRenderer com isReadable:0.
                        lo.y = skelMinY;
                        hi.y = Mathf.Clamp(hi.y, skelMaxY, skelMaxY + 0.24f);
                        float halfW = Mathf.Clamp(0.5f * (hi.x - lo.x), 0.34f, 0.68f);
                        lo.x = skelCenterX - halfW;
                        hi.x = skelCenterX + halfW;
                    }
                }
            }

            min = lo; max = hi;
            return any;
        }

        private void OnDestroy()
        {
            EndStageLights();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            if (_stageRoot != null) SafeDestroy(_stageRoot);
            if (_contactShadowMat != null)
            {
                SafeDestroy(_contactShadowMat);
                _contactShadowMat = null;
            }
            if (_contactShadowTex != null)
            {
                SafeDestroy(_contactShadowTex);
                _contactShadowTex = null;
            }
            if (_studioCubemap != null)
            {
                SafeDestroy(_studioCubemap);
                _studioCubemap = null;
            }
            if (_renderTex != null)
            {
                _renderTex.Release();
                SafeDestroy(_renderTex);
            }
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
