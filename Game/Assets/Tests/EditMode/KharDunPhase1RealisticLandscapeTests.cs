using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes pure-Core EditMode da Fase 1 (Khar-Dûn) — Paisagem Realista &amp; Terreno AAA:
    /// - Catálogo KharDunPhase1DriveAssetCatalog (&gt;= 50 entradas, IDs únicos, helpers e arquivos em disco);
    /// - Regras KharDunTerrainSculptRules (Cenário A, 8 camadas, Cavernas B/C ±0.28m, 4 camadas);
    /// - Invariantes preservadas de KharDunCenarioCEpicDressingCatalog;
    /// - Cobertura e soma unitária de KharDunOpenFrontierWorldData.SampleFrontierSplatWeights nos 7 habitats.
    /// </summary>
    public sealed class KharDunPhase1RealisticLandscapeTests
    {
        private static string ResolveResourcesRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets", "Resources");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets", "Resources");
                if (Directory.Exists(direct)) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets", "Resources");
        }

        private static bool ResourceModelExistsOnDisk(string resourcesRoot, string resourcesPath)
        {
            if (string.IsNullOrWhiteSpace(resourcesPath)) return false;
            string rel = resourcesPath.Replace('/', Path.DirectorySeparatorChar);
            string basePath = Path.Combine(resourcesRoot, rel);
            if (File.Exists(basePath + ".fbx") || File.Exists(basePath + ".FBX") || File.Exists(basePath + ".prefab"))
                return true;
            return false;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        [Test]
        public void DriveAssetCatalog_HasAtLeast50UniqueEntries_AndHelpersAndFilesAreValid()
        {
            var entries = KharDunPhase1DriveAssetCatalog.AllEntries;
            Assert.IsNotNull(entries);
            Assert.GreaterOrEqual(entries.Count, 50, $"Esperado >= 50 entradas Drive Fase 1, encontrado {entries.Count}.");

            string resourcesRoot = ResolveResourcesRoot();
            Assert.IsTrue(Directory.Exists(resourcesRoot), $"Resources não encontrada em '{resourcesRoot}'.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var categories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var missingModels = new List<string>();
            var missingFallbacks = new List<string>();

            foreach (var e in entries)
            {
                Assert.IsNotNull(e);
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Id), "Entrada com ID vazio.");
                Assert.IsTrue(seenIds.Add(e.Id), $"ID duplicado no catálogo Drive Fase 1: '{e.Id}'.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Category), $"Entrada '{e.Id}' sem categoria.");
                Assert.Greater(e.NominalScale, 0f, $"Entrada '{e.Id}' com NominalScale inválido.");

                Assert.IsTrue(KharDunPhase1DriveAssetCatalog.TryGet(e.Id, out var fetched), $"TryGet falhou para '{e.Id}'.");
                Assert.AreEqual(e.Id, fetched.Id);
                Assert.AreEqual(e.ResourcesModelPath, KharDunPhase1DriveAssetCatalog.GetResourcesPath(e.Id));
                Assert.AreEqual(e.FallbackResourcesPath, KharDunPhase1DriveAssetCatalog.GetFallbackResourcesPath(e.Id));

                categories.Add(e.Category);

                if (!ResourceModelExistsOnDisk(resourcesRoot, e.ResourcesModelPath))
                    missingModels.Add($"{e.Id} -> {e.ResourcesModelPath}");
                if (!ResourceModelExistsOnDisk(resourcesRoot, e.FallbackResourcesPath))
                    missingFallbacks.Add($"{e.Id} -> {e.FallbackResourcesPath}");
            }

            // TryGet / GetByCategory edge cases
            Assert.IsFalse(KharDunPhase1DriveAssetCatalog.TryGet("", out _));
            Assert.IsFalse(KharDunPhase1DriveAssetCatalog.TryGet("id_inexistente_xyz", out _));
            Assert.AreEqual(string.Empty, KharDunPhase1DriveAssetCatalog.GetResourcesPath("id_inexistente_xyz"));
            Assert.AreEqual(string.Empty, KharDunPhase1DriveAssetCatalog.GetFallbackResourcesPath("id_inexistente_xyz"));
            Assert.IsEmpty(KharDunPhase1DriveAssetCatalog.GetByCategory(""));

            foreach (string cat in categories)
            {
                var byCat = KharDunPhase1DriveAssetCatalog.GetByCategory(cat);
                Assert.IsNotEmpty(byCat, $"GetByCategory('{cat}') retornou vazio.");
                Assert.IsTrue(byCat.All(x => string.Equals(x.Category, cat, StringComparison.OrdinalIgnoreCase)));
            }

            Assert.IsEmpty(missingModels, "Modelos FBX/Prefab do Drive ausentes em disco:\n" + string.Join("\n", missingModels));
            Assert.IsEmpty(missingFallbacks, "Fallbacks do catálogo Drive ausentes em disco:\n" + string.Join("\n", missingFallbacks));
        }

        [Test]
        public void TerrainSculptRules_CenarioAHeight_IsFiniteDeterministic_AndRespectsWalkableAndSocketBounds()
        {
            var grid = KharDunCenarioAGridData.Build();
            const float tile = KharDunCenarioAGridData.TileSizeMeters;
            float maxWalkDelta = 0f;
            float maxSockDelta = 0f;
            int walkChecked = 0;

            for (int gy = 0; gy < KharDunCenarioAGridData.Height; gy++)
            {
                for (int gx = 0; gx < KharDunCenarioAGridData.Width; gx++)
                {
                    float wx = KharDunCenarioAGridData.GridToWorldX(gx);
                    float wz = KharDunCenarioAGridData.GridToWorldZ(gy);
                    float h1 = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz);
                    float h2 = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz);

                    Assert.IsTrue(IsFinite(h1), $"Altura não finita em tile ({gx},{gy}).");
                    Assert.AreEqual(h1, h2, $"Altura não determinística em tile ({gx},{gy}).");

                    if (!grid.Walkable[gx, gy]) continue;
                    // Fora da colina/escadaria de meditação de Valerius (altura própria do morro)
                    bool inHill = gx >= KharDunCenarioAGridData.MeditationHillMinX
                        && gx <= KharDunCenarioAGridData.MeditationHillMaxX
                        && gy >= KharDunCenarioAGridData.MeditationHillMinY
                        && gy <= KharDunCenarioAGridData.MeditationHillMaxY;
                    if (inHill) continue;

                    float delta = Math.Abs(h1 - grid.GetWorldYAt(gx, gy));
                    if (delta > maxWalkDelta) maxWalkDelta = delta;
                    Assert.LessOrEqual(delta, 0.48f + 1e-4f,
                        $"Desvio caminhável excessivo ({delta:F4}m > 0.48m) em ({gx},{gy}).");
                    walkChecked++;
                }
            }

            Assert.Greater(walkChecked, 1000, "Quantidade insuficiente de tiles caminháveis verificados.");

            int sockChecked = 0;
            foreach (var s in grid.Sockets)
            {
                if (s == null || !grid.Walkable[s.GridX, s.GridY]) continue;
                float sx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                float h = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, sx, sz);
                Assert.IsTrue(IsFinite(h), $"Altura não finita no socket '{s.Name}'.");
                float delta = Math.Abs(h - grid.GetWorldYAt(s.GridX, s.GridY));
                if (delta > maxSockDelta) maxSockDelta = delta;
                Assert.Less(delta, 0.22f,
                    $"Socket '{s.Name}' com desvio {delta:F4}m >= 0.22m (tile {s.GridX},{s.GridY}, step {tile}).");
                sockChecked++;
            }

            Assert.Greater(sockChecked, 10, "Poucos sockets verificados.");
            Assert.Greater(maxWalkDelta, 0.05f, "Solo caminhável do Cenário A não deveria ser completamente plano.");

            // Edge cases de robustez
            Assert.AreEqual(0f, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(null, 10f, 10f));
            Assert.AreEqual(0f, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, float.NaN, 10f));
        }

        [Test]
        public void TerrainSculptRules_CenarioASoilWeights_SumToOne_AndAll8LayersAreActive()
        {
            var grid = KharDunCenarioAGridData.Build();
            float[] maxPerLayer = new float[KharDunTerrainSculptRules.CenarioASoilLayerCount];
            int samples = 0;

            for (int gy = 0; gy < KharDunCenarioAGridData.Height; gy += 2)
            {
                for (int gx = 0; gx < KharDunCenarioAGridData.Width; gx += 2)
                {
                    float wx = KharDunCenarioAGridData.GridToWorldX(gx);
                    float wz = KharDunCenarioAGridData.GridToWorldZ(gy);
                    float slope = grid.Walkable[gx, gy] ? 0.08f : 0.72f;
                    KharDunTerrainSculptRules.ComputeCenarioASoilWeights(grid, wx, wz, slope, out float[] w);
                    Assert.IsNotNull(w);
                    Assert.AreEqual(8, w.Length);

                    float sum = 0f;
                    for (int i = 0; i < 8; i++)
                    {
                        Assert.IsTrue(IsFinite(w[i]), $"Peso camada {i} não finito.");
                        Assert.GreaterOrEqual(w[i], 0f, $"Peso negativo na camada {i}.");
                        if (w[i] > maxPerLayer[i]) maxPerLayer[i] = w[i];
                        sum += w[i];
                    }
                    Assert.AreEqual(1.0f, sum, 1e-4f, $"Soma dos pesos != 1 em ({gx},{gy}): {sum:F6}");
                    samples++;
                }
            }

            Assert.Greater(samples, 200);
            for (int i = 0; i < 8; i++)
            {
                Assert.Greater(maxPerLayer[i], 0.05f,
                    $"Camada de solo {i} nunca atingiu ativação significativa (pico={maxPerLayer[i]:F4}).");
            }
        }

        [Test]
        public void TerrainSculptRules_CavernFloorsAndWeights_RespectBoundsAndSumToOne()
        {
            const float elevStep = 0.8f;
            float maxDeltaB = 0f;
            float maxDeltaC = 0f;

            for (int ty = 0; ty < 40; ty += 2)
            {
                for (int tx = 0; tx < 40; tx += 2)
                {
                    float wx = tx * 1.6f + 0.4f;
                    float wz = ty * 1.6f + 0.4f;
                    bool nearEdge = (tx % 6 == 0);
                    bool nearWall = (ty % 8 == 0);
                    int elev = (tx + ty) % 3;
                    float baseY = elev * elevStep;

                    float yb = KharDunTerrainSculptRules.SampleCavernBSculptedFloorY(
                        tx, ty, elev, elevStep, wx, wz, nearEdge, nearWall);
                    Assert.IsTrue(IsFinite(yb));
                    float db = Math.Abs(yb - baseY);
                    if (db > maxDeltaB) maxDeltaB = db;
                    Assert.LessOrEqual(db, 0.28f + 1e-4f, $"Caverna B excedeu ±0.28m: {db:F4}m");

                    byte kind = (byte)((tx + ty) % 10);
                    float yc = KharDunTerrainSculptRules.SampleCavernCSculptedFloorY(
                        tx, ty, kind, elev, elevStep, wx, wz, nearWall, nearEdge);
                    Assert.IsTrue(IsFinite(yc));
                    float dc = Math.Abs(yc - baseY);
                    if (dc > maxDeltaC) maxDeltaC = dc;
                    Assert.LessOrEqual(dc, 0.28f + 1e-4f, $"Caverna C excedeu ±0.28m: {dc:F4}m");

                    float slope = nearWall ? 0.45f : 0.05f;
                    bool nearHazard = (kind == (byte)KharDunCenarioCTileKind.MagmaRift || (tx % 10 == 0));
                    KharDunTerrainSculptRules.ComputeCavernFloorWeights(
                        kind, wx, wz, slope, nearHazard,
                        out float wDry, out float wWet, out float wRubble, out float wScorch);

                    Assert.GreaterOrEqual(wDry, 0f);
                    Assert.GreaterOrEqual(wWet, 0f);
                    Assert.GreaterOrEqual(wRubble, 0f);
                    Assert.GreaterOrEqual(wScorch, 0f);
                    float sum = wDry + wWet + wRubble + wScorch;
                    Assert.AreEqual(1.0f, sum, 1e-4f, $"Soma pesos caverna != 1: {sum:F6}");
                }
            }

            Assert.Greater(maxDeltaB, 0.04f, "Piso da Caverna B não deveria ser plano.");
            Assert.Greater(maxDeltaC, 0.04f, "Piso da Caverna C não deveria ser plano.");
        }

        [Test]
        public void CenarioCEpicDressingCatalog_PreservesAllPhase1AndLegacyInvariants()
        {
            var grid = KharDunCenarioCGridData.Build();
            var issues = KharDunCenarioCEpicDressingCatalog.ValidateCatalog(grid);
            Assert.IsEmpty(issues, "Violações no catálogo épico do Cenário C:\n" + string.Join("\n", issues));

            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            Assert.GreaterOrEqual(props.Count, 100, $"Esperado >= 100 props, encontrado {props.Count}.");

            var distinctPaths = new HashSet<string>(props.Select(p => p.ResourcePath), StringComparer.OrdinalIgnoreCase);
            Assert.GreaterOrEqual(distinctPaths.Count, 40, $"Esperado >= 40 modelos distintos, encontrado {distinctPaths.Count}.");

            int mushrooms = props.Count(p =>
                (p.ResourcePath != null && p.ResourcePath.IndexOf("mushroom", StringComparison.OrdinalIgnoreCase) >= 0) ||
                (p.DriveAssetId != null && p.DriveAssetId.IndexOf("mushroom", StringComparison.OrdinalIgnoreCase) >= 0));
            Assert.GreaterOrEqual(mushrooms, 28, $"Esperado >= 28 cogumelos, encontrado {mushrooms}.");

            foreach (KharDunCenarioCEpicZone z in Enum.GetValues(typeof(KharDunCenarioCEpicZone)))
                Assert.IsTrue(props.Any(p => p.Zone == z), $"Zona '{z}' sem props.");

            foreach (KharDunCenarioCAssetLibrary lib in Enum.GetValues(typeof(KharDunCenarioCAssetLibrary)))
                Assert.IsTrue(props.Any(p => p.Library == lib), $"Biblioteca '{lib}' não coberta.");

            // Zero pontes/escadas em piso plano
            foreach (var p in props)
            {
                if (p.Role == KharDunCenarioCPropRole.FloorInlay) continue;
                string path = p.ResourcePath ?? string.Empty;
                Assert.IsFalse(KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath(path),
                    $"Prop '{p.Id}' usa ponte/escada em piso plano: '{path}'");
            }

            // BossGate{0,1}_Pylon_* não pode usar prop_crystal_pedestal
            for (int g = 0; g < KharDunCenarioCGridData.BossArenaGateCount; g++)
            {
                KharDunCenarioCEpicDressingCatalog.GetBossGatePylonSpec(g, out string path, out _, out float h, out _);
                Assert.IsFalse(path.IndexOf("prop_crystal_pedestal", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"BossGate{g}_Pylon não pode usar prop_crystal_pedestal.");
                Assert.Greater(h, 3.0f);
            }

            // Todos os DriveAssetId referenciados no catálogo do Cenário C existem em KharDunPhase1DriveAssetCatalog
            foreach (var p in props)
            {
                if (string.IsNullOrWhiteSpace(p.DriveAssetId)) continue;
                Assert.IsTrue(KharDunPhase1DriveAssetCatalog.TryGet(p.DriveAssetId, out _),
                    $"Prop '{p.Id}' referencia DriveAssetId inexistente: '{p.DriveAssetId}'.");
            }
        }

        [Test]
        public void OpenFrontierSplatWeights_SumToOne_AndCoverAll7Habitats()
        {
            var habitats = KharDunOpenFrontierWorldData.GetPlanetaryHabitats();
            Assert.AreEqual(7, habitats.Count, "Esperados 7 habitats na Fronteira Aberta de Khar-Dûn.");

            float minR = 1f, maxR = 0f, minG = 1f, maxG = 0f, minB = 1f, maxB = 0f, minA = 1f, maxA = 0f;
            var dominantSeen = new HashSet<int>();

            foreach (var hab in habitats)
            {
                Assert.IsNotNull(hab);
                // Amostra o centro e 4 pontos dentro de cada habitat
                float[] offsetsX = { 0f, hab.RadiusX * 0.35f, -hab.RadiusX * 0.35f, 0f, 0f };
                float[] offsetsZ = { 0f, 0f, 0f, hab.RadiusZ * 0.35f, -hab.RadiusZ * 0.35f };
                for (int i = 0; i < offsetsX.Length; i++)
                {
                    float wx = hab.CenterX + offsetsX[i];
                    float wz = hab.CenterZ + offsetsZ[i];
                    KharDunOpenFrontierWorldData.SampleFrontierSplatWeights(wx, wz, out float wS, out float wC, out float wG, out float wB);
                    Assert.IsTrue(IsFinite(wS) && IsFinite(wC) && IsFinite(wG) && IsFinite(wB));
                    Assert.GreaterOrEqual(wS, 0f);
                    Assert.GreaterOrEqual(wC, 0f);
                    Assert.GreaterOrEqual(wG, 0f);
                    Assert.GreaterOrEqual(wB, 0f);

                    float sum = wS + wC + wG + wB;
                    Assert.AreEqual(1.0f, sum, 1e-4f, $"Soma splat != 1 no habitat '{hab.Id}': {sum:F6}");

                    if (wS < minR) minR = wS; if (wS > maxR) maxR = wS;
                    if (wC < minG) minG = wC; if (wC > maxG) maxG = wC;
                    if (wG < minB) minB = wG; if (wG > maxB) maxB = wG;
                    if (wB < minA) minA = wB; if (wB > maxA) maxA = wB;

                    float[] arr = { wS, wC, wG, wB };
                    int best = 0;
                    for (int k = 1; k < 4; k++) if (arr[k] > arr[best]) best = k;
                    dominantSeen.Add(best);
                }
            }

            // Todas as 4 camadas participam de forma relevante na Fronteira
            Assert.Greater(maxR - minR, 0.15f, "Canal Areia sem variação real entre habitats.");
            Assert.Greater(maxG - minG, 0.12f, "Canal Terra Rachada sem variação real entre habitats.");
            Assert.Greater(maxB - minB, 0.12f, "Canal Cascalho sem variação real entre habitats.");
            Assert.Greater(maxA - minA, 0.15f, "Canal Basalto sem variação real entre habitats.");
            Assert.GreaterOrEqual(dominantSeen.Count, 3, $"Poucas camadas dominantes entre os 7 habitats: {dominantSeen.Count}");
        }

        [Test]
        public void PedreiraCleanup_Colliders_GroundClamp_AndTextures_AreValid()
        {
            string resourcesRoot = ResolveResourcesRoot();
            string assetsRoot = Directory.GetParent(resourcesRoot).FullName;
            string builderPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Environment", "KharDunPhase1BiomeEnvironmentBuilder.cs");
            string vegPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Environment", "KharDunZoneAVegetation.cs");
            Assert.IsTrue(File.Exists(builderPath));
            Assert.IsTrue(File.Exists(vegPath));

            string builderSrc = File.ReadAllText(builderPath);
            string vegSrc = File.ReadAllText(vegPath);

            // Clutter antigo da Pedreira removido
            string[] removedTags =
            {
                "Quarry_Veio_NE1", "Quarry_Veio_NE2", "Drive_Quarry_MineBrace_01",
                "Drive_Quarry_LanternPost_A", "Quarry_Ladder_01", "Quarry_Pickaxe_1", "Quarry_Hammer_1"
            };
            foreach (string tag in removedTags)
                Assert.IsFalse(builderSrc.Contains(tag), $"Clutter removido voltou a aparecer: {tag}");

            // Métodos mortos removidos
            Assert.IsFalse(builderSrc.Contains("void BuildDriveProps("));
            Assert.IsFalse(builderSrc.Contains("void BuildScatterDressing("));

            // Colisão realista de pórtico/escora (OpenArchJambs) e cristais de base larga
            Assert.IsTrue(builderSrc.Contains("ComputeCrystalColliderRadius("));
            int archIdx = builderSrc.IndexOf("return BiomeColliderKind.OpenArchJambs;", StringComparison.Ordinal);
            Assert.Greater(archIdx, 0);
            string archBlock = builderSrc.Substring(Math.Max(0, archIdx - 420), Math.Min(420, archIdx));
            Assert.IsTrue(archBlock.Contains("drive_prop_01"), "drive_prop_01 deve ser classificado como OpenArchJambs.");
            Assert.IsTrue(archBlock.Contains("cav_timber_mine_brace"), "cav_timber_mine_brace deve ser classificado como OpenArchJambs.");

            // Vegetação/ossos/pedrinhas dentro do mapa aterrados no solo esculpido unificado
            Assert.IsTrue(vegSrc.Contains("SampleUnifiedGroundY("), "KharDunZoneAVegetation deve usar SampleUnifiedGroundY dentro do mapa.");

            // Zero texturas ScenarioPhase1 inexistentes referenciadas pelo builder
            string texDir = Path.Combine(resourcesRoot, "Textures", "ScenarioPhase1");
            var diskStems = new HashSet<string>(
                Directory.EnumerateFiles(texDir).Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileNameWithoutExtension),
                StringComparer.OrdinalIgnoreCase);

            var missing = new List<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                builderSrc, @"GetOrCreatePbrMat\s*\([^,]+,\s*""([^""]+)""(?!\s*\+)(?:,\s*""([^""]+)""(?!\s*\+))?"))
            {
                string t1 = m.Groups[1].Value;
                if (!string.IsNullOrEmpty(t1) && !diskStems.Contains(t1)) missing.Add(t1);
                if (m.Groups[2].Success && !string.IsNullOrEmpty(m.Groups[2].Value) && !diskStems.Contains(m.Groups[2].Value))
                    missing.Add(m.Groups[2].Value);
            }
            Assert.IsEmpty(missing, "Texturas ScenarioPhase1 ausentes em disco: " + string.Join(", ", missing.Distinct()));
        }
    }
}
