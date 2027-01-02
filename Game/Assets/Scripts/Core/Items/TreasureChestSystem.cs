using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Items
{
    public enum TreasureChestKind
    {
        Common = 0, // Baú Comum (fechadinho · 1x probabilidade base)
        Super = 1   // Super Baú do Tesouro (3x probabilidade · drop 100% Chefe / 1% General)
    }

    public enum TreasureChestRewardTier
    {
        CommonLoot = 0,       // Comum: 68.9% | Super: 6.7% (materiais, minérios, consumíveis do mapa)
        Normal = 1,           // Comum: 25.0% | Super: 75.0% (3x)
        Rare = 2,             // Comum:  5.0% | Super: 15.0% (3x)
        Epic = 3,             // Comum:  1.0% | Super:  3.0% (3x)
        LegendaryJackpot = 4  // Comum:  0.1% | Super:  0.3% (3x) — Prêmio Lendário da Tela (+1/+2 Tiers!)
    }

    [Serializable]
    public sealed class TreasureChestWorldNode
    {
        public string ChestId;
        public string PlanetId;
        public string DisplayName;
        public TreasureChestKind Kind = TreasureChestKind.Common;
        public bool IsDynamicDrop;
        public string SourceEnemyName;
        public float WorldX;
        public float WorldZ;
        public float WorldY = 0.45f;
    }

    [Serializable]
    public sealed class TreasureChestOpenResult
    {
        public bool Ok;
        public string ChestId;
        public string PlanetId;
        public TreasureChestKind ChestKind = TreasureChestKind.Common;
        public string ChestDisplayName;
        public string SourceEnemyName;
        public float DropProbabilityMultiplier = 1.0f;
        public double RollValue01;
        public double BracketChancePercent;
        public TreasureChestRewardTier RolledBracket;
        public bool IsJackpot => RolledBracket == TreasureChestRewardTier.LegendaryJackpot;
        public bool IsSuperChest => ChestKind == TreasureChestKind.Super;
        public bool IsClaimed;
        public int GoldEarned;
        public int CrystalDustEarned;
        public List<RolledDropResult> DroppedItems = new List<RolledDropResult>();
        public List<RolledDropResult> OverflowItems = new List<RolledDropResult>();
        public bool HasOverflow => OverflowItems != null && OverflowItems.Count > 0;
        public string SummaryMessage;
    }

    [Serializable]
    public sealed class TreasureChestProgressState
    {
        public List<string> OpenedChestIds = new List<string>();
        public List<TreasureChestWorldNode> PendingDynamicChests = new List<TreasureChestWorldNode>();
        public int TotalChestsOpened;
        public int TotalJackpotsWon;
        public int TotalSuperChestsDropped;
        public int TotalSuperChestsOpened;

        public bool IsOpened(string chestId)
        {
            if (string.IsNullOrWhiteSpace(chestId) || OpenedChestIds == null) return false;
            string cleanId = chestId.Trim();
            for (int i = 0; i < OpenedChestIds.Count; i++)
            {
                string existing = OpenedChestIds[i];
                if (existing != null && string.Equals(existing.Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool MarkOpened(string chestId, bool wasJackpot, TreasureChestKind kind = TreasureChestKind.Common)
        {
            if (string.IsNullOrWhiteSpace(chestId)) return false;
            string cleanId = chestId.Trim();
            if (IsOpened(cleanId)) return false;
            if (OpenedChestIds == null) OpenedChestIds = new List<string>();
            OpenedChestIds.Add(cleanId);
            TotalChestsOpened++;
            if (wasJackpot) TotalJackpotsWon++;
            if (kind == TreasureChestKind.Super) TotalSuperChestsOpened++;
            RemovePendingDynamicChest(cleanId);
            return true;
        }

        public void AddPendingDynamicChest(TreasureChestWorldNode node)
        {
            if (node == null || string.IsNullOrWhiteSpace(node.ChestId)) return;
            string cleanId = node.ChestId.Trim();
            node.ChestId = cleanId;
            if (IsOpened(cleanId)) return;
            if (PendingDynamicChests == null) PendingDynamicChests = new List<TreasureChestWorldNode>();
            for (int i = 0; i < PendingDynamicChests.Count; i++)
            {
                var existing = PendingDynamicChests[i];
                if (existing != null && existing.ChestId != null &&
                    string.Equals(existing.ChestId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            PendingDynamicChests.Add(node);
            if (node.Kind == TreasureChestKind.Super)
                TotalSuperChestsDropped++;
        }

        public TreasureChestWorldNode FindPendingDynamicChest(string chestId)
        {
            if (string.IsNullOrWhiteSpace(chestId) || PendingDynamicChests == null) return null;
            string cleanId = chestId.Trim();
            for (int i = 0; i < PendingDynamicChests.Count; i++)
            {
                var existing = PendingDynamicChests[i];
                if (existing != null && existing.ChestId != null &&
                    string.Equals(existing.ChestId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                    return existing;
            }
            return null;
        }

        public bool RemovePendingDynamicChest(string chestId)
        {
            if (string.IsNullOrWhiteSpace(chestId) || PendingDynamicChests == null) return false;
            string cleanId = chestId.Trim();
            bool removed = false;
            for (int i = PendingDynamicChests.Count - 1; i >= 0; i--)
            {
                var existing = PendingDynamicChests[i];
                if (existing != null && existing.ChestId != null &&
                    string.Equals(existing.ChestId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                {
                    PendingDynamicChests.RemoveAt(i);
                    removed = true;
                }
            }
            return removed;
        }

        public List<TreasureChestWorldNode> GetPendingDynamicChestsForPlanet(string planetId)
        {
            var list = new List<TreasureChestWorldNode>();
            if (PendingDynamicChests == null) return list;
            for (int i = 0; i < PendingDynamicChests.Count; i++)
            {
                var c = PendingDynamicChests[i];
                if (c == null || IsOpened(c.ChestId)) continue;
                if (string.IsNullOrWhiteSpace(planetId) ||
                    string.Equals(c.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    list.Add(c);
            }
            return list;
        }

        public void ResetOpenedForRespawn()
        {
            OpenedChestIds?.Clear();
        }
    }

    public sealed class PlanetChestLootTable
    {
        public string PlanetId;
        public List<string> LegendaryJackpotItems = new List<string>(); // 0.1% (+1/+2 Tiers acima da Tier do mapa!)
        public List<string> EpicItems = new List<string>();             // 1.0%
        public List<string> RareItems = new List<string>();             // 5.0%
        public List<string> NormalItems = new List<string>();           // 25.0%
        public List<string> CommonLootItems = new List<string>();       // 68.9% (resto)
    }

    /// <summary>
    /// Sistema Oficial de Baús do Tesouro (Mesma lógica de Loot de Combate, porém sem luta!):
    /// - Pode dropar QUALQUER item disponível no mapa/planeta atual
    /// - Todo mapa possui itens +FORTES que a Tier atual do planeta no Prêmio Lendário da Tela!
    /// - Probabilidades oficiais exatas:
    ///     0.1%  (0.001) -> Prêmio Lendário da Tela (Over-Tier Jackpot!)
    ///     1.0%  (0.010) -> Épico
    ///     5.0%  (0.050) -> Raro
    ///     25.0% (0.250) -> Normal
    ///     68.9% (resto) -> Loot Comum (materiais, minérios, poções, ouro & Pó de Estrela)
    /// </summary>
    public static class TreasureChestCatalog
    {
        public const double LegendaryJackpotChance = 0.001; // Baú Comum: 0.1%  | Super Baú (3x): 0.3%
        public const double EpicChance = 0.01;              // Baú Comum: 1.0%  | Super Baú (3x): 3.0%
        public const double RareChance = 0.05;              // Baú Comum: 5.0%  | Super Baú (3x): 15.0%
        public const double NormalChance = 0.25;            // Baú Comum: 25.0% | Super Baú (3x): 75.0%
        // Restante: Comum = 68.9% | Super Baú = 6.7% -> CommonLoot

        // Regras Oficiais do Super Baú do Tesouro (Regra do Diretor):
        public const double SuperChestProbabilityMultiplier = 3.0; // Triplo exato da probabilidade do Baú Comum!
        public const double SuperChestBossDropChance = 1.00;       // 100% de chance ao matar Chefe (UniqueBoss)
        public const double SuperChestGeneralDropChance = 0.01;    // 1% de chance ao matar General

        // Modelo 3D do baú comum fechado / aberto. O Super Baú NÃO tem modelo aberto — não inventar um.
        public const string CommonClosedChestModelName = "treasure_chest_anu";
        public const string CommonOpenChestModelName = "treasure_chest_anu_open";

        public static bool HasDedicatedOpenWorldModel(TreasureChestKind kind)
        {
            return kind != TreasureChestKind.Super;
        }

        private static int _dynamicDropSequence;

        private static readonly Dictionary<string, PlanetChestLootTable> PlanetTables =
            new Dictionary<string, PlanetChestLootTable>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, List<TreasureChestWorldNode>> WorldChestsByPlanet =
            new Dictionary<string, List<TreasureChestWorldNode>>(StringComparer.OrdinalIgnoreCase);

        private static bool _initialized;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            PlanetTables.Clear();
            WorldChestsByPlanet.Clear();

            MonsterBestiaryCodex.EnsureInitialized();

            // 1. Monta tabelas de Baú para TODOS os 11 planetas oficiais com Prêmios Lendários (+1/+2 Tiers acima do mapa!)
            RegisterPlanetTable("planet_terra_verde",
                jackpotOverTier: new[] { "eq_t3_hv_basalto", "eq_t3_lt_lamina_luz", "ring_prot_t3", "neck_skill_holy_nova_t3" },
                epicItems:       new[] { "eq_t2_md_vanguarda", "ring_prot_t2", "neck_ter_spore_mist_t2", "pot_vital_regen" },
                rareItems:       new[] { "ring_dex_t2", "pot_haste_t1", "item_medkit", "neck_ati_focused_shot_t2" },
                normalItems:     new[] { "eq_t1_lt_espectro", "ring_sta_t1", "neck_suc_rush_t1", "eq_t1_md_explorador" },
                commonItems:     new[] { "drop_slime", "ore_iron", "pot_heal", "seed_turnip", "item_animal_feed", "item_fertilizer" });

            RegisterPlanetTable("planet_khardun",
                jackpotOverTier: new[] { "w1m_t4_lamina_supernova", "eq_t4_hv_tita_solar", "ring_prot_t4", "neck_leg_orl_armor_shatter_t4" },
                epicItems:       new[] { "eq_t3_hv_basalto", "ring_prot_t3", "neck_leg_orl_armor_shatter_t3" },
                rareItems:       new[] { "eq_t2_hv_colosso", "eq_t2_hv_aegis", "ring_str_t2", "neck_van_break_armor_t2", "neck_skill_shield_bash_t2" },
                normalItems:     new[] { "eq_t1_md_explorador", "neck_skill_basic_strike_t1", "pot_iron_t1", "pot_heal_high" },
                commonItems:     new[] { "ore_iron", "ore_crystal", "pot_heal", "item_medkit" });

            RegisterPlanetTable("planet_oceania",
                jackpotOverTier: new[] { "w2r_t4_cajado_arcano_lendario", "eq_t4_md_constelacao", "ring_int_t4", "neck_leg_pal_nova_t4" },
                epicItems:       new[] { "eq_t3_lt_lamina_luz", "ring_int_t3", "neck_leg_pal_nova_t3" },
                rareItems:       new[] { "eq_t2_lt_plasma", "ring_dex_t2", "ring_int_t2", "neck_ter_tidal_t2", "neck_lum_restore_t2" },
                normalItems:     new[] { "pot_arcane_t1", "pot_crit_t1", "eq_t1_lt_arcano", "ring_int_t1" },
                commonItems:     new[] { "drop_slime", "ore_crystal", "seed_moonwheat", "pot_heal" });

            RegisterPlanetTable("planet_ferrum",
                jackpotOverTier: new[] { "w2m_t4_alabarda_solar", "eq_t4_hv_santuario", "ring_str_t4", "neck_leg_mus_seal_t4" },
                epicItems:       new[] { "eq_t3_hv_fortaleza", "ring_str_t3", "neck_leg_mus_seal_t3", "neck_ati_armor_pierce_t3" },
                rareItems:       new[] { "eq_t2_md_cronos", "ring_str_t2", "neck_alq_acid_flask_t2", "pot_fury_t2", "pot_oblivion" },
                normalItems:     new[] { "pot_fury_t1", "pot_panacea", "item_warp_fuel", "eq_t2_hv_colosso" },
                commonItems:     new[] { "ore_iron", "drop_magma", "ore_meteor", "pot_heal_high" });

            RegisterPlanetTable("planet_cristal",
                jackpotOverTier: new[] { "wpn_ultra_meialua_runica", "eq_t5_md_espiral", "ring_prot_t5", "neck_leg_mel_system_crash_t5" },
                epicItems:       new[] { "w2r_t4_cajado_arcano_lendario", "eq_t4_md_constelacao", "neck_leg_mel_system_crash_t4" },
                rareItems:       new[] { "eq_t3_lt_nebulosa", "eq_t3_md_horizonte", "ring_prot_t3", "neck_ora_chrono_dart_t3", "neck_cav_abis_t3", "pot_oblivion" },
                normalItems:     new[] { "ring_prot_t2", "neck_skill_species_prism_shard_t2", "pot_arcane_t2", "pot_heal_high" },
                commonItems:     new[] { "ore_crystal", "drop_void", "pot_ct", "pot_heal" });

            RegisterPlanetTable("planet_vulcan",
                jackpotOverTier: new[] { "wpn_ultra_espada_lira", "eq_t5_hv_leviata", "ring_str_t5", "neck_arc_flare_t5" },
                epicItems:       new[] { "w2m_t4_espada_solar_2m", "w1m_t4_lamina_supernova", "eq_t4_hv_tita_solar", "eq_t4_lt_supernova", "ring_prot_t4" },
                rareItems:       new[] { "eq_t3_hv_basalto", "ring_str_t3", "neck_arc_fire_t3", "neck_skill_flare_burst_t3", "neck_arc_flare_t4" },
                normalItems:     new[] { "pot_phoenix_serum", "pot_aegis_t2", "pot_fury_t2", "pot_ct" },
                commonItems:     new[] { "drop_magma", "ore_meteor", "seed_solarpepper", "pot_heal_high" });

            RegisterPlanetTable("planet_duna",
                jackpotOverTier: new[] { "eq_t6_md_soberano", "ring_prot_t6", "wpn_ultra_foice_ampulheta", "neck_leg_beo_shock_t6" },
                epicItems:       new[] { "eq_t5_md_espiral", "ring_int_t5", "neck_leg_beo_shock_t5" },
                rareItems:       new[] { "w2m_t4_alabarda_solar", "eq_t4_md_equilibrio", "eq_t4_lt_eclipse", "ring_int_t4", "neck_psi_petrify_t4" },
                normalItems:     new[] { "ring_dex_t3", "neck_skill_species_void_rift_t3", "pot_crit_t1", "pot_ct" },
                commonItems:     new[] { "drop_void", "ore_meteor", "ore_iron", "pot_heal_high" });

            RegisterPlanetTable("planet_vyr",
                jackpotOverTier: new[] { "eq_t6_lt_luz_zero", "ring_dex_t6", "wpn_ultra_leques_eclipse", "neck_leg_rei_solar_breath_t6" },
                epicItems:       new[] { "wpn_ultra_meialua_runica", "eq_t5_lt_taquion", "eq_t5_hv_leviata", "ring_sta_t5", "neck_leg_rei_solar_breath_t5" },
                rareItems:       new[] { "luv_t4_manoplas_ouro_solar", "eq_t4_hv_santuario", "ring_dex_t4", "neck_alq_panacea_nova_t4" },
                normalItems:     new[] { "pot_supreme_anu", "pot_panacea", "pot_haste_t1", "pot_vital_regen" },
                commonItems:     new[] { "drop_slime", "ore_crystal", "pot_heal_high", "item_fertilizer" });

            RegisterPlanetTable("planet_fenda",
                jackpotOverTier: new[] { "eq_t6_hv_deus_muralha", "eq_ultra_escudo_nacar", "ring_prot_t6", "neck_leg_bal_barrage_t6" },
                epicItems:       new[] { "eq_t6_md_soberano", "ring_dex_t6", "wpn_ultra_espada_lira", "wpn_ultra_foice_ampulheta" },
                rareItems:       new[] { "eq_t5_hv_monolito", "eq_t5_lt_vazio_puro", "ring_str_t5", "neck_cro_gravity_t5", "neck_ora_temporal_collapse_t5" },
                normalItems:     new[] { "eq_t4_md_constelacao", "neck_saq_steal_gear_t4", "pot_supreme_anu" },
                commonItems:     new[] { "drop_void", "ore_meteor", "item_warp_fuel", "pot_heal_high" });

            RegisterPlanetTable("planet_eclipse",
                jackpotOverTier: new[] { "eq_t6_hv_coracao_anu", "eq_t6_lt_oraculo_sup", "ring_int_t6", "neck_leg_cld_omnislash_t6" },
                epicItems:       new[] { "eq_t6_hv_deus_muralha", "eq_t6_lt_luz_zero", "ring_prot_t6", "ring_str_t6", "neck_leg_gem_eclipse_t6" },
                rareItems:       new[] { "eq_ultra_escudo_nacar", "wpn_ultra_foice_abissal", "eq_t5_md_infinito", "ring_int_t5", "neck_cav_colap_t5", "neck_psi_drain_t5" },
                normalItems:     new[] { "pot_supreme_anu", "pot_reflect_veil", "pot_phoenix_serum", "pot_mana_rare" },
                commonItems:     new[] { "drop_void", "ore_crystal", "ore_meteor", "pot_heal_high" });

            RegisterPlanetTable("planet_anu_core",
                jackpotOverTier: new[] { "eq_t6_md_borboleta", "eq_t6_hv_coracao_anu", "ring_prot_t6", "neck_skill_grad_tier3_t6" },
                epicItems:       new[] { "eq_t6_lt_oraculo_sup", "ring_sta_t6", "ring_int_t6", "neck_nuc_big_bang_t6", "neck_leg_orl_trinity_blade_t6" },
                rareItems:       new[] { "eq_t5_md_infinito", "neck_ora_rollback_t5", "wpn_ultra_espada_lira", "eq_ultra_escudo_nacar" },
                normalItems:     new[] { "pot_supreme_anu", "pot_mana_rare", "pot_phoenix_serum", "pot_reflect_veil" },
                commonItems:     new[] { "ore_crystal", "ore_meteor", "drop_void", "pot_heal_high" });

            RegisterPlanetTable("planet_secret_aether",
                jackpotOverTier: new[] { "eq_t6_lt_oraculo_sup", "eq_t6_md_soberano", "ring_int_t6", "ring_prot_t6" },
                epicItems:       new[] { "eq_t5_md_infinito", "eq_t5_md_espiral", "ring_int_t5", "wpn_ultra_meialua_runica" },
                rareItems:       new[] { "eq_t4_md_constelacao", "eq_t4_md_equilibrio", "ring_int_t4", "ring_prot_t4", "neck_ora_chrono_dart_t3" },
                normalItems:     new[] { "pot_supreme_anu", "pot_phoenix_serum", "pot_mana_rare", "pot_reflect_veil" },
                commonItems:     new[] { "ore_crystal", "drop_void", "ore_meteor", "pot_heal_high" });

            // 2. Mescla automaticamente qualquer item extra presente nos monstros do planeta no pool do Baú!
            foreach (var kv in PlanetTables)
            {
                var summary = MonsterBestiaryCodex.GetPlanetSummary(kv.Key);
                if (summary == null) continue;
                foreach (var m in summary.Monsters)
                {
                    if (m.Drops == null) continue;
                    foreach (var d in m.Drops)
                    {
                        var def = ItemCatalog.Get(d.ItemId);
                        if (def == null) continue;
                        if (BossUniqueItemRules.IsBossExclusive(def)) continue; // Exclusivos de Chefe NUNCA entram em baús comuns de mapa
                        if (def.IsStoryBound || HistoricalItemRules.IsProtected(def)) continue; // Itens históricos, Pets e Armas Únicas protegidas NUNCA entram em baús comuns
                        if (def.Category != ItemCategory.Equipment)
                            AddUnique(kv.Value.CommonLootItems, d.ItemId);
                        else
                        {
                            int rt = (int)def.RarityTier;
                            if (rt <= 1) AddUnique(kv.Value.NormalItems, d.ItemId);
                            else if (rt == 2) AddUnique(kv.Value.RareItems, d.ItemId);
                            else if (rt == 3 || rt == 4) AddUnique(kv.Value.EpicItems, d.ItemId);
                            else AddUnique(kv.Value.LegendaryJackpotItems, d.ItemId);
                        }
                    }
                }
            }

            // 2b. Adiciona Gemas Oficiais (T1..T6) às tabelas dos Baús de acordo com a progressão de cada planeta!
            InjectGemsIntoPlanetChestTables();

            // 2c. Garante cobertura 100% de todas as 36 Armaduras, 30 Anéis, Armas/Escudos e Colares 6 Tiers nos Baús dos 11 planetas!
            SixTierLootAndShopCatalog.InjectFullSixTierGearIntoPlanetChests(PlanetTables);

            // 3. Posiciona 3 Baús de Tesouro por planeta (em metros Unity) prontos para o modelo 3D Plug & Play
            foreach (string pid in PlanetTables.Keys)
            {
                if (string.Equals(pid, "planet_khardun", StringComparison.OrdinalIgnoreCase))
                {
                    WorldChestsByPlanet[pid] = new List<TreasureChestWorldNode>
                    {
                        new TreasureChestWorldNode { ChestId = "chest_khardun_01_wreckage", PlanetId = pid, DisplayName = "Baú de Suprimentos da Nave", WorldX = -6.5f, WorldZ = -11.0f, WorldY = 0.45f },
                        new TreasureChestWorldNode { ChestId = "chest_khardun_02_canyon",   PlanetId = pid, DisplayName = "Baú Escondido da Horda",    WorldX = 7.2f,  WorldZ = 4.5f,   WorldY = 0.45f },
                        new TreasureChestWorldNode { ChestId = "chest_khardun_03_cavern",   PlanetId = pid, DisplayName = "Baú Ancestral da Caverna",  WorldX = -7.8f, WorldZ = -1.5f,  WorldY = 0.45f }
                    };
                }
                else if (string.Equals(pid, "planet_secret_aether", StringComparison.OrdinalIgnoreCase))
                {
                    WorldChestsByPlanet[pid] = new List<TreasureChestWorldNode>
                    {
                        new TreasureChestWorldNode { ChestId = "chest_planet_secret_aether_01", PlanetId = pid, DisplayName = "Baú do Santuário do Éter (Norte)", WorldX = 8.5f,   WorldZ = 7.5f,   WorldY = 0.45f },
                        new TreasureChestWorldNode { ChestId = "chest_planet_secret_aether_02", PlanetId = pid, DisplayName = "Baú do Santuário do Éter (Oeste)", WorldX = -10.5f, WorldZ = 2.0f,   WorldY = 0.45f },
                        new TreasureChestWorldNode { ChestId = "chest_planet_secret_aether_03", PlanetId = pid, DisplayName = "Baú do Santuário do Éter (Sul)",   WorldX = 6.0f,   WorldZ = -10.5f, WorldY = 0.45f }
                    };
                }
                else
                {
                    WorldChestsByPlanet[pid] = new List<TreasureChestWorldNode>
                    {
                        new TreasureChestWorldNode { ChestId = $"chest_{pid}_01", PlanetId = pid, DisplayName = "Baú do Tesouro (Norte)", WorldX = 8.5f,   WorldZ = 7.5f,   WorldY = 0.45f },
                        new TreasureChestWorldNode { ChestId = $"chest_{pid}_02", PlanetId = pid, DisplayName = "Baú do Tesouro (Oeste)", WorldX = -10.5f, WorldZ = 2.0f,   WorldY = 0.45f },
                        new TreasureChestWorldNode { ChestId = $"chest_{pid}_03", PlanetId = pid, DisplayName = "Baú do Tesouro (Sul)",   WorldX = 6.0f,   WorldZ = -10.5f, WorldY = 0.45f }
                    };
                }
            }
        }

        public static PlanetChestLootTable GetTableForPlanet(string planetId)
        {
            EnsureInitialized();
            if (!string.IsNullOrWhiteSpace(planetId) && PlanetTables.TryGetValue(planetId, out var t))
                return t;
            return PlanetTables["planet_terra_verde"];
        }

        public static List<TreasureChestWorldNode> GetChestsForPlanet(string planetId)
        {
            EnsureInitialized();
            if (!string.IsNullOrWhiteSpace(planetId) && WorldChestsByPlanet.TryGetValue(planetId, out var list))
                return list;
            return WorldChestsByPlanet["planet_terra_verde"];
        }

        public static TreasureChestWorldNode FindNearestUnopenedChest(
            string planetId,
            TreasureChestProgressState progress,
            float heroWorldX,
            float heroWorldZ,
            float maxRadius = 3.2f)
        {
            var chests = GetChestsForPlanet(planetId);
            TreasureChestWorldNode best = null;
            float bestDistSq = maxRadius * maxRadius;

            void ConsiderList(List<TreasureChestWorldNode> list)
            {
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    var c = list[i];
                    if (c == null) continue;
                    if (progress != null && progress.IsOpened(c.ChestId)) continue;
                    float dx = heroWorldX - c.WorldX;
                    float dz = heroWorldZ - c.WorldZ;
                    float d2 = dx * dx + dz * dz;
                    if (d2 <= bestDistSq)
                    {
                        bestDistSq = d2;
                        best = c;
                    }
                }
            }

            ConsiderList(chests);
            if (progress != null)
                ConsiderList(progress.GetPendingDynamicChestsForPlanet(planetId));

            return best;
        }

        public static TreasureChestWorldNode FindChestNodeById(
            string chestId,
            string planetId,
            TreasureChestProgressState progress)
        {
            if (string.IsNullOrWhiteSpace(chestId)) return null;
            EnsureInitialized();
            string cleanChestId = chestId.Trim();
            string cleanPlanetId = string.IsNullOrWhiteSpace(planetId) ? null : planetId.Trim();

            var dyn = progress?.FindPendingDynamicChest(cleanChestId);
            if (dyn != null &&
                (cleanPlanetId == null ||
                 string.Equals(dyn.PlanetId?.Trim(), cleanPlanetId, StringComparison.OrdinalIgnoreCase)))
            {
                return dyn;
            }

            List<TreasureChestWorldNode> list;
            if (cleanPlanetId != null)
            {
                if (!WorldChestsByPlanet.TryGetValue(cleanPlanetId, out list) || list == null)
                    return null;
            }
            else
            {
                list = GetChestsForPlanet(null);
            }

            for (int i = 0; i < list.Count; i++)
            {
                var node = list[i];
                if (node != null && node.ChestId != null &&
                    string.Equals(node.ChestId.Trim(), cleanChestId, StringComparison.OrdinalIgnoreCase))
                    return node;
            }
            return null;
        }

        public static double GetSuperChestDropChance(MonsterCombatRank rank)
        {
            switch (rank)
            {
                case MonsterCombatRank.UniqueBoss: return SuperChestBossDropChance;    // 100%
                case MonsterCombatRank.General:    return SuperChestGeneralDropChance; // 1%
                default:                           return 0.0;
            }
        }

        /// <summary>
        /// Rola o drop de um Super Baú do Tesouro ao derrotar um inimigo:
        /// - Chefe (UniqueBoss): 100% de chance garantida!
        /// - General: 1% de chance!
        /// - Soldado comum: 0%.
        /// </summary>
        public static bool TryRollSuperChestDrop(
            MonsterCombatRank rank,
            string planetId,
            string defeatedEnemyName,
            float worldX,
            float worldZ,
            Random rng,
            out TreasureChestWorldNode spawnedChest,
            double? deterministicRoll01 = null)
        {
            spawnedChest = null;
            double chance = GetSuperChestDropChance(rank);
            if (chance <= 0.0) return false;

            double roll = deterministicRoll01.HasValue
                ? deterministicRoll01.Value
                : (rng ?? new Random()).NextDouble();
            if (double.IsNaN(roll) || double.IsInfinity(roll))
                roll = 0.9999999;
            roll = Math.Max(0.0, Math.Min(0.9999999, roll));

            if (chance < 1.0 && roll >= chance)
                return false;

            _dynamicDropSequence++;
            string safePlanet = string.IsNullOrWhiteSpace(planetId) ? "planet_terra_verde" : planetId;
            string safeEnemy = string.IsNullOrWhiteSpace(defeatedEnemyName)
                ? (rank == MonsterCombatRank.UniqueBoss ? "Chefe" : "General")
                : defeatedEnemyName;
            string displayEnemy = StripTrailingParentheticalSuffix(safeEnemy);
            if (string.IsNullOrWhiteSpace(displayEnemy))
                displayEnemy = safeEnemy;

            spawnedChest = new TreasureChestWorldNode
            {
                ChestId = $"super_chest_{safePlanet}_{DateTime.UtcNow.Ticks}_{_dynamicDropSequence}",
                PlanetId = safePlanet,
                DisplayName = $"Super Baú — {displayEnemy}",
                Kind = TreasureChestKind.Super,
                IsDynamicDrop = true,
                SourceEnemyName = safeEnemy,
                WorldX = worldX,
                WorldZ = worldZ,
                WorldY = 0.45f
            };
            return true;
        }

        public static double GetEffectiveProbabilityMultiplier(TreasureChestKind kind)
            => kind == TreasureChestKind.Super ? SuperChestProbabilityMultiplier : 1.0;

        /// <summary>
        /// Retorna o percentual exato da faixa de recompensa para o tipo de baú informado.
        /// Comum: 0.1% / 1.0% / 5.0% / 25.0% / 68.9%.
        /// Super (3x): 0.3% / 3.0% / 15.0% / 75.0% / 6.7%.
        /// </summary>
        public static double GetBracketChancePercent(TreasureChestRewardTier bracket, TreasureChestKind kind)
        {
            bool isSuper = kind == TreasureChestKind.Super;
            switch (bracket)
            {
                case TreasureChestRewardTier.LegendaryJackpot: return isSuper ? 0.3 : 0.1;
                case TreasureChestRewardTier.Epic:             return isSuper ? 3.0 : 1.0;
                case TreasureChestRewardTier.Rare:             return isSuper ? 15.0 : 5.0;
                case TreasureChestRewardTier.Normal:           return isSuper ? 75.0 : 25.0;
                default:                                       return isSuper ? 6.7 : 68.9;
            }
        }

        /// <summary>
        /// Rola exatamente as faixas oficiais de Baú do Tesouro (Baú Comum 1x):
        /// - 0.1%  (0.000 .. 0.001) -> Prêmio Lendário da Tela (+1/+2 Tiers acima do planeta!)
        /// - 1.0%  (0.001 .. 0.011) -> Épico
        /// - 5.0%  (0.011 .. 0.061) -> Raro
        /// - 25.0% (0.061 .. 0.311) -> Normal
        /// - 68.9% (0.311 .. 1.000) -> Loot Comum
        /// </summary>
        public static TreasureChestRewardTier RollRewardBracket(double unitRoll01)
            => RollRewardBracket(unitRoll01, TreasureChestKind.Common);

        /// <summary>
        /// Rola as faixas oficiais aplicando 1x no Baú Comum ou 3x (TRIPLO) no Super Baú do Tesouro:
        /// - Super Baú (3x): 0.3% Lendário | 3.0% Épico | 15.0% Raro | 75.0% Normal | 6.7% Loot Comum.
        /// </summary>
        public static TreasureChestRewardTier RollRewardBracket(double unitRoll01, TreasureChestKind kind)
        {
            if (double.IsNaN(unitRoll01) || double.IsInfinity(unitRoll01))
                throw new ArgumentOutOfRangeException(nameof(unitRoll01), unitRoll01, "Valor de rolagem deve ser finito.");

            double mult = GetEffectiveProbabilityMultiplier(kind);
            double jackpotP = LegendaryJackpotChance * mult;
            double epicP = EpicChance * mult;
            double rareP = RareChance * mult;
            double normalP = NormalChance * mult;

            double r = Math.Max(0.0, Math.Min(0.9999999, unitRoll01));
            if (r < jackpotP)
                return TreasureChestRewardTier.LegendaryJackpot;
            if (r < jackpotP + epicP)
                return TreasureChestRewardTier.Epic;
            if (r < jackpotP + epicP + rareP)
                return TreasureChestRewardTier.Rare;
            if (r < jackpotP + epicP + rareP + normalP)
                return TreasureChestRewardTier.Normal;
            return TreasureChestRewardTier.CommonLoot;
        }

        public static TreasureChestOpenResult RollChestContents(
            string chestId,
            string planetId,
            Random rng,
            int planetDangerLevel = 1,
            TreasureChestKind chestKind = TreasureChestKind.Common,
            string displayName = null)
            => RollChestContents(chestId, planetId, rng, planetDangerLevel, chestKind, displayName, null);

        public static TreasureChestOpenResult RollChestContents(
            string chestId,
            string planetId,
            Random rng,
            int planetDangerLevel,
            TreasureChestKind chestKind,
            string displayName,
            string sourceEnemyName)
        {
            EnsureInitialized();
            var safeRng = rng ?? new Random();
            var table = GetTableForPlanet(planetId);
            double roll = safeRng.NextDouble();
            var bracket = RollRewardBracket(roll, chestKind);
            double bracketChancePercent = GetBracketChancePercent(bracket, chestKind);
            bool isSuper = chestKind == TreasureChestKind.Super;
            float superCurrencyMult = isSuper ? 2.5f : 1.0f;
            int safeDanger = Math.Max(1, Math.Min(1000, planetDangerLevel));

            float goldBracketMult;
            float dustBracketMult;
            switch (bracket)
            {
                case TreasureChestRewardTier.LegendaryJackpot:
                    goldBracketMult = 6.0f;
                    dustBracketMult = 5.0f;
                    break;
                case TreasureChestRewardTier.Epic:
                    goldBracketMult = 3.0f;
                    dustBracketMult = 2.0f;
                    break;
                case TreasureChestRewardTier.Rare:
                    goldBracketMult = 1.6f;
                    dustBracketMult = 1.5f;
                    break;
                case TreasureChestRewardTier.Normal:
                    goldBracketMult = 1.15f;
                    dustBracketMult = 1.1f;
                    break;
                default:
                    goldBracketMult = 1.0f;
                    dustBracketMult = 1.0f;
                    break;
            }

            float baseGold = (45 + safeDanger * 35) * goldBracketMult;
            float baseDust = (12 + safeDanger * 8) * dustBracketMult;

            var result = new TreasureChestOpenResult
            {
                Ok = true,
                ChestId = chestId,
                PlanetId = table.PlanetId,
                ChestKind = chestKind,
                ChestDisplayName = string.IsNullOrWhiteSpace(displayName)
                    ? (isSuper ? "Super Baú do Tesouro" : "Baú do Tesouro")
                    : displayName,
                SourceEnemyName = string.IsNullOrWhiteSpace(sourceEnemyName) ? null : sourceEnemyName,
                DropProbabilityMultiplier = (float)GetEffectiveProbabilityMultiplier(chestKind),
                RollValue01 = roll,
                BracketChancePercent = bracketChancePercent,
                RolledBracket = bracket,
                GoldEarned = Math.Max(1, (int)Math.Round(baseGold * superCurrencyMult)),
                CrystalDustEarned = Math.Max(1, (int)Math.Round(baseDust * superCurrencyMult))
            };

            List<string> sourcePool;
            switch (bracket)
            {
                case TreasureChestRewardTier.LegendaryJackpot:
                    sourcePool = table.LegendaryJackpotItems;
                    break;
                case TreasureChestRewardTier.Epic:
                    sourcePool = table.EpicItems;
                    break;
                case TreasureChestRewardTier.Rare:
                    sourcePool = table.RareItems;
                    break;
                case TreasureChestRewardTier.Normal:
                    sourcePool = table.NormalItems;
                    break;
                default:
                    sourcePool = table.CommonLootItems;
                    break;
            }

            bool fellBackToCommonPool = false;
            if (sourcePool == null || sourcePool.Count == 0)
            {
                sourcePool = table.CommonLootItems;
                fellBackToCommonPool = true;
            }

            var rolledIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string primaryItemId = PickItemIdPreferDistinct(sourcePool, rolledIds, safeRng);
            ItemDefinition primaryDef = null;
            int primaryQty = 1;
            if (!string.IsNullOrWhiteSpace(primaryItemId))
            {
                primaryDef = ItemCatalog.Get(primaryItemId);
                primaryQty = (bracket == TreasureChestRewardTier.CommonLoot && (primaryDef == null || primaryDef.MaxStack > 1))
                    ? safeRng.Next(1, 4)
                    : 1;

                EquipmentRarityTier primaryRarity;
                if (primaryDef != null && primaryDef.Category == ItemCategory.Equipment)
                    primaryRarity = primaryDef.RarityTier;
                else if (fellBackToCommonPool)
                    primaryRarity = primaryDef != null ? primaryDef.RarityTier : EquipmentRarityTier.Normal;
                else
                    primaryRarity = MapBracketToEquipmentRarity(bracket);

                rolledIds.Add(primaryItemId);
                result.DroppedItems.Add(new RolledDropResult
                {
                    ItemId = primaryItemId,
                    Quantity = primaryQty,
                    RarityTier = primaryRarity
                });
            }

            // Super Baú concede 1 rolagem secundária extra de Equipamento/Gema (Raro 35% ou Normal 65%)
            if (isSuper)
            {
                bool preferRare = safeRng.NextDouble() < 0.35;
                List<string> secondaryPool;
                EquipmentRarityTier secondaryFallbackTier;
                if (preferRare && table.RareItems != null && table.RareItems.Count > 0)
                {
                    secondaryPool = table.RareItems;
                    secondaryFallbackTier = EquipmentRarityTier.Rare;
                }
                else if (table.NormalItems != null && table.NormalItems.Count > 0)
                {
                    secondaryPool = table.NormalItems;
                    secondaryFallbackTier = EquipmentRarityTier.Normal;
                }
                else
                {
                    secondaryPool = table.RareItems;
                    secondaryFallbackTier = EquipmentRarityTier.Rare;
                }

                string secId = PickItemIdPreferDistinct(secondaryPool, rolledIds, safeRng);
                AddOrMergeDrop(result.DroppedItems, rolledIds, secId, 1, secondaryFallbackTier);
            }

            // Sempre adiciona 1 material/consumível extra do mapa (sensação generosa de abrir baú!)
            if (table.CommonLootItems != null && table.CommonLootItems.Count > 0)
            {
                string bonusId = PickItemIdPreferDistinct(table.CommonLootItems, rolledIds, safeRng);
                var bonusDef = !string.IsNullOrWhiteSpace(bonusId) ? ItemCatalog.Get(bonusId) : null;
                int bonusQty = (bonusDef == null || bonusDef.MaxStack > 1)
                    ? (isSuper ? safeRng.Next(2, 5) : safeRng.Next(1, 3))
                    : 1;
                AddOrMergeDrop(result.DroppedItems, rolledIds, bonusId, bonusQty, EquipmentRarityTier.Normal);
            }

            string itemName = primaryDef != null ? primaryDef.Name : (primaryItemId ?? "Tesouro");
            string prefix = isSuper
                ? (bracket == TreasureChestRewardTier.CommonLoot ? "SUPER BAÚ" : "SUPER BAÚ (3x)")
                : "BAÚ";
            string pctText = bracketChancePercent.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') + "%";

            result.SummaryMessage = bracket switch
            {
                TreasureChestRewardTier.LegendaryJackpot => $"JACKPOT LENDÁRIO ({pctText})! {prefix} concedeu [{itemName}] + {result.GoldEarned:N0} SOB + {result.CrystalDustEarned:N0} Pó de Estrela!",
                TreasureChestRewardTier.Epic             => $"TESOURO ÉPICO ({pctText})! {prefix} concedeu [{itemName}] + {result.GoldEarned:N0} SOB + {result.CrystalDustEarned:N0} Pó de Estrela!",
                TreasureChestRewardTier.Rare             => $"TESOURO RARO ({pctText})! {prefix} concedeu [{itemName}] + {result.GoldEarned:N0} SOB + {result.CrystalDustEarned:N0} Pó de Estrela!",
                TreasureChestRewardTier.Normal           => $"{prefix} DO TESOURO ({pctText})! Você obteve [{itemName}] + {result.GoldEarned:N0} SOB + {result.CrystalDustEarned:N0} Pó de Estrela!",
                _                                        => $"{prefix} ABERTO (Loot Comum, {pctText})! Você obteve {primaryQty}x {itemName} + {result.GoldEarned:N0} SOB + {result.CrystalDustEarned:N0} Pó de Estrela!"
            };

            return result;
        }

        private static string StripTrailingParentheticalSuffix(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim();
            while (s.EndsWith(")", StringComparison.Ordinal))
            {
                int openIdx = s.LastIndexOf('(');
                if (openIdx <= 0) break;
                string head = s.Substring(0, openIdx).TrimEnd();
                if (head.Length == 0) break;
                s = head;
            }
            return s;
        }

        private static string PickItemIdPreferDistinct(List<string> pool, HashSet<string> rolledIds, Random rng)
        {
            if (pool == null || pool.Count == 0) return null;
            int start = rng.Next(pool.Count);
            string firstNonEmpty = null;
            for (int offset = 0; offset < pool.Count; offset++)
            {
                string candidate = pool[(start + offset) % pool.Count];
                if (string.IsNullOrWhiteSpace(candidate)) continue;
                if (firstNonEmpty == null) firstNonEmpty = candidate;
                if (!rolledIds.Contains(candidate))
                    return candidate;
            }
            return firstNonEmpty;
        }

        private static void AddOrMergeDrop(
            List<RolledDropResult> drops,
            HashSet<string> rolledIds,
            string itemId,
            int quantity,
            EquipmentRarityTier fallbackRarity)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0) return;

            var def = ItemCatalog.Get(itemId);
            bool nonStackable = def != null && def.MaxStack <= 1;

            if (!rolledIds.Add(itemId))
            {
                if (nonStackable)
                    return;

                for (int i = 0; i < drops.Count; i++)
                {
                    if (drops[i] != null &&
                        string.Equals(drops[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        drops[i].Quantity += quantity;
                        return;
                    }
                }
            }

            drops.Add(new RolledDropResult
            {
                ItemId = itemId,
                Quantity = nonStackable ? 1 : quantity,
                RarityTier = def != null ? def.RarityTier : fallbackRarity
            });
        }

        private static EquipmentRarityTier MapBracketToEquipmentRarity(TreasureChestRewardTier bracket)
        {
            switch (bracket)
            {
                case TreasureChestRewardTier.LegendaryJackpot: return EquipmentRarityTier.Unique;
                case TreasureChestRewardTier.Epic:             return EquipmentRarityTier.Epic;
                case TreasureChestRewardTier.Rare:             return EquipmentRarityTier.Rare;
                default:                                       return EquipmentRarityTier.Normal;
            }
        }

        private static void RegisterPlanetTable(
            string planetId,
            string[] jackpotOverTier,
            string[] epicItems,
            string[] rareItems,
            string[] normalItems,
            string[] commonItems)
        {
            PlanetTables[planetId] = new PlanetChestLootTable
            {
                PlanetId = planetId,
                LegendaryJackpotItems = new List<string>(jackpotOverTier),
                EpicItems = new List<string>(epicItems),
                RareItems = new List<string>(rareItems),
                NormalItems = new List<string>(normalItems),
                CommonLootItems = new List<string>(commonItems)
            };
        }

        private static void AddUnique(List<string> list, string id)
        {
            if (list == null || string.IsNullOrWhiteSpace(id)) return;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], id, StringComparison.OrdinalIgnoreCase))
                    return;
            list.Add(id);
        }

        private static void InjectGemsIntoPlanetChestTables()
        {
            foreach (var kv in PlanetTables)
            {
                string pid = kv.Key.ToLowerInvariant();
                var table = kv.Value;
                int baseTier = 1;
                if (pid == "planet_terra_verde" || pid == "planet_khardun") baseTier = 1;
                else if (pid == "planet_oceania" || pid == "planet_ferrum") baseTier = 2;
                else if (pid == "planet_cristal" || pid == "planet_vulcan") baseTier = 3;
                else if (pid == "planet_duna" || pid == "planet_vyr" || pid == "planet_secret_aether") baseTier = 4;
                else baseTier = 5; // planet_fenda, planet_eclipse, planet_anu_core

                int rareTier = Math.Min(6, baseTier + 1);
                int epicTier = Math.Min(6, baseTier + 1);
                int jackpotTier = Math.Min(6, baseTier + 2);

                bool splitEpicFromRare = epicTier >= 3;
                string jackpotOpala = GemSocketCatalog.BuildGemId(GemFamily.Opala, jackpotTier);
                string epicRubi = splitEpicFromRare ? GemSocketCatalog.BuildGemId(GemFamily.Rubi, epicTier) : null;
                string epicSafira = splitEpicFromRare ? GemSocketCatalog.BuildGemId(GemFamily.Safira, epicTier) : null;
                string epicOpala = (splitEpicFromRare && jackpotTier != epicTier)
                    ? GemSocketCatalog.BuildGemId(GemFamily.Opala, epicTier)
                    : null;
                bool excludeEpicGemsFromRare = splitEpicFromRare && epicTier == rareTier;
                bool excludeJackpotFromRare = jackpotTier == rareTier;

                foreach (string gid in GemSocketCatalog.GetAllGemIdsForTier(baseTier))
                    AddUnique(table.NormalItems, gid);
                foreach (string gid in GemSocketCatalog.GetAllGemIdsForTier(rareTier))
                {
                    if (excludeJackpotFromRare && string.Equals(gid, jackpotOpala, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (excludeEpicGemsFromRare &&
                        (string.Equals(gid, epicRubi, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(gid, epicSafira, StringComparison.OrdinalIgnoreCase) ||
                         (epicOpala != null && string.Equals(gid, epicOpala, StringComparison.OrdinalIgnoreCase))))
                        continue;
                    AddUnique(table.RareItems, gid);
                }
                if (splitEpicFromRare)
                {
                    AddUnique(table.EpicItems, epicRubi);
                    AddUnique(table.EpicItems, epicSafira);
                    if (epicOpala != null)
                        AddUnique(table.EpicItems, epicOpala);
                }
                AddUnique(table.LegendaryJackpotItems, jackpotOpala);
            }
        }
    }
}
