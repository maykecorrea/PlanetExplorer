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
        private float _yawDegrees = 165f;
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
            camGo.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);

            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f); // 100% transparente sobre o pedestal 2D!
            _stageCam.fieldOfView = 38f;
            _stageCam.nearClipPlane = 0.1f;
            _stageCam.farClipPlane = 15f;
            _stageCam.targetTexture = _renderTex;

            // Luzes de estúdio no palco 3D
            var keyLightGo = new GameObject("StageKeyLight");
            keyLightGo.transform.SetParent(_stageRoot.transform, false);
            keyLightGo.transform.localRotation = Quaternion.Euler(35f, -145f, 0f);
            var kl = keyLightGo.AddComponent<Light>();
            kl.type = LightType.Directional;
            kl.intensity = 1.35f;
            kl.color = new Color(0.95f, 0.97f, 1.0f);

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
            if (_stageCam != null && _renderTex != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                _stageCam.Render();
        }

        private void OnDestroy()
        {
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
