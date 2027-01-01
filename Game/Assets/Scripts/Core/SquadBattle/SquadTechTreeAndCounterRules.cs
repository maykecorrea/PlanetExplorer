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
        public SquadAltitudeLayer TargetLayers = SquadAltitudeLayer.None;
        public SquadUnitTags Tags = SquadUnitTags.None;
        public string SummaryPt = "";
        public int UnlockedUnitCount;
        public int CostMinerals;
        public int CostMetals;
        public float ResearchSeconds;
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
        public int ActiveOrganicMiners;
        public int IdleWorkers;
        public int MineralsPerMin;
        public int MetalsPerMin;
        public int OrganicPerMin;
        public int OrganicStored;
        public int OrganicLivingTroopCount;
        public int OrganicLivingTroopCost;
        public int OrganicQueuedCost;
        public int TotalArmyUnits;
        public int HeroCount;
        public int SupplyUsed;
        public int SupplyCap;
        public bool UpkeepEnabled;
        public float UpkeepMultiplier = 1f;
        public int UpkeepBandIndex; // 0 = 0-50 (sem taxa), 1 = 51-80 (baixa 70%), 2 = 81+ (alta 40%)
        public string UpkeepBandLabel = "0-50";
    }

    /// <summary>
    /// Regras puras C# de contra-ataque (matriz 7x7 alinhada a SquadCombatRules), arvore tecnologica Tier 1..5
    /// (ciente de Tags, Ground/Air/Cosmic, GravityPull, Torre Nv.4+ e Hangar Nv.3+), fila global,
    /// selecao de exercito completo, estimativa economica com Organic/Upkeep e presets de ondas atualizados.
    /// </summary>
    public static class SquadTechTreeAndCounterRules
    {
        public static float DamageMultiplier(SquadAttackType atk, SquadArmorType arm)
            => SquadCombatRules.TypeMultiplier(atk, arm);

        public static string UpkeepBandLabelFor(int supplyUsed)
        {
            if (supplyUsed <= 50) return "0-50";
            if (supplyUsed <= 80) return "51-80";
            return "81+";
        }

        public static int UpkeepBandIndexFor(int supplyUsed, bool upkeepEnabled)
        {
            if (!upkeepEnabled || supplyUsed <= 50) return 0;
            if (supplyUsed <= 80) return 1;
            return 2;
        }

        public static string AttackCounterSummaryPt(SquadAttackType atk)
        {
            switch (atk)
            {
                case SquadAttackType.Normal:
                    return "Forte vs Médio (150%) | 100% vs Leve/Pesado/Herói/Sem Armadura | Fraco vs Fortificado (70%) e Divino (5%) | BonusVsTags aplicado antes da matriz";
                case SquadAttackType.Pierce:
                    return "Forte vs Leve (200%) e Sem Armadura (150%) | Reduzido vs Pesado (90%), Médio (75%), Herói (50%), Fortificado (35%) e Divino (5%) | BonusVsTags antes da matriz";
                case SquadAttackType.Siege:
                    return "Forte vs Fortificado (150%) e Sem Armadura (150%) | 100% vs Leve/Pesado | Fraco vs Médio (50%), Herói (50%) e Divino (5%) | BonusVsTags antes da matriz";
                case SquadAttackType.Magic:
                    return "Forte vs Pesado (200%) e Leve (125%) | 100% vs Sem Armadura | Reduzido vs Médio (75%), Herói (50%), Fortificado (35%), Divino (5%) e Imune a Magia (0%) | BonusVsTags antes da matriz";
                case SquadAttackType.Chaos:
                    return "Dano total (100%) contra todas as armaduras (inclusive Divino e Fortificado) e ignora Imunidade Mágica | BonusVsTags antes da matriz";
                case SquadAttackType.Hero:
                    return "Dano total (100%) vs Leve/Médio/Pesado/Herói/Sem Armadura | 50% vs Fortificado | 5% vs Divino | BonusVsTags antes da matriz";
                case SquadAttackType.Spell:
                    return "Dano de habilidade: 100% vs Leve/Médio/Pesado/Sem Armadura | 70% vs Herói | 60% vs Fortificado | 5% vs Divino | 0% vs Imune a Magia (escalado por SpellResistanceFactor e BonusVsTags)";
                default:
                    return "Dano padrão (100%)";
            }
        }

        public static string ArmorStrengthSummaryPt(SquadArmorType arm)
        {
            switch (arm)
            {
                case SquadArmorType.Light:
                    return "Vulnerável a Perfurante (200%) e Mágico (125%) | 100% dos demais tipos | Afetado por BonusVsTags e SpellResistanceFactor";
                case SquadArmorType.Medium:
                    return "Resiste a Cerco (50%), Perfurante (75%) e Mágico (75%) | Fraco vs Normal (150%) | Afetado por BonusVsTags e SpellResistanceFactor";
                case SquadArmorType.Heavy:
                    return "Resiste a Perfurante (90%) | Vulnerável a Mágico (200%) | 100% dos demais tipos | Afetado por BonusVsTags e SpellResistanceFactor";
                case SquadArmorType.Fortified:
                    return "Resiste a Perfurante/Mágico (35%), Herói (50%), Spell (60%) e Normal (70%) | Fraco vs Cerco (150%) | Afetado por BonusVsTags e SpellResistanceFactor";
                case SquadArmorType.Hero:
                    return "Resiste a Perfurante, Cerco e Mágico (50%) e Spell (70%) | 100% vs Normal/Herói/Caos | Afetado por BonusVsTags e SpellResistanceFactor";
                case SquadArmorType.Unarmored:
                    return "Vulnerável a Perfurante (150%) e Cerco (150%) | 100% vs Normal/Mágico/Herói/Spell/Caos | Afetado por BonusVsTags e SpellResistanceFactor";
                case SquadArmorType.Divine:
                    return "Armadura Divina: recebe apenas 5% de dano de todos os tipos exceto Caos (100%) | BonusVsTags e SpellResistanceFactor ainda se aplicam (Imune a Magia bloqueia Magic/Spell: 0%)";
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
            int citadelLv = player.GetStructureLevel(SquadStructureBranch.Citadel);
            string citadelId = SquadCatalog.MainOf(f);
            string citadelName = SquadCatalog.Building(citadelId)?.NamePt ?? "Cidadela";
            string towerId = SquadCatalog.TowerOf(f);
            string hangarId = f == SquadFaction.Void ? SquadConquestCatalog.VoidShipyard : SquadConquestCatalog.ExpShipHangar;
            string monsterDenId = f == SquadFaction.Void ? SquadConquestCatalog.VoidMonsterPit : SquadConquestCatalog.ExpMonsterDen;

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

                var effectiveBranch = ResolveEffectiveBranch(def);
                bool hasBranch = effectiveBranch != SquadStructureBranch.None;
                int level = hasBranch ? player.GetStructureLevel(effectiveBranch) : (completed ? 1 : 0);
                int maxLevel = hasBranch ? Math.Max(SquadStructureUpgradeRules.MaxLevel, def.MaxUpgradeLevel) : Math.Max(1, def.MaxUpgradeLevel);
                if (!hasBranch) maxLevel = 1;
                string reqName = string.IsNullOrEmpty(def.RequiresBuilding)
                    ? "Nenhum"
                    : (SquadCatalog.Building(def.RequiresBuilding)?.NamePt ?? def.RequiresBuilding);

                int unlockedTroops = 0;
                int cosmicCount = 0;
                int detectorCount = 0;
                int gravPullCount = 0;
                SquadUnitTags combinedTags = SquadUnitTags.Structure | SquadUnitTags.ArmoredTag;
                if (def.Trains != null)
                {
                    for (int t = 0; t < def.Trains.Length; t++)
                    {
                        var u = SquadCatalog.Unit(def.Trains[t]);
                        if (u == null) continue;
                        bool hasReqBuilding = sim.HasCompleted(f, u.RequiresBuilding);
                        var reqBranch = ResolveUnitRequirementBranch(u, def, effectiveBranch);
                        int reqLv = SquadStructureUpgradeRules.RequiredBuildingLevelForUnit(u);
                        bool meetsBranchLevel = reqLv <= 1 || reqBranch == SquadStructureBranch.None
                            || SquadStructureUpgradeRules.CanTrainUnitAtLevel(u, player.GetStructureLevel(reqBranch));
                        bool matchesBranchBuilding = true;
                        if (u.Branch == SquadTroopBranch.AirShip && effectiveBranch != SquadStructureBranch.ShipHangar)
                            matchesBranchBuilding = sim.HasCompleted(f, hangarId);
                        else if (u.Branch == SquadTroopBranch.Monster && effectiveBranch != SquadStructureBranch.MonsterDen)
                            matchesBranchBuilding = sim.HasCompleted(f, monsterDenId);
                        else if (u.Branch == SquadTroopBranch.General && effectiveBranch != SquadStructureBranch.GeneralAltar)
                            matchesBranchBuilding = sim.HasCompleted(f, SquadCatalog.VoidForge);

                        if (hasReqBuilding && meetsBranchLevel && matchesBranchBuilding) unlockedTroops++;
                        if (u.ResolveAltitudeLayer() == SquadAltitudeLayer.Cosmic) cosmicCount++;
                        if (u.IsDetector || (u.Tags & SquadUnitTags.Detector) != 0) detectorCount++;
                        if (u.UnitAbilities != null)
                        {
                            for (int a = 0; a < u.UnitAbilities.Length; a++)
                                if (u.UnitAbilities[a] != null && u.UnitAbilities[a].Kind == SquadAbilityKind.GravityPull)
                                    gravPullCount++;
                        }
                        combinedTags |= u.Tags;
                    }
                }

                var summaryParts = new List<string>();
                if (def.Trains != null && def.Trains.Length > 0)
                    summaryParts.Add($"{unlockedTroops}/{def.Trains.Length} tropas");
                if (def.Researches != null && def.Researches.Length > 0)
                    summaryParts.Add($"{def.Researches.Length} pesquisas");
                if (effectiveBranch == SquadStructureBranch.SupplyPylon && def.SupplyProvided > 0)
                    summaryParts.Add($"+{def.SupplyProvided} supr. base");
                if (effectiveBranch == SquadStructureBranch.Tower)
                    summaryParts.Add(level >= SquadStructureUpgradeRules.TowerAntiCosmicLevel
                        ? "Anti-Cósmica ATIVA (Nv.4+)"
                        : $"Nv.{SquadStructureUpgradeRules.TowerAntiCosmicLevel} libera Anti-Cósmica");
                if (effectiveBranch == SquadStructureBranch.ShipHangar)
                    summaryParts.Add(level >= SquadStructureUpgradeRules.CosmicShipRequiredStructureLevel
                        ? $"Orbital/Cósmica ATIVA (Nv.{SquadStructureUpgradeRules.CosmicShipRequiredStructureLevel}+)"
                        : $"Nv.{SquadStructureUpgradeRules.CosmicShipRequiredStructureLevel} libera naves Cósmicas");
                if (cosmicCount > 0) summaryParts.Add($"{cosmicCount} Cósm.");
                if (detectorCount > 0) summaryParts.Add($"{detectorCount} Detector");
                if (gravPullCount > 0) summaryParts.Add($"{gravPullCount} GravityPull");

                nodes.Add(new SquadTechNodeInfo
                {
                    Id = def.Id,
                    NamePt = def.NamePt,
                    BranchNamePt = hasBranch ? SquadStructureUpgradeRules.BranchNamePt(effectiveBranch, f) : "Infraestrutura",
                    IconKey = def.IconKey,
                    RequiresTextPt = reqName,
                    Tier = ResolveBuildingTier(def),
                    Level = level,
                    MaxLevel = maxLevel,
                    IsUnlocked = sim.HasCompleted(f, def.RequiresBuilding),
                    IsBuilding = building,
                    IsCompleted = completed,
                    TargetLayers = def.ResolveDefaultTargetLayers(Math.Max(1, level)),
                    Tags = combinedTags,
                    SummaryPt = string.Join(" | ", summaryParts),
                    UnlockedUnitCount = unlockedTroops,
                    CostMinerals = def.CostMinerals,
                    CostMetals = def.CostMetals,
                    ResearchSeconds = def.BuildSeconds
                });
            }

            // Marcos taticos de camada vertical e apice T5 (com pre-requisito real de nivel da Cidadela)
            int towerLv = player.GetStructureLevel(SquadStructureBranch.Tower);
            int towerReqCitadel = Math.Max(1, SquadStructureUpgradeRules.TowerAntiCosmicLevel - 1);
            bool towerMilestoneDone = towerLv >= SquadStructureUpgradeRules.TowerAntiCosmicLevel;
            var towerNextSpec = towerMilestoneDone ? null : SquadStructureUpgradeRules.GetUpgradeSpec(player, SquadStructureBranch.Tower);
            string towerName = SquadCatalog.Building(towerId)?.NamePt ?? "Torre";
            string towerCostNote = towerNextSpec != null ? $" | Próx. upgrade: {towerNextSpec.CostMinerals}C/{towerNextSpec.CostMetals}M" : "";
            nodes.Add(new SquadTechNodeInfo
            {
                Id = f == SquadFaction.Void ? "milestone_void_tower_cosmic" : "milestone_anu_tower_cosmic",
                NamePt = $"Defesa Anti-Cósmica (Torre Nv.{SquadStructureUpgradeRules.TowerAntiCosmicLevel}+)",
                BranchNamePt = "Camada Orbital",
                IconKey = SquadCatalog.Building(towerId)?.IconKey ?? "",
                RequiresTextPt = $"{towerName} Nv.{SquadStructureUpgradeRules.TowerAntiCosmicLevel} ({citadelName} Nv.{towerReqCitadel})",
                Tier = 4,
                Level = towerLv,
                MaxLevel = SquadStructureUpgradeRules.MaxLevel,
                IsUnlocked = sim.HasCompleted(f, towerId) && citadelLv >= towerReqCitadel,
                IsBuilding = false,
                IsCompleted = towerMilestoneDone,
                TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                Tags = SquadUnitTags.Structure | SquadUnitTags.Detector,
                SummaryPt = $"Permite que torres atinjam naves Cósmicas em altitude 12-16.5m{towerCostNote}",
                CostMinerals = towerNextSpec != null ? towerNextSpec.CostMinerals : 0,
                CostMetals = towerNextSpec != null ? towerNextSpec.CostMetals : 0
            });

            int shipLv = player.GetStructureLevel(SquadStructureBranch.ShipHangar);
            int hangarReqLv = SquadStructureUpgradeRules.CosmicShipRequiredStructureLevel;
            int hangarReqCitadel = Math.Max(1, hangarReqLv - 1);
            bool hangarMilestoneDone = shipLv >= hangarReqLv;
            var hangarNextSpec = hangarMilestoneDone ? null : SquadStructureUpgradeRules.GetUpgradeSpec(player, SquadStructureBranch.ShipHangar);
            string hangarName = SquadCatalog.Building(hangarId)?.NamePt ?? "Hangar";
            string hangarCostNote = hangarNextSpec != null ? $" | Próx. upgrade: {hangarNextSpec.CostMinerals}C/{hangarNextSpec.CostMetals}M" : "";
            nodes.Add(new SquadTechNodeInfo
            {
                Id = f == SquadFaction.Void ? "milestone_void_hangar_cosmic" : "milestone_anu_hangar_cosmic",
                NamePt = $"Esquadra Orbital / Cósmica (Nv.{hangarReqLv}+)",
                BranchNamePt = "Camada Orbital",
                IconKey = SquadCatalog.Building(hangarId)?.IconKey ?? "",
                RequiresTextPt = $"{hangarName} Nv.{hangarReqLv} ({citadelName} Nv.{hangarReqCitadel})",
                Tier = 3,
                Level = shipLv,
                MaxLevel = SquadStructureUpgradeRules.MaxLevel,
                IsUnlocked = sim.HasCompleted(f, hangarId) && citadelLv >= hangarReqCitadel,
                IsBuilding = false,
                IsCompleted = hangarMilestoneDone,
                TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                Tags = SquadUnitTags.Mechanical,
                SummaryPt = $"Libera caças Cósmicos e corvetas com GravityPull (derrubam unidades Cósmicas para Ar){hangarCostNote}",
                CostMinerals = hangarNextSpec != null ? hangarNextSpec.CostMinerals : 0,
                CostMetals = hangarNextSpec != null ? hangarNextSpec.CostMetals : 0
            });

            int apexReqCitadel = Math.Max(1, SquadStructureUpgradeRules.MaxLevel - 1);
            bool apexDone = shipLv >= SquadStructureUpgradeRules.MaxLevel;
            var apexNextSpec = apexDone ? null : SquadStructureUpgradeRules.GetUpgradeSpec(player, SquadStructureBranch.ShipHangar);
            string apexCostNote = apexNextSpec != null ? $" | Próx. upgrade: {apexNextSpec.CostMinerals}C/{apexNextSpec.CostMetals}M" : "";
            nodes.Add(new SquadTechNodeInfo
            {
                Id = f == SquadFaction.Void ? "milestone_void_apex_t5" : "milestone_anu_apex_t5",
                NamePt = f == SquadFaction.Void
                    ? $"Armada Suprema Nv.{SquadStructureUpgradeRules.MaxLevel} (Devorador de Mundos)"
                    : $"Fortaleza Suprema Nv.{SquadStructureUpgradeRules.MaxLevel} (Arca Planetária)",
                BranchNamePt = "Ápice Tecnológico",
                IconKey = SquadCatalog.Building(hangarId)?.IconKey ?? "",
                RequiresTextPt = $"{hangarName} Nv.{SquadStructureUpgradeRules.MaxLevel} ({citadelName} Nv.{apexReqCitadel})",
                Tier = 5,
                Level = shipLv,
                MaxLevel = SquadStructureUpgradeRules.MaxLevel,
                IsUnlocked = sim.HasCompleted(f, hangarId) && citadelLv >= apexReqCitadel,
                IsBuilding = false,
                IsCompleted = apexDone,
                TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic,
                Tags = SquadUnitTags.Mechanical | SquadUnitTags.Massive,
                SummaryPt = $"Desbloqueia o ápice naval Tier 5 da facção ({hangarName} Nv.{SquadStructureUpgradeRules.MaxLevel}){apexCostNote}",
                CostMinerals = apexNextSpec != null ? apexNextSpec.CostMinerals : 0,
                CostMetals = apexNextSpec != null ? apexNextSpec.CostMetals : 0
            });

            var researchBuildingByUpgrade = new Dictionary<string, SquadBuildingDef>(StringComparer.Ordinal);
            for (int i = 0; i < menu.Length; i++)
            {
                var def = SquadCatalog.Building(menu[i]);
                if (def?.Researches == null) continue;
                for (int r = 0; r < def.Researches.Length; r++)
                {
                    var upId = def.Researches[r];
                    if (!string.IsNullOrEmpty(upId) && !researchBuildingByUpgrade.ContainsKey(upId))
                        researchBuildingByUpgrade[upId] = def;
                }
            }

            string forgeId = SquadCatalog.ForgeOf(f);
            string forgeName = SquadCatalog.Building(forgeId)?.NamePt ?? forgeId;

            foreach (var up in SquadCatalog.AllUpgrades)
            {
                if (up.Faction != f) continue;
                if (!researchBuildingByUpgrade.TryGetValue(up.Id, out var reqDef))
                {
                    foreach (var bDef in SquadCatalog.AllBuildings)
                    {
                        if (bDef == null || bDef.Faction != f || bDef.Researches == null) continue;
                        if (Array.IndexOf(bDef.Researches, up.Id) >= 0) { reqDef = bDef; break; }
                    }
                }
                bool isCasterTech = up.Effect == SquadUpgradeEffect.CasterPower;
                string reqBuildingId = reqDef != null ? reqDef.Id : forgeId;
                string reqBuildingName = reqDef != null ? reqDef.NamePt : forgeName;
                int reqTier = reqDef != null ? ResolveBuildingTier(reqDef) : 2;
                int upgradeTier = Math.Max(1, Math.Min(5, reqTier + 1));
                int lv = player.UpgradeLevel(up.Id);
                int maxLv = Math.Max(1, up.MaxLevel);
                bool completedUp = lv >= maxLv;
                int nextLv = Math.Min(maxLv, lv + 1);
                int costMin = 0;
                int costMet = 0;
                float researchSec = 0f;
                if (!completedUp)
                    SquadBattleSim.GetResearchCostAndTime(player, up, nextLv, out costMin, out costMet, out researchSec);
                string costSummary = completedUp
                    ? "Nível máximo"
                    : $"Nv.{nextLv}: {costMin}C/{costMet}M ({researchSec:0}s)";
                string summary = string.IsNullOrEmpty(up.DescriptionPt)
                    ? costSummary
                    : $"{up.DescriptionPt} | {costSummary}";
                var reqBranch = reqDef != null ? ResolveEffectiveBranch(reqDef) : SquadStructureBranch.None;
                string branchName = reqBranch != SquadStructureBranch.None
                    ? SquadStructureUpgradeRules.BranchNamePt(reqBranch, f)
                    : (isCasterTech ? "Santuário Arcano" : "Pesquisa Militar");

                nodes.Add(new SquadTechNodeInfo
                {
                    Id = up.Id,
                    NamePt = up.NamePt,
                    BranchNamePt = branchName,
                    IconKey = up.IconKey,
                    RequiresTextPt = reqBuildingName,
                    Tier = upgradeTier,
                    Level = lv,
                    MaxLevel = maxLv,
                    IsUnlocked = sim.HasCompleted(f, reqBuildingId),
                    IsBuilding = player.ResearchInProgress.Contains(up.Id),
                    IsCompleted = completedUp,
                    SummaryPt = summary,
                    CostMinerals = costMin,
                    CostMetals = costMet,
                    ResearchSeconds = researchSec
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
            float orgPerMin = 0f;
            int supplyUsed = sim.GetSupplyUsed(f);
            float upkeepMult = SquadCombatRules.UpkeepMultiplier(supplyUsed, sim.UpkeepEnabled);
            int mineLv = p.GetStructureLevel(SquadStructureBranch.MineRefinery);
            int carryUpgradeBonus = p.SumEffect(SquadUpgradeEffect.WorkerCarry);
            int totalCarryBonus = carryUpgradeBonus + SquadStructureUpgradeRules.HarvesterCarryBonus(mineLv);
            float gatherSpeedMult = SquadStructureUpgradeRules.HarvesterSpeedMultiplier(mineLv) * (1f + 0.10f * carryUpgradeBonus);
            float mineSeconds = SquadBattleSim.GatherSeconds / Math.Max(0.25f, gatherSpeedMult);
            float incomeMult = p.IncomeMultiplier * sim.GetPassiveIncomeBonusMultiplier(f) * upkeepMult;

            snap.SupplyUsed = supplyUsed;
            snap.SupplyCap = p.SupplyCap;
            snap.OrganicStored = p.Organic;
            snap.UpkeepEnabled = sim.UpkeepEnabled;
            snap.UpkeepMultiplier = upkeepMult;
            snap.UpkeepBandIndex = UpkeepBandIndexFor(supplyUsed, sim.UpkeepEnabled);
            snap.UpkeepBandLabel = UpkeepBandLabelFor(supplyUsed);

            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (!e.Alive || e.Faction != f) continue;

                if (e.IsBuilding)
                {
                    for (int q = 0; q < e.Production.Count; q++)
                    {
                        var pItem = e.Production[q];
                        if (pItem.IsUpgrade) continue;
                        var qUnit = SquadCatalog.Unit(pItem.Id);
                        if (qUnit != null && qUnit.CostOrganic > 0)
                            snap.OrganicQueuedCost += qUnit.CostOrganic;
                    }
                    continue;
                }

                if (!e.IsUnitLike) continue;

                if (e.IsHero) snap.HeroCount++;
                if (!e.IsWorker)
                {
                    snap.TotalArmyUnits++;
                    if (e.Unit != null && e.Unit.CostOrganic > 0)
                    {
                        snap.OrganicLivingTroopCount++;
                        snap.OrganicLivingTroopCost += e.Unit.CostOrganic;
                    }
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
                    if (e.DefId == SquadConquestCatalog.ExpWorkerGolem || e.DefId == SquadConquestCatalog.VoidWorkerGolem)
                        cap = (int)Math.Round(cap * 1.5f);

                    var drop = sim.NearestDropoff(f, node != null ? node.Pos : e.Pos);
                    float travelDist = (node != null && drop != null)
                        ? 2f * Math.Max(2f, Vec2.Distance(node.Pos, drop.Pos) - node.Radius - drop.Radius)
                        : 12f;
                    float moveSpd = Math.Max(1f, sim.MoveSpeedOf(e));
                    float cycleSec = Math.Max(2f, mineSeconds + travelDist / moveSpd);
                    float ratePerMin = (cap * incomeMult / cycleSec) * 60f;

                    if (resType == PlanetResourceType.Metals) metPerMin += ratePerMin;
                    else if (resType == PlanetResourceType.OrganicMatter) { snap.ActiveOrganicMiners++; orgPerMin += ratePerMin; }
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
                // Matches SquadBattleSim.Tick.cs:2333-2335 (GetPassiveIncomeBonusMultiplier * IncomeMultiplier * upkeep)
                float relayMult = incomeMult;
                minPerMin += relays * 4.0f * relayMult * 60f;
                metPerMin += relays * 1.5f * relayMult * 60f;
                orgPerMin += relays * 1.5f * relayMult * 60f;
            }

            snap.MineralsPerMin = (int)Math.Round(minPerMin);
            snap.MetalsPerMin = (int)Math.Round(metPerMin);
            snap.OrganicPerMin = (int)Math.Round(orgPerMin);
            return snap;
        }

        public static void ApplyWavePreset(SquadBattleSim sim, SquadFaction f, SquadWavePreset preset)
        {
            if (sim == null || f == SquadFaction.Neutral) return;
            var cfg = sim.Player(f).WaveConfig;
            bool wasHeroEscort = cfg.Preset == SquadWavePreset.HeroEscort;
            cfg.Preset = preset;
            if (preset == SquadWavePreset.HeroEscort)
                cfg.FocusLane = SquadLaneId.Mid;
            else if (wasHeroEscort)
                cfg.FocusLane = SquadLaneId.All;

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
                        AddIfValid(cfg.GroundLineup, f, SquadTroopBranch.GroundClass, SquadCatalog.VoidMelee, SquadCatalog.VoidRanged, "arc_inf_stalker");
                        AddIfValid(cfg.MonsterLineup, f, SquadTroopBranch.Monster, "arc_mon_khardun_scout_weak", "arc_mon_ferrum_slag_hound");
                        AddIfValid(cfg.ShipLineup, f, SquadTroopBranch.AirShip, "arc_ship_ship_archon_void_scythe", "archon_air_siphon_frigate");
                    }
                    else
                    {
                        AddIfValid(cfg.GroundLineup, f, SquadTroopBranch.GroundClass, "anu_cls_sucateiro", "anu_cls_saqueador", "anu_inf_stealth", "anu_cls_cibermonge");
                        AddIfValid(cfg.MonsterLineup, f, SquadTroopBranch.Monster, "anu_mon_mecha_raccoon_scrapper", "anu_sw_spark");
                        AddIfValid(cfg.ShipLineup, f, SquadTroopBranch.AirShip, "anu_ship_ship_vyper_t1", "anu_air_kamikaze_dart", "anu_ship_ship_falcon_light");
                    }
                    break;

                case SquadWavePreset.Siege:
                    cfg.WaveIntervalSeconds = 30f;
                    if (isVoid)
                    {
                        AddIfValid(cfg.GroundLineup, f, SquadTroopBranch.GroundClass, SquadCatalog.VoidSiege, "arc_inf_bombardier", "archon_aa_orbital_flak", SquadCatalog.VoidMelee);
                        AddIfValid(cfg.MonsterLineup, f, SquadTroopBranch.Monster, "arc_mon_khardun_lava_crab", "arc_mon_void_beetle", "arc_mon_khardun_crust_devourer");
                        AddIfValid(cfg.ShipLineup, f, SquadTroopBranch.AirShip, "arc_ship_ship_archon_siege_dreadnought", "archon_cosmic_harpoon_corvette", "arc_ship_ship_archon_world_eater");
                    }
                    else
                    {
                        AddIfValid(cfg.GroundLineup, f, SquadTroopBranch.GroundClass, "anu_cls_vanguarda", "anu_cls_lancador_orbital", "anu_aa_orbital_flak", "anu_cls_arcanista_plasma");
                        AddIfValid(cfg.MonsterLineup, f, SquadTroopBranch.Monster, "anu_mon_shroom_warden_alpha", "anu_mon_monster_mechanical_dragon", "anu_aa_harpy");
                        AddIfValid(cfg.ShipLineup, f, SquadTroopBranch.AirShip, "anu_ship_ship_titan_mk2", "anu_cosmic_grav_corvette", "anu_ship_ship_anu_missile_cruiser", "anu_ship_ship_anu_ark_planetary");
                    }
                    break;

                case SquadWavePreset.AirSuperiority:
                    cfg.WaveIntervalSeconds = 24f;
                    if (isVoid)
                    {
                        AddIfValid(cfg.GroundLineup, f, SquadTroopBranch.GroundClass, SquadCatalog.VoidRanged, "archon_aa_orbital_flak");
                        AddIfValid(cfg.MonsterLineup, f, SquadTroopBranch.Monster, "arc_mon_monster_abyssal_eye", "arc_mon_monster_abyssal_paladin");
                        AddIfValid(cfg.ShipLineup, f, SquadTroopBranch.AirShip, "arc_ship_ship_archon_void_scythe", "archon_cosmic_wraith_fighter", "archon_cosmic_harpoon_corvette", "archon_air_siphon_frigate", "arc_ship_ship_archon_singularity_leviathan");
                    }
                    else
                    {
                        AddIfValid(cfg.GroundLineup, f, SquadTroopBranch.GroundClass, "anu_cls_atirador_fotons", "anu_aa_orbital_flak", "anu_cls_bio_alquimista");
                        AddIfValid(cfg.MonsterLineup, f, SquadTroopBranch.Monster, "anu_aa_harpy", "anu_mon_vyr_crystal_wyvern");
                        AddIfValid(cfg.ShipLineup, f, SquadTroopBranch.AirShip, "anu_ship_ship_falcon_light", "anu_cosmic_seraph_fighter", "anu_cosmic_grav_corvette", "anu_air_kamikaze_dart", "anu_ship_ship_anu_railgun_destroyer");
                    }
                    break;

                case SquadWavePreset.HeroEscort:
                    cfg.WaveIntervalSeconds = 25f;
                    if (isVoid)
                    {
                        AddIfValid(cfg.GroundLineup, f, SquadTroopBranch.GroundClass, SquadCatalog.VoidCaster, "arc_inf_templar", SquadCatalog.VoidElite, SquadCatalog.VoidMelee);
                        AddIfValid(cfg.MonsterLineup, f, SquadTroopBranch.Monster, "arc_mon_khardun_scout_strong", "arc_mon_pyros_obsidian_hound");
                        AddIfValid(cfg.ShipLineup, f, SquadTroopBranch.AirShip, "arc_ship_ship_archon_lightning_lance", "archon_cosmic_harpoon_corvette");
                    }
                    else
                    {
                        AddIfValid(cfg.GroundLineup, f, SquadTroopBranch.GroundClass, "anu_cls_vanguarda", "anu_cls_luminar", "anu_cls_emissario", "anu_cls_sintetizador");
                        AddIfValid(cfg.MonsterLineup, f, SquadTroopBranch.Monster, "anu_mon_shroom_warden_alpha", "anu_mon_vyr_carnivore_bloom");
                        AddIfValid(cfg.ShipLineup, f, SquadTroopBranch.AirShip, "anu_ship_ship_anu_astrolabe_frigate", "anu_cosmic_grav_corvette");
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
                case SquadWavePreset.AirSuperiority: return "Superioridade Aérea & Cósmica";
                case SquadWavePreset.HeroEscort: return "Escolta do Herói";
                default: return "Equilibrada";
            }
        }

        private static SquadStructureBranch ResolveEffectiveBranch(SquadBuildingDef def)
        {
            if (def == null) return SquadStructureBranch.None;
            if (def.Id == SquadCatalog.ExpForge) return SquadStructureBranch.Forge;
            if (def.Id == SquadCatalog.VoidForge) return SquadStructureBranch.GeneralAltar;
            if (def.Id == SquadCatalog.ExpSupply || def.Id == SquadCatalog.VoidSupply) return SquadStructureBranch.SupplyPylon;
            if (def.Id == SquadCatalog.ExpSanctum || def.Id == SquadCatalog.VoidSanctum) return SquadStructureBranch.Sanctum;
            return def.StructureBranch;
        }

        private static SquadStructureBranch ResolveUnitRequirementBranch(
            SquadUnitDef u,
            SquadBuildingDef trainerDef,
            SquadStructureBranch effectiveTrainerBranch)
        {
            if (u == null) return effectiveTrainerBranch;
            if (u.Role == SquadUnitRole.Worker) return SquadStructureBranch.MineRefinery;
            if (u.Branch == SquadTroopBranch.AirShip) return SquadStructureBranch.ShipHangar;
            if (u.Branch == SquadTroopBranch.Monster) return SquadStructureBranch.MonsterDen;
            if (u.Branch == SquadTroopBranch.General) return SquadStructureBranch.GeneralAltar;
            if (effectiveTrainerBranch != SquadStructureBranch.None) return effectiveTrainerBranch;
            if (!string.IsNullOrEmpty(u.RequiresBuilding))
            {
                var reqDef = SquadCatalog.Building(u.RequiresBuilding);
                if (reqDef != null) return ResolveEffectiveBranch(reqDef);
            }
            return trainerDef != null ? trainerDef.StructureBranch : SquadStructureBranch.None;
        }

        private static int ResolveBuildingTier(SquadBuildingDef def)
        {
            if (def == null) return 1;
            var branch = ResolveEffectiveBranch(def);
            if (def.IsMain || branch == SquadStructureBranch.Citadel
                || branch == SquadStructureBranch.SupplyPylon || def.SupplyProvided >= 8
                || branch == SquadStructureBranch.GroundBarracks
                || branch == SquadStructureBranch.MineRefinery)
                return 1;
            if (branch == SquadStructureBranch.Tower
                || branch == SquadStructureBranch.MonsterDen
                || branch == SquadStructureBranch.Forge
                || branch == SquadStructureBranch.GeneralAltar)
                return 2;
            if (branch == SquadStructureBranch.ShipHangar
                || branch == SquadStructureBranch.Sanctum)
                return 3;
            return 3;
        }

        private static void AddIfValid(List<string> list, SquadFaction faction, SquadTroopBranch expectedBranch, params string[] ids)
        {
            for (int i = 0; i < ids.Length; i++)
            {
                var u = SquadCatalog.Unit(ids[i]);
                if (u == null) continue;
                if (u.Faction != faction) continue;
                if (u.Role == SquadUnitRole.Worker) continue;
                if (u.Branch != expectedBranch) continue;
                if (!list.Contains(ids[i]))
                    list.Add(ids[i]);
            }
        }
    }
}
