using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Como cada elemento "assenta" depois do impacto (DS-11 etapa b): direção das brasas, duração, marca no chão,
    /// força da luz curta e do tremor. As cores continuam vindo do spec da skill (PrimaryColor/SecondaryColor).
    /// </summary>
    public struct SkillVfxElementStyle
    {
        public float EmberGravity;   // negativo = sobe (fogo/luz), positivo = cai (terra/físico)
        public float EmberSpeed;
        public float EmberLifeMin, EmberLifeMax;
        public int EmberCount;
        public VfxTextureKind? GroundMark; // marca residual no chão (null = sem marca)
        public float LightIntensity;
        public float ShakeScale;

        public static SkillVfxElementStyle For(ElementType e)
        {
            switch (e)
            {
                case ElementType.Fire: return Make(-0.35f, 0.9f, 0.9f, 1.5f, 12, VfxTextureKind.GroundCrack, 3.0f, 1.0f);
                case ElementType.Water: return Make(0.8f, 1.6f, 0.5f, 0.8f, 10, null, 1.6f, 0.9f);
                case ElementType.Lightning: return Make(0f, 3.5f, 0.15f, 0.3f, 14, VfxTextureKind.GroundCrack, 3.4f, 1.1f);
                case ElementType.Cosmic: return Make(-0.1f, 0.7f, 0.9f, 1.4f, 10, null, 2.4f, 1.0f);
                case ElementType.Ice: return Make(0.35f, 1.0f, 0.6f, 1.0f, 9, VfxTextureKind.ShatterRing, 2.0f, 1.0f);
                case ElementType.Earth: return Make(1.4f, 2.6f, 0.5f, 0.9f, 12, VfxTextureKind.GroundCrack, 1.8f, 1.3f);
                case ElementType.Wind: return Make(-0.05f, 1.8f, 0.4f, 0.7f, 8, null, 1.4f, 0.8f);
                case ElementType.Light: return Make(-0.2f, 0.6f, 1.0f, 1.6f, 10, null, 3.0f, 0.9f);
                case ElementType.Dark: return Make(0.15f, 0.5f, 0.9f, 1.3f, 9, VfxTextureKind.GroundCrack, 1.6f, 1.0f);
                default: return Make(0.9f, 2.2f, 0.35f, 0.6f, 8, VfxTextureKind.GroundCrack, 2.2f, 1.0f);
            }
        }

        private static SkillVfxElementStyle Make(float g, float sp, float lmin, float lmax, int n, VfxTextureKind? mark, float light, float shake)
            => new SkillVfxElementStyle { EmberGravity = g, EmberSpeed = sp, EmberLifeMin = lmin, EmberLifeMax = lmax, EmberCount = n, GroundMark = mark, LightIntensity = light, ShakeScale = shake };
    }

    /// <summary>
    /// Camadas AAA presas aos eventos de animação do herói (<see cref="HeroAnimationController.ActionEvent"/>):
    /// WindupStart (skill) = carga na mão (partículas convergindo + luz subindo); Impact = solta a carga (clarão na mão);
    /// End/RecoveryStart = limpa. O resíduo no alvo (brasas + marca + luz curta) sai do <see cref="PlayResidue"/>,
    /// chamado pelo impacto da skill (+ fumaça residual: <see cref="SkillVfxResidueSmoke"/>). Tudo do <see cref="VfxPool"/>;
    /// o modo leve corta a carga, a marca e a fumaça e limita a 1 luz transitória.
    /// </summary>
    public sealed class SkillVfxLayers : MonoBehaviour
    {
        public const string ChargePoolKey = "skill_charge";
        public const string LightPoolKey = "skill_flash_light";
        public const string CastLoopParticlesPoolKey = "skill_cast_loop_particles";

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropAccentColor = Shader.PropertyToID("_AccentColor");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropFresnelPower = Shader.PropertyToID("_FresnelPower");
        private static readonly int PropEmissionPower = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropSpinSpeed = Shader.PropertyToID("_SpinSpeed");
        private static readonly int PropPulseSpeed = Shader.PropertyToID("_PulseSpeed");
        private static readonly int PropScrollSpeed = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int PropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");

        private static readonly Dictionary<string, ElementType> _elementBySkill = new Dictionary<string, ElementType>();
        private static readonly Dictionary<string, SkillVfxArchetype> _archetypeBySkill = new Dictionary<string, SkillVfxArchetype>(System.StringComparer.OrdinalIgnoreCase);

        /// <summary>O controle de combate avisa o elemento da skill antes de tocar o gesto (o evento só traz o id).</summary>
        public static void NoteSkillElement(string skillId, ElementType element)
        {
            if (string.IsNullOrEmpty(skillId)) return;
            _elementBySkill[skillId] = element;
            if (!_archetypeBySkill.ContainsKey(skillId))
                _archetypeBySkill[skillId] = SkillVfxArchetypeCatalog.ResolveForSkill(skillId, element);
        }

        /// <summary>Registra explicitamente o arquétipo AAA da skill para sincronizar carga de mão e resíduo.</summary>
        public static void NoteSkillArchetype(string skillId, SkillVfxArchetype archetype)
        {
            if (!string.IsNullOrEmpty(skillId)) _archetypeBySkill[skillId] = archetype;
        }

        public static ElementType ElementOf(string skillId)
            => !string.IsNullOrEmpty(skillId) && _elementBySkill.TryGetValue(skillId, out var e) ? e : ElementType.Physical;

        public static SkillVfxArchetype ArchetypeOf(string skillId)
        {
            if (!string.IsNullOrEmpty(skillId) && _archetypeBySkill.TryGetValue(skillId, out var a))
                return a;
            return SkillVfxArchetypeCatalog.ResolveForSkill(skillId, ElementOf(skillId));
        }

        private static int MicroShapeForArchetype(SkillVfxArchetype archetype)
        {
            switch (archetype)
            {
                case SkillVfxArchetype.ToxicSporeCloud: return 4;
                case SkillVfxArchetype.CrescentSlashArc:
                case SkillVfxArchetype.SpectralBladeFlurry:
                case SkillVfxArchetype.PlasmaArcLightning: return 1;
                case SkillVfxArchetype.AetherSanctuaryBloom:
                case SkillVfxArchetype.SolarLanceBeam:
                case SkillVfxArchetype.ChronoAstrolabeRing: return 2;
                default: return 0;
            }
        }

        /// <summary>Etiqueta de skill (os golpes básicos são basic_1..3; a esquiva é "dodge").</summary>
        public static bool IsSkillTag(string tag)
            => !string.IsNullOrEmpty(tag) && !tag.StartsWith("basic_") && tag != "dodge" && tag != "skill";

        private HeroAnimationController _anim;
        private Animator _animator;
        private PooledVfx _charge;
        private SkillVfxFlashLight _chargeLight;
        private string _chargeTag;
        private float _chargeT, _chargeDur;

        // Estado exclusivo da canalização (Casting Time) — isolado do _charge de Handle(WindupStart)
        private bool _castLoopActive;
        private string _castLoopSkillId;
        private string _castLoopSchool;
        private ElementType _castLoopElement = ElementType.Cosmic;
        private float _castLoopProgress01;
        private float _castLoopTotalSeconds;
        private float _castLoopRadius = 1.65f;
        private float _castLoopSpinYaw;
        private float _castLoopAge;
        private Color _castLoopPrimary = new Color(0.35f, 0.92f, 1f, 1f);
        private Color _castLoopSecondary = Color.white;
        private VfxMeshKind _castHandKind = VfxMeshKind.VoidSingularityOrb;
        private VfxObjectPoolAndLibrary.PooledVfxNode _castCircleNode;
        private VfxObjectPoolAndLibrary.PooledVfxNode _castHandOrbNode;
        private PooledVfx _castParticles;
        private SkillVfxFlashLight _castLight;

        public bool HasCharge => _charge != null && !_charge.InPool;
        public string ChargeTag => _chargeTag;

        public bool HasActiveCastChannelLoop => _castLoopActive;
        public string ActiveCastChannelSkillId => _castLoopSkillId;
        public float ActiveCastChannelProgress01 => _castLoopProgress01;
        public bool HasCastGroundCircle => _castCircleNode != null && _castCircleNode.Go != null && _castCircleNode.Go.activeSelf;
        public bool HasCastHandOrb => _castHandOrbNode != null && _castHandOrbNode.Go != null && _castHandOrbNode.Go.activeSelf;

        private void OnEnable()
        {
            _anim = GetComponent<HeroAnimationController>();
            if (_anim != null) _anim.ActionEvent += Handle;
        }

        private void OnDisable()
        {
            if (_anim != null) _anim.ActionEvent -= Handle;
            ClearCharge();
            CleanupCastChannelLoop(releaseLight: true);
        }

        private void OnDestroy()
        {
            if (_anim != null) _anim.ActionEvent -= Handle;
            ClearCharge();
            CleanupCastChannelLoop(releaseLight: true);
        }

        public void Handle(HeroAnimationController.ActionEventKind kind, string tag)
        {
            switch (kind)
            {
                case HeroAnimationController.ActionEventKind.WindupStart:
                    ClearCharge();
                    if (IsSkillTag(tag)) BeginCharge(tag);
                    break;
                case HeroAnimationController.ActionEventKind.Impact:
                    if (HasCharge && tag == _chargeTag) ReleaseCharge();
                    break;
                case HeroAnimationController.ActionEventKind.RecoveryStart:
                case HeroAnimationController.ActionEventKind.End:
                    ClearCharge();
                    break;
            }
        }

        private Vector3 HandPosition()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.isHuman)
            {
                var hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (hand != null) return hand.position;
            }
            return transform.position + Vector3.up * 1.25f + transform.forward * 0.45f;
        }

        private static void SkillColors(string skillId, out Color primary, out Color secondary, out float scale)
        {
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            primary = spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            secondary = spec != null ? spec.SecondaryColor : Color.white;
            scale = Mathf.Clamp(spec != null ? spec.Scale : 1f, 0.6f, 1.55f);
        }

        private void BeginCharge(string tag)
        {
            if (!SkillWorldVfx.CanSpawn || !VfxQuality.ExtraLayers) return; // modo leve: sem carga
            SkillColors(tag, out var c1, out var c2, out float scale);
            var archetype = ArchetypeOf(tag);
            int microShape = MicroShapeForArchetype(archetype);
            _chargeTag = tag;
            _chargeT = 0f;
            _chargeDur = _anim != null && _anim.IsTimedActionActive ? Mathf.Max(0.12f, _anim.CurrentTimedAction.ImpactSeconds) : 0.35f;

            // Partículas nascendo numa casca e correndo para a mão (velocidade negativa na esfera = convergem)
            var sparkTex = SkillVfxFlipbooks.TryLoad("skill_hit_sparks", out var sparkFb);
            _charge = VfxPool.Acquire(ChargePoolKey, () => new GameObject("SkillChargeVfx", typeof(ParticleSystem)));
            _charge.SetSafetyLifetime(2.5f);
            _charge.transform.position = HandPosition();
            var ps = _charge.GetComponent<ParticleSystem>();
            float shell = 0.68f * scale;
            SkillWorldVfx.ConfigureParticles(ps, sparkTex, sparkTex != null ? sparkFb : null,
                SkillWorldVfx.Hdr(Color.Lerp(c1, c2, 0.25f), 2.0f), 0.10f * scale, 0.34f, 0.42f, 1f, true, 42f, 0, false, 0f,
                microShape == 1 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard, true, 0.35f, false);
            if (sparkTex == null)
            {
                var r = ps.GetComponent<ParticleSystemRenderer>();
                if (r != null)
                {
                    r.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(microShape)
                        ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
                }
            }
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(-shell / 0.40f * 1.05f, -shell / 0.40f * 0.9f);
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = shell;
            shape.radiusThickness = 0f;
            ps.Play();

            // Luz que sobe até o impacto (respeita o teto de luzes)
            _chargeLight = SkillVfxFlashLight.Spawn(_charge.transform.position, c1, 2.4f * scale, 0f, -1f);
        }

        private void ReleaseCharge()
        {
            SkillColors(_chargeTag, out var c1, out _, out float scale);
            Vector3 at = _charge.transform.position;
            SkillWorldVfx.CastFlash(at, c1, scale * 0.68f);
            if (_chargeLight != null) { _chargeLight.Punch(SkillVfxElementStyle.For(ElementOf(_chargeTag)).LightIntensity, 0.14f); _chargeLight = null; }
            ClearCharge();
        }

        private void ClearCharge()
        {
            if (_charge != null && !_charge.InPool)
            {
                var ps = _charge.GetComponent<ParticleSystem>();
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                VfxPool.Release(_charge);
            }
            _charge = null;
            if (_chargeLight != null) { _chargeLight.Release(); _chargeLight = null; }
            _chargeTag = null;
        }

        public void Tick(float dt)
        {
            if (!HasCharge) return;
            _chargeT += dt;
            float k = Mathf.Clamp01(_chargeT / _chargeDur);
            _charge.transform.position = HandPosition();
            if (_chargeLight != null)
            {
                _chargeLight.transform.position = _charge.transform.position;
                _chargeLight.SetIntensity(Mathf.Lerp(0.2f, 2.2f, k * k));
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            Tick(dt);
            if (_castLoopActive)
                StepCastChannelVisuals(dt);
        }

        // ===== Loop 3D de Canalização (Casting Time): RuneCastCircle3D no chão + foco esculpido na mão + partículas =====

        public void StartCastChannelLoop(
            string skillId,
            string castSchool,
            ElementType element = ElementType.Cosmic,
            float totalCastSeconds = 1.2f,
            float radiusMeters = 1.65f)
        {
            CleanupCastChannelLoop(releaseLight: true);

            if (!SkillWorldVfx.CanSpawn) return;

            float safeTotal = (float.IsNaN(totalCastSeconds) || float.IsInfinity(totalCastSeconds) || totalCastSeconds <= 0f)
                ? 1.2f
                : totalCastSeconds;
            float safeRadius = (float.IsNaN(radiusMeters) || float.IsInfinity(radiusMeters) || radiusMeters <= 0.1f)
                ? 1.65f
                : Mathf.Clamp(radiusMeters, 0.75f, 3.4f);

            _castLoopActive = true;
            _castLoopSkillId = skillId ?? "";
            _castLoopSchool = castSchool ?? "";
            _castLoopElement = element;
            _castLoopProgress01 = 0f;
            _castLoopTotalSeconds = safeTotal;
            _castLoopRadius = safeRadius;
            _castLoopSpinYaw = 0f;
            _castLoopAge = 0f;

            ResolveCastSchoolColors(_castLoopSkillId, _castLoopSchool, element, out _castLoopPrimary, out _castLoopSecondary);
            _castHandKind = ResolveCastHandMeshKind(_castLoopSchool);

            Vector3 handPos = HandPosition();
            SampleCastGround(out Vector3 gPos, out Vector3 gNorm);

            // 1. Círculo rúnico esculpido 3D no solo (mesmo em LowSpec para legibilidade tática do cast)
            _castCircleNode = VfxObjectPoolAndLibrary.AcquireMeshNode(VfxMeshKind.RuneCastCircle3D, VfxShaderKind.GroundRuneDecal, null);
            if (_castCircleNode != null && _castCircleNode.Tr != null)
            {
                _castCircleNode.Tr.position = gPos + gNorm * VfxGroundAlign.DefaultLift;
                _castCircleNode.Tr.rotation = VfxGroundAlign.Tilt(gNorm);
                if (_castCircleNode.Mr != null && _castCircleNode.Mpb != null)
                {
                    var mainTex = VfxObjectPoolAndLibrary.GetTexture(ResolveCastRuneTexture(_castLoopSchool));
                    var noiseTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.FluidWisps);
                    if (mainTex != null) _castCircleNode.Mpb.SetTexture(PropMainTex, mainTex);
                    if (noiseTex != null) _castCircleNode.Mpb.SetTexture(PropNoiseTex, noiseTex);
                    _castCircleNode.Mpb.SetColor(PropColor, _castLoopPrimary);
                    _castCircleNode.Mpb.SetColor(PropAccentColor, _castLoopSecondary);
                    _castCircleNode.Mpb.SetFloat(PropPulseSpeed, 2.4f);
                    _castCircleNode.Mpb.SetFloat(PropDissolve, 0f);
                }
            }

            // 2. Foco esculpido 3D na mão (exclusivamente malhas AAA do pool)
            if (VfxQuality.ExtraLayers)
            {
                _castHandOrbNode = VfxObjectPoolAndLibrary.AcquireMeshNode(_castHandKind, VfxShaderKind.EnergyFresnel, null);
                if (_castHandOrbNode != null && _castHandOrbNode.Tr != null)
                {
                    _castHandOrbNode.Tr.position = handPos;
                    if (_castHandOrbNode.Mr != null && _castHandOrbNode.Mpb != null)
                    {
                        var noiseTex = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.VoronoiEnergy);
                        if (noiseTex != null) _castHandOrbNode.Mpb.SetTexture(PropNoiseTex, noiseTex);
                        _castHandOrbNode.Mpb.SetColor(PropColor, _castLoopPrimary);
                        _castHandOrbNode.Mpb.SetColor(PropRimColor, _castLoopSecondary);
                        _castHandOrbNode.Mpb.SetFloat(PropFresnelPower, 2.4f);
                        _castHandOrbNode.Mpb.SetFloat(PropScrollSpeed, 1.35f);
                    }
                }
            }

            // 3. Partículas convergindo para a mão (pool separado para não interferir no ChargePoolKey de Handle)
            var sparkTex = SkillVfxFlipbooks.TryLoad("skill_hit_sparks", out var sparkFb);
            int microShape = ResolveCastMicroShape(_castLoopSchool);
            var acquiredParticles = VfxPool.Acquire(CastLoopParticlesPoolKey, () => new GameObject("SkillCastLoopParticles", typeof(ParticleSystem)));
            _castParticles = acquiredParticles;
            if (acquiredParticles != null)
            {
                acquiredParticles.SetSafetyLifetime(Mathf.Max(4.0f, safeTotal + 2.5f));
                acquiredParticles.OnReleased = () =>
                {
                    if (_castParticles == acquiredParticles)
                        _castParticles = null;
                };
                acquiredParticles.transform.position = handPos;
                var ps = acquiredParticles.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    float shell = 0.78f;
                    SkillWorldVfx.ConfigureParticles(ps, sparkTex, sparkTex != null ? sparkFb : null,
                        SkillWorldVfx.Hdr(Color.Lerp(_castLoopPrimary, _castLoopSecondary, 0.30f), 1.85f),
                        0.09f, 0.30f, 0.40f, 1f, true, VfxQuality.Rate(20f), 0, false, 0f,
                        microShape == 1 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard, true, 0.32f, false);
                    if (sparkTex == null)
                    {
                        var r = ps.GetComponent<ParticleSystemRenderer>();
                        if (r != null)
                        {
                            r.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(microShape)
                                ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
                        }
                    }
                    var main = ps.main;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(-shell / 0.38f * 1.05f, -shell / 0.38f * 0.88f);
                    var shape = ps.shape;
                    shape.enabled = true;
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = shell;
                    shape.radiusThickness = 0f;
                    ps.Play();
                }
            }

            // 4. Luz pontual transitória crescente na mão (somente fora do LowSpec)
            if (VfxQuality.ExtraLayers)
                _castLight = SkillVfxFlashLight.Spawn(handPos, _castLoopPrimary, 2.8f, 0.25f, -1f);

            StepCastChannelVisuals(0f);
        }

        public void UpdateCastChannelLoop(float progress01, float dt = 0f)
        {
            if (!_castLoopActive) return;
            _castLoopProgress01 = (float.IsNaN(progress01) || float.IsInfinity(progress01))
                ? 0f
                : Mathf.Clamp01(progress01);
            float safeDt = (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) ? 0f : dt;
            StepCastChannelVisuals(safeDt);
        }

        public void CompleteCastChannelLoop()
        {
            if (!_castLoopActive) return;

            Vector3 handPos = HandPosition();
            SampleCastGround(out Vector3 gPos, out Vector3 gNorm);
            Vector3 groundPos = gPos + gNorm * VfxGroundAlign.DefaultLift;
            Color primary = _castLoopPrimary;
            Color secondary = _castLoopSecondary;
            float radius = _castLoopRadius;

            if (SkillWorldVfx.CanSpawn)
            {
                SkillWorldVfx.CastFlash(handPos, primary, 0.90f);
                SkillWorldVfx.GroundShockwave(groundPos, Mathf.Clamp(radius * 1.15f, 0.9f, 2.4f), primary, secondary, 0.36f);
                if (VfxQuality.ExtraLayers)
                    VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, handPos, SkillWorldVfx.Hdr(secondary, 1.55f), 14, 5.2f, 0.16f);
            }

            if (_castLight != null)
            {
                _castLight.Punch(2.6f, 0.16f);
                _castLight = null;
            }

            CleanupCastChannelLoop(releaseLight: false);
        }

        public void CancelCastChannelLoop()
        {
            if (!_castLoopActive) return;

            if (SkillWorldVfx.CanSpawn && VfxQuality.ExtraLayers)
            {
                Vector3 handPos = HandPosition();
                VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, handPos, new Color(0.85f, 0.42f, 0.45f, 1f), 6, 2.2f, 0.08f);
            }

            CleanupCastChannelLoop(releaseLight: true);
        }

        private void StepCastChannelVisuals(float dt)
        {
            if (!_castLoopActive) return;
            float p = Mathf.Clamp01(_castLoopProgress01);
            _castLoopAge += dt;
            _castLoopSpinYaw += dt * Mathf.Lerp(45f, 185f, p);

            Vector3 handPos = HandPosition();
            SampleCastGround(out Vector3 gPos, out Vector3 gNorm);

            if (_castCircleNode != null && _castCircleNode.Tr != null)
            {
                _castCircleNode.Tr.position = gPos + gNorm * VfxGroundAlign.DefaultLift;
                _castCircleNode.Tr.rotation = VfxGroundAlign.Tilt(gNorm) * Quaternion.Euler(0f, _castLoopSpinYaw, 0f);
                float xzScale = (_castLoopRadius * Mathf.Lerp(0.75f, 1.08f, p)) / 1.20f;
                float yScale = Mathf.Lerp(0.70f, 1.15f, p);
                _castCircleNode.Tr.localScale = new Vector3(xzScale, yScale, xzScale);
                if (_castCircleNode.Mr != null && _castCircleNode.Mpb != null)
                {
                    float alpha = Mathf.Min(SkillVfxArchetypeCatalog.MaxSkillMeshAlpha, Mathf.Lerp(0.34f, 0.70f, p));
                    float emission = Mathf.Min(SkillVfxArchetypeCatalog.MaxControlledEmissionPower, Mathf.Lerp(1.35f, 2.80f, p));
                    _castCircleNode.Mpb.SetFloat(PropAlpha, alpha);
                    _castCircleNode.Mpb.SetFloat(PropEmissionPower, emission);
                    _castCircleNode.Mpb.SetFloat(PropSpinSpeed, 0.65f + 1.85f * p);
                    _castCircleNode.Mr.SetPropertyBlock(_castCircleNode.Mpb);
                }
            }

            if (_castHandOrbNode != null && _castHandOrbNode.Tr != null)
            {
                _castHandOrbNode.Tr.position = handPos;
                _castHandOrbNode.Tr.rotation = Quaternion.Euler(_castLoopSpinYaw * 0.6f, _castLoopSpinYaw * 1.4f, 0f);
                float pulse = 1f + 0.08f * Mathf.Sin(_castLoopAge * 14f);
                _castHandOrbNode.Tr.localScale = VfxMeshBasis.NominalScale(_castHandKind) * (Mathf.Lerp(0.16f, 0.36f, p) * pulse);
                if (_castHandOrbNode.Mr != null && _castHandOrbNode.Mpb != null)
                {
                    float alpha = Mathf.Min(SkillVfxArchetypeCatalog.MaxSkillMeshAlpha, Mathf.Lerp(0.38f, 0.72f, p));
                    float emission = Mathf.Min(SkillVfxArchetypeCatalog.MaxControlledEmissionPower, Mathf.Lerp(1.50f, 2.95f, p));
                    _castHandOrbNode.Mpb.SetFloat(PropAlpha, alpha);
                    _castHandOrbNode.Mpb.SetFloat(PropEmissionPower, emission);
                    _castHandOrbNode.Mr.SetPropertyBlock(_castHandOrbNode.Mpb);
                }
            }

            if (_castParticles != null && !_castParticles.InPool)
            {
                _castParticles.transform.position = handPos;
                var ps = _castParticles.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    var em = ps.emission;
                    em.rateOverTime = VfxQuality.Rate(Mathf.Lerp(20f, 56f, p));
                }
            }

            if (_castLight != null)
            {
                _castLight.transform.position = handPos;
                _castLight.SetIntensity(Mathf.Lerp(0.25f, 2.60f, p * p));
            }
        }

        private void CleanupCastChannelLoop(bool releaseLight)
        {
            _castLoopActive = false;
            _castLoopSkillId = null;
            _castLoopSchool = null;
            _castLoopProgress01 = 0f;

            if (_castCircleNode != null)
            {
                VfxObjectPoolAndLibrary.ReleaseMeshNode(_castCircleNode);
                _castCircleNode = null;
            }

            if (_castHandOrbNode != null)
            {
                VfxObjectPoolAndLibrary.ReleaseMeshNode(_castHandOrbNode);
                _castHandOrbNode = null;
            }

            if (_castParticles != null)
            {
                var p = _castParticles;
                _castParticles = null;
                p.OnReleased = null;
                var ps = p.GetComponent<ParticleSystem>();
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (!p.InPool) VfxPool.Release(p);
            }

            if (releaseLight && _castLight != null)
            {
                _castLight.Release();
                _castLight = null;
            }
        }

        private void SampleCastGround(out Vector3 point, out Vector3 normal)
        {
            if (VfxGroundAlign.TrySampleGround(transform.position, out point, out normal, transform))
                return;
            point = transform.position;
            normal = Vector3.up;
        }

        private static VfxMeshKind ResolveCastHandMeshKind(string castSchool)
        {
            string s = string.IsNullOrWhiteSpace(castSchool) ? "" : castSchool.Trim();
            if (string.Equals(s, "AlchemyThrow", System.StringComparison.OrdinalIgnoreCase))
                return VfxMeshKind.AlchemicalVial;
            if (string.Equals(s, "SolarSanctuary", System.StringComparison.OrdinalIgnoreCase))
                return VfxMeshKind.PetalLotusBloom;
            if (string.Equals(s, "VanguardSeismic", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "OrbitalDive", System.StringComparison.OrdinalIgnoreCase))
                return VfxMeshKind.MeteorRockFaceted;
            if (string.Equals(s, "ChronoAstrolabe", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "PsionicDominion", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "PhotonPrecision", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "BladeIaidoSlash", System.StringComparison.OrdinalIgnoreCase))
                return VfxMeshKind.RefractivePrismMonolith;
            return VfxMeshKind.VoidSingularityOrb;
        }

        private static VfxTextureKind ResolveCastRuneTexture(string castSchool)
        {
            string s = string.IsNullOrWhiteSpace(castSchool) ? "" : castSchool.Trim();
            if (string.Equals(s, "ChronoAstrolabe", System.StringComparison.OrdinalIgnoreCase))
                return VfxTextureKind.QuantumClock;
            if (string.Equals(s, "AlchemyThrow", System.StringComparison.OrdinalIgnoreCase))
                return VfxTextureKind.CausticsFine;
            if (string.Equals(s, "VanguardSeismic", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "BladeIaidoSlash", System.StringComparison.OrdinalIgnoreCase))
                return VfxTextureKind.ShatterRing;
            if (string.Equals(s, "SolarSanctuary", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "CosmicSummon", System.StringComparison.OrdinalIgnoreCase))
                return VfxTextureKind.AnuCircle;
            return VfxTextureKind.VoronoiEnergy;
        }

        private static int ResolveCastMicroShape(string castSchool)
        {
            string s = string.IsNullOrWhiteSpace(castSchool) ? "" : castSchool.Trim();
            if (string.Equals(s, "AlchemyThrow", System.StringComparison.OrdinalIgnoreCase)) return 4;
            if (string.Equals(s, "SolarSanctuary", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "ChronoAstrolabe", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "CosmicSummon", System.StringComparison.OrdinalIgnoreCase))
                return 2;
            if (string.Equals(s, "BladeIaidoSlash", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "PhotonPrecision", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "PlasmaNova", System.StringComparison.OrdinalIgnoreCase))
                return 1;
            return 0;
        }

        private static void ResolveCastSchoolColors(string skillId, string castSchool, ElementType element, out Color primary, out Color secondary)
        {
            var elemPal = VfxObjectPoolAndLibrary.GetElementVfxPalette(element);
            Color schoolP;
            Color schoolS;
            string s = string.IsNullOrWhiteSpace(castSchool) ? "" : castSchool.Trim();
            if (string.Equals(s, "ChronoAstrolabe", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(0.28f, 0.90f, 1.00f, 1f); schoolS = new Color(1.00f, 0.88f, 0.49f, 1f); }
            else if (string.Equals(s, "PlasmaNova", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(0.65f, 0.30f, 1.00f, 1f); schoolS = new Color(1.00f, 0.37f, 0.66f, 1f); }
            else if (string.Equals(s, "SolarSanctuary", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(1.00f, 0.82f, 0.30f, 1f); schoolS = new Color(1.00f, 0.95f, 0.72f, 1f); }
            else if (string.Equals(s, "PsionicDominion", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(0.42f, 0.55f, 1.00f, 1f); schoolS = new Color(0.47f, 0.96f, 1.00f, 1f); }
            else if (string.Equals(s, "NeonPhantomDance", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(1.00f, 0.28f, 0.76f, 1f); schoolS = new Color(0.28f, 0.94f, 1.00f, 1f); }
            else if (string.Equals(s, "PhotonPrecision", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(0.24f, 0.91f, 1.00f, 1f); schoolS = new Color(0.88f, 0.98f, 1.00f, 1f); }
            else if (string.Equals(s, "AlchemyThrow", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(0.24f, 0.91f, 0.48f, 1f); schoolS = new Color(0.72f, 1.00f, 0.40f, 1f); }
            else if (string.Equals(s, "VanguardSeismic", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(1.00f, 0.54f, 0.17f, 1f); schoolS = new Color(1.00f, 0.82f, 0.40f, 1f); }
            else if (string.Equals(s, "BladeIaidoSlash", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(0.53f, 0.83f, 1.00f, 1f); schoolS = Color.white; }
            else if (string.Equals(s, "OrbitalDive", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(1.00f, 0.36f, 0.22f, 1f); schoolS = new Color(1.00f, 0.82f, 0.40f, 1f); }
            else if (string.Equals(s, "CosmicSummon", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(0.76f, 0.42f, 1.00f, 1f); schoolS = new Color(1.00f, 0.87f, 0.48f, 1f); }
            else if (string.Equals(s, "CyberMonkChi", System.StringComparison.OrdinalIgnoreCase))
            { schoolP = new Color(0.21f, 0.96f, 0.72f, 1f); schoolS = new Color(1.00f, 0.90f, 0.44f, 1f); }
            else
            {
                SkillColors(skillId, out schoolP, out schoolS, out _);
            }

            primary = Color.Lerp(schoolP, elemPal.Primary, 0.35f);
            secondary = Color.Lerp(schoolS, elemPal.Secondary, 0.35f);
        }

        /// <summary>
        /// Resíduo no ponto do impacto diferenciado por arquétipo e elemento: brasas/esporos/pétalas + marca sutil no chão + luz curta.
        /// radius &gt; 0 = área (mais partículas, marca proporcional sem ultrapassar o teto do arquétipo).
        /// </summary>
        public static void PlayResidue(string skillId, Vector3 pos, float groundY, float radius, float intensity)
        {
            if (!SkillWorldVfx.CanSpawn || string.IsNullOrEmpty(skillId)) return;
            SkillColors(skillId, out var c1, out var c2, out float scale);
            var el = ElementOf(skillId);
            var st = SkillVfxElementStyle.For(el);
            var archetype = ArchetypeOf(skillId);
            var archSpec = SkillVfxArchetypeCatalog.GetSpec(archetype);
            int microShape = MicroShapeForArchetype(archetype);
            float k = Mathf.Clamp(intensity, 0.3f, 1.35f);
            bool area = radius > 0.05f;

            var sparkTex = SkillVfxFlipbooks.TryLoad("skill_hit_sparks", out var sparkFb);
            int n = Mathf.RoundToInt(st.EmberCount * k * (area ? 1.5f : 1f));
            float emberSpeed = archetype == SkillVfxArchetype.ToxicSporeCloud || archetype == SkillVfxArchetype.AetherSanctuaryBloom
                ? Mathf.Min(1.25f, st.EmberSpeed)
                : st.EmberSpeed;
            float emberSize = (microShape == 4 ? 0.20f : 0.07f) * scale;
            var embers = SkillWorldVfx.MakeParticles(null, "SkillResidueEmbers", sparkTex,
                sparkTex != null ? sparkFb : null, SkillWorldVfx.Hdr(Color.Lerp(c1, c2, 0.3f), 1.6f), emberSize, st.EmberLifeMin, st.EmberLifeMax, emberSpeed,
                false, 0f, n, true, st.EmberGravity, microShape == 1 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard, true, microShape == 4 ? 1.45f : 0.4f);
            embers.transform.position = new Vector3(pos.x, groundY + 0.22f, pos.z);
            var shape = embers.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = area ? Mathf.Clamp(radius * 0.55f, 0.4f, 2.2f) : 0.35f * scale;
            embers.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // hemisfério para cima
            if (sparkTex == null)
            {
                var r = embers.GetComponent<ParticleSystemRenderer>();
                if (r != null)
                {
                    r.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(microShape)
                        ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
                }
            }

            if (VfxQuality.ExtraLayers && st.GroundMark.HasValue && k >= 0.99f)
            {
                VfxTextureKind markKind = ResolveResidueMarkKind(archetype, st.GroundMark.Value);
                var markTex = VfxObjectPoolAndLibrary.GetTexture(markKind);
                if (markTex != null)
                {
                    float size = SkillVfxArchetypeCatalog.ClampEffectRadiusMeters(
                        archetype,
                        area ? Mathf.Max(1.4f, radius * 1.35f) : 1.45f * scale);
                    float markAlpha = Mathf.Min(0.62f, archSpec.MaxPeakAlpha);
                    var mark = SkillWorldVfx.MakeParticles(null, "SkillResidueMark", markTex, null,
                        new Color(c1.r * 1.15f, c1.g * 1.15f, c1.b * 1.15f, markAlpha),
                        size, 1.25f, 1.25f, 0f, false, 0f, 1, true, 0f, ParticleSystemRenderMode.HorizontalBillboard, false, 1.06f);
                    SkillWorldVfx.PlaceGroundParticles(mark, new Vector3(pos.x, groundY + 0.04f, pos.z), size * 0.5f);
                }
            }

            SkillVfxFlashLight.Spawn(pos + Vector3.up * 0.8f, c1, (area ? 4.2f : 3.0f) * scale, st.LightIntensity * k, 0.18f);

            // Fumaça residual (sheet 4×4 com alfa); desligada no modo leve ou em pétalas puras de santuário
            if (archetype != SkillVfxArchetype.AetherSanctuaryBloom)
                SkillVfxResidueSmoke.Spawn(el, c1, pos, groundY, radius, scale, k);
        }

        private static VfxTextureKind ResolveResidueMarkKind(SkillVfxArchetype archetype, VfxTextureKind elementDefault)
        {
            switch (archetype)
            {
                case SkillVfxArchetype.ToxicSporeCloud: return VfxTextureKind.SmokeDissolve;
                case SkillVfxArchetype.SeismicGroundFissure: return VfxTextureKind.GroundCrack;
                case SkillVfxArchetype.ChronoAstrolabeRing:
                case SkillVfxArchetype.OrbitalStrikeReticle: return VfxTextureKind.QuantumClock;
                case SkillVfxArchetype.AlchemicalCapsuleBurst: return VfxTextureKind.CausticsFine;
                case SkillVfxArchetype.EntropyRiftPulse: return VfxTextureKind.ShatterRing;
                default: return elementDefault;
            }
        }
    }

    /// <summary>Tom da fumaça residual por elemento (cor sem HDR: fumaça não brilha; o tom quente da borda vem da arte).</summary>
    public struct SkillVfxSmokeStyle
    {
        public Color Tint;    // cor base da fumaça
        public float Alpha;   // opacidade de pico
        public float Rise;    // subida (m/s no começo; desacelera)
        public float Grow;    // expansão até o fim da vida (× tamanho inicial)
        public float Size;    // tamanho inicial (m)

        public static SkillVfxSmokeStyle For(ElementType e)
        {
            switch (e)
            {
                case ElementType.Fire: return Make(0.30f, 0.24f, 0.20f, 0.60f, 0.60f, 1.80f, 0.90f);      // carvão quente
                case ElementType.Water: return Make(0.80f, 0.86f, 0.90f, 0.38f, 0.50f, 1.90f, 0.85f);     // vapor
                case ElementType.Lightning: return Make(0.45f, 0.48f, 0.58f, 0.40f, 0.45f, 1.60f, 0.75f); // ozônio
                case ElementType.Cosmic: return Make(0.36f, 0.30f, 0.52f, 0.45f, 0.30f, 1.70f, 0.90f);    // névoa violeta
                case ElementType.Ice: return Make(0.78f, 0.88f, 0.96f, 0.42f, 0.15f, 2.00f, 1.00f);       // bruma fria, rente ao chão
                case ElementType.Earth: return Make(0.48f, 0.39f, 0.28f, 0.65f, 0.25f, 1.90f, 1.10f);     // poeira de terra
                case ElementType.Wind: return Make(0.72f, 0.72f, 0.68f, 0.30f, 0.40f, 2.10f, 0.80f);      // poeira clara
                case ElementType.Light: return Make(0.92f, 0.86f, 0.70f, 0.32f, 0.55f, 1.70f, 0.80f);     // névoa dourada
                case ElementType.Dark: return Make(0.14f, 0.10f, 0.18f, 0.60f, 0.30f, 1.70f, 0.95f);      // fumaça negra arroxeada
                default: return Make(0.42f, 0.40f, 0.37f, 0.55f, 0.35f, 1.70f, 0.90f);                   // poeira cinza (físico)
            }
        }

        private static SkillVfxSmokeStyle Make(float r, float g, float b, float a, float rise, float grow, float size)
            => new SkillVfxSmokeStyle { Tint = new Color(r, g, b, 1f), Alpha = a, Rise = rise, Grow = grow, Size = size };
    }

    /// <summary>
    /// Fumaça residual depois do golpe (camada do <see cref="SkillVfxLayers.PlayResidue"/>): sheet 4×4 com alfa
    /// (Resources/Textures/VFX/smoke_4x4), material alpha blend (não aditivo), subida que desacelera, expansão, rotação
    /// lenta, entrada em 0,1 da vida e saída ease-out (sem estalo). Vida/fade sorteado em [1,5; 2,5] s por instância.
    /// Do <see cref="VfxPool"/>, no máximo <see cref="VfxQuality.MaxResidueSmoke"/> vivas (recicla a mais antiga, que já
    /// está quase transparente). Desligada no modo leve (PD_LOWSPEC → <see cref="VfxQuality.LowSpec"/>) e quando a textura
    /// não existe: sem fallback visual, não spawna nada (um aviso único no log).
    /// </summary>
    public static class SkillVfxResidueSmoke
    {
        public const string PoolKey = "skill_residue_smoke";
        public const string ResourcePath = "Textures/VFX/smoke_4x4";
        public const int SheetColumns = 4;
        public const int SheetRows = 4;
        public const float FadeMinSeconds = 1.5f;
        public const float FadeMaxSeconds = 2.5f;
        public const int PuffsSingle = 4;
        public const int PuffsArea = 7;

        /// <summary>Os testes trocam a textura (null = ausente) sem depender do Resources.</summary>
        public static bool OverrideTextureForTests;
        public static Texture2D TestTexture;

        private static readonly List<PooledVfx> _live = new List<PooledVfx>(8);
        private static Texture2D _tex;
        private static bool _tried;
        private static bool _warned;
        private static Gradient _alphaCurve;
        private static AnimationCurve _growCurve, _riseCurve, _flatCurve, _sheetCurve;

        public static float LastFadeSeconds { get; private set; }

        public static Texture2D SheetTexture
        {
            get
            {
                if (OverrideTextureForTests) return TestTexture;
                if (!_tried) { _tried = true; _tex = Resources.Load<Texture2D>(ResourcePath); }
                return _tex;
            }
        }

        /// <summary>Ligada só fora do modo leve e com a arte presente.</summary>
        public static bool Enabled => VfxQuality.MaxResidueSmoke > 0 && SheetTexture != null;

        public static int ActiveCount { get { Prune(); return _live.Count; } }

        public static float RollFadeSeconds() => UnityEngine.Random.Range(FadeMinSeconds, FadeMaxSeconds);

        /// <summary>Limpa o estado estático (testes / troca de cena).</summary>
        public static void ResetForTests()
        {
            _live.Clear();
            _tex = null; _tried = false; _warned = false;
            OverrideTextureForTests = false; TestTexture = null;
            LastFadeSeconds = 0f;
        }

        public static void Prewarm()
        {
            if (!SkillWorldVfx.CanSpawn || !Enabled) return;
            VfxPool.Prewarm(PoolKey, Mathf.Min(3, VfxQuality.MaxResidueSmoke), Factory);
        }

        private static GameObject Factory()
        {
            var go = new GameObject("SkillResidueSmoke", typeof(ParticleSystem));
            var main = go.GetComponent<ParticleSystem>().main;
            main.playOnAwake = false;
            return go;
        }

        /// <summary>Solta a fumaça no ponto do impacto. Retorna null quando a camada está desligada.</summary>
        public static PooledVfx Spawn(ElementType element, Color skillPrimary, Vector3 pos, float groundY, float radius, float scale, float intensity)
        {
            if (!SkillWorldVfx.CanSpawn) return null;
            int cap = VfxQuality.MaxResidueSmoke;
            if (cap <= 0) return null; // modo leve
            var tex = SheetTexture;
            if (tex == null)
            {
                if (!_warned) { _warned = true; Debug.LogWarning("[VFX] Fumaça residual desligada: Resources/" + ResourcePath + " não encontrada."); }
                return null;
            }

            Prune();
            while (_live.Count >= cap)
            {
                var oldest = _live[0];
                _live.RemoveAt(0);
                RecycleNow(oldest);
            }

            var st = SkillVfxSmokeStyle.For(element);
            bool area = radius > 0.05f;
            float k = Mathf.Clamp(intensity, 0.3f, 1.4f);
            float fade = RollFadeSeconds();
            var pooled = VfxPool.Acquire(PoolKey, Factory);
            var ps = pooled.GetComponent<ParticleSystem>();
            Configure(ps, tex, st, skillPrimary, fade, area, area ? Mathf.Max(0.45f, radius * 0.5f) : 0.3f * scale, scale, k);
            pooled.transform.SetPositionAndRotation(new Vector3(pos.x, groundY + 0.12f, pos.z), Quaternion.Euler(-90f, 0f, 0f)); // hemisfério para cima
            pooled.ReleaseAfter(fade + 0.15f);
            pooled.SetSafetyLifetime(fade + 1f);
            pooled.OnReleased = () =>
            {
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _live.Remove(pooled);
            };
            _live.Add(pooled);
            LastFadeSeconds = fade;
            ps.Play();
            return pooled;
        }

        private static void RecycleNow(PooledVfx p)
        {
            if (p == null || p.InPool) return;
            VfxPool.Release(p);
        }

        private static void Prune()
        {
            for (int i = _live.Count - 1; i >= 0; i--)
                if (_live[i] == null || _live[i].InPool) _live.RemoveAt(i);
        }

        /// <summary>(Re)configura todos os módulos (o objeto do pool chega com o estado do uso anterior).</summary>
        private static void Configure(ParticleSystem ps, Texture2D tex, SkillVfxSmokeStyle st, Color skillPrimary, float fade, bool area, float shapeRadius, float scale, float k)
        {
            EnsureCurves();
            var main = ps.main;
            main.stopAction = ParticleSystemStopAction.None; // quem devolve é o ReleaseAfter
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            int n = VfxQuality.Count(area ? PuffsArea : PuffsSingle);
            int first = Mathf.Max(1, Mathf.CeilToInt(n * 0.6f));
            int second = Mathf.Max(0, n - first);
            Color tint = Color.Lerp(st.Tint, skillPrimary, 0.15f);
            tint.a = Mathf.Clamp01(st.Alpha * Mathf.Lerp(0.8f, 1.1f, Mathf.InverseLerp(0.3f, 1.4f, k)));
            float size = st.Size * Mathf.Clamp(scale, 0.6f, 1.8f) * (area ? 1.25f : 1f);

            main.loop = false;
            main.duration = 0.25f;
            main.playOnAwake = false;
            main.startDelay = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Max(FadeMinSeconds, fade * 0.85f), fade);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.8f, size * 1.15f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = tint;
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = n + 2;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.burstCount = second > 0 ? 2 : 1;
            em.SetBurst(0, new ParticleSystem.Burst(0f, (short)first));
            if (second > 0) em.SetBurst(1, new ParticleSystem.Burst(0.12f, (short)second)); // nascimento escalonado: não é um bloco só

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = shapeRadius;
            shape.radiusThickness = 1f;

            // Subida que desacelera (curva ease-out), no espaço do mundo
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, _flatCurve);
            vel.y = new ParticleSystem.MinMaxCurve(st.Rise, _riseCurve);
            vel.z = new ParticleSystem.MinMaxCurve(0f, _flatCurve);

            var noise = ps.noise;
            noise.enabled = true;
            noise.separateAxes = false;
            noise.strength = new ParticleSystem.MinMaxCurve(0.12f);
            noise.frequency = 0.6f;
            noise.scrollSpeed = new ParticleSystem.MinMaxCurve(0.15f);
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(_alphaCurve);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.separateAxes = false;
            sol.size = new ParticleSystem.MinMaxCurve(st.Grow, _growCurve);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = false;
            rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f); // rad/s (~20°/s): giro lento, cada puff para um lado

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = SheetColumns;
            tsa.numTilesY = SheetRows;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, _sheetCurve);
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f);
            tsa.cycleCount = 1;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 1.5f;
            r.sharedMaterial = SkillWorldVfx.MaterialFor(tex, false); // alpha blend (Sprites/Default ou URP Particles/Unlit), não aditivo
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static void EnsureCurves()
        {
            if (_alphaCurve != null) return;
            _alphaCurve = new Gradient();
            _alphaCurve.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f),     // entra suave (sem pop)
                    new GradientAlphaKey(0.72f, 0.35f), new GradientAlphaKey(0.34f, 0.65f), // ease-out
                    new GradientAlphaKey(0.1f, 0.88f), new GradientAlphaKey(0f, 1f)
                });
            _growCurve = new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 1.6f), new Keyframe(0.35f, 0.78f), new Keyframe(1f, 1f, 0.15f, 0f));
            _riseCurve = new AnimationCurve(new Keyframe(0f, 1f, 0f, -1.4f), new Keyframe(0.5f, 0.5f), new Keyframe(1f, 0.3f, -0.2f, 0f));
            _flatCurve = AnimationCurve.Constant(0f, 1f, 1f);
            _sheetCurve = AnimationCurve.Linear(0f, 0f, 1f, (SheetColumns * SheetRows - 0.001f) / (SheetColumns * SheetRows));
        }
    }

    /// <summary>Luz pontual curta do pool (carga da skill e clarão do impacto), contada no teto de luzes vivas.</summary>
    public sealed class SkillVfxFlashLight : MonoBehaviour
    {
        private Light _l;
        private float _t, _dur = -1f, _peak;
        private PooledVfx _pooled;

        public Light Light => _l;

        /// <summary>duration &lt; 0 = fica até o dono soltar (carga). Retorna null sem vaga no teto.</summary>
        public static SkillVfxFlashLight Spawn(Vector3 pos, Color color, float range, float intensity, float duration)
        {
            if (!SkillWorldVfx.CanSpawn) return null;
            int cap = Mathf.Min(SkillWorldVfx.MaxProjectileLights, VfxQuality.MaxTransientLights);
            if (SkillVfxLightBudget.Active >= cap) return null;
            var pooled = VfxPool.Acquire(SkillVfxLayers.LightPoolKey, () =>
            {
                var go = new GameObject("SkillFlashLight");
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                go.AddComponent<SkillVfxLightBudget>();
                go.AddComponent<SkillVfxFlashLight>();
                return go;
            });
            pooled.SetSafetyLifetime(duration > 0f ? duration + 0.5f : 3f);
            var f = pooled.GetComponent<SkillVfxFlashLight>();
            f._pooled = pooled;
            f._l = pooled.GetComponent<Light>();
            f.transform.position = pos;
            f._l.color = color;
            f._l.range = range;
            f._l.intensity = intensity;
            f._peak = intensity;
            f._t = 0f;
            f._dur = duration;
            return f;
        }

        public void SetIntensity(float v) { if (_l != null) _l.intensity = v; }

        /// <summary>Pico curto e apaga (a carga vira o clarão de soltura).</summary>
        public void Punch(float peak, float duration)
        {
            _peak = peak; _t = 0f; _dur = Mathf.Max(0.04f, duration);
            if (_l != null) _l.intensity = peak;
            if (_pooled != null) _pooled.SetSafetyLifetime(_dur + 0.5f);
        }

        public void Release() { if (_pooled != null && !_pooled.InPool) VfxPool.Release(_pooled); }

        public void Tick(float dt)
        {
            if (_dur <= 0f || _pooled == null || _pooled.InPool) return;
            _t += dt;
            float k = Mathf.Clamp01(_t / _dur);
            if (_l != null) _l.intensity = _peak * (1f - k) * (1f - k);
            if (k >= 1f) Release();
        }

        private void Update() => Tick(Time.deltaTime);
    }
}
