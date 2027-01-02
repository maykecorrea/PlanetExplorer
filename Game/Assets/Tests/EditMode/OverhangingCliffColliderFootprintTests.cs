using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode puro-Core (sem dependencia de UnityEngine/UnityEditor) validando
    /// os recortes de base real das falesias com beiral, a abertura da caverna da montanha,
    /// o reconhecimento por nos filhos do FBX e os guardas estruturais do sanitizer em Khar-Dun.
    /// </summary>
    public sealed class OverhangingCliffColliderFootprintTests
    {
        private const string RuntimeControllerPath = "Game/Assets/Scripts/Presentation/KharDunSceneRuntimeController.cs";
        private const string SanitizerPath = "Game/Assets/Scripts/Presentation/Environment/OverhangingCliffColliderSanitizer.cs";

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
            var sb = new System.Text.StringBuilder(source.Length);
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
            // Inverso de Quaternion.Euler(0, yawDeg, 0) no espaco LH da Unity.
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
            // Equivalente a origin + Quaternion.Euler(0, yawDeg, 0) * (localX, 0, localZ).
            worldX = originX + localX * cos + localZ * sin;
            worldZ = originZ - localX * sin + localZ * cos;
        }

        private static bool ContainsXZ(LocalColliderBoxSpec box, float localX, float localZ)
        {
            return Math.Abs(localX - box.CenterX) <= box.SizeX * 0.5f
                && Math.Abs(localZ - box.CenterZ) <= box.SizeZ * 0.5f;
        }

        private static bool ContainsAnyXZ(LocalColliderBoxSpec[] boxes, float localX, float localZ)
        {
            for (int i = 0; i < boxes.Length; i++)
            {
                if (ContainsXZ(boxes[i], localX, localZ))
                    return true;
            }
            return false;
        }

        private static bool ContainsNormalizedXZ(IReadOnlyList<NormalizedBoxStrip> strips, float normX, float normZ)
        {
            for (int i = 0; i < strips.Count; i++)
            {
                NormalizedBoxStrip s = strips[i];
                if (Math.Abs(normX - s.CenterFracX) <= s.SizeFracX * 0.5f
                    && Math.Abs(normZ - s.CenterFracZ) <= s.SizeFracZ * 0.5f)
                {
                    return true;
                }
            }
            return false;
        }

        private static float DistanceToBoxXZ(LocalColliderBoxSpec box, float localX, float localZ)
        {
            float dx = Math.Max(Math.Abs(localX - box.CenterX) - box.SizeX * 0.5f, 0f);
            float dz = Math.Max(Math.Abs(localZ - box.CenterZ) - box.SizeZ * 0.5f, 0f);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float MinDistanceToBoxesXZ(LocalColliderBoxSpec[] boxes, float localX, float localZ)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < boxes.Length; i++)
            {
                float d = DistanceToBoxXZ(boxes[i], localX, localZ);
                if (d < best)
                    best = d;
            }
            return best;
        }

        private static void ComputeWorldAabbXZ(
            LocalColliderBoxSpec box,
            float originX, float originZ,
            float yawDeg,
            out float minX, out float maxX,
            out float minZ, out float maxZ)
        {
            minX = float.PositiveInfinity;
            maxX = float.NegativeInfinity;
            minZ = float.PositiveInfinity;
            maxZ = float.NegativeInfinity;

            float halfX = box.SizeX * 0.5f;
            float halfZ = box.SizeZ * 0.5f;
            float[] signs = { -1f, 1f };

            foreach (float sx in signs)
            {
                foreach (float sz in signs)
                {
                    float wx;
                    float wz;
                    YawLocalToWorldXZ(box.CenterX + sx * halfX, box.CenterZ + sz * halfZ, originX, originZ, yawDeg, out wx, out wz);
                    if (wx < minX) minX = wx;
                    if (wx > maxX) maxX = wx;
                    if (wz < minZ) minZ = wz;
                    if (wz > maxZ) maxZ = wz;
                }
            }
        }

        [Test]
        public void QuarryCliff02_AtScreenshotCoords_FreesRonanSand_AndKeepsRockBaseSolid()
        {
            // Bounds reais do FBX cliff_namaqualand_02 em coordenadas locais da Unity (LclRot=-90,0,0, s=1).
            const float rawMinX = -10.5464f;
            const float rawMinY = -0.1598f;
            const float rawMinZ = -4.3990f;
            const float rawSizeX = 20.2275f;
            const float rawSizeY = 7.1838f;
            const float rawSizeZ = 6.5934f;

            const float scaleX = 1.80f;
            const float scaleY = 1.62f;
            const float scaleZ = 1.65f;

            const float originX = 177.6f;
            const float originZ = 49.6f;
            const float yawDeg = 192f;

            float minX = rawMinX * scaleX;
            float minY = rawMinY * scaleY;
            float minZ = rawMinZ * scaleZ;
            float sizeX = rawSizeX * scaleX;
            float sizeY = rawSizeY * scaleY;
            float sizeZ = rawSizeZ * scaleZ;

            // Caixa antiga SolidBox de altura cheia com shrinkXZ = 0.82f.
            var oldBox = new LocalColliderBoxSpec(
                minX + sizeX * 0.5f,
                minY + sizeY * 0.5f,
                minZ + sizeZ * 0.5f,
                sizeX * 0.82f,
                sizeY,
                sizeZ * 0.82f);

            float oldAabbMinX;
            float oldAabbMaxX;
            float oldAabbMinZ;
            float oldAabbMaxZ;
            ComputeWorldAabbXZ(oldBox, originX, originZ, yawDeg, out oldAabbMinX, out oldAabbMaxX, out oldAabbMinZ, out oldAabbMaxZ);

            Assert.AreEqual(163.21f, oldAabbMinX, 0.05f, "Quarry_Cliff_02 old world AABB minX mismatch.");
            Assert.AreEqual(194.27f, oldAabbMaxX, 0.05f, "Quarry_Cliff_02 old world AABB maxX mismatch.");
            Assert.AreEqual(43.75f, oldAabbMinZ, 0.05f, "Quarry_Cliff_02 old world AABB minZ mismatch.");
            Assert.AreEqual(58.68f, oldAabbMaxZ, 0.05f, "Quarry_Cliff_02 old world AABB maxZ mismatch.");

            LocalColliderBoxSpec[] subBoxes = OverhangingCliffFootprintRules.ComputeLocalSubBoxes(
                OverhangingCliffProfile.CanyonCliff02,
                minX, minY, minZ,
                sizeX, sizeY, sizeZ);
            Assert.AreEqual(4, subBoxes.Length, "CanyonCliff02 must produce 4 base strips.");

            // Ambas as posicoes derivadas de Ronan caem dentro da AABB mundial antiga (X=[163.21,194.27], Z=[43.75,58.68])
            // e muito alem do beiral: ~3.3-3.8m fora da OBB antiga de 0.82x vs ~10.0m fora da base real de pedra.
            float[] ronanX = { 191.0f, 193.6f };
            float[] ronanZ = { 57.0f, 56.0f };
            for (int i = 0; i < ronanX.Length; i++)
            {
                float wx = ronanX[i];
                float wz = ronanZ[i];
                Assert.IsTrue(
                    wx >= oldAabbMinX && wx <= oldAabbMaxX && wz >= oldAabbMinZ && wz <= oldAabbMaxZ,
                    "Expected Ronan position (" + wx + ", " + wz + ") to fall inside the old 0.82x world AABB.");

                float lx;
                float lz;
                WorldToYawLocalXZ(wx, wz, originX, originZ, yawDeg, out lx, out lz);
                Assert.IsFalse(
                    ContainsAnyXZ(subBoxes, lx, lz),
                    "New CanyonCliff02 sub-boxes must keep Ronan sand FREE at (" + wx + ", " + wz + ").");

                float distOld = DistanceToBoxXZ(oldBox, lx, lz);
                float distNew = MinDistanceToBoxesXZ(subBoxes, lx, lz);
                Assert.Greater(distNew, distOld + 6.0f,
                    "New CanyonCliff02 footprint must free >6m of open sand compared to the old 0.82x box at (" + wx + ", " + wz + ").");
            }

            // Pontos de areia aberta sob o beiral que ficam ESTRITAMENTE dentro da OBB rotacionada antiga de 0.82x
            // e ficam 100% livres com as 4 faixas da base real.
            float[] overhangX = { 191.0f, 185.0f, 180.0f };
            float[] overhangZ = { 53.0f, 53.0f, 55.0f };
            for (int i = 0; i < overhangX.Length; i++)
            {
                float lx;
                float lz;
                WorldToYawLocalXZ(overhangX[i], overhangZ[i], originX, originZ, yawDeg, out lx, out lz);
                Assert.IsTrue(
                    ContainsXZ(oldBox, lx, lz),
                    "Expected overhang air point (" + overhangX[i] + ", " + overhangZ[i] + ") inside old rotated 0.82x OBB.");
                Assert.IsFalse(
                    ContainsAnyXZ(subBoxes, lx, lz),
                    "New CanyonCliff02 sub-boxes must free overhang air point (" + overhangX[i] + ", " + overhangZ[i] + ").");
            }

            // Base solida real de rocha continua bloqueada (inclui (177.6, 46.8) e o centro de cada faixa).
            float baseLx;
            float baseLz;
            WorldToYawLocalXZ(177.6f, 46.8f, originX, originZ, yawDeg, out baseLx, out baseLz);
            Assert.IsTrue(
                ContainsAnyXZ(subBoxes, baseLx, baseLz),
                "Real rock base at (177.6, 46.8) must remain SOLID in CanyonCliff02 sub-boxes.");

            for (int i = 0; i < subBoxes.Length; i++)
            {
                LocalColliderBoxSpec box = subBoxes[i];
                Assert.AreEqual(minY + sizeY * 0.5f, box.CenterY, 0.001f, "Full cliff height centerY must be preserved.");
                Assert.AreEqual(sizeY, box.SizeY, 0.001f, "Full cliff height sizeY must be preserved.");

                float stripWorldX;
                float stripWorldZ;
                YawLocalToWorldXZ(box.CenterX, box.CenterZ, originX, originZ, yawDeg, out stripWorldX, out stripWorldZ);
                float checkLx;
                float checkLz;
                WorldToYawLocalXZ(stripWorldX, stripWorldZ, originX, originZ, yawDeg, out checkLx, out checkLz);
                Assert.IsTrue(
                    ContainsXZ(box, checkLx, checkLz),
                    "Strip " + i + " world center (" + stripWorldX + ", " + stripWorldZ + ") must remain SOLID.");
            }
        }

        [Test]
        public void AllOverhangingCliffs_ReduceFootprintAreaOver60Percent_AndAreGapless()
        {
            OverhangingCliffProfile[] profiles =
            {
                OverhangingCliffProfile.CanyonCliff01,
                OverhangingCliffProfile.CanyonCliff02,
                OverhangingCliffProfile.CliffMountainside
            };

            foreach (OverhangingCliffProfile profile in profiles)
            {
                IReadOnlyList<NormalizedBoxStrip> strips = OverhangingCliffFootprintRules.GetNormalizedStrips(profile);
                Assert.AreEqual(4, strips.Count, profile + " must define exactly 4 X strips.");

                float sumArea = 0f;
                for (int i = 0; i < strips.Count; i++)
                {
                    NormalizedBoxStrip s = strips[i];
                    Assert.Greater(s.SizeFracX, 0f, profile + " strip " + i + " must have positive width.");
                    Assert.Greater(s.SizeFracZ, 0f, profile + " strip " + i + " must have positive depth.");
                    sumArea += s.SizeFracX * s.SizeFracZ;

                    if (i + 1 < strips.Count)
                    {
                        float maxX = s.CenterFracX + s.SizeFracX * 0.5f;
                        float nextMinX = strips[i + 1].CenterFracX - strips[i + 1].SizeFracX * 0.5f;
                        Assert.GreaterOrEqual(
                            maxX,
                            nextMinX - 0.002f,
                            profile + " has an X gap between strip " + i + " and strip " + (i + 1) + ".");
                    }
                }

                Assert.LessOrEqual(
                    sumArea,
                    0.40f,
                    profile + " normalized footprint area must be <= 0.40 (>= 60% reduction). Actual: " + sumArea);
            }
        }

        [Test]
        public void MountainCaveEntrance_KeepsDoorwayOpen_AndFlanksSolid()
        {
            IReadOnlyList<NormalizedBoxStrip> strips =
                OverhangingCliffFootprintRules.GetNormalizedStrips(OverhangingCliffProfile.CaveMountainEntrance);
            Assert.AreEqual(3, strips.Count, "CaveMountainEntrance must define left jamb, right jamb and rear wall.");

            // Vao da entrada da caverna permanece aberto.
            Assert.IsFalse(
                ContainsNormalizedXZ(strips, 0.615f, 0.65f),
                "Cave doorway center (0.615, 0.65) must be FREE.");
            Assert.IsFalse(
                ContainsNormalizedXZ(strips, 0.615f, 0.45f),
                "Cave doorway inner lane (0.615, 0.45) must be FREE.");

            // Batentes laterais e parede traseira permanecem solidos.
            Assert.IsTrue(
                ContainsNormalizedXZ(strips, 0.30f, 0.45f),
                "Cave left flank (0.30, 0.45) must be SOLID.");
            Assert.IsTrue(
                ContainsNormalizedXZ(strips, 0.82f, 0.45f),
                "Cave right flank (0.82, 0.45) must be SOLID.");
            Assert.IsTrue(
                ContainsNormalizedXZ(strips, 0.615f, 0.20f),
                "Cave rear wall (0.615, 0.20) must be SOLID.");
        }

        [Test]
        public void ResolveProfile_UsesChildMeshNodeNames_RejectsGenericNames()
        {
            Assert.AreEqual(
                OverhangingCliffProfile.CanyonCliff02,
                OverhangingCliffFootprintRules.ResolveProfile("Quarry_Cliff_02", new[] { "namaqualand_cliff_02_LOD0" }));

            Assert.AreEqual(
                OverhangingCliffProfile.CanyonCliff01,
                OverhangingCliffFootprintRules.ResolveProfile("Drive_Cave_FlankCliff_L", new[] { "kd_canyon_cliff_01" }));

            Assert.AreEqual(
                OverhangingCliffProfile.CaveMountainEntrance,
                OverhangingCliffFootprintRules.ResolveProfile("Drive_Cave_MountainFrame", new[] { "Moun" }));

            Assert.AreEqual(
                OverhangingCliffProfile.CliffMountainside,
                OverhangingCliffFootprintRules.ResolveProfile("Drive_Cliff", new[] { "kd_cliff_mountainside" }));

            Assert.AreEqual(
                OverhangingCliffProfile.None,
                OverhangingCliffFootprintRules.ResolveProfile("RandomRock", new[] { "Plane", "Boulder", "drone_rock_02_10m" }));
        }

        [Test]
        public void SourceGuards_SanitizerWiredBeforeNavBlocks_AndNeverUsesMeshVertices()
        {
            string runtimeCode = StripCStyleComments(ReadRepoFile(RuntimeControllerPath));
            int ensureIdx = runtimeCode.IndexOf("EnsureBuiltForCurrentScene(_gridA)", StringComparison.Ordinal);
            int sanitizeIdx = runtimeCode.IndexOf("OverhangingCliffColliderSanitizer.SanitizeForCenarioA()", StringComparison.Ordinal);
            int refreshIdx = runtimeCode.IndexOf("RefreshPropNavigationBlocks()", StringComparison.Ordinal);

            Assert.GreaterOrEqual(ensureIdx, 0, "KharDunSceneRuntimeController must call EnsureBuiltForCurrentScene(_gridA).");
            Assert.GreaterOrEqual(sanitizeIdx, 0, "KharDunSceneRuntimeController must call OverhangingCliffColliderSanitizer.SanitizeForCenarioA().");
            Assert.GreaterOrEqual(refreshIdx, 0, "KharDunSceneRuntimeController must call RefreshPropNavigationBlocks().");
            Assert.Greater(sanitizeIdx, ensureIdx, "SanitizeForCenarioA() must run AFTER EnsureBuiltForCurrentScene(_gridA).");
            Assert.Less(sanitizeIdx, refreshIdx, "SanitizeForCenarioA() must run BEFORE RefreshPropNavigationBlocks().");

            string sanitizerCode = StripCStyleComments(ReadRepoFile(SanitizerPath));
            int disableIdx = sanitizerCode.IndexOf("enabled = false", StringComparison.Ordinal);
            int destroyIdx = sanitizerCode.IndexOf("Destroy(", StringComparison.Ordinal);
            int syncIdx = sanitizerCode.IndexOf("Physics.SyncTransforms()", StringComparison.Ordinal);

            Assert.GreaterOrEqual(disableIdx, 0, "Sanitizer must disable old BoxCollider (enabled = false) immediately.");
            Assert.GreaterOrEqual(destroyIdx, 0, "Sanitizer must destroy the replaced BoxCollider.");
            Assert.Less(disableIdx, destroyIdx, "Sanitizer must disable old BoxCollider BEFORE calling Destroy().");
            Assert.GreaterOrEqual(syncIdx, 0, "Sanitizer must call Physics.SyncTransforms() after swapping colliders.");

            StringAssert.DoesNotContain(".vertices", sanitizerCode, "Sanitizer must never access mesh .vertices (isReadable: 0).");
            StringAssert.DoesNotContain(".triangles", sanitizerCode, "Sanitizer must never access mesh .triangles (isReadable: 0).");
        }
    }
}
