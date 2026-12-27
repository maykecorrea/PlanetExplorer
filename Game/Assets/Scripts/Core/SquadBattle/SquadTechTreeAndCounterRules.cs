using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

namespace PlanetDiscover.Core.SquadBattle
{
    public sealed class SquadTechNodeInfo
    {
        public string Id;
        public string NamePt;
        public string BranchNamePt;
        public string IconKey;
        public string RequiresTextPt;
        public int Tier;
        public int Level;
        public int MaxLevel;
        public bool IsUnlocked;
        public bool IsBuilding;
        public bool IsCompleted;
    }

    public sealed class SquadGlobalQueueItem
    {
        public int BuildingId;
        public string BuildingNamePt;
        public string ItemId;
        public string ItemNamePt;
        public float Progress01;
        public bool IsUpgrade;
        public int QueueIndex;
        public Vec2 BuildingPos;
    }

    public sealed class SquadEconomySnapshot
    {
        public int ActiveMiners;
        public int IdleWorkers;
        public int MineralsPerMin;
        public int MetalsPerMin;
        public int TotalArmyUnits;
        public int HeroCount;
    }

    /// <summary>
    /// Regras puras C# de contra-ataque (alinhadas a SquadCombatRules), arvore tecnologica Tier 1..5,
    /// fila global de producao, selecao de exercito completo, estimativa economica e presets de ondas.
    /// </summary>
    public static class SquadTechTreeAndCounterRules
    {
        public static float DamageMultiplier(SquadAttackType atk, SquadArmorType arm)
            => SquadCombatRules.TypeMultiplier(atk, arm);

        public static string AttackCounterSummaryPt(SquadAttackType atk)
        {
            switch (atk)
            {
                case SquadAttackType.Normal:
                    return "Forte vs Médio (150%) | Fraco vs Fortificado (70%)";
                case SquadAttackType.Pierce:
                    return "Forte vs Leve (200%) e Sem Armadura (150%) | Fraco vs Fortificado (35%)";
                case SquadAttackType.Siege:
                    return "Forte vs Fortificado (150%) e Sem Armadura (150%) | Fraco vs Médio (50%)";
                case SquadAttackType.Magic:
                    return "Forte vs Pesado (200%) e Leve (125%) | Fraco vs Fortificado (35%)";
                case SquadAttackType.Chaos:
                    return "Dano total (100%) contra todas as armaduras";
                case SquadAttackType.Hero:
                    return "Dano total (100%) contra tropas | 50% vs Fortificado";
                default:
                    return "Dano padrão (100%)";
            }
        }

        public static string ArmorStrengthSummaryPt(SquadArmorType arm)
        {
            switch (arm)
            {
                case SquadArmorType.Light:
                    return "Vulnerável a Perfurante (200%) e Mágico (125%)";
                case SquadArmorType.Medium:
                    return "Resiste a Cerco (50%), Perfurante (75%) e Mágico (75%) | Fraco vs Normal (150%)";
                case SquadArmorType.Heavy:
                    return "Resiste a Perfurante (90%) | Vulnerável a Mágico (200%)";
                case SquadArmorType.Fortified:
                    return "Resiste a Perfurante/Mágico (35%), Herói (50%) e Normal (70%) | Fraco vs Cerco (150%)";
                case SquadArmorType.Hero:
                    return "Resiste a Perfurante, Cerco e Mágico (50%)";
                case SquadArmorType.Unarmored:
                    return "Vulnerável a Perfurante (150%) e Cerco (150%)";
                default:
                    return "Proteção padrão";
            }
        }

        public static List<SquadTechNodeInfo> BuildTechTree(SquadBattleSim sim, SquadFaction f)
        {
            var nodes = new List<SquadTechNodeInfo>();
            if (sim == null || f == SquadFaction.Neutral) return nodes;

            var player = sim.Player(f);
            string[] menu = SquadCatalog.BuildMenuOf(f);

            for (int i = 0; i < menu.Length; i++)
            {
                var def = SquadCatalog.Building(menu[i]);
                if (def == null) continue;

                bool completed = sim.HasCompleted(f, def.Id);
                bool building = false;
                for (int eIdx = 0; eIdx < sim.Entities.Count; eIdx++)
                {
                    var e = sim.Entities[eIdx];
                    if (e.Alive && e.Faction == f && e.IsBuilding && e.DefId == def.Id && e.UnderConstruction)
                    {
                        building = true;
                        break;
                    }
                }

                bool hasBranch = def.StructureBranch != SquadStructureBranch.None;
                int level = hasBranch ? player.GetStructureLevel(def.StructureBranch) : (completed ? 1 : 0);
                int maxLevel = hasBranch ? Math.Max(1, def.MaxUpgradeLevel) : 1;
                string reqName = string.IsNullOrEmpty(def.RequiresBuilding)
                    ? "Nenhum"
                    : (SquadCatalog.Building(def.RequiresBuilding)?.NamePt ?? def.RequiresBuilding);

                nodes.Add(new SquadTechNodeInfo
                {
                    Id = def.Id,
                    NamePt = def.NamePt,
                    BranchNamePt = hasBranch ? SquadStructureUpgradeRules.BranchNamePt(def.StructureBranch, f) : "Infraestrutura",
                    IconKey = def.IconKey,
                    RequiresTextPt = reqName,
                    Tier = ResolveBuildingTier(def),
                    Level = level,
                    MaxLevel = maxLevel,
                    IsUnlocked = sim.HasCompleted(f, def.RequiresBuilding),
                    IsBuilding = building,
                    IsCompleted = completed
                });
            }

            string forgeId = SquadCatalog.ForgeOf(f);
            string sanctumId = SquadCatalog.SanctumOf(f);
            string forgeName = SquadCatalog.Building(forgeId)?.NamePt ?? forgeId;
            string sanctumName = SquadCatalog.Building(sanctumId)?.NamePt ?? sanctumId;

            foreach (var up in SquadCatalog.AllUpgrades)
            {
                if (up.Faction != f) continue;
                bool isSanctumTech = up.Effect == SquadUpgradeEffect.CasterPower;
                string reqBuildingId = isSanctumTech ? sanctumId : forgeId;
                int lv = player.UpgradeLevel(up.Id);

                nodes.Add(new SquadTechNodeInfo
                {
                    Id = up.Id,
                    NamePt = up.NamePt,
                    BranchNamePt = isSanctumTech ? "Santuário Arcano" : "Pesquisa Militar",
                    IconKey = up.IconKey,
                    RequiresTextPt = isSanctumTech ? sanctumName : forgeName,
                    Tier = isSanctumTech ? 5 : 4,
                    Level = lv,
                    MaxLevel = Math.Max(1, up.MaxLevel),
                    IsUnlocked = sim.HasCompleted(f, reqBuildingId),
                    IsBuilding = player.ResearchInProgress.Contains(up.Id),
                    IsCompleted = lv >= up.MaxLevel
                });
            }

            nodes.Sort((a, b) =>
            {
                int cmp = a.Tier.CompareTo(b.Tier);
                return cmp != 0 ? cmp : string.Compare(a.NamePt, b.NamePt, StringComparison.Ordinal);
            });
            return nodes;
        }

        public static List<SquadGlobalQueueItem> BuildGlobalProductionQueue(SquadBattleSim sim, SquadFaction f)
        {
            var items = new List<SquadGlobalQueueItem>();
            if (sim == null || f == SquadFaction.Neutral) return items;

            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var b = sim.Entities[i];
                if (!b.Alive || !b.IsBuilding || b.Faction != f || b.Production.Count == 0) continue;

                for (int q = 0; q < b.Production.Count; q++)
                {
                    var pItem = b.Production[q];
                    string itemName = pItem.IsUpgrade
                        ? (SquadCatalog.Upgrade(pItem.Id)?.NamePt ?? pItem.Id)
                        : (SquadCatalog.Unit(pItem.Id)?.NamePt ?? pItem.Id);

                    items.Add(new SquadGlobalQueueItem
                    {
                        BuildingId = b.Id,
                        BuildingNamePt = b.NamePt,
                        ItemId = pItem.Id,
                        ItemNamePt = itemName,
                        Progress01 = pItem.Progress01,
                        IsUpgrade = pItem.IsUpgrade,
                        QueueIndex = q,
                        BuildingPos = b.Pos
                    });
                }
            }

            items.Sort((a, b) =>
            {
                int qCmp = a.QueueIndex.CompareTo(b.QueueIndex);
                if (qCmp != 0) return qCmp;
                int pCmp = b.Progress01.CompareTo(a.Progress01);
                if (pCmp != 0) return pCmp;
                return a.BuildingId.CompareTo(b.BuildingId);
            });
            return items;
        }

        public static List<int> GetAllCombatUnitIds(SquadBattleSim sim, SquadFaction f)
        {
            var units = new List<SquadEntity>();
            if (sim != null && f != SquadFaction.Neutral)
            {
                for (int i = 0; i < sim.Entities.Count; i++)
                {
                    var e = sim.Entities[i];
                    if (e.Alive && e.Faction == f && e.IsUnitLike && !e.IsWorker)
                        units.Add(e);
                }
            }

            units.Sort((a, b) =>
            {
                int k = SquadSelection.SortKey(a).CompareTo(SquadSelection.SortKey(b));
                return k != 0 ? k : a.Id.CompareTo(b.Id);
            });

            var ids = new List<int>(units.Count);
            for (int i = 0; i < units.Count; i++) ids.Add(units[i].Id);
            return ids;
        }

        public static SquadEconomySnapshot ComputeEconomy(SquadBattleSim sim, SquadFaction f)
        {
            var snap = new SquadEconomySnapshot();
            if (sim == null || f == SquadFaction.Neutral) return snap;

            var p = sim.Player(f);
            float minPerMin = 0f;
            float metPerMin = 0f;
            int mineLv = p.GetStructureLevel(SquadStructureBranch.MineRefinery);
            int carryUpgradeBonus = p.SumEffect(SquadUpgradeEffect.WorkerCarry);
            int totalCarryBonus = carryUpgradeBonus + SquadStructureUpgradeRules.HarvesterCarryBonus(mineLv);
            float gatherSpeedMult = SquadStructureUpgradeRules.HarvesterSpeedMultiplier(mineLv) * (1f + 0.10f * carryUpgradeBonus);
            float mineSeconds = SquadBattleSim.GatherSeconds / Math.Max(0.25f, gatherSpeedMult);
            float incomeMult = p.IncomeMultiplier * sim.GetPassiveIncomeBonusMultiplier(f);

            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (!e.Alive || e.Faction != f || !e.IsUnitLike) continue;

                if (e.IsHero) snap.HeroCount++;
                if (!e.IsWorker)
                {
                    snap.TotalArmyUnits++;
                    continue;
                }

                bool isMining = e.Order.Type == SquadOrderType.Gather || e.Order.Type == SquadOrderType.ReturnCargo;
                if (isMining)
                {
                    snap.ActiveMiners++;
                    var node = sim.GetAlive(e.GatherNodeId != 0 ? e.GatherNodeId : (e.LastGatherResourceId != 0 ? e.LastGatherResourceId : e.LastGatherNodeId));
                    var resType = e.Order.Type == SquadOrderType.ReturnCargo
                        ? e.CarryType
                        : (node != null && node.IsResource ? node.ResourceType : e.LastGatherType);

                    int baseCap = resType == PlanetResourceType.Metals
                        ? SquadBattleSim.BaseCarryMetals
                        : resType == PlanetResourceType.OrganicMatter ? SquadBattleSim.BaseCarryOrganic : SquadBattleSim.BaseCarryMinerals;
                    int cap = baseCap + (resType == PlanetResourceType.Metals ? totalCarryBonus / 2 : totalCarryBonus);
                    if (e.DefId == SquadConquestCatalog.ExpWorkerGolem)
                        cap = (int)Math.Round(cap * 1.5f);

                    var drop = sim.NearestDropoff(f, node != null ? node.Pos : e.Pos);
                    float travelDist = (node != null && drop != null)
                        ? 2f * Math.Max(2f, Vec2.Distance(node.Pos, drop.Pos) - node.Radius - drop.Radius)
                        : 12f;
                    float moveSpd = Math.Max(1f, sim.MoveSpeedOf(e));
                    float cycleSec = Math.Max(2f, mineSeconds + travelDist / moveSpd);
                    float ratePerMin = (cap * incomeMult / cycleSec) * 60f;

                    if (resType == PlanetResourceType.Metals) metPerMin += ratePerMin;
                    else if (resType == PlanetResourceType.Minerals) minPerMin += ratePerMin;
                }
                else if (e.Order.Type == SquadOrderType.None || e.Order.Type == SquadOrderType.Stop || e.Order.Type == SquadOrderType.Hold)
                {
                    snap.IdleWorkers++;
                }
            }

            int relays = sim.CountRelaysOwnedBy(f);
            if (relays > 0)
            {
                float relayMult = sim.GetPassiveIncomeBonusMultiplier(f);
                minPerMin += relays * 4.0f * relayMult * 60f;
                metPerMin += relays * 1.5f * relayMult * 60f;
            }

            snap.MineralsPerMin = (int)Math.Round(minPerMin);
            snap.MetalsPerMin = (int)Math.Round(metPerMin);
            return snap;
        }

        public static void ApplyWavePreset(SquadBattleSim sim, SquadFaction f, SquadWavePreset preset)
        {
            if (sim == null || f == SquadFaction.Neutral) return;
            var cfg = sim.Player(f).WaveConfig;
            cfg.Preset = preset;
            cfg.GroundLineup.Clear();
            cfg.MonsterLineup.Clear();
            cfg.ShipLineup.Clear();

            bool isVoid = f == SquadFaction.Void;
            switch (preset)
            {
                case SquadWavePreset.Rush:
                    cfg.WaveIntervalSeconds = 18f;
                    if (isVoid)
                    {
                        AddIfValid(cfg.GroundLineup, SquadCatalog.VoidMelee, SquadCatalog.VoidRanged);
                        AddIfValid(cfg.MonsterLineup, "arc_mon_khardun_scout_weak", "arc_mon_ferrum_slag_hound");
                        AddIfValid(cfg.ShipLineup, "arc_ship_ship_archon_void_scythe");
                    }
                    else
                    {
                        AddIfValid(cfg.GroundLineup, "anu_cls_sucateiro", "anu_cls_saqueador", "anu_cls_cibermonge");
                        AddIfValid(cfg.MonsterLineup, "anu_mon_mecha_raccoon_scrapper", "anu_mon_mecha_bee_sentinel");
                        AddIfValid(cfg.ShipLineup, "anu_ship_ship_vyper_t1", "anu_ship_ship_falcon_light");
                    }
                    break;

                case SquadWavePreset.Siege:
                    cfg.WaveIntervalSeconds = 30f;
                    if (isVoid)
                    {
                        AddIfValid(cfg.GroundLineup, SquadCatalog.VoidSiege, SquadCatalog.VoidMelee);
                        AddIfValid(cfg.MonsterLineup, "arc_mon_khardun_lava_crab", "arc_mon_void_beetle", "arc_mon_khardun_crust_devourer");
                        AddIfValid(cfg.ShipLineup, "arc_ship_ship_archon_siege_dreadnought", "arc_ship_ship_archon_world_eater");
                    }
                    else
                    {
                        AddIfValid(cfg.GroundLineup, "anu_cls_vanguarda", "anu_cls_lancador_orbital", "anu_cls_arcanista_plasma");
                        AddIfValid(cfg.MonsterLineup, "anu_mon_shroom_warden_alpha", "anu_mon_monster_mechanical_dragon");
                        AddIfValid(cfg.ShipLineup, "anu_ship_ship_titan_mk2", "anu_ship_ship_anu_missile_cruiser", "anu_ship_ship_anu_ark_planetary");
                    }
                    break;

                case SquadWavePreset.AirSuperiority:
                    cfg.WaveIntervalSeconds = 24f;
                    if (isVoid)
                    {
                        AddIfValid(cfg.GroundLineup, SquadCatalog.VoidRanged);
                        AddIfValid(cfg.MonsterLineup, "arc_mon_monster_abyssal_eye", "arc_mon_monster_abyssal_paladin");
                        AddIfValid(cfg.ShipLineup, "arc_ship_ship_archon_void_scythe", "arc_ship_ship_archon_lightning_lance", "arc_ship_ship_archon_singularity_leviathan");
                    }
                    else
                    {
                        AddIfValid(cfg.GroundLineup, "anu_cls_atirador_fotons", "anu_cls_bio_alquimista");
                        AddIfValid(cfg.MonsterLineup, "anu_mon_mecha_bee_sentinel", "anu_mon_vyr_crystal_wyvern");
                        AddIfValid(cfg.ShipLineup, "anu_ship_ship_falcon_light", "anu_ship_ship_anu_solar_interceptor", "anu_ship_ship_anu_railgun_destroyer", "anu_ship_ship_anu_missile_cruiser");
                    }
                    break;

                case SquadWavePreset.HeroEscort:
                    cfg.WaveIntervalSeconds = 25f;
                    cfg.FocusLane = SquadLaneId.Mid;
                    if (isVoid)
                    {
                        AddIfValid(cfg.GroundLineup, SquadCatalog.VoidCaster, SquadCatalog.VoidElite, SquadCatalog.VoidMelee);
                        AddIfValid(cfg.MonsterLineup, "arc_mon_khardun_scout_strong", "arc_mon_pyros_obsidian_hound");
                        AddIfValid(cfg.ShipLineup, "arc_ship_ship_archon_lightning_lance");
                    }
                    else
                    {
                        AddIfValid(cfg.GroundLineup, "anu_cls_vanguarda", "anu_cls_luminar", "anu_cls_emissario", "anu_cls_sintetizador");
                        AddIfValid(cfg.MonsterLineup, "anu_mon_shroom_warden_alpha", "anu_mon_vyr_carnivore_bloom");
                        AddIfValid(cfg.ShipLineup, "anu_ship_ship_anu_astrolabe_frigate");
                    }
                    break;

                default: // Balanced
                    cfg.WaveIntervalSeconds = 26f;
                    SquadLaneWaveSystem.ConfigureDefaultLineups(sim.Player(f));
                    break;
            }
        }

        public static string WavePresetLabelPt(SquadWavePreset preset)
        {
            switch (preset)
            {
                case SquadWavePreset.Rush: return "Investida Rápida (Rush)";
                case SquadWavePreset.Siege: return "Cerco Pesado";
                case SquadWavePreset.AirSuperiority: return "Superioridade Aérea";
                case SquadWavePreset.HeroEscort: return "Escolta do Herói";
                default: return "Equilibrada";
            }
        }

        private static int ResolveBuildingTier(SquadBuildingDef def)
        {
            if (def.IsMain || def.SupplyProvided >= 8 || def.StructureBranch == SquadStructureBranch.GroundBarracks || def.StructureBranch == SquadStructureBranch.MineRefinery)
                return 1;
            if (def.StructureBranch == SquadStructureBranch.Tower || def.StructureBranch == SquadStructureBranch.MonsterDen ||
                def.Id == SquadCatalog.ExpForge || def.Id == SquadCatalog.VoidForge)
                return 2;
            return 3;
        }

        private static void AddIfValid(List<string> list, params string[] ids)
        {
            for (int i = 0; i < ids.Length; i++)
                if (SquadCatalog.Unit(ids[i]) != null)
                    list.Add(ids[i]);
        }
    }
}
