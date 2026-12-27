using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public enum MagicArtEffectPattern
    {
        // Físicas & Cinéticas
        BasicAetherSlash,          // skill_basic_strike — corte diagonal ciano-prata rápido
        KineticDustRush,           // suc_rush — rastro cinético + faíscas brancas
        ScrapArcProjectile,        // suc_stone — projétil giratório em arco + impacto metálico
        SteamOverdriveAura,        // suc_focus — vapor térmico + faíscas ascendentes
        MedicMistBurst,            // suc_salve — névoa medicinal espiral
        ArmorShatterCleave,        // van_rend_eq — lâmina cobre incandescente + estilhaços geométricos
        IronSealDrain,             // van_rend_st — selo de ferro rachando + drenagem para o conjurador
        SolarChargeOpticalBeam,    // ati_carga — anéis ópticos convergentes + raio estelar concentrado
        WhirlwindChiRing,          // mon_spin — anel de vento dourado 360° + faíscas
        HydraulicFlurryStrikes,    // mon_rep — rajada multi-impacto laranja-calor
        CompressedAuraSphere,      // mon_aura — esfera densa de ar comprimido dourado
        TectonicLineShockwave,     // mon_shock — fenda luminosa correndo em linha reta + rochas
        CollapseDoomPalm,          // mon_doom — onda de pressão roxa atravessando o alvo
        PureWhiteDetoxWave,        // mon_purif — onda radial purificadora branca
        ChakraLotusRise,           // mon_chakra — flor de aura dourada/esmeralda subindo do piso
        VitalSparkDefib,           // alq_desfib — descarga elétrica vital bio-dourada de desfibrilador
        ChiVitalityRevive,         // mon_rev — pulso de chi esmeralda-ouro em 3 anéis ressuscitadores
        MagneticGrappleSiphon,     // saq_steal — cabo prateado esticado + faíscas de extração
        RoseStardustCharm,         // saq_charm — pétalas/poeira estelar rosa-dourada em espiral

        // Bio-Alquimia & Luz
        EmeraldCapsuleSplash,      // alq_soro — frasco em arco explodindo em gotículas esmeralda
        AetherAmpouleMist,         // alq_eter — ampola azul-dourada em névoa ascendente
        PanaceaCleanseHalo,        // alq_purif — halo bio-alquímico turquesa giratório
        LuminarPrismEsuna,         // lum_esuna — prismas solares brancos descendo e dissolvendo debuffs
        SparkCoreReanimate,        // skill_revive_spark — arco voltaico ciano-dourado reanimando núcleo
        SolarEclipseCureColumn,    // lum_cure — colunas de luz solar em cruz
        AuroraWingsResurrect,      // lum_raise — raio aurora + asas etéreas douradas
        PhoenixEmberReraise,       // lum_reraise — chama fênix branca-ouro acima do ombro
        JadePollenCross,           // lum_regen — brisa de pólen estelar verde-jade
        ConcentricAegisDome,       // lum_prot — cúpulas concêntricas ouro/prata
        SolarOrbsHolyPillar,       // lum_holy — 5 esferas solares convergindo em pilar colossal

        // Plasma, Psiônica & Cronomancia
        MiniStarThermobaric,       // arc_fire — mini-estrela laranja detonando em onda termobárica
        ForkedIonicLightning,      // arc_thun — 4 raios elétricos ramificados caindo do céu
        CryoGlacierStalagmites,    // arc_bliz — estalagmites octogonais de gelo brotando do solo
        ToxicVortexMutagen,        // arc_pois — nuvem verde-ácido + anel mutagênico roxo
        CrimsonReaperVortex,       // arc_death — vórtice negro-carmesim + arco de foice espectral
        StellarFlareSupernova,     // arc_flare — implosão azul-branca seguida de supernova dupla
        PsychicEyeMindWave,        // psi_debuffs — olho psiônico violeta + anéis mentais
        SiphonTendrilStreams,      // psi_drain — fios luminosos rubi/azul fluindo do alvo ao conjurador
        AstralSignalSeal,          // psi_faith — selo astral índigo-branco girando sobre o alvo
        QuartzPetrifySpikes,       // psi_petrify — veios rígidos de quartzo cinza-azulado subindo
        AstrolabeTimeShift,        // cro_haste — astrolábio dourado/roxo girando sob os alvos
        ChronoHourglassFreeze,     // cro_stop — ampulheta astral congelando prisma de gelo temporal
        GravityPrismShift,         // cro_grav_util — ondas gravitacionais + prismas flutuantes
        GoldenRiftQuickJump,       // cro_quick — fenda circular dourada impulsionando o aliado
        BlackHoleImplosion,        // cro_grav — esfera negra de horizonte de eventos implodindo
        DiagonalMeteorShower,      // cro_meteor — 5 meteoros roxo-laranja caindo em diagonal + crateras

        // Biomas, Dragoon, Orador, Invocador, Ronin, Ninja, Oráculo, Bardo, Dançarina, Vazio
        BiomeElementalEruption,    // ter_biomas — erupção geométrica de raízes/magma/cristal do piso
        OrbitalMachConeDrop,       // lan_jump — cone sônico Mach branco + anel de cratera azul
        AcousticResonanceRings,    // emi_rec — anéis sonoros dourados viajando até o alvo
        NeuralFrequencyDistort,    // emi_freq — ondas acústicas distorcendo o ar em volta da cabeça
        CelestialPortalColossus,   // inv_elem — portal rasgado no céu + feixe elemental titânico
        LuminousAegisBlessing,     // inv_sup — anel angelical celeste cobrindo aliados
        NebulaDragonEclipse,       // inv_ult — portal galáctico gigante + constelação dracônica + implosão
        CrystalIaidoCrescent,      // ron_atk — arco crescente horizontal gigante + pétalas de quartzo
        TurquoisePetalSanctuary,   // ron_sup — chuva turquesa + escudo de pétalas branco-ouro
        ShadowSmokePlasmaThrow,    // esp_throw — fumaça prateada + disco luminoso giratório
        ChronoDartShardBeam,       // ora_chrono_dart — lança de cristal temporal dourado-ciano + ponteiro travando Slow->Stop
        TimeDilationBubbleCross,   // ora_time_dilation — bolha translúcida em cruz desacelerando anéis em espiral
        StasisPrisonCrystalCage,   // ora_stasis_prison — jaula hexagonal de vidro temporal congelando o alvo
        QuantumRollbackRewindSpiral, // ora_rollback — dupla hélice anti-horária + anéis de relógio voltando no tempo
        TemporalEchoTwinAfterimage,// ora_echo_cast — projétil duplo defasado criando dois impactos gêmeos em cascata
        ClockworkAccelerateRings,  // ora_accelerate_pulse — engrenagens/anéis solares disparando CT + Haste
        HourglassCollapseNova,     // ora_temporal_collapse — ampulheta colossal implodindo em nova dourado-violeta
        HarmonicLaserRibbons,      // sin_song — fitas melódicas ouro-turquesa subindo em hélice
        NeonVeilEntropyRings,      // tec_dance — véus magenta-índigo descendo anéis de entropia
        HologramScanlineMimic,     // hol_mimic — réplica prismática Fresnel com scanlines ciano
        SanguineVoidPillars,       // cav_sang — pilares rubi-negros + dreno sanguíneo de volta
        AbyssalManaSlash,          // cav_abis — corte violeta-negro arrancando faíscas azuis de Éter
        RuptureShadowCross,        // cav_rupt — cruz de sombras + relâmpagos carmesim
        DarkMatterGroundRift,      // cav_onda — fenda negra rasgando o solo com chamas abissais
        GravitationalVoidSphere,   // cav_colap — esfera de matéria escura + 6 arcos carmesim

        // 9 Heróis Lendários — Assinaturas Exclusivas (100% únicas!)
        SolarStasisFivePillars,    // leg_pal_stasis (Angelica) — 5 pilares de gelo solar dourado em cruz
        SeismicGoldFissure,        // leg_pal_split (Angelica) — rachadura azul-ouro explodindo sob o alvo
        AnnihilatorSolarCross,     // leg_pal_crush (Angelica) — corte 'X' incandescente com anel solar
        HeavenlyLightningBlade,    // leg_pal_light (Angelica) — espada colossal de relâmpago dourado do céu
        HolySupernovaLine,         // leg_pal_nova (Angelica) — 5 explosões sequenciais de fogo solar
        ArchonSilverStormSlash,    // leg_orl_all (Valerius) — múltiplos cortes prateados + ondas obsidiana-âmbar
        LaserLockGravityClamp,     // leg_mus_leg (Dante) — mira laser vermelha + grampo gravitacional nos pés
        ActuatorShockSnipe,        // leg_mus_arm (Dante) — tiro balístico + estalo elétrico laranja no ombro
        PurifierSilverRuneShot,    // leg_mus_seal (Dante) — munição de prata solar + selo rúnico branco
        IndigoMistScytheCut,       // leg_beo_cuts (Lucien) — foice fina de névoa índigo + olho astral
        CrimsonVengeanceBeam,      // leg_beo_shock (Lucien) — feixe cinético carmesim pulsando das feridas
        SilverDispelShatter,       // leg_beo_dispel (Lucien) — estocada prateada estilhaçando escudos
        DraconicWingsBreathCone,   // leg_rei_breath (Nyra) — asas etéreas abrindo + cone elemental
        AncestralDragonRoarPillar, // leg_rei_bond (Nyra) — pilar dourado + anel dracônico
        FallingStarsJudgement,     // leg_rei_holy (Nyra) — chuva de estrelas cadentes douradas
        HarmonicArmorDemolish,     // leg_mel_crush (Rhea) — ondas sonoras carmesim-ouro desmontando placas
        TurquoiseRiftSlashWave,    // leg_cld_braver (Kieran) — rastros turquesa rachando o solo
        DimensionalOmnislash,      // leg_cld_ult (Kieran) — 7 cortes dimensionais cruzados + explosão pura
        TwinPolarityAnomalyStorm,  // leg_gem_storm (Selene & Noxian) — pilares ouro-celeste + explosões abissais
        GoldenHookPlunder,         // leg_bal_plunder (Darian) — gancho energético dourado + giro pirata
        CorsairTwinRailSnipe,      // leg_bal_snipe (Darian) — disparo duplo railgun estelar azul-ouro com recuo
        OrbitalStarBarrage,        // leg_bal_barrage (Darian) — 4 rastros paralelos azul-ouro + estrela náutica

        // ==================== 143 SKILLS DESMEMBRADAS, NÚCLEO PRIMORDIAL, LENDÁRIOS, GRADUAÇÃO & ESPÉCIES (ZERO FALLBACK!) ====================
        // Sucateiro (4)
        ShrapnelKineticArc,          // suc_shrapnel
        FieldSutureSpray,            // suc_first_aid
        TitaniumPlateAdapt,          // suc_adapt_armor
        ZeroPointLastStand,          // suc_last_stand

        // Bio-Alquimista (6)
        NanosoroEmeraldSplash,       // alq_nanosoro
        CorrosiveAcidAmpoule,        // alq_acid_flask
        AntitoxinCrystalMist,        // alq_antitoxin
        EterCellBlueInjection,       // alq_eter_cell
        QuantumDefibPulse,           // alq_defib
        ConvergencePanaceaDome,      // alq_panacea_nova

        // Vanguarda (6)
        BastionGravityCrest,         // van_bastion_taunt
        CopperWeaponFracture,        // van_break_weapon
        PlateArmorShatterImpact,     // van_break_armor
        KineticIronFootSeal,         // van_kinetic_brake
        MagneticEtherDrainSlash,     // van_ether_drain
        TitanSeismicCraterSlam,      // van_titan_slam

        // Atirador de Fótons (6)
        SolarRingFocusedArrow,       // ati_focused_shot
        StasisKneeLockBeam,          // ati_knee_shot
        TwinRecoilVaultShot,         // ati_recoil_vault
        PhotonArmorPierceRay,        // ati_armor_pierce
        HoloHeadshotReticle,         // ati_headshot_aim
        OrbitalPhotonRainDiamond,    // ati_photon_rain

        // Saqueador (5)
        SilverBackstabTwinArc,       // saq_backstab
        GoldenCreditSiphonLine,      // saq_steal_gold
        OpticalSmokePhaseDash,       // saq_smoke_dash
        MagneticGearExtraction,      // saq_steal_gear
        QuantumPhantomHeistBlades,   // saq_phantom_heist

        // Luminar (5)
        SolarEclipseRestorePillar,   // lum_restore
        SolarGoldPhysicalAegis,      // lum_protect
        SilverVioletArcaneShell,     // lum_shell
        PureLightPurifyWave,         // lum_purify
        CelestialAuroraResurrect,    // lum_resurrect

        // Arcanista de Plasma (1)
        QuantumTransmuteRay,         // arc_toad

        // Psiônico (4)
        IndigoOpticalBlindMist,      // psi_blind
        CrimsonVocalSealCross,       // psi_silence
        NeuralShortCircuitWave,      // psi_confuse
        SignalCutoffGreyAura,        // psi_atheist

        // Cronomante Estelar (4)
        IndigoAstrolabeSlow,         // cro_slow
        AntiGravityLevitateField,    // cro_float
        TriPrismPhaseReflect,        // cro_reflect
        SingularityGravityWell,      // cro_gravity

        // Terraformador (6)
        TectonicAmberStonePillars,   // ter_tectonic
        CrystalTurquoiseTidalWave,   // ter_tidal
        EmeraldVioletSporeCloud,     // ter_spore_mist
        GoldenSolarWindFlare,        // ter_solar_wind
        GlacialCryoBloomSpikes,      // ter_cryo_bloom
        PlanetaryTriBiomePulse,      // ter_planet_pulse

        // Lançador Orbital (6)
        PiercingLanceTwinBeam,       // lan_thrust
        TacticalThrusterLowJump,     // lan_low_jump
        AntiAirSkyPierceLance,       // lan_sky_pierce
        SupersonicMachSweep360,      // lan_mach_sweep
        OrbitalDropMachCone,         // lan_orbital_drop
        CometLanceOrbitalImpact,     // lan_meteor_lance

        // Emissário (6)
        CourageGoldenSoundRings,     // emi_inspire
        DreadCrimsonShockPulse,      // emi_intimidate
        CrystalTuningForkAttune,     // emi_attune
        AlphaSleepSpiralWave,        // emi_alpha_sleep
        NeuralFuryRedPulse,          // emi_provoke_fury
        CosmicBellVerdictDoom,       // emi_verdict_doom

        // Invocador Cósmico (8)
        SummonValkyrieCryoStorm,     // inv_valkyrie_cryo
        SummonVoltaicSkyArchitect,   // inv_archon_volt
        SummonSolarTitanStrike,      // inv_titan_solar
        SummonPrismAegisGuardian,    // inv_aegis_prism
        SummonObsidianColossus,      // inv_colossus_earth
        SummonAbyssalLeviathanWave,  // inv_leviathan
        SummonStellarPhoenixRebirth, // inv_phoenix
        SummonNebulaBahamutBeam,     // inv_bahamut

        // Ronin de Cristal (6)
        AshuraCrystalCrescent,       // ron_ashura
        MurasameTurquoiseDroplets,   // ron_murasame
        KiyomoriQuartzShieldRing,    // ron_kiyomori
        KikuGoldenGroundFissure,     // ron_kiku
        MuramasaCrimsonPetals,       // ron_muramasa
        MasamuneThousandCuts,        // ron_masamune

        // Espectro de Fase (6)
        PhaseNeonShurikenDisc,       // esp_shuriken
        NeurotoxinVenomBlades,       // esp_venom_blade
        PhotonFlashGrenadeBurst,     // esp_grenade
        UtsusemiTriplePhaseClone,    // esp_utsusemi
        LunarShadowBlinkStep,        // esp_shadow_step
        QuantumBladeVortexBarrage,   // esp_phase_barrage

        // Sintetizador (6)
        HarmonicHarpVitalRibbons,    // sin_vital_pulse
        SapphireEtherSoundWave,      // sin_ether_wave
        GoldenTempoScoreRings,       // sin_tempo_rhythm
        SolarCrimsonPowerChord,      // sin_resonance_atk
        TripleMelodyBarrierRings,    // sin_barrier_chord
        CosmicSymphonySkyOrchestra,  // sin_cosmic_symphony

        // Tecelã de Néon (6)
        MagentaSiphonVeilDance,      // tec_siphon_dance
        IndigoFiberSlowWaltz,        // tec_slow_waltz
        NeonWeakenGuardStep,         // tec_weaken_step
        PrismaticChaosRibbonWrap,    // tec_chaos_ribbon
        CycleResetNeonVortex,        // tec_cycle_reset
        EntropyStarSpiralFans,       // tec_entropy_dance

        // Holográfico (5)
        HoloCyanDecoySilhouette,     // hol_decoy
        RefractedRainbowPrismBeam,   // hol_prism_beam
        DualScanlinePhaseSwap,       // hol_phase_swap
        SpecularFacetMirrorShield,   // hol_mirror_shield
        TriSingularityCloneVolley,   // hol_singularity_clone

        // Cavaleiro do Vazio (1)
        ObsidianCrimsonArmorPact,    // cav_armor_pact

        // Núcleo Primordial (6)
        OriginPearlAuroraStrike,     // nuc_omni_strike
        PrimordialWhiteGoldPulse,    // nuc_stellar_pulse
        ZeroPointAuroraMantle,       // nuc_zero_armor
        PerfectEquinoxTwinHalves,    // nuc_equinox
        SevenCrystalCrownForge,      // nuc_star_forge
        CosmicGenesisBigBang,        // nuc_big_bang

        // Heróis Lendários Desmembrados (23)
        ValeriusSolarLightningCleave,// leg_orl_solar_cleave
        ValeriusShadowVoidSiphon,    // leg_orl_void_siphon
        ValeriusSilverArmorRupture,  // leg_orl_armor_shatter
        ValeriusTrinityStormArena,   // leg_orl_trinity_blade
        DanteSupersonicHeadshot,     // leg_mus_head
        LucienEclipseIndigoScythe,   // leg_beo_blind_blade
        LucienQuartzSpiralSentence,  // leg_beo_petrify_blade
        NyraDraconicCryoBreath,      // leg_rei_cryo_breath
        NyraDraconicSolarBreath,     // leg_rei_solar_breath
        NyraDraconicVoltBreath,      // leg_rei_volt_breath
        RheaCrimsonVisorShatter,     // leg_mel_break_helm
        RheaVolcanicCarapaceCrack,   // leg_mel_break_armor
        RheaRubyWeaponDisarm,        // leg_mel_break_weapon
        RheaSystemCrashNova360,      // leg_mel_system_crash
        KieranTurquoiseCrossIdeogram,// leg_cld_cross
        KieranMatterCometRainSix,    // leg_cld_meteorain
        KieranOmnislashPureBurst,    // leg_cld_omnislash
        SeleneCelestialAuroraPillars,// leg_gem_celeste
        NoxianAbyssalVoidRifts,      // leg_gem_abissal
        TwinsAsuraDualElemental,     // leg_gem_asura
        TwinsYinYangEclipseNova,     // leg_gem_eclipse
        DarianCompassContainmentShot,// leg_bal_leg_snipe
        DarianFrigateOrbitalSalvo,   // leg_bal_star_salvo

        // Skills Base de Job, Graduação & Espécies (17)
        JobBioFirstAidGlow,          // skill_first_aid
        JobShieldBashImpact,         // skill_shield_bash
        JobAegisGuardDome,           // skill_aegis_guard
        JobFlareCrossBurst,          // skill_flare_burst
        JobVoltChainDiamond,         // skill_volt_chain
        JobOrbitalSniperLine,        // skill_sniper_shot
        JobHastePulseRings,          // skill_haste_pulse
        JobStarHolyNovaCross,        // skill_holy_nova
        JobVoidMeteorDiamondDrop,    // skill_meteor_drop
        GradTier1PrecisionStrike,    // skill_grad_tier1
        GradTier2TacticalRupture,    // skill_grad_tier2
        GradTier3StellarJudgement,   // skill_grad_tier3
        SpeciesAcidGelSplash,        // skill_species_acid_gel
        SpeciesPrismShardCross,      // skill_species_prism_shard
        SpeciesMagmaEruptionDiamond, // skill_species_magma_eruption
        SpeciesAbyssalTidalSurge,    // skill_species_tidal_surge
        SpeciesVoidRiftLightning,    // skill_species_void_rift
        // Raiz de Habilidades do Personagem Principal (Clone: Sol, Vazio & Eterno — 21 padrões 3D exclusivos)
        CloneSolChamaAurora,         // sol_chama_aurora
        CloneSolRaioHelio,           // sol_raio_helio
        CloneSolBencaoAlvorada,      // sol_bencao_alvorada
        CloneSolPilaresFogo,         // sol_pilares_fogo
        CloneSolMantoSolar,          // sol_manto_solar
        CloneSolJulgamentoRadiante,  // sol_julgamento_radiante
        CloneSolSupernovaEterna,     // sol_supernova_eterna
        CloneVazToqueEntropia,       // vaz_toque_entropia
        CloneVazNevoaVenenosa,       // vaz_nevoa_venenosa
        CloneVazInvocarEspectro,     // vaz_invocar_espectro
        CloneVazMaldicaoAbissal,     // vaz_maldicao_abissal
        CloneVazChuvaMeteoros,       // vaz_chuva_meteoros
        CloneVazBuracoNegro,         // vaz_buraco_negro
        CloneVazColapsoApocalipse,   // vaz_colapso_apocalipse
        CloneEteLaminaCronos,        // ete_lamina_cronos
        CloneEtePulsoAceleracao,     // ete_pulso_aceleracao
        CloneEteCampoEstase,         // ete_campo_estase
        CloneEteDobraRealidade,      // ete_dobra_realidade
        CloneEteFraturaEspaco,       // ete_fratura_espaco
        CloneEteReversaoQuantica,    // ete_reversao_quantica
        CloneEteJuizoEternidade,     // ete_juizo_eternidade

        // Valerius Korr — Expansão (Iaido Fantasma & Domínio da Fenda)
        ValeriusPhantomIaidoDash,    // leg_orl_phantom_iaido
        ValeriusRiftDominionSlash    // leg_orl_rift_dominion
    }

    public sealed class CharacterMotionProfile
    {
        public string ProfileId;
        public string DisplayName;
        public string ModelResourcePath;
        public bool HasZeroGDreads;

        // Movimentos personalizados (reaproveitando os padrões onde faz sentido + postura própria por herói/classe!)
        public string IdleClip = CharacterIdlePersonalityCatalog.IdleParadoMasculino;
        /// <summary>Idle usado quando <see cref="IdleClip"/> não existe no projeto.</summary>
        public string IdleClipFallback = CharacterIdlePersonalityCatalog.Parado;
        public string CombatIdleClip = "Sword_and_Shield_Pack_sword and shield idle";
        public string WalkClip = "ANDARDOHEROI1";
        public string RunClip = "Running";
        public string RunStopClip = "masculinocorreepara";
        public string StrafeClip = "correndodelado";
        public string Attack1Clip = "Sword_and_Shield_Pack_sword and shield slash";
        public string Attack2Clip = "Sword_and_Shield_Pack_sword and shield attack (2)";
        public string Attack3Clip = "Standing Melee Attack Downward";
        public string DodgeClip = "Capoeira_Pack_esquiva 1";
        public string BlockClip = "Standing Block React Large";
        public string CastDefaultClip = "magic cast 1";
        public string VictoryClip = "COMEMORACAO";
        public string AfkClip = CharacterIdlePersonalityCatalog.IdleParadoMasculino;
        public string HitClip = "recebendodano";
        public string DeathClip = "Dying";

        // Assinatura biomecânica exclusiva compatível com a personalidade visual e filosófica de cada personagem!
        public float Attack1Speed = 1.10f;
        public float Attack2Speed = 1.14f;
        public float Attack3Speed = 1.06f;
        public float SpineLeanDegrees = 0f;     // -6° nobre/elevado até +10° predador/agressivo
        public float StrikeLungeMeters = 0.22f; // + avanço cortante | - recuo de disparo
        public string PhilosophySignature = "";
    }

    public sealed class SkillChoreographySpec
    {
        public string SkillId;
        public string AnimationClip;
        public string SecondaryClip;
        public float AnimSpeed = 1.0f;
        public float ImpactDelay = 0.35f;
        public MagicArtEffectPattern VfxPattern;
        public Color PrimaryColor;
        public Color SecondaryColor;
        public float Scale = 1.0f;
        public float CameraPunch = 0.12f;
    }

    /// <summary>
    /// Catálogo Mestre de Movimentos Personalizados por Personagem/Classe (32+ perfis)
    /// e Coreografias Únicas (Animação + Art Effect 3D exclusivo) para TODAS as magias e habilidades —
    /// ZERO Ctrl+C/Ctrl+V entre magias!
    /// </summary>
    public static class CharacterActionProfileCatalog
    {
        private static readonly Dictionary<string, CharacterMotionProfile> _profiles =
            new Dictionary<string, CharacterMotionProfile>(StringComparer.OrdinalIgnoreCase);
        private static CharacterMotionProfile _specialCosmicMageProfile;
        private static readonly Dictionary<string, SkillChoreographySpec> _skills =
            new Dictionary<string, SkillChoreographySpec>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static IReadOnlyDictionary<string, CharacterMotionProfile> AllProfiles
        {
            get { EnsureInitialized(); return _profiles; }
        }

        public static IReadOnlyDictionary<string, SkillChoreographySpec> AllSkillChoreographies
        {
            get { EnsureInitialized(); return _skills; }
        }

        public static CharacterMotionProfile GetProfile(string id)
        {
            EnsureInitialized();
            if (!string.IsNullOrEmpty(id))
            {
                if (_profiles.TryGetValue(id, out var p))
                    return p;
                if (string.Equals(id.Trim(), "arconte_eter", StringComparison.OrdinalIgnoreCase) && _specialCosmicMageProfile != null)
                    return _specialCosmicMageProfile;
            }
            return _profiles["hero_prince_anu"];
        }

        public static SkillChoreographySpec GetSkillChoreography(string skillId)
        {
            EnsureInitialized();
            if (!string.IsNullOrEmpty(skillId))
            {
                if (_skills.TryGetValue(skillId, out var spec))
                    return spec;

                // Fallback temático por família para todas as 169 skills individuais desmembradas
                string s = skillId.ToLowerInvariant();
                string familyKey = null;
                if (s.StartsWith("suc_")) familyKey = "suc_rush";
                else if (s.StartsWith("alq_")) familyKey = "alq_soro";
                else if (s.StartsWith("lum_")) familyKey = s.Contains("holy") ? "lum_holy" : "lum_cure";
                else if (s.StartsWith("ter_")) familyKey = "ter_biomas";
                else if (s.StartsWith("van_")) familyKey = "van_rend_eq";
                else if (s.StartsWith("emi_")) familyKey = "emi_rec";
                else if (s.StartsWith("sin_")) familyKey = "sin_song";
                else if (s.StartsWith("lan_")) familyKey = "lan_jump";
                else if (s.StartsWith("mon_")) familyKey = "mon_spin";
                else if (s.StartsWith("psi_")) familyKey = "psi_debuffs";
                else if (s.StartsWith("cro_")) familyKey = "cro_haste";
                else if (s.StartsWith("ron_")) familyKey = "ron_atk";
                else if (s.StartsWith("saq_")) familyKey = "saq_steal";
                else if (s.StartsWith("cav_")) familyKey = "cav_sang";
                else if (s.StartsWith("arc_")) familyKey = "arc_fire";
                else if (s.StartsWith("ati_")) familyKey = "ati_carga";
                else if (s.StartsWith("tec_")) familyKey = "tec_dance";
                else if (s.StartsWith("esp_")) familyKey = "esp_throw";
                else if (s.StartsWith("inv_")) familyKey = s.Contains("bahamut") ? "inv_ult" : (s.Contains("aegis") ? "inv_sup" : "inv_elem");
                else if (s.StartsWith("hol_")) familyKey = "hol_mimic";
                else if (s.StartsWith("nuc_")) familyKey = "skill_holy_nova";
                else if (s.StartsWith("leg_pal_")) familyKey = "leg_pal_nova";
                else if (s.StartsWith("leg_orl_")) familyKey = "leg_orl_all";
                else if (s.StartsWith("leg_mus_")) familyKey = "leg_mus_seal";
                else if (s.StartsWith("leg_beo_")) familyKey = "leg_beo_cuts";
                else if (s.StartsWith("leg_rei_")) familyKey = "leg_rei_breath";
                else if (s.StartsWith("leg_mel_")) familyKey = "leg_mel_crush";
                else if (s.StartsWith("leg_cld_")) familyKey = "leg_cld_ult";
                else if (s.StartsWith("leg_gem_")) familyKey = "leg_gem_storm";
                else if (s.StartsWith("leg_bal_")) familyKey = "leg_bal_snipe";

                if (!string.IsNullOrEmpty(familyKey) && _skills.TryGetValue(familyKey, out var familySpec))
                    return familySpec;
            }
            return _skills["skill_basic_strike"];
        }

        /// <summary>Identifica o Aliado Canônico (Slot PT 2: Kael ou Aelira) e seu gênero próprio independente do Avatar PT 1.</summary>
        public static bool IsCanonicalAllyUnit(CombatUnitState unit, out bool allyIsFemale)
        {
            allyIsFemale = false;
            if (unit == null) return false;

            string uid = (unit.UnitId ?? string.Empty).Trim();
            bool isKaelId = string.Equals(uid, AvatarCustomizationData.CanonicalAllyUnitIdKael, StringComparison.OrdinalIgnoreCase);
            bool isAeliraId = string.Equals(uid, AvatarCustomizationData.CanonicalAllyUnitIdAelira, StringComparison.OrdinalIgnoreCase);
            if (!unit.IsCanonicalAlly && !isKaelId && !isAeliraId)
                return false;

            if (isAeliraId)
            {
                allyIsFemale = true;
                return true;
            }
            if (isKaelId)
            {
                allyIsFemale = false;
                return true;
            }

            string nm = (unit.Name ?? string.Empty).Trim();
            if (nm.IndexOf("aelira", StringComparison.OrdinalIgnoreCase) >= 0)
                allyIsFemale = true;
            else if (nm.IndexOf("kael", StringComparison.OrdinalIgnoreCase) >= 0)
                allyIsFemale = false;
            else if (!string.IsNullOrEmpty(unit.BodyPresetId) && unit.BodyPresetId.StartsWith("F", StringComparison.OrdinalIgnoreCase))
                allyIsFemale = true;
            return true;
        }

        public static bool HasDistinctNonAvatarIdentity(CombatUnitState unit)
        {
            if (unit == null) return false;
            if (IsCanonicalAllyUnit(unit, out _)) return true;
            string uid = (unit.UnitId ?? string.Empty).Trim();
            if (string.Equals(uid, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrWhiteSpace(unit.BaseLineageId)
                && !ClassSkillBarAndCooldownSystem.IsProtagonistClassName(unit.BaseLineageId))
                return true;
            if (!string.IsNullOrWhiteSpace(SkillTreeSystem.ResolveUniqueLegendaryIdFromUnit(unit))) return true;
            if (uid.StartsWith("party_", StringComparison.OrdinalIgnoreCase)
                || uid.StartsWith("leg_", StringComparison.OrdinalIgnoreCase)
                || uid.StartsWith("clone_", StringComparison.OrdinalIgnoreCase)
                || uid.StartsWith("soldier_", StringComparison.OrdinalIgnoreCase)
                || uid.StartsWith("soldado_", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uid, PlanetDiscover.Core.Story.PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        /// <summary>Determina se a unidade representa o Avatar Customizado do jogador (Slot PT 1 com um dos 14 corpos M01..F07).</summary>
        public static bool IsCustomAvatarUnit(CombatUnitState unit, AvatarCustomizationData sessionAvatar, bool isMainHero)
        {
            if (unit == null || HasDistinctNonAvatarIdentity(unit)) return false;
            if (string.Equals(unit.UnitId, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase))
                return true;
            if (sessionAvatar != null && sessionAvatar.IsConfigured && (isMainHero || !string.IsNullOrWhiteSpace(unit.BodyPresetId)))
                return true;
            return false;
        }

        /// <summary>
        /// Resolve de forma única e canônica o modelo 3D (<paramref name="modelResourcePath"/>) e o perfil de animação
        /// (<paramref name="profileId"/>) para qualquer unidade do grupo nos palcos 3D (Ficha/Equipamentos, Formação 3D,
        /// Profissões e Sincronização de UI), respeitando Avatar Customizado (PT 1), Aliado Canônico (PT 2: Kael/Aelira),
        /// Heróis Lendários e Protagonistas legados.
        /// </summary>
        public static void ResolveStageModelAndProfileForUnit(
            CombatUnitState unit,
            AvatarCustomizationData sessionAvatar,
            bool isMainHero,
            bool isFemaleHero,
            out string modelResourcePath,
            out string profileId)
        {
            EnsureInitialized();

            // 1. Aliado Canônico (Slot PT 2: Kael ou Aelira) — sempre usa Hero_Male_Base / Hero_Female_Base próprio
            if (IsCanonicalAllyUnit(unit, out bool allyFemale))
            {
                profileId = allyFemale ? "hero_princess_anu" : "hero_prince_anu";
                modelResourcePath = allyFemale ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base";
                return;
            }

            // 2. Avatar Customizado (Slot PT 1: 14 corpos M01..F07) — usa Avatar_<preset> + classe/gênero
            if (IsCustomAvatarUnit(unit, sessionAvatar, isMainHero))
            {
                string rawPreset = !string.IsNullOrWhiteSpace(unit.BodyPresetId)
                    ? unit.BodyPresetId
                    : (sessionAvatar != null ? sessionAvatar.BodyPresetId : null);
                bool fallbackFemale = sessionAvatar != null ? sessionAvatar.IsFemale : isFemaleHero;
                string preset = AvatarCustomizationData.NormalizePresetId(rawPreset, fallbackFemale);
                bool avatarFemale = preset.StartsWith("F", StringComparison.OrdinalIgnoreCase);

                modelResourcePath = "Models/Characters/Avatars/Avatar_" + preset;
                if (!string.IsNullOrWhiteSpace(unit.ArcanaClassId)
                    && (_profiles.ContainsKey(unit.ArcanaClassId)
                        || string.Equals(unit.ArcanaClassId.Trim(), "arconte_eter", StringComparison.OrdinalIgnoreCase)))
                    profileId = unit.ArcanaClassId.Trim();
                else
                    profileId = avatarFemale ? "hero_princess_anu" : "hero_prince_anu";
                return;
            }

            // 3. Heróis Lendários, Clones/Soldados e Protagonistas legados (Hero_Male_Base / Hero_Female_Base)
            profileId = ResolveProfileIdForUnit(unit, isMainHero, isFemaleHero);
            var profile = GetProfile(profileId);
            modelResourcePath = profile != null && !string.IsNullOrEmpty(profile.ModelResourcePath)
                ? profile.ModelResourcePath
                : (isFemaleHero ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base");
        }

        public static string ResolveProfileIdForUnit(CombatUnitState unit, bool isMainHero, bool isFemaleHero)
        {
            EnsureInitialized();
            if (IsCanonicalAllyUnit(unit, out bool allyFemale))
                return allyFemale ? "hero_princess_anu" : "hero_prince_anu";

            if (isMainHero || PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(unit))
                return isFemaleHero ? "hero_princess_anu" : "hero_prince_anu";

            if (unit == null)
                return "hero_prince_anu";

            // 1. Identidade permanente do personagem (Tier Base: Heróis Únicos e Clones/Soldados)
            // SEMPRE prevalece sobre unit.ArcanaClassId para que trocar de classe NUNCA troque o personagem!
            if (!string.IsNullOrEmpty(unit.BaseLineageId) && _profiles.ContainsKey(unit.BaseLineageId))
                return unit.BaseLineageId;

            if (!string.IsNullOrEmpty(unit.UnitId) && _profiles.ContainsKey(unit.UnitId))
                return unit.UnitId;

            string uid = (unit.UnitId ?? string.Empty).Trim().ToLowerInvariant();
            if (uid == "party_valerius" || uid == "valerius_korr"
                || string.Equals(unit.UnitId, PlanetDiscover.Core.Story.PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase))
                return "grao_arquiteto_lamina";
            if (uid == "party_angelica" || uid == "party_aurelia" || uid == "party_aurelia_solis" || uid == "aurelia_solis") return "paladina_solar";
            if (uid == "party_dante") return "engenheiro_balistico";
            if (uid == "party_lucien") return "inquisidor_psionico";
            if (uid == "party_nyra") return "hibrida_draconica";
            if (uid == "party_rhea") return "quebradora_sistemas";
            if (uid == "party_kieran") return "mercenario_dimensional";
            if (uid == "party_selene") return "gemea_celeste";
            if (uid == "party_noxian") return "gemeo_abissal";
            if (uid == "party_darian") return "corsario_estelar";

            string nm = (unit.Name ?? string.Empty).ToLowerInvariant();
            if (nm.Contains("angelica") || nm.Contains("aurelia") || nm.Contains("paladina")) return "paladina_solar";
            if (nm.Contains("valerius") || nm.Contains("arquiteto")) return "grao_arquiteto_lamina";
            if (nm.Contains("dante") || nm.Contains("balist") || nm.Contains("balíst")) return "engenheiro_balistico";
            if (nm.Contains("lucien") || nm.Contains("inquisidor")) return "inquisidor_psionico";
            if (nm.Contains("nyra") || nm.Contains("dracon") || nm.Contains("dracôn")) return "hibrida_draconica";
            if (nm.Contains("rhea") || nm.Contains("quebradora")) return "quebradora_sistemas";
            if (nm.Contains("kieran") || nm.Contains("mercenario") || nm.Contains("mercenário")) return "mercenario_dimensional";
            if (nm.Contains("selene") || nm.Contains("celeste")) return "gemea_celeste";
            if (nm.Contains("noxian") || nm.Contains("abissal")) return "gemeo_abissal";
            if (nm.Contains("darian") || nm.Contains("corsario") || nm.Contains("corsário")) return "corsario_estelar";

            string uniqueLegId = SkillTreeSystem.ResolveUniqueLegendaryIdFromUnit(unit);
            if (!string.IsNullOrEmpty(uniqueLegId))
            {
                if (string.Equals(uniqueLegId, "gemeos_anomalia", StringComparison.OrdinalIgnoreCase))
                    return nm.Contains("noxian") || nm.Contains("abissal") || uid.Contains("noxian") ? "gemeo_abissal" : "gemea_celeste";
                if (_profiles.ContainsKey(uniqueLegId))
                    return uniqueLegId;
            }

            // Clone / Soldado mantém sempre o corpo base de soldado ao trocar de classe
            if (string.Equals(unit.BaseLineageId, SkillTreeSystem.CloneSoldierBaseLineageId, StringComparison.OrdinalIgnoreCase)
                || uid.StartsWith("clone_", StringComparison.Ordinal)
                || uid.StartsWith("soldier_", StringComparison.Ordinal)
                || uid.StartsWith("soldado_", StringComparison.Ordinal)
                || nm.Contains("clone") || nm.Contains("soldado") || nm.Contains("soldier"))
            {
                return "sucateiro";
            }

            // 2. Fallback para unidades genéricas ou prévia direta de classe
            if (!string.IsNullOrEmpty(unit.ArcanaClassId)
                && (_profiles.ContainsKey(unit.ArcanaClassId)
                    || string.Equals(unit.ArcanaClassId.Trim(), "arconte_eter", StringComparison.OrdinalIgnoreCase)))
                return unit.ArcanaClassId.Trim();

            switch (unit.ActiveJob)
            {
                case JobType.Vanguard: return "vanguarda";
                case JobType.BioMage: return "bio_alquimista";
                case JobType.StarRanger: return "atirador_fotons";
                case JobType.Engineer: return "terraformador";
                case JobType.StarPaladin: return "luminar";
                case JobType.VoidChronomancer: return "cronomante_estelar";
                default: return "sucateiro";
            }
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            RegisterCharacterProfiles();
            RegisterAllUniqueSkillChoreographies();
        }

        private static void AddProfile(CharacterMotionProfile p)
        {
            if (p != null && !string.IsNullOrEmpty(p.ProfileId))
            {
                string distinctIdle = CharacterIdlePersonalityCatalog.GetIdleClip(p.ProfileId)
                    ?? CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(p.ProfileId);
                if (string.IsNullOrEmpty(p.IdleClipFallback))
                {
                    p.IdleClipFallback = !string.IsNullOrEmpty(p.IdleClip) && !p.IdleClip.StartsWith("Idle_Authored_", StringComparison.OrdinalIgnoreCase)
                        ? p.IdleClip
                        : CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(p.ProfileId);
                }
                p.IdleClip = distinctIdle;
                p.AfkClip = distinctIdle;
            }
            _profiles[p.ProfileId] = p;
        }

        private static void AddSkill(string id, string clip, MagicArtEffectPattern vfx, Color c1, Color c2,
            float speed = 1.0f, float delay = 0.35f, float scale = 1.0f, float punch = 0.12f, string secondClip = null)
        {
            _skills[id] = new SkillChoreographySpec
            {
                SkillId = id,
                AnimationClip = clip,
                SecondaryClip = secondClip,
                VfxPattern = vfx,
                PrimaryColor = c1,
                SecondaryColor = c2,
                AnimSpeed = speed,
                ImpactDelay = delay,
                Scale = scale,
                CameraPunch = punch
            };
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.cyan;
        }

        private static void RegisterCharacterProfiles()
        {
            // ==================== PROTAGONISTAS (PRÍNCIPE & PRINCESA DE ANU) ====================
            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "hero_prince_anu", DisplayName = "Príncipe de ANU",
                ModelResourcePath = "Models/Characters/Hero_Male_Base", HasZeroGDreads = true,
                // Idle épico posado à mão no Blender (dedos Humanoid); sem o FBX no projeto, cai no idle de antes.
                IdleClip = CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu, IdleClipFallback = "Sword_and_Shield_Pack_sword and shield idle (3)", CombatIdleClip = "Sword_and_Shield_Pack_sword and shield idle",
                // Corrida média e andar ERETOS (fix/hero-run-collision): "sword and shield run" tinha o tronco girado 25° (pico 60°)
                // contra o quadril e curvado 29° (escudo à frente); "sword and shield walk", 24°. "Running" é a mesma corrida do
                // sprint (aprovado pelo Mayke: 4° de giro, 0,8° de inclinação) e ANDARDOHEROI1 anda reto (4°).
                WalkClip = "ANDARDOHEROI1", RunClip = "Running", RunStopClip = "masculinocorreepara", // parada real (passada 0,25; antes era a própria corrida → patinava parado)
                Attack1Clip = "Sword_and_Shield_Pack_sword and shield slash",
                Attack2Clip = "Sword_and_Shield_Pack_sword and shield slash (3)",
                Attack3Clip = "ataquecriticalandaumacasapratras",
                DodgeClip = "Capoeira_Pack_esquiva 1", BlockClip = "Sword_and_Shield_Pack_sword and shield block",
                CastDefaultClip = "Sword_and_Shield_Pack_sword and shield power up",
                VictoryClip = "ENDBATLEESPADAXIM", AfkClip = CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu,
                Attack1Speed = 1.12f, Attack2Speed = 1.18f, Attack3Speed = 1.06f, SpineLeanDegrees = -2f, StrikeLungeMeters = 0.28f,
                PhilosophySignature = "Soberania em Despertar — esgrima real fluida e determinada com Dreads Zero-G."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "hero_princess_anu", DisplayName = "Princesa de ANU",
                ModelResourcePath = "Models/Characters/Hero_Female_Base", HasZeroGDreads = true,
                IdleClip = "Idle_Authored_hero_princess_anu", IdleClipFallback = CharacterIdlePersonalityCatalog.UnarmedLook1, CombatIdleClip = "Sword_and_Shield_Pack_sword and shield idle",
                // Corrida média e andar ERETOS (fix/hero-run-collision): "sword and shield run" tinha o tronco girado 25° (pico 60°)
                // contra o quadril e curvado 29° (escudo à frente); "sword and shield walk", 24°. "Running" é a mesma corrida do
                // sprint (aprovado pelo Mayke: 4° de giro, 0,8° de inclinação) e ANDARDOHEROI1 anda reto (4°).
                WalkClip = "ANDARDOHEROI1", RunClip = "Running", RunStopClip = "masculinocorreepara", // parada real (passada 0,25; antes era a própria corrida → patinava parado)
                Attack1Clip = "Sword_and_Shield_Pack_sword and shield slash (2)",
                Attack2Clip = "Capoeira_Pack_meia lua de frente",
                Attack3Clip = "Sword_and_Shield_Pack_sword and shield slash (5)",
                DodgeClip = "Dodge_Authored_hero_princess_anu", BlockClip = "Sword_and_Shield_Pack_sword and shield block (2)",
                CastDefaultClip = "Sword_and_Shield_Pack_sword and shield casting",
                VictoryClip = "COMEMORACAO", AfkClip = "Idle_Authored_hero_princess_anu",
                Attack1Speed = 1.18f, Attack2Speed = 1.24f, Attack3Speed = 1.14f, SpineLeanDegrees = 0f, StrikeLungeMeters = 0.32f,
                PhilosophySignature = "Graça Estelar — cortes ascendentes ágeis combinados com giros harmônicos."
            });

            // ==================== 9 ARQUÉTIPOS LENDÁRIOS (10 HERÓIS ÚNICOS DO LIVRO) ====================
            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "paladina_solar", DisplayName = "Aurelia / Angelica Solis (Paladina Solar)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_01_AngelicaSolis",
                IdleClip = "Idle_Authored_paladina_solar", IdleClipFallback = "Pro_Melee_Axe_Pack_standing idle looking ver. 2",
                CombatIdleClip = "Pro_Melee_Axe_Pack_standing idle",
                WalkClip = "ANDARDOHEROI1",
                RunClip = "Running",
                Attack1Clip = "Pro_Melee_Axe_Pack_standing melee attack horizontal",
                Attack2Clip = "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2",
                Attack3Clip = "Pro_Melee_Axe_Pack_standing melee run jump attack",
                DodgeClip = "Pro_Melee_Axe_Pack_standing turn right 90",
                BlockClip = "Pro_Melee_Axe_Pack_standing block idle",
                CastDefaultClip = "CastAnim_SolarSanctuary_Release_F",
                VictoryClip = "COMEMORACAO", AfkClip = "parado",
                Attack1Speed = 1.06f, Attack2Speed = 1.14f, Attack3Speed = 1.02f, SpineLeanDegrees = 1f, StrikeLungeMeters = 0.38f,
                PhilosophySignature = "Lança Solar de Solis — postura solene de 2 mãos, varreduras radiantes de longo alcance e investidas solares."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "grao_arquiteto_lamina", DisplayName = "Valerius Korr (Grão-Arquiteto da Lâmina)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_02_ValeriusKorr",
                IdleClip = "Idle_Authored_grao_arquiteto_lamina", IdleClipFallback = "Pro_Melee_Axe_Pack_standing idle",
                CombatIdleClip = "Pro_Melee_Axe_Pack_standing idle looking ver. 1",
                WalkClip = "Pro_Melee_Axe_Pack_standing walk forward",
                RunClip = "Pro_Melee_Axe_Pack_standing run forward",
                Attack1Clip = "Pro_Melee_Axe_Pack_standing melee attack downward",
                Attack2Clip = "Pro_Melee_Axe_Pack_standing melee attack 360 high",
                Attack3Clip = "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3",
                DodgeClip = "Pro_Melee_Axe_Pack_standing turn left 90",
                BlockClip = "Pro_Melee_Axe_Pack_standing block react large",
                CastDefaultClip = "Pro_Melee_Axe_Pack_standing taunt battlecry",
                VictoryClip = "Pro_Melee_Axe_Pack_standing taunt chest thump", AfkClip = "ENDBATLEESPADAXIM",
                Attack1Speed = 0.88f, Attack2Speed = 0.96f, Attack3Speed = 1.06f, SpineLeanDegrees = 3f, StrikeLungeMeters = 0.34f,
                PhilosophySignature = "O Silêncio do Aço — força enraizada sem desperdício, golpes pesados e cirúrgicos."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "engenheiro_balistico", DisplayName = "Dante Ferros (Engenheiro Balístico)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_03_DanteFerros",
                IdleClip = "Idle_Authored_engenheiro_balistico", IdleClipFallback = "Longbow_Locomotion_Pack_standing idle 01",
                CombatIdleClip = "IdleSOLDADOPARADO",
                WalkClip = "Longbow_Locomotion_Pack_standing walk forward",
                RunClip = "Longbow_Locomotion_Pack_standing run forward",
                Attack1Clip = "WeaponAnim_Rifle_Burst_M",
                Attack2Clip = "WeaponAnim_Rifle_Snipe_M",
                Attack3Clip = "WeaponAnim_Rifle_Finisher4_M",
                DodgeClip = "Capoeira_Pack_esquiva 3",
                BlockClip = "Reaction",
                CastDefaultClip = "CastAnim_PhotonPrecision_Release_M",
                VictoryClip = "COMEMORACAO", AfkClip = "Idle_Authored_engenheiro_balistico",
                Attack1Speed = 1.18f, Attack2Speed = 1.22f, Attack3Speed = 1.15f, SpineLeanDegrees = 2f, StrikeLungeMeters = -0.22f,
                PhilosophySignature = "Karma é Recuo de Cano — disparos técnicos com recuo físico real e mobilidade irreverente."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "inquisidor_psionico", DisplayName = "Lucien Vey (Inquisidor Psiônico)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_04_LucienVey",
                IdleClip = "Idle_Authored_inquisidor_psionico", IdleClipFallback = "IdleSOLDADOPARADO",
                CombatIdleClip = "Sword_and_Shield_Pack_sword and shield idle (4)",
                WalkClip = "ANDARDOHEROI1",
                RunClip = "Running",
                Attack1Clip = "Sword_and_Shield_Pack_sword and shield attack (3)",
                Attack2Clip = "MAGIADEDEBUFF",
                Attack3Clip = "Sword_and_Shield_Pack_sword and shield casting",
                DodgeClip = "Sword_and_Shield_Pack_sword and shield 180 turn",
                BlockClip = "Sword_and_Shield_Pack_sword and shield block (2)",
                CastDefaultClip = "MAGIADEDEBUFF",
                VictoryClip = "ENDBATLEESPADAXIM", AfkClip = "IdleSOLDADOPARADO",
                Attack1Speed = 1.08f, Attack2Speed = 0.94f, Attack3Speed = 1.16f, SpineLeanDegrees = -4f, StrikeLungeMeters = 0.18f,
                PhilosophySignature = "Cirurgião das Certezas — estocadas frias de rapieira alternadas com cortes mentais precisos."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "hibrida_draconica", DisplayName = "Nyra Astria (Híbrida Dracônica)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_05_NyraAstria",
                IdleClip = "Idle_Authored_hibrida_draconica", IdleClipFallback = "Capoeira_Pack_ginga variation 1",
                CombatIdleClip = "Capoeira_Pack_ginga variation 2",
                WalkClip = "Capoeira_Pack_ginga forward",
                RunClip = "Running",
                Attack1Clip = "Capoeira_Pack_armada",
                Attack2Clip = "Capoeira_Pack_chapa-giratoria",
                Attack3Clip = "Capoeira_Pack_martelo 3",
                DodgeClip = "Capoeira_Pack_au to role",
                BlockClip = "Capoeira_Pack_esquiva 4",
                CastDefaultClip = "magiasummoner",
                VictoryClip = "COMEMORACAO", AfkClip = "parado",
                Attack1Speed = 1.14f, Attack2Speed = 1.22f, Attack3Speed = 1.16f, SpineLeanDegrees = 4f, StrikeLungeMeters = 0.38f,
                PhilosophySignature = "A Flor Dentro do Veneno — flexibilidade orgânica selvagem que se dobra ao vento sem quebrar."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "quebradora_sistemas", DisplayName = "Rhea Voss (Quebradora de Sistemas)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_06_RheaVoss",
                IdleClip = "Idle_Authored_quebradora_sistemas", IdleClipFallback = "Capoeira_Pack_ginga variation 3",
                CombatIdleClip = "Sword_and_Shield_Pack_sword and shield idle (2)",
                WalkClip = "Capoeira_Pack_ginga sideways 1",
                RunClip = "Running",
                Attack1Clip = "Capoeira_Pack_meia lua de compasso",
                Attack2Clip = "Sword_and_Shield_Pack_sword and shield slash (4)",
                Attack3Clip = "Capoeira_Pack_chapa giratoria 2",
                DodgeClip = "Capoeira_Pack_macaco side",
                BlockClip = "Capoeira_Pack_esquiva 5",
                CastDefaultClip = "magic cast 1",
                VictoryClip = "COMEMORACAO", AfkClip = "parado",
                Attack1Speed = 1.24f, Attack2Speed = 1.28f, Attack3Speed = 1.32f, SpineLeanDegrees = 5f, StrikeLungeMeters = 0.42f,
                PhilosophySignature = "Jailbreak na Nostalgia — ritmo rebelde que rasga loops com golpes giratórios antigravidade."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "mercenario_dimensional", DisplayName = "Kieran Ashvale (Mercenário Dimensional)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_07_KieranAshvale",
                IdleClip = "Idle_Authored_mercenario_dimensional", IdleClipFallback = "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1",
                CombatIdleClip = "Pro_Melee_Axe_Pack_standing idle looking ver. 2",
                WalkClip = "Pro_Melee_Axe_Pack_unarmed walk forward",
                RunClip = "Pro_Melee_Axe_Pack_unarmed run forward",
                Attack1Clip = "Pro_Melee_Axe_Pack_standing melee attack backhand",
                Attack2Clip = "Pro_Melee_Axe_Pack_standing melee run jump attack",
                Attack3Clip = "ataquecriticalandaumacasapratras",
                DodgeClip = "Capoeira_Pack_armada to esquiva",
                BlockClip = "Pro_Melee_Axe_Pack_standing block idle",
                CastDefaultClip = "Pro_Melee_Axe_Pack_standing melee attack 360 low",
                VictoryClip = "ENDBATLEESPADAXIM", AfkClip = "parado",
                Attack1Speed = 1.32f, Attack2Speed = 1.38f, Attack3Speed = 1.42f, SpineLeanDegrees = 7f, StrikeLungeMeters = 0.52f,
                PhilosophySignature = "Fenda Dimensional — cortes de alta velocidade em investida súbita e recuo tático."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "gemea_celeste", DisplayName = "Selene Vaelor (Gêmea Celeste)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor",
                IdleClip = "Idle_Authored_gemea_celeste", IdleClipFallback = "parado", CombatIdleClip = "ClassAnim_Stance_PsionicLevitate_F",
                WalkClip = "ANDARDOHEROI1", RunClip = "Running",
                Attack1Clip = "Magic Heal", Attack2Clip = "CastAnim_SolarSanctuary_Release_F", Attack3Clip = "Sword_and_Shield_Pack_sword and shield casting (2)",
                DodgeClip = "Capoeira_Pack_esquiva 2", CastDefaultClip = "Magic Heal",
                VictoryClip = "COMEMORACAO", AfkClip = "parado",
                Attack1Speed = 0.94f, Attack2Speed = 0.98f, Attack3Speed = 1.02f, SpineLeanDegrees = -6f, StrikeLungeMeters = 0.08f,
                PhilosophySignature = "Polaridade da Luz — gestos ascendentes serenos que harmonizam o campo."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "gemeo_abissal", DisplayName = "Noxian Vaelor (Gêmeo Abissal)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor",
                IdleClip = "Idle_Authored_gemeo_abissal", IdleClipFallback = "IdleSOLDADOPARADO", CombatIdleClip = "ClassAnim_Stance_VoidGreatsword_M",
                WalkClip = "ANDARDOHEROI1", RunClip = "Running",
                Attack1Clip = "MAGONEGRO", Attack2Clip = "MAGIADEDEBUFF", Attack3Clip = "Standing Melee Attack Downward",
                DodgeClip = "Capoeira_Pack_esquiva 3", CastDefaultClip = "MAGONEGRO",
                VictoryClip = "ENDBATLEESPADAXIM", AfkClip = "parado",
                Attack1Speed = 0.92f, Attack2Speed = 1.04f, Attack3Speed = 0.90f, SpineLeanDegrees = 6f, StrikeLungeMeters = 0.22f,
                PhilosophySignature = "Polaridade da Sombra — pressão abissal descendente em contraponto exato à irmã."
            });

            AddProfile(new CharacterMotionProfile
            {
                ProfileId = "corsario_estelar", DisplayName = "Darian Locke (Corsário Estelar)",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_09_DarianLocke",
                IdleClip = "Idle_Authored_corsario_estelar", IdleClipFallback = "Pro_Melee_Axe_Pack_unarmed idle looking ver. 2",
                CombatIdleClip = "Longbow_Locomotion_Pack_standing idle 01",
                WalkClip = "Longbow_Locomotion_Pack_standing walk forward",
                RunClip = "Longbow_Locomotion_Pack_standing run forward",
                Attack1Clip = "Pro_Melee_Axe_Pack_standing melee attack kick ver. 2",
                Attack2Clip = "Capoeira_Pack_troca 1",
                Attack3Clip = "Pro_Melee_Axe_Pack_standing melee attack 360 low",
                DodgeClip = "Capoeira_Pack_esquiva 1",
                CastDefaultClip = "WeaponAnim_DualPistol_Spin_M",
                VictoryClip = "COMEMORACAO", AfkClip = "parado",
                Attack1Speed = 1.20f, Attack2Speed = 1.26f, Attack3Speed = 1.18f, SpineLeanDegrees = 3f, StrikeLungeMeters = 0.36f,
                PhilosophySignature = "Sem Mapa e Sem Medo — estilo corsário malicioso com chutes, trocas de base e varredura de tridente."
            });

            // ==================== 22 CLASSES ARCANAS (22 COMBOS 100% ÚNICOS — ZERO CTRL+C / CTRL+V!) ====================
            AddClassProfile("sucateiro", "Models/Characters/Classes/Class_00_Sucateiro",
                "parado", "ANDARDOHEROI1", "Running",
                "batendoemobjeto", "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Pro_Melee_Axe_Pack_standing melee attack kick ver. 1", "CastAnim_AlchemyThrow_Release_M",
                1.12f, 1.06f, 1.18f, 5f, 0.28f, "Arcano 0 (O Louco) — improvisação corajosa de sobrevivente do ponto zero.");

            AddClassProfile("bio_alquimista", "Models/Characters/Classes/Class_01_BioAlquimista",
                "parado", "ANDARDOHEROI1", "Running",
                "ClassAnim_Combo_StaffArcane_1", "Capoeira_Pack_pontera", "Magic Heal", "CastAnim_AlchemyThrow_Release_M",
                1.16f, 1.12f, 1.02f, 1f, -0.10f, "Arcano I (O Mago) — precisão alquímica de cápsulas e transmutação viva.");

            AddClassProfile("luminar", "Models/Characters/Classes/Class_02_Luminar",
                "parado", "ANDARDOHEROI1", "Running",
                "ClassAnim_Spell_SolarSanctuary", "Magic Heal", "REVIVE", "CastAnim_SolarSanctuary_Release_F",
                0.90f, 0.95f, 0.88f, -6f, 0.05f, "Arcano II (A Sacerdotisa) — cadência solene e luminosa das nebulosas.");

            AddClassProfile("terraformador", "Models/Characters/Classes/Class_03_Terraformador",
                "Pro_Melee_Axe_Pack_standing idle", "Pro_Melee_Axe_Pack_standing walk forward", "Pro_Melee_Axe_Pack_standing run forward",
                "Standing Melee Attack Downward", "Pro_Melee_Axe_Pack_standing melee attack 360 low", "magiasummoner", "magiasummoner",
                0.92f, 0.98f, 0.90f, 4f, 0.24f, "Arcano III (A Imperatriz) — golpes telúricos que despertam o bioma sob os pés.");

            AddClassProfile("vanguarda", "Models/Characters/Classes/Class_04_Vanguarda",
                "Sword_and_Shield_Pack_sword and shield block idle", "ANDARDOHEROI1", "Running",
                "Sword_and_Shield_Pack_sword and shield kick", "Sword_and_Shield_Pack_sword and shield attack (4)", "Sword_and_Shield_Pack_sword and shield slash (3)", "Sword_and_Shield_Pack_sword and shield power up",
                0.96f, 0.94f, 1.02f, 2f, 0.30f, "Arcano IV (O Imperador) — autoridade blindada que quebra a guarda antes de avançar.");

            AddClassProfile("emissario", "Models/Characters/Classes/Class_05_Emissario",
                "IdleSOLDADOPARADO", "Longbow_Locomotion_Pack_standing walk forward", "Longbow_Locomotion_Pack_standing run forward",
                "WeaponAnim_Pistol_Snap_M", "WeaponAnim_Rifle_Burst_M", "Pro_Melee_Axe_Pack_standing taunt battlecry", "MAGIADEDEBUFF",
                1.06f, 1.14f, 1.00f, -3f, -0.14f, "Arcano V (O Hierofante) — retórica rúnica que dobra vontades antes do tiro acústico.");

            AddClassProfile("sintetizador", "Models/Characters/Classes/Class_06_Sintetizador",
                "parado", "ANDARDOHEROI1", "Running",
                "COMEMORACAO", "ClassAnim_Spell_ChronoAstrolabe", "magic cast 1", "COMEMORACAO",
                1.08f, 1.04f, 1.12f, -4f, 0.10f, "Arcano VI (Os Enamorados) — regência musical e ressonância harmônica em movimento.");

            AddClassProfile("lancador_orbital", "Models/Characters/Classes/Class_07_LancadorOrbital",
                "Pro_Melee_Axe_Pack_standing idle looking ver. 1", "Pro_Melee_Axe_Pack_standing walk forward", "Pro_Melee_Axe_Pack_standing run forward",
                "Pro_Melee_Axe_Pack_standing jump", "Pro_Melee_Axe_Pack_standing melee run jump attack", "Pro_Melee_Axe_Pack_standing melee attack 360 high", "Pro_Melee_Axe_Pack_standing melee run jump attack",
                1.16f, 1.24f, 1.10f, 6f, 0.48f, "Arcano VII (O Carro) — ímpeto vertical de queda orbital como um cometa.");

            AddClassProfile("cibermonge", "Models/Characters/Classes/Class_08_Cibermonge",
                "Capoeira_Pack_ginga variation 1", "Capoeira_Pack_ginga forward", "Running",
                "golpedaclassemonk", "Capoeira_Pack_martelo 2", "Capoeira_Pack_bencao", "Capoeira_Pack_bencao",
                1.22f, 1.32f, 1.42f, 6f, 0.40f, "Arcano VIII (A Força) — o próprio corpo como reator cinético em rajada crescente.");

            AddClassProfile("psionico", "Models/Characters/Classes/Class_09_Psionico",
                "IdleSOLDADOPARADO", "ANDARDOHEROI1", "Running",
                "MAGIADEDEBUFF", "magic cast 1", "Sword_and_Shield_Pack_sword and shield casting (2)", "MAGIADEDEBUFF",
                0.94f, 1.02f, 0.96f, -3f, 0.04f, "Arcano IX (O Eremita) — economia contemplativa e ataques silenciosos na mente.");

            AddClassProfile("cronomante_estelar", "Models/Characters/Classes/Class_10_CronomanteEstelar",
                "parado", "ANDARDOHEROI1", "Running",
                "magic cast 1", "magiasummoner", "REVIVE", "magiasummoner",
                0.80f, 1.34f, 0.86f, -5f, 0.06f, "Arcano X (A Roda da Fortuna) — cadência assimétrica simulando dilatação do tempo.");

            AddClassProfile("ronin_cristal", "Models/Characters/Classes/Class_11_RoninCristal",
                "Sword_and_Shield_Pack_sword and shield idle (4)", "ANDARDOHEROI1", "Running",
                "Sword_and_Shield_Pack_sword and shield slash (5)", "Sword_and_Shield_Pack_sword and shield attack (2)", "ENDBATLEESPADAXIM", "ENDBATLEESPADAXIM",
                1.28f, 1.34f, 0.92f, -1f, 0.36f, "Arcano XI (A Justiça) — corte Iaido instantâneo seguido de calma Zanshin absoluta.");

            AddClassProfile("saqueador", "Models/Characters/Classes/Class_12_Saqueador",
                "Capoeira_Pack_ginga variation 2", "Capoeira_Pack_ginga sideways 1", "Running",
                "Capoeira_Pack_rasteira 1", "Capoeira_Pack_rasteira 2", "Capoeira_Pack_troca 1", "Capoeira_Pack_rasteira 2",
                1.28f, 1.34f, 1.36f, 10f, 0.44f, "Arcano XII (O Enforcado) — postura baixa oportunista que ataca pelos ângulos cegos.");

            AddClassProfile("cavaleiro_vazio", "Models/Characters/Classes/Class_13_CavaleiroVazio",
                "Pro_Melee_Axe_Pack_standing idle", "Pro_Melee_Axe_Pack_standing walk forward", "Pro_Melee_Axe_Pack_standing run forward",
                "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2", "MAGONEGRO", "MAGONEGRO",
                0.84f, 0.88f, 0.82f, 8f, 0.32f, "Arcano XIII (A Morte) — gravidade opressiva, golpes lentos e inevitáveis do vazio.");

            AddClassProfile("oraculo_quantico", "Models/Characters/Classes/Class_14_OraculoQuantico",
                "parado", "ANDARDOHEROI1", "Running",
                "CastAnim_ChronoAstrolabe_Release_F", "magic cast 1", "ClassAnim_Spell_ChronoAstrolabe", "CastAnim_ChronoAstrolabe_Release_F",
                0.96f, 1.08f, 0.94f, -5f, 0.05f, "Arcano XIV (A Temperança) — fluxo medido e reversão serena da causalidade.");

            AddClassProfile("arcanista_plasma", "Models/Characters/Classes/Class_15_ArcanistaPlasma",
                "ClassAnim_Stance_StaffArcane_M", "ANDARDOHEROI1", "Running",
                "MAGONEGRO", "magic cast 1", "magiasummoner", "MAGONEGRO",
                1.10f, 1.18f, 0.94f, 5f, 0.16f, "Arcano XV (O Diabo) — canalização intensa e descarga explosiva de fissão.");

            AddClassProfile("atirador_fotons", "Models/Characters/Classes/Class_16_AtiradorFotons",
                "Longbow_Locomotion_Pack_standing idle 01", "Longbow_Locomotion_Pack_standing walk forward", "Longbow_Locomotion_Pack_standing run forward",
                "WeaponAnim_Bow_PowerShot_M", "WeaponAnim_Bow_RapidShot_M", "ESQUIVA ESPECIAL - HABILIDADE UNICA DE ARQUEIRO QUE PRECISA SER APRENDIDA", "CastAnim_PhotonPrecision_Release_M",
                0.92f, 1.16f, 1.24f, -1f, -0.24f, "Arcano XVI (A Torre) — precisão óptica imóvel seguida de disparo e reposicionamento.");

            AddClassProfile("tecela_neon", "Models/Characters/Classes/Class_17_TecelaNeon",
                "parado", "Capoeira_Pack_ginga sideways 2", "Running",
                "Capoeira_Pack_chapa-giratoria", "Capoeira_Pack_meia lua de compasso", "Capoeira_Pack_au", "magic cast 1",
                1.18f, 1.24f, 1.28f, -2f, 0.34f, "Arcano XVII (A Estrela) — dança hipnótica contínua tecendo véus de néon.");

            AddClassProfile("espectro_fase", "Models/Characters/Classes/Class_18_EspectroFase",
                "Capoeira_Pack_ginga variation 3", "Capoeira_Pack_ginga forward", "Running",
                "Capoeira_Pack_queshada 1", "Capoeira_Pack_macaco side", "Capoeira_Pack_martelo do chau sem mao", "Capoeira_Pack_macaco side",
                1.34f, 1.40f, 1.44f, 9f, 0.50f, "Arcano XVIII (A Lua) — fintas aéreas fantasmas sem peso no solo.");

            AddClassProfile("invocador_cosmico", "Models/Characters/Classes/Class_19_InvocadorCosmico",
                "parado", "ANDARDOHEROI1", "Running",
                "magiasummoner", "ClassAnim_Spell_CosmicSummon", "REVIVE", "magiasummoner",
                0.86f, 0.92f, 0.84f, -6f, 0.04f, "Arcano XIX (O Sol) — postura reverente erguida convocando constelações.");

            AddClassProfile("holografico", "Models/Characters/Classes/Class_20_Holografico",
                "Capoeira_Pack_capoeira", "ANDARDOHEROI1", "Running",
                "Capoeira_Pack_capoeira", "Capoeira_Pack_capoeira (3)", "Capoeira_Pack_chapaeu de couro", "magic cast 1",
                1.16f, 1.22f, 1.26f, 0f, 0.26f, "Arcano XX (O Julgamento) — reflexo mutante imprevisível em constante variação.");

            AddClassProfile("nucleo_primordial", "Models/Characters/Classes/Class_21_NucleoPrimordial",
                "Sword_and_Shield_Pack_sword and shield idle", "ANDARDOHEROI1", "Running",
                "Sword_and_Shield_Pack_sword and shield power up", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", "magiasummoner", "magiasummoner",
                1.02f, 1.08f, 0.96f, -4f, 0.30f, "Arcano XXI (O Mundo) — síntese suprema unindo espada soberana e energia cósmica.");

            // Classe Especial Secreta (23ª classe — fora de _profiles para preservar os 34 perfis base)
            _specialCosmicMageProfile = new CharacterMotionProfile
            {
                ProfileId = "arconte_eter",
                DisplayName = "Arconte do Éter",
                ModelResourcePath = "Models/Characters/Classes/Class_21_NucleoPrimordial",
                IdleClip = "Idle_Authored_arconte_eter",
                IdleClipFallback = CharacterIdlePersonalityCatalog.IdleParadoMasculino,
                CombatIdleClip = "ClassAnim_Stance_PsionicLevitate_M",
                WalkClip = "ANDARDOHEROI1",
                RunClip = "Running",
                Attack1Clip = "ClassAnim_Combo_PsionicWave_3",
                Attack2Clip = "ClassAnim_Spell_ChronoAstrolabe",
                Attack3Clip = "ClassAnim_Spell_CosmicSummon",
                CastDefaultClip = "ClassAnim_Spell_CosmicSummon",
                AfkClip = "Idle_Authored_arconte_eter",
                VictoryClip = "COMEMORACAO",
                Attack1Speed = 1.04f,
                Attack2Speed = 1.08f,
                Attack3Speed = 1.00f,
                SpineLeanDegrees = -5f,
                StrikeLungeMeters = 0.22f,
                PhilosophySignature = "Classe Secreta (Arconte do Éter) — postura de asas cósmicas assimétricas canalizando meteoros astrais."
            };
        }

        // Idles autorados por classe (Blender, docs/hero_pose_pipeline): IdleClip = Idle_Authored_<id>, fallback = idle antigo.
        // Um id por linha; o pipeline (wire.py) acrescenta aqui a cada personagem fechado.
        private static readonly HashSet<string> AuthoredClassIdles = new HashSet<string>(StringComparer.Ordinal)
        {
            "sucateiro",
            "bio_alquimista",
            "luminar",
            "terraformador",
            "vanguarda",
            "emissario",
            "sintetizador",
            "lancador_orbital",
            "cibermonge",
            "psionico",
            "cronomante_estelar",
            "ronin_cristal",
            "saqueador",
            "cavaleiro_vazio",
            "oraculo_quantico",
            "arcanista_plasma",
            "atirador_fotons",
            "tecela_neon",
            "espectro_fase",
            "invocador_cosmico",
            "holografico",
            "nucleo_primordial",
        };

        private static void AddClassProfile(
            string id, string modelPath, string idle, string walk, string run,
            string atk1, string atk2, string atk3, string cast,
            float spd1, float spd2, float spd3, float spineLeanDeg, float lungeMeters, string philosophy)
        {
            AddProfile(new CharacterMotionProfile
            {
                ProfileId = id,
                DisplayName = id,
                ModelResourcePath = modelPath,
                IdleClip = AuthoredClassIdles.Contains(id) ? "Idle_Authored_" + id : idle,
                IdleClipFallback = AuthoredClassIdles.Contains(id) ? idle : null,
                CombatIdleClip = idle,
                WalkClip = walk,
                RunClip = run,
                Attack1Clip = atk1,
                Attack2Clip = atk2,
                Attack3Clip = atk3,
                CastDefaultClip = cast,
                Attack1Speed = spd1,
                Attack2Speed = spd2,
                Attack3Speed = spd3,
                SpineLeanDegrees = spineLeanDeg,
                StrikeLungeMeters = lungeMeters,
                PhilosophySignature = philosophy
            });
        }

        private static void RegisterAllUniqueSkillChoreographies()
        {
            // Fallback golpe básico & skills legadas
            AddSkill("skill_basic_strike", "Sword_and_Shield_Pack_sword and shield slash", MagicArtEffectPattern.BasicAetherSlash, Hex("#E6F4FF"), Hex("#1AF0FF"), 1.15f, 0.28f, 0.85f, 0.08f);
            AddSkill("skill_revive_spark", "REVIVE", MagicArtEffectPattern.SparkCoreReanimate, Hex("#FFF6C2"), Hex("#38D6FF"), 1.0f, 0.48f, 1.15f, 0.14f);

            // 1. Sucateiro (4 skills únicas)
            AddSkill("suc_focus", "Pro_Melee_Axe_Pack_standing taunt chest thump", MagicArtEffectPattern.SteamOverdriveAura, Hex("#FFAE42"), Hex("#FFE5A3"), 1.05f, 0.32f, 1.0f, 0.08f);
            AddSkill("suc_rush",  "Pro_Melee_Axe_Pack_standing melee attack kick ver. 1", MagicArtEffectPattern.KineticDustRush, Hex("#F2F5FA"), Hex("#D4A75A"), 1.25f, 0.25f, 1.05f, 0.14f);
            AddSkill("suc_stone", "Capoeira_Pack_pontera", MagicArtEffectPattern.ScrapArcProjectile, Hex("#B8986E"), Hex("#FFCF6B"), 1.15f, 0.30f, 0.90f, 0.10f);
            AddSkill("suc_salve", "CastAnim_AlchemyThrow_Release_M", MagicArtEffectPattern.MedicMistBurst, Hex("#E8FFF8"), Hex("#5EF2C2"), 1.0f, 0.35f, 0.95f, 0.04f);

            // 2. Bio-Alquimista (4 skills únicas)
            AddSkill("alq_soro",   "ClassAnim_Spell_AlchemyThrow", MagicArtEffectPattern.EmeraldCapsuleSplash, Hex("#2EE59D"), Hex("#A8FFD9"), 1.15f, 0.34f, 1.0f, 0.05f);
            AddSkill("alq_eter",   "Magic Heal", MagicArtEffectPattern.AetherAmpouleMist, Hex("#38B6FF"), Hex("#FFE07A"), 1.05f, 0.38f, 1.05f, 0.05f);
            AddSkill("alq_purif",  "CastAnim_SolarSanctuary_Release_M", MagicArtEffectPattern.PanaceaCleanseHalo, Hex("#FFFFFF"), Hex("#64F4FF"), 1.10f, 0.36f, 1.0f, 0.04f);
            AddSkill("alq_desfib", "REVIVE", MagicArtEffectPattern.VitalSparkDefib, Hex("#FFD95A"), Hex("#FFFFFF"), 1.0f, 0.42f, 1.15f, 0.12f);

            // 3. Vanguarda (2 skills únicas)
            AddSkill("van_rend_eq", "Pro_Melee_Axe_Pack_standing melee attack downward", MagicArtEffectPattern.ArmorShatterCleave, Hex("#FF8838"), Hex("#FFD89B"), 0.95f, 0.38f, 1.2f, 0.22f);
            AddSkill("van_rend_st", "Sword_and_Shield_Pack_sword and shield attack (4)", MagicArtEffectPattern.IronSealDrain, Hex("#9FAAC2"), Hex("#FF5E5E"), 1.0f, 0.36f, 1.1f, 0.16f);

            // 4. Atirador de Fótons
            AddSkill("ati_carga", "WeaponAnim_Bow_PowerShot_M", MagicArtEffectPattern.SolarChargeOpticalBeam, Hex("#FFFFFF"), Hex("#1AF0FF"), 0.88f, 0.45f, 1.25f, 0.18f);

            // 5. Cibermonge (8 skills únicas — cada uma com golpe Capoeira/Monk distinto!)
            AddSkill("mon_spin",   "Capoeira_Pack_chapa-giratoria", MagicArtEffectPattern.WhirlwindChiRing, Hex("#FFD04B"), Hex("#FFF2B8"), 1.15f, 0.30f, 1.25f, 0.16f);
            AddSkill("mon_rep",    "golpedaclassemonk", MagicArtEffectPattern.HydraulicFlurryStrikes, Hex("#FF7828"), Hex("#FFD454"), 1.35f, 0.24f, 1.1f, 0.18f);
            AddSkill("mon_aura",   "Capoeira_Pack_bencao", MagicArtEffectPattern.CompressedAuraSphere, Hex("#F5C747"), Hex("#64E8FF"), 1.10f, 0.32f, 1.05f, 0.14f);
            AddSkill("mon_shock",  "Capoeira_Pack_martelo do chau", MagicArtEffectPattern.TectonicLineShockwave, Hex("#FFB833"), Hex("#FFF0A6"), 1.0f, 0.36f, 1.35f, 0.24f);
            AddSkill("mon_doom",   "Capoeira_Pack_chapa 2", MagicArtEffectPattern.CollapseDoomPalm, Hex("#8E3BFF"), Hex("#2D0A4E"), 0.95f, 0.38f, 1.15f, 0.20f);
            AddSkill("mon_purif",  "Capoeira_Pack_capoeira (2)", MagicArtEffectPattern.PureWhiteDetoxWave, Hex("#FFFFFF"), Hex("#B8F4FF"), 1.05f, 0.34f, 1.1f, 0.06f);
            AddSkill("mon_chakra", "CastAnim_CyberMonkChi_Release_M", MagicArtEffectPattern.ChakraLotusRise, Hex("#FFD95A"), Hex("#2EE59D"), 0.92f, 0.40f, 1.15f, 0.06f);
            AddSkill("mon_rev",    "REVIVE", MagicArtEffectPattern.ChiVitalityRevive, Hex("#FFF6C4"), Hex("#5EF2B8"), 1.0f, 0.45f, 1.2f, 0.10f);

            // 6. Saqueador (2 skills únicas)
            AddSkill("saq_steal", "Capoeira_Pack_rasteira 2", MagicArtEffectPattern.MagneticGrappleSiphon, Hex("#DCE6F5"), Hex("#1AF0FF"), 1.28f, 0.25f, 1.0f, 0.08f);
            AddSkill("saq_charm", "Capoeira_Pack_au", MagicArtEffectPattern.RoseStardustCharm, Hex("#FF6EB4"), Hex("#FFE08A"), 1.10f, 0.36f, 1.1f, 0.05f);

            // 7. Luminar (7 skills únicas)
            AddSkill("lum_cure",    "Magic Heal", MagicArtEffectPattern.SolarEclipseCureColumn, Hex("#FFE47A"), Hex("#7CEEFF"), 1.0f, 0.38f, 1.15f, 0.06f);
            AddSkill("lum_raise",   "REVIVE", MagicArtEffectPattern.AuroraWingsResurrect, Hex("#FFFDF0"), Hex("#FFD75E"), 0.92f, 0.50f, 1.35f, 0.12f);
            AddSkill("lum_reraise", "ClassAnim_Spell_SolarSanctuary", MagicArtEffectPattern.PhoenixEmberReraise, Hex("#FFFFFF"), Hex("#FF9E42"), 1.05f, 0.40f, 1.1f, 0.08f);
            AddSkill("lum_regen",   "CastAnim_SolarSanctuary_Release_F", MagicArtEffectPattern.JadePollenCross, Hex("#22F288"), Hex("#9BFF52"), 1.0f, 0.36f, 1.18f, 0.06f);
            AddSkill("lum_prot",    "Sword_and_Shield_Pack_sword and shield casting", MagicArtEffectPattern.ConcentricAegisDome, Hex("#F5C747"), Hex("#C8DCFF"), 1.0f, 0.40f, 1.25f, 0.08f);
            AddSkill("lum_esuna",   "magic cast 1", MagicArtEffectPattern.LuminarPrismEsuna, Hex("#FFFFFF"), Hex("#7CEBFF"), 1.12f, 0.34f, 1.15f, 0.06f);
            AddSkill("lum_holy",    "magiasummoner", MagicArtEffectPattern.SolarOrbsHolyPillar, Hex("#FFF6C4"), Hex("#FFD03B"), 0.86f, 0.56f, 1.55f, 0.28f);

            // 8. Arcanista de Plasma (6 skills únicas)
            AddSkill("arc_fire",  "MAGONEGRO", MagicArtEffectPattern.MiniStarThermobaric, Hex("#FF6A1A"), Hex("#FFD94A"), 1.05f, 0.40f, 1.3f, 0.22f);
            AddSkill("arc_thun",  "magic cast 1", MagicArtEffectPattern.ForkedIonicLightning, Hex("#38D6FF"), Hex("#FFFFFF"), 1.18f, 0.34f, 1.35f, 0.24f);
            AddSkill("arc_bliz",  "MAGIADEDEBUFF", MagicArtEffectPattern.CryoGlacierStalagmites, Hex("#7BEBFF"), Hex("#D8FAFF"), 1.0f, 0.40f, 1.3f, 0.18f);
            AddSkill("arc_pois",  "Capoeira_Pack_chapaeu de couro", MagicArtEffectPattern.ToxicVortexMutagen, Hex("#7CFF3A"), Hex("#9A42FF"), 1.05f, 0.38f, 1.2f, 0.12f);
            AddSkill("arc_death", "Pro_Melee_Axe_Pack_standing melee attack backhand", MagicArtEffectPattern.CrimsonReaperVortex, Hex("#D91E36"), Hex("#1A0524"), 0.90f, 0.48f, 1.4f, 0.26f);
            AddSkill("arc_flare", "magiasummoner", MagicArtEffectPattern.StellarFlareSupernova, Hex("#48D8FF"), Hex("#FFFFFF"), 0.82f, 0.58f, 1.7f, 0.34f);

            // 9. Psiônico (4 skills únicas)
            AddSkill("psi_debuffs", "MAGIADEDEBUFF", MagicArtEffectPattern.PsychicEyeMindWave, Hex("#B45EFF"), Hex("#3E1A78"), 1.08f, 0.36f, 1.15f, 0.12f);
            AddSkill("psi_drain",   "Sword_and_Shield_Pack_sword and shield casting (2)", MagicArtEffectPattern.SiphonTendrilStreams, Hex("#E83A64"), Hex("#529BFF"), 1.0f, 0.38f, 1.2f, 0.14f);
            AddSkill("psi_faith",   "CastAnim_PsionicDominion_Release_M", MagicArtEffectPattern.AstralSignalSeal, Hex("#66C2FF"), Hex("#FFFFFF"), 1.05f, 0.36f, 1.15f, 0.08f);
            AddSkill("psi_petrify", "Standing Melee Attack Downward", MagicArtEffectPattern.QuartzPetrifySpikes, Hex("#8EA0B5"), Hex("#48607A"), 0.94f, 0.42f, 1.25f, 0.20f);

            // 10. Cronomante Estelar (6 skills únicas)
            AddSkill("cro_haste",     "magic cast 1", MagicArtEffectPattern.AstrolabeTimeShift, Hex("#FFD95A"), Hex("#5AC8FF"), 1.15f, 0.34f, 1.2f, 0.08f);
            AddSkill("cro_stop",      "MAGIADEDEBUFF", MagicArtEffectPattern.ChronoHourglassFreeze, Hex("#9BE8FF"), Hex("#F5C747"), 0.92f, 0.44f, 1.3f, 0.16f);
            AddSkill("cro_grav_util", "Sword_and_Shield_Pack_sword and shield casting", MagicArtEffectPattern.GravityPrismShift, Hex("#7F4CFF"), Hex("#64D2FF"), 1.05f, 0.36f, 1.15f, 0.10f);
            AddSkill("cro_quick",     "ClassAnim_Spell_ChronoAstrolabe", MagicArtEffectPattern.GoldenRiftQuickJump, Hex("#FFE169"), Hex("#FFFFFF"), 1.25f, 0.28f, 1.2f, 0.10f);
            AddSkill("cro_grav",      "MAGONEGRO", MagicArtEffectPattern.BlackHoleImplosion, Hex("#6E1AFF"), Hex("#0D0518"), 0.88f, 0.50f, 1.5f, 0.28f);
            AddSkill("cro_meteor",    "magiasummoner", MagicArtEffectPattern.DiagonalMeteorShower, Hex("#FF7A29"), Hex("#A347FF"), 0.80f, 0.58f, 1.75f, 0.36f);

            // 11–21. Terraformador, Lançador, Emissário, Invocador, Ronin, Espectro, Oráculo, Bardo, Tecelã, Holográfico, Cavaleiro do Vazio
            AddSkill("ter_biomas", "Pro_Melee_Axe_Pack_standing melee attack 360 low", MagicArtEffectPattern.BiomeElementalEruption, Hex("#36E088"), Hex("#FF9E38"), 1.08f, 0.34f, 1.35f, 0.20f);
            AddSkill("lan_jump",   "Pro_Melee_Axe_Pack_standing melee run jump attack", MagicArtEffectPattern.OrbitalMachConeDrop, Hex("#42C2FF"), Hex("#FFFFFF"), 1.15f, 0.42f, 1.45f, 0.28f);
            AddSkill("emi_rec",    "CastAnim_PsionicDominion_Release_M", MagicArtEffectPattern.AcousticResonanceRings, Hex("#F5C747"), Hex("#5CE8FF"), 1.05f, 0.34f, 1.15f, 0.08f);
            AddSkill("emi_freq",   "Pro_Melee_Axe_Pack_standing taunt battlecry", MagicArtEffectPattern.NeuralFrequencyDistort, Hex("#FF4D6A"), Hex("#FFD059"), 1.08f, 0.34f, 1.2f, 0.14f);
            AddSkill("inv_elem",   "magiasummoner", MagicArtEffectPattern.CelestialPortalColossus, Hex("#FFB833"), Hex("#38D6FF"), 0.84f, 0.54f, 1.65f, 0.30f);
            AddSkill("inv_sup",    "ClassAnim_Spell_CosmicSummon", MagicArtEffectPattern.LuminousAegisBlessing, Hex("#FFF4C2"), Hex("#7CEBFF"), 0.95f, 0.44f, 1.4f, 0.10f);
            AddSkill("inv_ult",    "REVIVE", MagicArtEffectPattern.NebulaDragonEclipse, Hex("#F5C747"), Hex("#8A3BFF"), 0.78f, 0.62f, 1.9f, 0.40f);
            AddSkill("ron_atk",    "Sword_and_Shield_Pack_sword and shield slash (5)", MagicArtEffectPattern.CrystalIaidoCrescent, Hex("#2CF0FF"), Hex("#FF4878"), 1.22f, 0.28f, 1.45f, 0.22f);
            AddSkill("ron_sup",    "ENDBATLEESPADAXIM", MagicArtEffectPattern.TurquoisePetalSanctuary, Hex("#38F2D6"), Hex("#FFF2B8"), 1.02f, 0.38f, 1.3f, 0.08f);
            AddSkill("esp_throw",  "Capoeira_Pack_meia lua de compasso back", MagicArtEffectPattern.ShadowSmokePlasmaThrow, Hex("#99A8FF"), Hex("#24F0FF"), 1.32f, 0.24f, 1.15f, 0.16f);
            // Oráculo Quântico (7 Magias Exclusivas de Tempo & Rollback — 0 duplicatas!)
            AddSkill("ora_chrono_dart",      "magic cast 1",     MagicArtEffectPattern.ChronoDartShardBeam,         Hex("#FFE066"), Hex("#3CEBFF"), 1.08f, 0.30f, 1.25f, 0.14f);
            AddSkill("ora_time_dilation",    "MAGIADEDEBUFF",    MagicArtEffectPattern.TimeDilationBubbleCross,     Hex("#42D8FF"), Hex("#FFD25A"), 0.96f, 0.40f, 1.45f, 0.18f);
            AddSkill("ora_stasis_prison",    "MAGONEGRO",        MagicArtEffectPattern.StasisPrisonCrystalCage,     Hex("#8BEAFF"), Hex("#FFFFFF"), 0.92f, 0.44f, 1.40f, 0.20f);
            AddSkill("ora_rollback",         "CastAnim_ChronoAstrolabe_Release_F", MagicArtEffectPattern.QuantumRollbackRewindSpiral, Hex("#FFD966"), Hex("#2AF5D2"), 0.90f, 0.38f, 1.50f, 0.12f);
            AddSkill("ora_echo_cast",        "magic cast 1",     MagicArtEffectPattern.TemporalEchoTwinAfterimage,  Hex("#5CE8FF"), Hex("#FFE57F"), 1.14f, 0.28f, 1.30f, 0.16f);
            AddSkill("ora_accelerate_pulse", "REVIVE",           MagicArtEffectPattern.ClockworkAccelerateRings,    Hex("#FFE270"), Hex("#7CEBFF"), 1.04f, 0.32f, 1.35f, 0.10f);
            AddSkill("ora_temporal_collapse","magiasummoner",    MagicArtEffectPattern.HourglassCollapseNova,       Hex("#FFD44D"), Hex("#8A4FFF"), 0.82f, 0.52f, 1.75f, 0.34f);
            AddSkill("sin_song",   "CastAnim_SolarSanctuary_Release_F", MagicArtEffectPattern.HarmonicLaserRibbons, Hex("#FFD95A"), Hex("#2EE5C8"), 1.0f, 0.40f, 1.4f, 0.06f);
            AddSkill("tec_dance",  "magic cast 1", MagicArtEffectPattern.NeonVeilEntropyRings, Hex("#FF42B8"), Hex("#5E42FF"), 1.08f, 0.38f, 1.45f, 0.12f);
            AddSkill("hol_mimic",  "Capoeira_Pack_capoeira (3)", MagicArtEffectPattern.HologramScanlineMimic, Hex("#1AF0FF"), Hex("#C77DFF"), 1.15f, 0.32f, 1.25f, 0.10f);
            AddSkill("cav_sang",   "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1", MagicArtEffectPattern.SanguineVoidPillars, Hex("#E61C38"), Hex("#1C0616"), 1.02f, 0.36f, 1.35f, 0.24f);
            AddSkill("cav_abis",   "Pro_Melee_Axe_Pack_standing melee attack horizontal", MagicArtEffectPattern.AbyssalManaSlash, Hex("#7A2BFF"), Hex("#2EC8FF"), 1.08f, 0.34f, 1.35f, 0.20f);
            AddSkill("cav_rupt",   "Pro_Melee_Axe_Pack_standing melee attack 360 high", MagicArtEffectPattern.RuptureShadowCross, Hex("#FF2A4B"), Hex("#240A2E"), 1.0f, 0.38f, 1.4f, 0.26f);
            AddSkill("cav_onda",   "Standing Melee Attack Downward", MagicArtEffectPattern.DarkMatterGroundRift, Hex("#3A0A52"), Hex("#FF3355"), 0.94f, 0.42f, 1.55f, 0.30f);
            AddSkill("cav_colap",  "MAGONEGRO", MagicArtEffectPattern.GravitationalVoidSphere, Hex("#C4123B"), Hex("#0A0314"), 0.85f, 0.52f, 1.7f, 0.36f);

            // ==================== 9 HERÓIS LENDÁRIOS — HABILIDADES EXCLUSIVAS ====================
            // Angelica Solis (5 skills exclusivas!)
            AddSkill("leg_pal_stasis", "Sword_and_Shield_Pack_sword and shield power up", MagicArtEffectPattern.SolarStasisFivePillars, Hex("#FFE066"), Hex("#7AE8FF"), 0.96f, 0.42f, 1.5f, 0.24f);
            AddSkill("leg_pal_split",  "Sword_and_Shield_Pack_sword and shield attack (2)", MagicArtEffectPattern.SeismicGoldFissure, Hex("#3AA8FF"), Hex("#FFD74B"), 1.04f, 0.36f, 1.45f, 0.26f);
            AddSkill("leg_pal_crush",  "Sword_and_Shield_Pack_sword and shield slash (4)", MagicArtEffectPattern.AnnihilatorSolarCross, Hex("#FFF6C4"), Hex("#FF9E2C"), 1.10f, 0.34f, 1.5f, 0.28f);
            AddSkill("leg_pal_light",  "Sword_and_Shield_Pack_sword and shield casting (2)", MagicArtEffectPattern.HeavenlyLightningBlade, Hex("#FFE866"), Hex("#FFFFFF"), 0.90f, 0.48f, 1.65f, 0.32f);
            AddSkill("leg_pal_nova",   "Sword_and_Shield_Pack_sword and shield slash (5)", MagicArtEffectPattern.HolySupernovaLine, Hex("#FFCC33"), Hex("#FFF9E0"), 0.88f, 0.44f, 1.7f, 0.34f);

            // Valerius Korr
            AddSkill("leg_orl_all", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", MagicArtEffectPattern.ArchonSilverStormSlash, Hex("#DCE8FF"), Hex("#FF9A2E"), 1.08f, 0.34f, 1.75f, 0.36f);

            // Dante Ferros (3 tiros cirúrgicos exclusivos!)
            AddSkill("leg_mus_leg",  "WeaponAnim_Rifle_Burst_M", MagicArtEffectPattern.LaserLockGravityClamp, Hex("#FF2E38"), Hex("#7F4CFF"), 1.15f, 0.32f, 1.25f, 0.16f);
            AddSkill("leg_mus_arm",  "WeaponAnim_Rifle_Snipe_M", MagicArtEffectPattern.ActuatorShockSnipe, Hex("#FF8A2B"), Hex("#FFE169"), 1.20f, 0.28f, 1.25f, 0.18f);
            AddSkill("leg_mus_seal", "WeaponAnim_Rifle_Finisher4_M", MagicArtEffectPattern.PurifierSilverRuneShot, Hex("#FFFFFF"), Hex("#FFD966"), 1.08f, 0.38f, 1.35f, 0.22f);

            // Lucien Vey (3 cortes neurais exclusivos!)
            AddSkill("leg_beo_cuts",   "MAGIADEDEBUFF", MagicArtEffectPattern.IndigoMistScytheCut, Hex("#8E42FF"), Hex("#32146E"), 1.12f, 0.34f, 1.35f, 0.18f);
            AddSkill("leg_beo_shock",  "Sword_and_Shield_Pack_sword and shield attack (3)", MagicArtEffectPattern.CrimsonVengeanceBeam, Hex("#F02642"), Hex("#FF8E72"), 1.05f, 0.36f, 1.5f, 0.28f);
            AddSkill("leg_beo_dispel", "Sword_and_Shield_Pack_sword and shield casting", MagicArtEffectPattern.SilverDispelShatter, Hex("#EBF4FF"), Hex("#80D4FF"), 1.15f, 0.32f, 1.3f, 0.16f);

            // Nyra Astria (3 sopros/poderes dracônicos exclusivos!)
            AddSkill("leg_rei_breath", "Capoeira_Pack_armada", MagicArtEffectPattern.DraconicWingsBreathCone, Hex("#2EE59D"), Hex("#FFD95A"), 1.05f, 0.36f, 1.5f, 0.22f);
            AddSkill("leg_rei_bond",   "magiasummoner", MagicArtEffectPattern.AncestralDragonRoarPillar, Hex("#FFD04B"), Hex("#5CE8D6"), 0.96f, 0.42f, 1.45f, 0.18f);
            AddSkill("leg_rei_holy",   "Capoeira_Pack_martelo 3", MagicArtEffectPattern.FallingStarsJudgement, Hex("#FFF2A6"), Hex("#48D8FF"), 0.92f, 0.44f, 1.65f, 0.28f);

            // Rhea Voss
            AddSkill("leg_mel_crush", "Capoeira_Pack_chapa giratoria 2", MagicArtEffectPattern.HarmonicArmorDemolish, Hex("#FF2E5B"), Hex("#FFD95A"), 1.18f, 0.32f, 1.5f, 0.26f);

            // Kieran Ashvale (2 overdrives dimensionais exclusivos!)
            AddSkill("leg_cld_braver", "Pro_Melee_Axe_Pack_standing melee run jump attack", MagicArtEffectPattern.TurquoiseRiftSlashWave, Hex("#1AF0FF"), Hex("#2EE59D"), 1.18f, 0.30f, 1.5f, 0.26f);
            AddSkill("leg_cld_ult",    "ataquecriticalandaumacasapratras", MagicArtEffectPattern.DimensionalOmnislash, Hex("#24FFF0"), Hex("#FFFFFF"), 1.25f, 0.28f, 1.85f, 0.38f);

            // Selene & Noxian Vaelor
            AddSkill("leg_gem_storm", "magiasummoner", MagicArtEffectPattern.TwinPolarityAnomalyStorm, Hex("#FFD966"), Hex("#7F2BFF"), 0.94f, 0.44f, 1.65f, 0.30f);

            // Darian Locke (3 técnicas corsárias exclusivas!)
            AddSkill("leg_bal_plunder", "Capoeira_Pack_troca 1", MagicArtEffectPattern.GoldenHookPlunder, Hex("#F5C747"), Hex("#2EE8FF"), 1.22f, 0.28f, 1.25f, 0.14f);
            AddSkill("leg_bal_snipe",   "WeaponAnim_DualPistol_Cross_M", MagicArtEffectPattern.CorsairTwinRailSnipe, Hex("#38B6FF"), Hex("#F5C747"), 1.18f, 0.30f, 1.3f, 0.18f);
            AddSkill("leg_bal_barrage", "WeaponAnim_DualPistol_Finisher4_M", MagicArtEffectPattern.OrbitalStarBarrage, Hex("#38D6FF"), Hex("#FFD95A"), 1.16f, 0.32f, 1.6f, 0.30f);

            // 143 Skills Desmembradas, Núcleo Primordial, Lendários, Graduação & Espécies (100% exclusivas, ZERO fallback!)
            SplitSkillChoreographyCatalog.RegisterAllExpandedSkillChoreographies(AddSkill);
            RegisterProtagonistSkillsFromAliases();
            RegisterSpecialWeaponStormAndRelicChoreographies();
        }

        private static void RegisterSpecialWeaponStormAndRelicChoreographies()
        {
            // Corrige alias quebrado de eter_cadeia_entropia e garante 100% das Weapon Skills, Storm Pilot, Relíquia e Heranças!
            AddSkill("eter_cadeia_entropia",  "MAGONEGRO", MagicArtEffectPattern.SingularityGravityWell, Hex("#C248FF"), Hex("#24F0FF"), 0.96f, 0.42f, 1.56f, 0.28f);
            AddSkill("relic_raizes_genese",   "magiasummoner", MagicArtEffectPattern.TectonicAmberStonePillars, Hex("#2EE898"), Hex("#FFD452"), 0.92f, 0.42f, 1.65f, 0.30f);

            // 10 Weapon Skills FFXI
            AddSkill("ws_savage_blade",       "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", MagicArtEffectPattern.ValeriusSolarLightningCleave, Hex("#FFD84D"), Hex("#FF6828"), 1.12f, 0.32f, 1.52f, 0.28f);
            AddSkill("ws_requiescat",         "Sword_and_Shield_Pack_sword and shield slash (5)", MagicArtEffectPattern.MasamuneThousandCuts, Hex("#B88CFF"), Hex("#48E8FF"), 1.18f, 0.30f, 1.50f, 0.24f);
            AddSkill("ws_solar_cleave",       "Standing Melee Attack Downward", MagicArtEffectPattern.AnnihilatorSolarCross, Hex("#FF6A1A"), Hex("#FFE055"), 1.08f, 0.34f, 1.48f, 0.26f);
            AddSkill("ws_void_torcleaver",    "Pro_Melee_Axe_Pack_standing melee attack downward", MagicArtEffectPattern.DarkMatterGroundRift, Hex("#9238FF"), Hex("#38F2FF"), 0.96f, 0.40f, 1.66f, 0.34f);
            AddSkill("ws_torcleaver",         "Pro_Melee_Axe_Pack_standing melee attack downward", MagicArtEffectPattern.DarkMatterGroundRift, Hex("#7E38FF"), Hex("#52E8FF"), 0.96f, 0.40f, 1.62f, 0.32f);
            AddSkill("ws_photon_apex",        "WeaponAnim_Bow_PowerShot_M", MagicArtEffectPattern.PhotonArmorPierceRay, Hex("#3CF4FF"), Hex("#FFE866"), 1.06f, 0.34f, 1.48f, 0.26f);
            AddSkill("ws_leaden_salute",      "WeaponAnim_Pistol_Finisher4_M", MagicArtEffectPattern.DanteSupersonicHeadshot, Hex("#7E38FF"), Hex("#FFD84D"), 1.04f, 0.36f, 1.54f, 0.28f);
            AddSkill("ws_cataclysm",          "MAGONEGRO", MagicArtEffectPattern.GravitationalVoidSphere, Hex("#8A2BFF"), Hex("#FF4888"), 0.90f, 0.46f, 1.72f, 0.36f);
            AddSkill("ws_blade_shun",         "Capoeira_Pack_chapa giratoria 2", MagicArtEffectPattern.QuantumBladeVortexBarrage, Hex("#38E8FF"), Hex("#FFE45C"), 1.24f, 0.28f, 1.54f, 0.26f);
            AddSkill("ws_victory_smite",      "golpedaclassemonk", MagicArtEffectPattern.HydraulicFlurryStrikes, Hex("#FFE259"), Hex("#38FFB8"), 1.18f, 0.30f, 1.58f, 0.30f);

            // 4 Arena Storm Pilot Synergy Skills
            AddSkill("storm_fractal_arc",     "magic cast 1", MagicArtEffectPattern.ForkedIonicLightning, Hex("#42E8FF"), Hex("#FFFFFF"), 1.16f, 0.30f, 1.38f, 0.20f);
            AddSkill("storm_vortex_orb",      "MAGIADEDEBUFF", MagicArtEffectPattern.JobVoltChainDiamond, Hex("#3CF0FF"), Hex("#8852FF"), 1.02f, 0.36f, 1.48f, 0.22f);
            AddSkill("storm_sky_judgment",    "magiasummoner", MagicArtEffectPattern.SummonVoltaicSkyArchitect, Hex("#FFF088"), Hex("#38E8FF"), 0.94f, 0.44f, 1.68f, 0.34f);
            AddSkill("storm_sovereign_field", "CastAnim_PlasmaNova_Release_M", MagicArtEffectPattern.SummonVoltaicSkyArchitect, Hex("#24E8FF"), Hex("#FFD84D"), 0.96f, 0.42f, 1.62f, 0.24f);

            // 9 Heranças Lendárias (skill_leg_*)
            void Mirror(string id, string srcId)
            {
                if (_skills.ContainsKey(id) || !_skills.TryGetValue(srcId, out var src)) return;
                _skills[id] = new SkillChoreographySpec
                {
                    SkillId = id, AnimationClip = src.AnimationClip, SecondaryClip = src.SecondaryClip,
                    VfxPattern = src.VfxPattern, PrimaryColor = src.PrimaryColor, SecondaryColor = src.SecondaryColor,
                    AnimSpeed = src.AnimSpeed, ImpactDelay = src.ImpactDelay, Scale = src.Scale, CameraPunch = src.CameraPunch
                };
            }
            Mirror("skill_leg_supernova_sagrada",   "leg_pal_nova");
            Mirror("skill_leg_arte_suprema",        "leg_orl_trinity_blade");
            Mirror("skill_leg_tiro_cirurgico",      "leg_mus_head");
            Mirror("skill_leg_lamina_neural",       "leg_beo_petrify_blade");
            Mirror("skill_leg_sopro_cosmico",       "leg_rei_holy");
            Mirror("skill_leg_corte_desmontador",   "leg_mel_system_crash");
            Mirror("skill_leg_onicorte",            "leg_cld_omnislash");
            Mirror("skill_leg_tempestade_anomalia", "leg_gem_eclipse");
            Mirror("skill_leg_pirataria_espacial",  "leg_bal_star_salvo");
        }

        /// <summary>
        /// As 8 skills do Herdeiro de ANU (anu_*) não tinham coreografia e caíam no clip padrão. Usam a coreografia da
        /// skill que o próprio jogo já associa a elas (ClassSkillBarAndCooldownSystem.ProtagonistSkillIconAliases:
        /// mesma arte de ícone) — clip, padrão de VFX e cores; só o id muda.
        /// </summary>
        private static void RegisterProtagonistSkillsFromAliases()
        {
            foreach (var kv in PlanetDiscover.Core.Combat.ClassSkillBarAndCooldownSystem.ProtagonistSkillIconAliases)
            {
                if (_skills.ContainsKey(kv.Key) || !_skills.TryGetValue(kv.Value, out var src)) continue;
                _skills[kv.Key] = new SkillChoreographySpec
                {
                    SkillId = kv.Key,
                    AnimationClip = src.AnimationClip,
                    SecondaryClip = src.SecondaryClip,
                    VfxPattern = src.VfxPattern,
                    PrimaryColor = src.PrimaryColor,
                    SecondaryColor = src.SecondaryColor,
                    AnimSpeed = src.AnimSpeed,
                    ImpactDelay = src.ImpactDelay,
                    Scale = src.Scale,
                    CameraPunch = src.CameraPunch
                };
            }
        }
    }
}
