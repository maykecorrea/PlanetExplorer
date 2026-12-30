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
    /// - Refinaria / Mina Warcraft: aumenta carga por viagem, velocidade de coleta e rendimento dos coletores.
    /// </summary>
    public static class SquadStructureUpgradeRules
    {
        public const int MaxLevel = 5;
        public const int CosmicShipRequiredStructureLevel = 3;
        public const int TowerAntiCosmicLevel = 4;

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

        /// <summary>Camadas de altitude atingidas por uma torre no nivel informado (Nv.4+ inclui Cosmic).</summary>
        public static SquadAltitudeLayer GetTowerTargetLayersForLevel(int level)
        {
            var layers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air;
            if (level >= TowerAntiCosmicLevel) layers |= SquadAltitudeLayer.Cosmic;
            return layers;
        }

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
                case SquadStructureBranch.MineRefinery: return archon ? "Extrator Sombrio" : "Refinaria & Coletores Warcraft";
                case SquadStructureBranch.GeneralAltar: return "Altar dos Generais Arconde";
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
                default: return "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel";
            }
        }

        public static UpgradeSpec GetUpgradeSpec(SquadPlayerState player, SquadStructureBranch branch)
        {
            int cur = player != null ? player.GetStructureLevel(branch) : 1;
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
                TitlePt = BranchNamePt(branch, player?.Faction ?? SquadFaction.Expedition),
                BenefitSummaryPt = BuildBenefitText(branch, next),
                UnlockSummaryPt = BuildUnlockText(branch, next),
                ThumbnailPath = ThumbnailFor(branch, player?.Faction ?? SquadFaction.Expedition)
            };
        }

        public static float BuildingHpMultiplier(int level) => 1f + Math.Max(0, level - 1) * 0.35f;
        public static int BuildingArmorBonus(int level) => Math.Max(0, level - 1) * 2;
        public static float TowerDamageMultiplier(int level) => 1f + Math.Max(0, level - 1) * 0.42f;
        public static float TowerRangeBonus(int level) => Math.Max(0, level - 1) * 1.4f;
        public static float TowerCooldownMultiplier(int level) => Math.Max(0.55f, 1f - Math.Max(0, level - 1) * 0.09f);
        public static float TowerSplashRadius(int level) => level >= 5 ? 3.2f : level >= 3 ? 2.0f : 0f;
        public static float TroopWaveStatScale(int level) => 1f + Math.Max(0, level - 1) * 0.12f;
        public static int HarvesterCarryBonus(int mineLevel) => Math.Max(0, mineLevel - 1) * 3;
        public static float HarvesterSpeedMultiplier(int mineLevel) => 1f + Math.Max(0, mineLevel - 1) * 0.14f;
        public static int CitadelSupplyBonus(int citadelLevel) => Math.Max(0, citadelLevel - 1) * 10;

        public static SquadCommandResult CanUpgrade(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch)
        {
            if (sim == null || branch == SquadStructureBranch.None) return SquadCommandResult.Invalid;
            var p = sim.Player(faction);
            var spec = GetUpgradeSpec(p, branch);
            if (spec.IsMaxed) return SquadCommandResult.Invalid;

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
            var spec = GetUpgradeSpec(p, branch);
            p.Minerals -= spec.CostMinerals;
            p.Metals -= spec.CostMetals;
            p.SetStructureLevel(branch, spec.NextLevel);

            // Aplica imediatamente em TODAS as estruturas ativas daquele ramo
            Vec2 fxPoint = Vec2.Zero;
            int fxSource = 0;
            foreach (var e in sim.Entities)
            {
                if (!e.IsBuilding || !e.Alive || e.Faction != faction || e.Building == null) continue;
                if (e.Building.StructureBranch != branch) continue;
                ApplyLevelToBuildingEntity(e, spec.NextLevel);
                if (fxSource == 0) { fxSource = e.Id; fxPoint = e.Pos; }
            }

            sim.RecomputeSupply();
            sim.Emit(new SquadEvent
            {
                Type = SquadEventType.StructureUpgraded,
                SourceId = fxSource,
                Point = fxPoint,
                Faction = faction,
                Amount = spec.NextLevel,
                Text = $"{spec.TitlePt} Nv.{spec.NextLevel}"
            });
            return SquadCommandResult.Ok;
        }

        public static void ApplyLevelToBuildingEntity(SquadEntity b, int level)
        {
            if (b == null || b.Building == null) return;
            level = Math.Max(1, Math.Min(MaxLevel, level));
            float oldMax = Math.Max(1f, b.MaxHp);
            float hpRatio = Math.Max(0.1f, Math.Min(1f, b.Hp / oldMax));
            b.StructureLevel = level;
            b.MaxHp = (float)Math.Round(b.Building.MaxHp * BuildingHpMultiplier(level));
            b.Hp = b.UnderConstruction ? b.Hp : Math.Min(b.MaxHp, (float)Math.Round(b.MaxHp * Math.Min(1f, hpRatio + 0.15f)));
        }

        public static bool HasBuildingOfBranch(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch)
            => CountBuildingsOfBranch(sim, faction, branch) > 0;

        private static int CountBuildingsOfBranch(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch)
        {
            int count = 0;
            foreach (var e in sim.Entities)
                if (e.IsCompleteBuilding && e.Faction == faction && e.Building.StructureBranch == branch)
                    count++;
            return count;
        }

        private static string BuildBenefitText(SquadStructureBranch b, int next)
        {
            switch (b)
            {
                case SquadStructureBranch.Citadel:
                    return $"+35% HP, +2 Armadura, +10 Suprimento, ataque escala como Torre (+42% Dano, +1,4m Alcance" + (next >= 3 ? $", Splash {TowerSplashRadius(next):0.0}m" : "") + $") e libera Upgrades Nv.{Math.Min(5, next + 1)}";
                case SquadStructureBranch.Tower:
                    return $"+42% Dano, +1,4m Alcance, cadência maior" + (next >= 3 ? $" e Splash {TowerSplashRadius(next):0.0}m" : "");
                case SquadStructureBranch.GroundBarracks:
                    return $"+12% Força nas ondas terrenas e desbloqueio de Classes Tier {next}";
                case SquadStructureBranch.MonsterDen:
                    return $"+12% Força nas ondas de monstros e desbloqueio de Monstros Tier {next}";
                case SquadStructureBranch.ShipHangar:
                    return $"+12% Força na frota aérea e desbloqueio de Naves Tier {next}";
                case SquadStructureBranch.MineRefinery:
                    return $"+3 Carga/viagem e +14% velocidade nos Coletores Warcraft";
                case SquadStructureBranch.GeneralAltar:
                    return $"+35% HP, +2 Armadura e reforça o Altar dos Generais Arconde (Nv.{next})";
                default:
                    return "+35% resistência estrutural";
            }
        }

        private static string BuildUnlockText(SquadStructureBranch b, int next)
        {
            switch (b)
            {
                case SquadStructureBranch.GroundBarracks:
                    return next switch
                    {
                        2 => "Libera 9 Classes T2 (Vanguarda, Luminar, Cibermonge, Atirador, Psiônico...)",
                        3 => "Libera 6 Classes T3 (Ronin, Cronomante, Lançador, Arcanista, Espectro, Tecelã)",
                        4 => "Libera Classes T4 + 7 Heróis Únicos (Kael, Aelira, Aurelia, Dante, Lucien, Rhea, Darian)",
                        5 => "Libera Classes T5 (Cavaleiro do Vazio, Núcleo Primordial) + Valerius, Nyra, Kieran, Gêmeos e Arconte do Éter",
                        _ => "Classes T1 (Sucateiro, Bio-Alquimista)"
                    };
                case SquadStructureBranch.MonsterDen:
                    return next switch
                    {
                        2 => "Libera Anfíbio-Meca & Flamingo-Prisma",
                        3 => "Libera Guardião Micélio Alfa & Planta Carnívora de Vyr",
                        4 => "Libera Serpe-Cristal Aérea de Vyr",
                        5 => "Libera Hidra Mecânica de ANU & Titã Fraturado de ANU",
                        _ => "Guaxinim-Sucateiro & Vespa-Drone"
                    };
                case SquadStructureBranch.ShipHangar:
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
                        3 => "Ativa projéteis explosivos de área (2,0m) contra hordas!",
                        4 => "Ativa alcance orbital anti-Cosmic contra naves de alta altitude!",
                        5 => "Canhão Solar Supremo (3,2m Splash + anti-aéreo/orbital letal)!",
                        _ => "Aumenta alcance, poder de fogo e blindagem de todas as torres"
                    };
                case SquadStructureBranch.MineRefinery:
                    return next switch
                    {
                        2 => "Libera Drone Coletor Aéreo (ignora obstáculos)",
                        3 => "Libera Golem Coletor Pesado de Koor",
                        _ => "Mais recursos coletados a cada viagem dos bots"
                    };
                case SquadStructureBranch.GeneralAltar:
                    return next switch
                    {
                        2 => "Fortifica o Altar dos Generais e amplia sua durabilidade contra cercos",
                        3 => "Consagra o Altar Nv.3 com blindagem reforçada para invocações",
                        4 => "Altar Arconde Nv.4 preparado para confrontos de alto risco",
                        5 => "Altar Supremo dos Generais Arconde (resistência máxima)",
                        _ => "Altar dos Generais Arconde ativo"
                    };
                default:
                    return $"Teto tecnológico elevado ao Nível {next}";
            }
        }
    }
}
