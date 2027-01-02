using System;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Core.Farming
{
    /// <summary>
    /// Regras puras que definem quando o menu e o compartimento Fazenda
    /// ficam disponiveis (exclusivamente no Modo Base/Fazenda colonizado).
    /// </summary>
    public static class FarmMenuAvailabilityRules
    {
        public const string PlanetaryBaseSceneName = "PlanetDiscover";

        public static bool IsPlanetaryBaseScene(string activeSceneName)
        {
            return !string.IsNullOrWhiteSpace(activeSceneName)
                && string.Equals(activeSceneName.Trim(), PlanetaryBaseSceneName, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsFarmMenuAvailable(
            bool isFarmAndExploreMode,
            bool isInChapter01KharDun,
            bool isActivePlanetConquered,
            string activeSceneName,
            bool isSquadBattleActive = false,
            bool isPlanetSurfaceVisible = true)
        {
            return isFarmAndExploreMode
                && !isInChapter01KharDun
                && isActivePlanetConquered
                && IsPlanetaryBaseScene(activeSceneName)
                && !isSquadBattleActive
                && isPlanetSurfaceVisible;
        }

        public static bool IsFarmMenuAvailable(
            bool isFarmAndExploreMode,
            bool isInChapter01KharDun,
            PlanetConquestStage activePlanetStage,
            string activeSceneName,
            bool isSquadBattleActive = false,
            bool isPlanetSurfaceVisible = true)
        {
            return IsFarmMenuAvailable(
                isFarmAndExploreMode,
                isInChapter01KharDun,
                activePlanetStage == PlanetConquestStage.Conquered,
                activeSceneName,
                isSquadBattleActive,
                isPlanetSurfaceVisible);
        }
    }
}
