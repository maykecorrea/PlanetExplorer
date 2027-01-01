using System;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Pure C# rules governing Khar-Dun Cenario A cave entrance recognition,
    /// unlock checks, proximity auto-entry hysteresis, and loot prompt priority.
    /// </summary>
    public static class KharDunCaveEntryRules
    {
        public const float AutoEnterRadiusMeters = 5.2f;
        public const float ReturnRearmRadiusMeters = 6.5f;
        public const float ReturnGraceSeconds = 1.2f;
        public const float LootPriorityBlockRadiusMeters = 6.8f;
        public const float ClickEnterMaxRadiusMeters = 14.5f;
        public const float PromptAnchorForwardOffsetMeters = 3.8f;
        public const float PromptAnchorHeightOffsetMeters = 2.6f;

        public static bool IsCaveEntranceSocketName(string socketName)
        {
            if (string.IsNullOrEmpty(socketName))
            {
                return false;
            }

            return string.Equals(socketName, "Socket_CaveEntrance_Arch", StringComparison.Ordinal)
                || string.Equals(socketName, "Trigger_ToCenarioB", StringComparison.Ordinal)
                || string.Equals(socketName, "Socket_CaveEntrance_ToCenarioB", StringComparison.Ordinal);
        }

        public static bool IsCaveEntranceHitName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName))
            {
                return false;
            }

            return IsCaveEntranceSocketName(objectName)
                || objectName.IndexOf("cave_entrance", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(objectName, "VFX_CaveEntrance_NeonPurpleRed", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsCaveUnlocked(
            Chapter01TrilogyProgressState progress,
            bool chapter01CaveUnlocked,
            bool valeriusInPlayerSquad)
        {
            return (progress != null
                    && (progress.CenarioBCaveUnlocked
                        || progress.ValeriusKorrRecruited
                        || progress.IsPartyMember(PartyCompanionIds.ValeriusKorr)))
                || chapter01CaveUnlocked
                || valeriusInPlayerSquad;
        }

        public static bool ShouldAutoEnterOnProximity(
            bool isCenarioA,
            bool isPendingReturnToShip,
            bool isTransitioning,
            bool anyMenuOrModalOpen,
            bool heroDead,
            bool heroFlying,
            bool caveUnlocked,
            float secondsSinceSceneStart,
            bool needsExitBeforeRearm,
            float distanceXZMeters)
        {
            return isCenarioA
                && !isPendingReturnToShip
                && !isTransitioning
                && !anyMenuOrModalOpen
                && !heroDead
                && !heroFlying
                && caveUnlocked
                && !needsExitBeforeRearm
                && !float.IsNaN(secondsSinceSceneStart)
                && !float.IsInfinity(secondsSinceSceneStart)
                && secondsSinceSceneStart >= ReturnGraceSeconds
                && !float.IsNaN(distanceXZMeters)
                && !float.IsInfinity(distanceXZMeters)
                && distanceXZMeters <= AutoEnterRadiusMeters
                && distanceXZMeters >= 0f;
        }

        public static bool ShouldKeepReturnExitGuard(
            bool needsExitBeforeRearm,
            float distanceXZMeters)
        {
            return needsExitBeforeRearm
                && (float.IsNaN(distanceXZMeters)
                    || float.IsInfinity(distanceXZMeters)
                    || distanceXZMeters < ReturnRearmRadiusMeters);
        }

        public static bool ShouldLootStealInteractable(
            bool isCenarioA,
            bool isPendingReturnToShip,
            bool caveUnlocked,
            string currentNearestSocketName,
            float currentNearestDistMeters,
            float lootDistMeters)
        {
            if (isCenarioA
                && !isPendingReturnToShip
                && caveUnlocked
                && IsCaveEntranceSocketName(currentNearestSocketName)
                && !float.IsNaN(currentNearestDistMeters)
                && !float.IsInfinity(currentNearestDistMeters)
                && currentNearestDistMeters <= LootPriorityBlockRadiusMeters)
            {
                return false;
            }

            return lootDistMeters <= currentNearestDistMeters;
        }
    }
}
