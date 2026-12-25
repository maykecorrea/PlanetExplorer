using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Orquestrador de Impacto Visceral em 4 Estágios (ArcheAge Chronicles Feel) + Distorção da Realidade no Cast:
    /// - SEQUÊNCIA MICRO-TIMED DE IMPACTO (0ms → 32ms → 62ms → 105ms):
    ///   1) T=0.000s : Explosão Dourada/Âmbar de Contato (Flash Star HDR + Raios Radiais + Point Light curta)
    ///   2) T=+0.032s: Hit-Stop &amp; Recoil Cinético + Micro Camera Shake direcional
    ///   3) T=+0.062s: Explosão de Faíscas Esticadas Direcionais (Stretched Sparks)
    ///   4) T=+0.105s: Explosão Visceral de Sangue/Ícor Carmesim + névoa de sangue saindo no vetor do golpe!
    /// - DISTORÇÃO DA REALIDADE NO INÍCIO DE TODO SPELL CAST:
    ///   SpawnRealityDistortionCastStart() dispara uma onda refrativa gravitacional (VFX_RealityDistortionWave)
    ///   dobrando a luz do cenário ao redor do conjurador no instante T=0 do cast!
    /// </summary>
    public sealed class VisceralCombatImpactController : MonoBehaviour
    {
        private sealed class StaggeredImpactSequence
        {
            public Vector3 ImpactWorldPos;
            public Vector3 SlashDirection;
            public Color FlashColor;
            public Color BloodColor;
            public float Intensity;
            public bool SpawnBlood;
            public bool IsCritical;
            public bool AllowHitStop = true;
            public float Elapsed;
            public bool Stage2RecoilDone;
            public bool Stage3SparksDone;
            public bool Stage4BloodDone;
        }

        private sealed class DistortionPulse
        {
            public GameObject Go;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb;
            public float Elapsed;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public float MaxDistortion;
            public bool BillboardToCamera;
            public Color RimColor;
        }

        private static VisceralCombatImpactController _instance;
        private readonly List<StaggeredImpactSequence> _activeImpacts = new List<StaggeredImpactSequence>(24);
        private readonly List<DistortionPulse> _activeDistortions = new List<DistortionPulse>(16);
        private readonly Stack<DistortionPulse> _distortionPool = new Stack<DistortionPulse>(16);

        private static Mesh _cachedQuadMesh;
        private static Texture2D _softDropTex;
        private static Shader _cachedParticleShader;

        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropInnerTint = Shader.PropertyToID("_InnerTint");
        private static readonly int PropDistortion = Shader.PropertyToID("_DistortionStrength");
        private static readonly int PropChromatic = Shader.PropertyToID("_ChromaticSplit");
        private static readonly int PropRingRadius = Shader.PropertyToID("_RingRadius");
        private static readonly int PropRingThick = Shader.PropertyToID("_RingThickness");
        private static readonly int PropRimEmission = Shader.PropertyToID("_RimEmission");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");

        public const float Stage2RecoilDelaySeconds = 0.032f;
        public const float Stage3SparksDelaySeconds = 0.062f;
        public const float Stage4BloodDelaySeconds = 0.105f;

        public static int ActiveImpactSequenceCount => _instance != null ? _instance._activeImpacts.Count : 0;
        public static int ActiveDistortionWaveCount => _instance != null ? _instance._activeDistortions.Count : 0;
        public static int TotalRealityDistortionsSpawned { get; private set; }
        public static int TotalStaggeredImpactsSpawned { get; private set; }
        public static int TotalBloodBurstsSpawned { get; private set; }

        public static VisceralCombatImpactController EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("_PlanetDiscover_VisceralCombatImpact");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<VisceralCombatImpactController>();
            return _instance;
        }

        /// <summary>
        /// Dispara a Onda de Distorção da Realidade (Refração Gravitacional + Chromatic Split)
        /// no INÍCIO (T=0) de todo cast de magia e habilidade especial!
        /// </summary>
        public static void SpawnRealityDistortionCastStart(
            Vector3 casterWorldPos,
            Color rimTint,
            float maxRadius = 4.6f,
            float duration = 0.42f,
            float distortionStrength = 0.072f,
            bool billboardToCamera = true)
        {
            var inst = EnsureInstance();
            TotalRealityDistortionsSpawned++;

            DistortionPulse p = null;
            while (inst._distortionPool.Count > 0 && p == null)
            {
                var cand = inst._distortionPool.Pop();
                if (cand != null && cand.Go != null) p = cand;
            }

            if (p == null)
            {
                if (_cachedQuadMesh == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    _cachedQuadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    SafeDestroy(tmp);
                }
                var go = new GameObject("RealityDistortionPulse");
                go.transform.SetParent(inst.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _cachedQuadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.RealityDistortionWave);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                p = new DistortionPulse { Go = go, Mr = mr, Mpb = new MaterialPropertyBlock() };
            }

            p.Elapsed = 0f;
            p.Duration = Mathf.Max(0.18f, duration);
            p.StartScale = Mathf.Max(0.6f, maxRadius * 0.25f);
            p.EndScale = Mathf.Max(1.6f, maxRadius);
            p.MaxDistortion = Mathf.Clamp(distortionStrength, 0.015f, 0.13f);
            p.BillboardToCamera = billboardToCamera;
            p.RimColor = new Color(rimTint.r * 1.4f + 0.45f, rimTint.g * 1.4f + 0.45f, rimTint.b * 1.5f + 0.55f, 1f);

            p.Go.transform.position = casterWorldPos + Vector3.up * 1.05f;
            p.Go.transform.localScale = Vector3.one * p.StartScale;
            if (!billboardToCamera)
                p.Go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var noise = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.FluidWisps)
                     ?? VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine);
            p.Mpb.Clear();
            if (noise != null) p.Mpb.SetTexture(PropNoiseTex, noise);
            p.Mpb.SetColor(PropRimColor, p.RimColor);
            p.Mpb.SetColor(PropInnerTint, new Color(rimTint.r, rimTint.g, rimTint.b, 0.35f));
            p.Mpb.SetFloat(PropDistortion, p.MaxDistortion);
            p.Mpb.SetFloat(PropChromatic, p.MaxDistortion * 0.14f);
            p.Mpb.SetFloat(PropRingRadius, 0.22f);
            p.Mpb.SetFloat(PropRingThick, 0.24f);
            p.Mpb.SetFloat(PropRimEmission, 1.9f);
            p.Mpb.SetFloat(PropAlpha, 1f);
            p.Mr.SetPropertyBlock(p.Mpb);
            p.Go.SetActive(true);
            inst._activeDistortions.Add(p);
        }

        /// <summary>
        /// Dispara a Sequência Visceral em 4 Estágios (Explosão → Movimento/Hit-Stop → Faíscas → Fluido/Sangue pelo arquétipo do inimigo!).
        /// </summary>
        public static void PlayStaggeredHitSequence(
            Vector3 impactWorldPos,
            Vector3 attackerWorldPos,
            ElementType element = ElementType.Physical,
            bool isCritical = false,
            bool spawnBlood = true,
            float intensity = 1.0f,
            bool allowHitStop = true,
            EnemyBloodArchetype bloodArchetype = EnemyBloodArchetype.HumanoidOrganic)
        {
            var inst = EnsureInstance();
            TotalStaggeredImpactsSpawned++;

            Vector3 dir = impactWorldPos - attackerWorldPos;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;

            Color flashCol = ResolveContactFlashColor(element, isCritical);
            var pal = EnemyBloodFluidRules.GetPalette(bloodArchetype);
            Color bloodCol = new Color(pal.DropletBrightColor.R, pal.DropletBrightColor.G, pal.DropletBrightColor.B, pal.DropletBrightColor.A);
            float effIntensity = Mathf.Clamp(intensity * (isCritical ? 1.32f : 1.0f), 0.6f, 2.0f);

            // ESTÁGIO 1 (T = 0.000s): Explosão de Contato Dourada/Âmbar + Raios de Impacto + Micro Distorção + Luz Pontual!
            Vector3 hitCenter = impactWorldPos + Vector3.up * 1.08f;
            inst.SpawnStage1ContactFlash(hitCenter, flashCol, effIntensity, isCritical);

            var seq = new StaggeredImpactSequence
            {
                ImpactWorldPos = hitCenter,
                SlashDirection = dir,
                FlashColor = bloodArchetype == EnemyBloodArchetype.MechanicalRobot
                    ? new Color(pal.SparkOuterColor.R, pal.SparkOuterColor.G, pal.SparkOuterColor.B, 1f)
                    : flashCol,
                BloodColor = bloodCol,
                Intensity = effIntensity,
                SpawnBlood = spawnBlood,
                IsCritical = isCritical,
                AllowHitStop = allowHitStop,
                Elapsed = 0f
            };
            inst._activeImpacts.Add(seq);
        }

        /// <summary>
        /// Avança manualmente os timers (útil também em EditMode Tests determinísticos!).
        /// </summary>
        public void StepSimulation(float dt)
        {
            if (dt <= 0f) return;

            for (int i = _activeImpacts.Count - 1; i >= 0; i--)
            {
                var s = _activeImpacts[i];
                s.Elapsed += dt;

                // ESTÁGIO 2 (T = +0.032s): Hit-Stop + Camera Punch sincronizado ao recuo do alvo
                if (!s.Stage2RecoilDone && s.Elapsed >= Stage2RecoilDelaySeconds)
                {
                    s.Stage2RecoilDone = true;
                    // Golpe RECEBIDO pelo grupo não congela o tempo (monstros batendo rápido = jogo travando)
                    if (s.AllowHitStop) HD2DCameraRig.TriggerGlobalHitStop(s.IsCritical ? 0.044f : 0.026f);
                    HD2DCameraRig.TriggerGlobalMicroShake(s.IsCritical ? 0.30f : 0.14f, s.IsCritical ? 0.18f : 0.11f);
                }

                // ESTÁGIO 3 (T = +0.062s): Explosão de Faíscas Metálicas Esticadas na Direção do Corte!
                if (!s.Stage3SparksDone && s.Elapsed >= Stage3SparksDelaySeconds)
                {
                    s.Stage3SparksDone = true;
                    SpawnStage3DirectionalSparks(s.ImpactWorldPos, s.SlashDirection, s.FlashColor, s.Intensity);
                }

                // ESTÁGIO 4 (T = +0.105s): Explosão Visceral de Sangue Carmesim!
                if (!s.Stage4BloodDone && s.Elapsed >= Stage4BloodDelaySeconds)
                {
                    s.Stage4BloodDone = true;
                    if (s.SpawnBlood)
                        SpawnStage4CrimsonBloodBurst(s.ImpactWorldPos, s.SlashDirection, s.BloodColor, s.Intensity);
                    _activeImpacts.RemoveAt(i);
                }
            }

            Camera cam = Camera.main;
            for (int i = _activeDistortions.Count - 1; i >= 0; i--)
            {
                var p = _activeDistortions[i];
                p.Elapsed += dt;
                float t = Mathf.Clamp01(p.Elapsed / p.Duration);
                if (t >= 1f || p.Go == null)
                {
                    if (p.Go != null)
                    {
                        p.Go.SetActive(false);
                        _distortionPool.Push(p);
                    }
                    _activeDistortions.RemoveAt(i);
                    continue;
                }

                float easeOut = 1f - Mathf.Pow(1f - t, 3f);
                float curScale = Mathf.Lerp(p.StartScale, p.EndScale, easeOut);
                p.Go.transform.localScale = Vector3.one * curScale;

                if (p.BillboardToCamera && cam != null)
                {
                    Vector3 toCam = cam.transform.position - p.Go.transform.position;
                    if (toCam.sqrMagnitude > 0.001f)
                        p.Go.transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                }

                float fade = 1f - t * t;
                p.Mpb.SetFloat(PropRingRadius, Mathf.Lerp(0.18f, 0.90f, easeOut));
                p.Mpb.SetFloat(PropDistortion, p.MaxDistortion * fade);
                p.Mpb.SetFloat(PropChromatic, p.MaxDistortion * 0.14f * fade);
                p.Mpb.SetFloat(PropAlpha, fade);
                p.Mr.SetPropertyBlock(p.Mpb);
            }
        }

        private void Update()
        {
            StepSimulation(Mathf.Min(Time.unscaledDeltaTime, 0.06f));
        }

        private void SpawnStage1ContactFlash(Vector3 hitCenter, Color flashCol, float intensity, bool isCritical)
        {
            // Raios dourados/âmbar explosivos saindo do ponto de impacto (Prints 2, 3, 4, 7)
            ProceduralFractalLightningRenderer.SpawnRadialImpactStreaks(
                hitCenter - Vector3.up * 0.15f,
                2.4f * intensity,
                flashCol,
                isCritical ? 12 : 7,
                isCritical ? 0.24f : 0.17f);

            VfxDynamicLightPool.SpawnFlashLight(
                hitCenter,
                flashCol,
                peakIntensity: isCritical ? 13.5f : 8.5f,
                range: isCritical ? 7.8f : 5.4f,
                duration: 0.20f);

            // Micro distorção refrativa no impacto crítico!
            if (isCritical)
                SpawnRealityDistortionCastStart(hitCenter - Vector3.up * 1.05f, flashCol, maxRadius: 3.4f, duration: 0.26f, distortionStrength: 0.055f);
        }

        // Um único material compartilhado via shader transparente dedicado (sem vazamento e zero quadrados opacos!).
        private static Material _sharedSparkMaterial;
        private static Material GetSharedSparkMaterial()
        {
            if (_sharedSparkMaterial != null) return _sharedSparkMaterial;
            var sharedLiquid = PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.GetSharedLiquidStreakMaterial();
            if (sharedLiquid != null)
            {
                _sharedSparkMaterial = sharedLiquid;
                return _sharedSparkMaterial;
            }
            var dropTex = GetSoftDropTexture();
            _sharedSparkMaterial = new Material(GetSafeParticleShader())
            {
                name = "VisceralDropShared",
                mainTexture = dropTex,
                color = Color.white
            };
            if (_sharedSparkMaterial.HasProperty("_BaseMap")) _sharedSparkMaterial.SetTexture("_BaseMap", dropTex);
            if (_sharedSparkMaterial.HasProperty("_MainTex")) _sharedSparkMaterial.SetTexture("_MainTex", dropTex);
            if (_sharedSparkMaterial.HasProperty("_Surface")) _sharedSparkMaterial.SetFloat("_Surface", 1f);
            if (_sharedSparkMaterial.HasProperty("_Blend")) _sharedSparkMaterial.SetFloat("_Blend", 0f);
            if (_sharedSparkMaterial.HasProperty("_SrcBlend")) _sharedSparkMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_sharedSparkMaterial.HasProperty("_DstBlend")) _sharedSparkMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (_sharedSparkMaterial.HasProperty("_ZWrite")) _sharedSparkMaterial.SetInt("_ZWrite", 0);
            if (_sharedSparkMaterial.HasProperty("_Cull")) _sharedSparkMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            _sharedSparkMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _sharedSparkMaterial.DisableKeyword("_BLENDMODE_ADD");
            _sharedSparkMaterial.DisableKeyword("_BLENDMODE_ADDITIVE");
            _sharedSparkMaterial.SetOverrideTag("RenderType", "Transparent");
            _sharedSparkMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 20;
            return _sharedSparkMaterial;
        }

        private void SpawnStage3DirectionalSparks(Vector3 pos, Vector3 dir, Color sparkCol, float intensity)
        {
            // VfxPool: sem Instantiate/Destroy por golpe; volta ao pool quando o sistema para.
            var pooled = VfxPool.Acquire("visceral_sparks", () => new GameObject("VisceralHitSparks", typeof(ParticleSystem)));
            pooled.SetSafetyLifetime(0.9f);
            var go = pooled.gameObject;
            go.transform.position = pos;
            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6.5f * intensity, 13.5f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.125f);
            main.gravityModifier = 0.85f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.94f, 0.70f, 1f),
                sparkCol);
            main.maxParticles = 36;
            main.stopAction = ParticleSystemStopAction.Callback;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.burstCount = 1;
            em.SetBurst(0, new ParticleSystem.Burst(0f, (short)VfxQuality.Count(Mathf.RoundToInt(18 * intensity))));

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 42f;
            shape.radius = 0.12f;
            go.transform.rotation = Quaternion.LookRotation((dir + Vector3.up * 0.25f).normalized, Vector3.up);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.06f;
            psr.lengthScale = 2.0f;
            psr.minParticleSize = 0.002f;
            psr.maxParticleSize = 0.22f;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(1)
                              ?? PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.GetSharedAdditiveSparkMaterial()
                              ?? GetSharedSparkMaterial();

            ps.Play();
            if (!Application.isPlaying) VfxPool.Release(pooled);
        }

        private void SpawnStage4CrimsonBloodBurst(Vector3 pos, Vector3 dir, Color bloodCol, float intensity)
        {
            TotalBloodBurstsSpawned++;
            // VfxPool: sem Instantiate/Destroy por golpe; volta ao pool quando o sistema para.
            var pooled = VfxPool.Acquire("visceral_blood", () => new GameObject("VisceralBloodBurst", typeof(ParticleSystem)));
            pooled.SetSafetyLifetime(1.0f);
            var go = pooled.gameObject;
            go.transform.position = pos;
            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.44f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f * intensity, 7.6f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.068f, 0.148f);
            main.gravityModifier = 1.85f;
            Color darkBlood = new Color(bloodCol.r * 0.42f, bloodCol.g * 0.42f, bloodCol.b * 0.42f, 0.96f);
            main.startColor = new ParticleSystem.MinMaxGradient(bloodCol, darkBlood);
            main.maxParticles = 32;
            main.stopAction = ParticleSystemStopAction.Callback;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.burstCount = 1;
            em.SetBurst(0, new ParticleSystem.Burst(0f, (short)VfxQuality.Count(Mathf.RoundToInt(18 * intensity))));

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.14f;
            go.transform.rotation = Quaternion.LookRotation((dir + Vector3.up * 0.32f).normalized, Vector3.up);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.85f),
                new Keyframe(0.22f, 1.05f),
                new Keyframe(1f, 0.32f)));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(bloodCol, 0f), new GradientColorKey(darkBlood, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.88f, 0.62f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.042f;
            psr.lengthScale = 1.95f;
            psr.minParticleSize = 0.002f;
            psr.maxParticleSize = 0.26f;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = GetSharedSparkMaterial();

            ps.Play();
            if (!Application.isPlaying) VfxPool.Release(pooled);
        }

        private static Color ResolveContactFlashColor(ElementType elem, bool isCritical)
        {
            if (isCritical && elem == ElementType.Physical)
                return new Color(1.00f, 0.72f, 0.18f, 1f);
            switch (elem)
            {
                case ElementType.Lightning: return new Color(0.50f, 0.78f, 1.00f, 1f);
                case ElementType.Ice: return new Color(0.55f, 0.94f, 1.00f, 1f);
                case ElementType.Fire: return new Color(1.00f, 0.48f, 0.14f, 1f);
                case ElementType.Dark: return new Color(0.76f, 0.28f, 1.00f, 1f);
                default: return new Color(1.00f, 0.78f, 0.24f, 1f); // Flash metálico dourado-âmbar igual Prints 2–4!
            }
        }

        private static Shader GetSafeParticleShader()
        {
            if (_cachedParticleShader == null)
            {
                _cachedParticleShader = Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
            }
            return _cachedParticleShader;
        }

        private static Texture2D GetSoftDropTexture()
        {
            if (_softDropTex != null) return _softDropTex;
            const int sz = 64;
            _softDropTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "VisceralSoftDropTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = r >= 0.96f ? 0f : Mathf.Pow(Mathf.Clamp01(1f - r), 1.45f);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _softDropTex.SetPixels(px);
            _softDropTex.Apply(false, false);
            return _softDropTex;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
