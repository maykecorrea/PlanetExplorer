using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Construtor 3D dedicado aos fenômenos visuais exclusivos dos 3 Caminhos da Raiz do Clone:
    /// - O Caminho do Sol: Coroa Solar Flamejante em órbita + Domo de Supernova Central.
    /// - O Caminho do Vazio: Entidade Espectro do Vazio 3D animada com camadas sprite-layered + Buraco Negro Gravitacional + Meteoros Abissais.
    /// - O Caminho do Eterno: Domo Astrolábio Temporal/Estase + Pós-Imagem de Dobra da Realidade.
    /// 100% URP-safe (sem shaders ausentes), autolimpante e seguro para EditMode/PlayMode.
    /// </summary>
    public static class ClonePathWorldEffectsController
    {
        private const string VoidResPrefix = "VFX/VoidPathSkills/";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int EmissionPowerId = Shader.PropertyToID("_EmissionPower");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        private static Mesh _sharedQuadMesh;
        private static Shader _voidSpriteShader;
        private static readonly Dictionary<string, Texture2D> _voidTexCache = new Dictionary<string, Texture2D>(24, StringComparer.Ordinal);
        private static readonly Dictionary<string, Material> _voidMatCache = new Dictionary<string, Material>(32, StringComparer.Ordinal);
        private static readonly Dictionary<Material, Material> _specterMatCache = new Dictionary<Material, Material>();
        private static readonly Dictionary<GlowMatKey, Material> _glowMatCache = new Dictionary<GlowMatKey, Material>(32);
        private static Material _specterFallbackLitMat;

        private readonly struct GlowMatKey : IEquatable<GlowMatKey>
        {
            public readonly Color Color;
            public readonly bool Additive;

            public GlowMatKey(Color color, bool additive)
            {
                Color = color;
                Additive = additive;
            }

            public bool Equals(GlowMatKey other) => Additive == other.Additive && Color.Equals(other.Color);
            public override bool Equals(object obj) => obj is GlowMatKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(Color, Additive);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnDomainReload()
        {
            ResetAll();
        }

        public static void ResetAll()
        {
            foreach (var kv in _voidMatCache)
                DestroyCachedObject(kv.Value);
            _voidMatCache.Clear();

            foreach (var kv in _specterMatCache)
                DestroyCachedObject(kv.Value);
            _specterMatCache.Clear();

            foreach (var kv in _glowMatCache)
                DestroyCachedObject(kv.Value);
            _glowMatCache.Clear();

            if (_specterFallbackLitMat != null)
            {
                DestroyCachedObject(_specterFallbackLitMat);
                _specterFallbackLitMat = null;
            }

            if (_sharedQuadMesh != null)
            {
                DestroyCachedObject(_sharedQuadMesh);
                _sharedQuadMesh = null;
            }

            _voidTexCache.Clear();
            _voidSpriteShader = null;
            _cachedShader = null;
        }

        private static void DestroyCachedObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        internal sealed class VoidQuadLayer
        {
            public GameObject Go;
            public Transform T;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb;

            public void SetColor(Color c)
            {
                if (Mr == null) return;
                if (c.a <= 0.004f)
                {
                    if (Mr.enabled) Mr.enabled = false;
                    return;
                }
                if (!Mr.enabled) Mr.enabled = true;
                Mpb.SetColor(BaseColorId, c);
                Mpb.SetColor(ColorId, c);
                Mr.SetPropertyBlock(Mpb);
            }
        }

        private static Mesh GetSharedQuadMesh()
        {
            if (_sharedQuadMesh != null) return _sharedQuadMesh;
            var mesh = new Mesh
            {
                name = "ClonePath_VoidSharedQuad",
                hideFlags = HideFlags.HideAndDontSave
            };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.normals = new[]
            {
                Vector3.back,
                Vector3.back,
                Vector3.back,
                Vector3.back
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            _sharedQuadMesh = mesh;
            return _sharedQuadMesh;
        }

        private static Texture2D LoadVoidTexture(string fileName)
        {
            if (_voidTexCache.TryGetValue(fileName, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(VoidResPrefix + fileName);
            _voidTexCache[fileName] = tex;
            return tex;
        }

        private static Material GetVoidSpriteMaterial(string fileName, bool additive)
        {
            string key = additive ? fileName + "|add" : fileName + "|alpha";
            if (_voidMatCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            if (_voidSpriteShader == null)
            {
                _voidSpriteShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Transparent");
            }

            var tex = LoadVoidTexture(fileName);
            var mat = new Material(_voidSpriteShader)
            {
                name = "Mat_VoidPathVfx_" + key,
                hideFlags = HideFlags.HideAndDontSave
            };

            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);

            if (additive)
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_BLENDMODE_ADD");
            }
            else
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.DisableKeyword("_BLENDMODE_ADD");
                mat.DisableKeyword("_BLENDMODE_ADDITIVE");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = additive ? 3120 : 3080;
            _voidMatCache[key] = mat;
            return mat;
        }

        private static VoidQuadLayer CreateVoidQuadLayer(Transform parent, string name, string textureName, bool additive, Vector3 localScale, Color initialColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedQuadMesh();

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetVoidSpriteMaterial(textureName, additive);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            var layer = new VoidQuadLayer
            {
                Go = go,
                T = go.transform,
                Mr = mr,
                Mpb = new MaterialPropertyBlock()
            };
            layer.SetColor(initialColor);
            return layer;
        }

        private static Quaternion GetBillboardRotation(Vector3 pos)
        {
            var cam = Camera.main;
            if (cam == null) return Quaternion.identity;
            Vector3 toCam = cam.transform.position - pos;
            if (toCam.sqrMagnitude < 0.0001f) return cam.transform.rotation;
            return Quaternion.LookRotation(-toCam.normalized, cam.transform.up);
        }

        private static Quaternion GetVerticalBillboardRotation(Vector3 pos)
        {
            var cam = Camera.main;
            if (cam == null) return Quaternion.identity;
            Vector3 toCam = cam.transform.position - pos;
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 0.0001f) return Quaternion.identity;
            return Quaternion.LookRotation(-toCam.normalized, Vector3.up);
        }

        private sealed class VoidSpecterGraphCleanup : MonoBehaviour
        {
            public PlayableGraph Graph;
            public bool HasGraph;

            private void OnDestroy()
            {
                if (HasGraph && Graph.IsValid())
                    Graph.Destroy();
                HasGraph = false;
            }
        }

        public sealed class VoidSpecterVisualHandle
        {
            public GameObject Root;
            public Transform ScythePivot;
            public Transform CoreBody;
            public float Age;
            public float AttackSpinTimer;

            private VoidQuadLayer _bodyLayer;
            private VoidQuadLayer _auraLayer;
            private VoidQuadLayer _scytheLayer;
            private VoidQuadLayer _strikeCrossLayer;
            private VoidQuadLayer _groundHaloLayer;

            private Transform _modelRoot;
            private Vector3 _modelBaseLocalPos;
            private Quaternion _modelBaseLocalRot = Quaternion.identity;
            private List<Renderer> _modelRenderers;
            private MaterialPropertyBlock _modelMpb;

            private Transform _wingPivot;
            private Vector3 _wingBaseScale = Vector3.one;
            private Renderer[] _wingRenderers;
            private MaterialPropertyBlock _wingMpb;

            private Transform _castingOrbPivot;
            private Vector3 _castingOrbBaseScale = Vector3.one;
            private Renderer[] _castingOrbRenderers;
            private MaterialPropertyBlock _castingOrbMpb;

            private Animation _legacyAnim;
            private string _idleClipName;
            private string _walkClipName;
            private string _skillClipName;
            private string _attackClipName;
            private string _currentLocomotionState;
            private float _castClipTimer;
            private float _castFlareTimer;
            private float _walkGraceTimer;
            private Vector3 _lastGroundPos;
            private bool _hasLastGroundPos;

            private bool _hasPlayableGraph;
            private PlayableGraph _playableGraph;
            private AnimationMixerPlayable _playableMixer;
            private AnimationClipPlayable[] _playableClips;
            private bool[] _playableHasClip;
            private float[] _playableDurs;
            private float[] _playableWeights;
            private float _idleClock;
            private float _walkClock;
            private float _castClock;
            private VoidSpecterGraphCleanup _graphCleanup;

            internal void BindVoidLayers(VoidQuadLayer body, VoidQuadLayer aura, VoidQuadLayer scythe, VoidQuadLayer strikeCross, VoidQuadLayer groundHalo)
            {
                _bodyLayer = body;
                _auraLayer = aura;
                _scytheLayer = scythe;
                _strikeCrossLayer = strikeCross;
                _groundHaloLayer = groundHalo;
            }

            internal void Bind3DVisuals(
                Vector3 initialGroundPos,
                Transform modelRoot,
                List<Renderer> modelRenderers,
                Transform wingPivot,
                Renderer[] wingRenderers,
                Transform castingOrbPivot,
                Renderer[] castingOrbRenderers,
                string loadedModelPath)
            {
                _lastGroundPos = initialGroundPos;
                _hasLastGroundPos = true;

                _modelRoot = modelRoot;
                if (_modelRoot != null)
                {
                    _modelBaseLocalPos = _modelRoot.localPosition;
                    _modelBaseLocalRot = _modelRoot.localRotation;
                }
                _modelRenderers = modelRenderers;
                if (_modelRenderers != null && _modelRenderers.Count > 0)
                    _modelMpb = new MaterialPropertyBlock();

                _wingPivot = wingPivot;
                if (_wingPivot != null)
                    _wingBaseScale = _wingPivot.localScale;
                _wingRenderers = wingRenderers;
                if (_wingRenderers != null && _wingRenderers.Length > 0)
                    _wingMpb = new MaterialPropertyBlock();

                _castingOrbPivot = castingOrbPivot;
                if (_castingOrbPivot != null)
                    _castingOrbBaseScale = _castingOrbPivot.localScale;
                _castingOrbRenderers = castingOrbRenderers;
                if (_castingOrbRenderers != null && _castingOrbRenderers.Length > 0)
                    _castingOrbMpb = new MaterialPropertyBlock();

                if (_modelRoot != null)
                    Initialize3DAnimation(_modelRoot.gameObject, loadedModelPath);
            }

            private void Initialize3DAnimation(GameObject modelInst, string loadedModelPath)
            {
                var anim = modelInst.GetComponent<Animation>() ?? modelInst.GetComponentInChildren<Animation>(true);
                if (anim != null)
                {
                    _legacyAnim = anim;
                    _legacyAnim.playAutomatically = false;
                    _legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;

                    string firstClip = null;
                    string runFallback = null;
                    string flyFallback = null;

                    foreach (AnimationState st in _legacyAnim)
                    {
                        if (st == null || string.IsNullOrEmpty(st.name)) continue;
                        string raw = st.name;
                        if (firstClip == null) firstClip = raw;

                        int bar = raw.LastIndexOf('|');
                        string shortName = bar >= 0 ? raw.Substring(bar + 1) : raw;
                        if (shortName.EndsWith(".001", StringComparison.Ordinal))
                            shortName = shortName.Substring(0, shortName.Length - 4);
                        shortName = shortName.Trim();

                        if (string.Equals(shortName, "Idle", StringComparison.OrdinalIgnoreCase) && _idleClipName == null)
                            _idleClipName = raw;
                        else if (string.Equals(shortName, "Walk", StringComparison.OrdinalIgnoreCase) && _walkClipName == null)
                            _walkClipName = raw;
                        else if (string.Equals(shortName, "Run", StringComparison.OrdinalIgnoreCase) && runFallback == null)
                            runFallback = raw;
                        else if (string.Equals(shortName, "Fly", StringComparison.OrdinalIgnoreCase) && flyFallback == null)
                            flyFallback = raw;
                        else if ((string.Equals(shortName, "Skill", StringComparison.OrdinalIgnoreCase)
                                  || string.Equals(shortName, "Skill1", StringComparison.OrdinalIgnoreCase)
                                  || string.Equals(shortName, "Cast", StringComparison.OrdinalIgnoreCase))
                                 && _skillClipName == null)
                            _skillClipName = raw;
                        else if (string.Equals(shortName, "Attack", StringComparison.OrdinalIgnoreCase) && _attackClipName == null)
                            _attackClipName = raw;
                    }

                    if (_walkClipName == null)
                        _walkClipName = runFallback ?? flyFallback;

                    string modelId = ExtractModelIdFromPath(loadedModelPath);
                    if (!string.IsNullOrEmpty(modelId))
                    {
                        var authoredIdle = Resources.Load<AnimationClip>("Animations/Monsters/Idle_Authored_" + modelId);
                        if (authoredIdle != null && authoredIdle.legacy)
                        {
                            const string authoredKey = "Idle_Authored";
                            if (_legacyAnim[authoredKey] == null)
                                _legacyAnim.AddClip(authoredIdle, authoredKey);
                            if (_legacyAnim[authoredKey] != null)
                            {
                                _legacyAnim[authoredKey].wrapMode = WrapMode.Loop;
                                _idleClipName = authoredKey;
                            }
                        }
                    }

                    if (_idleClipName == null)
                        _idleClipName = firstClip;

                    ConfigureLegacyWrapMode(_idleClipName, WrapMode.Loop);
                    ConfigureLegacyWrapMode(_walkClipName, WrapMode.Loop);
                    ConfigureLegacyWrapMode(_skillClipName, WrapMode.Once);
                    ConfigureLegacyWrapMode(_attackClipName, WrapMode.Once);

                    if (!string.IsNullOrEmpty(_idleClipName))
                    {
                        _legacyAnim.Play(_idleClipName, PlayMode.StopAll);
                        _currentLocomotionState = "Idle";
                    }
                    return;
                }

                var animator = modelInst.GetComponent<Animator>() ?? modelInst.GetComponentInChildren<Animator>(true);
                if (animator != null && !string.IsNullOrEmpty(loadedModelPath))
                    TryInitializePlayableGraph(animator, loadedModelPath);
            }

            private void ConfigureLegacyWrapMode(string clipKey, WrapMode mode)
            {
                if (_legacyAnim == null || string.IsNullOrEmpty(clipKey)) return;
                var st = _legacyAnim[clipKey];
                if (st != null) st.wrapMode = mode;
            }

            private void TryInitializePlayableGraph(Animator animator, string loadedModelPath)
            {
                var clips = new AnimationClip[3]; // 0 = Idle, 1 = Walk, 2 = Cast (Skill/Attack)
                if (loadedModelPath.IndexOf("Class_18_EspectroFase", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    clips[0] = LoadNonLegacyClip("Animations/Hero/ClassAnim_Stance_PsionicLevitate_F")
                               ?? LoadNonLegacyClip("Animations/Hero/Idle_Authored_espectro_fase");
                    clips[1] = LoadNonLegacyClip("Animations/Hero/ANDARDOHEROI1") ?? clips[0];
                    clips[2] = LoadNonLegacyClip("Animations/Hero/CastAnim_NeonPhantomDance_Release_F")
                               ?? LoadNonLegacyClip("Animations/Hero/magiasummoner");
                }
                else
                {
                    var raw = Resources.LoadAll<AnimationClip>(loadedModelPath);
                    if (raw != null)
                    {
                        AnimationClip attackClip = null;
                        AnimationClip skillClip = null;
                        for (int i = 0; i < raw.Length; i++)
                        {
                            var c = raw[i];
                            if (c == null || c.legacy) continue;
                            string n = c.name ?? string.Empty;
                            int bar = n.LastIndexOf('|');
                            string shortName = bar >= 0 ? n.Substring(bar + 1) : n;
                            if (clips[0] == null && shortName.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0)
                                clips[0] = c;
                            else if (clips[1] == null && (shortName.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0
                                                          || shortName.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0
                                                          || shortName.IndexOf("Fly", StringComparison.OrdinalIgnoreCase) >= 0))
                                clips[1] = c;
                            else if (skillClip == null && shortName.IndexOf("Skill", StringComparison.OrdinalIgnoreCase) >= 0)
                                skillClip = c;
                            else if (attackClip == null && shortName.IndexOf("Attack", StringComparison.OrdinalIgnoreCase) >= 0)
                                attackClip = c;
                        }
                        clips[2] = skillClip ?? attackClip;
                    }
                }

                int validCount = 0;
                for (int i = 0; i < clips.Length; i++)
                    if (clips[i] != null) validCount++;
                if (validCount == 0) return;

                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.runtimeAnimatorController = null;

                _playableGraph = PlayableGraph.Create("VoidSpecter3D");
                _playableGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(_playableGraph, "VoidSpecter", animator);
                _playableMixer = AnimationMixerPlayable.Create(_playableGraph, 3);
                output.SetSourcePlayable(_playableMixer);

                _playableClips = new AnimationClipPlayable[3];
                _playableHasClip = new bool[3];
                _playableDurs = new float[3];
                _playableWeights = new float[3];

                int defaultSlot = clips[0] != null ? 0 : (clips[1] != null ? 1 : 2);
                for (int i = 0; i < 3; i++)
                {
                    if (clips[i] == null) continue;
                    var p = AnimationClipPlayable.Create(_playableGraph, clips[i]);
                    p.SetApplyFootIK(false);
                    _playableGraph.Connect(p, 0, _playableMixer, i);
                    float w = i == defaultSlot ? 1f : 0f;
                    _playableMixer.SetInputWeight(i, w);
                    _playableClips[i] = p;
                    _playableHasClip[i] = true;
                    _playableDurs[i] = Mathf.Max(0.20f, clips[i].length);
                    _playableWeights[i] = w;
                }

                _playableGraph.Play();
                _playableGraph.Evaluate(0f);
                _hasPlayableGraph = true;

                if (Root != null)
                {
                    _graphCleanup = Root.GetComponent<VoidSpecterGraphCleanup>() ?? Root.AddComponent<VoidSpecterGraphCleanup>();
                    _graphCleanup.Graph = _playableGraph;
                    _graphCleanup.HasGraph = true;
                }
            }

            private static AnimationClip LoadNonLegacyClip(string resourcePath)
            {
                var c = Resources.Load<AnimationClip>(resourcePath);
                if (c != null && !c.legacy) return c;
                var all = Resources.LoadAll<AnimationClip>(resourcePath);
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != null && !all[i].legacy)
                            return all[i];
                    }
                }
                return null;
            }

            public Vector3 GetCastOriginWorldPos()
            {
                return (Root != null ? Root.transform.position : Vector3.zero)
                    + Vector3.up * 0.25f
                    + (Root != null ? Root.transform.forward : Vector3.forward) * 0.55f;
            }

            public void TriggerPowerCast(Vector3 targetPos)
            {
                if (Root != null)
                {
                    Vector3 flatDir = targetPos - Root.transform.position;
                    flatDir.y = 0f;
                    if (flatDir.sqrMagnitude > 0.0025f)
                        Root.transform.rotation = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                }

                TriggerAttackSlash();
                _castFlareTimer = 0.48f;

                if (_legacyAnim != null)
                {
                    string castClip = _skillClipName ?? _attackClipName;
                    if (!string.IsNullOrEmpty(castClip))
                    {
                        var st = _legacyAnim[castClip];
                        if (st != null)
                        {
                            st.wrapMode = WrapMode.Once;
                            st.speed = 1.25f;
                            st.time = 0f;
                            _castClipTimer = Mathf.Clamp(st.length / 1.25f, 0.35f, 0.90f);
                            if (st.enabled && _legacyAnim.IsPlaying(castClip))
                                st.time = 0f;
                            else
                                _legacyAnim.CrossFade(castClip, 0.08f, PlayMode.StopAll);
                        }
                        else
                        {
                            _castClipTimer = 0.55f;
                            _legacyAnim.CrossFade(castClip, 0.08f, PlayMode.StopAll);
                        }
                        _currentLocomotionState = null;
                    }
                }
                else if (_hasPlayableGraph && _playableHasClip != null && _playableHasClip[2])
                {
                    _castClock = 0f;
                    _castClipTimer = Mathf.Clamp(_playableDurs[2] / 1.25f, 0.35f, 0.90f);
                }
            }

            private void UpdateSpecterAnimation(bool isMoving, float speedMps, float dt)
            {
                if (_legacyAnim != null)
                {
                    if (_castClipTimer > 0f)
                    {
                        _castClipTimer = Mathf.Max(0f, _castClipTimer - dt);
                        if (_castClipTimer > 0f)
                            return;
                    }

                    string desiredState = isMoving ? "Walk" : "Idle";
                    string clipKey = isMoving ? (_walkClipName ?? _idleClipName) : (_idleClipName ?? _walkClipName);
                    if (string.IsNullOrEmpty(clipKey)) return;

                    if (!string.Equals(_currentLocomotionState, desiredState, StringComparison.OrdinalIgnoreCase)
                        || !_legacyAnim.isPlaying)
                    {
                        var st = _legacyAnim[clipKey];
                        if (st != null)
                        {
                            st.wrapMode = WrapMode.Loop;
                            st.speed = isMoving ? Mathf.Clamp(speedMps / 4.2f, 0.85f, 1.45f) : 1.0f;
                        }
                        _legacyAnim.CrossFade(clipKey, 0.16f, PlayMode.StopAll);
                        _currentLocomotionState = desiredState;
                    }
                    else if (isMoving)
                    {
                        var st = _legacyAnim[clipKey];
                        if (st != null)
                            st.speed = Mathf.Clamp(speedMps / 4.2f, 0.85f, 1.45f);
                    }
                    return;
                }

                if (_hasPlayableGraph && _playableGraph.IsValid())
                {
                    int targetSlot = 0;
                    if (_castClipTimer > 0f)
                    {
                        _castClipTimer = Mathf.Max(0f, _castClipTimer - dt);
                        if (_castClipTimer > 0f && _playableHasClip[2])
                            targetSlot = 2;
                        else
                            targetSlot = isMoving && _playableHasClip[1] ? 1 : 0;
                    }
                    else if (isMoving && _playableHasClip[1])
                    {
                        targetSlot = 1;
                    }

                    if (!_playableHasClip[targetSlot])
                        targetSlot = _playableHasClip[0] ? 0 : (_playableHasClip[1] ? 1 : 2);

                    _idleClock += dt;
                    _walkClock += dt * (isMoving ? Mathf.Clamp(speedMps / 4.2f, 0.85f, 1.45f) : 1f);
                    _castClock += dt * 1.25f;

                    float blendK = Mathf.Clamp01(dt * 12f);
                    float wSum = 0f;
                    for (int i = 0; i < 3; i++)
                    {
                        if (!_playableHasClip[i])
                        {
                            _playableWeights[i] = 0f;
                            continue;
                        }
                        float goal = i == targetSlot ? 1f : 0f;
                        _playableWeights[i] = Mathf.Lerp(_playableWeights[i], goal, blendK);
                        wSum += _playableWeights[i];

                        double t = i == 0
                            ? (_idleClock % _playableDurs[0])
                            : (i == 1 ? (_walkClock % _playableDurs[1]) : Mathf.Min(_castClock, _playableDurs[2]));
                        _playableClips[i].SetTime(t);
                    }
                    if (wSum > 0.0001f)
                    {
                        for (int i = 0; i < 3; i++)
                            _playableMixer.SetInputWeight(i, _playableWeights[i] / wSum);
                    }
                    _playableGraph.Evaluate(0f);
                }
            }

            public void Update(Vector3 worldPos, Vector3 lookTarget, float dt)
            {
                if (Root == null) return;
                if (dt < 0f) dt = 0f;
                Age += dt;

                float attackNorm = Mathf.Clamp01(AttackSpinTimer / 0.42f);
                AttackSpinTimer = Mathf.Max(0f, AttackSpinTimer - dt);

                float flareNorm = Mathf.Clamp01(_castFlareTimer / 0.48f);
                _castFlareTimer = Mathf.Max(0f, _castFlareTimer - dt);

                float rawSpeed = 0f;
                if (_hasLastGroundPos && dt > 0.0001f)
                {
                    Vector3 delta = worldPos - _lastGroundPos;
                    delta.y = 0f;
                    rawSpeed = delta.magnitude / dt;
                }
                _lastGroundPos = worldPos;
                _hasLastGroundPos = true;

                if (rawSpeed > 0.8f)
                    _walkGraceTimer = 0.09f;
                else if (_walkGraceTimer > 0f)
                    _walkGraceTimer = Mathf.Max(0f, _walkGraceTimer - dt);
                bool isMoving = rawSpeed > 0.8f || _walkGraceTimer > 0f;

                Vector3 flatDir = lookTarget - worldPos;
                flatDir.y = 0f;
                Vector3 fwd = flatDir.sqrMagnitude > 0.0025f ? flatDir.normalized : Root.transform.forward;
                if (flatDir.sqrMagnitude > 0.0025f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(fwd, Vector3.up);
                    Root.transform.rotation = Quaternion.Slerp(Root.transform.rotation, targetRot, Mathf.Clamp01(dt * 10f));
                }

                float hover = 1.16f + Mathf.Sin(Age * 3.1f) * 0.14f;
                float lunge = Mathf.Sin(attackNorm * Mathf.PI) * (_modelRoot != null ? 0.28f : 0.55f);
                Vector3 centerPos = new Vector3(worldPos.x, worldPos.y + hover, worldPos.z) + fwd * lunge;
                Root.transform.position = centerPos;

                if (_modelRoot != null)
                {
                    _modelRoot.localPosition = _modelBaseLocalPos;
                    float targetLeanX = isMoving ? 7.5f : (flareNorm > 0.01f ? -6.0f * Mathf.Sin(flareNorm * Mathf.PI) : 0f);
                    Quaternion desiredModelRot = _modelBaseLocalRot * Quaternion.Euler(targetLeanX, 0f, 0f);
                    _modelRoot.localRotation = Quaternion.Slerp(_modelRoot.localRotation, desiredModelRot, Mathf.Clamp01(dt * 10f));
                }

                UpdateSpecterAnimation(isMoving, rawSpeed, dt);

                Quaternion bbRot = GetVerticalBillboardRotation(centerPos);
                var cam = Camera.main;
                Vector3 awayFromCam = cam != null ? (centerPos - cam.transform.position).normalized : Vector3.forward;
                awayFromCam.y = 0f;
                if (awayFromCam.sqrMagnitude > 0.0001f) awayFromCam.Normalize();

                float swayZ = Mathf.Sin(Age * 2.8f) * 5.5f + Mathf.Sin(attackNorm * Mathf.PI) * 14f;
                float fadeIn = Mathf.Clamp01(Age / 0.25f);
                float castFlash = Mathf.Max(attackNorm, flareNorm);

                if (_modelRenderers != null && _modelRenderers.Count > 0 && _modelMpb != null)
                {
                    float emPulse = 0.75f + 0.25f * Mathf.Sin(Age * 4.2f);
                    float flareBoost = Mathf.Sin(castFlash * Mathf.PI);
                    Color specEm = Color.Lerp(
                        new Color(0.18f, 0.14f, 0.38f, 1f) * emPulse,
                        new Color(0.45f, 0.90f, 1.25f, 1f),
                        flareBoost * 0.78f);
                    for (int i = 0; i < _modelRenderers.Count; i++)
                    {
                        var mr = _modelRenderers[i];
                        if (mr == null) continue;
                        var mat = mr.sharedMaterial;
                        if (mat != null && mat.HasProperty(EmissionColorId))
                        {
                            _modelMpb.Clear();
                            _modelMpb.SetColor(EmissionColorId, specEm);
                            mr.SetPropertyBlock(_modelMpb);
                        }
                    }
                }

                if (_wingPivot != null)
                {
                    float wingFlap = 1f + Mathf.Sin(Age * 3.8f) * 0.06f + Mathf.Sin(castFlash * Mathf.PI) * 0.18f;
                    _wingPivot.localScale = new Vector3(_wingBaseScale.x * wingFlap, _wingBaseScale.y * (1f + castFlash * 0.08f), _wingBaseScale.z);
                    _wingPivot.localRotation = Quaternion.Euler(Mathf.Sin(Age * 3.2f) * 4.5f, 0f, 0f);
                    if (_wingRenderers != null && _wingMpb != null)
                    {
                        float wAlpha = fadeIn * (0.64f + castFlash * 0.28f);
                        Color wCol = Color.Lerp(new Color(0.42f, 0.16f, 0.90f, 1f), new Color(0.32f, 0.92f, 1.0f, 1f), castFlash * 0.65f);
                        wCol.a = wAlpha;
                        Color wRim = Color.Lerp(new Color(0.68f, 0.36f, 1.0f, 1f), new Color(0.44f, 1.0f, 0.92f, 1f), castFlash) * (1.45f + castFlash * 1.45f);
                        for (int i = 0; i < _wingRenderers.Length; i++)
                        {
                            var wr = _wingRenderers[i];
                            if (wr == null) continue;
                            _wingMpb.Clear();
                            _wingMpb.SetColor(ColorId, wCol);
                            _wingMpb.SetColor(BaseColorId, wCol);
                            _wingMpb.SetColor(RimColorId, wRim);
                            _wingMpb.SetFloat(EmissionPowerId, 1.75f + castFlash * 1.85f);
                            _wingMpb.SetFloat(AlphaId, wAlpha);
                            wr.SetPropertyBlock(_wingMpb);
                        }
                    }
                }

                if (_castingOrbPivot != null)
                {
                    float orbFlare = Mathf.Sin(castFlash * Mathf.PI);
                    float orbPulse = 1f + Mathf.Sin(Age * 6.0f) * 0.08f + orbFlare * 0.65f;
                    _castingOrbPivot.localScale = _castingOrbBaseScale * orbPulse;
                    _castingOrbPivot.localPosition = new Vector3(
                        Mathf.Sin(Age * 2.4f) * 0.045f,
                        0.25f + Mathf.Sin(Age * 4.5f) * 0.04f,
                        0.55f + orbFlare * 0.14f);
                    _castingOrbPivot.Rotate(new Vector3(38f, 145f + orbFlare * 260f, 24f) * dt, Space.Self);
                    if (_castingOrbRenderers != null && _castingOrbMpb != null)
                    {
                        float orbAlpha = fadeIn * (0.85f + orbFlare * 0.15f);
                        Color orbCol = Color.Lerp(new Color(0.48f, 0.18f, 0.98f, 0.95f), new Color(0.32f, 0.96f, 1.0f, 1f), orbFlare * 0.78f);
                        orbCol.a = orbAlpha;
                        Color orbRim = Color.Lerp(new Color(0.68f, 0.38f, 1.0f, 1f), new Color(0.55f, 1.0f, 0.90f, 1f), orbFlare) * (1.8f + orbFlare * 2.2f);
                        for (int i = 0; i < _castingOrbRenderers.Length; i++)
                        {
                            var orbRen = _castingOrbRenderers[i];
                            if (orbRen == null) continue;
                            _castingOrbMpb.Clear();
                            _castingOrbMpb.SetColor(ColorId, orbCol);
                            _castingOrbMpb.SetColor(BaseColorId, orbCol);
                            _castingOrbMpb.SetColor(RimColorId, orbRim);
                            _castingOrbMpb.SetFloat(EmissionPowerId, 2.0f + orbFlare * 2.4f);
                            _castingOrbMpb.SetFloat(AlphaId, orbAlpha);
                            orbRen.SetPropertyBlock(_castingOrbMpb);
                        }
                    }
                }

                if (_bodyLayer != null)
                {
                    if (CoreBody != null)
                    {
                        float pulse = 1f + Mathf.Sin(Age * 5.6f) * 0.055f + attackNorm * 0.14f;
                        CoreBody.localScale = new Vector3(2.15f * pulse, 2.35f * pulse, 1f);
                        CoreBody.position = centerPos;
                        CoreBody.rotation = bbRot * Quaternion.Euler(0f, 0f, swayZ);
                    }
                    _bodyLayer.SetColor(new Color(1f, 0.96f, 1f, fadeIn * 0.98f));
                }

                if (_auraLayer != null)
                {
                    float auraPulse = 1f + Mathf.Sin(Age * 4.4f) * 0.12f + castFlash * 0.25f;
                    _auraLayer.T.position = centerPos + awayFromCam * (_modelRoot != null ? 0.22f : 0.10f);
                    _auraLayer.T.rotation = bbRot * Quaternion.Euler(0f, 0f, Age * 24f);
                    float baseAura = _modelRoot != null ? 2.55f : 2.85f;
                    _auraLayer.T.localScale = new Vector3(baseAura * auraPulse, baseAura * auraPulse, 1f);
                    float auraBaseAlpha = _modelRoot != null ? 0.34f : 0.46f;
                    float auraAlpha = fadeIn * (auraBaseAlpha + 0.14f * Mathf.Sin(Age * 5.0f) + 0.26f * castFlash);
                    _auraLayer.SetColor(new Color(0.74f, 0.42f, 1.0f, auraAlpha));
                }

                if (ScythePivot != null)
                {
                    float spinSpeed = castFlash > 0f ? 760f : 140f;
                    ScythePivot.Rotate(Vector3.up, spinSpeed * dt, Space.Self);
                }

                if (_scytheLayer != null)
                {
                    float slashBoost = Mathf.Sin(castFlash * Mathf.PI);
                    float scytheScale = _modelRoot != null
                        ? Mathf.Lerp(1.20f, 2.65f, slashBoost)
                        : Mathf.Lerp(1.65f, 2.85f, slashBoost);
                    _scytheLayer.T.localPosition = new Vector3(0f, 0.08f, 0.42f);
                    _scytheLayer.T.localRotation = Quaternion.Euler(78f, 0f, 0f);
                    _scytheLayer.T.localScale = new Vector3(scytheScale, scytheScale, 1f);
                    float idleAlpha = _modelRoot != null ? 0.06f : 0.36f;
                    float scytheAlpha = fadeIn * Mathf.Lerp(idleAlpha, 0.96f, slashBoost);
                    Color scytheCol = Color.Lerp(new Color(0.76f, 0.30f, 1.0f, 1f), new Color(0.36f, 0.96f, 1.0f, 1f), slashBoost);
                    scytheCol.a = scytheAlpha;
                    _scytheLayer.SetColor(scytheCol);
                }

                if (_strikeCrossLayer != null)
                {
                    if (castFlash > 0.01f)
                    {
                        float k = 1f - castFlash;
                        float crossScale = Mathf.Lerp(0.85f, 2.75f, 1f - (1f - k) * (1f - k));
                        _strikeCrossLayer.T.position = GetCastOriginWorldPos() - awayFromCam * 0.10f;
                        _strikeCrossLayer.T.rotation = GetBillboardRotation(_strikeCrossLayer.T.position) * Quaternion.Euler(0f, 0f, k * 28f);
                        _strikeCrossLayer.T.localScale = new Vector3(crossScale, crossScale, 1f);
                        float crossAlpha = Mathf.Sin(castFlash * Mathf.PI) * 0.98f;
                        _strikeCrossLayer.SetColor(new Color(0.78f, 0.56f, 1.0f, crossAlpha));
                    }
                    else
                    {
                        _strikeCrossLayer.SetColor(new Color(1f, 1f, 1f, 0f));
                    }
                }

                if (_groundHaloLayer != null)
                {
                    _groundHaloLayer.T.position = new Vector3(worldPos.x, worldPos.y + 0.06f, worldPos.z);
                    _groundHaloLayer.T.rotation = Quaternion.Euler(90f, Age * 44f, 0f);
                    float haloSc = 2.45f + Mathf.Sin(Age * 3.4f) * 0.16f + castFlash * 0.35f;
                    _groundHaloLayer.T.localScale = new Vector3(haloSc, haloSc, 1f);
                    _groundHaloLayer.SetColor(new Color(0.78f, 0.38f, 1.0f, fadeIn * (0.62f + castFlash * 0.32f)));
                }
            }

            public void TriggerAttackSlash()
            {
                AttackSpinTimer = 0.42f;
            }

            public void Destroy()
            {
                if (_hasPlayableGraph)
                {
                    if (_playableGraph.IsValid())
                        _playableGraph.Destroy();
                    _hasPlayableGraph = false;
                }
                if (_graphCleanup != null)
                    _graphCleanup.HasGraph = false;

                if (Root != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(Root);
                    else UnityEngine.Object.DestroyImmediate(Root);
                    Root = null;
                }
            }
        }

        private sealed class TimedVisualRunner : MonoBehaviour
        {
            public float Duration = 2f;
            public float SpinSpeedY = 90f;
            public float SpinSpeedTilt = 0f;
            public float ExpandFromScale = 1f;
            public float ExpandToScale = 1f;
            public Transform FollowTarget;
            public Vector3 FollowOffset;
            public Transform SecondaryRing;
            public Transform MeteorBody;
            public Vector3 MeteorStart;
            public Vector3 MeteorEnd;
            private float _elapsed;

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.05f, Duration));

                if (FollowTarget != null)
                    transform.position = FollowTarget.position + FollowOffset;

                if (Mathf.Abs(SpinSpeedY) > 0.01f)
                    transform.Rotate(Vector3.up, SpinSpeedY * Time.deltaTime, Space.World);

                if (SecondaryRing != null && Mathf.Abs(SpinSpeedTilt) > 0.01f)
                    SecondaryRing.Rotate(Vector3.forward, SpinSpeedTilt * Time.deltaTime, Space.Self);

                if (!Mathf.Approximately(ExpandFromScale, ExpandToScale))
                {
                    float eased = 1f - (1f - t) * (1f - t);
                    float sc = Mathf.Lerp(ExpandFromScale, ExpandToScale, eased);
                    transform.localScale = Vector3.one * sc;
                }

                if (MeteorBody != null)
                {
                    float dropT = Mathf.Clamp01(_elapsed / Mathf.Max(0.08f, Duration * 0.62f));
                    float accel = dropT * dropT;
                    MeteorBody.position = Vector3.Lerp(MeteorStart, MeteorEnd, accel);
                    MeteorBody.Rotate(new Vector3(240f, 380f, 190f) * Time.deltaTime, Space.Self);
                }

                if (_elapsed >= Duration)
                    Destroy(gameObject);
            }
        }

        private static Shader _cachedShader;

        private static Material CreateGlowMaterial(Color color, bool additive = true)
        {
            var key = new GlowMatKey(color, additive);
            if (_glowMatCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            if (_cachedShader == null)
            {
                _cachedShader = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Color");
            }
            var mat = new Material(_cachedShader)
            {
                name = additive ? "Mat_ClonePathGlow_Add" : "Mat_ClonePathGlow_Solid",
                hideFlags = HideFlags.HideAndDontSave
            };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (additive)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // URP Additive
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_BLENDMODE_ADD");
                mat.renderQueue = 3100;
            }
            _glowMatCache[key] = mat;
            return mat;
        }

        private static GameObject CreateNoColliderPrimitive(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Color color, bool additive = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = CreateGlowMaterial(color, additive);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        private static LineRenderer CreateOrbitRing(Transform parent, string name, float radius, float width, Color color, int segments = 40, Vector3? tiltEuler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (tiltEuler.HasValue) go.transform.localEulerAngles = tiltEuler.Value;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = CreateGlowMaterial(color, true);
            lr.startColor = color;
            lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            return lr;
        }

        private sealed class VoidSingularityRunner : MonoBehaviour
        {
            public float Duration = 4.2f;
            public float PullRadius = 5.0f;
            public bool IsUltimate;
            public Vector3 GroundPos;
            public VoidQuadLayer EventHorizon;
            public VoidQuadLayer AccretionDisk;
            public VoidQuadLayer LensingHalo;
            public VoidQuadLayer InfallSpirals;
            public VoidQuadLayer GroundWell;
            public VoidQuadLayer JetA;
            public VoidQuadLayer JetB;
            private float _elapsed;

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, Duration));
                float fadeIn = Mathf.Clamp01(_elapsed / 0.28f);
                float fadeOut = t > 0.84f ? Mathf.Clamp01((1f - t) / 0.16f) : 1f;
                float vis = fadeIn * fadeOut;

                Vector3 corePos = transform.position;
                Quaternion bbRot = GetBillboardRotation(corePos);
                float pulse = 1f + Mathf.Sin(_elapsed * (IsUltimate ? 6.2f : 4.6f)) * 0.07f;
                float coreSize = (IsUltimate ? 4.4f : 2.9f) * Mathf.Lerp(0.45f, 1.0f, fadeIn) * pulse;

                if (EventHorizon != null)
                {
                    EventHorizon.T.position = corePos;
                    EventHorizon.T.rotation = bbRot;
                    EventHorizon.T.localScale = new Vector3(coreSize, coreSize, 1f);
                    EventHorizon.SetColor(new Color(1f, 1f, 1f, vis));
                }

                if (AccretionDisk != null)
                {
                    float diskSize = Mathf.Min(PullRadius * 1.48f, IsUltimate ? 10.6f : 6.8f) * Mathf.Lerp(0.55f, 1.0f, fadeIn);
                    AccretionDisk.T.position = corePos;
                    AccretionDisk.T.rotation = Quaternion.Euler(74f, _elapsed * (IsUltimate ? -145f : -105f), 14f);
                    AccretionDisk.T.localScale = new Vector3(diskSize, diskSize, 1f);
                    AccretionDisk.SetColor(new Color(1f, 0.88f, 1f, vis * 0.94f));
                }

                if (LensingHalo != null)
                {
                    float lensSize = coreSize * 1.62f;
                    LensingHalo.T.position = corePos;
                    LensingHalo.T.rotation = bbRot * Quaternion.Euler(0f, 0f, _elapsed * 38f);
                    LensingHalo.T.localScale = new Vector3(lensSize, lensSize, 1f);
                    LensingHalo.SetColor(new Color(0.95f, 0.62f, 1f, vis * 0.84f));
                }

                if (InfallSpirals != null)
                {
                    float spiralSize = Mathf.Min(PullRadius * 1.38f, IsUltimate ? 9.4f : 6.2f) * (0.94f + 0.08f * Mathf.Sin(_elapsed * 5.2f));
                    InfallSpirals.T.position = corePos;
                    InfallSpirals.T.rotation = bbRot * Quaternion.Euler(0f, 0f, _elapsed * (IsUltimate ? 165f : 120f));
                    InfallSpirals.T.localScale = new Vector3(spiralSize, spiralSize, 1f);
                    InfallSpirals.SetColor(new Color(0.92f, 0.44f, 1f, vis * 0.72f));
                }

                if (GroundWell != null)
                {
                    float wellSize = Mathf.Min(PullRadius * 1.75f, IsUltimate ? 13.5f : 8.5f) * Mathf.Lerp(0.4f, 1.0f, fadeIn);
                    GroundWell.T.position = new Vector3(GroundPos.x, GroundPos.y + 0.05f, GroundPos.z);
                    GroundWell.T.rotation = Quaternion.Euler(90f, _elapsed * (IsUltimate ? -42f : -28f), 0f);
                    GroundWell.T.localScale = new Vector3(wellSize, wellSize, 1f);
                    GroundWell.SetColor(new Color(1f, 0.86f, 1f, vis * (IsUltimate ? 0.96f : 0.86f)));
                }

                if (IsUltimate && (JetA != null || JetB != null))
                {
                    float jetHeight = 14.5f * Mathf.Lerp(0.25f, 1.0f, fadeIn);
                    float jetWidth = 3.2f * (0.92f + 0.14f * Mathf.Sin(_elapsed * 9.0f));
                    float jetAlpha = vis * 0.78f;
                    Vector3 jetPos = new Vector3(GroundPos.x, GroundPos.y + jetHeight * 0.48f, GroundPos.z);
                    if (JetA != null)
                    {
                        JetA.T.position = jetPos;
                        JetA.T.rotation = Quaternion.Euler(0f, _elapsed * 32f, 0f);
                        JetA.T.localScale = new Vector3(jetWidth, jetHeight, 1f);
                        JetA.SetColor(new Color(0.96f, 0.54f, 1f, jetAlpha));
                    }
                    if (JetB != null)
                    {
                        JetB.T.position = jetPos;
                        JetB.T.rotation = Quaternion.Euler(0f, _elapsed * 32f + 90f, 0f);
                        JetB.T.localScale = new Vector3(jetWidth, jetHeight, 1f);
                        JetB.SetColor(new Color(0.96f, 0.54f, 1f, jetAlpha));
                    }
                }

                if (_elapsed >= Duration)
                    Destroy(gameObject);
            }
        }

        private sealed class VoidMeteorRunner : MonoBehaviour
        {
            public float Duration = 0.56f;
            public float Scale = 1f;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public Vector3 ImpactPos;
            public VoidQuadLayer Comet;
            public VoidQuadLayer Reticle;
            private float _elapsed;

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.05f, Duration));
                float dropT = Mathf.Clamp01(_elapsed / Mathf.Max(0.08f, Duration * 0.62f));
                float accel = dropT * dropT;
                float fadeOut = t > 0.76f ? Mathf.Clamp01((1f - t) / 0.24f) : 1f;

                if (Comet != null)
                {
                    Vector3 curPos = Vector3.Lerp(StartPos, EndPos, accel);
                    Vector3 velDir = EndPos - StartPos;
                    if (velDir.sqrMagnitude < 0.0001f) velDir = Vector3.down;
                    velDir.Normalize();

                    var cam = Camera.main;
                    Vector3 toCam = cam != null ? (cam.transform.position - curPos).normalized : Vector3.back;
                    Vector3 side = Vector3.Cross(toCam, velDir);
                    if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
                    else side.Normalize();
                    Vector3 normal = Vector3.Cross(velDir, side).normalized;

                    Comet.T.position = curPos;
                    Comet.T.rotation = Quaternion.LookRotation(normal, -velDir);
                    float cometW = 2.25f * Scale;
                    float cometH = 3.85f * Scale;
                    Comet.T.localScale = new Vector3(cometW, cometH, 1f);
                    float cometAlpha = dropT < 1f ? Mathf.Clamp01(dropT / 0.14f) : Mathf.Clamp01((1f - t) / 0.34f);
                    Comet.SetColor(new Color(1f, 0.90f, 1f, cometAlpha));
                }

                if (Reticle != null)
                {
                    Reticle.T.position = new Vector3(ImpactPos.x, ImpactPos.y + 0.05f, ImpactPos.z);
                    Reticle.T.rotation = Quaternion.Euler(90f, _elapsed * 95f, 0f);
                    float rScale = Mathf.Lerp(4.2f, 2.85f, dropT) * Scale;
                    Reticle.T.localScale = new Vector3(rScale, rScale, 1f);
                    float rAlpha = fadeOut * Mathf.Lerp(0.55f, 0.98f, dropT);
                    Reticle.SetColor(new Color(1f, 0.56f, 1f, rAlpha));
                }

                if (_elapsed >= Duration)
                    Destroy(gameObject);
            }
        }

        private static string ExtractModelIdFromPath(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return string.Empty;
            string clean = resourcePath.Replace('\\', '/').Trim();
            int slash = clean.LastIndexOf('/');
            string stem = slash >= 0 ? clean.Substring(slash + 1) : clean;
            if (stem.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                stem = stem.Substring(0, stem.Length - 4);
            return stem;
        }

        private static void StripAllColliders(GameObject go)
        {
            if (go == null) return;
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                c.enabled = false;
                if (Application.isPlaying) UnityEngine.Object.Destroy(c);
                else UnityEngine.Object.DestroyImmediate(c);
            }
        }

        private static void EncapsulateTransformedBounds(ref Bounds combined, ref bool has, Bounds localBounds, Matrix4x4 localToWorld)
        {
            Vector3 c = localBounds.center;
            Vector3 e = localBounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 pt = localToWorld.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                        if (!has)
                        {
                            combined = new Bounds(pt, Vector3.zero);
                            has = true;
                        }
                        else
                        {
                            combined.Encapsulate(pt);
                        }
                    }
                }
            }
        }

        private static bool TryComputeModelRendererBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            if (go == null) return false;
            bool has = false;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                Bounds rb = r.bounds;
                if (rb.size.sqrMagnitude < 1e-6f) continue;
                if (!has)
                {
                    bounds = rb;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(rb);
                }
            }

            if (has && bounds.size.y > 0.02f)
                return true;

            has = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                    EncapsulateTransformedBounds(ref bounds, ref has, smr.sharedMesh.bounds, r.transform.localToWorldMatrix);
                else if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                        EncapsulateTransformedBounds(ref bounds, ref has, mf.sharedMesh.bounds, r.transform.localToWorldMatrix);
                }
            }
            return has;
        }

        private static Material GetSpecterFallbackLitMaterial()
        {
            if (_specterFallbackLitMat != null) return _specterFallbackLitMat;

            Material template = Resources.Load<Material>("HD2D_PBRNormalTemplate")
                             ?? Resources.Load<Material>("HD2D_LitTemplate");
            Material mat;
            if (template != null && template.shader != null && template.shader.isSupported)
            {
                mat = new Material(template);
            }
            else
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
                mat = new Material(sh);
            }

            mat.name = "Mat_VoidSpecter_ObsidianFallback";
            mat.hideFlags = HideFlags.HideAndDontSave;
            Color col = new Color(0.22f, 0.16f, 0.36f, 1f);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, col);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, col);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.42f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.64f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 1);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Back);
            if (mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor(EmissionColorId, new Color(0.22f, 0.16f, 0.44f, 1f));
            }
            _specterFallbackLitMat = mat;
            return _specterFallbackLitMat;
        }

        private static Material GetSpecterTintedMaterial(Material source)
        {
            if (source == null || source.shader == null || !source.shader.isSupported
                || string.Equals(source.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
            {
                return GetSpecterFallbackLitMaterial();
            }

            if (_specterMatCache.TryGetValue(source, out Material cached) && cached != null)
                return cached;

            var mat = new Material(source)
            {
                name = "Mat_VoidSpecter_" + source.name,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color orig = Color.white;
            if (mat.HasProperty(BaseColorId)) orig = mat.GetColor(BaseColorId);
            else if (mat.HasProperty(ColorId)) orig = mat.GetColor(ColorId);

            Color tinted = new Color(
                Mathf.Clamp01(orig.r * 0.72f + 0.08f),
                Mathf.Clamp01(orig.g * 0.66f + 0.08f),
                Mathf.Clamp01(orig.b * 0.96f + 0.18f),
                Mathf.Clamp01(orig.a <= 0.01f ? 1f : orig.a));

            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, tinted);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, tinted);

            if (mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor(EmissionColorId, new Color(0.18f, 0.14f, 0.38f, 1f));
            }

            _specterMatCache[source] = mat;
            return mat;
        }

        private static Material GetSpecterVfxAttachmentMaterial()
        {
            Material mat = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.EnergyFresnel);
            if (mat != null && mat.shader != null && mat.shader.isSupported
                && !string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
            {
                return mat;
            }
            return CreateGlowMaterial(new Color(0.56f, 0.28f, 1.0f, 0.85f), true);
        }

        private static List<Renderer> ConfigureSpecterModelRenderers(GameObject modelInst)
        {
            var list = new List<Renderer>(4);
            if (modelInst == null) return list;

            var transforms = modelInst.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null)
                    transforms[i].gameObject.isStatic = false;
            }

            float invScale = 1f / Mathf.Max(0.02f, Mathf.Abs(modelInst.transform.lossyScale.y));
            var renderers = modelInst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;

                r.enabled = true;
                r.forceRenderingOff = false;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;

                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    Bounds lb = smr.localBounds;
                    float extent = Mathf.Max(4.8f * invScale, Mathf.Max(lb.size.x, Mathf.Max(lb.size.y, lb.size.z)) * 2.2f);
                    smr.localBounds = new Bounds(lb.center, new Vector3(extent, extent, extent));
                }

                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0)
                {
                    r.sharedMaterial = GetSpecterFallbackLitMaterial();
                }
                else
                {
                    var cloned = new Material[shared.Length];
                    for (int m = 0; m < shared.Length; m++)
                        cloned[m] = GetSpecterTintedMaterial(shared[m]);
                    r.sharedMaterials = cloned;
                }

                list.Add(r);
            }
            return list;
        }

        private static Renderer[] ConfigureSpecterVfxAttachmentRenderers(GameObject vfxGo)
        {
            if (vfxGo == null) return null;

            var transforms = vfxGo.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null)
                    transforms[i].gameObject.isStatic = false;
            }

            Material vfxMat = GetSpecterVfxAttachmentMaterial();
            var renderers = vfxGo.GetComponentsInChildren<Renderer>(true);
            var list = new List<Renderer>(renderers.Length);
            float invScale = 1f / Mathf.Max(0.02f, Mathf.Abs(vfxGo.transform.lossyScale.y));

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;

                r.enabled = true;
                r.forceRenderingOff = false;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;

                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    Bounds lb = smr.localBounds;
                    float extent = Mathf.Max(3.6f * invScale, Mathf.Max(lb.size.x, Mathf.Max(lb.size.y, lb.size.z)) * 2.0f);
                    smr.localBounds = new Bounds(lb.center, new Vector3(extent, extent, extent));
                }

                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0)
                {
                    r.sharedMaterial = vfxMat;
                }
                else
                {
                    var assigned = new Material[shared.Length];
                    for (int m = 0; m < shared.Length; m++)
                        assigned[m] = vfxMat;
                    r.sharedMaterials = assigned;
                }

                list.Add(r);
            }
            return list.ToArray();
        }

        /// <summary>Spawna o Espectro do Vazio 3D animado (modelo FBX real com asas espectrais, orbe de conjuração e camadas quad AAA do Vazio).</summary>
        public static VoidSpecterVisualHandle SpawnVoidSpecterVisual(Vector3 worldPos)
        {
            if (!Application.isPlaying) return new VoidSpecterVisualHandle();
            var root = new GameObject("ClonePath_VoidSpecter_VFX");
            Vector3 centerPos = worldPos + Vector3.up * 1.16f;
            root.transform.position = centerPos;

            GameObject modelPrefab = null;
            string loadedModelPath = null;
            string[] modelCandidates =
            {
                "Models/Monsters/monster_rift_reaper",
                "Models/Monsters/monster_shadow_inquisitor",
                "Models/NoZero/Monsters/monster_nozero_loop_wraith",
                "Models/Characters/Classes/Class_18_EspectroFase"
            };
            for (int i = 0; i < modelCandidates.Length; i++)
            {
                modelPrefab = Resources.Load<GameObject>(modelCandidates[i]);
                if (modelPrefab != null)
                {
                    loadedModelPath = modelCandidates[i];
                    break;
                }
            }

            Transform modelRoot = null;
            List<Renderer> modelRenderers = null;
            if (modelPrefab != null)
            {
                var modelInst = UnityEngine.Object.Instantiate(modelPrefab, root.transform);
                modelInst.name = "SpecterModel3D";
                modelInst.transform.localPosition = Vector3.zero;
                modelInst.transform.localRotation = Quaternion.identity;
                modelInst.transform.localScale = Vector3.one;
                StripAllColliders(modelInst);

                if (TryComputeModelRendererBounds(modelInst, out Bounds rawBounds) && rawBounds.size.y > 0.05f)
                {
                    float scaleFactor = Mathf.Clamp(1.85f / rawBounds.size.y, 0.02f, 25f);
                    modelInst.transform.localScale = Vector3.one * scaleFactor;
                }

                if (TryComputeModelRendererBounds(modelInst, out Bounds scaledBounds))
                {
                    Vector3 modelDelta = new Vector3(
                        centerPos.x - scaledBounds.center.x,
                        centerPos.y - scaledBounds.center.y,
                        centerPos.z - scaledBounds.center.z);
                    modelInst.transform.localPosition += root.transform.InverseTransformVector(modelDelta);
                }

                modelRenderers = ConfigureSpecterModelRenderers(modelInst);
                modelRoot = modelInst.transform;
            }

            Transform wingPivot = null;
            Renderer[] wingRenderers = null;
            var wingPrefab = Resources.Load<GameObject>("Models/VFX/vfx_spectral_wing_pair");
            if (wingPrefab != null)
            {
                var wingGo = new GameObject("SpectralWingPivot");
                wingPivot = wingGo.transform;
                wingPivot.SetParent(root.transform, false);
                wingPivot.localPosition = new Vector3(0f, 0.24f, -0.24f);
                wingPivot.localRotation = Quaternion.identity;

                var wingInst = UnityEngine.Object.Instantiate(wingPrefab, wingPivot);
                wingInst.name = "SpectralWings3D";
                wingInst.transform.localPosition = Vector3.zero;
                wingInst.transform.localRotation = Quaternion.identity;
                wingInst.transform.localScale = Vector3.one;
                StripAllColliders(wingInst);

                if (TryComputeModelRendererBounds(wingInst, out Bounds wingBounds))
                {
                    float maxSpan = Mathf.Max(wingBounds.size.x, wingBounds.size.y);
                    if (maxSpan > 0.01f)
                        wingInst.transform.localScale = Vector3.one * Mathf.Clamp(1.55f / maxSpan, 0.04f, 4.0f);
                    if (TryComputeModelRendererBounds(wingInst, out Bounds wingScaled))
                    {
                        Vector3 wingDelta = new Vector3(
                            wingPivot.position.x - wingScaled.center.x,
                            wingPivot.position.y - wingScaled.center.y,
                            wingPivot.position.z - wingScaled.center.z);
                        wingInst.transform.localPosition += wingPivot.InverseTransformVector(wingDelta);
                    }
                }

                wingRenderers = ConfigureSpecterVfxAttachmentRenderers(wingInst);
            }

            Transform castingOrbPivot = null;
            Renderer[] castingOrbRenderers = null;
            var orbPrefab = Resources.Load<GameObject>("Models/VFX/vfx_void_singularity_orb");
            if (orbPrefab != null)
            {
                var orbGo = new GameObject("CastingOrbPivot");
                castingOrbPivot = orbGo.transform;
                castingOrbPivot.SetParent(root.transform, false);
                castingOrbPivot.localPosition = new Vector3(0f, 0.25f, 0.55f);
                castingOrbPivot.localRotation = Quaternion.identity;

                var orbInst = UnityEngine.Object.Instantiate(orbPrefab, castingOrbPivot);
                orbInst.name = "CastingOrb3D";
                orbInst.transform.localPosition = Vector3.zero;
                orbInst.transform.localRotation = Quaternion.identity;
                orbInst.transform.localScale = Vector3.one;
                StripAllColliders(orbInst);

                if (TryComputeModelRendererBounds(orbInst, out Bounds orbBounds))
                {
                    float maxDim = Mathf.Max(orbBounds.size.x, Mathf.Max(orbBounds.size.y, orbBounds.size.z));
                    if (maxDim > 0.01f)
                        orbInst.transform.localScale = Vector3.one * Mathf.Clamp(0.36f / maxDim, 0.04f, 4.0f);
                    if (TryComputeModelRendererBounds(orbInst, out Bounds orbScaled))
                    {
                        Vector3 orbDelta = castingOrbPivot.position - orbScaled.center;
                        orbInst.transform.localPosition += castingOrbPivot.InverseTransformVector(orbDelta);
                    }
                }

                castingOrbRenderers = ConfigureSpecterVfxAttachmentRenderers(orbInst);
            }

            VoidQuadLayer bodyLayer = null;
            if (modelRoot == null)
            {
                bodyLayer = CreateVoidQuadLayer(root.transform, "WraithBody", "specter_a3_wraith_body", false, new Vector3(2.15f, 2.35f, 1f), new Color(1f, 0.96f, 1f, 0.98f));
            }

            var auraLayer = CreateVoidQuadLayer(root.transform, "WraithAura", "specter_a4_wraith_aura", true, new Vector3(2.55f, 2.55f, 1f), new Color(0.74f, 0.42f, 1f, 0.42f));

            var scythePivot = new GameObject("ScythePivot").transform;
            scythePivot.SetParent(root.transform, false);
            float initialScytheScale = modelRoot != null ? 1.20f : 1.65f;
            float initialScytheAlpha = modelRoot != null ? 0.06f : 0.40f;
            var scytheLayer = CreateVoidQuadLayer(scythePivot, "ScytheArc", "specter_a5_scythe_arc", true, new Vector3(initialScytheScale, initialScytheScale, 1f), new Color(0.76f, 0.30f, 1f, initialScytheAlpha));
            scytheLayer.T.localPosition = new Vector3(0f, 0.08f, 0.42f);
            scytheLayer.T.localRotation = Quaternion.Euler(78f, 0f, 0f);

            var strikeCrossLayer = CreateVoidQuadLayer(root.transform, "StrikeCross", "specter_b2_strike_cross", true, new Vector3(1.8f, 1.8f, 1f), new Color(1f, 1f, 1f, 0f));
            var groundHaloLayer = CreateVoidQuadLayer(root.transform, "GroundHalo", "specter_b1_ground_halo", true, new Vector3(2.45f, 2.45f, 1f), new Color(0.78f, 0.38f, 1f, 0.65f));
            groundHaloLayer.T.position = new Vector3(worldPos.x, worldPos.y + 0.06f, worldPos.z);
            groundHaloLayer.T.rotation = Quaternion.Euler(90f, 0f, 0f);

            var handle = new VoidSpecterVisualHandle
            {
                Root = root,
                ScythePivot = scythePivot,
                CoreBody = modelRoot != null ? modelRoot : (bodyLayer != null ? bodyLayer.T : root.transform)
            };
            handle.BindVoidLayers(bodyLayer, auraLayer, scytheLayer, strikeCrossLayer, groundHaloLayer);
            handle.Bind3DVisuals(worldPos, modelRoot, modelRenderers, wingPivot, wingRenderers, castingOrbPivot, castingOrbRenderers, loadedModelPath);
            return handle;
        }

        /// <summary>Spawna o Buraco Negro gravitacional sprite-layered com horizonte de eventos, disco de acreção, espirais e jato relativístico (zero primitivas).</summary>
        public static GameObject SpawnBlackHoleSingularityVisual(Vector3 groundPos, float pullRadius, float duration, bool isUltimate)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject(isUltimate ? "ClonePath_SupremeBlackHole_VFX" : "ClonePath_BlackHole_VFX");
            Vector3 corePos = groundPos + Vector3.up * (isUltimate ? 1.85f : 1.35f);
            root.transform.position = corePos;

            string coreTex = isUltimate ? "eclipse_a1_supreme_core" : "singularity_a1_event_horizon";
            string diskTex = isUltimate ? "eclipse_a3_accretion_vortex" : "singularity_a2_accretion_disk";
            string wellTex = isUltimate ? "eclipse_a5_apocalypse_seal" : "singularity_a5_ground_well";

            var runner = root.AddComponent<VoidSingularityRunner>();
            runner.Duration = Mathf.Max(0.2f, duration);
            runner.PullRadius = Mathf.Max(2f, pullRadius);
            runner.IsUltimate = isUltimate;
            runner.GroundPos = groundPos;
            runner.EventHorizon = CreateVoidQuadLayer(root.transform, "EventHorizon", coreTex, false, Vector3.one * (isUltimate ? 4.4f : 2.9f), new Color(1f, 1f, 1f, 0f));
            runner.AccretionDisk = CreateVoidQuadLayer(root.transform, "AccretionDisk", diskTex, true, Vector3.one * (isUltimate ? 8.8f : 5.6f), new Color(1f, 0.88f, 1f, 0f));
            runner.LensingHalo = CreateVoidQuadLayer(root.transform, "LensingHalo", "singularity_a3_lensing_halo", true, Vector3.one * (isUltimate ? 6.8f : 4.5f), new Color(0.95f, 0.62f, 1f, 0f));
            runner.InfallSpirals = CreateVoidQuadLayer(root.transform, "InfallSpirals", "singularity_a4_infall_spirals", true, Vector3.one * (isUltimate ? 8.0f : 5.2f), new Color(0.92f, 0.44f, 1f, 0f));
            runner.GroundWell = CreateVoidQuadLayer(root.transform, "GroundWell", wellTex, true, Vector3.one * (isUltimate ? 11.5f : 7.5f), new Color(1f, 0.86f, 1f, 0f));

            if (isUltimate)
            {
                runner.JetA = CreateVoidQuadLayer(root.transform, "RelativisticJetA", "eclipse_a4_relativistic_jet", true, new Vector3(3.2f, 14.5f, 1f), new Color(0.96f, 0.54f, 1f, 0f));
                runner.JetB = CreateVoidQuadLayer(root.transform, "RelativisticJetB", "eclipse_a4_relativistic_jet", true, new Vector3(3.2f, 14.5f, 1f), new Color(0.96f, 0.54f, 1f, 0f));
            }

            return root;
        }

        /// <summary>Spawna a Coroa Solar flamejante orbitando o herói (sol_manto_solar).</summary>
        public static GameObject SpawnSolarCrownAuraVisual(Transform followHero, float duration)
        {
            if (!Application.isPlaying || followHero == null) return null;
            var root = new GameObject("ClonePath_SolarCrownAura_3D");
            root.transform.position = followHero.position + Vector3.up * 1.05f;

            CreateOrbitRing(root.transform, "SolarRingLow", 1.55f, 0.09f, new Color(1.0f, 0.80f, 0.22f, 0.92f), 40);
            var ringHigh = CreateOrbitRing(root.transform, "SolarRingTilt", 1.32f, 0.08f, new Color(1.0f, 0.46f, 0.12f, 0.88f), 36, new Vector3(26f, 0f, -18f));
            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "SolarOrbA", new Vector3(1.45f, 0.22f, 0f), Vector3.one * 0.26f, new Color(1.0f, 0.92f, 0.45f, 0.95f), true);
            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "SolarOrbB", new Vector3(-1.45f, 0.22f, 0f), Vector3.one * 0.26f, new Color(1.0f, 0.56f, 0.16f, 0.95f), true);

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = duration;
            runner.SpinSpeedY = 125f;
            runner.SpinSpeedTilt = 110f;
            runner.FollowTarget = followHero;
            runner.FollowOffset = Vector3.up * 1.05f;
            runner.SecondaryRing = ringHigh.transform;
            return root;
        }

        /// <summary>Spawna a explosão colossal da Supernova do Sol Central (sol_supernova_eterna).</summary>
        public static GameObject SpawnSupernovaDomeVisual(Vector3 groundPos, float radius)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject("ClonePath_SupernovaUltimate_3D");
            root.transform.position = groundPos + Vector3.up * 0.9f;

            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "SunCore", Vector3.zero, Vector3.one * 1.9f, new Color(1.0f, 0.94f, 0.62f, 0.85f), true);
            CreateOrbitRing(root.transform, "CoronaRingA", radius * 0.52f, 0.24f, new Color(1.0f, 0.78f, 0.20f, 0.95f), 56);
            var ringB = CreateOrbitRing(root.transform, "CoronaRingB", radius * 0.88f, 0.20f, new Color(1.0f, 0.42f, 0.10f, 0.86f), 64, new Vector3(22f, 0f, -14f));
            CreateNoColliderPrimitive(PrimitiveType.Cylinder, root.transform, "SolarPillar", new Vector3(0f, 3.2f, 0f), new Vector3(1.6f, 4.8f, 1.6f), new Color(1.0f, 0.88f, 0.42f, 0.60f), true);

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = 1.65f;
            runner.SpinSpeedY = 180f;
            runner.SpinSpeedTilt = 160f;
            runner.ExpandFromScale = 0.35f;
            runner.ExpandToScale = 1.25f;
            runner.SecondaryRing = ringB.transform;
            return root;
        }

        /// <summary>Spawna o Domo Astrolábio Temporal / Estase do Caminho do Eterno (ete_campo_estase & ete_juizo_eternidade).</summary>
        public static GameObject SpawnEternityClockDomeVisual(Vector3 groundPos, float radius, float duration, bool isUltimate)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject(isUltimate ? "ClonePath_EternityCollapse_3D" : "ClonePath_StasisDome_3D");
            root.transform.position = groundPos + Vector3.up * 0.22f;

            CreateOrbitRing(root.transform, "ClockOuter", radius * 0.92f, isUltimate ? 0.20f : 0.12f, new Color(0.32f, 0.94f, 1.0f, 0.94f), 60);
            var inner = CreateOrbitRing(root.transform, "ClockInner", radius * 0.56f, isUltimate ? 0.16f : 0.09f, new Color(1.0f, 0.86f, 0.46f, 0.90f), 44, new Vector3(12f, 0f, 0f));
            // Ponteiros do relógio cósmico no chão
            CreateNoColliderPrimitive(PrimitiveType.Cube, root.transform, "HourHand", new Vector3(0f, 0.12f, radius * 0.30f), new Vector3(0.18f, 0.06f, radius * 0.62f), new Color(0.88f, 0.98f, 1.0f, 0.92f), true);
            CreateNoColliderPrimitive(PrimitiveType.Cube, inner.transform, "MinHand", new Vector3(radius * 0.38f, 0.16f, 0f), new Vector3(radius * 0.76f, 0.06f, 0.12f), new Color(1.0f, 0.88f, 0.46f, 0.95f), true);

            if (isUltimate)
            {
                CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "TimeSingularity", new Vector3(0f, 2.2f, 0f), Vector3.one * 1.45f, new Color(0.44f, 0.96f, 1.0f, 0.72f), true);
            }

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = duration;
            runner.SpinSpeedY = isUltimate ? -145f : -58f;
            runner.SpinSpeedTilt = isUltimate ? 210f : 82f;
            runner.SecondaryRing = inner.transform;
            return root;
        }

        /// <summary>Spawna a Pós-Imagem Dimensional na origem da Dobra da Realidade antes da detonação (ete_dobra_realidade).</summary>
        public static GameObject SpawnRealityAfterimageVisual(Vector3 groundPos, float duration)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject("ClonePath_RealityAfterimage_3D");
            root.transform.position = groundPos + Vector3.up * 0.95f;

            CreateNoColliderPrimitive(PrimitiveType.Capsule, root.transform, "GhostEcho", Vector3.zero, new Vector3(0.62f, 1.15f, 0.62f), new Color(0.38f, 0.94f, 1.0f, 0.68f), true);
            var ring = CreateOrbitRing(root.transform, "WarpPrismRing", 1.35f, 0.10f, new Color(0.78f, 0.52f, 1.0f, 0.92f), 32, new Vector3(20f, 0f, -20f));

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = duration;
            runner.SpinSpeedY = 260f;
            runner.SpinSpeedTilt = 220f;
            runner.ExpandFromScale = 0.85f;
            runner.ExpandToScale = 1.45f;
            runner.SecondaryRing = ring.transform;
            return root;
        }

        /// <summary>Spawna um meteoro sombrio do Vazio caindo do céu no ponto alvo (vaz_chuva_meteoros & vaz_colapso_apocalipse, zero primitivas).</summary>
        public static GameObject SpawnDarkMeteorDropVisual(Vector3 impactPos, float scale = 1f)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject("ClonePath_VoidMeteorDrop_VFX");
            Vector3 startPos = impactPos + new Vector3(-3.8f, 12.5f, -2.4f);
            Vector3 endPos = impactPos + Vector3.up * 0.45f;
            root.transform.position = impactPos;

            string cometTex = scale > 1.2f ? "eclipse_b1_apoc_meteor" : "meteor_a2_obsidian_comet";

            var runner = root.AddComponent<VoidMeteorRunner>();
            runner.Duration = 0.56f;
            runner.Scale = Mathf.Max(0.4f, scale);
            runner.StartPos = startPos;
            runner.EndPos = endPos;
            runner.ImpactPos = impactPos;
            runner.Comet = CreateVoidQuadLayer(root.transform, "VoidMeteorComet", cometTex, true, new Vector3(2.25f * scale, 3.85f * scale, 1f), new Color(1f, 0.90f, 1f, 0f));
            runner.Comet.T.position = startPos;
            runner.Reticle = CreateVoidQuadLayer(root.transform, "MeteorTargetReticle", "meteor_a1_target_reticle", true, Vector3.one * (4.2f * scale), new Color(1f, 0.56f, 1f, 0.55f));
            runner.Reticle.T.position = new Vector3(impactPos.x, impactPos.y + 0.05f, impactPos.z);
            runner.Reticle.T.rotation = Quaternion.Euler(90f, 0f, 0f);
            return root;
        }
    }
}
