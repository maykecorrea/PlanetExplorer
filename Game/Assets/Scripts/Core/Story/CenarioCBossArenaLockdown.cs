using System;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Cerco da arena do Colosso: a barreira fecha ao entrar, só abre quando o Boss morre
    /// ou quando o jogador morre e volta ao checkpoint de fora. Persistência segura
    /// (reconcilia no load: se o herói está fora / Boss morto, a barreira fica desligada).
    /// </summary>
    public sealed class CenarioCBossArenaLockdown
    {
        public bool BarrierActive { get; private set; }
        public bool IntroPlayed { get; private set; }

        public void OnPlayerEnteredArena(bool bossAlreadyDefeated)
        {
            if (bossAlreadyDefeated)
            {
                BarrierActive = false;
                return;
            }
            BarrierActive = true;
            IntroPlayed = true;
        }

        public void OnBossDefeated()
        {
            BarrierActive = false;
        }

        public void OnPlayerDeathOrRewind()
        {
            BarrierActive = false;
            IntroPlayed = false;
        }

        /// <summary>Após save/load: barreira só permanece se o Boss está vivo e o herói já está dentro da arena.</summary>
        public void Reconcile(bool playerInsideArena, bool bossAlreadyDefeated)
        {
            if (bossAlreadyDefeated || !playerInsideArena)
            {
                BarrierActive = false;
                if (!playerInsideArena) IntroPlayed = false;
                return;
            }
            BarrierActive = true;
        }

        public static bool IsGateTile(int gx, int gy) =>
            KharDunCenarioCGridData.GateMinX <= gx && gx <= KharDunCenarioCGridData.GateMaxX
            && KharDunCenarioCGridData.GateMinY <= gy && gy <= KharDunCenarioCGridData.GateMaxY;
    }
}
