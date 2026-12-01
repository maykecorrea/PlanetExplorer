using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Efeito neon roxo e vermelho forte saindo de dentro da entrada da caverna (Cenário A · Khar-Dûn):
    /// - 2 Point Lights internas (roxo elétrico + vermelho carmesim) iluminando a rocha interna e o piso;
    /// - 2 Spot Lights direcionais apontadas para fora da boca da caverna derramando fachos roxo e vermelho no chão;
    /// - Núcleo luminoso HDR interno + 3 feixes volumétricos (god-rays) aditivos vazando para fora;
    /// - Partículas/esporos neon roxo e vermelho soprando de dentro para fora do arco.
    /// 100% procedural (URP HDR/Bloom), sem colliders e seguro para EditMode e Runtime.
    /// </summary>
    public sealed class CaveEntranceNeonGlowController : MonoBehaviour
    {
        public const string RootName = "VFX_CaveEntrance_NeonPurpleRed";

        public static readonly Color NeonPurple = new Color(0.68f, 0.10f, 1.00f, 1f);
        public static readonly Color NeonRed = new Color(1.00f, 0.08f, 0.22f, 1f);
        public static readonly Color NeonMagentaCore = new Color(0.95f, 0.14f, 0.62f, 1f);

        private Light _purplePoint;
        private Light _redPoint;
        private Light _purpleSpillSpot;
        private Light _redSpillSpot;
        private Material _coreMat;
        private Material _beamPurpleMat;
        private Material _beamRedMat;
        private Material _particleMat;
        private Texture2D _radialTex;
        private Texture2D _beamTex;
        private Transform[] _beams;
        private bool _built;
        private bool _unlockedBoost;

        public Light PurplePointLight => _purplePoint;
        public Light RedPointLight => _redPoint;
        public Light PurpleSpillSpotLight => _purpleSpillSpot;
        public Light RedSpillSpotLight => _redSpillSpot;
        public bool IsBuilt => _built;
        public bool IsUnlockedBoost => _unlockedBoost;

        /// <summary>
        /// Anexa (ou reutiliza) a iluminação neon roxa e vermelha dentro do socket da entrada da caverna.
        /// Desliga eventual luz ciano legada (<c>Light_CaveEntrance_Cyan</c>) para não lavar o contraste neon.
        /// </summary>
        public static CaveEntranceNeonGlowController EnsureOnCaveSocket(Transform caveSocket, bool unlockedBoost = false)
        {
            if (caveSocket == null) return null;

            // Desativa luz ciano antiga caso exista na cena para o neon roxo/vermelho dominar limpo
            var legacyCyan = GameObject.Find("Light_CaveEntrance_Cyan");
            if (legacyCyan != null && legacyCyan.activeSelf)
                legacyCyan.SetActive(false);

            var existing = caveSocket.GetComponentInChildren<CaveEntranceNeonGlowController>(true);
            if (existing != null)
            {
                existing.SetUnlockedBoost(unlockedBoost);
                return existing;
            }

            var go = new GameObject(RootName);
            go.transform.SetParent(caveSocket, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var ctrl = go.AddComponent<CaveEntranceNeonGlowController>();
            ctrl.BuildVisuals();
            ctrl.SetUnlockedBoost(unlockedBoost);
            return ctrl;
        }

        public void SetUnlockedBoost(bool unlocked)
        {
            _unlockedBoost = unlocked;
            ApplyPulse(Application.isPlaying ? Time.unscaledTime : 0f);
        }

        private void Awake()
        {
            if (!_built) BuildVisuals();
        }

        private void Update()
        {
            if (!_built) return;
            ApplyPulse(Time.unscaledTime);
        }

        private void OnDestroy()
        {
            SafeDestroy(_coreMat);
            SafeDestroy(_beamPurpleMat);
            SafeDestroy(_beamRedMat);
            SafeDestroy(_particleMat);
            SafeDestroy(_radialTex);
            SafeDestroy(_beamTex);
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void BuildVisuals()
        {
            if (_built) return;
            _built = true;

            // No socket da caverna: +Z = saindo da boca para o mapa, -Z = interior profundo da caverna.
            // 1. Luzes pontuais fortes DENTRO da caverna (roxo elétrico + vermelho carmesim)
            _purplePoint = CreateLight("Light_CaveNeon_PurpleCore", LightType.Point,
                new Vector3(-0.6f, 2.9f, -1.5f), Quaternion.identity,
                NeonPurple, range: 26f, intensity: 36f);

            _redPoint = CreateLight("Light_CaveNeon_RedCore", LightType.Point,
                new Vector3(0.8f, 1.9f, -0.9f), Quaternion.identity,
                NeonRed, range: 24f, intensity: 32f);

            // 2. Spot Lights saindo de dentro da caverna e derramando luz neon forte para fora no chão
            _purpleSpillSpot = CreateLight("Spot_CaveNeon_PurpleSpill", LightType.Spot,
                new Vector3(-0.4f, 3.6f, -1.9f), Quaternion.Euler(20f, -6f, 0f),
                new Color(0.72f, 0.14f, 1.00f, 1f), range: 30f, intensity: 52f, spotAngle: 88f, innerSpotAngle: 40f);

            _redSpillSpot = CreateLight("Spot_CaveNeon_RedSpill", LightType.Spot,
                new Vector3(0.5f, 2.5f, -1.6f), Quaternion.Euler(16f, 7f, 0f),
                new Color(1.00f, 0.08f, 0.24f, 1f), range: 28f, intensity: 46f, spotAngle: 78f, innerSpotAngle: 32f);

            // 3. Texturas e materiais HDR aditivos (sem arte externa, 100% URP Bloom-ready)
            _radialTex = CreateRadialNeonTexture(128);
            _beamTex = CreateVolumetricBeamTexture(128);

            _coreMat = CreateAdditiveMaterial("Mat_CaveNeon_Core", _radialTex, NeonMagentaCore * 2.8f);
            _beamPurpleMat = CreateAdditiveMaterial("Mat_CaveNeon_BeamPurple", _beamTex, NeonPurple * 2.4f);
            _beamRedMat = CreateAdditiveMaterial("Mat_CaveNeon_BeamRed", _beamTex, NeonRed * 2.3f);
            _particleMat = CreateAdditiveMaterial("Mat_CaveNeon_Particles", _radialTex, Color.white * 2.2f);

            // 4. Núcleo luminoso interno na boca da caverna (2 planos suaves para leitura em qualquer ângulo de câmera)
            CreateGlowQuad("Mesh_CaveNeon_CoreFront", new Vector3(0f, 2.65f, -1.15f),
                Quaternion.Euler(0f, 180f, 0f), new Vector3(6.6f, 5.4f, 1f), _coreMat);
            CreateGlowQuad("Mesh_CaveNeon_CoreTilt", new Vector3(0f, 2.55f, -0.65f),
                Quaternion.Euler(16f, 180f, 0f), new Vector3(5.8f, 4.6f, 1f), _beamPurpleMat);

            // 5. 3 Feixes volumétricos (god-rays) saindo de dentro da caverna em leque para fora (+Z)
            _beams = new Transform[3];
            _beams[0] = CreateBeamPair("VFX_Beam_CenterPurple",
                new Vector3(0f, 2.35f, 3.2f), Quaternion.Euler(10f, 0f, 0f),
                width: 4.8f, length: 11.5f, _beamPurpleMat);
            _beams[1] = CreateBeamPair("VFX_Beam_LeftRed",
                new Vector3(-1.35f, 2.05f, 2.9f), Quaternion.Euler(12f, -14f, 0f),
                width: 3.9f, length: 10.2f, _beamRedMat);
            _beams[2] = CreateBeamPair("VFX_Beam_RightRedPurple",
                new Vector3(1.35f, 2.15f, 2.9f), Quaternion.Euler(11f, 14f, 0f),
                width: 4.1f, length: 10.5f, _beamRedMat);

            // 6. Partículas de energia neon roxa e vermelha fluindo de dentro da caverna para fora
            BuildOutflowParticles();
            ApplyPulse(0f);
        }

        private void ApplyPulse(float t)
        {
            float boost = _unlockedBoost ? 1.25f : 1.0f;
            float pWave = 0.88f + 0.22f * Mathf.Sin(t * 1.85f) + 0.06f * Mathf.Sin(t * 5.3f);
            float rWave = 0.85f + 0.26f * Mathf.Sin(t * 2.55f + 1.3f) + 0.07f * Mathf.Cos(t * 6.1f);

            if (_purplePoint != null) _purplePoint.intensity = 36f * boost * pWave;
            if (_redPoint != null) _redPoint.intensity = 32f * boost * rWave;
            if (_purpleSpillSpot != null) _purpleSpillSpot.intensity = 52f * boost * pWave;
            if (_redSpillSpot != null) _redSpillSpot.intensity = 46f * boost * rWave;

            if (_coreMat != null)
            {
                Color c = Color.Lerp(NeonPurple, NeonRed, 0.5f + 0.35f * Mathf.Sin(t * 1.4f));
                SetMatColor(_coreMat, c * (2.6f * boost * (0.92f + 0.14f * Mathf.Sin(t * 3.1f))));
            }
            if (_beamPurpleMat != null)
                SetMatColor(_beamPurpleMat, NeonPurple * (2.2f * boost * pWave));
            if (_beamRedMat != null)
                SetMatColor(_beamRedMat, NeonRed * (2.15f * boost * rWave));

            if (_beams != null)
            {
                for (int i = 0; i < _beams.Length; i++)
                {
                    if (_beams[i] == null) continue;
                    float s = 1f + 0.05f * Mathf.Sin(t * (1.7f + i * 0.55f) + i);
                    _beams[i].localScale = new Vector3(s, s, 1f);
                }
            }
        }

        private Light CreateLight(string objName, LightType type, Vector3 localPos, Quaternion localRot,
            Color color, float range, float intensity, float spotAngle = 60f, float innerSpotAngle = 25f)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None; // zero custo extra de shadow atlas em luzes adicionais URP
            l.renderMode = LightRenderMode.ForcePixel;
            if (type == LightType.Spot)
            {
                l.spotAngle = spotAngle;
                l.innerSpotAngle = innerSpotAngle;
            }
            return l;
        }

        private Transform CreateBeamPair(string objName, Vector3 localPos, Quaternion localRot,
            float width, float length, Material mat)
        {
            var pivot = new GameObject(objName).transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = localPos;
            pivot.localRotation = localRot;

            // Plano horizontal (lido super bem da câmera tática isométrica!) + plano vertical cruzado (ambos com v:+Y → +Z saindo da caverna)
            Quaternion horiz = Quaternion.Euler(90f, 0f, 0f);
            Quaternion vert = Quaternion.Euler(0f, 0f, 90f) * horiz;
            CreateGlowQuad("Ray_Horiz", Vector3.zero, horiz, new Vector3(width, length, 1f), mat, pivot);
            CreateGlowQuad("Ray_Vert", Vector3.zero, vert, new Vector3(width * 0.85f, length, 1f), mat, pivot);
            return pivot;
        }

        private void CreateGlowQuad(string objName, Vector3 localPos, Quaternion localRot, Vector3 localScale,
            Material mat, Transform parent = null)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objName;
            quad.transform.SetParent(parent != null ? parent : transform, false);
            quad.transform.localPosition = localPos;
            quad.transform.localRotation = localRot;
            quad.transform.localScale = localScale;

            // Nunca deixa colisor de prop nos visuais de luz!
            var col = quad.GetComponent<Collider>();
            if (col != null) SafeDestroy(col);

            var mr = quad.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        private void BuildOutflowParticles()
        {
            var go = new GameObject("PS_CaveNeon_Outflow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.2f, -0.8f);
            go.transform.localRotation = Quaternion.identity;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.95f);
            main.maxParticles = 64;
            main.startColor = new ParticleSystem.MinMaxGradient(NeonPurple, NeonRed);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 18f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4.2f, 3.2f, 1.2f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.z = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.65f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.18f), new GradientAlphaKey(0.55f, 0.68f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f), new Keyframe(0.3f, 1.0f), new Keyframe(1f, 0.15f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = _particleMat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private static Material CreateAdditiveMaterial(string name, Texture2D tex, Color hdrColor)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = name };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);     // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + 12;
            SetMatColor(mat, hdrColor);
            return mat;
        }

        private static void SetMatColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        /// <summary>Textura radial suave com núcleo quente e queda exponencial sem bordas quadradas.</summary>
        private static Texture2D CreateRadialNeonTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_CaveNeon_Radial"
            };
            var px = new Color[size * size];
            float c0 = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c0) / c0;
                float dy = (y - c0) / c0;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Clamp01(1f - r);
                float a = Mathf.Pow(core, 2.15f);
                // Núcleo levemente mais claro (branco-magenta) para Bloom HDR
                float hot = Mathf.Pow(core, 5.0f);
                px[y * size + x] = new Color(1f, 0.72f + 0.28f * hot, 0.88f + 0.12f * hot, a);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Textura de feixe volumétrico (v=0 na boca da caverna, v=1 desaparecendo lá fora).</summary>
        private static Texture2D CreateVolumetricBeamTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_CaveNeon_Beam"
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1); // 0 = origem dentro da caverna, 1 = ponta distante
                float fadeIn = Mathf.SmoothStep(0f, 0.12f, v);
                float fadeOut = Mathf.Pow(Mathf.Clamp01(1f - v), 1.65f);
                float halfWidth = Mathf.Lerp(0.28f, 0.50f, v);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float distFromCenter = Mathf.Abs(u - 0.5f) / Mathf.Max(0.05f, halfWidth);
                    float across = Mathf.Pow(Mathf.Clamp01(1f - distFromCenter), 1.85f);
                    float streak = 0.82f + 0.18f * Mathf.Sin(u * Mathf.PI * 6f);
                    float a = Mathf.Clamp01(fadeIn * fadeOut * across * streak);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * 0.72f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
