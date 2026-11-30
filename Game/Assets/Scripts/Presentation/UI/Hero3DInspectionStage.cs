using System;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Palco 3D Real com câmera dedicada e RenderTexture transparente para exibir o Personagem 3D em Idle
    /// (com sua Arma Única / Escudo / Arma Dupla acoplados nos ossos reais Mixamo via CharacterWeaponAttachmentController)
    /// exatamente em cima do pedestal holográfico vazio (bg_equipment_silhouette.png).
    /// </summary>
    public sealed class Hero3DInspectionStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(500f, -500f, 500f);

        private GameObject _stageRoot;
        private Camera _stageCam;
        private GameObject _heroInstance;
        private CharacterWeaponAttachmentController _weaponController;
        private RenderTexture _renderTex;
        /// <summary>
        /// A câmera do palco fica em +Z olhando para -Z; o modelo (Mixamo/FBX) olha para +Z com yaw 0.
        /// Yaw padrão de 3/4 de frente (o antigo 165° mostrava as costas do herói).
        /// </summary>
        public const float DefaultYawDegrees = -20f;
        /// <summary>Fração da altura do RenderTexture (de cima) onde ficam os pés: o centro do disco do pedestal.</summary>
        public const float FeetViewportFromTop = 0.80f;
        /// <summary>Fração (de cima) onde fica o topo da cabeça.</summary>
        public const float HeadViewportFromTop = 0.09f;
        public const float StageFieldOfView = 30f;

        private float _yawDegrees = DefaultYawDegrees;
        private Light _keyLight;
        private string _activeProfileId = "hero_prince_anu";

        public RenderTexture StageTexture => _renderTex;
        public CharacterWeaponAttachmentController WeaponController => _weaponController;

        public void EnsureBuilt()
        {
            if (_renderTex == null)
            {
                // MSAA 2x só quando a GPU suporta para este formato. Em GPUs/drivers sem 2x (ex.: Mesa llvmpipe,
                // alguns contextos WebGL) a Unity criava o RT com 1 amostra, mas a câmera URP pedia 2 a cada frame:
                // "RenderPass: Attachment 0 was created with 1 samples but 2 samples were requested".
                var stageDesc = new RenderTextureDescriptor(512, 640, RenderTextureFormat.ARGB32, 16) { msaaSamples = 2 };
                // A Unity devolve a contagem que vai REALMENTE usar (llvmpipe: 4 quando se pede 2). Se não for
                // exatamente 2, sem MSAA — senão o RT nasce com 4 e a URP pede 2 ("created with 4 samples but 2").
                int stageMsaa = SystemInfo.GetRenderTextureSupportedMSAASampleCount(stageDesc) == 2 ? 2 : 1;
                _renderTex = new RenderTexture(512, 640, 16, RenderTextureFormat.ARGB32)
                {
                    name = "Hero3DStageRT",
                    antiAliasing = stageMsaa
                };
                _renderTex.Create();
            }

            if (_stageRoot != null) return;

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
            _stageCam.targetTexture = _renderTex;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            // Luzes de estúdio no palco 3D
            var keyLightGo = new GameObject("StageKeyLight");
            keyLightGo.transform.SetParent(_stageRoot.transform, false);
            keyLightGo.transform.localRotation = Quaternion.Euler(35f, -145f, 0f);
            var kl = keyLightGo.AddComponent<Light>();
            kl.type = LightType.Directional;
            kl.intensity = 1.35f;
            kl.color = new Color(0.95f, 0.97f, 1.0f);
            kl.shadows = LightShadows.None;
            // Luz direcional de estúdio só acende durante o render do palco: ligada o tempo todo ela
            // iluminava o mapa inteiro (e podia virar a "main light" da URP), furando a iluminação AAA.
            kl.enabled = false;
            _keyLight = kl;

            SpawnOrRefreshHeroModelForProfile("Models/Characters/Hero_Male_Base", "hero_prince_anu");
        }

        public void SpawnOrRefreshHeroModelForProfile(string characterResourcePath, string profileOrClassId, CombatUnitState unit = null)
        {
            EnsureBuilt();
            if (!string.IsNullOrEmpty(profileOrClassId))
                _activeProfileId = profileOrClassId;
            SpawnHeroInstanceInternal(characterResourcePath);

            if (_weaponController != null)
            {
                if (unit != null)
                    _weaponController.ApplyLoadoutForUnit(unit, _activeProfileId);
                else
                    _weaponController.ApplyLoadoutForProfile(_activeProfileId);
            }
            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim != null)
            {
                anim.ApplyProfile(_activeProfileId, combatStance: true);
                if (_weaponController != null)
                {
                    bool hasShield = !string.IsNullOrEmpty(_weaponController.ActiveLeftModelPath) && _weaponController.ActiveLeftModelPath != _weaponController.ActiveRightModelPath;
                    anim.ApplyWeaponMotionStyle(WeaponMotionStyleCatalog.ResolveStyleForWeapon(_weaponController.ActiveRightModelPath, hasShield), refreshCurrentClip: true);
                }
            }
            RenderSingleFrame();
        }

        /// <summary>
        /// Atualiza ao vivo a Arma / Escudo 3D acoplados nas mãos do herói no pedestal giratório
        /// imediatamente após equipar ou desequipar no Inventário / Aba de Equipamentos.
        /// </summary>
        public void RefreshEquippedLoadout(CombatUnitState unit)
        {
            if (_heroInstance == null || unit == null) return;
            if (_weaponController == null)
            {
                _weaponController = _heroInstance.GetComponent<CharacterWeaponAttachmentController>()
                                    ?? _heroInstance.AddComponent<CharacterWeaponAttachmentController>();
            }

            _weaponController.ApplyLoadoutForUnit(unit, _activeProfileId);

            var anim = _heroInstance.GetComponent<HeroAnimationController>();
            if (anim != null)
            {
                bool hasShield = !string.IsNullOrEmpty(_weaponController.ActiveLeftModelPath)
                    && _weaponController.ActiveLeftModelPath != _weaponController.ActiveRightModelPath;
                anim.ApplyWeaponMotionStyle(
                    WeaponMotionStyleCatalog.ResolveStyleForWeapon(_weaponController.ActiveRightModelPath, hasShield),
                    refreshCurrentClip: true);
            }

            RenderSingleFrame();
        }

        public int PreviewWeaponComboSwing()
        {
            var anim = _heroInstance != null ? _heroInstance.GetComponent<HeroAnimationController>() : null;
            if (anim == null) return 0;
            int step = anim.TriggerWeaponComboAttack();
            RenderSingleFrame();
            return step;
        }

        public void SpawnOrRefreshHeroModel(string characterResourcePath, string weaponResourcePath)
        {
            EnsureBuilt();
            SpawnHeroInstanceInternal(characterResourcePath);
            AttachWeaponToRightHand(weaponResourcePath);
            RenderSingleFrame();
        }

        private void SpawnHeroInstanceInternal(string characterResourcePath)
        {
            if (_heroInstance != null) SafeDestroy(_heroInstance);
            _weaponController = null;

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
                FrameCameraOnHero();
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
            if (_heroInstance.GetComponent<HeroAnimationController>() == null && _heroInstance.GetComponentInChildren<Animator>() != null)
                _heroInstance.AddComponent<HeroAnimationController>();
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
        }

        public void RotateCharacter(float deltaDegrees)
        {
            _yawDegrees = (_yawDegrees + deltaDegrees) % 360f;
            if (_heroInstance != null)
                _heroInstance.transform.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
            RenderSingleFrame();
        }

        public void RenderSingleFrame()
        {
            if (_stageCam == null || _renderTex == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            bool lightWas = _keyLight != null && _keyLight.enabled;
            if (_keyLight != null) _keyLight.enabled = true;
            try { _stageCam.Render(); }
            finally { if (_keyLight != null) _keyLight.enabled = lightWas; }
        }

        // A URP chama beginCameraRendering antes do culling: a luz de estúdio vale só para a câmera do palco.
        private void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (_keyLight != null && cam == _stageCam) _keyLight.enabled = true;
        }

        private void OnEndCameraRendering(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (_keyLight != null && cam == _stageCam) _keyLight.enabled = false;
        }

        public float YawDegrees => _yawDegrees;
        public string ActiveProfileId => _activeProfileId;
        public Camera StageCamera => _stageCam;

        /// <summary>
        /// Enquadra a câmera no herói pelos bounds reais do corpo (SkinnedMeshRenderer): pés no centro do
        /// disco do pedestal (<see cref="FeetViewportFromTop"/>) e cabeça perto do topo, centrado em X.
        /// Vale para Kael, Aelira e qualquer perfil, sem número mágico por modelo.
        /// </summary>
        public void FrameCameraOnHero()
        {
            if (_stageCam == null || _heroInstance == null || _stageRoot == null) return;
            if (!TryGetBodyBounds(_heroInstance, _stageRoot.transform, out Vector3 min, out Vector3 max)) return;
            float height = Mathf.Max(0.5f, max.y - min.y);
            float t = Mathf.Tan(0.5f * StageFieldOfView * Mathf.Deg2Rad);
            float span = Mathf.Clamp01(FeetViewportFromTop - HeadViewportFromTop);
            // Câmera reta (sem pitch): v = 0.5 - (y - camY) / (2 d t)
            float d = height / (2f * t * Mathf.Max(0.1f, span));
            float camY = min.y + (FeetViewportFromTop - 0.5f) * 2f * d * t;
            float camX = 0.5f * (min.x + max.x);
            float frontZ = Mathf.Max(0f, max.z);
            _stageCam.transform.localPosition = new Vector3(camX, camY, frontZ * 0.5f + d);
            _stageCam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _stageCam.farClipPlane = d + 6f;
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
            var skinned = hero.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var baked = new Mesh();
            try
            {
                foreach (var smr in skinned)
                {
                    if (smr == null || smr.sharedMesh == null) continue;
                    baked.Clear();
                    smr.BakeMesh(baked, true);
                    var verts = baked.vertices;
                    int stride = Mathf.Max(1, verts.Length / 4000);
                    var tr = smr.transform;
                    for (int i = 0; i < verts.Length; i += stride)
                        Add(tr.position + tr.rotation * verts[i]);
                }
            }
            finally
            {
                if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
            }
            if (!any)
            {
                foreach (var r in hero.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var b = r.bounds;
                    if (b.size.sqrMagnitude < 1e-6f) continue;
                    Add(b.min);
                    Add(b.max);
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
