using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador URP pooled de VFX Next-Gen para habilidades de naves inimigas, chefes orbitais
    /// e explosoes volumetricas no espaco 3D.
    /// Reutiliza as 11 texturas/LUTs/mascaras de <c>Resources/Textures/VFX/NextGen/</c>,
    /// <c>VFX_EnemyTelegraphSDF</c>, <c>VFX_VolumetricExplosion</c>, <c>PD_CosmicLaserBeamHDR</c>
    /// e <c>VFX_ShockwaveRing</c> (zero Built-In shaders, zero Instantiate/Destroy por frame).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private const int MaxEnemyTelegraphSlots = 16;
        private const int MaxEnemyExplosionSlots = 12;
        private const int MaxEnemyBeamSlots = 12;

        private const string EnemyTelegraphShaderResourcePath = "Shaders/VFX/VFX_EnemyTelegraphSDF";
        private const string EnemyTelegraphShaderName = "PlanetDiscover/VFX/EnemyTelegraphSDF";
        private const string EnemyExplosionShaderResourcePath = "Shaders/VFX/VFX_VolumetricExplosion";
        private const string EnemyExplosionShaderName = "PlanetDiscover/VFX/VolumetricExplosion";
        private const string EnemyLaserShaderResourcePath = "Shaders/PD_CosmicLaserBeamHDR";
        private const string EnemyLaserShaderName = "PlanetDiscover/VFX/CosmicLaserBeamHDR";
        private const string EnemyShockwaveShaderResourcePath = "Shaders/VFX/VFX_ShockwaveRing";
        private const string EnemyShockwaveShaderName = "PlanetDiscover/VFX/ShockwaveRing";

        private const string NextGenVfxTexBase = "Textures/VFX/NextGen/";
        private const string NextGenNoiseAResource = NextGenVfxTexBase + "tex_vfx_noise_pack_a";
        private const string NextGenNoiseBResource = NextGenVfxTexBase + "tex_vfx_noise_pack_b";
        private const string NextGenLutThermalResource = NextGenVfxTexBase + "lut_vfx_thermal_magma_gold";
        private const string NextGenLutVoidResource = NextGenVfxTexBase + "lut_vfx_cosmic_void_cyan";
        private const string NextGenLutAcidResource = NextGenVfxTexBase + "lut_vfx_bio_acid_emerald";
        private const string NextGenSigilSafePocketResource = NextGenVfxTexBase + "mask_sigil_safe_pocket";
        private const string NextGenSigilClockRayResource = NextGenVfxTexBase + "mask_sigil_clock_ray_360";
        private const string NextGenSigilBeamResource = NextGenVfxTexBase + "mask_sigil_sweeping_beam";
        private const string NextGenImpactStarLensResource = NextGenVfxTexBase + "mask_ui_impact_star_lens";

        private const string FallbackHexShieldMaskResource = "Textures/VFX/vfx_hex_shield_alpha";
        private const string FallbackShockwaveTexResource = "Textures/VFX/vfx_07b_shockwave_ring";
        private const string FallbackBeamCoreTexResource = "Textures/VFX/Laser/vfx_laser_beam_core_tile";
        private const string FallbackBeamPlasmaTexResource = "Textures/VFX/Laser/vfx_laser_beam_plasma_tile";

        private static readonly int EsPropColor = Shader.PropertyToID("_Color");
        private static readonly int EsPropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EsPropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int EsPropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int EsPropSecondaryColor = Shader.PropertyToID("_SecondaryColor");
        private static readonly int EsPropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int EsPropGlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int EsPropOuterColor = Shader.PropertyToID("_OuterColor");
        private static readonly int EsPropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int EsPropNoisePackA = Shader.PropertyToID("_NoisePackA");
        private static readonly int EsPropNoisePackB = Shader.PropertyToID("_NoisePackB");
        private static readonly int EsPropLutTex = Shader.PropertyToID("_LutTex");
        private static readonly int EsPropLutRowV = Shader.PropertyToID("_LutRowV");
        private static readonly int EsPropPatternMode = Shader.PropertyToID("_PatternMode");
        private static readonly int EsPropProgress = Shader.PropertyToID("_Progress");
        private static readonly int EsPropDangerPulse = Shader.PropertyToID("_DangerPulse");
        private static readonly int EsPropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int EsPropEdgeSharpness = Shader.PropertyToID("_EdgeSharpness");
        private static readonly int EsPropScrollSpeed = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int EsPropArcRadians = Shader.PropertyToID("_ArcRadians");
        private static readonly int EsPropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int EsPropDisplaceStrength = Shader.PropertyToID("_DisplaceStrength");
        private static readonly int EsPropGlowIntensity = Shader.PropertyToID("_GlowIntensity");
        private static readonly int EsPropSootColor = Shader.PropertyToID("_SootColor");
        private static readonly int EsPropRimPower = Shader.PropertyToID("_RimPower");
        private static readonly int EsPropEmissionPower = Shader.PropertyToID("_EmissionPower");
        private static readonly int EsPropDistortStrength = Shader.PropertyToID("_DistortStrength");
        private static readonly int EsPropBeamMode = Shader.PropertyToID("_BeamMode");
        private static readonly int EsPropBeamLengthMeters = Shader.PropertyToID("_BeamLengthMeters");
        private static readonly int EsPropUseMainTex = Shader.PropertyToID("_UseMainTex");
        private static readonly int EsPropCoreSharpness = Shader.PropertyToID("_CoreSharpness");
        private static readonly int EsPropAuraFalloff = Shader.PropertyToID("_AuraFalloff");
        private static readonly int EsPropTurbulence = Shader.PropertyToID("_Turbulence");
        private static readonly int EsPropInternalArcIntensity = Shader.PropertyToID("_InternalArcIntensity");
        private static readonly int EsPropChargePulse = Shader.PropertyToID("_ChargePulse");
        private static readonly int EsPropBeamPattern = Shader.PropertyToID("_BeamPattern");
        private static readonly int EsPropMissTipFade = Shader.PropertyToID("_MissTipFade");
        private static readonly int EsPropDepthIntersectFlare = Shader.PropertyToID("_DepthIntersectFlare");
        private static readonly int EsPropVolumetricSoftness = Shader.PropertyToID("_VolumetricSoftness");

        private sealed class EnemyTelegraphSlot
        {
            public GameObject Root;
            public MeshFilter SdfFilter;
            public MeshRenderer SdfRenderer;
            public Transform SdfTransform;
            public MeshRenderer SigilRenderer;
            public Transform SigilTransform;
            public MeshRenderer ChargeLensRenderer;
            public Transform ChargeLensTransform;
            public Material MatSdf;
            public Material MatSigil;
            public Material MatChargeLens;

            public bool Active;
            public float Elapsed;
            public float Duration;
            public Vector3 Origin;
            public Vector3 TargetPos;
            public Transform CasterTransform;
            public bool HadCaster;
            public float WorldRadius;
            public float ArcRadians;
            public EnemyShipVfxPattern Pattern;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public Texture2D LutTex;
            public string SkillId;
            public string TitlePt;
            public string TitleEn;
            public bool IsBossOrUltimate;
            public bool IsUltimate;
            public bool TargetsPlayer;
        }

        private sealed class EnemyBeamSlot
        {
            public GameObject Root;
            public MeshRenderer CoreRenderer;
            public Transform CoreTransform;
            public MeshRenderer SheathRenderer;
            public Transform SheathTransform;
            public MeshRenderer MuzzleFlareRenderer;
            public Transform MuzzleFlareTransform;
            public MeshRenderer ImpactFlareRenderer;
            public Transform ImpactFlareTransform;
            public MeshRenderer ImpactRingRenderer;
            public Transform ImpactRingTransform;
            public Material MatCore;
            public Material MatSheath;
            public Material MatMuzzleFlare;
            public Material MatImpactFlare;
            public Material MatImpactRing;

            public bool Active;
            public float Elapsed;
            public float Duration;
            public Vector3 Origin;
            public Vector3 TargetPos;
            public Vector3 BaseDir;
            public float Width;
            public float RingEndRadius;
            public float SweepYawRadPerSec;
            public bool RingOnlyMode;
            public bool HasDualRing;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public bool IsBossOrUltimate;
        }

        private sealed class EnemyExplosionSlot
        {
            public GameObject Root;
            public MeshRenderer FireballRenderer;
            public Transform FireballTransform;
            public MeshRenderer InnerCoreRenderer;
            public Transform InnerCoreTransform;
            public MeshRenderer ShockwaveRenderer;
            public Transform ShockwaveTransform;
            public MeshRenderer ShockwaveCrossRenderer;
            public Transform ShockwaveCrossTransform;
            public MeshRenderer LensFlareRenderer;
            public Transform LensFlareTransform;
            public Material MatFireball;
            public Material MatInnerCore;
            public Material MatShockwave;
            public Material MatShockwaveCross;
            public Material MatLensFlare;

            public bool Active;
            public float Elapsed;
            public float Duration;
            public Vector3 WorldPos;
            public float BaseRadius;
            public Color TintColor;
            public Color SecondaryColor;
            public bool HeavyCapital;
            public Vector3 SpinEulerPerSec;
        }

        // Estado lido por SpaceEnemyShipSkillUxOverlay.cs
        public bool HasActiveEnemyShipBossCast =>
            IsActive && !_isSpaceShipDead && !CosmicStoryBattleResolved && _hasActiveEnemyShipBossCast;

        public string ActiveEnemyShipCastTitle =>
            (IsActive && !_isSpaceShipDead && !CosmicStoryBattleResolved && _hasActiveEnemyShipBossCast) ? _activeEnemyShipCastTitle : string.Empty;

        public float ActiveEnemyShipCastProgress =>
            (IsActive && !_isSpaceShipDead && !CosmicStoryBattleResolved && _hasActiveEnemyShipBossCast) ? _activeEnemyShipCastProgress : 0f;

        public float ActiveEnemyShipCastRemainingSec =>
            (IsActive && !_isSpaceShipDead && !CosmicStoryBattleResolved && _hasActiveEnemyShipBossCast) ? _activeEnemyShipCastRemainingSec : 0f;

        public bool IsAiRwrThreatLockActive =>
            IsActive && !_isSpaceShipDead && !CosmicStoryBattleResolved && !InvulnerabilityGuard.IsInvulnerable && _isAiRwrThreatLockActive;

        public string ActiveAiRwrThreatLabel =>
            (IsActive && !_isSpaceShipDead && !CosmicStoryBattleResolved && !InvulnerabilityGuard.IsInvulnerable && _isAiRwrThreatLockActive)
                ? _activeAiRwrThreatLabel
                : string.Empty;

        private bool _hasActiveEnemyShipBossCast;
        private string _activeEnemyShipCastTitle = string.Empty;
        private float _activeEnemyShipCastProgress;
        private float _activeEnemyShipCastRemainingSec;
        private bool _isAiRwrThreatLockActive;
        private string _activeAiRwrThreatLabel = string.Empty;

        private bool _enemySkillPoolsInitialized;
        private GameObject _enemySkillPoolRoot;
        private EnemyTelegraphSlot[] _enemyTelegraphPool;
        private EnemyBeamSlot[] _enemyBeamPool;
        private EnemyExplosionSlot[] _enemyExplosionPool;
        private readonly List<Material> _enemySkillOwnedMaterials = new List<Material>(160);

        private Mesh _enemySkillCenteredQuadMesh;
        private Mesh _enemySkillLineQuadMesh;
        private Mesh _enemySkillBillboardQuadMesh;
        private Mesh _enemySkillBeamCrossMesh;
        private Mesh _enemySkillSphereMesh;

        private Shader _enemyTelegraphShader;
        private Shader _enemyExplosionShader;
        private Shader _enemyLaserShader;
        private Shader _enemyShockwaveShader;
        private Shader _enemyUrpFallbackShader;

        private Texture2D _ngNoisePackA;
        private Texture2D _ngNoisePackB;
        private Texture2D _ngLutThermal;
        private Texture2D _ngLutVoid;
        private Texture2D _ngLutAcid;
        private Texture2D _ngSigilSafePocket;
        private Texture2D _ngSigilClockRay;
        private Texture2D _ngSigilBeam;
        private Texture2D _ngImpactStarLens;
        private Texture2D _fbHexShieldMask;
        private Texture2D _fbShockwaveTex;
        private Texture2D _fbBeamCoreTex;
        private Texture2D _fbBeamPlasmaTex;

        private bool _enemySkillAssetsLoaded;
        private PlanetDiscover.Presentation.UI.SpaceEnemyShipSkillUxOverlay _enemySkillUxOverlay;
        private bool _enemySkillOverlayAttached;

        private void EnsureEnemyShipSkillUxOverlayAttached()
        {
            if (_enemySkillOverlayAttached || !IsActive || _isSpaceShipDead)
                return;

            _enemySkillOverlayAttached = true;
            if (_enemySkillUxOverlay == null)
            {
                var host = new GameObject("SpaceEnemyShipSkillUxOverlay");
                host.transform.SetParent(transform, false);
                _enemySkillUxOverlay = host.AddComponent<PlanetDiscover.Presentation.UI.SpaceEnemyShipSkillUxOverlay>();
            }
            if (_enemySkillUxOverlay != null)
            {
                _enemySkillUxOverlay.SetFlightController(this);
            }
        }

        internal void TriggerEnemyShipSkillTelegraph(
            Vector3 origin,
            Vector3 targetPos,
            EnemyShipSkillDef skill,
            Transform casterTransform)
        {
            if (skill == null) return;
            if (!EnsureEnemySkillPoolsBuilt()) return;

            bool isBossOrUltimate = IsBossOrUltimateEnemySkill(skill);
            int slotIdx = AcquireTelegraphSlotIndex(isBossOrUltimate);
            if (slotIdx < 0) return;

            var slot = _enemyTelegraphPool[slotIdx];
            Color primary = ParseEnemySkillHex(skill.PrimaryColorHex, new Color(1.00f, 0.24f, 0.36f, 1f));
            Color secondary = ParseEnemySkillHex(skill.SecondaryColorHex, new Color(1.00f, 0.72f, 0.22f, 1f));
            Texture2D lut = ChooseEnemySkillLut(primary, secondary);
            float duration = Mathf.Max(0.25f, skill.TelegraphSec);
            float worldRadius = Mathf.Clamp(skill.RadiusMeters > 0.5f ? skill.RadiusMeters : 24f, 8f, 340f);
            float arcRad = skill.VfxPattern == EnemyShipVfxPattern.ConeWedge ? 1.15f : 1.047198f;
            Vector3 effectiveOrigin = casterTransform != null ? casterTransform.position : origin;
            Vector3 effectiveTarget = targetPos;
            if ((effectiveTarget - effectiveOrigin).sqrMagnitude < 1f)
            {
                Vector3 fallbackFwd = casterTransform != null ? casterTransform.forward : Vector3.forward;
                effectiveTarget = effectiveOrigin + fallbackFwd * Mathf.Clamp(skill.RangeMeters > 10f ? skill.RangeMeters : 120f, 40f, 300f);
            }

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = duration;
            slot.Origin = effectiveOrigin;
            slot.TargetPos = effectiveTarget;
            slot.CasterTransform = casterTransform;
            slot.HadCaster = casterTransform != null;
            slot.WorldRadius = worldRadius;
            slot.ArcRadians = arcRad;
            slot.Pattern = skill.VfxPattern;
            slot.PrimaryColor = primary;
            slot.SecondaryColor = secondary;
            slot.LutTex = lut;
            slot.SkillId = skill.SkillId ?? string.Empty;
            slot.TitlePt = skill.DisplayNamePt ?? skill.SkillId ?? "Habilidade Inimiga";
            slot.TitleEn = skill.DisplayNameEn ?? skill.SkillId ?? "Enemy Skill";
            slot.IsBossOrUltimate = isBossOrUltimate;
            slot.IsUltimate = skill.IsUltimate;
            slot.TargetsPlayer = EvaluateTargetsPlayer(effectiveOrigin, effectiveTarget, worldRadius, skill.VfxPattern);

            // Configura geometria SDF conforme o padrao
            float patternMode = MapPatternToTelegraphMode(skill.VfxPattern);
            bool usesLineMesh = skill.VfxPattern == EnemyShipVfxPattern.LineBeam;
            slot.SdfFilter.sharedMesh = usesLineMesh ? _enemySkillLineQuadMesh : _enemySkillCenteredQuadMesh;

            ConfigureTelegraphMaterial(slot.MatSdf, primary, secondary, lut, patternMode, arcRad);
            Texture2D sigilTex = ResolveSigilMaskForPattern(skill.VfxPattern);
            ConfigureAdditiveMaskMaterial(slot.MatSigil, sigilTex, secondary, 1.8f, 0.0f, 0.72f);
            ConfigureAdditiveMaskMaterial(slot.MatChargeLens, _ngImpactStarLens != null ? _ngImpactStarLens : _fbShockwaveTex, primary, 2.8f, 0.0f, 0.85f);

            slot.Root.SetActive(true);
            ApplyTelegraphTransformAndUniforms(slot, 0f, GetEnemyVfxCamera());
            RefreshEnemyShipThreatReadout();
        }

        internal void TriggerEnemyShipSkillRelease(
            Vector3 origin,
            Vector3 targetPos,
            EnemyShipSkillDef skill,
            float worldRadius)
        {
            if (skill == null) return;
            if (!EnsureEnemySkillPoolsBuilt()) return;

            Color primary = ParseEnemySkillHex(skill.PrimaryColorHex, new Color(1.00f, 0.24f, 0.36f, 1f));
            Color secondary = ParseEnemySkillHex(skill.SecondaryColorHex, new Color(1.00f, 0.72f, 0.22f, 1f));
            bool isBossOrUltimate = IsBossOrUltimateEnemySkill(skill);
            float effectiveRadius = Mathf.Clamp(
                worldRadius > 0.5f ? worldRadius : (skill.RadiusMeters > 0.5f ? skill.RadiusMeters : 24f),
                6f, 360f);
            float dur = Mathf.Clamp(skill.DurationSec > 0.1f ? skill.DurationSec : 0.85f, 0.35f, 3.2f);

            // Encerra telegrafo correspondente do mesmo skillId proximo da origem
            if (!string.IsNullOrEmpty(skill.SkillId) && _enemyTelegraphPool != null)
            {
                for (int i = 0; i < _enemyTelegraphPool.Length; i++)
                {
                    var t = _enemyTelegraphPool[i];
                    if (!t.Active) continue;
                    if (string.Equals(t.SkillId, skill.SkillId, StringComparison.OrdinalIgnoreCase)
                        && (t.Origin - origin).sqrMagnitude < 450f * 450f)
                    {
                        DeactivateTelegraphSlot(t);
                    }
                }
            }

            Vector3 dir = targetPos - origin;
            if (dir.sqrMagnitude < 0.25f) dir = Vector3.forward;
            else dir.Normalize();

            switch (skill.VfxPattern)
            {
                case EnemyShipVfxPattern.LineBeam:
                {
                    float beamWidth = Mathf.Clamp(effectiveRadius * 0.24f, 1.8f, 14.0f);
                    SpawnPooledEnemyBeam(
                        origin, targetPos, dir, beamWidth, effectiveRadius * 0.75f,
                        dur, 0f, primary, secondary, isBossOrUltimate);
                    SpawnVolumetricSpaceExplosion(targetPos, Mathf.Clamp(effectiveRadius * 0.35f, 4f, 22f), secondary, heavyCapital: false);
                    break;
                }
                case EnemyShipVfxPattern.ClockRay360:
                {
                    float beamLen = Mathf.Clamp(effectiveRadius, 60f, 340f);
                    float beamWidth = isBossOrUltimate ? 6.5f : 4.2f;
                    for (int r = 0; r < 4; r++)
                    {
                        float yaw = r * 90f;
                        Vector3 rayDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                        SpawnPooledEnemyBeam(
                            origin, origin + rayDir * beamLen, rayDir, beamWidth, effectiveRadius * 0.45f,
                            dur, 1.15f, primary, secondary, isBossOrUltimate);
                    }
                    SpawnPooledEnemyRingBurst(origin, effectiveRadius * 1.05f, dur * 0.85f, primary, secondary, isBossOrUltimate, dualRing: true);
                    break;
                }
                case EnemyShipVfxPattern.ConeWedge:
                {
                    float len = Mathf.Clamp(effectiveRadius * 1.45f, 35f, 260f);
                    Vector3 upRef = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.92f ? Vector3.right : Vector3.up;
                    Vector3 sideAxis = Vector3.Cross(upRef, dir).normalized;
                    for (int b = -1; b <= 1; b++)
                    {
                        Vector3 fanDir = (Quaternion.AngleAxis(b * 22f, Vector3.Cross(dir, sideAxis).normalized) * dir).normalized;
                        SpawnPooledEnemyBeam(
                            origin, origin + fanDir * len, fanDir,
                            Mathf.Clamp(effectiveRadius * 0.08f, 1.6f, 6.0f),
                            effectiveRadius * 0.35f,
                            Mathf.Min(dur, 1.15f), 0f, primary, secondary, isBossOrUltimate);
                    }
                    SpawnPooledEnemyRingBurst(origin + dir * (len * 0.35f), effectiveRadius * 0.80f, dur * 0.70f, primary, secondary, isBossOrUltimate, dualRing: false);
                    break;
                }
                case EnemyShipVfxPattern.MissileSalvo:
                {
                    Vector3 upRef = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.92f ? Vector3.right : Vector3.up;
                    Vector3 sideAxis = Vector3.Cross(upRef, dir).normalized;
                    for (int m = -1; m <= 1; m++)
                    {
                        Vector3 launchOffset = sideAxis * (m * Mathf.Clamp(effectiveRadius * 0.22f, 4f, 16f));
                        Vector3 hitOffset = sideAxis * (m * Mathf.Clamp(effectiveRadius * 0.16f, 3f, 14f));
                        SpawnPooledEnemyBeam(
                            origin + launchOffset, targetPos + hitOffset,
                            ((targetPos + hitOffset) - (origin + launchOffset)).normalized,
                            Mathf.Clamp(effectiveRadius * 0.06f, 1.4f, 4.2f),
                            effectiveRadius * 0.45f,
                            Mathf.Clamp(dur * 0.75f, 0.45f, 1.35f),
                            0f, secondary, primary, isBossOrUltimate);
                    }
                    SpawnVolumetricSpaceExplosion(targetPos, Mathf.Clamp(effectiveRadius * 0.55f, 8f, 42f), primary, heavyCapital: isBossOrUltimate);
                    break;
                }
                case EnemyShipVfxPattern.ShieldPulse:
                {
                    SpawnPooledEnemyRingBurst(origin, effectiveRadius * 0.90f, dur * 0.75f, primary, secondary, isBossOrUltimate, dualRing: true);
                    break;
                }
                case EnemyShipVfxPattern.EmpNova:
                {
                    SpawnPooledEnemyRingBurst(origin, effectiveRadius * 1.10f, dur * 0.85f, primary, secondary, isBossOrUltimate, dualRing: true);
                    SpawnVolumetricSpaceExplosion(origin, Mathf.Clamp(effectiveRadius * 0.42f, 10f, 38f), primary, heavyCapital: false);
                    break;
                }
                case EnemyShipVfxPattern.SafePocketRing:
                default:
                {
                    SpawnPooledEnemyRingBurst(origin, effectiveRadius * 1.05f, dur * 0.90f, primary, secondary, isBossOrUltimate, dualRing: true);
                    SpawnVolumetricSpaceExplosion(targetPos, Mathf.Clamp(effectiveRadius * 0.30f, 7f, 28f), secondary, heavyCapital: false);
                    break;
                }
            }

            // Camera shake proporcional quando o impacto ocorre perto do jogador
            if (_shipRoot != null)
            {
                float dOrigin = (origin - _shipRoot.transform.position).magnitude;
                float dTarget = (targetPos - _shipRoot.transform.position).magnitude;
                float nearest = Mathf.Min(dOrigin, dTarget);
                if (nearest < effectiveRadius + 140f)
                {
                    float atten = 1f - Mathf.Clamp01(nearest / Mathf.Max(80f, effectiveRadius + 140f));
                    float shakePwr = (isBossOrUltimate ? 0.85f : 0.42f) * atten;
                    if (shakePwr > 0.08f)
                    {
                        _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, isBossOrUltimate ? 0.42f : 0.24f);
                        _cameraShakePower = Mathf.Max(_cameraShakePower, shakePwr);
                    }
                }
            }

            RefreshEnemyShipThreatReadout();
        }

        internal void SpawnVolumetricSpaceExplosion(
            Vector3 worldPos,
            float radiusMeters,
            Color tintColor,
            bool heavyCapital)
        {
            if (!EnsureEnemySkillPoolsBuilt()) return;

            int slotIdx = AcquireExplosionSlotIndex(heavyCapital);
            if (slotIdx < 0) return;

            var slot = _enemyExplosionPool[slotIdx];
            float safeRadius = Mathf.Clamp(radiusMeters, 2.5f, 140f);
            float duration = heavyCapital ? 2.35f : 1.35f;
            Color secondary = Color.Lerp(tintColor, new Color(1.00f, 0.92f, 0.65f, 1f), 0.55f);
            Texture2D lut = ChooseEnemySkillLut(tintColor, secondary);

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = duration;
            slot.WorldPos = worldPos;
            slot.BaseRadius = safeRadius;
            slot.TintColor = tintColor;
            slot.SecondaryColor = secondary;
            slot.HeavyCapital = heavyCapital;
            slot.SpinEulerPerSec = heavyCapital
                ? new Vector3(11f, 22f, 7f)
                : new Vector3(19f, 34f, 14f);

            ConfigureExplosionMaterial(
                slot.MatFireball, lut, tintColor,
                displace: heavyCapital ? 0.46f : 0.36f,
                glow: heavyCapital ? 5.2f : 3.8f,
                soot: new Color(0.05f, 0.032f, 0.036f, 1f),
                rimPower: 2.35f,
                scrollSpeed: heavyCapital ? 0.72f : 1.05f);

            ConfigureExplosionMaterial(
                slot.MatInnerCore, lut, secondary,
                displace: heavyCapital ? 0.32f : 0.24f,
                glow: heavyCapital ? 7.6f : 5.8f,
                soot: tintColor * 0.35f,
                rimPower: 1.6f,
                scrollSpeed: 1.45f);

            ConfigureAdditiveMaskMaterial(
                slot.MatShockwave,
                _fbShockwaveTex != null ? _fbShockwaveTex : _ngImpactStarLens,
                tintColor,
                heavyCapital ? 4.0f : 3.1f,
                0.03f,
                0.95f);

            ConfigureAdditiveMaskMaterial(
                slot.MatShockwaveCross,
                _fbShockwaveTex != null ? _fbShockwaveTex : _ngImpactStarLens,
                secondary,
                heavyCapital ? 3.5f : 2.6f,
                0.025f,
                0.85f);

            ConfigureAdditiveMaskMaterial(
                slot.MatLensFlare,
                _ngImpactStarLens != null ? _ngImpactStarLens : _fbShockwaveTex,
                secondary,
                heavyCapital ? 4.8f : 3.4f,
                0.0f,
                1.0f);

            slot.ShockwaveCrossRenderer.enabled = heavyCapital;
            slot.Root.SetActive(true);
            ApplyExplosionTransformAndUniforms(slot, 0f, GetEnemyVfxCamera());

            if (heavyCapital && _shipRoot != null)
            {
                float dist = (worldPos - _shipRoot.transform.position).magnitude;
                if (dist < 420f)
                {
                    float atten = 1f - Mathf.Clamp01(dist / 420f);
                    _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.55f * atten + 0.12f);
                    _cameraShakePower = Mathf.Max(_cameraShakePower, 0.92f * atten);
                }
            }
        }

        internal void TickEnemyShipSkillVfx(float dt)
        {
            if (!_enemySkillPoolsInitialized)
            {
                ClearEnemyShipThreatReadout();
                return;
            }

            EnsureEnemyShipSkillUxOverlayAttached();

            float step = dt > 0f ? dt : 0f;
            Camera cam = GetEnemyVfxCamera();

            if (_enemyTelegraphPool != null)
            {
                for (int i = 0; i < _enemyTelegraphPool.Length; i++)
                {
                    var s = _enemyTelegraphPool[i];
                    if (!s.Active) continue;

                    if (s.HadCaster && s.CasterTransform == null)
                    {
                        DeactivateTelegraphSlot(s);
                        continue;
                    }
                    if (s.CasterTransform != null && !s.CasterTransform.gameObject.activeInHierarchy)
                    {
                        DeactivateTelegraphSlot(s);
                        continue;
                    }

                    s.Elapsed += step;
                    if (s.Elapsed >= s.Duration)
                    {
                        DeactivateTelegraphSlot(s);
                        continue;
                    }

                    if (s.CasterTransform != null)
                    {
                        s.Origin = s.CasterTransform.position;
                    }

                    float progress01 = Mathf.Clamp01(s.Elapsed / Mathf.Max(0.05f, s.Duration));
                    s.TargetsPlayer = EvaluateTargetsPlayer(s.Origin, s.TargetPos, s.WorldRadius, s.Pattern);
                    ApplyTelegraphTransformAndUniforms(s, progress01, cam);
                }
            }

            if (_enemyBeamPool != null)
            {
                for (int i = 0; i < _enemyBeamPool.Length; i++)
                {
                    var b = _enemyBeamPool[i];
                    if (!b.Active) continue;

                    b.Elapsed += step;
                    if (b.Elapsed >= b.Duration)
                    {
                        b.Active = false;
                        if (b.Root != null) b.Root.SetActive(false);
                        continue;
                    }

                    float norm = Mathf.Clamp01(b.Elapsed / Mathf.Max(0.05f, b.Duration));
                    ApplyBeamTransformAndUniforms(b, norm, cam);
                }
            }

            if (_enemyExplosionPool != null)
            {
                for (int i = 0; i < _enemyExplosionPool.Length; i++)
                {
                    var e = _enemyExplosionPool[i];
                    if (!e.Active) continue;

                    e.Elapsed += step;
                    if (e.Elapsed >= e.Duration)
                    {
                        e.Active = false;
                        if (e.Root != null) e.Root.SetActive(false);
                        continue;
                    }

                    float norm = Mathf.Clamp01(e.Elapsed / Mathf.Max(0.05f, e.Duration));
                    ApplyExplosionTransformAndUniforms(e, norm, cam);
                }
            }

            RefreshEnemyShipThreatReadout();
        }

        internal void CancelEnemyShipTelegraphsForCaster(Transform caster)
        {
            if (caster == null) return;

            if (_enemyTelegraphPool != null)
            {
                for (int i = 0; i < _enemyTelegraphPool.Length; i++)
                {
                    var s = _enemyTelegraphPool[i];
                    if (s == null || !s.Active) continue;
                    if (s.CasterTransform == caster)
                    {
                        DeactivateTelegraphSlot(s);
                    }
                }
            }

            RefreshEnemyShipThreatReadout();
        }

        internal void CancelAllEnemyShipTelegraphs()
        {
            if (_enemyTelegraphPool != null)
            {
                for (int i = 0; i < _enemyTelegraphPool.Length; i++)
                {
                    var s = _enemyTelegraphPool[i];
                    if (s == null || !s.Active) continue;
                    DeactivateTelegraphSlot(s);
                }
            }

            RefreshEnemyShipThreatReadout();
        }

        internal void DisposeEnemyShipSkillVfx()
        {
            ClearEnemyShipThreatReadout();

            for (int i = 0; i < _enemySkillOwnedMaterials.Count; i++)
            {
                if (_enemySkillOwnedMaterials[i] != null)
                    SafeDestroy(_enemySkillOwnedMaterials[i]);
            }
            _enemySkillOwnedMaterials.Clear();

            DestroyEnemySkillMesh(ref _enemySkillCenteredQuadMesh);
            DestroyEnemySkillMesh(ref _enemySkillLineQuadMesh);
            DestroyEnemySkillMesh(ref _enemySkillBillboardQuadMesh);
            DestroyEnemySkillMesh(ref _enemySkillBeamCrossMesh);
            DestroyEnemySkillMesh(ref _enemySkillSphereMesh);

            if (_enemySkillPoolRoot != null)
            {
                SafeDestroy(_enemySkillPoolRoot);
                _enemySkillPoolRoot = null;
            }

            _enemyTelegraphPool = null;
            _enemyBeamPool = null;
            _enemyExplosionPool = null;
            _enemySkillPoolsInitialized = false;

            if (_enemySkillUxOverlay != null)
            {
                var overlayGo = _enemySkillUxOverlay.gameObject;
                _enemySkillUxOverlay.Dispose();
                if (overlayGo != null && overlayGo != gameObject)
                    SafeDestroy(overlayGo);
                else
                    SafeDestroy(_enemySkillUxOverlay);
                _enemySkillUxOverlay = null;
            }
            _enemySkillOverlayAttached = false;

            _enemyTelegraphShader = null;
            _enemyExplosionShader = null;
            _enemyLaserShader = null;
            _enemyShockwaveShader = null;
            _enemyUrpFallbackShader = null;

            _ngNoisePackA = null;
            _ngNoisePackB = null;
            _ngLutThermal = null;
            _ngLutVoid = null;
            _ngLutAcid = null;
            _ngSigilSafePocket = null;
            _ngSigilClockRay = null;
            _ngSigilBeam = null;
            _ngImpactStarLens = null;
            _fbHexShieldMask = null;
            _fbShockwaveTex = null;
            _fbBeamCoreTex = null;
            _fbBeamPlasmaTex = null;
            _enemySkillAssetsLoaded = false;
        }

        private bool EnsureEnemySkillPoolsBuilt()
        {
            if (_enemySkillPoolsInitialized && _enemySkillPoolRoot != null)
                return true;

            if (_worldRoot == null)
                return false;

            LoadEnemySkillAssetsOnce();
            BuildEnemySkillSharedMeshes();

            _enemySkillPoolRoot = new GameObject("EnemyShipSkillVfxPoolRoot");
            _enemySkillPoolRoot.transform.SetParent(_worldRoot, false);

            _enemyTelegraphPool = new EnemyTelegraphSlot[MaxEnemyTelegraphSlots];
            for (int i = 0; i < MaxEnemyTelegraphSlots; i++)
            {
                _enemyTelegraphPool[i] = CreateTelegraphSlot(i);
            }

            _enemyBeamPool = new EnemyBeamSlot[MaxEnemyBeamSlots];
            for (int i = 0; i < MaxEnemyBeamSlots; i++)
            {
                _enemyBeamPool[i] = CreateBeamSlot(i);
            }

            _enemyExplosionPool = new EnemyExplosionSlot[MaxEnemyExplosionSlots];
            for (int i = 0; i < MaxEnemyExplosionSlots; i++)
            {
                _enemyExplosionPool[i] = CreateExplosionSlot(i);
            }

            _enemySkillPoolsInitialized = true;
            return true;
        }

        private void LoadEnemySkillAssetsOnce()
        {
            if (_enemySkillAssetsLoaded) return;
            _enemySkillAssetsLoaded = true;

            _enemyUrpFallbackShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                   ?? Shader.Find("Universal Render Pipeline/Unlit");

            _enemyTelegraphShader = ResolveEnemyUrpShader(EnemyTelegraphShaderResourcePath, EnemyTelegraphShaderName);
            _enemyExplosionShader = ResolveEnemyUrpShader(EnemyExplosionShaderResourcePath, EnemyExplosionShaderName);
            _enemyLaserShader = ResolveEnemyUrpShader(EnemyLaserShaderResourcePath, EnemyLaserShaderName);
            _enemyShockwaveShader = ResolveEnemyUrpShader(EnemyShockwaveShaderResourcePath, EnemyShockwaveShaderName);

            _ngNoisePackA = Resources.Load<Texture2D>(NextGenNoiseAResource);
            _ngNoisePackB = Resources.Load<Texture2D>(NextGenNoiseBResource);
            _ngLutThermal = Resources.Load<Texture2D>(NextGenLutThermalResource);
            _ngLutVoid = Resources.Load<Texture2D>(NextGenLutVoidResource);
            _ngLutAcid = Resources.Load<Texture2D>(NextGenLutAcidResource);
            _ngSigilSafePocket = Resources.Load<Texture2D>(NextGenSigilSafePocketResource);
            _ngSigilClockRay = Resources.Load<Texture2D>(NextGenSigilClockRayResource);
            _ngSigilBeam = Resources.Load<Texture2D>(NextGenSigilBeamResource);
            _ngImpactStarLens = Resources.Load<Texture2D>(NextGenImpactStarLensResource);

            _fbHexShieldMask = Resources.Load<Texture2D>(FallbackHexShieldMaskResource);
            _fbShockwaveTex = Resources.Load<Texture2D>(FallbackShockwaveTexResource);
            _fbBeamCoreTex = Resources.Load<Texture2D>(FallbackBeamCoreTexResource);
            _fbBeamPlasmaTex = Resources.Load<Texture2D>(FallbackBeamPlasmaTexResource);
        }

        private Shader ResolveEnemyUrpShader(string resourcePath, string shaderName)
        {
            var sh = Resources.Load<Shader>(resourcePath);
            if (sh == null) sh = Shader.Find(shaderName);
            if (sh == null) sh = _enemyUrpFallbackShader;
            return sh;
        }

        private Material CreateOwnedEnemyMaterial(Shader shader)
        {
            var effective = shader != null ? shader : _enemyUrpFallbackShader;
            if (effective == null) return null;
            var mat = new Material(effective)
            {
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            _enemySkillOwnedMaterials.Add(mat);
            return mat;
        }

        private void BuildEnemySkillSharedMeshes()
        {
            if (_enemySkillCenteredQuadMesh == null)
                _enemySkillCenteredQuadMesh = BuildEnemyXzQuadMesh("EnemySkillCenteredQuadMesh", -0.5f, 0.5f, -0.5f, 0.5f);
            if (_enemySkillLineQuadMesh == null)
                _enemySkillLineQuadMesh = BuildEnemyXzQuadMesh("EnemySkillLineQuadMesh", -0.5f, 0.5f, 0f, 1f);
            if (_enemySkillBillboardQuadMesh == null)
                _enemySkillBillboardQuadMesh = BuildEnemyXyQuadMesh("EnemySkillBillboardQuadMesh");
            if (_enemySkillBeamCrossMesh == null)
                _enemySkillBeamCrossMesh = BuildEnemyBeamCrossMesh("EnemySkillBeamCrossMesh");
            if (_enemySkillSphereMesh == null)
                _enemySkillSphereMesh = BuildSmoothStarSphereMesh("EnemySkillVolumetricSphereMesh", 28, 18);
        }

        private EnemyTelegraphSlot CreateTelegraphSlot(int index)
        {
            var root = new GameObject($"EnemyTelegraphSlot_{index}");
            root.transform.SetParent(_enemySkillPoolRoot.transform, false);
            root.SetActive(false);

            var matSdf = CreateOwnedEnemyMaterial(_enemyTelegraphShader);
            var matSigil = CreateOwnedEnemyMaterial(_enemyShockwaveShader);
            var matLens = CreateOwnedEnemyMaterial(_enemyShockwaveShader);

            var sdfGo = CreatePooledMeshChild("SdfPlane", root.transform, _enemySkillCenteredQuadMesh, matSdf, out var sdfFilter, out var sdfRen);
            var sigilGo = CreatePooledMeshChild("SigilOverlay", root.transform, _enemySkillCenteredQuadMesh, matSigil, out _, out var sigilRen);
            var lensGo = CreatePooledMeshChild("ChargeStarLens", root.transform, _enemySkillBillboardQuadMesh, matLens, out _, out var lensRen);

            return new EnemyTelegraphSlot
            {
                Root = root,
                SdfFilter = sdfFilter,
                SdfRenderer = sdfRen,
                SdfTransform = sdfGo.transform,
                SigilRenderer = sigilRen,
                SigilTransform = sigilGo.transform,
                ChargeLensRenderer = lensRen,
                ChargeLensTransform = lensGo.transform,
                MatSdf = matSdf,
                MatSigil = matSigil,
                MatChargeLens = matLens
            };
        }

        private EnemyBeamSlot CreateBeamSlot(int index)
        {
            var root = new GameObject($"EnemyBeamSlot_{index}");
            root.transform.SetParent(_enemySkillPoolRoot.transform, false);
            root.SetActive(false);

            var matCore = CreateOwnedEnemyMaterial(_enemyLaserShader);
            var matSheath = CreateOwnedEnemyMaterial(_enemyLaserShader);
            var matMuzzle = CreateOwnedEnemyMaterial(_enemyShockwaveShader);
            var matImpact = CreateOwnedEnemyMaterial(_enemyShockwaveShader);
            var matRing = CreateOwnedEnemyMaterial(_enemyShockwaveShader);

            var coreGo = CreatePooledMeshChild("BeamCore", root.transform, _enemySkillBeamCrossMesh, matCore, out _, out var coreRen);
            var sheathGo = CreatePooledMeshChild("BeamSheath", root.transform, _enemySkillBeamCrossMesh, matSheath, out _, out var sheathRen);
            var muzzleGo = CreatePooledMeshChild("MuzzleStarLens", root.transform, _enemySkillBillboardQuadMesh, matMuzzle, out _, out var muzzleRen);
            var impactGo = CreatePooledMeshChild("ImpactStarLens", root.transform, _enemySkillBillboardQuadMesh, matImpact, out _, out var impactRen);
            var ringGo = CreatePooledMeshChild("ImpactShockwave", root.transform, _enemySkillCenteredQuadMesh, matRing, out _, out var ringRen);

            return new EnemyBeamSlot
            {
                Root = root,
                CoreRenderer = coreRen,
                CoreTransform = coreGo.transform,
                SheathRenderer = sheathRen,
                SheathTransform = sheathGo.transform,
                MuzzleFlareRenderer = muzzleRen,
                MuzzleFlareTransform = muzzleGo.transform,
                ImpactFlareRenderer = impactRen,
                ImpactFlareTransform = impactGo.transform,
                ImpactRingRenderer = ringRen,
                ImpactRingTransform = ringGo.transform,
                MatCore = matCore,
                MatSheath = matSheath,
                MatMuzzleFlare = matMuzzle,
                MatImpactFlare = matImpact,
                MatImpactRing = matRing
            };
        }

        private EnemyExplosionSlot CreateExplosionSlot(int index)
        {
            var root = new GameObject($"EnemyExplosionSlot_{index}");
            root.transform.SetParent(_enemySkillPoolRoot.transform, false);
            root.SetActive(false);

            var matFireball = CreateOwnedEnemyMaterial(_enemyExplosionShader);
            var matInner = CreateOwnedEnemyMaterial(_enemyExplosionShader);
            var matRingA = CreateOwnedEnemyMaterial(_enemyShockwaveShader);
            var matRingB = CreateOwnedEnemyMaterial(_enemyShockwaveShader);
            var matLens = CreateOwnedEnemyMaterial(_enemyShockwaveShader);

            var fireGo = CreatePooledMeshChild("VolumetricFireball", root.transform, _enemySkillSphereMesh, matFireball, out _, out var fireRen);
            var innerGo = CreatePooledMeshChild("InnerPlasmaCore", root.transform, _enemySkillSphereMesh, matInner, out _, out var innerRen);
            var ringAGo = CreatePooledMeshChild("ShockwavePrimary", root.transform, _enemySkillCenteredQuadMesh, matRingA, out _, out var ringARen);
            var ringBGo = CreatePooledMeshChild("ShockwaveCross", root.transform, _enemySkillCenteredQuadMesh, matRingB, out _, out var ringBRen);
            var lensGo = CreatePooledMeshChild("DetonationStarLens", root.transform, _enemySkillBillboardQuadMesh, matLens, out _, out var lensRen);

            return new EnemyExplosionSlot
            {
                Root = root,
                FireballRenderer = fireRen,
                FireballTransform = fireGo.transform,
                InnerCoreRenderer = innerRen,
                InnerCoreTransform = innerGo.transform,
                ShockwaveRenderer = ringARen,
                ShockwaveTransform = ringAGo.transform,
                ShockwaveCrossRenderer = ringBRen,
                ShockwaveCrossTransform = ringBGo.transform,
                LensFlareRenderer = lensRen,
                LensFlareTransform = lensGo.transform,
                MatFireball = matFireball,
                MatInnerCore = matInner,
                MatShockwave = matRingA,
                MatShockwaveCross = matRingB,
                MatLensFlare = matLens
            };
        }

        private static GameObject CreatePooledMeshChild(
            string childName,
            Transform parent,
            Mesh mesh,
            Material material,
            out MeshFilter mf,
            out MeshRenderer mr)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        private void SpawnPooledEnemyBeam(
            Vector3 origin,
            Vector3 targetPos,
            Vector3 dir,
            float width,
            float ringEndRadius,
            float duration,
            float sweepYawRadPerSec,
            Color primary,
            Color secondary,
            bool isBossOrUltimate)
        {
            int slotIdx = AcquireBeamSlotIndex(isBossOrUltimate);
            if (slotIdx < 0) return;

            var b = _enemyBeamPool[slotIdx];
            b.Active = true;
            b.Elapsed = 0f;
            b.Duration = Mathf.Max(0.28f, duration);
            b.Origin = origin;
            b.TargetPos = targetPos;
            b.BaseDir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
            b.Width = Mathf.Max(0.8f, width);
            b.RingEndRadius = Mathf.Max(4f, ringEndRadius);
            b.SweepYawRadPerSec = sweepYawRadPerSec;
            b.RingOnlyMode = false;
            b.HasDualRing = false;
            b.PrimaryColor = primary;
            b.SecondaryColor = secondary;
            b.IsBossOrUltimate = isBossOrUltimate;

            float length = Mathf.Max(2f, (targetPos - origin).magnitude);
            ConfigureBeamMaterial(b.MatCore, 0f, length, primary, secondary, 2.2f);
            ConfigureBeamMaterial(b.MatSheath, 1f, length, secondary, primary, 1.4f);
            ConfigureAdditiveMaskMaterial(b.MatMuzzleFlare, _ngImpactStarLens != null ? _ngImpactStarLens : _fbShockwaveTex, secondary, 3.8f, 0.0f, 1.0f);
            ConfigureAdditiveMaskMaterial(b.MatImpactFlare, _ngImpactStarLens != null ? _ngImpactStarLens : _fbShockwaveTex, primary, 4.2f, 0.0f, 1.0f);
            ConfigureAdditiveMaskMaterial(b.MatImpactRing, _fbShockwaveTex != null ? _fbShockwaveTex : _ngImpactStarLens, primary, 3.2f, 0.025f, 0.92f);

            b.CoreRenderer.enabled = true;
            b.SheathRenderer.enabled = true;
            b.MuzzleFlareRenderer.enabled = true;
            b.ImpactFlareRenderer.enabled = true;
            b.ImpactRingRenderer.enabled = true;
            b.Root.SetActive(true);
            ApplyBeamTransformAndUniforms(b, 0f, GetEnemyVfxCamera());
        }

        private void SpawnPooledEnemyRingBurst(
            Vector3 center,
            float endRadius,
            float duration,
            Color primary,
            Color secondary,
            bool isBossOrUltimate,
            bool dualRing)
        {
            int slotIdx = AcquireBeamSlotIndex(isBossOrUltimate);
            if (slotIdx < 0) return;

            var b = _enemyBeamPool[slotIdx];
            b.Active = true;
            b.Elapsed = 0f;
            b.Duration = Mathf.Max(0.32f, duration);
            b.Origin = center;
            b.TargetPos = center;
            b.BaseDir = Vector3.forward;
            b.Width = 1f;
            b.RingEndRadius = Mathf.Clamp(endRadius, 8f, 360f);
            b.SweepYawRadPerSec = 0f;
            b.RingOnlyMode = true;
            b.HasDualRing = dualRing;
            b.PrimaryColor = primary;
            b.SecondaryColor = secondary;
            b.IsBossOrUltimate = isBossOrUltimate;

            Texture2D ringTex = _fbShockwaveTex != null ? _fbShockwaveTex : _ngSigilSafePocket;
            ConfigureAdditiveMaskMaterial(b.MatImpactRing, ringTex, primary, isBossOrUltimate ? 3.8f : 3.0f, 0.03f, 0.95f);
            ConfigureAdditiveMaskMaterial(b.MatMuzzleFlare, _ngImpactStarLens != null ? _ngImpactStarLens : ringTex, secondary, 3.4f, 0.0f, 0.90f);

            b.CoreRenderer.enabled = false;
            b.SheathRenderer.enabled = false;
            b.ImpactFlareRenderer.enabled = dualRing;
            if (dualRing)
            {
                Texture2D sigil = _ngSigilSafePocket != null ? _ngSigilSafePocket : ringTex;
                ConfigureAdditiveMaskMaterial(b.MatImpactFlare, sigil, secondary, 2.8f, 0.0f, 0.85f);
            }
            b.MuzzleFlareRenderer.enabled = true;
            b.ImpactRingRenderer.enabled = true;
            b.Root.SetActive(true);
            ApplyBeamTransformAndUniforms(b, 0f, GetEnemyVfxCamera());
        }

        private void ApplyTelegraphTransformAndUniforms(EnemyTelegraphSlot s, float progress01, Camera cam)
        {
            Vector3 toTarget = s.TargetPos - s.Origin;
            float dist = toTarget.magnitude;
            Vector3 dir = dist > 0.1f ? (toTarget / dist) : Vector3.forward;
            Vector3 camPos = cam != null ? cam.transform.position : (s.Origin + new Vector3(0f, 25f, -45f));
            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;

            // Orientacao garantida para zero invisibilidade edge-on em 6-DOF
            if (s.Pattern == EnemyShipVfxPattern.LineBeam)
            {
                float beamLen = Mathf.Max(8f, dist);
                float beamWidth = Mathf.Clamp(s.WorldRadius * 0.65f, 6f, 44f);
                Quaternion rot = BuildAxisBillboardRotation(dir, s.Origin + dir * (beamLen * 0.5f), camPos);
                s.SdfTransform.SetPositionAndRotation(s.Origin, rot);
                // Shader LineBeam usa halfW=0.72 e halfL=0.94 da quad
                s.SdfTransform.localScale = new Vector3(beamWidth / 0.72f, 1f, beamLen / 0.94f);

                s.SigilTransform.SetPositionAndRotation(s.Origin + (camPos - s.Origin).normalized * 0.12f, rot);
                s.SigilTransform.localScale = new Vector3(beamWidth * 0.85f, 1f, beamLen);
                s.SigilRenderer.enabled = true;
            }
            else if (s.Pattern == EnemyShipVfxPattern.ConeWedge)
            {
                float coneRadius = Mathf.Clamp(s.WorldRadius * 1.45f, 20f, 260f);
                Quaternion rot = BuildAxisBillboardRotation(dir, s.Origin + dir * (coneRadius * 0.5f), camPos);
                s.SdfTransform.SetPositionAndRotation(s.Origin, rot);
                float scale = (coneRadius * 2f) / 0.90f;
                s.SdfTransform.localScale = new Vector3(scale, 1f, scale);
                s.SigilRenderer.enabled = false;
            }
            else
            {
                Vector3 center = s.Pattern == EnemyShipVfxPattern.MissileSalvo ? s.TargetPos : s.Origin;
                Quaternion planeRot = Quaternion.LookRotation(camUp, -camFwd);
                s.SdfTransform.SetPositionAndRotation(center, planeRot);
                float scale = (s.WorldRadius * 2f) / 0.90f;
                s.SdfTransform.localScale = new Vector3(scale, 1f, scale);

                float spinDeg = s.Elapsed * (s.Pattern == EnemyShipVfxPattern.ClockRay360 ? 22f : -18f);
                Quaternion sigilRot = planeRot * Quaternion.AngleAxis(spinDeg, Vector3.up);
                s.SigilTransform.SetPositionAndRotation(center - camFwd * 0.2f, sigilRot);
                s.SigilTransform.localScale = new Vector3(s.WorldRadius * 2.04f, 1f, s.WorldRadius * 2.04f);
                s.SigilRenderer.enabled = true;
            }

            // Charge-up star lens no caster
            float urgency = Mathf.SmoothStep(0.75f, 1.0f, progress01);
            float pulse = 0.85f + 0.15f * Mathf.Sin(s.Elapsed * (10f + 22f * urgency));
            float lensScale = Mathf.Lerp(s.WorldRadius * 0.22f, s.WorldRadius * 0.55f, progress01);
            lensScale = Mathf.Clamp(lensScale, 4f, 36f) * pulse;
            Vector3 lensPos = s.Origin;
            s.ChargeLensTransform.SetPositionAndRotation(lensPos, cam != null ? cam.transform.rotation : Quaternion.identity);
            s.ChargeLensTransform.localScale = new Vector3(lensScale, lensScale, 1f);

            // Uniforms SDF
            if (s.MatSdf != null)
            {
                if (s.MatSdf.HasProperty(EsPropProgress)) s.MatSdf.SetFloat(EsPropProgress, progress01);
                if (s.MatSdf.HasProperty(EsPropDangerPulse)) s.MatSdf.SetFloat(EsPropDangerPulse, 0.85f + urgency * 1.15f);
                float alphaFade = Mathf.Clamp01(progress01 * 5.0f) * (s.IsBossOrUltimate ? 0.95f : 0.84f);
                SetMaterialAlpha(s.MatSdf, s.PrimaryColor, alphaFade);
            }

            if (s.MatSigil != null && s.SigilRenderer.enabled)
            {
                float sigilAlpha = Mathf.Lerp(0.18f, 0.72f, progress01) * (0.85f + 0.35f * urgency);
                SetMaterialAlpha(s.MatSigil, s.SecondaryColor, sigilAlpha);
                if (s.MatSigil.HasProperty(EsPropEmissionPower))
                    s.MatSigil.SetFloat(EsPropEmissionPower, 1.3f + progress01 * 2.2f + urgency * 1.6f);
            }

            if (s.MatChargeLens != null)
            {
                float lensAlpha = Mathf.Lerp(0.32f, 0.96f, progress01);
                SetMaterialAlpha(s.MatChargeLens, Color.Lerp(s.PrimaryColor, s.SecondaryColor, urgency), lensAlpha);
                if (s.MatChargeLens.HasProperty(EsPropEmissionPower))
                    s.MatChargeLens.SetFloat(EsPropEmissionPower, 1.9f + progress01 * 3.4f + urgency * 2.2f);
            }
        }

        private void ApplyBeamTransformAndUniforms(EnemyBeamSlot b, float norm01, Camera cam)
        {
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;

            float env = norm01 < 0.14f
                ? (norm01 / 0.14f)
                : (1f - Mathf.SmoothStep(0.32f, 1.0f, norm01));
            env = Mathf.Clamp01(env);

            if (b.RingOnlyMode)
            {
                float r = Mathf.Lerp(b.RingEndRadius * 0.12f, b.RingEndRadius, 1f - Mathf.Pow(1f - norm01, 2.2f));
                Quaternion planeRot = Quaternion.LookRotation(camUp, -camFwd);
                b.ImpactRingTransform.SetPositionAndRotation(b.Origin, planeRot);
                b.ImpactRingTransform.localScale = new Vector3(r * 2f, 1f, r * 2f);
                if (b.MatImpactRing != null)
                {
                    if (b.MatImpactRing.HasProperty(EsPropDissolve)) b.MatImpactRing.SetFloat(EsPropDissolve, norm01);
                    SetMaterialAlpha(b.MatImpactRing, b.PrimaryColor, Mathf.Clamp01((1f - norm01) * 1.1f));
                }

                float flareScale = Mathf.Lerp(b.RingEndRadius * 0.55f, b.RingEndRadius * 0.12f, norm01);
                b.MuzzleFlareTransform.SetPositionAndRotation(b.Origin, camRot);
                b.MuzzleFlareTransform.localScale = new Vector3(flareScale, flareScale, 1f);
                if (b.MatMuzzleFlare != null)
                {
                    SetMaterialAlpha(b.MatMuzzleFlare, b.SecondaryColor, Mathf.Clamp01(1f - norm01 * 1.35f));
                }

                if (b.HasDualRing && b.ImpactFlareRenderer.enabled)
                {
                    float r2 = r * 0.82f;
                    b.ImpactFlareTransform.SetPositionAndRotation(b.Origin - camFwd * 0.2f, camRot * Quaternion.AngleAxis(b.Elapsed * 48f, Vector3.forward));
                    b.ImpactFlareTransform.localScale = new Vector3(r2 * 2f, r2 * 2f, 1f);
                    if (b.MatImpactFlare != null)
                    {
                        if (b.MatImpactFlare.HasProperty(EsPropDissolve)) b.MatImpactFlare.SetFloat(EsPropDissolve, norm01 * 0.9f);
                        SetMaterialAlpha(b.MatImpactFlare, b.SecondaryColor, Mathf.Clamp01((1f - norm01) * 0.88f));
                    }
                }
                return;
            }

            Vector3 dir = b.SweepYawRadPerSec != 0f
                ? (Quaternion.AngleAxis(b.Elapsed * b.SweepYawRadPerSec * Mathf.Rad2Deg, Vector3.up) * b.BaseDir).normalized
                : b.BaseDir;
            float len = Mathf.Max(2f, (b.TargetPos - b.Origin).magnitude);
            Vector3 endPos = b.Origin + dir * len;
            Quaternion beamRot = Quaternion.LookRotation(dir, Vector3.up);

            float coreW = b.Width * Mathf.Lerp(0.25f, 1.0f, env);
            float sheathW = b.Width * 2.15f * Mathf.Lerp(0.35f, 1.0f, env);

            b.CoreTransform.SetPositionAndRotation(b.Origin, beamRot);
            b.CoreTransform.localScale = new Vector3(coreW, coreW, len);
            b.SheathTransform.SetPositionAndRotation(b.Origin, beamRot);
            b.SheathTransform.localScale = new Vector3(sheathW, sheathW, len);

            if (b.MatCore != null)
            {
                ApplyBeamEnvelopeColors(b.MatCore, b.PrimaryColor, b.SecondaryColor, 2.2f * env);
                if (b.MatCore.HasProperty(EsPropChargePulse)) b.MatCore.SetFloat(EsPropChargePulse, env * 1.45f);
                if (b.MatCore.HasProperty(EsPropBeamLengthMeters)) b.MatCore.SetFloat(EsPropBeamLengthMeters, len);
                SetMaterialAlpha(b.MatCore, b.PrimaryColor, env);
            }
            if (b.MatSheath != null)
            {
                ApplyBeamEnvelopeColors(b.MatSheath, b.SecondaryColor, b.PrimaryColor, 1.4f * env);
                if (b.MatSheath.HasProperty(EsPropChargePulse)) b.MatSheath.SetFloat(EsPropChargePulse, env * 0.85f);
                if (b.MatSheath.HasProperty(EsPropBeamLengthMeters)) b.MatSheath.SetFloat(EsPropBeamLengthMeters, len);
                SetMaterialAlpha(b.MatSheath, b.SecondaryColor, env * 0.85f);
            }

            float muzzleScale = Mathf.Clamp(b.Width * 3.8f, 6f, 38f) * (0.55f + 0.75f * env);
            b.MuzzleFlareTransform.SetPositionAndRotation(b.Origin, camRot);
            b.MuzzleFlareTransform.localScale = new Vector3(muzzleScale, muzzleScale, 1f);
            if (b.MatMuzzleFlare != null)
                SetMaterialAlpha(b.MatMuzzleFlare, b.SecondaryColor, env);

            float impactScale = Mathf.Clamp(b.Width * 4.6f, 7f, 44f) * (0.45f + 0.85f * env);
            b.ImpactFlareTransform.SetPositionAndRotation(endPos, camRot);
            b.ImpactFlareTransform.localScale = new Vector3(impactScale, impactScale, 1f);
            if (b.MatImpactFlare != null)
                SetMaterialAlpha(b.MatImpactFlare, b.PrimaryColor, env);

            float ringRad = Mathf.Lerp(b.Width * 1.2f, b.RingEndRadius, norm01);
            b.ImpactRingTransform.SetPositionAndRotation(endPos, Quaternion.LookRotation(camUp, -camFwd));
            b.ImpactRingTransform.localScale = new Vector3(ringRad * 2f, 1f, ringRad * 2f);
            if (b.MatImpactRing != null)
            {
                if (b.MatImpactRing.HasProperty(EsPropDissolve)) b.MatImpactRing.SetFloat(EsPropDissolve, norm01);
                SetMaterialAlpha(b.MatImpactRing, b.PrimaryColor, Mathf.Clamp01(1f - norm01));
            }
        }

        private void ApplyExplosionTransformAndUniforms(EnemyExplosionSlot e, float norm01, Camera cam)
        {
            float expand = 1f - Mathf.Pow(1f - norm01, 2.75f);
            float diameter = e.BaseRadius * 2f * Mathf.Lerp(0.28f, 1.55f, expand);
            Quaternion spin = Quaternion.Euler(e.SpinEulerPerSec * e.Elapsed);

            e.FireballTransform.SetPositionAndRotation(e.WorldPos, spin);
            e.FireballTransform.localScale = Vector3.one * diameter;

            float innerDiameter = diameter * Mathf.Lerp(0.76f, 0.25f, norm01);
            e.InnerCoreTransform.SetPositionAndRotation(e.WorldPos, Quaternion.Inverse(spin));
            e.InnerCoreTransform.localScale = Vector3.one * innerDiameter;

            if (e.MatFireball != null)
            {
                if (e.MatFireball.HasProperty(EsPropDissolve)) e.MatFireball.SetFloat(EsPropDissolve, norm01);
                if (e.MatFireball.HasProperty(EsPropAlpha)) e.MatFireball.SetFloat(EsPropAlpha, Mathf.Clamp01(1.15f - norm01 * 0.95f));
                if (e.MatFireball.HasProperty(EsPropGlowIntensity))
                    e.MatFireball.SetFloat(EsPropGlowIntensity, Mathf.Lerp(e.HeavyCapital ? 6.2f : 4.4f, 0.85f, norm01));
            }

            if (e.MatInnerCore != null)
            {
                float coreDissolve = Mathf.Clamp01(norm01 * 1.45f);
                if (e.MatInnerCore.HasProperty(EsPropDissolve)) e.MatInnerCore.SetFloat(EsPropDissolve, coreDissolve);
                if (e.MatInnerCore.HasProperty(EsPropAlpha)) e.MatInnerCore.SetFloat(EsPropAlpha, Mathf.Clamp01(1f - coreDissolve));
            }

            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;

            float ringDiameter = e.BaseRadius * Mathf.Lerp(0.8f, e.HeavyCapital ? 5.2f : 3.8f, expand);
            Quaternion ringPlaneRot = Quaternion.LookRotation(camUp, -camFwd);
            e.ShockwaveTransform.SetPositionAndRotation(e.WorldPos, ringPlaneRot);
            e.ShockwaveTransform.localScale = new Vector3(ringDiameter, 1f, ringDiameter);
            if (e.MatShockwave != null)
            {
                if (e.MatShockwave.HasProperty(EsPropDissolve)) e.MatShockwave.SetFloat(EsPropDissolve, norm01);
                SetMaterialAlpha(e.MatShockwave, e.TintColor, Mathf.Clamp01((1f - norm01) * 1.05f));
            }

            if (e.HeavyCapital && e.ShockwaveCrossRenderer.enabled)
            {
                e.ShockwaveCrossTransform.SetPositionAndRotation(e.WorldPos, Quaternion.Euler(28f, e.Elapsed * 25f, 0f));
                float crossScale = ringDiameter * 0.86f;
                e.ShockwaveCrossTransform.localScale = new Vector3(crossScale, 1f, crossScale);
                if (e.MatShockwaveCross != null)
                {
                    if (e.MatShockwaveCross.HasProperty(EsPropDissolve)) e.MatShockwaveCross.SetFloat(EsPropDissolve, Mathf.Clamp01(norm01 * 1.15f));
                    SetMaterialAlpha(e.MatShockwaveCross, e.SecondaryColor, Mathf.Clamp01((1f - norm01 * 1.1f) * 0.90f));
                }
            }

            float flashFade = Mathf.Clamp01(1f - norm01 * 2.6f);
            e.LensFlareRenderer.enabled = flashFade > 0.01f;
            if (e.LensFlareRenderer.enabled)
            {
                float flashSize = e.BaseRadius * (e.HeavyCapital ? 5.5f : 3.8f) * Mathf.Lerp(0.55f, 1.35f, Mathf.Clamp01(norm01 * 3f));
                e.LensFlareTransform.SetPositionAndRotation(e.WorldPos, camRot);
                e.LensFlareTransform.localScale = new Vector3(flashSize, flashSize, 1f);
                if (e.MatLensFlare != null)
                    SetMaterialAlpha(e.MatLensFlare, e.SecondaryColor, flashFade);
            }
        }

        private void ConfigureTelegraphMaterial(
            Material mat,
            Color primary,
            Color secondary,
            Texture2D lut,
            float patternMode,
            float arcRadians)
        {
            if (mat == null) return;
            Color hdrPrimary = primary * 2.2f; hdrPrimary.a = 1f;
            Color hdrSecondary = secondary * 2.8f; hdrSecondary.a = 1f;

            if (mat.HasProperty(EsPropColor)) mat.SetColor(EsPropColor, hdrPrimary);
            if (mat.HasProperty(EsPropBaseColor)) mat.SetColor(EsPropBaseColor, hdrPrimary);
            if (mat.HasProperty(EsPropSecondaryColor)) mat.SetColor(EsPropSecondaryColor, hdrSecondary);
            if (mat.HasProperty(EsPropNoiseTex) && _ngNoisePackA != null) mat.SetTexture(EsPropNoiseTex, _ngNoisePackA);
            if (mat.HasProperty(EsPropLutTex) && lut != null) mat.SetTexture(EsPropLutTex, lut);
            if (mat.HasProperty(EsPropPatternMode)) mat.SetFloat(EsPropPatternMode, patternMode);
            if (mat.HasProperty(EsPropProgress)) mat.SetFloat(EsPropProgress, 0f);
            if (mat.HasProperty(EsPropDangerPulse)) mat.SetFloat(EsPropDangerPulse, 1.0f);
            if (mat.HasProperty(EsPropAlpha)) mat.SetFloat(EsPropAlpha, 0.90f);
            if (mat.HasProperty(EsPropEdgeSharpness)) mat.SetFloat(EsPropEdgeSharpness, 28f);
            if (mat.HasProperty(EsPropScrollSpeed)) mat.SetFloat(EsPropScrollSpeed, 1.65f);
            if (mat.HasProperty(EsPropArcRadians)) mat.SetFloat(EsPropArcRadians, arcRadians);
        }

        private void ConfigureExplosionMaterial(
            Material mat,
            Texture2D lut,
            Color tint,
            float displace,
            float glow,
            Color soot,
            float rimPower,
            float scrollSpeed)
        {
            if (mat == null) return;
            if (mat.HasProperty(EsPropNoisePackA) && _ngNoisePackA != null) mat.SetTexture(EsPropNoisePackA, _ngNoisePackA);
            if (mat.HasProperty(EsPropNoisePackB) && _ngNoisePackB != null) mat.SetTexture(EsPropNoisePackB, _ngNoisePackB);
            if (mat.HasProperty(EsPropLutTex) && lut != null) mat.SetTexture(EsPropLutTex, lut);
            if (mat.HasProperty(EsPropLutRowV)) mat.SetFloat(EsPropLutRowV, 0.5f);
            if (mat.HasProperty(EsPropDissolve)) mat.SetFloat(EsPropDissolve, 0f);
            if (mat.HasProperty(EsPropDisplaceStrength)) mat.SetFloat(EsPropDisplaceStrength, displace);
            if (mat.HasProperty(EsPropGlowIntensity)) mat.SetFloat(EsPropGlowIntensity, glow);
            if (mat.HasProperty(EsPropSootColor)) mat.SetColor(EsPropSootColor, soot);
            if (mat.HasProperty(EsPropRimPower)) mat.SetFloat(EsPropRimPower, rimPower);
            if (mat.HasProperty(EsPropScrollSpeed)) mat.SetFloat(EsPropScrollSpeed, scrollSpeed);
            if (mat.HasProperty(EsPropAlpha)) mat.SetFloat(EsPropAlpha, 1f);
            if (mat.HasProperty(EsPropColor)) mat.SetColor(EsPropColor, tint);
            if (mat.HasProperty(EsPropBaseColor)) mat.SetColor(EsPropBaseColor, tint);
            if (mat.HasProperty(EsPropBaseMap) && _ngNoisePackA != null) mat.SetTexture(EsPropBaseMap, _ngNoisePackA);
        }

        private static void ApplyBeamEnvelopeColors(Material mat, Color primary, Color secondary, float boost)
        {
            if (mat == null) return;
            float b = Mathf.Max(0f, boost);
            Color coreHdr = Color.Lerp(primary, Color.white, 0.72f) * (b * 2.4f); coreHdr.a = 1f;
            Color glowHdr = primary * (b * 1.9f); glowHdr.a = 1f;
            Color outerHdr = secondary * (b * 1.15f); outerHdr.a = 1f;

            if (mat.HasProperty(EsPropCoreColor)) mat.SetColor(EsPropCoreColor, coreHdr);
            if (mat.HasProperty(EsPropGlowColor)) mat.SetColor(EsPropGlowColor, glowHdr);
            if (mat.HasProperty(EsPropOuterColor)) mat.SetColor(EsPropOuterColor, outerHdr);
            if (mat.HasProperty(EsPropBaseColor)) mat.SetColor(EsPropBaseColor, glowHdr);
        }

        private void ConfigureBeamMaterial(
            Material mat,
            float beamMode,
            float lengthMeters,
            Color primary,
            Color secondary,
            float coreBoost)
        {
            if (mat == null) return;
            ApplyBeamEnvelopeColors(mat, primary, secondary, coreBoost);
            if (mat.HasProperty(EsPropMainTex) && _fbBeamCoreTex != null) mat.SetTexture(EsPropMainTex, _fbBeamCoreTex);
            if (mat.HasProperty(EsPropBaseMap) && _fbBeamCoreTex != null) mat.SetTexture(EsPropBaseMap, _fbBeamCoreTex);
            if (mat.HasProperty(EsPropNoiseTex))
            {
                Texture2D streamTex = _ngNoisePackA != null ? _ngNoisePackA : _fbBeamPlasmaTex;
                if (streamTex != null) mat.SetTexture(EsPropNoiseTex, streamTex);
            }
            if (mat.HasProperty(EsPropBeamMode)) mat.SetFloat(EsPropBeamMode, beamMode);
            if (mat.HasProperty(EsPropBeamLengthMeters)) mat.SetFloat(EsPropBeamLengthMeters, lengthMeters);
            if (mat.HasProperty(EsPropUseMainTex)) mat.SetFloat(EsPropUseMainTex, 0.85f);
            if (mat.HasProperty(EsPropCoreSharpness)) mat.SetFloat(EsPropCoreSharpness, beamMode < 0.5f ? 18f : 8f);
            if (mat.HasProperty(EsPropAuraFalloff)) mat.SetFloat(EsPropAuraFalloff, beamMode < 0.5f ? 2.4f : 1.7f);
            if (mat.HasProperty(EsPropScrollSpeed)) mat.SetFloat(EsPropScrollSpeed, 46f);
            if (mat.HasProperty(EsPropTurbulence)) mat.SetFloat(EsPropTurbulence, 0.24f);
            if (mat.HasProperty(EsPropInternalArcIntensity)) mat.SetFloat(EsPropInternalArcIntensity, 2.9f);
            if (mat.HasProperty(EsPropBeamPattern)) mat.SetFloat(EsPropBeamPattern, 0f);
            if (mat.HasProperty(EsPropMissTipFade)) mat.SetFloat(EsPropMissTipFade, 0f);
            if (mat.HasProperty(EsPropDepthIntersectFlare)) mat.SetFloat(EsPropDepthIntersectFlare, 1.45f);
            if (mat.HasProperty(EsPropVolumetricSoftness)) mat.SetFloat(EsPropVolumetricSoftness, 1.15f);
        }

        private void ConfigureAdditiveMaskMaterial(
            Material mat,
            Texture2D mainTex,
            Color tint,
            float emissionPower,
            float distortStrength,
            float alpha)
        {
            if (mat == null) return;
            if (mat.HasProperty(EsPropMainTex) && mainTex != null) mat.SetTexture(EsPropMainTex, mainTex);
            if (mat.HasProperty(EsPropBaseMap) && mainTex != null) mat.SetTexture(EsPropBaseMap, mainTex);
            if (mat.HasProperty(EsPropNoiseTex) && _ngNoisePackA != null) mat.SetTexture(EsPropNoiseTex, _ngNoisePackA);
            Color c = tint; c.a = Mathf.Clamp01(alpha);
            if (mat.HasProperty(EsPropColor)) mat.SetColor(EsPropColor, c);
            if (mat.HasProperty(EsPropBaseColor)) mat.SetColor(EsPropBaseColor, c);
            Color coreC = Color.Lerp(tint, Color.white, 0.72f) * 2.8f; coreC.a = 1f;
            if (mat.HasProperty(EsPropCoreColor)) mat.SetColor(EsPropCoreColor, coreC);
            if (mat.HasProperty(EsPropEmissionPower)) mat.SetFloat(EsPropEmissionPower, emissionPower);
            if (mat.HasProperty(EsPropDistortStrength)) mat.SetFloat(EsPropDistortStrength, distortStrength);
            if (mat.HasProperty(EsPropDissolve)) mat.SetFloat(EsPropDissolve, 0f);
            if (mat.HasProperty(EsPropAlpha)) mat.SetFloat(EsPropAlpha, Mathf.Clamp01(alpha));
        }

        private static void SetMaterialAlpha(Material mat, Color rgb, float alpha)
        {
            if (mat == null) return;
            float a = Mathf.Clamp01(alpha);
            if (mat.HasProperty(EsPropAlpha))
            {
                mat.SetFloat(EsPropAlpha, a);
            }
            else if (mat.HasProperty(EsPropBaseColor))
            {
                Color c = rgb; c.a = a;
                mat.SetColor(EsPropBaseColor, c);
            }
            else if (mat.HasProperty(EsPropColor))
            {
                Color c = rgb; c.a = a;
                mat.SetColor(EsPropColor, c);
            }
        }

        private int AcquireTelegraphSlotIndex(bool preferPreserveBoss)
        {
            if (_enemyTelegraphPool == null || _enemyTelegraphPool.Length == 0) return -1;
            int bestIdx = -1;
            float bestScore = -1f;
            for (int i = 0; i < _enemyTelegraphPool.Length; i++)
            {
                var s = _enemyTelegraphPool[i];
                if (!s.Active) return i;
                float norm = s.Elapsed / Mathf.Max(0.05f, s.Duration);
                float score = norm + ((preferPreserveBoss && !s.IsBossOrUltimate) ? 2f : (s.IsBossOrUltimate ? -1f : 0f));
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private int AcquireBeamSlotIndex(bool preferPreserveBoss)
        {
            if (_enemyBeamPool == null || _enemyBeamPool.Length == 0) return -1;
            int bestIdx = -1;
            float bestScore = -1f;
            for (int i = 0; i < _enemyBeamPool.Length; i++)
            {
                var b = _enemyBeamPool[i];
                if (!b.Active) return i;
                float norm = b.Elapsed / Mathf.Max(0.05f, b.Duration);
                float score = norm + ((preferPreserveBoss && !b.IsBossOrUltimate) ? 2f : (b.IsBossOrUltimate ? -1f : 0f));
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private int AcquireExplosionSlotIndex(bool preferPreserveHeavy)
        {
            if (_enemyExplosionPool == null || _enemyExplosionPool.Length == 0) return -1;
            int bestIdx = -1;
            float bestScore = -1f;
            for (int i = 0; i < _enemyExplosionPool.Length; i++)
            {
                var e = _enemyExplosionPool[i];
                if (!e.Active) return i;
                float norm = e.Elapsed / Mathf.Max(0.05f, e.Duration);
                float score = norm + ((preferPreserveHeavy && !e.HeavyCapital) ? 2f : (e.HeavyCapital ? -1f : 0f));
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void DeactivateTelegraphSlot(EnemyTelegraphSlot s)
        {
            s.Active = false;
            s.CasterTransform = null;
            s.HadCaster = false;
            s.TargetsPlayer = false;
            if (s.Root != null) s.Root.SetActive(false);
        }

        private void RefreshEnemyShipThreatReadout()
        {
            bool hasBoss = false;
            string bossTitle = string.Empty;
            float bossProg = 0f;
            float bossRem = float.MaxValue;
            bool bossIsUlt = false;

            bool hasRwr = false;
            string rwrTitle = string.Empty;
            float rwrRem = float.MaxValue;

            bool invuln = InvulnerabilityGuard.IsInvulnerable;

            if (_enemyTelegraphPool != null)
            {
                for (int i = 0; i < _enemyTelegraphPool.Length; i++)
                {
                    var s = _enemyTelegraphPool[i];
                    if (!s.Active) continue;

                    float rem = Mathf.Max(0f, s.Duration - s.Elapsed);
                    float prog = Mathf.Clamp01(s.Elapsed / Mathf.Max(0.05f, s.Duration));
                    string label = TLocal(s.TitlePt, s.TitleEn);

                    if (s.IsBossOrUltimate)
                    {
                        bool beatsBoss = !hasBoss
                            || (s.IsUltimate && !bossIsUlt)
                            || (s.IsUltimate == bossIsUlt && rem < bossRem);
                        if (beatsBoss)
                        {
                            hasBoss = true;
                            bossIsUlt = s.IsUltimate;
                            bossTitle = label;
                            bossProg = prog;
                            bossRem = rem;
                        }
                    }

                    if (!invuln && s.TargetsPlayer)
                    {
                        if (!hasRwr || rem < rwrRem)
                        {
                            hasRwr = true;
                            rwrRem = rem;
                            rwrTitle = label;
                        }
                    }
                }
            }

            _hasActiveEnemyShipBossCast = hasBoss;
            _activeEnemyShipCastTitle = hasBoss ? bossTitle : string.Empty;
            _activeEnemyShipCastProgress = hasBoss ? bossProg : 0f;
            _activeEnemyShipCastRemainingSec = hasBoss ? bossRem : 0f;

            _isAiRwrThreatLockActive = hasRwr;
            _activeAiRwrThreatLabel = hasRwr
                ? TLocal($"TRAVA RWR: {rwrTitle}", $"RWR LOCK: {rwrTitle}")
                : string.Empty;
        }

        private void ClearEnemyShipThreatReadout()
        {
            _hasActiveEnemyShipBossCast = false;
            _activeEnemyShipCastTitle = string.Empty;
            _activeEnemyShipCastProgress = 0f;
            _activeEnemyShipCastRemainingSec = 0f;
            _isAiRwrThreatLockActive = false;
            _activeAiRwrThreatLabel = string.Empty;
        }

        private bool EvaluateTargetsPlayer(Vector3 origin, Vector3 targetPos, float radius, EnemyShipVfxPattern pattern)
        {
            if (InvulnerabilityGuard.IsInvulnerable || !IsActive || _isSpaceShipDead || _shipRoot == null)
                return false;

            Vector3 playerPos = _shipRoot.transform.position;
            float triggerDist = Mathf.Max(radius + 95f, 160f);
            if ((targetPos - playerPos).sqrMagnitude <= triggerDist * triggerDist)
                return true;

            if (pattern == EnemyShipVfxPattern.ClockRay360 || pattern == EnemyShipVfxPattern.SafePocketRing || pattern == EnemyShipVfxPattern.EmpNova)
            {
                return (origin - playerPos).sqrMagnitude <= triggerDist * triggerDist;
            }

            return false;
        }

        private static bool IsBossOrUltimateEnemySkill(EnemyShipSkillDef skill)
        {
            if (skill == null) return false;
            if (skill.IsUltimate) return true;
            if (skill.VfxPattern == EnemyShipVfxPattern.ClockRay360 || skill.VfxPattern == EnemyShipVfxPattern.SafePocketRing)
                return true;
            string arch = skill.ShipArchetypeId ?? string.Empty;
            return arch.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0
                || arch.IndexOf("dreadnought", StringComparison.OrdinalIgnoreCase) >= 0
                || arch.IndexOf("leviathan", StringComparison.OrdinalIgnoreCase) >= 0
                || arch.IndexOf("world_eater", StringComparison.OrdinalIgnoreCase) >= 0
                || arch.IndexOf("siegecruiser", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static float MapPatternToTelegraphMode(EnemyShipVfxPattern pattern)
        {
            switch (pattern)
            {
                case EnemyShipVfxPattern.LineBeam: return 0f;
                case EnemyShipVfxPattern.SafePocketRing: return 1f;
                case EnemyShipVfxPattern.MissileSalvo: return 1f;
                case EnemyShipVfxPattern.ShieldPulse: return 1f;
                case EnemyShipVfxPattern.ClockRay360: return 2f;
                case EnemyShipVfxPattern.EmpNova: return 2f;
                case EnemyShipVfxPattern.ConeWedge: return 3f;
                default: return 1f;
            }
        }

        private Texture2D ResolveSigilMaskForPattern(EnemyShipVfxPattern pattern)
        {
            switch (pattern)
            {
                case EnemyShipVfxPattern.LineBeam:
                    return _ngSigilBeam != null ? _ngSigilBeam : _fbShockwaveTex;
                case EnemyShipVfxPattern.ClockRay360:
                case EnemyShipVfxPattern.EmpNova:
                    return _ngSigilClockRay != null ? _ngSigilClockRay : _fbShockwaveTex;
                case EnemyShipVfxPattern.ShieldPulse:
                    return _fbHexShieldMask != null ? _fbHexShieldMask : (_ngSigilSafePocket != null ? _ngSigilSafePocket : _fbShockwaveTex);
                case EnemyShipVfxPattern.SafePocketRing:
                case EnemyShipVfxPattern.MissileSalvo:
                default:
                    return _ngSigilSafePocket != null ? _ngSigilSafePocket : _fbShockwaveTex;
            }
        }

        private Texture2D ChooseEnemySkillLut(Color primary, Color secondary)
        {
            if (primary.g > primary.r * 1.18f && primary.g > primary.b * 1.18f && _ngLutAcid != null)
                return _ngLutAcid;
            if ((primary.b >= primary.r * 0.85f || secondary.b > secondary.r * 1.1f) && _ngLutVoid != null)
                return _ngLutVoid;
            return _ngLutThermal != null ? _ngLutThermal : (_ngLutVoid != null ? _ngLutVoid : _ngLutAcid);
        }

        private static Color ParseEnemySkillHex(string hex, Color fallback)
        {
            if (!string.IsNullOrWhiteSpace(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
                return parsed;
            return fallback;
        }

        private Camera GetEnemyVfxCamera()
        {
            return _flightCamera != null ? _flightCamera : Camera.main;
        }

        private static Quaternion BuildAxisBillboardRotation(Vector3 forwardAxis, Vector3 midPoint, Vector3 camPos)
        {
            Vector3 fwd = forwardAxis.sqrMagnitude > 0.0001f ? forwardAxis.normalized : Vector3.forward;
            Vector3 toCam = camPos - midPoint;
            Vector3 side = Vector3.Cross(toCam, fwd);
            if (side.sqrMagnitude < 0.0001f)
            {
                side = Vector3.Cross(Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up, fwd);
            }
            side.Normalize();
            Vector3 up = Vector3.Cross(fwd, side).normalized;
            return Quaternion.LookRotation(fwd, up);
        }

        private static Mesh BuildEnemyXzQuadMesh(string meshName, float minX, float maxX, float minZ, float maxZ)
        {
            var mesh = new Mesh
            {
                name = meshName,
                vertices = new[]
                {
                    new Vector3(minX, 0f, minZ),
                    new Vector3(maxX, 0f, minZ),
                    new Vector3(maxX, 0f, maxZ),
                    new Vector3(minX, 0f, maxZ)
                },
                normals = new[]
                {
                    Vector3.up, Vector3.up, Vector3.up, Vector3.up
                },
                uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f)
                },
                colors = new[]
                {
                    Color.white, Color.white, Color.white, Color.white
                },
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildEnemyXyQuadMesh(string meshName)
        {
            var mesh = new Mesh
            {
                name = meshName,
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f)
                },
                normals = new[]
                {
                    Vector3.back, Vector3.back, Vector3.back, Vector3.back
                },
                uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f)
                },
                colors = new[]
                {
                    Color.white, Color.white, Color.white, Color.white
                },
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildEnemyBeamCrossMesh(string meshName)
        {
            const int planes = 3;
            var verts = new Vector3[planes * 4];
            var normals = new Vector3[planes * 4];
            var uvs = new Vector2[planes * 4];
            var colors = new Color[planes * 4];
            var tris = new int[planes * 6];

            for (int p = 0; p < planes; p++)
            {
                float angle = p * 60f * Mathf.Deg2Rad;
                Vector3 side = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.5f;
                Vector3 normal = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f);

                int v = p * 4;
                verts[v + 0] = -side;
                verts[v + 1] = side;
                verts[v + 2] = side + Vector3.forward;
                verts[v + 3] = -side + Vector3.forward;

                normals[v + 0] = normal;
                normals[v + 1] = normal;
                normals[v + 2] = normal;
                normals[v + 3] = normal;

                // U ao longo de +Z (0..1) e V transversal (0..1) alinhado com PD_CosmicLaserBeamHDR
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(0f, 1f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(1f, 0f);

                colors[v + 0] = Color.white;
                colors[v + 1] = Color.white;
                colors[v + 2] = Color.white;
                colors[v + 3] = Color.white;

                int t = p * 6;
                tris[t + 0] = v + 0;
                tris[t + 1] = v + 2;
                tris[t + 2] = v + 1;
                tris[t + 3] = v + 0;
                tris[t + 4] = v + 3;
                tris[t + 5] = v + 2;
            }

            var mesh = new Mesh
            {
                name = meshName,
                vertices = verts,
                normals = normals,
                uv = uvs,
                colors = colors,
                triangles = tris
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DestroyEnemySkillMesh(ref Mesh mesh)
        {
            if (mesh != null)
            {
                SafeDestroy(mesh);
                mesh = null;
            }
        }
    }
}
