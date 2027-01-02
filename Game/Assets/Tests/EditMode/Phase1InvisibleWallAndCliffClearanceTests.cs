using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode puro-Core validando a desobstrucao do corredor noroeste na Fase 1
    /// (CanyonCliff_24), a elevacao vertical da base por faixa em falesias com beiral
    /// (preservando o topo integral) e os guardas estruturais do sanitizer e da vegetacao.
    /// </summary>
    public sealed class Phase1InvisibleWallAndCliffClearanceTests
    {
        private const string EnvironmentBuilderPath = "Game/Assets/Scripts/Presentation/Environment/KharDunPhase1BiomeEnvironmentBuilder.cs";
        private const string SanitizerPath = "Game/Assets/Scripts/Presentation/Environment/OverhangingCliffColliderSanitizer.cs";
        private const string VegetationPath = "Game/Assets/Scripts/Presentation/Environment/KharDunZoneAVegetation.cs";

        private readonly struct CanyonWallEntry
        {
            public readonly string Model;
            public readonly float GridX;
            public readonly float GridY;
            public readonly float YawDeg;
            public readonly float ScaleX;
            public readonly float ScaleY;
            public readonly float ScaleZ;

            public CanyonWallEntry(string model, float gridX, float gridY, float yawDeg, float scaleX, float scaleY, float scaleZ)
            {
                Model = model;
                GridX = gridX;
                GridY = gridY;
                YawDeg = yawDeg;
                ScaleX = scaleX;
                ScaleY = scaleY;
                ScaleZ = scaleZ;
            }
        }

        private static string FindRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                    continue;

                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Could not locate repository root from AppContext.BaseDirectory or current directory.");
            return null;
        }

        private static string ReadRepoFile(string relativePath)
        {
            string fullPath = Path.Combine(FindRepoRoot(), relativePath);
            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + relativePath);
            return File.ReadAllText(fullPath);
        }

        private static string StripCStyleComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n' && source[i] != '\r')
                        i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < len && !(source[i] == '*' && source[i + 1] == '/'))
                        i++;
                    i = i + 1 < len ? i + 2 : len;
                    sb.Append(' ');
                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                                       || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        char s = source[i];
                        sb.Append(s);
                        i++;
                        if (isVerbatim)
                        {
                            if (s == '"')
                            {
                                if (i < len && source[i] == '"')
                                {
                                    sb.Append(source[i]);
                                    i++;
                                    continue;
                                }
                                break;
                            }
                        }
                        else
                        {
                            if (s == '\\' && i < len)
                            {
                                sb.Append(source[i]);
                                i++;
                                continue;
                            }
                            if (s == '"')
                                break;
                        }
                    }
                    continue;
                }

                if (ch == '\'')
                {
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        char s = source[i];
                        sb.Append(s);
                        i++;
                        if (s == '\\' && i < len)
                        {
                            sb.Append(source[i]);
                            i++;
                            continue;
                        }
                        if (s == '\'')
                            break;
                    }
                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string codeWithoutComments, string signatureToken)
        {
            int sigIdx = codeWithoutComments.IndexOf(signatureToken, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, "Could not find method signature: " + signatureToken);

            int openIdx = codeWithoutComments.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openIdx, 0, "Could not find opening brace for: " + signatureToken);

            int depth = 0;
            int i = openIdx;
            int len = codeWithoutComments.Length;
            while (i < len)
            {
                char ch = codeWithoutComments[i];
                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && codeWithoutComments[i - 1] == '@')
                        || (i >= 2 && ((codeWithoutComments[i - 2] == '@' && codeWithoutComments[i - 1] == '$')
                                       || (codeWithoutComments[i - 2] == '$' && codeWithoutComments[i - 1] == '@')));
                    i++;
                    while (i < len)
                    {
                        char s = codeWithoutComments[i++];
                        if (isVerbatim)
                        {
                            if (s == '"')
                            {
                                if (i < len && codeWithoutComments[i] == '"')
                                {
                                    i++;
                                    continue;
                                }
                                break;
                            }
                        }
                        else
                        {
                            if (s == '\\' && i < len)
                            {
                                i++;
                                continue;
                            }
                            if (s == '"')
                                break;
                        }
                    }
                    continue;
                }

                if (ch == '\'')
                {
                    i++;
                    while (i < len)
                    {
                        char s = codeWithoutComments[i++];
                        if (s == '\\' && i < len)
                        {
                            i++;
                            continue;
                        }
                        if (s == '\'')
                            break;
                    }
                    continue;
                }

                if (ch == '{')
                    depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return codeWithoutComments.Substring(openIdx, i - openIdx + 1);
                }

                i++;
            }

            Assert.Fail("Unbalanced braces in method: " + signatureToken);
            return string.Empty;
        }

        private static List<CanyonWallEntry> ParseCanyonWalls(string builderSource)
        {
            string code = StripCStyleComments(builderSource);
            int declIdx = code.IndexOf("canyonWalls =", StringComparison.Ordinal);
            Assert.GreaterOrEqual(declIdx, 0, "Could not find canyonWalls declaration in KharDunPhase1BiomeEnvironmentBuilder.cs.");

            int openIdx = code.IndexOf('{', declIdx);
            Assert.GreaterOrEqual(openIdx, 0, "Could not find opening brace of canyonWalls array.");

            int closeIdx = code.IndexOf("};", openIdx, StringComparison.Ordinal);
            Assert.Greater(closeIdx, openIdx, "Could not find closing brace of canyonWalls array.");

            string block = code.Substring(openIdx + 1, closeIdx - openIdx - 1);
            var rx = new Regex(
                @"\(\s*""(?<model>[^""]+)""\s*,\s*(?<gx>-?\d+(?:\.\d+)?)f\s*,\s*(?<gy>-?\d+(?:\.\d+)?)f\s*,\s*(?<yaw>-?\d+(?:\.\d+)?)f\s*,\s*(?<sx>-?\d+(?:\.\d+)?)f\s*,\s*(?<sy>-?\d+(?:\.\d+)?)f\s*,\s*(?<sz>-?\d+(?:\.\d+)?)f\s*\)",
                RegexOptions.CultureInvariant);

            var entries = new List<CanyonWallEntry>();
            foreach (Match m in rx.Matches(block))
            {
                entries.Add(new CanyonWallEntry(
                    m.Groups["model"].Value,
                    float.Parse(m.Groups["gx"].Value, CultureInfo.InvariantCulture),
                    float.Parse(m.Groups["gy"].Value, CultureInfo.InvariantCulture),
                    float.Parse(m.Groups["yaw"].Value, CultureInfo.InvariantCulture),
                    float.Parse(m.Groups["sx"].Value, CultureInfo.InvariantCulture),
                    float.Parse(m.Groups["sy"].Value, CultureInfo.InvariantCulture),
                    float.Parse(m.Groups["sz"].Value, CultureInfo.InvariantCulture)));
            }

            return entries;
        }

        private static void WorldToYawLocalXZ(
            float worldX, float worldZ,
            float originX, float originZ,
            float yawDeg,
            out float localX, out float localZ)
        {
            double rad = yawDeg * (Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            float dx = worldX - originX;
            float dz = worldZ - originZ;
            // Inverso da rotacao em torno de Y (yawDeg) no espaco LH.
            localX = dx * cos - dz * sin;
            localZ = dx * sin + dz * cos;
        }

        private static void YawLocalToWorldXZ(
            float localX, float localZ,
            float originX, float originZ,
            float yawDeg,
            out float worldX, out float worldZ)
        {
            double rad = yawDeg * (Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            // Equivalente a origin + rotY(yawDeg) * (localX, 0, localZ).
            worldX = originX + localX * cos + localZ * sin;
            worldZ = originZ - localX * sin + localZ * cos;
        }

        private static bool ContainsXZ(LocalColliderBoxSpec box, float localX, float localZ)
        {
            return Math.Abs(localX - box.CenterX) <= box.SizeX * 0.5f
                && Math.Abs(localZ - box.CenterZ) <= box.SizeZ * 0.5f;
        }

        private static float DistanceToBoxXZ(LocalColliderBoxSpec box, float localX, float localZ)
        {
            float dx = Math.Max(Math.Abs(localX - box.CenterX) - box.SizeX * 0.5f, 0f);
            float dz = Math.Max(Math.Abs(localZ - box.CenterZ) - box.SizeZ * 0.5f, 0f);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        [Test]
        public void CanyonCliff24_NorthwestCorridor_IsCompletelyClearOfCliffSubBoxes_AndRonanCanWalkNorth()
        {
            List<CanyonWallEntry> canyonWalls = ParseCanyonWalls(ReadRepoFile(EnvironmentBuilderPath));
            Assert.GreaterOrEqual(canyonWalls.Count, 24, "canyonWalls must contain at least 24 entries.");

            CanyonWallEntry cliff24 = canyonWalls[23];
            Assert.AreEqual(
                OverhangingCliffProfile.CanyonCliff02,
                OverhangingCliffFootprintRules.ResolveProfile(cliff24.Model, null),
                "canyonWalls[23] (CanyonCliff_24) must resolve to CanyonCliff02.");

            KharDunCenarioAGridData grid = KharDunCenarioAGridData.Build();
            int tileX = (int)Math.Round(cliff24.GridX);
            int tileY = (int)Math.Round(cliff24.GridY);
            Assert.IsFalse(
                grid.Walkable[tileX, tileY],
                "CanyonCliff_24 anchor (" + tileX + ", " + tileY + ") must remain on non-walkable CliffRock.");

            // Bounds reais do FBX cliff_namaqualand_02 em coordenadas locais (s=1).
            const float rawMinX = -10.5464f;
            const float rawMinY = -0.1598f;
            const float rawMinZ = -4.3990f;
            const float rawSizeX = 20.2275f;
            const float rawSizeY = 7.1838f;
            const float rawSizeZ = 6.5934f;

            float minX = rawMinX * cliff24.ScaleX;
            float minY = rawMinY * cliff24.ScaleY;
            float minZ = rawMinZ * cliff24.ScaleZ;
            float sizeX = rawSizeX * cliff24.ScaleX;
            float sizeY = rawSizeY * cliff24.ScaleY;
            float sizeZ = rawSizeZ * cliff24.ScaleZ;

            LocalColliderBoxSpec[] subBoxes = OverhangingCliffFootprintRules.ComputeLocalSubBoxes(
                OverhangingCliffProfile.CanyonCliff02,
                minX, minY, minZ,
                sizeX, sizeY, sizeZ);
            Assert.AreEqual(4, subBoxes.Length, "CanyonCliff02 must produce 4 sub-boxes.");

            for (int i = 0; i < subBoxes.Length; i++)
            {
                float minFracY = OverhangingCliffFootprintRules.GetStripMinFracY(OverhangingCliffProfile.CanyonCliff02, i);
                subBoxes[i] = OverhangingCliffFootprintRules.ApplyStripBaseElevation(subBoxes[i], minFracY);
            }

            float originX = KharDunCenarioAGridData.GridToWorldX(cliff24.GridX);
            float originZ = KharDunCenarioAGridData.GridToWorldZ(cliff24.GridY);

            float[,] blockedPoints =
            {
                { 50.8f, 114.8f },
                { 52.2f, 113.0f },
                { 52.2f, 114.5f },
                { 52.2f, 116.0f },
                { 52.2f, 118.0f },
                { 53.5f, 115.0f }
            };

            for (int p = 0; p < blockedPoints.GetLength(0); p++)
            {
                float wx = blockedPoints[p, 0];
                float wz = blockedPoints[p, 1];
                float lx;
                float lz;
                WorldToYawLocalXZ(wx, wz, originX, originZ, cliff24.YawDeg, out lx, out lz);

                for (int i = 0; i < subBoxes.Length; i++)
                {
                    Assert.IsFalse(
                        ContainsXZ(subBoxes[i], lx, lz),
                        "Corridor point (" + wx + ", " + wz + ") must NOT be inside CanyonCliff_24 strip " + i + ".");

                    float dist = DistanceToBoxXZ(subBoxes[i], lx, lz);
                    Assert.Greater(
                        dist,
                        1.5f,
                        "Corridor point (" + wx + ", " + wz + ") must stay > 1.5m clear of CanyonCliff_24 strip " + i + " (actual: " + dist + "m).");
                }
            }

            // Confirma ida e volta de transformacao yaw para um centro de faixa.
            float checkWx;
            float checkWz;
            YawLocalToWorldXZ(subBoxes[2].CenterX, subBoxes[2].CenterZ, originX, originZ, cliff24.YawDeg, out checkWx, out checkWz);
            float roundTripLx;
            float roundTripLz;
            WorldToYawLocalXZ(checkWx, checkWz, originX, originZ, cliff24.YawDeg, out roundTripLx, out roundTripLz);
            Assert.IsTrue(ContainsXZ(subBoxes[2], roundTripLx, roundTripLz), "Strip 2 center must remain solid under yaw round-trip.");
        }

        [Test]
        public void CanyonCliff02_StripBaseElevation_RaisesFloatingTips_AndPreservesFullTopHeight()
        {
            float strip0Frac = OverhangingCliffFootprintRules.GetStripMinFracY(OverhangingCliffProfile.CanyonCliff02, 0);
            Assert.GreaterOrEqual(strip0Frac, 0.10f, "CanyonCliff02 strip 0 must define a raised base fraction >= 0.10.");
            Assert.AreEqual(0f, OverhangingCliffFootprintRules.GetStripMinFracY(OverhangingCliffProfile.CanyonCliff02, 2), "CanyonCliff02 strip 2 rests on the ground (0f).");

            Assert.AreEqual(0f, OverhangingCliffFootprintRules.GetStripMinFracY(OverhangingCliffProfile.CanyonCliff02, -1), "Negative strip index must return 0f.");
            Assert.AreEqual(0f, OverhangingCliffFootprintRules.GetStripMinFracY(OverhangingCliffProfile.CanyonCliff02, 99), "Out-of-range strip index must return 0f.");
            Assert.AreEqual(0f, OverhangingCliffFootprintRules.GetStripMinFracY(OverhangingCliffProfile.CaveMountainEntrance, 0), "CaveMountainEntrance must return 0f.");

            const float rawMinX = -10.5464f;
            const float rawMinY = -0.1598f;
            const float rawMinZ = -4.3990f;
            const float rawSizeX = 20.2275f;
            const float rawSizeY = 7.1838f;
            const float rawSizeZ = 6.5934f;
            const float scaleY = 1.5f;

            float minY = rawMinY * scaleY;
            float sizeY = rawSizeY * scaleY;

            LocalColliderBoxSpec[] subBoxes = OverhangingCliffFootprintRules.ComputeLocalSubBoxes(
                OverhangingCliffProfile.CanyonCliff02,
                rawMinX, minY, rawMinZ,
                rawSizeX, sizeY, rawSizeZ);
            Assert.AreEqual(4, subBoxes.Length, "CanyonCliff02 must produce 4 strips.");

            LocalColliderBoxSpec originalStrip0 = subBoxes[0];
            float originalTopY = originalStrip0.CenterY + originalStrip0.SizeY * 0.5f;
            float originalBottomY = originalStrip0.CenterY - originalStrip0.SizeY * 0.5f;

            var elevated = new LocalColliderBoxSpec[subBoxes.Length];
            for (int i = 0; i < subBoxes.Length; i++)
            {
                float frac = OverhangingCliffFootprintRules.GetStripMinFracY(OverhangingCliffProfile.CanyonCliff02, i);
                elevated[i] = OverhangingCliffFootprintRules.ApplyStripBaseElevation(subBoxes[i], frac);
            }

            float elevatedTopY = elevated[0].CenterY + elevated[0].SizeY * 0.5f;
            float elevatedBottomY = elevated[0].CenterY - elevated[0].SizeY * 0.5f;

            Assert.AreEqual(originalTopY, elevatedTopY, 0.001f, "Strip 0 topY must be preserved exactly.");
            Assert.AreEqual(originalBottomY + strip0Frac * sizeY, elevatedBottomY, 0.001f, "Strip 0 bottom must rise by strip0Frac * sizeY.");

            const float bMinWorldY = 1.33f;
            float worldBottomY = bMinWorldY + (elevatedBottomY - minY);
            Assert.Greater(
                worldBottomY,
                2.45f,
                "Elevated cliff strip 0 world bottom (" + worldBottomY + "m) must clear Ronan's head (2.20m) standing on sand.");

            // Entradas degeneradas retornam spec inalterado.
            LocalColliderBoxSpec unchangedZero = OverhangingCliffFootprintRules.ApplyStripBaseElevation(originalStrip0, 0f);
            LocalColliderBoxSpec unchangedNeg = OverhangingCliffFootprintRules.ApplyStripBaseElevation(originalStrip0, -0.25f);
            LocalColliderBoxSpec unchangedNaN = OverhangingCliffFootprintRules.ApplyStripBaseElevation(originalStrip0, float.NaN);
            var zeroHeightSpec = new LocalColliderBoxSpec(1f, 2f, 3f, 4f, 0f, 5f);
            LocalColliderBoxSpec unchangedZeroSizeY = OverhangingCliffFootprintRules.ApplyStripBaseElevation(zeroHeightSpec, 0.2f);
            var negHeightSpec = new LocalColliderBoxSpec(1f, 2f, 3f, 4f, -2f, 5f);
            LocalColliderBoxSpec unchangedNegSizeY = OverhangingCliffFootprintRules.ApplyStripBaseElevation(negHeightSpec, 0.2f);

            Assert.AreEqual(originalStrip0.CenterY, unchangedZero.CenterY, 0f);
            Assert.AreEqual(originalStrip0.SizeY, unchangedZero.SizeY, 0f);
            Assert.AreEqual(originalStrip0.CenterY, unchangedNeg.CenterY, 0f);
            Assert.AreEqual(originalStrip0.SizeY, unchangedNeg.SizeY, 0f);
            Assert.AreEqual(originalStrip0.CenterY, unchangedNaN.CenterY, 0f);
            Assert.AreEqual(originalStrip0.SizeY, unchangedNaN.SizeY, 0f);
            Assert.AreEqual(zeroHeightSpec.CenterY, unchangedZeroSizeY.CenterY, 0f);
            Assert.AreEqual(zeroHeightSpec.SizeY, unchangedZeroSizeY.SizeY, 0f);
            Assert.AreEqual(negHeightSpec.CenterY, unchangedNegSizeY.CenterY, 0f);
            Assert.AreEqual(negHeightSpec.SizeY, unchangedNegSizeY.SizeY, 0f);

            // Fracao extrema 0.99f deve ser limitada a 0.90f preservando o topo.
            LocalColliderBoxSpec clamped = OverhangingCliffFootprintRules.ApplyStripBaseElevation(originalStrip0, 0.99f);
            float clampedTopY = clamped.CenterY + clamped.SizeY * 0.5f;
            float clampedBottomY = clamped.CenterY - clamped.SizeY * 0.5f;
            Assert.AreEqual(originalTopY, clampedTopY, 0.001f, "Clamped extreme fraction must still preserve topY.");
            Assert.AreEqual(originalBottomY + 0.90f * originalStrip0.SizeY, clampedBottomY, 0.001f, "Extreme minFracY must clamp to 0.90f.");
        }

        [Test]
        public void SanitizerAndVegetation_SourceGuards_ApplyStripElevation_AndSyncSolidRockColliders()
        {
            string sanitizerCode = StripCStyleComments(ReadRepoFile(SanitizerPath));
            StringAssert.Contains("GetStripMinFracY", sanitizerCode, "OverhangingCliffColliderSanitizer must query GetStripMinFracY.");
            StringAssert.Contains("ApplyStripBaseElevation", sanitizerCode, "OverhangingCliffColliderSanitizer must call ApplyStripBaseElevation.");

            string vegCode = StripCStyleComments(ReadRepoFile(VegetationPath));
            StringAssert.Contains("IsSolidRockTypeIndex", vegCode, "KharDunZoneAVegetation must define IsSolidRockTypeIndex.");

            string ensureFromChunksBody = ExtractMethodBody(vegCode, "private int EnsureSolidRockCollidersFromBuiltChunks()");
            StringAssert.Contains("_chunks", ensureFromChunksBody, "EnsureSolidRockCollidersFromBuiltChunks must read from _chunks.");

            string ensureCollidersBody = ExtractMethodBody(vegCode, "public int EnsureSolidRockColliders()");
            StringAssert.Contains("EnsureBuilt()", ensureCollidersBody, "EnsureSolidRockColliders must call EnsureBuilt().");
            StringAssert.Contains("EnsureSolidRockCollidersFromBuiltChunks()", ensureCollidersBody, "EnsureSolidRockColliders must call EnsureSolidRockCollidersFromBuiltChunks().");

            string drawBody = ExtractMethodBody(vegCode, "public void Draw(Camera cam)");
            StringAssert.Contains("CenarioADeclutterDensityMultiplier", drawBody, "Draw(Camera cam) must apply CenarioADeclutterDensityMultiplier.");
            StringAssert.Contains("IsSolidRockTypeIndex", drawBody, "Draw(Camera cam) must check IsSolidRockTypeIndex.");
            StringAssert.Contains("c.M.Length", drawBody, "Draw(Camera cam) must use full c.M.Length for solid rock types.");
        }
    }
}
