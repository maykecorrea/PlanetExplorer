using System;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Palco 3D Real com câmera dedicada e RenderTexture transparente para exibir o Personagem 3D em Idle
    /// exatamente em cima do pedestal holográfico vazio (bg_equipment_silhouette.png).
    /// A arma 3D só é instanciada quando um caminho de Resources válido é informado.
    /// </summary>
    public sealed class Hero3DInspectionStage : MonoBehaviour
    {
        public const string FallbackHeroResourcePath = "Models/Characters/Hero_Male_Base";

        private static readonly Vector3 StageOrigin = new Vector3(500f, -500f, 500f);

        private GameObject _stageRoot;
        private Camera _stageCam;
        private GameObject _heroInstance;
        private GameObject _weaponInstance;
        private RenderTexture _renderTex;
        private float _yawDegrees = 165f;

        public RenderTexture StageTexture => _renderTex;

        public void EnsureBuilt()
        {
            if (_renderTex == null)
            {
                _renderTex = new RenderTexture(512, 640, 16, RenderTextureFormat.ARGB32)
                {
                    name = "Hero3DStageRT",
                    antiAliasing = 2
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

            SpawnOrRefreshHeroModel(FallbackHeroResourcePath, null);
        }

        public void SpawnOrRefreshHeroModel(string characterResourcePath, string weaponResourcePath = null)
        {
            EnsureBuilt();
            if (_heroInstance != null) SafeDestroy(_heroInstance);

            var prefab = LoadOptionalModel(characterResourcePath)
                         ?? LoadOptionalModel(FallbackHeroResourcePath);

            if (prefab != null)
            {
                _heroInstance = Instantiate(prefab, _stageRoot.transform);
                _heroInstance.name = "StageHero3D";
                _heroInstance.transform.localPosition = Vector3.zero;
                _heroInstance.transform.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
            }
            else
            {
                // Fallback seguro caso executado em teste sem FBX carregado
                _heroInstance = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                _heroInstance.name = "StageHeroFallback";
                _heroInstance.transform.SetParent(_stageRoot.transform, false);
                _heroInstance.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            }

            AttachWeaponToRightHand(weaponResourcePath);
            RenderSingleFrame();
        }

        public void AttachWeaponToRightHand(string weaponResourcePath)
        {
            if (_heroInstance == null) return;
            if (_weaponInstance != null) SafeDestroy(_weaponInstance);
            _weaponInstance = null;

            var wpnPrefab = LoadOptionalModel(weaponResourcePath);
            if (wpnPrefab == null) return;

            Transform rightHand = FindBoneRecursive(_heroInstance.transform, "mixamorig:RightHand")
                                  ?? _heroInstance.transform;

            _weaponInstance = Instantiate(wpnPrefab, rightHand);
            _weaponInstance.name = "StageEquippedWeapon";
            _weaponInstance.transform.localPosition = new Vector3(0f, 0.05f, 0.02f);
            _weaponInstance.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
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

        private static GameObject LoadOptionalModel(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
                return null;

            var loaded = Resources.Load<GameObject>(resourcePath);
            if (loaded != null || resourcePath.StartsWith("Models/", StringComparison.Ordinal))
                return loaded;

            return Resources.Load<GameObject>("Models/" + resourcePath);
        }

        private static Transform FindBoneRecursive(Transform parent, string boneName)
        {
            if (parent == null) return null;
            if (parent.name == boneName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var found = FindBoneRecursive(parent.GetChild(i), boneName);
                if (found != null) return found;
            }
            return null;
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
