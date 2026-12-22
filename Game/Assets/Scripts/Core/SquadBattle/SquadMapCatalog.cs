using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>Decoração estática do mapa (o Presentation usa para montar rochas, árvores e cristais).</summary>
    public struct SquadDecor
    {
        public string Kind; // "rock", "tree", "cliff", "ruin"
        public Vec2 Pos;
        public float Scale;
        public float YawDeg;
    }

    public sealed class SquadMapLayout
    {
        public string Id;
        public string NamePt;
        public string DescriptionPt;
        public int WidthTiles;
        public int HeightTiles;
        public Vec2 ExpeditionStart;
        public Vec2 VoidStart;
        public readonly List<SquadDecor> Decor = new List<SquadDecor>();
        public float WorldSize => WidthTiles * SquadGrid.TileSize;
    }

    /// <summary>
    /// Primeiro mapa: “Fenda de Aurora” (168 m, 1x1 simétrico). Bases nos cantos SO (Expedição) e NE (Legião),
    /// expansões naturais guardadas por criaturas, cordilheiras que criam três rotas e o Dragão Ancestral no centro.
    /// </summary>
    public static class SquadMapCatalog
    {
        public const string AuroraRiftId = "fenda_de_aurora";
        public const int StartMinerals = 350;
        public const int StartMetals = 100;
        public const int StartWorkers = 5;

        public static SquadMapLayout AuroraRiftLayout()
        {
            var m = new SquadMapLayout
            {
                Id = AuroraRiftId,
                NamePt = "Fenda de Aurora",
                DescriptionPt = "Planalto cristalino de Terra Nova rasgado por uma fenda de éter. Três rotas, duas expansões por lado e o Dragão Mecânico Ancestral guardando o centro.",
                WidthTiles = 84,
                HeightTiles = 84,
            };
            m.ExpeditionStart = new Vec2(30f, 30f);
            m.VoidStart = Mirror(m, m.ExpeditionStart);
            return m;
        }

        public static Vec2 Mirror(SquadMapLayout m, Vec2 p) => new Vec2(m.WorldSize - p.X, m.WorldSize - p.Z);

        /// <summary>Monta o mapa completo na simulação. Retorna os ids dos campeões da Expedição.</summary>
        public static List<int> BuildAuroraRift(SquadBattleSim sim, SquadMapLayout m, IList<SquadHeroDef> expeditionHeroes, SquadHeroDef voidHero)
        {
            sim.ActiveMap = m;
            var heroIds = new List<int>();
            var g = sim.Grid;
            // Borda intransponível
            g.BlockRect(0, 0, m.WidthTiles - 1, 0); g.BlockRect(0, m.HeightTiles - 1, m.WidthTiles - 1, m.HeightTiles - 1);
            g.BlockRect(0, 0, 0, m.HeightTiles - 1); g.BlockRect(m.WidthTiles - 1, 0, m.WidthTiles - 1, m.HeightTiles - 1);

            // Cordilheiras (espelhadas) que formam as rotas: lateral esquerda, centro e lateral direita.
            var ridge = new List<Vec2[]>
            {
                new[] { new Vec2(18f, 118f), new Vec2(46f, 100f) },
                new[] { new Vec2(60f, 58f), new Vec2(66f, 48f) },
                new[] { new Vec2(96f, 22f), new Vec2(108f, 40f) },
            };
            foreach (var seg in ridge)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }
            // Rochas soltas
            var rocks = new[] { new Vec2(52f, 20f), new Vec2(20f, 54f), new Vec2(70f, 84f), new Vec2(84f, 70f), new Vec2(44f, 44f) };
            foreach (var r in rocks)
            {
                AddRock(sim, m, r, 2.4f);
                AddRock(sim, m, Mirror(m, r), 2.4f);
            }
            // Árvores decorativas (bosques nas bordas)
            var rng = new Random(42);
            for (int i = 0; i < 90; i++)
            {
                float t = (float)rng.NextDouble();
                Vec2 p;
                int side = i % 4;
                float inset = 5f + (float)rng.NextDouble() * 6f;
                p = side == 0 ? new Vec2(inset, t * m.WorldSize) : side == 1 ? new Vec2(m.WorldSize - inset, t * m.WorldSize)
                  : side == 2 ? new Vec2(t * m.WorldSize, inset) : new Vec2(t * m.WorldSize, m.WorldSize - inset);
                if (Vec2.Distance(p, m.ExpeditionStart) < 22f || Vec2.Distance(p, m.VoidStart) < 22f) continue;
                m.Decor.Add(new SquadDecor { Kind = "tree", Pos = p, Scale = 0.8f + (float)rng.NextDouble() * 0.7f, YawDeg = (float)rng.NextDouble() * 360f });
                g.BlockCircle(p, 1.2f);
            }

            sim.Player(SquadFaction.Expedition).Minerals = StartMinerals;
            sim.Player(SquadFaction.Expedition).Metals = StartMetals;
            sim.Player(SquadFaction.Void).Minerals = StartMinerals;
            sim.Player(SquadFaction.Void).Metals = StartMetals;

            BuildBase(sim, m, SquadFaction.Expedition, m.ExpeditionStart, false);
            BuildBase(sim, m, SquadFaction.Void, m.VoidStart, true);

            // Expansões naturais (sem centro de comando) — mesma geometria espelhada.
            var naturals = new[] { new Vec2(26f, 82f), new Vec2(82f, 26f) };
            foreach (var n in naturals)
            {
                AddMineralArc(sim, n, 7f, 5, 1100, 200f);
                AddMineralArc(sim, Mirror(m, n), 7f, 5, 1100, 20f);
                sim.SpawnResource(PlanetResourceType.Metals, n + new Vec2(8f, -3f), 900);
                sim.SpawnResource(PlanetResourceType.Metals, Mirror(m, n + new Vec2(8f, -3f)), 900);
            }

            // Acampamentos de criaturas (XP de campeão) — espelhados.
            AddCampPair(sim, m, "Charco dos Sapos", new Vec2(60f, 36f), "creep_sapo", "creep_sapo", "creep_sapo");
            AddCampPair(sim, m, "Ferro-Velho Selvagem", new Vec2(36f, 78f), "creep_guaxinim", "creep_guaxinim", "creep_sapo");
            AddCampPair(sim, m, "Ferro-Velho do Leste", new Vec2(78f, 36f), "creep_guaxinim", "creep_guaxinim", "creep_sapo");
            AddCampPair(sim, m, "Toca de Obsidiana", new Vec2(58f, 104f), "creep_cao", "creep_cao", "creep_espreitador");
            AddCampPair(sim, m, "Ninho das Serpes", new Vec2(104f, 58f), "creep_wyvern", "creep_espreitador");
            sim.AddCreepCamp("Trono do Dragão Ancestral", new Vec2(m.WorldSize * 0.5f, m.WorldSize * 0.5f), "creep_dragao");

            // Campeões
            if (expeditionHeroes != null)
            {
                for (int i = 0; i < expeditionHeroes.Count; i++)
                {
                    var h = sim.SpawnHero(expeditionHeroes[i], m.ExpeditionStart + new Vec2(9f + i * 1.8f, 7f - i * 1.8f));
                    if (h != null) heroIds.Add(h.Id);
                }
            }
            if (voidHero != null) sim.SpawnHero(voidHero, m.VoidStart - new Vec2(9f, 7f));
            // A Legião começa com uma pequena guarda (compensa a Party de 3 campeões).
            sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, m.VoidStart - new Vec2(11f, 4f));
            sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, m.VoidStart - new Vec2(4f, 11f));
            sim.SpawnUnit(SquadCatalog.VoidRanged, SquadFaction.Void, m.VoidStart - new Vec2(10f, 10f));
            sim.RecomputeSupply();
            sim.Tick(SquadBattleSim.FixedStep); // névoa inicial
            return heroIds;
        }

        // ── MODO CONQUISTA PLANETÁRIA (StarCraft + LoL + Warcraft) ─────────────

        public static SquadMapLayout PlanetaryConquestLayout(string planetId, string planetName, int planetTier)
        {
            string label = string.IsNullOrWhiteSpace(planetName) ? "Planeta Hostil" : planetName;
            var m = new SquadMapLayout
            {
                Id = "conquista_" + (string.IsNullOrWhiteSpace(planetId) ? "planet" : planetId),
                NamePt = "Conquista de " + label,
                DescriptionPt = $"Batalha de Conquista Planetária (Tier {Math.Max(1, planetTier)}) — Base ANU vs Base Arconde em 3 rotas (Topo, Meio e Baixo) com ondas automáticas, torres evoluíveis, 22 Classes + Heróis Únicos, Monstros, Naves Aéreas e Coletores Warcraft.",
                WidthTiles = 96,
                HeightTiles = 96,
            };
            m.ExpeditionStart = new Vec2(32f, 32f);
            m.VoidStart = Mirror(m, m.ExpeditionStart);
            return m;
        }

        /// <summary>
        /// Monta o campo de batalha completo da Conquista Planetária:
        /// Base ANU (SO) com modelos 3D da Terra Nova + Áurea-Nexo vs Base Arconde (NE) + Generais Especiais do Arconde,
        /// 3 rotas com torres defensivas, 3 ramos de produção (Classes/Monstros/Naves), coletores Warcraft e ondas automáticas LoL.
        /// </summary>
        public static List<int> BuildPlanetaryConquest(
            SquadBattleSim sim,
            SquadMapLayout m,
            string planetId,
            string planetName,
            int planetTier,
            IList<SquadHeroDef> expeditionHeroes,
            IList<SquadArchonGeneralDef> defendingGenerals = null)
        {
            SquadConquestCatalog.EnsureInitialized();
            sim.IsPlanetaryConquestMode = true;
            sim.TargetPlanetId = planetId ?? "";
            sim.TargetPlanetName = string.IsNullOrWhiteSpace(planetName) ? "Planeta Alvo" : planetName;
            sim.ActiveMap = m;
            sim.DefendingGenerals.Clear();

            var generals = (defendingGenerals != null && defendingGenerals.Count > 0)
                ? new List<SquadArchonGeneralDef>(defendingGenerals)
                : SquadConquestCatalog.GetDefendingGeneralsForPlanet(planetId, planetTier);
            sim.DefendingGenerals.AddRange(generals);

            var heroIds = new List<int>();
            var g = sim.Grid;
            // Borda intransponível
            g.BlockRect(0, 0, m.WidthTiles - 1, 0);
            g.BlockRect(0, m.HeightTiles - 1, m.WidthTiles - 1, m.HeightTiles - 1);
            g.BlockRect(0, 0, 0, m.HeightTiles - 1);
            g.BlockRect(m.WidthTiles - 1, 0, m.WidthTiles - 1, m.HeightTiles - 1);

            // Cordilheiras que delineiam claramente as 3 rotas (Topo, Meio, Baixo) — naves aéreas sobrevoam!
            float ws = m.WorldSize;
            var ridges = new List<Vec2[]>
            {
                new[] { new Vec2(46f, 82f), new Vec2(62f, 108f) },
                new[] { new Vec2(82f, 46f), new Vec2(108f, 62f) },
                new[] { new Vec2(60f, 134f), new Vec2(82f, 128f) },
            };
            foreach (var seg in ridges)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }

            // Rochas e ruínas estratégicas
            var rocks = new[] { new Vec2(56f, 24f), new Vec2(24f, 56f), new Vec2(78f, 94f), new Vec2(94f, 78f) };
            foreach (var r in rocks)
            {
                AddRock(sim, m, r, 2.3f);
                AddRock(sim, m, Mirror(m, r), 2.3f);
            }

            // Vegetação nas bordas
            int seedHash = (planetId ?? "conquest").GetHashCode();
            var rng = new Random(seedHash);
            for (int i = 0; i < 84; i++)
            {
                float t = (float)rng.NextDouble();
                int side = i % 4;
                float inset = 5f + (float)rng.NextDouble() * 5.5f;
                Vec2 p = side == 0 ? new Vec2(inset, t * ws)
                    : side == 1 ? new Vec2(ws - inset, t * ws)
                    : side == 2 ? new Vec2(t * ws, inset)
                    : new Vec2(t * ws, ws - inset);
                if (Vec2.Distance(p, m.ExpeditionStart) < 28f || Vec2.Distance(p, m.VoidStart) < 28f) continue;
                m.Decor.Add(new SquadDecor { Kind = "tree", Pos = p, Scale = 0.85f + (float)rng.NextDouble() * 0.65f, YawDeg = (float)rng.NextDouble() * 360f });
                g.BlockCircle(p, 1.1f);
            }

            int tier = Math.Max(1, planetTier);
            var anu = sim.Player(SquadFaction.Expedition);
            var archon = sim.Player(SquadFaction.Void);
            bool isTerraNova = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planetId);
            sim.IsTerraNovaMode = isTerraNova;
            if (isTerraNova)
                sim.TerraNovaTutorial = new TerraNovaRtsTutorialState();

            anu.Minerals = 650;
            anu.Metals = 320;
            anu.Organic = 120;
            archon.Minerals = 550 + tier * 90;
            archon.Metals = 260 + tier * 60;
            archon.Organic = 100;

            // Planetas de tier mais alto começam com fortificações Arconde mais robustas
            if (tier >= 4)
            {
                archon.SetStructureLevel(SquadStructureBranch.Citadel, 2);
                archon.SetStructureLevel(SquadStructureBranch.Tower, 2);
            }

            // ── BASE ANU (SO) ────────────────────────────────────────────────────
            BuildConquestAnuBase(sim, m, m.ExpeditionStart);

            // ── BASE ARCONDE (NE) ────────────────────────────────────────────────
            BuildConquestArchonBase(sim, m, m.VoidStart);

            // Expansões naturais (Minerais + Matéria Orgânica + Metais) nas laterais — estilo WC3/StarCraft
            var naturals = new[] { new Vec2(28f, ws * 0.50f), new Vec2(ws * 0.50f, 28f) };
            foreach (var n in naturals)
            {
                AddMineralArc(sim, n, 7.5f, 5, 1500, 200f);
                AddMineralArc(sim, Mirror(m, n), 7.5f, 5, 1500, 20f);
                sim.SpawnResource(PlanetResourceType.Metals, n + new Vec2(7f, -4f), 1200);
                sim.SpawnResource(PlanetResourceType.Metals, Mirror(m, n + new Vec2(7f, -4f)), 1200);
                sim.SpawnResource(PlanetResourceType.OrganicMatter, n + new Vec2(-5f, -6f), 1300);
                sim.SpawnResource(PlanetResourceType.OrganicMatter, n + new Vec2(3f, 6f), 1300);
                sim.SpawnResource(PlanetResourceType.OrganicMatter, Mirror(m, n + new Vec2(-5f, -6f)), 1300);
                sim.SpawnResource(PlanetResourceType.OrganicMatter, Mirror(m, n + new Vec2(3f, 6f)), 1300);
            }

            // Expansões disputadas de flanco (alta recompensa de Minerais & Orgânica para controle de território)
            var contested = new Vec2(36f, ws - 36f);
            AddMineralArc(sim, contested, 7f, 5, 1750, 120f);
            AddMineralArc(sim, Mirror(m, contested), 7f, 5, 1750, 300f);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, contested + new Vec2(5f, 5f), 1500);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, Mirror(m, contested + new Vec2(5f, 5f)), 1500);
            sim.SpawnResource(PlanetResourceType.Metals, contested + new Vec2(-5f, -5f), 1400);
            sim.SpawnResource(PlanetResourceType.Metals, Mirror(m, contested + new Vec2(-5f, -5f)), 1400);

            // Acampamentos neutros na selva entre rotas (XP de heróis & controle de mapa)
            AddCampPair(sim, m, "Charco dos Sapos", new Vec2(62f, 40f), "creep_sapo", "creep_sapo", "creep_sapo");
            AddCampPair(sim, m, "Sucata Selvagem", new Vec2(42f, 94f), "creep_guaxinim", "creep_guaxinim", "creep_sapo");
            AddCampPair(sim, m, "Toca Cristalina", new Vec2(94f, 42f), "creep_cao", "creep_cao", "creep_espreitador");
            sim.AddCreepCamp("Altar do Dragão Cósmico", new Vec2(ws * 0.5f, ws * 0.5f), "creep_dragao");

            // Heróis do Jogador (Party real)
            if (expeditionHeroes != null)
            {
                for (int i = 0; i < expeditionHeroes.Count; i++)
                {
                    var h = sim.SpawnHero(expeditionHeroes[i], m.ExpeditionStart + new Vec2(12f + i * 2.1f, 10f - i * 1.9f));
                    if (h != null) heroIds.Add(h.Id);
                }
            }

            // Generais Especiais do Arconde (força contrária na Base Arconde)
            for (int i = 0; i < generals.Count; i++)
            {
                var gen = generals[i];
                if (gen?.HeroDef == null) continue;
                var gh = sim.SpawnHero(gen.HeroDef, m.VoidStart - new Vec2(12f + i * 2.5f, 10f - i * 2.2f));
                if (gh != null && tier >= 3)
                {
                    gh.Level = Math.Min(SquadCombatRules.MaxHeroLevel, 1 + (tier - 2));
                    sim.RefreshHeroStats(gh, true);
                }
            }

            // Pequena vanguarda inicial de cada lado
            sim.SpawnUnit("anu_cls_sucateiro", SquadFaction.Expedition, m.ExpeditionStart + new Vec2(15f, 15f));
            sim.SpawnUnit("anu_cls_bio_alquimista", SquadFaction.Expedition, m.ExpeditionStart + new Vec2(13f, 17f));
            sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, m.VoidStart - new Vec2(15f, 15f));
            sim.SpawnUnit(SquadCatalog.VoidRanged, SquadFaction.Void, m.VoidStart - new Vec2(13f, 17f));
            sim.SpawnUnit("arc_mon_khardun_scout_weak", SquadFaction.Void, m.VoidStart - new Vec2(17f, 13f));

            // Ondas automáticas LoL configuradas e ativas (1ª onda após 6 segundos!)
            SquadLaneWaveSystem.ConfigureDefaultLineups(anu);
            SquadLaneWaveSystem.ConfigureDefaultLineups(archon);
            anu.WaveConfig.AutoWavesEnabled = true;
            anu.WaveConfig.WaveIntervalSeconds = 26f;
            anu.WaveConfig.WaveTimer = 6f;
            archon.WaveConfig.AutoWavesEnabled = true;
            archon.WaveConfig.WaveIntervalSeconds = Math.Max(18f, 28f - tier * 1.5f);
            archon.WaveConfig.WaveTimer = 6.5f;

            sim.RecomputeSupply();
            sim.Tick(SquadBattleSim.FixedStep);
            return heroIds;
        }

        private static void BuildConquestAnuBase(SquadBattleSim sim, SquadMapLayout m, Vec2 start)
        {
            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, start, complete: true);
            sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, start + new Vec2(12f, 2f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.ExpMonsterDen, SquadFaction.Expedition, start + new Vec2(2f, 12f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.ExpShipHangar, SquadFaction.Expedition, start + new Vec2(-8f, 12f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.ExpMineRefinery, SquadFaction.Expedition, start + new Vec2(12f, -8f), complete: true);
            sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, start + new Vec2(-10f, -2f), complete: true);
            sim.PlaceBuilding(SquadCatalog.ExpForge, SquadFaction.Expedition, start + new Vec2(2f, -12f), complete: true);

            // Torres defensivas nas 3 rotas (Top, Mid, Bot) + Torre Avançada no Meio
            sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, start + new Vec2(6f, 24f), complete: true);
            sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, start + new Vec2(22f, 22f), complete: true);
            sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, start + new Vec2(24f, 6f), complete: true);
            sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, new Vec2(m.WorldSize * 0.34f, m.WorldSize * 0.34f), complete: true);

            // Linha de Cristais, Metais & Matéria Orgânica atrás da Cidadela ANU
            AddMineralArc(sim, main.Pos, 14f, 7, 1800, 200f);
            sim.SpawnResource(PlanetResourceType.Metals, main.Pos + new Vec2(3f, -15f), 1500);
            sim.SpawnResource(PlanetResourceType.Metals, main.Pos + new Vec2(-15f, 3f), 1500);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, main.Pos + new Vec2(-13f, -11f), 1400);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, main.Pos + new Vec2(8f, -14f), 1400);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, main.Pos + new Vec2(-14f, 8f), 1400);

            // 5 Robôs Mineradores / Coletores (Minerais, Matéria Orgânica e Metais)
            var collectorIds = new[]
            {
                SquadCatalog.ExpWorker,
                SquadCatalog.ExpWorker,
                SquadCatalog.ExpWorker,
                SquadConquestCatalog.ExpWorkerDrone,
                SquadConquestCatalog.ExpWorkerGolem
            };
            for (int i = 0; i < collectorIds.Length; i++)
            {
                var w = sim.SpawnUnit(collectorIds[i], SquadFaction.Expedition, main.Pos + new Vec2(5f + i * 1.1f, -5f - i * 0.7f));
                var rType = i == 2 ? PlanetResourceType.OrganicMatter : (i >= 3 ? PlanetResourceType.Metals : PlanetResourceType.Minerals);
                var node = sim.NearestResource(w.Pos, rType, 45f) ?? sim.NearestResource(w.Pos, PlanetResourceType.Minerals, 50f);
                if (node != null) sim.IssueOrder(w, SquadOrder.Gather(node.Id));
            }
            sim.SetRally(main, start + new Vec2(10f, 10f), 0);
        }

        private static void BuildConquestArchonBase(SquadBattleSim sim, SquadMapLayout m, Vec2 start)
        {
            var main = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, start, complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidBarracks, SquadFaction.Void, start + new Vec2(-12f, -2f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.VoidMonsterPit, SquadFaction.Void, start + new Vec2(-2f, -12f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.VoidShipyard, SquadFaction.Void, start + new Vec2(8f, -12f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.VoidMineExtractor, SquadFaction.Void, start + new Vec2(-12f, 8f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidSupply, SquadFaction.Void, start + new Vec2(10f, 2f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidForge, SquadFaction.Void, start + new Vec2(-2f, 12f), complete: true);

            // Torres Espinho Arconde nas 3 rotas (Top, Mid, Bot) + Torre Avançada no Meio
            sim.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, start + new Vec2(-6f, -24f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, start + new Vec2(-22f, -22f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, start + new Vec2(-24f, -6f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, new Vec2(m.WorldSize * 0.66f, m.WorldSize * 0.66f), complete: true);

            // Recursos da Base Arconde (Minerais, Metais e Matéria Orgânica)
            AddMineralArc(sim, main.Pos, 14f, 7, 1800, 20f);
            sim.SpawnResource(PlanetResourceType.Metals, main.Pos + new Vec2(-3f, 15f), 1500);
            sim.SpawnResource(PlanetResourceType.Metals, main.Pos + new Vec2(15f, -3f), 1500);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, main.Pos + new Vec2(13f, 11f), 1400);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, main.Pos + new Vec2(-8f, 14f), 1400);

            for (int i = 0; i < StartWorkers; i++)
            {
                var w = sim.SpawnUnit(SquadCatalog.VoidWorker, SquadFaction.Void, main.Pos + new Vec2(-5f - i * 1.1f, 5f + i * 0.7f));
                var rType = i >= 3 ? PlanetResourceType.Metals : PlanetResourceType.Minerals;
                var node = sim.NearestResource(w.Pos, rType, 45f) ?? sim.NearestResource(w.Pos, PlanetResourceType.Minerals, 50f);
                if (node != null) sim.IssueOrder(w, SquadOrder.Gather(node.Id));
            }
            sim.SetRally(main, start - new Vec2(10f, 10f), 0);
        }

        private static void BuildBase(SquadBattleSim sim, SquadMapLayout m, SquadFaction f, Vec2 start, bool mirrored)
        {
            var main = sim.PlaceBuilding(SquadCatalog.MainOf(f), f, start, complete: true);
            // Linha de cristais atrás do centro (voltada para o canto do mapa)
            AddMineralArc(sim, main.Pos, 12f, 7, 1500, mirrored ? 20f : 200f);
            var metalA = mirrored ? main.Pos + new Vec2(-2f, 13f) : main.Pos + new Vec2(2f, -13f);
            var metalB = mirrored ? main.Pos + new Vec2(13f, -2f) : main.Pos + new Vec2(-13f, 2f);
            sim.SpawnResource(PlanetResourceType.Metals, metalA, 1200);
            sim.SpawnResource(PlanetResourceType.Metals, metalB, 1200);
            for (int i = 0; i < StartWorkers; i++)
            {
                var dir = mirrored ? new Vec2(-1f, -1f) : new Vec2(1f, 1f);
                var w = sim.SpawnUnit(SquadCatalog.WorkerOf(f), f, main.Pos + dir * 6f + new Vec2(i * 1.1f - 2.2f, -(i * 1.1f - 2.2f)));
                var node = sim.NearestResource(w.Pos, PlanetResourceType.Minerals, 40f);
                if (node != null) sim.IssueOrder(w, SquadOrder.Gather(node.Id));
            }
            sim.SetRally(main, main.Pos + (mirrored ? new Vec2(-7f, -7f) : new Vec2(7f, 7f)), 0);
        }

        private static void AddMineralArc(SquadBattleSim sim, Vec2 center, float radius, int count, int amount, float startDeg)
        {
            for (int i = 0; i < count; i++)
            {
                double a = (startDeg + i * (60.0 / Math.Max(1, count - 1)) - 5.0) * Math.PI / 180.0;
                var p = center + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * radius;
                sim.SpawnResource(PlanetResourceType.Minerals, p, amount);
            }
        }

        private static void AddCampPair(SquadBattleSim sim, SquadMapLayout m, string name, Vec2 p, params string[] creeps)
        {
            sim.AddCreepCamp(name, p, creeps);
            sim.AddCreepCamp(name + " II", Mirror(m, p), creeps);
        }

        private static void AddRidge(SquadBattleSim sim, SquadMapLayout m, Vec2 a, Vec2 b)
        {
            float len = Vec2.Distance(a, b);
            int steps = Math.Max(2, (int)(len / 3f));
            for (int i = 0; i <= steps; i++)
            {
                var p = Vec2.Lerp(a, b, i / (float)steps);
                sim.Grid.BlockCircle(p, 3.2f);
                m.Decor.Add(new SquadDecor { Kind = "cliff", Pos = p, Scale = 2.6f + (i % 3) * 0.4f, YawDeg = i * 47f });
            }
        }

        private static void AddRock(SquadBattleSim sim, SquadMapLayout m, Vec2 p, float r)
        {
            sim.Grid.BlockCircle(p, r);
            m.Decor.Add(new SquadDecor { Kind = "rock", Pos = p, Scale = r, YawDeg = p.X * 13f });
        }
    }
}
