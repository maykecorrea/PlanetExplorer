using System;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Regras da Opção 2 do dilema do Cenário C ("abandonar todo mundo"):
    /// o herói não atravessa a evacuação da caverna — após uma transição curta,
    /// é colocado na saída da caverna (arco no Cenário A / Cratera) e o fluxo
    /// segue como se já tivesse saído (flags da escolha, retorno à Nave Acidentada).
    /// </summary>
    public static class CenarioCAbandonEscapeRules
    {
        public const string CaveExitSocketId = "Socket_CaveEntrance_Arch";
        public const string CaveExitFallbackSocketId = "Socket_CaveEntrance_ToCenarioB";
        public const string CaveExitSceneName = "Scene_KharDun_CenarioA";
        public const string CaveExitMapTransitionId = "chapter01_khardun_crater";
        public const Chapter01MapId CaveExitMap = Chapter01MapId.Map1_KharDunSurface;
        public const string CaveExitCheckpointLabel = "Khar-Dûn · Saída da Caverna (Cratera)";
        public const float CaveExitStandoffMeters = 7.5f;

        /// <summary>
        /// Posição de pé imediatamente fora do arco da caverna, virada para a cratera / Nave Acidentada.
        /// Espelha o spawn de retorno em <c>TryResolveReturnJourneySpawn</c> (Cenário A).
        /// </summary>
        public static bool TryResolveCaveExitWorldPosition(out float worldX, out float worldY, out float worldZ, out float yawDegrees)
        {
            var grid = KharDunCenarioAGridData.Build();
            var arch = FindSocket(grid, CaveExitSocketId) ?? FindSocket(grid, CaveExitFallbackSocketId);
            var ship = FindSocket(grid, "Socket_CrashedShip");

            int gx = arch != null ? arch.GridX : 67;
            int gy = arch != null ? arch.GridY : 10;
            float archX = KharDunCenarioAGridData.GridToWorldX(gx);
            float archZ = KharDunCenarioAGridData.GridToWorldZ(gy);
            worldY = grid.GetWorldYAt(gx, gy);

            float shipX = ship != null
                ? KharDunCenarioAGridData.GridToWorldX(ship.GridX)
                : KharDunCenarioAGridData.GridToWorldX(6);
            float shipZ = ship != null
                ? KharDunCenarioAGridData.GridToWorldZ(ship.GridY)
                : KharDunCenarioAGridData.GridToWorldZ(16);

            float dx = shipX - archX;
            float dz = shipZ - archZ;
            float mag = (float)Math.Sqrt(dx * dx + dz * dz);
            float nx = mag > 0.01f ? dx / mag : -0.9f;
            float nz = mag > 0.01f ? dz / mag : -0.43f;

            worldX = archX + nx * CaveExitStandoffMeters;
            worldZ = archZ + nz * CaveExitStandoffMeters;
            yawDegrees = (float)(Math.Atan2(nx, nz) * (180.0 / Math.PI));
            if (yawDegrees < 0f) yawDegrees += 360f;
            return true;
        }

        public static bool IsNearCaveExit(float worldX, float worldZ, float maxDistanceMeters = 12f)
        {
            if (!TryResolveCaveExitWorldPosition(out float ex, out _, out float ez, out _))
                return false;
            float dx = worldX - ex;
            float dz = worldZ - ez;
            return (dx * dx + dz * dz) <= maxDistanceMeters * maxDistanceMeters;
        }

        /// <summary>
        /// Encerra desabamento e timers, marca o retorno como se o herói já tivesse saído da caverna
        /// e aponta o mapa ativo para a Cratera (Cenário A). Idempotente.
        /// </summary>
        public static void ApplyEscapeState(KharDunCenarioCBossDilemmaState dilemma, Chapter01TrilogyProgressState trilogy)
        {
            if (dilemma == null) return;

            dilemma.BeginReturnJourneyToCrashedShip();
            dilemma.EvacuationCountdownActive = false;
            dilemma.IsCavernCollapsing = false;
            dilemma.AwaitingDwarfEvacuationTalk = false;
            dilemma.RemainingEvacuationSeconds = 0f;

            if (trilogy == null) return;
            trilogy.ActiveMap = CaveExitMap;
            trilogy.CenarioBCrystalBridgeMaterialized = true;
            if (dilemma.KorrCityAbandoned)
                trilogy.Phase1Completed = true;
            trilogy.UpdateObjectiveAfterCenarioCDilemma(dilemma);
        }

        private static KharDunSocketDef FindSocket(KharDunCenarioAGridData grid, string name)
        {
            if (grid?.Sockets == null || string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s != null && string.Equals(s.Name, name, StringComparison.Ordinal))
                    return s;
            }
            return null;
        }
    }
}
