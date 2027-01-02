using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Aura do baú ABERTO: névoa dourada macia subindo devagar de dentro do baú e se dissipando,
    /// algumas fagulhas de ouro e uma luz quente pulsando leve lá dentro.
    /// - Ao abrir: <see cref="PlayOpenBurst"/> (sopro de névoa + fagulhas + flash quente) e entra no loop.
    /// - Baú já aberto no load: <see cref="SetOpened"/>(true) liga só o loop (sem burst).
    /// 100% em código: partículas com o shader procedural PlanetDiscover/VFX/ChestGoldMist (sem textura gerada).
    /// Leve: ~36 puffs + ~24 fagulhas no máximo por baú, 1 luz pontual sem sombra.
    /// </summary>
    public sealed class ChestGoldMistVfx : MonoBehaviour
    {
        public const string ShaderName = "PlanetDiscover/VFX/ChestGoldMist";

        // Ouro quente (HDR → bloom). A névoa usa intensidade baixa; a fagulha, alta.
        public static readonly Color MistTint = new Color(1.00f, 0.80f, 0.46f, 1f);
        public static readonly Color SparkTint = new Color(1.00f, 0.78f, 0.36f, 1f);
        public static readonly Color LightColor = new Color(1.00f, 0.76f, 0.42f, 1f);
        public const float MistIntensity = 1.4f;
        public const float SparkIntensity = 5.5f;
        public const float LightBaseIntensity = 1.5f;
        public const float LightPulseAmplitude = 0.35f;
        public const float LightFlashIntensity = 7.0f;
        public const float LightFlashSeconds = 1.4f;
        public const float LightRange = 3.8f;
        public const int MistMaxParticles = 40;
        public const int SparkMaxParticles = 24;

        public ParticleSystem MistLoop { get; private set; }
        public ParticleSystem SparkLoop { get; private set; }
        public ParticleSystem MistBurst { get; private set; }
        public ParticleSystem SparkBurst { get; private set; }
        public Light InnerLight { get; private set; }
        public bool IsOpenLoopActive { get; private set; }

        private Vector2 _mouthSize = new Vector2(1.5f, 1.0f);
        private float _flashElapsed = -1f;
        private float _phase;
        private float _time;
        private bool _useGuardedGroundAnchor;
        private Transform _anchorTarget;
        private float _anchorLift;
        private Vector2 _anchorPlanarOffset;
        private Vector3 _anchorGroundPoint;
        private Vector3 _anchorLastSamplePos;
        private float _anchorResampleClock = -1f;
        private bool _hasAnchorSample;
        private static Material _mistMat;
        private static Material _sparkMat;

        /// <summary>Cria (ou reaproveita) a aura como filha de <paramref name="parent"/>, na boca do baú.</summary>
        public static ChestGoldMistVfx Ensure(Transform parent, Vector3 mouthLocal, Vector2 mouthSize)
        {
            if (parent == null) return null;
            var existing = parent.Find("ChestGoldMistVFX");
            ChestGoldMistVfx vfx = existing != null ? existing.GetComponent<ChestGoldMistVfx>() : null;
            if (vfx == null)
            {
                var go = new GameObject("ChestGoldMistVFX");
                go.transform.SetParent(parent, false);
                vfx = go.AddComponent<ChestGoldMistVfx>();
            }
            vfx.transform.localPosition = mouthLocal;
            vfx.transform.localRotation = Quaternion.identity;
            vfx.Build(mouthSize);

            // Root da névoa ancorado no chão (VfxGroundAnchor): segue o pivô do baú, só herda o YAW
            // (nunca o balanço/inclinação do baú) e fica sempre na vertical do mundo — a névoa sobe reta.
            var anchor = VfxGroundAnchor.Attach(vfx.gameObject, parent, lift: mouthLocal.y);
            if (anchor != null)
            {
                anchor.AlignToTerrain = false;
                anchor.PlanarOffset = new Vector2(mouthLocal.x, mouthLocal.z);
                anchor.ResampleInterval = 1.5f; // baú é estático
                if (ShouldGuardAnchorIgnoreRoot(parent))
                {
                    // VfxGroundAnchor ignora Target.root: sob PlanetSurfaceRenderer (ou root com Terrain), isso
                    // ignoraria o chão inteiro. Ancoramos aqui usando apenas a subárvore do baú como ignoreA.
                    anchor.enabled = false;
                    vfx._useGuardedGroundAnchor = true;
                    vfx._anchorTarget = parent;
                    vfx._anchorLift = mouthLocal.y;
                    vfx._anchorPlanarOffset = anchor.PlanarOffset;
                    vfx._hasAnchorSample = false;
                    vfx._anchorResampleClock = -1f;
                    vfx.StepLocalGroundAnchor(0f, forceResample: true);
                }
                else
                {
                    vfx._useGuardedGroundAnchor = false;
                    anchor.enabled = true;
                    anchor.Snap();
                }
            }
            return vfx;
        }

        private void Build(Vector2 mouthSize)
        {
            _mouthSize = new Vector2(Mathf.Max(0.3f, mouthSize.x), Mathf.Max(0.3f, mouthSize.y));
            _phase = Mathf.Abs(Unity67IdCompat.LegacyInstanceId(this) % 97) * 0.13f;
            if (MistLoop == null) MistLoop = CreateMist("GoldMistLoop", burst: false);
            if (SparkLoop == null) SparkLoop = CreateSparks("GoldSparkLoop", burst: false);
            if (MistBurst == null) MistBurst = CreateMist("GoldMistBurst", burst: true);
            if (SparkBurst == null) SparkBurst = CreateSparks("GoldSparkBurst", burst: true);
            if (InnerLight == null)
            {
                var lg = new GameObject("GoldMistInnerLight");
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                InnerLight = lg.AddComponent<Light>();
                InnerLight.type = LightType.Point;
                InnerLight.color = LightColor;
                InnerLight.range = LightRange;
                InnerLight.intensity = LightBaseIntensity;
                InnerLight.shadows = LightShadows.None;
                InnerLight.renderMode = LightRenderMode.Auto;
                InnerLight.enabled = false;
            }
        }

        /// <summary>Liga/desliga o loop (estado persistido: baú já aberto no load não refaz o burst).</summary>
        public void SetOpened(bool opened)
        {
            IsOpenLoopActive = opened;
            if (opened)
            {
                if (!MistLoop.isPlaying) MistLoop.Play(true);
                if (!SparkLoop.isPlaying) SparkLoop.Play(true);
                InnerLight.enabled = true;
                if (_flashElapsed < 0f) InnerLight.intensity = LightBaseIntensity;
            }
            else
            {
                MistLoop.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                SparkLoop.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                MistBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                SparkBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                InnerLight.enabled = false;
                _flashElapsed = -1f;
            }
        }

        /// <summary>Abertura: sopro de névoa + fagulhas + flash quente que assenta no pulso suave; segue em loop.</summary>
        public void PlayOpenBurst()
        {
            MistBurst.Play(true);
            SparkBurst.Play(true);
            _flashElapsed = 0f;
            SetOpened(true);
            InnerLight.intensity = LightFlashIntensity;
        }

        /// <summary>Intensidade da luz interna: flash de abertura (ease-out) → pulso lento e respirado.</summary>
        public static float EvaluateLightIntensity(float timeSeconds, float flashElapsed, float phase)
        {
            float breath = Mathf.Sin(timeSeconds * 1.35f + phase) * 0.65f + Mathf.Sin(timeSeconds * 2.9f + phase * 1.7f) * 0.35f;
            float pulse = LightBaseIntensity + breath * LightPulseAmplitude;
            if (flashElapsed < 0f || flashElapsed >= LightFlashSeconds) return pulse;
            float u = flashElapsed / LightFlashSeconds;
            float ease = 1f - (1f - u) * (1f - u) * (1f - u);
            return Mathf.Lerp(LightFlashIntensity, pulse, ease);
        }

        private void Update() => Step(Time.unscaledDeltaTime);

        private void LateUpdate()
        {
            if (_useGuardedGroundAnchor)
                StepLocalGroundAnchor(Time.unscaledDeltaTime, forceResample: false);
        }

        private static bool ShouldGuardAnchorIgnoreRoot(Transform target)
        {
            if (target == null || target.root == target) return false;
            return target.GetComponentInParent<PlanetSurfaceRenderer>(true) != null
                   || target.root.GetComponentInChildren<Terrain>(true) != null;
        }

        private static Transform ResolveChestIgnoreSubtree(Transform target)
        {
            if (target == null) return null;
            var chest = target.GetComponentInParent<TreasureChestInteractable3D>(true);
            return chest != null ? chest.transform : target;
        }

        private void StepLocalGroundAnchor(float dt, bool forceResample)
        {
            Transform target = _anchorTarget;
            Vector3 pivot = target != null ? target.position : (_hasAnchorSample ? _anchorGroundPoint : transform.position);
            Quaternion yaw = target != null ? VfxGroundAlign.YawOnly(target.rotation) : Quaternion.identity;
            Vector3 near = pivot + yaw * new Vector3(_anchorPlanarOffset.x, 0f, _anchorPlanarOffset.y);

            _anchorResampleClock -= dt;
            bool moved = !_hasAnchorSample || (near - _anchorLastSamplePos).sqrMagnitude > 0.0025f;
            if (forceResample || _anchorResampleClock <= 0f || moved)
            {
                _anchorResampleClock = 1.5f;
                _anchorLastSamplePos = near;
                _hasAnchorSample = true;
                Transform ignoreA = ResolveChestIgnoreSubtree(target);
                if (VfxGroundAlign.TrySampleGround(near, out var p, out _, ignoreA, transform))
                    _anchorGroundPoint = p;
                else
                    _anchorGroundPoint = near;
            }
            else
            {
                _anchorGroundPoint = new Vector3(near.x, _anchorGroundPoint.y, near.z);
            }

            transform.SetPositionAndRotation(
                _anchorGroundPoint + Vector3.up * _anchorLift,
                VfxGroundAlign.GroundRotation(Vector3.up, yaw * Vector3.forward));
        }

        /// <summary>Avança luz (e opcionalmente partículas) — usado pelo Update e pelas capturas em batch.</summary>
        public void Step(float dt, bool simulateParticles = false)
        {
            _time += dt;
            if (_flashElapsed >= 0f)
            {
                _flashElapsed += dt;
                if (_flashElapsed >= LightFlashSeconds) _flashElapsed = -1f;
            }
            if (InnerLight != null && IsOpenLoopActive)
                InnerLight.intensity = EvaluateLightIntensity(_time, _flashElapsed, _phase);
            if (simulateParticles)
            {
                MistLoop?.Simulate(dt, true, false, false);
                SparkLoop?.Simulate(dt, true, false, false);
                MistBurst?.Simulate(dt, true, false, false);
                SparkBurst?.Simulate(dt, true, false, false);
            }
        }

        // ───────────────────────── construção ─────────────────────────

        private ParticleSystem CreateMist(string name, bool burst)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = !burst;
            main.duration = burst ? 1.0f : 4.0f;
            main.prewarm = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = burst ? new ParticleSystem.MinMaxCurve(2.2f, 3.2f) : new ParticleSystem.MinMaxCurve(4.2f, 5.8f);
            main.startSpeed = burst ? new ParticleSystem.MinMaxCurve(0.25f, 0.55f) : new ParticleSystem.MinMaxCurve(0f, 0.04f);
            main.startSize = burst ? new ParticleSystem.MinMaxCurve(1.1f, 1.8f) : new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.70f, 1f), new Color(1f, 0.74f, 0.40f, 1f));
            main.gravityModifier = 0f;
            main.maxParticles = burst ? 20 : MistMaxParticles;

            var em = ps.emission;
            if (burst)
            {
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 12), new ParticleSystem.Burst(0.2f, 6) });
            }
            else em.rateOverTime = 8f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(_mouthSize.x, 0.12f, _mouthSize.y);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            vel.y = burst ? new ParticleSystem.MinMaxCurve(0.35f, 0.65f) : new ParticleSystem.MinMaxCurve(0.20f, 0.38f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = burst;
            if (burst) { limit.limit = 0.35f; limit.dampen = 0.08f; }

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(burst ? 0.30f : 0.22f);
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.18f;
            noise.damping = true;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.28f, 0.28f);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.5f), new Keyframe(0.35f, 1.1f), new Keyframe(1f, 1.9f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.97f, 0.85f), 0f),
                    new GradientColorKey(new Color(1f, 0.88f, 0.60f), 0.45f),
                    new GradientColorKey(new Color(1f, 0.78f, 0.48f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(burst ? 0.80f : 0.68f, 0.2f),
                    new GradientAlphaKey(burst ? 0.48f : 0.42f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.YoungestInFront;
            r.alignment = ParticleSystemRenderSpace.View;
            r.maxParticleSize = 1.5f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = GetMistMaterial();
            return ps;
        }

        private ParticleSystem CreateSparks(string name, bool burst)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = !burst;
            main.duration = burst ? 0.8f : 3.0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = burst ? new ParticleSystem.MinMaxCurve(1.2f, 2.2f) : new ParticleSystem.MinMaxCurve(2.0f, 3.2f);
            main.startSpeed = burst ? new ParticleSystem.MinMaxCurve(0.6f, 1.6f) : new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = burst ? new ParticleSystem.MinMaxCurve(0.07f, 0.13f) : new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.75f, 1f), new Color(1f, 0.72f, 0.32f, 1f));
            main.gravityModifier = burst ? -0.05f : 0f;
            main.maxParticles = burst ? 28 : SparkMaxParticles;

            var em = ps.emission;
            if (burst)
            {
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
            }
            else em.rateOverTime = 7f;

            var shape = ps.shape;
            shape.enabled = true;
            if (burst)
            {
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 28f;
                shape.radius = Mathf.Min(_mouthSize.x, _mouthSize.y) * 0.45f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(_mouthSize.x * 0.85f, 0.1f, _mouthSize.y * 0.85f);
            }

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            vel.y = burst ? new ParticleSystem.MinMaxCurve(0.1f, 0.4f) : new ParticleSystem.MinMaxCurve(0.30f, 0.65f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

            if (burst)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 0.5f;
                limit.dampen = 0.12f;
            }

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.35f);
            noise.frequency = 0.9f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.98f, 0.86f), 0f),
                    new GradientColorKey(new Color(1f, 0.78f, 0.36f), 0.5f),
                    new GradientColorKey(new Color(1f, 0.52f, 0.18f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.08f),
                    new GradientAlphaKey(0.8f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.35f)));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.alignment = ParticleSystemRenderSpace.View;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = GetSparkMaterial();
            return ps;
        }

        public static Material GetMistMaterial()
        {
            if (_mistMat != null) return _mistMat;
            _mistMat = CreateMaterial("ChestGoldMist_Mist", 0f, MistTint, MistIntensity, additive: 0.7f);
            return _mistMat;
        }

        public static Material GetSparkMaterial()
        {
            if (_sparkMat != null) return _sparkMat;
            _sparkMat = CreateMaterial("ChestGoldMist_Spark", 1f, SparkTint, SparkIntensity, additive: 1f);
            return _sparkMat;
        }

        private static Material CreateMaterial(string name, float kind, Color tint, float intensity, float additive)
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = name, renderQueue = 3000 };
            if (m.HasProperty("_Tint")) m.SetColor("_Tint", tint);
            if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", intensity);
            if (m.HasProperty("_Kind")) m.SetFloat("_Kind", kind);
            if (m.HasProperty("_Additive")) m.SetFloat("_Additive", additive);
            if (!m.HasProperty("_Tint")) m.color = tint * intensity;
            return m;
        }
    }
}
