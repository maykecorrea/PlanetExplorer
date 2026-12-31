using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class ShipThrusterNozzleAndVfxTests
    {
        private static readonly byte[] PngSignature =
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
        };

        private static readonly Regex MetaGuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly (string ShipId, string Callsign, int NozzleCount)[] ExpectedCatalogShips =
        {
            ("ship_sovereign_cosmic", "ANU-00", 4),
            ("ship_falcon_light", "XF-01", 2),
            ("ship_anu_solar_interceptor", "ANU-F1", 3),
            ("ship_anu_astrolabe_frigate", "ANU-S2", 4),
            ("ship_anu_railgun_destroyer", "ANU-R3", 4),
            ("ship_anu_missile_cruiser", "ANU-M3", 7),
            ("ship_anu_ziggurat_battlecruiser", "ANU-Z4", 6),
            ("ship_anu_ark_planetary", "ANU-X5", 8),
            ("ship_archon_void_scythe", "ARC-F1", 2),
            ("ship_archon_lightning_lance", "ARC-T2", 5),
            ("ship_archon_siege_dreadnought", "ARC-D4", 6),
            ("ship_archon_singularity_leviathan", "ARC-L4", 4),
            ("ship_archon_world_eater", "ARC-X5", 9),
            ("mothership_droplet_flight", "DROPLET", 1),
            ("enemy_space_fighter", "EN-FTR", 1),
            ("enemy_space_heavy", "EN-HVY", 1),
            ("enemy_space_sniper", "EN-SNP", 1),
            ("enemy_void_interceptor", "EN-VOID", 2),
            ("enemy_archon_cruiser", "EN-CRU", 4),
            ("enemy_leviathan_dreadnought", "EN-LEV", 5)
        };

        private static readonly (string ShipId, int ExpectedMirrorPairs, string[][] ExplicitPairs)[] SymmetricHulls =
        {
            ("ship_sovereign_cosmic", 1, new[] { new[] { "Port_Wing", "Stbd_Wing" } }),
            ("ship_anu_solar_interceptor", 1, new[] { new[] { "Port_Main", "Stbd_Main" } }),
            ("ship_anu_astrolabe_frigate", 2, new[] { new[] { "Port_Upper", "Stbd_Upper" }, new[] { "Port_Lower", "Stbd_Lower" } }),
            ("ship_anu_railgun_destroyer", 2, new[] { new[] { "Port_Upper", "Stbd_Upper" }, new[] { "Port_Lower", "Stbd_Lower" } }),
            ("ship_anu_missile_cruiser", 3, new[] { new[] { "Port_Upper", "Stbd_Upper" }, new[] { "Port_Lower", "Stbd_Lower" }, new[] { "Port_Outer", "Stbd_Outer" } }),
            ("ship_anu_ziggurat_battlecruiser", 3, new[] { new[] { "Port_Upper", "Stbd_Upper" }, new[] { "Port_Lower", "Stbd_Lower" }, new[] { "Port_Flank", "Stbd_Flank" } }),
            ("ship_anu_ark_planetary", 4, new[] { new[] { "Port_Upper_Inner", "Stbd_Upper_Inner" }, new[] { "Port_Upper_Outer", "Stbd_Upper_Outer" }, new[] { "Port_Lower_Inner", "Stbd_Lower_Inner" }, new[] { "Port_Lower_Outer", "Stbd_Lower_Outer" } }),
            ("ship_archon_void_scythe", 1, new[] { new[] { "Port_Main", "Stbd_Main" } }),
            ("ship_archon_lightning_lance", 2, new[] { new[] { "Port_Mid", "Stbd_Mid" }, new[] { "Port_Lower", "Stbd_Lower" } }),
            ("ship_archon_siege_dreadnought", 2, new[] { new[] { "Port_Mid", "Stbd_Mid" }, new[] { "Port_Lower", "Stbd_Lower" } }),
            ("ship_archon_singularity_leviathan", 1, new[] { new[] { "Port_Mid", "Stbd_Mid" } }),
            ("ship_archon_world_eater", 3, new[] { new[] { "West", "East" }, new[] { "NW", "NE" }, new[] { "SW", "SE" } }),
            ("enemy_void_interceptor", 1, new[] { new[] { "Port_Main", "Stbd_Main" } }),
            ("enemy_archon_cruiser", 2, new[] { new[] { "Port_Upper", "Stbd_Upper" }, new[] { "Port_Lower", "Stbd_Lower" } }),
            ("enemy_leviathan_dreadnought", 2, new[] { new[] { "Port_Upper", "Stbd_Upper" }, new[] { "Port_Lower", "Stbd_Lower" } })
        };

        private static readonly string[] ThrusterShaderRelativePaths =
        {
            "Resources/Shaders/VFX/VFX_HangarJetTurbineIdle.shader",
            "Resources/Shaders/VFX/VFX_SpaceThrusterPlume.shader",
            "Resources/Shaders/VFX/VFX_HangarJetFlameParticle.shader",
            "Resources/Shaders/VFX/VFX_SpaceCosmicParticle.shader"
        };

        private static readonly string[] RequiredNextGenTextures =
        {
            "tex_vfx_noise_pack_a.png",
            "tex_vfx_noise_pack_b.png",
            "tex_vfx_radial_gradients.png"
        };

        private static readonly string[] AuditedThrusterScripts =
        {
            "Scripts/Core/Cosmos/ShipNozzleProfileCatalog.cs",
            "Scripts/Presentation/Vfx/HangarIdleJetTurbineController.cs",
            "Scripts/Presentation/Vfx/MotherShipThrusterVfxController.cs",
            "Scripts/Presentation/HangarLaunchAndThrusterController.cs"
        };

        private static readonly string[] NoiseAuditedRigScripts =
        {
            "Scripts/Presentation/HangarLaunchAndThrusterController.cs",
            "Scripts/Presentation/Vfx/HangarIdleJetTurbineController.cs",
            "Scripts/Presentation/Vfx/MotherShipThrusterVfxController.cs"
        };

        private static string ResolveAssetsRoot()
        {
            string[] seeds =
            {
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory
            };

            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(candidate))
                        return candidate;

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                        return direct;

                    dir = Path.GetDirectoryName(dir);
                }
            }

            Assert.Fail("Could not locate Game/Assets directory.");
            return string.Empty;
        }

        private static string ReadAssetText(string relativePath)
        {
            string fullPath = Path.Combine(ResolveAssetsRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsRgbFiniteNonNegative(ShipRgb c)
        {
            return IsFinite(c.R) && IsFinite(c.G) && IsFinite(c.B)
                && c.R >= 0f && c.G >= 0f && c.B >= 0f;
        }

        private static float MaxChannel(ShipRgb c)
        {
            float m = c.R > c.G ? c.R : c.G;
            return c.B > m ? c.B : m;
        }

        private static bool IsBlueDominant(ShipRgb c) => c.B > c.G && c.G > c.R;

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static string StripComments(string source, bool preserveStrings)
        {
            var sb = new StringBuilder(source.Length);
            bool inLine = false;
            bool inBlock = false;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = 0; i < source.Length; i++)
            {
                char ch = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLine)
                {
                    if (ch == '\n')
                    {
                        inLine = false;
                        sb.Append(ch);
                    }
                    continue;
                }

                if (inBlock)
                {
                    if (ch == '*' && next == '/')
                    {
                        inBlock = false;
                        i++;
                    }
                    else if (ch == '\n')
                    {
                        sb.Append(ch);
                    }
                    continue;
                }

                if (inVerbatim)
                {
                    if (ch == '"' && next == '"')
                    {
                        if (preserveStrings) sb.Append(ch).Append(next);
                        i++;
                        continue;
                    }
                    if (ch == '"')
                    {
                        inVerbatim = false;
                        if (preserveStrings) sb.Append(ch);
                        continue;
                    }
                    if (preserveStrings) sb.Append(ch);
                    else if (ch == '\n') sb.Append('\n');
                    continue;
                }

                if (inString)
                {
                    if (ch == '\\' && i + 1 < source.Length)
                    {
                        if (preserveStrings) sb.Append(ch).Append(next);
                        i++;
                        continue;
                    }
                    if (ch == '"')
                    {
                        inString = false;
                        if (preserveStrings) sb.Append(ch);
                        continue;
                    }
                    if (preserveStrings) sb.Append(ch);
                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\' && i + 1 < source.Length)
                    {
                        if (preserveStrings) sb.Append(ch).Append(next);
                        i++;
                        continue;
                    }
                    if (ch == '\'')
                    {
                        inChar = false;
                        if (preserveStrings) sb.Append(ch);
                        continue;
                    }
                    if (preserveStrings) sb.Append(ch);
                    continue;
                }

                if (ch == '/' && next == '/')
                {
                    inLine = true;
                    i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    inBlock = true;
                    i++;
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inVerbatim = true;
                    if (preserveStrings) sb.Append("@\"");
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    if (preserveStrings) sb.Append(ch);
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    if (preserveStrings) sb.Append(ch);
                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        private static int CountOccurrences(string haystack, string needle)
        {
            int count = 0;
            int idx = 0;
            while ((idx = haystack.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
            {
                count++;
                idx += needle.Length;
            }
            return count;
        }

        private static int FindMatchingBraceEnd(string text, int openIndex)
        {
            int depth = 0;
            for (int i = openIndex; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }

        [Test]
        public void All20ShipProfiles_ExistWithValidMeasuredNozzlesAndFiniteValues()
        {
            var all = ShipNozzleProfileCatalog.All;
            Assert.IsNotNull(all, "ShipNozzleProfileCatalog.All must not be null.");
            Assert.AreEqual(20, all.Count, "Catalog must contain exactly 20 ship profiles.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < all.Count; i++)
            {
                ShipPropulsionProfile profile = all[i];
                Assert.IsNotNull(profile, $"Profile at index {i} is null.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(profile.ShipId), $"Profile[{i}] missing ShipId.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(profile.Callsign), $"Profile[{i}] ({profile.ShipId}) missing Callsign.");
                Assert.IsTrue(seenIds.Add(profile.ShipId), $"Duplicate ShipId in catalog: {profile.ShipId}");
                Assert.IsTrue(profile.IsMeasuredInBlender, $"Profile {profile.ShipId} must be marked IsMeasuredInBlender = true.");
                Assert.IsNotNull(profile.Palette, $"Profile {profile.ShipId} missing Palette.");
                Assert.AreEqual(profile.Style, profile.Palette.Style, $"Profile {profile.ShipId} palette style mismatch.");
                Assert.IsNotNull(profile.Nozzles, $"Profile {profile.ShipId} missing Nozzles list.");
                Assert.Greater(profile.Nozzles.Count, 0, $"Profile {profile.ShipId} must define at least one nozzle.");

                var nozzleNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int n = 0; n < profile.Nozzles.Count; n++)
                {
                    ShipNozzleSpec nozzle = profile.Nozzles[n];
                    string ctx = $"{profile.ShipId}[{n}:{nozzle.Name}]";
                    Assert.IsFalse(string.IsNullOrWhiteSpace(nozzle.Name), $"{ctx} missing nozzle name.");
                    Assert.IsTrue(nozzleNames.Add(nozzle.Name), $"{ctx} duplicate nozzle name.");

                    CosmicVec3 pos = nozzle.NormalizedLipPos;
                    Assert.IsTrue(IsFinite(pos.X) && IsFinite(pos.Y) && IsFinite(pos.Z), $"{ctx} non-finite NormalizedLipPos.");
                    Assert.IsTrue(pos.X >= -1.02f && pos.X <= 1.02f, $"{ctx} X out of [-1.02, 1.02]: {pos.X}");
                    Assert.IsTrue(pos.Y >= -1.02f && pos.Y <= 1.02f, $"{ctx} Y out of [-1.02, 1.02]: {pos.Y}");
                    Assert.IsTrue(pos.Z >= -1.02f && pos.Z <= 1.02f, $"{ctx} Z out of [-1.02, 1.02]: {pos.Z}");
                    Assert.Less(pos.Z, 0f, $"{ctx} nozzle must sit on rear (-Z) side, got Z={pos.Z}");

                    Assert.IsTrue(IsFinite(nozzle.InnerLipRadiusFrac)
                        && nozzle.InnerLipRadiusFrac >= 0.015f
                        && nozzle.InnerLipRadiusFrac <= 0.16f,
                        $"{ctx} InnerLipRadiusFrac out of [0.015, 0.16]: {nozzle.InnerLipRadiusFrac}");

                    Assert.IsTrue(IsFinite(nozzle.InnerRecessFrac)
                        && nozzle.InnerRecessFrac > 0.0f
                        && nozzle.InnerRecessFrac <= 0.08f,
                        $"{ctx} InnerRecessFrac out of (0.0, 0.08]: {nozzle.InnerRecessFrac}");

                    Assert.IsTrue(IsFinite(nozzle.PlumeLengthScale)
                        && nozzle.PlumeLengthScale >= 0.5f
                        && nozzle.PlumeLengthScale <= 2.0f,
                        $"{ctx} PlumeLengthScale out of [0.5, 2.0]: {nozzle.PlumeLengthScale}");

                    CosmicVec3 dir = nozzle.LocalExhaustDir;
                    Assert.IsTrue(IsFinite(dir.X) && IsFinite(dir.Y) && IsFinite(dir.Z), $"{ctx} non-finite LocalExhaustDir.");
                    float len = (float)Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y + dir.Z * dir.Z);
                    Assert.Less(Math.Abs(len - 1.0f), 0.01f, $"{ctx} LocalExhaustDir not normalized (len={len}).");
                    Assert.Less(dir.Z, -0.8f, $"{ctx} LocalExhaustDir must point rear (Z < -0.8), got Z={dir.Z}.");
                }
            }

            foreach (var expected in ExpectedCatalogShips)
            {
                Assert.IsTrue(seenIds.Contains(expected.ShipId), $"Required ship ID missing from All: {expected.ShipId}");
                Assert.IsTrue(ShipNozzleProfileCatalog.TryGet(expected.ShipId, out ShipPropulsionProfile got),
                    $"TryGet failed for required ship ID: {expected.ShipId}");
                Assert.AreEqual(expected.ShipId, got.ShipId, $"Canonical ShipId mismatch for {expected.ShipId}.");
                Assert.AreEqual(expected.Callsign, got.Callsign, $"Callsign mismatch for {expected.ShipId}.");
            }
        }

        [Test]
        public void PlayableShipNozzleCounts_MatchBlenderAudit()
        {
            foreach (var expected in ExpectedCatalogShips)
            {
                ShipPropulsionProfile profile = ShipNozzleProfileCatalog.Get(expected.ShipId);
                Assert.IsNotNull(profile, $"Missing profile for {expected.ShipId} ({expected.Callsign}).");
                Assert.AreEqual(expected.NozzleCount, profile.Nozzles.Count,
                    $"Nozzle count mismatch for {expected.Callsign} ({expected.ShipId}).");

                var resolved = ShipNozzleProfileCatalog.ResolveNozzles(expected.ShipId);
                Assert.IsNotNull(resolved, $"ResolveNozzles returned null for {expected.ShipId}.");
                Assert.AreEqual(expected.NozzleCount, resolved.Count,
                    $"ResolveNozzles count mismatch for {expected.Callsign} ({expected.ShipId}).");
            }
        }

        [Test]
        public void SymmetricShips_HaveBalancedPortStarboardPairs()
        {
            const float tol = 0.005f;

            foreach (var hull in SymmetricHulls)
            {
                ShipPropulsionProfile profile = ShipNozzleProfileCatalog.Get(hull.ShipId);
                Assert.IsNotNull(profile, $"Missing symmetric hull profile: {hull.ShipId}");

                var byName = new Dictionary<string, ShipNozzleSpec>(StringComparer.OrdinalIgnoreCase);
                var leftNozzles = new List<ShipNozzleSpec>();
                var rightNozzles = new List<ShipNozzleSpec>();

                for (int i = 0; i < profile.Nozzles.Count; i++)
                {
                    ShipNozzleSpec spec = profile.Nozzles[i];
                    byName[spec.Name] = spec;
                    if (spec.NormalizedLipPos.X < -0.01f) leftNozzles.Add(spec);
                    else if (spec.NormalizedLipPos.X > 0.01f) rightNozzles.Add(spec);
                }

                Assert.AreEqual(hull.ExpectedMirrorPairs, leftNozzles.Count,
                    $"{hull.ShipId} unexpected port/left off-center nozzle count.");
                Assert.AreEqual(hull.ExpectedMirrorPairs, rightNozzles.Count,
                    $"{hull.ShipId} unexpected stbd/right off-center nozzle count.");

                for (int p = 0; p < hull.ExplicitPairs.Length; p++)
                {
                    string leftName = hull.ExplicitPairs[p][0];
                    string rightName = hull.ExplicitPairs[p][1];
                    Assert.IsTrue(byName.TryGetValue(leftName, out ShipNozzleSpec left),
                        $"{hull.ShipId} missing left mirror nozzle '{leftName}'.");
                    Assert.IsTrue(byName.TryGetValue(rightName, out ShipNozzleSpec right),
                        $"{hull.ShipId} missing right mirror nozzle '{rightName}'.");

                    string pairCtx = $"{hull.ShipId} ({leftName} <-> {rightName})";
                    Assert.Less(left.NormalizedLipPos.X, 0f, $"{pairCtx} left nozzle X must be negative.");
                    Assert.Greater(right.NormalizedLipPos.X, 0f, $"{pairCtx} right nozzle X must be positive.");
                    Assert.Less(Math.Abs(left.NormalizedLipPos.X + right.NormalizedLipPos.X), tol,
                        $"{pairCtx} X mirror error: {left.NormalizedLipPos.X} vs {right.NormalizedLipPos.X}");
                    Assert.Less(Math.Abs(left.NormalizedLipPos.Y - right.NormalizedLipPos.Y), tol,
                        $"{pairCtx} Y mirror error: {left.NormalizedLipPos.Y} vs {right.NormalizedLipPos.Y}");
                    Assert.Less(Math.Abs(left.NormalizedLipPos.Z - right.NormalizedLipPos.Z), tol,
                        $"{pairCtx} Z mirror error: {left.NormalizedLipPos.Z} vs {right.NormalizedLipPos.Z}");
                    Assert.Less(Math.Abs(left.InnerLipRadiusFrac - right.InnerLipRadiusFrac), tol,
                        $"{pairCtx} radius mirror error: {left.InnerLipRadiusFrac} vs {right.InnerLipRadiusFrac}");
                    Assert.AreEqual(left.IsSecondaryVernier, right.IsSecondaryVernier,
                        $"{pairCtx} IsSecondaryVernier flag mismatch.");
                }
            }
        }

        [Test]
        public void AllShipAliases_ResolveToValidProfiles()
        {
            var aliasMap = new (string Alias, string ExpectedCanonicalId)[]
            {
                ("ANU-00", "ship_sovereign_cosmic"),
                ("XF-01", "ship_falcon_light"),
                ("ANU-F1", "ship_anu_solar_interceptor"),
                ("ANU-S2", "ship_anu_astrolabe_frigate"),
                ("ANU-R3", "ship_anu_railgun_destroyer"),
                ("ANU-M3", "ship_anu_missile_cruiser"),
                ("ANU-Z4", "ship_anu_ziggurat_battlecruiser"),
                ("ANU-X5", "ship_anu_ark_planetary"),
                ("ARC-F1", "ship_archon_void_scythe"),
                ("ARC-T2", "ship_archon_lightning_lance"),
                ("ARC-D4", "ship_archon_siege_dreadnought"),
                ("ARC-L4", "ship_archon_singularity_leviathan"),
                ("ARC-X5", "ship_archon_world_eater"),
                ("DROPLET", "mothership_droplet_flight"),
                ("EN-FTR", "enemy_space_fighter"),
                ("EN-HVY", "enemy_space_heavy"),
                ("EN-SNP", "enemy_space_sniper"),
                ("EN-VOID", "enemy_void_interceptor"),
                ("EN-CRU", "enemy_archon_cruiser"),
                ("EN-LEV", "enemy_leviathan_dreadnought"),
                ("ship_cosmic_base", "ship_sovereign_cosmic"),
                ("hangar_starfighter_light", "ship_falcon_light"),
                ("ship_interceptor_t1", "ship_anu_solar_interceptor"),
                ("ship_interceptor_upg", "ship_anu_solar_interceptor"),
                ("ship_bomber_t1", "ship_anu_missile_cruiser"),
                ("ship_bomber_upg", "ship_anu_missile_cruiser"),
                ("ship_artillery_t1", "ship_anu_railgun_destroyer"),
                ("ship_artillery_upg", "ship_anu_railgun_destroyer"),
                ("ship_vyper_t1", "ship_anu_solar_interceptor"),
                ("ship_titan_mk2", "ship_anu_missile_cruiser"),
                ("enemy_ship_01", "enemy_void_interceptor"),
                ("enemy_ship_02", "enemy_archon_cruiser"),
                ("enemy_ship_03", "enemy_leviathan_dreadnought"),
                ("orbital_boss", "enemy_leviathan_dreadnought"),
                ("e_orbital_boss", "enemy_leviathan_dreadnought"),
                ("enemy_dreadnought", "enemy_leviathan_dreadnought"),
                ("p_flagship_mothership", "mothership_droplet_flight"),
                ("Models/Ships/Armada/ship_anu_ark_planetary.fbx", "ship_anu_ark_planetary"),
                ("Models/Ships/ship_cosmic_base.fbx", "ship_sovereign_cosmic"),
                ("Models/Hangar/hangar_starfighter_light.fbx", "ship_falcon_light"),
                ("Models/Ships/enemy_void_interceptor.fbx", "enemy_void_interceptor"),
                ("enemy_ship_01.fbx", "enemy_void_interceptor"),
                ("  anu-r3  ", "ship_anu_railgun_destroyer")
            };

            foreach (var entry in aliasMap)
            {
                string normalized = ShipNozzleProfileCatalog.NormalizeShipKey(entry.Alias);
                Assert.AreEqual(entry.ExpectedCanonicalId, normalized,
                    $"NormalizeShipKey('{entry.Alias}') returned '{normalized}'.");

                Assert.IsTrue(ShipNozzleProfileCatalog.TryGet(entry.Alias, out ShipPropulsionProfile profile),
                    $"TryGet('{entry.Alias}') returned false.");
                Assert.IsNotNull(profile, $"TryGet('{entry.Alias}') returned null profile.");
                Assert.AreEqual(entry.ExpectedCanonicalId, profile.ShipId,
                    $"TryGet('{entry.Alias}') resolved to wrong profile '{profile.ShipId}'.");
                Assert.AreEqual(profile.Style, ShipNozzleProfileCatalog.ResolveStyle(entry.Alias),
                    $"ResolveStyle('{entry.Alias}') mismatch.");
                Assert.AreEqual(profile.Nozzles.Count, ShipNozzleProfileCatalog.ResolveNozzles(entry.Alias).Count,
                    $"ResolveNozzles('{entry.Alias}') count mismatch.");
            }

            Assert.IsFalse(ShipNozzleProfileCatalog.TryGet("nonexistent_ship_profile_xyz", out _),
                "Unknown ship key should not match TryGet.");
            Assert.IsNotNull(ShipNozzleProfileCatalog.ResolveNozzles(null), "ResolveNozzles(null) must return a safe fallback.");
            Assert.IsNotNull(ShipNozzleProfileCatalog.ResolvePalette(null), "ResolvePalette(null) must return a safe fallback.");
        }

        [Test]
        public void IonCryoPalettes_AreStrictlyBlueDominantAndAcesSafe()
        {
            var seenStyles = new HashSet<ShipPropulsionStyle>();
            int ionCount = 0;

            foreach (ShipPropulsionProfile profile in ShipNozzleProfileCatalog.All)
            {
                seenStyles.Add(profile.Style);
                ShipPropulsionPalette p = profile.Palette;
                Assert.IsNotNull(p, $"{profile.ShipId} palette is null.");

                Assert.IsTrue(IsRgbFiniteNonNegative(p.CoreHdr) && MaxChannel(p.CoreHdr) > 0f,
                    $"{profile.ShipId} CoreHdr must be finite and positive.");
                Assert.IsTrue(IsRgbFiniteNonNegative(p.OuterHdr) && MaxChannel(p.OuterHdr) > 0f,
                    $"{profile.ShipId} OuterHdr must be finite and positive.");
                Assert.IsTrue(IsRgbFiniteNonNegative(p.WakeHdr) && MaxChannel(p.WakeHdr) > 0f,
                    $"{profile.ShipId} WakeHdr must be finite and positive.");
                Assert.IsTrue(IsRgbFiniteNonNegative(p.MachHdr) && MaxChannel(p.MachHdr) > 0f,
                    $"{profile.ShipId} MachHdr must be finite and positive.");
                Assert.IsTrue(IsRgbFiniteNonNegative(p.LightColor) && MaxChannel(p.LightColor) > 0f,
                    $"{profile.ShipId} LightColor must be finite and positive.");
                Assert.IsTrue(IsRgbFiniteNonNegative(p.SmokeMid), $"{profile.ShipId} SmokeMid must be finite non-negative.");
                Assert.IsTrue(IsRgbFiniteNonNegative(p.SmokeTip), $"{profile.ShipId} SmokeTip must be finite non-negative.");

                Assert.IsFalse(p.CoreHdr.R > 3.2f && p.CoreHdr.G > 3.2f && p.CoreHdr.B > 3.2f,
                    $"{profile.ShipId} CoreHdr blows out uniformly white (> 3.2 on all channels).");
                Assert.LessOrEqual(MaxChannel(p.OuterHdr), 3.2f,
                    $"{profile.ShipId} OuterHdr exceeds safe ACES shell cap (3.2).");
                Assert.IsTrue(IsFinite(p.FireRate) && p.FireRate > 0f, $"{profile.ShipId} FireRate must be finite > 0.");
                Assert.IsTrue(IsFinite(p.SparkRate) && p.SparkRate > 0f, $"{profile.ShipId} SparkRate must be finite > 0.");
                Assert.IsTrue(IsFinite(p.SmokeRate) && p.SmokeRate > 0f, $"{profile.ShipId} SmokeRate must be finite > 0.");
                Assert.IsTrue(IsFinite(p.SmokeAlpha) && p.SmokeAlpha > 0f && p.SmokeAlpha <= 0.5f,
                    $"{profile.ShipId} SmokeAlpha out of (0, 0.5]: {p.SmokeAlpha}");

                ShipPropulsionPalette dim = ShipNozzleProfileCatalog.ResolvePalette(profile.ShipId, hologramDim: true);
                Assert.IsNotNull(dim, $"{profile.ShipId} hologramDim palette is null.");
                Assert.IsTrue(IsRgbFiniteNonNegative(dim.CoreHdr) && MaxChannel(dim.CoreHdr) > 0f,
                    $"{profile.ShipId} hologramDim CoreHdr invalid.");
                Assert.LessOrEqual(MaxChannel(dim.CoreHdr), MaxChannel(p.CoreHdr) + 0.001f,
                    $"{profile.ShipId} hologramDim should not exceed normal HDR intensity.");

                if (profile.Style == ShipPropulsionStyle.IonCryoJet)
                {
                    ionCount++;
                    Assert.IsTrue(IsBlueDominant(p.CoreHdr), $"{profile.ShipId} IonCryo CoreHdr must satisfy B > G > R.");
                    Assert.IsTrue(IsBlueDominant(p.OuterHdr), $"{profile.ShipId} IonCryo OuterHdr must satisfy B > G > R.");
                    Assert.IsTrue(IsBlueDominant(p.WakeHdr), $"{profile.ShipId} IonCryo WakeHdr must satisfy B > G > R.");
                    Assert.IsTrue(IsBlueDominant(p.MachHdr), $"{profile.ShipId} IonCryo MachHdr must satisfy B > G > R.");
                    Assert.IsTrue(IsBlueDominant(p.LightColor), $"{profile.ShipId} IonCryo LightColor must satisfy B > G > R.");
                    Assert.LessOrEqual(p.CoreHdr.R, 0.45f,
                        $"{profile.ShipId} IonCryo CoreHdr.R must be <= 0.45 to prevent whiteout, got {p.CoreHdr.R}.");
                    Assert.IsTrue(p.SmokeAlpha > 0f && p.SmokeAlpha <= 0.16f,
                        $"{profile.ShipId} IonCryo SmokeAlpha must be in (0, 0.16], got {p.SmokeAlpha}.");

                    Assert.IsTrue(IsBlueDominant(dim.CoreHdr), $"{profile.ShipId} hologramDim IonCryo CoreHdr must satisfy B > G > R.");
                    Assert.LessOrEqual(dim.CoreHdr.R, 0.45f,
                        $"{profile.ShipId} hologramDim IonCryo CoreHdr.R must be <= 0.45, got {dim.CoreHdr.R}.");
                    Assert.IsTrue(IsFinite(dim.SmokeAlpha) && dim.SmokeAlpha >= 0f && dim.SmokeAlpha <= 0.16f,
                        $"{profile.ShipId} hologramDim IonCryo SmokeAlpha must be in [0, 0.16], got {dim.SmokeAlpha}.");
                }
            }

            Assert.GreaterOrEqual(ionCount, 6, "Expected at least 6 IonCryoJet ship profiles.");
            foreach (ShipPropulsionStyle style in Enum.GetValues(typeof(ShipPropulsionStyle)))
            {
                Assert.IsTrue(seenStyles.Contains(style), $"Propulsion style {style} has no ship profile in catalog.");
            }
        }

        [Test]
        public void AllThrusterShaders_AreUrpCompliantHaveDepthFadeAndAcesSoftClip()
        {
            foreach (string relPath in ThrusterShaderRelativePaths)
            {
                string raw = ReadAssetText(relPath);
                string stripped = StripComments(raw, preserveStrings: true);
                string codeNoStrings = StripComments(raw, preserveStrings: false);

                StringAssert.Contains("Core.hlsl", stripped, $"{relPath} must include URP Core.hlsl.");
                StringAssert.Contains("CBUFFER_START(UnityPerMaterial)", stripped,
                    $"{relPath} must declare CBUFFER_START(UnityPerMaterial) for SRP Batcher.");
                StringAssert.Contains("CBUFFER_END", stripped, $"{relPath} missing CBUFFER_END.");
                StringAssert.DoesNotContain("UnityCG.cginc", stripped,
                    $"{relPath} must not include legacy UnityCG.cginc.");

                StringAssert.Contains("DeclareDepthTexture.hlsl", stripped,
                    $"{relPath} must include DeclareDepthTexture.hlsl for soft depth fade.");
                StringAssert.Contains("SampleSceneDepth", stripped,
                    $"{relPath} must call SampleSceneDepth for soft intersection fade.");

                int depth = 0;
                for (int i = 0; i < codeNoStrings.Length; i++)
                {
                    char c = codeNoStrings[i];
                    if (c == '{') depth++;
                    else if (c == '}')
                    {
                        depth--;
                        Assert.GreaterOrEqual(depth, 0, $"{relPath} has unmatched closing brace at stripped char {i}.");
                    }
                }
                Assert.AreEqual(0, depth, $"{relPath} has unbalanced curly braces (final depth={depth}).");

                int propKeyword = stripped.IndexOf("Properties", StringComparison.Ordinal);
                Assert.GreaterOrEqual(propKeyword, 0, $"{relPath} missing Properties block.");
                int propOpen = stripped.IndexOf('{', propKeyword);
                Assert.Greater(propOpen, propKeyword, $"{relPath} Properties block missing opening brace.");
                int propClose = FindMatchingBraceEnd(stripped, propOpen);
                Assert.Greater(propClose, propOpen, $"{relPath} Properties block missing closing brace.");
                string propertiesBody = stripped.Substring(propOpen, propClose - propOpen + 1);
                string shaderBody = stripped.Substring(propClose + 1);

                string[] clipProps = { "_ToneMapRollOff", "_SoftCap", "_SoftClipStrength" };
                bool foundClipProp = false;
                for (int k = 0; k < clipProps.Length; k++)
                {
                    string prop = clipProps[k];
                    if (propertiesBody.Contains(prop) && CountOccurrences(shaderBody, prop) >= 2)
                    {
                        foundClipProp = true;
                        break;
                    }
                }
                Assert.IsTrue(foundClipProp,
                    $"{relPath} must declare and use an ACES soft-clip property (_ToneMapRollOff, _SoftCap, or _SoftClipStrength).");
            }
        }

        [Test]
        public void ReferencedNextGenVfxTextures_ExistOnDiskWithMetas()
        {
            string texDir = Path.Combine(ResolveAssetsRoot(), "Resources", "Textures", "VFX", "NextGen");
            Assert.IsTrue(Directory.Exists(texDir), $"Missing NextGen VFX texture directory: {texDir}");

            foreach (string fileName in RequiredNextGenTextures)
            {
                string pngPath = Path.Combine(texDir, fileName);
                Assert.IsTrue(File.Exists(pngPath), $"Missing NextGen VFX texture: {pngPath}");

                byte[] bytes = File.ReadAllBytes(pngPath);
                Assert.Greater(bytes.Length, 1024, $"NextGen VFX texture is unexpectedly tiny: {pngPath} ({bytes.Length} bytes).");
                for (int i = 0; i < PngSignature.Length; i++)
                {
                    Assert.AreEqual(PngSignature[i], bytes[i], $"Invalid PNG signature byte {i} in {pngPath}.");
                }

                string metaPath = pngPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Missing .meta file for NextGen VFX texture: {metaPath}");
                string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
                Match m = MetaGuidRegex.Match(metaText);
                Assert.IsTrue(m.Success, $"Missing valid 32-hex guid in {metaPath}.");
            }
        }

        [Test]
        public void ThrusterScripts_ContainZeroForbiddenUnicodeOrPrimitivePlaceholders()
        {
            foreach (string relPath in AuditedThrusterScripts)
            {
                string raw = ReadAssetText(relPath);
                string codeOnly = StripComments(raw, preserveStrings: false);
                StringAssert.DoesNotContain("CreatePrimitive", codeOnly,
                    $"{relPath} must not spawn primitive placeholders.");

                string[] lines = raw.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                var violations = new List<string>();
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;

                    int i = 0;
                    int len = line.Length;
                    while (i < len)
                    {
                        if (i + 1 < len && line[i] == '/' && line[i + 1] == '/') break;
                        if (line[i] == '\'')
                        {
                            i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                            continue;
                        }
                        if (line[i] == '"')
                        {
                            bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                                || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                            int j = i + 1;
                            while (j < len)
                            {
                                if (isVerbatim)
                                {
                                    if (j + 1 < len && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                    if (line[j] == '"') { j++; break; }
                                }
                                else
                                {
                                    if (line[j] == '\\') { j += 2; continue; }
                                    if (line[j] == '"') { j++; break; }
                                }
                                j++;
                            }

                            string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : string.Empty;
                            for (int k = 0; k < body.Length; k++)
                            {
                                int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                    ? char.ConvertToUtf32(body, k++)
                                    : body[k];
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add($"{Path.GetFileName(relPath)}:{lineIdx + 1} U+{cp:X4}");
                                    break;
                                }
                            }
                            i = j;
                            continue;
                        }
                        i++;
                    }
                }

                Assert.IsEmpty(violations,
                    $"{relPath} contains forbidden emoji/tofu Unicode glyphs: {string.Join(", ", violations)}");
            }
        }

        [Test]
        public void NoLegacyBadNoiseTextureInThrusterRigs()
        {
            foreach (string relPath in NoiseAuditedRigScripts)
            {
                string raw = ReadAssetText(relPath);
                string stripped = StripComments(raw, preserveStrings: true);

                StringAssert.DoesNotContain("vfx_03b_fluid_wisps", stripped,
                    $"{relPath} must not bind non-seamless legacy noise texture vfx_03b_fluid_wisps.");
                StringAssert.Contains("tex_vfx_noise_pack_a", stripped,
                    $"{relPath} must reference seamless NextGen noise pack tex_vfx_noise_pack_a.");
            }
        }
    }
}
