using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Presentation
{
    public enum KharDunSpecialPoiKind
    {
        CrashedShip = 0,
        Oasis = 1,
        CaveGate = 2,
        Camp = 3,
        RuinTower = 4,
        Mesa = 5
    }

    public struct KharDunSpecialPoi
    {
        public KharDunSpecialPoiKind Kind;
        public float WorldX;
        public float WorldZ;
        public float WidthMeters;
        public float HeightMeters;
        public float RotationDeg;
        public string Label;
    }

    public struct KharDunZoneSubLabel
    {
        public string Text;
        public float WorldX;
        public float WorldZ;
    }

    /// <summary>
    /// Provedor de pontos de interesse ilustrados e nomes de sub-regioes cartograficas
    /// para os mapas de Khar-Dun (principalmente Cratera da Nave, com suporte leve a
    /// Caverna dos 4 Pilares e Cidade do Koor). Zero alocacao por frame apos o primeiro cache.
    /// </summary>
    public static class KharDunMinimapCrateraLandmarks
    {
        private struct PoiSeed
        {
            public KharDunSpecialPoiKind Kind;
            public float WorldX;
            public float WorldZ;
            public float WidthMeters;
            public float HeightMeters;
            public float RotationDeg;
            public string Pt;
            public string En;
        }

        private struct LabelSeed
        {
            public string Pt;
            public string En;
            public float WorldX;
            public float WorldZ;
        }

        private sealed class ZoneCartographyCache
        {
            public PoiSeed[] PoiSeeds;
            public LabelSeed[] LabelSeeds;
            public KharDunSpecialPoi[] LocalizedPois;
            public KharDunZoneSubLabel[] LocalizedLabels;
            public GameLanguage CachedPoiLang;
            public GameLanguage CachedLabelLang;
            public bool HasPoiLang;
            public bool HasLabelLang;
        }

        private sealed class RidgeCluster
        {
            public int CellCount;
            public float CenterX;
            public float CenterZ;
            public int CenterGridX;
            public int CenterGridY;
            public bool TouchesOuterRim;
            public int[] CellsX;
            public int[] CellsY;
        }

        private const int MaxMesaPois = 5;
        private const int MinMesaClusterCells = 18;
        private const int MinMesaDistanceFromWalkable = 2;
        private const int MaxOuterMesaShoulderDistance = 3;
        private const int OuterMesaBorderMarginCells = 4;
        private const int MinMesaElevationStep = 4;
        private const float MinMesaClearanceFromSocketMeters = 18f;
        private const float MinMesaSpacingMeters = 36f;
        private const int BrokenBastionTowerGridX = 34;
        private const int BrokenBastionTowerGridY = 36;
        private const float CrateraWorldMaxX = KharDunCenarioAGridData.Width * KharDunCenarioAGridData.TileSizeMeters;
        private const float CrateraWorldMaxZ = KharDunCenarioAGridData.Height * KharDunCenarioAGridData.TileSizeMeters;

        private static ZoneCartographyCache _crateraCache;
        private static ZoneCartographyCache _cavernaCache;
        private static ZoneCartographyCache _koorCache;

        public static void CollectSpecialPois(string zoneTitle, bool isCave, List<KharDunSpecialPoi> into)
        {
            if (into == null) return;
            into.Clear();

            ZoneCartographyCache cache = ResolveCache(zoneTitle, isCave);
            if (cache == null || cache.PoiSeeds == null || cache.PoiSeeds.Length == 0) return;

            GameLanguage lang = GetLanguageSafe();
            if (!cache.HasPoiLang || cache.CachedPoiLang != lang)
            {
                PoiSeed[] seeds = cache.PoiSeeds;
                KharDunSpecialPoi[] localized = cache.LocalizedPois;
                for (int i = 0; i < seeds.Length; i++)
                {
                    PoiSeed s = seeds[i];
                    localized[i] = new KharDunSpecialPoi
                    {
                        Kind = s.Kind,
                        WorldX = s.WorldX,
                        WorldZ = s.WorldZ,
                        WidthMeters = s.WidthMeters,
                        HeightMeters = s.HeightMeters,
                        RotationDeg = s.RotationDeg,
                        Label = LocalizeSafe(s.Pt, s.En, lang)
                    };
                }
                cache.CachedPoiLang = lang;
                cache.HasPoiLang = true;
            }

            KharDunSpecialPoi[] ready = cache.LocalizedPois;
            for (int i = 0; i < ready.Length; i++)
                into.Add(ready[i]);
        }

        public static void CollectZoneSubLabels(string zoneTitle, bool isCave, List<KharDunZoneSubLabel> into)
        {
            if (into == null) return;
            into.Clear();

            ZoneCartographyCache cache = ResolveCache(zoneTitle, isCave);
            if (cache == null || cache.LabelSeeds == null || cache.LabelSeeds.Length == 0) return;

            GameLanguage lang = GetLanguageSafe();
            if (!cache.HasLabelLang || cache.CachedLabelLang != lang)
            {
                LabelSeed[] seeds = cache.LabelSeeds;
                KharDunZoneSubLabel[] localized = cache.LocalizedLabels;
                for (int i = 0; i < seeds.Length; i++)
                {
                    LabelSeed s = seeds[i];
                    localized[i] = new KharDunZoneSubLabel
                    {
                        Text = LocalizeSafe(s.Pt, s.En, lang),
                        WorldX = s.WorldX,
                        WorldZ = s.WorldZ
                    };
                }
                cache.CachedLabelLang = lang;
                cache.HasLabelLang = true;
            }

            KharDunZoneSubLabel[] ready = cache.LocalizedLabels;
            for (int i = 0; i < ready.Length; i++)
                into.Add(ready[i]);
        }

        private static ZoneCartographyCache ResolveCache(string zoneTitle, bool isCave)
        {
            if (string.IsNullOrEmpty(zoneTitle)) return null;

            if (!isCave && ContainsIgnoreCase(zoneTitle, "cratera"))
            {
                if (_crateraCache == null) _crateraCache = BuildCrateraCache();
                return _crateraCache;
            }

            if (ContainsIgnoreCase(zoneTitle, "caverna") && ContainsIgnoreCase(zoneTitle, "pilar"))
            {
                if (_cavernaCache == null) _cavernaCache = BuildCavernaCache();
                return _cavernaCache;
            }

            if (ContainsIgnoreCase(zoneTitle, "koor"))
            {
                if (_koorCache == null) _koorCache = BuildKoorCache();
                return _koorCache;
            }

            return null;
        }

        private static bool ContainsIgnoreCase(string text, string value)
        {
            return text != null && value != null
                && text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static GameLanguage GetLanguageSafe()
        {
            try
            {
                return GameSettingsManager.CurrentLanguage;
            }
            catch
            {
                return GameLanguage.BR;
            }
        }

        private static string LocalizeSafe(string pt, string en, GameLanguage lang)
        {
            try
            {
                return LocalizationCatalog.T(pt, en, lang);
            }
            catch
            {
                return LocalizationCatalog.IsPortuguese(lang) ? pt : en;
            }
        }

        private static ZoneCartographyCache BuildCrateraCache()
        {
            KharDunCenarioAGridData grid = KharDunCenarioAGridData.Build();

            KharDunSocketDef shipSock = FindSocketA(grid, "Socket_CrashedShip");
            float shipX = KharDunCenarioAGridData.GridToWorldX(shipSock != null ? shipSock.GridX : 6);
            float shipZ = KharDunCenarioAGridData.GridToWorldZ(shipSock != null ? shipSock.GridY : 16);

            ComputeWaterCentroidA(grid, out float oasisX, out float oasisZ);

            KharDunSocketDef gateSock = FindSocketA(grid, "Socket_CaveEntrance_Arch");
            float gateX = KharDunCenarioAGridData.GridToWorldX(gateSock != null ? gateSock.GridX : 67);
            float gateZ = KharDunCenarioAGridData.GridToWorldZ(gateSock != null ? gateSock.GridY : 10);

            KharDunSocketDef spawnSock = FindSocketA(grid, "Socket_PlayerSpawn");
            float campX = KharDunCenarioAGridData.GridToWorldX(spawnSock != null ? spawnSock.GridX : 11);
            float campZ = KharDunCenarioAGridData.GridToWorldZ(spawnSock != null ? spawnSock.GridY : 21);

            ComputeBiomeCentroidA(grid, KharDunBiomeZone.Oasis, 24f, 7f, out float oasisLabelX, out float oasisLabelZ);
            oasisLabelX = ClampCrateraX(oasisLabelX - 8f);
            oasisLabelZ = ClampCrateraZ(oasisLabelZ + 5f);
            ComputeBiomeCentroidA(grid, KharDunBiomeZone.CrystalSpires, 35f, 21f, out float crystalX, out float crystalZ);
            ComputeBiomeCentroidA(grid, KharDunBiomeZone.CosmicRuins, 45f, 14f, out float ruinsX, out float ruinsZ);
            ComputeBiomeCentroidA(grid, KharDunBiomeZone.BrokenBastion, 39f, 37f, out float bastionX, out float bastionZ);
            // Move o carimbo da torre para oeste de MASTIM (39,37 = 126.4,20.8) e o rotulo para sudoeste livre.
            float bastionTowerX = ClampCrateraX(KharDunCenarioAGridData.GridToWorldX(BrokenBastionTowerGridX));
            float bastionTowerZ = ClampCrateraZ(KharDunCenarioAGridData.GridToWorldZ(BrokenBastionTowerGridY));
            float bastionLabelX = ClampCrateraX(bastionX - 20f);
            float bastionLabelZ = ClampCrateraZ(bastionZ - 6f);
            ComputeBiomeCentroidA(grid, KharDunBiomeZone.Quarry, 53f, 36f, out float quarryX, out float quarryZ);
            ComputeBiomeCentroidA(grid, KharDunBiomeZone.HostileGarden, 21f, 17f, out float gardenX, out float gardenZ);
            ComputeBiomeCentroidA(grid, KharDunBiomeZone.SporeGrove, 21f, 35f, out float sporeX, out float sporeZ);
            ComputeValeriusPlateauCentroidA(out float valeriusX, out float valeriusZ);

            var pois = new List<PoiSeed>(12)
            {
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.CrashedShip,
                    WorldX = shipX,
                    WorldZ = shipZ,
                    WidthMeters = 28f,
                    HeightMeters = 28f,
                    RotationDeg = -16f,
                    Pt = "Nave Caída",
                    En = "Crashed Ship"
                },
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.Oasis,
                    WorldX = oasisX,
                    WorldZ = oasisZ,
                    WidthMeters = 26f,
                    HeightMeters = 26f,
                    RotationDeg = 0f,
                    Pt = "Oásis da Miragem",
                    En = "Mirage Oasis"
                },
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.CaveGate,
                    WorldX = gateX,
                    WorldZ = gateZ,
                    WidthMeters = 18f,
                    HeightMeters = 18f,
                    RotationDeg = 0f,
                    Pt = "Entrada da Caverna",
                    En = "Cave Entrance"
                },
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.Camp,
                    WorldX = campX,
                    WorldZ = campZ,
                    WidthMeters = 16f,
                    HeightMeters = 16f,
                    RotationDeg = 0f,
                    Pt = "Acampamento",
                    En = "Camp"
                },
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.RuinTower,
                    WorldX = ruinsX,
                    WorldZ = ruinsZ,
                    WidthMeters = 16f,
                    HeightMeters = 16f,
                    RotationDeg = 0f,
                    Pt = "Ruínas Cósmicas",
                    En = "Cosmic Ruins"
                },
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.RuinTower,
                    WorldX = bastionTowerX,
                    WorldZ = bastionTowerZ,
                    WidthMeters = 16f,
                    HeightMeters = 16f,
                    RotationDeg = 0f,
                    Pt = "Bastião Quebrado",
                    En = "Broken Bastion"
                }
            };

            AppendCrateraMesas(grid, pois);

            var labels = new[]
            {
                new LabelSeed { Pt = "OÁSIS DA MIRAGEM", En = "MIRAGE OASIS", WorldX = oasisLabelX, WorldZ = oasisLabelZ },
                new LabelSeed { Pt = "PINÁCULOS DE CRISTAL", En = "CRYSTAL SPIRES", WorldX = crystalX, WorldZ = crystalZ },
                new LabelSeed { Pt = "RUÍNAS CÓSMICAS", En = "COSMIC RUINS", WorldX = ruinsX, WorldZ = ruinsZ },
                new LabelSeed { Pt = "BASTIÃO QUEBRADO", En = "BROKEN BASTION", WorldX = bastionLabelX, WorldZ = bastionLabelZ },
                new LabelSeed { Pt = "COLINA DE VALERIUS", En = "VALERIUS HILL", WorldX = valeriusX, WorldZ = valeriusZ },
                new LabelSeed { Pt = "PEDREIRA", En = "QUARRY", WorldX = quarryX, WorldZ = quarryZ },
                new LabelSeed { Pt = "JARDIM HOSTIL", En = "HOSTILE GARDEN", WorldX = gardenX, WorldZ = gardenZ },
                new LabelSeed { Pt = "CLAREIRA DE ESPOROS", En = "SPORE GROVE", WorldX = sporeX, WorldZ = sporeZ }
            };

            return FinalizeCache(pois.ToArray(), labels);
        }

        private static float ClampCrateraX(float worldX)
        {
            return Math.Max(0f, Math.Min(CrateraWorldMaxX, worldX));
        }

        private static float ClampCrateraZ(float worldZ)
        {
            return Math.Max(0f, Math.Min(CrateraWorldMaxZ, worldZ));
        }

        private static void AppendCrateraMesas(KharDunCenarioAGridData grid, List<PoiSeed> pois)
        {
            const int w = KharDunCenarioAGridData.Width;
            const int h = KharDunCenarioAGridData.Height;

            int[,] dist = ComputeDistanceFromWalkableA(grid);
            bool[,] visited = new bool[w, h];
            var clusters = new List<RidgeCluster>(16);
            var qx = new int[w * h];
            var qy = new int[w * h];
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            for (int x = 1; x < w - 1; x++)
            for (int y = 1; y < h - 1; y++)
            {
                if (visited[x, y] || !IsRidgeCandidateA(grid, dist, x, y)) continue;

                int head = 0;
                int tail = 0;
                visited[x, y] = true;
                qx[tail] = x;
                qy[tail] = y;
                tail++;

                float sumX = 0f;
                float sumY = 0f;
                bool touchesOuterRim = false;

                while (head < tail)
                {
                    int cx = qx[head];
                    int cy = qy[head];
                    head++;
                    sumX += cx;
                    sumY += cy;

                    if (cx == 1 || cx == w - 2 || cy == 1 || cy == h - 2)
                        touchesOuterRim = true;

                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + dx[d];
                        int ny = cy + dy[d];
                        if (nx <= 0 || nx >= w - 1 || ny <= 0 || ny >= h - 1) continue;
                        if (visited[nx, ny] || !IsRidgeCandidateA(grid, dist, nx, ny)) continue;
                        visited[nx, ny] = true;
                        qx[tail] = nx;
                        qy[tail] = ny;
                        tail++;
                    }
                }

                if (tail < MinMesaClusterCells) continue;

                float avgX = sumX / tail;
                float avgY = sumY / tail;

                // Mantem o centro dentro do mapa e distante das bordas externas
                if (avgX < 4f || avgX > w - 5f || avgY < 4f || avgY > h - 5f) continue;

                // Garante que o ponto escolhido pertence a uma celula de rocha real (nao-andavel) do cluster
                int bestGx = qx[0];
                int bestGy = qy[0];
                float bestDistSq = float.MaxValue;
                var cellsX = new int[tail];
                var cellsY = new int[tail];
                for (int i = 0; i < tail; i++)
                {
                    cellsX[i] = qx[i];
                    cellsY[i] = qy[i];
                    float ddx = qx[i] - avgX;
                    float ddy = qy[i] - avgY;
                    float d2 = ddx * ddx + ddy * ddy;
                    if (d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        bestGx = qx[i];
                        bestGy = qy[i];
                    }
                }

                clusters.Add(new RidgeCluster
                {
                    CellCount = tail,
                    CenterGridX = bestGx,
                    CenterGridY = bestGy,
                    CenterX = KharDunCenarioAGridData.GridToWorldX(bestGx),
                    CenterZ = KharDunCenarioAGridData.GridToWorldZ(bestGy),
                    TouchesOuterRim = touchesOuterRim,
                    CellsX = cellsX,
                    CellsY = cellsY
                });
            }

            clusters.Sort((a, b) => b.CellCount.CompareTo(a.CellCount));

            var placedMesas = new List<PoiSeed>(MaxMesaPois);
            for (int i = 0; i < clusters.Count && placedMesas.Count < MaxMesaPois; i++)
            {
                RidgeCluster c = clusters[i];
                float mesaX = c.CenterX;
                float mesaZ = c.CenterZ;

                if (c.TouchesOuterRim)
                {
                    // Ancora macicos externos no ombro de rocha (dist 2..3) junto a muralha do canion,
                    // evitando mesas soltas no vazio escuro.
                    if (!TrySelectOuterShoulderCell(grid, dist, pois, placedMesas, c, out int sgx, out int sgy))
                        continue;
                    mesaX = ClampCrateraX(KharDunCenarioAGridData.GridToWorldX(sgx));
                    mesaZ = ClampCrateraZ(KharDunCenarioAGridData.GridToWorldZ(sgy));
                }
                else if (!HasMesaClearance(grid, pois, placedMesas, mesaX, mesaZ))
                {
                    continue;
                }

                float size = c.CellCount >= 100 ? 22f : (c.CellCount >= 60 ? 20f : 18f);
                var seed = new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.Mesa,
                    WorldX = mesaX,
                    WorldZ = mesaZ,
                    WidthMeters = size,
                    HeightMeters = size,
                    RotationDeg = 0f,
                    Pt = "Escarpa Rochosa",
                    En = "Mesa Ridge"
                };
                placedMesas.Add(seed);
                pois.Add(seed);
            }
        }

        private static bool TrySelectOuterShoulderCell(
            KharDunCenarioAGridData grid,
            int[,] dist,
            List<PoiSeed> pois,
            List<PoiSeed> placedMesas,
            RidgeCluster cluster,
            out int bestGx,
            out int bestGy)
        {
            const int w = KharDunCenarioAGridData.Width;
            const int h = KharDunCenarioAGridData.Height;
            const float centerX = w * 0.5f;
            const float centerY = h * 0.5f;

            bestGx = -1;
            bestGy = -1;
            float bestScore = float.MaxValue;

            for (int i = 0; i < cluster.CellCount; i++)
            {
                int gx = cluster.CellsX[i];
                int gy = cluster.CellsY[i];
                int d = dist[gx, gy];
                if (d < MinMesaDistanceFromWalkable || d > MaxOuterMesaShoulderDistance) continue;
                if (gx < OuterMesaBorderMarginCells || gx > w - 1 - OuterMesaBorderMarginCells) continue;
                if (gy < OuterMesaBorderMarginCells || gy > h - 1 - OuterMesaBorderMarginCells) continue;

                float wx = KharDunCenarioAGridData.GridToWorldX(gx);
                float wz = KharDunCenarioAGridData.GridToWorldZ(gy);
                if (!HasMesaClearance(grid, pois, placedMesas, wx, wz)) continue;

                float dx = gx - centerX;
                float dy = gy - centerY;
                float tierPenalty = d == MinMesaDistanceFromWalkable ? 0f : 1000f;
                float score = tierPenalty + dx * dx + dy * dy;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestGx = gx;
                    bestGy = gy;
                }
            }

            return bestGx >= 0;
        }

        private static bool IsRidgeCandidateA(KharDunCenarioAGridData grid, int[,] dist, int x, int y)
        {
            return !grid.Walkable[x, y]
                && dist[x, y] >= MinMesaDistanceFromWalkable
                && grid.ElevationSteps[x, y] >= MinMesaElevationStep;
        }

        private static int[,] ComputeDistanceFromWalkableA(KharDunCenarioAGridData grid)
        {
            const int w = KharDunCenarioAGridData.Width;
            const int h = KharDunCenarioAGridData.Height;

            int[,] dist = new int[w, h];
            var qx = new int[w * h];
            var qy = new int[w * h];
            int head = 0;
            int tail = 0;

            for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (grid.Walkable[x, y])
                {
                    dist[x, y] = 0;
                    qx[tail] = x;
                    qy[tail] = y;
                    tail++;
                }
                else
                {
                    dist[x, y] = 99;
                }
            }

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (head < tail)
            {
                int cx = qx[head];
                int cy = qy[head];
                head++;
                int nd = dist[cx, cy] + 1;

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d];
                    int ny = cy + dy[d];
                    if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                    if (dist[nx, ny] <= nd) continue;
                    dist[nx, ny] = nd;
                    qx[tail] = nx;
                    qy[tail] = ny;
                    tail++;
                }
            }

            return dist;
        }

        private static bool HasMesaClearance(
            KharDunCenarioAGridData grid,
            List<PoiSeed> existingPois,
            List<PoiSeed> placedMesas,
            float wx,
            float wz)
        {
            float minPoiDistSq = MinMesaClearanceFromSocketMeters * MinMesaClearanceFromSocketMeters;
            for (int i = 0; i < existingPois.Count; i++)
            {
                PoiSeed p = existingPois[i];
                if (p.Kind == KharDunSpecialPoiKind.Mesa) continue;
                float dx = wx - p.WorldX;
                float dz = wz - p.WorldZ;
                float minRequired = Math.Max(MinMesaClearanceFromSocketMeters, p.WidthMeters * 0.65f + 9f);
                if (dx * dx + dz * dz < minRequired * minRequired) return false;
            }

            float minMesaDistSq = MinMesaSpacingMeters * MinMesaSpacingMeters;
            for (int i = 0; i < placedMesas.Count; i++)
            {
                PoiSeed m = placedMesas[i];
                float dx = wx - m.WorldX;
                float dz = wz - m.WorldZ;
                if (dx * dx + dz * dz < minMesaDistSq) return false;
            }

            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                KharDunSocketDef s = grid.Sockets[i];
                if (s.Category == KharDunSocketCategory.Wreckage) continue;
                float sx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                float dx = wx - sx;
                float dz = wz - sz;
                if (dx * dx + dz * dz < minPoiDistSq) return false;
            }

            return true;
        }

        private static KharDunSocketDef FindSocketA(KharDunCenarioAGridData grid, string socketName)
        {
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                if (string.Equals(grid.Sockets[i].Name, socketName, StringComparison.Ordinal))
                    return grid.Sockets[i];
            }
            return null;
        }

        private static void ComputeWaterCentroidA(KharDunCenarioAGridData grid, out float worldX, out float worldZ)
        {
            float sumX = 0f;
            float sumY = 0f;
            int count = 0;

            for (int x = 0; x < KharDunCenarioAGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioAGridData.Height; y++)
            {
                if (!grid.WaterTiles[x, y]) continue;
                sumX += x;
                sumY += y;
                count++;
            }

            float gx = count > 0 ? sumX / count : 24f;
            float gy = count > 0 ? sumY / count : 7f;
            worldX = KharDunCenarioAGridData.GridToWorldX(gx);
            worldZ = KharDunCenarioAGridData.GridToWorldZ(gy);
        }

        private static void ComputeBiomeCentroidA(
            KharDunCenarioAGridData grid,
            KharDunBiomeZone zone,
            float fallbackGx,
            float fallbackGy,
            out float worldX,
            out float worldZ)
        {
            float sumX = 0f;
            float sumY = 0f;
            int count = 0;

            for (int x = 0; x < KharDunCenarioAGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioAGridData.Height; y++)
            {
                if (grid.Biomes[x, y] != zone || !grid.Walkable[x, y]) continue;
                sumX += x;
                sumY += y;
                count++;
            }

            if (count == 0)
            {
                for (int x = 0; x < KharDunCenarioAGridData.Width; x++)
                for (int y = 0; y < KharDunCenarioAGridData.Height; y++)
                {
                    if (grid.Biomes[x, y] != zone) continue;
                    sumX += x;
                    sumY += y;
                    count++;
                }
            }

            float gx = count > 0 ? sumX / count : fallbackGx;
            float gy = count > 0 ? sumY / count : fallbackGy;
            worldX = KharDunCenarioAGridData.GridToWorldX(gx);
            worldZ = KharDunCenarioAGridData.GridToWorldZ(gy);
        }

        private static void ComputeValeriusPlateauCentroidA(out float worldX, out float worldZ)
        {
            (int x, int y)[] cells = KharDunCenarioAGridData.MeditationPlateauCells;
            if (cells == null || cells.Length == 0)
            {
                worldX = KharDunCenarioAGridData.GridToWorldX(66f);
                worldZ = KharDunCenarioAGridData.GridToWorldZ(27f);
                return;
            }

            float sumX = 0f;
            float sumY = 0f;
            for (int i = 0; i < cells.Length; i++)
            {
                sumX += cells[i].x;
                sumY += cells[i].y;
            }

            worldX = KharDunCenarioAGridData.GridToWorldX(sumX / cells.Length);
            worldZ = KharDunCenarioAGridData.GridToWorldZ(sumY / cells.Length);
        }

        private static ZoneCartographyCache BuildCavernaCache()
        {
            KharDunCenarioBGridData grid = KharDunCenarioBGridData.Build();

            KharDunCenarioBSocketDef entrySock = FindSocketB(grid, "Socket_EntryStairs_CenarioB");
            KharDunCenarioBSocketDef portalSock = FindSocketB(grid, "Socket_Portal_ToCenarioC");
            KharDunCenarioBSocketDef tabletSock = FindSocketB(grid, "Socket_FloorInscription_Tablet");

            ComputeTileCentroidB(grid, KharDunCenarioBTileKind.CentralIsland, 20.5f, 15.5f, out float islandX, out float islandZ);
            ComputeNorthRingLabelB(grid, out float ringX, out float ringZ);

            var pois = new[]
            {
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.CaveGate,
                    WorldX = KharDunCenarioBGridData.GridToWorldX(entrySock != null ? entrySock.GridX : 43),
                    WorldZ = KharDunCenarioBGridData.GridToWorldZ(entrySock != null ? entrySock.GridY : 15),
                    WidthMeters = 12f,
                    HeightMeters = 12f,
                    RotationDeg = 0f,
                    Pt = "Escada de Entrada",
                    En = "Entry Stairs"
                }
            };

            var labels = new[]
            {
                new LabelSeed { Pt = "ILHA CENTRAL", En = "CENTRAL ISLAND", WorldX = islandX, WorldZ = islandZ },
                new LabelSeed { Pt = "ANEL DOS PILARES", En = "PILLAR RING", WorldX = ringX, WorldZ = ringZ },
                new LabelSeed
                {
                    Pt = "PORTAL OCULTO",
                    En = "HIDDEN PORTAL",
                    WorldX = KharDunCenarioBGridData.GridToWorldX(portalSock != null ? portalSock.GridX : 4),
                    WorldZ = KharDunCenarioBGridData.GridToWorldZ(portalSock != null ? portalSock.GridY : 15)
                },
                new LabelSeed
                {
                    Pt = "TÁBUA DOS SÍMBOLOS",
                    En = "RUNE TABLET",
                    WorldX = KharDunCenarioBGridData.GridToWorldX(tabletSock != null ? tabletSock.GridX : 34),
                    WorldZ = KharDunCenarioBGridData.GridToWorldZ(tabletSock != null ? tabletSock.GridY : 15)
                }
            };

            return FinalizeCache(pois, labels);
        }

        private static KharDunCenarioBSocketDef FindSocketB(KharDunCenarioBGridData grid, string socketName)
        {
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                if (string.Equals(grid.Sockets[i].Name, socketName, StringComparison.Ordinal))
                    return grid.Sockets[i];
            }
            return null;
        }

        private static void ComputeTileCentroidB(
            KharDunCenarioBGridData grid,
            KharDunCenarioBTileKind kind,
            float fallbackGx,
            float fallbackGy,
            out float worldX,
            out float worldZ)
        {
            float sumX = 0f;
            float sumY = 0f;
            int count = 0;

            for (int x = 0; x < KharDunCenarioBGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioBGridData.Height; y++)
            {
                if (grid.Kinds[x, y] != kind) continue;
                sumX += x;
                sumY += y;
                count++;
            }

            float gx = count > 0 ? sumX / count : fallbackGx;
            float gy = count > 0 ? sumY / count : fallbackGy;
            worldX = KharDunCenarioBGridData.GridToWorldX(gx);
            worldZ = KharDunCenarioBGridData.GridToWorldZ(gy);
        }

        private static void ComputeNorthRingLabelB(KharDunCenarioBGridData grid, out float worldX, out float worldZ)
        {
            float sumX = 0f;
            float sumY = 0f;
            int count = 0;

            for (int x = 0; x < KharDunCenarioBGridData.Width; x++)
            for (int y = 0; y < 10; y++)
            {
                if (grid.Kinds[x, y] != KharDunCenarioBTileKind.OuterRing) continue;
                sumX += x;
                sumY += y;
                count++;
            }

            float gx = count > 0 ? sumX / count : 20.5f;
            float gy = count > 0 ? sumY / count : 5.5f;
            worldX = KharDunCenarioBGridData.GridToWorldX(gx);
            worldZ = KharDunCenarioBGridData.GridToWorldZ(gy);
        }

        private static ZoneCartographyCache BuildKoorCache()
        {
            KharDunCenarioCGridData grid = KharDunCenarioCGridData.Build();

            KharDunCenarioCSocketDef entrySock = FindSocketC(grid, "Socket_EntryPortal_FromCenarioB");
            KharDunCenarioCSocketDef shelterSock = FindSocketC(grid, "Socket_KorrShelter_CriasEFeridos");
            KharDunCenarioCSocketDef watersSock = FindSocketC(grid, "Socket_Checkpoint_SalaoAguas");
            KharDunCenarioCSocketDef riftSock = FindSocketC(grid, "Socket_MagmaRift_CrystalDrop");

            ComputeTileCentroidC(grid, KharDunCenarioCTileKind.CidadeDoKoor, 157f, 47f, out float cityX, out float cityZ);
            ComputeTileCentroidC(grid, KharDunCenarioCTileKind.BossArena, 11f, 36f, out float bossX, out float bossZ);

            var pois = new[]
            {
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.CaveGate,
                    WorldX = KharDunCenarioCGridData.GridToWorldX(entrySock != null ? entrySock.GridX : 175),
                    WorldZ = KharDunCenarioCGridData.GridToWorldZ(entrySock != null ? entrySock.GridY : 32),
                    WidthMeters = 14f,
                    HeightMeters = 14f,
                    RotationDeg = 0f,
                    Pt = "Portal da Caverna",
                    En = "Cavern Portal"
                },
                new PoiSeed
                {
                    Kind = KharDunSpecialPoiKind.Camp,
                    WorldX = KharDunCenarioCGridData.GridToWorldX(shelterSock != null ? shelterSock.GridX : 152),
                    WorldZ = KharDunCenarioCGridData.GridToWorldZ(shelterSock != null ? shelterSock.GridY : 50),
                    WidthMeters = 16f,
                    HeightMeters = 16f,
                    RotationDeg = 0f,
                    Pt = "Abrigo de Koor",
                    En = "Koor Shelter"
                }
            };

            var labels = new[]
            {
                new LabelSeed { Pt = "CIDADE DO KOOR", En = "KOOR CITY", WorldX = cityX, WorldZ = cityZ },
                new LabelSeed
                {
                    Pt = "SALÃO DAS ÁGUAS",
                    En = "HALL OF WATERS",
                    WorldX = KharDunCenarioCGridData.GridToWorldX(watersSock != null ? watersSock.GridX : 104),
                    WorldZ = KharDunCenarioCGridData.GridToWorldZ(watersSock != null ? watersSock.GridY : 38)
                },
                new LabelSeed { Pt = "CIDADELA DO COLOSSO", En = "COLOSSUS CITADEL", WorldX = bossX, WorldZ = bossZ },
                new LabelSeed
                {
                    Pt = "FENDA DE MAGMA",
                    En = "MAGMA RIFT",
                    WorldX = KharDunCenarioCGridData.GridToWorldX(riftSock != null ? riftSock.GridX : 4),
                    WorldZ = KharDunCenarioCGridData.GridToWorldZ(riftSock != null ? riftSock.GridY : 48)
                }
            };

            return FinalizeCache(pois, labels);
        }

        private static KharDunCenarioCSocketDef FindSocketC(KharDunCenarioCGridData grid, string socketName)
        {
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                if (string.Equals(grid.Sockets[i].Name, socketName, StringComparison.Ordinal))
                    return grid.Sockets[i];
            }
            return null;
        }

        private static void ComputeTileCentroidC(
            KharDunCenarioCGridData grid,
            KharDunCenarioCTileKind kind,
            float fallbackGx,
            float fallbackGy,
            out float worldX,
            out float worldZ)
        {
            float sumX = 0f;
            float sumY = 0f;
            int count = 0;

            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
            {
                if (grid.Kinds[x, y] != kind) continue;
                sumX += x;
                sumY += y;
                count++;
            }

            float gx = count > 0 ? sumX / count : fallbackGx;
            float gy = count > 0 ? sumY / count : fallbackGy;
            worldX = KharDunCenarioCGridData.GridToWorldX(gx);
            worldZ = KharDunCenarioCGridData.GridToWorldZ(gy);
        }

        private static ZoneCartographyCache FinalizeCache(PoiSeed[] poiSeeds, LabelSeed[] labelSeeds)
        {
            return new ZoneCartographyCache
            {
                PoiSeeds = poiSeeds,
                LabelSeeds = labelSeeds,
                LocalizedPois = new KharDunSpecialPoi[poiSeeds.Length],
                LocalizedLabels = new KharDunZoneSubLabel[labelSeeds.Length]
            };
        }
    }
}
