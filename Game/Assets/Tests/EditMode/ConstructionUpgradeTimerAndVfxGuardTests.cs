using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guard covering:
    /// 1) RTS timed structure upgrades (SquadBattleSim, SquadStructureUpgradeTimerRules, snapshot, AI).
    /// 2) Persistent colony upgrade timers and Server/planet_conquest.mjs schedule/API parity.
    /// 3) Persistent base module upgrade timers, offline catch-up, Silo capacity, and snapshots.
    /// 4) Construction VFX 3D FBXs, VFX/UI RGBA PNGs, Construction OGGs, 53 conquest cq_*.ogg,
    ///    27 x 7 localization keys, zero CreatePrimitive/PrimitiveType, and SquadEntityView wiring.
    /// </summary>
    public sealed class ConstructionUpgradeTimerAndVfxGuardTests
    {
        private static readonly SquadStructureBranch[] AllTenBranches =
        {
            SquadStructureBranch.Citadel,
            SquadStructureBranch.Tower,
            SquadStructureBranch.GroundBarracks,
            SquadStructureBranch.MonsterDen,
            SquadStructureBranch.ShipHangar,
            SquadStructureBranch.MineRefinery,
            SquadStructureBranch.GeneralAltar,
            SquadStructureBranch.Forge,
            SquadStructureBranch.SupplyPylon,
            SquadStructureBranch.Sanctum
        };

        private static readonly string[] ExpectedFbxNames =
        {
            "build_energy_dome_ribs.fbx",
            "build_ray_fan_crown.fbx",
            "build_scaffold_cage.fbx"
        };

        private static readonly string[] ExpectedVfxPngNames =
        {
            "vfx_build_godrays.png",
            "vfx_build_ground_seal.png",
            "vfx_build_lightning_4x2.png",
            "vfx_build_smoke_4x4.png",
            "vfx_build_spark_streak.png"
        };

        private static readonly string[] ExpectedUiPngNames =
        {
            "frame_build_progress_anu_9s.png",
            "frame_build_progress_archon_9s.png",
            "icon_build_scaffold.png",
            "icon_build_timer.png",
            "icon_build_upgrading.png"
        };

        private static readonly string[] ExpectedConstructionOggNames =
        {
            "sfx_build_arc_zap_01.ogg",
            "sfx_build_arc_zap_02.ogg",
            "sfx_build_upgrade_complete.ogg",
            "sfx_build_upgrade_start.ogg",
            "sfx_build_work_loop.ogg"
        };

        private static readonly string[] ExpectedNewLocKeys =
        {
            "pc.upgrade_time_fmt",
            "pc.upgrading_btn_fmt",
            "pc.upgrading_status_fmt",
            "pc.upgrade_cancel_btn",
            "pc.upgrade_cancel_tip_fmt",
            "pc.upgrade_started_fmt",
            "pc.upgrade_canceled_fmt",
            "pc.upgrade_completed_fmt",
            "pc.err.upgrade_in_progress",
            "pc.queue_upgrade_tag",
            "pc.world_building_badge",
            "pc.world_upgrading_badge",
            "base_build.colony_upgrading_fmt",
            "base_build.colony_cancel_btn",
            "base_build.colony_upgrade_time_fmt",
            "base_build.colony_upgrade_started_fmt",
            "base_build.colony_upgrade_canceled_fmt",
            "base_build.colony_upgrade_completed_fmt",
            "base_build.module_upgrading_fmt",
            "base_build.module_upgrade_time_fmt",
            "base_build.module_cancel_btn",
            "base_build.module_upgrade_started_fmt",
            "base_build.module_upgrade_canceled_fmt",
            "base_build.module_upgrade_completed_fmt",
            "base_build.err.upgrade_in_progress",
            "cmd.upgrade_structure_fmt",
            "cmd.cancel_upgrade"
        };

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets"))
                    && Directory.Exists(Path.Combine(dir, "Server")))
                {
                    return dir;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static void AdvanceSimSeconds(SquadBattleSim sim, float totalSeconds, float step = 0.25f)
        {
            float rem = totalSeconds;
            while (rem > 0f)
            {
                float dt = rem > step ? step : rem;
                sim.Tick(dt);
                rem -= dt;
            }
        }

        private static bool HasEvent(SquadBattleSim sim, SquadEventType type, SquadFaction faction)
        {
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Type == type && ev.Faction == faction)
                    return true;
            }
            return false;
        }

        private static string ReadMetaGuid(string assetPath)
        {
            string metaPath = assetPath + ".meta";
            Assert.IsTrue(File.Exists(metaPath), "Missing .meta file: " + metaPath);
            string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
            var m = Regex.Match(metaText, @"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
            Assert.IsTrue(m.Success, "Missing valid 32-hex lowercase guid in: " + metaPath);
            return m.Groups[1].Value;
        }

        private static void AssertPngRgba(string pngPath)
        {
            byte[] data = File.ReadAllBytes(pngPath);
            Assert.GreaterOrEqual(data.Length, 33, "Truncated PNG: " + pngPath);
            byte[] sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            for (int i = 0; i < sig.Length; i++)
                Assert.AreEqual(sig[i], data[i], "Invalid PNG signature in: " + pngPath);

            string chunkType = Encoding.ASCII.GetString(data, 12, 4);
            Assert.AreEqual("IHDR", chunkType, "First PNG chunk is not IHDR: " + pngPath);

            int width = (data[16] << 24) | (data[17] << 16) | (data[18] << 8) | data[19];
            int height = (data[20] << 24) | (data[21] << 16) | (data[22] << 8) | data[23];
            byte bitDepth = data[24];
            byte colorType = data[25];

            Assert.Greater(width, 0, "Invalid PNG width in: " + pngPath);
            Assert.Greater(height, 0, "Invalid PNG height in: " + pngPath);
            Assert.AreEqual(8, (int)bitDepth, "Expected 8-bit PNG in: " + pngPath);
            Assert.AreEqual(6, (int)colorType, "Expected RGBA (colorType=6) PNG in: " + pngPath);
        }

        private static string StripCSharpComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = 0; i < src.Length; i++)
            {
                char c = src[i];
                char next = i + 1 < src.Length ? src[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n')
                    {
                        inLineComment = false;
                        sb.Append('\n');
                    }
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (c == '\n')
                    {
                        sb.Append('\n');
                    }
                    continue;
                }
                if (inVerbatim)
                {
                    sb.Append(c);
                    if (c == '"')
                    {
                        if (next == '"') { sb.Append(next); i++; }
                        else inVerbatim = false;
                    }
                    continue;
                }
                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < src.Length) { sb.Append(next); i++; }
                    else if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < src.Length) { sb.Append(next); i++; }
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '@' && next == '"') { inVerbatim = true; sb.Append(c); sb.Append(next); i++; continue; }
                if (c == '"') { inString = true; sb.Append(c); continue; }
                if (c == '\'') { inChar = true; sb.Append(c); continue; }

                sb.Append(c);
            }
            return sb.ToString();
        }

        private sealed class FbxScaleInfo
        {
            public uint Version;
            public bool HasUnitScaleFactor;
            public double UnitScaleFactor;
            public readonly List<string> OverscaledModels = new List<string>();
        }

        private static FbxScaleInfo ParseBinaryFbxScale(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(data.Length, 27, "Truncated FBX: " + path);
            string magic = Encoding.ASCII.GetString(data, 0, 21);
            Assert.AreEqual("Kaydara FBX Binary  \0", magic, "Not binary FBX: " + path);
            uint version = BitConverter.ToUInt32(data, 23);
            Assert.GreaterOrEqual(version, 7400u, "Expected FBX v7400+ in " + path);

            bool is64 = version >= 7500u;
            int headerSize = is64 ? 25 : 13;
            var info = new FbxScaleInfo { Version = version };

            void ReadProperties(long offset, long count, List<object> outProps)
            {
                long p = offset;
                for (long i = 0; i < count; i++)
                {
                    char typeCode = (char)data[p++];
                    switch (typeCode)
                    {
                        case 'Y': outProps.Add((double)BitConverter.ToInt16(data, (int)p)); p += 2; break;
                        case 'C': outProps.Add(data[p] != 0); p += 1; break;
                        case 'I': outProps.Add((double)BitConverter.ToInt32(data, (int)p)); p += 4; break;
                        case 'F': outProps.Add((double)BitConverter.ToSingle(data, (int)p)); p += 4; break;
                        case 'D': outProps.Add(BitConverter.ToDouble(data, (int)p)); p += 8; break;
                        case 'L': outProps.Add((double)BitConverter.ToInt64(data, (int)p)); p += 8; break;
                        case 'f':
                        case 'd':
                        case 'l':
                        case 'i':
                        case 'b':
                        {
                            uint compressedLen = BitConverter.ToUInt32(data, (int)p + 8);
                            p += 12 + compressedLen;
                            outProps.Add(null);
                            break;
                        }
                        case 'S':
                        {
                            uint strLen = BitConverter.ToUInt32(data, (int)p);
                            p += 4;
                            outProps.Add(Encoding.UTF8.GetString(data, (int)p, (int)strLen));
                            p += strLen;
                            break;
                        }
                        case 'R':
                        {
                            uint rawLen = BitConverter.ToUInt32(data, (int)p);
                            p += 4 + rawLen;
                            outProps.Add(null);
                            break;
                        }
                        default:
                            throw new InvalidDataException("Unknown FBX prop type '" + typeCode + "' in " + path);
                    }
                }
            }

            void Walk(long start, long end, string parentNode, string modelName)
            {
                long off = start;
                var props = new List<object>(8);
                while (off + headerSize <= end)
                {
                    long endOff;
                    long numProps;
                    long propLen;
                    if (is64)
                    {
                        endOff = BitConverter.ToInt64(data, (int)off);
                        numProps = BitConverter.ToInt64(data, (int)off + 8);
                        propLen = BitConverter.ToInt64(data, (int)off + 16);
                    }
                    else
                    {
                        endOff = BitConverter.ToUInt32(data, (int)off);
                        numProps = BitConverter.ToUInt32(data, (int)off + 4);
                        propLen = BitConverter.ToUInt32(data, (int)off + 8);
                    }

                    if (endOff == 0) break;
                    if (endOff > end || endOff <= off)
                        throw new InvalidDataException("Invalid FBX node boundary in " + path);

                    long nameOff = off + headerSize - 1;
                    byte nameLen = data[nameOff];
                    string name = Encoding.ASCII.GetString(data, (int)nameOff + 1, nameLen);
                    long propsStart = nameOff + 1 + nameLen;
                    long propsEnd = propsStart + propLen;

                    string nextParent = parentNode;
                    string nextModel = modelName;

                    if (name == "Model" && numProps >= 2)
                    {
                        props.Clear();
                        ReadProperties(propsStart, numProps, props);
                        string rawName = props[1] as string ?? string.Empty;
                        int nulIdx = rawName.IndexOf('\0');
                        nextModel = nulIdx >= 0 ? rawName.Substring(0, nulIdx) : rawName;
                        nextParent = "Model";
                    }
                    else if (name == "P" && numProps >= 5)
                    {
                        props.Clear();
                        ReadProperties(propsStart, numProps, props);
                        string propName = props[0] as string;
                        if (propName == "UnitScaleFactor" && props[4] is double usf)
                        {
                            info.HasUnitScaleFactor = true;
                            info.UnitScaleFactor = usf;
                        }
                        else if (propName == "Lcl Scaling"
                                 && parentNode == "Model"
                                 && numProps >= 7
                                 && props[4] is double sx
                                 && props[5] is double sy
                                 && props[6] is double sz)
                        {
                            if (Math.Abs(Math.Abs(sx) - 100.0) <= 2.0
                                || Math.Abs(Math.Abs(sy) - 100.0) <= 2.0
                                || Math.Abs(Math.Abs(sz) - 100.0) <= 2.0)
                            {
                                info.OverscaledModels.Add(modelName + " (" + sx.ToString("F3", CultureInfo.InvariantCulture) + ", " + sy.ToString("F3", CultureInfo.InvariantCulture) + ", " + sz.ToString("F3", CultureInfo.InvariantCulture) + ")");
                            }
                        }
                    }

                    if (propsEnd < endOff && (name == "GlobalSettings" || name == "Properties70" || name == "Objects" || name == "Model"))
                        Walk(propsEnd, endOff, nextParent, nextModel);

                    off = endOff;
                }
            }

            Walk(27, data.Length, string.Empty, string.Empty);
            return info;
        }

        // =====================================================================
        // (a) RTS timed upgrades (SquadBattleSim + TimerRules + Snapshot + AI)
        // =====================================================================

        [Test]
        public void RtsTimedUpgrades_DurationSchedule_CoversAllTenBranchesLevels2To5()
        {
            Assert.AreEqual(0f, SquadStructureUpgradeTimerRules.GetUpgradeDurationSeconds(SquadStructureBranch.None, 2), 0.001f);

            float[] citadel = { 18f, 28f, 40f, 55f };
            float[] major = { 12f, 18f, 26f, 36f };
            float[] econDef = { 10f, 15f, 22f, 30f };

            foreach (var branch in AllTenBranches)
            {
                float[] expected;
                if (branch == SquadStructureBranch.Citadel)
                    expected = citadel;
                else if (branch == SquadStructureBranch.MineRefinery
                         || branch == SquadStructureBranch.Tower
                         || branch == SquadStructureBranch.SupplyPylon)
                    expected = econDef;
                else
                    expected = major;

                for (int lv = 2; lv <= 5; lv++)
                {
                    float actual = SquadStructureUpgradeTimerRules.GetUpgradeDurationSeconds(branch, lv);
                    Assert.AreEqual(expected[lv - 2], actual, 0.001f, "Mismatch for " + branch + " Lv." + lv);
                }
            }
        }

        [Test]
        public void RtsTimedUpgrades_StartPauseInheritCompleteCancel_WorkDeterministically()
        {
            var sim = new SquadBattleSim(96, 96, 1337);
            var player = sim.Player(SquadFaction.Expedition);
            player.Minerals = 5000;
            player.Metals = 5000;

            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            var barracks = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(32f, 20f), complete: true);
            var tower = sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, new Vec2(20f, 32f), complete: true);
            float initialBarracksHp = barracks.MaxHp;
            var spec = SquadStructureUpgradeRules.GetUpgradeSpec(player, SquadStructureBranch.GroundBarracks, SquadFaction.Expedition);

            int minBefore = player.Minerals;
            int metBefore = player.Metals;
            sim.Events.Clear();

            var startRes = sim.TryUpgradeStructure(SquadFaction.Expedition, SquadStructureBranch.GroundBarracks);
            Assert.AreEqual(SquadCommandResult.Ok, startRes);
            Assert.AreEqual(minBefore - spec.CostMinerals, player.Minerals);
            Assert.AreEqual(metBefore - spec.CostMetals, player.Metals);
            Assert.AreEqual(1, player.GetStructureLevel(SquadStructureBranch.GroundBarracks));
            Assert.IsTrue(barracks.Upgrading);
            Assert.AreEqual(2, barracks.UpgradeTargetLevel);
            Assert.AreEqual(12f, barracks.UpgradeTotalSeconds, 0.001f);
            Assert.IsTrue(HasEvent(sim, SquadEventType.StructureUpgradeStarted, SquadFaction.Expedition));

            // Duplicate start rejected with NotReady
            Assert.AreEqual(SquadCommandResult.NotReady, sim.TryUpgradeStructure(SquadFaction.Expedition, SquadStructureBranch.GroundBarracks));

            // Paused simulation does NOT advance timer
            sim.Paused = true;
            sim.Tick(5f);
            var order = sim.GetStructureUpgradeOrder(SquadFaction.Expedition, SquadStructureBranch.GroundBarracks);
            Assert.IsNotNull(order);
            Assert.AreEqual(12f, order.RemainingSeconds, 0.001f);

            // Newly built building of same branch inherits active upgrade
            sim.Paused = false;
            var extraBarracks = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(44f, 20f), complete: true);
            Assert.IsTrue(extraBarracks.Upgrading);
            Assert.AreEqual(2, extraBarracks.UpgradeTargetLevel);
            Assert.AreEqual(12f, extraBarracks.UpgradeTotalSeconds, 0.001f);

            // Completion advances level, scales HP, emits StructureUpgraded
            sim.Events.Clear();
            AdvanceSimSeconds(sim, 12.5f);
            Assert.AreEqual(2, player.GetStructureLevel(SquadStructureBranch.GroundBarracks));
            Assert.IsNull(sim.GetStructureUpgradeOrder(SquadFaction.Expedition, SquadStructureBranch.GroundBarracks));
            Assert.IsFalse(barracks.Upgrading);
            Assert.IsFalse(extraBarracks.Upgrading);
            Assert.Greater(barracks.MaxHp, initialBarracksHp);
            Assert.Greater(extraBarracks.MaxHp, initialBarracksHp);
            Assert.IsTrue(HasEvent(sim, SquadEventType.StructureUpgraded, SquadFaction.Expedition));

            // Cancel refunds exact floor(paid * 0.75), clears flags, emits StructureUpgradeCanceled
            var towerSpec = SquadStructureUpgradeRules.GetUpgradeSpec(player, SquadStructureBranch.Tower, SquadFaction.Expedition);
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryUpgradeStructure(SquadFaction.Expedition, SquadStructureBranch.Tower));
            Assert.IsTrue(tower.Upgrading);
            int minAfterStart = player.Minerals;
            int metAfterStart = player.Metals;
            sim.Events.Clear();

            var cancelRes = sim.TryCancelStructureUpgrade(SquadFaction.Expedition, SquadStructureBranch.Tower, out int crRef, out int mtRef);
            Assert.AreEqual(SquadCommandResult.Ok, cancelRes);
            int expCrRef = (int)Math.Floor(towerSpec.CostMinerals * 0.75d);
            int expMtRef = (int)Math.Floor(towerSpec.CostMetals * 0.75d);
            Assert.AreEqual(expCrRef, crRef);
            Assert.AreEqual(expMtRef, mtRef);
            Assert.AreEqual(minAfterStart + expCrRef, player.Minerals);
            Assert.AreEqual(metAfterStart + expMtRef, player.Metals);
            Assert.IsFalse(tower.Upgrading);
            Assert.AreEqual(0, tower.UpgradeTargetLevel);
            Assert.AreEqual(0f, tower.UpgradeProgress, 0.001f);
            Assert.AreEqual(0f, tower.UpgradeRemainingSeconds, 0.001f);
            Assert.IsNull(sim.GetStructureUpgradeOrder(SquadFaction.Expedition, SquadStructureBranch.Tower));
            Assert.IsTrue(HasEvent(sim, SquadEventType.StructureUpgradeCanceled, SquadFaction.Expedition));
        }

        [Test]
        public void RtsTimedUpgrades_SnapshotJsonRoundTrip_AndAiUsesTimedUpgrade()
        {
            var session = SquadBattleSession.CreatePlanetaryConquest(
                "planet_oceania",
                "Oceania Prime",
                2,
                new[] { "kael" },
                "Kael",
                SquadAiDifficulty.Normal,
                seed: 4242);

            var exp = session.Sim.Player(SquadFaction.Expedition);
            exp.Minerals = 5000;
            exp.Metals = 5000;
            Assert.AreEqual(SquadCommandResult.Ok, session.Sim.TryUpgradeStructure(SquadFaction.Expedition, SquadStructureBranch.Citadel));
            AdvanceSimSeconds(session.Sim, 5f);

            var snap = SquadBattleSnapshot.Capture(session);
            var jsonOpts = new JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true };
            string json = JsonSerializer.Serialize(snap, jsonOpts);
            var parsed = JsonSerializer.Deserialize<SquadBattleSnapshot>(json, jsonOpts);
            Assert.IsNotNull(parsed);

            var restored = SquadBattleSession.CreatePlanetaryConquest(
                "planet_oceania",
                "Oceania Prime",
                2,
                new[] { "kael" },
                "Kael",
                SquadAiDifficulty.Normal,
                seed: 999);
            Assert.IsTrue(SquadBattleSnapshot.Restore(restored, parsed));

            var restoredOrder = restored.Sim.GetStructureUpgradeOrder(SquadFaction.Expedition, SquadStructureBranch.Citadel);
            Assert.IsNotNull(restoredOrder);
            Assert.AreEqual(2, restoredOrder.TargetLevel);
            Assert.AreEqual(13f, restoredOrder.RemainingSeconds, 0.5f);
            Assert.AreEqual(1, restored.Sim.Player(SquadFaction.Expedition).GetStructureLevel(SquadStructureBranch.Citadel));

            AdvanceSimSeconds(restored.Sim, 14f);
            Assert.AreEqual(2, restored.Sim.Player(SquadFaction.Expedition).GetStructureLevel(SquadStructureBranch.Citadel));
            Assert.IsNull(restored.Sim.GetStructureUpgradeOrder(SquadFaction.Expedition, SquadStructureBranch.Citadel));

            // Legacy snapshot tolerance (null ActiveStructureUpgrades list)
            for (int i = 0; i < parsed.PlayerStates.Count; i++)
                parsed.PlayerStates[i].ActiveStructureUpgrades = null;
            Assert.IsTrue(SquadBattleSnapshot.Restore(restored, parsed));
            Assert.AreEqual(0, restored.Sim.Player(SquadFaction.Expedition).ActiveStructureUpgrades.Count);

            // AI director uses timed upgrade instead of jumping instantly
            var aiSession = SquadBattleSession.CreatePlanetaryConquest(
                "planet_oceania",
                "Oceania Prime",
                2,
                new[] { "kael" },
                "Kael",
                SquadAiDifficulty.Normal,
                seed: 777);
            var aiPlayer = aiSession.Sim.Player(SquadFaction.Void);
            aiPlayer.Minerals = 5000;
            aiPlayer.Metals = 5000;
            aiSession.Ai.Think();

            Assert.Greater(aiPlayer.ActiveStructureUpgrades.Count, 0, "AI should start at least one timed structure upgrade.");
            foreach (var kv in aiPlayer.ActiveStructureUpgrades)
            {
                Assert.AreEqual(2, kv.Value.TargetLevel);
                Assert.AreEqual(1, aiPlayer.GetStructureLevel(kv.Key), "AI branch " + kv.Key + " must not jump instantly to Lv.2.");
            }
        }

        // =====================================================================
        // (b) Persistent Colony timers (PlanetConquestManager + Server parity)
        // =====================================================================

        [Test]
        public void ColonyTimedUpgrades_ScheduleMatchesServer_AndSettlesPendingCyclesAtOldLevel()
        {
            string repoRoot = ResolveRepoRoot();
            string serverPath = Path.Combine(repoRoot, "Server", "planet_conquest.mjs");
            Assert.IsTrue(File.Exists(serverPath), "Missing Server/planet_conquest.mjs");
            string serverSrc = File.ReadAllText(serverPath, Encoding.UTF8);

            var blockMatch = Regex.Match(
                serverSrc,
                @"COLONY_UPGRADE_DURATION_SECONDS\s*=\s*Object\.freeze\(\{([^}]+)\}\)",
                RegexOptions.Singleline);
            Assert.IsTrue(blockMatch.Success, "Missing COLONY_UPGRADE_DURATION_SECONDS in Server/planet_conquest.mjs");

            int[] expectedLevels = { 2, 3, 4, 5 };
            float[] expectedDurations = { 30f, 60f, 120f, 180f };
            for (int i = 0; i < expectedLevels.Length; i++)
            {
                int lv = expectedLevels[i];
                float csharpDur = PlanetConquestManager.GetColonyUpgradeDurationSeconds(lv);
                Assert.AreEqual(expectedDurations[i], csharpDur, 0.001f);

                var m = Regex.Match(blockMatch.Groups[1].Value, @"\b" + lv + @"\s*:\s*(\d+(?:\.\d+)?)");
                Assert.IsTrue(m.Success, "Missing duration entry for colony Lv." + lv + " in server");
                float serverDur = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                Assert.AreEqual(serverDur, csharpDur, 0.001f, "Client/server duration mismatch for colony Lv." + lv);
            }

            var galaxy = new StarGalaxySystem(7742);
            var terraNova = galaxy.GetPlanetOrSecret("planet_terra_verde");
            Assert.IsNotNull(terraNova);
            var manager = new PlanetConquestManager();
            Assert.IsTrue(manager.MarkGroundConquestBattleWon(terraNova, out _));
            Assert.IsTrue(manager.CompleteMothershipLanding(terraNova, 5, -2, out _, out _));

            var rec = manager.GetRecord("planet_terra_verde");
            var (sovCost, metCost, minCost, orgCost) = PlanetConquestManager.GetColonyUpgradeCost(1);
            var t0 = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            Assert.IsTrue(manager.TryStartColonyUpgrade(
                "planet_terra_verde",
                5000f, 100, 100, 100,
                t0,
                out float remGold, out int remMet, out int remMin, out int remOrg,
                out float durationSec, out string err), err);

            Assert.AreEqual(30f, durationSec, 0.001f);
            Assert.AreEqual(5000f - sovCost, remGold, 0.001f);
            Assert.AreEqual(100 - metCost, remMet);
            Assert.AreEqual(100 - minCost, remMin);
            Assert.AreEqual(100 - orgCost, remOrg);
            Assert.AreEqual(1, rec.ColonyLevel);
            Assert.IsTrue(rec.IsUpgrading);
            Assert.AreEqual(2, rec.UpgradingTargetLevel);
            Assert.AreEqual(t0.ToString("O"), rec.UpgradeStartedAtIso);
            Assert.AreEqual(t0.AddSeconds(30).ToString("O"), rec.UpgradeCompletesAtIso);

            // Duplicate start rejected before completion
            Assert.IsFalse(manager.TryStartColonyUpgrade(
                "planet_terra_verde",
                5000f, 100, 100, 100,
                t0.AddSeconds(5),
                out _, out _, out _, out _, out _, out string dupErr));
            Assert.IsFalse(string.IsNullOrEmpty(dupErr));

            // Cancel refunds exact floor(cost * 0.75)
            Assert.IsTrue(manager.TryCancelColonyUpgrade(
                "planet_terra_verde",
                out int canceledTarget, out int refSov, out int refMet, out int refMin, out int refOrg));
            Assert.AreEqual(2, canceledTarget);
            Assert.AreEqual((int)Math.Floor(sovCost * 0.75d), refSov);
            Assert.AreEqual((int)Math.Floor(metCost * 0.75d), refMet);
            Assert.AreEqual((int)Math.Floor(minCost * 0.75d), refMin);
            Assert.AreEqual((int)Math.Floor(orgCost * 0.75d), refOrg);
            Assert.IsFalse(rec.IsUpgrading);
            Assert.AreEqual(1, rec.ColonyLevel);

            // Restart and verify pending cycles settle at OLD level before promotion
            Assert.IsTrue(manager.TryStartColonyUpgrade(
                "planet_terra_verde",
                5000f, 100, 100, 100,
                t0,
                out _, out _, out _, out _, out _, out err), err);
            rec.AccumulatedSovereigns = 0;
            rec.ProductionTimerSeconds = PlanetConquestManager.ProductionCycleSeconds * 2f;

            float mult = manager.GetGalacticConquestBonuses().PassiveProductionMultiplier;
            var (lv1Sov, _, _, _) = PlanetConquestManager.ComputeCycleYield(terraNova, 1);
            var (lv2Sov, _, _, _) = PlanetConquestManager.ComputeCycleYield(terraNova, 2);
            int expectedOldTotal = 2 * Math.Max(1, (int)Math.Round(lv1Sov * mult));
            int wouldBeNewTotal = 2 * Math.Max(1, (int)Math.Round(lv2Sov * mult));

            Assert.IsTrue(manager.CompleteReadyColonyUpgrades(t0.AddSeconds(31), galaxy, fortificationMitigationProvider: null, out var completed));
            CollectionAssert.Contains(completed, "planet_terra_verde");
            Assert.AreEqual(2, rec.ColonyLevel);
            Assert.IsFalse(rec.IsUpgrading);
            Assert.AreEqual(expectedOldTotal, rec.AccumulatedSovereigns);
            Assert.Less(rec.AccumulatedSovereigns, wouldBeNewTotal);
        }

        // =====================================================================
        // (c) Persistent Base Module timers (BaseUpgradeManager)
        // =====================================================================

        [Test]
        public void BaseModuleTimedUpgrades_ScheduleCancelTickCatchUpAndSnapshotWork()
        {
            float[] expected = { 15f, 25f, 40f, 65f, 95f };
            for (int lv = 1; lv <= 5; lv++)
                Assert.AreEqual(expected[lv - 1], BaseUpgradeManager.GetUpgradeDurationSeconds(lv), 0.001f);

            var mgr = new BaseUpgradeManager();
            var inv = new InventorySystem { Gold = 50000 };
            var mine = new ResourceMineSystem { Metals = 500, OrganicMatter = 500, Minerals = 500 };
            var t0 = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            // Start Silo Lv.1 -> Lv.2 (25s)
            Assert.IsTrue(mgr.TryStartUpgrade(BaseModuleType.Silo, t0, inv, mine, out var siloOrder, out string msg), msg);
            Assert.AreEqual(1, mgr.SiloLevel);
            Assert.IsTrue(mgr.IsModuleUpgrading(BaseModuleType.Silo));
            Assert.AreEqual(2, siloOrder.TargetLevel);
            Assert.AreEqual(25f, siloOrder.TotalSeconds, 0.001f);
            Assert.AreEqual(48, inv.MaxSlots);

            // Double-start rejected
            Assert.IsFalse(mgr.TryStartUpgrade(BaseModuleType.Silo, t0.AddSeconds(1), inv, mine, out string dupMsg));
            Assert.IsFalse(string.IsNullOrEmpty(dupMsg));

            // Start PlanetaryShield Lv.0 -> Lv.1 (15s) and cancel for exact 75% refund
            var (shieldGold, shieldMet, shieldOrg, shieldMin) = mgr.GetNextUpgradeCost(BaseModuleType.PlanetaryShield);
            Assert.IsTrue(mgr.TryStartUpgrade(BaseModuleType.PlanetaryShield, t0, inv, mine, out _, out msg), msg);
            Assert.IsTrue(mgr.TryCancelUpgrade(
                BaseModuleType.PlanetaryShield,
                out var canceled, out int rGold, out int rMet, out int rOrg, out int rMin));
            Assert.IsNotNull(canceled);
            Assert.AreEqual((int)Math.Floor(shieldGold * 0.75d), rGold);
            Assert.AreEqual((int)Math.Floor(shieldMet * 0.75d), rMet);
            Assert.AreEqual((int)Math.Floor(shieldOrg * 0.75d), rOrg);
            Assert.AreEqual((int)Math.Floor(shieldMin * 0.75d), rMin);
            Assert.IsFalse(mgr.IsModuleUpgrading(BaseModuleType.PlanetaryShield));
            Assert.AreEqual(0, mgr.PlanetaryShieldLevel);

            // ExportSnapshot / ApplySnapshot round-trip preserves ActiveUpgrades
            var snap = mgr.ExportSnapshot();
            var cloned = new BaseUpgradeManager();
            cloned.ApplySnapshot(snap);
            var clonedSilo = cloned.GetActiveUpgrade(BaseModuleType.Silo);
            Assert.IsNotNull(clonedSilo);
            Assert.AreEqual(siloOrder.CompletesAtUtcIso, clonedSilo.CompletesAtUtcIso);
            Assert.AreEqual(2, clonedSilo.TargetLevel);

            // Legacy snapshot with null ActiveUpgrades tolerated cleanly
            var legacySnap = mgr.ExportSnapshot();
            legacySnap.ActiveUpgrades = null;
            var legacyMgr = new BaseUpgradeManager();
            legacyMgr.ApplySnapshot(legacySnap);
            Assert.IsNotNull(legacyMgr.ActiveUpgrades);
            Assert.AreEqual(0, legacyMgr.ActiveUpgrades.Count);

            // TickUpgrades completes Silo and updates InventorySystem.MaxSlots (48 -> 60)
            Assert.IsTrue(cloned.TickUpgrades(26f, inv, out var completed));
            CollectionAssert.Contains(completed, BaseModuleType.Silo);
            Assert.AreEqual(2, cloned.SiloLevel);
            Assert.IsFalse(cloned.IsModuleUpgrading(BaseModuleType.Silo));
            Assert.AreEqual(60, inv.MaxSlots);

            // CatchUpOfflineUpgrades completes past-due Greenhouse order (15s)
            Assert.IsTrue(cloned.TryStartUpgrade(BaseModuleType.Greenhouse, t0, inv, mine, out _, out msg), msg);
            Assert.AreEqual(0, cloned.GreenhouseLevel);
            Assert.IsTrue(cloned.CatchUpOfflineUpgrades(t0.AddSeconds(20), inv, out var offlineCompleted));
            CollectionAssert.Contains(offlineCompleted, BaseModuleType.Greenhouse);
            Assert.AreEqual(1, cloned.GreenhouseLevel);
            Assert.IsFalse(cloned.IsModuleUpgrading(BaseModuleType.Greenhouse));
        }

        // =====================================================================
        // (d) Assets, Audio, Localization, Server Routes & Code Hygiene Guards
        // =====================================================================

        [Test]
        public void ConstructionVfxAssets_FbxPngOggAndGuids_AreValidAndUnique()
        {
            string repoRoot = ResolveRepoRoot();
            var guids = new HashSet<string>(StringComparer.Ordinal);

            // 3 FBXs
            string fbxDir = Path.Combine(repoRoot, "Game", "Assets", "Resources", "Models", "ConstructionVfx");
            string[] actualFbx = Directory.GetFiles(fbxDir, "*.fbx");
            Assert.AreEqual(3, actualFbx.Length, "Expected exactly 3 FBX files in Models/ConstructionVfx/");
            foreach (string name in ExpectedFbxNames)
            {
                string full = Path.Combine(fbxDir, name);
                Assert.IsTrue(File.Exists(full), "Missing FBX: " + full);
                var info = ParseBinaryFbxScale(full);
                Assert.IsTrue(info.HasUnitScaleFactor, "Missing UnitScaleFactor in " + name);
                Assert.AreEqual(100.0, info.UnitScaleFactor, 1e-3, "Invalid UnitScaleFactor in " + name);
                Assert.AreEqual(0, info.OverscaledModels.Count, "100x Lcl Scaling found in " + name + ": " + string.Join(", ", info.OverscaledModels));
                Assert.IsTrue(guids.Add(ReadMetaGuid(full)), "Duplicate GUID for " + full);
            }

            // 5 VFX PNGs
            string vfxPngDir = Path.Combine(repoRoot, "Game", "Assets", "Resources", "Textures", "VFX", "Construction");
            string[] actualVfxPng = Directory.GetFiles(vfxPngDir, "*.png");
            Assert.AreEqual(5, actualVfxPng.Length, "Expected exactly 5 PNG files in Textures/VFX/Construction/");
            foreach (string name in ExpectedVfxPngNames)
            {
                string full = Path.Combine(vfxPngDir, name);
                Assert.IsTrue(File.Exists(full), "Missing VFX PNG: " + full);
                AssertPngRgba(full);
                Assert.IsTrue(guids.Add(ReadMetaGuid(full)), "Duplicate GUID for " + full);
            }

            // 5 UI PNGs (textureType: 8)
            string uiPngDir = Path.Combine(repoRoot, "Game", "Assets", "Resources", "Textures", "UI", "ConstructionVfx");
            string[] actualUiPng = Directory.GetFiles(uiPngDir, "*.png");
            Assert.AreEqual(5, actualUiPng.Length, "Expected exactly 5 PNG files in Textures/UI/ConstructionVfx/");
            foreach (string name in ExpectedUiPngNames)
            {
                string full = Path.Combine(uiPngDir, name);
                Assert.IsTrue(File.Exists(full), "Missing UI PNG: " + full);
                AssertPngRgba(full);
                string metaText = File.ReadAllText(full + ".meta", Encoding.UTF8);
                StringAssert.Contains("textureType: 8", metaText, "UI PNG must be Sprite (textureType: 8): " + name);
                Assert.IsTrue(guids.Add(ReadMetaGuid(full)), "Duplicate GUID for " + full);
            }

            // 5 Construction OGGs
            string oggDir = Path.Combine(repoRoot, "Game", "Assets", "Resources", "Audio", "SFX", "Construction");
            string[] actualOgg = Directory.GetFiles(oggDir, "*.ogg");
            Assert.AreEqual(5, actualOgg.Length, "Expected exactly 5 OGG files in Audio/SFX/Construction/");
            foreach (string name in ExpectedConstructionOggNames)
            {
                string full = Path.Combine(oggDir, name);
                Assert.IsTrue(File.Exists(full), "Missing OGG: " + full);
                byte[] header = new byte[4];
                using (var fs = File.OpenRead(full))
                {
                    Assert.AreEqual(4, fs.Read(header, 0, 4), "Truncated OGG: " + name);
                }
                Assert.AreEqual("OggS", Encoding.ASCII.GetString(header), "Invalid OggS magic in: " + name);
                Assert.IsTrue(guids.Add(ReadMetaGuid(full)), "Duplicate GUID for " + full);
            }

            // Audio/SFX/conquest/ preserves exact 53 cq_*.ogg
            string conquestSfxDir = Path.Combine(repoRoot, "Game", "Assets", "Resources", "Audio", "SFX", "conquest");
            Assert.AreEqual(53, Directory.GetFiles(conquestSfxDir, "cq_*.ogg").Length, "Expected exact 53 cq_*.ogg files in Audio/SFX/conquest/");
        }

        [Test]
        public void Localization_CodeHygiene_SquadEntityView_AndServerRoutes_Hold()
        {
            string repoRoot = ResolveRepoRoot();

            // 27 new loc keys across 7 languages in ConquestLocalization.Extended.cs
            string locPath = Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Core", "SquadBattle", "ConquestLocalization.Extended.cs");
            string locSrc = File.ReadAllText(locPath, Encoding.UTF8);
            var addMatches = Regex.Matches(locSrc, @"Add\(d,\s*""([^""]+)""\s*,\s*((?:""(?:\\.|[^""\\])*""\s*,?\s*)+)\);", RegexOptions.Singleline);
            var keyArgCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match m in addMatches)
            {
                string key = m.Groups[1].Value;
                int strArgs = Regex.Matches(m.Groups[2].Value, @"""(?:\\.|[^""\\])*""").Count;
                keyArgCounts[key] = strArgs;
            }
            Assert.AreEqual(27, ExpectedNewLocKeys.Length);
            foreach (string key in ExpectedNewLocKeys)
            {
                Assert.IsTrue(keyArgCounts.TryGetValue(key, out int count), "Missing loc key in ConquestLocalization.Extended.cs: " + key);
                Assert.AreEqual(7, count, "Expected 7 languages for loc key " + key);
            }

            // Zero CreatePrimitive / PrimitiveType across construction VFX and wired view/surface files
            var checkedFiles = new List<string>();
            string vfxScriptDir = Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Presentation", "ConstructionVfx");
            checkedFiles.AddRange(Directory.GetFiles(vfxScriptDir, "*.cs"));
            checkedFiles.Add(Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Presentation", "SquadBattle", "SquadEntityView.cs"));
            checkedFiles.Add(Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Presentation", "SquadBattle", "SquadBattleController.Input.cs"));
            checkedFiles.Add(Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Presentation", "BaseBuildModeController.cs"));
            checkedFiles.Add(Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Presentation", "PlanetSurfaceRenderer.cs"));

            var primRegex = new Regex(@"\b(?:CreatePrimitive|PrimitiveType)\b");
            foreach (string file in checkedFiles)
            {
                Assert.IsTrue(File.Exists(file), "Missing source file: " + file);
                string stripped = StripCSharpComments(File.ReadAllText(file, Encoding.UTF8));
                Assert.IsFalse(primRegex.IsMatch(stripped), "Forbidden primitive API found in " + file);
            }

            // SquadEntityView enforces layer and calls ConstructionUpgradeVfxRig + PlayCompletionBurst()
            string entityViewPath = Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Presentation", "SquadBattle", "SquadEntityView.cs");
            string entityViewSrc = StripCSharpComments(File.ReadAllText(entityViewPath, Encoding.UTF8));
            StringAssert.Contains("WorldLayer", entityViewSrc);
            StringAssert.Contains("gameObject.layer", entityViewSrc);
            StringAssert.Contains("ConstructionUpgradeVfxRig", entityViewSrc);
            StringAssert.Contains("PlayCompletionBurst()", entityViewSrc);

            // Server/planet_conquest.mjs exposes /api/conquest/cancel-colony-upgrade and upgrading_target_level column
            string serverPath = Path.Combine(repoRoot, "Server", "planet_conquest.mjs");
            string serverSrc = File.ReadAllText(serverPath, Encoding.UTF8);
            StringAssert.Contains("/api/conquest/cancel-colony-upgrade", serverSrc);
            StringAssert.Contains("upgrading_target_level", serverSrc);
        }
    }
}
