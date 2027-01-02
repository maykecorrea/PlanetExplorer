using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Mounts;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode suite for the Dual-Mode ANU Mount system (24-mount AAA Drive catalog):
    /// catalog integrity, unique VFX profiles, disk models and PNG icons, ground/flight asymmetry,
    /// scene allowlist, 7-language localization without broken Unicode icon glyphs,
    /// zero-weight / zero-slot inventory behavior, and source-wiring guards.
    /// </summary>
    public sealed class DualModeMountSystemTests
    {
        private const float BaseOnFootRunSpeedMetersPerSec = 6.5f;

        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

        private static readonly string[] GroundSpecialistIds =
        {
            "mount_anu_zephyr_speeder",
            "mount_anu_khor_lupine",
            "mount_chrono_prism_steed",
            "mount_mycelium_stag",
            "mount_eclipse_strider",
            "mount_spectral_aurora_steed",
            "mount_crystal_rhino",
            "mount_chitin_stalker",
            "mount_obsidian_arachnid",
            "mount_glacial_aegis_bear"
        };

        private static readonly string[] AirSpecialistIds =
        {
            "mount_anu_solaris_skiff",
            "mount_anu_draco_seraph",
            "mount_nebula_pegasus",
            "mount_solar_comet_steed",
            "mount_void_prism_drill",
            "mount_cosmic_macaw",
            "mount_capy_serafim",
            "mount_astral_siren_leviathan",
            "mount_amethyst_wyvern",
            "mount_abyssal_eel_serpent",
            "mount_celestial_quadwing_dragon",
            "mount_crimson_void_drake",
            "mount_seraphic_sixwing_griffin",
            "mount_astral_kraken_glider"
        };

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private static readonly Regex F7HotkeyRx = new Regex(
            @"\b(?:f7Key|F7)\b",
            RegexOptions.Compiled);

        private static readonly Regex F8HotkeyRx = new Regex(
            @"\b(?:f8Key|F8)\b",
            RegexOptions.Compiled);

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

        private static string FindFirstForbiddenGlyph(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                if (IsForbiddenIconCodePoint(cp))
                {
                    return $"U+{cp:X4}";
                }
            }
            return null;
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static List<string> ScanSourceFileForForbiddenStringGlyphs(string fullPath)
        {
            var violations = new List<string>();
            string fileName = Path.GetFileName(fullPath);
            string[] lines = File.ReadAllLines(fullPath);

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                {
                    continue;
                }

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
                        string directHit = FindFirstForbiddenGlyph(body);
                        if (directHit != null)
                        {
                            violations.Add($"{fileName}:{lineIdx + 1} {directHit}");
                        }
                        else if (!isVerbatim)
                        {
                            foreach (Match m in UnicodeEscapeRx.Matches(body))
                            {
                                string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                                int cp = Convert.ToInt32(hex, 16);
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add($"{fileName}:{lineIdx + 1} escape U+{cp:X4}");
                                    break;
                                }
                            }
                        }

                        i = j;
                        continue;
                    }
                    i++;
                }
            }

            return violations;
        }

        [Test]
        public void MountCatalog_HasFourteenUniqueMounts_WithValidModelPathsAndDiskAssets()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            IReadOnlyList<MountDefinition> all = MountCatalog.All;
            Assert.IsNotNull(all);
            Assert.AreEqual(24, all.Count, "MountCatalog must define exactly 24 ANU mounts.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenModelPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenIconPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int hoverVehicleCount = 0;
            int bioCyberCount = 0;

            for (int i = 0; i < all.Count; i++)
            {
                MountDefinition def = all[i];
                Assert.IsNotNull(def);
                Assert.IsNotEmpty(def.Id, $"Mount at index {i} must have a non-empty Id.");
                Assert.IsTrue(seenIds.Add(def.Id), $"Duplicate mount Id detected: {def.Id}");

                if (def.Archetype == MountArchetype.HoverVehicle) hoverVehicleCount++;
                else if (def.Archetype == MountArchetype.BioCyberCreature) bioCyberCount++;

                Assert.IsNotEmpty(def.ModelResourcePath, $"Mount '{def.Id}' missing ModelResourcePath.");
                StringAssert.StartsWith("Models/Mounts/", def.ModelResourcePath,
                    $"Mount '{def.Id}' ModelResourcePath must live under Models/Mounts/.");
                Assert.IsTrue(seenModelPaths.Add(def.ModelResourcePath),
                    $"Duplicate ModelResourcePath detected for '{def.Id}': {def.ModelResourcePath}");

                string modelFbx = Path.Combine(resourcesRoot, def.ModelResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                Assert.IsTrue(File.Exists(modelFbx), $"Model FBX missing for '{def.Id}': {modelFbx}");
                Assert.IsTrue(File.Exists(modelFbx + ".meta"), $"Model FBX meta missing for '{def.Id}': {modelFbx}.meta");

                Assert.IsNotEmpty(def.FallbackModelResourcePath, $"Mount '{def.Id}' missing FallbackModelResourcePath.");
                Assert.Greater(def.FallbackModelScale, 0f, $"Mount '{def.Id}' FallbackModelScale must be positive.");
                string fallbackFbx = Path.Combine(resourcesRoot, def.FallbackModelResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                Assert.IsTrue(File.Exists(fallbackFbx), $"Fallback FBX missing for '{def.Id}': {fallbackFbx}");
                Assert.IsTrue(File.Exists(fallbackFbx + ".meta"), $"Fallback FBX meta missing for '{def.Id}': {fallbackFbx}.meta");

                Assert.IsNotEmpty(def.IconResourcePath, $"Mount '{def.Id}' missing IconResourcePath.");
                Assert.IsTrue(seenIconPaths.Add(def.IconResourcePath),
                    $"Duplicate IconResourcePath detected for '{def.Id}': {def.IconResourcePath}");
                string iconPng = Path.Combine(resourcesRoot, def.IconResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                Assert.IsTrue(File.Exists(iconPng), $"Icon PNG missing for '{def.Id}': {iconPng}");
                Assert.IsTrue(File.Exists(iconPng + ".meta"), $"Icon PNG meta missing for '{def.Id}': {iconPng}.meta");

                Assert.AreSame(def, MountCatalog.Get(def.Id));
            }

            Assert.AreEqual(3, hoverVehicleCount, "Catalog must include 3 HoverVehicle mounts.");
            Assert.AreEqual(21, bioCyberCount, "Catalog must include 21 BioCyberCreature mounts.");
            Assert.IsNotNull(MountCatalog.Get(MountCatalog.DefaultStarterMountId));
            Assert.IsNull(MountCatalog.Get(""));
            Assert.IsNull(MountCatalog.Get("mount_nonexistent_id"));
            Assert.AreEqual(MountCatalog.DefaultStarterMountId, MountCatalog.GetOrDefault(null).Id);
            Assert.AreEqual(MountCatalog.DefaultStarterMountId, MountCatalog.GetOrDefault("mount_nonexistent_id").Id);
        }

        [Test]
        public void MountVfxProfileCatalog_HasFourteenUniqueProfiles_MatchingWingAndSteppingRules()
        {
            IReadOnlyList<MountVfxProfile> profiles = MountVfxProfileCatalog.All;
            Assert.IsNotNull(profiles);
            Assert.AreEqual(24, profiles.Count, "MountVfxProfileCatalog must define exactly 24 VFX profiles.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenStyles = new HashSet<MountVfxStyle>();
            var seenTrailKinds = new HashSet<MountGroundTrailKind>();

            for (int i = 0; i < profiles.Count; i++)
            {
                MountVfxProfile profile = profiles[i];
                Assert.IsNotNull(profile);
                Assert.IsNotEmpty(profile.Id, $"VFX profile at index {i} must have a non-empty Id.");
                Assert.IsTrue(seenIds.Add(profile.Id), $"Duplicate VFX profile Id detected: {profile.Id}");
                Assert.AreNotEqual(MountVfxStyle.None, profile.Style, $"VFX profile '{profile.Id}' must not use MountVfxStyle.None.");
                Assert.IsTrue(seenStyles.Add(profile.Style), $"Duplicate MountVfxStyle detected: {profile.Style}");
                Assert.AreNotEqual(MountGroundTrailKind.None, profile.GroundTrailKind,
                    $"VFX profile '{profile.Id}' must not use MountGroundTrailKind.None.");
                Assert.IsTrue(seenTrailKinds.Add(profile.GroundTrailKind),
                    $"Duplicate MountGroundTrailKind detected: {profile.GroundTrailKind}");
                Assert.IsNotEmpty(profile.SummaryKey, $"VFX profile '{profile.Id}' must have a non-empty SummaryKey.");
            }

            int wingedCount = 0;
            int winglessCount = 0;

            for (int i = 0; i < MountCatalog.All.Count; i++)
            {
                MountDefinition def = MountCatalog.All[i];
                MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
                Assert.IsNotNull(profile, $"Missing VFX profile for mount '{def.Id}'.");
                Assert.AreEqual(def.Id, profile.Id, $"VFX profile lookup mismatch for mount '{def.Id}'.");
                Assert.AreEqual(def.HasWings, profile.HasWings, $"HasWings mismatch between catalog and VFX profile for '{def.Id}'.");
                Assert.AreEqual(def.Archetype == MountArchetype.HoverVehicle, profile.IsHoverVehicle,
                    $"IsHoverVehicle mismatch for '{def.Id}'.");

                if (def.HasWings)
                {
                    wingedCount++;
                    Assert.IsTrue(profile.SpawnWingtipTrails,
                        $"Winged mount '{def.Id}' must have SpawnWingtipTrails == true.");
                }
                else
                {
                    winglessCount++;
                    Assert.IsTrue(profile.SpawnSteppingPlatforms,
                        $"Wingless mount '{def.Id}' must have SpawnSteppingPlatforms == true.");
                }
            }

            Assert.AreEqual(9, wingedCount, "Catalog must have exactly 9 winged mounts.");
            Assert.AreEqual(15, winglessCount, "Catalog must have exactly 15 wingless mounts.");
        }

        [Test]
        public void MountCatalog_EnforcesDualModeSpeedAndAltitudeAsymmetry()
        {
            var coveredIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < GroundSpecialistIds.Length; i++)
            {
                string id = GroundSpecialistIds[i];
                Assert.IsTrue(coveredIds.Add(id), $"Duplicate specialist Id in test list: {id}");
                MountDefinition def = MountCatalog.Get(id);
                Assert.IsNotNull(def, $"Ground specialist '{id}' missing from MountCatalog.");
                Assert.IsFalse(def.IsAirSpecialist, $"'{id}' must be a ground specialist.");
                Assert.Greater(def.GroundSpeedMetersPerSec, def.FlightSpeedMetersPerSec,
                    $"Ground specialist '{id}' must move faster on ground than in flight.");
                Assert.Greater(def.GroundSpeedMetersPerSec, BaseOnFootRunSpeedMetersPerSec,
                    $"Ground specialist '{id}' ground speed must beat base run ({BaseOnFootRunSpeedMetersPerSec} m/s).");
                Assert.Greater(def.FlightSpeedMetersPerSec, BaseOnFootRunSpeedMetersPerSec,
                    $"Ground specialist '{id}' flight speed must beat base run ({BaseOnFootRunSpeedMetersPerSec} m/s).");
                Assert.Greater(def.FlightAltitudeMeters, def.GroundHoverHeightMeters,
                    $"'{id}' flight altitude must exceed ground hover height.");
                Assert.Greater(def.TransitionSeconds, 0f, $"'{id}' transition seconds must be positive.");
                Assert.Greater(def.MaxTiltDegrees, 0f, $"'{id}' max tilt must be positive.");
                Assert.AreEqual(def.GroundSpeedMetersPerSec, MountCatalog.ResolveSpeedMetersPerSec(def, MountTravelMode.GroundHover), 0.001f);
                Assert.AreEqual(def.FlightSpeedMetersPerSec, MountCatalog.ResolveSpeedMetersPerSec(def, MountTravelMode.Flight), 0.001f);
                Assert.AreEqual(def.GroundHoverHeightMeters, MountCatalog.ResolveAltitudeMeters(def, MountTravelMode.GroundHover), 0.001f);
                Assert.AreEqual(def.FlightAltitudeMeters, MountCatalog.ResolveAltitudeMeters(def, MountTravelMode.Flight), 0.001f);
            }

            for (int i = 0; i < AirSpecialistIds.Length; i++)
            {
                string id = AirSpecialistIds[i];
                Assert.IsTrue(coveredIds.Add(id), $"Duplicate specialist Id in test list: {id}");
                MountDefinition def = MountCatalog.Get(id);
                Assert.IsNotNull(def, $"Air specialist '{id}' missing from MountCatalog.");
                Assert.IsTrue(def.IsAirSpecialist, $"'{id}' must be an air specialist.");
                Assert.Greater(def.FlightSpeedMetersPerSec, def.GroundSpeedMetersPerSec,
                    $"Air specialist '{id}' must fly faster than ground hover.");
                Assert.Greater(def.FlightSpeedMetersPerSec, BaseOnFootRunSpeedMetersPerSec,
                    $"Air specialist '{id}' flight speed must beat base run ({BaseOnFootRunSpeedMetersPerSec} m/s).");
                Assert.Greater(def.GroundSpeedMetersPerSec, BaseOnFootRunSpeedMetersPerSec,
                    $"Air specialist '{id}' ground speed must beat base run ({BaseOnFootRunSpeedMetersPerSec} m/s).");
                Assert.Greater(def.FlightAltitudeMeters, def.GroundHoverHeightMeters,
                    $"Air specialist '{id}' flight altitude must exceed ground hover height.");
                Assert.Greater(def.TransitionSeconds, 0f, $"'{id}' transition seconds must be positive.");
                Assert.Greater(def.MaxTiltDegrees, 0f, $"'{id}' max tilt must be positive.");
                Assert.AreEqual(def.GroundSpeedMetersPerSec, MountCatalog.ResolveSpeedMetersPerSec(def, MountTravelMode.GroundHover), 0.001f);
                Assert.AreEqual(def.FlightSpeedMetersPerSec, MountCatalog.ResolveSpeedMetersPerSec(def, MountTravelMode.Flight), 0.001f);
                Assert.AreEqual(def.GroundHoverHeightMeters, MountCatalog.ResolveAltitudeMeters(def, MountTravelMode.GroundHover), 0.001f);
                Assert.AreEqual(def.FlightAltitudeMeters, MountCatalog.ResolveAltitudeMeters(def, MountTravelMode.Flight), 0.001f);
            }

            Assert.AreEqual(MountCatalog.All.Count, coveredIds.Count,
                "GroundSpecialistIds and AirSpecialistIds must cover every mount in MountCatalog.All.");
        }

        [Test]
        public void MountCatalog_SceneAllowlist_MatchesOpenWorldAndInteriorRules()
        {
            string[] allowedScenes =
            {
                "PlanetDiscover",
                "Scene_KharDun_CenarioA",
                "Scene_VaelMora",
                "Scene_FerrumIX",
                "Scene_NoZero",
                "Scene_MiragemDeVidro",
                "Scene_SelvaVyr",
                "Scene_FendaDestrocos",
                "Scene_EclipsePerpetuo",
                "Scene_MarDeNevoa",
                "Scene_CoracaoAnu",
                "Scene_PortoLivreAnu",
                "Scene_ArchonBase",
                "Scene_Secret_SantuarioEter",
                "Scene_Secret_OrbeObsidiana",
                "Scene_Secret_NebulaDraconis",
                "Scene_Secret_ForjaEter",
                "Scene_Secret_TronoEstrelas"
            };

            for (int i = 0; i < allowedScenes.Length; i++)
            {
                Assert.IsTrue(MountCatalog.IsMountAllowedInScene(allowedScenes[i]),
                    $"Expected mounts to be allowed in '{allowedScenes[i]}'.");
            }

            string[] disallowedScenes =
            {
                "Scene_MotherShip_Base",
                "Scene_Hangar_360",
                "Scene_PlanetaryConquest",
                "Scene_KharDun_CenarioB",
                "Scene_KharDun_CenarioC",
                "Scene_AureaNexo",
                "Scene_DreamWorld",
                "",
                "   ",
                null
            };

            for (int i = 0; i < disallowedScenes.Length; i++)
            {
                string scene = disallowedScenes[i];
                Assert.IsFalse(MountCatalog.IsMountAllowedInScene(scene),
                    $"Expected mounts to be disallowed in '{scene ?? "<null>"}'.");
            }
        }

        [Test]
        public void MountLocalization_CoversAllSevenLanguages_WithZeroForbiddenUnicodeGlyphs()
        {
            Assert.GreaterOrEqual(MountLocalization.KeyCount, 138, "MountLocalization must register at least 138 keys for the 24-mount catalog.");
            Assert.AreEqual(MountLocalization.KeyCount, MountLocalization.AllKeys.Count);

            var keySet = new HashSet<string>(MountLocalization.AllKeys, StringComparer.Ordinal);
            var seenNameKeys = new HashSet<string>(StringComparer.Ordinal);
            var seenVfxKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < MountCatalog.All.Count; i++)
            {
                MountDefinition def = MountCatalog.All[i];
                StringAssert.StartsWith("mount.name.", def.NameKey, $"Mount '{def.Id}' NameKey must start with 'mount.name.'.");
                Assert.IsTrue(seenNameKeys.Add(def.NameKey), $"Duplicate NameKey detected: '{def.NameKey}'.");
                Assert.IsTrue(keySet.Contains(def.NameKey), $"Mount NameKey missing in MountLocalization: '{def.NameKey}'.");
                Assert.IsTrue(keySet.Contains(def.RoleKey), $"Mount RoleKey missing in MountLocalization: '{def.RoleKey}'.");

                MountVfxProfile profile = MountVfxProfileCatalog.GetForMount(def.Id);
                Assert.IsNotNull(profile, $"Missing VFX profile for mount '{def.Id}'.");
                StringAssert.StartsWith("mount.vfx.", profile.SummaryKey, $"Mount '{def.Id}' VFX SummaryKey must start with 'mount.vfx.'.");
                Assert.IsTrue(seenVfxKeys.Add(profile.SummaryKey), $"Duplicate VFX SummaryKey detected: '{profile.SummaryKey}'.");
                Assert.IsTrue(keySet.Contains(profile.SummaryKey), $"Mount VFX SummaryKey missing in MountLocalization: '{profile.SummaryKey}'.");
            }

            Assert.AreEqual(24, seenNameKeys.Count, "All 24 mounts must have distinct mount.name.* keys.");
            Assert.AreEqual(24, seenVfxKeys.Count, "All 24 mounts must have distinct mount.vfx.* keys.");

            var issues = new List<string>();
            foreach (string key in MountLocalization.AllKeys)
            {
                for (int i = 0; i < AllLanguages.Length; i++)
                {
                    GameLanguage lang = AllLanguages[i];
                    string value = MountLocalization.Get(lang, key);
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        issues.Add($"{key} [{lang}]: empty");
                        continue;
                    }
                    if (string.Equals(value, key, StringComparison.Ordinal))
                    {
                        issues.Add($"{key} [{lang}]: returned raw key");
                        continue;
                    }
                    string forbidden = FindFirstForbiddenGlyph(value);
                    if (forbidden != null)
                    {
                        issues.Add($"{key} [{lang}]: forbidden glyph {forbidden}");
                    }
                }
            }

            Assert.IsEmpty(issues, "MountLocalization violations:\n" + string.Join("\n", issues));

            Assert.AreEqual("24 m/s", MountLocalization.FormatLang(GameLanguage.EN, "mount.hud.speed_fmt", "{0:0} m/s", "{0:0} m/s", 24f));
            StringAssert.Contains("Zephyr", MountLocalization.FormatLang(GameLanguage.EN, "mount.msg.equipped_fmt", "Equipada: {0}", "Equipped: {0}", "Zephyr"));

            GameLanguage prev = LocalizationCatalog.ActiveLanguage;
            try
            {
                LocalizationCatalog.ActiveLanguage = GameLanguage.BR;
                Assert.IsNotEmpty(MountLocalization.T("mount.hud.mount"));
            }
            finally
            {
                LocalizationCatalog.ActiveLanguage = prev;
            }
        }

        [Test]
        public void InventorySystem_MountsAddZeroWeight_ZeroBagCells_AndDoNotPollutePets()
        {
            var inv = new InventorySystem();
            Assert.IsNotNull(inv.OwnedMountIds, "OwnedMountIds must initialize non-null.");
            Assert.AreEqual(0, inv.OwnedMountIds.Count, "OwnedMountIds must start empty.");
            Assert.IsNotNull(inv.EquippedMountId, "EquippedMountId must initialize non-null.");
            Assert.AreEqual("", inv.EquippedMountId, "EquippedMountId must start empty.");

            inv.SeedStarterItems();
            float weightBefore = inv.CurrentWeight;
            int cellsBefore = inv.UsedGridCells;
            int stacksBefore = inv.Stacks.Count;
            int placementsBefore = inv.GridPlacements.Count;
            int petsBefore = inv.OwnedPetIds.Count;

            var petCatalogSet = new HashSet<string>(ExpandedPetCatalog.AllSixtyNewPetIds, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < MountCatalog.All.Count; i++)
            {
                string mountId = MountCatalog.All[i].Id;
                inv.OwnedMountIds.Add(mountId);
                Assert.IsFalse(petCatalogSet.Contains(mountId), $"Mount '{mountId}' must not appear in ExpandedPetCatalog.");
                Assert.IsNull(ItemCatalog.Get(mountId), $"Mount '{mountId}' must not register as a bag ItemCatalog entry.");
                Assert.IsFalse(InventorySystem.IsPetItem(mountId), $"Mount '{mountId}' must not be classified as a pet item.");
            }
            inv.EquippedMountId = MountCatalog.DefaultStarterMountId;

            Assert.AreEqual(24, inv.OwnedMountIds.Count);
            Assert.AreEqual(MountCatalog.DefaultStarterMountId, inv.EquippedMountId);
            Assert.AreEqual(weightBefore, inv.CurrentWeight, 0.0001f, "Adding mounts must add 0 weight.");
            Assert.AreEqual(cellsBefore, inv.UsedGridCells, "Adding mounts must consume 0 grid bag cells.");
            Assert.AreEqual(stacksBefore, inv.Stacks.Count, "Adding mounts must not add bag stacks.");
            Assert.AreEqual(placementsBefore, inv.GridPlacements.Count, "Adding mounts must not add grid placements.");
            Assert.AreEqual(petsBefore, inv.OwnedPetIds.Count, "Adding mounts must not pollute OwnedPetIds.");
        }

        [Test]
        public void MountRuntimeScripts_WireHotkeys_RealPngIcons_SessionApi_AndAllOpenWorldScenes()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");

            string rigPath = Path.Combine(scriptsRoot, "Presentation", "Mounts", "HeroMountRigController.cs");
            Assert.IsTrue(File.Exists(rigPath), $"HeroMountRigController.cs missing at '{rigPath}'.");
            string rigSrc = File.ReadAllText(rigPath);
            Assert.IsTrue(F7HotkeyRx.IsMatch(rigSrc), "HeroMountRigController.cs must bind/read F7 hotkey.");
            Assert.IsTrue(F8HotkeyRx.IsMatch(rigSrc), "HeroMountRigController.cs must bind/read F8 hotkey.");

            string hudPath = Path.Combine(scriptsRoot, "Presentation", "Mounts", "MountHudOverlay.cs");
            Assert.IsTrue(File.Exists(hudPath), $"MountHudOverlay.cs missing at '{hudPath}'.");
            string hudSrc = File.ReadAllText(hudPath);
            StringAssert.Contains("icon_mount_toggle", hudSrc, "MountHudOverlay.cs must load real PNG icon_mount_toggle.");
            StringAssert.Contains("icon_mount_mode", hudSrc, "MountHudOverlay.cs must load real PNG icon_mount_mode.");
            List<string> hudGlyphViolations = ScanSourceFileForForbiddenStringGlyphs(hudPath);
            Assert.IsEmpty(hudGlyphViolations,
                "MountHudOverlay.cs contains forbidden Unicode icon glyphs:\n" + string.Join("\n", hudGlyphViolations));

            string animPath = Path.Combine(scriptsRoot, "Presentation", "HeroAnimationController.Mount.cs");
            Assert.IsTrue(File.Exists(animPath), $"HeroAnimationController.Mount.cs missing at '{animPath}'.");
            string animSrc = File.ReadAllText(animPath);
            StringAssert.Contains("SetMountedPose", animSrc, "HeroAnimationController.Mount.cs must define SetMountedPose.");

            string sessionPath = Path.Combine(scriptsRoot, "Backend", "GameSession.cs");
            Assert.IsTrue(File.Exists(sessionPath), $"GameSession.cs missing at '{sessionPath}'.");
            string sessionSrc = File.ReadAllText(sessionPath);
            StringAssert.Contains("ToggleMount", sessionSrc, "GameSession.cs must expose ToggleMount.");
            StringAssert.Contains("ToggleMountTravelMode", sessionSrc, "GameSession.cs must expose ToggleMountTravelMode.");
            StringAssert.Contains("ActiveMountSpeedMetersPerSec", sessionSrc, "GameSession.cs must expose ActiveMountSpeedMetersPerSec.");

            string[] wiredControllers =
            {
                "Presentation/KharDunSceneRuntimeController.cs",
                "Presentation/VaelMora/VaelMoraSceneRuntimeController.cs",
                "Presentation/FerrumIX/FerrumIXRuntimeController.cs",
                "Presentation/NoZero/NoZeroRuntimeController.cs",
                "Presentation/MiragemDeVidro/MiragemRuntimeController.cs",
                "Presentation/SelvaVyr/SelvaVyrRuntimeController.cs",
                "Presentation/FendaDestrocos/FendaDestrocosRuntimeController.cs",
                "Presentation/EclipsePerpetuo/EclipsePerpetuoRuntimeController.cs",
                "Presentation/MarDeNevoa/MarDeNevoaRuntimeController.cs",
                "Presentation/CoracaoAnu/CoracaoAnuRuntimeController.cs",
                "Presentation/CoracaoAnu/PortoLivreAnuRuntimeController.cs",
                "Presentation/ArchonBase/ArchonBaseRuntimeController.cs",
                "Presentation/SecretPlanets/SecretPlanetSceneRuntimeController.cs",
                "Presentation/GameBootstrapController.cs"
            };
            Assert.AreEqual(14, wiredControllers.Length, "Expected all 14 open-world/secret mount controllers to be checked.");

            var missingWiring = new List<string>();
            for (int i = 0; i < wiredControllers.Length; i++)
            {
                string rel = wiredControllers[i];
                string full = Path.Combine(scriptsRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full))
                {
                    missingWiring.Add($"{rel} (file missing)");
                    continue;
                }
                string src = File.ReadAllText(full);
                if (!src.Contains("HeroMountRigController.AttachOrGet", StringComparison.Ordinal))
                {
                    missingWiring.Add($"{rel} (missing HeroMountRigController.AttachOrGet)");
                }
            }

            Assert.IsEmpty(missingWiring,
                "Mount rig wiring missing in controller(s):\n" + string.Join("\n", missingWiring));
        }
    }
}
