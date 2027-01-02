using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite (compatible with both run_core_editmode.py and Unity EditMode)
    /// guarding all 3 completion blocks:
    /// 1) Conquest 18 3D models (12 units + 6 Archon Generals) + SquadEntityView general model loader.
    /// 2) Conquest 53 dedicated SFX + amb_glacial_loop.ogg + SquadRtsAudioRouter / SquadBattleController hooks.
    /// 3) Mounts 3D (24 emissive PNGs + 24 .mat _EMISSION + 24 rigged Legacy .fbx.meta clips + 16 SFX
    ///    + MountAudioCatalog / HeroMountRigController / HeroAnimationController.Mount / AudioImportPostprocessor).
    /// 4) 11 Frontier Planets (FrontierPlanetSurfaceCatalog, 7-lang localization, Resources FBX resolution,
    ///    zero overlap with SecretPlanetSceneCatalog, StarGalaxySystem.Planets.Count == 11 preserved,
    ///    and SpaceFlight / GameBootstrap / FrontierPlanetSurfaceRuntimeController wiring).
    /// Zero UnityEngine references and pure ASCII (zero emojis or forbidden Unicode glyphs).
    /// </summary>
    public sealed class ConquestMountsFrontierCompletionTests
    {
        private const int ExpectedMountCount = 24;
        private const int ExpectedConquestModelCount = 18;
        private const int ExpectedConquestSfxCount = 53;
        private const int ExpectedMountSfxCount = 16;
        private const int ExpectedFrontierPlanetCount = 11;
        private const int ExpectedBaseGalaxyPlanetCount = 11;
        private const int ExpectedSecretPlanetCount = 6;
        private const long MinConquestModelBytes = 500L * 1024L;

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

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly byte[] OggSignature = { (byte)'O', (byte)'g', (byte)'g', (byte)'S' };

        private static readonly Regex MetaGuidRx = new Regex(
            @"(?m)^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private static readonly Regex PlaceholderRx = new Regex(
            @"\{(\d+)(?:[,:][^{}]+)?\}",
            RegexOptions.Compiled);

        private static readonly Regex ConquestSfxLiteralRx = new Regex(
            @"""(Audio/SFX/conquest/cq_[a-z0-9_]+)""",
            RegexOptions.Compiled);

        private static readonly string[] ConquestUnitModelPaths =
        {
            "Models/SquadBattle/Units/anu_det_probe.fbx",
            "Models/SquadBattle/Units/anu_inf_stealth.fbx",
            "Models/ArchonBase/Units/arc_inf_acolyte.fbx",
            "Models/ArchonBase/Units/arc_inf_marksman.fbx",
            "Models/ArchonBase/Units/arc_inf_stalker.fbx",
            "Models/ArchonBase/Units/arc_inf_warlock.fbx",
            "Models/ArchonBase/Units/arc_inf_bombardier.fbx",
            "Models/ArchonBase/Units/arc_inf_templar.fbx",
            "Models/ArchonBase/Units/archon_aa_orbital_flak.fbx",
            "Models/ArchonBase/Units/archon_cosmic_wraith_fighter.fbx",
            "Models/ArchonBase/Units/archon_cosmic_harpoon_corvette.fbx",
            "Models/ArchonBase/Units/archon_air_siphon_frigate.fbx"
        };

        private static readonly string[] ArchonGeneralIds =
        {
            "gen_archon_vorath",
            "gen_archon_nyxara",
            "gen_archon_kralox",
            "gen_archon_zephyra",
            "gen_archon_morthael",
            "gen_archon_malakor_avatar"
        };

        private static readonly string[] ConquestMonoCombatSfxIds =
        {
            "cq_death_general",
            "cq_death_infantry_01",
            "cq_death_mech_01",
            "cq_explosion_air",
            "cq_explosion_building",
            "cq_hit_heavy_01",
            "cq_hit_light_01",
            "cq_hit_shield",
            "cq_orbital_impact",
            "cq_shield_break",
            "cq_wpn_air_plasma",
            "cq_wpn_cannon_01",
            "cq_wpn_cannon_02",
            "cq_wpn_laser_01",
            "cq_wpn_laser_02",
            "cq_wpn_melee_swing",
            "cq_wpn_rifle_01",
            "cq_wpn_rifle_02",
            "cq_wpn_turret_aa"
        };

        private static readonly string[] ConquestStereoUiAlertSfxIds =
        {
            "cq_alert_hazard",
            "cq_alert_hero_fell",
            "cq_alert_low_hp",
            "cq_alert_under_attack",
            "cq_alert_wave_horn",
            "cq_build_placed",
            "cq_general_ability",
            "cq_general_spawn",
            "cq_hero_level_up",
            "cq_hero_revived",
            "cq_orbital_telegraph",
            "cq_order_ability",
            "cq_order_attack",
            "cq_order_build",
            "cq_order_gather",
            "cq_order_hold",
            "cq_order_move",
            "cq_order_patrol",
            "cq_order_rally",
            "cq_order_repair",
            "cq_order_stop",
            "cq_outcome_defeat",
            "cq_outcome_draw",
            "cq_outcome_victory",
            "cq_relay_captured_ally",
            "cq_relay_captured_enemy",
            "cq_relay_neutralized",
            "cq_research_complete",
            "cq_resource_deposit",
            "cq_structure_upgraded",
            "cq_ui_build_cancel",
            "cq_ui_ping",
            "cq_ui_select_building",
            "cq_ui_select_unit"
        };

        private static readonly string[] MountSfxIds =
        {
            "mount_air_wingbeat",
            "mount_blocked",
            "mount_chime_arcane",
            "mount_dash_boost",
            "mount_dismiss",
            "mount_equip",
            "mount_ground_step",
            "mount_hover_mystic",
            "mount_howl_solar_lupine",
            "mount_hum_hovertech",
            "mount_mode_to_air",
            "mount_mode_to_ground",
            "mount_roar_avian",
            "mount_roar_drake",
            "mount_step_mechanical",
            "mount_summon"
        };

        private static readonly string[] RequiredSecretPlanetIds =
        {
            "planet_secret_aether",
            "cosmos_planet_14",
            "cosmos_planet_17",
            "cosmos_planet_18",
            "cosmos_planet_19",
            "cosmos_planet_25"
        };

        private static readonly string[] RequiredFrontierUiKeys =
        {
            "hud.biome_label",
            "hud.danger_label",
            "hud.min_level_label",
            "hud.hazard_label",
            "hud.surveyed",
            "hud.unsurveyed",
            "hud.guardian_alive",
            "hud.guardian_defeated",
            "hud.orbit_shortcut",
            "hud.controls_hint",
            "prompt.altar",
            "prompt.altar_done",
            "prompt.conquest_gate",
            "prompt.return_orbit",
            "altar.modal_title",
            "altar.reward_claimed",
            "altar.already_surveyed",
            "altar.close_btn",
            "boss.engaged",
            "boss.defeated_toast",
            "boss.hp_label",
            "boss.telegraph_warning",
            "conquest.unavailable",
            "conquest.launching",
            "orbit.returning",
            "hazard.None",
            "hazard.MagmaPulse",
            "hazard.IonicTide",
            "hazard.SporeStorm",
            "hazard.AetherFissure",
            "hazard.CryoStorm",
            "faction.TerranUnion",
            "faction.AquaGuild",
            "faction.PyroForge",
            "faction.CrystalConclave",
            "faction.NomadFreefolk"
        };

        private static readonly string[] RequiredMountClipNames = { "Idle", "Run", "Fly" };

        private static readonly string[] RequiredControllerAudioHooks =
        {
            "PlayWeaponFireAt",
            "PlayResourceDeposit",
            "PlayWaveSpawned",
            "PlayRelayNeutralized",
            "PlayOrbitalTelegraph",
            "PlayGeneralSpawn"
        };

        // Exact parity with NoBrokenUnicodeIconsInUiTests.IsForbiddenIconCodePoint.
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

        private static string ResolveGameAssetsRoot()
        {
            string[] startDirs =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < startDirs.Length; s++)
            {
                string dir = startDirs[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets directory from cwd or base directory.");
            return string.Empty;
        }

        private static string ResolveResourcePath(string resourcesRoot, string relativeForwardSlashes)
        {
            return Path.Combine(resourcesRoot, relativeForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetText(string assetsRoot, string relativeForwardSlashes)
        {
            string fullPath = Path.Combine(assetsRoot, relativeForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Expected asset file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string ExtractValidLowercaseGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), "Meta file missing: " + metaPath);
            string text = File.ReadAllText(metaPath, Encoding.UTF8);
            Match m = MetaGuidRx.Match(text);
            Assert.IsTrue(m.Success, "Meta file missing valid 32-hex lowercase guid: " + metaPath);
            return m.Groups[1].Value;
        }

        private static void AssertMagicBytes(string filePath, byte[] expectedSignature, string label)
        {
            Assert.IsTrue(File.Exists(filePath), label + " missing: " + filePath);
            long length = new FileInfo(filePath).Length;
            Assert.GreaterOrEqual(length, (long)expectedSignature.Length, label + " truncated: " + filePath);

            var header = new byte[expectedSignature.Length];
            using (FileStream fs = File.OpenRead(filePath))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(header.Length, read, label + " failed to read header: " + filePath);
            }

            for (int i = 0; i < expectedSignature.Length; i++)
            {
                Assert.AreEqual(expectedSignature[i], header[i],
                    label + " invalid header magic byte at index " + i + " for " + filePath);
            }
        }

        private static string StripCSharpComments(string source)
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
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }

                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }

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
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                sb.Append("\"\"");
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                sb.Append(source[i]);
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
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
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            sb.Append(source[i]);
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }

                        sb.Append(source[i]);
                        if (source[i] == '\'') { i++; break; }
                        i++;
                    }

                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        private static void AssertNoForbiddenUnicodeInText(string text, string context)
        {
            Assert.IsNotNull(text, context + ": text must not be null.");
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    context + ": forbidden Unicode icon codepoint U+" + cp.ToString("X4"));
            }
        }

        private static void AssertNoForbiddenUnicodeInCSharpStringLiterals(string source, string fileLabel)
        {
            string[] lines = source.Split('\n');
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
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$')
                                || (line[i - 2] == '$' && line[i - 1] == '@')));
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
                                if (line[j] == '\\' && j + 1 < len) { j += 2; continue; }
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
                                violations.Add(fileLabel + ":" + (lineIdx + 1) + " U+" + cp.ToString("X4"));
                                break;
                            }
                        }

                        MatchCollection escapes = UnicodeEscapeRx.Matches(body);
                        for (int e = 0; e < escapes.Count; e++)
                        {
                            string hex = escapes[e].Groups[1].Success
                                ? escapes[e].Groups[1].Value
                                : escapes[e].Groups[2].Value;
                            int escCp = Convert.ToInt32(hex, 16);
                            if (IsForbiddenIconCodePoint(escCp))
                            {
                                violations.Add(fileLabel + ":" + (lineIdx + 1) + " escaped U+" + escCp.ToString("X4"));
                            }
                        }

                        i = j;
                        continue;
                    }

                    i++;
                }
            }

            Assert.IsEmpty(violations,
                fileLabel + " contains forbidden Unicode icon glyphs: " + string.Join(", ", violations));
        }

        private static string ExtractClipSection(string fbxMeta, string mountId)
        {
            int clipIdx = fbxMeta.IndexOf("clipAnimations:", StringComparison.Ordinal);
            Assert.GreaterOrEqual(clipIdx, 0, "FBX meta missing clipAnimations section: " + mountId);
            int endIdx = fbxMeta.IndexOf("isReadable:", clipIdx, StringComparison.Ordinal);
            if (endIdx < 0)
            {
                endIdx = fbxMeta.Length;
            }

            return fbxMeta.Substring(clipIdx, endIdx - clipIdx);
        }

        // =====================================================================
        // 1) Conquest 18 3D Models (12 Units + 6 Archon Generals)
        // =====================================================================

        [Test]
        public void ConquestModels_AllEighteenFbxAndMetasExist_ValidUniqueGuids_AndNoAxisBake()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            var expectedModels = new List<string>(ConquestUnitModelPaths);
            for (int i = 0; i < ArchonGeneralIds.Length; i++)
            {
                string generalId = ArchonGeneralIds[i];
                expectedModels.Add("Models/ArchonBase/Generals/" + generalId + ".fbx");

                SquadArchonGeneralDef genDef = SquadConquestCatalog.GetArchonGeneral(generalId);
                Assert.IsNotNull(genDef, "SquadConquestCatalog missing Archon General: " + generalId);
                Assert.AreEqual("Models/ArchonBase/Generals/" + generalId, genDef.ModelPath,
                    "Unexpected ModelPath for Archon General: " + generalId);
            }

            Assert.AreEqual(ExpectedConquestModelCount, expectedModels.Count,
                "Expected 12 conquest unit models + 6 Archon General models = 18.");

            string generalsFolderMeta = ResolveResourcePath(resourcesRoot, "Models/ArchonBase/Generals.meta");
            ExtractValidLowercaseGuid(generalsFolderMeta);

            for (int i = 0; i < expectedModels.Count; i++)
            {
                string rel = expectedModels[i];
                string fbxPath = ResolveResourcePath(resourcesRoot, rel);
                Assert.IsTrue(File.Exists(fbxPath), "Conquest FBX missing: " + fbxPath);

                long sizeBytes = new FileInfo(fbxPath).Length;
                Assert.Greater(sizeBytes, MinConquestModelBytes,
                    "Conquest FBX unexpectedly small (<= 500 KB): " + rel + " (" + sizeBytes + " bytes)");

                string metaPath = fbxPath + ".meta";
                ExtractValidLowercaseGuid(metaPath);
                string meta = File.ReadAllText(metaPath, Encoding.UTF8);

                Assert.IsTrue(Regex.IsMatch(meta, @"(?m)^ModelImporter:\s*$"),
                    "Conquest FBX meta missing ModelImporter header: " + rel);
                Assert.IsTrue(Regex.IsMatch(meta, @"(?m)^\s*bakeAxisConversion:\s*0\s*$"),
                    "Conquest FBX meta must have bakeAxisConversion: 0 for " + rel);
            }

            var guidOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            var dupes = new List<string>();
            string[] foldersToScan =
            {
                ResolveResourcePath(resourcesRoot, "Models/ArchonBase"),
                ResolveResourcePath(resourcesRoot, "Models/SquadBattle")
            };

            for (int f = 0; f < foldersToScan.Length; f++)
            {
                Assert.IsTrue(Directory.Exists(foldersToScan[f]), "Expected folder missing: " + foldersToScan[f]);
                string[] metas = Directory.GetFiles(foldersToScan[f], "*.meta", SearchOption.AllDirectories);
                for (int m = 0; m < metas.Length; m++)
                {
                    string guid = ExtractValidLowercaseGuid(metas[m]);
                    if (guidOwners.TryGetValue(guid, out string existing))
                    {
                        dupes.Add(guid + " (" + existing + " <-> " + metas[m] + ")");
                    }
                    else
                    {
                        guidOwners[guid] = metas[m];
                    }
                }
            }

            Assert.IsEmpty(dupes,
                "Duplicate GUIDs found across Models/ArchonBase and Models/SquadBattle: " + string.Join("; ", dupes));
        }

        [Test]
        public void SquadEntityView_ChecksArchonGeneralModelPath_WithFallbackChain()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string code = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/SquadBattle/SquadEntityView.cs"));

            StringAssert.Contains("SquadConquestCatalog.GetArchonGeneral(", code,
                "SquadEntityView must resolve SquadArchonGeneralDef for hero entities.");
            StringAssert.Contains("genDef.ModelPath", code,
                "SquadEntityView must try loading genDef.ModelPath first.");
            StringAssert.Contains("def.ModelPath", code,
                "SquadEntityView must fall back to def.ModelPath.");
            StringAssert.Contains("def.FallbackModelPath", code,
                "SquadEntityView must fall back to def.FallbackModelPath.");
            StringAssert.Contains("genDef.FallbackModelPath", code,
                "SquadEntityView must fall back to genDef.FallbackModelPath.");

            int genLoadIdx = code.IndexOf("Resources.Load<GameObject>(genDef.ModelPath)", StringComparison.Ordinal);
            int defLoadIdx = code.IndexOf("Resources.Load<GameObject>(def.ModelPath)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(genLoadIdx, 0, "SquadEntityView must Resources.Load<GameObject>(genDef.ModelPath).");
            Assert.GreaterOrEqual(defLoadIdx, 0, "SquadEntityView must Resources.Load<GameObject>(def.ModelPath).");
            Assert.Less(genLoadIdx, defLoadIdx,
                "SquadEntityView must attempt genDef.ModelPath before falling back to def.ModelPath.");
        }

        // =====================================================================
        // 2) Conquest 53 Dedicated SFX + amb_glacial_loop.ogg
        // =====================================================================

        [Test]
        public void ConquestSfx_AllFiftyThreeClipsAndGlacialAmbience_AreValidOggWithExpectedChannelsAndUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            Assert.AreEqual(ExpectedConquestSfxCount, ConquestMonoCombatSfxIds.Length + ConquestStereoUiAlertSfxIds.Length,
                "Conquest SFX manifest must sum to 19 mono + 34 stereo = 53 clips.");

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicateGuids = new List<string>();

            void TrackGuid(string metaPath)
            {
                string guid = ExtractValidLowercaseGuid(metaPath);
                if (seenGuids.TryGetValue(guid, out string existing))
                {
                    duplicateGuids.Add(guid + " (" + existing + " <-> " + metaPath + ")");
                }
                else
                {
                    seenGuids[guid] = metaPath;
                }
            }

            string conquestDir = ResolveResourcePath(resourcesRoot, "Audio/SFX/conquest");
            Assert.IsTrue(Directory.Exists(conquestDir), "Conquest SFX folder missing: " + conquestDir);
            TrackGuid(ResolveResourcePath(resourcesRoot, "Audio/SFX/conquest.meta"));

            string[] actualOggs = Directory.GetFiles(conquestDir, "cq_*.ogg", SearchOption.TopDirectoryOnly);
            Assert.AreEqual(ExpectedConquestSfxCount, actualOggs.Length,
                "Audio/SFX/conquest must contain exactly 53 cq_*.ogg clips.");

            void ValidateConquestClip(string clipId, int expectedForceToMono)
            {
                string oggPath = Path.Combine(conquestDir, clipId + ".ogg");
                AssertMagicBytes(oggPath, OggSignature, "Conquest SFX " + clipId);

                string metaPath = oggPath + ".meta";
                TrackGuid(metaPath);
                string meta = File.ReadAllText(metaPath, Encoding.UTF8);

                Assert.IsTrue(Regex.IsMatch(meta, @"(?m)^AudioImporter:\s*$"),
                    "Conquest SFX meta missing AudioImporter: " + clipId);
                Assert.IsTrue(Regex.IsMatch(meta, @"(?m)^\s*forceToMono:\s*" + expectedForceToMono + @"\s*$"),
                    "Conquest SFX " + clipId + " must have forceToMono: " + expectedForceToMono);
            }

            for (int i = 0; i < ConquestMonoCombatSfxIds.Length; i++)
            {
                ValidateConquestClip(ConquestMonoCombatSfxIds[i], 1);
            }

            for (int i = 0; i < ConquestStereoUiAlertSfxIds.Length; i++)
            {
                ValidateConquestClip(ConquestStereoUiAlertSfxIds[i], 0);
            }

            // amb_glacial_loop.ogg (stereo Streaming ambience)
            string glacialPath = ResolveResourcePath(resourcesRoot, "Audio/SFX/ambience/amb_glacial_loop.ogg");
            AssertMagicBytes(glacialPath, OggSignature, "amb_glacial_loop");
            string glacialMetaPath = glacialPath + ".meta";
            TrackGuid(glacialMetaPath);
            string glacialMeta = File.ReadAllText(glacialMetaPath, Encoding.UTF8);
            Assert.IsTrue(Regex.IsMatch(glacialMeta, @"(?m)^AudioImporter:\s*$"),
                "amb_glacial_loop meta missing AudioImporter.");
            Assert.IsTrue(Regex.IsMatch(glacialMeta, @"(?m)^\s*forceToMono:\s*0\s*$"),
                "amb_glacial_loop must be stereo (forceToMono: 0).");
            Assert.IsTrue(Regex.IsMatch(glacialMeta, @"(?m)^\s*loadType:\s*2\s*$"),
                "amb_glacial_loop must use Streaming loadType: 2.");

            // Also ensure zero GUID overlap with Mount SFX directory
            string mountSfxDir = ResolveResourcePath(resourcesRoot, "Audio/SFX/Mounts");
            Assert.IsTrue(Directory.Exists(mountSfxDir), "Mount SFX folder missing: " + mountSfxDir);
            TrackGuid(ResolveResourcePath(resourcesRoot, "Audio/SFX/Mounts.meta"));
            string[] mountMetas = Directory.GetFiles(mountSfxDir, "*.meta", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < mountMetas.Length; i++)
            {
                TrackGuid(mountMetas[i]);
            }

            Assert.IsEmpty(duplicateGuids,
                "Duplicate audio GUIDs detected across conquest / ambience / Mounts SFX: " + string.Join("; ", duplicateGuids));
        }

        [Test]
        public void SquadRtsAudioRouterAndController_ReferenceAllFiftyThreeConquestClips_AndSilentEventHooks()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            string routerCode = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/SquadBattle/SquadRtsAudioRouter.cs"));

            var expectedClipIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ConquestMonoCombatSfxIds.Length; i++) expectedClipIds.Add(ConquestMonoCombatSfxIds[i]);
            for (int i = 0; i < ConquestStereoUiAlertSfxIds.Length; i++) expectedClipIds.Add(ConquestStereoUiAlertSfxIds[i]);

            var referencedClipIds = new HashSet<string>(StringComparer.Ordinal);
            MatchCollection matches = ConquestSfxLiteralRx.Matches(routerCode);
            for (int i = 0; i < matches.Count; i++)
            {
                string rel = matches[i].Groups[1].Value;
                string fullOgg = ResolveResourcePath(resourcesRoot, rel + ".ogg");
                Assert.IsTrue(File.Exists(fullOgg), "SquadRtsAudioRouter references missing clip on disk: " + rel);

                string clipId = rel.Substring(rel.LastIndexOf('/') + 1);
                referencedClipIds.Add(clipId);
            }

            var missingFromRouter = new List<string>();
            foreach (string id in expectedClipIds)
            {
                if (!referencedClipIds.Contains(id))
                {
                    missingFromRouter.Add(id);
                }
            }

            Assert.IsEmpty(missingFromRouter,
                "Conquest SFX clips unused in SquadRtsAudioRouter.cs: " + string.Join(", ", missingFromRouter));
            Assert.AreEqual(ExpectedConquestSfxCount, referencedClipIds.Count,
                "SquadRtsAudioRouter must reference all 53 distinct cq_* clips.");
            StringAssert.Contains("Audio/SFX/ambience/amb_glacial_loop", routerCode,
                "SquadRtsAudioRouter must keep amb_glacial_loop path intact.");

            string controllerCode = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/SquadBattle/SquadBattleController.cs"));

            for (int i = 0; i < RequiredControllerAudioHooks.Length; i++)
            {
                string hook = RequiredControllerAudioHooks[i];
                Assert.IsTrue(Regex.IsMatch(controllerCode, @"\b" + Regex.Escape(hook) + @"\s*\("),
                    "SquadBattleController.cs missing expected audio hook call: " + hook);
            }
        }

        // =====================================================================
        // 3) Mounts 3D (Emissive + Legacy Rigs/Clips + 16 SFX + Wiring)
        // =====================================================================

        [Test]
        public void Mounts_AllFourteenHaveEmissiveTextures_MaterialEmission_AndLegacyAnimatedFbxMetas()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            IReadOnlyList<MountDefinition> mounts = MountCatalog.All;
            Assert.IsNotNull(mounts);
            Assert.AreEqual(ExpectedMountCount, mounts.Count, "MountCatalog must define exactly 24 mounts.");

            var seenEmissiveGuids = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < mounts.Count; i++)
            {
                string mountId = mounts[i].Id;

                // _emissive.png + .meta
                string emissivePath = ResolveResourcePath(resourcesRoot, "Textures/Mounts/" + mountId + "_emissive.png");
                AssertMagicBytes(emissivePath, PngSignature, "Mount emissive PNG " + mountId);
                string emissiveGuid = ExtractValidLowercaseGuid(emissivePath + ".meta");
                Assert.IsTrue(seenEmissiveGuids.Add(emissiveGuid),
                    "Duplicate emissive texture GUID for mount " + mountId + ": " + emissiveGuid);

                // Mat_<id>.mat with _EMISSION keyword and _EmissionMap bound to _emissive.png GUID
                string matPath = ResolveResourcePath(resourcesRoot, "Materials/Mounts/Mat_" + mountId + ".mat");
                Assert.IsTrue(File.Exists(matPath), "Mount material missing: " + matPath);
                string matText = File.ReadAllText(matPath, Encoding.UTF8);

                Assert.IsTrue(Regex.IsMatch(matText, @"(?m)^\s*-\s*_EMISSION\s*$"),
                    "Mount material must enable _EMISSION keyword for " + mountId);
                Assert.IsTrue(
                    Regex.IsMatch(
                        matText,
                        @"(?s)-\s*_EmissionMap:\s*m_Texture:\s*\{fileID:\s*2800000,\s*guid:\s*" + Regex.Escape(emissiveGuid) + @"\b"),
                    "Mount material _EmissionMap must point to " + mountId + "_emissive.png GUID.");

                // Models/Mounts/<id>.fbx.meta: Legacy rig + importAnimation + bakeAxisConversion: 0 + externalObjects + Idle/Run/Fly
                string fbxPath = ResolveResourcePath(resourcesRoot, mounts[i].ModelResourcePath + ".fbx");
                Assert.IsTrue(File.Exists(fbxPath), "Mount FBX missing: " + fbxPath);
                string fbxMetaPath = fbxPath + ".meta";
                ExtractValidLowercaseGuid(fbxMetaPath);
                string fbxMeta = File.ReadAllText(fbxMetaPath, Encoding.UTF8);
                string matGuid = ExtractValidLowercaseGuid(matPath + ".meta");

                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"(?m)^ModelImporter:\s*$"),
                    "Mount FBX meta missing ModelImporter: " + mountId);
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"(?m)^\s*animationType:\s*1\s*$"),
                    "Mount FBX meta must use Legacy animationType: 1 for " + mountId);
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"(?m)^\s*importAnimation:\s*1\s*$"),
                    "Mount FBX meta must enable importAnimation: 1 for " + mountId);
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"(?m)^\s*bakeAxisConversion:\s*0\s*$"),
                    "Mount FBX meta must disable bakeAxisConversion (0) for " + mountId);
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"(?m)^\s*externalObjects:\s*$"),
                    "Mount FBX meta must contain externalObjects block for " + mountId);
                StringAssert.Contains(matGuid, fbxMeta,
                    "Mount FBX meta externalObjects must remap Mat_" + mountId + " GUID.");

                string clipSection = ExtractClipSection(fbxMeta, mountId);
                for (int c = 0; c < RequiredMountClipNames.Length; c++)
                {
                    string clipName = RequiredMountClipNames[c];
                    Assert.IsTrue(Regex.IsMatch(clipSection, @"(?m)^\s*name:\s*" + clipName + @"\s*$"),
                        "Mount FBX meta clipAnimations missing clip '" + clipName + "' for " + mountId);
                }
            }
        }

        [Test]
        public void MountSfx_AllSixteenStereoOggs_AndWiringAndPlayablesAndPostprocessor()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            string mountSfxDir = ResolveResourcePath(resourcesRoot, "Audio/SFX/Mounts");
            Assert.IsTrue(Directory.Exists(mountSfxDir), "Mount SFX folder missing: " + mountSfxDir);
            ExtractValidLowercaseGuid(ResolveResourcePath(resourcesRoot, "Audio/SFX/Mounts.meta"));

            string[] actualOggs = Directory.GetFiles(mountSfxDir, "mount_*.ogg", SearchOption.TopDirectoryOnly);
            Assert.AreEqual(ExpectedMountSfxCount, actualOggs.Length,
                "Audio/SFX/Mounts must contain exactly 16 mount_*.ogg clips.");

            string mountAudioCatalogCode = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/Mounts/MountAudioCatalog.cs"));

            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < MountSfxIds.Length; i++)
            {
                string clipId = MountSfxIds[i];
                string oggPath = Path.Combine(mountSfxDir, clipId + ".ogg");
                AssertMagicBytes(oggPath, OggSignature, "Mount SFX " + clipId);

                string metaPath = oggPath + ".meta";
                string guid = ExtractValidLowercaseGuid(metaPath);
                Assert.IsTrue(seenGuids.Add(guid), "Duplicate Mount SFX GUID for " + clipId + ": " + guid);

                string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                Assert.IsTrue(Regex.IsMatch(meta, @"(?m)^AudioImporter:\s*$"),
                    "Mount SFX meta missing AudioImporter: " + clipId);
                Assert.IsTrue(Regex.IsMatch(meta, @"(?m)^\s*forceToMono:\s*0\s*$"),
                    "Mount SFX must be stereo (forceToMono: 0): " + clipId);

                StringAssert.Contains("Audio/SFX/Mounts/" + clipId, mountAudioCatalogCode,
                    "MountAudioCatalog.cs must reference clip " + clipId);
            }

            IReadOnlyList<MountDefinition> mounts = MountCatalog.All;
            for (int i = 0; i < mounts.Count; i++)
            {
                StringAssert.Contains("\"" + mounts[i].Id + "\"", mountAudioCatalogCode,
                    "MountAudioCatalog.cs missing mount profile for " + mounts[i].Id);
            }

            string heroMountRigCode = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/Mounts/HeroMountRigController.cs"));
            Assert.IsFalse(heroMountRigCode.Contains("mystic_general"),
                "HeroMountRigController.cs must not reference mystic_general audio anymore.");
            Assert.IsFalse(Regex.IsMatch(heroMountRigCode, @"\bgen_[a-zA-Z0-9_]+\b"),
                "HeroMountRigController.cs must not contain any legacy gen_* audio references.");
            StringAssert.Contains("MountAudioCatalog", heroMountRigCode,
                "HeroMountRigController.cs must use MountAudioCatalog.");

            string mountAnimCode = ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/HeroAnimationController.Mount.cs");
            Assert.IsTrue(Regex.IsMatch(mountAnimCode, @"(?m)^\s*using\s+UnityEngine\.Playables\s*;\s*$"),
                "HeroAnimationController.Mount.cs must import UnityEngine.Playables.");

            string postprocessorCode = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Editor/AudioImportPostprocessor.cs"));
            StringAssert.Contains("Resources/Audio/SFX/Mounts/", postprocessorCode,
                "AudioImportPostprocessor.cs must handle Resources/Audio/SFX/Mounts/.");
            StringAssert.Contains("Resources/Audio/SFX/conquest/", postprocessorCode,
                "AudioImportPostprocessor.cs must handle Resources/Audio/SFX/conquest/.");
            StringAssert.Contains("isMountSfx", postprocessorCode,
                "AudioImportPostprocessor.cs must keep Mount SFX stereo.");

            int cqIdx = postprocessorCode.IndexOf("Resources/Audio/SFX/conquest/", StringComparison.Ordinal);
            Assert.GreaterOrEqual(cqIdx, 0);
            int cqEnd = postprocessorCode.IndexOf("return;", cqIdx, StringComparison.Ordinal);
            Assert.Greater(cqEnd, cqIdx, "AudioImportPostprocessor conquest branch must return after applying settings.");
            string cqBranch = postprocessorCode.Substring(cqIdx, cqEnd - cqIdx);
            Assert.IsFalse(Regex.IsMatch(cqBranch, @"forceToMono\s*="),
                "AudioImportPostprocessor conquest branch must preserve per-clip forceToMono instead of overwriting it.");
        }

        // =====================================================================
        // 4) 11 Frontier Planets (Catalog, 7 Languages, FBX Refs, Runtime Wiring)
        // =====================================================================

        [Test]
        public void FrontierPlanets_CatalogCoversVulcanPlusTenExtra_ZeroSecretOverlap_BaseGalaxyStaysEleven()
        {
            var galaxy = new StarGalaxySystem();
            Assert.AreEqual(ExpectedBaseGalaxyPlanetCount, galaxy.Planets.Count,
                "StarGalaxySystem.Planets.Count must remain untouched at 11.");

            IReadOnlyList<FrontierPlanetSurfaceSpec> allSpecs = FrontierPlanetSurfaceCatalog.AllSpecs;
            Assert.IsNotNull(allSpecs);
            Assert.AreEqual(ExpectedFrontierPlanetCount, FrontierPlanetSurfaceCatalog.FrontierPlanetCount);
            Assert.AreEqual(ExpectedFrontierPlanetCount, allSpecs.Count,
                "FrontierPlanetSurfaceCatalog must contain exactly 11 frontier planets.");

            var actualIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allSpecs.Count; i++)
            {
                FrontierPlanetSurfaceSpec spec = allSpecs[i];
                Assert.IsNotNull(spec, "Frontier spec at index " + i + " must not be null.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.PlanetId),
                    "Frontier spec at index " + i + " must have a PlanetId.");
                Assert.IsTrue(actualIds.Add(spec.PlanetId),
                    "Duplicate FrontierPlanetSurfaceCatalog PlanetId: " + spec.PlanetId);
                Assert.IsTrue(FrontierPlanetSurfaceCatalog.IsFrontierSurfacePlanet(spec.PlanetId),
                    "IsFrontierSurfacePlanet returned false for catalog entry: " + spec.PlanetId);
            }

            var expectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                FrontierPlanetSurfaceCatalog.VulcanPlanetId
            };
            for (int i = 0; i < StarGalaxySystem.ExtraCosmosConquestPlanetIds.Length; i++)
            {
                expectedIds.Add(StarGalaxySystem.ExtraCosmosConquestPlanetIds[i]);
            }

            Assert.AreEqual(ExpectedFrontierPlanetCount, expectedIds.Count,
                "planet_vulcan + ExtraCosmosConquestPlanetIds must total 11 distinct IDs.");
            Assert.IsTrue(expectedIds.SetEquals(actualIds),
                "FrontierPlanetSurfaceCatalog IDs must match planet_vulcan + StarGalaxySystem.ExtraCosmosConquestPlanetIds exactly.");

            IReadOnlyList<SecretPlanetSceneSpec> secretSpecs = SecretPlanetSceneCatalog.GetAll();
            Assert.AreEqual(ExpectedSecretPlanetCount, secretSpecs.Count,
                "SecretPlanetSceneCatalog must define all 6 dedicated secret planets.");

            var secretIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < secretSpecs.Count; i++)
            {
                secretIds.Add(secretSpecs[i].PlanetId);
            }

            for (int i = 0; i < RequiredSecretPlanetIds.Length; i++)
            {
                Assert.IsTrue(secretIds.Contains(RequiredSecretPlanetIds[i]),
                    "SecretPlanetSceneCatalog missing expected secret planet: " + RequiredSecretPlanetIds[i]);
            }

            foreach (string secretId in secretIds)
            {
                Assert.IsFalse(actualIds.Contains(secretId),
                    "FrontierPlanetSurfaceCatalog must not overlap secret planet: " + secretId);
            }
        }

        [Test]
        public void FrontierPlanets_AllModelPathsResolveToExistingFbx_OnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            IReadOnlyList<FrontierPlanetSurfaceSpec> allSpecs = FrontierPlanetSurfaceCatalog.AllSpecs;
            Assert.AreEqual(ExpectedFrontierPlanetCount, allSpecs.Count);

            for (int i = 0; i < allSpecs.Count; i++)
            {
                FrontierPlanetSurfaceSpec spec = allSpecs[i];

                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.OrbitalPropModelPath),
                    spec.PlanetId + ": OrbitalPropModelPath must not be empty.");
                string orbitalFbx = ResolveResourcePath(resourcesRoot, spec.OrbitalPropModelPath + ".fbx");
                Assert.IsTrue(File.Exists(orbitalFbx),
                    spec.PlanetId + ": OrbitalPropModelPath FBX missing: " + orbitalFbx);

                Assert.IsNotNull(spec.SurfacePropPaths, spec.PlanetId + ": SurfacePropPaths must not be null.");
                Assert.Greater(spec.SurfacePropPaths.Length, 0, spec.PlanetId + ": SurfacePropPaths must not be empty.");
                for (int p = 0; p < spec.SurfacePropPaths.Length; p++)
                {
                    string propRel = spec.SurfacePropPaths[p];
                    Assert.IsFalse(string.IsNullOrWhiteSpace(propRel),
                        spec.PlanetId + ": SurfacePropPaths[" + p + "] must not be empty.");
                    string propFbx = ResolveResourcePath(resourcesRoot, propRel + ".fbx");
                    Assert.IsTrue(File.Exists(propFbx),
                        spec.PlanetId + ": SurfacePropPaths[" + p + "] FBX missing: " + propFbx);
                }

                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.BossModelFallbackPath),
                    spec.PlanetId + ": BossModelFallbackPath must not be empty.");
                string bossFbx = ResolveResourcePath(resourcesRoot, spec.BossModelFallbackPath + ".fbx");
                Assert.IsTrue(File.Exists(bossFbx),
                    spec.PlanetId + ": BossModelFallbackPath FBX missing: " + bossFbx);

                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.PrimaryGeneralId),
                    spec.PlanetId + ": PrimaryGeneralId must not be empty.");
                Assert.IsTrue(
                    File.Exists(ResolveResourcePath(resourcesRoot, "Models/ArchonBase/Generals/" + spec.PrimaryGeneralId + ".fbx")),
                    spec.PlanetId + ": PrimaryGeneralId FBX missing: " + spec.PrimaryGeneralId);

                if (!string.IsNullOrEmpty(spec.SecondaryGeneralId))
                {
                    Assert.IsTrue(
                        File.Exists(ResolveResourcePath(resourcesRoot, "Models/ArchonBase/Generals/" + spec.SecondaryGeneralId + ".fbx")),
                        spec.PlanetId + ": SecondaryGeneralId FBX missing: " + spec.SecondaryGeneralId);
                }
            }
        }

        [Test]
        public void FrontierPlanets_AllSevenLanguages_ReturnNonEmptyCleanText_ForEverySpecBiomeAndUiKey()
        {
            IReadOnlyList<FrontierPlanetSurfaceSpec> allSpecs = FrontierPlanetSurfaceCatalog.AllSpecs;
            Assert.AreEqual(ExpectedFrontierPlanetCount, allSpecs.Count);

            for (int l = 0; l < AllLanguages.Length; l++)
            {
                GameLanguage lang = AllLanguages[l];

                for (int i = 0; i < allSpecs.Count; i++)
                {
                    FrontierPlanetSurfaceSpec spec = allSpecs[i];
                    string ctx = spec.PlanetId + "/" + lang;

                    string title = spec.GetLocalizedTitle(lang);
                    string lore = spec.GetLocalizedLore(lang);
                    string prompt = spec.GetLocalizedPrompt(lang);
                    string altarTitle = spec.GetLocalizedAltarTitle(lang);
                    string greeting = spec.GetLocalizedGreeting(lang);
                    string bossTitle = spec.GetLocalizedBossTitle(lang);

                    Assert.IsFalse(string.IsNullOrWhiteSpace(title), ctx + " title empty");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(lore), ctx + " lore empty");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(prompt), ctx + " prompt empty");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(altarTitle), ctx + " altarTitle empty");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(greeting), ctx + " greeting empty");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(bossTitle), ctx + " bossTitle empty");
                    Assert.IsFalse(PlaceholderRx.IsMatch(prompt), ctx + " prompt left unresolved format placeholder: " + prompt);

                    AssertNoForbiddenUnicodeInText(title, ctx + " title");
                    AssertNoForbiddenUnicodeInText(lore, ctx + " lore");
                    AssertNoForbiddenUnicodeInText(prompt, ctx + " prompt");
                    AssertNoForbiddenUnicodeInText(altarTitle, ctx + " altarTitle");
                    AssertNoForbiddenUnicodeInText(greeting, ctx + " greeting");
                    AssertNoForbiddenUnicodeInText(bossTitle, ctx + " bossTitle");
                }

                Array biomes = Enum.GetValues(typeof(FrontierBiomeKind));
                for (int b = 0; b < biomes.Length; b++)
                {
                    var biome = (FrontierBiomeKind)biomes.GetValue(b);
                    string biomeLabel = FrontierPlanetSurfaceCatalog.GetLocalizedBiomeLabel(biome, lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(biomeLabel), "Biome label empty: " + biome + "/" + lang);
                    AssertNoForbiddenUnicodeInText(biomeLabel, "Biome " + biome + "/" + lang);
                }

                for (int k = 0; k < RequiredFrontierUiKeys.Length; k++)
                {
                    string key = RequiredFrontierUiKeys[k];
                    string text = FrontierPlanetSurfaceCatalog.GetLocalizedText(key, lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(text), "UI key empty: " + key + "/" + lang);
                    Assert.AreNotEqual(key, text, "UI key fell back to raw key name: " + key + "/" + lang);
                    AssertNoForbiddenUnicodeInText(text, "UI key " + key + "/" + lang);

                    if (key == "prompt.altar")
                    {
                        StringAssert.Contains("{0}", text, "prompt.altar must contain {0} placeholder for " + lang);
                    }
                }
            }
        }

        [Test]
        public void FrontierPlanets_RuntimeWiringAndHygiene_AreIntact()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string spaceEntryCode = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"));
            StringAssert.Contains("FrontierPlanetSurfaceCatalog.IsFrontierSurfacePlanet", spaceEntryCode,
                "SpaceFlight planet entry must gate on FrontierPlanetSurfaceCatalog.IsFrontierSurfacePlanet.");
            StringAssert.Contains("FrontierPlanetSurfaceRuntimeController.LaunchInPlace", spaceEntryCode,
                "SpaceFlight planet entry must wire FrontierPlanetSurfaceRuntimeController.LaunchInPlace.");
            StringAssert.Contains("OnFrontierSurfaceStateChanged", spaceEntryCode,
                "SpaceFlight planet entry must expose/invoke OnFrontierSurfaceStateChanged.");

            string bootstrapCode = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/GameBootstrapController.cs"));
            StringAssert.Contains("_spaceFlightWorld.OnFrontierSurfaceStateChanged +=", bootstrapCode,
                "GameBootstrapController must subscribe to OnFrontierSurfaceStateChanged.");
            StringAssert.Contains("_spaceFlightWorld.OnFrontierSurfaceStateChanged -=", bootstrapCode,
                "GameBootstrapController must unsubscribe from OnFrontierSurfaceStateChanged in OnDestroy.");
            StringAssert.Contains("IsInsideFrontierPlanetSurface", bootstrapCode,
                "GameBootstrapController must gate SpaceFlight HUD visibility on IsInsideFrontierPlanetSurface.");
            Assert.IsTrue(Regex.IsMatch(bootstrapCode, @"_spaceFlightHud\?\.SetVisible\([^;]*!inFrontierSurface"),
                "GameBootstrapController must gate _spaceFlightHud?.SetVisible with !inFrontierSurface.");

            string runtimeRaw = ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/FrontierPlanets/FrontierPlanetSurfaceRuntimeController.cs");
            AssertNoForbiddenUnicodeInCSharpStringLiterals(runtimeRaw, "FrontierPlanetSurfaceRuntimeController.cs");

            string runtimeCode = StripCSharpComments(runtimeRaw);
            Assert.IsFalse(runtimeCode.Contains("CreatePrimitive"),
                "FrontierPlanetSurfaceRuntimeController.cs must not call CreatePrimitive.");
            Assert.IsFalse(runtimeCode.Contains("PrimitiveType"),
                "FrontierPlanetSurfaceRuntimeController.cs must not reference PrimitiveType.");
            Assert.IsFalse(runtimeCode.Contains("painter2D"),
                "FrontierPlanetSurfaceRuntimeController.cs must not use painter2D.");
        }
    }
}
