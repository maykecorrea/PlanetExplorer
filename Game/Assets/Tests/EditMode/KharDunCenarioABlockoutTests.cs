using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class KharDunCenarioABlockoutTests
    {
        [Test]
        public void Grid72x44_AllThreePaths_AllArenas_AndAllRequiredSockets_AreValidAndReachable()
        {
            var grid = KharDunCenarioAGridData.Build();
            Assert.AreEqual(72, KharDunCenarioAGridData.Width);
            Assert.AreEqual(44, KharDunCenarioAGridData.Height);
            Assert.AreEqual(3.2f, KharDunCenarioAGridData.TileSizeMeters, 0.001f); // v2: mapa 4× maior
            Assert.AreEqual(1.6f, PlanetDiscover.Presentation.SkillDeliveryRules.TileMeters, 0.001f);       // alcance de skill inalterado
            Assert.AreEqual(0.45f, KharDunCenarioAGridData.HeightStepMeters, 0.001f);

            // 1. Confirma que TODOS os sockets oficiais da Seção 3 existem e estão em tiles andáveis
            string[] requiredSockets =
            {
                "Socket_CrashedShip", "Socket_PlayerSpawn",
                "Socket_Camp_Shelter", "Socket_Camp_Hearth", "Socket_Camp_Supplies",
                "Socket_Wreckage_01", "Socket_Wreckage_02", "Socket_Wreckage_03", "Socket_Wreckage_04",
                "Socket_Wreckage_05", "Socket_Wreckage_06", "Socket_Wreckage_07", "Socket_Wreckage_08",
                "Socket_Encounter_C1_Enemy_01", "Socket_Encounter_C1_Enemy_02", "Socket_Encounter_C1_Enemy_03",
                "Socket_Chest_C", "Socket_MiniBoss_C", "Socket_Checkpoint_C",
                "Socket_Encounter_M1_Enemy_01", "Socket_Encounter_M1_Enemy_02", "Socket_Encounter_M1_Enemy_03",
                "Socket_Encounter_M2_Enemy_01", "Socket_Encounter_M2_Enemy_02", "Socket_Encounter_M2_Enemy_03",
                "Socket_Encounter_M3_Enemy_01", "Socket_Encounter_M3_Enemy_02", "Socket_Encounter_M3_Enemy_03",
                "Socket_MiniBoss_M", "Socket_Chest_M",
                "Socket_Encounter_B1_Enemy_01", "Socket_Encounter_B1_Enemy_02", "Socket_Encounter_B1_Enemy_03",
                "Socket_Encounter_B2_Enemy_01", "Socket_Encounter_B2_Enemy_02", "Socket_Encounter_B2_Enemy_03",
                "Socket_Encounter_B3_Enemy_01", "Socket_Encounter_B3_Enemy_02", "Socket_Encounter_B3_Enemy_03",
                "Socket_Checkpoint_B", "Socket_MiniBoss_B",
                "Socket_Checkpoint_Juncao", "Socket_CaveEntrance_Arch", "Trigger_ToCenarioB", "Socket_Personagem_Leste"
            };

            var reached = grid.ComputeReachableFromSpawn(maxStepDelta: 1);
            foreach (string req in requiredSockets)
            {
                var s = grid.Sockets.Find(x => x.Name == req);
                Assert.IsNotNull(s, $"Socket obrigatório ausente: {req}");
                Assert.IsTrue(grid.Walkable[s.GridX, s.GridY], $"Socket {req} em ({s.GridX},{s.GridY}) está fora da área andável!");
                Assert.IsTrue(reached[s.GridX, s.GridY], $"Socket {req} em ({s.GridX},{s.GridY}) NÃO é alcançável a pé a partir de Socket_PlayerSpawn!");
            }

            // 2. Confirma que TODAS as 10 arenas (7 encontros + 3 mini-chefes) têm >= 2 níveis táticos de altura
            Assert.AreEqual(10, grid.Arenas.Count, "Devem existir 7 arenas de encontro + 3 arenas de mini-chefe!");
            foreach (var arena in grid.Arenas)
            {
                var heights = new HashSet<int>();
                for (int x = arena.MinX; x <= arena.MaxX; x++)
                for (int y = arena.MinY; y <= arena.MaxY; y++)
                {
                    if (grid.Walkable[x, y])
                    {
                        heights.Add(grid.ElevationSteps[x, y]);
                        Assert.That(grid.ElevationSteps[x, y], Is.InRange(0, 3), $"Altura andável fora de 0..3 na arena {arena.ArenaId}");
                    }
                }
                Assert.GreaterOrEqual(heights.Count, 2, $"Arena {arena.ArenaId} precisa ter pelo menos 2 níveis táticos de altura!");
                Assert.That(arena.MinEnemyLevel, Is.InRange(KharDunCenarioAGridData.CenarioAMinEnemyLevel, KharDunCenarioAGridData.CenarioAMaxEnemyLevel));
                Assert.That(arena.MaxEnemyLevel, Is.InRange(KharDunCenarioAGridData.CenarioAMinEnemyLevel, KharDunCenarioAGridData.CenarioAMaxEnemyLevel));
            }

            // Confirma faixa de nível progressiva por profundidade: Cenário A (1..5) e Cenário B (4..6)
            Assert.AreEqual(1, KharDunCenarioAGridData.CenarioAMinEnemyLevel);
            Assert.AreEqual(7, KharDunCenarioAGridData.CenarioAMaxEnemyLevel);
            Assert.AreEqual(8, KharDunCenarioAGridData.CenarioBMinEnemyLevel);
            Assert.AreEqual(13, KharDunCenarioAGridData.CenarioBMaxEnemyLevel);

            // 3. Confirma massas de rocha não-andáveis (altura 3..6) separando Norte↔Meio e Meio↔Sul
            Assert.IsFalse(grid.Walkable[28, 13], "Bloco de rocha entre Norte e Meio deve ser não-andável!");
            Assert.That(grid.ElevationSteps[28, 13], Is.InRange(3, 6));
            Assert.IsFalse(grid.Walkable[32, 29], "Bloco de rocha entre Meio e Sul deve ser não-andável!");
            Assert.That(grid.ElevationSteps[32, 29], Is.InRange(3, 6));
        }

        [Test]
        public void Grid72x44_NoWalkableTwoStepInvisibleWalls()
        {
            var grid = KharDunCenarioAGridData.Build();
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };
            var bad = new List<string>();
            for (int x = 0; x < KharDunCenarioAGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioAGridData.Height; y++)
            {
                if (!grid.Walkable[x, y]) continue;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + dx[k], ny = y + dy[k];
                    if (nx < 0 || nx >= KharDunCenarioAGridData.Width || ny < 0 || ny >= KharDunCenarioAGridData.Height) continue;
                    if (!grid.Walkable[nx, ny]) continue;
                    int diff = grid.ElevationSteps[nx, ny] - grid.ElevationSteps[x, y];
                    if (diff >= 2)
                        bad.Add($"({x},{y}) e={grid.ElevationSteps[x, y]} -> ({nx},{ny}) e={grid.ElevationSteps[nx, ny]} (+{diff})");
                }
            }
            Assert.IsEmpty(bad, "Degraus >= 2 entre tiles andáveis viram parede invisível:\n" + string.Join("\n", bad));
        }

        [Test]
        public void Scene_KharDun_CenarioA_ExistsOnDisk()
        {
            string sceneFullPath = Path.Combine(Application.dataPath, "Scenes", "Scene_KharDun_CenarioA.unity");
            Assert.IsTrue(File.Exists(sceneFullPath), $"Cena {sceneFullPath} precisa estar criada!");
        }
    }
}
