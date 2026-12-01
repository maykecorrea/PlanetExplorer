using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Aura neon roxa e vermelha etérea saindo de cavernas e portas de cavernas abertas (Khar-Dûn Cenários A, B e C):
    /// - 2 Point Lights internas (roxo elétrico + vermelho carmesim) e 2 Spot Lights derramando luz no piso;
    /// - Foco em PARTÍCULAS orgânicas (3 camadas: névoa etérea ondulante + orbes/motes neon + faíscas/filamentos)
    ///   com véu volumétrico ultra-suave e translúcido (sem aparência sólida/chapada);
    /// - Reutilizável em qualquer entrada de caverna ou porta de caverna aberta via <see cref="EnsureOnCaveSocket"/>
    ///   e <see cref="EnsureOnCaveDoor"/>; 100% procedural (URP HDR/Bloom), zero colliders e EditMode-safe.
    /// </summary>
    public sealed class CaveEntranceNeonGlowController : MonoBehaviour
    {
        public const string RootName = "VFX_CaveEntrance_NeonPurpleRed";

        public static readonly Color NeonPurple = new Color(0.68f, 0.10f, 1.00f, 1f);
        public static readonly Color NeonRed = new Color(1.00f, 0.08f, 0.22f, 1f);
        public static readonly Color NeonMagentaCore = new Color(0.95f, 0.14f, 0.62f, 1f);

        /// <summary>Escala de opacidade do véu volumétrico de fundo (mantida bem baixa para não parecer sólido).</summary>
        public const float SubtleVeilAlphaScale = 0.14f;

        private Light _purplePoint;
        private Light _redPoint;
        private Light _purpleSpillSpot;
        private Light _redSpillSpot;
        private Material _coreMat;
        private Material _beamPurpleMat;
        private Material _beamRedMat;
        private Material _mistParticleMat;
        private Material _moteParticleMat;
        private Material _sparkParticleMat;
        private Texture2D _radialTex;
        private Texture2D _mistCloudTex;
        private Texture2D _beamTex;
        private Transform[] _beams;
        private ParticleSystem _mistPs;
        private ParticleSystem _outflowPs;
        private ParticleSystem _sparksPs;
        private bool _built;
        private bool _unlockedBoost;

        public Light PurplePointLight => _purplePoint;
        public Light RedPointLight => _redPoint;
        public Light PurpleSpillSpotLight => _purpleSpillSpot;
        public Light RedSpillSpotLight => _redSpillSpot;
        public bool IsBuilt => _built;
        public bool IsUnlockedBoost => _unlockedBoost;
        public float VeilAlphaScale => SubtleVeilAlphaScale;

        /// <summary>
        /// Anexa (ou reutiliza) a aura neon roxa e vermelha dentro do socket da entrada da caverna.
        /// Desliga eventual luz ciano legada (<c>Light_CaveEntrance_Cyan</c>) para não lavar o contraste neon.
        /// </summary>
        public static CaveEntranceNeonGlowController EnsureOnCaveSocket(Transform caveSocket, bool unlockedBoost = false)
        {
            return EnsureOnCaveDoor(caveSocket, unlockedBoost, outwardWorldDir: null);
        }

        /// <summary>
        /// Anexa (ou reutiliza) a mesma aura neon roxa e vermelha em qualquer caverna ou porta de caverna aberta.
        /// Se <paramref name="outwardWorldDir"/> for informado, gira o emissor para que as partículas saiam
        /// sempre na direção externa da porta para o mapa.
        /// </summary>
        public static CaveEntranceNeonGlowController EnsureOnCaveDoor(
            Transform doorSocket,
            bool unlockedBoost = true,
            Vector3? outwardWorldDir = null)
        {
            if (doorSocket == null) return null;

            // Desativa luz ciano antiga caso exista na cena para o neon roxo/vermelho dominar limpo
            var legacyCyan = GameObject.Find("Light_CaveEntrance_Cyan");
            if (legacyCyan != null && legacyCyan.activeSelf)
                legacyCyan.SetActive(false);

            var existing = doorSocket.GetComponentInChildren<CaveEntranceNeonGlowController>(true);
            if (existing != null)
            {
                if (!existing.gameObject.activeSelf)
                    existing.gameObject.SetActive(true);
                ApplyOutwardOrientation(existing.transform, outwardWorldDir);
                existing.SetUnlockedBoost(unlockedBoost);
                return existing;
            }

            var go = new GameObject(RootName);
            go.transform.SetParent(doorSocket, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            ApplyOutwardOrientation(go.transform, outwardWorldDir);

            var ctrl = go.AddComponent<CaveEntranceNeonGlowController>();
            ctrl.BuildVisuals();
            ctrl.SetUnlockedBoost(unlockedBoost);
            return ctrl;
        }

        private static void ApplyOutwardOrientation(Transform vfxRoot, Vector3? outwardWorldDir)
        {
            if (vfxRoot == null || !outwardWorldDir.HasValue) return;
            Vector3 dir = outwardWorldDir.Value;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                vfxRoot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        public void SetUnlockedBoost(bool unlocked)
        {
            _unlockedBoost = unlocked;
            UpdateParticleRates();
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
            SafeDestroy(_mistParticleMat);
            SafeDestroy(_moteParticleMat);
            SafeDestroy(_sparkParticleMat);
            SafeDestroy(_radialTex);
            SafeDestroy(_mistCloudTex);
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

            // No espaço local do VFX: +Z = saindo da boca/porta para o mapa, -Z = interior da caverna.
            // 1. Luzes pontuais internas (roxo elétrico + vermelho carmesim) banhando a rocha e o vão
            _purplePoint = CreateLight("Light_CaveNeon_PurpleCore", LightType.Point,
                new Vector3(-0.6f, 2.9f, -1.3f), Quaternion.identity,
                NeonPurple, range: 26f, intensity: 34f);

            _redPoint = CreateLight("Light_CaveNeon_RedCore", LightType.Point,
                new Vector3(0.8f, 1.9f, -0.8f), Quaternion.identity,
                NeonRed, range: 24f, intensity: 30f);

            // 2. Spot Lights derramando luz roxa e vermelha para fora sobre o piso da frente da caverna/porta
            _purpleSpillSpot = CreateLight("Spot_CaveNeon_PurpleSpill", LightType.Spot,
                new Vector3(-0.4f, 3.6f, -1.7f), Quaternion.Euler(20f, -6f, 0f),
                new Color(0.72f, 0.14f, 1.00f, 1f), range: 30f, intensity: 48f, spotAngle: 88f, innerSpotAngle: 40f);

            _redSpillSpot = CreateLight("Spot_CaveNeon_RedSpill", LightType.Spot,
                new Vector3(0.5f, 2.5f, -1.4f), Quaternion.Euler(16f, 7f, 0f),
                new Color(1.00f, 0.08f, 0.24f, 1f), range: 28f, intensity: 42f, spotAngle: 78f, innerSpotAngle: 32f);

            // 3. Texturas suaves e materiais aditivos (véu translúcido leve + 3 camadas de partículas ricas)
            _radialTex = CreateRadialNeonTexture(128);
            _mistCloudTex = CreateSoftMistCloudTexture(128);
            _beamTex = CreateVolumetricBeamTexture(128);

            _coreMat = CreateAdditiveMaterial("Mat_CaveNeon_SubtleCore", _mistCloudTex,
                new Color(NeonMagentaCore.r, NeonMagentaCore.g, NeonMagentaCore.b, SubtleVeilAlphaScale));
            _beamPurpleMat = CreateAdditiveMaterial("Mat_CaveNeon_WispPurple", _beamTex,
                new Color(NeonPurple.r, NeonPurple.g, NeonPurple.b, SubtleVeilAlphaScale * 0.72f));
            _beamRedMat = CreateAdditiveMaterial("Mat_CaveNeon_WispRed", _beamTex,
                new Color(NeonRed.r, NeonRed.g, NeonRed.b, SubtleVeilAlphaScale * 0.68f));

            _mistParticleMat = CreateAdditiveMaterial("Mat_CaveNeon_MistParticles", _mistCloudTex, new Color(1f, 1f, 1f, 0.42f));
            _moteParticleMat = CreateAdditiveMaterial("Mat_CaveNeon_MoteParticles", _radialTex, new Color(1.35f, 1.35f, 1.35f, 0.88f));
            _sparkParticleMat = CreateAdditiveMaterial("Mat_CaveNeon_SparkParticles", _radialTex, new Color(1.85f, 1.85f, 1.85f, 0.96f));

            // 4. Véu etéreo bem suave no fundo do vão (sem aspecto sólido)
            CreateGlowQuad("Mesh_CaveNeon_SoftDepthHaze", new Vector3(0f, 2.5f, -1.1f),
                Quaternion.Euler(0f, 180f, 0f), new Vector3(4.6f, 3.8f, 1f), _coreMat);

            // 5. 3 fios volumétricos ultra-delicados e transparentes acompanhando as partículas
            _beams = new Transform[3];
            _beams[0] = CreateBeamPair("VFX_Wisp_CenterPurple",
                new Vector3(0f, 2.25f, 2.4f), Quaternion.Euler(10f, 0f, 0f),
                width: 3.0f, length: 7.2f, _beamPurpleMat);
            _beams[1] = CreateBeamPair("VFX_Wisp_LeftRed",
                new Vector3(-1.1f, 2.0f, 2.2f), Quaternion.Euler(11f, -14f, 0f),
                width: 2.4f, length: 6.4f, _beamRedMat);
            _beams[2] = CreateBeamPair("VFX_Wisp_RightPurpleRed",
                new Vector3(1.1f, 2.05f, 2.2f), Quaternion.Euler(11f, 14f, 0f),
                width: 2.5f, length: 6.6f, _beamRedMat);

            // 6. 3 Camadas ricas de partículas neon roxa e vermelha fluindo de dentro da caverna/porta para fora
            _mistPs = BuildMistPlumeParticles();
            _outflowPs = BuildOutflowMoteParticles();
            _sparksPs = BuildArcaneSparkParticles();
            UpdateParticleRates();
            ApplyPulse(0f);
        }

        private void UpdateParticleRates()
        {
            float mult = _unlockedBoost ? 1.35f : 1.0f;
            if (_mistPs != null)
            {
                var em = _mistPs.emission;
                em.rateOverTime = 28f * mult;
            }
            if (_outflowPs != null)
            {
                var em = _outflowPs.emission;
                em.rateOverTime = 46f * mult;
            }
            if (_sparksPs != null)
            {
                var em = _sparksPs.emission;
                em.rateOverTime = 36f * mult;
            }
        }

        private void ApplyPulse(float t)
        {
            float boost = _unlockedBoost ? 1.25f : 1.0f;
            float pWave = 0.88f + 0.22f * Mathf.Sin(t * 1.85f) + 0.06f * Mathf.Sin(t * 5.3f);
            float rWave = 0.85f + 0.26f * Mathf.Sin(t * 2.55f + 1.3f) + 0.07f * Mathf.Cos(t * 6.1f);

            if (_purplePoint != null) _purplePoint.intensity = 34f * boost * pWave;
            if (_redPoint != null) _redPoint.intensity = 30f * boost * rWave;
            if (_purpleSpillSpot != null) _purpleSpillSpot.intensity = 48f * boost * pWave;
            if (_redSpillSpot != null) _redSpillSpot.intensity = 42f * boost * rWave;

            if (_coreMat != null)
            {
                Color c = Color.Lerp(NeonPurple, NeonRed, 0.5f + 0.35f * Mathf.Sin(t * 1.4f));
                float alpha = SubtleVeilAlphaScale * boost * (0.88f + 0.16f * Mathf.Sin(t * 2.4f));
                SetMatColor(_coreMat, new Color(c.r * 1.15f, c.g * 1.15f, c.b * 1.15f, Mathf.Clamp(alpha, 0.05f, 0.22f)));
            }
            if (_beamPurpleMat != null)
            {
                float alpha = SubtleVeilAlphaScale * 0.72f * boost * pWave;
                SetMatColor(_beamPurpleMat, new Color(NeonPurple.r, NeonPurple.g, NeonPurple.b, Mathf.Clamp(alpha, 0.04f, 0.16f)));
            }
            if (_beamRedMat != null)
            {
                float alpha = SubtleVeilAlphaScale * 0.68f * boost * rWave;
                SetMatColor(_beamRedMat, new Color(NeonRed.r, NeonRed.g, NeonRed.b, Mathf.Clamp(alpha, 0.04f, 0.15f)));
            }

            if (_beams != null)
            {
                for (int i = 0; i < _beams.Length; i++)
                {
                    if (_beams[i] == null) continue;
                    float s = 1f + 0.06f * Mathf.Sin(t * (1.7f + i * 0.55f) + i);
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
            l.shadows = LightShadows.None;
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

            Quaternion horiz = Quaternion.Euler(90f, 0f, 0f);
            CreateGlowQuad("Ray_Horiz", Vector3.zero, horiz, new Vector3(width, length, 1f), mat, pivot);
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

        /// <summary>Camada 1: névoa etérea roxa e vermelha ondulando suavemente para fora (zero blocos sólidos).</summary>
        private ParticleSystem BuildMistPlumeParticles()
        {
            var go = new GameObject("PS_CaveNeon_MistPlumes");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.0f, -0.7f);
            go.transform.localRotation = Quaternion.identity;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.95f, 2.25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 110;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(NeonPurple.r, NeonPurple.g, NeonPurple.b, 0.30f),
                new Color(NeonRed.r, NeonRed.g, NeonRed.b, 0.28f));

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 28f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.8f, 3.0f, 1.0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.z = new ParticleSystem.MinMaxCurve(0.8f, 1.9f);
            vel.y = new ParticleSystem.MinMaxCurve(0.10f, 0.45f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.72f;
            noise.frequency = 0.42f;
            noise.scrollSpeed = 0.35f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.22f), new GradientAlphaKey(0.45f, 0.65f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f), new Keyframe(0.55f, 1.15f), new Keyframe(1f, 1.45f)));

            ConfigureParticleRenderer(go, _mistParticleMat, ParticleSystemRenderMode.Billboard);
            return ps;
        }

        /// <summary>Camada 2: orbes e motes luminosos roxos e vermelhos fluindo continuamente para fora.</summary>
        private ParticleSystem BuildOutflowMoteParticles()
        {
            var go = new GameObject("PS_CaveNeon_Outflow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.15f, -0.6f);
            go.transform.localRotation = Quaternion.identity;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.42f);
            main.maxParticles = 150;
            main.startColor = new ParticleSystem.MinMaxGradient(NeonPurple, NeonRed);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 46f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4.2f, 3.2f, 1.2f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.z = new ParticleSystem.MinMaxCurve(0.9f, 2.4f);
            vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.70f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.58f;
            noise.frequency = 0.65f;
            noise.scrollSpeed = 0.55f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.16f), new GradientAlphaKey(0.60f, 0.68f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f), new Keyframe(0.28f, 1.0f), new Keyframe(1f, 0.12f)));

            ConfigureParticleRenderer(go, _moteParticleMat, ParticleSystemRenderMode.Billboard);
            return ps;
        }

        /// <summary>Camada 3: faíscas e filamentos neon finos disparando para fora da caverna/porta.</summary>
        private ParticleSystem BuildArcaneSparkParticles()
        {
            var go = new GameObject("PS_CaveNeon_Sparks");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.0f, -0.4f);
            go.transform.localRotation = Quaternion.identity;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.6f, 5.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.maxParticles = 120;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.84f, 0.28f, 1.00f, 1f),
                new Color(1.00f, 0.20f, 0.34f, 1f));

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 36f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.6f, 2.8f, 0.8f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.z = new ParticleSystem.MinMaxCurve(1.2f, 3.0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.25f, 1.15f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.85f;
            noise.frequency = 1.1f;
            noise.scrollSpeed = 0.85f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.14f), new GradientAlphaKey(0.65f, 0.65f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 0.05f)));

            var renderer = ConfigureParticleRenderer(go, _sparkParticleMat, ParticleSystemRenderMode.Stretch);
            if (renderer != null)
            {
                renderer.velocityScale = 0.12f;
                renderer.lengthScale = 2.4f;
            }
            return ps;
        }

        private static ParticleSystemRenderer ConfigureParticleRenderer(GameObject go, Material mat, ParticleSystemRenderMode mode)
        {
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
                renderer.renderMode = mode;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return renderer;
        }

        private static Material CreateAdditiveMaterial(string name, Texture2D tex, Color color)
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
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + 12;
            SetMatColor(mat, color);
            return mat;
        }

        private static void SetMatColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        /// <summary>Textura radial suave com queda gaussiana limpa para orbes e faíscas.</summary>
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
                float a = Mathf.Pow(core, 2.6f);
                float hot = Mathf.Pow(core, 5.5f);
                px[y * size + x] = new Color(1f, 0.80f + 0.20f * hot, 0.92f + 0.08f * hot, a);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Textura nuvem orgânica ultra-suave para a camada de névoa etérea (zero bordas duras).</summary>
        private static Texture2D CreateSoftMistCloudTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_CaveNeon_MistCloud"
            };
            var px = new Color[size * size];
            float c0 = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c0) / c0;
                float dy = (y - c0) / c0;
                float r2 = dx * dx + dy * dy;
                float gauss = Mathf.Exp(-3.4f * r2);
                float edgeMask = Mathf.Clamp01(1f - Mathf.Sqrt(r2));
                float wisp = 0.72f
                    + 0.16f * Mathf.Sin(dx * 5.2f + dy * 3.1f)
                    + 0.12f * Mathf.Cos(dx * 3.7f - dy * 6.4f);
                float a = Mathf.Clamp01(gauss * edgeMask * wisp);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Textura de fio volumétrico ultra-leve (v=0 na boca da caverna, v=1 desaparecendo lá fora).</summary>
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
                float v = y / (float)(size - 1);
                float fadeIn = Mathf.SmoothStep(0f, 0.18f, v);
                float fadeOut = Mathf.Pow(Mathf.Clamp01(1f - v), 2.2f);
                float halfWidth = Mathf.Lerp(0.26f, 0.48f, v);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float distFromCenter = Mathf.Abs(u - 0.5f) / Mathf.Max(0.05f, halfWidth);
                    float across = Mathf.Pow(Mathf.Clamp01(1f - distFromCenter), 2.4f);
                    float streak = 0.76f + 0.24f * Mathf.Sin(u * Mathf.PI * 8f);
                    float a = Mathf.Clamp01(fadeIn * fadeOut * across * streak);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * 0.42f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
