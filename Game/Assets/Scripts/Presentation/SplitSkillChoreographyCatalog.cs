using System;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public delegate void AddSkillChoreographyDelegate(
        string id,
        string clip,
        MagicArtEffectPattern vfx,
        Color c1,
        Color c2,
        float speed = 1.0f,
        float delay = 0.35f,
        float scale = 1.0f,
        float punch = 0.12f,
        string secondClip = null);

    /// <summary>
    /// Catálogo Dedicado das 143 Coreografias Exclusivas das Skills Desmembradas,
    /// Núcleo Primordial, Heróis Lendários Desmembrados, Graduação & Espécies.
    /// ZERO fallback de família — cada skill possui seu próprio MagicArtEffectPattern único!
    /// </summary>
    public static class SplitSkillChoreographyCatalog
    {
        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.cyan;

        public static void RegisterAllExpandedSkillChoreographies(AddSkillChoreographyDelegate add)
        {
            if (add == null) return;

            // ==================== 1. SUCATEIRO (4) ====================
            add("suc_shrapnel",    "Capoeira_Pack_pontera",                             MagicArtEffectPattern.ShrapnelKineticArc,      Hex("#FFB84D"), Hex("#E2F4FF"), 1.22f, 0.26f, 0.95f, 0.10f);
            add("suc_first_aid",   "QUANDORECEBEACURA",                                 MagicArtEffectPattern.FieldSutureSpray,        Hex("#F0FFF8"), Hex("#38F2A8"), 1.05f, 0.34f, 1.00f, 0.04f);
            add("suc_adapt_armor", "Sword_and_Shield_Pack_sword and shield power up",   MagicArtEffectPattern.TitaniumPlateAdapt,      Hex("#B8C8DC"), Hex("#52D6FF"), 1.02f, 0.36f, 1.15f, 0.08f);
            add("suc_last_stand",  "Pro_Melee_Axe_Pack_standing taunt battlecry",       MagicArtEffectPattern.ZeroPointLastStand,      Hex("#FFF8DC"), Hex("#FFD040"), 0.94f, 0.42f, 1.55f, 0.28f);

            // ==================== 2. BIO-ALQUIMISTA (6) ====================
            add("alq_nanosoro",     "PEGARITENSNASFABRICAS",                            MagicArtEffectPattern.NanosoroEmeraldSplash,   Hex("#2EE59D"), Hex("#C4FFE8"), 1.16f, 0.32f, 1.02f, 0.05f);
            add("alq_acid_flask",   "Capoeira_Pack_chapaeu de couro",                   MagicArtEffectPattern.CorrosiveAcidAmpoule,    Hex("#7BFF2E"), Hex("#3AE868"), 1.14f, 0.34f, 1.15f, 0.14f);
            add("alq_antitoxin",    "blessing",                                         MagicArtEffectPattern.AntitoxinCrystalMist,    Hex("#FFFFFF"), Hex("#88F8FF"), 1.10f, 0.34f, 1.05f, 0.04f);
            add("alq_eter_cell",    "Magic Heal",                                       MagicArtEffectPattern.EterCellBlueInjection,   Hex("#38B6FF"), Hex("#FFE278"), 1.08f, 0.36f, 1.08f, 0.05f);
            add("alq_defib",        "REVIVE",                                           MagicArtEffectPattern.QuantumDefibPulse,       Hex("#FFE055"), Hex("#64F0FF"), 1.02f, 0.40f, 1.22f, 0.14f);
            add("alq_panacea_nova", "magiasummoner",                                    MagicArtEffectPattern.ConvergencePanaceaDome,  Hex("#3CF2A8"), Hex("#FFE26B"), 0.90f, 0.48f, 1.60f, 0.14f);

            // ==================== 3. VANGUARDA (6) ====================
            add("van_bastion_taunt","Pro_Melee_Axe_Pack_standing taunt chest thump",    MagicArtEffectPattern.BastionGravityCrest,     Hex("#FFD04B"), Hex("#3A82FF"), 1.00f, 0.34f, 1.35f, 0.16f);
            add("van_break_weapon", "Pro_Melee_Axe_Pack_standing melee attack downward",MagicArtEffectPattern.CopperWeaponFracture,    Hex("#FF7A32"), Hex("#FFE0A8"), 1.04f, 0.36f, 1.22f, 0.22f);
            add("van_break_armor",  "Pro_Melee_Axe_Pack_standing melee attack horizontal",MagicArtEffectPattern.PlateArmorShatterImpact,Hex("#FF9C42"), Hex("#C8D4E6"), 0.98f, 0.38f, 1.28f, 0.24f);
            add("van_kinetic_brake","Sword_and_Shield_Pack_sword and shield attack (4)",MagicArtEffectPattern.KineticIronFootSeal,     Hex("#A6B6CC"), Hex("#4CD8FF"), 1.08f, 0.32f, 1.18f, 0.18f);
            add("van_ether_drain",  "Sword_and_Shield_Pack_sword and shield slash (4)", MagicArtEffectPattern.MagneticEtherDrainSlash, Hex("#7B42FF"), Hex("#38D6FF"), 1.10f, 0.34f, 1.24f, 0.18f);
            add("van_titan_slam",   "Pro_Melee_Axe_Pack_standing melee run jump attack",MagicArtEffectPattern.TitanSeismicCraterSlam,  Hex("#FFB833"), Hex("#FF6E24"), 0.88f, 0.46f, 1.65f, 0.34f);

            // ==================== 4. ATIRADOR DE FÓTONS (6) ====================
            add("ati_focused_shot", "Shooting Arrow",                                   MagicArtEffectPattern.SolarRingFocusedArrow,   Hex("#FFE866"), Hex("#24F0FF"), 0.96f, 0.38f, 1.18f, 0.16f);
            add("ati_knee_shot",    "Grab And Put Back Rifle",                          MagicArtEffectPattern.StasisKneeLockBeam,      Hex("#38E8FF"), Hex("#8A6BFF"), 1.15f, 0.28f, 1.12f, 0.14f);
            add("ati_recoil_vault", "ESQUIVA ESPECIAL - HABILIDADE UNICA DE ARQUEIRO QUE PRECISA SER APRENDIDA", MagicArtEffectPattern.TwinRecoilVaultShot, Hex("#FFFFFF"), Hex("#38D6FF"), 1.22f, 0.26f, 1.20f, 0.16f);
            add("ati_armor_pierce", "Shooting Arrow",                                   MagicArtEffectPattern.PhotonArmorPierceRay,    Hex("#FFFFFF"), Hex("#1AF0FF"), 1.05f, 0.34f, 1.38f, 0.24f);
            add("ati_headshot_aim", "Grab And Put Back Rifle",                          MagicArtEffectPattern.HoloHeadshotReticle,     Hex("#FFD644"), Hex("#FF3E4D"), 0.92f, 0.42f, 1.32f, 0.28f);
            add("ati_photon_rain",  "magiasummoner",                                    MagicArtEffectPattern.OrbitalPhotonRainDiamond,Hex("#FFF29C"), Hex("#38E8FF"), 0.88f, 0.50f, 1.68f, 0.32f);

            // ==================== 5. SAQUEADOR (5) ====================
            add("saq_backstab",     "Capoeira_Pack_queshada 1",                         MagicArtEffectPattern.SilverBackstabTwinArc,   Hex("#E8F4FF"), Hex("#24F0FF"), 1.32f, 0.22f, 1.12f, 0.16f);
            add("saq_steal_gold",   "Capoeira_Pack_rasteira 2",                         MagicArtEffectPattern.GoldenCreditSiphonLine,  Hex("#FFD84D"), Hex("#FFF6B8"), 1.24f, 0.26f, 1.05f, 0.08f);
            add("saq_smoke_dash",   "Capoeira_Pack_macaco side",                        MagicArtEffectPattern.OpticalSmokePhaseDash,   Hex("#BCCAE0"), Hex("#64E8FF"), 1.30f, 0.22f, 1.18f, 0.08f);
            add("saq_steal_gear",   "Capoeira_Pack_troca 1",                            MagicArtEffectPattern.MagneticGearExtraction,  Hex("#DCE8FF"), Hex("#FFB842"), 1.22f, 0.28f, 1.15f, 0.12f);
            add("saq_phantom_heist","Capoeira_Pack_martelo do chau sem mao",            MagicArtEffectPattern.QuantumPhantomHeistBlades,Hex("#1AF0FF"), Hex("#FF58C8"), 1.34f, 0.30f, 1.58f, 0.30f);

            // ==================== 6. LUMINAR (6) ====================
            add("lum_restore",        "Magic Heal",                                       MagicArtEffectPattern.SolarEclipseRestorePillar,Hex("#FFE47A"), Hex("#7CEEFF"), 1.02f, 0.36f, 1.18f, 0.06f);
            add("lum_protect",        "Sword_and_Shield_Pack_sword and shield casting",   MagicArtEffectPattern.SolarGoldPhysicalAegis,  Hex("#FFB82E"), Hex("#FFF0A8"), 1.00f, 0.38f, 1.25f, 0.08f);
            add("lum_shell",          "blessing",                                         MagicArtEffectPattern.SilverVioletArcaneShell, Hex("#DCE6FF"), Hex("#A855FF"), 1.00f, 0.38f, 1.25f, 0.08f);
            add("lum_purify",         "magic cast 1",                                     MagicArtEffectPattern.PureLightPurifyWave,     Hex("#E8FFFF"), Hex("#38E8FF"), 1.12f, 0.32f, 1.22f, 0.06f);
            add("lum_sol_retrogrado", "blessing",                                         MagicArtEffectPattern.AstrolabeTimeShift,      Hex("#FFD04A"), Hex("#5A2298"), 0.94f, 0.42f, 1.34f, 0.14f);
            add("lum_resurrect",      "REVIVE",                                           MagicArtEffectPattern.CelestialAuroraResurrect,Hex("#FFF5E4"), Hex("#FF9E64"), 0.90f, 0.50f, 1.45f, 0.14f);

            // ==================== 7. ARCANISTA DE PLASMA (1) ====================
            add("arc_toad",         "MAGIADEDEBUFF",                                    MagicArtEffectPattern.QuantumTransmuteRay,     Hex("#A64DFF"), Hex("#36F288"), 1.06f, 0.36f, 1.20f, 0.14f);

            // ==================== 8. PSIÔNICO (4) ====================
            add("psi_blind",        "MAGIADEDEBUFF",                                    MagicArtEffectPattern.IndigoOpticalBlindMist,  Hex("#4F32B8"), Hex("#96B2FF"), 1.10f, 0.32f, 1.12f, 0.10f);
            add("psi_silence",      "magic cast 1",                                     MagicArtEffectPattern.CrimsonVocalSealCross,   Hex("#E82852"), Hex("#A84DFF"), 1.12f, 0.34f, 1.18f, 0.14f);
            add("psi_confuse",      "MAGONEGRO",                                        MagicArtEffectPattern.NeuralShortCircuitWave,  Hex("#B84CFF"), Hex("#FFD654"), 1.05f, 0.36f, 1.28f, 0.16f);
            add("psi_atheist",      "Sword_and_Shield_Pack_sword and shield casting (2)",MagicArtEffectPattern.SignalCutoffGreyAura,   Hex("#8C98A8"), Hex("#3E4A5C"), 0.98f, 0.38f, 1.25f, 0.14f);

            // ==================== 9. CRONOMANTE ESTELAR (4) ====================
            add("cro_slow",         "MAGIADEDEBUFF",                                    MagicArtEffectPattern.IndigoAstrolabeSlow,     Hex("#5C4CFF"), Hex("#7CEBFF"), 1.04f, 0.36f, 1.22f, 0.10f);
            add("cro_float",        "blessing",                                         MagicArtEffectPattern.AntiGravityLevitateField,Hex("#3CF0FF"), Hex("#D6F8FF"), 1.08f, 0.34f, 1.20f, 0.06f);
            add("cro_reflect",      "Sword_and_Shield_Pack_sword and shield casting",   MagicArtEffectPattern.TriPrismPhaseReflect,    Hex("#88F4FF"), Hex("#FFE47A"), 1.05f, 0.36f, 1.28f, 0.08f);
            add("cro_gravity",      "MAGONEGRO",                                        MagicArtEffectPattern.SingularityGravityWell,  Hex("#6A1AFF"), Hex("#140626"), 0.88f, 0.48f, 1.52f, 0.28f);

            // ==================== 10. TERRAFORMADOR (6) ====================
            add("ter_tectonic",     "Standing Melee Attack Downward",                   MagicArtEffectPattern.TectonicAmberStonePillars,Hex("#E68A2E"), Hex("#FFD06B"), 1.02f, 0.34f, 1.26f, 0.22f);
            add("ter_tidal",        "Pro_Melee_Axe_Pack_standing melee attack 360 low", MagicArtEffectPattern.CrystalTurquoiseTidalWave,Hex("#1ED8E8"), Hex("#A8FFFF"), 1.08f, 0.34f, 1.32f, 0.20f);
            add("ter_spore_mist",   "Capoeira_Pack_chapaeu de couro",                   MagicArtEffectPattern.EmeraldVioletSporeCloud, Hex("#38E888"), Hex("#A84DFF"), 1.05f, 0.36f, 1.28f, 0.12f);
            add("ter_solar_wind",   "Pro_Melee_Axe_Pack_standing melee attack horizontal",MagicArtEffectPattern.GoldenSolarWindFlare,  Hex("#FF841E"), Hex("#FFE259"), 1.12f, 0.32f, 1.38f, 0.22f);
            add("ter_cryo_bloom",   "MAGIADEDEBUFF",                                    MagicArtEffectPattern.GlacialCryoBloomSpikes,  Hex("#68E8FF"), Hex("#E6FCFF"), 1.00f, 0.38f, 1.36f, 0.20f);
            add("ter_planet_pulse", "magiasummoner",                                    MagicArtEffectPattern.PlanetaryTriBiomePulse,  Hex("#2EE59D"), Hex("#FF7E24"), 0.86f, 0.50f, 1.72f, 0.34f);

            // ==================== 11. LANÇADOR ORBITAL (6) ====================
            add("lan_thrust",       "Sword_and_Shield_Pack_sword and shield attack (3)",MagicArtEffectPattern.PiercingLanceTwinBeam,   Hex("#38B6FF"), Hex("#EBF6FF"), 1.24f, 0.24f, 1.20f, 0.16f);
            add("lan_low_jump",     "Pro_Melee_Axe_Pack_standing melee run jump attack",MagicArtEffectPattern.TacticalThrusterLowJump, Hex("#42C2FF"), Hex("#A6ECFF"), 1.20f, 0.34f, 1.25f, 0.20f);
            add("lan_sky_pierce",   "Sword_and_Shield_Pack_sword and shield slash (5)", MagicArtEffectPattern.AntiAirSkyPierceLance,   Hex("#24F0FF"), Hex("#FFE266"), 1.22f, 0.28f, 1.36f, 0.22f);
            add("lan_mach_sweep",   "Pro_Melee_Axe_Pack_standing melee attack 360 high",MagicArtEffectPattern.SupersonicMachSweep360,  Hex("#F0FAFF"), Hex("#48D8FF"), 1.16f, 0.32f, 1.45f, 0.24f);
            add("lan_orbital_drop", "Pro_Melee_Axe_Pack_standing melee run jump attack",MagicArtEffectPattern.OrbitalDropMachCone,     Hex("#42C2FF"), Hex("#FFFFFF"), 1.06f, 0.44f, 1.58f, 0.30f);
            add("lan_meteor_lance", "magiasummoner",                                    MagicArtEffectPattern.CometLanceOrbitalImpact, Hex("#24F0FF"), Hex("#FFD44D"), 0.90f, 0.52f, 1.76f, 0.36f);

            // ==================== 12. EMISSÁRIO (6) ====================
            add("emi_inspire",      "negociando",                                       MagicArtEffectPattern.CourageGoldenSoundRings, Hex("#FFD84D"), Hex("#FFF6C2"), 1.08f, 0.32f, 1.18f, 0.08f);
            add("emi_intimidate",   "Pro_Melee_Axe_Pack_standing taunt battlecry",      MagicArtEffectPattern.DreadCrimsonShockPulse,  Hex("#E62848"), Hex("#FF8E52"), 1.10f, 0.30f, 1.22f, 0.16f);
            add("emi_attune",       "blessing",                                         MagicArtEffectPattern.CrystalTuningForkAttune, Hex("#48D8FF"), Hex("#E6FAFF"), 1.06f, 0.34f, 1.20f, 0.08f);
            add("emi_alpha_sleep",  "magic cast 1",                                     MagicArtEffectPattern.AlphaSleepSpiralWave,    Hex("#6488FF"), Hex("#B066FF"), 1.00f, 0.38f, 1.24f, 0.10f);
            add("emi_provoke_fury", "Pro_Melee_Axe_Pack_standing taunt chest thump",    MagicArtEffectPattern.NeuralFuryRedPulse,      Hex("#FF3B2E"), Hex("#FFBE3B"), 1.14f, 0.32f, 1.28f, 0.18f);
            add("emi_verdict_doom", "MAGONEGRO",                                        MagicArtEffectPattern.CosmicBellVerdictDoom,   Hex("#FFD04B"), Hex("#240A38"), 0.88f, 0.48f, 1.56f, 0.28f);

            // ==================== 13. INVOCADOR CÓSMICO (8) ====================
            add("inv_valkyrie_cryo","magiasummoner",                                    MagicArtEffectPattern.SummonValkyrieCryoStorm, Hex("#6CEEFF"), Hex("#FFFFFF"), 0.96f, 0.44f, 1.45f, 0.22f);
            add("inv_archon_volt",  "magiasummoner",                                    MagicArtEffectPattern.SummonVoltaicSkyArchitect,Hex("#FFE04B"), Hex("#48D8FF"), 0.94f, 0.46f, 1.50f, 0.26f);
            add("inv_titan_solar",  "magiasummoner",                                    MagicArtEffectPattern.SummonSolarTitanStrike,  Hex("#FF6A1A"), Hex("#FFE055"), 0.90f, 0.48f, 1.55f, 0.28f);
            add("inv_aegis_prism",  "blessing",                                         MagicArtEffectPattern.SummonPrismAegisGuardian,Hex("#FFFFFF"), Hex("#64F0FF"), 0.94f, 0.44f, 1.50f, 0.14f);
            add("inv_colossus_earth","magiasummoner",                                   MagicArtEffectPattern.SummonObsidianColossus,  Hex("#D48A38"), Hex("#4C3868"), 0.86f, 0.50f, 1.62f, 0.32f);
            add("inv_leviathan",    "magiasummoner",                                    MagicArtEffectPattern.SummonAbyssalLeviathanWave,Hex("#14B8E8"), Hex("#78FFFF"), 0.86f, 0.52f, 1.66f, 0.30f);
            add("inv_phoenix",      "REVIVE",                                           MagicArtEffectPattern.SummonStellarPhoenixRebirth,Hex("#FF8C24"), Hex("#FFF29C"), 0.84f, 0.54f, 1.72f, 0.30f);
            add("inv_bahamut",      "REVIVE",                                           MagicArtEffectPattern.SummonNebulaBahamutBeam, Hex("#FFD44D"), Hex("#7E38FF"), 0.78f, 0.62f, 1.92f, 0.42f);

            // ==================== 14. RONIN DE CRISTAL (6) ====================
            add("ron_ashura",       "Sword_and_Shield_Pack_sword and shield slash (5)", MagicArtEffectPattern.AshuraCrystalCrescent,   Hex("#38F0FF"), Hex("#EBF6FF"), 1.24f, 0.26f, 1.28f, 0.20f);
            add("ron_murasame",     "ENDBATLEESPADAXIM",                                MagicArtEffectPattern.MurasameTurquoiseDroplets,Hex("#2CEEC8"), Hex("#C2FFF2"), 1.06f, 0.34f, 1.24f, 0.08f);
            add("ron_kiyomori",     "Sword_and_Shield_Pack_sword and shield power up",  MagicArtEffectPattern.KiyomoriQuartzShieldRing,Hex("#FFFFFF"), Hex("#FFD866"), 1.04f, 0.36f, 1.32f, 0.10f);
            add("ron_kiku",         "Standing Melee Attack Downward",                   MagicArtEffectPattern.KikuGoldenGroundFissure, Hex("#FFD84D"), Hex("#FFF6C4"), 1.16f, 0.30f, 1.42f, 0.24f);
            add("ron_muramasa",     "Pro_Melee_Axe_Pack_standing melee attack backhand",MagicArtEffectPattern.MuramasaCrimsonPetals,   Hex("#E81C48"), Hex("#4A0826"), 1.14f, 0.32f, 1.44f, 0.24f);
            add("ron_masamune",     "ataquecriticalandaumacasapratras",                 MagicArtEffectPattern.MasamuneThousandCuts,    Hex("#FFF8D6"), Hex("#38F2FF"), 1.20f, 0.30f, 1.72f, 0.34f);

            // ==================== 15. ESPECTRO DE FASE (6) ====================
            add("esp_shuriken",     "Capoeira_Pack_meia lua de compasso back",          MagicArtEffectPattern.PhaseNeonShurikenDisc,   Hex("#1AF0FF"), Hex("#A8C4FF"), 1.36f, 0.20f, 1.06f, 0.14f);
            add("esp_venom_blade",  "Capoeira_Pack_queshada 1",                         MagicArtEffectPattern.NeurotoxinVenomBlades,   Hex("#9B38FF"), Hex("#52FF48"), 1.28f, 0.24f, 1.18f, 0.16f);
            add("esp_grenade",      "Capoeira_Pack_macaco side",                        MagicArtEffectPattern.PhotonFlashGrenadeBurst, Hex("#FFFFFF"), Hex("#B86BFF"), 1.24f, 0.30f, 1.32f, 0.20f);
            add("esp_utsusemi",     "Capoeira_Pack_au",                                 MagicArtEffectPattern.UtsusemiTriplePhaseClone,Hex("#38A8FF"), Hex("#8CF4FF"), 1.26f, 0.26f, 1.26f, 0.08f);
            add("esp_shadow_step",  "Capoeira_Pack_martelo do chau sem mao",            MagicArtEffectPattern.LunarShadowBlinkStep,    Hex("#6E48FF"), Hex("#1E0C3A"), 1.34f, 0.22f, 1.30f, 0.22f);
            add("esp_phase_barrage","Capoeira_Pack_chapa giratoria 2",                  MagicArtEffectPattern.QuantumBladeVortexBarrage,Hex("#DCE8FF"), Hex("#1AF0FF"), 1.30f, 0.28f, 1.66f, 0.34f);

            // ==================== 16. SINTETIZADOR (6) ====================
            add("sin_vital_pulse",  "Magic Heal",                                       MagicArtEffectPattern.HarmonicHarpVitalRibbons,Hex("#38F2A6"), Hex("#FFE066"), 1.04f, 0.36f, 1.26f, 0.06f);
            add("sin_ether_wave",   "blessing",                                         MagicArtEffectPattern.SapphireEtherSoundWave,  Hex("#3896FF"), Hex("#5CF0FF"), 1.04f, 0.36f, 1.28f, 0.06f);
            add("sin_tempo_rhythm", "blessing",                                         MagicArtEffectPattern.GoldenTempoScoreRings,   Hex("#FFD644"), Hex("#FFF6B8"), 1.12f, 0.32f, 1.32f, 0.08f);
            add("sin_resonance_atk","Pro_Melee_Axe_Pack_standing taunt battlecry",      MagicArtEffectPattern.SolarCrimsonPowerChord,  Hex("#FF4242"), Hex("#FFD04B"), 1.08f, 0.34f, 1.36f, 0.14f);
            add("sin_barrier_chord","blessing",                                         MagicArtEffectPattern.TripleMelodyBarrierRings,Hex("#FFE066"), Hex("#96E8FF"), 1.00f, 0.38f, 1.40f, 0.10f);
            add("sin_cosmic_symphony","REVIVE",                                         MagicArtEffectPattern.CosmicSymphonySkyOrchestra,Hex("#FFF4B8"), Hex("#48E8FF"), 0.88f, 0.50f, 1.76f, 0.22f);

            // ==================== 17. TECELÃ DE NÉON (6) ====================
            add("tec_siphon_dance", "magic cast 1",                                     MagicArtEffectPattern.MagentaSiphonVeilDance,  Hex("#FF3AB8"), Hex("#24F0FF"), 1.14f, 0.32f, 1.25f, 0.12f);
            add("tec_slow_waltz",   "Capoeira_Pack_ginga sideways 2",                   MagicArtEffectPattern.IndigoFiberSlowWaltz,    Hex("#6442FF"), Hex("#A87BFF"), 1.08f, 0.36f, 1.28f, 0.10f);
            add("tec_weaken_step",  "Capoeira_Pack_chapa-giratoria",                    MagicArtEffectPattern.NeonWeakenGuardStep,     Hex("#FF52A8"), Hex("#FFE055"), 1.18f, 0.30f, 1.30f, 0.16f);
            add("tec_chaos_ribbon", "Capoeira_Pack_au",                                 MagicArtEffectPattern.PrismaticChaosRibbonWrap,Hex("#FF42D8"), Hex("#38F0FF"), 1.12f, 0.34f, 1.34f, 0.14f);
            add("tec_cycle_reset",  "Capoeira_Pack_meia lua de compasso",               MagicArtEffectPattern.CycleResetNeonVortex,    Hex("#1AF0FF"), Hex("#FF36B4"), 1.06f, 0.38f, 1.46f, 0.20f);
            add("tec_entropy_dance","MAGIADEDEBUFF",                                    MagicArtEffectPattern.EntropyStarSpiralFans,   Hex("#FF2896"), Hex("#7038FF"), 0.96f, 0.44f, 1.72f, 0.30f);

            // ==================== 18. HOLOGRÁFICO (5) ====================
            add("hol_decoy",            "Capoeira_Pack_capoeira",                       MagicArtEffectPattern.HoloCyanDecoySilhouette, Hex("#1AF0FF"), Hex("#A6F8FF"), 1.16f, 0.28f, 1.20f, 0.08f);
            add("hol_prism_beam",       "magic cast 1",                                 MagicArtEffectPattern.RefractedRainbowPrismBeam,Hex("#52F2FF"), Hex("#FF64D8"), 1.14f, 0.32f, 1.32f, 0.18f);
            add("hol_phase_swap",       "Capoeira_Pack_capoeira (3)",                   MagicArtEffectPattern.DualScanlinePhaseSwap,   Hex("#24E8FF"), Hex("#B86BFF"), 1.22f, 0.26f, 1.28f, 0.12f);
            add("hol_mirror_shield",    "blessing",                                     MagicArtEffectPattern.SpecularFacetMirrorShield,Hex("#D8F8FF"), Hex("#70D8FF"), 1.06f, 0.34f, 1.34f, 0.10f);
            add("hol_singularity_clone","magiasummoner",                                MagicArtEffectPattern.TriSingularityCloneVolley,Hex("#1AF0FF"), Hex("#FFE066"), 0.94f, 0.44f, 1.68f, 0.32f);

            // ==================== 19. CAVALEIRO DO VAZIO (1) ====================
            add("cav_armor_pact",   "Sword_and_Shield_Pack_sword and shield power up",  MagicArtEffectPattern.ObsidianCrimsonArmorPact,Hex("#D9183B"), Hex("#24082E"), 0.96f, 0.38f, 1.38f, 0.22f);

            // ==================== 20. NÚCLEO PRIMORDIAL (6) ====================
            add("nuc_omni_strike",  "Sword_and_Shield_Pack_sword and shield slash (4)", MagicArtEffectPattern.OriginPearlAuroraStrike, Hex("#FFFFFF"), Hex("#64F2FF"), 1.18f, 0.28f, 1.32f, 0.20f);
            add("nuc_stellar_pulse","blessing",                                         MagicArtEffectPattern.PrimordialWhiteGoldPulse,Hex("#FFF8DC"), Hex("#FFD84D"), 1.06f, 0.34f, 1.40f, 0.14f);
            add("nuc_zero_armor",   "Sword_and_Shield_Pack_sword and shield power up",  MagicArtEffectPattern.ZeroPointAuroraMantle,   Hex("#E8FAFF"), Hex("#B88CFF"), 1.00f, 0.38f, 1.44f, 0.14f);
            add("nuc_equinox",      "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", MagicArtEffectPattern.PerfectEquinoxTwinHalves, Hex("#FFE066"), Hex("#7A2BFF"), 0.96f, 0.42f, 1.56f, 0.26f);
            add("nuc_star_forge",   "REVIVE",                                           MagicArtEffectPattern.SevenCrystalCrownForge,  Hex("#48F2FF"), Hex("#FFE266"), 0.92f, 0.44f, 1.60f, 0.20f);
            add("nuc_big_bang",     "magiasummoner",                                    MagicArtEffectPattern.CosmicGenesisBigBang,    Hex("#FFFFFF"), Hex("#FFD44D"), 0.78f, 0.60f, 1.95f, 0.44f);

            // ==================== 21. HERÓIS LENDÁRIOS DESMEMBRADOS (23) ====================
            // Valerius Korr (6)
            add("leg_orl_solar_cleave", "Standing Melee Attack Downward",               MagicArtEffectPattern.ValeriusSolarLightningCleave,Hex("#E6F2FF"), Hex("#FFD84D"), 1.14f, 0.32f, 1.48f, 0.26f);
            add("leg_orl_void_siphon",  "Pro_Melee_Axe_Pack_standing melee attack backhand", MagicArtEffectPattern.ValeriusShadowVoidSiphon, Hex("#8A38FF"), Hex("#D92448"), 1.08f, 0.34f, 1.42f, 0.24f);
            add("leg_orl_phantom_iaido","ClassAnim_Combo_KatanaIaido_3",                MagicArtEffectPattern.ValeriusPhantomIaidoDash,    Hex("#48E8FF"), Hex("#FFD84D"), 1.24f, 0.26f, 1.44f, 0.24f);
            add("leg_orl_armor_shatter","Pro_Melee_Axe_Pack_standing melee attack horizontal", MagicArtEffectPattern.ValeriusSilverArmorRupture, Hex("#DCE8FF"), Hex("#FF9E38"), 1.06f, 0.36f, 1.48f, 0.26f);
            add("leg_orl_rift_dominion","Pro_Melee_Axe_Pack_standing melee attack horizontal", MagicArtEffectPattern.ValeriusRiftDominionSlash,  Hex("#8A38FF"), Hex("#FFD84D"), 0.96f, 0.42f, 1.72f, 0.36f);
            add("leg_orl_trinity_blade","Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", MagicArtEffectPattern.ValeriusTrinityStormArena, Hex("#FFFFFF"), Hex("#FFD04B"), 0.94f, 0.44f, 1.85f, 0.40f);

            // Dante Ferros (1)
            add("leg_mus_head",         "Grab And Put Back Rifle",                      MagicArtEffectPattern.DanteSupersonicHeadshot, Hex("#FF2E38"), Hex("#FFE066"), 1.12f, 0.34f, 1.46f, 0.30f);

            // Lucien Vey (2)
            add("leg_beo_blind_blade",  "Sword_and_Shield_Pack_sword and shield slash (4)", MagicArtEffectPattern.LucienEclipseIndigoScythe, Hex("#7B38FF"), Hex("#240A4E"), 1.18f, 0.30f, 1.36f, 0.20f);
            add("leg_beo_petrify_blade","Sword_and_Shield_Pack_sword and shield attack (3)", MagicArtEffectPattern.LucienQuartzSpiralSentence, Hex("#2EE59D"), Hex("#6442FF"), 1.04f, 0.38f, 1.44f, 0.24f);

            // Nyra Astria (3)
            add("leg_rei_cryo_breath",  "Capoeira_Pack_armada",                         MagicArtEffectPattern.NyraDraconicCryoBreath,  Hex("#6CEEFF"), Hex("#E8FCFF"), 1.06f, 0.36f, 1.50f, 0.22f);
            add("leg_rei_solar_breath", "Capoeira_Pack_armada",                         MagicArtEffectPattern.NyraDraconicSolarBreath, Hex("#38F2A6"), Hex("#FFD84D"), 1.04f, 0.36f, 1.56f, 0.26f);
            add("leg_rei_volt_breath",  "Capoeira_Pack_martelo 3",                      MagicArtEffectPattern.NyraDraconicVoltBreath,  Hex("#24F0E0"), Hex("#FFE866"), 1.08f, 0.34f, 1.58f, 0.28f);

            // Rhea Voss (4)
            add("leg_mel_break_helm",   "Capoeira_Pack_chapa-giratoria",                MagicArtEffectPattern.RheaCrimsonVisorShatter, Hex("#FF2E5B"), Hex("#FFE066"), 1.18f, 0.30f, 1.36f, 0.22f);
            add("leg_mel_break_armor",  "Capoeira_Pack_martelo do chau",                MagicArtEffectPattern.RheaVolcanicCarapaceCrack,Hex("#FF5E24"), Hex("#FFD04B"), 1.10f, 0.34f, 1.42f, 0.26f);
            add("leg_mel_break_weapon", "Capoeira_Pack_chapa 2",                        MagicArtEffectPattern.RheaRubyWeaponDisarm,    Hex("#E61C48"), Hex("#FF9E42"), 1.16f, 0.30f, 1.40f, 0.24f);
            add("leg_mel_system_crash", "Capoeira_Pack_chapa giratoria 2",              MagicArtEffectPattern.RheaSystemCrashNova360,  Hex("#FF2848"), Hex("#FFD84D"), 0.94f, 0.44f, 1.78f, 0.36f);

            // Kieran Ashvale (3)
            add("leg_cld_cross",        "Sword_and_Shield_Pack_sword and shield slash (5)", MagicArtEffectPattern.KieranTurquoiseCrossIdeogram, Hex("#1AF0FF"), Hex("#FFE066"), 1.22f, 0.28f, 1.46f, 0.26f);
            add("leg_cld_meteorain",    "magiasummoner",                                MagicArtEffectPattern.KieranMatterCometRainSix,Hex("#24F0FF"), Hex("#9A4CFF"), 0.94f, 0.46f, 1.68f, 0.32f);
            add("leg_cld_omnislash",    "ataquecriticalandaumacasapratras",             MagicArtEffectPattern.KieranOmnislashPureBurst,Hex("#24FFF0"), Hex("#FFE878"), 1.24f, 0.28f, 1.90f, 0.42f);

            // Selene & Noxian Vaelor (4)
            add("leg_gem_celeste",      "blessing",                                     MagicArtEffectPattern.SeleneCelestialAuroraPillars,Hex("#48C8FF"), Hex("#FFE47A"), 1.02f, 0.38f, 1.48f, 0.22f);
            add("leg_gem_abissal",      "MAGONEGRO",                                    MagicArtEffectPattern.NoxianAbyssalVoidRifts,  Hex("#8E38FF"), Hex("#1E0632"), 1.02f, 0.38f, 1.50f, 0.24f);
            add("leg_gem_asura",        "magiasummoner",                                MagicArtEffectPattern.TwinsAsuraDualElemental, Hex("#FF8C24"), Hex("#8A3BFF"), 0.96f, 0.42f, 1.62f, 0.30f);
            add("leg_gem_eclipse",      "REVIVE",                                       MagicArtEffectPattern.TwinsYinYangEclipseNova, Hex("#FFD84D"), Hex("#6E1AFF"), 0.84f, 0.54f, 1.88f, 0.40f);

            // Darian Locke (2)
            add("leg_bal_leg_snipe",    "Grab And Put Back Rifle",                      MagicArtEffectPattern.DarianCompassContainmentShot,Hex("#38B6FF"), Hex("#FFD84D"), 1.18f, 0.30f, 1.32f, 0.18f);
            add("leg_bal_star_salvo",   "magiasummoner",                                MagicArtEffectPattern.DarianFrigateOrbitalSalvo,Hex("#38D6FF"), Hex("#FFE055"), 0.88f, 0.50f, 1.84f, 0.38f);

            // ==================== 22. SKILLS BASE DE JOB, GRADUAÇÃO & ESPÉCIES (17) ====================
            add("skill_first_aid",            "Magic Heal",                             MagicArtEffectPattern.JobBioFirstAidGlow,          Hex("#48FFA8"), Hex("#E8FFF8"), 1.08f, 0.32f, 1.05f, 0.04f);
            add("skill_shield_bash",          "Sword_and_Shield_Pack_sword and shield attack (4)", MagicArtEffectPattern.JobShieldBashImpact, Hex("#FFD04B"), Hex("#DCE8FF"), 1.12f, 0.30f, 1.18f, 0.20f);
            add("skill_aegis_guard",          "Sword_and_Shield_Pack_sword and shield casting",    MagicArtEffectPattern.JobAegisGuardDome,   Hex("#52D6FF"), Hex("#FFF2B8"), 1.02f, 0.36f, 1.24f, 0.08f);
            add("skill_flare_burst",          "MAGONEGRO",                              MagicArtEffectPattern.JobFlareCrossBurst,          Hex("#FF6A1A"), Hex("#FFE055"), 1.06f, 0.38f, 1.34f, 0.22f);
            add("skill_volt_chain",           "magic cast 1",                           MagicArtEffectPattern.JobVoltChainDiamond,         Hex("#38E8FF"), Hex("#FFFFFF"), 1.14f, 0.34f, 1.38f, 0.24f);
            add("skill_sniper_shot",          "Shooting Arrow",                         MagicArtEffectPattern.JobOrbitalSniperLine,        Hex("#1AF0FF"), Hex("#FFE066"), 1.16f, 0.30f, 1.26f, 0.18f);
            add("skill_haste_pulse",          "blessing",                               MagicArtEffectPattern.JobHastePulseRings,          Hex("#FFE259"), Hex("#64F0FF"), 1.16f, 0.30f, 1.22f, 0.08f);
            add("skill_holy_nova",            "magiasummoner",                          MagicArtEffectPattern.JobStarHolyNovaCross,        Hex("#FFF6C4"), Hex("#48D8FF"), 0.92f, 0.46f, 1.56f, 0.28f);
            add("skill_meteor_drop",          "magiasummoner",                          MagicArtEffectPattern.JobVoidMeteorDiamondDrop,    Hex("#A347FF"), Hex("#FF7A29"), 0.86f, 0.52f, 1.68f, 0.34f);

            // Graduação (3)
            add("skill_grad_tier1",           "Sword_and_Shield_Pack_sword and shield slash (4)", MagicArtEffectPattern.GradTier1PrecisionStrike, Hex("#64F0FF"), Hex("#FFE066"), 1.20f, 0.28f, 1.22f, 0.16f);
            add("skill_grad_tier2",           "Pro_Melee_Axe_Pack_standing melee attack downward",MagicArtEffectPattern.GradTier2TacticalRupture, Hex("#FF7824"), Hex("#FFE266"), 1.04f, 0.36f, 1.48f, 0.26f);
            add("skill_grad_tier3",           "magiasummoner",                          MagicArtEffectPattern.GradTier3StellarJudgement,Hex("#FFF6C4"), Hex("#38D6FF"), 0.84f, 0.52f, 1.82f, 0.38f);

            // Espécies (5)
            add("skill_species_acid_gel",     "Capoeira_Pack_chapaeu de couro",         MagicArtEffectPattern.SpeciesAcidGelSplash,        Hex("#72FF38"), Hex("#24C868"), 1.10f, 0.34f, 1.18f, 0.12f);
            add("skill_species_prism_shard",  "magic cast 1",                           MagicArtEffectPattern.SpeciesPrismShardCross,      Hex("#5CEBFF"), Hex("#D688FF"), 1.14f, 0.32f, 1.32f, 0.18f);
            add("skill_species_magma_eruption","Standing Melee Attack Downward",        MagicArtEffectPattern.SpeciesMagmaEruptionDiamond, Hex("#FF5414"), Hex("#FFD038"), 0.96f, 0.42f, 1.48f, 0.28f);
            add("skill_species_tidal_surge",  "Pro_Melee_Axe_Pack_standing melee attack 360 low", MagicArtEffectPattern.SpeciesAbyssalTidalSurge, Hex("#18B8E8"), Hex("#7CEBFF"), 1.04f, 0.36f, 1.40f, 0.20f);
            add("skill_species_void_rift",    "MAGONEGRO",                              MagicArtEffectPattern.SpeciesVoidRiftLightning,    Hex("#9438FF"), Hex("#38E8FF"), 0.94f, 0.44f, 1.54f, 0.30f);

            // ==================== 23. RAIZ DE HABILIDADES DO PERSONAGEM PRINCIPAL (CLONE: 3 CAMINHOS × 7 SKILLS = 21) ====================
            // O Caminho do Sol (Luz, Fogo & Cura Solar — 7)
            add(ClonePathCatalog.SolChamaAurora,        "magic cast 1",                             MagicArtEffectPattern.CloneSolChamaAurora,        Hex("#FFB632"), Hex("#FFF6C4"), 1.18f, 0.30f, 1.28f, 0.16f);
            add(ClonePathCatalog.SolRaioHelio,          "Sword_and_Shield_Pack_sword and shield casting", MagicArtEffectPattern.CloneSolRaioHelio,    Hex("#FFD84D"), Hex("#FF7224"), 1.08f, 0.34f, 1.46f, 0.22f);
            add(ClonePathCatalog.SolBencaoAlvorada,     "Magic Heal",                               MagicArtEffectPattern.CloneSolBencaoAlvorada,     Hex("#FFF2A8"), Hex("#5EFFB8"), 1.04f, 0.36f, 1.40f, 0.08f);
            add(ClonePathCatalog.SolPilaresFogo,        "magiasummoner",                            MagicArtEffectPattern.CloneSolPilaresFogo,        Hex("#FF781E"), Hex("#FFF0A6"), 0.96f, 0.42f, 1.62f, 0.30f);
            add(ClonePathCatalog.SolMantoSolar,         "blessing",                                 MagicArtEffectPattern.CloneSolMantoSolar,         Hex("#FFD04B"), Hex("#FF8C24"), 1.02f, 0.36f, 1.44f, 0.12f);
            add(ClonePathCatalog.SolJulgamentoRadiante, "Standing Melee Attack Downward",           MagicArtEffectPattern.CloneSolJulgamentoRadiante, Hex("#FFE46B"), Hex("#FFFFFF"), 0.98f, 0.40f, 1.66f, 0.28f);
            add(ClonePathCatalog.SolSupernovaEterna,    "magiasummoner",                            MagicArtEffectPattern.CloneSolSupernovaEterna,    Hex("#FFE259"), Hex("#FF5E14"), 0.84f, 0.50f, 2.25f, 0.48f);

            // O Caminho do Vazio (Invocações, Veneno, Debuffs, Meteoros & Buracos Negros — 7)
            add(ClonePathCatalog.VazToqueEntropia,      "Sword_and_Shield_Pack_sword and shield slash (4)", MagicArtEffectPattern.CloneVazToqueEntropia, Hex("#9C42FF"), Hex("#5EFF6E"), 1.20f, 0.28f, 1.22f, 0.16f);
            add(ClonePathCatalog.VazNevoaVenenosa,      "MAGIADEDEBUFF",                            MagicArtEffectPattern.CloneVazNevoaVenenosa,      Hex("#54F56E"), Hex("#9638FF"), 1.04f, 0.36f, 1.50f, 0.18f);
            add(ClonePathCatalog.VazInvocarEspectro,    "magiasummoner",                            MagicArtEffectPattern.CloneVazInvocarEspectro,    Hex("#AE42FF"), Hex("#3CE6FF"), 0.96f, 0.42f, 1.54f, 0.20f);
            add(ClonePathCatalog.VazMaldicaoAbissal,    "MAGIADEDEBUFF",                            MagicArtEffectPattern.CloneVazMaldicaoAbissal,    Hex("#D442FF"), Hex("#FF3888"), 1.00f, 0.38f, 1.52f, 0.22f);
            add(ClonePathCatalog.VazChuvaMeteoros,      "MAGONEGRO",                                MagicArtEffectPattern.CloneVazChuvaMeteoros,      Hex("#B442FF"), Hex("#FF4898"), 0.90f, 0.46f, 1.76f, 0.34f);
            add(ClonePathCatalog.VazBuracoNegro,        "MAGONEGRO",                                MagicArtEffectPattern.CloneVazBuracoNegro,        Hex("#8C2BFF"), Hex("#FF4CD2"), 0.88f, 0.48f, 1.92f, 0.38f);
            add(ClonePathCatalog.VazColapsoApocalipse,  "magiasummoner",                            MagicArtEffectPattern.CloneVazColapsoApocalipse,  Hex("#A238FF"), Hex("#FF2E88"), 0.82f, 0.52f, 2.35f, 0.52f);

            // O Caminho do Eterno (Tempo, Aceleração/Desaceleração & Manipulação da Realidade — 7)
            add(ClonePathCatalog.EteLaminaCronos,       "Capoeira_Pack_chapa giratoria 2",          MagicArtEffectPattern.CloneEteLaminaCronos,       Hex("#4CEEFF"), Hex("#FFE488"), 1.22f, 0.28f, 1.28f, 0.16f);
            add(ClonePathCatalog.EtePulsoAceleracao,    "blessing",                                 MagicArtEffectPattern.CloneEtePulsoAceleracao,    Hex("#54F4FF"), Hex("#FFE074"), 1.14f, 0.30f, 1.46f, 0.12f);
            add(ClonePathCatalog.EteCampoEstase,        "MAGIADEDEBUFF",                            MagicArtEffectPattern.CloneEteCampoEstase,        Hex("#52C8FF"), Hex("#C6F6FF"), 1.02f, 0.36f, 1.54f, 0.20f);
            add(ClonePathCatalog.EteDobraRealidade,     "Sword_and_Shield_Pack_sword and shield attack (4)", MagicArtEffectPattern.CloneEteDobraRealidade, Hex("#6CEEFF"), Hex("#C48CFF"), 1.24f, 0.26f, 1.48f, 0.24f);
            add(ClonePathCatalog.EteFraturaEspaco,      "Pro_Melee_Axe_Pack_standing melee attack downward", MagicArtEffectPattern.CloneEteFraturaEspaco,  Hex("#48EAFF"), Hex("#B878FF"), 1.00f, 0.38f, 1.64f, 0.28f);
            add(ClonePathCatalog.EteReversaoQuantica,   "Magic Heal",                               MagicArtEffectPattern.CloneEteReversaoQuantica,   Hex("#5CFFD4"), Hex("#FFE88C"), 1.02f, 0.36f, 1.50f, 0.12f);
            add(ClonePathCatalog.EteJuizoEternidade,    "magiasummoner",                            MagicArtEffectPattern.CloneEteJuizoEternidade,    Hex("#5CEEFF"), Hex("#FFE278"), 0.84f, 0.50f, 2.35f, 0.50f);
        }
    }
}
