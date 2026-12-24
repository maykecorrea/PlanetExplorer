using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// 50 perfis cinematográficos únicos e artesanais (6 a 7 estágios cada) para todas as habilidades
    /// de classes Arcana e Lendários que antes caíam no auto-registro genérico de AetherChroniclesCatalog.
    /// Zero fallback genérico "stage_weather_celestial_rays": cada habilidade combina as 29 artes mestras,
    /// clima, solo, gravidade e distorção temporal próprios.
    /// </summary>
    public static partial class SkillCinematicsAndUxCatalog
    {
        private static void RegisterExpanded50Profiles()
        {
            void Add6(
                string id, string pt, string en, string ownerPt, SkillUiUxStyle style,
                string hex1, string hex2, string hex3, float dur,
                SkillWeatherMode weather, SkillGroundMode ground, string mainArt, string altArt, string veilArt,
                TemporalDistortionMode tempMode, float gravMul, float localTime, float refr, float chroma,
                float clockAlpha, float desat, int debris, float lift, int slamStage,
                string s1Pt, string s1En, string s2Pt, string s2En, string s3Pt, string s3En,
                string s4Pt, string s4En, string s5Pt, string s5En, string s6Pt, string s6En)
            {
                if (_profiles.ContainsKey(id)) return;
                _profiles[id] = new SkillMasterUxProfile
                {
                    SkillId = id,
                    DisplayNamePt = pt,
                    DisplayNameEn = en,
                    OwnerLabelPt = ownerPt,
                    UiUxStyle = style,
                    PrimaryHex = hex1,
                    SecondaryHex = hex2,
                    TertiaryHex = hex3,
                    TotalDurationSeconds = dur,
                    Environment = MakeEnv(hex1, "#0B1122", 0.14f, 14f, 12f, 0.72f, pt, en, veilArt),
                    Weather = MakeWeather(weather, 0.26f, 0.36f, 0.16f, 1.72f, localTime, pt, en),
                    Ground = MakeGround(ground, mainArt, 4.4f, 2.85f, 0.74f, debris, lift, slamStage, pt, en),
                    TemporalGravity = tempMode == TemporalDistortionMode.None
                        ? NoTemporal()
                        : MakeTemporal(tempMode, gravMul, localTime, refr, chroma, clockAlpha, desat, 0.88f, 0.24f, pt, en),
                    Stages = BuildStages(new[]
                    {
                        (s1Pt, s1En, SkillStageRole.Ignition, mainArt, -1.0f, 0.06f, 1.15f, 0.62f),
                        (s2Pt, s2En, SkillStageRole.GroundSeal, altArt, -0.5f, 0.09f, 1.45f, 0.94f),
                        (s3Pt, s3En, SkillStageRole.AtmosphereShift, veilArt, 0.1f, 0.12f, 1.85f, 1.12f),
                        (s4Pt, s4En, SkillStageRole.VectorCharge, mainArt, 0.7f, 0.18f, 2.30f, 1.30f),
                        (s5Pt, s5En, SkillStageRole.ClimaxRupture, altArt, 2.7f, 0.32f, 3.00f, 1.58f),
                        (s6Pt, s6En, SkillStageRole.HarmonicEcho, veilArt, 0.0f, 0.04f, 0.95f, 1.06f)
                    })
                };
            }

            // Sucateiro (2)
            Add6("suc_magnet_barricade", "Barricada Magnética", "Magnetic Barricade", "Sucateiro", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#3DA8FF", "#FFAA42", "#E6F4FF", 2.05f, SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "stage_titan_orbital_bastion", "stage_ground_storm_circuit", "stage_cyber_phase_glitch",
                TemporalDistortionMode.GravityLiftZeroG, -0.45f, 0.92f, 0.045f, 0.012f, 0.18f, 0.08f, 8, 1.4f, 0,
                "Pulso Indutivo", "Inductive Pulse", "Atração de Sucata", "Scrap Attraction", "Solda de Arco", "Arc Welding",
                "Travamento Magnético", "Magnetic Lock", "Muralha de Placas", "Plate Wall", "Escudo Residual", "Residual Shield");

            Add6("suc_scrap_nova_burst", "Detonação de Sucata", "Scrap Nova Burst", "Sucateiro", SkillUiUxStyle.PlasmaReactorOverload,
                "#FF8A2B", "#42D8FF", "#FFF0C8", 2.10f, SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "stage_ground_magma_fissure", "stage_solar_supernova_corona", "stage_ground_storm_circuit",
                TemporalDistortionMode.HasteOverclock, 1.25f, 1.18f, 0.056f, 0.018f, 0.14f, 0.06f, 12, 2.0f, 5,
                "Sobrecarga do Capacitor", "Capacitor Overload", "Anel de Estilhaços", "Shrapnel Ring", "Faíscas de Cobre", "Copper Sparks",
                "Pressão Crítica", "Critical Pressure", "Nova de Sucata", "Scrap Nova", "Poeira Metálica", "Metallic Dust");

            // Bio-Alquimista (2)
            Add6("alq_cryo_catalyst", "Catalisador Criogênico", "Cryo Catalyst", "Bio-Alquimista", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#4CE8FF", "#6BFFCE", "#FFFFFF", 2.05f, SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.CryoFrostBloom,
                "stage_ground_cryo_bloom", "stage_bio_alchemy_helix", "stage_legendary_reality_fracture",
                TemporalDistortionMode.ChronoFreezeStasis, 0.45f, 0.35f, 0.062f, 0.016f, 0.28f, 0.22f, 8, 1.5f, 5,
                "Destilação Crio", "Cryo Distillation", "Cristalização de Solo", "Floor Crystallization", "Névoa Sub-Zero", "Sub-Zero Mist",
                "Hélice Gelada", "Frozen Helix", "Fratura de Gelo", "Ice Fracture", "Eco Criogênico", "Cryo Echo");

            Add6("alq_mutagen_geyser", "Gêiser Mutagênico", "Mutagen Geyser", "Bio-Alquimista", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#36F27A", "#FFB84D", "#C8FFE0", 2.15f, SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala,
                "stage_bio_alchemy_helix", "stage_ground_bio_spore_pool", "stage_abyssal_prism_rift",
                TemporalDistortionMode.GravityLiftZeroG, -0.85f, 0.88f, 0.058f, 0.015f, 0.20f, 0.14f, 10, 2.2f, 5,
                "Ruptura Celular", "Cellular Rupture", "Hélice Efervescente", "Effervescent Helix", "Vento de Esporos", "Spore Wind",
                "Fervura Alquímica", "Alchemy Boil", "Erupção Mutagênica", "Mutagen Eruption", "Resíduo Bio-Lum", "Bio-Lum Residue");

            // Vanguarda (2)
            Add6("van_aegis_fortress", "Fortaleza Égide", "Aegis Fortress", "Vanguarda", SkillUiUxStyle.TectonicSeismograph,
                "#4AD8FF", "#FFD859", "#F0FAFF", 2.15f, SkillWeatherMode.SeismicDustSquall, SkillGroundMode.OrbitalTargetLock,
                "stage_titan_orbital_bastion", "stage_ground_sacred_cathedral", "stage_harmonic_astral_choir",
                TemporalDistortionMode.GravityLiftZeroG, 1.45f, 0.86f, 0.052f, 0.012f, 0.26f, 0.08f, 10, 1.6f, 0,
                "Ancoragem Pesada", "Heavy Anchor", "Escudo Hexagonal", "Hex Shield", "Cúpula Orbital", "Orbital Dome",
                "Reforço de Placas", "Plate Reinforcement", "Bastião Inabalável", "Unbroken Bastion", "Ressonância de Aço", "Steel Resonance");

            Add6("van_seismic_cataclysm", "Cataclismo Sísmico", "Seismic Cataclysm", "Vanguarda", SkillUiUxStyle.TectonicSeismograph,
                "#FF7B2E", "#F5C747", "#FFF2CE", 2.35f, SkillWeatherMode.SeismicDustSquall, SkillGroundMode.MagmaFissureCracks,
                "stage_ground_magma_fissure", "stage_titan_orbital_bastion", "stage_legendary_reality_fracture",
                TemporalDistortionMode.SingularityCollapse, 2.10f, 0.78f, 0.070f, 0.020f, 0.22f, 0.12f, 16, 2.4f, 5,
                "Impacto Tectônico", "Tectonic Impact", "Fendas em Cascata", "Cascade Fissures", "Onda de Poeira", "Dust Wave",
                "Levitação de Placas", "Plate Levitation", "Cataclismo de Rocha", "Rock Cataclysm", "Acomodação Sísmica", "Seismic Settling");

            // Atirador de Fótons (2)
            Add6("ati_ricochet_salvo", "Salva Ricochete", "Ricochet Salvo", "Atirador de Fótons", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFD859", "#42D8FF", "#FFFFFF", 1.95f, SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.OrbitalTargetLock,
                "stage_orbital_reticle_hud", "stage_kinetic_slash_crescent", "stage_ground_storm_circuit",
                TemporalDistortionMode.HasteOverclock, 1.00f, 1.35f, 0.042f, 0.014f, 0.18f, 0.05f, 6, 1.2f, 5,
                "Cálculo Balístico", "Ballistic Calc", "Espelhos de Fóton", "Photon Mirrors", "Triangulação", "Triangulation",
                "Aceleração de Tiro", "Shot Acceleration", "Chuva de Ricochetes", "Ricochet Volley", "Trilha de Fótons", "Photon Trail");

            Add6("ati_orbital_rail_prism", "Lança Orbital Prismática", "Orbital Rail Prism", "Atirador de Fótons", SkillUiUxStyle.OrbitalBallisticHud,
                "#42F0FF", "#FF54D0", "#FFFFFF", 2.30f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.OrbitalTargetLock,
                "stage_orbital_reticle_hud", "stage_legendary_reality_fracture", "stage_harmonic_astral_choir",
                TemporalDistortionMode.DimensionalPhaseRift, -0.40f, 0.80f, 0.075f, 0.026f, 0.24f, 0.10f, 10, 1.8f, 5,
                "Mira Satelital", "Satellite Lock", "Prisma em Alinhamento", "Prism Alignment", "Aurora Ionizada", "Ionized Aurora",
                "Carga de Trilho", "Rail Charge", "Feixe Prismático", "Prismatic Beam", "Eco de Refração", "Refraction Echo");

            // Saqueador (2)
            Add6("saq_mirage_feint", "Finta de Miragem", "Mirage Feint", "Saqueador", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#3CF0FF", "#FFD859", "#E0FCFF", 1.90f, SkillWeatherMode.BarometricWindVortex, SkillGroundMode.CyberHoloMatrix,
                "stage_cyber_phase_glitch", "stage_astral_blade_tempest", "stage_abyssal_prism_rift",
                TemporalDistortionMode.DimensionalPhaseRift, -0.30f, 1.15f, 0.058f, 0.022f, 0.22f, 0.14f, 6, 1.3f, 5,
                "Duplicação de Eco", "Echo Split", "Passo de Fumaça", "Smoke Step", "Deslizamento Fase", "Phase Slip",
                "Armação das Adagas", "Dagger Setup", "Corte de Miragem", "Mirage Cut", "Dissipação Ciana", "Cyan Dissipation");

            Add6("saq_vault_breaker", "Arrombador Dimensional", "Vault Breaker", "Saqueador", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#FF9E2C", "#FFD859", "#FFE6B8", 2.15f, SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.CyberHoloMatrix,
                "stage_titan_orbital_bastion", "stage_legendary_reality_fracture", "stage_cyber_phase_glitch",
                TemporalDistortionMode.SingularityCollapse, 1.60f, 0.85f, 0.068f, 0.020f, 0.20f, 0.12f, 12, 1.9f, 5,
                "Perfuração do Selo", "Seal Drilling", "Trava Hexagonal", "Hex Lock", "Fagulhas de Ruptura", "Breach Sparks",
                "Sobrecarga da Manopla", "Gauntlet Overload", "Quebra do Cofre", "Vault Shatter", "Estilhaços de Ouro", "Gold Shards");

            // Arcanista (1)
            Add6("arc_antimatter_collapse", "Colapso de Antimatéria", "Antimatter Collapse", "Arcanista", SkillUiUxStyle.PlasmaReactorOverload,
                "#FF6E2C", "#9B48FF", "#FFFFFF", 2.40f, SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.GravitySingularityWell,
                "stage_legendary_cosmic_singularity", "stage_solar_supernova_corona", "stage_abyssal_prism_rift",
                TemporalDistortionMode.SingularityCollapse, 2.40f, 0.55f, 0.095f, 0.030f, 0.40f, 0.24f, 14, 2.4f, 5,
                "Núcleo Antipróton", "Antiproton Core", "Anel de Aniquilação", "Annihilation Ring", "Colapso Escuro", "Dark Collapse",
                "Fusão Inversa", "Inverse Fusion", "Detonação Antimatter", "Antimatter Blast", "Cinza Cósmica", "Cosmic Ash");

            // Psiônico (2)
            Add6("psi_resonance_shatter", "Estilhaço Ressonante", "Resonance Shatter", "Psiônico", SkillUiUxStyle.PsionicMindEye,
                "#B45EFF", "#FF6EB4", "#F8ECFF", 2.05f, SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.PsionicSynapseWeb,
                "stage_psionic_mind_iris", "stage_legendary_reality_fracture", "stage_harmonic_astral_choir",
                TemporalDistortionMode.MicroTimeDilate, 0.70f, 0.74f, 0.066f, 0.024f, 0.28f, 0.20f, 8, 1.6f, 5,
                "Foco da Íris", "Iris Focus", "Teia Ressonante", "Resonant Web", "Onda Violeta", "Violet Wave",
                "Tensão Neural", "Neural Tension", "Estilhaço Psíquico", "Psychic Shatter", "Eco Mental", "Mind Echo");

            Add6("psi_astral_singularity", "Singularidade Astral", "Astral Singularity", "Psiônico", SkillUiUxStyle.PsionicMindEye,
                "#C258FF", "#48E8FF", "#FFFFFF", 2.35f, SkillWeatherMode.GravityPressureSquall, SkillGroundMode.GravitySingularityWell,
                "stage_legendary_cosmic_singularity", "stage_psionic_mind_iris", "stage_abyssal_prism_rift",
                TemporalDistortionMode.SingularityCollapse, -1.15f, 0.58f, 0.090f, 0.028f, 0.44f, 0.28f, 12, 2.5f, 5,
                "Olho do Vazio", "Void Eye", "Atração Mental", "Mind Pull", "Espiral Astral", "Astral Spiral",
                "Compressão de Éter", "Aether Squeeze", "Implosão Astral", "Astral Implosion", "Aura Violeta", "Violet Aura");

            // Cronomante (2)
            Add6("cro_time_barrier", "Barreira Cronométrica", "Chronometric Barrier", "Cronomante", SkillUiUxStyle.ChronoAstrolabeDial,
                "#FFD95A", "#5CE8FF", "#FFFFFF", 2.20f, SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.ChronoAstrolabeDial,
                "stage_legendary_chrono_shatter", "stage_titan_orbital_bastion", "stage_chrono_astrolabe_ring",
                TemporalDistortionMode.ChronoFreezeStasis, 0.0f, 0.20f, 0.072f, 0.020f, 0.72f, 0.28f, 8, 1.7f, 0,
                "Invocação do Domo", "Dome Call", "Malha Cronométrica", "Chrono Mesh", "Tempo Suspenso", "Suspended Time",
                "Reforço de Relógio", "Clock Brace", "Selo Inviolável", "Inviolable Seal", "Eco de Areia", "Sand Echo");

            Add6("cro_gravity_inversion", "Inversão Gravitacional", "Gravity Inversion", "Cronomante", SkillUiUxStyle.ChronoAstrolabeDial,
                "#A26BFF", "#FFD95A", "#E8F0FF", 2.40f, SkillWeatherMode.GravityPressureSquall, SkillGroundMode.AntiGravityLevitatingDebris,
                "stage_gravity_lensing_vortex", "stage_legendary_reality_fracture", "stage_legendary_chrono_shatter",
                TemporalDistortionMode.GravityLiftZeroG, -2.0f, 0.65f, 0.095f, 0.026f, 0.60f, 0.20f, 18, 3.0f, 5,
                "Quebra de Vetor G", "G-Vector Break", "Levitação Geral", "Full Levitation", "Chuva Invertida", "Inverted Rain",
                "Apogeu Zero-G", "Zero-G Apogee", "Esmagamento Inverso", "Inverse Slam", "Aterrissagem", "Landing");

            // Terraformador (2)
            Add6("ter_magma_vent", "Chaminé Magmática", "Magma Vent", "Terraformador", SkillUiUxStyle.TectonicSeismograph,
                "#FF661A", "#FFD24A", "#FFEED0", 2.15f, SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "stage_ground_magma_fissure", "stage_solar_supernova_corona", "stage_titan_orbital_bastion",
                TemporalDistortionMode.GravityLiftZeroG, -0.50f, 0.90f, 0.055f, 0.015f, 0.14f, 0.06f, 14, 2.2f, 5,
                "Fratura Basáltica", "Basalt Fracture", "Poço de Lava", "Lava Well", "Cinzas Quentes", "Hot Ash",
                "Pressão Subterrânea", "Deep Pressure", "Gêiser de Magma", "Magma Geyser", "Crosta Fumegante", "Smoking Crust");

            Add6("ter_zero_g_crystal_bloom", "Florescência Zero-G", "Zero-G Crystal Bloom", "Terraformador", SkillUiUxStyle.TectonicSeismograph,
                "#2EE898", "#B478FF", "#E8FFF6", 2.30f, SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.GenesisCrystalRoots,
                "stage_genesis_crystal_roots", "stage_ground_cryo_bloom", "stage_abyssal_prism_rift",
                TemporalDistortionMode.GravityLiftZeroG, -1.20f, 0.72f, 0.072f, 0.020f, 0.30f, 0.10f, 12, 2.6f, 5,
                "Semente de Quartzo", "Quartz Seed", "Raízes Cristalinas", "Crystal Roots", "Poeira Antigravidade", "Anti-G Dust",
                "Desabrochar Astral", "Astral Bloom", "Explosão de Monólitos", "Monolith Burst", "Jardim Suspenso", "Floating Garden");

            // Lançador Orbital (2)
            Add6("lan_sonic_dive", "Mergulho Sônico", "Sonic Dive", "Lançador Orbital", SkillUiUxStyle.OrbitalBallisticHud,
                "#42D8FF", "#FFD859", "#FFFFFF", 2.00f, SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "stage_orbital_reticle_hud", "stage_kinetic_slash_crescent", "stage_titan_orbital_bastion",
                TemporalDistortionMode.HasteOverclock, 1.80f, 1.25f, 0.062f, 0.018f, 0.18f, 0.06f, 12, 1.6f, 5,
                "Ascensão Orbital", "Orbital Ascent", "Mira de Queda", "Drop Lock", "Cone de Mach", "Mach Cone",
                "Descida Supersônica", "Supersonic Drop", "Cratera Sônica", "Sonic Crater", "Onda de Choque", "Shockwave");

            Add6("lan_hypervelocity_lance", "Lança Hipercinética", "Hypervelocity Lance", "Lançador Orbital", SkillUiUxStyle.OrbitalBallisticHud,
                "#4CE8FF", "#7B8CFF", "#FFFFFF", 2.15f, SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.OrbitalTargetLock,
                "stage_orbital_reticle_hud", "stage_astral_blade_tempest", "stage_legendary_reality_fracture",
                TemporalDistortionMode.HasteOverclock, 1.40f, 1.40f, 0.070f, 0.022f, 0.22f, 0.08f, 10, 1.9f, 5,
                "Propulsor Ativado", "Thruster Engaged", "Trilho de Luz", "Light Rail", "Plasma Ionizado", "Ion Plasma",
                "Aceleração Extrema", "Extreme Thrust", "Perfuração Orbital", "Orbital Pierce", "Rastro de Estrelas", "Star Wake");

            // Emissário (2)
            Add6("emi_harmonic_decree", "Decreto Harmônico", "Harmonic Decree", "Emissário", SkillUiUxStyle.NeonSynthEqualizer,
                "#FFD86B", "#52F0FF", "#FFFFFF", 2.15f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "stage_harmonic_astral_choir", "stage_harmonic_neon_wave", "stage_legendary_celestial_eclipse",
                TemporalDistortionMode.MicroTimeDilate, 0.85f, 0.90f, 0.048f, 0.014f, 0.28f, 0.06f, 6, 1.2f, 0,
                "Sino Cósmico", "Cosmic Bell", "Anéis de Decreto", "Decree Rings", "Voz Aurora", "Aurora Voice",
                "Ressonar Harmônico", "Harmonic Ring", "Selo da Ordem", "Order Seal", "Paz Astral", "Astral Peace");

            Add6("emi_sovereign_aegis", "Égide Diplomática", "Sovereign Aegis", "Emissário", SkillUiUxStyle.SolarCathedralHalo,
                "#FFE27A", "#68E8FF", "#FFFFFF", 2.20f, SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "stage_titan_orbital_bastion", "stage_harmonic_astral_choir", "stage_legendary_celestial_eclipse",
                TemporalDistortionMode.GravityLiftZeroG, -0.35f, 0.88f, 0.044f, 0.012f, 0.30f, 0.05f, 8, 1.4f, 0,
                "Brasão da Égide", "Aegis Crest", "Catedral Dourada", "Golden Cathedral", "Véu de Luz", "Light Veil",
                "Pacto de Proteção", "Ward Pact", "Aegis Soberana", "Sovereign Aegis", "Brilho Sereno", "Serene Glow");

            // Espectro de Fase (2)
            Add6("esp_phase_decoy_slash", "Corte da Pós-Imagem", "Phase Decoy Slash", "Espectro de Fase", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#D848FF", "#3CF0FF", "#FFFFFF", 1.95f, SkillWeatherMode.BarometricWindVortex, SkillGroundMode.CyberHoloMatrix,
                "stage_cyber_phase_glitch", "stage_kinetic_slash_crescent", "stage_abyssal_prism_rift",
                TemporalDistortionMode.DimensionalPhaseRift, -0.30f, 1.10f, 0.064f, 0.024f, 0.24f, 0.14f, 6, 1.2f, 5,
                "Clonagem de Fase", "Phase Cloning", "Círculo de Glitches", "Glitch Circle", "Troca Espectral", "Spectral Swap",
                "Corte em X", "Cross Slash", "Impacto Pós-Imagem", "Afterimage Hit", "Rastro Violeta", "Violet Trail");

            Add6("esp_wormhole_ambush", "Emboscada de Buraco de Minhoca", "Wormhole Ambush", "Espectro de Fase", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#42F0FF", "#9B48FF", "#FFFFFF", 2.15f, SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.ConstellationPortal,
                "stage_abyssal_prism_rift", "stage_legendary_cosmic_singularity", "stage_cyber_phase_glitch",
                TemporalDistortionMode.DimensionalPhaseRift, -0.80f, 0.80f, 0.082f, 0.026f, 0.34f, 0.20f, 9, 1.8f, 5,
                "Abertura do Túnel", "Tunnel Open", "Portal Gêmeo", "Twin Portal", "Horizonte de Salto", "Warp Horizon",
                "Aparição Sombria", "Shadow Arrival", "Execução Quântica", "Quantum Strike", "Fechamento do Portal", "Portal Close");

            // Oráculo Quântico (1)
            Add6("ora_chrono_rewind_strike", "Golpe do Eco Rebobinado", "Chrono Rewind Strike", "Oráculo Quântico", SkillUiUxStyle.ChronoAstrolabeDial,
                "#FFD86B", "#3CF0FF", "#FFFFFF", 2.25f, SkillWeatherMode.ChronoRainReverseUpward, SkillGroundMode.ChronoAstrolabeDial,
                "stage_legendary_chrono_shatter", "stage_astral_blade_tempest", "stage_chrono_astrolabe_ring",
                TemporalDistortionMode.TimeRewindReverse, -0.90f, -1.0f, 0.085f, 0.024f, 0.78f, 0.22f, 10, 2.0f, 5,
                "Marcador Temporal", "Time Marker", "Ampulheta Inversa", "Reverse Hourglass", "Chuva Rebobinada", "Rewound Rain",
                "Lâmina do Passado", "Past Blade", "Duplo Golpe Eco", "Double Echo Strike", "Restauração do Fio", "Thread Restore");

            // Sintetizador (2)
            Add6("sin_sonic_crescendo", "Crescendo Sônico", "Sonic Crescendo", "Sintetizador", SkillUiUxStyle.NeonSynthEqualizer,
                "#FF42B8", "#38F2FF", "#FFFFFF", 2.05f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "stage_harmonic_neon_wave", "stage_legendary_reality_fracture", "stage_harmonic_astral_choir",
                TemporalDistortionMode.HasteOverclock, 0.90f, 1.22f, 0.056f, 0.024f, 0.20f, 0.08f, 8, 1.5f, 5,
                "Nota Inicial", "Opening Note", "Ondas no Solo", "Floor Waves", "Ressonância Neon", "Neon Resonance",
                "Pico de Frequência", "Frequency Peak", "Ruptura Sônica", "Sonic Rupture", "Reverberação", "Reverb");

            Add6("sin_celestial_choir", "Coro Celestial", "Celestial Choir", "Sintetizador", SkillUiUxStyle.NeonSynthEqualizer,
                "#FFE27A", "#68E8FF", "#FFF9E6", 2.30f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose,
                "stage_harmonic_astral_choir", "stage_legendary_celestial_eclipse", "stage_harmonic_neon_wave",
                TemporalDistortionMode.GravityLiftZeroG, -0.60f, 0.85f, 0.052f, 0.015f, 0.32f, 0.04f, 8, 1.6f, 0,
                "Primeira Oitava", "First Octave", "Catedral de Som", "Sound Cathedral", "Aurora Dourada", "Golden Aurora",
                "Harmonia Plena", "Full Harmony", "Coro das Estrelas", "Starlight Choir", "Eco Celeste", "Celestial Echo");

            // Tecelã Neon (2)
            Add6("tec_prism_pirouette", "Pirueta Prismática", "Prism Pirouette", "Tecelã Neon", SkillUiUxStyle.NeonSynthEqualizer,
                "#FF54D0", "#3CF0FF", "#FFD86B", 2.05f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "stage_legendary_reality_fracture", "stage_harmonic_neon_wave", "stage_astral_blade_tempest",
                TemporalDistortionMode.HasteOverclock, -0.45f, 1.20f, 0.068f, 0.028f, 0.24f, 0.06f, 8, 1.4f, 5,
                "Giro Inicial", "Opening Spin", "Espiral Cromática", "Chromatic Spiral", "Feixes de Prisma", "Prism Beams",
                "Vórtice de Seda", "Silk Vortex", "Explosão Arco-Íris", "Rainbow Burst", "Pólen de Luz", "Light Pollen");

            Add6("tec_tidal_veil", "Véu da Maré Astral", "Tidal Veil", "Tecelã Neon", SkillUiUxStyle.NeonSynthEqualizer,
                "#3CE8E0", "#82B8FF", "#E8FFFF", 2.15f, SkillWeatherMode.TidalRainDownpour, SkillGroundMode.HarmonicNeonRings,
                "stage_harmonic_astral_choir", "stage_ground_cryo_bloom", "stage_harmonic_neon_wave",
                TemporalDistortionMode.MicroTimeDilate, 0.65f, 0.82f, 0.056f, 0.014f, 0.28f, 0.08f, 6, 1.3f, 0,
                "Maré Nascente", "Rising Tide", "Espuma Estelar", "Star Foam", "Chuva Biolum", "Biolum Rain",
                "Manto de Água", "Water Mantle", "Quebra da Onda", "Wave Crest", "Brilho Lunar", "Moonlit Shimmer");

            // Holográfico (2)
            Add6("hol_hardlight_bulwark", "Baluarte de Luz Sólida", "Hardlight Bulwark", "Holográfico", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#24F0FF", "#9D4EDD", "#E6FDFF", 2.10f, SkillWeatherMode.BarometricWindVortex, SkillGroundMode.CyberHoloMatrix,
                "stage_titan_orbital_bastion", "stage_cyber_phase_glitch", "stage_orbital_reticle_hud",
                TemporalDistortionMode.MicroTimeDilate, 0.90f, 0.90f, 0.054f, 0.018f, 0.26f, 0.08f, 6, 1.1f, 0,
                "Projeção Hexagonal", "Hex Projection", "Base Holográfica", "Holo Base", "Malha Scanline", "Scanline Mesh",
                "Solidificação", "Solidification", "Escudo de Luz Sólida", "Hardlight Shield", "Brilho Digital", "Digital Glow");

            Add6("hol_prism_refraction", "Refração Prismática", "Prism Refraction", "Holográfico", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#3CF0FF", "#FF54D0", "#FFD86B", 2.10f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "stage_legendary_reality_fracture", "stage_abyssal_prism_rift", "stage_cyber_phase_glitch",
                TemporalDistortionMode.DimensionalPhaseRift, -0.35f, 0.95f, 0.082f, 0.032f, 0.28f, 0.10f, 8, 1.5f, 5,
                "Prisma Ativo", "Prism Online", "Separação RGB", "RGB Split", "Reflexo Infinito", "Infinite Mirror",
                "Foco Espectral", "Spectral Focus", "Disparo Refratado", "Refracted Blast", "Dissipação Prism", "Prism Fade");

            // Cavaleiro do Vazio (2)
            Add6("cav_abyssal_crescent", "Crescente do Portal Abissal", "Abyssal Crescent", "Cavaleiro do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#E01E5A", "#7A28FF", "#1E0628", 2.15f, SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "stage_abyssal_prism_rift", "stage_kinetic_slash_crescent", "stage_ground_void_abyss_rift",
                TemporalDistortionMode.DimensionalPhaseRift, 1.35f, 0.78f, 0.072f, 0.024f, 0.28f, 0.20f, 10, 1.8f, 5,
                "Fenda Rubra", "Crimson Rift", "Trilha do Abismo", "Abyss Trail", "Eclipse Cortante", "Cutting Eclipse",
                "Arco do Portal", "Portal Arc", "Crescente Abissal", "Abyssal Crescent", "Eco de Sombra", "Shadow Echo");

            Add6("cav_singularity_fold", "Dobra de Singularidade", "Singularity Fold", "Cavaleiro do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#D91E4B", "#9B48FF", "#FFD86B", 2.35f, SkillWeatherMode.GravityPressureSquall, SkillGroundMode.GravitySingularityWell,
                "stage_legendary_cosmic_singularity", "stage_abyssal_prism_rift", "stage_gravity_lensing_vortex",
                TemporalDistortionMode.SingularityCollapse, 2.35f, 0.56f, 0.095f, 0.030f, 0.42f, 0.28f, 14, 2.5f, 5,
                "Dobra Inicial", "Initial Fold", "Acreção Escura", "Dark Accretion", "Lenteamento Rubi", "Ruby Lensing",
                "Esfera do Vazio", "Void Sphere", "Fechamento Brutal", "Brutal Collapse", "Pulso Residual", "Residual Pulse");

            // Núcleo Primordial (2)
            Add6("nuc_celestial_ascension", "Ascensão Celestial", "Celestial Ascension", "Núcleo Primordial", SkillUiUxStyle.PrimordialGenesisCrown,
                "#FFF3B8", "#48E8FF", "#FFD859", 2.40f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose,
                "stage_legendary_celestial_eclipse", "stage_solar_phoenix_wings", "stage_harmonic_astral_choir",
                TemporalDistortionMode.GravityLiftZeroG, -1.25f, 0.80f, 0.072f, 0.020f, 0.44f, 0.08f, 10, 2.4f, 0,
                "Despertar dos 7 Cristais", "7-Crystal Awakening", "Rosácea Primordial", "Primordial Rose", "Asas Celestes", "Celestial Wings",
                "Elevação Solar", "Solar Lift", "Coroa Ascendida", "Ascended Crown", "Glória Eterna", "Eternal Glory");

            Add6("nuc_antimatter_orbit", "Órbita de Antimatéria", "Antimatter Orbit", "Núcleo Primordial", SkillUiUxStyle.PrimordialGenesisCrown,
                "#A26BFF", "#48F0FF", "#FFF6C8", 2.30f, SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.GravitySingularityWell,
                "stage_legendary_cosmic_singularity", "stage_harmonic_astral_choir", "stage_legendary_reality_fracture",
                TemporalDistortionMode.SingularityCollapse, -0.80f, 0.72f, 0.088f, 0.026f, 0.36f, 0.16f, 12, 2.3f, 5,
                "Anéis Orbitais", "Orbital Rings", "Núcleo Bicolor", "Bicolor Core", "Aurora Ionizada", "Ionized Aurora",
                "Ressonância Quântica", "Quantum Resonance", "Explosão Tripla", "Triple Blast", "Pó de Estrelas", "Stardust");

            // Lendários (16)
            Add6("leg_pal_solar_bastion", "Bastião da Aurora", "Solar Bastion", "Seraphina", SkillUiUxStyle.SolarCathedralHalo,
                "#FFE066", "#7AE8FF", "#FFFFFF", 2.25f, SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "stage_titan_orbital_bastion", "stage_legendary_celestial_eclipse", "stage_harmonic_astral_choir",
                TemporalDistortionMode.GravityLiftZeroG, -0.35f, 0.88f, 0.052f, 0.014f, 0.32f, 0.06f, 8, 1.5f, 0,
                "Escudo da Aurora", "Dawn Shield", "Catedral Dourada", "Golden Cathedral", "Raios do Zênite", "Zenith Rays",
                "Selamento Seráfico", "Seraph Seal", "Bastião Solar", "Solar Bastion", "Aura Protetora", "Ward Aura");

            Add6("leg_pal_seraph_ascension", "Ascensão Seráfica", "Seraph Ascension", "Seraphina", SkillUiUxStyle.SolarCathedralHalo,
                "#FFF0A8", "#FFB838", "#FFFFFF", 2.50f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose,
                "stage_solar_phoenix_wings", "stage_legendary_celestial_eclipse", "stage_harmonic_astral_choir",
                TemporalDistortionMode.GravityLiftZeroG, -1.35f, 0.78f, 0.078f, 0.020f, 0.44f, 0.08f, 12, 2.5f, 5,
                "Abertura das Seis Asas", "Six Wings Unfurl", "Altar no Solo", "Floor Altar", "Eclipse Seráfico", "Seraph Eclipse",
                "Elevação Divina", "Divine Ascent", "Descida da Glória", "Glory Descent", "Penas de Luz", "Feathers of Light");

            Add6("leg_mus_sonic_snare", "Laço Sônico", "Sonic Snare", "Kael", SkillUiUxStyle.OrbitalBallisticHud,
                "#B45EFF", "#42D8FF", "#FFFFFF", 2.00f, SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.OrbitalTargetLock,
                "stage_harmonic_neon_wave", "stage_orbital_reticle_hud", "stage_cyber_phase_glitch",
                TemporalDistortionMode.ChronoFreezeStasis, 1.50f, 0.40f, 0.058f, 0.018f, 0.28f, 0.16f, 6, 1.1f, 5,
                "Disparo de Rede", "Net Shot", "Trava Harmônica", "Harmonic Lock", "Frequência de Aço", "Steel Frequency",
                "Pulso Constritor", "Constrict Pulse", "Aprisionamento", "Snare Lock", "Vibração Final", "Final Hum");

            Add6("leg_mus_rail_prism", "Railgun Prismático", "Prism Railgun", "Kael", SkillUiUxStyle.OrbitalBallisticHud,
                "#42F0FF", "#FF54D0", "#FFFFFF", 2.30f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.OrbitalTargetLock,
                "stage_orbital_reticle_hud", "stage_legendary_reality_fracture", "stage_abyssal_prism_rift",
                TemporalDistortionMode.HasteOverclock, 1.20f, 1.30f, 0.080f, 0.028f, 0.28f, 0.10f, 10, 1.8f, 5,
                "Mira de Precisão", "Precision Lock", "Alinhamento de Cristais", "Crystal Align", "Fenda de Fótons", "Photon Rift",
                "Descarga de Trilho", "Rail Discharge", "Perfuração Prismática", "Prism Pierce", "Arco Espectral", "Spectral Arc");

            Add6("leg_beo_hex_nullifier", "Nulificador Hexagonal", "Hex Nullifier", "Malakor", SkillUiUxStyle.VoidSingularityHorizon,
                "#D91E4B", "#9B48FF", "#FFF0F6", 2.15f, SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "stage_abyssal_prism_rift", "stage_cyber_phase_glitch", "stage_ground_void_abyss_rift",
                TemporalDistortionMode.DimensionalPhaseRift, 1.20f, 0.72f, 0.068f, 0.024f, 0.34f, 0.24f, 8, 1.5f, 5,
                "Runa Hexagonal", "Hex Rune", "Bloqueio de Éter", "Aether Block", "Eclipse Escuro", "Dark Eclipse",
                "Lâmina Rubra", "Crimson Blade", "Nulificação", "Nullification", "Cinzas Rubras", "Crimson Ash");

            Add6("leg_beo_void_verdict", "Veredito do Vazio", "Void Verdict", "Malakor", SkillUiUxStyle.VoidSingularityHorizon,
                "#FF2A5E", "#6E1AFF", "#FFD86B", 2.40f, SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "stage_legendary_cosmic_singularity", "stage_astral_blade_tempest", "stage_abyssal_prism_rift",
                TemporalDistortionMode.SingularityCollapse, 2.50f, 0.50f, 0.092f, 0.030f, 0.42f, 0.30f, 14, 2.4f, 5,
                "Sentença do Trono", "Throne Sentence", "Fenda de Juízo", "Judgment Rift", "Céu Negro", "Black Sky",
                "Espada Abissal", "Abyssal Sword", "Veredito Final", "Final Verdict", "Rastro do Vazio", "Void Wake");

            Add6("leg_rei_tidal_surge", "Maré Dracônica", "Tidal Surge", "Reika", SkillUiUxStyle.DraconicScaleCrest,
                "#2EE5D8", "#489BFF", "#E8FFFF", 2.15f, SkillWeatherMode.TidalRainDownpour, SkillGroundMode.DraconicElementalRing,
                "stage_draconic_breath_crest", "stage_harmonic_neon_wave", "stage_ground_cryo_bloom",
                TemporalDistortionMode.MicroTimeDilate, 1.10f, 0.85f, 0.058f, 0.015f, 0.24f, 0.10f, 10, 1.6f, 5,
                "Rugido das Marés", "Tidal Roar", "Espiral Aquática", "Water Spiral", "Chuva Torrencial", "Heavy Rain",
                "Garras da Onda", "Wave Claws", "Sopro Oceânico", "Ocean Breath", "Bruma Salgada", "Sea Mist");

            Add6("leg_rei_magma_ascent", "Ascensão Magmática", "Magma Ascent", "Reika", SkillUiUxStyle.DraconicScaleCrest,
                "#FF661A", "#FFD859", "#FFF2CE", 2.35f, SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "stage_ground_magma_fissure", "stage_solar_phoenix_wings", "stage_draconic_breath_crest",
                TemporalDistortionMode.GravityLiftZeroG, -0.95f, 0.88f, 0.068f, 0.018f, 0.22f, 0.08f, 14, 2.5f, 5,
                "Brasa Dracônica", "Draconic Ember", "Cratera de Lava", "Lava Crater", "Asas em Chamas", "Blazing Wings",
                "Subida Vulcânica", "Volcanic Rise", "Explosão de Magma", "Magma Burst", "Chuva de Cinzas", "Ash Fall");

            Add6("leg_mel_cryo_fracture", "Fratura Criogênica", "Cryo Fracture", "Mel", SkillUiUxStyle.TectonicSeismograph,
                "#52E8FF", "#B4E8FF", "#FFFFFF", 2.15f, SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.CryoFrostBloom,
                "stage_ground_cryo_bloom", "stage_legendary_reality_fracture", "stage_titan_orbital_bastion",
                TemporalDistortionMode.ChronoFreezeStasis, 0.60f, 0.35f, 0.068f, 0.018f, 0.30f, 0.22f, 12, 1.9f, 5,
                "Congelamento de Arma", "Weapon Freeze", "Rede Glacial", "Glacial Web", "Nevasca Rasteira", "Low Blizzard",
                "Estilhaços de Cristal", "Crystal Shards", "Fratura Sub-Zero", "Sub-Zero Break", "Neve Estelar", "Star Snow");

            Add6("leg_mel_gravity_crush", "Esmagamento Gravitacional", "Gravity Crush", "Mel", SkillUiUxStyle.TectonicSeismograph,
                "#FF5E2B", "#9B48FF", "#FFE4CE", 2.35f, SkillWeatherMode.GravityPressureSquall, SkillGroundMode.MagmaFissureCracks,
                "stage_titan_orbital_bastion", "stage_legendary_cosmic_singularity", "stage_ground_magma_fissure",
                TemporalDistortionMode.SingularityCollapse, 2.80f, 0.65f, 0.086f, 0.024f, 0.32f, 0.20f, 16, 2.4f, 5,
                "Dobra de Peso", "Weight Fold", "Afundamento", "Ground Sink", "Campo 2.8G", "2.8G Field",
                "Martelo Orbital", "Orbital Hammer", "Esmagamento Brutal", "Brutal Crush", "Cratera Fumegante", "Smoking Pit");

            Add6("leg_cld_sonic_climhazzard", "Climhazzard Sônico", "Sonic Climhazzard", "Kieran", SkillUiUxStyle.KineticComboSlashCard,
                "#3CF0FF", "#54FFCE", "#FFFFFF", 2.15f, SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "stage_astral_blade_tempest", "stage_kinetic_slash_crescent", "stage_legendary_reality_fracture",
                TemporalDistortionMode.HasteOverclock, -0.60f, 1.32f, 0.070f, 0.024f, 0.24f, 0.10f, 10, 2.2f, 5,
                "Impulso Sônico", "Sonic Thrust", "Trilha de Lâmina", "Blade Trail", "Fatia de Vento", "Wind Slice",
                "Ascensão Vertical", "Vertical Rise", "Climhazzard Supremo", "Apex Climhazzard", "Pluma Ciana", "Cyan Plume");

            Add6("leg_cld_portal_finisher", "Corte do Portal", "Portal Finisher", "Kieran", SkillUiUxStyle.KineticComboSlashCard,
                "#42E8FF", "#9B5CFF", "#FFD86B", 2.35f, SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.ConstellationPortal,
                "stage_abyssal_prism_rift", "stage_astral_blade_tempest", "stage_legendary_reality_fracture",
                TemporalDistortionMode.DimensionalPhaseRift, -0.90f, 0.78f, 0.085f, 0.028f, 0.36f, 0.18f, 12, 2.1f, 5,
                "Abertura do Portal", "Portal Open", "Selo de Travessia", "Crossing Seal", "Estilhaço Espacial", "Spatial Shard",
                "Avanço Relâmpago", "Lightning Dash", "Execução do Portal", "Portal Execute", "Costura da Fenda", "Rift Stitch");

            Add6("leg_gem_prism_harmony", "Harmonia Prismática", "Prism Harmony", "Selene & Noxian", SkillUiUxStyle.VoidSingularityHorizon,
                "#FFD86B", "#B45EFF", "#48F0FF", 2.25f, SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "stage_harmonic_astral_choir", "stage_legendary_celestial_eclipse", "stage_abyssal_prism_rift",
                TemporalDistortionMode.MicroTimeDilate, 0.50f, 0.80f, 0.068f, 0.026f, 0.34f, 0.10f, 8, 1.6f, 0,
                "Sintonia Dupla", "Twin Attunement", "Círculo Yin-Yang", "Yin-Yang Circle", "Aurora Binária", "Binary Aurora",
                "Fusão de Cores", "Color Fusion", "Harmonia Suprema", "Supreme Harmony", "Resplendor", "Radiance");

            Add6("leg_gem_antimatter_twin", "Estrela Gêmea de Antimatéria", "Antimatter Twin", "Selene & Noxian", SkillUiUxStyle.VoidSingularityHorizon,
                "#FF9E2C", "#B45EFF", "#FFFFFF", 2.45f, SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.GravitySingularityWell,
                "stage_legendary_cosmic_singularity", "stage_solar_supernova_corona", "stage_legendary_reality_fracture",
                TemporalDistortionMode.SingularityCollapse, 2.40f, 0.52f, 0.098f, 0.032f, 0.44f, 0.24f, 16, 2.8f, 5,
                "Órbita Binária", "Binary Orbit", "Acreção Gêmea", "Twin Accretion", "Eclipse Duplo", "Dual Eclipse",
                "Colisão de Núcleos", "Core Collision", "Detonação Gêmea", "Twin Detonation", "Nebulosa Final", "Final Nebula");

            Add6("leg_bal_tidal_grapeshot", "Metralha das Marés", "Tidal Grapeshot", "Corsário Estelar", SkillUiUxStyle.OrbitalBallisticHud,
                "#3CE8E0", "#FFD859", "#E8FFFF", 2.05f, SkillWeatherMode.TidalRainDownpour, SkillGroundMode.OrbitalTargetLock,
                "stage_orbital_reticle_hud", "stage_harmonic_neon_wave", "stage_ground_cryo_bloom",
                TemporalDistortionMode.HasteOverclock, 1.15f, 1.25f, 0.056f, 0.016f, 0.18f, 0.06f, 10, 1.4f, 5,
                "Alinhamento de Canhões", "Cannon Align", "Cone de Disparo", "Fire Cone", "Chuva Salgada", "Brine Rain",
                "Carga de Metralha", "Grapeshot Load", "Salva das Marés", "Tidal Volley", "Espuma de Pólvora", "Powder Foam");

            Add6("leg_bal_sky_broadside", "Bordada Celestial", "Sky Broadside", "Corsário Estelar", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFD859", "#FF7B2E", "#48E8FF", 2.40f, SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.OrbitalTargetLock,
                "stage_titan_orbital_bastion", "stage_solar_supernova_corona", "stage_orbital_reticle_hud",
                TemporalDistortionMode.SingularityCollapse, 1.80f, 0.80f, 0.078f, 0.024f, 0.28f, 0.12f, 16, 2.3f, 5,
                "Sinal da Fragata", "Frigate Flare", "Grade de Bombardeio", "Bombard Grid", "Raios de Entrada", "Entry Rays",
                "Descarga Lateral", "Broadside Fire", "Chuva Orbital", "Orbital Rain", "Fumaça Dourada", "Golden Smoke");
        }
    }
}
