using System;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Mounts
{
    /// <summary>
    /// Pure-Core rules for per-party-unit mount assignment, fallback resolution,
    /// flight camera lift, and companion V-formation offsets.
    /// Zero UnityEngine dependencies.
    /// </summary>
    public static class PartyMountAssignmentRules
    {
        public static readonly string[] DefaultPartyMountOrder =
        {
            "mount_anu_zephyr_speeder",
            "mount_anu_khor_lupine",
            "mount_anu_solaris_skiff",
            "mount_anu_draco_seraph",
            "mount_nebula_pegasus"
        };

        /// <summary>
        /// Resolves the mount definition ID to display/use for a squad unit.
        /// Prefers a valid per-unit assignment stored in inventory; otherwise uses
        /// the leader mount for squadIndex &lt;= 0 or a deterministic distinct fallback
        /// from <see cref="DefaultPartyMountOrder"/> for companions.
        /// </summary>
        public static string ResolveMountIdForUnit(
            InventorySystem inventory,
            string unitId,
            int squadIndex,
            string sessionFallbackMountId)
        {
            if (inventory != null && !string.IsNullOrWhiteSpace(unitId))
            {
                string raw = inventory.GetUnitEquippedMountId(unitId);
                MountDefinition assigned = !string.IsNullOrWhiteSpace(raw) ? MountCatalog.Get(raw) : null;
                if (assigned != null)
                {
                    return assigned.Id;
                }
            }

            string leaderMount = MountCatalog.Get(sessionFallbackMountId)?.Id
                ?? MountCatalog.Get(inventory?.EquippedMountId)?.Id
                ?? MountCatalog.DefaultStarterMountId;

            if (squadIndex <= 0)
            {
                return leaderMount;
            }

            int candidateCount = 0;
            for (int i = 0; i < DefaultPartyMountOrder.Length; i++)
            {
                if (!string.Equals(DefaultPartyMountOrder[i], leaderMount, StringComparison.OrdinalIgnoreCase))
                {
                    candidateCount++;
                }
            }

            if (candidateCount > 0)
            {
                int targetIndex = (squadIndex - 1) % candidateCount;
                int seen = 0;
                for (int i = 0; i < DefaultPartyMountOrder.Length; i++)
                {
                    string candidate = DefaultPartyMountOrder[i];
                    if (string.Equals(candidate, leaderMount, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (seen == targetIndex)
                    {
                        return candidate;
                    }

                    seen++;
                }
            }

            return DefaultPartyMountOrder[squadIndex % DefaultPartyMountOrder.Length];
        }

        /// <summary>
        /// Assigns a valid catalog mount to a specific party unit in inventory.
        /// Optionally mirrors the canonical mount ID to the legacy leader field.
        /// </summary>
        public static bool AssignMountToUnit(
            InventorySystem inventory,
            string unitId,
            string mountId,
            bool syncLegacyLeaderField = false)
        {
            if (inventory == null || string.IsNullOrWhiteSpace(unitId))
            {
                return false;
            }

            MountDefinition def = MountCatalog.Get(mountId);
            if (def == null)
            {
                return false;
            }

            inventory.SetUnitEquippedMountId(unitId, def.Id);
            if (syncLegacyLeaderField)
            {
                inventory.EquippedMountId = def.Id;
            }

            return true;
        }

        /// <summary>
        /// Computes vertical camera lift while mounted to keep the rider framed during hover/flight.
        /// Safe against NaN and Infinity inputs.
        /// </summary>
        public static float ComputeFlightCameraLiftMeters(
            bool isMounted,
            float currentHoverHeightMeters,
            float groundHoverHeightMeters,
            float seatLocalY,
            float flightBlend01)
        {
            if (!isMounted)
            {
                return 0f;
            }

            float safeCurrentHover = SanitizeFinite(currentHoverHeightMeters);
            float safeGroundHover = SanitizeFinite(groundHoverHeightMeters);
            float safeSeatLocalY = SanitizeFinite(seatLocalY);
            float safeBlend = SanitizeFinite(flightBlend01);

            float hover = Math.Max(0f, safeCurrentHover);
            float blend = Math.Max(0f, Math.Min(1f, safeBlend));
            float extraSeat = Math.Max(0f, safeSeatLocalY - 0.85f);
            float lift = hover + extraSeat * (0.35f + 0.25f * blend);
            _ = safeGroundHover;
            return SanitizeFinite(lift);
        }

        /// <summary>
        /// Computes a V-formation world-horizontal offset and optional flight altitude delta
        /// behind and to the sides of the mounted leader.
        /// </summary>
        public static void ComputeCompanionFormationOffset(
            int companionIndex,
            float leaderYawDegrees,
            bool isFlight,
            out float offsetX,
            out float offsetZ,
            out float altitudeDeltaY)
        {
            int idx = Math.Max(0, companionIndex);
            float safeYaw = SanitizeFinite(leaderYawDegrees);

            int row = (idx / 2) + 1;
            float side = (idx % 2 == 0) ? -1f : 1f;
            float spreadScale = isFlight ? 1.25f : 1.0f;
            float localX = side * (2.35f + (row - 1) * 1.55f) * spreadScale;
            float localZ = -(2.20f + (row - 1) * 1.50f) * spreadScale;

            float rad = safeYaw * (float)(Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            offsetX = localX * cos + localZ * sin;
            offsetZ = -localX * sin + localZ * cos;
            altitudeDeltaY = isFlight ? (0.35f * ((idx % 2) + 1) - 0.20f) : 0f;
        }

        private static float SanitizeFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) ? value : 0f;
        }
    }
}
