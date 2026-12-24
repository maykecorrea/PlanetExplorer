using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Retrato 3D vivo (busto/rosto) de um personagem em RenderTexture: cópia limpa do modelo numa camada só de
    /// retrato (31), longe do mapa, com câmera dedicada, luz principal quente, contraluz ciano e preenchimento suave,
    /// idle humanoide de verdade + leve respiração/balanço. A câmera principal ignora a camada de retrato.
    /// Em jogo a câmera renderiza sozinha enquanto o retrato está visível; nas capturas em batch use <see cref="RenderNow"/>.
    /// </summary>
    public sealed class PartnerPortraitRig : MonoBehaviour
    {
        public const int PortraitLayer = 31;
        public const string ValeriusModelPath = "Models/Characters/Legendaries/Legendary_02_ValeriusKorr";
        public static readonly Vector3 StageOrigin = new Vector3(0f, -1600f, 0f);
        private static int _stageCount;

        public RenderTexture Texture { get; private set; }
        public Camera PortraitCamera { get; private set; }
        public Transform Model { get; private set; }
        public bool HasModel => Model != null;
        /// <summary>Altura (0..1 do corpo) onde a câmera mira: ~0,90 = rosto, ~0,80 = busto.</summary>
        public float FrameHeight01 = 0.885f;
        /// <summary>Deslocamento vertical em metros sobre o osso Head (padrão +2 cm para close no rosto; negativo enquadra busto).</summary>
        public float FocusVerticalOffset = 0.02f;
        public float FieldOfView = 17f;
        public float Distance = 2.25f;

        private HeroAnimationController _anim;
        private Transform _head;
        private Vector3 _stage;
        private float _t;
        private float _baseYaw = 180f;

        public static PartnerPortraitRig Create(Transform parent, string name, string resourcePath, string profileId, int size = 512, bool transparentBackground = false)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var rig = go.AddComponent<PartnerPortraitRig>();
            rig.TransparentBackground = transparentBackground;
            rig.Build(resourcePath, profileId, size);
            return rig;
        }

        /// <summary>
        /// Retrato a partir do personagem que ESTÁ na cena (mesma malha e mesmos materiais que o jogador vê), não do
        /// prefab cru: clona a hierarquia, tira scripts/luzes/colisores e põe na camada de retrato. Luz quente de lava.
        /// </summary>
        public static PartnerPortraitRig CreateFromSceneInstance(Transform parent, string name, GameObject sceneCharacter, string profileId,
            int size = 512, bool transparentBackground = true, bool lavaLight = true)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var rig = go.AddComponent<PartnerPortraitRig>();
            rig.TransparentBackground = transparentBackground;
            rig.LavaLight = lavaLight;
            rig._sceneSource = sceneCharacter;
            rig.Build(null, profileId, size);
            return rig;
        }

        /// <summary>Iluminação quente de lava (chave laranja baixa, contraluz frio) em vez da luz neutra.</summary>
        public bool LavaLight { get; private set; }
        /// <summary>Personagem de cena de onde a cópia do retrato saiu (null = prefab do Resources).</summary>
        public GameObject SceneSource => _sceneSource;
        private GameObject _sceneSource;

        /// <summary>Clone limpo: só malhas, materiais e o Animator (sem scripts, luzes, colisores, áudio).</summary>
        private static GameObject CloneVisualOnly(GameObject src)
        {
            var inst = Instantiate(src);
            inst.SetActive(true);
            foreach (var cv in inst.GetComponentsInChildren<Canvas>(true)) if (cv != null) DestroyImmediate(cv.gameObject);
            for (int pass = 0; pass < 4; pass++)
            {
                bool left = false;
                foreach (var mb in inst.GetComponentsInChildren<Behaviour>(true))
                {
                    if (mb == null || mb is Animator) continue;
                    if (IsRequiredByOther(mb)) { left = true; continue; } // tira o dependente primeiro (sem erro no log)
                    DestroyImmediate(mb);
                }
                if (!left) break;
            }
            foreach (var l in inst.GetComponentsInChildren<Light>(true)) DestroyImmediate(l);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true)) if (!IsRequiredByOther(rb)) DestroyImmediate(rb);
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            return inst;
        }

        /// <summary>
        /// O palco do retrato fica longe do cenário: sem isto o metal reflete o céu cinza (vira "prata/ouro").
        /// Sonda de reflexo própria, escura e quente como o cânion de lava onde ele está.
        /// </summary>
        private void AddDarkReflectionProbe()
        {
            const int S = 16;
            var cube = new Cubemap(S, TextureFormat.RGBAHalf, true) { name = "PD_PortraitLavaEnv" };
            for (int f = 0; f < 6; f++)
            {
                var face = (CubemapFace)f;
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    Color c;
                    if (face == CubemapFace.PositiveY) c = new Color(0.045f, 0.04f, 0.042f);       // céu escuro
                    else if (face == CubemapFace.NegativeY) c = new Color(0.22f, 0.07f, 0.02f);   // lava/chão quente
                    else
                    {
                        float t = 1f - (y + 0.5f) / S; // 0 em cima → 1 embaixo
                        c = Color.Lerp(new Color(0.05f, 0.045f, 0.045f), new Color(0.16f, 0.06f, 0.025f), t * t);
                    }
                    px[y * S + x] = c;
                }
                cube.SetPixels(px, face);
            }
            cube.Apply(true, false);
            var go = new GameObject("PortraitLavaReflection");
            go.transform.SetParent(transform, false);
            go.transform.position = _stage + new Vector3(0f, 1.2f, 0f);
            go.layer = PortraitLayer;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            probe.customBakedTexture = cube;
            probe.size = new Vector3(8f, 8f, 8f);
            probe.importance = 100;
            probe.intensity = 1f;
            probe.blendDistance = 0f;
        }

        private static bool IsRequiredByOther(Component c)
        {
            var t = c.GetType();
            foreach (var other in c.GetComponents<Component>())
            {
                if (other == null || other == c) continue;
                foreach (RequireComponent rq in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                {
                    if ((rq.m_Type0 != null && rq.m_Type0.IsAssignableFrom(t)) || (rq.m_Type1 != null && rq.m_Type1.IsAssignableFrom(t))
                        || (rq.m_Type2 != null && rq.m_Type2.IsAssignableFrom(t)))
                        return true;
                }
            }
            return false;
        }

        /// <summary>Fundo transparente (retrato sem moldura recortado sobre a caixa de diálogo).</summary>
        public bool TransparentBackground { get; private set; }

        private void Build(string resourcePath, string profileId, int size)
        {
            _stage = StageOrigin + new Vector3(40f * (_stageCount++ % 8), 0f, 0f);
            Texture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32)
            {
                name = "PD_PartnerPortraitRT",
                antiAliasing = PerformanceProfile.IsReducedQuality ? 1 : 2,
                useMipMap = false
            };
            Texture.Create();

            var prefab = string.IsNullOrEmpty(resourcePath) ? null : Resources.Load<GameObject>(resourcePath);
            if (prefab != null || _sceneSource != null)
            {
                var inst = _sceneSource != null ? CloneVisualOnly(_sceneSource) : Instantiate(prefab);
                inst.name = "PortraitModel_" + (_sceneSource != null ? _sceneSource.name : prefab.name);
                Model = inst.transform;
                Model.SetParent(transform, true);
                Model.position = _stage;
                Model.rotation = Quaternion.Euler(0f, _baseYaw, 0f);
                // sem física/colisão na cópia do retrato
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(Model, 1.85f);
                SetLayerRecursive(inst, PortraitLayer);
                _anim = HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(inst, HeroMotionState.IdleOrStop, 0.35f, false, profileId);
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.AttachIfEligible(
                    inst,
                    !string.IsNullOrEmpty(resourcePath) ? resourcePath : profileId);
                SetLayerRecursive(inst, PortraitLayer);
                var animator = inst.GetComponentInChildren<Animator>(true);
                if (animator != null && animator.isHuman) _head = animator.GetBoneTransform(HumanBodyBones.Head);
                _anim?.EvaluateGraphStepForBatch(0.05f);
            }

            var camGo = new GameObject("PortraitCamera");
            camGo.transform.SetParent(transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = TransparentBackground ? new Color(0f, 0f, 0f, 0f) : new Color(0.035f, 0.055f, 0.09f, 1f);
            cam.cullingMask = 1 << PortraitLayer;
            cam.fieldOfView = FieldOfView;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 30f;
            cam.targetTexture = Texture;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.depth = -50;
            var data = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            PortraitCamera = cam;
            cam.enabled = false;

            // Luz principal quente (3/4 frontal-esquerda), contraluz ciano (atrás-direita) e preenchimento frio.
            if (LavaLight)
            {
                // lava: chave laranja vindo de baixo/frente (a lâmina), contraluz frio e um preenchimento quente fraco
                // metal escuro reflete a cor da luz: intensidades baixas para a armadura continuar ESCURA (como na cena),
                // com o calor vindo de baixo (lâmina/lava) e as rachaduras emissivas fazendo o resto
                AddDarkReflectionProbe();
                if (Application.isPlaying && !_lightHooks)
                {
                    UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCamera;
                    UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnEndCamera;
                    _lightHooks = true;
                }
                AddLight("LavaKey", new Vector3(-0.8f, 0.9f, -1.2f), new Color(1f, 0.42f, 0.12f), 2.6f, 4f);
                AddLight("SoftTop", new Vector3(-1.1f, 2.6f, -1.5f), new Color(0.85f, 0.78f, 0.72f), 1.3f, 6f);
                AddLight("RimLight", new Vector3(1.3f, 2.2f, 1.5f), new Color(0.45f, 0.7f, 1f), 3.2f, 6f);
            }
            else
            {
                AddLight("KeyLight", new Vector3(-1.4f, 2.3f, -1.6f), new Color(1f, 0.86f, 0.66f), 9f, 6f);
                AddLight("RimLight", new Vector3(1.3f, 2.2f, 1.5f), new Color(0.38f, 0.92f, 1f), 11f, 6f);
                AddLight("FillLight", new Vector3(1.6f, 1.2f, -1.8f), new Color(0.55f, 0.62f, 0.85f), 2.6f, 7f);
            }

            FrameCamera();
        }

        private void AddLight(string name, Vector3 offset, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = _stage + offset;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << PortraitLayer;
            l.renderMode = LightRenderMode.ForcePixel;
        }

        private Vector3 FocusPoint()
        {
            if (_head != null) return _head.position + Vector3.up * FocusVerticalOffset;
            if (Model != null && HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(Model, out var b))
                return new Vector3(b.center.x, b.min.y + b.size.y * FrameHeight01, b.center.z);
            return _stage + Vector3.up * 1.62f;
        }

        public void FrameCamera()
        {
            if (PortraitCamera == null) return;
            Vector3 focus = FocusPoint();
            Vector3 face = Model != null ? Model.forward : Vector3.back;
            // um pouco acima e de 3/4 para dar volume ao rosto
            Vector3 dir = (Quaternion.Euler(0f, -14f, 0f) * face).normalized;
            Vector3 camPos = focus + dir * Distance + Vector3.up * 0.10f;
            PortraitCamera.transform.position = camPos;
            PortraitCamera.transform.rotation = Quaternion.LookRotation((focus - Vector3.up * 0.06f) - camPos, Vector3.up);
            PortraitCamera.fieldOfView = FieldOfView;
        }

        /// <summary>
        /// Quanto renderizar: 0 = parado, 1 = todo quadro (modal/diálogo/painel), N = 1 a cada N quadros
        /// (só o HUD precisa: o retrato continua vivo sem pesar).
        /// </summary>
        public int RenderEveryNFrames { get; private set; }

        public void SetRenderRate(int everyNFrames)
        {
            RenderEveryNFrames = Mathf.Max(0, everyNFrames);
            if (PortraitCamera != null && RenderEveryNFrames == 0) PortraitCamera.enabled = false;
        }

        private void LateUpdate()
        {
            if (RenderEveryNFrames <= 0 || PortraitCamera == null) return;
            Tick(Time.unscaledDeltaTime);
            PortraitCamera.enabled = Time.frameCount % RenderEveryNFrames == 0;
        }

        /// <summary>Idle vivo: respiração/balanço sutil sobre a animação humanoide.</summary>
        public void Tick(float dt)
        {
            _t += dt;
            if (Model != null)
            {
                float yaw = _baseYaw + Mathf.Sin(_t * 0.55f) * 4.5f;
                Model.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (!Application.isPlaying) _anim?.EvaluateGraphStepForBatch(dt);
            }
            FrameCamera();
        }

        /// <summary>Renderiza 1 quadro agora (capturas em EditMode/batch).</summary>
        public void RenderNow(float advanceSeconds = 0.4f)
        {
            Tick(advanceSeconds);
            if (PortraitCamera == null) return;
            IsolateFromSceneLights(true);
            try { PortraitCamera.Render(); }
            finally { IsolateFromSceneLights(false); }
        }

        // ---- retrato de lava: só as luzes do próprio palco (o sol frio/as luzes do cenário deixavam o metal "prateado")
        private readonly List<Light> _mutedSceneLights = new List<Light>();
        private bool _lightHooks;

        private void IsolateFromSceneLights(bool isolate)
        {
            if (!LavaLight) return;
            if (isolate)
            {
                _mutedSceneLights.Clear();
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l == null || !l.enabled || l.transform.IsChildOf(transform)) continue;
                    if ((l.cullingMask & (1 << PortraitLayer)) == 0) continue;
                    l.enabled = false;
                    _mutedSceneLights.Add(l);
                }
            }
            else
            {
                foreach (var l in _mutedSceneLights) if (l != null) l.enabled = true;
                _mutedSceneLights.Clear();
            }
        }

        private void OnBeginCamera(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == PortraitCamera) IsolateFromSceneLights(true);
        }

        private void OnEndCamera(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == PortraitCamera) IsolateFromSceneLights(false);
        }

        private void OnDestroy()
        {
            if (_lightHooks)
            {
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnEndCamera;
                _lightHooks = false;
            }
            if (Texture != null)
            {
                Texture.Release();
                if (Application.isPlaying) Destroy(Texture); else DestroyImmediate(Texture);
            }
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }

        /// <summary>Tira a camada de retrato da câmera de jogo (senão a cópia apareceria se a câmera passasse perto).</summary>
        public static void ExcludeFromCamera(Camera cam)
        {
            if (cam != null) cam.cullingMask &= ~(1 << PortraitLayer);
        }
    }
}
