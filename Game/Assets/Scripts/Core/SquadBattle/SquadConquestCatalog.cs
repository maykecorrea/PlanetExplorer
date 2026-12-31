using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Catálogo Mestre do Modo Conquista Planetária (StarCraft + LoL + Warcraft):
    /// - Time ANU: TODAS as 22 Classes Arcanas + 13 Heróis Únicos (incluindo Arconte do Éter, 35 Tropas Terrenas),
    ///   9 Monstros Aliados, 9 Naves Estelares Aéreas e 3 Coletores Warcraft.
    /// - Base ANU: 100% composta pelos modelos 3D reais da Terra Nova (Stage01Props) e Cidade Principal (Áurea-Nexo).
    /// - Império Arconde: Base Arconde completa (Cidadela Catedral, Cripta, Fossa de Monstros, Doca Orbital,
    ///   Altar dos Generais, Torre Espinho, Extrator), 11 Monstros Corrompidos, 5 Naves da Armada Arconte e
    ///   6 GENERAIS ESPECIAIS DO ARCONDE (heróis da força contrária com 4 skills reais cada).
    /// </summary>
    public static class SquadConquestCatalog
    {
        // Novas estruturas de Conquista Planetária (somadas às 12 existentes em SquadCatalog)
        public const string ExpMonsterDen = "exp_covil_monstros";
        public const string ExpShipHangar = "exp_hangar_naves";
        public const string ExpMineRefinery = "exp_mina_base";
        public const string ExpWorkerDrone = "exp_coletor_drone";
        public const string ExpWorkerGolem = "exp_coletor_golem";
        public const string VoidWorkerGolem = "void_coletor_golem";

        public const string VoidMonsterPit = "void_fossa_monstros";
        public const string VoidShipyard = "void_estaleiro";
        public const string VoidMineExtractor = "void_refinaria";

        public const string IconModAnuAstralShrine = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_astral_shrine";
        public const string IconModAnuRelayBeacon = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_relay_beacon";
        public const string IconModAnuSpireTower = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_spire_tower";

        private static readonly List<SquadUnitDef> _anuGroundClasses = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _anuUniqueClasses = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _anuMonsters = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _anuShips = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _archonMonsters = new List<SquadUnitDef>();
        private static readonly List<SquadUnitDef> _archonShips = new List<SquadUnitDef>();
        private static readonly List<SquadArchonGeneralDef> _archonGenerals = new List<SquadArchonGeneralDef>();
        private static readonly Dictionary<string, SquadArchonGeneralDef> _generalsById = new Dictionary<string, SquadArchonGeneralDef>(StringComparer.Ordinal);
        private static bool _initialized;

        public static IReadOnlyList<SquadUnitDef> AnuGroundClasses { get { EnsureInitialized(); return _anuGroundClasses; } }
        public static IReadOnlyList<SquadUnitDef> AnuUniqueClasses { get { EnsureInitialized(); return _anuUniqueClasses; } }
        public static IReadOnlyList<SquadUnitDef> AnuMonsters { get { EnsureInitialized(); return _anuMonsters; } }
        public static IReadOnlyList<SquadUnitDef> AnuShips { get { EnsureInitialized(); return _anuShips; } }
        public static IReadOnlyList<SquadUnitDef> ArchonMonsters { get { EnsureInitialized(); return _archonMonsters; } }
        public static IReadOnlyList<SquadUnitDef> ArchonShips { get { EnsureInitialized(); return _archonShips; } }
        public static IReadOnlyList<SquadArchonGeneralDef> ArchonGenerals { get { EnsureInitialized(); return _archonGenerals; } }

        public static SquadArchonGeneralDef GetArchonGeneral(string id)
        {
            EnsureInitialized();
            return id != null && _generalsById.TryGetValue(id, out var g) ? g : null;
        }

        /// <summary>Retorna o(s) General(is) Arconde responsável(is) por defender um planeta específico.</summary>
        public static List<SquadArchonGeneralDef> GetDefendingGeneralsForPlanet(string planetId, int planetTier)
        {
            EnsureInitialized();
            var list = new List<SquadArchonGeneralDef>();
            string primaryId = ResolvePrimaryGeneralIdForPlanet(planetId, planetTier);
            var primary = GetArchonGeneral(primaryId) ?? _archonGenerals[0];
            list.Add(primary);

            // Planetas de tier >= 3 recebem um 2º General Arconde flanqueador na outra rota
            if (planetTier >= 3 && _archonGenerals.Count >= 2)
            {
                string secondaryId = ResolveSecondaryGeneralIdForPlanet(planetId, primary.GeneralId);
                var sec = GetArchonGeneral(secondaryId);
                if (sec != null && sec.GeneralId != primary.GeneralId) list.Add(sec);
            }
            return list;
        }

        private static string ResolvePrimaryGeneralIdForPlanet(string planetId, int tier)
        {
            switch ((planetId ?? "").Trim().ToLowerInvariant())
            {
                case "planet_terra_verde": return "gen_archon_vorath";
                case "planet_oceania": return "gen_archon_nyxara";
                case "planet_ferrum": return "gen_archon_kralox";
                case "planet_cristal": return "gen_archon_zephyra";
                case "planet_vulcan": return "gen_archon_kralox";
                case "planet_duna": return "gen_archon_morthael";
                case "planet_vyr": return "gen_archon_morthael";
                case "planet_fenda": return "gen_archon_zephyra";
                case "planet_eclipse": return "gen_archon_nyxara";
                case "planet_anu_core": return "gen_archon_malakor_avatar";
                case "planet_secret_aether": return "gen_archon_malakor_avatar";
                case "cosmos_planet_12": return "gen_archon_vorath";
                case "cosmos_planet_13": return "gen_archon_nyxara";
                case "cosmos_planet_14": return "gen_archon_kralox";
                case "cosmos_planet_15": return "gen_archon_zephyra";
                case "cosmos_planet_16": return "gen_archon_vorath";
                case "cosmos_planet_17": return "gen_archon_malakor_avatar";
                case "cosmos_planet_18": return "gen_archon_nyxara";
                case "cosmos_planet_19": return "gen_archon_kralox";
                case "cosmos_planet_20": return "gen_archon_morthael";
                case "cosmos_planet_21": return "gen_archon_kralox";
                case "cosmos_planet_22": return "gen_archon_zephyra";
                case "cosmos_planet_23": return "gen_archon_zephyra";
                case "cosmos_planet_24": return "gen_archon_morthael";
                case "cosmos_planet_25": return "gen_archon_malakor_avatar";
                case "cosmos_planet_jupiter": return "gen_archon_malakor_avatar";
                default:
                    if (tier >= 5) return "gen_archon_malakor_avatar";
                    if (tier == 4) return "gen_archon_nyxara";
                    if (tier == 3) return "gen_archon_kralox";
                    if (tier == 2) return "gen_archon_zephyra";
                    return "gen_archon_vorath";
            }
        }

        private static string ResolveSecondaryGeneralIdForPlanet(string planetId, string primaryId)
        {
            switch ((planetId ?? "").Trim().ToLowerInvariant())
            {
                case "planet_vulcan": return "gen_archon_zephyra";
                case "planet_duna": return "gen_archon_vorath";
                case "planet_vyr": return "gen_archon_nyxara";
                case "planet_fenda": return "gen_archon_kralox";
                case "planet_eclipse": return "gen_archon_vorath";
                case "planet_anu_core": return "gen_archon_nyxara";
                case "planet_secret_aether": return "gen_archon_zephyra";
                case "cosmos_planet_13": return "gen_archon_kralox";
                case "cosmos_planet_14": return "gen_archon_morthael";
                case "cosmos_planet_17": return "gen_archon_kralox";
                case "cosmos_planet_18": return "gen_archon_zephyra";
                case "cosmos_planet_19": return "gen_archon_vorath";
                case "cosmos_planet_22": return "gen_archon_morthael";
                case "cosmos_planet_23": return "gen_archon_vorath";
                case "cosmos_planet_24": return "gen_archon_kralox";
                case "cosmos_planet_25": return "gen_archon_zephyra";
                case "cosmos_planet_jupiter": return "gen_archon_nyxara";
                default:
                    if (primaryId == "gen_archon_malakor_avatar") return "gen_archon_nyxara";
                    if (primaryId == "gen_archon_kralox") return "gen_archon_zephyra";
                    if (primaryId == "gen_archon_nyxara") return "gen_archon_vorath";
                    if (primaryId == "gen_archon_morthael") return "gen_archon_vorath";
                    return "gen_archon_morthael";
            }
        }

        public static void EnsureInitialized()
        {
            // Acessar SquadCatalog garante que o static ctor rode e invoque RegisterAll
            _ = SquadCatalog.Unit(SquadCatalog.ExpWorker);
        }

        internal static void RegisterAll(Action<SquadUnitDef> addUnit, Action<SquadBuildingDef> addBuilding, Func<string, SquadBuildingDef> getBuilding)
        {
            if (_initialized) return;
            _initialized = true;

            RegisterAnuCollectors(addUnit);
            RegisterAll22ArcanaClasses(addUnit);
            RegisterAllUniqueHeroClasses(addUnit);
            RegisterAnuMonsters(addUnit);
            RegisterAnuShips(addUnit);
            RegisterArchonMonsters(addUnit);
            RegisterArchonShips(addUnit);
            RegisterArchonGenerals();
            ConfigureBaseBuildingsAndNewModules(addBuilding, getBuilding);
        }

        // IDs de habilidade com PNG 256x256 próprio verificado em Resources/Textures/UI/Skills/.
        // Novos IDs com arte dedicada devem ser adicionados aqui; os demais usam ícone temático real
        // (ou "" para que SquadBattleController.Input.cs resolva via switch (a.Kind)), evitando skill_basic_strike.
        private static readonly HashSet<string> VerifiedSkillIconIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "alq_acid_flask", "alq_nanosoro", "anu_corte_soberano", "anu_espiral_borboleta",
            "anu_julgamento_anu", "anu_lamina_astral", "arc_fire", "arc_flare",
            "ati_headshot_aim", "ati_photon_rain", "cav_abis", "cav_armor_pact",
            "cav_colap", "cav_onda", "cav_rupt", "cav_sang",
            "cro_haste", "cro_meteor", "emi_alpha_sleep", "emi_inspire",
            "esp_phase_barrage", "esp_venom_blade", "eter_campo_gravidade", "eter_meteoro_dual",
            "hol_prism_beam", "hol_singularity_clone", "inv_bahamut", "inv_titan_solar",
            "lan_meteor_lance", "lan_orbital_drop", "leg_bal_barrage", "leg_bal_star_salvo",
            "leg_beo_petrify_blade", "leg_beo_shock", "leg_cld_meteorain", "leg_cld_omnislash",
            "leg_gem_abissal", "leg_gem_asura", "leg_gem_celeste", "leg_gem_eclipse",
            "leg_mel_break_armor", "leg_mel_system_crash", "leg_mus_arm", "leg_mus_head",
            "leg_orl_solar_cleave", "leg_orl_trinity_blade", "leg_pal_nova", "leg_pal_stasis",
            "leg_rei_holy", "leg_rei_solar_breath", "lum_holy", "lum_restore",
            "mon_chakra", "mon_shock", "nuc_big_bang", "nuc_stellar_pulse",
            "ora_stasis_prison", "ora_temporal_collapse", "psi_drain", "psi_petrify",
            "ron_ashura", "ron_masamune", "saq_backstab", "saq_phantom_heist",
            "sin_cosmic_symphony", "sin_vital_pulse", "suc_rush", "suc_shrapnel",
            "tec_entropy_dance", "tec_siphon_dance", "ter_cryo_bloom", "ter_tectonic",
            "van_bastion_taunt", "van_titan_slam", "vaz_buraco_negro", "vaz_chuva_meteoros",
            "vaz_colapso_apocalipse",
            // +137 ícones PNG 256x256 RGBA (Conquista RTS), agrupados por prefixo:
            // anu_* (34)
            "anu_af_nanite", "anu_af_stasis", "anu_ark_cannon", "anu_ark_resonance",
            "anu_bas_shred", "anu_bas_taunt", "anu_car_launch", "anu_car_shield",
            "anu_flak_barrage", "anu_flak_shred", "anu_grv_pull", "anu_grv_reveal",
            "anu_hrp_ensnare", "anu_hrp_lance", "anu_kdz_emp_detonate", "anu_kdz_emp_stun",
            "anu_mc_breaker", "anu_mc_storm", "anu_prb_reveal", "anu_prb_slow",
            "anu_prg_dispel", "anu_prg_slow", "anu_rg_lance", "anu_rg_overcharge",
            "anu_ser_lance", "anu_ser_shield", "anu_si_burst", "anu_si_overdrive",
            "anu_spk_burn", "anu_spk_detonate", "anu_stl_blink", "anu_stl_silence",
            "anu_zg_grav", "anu_zg_spear",
            // arc_* (45)
            "arc_aco_frenzy", "arc_aco_rend", "arc_bom_shell", "arc_bom_siege",
            "arc_car_launch", "arc_car_reveal", "arc_cer_cleave", "arc_cer_taunt",
            "arc_eye_reveal", "arc_eye_slow", "arc_flak_shred", "arc_flak_volley",
            "arc_hrp_pull", "arc_hrp_shred", "arc_ll_chain", "arc_ll_emp",
            "arc_mrk_lock", "arc_mrk_shred", "arc_scg_detonate", "arc_scg_shred",
            "arc_sd_artillery", "arc_sd_barrage", "arc_sl_shock", "arc_sl_vortex",
            "arc_snp_lock", "arc_snp_rail", "arc_sph_burn", "arc_sph_heal",
            "arc_sph_slow", "arc_stk_blink", "arc_stk_silence", "arc_tmp_burn",
            "arc_tmp_shield", "arc_vol_detonate", "arc_vol_shred", "arc_vs_blink",
            "arc_vs_slash", "arc_war_mend", "arc_war_purge", "arc_we_omega",
            "arc_we_spears", "arc_web_ensnare", "arc_web_poison", "arc_wrt_burn",
            "arc_wrt_strike",
            // cl_* (6)
            "cl_fl_burst", "cl_fl_dash", "cl_t2_nanite", "cl_t2_torp",
            "cl_v1_blink", "cl_v1_burst",
            // crab_* (4)
            "crab_pincer_slam", "crab_pincer_stun", "crab_seismic_slam", "crab_shell_guard",
            // crp_* (6)
            "crp_cdrg_nova", "crp_esc_shred", "crp_farol_rev", "crp_hidra_psn",
            "crp_hier_sil", "crp_pang_slow",
            // gen_* (1)
            "gen_mon_drg_breath",
            // mon_* (37)
            "mon_bee_sonic", "mon_bee_sting", "mon_drg_breath", "mon_drg_melt",
            "mon_ehk_blade", "mon_ehk_pillars", "mon_eye_beam", "mon_eye_petrify",
            "mon_flam_lance", "mon_flam_ray", "mon_frog_leap", "mon_frog_whip",
            "mon_inq_eclipse", "mon_kargos_hammer", "mon_kargos_quake", "mon_kargos_steel",
            "mon_obs_claws", "mon_obs_erupt", "mon_pal_exec", "mon_pal_slash",
            "mon_rac_emp", "mon_rac_kick", "mon_reaper_collapse", "mon_scorp_laser",
            "mon_scorp_whip", "mon_shr_nova", "mon_shr_regen", "mon_slag_dash",
            "mon_slag_spit", "mon_tit_aegis", "mon_tit_nova", "mon_vb_horn",
            "mon_vb_rift", "mon_vyr_acid", "mon_vyr_pollen", "mon_wyv_breath",
            "mon_wyv_dive",
            // mw_* (4)
            "mw_spear_crystal_burst", "mw_spear_crystal_burst_heavy", "mw_spear_prism_thrust", "mw_spear_prism_thrust_heavy",
        };

        internal static string ResolveCatalogAbilityIconKey(string id, SquadAbilityKind kind)
        {
            if (!string.IsNullOrEmpty(id) && VerifiedSkillIconIds.Contains(id))
                return id;
            switch (kind)
            {
                case SquadAbilityKind.Damage: return "Textures/UI/PlanetaryConquest/Icons/icon_pc_attack_move";
                case SquadAbilityKind.Heal: return "Textures/UI/Skills/skill_first_aid";
                case SquadAbilityKind.Rally: return "Textures/UI/PlanetaryConquest/Icons/icon_pc_rally";
                case SquadAbilityKind.Stun: return "Textures/UI/Skills/skill_shield_bash";
                default: return ""; // SquadBattleController.Input.cs resolve os 16 icon_pc_cmd_* e AreaDamage -> icon_pc_orbital.
            }
        }

        private static SquadAbilityDef Ab(string id, string name, SquadAbilityKind kind, int power, float cd, float range, float radius = 0f, int mana = 25, float dur = 0f, bool ult = false, string iconId = null)
            => new SquadAbilityDef
            {
                SkillId = id, NamePt = name, IconKey = ResolveCatalogAbilityIconKey(iconId ?? id, kind), Kind = kind, Power = power,
                Cooldown = cd, Range = range, Radius = radius, ManaCost = mana, Duration = dur, DurationSeconds = dur,
                RequiredHeroLevel = 1, IsUltimate = ult
            };

        private static void RegisterAnuCollectors(Action<SquadUnitDef> addUnit)
        {
            var spider = SquadCatalog.Unit(SquadCatalog.ExpWorker);
            if (spider != null)
            {
                spider.Branch = SquadTroopBranch.Worker;
                spider.ModelPath = "Models/SquadBattle/Units/exp_coletor";
                spider.FallbackModelPath = "Models/Props/collector_concept_01_spider_rover";
                spider.PortraitPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine";
                spider.IconKey = spider.PortraitPath;
            }

            addUnit(new SquadUnitDef
            {
                Id = ExpWorkerDrone, NamePt = "Drone Coletor Orbital", DescriptionPt = "Coletor aéreo ágil: ignora obstáculos e extrai cristais e metais rapidamente.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Worker, Branch = SquadTroopBranch.Worker, Hotkey = "D",
                MaxHp = 210, Armor = 1, ArmorType = SquadArmorType.Light, Damage = 6, AttackRange = 1.6f, AttackCooldown = 1.3f,
                MoveSpeed = 5.2f, SightRange = 10f, Radius = 0.5f, Supply = 1, CostMinerals = 65, CostMetals = 15, TrainSeconds = 13f,
                RequiredStructureLevel = 2, IsFlying = true, FlightAltitude = 2.6f,
                ModelPath = "Models/SquadBattle/Units/exp_coletor_drone",
                FallbackModelPath = "Models/Props/collector_concept_02_hover_drone",
                ModelHeight = 1.2f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine", PortraitPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                XpValue = 18, BountyMinerals = 6
            });

            addUnit(new SquadUnitDef
            {
                Id = ExpWorkerGolem, NamePt = "Golem Coletor de Koor", DescriptionPt = "Coletor pesado resistente: carrega +50% carga por viagem e suporta fogo inimigo.",
                Faction = SquadFaction.Expedition, Role = SquadUnitRole.Worker, Branch = SquadTroopBranch.Worker, Hotkey = "G",
                MaxHp = 380, Armor = 3, ArmorType = SquadArmorType.Heavy, Damage = 10, AttackRange = 1.5f, AttackCooldown = 1.4f,
                MoveSpeed = 3.9f, SightRange = 9f, Radius = 0.62f, Supply = 1, CostMinerals = 80, CostMetals = 25, TrainSeconds = 15f,
                RequiredStructureLevel = 3,
                ModelPath = "Models/SquadBattle/Units/exp_coletor_golem",
                FallbackModelPath = "Models/Props/collector_concept_03_indigenous_golem",
                ModelHeight = 1.55f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine", PortraitPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                XpValue = 22, BountyMinerals = 8
            });

            addUnit(new SquadUnitDef
            {
                Id = VoidWorkerGolem, NamePt = "Golem Coletor do Vazio", DescriptionPt = "Coletor pesado Arconde: carrega +50% carga por viagem e suporta fogo inimigo.",
                Faction = SquadFaction.Void, Role = SquadUnitRole.Worker, Branch = SquadTroopBranch.Worker, Hotkey = "G",
                MaxHp = 380, Armor = 3, ArmorType = SquadArmorType.Heavy, Damage = 10, AttackRange = 1.5f, AttackCooldown = 1.4f,
                MoveSpeed = 3.9f, SightRange = 9f, Radius = 0.62f, Supply = 1, CostMinerals = 80, CostMetals = 25, TrainSeconds = 15f,
                RequiredStructureLevel = 3, Tags = SquadUnitTags.Mechanical | SquadUnitTags.ArmoredTag,
                ModelPath = "Models/ArchonBase/Units/archon_harvester_golem",
                FallbackModelPath = "Models/Props/collector_concept_03_indigenous_golem",
                ModelHeight = 1.65f,
                IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_extractor", PortraitPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_extractor",
                XpValue = 22, BountyMinerals = 8
            });
        }

        private static void RegisterAll22ArcanaClasses(Action<SquadUnitDef> addUnit)
        {
            void AddCls(string classId, string namePt, string desc, int tier, SquadUnitRole role, int hp, int mp, int armor, SquadArmorType armorType,
                int dmg, SquadAttackType atkType, float range, float cd, float speed, int minCost, int metCost, int supply, string fbxFile,
                SquadAbilityDef ab1, SquadAbilityDef ab2, float splash = 0f, int healPower = 0, string hotkey = "", int orgCost = 0, float sightRange = 12f)
            {
                var def = new SquadUnitDef
                {
                    Id = "anu_cls_" + classId,
                    NamePt = namePt,
                    DescriptionPt = desc,
                    Faction = SquadFaction.Expedition,
                    Role = role,
                    Branch = SquadTroopBranch.GroundClass,
                    Hotkey = hotkey,
                    MaxHp = hp,
                    MaxMana = mp,
                    HpRegen = 0.5f + tier * 0.15f,
                    ManaRegen = 3.2f,
                    Armor = armor,
                    ArmorType = armorType,
                    Damage = dmg,
                    DamageSpread = 2 + tier,
                    AttackType = atkType,
                    AttackRange = range,
                    AttackCooldown = cd,
                    SplashRadius = splash,
                    MoveSpeed = speed,
                    SightRange = sightRange,
                    Radius = 0.58f,
                    Supply = supply,
                    CostMinerals = minCost,
                    CostMetals = metCost,
                    CostOrganic = orgCost,
                    TrainSeconds = 14f + tier * 4f,
                    RequiredStructureLevel = tier,
                    ModelPath = "Models/Characters/Classes/" + fbxFile,
                    ModelHeight = 1.85f,
                    IconKey = "Textures/UI/Professions/Cards/card_" + classId,
                    PortraitPath = "Textures/UI/Professions/Cards/card_" + classId,
                    SourceClassOrSpeciesId = classId,
                    Level = tier,
                    XpValue = 25 + tier * 15,
                    BountyMinerals = 10 + tier * 6,
                    HealPower = healPower,
                    HealCooldown = 2.6f,
                    HealManaCost = 10,
                    UnitAbilities = new[] { ab1, ab2 }
                };
                addUnit(def);
                _anuGroundClasses.Add(def);
            }

            // -- 22 CLASSES ARCANAS OFICIAIS DO GAME (T1 a T5, 100% dos FBX e skills reais) --
            AddCls("sucateiro", "Sucateiro", "T1 · Ordem · Sobrevivente versátil de linha inicial.", 1, SquadUnitRole.Melee,
                290, 80, 2, SquadArmorType.Medium, 11, SquadAttackType.Normal, 1.7f, 1.35f, 4.5f, 95, 0, 1, "Class_00_Sucateiro",
                Ab("suc_rush", "Investida Cinética", SquadAbilityKind.Damage, 38, 7f, 4.5f),
                Ab("suc_shrapnel", "Disparo de Estilhaço", SquadAbilityKind.AreaDamage, 30, 10f, 6.5f, 2.4f), hotkey: "S", orgCost: 15);

            AddCls("bio_alquimista", "Bio-Alquimista", "T1 · Equilíbrio · Suporte químico com curas e ácido.", 1, SquadUnitRole.Caster,
                290, 140, 1, SquadArmorType.Light, 11, SquadAttackType.Magic, 7.0f, 1.55f, 4.3f, 95, 15, 1, "Class_01_BioAlquimista",
                Ab("alq_nanosoro", "Cápsula de Nano-Soro", SquadAbilityKind.Heal, 55, 8f, 7f, 4.5f),
                Ab("alq_acid_flask", "Ampola Corrosiva", SquadAbilityKind.AreaDamage, 36, 9f, 7.5f, 2.6f), healPower: 22, hotkey: "B", orgCost: 15);

            AddCls("luminar", "Luminar", "T2 · Ordem · Curandeira estelar e feixe solar.", 2, SquadUnitRole.Caster,
                340, 190, 1, SquadArmorType.Unarmored, 14, SquadAttackType.Magic, 7.5f, 1.6f, 4.3f, 130, 40, 2, "Class_02_Luminar",
                Ab("lum_restore", "Luz Restauradora", SquadAbilityKind.Heal, 80, 7.5f, 8f, 5.5f),
                Ab("lum_holy", "Feixe Solar — Holy", SquadAbilityKind.AreaDamage, 62, 12f, 8.5f, 3.0f), healPower: 32, hotkey: "L", orgCost: 20);

            AddCls("terraformador", "Terraformador", "T2 · Equilíbrio · Mestre dos biomas com controle em área.", 2, SquadUnitRole.Caster,
                390, 160, 2, SquadArmorType.Medium, 16, SquadAttackType.Magic, 7.5f, 1.55f, 4.2f, 140, 45, 2, "Class_03_Terraformador",
                Ab("ter_tectonic", "Fratura Tectônica", SquadAbilityKind.AreaDamage, 56, 9f, 7.5f, 3.2f),
                Ab("ter_cryo_bloom", "Cristalização Glacial", SquadAbilityKind.Stun, 40, 11f, 7f, 0f, 30, 2.0f), hotkey: "T", orgCost: 20);

            AddCls("vanguarda", "Vanguarda", "T2 · Ordem · Tanque solar blindado de linha de frente.", 2, SquadUnitRole.Melee,
                560, 100, 4, SquadArmorType.Heavy, 18, SquadAttackType.Normal, 1.7f, 1.3f, 4.3f, 125, 25, 2, "Class_04_Vanguarda",
                Ab("van_bastion_taunt", "Chamado do Bastião", SquadAbilityKind.Rally, 0, 12f, 0f, 6.5f, 20, 6f),
                Ab("van_titan_slam", "Esmagamento Titânico", SquadAbilityKind.AreaDamage, 58, 10f, 3.5f, 3.0f), hotkey: "G", orgCost: 25);

            AddCls("emissario", "Emissário", "T2 · Ordem · Estrategista vocal que inspira aliados e atordoa.", 2, SquadUnitRole.Caster,
                360, 160, 2, SquadArmorType.Light, 15, SquadAttackType.Magic, 7.5f, 1.5f, 4.4f, 130, 35, 2, "Class_05_Emissario",
                Ab("emi_inspire", "Frequência de Coragem", SquadAbilityKind.Rally, 0, 11f, 0f, 7.5f, 25, 7f),
                Ab("emi_alpha_sleep", "Onda Alfa — Hibernação", SquadAbilityKind.Stun, 32, 12f, 7.5f, 0f, 30, 2.2f), hotkey: "E", orgCost: 20);

            AddCls("sintetizador", "Sintetizador", "T2 · Equilíbrio · Maestro harmônico de cura e velocidade.", 2, SquadUnitRole.Caster,
                350, 180, 1, SquadArmorType.Light, 14, SquadAttackType.Magic, 7.5f, 1.5f, 4.4f, 135, 45, 2, "Class_06_Sintetizador",
                Ab("sin_vital_pulse", "Pulso Vital Harmônico", SquadAbilityKind.Heal, 70, 8f, 8f, 6f),
                Ab("sin_cosmic_symphony", "Sinfonia Cósmica", SquadAbilityKind.Rally, 0, 13f, 0f, 8f, 30, 7.5f), healPower: 26, hotkey: "Z", orgCost: 20);

            AddCls("cibermonge", "Cibermonge", "T2 · Ordem · Lutador cinético de combos rápidos e choque.", 2, SquadUnitRole.Melee,
                480, 120, 3, SquadArmorType.Medium, 22, SquadAttackType.Normal, 1.6f, 1.05f, 4.9f, 130, 30, 2, "Class_08_Cibermonge",
                Ab("mon_shock", "Onda de Choque", SquadAbilityKind.Stun, 54, 8.5f, 4.5f, 2.8f, 25, 1.6f),
                Ab("mon_chakra", "Fluxo Interno — Chakra", SquadAbilityKind.Heal, 65, 11f, 0f, 3.5f), hotkey: "C", orgCost: 25);

            AddCls("psionico", "Psiônico", "T2 · Equilíbrio · Controlador mental com paralisia e dreno.", 2, SquadUnitRole.Caster,
                340, 180, 1, SquadArmorType.Light, 17, SquadAttackType.Magic, 8.0f, 1.5f, 4.4f, 135, 45, 2, "Class_09_Psionico",
                Ab("psi_drain", "Sifão Vital & de Éter", SquadAbilityKind.Damage, 58, 7.5f, 8f),
                Ab("psi_petrify", "Cristalização", SquadAbilityKind.Stun, 45, 12f, 7.5f, 0f, 35, 2.5f), hotkey: "P", orgCost: 20);

            AddCls("saqueador", "Saqueador", "T2 · Caos · Infiltrador ágil furtivo com golpe de fase e controle.", 2, SquadUnitRole.Melee,
                350, 110, 2, SquadArmorType.Light, 19, SquadAttackType.Pierce, 1.7f, 1.15f, 5.2f, 135, 35, 2, "Class_12_Saqueador",
                Ab("saq_backstab", "Corte nas Costas", SquadAbilityKind.BlinkStrike, 68, 7f, 5.5f),
                Ab("saq_phantom_heist", "Roubo Quântico", SquadAbilityKind.Stun, 44, 11f, 4.5f, 0f, 25, 1.8f), hotkey: "Q", orgCost: 20);
            _anuGroundClasses[_anuGroundClasses.Count - 1].StartsCloaked = true;

            AddCls("atirador_fotons", "Atirador de Fótons", "T2 · Caos · Atirador de precisão anti-aéreo de longo alcance.", 2, SquadUnitRole.Ranged,
                340, 110, 1, SquadArmorType.Medium, 22, SquadAttackType.Pierce, 9.0f, 1.35f, 4.5f, 130, 30, 2, "Class_16_AtiradorFotons",
                Ab("ati_headshot_aim", "Mira Craniana", SquadAbilityKind.Damage, 76, 8.5f, 10f),
                Ab("ati_photon_rain", "Chuva de Fótons Orbitais", SquadAbilityKind.AreaDamage, 54, 12f, 9.5f, 3.2f), hotkey: "U", orgCost: 20);

            AddCls("lancador_orbital", "Lançador Orbital", "T3 · Ordem · Artilharia de cerco devastadora contra torres e bases (apenas solo).", 3, SquadUnitRole.Siege,
                490, 140, 3, SquadArmorType.Heavy, 52, SquadAttackType.Siege, 12.5f, 2.8f, 3.8f, 195, 85, 3, "Class_07_LancadorOrbital",
                Ab("lan_orbital_drop", "Salto Orbital", SquadAbilityKind.AreaDamage, 95, 11f, 11f, 3.6f),
                Ab("lan_meteor_lance", "Lança do Cometa", SquadAbilityKind.Damage, 115, 13f, 12.5f), splash: 2.6f, hotkey: "O", orgCost: 0, sightRange: 13.5f);
            _anuGroundClasses[_anuGroundClasses.Count - 1].CanTargetAir = false;

            AddCls("cronomante_estelar", "Cronomante Estelar", "T3 · Equilíbrio · Arquiteto do tempo com meteoros e aceleração.", 3, SquadUnitRole.Caster,
                420, 220, 2, SquadArmorType.Light, 24, SquadAttackType.Magic, 8.5f, 1.45f, 4.5f, 185, 80, 3, "Class_10_CronomanteEstelar",
                Ab("cro_haste", "Aceleração Temporal", SquadAbilityKind.Rally, 0, 11f, 0f, 8f, 25, 7f),
                Ab("cro_meteor", "Chuva de Meteoros", SquadAbilityKind.AreaDamage, 96, 13f, 9.5f, 3.8f), hotkey: "M", orgCost: 30);

            AddCls("ronin_cristal", "Ronin de Cristal", "T3 · Ordem · Espadachim cristalino de altíssimo DPS.", 3, SquadUnitRole.Elite,
                760, 140, 5, SquadArmorType.Heavy, 36, SquadAttackType.Normal, 2.0f, 1.15f, 4.9f, 210, 95, 3, "Class_11_RoninCristal",
                Ab("ron_ashura", "Corte Ashura", SquadAbilityKind.Damage, 92, 7.5f, 4f),
                Ab("ron_masamune", "Ascensão Masamune", SquadAbilityKind.AreaDamage, 88, 12f, 5f, 3.5f), hotkey: "N", orgCost: 35);

            AddCls("arcanista_plasma", "Arcanista de Plasma", "T3 · Caos · Destruidor elemental de explosões em área.", 3, SquadUnitRole.Siege,
                410, 230, 2, SquadArmorType.Unarmored, 34, SquadAttackType.Magic, 9.5f, 1.75f, 4.2f, 190, 90, 3, "Class_15_ArcanistaPlasma",
                Ab("arc_fire", "Explosão de Plasma Solar", SquadAbilityKind.AreaDamage, 86, 8.5f, 9.5f, 3.4f),
                Ab("arc_flare", "Fulgor Estelar — Flare", SquadAbilityKind.AreaDamage, 118, 14f, 10f, 4.0f), splash: 1.8f, hotkey: "I", orgCost: 30);

            AddCls("tecela_neon", "Tecelã de Néon", "T3 · Caos · Dançarina da entropia com sifão e suporte.", 3, SquadUnitRole.Caster,
                430, 210, 2, SquadArmorType.Light, 23, SquadAttackType.Magic, 8.0f, 1.4f, 4.8f, 175, 75, 3, "Class_17_TecelaNeon",
                Ab("tec_siphon_dance", "Dança do Sifão", SquadAbilityKind.Heal, 85, 9f, 7f, 6f),
                Ab("tec_entropy_dance", "Dança da Entropia", SquadAbilityKind.AreaDamage, 76, 11f, 8f, 3.4f), healPower: 34, hotkey: "W", orgCost: 30);

            AddCls("espectro_fase", "Espectro de Fase", "T3 · Caos · Assassino lunar de rajadas e lâminas quânticas.", 3, SquadUnitRole.Ranged,
                450, 150, 2, SquadArmorType.Light, 31, SquadAttackType.Pierce, 8.0f, 1.15f, 5.2f, 185, 80, 3, "Class_18_EspectroFase",
                Ab("esp_venom_blade", "Lâmina Neurotóxica", SquadAbilityKind.Damage, 86, 7.5f, 7.5f),
                Ab("esp_phase_barrage", "Tempestade de Lâminas", SquadAbilityKind.AreaDamage, 82, 11.5f, 8f, 3.2f), hotkey: "J", orgCost: 30);

            AddCls("oraculo_quantico", "Oráculo Quântico", "T4 · Equilíbrio · Senhor do rollback, estase e colapso temporal.", 4, SquadUnitRole.Caster,
                560, 260, 3, SquadArmorType.Medium, 34, SquadAttackType.Magic, 9.0f, 1.4f, 4.6f, 250, 125, 4, "Class_14_OraculoQuantico",
                Ab("ora_stasis_prison", "Prisão de Estase Absoluta", SquadAbilityKind.Stun, 80, 10f, 9f, 0f, 35, 2.8f),
                Ab("ora_temporal_collapse", "Colapso da Ampulheta", SquadAbilityKind.AreaDamage, 130, 14f, 9.5f, 4.2f), hotkey: "D", orgCost: 45);

            AddCls("invocador_cosmico", "Invocador Cósmico", "T4 · Caos · Arauto das constelações que conjura Titã Solar e Bahamut.", 4, SquadUnitRole.Siege,
                540, 280, 3, SquadArmorType.Unarmored, 38, SquadAttackType.Chaos, 10.0f, 1.85f, 4.3f, 265, 140, 4, "Class_19_InvocadorCosmico",
                new SquadAbilityDef
                {
                    SkillId = "inv_titan_solar", NamePt = "Invocar: Titã Solar", IconKey = "inv_titan_solar",
                    Kind = SquadAbilityKind.Summon, Power = 0, Cooldown = 24f, Range = 6.0f, Radius = 0f, ManaCost = 45,
                    Duration = 20f, DurationSeconds = 20f, SummonUnitId = "sum_titan_solar", SummonCount = 1,
                    AutocastEnabled = true, AutocastPriority = 2, RequiredHeroLevel = 1
                },
                new SquadAbilityDef
                {
                    SkillId = "inv_bahamut", NamePt = "Invocar: Dragão de Nébulas — Bahamut", IconKey = "inv_bahamut",
                    Kind = SquadAbilityKind.Summon, Power = 0, Cooldown = 30f, Range = 7.0f, Radius = 0f, ManaCost = 60,
                    Duration = 22f, DurationSeconds = 22f, SummonUnitId = "sum_bahamut_drake", SummonCount = 1,
                    AutocastEnabled = true, AutocastPriority = 2, RequiredHeroLevel = 1
                }, splash: 2.2f, hotkey: "X", orgCost: 50);

            AddCls("holografico", "Holográfico", "T4 · Equilíbrio · Espelho quântico com feixes refratados e clones.", 4, SquadUnitRole.Elite,
                680, 220, 4, SquadArmorType.Medium, 40, SquadAttackType.Magic, 7.5f, 1.25f, 4.9f, 245, 120, 4, "Class_20_Holografico",
                Ab("hol_prism_beam", "Feixe Refratado", SquadAbilityKind.Damage, 115, 8f, 8.5f),
                Ab("hol_singularity_clone", "Sobreposição Quântica", SquadAbilityKind.AreaDamage, 118, 13f, 8.5f, 3.8f), hotkey: "H", orgCost: 45);

            AddCls("cavaleiro_vazio", "Cavaleiro do Vazio", "T5 · Caos · Ceifador abissal de dano Chaos e colapso gravitacional.", 5, SquadUnitRole.Elite,
                980, 200, 6, SquadArmorType.Heavy, 52, SquadAttackType.Chaos, 2.2f, 1.2f, 4.8f, 310, 165, 4, "Class_13_CavaleiroVazio",
                Ab("cav_abis", "Corte Abissal", SquadAbilityKind.Damage, 145, 7.5f, 4.5f),
                Ab("cav_colap", "Colapso Gravitacional", SquadAbilityKind.AreaDamage, 155, 13f, 6.5f, 4.2f), hotkey: "Y", orgCost: 60);

            AddCls("nucleo_primordial", "Núcleo Primordial", "T5 · Ordem · Soberano Primordial de ANU — Genesis em área.", 5, SquadUnitRole.Elite,
                1050, 280, 6, SquadArmorType.Hero, 54, SquadAttackType.Chaos, 7.5f, 1.35f, 4.7f, 340, 185, 5, "Class_21_NucleoPrimordial",
                Ab("nuc_stellar_pulse", "Pulso Primordial", SquadAbilityKind.Heal, 130, 10f, 8f, 7f),
                Ab("nuc_big_bang", "Plenitude Cósmica — Genesis", SquadAbilityKind.AreaDamage, 185, 15f, 9.5f, 4.8f), splash: 2.0f, healPower: 42, hotkey: "N", orgCost: 65);
        }

        private static void RegisterAllUniqueHeroClasses(Action<SquadUnitDef> addUnit)
        {
            void AddUnique(string heroKey, string namePt, string titlePt, int reqLv, SquadUnitRole role, int hp, int mp, int armor, int dmg,
                SquadAttackType atkType, float range, float speed, int minCost, int metCost, string modelPath, string portraitPath,
                SquadAbilityDef ab1, SquadAbilityDef ab2, float splash = 0f, int healPower = 0, string hotkey = "", int orgCost = 0)
            {
                var def = new SquadUnitDef
                {
                    Id = "anu_uniq_" + heroKey,
                    NamePt = namePt,
                    DescriptionPt = $"CLASSE ÚNICA · {titlePt}",
                    Faction = SquadFaction.Expedition,
                    Role = role,
                    Branch = SquadTroopBranch.GroundClass,
                    Hotkey = hotkey,
                    IsUniqueHeroClass = true,
                    MaxHp = hp,
                    MaxMana = mp,
                    HpRegen = 1.6f,
                    ManaRegen = 4.2f,
                    Armor = armor,
                    ArmorType = SquadArmorType.Hero,
                    Damage = dmg,
                    DamageSpread = 6,
                    AttackType = atkType,
                    AttackRange = range,
                    AttackCooldown = 1.15f,
                    SplashRadius = splash,
                    MoveSpeed = speed,
                    SightRange = 14f,
                    Radius = 0.68f,
                    Supply = 5,
                    CostMinerals = minCost,
                    CostMetals = metCost,
                    CostOrganic = orgCost,
                    TrainSeconds = 36f,
                    RequiredStructureLevel = reqLv,
                    ModelPath = modelPath,
                    ModelHeight = 2.05f,
                    IconKey = portraitPath,
                    PortraitPath = portraitPath,
                    SourceClassOrSpeciesId = heroKey,
                    Level = reqLv + 2,
                    XpValue = 120,
                    BountyMinerals = 50,
                    HealPower = healPower,
                    HealCooldown = 3.0f,
                    HealManaCost = 14,
                    UnitAbilities = new[] { ab1, ab2 }
                };
                addUnit(def);
                _anuUniqueClasses.Add(def);
            }

            AddUnique("kael", "Kael · Herdeiro de ANU", "Lâmina Soberana do 3º Olho", 4, SquadUnitRole.Elite, 1120, 220, 6, 56, SquadAttackType.Hero, 2.2f, 5.1f, 330, 170,
                "Models/Characters/Hero_Male_Base", "Textures/UI/Professions/Cards/card_hero_kael",
                Ab("anu_corte_soberano", "Corte Soberano", SquadAbilityKind.Damage, 150, 7f, 4.5f),
                Ab("anu_julgamento_anu", "Julgamento de ANU", SquadAbilityKind.AreaDamage, 175, 13f, 7f, 4.5f), hotkey: "K", orgCost: 65);

            AddUnique("aelira", "Aelira · Herdeira de ANU", "Espiral da Borboleta Cósmica", 4, SquadUnitRole.Elite, 1060, 250, 5, 54, SquadAttackType.Hero, 3.0f, 5.2f, 330, 170,
                "Models/Characters/Hero_Female_Base", "Textures/UI/Professions/Cards/card_hero_aelira",
                Ab("anu_lamina_astral", "Lâmina do Destino", SquadAbilityKind.Damage, 148, 7f, 6.5f),
                Ab("anu_espiral_borboleta", "Espiral da Borboleta", SquadAbilityKind.AreaDamage, 180, 14f, 8f, 4.6f), hotkey: "A", orgCost: 65);

            AddUnique("angelica_solis", "Aurelia Solis · Paladina Solar", "Lança Solar & Supernova Sagrada", 4, SquadUnitRole.Elite, 1280, 230, 7, 52, SquadAttackType.Hero, 2.6f, 4.9f, 350, 180,
                "Models/Characters/Legendaries/Legendary_01_AngelicaSolis", "Textures/UI/Professions/Cards/card_hero_angelica_solis",
                Ab("leg_pal_stasis", "Julgamento de Estase", SquadAbilityKind.Stun, 115, 9f, 6f, 0f, 30, 2.4f),
                Ab("leg_pal_nova", "Supernova Sagrada", SquadAbilityKind.AreaDamage, 180, 14f, 7.5f, 4.8f), healPower: 35, hotkey: "S", orgCost: 70);

            AddUnique("valerius_korr", "Valerius Korr · Grão-Arquiteto", "Arte Suprema da Lâmina", 5, SquadUnitRole.Elite, 1360, 240, 8, 66, SquadAttackType.Chaos, 2.4f, 5.0f, 380, 210,
                "Models/Characters/Legendaries/Legendary_02_ValeriusKorr", "Textures/UI/Professions/Cards/card_hero_valerius_korr",
                Ab("leg_orl_solar_cleave", "Corte Solar Supremo", SquadAbilityKind.AreaDamage, 170, 9f, 5.5f, 3.8f),
                Ab("leg_orl_trinity_blade", "Trindade da Lâmina", SquadAbilityKind.Damage, 210, 13f, 5.5f), hotkey: "V", orgCost: 80);

            AddUnique("dante_ferros", "Dante Ferros · Eng. Balístico", "Tiro Cirúrgico Anti-Aéreo", 4, SquadUnitRole.Ranged, 920, 210, 4, 62, SquadAttackType.Pierce, 11.5f, 4.8f, 340, 180,
                "Models/Characters/Legendaries/Legendary_03_DanteFerros", "Textures/UI/Professions/Cards/card_hero_dante_ferros",
                Ab("leg_mus_arm", "Disparo nos Atuadores", SquadAbilityKind.Stun, 105, 8.5f, 11.5f, 0f, 25, 2.2f),
                Ab("leg_mus_head", "Calibração Balística", SquadAbilityKind.Damage, 200, 12f, 12f), hotkey: "D", orgCost: 60);

            AddUnique("lucien_vey", "Lucien Vey · Inquisidor Psiônico", "Lâmina Neural & Sentença de Quartzo", 4, SquadUnitRole.Elite, 1100, 260, 5, 55, SquadAttackType.Magic, 4.5f, 5.0f, 345, 185,
                "Models/Characters/Legendaries/Legendary_04_LucienVey", "Textures/UI/Professions/Cards/card_hero_lucien_vey",
                Ab("leg_beo_shock", "Impacto de Choque", SquadAbilityKind.AreaDamage, 145, 9f, 6.5f, 3.6f),
                Ab("leg_beo_petrify_blade", "Sentença de Quartzo", SquadAbilityKind.Stun, 120, 11f, 6f, 0f, 30, 2.8f), hotkey: "U", orgCost: 65);

            AddUnique("nyra_astria", "Nyra Astria · Híbrida Dracônica", "Sopro Cósmico Elemental", 5, SquadUnitRole.Siege, 1240, 280, 6, 60, SquadAttackType.Chaos, 8.5f, 5.0f, 370, 200,
                "Models/Characters/Legendaries/Legendary_05_NyraAstria", "Textures/UI/Professions/Cards/card_hero_nyra_astria",
                Ab("leg_rei_solar_breath", "Sopro Solar Dracônico", SquadAbilityKind.AreaDamage, 165, 9f, 8.5f, 4.2f),
                Ab("leg_rei_holy", "Julgamento Estelar", SquadAbilityKind.AreaDamage, 195, 14f, 9.5f, 4.8f), splash: 2.2f, hotkey: "Y", orgCost: 80);

            AddUnique("rhea_voss", "Rhea Voss · Quebradora de Sistemas", "Corte Desmontador Anti-Torre", 4, SquadUnitRole.Siege, 1180, 210, 6, 68, SquadAttackType.Siege, 2.4f, 5.0f, 350, 185,
                "Models/Characters/Legendaries/Legendary_06_RheaVoss", "Textures/UI/Professions/Cards/card_hero_rhea_voss",
                Ab("leg_mel_break_armor", "Demolir Carapaça", SquadAbilityKind.Damage, 160, 7.5f, 4f),
                Ab("leg_mel_system_crash", "Colapso de Sistema", SquadAbilityKind.AreaDamage, 175, 12f, 5.5f, 4f), hotkey: "R", orgCost: 65);

            AddUnique("kieran_ashvale", "Kieran Ashvale · Mercenário Dim.", "Overdrive & Onicorte Omnislash", 5, SquadUnitRole.Elite, 1190, 230, 5, 68, SquadAttackType.Hero, 2.4f, 5.4f, 375, 205,
                "Models/Characters/Legendaries/Legendary_07_KieranAshvale", "Textures/UI/Professions/Cards/card_hero_kieran_ashvale",
                Ab("leg_cld_meteorain", "Chuva de Cometas", SquadAbilityKind.AreaDamage, 165, 10f, 7.5f, 4f),
                Ab("leg_cld_omnislash", "Onicorte — Omnislash", SquadAbilityKind.Damage, 235, 14f, 5f), hotkey: "I", orgCost: 75);

            AddUnique("selene_vaelor", "Selene Vaelor · Gêmea Celeste", "Tempestade Celeste & Ressonância", 5, SquadUnitRole.Caster, 1020, 300, 4, 58, SquadAttackType.Magic, 9.0f, 5.1f, 360, 195,
                "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor", "Textures/UI/Professions/Cards/card_hero_selene_vaelor",
                Ab("leg_gem_celeste", "Tempestade Celeste", SquadAbilityKind.AreaDamage, 165, 9.5f, 9f, 4.2f),
                Ab("leg_gem_asura", "Ressonância Asura", SquadAbilityKind.Heal, 145, 11f, 8f, 7.5f), healPower: 45, hotkey: "E", orgCost: 75);

            AddUnique("noxian_vaelor", "Noxian Vaelor · Gêmeo Abissal", "Vórtice Abissal & Convergência", 5, SquadUnitRole.Caster, 1040, 290, 4, 62, SquadAttackType.Chaos, 9.0f, 5.1f, 360, 195,
                "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor", "Textures/UI/Professions/Cards/card_hero_noxian_vaelor",
                Ab("leg_gem_abissal", "Vórtice Abissal", SquadAbilityKind.AreaDamage, 175, 9.5f, 9f, 4.2f),
                Ab("leg_gem_eclipse", "Convergência Yin-Yang", SquadAbilityKind.AreaDamage, 195, 14f, 9.5f, 4.6f), hotkey: "X", orgCost: 75);

            AddUnique("darian_locke", "Darian Locke · Corsário Estelar", "Rajada Orbital & Salva da Fragata", 4, SquadUnitRole.Ranged, 980, 210, 4, 60, SquadAttackType.Pierce, 10.5f, 5.1f, 345, 185,
                "Models/Characters/Legendaries/Legendary_09_DarianLocke", "Textures/UI/Professions/Cards/card_hero_darian_locke",
                Ab("leg_bal_barrage", "Rajada Orbital", SquadAbilityKind.AreaDamage, 150, 9f, 10.5f, 3.6f),
                Ab("leg_bal_star_salvo", "Salva da Fragata", SquadAbilityKind.AreaDamage, 185, 14f, 11f, 4.5f), hotkey: "C", orgCost: 60);

            AddUnique("arconte_eter", "Arconte do Éter · Mago Secreto", "Ciência Espiritual Cósmica", 5, SquadUnitRole.Caster, 1080, 340, 5, 66, SquadAttackType.Chaos, 10.0f, 4.8f, 390, 220,
                "Models/Characters/Classes/Class_21_NucleoPrimordial", "Textures/UI/Professions/Cards/card_hero_arconte_eter",
                Ab("eter_campo_gravidade", "Campo de Ressonância", SquadAbilityKind.Stun, 125, 10f, 9.5f, 0f, 35, 2.8f),
                Ab("eter_meteoro_dual", "Meteoro de Luz e Escuridão", SquadAbilityKind.AreaDamage, 225, 15f, 10.5f, 5.0f), splash: 2.2f, hotkey: "T", orgCost: 85);
        }

        private static void RegisterAnuMonsters(Action<SquadUnitDef> addUnit)
        {
            void AddMon(string speciesId, string namePt, string desc, int tier, SquadUnitRole role, int hp, int armor, int dmg,
                SquadAttackType atkType, float range, float speed, int minCost, int metCost, int supply, string modelPath, float height,
                SquadAbilityDef ab1, SquadAbilityDef ab2, bool flying = false, float splash = 0f, string hotkey = "", int orgCost = 0)
            {
                var def = new SquadUnitDef
                {
                    Id = "anu_mon_" + speciesId,
                    NamePt = namePt,
                    DescriptionPt = desc,
                    Faction = SquadFaction.Expedition,
                    Role = role,
                    Branch = SquadTroopBranch.Monster,
                    Hotkey = hotkey,
                    MaxHp = hp,
                    MaxMana = 140,
                    HpRegen = 0.9f + tier * 0.25f,
                    ManaRegen = 3.0f,
                    Armor = armor,
                    ArmorType = tier >= 4 ? SquadArmorType.Heavy : SquadArmorType.Medium,
                    Damage = dmg,
                    DamageSpread = 3 + tier,
                    AttackType = atkType,
                    AttackRange = range,
                    AttackCooldown = 1.45f,
                    SplashRadius = splash,
                    MoveSpeed = speed,
                    SightRange = 12f,
                    Radius = 0.65f + height * 0.1f,
                    Supply = supply,
                    CostMinerals = minCost,
                    CostMetals = metCost,
                    CostOrganic = orgCost,
                    TrainSeconds = 16f + tier * 5f,
                    RequiredStructureLevel = tier,
                    ModelPath = modelPath,
                    ModelHeight = height,
                    IconKey = "Textures/UI/PlanetaryConquest/Units/mon_" + speciesId,
                    PortraitPath = "Textures/UI/PlanetaryConquest/Units/mon_" + speciesId,
                    SourceClassOrSpeciesId = speciesId,
                    IsFlying = flying,
                    FlightAltitude = flying ? 5.2f : 0f,
                    Level = tier,
                    XpValue = 35 + tier * 18,
                    BountyMinerals = 14 + tier * 8,
                    UnitAbilities = new[] { ab1, ab2 }
                };
                addUnit(def);
                _anuMonsters.Add(def);
            }

            // Monstros mecânicos (mecha_* e monster_mechanical_dragon) permanecem com CostOrganic = 0.
            AddMon("mecha_raccoon_scrapper", "Guaxinim-Sucateiro ANU", "T1 · Monstro Ágil · Granada EMP e chute magnético.", 1, SquadUnitRole.Melee,
                380, 2, 16, SquadAttackType.Normal, 1.7f, 4.7f, 100, 15, 2, "Models/Monsters/monster_mecha_raccoon", 1.25f,
                Ab("mon_rac_kick", "Chute Magneto-Sucata", SquadAbilityKind.Damage, 44, 7.5f, 3.5f),
                Ab("mon_rac_emp", "Granada EMP de Sucata", SquadAbilityKind.Stun, 34, 11f, 6f, 0f, 25, 1.8f), hotkey: "R", orgCost: 0);

            AddMon("mecha_bee_sentinel", "Vespa-Drone Sentinela", "T1 · Enxame Aéreo · Ferrão de plasma anti-aéreo.", 1, SquadUnitRole.Ranged,
                310, 1, 18, SquadAttackType.Pierce, 7.5f, 5.2f, 110, 25, 2, "Models/Monsters/monster_mecha_bee", 1.3f,
                Ab("mon_bee_sting", "Ferrão de Plasma", SquadAbilityKind.Damage, 48, 7f, 7.5f),
                Ab("mon_bee_sonic", "Rajada Sônica", SquadAbilityKind.AreaDamage, 38, 10f, 7.5f, 2.5f), flying: true, hotkey: "A", orgCost: 0);

            AddMon("mecha_frog_marsh", "Anfíbio-Meca do Pântano", "T2 · Saltador Sísmico · Impacto em área nas rotas.", 2, SquadUnitRole.Melee,
                540, 3, 23, SquadAttackType.Normal, 2.0f, 4.5f, 145, 40, 2, "Models/Monsters/monster_mecha_frog", 1.45f,
                Ab("mon_frog_whip", "Chicote Hidráulico", SquadAbilityKind.Damage, 62, 7.5f, 5.5f),
                Ab("mon_frog_leap", "Salto Sísmico", SquadAbilityKind.AreaDamage, 56, 11f, 6f, 3.0f), hotkey: "S", orgCost: 0);

            AddMon("mecha_flamingo_prism", "Flamingo-Prisma Vítreo", "T2 · Artilharia Prismática · Raio solar perfurante.", 2, SquadUnitRole.Ranged,
                420, 2, 26, SquadAttackType.Magic, 9.0f, 4.6f, 155, 55, 2, "Models/Monsters/monster_mecha_flamingo", 1.9f,
                Ab("mon_flam_ray", "Raio Prisma Solar", SquadAbilityKind.Damage, 76, 8f, 9.5f),
                Ab("mon_flam_lance", "Lança Fotônica Cegante", SquadAbilityKind.Stun, 55, 12f, 9f, 0f, 30, 2.0f), hotkey: "F", orgCost: 0);

            AddMon("shroom_warden_alpha", "Guardião Micélio Alfa", "T3 · Tanque Regenerador · Nova de Esporos & Cura.", 3, SquadUnitRole.Elite,
                880, 5, 34, SquadAttackType.Normal, 2.2f, 4.1f, 220, 95, 3, "Models/Monsters/monster_shroom_warden", 2.3f,
                Ab("mon_shr_regen", "Regeneração da Floresta", SquadAbilityKind.Heal, 110, 9.5f, 6f, 6f),
                Ab("mon_shr_nova", "Nova de Esporos Alfa", SquadAbilityKind.AreaDamage, 92, 12f, 5f, 3.8f), hotkey: "M", orgCost: 40);

            AddMon("vyr_carnivore_bloom", "Planta Carnívora de Vyr", "T3 · Suporte Corrosivo · Chuva Ácida & Polinização.", 3, SquadUnitRole.Caster,
                690, 3, 30, SquadAttackType.Magic, 8.0f, 3.9f, 210, 90, 3, "Models/Monsters/monster_carnivore_plant", 2.1f,
                Ab("mon_vyr_acid", "Chuva de Néctar Ácido", SquadAbilityKind.AreaDamage, 88, 9f, 8.5f, 3.4f),
                Ab("mon_vyr_pollen", "Polinização Curativa", SquadAbilityKind.Heal, 105, 10f, 7f, 6.5f), hotkey: "P", orgCost: 35);

            AddMon("vyr_crystal_wyvern", "Serpe-Cristal de Vyr", "T4 · Dragão Aéreo · Sopro de Cristal Venenoso.", 4, SquadUnitRole.Elite,
                1040, 5, 44, SquadAttackType.Pierce, 8.0f, 5.4f, 290, 145, 4, "Models/Monsters/monster_crystal_wyvern", 2.8f,
                Ab("mon_wyv_dive", "Rasante Esmeralda", SquadAbilityKind.AreaDamage, 118, 9f, 8.5f, 3.4f),
                Ab("mon_wyv_breath", "Sopro de Cristal Venenoso", SquadAbilityKind.AreaDamage, 138, 13f, 8.5f, 4.0f), flying: true, splash: 1.8f, hotkey: "W", orgCost: 55);

            AddMon("monster_mechanical_dragon", "Hidra Mecânica de ANU", "T5 · Colosso de Cerco · Sopro Termobárico Quádruplo.", 5, SquadUnitRole.Siege,
                1950, 7, 68, SquadAttackType.Chaos, 6.0f, 4.2f, 420, 240, 6, "Models/Monsters/monster_mechanical_dragon", 4.4f,
                Ab("mon_drg_breath", "Sopro Termobárico Quádruplo", SquadAbilityKind.AreaDamage, 195, 11f, 8.5f, 4.6f),
                Ab("mon_drg_melt", "Protocolo Sobrecarga", SquadAbilityKind.Rally, 0, 15f, 0f, 8f, 35, 8f), splash: 3.0f, hotkey: "H", orgCost: 0);

            AddMon("anu_fractured_titan", "Titã Fraturado de ANU", "T5 · Titã Soberano · Julgamento Supernova de ANU.", 5, SquadUnitRole.Elite,
                2150, 9, 64, SquadAttackType.Siege, 2.8f, 4.0f, 430, 245, 6, "Models/Monsters/monster_anu_titan", 4.2f,
                Ab("mon_tit_aegis", "Égide Primordial", SquadAbilityKind.Rally, 0, 12f, 0f, 7.5f, 30, 7f),
                Ab("mon_tit_nova", "Julgamento Supernova", SquadAbilityKind.AreaDamage, 210, 14f, 7f, 4.8f), splash: 2.4f, hotkey: "T", orgCost: 75);
        }

        private static void RegisterAnuShips(Action<SquadUnitDef> addUnit)
        {
            void AddShip(string shipId, string namePt, string desc, int tier, SquadUnitRole role, int hp, int armor, int dmg,
                SquadAttackType atkType, float range, float speed, int minCost, int metCost, int supply, string modelPath, float height,
                SquadAbilityDef ab1, SquadAbilityDef ab2, float splash = 0f, int healPower = 0, string hotkey = "")
            {
                var def = new SquadUnitDef
                {
                    Id = "anu_ship_" + shipId,
                    NamePt = namePt,
                    DescriptionPt = desc,
                    Faction = SquadFaction.Expedition,
                    Role = role,
                    Branch = SquadTroopBranch.AirShip,
                    Hotkey = hotkey,
                    IsFlying = true,
                    FlightAltitude = 6.2f + tier * 0.45f,
                    CanTargetAir = true,
                    MaxHp = hp,
                    MaxMana = 160,
                    HpRegen = 1.0f + tier * 0.35f,
                    ManaRegen = 3.6f,
                    Armor = armor,
                    ArmorType = tier >= 4 ? SquadArmorType.Fortified : SquadArmorType.Light,
                    Damage = dmg,
                    DamageSpread = 4 + tier,
                    AttackType = atkType,
                    AttackRange = range,
                    AttackCooldown = 1.35f,
                    SplashRadius = splash,
                    MoveSpeed = speed,
                    SightRange = 15f,
                    Radius = 0.85f + tier * 0.14f,
                    Supply = supply,
                    CostMinerals = minCost,
                    CostMetals = metCost,
                    TrainSeconds = 18f + tier * 5f,
                    RequiredStructureLevel = tier,
                    ModelPath = modelPath,
                    ModelHeight = height,
                    IconKey = "Textures/UI/Ships/" + shipId,
                    PortraitPath = "Textures/UI/Ships/" + shipId,
                    SourceClassOrSpeciesId = shipId,
                    Level = tier,
                    XpValue = 45 + tier * 20,
                    BountyMinerals = 18 + tier * 10,
                    HealPower = healPower,
                    HealCooldown = 3.0f,
                    HealManaCost = 12,
                    UnitAbilities = new[] { ab1, ab2 }
                };
                addUnit(def);
                _anuShips.Add(def);
            }

            AddShip("ship_falcon_light", "Falcon · Caça Leve", "T1 · Nave Aérea · Patrulha rápida anti-tropa e anti-ar.", 1, SquadUnitRole.Ranged,
                320, 2, 20, SquadAttackType.Pierce, 8.5f, 6.8f, 115, 45, 2, "Models/Hangar/Props/hangar_starfighter_light", 1.6f,
                Ab("cl_fl_burst", "Canhões Gêmeos Falcão", SquadAbilityKind.Damage, 58, 7.5f, 9f),
                Ab("cl_fl_dash", "Propulsão Evasiva", SquadAbilityKind.Rally, 0, 11f, 0f, 4f, 20, 5f), hotkey: "F");

            AddShip("ship_vyper_t1", "Águia Solar · Patrulha", "T1 · Nave Aérea · Caçador veloz de naves e coletores.", 1, SquadUnitRole.Ranged,
                360, 2, 24, SquadAttackType.Pierce, 9.0f, 7.2f, 130, 55, 2, "Models/Ships/Armada/ship_anu_solar_interceptor", 1.7f,
                Ab("cl_v1_burst", "Rajada Solar Rápida", SquadAbilityKind.Damage, 68, 7.5f, 9.5f),
                Ab("cl_v1_blink", "Manobra Fásica", SquadAbilityKind.Rally, 0, 12f, 0f, 4f, 20, 5f), hotkey: "V");

            AddShip("ship_anu_solar_interceptor", "Águia Solar ANU", "T2 · Interceptador Solar · Alta velocidade e rajada solar.", 2, SquadUnitRole.Ranged,
                480, 3, 30, SquadAttackType.Pierce, 9.5f, 7.4f, 165, 80, 3, "Models/Ships/Armada/ship_anu_solar_interceptor", 2.0f,
                Ab("anu_si_burst", "Rajada Solar Gêmea", SquadAbilityKind.Damage, 88, 7.5f, 10f),
                Ab("anu_si_overdrive", "Pós-Queima Solar", SquadAbilityKind.Rally, 0, 12f, 0f, 6f, 25, 6f), hotkey: "I");

            AddShip("ship_anu_astrolabe_frigate", "Astrolábio Aegis", "T2 · Fragata de Suporte · Pulso Nanite cura aliados sob ela.", 2, SquadUnitRole.Caster,
                620, 4, 24, SquadAttackType.Magic, 9.5f, 5.8f, 185, 95, 3, "Models/Ships/Armada/ship_anu_astrolabe_frigate", 2.4f,
                Ab("anu_af_nanite", "Pulso Nanite de Frota", SquadAbilityKind.Heal, 115, 8.5f, 9f, 7.5f),
                Ab("anu_af_stasis", "Lente de Estase", SquadAbilityKind.Stun, 64, 11f, 9.5f, 0f, 30, 2.2f), healPower: 38, hotkey: "A");

            AddShip("ship_titan_mk2", "Tempestade Aegis · Bombardeiro", "T3 · Assalto Aéreo · Torpedos pesados contra torres.", 3, SquadUnitRole.Siege,
                840, 5, 52, SquadAttackType.Siege, 10.5f, 5.0f, 235, 130, 4, "Models/Ships/Armada/ship_anu_missile_cruiser", 2.7f,
                Ab("cl_t2_torp", "Chuva de Torpedos Mk.II", SquadAbilityKind.AreaDamage, 135, 10f, 10.5f, 3.8f),
                Ab("cl_t2_nanite", "Nanites de Casco", SquadAbilityKind.Heal, 120, 12f, 0f, 5f), splash: 2.5f, hotkey: "T");

            AddShip("ship_anu_railgun_destroyer", "Lança-Trilho Hélios", "T3 · Destróier Sniper · Disparo Railgun perfurante.", 3, SquadUnitRole.Ranged,
                700, 4, 50, SquadAttackType.Pierce, 13.5f, 5.4f, 260, 155, 4, "Models/Ships/Armada/ship_anu_railgun_destroyer", 2.8f,
                Ab("anu_rg_lance", "Disparo Trilho Supernova", SquadAbilityKind.Damage, 160, 10.5f, 14f),
                Ab("anu_rg_overcharge", "Anéis de Sobrecarga", SquadAbilityKind.Rally, 0, 13f, 0f, 6f, 30, 6.5f), hotkey: "R");

            AddShip("ship_anu_missile_cruiser", "Tempestade de Órion", "T4 · Cruzador de Mísseis · Salva apocalíptica em área.", 4, SquadUnitRole.Siege,
                1180, 6, 58, SquadAttackType.Siege, 12.5f, 4.8f, 310, 185, 5, "Models/Ships/Armada/ship_anu_missile_cruiser", 3.3f,
                Ab("anu_mc_storm", "Salva Apocalíptica 18 Mísseis", SquadAbilityKind.AreaDamage, 185, 11f, 12.5f, 4.4f),
                Ab("anu_mc_breaker", "Torpedos Quebra-Casco", SquadAbilityKind.Damage, 190, 11f, 12f), splash: 2.8f, hotkey: "M");

            AddShip("ship_anu_ziggurat_battlecruiser", "Ziggurat de Núcleo", "T4 · Cruzador de Batalha · Lança do Núcleo e Anel Gravitacional.", 4, SquadUnitRole.Elite,
                1480, 7, 66, SquadAttackType.Chaos, 11.5f, 4.6f, 345, 210, 5, "Models/Ships/Armada/ship_anu_ziggurat_battlecruiser", 3.8f,
                Ab("anu_zg_spear", "Feixe Lança do Núcleo", SquadAbilityKind.Damage, 210, 9.5f, 12f),
                Ab("anu_zg_grav", "Anel Gravitacional Dourado", SquadAbilityKind.AreaDamage, 175, 13f, 11f, 4.5f), splash: 2.2f, hotkey: "Z");

            AddShip("ship_anu_ark_planetary", "Arca Planetária ANU", "T5 · Fortaleza Planetária Suprema · Canhão Solar & Cúpula da Gênese.", 5, SquadUnitRole.Siege,
                2600, 10, 88, SquadAttackType.Chaos, 13.5f, 3.8f, 520, 320, 7, "Models/Ships/Armada/ship_anu_ark_planetary", 5.2f,
                Ab("anu_ark_cannon", "Canhão Solar Primordial", SquadAbilityKind.AreaDamage, 260, 12f, 14f, 5.2f),
                Ab("anu_ark_resonance", "Ressonância Soberana da Frota", SquadAbilityKind.Rally, 0, 15f, 0f, 11f, 40, 9f), splash: 3.4f, healPower: 45, hotkey: "K");
        }

        private static void RegisterArchonMonsters(Action<SquadUnitDef> addUnit)
        {
            void AddArcMon(string speciesId, string namePt, string desc, int tier, SquadUnitRole role, int hp, int armor, int dmg,
                SquadAttackType atkType, float range, float speed, int minCost, int metCost, int supply, string modelPath, float height,
                SquadAbilityDef ab1, SquadAbilityDef ab2, bool flying = false, float splash = 0f, string hotkey = "", int orgCost = 0)
            {
                string portraitPath = speciesId == "khardun_lava_crab"
                    ? "Textures/UI/Bestiary/khardun_lava_crab"
                    : "Textures/UI/PlanetaryConquest/Units/mon_" + speciesId;
                var def = new SquadUnitDef
                {
                    Id = "arc_mon_" + speciesId,
                    NamePt = namePt,
                    DescriptionPt = desc,
                    Faction = SquadFaction.Void,
                    Role = role,
                    Branch = SquadTroopBranch.Monster,
                    Hotkey = hotkey,
                    MaxHp = hp,
                    MaxMana = 140,
                    HpRegen = 0.8f + tier * 0.25f,
                    ManaRegen = 3.0f,
                    Armor = armor,
                    ArmorType = tier >= 4 ? SquadArmorType.Heavy : SquadArmorType.Medium,
                    Damage = dmg,
                    DamageSpread = 3 + tier,
                    AttackType = atkType,
                    AttackRange = range,
                    AttackCooldown = 1.45f,
                    SplashRadius = splash,
                    MoveSpeed = speed,
                    SightRange = 12f,
                    Radius = 0.65f + height * 0.1f,
                    Supply = supply,
                    CostMinerals = minCost,
                    CostMetals = metCost,
                    CostOrganic = orgCost,
                    TrainSeconds = 16f + tier * 5f,
                    RequiredStructureLevel = tier,
                    ModelPath = modelPath,
                    ModelHeight = height,
                    IconKey = portraitPath,
                    PortraitPath = portraitPath,
                    SourceClassOrSpeciesId = speciesId,
                    IsFlying = flying,
                    FlightAltitude = flying ? 5.2f : 0f,
                    Level = tier,
                    XpValue = 35 + tier * 18,
                    BountyMinerals = 16 + tier * 9,
                    UnitAbilities = new[] { ab1, ab2 }
                };
                addUnit(def);
                _archonMonsters.Add(def);
            }

            AddArcMon("khardun_scout_weak", "Batedor da Horda Arconde", "T1 · Infantaria corrompida rápida.", 1, SquadUnitRole.Melee,
                330, 1, 15, SquadAttackType.Normal, 1.7f, 4.7f, 85, 0, 1, "Models/KharDun/khardun_scout_weak", 1.55f,
                Ab("mw_spear_prism_thrust", "Estocada Prismática", SquadAbilityKind.Damage, 38, 7.5f, 3.5f),
                Ab("mw_spear_crystal_burst", "Rajada de Cristais", SquadAbilityKind.AreaDamage, 32, 10f, 5.5f, 2.2f), hotkey: "B", orgCost: 15);

            AddArcMon("khardun_lava_crab", "Caranguejo de Lava Arconde", "T1 · Blindado vulcânico de pinças.", 1, SquadUnitRole.Melee,
                420, 3, 17, SquadAttackType.Normal, 1.8f, 4.2f, 105, 15, 2, "Models/KharDun/monster_devorador_crosta", 1.35f,
                Ab("crab_pincer_slam", "Pinça Vulcânica", SquadAbilityKind.Damage, 48, 8f, 3f),
                Ab("crab_shell_guard", "Carapaça de Magma", SquadAbilityKind.Rally, 0, 12f, 0f, 4f, 20, 5f), hotkey: "L", orgCost: 20);

            AddArcMon("khardun_scout_strong", "Batedor Pesado da Horda", "T2 · Lanceiro de choque Arconde.", 2, SquadUnitRole.Melee,
                520, 3, 24, SquadAttackType.Pierce, 2.1f, 4.5f, 135, 30, 2, "Models/KharDun/khardun_scout_strong", 1.85f,
                Ab("mw_spear_prism_thrust_heavy", "Estocada Prismática Pesada", SquadAbilityKind.Damage, 64, 7.5f, 4f),
                Ab("mw_spear_crystal_burst_heavy", "Rajada de Cristais Pesada", SquadAbilityKind.AreaDamage, 56, 10f, 6.5f, 2.8f), hotkey: "P", orgCost: 25);

            AddArcMon("ferrum_slag_hound", "Cão de Escória Arconde", "T2 · Predador flamejante de metal líquido.", 2, SquadUnitRole.Ranged,
                460, 2, 24, SquadAttackType.Magic, 7.5f, 5.0f, 145, 40, 2, "Models/Monsters/monster_slag_hound", 1.45f,
                Ab("mon_slag_spit", "Cuspe de Metal Líquido", SquadAbilityKind.Damage, 66, 7.5f, 8f),
                Ab("mon_slag_dash", "Arrancada Incandescente", SquadAbilityKind.AreaDamage, 58, 11f, 6f, 2.8f), hotkey: "R", orgCost: 25);

            AddArcMon("pyros_obsidian_hound", "Cérbero de Obsidiana", "T3 · Fera vulcânica de erupção em área.", 3, SquadUnitRole.Melee,
                740, 4, 34, SquadAttackType.Normal, 2.1f, 4.9f, 205, 80, 3, "Models/Monsters/monster_obsidian_hound", 1.85f,
                Ab("mon_obs_claws", "Garras de Basalto", SquadAbilityKind.Damage, 88, 7.5f, 4f),
                Ab("mon_obs_erupt", "Erupção de Obsidiana", SquadAbilityKind.AreaDamage, 92, 11.5f, 6f, 3.4f), hotkey: "O", orgCost: 35);

            AddArcMon("void_beetle", "Besouro do Vazio", "T3 · Tanque gravitacional de fenda estática.", 3, SquadUnitRole.Melee,
                840, 5, 32, SquadAttackType.Siege, 2.2f, 4.1f, 215, 85, 3, "Models/Monsters/monster_void_beetle", 2.0f,
                Ab("mon_vb_horn", "Chifre Gravitacional", SquadAbilityKind.Stun, 72, 10f, 4.5f, 0f, 30, 2.2f),
                Ab("mon_vb_rift", "Fenda Estática do Vazio", SquadAbilityKind.AreaDamage, 95, 12f, 6.5f, 3.6f), hotkey: "V", orgCost: 40);

            AddArcMon("dune_photon_scorpion", "Escorpião-Fóton Arconde", "T4 · Artilharia laser concentrada.", 4, SquadUnitRole.Ranged,
                780, 4, 46, SquadAttackType.Pierce, 10.0f, 4.6f, 260, 130, 4, "Models/Monsters/monster_photon_scorpion", 2.3f,
                Ab("mon_scorp_whip", "Chicote Fotônico", SquadAbilityKind.Damage, 118, 8f, 10f),
                Ab("mon_scorp_laser", "Laser de Fóton Concentrado", SquadAbilityKind.AreaDamage, 130, 12.5f, 10.5f, 3.2f), hotkey: "E", orgCost: 45);

            AddArcMon("monster_abyssal_eye", "Olho Abissal Flutuante", "T4 · Sentinela aérea de olhar petrificante.", 4, SquadUnitRole.Caster,
                720, 3, 42, SquadAttackType.Magic, 9.5f, 5.2f, 265, 135, 4, "Models/Monsters/monster_abyssal_eye", 2.3f,
                Ab("mon_eye_petrify", "Olhar Petrificante", SquadAbilityKind.Stun, 90, 10f, 9.5f, 0f, 30, 2.6f),
                Ab("mon_eye_beam", "Raio Óptico de Plasma", SquadAbilityKind.Damage, 140, 9f, 10f), flying: true, hotkey: "A", orgCost: 45);

            AddArcMon("monster_abyssal_paladin", "Paladino Abissal Alado", "T4 · Cavaleiro de elite com execução abissal.", 4, SquadUnitRole.Elite,
                1140, 6, 48, SquadAttackType.Chaos, 2.3f, 4.9f, 295, 150, 4, "Models/Monsters/monster_abyssal_paladin", 2.5f,
                Ab("mon_pal_slash", "Corte Quádruplo Abissal", SquadAbilityKind.AreaDamage, 128, 9f, 5f, 3.4f),
                Ab("mon_pal_exec", "Execução Abissal", SquadAbilityKind.Damage, 165, 11.5f, 4.5f), hotkey: "D", orgCost: 55);

            AddArcMon("eclipse_hollow_knight", "Cavaleiro Oco do Eclipse", "T5 · Campeão do Eclipse de dano em pilares.", 5, SquadUnitRole.Elite,
                1680, 8, 60, SquadAttackType.Chaos, 2.4f, 4.6f, 380, 210, 5, "Models/Monsters/monster_eclipse_hollow_knight", 2.8f,
                Ab("mon_ehk_blade", "Lâmina do Vazio Silencioso", SquadAbilityKind.Damage, 180, 8.5f, 5f),
                Ab("mon_ehk_pillars", "Pilares do Eclipse Perpétuo", SquadAbilityKind.AreaDamage, 195, 13f, 7.5f, 4.4f), hotkey: "H", orgCost: 70);

            AddArcMon("khardun_crust_devourer", "Colosso Caranguejo Cósmico", "T5 · Titã de Cerco Arconde · Pinças & Raízes Sísmicas.", 5, SquadUnitRole.Siege,
                2250, 9, 72, SquadAttackType.Siege, 3.0f, 3.7f, 450, 260, 6, "Models/KharDun/boss_colosso_caranguejo_cosmico", 4.5f,
                Ab("crab_pincer_stun", "Esmagamento de Pinças", SquadAbilityKind.Stun, 140, 10f, 4.5f, 0f, 35, 2.6f),
                Ab("crab_seismic_slam", "Raízes Sísmicas da Crosta", SquadAbilityKind.AreaDamage, 215, 14f, 7.5f, 4.8f), splash: 2.8f, hotkey: "K", orgCost: 80);
        }

        private static void RegisterArchonShips(Action<SquadUnitDef> addUnit)
        {
            void AddArcShip(string shipId, string namePt, string desc, int tier, SquadUnitRole role, int hp, int armor, int dmg,
                SquadAttackType atkType, float range, float speed, int minCost, int metCost, int supply, string modelPath, float height,
                SquadAbilityDef ab1, SquadAbilityDef ab2, float splash = 0f, string hotkey = "")
            {
                var def = new SquadUnitDef
                {
                    Id = "arc_ship_" + shipId,
                    NamePt = namePt,
                    DescriptionPt = desc,
                    Faction = SquadFaction.Void,
                    Role = role,
                    Branch = SquadTroopBranch.AirShip,
                    Hotkey = hotkey,
                    IsFlying = true,
                    FlightAltitude = 6.2f + tier * 0.45f,
                    CanTargetAir = true,
                    MaxHp = hp,
                    MaxMana = 160,
                    HpRegen = 1.0f + tier * 0.35f,
                    ManaRegen = 3.6f,
                    Armor = armor,
                    ArmorType = tier >= 4 ? SquadArmorType.Fortified : SquadArmorType.Light,
                    Damage = dmg,
                    DamageSpread = 4 + tier,
                    AttackType = atkType,
                    AttackRange = range,
                    AttackCooldown = 1.35f,
                    SplashRadius = splash,
                    MoveSpeed = speed,
                    SightRange = 15f,
                    Radius = 0.85f + tier * 0.14f,
                    Supply = supply,
                    CostMinerals = minCost,
                    CostMetals = metCost,
                    TrainSeconds = 18f + tier * 5f,
                    RequiredStructureLevel = tier,
                    ModelPath = modelPath,
                    ModelHeight = height,
                    IconKey = "Textures/UI/Ships/" + shipId,
                    PortraitPath = "Textures/UI/Ships/" + shipId,
                    SourceClassOrSpeciesId = shipId,
                    Level = tier,
                    XpValue = 50 + tier * 22,
                    BountyMinerals = 22 + tier * 12,
                    UnitAbilities = new[] { ab1, ab2 }
                };
                addUnit(def);
                _archonShips.Add(def);
            }

            AddArcShip("ship_archon_void_scythe", "Foice do Vazio", "T1 · Caça Arconte rápido de lâmina carmesim.", 1, SquadUnitRole.Ranged,
                350, 2, 24, SquadAttackType.Pierce, 9.0f, 7.2f, 125, 50, 2, "Models/Ships/Armada/ship_archon_void_scythe", 1.8f,
                Ab("arc_vs_slash", "Corte de Lâmina Carmesim", SquadAbilityKind.Damage, 72, 7.5f, 9.5f),
                Ab("arc_vs_blink", "Salto da Fenda Abissal", SquadAbilityKind.Rally, 0, 12f, 0f, 4.5f, 20, 5f), hotkey: "V");

            AddArcShip("ship_archon_lightning_lance", "Lança-Relâmpago Catedral", "T2 · Destróier Tesla com relâmpago catódico e PEM.", 2, SquadUnitRole.Ranged,
                620, 4, 38, SquadAttackType.Magic, 10.5f, 6.0f, 185, 95, 3, "Models/Ships/Armada/ship_archon_lightning_lance", 2.6f,
                Ab("arc_ll_chain", "Relâmpago Catódico", SquadAbilityKind.AreaDamage, 108, 9f, 10.5f, 3.6f),
                Ab("arc_ll_emp", "Pinça de Sobrecarga PEM", SquadAbilityKind.Stun, 78, 12f, 10.5f, 0f, 30, 2.4f), hotkey: "T");

            AddArcShip("ship_archon_siege_dreadnought", "Dreadnought de Cerco Catedral", "T3 · Couraçado de cerco demolidor de torres ANU.", 3, SquadUnitRole.Siege,
                1080, 6, 62, SquadAttackType.Siege, 12.0f, 4.7f, 270, 155, 4, "Models/Ships/Armada/ship_archon_siege_dreadnought", 3.4f,
                Ab("arc_sd_artillery", "Artilharia Dupla Carmesim", SquadAbilityKind.AreaDamage, 155, 10f, 12f, 4.0f),
                Ab("arc_sd_barrage", "Barragem Incendiária", SquadAbilityKind.AreaDamage, 170, 13f, 12f, 4.4f), splash: 2.8f, hotkey: "D");

            AddArcShip("ship_archon_singularity_leviathan", "Leviatã da Singularidade", "T4 · Leviatã abissal com vórtice gravitacional.", 4, SquadUnitRole.Elite,
                1620, 7, 72, SquadAttackType.Chaos, 12.5f, 4.4f, 360, 220, 5, "Models/Ships/Armada/ship_archon_singularity_leviathan", 4.1f,
                Ab("arc_sl_vortex", "Vórtice de Singularidade", SquadAbilityKind.AreaDamage, 205, 11.5f, 12.5f, 4.8f),
                Ab("arc_sl_shock", "Onda Entrópica", SquadAbilityKind.Stun, 130, 13f, 11f, 0f, 35, 2.5f), splash: 2.6f, hotkey: "G");

            AddArcShip("ship_archon_world_eater", "Devorador de Mundos Arconde", "T5 · Planetóide Supremo · 5 Lanças de Relâmpago Abissal.", 5, SquadUnitRole.Siege,
                2750, 10, 92, SquadAttackType.Chaos, 14.0f, 3.6f, 540, 340, 7, "Models/Ships/Armada/ship_archon_world_eater", 5.5f,
                Ab("arc_we_spears", "5 Lanças de Relâmpago Abissal", SquadAbilityKind.AreaDamage, 275, 12f, 14f, 5.4f),
                Ab("arc_we_omega", "Colapso Estelar Ômega", SquadAbilityKind.AreaDamage, 310, 16f, 14f, 6.0f), splash: 3.6f, hotkey: "E");
        }

        private static void RegisterArchonGenerals()
        {
            void AddGen(string id, string namePt, string titlePt, string rolePt, string lorePt, int minTier, SquadLaneId lane,
                string portraitPath, string modelPath, string fallbackModel, int hp, int mp, int armor, int dmg, float range, float speed,
                SquadAbilityDef a1, SquadAbilityDef a2, SquadAbilityDef a3, SquadAbilityDef a4, int orgCost = 0)
            {
                a1.RequiredHeroLevel = 1; a2.RequiredHeroLevel = 2; a3.RequiredHeroLevel = 4; a4.RequiredHeroLevel = 6; a4.IsUltimate = true;
                var body = new SquadUnitDef
                {
                    Id = id,
                    NamePt = namePt,
                    DescriptionPt = $"{titlePt} ({rolePt})",
                    Faction = SquadFaction.Void,
                    Role = SquadUnitRole.Hero,
                    Branch = SquadTroopBranch.General,
                    MaxHp = hp,
                    MaxMana = mp,
                    HpRegen = 1.8f,
                    ManaRegen = 2.6f,
                    Armor = armor,
                    ArmorType = SquadArmorType.Hero,
                    Damage = dmg,
                    DamageSpread = 6,
                    AttackType = SquadAttackType.Hero,
                    AttackRange = range,
                    AttackCooldown = 1.25f,
                    MoveSpeed = speed,
                    SightRange = 14f,
                    Radius = 0.78f,
                    Supply = 5,
                    CostOrganic = orgCost,
                    ModelPath = fallbackModel, // Usa FBX real hoje; override automático para Models/ArchonBase/Generals/<id> quando criado!
                    ModelHeight = 2.35f,
                    IconKey = portraitPath,
                    PortraitPath = portraitPath,
                    Level = 1,
                    XpValue = 220,
                    BountyMinerals = 110
                };
                var hero = new SquadHeroDef
                {
                    HeroId = id,
                    NamePt = namePt,
                    TitlePt = titlePt,
                    ClassId = id,
                    PortraitPath = portraitPath,
                    Faction = SquadFaction.Void,
                    Body = body
                };
                hero.Abilities.Add(a1); hero.Abilities.Add(a2); hero.Abilities.Add(a3); hero.Abilities.Add(a4);

                var def = new SquadArchonGeneralDef
                {
                    GeneralId = id,
                    NamePt = namePt,
                    TitlePt = titlePt,
                    RolePt = rolePt,
                    LorePt = lorePt,
                    MinPlanetTier = minTier,
                    PreferredLane = lane,
                    PortraitPath = portraitPath,
                    ModelPath = modelPath,
                    FallbackModelPath = fallbackModel,
                    HeroDef = hero
                };
                _archonGenerals.Add(def);
                _generalsById[id] = def;
            }

            AddGen("gen_archon_vorath", "Lorde Vorath", "O Carrasco Carmesim", "Tanque / Executor de Vanguarda",
                "Primeiro Marechal das invasões planetárias Arconde. Comanda a linha de frente com lâmina de plasma carmesim e armadura de obsidiana.",
                1, SquadLaneId.Mid,
                "Textures/UI/PlanetaryConquest/Generals/gen_archon_vorath",
                "Models/ArchonBase/Generals/gen_archon_vorath", "Models/Monsters/monster_abyssal_paladin",
                1220, 260, 6, 46, 2.3f, 4.7f,
                Ab("cav_sang", "Lâmina Sanguínea", SquadAbilityKind.Damage, 130, 8f, 4.5f, 0f, 40),
                Ab("cav_armor_pact", "Pacto de Obsidiana", SquadAbilityKind.Rally, 0, 14f, 0f, 8f, 45, 7f),
                Ab("cav_rupt", "Ruptura do Vazio", SquadAbilityKind.Stun, 105, 12f, 5.5f, 0f, 55, 2.5f),
                Ab("gen_cav_colap", "Colapso Gravitacional", SquadAbilityKind.AreaDamage, 250, 28f, 8f, 4.8f, 95, 0f, true, iconId: "cav_colap"),
                orgCost: 65);

            AddGen("gen_archon_nyxara", "Arquiduquesa Nyxara", "Tecelã do Eclipse", "Maga / Controladora Umbral",
                "Arquiteta das anomalias de eclipse. Aprisiona esquadrões ANU em estase antes de detonar singularidades violetas.",
                1, SquadLaneId.Top,
                "Textures/UI/PlanetaryConquest/Generals/gen_archon_nyxara",
                "Models/ArchonBase/Generals/gen_archon_nyxara", "Models/Characters/Classes/Class_17_TecelaNeon",
                940, 380, 3, 44, 9.0f, 4.6f,
                Ab("gen_arc_fire", "Explosão de Plasma Negro", SquadAbilityKind.AreaDamage, 135, 9f, 9.5f, 3.6f, 50, iconId: "arc_fire"),
                Ab("gen_ora_stasis_prison", "Prisão de Estase", SquadAbilityKind.Stun, 95, 13f, 9f, 0f, 55, 2.8f, iconId: "ora_stasis_prison"),
                Ab("cav_onda", "Onda de Matéria Escura", SquadAbilityKind.AreaDamage, 160, 14f, 9.5f, 4.2f, 65),
                Ab("mon_inq_eclipse", "Eclipse Anulador", SquadAbilityKind.AreaDamage, 285, 30f, 10.5f, 5.4f, 110, 0f, true),
                orgCost: 65);

            AddGen("gen_archon_kralox", "Marechal Kralox", "Titã das Fornalhas", "Cerco / Demolidor de Torres",
                "Colosso blindado forjado nas caldeiras de Ferrum-IX. Marcha sobre torres defensivas ANU esmagando fortificações.",
                2, SquadLaneId.Bot,
                "Textures/UI/PlanetaryConquest/Generals/gen_archon_kralox",
                "Models/ArchonBase/Generals/gen_archon_kralox", "Models/Monsters/monster_iron_general",
                1480, 240, 8, 56, 2.6f, 4.2f,
                Ab("mon_kargos_hammer", "Martelada de Fundição", SquadAbilityKind.Damage, 155, 8.5f, 4.5f, 0f, 45),
                Ab("mon_kargos_steel", "Blindagem de Aço Arconde", SquadAbilityKind.Rally, 0, 14f, 0f, 8f, 45, 8f),
                Ab("mon_kargos_quake", "Terremoto da Fornalha", SquadAbilityKind.AreaDamage, 165, 13f, 6.5f, 4.2f, 65),
                Ab("gen_mon_drg_breath", "Cataclismo Termobárico", SquadAbilityKind.AreaDamage, 290, 30f, 8.5f, 5.2f, 105, 0f, true),
                orgCost: 75);

            AddGen("gen_archon_zephyra", "Inquisidora Zephyra", "Ceifadora de Fase", "Assassina / Caçadora de Heróis",
                "Líder dos Espectros da Fenda. Salta sobre linhas de apoio e elimina curandeiros e coletores em segundos.",
                2, SquadLaneId.Top,
                "Textures/UI/PlanetaryConquest/Generals/gen_archon_zephyra",
                "Models/ArchonBase/Generals/gen_archon_zephyra", "Models/Monsters/monster_rift_reaper",
                980, 300, 4, 58, 3.2f, 5.6f,
                Ab("gen_esp_venom_blade", "Lâmina Neurotóxica", SquadAbilityKind.Damage, 150, 7f, 5f, 0f, 40, iconId: "esp_venom_blade"),
                Ab("gen_saq_phantom_heist", "Passo da Fenda", SquadAbilityKind.Stun, 110, 11f, 6f, 0f, 45, 2.2f, iconId: "saq_phantom_heist"),
                Ab("gen_esp_phase_barrage", "Tempestade de Lâminas", SquadAbilityKind.AreaDamage, 155, 12f, 7f, 3.8f, 60, iconId: "esp_phase_barrage"),
                Ab("mon_reaper_collapse", "Colapso da Ampulheta", SquadAbilityKind.AreaDamage, 275, 28f, 8f, 4.6f, 100, 0f, true),
                orgCost: 65);

            AddGen("gen_archon_morthael", "Sumo-Sacerdote Morthael", "Profeta da Entropia", "Suporte / Necro-Curandeiro",
                "Oráculo sombrio da Catedral Arconde. Regenera ondas inteiras de monstros corrompidos e drena a força vital dos heróis ANU.",
                3, SquadLaneId.Mid,
                "Textures/UI/PlanetaryConquest/Generals/gen_archon_morthael",
                "Models/ArchonBase/Generals/gen_archon_morthael", "Models/Monsters/monster_shadow_inquisitor",
                1040, 420, 4, 42, 8.5f, 4.5f,
                Ab("gen_psi_drain", "Sifão de Fé Entrópico", SquadAbilityKind.Damage, 125, 8f, 9f, 0f, 45, iconId: "psi_drain"),
                Ab("gen_tec_siphon_dance", "Restauração Profana", SquadAbilityKind.Heal, 210, 10f, 8.5f, 7.5f, 55, iconId: "tec_siphon_dance"),
                Ab("gen_emi_inspire", "Cântico da Legião", SquadAbilityKind.Rally, 0, 14f, 0f, 9f, 50, 8f, iconId: "emi_inspire"),
                Ab("vaz_colapso_apocalipse", "Sentença do Abismo", SquadAbilityKind.AreaDamage, 270, 30f, 9.5f, 5.0f, 115, 0f, true),
                orgCost: 75);

            AddGen("gen_archon_malakor_avatar", "Avatar de Malakor", "Soberano do Éter Partido", "Comandante Supremo Arconde",
                "Manifestação bélica direta do Arquiteto Malakor. Comanda todas as legiões nos planetas de Tier Supremo.",
                4, SquadLaneId.Mid,
                "Textures/UI/PlanetaryConquest/Generals/gen_archon_malakor_avatar",
                "Models/ArchonBase/Generals/gen_archon_malakor_avatar", "Models/Monsters/monster_eclipse_hollow_knight",
                1720, 460, 8, 66, 6.5f, 4.9f,
                Ab("gen_cav_abis", "Corte do Éter Partido", SquadAbilityKind.Damage, 190, 7.5f, 7.5f, 0f, 50, iconId: "cav_abis"),
                Ab("gen_mal_ora_stasis_prison", "Paradoxo Temporal", SquadAbilityKind.Stun, 140, 12f, 9f, 0f, 60, 2.8f, iconId: "ora_stasis_prison"),
                Ab("vaz_chuva_meteoros", "Chuva de Meteoros Sombrios", SquadAbilityKind.AreaDamage, 210, 13f, 10f, 4.8f, 75),
                Ab("vaz_buraco_negro", "Singularidade: Buraco Negro", SquadAbilityKind.AreaDamage, 340, 32f, 11f, 5.8f, 130, 0f, true),
                orgCost: 90);
        }

        private static void ConfigureBaseBuildingsAndNewModules(Action<SquadBuildingDef> addBuilding, Func<string, SquadBuildingDef> getBuilding)
        {
            // -- 1) BASE ANU: modelos 3D AAA dedicados do Drive (Models/SquadBattle/Base/anu_*) com fallback TerraNova/Hangar --
            var expMain = getBuilding(SquadCatalog.ExpMain);
            if (expMain != null)
            {
                expMain.NamePt = "Cidadela Soberana ANU";
                expMain.StructureBranch = SquadStructureBranch.Citadel;
                expMain.ModelPath = "Models/SquadBattle/Base/anu_citadel";
                expMain.FallbackModelPath = "Models/TerraNova/tn_rts_nexus_core";
                expMain.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel";
                expMain.IconKey = expMain.ThumbnailPath;
                expMain.Trains = new[] { SquadCatalog.ExpWorker, ExpWorkerDrone, ExpWorkerGolem };
                expMain.AttackDamage = 24;
                expMain.AttackRange = 11f;
                expMain.AttackCooldown = 1.15f;
            }

            var expBarracks = getBuilding(SquadCatalog.ExpBarracks);
            if (expBarracks != null)
            {
                expBarracks.NamePt = "Quartel das Classes ANU";
                expBarracks.DescriptionPt = "Base Terrena evoluível (Nv.1 a 5): treina e lança em ondas as Classes Arcanas (Núcleo Primordial e Heróis Únicos treinam no Liceu Astral ANU).";
                expBarracks.StructureBranch = SquadStructureBranch.GroundBarracks;
                expBarracks.SpawnsAutoWaves = true;
                expBarracks.ModelPath = "Models/SquadBattle/Base/anu_barracks";
                expBarracks.FallbackModelPath = "Models/TerraNova/tn_rts_archon_bastion";
                expBarracks.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes";
                expBarracks.IconKey = expBarracks.ThumbnailPath;
                var trains = new List<string>(expBarracks.Trains);
                foreach (var u in _anuGroundClasses)
                {
                    // Núcleo Primordial e os 13 Heróis Únicos treinam no Liceu Astral ANU (exp_santuario)
                    // para manter 100% das hotkeys A-Z únicas e ativas em cada prédio (26 no Quartel + 16 no Liceu).
                    if (u.Id == "anu_cls_nucleo_primordial") continue;
                    if (!trains.Contains(u.Id)) trains.Add(u.Id);
                }
                expBarracks.Trains = trains.ToArray();
            }

            var expForge = getBuilding(SquadCatalog.ExpForge);
            if (expForge != null)
            {
                expForge.NamePt = "Forja Hidro-Éter ANU";
                expForge.StructureBranch = SquadStructureBranch.Forge;
                expForge.SpawnsAutoWaves = false;
                expForge.ModelPath = "Models/SquadBattle/Base/anu_forge";
                expForge.FallbackModelPath = "Models/Hangar/Props/hangar_ship_forge";
                expForge.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_forge";
                expForge.IconKey = expForge.ThumbnailPath;
            }

            var expSanctum = getBuilding(SquadCatalog.ExpSanctum);
            if (expSanctum != null)
            {
                expSanctum.NamePt = "Liceu Astral ANU";
                expSanctum.DescriptionPt = "Santuário arcano evoluível (Nv.1 a 5): treina conjuradores, artilharia orbital, Núcleo Primordial e os 13 Heróis Únicos.";
                expSanctum.StructureBranch = SquadStructureBranch.Sanctum;
                expSanctum.SpawnsAutoWaves = false;
                expSanctum.ModelPath = "Models/SquadBattle/Base/anu_astral_lyceum";
                expSanctum.FallbackModelPath = "Models/TerraNova/tn_rts_ascension_pillar";
                expSanctum.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_astral_lyceum";
                expSanctum.IconKey = expSanctum.ThumbnailPath;
                var sTrains = new List<string>(expSanctum.Trains);
                if (!sTrains.Contains("anu_cls_nucleo_primordial")) sTrains.Add("anu_cls_nucleo_primordial");
                foreach (var u in _anuUniqueClasses) if (!sTrains.Contains(u.Id)) sTrains.Add(u.Id);
                expSanctum.Trains = sTrains.ToArray();
            }

            var expSupply = getBuilding(SquadCatalog.ExpSupply);
            if (expSupply != null)
            {
                expSupply.NamePt = "Obelisco de Éter ANU";
                expSupply.StructureBranch = SquadStructureBranch.SupplyPylon;
                expSupply.SpawnsAutoWaves = false;
                expSupply.ModelPath = "Models/SquadBattle/Base/anu_supply_pylon";
                expSupply.FallbackModelPath = "Models/TerraNova/tn_colony_beacon";
                expSupply.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_supply_pylon";
                expSupply.IconKey = expSupply.ThumbnailPath;
            }

            var expTower = getBuilding(SquadCatalog.ExpTower);
            if (expTower != null)
            {
                expTower.NamePt = "Torre de Defesa Solar ANU";
                expTower.DescriptionPt = "Defesa anti-solo e anti-aérea evoluível (Nv.1 a 5) com detector de camuflagem e splash em níveis altos.";
                expTower.StructureBranch = SquadStructureBranch.Tower;
                expTower.CanAttackAir = true;
                expTower.IsDetector = true;
                expTower.DetectionRadius = 11f;
                expTower.ModelPath = "Models/SquadBattle/Base/anu_defense_turret";
                expTower.FallbackModelPath = "Models/TerraNova/tn_rts_turret_pylon";
                expTower.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade";
                expTower.IconKey = expTower.ThumbnailPath;
            }

            // NOVOS MÓDULOS BASE ANU: Base dos Monstros, Hangar de Naves, Refinaria/Mina
            var anuMonIds = new List<string>();
            foreach (var m in _anuMonsters) anuMonIds.Add(m.Id);
            addBuilding(new SquadBuildingDef
            {
                Id = ExpMonsterDen, NamePt = "Santuário dos Monstros ANU",
                DescriptionPt = "Base dos Monstros evoluível (Nv.1 a 5): invoca e lança em ondas criaturas de combate com skills reais.",
                Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.MonsterDen, Hotkey = "M",
                MaxHp = 1350, Armor = 5, FootprintTiles = 3, CostMinerals = 180, CostMetals = 60, BuildSeconds = 36f,
                SpawnsAutoWaves = true, Trains = anuMonIds.ToArray(), SightRange = 12f,
                ModelPath = "Models/SquadBattle/Base/anu_monster_sanctuary",
                FallbackModelPath = "Models/TerraNova/tn_magnetic_ore_pod",
                ModelHeight = 6.5f, IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den",
                ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den", XpValue = 110
            });

            var anuShipIds = new List<string>();
            foreach (var s in _anuShips) anuShipIds.Add(s.Id);
            addBuilding(new SquadBuildingDef
            {
                Id = ExpShipHangar, NamePt = "Hangar Estelar ANU",
                DescriptionPt = "Base das Naves evoluível (Nv.1 a 5): lança caças, fragatas, cruzadores e a Arca Planetária sobre o campo.",
                Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.ShipHangar, Hotkey = "H",
                MaxHp = 1450, Armor = 5, FootprintTiles = 3, CostMinerals = 210, CostMetals = 110, BuildSeconds = 40f,
                SpawnsAutoWaves = true, Trains = anuShipIds.ToArray(), SightRange = 13f,
                ModelPath = "Models/SquadBattle/Base/anu_ship_hangar",
                FallbackModelPath = "Models/TerraNova/tn_base_pad",
                ModelHeight = 7.2f, IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar",
                ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar", XpValue = 125
            });

            addBuilding(new SquadBuildingDef
            {
                Id = ExpMineRefinery, NamePt = "Refinaria de Singularidade ANU",
                DescriptionPt = "Posto de coleta evoluível (Nv.1 a 5): ponto de entrega dos coletores Warcraft, aumenta carga e velocidade.",
                Faction = SquadFaction.Expedition, StructureBranch = SquadStructureBranch.MineRefinery, Hotkey = "R",
                MaxHp = 1150, Armor = 5, FootprintTiles = 3, CostMinerals = 160, CostMetals = 40, BuildSeconds = 28f,
                IsDropoff = true, SupplyProvided = 4, Trains = new[] { SquadCatalog.ExpWorker, ExpWorkerDrone, ExpWorkerGolem },
                SightRange = 12f,
                ModelPath = "Models/SquadBattle/Base/anu_mine_refinery",
                FallbackModelPath = "Models/TerraNova/tn_collector_rig",
                ModelHeight = 6.2f, IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine", XpValue = 95
            });

            // -- 2) BASE ARCONDE: caminhos dedicados Models/ArchonBase/* (plug-and-play para os 3D do usuário) --
            var voidMain = getBuilding(SquadCatalog.VoidMain);
            if (voidMain != null)
            {
                voidMain.NamePt = "Cidadela Catedral Arconde";
                voidMain.DescriptionPt = "Núcleo Supremo Arconde. Destrua esta fortaleza para conquistar o planeta!";
                voidMain.StructureBranch = SquadStructureBranch.Citadel;
                voidMain.ModelPath = "Models/ArchonBase/archon_cathedral_citadel";
                voidMain.FallbackModelPath = "Models/TerraNova/tn_rts_nexus_core";
                voidMain.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel";
                voidMain.IconKey = voidMain.ThumbnailPath;
                voidMain.Trains = new[] { SquadCatalog.VoidWorker, VoidWorkerGolem };
                voidMain.AttackDamage = 24;
                voidMain.AttackRange = 11f;
                voidMain.AttackCooldown = 1.15f;
            }

            var voidBarracks = getBuilding(SquadCatalog.VoidBarracks);
            if (voidBarracks != null)
            {
                voidBarracks.NamePt = "Cripta de Legiões Arconde";
                voidBarracks.StructureBranch = SquadStructureBranch.GroundBarracks;
                voidBarracks.SpawnsAutoWaves = true;
                voidBarracks.ModelPath = "Models/ArchonBase/archon_legion_crypt";
                voidBarracks.FallbackModelPath = "Models/TerraNova/tn_rts_archon_bastion";
                voidBarracks.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_barracks";
                voidBarracks.IconKey = voidBarracks.ThumbnailPath;
            }

            var voidAltar = getBuilding(SquadCatalog.VoidForge);
            if (voidAltar != null)
            {
                voidAltar.NamePt = "Altar dos Generais Arconde";
                voidAltar.DescriptionPt = "Invoca e revive os 6 Generais Especiais do Império Arconde e pesquisa tecnologias profanas do Vazio.";
                voidAltar.StructureBranch = SquadStructureBranch.GeneralAltar;
                voidAltar.RevivesHeroes = true;
                voidAltar.SpawnsAutoWaves = false;
                voidAltar.ModelPath = "Models/ArchonBase/archon_generals_altar";
                voidAltar.FallbackModelPath = "Models/TerraNova/tn_rts_faction_plinth";
                voidAltar.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_altar";
                voidAltar.IconKey = voidAltar.ThumbnailPath;
            }

            var voidObelisk = getBuilding(SquadCatalog.VoidSanctum);
            if (voidObelisk != null)
            {
                voidObelisk.NamePt = "Obelisco de Guerra Arconde";
                voidObelisk.StructureBranch = SquadStructureBranch.Sanctum;
                voidObelisk.SpawnsAutoWaves = false;
                voidObelisk.ModelPath = "Models/ArchonBase/archon_war_obelisk";
                voidObelisk.FallbackModelPath = "Models/TerraNova/tn_rts_ascension_pillar";
                voidObelisk.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_obelisk";
                voidObelisk.IconKey = voidObelisk.ThumbnailPath;
            }

            var voidPylon = getBuilding(SquadCatalog.VoidSupply);
            if (voidPylon != null)
            {
                voidPylon.NamePt = "Pilar de Sifão do Vazio";
                voidPylon.StructureBranch = SquadStructureBranch.SupplyPylon;
                voidPylon.SpawnsAutoWaves = false;
                voidPylon.ModelPath = "Models/ArchonBase/archon_void_pylon";
                voidPylon.FallbackModelPath = "Models/TerraNova/tn_colony_beacon";
                voidPylon.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_pylon";
                voidPylon.IconKey = voidPylon.ThumbnailPath;
            }

            var voidTower = getBuilding(SquadCatalog.VoidTower);
            if (voidTower != null)
            {
                voidTower.NamePt = "Torre Espinho Carmesim Arconde";
                voidTower.DescriptionPt = "Torre defensiva Arconde evoluível (Nv.1 a 5) anti-solo, anti-aérea e detectora de camuflagem.";
                voidTower.StructureBranch = SquadStructureBranch.Tower;
                voidTower.CanAttackAir = true;
                voidTower.IsDetector = true;
                voidTower.DetectionRadius = 11f;
                voidTower.ModelPath = "Models/ArchonBase/archon_crimson_spire_tower";
                voidTower.FallbackModelPath = "Models/TerraNova/tn_rts_turret_pylon";
                voidTower.ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_tower";
                voidTower.IconKey = voidTower.ThumbnailPath;
            }

            var arcMonIds = new List<string>();
            foreach (var m in _archonMonsters) arcMonIds.Add(m.Id);
            addBuilding(new SquadBuildingDef
            {
                Id = VoidMonsterPit, NamePt = "Fossa Abissal de Monstros Arconde",
                DescriptionPt = "Cria e lança ondas de monstros corrompidos (Nv.1 a 5) com habilidades reais do Bestiário.",
                Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.MonsterDen, Hotkey = "M",
                MaxHp = 1350, Armor = 5, FootprintTiles = 3, CostMinerals = 180, CostMetals = 60, BuildSeconds = 36f,
                SpawnsAutoWaves = true, Trains = arcMonIds.ToArray(), SightRange = 12f,
                ModelPath = "Models/ArchonBase/archon_monster_abyss_pit",
                FallbackModelPath = "Models/TerraNova/tn_magnetic_ore_pod",
                ModelHeight = 6.5f, IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_monster_pit",
                ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_monster_pit", XpValue = 110
            });

            var arcShipIds = new List<string>();
            foreach (var s in _archonShips) arcShipIds.Add(s.Id);
            addBuilding(new SquadBuildingDef
            {
                Id = VoidShipyard, NamePt = "Doca Orbital Arconde",
                DescriptionPt = "Lança esquadrões da Armada Arconde (Foices, Lança-Relâmpago, Dreadnoughts e Devorador de Mundos).",
                Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.ShipHangar, Hotkey = "H",
                MaxHp = 1450, Armor = 5, FootprintTiles = 3, CostMinerals = 210, CostMetals = 110, BuildSeconds = 40f,
                SpawnsAutoWaves = true, Trains = arcShipIds.ToArray(), SightRange = 13f,
                ModelPath = "Models/ArchonBase/archon_starship_dock",
                FallbackModelPath = "Models/TerraNova/tn_base_pad",
                ModelHeight = 7.4f, IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_shipyard",
                ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_shipyard", XpValue = 125
            });

            addBuilding(new SquadBuildingDef
            {
                Id = VoidMineExtractor, NamePt = "Extrator Sombrio Arconde",
                DescriptionPt = "Ponto de entrega e amplificador de extração dos drones Arconde.",
                Faction = SquadFaction.Void, StructureBranch = SquadStructureBranch.MineRefinery, Hotkey = "R",
                MaxHp = 1150, Armor = 5, FootprintTiles = 3, CostMinerals = 160, CostMetals = 40, BuildSeconds = 28f,
                IsDropoff = true, SupplyProvided = 4, Trains = new[] { SquadCatalog.VoidWorker, VoidWorkerGolem },
                SightRange = 12f, ModelPath = "Models/ArchonBase/archon_dark_extractor",
                FallbackModelPath = "Models/TerraNova/tn_collector_rig",
                ModelHeight = 6.2f, IconKey = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_extractor",
                ThumbnailPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_extractor", XpValue = 95
            });
            // ── 3) TROPAS BASE ARCONDE: caminhos plug-and-play Models/ArchonBase/Units/* com FallbackModelPath real ──
            void SetArchonBaseUnitPath(string unitId, string fallbackModelPath)
            {
                var u = SquadCatalog.Unit(unitId);
                if (u == null) return;
                u.ModelPath = "Models/ArchonBase/Units/" + unitId;
                u.FallbackModelPath = fallbackModelPath;
            }
            SetArchonBaseUnitPath(SquadCatalog.VoidWorker, "Models/Props/collector_concept_02_hover_drone");
            SetArchonBaseUnitPath(SquadCatalog.VoidMelee, "Models/Characters/Classes/Class_12_Saqueador");
            SetArchonBaseUnitPath(SquadCatalog.VoidRanged, "Models/Characters/Classes/Class_18_EspectroFase");
            SetArchonBaseUnitPath(SquadCatalog.VoidCaster, "Models/Characters/Classes/Class_17_TecelaNeon");
            SetArchonBaseUnitPath(SquadCatalog.VoidSiege, "Models/Characters/Classes/Class_15_ArcanistaPlasma");
            SetArchonBaseUnitPath(SquadCatalog.VoidElite, "Models/Characters/Classes/Class_20_Holografico");
        }
    }
}
