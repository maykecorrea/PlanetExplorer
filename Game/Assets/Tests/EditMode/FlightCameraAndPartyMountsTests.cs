using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Mounts;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode verification suite (zero engine or backend dependencies) guarding:
    /// 1) Per-character mount defaults and independent persistence in InventorySystem.
    /// 2) Flight camera vertical lift calculation across dismounted, hover, flight, and invalid inputs.
    /// 3) Companion V-formation separation across yaws for both ground and flight modes.
    /// 4) Source guards and pure-LF / zero-forbidden-Unicode hygiene for flight camera follower,
    ///    companion mount rig, party coordinator, hero rig extensions, per-character UI, and storage.
    /// </summary>
    [TestFixture]
    public sealed class FlightCameraAndPartyMountsTests
    {
        private const float MinSeparationMeters = 1.8f;

        private static readonly string[] GuardedSourceRelativePaths =
        {
            "Scripts/Presentation/Mounts/MountFlightCameraAndVitalsFollower.cs",
            "Scripts/Presentation/Mounts/CompanionMountRigController.cs",
            "Scripts/Presentation/Mounts/PartyCompanionMountCoordinator.cs",
            "Scripts/Presentation/Mounts/HeroMountRigController.cs",
            "Scripts/Presentation/UI/MountShowcasePanel.cs",
            "Scripts/Presentation/Mounts/MountHudOverlay.cs",
            "Scripts/Core/Items/InventorySystem.cs",
            "Scripts/Core/Mounts/PartyMountAssignmentRules.cs",
            "Tests/EditMode/FlightCameraAndPartyMountsTests.cs"
        };

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        [Test]
        public void PerCharacterMounts_DistinctDefaults_AndIndependentAssignment()
        {
            var inventory = new InventorySystem();
            string[] unitIds = { "hero_leader", "ally_1", "ally_2", "ally_3", "ally_4" };

            var resolvedDefaults = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < unitIds.Length; i++)
            {
                string mountId = PartyMountAssignmentRules.ResolveMountIdForUnit(
                    inventory,
                    unitIds[i],
                    i,
                    MountCatalog.DefaultStarterMountId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(mountId), "Resolved mount ID must not be empty for index " + i);
                Assert.IsNotNull(MountCatalog.Get(mountId), "Resolved mount ID must exist in MountCatalog: " + mountId);
                Assert.IsTrue(resolvedDefaults.Add(mountId),
                    "Leader and 4 companions must receive distinct default mounts; duplicate: " + mountId);
            }

            Assert.AreEqual(5, resolvedDefaults.Count, "Expected 5 distinct default mounts for a 5-unit party.");

            // Assigning a non-default leader fallback must still yield distinct companion mounts.
            const string altLeaderMount = "mount_anu_khor_lupine";
            var altDefaults = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < unitIds.Length; i++)
            {
                string mountId = PartyMountAssignmentRules.ResolveMountIdForUnit(
                    inventory,
                    unitIds[i],
                    i,
                    altLeaderMount);
                Assert.IsTrue(altDefaults.Add(mountId),
                    "Alternate leader fallback must not collide with companion defaults; duplicate: " + mountId);
            }

            Assert.AreEqual(altLeaderMount, PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[0], 0, altLeaderMount));

            string initialLeader = PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[0], 0, MountCatalog.DefaultStarterMountId);
            string initialAlly1 = PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[1], 1, MountCatalog.DefaultStarterMountId);
            string initialAlly3 = PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[3], 3, MountCatalog.DefaultStarterMountId);
            string initialAlly4 = PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[4], 4, MountCatalog.DefaultStarterMountId);

            // Assign ally_2 independently without touching the legacy leader field or other units.
            inventory.EquippedMountId = initialLeader;
            Assert.IsTrue(PartyMountAssignmentRules.AssignMountToUnit(
                inventory, "ally_2", "mount_nebula_pegasus", syncLegacyLeaderField: false));
            Assert.AreEqual("mount_nebula_pegasus", inventory.GetUnitEquippedMountId("ally_2"));
            Assert.AreEqual("mount_nebula_pegasus", inventory.GetUnitEquippedMountId("ALLY_2"));
            Assert.AreEqual("mount_nebula_pegasus", PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, "ally_2", 2, MountCatalog.DefaultStarterMountId));
            Assert.AreEqual(initialLeader, inventory.EquippedMountId,
                "syncLegacyLeaderField=false must not modify InventorySystem.EquippedMountId.");
            Assert.AreEqual(initialLeader, PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[0], 0, MountCatalog.DefaultStarterMountId));
            Assert.AreEqual(initialAlly1, PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[1], 1, MountCatalog.DefaultStarterMountId));
            Assert.AreEqual(initialAlly3, PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[3], 3, MountCatalog.DefaultStarterMountId));
            Assert.AreEqual(initialAlly4, PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, unitIds[4], 4, MountCatalog.DefaultStarterMountId));

            // Reassigning the same unit must overwrite in place without duplicating entries.
            int countBeforeReassign = inventory.EquippedMountsByUnit.Count;
            Assert.IsTrue(PartyMountAssignmentRules.AssignMountToUnit(
                inventory, "ally_2", "mount_anu_draco_seraph", syncLegacyLeaderField: false));
            Assert.AreEqual(countBeforeReassign, inventory.EquippedMountsByUnit.Count,
                "Reassigning a unit must update its existing UnitMountAssignment entry.");
            Assert.AreEqual("mount_anu_draco_seraph", inventory.GetUnitEquippedMountId("ally_2"));

            // Direct SetUnitEquippedMountId / GetUnitEquippedMountId trims whitespace and stays isolated.
            inventory.SetUnitEquippedMountId("  ally_3  ", "  mount_anu_solaris_skiff  ");
            Assert.AreEqual("mount_anu_solaris_skiff", inventory.GetUnitEquippedMountId("ally_3"));
            Assert.AreEqual("mount_anu_draco_seraph", inventory.GetUnitEquippedMountId("ally_2"));

            // Assigning with syncLegacyLeaderField=true updates both per-unit storage and EquippedMountId.
            Assert.IsTrue(PartyMountAssignmentRules.AssignMountToUnit(
                inventory, "hero_leader", "mount_anu_solaris_skiff", syncLegacyLeaderField: true));
            Assert.AreEqual("mount_anu_solaris_skiff", inventory.EquippedMountId);
            Assert.AreEqual("mount_anu_solaris_skiff", inventory.GetUnitEquippedMountId("hero_leader"));
            Assert.AreEqual("mount_anu_solaris_skiff", PartyMountAssignmentRules.ResolveMountIdForUnit(
                inventory, "hero_leader", 0, MountCatalog.DefaultStarterMountId));

            // Invalid or null inputs must return false and leave stored assignments intact.
            Assert.IsFalse(PartyMountAssignmentRules.AssignMountToUnit(null, "ally_1", MountCatalog.DefaultStarterMountId));
            Assert.IsFalse(PartyMountAssignmentRules.AssignMountToUnit(inventory, null, MountCatalog.DefaultStarterMountId));
            Assert.IsFalse(PartyMountAssignmentRules.AssignMountToUnit(inventory, "", MountCatalog.DefaultStarterMountId));
            Assert.IsFalse(PartyMountAssignmentRules.AssignMountToUnit(inventory, "   ", MountCatalog.DefaultStarterMountId));
            Assert.IsFalse(PartyMountAssignmentRules.AssignMountToUnit(inventory, "ally_1", null));
            Assert.IsFalse(PartyMountAssignmentRules.AssignMountToUnit(inventory, "ally_1", ""));
            Assert.IsFalse(PartyMountAssignmentRules.AssignMountToUnit(inventory, "ally_1", "mount_invalid_id"));

            Assert.AreEqual("mount_anu_draco_seraph", inventory.GetUnitEquippedMountId("ally_2"));
            Assert.AreEqual("mount_anu_solaris_skiff", inventory.EquippedMountId);

            // Null EquippedMountsByUnit list must be handled safely.
            var nullListInventory = new InventorySystem { EquippedMountsByUnit = null };
            Assert.AreEqual(string.Empty, nullListInventory.GetUnitEquippedMountId("ally_1"));
            nullListInventory.SetUnitEquippedMountId("ally_1", "mount_nebula_pegasus");
            Assert.AreEqual("mount_nebula_pegasus", nullListInventory.GetUnitEquippedMountId("ally_1"));
        }

        [Test]
        public void FlightCameraLift_FollowsAltitudeSmoothly_AndHandlesInvalidInputs()
        {
            Assert.AreEqual(0f, PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(
                isMounted: false, 0.55f, 0.55f, 1.2f, 0f), 1e-5f);
            Assert.AreEqual(0f, PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(
                isMounted: false, 6.5f, 0.55f, 1.6f, 1f), 1e-5f);
            Assert.AreEqual(0f, PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(
                isMounted: false, float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.NaN), 1e-5f);

            float groundHoverLift = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(
                isMounted: true,
                currentHoverHeightMeters: 0.55f,
                groundHoverHeightMeters: 0.55f,
                seatLocalY: 0.87f,
                flightBlend01: 0f);
            Assert.IsTrue(IsFinite(groundHoverLift), "GroundHover lift must be finite.");
            Assert.Greater(groundHoverLift, 0f, "GroundHover lift must be > 0.");

            float flightLift = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(
                isMounted: true,
                currentHoverHeightMeters: 6.5f,
                groundHoverHeightMeters: 0.55f,
                seatLocalY: 1.45f,
                flightBlend01: 1f);
            Assert.IsTrue(IsFinite(flightLift), "Flight lift must be finite.");
            Assert.GreaterOrEqual(flightLift, 6.5f, "Flight lift must be >= 6.5f.");

            // Monotonic growth with flightBlend01 for elevated saddle.
            float[] blends = { 0f, 0.25f, 0.5f, 0.75f, 1f };
            float prev = -1f;
            for (int i = 0; i < blends.Length; i++)
            {
                float lift = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(
                    isMounted: true,
                    currentHoverHeightMeters: 2.0f,
                    groundHoverHeightMeters: 0.55f,
                    seatLocalY: 1.65f,
                    flightBlend01: blends[i]);
                Assert.IsTrue(IsFinite(lift), "Lift must be finite at blend " + blends[i]);
                if (i > 0)
                {
                    Assert.Greater(lift, prev,
                        "Lift must grow strictly monotonically with flightBlend01 when seatLocalY > 0.85f.");
                }

                prev = lift;
            }

            // Blend clamping below 0 and above 1.
            float liftZero = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, 2.0f, 0.55f, 1.65f, 0f);
            float liftNeg = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, 2.0f, 0.55f, 1.65f, -3f);
            float liftOne = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, 2.0f, 0.55f, 1.65f, 1f);
            float liftOver = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, 2.0f, 0.55f, 1.65f, 4f);
            Assert.AreEqual(liftZero, liftNeg, 1e-5f, "Negative flightBlend01 must clamp to 0.");
            Assert.AreEqual(liftOne, liftOver, 1e-5f, "flightBlend01 > 1 must clamp to 1.");

            // Negative hover height must clamp cleanly to >= 0.
            float negHover = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, -5f, 0.55f, 0.5f, 0.5f);
            Assert.AreEqual(0f, negHover, 1e-5f, "Negative hover height with low seat must return 0.");

            // NaN / Infinity safety across all parameters.
            float[] badFloats = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < badFloats.Length; i++)
            {
                float bad = badFloats[i];
                float r1 = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, bad, 0.55f, 1.2f, 0.5f);
                float r2 = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, 1.5f, bad, 1.2f, 0.5f);
                float r3 = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, 1.5f, 0.55f, bad, 0.5f);
                float r4 = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, 1.5f, 0.55f, 1.2f, bad);
                float rAll = PartyMountAssignmentRules.ComputeFlightCameraLiftMeters(true, bad, bad, bad, bad);

                Assert.IsTrue(IsFinite(r1) && r1 >= 0f, "Bad currentHoverHeight must produce finite >= 0 lift.");
                Assert.IsTrue(IsFinite(r2) && r2 >= 0f, "Bad groundHoverHeight must produce finite >= 0 lift.");
                Assert.IsTrue(IsFinite(r3) && r3 >= 0f, "Bad seatLocalY must produce finite >= 0 lift.");
                Assert.IsTrue(IsFinite(r4) && r4 >= 0f, "Bad flightBlend01 must produce finite >= 0 lift.");
                Assert.IsTrue(IsFinite(rAll) && rAll >= 0f, "All bad inputs must produce finite >= 0 lift.");
            }
        }

        [Test]
        public void CompanionFormationOffsets_KeepAllPartyCompanionsSeparatedInGroundAndFlight()
        {
            float[] yaws = { 0f, 45f, 90f, 180f, 270f };
            bool[] flightModes = { false, true };

            for (int y = 0; y < yaws.Length; y++)
            {
                float yaw = yaws[y];
                float[] groundLeaderDist = new float[4];

                for (int m = 0; m < flightModes.Length; m++)
                {
                    bool isFlight = flightModes[m];
                    string modeLabel = isFlight ? "flight" : "ground";
                    var xs = new float[4];
                    var zs = new float[4];
                    var alts = new float[4];

                    for (int idx = 0; idx < 4; idx++)
                    {
                        PartyMountAssignmentRules.ComputeCompanionFormationOffset(
                            idx,
                            yaw,
                            isFlight,
                            out xs[idx],
                            out zs[idx],
                            out alts[idx]);

                        Assert.IsTrue(IsFinite(xs[idx]) && IsFinite(zs[idx]) && IsFinite(alts[idx]),
                            "Offset must be finite for yaw=" + yaw + " mode=" + modeLabel + " idx=" + idx);

                        float distFromLeader = (float)Math.Sqrt(xs[idx] * xs[idx] + zs[idx] * zs[idx]);
                        Assert.GreaterOrEqual(distFromLeader, MinSeparationMeters,
                            "Companion " + idx + " too close to leader at yaw=" + yaw + " mode=" + modeLabel);

                        if (!isFlight)
                        {
                            groundLeaderDist[idx] = distFromLeader;
                            Assert.AreEqual(0f, alts[idx], 1e-5f,
                                "Ground altitudeDeltaY must be 0 for idx=" + idx);
                        }
                        else
                        {
                            Assert.Greater(distFromLeader, groundLeaderDist[idx],
                                "Flight formation should spread wider than ground for idx=" + idx + " yaw=" + yaw);
                            Assert.Greater(alts[idx], 0f,
                                "Flight altitudeDeltaY must be > 0 for idx=" + idx);
                        }
                    }

                    if (isFlight)
                    {
                        Assert.AreNotEqual(alts[0], alts[1],
                            "Left/right wing companions should have distinct flight altitudeDeltaY values.");
                    }

                    for (int a = 0; a < 4; a++)
                    {
                        for (int b = a + 1; b < 4; b++)
                        {
                            float dx = xs[a] - xs[b];
                            float dz = zs[a] - zs[b];
                            float pairDist = (float)Math.Sqrt(dx * dx + dz * dz);
                            Assert.GreaterOrEqual(pairDist, MinSeparationMeters,
                                "Companions " + a + " and " + b + " too close at yaw=" + yaw
                                + " mode=" + modeLabel + " (dist=" + pairDist.ToString("F3", CultureInfo.InvariantCulture) + ")");
                        }
                    }
                }
            }

            // Negative index and invalid yaw sanitization.
            float[] badYaws = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < badYaws.Length; i++)
            {
                PartyMountAssignmentRules.ComputeCompanionFormationOffset(
                    -5,
                    badYaws[i],
                    isFlight: true,
                    out float ox,
                    out float oz,
                    out float altY);
                Assert.IsTrue(IsFinite(ox) && IsFinite(oz) && IsFinite(altY),
                    "Invalid yaw/index must produce finite offsets.");
                float dist = (float)Math.Sqrt(ox * ox + oz * oz);
                Assert.GreaterOrEqual(dist, MinSeparationMeters,
                    "Sanitized offset must preserve safe distance from leader.");
            }
        }

        [Test]
        public void SourceGuards_FlightFollower_CompanionRig_PartyCoordinator_AndPerCharUi()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            // 1) MountFlightCameraAndVitalsFollower.cs
            string followerCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/MountFlightCameraAndVitalsFollower.cs"));
            Assert.IsTrue(Regex.IsMatch(followerCode, @"\[DefaultExecutionOrder\s*\(\s*950\s*\)\]"),
                "MountFlightCameraAndVitalsFollower.cs must declare [DefaultExecutionOrder(950)].");
            Assert.IsTrue(followerCode.Contains("\"HeroOverheadVitals\""),
                "MountFlightCameraAndVitalsFollower.cs must reference \"HeroOverheadVitals\".");
            Assert.IsTrue(Regex.IsMatch(followerCode, @"\bCurrentCameraLiftMeters\b"),
                "MountFlightCameraAndVitalsFollower.cs must reference CurrentCameraLiftMeters.");
            Assert.IsTrue(Regex.IsMatch(followerCode, @"\bTryGetRiderHeadWorldPosition\b"),
                "MountFlightCameraAndVitalsFollower.cs must reference TryGetRiderHeadWorldPosition.");

            // 2) CompanionMountRigController.cs
            string companionRigCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/CompanionMountRigController.cs"));
            Assert.IsTrue(Regex.IsMatch(companionRigCode, @"\bSyncState\b"),
                "CompanionMountRigController.cs must define/use SyncState.");
            Assert.IsTrue(Regex.IsMatch(companionRigCode, @"\bForceDismountImmediate\b"),
                "CompanionMountRigController.cs must define/use ForceDismountImmediate.");
            Assert.IsTrue(Regex.IsMatch(companionRigCode, @"\bApplyMountedHandGripIk\b"),
                "CompanionMountRigController.cs must call ApplyMountedHandGripIk.");
            Assert.IsTrue(Regex.IsMatch(companionRigCode, @"\bMountSeatCatalog\b"),
                "CompanionMountRigController.cs must use MountSeatCatalog.");

            // 3) PartyCompanionMountCoordinator.cs
            string coordCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/PartyCompanionMountCoordinator.cs"));
            Assert.IsTrue(Regex.IsMatch(coordCode, @"\bSyncNow\b"),
                "PartyCompanionMountCoordinator.cs must define SyncNow.");
            Assert.IsTrue(Regex.IsMatch(coordCode, @"\bPartyMountAssignmentRules\.ResolveMountIdForUnit\b"),
                "PartyCompanionMountCoordinator.cs must call PartyMountAssignmentRules.ResolveMountIdForUnit.");
            Assert.IsTrue(Regex.IsMatch(coordCode, @"\bComputeCompanionFormationOffset\b"),
                "PartyCompanionMountCoordinator.cs must call ComputeCompanionFormationOffset.");

            // 4) HeroMountRigController.cs
            string heroRigCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/HeroMountRigController.cs"));
            Assert.IsTrue(Regex.IsMatch(heroRigCode, @"\bCurrentCameraLiftMeters\b"),
                "HeroMountRigController.cs must expose CurrentCameraLiftMeters.");
            Assert.IsTrue(Regex.IsMatch(heroRigCode, @"\bTryGetRiderHeadWorldPosition\b"),
                "HeroMountRigController.cs must expose TryGetRiderHeadWorldPosition.");
            Assert.IsTrue(Regex.IsMatch(heroRigCode, @"\bEquipForUnit\b"),
                "HeroMountRigController.cs must expose EquipForUnit.");
            Assert.IsTrue(Regex.IsMatch(heroRigCode, @"\bMountFlightCameraAndVitalsFollower\b"),
                "HeroMountRigController.cs must attach/reference MountFlightCameraAndVitalsFollower.");
            Assert.IsTrue(Regex.IsMatch(heroRigCode, @"\bPartyCompanionMountCoordinator\b"),
                "HeroMountRigController.cs must attach/reference PartyCompanionMountCoordinator.");

            // 5) MountShowcasePanel.cs & MountHudOverlay.cs
            string showcaseCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/UI/MountShowcasePanel.cs"));
            Assert.IsTrue(Regex.IsMatch(showcaseCode, @"\bPartyMountAssignmentRules\b"),
                "MountShowcasePanel.cs must use PartyMountAssignmentRules.");
            Assert.IsTrue(Regex.IsMatch(showcaseCode, @"\bEquipForUnit\b"),
                "MountShowcasePanel.cs must call EquipForUnit.");

            string hudCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Presentation/Mounts/MountHudOverlay.cs"));
            Assert.IsTrue(Regex.IsMatch(hudCode, @"\bPartyMountAssignmentRules\b"),
                "MountHudOverlay.cs must use PartyMountAssignmentRules.");
            Assert.IsTrue(Regex.IsMatch(hudCode, @"\bEquipForUnit\b"),
                "MountHudOverlay.cs must call EquipForUnit.");

            // 6) InventorySystem.cs
            string inventoryCode = StripCSharpComments(
                ReadAssetText(assetsRoot, "Scripts/Core/Items/InventorySystem.cs"));
            Assert.IsTrue(Regex.IsMatch(inventoryCode, @"\bEquippedMountsByUnit\b"),
                "InventorySystem.cs must declare EquippedMountsByUnit.");
            Assert.IsTrue(Regex.IsMatch(inventoryCode, @"\bGetUnitEquippedMountId\b"),
                "InventorySystem.cs must declare GetUnitEquippedMountId.");
            Assert.IsTrue(Regex.IsMatch(inventoryCode, @"\bSetUnitEquippedMountId\b"),
                "InventorySystem.cs must declare SetUnitEquippedMountId.");

            // 7) Pure LF, trailing LF, and zero forbidden Unicode glyphs across all guarded files
            var hygieneViolations = new List<string>();
            for (int i = 0; i < GuardedSourceRelativePaths.Length; i++)
            {
                string rel = GuardedSourceRelativePaths[i];
                string fullPath = ResolveAssetPath(assetsRoot, rel);
                Assert.IsTrue(File.Exists(fullPath), "Expected guarded file missing: " + fullPath);

                byte[] bytes = File.ReadAllBytes(fullPath);
                int crCount = 0;
                for (int b = 0; b < bytes.Length; b++)
                {
                    if (bytes[b] == (byte)'\r')
                    {
                        crCount++;
                    }
                }

                if (crCount > 0)
                {
                    hygieneViolations.Add(rel + ": contains " + crCount + " CR bytes (must be pure LF).");
                }

                if (bytes.Length == 0 || bytes[bytes.Length - 1] != (byte)'\n')
                {
                    hygieneViolations.Add(rel + ": missing trailing LF newline.");
                }

                List<string> glyphHits = ScanFileForForbiddenUnicodeAndEscapes(fullPath);
                for (int g = 0; g < glyphHits.Count; g++)
                {
                    hygieneViolations.Add(rel + ": forbidden glyph " + glyphHits[g]);
                }
            }

            Assert.IsEmpty(hygieneViolations,
                "Flight camera and party mount source hygiene checks failed:\n" + string.Join("\n", hygieneViolations));
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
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
                    {
                        return candidate;
                    }

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    {
                        return direct;
                    }

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets directory from cwd or base directory.");
            return string.Empty;
        }

        private static string ResolveAssetPath(string assetsRoot, string relativeWithForwardSlashes)
        {
            return Path.Combine(assetsRoot, relativeWithForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetText(string assetsRoot, string relativeWithForwardSlashes)
        {
            string fullPath = ResolveAssetPath(assetsRoot, relativeWithForwardSlashes);
            Assert.IsTrue(File.Exists(fullPath), "Expected file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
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
                    while (i < len && source[i] != '\n')
                    {
                        i++;
                    }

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

                        if (source[i] == '\n')
                        {
                            sb.Append('\n');
                        }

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
                            if (source[i] == '"')
                            {
                                i++;
                                break;
                            }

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
                            if (source[i] == '"')
                            {
                                i++;
                                break;
                            }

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
                        if (source[i] == '\'')
                        {
                            i++;
                            break;
                        }

                        i++;
                    }

                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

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
                    return "U+" + cp.ToString("X4", CultureInfo.InvariantCulture);
                }
            }

            return null;
        }

        private static List<string> ScanFileForForbiddenUnicodeAndEscapes(string fullPath)
        {
            var violations = new List<string>();
            string fileName = Path.GetFileName(fullPath);
            string raw = File.ReadAllText(fullPath, Encoding.UTF8);
            string[] rawLines = raw.Split('\n');

            for (int lineIdx = 0; lineIdx < rawLines.Length; lineIdx++)
            {
                string directHit = FindFirstForbiddenGlyph(rawLines[lineIdx]);
                if (directHit != null)
                {
                    violations.Add(fileName + ":" + (lineIdx + 1) + " " + directHit);
                }
            }

            string codeNoComments = StripCSharpComments(raw);
            string[] lines = codeNoComments.Split('\n');
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                int i = 0;
                int len = line.Length;
                while (i < len)
                {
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
                                if (line[j] == '\\') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }

                            j++;
                        }

                        if (!isVerbatim && j > i + 1)
                        {
                            string body = line.Substring(i + 1, Math.Max(0, j - i - 2));
                            foreach (Match m in UnicodeEscapeRx.Matches(body))
                            {
                                string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                                int cp = Convert.ToInt32(hex, 16);
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add(fileName + ":" + (lineIdx + 1) + " escape U+" + cp.ToString("X4", CultureInfo.InvariantCulture));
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
    }
}
