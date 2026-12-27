using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Construtor 3D dedicado aos fenômenos visuais exclusivos dos 3 Caminhos da Raiz do Clone:
    /// - O Caminho do Sol: Coroa Solar Flamejante em órbita + Domo de Supernova Central.
    /// - O Caminho do Vazio: Entidade Espectro do Vazio sprite-layered + Buraco Negro Gravitacional + Meteoros Abissais (zero primitivas!).
    /// - O Caminho do Eterno: Domo Astrolábio Temporal/Estase + Pós-Imagem de Dobra da Realidade.
    /// 100% URP-safe (sem shaders ausentes), autolimpante e seguro para EditMode/PlayMode.
    /// </summary>
    public static class ClonePathWorldEffectsController
    {
        private const string VoidResPrefix = "VFX/VoidPathSkills/";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static Mesh _sharedQuadMesh;
        private static Shader _voidSpriteShader;
        private static readonly Dictionary<string, Texture2D> _voidTexCache = new Dictionary<string, Texture2D>(24, StringComparer.Ordinal);
        private static readonly Dictionary<string, Material> _voidMatCache = new Dictionary<string, Material>(32, StringComparer.Ordinal);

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

            internal void BindVoidLayers(VoidQuadLayer body, VoidQuadLayer aura, VoidQuadLayer scythe, VoidQuadLayer strikeCross, VoidQuadLayer groundHalo)
            {
                _bodyLayer = body;
                _auraLayer = aura;
                _scytheLayer = scythe;
                _strikeCrossLayer = strikeCross;
                _groundHaloLayer = groundHalo;
            }

            public void Update(Vector3 worldPos, Vector3 lookTarget, float dt)
            {
                if (Root == null) return;
                Age += dt;

                float attackNorm = Mathf.Clamp01(AttackSpinTimer / 0.42f);
                AttackSpinTimer = Mathf.Max(0f, AttackSpinTimer - dt);

                Vector3 flatDir = lookTarget - worldPos;
                flatDir.y = 0f;
                Vector3 fwd = flatDir.sqrMagnitude > 0.01f ? flatDir.normalized : Root.transform.forward;
                if (flatDir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(fwd, Vector3.up);
                    Root.transform.rotation = Quaternion.Slerp(Root.transform.rotation, targetRot, Mathf.Clamp01(dt * 9f));
                }

                float hover = 1.28f + Mathf.Sin(Age * 3.8f) * 0.22f;
                float lunge = Mathf.Sin(attackNorm * Mathf.PI) * 0.55f;
                Vector3 centerPos = new Vector3(worldPos.x, worldPos.y + hover, worldPos.z) + fwd * lunge;
                Root.transform.position = centerPos;

                Quaternion bbRot = GetVerticalBillboardRotation(centerPos);
                var cam = Camera.main;
                Vector3 awayFromCam = cam != null ? (centerPos - cam.transform.position).normalized : Vector3.forward;
                awayFromCam.y = 0f;
                if (awayFromCam.sqrMagnitude > 0.0001f) awayFromCam.Normalize();

                float swayZ = Mathf.Sin(Age * 2.8f) * 5.5f + Mathf.Sin(attackNorm * Mathf.PI) * 14f;
                float fadeIn = Mathf.Clamp01(Age / 0.25f);

                if (CoreBody != null)
                {
                    float pulse = 1f + Mathf.Sin(Age * 5.6f) * 0.055f + attackNorm * 0.14f;
                    CoreBody.localScale = new Vector3(2.15f * pulse, 2.35f * pulse, 1f);
                    CoreBody.position = centerPos;
                    CoreBody.rotation = bbRot * Quaternion.Euler(0f, 0f, swayZ);
                }
                _bodyLayer?.SetColor(new Color(1f, 0.96f, 1f, fadeIn * 0.98f));

                if (_auraLayer != null)
                {
                    float auraPulse = 1f + Mathf.Sin(Age * 4.4f) * 0.12f + attackNorm * 0.25f;
                    _auraLayer.T.position = centerPos + awayFromCam * 0.10f;
                    _auraLayer.T.rotation = bbRot * Quaternion.Euler(0f, 0f, Age * 24f);
                    _auraLayer.T.localScale = new Vector3(2.85f * auraPulse, 2.85f * auraPulse, 1f);
                    float auraAlpha = fadeIn * (0.46f + 0.18f * Mathf.Sin(Age * 5.0f) + 0.28f * attackNorm);
                    _auraLayer.SetColor(new Color(0.84f, 0.42f, 1.0f, auraAlpha));
                }

                if (ScythePivot != null)
                {
                    float spinSpeed = attackNorm > 0f ? 760f : 150f;
                    ScythePivot.Rotate(Vector3.up, spinSpeed * dt, Space.Self);
                }

                if (_scytheLayer != null)
                {
                    float slashBoost = Mathf.Sin(attackNorm * Mathf.PI);
                    float scytheScale = Mathf.Lerp(1.65f, 2.85f, slashBoost);
                    _scytheLayer.T.localPosition = new Vector3(0f, 0.06f, 0.35f);
                    _scytheLayer.T.localRotation = Quaternion.Euler(78f, 0f, 0f);
                    _scytheLayer.T.localScale = new Vector3(scytheScale, scytheScale, 1f);
                    float scytheAlpha = fadeIn * Mathf.Lerp(0.40f, 0.96f, slashBoost);
                    Color scytheCol = Color.Lerp(new Color(0.76f, 0.30f, 1.0f, 1f), new Color(0.46f, 1.0f, 0.68f, 1f), slashBoost);
                    scytheCol.a = scytheAlpha;
                    _scytheLayer.SetColor(scytheCol);
                }

                if (_strikeCrossLayer != null)
                {
                    if (attackNorm > 0.01f)
                    {
                        float k = 1f - attackNorm;
                        float crossScale = Mathf.Lerp(0.85f, 2.95f, 1f - (1f - k) * (1f - k));
                        _strikeCrossLayer.T.position = centerPos + fwd * 0.45f - awayFromCam * 0.14f;
                        _strikeCrossLayer.T.rotation = GetBillboardRotation(_strikeCrossLayer.T.position) * Quaternion.Euler(0f, 0f, k * 28f);
                        _strikeCrossLayer.T.localScale = new Vector3(crossScale, crossScale, 1f);
                        float crossAlpha = Mathf.Sin(attackNorm * Mathf.PI) * 0.98f;
                        _strikeCrossLayer.SetColor(new Color(0.92f, 0.56f, 1.0f, crossAlpha));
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
                    float haloSc = 2.45f + Mathf.Sin(Age * 3.4f) * 0.16f + attackNorm * 0.35f;
                    _groundHaloLayer.T.localScale = new Vector3(haloSc, haloSc, 1f);
                    _groundHaloLayer.SetColor(new Color(0.78f, 0.38f, 1.0f, fadeIn * (0.62f + attackNorm * 0.32f)));
                }
            }

            public void TriggerAttackSlash()
            {
                AttackSpinTimer = 0.42f;
            }

            public void Destroy()
            {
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
            if (_cachedShader == null)
            {
                _cachedShader = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Color");
            }
            var mat = new Material(_cachedShader);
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

        /// <summary>Spawna o Espectro do Vazio sprite-layered animado (Invocação real de vaz_invocar_espectro e vaz_colapso_apocalipse, zero primitivas).</summary>
        public static VoidSpecterVisualHandle SpawnVoidSpecterVisual(Vector3 worldPos)
        {
            if (!Application.isPlaying) return new VoidSpecterVisualHandle();
            var root = new GameObject("ClonePath_VoidSpecter_VFX");
            Vector3 centerPos = worldPos + Vector3.up * 1.28f;
            root.transform.position = centerPos;

            var bodyLayer = CreateVoidQuadLayer(root.transform, "WraithBody", "specter_a3_wraith_body", false, new Vector3(2.15f, 2.35f, 1f), new Color(1f, 0.96f, 1f, 0.98f));
            var auraLayer = CreateVoidQuadLayer(root.transform, "WraithAura", "specter_a4_wraith_aura", true, new Vector3(2.85f, 2.85f, 1f), new Color(0.84f, 0.42f, 1f, 0.52f));

            var scythePivot = new GameObject("ScythePivot").transform;
            scythePivot.SetParent(root.transform, false);
            var scytheLayer = CreateVoidQuadLayer(scythePivot, "ScytheArc", "specter_a5_scythe_arc", true, new Vector3(1.65f, 1.65f, 1f), new Color(0.76f, 0.30f, 1f, 0.42f));
            scytheLayer.T.localPosition = new Vector3(0f, 0.06f, 0.35f);
            scytheLayer.T.localRotation = Quaternion.Euler(78f, 0f, 0f);

            var strikeCrossLayer = CreateVoidQuadLayer(root.transform, "StrikeCross", "specter_b2_strike_cross", true, new Vector3(1.8f, 1.8f, 1f), new Color(1f, 1f, 1f, 0f));
            var groundHaloLayer = CreateVoidQuadLayer(root.transform, "GroundHalo", "specter_b1_ground_halo", true, new Vector3(2.45f, 2.45f, 1f), new Color(0.78f, 0.38f, 1f, 0.65f));
            groundHaloLayer.T.position = new Vector3(worldPos.x, worldPos.y + 0.06f, worldPos.z);
            groundHaloLayer.T.rotation = Quaternion.Euler(90f, 0f, 0f);

            var handle = new VoidSpecterVisualHandle
            {
                Root = root,
                ScythePivot = scythePivot,
                CoreBody = bodyLayer.T
            };
            handle.BindVoidLayers(bodyLayer, auraLayer, scytheLayer, strikeCrossLayer, groundHaloLayer);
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
