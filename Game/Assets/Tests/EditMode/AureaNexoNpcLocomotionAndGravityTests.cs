using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AureaNexoNpcLocomotionAndGravityTests
    {
        private const float Deg2Rad = (float)(Math.PI / 180.0);

        [Test]
        public void AllNineCitizenArchetypes_HaveNonFrozenArmsAndRelaxedDrop()
        {
            Assert.AreEqual(9, AureaNexoCrowdRules.Archetypes.Length,
                "Expected all 9 unique Aurea-Nexo citizen archetypes (5 kids + 4 adults).");

            for (int i = 0; i < AureaNexoCrowdRules.Archetypes.Length; i++)
            {
                var arch = AureaNexoCrowdRules.Archetypes[i];
                Assert.IsNotNull(arch, $"Archetype at index {i} is null.");
                Assert.GreaterOrEqual(arch.ArmSwingScale, 0.65f,
                    $"Citizen '{arch.AssetFileName}' has frozen/stiff arms (ArmSwingScale={arch.ArmSwingScale:0.00}, expected >= 0.65).");
                Assert.GreaterOrEqual(arch.ArmRestDropDeg, 10f,
                    $"Citizen '{arch.AssetFileName}' lacks relaxed arm drop (ArmRestDropDeg={arch.ArmRestDropDeg:0.0}, expected >= 10).");
            }
        }

        [Test]
        public void FloorSampler_DiagonalCorridorsAndBridges_HaveNoSuddenCliffs()
        {
            const float step = 0.5f;
            const float maxAllowedStepDeltaY = 0.35f;

            // 4 diagonal corridors (r=40..100) catching the +2.0m inner-ring / diagonal-district spike.
            float[] diagDegs = { 45f, 135f, 225f, 315f };
            for (int i = 0; i < diagDegs.Length; i++)
            {
                float rad = diagDegs[i] * Deg2Rad;
                AssertNoCliffsAlongRay(
                    $"Diagonal_{diagDegs[i]:0}deg",
                    0f, 0f,
                    (float)Math.Cos(rad), (float)Math.Sin(rad),
                    40f, 100f, step, maxAllowedStepDeltaY, requireAllWalkable: true);
            }

            // 4 cardinal bridge corridors (r=40..100).
            AssertNoCliffsAlongRay("EastBridge", 0f, 0f, 1f, 0f, 40f, 100f, step, maxAllowedStepDeltaY, requireAllWalkable: true);
            AssertNoCliffsAlongRay("WestBridge", 0f, 0f, -1f, 0f, 40f, 100f, step, maxAllowedStepDeltaY, requireAllWalkable: true);
            AssertNoCliffsAlongRay("NorthBridge", 0f, 0f, 0f, 1f, 40f, 100f, step, maxAllowedStepDeltaY, requireAllWalkable: true);
            AssertNoCliffsAlongRay("SouthBridge", 0f, 0f, 0f, -1f, 40f, 100f, step, maxAllowedStepDeltaY, requireAllWalkable: true);

            // District terrace / plinth / outer ramp transitions catching 0.80m, 1.02m, 0.55m, 1.50m, 0.575m cliffs.
            AssertNoCliffsAlongRay("EastEmporiumTerrace_Z12", 0f, 12f, 1f, 0f, 85f, 118f, step, maxAllowedStepDeltaY, requireAllWalkable: false);
            AssertNoCliffsAlongRay("WestOuterRing_Z0", 0f, 0f, -1f, 0f, 126f, 155f, step, maxAllowedStepDeltaY, requireAllWalkable: false);
            AssertNoCliffsAlongRay("NorthCitadelPlinth_X12", 12f, 0f, 0f, 1f, 100f, 160f, step, maxAllowedStepDeltaY, requireAllWalkable: false);
            AssertNoCliffsAlongRay("NorthOuterRamp_X0", 0f, 0f, 0f, 1f, 148f, 172f, step, maxAllowedStepDeltaY, requireAllWalkable: true);
            AssertNoCliffsAlongRay("SouthDaisAndOuterRamp_X0", 0f, 0f, 0f, -1f, 100f, 172f, step, maxAllowedStepDeltaY, requireAllWalkable: true);

            // Residential quarter to outer circular ring edge at 22.5 deg (r=158..168).
            float resRad = 22.5f * Deg2Rad;
            AssertNoCliffsAlongRay(
                "ResidentialOuterRingEdge_22_5deg",
                0f, 0f,
                (float)Math.Cos(resRad), (float)Math.Sin(resRad),
                158f, 168f, step, maxAllowedStepDeltaY, requireAllWalkable: true);
        }

        [Test]
        public void ObstaclePushOut_ClearsCheckpointDiscPlantersAndBenches()
        {
            var obstacles = AureaNexoWorldData.GetWalkableObstacleCircles();
            Assert.IsNotNull(obstacles, "GetWalkableObstacleCircles() returned null.");
            Assert.Greater(obstacles.Count, 0, "GetWalkableObstacleCircles() must not be empty.");

            var byId = new Dictionary<string, WalkableObstacleCircle>(StringComparer.OrdinalIgnoreCase);
            WalkableObstacleCircle? anyBench = null;

            for (int i = 0; i < obstacles.Count; i++)
            {
                var ob = obstacles[i];
                Assert.Greater(ob.Radius, 0f, $"Obstacle '{ob.SlotId}' has non-positive radius.");
                if (!string.IsNullOrEmpty(ob.SlotId) && !byId.ContainsKey(ob.SlotId))
                    byId[ob.SlotId] = ob;
                if (!anyBench.HasValue && ob.SlotId != null && ob.SlotId.IndexOf("Bench", StringComparison.OrdinalIgnoreCase) >= 0)
                    anyBench = ob;
            }

            Assert.IsTrue(byId.ContainsKey("Tech_AureaNexo_Checkpoint_Disc"),
                "Obstacle list must include Tech_AureaNexo_Checkpoint_Disc.");
            Assert.IsTrue(byId.ContainsKey("Prop_Plaza_Planter_05"),
                "Obstacle list must include Prop_Plaza_Planter_05.");
            Assert.IsTrue(byId.ContainsKey("Prop_Plaza_Planter_06"),
                "Obstacle list must include Prop_Plaza_Planter_06.");
            Assert.IsTrue(anyBench.HasValue,
                "Obstacle list must include at least one bench.");

            const float actorRadius = 0.44f;
            var targets = new List<WalkableObstacleCircle>
            {
                byId["Tech_AureaNexo_Checkpoint_Disc"],
                byId["Prop_Plaza_Planter_05"],
                byId["Prop_Plaza_Planter_06"],
                anyBench.Value
            };

            for (int i = 0; i < targets.Count; i++)
            {
                var ob = targets[i];
                float minExpected = ob.Radius + actorRadius - 0.02f;

                float px = ob.X + 0.05f;
                float pz = ob.Z + 0.05f;
                bool pushed = AureaNexoWorldData.ResolveObstaclePushOutXZ(ref px, ref pz, ob.Y, actorRadius);
                Assert.IsTrue(pushed, $"Expected ResolveObstaclePushOutXZ to push actor out of '{ob.SlotId}'.");
                Assert.IsFalse(float.IsNaN(px) || float.IsNaN(pz), $"NaN output when pushing out of '{ob.SlotId}'.");
                float dist = Distance(px, pz, ob.X, ob.Z);
                Assert.GreaterOrEqual(dist, minExpected,
                    $"Actor was not pushed far enough out of '{ob.SlotId}' (dist={dist:0.000}, min={minExpected:0.000}).");

                // Exact-center degenerate distance check.
                float cx = ob.X;
                float cz = ob.Z;
                bool pushedCenter = AureaNexoWorldData.ResolveObstaclePushOutXZ(ref cx, ref cz, ob.Y, actorRadius);
                Assert.IsTrue(pushedCenter, $"Expected push-out from exact center of '{ob.SlotId}'.");
                Assert.IsFalse(float.IsNaN(cx) || float.IsNaN(cz), $"NaN output from center of '{ob.SlotId}'.");
                float centerDist = Distance(cx, cz, ob.X, ob.Z);
                Assert.GreaterOrEqual(centerDist, minExpected,
                    $"Center push-out failed to clear '{ob.SlotId}' (dist={centerDist:0.000}, min={minExpected:0.000}).");
            }

            // Vertical separation guard: actor 10m above checkpoint disc must not be pushed.
            var disc = byId["Tech_AureaNexo_Checkpoint_Disc"];
            float highX = disc.X;
            float highZ = disc.Z;
            bool pushedHigh = AureaNexoWorldData.ResolveObstaclePushOutXZ(ref highX, ref highZ, disc.Y + 10f, actorRadius);
            Assert.IsFalse(pushedHigh, "Actors far above/below an obstacle's floor Y must not be pushed.");
        }

        [Test]
        public void CrowdSimulation_300Seconds_ZeroVerticalTeleportSnaps_ZeroCheckpointClips()
        {
            var nodes = AureaNexoCrowdRules.BuildWaypointGraph();
            var agents = AureaNexoCrowdRules.CreateAgents();
            Assert.GreaterOrEqual(agents.Count, 18, "Expected at least 18 crowd agents.");

            int count = agents.Count;
            var startX = new float[count];
            var startZ = new float[count];
            var prevY = new float[count];
            var prevSpeaking = new bool[count];
            for (int i = 0; i < count; i++)
            {
                startX[i] = agents[i].X;
                startZ[i] = agents[i].Z;
                prevY[i] = agents[i].Y;
                prevSpeaking[i] = agents[i].IsSpeaking;
            }

            int nonWalkableCount = 0;
            string firstNonWalkable = "";
            int verticalSnapCount = 0;
            float worstSnap = 0f;
            string worstSnapDetail = "";
            int checkpointClipCount = 0;
            string firstCheckpointClip = "";
            int speakerFlips = 0;

            const float dt = 0.05f;
            const int totalTicks = 6000;
            float simTime = 0f;

            for (int tick = 0; tick < totalTicks; tick++)
            {
                simTime += dt;
                AureaNexoCrowdRules.StepSimulation(agents, nodes, dt, simTime, hasHero: true, 0f, 0f, -24f);

                for (int i = 0; i < count; i++)
                {
                    var ag = agents[i];

                    if (ag.IsSpeaking != prevSpeaking[i])
                    {
                        speakerFlips++;
                        prevSpeaking[i] = ag.IsSpeaking;
                    }

                    AureaNexoWorldData.SampleWalkableFloorY(ag.X, ag.Z, out bool walkable);
                    if (!walkable)
                    {
                        nonWalkableCount++;
                        if (firstNonWalkable.Length == 0)
                            firstNonWalkable = $"tick={tick} agent={i} ({ag.Spec.CitizenId}) pos=({ag.X:0.00},{ag.Y:0.00},{ag.Z:0.00})";
                    }

                    float dy = Math.Abs(ag.Y - prevY[i]);
                    if (dy > 0.25f)
                    {
                        verticalSnapCount++;
                        if (dy > worstSnap)
                        {
                            worstSnap = dy;
                            worstSnapDetail = $"tick={tick} agent={i} ({ag.Spec.CitizenId}) dy={dy:0.000} ({prevY[i]:0.00}->{ag.Y:0.00}) at ({ag.X:0.00},{ag.Z:0.00})";
                        }
                    }
                    prevY[i] = ag.Y;

                    if (Math.Abs(ag.Y) < 2.0f && Distance(ag.X, ag.Z, 0f, -17.5f) < 1.6f)
                    {
                        checkpointClipCount++;
                        if (firstCheckpointClip.Length == 0)
                            firstCheckpointClip = $"tick={tick} agent={i} ({ag.Spec.CitizenId}) pos=({ag.X:0.00},{ag.Y:0.00},{ag.Z:0.00})";
                    }
                }
            }

            Assert.AreEqual(0, nonWalkableCount,
                $"Crowd stepped onto non-walkable terrain {nonWalkableCount} times; first: {firstNonWalkable}");
            Assert.AreEqual(0, verticalSnapCount,
                $"Crowd suffered {verticalSnapCount} single-tick vertical snaps > 0.25m; worst: {worstSnapDetail}");
            Assert.AreEqual(0, checkpointClipCount,
                $"Crowd clipped inside Tech_AureaNexo_Checkpoint_Disc (0,-17.5,r=1.6m) on {checkpointClipCount} ticks; first: {firstCheckpointClip}");
            Assert.GreaterOrEqual(speakerFlips, 20,
                $"Expected at least 20 speaker flips across 300s simulation (got {speakerFlips}).");

            int movedOver3m = 0;
            for (int i = 0; i < count; i++)
            {
                if (Distance(agents[i].X, agents[i].Z, startX[i], startZ[i]) > 3.0f)
                    movedOver3m++;
            }
            Assert.GreaterOrEqual(movedOver3m, 14,
                $"Expected at least 14 agents to travel > 3.0m over 300s (got {movedOver3m}).");
        }

        [Test]
        public void RuntimeAndDriver_SourceGuards_VelocityGravityStaticNpcDriverAndLighting()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string anDir = Path.Combine(assetsRoot, "Scripts", "Presentation", "AureaNexo");
            string worldDir = Path.Combine(assetsRoot, "Scripts", "Core", "World");

            string runtimePath = Path.Combine(anDir, "AureaNexoRuntimeController.cs");
            string interiorsPath = Path.Combine(anDir, "AureaNexoRuntimeController.Interiors.cs");
            string dialoguePath = Path.Combine(anDir, "AureaNexoRuntimeController.NpcDialogue.cs");
            string unifiedHudPath = Path.Combine(anDir, "AureaNexoRuntimeController.UnifiedHud.cs");
            string slotLoaderPath = Path.Combine(anDir, "AureaNexoAssetSlotLoader.cs");
            string crowdCtrlPath = Path.Combine(anDir, "AureaNexoCrowdController.cs");
            string driverPath = Path.Combine(anDir, "AureaNexoStaticNpcLivingDriver.cs");
            string worldDataPath = Path.Combine(worldDir, "AureaNexoWorldData.cs");
            string crowdRulesPath = Path.Combine(worldDir, "AureaNexoCrowdRules.cs");
            string selfTestPath = Path.Combine(assetsRoot, "Tests", "EditMode", "AureaNexoNpcLocomotionAndGravityTests.cs");

            // AureaNexoRuntimeController.cs guards
            string runtimeRaw = File.ReadAllText(runtimePath);
            string runtimeCode = StripCSharpComments(runtimeRaw);
            Assert.IsTrue(
                Regex.IsMatch(runtimeCode, @"DriveExplorationAnimation\s*\(") &&
                (runtimeCode.Contains("worldDelta.x / dt") || Regex.IsMatch(runtimeCode, @"horizVel\s*=.*?/\s*dt", RegexOptions.Singleline)),
                "AureaNexoRuntimeController.cs must pass velocity (worldDelta / dt) to DriveExplorationAnimation.");
            StringAssert.Contains("ResolveObstaclePushOutXZ", runtimeCode,
                "AureaNexoRuntimeController.cs must call ResolveObstaclePushOutXZ.");

            string teleportBody = ExtractMethodBody(runtimeCode, "TeleportToDistrict");
            Assert.IsNotEmpty(teleportBody, "Could not locate TeleportToDistrict method body in AureaNexoRuntimeController.cs.");
            StringAssert.Contains("NotifyHeroTeleported", teleportBody,
                "TeleportToDistrict must notify pet controller of teleport.");
            Assert.IsTrue(
                teleportBody.Contains("_smartCamDist") || teleportBody.Contains("_smartPitchLiftDeg") || teleportBody.Contains("_smartYawOffsetDeg") || teleportBody.Contains("RestoreAll"),
                "TeleportToDistrict must reset smart camera / occluder state.");
            StringAssert.Contains("RefreshWorldDropsGroundAnchor", teleportBody,
                "TeleportToDistrict must refresh world drops ground anchor.");

            StringAssert.Contains("Fill_AureaNexo_MoonSilver", runtimeCode,
                "AureaNexoRuntimeController.cs must add shadowless fill light Fill_AureaNexo_MoonSilver.");
            StringAssert.Contains("LightShadows.None", runtimeCode,
                "Fill_AureaNexo_MoonSilver must be shadowless (LightShadows.None).");
            StringAssert.Contains("void OnDisable(", runtimeCode,
                "AureaNexoRuntimeController.cs must preserve OnDisable.");
            StringAssert.Contains("void OnDestroy(", runtimeCode,
                "AureaNexoRuntimeController.cs must preserve OnDestroy.");
            StringAssert.DoesNotContain("Physics.CheckCapsule", runtimeCode,
                "AureaNexoRuntimeController.cs must not use Physics.CheckCapsule.");

            // AureaNexoStaticNpcLivingDriver.cs guards
            Assert.IsTrue(File.Exists(driverPath), "AureaNexoStaticNpcLivingDriver.cs must exist.");
            Assert.IsTrue(File.Exists(driverPath + ".meta"), "AureaNexoStaticNpcLivingDriver.cs.meta must exist.");
            string driverRaw = File.ReadAllText(driverPath);
            string driverCode = StripCSharpComments(driverRaw);
            StringAssert.Contains("ResolvePersonality", driverCode, "Static NPC driver must expose ResolvePersonality.");
            StringAssert.Contains("Attach(", driverCode, "Static NPC driver must expose Attach.");
            StringAssert.Contains("SetHeroTarget(", driverCode, "Static NPC driver must expose SetHeroTarget.");
            StringAssert.Contains("SetTalking(", driverCode, "Static NPC driver must expose SetTalking.");
            StringAssert.Contains("TriggerGreetingPulse(", driverCode, "Static NPC driver must expose TriggerGreetingPulse.");
            Assert.IsFalse(Regex.IsMatch(driverCode, @"localRotation\s*\*="),
                "AureaNexoStaticNpcLivingDriver.cs must never drift via localRotation *=.");
            StringAssert.DoesNotContain("CreatePrimitive", driverCode,
                "AureaNexoStaticNpcLivingDriver.cs must not call CreatePrimitive.");

            // AureaNexoAssetSlotLoader.cs guards
            string slotLoaderRaw = File.ReadAllText(slotLoaderPath);
            string slotLoaderCode = StripCSharpComments(slotLoaderRaw);
            StringAssert.Contains("AureaNexoStaticNpcLivingDriver", slotLoaderCode,
                "AureaNexoAssetSlotLoader.cs must attach AureaNexoStaticNpcLivingDriver.");
            StringAssert.Contains("Attach(", slotLoaderCode,
                "AureaNexoAssetSlotLoader.cs must invoke Attach for exterior NPCs.");
            StringAssert.Contains("\"_METALLICGLOSSMAP\"", slotLoaderCode,
                "AureaNexoAssetSlotLoader.cs must enable \"_METALLICGLOSSMAP\" for Standard shader fallback.");

            // AureaNexoRuntimeController.Interiors.cs guards
            string interiorsRaw = File.ReadAllText(interiorsPath);
            string interiorsCode = StripCSharpComments(interiorsRaw);
            StringAssert.Contains("AureaNexoStaticNpcLivingDriver", interiorsCode,
                "AureaNexoRuntimeController.Interiors.cs must wire AureaNexoStaticNpcLivingDriver.");
            StringAssert.Contains("SetHeroTarget(", interiorsCode,
                "AureaNexoRuntimeController.Interiors.cs must bind hero target on interior NPC drivers.");
            StringAssert.Contains("SetTalking(", interiorsCode,
                "AureaNexoRuntimeController.Interiors.cs must clear talking state on interior NPC drivers.");
            StringAssert.Contains("TriggerGreetingPulse(", interiorsCode,
                "AureaNexoRuntimeController.Interiors.cs must trigger greeting pulse on interaction.");

            // AureaNexoRuntimeController.NpcDialogue.cs guards
            string dialogueRaw = File.ReadAllText(dialoguePath);
            string dialogueCode = StripCSharpComments(dialogueRaw);
            StringAssert.Contains("AureaNexoStaticNpcLivingDriver", dialogueCode,
                "AureaNexoRuntimeController.NpcDialogue.cs must wire AureaNexoStaticNpcLivingDriver.");
            StringAssert.Contains("SetHeroTarget(", dialogueCode,
                "AureaNexoRuntimeController.NpcDialogue.cs must bind hero target on dialogue open.");
            StringAssert.Contains("SetTalking(", dialogueCode,
                "AureaNexoRuntimeController.NpcDialogue.cs must call SetTalking on dialogue open/close.");
            StringAssert.Contains("TriggerGreetingPulse(", dialogueCode,
                "AureaNexoRuntimeController.NpcDialogue.cs must call TriggerGreetingPulse on dialogue lines.");

            // AureaNexoCrowdController.cs guards
            string crowdCtrlRaw = File.ReadAllText(crowdCtrlPath);
            string crowdCtrlCode = StripCSharpComments(crowdCtrlRaw);
            string initBody = ExtractMethodBody(crowdCtrlCode, "Initialize");
            Assert.IsNotEmpty(initBody, "Could not locate Initialize method body in AureaNexoCrowdController.cs.");
            Assert.IsTrue(
                initBody.Contains("1f") ||
                (Regex.IsMatch(initBody, @"UpdatePose\s*\([^;]*,\s*true\s*\)") &&
                 crowdCtrlCode.Contains("snapBlend ? 1f")),
                "AureaNexoCrowdController.Initialize must snap initial pose blends cleanly to 1f.");
            StringAssert.Contains("ValidBoneCount", crowdCtrlCode,
                "AureaNexoCrowdController.cs must validate ValidBoneCount.");
            Assert.IsTrue(
                crowdCtrlCode.Contains("0.05f") &&
                (crowdCtrlRaw.IndexOf("20 Hz", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 crowdCtrlRaw.IndexOf("20Hz", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 crowdCtrlCode.Contains("1f / 20f")),
                "AureaNexoCrowdController.cs must use smooth 20 Hz (0.05f) distant update cadence.");

            // Zero forbidden Unicode across all touched/new files.
            string[] checkedFiles =
            {
                worldDataPath,
                crowdRulesPath,
                crowdCtrlPath,
                driverPath,
                slotLoaderPath,
                runtimePath,
                interiorsPath,
                dialoguePath,
                unifiedHudPath,
                selfTestPath
            };
            var violations = new List<string>();
            for (int i = 0; i < checkedFiles.Length; i++)
            {
                string path = checkedFiles[i];
                if (!File.Exists(path)) continue;
                CollectForbiddenUnicodeViolations(path, File.ReadAllText(path), violations);
            }
            Assert.IsEmpty(violations,
                "Forbidden Unicode emoji/icon glyphs found:\n" + string.Join("\n", violations));
        }

        private static void AssertNoCliffsAlongRay(
            string label,
            float originX,
            float originZ,
            float dirX,
            float dirZ,
            float rStart,
            float rEnd,
            float step,
            float maxAllowedDeltaY,
            bool requireAllWalkable)
        {
            bool hasPrev = false;
            float prevY = 0f;
            float prevR = 0f;
            int walkablePairs = 0;

            int steps = (int)Math.Round((rEnd - rStart) / step);
            for (int s = 0; s <= steps; s++)
            {
                float r = rStart + s * step;
                float x = originX + dirX * r;
                float z = originZ + dirZ * r;
                float y = AureaNexoWorldData.SampleWalkableFloorY(x, z, out bool walkable);

                if (requireAllWalkable)
                {
                    Assert.IsTrue(walkable,
                        $"[{label}] Unexpected non-walkable gap at r={r:0.0}m ({x:0.00}, {z:0.00}).");
                }

                if (walkable && hasPrev)
                {
                    walkablePairs++;
                    float dy = Math.Abs(y - prevY);
                    Assert.LessOrEqual(dy, maxAllowedDeltaY,
                        $"[{label}] Cliff detected between r={prevR:0.0}m (y={prevY:0.000}) and r={r:0.0}m (y={y:0.000}): |dy|={dy:0.000} > {maxAllowedDeltaY:0.000}.");
                }

                hasPrev = walkable;
                prevY = y;
                prevR = r;
            }

            Assert.Greater(walkablePairs, 0, $"[{label}] No adjacent walkable sample pairs were checked.");
        }

        private static float Distance(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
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

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int n = source.Length;
            while (i < n)
            {
                char c = source[i];
                if (c == '/' && i + 1 < n && source[i + 1] == '/')
                {
                    i += 2;
                    while (i < n && source[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < n && source[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }
                if (c == '"')
                {
                    bool verbatim = (i >= 1 && source[i - 1] == '@') ||
                                    (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$') || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (verbatim)
                        {
                            if (sc == '"')
                            {
                                if (i < n && source[i] == '"') { sb.Append(source[i]); i++; }
                                else break;
                            }
                        }
                        else
                        {
                            if (sc == '\\' && i < n) { sb.Append(source[i]); i++; }
                            else if (sc == '"') break;
                        }
                    }
                    continue;
                }
                if (c == '\'')
                {
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char cc = source[i];
                        sb.Append(cc);
                        i++;
                        if (cc == '\\' && i < n) { sb.Append(source[i]); i++; }
                        else if (cc == '\'') break;
                    }
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string ExtractMethodBody(string code, string methodName)
        {
            var match = Regex.Match(
                code,
                @"(?:public|private|internal|protected)\s+[^;{}=]*?\b" + Regex.Escape(methodName) + @"\s*\([^;]*?\)\s*\{",
                RegexOptions.Singleline);
            if (!match.Success)
                match = Regex.Match(code, @"\b" + Regex.Escape(methodName) + @"\s*\([^;]*?\)\s*\{", RegexOptions.Singleline);
            if (!match.Success) return "";

            int openIdx = match.Index + match.Length - 1;
            int depth = 0;
            for (int i = openIdx; i < code.Length; i++)
            {
                char c = code[i];
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(openIdx, i - openIdx + 1);
                }
            }
            return "";
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5 ||
                cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static void CollectForbiddenUnicodeViolations(string filePath, string rawSource, List<string> violations)
        {
            string fileName = Path.GetFileName(filePath);
            string[] lines = rawSource.Split('\n');
            var escapeRx = new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})");

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;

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
                        bool isVerbatim = (i >= 1 && line[i - 1] == '@') ||
                                          (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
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
                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : "";
                        for (int k = 0; k < body.Length; k++)
                        {
                            int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                ? char.ConvertToUtf32(body, k++)
                                : body[k];
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                                break;
                            }
                        }
                        if (!isVerbatim)
                        {
                            foreach (Match m in escapeRx.Matches(body))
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
        }
    }
}
