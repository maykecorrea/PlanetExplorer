using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Efeito AAA animado de vórtice dimensional para os arcos <c>door_cosmic_portal_arch</c>
    /// (Khar-Dûn Cenário C, Áurea-Nexo, Nó-Zero e Miragem de Vidro):
    /// - Substitui definitivamente o antigo plano estático roxo de cantos quadrados por uma membrana
    ///   subdividida em forma de arco com shader URP contínuo (<c>PlanetDiscover/VFX/CosmicPortalVortex</c>);
    /// - Adiciona anel orbital energético contra-rotativo + partículas cósmicas suaves em espiral 3D;
    /// - Idempotente e zero-GC por quadro (animação 100% GPU + leve rotação do halo orbital).
    /// </summary>
    public sealed class CosmicPortalArchVfx : MonoBehaviour
    {
        public const string ShaderName = "PlanetDiscover/VFX/CosmicPortalVortex";
        public const string ChildRootName = "CosmicPortalArch_AnimatedVortexVfx";

        private static Mesh _cachedSubdividedQuad;
        private static Material _cachedPortalMat;
        private static Material _cachedParticleMat;
        private static Texture2D _cachedSoftDiscTex;

        private Transform _vfxRoot;
        private Transform _outerHaloRing;
        private ParticleSystem _portalSparks;

        public bool IsInitialized => _vfxRoot != null;

        public static CosmicPortalArchVfx AttachIfNeeded(GameObject archRoot, Color? primaryTint = null, Color? secondaryTint = null)
        {
            if (archRoot == null) return null;
            var existing = archRoot.GetComponent<CosmicPortalArchVfx>();
            if (existing != null && existing.IsInitialized) return existing;
            if (existing == null) existing = archRoot.AddComponent<CosmicPortalArchVfx>();
            existing.BuildVortexForArch(primaryTint, secondaryTint);
            return existing;
        }

        public void BuildVortexForArch(Color? primaryTint = null, Color? secondaryTint = null)
        {
            if (_vfxRoot != null) return;

            Transform old = transform.Find(ChildRootName);
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }

            // Mede os bounds locais reais do arco já escalado para encaixar o vórtice 100% DENTRO da abertura de pedra!
            ComputeLocalArchAperture(out Vector3 localCenter, out float openWidth, out float openHeight, out Vector3 planeForward);

            var rootGo = new GameObject(ChildRootName);
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.localPosition = localCenter;
            rootGo.transform.localRotation = planeForward.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(planeForward, Vector3.up)
                : Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;
            _vfxRoot = rootGo.transform;

            // 1. Membrana dimensional subdividida com shader VFX_CosmicPortalVortex (recorte suave em arco, ZERO cantos quadrados!)
            var membraneGo = new GameObject("PortalVortexMembrane");
            membraneGo.transform.SetParent(_vfxRoot, false);
            membraneGo.transform.localPosition = Vector3.zero;
            membraneGo.transform.localRotation = Quaternion.identity;
            membraneGo.transform.localScale = new Vector3(openWidth, openHeight, 1f);

            var mf = membraneGo.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateSubdividedQuad();

            var mr = membraneGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ResolvePortalMaterial(primaryTint, secondaryTint);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // 2. Halo interior leve de energia em contrarrotação no centro do horizonte de eventos
            var haloGo = new GameObject("PortalInnerHorizonHalo");
            haloGo.transform.SetParent(_vfxRoot, false);
            haloGo.transform.localPosition = new Vector3(0f, -openHeight * 0.04f, 0.04f);
            haloGo.transform.localRotation = Quaternion.identity;
            float ringSize = Mathf.Min(openWidth, openHeight) * 0.62f;
            haloGo.transform.localScale = new Vector3(ringSize, ringSize, 1f);
            var hmf = haloGo.AddComponent<MeshFilter>();
            hmf.sharedMesh = GetOrCreateSubdividedQuad();
            var hmr = haloGo.AddComponent<MeshRenderer>();
            var haloMat = ResolvePortalMaterial(primaryTint, secondaryTint, ovalMode: true);
            hmr.sharedMaterial = haloMat;
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;
            _outerHaloRing = haloGo.transform;

            // 3. Partículas cósmicas leves espiralando suavemente na boca do portal
            BuildPortalParticles(_vfxRoot, openWidth, openHeight, primaryTint, secondaryTint);

            // 4. Névoa etérea sedosa + pétalas luminosas leves voando em volta do arco do portal
            var mist = EtherealAssetMistAuraController.Attach(
                gameObject,
                PlanetDiscover.Core.World.EtherealMistTheme.CosmicPortal,
                scaleMultiplier: 1.05f,
                initialIntensity01: 0.92f);
            if (mist != null && primaryTint.HasValue)
                mist.SetDynamicTint(primaryTint.Value, secondaryTint);
        }

        private void Update()
        {
            if (_outerHaloRing != null)
                _outerHaloRing.Rotate(0f, 0f, -24f * Time.deltaTime, Space.Self);
        }

        private void ComputeLocalArchAperture(out Vector3 localCenter, out float openWidth, out float openHeight, out Vector3 planeForward)
        {
            // Padrão medido do door_cosmic_portal_arch.fbx (X=[-3.59, 3.59], Y=[0, 6.20], Z=[-0.93, 0.93]):
            // Abertura interna limpa entre as colunas: largura ~3,76 m (52% da largura total), altura ~5,06 m (82% da altura total).
            var mfs = GetComponentsInChildren<MeshFilter>(true);
            bool any = false;
            Vector3 minL = Vector3.zero, maxL = Vector3.zero;
            for (int i = 0; i < mfs.Length; i++)
            {
                var f = mfs[i];
                if (f == null || f.sharedMesh == null) continue;
                if (f.transform.name.Contains("PortalVortex")) continue;
                Bounds b = f.sharedMesh.bounds;
                Vector3[] corners =
                {
                    new Vector3(b.min.x, b.min.y, b.min.z), new Vector3(b.max.x, b.min.y, b.min.z),
                    new Vector3(b.min.x, b.max.y, b.min.z), new Vector3(b.max.x, b.max.y, b.min.z),
                    new Vector3(b.min.x, b.min.y, b.max.z), new Vector3(b.max.x, b.min.y, b.max.z),
                    new Vector3(b.min.x, b.max.y, b.max.z), new Vector3(b.max.x, b.max.y, b.max.z),
                };
                Matrix4x4 toSelf = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 p = toSelf.MultiplyPoint3x4(corners[c]);
                    if (!any) { minL = maxL = p; any = true; }
                    else { minL = Vector3.Min(minL, p); maxL = Vector3.Max(maxL, p); }
                }
            }

            if (!any)
            {
                localCenter = new Vector3(0f, 2.55f, 0f);
                openWidth = 3.70f;
                openHeight = 5.05f;
                planeForward = Vector3.forward;
                return;
            }

            Vector3 size = maxL - minL;
            bool wideAlongX = size.x >= size.z;
            float spanW = wideAlongX ? size.x : size.z;
            float spanH = Mathf.Max(0.5f, size.y);

            // Folga leve (+6%) para encaixar dentro da moldura de pedra sem nunca vazar para fora
            openWidth = Mathf.Max(0.4f, spanW * 0.56f);
            openHeight = Mathf.Max(0.6f, spanH * 0.84f);
            localCenter = new Vector3(
                (minL.x + maxL.x) * 0.5f,
                minL.y + openHeight * 0.5f + 0.04f,
                (minL.z + maxL.z) * 0.5f);
            planeForward = wideAlongX ? Vector3.forward : Vector3.right;
        }

        private void BuildPortalParticles(Transform parent, float openWidth, float openHeight, Color? primaryTint, Color? secondaryTint)
        {
            var psGo = new GameObject("PortalCosmicMotes");
            psGo.transform.SetParent(parent, false);
            psGo.transform.localPosition = Vector3.zero;
            psGo.transform.localRotation = Quaternion.identity;
            psGo.transform.localScale = Vector3.one;

            _portalSparks = psGo.AddComponent<ParticleSystem>();
            var main = _portalSparks.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.maxParticles = 48;

            Color c1 = primaryTint ?? new Color(0.62f, 0.34f, 1.00f, 0.85f);
            Color c2 = secondaryTint ?? new Color(0.24f, 0.92f, 1.00f, 0.88f);
            main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);

            var em = _portalSparks.emission;
            em.enabled = true;
            em.rateOverTime = 16f;

            var shape = _portalSparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = Mathf.Min(openWidth, openHeight) * 0.38f;
            shape.donutRadius = Mathf.Min(openWidth, openHeight) * 0.14f;

            var vel = _portalSparks.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0.95f, 1.65f);
            vel.radial = new ParticleSystem.MinMaxCurve(-0.24f, -0.06f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);

            var colLife = _portalSparks.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.82f, 0.22f), new GradientAlphaKey(0.65f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = GetOrCreateParticleMaterial();
        }

        private static Material ResolvePortalMaterial(Color? primaryTint, Color? secondaryTint, bool ovalMode = false)
        {
            if (!ovalMode && !primaryTint.HasValue && !secondaryTint.HasValue && _cachedPortalMat != null)
                return _cachedPortalMat;

            Shader sh = Shader.Find(ShaderName)
                ?? Resources.Load<Shader>("Shaders/VFX/VFX_CosmicPortalVortex")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");

            var mat = new Material(sh) { name = ovalMode ? "PD_CosmicPortalInnerHalo_Mat" : "PD_CosmicPortalVortex_Mat" };
            if (mat.HasProperty("_SwirlPrimary") && primaryTint.HasValue)
                mat.SetColor("_SwirlPrimary", primaryTint.Value);
            if (mat.HasProperty("_SwirlSecondary") && secondaryTint.HasValue)
                mat.SetColor("_SwirlSecondary", secondaryTint.Value);
            if (mat.HasProperty("_ArchMode"))
                mat.SetFloat("_ArchMode", ovalMode ? 1f : 0f);
            if (ovalMode)
            {
                if (mat.HasProperty("_SwirlSpeed")) mat.SetFloat("_SwirlSpeed", 1.85f);
                if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 0.72f);
                if (mat.HasProperty("_EdgeSoftness")) mat.SetFloat("_EdgeSoftness", 0.36f);
            }
            if (!ovalMode && !primaryTint.HasValue && !secondaryTint.HasValue)
                _cachedPortalMat = mat;
            return mat;
        }

        private static Material GetOrCreateParticleMaterial()
        {
            if (_cachedParticleMat != null) return _cachedParticleMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = "PD_CosmicPortalMote_Mat" };
            var tex = GetOrCreateSoftDiscTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent + 18;
            _cachedParticleMat = mat;
            return mat;
        }

        private static Texture2D GetOrCreateSoftDiscTexture()
        {
            if (_cachedSoftDiscTex != null) return _cachedSoftDiscTex;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "PD_PortalMoteDisc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = (y + 0.5f) / sz * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x + 0.5f) / sz * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (0.4f + 0.6f * a);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            _cachedSoftDiscTex = tex;
            return tex;
        }

        private static Mesh GetOrCreateSubdividedQuad()
        {
            if (_cachedSubdividedQuad != null) return _cachedSubdividedQuad;
            const int segX = 12, segY = 16;
            var verts = new Vector3[(segX + 1) * (segY + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segX * segY * 6];

            int vi = 0;
            for (int y = 0; y <= segY; y++)
            {
                float v = y / (float)segY;
                for (int x = 0; x <= segX; x++)
                {
                    float u = x / (float)segX;
                    verts[vi] = new Vector3(u - 0.5f, v - 0.5f, 0f);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }
            int ti = 0;
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = y * (segX + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + (segX + 1);
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }
            var m = new Mesh { name = "PD_CosmicPortalSubdividedQuad" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            _cachedSubdividedQuad = m;
            return m;
        }
    }
}
