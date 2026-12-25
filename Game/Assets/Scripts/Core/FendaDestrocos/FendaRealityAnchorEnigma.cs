using System;

namespace PlanetDiscover.Core.FendaDestrocos
{
    public enum RiftRealityPlane
    {
        PlaneA_Hull = 0,
        PlaneB_Echo = 1
    }

    /// <summary>
    /// Enigma integrado do Capítulo VII — "Âncoras na Realidade Partida".
    /// Kieran abre janelas entre Plano A e Plano B; o jogador ancora os 3 faróis na fase correta
    /// (Alfa = Plano A, Beta = Plano B, Gama = Plano A) para estabilizar a bolha dimensional.
    /// </summary>
    public sealed class FendaRealityAnchorEnigma
    {
        public RiftRealityPlane ActivePlane { get; private set; } = RiftRealityPlane.PlaneA_Hull;
        public bool AlphaLocked { get; private set; }
        public bool BetaLocked { get; private set; }
        public bool GammaLocked { get; private set; }
        public int Misalignments { get; private set; }

        public bool IsSolved => AlphaLocked && BetaLocked && GammaLocked;

        public void TogglePlane()
        {
            ActivePlane = ActivePlane == RiftRealityPlane.PlaneA_Hull
                ? RiftRealityPlane.PlaneB_Echo
                : RiftRealityPlane.PlaneA_Hull;
        }

        public bool TryAnchorBeacon(int beaconIndex, out string feedbackPt)
        {
            switch (beaconIndex)
            {
                case 0:
                    if (ActivePlane != RiftRealityPlane.PlaneA_Hull)
                    {
                        Misalignments++;
                        feedbackPt = "Farol Alfa ressoa no Plano A (Cascos). Troque de plano com Kieran!";
                        return false;
                    }
                    AlphaLocked = true;
                    feedbackPt = "Farol Alfa ancorado na realidade física!";
                    return true;
                case 1:
                    if (ActivePlane != RiftRealityPlane.PlaneB_Echo)
                    {
                        Misalignments++;
                        feedbackPt = "Farol Beta está oculto no Plano B (Eco Dimensional). Rasgue a fenda primeiro!";
                        return false;
                    }
                    BetaLocked = true;
                    feedbackPt = "Farol Beta estabilizado entre os destroços!";
                    return true;
                case 2:
                    if (!AlphaLocked || !BetaLocked)
                    {
                        Misalignments++;
                        feedbackPt = "Ankore os faróis Alfa e Beta antes de selar o Farol Gama!";
                        return false;
                    }
                    if (ActivePlane != RiftRealityPlane.PlaneA_Hull)
                    {
                        Misalignments++;
                        feedbackPt = "Farol Gama precisa fechar o circuito no Plano A!";
                        return false;
                    }
                    GammaLocked = true;
                    feedbackPt = "Os 3 faróis entraram em fase! A Terceira Via foi desbloqueada!";
                    return true;
                default:
                    feedbackPt = "Farol inválido.";
                    return false;
            }
        }

        public void ApplyToProgress(FendaDestrocosProgress progress)
        {
            if (progress == null) return;
            if (AlphaLocked) progress.BeaconAlphaAnchored = true;
            if (BetaLocked) progress.BeaconBetaAnchored = true;
            if (GammaLocked) progress.BeaconGammaAnchored = true;
        }

        public void Reset()
        {
            ActivePlane = RiftRealityPlane.PlaneA_Hull;
            AlphaLocked = false;
            BetaLocked = false;
            GammaLocked = false;
            Misalignments = 0;
        }
    }
}
