namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regra da Kill Cam (slow-mo + zoom) do voo espacial (t807u).
    /// O efeito só acontece quando uma nave de JOGADOR é destruída (nave local, ou nave de
    /// outro jogador em PvP). Abates de naves NPC (guardas, elites, bosses, cometas) nunca
    /// disparam a Kill Cam; suas explosões e destroços continuam normais.
    /// </summary>
    public static class SpaceKillCamRules
    {
        /// <summary>True somente se a nave destruída pertence a um jogador.</summary>
        public static bool ShouldPlayKillCam(bool destroyedShipIsPlayer)
        {
            return destroyedShipIsPlayer;
        }
    }
}
