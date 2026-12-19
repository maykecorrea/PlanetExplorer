using System;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador Reutilizável AAA de Névoa Etérea Fluida & Partículas Flutuantes Leves ao redor de Assets 3D
    /// (Monólitos de Checkpoint, Altares dos Cristais do Destino, Portais Cósmicos, Pilares Rúnicos, Santuários e Relíquias):
    /// - Recria a atmosfera cinematográfica de névoas sedosas voando suavemente em volta da pedra/cristal +
    ///   pétalas/brasas luminosas leves flutuando num halo amplo + cores pasteis delicadas sem neon agressivo.
    /// - 4 camadas leves e sincronizadas:
    ///   1) Névoa Primária (Alpha-Blend sedoso, 4-oitavas fBm orgânico, zero cantos quadrados) abraçando base/núcleo;
    ///   2) Névoa Secundária complementar (Alpha-Blend translúcido) flutuando nos flancos superiores;
    ///   3) Pétalas/Brasas Luminosas Leves (Aditivo suave) derivando sem peso num halo amplo em turbulência 3D;
    ///   4) Micro-Poeira Estelar em suspensão delicada.
    /// - Auto-calibra pelos Bounds reais do asset 3D, faz auto-culling por distância da câmera e suporta
    ///   mudança dinâmica de intensidade e cor (ex.: Monólito dormente -> ativado, Pilar de Enigma).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EtherealAssetMistAuraController : MonoBehaviour
    {
        public const string ChildRootName = "EtherealAssetMistAura";

        private static Shader _sharedParticleShader;
        private static Texture2D _billowingMistTex;
        private static Texture2D _floatingPetalTex;
        private static Texture2D _microStardustTex;
        private static Material _sharedSoftAlphaMistMat;
        private static Material _sharedSoftAdditivePetalMat;
        private static Material _sharedSoftAdditiveMoteMat;
        private static AnimationCurve _mistSizeCurve;
        private static AnimationCurve _petalSizeCurve;

        private GameObject _auraRoot;
        private ParticleSystem _primaryMistPs;
        private ParticleSystem _secondaryMistPs;
        private ParticleSystem _floatingPetalsPs;
        private ParticleSystem _microMotesPs;

        private EtherealMistPalette _palette = EtherealAssetMistRules.ResolvePalette(EtherealMistTheme.MonolithSanctuary);
        private float _scaleMultiplier = 1.0f;
        private float _intensity01 = 1.0f;
        private float _assetRadius = 1.35f;
        private float _assetHeight = 2.80f;
        private Vector3 _assetCenterLocal = new Vector3(0f, 1.35f, 0f);

        private bool _isCulled;
        private float _cullCheckTimer;
        private float _simClock;

        public bool IsConfigured => _auraRoot != null && _primaryMistPs != null;
        public EtherealMistTheme ActiveTheme => _palette.Theme;
        public EtherealMistPalette ActivePalette => _palette;
        public float Intensity01 => _intensity01;
        public bool IsCulled => _isCulled;
        public int MistLayerCount => (_primaryMistPs != null ? 1 : 0) + (_secondaryMistPs != null ? 1 : 0);
        public bool HasFloatingParticles => _floatingPetalsPs != null && _microMotesPs != null;
        public float MeasuredAssetRadius => _assetRadius;
        public float MeasuredAssetHeight => _assetHeight;
        public Color PrimaryMistColor => new Color(_palette.PrimaryMistR, _palette.PrimaryMistG, _palette.PrimaryMistB, _palette.PrimaryMistAlpha);
        public Color SecondaryMistColor => new Color(_palette.SecondaryMistR, _palette.SecondaryMistG, _palette.SecondaryMistB, _palette.SecondaryMistAlpha);
        public Color ParticleColor => new Color(_palette.PetalR, _palette.PetalG, _palette.PetalB, 1f);

        /// <summary>Anexa (de forma idempotente) a névoa etérea e partículas leves a qualquer marco/asset 3D compatível.</summary>
        public static EtherealAssetMistAuraController Attach(
            GameObject target,
            EtherealMistTheme theme,
            float scaleMultiplier = 1.0f,
            float initialIntensity01 = 1.0f)
        {
            return AttachCustom(target, EtherealAssetMistRules.ResolvePalette(theme), scaleMultiplier, initialIntensity01);
        }

        /// <summary>Anexa usando uma paleta customizada/harmonizada (ex.: cor específica de cada Cristal do Destino).</summary>
        public static EtherealAssetMistAuraController AttachCustom(
            GameObject target,
            EtherealMistPalette palette,
            float scaleMultiplier = 1.0f,
            float initialIntensity01 = 1.0f)
        {
            if (target == null) return null;
            var ctrl = target.GetComponent<EtherealAssetMistAuraController>()
                ?? target.AddComponent<EtherealAssetMistAuraController>();
            ctrl.Configure(palette, scaleMultiplier, initialIntensity01);
            return ctrl;
        }

        public void Configure(EtherealMistPalette palette, float scaleMultiplier = 1.0f, float initialIntensity01 = 1.0f)
        {
            _palette = palette;
            _scaleMultiplier = Mathf.Clamp(scaleMultiplier, 0.45f, 2.50f);
            _intensity01 = Mathf.Clamp01(initialIntensity01);

            MeasureTargetBounds(transform, out _assetCenterLocal, out _assetRadius, out _assetHeight);
            EnsureHierarchy();
            ApplyPaletteAndIntensity();
        }

        /// <summary>Ajusta suavemente a presença da névoa e partículas (ex.: 0.42 dormente -> 1.0 ativado).</summary>
        public void SetIntensity(float intensity01)
        {
            float clamped = Mathf.Clamp01(intensity01);
            if (Mathf.Abs(clamped - _intensity01) < 0.005f) return;
            _intensity01 = clamped;
            if (IsConfigured) ApplyEmissionRates();
        }

        /// <summary>Atualiza as cores etéreas dinamicamente (ex.: mudança de estado em Pilares de Enigma ou Monólitos).</summary>
        public void SetDynamicTint(Color baseColor, Color? secondaryOverride = null)
        {
            var harmonized = EtherealAssetMistRules.CreateHarmonizedPalette(
                baseColor.r, baseColor.g, baseColor.b, _palette.Theme, _palette.LabelPt);

            if (secondaryOverride.HasValue)
            {
                Color s = secondaryOverride.Value;
                EtherealAssetMistRules.SoftenToPastel(s.r, s.g, s.b, 0.46f, out float sr, out float sg, out float sb);
                _palette = new EtherealMistPalette(
                    harmonized.Theme, harmonized.LabelPt,
                    harmonized.PrimaryMistR, harmonized.PrimaryMistG, harmonized.PrimaryMistB, harmonized.PrimaryMistAlpha,
                    sr, sg, sb, harmonized.SecondaryMistAlpha,
                    harmonized.PetalR, harmonized.PetalG, harmonized.PetalB,
                    harmonized.MoteR, harmonized.MoteG, harmonized.MoteB,
                    harmonized.HaloRadiusMultiplier, harmonized.MistDriftSpeed, harmonized.ParticleDriftSpeed,
                    harmonized.MaxMistParticles, harmonized.MaxFloatingPetals, harmonized.MaxMicroMotes,
                    harmonized.CullDistanceMeters);
            }
            else
            {
                _palette = harmonized;
            }

            if (IsConfigured) ApplyPaletteAndIntensity();
        }

        /// <summary>Avança a simulação em testes EditMode ou capturas batchmode.</summary>
        public void StepSimulation(float dt)
        {
            if (dt <= 0f || !IsConfigured) return;
            _simClock += dt;
            if (!Application.isPlaying && !_isCulled && _intensity01 > 0.01f)
            {
                _primaryMistPs?.Simulate(dt, true, false, false);
                _secondaryMistPs?.Simulate(dt, true, false, false);
                _floatingPetalsPs?.Simulate(dt, true, false, false);
                _microMotesPs?.Simulate(dt, true, false, false);
            }
        }

        private void Update()
        {
            if (!IsConfigured || !Application.isPlaying) return;
            _cullCheckTimer -= Time.deltaTime;
            if (_cullCheckTimer > 0f) return;
            _cullCheckTimer = 0.35f;

            Camera cam = Camera.main;
            if (cam == null) return;
            float distSq = (cam.transform.position - transform.position).sqrMagnitude;
            float cullDist = _palette.CullDistanceMeters * Mathf.Max(1f, _scaleMultiplier * 0.7f);
            bool shouldCull = distSq > cullDist * cullDist;
            if (shouldCull != _isCulled)
            {
                _isCulled = shouldCull;
                ApplyEmissionRates();
            }
        }

        private void EnsureHierarchy()
        {
            if (_auraRoot != null) return;

            Transform existing = transform.Find(ChildRootName);
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            _auraRoot = new GameObject(ChildRootName);
            _auraRoot.hideFlags = HideFlags.DontSave;
            _auraRoot.transform.SetParent(transform, false);
            _auraRoot.transform.localPosition = _assetCenterLocal;
            _auraRoot.transform.localRotation = Quaternion.identity;
            _auraRoot.transform.localScale = Vector3.one;

            EnsureSharedAssets();

            float baseRadius = Mathf.Clamp(_assetRadius * _scaleMultiplier, 0.75f, 4.8f);
            float baseHeight = Mathf.Clamp(_assetHeight * _scaleMultiplier, 1.40f, 8.5f);

            _primaryMistPs = BuildMistLayer(
                "EtherealMist_Primary",
                localOffset: new Vector3(0f, -baseHeight * 0.14f, 0f),
                emitterScale: new Vector3(baseRadius * 1.55f, baseHeight * 0.78f, baseRadius * 1.55f),
                sizeMin: baseRadius * 1.15f,
                sizeMax: baseRadius * 2.15f,
                lifeMin: 4.2f,
                lifeMax: 6.8f,
                driftSpeed: _palette.MistDriftSpeed,
                maxParticles: _palette.MaxMistParticles,
                sortingOrder: 85);

            _secondaryMistPs = BuildMistLayer(
                "EtherealMist_Secondary",
                localOffset: new Vector3(0f, baseHeight * 0.18f, 0f),
                emitterScale: new Vector3(baseRadius * _palette.HaloRadiusMultiplier * 0.92f, baseHeight * 0.85f, baseRadius * _palette.HaloRadiusMultiplier * 0.92f),
                sizeMin: baseRadius * 1.45f,
                sizeMax: baseRadius * 2.65f,
                lifeMin: 4.8f,
                lifeMax: 7.6f,
                driftSpeed: _palette.MistDriftSpeed * 1.12f,
                maxParticles: Mathf.Max(8, _palette.MaxMistParticles - 4),
                sortingOrder: 84);

            _floatingPetalsPs = BuildFloatingParticleLayer(
                "EtherealPetals_Floating",
                localOffset: new Vector3(0f, baseHeight * 0.05f, 0f),
                emitterScale: new Vector3(baseRadius * _palette.HaloRadiusMultiplier * 1.25f, baseHeight * 1.15f, baseRadius * _palette.HaloRadiusMultiplier * 1.25f),
                sizeMin: 0.048f * Mathf.Clamp(_scaleMultiplier, 0.8f, 1.45f),
                sizeMax: 0.115f * Mathf.Clamp(_scaleMultiplier, 0.8f, 1.45f),
                lifeMin: 3.4f,
                lifeMax: 6.2f,
                driftSpeed: _palette.ParticleDriftSpeed,
                maxParticles: _palette.MaxFloatingPetals,
                material: _sharedSoftAdditivePetalMat,
                sortingOrder: 92);

            _microMotesPs = BuildFloatingParticleLayer(
                "EtherealMotes_Stardust",
                localOffset: new Vector3(0f, baseHeight * 0.10f, 0f),
                emitterScale: new Vector3(baseRadius * _palette.HaloRadiusMultiplier * 1.05f, baseHeight * 1.05f, baseRadius * _palette.HaloRadiusMultiplier * 1.05f),
                sizeMin: 0.024f * Mathf.Clamp(_scaleMultiplier, 0.8f, 1.35f),
                sizeMax: 0.058f * Mathf.Clamp(_scaleMultiplier, 0.8f, 1.35f),
                lifeMin: 2.8f,
                lifeMax: 5.2f,
                driftSpeed: _palette.ParticleDriftSpeed * 0.78f,
                maxParticles: _palette.MaxMicroMotes,
                material: _sharedSoftAdditiveMoteMat,
                sortingOrder: 91);
        }

        private ParticleSystem BuildMistLayer(
            string name,
            Vector3 localOffset,
            Vector3 emitterScale,
            float sizeMin,
            float sizeMax,
            float lifeMin,
            float lifeMax,
            float driftSpeed,
            int maxParticles,
            int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_auraRoot.transform, false);
            go.transform.localPosition = localOffset;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(driftSpeed * 0.35f, driftSpeed * 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = maxParticles;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = emitterScale;

            // Movimento de névoa lenta envolvendo o monumento com rotação suave e brisa lateral
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-driftSpeed * 0.55f, driftSpeed * 0.55f);
            vel.y = new ParticleSystem.MinMaxCurve(driftSpeed * 0.25f, driftSpeed * 0.85f);
            vel.z = new ParticleSystem.MinMaxCurve(-driftSpeed * 0.55f, driftSpeed * 0.55f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.28f;
            noise.frequency = 0.32f;
            noise.scrollSpeed = 0.18f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.24f, 0.24f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _mistSizeCurve);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _sharedSoftAlphaMistMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sortingOrder = sortingOrder;
            return ps;
        }

        private ParticleSystem BuildFloatingParticleLayer(
            string name,
            Vector3 localOffset,
            Vector3 emitterScale,
            float sizeMin,
            float sizeMax,
            float lifeMin,
            float lifeMax,
            float driftSpeed,
            int maxParticles,
            Material material,
            int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_auraRoot.transform, false);
            go.transform.localPosition = localOffset;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(driftSpeed * 0.25f, driftSpeed * 0.80f);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = maxParticles;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = emitterScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-driftSpeed * 0.65f, driftSpeed * 0.65f);
            vel.y = new ParticleSystem.MinMaxCurve(driftSpeed * 0.30f, driftSpeed * 1.05f);
            vel.z = new ParticleSystem.MinMaxCurve(-driftSpeed * 0.65f, driftSpeed * 0.65f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.12f, 0.36f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.42f;
            noise.frequency = 0.48f;
            noise.scrollSpeed = 0.26f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.85f, 0.85f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _petalSizeCurve);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = material;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sortingOrder = sortingOrder;
            return ps;
        }

        private void ApplyPaletteAndIntensity()
        {
            if (_primaryMistPs != null)
            {
                Color c1 = PrimaryMistColor;
                Color c1Soft = Color.Lerp(c1, new Color(0.95f, 0.96f, 1.00f, c1.a), 0.25f);
                var main = _primaryMistPs.main;
                main.startColor = new ParticleSystem.MinMaxGradient(c1, c1Soft);
                ApplySoftEnvelopeGradient(_primaryMistPs, peakAlpha: 1.0f);
            }

            if (_secondaryMistPs != null)
            {
                Color c2 = SecondaryMistColor;
                Color c2Soft = Color.Lerp(c2, new Color(0.94f, 0.96f, 1.00f, c2.a), 0.22f);
                var main = _secondaryMistPs.main;
                main.startColor = new ParticleSystem.MinMaxGradient(c2, c2Soft);
                ApplySoftEnvelopeGradient(_secondaryMistPs, peakAlpha: 1.0f);
            }

            if (_floatingPetalsPs != null)
            {
                Color pA = new Color(_palette.PetalR, _palette.PetalG, _palette.PetalB, 0.92f);
                Color pB = new Color(_palette.MoteR, _palette.MoteG, _palette.MoteB, 0.88f);
                var main = _floatingPetalsPs.main;
                main.startColor = new ParticleSystem.MinMaxGradient(pA, pB);
                ApplySoftEnvelopeGradient(_floatingPetalsPs, peakAlpha: 0.92f);
            }

            if (_microMotesPs != null)
            {
                Color mA = new Color(_palette.MoteR, _palette.MoteG, _palette.MoteB, 0.72f);
                Color mB = new Color(_palette.PrimaryMistR, _palette.PrimaryMistG, _palette.PrimaryMistB, 0.65f);
                var main = _microMotesPs.main;
                main.startColor = new ParticleSystem.MinMaxGradient(mA, mB);
                ApplySoftEnvelopeGradient(_microMotesPs, peakAlpha: 0.78f);
            }

            ApplyEmissionRates();
        }

        private void ApplyEmissionRates()
        {
            bool active = !_isCulled && _intensity01 > 0.01f;
            float k = active ? _intensity01 : 0f;

            ConfigureEmitter(_primaryMistPs, active, (_palette.MaxMistParticles / 5.4f) * k);
            ConfigureEmitter(_secondaryMistPs, active, (Mathf.Max(6f, _palette.MaxMistParticles * 0.72f) / 6.0f) * k);
            ConfigureEmitter(_floatingPetalsPs, active, (_palette.MaxFloatingPetals / 4.6f) * k);
            ConfigureEmitter(_microMotesPs, active, (_palette.MaxMicroMotes / 4.0f) * k);
        }

        private static void ConfigureEmitter(ParticleSystem ps, bool active, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.enabled = active;
            em.rateOverTime = active ? Mathf.Max(0.4f, rate) : 0f;
            if (active && !ps.isPlaying) ps.Play();
            else if (!active && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private static void ApplySoftEnvelopeGradient(ParticleSystem ps, float peakAlpha)
        {
            var colLife = ps.colorOverLifetime;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(peakAlpha, 0.26f),
                    new GradientAlphaKey(peakAlpha * 0.88f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);
        }

        private static void MeasureTargetBounds(Transform root, out Vector3 centerLocal, out float radius, out float height)
        {
            centerLocal = new Vector3(0f, 1.35f, 0f);
            radius = 1.35f;
            height = 2.80f;
            if (root == null) return;

            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            bool found = false;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            Matrix4x4 rootInv = root.worldToLocalMatrix;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                string n = mf.gameObject.name;
                if (n.IndexOf("Mist", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("Vortex", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("Label", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                var b = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = rootInv * mf.transform.localToWorldMatrix;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                    if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                    if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
                    if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
                    found = true;
                }
            }

            if (found)
            {
                float spanX = Mathf.Max(0.4f, maxX - minX);
                float spanY = Mathf.Max(0.8f, maxY - minY);
                float spanZ = Mathf.Max(0.4f, maxZ - minZ);
                centerLocal = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
                radius = Mathf.Clamp(Mathf.Max(spanX, spanZ) * 0.52f, 0.70f, 4.50f);
                height = Mathf.Clamp(spanY, 1.30f, 8.50f);
            }
        }

        private static void EnsureSharedAssets()
        {
            if (_mistSizeCurve == null)
            {
                _mistSizeCurve = new AnimationCurve(
                    new Keyframe(0f, 0.62f),
                    new Keyframe(0.45f, 1.05f),
                    new Keyframe(1f, 1.38f));
            }
            if (_petalSizeCurve == null)
            {
                _petalSizeCurve = new AnimationCurve(
                    new Keyframe(0f, 0.25f),
                    new Keyframe(0.22f, 1.00f),
                    new Keyframe(0.75f, 0.82f),
                    new Keyframe(1f, 0.0f));
            }

            if (_sharedParticleShader == null)
            {
                _sharedParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Unlit/Transparent");
            }

            if (_billowingMistTex == null) _billowingMistTex = BuildBillowingMistTexture();
            if (_floatingPetalTex == null) _floatingPetalTex = BuildFloatingPetalTexture();
            if (_microStardustTex == null) _microStardustTex = BuildMicroStardustTexture();

            if (_sharedSoftAlphaMistMat == null)
                _sharedSoftAlphaMistMat = CreateParticleMaterial(_billowingMistTex, "Mat_EtherealSoftMistAlpha", additive: false);
            if (_sharedSoftAdditivePetalMat == null)
                _sharedSoftAdditivePetalMat = CreateParticleMaterial(_floatingPetalTex, "Mat_EtherealFloatingPetals", additive: true);
            if (_sharedSoftAdditiveMoteMat == null)
                _sharedSoftAdditiveMoteMat = CreateParticleMaterial(_microStardustTex, "Mat_EtherealMicroStardust", additive: true);
        }

        private static Material CreateParticleMaterial(Texture2D tex, string matName, bool additive)
        {
            var shader = _sharedParticleShader ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = additive ? 3140 : 3090;
            return mat;
        }

        /// <summary>
        /// Gera textura 128×128 de nuvem/névoa sedosa orgânica (fBm 4 oitavas + queda radial macia até alpha=0 nas bordas).
        /// Visual idêntico à bruma atmosférica fina da referência, com zero recorte quadrado!
        /// </summary>
        private static Texture2D BuildBillowingMistTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_EtherealBillowingMist128",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 0.98f)
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }

                    // fBm suave de 4 oitavas para nuvem sedosa de névoa (não círculo liso!)
                    float n = Fbm2D(nx * 2.4f + 3.1f, ny * 2.4f - 1.7f);
                    float wisp = Fbm2D(nx * 4.2f - 2.3f + n * 0.9f, ny * 4.2f + 1.4f - n * 0.7f);

                    float radial = Mathf.SmoothStep(0.96f, 0.14f, r);
                    radial *= radial; // queda macia nas extremidades -> 0 borda dura!
                    float cloudDensity = Mathf.Clamp01((0.46f + 0.54f * n) * (0.62f + 0.48f * wisp));
                    float alpha = Mathf.Clamp01(radial * cloudDensity * 0.95f);

                    byte lum = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.86f + 0.14f * wisp) * 255f);
                    pixels[y * size + x] = new Color32(lum, lum, lum, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Textura 64×64 de pétala/brasa etérea luminosa leve flutuando ao redor do monumento.</summary>
        private static Texture2D BuildFloatingPetalTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_EtherealFloatingPetal64",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1)) * 2f - 1f;
                    // Forma orgânica levemente alongada em pétala/losango suave com aura circular
                    float px = dx * 1.45f;
                    float py = dy * 0.95f + 0.16f * dx * dx;
                    float dPetal = Mathf.Sqrt(px * px + py * py);
                    float dGlow = Mathf.Sqrt(dx * dx + dy * dy);

                    float core = Mathf.Exp(-dPetal * dPetal * 7.5f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - dGlow), 2.8f) * 0.58f;
                    float edge = Mathf.SmoothStep(0.96f, 0.65f, dGlow);
                    float alpha = Mathf.Clamp01((core + halo) * edge);
                    byte lum = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.80f + 0.20f * core) * 255f);
                    pixels[y * size + x] = new Color32(lum, lum, lum, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Textura 64×64 de micro-poeira estelar circular ultra-macia.</summary>
        private static Texture2D BuildMicroStardustTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_EtherealMicroStardust64",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Exp(-r * r * 11f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.5f) * 0.45f;
                    float alpha = Mathf.Clamp01((core + halo) * Mathf.SmoothStep(0.95f, 0.62f, r));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float Fbm2D(float x, float y)
        {
            float sum = 0f;
            float amp = 0.52f;
            float freq = 1.0f;
            for (int o = 0; o < 4; o++)
            {
                sum += ValueNoise2D(x * freq, y * freq) * amp;
                freq *= 2.04f;
                amp *= 0.50f;
            }
            return Mathf.Clamp01(sum);
        }

        private static float ValueNoise2D(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            float a = Hash2D(ix, iy);
            float b = Hash2D(ix + 1, iy);
            float c = Hash2D(ix, iy + 1);
            float d = Hash2D(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        private static float Hash2D(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7FFFFFFF) / 2147483647f;
            }
        }

        private void OnDestroy()
        {
            if (_auraRoot != null)
            {
                if (Application.isPlaying) Destroy(_auraRoot);
                else DestroyImmediate(_auraRoot);
            }
        }
    }
}
