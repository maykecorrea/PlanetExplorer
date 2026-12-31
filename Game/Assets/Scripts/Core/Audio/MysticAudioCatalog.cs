using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Audio
{
    public enum MysticMonsterAction
    {
        Spawn = 0,
        Idle = 1,
        IdleLoop = 2,
        Aggro = 3,
        Attack = 4,
        Skill = 5,
        Hurt = 6,
        Death = 7
    }

    public enum MysticAcousticEnvironment
    {
        KharDunCrater = 0,
        CavernCrystal = 1,
        VaelMoraSurface = 2,
        VaelMoraSubmerged = 3,
        FerrumIX = 4,
        NoZero = 5,
        MiragemDeVidro = 6,
        SelvaVyr = 7,
        FendaDestrocos = 8,
        EclipsePerpetuo = 9,
        MarDeNevoa = 10,
        CoracaoAnu = 11,
        PortoLivreAnu = 12,
        AureaNexo = 13,
        DreamWorld = 14,
        SpaceDeep = 15,
        SecretSanctuary = 16,
        ArchonBase = 17
    }

    public readonly struct MysticEnvironmentProfile
    {
        public readonly MysticAcousticEnvironment Environment;
        public readonly string AmbientLoopResourcePath;
        public readonly float DefaultAmbientVolume;
        public readonly float WarmthLowPassHz;
        public readonly string DefaultFootstepKey;
        public readonly bool UseSubtleReverb;
        public readonly float ReverbWetLevel; // Unity AudioReverbPreset hint via decay/dry/wet

        public MysticEnvironmentProfile(
            MysticAcousticEnvironment environment,
            string ambientLoopResourcePath,
            float defaultAmbientVolume,
            float warmthLowPassHz,
            string defaultFootstepKey,
            bool useSubtleReverb,
            float reverbWetLevel)
        {
            Environment = environment;
            AmbientLoopResourcePath = ambientLoopResourcePath;
            DefaultAmbientVolume = defaultAmbientVolume;
            WarmthLowPassHz = warmthLowPassHz;
            DefaultFootstepKey = defaultFootstepKey;
            UseSubtleReverb = useSubtleReverb;
            ReverbWetLevel = reverbWetLevel;
        }
    }

    /// <summary>
    /// Catálogo puro C# (zero dependência de UnityEngine) da biblioteca mística e suave de áudio:
    /// - 18 perfis acústicos/ambientes estéreo sem costura cobrindo TODAS as 26 cenas do jogo.
    /// - 101 espécies de monstros (60 pm_*, 11 sm_*, 5 mb_*/Hidra, 14 kd_*/monster_*, 5 Vael-Mora, 6 Planetas Secretos).
    /// - 42 SFX místicos gerais (UI, mundo, magia, espaço, mísseis, RTS, passos por bioma).
    /// - 9 drop-ins de alta qualidade de Vael-Mora em Resources/Audio/VaelMora/.
    /// </summary>
    public static class MysticAudioCatalog
    {
        public const string AmbiencePrefix = "Audio/SFX/ambience/";
        public const string GeneralPrefix = "Audio/SFX/mystic_general/gen_";
        public const string PlanetaryMonsterPrefix = "Audio/SFX/monsters_pm/";
        public const string SpaceMonsterPrefix = "Audio/SFX/monsters_sm/";
        public const string MiniBossPrefix = "Audio/SFX/monsters_mb/";
        public const string KharDunMonsterPrefix = "Audio/SFX/monsters_kd/";
        public const string VaelMoraBossPrefix = "Audio/SFX/monsters_vm/";
        public const string SecretGuardianPrefix = "Audio/SFX/monsters_secret/";
        public const string VaelMoraDropInPrefix = "Audio/VaelMora/";

        public static readonly string[] AllGeneralKeys =
        {
            "ui_hover_soft", "ui_click_crystal", "ui_tab_silk", "ui_modal_open", "ui_modal_close",
            "ui_confirm_chime", "ui_error_soft", "ui_coin_shimmer", "ui_equip_seal", "ui_skill_ready",
            "ui_quest_complete", "ui_save_seal", "ui_decode_success",
            "ui_gem_socket", "ui_gem_unsocket", "ui_gem_destiny_socket", "ui_gem_fuse_success", "ui_gem_fuse_fail",
            "world_loot_drop", "world_item_pickup", "world_chest_open", "world_chest_super",
            "world_checkpoint_bloom", "world_portal_enter", "world_rest_lullaby", "world_forge_chime",
            "level_up_celestial", "heal_dew_choir", "shield_aether_bloom", "buff_astral_shimmer",
            "crit_harmonic_ring", "magic_cast_velvet",
            "space_warp_jump", "space_target_lock", "space_dock_latch", "space_skill_cast",
            "missile_seeker_loop", "missile_lock_confirmed", "missile_launch", "missile_rwr_warning",
            "rts_build_mystic", "rts_unit_ready", "rts_warning_horn",
            "step_crystal", "step_sand_glass", "step_spore_moss", "step_void_glass"
        };

        public static readonly string[] AllVaelMoraDropIns =
        {
            "sfx_estalo_vacuo", "sfx_bracada", "sfx_impact_deep", "sfx_impact",
            "sfx_ring_deny", "sfx_chime", "sfx_acid_hiss", "amb_subaquatico", "vo_slime_graves"
        };

        public static readonly string[] AllMiniBossIds =
        {
            "mb_cerbero_ossario", "mb_devorador_fauces", "mb_escorpiao_carmesim",
            "mb_cao_basalto_magma", "khardun_general_dragao_tres_cabecas"
        };

        public static readonly string[] AllKharDunMonsterIds =
        {
            "khardun_cavaleiro_espectral", "khardun_crystal_scorpion", "khardun_dragaozinho_cristal",
            "khardun_garca_mecanica", "khardun_golem_cogumelo", "khardun_juggernaut_blindado",
            "khardun_olho_cosmico", "khardun_planta_carnivora", "khardun_sapo_automato",
            "khardun_vespa_mecanica", "monster_abyssal_eye", "monster_abyssal_paladin",
            "monster_mechanical_dragon", "monster_jackpot_goblin"
        };

        public static readonly string[] AllVaelMoraBossIds =
        {
            "boss_arvore_ancestral", "boss_rei_glob", "boss_serpente_cosmica",
            "boss_gigante_arvore", "boss_guardiao_cristal"
        };

        public static readonly string[] AllSecretGuardianIds =
        {
            "secret_santuario_eter", "secret_orbe_obsidiana", "secret_nebula_draconis",
            "secret_talassa_guardian", "secret_forja_eter", "secret_trono_estrelas"
        };

        private static readonly HashSet<string> MiniBossSet = new HashSet<string>(AllMiniBossIds, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> KharDunSet = new HashSet<string>(AllKharDunMonsterIds, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> VaelBossSet = new HashSet<string>(AllVaelMoraBossIds, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> SecretSet = new HashSet<string>(AllSecretGuardianIds, StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<MysticAcousticEnvironment, MysticEnvironmentProfile> Profiles =
            new Dictionary<MysticAcousticEnvironment, MysticEnvironmentProfile>
            {
                { MysticAcousticEnvironment.KharDunCrater,     new MysticEnvironmentProfile(MysticAcousticEnvironment.KharDunCrater,     AmbiencePrefix + "amb_khardun_crater_loop",    0.34f, 18000f, "step_sand_glass", true, 0.16f) },
                { MysticAcousticEnvironment.CavernCrystal,     new MysticEnvironmentProfile(MysticAcousticEnvironment.CavernCrystal,     AmbiencePrefix + "amb_cavern_loop",            0.38f, 16500f, "step_crystal",    true, 0.28f) },
                { MysticAcousticEnvironment.VaelMoraSurface,   new MysticEnvironmentProfile(MysticAcousticEnvironment.VaelMoraSurface,   AmbiencePrefix + "amb_vaelmora_surface_loop",  0.34f, 17500f, "step_spore_moss", true, 0.24f) },
                { MysticAcousticEnvironment.VaelMoraSubmerged, new MysticEnvironmentProfile(MysticAcousticEnvironment.VaelMoraSubmerged, AmbiencePrefix + "amb_vaelmora_submerged_loop",0.40f,  1150f, "step_spore_moss", true, 0.34f) },
                { MysticAcousticEnvironment.FerrumIX,          new MysticEnvironmentProfile(MysticAcousticEnvironment.FerrumIX,          AmbiencePrefix + "amb_ferrum_ix_loop",         0.36f, 15500f, "step_sand_glass", true, 0.22f) },
                { MysticAcousticEnvironment.NoZero,            new MysticEnvironmentProfile(MysticAcousticEnvironment.NoZero,            AmbiencePrefix + "amb_no_zero_loop",           0.36f, 18500f, "step_crystal",    true, 0.30f) },
                { MysticAcousticEnvironment.MiragemDeVidro,    new MysticEnvironmentProfile(MysticAcousticEnvironment.MiragemDeVidro,    AmbiencePrefix + "amb_miragem_vidro_loop",     0.36f, 18500f, "step_sand_glass", true, 0.20f) },
                { MysticAcousticEnvironment.SelvaVyr,          new MysticEnvironmentProfile(MysticAcousticEnvironment.SelvaVyr,          AmbiencePrefix + "amb_selva_vyr_loop",         0.38f, 16000f, "step_spore_moss", true, 0.22f) },
                { MysticAcousticEnvironment.FendaDestrocos,    new MysticEnvironmentProfile(MysticAcousticEnvironment.FendaDestrocos,    AmbiencePrefix + "amb_fenda_destrocos_loop",   0.38f, 15500f, "step_void_glass", true, 0.32f) },
                { MysticAcousticEnvironment.EclipsePerpetuo,   new MysticEnvironmentProfile(MysticAcousticEnvironment.EclipsePerpetuo,   AmbiencePrefix + "amb_eclipse_perpetuo_loop",  0.40f, 14500f, "step_void_glass", true, 0.34f) },
                { MysticAcousticEnvironment.MarDeNevoa,        new MysticEnvironmentProfile(MysticAcousticEnvironment.MarDeNevoa,        AmbiencePrefix + "amb_mar_de_nevoa_loop",      0.38f, 14000f, "step_spore_moss", true, 0.30f) },
                { MysticAcousticEnvironment.CoracaoAnu,        new MysticEnvironmentProfile(MysticAcousticEnvironment.CoracaoAnu,        AmbiencePrefix + "amb_coracao_anu_loop",       0.38f, 19000f, "step_crystal",    true, 0.34f) },
                { MysticAcousticEnvironment.PortoLivreAnu,     new MysticEnvironmentProfile(MysticAcousticEnvironment.PortoLivreAnu,     AmbiencePrefix + "amb_porto_livre_anu_loop",   0.32f, 18500f, "step_crystal",    true, 0.24f) },
                { MysticAcousticEnvironment.AureaNexo,         new MysticEnvironmentProfile(MysticAcousticEnvironment.AureaNexo,         AmbiencePrefix + "amb_aurea_nexo_loop",        0.30f, 19000f, "step_crystal",    true, 0.22f) },
                { MysticAcousticEnvironment.DreamWorld,        new MysticEnvironmentProfile(MysticAcousticEnvironment.DreamWorld,        AmbiencePrefix + "amb_dream_world_loop",       0.38f, 18500f, "step_void_glass", true, 0.36f) },
                { MysticAcousticEnvironment.SpaceDeep,         new MysticEnvironmentProfile(MysticAcousticEnvironment.SpaceDeep,         AmbiencePrefix + "amb_space_deep_loop",        0.36f, 15000f, "step_void_glass", true, 0.38f) },
                { MysticAcousticEnvironment.SecretSanctuary,   new MysticEnvironmentProfile(MysticAcousticEnvironment.SecretSanctuary,   AmbiencePrefix + "amb_secret_sanctuary_loop",  0.38f, 19000f, "step_crystal",    true, 0.36f) },
                { MysticAcousticEnvironment.ArchonBase,        new MysticEnvironmentProfile(MysticAcousticEnvironment.ArchonBase,        AmbiencePrefix + "amb_archon_base_loop",       0.40f, 13000f, "step_void_glass", true, 0.32f) },
            };

        public static MysticEnvironmentProfile GetEnvironmentProfile(MysticAcousticEnvironment env)
        {
            return Profiles.TryGetValue(env, out var p) ? p : Profiles[MysticAcousticEnvironment.SpaceDeep];
        }

        public static IEnumerable<MysticEnvironmentProfile> AllEnvironmentProfiles => Profiles.Values;

        public static MysticAcousticEnvironment ResolveEnvironmentForSceneName(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return MysticAcousticEnvironment.SpaceDeep;

            string s = sceneName;
            if (s.IndexOf("KharDun_CenarioA", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.KharDunCrater;
            if (s.IndexOf("KharDun_CenarioB", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.CavernCrystal;
            if (s.IndexOf("KharDun_CenarioC", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.CavernCrystal;
            if (s.IndexOf("VaelMora", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.VaelMoraSurface;
            if (s.IndexOf("FerrumIX", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.FerrumIX;
            if (s.IndexOf("NoZero", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.NoZero;
            if (s.IndexOf("MiragemDeVidro", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.MiragemDeVidro;
            if (s.IndexOf("SelvaVyr", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.SelvaVyr;
            if (s.IndexOf("FendaDestrocos", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.FendaDestrocos;
            if (s.IndexOf("EclipsePerpetuo", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.EclipsePerpetuo;
            if (s.IndexOf("MarDeNevoa", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.MarDeNevoa;
            if (s.IndexOf("CoracaoAnu", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.CoracaoAnu;
            if (s.IndexOf("PortoLivreAnu", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.PortoLivreAnu;
            if (s.IndexOf("AureaNexo", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.AureaNexo;
            if (s.IndexOf("DreamWorld", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.DreamWorld;
            if (s.IndexOf("ArchonBase", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.ArchonBase;
            if (s.IndexOf("Scene_Secret_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (s.IndexOf("OrbeObsidiana", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.FerrumIX;
                if (s.IndexOf("ForjaEter", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.FerrumIX;
                if (s.IndexOf("NebulaDraconis", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.EclipsePerpetuo;
                if (s.IndexOf("TronoEstrelas", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.DreamWorld;
                return MysticAcousticEnvironment.SecretSanctuary;
            }
            if (s.IndexOf("PlanetaryConquest", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.KharDunCrater;
            if (s.IndexOf("Hangar_360", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.PortoLivreAnu;
            if (s.IndexOf("MotherShip", StringComparison.OrdinalIgnoreCase) >= 0) return MysticAcousticEnvironment.SpaceDeep;
            return MysticAcousticEnvironment.SpaceDeep;
        }

        public static string ResolveSecretGuardianIdForPlanet(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return "secret_santuario_eter";
            if (planetId.IndexOf("14", StringComparison.OrdinalIgnoreCase) >= 0 || planetId.IndexOf("obsid", StringComparison.OrdinalIgnoreCase) >= 0)
                return "secret_orbe_obsidiana";
            if (planetId.IndexOf("17", StringComparison.OrdinalIgnoreCase) >= 0 || planetId.IndexOf("dracon", StringComparison.OrdinalIgnoreCase) >= 0)
                return "secret_nebula_draconis";
            if (planetId.IndexOf("18", StringComparison.OrdinalIgnoreCase) >= 0 || planetId.IndexOf("talassa", StringComparison.OrdinalIgnoreCase) >= 0 || planetId.IndexOf("glacial", StringComparison.OrdinalIgnoreCase) >= 0)
                return "secret_talassa_guardian";
            if (planetId.IndexOf("19", StringComparison.OrdinalIgnoreCase) >= 0 || planetId.IndexOf("forja", StringComparison.OrdinalIgnoreCase) >= 0)
                return "secret_forja_eter";
            if (planetId.IndexOf("25", StringComparison.OrdinalIgnoreCase) >= 0 || planetId.IndexOf("trono", StringComparison.OrdinalIgnoreCase) >= 0)
                return "secret_trono_estrelas";
            return "secret_santuario_eter";
        }

        public static string GeneralResourcePath(string key) => GeneralPrefix + (key ?? string.Empty);

        public static bool HasDedicatedMonsterBank(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId)) return false;
            return speciesId.StartsWith("pm_", StringComparison.OrdinalIgnoreCase)
                || speciesId.StartsWith("sm_", StringComparison.OrdinalIgnoreCase)
                || MiniBossSet.Contains(speciesId)
                || KharDunSet.Contains(speciesId)
                || VaelBossSet.Contains(speciesId)
                || SecretSet.Contains(speciesId);
        }

        public static string ActionSuffix(MysticMonsterAction action)
        {
            switch (action)
            {
                case MysticMonsterAction.Spawn: return "spawn";
                case MysticMonsterAction.Idle: return "idle";
                case MysticMonsterAction.IdleLoop: return "idle_loop";
                case MysticMonsterAction.Aggro: return "aggro";
                case MysticMonsterAction.Attack: return "attack";
                case MysticMonsterAction.Skill: return "skill";
                case MysticMonsterAction.Hurt: return "hurt";
                case MysticMonsterAction.Death: return "death";
                default: return "idle";
            }
        }

        /// <summary>
        /// Resolve o caminho completo em Resources/ (sem extensão) para o som único da espécie e ação.
        /// Mapeia ações sem arquivo dedicado naquela família para o equivalente natural (ex.: Spawn -> Aggro).
        /// </summary>
        public static string ResolveMonsterActionPath(string speciesId, MysticMonsterAction action)
        {
            if (string.IsNullOrEmpty(speciesId)) return null;

            string act = ActionSuffix(action);
            if (speciesId.StartsWith("pm_", StringComparison.OrdinalIgnoreCase))
            {
                if (action == MysticMonsterAction.Spawn) act = "aggro";
                else if (action == MysticMonsterAction.IdleLoop) act = "idle";
                return PlanetaryMonsterPrefix + speciesId + "_" + act;
            }
            if (speciesId.StartsWith("sm_", StringComparison.OrdinalIgnoreCase))
            {
                if (action == MysticMonsterAction.Aggro) act = "spawn";
                else if (action == MysticMonsterAction.IdleLoop) act = "idle";
                return SpaceMonsterPrefix + speciesId + "_" + act;
            }
            if (MiniBossSet.Contains(speciesId))
            {
                if (action == MysticMonsterAction.Idle) act = "idle_loop";
                return MiniBossPrefix + speciesId + "_" + act;
            }
            if (KharDunSet.Contains(speciesId))
            {
                if (action == MysticMonsterAction.Spawn) act = "aggro";
                else if (action == MysticMonsterAction.IdleLoop) act = "idle";
                return KharDunMonsterPrefix + speciesId + "_" + act;
            }
            if (VaelBossSet.Contains(speciesId))
            {
                if (action == MysticMonsterAction.Aggro) act = "spawn";
                else if (action == MysticMonsterAction.Idle) act = "idle_loop";
                return VaelMoraBossPrefix + speciesId + "_" + act;
            }
            if (SecretSet.Contains(speciesId))
            {
                if (action == MysticMonsterAction.Aggro) act = "spawn";
                else if (action == MysticMonsterAction.Idle) act = "idle_loop";
                return SecretGuardianPrefix + speciesId + "_" + act;
            }
            return null;
        }

        public static bool IsStereoMonsterBank(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId)) return false;
            return speciesId.StartsWith("sm_", StringComparison.OrdinalIgnoreCase)
                || SecretSet.Contains(speciesId);
        }
    }
}
