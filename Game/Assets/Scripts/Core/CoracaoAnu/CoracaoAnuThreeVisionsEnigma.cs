namespace PlanetDiscover.Core.CoracaoAnu
{
    public enum VisionPlaneId
    {
        PastLoops = 0,
        PresentEternalNight = 1,
        FutureFixedSentence = 2
    }

    /// <summary>
    /// Enigma/Batalha em 3 Planos do Capítulo X — "A Síntese das Três Visões".
    /// Só quem harmoniza Passado sem prisão, Presente sem distração e Futuro sem pavor abre a Convergência Pura.
    /// </summary>
    public sealed class CoracaoAnuThreeVisionsEnigma
    {
        public bool PastHarmonized { get; private set; }
        public bool PresentHarmonized { get; private set; }
        public bool FutureHarmonized { get; private set; }

        public bool IsSolved => PastHarmonized && PresentHarmonized && FutureHarmonized;

        public void HarmonizePlane(VisionPlaneId plane)
        {
            switch (plane)
            {
                case VisionPlaneId.PastLoops:
                    PastHarmonized = true;
                    break;
                case VisionPlaneId.PresentEternalNight:
                    PresentHarmonized = true;
                    break;
                case VisionPlaneId.FutureFixedSentence:
                    FutureHarmonized = true;
                    break;
            }
        }

        public bool TryTriggerConvergenceStrike(out string feedbackPt)
        {
            if (!IsSolved)
            {
                feedbackPt = "Harmonize primeiro os 3 Planos (Passado, Presente e Futuro) com os 10 Heróis!";
                return false;
            }
            feedbackPt = "Síntese das Três Visões completa! Golpe da Convergência liberado — Terceira Via desbloqueada!";
            return true;
        }

        public void ApplyToProgress(CoracaoAnuProgress progress)
        {
            if (progress == null) return;
            if (PastHarmonized) progress.PastPlaneCleared = true;
            if (PresentHarmonized) progress.PresentPlaneCleared = true;
            if (FutureHarmonized) progress.FuturePlaneCleared = true;
        }
    }
}
