using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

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
