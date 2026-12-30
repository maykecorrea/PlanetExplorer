using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Constantes oficiais do sistema de Ascensão / Transcendência de Habilidades (Modo Lendário).
    /// Exige nível máximo na árvore + 100.000 JP + 25.000.000 Soberanos (meta mítica de endgame).
    /// </summary>
    public static class SkillAscensionConstants
    {
        public const int RequiredJp = 100_000;
        public const int RequiredSovereigns = 25_000_000;
        public const float LegendaryPowerMultiplier = 1.65f;
        public const float LegendaryCooldownScale = 0.82f;
        public const float LegendaryMpCostScale = 0.85f;
        public const int LegendaryMaxDebrisBonus = 10;
        public const int SafeTotalDebrisCap = 28;
        public const string CrownIconResourcePath = "Textures/UI/SkillTree/icon_skill_ascension_crown";
    }

    public enum SkillLegendaryRealityMode
    {
        RealityFracture = 0,     // Estilhaços de vidro dimensional + luz prismática
        SingularityMirror = 1,   // Espelho gravitacional + horizonte de eventos duplo
        InvertedCosmos = 2,      // Gravidade invertida + detritos em levitação orbital
        TimeEchoLoop = 3,        // Loop temporal + relógio cósmico acelerado/congelado
        DimensionalPrism = 4,    // Refração prismática cromática + cortes paralelos
        AstralSupernova = 5,     // Supernova dourada + coroa solar e asas de fênix
        ChronoStopShatter = 6,   // Congelamento absoluto do tempo seguido de ruptura
        QuantumCollapse = 7,     // Colapso quântico de antimatéria + raios fractais
        CelestialEclipse = 8,    // Eclipse total sagrado + anéis celestes harmônicos
        HarmonicOverdrive = 9    // Ressonância harmônica absoluta + ondas neon planetárias
    }

    /// <summary>
    /// Perfil exclusivo de extensão Modo Lendário (UI-UX, VFX, Distorção Física e Estágios Extras)
    /// ativado permanentemente quando uma habilidade é Ascendida.
    /// </summary>
    public sealed class SkillLegendaryModeProfile
    {
        public string SkillId;
        public SkillLegendaryRealityMode RealityMode;
        public string LegendaryTitlePt;
        public string LegendaryTitleEn;
        public string EffectSummaryPt;
        public string EffectSummaryEn;
        public string RealityEffectTagPt;
        public string RealityEffectTagEn;
        public string AccentHex = "#FFD86B";
        public string SecondaryHex = "#5CE8FF";
        public string ExtraStage1TitlePt;
        public string ExtraStage1TitleEn;
        public string ExtraStage1ArtKey;
        public string ExtraStage2TitlePt;
        public string ExtraStage2TitleEn;
        public string ExtraStage2ArtKey;
        public float GravityScale = -1.35f;
        public float ChromaticBoost = 0.018f;
        public float RefractionBoost = 0.065f;
        public float CameraFovSurge = 3.6f;
        public float CameraShakeBoost = 0.14f;
        public float DurationBonusSeconds = 0.95f;
        public int ExtraDebrisCount = 8;
        public int SkyLightningBolts = 2;
    }

    /// <summary>
    /// Catálogo universal de Modo Lendário: garante 100% de cobertura para todas as habilidades
    /// de SkillTreeSystem.AllNodes, WeaponSkillCatalog e GenesisRootsSkill.
    /// </summary>
    public static class SkillLegendaryAscensionCatalog
    {
        private static readonly Dictionary<string, SkillLegendaryModeProfile> _profiles =
            new Dictionary<string, SkillLegendaryModeProfile>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static IReadOnlyDictionary<string, SkillLegendaryModeProfile> AllProfiles
        {
            get { EnsureInitialized(); return _profiles; }
        }

        public static int TotalProfiles
        {
            get { EnsureInitialized(); return _profiles.Count; }
        }

        public static bool HasExplicitProfile(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            EnsureInitialized();
            return _profiles.ContainsKey(skillId.Trim());
        }

        public static SkillLegendaryModeProfile GetProfile(string skillId)
        {
            EnsureInitialized();
            if (!string.IsNullOrWhiteSpace(skillId) && _profiles.TryGetValue(skillId.Trim(), out var p))
                return p;
            return BuildArchetypeFallback(skillId ?? "skill_basic_strike", null);
        }

        /// <summary>Constrói uma versão estendida do perfil cinematográfico com +2 estágios lendários.</summary>
        public static SkillMasterUxProfile BuildExtendedProfile(SkillMasterUxProfile baseProfile)
        {
            if (baseProfile == null) return null;
            var leg = GetProfile(baseProfile.SkillId);
            var origStages = baseProfile.Stages ?? Array.Empty<SkillStageCue>();
            int totalStages = Math.Max(2, origStages.Length) + 2;
            var extended = new SkillStageCue[totalStages];

            // Remapeia estágios originais em 0..0.72 e injeta 2 estágios lendários em 0.72..1.00
            float origSpan = 0.70f;
            if (origStages.Length > 0)
            {
                for (int i = 0; i < origStages.Length; i++)
                {
                    var s = origStages[i];
                    float ns = s.NormalizedStartT * origSpan;
                    float ne = s.NormalizedEndT * origSpan;
                    extended[i] = new SkillStageCue
                    {
                        StageIndex = i + 1,
                        NormalizedStartT = ns,
                        NormalizedEndT = ne,
                        Role = s.Role,
                        TitlePt = s.TitlePt,
                        TitleEn = s.TitleEn,
                        StageArtKey = s.StageArtKey,
                        CameraFovDelta = s.CameraFovDelta * 1.18f,
                        CameraShake = Math.Min(0.55f, s.CameraShake * 1.25f),
                        LightIntensityMul = Math.Min(3.5f, s.LightIntensityMul * 1.25f),
                        GroundScaleMul = Math.Min(1.85f, s.GroundScaleMul * 1.22f)
                    };
                }
            }
            else
            {
                extended[0] = new SkillStageCue
                {
                    StageIndex = 1,
                    NormalizedStartT = 0f,
                    NormalizedEndT = origSpan,
                    Role = SkillStageRole.ClimaxRupture,
                    TitlePt = "Ruptura Base",
                    TitleEn = "Base Rupture",
                    StageArtKey = leg.ExtraStage1ArtKey,
                    CameraFovDelta = 1.8f,
                    CameraShake = 0.24f,
                    LightIntensityMul = 2.2f,
                    GroundScaleMul = 1.2f
                };
            }

            int idx1 = totalStages - 2;
            int idx2 = totalStages - 1;
            extended[idx1] = new SkillStageCue
            {
                StageIndex = idx1 + 1,
                NormalizedStartT = 0.70f,
                NormalizedEndT = 0.87f,
                Role = SkillStageRole.ClimaxRupture,
                TitlePt = leg.ExtraStage1TitlePt,
                TitleEn = leg.ExtraStage1TitleEn,
                StageArtKey = leg.ExtraStage1ArtKey,
                CameraFovDelta = leg.CameraFovSurge,
                CameraShake = Math.Min(0.55f, 0.34f + leg.CameraShakeBoost),
                LightIntensityMul = 3.35f,
                GroundScaleMul = 1.72f
            };
            extended[idx2] = new SkillStageCue
            {
                StageIndex = idx2 + 1,
                NormalizedStartT = 0.87f,
                NormalizedEndT = 1.00f,
                Role = SkillStageRole.HarmonicEcho,
                TitlePt = leg.ExtraStage2TitlePt,
                TitleEn = leg.ExtraStage2TitleEn,
                StageArtKey = leg.ExtraStage2ArtKey,
                CameraFovDelta = -1.2f,
                CameraShake = 0.14f,
                LightIntensityMul = 2.0f,
                GroundScaleMul = 1.48f
            };

            var baseTemp = baseProfile.TemporalGravity ?? new TemporalGravityProfile();
            var baseGround = baseProfile.Ground ?? new SkillGroundCue();
            var baseWeather = baseProfile.Weather ?? new SkillWeatherCue();
            var baseEnv = baseProfile.Environment ?? new SkillEnvironmentCue();

            return new SkillMasterUxProfile
            {
                SkillId = baseProfile.SkillId,
                DisplayNamePt = leg.LegendaryTitlePt,
                DisplayNameEn = leg.LegendaryTitleEn,
                OwnerLabelPt = string.IsNullOrEmpty(baseProfile.OwnerLabelPt) ? "Ascensão Lendária" : baseProfile.OwnerLabelPt,
                UiUxStyle = baseProfile.UiUxStyle,
                PrimaryHex = leg.AccentHex,
                SecondaryHex = leg.SecondaryHex,
                TertiaryHex = "#FFF8E1",
                TotalDurationSeconds = Math.Max(2.25f, baseProfile.TotalDurationSeconds) + leg.DurationBonusSeconds,
                Stages = extended,
                Environment = new SkillEnvironmentCue
                {
                    LightTintHex = leg.AccentHex,
                    FogTintHex = baseEnv.FogTintHex,
                    ExposureDelta = Math.Clamp(baseEnv.ExposureDelta + 0.14f, -0.45f, 0.45f),
                    SaturationDelta = Math.Clamp(baseEnv.SaturationDelta + 10f, -65f, 30f),
                    ContrastDelta = Math.Clamp(baseEnv.ContrastDelta + 8f, 0f, 28f),
                    BloomBoost = Math.Min(1.4f, baseEnv.BloomBoost + 0.35f),
                    SkyVeilArtKey = leg.ExtraStage2ArtKey,
                    LabelPt = leg.RealityEffectTagPt,
                    LabelEn = leg.RealityEffectTagEn
                },
                Weather = new SkillWeatherCue
                {
                    Mode = baseWeather.Mode,
                    CloudCoverageDelta = Math.Clamp(baseWeather.CloudCoverageDelta + 0.15f, -0.5f, 0.65f),
                    CloudDarkness01 = Math.Min(0.92f, baseWeather.CloudDarkness01 + 0.18f),
                    RainIntensityDelta = baseWeather.RainIntensityDelta,
                    WindSurgeMultiplier = Math.Min(3.0f, baseWeather.WindSurgeMultiplier * 1.45f),
                    WeatherTimeScale = leg.RealityMode == SkillLegendaryRealityMode.TimeEchoLoop
                        ? -1.0f
                        : (leg.RealityMode == SkillLegendaryRealityMode.ChronoStopShatter ? 0.0f : baseWeather.WeatherTimeScale),
                    LabelPt = leg.RealityEffectTagPt,
                    LabelEn = leg.RealityEffectTagEn
                },
                Ground = new SkillGroundCue
                {
                    Mode = baseGround.Mode,
                    GroundArtKey = leg.ExtraStage1ArtKey,
                    RadiusMeters = Math.Min(8.5f, baseGround.RadiusMeters * 1.38f),
                    PersistenceSeconds = baseGround.PersistenceSeconds + 1.35f,
                    SpinSpeedRad = baseGround.SpinSpeedRad * 1.35f,
                    LevitatingDebrisCount = Math.Min(SkillAscensionConstants.SafeTotalDebrisCap,
                        Math.Max(6, baseGround.LevitatingDebrisCount + leg.ExtraDebrisCount)),
                    DebrisLiftHeightMeters = Math.Max(1.8f, baseGround.DebrisLiftHeightMeters + 1.4f),
                    DebrisSlamStageIndex = idx1 + 1,
                    LabelPt = leg.LegendaryTitlePt,
                    LabelEn = leg.LegendaryTitleEn
                },
                TemporalGravity = new TemporalGravityProfile
                {
                    Mode = leg.RealityMode == SkillLegendaryRealityMode.TimeEchoLoop ? TemporalDistortionMode.TimeRewindReverse
                        : leg.RealityMode == SkillLegendaryRealityMode.ChronoStopShatter ? TemporalDistortionMode.ChronoFreezeStasis
                        : leg.RealityMode == SkillLegendaryRealityMode.SingularityMirror ? TemporalDistortionMode.SingularityCollapse
                        : leg.RealityMode == SkillLegendaryRealityMode.InvertedCosmos ? TemporalDistortionMode.GravityLiftZeroG
                        : TemporalDistortionMode.DimensionalPhaseRift,
                    GravityMultiplier = leg.GravityScale,
                    LocalTimeScale = leg.RealityMode == SkillLegendaryRealityMode.ChronoStopShatter ? 0.12f
                        : (leg.RealityMode == SkillLegendaryRealityMode.TimeEchoLoop ? -0.85f : baseTemp.LocalTimeScale),
                    RefractionStrength = Math.Min(0.12f, baseTemp.RefractionStrength + leg.RefractionBoost),
                    ChromaticSplit = Math.Min(0.036f, baseTemp.ChromaticSplit + leg.ChromaticBoost),
                    ClockworkOverlayAlpha = Math.Min(1.2f, Math.Max(0.45f, baseTemp.ClockworkOverlayAlpha + 0.32f)),
                    DesaturationInside = Math.Min(0.75f, Math.Max(0.18f, baseTemp.DesaturationInside + 0.14f)),
                    CameraTimeDilationScale = Math.Min(baseTemp.CameraTimeDilationScale > 0f ? baseTemp.CameraTimeDilationScale : 1f, 0.72f),
                    CameraTimeDilationSeconds = Math.Max(baseTemp.CameraTimeDilationSeconds, 0.34f),
                    StatusLabelPt = leg.RealityEffectTagPt,
                    StatusLabelEn = leg.RealityEffectTagEn
                }
            };
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            RegisterFlagshipProfiles();

            // Garante cobertura 100% para todas as skills da árvore de habilidades
            foreach (var node in SkillTreeSystem.AllNodes)
            {
                if (node == null || string.IsNullOrEmpty(node.SkillId) || _profiles.ContainsKey(node.SkillId))
                    continue;
                _profiles[node.SkillId] = BuildArchetypeFallback(node.SkillId, node);
            }

            // Weapon Skills reais do catálogo (10)
            foreach (var ws in FFXI.WeaponSkillCatalog.All)
            {
                if (ws == null || string.IsNullOrEmpty(ws.Id) || _profiles.ContainsKey(ws.Id))
                    continue;
                _profiles[ws.Id] = BuildArchetypeFallback(ws.Id, null, ws.Name, ws.Name);
            }

            // Raízes do Gênese (Relíquia)
            if (!_profiles.ContainsKey("relic_raizes_genese"))
            {
                Add(new SkillLegendaryModeProfile
                {
                    SkillId = "relic_raizes_genese",
                    RealityMode = SkillLegendaryRealityMode.InvertedCosmos,
                    LegendaryTitlePt = "Gênese Soberana: Floresta Orbital",
                    LegendaryTitleEn = "Sovereign Genesis: Orbital Forest",
                    EffectSummaryPt = "Raízes de cristal rompem a gravidade e erguem o terreno em órbita esmeralda.",
                    EffectSummaryEn = "Crystal roots break gravity and lift the terrain into emerald orbit.",
                    RealityEffectTagPt = "Gravidade Invertida · Flora Cósmica",
                    RealityEffectTagEn = "Inverted Gravity · Cosmic Flora",
                    AccentHex = "#54FFB2",
                    SecondaryHex = "#FFD86B",
                    ExtraStage1TitlePt = "Ascensão das Raízes Primordiais",
                    ExtraStage1TitleEn = "Primordial Root Ascent",
                    ExtraStage1ArtKey = "stage_genesis_crystal_roots",
                    ExtraStage2TitlePt = "Eclipse da Vida Eterna",
                    ExtraStage2TitleEn = "Eclipse of Eternal Life",
                    ExtraStage2ArtKey = "stage_legendary_celestial_eclipse",
                    GravityScale = -1.6f,
                    ExtraDebrisCount = 10,
                    SkyLightningBolts = 2
                });
            }
        }

        private static void Add(SkillLegendaryModeProfile p)
        {
            if (p != null && !string.IsNullOrEmpty(p.SkillId))
                _profiles[p.SkillId] = p;
        }

        private static void RegisterFlagshipProfiles()
        {
            // Destaque direto do print do usuário: Eterno (5/5)
            Add(new SkillLegendaryModeProfile
            {
                SkillId = ClonePathCatalog.EtePulsoAceleracao,
                RealityMode = SkillLegendaryRealityMode.TimeEchoLoop,
                LegendaryTitlePt = "Pulso de Aceleração: Overclock do Infinito",
                LegendaryTitleEn = "Acceleration Pulse: Infinity Overclock",
                EffectSummaryPt = "Estilhaça os relógios cósmicos e cria ecos temporais dourados em toda a arena.",
                EffectSummaryEn = "Shatters cosmic clocks and leaves golden temporal echoes across the arena.",
                RealityEffectTagPt = "Dobra Temporal · Aceleração Absoluta",
                RealityEffectTagEn = "Time Warp · Absolute Haste",
                AccentHex = "#FFD86B",
                SecondaryHex = "#48F0FF",
                ExtraStage1TitlePt = "Ruptura dos Ponteiros Eternos",
                ExtraStage1TitleEn = "Eternal Hands Rupture",
                ExtraStage1ArtKey = "stage_legendary_chrono_shatter",
                ExtraStage2TitlePt = "Eco Prismático do Futuro",
                ExtraStage2TitleEn = "Prismatic Future Echo",
                ExtraStage2ArtKey = "stage_legendary_reality_fracture",
                GravityScale = -0.75f,
                ChromaticBoost = 0.022f,
                RefractionBoost = 0.085f,
                CameraFovSurge = 4.2f,
                ExtraDebrisCount = 8,
                SkyLightningBolts = 2
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = ClonePathCatalog.EteCampoEstase,
                RealityMode = SkillLegendaryRealityMode.ChronoStopShatter,
                LegendaryTitlePt = "Campo de Desaceleração: Prisão do Zero Temporal",
                LegendaryTitleEn = "Deceleration Field: Zero-Time Prison",
                EffectSummaryPt = "Congela o fluxo da chuva e dos estilhaços no ar antes de trincar toda a realidade.",
                EffectSummaryEn = "Freezes rain and debris mid-air before fracturing reality itself.",
                RealityEffectTagPt = "Estase Absoluta · Fratura de Vidro",
                RealityEffectTagEn = "Absolute Stasis · Glass Fracture",
                AccentHex = "#78E8FF",
                SecondaryHex = "#FFD86B",
                ExtraStage1TitlePt = "Congelamento da Realidade",
                ExtraStage1TitleEn = "Reality Freeze",
                ExtraStage1ArtKey = "stage_legendary_chrono_shatter",
                ExtraStage2TitlePt = "Estilhaço do Espaço-Tempo",
                ExtraStage2TitleEn = "Spacetime Shatter",
                ExtraStage2ArtKey = "stage_legendary_reality_fracture",
                GravityScale = 0.0f,
                ChromaticBoost = 0.026f,
                RefractionBoost = 0.095f,
                CameraFovSurge = 3.8f,
                ExtraDebrisCount = 10,
                SkyLightningBolts = 3
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = ClonePathCatalog.EteJuizoEternidade,
                RealityMode = SkillLegendaryRealityMode.RealityFracture,
                LegendaryTitlePt = "Colapso da Realidade: Trono do Tempo Partido",
                LegendaryTitleEn = "Reality Collapse: Throne of Broken Time",
                EffectSummaryPt = "Reescreve a gravidade local, rasga o firmamento em vidro prismático e invoca raios dourados.",
                EffectSummaryEn = "Rewrites local gravity, tears the sky into prismatic glass, and calls golden lightning.",
                RealityEffectTagPt = "Fratura Total · Espaço Quebrado",
                RealityEffectTagEn = "Total Fracture · Broken Space",
                AccentHex = "#FFD95A",
                SecondaryHex = "#A26BFF",
                ExtraStage1TitlePt = "Rasgo da Fita Temporal",
                ExtraStage1TitleEn = "Timeline Tear",
                ExtraStage1ArtKey = "stage_legendary_reality_fracture",
                ExtraStage2TitlePt = "Coroa da Eternidade",
                ExtraStage2TitleEn = "Crown of Eternity",
                ExtraStage2ArtKey = "stage_legendary_chrono_shatter",
                GravityScale = -1.8f,
                ChromaticBoost = 0.032f,
                RefractionBoost = 0.11f,
                CameraFovSurge = 4.8f,
                ExtraDebrisCount = 10,
                SkyLightningBolts = 4
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = ClonePathCatalog.VazBuracoNegro,
                RealityMode = SkillLegendaryRealityMode.SingularityMirror,
                LegendaryTitlePt = "Singularidade: Horizonte de Eventos Duplo",
                LegendaryTitleEn = "Singularity: Dual Event Horizon",
                EffectSummaryPt = "Abre um segundo buraco negro espelhado que dobra a luz e arranca fragmentos do solo.",
                EffectSummaryEn = "Opens a mirrored second black hole bending light and tearing terrain shards skyward.",
                RealityEffectTagPt = "Singularidade · Luz Distorcida",
                RealityEffectTagEn = "Singularity · Bent Light",
                AccentHex = "#FF4088",
                SecondaryHex = "#9B5CFF",
                ExtraStage1TitlePt = "Horizonte de Acreção Supremo",
                ExtraStage1TitleEn = "Supreme Accretion Horizon",
                ExtraStage1ArtKey = "stage_legendary_cosmic_singularity",
                ExtraStage2TitlePt = "Ruptura Prismática do Vazio",
                ExtraStage2TitleEn = "Prismatic Void Rupture",
                ExtraStage2ArtKey = "stage_abyssal_prism_rift",
                GravityScale = 2.6f,
                ChromaticBoost = 0.030f,
                RefractionBoost = 0.105f,
                CameraFovSurge = 4.6f,
                ExtraDebrisCount = 10,
                SkyLightningBolts = 3
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = ClonePathCatalog.VazColapsoApocalipse,
                RealityMode = SkillLegendaryRealityMode.QuantumCollapse,
                LegendaryTitlePt = "Eclipse do Buraco Negro: Fim dos Sóis",
                LegendaryTitleEn = "Black Hole Eclipse: End of Suns",
                EffectSummaryPt = "Eclipsa o céu inteiro em coroa obsidiana e detona o vácuo quântico em cascata.",
                EffectSummaryEn = "Eclipses the entire sky into an obsidian corona and cascades quantum vacuum blasts.",
                RealityEffectTagPt = "Eclipse Abissal · Colapso Quântico",
                RealityEffectTagEn = "Abyssal Eclipse · Quantum Collapse",
                AccentHex = "#FF3366",
                SecondaryHex = "#FFD86B",
                ExtraStage1TitlePt = "Coroa do Eclipse Negro",
                ExtraStage1TitleEn = "Dark Eclipse Corona",
                ExtraStage1ArtKey = "stage_legendary_celestial_eclipse",
                ExtraStage2TitlePt = "Implosão da Singularidade",
                ExtraStage2TitleEn = "Singularity Implosion",
                ExtraStage2ArtKey = "stage_legendary_cosmic_singularity",
                GravityScale = 3.0f,
                ChromaticBoost = 0.034f,
                RefractionBoost = 0.115f,
                CameraFovSurge = 5.0f,
                ExtraDebrisCount = 10,
                SkyLightningBolts = 4
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = ClonePathCatalog.SolMantoSolar,
                RealityMode = SkillLegendaryRealityMode.AstralSupernova,
                LegendaryTitlePt = "Manto Solar: Asas da Fênix Cósmica",
                LegendaryTitleEn = "Solar Mantle: Wings of the Cosmic Phoenix",
                EffectSummaryPt = "Desdobra asas solares incandescentes e consagra toda a área sob um eclipse dourado.",
                EffectSummaryEn = "Unfurls incandescent solar wings and sanctifies the arena under a golden eclipse.",
                RealityEffectTagPt = "Supernova · Asas Solares",
                RealityEffectTagEn = "Supernova · Solar Wings",
                AccentHex = "#FFB838",
                SecondaryHex = "#FFF3A8",
                ExtraStage1TitlePt = "Abertura das Asas de Fênix",
                ExtraStage1TitleEn = "Phoenix Wings Unfurl",
                ExtraStage1ArtKey = "stage_solar_phoenix_wings",
                ExtraStage2TitlePt = "Eclipse Dourado Consagrado",
                ExtraStage2TitleEn = "Consecrated Golden Eclipse",
                ExtraStage2ArtKey = "stage_legendary_celestial_eclipse",
                GravityScale = -0.9f,
                ChromaticBoost = 0.020f,
                RefractionBoost = 0.075f,
                CameraFovSurge = 4.0f,
                ExtraDebrisCount = 8,
                SkyLightningBolts = 2
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = ClonePathCatalog.SolSupernovaEterna,
                RealityMode = SkillLegendaryRealityMode.CelestialEclipse,
                LegendaryTitlePt = "Supernova Eterna: Nascimento de Estrela",
                LegendaryTitleEn = "Eternal Supernova: Birth of a Star",
                EffectSummaryPt = "Concentra toda a luz do horizonte em um eclipse dourado seguido de explosão prismática.",
                EffectSummaryEn = "Draws horizon light into a golden eclipse followed by a prismatic detonation.",
                RealityEffectTagPt = "Eclipse Solar · Ruptura Estelar",
                RealityEffectTagEn = "Solar Eclipse · Stellar Rupture",
                AccentHex = "#FFD859",
                SecondaryHex = "#FF7A29",
                ExtraStage1TitlePt = "Alvorada do Eclipse Supremo",
                ExtraStage1TitleEn = "Dawn of the Supreme Eclipse",
                ExtraStage1ArtKey = "stage_legendary_celestial_eclipse",
                ExtraStage2TitlePt = "Fênix da Supernova",
                ExtraStage2TitleEn = "Supernova Phoenix",
                ExtraStage2ArtKey = "stage_solar_phoenix_wings",
                GravityScale = -1.4f,
                ChromaticBoost = 0.026f,
                RefractionBoost = 0.095f,
                CameraFovSurge = 4.6f,
                ExtraDebrisCount = 10,
                SkyLightningBolts = 3
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = "leg_orl_phantom_iaido",
                RealityMode = SkillLegendaryRealityMode.DimensionalPrism,
                LegendaryTitlePt = "Iaido Fantasma: Tempestade das Mil Lâminas",
                LegendaryTitleEn = "Phantom Iaido: Thousand-Blade Tempest",
                EffectSummaryPt = "Suspende a luz em lâminas astrais orbitais que fatiam o próprio tecido dimensional.",
                EffectSummaryEn = "Suspends light into orbiting astral blades slicing through dimensional fabric.",
                RealityEffectTagPt = "Lâminas Astrais · Corte Prismático",
                RealityEffectTagEn = "Astral Blades · Prismatic Cut",
                AccentHex = "#5CE8FF",
                SecondaryHex = "#FFD86B",
                ExtraStage1TitlePt = "Círculo das Mil Lâminas",
                ExtraStage1TitleEn = "Circle of a Thousand Blades",
                ExtraStage1ArtKey = "stage_astral_blade_tempest",
                ExtraStage2TitlePt = "Bainha da Realidade Partida",
                ExtraStage2TitleEn = "Sheath of Split Reality",
                ExtraStage2ArtKey = "stage_legendary_reality_fracture",
                GravityScale = -0.6f,
                ChromaticBoost = 0.028f,
                RefractionBoost = 0.090f,
                CameraFovSurge = 4.0f,
                ExtraDebrisCount = 8,
                SkyLightningBolts = 2
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = "leg_orl_rift_dominion",
                RealityMode = SkillLegendaryRealityMode.RealityFracture,
                LegendaryTitlePt = "Domínio da Fenda: Soberania do Abismo",
                LegendaryTitleEn = "Rift Dominion: Abyssal Sovereignty",
                EffectSummaryPt = "Rasga múltiplos portais prismáticos enquanto espadas astrais circundam o campo.",
                EffectSummaryEn = "Tears multiple prismatic portals as astral swords encircle the field.",
                RealityEffectTagPt = "Fenda Prismática · Soberania",
                RealityEffectTagEn = "Prismatic Rift · Sovereignty",
                AccentHex = "#B45EFF",
                SecondaryHex = "#48F0FF",
                ExtraStage1TitlePt = "Tríade de Fendas Abissais",
                ExtraStage1TitleEn = "Triad of Abyssal Rifts",
                ExtraStage1ArtKey = "stage_abyssal_prism_rift",
                ExtraStage2TitlePt = "Juízo da Tempestade de Lâminas",
                ExtraStage2TitleEn = "Blade Tempest Judgment",
                ExtraStage2ArtKey = "stage_astral_blade_tempest",
                GravityScale = -1.25f,
                ChromaticBoost = 0.030f,
                RefractionBoost = 0.10f,
                CameraFovSurge = 4.4f,
                ExtraDebrisCount = 10,
                SkyLightningBolts = 3
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = "anu_singularidade_soberana",
                RealityMode = SkillLegendaryRealityMode.CelestialEclipse,
                LegendaryTitlePt = "Singularidade Soberana: Coroa de ANU",
                LegendaryTitleEn = "Sovereign Singularity: Crown of ANU",
                EffectSummaryPt = "Funde a singularidade cósmica ao eclipse dourado de ANU com raios fractais do zênite.",
                EffectSummaryEn = "Fuses cosmic singularity with the golden eclipse of ANU and zenith fractal bolts.",
                RealityEffectTagPt = "Coroa de ANU · Realidade Reescrita",
                RealityEffectTagEn = "Crown of ANU · Reality Rewritten",
                AccentHex = "#FFD859",
                SecondaryHex = "#3CF0FF",
                ExtraStage1TitlePt = "Singularidade da Linhagem",
                ExtraStage1TitleEn = "Lineage Singularity",
                ExtraStage1ArtKey = "stage_legendary_cosmic_singularity",
                ExtraStage2TitlePt = "Eclipse Soberano de ANU",
                ExtraStage2TitleEn = "Sovereign Eclipse of ANU",
                ExtraStage2ArtKey = "stage_legendary_celestial_eclipse",
                GravityScale = -1.75f,
                ChromaticBoost = 0.034f,
                RefractionBoost = 0.115f,
                CameraFovSurge = 5.0f,
                ExtraDebrisCount = 10,
                SkyLightningBolts = 4
            });

            Add(new SkillLegendaryModeProfile
            {
                SkillId = "nuc_big_bang",
                RealityMode = SkillLegendaryRealityMode.AstralSupernova,
                LegendaryTitlePt = "Plenitude Cósmica: Segundo Big Bang",
                LegendaryTitleEn = "Cosmic Plenitude: Second Big Bang",
                EffectSummaryPt = "Recria o instante da origem universal com expansão gravitacional e estilhaços estelares.",
                EffectSummaryEn = "Recreates the moment of universal origin with gravitational expansion and star shards.",
                RealityEffectTagPt = "Gênese Cósmica · Big Bang",
                RealityEffectTagEn = "Cosmic Genesis · Big Bang",
                AccentHex = "#FFF1B8",
                SecondaryHex = "#48D8FF",
                ExtraStage1TitlePt = "Compressão Primordial",
                ExtraStage1TitleEn = "Primordial Compression",
                ExtraStage1ArtKey = "stage_legendary_cosmic_singularity",
                ExtraStage2TitlePt = "Expansão do Cosmos",
                ExtraStage2TitleEn = "Cosmic Expansion",
                ExtraStage2ArtKey = "stage_legendary_reality_fracture",
                GravityScale = -2.0f,
                ChromaticBoost = 0.036f,
                RefractionBoost = 0.12f,
                CameraFovSurge = 5.2f,
                ExtraDebrisCount = 10,
                SkyLightningBolts = 4
            });
        }

        private static SkillLegendaryModeProfile BuildArchetypeFallback(
            string skillId,
            SkillTreeNodeDefinition node,
            string fallbackTitlePt = null,
            string fallbackTitleEn = null)
        {
            string id = (skillId ?? "").ToLowerInvariant();
            string basePt = node != null && !string.IsNullOrEmpty(node.TitlePt)
                ? node.TitlePt
                : (!string.IsNullOrEmpty(fallbackTitlePt) ? fallbackTitlePt : skillId);
            string baseEn = node != null && !string.IsNullOrEmpty(node.TitleEn)
                ? node.TitleEn
                : (!string.IsNullOrEmpty(fallbackTitleEn) ? fallbackTitleEn : basePt);

            if (id.StartsWith("cro_") || id.StartsWith("ora_") || id.StartsWith("ete_"))
            {
                return Make(skillId, SkillLegendaryRealityMode.TimeEchoLoop,
                    $"{basePt}: Eco Eterno", $"{baseEn}: Eternal Echo",
                    "Distorce o relógio cósmico e projeta ecos temporais prismáticos.",
                    "Warps the cosmic clock and projects prismatic temporal echoes.",
                    "Dobra Temporal · Eco Eterno", "Time Warp · Eternal Echo",
                    "#FFD86B", "#62E8FF",
                    "Fratura do Astrolábio", "Astrolabe Fracture", "stage_legendary_chrono_shatter",
                    "Eco da Realidade", "Reality Echo", "stage_legendary_reality_fracture",
                    -0.85f, 8, 2);
            }
            if (id.StartsWith("vaz_") || id.StartsWith("cav_") || id.StartsWith("leg_beo_") || id.StartsWith("leg_gem_"))
            {
                return Make(skillId, SkillLegendaryRealityMode.SingularityMirror,
                    $"{basePt}: Horizonte Duplo", $"{baseEn}: Dual Horizon",
                    "Invoca uma singularidade espelhada que dobra a luz e rasga o vácuo.",
                    "Summons a mirrored singularity bending light and tearing the void.",
                    "Singularidade · Fenda Abissal", "Singularity · Abyssal Rift",
                    "#FF4A8E", "#9B5CFF",
                    "Acreção da Singularidade", "Singularity Accretion", "stage_legendary_cosmic_singularity",
                    "Ruptura do Vácuo", "Vacuum Rupture", "stage_abyssal_prism_rift",
                    2.2f, 9, 3);
            }
            if (id.StartsWith("sol_") || id.StartsWith("lum_") || id.StartsWith("leg_pal_") || id.StartsWith("leg_rei_"))
            {
                return Make(skillId, SkillLegendaryRealityMode.AstralSupernova,
                    $"{basePt}: Coroa Solar", $"{baseEn}: Solar Crown",
                    "Desdobra asas solares de fênix sob um eclipse dourado sagrado.",
                    "Unfurls solar phoenix wings beneath a sacred golden eclipse.",
                    "Eclipse Solar · Asas de Fênix", "Solar Eclipse · Phoenix Wings",
                    "#FFB838", "#FFF2A6",
                    "Asas da Fênix Astral", "Astral Phoenix Wings", "stage_solar_phoenix_wings",
                    "Eclipse Dourado", "Golden Eclipse", "stage_legendary_celestial_eclipse",
                    -1.1f, 8, 2);
            }
            if (id.StartsWith("ron_") || id.StartsWith("esp_") || id.StartsWith("leg_orl_") || id.StartsWith("leg_cld_") || id.StartsWith("ws_"))
            {
                return Make(skillId, SkillLegendaryRealityMode.DimensionalPrism,
                    $"{basePt}: Tempestade Astral", $"{baseEn}: Astral Tempest",
                    "Multiplica o corte em lâminas astrais orbitais que trincam o espaço.",
                    "Multiplies the strike into orbiting astral blades cracking space.",
                    "Lâminas Astrais · Corte Dimensional", "Astral Blades · Dimensional Cut",
                    "#5CE8FF", "#FFD86B",
                    "Órbita das Lâminas", "Blade Orbit", "stage_astral_blade_tempest",
                    "Espaço Partido", "Split Space", "stage_legendary_reality_fracture",
                    -0.7f, 8, 2);
            }
            if (id.StartsWith("alq_") || id.StartsWith("suc_"))
            {
                return Make(skillId, SkillLegendaryRealityMode.QuantumCollapse,
                    $"{basePt}: Hélice Sobrecarga", $"{baseEn}: Overdrive Helix",
                    "Transmuta a matéria em hélices bio-quânticas e descargas orbitais.",
                    "Transmutes matter into bio-quantum helices and orbital discharges.",
                    "Bio-Quântica · Matéria Alterada", "Bio-Quantum · Altered Matter",
                    "#48FF9C", "#FFD86B",
                    "Reação em Hélice", "Helix Reaction", "stage_bio_alchemy_helix",
                    "Ruptura Prismática", "Prismatic Rupture", "stage_legendary_reality_fracture",
                    -0.9f, 7, 2);
            }
            if (id.StartsWith("sin_") || id.StartsWith("tec_") || id.StartsWith("emi_"))
            {
                return Make(skillId, SkillLegendaryRealityMode.HarmonicOverdrive,
                    $"{basePt}: Coro Infinito", $"{baseEn}: Infinite Choir",
                    "Ressoa ondas celestes harmônicas em toda a arena sob eclipse prismático.",
                    "Resonates celestial harmonic waves across the arena beneath a prismatic eclipse.",
                    "Ressonância Cósmica · Harmonia", "Cosmic Resonance · Harmony",
                    "#FF62C8", "#5CE8FF",
                    "Coro das Esferas", "Choir of Spheres", "stage_harmonic_astral_choir",
                    "Eclipse Harmônico", "Harmonic Eclipse", "stage_legendary_celestial_eclipse",
                    -0.8f, 7, 2);
            }
            if (id.StartsWith("van_") || id.StartsWith("ter_") || id.StartsWith("ati_") || id.StartsWith("lan_") || id.StartsWith("leg_mus_") || id.StartsWith("leg_bal_") || id.StartsWith("leg_mel_"))
            {
                return Make(skillId, SkillLegendaryRealityMode.InvertedCosmos,
                    $"{basePt}: Bastião Orbital", $"{baseEn}: Orbital Bastion",
                    "Ergue monolitos e placas orbitais em gravidade invertida antes do impacto.",
                    "Raises monoliths and orbital plates in inverted gravity before impact.",
                    "Gravidade Invertida · Bastião", "Inverted Gravity · Bastion",
                    "#5CE8FF", "#FF9A44",
                    "Selamento do Bastião Orbital", "Orbital Bastion Seal", "stage_titan_orbital_bastion",
                    "Queda da Realidade", "Reality Impact", "stage_legendary_reality_fracture",
                    -1.45f, 10, 3);
            }
            if (id.StartsWith("psi_") || id.StartsWith("hol_") || id.StartsWith("saq_") || id.StartsWith("arc_"))
            {
                return Make(skillId, SkillLegendaryRealityMode.RealityFracture,
                    $"{basePt}: Fenda da Mente", $"{baseEn}: Rift of the Mind",
                    "Abre fendas prismáticas espelhadas e dobra a percepção cromática.",
                    "Opens mirrored prismatic rifts and bends chromatic perception.",
                    "Fenda Prismática · Ilusão Real", "Prismatic Rift · Real Illusion",
                    "#B468FF", "#48F0FF",
                    "Abertura da Fenda Prismática", "Prismatic Rift Opening", "stage_abyssal_prism_rift",
                    "Estilhaço do Véu", "Veil Shatter", "stage_legendary_reality_fracture",
                    -1.0f, 8, 3);
            }

            // Default (incl. base classes, ANU, Núcleo Primordial, Invocador, Cibermonge, etc.)
            return Make(skillId, SkillLegendaryRealityMode.CelestialEclipse,
                $"{basePt}: Ascensão Lendária", $"{baseEn}: Legendary Ascension",
                "Quebra o limite físico da habilidade com eclipse celeste e fratura prismática.",
                "Breaks the physical limit of the skill with a celestial eclipse and prismatic fracture.",
                "Ascensão · Realidade Fraturada", "Ascension · Fractured Reality",
                "#FFD86B", "#5CE8FF",
                "Ruptura do Eclipse Celeste", "Celestial Eclipse Rupture", "stage_legendary_celestial_eclipse",
                "Fratura Cósmica Final", "Final Cosmic Fracture", "stage_legendary_reality_fracture",
                -1.15f, 8, 2);
        }

        private static SkillLegendaryModeProfile Make(
            string skillId, SkillLegendaryRealityMode mode,
            string titlePt, string titleEn, string summaryPt, string summaryEn,
            string tagPt, string tagEn, string accentHex, string secHex,
            string st1Pt, string st1En, string st1Art,
            string st2Pt, string st2En, string st2Art,
            float grav, int extraDebris, int bolts)
        {
            return new SkillLegendaryModeProfile
            {
                SkillId = skillId,
                RealityMode = mode,
                LegendaryTitlePt = titlePt,
                LegendaryTitleEn = titleEn,
                EffectSummaryPt = summaryPt,
                EffectSummaryEn = summaryEn,
                RealityEffectTagPt = tagPt,
                RealityEffectTagEn = tagEn,
                AccentHex = accentHex,
                SecondaryHex = secHex,
                ExtraStage1TitlePt = st1Pt,
                ExtraStage1TitleEn = st1En,
                ExtraStage1ArtKey = st1Art,
                ExtraStage2TitlePt = st2Pt,
                ExtraStage2TitleEn = st2En,
                ExtraStage2ArtKey = st2Art,
                GravityScale = grav,
                ExtraDebrisCount = extraDebris,
                SkyLightningBolts = bolts
            };
        }
    }
}
