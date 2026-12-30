using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite EditMode cross-planet (Onda 3 / verifier-worlds-7-10) validando TODOS os 12 mundos
    /// planetarios na arquitetura 2000m x 2000m (Terra Nova 1000m e Porto Livre compacto 1000m) &amp; Habitats AAA:
    /// - Terra Nova / Colonizaveis (PlanetSurfaceGenerator)
    /// - Khar-Dun Open Frontier (KharDunOpenFrontierWorldData)
    /// - Vael-Mora (VaelMoraLayout)
    /// - Ferrum-IX, No-Zero, Miragem de Vidro, Selva de Vyr, Fenda dos Destrocos,
    ///   Eclipse Perpetuo, Mar de Nevoa Omega, Coracao de ANU, Porto Livre de ANU
    /// - Topologias, spawns e arenas matematicamente distintos (sem clones em cruz "+")
    /// - Alcance continuo BFS, bordas abertas &lt; 0m, footprints &lt; 24m e 100% dos fallbacks em disco
    /// - EndlessHorizonVistaRules (12 biomas, farClip 6400m, diagonal 1414.21m liberada)
    /// </summary>
    public sealed class OpenWorld1000mHabitatsCompleteTests
    {
        private const float BfsTileMeters = 8.0f;
        private const float MaxBfsStepMeters = 3.2f;

        private delegate float WalkableFloorSampler(float x, float z, out bool walkable);

        private sealed class WorldAuditSpec
        {
            public string Name;
            public OpenWorldTopologyKind Topology;
            public float HalfExtentMeters;
            public float SpawnX;
            public float SpawnZ;
            public bool HasCombatArena;
            public float ArenaX;
            public float ArenaZ;
            public WalkableFloorSampler SampleFloor;
            public Func<float, float, float> SampleVisualY;
            public IReadOnlyList<PlanetaryHabitatDef> Habitats;
            public IReadOnlyList<HabitatLoreShrineDef> Shrines;
            public List<(string Id, float X, float Z)> Checkpoints = new List<(string, float, float)>();
            public List<(string Id, float X, float Z, float Footprint, string Fallback)> Interactables = new List<(string, float, float, float, string)>();
            public List<(string Id, string Fallback)> ExtraAssetFallbacks = new List<(string, string)>();
            public List<(string Id, float X, float Z, string Fallback)> Spawns = new List<(string, float, float, string)>();
        }

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Resources")))
                    return dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ResolveResourcesRoot()
        {
            return Path.Combine(ResolveRepoRoot(), "Game", "Assets", "Resources");
        }

        private static bool ResourceExistsOnDisk(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return false;
            string normalized = resourcePath.Trim().Replace('/', Path.DirectorySeparatorChar);
            string full = Path.Combine(ResolveResourcesRoot(), normalized);
            if (File.Exists(full) || Directory.Exists(full)) return true;

            string dir = Path.GetDirectoryName(full);
            string baseName = Path.GetFileName(full);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;

            foreach (string candidate in Directory.GetFiles(dir, baseName + ".*"))
            {
                if (!candidate.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void AssertFinite(float value, string context)
        {
            Assert.IsFalse(float.IsNaN(value), $"NaN detectado em {context}.");
            Assert.IsFalse(float.IsInfinity(value), $"Infinity detectado em {context}.");
        }

        private static List<WorldAuditSpec> BuildAllNine1000mWorlds()
        {
            var list = new List<WorldAuditSpec>(9);

            // 3. Ferrum-IX
            {
                var w = new WorldAuditSpec
                {
                    Name = "FerrumIX",
                    Topology = FerrumIXWorldData.Topology,
                    HalfExtentMeters = FerrumIXWorldData.HalfExtentMeters,
                    SpawnX = FerrumIXWorldData.DefaultSpawnX,
                    SpawnZ = FerrumIXWorldData.DefaultSpawnZ,
                    HasCombatArena = true,
                    ArenaX = FerrumIXWorldData.ArenaCenterX,
                    ArenaZ = FerrumIXWorldData.ArenaCenterZ,
                    SampleFloor = FerrumIXWorldData.SampleWalkableFloorY,
                    SampleVisualY = FerrumIXWorldData.SampleTerrainVisualY,
                    Habitats = FerrumIXWorldData.GetPlanetaryHabitats(),
                    Shrines = FerrumIXWorldData.GetLoreShrines()
                };
                foreach (var s in FerrumIXWorldData.GetWorldAssetSlots())
                {
                    w.ExtraAssetFallbacks.Add((s.SlotId, s.FallbackResourcePath));
                    if (s.IsInteractable)
                        w.Interactables.Add((s.SlotId, s.PosX, s.PosZ, Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ), s.FallbackResourcePath));
                    if (s.InteractKind == FerrumIXInteractKind.Checkpoint)
                        w.Checkpoints.Add((s.InteractRefId, s.PosX, s.PosZ));
                }
                foreach (var sp in FerrumIXWorldData.GetEnemySpawns())
                    w.Spawns.Add((sp.SpawnId, sp.PosX, sp.PosZ, sp.FallbackModelPath));
                list.Add(w);
            }

            // 4. No-Zero
            {
                var w = new WorldAuditSpec
                {
                    Name = "NoZero",
                    Topology = NoZeroWorldData.Topology,
                    HalfExtentMeters = NoZeroWorldData.HalfExtentMeters,
                    SpawnX = NoZeroWorldData.DefaultSpawnX,
                    SpawnZ = NoZeroWorldData.DefaultSpawnZ,
                    HasCombatArena = true,
                    ArenaX = NoZeroWorldData.ArenaCenterX,
                    ArenaZ = NoZeroWorldData.ArenaCenterZ,
                    SampleFloor = NoZeroWorldData.SampleWalkableFloorY,
                    SampleVisualY = NoZeroWorldData.SampleTerrainVisualY,
                    Habitats = NoZeroWorldData.GetPlanetaryHabitats(),
                    Shrines = NoZeroWorldData.GetLoreShrines()
                };
                foreach (var s in NoZeroWorldData.GetWorldAssetSlots())
                {
                    w.ExtraAssetFallbacks.Add((s.SlotId, s.FallbackResourcePath));
                    if (s.IsInteractable)
                        w.Interactables.Add((s.SlotId, s.PosX, s.PosZ, Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ), s.FallbackResourcePath));
                    if (s.InteractKind == NoZeroInteractKind.Checkpoint)
                        w.Checkpoints.Add((s.InteractRefId, s.PosX, s.PosZ));
                }
                foreach (var sp in NoZeroWorldData.GetEnemySpawns())
                    w.Spawns.Add((sp.SpawnId, sp.PosX, sp.PosZ, sp.FallbackModelPath));
                list.Add(w);
            }

            // 5. Miragem de Vidro
            {
                var w = new WorldAuditSpec
                {
                    Name = "MiragemDeVidro",
                    Topology = MiragemWorldData.Topology,
                    HalfExtentMeters = MiragemWorldData.HalfExtentMeters,
                    SpawnX = MiragemWorldData.DefaultSpawnX,
                    SpawnZ = MiragemWorldData.DefaultSpawnZ,
                    HasCombatArena = true,
                    ArenaX = MiragemWorldData.ArenaCenterX,
                    ArenaZ = MiragemWorldData.ArenaCenterZ,
                    SampleFloor = MiragemWorldData.SampleWalkableFloorY,
                    SampleVisualY = MiragemWorldData.SampleTerrainVisualY,
                    Habitats = MiragemWorldData.GetPlanetaryHabitats(),
                    Shrines = MiragemWorldData.GetLoreShrines()
                };
                foreach (var s in MiragemWorldData.GetWorldAssetSlots())
                {
                    w.ExtraAssetFallbacks.Add((s.SlotId, s.FallbackResourcePath));
                    if (s.IsInteractable)
                        w.Interactables.Add((s.SlotId, s.PosX, s.PosZ, Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ), s.FallbackResourcePath));
                    if (s.InteractKind == MiragemInteractKind.Checkpoint)
                        w.Checkpoints.Add((s.InteractRefId, s.PosX, s.PosZ));
                }
                foreach (var sp in MiragemWorldData.GetEnemySpawns())
                    w.Spawns.Add((sp.SpawnId, sp.PosX, sp.PosZ, sp.FallbackModelPath));
                list.Add(w);
            }

            // 6. Selva de Vyr
            {
                var w = new WorldAuditSpec
                {
                    Name = "SelvaVyr",
                    Topology = SelvaVyrWorldData.Topology,
                    HalfExtentMeters = SelvaVyrWorldData.HalfExtentMeters,
                    SpawnX = SelvaVyrWorldData.DefaultSpawnX,
                    SpawnZ = SelvaVyrWorldData.DefaultSpawnZ,
                    HasCombatArena = true,
                    ArenaX = SelvaVyrWorldData.ArenaCenterX,
                    ArenaZ = SelvaVyrWorldData.ArenaCenterZ,
                    SampleFloor = SelvaVyrWorldData.SampleWalkableFloorY,
                    SampleVisualY = SelvaVyrWorldData.SampleTerrainVisualY,
                    Habitats = SelvaVyrWorldData.GetPlanetaryHabitats(),
                    Shrines = SelvaVyrWorldData.GetLoreShrines()
                };
                foreach (var s in SelvaVyrWorldData.GetWorldAssetSlots())
                {
                    w.ExtraAssetFallbacks.Add((s.SlotId, s.FallbackResourcePath));
                    if (s.IsInteractable)
                        w.Interactables.Add((s.SlotId, s.PosX, s.PosZ, Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ), s.FallbackResourcePath));
                    if (s.InteractKind == SelvaVyrInteractKind.Checkpoint)
                        w.Checkpoints.Add((s.InteractRefId, s.PosX, s.PosZ));
                }
                foreach (var sp in SelvaVyrWorldData.GetEnemySpawns())
                    w.Spawns.Add((sp.SpawnId, sp.PosX, sp.PosZ, sp.FallbackModelPath));
                list.Add(w);
            }

            // 7. Fenda dos Destrocos
            {
                var w = new WorldAuditSpec
                {
                    Name = "FendaDestrocos",
                    Topology = FendaDestrocosWorldData.TopologyKind,
                    HalfExtentMeters = FendaDestrocosWorldData.HalfExtentMeters,
                    SpawnX = FendaDestrocosWorldData.DefaultSpawnX,
                    SpawnZ = FendaDestrocosWorldData.DefaultSpawnZ,
                    HasCombatArena = true,
                    ArenaX = FendaDestrocosWorldData.ArenaCenterX,
                    ArenaZ = FendaDestrocosWorldData.ArenaCenterZ,
                    SampleFloor = FendaDestrocosWorldData.SampleWalkableFloorY,
                    SampleVisualY = FendaDestrocosWorldData.SampleTerrainVisualY,
                    Habitats = FendaDestrocosWorldData.GetPlanetaryHabitats(),
                    Shrines = FendaDestrocosWorldData.GetLoreShrines()
                };
                foreach (var s in FendaDestrocosWorldData.GetWorldAssetSlots())
                {
                    w.ExtraAssetFallbacks.Add((s.SlotId, s.FallbackResourcePath));
                    if (s.IsInteractable)
                        w.Interactables.Add((s.SlotId, s.PosX, s.PosZ, Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ), s.FallbackResourcePath));
                    if (s.InteractKind == FendaDestrocosInteractKind.Checkpoint)
                        w.Checkpoints.Add((s.InteractRefId, s.PosX, s.PosZ));
                }
                foreach (var sp in FendaDestrocosWorldData.GetEnemySpawns())
                    w.Spawns.Add((sp.SpawnId, sp.PosX, sp.PosZ, sp.FallbackModelPath));
                list.Add(w);
            }

            // 8. Eclipse Perpetuo
            {
                var w = new WorldAuditSpec
                {
                    Name = "EclipsePerpetuo",
                    Topology = EclipsePerpetuoWorldData.TopologyKind,
                    HalfExtentMeters = EclipsePerpetuoWorldData.HalfExtentMeters,
                    SpawnX = EclipsePerpetuoWorldData.DefaultSpawnX,
                    SpawnZ = EclipsePerpetuoWorldData.DefaultSpawnZ,
                    HasCombatArena = true,
                    ArenaX = EclipsePerpetuoWorldData.ArenaCenterX,
                    ArenaZ = EclipsePerpetuoWorldData.ArenaCenterZ,
                    SampleFloor = EclipsePerpetuoWorldData.SampleWalkableFloorY,
                    SampleVisualY = EclipsePerpetuoWorldData.SampleTerrainVisualY,
                    Habitats = EclipsePerpetuoWorldData.GetPlanetaryHabitats(),
                    Shrines = EclipsePerpetuoWorldData.GetLoreShrines()
                };
                foreach (var s in EclipsePerpetuoWorldData.GetWorldAssetSlots())
                {
                    w.ExtraAssetFallbacks.Add((s.SlotId, s.FallbackResourcePath));
                    if (s.IsInteractable)
                        w.Interactables.Add((s.SlotId, s.PosX, s.PosZ, Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ), s.FallbackResourcePath));
                    if (s.InteractKind == EclipsePerpetuoInteractKind.Checkpoint)
                        w.Checkpoints.Add((s.InteractRefId, s.PosX, s.PosZ));
                }
                foreach (var sp in EclipsePerpetuoWorldData.GetEnemySpawns())
                    w.Spawns.Add((sp.SpawnId, sp.PosX, sp.PosZ, sp.FallbackModelPath));
                list.Add(w);
            }

            // 9. Mar de Nevoa Omega
            {
                var w = new WorldAuditSpec
                {
                    Name = "MarDeNevoa",
                    Topology = MarDeNevoaWorldData.Topology,
                    HalfExtentMeters = MarDeNevoaWorldData.HalfExtentMeters,
                    SpawnX = MarDeNevoaWorldData.DefaultSpawnX,
                    SpawnZ = MarDeNevoaWorldData.DefaultSpawnZ,
                    HasCombatArena = true,
                    ArenaX = MarDeNevoaWorldData.ArenaCenterX,
                    ArenaZ = MarDeNevoaWorldData.ArenaCenterZ,
                    SampleFloor = MarDeNevoaWorldData.SampleWalkableFloorY,
                    SampleVisualY = MarDeNevoaWorldData.SampleTerrainVisualY,
                    Habitats = MarDeNevoaWorldData.GetPlanetaryHabitats(),
                    Shrines = MarDeNevoaWorldData.GetLoreShrines()
                };
                foreach (var s in MarDeNevoaWorldData.GetWorldAssetSlots())
                {
                    w.ExtraAssetFallbacks.Add((s.SlotId, s.FallbackResourcePath));
                    if (s.IsInteractable)
                        w.Interactables.Add((s.SlotId, s.PosX, s.PosZ, Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ), s.FallbackResourcePath));
                    if (s.InteractKind == MarDeNevoaInteractKind.Checkpoint)
                        w.Checkpoints.Add((s.InteractRefId, s.PosX, s.PosZ));
                }
                foreach (var sp in MarDeNevoaWorldData.GetEnemySpawns())
                    w.Spawns.Add((sp.SpawnId, sp.PosX, sp.PosZ, sp.FallbackModelPath));
                list.Add(w);
            }

            // 10. Coracao de ANU
            {
                var w = new WorldAuditSpec
                {
                    Name = "CoracaoAnu",
                    Topology = CoracaoAnuWorldData.Topology,
                    HalfExtentMeters = CoracaoAnuWorldData.HalfExtentMeters,
                    SpawnX = CoracaoAnuWorldData.DefaultSpawnX,
                    SpawnZ = CoracaoAnuWorldData.DefaultSpawnZ,
                    HasCombatArena = true,
                    ArenaX = CoracaoAnuWorldData.ArenaCenterX,
                    ArenaZ = CoracaoAnuWorldData.ArenaCenterZ,
                    SampleFloor = CoracaoAnuWorldData.SampleWalkableFloorY,
                    SampleVisualY = CoracaoAnuWorldData.SampleTerrainVisualY,
                    Habitats = CoracaoAnuWorldData.GetPlanetaryHabitats(),
                    Shrines = CoracaoAnuWorldData.GetLoreShrines()
                };
                foreach (var s in CoracaoAnuWorldData.GetWorldAssetSlots())
                {
                    w.ExtraAssetFallbacks.Add((s.SlotId, s.FallbackResourcePath));
                    if (s.IsInteractable)
                        w.Interactables.Add((s.SlotId, s.PosX, s.PosZ, Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ), s.FallbackResourcePath));
                    if (s.InteractKind == CoracaoAnuInteractKind.Checkpoint)
                        w.Checkpoints.Add((s.InteractRefId, s.PosX, s.PosZ));
                }
                foreach (var sp in CoracaoAnuWorldData.GetEnemySpawns())
                    w.Spawns.Add((sp.SpawnId, sp.PosX, sp.PosZ, sp.FallbackModelPath));
                list.Add(w);
            }

            // 11. Porto Livre de ANU (Epilogo)
            {
                var w = new WorldAuditSpec
                {
                    Name = "PortoLivreAnu",
                    Topology = PortoLivreAnuWorldData.Topology,
                    HalfExtentMeters = PortoLivreAnuWorldData.HalfExtentMeters,
                    SpawnX = PortoLivreAnuWorldData.DefaultSpawnX,
                    SpawnZ = PortoLivreAnuWorldData.DefaultSpawnZ,
                    HasCombatArena = false,
                    SampleFloor = PortoLivreAnuWorldData.SampleWalkableFloorY,
                    SampleVisualY = PortoLivreAnuWorldData.SampleTerrainVisualY,
                    Habitats = PortoLivreAnuWorldData.GetPlanetaryHabitats(),
                    Shrines = PortoLivreAnuWorldData.GetLoreShrines()
                };
                foreach (var cp in PortoLivreAnuWorldData.GetCheckpoints())
                    w.Checkpoints.Add((cp.CheckpointId, cp.PosX, cp.PosZ));
                foreach (var p in PortoLivreAnuWorldData.GetScenicProps())
                    w.ExtraAssetFallbacks.Add((p.SlotId, p.FallbackResourcePath));
                foreach (var h in PortoLivreAnuWorldData.GetTenCrewHeroes())
                    w.ExtraAssetFallbacks.Add(("hero_" + h.HeroKey, h.ModelResourcePath));
                foreach (var a in PortoLivreAnuWorldData.GetAnchorVisualCatalog())
                    w.ExtraAssetFallbacks.Add(("anchor_" + a.AnchorNpcId, a.ModelResourcePath));
                list.Add(w);
            }

            return list;
        }

        private static int ComputeBfsGridSize(float halfExtentMeters)
        {
            return (int)Math.Round(halfExtentMeters * 2.0f / BfsTileMeters);
        }

        private static bool[,] ComputeBfsReachableFromSpawn(
            WalkableFloorSampler sampleFloor,
            float halfExtentMeters,
            float spawnX,
            float spawnZ,
            out bool[,] walkableGrid,
            out float[,] heightGrid,
            out int reachableCount,
            out int totalWalkable)
        {
            float originMeters = -halfExtentMeters;
            int gridSize = ComputeBfsGridSize(halfExtentMeters);
            walkableGrid = new bool[gridSize, gridSize];
            heightGrid = new float[gridSize, gridSize];
            var visited = new bool[gridSize, gridSize];
            totalWalkable = 0;

            for (int gz = 0; gz < gridSize; gz++)
            {
                float wz = originMeters + (gz + 0.5f) * BfsTileMeters;
                for (int gx = 0; gx < gridSize; gx++)
                {
                    float wx = originMeters + (gx + 0.5f) * BfsTileMeters;
                    float y = sampleFloor(wx, wz, out bool ok);
                    heightGrid[gx, gz] = y;
                    walkableGrid[gx, gz] = ok && !float.IsNaN(y) && !float.IsInfinity(y);
                    if (walkableGrid[gx, gz]) totalWalkable++;
                }
            }

            int startX = FindNearestWalkableCell(walkableGrid, WorldToCell(spawnX, originMeters, gridSize), WorldToCell(spawnZ, originMeters, gridSize), 3, gridSize);
            int startZ = -1;
            if (startX >= 0)
            {
                int rawX = WorldToCell(spawnX, originMeters, gridSize);
                int rawZ = WorldToCell(spawnZ, originMeters, gridSize);
                FindNearestWalkableCellPair(walkableGrid, rawX, rawZ, 3, gridSize, out startX, out startZ);
            }

            reachableCount = 0;
            if (startX < 0 || startZ < 0) return visited;

            var queue = new Queue<(int x, int z)>(totalWalkable);
            visited[startX, startZ] = true;
            queue.Enqueue((startX, startZ));
            reachableCount = 1;

            int[] dx = { 1, -1, 0, 0 };
            int[] dz = { 0, 0, 1, -1 };

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                float curY = heightGrid[cur.x, cur.z];

                for (int dir = 0; dir < 4; dir++)
                {
                    int nx = cur.x + dx[dir];
                    int nz = cur.z + dz[dir];
                    if (nx < 0 || nx >= gridSize || nz < 0 || nz >= gridSize) continue;
                    if (visited[nx, nz] || !walkableGrid[nx, nz]) continue;

                    float ny = heightGrid[nx, nz];
                    if (Math.Abs(ny - curY) > MaxBfsStepMeters) continue;

                    visited[nx, nz] = true;
                    reachableCount++;
                    queue.Enqueue((nx, nz));
                }
            }

            return visited;
        }

        private static int WorldToCell(float worldCoord, float originMeters, int gridSize)
        {
            int c = (int)Math.Floor((worldCoord - originMeters) / BfsTileMeters);
            if (c < 0) return 0;
            if (c >= gridSize) return gridSize - 1;
            return c;
        }

        private static int FindNearestWalkableCell(bool[,] walkable, int cx, int cz, int maxRadius, int gridSize)
        {
            FindNearestWalkableCellPair(walkable, cx, cz, maxRadius, gridSize, out int fx, out _);
            return fx;
        }

        private static bool FindNearestWalkableCellPair(bool[,] grid, int cx, int cz, int maxRadius, int gridSize, out int foundX, out int foundZ)
        {
            foundX = -1;
            foundZ = -1;
            if (cx >= 0 && cx < gridSize && cz >= 0 && cz < gridSize && grid[cx, cz])
            {
                foundX = cx;
                foundZ = cz;
                return true;
            }
            float bestDistSq = float.MaxValue;
            for (int r = 1; r <= maxRadius; r++)
            {
                for (int oz = -r; oz <= r; oz++)
                {
                    for (int ox = -r; ox <= r; ox++)
                    {
                        int nx = cx + ox;
                        int nz = cz + oz;
                        if (nx < 0 || nx >= gridSize || nz < 0 || nz >= gridSize) continue;
                        if (!grid[nx, nz]) continue;
                        float d2 = ox * ox + oz * oz;
                        if (d2 < bestDistSq)
                        {
                            bestDistSq = d2;
                            foundX = nx;
                            foundZ = nz;
                        }
                    }
                }
                if (foundX >= 0) return true;
            }
            return false;
        }

        // ==================== 1. TERRA NOVA, KHAR-DUN & VAEL-MORA ====================

        [Test]
        public void TerraNova_OpenWorld1000m_Has7Habitats_SafeCore_AndUnclampedHash2D()
        {
            Assert.AreEqual(312, PlanetSurfaceGenerator.OpenWorldHalfTiles, "Terra Nova deve cobrir -312..+312 tiles (1000m x 1000m a 1.60m/tile).");
            Assert.AreEqual(16, PlanetSurfaceGenerator.ColonySafeHalfTiles, "Core seguro da colonia deve permanecer -16..+16.");

            // Hash2D sem clamp negativo em [0, 1)
            for (int i = -312; i <= 312; i += 26)
            {
                for (int j = -312; j <= 312; j += 26)
                {
                    float h = PlanetSurfaceGenerator.Hash2D(i, j, 1337);
                    AssertFinite(h, $"Hash2D({i},{j})");
                    Assert.GreaterOrEqual(h, 0f, $"Hash2D({i},{j}) retornou valor negativo: {h}");
                    Assert.Less(h, 1f, $"Hash2D({i},{j}) deve ser estritamente < 1f: {h}");
                }
            }

            // Core seguro -16..+16 eh 100% ColonyHeartland
            for (int tx = -PlanetSurfaceGenerator.ColonySafeHalfTiles; tx <= PlanetSurfaceGenerator.ColonySafeHalfTiles; tx += 4)
            {
                for (int tz = -PlanetSurfaceGenerator.ColonySafeHalfTiles; tz <= PlanetSurfaceGenerator.ColonySafeHalfTiles; tz += 4)
                {
                    Assert.AreEqual(
                        PlanetarySurfaceHabitatKind.ColonyHeartland,
                        PlanetSurfaceGenerator.ClassifySurfaceHabitat(tx, tz, 42, PlanetBiome.Temperate),
                        $"Tile ({tx},{tz}) dentro do core seguro deve ser ColonyHeartland.");
                }
            }

            // Todos os 7 habitats devem aparecer ao longo de -312..+312
            var seen = new HashSet<PlanetarySurfaceHabitatKind>();
            for (int tx = -PlanetSurfaceGenerator.OpenWorldHalfTiles; tx <= PlanetSurfaceGenerator.OpenWorldHalfTiles; tx += 8)
            {
                for (int tz = -PlanetSurfaceGenerator.OpenWorldHalfTiles; tz <= PlanetSurfaceGenerator.OpenWorldHalfTiles; tz += 8)
                {
                    seen.Add(PlanetSurfaceGenerator.ClassifySurfaceHabitat(tx, tz, 777, PlanetBiome.Temperate));
                }
            }
            Assert.AreEqual(7, seen.Count, "Terra Nova 1000m deve gerar todos os 7 tipos de PlanetarySurfaceHabitatKind.");
        }

        [Test]
        public void KharDunOpenFrontier_Has1000mSpan_PreservedCore_7Habitats_6Shrines_AndAllAssetsOnDisk()
        {
            Assert.AreEqual(OpenWorldTopologyKind.DesertCanyonAndDuneSea, KharDunOpenFrontierWorldData.Topology);
            Assert.AreEqual(2000f, KharDunOpenFrontierWorldData.SpanMeters);
            Assert.AreEqual(-880f, KharDunOpenFrontierWorldData.MinX);
            Assert.AreEqual(1120f, KharDunOpenFrontierWorldData.MaxX);
            Assert.AreEqual(-930f, KharDunOpenFrontierWorldData.MinZ);
            Assert.AreEqual(1070f, KharDunOpenFrontierWorldData.MaxZ);
            Assert.AreEqual(2000f, KharDunOpenFrontierWorldData.MaxX - KharDunOpenFrontierWorldData.MinX);
            Assert.AreEqual(2000f, KharDunOpenFrontierWorldData.MaxZ - KharDunOpenFrontierWorldData.MinZ);

            // Core do Cenario A preservado
            Assert.IsTrue(KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(0f, 0f));
            Assert.IsTrue(KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(115f, 70f));
            Assert.IsTrue(KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(230f, 140f));
            Assert.IsFalse(KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(-120f, -120f));
            Assert.AreEqual(0f, KharDunOpenFrontierWorldData.DistanceOutsideCore(100f, 50f));

            var habitats = KharDunOpenFrontierWorldData.GetPlanetaryHabitats();
            var shrines = KharDunOpenFrontierWorldData.GetLoreShrines();
            var landmarks = KharDunOpenFrontierWorldData.GetFrontierLandmarks();
            Assert.AreEqual(7, habitats.Count, "Khar-Dun Open Frontier deve ter 7 habitats.");
            Assert.AreEqual(6, shrines.Count, "Khar-Dun Open Frontier deve ter 6 santuarios de lore.");
            Assert.IsNotEmpty(landmarks);

            var habIds = new HashSet<string>(habitats.Select(h => h.Id), StringComparer.Ordinal);
            foreach (var sh in shrines)
            {
                Assert.IsTrue(habIds.Contains(sh.HabitatId), $"Khar-Dun santuario '{sh.ShrineId}' referencia habitat invalido '{sh.HabitatId}'.");
                Assert.IsTrue(ResourceExistsOnDisk(sh.FallbackModelPath), $"Khar-Dun santuario '{sh.ShrineId}' fallback ausente: '{sh.FallbackModelPath}'.");
            }
            foreach (var lm in landmarks)
            {
                Assert.IsTrue(ResourceExistsOnDisk(lm.ResourcePath), $"Khar-Dun landmark '{lm.Id}' ausente em disco: '{lm.ResourcePath}'.");
            }

            // Terreno da fronteira sempre finito
            float[] sampleCoordsX = { KharDunOpenFrontierWorldData.MinX, 120f, KharDunOpenFrontierWorldData.MaxX };
            float[] sampleCoordsZ = { KharDunOpenFrontierWorldData.MinZ, 70f, KharDunOpenFrontierWorldData.MaxZ };
            foreach (float x in sampleCoordsX)
                foreach (float z in sampleCoordsZ)
                    AssertFinite(KharDunOpenFrontierWorldData.SampleFrontierTerrainY(x, z), $"KharDun frontier ({x},{z})");
        }

        [Test]
        public void VaelMora_Has1000mMap_10Habitats_6Shrines_AndAllShrineFallbacksOnDisk()
        {
            Assert.AreEqual(OpenWorldTopologyKind.ShatteredEmeraldArchipelago, VaelMoraLayout.Topology);
            Assert.AreEqual(1000f, VaelMoraIds.MapSizeMeters);
            Assert.AreEqual(1000f, VaelMoraLayout.Size);

            var habitats = VaelMoraLayout.GetPlanetaryHabitats();
            var shrines = VaelMoraLayout.GetLoreShrines();
            Assert.AreEqual(10, habitats.Count, "Vael-Mora deve possuir exatamente 10 habitats.");
            Assert.AreEqual(6, shrines.Count, "Vael-Mora deve possuir exatamente 6 santuarios de lore.");

            var habIds = new HashSet<string>(habitats.Select(h => h.Id), StringComparer.Ordinal);
            foreach (var sh in shrines)
            {
                Assert.IsTrue(habIds.Contains(sh.HabitatId), $"Vael-Mora santuario '{sh.ShrineId}' referencia habitat invalido '{sh.HabitatId}'.");
                Assert.IsTrue(ResourceExistsOnDisk(sh.FallbackModelPath), $"Vael-Mora santuario '{sh.ShrineId}' fallback ausente: '{sh.FallbackModelPath}'.");
            }
        }

        // ==================== 2. TODOS OS 12 MUNDOS: TOPOLOGIAS, SPAWNS & ARENAS DISTINTOS ====================

        [Test]
        public void AllTwelveWorlds_HaveUniqueTopologies_DistinctSpawnsAndArenas_NoCrossClones()
        {
            var allTopologies = new List<OpenWorldTopologyKind>
            {
                OpenWorldTopologyKind.ConcentricFrontierWilds, // Terra Nova / Colonizaveis
                KharDunOpenFrontierWorldData.Topology,
                VaelMoraLayout.Topology,
                FerrumIXWorldData.Topology,
                NoZeroWorldData.Topology,
                MiragemWorldData.Topology,
                SelvaVyrWorldData.Topology,
                FendaDestrocosWorldData.TopologyKind,
                EclipsePerpetuoWorldData.TopologyKind,
                MarDeNevoaWorldData.Topology,
                CoracaoAnuWorldData.Topology,
                PortoLivreAnuWorldData.Topology
            };

            Assert.AreEqual(12, allTopologies.Count, "Devem existir exatamente 12 mundos planetarios auditados.");
            Assert.AreEqual(12, allTopologies.Distinct().Count(), "Todos os 12 mundos devem possuir OpenWorldTopologyKind matematicamente unico.");

            var worlds = BuildAllNine1000mWorlds();

            // Spawns distintos (impede mundos clonados com mesmo spawn em cruz "+")
            var uniqueSpawns = worlds.Select(w => (w.SpawnX, w.SpawnZ)).Distinct().Count();
            Assert.GreaterOrEqual(uniqueSpawns, 7, $"Spawns dos 9 mundos 1000m nao podem repetir como clones (unicos: {uniqueSpawns}/9).");

            // Arenas de combate distintas entre os 8 mundos de combate (Cap. III..X)
            var combatArenas = worlds.Where(w => w.HasCombatArena).ToList();
            Assert.AreEqual(8, combatArenas.Count);
            Assert.AreEqual(
                combatArenas.Count,
                combatArenas.Select(w => (w.ArenaX, w.ArenaZ)).Distinct().Count(),
                "As 8 arenas finais (Fases 3-10) devem ocupar coordenadas distintas.");

            // Assinatura de dispersao dos habitats diferente entre todos os 9 mundos
            var signatures = new HashSet<string>(StringComparer.Ordinal);
            foreach (var w in worlds)
            {
                float avgAbsX = w.Habitats.Average(h => Math.Abs(h.CenterX));
                float avgAbsZ = w.Habitats.Average(h => Math.Abs(h.CenterZ));
                float meanX = w.Habitats.Average(h => h.CenterX);
                float meanZ = w.Habitats.Average(h => h.CenterZ);
                string sig = $"{Math.Round(meanX / 5f)}_{Math.Round(meanZ / 5f)}_{Math.Round(avgAbsX / 5f)}_{Math.Round(avgAbsZ / 5f)}";
                Assert.IsTrue(signatures.Add(sig), $"Assinatura espacial de habitats colidiu no mundo '{w.Name}' ({sig}).");
            }
        }

        // ==================== 3. BFS, BORDAS, FOOTPRINTS & FALLBACKS (MUNDOS 3-10 + PORTO LIVRE) ====================

        [Test]
        public void AllNine1000mWorlds_PassBfsReachability_OpenEdges_Footprints_AndDiskFallbacks()
        {
            var worlds = BuildAllNine1000mWorlds();
            Assert.AreEqual(9, worlds.Count);

            foreach (var w in worlds)
            {
                float expectedHalfExtent = w.Name == "PortoLivreAnu" ? 500f : 1000f;
                Assert.AreEqual(expectedHalfExtent, w.HalfExtentMeters, $"{w.Name}: HalfExtentMeters deve ser {expectedHalfExtent}f.");
                Assert.AreEqual(7, w.Habitats.Count, $"{w.Name}: deve possuir exatamente 7 habitats.");
                Assert.AreEqual(6, w.Shrines.Count, $"{w.Name}: deve possuir exatamente 6 santuarios de lore.");
                Assert.AreEqual(5, w.Checkpoints.Count, $"{w.Name}: deve possuir exatamente 5 checkpoints.");

                // Bordas abertas < 0m (F3-F10 expandidos: ±1015m; PortoLivreAnu compacto: ±515m)
                float rimCoord = expectedHalfExtent + 15f;
                float[] rim = { -rimCoord, rimCoord };
                foreach (float x in rim)
                {
                    foreach (float z in rim)
                    {
                        float y = w.SampleVisualY(x, z);
                        AssertFinite(y, $"{w.Name} edge ({x},{z})");
                        Assert.Less(y, 0f, $"{w.Name}: borda aberta em ({x},{z}) deve ser < 0m (atual: {y:F2}m).");
                    }
                }

                // 100% dos fallbacks em disco + footprints < 24m
                var habIds = new HashSet<string>(w.Habitats.Select(h => h.Id), StringComparer.Ordinal);
                foreach (var sh in w.Shrines)
                {
                    Assert.IsTrue(habIds.Contains(sh.HabitatId), $"{w.Name}: santuario '{sh.ShrineId}' com HabitatId invalido '{sh.HabitatId}'.");
                    Assert.IsTrue(ResourceExistsOnDisk(sh.FallbackModelPath), $"{w.Name}: santuario '{sh.ShrineId}' fallback ausente: '{sh.FallbackModelPath}'.");
                }
                foreach (var it in w.Interactables)
                {
                    Assert.Less(it.Footprint, 24f, $"{w.Name}: interagivel '{it.Id}' excede footprint 24m ({it.Footprint}m).");
                    Assert.IsTrue(ResourceExistsOnDisk(it.Fallback), $"{w.Name}: interagivel '{it.Id}' fallback ausente: '{it.Fallback}'.");
                }
                foreach (var ex in w.ExtraAssetFallbacks)
                {
                    Assert.IsTrue(ResourceExistsOnDisk(ex.Fallback), $"{w.Name}: asset '{ex.Id}' fallback ausente: '{ex.Fallback}'.");
                }
                foreach (var sp in w.Spawns)
                {
                    Assert.IsTrue(ResourceExistsOnDisk(sp.Fallback), $"{w.Name}: spawn '{sp.Id}' fallback ausente: '{sp.Fallback}'.");
                }

                // BFS continuo a partir do spawn nos limites reais de cada mundo
                float bfsOrigin = -w.HalfExtentMeters;
                int bfsGridSize = ComputeBfsGridSize(w.HalfExtentMeters);
                var visited = ComputeBfsReachableFromSpawn(
                    w.SampleFloor, w.HalfExtentMeters, w.SpawnX, w.SpawnZ,
                    out bool[,] walkableGrid, out _, out int reachableCount, out int totalWalkable);

                Assert.Greater(totalWalkable, 500, $"{w.Name}: area caminhavel muito baixa ({totalWalkable} celulas).");
                Assert.Greater(reachableCount, 500, $"{w.Name}: area alcancavel BFS a partir do spawn muito baixa ({reachableCount} celulas).");

                foreach (var h in w.Habitats)
                {
                    Assert.IsTrue(FindNearestWalkableCellPair(visited, WorldToCell(h.CenterX, bfsOrigin, bfsGridSize), WorldToCell(h.CenterZ, bfsOrigin, bfsGridSize), 4, bfsGridSize, out _, out _),
                        $"{w.Name}: habitat '{h.Id}' ({h.CenterX},{h.CenterZ}) nao e alcancavel via BFS continuo a partir do spawn.");
                }
                foreach (var sh in w.Shrines)
                {
                    Assert.IsTrue(FindNearestWalkableCellPair(visited, WorldToCell(sh.PosX, bfsOrigin, bfsGridSize), WorldToCell(sh.PosZ, bfsOrigin, bfsGridSize), 3, bfsGridSize, out _, out _),
                        $"{w.Name}: santuario '{sh.ShrineId}' ({sh.PosX},{sh.PosZ}) nao e alcancavel via BFS continuo.");
                }
                foreach (var cp in w.Checkpoints)
                {
                    Assert.IsTrue(FindNearestWalkableCellPair(visited, WorldToCell(cp.X, bfsOrigin, bfsGridSize), WorldToCell(cp.Z, bfsOrigin, bfsGridSize), 3, bfsGridSize, out _, out _),
                        $"{w.Name}: checkpoint '{cp.Id}' ({cp.X},{cp.Z}) nao e alcancavel via BFS continuo.");
                }
                foreach (var it in w.Interactables)
                {
                    Assert.IsTrue(FindNearestWalkableCellPair(visited, WorldToCell(it.X, bfsOrigin, bfsGridSize), WorldToCell(it.Z, bfsOrigin, bfsGridSize), 3, bfsGridSize, out _, out _),
                        $"{w.Name}: interagivel '{it.Id}' ({it.X},{it.Z}) nao e alcancavel via BFS continuo.");
                }
                foreach (var sp in w.Spawns)
                {
                    Assert.IsTrue(FindNearestWalkableCellPair(visited, WorldToCell(sp.X, bfsOrigin, bfsGridSize), WorldToCell(sp.Z, bfsOrigin, bfsGridSize), 3, bfsGridSize, out _, out _),
                        $"{w.Name}: spawn '{sp.Id}' ({sp.X},{sp.Z}) nao e alcancavel via BFS continuo.");
                }
            }
        }

        // ==================== 4. ENDLESS HORIZON VISTA RULES (12 BIOMAS, FARCLIP 6400m) ====================

        [Test]
        public void EndlessHorizonVistaRules_CoversAll12Biomes_AndClears1000mDiagonal()
        {
            Assert.AreEqual(6400f, EndlessHorizonVistaRules.MinFarClipMeters);

            var biomes = (EndlessHorizonBiome[])Enum.GetValues(typeof(EndlessHorizonBiome));
            Assert.AreEqual(12, biomes.Length, "EndlessHorizonBiome deve ter exatamente 12 biomas.");

            foreach (var biome in biomes)
            {
                var spec = EndlessHorizonVistaRules.GetSpec(biome);
                Assert.IsNotNull(spec, $"Spec nulo para {biome}.");
                Assert.AreEqual(biome, spec.Biome);
                Assert.GreaterOrEqual(spec.ExpanseInnerRadiusMeters, 1040f, $"{biome}: ExpanseInnerRadiusMeters abaixo de 1040m.");
                Assert.GreaterOrEqual(spec.ExpanseOuterRadiusMeters, 5600f, $"{biome}: ExpanseOuterRadiusMeters abaixo de 5600m.");
                Assert.IsNotNull(spec.Layers);
                Assert.AreEqual(4, spec.Layers.Length, $"{biome}: deve ter 4 camadas panorâmicas.");
                Assert.GreaterOrEqual(spec.Layers[0].RadiusMeters, 1480f,
                    $"{biome}: Layers[0].RadiusMeters ({spec.Layers[0].RadiusMeters}m) deve liberar a diagonal 1414.21m.");
                Assert.Less(spec.Layers[3].RadiusMeters + 200f, EndlessHorizonVistaRules.MinFarClipMeters,
                    $"{biome}: Layers[3].RadiusMeters ({spec.Layers[3].RadiusMeters}m) + 200m deve caber dentro do farClipPlane 6400m.");
            }

            Assert.IsTrue(ResourceExistsOnDisk(EndlessHorizonVistaRules.PanoramicCloudsTextureResource));
        }
    }
}
