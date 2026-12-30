using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>
    /// Perfil biomecânico AAA por espécie de monstro de Vael-Mora (Fase 2).
    /// Substitui a marcha genérica única por biomecânica dedicada de galope rotativo, rastejo de morteiro,
    /// pisada colosso, marcha sobre os nós dos dedos e marcha hexápode aracnídea.
    /// </summary>
    public enum VaelMoraMobGaitProfile
    {
        PredatorGallop = 0,   // Slime Rápido: quadrúpede predador com trote↔galope rotativo, flexão lombar e cauda em chicote
        MortarCrawler = 1,    // Slime Atirador: braços dianteiros com garras puxando o corpo + base viscosa ondulante + recuo do canhão
        ColossusBiped = 2,    // Slime Bruto: bípede massivo com pisada sísmica pesada, ombros amplos e rugido solar
        KnuckleGuardian = 3,  // Guardião de Cristal / Criatura da Fossa: bípede maciço com braços longos e golpes em arco amplo
        ArachnidHexapod = 4   // Aracnídeo Ósseo / Matriarca Abissal: marcha tripé 6 patas + mandíbulas
    }

    public enum VaelMoraSkillTelegraphShape
    {
        Line = 0,
        Cone = 1,
        RingSelf = 2,
        RingTarget = 3
    }

    public enum VaelMoraMobSkillId
    {
        None = 0,
        RapidoPredatorPounce = 10,
        RapidoCrystalSpines = 11,
        AtiradorAcidMortar = 20,
        AtiradorCorrosiveVolley = 21,
        BrutoSeismicSlam = 30,
        BrutoPrismaticNova = 31,
        GuardiaoGlacialCleave = 40,
        GuardiaoCrystalPrison = 41
    }

    public sealed class VaelMoraMobSkillDef
    {
        public VaelMoraMobSkillId Id;
        public VaelMoraMobKind MobKind;
        public int SlotIndex;
        public string NamePt;
        public string NameEn;
        public string ToastPt;
        public string ToastEn;
        public VaelMoraSkillTelegraphShape Shape;
        public float TelegraphSeconds;
        public float CooldownSeconds;
        public float MinRangeMeters;
        public float MaxRangeMeters;
        public float RadiusOrWidthMeters;
        public float ConeHalfAngleDeg;
        public float DamageMultiplier;
        public StatusEffectType StatusEffect;
        public float StatusDurationSeconds;
        public string IconResourcePath;
        public string VfxDecalResourcePath;
        public float AccentR;
        public float AccentG;
        public float AccentB;
        public float LeapArcHeightMeters;
        public float LeapDurationSeconds;
    }

    /// <summary>
    /// Parâmetros PBR anti-plástico calibrados para as 5 espécies de Vael-Mora (pele orgânica fosca +
    /// crevices com AO no canal G do mask + emissão seletiva apenas nos cristais/núcleos).
    /// </summary>
    public readonly struct VaelMoraMobPbrProfile
    {
        public readonly float MaxSmoothness;
        public readonly float BumpScale;
        public readonly float OcclusionStrength;
        public readonly float EmisR;
        public readonly float EmisG;
        public readonly float EmisB;

        public VaelMoraMobPbrProfile(float maxSmoothness, float bumpScale, float occlusionStrength, float emisR, float emisG, float emisB)
        {
            MaxSmoothness = maxSmoothness;
            BumpScale = bumpScale;
            OcclusionStrength = occlusionStrength;
            EmisR = emisR;
            EmisG = emisG;
            EmisB = emisB;
        }
    }

    /// <summary>
    /// Regras puras (Core, zero UnityEngine) de combate, catálogo de habilidades AAA dos monstros da Fase 2 (Vael-Mora),
    /// biomecânica de locomoção/galope/salto parabólico/inclinação em curva e calibração anti-plástico.
    /// </summary>
    public static class VaelMoraMobCombatRules
    {
        public const string VaelMoraCastFrameResource = "Textures/UI/Abilities/VaelMora/ui_vm_cast_frame";
        public const string VaelMoraUiFolderPrefix = "Textures/UI/Abilities/VaelMora/";

        public const string IconPredatorPounce = "Textures/UI/Abilities/VaelMora/skill_vm_predator_pounce";
        public const string IconCrystalSpines = "Textures/UI/Abilities/VaelMora/skill_vm_crystal_spines";
        public const string IconAcidMortar = "Textures/UI/Abilities/VaelMora/skill_vm_acid_mortar";
        public const string IconCorrosiveVolley = "Textures/UI/Abilities/VaelMora/skill_vm_corrosive_volley";
        public const string IconSeismicSlam = "Textures/UI/Abilities/VaelMora/skill_vm_seismic_slam";
        public const string IconPrismaticNova = "Textures/UI/Abilities/VaelMora/skill_vm_prismatic_nova";
        public const string IconGlacialCleave = "Textures/UI/Abilities/VaelMora/skill_vm_glacial_cleave";
        public const string IconCrystalPrison = "Textures/UI/Abilities/VaelMora/skill_vm_crystal_prison";

        public const string VfxClawSlash = "Textures/VFX/VaelMora/vfx_vm_claw_slash";
        public const string VfxAcidCrater = "Textures/VFX/VaelMora/vfx_vm_acid_crater";
        public const string VfxSeismicCrater = "Textures/VFX/VaelMora/vfx_vm_seismic_crater";
        public const string VfxSolarNova = "Textures/VFX/VaelMora/vfx_vm_solar_nova";
        public const string VfxFrostCleave = "Textures/VFX/VaelMora/vfx_vm_frost_cleave";
        public const string VfxCrystalRune = "Textures/VFX/VaelMora/vfx_vm_crystal_rune";

        public static readonly VaelMoraMobSkillDef[] SurfaceSkills =
        {
            // ---- SLIME RÁPIDO (Predador Cristalino Veloz)
            new VaelMoraMobSkillDef
            {
                Id = VaelMoraMobSkillId.RapidoPredatorPounce,
                MobKind = VaelMoraMobKind.SlimeRapido,
                SlotIndex = 0,
                NamePt = "Salto Predatório",
                NameEn = "Predator Pounce",
                ToastPt = "VENENO CRISTALINO!",
                ToastEn = "CRYSTAL VENOM!",
                Shape = VaelMoraSkillTelegraphShape.Line,
                TelegraphSeconds = 0.55f,
                CooldownSeconds = 3.1f,
                MinRangeMeters = 2.0f,
                MaxRangeMeters = 9.2f,
                RadiusOrWidthMeters = 1.25f,
                ConeHalfAngleDeg = 0f,
                DamageMultiplier = 1.55f,
                StatusEffect = StatusEffectType.Poison,
                StatusDurationSeconds = 4.0f,
                IconResourcePath = IconPredatorPounce,
                VfxDecalResourcePath = VfxClawSlash,
                AccentR = 0.22f, AccentG = 0.94f, AccentB = 0.88f,
                LeapArcHeightMeters = 1.65f,
                LeapDurationSeconds = 0.44f
            },
            new VaelMoraMobSkillDef
            {
                Id = VaelMoraMobSkillId.RapidoCrystalSpines,
                MobKind = VaelMoraMobKind.SlimeRapido,
                SlotIndex = 1,
                NamePt = "Estilhaços de Cristal",
                NameEn = "Crystal Spine Volley",
                ToastPt = "LENTIDÃO CRISTALINA!",
                ToastEn = "CRYSTAL SLOW!",
                Shape = VaelMoraSkillTelegraphShape.Cone,
                TelegraphSeconds = 0.68f,
                CooldownSeconds = 5.4f,
                MinRangeMeters = 3.6f,
                MaxRangeMeters = 12.5f,
                RadiusOrWidthMeters = 12.5f,
                ConeHalfAngleDeg = 28f,
                DamageMultiplier = 1.12f,
                StatusEffect = StatusEffectType.Slow,
                StatusDurationSeconds = 3.2f,
                IconResourcePath = IconCrystalSpines,
                VfxDecalResourcePath = VfxClawSlash,
                AccentR = 0.68f, AccentG = 0.42f, AccentB = 1.0f,
                LeapArcHeightMeters = 0f,
                LeapDurationSeconds = 0f
            },

            // ---- SLIME ATIRADOR (Morteiro Biológico Cáustico)
            new VaelMoraMobSkillDef
            {
                Id = VaelMoraMobSkillId.AtiradorAcidMortar,
                MobKind = VaelMoraMobKind.SlimeAtirador,
                SlotIndex = 0,
                NamePt = "Morteiro Ácido",
                NameEn = "Acid Mortar",
                ToastPt = "ÁCIDO CÁUSTICO!",
                ToastEn = "CAUSTIC ACID!",
                Shape = VaelMoraSkillTelegraphShape.RingTarget,
                TelegraphSeconds = 0.82f,
                CooldownSeconds = 5.2f,
                MinRangeMeters = 4.5f,
                MaxRangeMeters = 16.0f,
                RadiusOrWidthMeters = 3.1f,
                ConeHalfAngleDeg = 0f,
                DamageMultiplier = 1.35f,
                StatusEffect = StatusEffectType.Poison,
                StatusDurationSeconds = 4.5f,
                IconResourcePath = IconAcidMortar,
                VfxDecalResourcePath = VfxAcidCrater,
                AccentR = 0.34f, AccentG = 0.98f, AccentB = 0.42f,
                LeapArcHeightMeters = 4.2f,
                LeapDurationSeconds = 0.72f
            },
            new VaelMoraMobSkillDef
            {
                Id = VaelMoraMobSkillId.AtiradorCorrosiveVolley,
                MobKind = VaelMoraMobKind.SlimeAtirador,
                SlotIndex = 1,
                NamePt = "Vórtice Corrosivo",
                NameEn = "Corrosive Barrage",
                ToastPt = "CORROSÃO DE ARMADURA!",
                ToastEn = "ARMOR CORROSION!",
                Shape = VaelMoraSkillTelegraphShape.Cone,
                TelegraphSeconds = 0.66f,
                CooldownSeconds = 3.4f,
                MinRangeMeters = 2.0f,
                MaxRangeMeters = 14.5f,
                RadiusOrWidthMeters = 14.5f,
                ConeHalfAngleDeg = 20f,
                DamageMultiplier = 1.15f,
                StatusEffect = StatusEffectType.Pressagio,
                StatusDurationSeconds = 5.0f,
                IconResourcePath = IconCorrosiveVolley,
                VfxDecalResourcePath = VfxAcidCrater,
                AccentR = 0.72f, AccentG = 0.38f, AccentB = 1.0f,
                LeapArcHeightMeters = 0f,
                LeapDurationSeconds = 0f
            },

            // ---- SLIME BRUTO (Colosso Sísmico Prismático)
            new VaelMoraMobSkillDef
            {
                Id = VaelMoraMobSkillId.BrutoSeismicSlam,
                MobKind = VaelMoraMobKind.SlimeBruto,
                SlotIndex = 0,
                NamePt = "Esmagamento Sísmico",
                NameEn = "Seismic Slam",
                ToastPt = "ATORDOADO!",
                ToastEn = "STUNNED!",
                Shape = VaelMoraSkillTelegraphShape.RingSelf,
                TelegraphSeconds = 0.92f,
                CooldownSeconds = 3.4f,
                MinRangeMeters = 0f,
                MaxRangeMeters = 4.6f,
                RadiusOrWidthMeters = 4.6f,
                ConeHalfAngleDeg = 0f,
                DamageMultiplier = 1.72f,
                StatusEffect = StatusEffectType.Stun,
                StatusDurationSeconds = 1.6f,
                IconResourcePath = IconSeismicSlam,
                VfxDecalResourcePath = VfxSeismicCrater,
                AccentR = 0.96f, AccentG = 0.54f, AccentB = 0.18f,
                LeapArcHeightMeters = 0f,
                LeapDurationSeconds = 0f
            },
            new VaelMoraMobSkillDef
            {
                Id = VaelMoraMobSkillId.BrutoPrismaticNova,
                MobKind = VaelMoraMobKind.SlimeBruto,
                SlotIndex = 1,
                NamePt = "Pulso Solar Prismático",
                NameEn = "Prismatic Nova",
                ToastPt = "QUEIMADURA SOLAR!",
                ToastEn = "SOLAR BURN!",
                Shape = VaelMoraSkillTelegraphShape.RingSelf,
                TelegraphSeconds = 1.15f,
                CooldownSeconds = 6.8f,
                MinRangeMeters = 0f,
                MaxRangeMeters = 6.6f,
                RadiusOrWidthMeters = 6.6f,
                ConeHalfAngleDeg = 0f,
                DamageMultiplier = 1.88f,
                StatusEffect = StatusEffectType.Burn,
                StatusDurationSeconds = 4.5f,
                IconResourcePath = IconPrismaticNova,
                VfxDecalResourcePath = VfxSolarNova,
                AccentR = 1.0f, AccentG = 0.78f, AccentB = 0.24f,
                LeapArcHeightMeters = 0f,
                LeapDurationSeconds = 0f
            },

            // ---- GUARDIÃO DE CRISTAL (Guardião Glacial do Bosque)
            new VaelMoraMobSkillDef
            {
                Id = VaelMoraMobSkillId.GuardiaoGlacialCleave,
                MobKind = VaelMoraMobKind.GuardiaoCristalBosque,
                SlotIndex = 0,
                NamePt = "Corte de Garras Glaciais",
                NameEn = "Glacial Claw Cleave",
                ToastPt = "GELO CRISTALINO!",
                ToastEn = "GLACIAL CHILL!",
                Shape = VaelMoraSkillTelegraphShape.Cone,
                TelegraphSeconds = 0.65f,
                CooldownSeconds = 2.6f,
                MinRangeMeters = 0f,
                MaxRangeMeters = 4.9f,
                RadiusOrWidthMeters = 5.1f,
                ConeHalfAngleDeg = 62f,
                DamageMultiplier = 1.42f,
                StatusEffect = StatusEffectType.Slow,
                StatusDurationSeconds = 3.5f,
                IconResourcePath = IconGlacialCleave,
                VfxDecalResourcePath = VfxFrostCleave,
                AccentR = 0.30f, AccentG = 0.88f, AccentB = 1.0f,
                LeapArcHeightMeters = 0f,
                LeapDurationSeconds = 0f
            },
            new VaelMoraMobSkillDef
            {
                Id = VaelMoraMobSkillId.GuardiaoCrystalPrison,
                MobKind = VaelMoraMobKind.GuardiaoCristalBosque,
                SlotIndex = 1,
                NamePt = "Prisão de Cristais Ancestrais",
                NameEn = "Ancestral Crystal Prison",
                ToastPt = "PRESO EM CRISTAL!",
                ToastEn = "CRYSTAL PRISON!",
                Shape = VaelMoraSkillTelegraphShape.RingTarget,
                TelegraphSeconds = 0.98f,
                CooldownSeconds = 7.2f,
                MinRangeMeters = 3.2f,
                MaxRangeMeters = 13.5f,
                RadiusOrWidthMeters = 3.5f,
                ConeHalfAngleDeg = 0f,
                DamageMultiplier = 1.55f,
                StatusEffect = StatusEffectType.Immobilize,
                StatusDurationSeconds = 2.6f,
                IconResourcePath = IconCrystalPrison,
                VfxDecalResourcePath = VfxCrystalRune,
                AccentR = 0.42f, AccentG = 0.72f, AccentB = 1.0f,
                LeapArcHeightMeters = 0f,
                LeapDurationSeconds = 0f
            }
        };

        public static VaelMoraMobSkillDef GetSkill(VaelMoraMobSkillId id)
        {
            for (int i = 0; i < SurfaceSkills.Length; i++)
                if (SurfaceSkills[i].Id == id) return SurfaceSkills[i];
            return null;
        }

        public static VaelMoraMobSkillDef GetSkill(VaelMoraMobKind kind, int slotIndex)
        {
            for (int i = 0; i < SurfaceSkills.Length; i++)
                if (SurfaceSkills[i].MobKind == kind && SurfaceSkills[i].SlotIndex == slotIndex) return SurfaceSkills[i];
            return null;
        }

        public static List<VaelMoraMobSkillDef> GetSkillsForMob(VaelMoraMobKind kind)
        {
            var list = new List<VaelMoraMobSkillDef>(2);
            for (int i = 0; i < SurfaceSkills.Length; i++)
                if (SurfaceSkills[i].MobKind == kind) list.Add(SurfaceSkills[i]);
            return list;
        }

        /// <summary>Detecta o perfil biomecânico AAA a partir do nome do prefab/objeto ou da presença de patas médias aracnídeas.</summary>
        public static VaelMoraMobGaitProfile DetectGaitProfile(string objectName, bool isQuadruped, bool hasMidLegs)
        {
            string n = (objectName ?? "").ToLowerInvariant();
            if (hasMidLegs || n.Contains("aracnideo")) return VaelMoraMobGaitProfile.ArachnidHexapod;
            if (n.Contains("slime_rapido") || n.Contains("slime_acido")) return VaelMoraMobGaitProfile.PredatorGallop;
            if (n.Contains("slime_atirador") || n.Contains("slime_espinho")) return VaelMoraMobGaitProfile.MortarCrawler;
            if (n.Contains("slime_bruto") || n.Contains("slime_divisor")) return VaelMoraMobGaitProfile.ColossusBiped;
            if (n.Contains("guardiao") || n.Contains("fossa")) return VaelMoraMobGaitProfile.KnuckleGuardian;
            return isQuadruped ? VaelMoraMobGaitProfile.PredatorGallop : VaelMoraMobGaitProfile.ColossusBiped;
        }

        public static VaelMoraMobPbrProfile GetAntiPlasticPbrProfile(string idOrName)
        {
            string n = (idOrName ?? "").ToLowerInvariant();
            if (n.Contains("slime_rapido") || n.Contains("slime_acido"))
                return new VaelMoraMobPbrProfile(0.44f, 1.28f, 0.85f, 0.48f, 0.78f, 0.92f);
            if (n.Contains("slime_atirador") || n.Contains("slime_espinho"))
                return new VaelMoraMobPbrProfile(0.46f, 1.25f, 0.85f, 0.36f, 0.86f, 0.56f);
            if (n.Contains("slime_bruto") || n.Contains("slime_divisor"))
                return new VaelMoraMobPbrProfile(0.42f, 1.32f, 0.90f, 0.88f, 0.68f, 0.34f);
            if (n.Contains("guardiao"))
                return new VaelMoraMobPbrProfile(0.50f, 1.25f, 0.85f, 0.42f, 0.58f, 0.72f);
            if (n.Contains("fossa"))
                return new VaelMoraMobPbrProfile(0.50f, 1.22f, 0.85f, 0.38f, 0.62f, 0.58f);
            if (n.Contains("aracnideo"))
                return new VaelMoraMobPbrProfile(0.46f, 1.28f, 0.88f, 0.44f, 0.84f, 0.58f);
            return new VaelMoraMobPbrProfile(0.48f, 1.15f, 0.80f, 0.35f, 0.38f, 0.38f);
        }

        /// <summary>Retorna 0 = trote / patrulha e 1 = galope rotativo de caça para o Slime Rápido.</summary>
        public static float ComputeGallopBlend(float speedMs, float trotThresholdMs = 2.4f, float gallopFullMs = 5.4f)
        {
            if (speedMs <= trotThresholdMs) return 0f;
            if (speedMs >= gallopFullMs || gallopFullMs <= trotThresholdMs) return 1f;
            float t = (speedMs - trotThresholdMs) / (gallopFullMs - trotThresholdMs);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Avança a fase da passada com teto biomecânico de frequência (Hz), evitando o "efeito liquidificador"
        /// nas patas durante investidas ou picos de velocidade.
        /// </summary>
        public static float ComputeClampedPhaseStep(float dt, float speedMs, float strideMeters, float maxCyclesPerSecond = 2.45f)
        {
            if (dt <= 0f || speedMs <= 0.01f) return 0f;
            float safeStride = Math.Max(0.35f, strideMeters);
            // 1 ciclo completo (2*PI) = 2 passadas (2 * stride)
            float cyclesPerSec = speedMs / (safeStride * 2f);
            if (cyclesPerSec > maxCyclesPerSecond) cyclesPerSec = maxCyclesPerSecond;
            return dt * cyclesPerSec * (float)(Math.PI * 2.0);
        }

        /// <summary>Inclinação lateral natural (bank/roll) em curvas proporcionais à taxa de guinada e à velocidade.</summary>
        public static float ComputeTurnBankDegrees(float yawRateDegPerSec, float speedMs, float maxBankDeg = 14f)
        {
            if (speedMs <= 0.25f || Math.Abs(yawRateDegPerSec) < 1f) return 0f;
            float speedFactor = Math.Min(1f, speedMs / 5.5f);
            float raw = -yawRateDegPerSec * 0.085f * speedFactor;
            if (raw > maxBankDeg) return maxBankDeg;
            if (raw < -maxBankDeg) return -maxBankDeg;
            return raw;
        }

        /// <summary>Altura parabólica de salto (0 nas extremidades t=0 e t=1, peakHeight em t=0.5).</summary>
        public static float ComputeParabolicArcHeight(float t01, float peakHeight)
        {
            float t = Math.Max(0f, Math.Min(1f, t01));
            return 4f * t * (1f - t) * Math.Max(0f, peakHeight);
        }

        /// <summary>Inclinação de arremesso no ar: nariz erguido na decolagem (t&lt;0.5) e inclinado ao alvo na queda (t&gt;0.5).</summary>
        public static float ComputeLeapPitchDegrees(float t01, float maxPitchDeg = 24f)
        {
            float t = Math.Max(0f, Math.Min(1f, t01));
            // Derivada da parábola 4t(1-t) -> 4(1 - 2t): +1 na decolagem (-pitch = nariz pra cima), -1 na aterrissagem (+pitch = nariz pra baixo)
            return -(1f - 2f * t) * maxPitchDeg;
        }

        /// <summary>Seleciona o frame de barra de cast (moldura de cristal Vael-Mora vs moldura abissal da Caverna).</summary>
        public static string ResolveCastFrameResource(string skillIconResourcePath, string defaultFrameResource)
        {
            if (!string.IsNullOrEmpty(skillIconResourcePath)
                && skillIconResourcePath.StartsWith(VaelMoraUiFolderPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return VaelMoraCastFrameResource;
            }
            return defaultFrameResource;
        }
    }
}
