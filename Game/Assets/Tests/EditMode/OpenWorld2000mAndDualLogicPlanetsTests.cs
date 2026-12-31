using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode suite verifying the Full Desktop 2000m x 2000m open-world expansion,
    /// Terra Nova 1000m span and server parity, Khar-Dun outer monster anchors, Vael-Mora
    /// outer wilds and Guardian arena offset, F3-F10 HalfExtentMeters (with Porto Livre staying
    /// compact at 500m), PlanetaryMonsterMovementRules 992m world limit, and dual-logic planet
    /// registration/catalog integrity.
    /// Runtime UI/scene controller checks (HUD minimap, space entry, mothership quick-conquest,
    /// and monster field directors) live outside pure-Core EditMode and are intentionally omitted.
    /// </summary>
    public sealed class OpenWorld2000mAndDualLogicPlanetsTests
    {
        private const float TileScaleMeters = 1.60f;
        private const float ExpectedHalfExtent = 1000f;
        private const float ExpectedSpan = 2000f;
        private const float ExpectedCompactHalfExtent = 500f;
        private const float ExpectedWorldLimitMeters = 992f;
        private const float ExpectedMinFarClipMeters = 6400f;

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts"))
                    && Directory.Exists(Path.Combine(dir, "Server")))
                {
                    return dir;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static void AssertFinite(float value, string context)
        {
            Assert.IsFalse(float.IsNaN(value), $"NaN detected in {context}.");
            Assert.IsFalse(float.IsInfinity(value), $"Infinity detected in {context}.");
        }

        private static HashSet<string> ParseServerNonSecretCosmosPlanetIds(string mjsContent)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rx = new Regex(
                @"planetId\s*:\s*'(cosmos_planet_[a-z0-9_]+)'[^}]*?isSecret\s*:\s*(true|false)",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);
            foreach (Match m in rx.Matches(mjsContent))
            {
                if (string.Equals(m.Groups[2].Value, "false", StringComparison.OrdinalIgnoreCase))
                {
                    ids.Add(m.Groups[1].Value);
                }
            }
            return ids;
        }

        [Test]
        public void PlanetaryHabitatSystem_OpenWorldConstants_Are2000mDesktopScale()
        {
            Assert.AreEqual(ExpectedHalfExtent, PlanetaryHabitatSystem.OpenWorldHalfExtentMeters, 0.001f);
            Assert.AreEqual(ExpectedSpan, PlanetaryHabitatSystem.OpenWorldSpanMeters, 0.001f);
            float expectedDiagonal = (float)Math.Sqrt(2.0) * ExpectedHalfExtent;
            Assert.AreEqual(expectedDiagonal, PlanetaryHabitatSystem.OpenWorldCornerDiagonalMeters, 0.02f);
        }

        [Test]
        public void EndlessHorizonVistaRules_Constants_Match2000mFarClipAndSkirt()
        {
            Assert.AreEqual(ExpectedMinFarClipMeters, EndlessHorizonVistaRules.MinFarClipMeters, 0.001f);
            Assert.GreaterOrEqual(EndlessHorizonVistaRules.VisualSkirtInnerRadiusMeters, ExpectedWorldLimitMeters);
        }

        [Test]
        public void EndlessHorizonVistaRules_All12Biomes_LayersAndFarPanoramaStayInsideFarClip()
        {
            Array biomes = Enum.GetValues(typeof(EndlessHorizonBiome));
            Assert.AreEqual(12, biomes.Length, "Expected 12 EndlessHorizonBiome entries.");

            foreach (EndlessHorizonBiome biome in biomes)
            {
                VistaBiomeSpec spec = EndlessHorizonVistaRules.GetSpec(biome);
                Assert.IsNotNull(spec, $"Missing VistaBiomeSpec for {biome}.");
                Assert.IsNotNull(spec.Layers, $"Missing Layers for {biome}.");
                Assert.AreEqual(4, spec.Layers.Length, $"Expected 4 layers for {biome}.");

                float prevRadius = EndlessHorizonVistaRules.VisualSkirtInnerRadiusMeters;
                for (int i = 0; i < spec.Layers.Length; i++)
                {
                    VistaLayerProfile layer = spec.Layers[i];
                    AssertFinite(layer.RadiusMeters, $"{biome}.Layers[{i}].RadiusMeters");
                    Assert.Greater(layer.RadiusMeters, prevRadius, $"{biome}.Layers[{i}] must sit outside previous radius.");
                    prevRadius = layer.RadiusMeters;
                }

                Assert.Less(
                    spec.Layers[3].RadiusMeters,
                    EndlessHorizonVistaRules.MinFarClipMeters - 200f,
                    $"{biome}.Layers[3] must stay safely inside MinFarClipMeters - 200m.");
                Assert.Less(
                    spec.ExpanseOuterRadiusMeters,
                    EndlessHorizonVistaRules.MinFarClipMeters,
                    $"{biome}.ExpanseOuterRadiusMeters must stay inside MinFarClipMeters.");
                Assert.LessOrEqual(spec.GroundMist.Opacity01, EndlessHorizonVistaRules.MaxGroundMistOpacity);
                Assert.LessOrEqual(spec.CloudVeil.Opacity01, EndlessHorizonVistaRules.MaxCloudVeilOpacity);
                Assert.Less(spec.CloudVeil.RadiusMeters, spec.ExpanseOuterRadiusMeters);
                float outerDropY = EndlessHorizonVistaRules.EvaluateSkirtDropY(
                    spec.ExpanseBaseYOffsetMeters,
                    spec.ExpanseOuterRadiusMeters - EndlessHorizonVistaRules.VisualSkirtInnerRadiusMeters,
                    spec.ExpanseStyle);
                AssertFinite(outerDropY, $"{biome}.EvaluateSkirtDropY");
                Assert.Greater(
                    outerDropY,
                    spec.ExpanseBaseYOffsetMeters - 120f,
                    $"{biome}.EvaluateSkirtDropY dropped below deep horizon anchor.");
            }
        }

        [Test]
        public void PlanetSurfaceGenerator_OpenWorldHalfTiles_Matches1000mSpanAndPreservesColonyCore()
        {
            Assert.AreEqual(312, PlanetSurfaceGenerator.OpenWorldHalfTiles);
            float spanMeters = (PlanetSurfaceGenerator.OpenWorldHalfTiles * 2 + 1) * TileScaleMeters;
            Assert.AreEqual(1000f, spanMeters, 0.01f);

            Assert.AreEqual(
                PlanetarySurfaceHabitatKind.ColonyHeartland,
                PlanetSurfaceGenerator.ClassifySurfaceHabitat(0, 0, 7742, PlanetBiome.Temperate));
            Assert.AreEqual(
                PlanetarySurfaceHabitatKind.ColonyHeartland,
                PlanetSurfaceGenerator.ClassifySurfaceHabitat(
                    PlanetSurfaceGenerator.ColonySafeHalfTiles,
                    -PlanetSurfaceGenerator.ColonySafeHalfTiles,
                    7742,
                    PlanetBiome.Temperate));

            int edge = PlanetSurfaceGenerator.OpenWorldHalfTiles;
            Assert.AreEqual(
                PlanetarySurfaceHabitatKind.HorizonOverlook,
                PlanetSurfaceGenerator.ClassifySurfaceHabitat(edge, 0, 7742, PlanetBiome.Temperate));
            Assert.AreEqual(
                PlanetarySurfaceHabitatKind.HorizonOverlook,
                PlanetSurfaceGenerator.ClassifySurfaceHabitat(-edge, 0, 7742, PlanetBiome.Temperate));
            Assert.AreEqual(
                PlanetarySurfaceHabitatKind.HorizonOverlook,
                PlanetSurfaceGenerator.ClassifySurfaceHabitat(0, edge, 7742, PlanetBiome.Temperate));
            Assert.AreEqual(
                PlanetarySurfaceHabitatKind.HorizonOverlook,
                PlanetSurfaceGenerator.ClassifySurfaceHabitat(0, -edge, 7742, PlanetBiome.Temperate));
        }

        [Test]
        public void PlanetSurfaceGenerator_OpenWorldHalfTiles_MatchesServerPlanetConquest()
        {
            string serverPath = Path.Combine(ResolveRepoRoot(), "Server", "planet_conquest.mjs");
            Assert.IsTrue(File.Exists(serverPath), $"Missing {serverPath}.");

            string source = File.ReadAllText(serverPath);
            Match m = Regex.Match(source, @"export\s+const\s+OPEN_WORLD_HALF_TILES\s*=\s*(\d+)\s*;");
            Assert.IsTrue(m.Success, "Could not locate OPEN_WORLD_HALF_TILES export in Server/planet_conquest.mjs.");

            int serverHalfTiles = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.AreEqual(PlanetSurfaceGenerator.OpenWorldHalfTiles, serverHalfTiles);
        }

        [Test]
        public void KharDunOpenFrontierWorldData_Has2000mSpanAndPreservedInnerCore()
        {
            Assert.AreEqual(ExpectedSpan, KharDunOpenFrontierWorldData.SpanMeters, 0.001f);
            Assert.AreEqual(-880f, KharDunOpenFrontierWorldData.MinX, 0.001f);
            Assert.AreEqual(1120f, KharDunOpenFrontierWorldData.MaxX, 0.001f);
            Assert.AreEqual(-930f, KharDunOpenFrontierWorldData.MinZ, 0.001f);
            Assert.AreEqual(1070f, KharDunOpenFrontierWorldData.MaxZ, 0.001f);
            Assert.AreEqual(ExpectedSpan, KharDunOpenFrontierWorldData.MaxX - KharDunOpenFrontierWorldData.MinX, 0.001f);
            Assert.AreEqual(ExpectedSpan, KharDunOpenFrontierWorldData.MaxZ - KharDunOpenFrontierWorldData.MinZ, 0.001f);
            Assert.AreEqual(120f, KharDunOpenFrontierWorldData.OriginOffsetX, 0.001f);
            Assert.AreEqual(70f, KharDunOpenFrontierWorldData.OriginOffsetZ, 0.001f);

            Assert.AreEqual(-4f, KharDunOpenFrontierWorldData.InnerCoreMinX, 0.001f);
            Assert.AreEqual(234f, KharDunOpenFrontierWorldData.InnerCoreMaxX, 0.001f);
            Assert.AreEqual(-4f, KharDunOpenFrontierWorldData.InnerCoreMinZ, 0.001f);
            Assert.AreEqual(145f, KharDunOpenFrontierWorldData.InnerCoreMaxZ, 0.001f);
            Assert.IsTrue(KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(120f, 70f));
            Assert.IsTrue(KharDunOpenFrontierWorldData.IsInsideFrontierBounds(-880f, -930f));
            Assert.IsTrue(KharDunOpenFrontierWorldData.IsInsideFrontierBounds(1120f, 1070f));
            Assert.IsFalse(KharDunOpenFrontierWorldData.IsInsideFrontierBounds(-881f, 70f));
            Assert.IsFalse(KharDunOpenFrontierWorldData.IsInsideFrontierBounds(1121f, 70f));
        }

        [Test]
        public void KharDunOpenFrontierWorldData_OuterMonsterAnchors_AreValidAndOutsideCoreAndHabitats()
        {
            IReadOnlyList<KharDunFrontierSpawnAnchorDef> anchors = KharDunOpenFrontierWorldData.GetOuterMonsterAnchors();
            IReadOnlyList<PlanetaryHabitatDef> habitats = KharDunOpenFrontierWorldData.GetPlanetaryHabitats();
            Assert.IsNotNull(anchors);
            Assert.AreEqual(4, anchors.Count);
            Assert.AreEqual(7, habitats.Count);

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            float cx = KharDunOpenFrontierWorldData.OriginOffsetX;
            float cz = KharDunOpenFrontierWorldData.OriginOffsetZ;

            for (int i = 0; i < anchors.Count; i++)
            {
                KharDunFrontierSpawnAnchorDef a = anchors[i];
                Assert.IsNotNull(a);
                Assert.IsFalse(string.IsNullOrWhiteSpace(a.Id), $"Anchor[{i}] has empty Id.");
                Assert.IsTrue(ids.Add(a.Id), $"Duplicate Khar-Dun anchor Id: {a.Id}.");
                Assert.IsTrue(KharDunOpenFrontierWorldData.IsInsideFrontierBounds(a.PosX, a.PosZ), $"{a.Id} out of bounds.");
                Assert.IsFalse(KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(a.PosX, a.PosZ), $"{a.Id} intrudes into Cenario A.");
                Assert.Greater(a.PatrolRadiusMeters, 0f, $"{a.Id} patrol radius must be positive.");
                Assert.LessOrEqual(a.SuggestedMinLevel, a.SuggestedMaxLevel, $"{a.Id} invalid level range.");

                float dx = a.PosX - cx;
                float dz = a.PosZ - cz;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                Assert.Greater(dist, 500f, $"{a.Id} should sit in the outer 500..1000m band.");
                Assert.Less(dist, 1000f, $"{a.Id} should sit inside the 1000m outer radius.");

                for (int h = 0; h < habitats.Count; h++)
                {
                    PlanetaryHabitatDef hab = habitats[h];
                    Assert.IsFalse(
                        PlanetaryHabitatSystem.InEllipse(a.PosX, a.PosZ, hab.CenterX, hab.CenterZ, hab.RadiusX, hab.RadiusZ),
                        $"{a.Id} overlaps inner habitat {hab.Id}.");
                }

                AssertFinite(KharDunOpenFrontierWorldData.SampleFrontierTerrainY(a.PosX, a.PosZ), a.Id);
            }
        }

        [Test]
        public void KharDunOpenFrontierWorldData_PlusMinus500mSeam_HasNoCliffWall()
        {
            float cx = KharDunOpenFrontierWorldData.OriginOffsetX;
            float cz = KharDunOpenFrontierWorldData.OriginOffsetZ;
            float[][] dirs =
            {
                new[] { 1f, 0f },
                new[] { -1f, 0f },
                new[] { 0f, 1f },
                new[] { 0f, -1f }
            };

            const float step = 2f;
            foreach (float[] dir in dirs)
            {
                float prevY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(cx + dir[0] * 470f, cz + dir[1] * 470f);
                AssertFinite(prevY, "KharDunSeamStart");
                for (float r = 470f + step; r <= 530f; r += step)
                {
                    float y = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(cx + dir[0] * r, cz + dir[1] * r);
                    AssertFinite(y, $"KharDunSeam({dir[0]},{dir[1]})@{r}");
                    float slope = Math.Abs(y - prevY) / step;
                    Assert.LessOrEqual(slope, 0.5f, $"Cliff detected near 500m seam at dir=({dir[0]},{dir[1]}) r={r} slope={slope}.");
                    prevY = y;
                }
            }
        }

        [Test]
        public void VaelMoraLayout_OuterWorld_Is2000mWhileInnerDistrictStays1000m()
        {
            Assert.AreEqual(1000f, VaelMoraLayout.Size, 0.001f);
            Assert.IsTrue(VaelMoraLayout.IsInsideMap(new VmVec2(500f, 500f)));
            Assert.IsFalse(VaelMoraLayout.IsInsideMap(new VmVec2(-10f, 500f)));
            Assert.IsFalse(VaelMoraLayout.IsInsideMap(new VmVec2(1010f, 500f)));

            Assert.AreEqual(-500f, VaelMoraLayout.OuterWorldOrigin, 0.001f);
            Assert.AreEqual(ExpectedSpan, VaelMoraLayout.OuterWorldSize, 0.001f);
            Assert.AreEqual(1500f, VaelMoraLayout.OuterWorldMax, 0.001f);
            Assert.AreEqual(10f, VaelMoraLayout.OpenHorizonPerimeterInsetMeters, 0.001f);
            Assert.AreEqual(-490f, VaelMoraLayout.OuterWorldMinWalkable, 0.001f);
            Assert.AreEqual(1490f, VaelMoraLayout.OuterWorldMaxWalkable, 0.001f);

            Assert.IsTrue(VaelMoraLayout.IsInsideOuterWorld(new VmVec2(-500f, -500f)));
            Assert.IsTrue(VaelMoraLayout.IsInsideOuterWorld(new VmVec2(1500f, 1500f)));
            Assert.IsFalse(VaelMoraLayout.IsInsideOuterWorld(new VmVec2(-501f, 500f)));
            Assert.IsFalse(VaelMoraLayout.IsInsideOuterWorld(new VmVec2(1501f, 500f)));
        }

        [Test]
        public void VaelMoraWorldBuilder_GuardianArenaWorld_MovedOutside2000mSurfaceAtZ2400()
        {
            string builderPath = Path.Combine(
                ResolveRepoRoot(),
                "Game", "Assets", "Scripts", "Presentation", "VaelMora", "VaelMoraWorldBuilder.cs");
            Assert.IsTrue(File.Exists(builderPath), $"Missing {builderPath}.");

            string src = File.ReadAllText(builderPath);
            Match m = Regex.Match(
                src,
                @"GuardianArenaWorld\s*=\s*new\s+Vector3\(\s*([+-]?\d+(?:\.\d+)?)f?\s*,\s*([+-]?\d+(?:\.\d+)?)f?\s*,\s*([+-]?\d+(?:\.\d+)?)f?\s*\)");
            Assert.IsTrue(m.Success, "Could not locate GuardianArenaWorld definition in VaelMoraWorldBuilder.cs.");

            float x = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            float y = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            float z = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            Assert.AreEqual(500f, x, 0.001f);
            Assert.AreEqual(0f, y, 0.001f);
            Assert.AreEqual(2400f, z, 0.001f);
            Assert.Greater(z, VaelMoraLayout.OuterWorldMax, "GuardianArenaWorld must sit outside the 2000m surface.");
        }

        [Test]
        public void FerrumIXWorldData_HalfExtentMeters_Is1000m()
        {
            Assert.AreEqual(ExpectedHalfExtent, FerrumIXWorldData.HalfExtentMeters, 0.001f);
            Assert.AreEqual(455f, FerrumIXWorldData.OuterRingInnerRadius, 0.001f);
            Assert.AreEqual(920f, FerrumIXWorldData.OuterRingOuterRadius, 0.001f);

            float[][] causeways = FerrumIXWorldData.GetOuterCausewaySegments();
            Assert.AreEqual(6, causeways.Length);
            for (int i = 0; i < causeways.Length; i++)
            {
                for (int j = 0; j < causeways[i].Length; j++)
                    AssertFinite(causeways[i][j], $"FerrumCauseway[{i}][{j}]");
            }

            Assert.Less(FerrumIXWorldData.SampleTerrainVisualY(985f, 0f), 0f);
            Assert.Less(FerrumIXWorldData.SampleTerrainVisualY(-985f, 0f), 0f);
            Assert.Less(FerrumIXWorldData.SampleTerrainVisualY(0f, 985f), 0f);
            Assert.Less(FerrumIXWorldData.SampleTerrainVisualY(0f, -985f), 0f);
        }

        [Test]
        public void NoZeroWorldData_HalfExtentMeters_Is1000mAndPatrolRingIsWalkable()
        {
            Assert.AreEqual(ExpectedHalfExtent, NoZeroWorldData.HalfExtentMeters, 0.001f);
            Assert.AreEqual(620f, NoZeroWorldData.PatrolRingInnerRadius, 0.001f);
            Assert.AreEqual(820f, NoZeroWorldData.PatrolRingOuterRadius, 0.001f);
            Assert.AreEqual(-2f, NoZeroWorldData.PatrolRingY, 0.001f);

            float nY = NoZeroWorldData.SampleWalkableFloorY(0f, 720f, out bool nOk);
            float sY = NoZeroWorldData.SampleWalkableFloorY(0f, -720f, out bool sOk);
            float eY = NoZeroWorldData.SampleWalkableFloorY(720f, 0f, out bool eOk);
            float wY = NoZeroWorldData.SampleWalkableFloorY(-720f, 0f, out bool wOk);
            Assert.IsTrue(nOk && sOk && eOk && wOk, "All 4 cardinal points on PatrolRing R=720m must be walkable.");
            Assert.AreEqual(-2f, nY, 0.001f);
            Assert.AreEqual(-2f, sY, 0.001f);
            Assert.AreEqual(-2f, eY, 0.001f);
            Assert.AreEqual(-2f, wY, 0.001f);

            NoZeroWorldData.SampleWalkableFloorY(0f, 533f, out bool bnOk);
            NoZeroWorldData.SampleWalkableFloorY(533f, 0f, out bool beOk);
            Assert.IsTrue(bnOk && beOk, "Cardinal patrol bridges at R=533m must be walkable.");

            NoZeroWorldData.SampleWalkableFloorY(380f, 380f, out bool gapOk);
            Assert.IsFalse(gapOk, "Off-bridge diagonal in rift gap must remain non-walkable.");

            Assert.Less(NoZeroWorldData.SampleTerrainVisualY(985f, 0f), 0f);
            Assert.Less(NoZeroWorldData.SampleTerrainVisualY(-985f, 0f), 0f);
            Assert.Less(NoZeroWorldData.SampleTerrainVisualY(0f, 985f), 0f);
            Assert.Less(NoZeroWorldData.SampleTerrainVisualY(0f, -985f), 0f);
        }

        [Test]
        public void MiragemWorldData_HalfExtentMeters_Is1000m()
        {
            Assert.AreEqual(ExpectedHalfExtent, MiragemWorldData.HalfExtentMeters, 0.001f);
        }

        [Test]
        public void SelvaVyrWorldData_HalfExtentMeters_Is1000m()
        {
            Assert.AreEqual(ExpectedHalfExtent, SelvaVyrWorldData.HalfExtentMeters, 0.001f);
        }

        [Test]
        public void FendaDestrocosWorldData_HalfExtentMeters_Is1000m()
        {
            Assert.AreEqual(ExpectedHalfExtent, FendaDestrocosWorldData.HalfExtentMeters, 0.001f);
        }

        [Test]
        public void EclipsePerpetuoWorldData_HalfExtentMeters_Is1000m()
        {
            Assert.AreEqual(ExpectedHalfExtent, EclipsePerpetuoWorldData.HalfExtentMeters, 0.001f);
        }

        [Test]
        public void MarDeNevoaWorldData_HalfExtentMeters_Is1000m()
        {
            Assert.AreEqual(ExpectedHalfExtent, MarDeNevoaWorldData.HalfExtentMeters, 0.001f);
        }

        [Test]
        public void CoracaoAnuWorldData_HalfExtentMeters_Is1000m()
        {
            Assert.AreEqual(ExpectedHalfExtent, CoracaoAnuWorldData.HalfExtentMeters, 0.001f);
        }

        [Test]
        public void PortoLivreAnuWorldData_RemainsCompact500mEpilogue()
        {
            Assert.AreEqual(ExpectedCompactHalfExtent, PortoLivreAnuWorldData.HalfExtentMeters, 0.001f);
        }

        [Test]
        public void PlanetaryMonsterMovementRules_WorldLimitMeters_Is992m()
        {
            FieldInfo limitField = typeof(PlanetaryMonsterMovementRules).GetField(
                "WorldLimitMeters",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(limitField, "WorldLimitMeters constant must exist on PlanetaryMonsterMovementRules.");
            float limitValue = Convert.ToSingle(limitField.GetRawConstantValue(), CultureInfo.InvariantCulture);
            Assert.AreEqual(ExpectedWorldLimitMeters, limitValue, 0.001f);

            PlanetaryFloorSampler flatWalkable = (float x, float z, out bool walkable) =>
            {
                walkable = true;
                return 0f;
            };
            var noKeepOuts = new List<PlanetaryKeepOutZone>();

            Assert.IsTrue(PlanetaryMonsterMovementRules.IsSafeWalkableSpot(992f, 0f, noKeepOuts, flatWalkable, out _));
            Assert.IsTrue(PlanetaryMonsterMovementRules.IsSafeWalkableSpot(-992f, 0f, noKeepOuts, flatWalkable, out _));
            Assert.IsTrue(PlanetaryMonsterMovementRules.IsSafeWalkableSpot(0f, 992f, noKeepOuts, flatWalkable, out _));
            Assert.IsTrue(PlanetaryMonsterMovementRules.IsSafeWalkableSpot(0f, -992f, noKeepOuts, flatWalkable, out _));

            Assert.IsFalse(PlanetaryMonsterMovementRules.IsSafeWalkableSpot(992.5f, 0f, noKeepOuts, flatWalkable, out _));
            Assert.IsFalse(PlanetaryMonsterMovementRules.IsSafeWalkableSpot(-992.5f, 0f, noKeepOuts, flatWalkable, out _));
            Assert.IsFalse(PlanetaryMonsterMovementRules.IsSafeWalkableSpot(0f, 992.5f, noKeepOuts, flatWalkable, out _));
            Assert.IsFalse(PlanetaryMonsterMovementRules.IsSafeWalkableSpot(0f, -992.5f, noKeepOuts, flatWalkable, out _));
        }

        [Test]
        public void StarGalaxySystem_BasePlanetsStay11_ExtraConquestAndWaypointsAre12()
        {
            var galaxy = new StarGalaxySystem(7742);
            Assert.AreEqual(11, galaxy.Planets.Count);
            Assert.AreEqual(12, galaxy.ExtraConquestAndWaypointPlanets.Count);
            Assert.AreEqual(2, StarGalaxySystem.StoryWaypointPlanetIds.Length);
            Assert.AreEqual(10, StarGalaxySystem.ExtraCosmosConquestPlanetIds.Length);

            var baseIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < galaxy.Planets.Count; i++)
                baseIds.Add(galaxy.Planets[i].PlanetId);

            var extraIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < galaxy.ExtraConquestAndWaypointPlanets.Count; i++)
            {
                PlanetNode node = galaxy.ExtraConquestAndWaypointPlanets[i];
                Assert.IsNotNull(node);
                Assert.IsTrue(extraIds.Add(node.PlanetId), $"Duplicate extra planet id: {node.PlanetId}.");
                Assert.IsFalse(baseIds.Contains(node.PlanetId), $"Extra planet overlaps base list: {node.PlanetId}.");
            }

            Assert.IsTrue(StarGalaxySystem.IsStoryWaypointPlanetId("planet_mar_nevoa"));
            Assert.IsTrue(StarGalaxySystem.IsStoryWaypointPlanetId("PLANET_PORTO_LIVRE"));
            Assert.IsFalse(StarGalaxySystem.IsStoryWaypointPlanetId("cosmos_planet_12"));
            Assert.IsTrue(StarGalaxySystem.IsExtraCosmosConquestPlanetId("cosmos_planet_12"));
            Assert.IsTrue(StarGalaxySystem.IsExtraCosmosConquestPlanetId("COSMOS_PLANET_JUPITER"));
            Assert.IsFalse(StarGalaxySystem.IsExtraCosmosConquestPlanetId("planet_mar_nevoa"));
        }

        [Test]
        public void StarGalaxySystem_GetAnyPlanetAndCanLandOnPlanet_ResolveWaypointsAndExtras()
        {
            var galaxy = new StarGalaxySystem(7742);

            Assert.IsNotNull(galaxy.GetAnyPlanet("planet_terra_verde"));
            Assert.IsNotNull(galaxy.GetAnyPlanet("planet_secret_aether"));

            foreach (string id in StarGalaxySystem.StoryWaypointPlanetIds)
            {
                PlanetNode resolved = galaxy.GetAnyPlanet(id);
                Assert.IsNotNull(resolved, $"GetAnyPlanet failed for waypoint {id}.");
                Assert.IsNotNull(galaxy.GetPlanetOrSecret(id), $"GetPlanetOrSecret failed for waypoint {id}.");

                Assert.IsFalse(
                    galaxy.CanLandOnPlanet(id, warpDockLevel: 4, shieldLevel: 3, mainHeroLevel: 50, out _, out _),
                    $"{id} must remain gated below required hero level.");
                Assert.IsTrue(
                    galaxy.CanLandOnPlanet(id, warpDockLevel: 4, shieldLevel: 3, mainHeroLevel: 99, out _, out _),
                    $"{id} must be landable once progression requirements are met.");
            }

            foreach (string id in StarGalaxySystem.ExtraCosmosConquestPlanetIds)
            {
                PlanetNode resolved = galaxy.GetAnyPlanet(id);
                Assert.IsNotNull(resolved, $"GetAnyPlanet failed for extra cosmos planet {id}.");
                Assert.IsNotNull(galaxy.GetPlanetOrSecret(id), $"GetPlanetOrSecret failed for extra cosmos planet {id}.");
                Assert.IsTrue(
                    galaxy.CanLandOnPlanet(id, warpDockLevel: 4, shieldLevel: 3, mainHeroLevel: 99, out _, out _),
                    $"{id} must be landable once progression requirements are met.");
            }

            Assert.IsFalse(
                galaxy.CanLandOnPlanet("planet_does_not_exist", warpDockLevel: 4, shieldLevel: 3, mainHeroLevel: 99, out _, out _));
        }

        [Test]
        public void StarGalaxySystem_EnsureExtraConquestPlanetRegistered_ClonesIdempotentlyAndIsolatesTemplate()
        {
            var galaxy = new StarGalaxySystem(7742);
            PlanetNode template = galaxy.GetExtraConquestOrWaypointPlanet("cosmos_planet_12");
            Assert.IsNotNull(template);
            bool originalColonized = template.IsColonized;

            PlanetNode first = galaxy.EnsureExtraConquestPlanetRegistered("cosmos_planet_12");
            Assert.IsNotNull(first);
            Assert.AreEqual(12, galaxy.Planets.Count);
            Assert.IsFalse(ReferenceEquals(first, template), "Registered node must be cloned from template.");

            PlanetNode second = galaxy.EnsureExtraConquestPlanetRegistered("cosmos_planet_12");
            Assert.IsTrue(ReferenceEquals(first, second), "Second registration must be idempotent.");
            Assert.AreEqual(12, galaxy.Planets.Count);

            first.IsColonized = !originalColonized;
            Assert.AreEqual(originalColonized, template.IsColonized, "Mutating registered clone must not mutate template.");

            Assert.IsNull(galaxy.EnsureExtraConquestPlanetRegistered("planet_mar_nevoa"));
            Assert.IsNull(galaxy.EnsureExtraConquestPlanetRegistered("planet_does_not_exist"));
        }

        [Test]
        public void StarGalaxySystem_ResetShipAndOrbitForNewCampaign_StripsAllCosmosExtraPlanets()
        {
            var galaxy = new StarGalaxySystem(7742);
            Assert.IsNotNull(galaxy.EnsureExtraConquestPlanetRegistered("cosmos_planet_12"));
            Assert.IsNotNull(galaxy.EnsureExtraConquestPlanetRegistered("cosmos_planet_jupiter"));
            Assert.IsNotNull(galaxy.EnsureSecretCampaignPlanetRegistered("cosmos_planet_14"));
            Assert.AreEqual(14, galaxy.Planets.Count);

            galaxy.ResetShipAndOrbitForNewCampaign();

            Assert.AreEqual(11, galaxy.Planets.Count);
            for (int i = 0; i < galaxy.Planets.Count; i++)
            {
                string id = galaxy.Planets[i].PlanetId ?? string.Empty;
                Assert.IsFalse(
                    id.StartsWith("cosmos_planet_", StringComparison.OrdinalIgnoreCase),
                    $"ResetShipAndOrbitForNewCampaign leaked {id}.");
            }
        }

        [Test]
        public void StarGalaxySystem_ExtraCosmosPlanets_MatchTheaterCatalogAndServerParity()
        {
            var expectedFromGalaxy = new HashSet<string>(
                StarGalaxySystem.ExtraCosmosConquestPlanetIds,
                StringComparer.OrdinalIgnoreCase);

            var secretIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<SecretPlanetSceneSpec> allSecrets = SecretPlanetSceneCatalog.GetAll();
            for (int i = 0; i < allSecrets.Count; i++)
                secretIds.Add(allSecrets[i].PlanetId);

            var nonSecretTheaters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<SquadPlanetTheaterSpec> theaters = SquadPlanetTheaterCatalog.GetAllCosmosExtraTheaters();
            for (int i = 0; i < theaters.Count; i++)
            {
                string id = theaters[i].PlanetId;
                if (!secretIds.Contains(id))
                    nonSecretTheaters.Add(id);
            }

            Assert.AreEqual(10, nonSecretTheaters.Count);
            Assert.IsTrue(expectedFromGalaxy.SetEquals(nonSecretTheaters), "StarGalaxySystem must match non-secret SquadPlanetTheaterCatalog IDs.");

            string serverPath = Path.Combine(ResolveRepoRoot(), "Server", "planet_conquest.mjs");
            Assert.IsTrue(File.Exists(serverPath), $"Missing {serverPath}.");
            HashSet<string> serverIds = ParseServerNonSecretCosmosPlanetIds(File.ReadAllText(serverPath));
            Assert.AreEqual(10, serverIds.Count);
            Assert.IsTrue(expectedFromGalaxy.SetEquals(serverIds), "StarGalaxySystem must match non-secret Server/planet_conquest.mjs IDs.");
        }

        [Test]
        public void SecretPlanetSceneCatalog_AetherSanctuary_DisablesPlanetaryConquestRts()
        {
            bool found = SecretPlanetSceneCatalog.TryGetByPlanetId("planet_secret_aether", out SecretPlanetSceneSpec spec);
            Assert.IsTrue(found, "planet_secret_aether must exist in SecretPlanetSceneCatalog.");
            Assert.IsNotNull(spec);
            Assert.IsFalse(spec.SupportsPlanetaryConquestRts, "planet_secret_aether must disable planetary conquest RTS.");

            var extraIds = new HashSet<string>(
                StarGalaxySystem.ExtraCosmosConquestPlanetIds,
                StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<SecretPlanetSceneSpec> allSecrets = SecretPlanetSceneCatalog.GetAll();
            for (int i = 0; i < allSecrets.Count; i++)
            {
                Assert.IsFalse(
                    extraIds.Contains(allSecrets[i].PlanetId),
                    $"Secret planet {allSecrets[i].PlanetId} must not appear in ExtraCosmosConquestPlanetIds.");
            }
        }

        [Test]
        public void TerraNovaOrbitalEntryRules_WaypointIds_MatchStarGalaxySystem()
        {
            Assert.AreEqual("planet_mar_nevoa", TerraNovaOrbitalEntryRules.MarDeNevoaSpacePlanetId);
            Assert.AreEqual("planet_porto_livre", TerraNovaOrbitalEntryRules.PortoLivreSpacePlanetId);

            Assert.IsTrue(StarGalaxySystem.IsStoryWaypointPlanetId(TerraNovaOrbitalEntryRules.MarDeNevoaSpacePlanetId));
            Assert.IsTrue(StarGalaxySystem.IsStoryWaypointPlanetId(TerraNovaOrbitalEntryRules.PortoLivreSpacePlanetId));
            Assert.IsFalse(StarGalaxySystem.IsExtraCosmosConquestPlanetId(TerraNovaOrbitalEntryRules.MarDeNevoaSpacePlanetId));
            Assert.IsFalse(StarGalaxySystem.IsExtraCosmosConquestPlanetId(TerraNovaOrbitalEntryRules.PortoLivreSpacePlanetId));
        }
    }
}
