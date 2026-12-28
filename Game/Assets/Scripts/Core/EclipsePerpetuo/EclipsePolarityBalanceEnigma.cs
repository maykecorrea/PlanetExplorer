using System;

namespace PlanetDiscover.Core.EclipsePerpetuo
{
    /// <summary>
    /// Enigma integrado do Capítulo VIII — "A Balança do Terceiro Equilíbrio".
    /// Equilibra Luz (Selene) e Sombra (Noxian) até criar a Penumbra Estável (|Luz - Sombra| &lt;= 10 e ambos &gt;= 40).
    /// </summary>
    public sealed class EclipsePolarityBalanceEnigma
    {
        public int LightCharge { get; private set; }
        public int ShadowCharge { get; private set; }

        public bool IsSolarAligned => LightCharge >= 40;
        public bool IsShadowLocked => ShadowCharge >= 40;
        public bool IsStablePenumbra => IsSolarAligned && IsShadowLocked && Math.Abs(LightCharge - ShadowCharge) <= 10;

        public void PulseSolarReflector(int delta = 25)
        {
            LightCharge = Math.Max(0, Math.Min(100, LightCharge + delta));
        }

        public void PulseShadowAnchor(int delta = 25)
        {
            ShadowCharge = Math.Max(0, Math.Min(100, ShadowCharge + delta));
        }

        public bool TryLockPenumbra(out string feedbackPt)
        {
            if (!IsSolarAligned)
            {
                feedbackPt = "Os refletores solares ainda estão apagados. Alinhe a Luz de Selene primeiro.";
                return false;
            }
            if (!IsShadowLocked)
            {
                feedbackPt = "As âncoras de sombra estão fracas. Trave a Gravidade Escura de Noxian primeiro.";
                return false;
            }
            if (Math.Abs(LightCharge - ShadowCharge) > 10)
            {
                feedbackPt = LightCharge > ShadowCharge
                    ? "Excesso de Luz! Luz sem sombra vira tirania — reforce as âncoras de sombra."
                    : "Excesso de Sombra! Sombra sem luz vira fome — reforce os refletores solares.";
                return false;
            }
            feedbackPt = "Penumbra Estável criada! Luz e Sombra caminham juntas — Terceira Via desbloqueada!";
            return true;
        }

        public void ApplyToProgress(EclipsePerpetuoProgress progress)
        {
            if (progress == null) return;
            if (IsSolarAligned) progress.SolarReflectorsAligned = true;
            if (IsShadowLocked) progress.ShadowAnchorsLocked = true;
            if (IsStablePenumbra) progress.StablePenumbraCreated = true;
        }
    }
}
