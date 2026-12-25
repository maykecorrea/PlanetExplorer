namespace PlanetDiscover.Core.MarDeNevoa
{
    /// <summary>
    /// Enigma integrado do Capítulo IX — "O Sextante da Maré Gravitacional".
    /// Alinha 3 correntes iônicas (Norte, Sul, Zênite) e ativa o manto de eclipse para proteger os 3 cargueiros civis.
    /// </summary>
    public sealed class MarDeNevoaSextantEnigma
    {
        public bool CurrentAlphaAligned { get; private set; }
        public bool CurrentBetaAligned { get; private set; }
        public bool CurrentGammaAligned { get; private set; }
        public bool EclipseMaskActive { get; private set; }

        public bool IsSolved => CurrentAlphaAligned && CurrentBetaAligned && CurrentGammaAligned && EclipseMaskActive;

        public void AlignCurrent(int index)
        {
            if (index == 0) CurrentAlphaAligned = true;
            else if (index == 1) CurrentBetaAligned = true;
            else if (index == 2) CurrentGammaAligned = true;
        }

        public bool TryActivateEclipseMask(out string feedbackPt)
        {
            if (!CurrentAlphaAligned || !CurrentBetaAligned || !CurrentGammaAligned)
            {
                feedbackPt = "Alinhe primeiro as três correntes gravitacionais com o Sextante Vivo.";
                return false;
            }
            EclipseMaskActive = true;
            feedbackPt = "Eclipse de cobertura ativado! Os 3 cargueiros estão ocultos — Terceira Via desbloqueada!";
            return true;
        }

        public void ApplyToProgress(MarDeNevoaProgress progress)
        {
            if (progress == null) return;
            if (CurrentAlphaAligned) progress.CurrentAlphaAligned = true;
            if (CurrentBetaAligned) progress.CurrentBetaAligned = true;
            if (CurrentGammaAligned) progress.CurrentGammaAligned = true;
            if (EclipseMaskActive) progress.ConvoyMaskedByEclipse = true;
        }
    }
}
