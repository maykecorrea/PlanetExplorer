using System;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Regras puras C# do Sistema Completo de Upgrades das Estruturas da Base (Nv.1 → Nv.5):
    /// - Cidadela Principal: eleva o teto de tecnologia, HP, armadura, suprimento e renda passiva.
    /// - Torres de Defesa: escala dano, alcance, cadência, splash em área (Nv.3+) e poder anti-aéreo/cerco.
    /// - Base Terrena (Quartel): desbloqueia Tiers 1..5 das 22 Classes + Heróis Únicos + reforça ondas.
    /// - Base dos Monstros: desbloqueia Tiers 1..5 de Monstros + habilidades + reforça ondas.
    /// - Hangar de Naves: desbloqueia Tiers 1..5 de Naves Estelares + reforça ondas aéreas.
    /// - Refinaria / Mina: aumenta carga por viagem (Metais bônus/2), velocidade de coleta e rendimento dos coletores.
    /// - Altar dos Generais Arconde: acelera o revive e eleva o HP bônus dos Generais.
    /// - Forja: amplia visão, acelera pesquisas e reduz o custo global de melhorias.
    /// - Obelisco/Pilar de Suprimento: fornece suprimento extra por estrutura evoluída (+0/+4/+8/+12/+16).
    /// - Liceu/Obelisco (Santuário): amplia visão e potência da aura de cura/conjuradores (+15%/nível).
    /// </summary>
    public static class SquadStructureUpgradeRules
    {
        public const int MaxLevel = 5;
        public const int CosmicShipRequiredStructureLevel = 3;
        public const int TowerAntiCosmicLevel = 4;

        private static readonly SquadBuildingDef TowerTargetLayerTemplate = new SquadBuildingDef
        {
            CanAttackAir = true,
            AttackDamage = 1
        };

        private static int ClampLevel(int level) => Math.Max(1, Math.Min(MaxLevel, level));

        /// <summary>Nivel minimo de estrutura para treinar a unidade (unidades Cosmic exigem Hangar/Doca Nv.3+).</summary>
        public static int RequiredBuildingLevelForUnit(SquadUnitDef unitDef)
        {
            if (unitDef == null) return 1;
            int req = Math.Max(1, unitDef.RequiredStructureLevel);
            if (unitDef.ResolveAltitudeLayer() == SquadAltitudeLayer.Cosmic)
                req = Math.Max(req, CosmicShipRequiredStructureLevel);
            return req;
        }

        /// <summary>Indica se a unidade pode ser treinada no nivel informado da estrutura.</summary>
        public static bool CanTrainUnitAtLevel(SquadUnitDef unitDef, int structureLevel)
        {
            if (unitDef == null) return false;
            return Math.Max(1, structureLevel) >= RequiredBuildingLevelForUnit(unitDef);
        }

        /// <summary>
        /// Camadas de altitude atingidas por uma torre no nivel informado (Nv.4+ inclui Cosmic).
        /// Delega para <see cref="SquadBuildingDef.ResolveDefaultTargetLayers"/>; novos chamadores devem preferir esse metodo diretamente.
        /// </summary>
        public static SquadAltitudeLayer GetTowerTargetLayersForLevel(int level)
            => TowerTargetLayerTemplate.ResolveDefaultTargetLayers(ClampLevel(level));

        public sealed class UpgradeSpec
        {
            public SquadStructureBranch Branch;
            public int CurrentLevel;
            public int NextLevel;
            public bool IsMaxed;
            public int CostMinerals;
            public int CostMetals;
            public int RequiredCitadelLevel;
            public string TitlePt;
            public string BenefitSummaryPt;
            public string UnlockSummaryPt;
            public string ThumbnailPath;
        }

        public static string BranchNamePt(SquadStructureBranch branch, SquadFaction faction = SquadFaction.Expedition)
        {
            bool archon = faction == SquadFaction.Void;
            switch (branch)
            {
                case SquadStructureBranch.Citadel: return archon ? "Cidadela Catedral Arconde" : "Cidadela Soberana ANU";
                case SquadStructureBranch.Tower: return archon ? "Torres Espinho Carmesim" : "Torres de Defesa Solar";
                case SquadStructureBranch.GroundBarracks: return archon ? "Cripta de Legiões Arconde" : "Base Terrena (22 Classes + Únicas)";
                case SquadStructureBranch.MonsterDen: return archon ? "Fossa Abissal de Monstros" : "Santuário dos Monstros";
                case SquadStructureBranch.ShipHangar: return archon ? "Doca Orbital Arconde" : "Hangar de Naves Estelares";
                case SquadStructureBranch.MineRefinery: return archon ? "Extrator Sombrio" : "Refinaria & Coletores";
                case SquadStructureBranch.GeneralAltar: return "Altar dos Generais Arconde";
                case SquadStructureBranch.Forge: return archon ? "Forja de Distorção Arconde" : "Forja Hidro-Éter ANU";
                case SquadStructureBranch.SupplyPylon: return archon ? "Pilar de Sifão do Vazio" : "Obelisco de Éter ANU";
                case SquadStructureBranch.Sanctum: return archon ? "Obelisco de Guerra Arconde" : "Liceu Astral ANU";
                default: return "Estrutura";
            }
        }

        public static string ThumbnailFor(SquadStructureBranch branch, SquadFaction faction = SquadFaction.Expedition)
        {
            if (faction == SquadFaction.Void)
            {
                switch (branch)
                {
                    case SquadStructureBranch.Citadel: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel";
                    case SquadStructureBranch.Tower: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_tower";
                    case SquadStructureBranch.GroundBarracks: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_barracks";
                    case SquadStructureBranch.MonsterDen: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_monster_pit";
                    case SquadStructureBranch.ShipHangar: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_shipyard";
                    case SquadStructureBranch.MineRefinery: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_extractor";
                    case SquadStructureBranch.GeneralAltar: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_altar";
                    case SquadStructureBranch.Forge: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_altar";
                    case SquadStructureBranch.SupplyPylon: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_pylon";
                    case SquadStructureBranch.Sanctum: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_obelisk";
                    default: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel";
                }
            }
            switch (branch)
            {
                case SquadStructureBranch.Citadel: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel";
                case SquadStructureBranch.Tower: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade";
                case SquadStructureBranch.GroundBarracks: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes";
                case SquadStructureBranch.MonsterDen: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den";
                case SquadStructureBranch.ShipHangar: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar";
                case SquadStructureBranch.MineRefinery: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine";
                case SquadStructureBranch.GeneralAltar: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_altar";
                case SquadStructureBranch.Forge: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_forge";
                case SquadStructureBranch.SupplyPylon: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_supply_pylon";
                case SquadStructureBranch.Sanctum: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_astral_lyceum";
                default: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel";
            }
        }

        public static UpgradeSpec GetUpgradeSpec(SquadPlayerState player, SquadStructureBranch branch)
            => GetUpgradeSpec(player, branch, player?.Faction ?? SquadFaction.Expedition);

        public static UpgradeSpec GetUpgradeSpec(SquadPlayerState player, SquadStructureBranch branch, SquadFaction faction)
        {
            int cur = player != null ? ClampLevel(player.GetStructureLevel(branch)) : 1;
            bool maxed = branch == SquadStructureBranch.None || cur >= MaxLevel;
            int next = maxed ? Math.Min(MaxLevel, Math.Max(1, cur)) : cur + 1;

            int baseMin, baseMet;
            float scaleMin = 0.65f;
            float scaleMet = 0.70f;
            switch (branch)
            {
                case SquadStructureBranch.Citadel: baseMin = 220; baseMet = 110; break;
                case SquadStructureBranch.Tower: baseMin = 140; baseMet = 70; break;
                case SquadStructureBranch.GroundBarracks: baseMin = 175; baseMet = 85; break;
                case SquadStructureBranch.MonsterDen: baseMin = 180; baseMet = 90; break;
                case SquadStructureBranch.ShipHangar: baseMin = 210; baseMet = 120; break;
                case SquadStructureBranch.MineRefinery: baseMin = 150; baseMet = 60; break;
                case SquadStructureBranch.GeneralAltar: baseMin = 200; baseMet = 100; scaleMin = 0.75f; scaleMet = 0.80f; break;
                case SquadStructureBranch.Forge: baseMin = 160; baseMet = 90; scaleMin = 0.65f; scaleMet = 0.70f; break;
                case SquadStructureBranch.SupplyPylon: baseMin = 120; baseMet = 50; scaleMin = 0.60f; scaleMet = 0.65f; break;
                case SquadStructureBranch.Sanctum: baseMin = 170; baseMet = 85; scaleMin = 0.65f; scaleMet = 0.70f; break;
                default: baseMin = 0; baseMet = 0; break;
            }

            // Escala limpa e justa Nv.2..Nv.5
            int step = Math.Max(0, next - 2);
            int costMin = maxed ? 0 : (int)Math.Round(baseMin * (1f + step * scaleMin));
            int costMet = maxed ? 0 : (int)Math.Round(baseMet * (1f + step * scaleMet));
            int reqCitadel = branch == SquadStructureBranch.Citadel ? 1 : Math.Max(1, next - 1);

            return new UpgradeSpec
            {
                Branch = branch,
                CurrentLevel = cur,
                NextLevel = next,
                IsMaxed = maxed,
                CostMinerals = costMin,
                CostMetals = costMet,
                RequiredCitadelLevel = reqCitadel,
                TitlePt = BranchNamePt(branch, faction),
                BenefitSummaryPt = BuildBenefitText(branch, next, faction),
                UnlockSummaryPt = BuildUnlockText(branch, next, faction),
                ThumbnailPath = ThumbnailFor(branch, faction)
            };
        }

        public static float BuildingHpMultiplier(int level) => 1f + (ClampLevel(level) - 1) * 0.35f;
        public static int BuildingArmorBonus(int level) => (ClampLevel(level) - 1) * 2;
        public static float BuildingSightBonus(int level) => (ClampLevel(level) - 1) * 1.0f;
        public static float TowerDamageMultiplier(int level) => 1f + (ClampLevel(level) - 1) * 0.42f;
        public static float TowerRangeBonus(int level) => (ClampLevel(level) - 1) * 1.4f;
        public static float TowerCooldownMultiplier(int level) => Math.Max(0.55f, 1f - (ClampLevel(level) - 1) * 0.09f);
        public static float TowerSplashRadius(int level) { int lv = ClampLevel(level); return lv >= 5 ? 3.2f : lv >= 3 ? 2.0f : 0f; }
        public static float TroopWaveStatScale(int level) => 1f + (ClampLevel(level) - 1) * 0.12f;
        public static int HarvesterCarryBonus(int mineLevel) => (ClampLevel(mineLevel) - 1) * 3;
        public static float HarvesterSpeedMultiplier(int mineLevel) => 1f + (ClampLevel(mineLevel) - 1) * 0.14f;
        public static int CitadelSupplyBonus(int citadelLevel) => (ClampLevel(citadelLevel) - 1) * 10;

        /// <summary>Suprimento extra por Obelisco/Pilar de Suprimento evoluido: +0/+4/+8/+12/+16.</summary>
        public static int SupplyPylonSupplyBonus(int level) => (ClampLevel(level) - 1) * 4;

        /// <summary>Desconto fracionario global no custo de pesquisas concedido pela Forja: 0%..20% (5%/nivel acima de Nv.1).</summary>
        public static float GetForgeCostDiscount(int level) => (ClampLevel(level) - 1) * 0.05f;

        /// <summary>Multiplicador global de velocidade de pesquisa concedido pela Forja: 1.00x..1.48x (+12%/nivel acima de Nv.1).</summary>
        public static float GetForgeSpeedMultiplier(int level) => 1f + (ClampLevel(level) - 1) * 0.12f;

        /// <summary>Multiplicador da aura de cura / potencia de conjuradores do Santuario: 1.00x..1.60x (+15%/nivel acima de Nv.1).</summary>
        public static float GetSanctumHealMultiplier(int level) => 1f + (ClampLevel(level) - 1) * 0.15f;

        /// <summary>Multiplicador de velocidade de revive de Generais no Altar: 1.00x..1.48x (+12%/nivel acima de Nv.1).</summary>
        public static float GetGeneralAltarReviveSpeedMultiplier(int level) => 1f + (ClampLevel(level) - 1) * 0.12f;

        /// <summary>Bonus fracionario de HP dos Generais concedido pelo Altar: 0.00f..0.32f (+8%/nivel acima de Nv.1).</summary>
        public static float GetGeneralAltarHpBonusPct(int level) => (ClampLevel(level) - 1) * 0.08f;

        public static SquadCommandResult CanUpgrade(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch)
        {
            if (sim == null || sim.IsOver) return SquadCommandResult.Invalid;
            if (faction == SquadFaction.Neutral || !Enum.IsDefined(typeof(SquadFaction), faction)) return SquadCommandResult.Invalid;
            if (branch == SquadStructureBranch.None || !Enum.IsDefined(typeof(SquadStructureBranch), branch)) return SquadCommandResult.Invalid;
            var p = sim.Player(faction);
            if (p == null || p.Defeated) return SquadCommandResult.Invalid;
            var spec = GetUpgradeSpec(p, branch, faction);
            if (spec.IsMaxed) return SquadCommandResult.Invalid;
            if (p.ActiveStructureUpgrades.ContainsKey(branch)) return SquadCommandResult.NotReady;

            // Exige ao menos 1 estrutura concluída desse ramo (incluindo Torres — impede evoluir com 0 torres construídas)
            int activeCount = CountBuildingsOfBranch(sim, faction, branch);
            if (activeCount <= 0)
                return SquadCommandResult.MissingRequirement;

            if (branch != SquadStructureBranch.Citadel && p.GetStructureLevel(SquadStructureBranch.Citadel) < spec.RequiredCitadelLevel)
                return SquadCommandResult.MissingRequirement;

            if (p.Minerals < spec.CostMinerals) return SquadCommandResult.NotEnoughMinerals;
            if (p.Metals < spec.CostMetals) return SquadCommandResult.NotEnoughMetals;
            return SquadCommandResult.Ok;
        }

        public static SquadCommandResult TryUpgrade(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch)
        {
            var check = CanUpgrade(sim, faction, branch);
            if (check != SquadCommandResult.Ok) return check;

            var p = sim.Player(faction);
            if (p == null) return SquadCommandResult.Invalid;
            var spec = GetUpgradeSpec(p, branch, faction);
            p.Minerals -= spec.CostMinerals;
            p.Metals -= spec.CostMetals;
            ApplyCompletedUpgradeLevel(sim, faction, branch, spec.NextLevel, out _, out _);
            return SquadCommandResult.Ok;
        }

        /// <summary>Aplica um nivel de estrutura concluido a faccao e a todas as construcoes vivas daquele ramo, recomputa suprimento e emite StructureUpgraded.</summary>
        public static void ApplyCompletedUpgradeLevel(
            SquadBattleSim sim,
            SquadFaction faction,
            SquadStructureBranch branch,
            int targetLevel,
            out int fxSource,
            out Vec2 fxPoint)
        {
            fxSource = 0;
            fxPoint = Vec2.Zero;
            if (sim == null || faction == SquadFaction.Neutral || !Enum.IsDefined(typeof(SquadFaction), faction)) return;
            if (branch == SquadStructureBranch.None || !Enum.IsDefined(typeof(SquadStructureBranch), branch)) return;
            var p = sim.Player(faction);
            if (p == null) return;

            int level = Math.Max(p.GetStructureLevel(branch), ClampLevel(targetLevel));
            p.SetStructureLevel(branch, level);

            // Aplica imediatamente em TODAS as estruturas ativas daquele ramo
            bool fxFromComplete = false;
            bool fxFromPrimary = false;
            foreach (var e in sim.Entities)
            {
                if (!e.IsBuilding || !e.Alive || e.Faction != faction || e.Building == null) continue;
                if (e.Building.StructureBranch != branch) continue;
                ApplyLevelToBuildingEntity(e, level);
                SquadStructureUpgradeTimerRules.ClearEntityUpgradeVisualState(e);
                bool isPrimaryComplete = branch == SquadStructureBranch.Citadel && e.IsPrimaryCitadel && e.IsCompleteBuilding;
                if (fxSource == 0
                    || (e.IsCompleteBuilding && !fxFromComplete)
                    || (isPrimaryComplete && !fxFromPrimary))
                {
                    fxSource = e.Id;
                    fxPoint = e.Pos;
                    fxFromComplete = e.IsCompleteBuilding;
                    fxFromPrimary = isPrimaryComplete;
                }
            }

            if (branch == SquadStructureBranch.GeneralAltar && faction == SquadFaction.Void)
            {
                for (int i = 0; i < sim.Entities.Count; i++)
                {
                    var h = sim.Entities[i];
                    if (h != null && h.Alive && h.IsHero && h.Faction == SquadFaction.Void)
                        sim.RefreshHeroStats(h, fill: false);
                }
            }

            sim.RecomputeSupply();
            string titlePt = BranchNamePt(branch, faction);
            sim.Emit(new SquadEvent
            {
                Type = SquadEventType.StructureUpgraded,
                SourceId = fxSource,
                Point = fxPoint,
                Faction = faction,
                Amount = level,
                Text = $"{titlePt} Nv.{level}"
            });

            if (faction == sim.HumanFaction && (branch == SquadStructureBranch.Citadel || branch == SquadStructureBranch.GroundBarracks))
                sim.TerraNovaTutorial?.NotifyBaseEstablished();
        }

        public static void ApplyLevelToBuildingEntity(SquadEntity b, int level)
        {
            if (b == null || b.Building == null) return;
            level = ClampLevel(level);
            float oldMax = Math.Max(1f, b.MaxHp);
            float oldHp = Math.Max(0f, b.Hp);
            float hpRatio = Math.Min(1f, oldHp / oldMax);
            b.StructureLevel = level;
            b.MaxHp = (float)Math.Round(b.Building.MaxHp * BuildingHpMultiplier(level));
            if (oldHp <= 0f)
            {
                b.Hp = 0f;
                return;
            }
            float scaledHp = (float)Math.Round(b.MaxHp * hpRatio);
            b.Hp = Math.Max(1f, Math.Min(b.MaxHp, scaledHp));
        }

        public static bool HasBuildingOfBranch(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch)
            => CountBuildingsOfBranch(sim, faction, branch) > 0;

        private static int CountBuildingsOfBranch(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch)
        {
            int count = 0;
            foreach (var e in sim.Entities)
                if (e.IsCompleteBuilding && e.Faction == faction && e.Building != null && e.Building.StructureBranch == branch)
                    count++;
            return count;
        }

        private static string BuildBenefitText(SquadStructureBranch b, int next, SquadFaction faction)
        {
            bool archon = faction == SquadFaction.Void;
            switch (b)
            {
                case SquadStructureBranch.Citadel:
                {
                    string tierCopy = next < MaxLevel
                        ? $" e libera Upgrades Nv.{next + 1}"
                        : " (teto tecnológico máximo atingido)";
                    return $"+35% HP, +2 Armadura, +10 Suprimento, ataque escala como Torre (+42% Dano, +1,4m Alcance"
                        + (next >= 3 ? $", Splash {TowerSplashRadius(next):0.0}m" : "")
                        + ")" + tierCopy;
                }
                case SquadStructureBranch.Tower:
                    return $"+42% Dano, +1,4m Alcance, cadência maior"
                        + (next >= 3 ? $" e Splash {TowerSplashRadius(next):0.0}m" : "")
                        + (next >= TowerAntiCosmicLevel ? " + Anti-Cosmic" : "");
                case SquadStructureBranch.GroundBarracks:
                    return $"+12% Força nas ondas terrenas e desbloqueio de {(archon ? "Tropas" : "Classes")} Tier {next}";
                case SquadStructureBranch.MonsterDen:
                    return $"+12% Força nas ondas de monstros e desbloqueio de Monstros Tier {next}";
                case SquadStructureBranch.ShipHangar:
                    return $"+12% Força na frota aérea e desbloqueio de Naves Tier {next}";
                case SquadStructureBranch.MineRefinery:
                {
                    int totalCarry = HarvesterCarryBonus(next);
                    int totalMetals = totalCarry / 2;
                    int totalSpeedPct = (int)Math.Round((HarvesterSpeedMultiplier(next) - 1f) * 100f);
                    return archon
                        ? $"+{totalCarry} Carga total de Minerais/Orgânico (+{totalMetals} em Metais, bônus/2) e +{totalSpeedPct}% velocidade nos Drones Arconde (Nv.{next})"
                        : $"+{totalCarry} Carga total de Minerais/Orgânico (+{totalMetals} em Metais, bônus/2) e +{totalSpeedPct}% velocidade nos Coletores (Nv.{next})";
                }
                case SquadStructureBranch.GeneralAltar:
                {
                    int revivePct = (int)Math.Round((GetGeneralAltarReviveSpeedMultiplier(next) - 1f) * 100f);
                    int hpPct = (int)Math.Round(GetGeneralAltarHpBonusPct(next) * 100f);
                    return $"+35% HP, +2 Armadura, +{revivePct}% velocidade de revive e +{hpPct}% HP bônus aos Generais (Nv.{next})";
                }
                case SquadStructureBranch.Forge:
                {
                    int speedPct = (int)Math.Round((GetForgeSpeedMultiplier(next) - 1f) * 100f);
                    int discPct = (int)Math.Round(GetForgeCostDiscount(next) * 100f);
                    float sightBonus = BuildingSightBonus(next);
                    return $"+35% HP, +2 Armadura, +{sightBonus:0.#}m Visão, +{speedPct}% velocidade e -{discPct}% custo de pesquisas";
                }
                case SquadStructureBranch.SupplyPylon:
                {
                    int extraSupply = SupplyPylonSupplyBonus(next);
                    return $"+35% HP, +2 Armadura e +{extraSupply} Suprimento extra por {(archon ? "Pilar" : "Obelisco")} (Nv.{next})";
                }
                case SquadStructureBranch.Sanctum:
                {
                    int healPct = (int)Math.Round((GetSanctumHealMultiplier(next) - 1f) * 100f);
                    float sightBonus = BuildingSightBonus(next);
                    return $"+35% HP, +2 Armadura, +{sightBonus:0.#}m Visão e +{healPct}% potência da aura de cura/conjuradores";
                }
                default:
                    return "+35% resistência estrutural";
            }
        }

        private static string BuildUnlockText(SquadStructureBranch b, int next, SquadFaction faction)
        {
            bool archon = faction == SquadFaction.Void;
            switch (b)
            {
                case SquadStructureBranch.GroundBarracks:
                    if (archon)
                    {
                        return next switch
                        {
                            2 => "Libera tropas T2 (Atirador de Fenda, Cantor Entrópico)",
                            3 => "Libera tropas T3 (Ceifador do Eclipse, Morteiro de Obsidiana, Bateria Flak Abissal)",
                            4 => "Libera Vanguarda Astral Arconde (T4) e reforça a elite da Cripta",
                            5 => "Legião Terrena Arconde Suprema (Nv.5): poder máximo em todas as ondas",
                            _ => "Legião T1 (Saqueador Abissal, Espectro de Fase, Flagelador Carmesim)"
                        };
                    }
                    return next switch
                    {
                        2 => "Libera 9 Classes T2 (Vanguarda, Luminar, Cibermonge, Atirador, Psiônico...)",
                        3 => "Libera 6 Classes T3 (Ronin, Cronomante, Lançador, Arcanista, Espectro, Tecelã)",
                        4 => "Libera Classes T4 (Oráculo Quântico, Invocador Cósmico, Holográfico)",
                        5 => "Libera Cavaleiro do Vazio (T5) e poder máximo nas ondas terrenas",
                        _ => "Classes T1 (Sucateiro, Bio-Alquimista)"
                    };
                case SquadStructureBranch.MonsterDen:
                    if (archon)
                    {
                        return next switch
                        {
                            2 => "Libera Batedor Pesado da Horda, Cão de Escória Arconde, Semente Volátil & Olho Cósmico Detector",
                            3 => "Libera Cérbero de Obsidiana, Besouro do Vazio, Aracno Tecedor Anti-Ar & Mariposa Esporo-Bomba",
                            4 => "Libera Escorpião-Fóton Arconde, Olho Abissal Flutuante, Paladino Abissal Alado & Cérbero do Ossário",
                            5 => "Libera Cavaleiro Oco do Eclipse & Colosso Caranguejo Cósmico",
                            _ => "Batedor da Horda Arconde & Caranguejo de Lava Arconde"
                        };
                    }
                    return next switch
                    {
                        2 => "Libera Anfíbio-Meca & Flamingo-Prisma",
                        3 => "Libera Guardião Micélio Alfa & Planta Carnívora de Vyr",
                        4 => "Libera Serpe-Cristal Aérea de Vyr",
                        5 => "Libera Hidra Mecânica de ANU & Titã Fraturado de ANU",
                        _ => "Guaxinim-Sucateiro & Vespa-Drone"
                    };
                case SquadStructureBranch.ShipHangar:
                    if (archon)
                    {
                        return next switch
                        {
                            2 => "Libera Lança-Relâmpago Catedral & Fragata Sifão Arconde",
                            3 => "Libera Dreadnought de Cerco Catedral, Atiradora do Vazio e camada Orbital (Espectro Orbital, Corveta Arpão)",
                            4 => "Libera Leviatã da Singularidade",
                            5 => "Libera Fortaleza Suprema: Devorador de Mundos Arconde & Porta-Naves Leviatã!",
                            _ => "Foice do Vazio"
                        };
                    }
                    return next switch
                    {
                        2 => "Libera Águia Solar ANU & Fragata Astrolábio Aegis (cura frota)",
                        3 => "Libera Bombardeiro Titan Aegis, Destróier Railgun Hélios e camada Orbital (Cosmic)",
                        4 => "Libera Tempestade de Órion (18 Mísseis) & Ziggurat de Núcleo",
                        5 => "Libera Fortaleza Suprema: Arca Planetária ANU!",
                        _ => "Caça Falcon & Interceptador Vyper"
                    };
                case SquadStructureBranch.Tower:
                    return next switch
                    {
                        3 => archon
                            ? "Ativa estilhaços explosivos carmesim (2,0m) contra hordas!"
                            : "Ativa projéteis explosivos de área (2,0m) contra hordas!",
                        4 => "Ativa alcance orbital anti-Cosmic contra naves de alta altitude!",
                        5 => archon
                            ? "Espinho Carmesim Supremo (3,2m Splash + anti-aéreo/orbital letal)!"
                            : "Canhão Solar Supremo (3,2m Splash + anti-aéreo/orbital letal)!",
                        _ => "Aumenta alcance, poder de fogo e blindagem de todas as torres"
                    };
                case SquadStructureBranch.MineRefinery:
                    if (archon)
                    {
                        return next switch
                        {
                            2 => "Amplia extração e velocidade de carga dos Drones Arconde",
                            3 => "Otimiza rotas e blindagem do Extrator Sombrio contra incursões",
                            _ => "Mais recursos coletados a cada viagem dos Drones Arconde"
                        };
                    }
                    return next switch
                    {
                        2 => "Libera Drone Coletor Aéreo (ignora obstáculos)",
                        3 => "Libera Golem Coletor Pesado de Koor",
                        _ => "Mais recursos coletados a cada viagem dos coletores"
                    };
                case SquadStructureBranch.GeneralAltar:
                    return next switch
                    {
                        2 => "Acelera o revive dos Generais Arconde (+12%) e concede +8% HP bônus",
                        3 => "Altar Nv.3: +24% velocidade de revive e +16% HP bônus aos Generais",
                        4 => "Altar Nv.4: +36% velocidade de revive e +24% HP bônus aos Generais",
                        5 => "Altar Supremo dos Generais Arconde (+48% revive e +32% HP bônus)",
                        _ => "Altar dos Generais Arconde ativo"
                    };
                case SquadStructureBranch.Forge:
                    return next switch
                    {
                        2 => "Pesquisas globais +12% mais rápidas e -5% mais baratas (+1m Visão)",
                        3 => "Pesquisas globais +24% mais rápidas e -10% mais baratas (+2m Visão)",
                        4 => "Pesquisas globais +36% mais rápidas e -15% mais baratas (+3m Visão)",
                        5 => archon
                            ? "Forja de Distorção Suprema (+48% velocidade, -20% custo, +4m Visão)"
                            : "Forja Hidro-Éter Suprema (+48% velocidade, -20% custo, +4m Visão)",
                        _ => archon ? "Forja de Distorção Arconde ativa" : "Forja Hidro-Éter ANU ativa"
                    };
                case SquadStructureBranch.SupplyPylon:
                    return next switch
                    {
                        2 => archon ? "Cada Pilar de Sifão fornece +4 de suprimento extra" : "Cada Obelisco de Éter fornece +4 de suprimento extra",
                        3 => archon ? "Cada Pilar de Sifão fornece +8 de suprimento extra" : "Cada Obelisco de Éter fornece +8 de suprimento extra",
                        4 => archon ? "Cada Pilar de Sifão fornece +12 de suprimento extra" : "Cada Obelisco de Éter fornece +12 de suprimento extra",
                        5 => archon ? "Pilares de Sifão no máximo (+16 suprimento extra cada)" : "Obeliscos de Éter no máximo (+16 suprimento extra cada)",
                        _ => archon ? "Rede de suprimento Arconde ativa" : "Rede de suprimento ANU ativa"
                    };
                case SquadStructureBranch.Sanctum:
                    return next switch
                    {
                        2 => "Aura de cura e conjuradores +15% mais potentes (+1m Visão)",
                        3 => "Aura de cura e conjuradores +30% mais potentes (+2m Visão)",
                        4 => archon
                            ? "Aura de cura e conjuradores +45% mais potentes (+3m Visão)"
                            : "Aura +45% (+3m Visão) e libera 7 Heróis Únicos (Kael, Aelira, Aurelia, Dante, Lucien, Rhea, Darian)",
                        5 => archon
                            ? "Obelisco de Guerra Supremo (+60% cura/conjuradores, +4m Visão)"
                            : "Liceu Astral Supremo (+60% cura/conjuradores, +4m Visão): libera Núcleo Primordial (T5) + Valerius, Nyra, Kieran, Gêmeos e Arconte do Éter",
                        _ => archon ? "Aura restauradora Arconde ativa" : "Aura restauradora ANU ativa"
                    };
                case SquadStructureBranch.Citadel:
                    return next >= MaxLevel
                        ? "Tecnologia máxima da base (Nv.5): todas as melhorias liberadas"
                        : $"Teto tecnológico elevado ao Nível {next}";
                default:
                    return $"Teto tecnológico elevado ao Nível {next}";
            }
        }
    }
}
