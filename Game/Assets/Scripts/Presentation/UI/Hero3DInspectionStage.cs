using System;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Characters;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Palco 3D Real com câmera dedicada e RenderTexture transparente para exibir o Personagem 3D em Idle
    /// (com armadura modular via ModularAvatarEquipmentAssembler e vitrine sempre desarmada por padrão).
    /// </summary>
    public sealed class Hero3DInspectionStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(500f, -500f, 500f);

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
        /// Clip oficial de Idle ereto, calmo e natural no palco 3D do menu (11s em pé olhando ao redor/se observando,
        /// braços relaxados segurando a arma sem guarda de escudo fantasma e loop contínuo suave).
        /// </summary>
        public const string MenuShowcaseIdleClip = "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1";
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
        public const float MaxZoomFactor = 1.45f;

        private float _yawDegrees = DefaultYawDegrees;
        private float _orbitPitchDegrees;
        private float _zoomFactor = DefaultZoomFactor;
        private float _targetZoomFactor = DefaultZoomFactor;
        private Vector3 _framedPivotLocal = new Vector3(0f, 1.0f, 0f);
        private float _framedDistance = 4.8f;
        private float _framedHeroMinY;
        private float _framedHeroMaxY = 1.75f;
        private float _framedCamYOffset;
        private Light _keyLight;
        private Light _rimLight;
        private Light _fillLight;
        private ReflectionProbe _studioProbe;
        private Cubemap _studioCubemap;
        private float _equipPulseRemaining;
        private const float EquipPulseDuration = 0.62f;
        private const float BaseKeyIntensity = 1.72f;
        private const float BaseRimIntensity = 1.30f;
        private const float BaseFillIntensity = 0.68f;
        private static readonly Color BaseRimColor = new Color(0.34f, 0.88f, 1.0f);
        private static readonly Color PulseRimColor = new Color(1.0f, 0.86f, 0.42f);
        private string _activeProfileId = "hero_prince_anu";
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
        public bool IsZoomedToFace => _targetZoomFactor < 0.65f;

        /// <summary>
        /// Reação tátil ao equipar arma/armadura/acessório: dispara um pulso luminoso na rim light do pedestal
        /// e uma animação curta de conferência de lâmina / ajuste de postura no modelo 3D.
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
                anim.TriggerActionAnimation(
                    isWeaponOrShield ? HeroMotionState.EquipWeapon : HeroMotionState.Blessing,
                    isWeaponOrShield ? 0.68f : 0.52f);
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
                _rimLight.intensity = BaseRimIntensity + env * 1.35f;
                _rimLight.color = Color.Lerp(BaseRimColor, PulseRimColor, env * 0.85f);
            }
            if (_keyLight != null)
                _keyLight.intensity = BaseKeyIntensity + env * 0.35f;

            if (_equipPulseRemaining <= 0f)
            {
                if (_rimLight != null) { _rimLight.intensity = BaseRimIntensity; _rimLight.color = BaseRimColor; }
                if (_keyLight != null) _keyLight.intensity = BaseKeyIntensity;
            }
        }

        public void SetStageVisible(bool visible)
        {
            _stageVisible = visible;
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
            if (_stageRoot != null) return;
            BuildRig();
        }

        private void EnsureStageRenderTexture()
        {
            if (_renderTex == null)
            {
                // MSAA 4x -> 2x -> 1x só quando a GPU suporta exatamente a contagem pedida para este formato.
                // Em drivers sem MSAA compatível (ex.: Mesa llvmpipe, alguns contextos WebGL), faz fallback seguro para 1x.
                int stageMsaa = 1;
                var desc4 = new RenderTextureDescriptor(StageTextureWidth, StageTextureHeight, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 };
                if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc4) == 4)
                {
                    stageMsaa = 4;
                }
                else
                {
                    var desc2 = new RenderTextureDescriptor(StageTextureWidth, StageTextureHeight, RenderTextureFormat.ARGB32, 24) { msaaSamples = 2 };
                    if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc2) == 2)
                        stageMsaa = 2;
                }

                _renderTex = new RenderTexture(StageTextureWidth, StageTextureHeight, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Hero3DStageRT",
                    antiAliasing = stageMsaa,
                    filterMode = FilterMode.Bilinear,
                    anisoLevel = 4
                };
                _renderTex.Create();
            }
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
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f); // 100% transparente sobre o pedestal 2D!
            _stageCam.fieldOfView = StageFieldOfView;
            _stageCam.nearClipPlane = 0.1f;
            _stageCam.farClipPlane = 15f;
            _stageCam.allowHDR = true;
            _stageCam.allowMSAA = _renderTex != null && _renderTex.antiAliasing > 1;
            _stageCam.targetTexture = _renderTex;
            // Só renderiza automaticamente quando o menu estiver visível (economiza GPU e evita renders duplicados fora de ordem).
            _stageCam.enabled = _stageVisible;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            // Rig de Estúdio Cinematográfico de 3 Pontos (Key quente + Rim ciano + Contra-Fill violeta/dourado)
            // TODAS as luzes ficam desligadas fora do render do palco para nunca afetar a cena do mundo!
            var keyLightGo = new GameObject("StageKeyLight");
            keyLightGo.transform.SetParent(_stageRoot.transform, false);
            keyLightGo.transform.localRotation = Quaternion.Euler(34f, -148f, 0f);
            var kl = keyLightGo.AddComponent<Light>();
            kl.type = LightType.Directional;
            kl.intensity = BaseKeyIntensity;
            kl.color = new Color(1.00f, 0.96f, 0.90f);
            kl.shadows = LightShadows.None;
            kl.enabled = false;
            _keyLight = kl;

            var rimLightGo = new GameObject("StageRimLight");
            rimLightGo.transform.SetParent(_stageRoot.transform, false);
            rimLightGo.transform.localRotation = Quaternion.Euler(16f, 34f, 0f);
            var rl = rimLightGo.AddComponent<Light>();
            rl.type = LightType.Directional;
            rl.intensity = BaseRimIntensity;
            rl.color = BaseRimColor;
            rl.shadows = LightShadows.None;
            rl.enabled = false;
            _rimLight = rl;

            var fillLightGo = new GameObject("StageFillLight");
            fillLightGo.transform.SetParent(_stageRoot.transform, false);
            fillLightGo.transform.localRotation = Quaternion.Euler(-16f, 136f, 0f);
            var fl = fillLightGo.AddComponent<Light>();
            fl.type = LightType.Directional;
            fl.intensity = BaseFillIntensity;
            fl.color = new Color(0.76f, 0.66f, 0.98f);
            fl.shadows = LightShadows.None;
            fl.enabled = false;
            _fillLight = fl;

            // Cubemap HDR procedural de estúdio cósmico (softbox superior + painel dourado + faixa ciano)
            // para reflexos metálicos realistas nas armaduras PBR 2K sem custo de render em tempo real!
            if (_slicedBuild) { _slicedSpawnPending = true; return; } // EnsureBuiltSliced faz o probe e o spawn em frames próprios
            EnsureStudioReflectionProbe();

            SpawnOrRefreshHeroModelForProfile("Models/Characters/Hero_Male_Base", "hero_prince_anu");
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
                _studioProbe.intensity = 1.35f;
                _studioProbe.boxProjection = false;
                _studioProbe.importance = 100;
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

            Vector3 keyDir = new Vector3(0.55f, 0.68f, 0.48f).normalized;
            Vector3 rimDir = new Vector3(-0.68f, 0.42f, -0.60f).normalized;
            Vector3 fillDir = new Vector3(-0.55f, -0.18f, 0.81f).normalized;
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

                        // Gradiente base de estúdio cósmico escuro (topo azul-safira suave -> piso obsidiana)
                        float up = Mathf.Clamp01(dir.y * 0.5f + 0.5f);
                        Color baseCol = Color.Lerp(
                            new Color(0.06f, 0.08f, 0.14f, 1f),
                            new Color(0.18f, 0.24f, 0.36f, 1f),
                            up);

                        // Softbox de teto (realce amplo em ombros, capacetes e lâminas)
                        float topSoft = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, topDir)), 5f);
                        baseCol += new Color(0.75f, 0.82f, 0.94f, 0f) * (topSoft * 0.85f);

                        // Painel Key quente (brilho dourado-pérola em metais)
                        float keySpot = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, keyDir)), 10f);
                        baseCol += new Color(1.00f, 0.92f, 0.76f, 0f) * (keySpot * 1.15f);

                        // Faixa Rim ciano-celestial (recorte de silhueta em bordas metálicas)
                        float rimStrip = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, rimDir)), 8f);
                        baseCol += new Color(0.28f, 0.88f, 1.00f, 0f) * (rimStrip * 1.05f);

                        // Rebote violeta-âmbar sutil
                        float fillBounce = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, fillDir)), 6f);
                        baseCol += new Color(0.46f, 0.36f, 0.70f, 0f) * (fillBounce * 0.48f);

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
            bool profileChanged = !string.IsNullOrEmpty(profileOrClassId)
                && !string.Equals(_activeProfileId, profileOrClassId, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(profileOrClassId))
                _activeProfileId = profileOrClassId;
            if (profileChanged)
            {
                _yawDegrees = DefaultYawDegrees;
                _orbitPitchDegrees = 0f;
                _zoomFactor = DefaultZoomFactor;
                _targetZoomFactor = DefaultZoomFactor;
            }

            SpawnHeroInstanceInternal(characterResourcePath);
            if (sliced) yield return null; // t563u: modelo · arma+animação em frames separados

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
            if (_modularAssembler != null && unit != null)
            {
                var g = ResolveGenderForUnit(unit, _activeProfileId);
                _modularAssembler.ApplyLoadout(unit, g);
                BindHeroRenderersToStudioProbe(_heroInstance);
            }
            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim != null)
            {
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                anim.ApplyProfile(_activeProfileId, combatStance: false);
                if (_weaponController != null)
                {
                    bool hasShield = ShowWeaponsOnStage && !string.IsNullOrEmpty(_weaponController.ActiveLeftModelPath) && _weaponController.ActiveLeftModelPath != _weaponController.ActiveRightModelPath;
                    anim.ApplyWeaponMotionStyle(
                        ShowWeaponsOnStage
                            ? WeaponMotionStyleCatalog.ResolveStyleForWeapon(_weaponController.ActiveRightModelPath, hasShield)
                            : WeaponMotionStyle.UnarmedOrFist,
                        refreshCurrentClip: false);
                }
                PlayShowcaseIdle(anim, 0.25f);
            }
            EvaluateHeroPoseForShowcase();
            FrameCameraOnHero();
            _reframePending = Application.isPlaying;
            RenderSingleFrame();
        }

        /// <summary>
        /// Avalia o Animator e a camada de pose/IK autorada (<see cref="CharacterIdlePersonalityDriver"/>) ANTES do
        /// enquadramento da câmera, garantindo pés, ombros, cabeça e empunhadura da arma na pose oficial de estúdio.
        /// </summary>
        private void EvaluateHeroPoseForShowcase()
        {
            if (_heroInstance == null) return;
            var anim = _heroInstance.GetComponent<HeroAnimationController>();
            var animator = _heroInstance.GetComponentInChildren<Animator>(true);
            if (animator != null)
                animator.Update(0.02f);
            if (anim != null)
                anim.EvaluateGraphStepForBatch(0.02f);
            var idleDriver = _heroInstance != null ? _heroInstance.GetComponent<CharacterIdlePersonalityDriver>() : null;
            if (idleDriver != null && idleDriver.enabled)
                idleDriver.ApplyNow(0f);
        }

        /// <summary>
        /// Atualiza ao vivo a armadura modular 3D no pedestal giratório imediatamente após equipar ou desequipar
        /// no Inventário / Aba de Equipamentos (mantendo a vitrine desarmada quando ShowWeaponsOnStage == false).
        /// </summary>
        public void RefreshEquippedLoadout(CombatUnitState unit)
        {
            if (_heroInstance == null || unit == null) return;
            string sig = BuildLoadoutSignature(unit, _activeProfileId)
                         + "|" + unit.EquippedHeadpieceId + "|" + unit.EquippedArmorId + "|"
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

                if (ShowWeaponsOnStage)
                    _weaponController.ApplyLoadoutForUnit(unit, _activeProfileId);
                else
                    _weaponController.ClearWeapons();

                _modularAssembler.ApplyLoadout(unit, ResolveGenderForUnit(unit, _activeProfileId));
                BindHeroRenderersToStudioProbe(_heroInstance);
                _lastAppliedLoadoutSignature = sig;
            }

            var anim = _heroInstance.GetComponent<HeroAnimationController>();
            if (anim != null)
            {
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                if (!sameLoadout && _weaponController != null)
                {
                    bool hasShield = ShowWeaponsOnStage && !string.IsNullOrEmpty(_weaponController.ActiveLeftModelPath)
                        && _weaponController.ActiveLeftModelPath != _weaponController.ActiveRightModelPath;
                    anim.ApplyWeaponMotionStyle(
                        ShowWeaponsOnStage
                            ? WeaponMotionStyleCatalog.ResolveStyleForWeapon(_weaponController.ActiveRightModelPath, hasShield)
                            : WeaponMotionStyle.UnarmedOrFist,
                        refreshCurrentClip: false);
                }
                if (anim.CurrentState == HeroMotionState.IdleOrStop &&
                    !string.Equals(anim.ActiveClipResourceName, ShowcaseIdleClipFor(_activeProfileId), StringComparison.OrdinalIgnoreCase))
                {
                    PlayShowcaseIdle(anim, 0.1f);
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

        /// <summary>Clip do idle do palco para o personagem: o idle único dele (CharacterIdlePersonalityCatalog) ou o idle limpo padrão.</summary>
        public static string ShowcaseIdleClipFor(string profileOrClassId) =>
            CharacterIdlePersonalityCatalog.GetIdleClip(profileOrClassId) ?? MenuShowcaseIdleClip;

        /// <summary>Idle único do personagem no pedestal: clip próprio + postura/respiração/olhar + arma segura de verdade.</summary>
        private void PlayShowcaseIdle(HeroAnimationController anim, float initialPoseSeconds)
        {
            anim.BypassStanceYawCorrection = true;
            if (!anim.PlayPersonalityIdle(_activeProfileId, initialPoseSeconds, fullLayer: true))
                anim.PlayMenuShowcaseIdle(MenuShowcaseIdleClip, initialPoseSeconds);
        }

        private static string BuildLoadoutSignature(CombatUnitState unit, string profileId)
        {
            if (unit == null) return profileId ?? string.Empty;
            return $"{profileId}|{unit.UnitId}|{unit.EquippedWeaponId}|{unit.EquippedShieldOrOffhandId}";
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
            SpawnHeroInstanceInternal(characterResourcePath);
            AttachWeaponToRightHand(weaponResourcePath);
            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim != null)
            {
                anim.UseUnscaledTime = true;
                PlayShowcaseIdle(anim, 0.25f);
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

            if (prefab != null)
            {
                _heroInstance = Instantiate(prefab, _stageRoot.transform);
                _heroInstance.name = "StageHero3D";
                _heroInstance.transform.localPosition = Vector3.zero;
                _heroInstance.transform.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_heroInstance, characterResourcePath);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(_heroInstance);
                BindHeroRenderersToStudioProbe(_heroInstance);
            }
            else
            {
                // Fallback seguro caso executado em teste sem FBX carregado
                _heroInstance = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                _heroInstance.name = "StageHeroFallback";
                _heroInstance.transform.SetParent(_stageRoot.transform, false);
                _heroInstance.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            }

            _weaponController = _heroInstance.GetComponent<CharacterWeaponAttachmentController>()
                                ?? _heroInstance.AddComponent<CharacterWeaponAttachmentController>();
            _modularAssembler = _heroInstance.GetComponent<ModularAvatarEquipmentAssembler>()
                                ?? _heroInstance.AddComponent<ModularAvatarEquipmentAssembler>();
            _modularAssembler.IndexSkeletonIfNeeded(force: true);
            var anim = _heroInstance.GetComponent<HeroAnimationController>();
            if (anim == null && _heroInstance.GetComponentInChildren<Animator>() != null)
                anim = _heroInstance.AddComponent<HeroAnimationController>();
            if (anim != null)
                anim.UseUnscaledTime = true;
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
        /// simulando ao vivo Traje Base (#1A1D24), Armadura G1 ou Preview G5, sempre DESARMADO (ShowWeaponsOnStage=false + ClearWeapons).
        /// </summary>
        public void SpawnCustomAvatarPreview(AvatarCustomizationData data, AvatarPreviewAttireMode attireMode)
        {
            if (data == null) return;
            EnsureBuilt();

            string classId = AvatarCustomizationData.NormalizeStarterClassId(data.ArcanaClassId);
            var classSpec = AvatarPresetCatalog.GetStarterClass(classId);

            // Resolve modelo do corpo base (Avatar_M01..F07) com fallback limpo para o modelo existente da classe/herói
            string modelPath = data.BodyModelResourcePath;
            if (Resources.Load<GameObject>(modelPath) == null)
            {
                if (attireMode == AvatarPreviewAttireMode.MasterG5Preview && !string.IsNullOrEmpty(classSpec.PreviewG5ClassModelId))
                    modelPath = ResolveClassShowcaseResourcePath(classSpec.PreviewG5ClassModelId, data.IsFemale);
                else if (attireMode == AvatarPreviewAttireMode.StarterG1Armor)
                    modelPath = ResolveClassShowcaseResourcePath(classId, data.IsFemale);
                else
                    modelPath = data.IsFemale ? "Models/Characters/Hero_Princess_ANU" : "Models/Characters/Hero_Male_Base";
            }

            _activeProfileId = classId;
            SpawnHeroInstanceInternal(modelPath);

            // Regra inviolável de vitrine: sempre desarmada (ShowWeaponsOnStage = false + ClearWeapons)
            ShowWeaponsOnStage = false;
            _weaponController?.ClearWeapons();

            _modularAssembler?.ApplyPreviewAttire(classId, data.GenderArchetype, attireMode);
            BindHeroRenderersToStudioProbe(_heroInstance);

            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim != null)
            {
                anim.UseUnscaledTime = true;
                anim.BypassStanceYawCorrection = true;
                anim.ApplyProfile(classId, combatStance: false);
                anim.ApplyWeaponMotionStyle(WeaponMotionStyle.UnarmedOrFist, refreshCurrentClip: false);
                PlayShowcaseIdle(anim, 0.25f);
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
            return isFemale ? "Models/Characters/Hero_Princess_ANU" : "Models/Characters/Hero_Male_Base";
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
            float steps = Mathf.Sign(wheelDeltaY) * Mathf.Clamp(Mathf.Abs(wheelDeltaY) / 3f, 0.35f, 3.0f);
            _targetZoomFactor = Mathf.Clamp(_targetZoomFactor * Mathf.Pow(1.14f, steps), MinZoomFactor, MaxZoomFactor);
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

        public void RenderSingleFrame()
        {
            if (_deferRender) { _renderPending = true; return; }
            // t564u: com o loading na tela o RT não aparece — o 1º render do palco (SSAO/Copy Color) fica para depois
            // que o overlay fechar (Update), fora dos frames do vídeo.
            if (DeferRenderUnderLoading && Application.isPlaying && MapTransitionLoadingController.OverlayVisible) { _renderPending = true; return; }
            if (_stageCam == null || _renderTex == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            bool keyWas = _keyLight != null && _keyLight.enabled;
            bool rimWas = _rimLight != null && _rimLight.enabled;
            bool fillWas = _fillLight != null && _fillLight.enabled;
            if (_keyLight != null) _keyLight.enabled = true;
            if (_rimLight != null) _rimLight.enabled = true;
            if (_fillLight != null) _fillLight.enabled = true;
            // Render manual (edit mode/batch ou logo após trocar de herói): garante a camada do idle único aplicada (idempotente).
            var idleDriver = _heroInstance != null ? _heroInstance.GetComponent<CharacterIdlePersonalityDriver>() : null;
            if (idleDriver != null && idleDriver.enabled) idleDriver.ApplyNow(0f);
            try { _stageCam.Render(); }
            finally
            {
                if (_keyLight != null) _keyLight.enabled = keyWas;
                if (_rimLight != null) _rimLight.enabled = rimWas;
                if (_fillLight != null) _fillLight.enabled = fillWas;
            }
        }

        // A URP chama beginCameraRendering antes do culling: as luzes de estúdio valem só para a câmera do palco.
        private void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
            {
                if (_keyLight != null) _keyLight.enabled = true;
                if (_rimLight != null) _rimLight.enabled = true;
                if (_fillLight != null) _fillLight.enabled = true;
            }
        }

        private void OnEndCameraRendering(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == _stageCam)
            {
                if (_keyLight != null) _keyLight.enabled = false;
                if (_rimLight != null) _rimLight.enabled = false;
                if (_fillLight != null) _fillLight.enabled = false;
            }
        }

        public float YawDegrees => _yawDegrees;
        public float OrbitPitchDegrees => _orbitPitchDegrees;
        public float ZoomFactor => _zoomFactor;
        public float TargetZoomFactor => _targetZoomFactor;
        public string ActiveProfileId => _activeProfileId;
        public Camera StageCamera => _stageCam;

        /// <summary>
        /// Enquadra a câmera no herói pelos bounds reais do corpo (SkinnedMeshRenderer): pés no centro do
        /// disco do pedestal (<see cref="FeetViewportFromTop"/>) e cabeça perto do topo, centrado em X,
        /// garantindo folga horizontal para ombreiras/capas largas (ex.: Valerius Korr).
        /// Vale para Kael, Aelira, Valerius Korr e qualquer perfil/classe, sem número mágico por modelo.
        /// </summary>
        public void FrameCameraOnHero()
        {
            if (_stageCam == null || _heroInstance == null || _stageRoot == null) return;
            if (!TryGetBodyBounds(_heroInstance, _stageRoot.transform, out Vector3 min, out Vector3 max)) return;
            float height = Mathf.Max(0.5f, max.y - min.y);
            float t = Mathf.Tan(0.5f * StageFieldOfView * Mathf.Deg2Rad);
            float span = Mathf.Clamp01(FeetViewportFromTop - HeadViewportFromTop);
            // Câmera reta (sem pitch): v = 0.5 - (y - camY) / (2 d t)
            float dVert = height / (2f * t * Mathf.Max(0.1f, span));
            float aspect = (float)StageTextureWidth / StageTextureHeight;
            float bodyWidth = Mathf.Max(0.35f, max.x - min.x);
            float dHoriz = bodyWidth / (2f * t * aspect * 0.86f);
            float d = Mathf.Max(dVert, dHoriz);
            float camY = min.y + (FeetViewportFromTop - 0.5f) * 2f * d * t;
            float camX = 0.5f * (min.x + max.x);
            float frontZ = Mathf.Max(0f, max.z);
            _framedPivotLocal = new Vector3(camX, camY, frontZ * 0.5f);
            _framedDistance = d;
            _framedHeroMinY = min.y;
            _framedHeroMaxY = max.y;
            _framedCamYOffset = 0f;
            ApplyStageCameraOrbit();
        }

        private void ApplyStageCameraOrbit()
        {
            if (_stageCam == null) return;
            float zoom = Mathf.Clamp(_zoomFactor, MinZoomFactor, MaxZoomFactor);
            float dist = Mathf.Max(0.45f, _framedDistance * zoom);
            // Ao aproximar (zoom < 1), eleva suavemente o foco vertical para busto/rosto em vez da cintura
            float closeT = zoom < DefaultZoomFactor
                ? Mathf.Clamp01((DefaultZoomFactor - zoom) / (DefaultZoomFactor - MinZoomFactor))
                : 0f;
            float upperBodyY = Mathf.Lerp(_framedHeroMinY, _framedHeroMaxY, 0.72f);
            Vector3 pivot = _framedPivotLocal;
            pivot.y = Mathf.Lerp(_framedPivotLocal.y, upperBodyY, closeT * 0.85f);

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
            string n = r.name ?? string.Empty;
            if (n.IndexOf("WeaponBladeAura", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("WeaponCombatHiltAura", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("SwingTrail", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            return true;
        }

        private static bool TryGetHumanoidSkeletonVerticalBounds(GameObject hero, Transform space, out float minY, out float maxY, out float centerX, out float maxZ)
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
            SampleFoot(lToes, 0.03f);
            SampleFoot(rToes, 0.03f);
            SampleFoot(lFoot, 0.09f);
            SampleFoot(rFoot, 0.09f);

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

            // Guarda de sanidade: se BakeMesh falhar ou divergir absurdamente do esqueleto Humanoid real,
            // usa os bounds de mundo dos SkinnedMeshRenderers (e, em último caso, o próprio esqueleto).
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
                if (hasSkel && (!any || fallbackH < skelH * 0.45f || fallbackH > skelH * 2.6f))
                {
                    lo = new Vector3(skelCenterX - 0.36f, skelMinY, -0.25f);
                    hi = new Vector3(skelCenterX + 0.36f, skelMaxY, skelMaxZ);
                    any = true;
                }
            }

            min = lo; max = hi;
            return any;
        }

        private void OnDestroy()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            if (_stageRoot != null) SafeDestroy(_stageRoot);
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
