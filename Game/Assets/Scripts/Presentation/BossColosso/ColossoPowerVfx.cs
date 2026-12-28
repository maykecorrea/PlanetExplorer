using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// fx/colosso-power-aaa — VFX AAA do Especial do Colosso Caranguejo ("Bolão de Luz &amp; Retorno Devastador",
    /// <see cref="CrabBossMoveKind.Special_SwimRun_LightOrb"/>). Substitui a esfera branca chapada + disco salmão:
    /// 1) TELEGRAPH: decal projetado (profundidade) com círculo rúnico; preenche de fora para dentro durante a carga, borda
    ///    pulsa e clareia; recorte EXATO no raio de dano (<see cref="CrabBossEnergyOrbZone.RadiusMeters"/>), só no chão.
    /// 2) NÚCLEO: esfera de plasma (fresnel HDR, filamentos girando, núcleo quente, veios ciano, refração), halo de calor
    ///    (distorção pela _CameraOpaqueTexture), brilho billboard, raios aditivos até o chão, motes sugados e luz magenta.
    /// 3) IMPACTO (pool): 2 anéis de choque, estouro, flash de luz, decal de rachaduras que esfria e some, + sistemas
    ///    compartilhados de faíscas, lascas de rocha (malha, quicam no chão) e poeira; tremor de câmera pela distância.
    /// 4) TEMPO: carga em rampa → hold de antecipação de <see cref="AnticipationHoldSeconds"/> (contrai e superaquece) →
    ///    estouro no instante exato da detonação do Brain. O SFX existente (SfxEventRouter: crab_orb_spawn/loop/explode)
    ///    segue o mesmo estado do Brain; eventos OnChargeStart/OnAnticipation/OnBurst ficam como ganchos.
    /// Arte do Flow (opcional) em Resources/Textures/VFX/Colosso/*: sem ela, tudo é procedural nos shaders.
    /// </summary>
    public sealed class ColossoPowerVfx : MonoBehaviour
    {
        public const float AnticipationHoldSeconds = 0.15f;
        public const float ImpactLifetimeSeconds = 4.6f;
        public const float DecalHalfHeightMeters = 2.4f;
        /// <summary>Escala do raio externo do anel de choque em relação ao raio de dano. 1 = termina exatamente na borda.</summary>
        public const float ShockwaveOuterRadiusFactor = 1f;
        /// <summary>Vida do estouro 10→11→11b→12 (s). O recorte UV r=1 coincide com o raio de dano.</summary>
        public const float BurstLifetimeSeconds = 0.55f;
        public const string TextureDir = "Textures/VFX/Colosso/";
        public const string TexTelegraphRunes = "colosso_telegraph_runes";
        public const string TexTelegraphRingOuter = "colosso_telegraph_ring_outer";
        public const string TexTelegraphRingSoft = "colosso_telegraph_ring_soft";
        public const string TexTelegraphSigilInner = "colosso_telegraph_sigil_inner";
        public const string TexTelegraphSigilMid = "colosso_telegraph_sigil_mid";
        public const string TexEnergySwirl = "colosso_energy_swirl";
        public const string TexGroundCracks = "colosso_ground_cracks";
        public const string TexGroundCracksSpark = "colosso_ground_cracks_spark";
        public const string TexGroundCracksSmall = "colosso_ground_cracks_small";
        public const string TexGroundCracksOverflow = "colosso_ground_cracks_overflow";
        public const string TexGroundCracksAftermath = "colosso_ground_cracks_aftermath";
        public const string TexImpactBurst = "colosso_impact_burst";
        public const string TexImpactBurstSmall = "colosso_impact_burst_small";
        public const string TexImpactBurstMid = "colosso_impact_burst_mid";
        public const string TexImpactBurstPrefull = "colosso_impact_burst_prefull";
        public const string TexImpactBurstFull = "colosso_impact_burst_full";
        public const string ShaderDir = "Shaders/VFX/Colosso/";
        /// <summary>Slots de arte do Flow usados em runtime (11b substitui a 01 no impacto; 1b/1c nas 4 camadas do telegraph).</summary>
        public static readonly string[] FlowArtSlots =
        {
            TexTelegraphRunes, TexTelegraphRingOuter, TexTelegraphRingSoft, TexTelegraphSigilInner, TexTelegraphSigilMid, TexEnergySwirl,
            TexGroundCracksSpark, TexGroundCracksSmall, TexGroundCracks, TexGroundCracksOverflow, TexGroundCracksAftermath,
            TexImpactBurstSmall, TexImpactBurstMid, TexImpactBurstPrefull, TexImpactBurstFull, TexImpactBurst
        };
        /// <summary>Se true, ignora os slots de arte e usa só o procedural (captura "antes").</summary>
        public static bool ForceProcedural;

        public enum Phase { Idle, Charging, Hold, Dissipating }

        /// <summary>Gancho de tremor (amplitude, duração). Padrão: CombatCameraFeel.</summary>
        public static Action<float, float> CameraShake = (a, d) => CombatCameraFeel.TriggerShake(a, d);
        /// <summary>Câmera para LOD/billboards. Padrão: Camera.main.</summary>
        public static Func<Camera> ViewCamera = () => Camera.main;

        public event Action<Vector3> OnChargeStart;
        public event Action<Vector3> OnAnticipation;
        public event Action<Vector3> OnBurst;

        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public float TelegraphRadiusMeters => _telegraph != null ? _telegraph.transform.localScale.x * 0.5f : 0f;
        public int ImpactsActive => _impactPool != null ? _impactPool.ActiveCount : 0;
        public int ImpactsPooled => _impactPool != null ? _impactPool.InactiveCount : 0;
        public int ImpactsCreated => _impactPool != null ? _impactPool.CreatedCount : 0;
        public int ActiveArcCount { get; private set; }
        public int Lod { get; private set; }
        public float ChargeNormalized { get; private set; }
        public float HoldNormalized { get; private set; }
        public Vector3 Center { get; private set; }

        private static readonly int TimeId = Shader.PropertyToID("_ColossoVfxTime");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int HoldId = Shader.PropertyToID("_Hold");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int ChargeId = Shader.PropertyToID("_Charge");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int RadiusId = Shader.PropertyToID("_RadiusM");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int TintId = Shader.PropertyToID("_TintColor");

        private static readonly Color Magenta = new Color(1f, 0.32f, 0.92f);
        private static readonly Color MagentaHdr = new Color(3.0f, 0.38f, 2.5f);
        private static readonly Color Cyan = new Color(0.45f, 0.95f, 1f);

        private Func<float, float, float> _groundY;
        private float _time;
        private float _radius = CrabBossCombatBrain.SpecialOrbRadiusMeters;
        private bool _charging, _holdFired;
        private float _appear, _dissipate, _lastBurstTime = -99f, _arcTimer;
        private System.Random _rng = new System.Random(1337);

        // carga (instância única, reaproveitada)
        private Transform _chargeRoot;
        private MeshRenderer _telegraph;
        private Material _telegraphMat;
        private Transform _orb, _haze, _halo;
        private Material _orbMat, _hazeMat, _haloMat;
        private Light _orbLight;
        private readonly List<LineRenderer> _arcs = new List<LineRenderer>();
        private ParticleSystem _suck, _rise;

        // impacto
        private Transform _sharedRoot;
        private ParticleSystem _sparks, _debris, _dust;
        private Transform _debrisPlane;
        private ColossoVfxPool<ImpactInstance> _impactPool;
        private readonly List<ImpactInstance> _liveImpacts = new List<ImpactInstance>();
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private CrabBossEnergyOrbZone _boundOrb;

        private static Mesh _sphereMesh, _cubeMesh, _quadMesh, _ringMesh, _rockMesh;
        private const int MaxArcs = 6;

        // ===================== API =====================

        public static ColossoPowerVfx Create(Func<float, float, float> groundY, string name = "BossSpecial_BolaoDeLuz_VFX")
        {
            var go = new GameObject(name);
            var fx = go.AddComponent<ColossoPowerVfx>();
            fx._groundY = groundY ?? ((x, z) => 0f);
            fx.Build();
            return fx;
        }

        /// <summary>Raio visual do telegraph para uma zona do Brain — sempre igual ao raio de dano.</summary>
        public static float TelegraphRadiusFor(CrabBossEnergyOrbZone orb) => orb != null ? orb.RadiusMeters : CrabBossCombatBrain.SpecialOrbRadiusMeters;

        /// <summary>Limpa carga, partículas e impactos ativos (rewind, troca de cérebro ou disable).</summary>
        public void ResetVfxState()
        {
            _charging = false;
            _holdFired = false;
            _appear = 0f;
            _dissipate = 0f;
            _lastBurstTime = -99f;
            _arcTimer = 0f;
            ChargeNormalized = 0f;
            HoldNormalized = 0f;
            CurrentPhase = Phase.Idle;
            ActiveArcCount = 0;
            EndChargeVisuals();
            for (int n = _liveImpacts.Count - 1; n >= 0; n--)
            {
                var inst = _liveImpacts[n];
                if (inst == null) continue;
                inst.Age = 0f;
                if (inst.Flash != null) { inst.Flash.intensity = 0f; inst.Flash.enabled = false; }
                _impactPool?.Release(inst);
            }
            _liveImpacts.Clear();
            if (_sparks != null) _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_debris != null) _debris.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_dust != null) _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>Avança tudo pelo estado do Brain. listener = alvo/herói (tremor pela distância).</summary>
        public void Tick(CrabBossEnergyOrbZone orb, float dt, Vector3 listener)
        {
            if (orb != null && _boundOrb != null && !ReferenceEquals(_boundOrb, orb))
                ResetVfxState();
            if (orb != null) _boundOrb = orb;

            _time += dt;
            Shader.SetGlobalFloat(TimeId, _time);
            bool active = orb != null && orb.IsActive && !orb.HasDetonated;
            if (active)
            {
                if (!_charging) BeginCharge(orb);
                float total = Mathf.Max(0.05f, orb.TotalDelaySeconds);
                float rem = Mathf.Clamp(orb.RemainingDelaySeconds, 0f, total);
                float hold = Mathf.Min(AnticipationHoldSeconds, total * 0.5f);
                ChargeNormalized = Mathf.Clamp01((total - rem) / Mathf.Max(0.01f, total - hold));
                HoldNormalized = Mathf.Clamp01((hold - rem) / Mathf.Max(0.01f, hold));
                if (HoldNormalized > 0f && !_holdFired)
                {
                    _holdFired = true;
                    CurrentPhase = Phase.Hold;
                    CameraShake?.Invoke(0.06f, 0.15f);
                    OnAnticipation?.Invoke(Center);
                }
                UpdateCharge(dt);
            }
            else if (_charging)
            {
                _charging = false;
                if (orb != null && orb.HasDetonated) { EndChargeVisuals(); Burst(Center, _radius, listener); }
                else { CurrentPhase = Phase.Dissipating; _dissipate = 0f; }
            }
            if (CurrentPhase == Phase.Dissipating) UpdateDissipate(dt);
            UpdateImpacts(dt);
        }

        /// <summary>Chamado pelo combate quando o dano massivo sai; só estoura se o Tick ainda não estourou (evita duplicar).</summary>
        public void NotifyGameplayImpact(Vector3 center, float radius, Vector3 listener)
        {
            if (_time - _lastBurstTime < 0.6f) return;
            if (_charging) { _charging = false; EndChargeVisuals(); }
            Burst(center, radius, listener);
        }

        /// <summary>Estouro do impacto (público para harness/testes).</summary>
        public void Burst(Vector3 center, float radius, Vector3 listener)
        {
            _lastBurstTime = _time;
            _radius = radius;
            int lod = ComputeLod(center);
            float pk = lod == 0 ? 1f : (lod == 1 ? 0.5f : 0f);
            var inst = _impactPool.Rent();
            inst.Age = 0f;
            inst.Radius = radius;
            inst.Root.position = center;
            inst.Root.gameObject.SetActive(true);
            // escala 2R: UV r=1 e o recorte do decal coincidem com o raio de dano (7,5 m)
            SetDecalScale(inst.Cracks.transform, radius);
            inst.Cracks.transform.localRotation = Quaternion.Euler(0f, (float)_rng.NextDouble() * 360f, 0f);
            if (inst.CrackMat != null)
            {
                inst.CrackMat.SetFloat(SeedId, (float)_rng.NextDouble() * 10f);
                inst.CrackMat.SetFloat(RadiusId, radius);
                inst.CrackMat.SetFloat("_CrackAge", 0f);
            }
            _liveImpacts.Add(inst);

            if (pk > 0f)
            {
                Vector3 c = center + Vector3.up * 0.15f;
                _debrisPlane.position = center + Vector3.up * 0.02f;
                EmitRadial(_sparks, c + Vector3.up * 0.6f, Mathf.RoundToInt(110 * pk), 0.4f, 7f, 19f, 0.15f, new Color(1f, 0.55f, 0.95f));
                EmitRadial(_sparks, c + Vector3.up * 0.4f, Mathf.RoundToInt(40 * pk), 0.4f, 5f, 12f, 0.05f, new Color(0.6f, 0.95f, 1f));
                EmitRadial(_debris, c, Mathf.RoundToInt(34 * pk), radius * 0.35f, 4f, 10.5f, 0.9f, Color.white);
                EmitDust(center, radius, Mathf.RoundToInt(34 * pk));
            }
            // tremor pela distância do herói ao centro (dentro da área = forte)
            float dist = Vector2.Distance(new Vector2(listener.x, listener.z), new Vector2(center.x, center.z));
            float amp = Mathf.Lerp(0.62f, 0.07f, Mathf.Clamp01((dist - radius * 0.4f) / 32f));
            CameraShake?.Invoke(amp, Mathf.Lerp(0.55f, 0.25f, Mathf.Clamp01(dist / 40f)));
            CurrentPhase = Phase.Idle;
            OnBurst?.Invoke(center);
        }

        // ===================== Construção =====================

        private void Build()
        {
            EnsureMeshes();
            _impactPool = new ColossoVfxPool<ImpactInstance>(CreateImpact, OnRentImpact, OnReleaseImpact);
            _chargeRoot = new GameObject("ChargeRoot").transform;
            _chargeRoot.SetParent(transform, false);

            _telegraphMat = NewMat("PD_ColossoGroundDecal", "PlanetDiscover/VFX/ColossoGroundDecal", "ColossoTelegraph");
            if (_telegraphMat != null)
            {
                _telegraphMat.SetFloat("_Mode", 0f);
                ApplyTex(_telegraphMat, "_RuneTex", "_UseRuneTex", TexTelegraphRunes, TextureWrapMode.Clamp);
                ApplyTex(_telegraphMat, "_OuterTex", "_UseOuterTex", TexTelegraphRingOuter, TextureWrapMode.Clamp);
                ApplyTex(_telegraphMat, "_SoftRingTex", "_UseSoftRing", TexTelegraphRingSoft, TextureWrapMode.Clamp);
                ApplyTex(_telegraphMat, "_SigilTex", "_UseSigilTex", TexTelegraphSigilInner, TextureWrapMode.Clamp);
                ApplyTex(_telegraphMat, "_SigilMidTex", "_UseSigilMid", TexTelegraphSigilMid, TextureWrapMode.Clamp);
            }
            _telegraph = MeshObj("Telegraph_RunicCircle", _chargeRoot, _cubeMesh, _telegraphMat);
            SetDecalScale(_telegraph.transform, _radius);

            _orbMat = NewMat("PD_ColossoEnergyOrb", "PlanetDiscover/VFX/ColossoEnergyOrb", "ColossoOrbCore");
            if (_orbMat != null) { _orbMat.SetFloat("_Layer", 0f); ApplyTex(_orbMat, "_SwirlTex", "_UseSwirlTex", TexEnergySwirl, TextureWrapMode.Repeat); }
            _orb = MeshObj("EnergyCore", _chargeRoot, _sphereMesh, _orbMat).transform;
            _hazeMat = NewMat("PD_ColossoEnergyOrb", "PlanetDiscover/VFX/ColossoEnergyOrb", "ColossoOrbHeatHaze");
            if (_hazeMat != null) { _hazeMat.SetFloat("_Layer", 1f); _hazeMat.renderQueue = 3015; }
            _haze = MeshObj("HeatHaze", _orb, _sphereMesh, _hazeMat).transform;
            _haze.localScale = Vector3.one * 1.45f;
            _haloMat = ParticleMat("ColossoOrbHalo", 7f, new Color(0.55f, 0.12f, 0.85f), false);
            _halo = MeshObj("Halo", _chargeRoot, _quadMesh, _haloMat).transform;

            var lg = new GameObject("OrbPointLight");
            lg.transform.SetParent(_orb, false);
            _orbLight = lg.AddComponent<Light>();
            _orbLight.type = LightType.Point;
            _orbLight.color = new Color(0.55f, 0.25f, 0.85f);
            _orbLight.shadows = LightShadows.None;
            _orbLight.renderMode = LightRenderMode.ForcePixel;

            var arcMat = ParticleMat("ColossoArc", 5f, new Color(1.5f, 0.35f, 2.6f), false);
            for (int i = 0; i < MaxArcs; i++)
            {
                var go = new GameObject("Arc_" + i);
                go.transform.SetParent(_chargeRoot, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = arcMat;
                lr.useWorldSpace = true;
                lr.positionCount = 12;
                lr.textureMode = LineTextureMode.Stretch;
                lr.alignment = LineAlignment.View;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                _arcs.Add(lr);
            }

            var glowMat = ParticleMat("ColossoMote", 1f, new Color(1.2f, 0.35f, 1.5f), true);
            _suck = MakeSystem("SuckMotes", _orb, glowMat, ParticleSystemSimulationSpace.Local, 400);
            {
                var m = _suck.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f); m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.26f);
                var sh = _suck.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 5.5f; sh.radiusThickness = 0.15f;
                var vol = _suck.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = 0f; vol.y = 0f; vol.z = 0f; vol.radial = new ParticleSystem.MinMaxCurve(-9f, -6f);
                var col = _suck.colorOverLifetime; col.enabled = true; col.color = FadeInOut(0.2f, 0.85f);
                var em = _suck.emission; em.enabled = true; em.rateOverTime = 0f;
            }
            _rise = MakeSystem("GroundRiseMotes", _chargeRoot, glowMat, ParticleSystemSimulationSpace.World, 300);
            {
                var m = _rise.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f); m.gravityModifier = -0.08f;
                var sh = _rise.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = _radius; sh.radiusThickness = 1f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = _rise.colorOverLifetime; col.enabled = true; col.color = FadeInOut(0.2f, 0.7f);
                var em = _rise.emission; em.enabled = true; em.rateOverTime = 0f;
            }
            _chargeRoot.gameObject.SetActive(false);

            // compartilhados do impacto
            _sharedRoot = new GameObject("ImpactShared").transform;
            _sharedRoot.SetParent(transform, false);
            _debrisPlane = new GameObject("DebrisGroundPlane").transform;
            _debrisPlane.SetParent(_sharedRoot, false);

            var sparkMat = ParticleMat("ColossoSpark", 3f, new Color(2.0f, 0.85f, 1.4f), false);
            _sparks = MakeSystem("Sparks", _sharedRoot, sparkMat, ParticleSystemSimulationSpace.World, 600);
            {
                var m = _sparks.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.95f); m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
                m.gravityModifier = 1.1f;
                var limit = _sparks.limitVelocityOverLifetime; limit.enabled = true; limit.limit = 30f; limit.dampen = 0.08f;
                var col = _sparks.colorOverLifetime; col.enabled = true; col.color = FadeInOut(0.0f, 0.55f);
                var r = _sparks.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.055f; r.lengthScale = 1.4f;
            }
            var debrisMat = NewMat("PD_ColossoDebris", "PlanetDiscover/VFX/ColossoDebris", "ColossoDebris");
            _debris = MakeSystem("RockDebris", _sharedRoot, debrisMat, ParticleSystemSimulationSpace.World, 300);
            {
                var m = _debris.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f); m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.55f);
                m.gravityModifier = 2.1f; m.startRotation3D = true;
                m.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); m.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var rot = _debris.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-7f, 7f); rot.y = new ParticleSystem.MinMaxCurve(-7f, 7f); rot.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
                var colm = _debris.collision; colm.enabled = true; colm.type = ParticleSystemCollisionType.Planes; colm.SetPlane(0, _debrisPlane);
                colm.bounce = 0.28f; colm.dampen = 0.45f; colm.lifetimeLoss = 0f; colm.radiusScale = 0.5f;
                // cor de vértice: a = calor da brasa (esfria com a vida)
                var col = _debris.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.15f, 0.5f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sol = _debris.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
                var r = _debris.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = _rockMesh; r.shadowCastingMode = ShadowCastingMode.On; r.enableGPUInstancing = true;
            }
            var dustMat = ParticleMat("ColossoDust", 4f, new Color(0.07f, 0.07f, 0.09f), true);
            if (dustMat != null) dustMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _dust = MakeSystem("Dust", _sharedRoot, dustMat, ParticleSystemSimulationSpace.World, 300);
            {
                var m = _dust.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f); m.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); m.gravityModifier = -0.03f;
                var limit = _dust.limitVelocityOverLifetime; limit.enabled = true; limit.limit = 0.6f; limit.dampen = 0.1f;
                var sol = _dust.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f));
                var col = _dust.colorOverLifetime; col.enabled = true; col.color = FadeInOut(0.08f, 0.45f);
                var rol = _dust.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
                _dust.GetComponent<ParticleSystemRenderer>().sortingFudge = 4f;
            }
        }

        private sealed class ImpactInstance
        {
            public Transform Root;
            public MeshRenderer Cracks; public Material CrackMat;
            public Transform RingA, RingB, BurstQuad; public Material RingAMat, RingBMat, BurstMat;
            public Light Flash;
            public float Age, Radius;
        }

        private ImpactInstance CreateImpact()
        {
            var i = new ImpactInstance();
            i.Root = new GameObject("Impact_" + _impactPool.CreatedCount).transform;
            i.Root.SetParent(transform, false);
            i.CrackMat = NewMat("PD_ColossoGroundDecal", "PlanetDiscover/VFX/ColossoGroundDecal", "ColossoCracks");
            if (i.CrackMat != null)
            {
                i.CrackMat.SetFloat("_Mode", 1f);
                ApplyTex(i.CrackMat, "_CrackTex", "_UseCrackTex", TexGroundCracks, TextureWrapMode.Clamp);
                ApplyTex(i.CrackMat, "_CrackSpark", "_UseCrackSpark", TexGroundCracksSpark, TextureWrapMode.Clamp);
                ApplyTex(i.CrackMat, "_CrackSmall", "_UseCrackSmall", TexGroundCracksSmall, TextureWrapMode.Clamp);
                ApplyTex(i.CrackMat, "_CrackOverflow", "_UseCrackOverflow", TexGroundCracksOverflow, TextureWrapMode.Clamp);
                ApplyTex(i.CrackMat, "_CrackAftermath", "_UseCrackAftermath", TexGroundCracksAftermath, TextureWrapMode.Clamp);
                bool seq = !ForceProcedural && LoadSlot(TexGroundCracksSpark) != null && LoadSlot(TexGroundCracksSmall) != null
                    && LoadSlot(TexGroundCracks) != null && LoadSlot(TexGroundCracksOverflow) != null;
                i.CrackMat.SetFloat("_UseCrackSeq", seq ? 1f : 0f);
                i.CrackMat.renderQueue = 2995;
            }
            i.Cracks = MeshObj("Decal_RadialCracks", i.Root, _cubeMesh, i.CrackMat);
            i.RingAMat = ParticleMat("ColossoShockRingA", 2f, new Color(0.85f, 0.22f, 1.35f), true);
            i.RingA = MeshObj("ShockwaveRing", i.Root, _ringMesh, i.RingAMat).transform;
            i.RingA.localPosition = Vector3.up * 0.35f;
            i.RingBMat = ParticleMat("ColossoShockRingB", 2f, new Color(0.30f, 0.28f, 0.95f), true);
            i.RingB = MeshObj("ShockwaveRingInner", i.Root, _ringMesh, i.RingBMat).transform;
            i.RingB.localPosition = Vector3.up * 0.2f;
            bool burstSeq = !ForceProcedural
                && LoadSlot(TexImpactBurstSmall) != null && LoadSlot(TexImpactBurstMid) != null
                && LoadSlot(TexImpactBurstPrefull) != null && LoadSlot(TexImpactBurstFull) != null;
            var burstTex = ForceProcedural ? null : (LoadSlot(TexImpactBurstPrefull) ?? LoadSlot(TexImpactBurst));
            i.BurstMat = ParticleMat("ColossoImpactBurst", burstSeq ? 8f : (burstTex != null ? 0f : 6f), new Color(1.15f, 0.18f, 1.05f), true);
            if (i.BurstMat != null)
            {
                if (burstSeq)
                {
                    ApplyTex(i.BurstMat, "_BurstTex0", "_UseBurstSeq", TexImpactBurstSmall, TextureWrapMode.Clamp);
                    ApplyTex(i.BurstMat, "_BurstTex1", "_UseBurstSeq", TexImpactBurstMid, TextureWrapMode.Clamp);
                    ApplyTex(i.BurstMat, "_BurstTex2", "_UseBurstSeq", TexImpactBurstPrefull, TextureWrapMode.Clamp);
                    ApplyTex(i.BurstMat, "_BurstTex3", "_UseBurstSeq", TexImpactBurstFull, TextureWrapMode.Clamp);
                    i.BurstMat.SetFloat("_UseBurstSeq", 1f);
                }
                else if (burstTex != null)
                {
                    burstTex.wrapMode = TextureWrapMode.Clamp;
                    i.BurstMat.SetTexture("_MainTex", burstTex);
                    i.BurstMat.SetFloat("_UseBurstSeq", 0f);
                }
            }
            i.BurstQuad = MeshObj("ImpactBurst", i.Root, _quadMesh, i.BurstMat).transform;
            var lg = new GameObject("ImpactFlash");
            lg.transform.SetParent(i.Root, false);
            lg.transform.localPosition = Vector3.up * 2.6f;
            i.Flash = lg.AddComponent<Light>();
            i.Flash.type = LightType.Point; i.Flash.color = new Color(1.0f, 0.72f, 0.85f); i.Flash.shadows = LightShadows.None;
            i.Root.gameObject.SetActive(false);
            return i;
        }

        private static void OnRentImpact(ImpactInstance i) { }
        private static void OnReleaseImpact(ImpactInstance i) { if (i.Root != null) i.Root.gameObject.SetActive(false); }

        // ===================== Carga =====================

        private void BeginCharge(CrabBossEnergyOrbZone orb)
        {
            _charging = true; _holdFired = false; _appear = 0f; _arcTimer = 0f;
            CurrentPhase = Phase.Charging;
            _radius = TelegraphRadiusFor(orb);
            float gy = _groundY(orb.CenterX, orb.CenterZ);
            Center = new Vector3(orb.CenterX, gy, orb.CenterZ);
            _chargeRoot.position = Center;
            _chargeRoot.gameObject.SetActive(true);
            SetDecalScale(_telegraph.transform, _radius);
            if (_telegraphMat != null) { _telegraphMat.SetFloat(RadiusId, _radius); _telegraphMat.SetFloat(SeedId, (float)_rng.NextDouble() * 10f); }
            var sh = _rise.shape; sh.radius = _radius * 0.95f;
            _suck.Clear(); _rise.Clear();
            _suck.Play(); _rise.Play();
            OnChargeStart?.Invoke(Center);
        }

        private void UpdateCharge(float dt)
        {
            _appear += dt;
            float c = ChargeNormalized, h = HoldNormalized;
            float ce = 1f - (1f - c) * (1f - c);
            Lod = ComputeLod(Center);
            float appear = Mathf.Clamp01(_appear / 0.18f);

            if (_telegraphMat != null)
            {
                _telegraphMat.SetFloat(ProgressId, c);
                _telegraphMat.SetFloat(HoldId, h);
                _telegraphMat.SetFloat(FadeId, appear);
            }

            float wobble = 1f + 0.05f * Mathf.Sin(_time * (8f + 20f * c));
            float diam = Mathf.Lerp(0.7f, 2.5f, ce) * wobble * Mathf.Lerp(1f, 0.7f, h) * appear;
            float height = Mathf.Lerp(2.4f, 3.3f, ce) + 0.22f * Mathf.Sin(_time * 1.7f) - 0.5f * h;
            _orb.localPosition = Vector3.up * height;
            _orb.localScale = Vector3.one * Mathf.Max(0.01f, diam);
            if (_orbMat != null) { _orbMat.SetFloat(ChargeId, c); _orbMat.SetFloat(HoldId, h); _orbMat.SetFloat(AlphaId, 1f); }
            if (_hazeMat != null) { _hazeMat.SetFloat(ChargeId, c); _hazeMat.SetFloat(HoldId, h); _hazeMat.SetFloat(AlphaId, 1f); }
            _haze.gameObject.SetActive(Lod == 0);

            var cam = ViewCamera?.Invoke();
            _halo.position = _orb.position;
            float haloSize = diam * Mathf.Lerp(2.15f, 2.7f, c) * (1f + 0.25f * h);
            _halo.localScale = Vector3.one * haloSize;
            if (cam != null) _halo.rotation = Quaternion.LookRotation(_halo.position - cam.transform.position, cam.transform.up);
            if (_haloMat != null) _haloMat.SetFloat(FadeId, Mathf.Lerp(0.28f, 0.7f, c) * (1f + 0.25f * h));

            // luz: rampa, "vácuo" no hold (cai), o flash do impacto devolve
            _orbLight.range = _radius * 2.7f;
            _orbLight.intensity = Mathf.Lerp(4f, 16f, ce) * Mathf.Lerp(1f, 0.35f, h) * appear * (1f + 0.08f * Mathf.Sin(_time * 23f));

            var suckEm = _suck.emission; suckEm.rateOverTime = Lod >= 2 ? 0f : Mathf.Lerp(25f, 160f, c) * (Lod == 1 ? 0.4f : 1f) * (1f - h);
            var suckSh = _suck.shape; suckSh.radius = Mathf.Lerp(3.5f, 6.5f, c);
            var riseEm = _rise.emission; riseEm.rateOverTime = Lod >= 2 ? 0f : Mathf.Lerp(18f, 90f, c) * (Lod == 1 ? 0.4f : 1f);

            UpdateArcs(dt, c, h, diam);
        }

        private void UpdateArcs(float dt, float c, float h, float orbDiam)
        {
            int want = Lod >= 2 ? 0 : Mathf.RoundToInt(Mathf.Lerp(1f, MaxArcs, c) * (Lod == 1 ? 0.4f : 1f));
            if (h > 0f) want = Lod >= 2 ? 0 : 2;      // no hold a energia se recolhe
            ActiveArcCount = want;
            _arcTimer -= dt;
            bool regen = _arcTimer <= 0f;
            if (regen) _arcTimer = 0.055f;
            Vector3 o = _orb.position;
            float orbR = orbDiam * 0.5f;
            for (int i = 0; i < _arcs.Count; i++)
            {
                var lr = _arcs[i];
                bool on = i < want;
                lr.enabled = on;
                if (!on || !regen) continue;
                bool crawl = (i % 3 == 2) || h > 0f;       // alguns arcos correm pela superfície do núcleo
                Vector3 dirA = RandDir(-0.35f);
                Vector3 a = o + dirA * orbR * 0.95f;
                Vector3 b;
                if (crawl) b = o + Vector3.Slerp(dirA, RandDir(-1f), 0.7f).normalized * orbR * 1.05f;
                else
                {
                    float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                    float rr = _radius * Mathf.Lerp(0.25f, 0.9f, (float)_rng.NextDouble());
                    float bx = Center.x + Mathf.Cos(ang) * rr, bz = Center.z + Mathf.Sin(ang) * rr;
                    b = new Vector3(bx, _groundY(bx, bz) + 0.05f, bz);
                }
                int n = lr.positionCount;
                float jag = Vector3.Distance(a, b) * (crawl ? 0.12f : 0.09f);
                Vector3 side = Vector3.Cross((b - a).normalized, Vector3.up);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)(n - 1);
                    Vector3 p = Vector3.Lerp(a, b, t);
                    if (crawl) p = o + (p - o).normalized * Mathf.Lerp(orbR * 0.95f, orbR * 1.05f, Mathf.Sin(t * Mathf.PI)) * 1.08f;
                    else p += Vector3.up * Mathf.Sin(t * Mathf.PI) * jag * 1.6f;
                    float env = Mathf.Sin(t * Mathf.PI);
                    p += (side * ((float)_rng.NextDouble() * 2f - 1f) + Vector3.up * ((float)_rng.NextDouble() * 2f - 1f) * 0.6f) * jag * env;
                    lr.SetPosition(k, p);
                }
                float w = Mathf.Lerp(0.14f, 0.32f, c) * (crawl ? 0.6f : 1f);
                lr.startWidth = w; lr.endWidth = w * 0.45f;
                float flick = 0.55f + 0.45f * (float)_rng.NextDouble();
                var col = new Color(1f, 1f, 1f, flick);
                lr.startColor = col; lr.endColor = new Color(0.8f, 0.9f, 1f, flick * 0.8f);
            }
        }

        private void EndChargeVisuals()
        {
            for (int i = 0; i < _arcs.Count; i++) if (_arcs[i] != null) _arcs[i].enabled = false;
            ActiveArcCount = 0;
            if (_suck != null) _suck.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_rise != null) _rise.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (_chargeRoot != null) _chargeRoot.gameObject.SetActive(false);
        }

        private void UpdateDissipate(float dt)
        {
            _dissipate += dt;
            float k = 1f - Mathf.Clamp01(_dissipate / 0.4f);
            _orb.localScale *= Mathf.Lerp(0.82f, 1f, k);
            if (_orbMat != null) _orbMat.SetFloat(AlphaId, k);
            if (_hazeMat != null) _hazeMat.SetFloat(AlphaId, k);
            if (_telegraphMat != null) _telegraphMat.SetFloat(FadeId, k);
            if (_haloMat != null) _haloMat.SetFloat(FadeId, k * 0.5f);
            _orbLight.intensity *= k;
            for (int i = 0; i < _arcs.Count; i++) _arcs[i].enabled = false;
            if (k <= 0f) { EndChargeVisuals(); CurrentPhase = Phase.Idle; }
        }

        // ===================== Impacto =====================

        private void UpdateImpacts(float dt)
        {
            var cam = _liveImpacts.Count > 0 ? ViewCamera?.Invoke() : null;
            for (int n = _liveImpacts.Count - 1; n >= 0; n--)
            {
                var i = _liveImpacts[n];
                i.Age += dt;
                float a = i.Age, R = i.Radius;
                // anel A: fino, cresce até o raio de dano e some. anel B: também fino e breve — nunca um disco chapado
                float pa = Mathf.Clamp01(a / 0.42f), pb = Mathf.Clamp01((a - 0.04f) / 0.28f);
                float ea = 1f - Mathf.Pow(1f - pa, 3f), eb = 1f - Mathf.Pow(1f - pb, 2f);
                float rA = Mathf.Lerp(0.8f, R * ShockwaveOuterRadiusFactor, ea);
                i.RingA.gameObject.SetActive(pa < 1f);
                i.RingA.localScale = new Vector3(rA, 1f, rA);
                if (i.RingAMat != null) { i.RingAMat.SetFloat(FadeId, (1f - pa * pa) * 0.85f); i.RingAMat.SetFloat(ProgressId, pa); }
                i.RingB.gameObject.SetActive(pb < 1f && a >= 0.04f);
                float rB = Mathf.Lerp(0.6f, R * 0.55f, eb);
                i.RingB.localScale = new Vector3(rB, 1f, rB);
                if (i.RingBMat != null) { i.RingBMat.SetFloat(FadeId, (1f - pb) * (1f - pb) * 0.45f); i.RingBMat.SetFloat(ProgressId, pb); }
                // estouro billboard: escala pico 2R (diâmetro = 15 m) para UV r=1 = raio de dano; giro leve da espiral
                float pq = Mathf.Clamp01(a / BurstLifetimeSeconds);
                i.BurstQuad.gameObject.SetActive(pq < 1f);
                i.BurstQuad.localPosition = Vector3.up * 1.2f;
                i.BurstQuad.localScale = Vector3.one * Mathf.Lerp(R * 1.72f, R * 2f, 1f - (1f - pq) * (1f - pq));
                if (cam != null) i.BurstQuad.rotation = Quaternion.LookRotation(i.BurstQuad.position - cam.transform.position, cam.transform.up);
                if (i.BurstMat != null)
                {
                    i.BurstMat.SetFloat(FadeId, 1f - pq * pq);
                    i.BurstMat.SetFloat(ProgressId, pq);
                    i.BurstMat.SetFloat("_BurstAge", a);
                    i.BurstMat.SetFloat("_BurstSpin", a * 0.55f);
                }
                // flash
                float pf = Mathf.Clamp01(a / 0.5f);
                i.Flash.range = R * 3.4f;
                i.Flash.intensity = 24f * (1f - pf) * (1f - pf);
                i.Flash.enabled = pf < 1f;
                // rachaduras: crescimento 04→06→02+07 e aftermath 08; brasa esfria e some
                float fade = a < 0.7f ? 1f : 1f - Mathf.Clamp01((a - 0.7f) / (ImpactLifetimeSeconds - 0.7f));
                if (i.CrackMat != null) { i.CrackMat.SetFloat(FadeId, fade); i.CrackMat.SetFloat("_CrackAge", a); }
                if (a >= ImpactLifetimeSeconds)
                {
                    _liveImpacts.RemoveAt(n);
                    _impactPool.Release(i);
                }
            }
        }

        private void EmitRadial(ParticleSystem ps, Vector3 pos, int count, float spread, float vMin, float vMax, float upBias, Color color)
        {
            if (ps == null || count <= 0) return;
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int k = 0; k < count; k++)
            {
                Vector3 d = RandDir(0f); d.y = Mathf.Abs(d.y) * 0.8f + upBias; d.Normalize();
                ep.position = pos + new Vector3(Rnd(-spread, spread), 0f, Rnd(-spread, spread));
                ep.velocity = d * Rnd(vMin, vMax);
                ep.startColor = color;
                ps.Emit(ep, 1);
            }
        }

        private void EmitDust(Vector3 center, float radius, int count)
        {
            if (_dust == null || count <= 0) return;
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int k = 0; k < count; k++)
            {
                float ang = k / (float)count * Mathf.PI * 2f + Rnd(-0.2f, 0.2f);
                float rr = radius * Rnd(0.15f, 0.85f);
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                float x = center.x + dir.x * rr, z = center.z + dir.z * rr;
                ep.position = new Vector3(x, _groundY(x, z) + 0.6f, z);
                ep.velocity = dir * Rnd(2f, 6f) + Vector3.up * Rnd(0.3f, 1.4f);
                ep.startColor = new Color(0.16f, 0.15f, 0.16f, Rnd(0.50f, 0.75f));
                _dust.Emit(ep, 1);
            }
        }

        // ===================== Util =====================

        private int ComputeLod(Vector3 p)
        {
            var cam = ViewCamera?.Invoke();
            if (cam == null) return 0;
            float d = Vector3.Distance(cam.transform.position, p);
            return d < 48f ? 0 : (d < 85f ? 1 : 2);
        }

        private float Rnd(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        private Vector3 RandDir(float minY)
        {
            for (int k = 0; k < 8; k++)
            {
                var v = new Vector3(Rnd(-1f, 1f), Rnd(-1f, 1f), Rnd(-1f, 1f));
                float m = v.sqrMagnitude;
                if (m > 0.01f && m <= 1f) { v /= Mathf.Sqrt(m); if (v.y >= minY) return v; }
            }
            return Vector3.up;
        }

        private static void SetDecalScale(Transform t, float radius) => t.localScale = new Vector3(radius * 2f, DecalHalfHeightMeters * 2f, radius * 2f);

        private static Gradient FadeInOut(float inAt, float outFrom)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, Mathf.Max(0.01f, inAt)), new GradientAlphaKey(1f, outFrom), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        public static Shader LoadShader(string resName, string shaderName)
        {
            var s = Resources.Load<Shader>(ShaderDir + resName);
            return s != null ? s : Shader.Find(shaderName);
        }

        public static Texture2D LoadSlot(string slot) => Resources.Load<Texture2D>(TextureDir + slot);

        private Material NewMat(string res, string shaderName, string name)
        {
            var s = LoadShader(res, shaderName);
            if (s == null) { Debug.LogWarning("[ColossoPowerVfx] shader ausente: " + shaderName); return null; }
            var m = new Material(s) { name = name };
            _ownedMaterials.Add(m);
            return m;
        }

        private Material ParticleMat(string name, float shape, Color tintHdr, bool soft)
        {
            var m = NewMat("PD_ColossoParticle", "PlanetDiscover/VFX/ColossoParticle", name);
            if (m == null) return null;
            m.SetFloat("_Shape", shape);
            m.SetColor(TintId, tintHdr);
            m.SetFloat("_SoftDist", soft ? 0.6f : 0f);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            return m;
        }

        private static void ApplyTex(Material m, string texProp, string useProp, string slot, TextureWrapMode wrap)
        {
            if (ForceProcedural) { m.SetFloat(useProp, 0f); return; }
            var t = LoadSlot(slot);
            if (t != null) { t.wrapMode = wrap; m.SetTexture(texProp, t); m.SetFloat(useProp, 1f); }
            else m.SetFloat(useProp, 0f);
        }

        private static MeshRenderer MeshObj(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mr;
        }

        private static ParticleSystem MakeSystem(string name, Transform parent, Material mat, ParticleSystemSimulationSpace space, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 2f; main.playOnAwake = false;
            main.simulationSpace = space; main.maxParticles = max;
            main.startSpeed = 0f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static void EnsureMeshes()
        {
            if (_sphereMesh == null) _sphereMesh = PrimitiveMesh(PrimitiveType.Sphere);
            if (_cubeMesh == null) _cubeMesh = PrimitiveMesh(PrimitiveType.Cube);
            if (_quadMesh == null) _quadMesh = PrimitiveMesh(PrimitiveType.Quad);
            if (_ringMesh == null) _ringMesh = RingMesh(128, 0.93f);
            if (_rockMesh == null) _rockMesh = GenesisVfxKit.RockChunkMesh(11);
        }

        private static Mesh PrimitiveMesh(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var m = go.GetComponent<MeshFilter>().sharedMesh;
            Kill(go);
            return m;
        }

        /// <summary>Anel plano (raio externo 1): uv.x ao redor, uv.y 0 (dentro) .. 1 (borda).</summary>
        public static Mesh RingMesh(int seg, float inner)
        {
            var v = new Vector3[(seg + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * inner; v[i * 2 + 1] = d;
                uv[i * 2] = new Vector2(i / (float)seg, 0f); uv[i * 2 + 1] = new Vector2(i / (float)seg, 1f);
                if (i < seg)
                {
                    int b = i * 2, t = i * 6;
                    tri[t] = b; tri[t + 1] = b + 1; tri[t + 2] = b + 2; tri[t + 3] = b + 1; tri[t + 4] = b + 3; tri[t + 5] = b + 2;
                }
            }
            var m = new Mesh { name = "ColossoShockRing", vertices = v, uv = uv, triangles = tri };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        private void OnDisable()
        {
            ResetVfxState();
        }

        private void OnDestroy()
        {
            ResetVfxState();
            for (int i = 0; i < _ownedMaterials.Count; i++) Kill(_ownedMaterials[i]);
            _ownedMaterials.Clear();
            _telegraphMat = null;
            _orbMat = null;
            _hazeMat = null;
            _haloMat = null;
            _boundOrb = null;
        }
    }

    /// <summary>Pool simples (sem alocação no caminho quente) com contadores para testes.</summary>
    public sealed class ColossoVfxPool<T> where T : class
    {
        private readonly Stack<T> _free = new Stack<T>();
        private readonly Func<T> _create;
        private readonly Action<T> _onRent, _onRelease;
        public int CreatedCount { get; private set; }
        public int ActiveCount { get; private set; }
        public int InactiveCount => _free.Count;

        public ColossoVfxPool(Func<T> create, Action<T> onRent = null, Action<T> onRelease = null)
        { _create = create; _onRent = onRent; _onRelease = onRelease; }

        public T Rent()
        {
            T item;
            if (_free.Count > 0) item = _free.Pop();
            else { item = _create(); CreatedCount++; }
            ActiveCount++;
            _onRent?.Invoke(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null) return;
            _onRelease?.Invoke(item);
            ActiveCount = Math.Max(0, ActiveCount - 1);
            _free.Push(item);
        }
    }
}
