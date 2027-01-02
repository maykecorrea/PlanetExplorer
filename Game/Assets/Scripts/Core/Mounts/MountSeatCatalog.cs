using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Core.Mounts
{
    public enum MountRiderPoseKind
    {
        HoverStraddleBike = 0,
        HoverPilotDeck = 1,
        HoverPilotPod = 2,
        CreatureStraddle = 3,
        CreatureWideStraddle = 4,
        CreatureBackPerch = 5
    }

    /// <summary>
    /// Verified Blender seat anchor, rider pose angles, and reference bounds for a mount.
    /// Pure C# 9.0 with zero engine dependencies.
    /// </summary>
    public sealed class MountSeatProfile
    {
        public const float DefaultHipsToUpLegMeters = 0.06f;
        public const float DefaultThighLengthMeters = 0.39f;

        public string MountId { get; }
        public MountRiderPoseKind PoseKind { get; }
        public float SeatLocalX { get; }
        public float SeatLocalY { get; }
        public float SeatLocalZ { get; }
        public float SeatYawOffsetDegrees { get; }
        public string SaddleAnchorBoneName { get; }
        public float ExtraPelvisClearanceMeters { get; }
        public float ThighAbductionDeg { get; }
        public float ThighForwardPitchGroundDeg { get; }
        public float ThighForwardPitchFlightDeg { get; }
        public float KneeBendGroundDeg { get; }
        public float KneeBendFlightDeg { get; }
        public float AnklePitchGroundDeg { get; }
        public float AnklePitchFlightDeg { get; }
        public float SpineLeanGroundDeg { get; }
        public float SpineLeanFlightDeg { get; }
        public float ArmForwardPitchDeg { get; }
        public float ArmSpreadDeg { get; }
        public float ElbowBendDeg { get; }
        public float HandGripPitchDeg { get; }
        public float PitchFollowFactor { get; }
        public float RollFollowFactor { get; }
        public float ReferenceWidthMeters { get; }
        public float ReferenceHeightMeters { get; }
        public float ReferenceLengthMeters { get; }
        public float MaxFlankHalfWidthMeters { get; }
        public bool HasHandGripTargets { get; }
        public float HandGripLocalX { get; }
        public float HandGripLocalY { get; }
        public float HandGripLocalZ { get; }

        public MountSeatProfile(
            string mountId,
            MountRiderPoseKind poseKind,
            float seatLocalX,
            float seatLocalY,
            float seatLocalZ,
            float seatYawOffsetDegrees,
            string saddleAnchorBoneName,
            float extraPelvisClearanceMeters,
            float thighAbductionDeg,
            float thighForwardPitchGroundDeg,
            float thighForwardPitchFlightDeg,
            float kneeBendGroundDeg,
            float kneeBendFlightDeg,
            float anklePitchGroundDeg,
            float anklePitchFlightDeg,
            float spineLeanGroundDeg,
            float spineLeanFlightDeg,
            float armForwardPitchDeg,
            float armSpreadDeg,
            float elbowBendDeg,
            float handGripPitchDeg,
            float pitchFollowFactor,
            float rollFollowFactor,
            float referenceWidthMeters,
            float referenceHeightMeters,
            float referenceLengthMeters,
            float maxFlankHalfWidthMeters)
            : this(
                mountId,
                poseKind,
                seatLocalX,
                seatLocalY,
                seatLocalZ,
                seatYawOffsetDegrees,
                saddleAnchorBoneName,
                extraPelvisClearanceMeters,
                thighAbductionDeg,
                thighForwardPitchGroundDeg,
                thighForwardPitchFlightDeg,
                kneeBendGroundDeg,
                kneeBendFlightDeg,
                anklePitchGroundDeg,
                anklePitchFlightDeg,
                spineLeanGroundDeg,
                spineLeanFlightDeg,
                armForwardPitchDeg,
                armSpreadDeg,
                elbowBendDeg,
                handGripPitchDeg,
                pitchFollowFactor,
                rollFollowFactor,
                referenceWidthMeters,
                referenceHeightMeters,
                referenceLengthMeters,
                maxFlankHalfWidthMeters,
                hasHandGripTargets: false,
                handGripLocalX: 0f,
                handGripLocalY: 0f,
                handGripLocalZ: 0f)
        {
        }

        public MountSeatProfile(
            string mountId,
            MountRiderPoseKind poseKind,
            float seatLocalX,
            float seatLocalY,
            float seatLocalZ,
            float seatYawOffsetDegrees,
            string saddleAnchorBoneName,
            float extraPelvisClearanceMeters,
            float thighAbductionDeg,
            float thighForwardPitchGroundDeg,
            float thighForwardPitchFlightDeg,
            float kneeBendGroundDeg,
            float kneeBendFlightDeg,
            float anklePitchGroundDeg,
            float anklePitchFlightDeg,
            float spineLeanGroundDeg,
            float spineLeanFlightDeg,
            float armForwardPitchDeg,
            float armSpreadDeg,
            float elbowBendDeg,
            float handGripPitchDeg,
            float pitchFollowFactor,
            float rollFollowFactor,
            float referenceWidthMeters,
            float referenceHeightMeters,
            float referenceLengthMeters,
            float maxFlankHalfWidthMeters,
            bool hasHandGripTargets,
            float handGripLocalX,
            float handGripLocalY,
            float handGripLocalZ)
        {
            MountId = mountId ?? string.Empty;
            PoseKind = poseKind;
            SeatLocalX = seatLocalX;
            SeatLocalY = seatLocalY;
            SeatLocalZ = seatLocalZ;
            SeatYawOffsetDegrees = seatYawOffsetDegrees;
            SaddleAnchorBoneName = saddleAnchorBoneName ?? string.Empty;
            ExtraPelvisClearanceMeters = extraPelvisClearanceMeters;
            ThighAbductionDeg = thighAbductionDeg;
            ThighForwardPitchGroundDeg = thighForwardPitchGroundDeg;
            ThighForwardPitchFlightDeg = thighForwardPitchFlightDeg;
            KneeBendGroundDeg = kneeBendGroundDeg;
            KneeBendFlightDeg = kneeBendFlightDeg;
            AnklePitchGroundDeg = anklePitchGroundDeg;
            AnklePitchFlightDeg = anklePitchFlightDeg;
            SpineLeanGroundDeg = spineLeanGroundDeg;
            SpineLeanFlightDeg = spineLeanFlightDeg;
            ArmForwardPitchDeg = armForwardPitchDeg;
            ArmSpreadDeg = armSpreadDeg;
            ElbowBendDeg = elbowBendDeg;
            HandGripPitchDeg = handGripPitchDeg;
            PitchFollowFactor = pitchFollowFactor;
            RollFollowFactor = rollFollowFactor;
            ReferenceWidthMeters = referenceWidthMeters;
            ReferenceHeightMeters = referenceHeightMeters;
            ReferenceLengthMeters = referenceLengthMeters;
            MaxFlankHalfWidthMeters = maxFlankHalfWidthMeters;
            HasHandGripTargets = hasHandGripTargets;
            HandGripLocalX = handGripLocalX;
            HandGripLocalY = handGripLocalY;
            HandGripLocalZ = handGripLocalZ;
        }

        /// <summary>
        /// Computes target rider Hips elevation above the seat contact point.
        /// Non-finite or non-positive anatomy dimensions fall back to safe defaults (0.06m / 0.39m).
        /// </summary>
        public float ComputeTargetHipsAboveSeat(float hipsToUpLegMeters, float thighLengthMeters)
        {
            float safeHip = IsPositiveFinite(hipsToUpLegMeters) ? hipsToUpLegMeters : DefaultHipsToUpLegMeters;
            float safeThigh = IsPositiveFinite(thighLengthMeters) ? thighLengthMeters : DefaultThighLengthMeters;
            float safeExtra = IsFinite(ExtraPelvisClearanceMeters) ? ExtraPelvisClearanceMeters : 0f;
            return safeHip + 0.22f * safeThigh + safeExtra;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsPositiveFinite(float value)
        {
            return IsFinite(value) && value > 0f;
        }
    }

    /// <summary>
    /// Exact seat geometry and rider pose catalog for all 24 mounts.
    /// Every SaddleAnchorBoneName is verified against the corresponding mount FBX LimbNode hierarchy.
    /// Pure C# 9.0 with zero engine dependencies.
    /// </summary>
    public static class MountSeatCatalog
    {
        public const int ExpectedMountCount = 24;

        private static readonly MountSeatProfile[] ProfilesArray =
        {
            new MountSeatProfile(
                mountId: "mount_anu_zephyr_speeder",
                poseKind: MountRiderPoseKind.HoverStraddleBike,
                seatLocalX: 0.000f,
                seatLocalY: 0.870f,
                seatLocalZ: -0.370f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Body",
                extraPelvisClearanceMeters: 0.015f,
                thighAbductionDeg: 38f,
                thighForwardPitchGroundDeg: 48f,
                thighForwardPitchFlightDeg: 56f,
                kneeBendGroundDeg: 84f,
                kneeBendFlightDeg: 92f,
                anklePitchGroundDeg: -18f,
                anklePitchFlightDeg: -22f,
                spineLeanGroundDeg: 30f,
                spineLeanFlightDeg: 36f,
                armForwardPitchDeg: 58f,
                armSpreadDeg: 22f,
                elbowBendDeg: 32f,
                handGripPitchDeg: -22f,
                pitchFollowFactor: 0.55f,
                rollFollowFactor: 0.65f,
                referenceWidthMeters: 1.327f,
                referenceHeightMeters: 1.341f,
                referenceLengthMeters: 3.100f,
                maxFlankHalfWidthMeters: 0.242f,
                hasHandGripTargets: true,
                handGripLocalX: 0.445f,
                handGripLocalY: 1.128f,
                handGripLocalZ: 0.285f),

            new MountSeatProfile(
                mountId: "mount_anu_solaris_skiff",
                poseKind: MountRiderPoseKind.HoverPilotDeck,
                seatLocalX: 0.000f,
                seatLocalY: 0.840f,
                seatLocalZ: -0.170f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Body",
                extraPelvisClearanceMeters: 0.06f,
                thighAbductionDeg: 12f,
                thighForwardPitchGroundDeg: 78f,
                thighForwardPitchFlightDeg: 80f,
                kneeBendGroundDeg: 60f,
                kneeBendFlightDeg: 62f,
                anklePitchGroundDeg: 0f,
                anklePitchFlightDeg: 0f,
                spineLeanGroundDeg: 3f,
                spineLeanFlightDeg: 6f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 10f,
                elbowBendDeg: 34f,
                handGripPitchDeg: -6f,
                pitchFollowFactor: 0.50f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 2.121f,
                referenceHeightMeters: 1.455f,
                referenceLengthMeters: 3.794f,
                maxFlankHalfWidthMeters: 0.440f),

            new MountSeatProfile(
                mountId: "mount_void_prism_drill",
                poseKind: MountRiderPoseKind.HoverPilotPod,
                seatLocalX: 0.000f,
                seatLocalY: 1.770f,
                seatLocalZ: -0.125f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Body",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 34f,
                thighForwardPitchGroundDeg: 72f,
                thighForwardPitchFlightDeg: 76f,
                kneeBendGroundDeg: 78f,
                kneeBendFlightDeg: 84f,
                anklePitchGroundDeg: -8f,
                anklePitchFlightDeg: -10f,
                spineLeanGroundDeg: 10f,
                spineLeanFlightDeg: 14f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 12f,
                elbowBendDeg: 28f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.50f,
                rollFollowFactor: 0.60f,
                referenceWidthMeters: 2.343f,
                referenceHeightMeters: 2.956f,
                referenceLengthMeters: 3.395f,
                maxFlankHalfWidthMeters: 0.360f),

            new MountSeatProfile(
                mountId: "mount_anu_draco_seraph",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.545f,
                seatLocalZ: 0.250f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 48f,
                thighForwardPitchGroundDeg: 52f,
                thighForwardPitchFlightDeg: 58f,
                kneeBendGroundDeg: 88f,
                kneeBendFlightDeg: 94f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 13f,
                spineLeanFlightDeg: 19f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 3.677f,
                referenceHeightMeters: 2.621f,
                referenceLengthMeters: 4.194f,
                maxFlankHalfWidthMeters: 0.355f),

            new MountSeatProfile(
                mountId: "mount_anu_khor_lupine",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.616f,
                seatLocalZ: -0.050f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.02f,
                thighAbductionDeg: 42f,
                thighForwardPitchGroundDeg: 50f,
                thighForwardPitchFlightDeg: 56f,
                kneeBendGroundDeg: 96f,
                kneeBendFlightDeg: 104f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 14f,
                spineLeanFlightDeg: 20f,
                armForwardPitchDeg: 42f,
                armSpreadDeg: 14f,
                elbowBendDeg: 22f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 0.920f,
                referenceHeightMeters: 2.072f,
                referenceLengthMeters: 3.197f,
                maxFlankHalfWidthMeters: 0.341f),

            new MountSeatProfile(
                mountId: "mount_astral_siren_leviathan",
                poseKind: MountRiderPoseKind.CreatureBackPerch,
                seatLocalX: 0.080f,
                seatLocalY: 2.825f,
                seatLocalZ: -0.350f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Body",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 40f,
                thighForwardPitchGroundDeg: 56f,
                thighForwardPitchFlightDeg: 62f,
                kneeBendGroundDeg: 92f,
                kneeBendFlightDeg: 98f,
                anklePitchGroundDeg: -14f,
                anklePitchFlightDeg: -18f,
                spineLeanGroundDeg: 10f,
                spineLeanFlightDeg: 16f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 12f,
                elbowBendDeg: 26f,
                handGripPitchDeg: -8f,
                pitchFollowFactor: 0.40f,
                rollFollowFactor: 0.50f,
                referenceWidthMeters: 2.301f,
                referenceHeightMeters: 4.150f,
                referenceLengthMeters: 2.558f,
                maxFlankHalfWidthMeters: 0.240f),

            new MountSeatProfile(
                mountId: "mount_capy_serafim",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 2.092f,
                seatLocalZ: 0.200f,
                seatYawOffsetDegrees: 0f,
                // Substituted from Spine_Mid: mount_capy_serafim.fbx has LimbNode "Spine" (no Spine_Mid/Spine_Rear/Body).
                saddleAnchorBoneName: "Spine",
                extraPelvisClearanceMeters: 0.06f,
                thighAbductionDeg: 58f,
                thighForwardPitchGroundDeg: 58f,
                thighForwardPitchFlightDeg: 62f,
                kneeBendGroundDeg: 82f,
                kneeBendFlightDeg: 88f,
                anklePitchGroundDeg: -12f,
                anklePitchFlightDeg: -16f,
                spineLeanGroundDeg: 10f,
                spineLeanFlightDeg: 16f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 15f,
                elbowBendDeg: 26f,
                handGripPitchDeg: -8f,
                pitchFollowFactor: 0.40f,
                rollFollowFactor: 0.50f,
                referenceWidthMeters: 2.029f,
                referenceHeightMeters: 2.984f,
                referenceLengthMeters: 3.188f,
                maxFlankHalfWidthMeters: 0.410f),

            new MountSeatProfile(
                mountId: "mount_chrono_prism_steed",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.028f,
                seatLocalY: 2.432f,
                seatLocalZ: -0.120f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.02f,
                thighAbductionDeg: 40f,
                thighForwardPitchGroundDeg: 52f,
                thighForwardPitchFlightDeg: 58f,
                kneeBendGroundDeg: 96f,
                kneeBendFlightDeg: 102f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 12f,
                spineLeanFlightDeg: 18f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 13f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 1.083f,
                referenceHeightMeters: 3.193f,
                referenceLengthMeters: 3.071f,
                maxFlankHalfWidthMeters: 0.280f),

            new MountSeatProfile(
                mountId: "mount_cosmic_macaw",
                poseKind: MountRiderPoseKind.CreatureBackPerch,
                seatLocalX: 0.000f,
                seatLocalY: 1.160f,
                seatLocalZ: 0.200f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Body",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 42f,
                thighForwardPitchGroundDeg: 56f,
                thighForwardPitchFlightDeg: 62f,
                kneeBendGroundDeg: 94f,
                kneeBendFlightDeg: 100f,
                anklePitchGroundDeg: -14f,
                anklePitchFlightDeg: -18f,
                spineLeanGroundDeg: 11f,
                spineLeanFlightDeg: 17f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 13f,
                elbowBendDeg: 26f,
                handGripPitchDeg: -8f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 3.897f,
                referenceHeightMeters: 2.308f,
                referenceLengthMeters: 3.323f,
                maxFlankHalfWidthMeters: 0.380f),

            new MountSeatProfile(
                mountId: "mount_eclipse_strider",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.946f,
                seatLocalZ: 0.250f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.02f,
                thighAbductionDeg: 44f,
                thighForwardPitchGroundDeg: 54f,
                thighForwardPitchFlightDeg: 60f,
                kneeBendGroundDeg: 94f,
                kneeBendFlightDeg: 100f,
                anklePitchGroundDeg: -15f,
                anklePitchFlightDeg: -19f,
                spineLeanGroundDeg: 12f,
                spineLeanFlightDeg: 18f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 13f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 1.847f,
                referenceHeightMeters: 3.396f,
                referenceLengthMeters: 3.596f,
                maxFlankHalfWidthMeters: 0.320f),

            new MountSeatProfile(
                mountId: "mount_mycelium_stag",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: -0.020f,
                seatLocalY: 2.123f,
                seatLocalZ: -0.220f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.03f,
                thighAbductionDeg: 48f,
                thighForwardPitchGroundDeg: 54f,
                thighForwardPitchFlightDeg: 60f,
                kneeBendGroundDeg: 92f,
                kneeBendFlightDeg: 98f,
                anklePitchGroundDeg: -14f,
                anklePitchFlightDeg: -18f,
                spineLeanGroundDeg: 12f,
                spineLeanFlightDeg: 18f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 1.589f,
                referenceHeightMeters: 3.100f,
                referenceLengthMeters: 2.905f,
                maxFlankHalfWidthMeters: 0.372f),

            new MountSeatProfile(
                mountId: "mount_nebula_pegasus",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 2.049f,
                seatLocalZ: 0.280f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.03f,
                thighAbductionDeg: 53f,
                thighForwardPitchGroundDeg: 54f,
                thighForwardPitchFlightDeg: 60f,
                kneeBendGroundDeg: 86f,
                kneeBendFlightDeg: 92f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 12f,
                spineLeanFlightDeg: 19f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 3.008f,
                referenceHeightMeters: 3.524f,
                referenceLengthMeters: 3.697f,
                maxFlankHalfWidthMeters: 0.400f),

            new MountSeatProfile(
                mountId: "mount_solar_comet_steed",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: 0.140f,
                seatLocalY: 1.319f,
                seatLocalZ: 0.380f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Body",
                extraPelvisClearanceMeters: 0.03f,
                thighAbductionDeg: 49f,
                thighForwardPitchGroundDeg: 54f,
                thighForwardPitchFlightDeg: 60f,
                kneeBendGroundDeg: 92f,
                kneeBendFlightDeg: 98f,
                anklePitchGroundDeg: -15f,
                anklePitchFlightDeg: -19f,
                spineLeanGroundDeg: 13f,
                spineLeanFlightDeg: 19f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 1.601f,
                referenceHeightMeters: 1.675f,
                referenceLengthMeters: 3.597f,
                maxFlankHalfWidthMeters: 0.380f),

            new MountSeatProfile(
                mountId: "mount_spectral_aurora_steed",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: 0.045f,
                seatLocalY: 2.016f,
                seatLocalZ: 0.140f,
                seatYawOffsetDegrees: 0f,
                // Substituted from Spine_Mid: mount_spectral_aurora_steed.fbx has LimbNode "Spine" (no Spine_Mid/Spine_Rear/Body).
                saddleAnchorBoneName: "Spine",
                extraPelvisClearanceMeters: 0.05f,
                thighAbductionDeg: 53f,
                thighForwardPitchGroundDeg: 56f,
                thighForwardPitchFlightDeg: 62f,
                kneeBendGroundDeg: 90f,
                kneeBendFlightDeg: 96f,
                anklePitchGroundDeg: -14f,
                anklePitchFlightDeg: -18f,
                spineLeanGroundDeg: 11f,
                spineLeanFlightDeg: 17f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 1.468f,
                referenceHeightMeters: 2.960f,
                referenceLengthMeters: 3.296f,
                maxFlankHalfWidthMeters: 0.430f),

            new MountSeatProfile(
                mountId: "mount_amethyst_wyvern",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.202f,
                seatLocalZ: 0.530f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 46f,
                thighForwardPitchGroundDeg: 52f,
                thighForwardPitchFlightDeg: 58f,
                kneeBendGroundDeg: 88f,
                kneeBendFlightDeg: 94f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 13f,
                spineLeanFlightDeg: 19f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 4.200f,
                referenceHeightMeters: 2.435f,
                referenceLengthMeters: 4.074f,
                maxFlankHalfWidthMeters: 0.334f),

            new MountSeatProfile(
                mountId: "mount_crystal_rhino",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.889f,
                seatLocalZ: 0.144f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.05f,
                thighAbductionDeg: 58f,
                thighForwardPitchGroundDeg: 56f,
                thighForwardPitchFlightDeg: 62f,
                kneeBendGroundDeg: 84f,
                kneeBendFlightDeg: 90f,
                anklePitchGroundDeg: -13f,
                anklePitchFlightDeg: -17f,
                spineLeanGroundDeg: 11f,
                spineLeanFlightDeg: 17f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 15f,
                elbowBendDeg: 26f,
                handGripPitchDeg: -9f,
                pitchFollowFactor: 0.40f,
                rollFollowFactor: 0.50f,
                referenceWidthMeters: 2.166f,
                referenceHeightMeters: 2.488f,
                referenceLengthMeters: 3.500f,
                maxFlankHalfWidthMeters: 0.501f),

            new MountSeatProfile(
                mountId: "mount_abyssal_eel_serpent",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.022f,
                seatLocalZ: 0.509f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.03f,
                thighAbductionDeg: 44f,
                thighForwardPitchGroundDeg: 52f,
                thighForwardPitchFlightDeg: 58f,
                kneeBendGroundDeg: 92f,
                kneeBendFlightDeg: 98f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 13f,
                spineLeanFlightDeg: 19f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 1.920f,
                referenceHeightMeters: 1.577f,
                referenceLengthMeters: 4.300f,
                maxFlankHalfWidthMeters: 0.336f),

            new MountSeatProfile(
                mountId: "mount_celestial_quadwing_dragon",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.204f,
                seatLocalZ: 0.484f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 49f,
                thighForwardPitchGroundDeg: 52f,
                thighForwardPitchFlightDeg: 58f,
                kneeBendGroundDeg: 88f,
                kneeBendFlightDeg: 94f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 13f,
                spineLeanFlightDeg: 19f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 4.400f,
                referenceHeightMeters: 3.181f,
                referenceLengthMeters: 4.348f,
                maxFlankHalfWidthMeters: 0.422f),

            new MountSeatProfile(
                mountId: "mount_chitin_stalker",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.381f,
                seatLocalZ: 0.296f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.03f,
                thighAbductionDeg: 46f,
                thighForwardPitchGroundDeg: 52f,
                thighForwardPitchFlightDeg: 58f,
                kneeBendGroundDeg: 92f,
                kneeBendFlightDeg: 98f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 13f,
                spineLeanFlightDeg: 19f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 1.793f,
                referenceHeightMeters: 1.747f,
                referenceLengthMeters: 3.700f,
                maxFlankHalfWidthMeters: 0.366f),

            new MountSeatProfile(
                mountId: "mount_crimson_void_drake",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.337f,
                seatLocalZ: 0.338f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 49f,
                thighForwardPitchGroundDeg: 52f,
                thighForwardPitchFlightDeg: 58f,
                kneeBendGroundDeg: 88f,
                kneeBendFlightDeg: 94f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 13f,
                spineLeanFlightDeg: 19f,
                armForwardPitchDeg: 40f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 3.552f,
                referenceHeightMeters: 3.623f,
                referenceLengthMeters: 4.200f,
                maxFlankHalfWidthMeters: 0.441f),

            new MountSeatProfile(
                mountId: "mount_seraphic_sixwing_griffin",
                poseKind: MountRiderPoseKind.CreatureBackPerch,
                seatLocalX: 0.000f,
                seatLocalY: 2.146f,
                seatLocalZ: 0.197f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 44f,
                thighForwardPitchGroundDeg: 56f,
                thighForwardPitchFlightDeg: 62f,
                kneeBendGroundDeg: 92f,
                kneeBendFlightDeg: 98f,
                anklePitchGroundDeg: -14f,
                anklePitchFlightDeg: -18f,
                spineLeanGroundDeg: 11f,
                spineLeanFlightDeg: 17f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 13f,
                elbowBendDeg: 26f,
                handGripPitchDeg: -8f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 3.859f,
                referenceHeightMeters: 4.200f,
                referenceLengthMeters: 3.575f,
                maxFlankHalfWidthMeters: 0.413f),

            new MountSeatProfile(
                mountId: "mount_astral_kraken_glider",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.604f,
                seatLocalZ: 0.501f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 52f,
                thighForwardPitchGroundDeg: 54f,
                thighForwardPitchFlightDeg: 60f,
                kneeBendGroundDeg: 86f,
                kneeBendFlightDeg: 92f,
                anklePitchGroundDeg: -15f,
                anklePitchFlightDeg: -19f,
                spineLeanGroundDeg: 12f,
                spineLeanFlightDeg: 18f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 2.168f,
                referenceHeightMeters: 1.937f,
                referenceLengthMeters: 4.000f,
                maxFlankHalfWidthMeters: 0.386f),

            new MountSeatProfile(
                mountId: "mount_obsidian_arachnid",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.483f,
                seatLocalZ: 0.256f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.04f,
                thighAbductionDeg: 54f,
                thighForwardPitchGroundDeg: 55f,
                thighForwardPitchFlightDeg: 61f,
                kneeBendGroundDeg: 86f,
                kneeBendFlightDeg: 92f,
                anklePitchGroundDeg: -14f,
                anklePitchFlightDeg: -18f,
                spineLeanGroundDeg: 12f,
                spineLeanFlightDeg: 18f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 14f,
                elbowBendDeg: 24f,
                handGripPitchDeg: -9f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 2.375f,
                referenceHeightMeters: 1.843f,
                referenceLengthMeters: 3.800f,
                maxFlankHalfWidthMeters: 0.418f),

            new MountSeatProfile(
                mountId: "mount_glacial_aegis_bear",
                poseKind: MountRiderPoseKind.CreatureWideStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 2.035f,
                seatLocalZ: 0.192f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Spine_Mid",
                extraPelvisClearanceMeters: 0.06f,
                thighAbductionDeg: 60f,
                thighForwardPitchGroundDeg: 58f,
                thighForwardPitchFlightDeg: 62f,
                kneeBendGroundDeg: 82f,
                kneeBendFlightDeg: 88f,
                anklePitchGroundDeg: -12f,
                anklePitchFlightDeg: -16f,
                spineLeanGroundDeg: 10f,
                spineLeanFlightDeg: 16f,
                armForwardPitchDeg: 38f,
                armSpreadDeg: 15f,
                elbowBendDeg: 26f,
                handGripPitchDeg: -8f,
                pitchFollowFactor: 0.40f,
                rollFollowFactor: 0.50f,
                referenceWidthMeters: 2.467f,
                referenceHeightMeters: 2.711f,
                referenceLengthMeters: 3.500f,
                maxFlankHalfWidthMeters: 0.544f)
        };

        private static readonly ReadOnlyCollection<MountSeatProfile> ReadOnlyAll =
            new ReadOnlyCollection<MountSeatProfile>(ProfilesArray);

        private static readonly Dictionary<string, MountSeatProfile> ById = BuildLookup();

        public static IReadOnlyList<MountSeatProfile> All => ReadOnlyAll;

        /// <summary>
        /// Returns the seat profile matching mountId using exact ordinal comparison,
        /// or the DefaultStarterMountId profile when mountId is null or not found.
        /// </summary>
        public static MountSeatProfile GetForMount(string mountId)
        {
            if (mountId != null && ById.TryGetValue(mountId, out MountSeatProfile profile))
            {
                return profile;
            }

            return ById[MountCatalog.DefaultStarterMountId];
        }

        /// <summary>
        /// Returns a safe fallback straddle seat profile with finite baseline anatomy and pose values.
        /// </summary>
        public static MountSeatProfile CreateDefaultFallback()
        {
            return new MountSeatProfile(
                mountId: "default_fallback",
                poseKind: MountRiderPoseKind.CreatureStraddle,
                seatLocalX: 0.000f,
                seatLocalY: 1.350f,
                seatLocalZ: 0.000f,
                seatYawOffsetDegrees: 0f,
                saddleAnchorBoneName: "Root",
                extraPelvisClearanceMeters: 0.03f,
                thighAbductionDeg: 42f,
                thighForwardPitchGroundDeg: 52f,
                thighForwardPitchFlightDeg: 58f,
                kneeBendGroundDeg: 94f,
                kneeBendFlightDeg: 102f,
                anklePitchGroundDeg: -16f,
                anklePitchFlightDeg: -20f,
                spineLeanGroundDeg: 12f,
                spineLeanFlightDeg: 18f,
                armForwardPitchDeg: 52f,
                armSpreadDeg: 14f,
                elbowBendDeg: 32f,
                handGripPitchDeg: -10f,
                pitchFollowFactor: 0.45f,
                rollFollowFactor: 0.55f,
                referenceWidthMeters: 1.500f,
                referenceHeightMeters: 2.000f,
                referenceLengthMeters: 3.000f,
                maxFlankHalfWidthMeters: 0.340f);
        }

        private static Dictionary<string, MountSeatProfile> BuildLookup()
        {
            var map = new Dictionary<string, MountSeatProfile>(ProfilesArray.Length, StringComparer.Ordinal);
            for (int i = 0; i < ProfilesArray.Length; i++)
            {
                MountSeatProfile profile = ProfilesArray[i];
                map[profile.MountId] = profile;
            }

            return map;
        }
    }
}
