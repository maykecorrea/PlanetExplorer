using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// 17 arquétipos visuais de UI-UX exclusivos e criativos para o teatro de estágios de habilidades.
    /// Cada classe/escola projeta uma assinatura visual única em Painter2D + artes dedicadas na tela.
    /// </summary>
    public enum SkillUiUxStyle
    {
        AnuSovereignButterfly = 0,   // Herdeiro de ANU: 3º Olho + Asas da Borboleta Cósmica
        ChronoAstrolabeDial = 1,     // Cronomante / Oráculo: Relógio Astrolábico + Ponteiro de Gravidade
        SolarCathedralHalo = 2,      // Luminar / Paladina Solar: Rosácea de Catedral + Raios Crepusculares
        PlasmaReactorOverload = 3,   // Arcanista / Arconte do Éter: Núcleo de Fusão + Corona Solar
        TectonicSeismograph = 4,     // Terraformador / Vanguarda / Gênese: Sismógrafo Richter + Fissura
        OrbitalBallisticHud = 5,     // Atirador / Lançador / Corsário / Balístico: Retículo Orbital + Cone Mach
        BioAlchemyCentrifuge = 6,    // Bio-Alquimista / Sucateiro: Centrífuga Hexagonal + Ampolas Reativas
        KineticComboSlashCard = 7,   // Cibermonge / Ronin / Valerius / Kieran: Caligrafia de Corte & Chi
        NeonSynthEqualizer = 8,      // Sintetizador / Tecelã / Emissário: Equalizador Harmônico 32 Barras
        VoidSingularityHorizon = 9,  // Cavaleiro do Vazio / Gêmeos: Horizonte de Eventos + Acreção Rubi
        CelestialSummonGrimoire = 10,// Invocador Cósmico: Carta Estelar de Constelações (1→7 nós)
        PhaseGlitchHoloGrid = 11,    // Espectro / Holográfico / Saqueador / Quebradora: Matriz Scanline RGB
        PsionicMindEye = 12,         // Psiônico / Inquisidor: Íris Neural Expansiva + Sinapses Violeta
        DraconicScaleCrest = 13,     // Híbrida Dracônica / Espécies: Brasão Dracônico + Fornalha Elemental
        PrimordialGenesisCrown = 14, // Núcleo Primordial: Coroa dos 7 Cristais da Origem
        WeaponSkillChainPrism = 15,  // 10 Weapon Skills FFXI / Graduação: Prisma de Skillchain & Burst
        MothershipBridgeTelemetry = 16 // Nave-Mãe (7) & Frota Orbital (4): Telemetria Espacial Sagrada
    }

    public enum SkillWeatherMode
    {
        SubtleAmbientShift = 0,
        HeatMirageEmbers = 1,
        IonizedThunderStorm = 2,
        GlacialFrostFlurry = 3,
        TidalRainDownpour = 4,
        BioSporeAcidMist = 5,
        SeismicDustSquall = 6,
        BarometricWindVortex = 7,
        CelestialCrepuscularRays = 8,
        AbyssalSkyEclipse = 9,
        PrismaticAuroraWave = 10,
        ChronoRainFreeze = 11,
        ChronoRainReverseUpward = 12,
        GravityPressureSquall = 13
    }

    public enum SkillGroundMode
    {
        KineticCraterSlash = 0,
        MagmaFissureCracks = 1,
        CryoFrostBloom = 2,
        StormConduitGrid = 3,
        BioAcidMandala = 4,
        VoidAbyssChasm = 5,
        SacredCathedralRose = 6,
        ChronoAstrolabeDial = 7,
        GravitySingularityWell = 8,
        AntiGravityLevitatingDebris = 9,
        GenesisCrystalRoots = 10,
        OrbitalTargetLock = 11,
        HarmonicNeonRings = 12,
        PsionicSynapseWeb = 13,
        ConstellationPortal = 14,
        DraconicElementalRing = 15,
        CyberHoloMatrix = 16,
        AnuButterflySeal = 17
    }

    public enum TemporalDistortionMode
    {
        None = 0,
        MicroTimeDilate = 1,
        GravityLiftZeroG = 2,
        SingularityCollapse = 3,
        ChronoFreezeStasis = 4,
        TimeRewindReverse = 5,
        HasteOverclock = 6,
        DimensionalPhaseRift = 7
    }

    public enum SkillStageRole
    {
        Ignition = 0,
        GroundSeal = 1,
        AtmosphereShift = 2,
        VectorCharge = 3,
        ClimaxRupture = 4,
        AftermathSurge = 5,
        HarmonicEcho = 6
    }

    public sealed class SkillStageCue
    {
        public int StageIndex;           // 1..7
        public float NormalizedStartT;   // 0..1
        public float NormalizedEndT;     // 0..1
        public SkillStageRole Role;
        public string TitlePt;
        public string TitleEn;
        public string StageArtKey;       // "Textures/VFX/SkillStages/<key>"
        public float CameraFovDelta;     // -3.5..+5.0 graus
        public float CameraShake;        // 0..0.55
        public float LightIntensityMul;  // 0.3..3.5
        public float GroundScaleMul;     // 0.35..1.85
    }

    public sealed class SkillEnvironmentCue
    {
        public string LightTintHex = "#78E8FF";
        public string FogTintHex = "#101B2E";
        public float ExposureDelta;      // -0.45..+0.45
        public float SaturationDelta;    // -65..+30
        public float ContrastDelta;      // 0..+28
        public float BloomBoost;         // 0..+1.4
        public string SkyVeilArtKey = "stage_weather_celestial_rays";
        public string LabelPt = "Ressonância Ambiental";
        public string LabelEn = "Ambient Resonance";
    }

    public sealed class SkillWeatherCue
    {
        public SkillWeatherMode Mode = SkillWeatherMode.SubtleAmbientShift;
        public float CloudCoverageDelta; // -0.5..+0.65
        public float CloudDarkness01;    // 0..0.92
        public float RainIntensityDelta; // -0.5..+0.85
        public float WindSurgeMultiplier = 1.0f;
        public float WeatherTimeScale = 1.0f; // 0 = chuva congelada, -1 = chuva sobe ao contrário!
        public string LabelPt = "Brisa Etérea";
        public string LabelEn = "Aether Breeze";
    }

    public sealed class SkillGroundCue
    {
        public SkillGroundMode Mode = SkillGroundMode.KineticCraterSlash;
        public string GroundArtKey = "stage_kinetic_slash_crescent";
        public float RadiusMeters = 3.2f;
        public float PersistenceSeconds = 2.6f;
        public float SpinSpeedRad = 0.45f;
        public int LevitatingDebrisCount;     // pedras/cristais erguidos do chão (0..18)
        public float DebrisLiftHeightMeters;  // altura de levitação antigravitacional
        public int DebrisSlamStageIndex;      // estágio em que os detritos despencam (0 = dissolve no ar)
        public string LabelPt = "Marca Cinética no Solo";
        public string LabelEn = "Kinetic Ground Mark";
    }

    public sealed class TemporalGravityProfile
    {
        public TemporalDistortionMode Mode = TemporalDistortionMode.None;
        public float GravityMultiplier = 1.0f;      // <0 = antigravidade levitando! 0 = Zero-G! >1.5 = esmagamento!
        public float LocalTimeScale = 1.0f;         // -1 = rebobinar, 0.15 = estase, 1.75 = aceleração
        public float RefractionStrength;            // 0..0.12
        public float ChromaticSplit;                // 0..0.036
        public float ClockworkOverlayAlpha;         // 0..1.2
        public float DesaturationInside;            // 0..0.75
        public float CameraTimeDilationScale = 1.0f;
        public float CameraTimeDilationSeconds;
        public string StatusLabelPt = "Gravidade 1.0G · Fluxo Normal";
        public string StatusLabelEn = "Gravity 1.0G · Normal Flow";

        public bool HasTemporalOrGravityEffect => Mode != TemporalDistortionMode.None;
    }

    public sealed class SkillMasterUxProfile
    {
        public string SkillId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public string OwnerLabelPt;
        public SkillUiUxStyle UiUxStyle;
        public string PrimaryHex;
        public string SecondaryHex;
        public string TertiaryHex;
        public float TotalDurationSeconds;
        public SkillStageCue[] Stages;
        public SkillEnvironmentCue Environment;
        public SkillWeatherCue Weather;
        public SkillGroundCue Ground;
        public TemporalGravityProfile TemporalGravity;

        public int StageCount => Stages != null ? Stages.Length : 0;

        public int ResolveStageIndex(float normalizedT)
        {
            if (Stages == null || Stages.Length == 0) return 0;
            float t = Math.Max(0f, Math.Min(0.9999f, normalizedT));
            for (int i = 0; i < Stages.Length; i++)
            {
                if (t >= Stages[i].NormalizedStartT && t < Stages[i].NormalizedEndT)
                    return i;
            }
            return Stages.Length - 1;
        }
    }

    /// <summary>
    /// Catálogo Mestre AAA de UI-UX, Coreografia em 5 a 7 Estágios, Ambiente, Clima, Solo e
    /// Distorção Temporal/Gravitacional para TODAS as habilidades do Planet Discover — zero skills esquecidas!
    /// </summary>
    public static partial class SkillCinematicsAndUxCatalog
    {
        public const string StageArtResourceFolder = "Textures/VFX/SkillStages/";
        public const string HudFrameResourcePath = "Textures/UI/SkillStages/ui_frame_skill_stage_hud";
        public const string HudEmblemRingResourcePath = "Textures/UI/SkillStages/ui_emblem_ring_skill_stage";
        public const string CombatFlowFrameResourcePath = "Textures/UI/SkillStages/ui_frame_combat_flow_hud";

        public static readonly string[] MasterArtKeys =
        {
            "stage_chrono_astrolabe_ring",
            "stage_gravity_lensing_vortex",
            "stage_anu_butterfly_seal",
            "stage_ground_magma_fissure",
            "stage_ground_cryo_bloom",
            "stage_ground_storm_circuit",
            "stage_ground_bio_spore_pool",
            "stage_ground_void_abyss_rift",
            "stage_ground_sacred_cathedral",
            "stage_weather_celestial_rays",
            "stage_kinetic_slash_crescent",
            "stage_orbital_reticle_hud",
            "stage_harmonic_neon_wave",
            "stage_psionic_mind_iris",
            "stage_summon_constellation_gate",
            "stage_draconic_breath_crest",
            "stage_genesis_crystal_roots",
            "stage_cyber_phase_glitch",
            "stage_solar_supernova_corona",
            "stage_legendary_reality_fracture",
            "stage_legendary_cosmic_singularity",
            "stage_legendary_celestial_eclipse",
            "stage_legendary_chrono_shatter",
            "stage_astral_blade_tempest",
            "stage_bio_alchemy_helix",
            "stage_harmonic_astral_choir",
            "stage_titan_orbital_bastion",
            "stage_abyssal_prism_rift",
            "stage_solar_phoenix_wings"
        };

        private static readonly Dictionary<string, SkillMasterUxProfile> _profiles =
            new Dictionary<string, SkillMasterUxProfile>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static IReadOnlyDictionary<string, SkillMasterUxProfile> AllProfiles
        {
            get { EnsureInitialized(); return _profiles; }
        }

        public static int TotalRegisteredProfiles
        {
            get { EnsureInitialized(); return _profiles.Count; }
        }

        public static bool HasExplicitProfile(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            EnsureInitialized();
            return _profiles.ContainsKey(skillId.Trim());
        }

        public static SkillMasterUxProfile GetProfile(string skillId)
        {
            EnsureInitialized();
            if (!string.IsNullOrWhiteSpace(skillId) && _profiles.TryGetValue(skillId.Trim(), out var p))
                return p;
            return _profiles["skill_basic_strike"];
        }

        public static string GetUiUxArchetypeNamePt(SkillUiUxStyle style)
        {
            switch (style)
            {
                case SkillUiUxStyle.AnuSovereignButterfly:   return "Asas do 3º Olho de ANU";
                case SkillUiUxStyle.ChronoAstrolabeDial:     return "Astrolábio Temporal & Gravidade";
                case SkillUiUxStyle.SolarCathedralHalo:      return "Rosácea de Catedral Solar";
                case SkillUiUxStyle.PlasmaReactorOverload:   return "Reator de Fusão Estelar";
                case SkillUiUxStyle.TectonicSeismograph:     return "Sismógrafo Tectônico";
                case SkillUiUxStyle.OrbitalBallisticHud:     return "Retículo Balístico Orbital";
                case SkillUiUxStyle.BioAlchemyCentrifuge:    return "Centrífuga Bio-Alquímica";
                case SkillUiUxStyle.KineticComboSlashCard:   return "Caligrafia de Lâmina & Chi";
                case SkillUiUxStyle.NeonSynthEqualizer:      return "Equalizador Harmônico 32-Bandas";
                case SkillUiUxStyle.VoidSingularityHorizon:  return "Horizonte de Eventos Abissal";
                case SkillUiUxStyle.CelestialSummonGrimoire: return "Carta Estelar de Invocação";
                case SkillUiUxStyle.PhaseGlitchHoloGrid:     return "Matriz Holográfica de Fase";
                case SkillUiUxStyle.PsionicMindEye:          return "Íris Neural Psiônica";
                case SkillUiUxStyle.DraconicScaleCrest:      return "Brasão de Fornalha Dracônica";
                case SkillUiUxStyle.PrimordialGenesisCrown:  return "Coroa dos 7 Cristais";
                case SkillUiUxStyle.WeaponSkillChainPrism:   return "Prisma de Skillchain & Burst";
                default:                                     return "Telemetria Sagrada Orbital";
            }
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            RegisterProtagonistAndSecretAndRelic();
            RegisterChronomancerAndQuantumOracle();
            RegisterCoreJobsGraduationSpeciesAndWeaponSkills();
            RegisterSpaceAndOrbitalAndStormPilotSkills();
            RegisterAllRemainingArcanaClasses();
            RegisterAllLegendaryHeroesAndAliases();
        }

        // ==================== FACTORY HELPERS ====================

        internal static SkillStageCue[] BuildStages(
            (string pt, string en, SkillStageRole role, string art, float fov, float shake, float light, float gScale)[] defs)
        {
            int n = defs.Length;
            var arr = new SkillStageCue[n];
            // Weighted cinematic pacing: ignition quick, climax punchy, aftermath expressive
            float[] weights = n == 7
                ? new[] { 0.11f, 0.13f, 0.14f, 0.14f, 0.18f, 0.16f, 0.14f }
                : n == 6
                    ? new[] { 0.12f, 0.15f, 0.16f, 0.21f, 0.20f, 0.16f }
                    : new[] { 0.15f, 0.18f, 0.24f, 0.23f, 0.20f };
            float cursor = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = weights[i];
                float end = (i == n - 1) ? 1f : cursor + w;
                arr[i] = new SkillStageCue
                {
                    StageIndex = i + 1,
                    NormalizedStartT = cursor,
                    NormalizedEndT = end,
                    Role = defs[i].role,
                    TitlePt = defs[i].pt,
                    TitleEn = defs[i].en,
                    StageArtKey = defs[i].art,
                    CameraFovDelta = defs[i].fov,
                    CameraShake = defs[i].shake,
                    LightIntensityMul = defs[i].light,
                    GroundScaleMul = defs[i].gScale
                };
                cursor = end;
            }
            return arr;
        }

        internal static void Add(SkillMasterUxProfile profile)
        {
            if (profile == null || string.IsNullOrWhiteSpace(profile.SkillId)) return;
            if (profile.Stages == null || profile.Stages.Length < 5)
                throw new InvalidOperationException($"Skill '{profile.SkillId}' must have 5..7 stages.");
            _profiles[profile.SkillId] = profile;
        }

        internal static TemporalGravityProfile NoTemporal() => new TemporalGravityProfile();

        internal static TemporalGravityProfile MakeTemporal(
            TemporalDistortionMode mode,
            float gravityMul,
            float localTimeScale,
            float refraction,
            float chroma,
            float clockAlpha,
            float desat,
            float camDilate,
            float camDilateSec,
            string pt,
            string en)
        {
            return new TemporalGravityProfile
            {
                Mode = mode,
                GravityMultiplier = gravityMul,
                LocalTimeScale = localTimeScale,
                RefractionStrength = refraction,
                ChromaticSplit = chroma,
                ClockworkOverlayAlpha = clockAlpha,
                DesaturationInside = desat,
                CameraTimeDilationScale = camDilate,
                CameraTimeDilationSeconds = camDilateSec,
                StatusLabelPt = pt,
                StatusLabelEn = en
            };
        }

        internal static SkillEnvironmentCue MakeEnv(
            string lightHex, string fogHex, float exp, float sat, float con, float bloom,
            string pt, string en, string skyArt = "stage_weather_celestial_rays")
        {
            return new SkillEnvironmentCue
            {
                LightTintHex = lightHex,
                FogTintHex = fogHex,
                ExposureDelta = exp,
                SaturationDelta = sat,
                ContrastDelta = con,
                BloomBoost = bloom,
                SkyVeilArtKey = skyArt,
                LabelPt = pt,
                LabelEn = en
            };
        }

        internal static SkillWeatherCue MakeWeather(
            SkillWeatherMode mode, float cloudDelta, float dark, float rainDelta, float windMul, float timeScale,
            string pt, string en)
        {
            return new SkillWeatherCue
            {
                Mode = mode,
                CloudCoverageDelta = cloudDelta,
                CloudDarkness01 = dark,
                RainIntensityDelta = rainDelta,
                WindSurgeMultiplier = windMul,
                WeatherTimeScale = timeScale,
                LabelPt = pt,
                LabelEn = en
            };
        }

        internal static SkillGroundCue MakeGround(
            SkillGroundMode mode, string artKey, float radius, float persist, float spin,
            int debrisCount, float debrisLift, int slamStage, string pt, string en)
        {
            return new SkillGroundCue
            {
                Mode = mode,
                GroundArtKey = artKey,
                RadiusMeters = radius,
                PersistenceSeconds = persist,
                SpinSpeedRad = spin,
                LevitatingDebrisCount = debrisCount,
                DebrisLiftHeightMeters = debrisLift,
                DebrisSlamStageIndex = slamStage,
                LabelPt = pt,
                LabelEn = en
            };
        }

        // =========================================================================
        // 1. HERDEIRO DE ANU (8) + ARCONTE DO ÉTER (4) + RAÍZES DA GÊNESE (1)
        // =========================================================================
        private static void RegisterProtagonistAndSecretAndRelic()
        {
            // 1.1 anu_corte_soberano (5 stages)
            Add(new SkillMasterUxProfile
            {
                SkillId = "anu_corte_soberano", DisplayNamePt = "Corte Soberano", DisplayNameEn = "Sovereign Slash",
                OwnerLabelPt = "Herdeiro de ANU", UiUxStyle = SkillUiUxStyle.AnuSovereignButterfly,
                PrimaryHex = "#3CF0FF", SecondaryHex = "#FFD859", TertiaryHex = "#E8FCFF", TotalDurationSeconds = 1.65f,
                Environment = MakeEnv("#8CEFFF", "#102234", 0.08f, 10f, 8f, 0.35f, "Brilho do Éter Real", "Royal Aether Gleam"),
                Weather = MakeWeather(SkillWeatherMode.BarometricWindVortex, -0.05f, 0.0f, 0.0f, 1.45f, 1.0f, "Vento Cortante de ANU", "ANU Shear Gale"),
                Ground = MakeGround(SkillGroundMode.AnuButterflySeal, "stage_kinetic_slash_crescent", 2.6f, 1.8f, 0.9f, 0, 0f, 0, "Rasgo Luminoso no Piso", "Luminous Floor Arc"),
                TemporalGravity = NoTemporal(),
                Stages = BuildStages(new[]
                {
                    ("Despertar da Lâmina Real", "Royal Blade Ignition", SkillStageRole.Ignition, "stage_anu_butterfly_seal", -0.8f, 0.04f, 0.9f, 0.55f),
                    ("Trilha de Filigrana no Solo", "Floor Filigree Track", SkillStageRole.GroundSeal, "stage_kinetic_slash_crescent", -0.4f, 0.05f, 1.1f, 0.85f),
                    ("Corte Diagonal Soberano", "Sovereign Diagonal Cleave", SkillStageRole.ClimaxRupture, "stage_kinetic_slash_crescent", 1.8f, 0.16f, 2.1f, 1.18f),
                    ("Lufada Prismática do Éter", "Prismatic Aether Gust", SkillStageRole.AftermathSurge, "stage_weather_celestial_rays", 0.6f, 0.08f, 1.3f, 1.25f),
                    ("Eco da Coroa Estelar", "Stellar Crown Echo", SkillStageRole.HarmonicEcho, "stage_anu_butterfly_seal", 0f, 0.0f, 0.5f, 1.0f)
                })
            });

            // 1.2 anu_lamina_astral (5 stages)
            Add(new SkillMasterUxProfile
            {
                SkillId = "anu_lamina_astral", DisplayNamePt = "Lâmina do Destino", DisplayNameEn = "Destiny Blade Wave",
                OwnerLabelPt = "Herdeiro de ANU", UiUxStyle = SkillUiUxStyle.AnuSovereignButterfly,
                PrimaryHex = "#24F0FF", SecondaryHex = "#FFE270", TertiaryHex = "#FFFFFF", TotalDurationSeconds = 1.85f,
                Environment = MakeEnv("#6CF2FF", "#12243A", 0.12f, 12f, 10f, 0.50f, "Horizonte Astral", "Astral Horizon"),
                Weather = MakeWeather(SkillWeatherMode.BarometricWindVortex, -0.08f, 0.05f, -0.05f, 1.85f, 1.0f, "Fenda de Vento Estelar", "Stellar Wind Rift"),
                Ground = MakeGround(SkillGroundMode.KineticCraterSlash, "stage_kinetic_slash_crescent", 3.4f, 2.2f, 0.5f, 4, 0.65f, 4, "Sulco de Espada Astral", "Astral Blade Furrow"),
                TemporalGravity = NoTemporal(),
                Stages = BuildStages(new[]
                {
                    ("Tensão na Espada do Destino", "Destiny Blade Tension", SkillStageRole.Ignition, "stage_anu_butterfly_seal", -1.2f, 0.05f, 1.1f, 0.6f),
                    ("Rastro de Éter Condensado", "Condensed Aether Wake", SkillStageRole.VectorCharge, "stage_kinetic_slash_crescent", -0.5f, 0.08f, 1.5f, 0.95f),
                    ("Projeção do Crescente Solar", "Solar Crescent Launch", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 2.4f, 0.22f, 2.6f, 1.32f),
                    ("Estilhaço da Crista Estelar", "Stellar Crest Shatter", SkillStageRole.AftermathSurge, "stage_weather_celestial_rays", 0.9f, 0.10f, 1.5f, 1.40f),
                    ("Cintilação de Poeira Astral", "Astral Dust Shimmer", SkillStageRole.HarmonicEcho, "stage_anu_butterfly_seal", 0f, 0.0f, 0.5f, 1.0f)
                })
            });

            // 1.3 anu_passo_dimensional (6 stages — Dimensional Phase Rift + Micro Time-Dilate!)
            Add(new SkillMasterUxProfile
            {
                SkillId = "anu_passo_dimensional", DisplayNamePt = "Passo Dimensional", DisplayNameEn = "Dimensional Blink",
                OwnerLabelPt = "Herdeiro de ANU", UiUxStyle = SkillUiUxStyle.AnuSovereignButterfly,
                PrimaryHex = "#48F0FF", SecondaryHex = "#B870FF", TertiaryHex = "#FFE270", TotalDurationSeconds = 2.05f,
                Environment = MakeEnv("#92D8FF", "#161032", -0.10f, -18f, 16f, 0.72f, "Dobra do Anel Dimensional", "Dimensional Ring Fold"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainFreeze, 0.05f, 0.18f, 0f, 0.20f, 0.18f, "Pausa Atmosférica da Dobra", "Blink Atmospheric Pause"),
                Ground = MakeGround(SkillGroundMode.AnuButterflySeal, "stage_cyber_phase_glitch", 3.6f, 2.4f, 1.4f, 6, 1.35f, 5, "Portal Duplo no Solo", "Twin Floor Rift"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.DimensionalPhaseRift, -0.35f, 0.35f, 0.068f, 0.022f, 0.68f, 0.26f, 0.48f, 0.16f,
                    "Dobra Dimensional · -0.35G · 0.35× Tempo", "Dimensional Fold · -0.35G · 0.35× Time"),
                Stages = BuildStages(new[]
                {
                    ("Ignição do Anel Dimensional", "Dimensional Ring Activation", SkillStageRole.Ignition, "stage_anu_butterfly_seal", -1.6f, 0.05f, 1.2f, 0.65f),
                    ("Fratura do Espaço-Tempo Local", "Local Spacetime Fracture", SkillStageRole.AtmosphereShift, "stage_gravity_lensing_vortex", -2.2f, 0.10f, 1.6f, 1.0f),
                    ("Suspensão de Fase nas Costas", "Rear Phase Suspension", SkillStageRole.VectorCharge, "stage_cyber_phase_glitch", 0.4f, 0.08f, 1.8f, 1.15f),
                    ("Corte Fulgurante Pós-Dobra", "Post-Blink Flash Cleave", SkillStageRole.ClimaxRupture, "stage_kinetic_slash_crescent", 2.8f, 0.26f, 2.9f, 1.42f),
                    ("Recompressão da Métrica", "Metric Recompression", SkillStageRole.AftermathSurge, "stage_chrono_astrolabe_ring", 0.8f, 0.12f, 1.5f, 1.30f),
                    ("Rastro de Aceleração ANU", "ANU Haste Afterimage", SkillStageRole.HarmonicEcho, "stage_anu_butterfly_seal", 0f, 0.0f, 0.6f, 1.05f)
                })
            });

            // 1.4 anu_terceiro_olho (6 stages)
            Add(new SkillMasterUxProfile
            {
                SkillId = "anu_terceiro_olho", DisplayNamePt = "Despertar do 3º Olho", DisplayNameEn = "Third Eye Awakening",
                OwnerLabelPt = "Herdeiro de ANU", UiUxStyle = SkillUiUxStyle.AnuSovereignButterfly,
                PrimaryHex = "#FFF2B2", SecondaryHex = "#5CF2FF", TertiaryHex = "#B888FF", TotalDurationSeconds = 2.25f,
                Environment = MakeEnv("#FFF0C0", "#182438", 0.22f, 16f, 14f, 0.85f, "Clarividência Cristalina", "Crystalline Clairvoyance"),
                Weather = MakeWeather(SkillWeatherMode.CelestialCrepuscularRays, -0.22f, 0.0f, -0.20f, 0.85f, 0.85f, "Feixes Solares do 3º Olho", "Third Eye God-Rays"),
                Ground = MakeGround(SkillGroundMode.AnuButterflySeal, "stage_anu_butterfly_seal", 4.2f, 3.2f, 0.55f, 8, 1.65f, 0, "Mandala Cristalina de Proteção", "Crystal Protection Mandala"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.MicroTimeDilate, -0.25f, 0.65f, 0.042f, 0.014f, 0.52f, 0.12f, 0.72f, 0.14f,
                    "Percepção Dilatada · -0.25G", "Dilated Perception · -0.25G"),
                Stages = BuildStages(new[]
                {
                    ("Abertura da Íris Cristalina", "Crystal Iris Opening", SkillStageRole.Ignition, "stage_psionic_mind_iris", -1.4f, 0.04f, 1.2f, 0.6f),
                    ("Selo de ANU Sob os Pés", "ANU Seal Underfoot", SkillStageRole.GroundSeal, "stage_anu_butterfly_seal", -0.8f, 0.06f, 1.5f, 0.95f),
                    ("Raios Crepusculares do Céu", "Crepuscular Sky Beams", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 0.6f, 0.08f, 2.0f, 1.2f),
                    ("Cúpula Prismática de Égide", "Prismatic Aegis Dome", SkillStageRole.ClimaxRupture, "stage_ground_sacred_cathedral", 1.8f, 0.14f, 2.5f, 1.45f),
                    ("Sinergia Neural do Portador", "Bearer Neural Synergy", SkillStageRole.AftermathSurge, "stage_psionic_mind_iris", 0.5f, 0.05f, 1.4f, 1.25f),
                    ("Resplendor Perpétuo do Olho", "Perpetual Eye Glow", SkillStageRole.HarmonicEcho, "stage_anu_butterfly_seal", 0f, 0.0f, 0.7f, 1.0f)
                })
            });

            // 1.5 anu_quebra_casulo (6 stages — Anti-Gravity Shell Shatter)
            Add(new SkillMasterUxProfile
            {
                SkillId = "anu_quebra_casulo", DisplayNamePt = "Quebra do Casulo", DisplayNameEn = "Chrysalis Shatter",
                OwnerLabelPt = "Herdeiro de ANU", UiUxStyle = SkillUiUxStyle.AnuSovereignButterfly,
                PrimaryHex = "#FFD858", SecondaryHex = "#48F0FF", TertiaryHex = "#FFFFFF", TotalDurationSeconds = 2.35f,
                Environment = MakeEnv("#FFE088", "#241E18", 0.18f, 14f, 18f, 0.90f, "Erupção do Casulo Real", "Royal Chrysalis Eruption"),
                Weather = MakeWeather(SkillWeatherMode.SeismicDustSquall, 0.12f, 0.15f, -0.15f, 2.35f, 0.75f, "Onda Barométrica de Poeira", "Barometric Dust Blast"),
                Ground = MakeGround(SkillGroundMode.AntiGravityLevitatingDebris, "stage_ground_magma_fissure", 4.8f, 3.2f, 0.35f, 12, 2.15f, 4, "Solo Estilhaçado em Leque", "Shattered Cone Ground"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.GravityLiftZeroG, -0.65f, 0.62f, 0.058f, 0.018f, 0.45f, 0.18f, 0.65f, 0.16f,
                    "Quebra Gravitacional · -0.65G", "Gravity Break · -0.65G"),
                Stages = BuildStages(new[]
                {
                    ("Compressão do Casulo de Luz", "Light Chrysalis Compression", SkillStageRole.Ignition, "stage_anu_butterfly_seal", -1.8f, 0.08f, 1.2f, 0.65f),
                    ("Levitação de Fragmentos do Solo", "Ground Shard Levitation", SkillStageRole.GroundSeal, "stage_gravity_lensing_vortex", -2.4f, 0.14f, 1.6f, 1.0f),
                    ("Tensão Sísmica no Leque Frontal", "Frontal Cone Seismic Tension", SkillStageRole.AtmosphereShift, "stage_ground_magma_fissure", -1.0f, 0.18f, 2.0f, 1.22f),
                    ("Estouro das Asas de Cristal", "Crystal Wing Detonation", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 3.4f, 0.36f, 3.1f, 1.55f),
                    ("Queda dos Estilhaços & Desaceleração", "Shard Crash & Slow Field", SkillStageRole.AftermathSurge, "stage_kinetic_slash_crescent", 1.2f, 0.20f, 1.7f, 1.48f),
                    ("Brisa de Pó Dourado no Solo", "Golden Dust Ground Drift", SkillStageRole.HarmonicEcho, "stage_weather_celestial_rays", 0f, 0.0f, 0.6f, 1.1f)
                })
            });

            // 1.6 anu_ressonancia_cristal (6 stages)
            Add(new SkillMasterUxProfile
            {
                SkillId = "anu_ressonancia_cristal", DisplayNamePt = "Ressonância do Gene Divino", DisplayNameEn = "Divine Gene Resonance",
                OwnerLabelPt = "Herdeiro de ANU", UiUxStyle = SkillUiUxStyle.AnuSovereignButterfly,
                PrimaryHex = "#48FFB8", SecondaryHex = "#FFF2A8", TertiaryHex = "#58E8FF", TotalDurationSeconds = 2.40f,
                Environment = MakeEnv("#A8FFE0", "#102824", 0.24f, 20f, 10f, 0.88f, "Aurora do Gene Divino", "Divine Gene Aurora"),
                Weather = MakeWeather(SkillWeatherMode.CelestialCrepuscularRays, -0.28f, 0.0f, -0.25f, 0.75f, 0.90f, "Chuva de Luz Curativa", "Healing Light Rain"),
                Ground = MakeGround(SkillGroundMode.SacredCathedralRose, "stage_ground_sacred_cathedral", 5.0f, 3.6f, 0.32f, 8, 1.45f, 0, "Jardim de Ressonância Cristalina", "Crystal Resonance Garden"),
                TemporalGravity = NoTemporal(),
                Stages = BuildStages(new[]
                {
                    ("Pulso do Coração de ANU", "Heart of ANU Pulse", SkillStageRole.Ignition, "stage_anu_butterfly_seal", -1.0f, 0.04f, 1.2f, 0.65f),
                    ("Florescer da Rosácea no Solo", "Ground Rose Bloom", SkillStageRole.GroundSeal, "stage_ground_sacred_cathedral", -0.5f, 0.06f, 1.6f, 1.0f),
                    ("Partição das Nuvens em Aurora", "Cloud-Parting Aurora", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 0.8f, 0.06f, 2.2f, 1.28f),
                    ("Onda Regenerativa Esmeralda-Ouro", "Emerald-Gold Renewal Wave", SkillStageRole.ClimaxRupture, "stage_genesis_crystal_roots", 2.0f, 0.14f, 2.8f, 1.52f),
                    ("Ascensão de Cristais Vitais", "Vital Crystal Ascension", SkillStageRole.AftermathSurge, "stage_anu_butterfly_seal", 0.7f, 0.05f, 1.6f, 1.35f),
                    ("Aura Contínua de Regeneração", "Sustained Regen Aura", SkillStageRole.HarmonicEcho, "stage_ground_sacred_cathedral", 0f, 0.0f, 0.7f, 1.05f)
                })
            });

            // 1.7 anu_julgamento_anu (7 stages — Signature Triple Stellar Execution!)
            Add(new SkillMasterUxProfile
            {
                SkillId = "anu_julgamento_anu", DisplayNamePt = "Julgamento de ANU", DisplayNameEn = "Judgement of ANU",
                OwnerLabelPt = "Herdeiro de ANU", UiUxStyle = SkillUiUxStyle.AnuSovereignButterfly,
                PrimaryHex = "#FFF6C4", SecondaryHex = "#24F0FF", TertiaryHex = "#FFD048", TotalDurationSeconds = 2.85f,
                Environment = MakeEnv("#FFE89A", "#14182E", 0.28f, 18f, 22f, 1.15f, "Tribunal Celestial de ANU", "ANU Celestial Tribunal"),
                Weather = MakeWeather(SkillWeatherMode.IonizedThunderStorm, 0.28f, 0.42f, 0.18f, 2.20f, 0.65f, "Tempestade do Veredito", "Verdict Stormfront"),
                Ground = MakeGround(SkillGroundMode.StormConduitGrid, "stage_ground_storm_circuit", 5.2f, 3.8f, 0.75f, 10, 1.90f, 5, "Altar Estelar Eletrizado", "Electrified Star Altar"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 1.45f, 0.55f, 0.062f, 0.020f, 0.55f, 0.22f, 0.52f, 0.18f,
                    "Peso do Veredito · 1.45G · 0.55× Tempo", "Verdict Weight · 1.45G · 0.55× Time"),
                Stages = BuildStages(new[]
                {
                    ("Convocação do Selo Imperial", "Imperial Seal Summons", SkillStageRole.Ignition, "stage_anu_butterfly_seal", -1.6f, 0.08f, 1.3f, 0.65f),
                    ("Circuito Estelar no Chão", "Ground Star Circuit", SkillStageRole.GroundSeal, "stage_ground_storm_circuit", -2.2f, 0.12f, 1.7f, 1.0f),
                    ("Eclipse Rápido & Raios do Zênite", "Brief Eclipse & Zenith Bolts", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.6f, 0.18f, 2.1f, 1.2f),
                    ("1º e 2º Cortes Estelares Cruzados", "Twin Crossed Star Cleaves", SkillStageRole.VectorCharge, "stage_kinetic_slash_crescent", 1.8f, 0.28f, 2.7f, 1.35f),
                    ("3º Golpe: Veredito Supernova", "3rd Strike: Supernova Verdict", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 4.2f, 0.44f, 3.4f, 1.68f),
                    ("Onda de Choque & Paralisia Real", "Shockwave & Royal Stun", SkillStageRole.AftermathSurge, "stage_ground_sacred_cathedral", 1.4f, 0.22f, 1.9f, 1.55f),
                    ("Cinzéis de Luz Descendo ao Solo", "Descending Light Motes", SkillStageRole.HarmonicEcho, "stage_anu_butterfly_seal", 0f, 0.0f, 0.7f, 1.15f)
                })
            });

            // 1.8 anu_espiral_borboleta (7 stages — ULTIMATE: Anti-Gravity + Cosmic Butterfly + Sky Aurora!)
            Add(new SkillMasterUxProfile
            {
                SkillId = "anu_espiral_borboleta", DisplayNamePt = "Espiral da Borboleta Cósmica", DisplayNameEn = "Cosmic Butterfly Spiral",
                OwnerLabelPt = "Herdeiro de ANU · ULTIMATE", UiUxStyle = SkillUiUxStyle.AnuSovereignButterfly,
                PrimaryHex = "#3CF4FF", SecondaryHex = "#FFD84D", TertiaryHex = "#C26BFF", TotalDurationSeconds = 3.45f,
                Environment = MakeEnv("#98F0FF", "#160E2E", 0.34f, 24f, 24f, 1.35f, "Transcendência da Borboleta de ANU", "ANU Butterfly Transcendence"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainReverseUpward, -0.35f, 0.32f, 0.25f, 2.40f, -0.75f, "Chuva Cósmica em Gravidade Invertida", "Inverted-Gravity Cosmic Rain"),
                Ground = MakeGround(SkillGroundMode.AntiGravityLevitatingDebris, "stage_anu_butterfly_seal", 6.8f, 4.8f, 0.95f, 16, 3.20f, 6, "Santuário Antigravitacional da Borboleta", "Anti-Gravity Butterfly Sanctuary"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.GravityLiftZeroG, -1.05f, 0.32f, 0.095f, 0.030f, 0.95f, 0.34f, 0.36f, 0.28f,
                    "GRAVIDADE INVERTIDA -1.05G · DILATAÇÃO 0.32×", "INVERTED GRAVITY -1.05G · DILATION 0.32×"),
                Stages = BuildStages(new[]
                {
                    ("Desdobramento das Asas Cósmicas", "Cosmic Wings Unfurling", SkillStageRole.Ignition, "stage_anu_butterfly_seal", -2.2f, 0.10f, 1.4f, 0.7f),
                    ("Inversão Gravitacional do Solo (-1.05G)", "Ground Gravity Inversion (-1.05G)", SkillStageRole.GroundSeal, "stage_gravity_lensing_vortex", -3.0f, 0.16f, 1.9f, 1.05f),
                    ("Céu em Aurora & Gotas Subindo", "Aurora Sky & Rising Droplets", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.4f, 0.14f, 2.3f, 1.3f),
                    ("Hélice Temporal das Constelações", "Constellation Chrono Helix", SkillStageRole.VectorCharge, "stage_summon_constellation_gate", -1.2f, 0.22f, 2.8f, 1.5f),
                    ("Supernova da Borboleta Soberana", "Sovereign Butterfly Supernova", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 4.8f, 0.50f, 3.5f, 1.85f),
                    ("Colapso Gravitacional dos Fragmentos", "Debris Gravity Slam", SkillStageRole.AftermathSurge, "stage_ground_sacred_cathedral", 1.8f, 0.30f, 2.1f, 1.65f),
                    ("Bênção de Haste & Regeneração Estelar", "Stellar Haste & Regen Echo", SkillStageRole.HarmonicEcho, "stage_anu_butterfly_seal", 0f, 0.0f, 0.9f, 1.25f)
                })
            });

            // ==================== ARCONTE DO ÉTER (4 SECRET COSMIC MAGE SKILLS) ====================

            // 2.1 eter_campo_gravidade (6 stages — Gravity Manipulation Ground Resonance!)
            Add(new SkillMasterUxProfile
            {
                SkillId = "eter_campo_gravidade", DisplayNamePt = "Campo de Ressonância Terrestre", DisplayNameEn = "Terrestrial Gravity Resonance",
                OwnerLabelPt = "Arconte do Éter", UiUxStyle = SkillUiUxStyle.PlasmaReactorOverload,
                PrimaryHex = "#7A42FF", SecondaryHex = "#38F0FF", TertiaryHex = "#FFE066", TotalDurationSeconds = 2.65f,
                Environment = MakeEnv("#9E78FF", "#181034", -0.14f, -12f, 20f, 0.95f, "Distorção Gravitacional Terrestre", "Terrestrial Gravity Warp"),
                Weather = MakeWeather(SkillWeatherMode.GravityPressureSquall, 0.32f, 0.45f, 0.10f, 2.50f, 0.35f, "Pressão Barométrica Extrema", "Extreme Barometric Pressure"),
                Ground = MakeGround(SkillGroundMode.GravitySingularityWell, "stage_gravity_lensing_vortex", 5.8f, 4.4f, 0.85f, 14, 2.60f, 5, "Poço Gravitacional no Solo", "Ground Gravity Well"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.85f, 0.42f, 0.092f, 0.026f, 0.88f, 0.32f, 0.50f, 0.20f,
                    "HIPER-GRAVIDADE 2.85G · LENTE TEMPORAL", "HYPER-GRAVITY 2.85G · TEMPORAL LENS"),
                Stages = BuildStages(new[]
                {
                    ("Ancoragem do Reator de Éter", "Aether Reactor Anchoring", SkillStageRole.Ignition, "stage_gravity_lensing_vortex", -1.8f, 0.10f, 1.4f, 0.7f),
                    ("Levitação Pré-Colapso das Rochas", "Pre-Collapse Rock Levitation", SkillStageRole.GroundSeal, "stage_ground_magma_fissure", -2.6f, 0.16f, 1.8f, 1.05f),
                    ("Curvatura da Luz & Nuvens Baixas", "Light Lensing & Low Clouds", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.0f, 0.14f, 2.2f, 1.3f),
                    ("Inversão para Hiper-Gravidade 2.85G", "Hyper-Gravity 2.85G Crush", SkillStageRole.ClimaxRupture, "stage_gravity_lensing_vortex", 3.6f, 0.40f, 3.1f, 1.65f),
                    ("Impacto Sísmico dos Detritos", "Seismic Debris Slam", SkillStageRole.AftermathSurge, "stage_ground_void_abyss_rift", 1.5f, 0.26f, 1.9f, 1.55f),
                    ("Campo Residual de Desaceleração", "Residual Slow Field", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.8f, 1.2f)
                })
            });

            // 2.2 eter_corrente_astral (6 stages)
            Add(new SkillMasterUxProfile
            {
                SkillId = "eter_corrente_astral", DisplayNamePt = "Corrente Astral", DisplayNameEn = "Astral Chain Lightning",
                OwnerLabelPt = "Arconte do Éter", UiUxStyle = SkillUiUxStyle.PlasmaReactorOverload,
                PrimaryHex = "#38E8FF", SecondaryHex = "#FFFFFF", TertiaryHex = "#7A58FF", TotalDurationSeconds = 2.35f,
                Environment = MakeEnv("#80F0FF", "#0E1C36", 0.22f, 16f, 22f, 1.05f, "Ionização Atmosférica Total", "Total Atmospheric Ionization"),
                Weather = MakeWeather(SkillWeatherMode.IonizedThunderStorm, 0.48f, 0.58f, 0.45f, 2.30f, 1.15f, "Tempestade de Raios Astrais", "Astral Lightning Storm"),
                Ground = MakeGround(SkillGroundMode.StormConduitGrid, "stage_ground_storm_circuit", 4.6f, 3.2f, 1.25f, 4, 0.8f, 4, "Malha Condutora no Chão", "Conductive Floor Grid"),
                TemporalGravity = NoTemporal(),
                Stages = BuildStages(new[]
                {
                    ("Sobrecarga do Conduíte de Plasma", "Plasma Conduit Overcharge", SkillStageRole.Ignition, "stage_ground_storm_circuit", -1.4f, 0.08f, 1.4f, 0.65f),
                    ("Fechamento do Céu em Tempestade", "Stormfront Cloud Surge", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -1.8f, 0.12f, 1.8f, 0.95f),
                    ("Disparo da Lança Voltaica", "Voltaic Lance Release", SkillStageRole.VectorCharge, "stage_ground_storm_circuit", 1.4f, 0.20f, 2.5f, 1.25f),
                    ("Ricochete em Cadeia (5 Alvos)", "5-Target Chain Arc", SkillStageRole.ClimaxRupture, "stage_ground_storm_circuit", 3.0f, 0.34f, 3.2f, 1.55f),
                    ("Faiscamento no Solo Úmido", "Wet Ground Arcing", SkillStageRole.AftermathSurge, "stage_cyber_phase_glitch", 1.0f, 0.16f, 1.7f, 1.40f),
                    ("Dissipação de Ozônio Azul", "Blue Ozone Dissipation", SkillStageRole.HarmonicEcho, "stage_weather_celestial_rays", 0f, 0.0f, 0.6f, 1.05f)
                })
            });

            // 2.3 eter_cadeia_entropia (6 stages — Entropy Time-Decay Chain!)
            Add(new SkillMasterUxProfile
            {
                SkillId = "eter_cadeia_entropia", DisplayNamePt = "Cadeia de Entropia Harmônica", DisplayNameEn = "Harmonic Entropy Chain",
                OwnerLabelPt = "Arconte do Éter", UiUxStyle = SkillUiUxStyle.PlasmaReactorOverload,
                PrimaryHex = "#C248FF", SecondaryHex = "#24F0FF", TertiaryHex = "#FF4298", TotalDurationSeconds = 2.65f,
                Environment = MakeEnv("#CC74FF", "#1A0A2C", -0.18f, -22f, 22f, 1.05f, "Distorção Entrópica do Espaço", "Entropic Space Warp"),
                Weather = MakeWeather(SkillWeatherMode.AbyssalSkyEclipse, 0.35f, 0.55f, 0.0f, 1.90f, 0.45f, "Vento Entrópico Violeta", "Violet Entropy Gale"),
                Ground = MakeGround(SkillGroundMode.VoidAbyssChasm, "stage_ground_void_abyss_rift", 5.2f, 3.6f, -0.95f, 10, 1.85f, 5, "Fenda de Entropia & Presságio", "Entropy & Omen Rift"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.MicroTimeDilate, -0.55f, 0.45f, 0.082f, 0.028f, 0.72f, 0.35f, 0.58f, 0.18f,
                    "Entropia Temporal · -0.55G · Presságio", "Temporal Entropy · -0.55G · Omen"),
                Stages = BuildStages(new[]
                {
                    ("Selo de Presságio & Desordem", "Omen & Disorder Seal", SkillStageRole.Ignition, "stage_gravity_lensing_vortex", -1.6f, 0.08f, 1.4f, 0.7f),
                    ("Rasgo Violeta no Solo", "Violet Ground Tear", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -2.2f, 0.14f, 1.9f, 1.05f),
                    ("Eclipse Atmosférico Parcial", "Partial Atmospheric Eclipse", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -1.4f, 0.14f, 2.1f, 1.25f),
                    ("Salto Entrópico em 6 Alvos", "6-Target Entropy Cascade", SkillStageRole.ClimaxRupture, "stage_harmonic_neon_wave", 3.4f, 0.36f, 3.2f, 1.58f),
                    ("Ruptura de Defesa (-25% DEF/MDEF)", "Defense Fracture Surge", SkillStageRole.AftermathSurge, "stage_ground_void_abyss_rift", 1.2f, 0.18f, 1.8f, 1.45f),
                    ("Eco Entrópico Flutuante", "Floating Entropy Echo", SkillStageRole.HarmonicEcho, "stage_gravity_lensing_vortex", 0f, 0.0f, 0.7f, 1.15f)
                })
            });

            // 2.4 eter_meteoro_dual (7 stages — SUPREME BOSS-KILLER: Eclipse + Dual Light/Dark Meteor + Planetary Shock!)
            Add(new SkillMasterUxProfile
            {
                SkillId = "eter_meteoro_dual", DisplayNamePt = "Meteoro de Luz e Escuridão", DisplayNameEn = "Dual Light & Dark Meteor",
                OwnerLabelPt = "Arconte do Éter · SUPREMA", UiUxStyle = SkillUiUxStyle.PlasmaReactorOverload,
                PrimaryHex = "#FFF4B8", SecondaryHex = "#8C32FF", TertiaryHex = "#FF6E24", TotalDurationSeconds = 3.60f,
                Environment = MakeEnv("#FFCC88", "#12061E", -0.32f, -16f, 28f, 1.40f, "Eclipse Planetário Dual", "Dual Planetary Eclipse"),
                Weather = MakeWeather(SkillWeatherMode.AbyssalSkyEclipse, 0.65f, 0.88f, -0.35f, 3.20f, 0.25f, "Céu Partido em Eclipse & Fogo", "Eclipse & Fire Sky Split"),
                Ground = MakeGround(SkillGroundMode.MagmaFissureCracks, "stage_ground_magma_fissure", 7.5f, 5.5f, 0.40f, 18, 3.40f, 5, "Cratera Dual Luz-Abismo", "Dual Light-Abyss Crater"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.SingularityCollapse, 3.60f, 0.24f, 0.115f, 0.035f, 0.92f, 0.42f, 0.30f, 0.30f,
                    "COLAPSO PLANETÁRIO 3.6G · ECLIPSE TEMPORAL", "PLANETARY COLLAPSE 3.6G · TEMPORAL ECLIPSE"),
                Stages = BuildStages(new[]
                {
                    ("Marcação Orbital no Alvo Único", "Single-Target Orbital Lock", SkillStageRole.Ignition, "stage_orbital_reticle_hud", -2.0f, 0.10f, 1.5f, 0.75f),
                    ("Eclipse Total & Nuvens Partidas", "Total Eclipse & Sky Parting", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -3.2f, 0.18f, 2.0f, 1.1f),
                    ("Levitação Gravitacional de Pedras", "Gravity Boulder Levitation", SkillStageRole.GroundSeal, "stage_gravity_lensing_vortex", -3.4f, 0.22f, 2.4f, 1.35f),
                    ("Queda Sincronizada: Sol & Abismo", "Twin Descent: Sun & Abyss", SkillStageRole.VectorCharge, "stage_ground_void_abyss_rift", -1.2f, 0.30f, 3.0f, 1.55f),
                    ("Colisão Dual: Supernova da Realidade", "Dual Collision: Reality Supernova", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 5.0f, 0.55f, 3.5f, 1.85f),
                    ("Fissura Magmática & Onda Sísmica", "Magma Fissure & Seismic Wave", SkillStageRole.AftermathSurge, "stage_ground_magma_fissure", 2.2f, 0.38f, 2.4f, 1.75f),
                    ("Cinzas Luminosas & Silêncio Pós-Eclipse", "Luminous Ash & Post-Eclipse Calm", SkillStageRole.HarmonicEcho, "stage_summon_constellation_gate", 0f, 0.0f, 0.8f, 1.3f)
                })
            });

            // 3. relic_raizes_genese (6 stages — Destiny Sword Relic!)
            Add(new SkillMasterUxProfile
            {
                SkillId = "relic_raizes_genese", DisplayNamePt = "Raízes da Gênese", DisplayNameEn = "Genesis Roots",
                OwnerLabelPt = "Relíquia · Espada do Destino", UiUxStyle = SkillUiUxStyle.TectonicSeismograph,
                PrimaryHex = "#2EE898", SecondaryHex = "#FFD452", TertiaryHex = "#8CFFE0", TotalDurationSeconds = 2.65f,
                Environment = MakeEnv("#6EFFB8", "#0E281C", 0.14f, 20f, 18f, 0.92f, "Despertar Bio-Sísmico da Gênese", "Genesis Bio-Seismic Awakening"),
                Weather = MakeWeather(SkillWeatherMode.SeismicDustSquall, 0.18f, 0.20f, 0.05f, 2.15f, 1.0f, "Tremor de Solo & Esporos Esmeralda", "Ground Tremor & Emerald Spores"),
                Ground = MakeGround(SkillGroundMode.GenesisCrystalRoots, "stage_genesis_crystal_roots", 5.8f, 4.4f, 0.15f, 14, 1.75f, 4, "Raízes Cristalinas Rasgando o Solo", "Crystalline Roots Tearing Earth"),
                TemporalGravity = NoTemporal(),
                Stages = BuildStages(new[]
                {
                    ("Cravada da Relíquia no Solo", "Relic Ground Plant", SkillStageRole.Ignition, "stage_genesis_crystal_roots", -1.6f, 0.12f, 1.3f, 0.65f),
                    ("Propagação Sísmica em Leque", "Seismic Cone Propagation", SkillStageRole.GroundSeal, "stage_genesis_crystal_roots", -2.2f, 0.20f, 1.8f, 1.05f),
                    ("Erupção de Esporos & Poeira Dourada", "Spore & Golden Dust Plume", SkillStageRole.AtmosphereShift, "stage_ground_bio_spore_pool", -0.8f, 0.16f, 2.1f, 1.28f),
                    ("Eclosão das Raízes Cristalinas", "Crystal Root Eruption", SkillStageRole.ClimaxRupture, "stage_genesis_crystal_roots", 3.4f, 0.38f, 3.1f, 1.62f),
                    ("Aprisionamento Sísmico (Imobilizar)", "Seismic Bind Snare", SkillStageRole.AftermathSurge, "stage_ground_sacred_cathedral", 1.2f, 0.18f, 1.7f, 1.48f),
                    ("Veios Esmeralda Pulsando no Chão", "Pulsing Emerald Ground Veins", SkillStageRole.HarmonicEcho, "stage_genesis_crystal_roots", 0f, 0.0f, 0.7f, 1.18f)
                })
            });
        }

        // =========================================================================
        // 2. MAGIAS DE TEMPO & GRAVIDADE — CRONOMANTE ESTELAR (6) + ORÁCULO QUÂNTICO (7)
        //    (TODAS com Distorção Temporal + Gravidade Manipulada + Clima Congelado/Invertido!)
        // =========================================================================
        private static void RegisterChronomancerAndQuantumOracle()
        {
            // ----- CRONOMANTE ESTELAR (6 + 4 legacy aliases) -----
            Add(new SkillMasterUxProfile
            {
                SkillId = "cro_haste", DisplayNamePt = "Aceleração Temporal", DisplayNameEn = "Temporal Haste",
                OwnerLabelPt = "Cronomante Estelar", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#FFD84D", SecondaryHex = "#3CF0FF", TertiaryHex = "#FFF8CC", TotalDurationSeconds = 2.35f,
                Environment = MakeEnv("#FFE88A", "#162038", 0.20f, 18f, 16f, 0.85f, "Aceleração da Métrica Solar", "Solar Metric Overclock"),
                Weather = MakeWeather(SkillWeatherMode.BarometricWindVortex, -0.15f, 0.0f, 0.0f, 2.80f, 1.85f, "Vento Acelerado 1.85×", "1.85× Accelerated Wind"),
                Ground = MakeGround(SkillGroundMode.ChronoAstrolabeDial, "stage_chrono_astrolabe_ring", 4.4f, 3.2f, 2.40f, 8, 1.20f, 0, "Engrenagens Astrolábicas Aceleradas", "Overclocked Astrolabe Gears"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.HasteOverclock, 0.72f, 1.75f, 0.056f, 0.018f, 0.92f, 0.08f, 1.0f, 0f,
                    "TEMPO ACELERADO 1.75× · 0.72G LEVE", "TIME OVERCLOCK 1.75× · 0.72G LIGHT"),
                Stages = BuildStages(new[]
                {
                    ("Destravamento do Astrolábio", "Astrolabe Unlatch", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.2f, 0.05f, 1.3f, 0.65f),
                    ("Engrenagens Girando no Solo", "Floor Gears Spinning Up", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -0.6f, 0.08f, 1.7f, 1.0f),
                    ("Aceleração das Nuvens e Vento", "Cloud & Wind Acceleration", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 1.2f, 0.08f, 2.0f, 1.22f),
                    ("Pulso de Alívio Gravitacional (0.72G)", "0.72G Gravity Relief Pulse", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 2.8f, 0.16f, 2.7f, 1.48f),
                    ("Linhas de Velocidade Douradas", "Golden Speed Streamlines", SkillStageRole.AftermathSurge, "stage_chrono_astrolabe_ring", 1.0f, 0.06f, 1.5f, 1.30f),
                    ("Cadência Temporal Sincronizada", "Synced Temporal Cadence", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.7f, 1.05f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "cro_slow", DisplayNamePt = "Dilatação Negativa", DisplayNameEn = "Negative Time Dilation",
                OwnerLabelPt = "Cronomante Estelar", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#6252FF", SecondaryHex = "#6EEBFF", TertiaryHex = "#B8A6FF", TotalDurationSeconds = 2.55f,
                Environment = MakeEnv("#8C98FF", "#10122A", -0.18f, -34f, 18f, 0.78f, "Frenagem da Relatividade", "Relativity Brake"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainFreeze, 0.22f, 0.34f, 0.05f, 0.15f, 0.16f, "Chuva Quase Parada (0.16×)", "Near-Frozen Rain (0.16×)"),
                Ground = MakeGround(SkillGroundMode.ChronoAstrolabeDial, "stage_chrono_astrolabe_ring", 4.8f, 3.8f, -0.35f, 10, 1.35f, 0, "Relógio de Chumbo & Gravidade Densa", "Heavy Clock & Dense Gravity"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 1.95f, 0.28f, 0.082f, 0.024f, 0.95f, 0.42f, 0.52f, 0.22f,
                    "DILATAÇÃO 0.28× · GRAVIDADE 1.95G", "DILATION 0.28× · GRAVITY 1.95G"),
                Stages = BuildStages(new[]
                {
                    ("Selo do Ponteiro Invertido", "Reverse Hand Seal", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.5f, 0.06f, 1.2f, 0.65f),
                    ("Desaceleração da Chuva & Ar", "Rain & Air Slowdown", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.2f, 0.08f, 1.5f, 0.95f),
                    ("Abertura do Relógio Índigo no Solo", "Indigo Clock Floor Unfold", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -1.6f, 0.10f, 1.8f, 1.2f),
                    ("Compressão Gravitacional 1.95G", "1.95G Gravity Compression", SkillStageRole.ClimaxRupture, "stage_gravity_lensing_vortex", 2.2f, 0.24f, 2.5f, 1.50f),
                    ("Ondas de Viscosidade Temporal", "Temporal Viscosity Ripples", SkillStageRole.AftermathSurge, "stage_chrono_astrolabe_ring", 0.6f, 0.10f, 1.3f, 1.35f),
                    ("Ecos Congelados no Perímetro", "Frozen Perimeter Echoes", SkillStageRole.HarmonicEcho, "stage_gravity_lensing_vortex", 0f, 0.0f, 0.6f, 1.1f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "cro_float", DisplayNamePt = "Campo Antigravidade", DisplayNameEn = "Anti-Gravity Field",
                OwnerLabelPt = "Cronomante Estelar", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#3CF4FF", SecondaryHex = "#E4FAFF", TertiaryHex = "#9278FF", TotalDurationSeconds = 2.65f,
                Environment = MakeEnv("#8CF8FF", "#0E2232", 0.16f, 10f, 14f, 0.92f, "Bolha de Gravidade Zero-G", "Zero-G Gravity Bubble"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainReverseUpward, -0.10f, 0.12f, 0.15f, 0.35f, -0.55f, "Gotas & Poeira Flutuando Para Cima", "Upward Floating Rain & Dust"),
                Ground = MakeGround(SkillGroundMode.AntiGravityLevitatingDebris, "stage_gravity_lensing_vortex", 5.0f, 4.2f, 0.55f, 16, 2.85f, 0, "Pedras em Órbita Zero-G", "Zero-G Orbiting Stones"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.GravityLiftZeroG, -0.92f, 0.55f, 0.088f, 0.025f, 0.85f, 0.22f, 0.68f, 0.18f,
                    "ANTIGRAVIDADE -0.92G · LEVITAÇÃO ZERO-G", "ANTI-GRAVITY -0.92G · ZERO-G LIFT"),
                Stages = BuildStages(new[]
                {
                    ("Inversão do Vetor Gravitacional", "Gravity Vector Inversion", SkillStageRole.Ignition, "stage_gravity_lensing_vortex", -1.4f, 0.05f, 1.3f, 0.65f),
                    ("Desprendimento de Pedras do Solo", "Ground Debris Lift-Off", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -2.0f, 0.08f, 1.7f, 1.05f),
                    ("Ascensão Invertida da Atmosfera", "Inverted Atmosphere Drift", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -0.8f, 0.06f, 2.0f, 1.3f),
                    ("Estabilização da Cúpula Zero-G", "Zero-G Dome Stabilization", SkillStageRole.ClimaxRupture, "stage_gravity_lensing_vortex", 2.4f, 0.16f, 2.7f, 1.55f),
                    ("Órbita Suspensa de Cristais", "Suspended Crystal Orbit", SkillStageRole.AftermathSurge, "stage_chrono_astrolabe_ring", 0.8f, 0.05f, 1.5f, 1.40f),
                    ("Flutuação Harmônica Permanente", "Harmonic Levitation Echo", SkillStageRole.HarmonicEcho, "stage_gravity_lensing_vortex", 0f, 0.0f, 0.7f, 1.15f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "cro_reflect", DisplayNamePt = "Espelho de Fase", DisplayNameEn = "Phase Mirror",
                OwnerLabelPt = "Cronomante Estelar", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#88F4FF", SecondaryHex = "#FFE47A", TertiaryHex = "#C298FF", TotalDurationSeconds = 2.45f,
                Environment = MakeEnv("#B8F4FF", "#122036", 0.16f, 8f, 18f, 0.88f, "Refração Especular do Tempo", "Specular Time Refraction"),
                Weather = MakeWeather(SkillWeatherMode.PrismaticAuroraWave, -0.05f, 0.10f, 0f, 0.65f, 0.50f, "Prisma Atmosférico Refletor", "Reflective Atmospheric Prism"),
                Ground = MakeGround(SkillGroundMode.ChronoAstrolabeDial, "stage_cyber_phase_glitch", 4.2f, 3.4f, 1.10f, 8, 1.60f, 0, "Tri-Prisma de Fase no Solo", "Ground Phase Tri-Prism"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.DimensionalPhaseRift, -0.20f, 0.65f, 0.078f, 0.032f, 0.76f, 0.18f, 0.78f, 0.12f,
                    "ESPELHO DE FASE · REFRAÇÃO CROMÁTICA", "PHASE MIRROR · CHROMATIC LENS"),
                Stages = BuildStages(new[]
                {
                    ("Calibração dos 3 Prismas", "Tri-Prism Calibration", SkillStageRole.Ignition, "stage_cyber_phase_glitch", -1.2f, 0.05f, 1.2f, 0.65f),
                    ("Anel Refrativo no Solo", "Refractive Floor Ring", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -0.8f, 0.07f, 1.6f, 1.0f),
                    ("Decomposição Espectral do Ar", "Atmospheric Spectral Split", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 0.5f, 0.08f, 1.9f, 1.25f),
                    ("Fechamento do Espelho Temporal", "Temporal Mirror Lock", SkillStageRole.ClimaxRupture, "stage_gravity_lensing_vortex", 2.2f, 0.16f, 2.7f, 1.48f),
                    ("Rebote Prismático em 360°", "360° Prismatic Rebound", SkillStageRole.AftermathSurge, "stage_cyber_phase_glitch", 0.6f, 0.06f, 1.5f, 1.32f),
                    ("Película Especular Ativa", "Active Specular Sheen", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.7f, 1.05f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "cro_gravity", DisplayNamePt = "Poço Gravitacional", DisplayNameEn = "Singularity Gravity Well",
                OwnerLabelPt = "Cronomante Estelar", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#7A2BFF", SecondaryHex = "#38F0FF", TertiaryHex = "#1A0836", TotalDurationSeconds = 2.95f,
                Environment = MakeEnv("#8848FF", "#0C051C", -0.30f, -32f, 26f, 1.15f, "Singularidade Gravitacional", "Gravitational Singularity"),
                Weather = MakeWeather(SkillWeatherMode.GravityPressureSquall, 0.48f, 0.72f, 0.20f, 3.10f, 0.22f, "Sucção Climática para o Núcleo", "Core Climate Suction"),
                Ground = MakeGround(SkillGroundMode.GravitySingularityWell, "stage_gravity_lensing_vortex", 6.2f, 4.6f, 1.60f, 18, 3.10f, 5, "Horizonte de Eventos no Solo", "Ground Event Horizon"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.SingularityCollapse, 3.80f, 0.22f, 0.120f, 0.036f, 1.05f, 0.48f, 0.34f, 0.26f,
                    "SINGULARIDADE 3.8G · LENTE DE EINSTEIN", "SINGULARITY 3.8G · EINSTEIN LENS"),
                Stages = BuildStages(new[]
                {
                    ("Abertura do Micro-Horizonte", "Micro-Horizon Ignition", SkillStageRole.Ignition, "stage_gravity_lensing_vortex", -2.0f, 0.10f, 1.4f, 0.7f),
                    ("Arrancamento Gravitacional do Solo", "Ground Debris Tear-Up", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -2.8f, 0.18f, 1.9f, 1.05f),
                    ("Curvatura Relativística das Nuvens", "Relativistic Cloud Bending", SkillStageRole.AtmosphereShift, "stage_chrono_astrolabe_ring", -3.4f, 0.20f, 2.2f, 1.3f),
                    ("Espiral de Acreção & Lenteamento", "Accretion Spiral & Lensing", SkillStageRole.VectorCharge, "stage_gravity_lensing_vortex", -1.4f, 0.26f, 2.8f, 1.5f),
                    ("Implosão 3.8G: Esmagamento Cósmico", "3.8G Implosion: Cosmic Crush", SkillStageRole.ClimaxRupture, "stage_gravity_lensing_vortex", 4.4f, 0.48f, 3.4f, 1.78f),
                    ("Queda Súbita dos Detritos Orbitais", "Orbital Debris Crash", SkillStageRole.AftermathSurge, "stage_ground_magma_fissure", 1.8f, 0.30f, 2.0f, 1.62f),
                    ("Anel de Fótons em Dissipação", "Fading Photon Ring", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.8f, 1.2f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "cro_meteor", DisplayNamePt = "Chuva de Meteoros", DisplayNameEn = "Chrono Meteor Shower",
                OwnerLabelPt = "Cronomante Estelar · ULTIMATE", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#FF7A28", SecondaryHex = "#8C3BFF", TertiaryHex = "#FFE066", TotalDurationSeconds = 3.50f,
                Environment = MakeEnv("#FF9848", "#180A22", -0.26f, 12f, 26f, 1.32f, "Céu Rasgado por Fendas Astrais", "Astral-Rift Sky"),
                Weather = MakeWeather(SkillWeatherMode.AbyssalSkyEclipse, 0.55f, 0.78f, -0.30f, 3.10f, 0.35f, "Tempestade Térmica de Meteoros", "Thermal Meteor Squall"),
                Ground = MakeGround(SkillGroundMode.MagmaFissureCracks, "stage_ground_magma_fissure", 7.2f, 5.2f, 0.35f, 18, 2.90f, 5, "Campo de Crateras Incandescentes", "Incandescent Crater Field"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.95f, 0.38f, 0.105f, 0.032f, 0.85f, 0.30f, 0.40f, 0.24f,
                    "ATRAÇÃO ORBITAL 2.95G · FENDAS NO CÉU", "ORBITAL PULL 2.95G · SKY RIFTS"),
                Stages = BuildStages(new[]
                {
                    ("Alinhamento do Astrolábio Orbital", "Orbital Astrolabe Alignment", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -2.0f, 0.10f, 1.5f, 0.75f),
                    ("Marcação de 5 Zonas de Impacto", "5-Zone Ground Impact Lock", SkillStageRole.GroundSeal, "stage_orbital_reticle_hud", -2.6f, 0.16f, 1.9f, 1.1f),
                    ("Abertura dos Portais Gravitacionais no Céu", "Sky Gravity Portals Open", SkillStageRole.AtmosphereShift, "stage_gravity_lensing_vortex", -3.0f, 0.20f, 2.3f, 1.35f),
                    ("Queda Diagonal dos 5 Meteoros", "5-Meteor Diagonal Barrage", SkillStageRole.VectorCharge, "stage_solar_supernova_corona", 1.8f, 0.36f, 3.0f, 1.55f),
                    ("Detonação Sísmica em Cascata", "Cascading Seismic Detonation", SkillStageRole.ClimaxRupture, "stage_ground_magma_fissure", 4.6f, 0.52f, 3.5f, 1.85f),
                    ("Onda de Choque Termobárica", "Thermobaric Shockwave", SkillStageRole.AftermathSurge, "stage_solar_supernova_corona", 2.0f, 0.32f, 2.2f, 1.65f),
                    ("Brasas Flutuantes em Gravidade Residual", "Floating Embers in Residual Gravity", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.8f, 1.25f)
                })
            });

            // ----- ORÁCULO QUÂNTICO (7 EXCLUSIVE TIME-MAGIC MASTERPIECES) -----
            Add(new SkillMasterUxProfile
            {
                SkillId = "ora_chrono_dart", DisplayNamePt = "Lança do Segundo Partido", DisplayNameEn = "Split-Second Chrono Dart",
                OwnerLabelPt = "Oráculo Quântico", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#FFD859", SecondaryHex = "#24F2E8", TertiaryHex = "#FFFFFF", TotalDurationSeconds = 2.25f,
                Environment = MakeEnv("#A8F8FF", "#101E2E", 0.08f, -20f, 18f, 0.85f, "Fissura de Milissegundo", "Millisecond Fracture"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainFreeze, 0.12f, 0.22f, 0f, 0.15f, 0.15f, "Suspensão Instantânea do Clima", "Instant Weather Freeze"),
                Ground = MakeGround(SkillGroundMode.ChronoAstrolabeDial, "stage_chrono_astrolabe_ring", 4.0f, 3.0f, 1.25f, 8, 1.40f, 4, "Ponteiro Cravado no Alvo", "Target-Pinned Clock Hand"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.MicroTimeDilate, -0.35f, 0.30f, 0.075f, 0.024f, 0.90f, 0.32f, 0.45f, 0.18f,
                    "TEMPO FRATURADO 0.30× · ESCALA SLOW→STOP", "FRACTURED TIME 0.30× · SLOW→STOP"),
                Stages = BuildStages(new[]
                {
                    ("Cristalização do Ponteiro Dourado", "Golden Hand Crystallization", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.4f, 0.06f, 1.3f, 0.65f),
                    ("Congelamento das Gotas ao Redor", "Surrounding Droplet Freeze", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.0f, 0.08f, 1.6f, 0.95f),
                    ("Disparo do Dardo de Segundo Partido", "Split-Second Dart Launch", SkillStageRole.VectorCharge, "stage_orbital_reticle_hud", 1.2f, 0.16f, 2.2f, 1.2f),
                    ("Perfuração do Fluxo Temporal", "Temporal Flow Piercing", SkillStageRole.ClimaxRupture, "stage_chrono_astrolabe_ring", 2.8f, 0.28f, 2.9f, 1.48f),
                    ("Estilhaços de Vidro Temporal", "Temporal Glass Shards", SkillStageRole.AftermathSurge, "stage_gravity_lensing_vortex", 0.8f, 0.12f, 1.5f, 1.32f),
                    ("Trava de Desaceleração Residual", "Residual Slow Lock", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.6f, 1.08f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "ora_echo_cast", DisplayNamePt = "Pulso do Futuro Próximo", DisplayNameEn = "Near-Future Echo Pulse",
                OwnerLabelPt = "Oráculo Quântico", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#3CF2FF", SecondaryHex = "#FFE270", TertiaryHex = "#B078FF", TotalDurationSeconds = 2.45f,
                Environment = MakeEnv("#88F0FF", "#121A34", 0.14f, -12f, 18f, 0.92f, "Sobreposição de 2 Linhas Temporais", "Dual Timeline Overlap"),
                Weather = MakeWeather(SkillWeatherMode.PrismaticAuroraWave, 0.08f, 0.18f, 0f, 1.35f, 0.45f, "Eco Atmosférico Duplicado", "Duplicated Atmospheric Echo"),
                Ground = MakeGround(SkillGroundMode.ChronoAstrolabeDial, "stage_chrono_astrolabe_ring", 4.5f, 3.4f, 1.65f, 8, 1.55f, 5, "Astrolábio Gêmeo Defasado", "Phase-Shifted Twin Astrolabe"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.DimensionalPhaseRift, -0.45f, 0.50f, 0.080f, 0.030f, 0.86f, 0.24f, 0.60f, 0.16f,
                    "ECO DO FUTURO (+50%) · -0.45G DEFASADO", "FUTURE ECHO (+50%) · -0.45G PHASE"),
                Stages = BuildStages(new[]
                {
                    ("Bifurcação da Linha Temporal", "Timeline Bifurcation", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.4f, 0.06f, 1.3f, 0.65f),
                    ("Selo Duplo Defasado no Chão", "Twin Offset Ground Seal", SkillStageRole.GroundSeal, "stage_cyber_phase_glitch", -1.8f, 0.10f, 1.7f, 1.0f),
                    ("1º Impacto: Presente Quântico", "1st Impact: Quantum Present", SkillStageRole.VectorCharge, "stage_kinetic_slash_crescent", 2.0f, 0.24f, 2.5f, 1.28f),
                    ("Distorção de Ressonância (+0.35s)", "Resonance Warp (+0.35s)", SkillStageRole.AtmosphereShift, "stage_gravity_lensing_vortex", -1.2f, 0.14f, 2.2f, 1.40f),
                    ("2º Impacto: Eco do Futuro (+50%)", "2nd Impact: Future Echo (+50%)", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 3.4f, 0.34f, 3.2f, 1.62f),
                    ("Reconvergência das Linhas", "Timeline Reconvergence", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.7f, 1.15f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "ora_time_dilation", DisplayNamePt = "Erosão de Segundos", DisplayNameEn = "Seconds Erosion",
                OwnerLabelPt = "Oráculo Quântico", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#5E72FF", SecondaryHex = "#38F4E0", TertiaryHex = "#FFD859", TotalDurationSeconds = 2.75f,
                Environment = MakeEnv("#78B8FF", "#0E142C", -0.22f, -45f, 20f, 0.90f, "Domo de Erosão Temporal", "Time Erosion Dome"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainFreeze, 0.28f, 0.42f, 0.10f, 0.08f, 0.08f, "Chuva Quase Imóvel no Ar (0.08×)", "Suspended Mid-Air Rain (0.08×)"),
                Ground = MakeGround(SkillGroundMode.AntiGravityLevitatingDebris, "stage_chrono_astrolabe_ring", 5.5f, 4.2f, -0.45f, 14, 2.10f, 0, "Cúpula de Areia & Relógio Erodido", "Eroded Clock & Sand Dome"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.ChronoFreezeStasis, 0.15f, 0.20f, 0.095f, 0.028f, 1.05f, 0.50f, 0.40f, 0.24f,
                    "EROSÃO 0.20× · GRAVIDADE 0.15G SUSPENSA", "EROSION 0.20× · 0.15G SUSPENDED"),
                Stages = BuildStages(new[]
                {
                    ("Ruptura da Ampulheta em Cruz", "Cross Hourglass Rupture", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.6f, 0.08f, 1.3f, 0.7f),
                    ("Levitação Lenta da Poeira do Chão", "Slow Ground Dust Lift", SkillStageRole.GroundSeal, "stage_gravity_lensing_vortex", -2.4f, 0.10f, 1.7f, 1.05f),
                    ("Paralisação das Gotas de Chuva", "Raindrop Mid-Air Suspension", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.0f, 0.08f, 2.0f, 1.3f),
                    ("Onda de Erosão (-40 CT em Área)", "Area Erosion Wave (-40 CT)", SkillStageRole.ClimaxRupture, "stage_chrono_astrolabe_ring", 2.8f, 0.28f, 2.9f, 1.58f),
                    ("Cromaticidade Sépia-Ciano Expandida", "Sepia-Cyan Chromatic Field", SkillStageRole.AftermathSurge, "stage_gravity_lensing_vortex", 0.9f, 0.12f, 1.6f, 1.42f),
                    ("Assentamento Lento do Fluxo", "Slow Flow Recovery", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.7f, 1.15f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "ora_stasis_prison", DisplayNamePt = "Prisão de Estase Absoluta", DisplayNameEn = "Absolute Stasis Prison",
                OwnerLabelPt = "Oráculo Quântico", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#6CEEFF", SecondaryHex = "#FFE270", TertiaryHex = "#FFFFFF", TotalDurationSeconds = 2.85f,
                Environment = MakeEnv("#A8F4FF", "#0A1A28", -0.24f, -58f, 24f, 0.98f, "Silêncio do Zero Temporal", "Zero-Time Silence"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainFreeze, 0.25f, 0.38f, 0.05f, 0.0f, 0.0f, "CLIMA CONGELADO (0.00×)", "WEATHER FROZEN (0.00×)"),
                Ground = MakeGround(SkillGroundMode.CryoFrostBloom, "stage_ground_cryo_bloom", 4.8f, 4.4f, 0.0f, 12, 2.25f, 0, "Jaula Hexagonal de Vidro Temporal", "Hexagonal Time-Glass Cage"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.ChronoFreezeStasis, 0.0f, 0.08f, 0.105f, 0.032f, 1.15f, 0.62f, 0.26f, 0.28f,
                    "ESTASE ABSOLUTA 0.00G · TEMPO PARADO", "ABSOLUTE STASIS 0.00G · TIME FROZEN"),
                Stages = BuildStages(new[]
                {
                    ("Trava Quântica no Eixo do Alvo", "Quantum Axis Lock", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.8f, 0.06f, 1.4f, 0.65f),
                    ("Cristalização do Solo em Hexágono", "Hexagonal Floor Crystallization", SkillStageRole.GroundSeal, "stage_ground_cryo_bloom", -2.6f, 0.10f, 1.8f, 1.0f),
                    ("Parada Total do Vento e Chuva (0.00×)", "Total Wind & Rain Stop (0.00×)", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -3.0f, 0.08f, 2.1f, 1.25f),
                    ("Suspensão Zero-G dos Detritos", "Zero-G Debris Suspension", SkillStageRole.VectorCharge, "stage_gravity_lensing_vortex", -1.5f, 0.14f, 2.5f, 1.40f),
                    ("Fechamento da Prisão de Estase", "Stasis Prison Seal", SkillStageRole.ClimaxRupture, "stage_chrono_astrolabe_ring", 3.0f, 0.30f, 3.1f, 1.60f),
                    ("Cúpula Congelada de Silêncio", "Frozen Silence Dome", SkillStageRole.HarmonicEcho, "stage_ground_cryo_bloom", 0f, 0.0f, 0.8f, 1.22f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "ora_accelerate_pulse", DisplayNamePt = "Salto de Relógio", DisplayNameEn = "Clock Leap Pulse",
                OwnerLabelPt = "Oráculo Quântico", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#FFE45C", SecondaryHex = "#3CF2FF", TertiaryHex = "#FFFFFF", TotalDurationSeconds = 2.45f,
                Environment = MakeEnv("#FFF099", "#182234", 0.26f, 22f, 18f, 1.00f, "Salto Relativístico de Relógio", "Relativistic Clock Leap"),
                Weather = MakeWeather(SkillWeatherMode.BarometricWindVortex, -0.22f, 0.0f, -0.15f, 3.00f, 2.00f, "Avanço Climático 2.0×", "2.0× Weather Fast-Forward"),
                Ground = MakeGround(SkillGroundMode.ChronoAstrolabeDial, "stage_chrono_astrolabe_ring", 4.8f, 3.4f, 3.20f, 10, 1.65f, 0, "Engrenagens Solares em Overdrive", "Solar Overdrive Gears"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.HasteOverclock, 0.60f, 1.85f, 0.068f, 0.022f, 1.00f, 0.05f, 1.0f, 0f,
                    "SALTO DE RELÓGIO 1.85× · RESET DE CD", "CLOCK LEAP 1.85× · CD RESET"),
                Stages = BuildStages(new[]
                {
                    ("Sobrecarga dos Ponteiros Solares", "Solar Hands Overcharge", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.4f, 0.06f, 1.4f, 0.65f),
                    ("Giro Hiper-Rápido do Astrolábio", "Hyper-Spin Ground Astrolabe", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -0.8f, 0.10f, 1.9f, 1.05f),
                    ("Avanço Rápido das Nuvens (2.0×)", "Cloud Fast-Forward (2.0×)", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 1.4f, 0.10f, 2.3f, 1.3f),
                    ("Salto Quântico (+65% CT & Reset CD)", "Quantum Leap (+65% CT & CD Reset)", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 3.4f, 0.24f, 3.2f, 1.58f),
                    ("Rastro de Pós-Imagens Douradas", "Golden Afterimage Wake", SkillStageRole.AftermathSurge, "stage_anu_butterfly_seal", 1.0f, 0.08f, 1.7f, 1.38f),
                    ("Pulso de Velocidade Relativística", "Relativistic Speed Pulse", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.7f, 1.1f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "ora_rollback", DisplayNamePt = "Rollback Quântico", DisplayNameEn = "Quantum Rollback",
                OwnerLabelPt = "Oráculo Quântico", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#FFD966", SecondaryHex = "#2AF5D2", TertiaryHex = "#FFFFFF", TotalDurationSeconds = 2.95f,
                Environment = MakeEnv("#B8FFF0", "#0C2228", -0.15f, -48f, 22f, 1.05f, "Rebobinamento do Laço Temporal", "Temporal Loop Rewind"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainReverseUpward, -0.15f, 0.28f, 0.22f, -2.40f, -1.00f, "CHUVA REBOBINANDO PARA O CÉU (-1.0×)", "RAIN REWINDING SKYWARD (-1.0×)"),
                Ground = MakeGround(SkillGroundMode.AntiGravityLevitatingDebris, "stage_chrono_astrolabe_ring", 5.6f, 4.4f, -2.85f, 16, 2.75f, 0, "Espiral Anti-Horária & Solo Restaurado", "Counter-Clockwise Spiral & Restored Ground"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.TimeRewindReverse, -0.88f, -1.00f, 0.108f, 0.034f, 1.18f, 0.52f, 0.42f, 0.26f,
                    "TEMPO REVERSO -1.0× · GRAVIDADE -0.88G", "REVERSE TIME -1.0× · GRAVITY -0.88G"),
                Stages = BuildStages(new[]
                {
                    ("Âncora do Laço Passado", "Past Loop Anchor", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.8f, 0.06f, 1.3f, 0.7f),
                    ("Inversão dos Ponteiros (-1.0×)", "Counter-Clockwise Reversal (-1.0×)", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -2.6f, 0.12f, 1.8f, 1.05f),
                    ("Chuva & Poeira Subindo ao Contrário", "Reverse-Rising Rain & Dust", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.2f, 0.10f, 2.2f, 1.32f),
                    ("Dupla Hélice de Rebobinamento", "Rewind Double Helix", SkillStageRole.VectorCharge, "stage_gravity_lensing_vortex", -1.0f, 0.18f, 2.7f, 1.50f),
                    ("Restauração de Estado Quântico", "Quantum State Restoration", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 3.6f, 0.28f, 3.2f, 1.68f),
                    ("Selo de Proteção Anti-Paradoxo", "Anti-Paradox Seal", SkillStageRole.AftermathSurge, "stage_anu_butterfly_seal", 1.2f, 0.12f, 1.7f, 1.42f),
                    ("Retorno Suave ao Presente", "Smooth Present Resync", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.7f, 1.12f)
                })
            });

            Add(new SkillMasterUxProfile
            {
                SkillId = "ora_temporal_collapse", DisplayNamePt = "Colapso da Ampulheta", DisplayNameEn = "Hourglass Temporal Collapse",
                OwnerLabelPt = "Oráculo Quântico · ULTIMATE", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#FFD859", SecondaryHex = "#8E38FF", TertiaryHex = "#24F5FF", TotalDurationSeconds = 3.55f,
                Environment = MakeEnv("#D6A8FF", "#0E0624", -0.34f, -52f, 28f, 1.38f, "Colapso Total do Espaço-Tempo", "Total Spacetime Collapse"),
                Weather = MakeWeather(SkillWeatherMode.ChronoRainReverseUpward, 0.52f, 0.80f, 0.30f, 0.0f, -0.85f, "Eclipse Temporal · Chuva Suspensa & Reversa", "Temporal Eclipse · Suspended/Reversed Rain"),
                Ground = MakeGround(SkillGroundMode.GravitySingularityWell, "stage_chrono_astrolabe_ring", 7.4f, 5.4f, -1.90f, 18, 3.60f, 6, "Ampulheta Colossal & Poço Quântico", "Colossal Hourglass & Quantum Well"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.SingularityCollapse, -1.12f, 0.16f, 0.125f, 0.038f, 1.25f, 0.58f, 0.22f, 0.34f,
                    "COLAPSO TEMPORAL · -1.12G → +3.5G · 0.16×", "TEMPORAL COLLAPSE · -1.12G → +3.5G · 0.16×"),
                Stages = BuildStages(new[]
                {
                    ("Invocação da Ampulheta Colossal", "Colossal Hourglass Summon", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -2.2f, 0.10f, 1.5f, 0.75f),
                    ("Estilhaçamento do Céu em Eclipse", "Sky Eclipse Fracture", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -3.4f, 0.16f, 2.0f, 1.1f),
                    ("Levitação Zero-G de Toda a Arena (-1.12G)", "Arena Zero-G Lift (-1.12G)", SkillStageRole.GroundSeal, "stage_gravity_lensing_vortex", -3.6f, 0.20f, 2.5f, 1.38f),
                    ("Congelamento Absoluto das Gotas (0.16×)", "Absolute Droplet Freeze (0.16×)", SkillStageRole.VectorCharge, "stage_ground_cryo_bloom", -2.0f, 0.24f, 2.9f, 1.56f),
                    ("IMPLOSÃO DA AMPULHETA: NOVA QUÂNTICA", "HOURGLASS IMPLOSION: QUANTUM NOVA", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 5.0f, 0.55f, 3.5f, 1.88f),
                    ("Queda Hiper-Gravitacional + Estase (+8s)", "Hyper-Gravity Crash + Stasis (+8s)", SkillStageRole.AftermathSurge, "stage_ground_void_abyss_rift", 2.2f, 0.36f, 2.2f, 1.72f),
                    ("Reconstrução das Engrenagens do Tempo", "Time-Gear Reconstruction", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.9f, 1.28f)
                })
            });
        }

        // =========================================================================
        // 3. CORE JOBS (11) + GRADUATION (3) + SPECIES (5) + 10 FFXI WEAPON SKILLS
        // =========================================================================
        private static void RegisterCoreJobsGraduationSpeciesAndWeaponSkills()
        {
            // Core Job Basics & Actives
            AddCustom5("skill_basic_strike", "Golpe Tático", "Tactical Strike", "Básico", SkillUiUxStyle.KineticComboSlashCard,
                "#52E8FF", "#EBF6FF", "#FFD866", "stage_kinetic_slash_crescent", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "Corte Preciso", "Trilha no Chão", "Impacto Cinético", "Faíscas Direcionais", "Retorno à Guarda");

            AddCustom5("skill_first_aid", "Bio-Cura", "Bio-Heal", "Colonizador", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#38F2A8", "#E8FFF8", "#FFD859", "stage_ground_bio_spore_pool", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.BioAcidMandala,
                "Síntese de Bio-Soro", "Anel Vital no Solo", "Névoa Celular Esmeralda", "Pulso Restaurador", "Brilho Vital Residual");

            AddCustom6("skill_revive_spark", "Pulso de Reanimação", "Revive Spark Pulse", "Colonizador", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#FFE259", "#3CF2FF", "#FFFFFF", "stage_ground_storm_circuit", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.StormConduitGrid,
                "Carga Bio-Elétrica", "Circuito Vital no Solo", "Partição de Luz Celeste", "Descarga de Reanimação", "Ascensão do Núcleo", "Estabilização Cardíaca");

            AddCustom5("skill_shield_bash", "Impacto de Escudo", "Shield Bash", "Vanguarda", SkillUiUxStyle.TectonicSeismograph,
                "#FFD04B", "#DCE8FF", "#FF8C38", "stage_ground_magma_fissure", "stage_kinetic_slash_crescent",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.KineticCraterSlash,
                "Postura de Bastião", "Firmeza Sísmica", "Choque Frontal de Escudo", "Onda de Concussão", "Poeira da Impactação");

            AddCustom5("skill_aegis_guard", "Barreira Aegis", "Aegis Barrier", "Vanguarda", SkillUiUxStyle.SolarCathedralHalo,
                "#52D6FF", "#FFF2B8", "#FFD04B", "stage_ground_sacred_cathedral", "stage_cyber_phase_glitch",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Selo de Égide", "Base Blindada no Piso", "Domo Cristalino Ciano-Ouro", "Travamento Defensivo", "Película Aegis Ativa");

            AddCustom6("skill_flare_burst", "Explosão Solar", "Solar Flare Burst", "Bio-Mago", SkillUiUxStyle.PlasmaReactorOverload,
                "#FF6A1A", "#FFE055", "#FFFFFF", "stage_solar_supernova_corona", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Ignição do Núcleo Solar", "Fissura Térmica no Solo", "Evaporação Atmosférica", "Detonação em Cruz Solar", "Chuva de Brasas Vivas", "Solo Incandescente");

            AddCustom6("skill_volt_chain", "Descarga Cósmica", "Cosmic Volt Chain", "Bio-Mago", SkillUiUxStyle.PlasmaReactorOverload,
                "#38E8FF", "#FFFFFF", "#7A58FF", "stage_ground_storm_circuit", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Acúmulo de Carga Iônica", "Grade Elétrica no Piso", "Nuvens Trovejantes Acima", "Descarga em Diamante", "Arcos Secundários", "Estática Residual");

            AddCustom5("skill_sniper_shot", "Tiro Orbital", "Orbital Sniper Shot", "Star Ranger", SkillUiUxStyle.OrbitalBallisticHud,
                "#1AF0FF", "#FFE066", "#FFFFFF", "stage_orbital_reticle_hud", "stage_orbital_reticle_hud",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Travamento Telemetrico", "Alinhamento do Retículo", "Disparo Supersônico", "Perfuração de Alta Precisão", "Eco Balístico");

            // skill_haste_pulse — TIME ACCELERATION!
            Add(new SkillMasterUxProfile
            {
                SkillId = "skill_haste_pulse", DisplayNamePt = "Pulso de Aceleração", DisplayNameEn = "Haste Pulse",
                OwnerLabelPt = "Engenheiro", UiUxStyle = SkillUiUxStyle.ChronoAstrolabeDial,
                PrimaryHex = "#FFE259", SecondaryHex = "#64F0FF", TertiaryHex = "#FFFFFF", TotalDurationSeconds = 2.25f,
                Environment = MakeEnv("#FFF0A0", "#162436", 0.16f, 14f, 14f, 0.78f, "Pulso de Aceleração Quântica", "Quantum Overclock Pulse"),
                Weather = MakeWeather(SkillWeatherMode.BarometricWindVortex, -0.12f, 0f, 0f, 2.40f, 1.70f, "Vento Acelerado 1.7×", "1.7× Wind Surge"),
                Ground = MakeGround(SkillGroundMode.ChronoAstrolabeDial, "stage_chrono_astrolabe_ring", 4.2f, 3.0f, 2.20f, 6, 1.10f, 0, "Anéis de Aceleração no Solo", "Ground Haste Rings"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.HasteOverclock, 0.78f, 1.65f, 0.050f, 0.016f, 0.80f, 0.06f, 1.0f, 0f,
                    "ACELERAÇÃO 1.65× · 0.78G", "OVERCLOCK 1.65× · 0.78G"),
                Stages = BuildStages(new[]
                {
                    ("Ignição do Condensador Temporal", "Chrono Capacitor Ignition", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.0f, 0.04f, 1.2f, 0.65f),
                    ("Engrenagens de Velocidade no Piso", "Ground Speed Gears", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -0.5f, 0.06f, 1.6f, 1.0f),
                    ("Rajada Atmosférica Acelerada", "Accelerated Air Gust", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 1.0f, 0.08f, 2.0f, 1.25f),
                    ("Pulso de Haste & Leveza", "Haste & Lightness Burst", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 2.4f, 0.16f, 2.6f, 1.48f),
                    ("Ritmo Temporal Elevado", "Elevated Tempo Echo", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.0f, 0.6f, 1.05f)
                })
            });

            AddCustom6("skill_holy_nova", "Nova Estelar", "Star Holy Nova", "Paladino Estelar", SkillUiUxStyle.SolarCathedralHalo,
                "#FFF6C4", "#48D8FF", "#FFD859", "stage_ground_sacred_cathedral", "stage_solar_supernova_corona",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Invocação da Rosácea Solar", "Selo Sagrado em Cruz", "Raios Crepusculares do Zênite", "Detonação da Nova Estelar", "Escudo Luminoso de Proteção", "Poeira Divina no Solo");

            // skill_meteor_drop — VOID GRAVITY METEOR!
            Add(new SkillMasterUxProfile
            {
                SkillId = "skill_meteor_drop", DisplayNamePt = "Meteoro do Vazio", DisplayNameEn = "Void Meteor Drop",
                OwnerLabelPt = "Cronomante do Vazio", UiUxStyle = SkillUiUxStyle.VoidSingularityHorizon,
                PrimaryHex = "#A347FF", SecondaryHex = "#FF7A29", TertiaryHex = "#38E8FF", TotalDurationSeconds = 3.15f,
                Environment = MakeEnv("#B868FF", "#140822", -0.26f, -20f, 24f, 1.22f, "Fenda de Meteoro do Vazio", "Void Meteor Rift"),
                Weather = MakeWeather(SkillWeatherMode.AbyssalSkyEclipse, 0.50f, 0.72f, -0.20f, 2.80f, 0.35f, "Eclipse & Vento Gravitacional", "Eclipse & Gravity Gale"),
                Ground = MakeGround(SkillGroundMode.GravitySingularityWell, "stage_ground_magma_fissure", 6.4f, 4.8f, 0.65f, 16, 2.80f, 5, "Cratera Gravitacional em Diamante", "Diamond Gravity Crater"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.90f, 0.35f, 0.098f, 0.030f, 0.85f, 0.36f, 0.42f, 0.22f,
                    "ATRAÇÃO DO VAZIO 2.9G · 0.35× TEMPO", "VOID PULL 2.9G · 0.35× TIME"),
                Stages = BuildStages(new[]
                {
                    ("Fenda Violeta no Zênite", "Zenith Violet Rift", SkillStageRole.Ignition, "stage_gravity_lensing_vortex", -1.8f, 0.08f, 1.4f, 0.7f),
                    ("Alvo Gravado em Diamante no Solo", "Diamond Ground Target Seal", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -2.4f, 0.14f, 1.8f, 1.05f),
                    ("Levitação Pré-Impacto de Detritos", "Pre-Impact Debris Lift", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.8f, 0.18f, 2.2f, 1.3f),
                    ("Mergulho Incandescente do Meteoro", "Incandescent Meteor Plunge", SkillStageRole.VectorCharge, "stage_solar_supernova_corona", 1.2f, 0.28f, 2.9f, 1.5f),
                    ("Colisão do Vazio: Cratera Magmática", "Void Collision: Magma Crater", SkillStageRole.ClimaxRupture, "stage_ground_magma_fissure", 4.4f, 0.48f, 3.4f, 1.80f),
                    ("Onda de Choque & Atordoamento", "Shockwave & Stun Pulse", SkillStageRole.AftermathSurge, "stage_gravity_lensing_vortex", 1.6f, 0.24f, 1.9f, 1.58f),
                    ("Fumaça Cósmica & Cinzas Orbitais", "Cosmic Smoke & Orbital Ash", SkillStageRole.HarmonicEcho, "stage_ground_void_abyss_rift", 0f, 0.0f, 0.7f, 1.2f)
                })
            });

            // Graduation (3)
            AddCustom5("skill_grad_tier1", "[★ T1] Golpe Diplomado", "Graduated Precision Strike", "Academia T1", SkillUiUxStyle.WeaponSkillChainPrism,
                "#64F0FF", "#FFE066", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_orbital_reticle_hud",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "Postura Acadêmica", "Vetor de Precisão", "Estocada Diplomada", "Impulso de Haste", "Selo da Academia");
            AddCustom6("skill_grad_tier2", "[★★ T2] Ruptura Tática", "Tactical Rupture", "Academia T2", SkillUiUxStyle.WeaponSkillChainPrism,
                "#FF7824", "#FFE266", "#FFFFFF", "stage_ground_magma_fissure", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Selo Tático T2", "Fissura em Cruz", "Onda Térmica Ascendente", "Ruptura Incandescente", "Combustão Residual", "Brasas da Forja");
            AddCustom7("skill_grad_tier3", "[★★★ T3] Julgamento Estelar", "Stellar Judgement T3", "Academia T3", SkillUiUxStyle.WeaponSkillChainPrism,
                "#FFF6C4", "#38D6FF", "#FFD84D", "stage_summon_constellation_gate", "stage_solar_supernova_corona",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Convocação dos 3 Selos", "Carta Estelar no Solo", "Partição dos Céus", "Convergência Orbital", "Julgamento Supernova", "Onda de Atordoamento", "Aurora Triunfal");

            // Species Learnable (5)
            AddCustom5("skill_species_acid_gel", "[Espécie] Gel Ácido Simbiótico", "Symbiotic Acid Gel", "Espécie · Slime", SkillUiUxStyle.DraconicScaleCrest,
                "#72FF38", "#24C868", "#B84CFF", "stage_ground_bio_spore_pool", "stage_ground_bio_spore_pool",
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala,
                "Pressurização Simbiótica", "Arremesso Viscoso", "Estouro Corrosivo", "Poça Ácida Borbulhante", "Vapor Tóxico");
            AddCustom5("skill_species_prism_shard", "[Espécie] Estilhaço Prismático", "Prismatic Shard", "Espécie · Cristal", SkillUiUxStyle.DraconicScaleCrest,
                "#5CEBFF", "#D688FF", "#FFFFFF", "stage_ground_cryo_bloom", "stage_cyber_phase_glitch",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CryoFrostBloom,
                "Ressonância Cristalina", "Refração em Cruz", "Chuva de Estilhaços", "Explosão Prismática", "Fragmentos Reluzentes");
            AddCustom6("skill_species_magma_eruption", "[Espécie] Erupção Magmática", "Magma Eruption", "Espécie · Magma", SkillUiUxStyle.DraconicScaleCrest,
                "#FF5414", "#FFD038", "#FF9C42", "stage_ground_magma_fissure", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Pressão Vulcânica Subterrânea", "Rachadura Magmática em Diamante", "Onda de Calor & Cinzas", "Erupção de Lava Incandescente", "Chuva de Piroclastos", "Crosta Fumegante");
            AddCustom6("skill_species_tidal_surge", "[Espécie] Maré Abissal", "Abyssal Tidal Surge", "Espécie · Maré", SkillUiUxStyle.DraconicScaleCrest,
                "#18B8E8", "#7CEBFF", "#E6FFFF", "stage_ground_cryo_bloom", "stage_weather_celestial_rays",
                SkillWeatherMode.TidalRainDownpour, SkillGroundMode.CryoFrostBloom,
                "Recuo da Maré", "Espuma Abissal no Solo", "Aguaceiro Torrencial", "Onda Turquesa Devastadora", "Ressaca Desaceleradora", "Maresia Cintilante");
            AddCustom6("skill_species_void_rift", "[Espécie] Fenda do Vazio", "Void Rift Strike", "Espécie · Vazio", SkillUiUxStyle.DraconicScaleCrest,
                "#9438FF", "#38E8FF", "#FF3668", "stage_ground_void_abyss_rift", "stage_ground_storm_circuit",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Zumbido do Vazio", "Rasgo Abissal no Chão", "Escurecimento Súbito", "Relâmpago Dimensional", "Estilhaço de Antimatéria", "Selo da Fenda");

            // 10 FFXI Weapon Skills (All 8 original + ws_victory_smite + ws_torcleaver!)
            AddCustom6("ws_savage_blade", "Lâmina Selvagem (Savage Blade)", "Savage Blade", "Weapon Skill · Fragmentation", SkillUiUxStyle.WeaponSkillChainPrism,
                "#FFD84D", "#FF6828", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.KineticCraterSlash,
                "Acúmulo de TP (1000+)", "Fenda Cinética no Solo", "1º Corte Ascendente", "2º Golpe: Fragmentação Solar", "Janela de Skillchain Aberta", "Eco de Lâmina Quente");

            AddCustom6("ws_requiescat", "Réquiem Astral (Requiescat)", "Requiescat", "Weapon Skill · Gravitation", SkillUiUxStyle.WeaponSkillChainPrism,
                "#B88CFF", "#48E8FF", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_gravity_lensing_vortex",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.GravitySingularityWell,
                "Selo de Réquiem (MND)", "Anel Gravitacional no Piso", "Série de 5 Cortes Astrais", "Colapso de Gravitação", "Abertura de Skillchain", "Pétalas de Luz Astral");

            AddCustom6("ws_solar_cleave", "Corte Solar (Burning Blade)", "Burning Blade", "Weapon Skill · Liquefaction", SkillUiUxStyle.WeaponSkillChainPrism,
                "#FF6A1A", "#FFE055", "#FFFFFF", "stage_solar_supernova_corona", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Ignição da Espada Solar", "Solo Incandescente", "Onda de Calor Liquefeito", "Corte Flamejante em Arco", "Abertura Liquefaction", "Chamas Residuais");

            Add(new SkillMasterUxProfile
            {
                SkillId = "ws_void_torcleaver", DisplayNamePt = "Fenda do Vazio (Torcleaver)", DisplayNameEn = "Void Torcleaver",
                OwnerLabelPt = "Weapon Skill · Light/Distortion", UiUxStyle = SkillUiUxStyle.WeaponSkillChainPrism,
                PrimaryHex = "#9238FF", SecondaryHex = "#38F2FF", TertiaryHex = "#FFD859", TotalDurationSeconds = 2.75f,
                Environment = MakeEnv("#9E78FF", "#100824", -0.22f, -24f, 24f, 1.12f, "Distorção de Fenda Abissal", "Abyssal Rift Distortion"),
                Weather = MakeWeather(SkillWeatherMode.AbyssalSkyEclipse, 0.35f, 0.52f, 0f, 2.30f, 0.45f, "Vento de Distorção Abissal", "Abyssal Distortion Wind"),
                Ground = MakeGround(SkillGroundMode.VoidAbyssChasm, "stage_ground_void_abyss_rift", 5.6f, 4.0f, 0.55f, 14, 2.20f, 4, "Fenda do Vazio no Solo", "Ground Void Chasm"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.45f, 0.45f, 0.088f, 0.026f, 0.72f, 0.30f, 0.48f, 0.20f,
                    "DISTORÇÃO DE TORCLEAVER · 2.45G", "TORCLEAVER DISTORTION · 2.45G"),
                Stages = BuildStages(new[]
                {
                    ("Condensação de TP no Machado", "Axe TP Condensation", SkillStageRole.Ignition, "stage_gravity_lensing_vortex", -1.6f, 0.08f, 1.4f, 0.7f),
                    ("Abertura da Fenda Sob o Alvo", "Target Void Rift Open", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -2.4f, 0.14f, 1.9f, 1.05f),
                    ("Eclipse de Distorção Gravitacional", "Gravity Distortion Eclipse", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.2f, 0.16f, 2.2f, 1.3f),
                    ("Golpe Vertical: Rasgo da Realidade", "Vertical Reality Tear", SkillStageRole.ClimaxRupture, "stage_kinetic_slash_crescent", 4.0f, 0.44f, 3.3f, 1.68f),
                    ("Skillchain Light + Distortion", "Light + Distortion Skillchain", SkillStageRole.AftermathSurge, "stage_solar_supernova_corona", 1.5f, 0.24f, 2.0f, 1.50f),
                    ("Estilhaços do Vazio Assentando", "Settling Void Shards", SkillStageRole.HarmonicEcho, "stage_ground_void_abyss_rift", 0f, 0.0f, 0.7f, 1.15f)
                })
            });

            AddCustom6("ws_photon_apex", "Disparo Ápice (Apex Arrow)", "Apex Arrow", "Weapon Skill · Fragmentation", SkillUiUxStyle.OrbitalBallisticHud,
                "#3CF4FF", "#FFE866", "#FFFFFF", "stage_orbital_reticle_hud", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Tensão Máxima do Arco", "Retículo de Fótons", "Anel de Vento Supersônico", "Flecha Ápice Perfurante", "Eco de Fragmentação", "Rastro Luminoso");

            AddCustom6("ws_leaden_salute", "Saudação de Chumbo (Leaden Salute)", "Leaden Salute", "Weapon Skill · Gravitation", SkillUiUxStyle.OrbitalBallisticHud,
                "#7E38FF", "#FFD84D", "#FF3E58", "stage_orbital_reticle_hud", "stage_gravity_lensing_vortex",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.GravitySingularityWell,
                "Carga de Antimatéria no Cano", "Selo Gravitacional no Alvo", "Escurecimento de Pólvora Sombria", "Disparo de Saudação Abissal", "Implosão Gravitation", "Fumaça Violeta-Ouro");

            Add(new SkillMasterUxProfile
            {
                SkillId = "ws_cataclysm", DisplayNamePt = "Cataclismo Etéreo (Cataclysm)", DisplayNameEn = "Aether Cataclysm",
                OwnerLabelPt = "Weapon Skill · Compression", UiUxStyle = SkillUiUxStyle.VoidSingularityHorizon,
                PrimaryHex = "#8A2BFF", SecondaryHex = "#FF4888", TertiaryHex = "#38E8FF", TotalDurationSeconds = 2.80f,
                Environment = MakeEnv("#A858FF", "#120624", -0.25f, -26f, 24f, 1.16f, "Compressão Cataclísmica", "Cataclysmic Compression"),
                Weather = MakeWeather(SkillWeatherMode.GravityPressureSquall, 0.42f, 0.62f, 0.12f, 2.70f, 0.38f, "Vórtice de Compressão Abissal", "Abyssal Compression Vortex"),
                Ground = MakeGround(SkillGroundMode.GravitySingularityWell, "stage_gravity_lensing_vortex", 6.0f, 4.2f, 1.45f, 14, 2.50f, 5, "Círculo de Cataclismo Etéreo", "Aether Cataclysm Circle"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.SingularityCollapse, 3.10f, 0.38f, 0.095f, 0.030f, 0.85f, 0.36f, 0.45f, 0.22f,
                    "COMPRESSÃO 3.1G · CATACLISMO", "COMPRESSION 3.1G · CATACLYSM"),
                Stages = BuildStages(new[]
                {
                    ("Canalização do Cajado Abissal", "Abyssal Staff Channel", SkillStageRole.Ignition, "stage_gravity_lensing_vortex", -1.8f, 0.08f, 1.4f, 0.7f),
                    ("Levitação de Rochas em Espiral", "Spiral Rock Levitation", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -2.6f, 0.14f, 1.9f, 1.05f),
                    ("Nuvens Puxadas para o Vórtice", "Clouds Drawn Into Vortex", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.2f, 0.16f, 2.2f, 1.3f),
                    ("Explosão de Cataclismo Etéreo", "Aether Cataclysm Burst", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 4.2f, 0.44f, 3.3f, 1.68f),
                    ("Skillchain Compression + Reverberation", "Compression + Reverb Chain", SkillStageRole.AftermathSurge, "stage_gravity_lensing_vortex", 1.5f, 0.24f, 1.9f, 1.50f),
                    ("Ressonância Sombria Residual", "Residual Dark Resonance", SkillStageRole.HarmonicEcho, "stage_ground_void_abyss_rift", 0f, 0.0f, 0.7f, 1.15f)
                })
            });

            AddCustom6("ws_blade_shun", "Lâmina Relâmpago (Hybrid)", "Blade Shun Hybrid", "Weapon Skill · Fusion", SkillUiUxStyle.WeaponSkillChainPrism,
                "#38E8FF", "#FFE45C", "#FFFFFF", "stage_ground_storm_circuit", "stage_kinetic_slash_crescent",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Sincronia Voltaica Dupla", "Circuito Elétrico no Solo", "Rajada Híbrida (3 Hits)", "Fusão de Relâmpago & Aço", "Janela de Skillchain Fusion", "Faíscas Ciano-Ouro");

            AddCustom6("ws_victory_smite", "Punho da Vitória (Victory Smite)", "Victory Smite", "Weapon Skill · Light", SkillUiUxStyle.KineticComboSlashCard,
                "#FFE259", "#38FFB8", "#FFFFFF", "stage_solar_supernova_corona", "stage_kinetic_slash_crescent",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.KineticCraterSlash,
                "Concentração de Chi Dourado", "Cratera de Impulso", "Rajada Quádrupla de Punhos", "Impacto Crítico da Vitória", "Skillchain Light + Fragmentation", "Aura Solar Ascendente");

            AddCustom6("ws_torcleaver", "Fenda Torcleaver", "Torcleaver", "Weapon Skill · Light/Distortion", SkillUiUxStyle.WeaponSkillChainPrism,
                "#7E38FF", "#52E8FF", "#FFD859", "stage_ground_void_abyss_rift", "stage_gravity_lensing_vortex",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Sobrecarga da Lâmina Pesada", "Fissura Abissal Sob o Alvo", "Compressão do Ar", "Corte Torcleaver Vertical", "Skillchain Light + Distortion", "Brilho Violeta Residual");
        }

        // =========================================================================
        // 4. SPACE FLIGHT (7) + ORBITAL FLEET (4) + ARENA STORM PILOT (4)
        // =========================================================================
        private static void RegisterSpaceAndOrbitalAndStormPilotSkills()
        {
            // Arena 360° Storm Pilot Synergy Kit (4)
            AddCustom5("storm_fractal_arc", "Arco Fractal", "Fractal Arc", "Piloto da Tempestade", SkillUiUxStyle.PlasmaReactorOverload,
                "#42E8FF", "#FFFFFF", "#8C78FF", "stage_ground_storm_circuit", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Faísca Fractal Inicial", "Solo Condutor Ionizado", "Saltos Elétricos em Cadeia", "Sinergia de Campo Soberano", "Estática Pulsante");
            AddCustom6("storm_vortex_orb", "Orbe Vórtice", "Vortex Orb", "Piloto da Tempestade", SkillUiUxStyle.PlasmaReactorOverload,
                "#3CF0FF", "#8852FF", "#FFFFFF", "stage_gravity_lensing_vortex", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.GravitySingularityWell,
                "Nucleação da Esfera Elétrica", "Sucção Magnética do Solo", "Tempestade de Vento em Espiral", "Órbita Eletromagnética (6 Cargas)", "Atração Contínua de Inimigos", "Pronto para Detonação");
            AddCustom6("storm_sky_judgment", "Juízo Celestial", "Sky Judgment", "Piloto da Tempestade", SkillUiUxStyle.SolarCathedralHalo,
                "#FFF088", "#38E8FF", "#FFFFFF", "stage_ground_storm_circuit", "stage_solar_supernova_corona",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Rasgo nas Nuvens de Tempestade", "Alvo Marcado em Raios", "Descida do Relâmpago Celestial", "Detonação em Cadeia de Orbes", "Onda de Atordoamento 360°", "Ozônio Reluzente");
            AddCustom6("storm_sovereign_field", "Tempestade Soberana", "Sovereign Storm Field", "Piloto da Tempestade", SkillUiUxStyle.PlasmaReactorOverload,
                "#24E8FF", "#FFD84D", "#7A48FF", "stage_ground_storm_circuit", "stage_weather_celestial_rays",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Ancoragem do Pilone de Tempestade", "Expansão do Campo (6.4m)", "Tempestade Elétrica Constante", "Amplificação (+35% & +2 Saltos)", "Relâmpagos Periódicos no Solo", "Núcleo Soberano Ativo");

            // Mothership Space Flight (7)
            AddCustom5("space_LaserTwin", "Canhão Laser Dual", "Twin Plasma Laser", "Nave-Mãe · Espaço 3D", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#24F0FF", "#FFFFFF", "#FFD84D", "stage_orbital_reticle_hud", "stage_kinetic_slash_crescent",
                SkillWeatherMode.SubtleAmbientShift, SkillGroundMode.OrbitalTargetLock,
                "Acoplamento dos Bocais", "Carga Sabre HDR", "Disparo Dual Volumétrico", "Arcos Elétricos 28-Nós", "Resfriamento Térmico");
            AddCustom6("space_MissileSalvo", "Salva de Mísseis", "Missile Salvo", "Nave-Mãe · Espaço 3D", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#FF7A28", "#FFE055", "#38E8FF", "stage_orbital_reticle_hud", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.OrbitalTargetLock,
                "Travamento Triplo Orbital", "Abertura dos Silos", "Lançamento com Cauda Cometa", "Perseguição Guiada", "Detonação Termobárica Tripla", "Nuvem de Destroços");
            AddCustom6("space_ForceFieldOvercharge", "Campo de Força Sagrado", "Sacred Force Field", "Nave-Mãe · Espaço 3D", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#38E8FF", "#FFD84D", "#FFFFFF", "stage_ground_sacred_cathedral", "stage_gravity_lensing_vortex",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose,
                "Ativação do Cubo de Metatron", "Anéis Merkaba Contra-Rotativos", "Distorção Magnética do Espaço-Tempo", "Selo Aegis Frontal (+45% Escudo)", "Domo Cristalino Sustentado", "Reabsorção Harmônica");
            AddCustom6("space_WarpSurge", "Impulso Dobra", "Warp Surge", "Nave-Mãe · Espaço 3D", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#42D8FF", "#FFE468", "#FFFFFF", "stage_weather_celestial_rays", "stage_gravity_lensing_vortex",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Pré-Ignição Tri-Turbina", "Distorção da Métrica de Popa", "Aceleração Hiper-Lumínica", "Rastros Estelares Esticados", "Sobrecarga Sustentada", "Estabilização de Cruzeiro");
            AddCustom6("space_RegenAiPulse", "Campo de Cura IA Regenerativa", "Regen AI Healing Field", "Nave-Mãe · Espaço 3D", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#38F2A8", "#FFD84D", "#B8FFE8", "stage_genesis_crystal_roots", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Despertar da Semente da Vida", "Flor da Vida & Lótus 12-Pétalas", "Dupla Hélice Bio-Harmônica", "Pulso de Reconstrução (+22% Casco)", "Regeneração Acelerada 2.2×", "Harmonia Estrutural");
            Add(new SkillMasterUxProfile
            {
                SkillId = "space_QuantumWarp", DisplayNamePt = "Dobra de Buraco de Minhoca", DisplayNameEn = "Wormhole Quantum Warp",
                OwnerLabelPt = "Nave-Mãe · Espaço 3D", UiUxStyle = SkillUiUxStyle.MothershipBridgeTelemetry,
                PrimaryHex = "#48F0FF", SecondaryHex = "#9242FF", TertiaryHex = "#FFD859", TotalDurationSeconds = 3.20f,
                Environment = MakeEnv("#78C8FF", "#0A0820", 0.18f, 18f, 24f, 1.25f, "Túnel de Buraco de Minhoca", "Wormhole Spacetime Tunnel"),
                Weather = MakeWeather(SkillWeatherMode.PrismaticAuroraWave, 0f, 0.35f, 0f, 3.50f, 1.85f, "Fluxo Relativístico Estelar", "Relativistic Starlight Flux"),
                Ground = MakeGround(SkillGroundMode.GravitySingularityWell, "stage_gravity_lensing_vortex", 7.0f, 4.0f, 2.10f, 0, 0f, 0, "Horizonte de Dobra Infinita", "Infinite Warp Horizon"),
                TemporalGravity = MakeTemporal(TemporalDistortionMode.DimensionalPhaseRift, -0.95f, 1.80f, 0.115f, 0.036f, 0.90f, 0.22f, 1.0f, 0f,
                    "DOBRA ESPACIAL · VELOCIDADE INFINITA", "WORMHOLE WARP · INFINITE ACCEL"),
                Stages = BuildStages(new[]
                {
                    ("Alinhamento do Vetor de Dobra", "Warp Vector Lock", SkillStageRole.Ignition, "stage_orbital_reticle_hud", -2.0f, 0.08f, 1.4f, 0.7f),
                    ("Rasgo do Horizonte de Eventos", "Event Horizon Tear", SkillStageRole.AtmosphereShift, "stage_gravity_lensing_vortex", -3.0f, 0.14f, 2.0f, 1.05f),
                    ("Aceleração Relativística Infinita", "Infinite Relativistic Accel", SkillStageRole.VectorCharge, "stage_weather_celestial_rays", 3.5f, 0.20f, 2.6f, 1.35f),
                    ("Estiramento Cromático da Nebulosa", "Chromatic Nebula Stretch", SkillStageRole.ClimaxRupture, "stage_summon_constellation_gate", 4.8f, 0.24f, 3.2f, 1.65f),
                    ("Frenagem de Saída Quântica", "Quantum Exit Decel", SkillStageRole.AftermathSurge, "stage_chrono_astrolabe_ring", 1.5f, 0.14f, 1.8f, 1.40f),
                    ("Estabilização na Órbita Alvo", "Target Orbit Lock", SkillStageRole.HarmonicEcho, "stage_orbital_reticle_hud", 0f, 0.0f, 0.7f, 1.1f)
                })
            });
            AddCustom6("space_CosmicMine", "Mina Cósmica", "Cosmic Proximity Mine", "Nave-Mãe · Espaço 3D", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#FF3848", "#8828FF", "#38FF72", "stage_ground_void_abyss_rift", "stage_gravity_lensing_vortex",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Ejeção da Mina Flutuante", "Armamento de Proximidade [H]", "Pulso Cromático Vermelho→Verde", "Expansão Roxo→Roxo Escuro", "Colapso Preto Singular", "Dissolução no Vácuo");

            // Orbital Fleet Combat Flagship Skills (4)
            AddCustom6("orbital_SolarCannonAnu", "Canhão Solar de ANU", "ANU Solar Cannon", "Frota Orbital", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#FFD84D", "#3CF0FF", "#FFFFFF", "stage_solar_supernova_corona", "stage_orbital_reticle_hud",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.OrbitalTargetLock,
                "Alinhamento da Capitânia", "Carga do Núcleo Solar", "Abertura dos Espelhos ANU", "Feixe Solar Devastador", "Penetração de Escudo PEM", "Resfriamento Orbital");
            AddCustom5("orbital_QuantumShieldDome", "Domo de Escudo Quântico", "Quantum Shield Dome", "Frota Orbital", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#38E8FF", "#E8FAFF", "#FFD84D", "stage_ground_sacred_cathedral", "stage_cyber_phase_glitch",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose,
                "Sincronia de Frota", "Projeção do Domo Quântico", "Cobertura nos Esquadrões", "Absorção Total (4.8s)", "Recuo do Campo");
            AddCustom6("orbital_EmpGravityPulse", "Pulso PEM Gravitacional", "EMP Gravity Pulse", "Frota Orbital", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#52A8FF", "#9C48FF", "#FFFFFF", "stage_ground_storm_circuit", "stage_gravity_lensing_vortex",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.GravitySingularityWell,
                "Carga Eletromagnética", "Distorção Gravitacional da Frota", "Explosão PEM 360°", "Estilhaçamento de Espelhos (-55%)", "Interrupção de Especiais", "Interferência Residual",
                MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.40f, 0.55f, 0.085f, 0.024f, 0.45f, 0.25f, 0.85f, 0.16f, "Pulso Gravitacional +2.4G", "Gravity EMP +2.4G"), debris: 8);
            AddCustom5("orbital_EngineOverdrive", "Sobrecarga dos Motores", "Engine Overdrive", "Frota Orbital", SkillUiUxStyle.MothershipBridgeTelemetry,
                "#FF9C38", "#FFE266", "#38F0FF", "stage_weather_celestial_rays", "stage_orbital_reticle_hud",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Injeção de Plasma", "Quebra de Poço Gravitacional", "Aceleração Coletiva (+35%)", "Cadência de Fogo (+28%)", "Retorno ao Regime Nominal");

            // 7 Passivas / Reações / Suportes do JobCatalog (Auras de Ativação em 5 Estágios — zero skills esquecidas!)
            AddCustom5("passive_jp_boost", "Sabedoria Estelar (JP+)", "Stellar Wisdom (JP+)", "Passiva · Progresso", SkillUiUxStyle.SolarCathedralHalo,
                "#FFE878", "#6CEEFF", "#FFFFFF", "stage_weather_celestial_rays", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Despertar Cognitivo", "Selo Dourado de Conhecimento", "Chuva de Partículas de JP", "Ressonância de Maestria", "Assentamento da Sabedoria");
            AddCustom5("passive_atk_up", "Força Cinética (+ATK)", "Kinetic Might (+ATK)", "Passiva · Combate", SkillUiUxStyle.KineticComboSlashCard,
                "#FF7B38", "#FFE066", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.KineticCraterSlash,
                "Tensão Muscular", "Fissura de Impulso no Solo", "Aura Rubra de Potência", "Corte de Confirmação", "Estabilização Marcial");
            AddCustom5("passive_mag_up", "Ressonância Arcana (+MAG)", "Arcane Resonance (+MAG)", "Passiva · Arcana", SkillUiUxStyle.PlasmaReactorOverload,
                "#8A62FF", "#42F0FF", "#FFFFFF", "stage_summon_constellation_gate", "stage_ground_storm_circuit",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.ConstellationPortal,
                "Abertura do Canal Etéreo", "Círculo Arcano no Solo", "Sobrecarga de Mana", "Harmônico Violeta-Ciano", "Equilíbrio do Reator");
            AddCustom5("passive_move_plus", "Passo Gravitacional (+Mov)", "Grav-Step (+Move)", "Passiva · Mobilidade", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#38F0FF", "#9CFFEC", "#FFFFFF", "stage_cyber_phase_glitch", "stage_ground_storm_circuit",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.AntiGravityLevitatingDebris,
                "Alívio de Massa", "Grade Holográfica sob os Pés", "Impulso Vetorial Horizontal", "Rastro de Fase Ciano", "Aterrissagem Silenciosa");
            AddCustom5("passive_jump_plus", "Salto Antigravidade (+Jump)", "Anti-Grav Leap (+Jump)", "Passiva · Mobilidade", SkillUiUxStyle.ChronoAstrolabeDial,
                "#42E8FF", "#B688FF", "#FFFFFF", "stage_gravity_lensing_vortex", "stage_chrono_astrolabe_ring",
                SkillWeatherMode.ChronoRainReverseUpward, SkillGroundMode.AntiGravityLevitatingDebris,
                "Inversão de Peso (-0.5G)", "Anel Gravitacional de Impulso", "Levitamento de Pedrinhas", "Salto Vertical Expandido", "Pouso Amortecido");
            AddCustom5("passive_auto_shield", "Barreira Reativa Automática", "Reactive Auto-Shield", "Passiva · Defesa", SkillUiUxStyle.SolarCathedralHalo,
                "#42D8FF", "#FFE878", "#FFFFFF", "stage_ground_sacred_cathedral", "stage_cyber_phase_glitch",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose,
                "Sensor de Impacto Iminente", "Projeção Hexagonal no Solo", "Cúpula Prismática Reativa", "Dispersão da Energia Recebida", "Reativação em Standby");
            AddCustom6("passive_ct_quick", "Aceleração Sináptica (CT+)", "Synaptic Overclock (CT+)", "Passiva · Crono", SkillUiUxStyle.ChronoAstrolabeDial,
                "#24F0FF", "#FFE478", "#FFFFFF", "stage_chrono_astrolabe_ring", "stage_gravity_lensing_vortex",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.ChronoAstrolabeDial,
                "Engate do Relógio Interno", "Aceleração do Astrolábio", "Distorção de Velocidade (+1.5x)", "Sopro de Iniciativa Imediata", "Rastro Temporal Dourado", "Cadência Elevada",
                MakeTemporal(TemporalDistortionMode.HasteOverclock, 0.85f, 1.50f, 0.055f, 0.015f, 0.65f, 0.05f, 1.0f, 0.0f, "Overclock CT +1.5x", "CT Overclock +1.5x"));
        }

        // Compact curated builders for non-time classes so EVERY skill stays uniquely titled & tailored
        internal static void AddCustom5(
            string id, string namePt, string nameEn, string ownerPt, SkillUiUxStyle ui,
            string c1, string c2, string c3, string mainArt, string groundArt,
            SkillWeatherMode weather, SkillGroundMode ground,
            string s1, string s2, string s3, string s4, string s5)
        {
            Add(new SkillMasterUxProfile
            {
                SkillId = id, DisplayNamePt = namePt, DisplayNameEn = nameEn, OwnerLabelPt = ownerPt, UiUxStyle = ui,
                PrimaryHex = c1, SecondaryHex = c2, TertiaryHex = c3, TotalDurationSeconds = 1.95f,
                Environment = DefaultEnvFor(weather, c1, c2),
                Weather = DefaultWeatherFor(weather),
                Ground = MakeGround(ground, groundArt, 3.6f, 2.5f, 0.65f, ground == SkillGroundMode.AntiGravityLevitatingDebris ? 8 : 0, 1.2f, 4, GroundLabelPt(ground), GroundLabelEn(ground)),
                TemporalGravity = NoTemporal(),
                Stages = BuildStages(new[]
                {
                    (s1, s1, SkillStageRole.Ignition, mainArt, -1.1f, 0.05f, 1.1f, 0.6f),
                    (s2, s2, SkillStageRole.GroundSeal, groundArt, -0.7f, 0.08f, 1.5f, 0.95f),
                    (s3, s3, SkillStageRole.ClimaxRupture, mainArt, 2.3f, 0.22f, 2.5f, 1.32f),
                    (s4, s4, SkillStageRole.AftermathSurge, "stage_weather_celestial_rays", 0.9f, 0.11f, 1.5f, 1.38f),
                    (s5, s5, SkillStageRole.HarmonicEcho, groundArt, 0f, 0.0f, 0.6f, 1.05f)
                })
            });
        }

        internal static void AddCustom6(
            string id, string namePt, string nameEn, string ownerPt, SkillUiUxStyle ui,
            string c1, string c2, string c3, string mainArt, string climaxArt,
            SkillWeatherMode weather, SkillGroundMode ground,
            string s1, string s2, string s3, string s4, string s5, string s6,
            TemporalGravityProfile temporal = null, int debris = 0)
        {
            Add(new SkillMasterUxProfile
            {
                SkillId = id, DisplayNamePt = namePt, DisplayNameEn = nameEn, OwnerLabelPt = ownerPt, UiUxStyle = ui,
                PrimaryHex = c1, SecondaryHex = c2, TertiaryHex = c3, TotalDurationSeconds = 2.45f,
                Environment = DefaultEnvFor(weather, c1, c2),
                Weather = DefaultWeatherFor(weather),
                Ground = MakeGround(ground, mainArt, 4.6f, 3.4f, 0.72f, debris, debris > 0 ? 1.85f : 0f, debris > 0 ? 4 : 0, GroundLabelPt(ground), GroundLabelEn(ground)),
                TemporalGravity = temporal ?? NoTemporal(),
                Stages = BuildStages(new[]
                {
                    (s1, s1, SkillStageRole.Ignition, mainArt, -1.4f, 0.06f, 1.2f, 0.65f),
                    (s2, s2, SkillStageRole.GroundSeal, climaxArt, -1.8f, 0.10f, 1.6f, 1.0f),
                    (s3, s3, SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -0.9f, 0.12f, 2.0f, 1.25f),
                    (s4, s4, SkillStageRole.ClimaxRupture, climaxArt, 3.1f, 0.30f, 3.0f, 1.55f),
                    (s5, s5, SkillStageRole.AftermathSurge, mainArt, 1.1f, 0.15f, 1.7f, 1.42f),
                    (s6, s6, SkillStageRole.HarmonicEcho, mainArt, 0f, 0.0f, 0.7f, 1.10f)
                })
            });
        }

        internal static void AddCustom7(
            string id, string namePt, string nameEn, string ownerPt, SkillUiUxStyle ui,
            string c1, string c2, string c3, string mainArt, string climaxArt,
            SkillWeatherMode weather, SkillGroundMode ground,
            string s1, string s2, string s3, string s4, string s5, string s6, string s7,
            TemporalGravityProfile temporal = null, int debris = 12)
        {
            Add(new SkillMasterUxProfile
            {
                SkillId = id, DisplayNamePt = namePt, DisplayNameEn = nameEn, OwnerLabelPt = ownerPt, UiUxStyle = ui,
                PrimaryHex = c1, SecondaryHex = c2, TertiaryHex = c3, TotalDurationSeconds = 3.25f,
                Environment = DefaultEnvFor(weather, c1, c2, ultimate: true),
                Weather = DefaultWeatherFor(weather, ultimate: true),
                Ground = MakeGround(ground, mainArt, 6.4f, 4.8f, 0.85f, debris, debris > 0 ? 2.65f : 0f, debris > 0 ? 5 : 0, GroundLabelPt(ground), GroundLabelEn(ground)),
                TemporalGravity = temporal ?? NoTemporal(),
                Stages = BuildStages(new[]
                {
                    (s1, s1, SkillStageRole.Ignition, mainArt, -1.9f, 0.09f, 1.4f, 0.7f),
                    (s2, s2, SkillStageRole.GroundSeal, climaxArt, -2.5f, 0.14f, 1.9f, 1.05f),
                    (s3, s3, SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -2.8f, 0.16f, 2.3f, 1.3f),
                    (s4, s4, SkillStageRole.VectorCharge, mainArt, -1.0f, 0.24f, 2.8f, 1.5f),
                    (s5, s5, SkillStageRole.ClimaxRupture, climaxArt, 4.6f, 0.48f, 3.5f, 1.82f),
                    (s6, s6, SkillStageRole.AftermathSurge, mainArt, 1.8f, 0.28f, 2.1f, 1.60f),
                    (s7, s7, SkillStageRole.HarmonicEcho, climaxArt, 0f, 0.0f, 0.8f, 1.22f)
                })
            });
        }

        internal static SkillEnvironmentCue DefaultEnvFor(SkillWeatherMode w, string c1, string c2, bool ultimate = false)
        {
            float mul = ultimate ? 1.35f : 1.0f;
            switch (w)
            {
                case SkillWeatherMode.HeatMirageEmbers:
                    return MakeEnv(c1, "#2A1208", 0.18f * mul, 16f, 18f, 0.85f * mul, "Calor Termobárico", "Thermobaric Heat");
                case SkillWeatherMode.IonizedThunderStorm:
                    return MakeEnv(c1, "#0C1830", 0.16f * mul, 14f, 22f, 0.95f * mul, "Céu Ionizado", "Ionized Sky");
                case SkillWeatherMode.GlacialFrostFlurry:
                    return MakeEnv(c1, "#0E2232", 0.10f * mul, -14f, 16f, 0.80f * mul, "Frente Criogênica", "Cryogenic Front");
                case SkillWeatherMode.TidalRainDownpour:
                    return MakeEnv(c1, "#081F2C", -0.06f, 8f, 14f, 0.72f * mul, "Maresia Abissal", "Abyssal Mist");
                case SkillWeatherMode.BioSporeAcidMist:
                    return MakeEnv(c1, "#0E2414", 0.08f, 20f, 16f, 0.82f * mul, "Névoa Bioluminescente", "Bioluminescent Mist");
                case SkillWeatherMode.SeismicDustSquall:
                    return MakeEnv(c1, "#241A10", 0.06f, 6f, 20f, 0.78f * mul, "Poeira Sísmica", "Seismic Dust");
                case SkillWeatherMode.CelestialCrepuscularRays:
                    return MakeEnv(c1, "#182436", 0.24f * mul, 16f, 14f, 0.95f * mul, "Luz Crepuscular", "Crepuscular Light");
                case SkillWeatherMode.AbyssalSkyEclipse:
                    return MakeEnv(c1, "#12061E", -0.26f * mul, -26f, 24f, 1.02f * mul, "Eclipse Abissal", "Abyssal Eclipse");
                case SkillWeatherMode.PrismaticAuroraWave:
                    return MakeEnv(c1, "#121834", 0.16f * mul, 22f, 16f, 0.92f * mul, "Aurora Prismática", "Prismatic Aurora");
                case SkillWeatherMode.ChronoRainFreeze:
                case SkillWeatherMode.ChronoRainReverseUpward:
                case SkillWeatherMode.GravityPressureSquall:
                    return MakeEnv(c1, "#10102A", -0.18f * mul, -36f, 22f, 1.00f * mul, "Distorção do Espaço-Tempo", "Spacetime Distortion");
                default:
                    return MakeEnv(c1, "#101E2E", 0.10f * mul, 10f, 12f, 0.65f * mul, "Pressão Atmosférica", "Atmospheric Surge");
            }
        }

        internal static SkillWeatherCue DefaultWeatherFor(SkillWeatherMode w, bool ultimate = false)
        {
            float m = ultimate ? 1.35f : 1.0f;
            switch (w)
            {
                case SkillWeatherMode.HeatMirageEmbers:
                    return MakeWeather(w, -0.25f * m, 0.10f, -0.35f, 1.75f * m, 1.0f, "Evaporação & Brasas", "Heat Mirage & Embers");
                case SkillWeatherMode.IonizedThunderStorm:
                    return MakeWeather(w, 0.42f * m, 0.56f, 0.35f * m, 2.20f * m, 1.15f, "Frente de Tempestade Elétrica", "Electric Stormfront");
                case SkillWeatherMode.GlacialFrostFlurry:
                    return MakeWeather(w, 0.30f * m, 0.32f, 0.25f * m, 1.55f, 0.55f, "Nevasca Cristalina & Geada", "Crystal Snow & Frost");
                case SkillWeatherMode.TidalRainDownpour:
                    return MakeWeather(w, 0.46f * m, 0.48f, 0.60f * m, 2.10f * m, 1.20f, "Dilúvio & Maresia", "Torrential Downpour");
                case SkillWeatherMode.BioSporeAcidMist:
                    return MakeWeather(w, 0.26f * m, 0.35f, 0.22f * m, 1.25f, 0.85f, "Chuva de Esporos & Vapor Ácido", "Spore & Acid Mist");
                case SkillWeatherMode.SeismicDustSquall:
                    return MakeWeather(w, 0.20f * m, 0.26f, -0.15f, 2.40f * m, 1.0f, "Rajada de Poeira Sísmica", "Seismic Dust Gust");
                case SkillWeatherMode.BarometricWindVortex:
                    return MakeWeather(w, -0.12f, 0.08f, -0.10f, 2.30f * m, 1.25f, "Vórtice Barométrico", "Barometric Wind Vortex");
                case SkillWeatherMode.CelestialCrepuscularRays:
                    return MakeWeather(w, -0.32f * m, 0.0f, -0.30f, 0.85f, 0.90f, "Nuvens Partidas & Raios Solares", "Parted Clouds & God-Rays");
                case SkillWeatherMode.AbyssalSkyEclipse:
                    return MakeWeather(w, 0.50f * m, 0.78f, 0.05f, 2.35f * m, 0.45f, "Eclipse Sombrio no Céu", "Sky Abyssal Eclipse");
                case SkillWeatherMode.PrismaticAuroraWave:
                    return MakeWeather(w, -0.08f, 0.14f, 0.0f, 1.35f, 0.85f, "Ondas de Aurora no Céu", "Sky Aurora Ribbons");
                case SkillWeatherMode.ChronoRainFreeze:
                    return MakeWeather(w, 0.22f * m, 0.36f, 0.05f, 0.08f, 0.08f, "Chuva Congelada no Tempo", "Time-Frozen Rain");
                case SkillWeatherMode.ChronoRainReverseUpward:
                    return MakeWeather(w, 0.18f * m, 0.32f, 0.22f, -1.80f, -0.85f, "Chuva Subindo em Tempo Reverso", "Reverse-Rising Rain");
                case SkillWeatherMode.GravityPressureSquall:
                    return MakeWeather(w, 0.40f * m, 0.62f, 0.15f, 2.75f * m, 0.30f, "Pressão Gravitacional Atmosférica", "Gravity Pressure Squall");
                default:
                    return MakeWeather(w, 0.05f, 0.08f, 0f, 1.25f, 1.0f, "Brisa Etérea", "Aether Breeze");
            }
        }

        internal static string GroundLabelPt(SkillGroundMode g)
        {
            switch (g)
            {
                case SkillGroundMode.MagmaFissureCracks:         return "Fissuras de Magma no Solo";
                case SkillGroundMode.CryoFrostBloom:             return "Solo Congelado em Cristais";
                case SkillGroundMode.StormConduitGrid:           return "Grade Elétrica no Solo";
                case SkillGroundMode.BioAcidMandala:             return "Poça Bio-Alquímica no Solo";
                case SkillGroundMode.VoidAbyssChasm:             return "Fenda Abissal no Solo";
                case SkillGroundMode.SacredCathedralRose:        return "Rosácea Sagrada no Solo";
                case SkillGroundMode.ChronoAstrolabeDial:        return "Astrolábio Temporal no Solo";
                case SkillGroundMode.GravitySingularityWell:     return "Poço Gravitacional no Solo";
                case SkillGroundMode.AntiGravityLevitatingDebris:return "Detritos em Levitação Zero-G";
                case SkillGroundMode.GenesisCrystalRoots:        return "Raízes Cristalinas no Solo";
                case SkillGroundMode.OrbitalTargetLock:          return "Retículo Orbital Projetado";
                case SkillGroundMode.HarmonicNeonRings:          return "Ondas Harmônicas no Solo";
                case SkillGroundMode.PsionicSynapseWeb:          return "Teia Neural no Solo";
                case SkillGroundMode.ConstellationPortal:        return "Portal de Constelação no Solo";
                case SkillGroundMode.DraconicElementalRing:      return "Círculo Dracônico no Solo";
                case SkillGroundMode.CyberHoloMatrix:            return "Matriz Holográfica no Solo";
                case SkillGroundMode.AnuButterflySeal:           return "Selo da Borboleta de ANU";
                default:                                         return "Cratera Cinética no Solo";
            }
        }

        internal static string GroundLabelEn(SkillGroundMode g)
        {
            switch (g)
            {
                case SkillGroundMode.MagmaFissureCracks:         return "Molten Ground Fissures";
                case SkillGroundMode.CryoFrostBloom:             return "Frozen Crystal Ground";
                case SkillGroundMode.StormConduitGrid:           return "Conductive Storm Grid";
                case SkillGroundMode.BioAcidMandala:             return "Bio-Alchemical Ground Pool";
                case SkillGroundMode.VoidAbyssChasm:             return "Abyssal Ground Chasm";
                case SkillGroundMode.SacredCathedralRose:        return "Sacred Cathedral Rose";
                case SkillGroundMode.ChronoAstrolabeDial:        return "Ground Chrono Astrolabe";
                case SkillGroundMode.GravitySingularityWell:     return "Ground Gravity Well";
                case SkillGroundMode.AntiGravityLevitatingDebris:return "Zero-G Levitating Debris";
                case SkillGroundMode.GenesisCrystalRoots:        return "Crystal Roots Ground";
                case SkillGroundMode.OrbitalTargetLock:          return "Orbital Floor Reticle";
                case SkillGroundMode.HarmonicNeonRings:          return "Harmonic Floor Rings";
                case SkillGroundMode.PsionicSynapseWeb:          return "Psionic Floor Web";
                case SkillGroundMode.ConstellationPortal:        return "Constellation Floor Gate";
                case SkillGroundMode.DraconicElementalRing:      return "Draconic Ground Ring";
                case SkillGroundMode.CyberHoloMatrix:            return "Cyber Holo Ground Grid";
                case SkillGroundMode.AnuButterflySeal:           return "ANU Butterfly Floor Seal";
                default:                                         return "Kinetic Ground Crater";
            }
        }

        static partial void RegisterAllRemainingArcanaClasses();
        static partial void RegisterAllLegendaryHeroesAndAliases();
    }
}
