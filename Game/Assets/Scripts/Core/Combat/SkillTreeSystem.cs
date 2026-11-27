using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    public sealed class SkillTreeNodeDefinition
    {
        public string SkillId;
        public string TitlePt;
        public string TitleEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public JobType JobOwner;
        public string ArcanaClassId = "";
        public string LegendaryId = "";
        public SkillKind Kind = SkillKind.Active;
        public int TreeRow;
        public int TreeCol;
        public List<string> PrerequisiteSkillIds = new List<string>();
        public int RequiredLevel = 1;
        public int MaxRank = 5;
        public int JpCostPerRank = 60;
        public int MpCost;
        public int RangeMin = 1;
        public int RangeMax = 1;
        public ElementType Element = ElementType.Physical;
        public StatusEffectType InflictsStatus = StatusEffectType.None;
        public float BasePowerMultiplier = 1.0f;
        public string ThumbnailResourcePath = SkillTreeSystem.DefaultWhiteMockPath;
    }

    public sealed class SkillTreeTooltipData
    {
        public string SkillId;
        public string Title;
        public string Description;
        public string CategoryLabel;
        public int CurrentRank;
        public int MaxRank;
        public bool IsUnlocked;
        public bool CanUpgrade;
        public int JpCostForNextRank;
        public int MpCost;
        public int RangeMin;
        public int RangeMax;
        public ElementType Element;
        public StatusEffectType InflictsStatus;
        public float CurrentPowerMultiplier;
        public float NextRankPowerMultiplier;
        public int RequiredLevel;
        public List<string> MissingPrerequisiteNames = new List<string>();
        public string LockReason;
        public string ThumbnailResourcePath;
        public bool IsUsingWhiteMock;
    }

    /// <summary>
    /// Árvore de Habilidades e Magias unificando todas as 33 habilidades de JobCatalog
    /// com as habilidades das 22 Classes Arcanas e 9 Arquétipos Lendários (102 nós únicos).
    /// 100% C# puro (PlanetDiscover.Core), com suporte a pré-requisitos, níveis, ranques,
    /// tooltips bilíngues e resolução para mock branco substituível.
    /// </summary>
    public static class SkillTreeSystem
    {
        public const string DefaultWhiteMockPath = "Textures/UI/Mocks/skill_mock_white";

        private static readonly List<SkillTreeNodeDefinition> _nodes = new List<SkillTreeNodeDefinition>();
        private static readonly Dictionary<string, SkillTreeNodeDefinition> _byId =
            new Dictionary<string, SkillTreeNodeDefinition>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        private static readonly Dictionary<string, (string titleEn, string descEn)> CoreSkillEnMap =
            new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
            {
                ["skill_basic_strike"] = ("Tactical Strike", "Standard physical attack."),
                ["skill_first_aid"] = ("Bio-Heal", "Restores ally HP."),
                ["passive_jp_boost"] = ("Academic Mind", "Passive: +40% JP earned from actions."),
                ["skill_shield_bash"] = ("Shield Bash", "Deals damage and stuns the target."),
                ["skill_aegis_guard"] = ("Aegis Barrier", "Light heal + Shield (-30% incoming damage)."),
                ["passive_atk_up"] = ("Brute Force", "Passive: +20% effective ATK (+5% per rank)."),
                ["skill_flare_burst"] = ("Solar Burst", "Cross-shaped Fire AoE + Burn."),
                ["skill_volt_chain"] = ("Cosmic Discharge", "Diamond Lightning AoE + Slow."),
                ["passive_mag_up"] = ("Arcane Amplification", "Passive: +20% effective MAG (+5% per rank)."),
                ["skill_sniper_shot"] = ("Orbital Shot", "Long-range precision shot (2-5 tiles)."),
                ["passive_move_plus"] = ("Light Step", "Passive: +1 movement range."),
                ["skill_haste_pulse"] = ("Haste Pulse", "Grants Haste (+40% CT speed)."),
                ["passive_jump_plus"] = ("Jump Thruster", "Passive: +1 jump height."),
                ["skill_holy_nova"] = ("Stellar Nova", "Cross-shaped Cosmic wave + Shield."),
                ["passive_auto_shield"] = ("Solar Aegis", "Passive: starts battles with Shield."),
                ["skill_meteor_drop"] = ("Void Meteor", "Diamond Cosmic impact + Stun."),
                ["passive_ct_quick"] = ("Temporal Flow", "Passive: +25% CT charge speed."),
                ["ora_chrono_dart"] = ("Split-Second Lance", "Cosmic temporal attack inflicting Slow — freezes into Stop if already Slowed."),
                ["ora_time_dilation"] = ("Erosion of Seconds", "Cross temporal bubble: Cosmic damage, -40 CT drain, Slow/Stop."),
                ["ora_stasis_prison"] = ("Absolute Stasis Prison", "Locks target out of time in absolute Stop for multiple turns."),
                ["ora_rollback"] = ("Quantum Rollback", "Saves HP, MP, position & cooldowns; rewinds ally upon death while keeping all damage dealt."),
                ["ora_echo_cast"] = ("Near-Future Pulse", "Strikes twice across time: immediate Cosmic damage + 50% temporal echo."),
                ["ora_accelerate_pulse"] = ("Clock Leap", "Advances ally +65% CT, grants Haste, and resets all skill cooldowns."),
                ["ora_temporal_collapse"] = ("Hourglass Collapse", "Area Cosmic ultimate: 2.0x damage on Slow/Stop targets and extends Stop."),
                ["skill_revive_spark"] = ("Reanimation Pulse", "Revives fallen ally (within 3 rounds) with 50% HP."),
                ["skill_grad_tier1"] = ("[T1] Graduate Strike (24h)", "Special Tier 1 skill: precise strike with Haste."),
                ["skill_grad_tier2"] = ("[T2] Tactical Rupture (48h)", "Special Tier 2 skill: cross Fire explosion + Burn."),
                ["skill_grad_tier3"] = ("[T3] Stellar Judgment (78h)", "Special Tier 3 skill: diamond Cosmic devastation + Stun."),
                ["skill_species_acid_gel"] = ("[Species] Symbiotic Acid Gel", "Organic strike inflicting Poison."),
                ["skill_species_prism_shard"] = ("[Species] Prismatic Shard", "Piercing Cosmic cross strike."),
                ["skill_species_magma_eruption"] = ("[Species] Magma Eruption", "Volcanic diamond blast + Burn."),
                ["skill_species_tidal_surge"] = ("[Species] Abyssal Tide", "Oceanic wave inflicting Slow."),
                ["skill_species_void_rift"] = ("[Species] Void Rift", "Devastating Lightning rift + Stun.")
            };

        public static IReadOnlyList<SkillTreeNodeDefinition> AllNodes
        {
            get
            {
                EnsureInitialized();
                return _nodes;
            }
        }

        public static SkillTreeNodeDefinition GetNode(string skillId)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(skillId)) return null;
            return _byId.TryGetValue(skillId, out var node) ? node : null;
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            BuildNodes();
        }

        private static void BuildNodes()
        {
            _nodes.Clear();
            _byId.Clear();

            var jobRowCounters = new Dictionary<JobType, int>();

            // 1. Registrar todas as 33 skills de JobCatalog.Skills
            foreach (var sk in JobCatalog.Skills)
            {
                if (sk == null || string.IsNullOrEmpty(sk.Id)) continue;
                var (row, col, reqLv, prereqs, arcanaId) = ResolveCoreSkillLayout(sk, jobRowCounters);

                string titleEn = sk.Name;
                string descEn = sk.Description;
                if (CoreSkillEnMap.TryGetValue(sk.Id, out var enPair))
                {
                    titleEn = enPair.titleEn;
                    descEn = enPair.descEn;
                }

                var node = new SkillTreeNodeDefinition
                {
                    SkillId = sk.Id,
                    TitlePt = sk.Name,
                    TitleEn = titleEn,
                    DescriptionPt = sk.Description,
                    DescriptionEn = descEn,
                    JobOwner = sk.OwnerJob,
                    ArcanaClassId = arcanaId,
                    Kind = sk.Kind,
                    TreeRow = row,
                    TreeCol = col,
                    PrerequisiteSkillIds = prereqs,
                    RequiredLevel = reqLv,
                    MaxRank = sk.Kind == SkillKind.Passive ? 3 : 5,
                    JpCostPerRank = sk.JpCost > 0 ? sk.JpCost : 40,
                    MpCost = sk.MpCost,
                    RangeMin = sk.RangeMin,
                    RangeMax = sk.RangeMax,
                    Element = sk.Element,
                    InflictsStatus = sk.InflictsStatus,
                    BasePowerMultiplier = sk.PowerMultiplier,
                    ThumbnailResourcePath = $"Textures/UI/Skills/{sk.Id}"
                };

                if (sk.Id == "passive_atk_up" || sk.Id == "passive_mag_up")
                    node.MaxRank = 5;

                RegisterNode(node);
            }

            // 1B. Registrar as 8 habilidades oficiais da Classe Base do Protagonista (Herdeiro de ANU)
            AetherChroniclesCatalog.EnsureInitialized();
            var protClass = AetherChroniclesCatalog.ProtagonistClass;
            if (protClass != null && protClass.ActiveSkills != null)
            {
                for (int i = 0; i < protClass.ActiveSkills.Count; i++)
                {
                    var psk = protClass.ActiveSkills[i];
                    if (psk == null || string.IsNullOrEmpty(psk.Id)) continue;
                    if (_byId.TryGetValue(psk.Id, out var existingP))
                    {
                        existingP.ArcanaClassId = protClass.Id;
                        existingP.RequiredLevel = Math.Max(1, psk.RequiredLevel);
                        existingP.TreeRow = i / 4;
                        existingP.TreeCol = i % 4;
                        existingP.ThumbnailResourcePath = $"Textures/UI/Skills/{ClassSkillBarAndCooldownSystem.ResolveIconKey(psk.Id)}";
                    }
                }
            }

            // 2. Registrar habilidades das 22 Classes Arcanas (deduplicando ora_* que já está em JobCatalog)
            foreach (var arc in AetherChroniclesCatalog.AllClasses)
            {
                if (arc == null || arc.ActiveSkills == null) continue;
                string firstClassSkillId = null;
                for (int i = 0; i < arc.ActiveSkills.Count; i++)
                {
                    var ask = arc.ActiveSkills[i];
                    if (ask == null || string.IsNullOrEmpty(ask.Id)) continue;
                    if (firstClassSkillId == null) firstClassSkillId = ask.Id;

                    if (_byId.TryGetValue(ask.Id, out var existing))
                    {
                        if (string.IsNullOrEmpty(existing.ArcanaClassId))
                            existing.ArcanaClassId = arc.Id;
                        if (string.Equals(existing.ThumbnailResourcePath, DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase))
                            existing.ThumbnailResourcePath = ResolveArcanaThumbnailPath(arc.Id);
                        continue;
                    }

                    var prereqs = new List<string>();
                    if (i > 0 && !string.IsNullOrEmpty(firstClassSkillId) && !string.Equals(firstClassSkillId, ask.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        string prevId = arc.ActiveSkills[i - 1].Id;
                        prereqs.Add(i >= 2 ? prevId : firstClassSkillId);
                    }

                    int reqLv = Math.Max(1, ask.RequiredLevel);
                    var node = new SkillTreeNodeDefinition
                    {
                        SkillId = ask.Id,
                        TitlePt = ask.Name,
                        TitleEn = $"{ask.Name} ({arc.BaseJobName})",
                        DescriptionPt = ask.Mechanics,
                        DescriptionEn = $"[{arc.BaseJobName}] {ask.Mechanics}",
                        JobOwner = arc.MappedCoreJob,
                        ArcanaClassId = arc.Id,
                        Kind = SkillKind.Active,
                        TreeRow = i / 3,
                        TreeCol = i % 3,
                        PrerequisiteSkillIds = prereqs,
                        RequiredLevel = reqLv,
                        MaxRank = 5,
                        JpCostPerRank = 60 + (reqLv * 2),
                        MpCost = ask.MpCost,
                        RangeMin = 1,
                        RangeMax = Math.Max(1, ask.RangeMax),
                        Element = ask.Element,
                        InflictsStatus = ask.InflictsStatus,
                        BasePowerMultiplier = 1.15f + (reqLv / 90f) * 1.15f,
                        ThumbnailResourcePath = ResolveUniqueSkillThumbnailPath(ask.Id, arc.Id, null)
                    };
                    RegisterNode(node);
                }
            }

            // 3. Registrar habilidades dos 9 Arquétipos Lendários
            foreach (var leg in AetherChroniclesCatalog.AllLegendaries)
            {
                if (leg == null || leg.UniqueSkills == null) continue;
                string prevSkillId = null;
                for (int i = 0; i < leg.UniqueSkills.Count; i++)
                {
                    var lsk = leg.UniqueSkills[i];
                    if (lsk == null || string.IsNullOrEmpty(lsk.Id)) continue;
                    if (_byId.ContainsKey(lsk.Id)) continue;

                    var prereqs = new List<string>();
                    if (!string.IsNullOrEmpty(prevSkillId))
                        prereqs.Add(prevSkillId);

                    int reqLv = Math.Max(1, lsk.RequiredLevel);
                    var node = new SkillTreeNodeDefinition
                    {
                        SkillId = lsk.Id,
                        TitlePt = lsk.Name,
                        TitleEn = $"{lsk.Name} ({leg.Name})",
                        DescriptionPt = lsk.Mechanics,
                        DescriptionEn = $"[Legendary] {lsk.Mechanics}",
                        JobOwner = JobType.StarPaladin,
                        LegendaryId = leg.Id,
                        Kind = SkillKind.Active,
                        TreeRow = i / 3,
                        TreeCol = i % 3,
                        PrerequisiteSkillIds = prereqs,
                        RequiredLevel = reqLv,
                        MaxRank = 5,
                        JpCostPerRank = 85 + (reqLv * 2),
                        MpCost = lsk.MpCost,
                        RangeMin = 1,
                        RangeMax = Math.Max(1, lsk.RangeMax),
                        Element = lsk.Element,
                        InflictsStatus = lsk.InflictsStatus,
                        BasePowerMultiplier = 1.35f + (reqLv / 90f) * 1.30f,
                        ThumbnailResourcePath = ResolveUniqueSkillThumbnailPath(lsk.Id, null, leg.Id)
                    };
                    RegisterNode(node);
                    prevSkillId = lsk.Id;
                }
            }
        }

        // Mapa oficial de ícones únicos 256x256 (169 ícones em Resources/Textures/UI/Skills/) para uso múltiplo
        // (Árvore de Habilidades, HUD de Combate e Badges dos 702 Amuletos/Colares de Skills!)
        private static readonly Dictionary<string, string> UniqueSkillIconAliasMap =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Sucateiro (00)
                ["suc_stone"] = "suc_shrapnel",
                ["suc_salve"] = "suc_first_aid",
                // Bio-Alquimista (01)
                ["alq_soro"] = "alq_nanosoro",
                ["alq_eter"] = "alq_eter_cell",
                ["alq_purif"] = "alq_antitoxin",
                ["alq_desfib"] = "alq_defib",
                // Luminar (02)
                ["lum_cure"] = "lum_restore",
                ["lum_raise"] = "lum_resurrect",
                ["lum_reraise"] = "lum_resurrect",
                ["lum_prot"] = "lum_protect",
                ["lum_esuna"] = "lum_purify",
                // Terraformador (03)
                ["ter_biomas"] = "ter_planet_pulse",
                // Vanguarda (04)
                ["van_rend_eq"] = "van_break_weapon",
                ["van_rend_st"] = "van_kinetic_brake",
                // Emissário (05)
                ["emi_rec"] = "emi_inspire",
                ["emi_freq"] = "emi_verdict_doom",
                // Sintetizador (06)
                ["sin_song"] = "sin_cosmic_symphony",
                // Lançador Orbital (07)
                ["lan_jump"] = "lan_orbital_drop",
                // Psiônico (09)
                ["psi_debuffs"] = "psi_confuse",
                ["psi_faith"] = "psi_atheist",
                // Cronomante Estelar (10)
                ["cro_stop"] = "cro_slow",
                ["cro_grav_util"] = "cro_float",
                ["cro_quick"] = "cro_reflect",
                ["cro_grav"] = "cro_gravity",
                // Ronin de Cristal (11)
                ["ron_atk"] = "ron_ashura",
                ["ron_sup"] = "ron_masamune",
                // Saqueador (12)
                ["saq_steal"] = "saq_steal_gear",
                // Atirador de Fótons (16)
                ["ati_carga"] = "ati_focused_shot",
                // Tecelã de Néon (17)
                ["tec_dance"] = "tec_entropy_dance",
                // Espectro de Fase (18)
                ["esp_throw"] = "esp_shuriken",
                // Invocador Cósmico (19)
                ["inv_elem"] = "inv_titan_solar",
                ["inv_sup"] = "inv_aegis_prism",
                ["inv_ult"] = "inv_bahamut",
                // Heróis Lendários (L2, L4, L5, L6, L7, L8, L9)
                ["leg_orl_all"] = "leg_orl_trinity_blade",
                ["leg_beo_cuts"] = "leg_beo_blind_blade",
                ["leg_rei_breath"] = "leg_rei_solar_breath",
                ["leg_rei_bond"] = "leg_rei_cryo_breath",
                ["leg_mel_crush"] = "leg_mel_system_crash",
                ["leg_cld_ult"] = "leg_cld_omnislash",
                ["leg_gem_storm"] = "leg_gem_eclipse",
                ["leg_bal_snipe"] = "leg_bal_leg_snipe",
                // Weapon Skills FFXI (10 técnicas de TP 1000–3000)
                ["ws_savage_blade"] = "leg_orl_solar_cleave",
                ["ws_blade_shun"] = "ron_kiku",
                ["ws_solar_cleave"] = "leg_pal_crush",
                ["ws_torcleaver"] = "cav_rupt",
                ["ws_void_torcleaver"] = "cav_colap",
                ["ws_victory_smite"] = "mon_aura",
                ["ws_leaden_salute"] = "leg_bal_star_salvo",
                ["ws_photon_apex"] = "ati_photon_rain",
                ["ws_requiescat"] = "leg_beo_dispel",
                ["ws_cataclysm"] = "nuc_big_bang",
                // Ações Táticas & Atalhos do HUD de Combate / Arena 360°
                ["action_engage"] = "skill_basic_strike",
                ["action_move"] = "passive_move_plus",
                ["action_pause"] = "ora_time_dilation",
                ["action_wait"] = "skill_haste_pulse",
                ["action_switch_unit"] = "hol_phase_swap",
                ["action_potion_bag"] = "alq_nanosoro",
                ["action_sneak_trick"] = "saq_backstab",
                ["action_utsusemi"] = "esp_utsusemi",
                ["action_high_jump"] = "lan_low_jump",
                ["action_super_jump"] = "lan_orbital_drop",
                ["action_rollback"] = "ora_rollback",
                ["action_slow_stop"] = "cro_slow",
                ["action_knockback"] = "mon_shock",
                ["action_gearswap_tp"] = "suc_focus",
                ["action_gearswap_dt"] = "skill_aegis_guard",
                ["action_gearswap_idle"] = "lum_protect",
                ["action_monk_toggle"] = "arc_08_cibermonge",
                ["action_admin_panel"] = "ora_accelerate_pulse"
            };

        public static string ResolveUniqueSkillThumbnailPath(string skillId, string arcanaFallback = null, string legendaryFallback = null)
        {
            if (!string.IsNullOrEmpty(skillId))
            {
                if (UniqueSkillIconAliasMap.TryGetValue(skillId, out var mappedName))
                    return $"Textures/UI/Skills/{mappedName}";
                return $"Textures/UI/Skills/{skillId}";
            }
            if (!string.IsNullOrEmpty(arcanaFallback)) return ResolveArcanaThumbnailPath(arcanaFallback);
            if (!string.IsNullOrEmpty(legendaryFallback)) return ResolveLegendaryThumbnailPath(legendaryFallback);
            return DefaultWhiteMockPath;
        }

        public static string ResolveArcanaThumbnailPath(string arcanaId)
        {
            if (string.IsNullOrEmpty(arcanaId)) return DefaultWhiteMockPath;
            switch (arcanaId.ToLowerInvariant())
            {
                case "sucateiro": return "Textures/UI/Skills/arc_00_sucateiro";
                case "bio_alquimista": return "Textures/UI/Skills/arc_01_bio_alquimista";
                case "luminar": return "Textures/UI/Skills/arc_02_luminar";
                case "terraformador": return "Textures/UI/Skills/arc_03_terraformador";
                case "vanguarda": return "Textures/UI/Skills/arc_04_vanguarda";
                case "emissario": return "Textures/UI/Skills/arc_05_emissario";
                case "sintetizador": return "Textures/UI/Skills/arc_06_sintetizador";
                case "lancador_orbital": return "Textures/UI/Skills/arc_07_lancador_orbital";
                case "cibermonge": return "Textures/UI/Skills/arc_08_cibermonge";
                case "psionico": return "Textures/UI/Skills/arc_09_psionico";
                case "cronomante_estelar": return "Textures/UI/Skills/arc_10_cronomante_estelar";
                case "ronin_cristal": return "Textures/UI/Skills/arc_11_ronin_cristal";
                case "saqueador": return "Textures/UI/Skills/arc_12_saqueador";
                case "cavaleiro_vazio": return "Textures/UI/Skills/arc_13_cavaleiro_vazio";
                case "oraculo_quantico": return "Textures/UI/Skills/arc_14_oraculo_quantico";
                case "arcanista_plasma": return "Textures/UI/Skills/arc_15_arcanista_plasma";
                case "atirador_fotons": return "Textures/UI/Skills/arc_16_atirador_fotons";
                case "tecela_neon": return "Textures/UI/Skills/arc_17_tecela_neon";
                case "espectro_fase": return "Textures/UI/Skills/arc_18_espectro_fase";
                case "invocador_cosmico": return "Textures/UI/Skills/arc_19_invocador_cosmico";
                case "holografico": return "Textures/UI/Skills/arc_20_holografico";
                case "nucleo_primordial": return "Textures/UI/Skills/arc_21_nucleo_primordial";
                default: return DefaultWhiteMockPath;
            }
        }

        public static string ResolveLegendaryThumbnailPath(string legendaryId)
        {
            if (string.IsNullOrEmpty(legendaryId)) return DefaultWhiteMockPath;
            switch (legendaryId.ToLowerInvariant())
            {
                case "paladina_solar": return "Textures/UI/Skills/leg_01_paladina_solar";
                case "grao_arquiteto_lamina": return "Textures/UI/Skills/leg_02_grao_arquiteto";
                case "engenheiro_balistico": return "Textures/UI/Skills/leg_03_engenheiro_balistico";
                case "inquisidor_psionico": return "Textures/UI/Skills/leg_04_inquisidor_psionico";
                case "hibrida_draconica": return "Textures/UI/Skills/leg_05_hibrida_draconica";
                case "quebradora_sistemas": return "Textures/UI/Skills/leg_06_quebradora_sistemas";
                case "mercenario_dimensional": return "Textures/UI/Skills/leg_07_mercenario_dimensional";
                case "gemeos_anomalia": return "Textures/UI/Skills/leg_08_gemeos_anomalia";
                case "corsario_estelar": return "Textures/UI/Skills/leg_09_corsario_estelar";
                default: return DefaultWhiteMockPath;
            }
        }

        private static (int row, int col, int reqLv, List<string> prereqs, string arcanaId) ResolveCoreSkillLayout(
            SkillDefinition sk,
            Dictionary<JobType, int> jobCounters)
        {
            switch (sk.Id)
            {
                case "skill_basic_strike": return (0, 0, 1, new List<string>(), "");
                case "skill_first_aid": return (0, 1, 5, new List<string>(), "");
                case "passive_jp_boost": return (1, 0, 10, new List<string>(), "");
                case "skill_revive_spark": return (1, 1, 20, new List<string> { "skill_first_aid" }, "");
                case "skill_grad_tier1": return (2, 0, 15, new List<string>(), "");
                case "skill_grad_tier2": return (2, 1, 45, new List<string> { "skill_grad_tier1" }, "");
                case "skill_grad_tier3": return (2, 2, 80, new List<string> { "skill_grad_tier2" }, "");

                case "skill_shield_bash": return (0, 0, 1, new List<string>(), "");
                case "skill_aegis_guard": return (1, 0, 15, new List<string> { "skill_shield_bash" }, "");
                case "passive_atk_up": return (1, 1, 25, new List<string>(), "");

                case "skill_flare_burst": return (0, 0, 1, new List<string>(), "");
                case "skill_volt_chain": return (1, 0, 15, new List<string> { "skill_flare_burst" }, "");
                case "passive_mag_up": return (1, 1, 25, new List<string>(), "");

                case "skill_sniper_shot": return (0, 0, 1, new List<string>(), "");
                case "passive_move_plus": return (1, 0, 20, new List<string> { "skill_sniper_shot" }, "");

                case "skill_haste_pulse": return (0, 0, 1, new List<string>(), "");
                case "passive_jump_plus": return (1, 0, 20, new List<string> { "skill_haste_pulse" }, "");

                case "skill_holy_nova": return (0, 0, 35, new List<string>(), "");
                case "passive_auto_shield": return (0, 1, 50, new List<string>(), "");

                case "skill_meteor_drop": return (0, 0, 60, new List<string>(), "");
                case "passive_ct_quick": return (0, 1, 70, new List<string>(), "");

                // Oráculo Quântico: ordem crescente Lv. 1 -> 5 -> 15 -> 25 -> 45 -> 68 -> 90
                case "ora_chrono_dart": return (1, 0, 1, new List<string>(), "oraculo_quantico");
                case "ora_echo_cast": return (1, 1, 5, new List<string> { "ora_chrono_dart" }, "oraculo_quantico");
                case "ora_time_dilation": return (2, 0, 15, new List<string> { "ora_chrono_dart" }, "oraculo_quantico");
                case "ora_stasis_prison": return (2, 1, 25, new List<string> { "ora_time_dilation" }, "oraculo_quantico");
                case "ora_accelerate_pulse": return (2, 2, 45, new List<string> { "ora_echo_cast" }, "oraculo_quantico");
                case "ora_rollback": return (3, 0, 68, new List<string> { "ora_stasis_prison" }, "oraculo_quantico");
                case "ora_temporal_collapse": return (3, 1, 90, new List<string> { "ora_stasis_prison", "ora_rollback" }, "oraculo_quantico");
            }

            jobCounters.TryGetValue(sk.OwnerJob, out int idx);
            jobCounters[sk.OwnerJob] = idx + 1;
            return (3 + (idx / 5), idx % 5, 1, new List<string>(), "");
        }

        private static void RegisterNode(SkillTreeNodeDefinition node)
        {
            _nodes.Add(node);
            _byId[node.SkillId] = node;
        }

        public static List<SkillTreeNodeDefinition> GetNodesForJob(JobType job)
        {
            EnsureInitialized();
            var list = new List<SkillTreeNodeDefinition>();
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i].JobOwner == job && string.IsNullOrEmpty(_nodes[i].LegendaryId))
                    list.Add(_nodes[i]);
            }
            list.Sort(CompareNodeLayout);
            return list;
        }

        public static List<SkillTreeNodeDefinition> GetNodesForArcanaClass(string arcanaClassId)
        {
            EnsureInitialized();
            var list = new List<SkillTreeNodeDefinition>();
            if (string.IsNullOrEmpty(arcanaClassId)) return list;
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (string.Equals(_nodes[i].ArcanaClassId, arcanaClassId, StringComparison.OrdinalIgnoreCase))
                    list.Add(_nodes[i]);
            }
            list.Sort(CompareNodeLayout);
            return list;
        }

        public static List<SkillTreeNodeDefinition> GetNodesForUnit(CombatUnitState unit)
        {
            EnsureInitialized();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<SkillTreeNodeDefinition>();

            void AddIfMatch(SkillTreeNodeDefinition n)
            {
                if (n != null && seen.Add(n.SkillId))
                    list.Add(n);
            }

            if (unit == null)
            {
                foreach (var n in _nodes) AddIfMatch(n);
                list.Sort(CompareNodeLayout);
                return list;
            }

            foreach (var n in _nodes)
            {
                bool matchesJob = string.IsNullOrEmpty(n.ArcanaClassId) && string.IsNullOrEmpty(n.LegendaryId) &&
                                  (n.JobOwner == unit.ActiveJob || n.JobOwner == unit.SecondaryJob);
                bool matchesArcana = !string.IsNullOrEmpty(n.ArcanaClassId) &&
                                     string.Equals(n.ArcanaClassId, unit.ArcanaClassId, StringComparison.OrdinalIgnoreCase);
                bool alreadyUnlocked = unit.GetSkillRank(n.SkillId) > 0;
                if (matchesJob || matchesArcana || alreadyUnlocked)
                    AddIfMatch(n);
            }

            // Garante que nós do Job ativo/secundário apareçam mesmo que tenham ArcanaClassId (ex: VoidChronomancer + ora_*)
            foreach (var n in _nodes)
            {
                if (n.JobOwner == unit.ActiveJob || n.JobOwner == unit.SecondaryJob)
                    AddIfMatch(n);
            }

            list.Sort(CompareNodeLayout);
            return list;
        }

        private static int CompareNodeLayout(SkillTreeNodeDefinition a, SkillTreeNodeDefinition b)
        {
            int c = a.RequiredLevel.CompareTo(b.RequiredLevel);
            if (c != 0) return c;
            c = a.TreeRow.CompareTo(b.TreeRow);
            if (c != 0) return c;
            c = a.TreeCol.CompareTo(b.TreeCol);
            if (c != 0) return c;
            return string.Compare(a.SkillId, b.SkillId, StringComparison.OrdinalIgnoreCase);
        }

        public static int GetRank(CombatUnitState unit, string skillId)
        {
            return unit != null ? unit.GetSkillRank(skillId) : 0;
        }

        public static float GetRankPowerMultiplier(int rank)
        {
            return rank <= 1 ? 1.0f : 1.0f + (rank - 1) * 0.15f;
        }

        public static bool CanUnlockOrUpgrade(CombatUnitState unit, string skillId, out string reason)
        {
            return CanUnlockOrUpgrade(unit, skillId, GameLanguage.BR, out reason);
        }

        public static bool CanUnlockOrUpgrade(CombatUnitState unit, string skillId, GameLanguage language, out string reason)
        {
            EnsureInitialized();
            if (unit == null)
            {
                reason = LocalizationCatalog.IsPortuguese(language) ? "Unidade inválida." : "Invalid unit.";
                return false;
            }

            var node = GetNode(skillId);
            if (node == null)
            {
                reason = LocalizationCatalog.IsPortuguese(language) ? "Habilidade desconhecida." : "Unknown skill.";
                return false;
            }

            int currentRank = GetRank(unit, skillId);
            if (currentRank >= node.MaxRank)
            {
                reason = LocalizationCatalog.Get("skills.maxed", language);
                return false;
            }

            if (unit.Level < node.RequiredLevel)
            {
                reason = LocalizationCatalog.Format("skills.req_level", language, node.RequiredLevel);
                return false;
            }

            if (node.PrerequisiteSkillIds != null)
            {
                for (int i = 0; i < node.PrerequisiteSkillIds.Count; i++)
                {
                    string prereqId = node.PrerequisiteSkillIds[i];
                    if (GetRank(unit, prereqId) < 1)
                    {
                        var preNode = GetNode(prereqId);
                        string preName = preNode != null
                            ? (LocalizationCatalog.IsPortuguese(language) ? preNode.TitlePt : preNode.TitleEn)
                            : prereqId;
                        reason = LocalizationCatalog.Format("skills.prereq_missing", language, preName);
                        return false;
                    }
                }
            }

            bool isOwnArcana = !string.IsNullOrEmpty(node.ArcanaClassId) &&
                               string.Equals(unit.ArcanaClassId, node.ArcanaClassId, StringComparison.OrdinalIgnoreCase);
            bool isLegendary = !string.IsNullOrEmpty(node.LegendaryId);

            if (!isOwnArcana && !isLegendary && !ExperienceSystem.IsJobUnlocked(unit, node.JobOwner, out string missingJob))
            {
                reason = LocalizationCatalog.IsPortuguese(language)
                    ? $"Classe bloqueada: {missingJob}"
                    : $"Job locked: {missingJob}";
                return false;
            }

            int cost = node.JpCostPerRank;
            if (cost > 0)
            {
                int pool = GetAvailableJpPool(unit, node, out _);
                if (pool < cost)
                {
                    reason = LocalizationCatalog.Format("skills.jp_cost", language, $"{cost} ({pool})") ;
                    return false;
                }
            }

            reason = currentRank == 0
                ? LocalizationCatalog.Get("skills.unlock", language)
                : LocalizationCatalog.Get("skills.upgrade", language);
            return true;
        }

        private static int GetAvailableJpPool(CombatUnitState unit, SkillTreeNodeDefinition node, out JobType poolJob)
        {
            JobType targetJob = node.JobOwner;
            poolJob = targetJob;
            var prog = unit.JobProgress?.Find(j => j.Job == targetJob);
            int progJp = prog != null ? prog.AvailableJp : 0;
            int pool = Math.Max(progJp, targetJob == unit.ActiveJob ? unit.JobPoints : 0);

            if (pool < node.JpCostPerRank && !string.IsNullOrEmpty(node.ArcanaClassId) &&
                string.Equals(unit.ArcanaClassId, node.ArcanaClassId, StringComparison.OrdinalIgnoreCase) &&
                targetJob != unit.ActiveJob)
            {
                JobType activeJob = unit.ActiveJob;
                var activeProg = unit.JobProgress?.Find(j => j.Job == activeJob);
                int activeProgJp = activeProg != null ? activeProg.AvailableJp : 0;
                int activePool = Math.Max(activeProgJp, unit.JobPoints);
                if (activePool >= node.JpCostPerRank)
                {
                    poolJob = activeJob;
                    return activePool;
                }
            }
            return pool;
        }

        public static bool TryUnlockOrUpgrade(CombatUnitState unit, string skillId, out string reason)
        {
            return TryUnlockOrUpgrade(unit, skillId, GameLanguage.BR, out reason);
        }

        public static bool TryUnlockOrUpgrade(CombatUnitState unit, string skillId, GameLanguage language, out string reason)
        {
            if (!CanUnlockOrUpgrade(unit, skillId, language, out reason))
                return false;

            var node = GetNode(skillId);
            int currentRank = GetRank(unit, skillId);
            int nextRank = currentRank + 1;

            if (node.JpCostPerRank > 0)
            {
                int pool = GetAvailableJpPool(unit, node, out JobType poolJob);
                var prog = unit.GetOrCreateJobProgress(poolJob);
                prog.AvailableJp = pool - node.JpCostPerRank;
                if (poolJob == unit.ActiveJob)
                    unit.JobPoints = prog.AvailableJp;
            }

            unit.SetSkillRank(skillId, nextRank);
            if (JobCatalog.GetSkill(skillId) != null)
                ExperienceSystem.CheckJobMastery(unit, node.JobOwner);

            if (node.Kind == SkillKind.Passive && string.IsNullOrEmpty(unit.EquippedPassiveId))
                unit.EquippedPassiveId = skillId;

            string title = LocalizationCatalog.IsPortuguese(language) ? node.TitlePt : node.TitleEn;
            reason = LocalizationCatalog.IsPortuguese(language)
                ? $"{unit.DisplayNameWithStars}: {title} (Nível {nextRank}/{node.MaxRank})!"
                : $"{unit.DisplayNameWithStars}: {title} (Rank {nextRank}/{node.MaxRank})!";
            return true;
        }

        public static string ResolveThumbnailResourcePath(string skillId, Func<string, bool> resourceExistsPredicate = null)
        {
            var node = GetNode(skillId);
            string custom = node != null ? node.ThumbnailResourcePath : null;
            if (!string.IsNullOrEmpty(custom) &&
                !string.Equals(custom, DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase) &&
                (resourceExistsPredicate == null || resourceExistsPredicate(custom)))
            {
                return custom;
            }
            return DefaultWhiteMockPath;
        }

        public static SkillTreeTooltipData GetTooltipData(
            CombatUnitState unit,
            string skillId,
            string languageCode = "pt",
            Func<string, bool> resourceExistsPredicate = null)
        {
            GameLanguage lang = string.Equals(languageCode, "en", StringComparison.OrdinalIgnoreCase)
                ? GameLanguage.EN
                : GameLanguage.BR;
            return GetTooltipData(unit, skillId, lang, resourceExistsPredicate);
        }

        public static SkillTreeTooltipData GetTooltipData(
            CombatUnitState unit,
            string skillId,
            GameLanguage language,
            Func<string, bool> resourceExistsPredicate = null)
        {
            EnsureInitialized();
            var node = GetNode(skillId);
            if (node == null) return null;

            bool isPt = LocalizationCatalog.IsPortuguese(language);
            int rank = GetRank(unit, skillId);
            bool canUpgrade = CanUnlockOrUpgrade(unit, skillId, language, out string lockReason);
            string thumb = ResolveThumbnailResourcePath(skillId, resourceExistsPredicate);

            var missingNames = new List<string>();
            if (node.PrerequisiteSkillIds != null && unit != null)
            {
                foreach (var preId in node.PrerequisiteSkillIds)
                {
                    if (GetRank(unit, preId) < 1)
                    {
                        var preNode = GetNode(preId);
                        missingNames.Add(preNode != null ? (isPt ? preNode.TitlePt : preNode.TitleEn) : preId);
                    }
                }
            }

            string category = node.Kind == SkillKind.Passive
                ? (isPt ? "Passiva" : "Passive")
                : (!string.IsNullOrEmpty(node.ArcanaClassId)
                    ? $"Arcana: {node.ArcanaClassId}"
                    : (!string.IsNullOrEmpty(node.LegendaryId) ? $"Legendary: {node.LegendaryId}" : JobCatalog.Get(node.JobOwner).Name));

            return new SkillTreeTooltipData
            {
                SkillId = node.SkillId,
                Title = isPt ? node.TitlePt : node.TitleEn,
                Description = isPt ? node.DescriptionPt : node.DescriptionEn,
                CategoryLabel = category,
                CurrentRank = rank,
                MaxRank = node.MaxRank,
                IsUnlocked = rank > 0,
                CanUpgrade = canUpgrade,
                JpCostForNextRank = rank >= node.MaxRank ? 0 : node.JpCostPerRank,
                MpCost = node.MpCost,
                RangeMin = node.RangeMin,
                RangeMax = node.RangeMax,
                Element = node.Element,
                InflictsStatus = node.InflictsStatus,
                CurrentPowerMultiplier = node.BasePowerMultiplier * GetRankPowerMultiplier(Math.Max(1, rank)),
                NextRankPowerMultiplier = node.BasePowerMultiplier * GetRankPowerMultiplier(Math.Min(node.MaxRank, rank + 1)),
                RequiredLevel = node.RequiredLevel,
                MissingPrerequisiteNames = missingNames,
                LockReason = canUpgrade ? string.Empty : lockReason,
                ThumbnailResourcePath = thumb,
                IsUsingWhiteMock = string.Equals(thumb, DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase)
            };
        }
    }
}
