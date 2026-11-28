namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Quadro da linha do tempo do banner: opacidade, deslocamento vertical (px) e se já acabou.</summary>
    public readonly struct CheckpointBannerFrame
    {
        public readonly float Alpha;
        public readonly float OffsetY;
        public readonly bool Finished;

        public CheckpointBannerFrame(float alpha, float offsetY, bool finished)
        {
            Alpha = alpha; OffsetY = offsetY; Finished = finished;
        }
    }

    /// <summary>
    /// Linha do tempo pura (testável) do banner "Check Point Saved":
    /// ENTRADA 0,30 s: desliza de cima (-24 px → 0, ease-out-cubic) com fade 0→1;
    /// PERMANÊNCIA até <see cref="TotalSeconds"/> - <see cref="ExitSeconds"/>;
    /// SAÍDA 1,0 s: só fade 1→0 (sem deslizar), igual ao comportamento antigo.
    /// Sem animação (EditMode, modo leve): aparece de uma vez, fica o mesmo tempo e some de uma vez.
    /// </summary>
    public static class CheckpointBannerTimeline
    {
        public const float EnterSeconds = 0.30f;
        public const float ExitSeconds = 1.0f;
        public const float TotalSeconds = 3.5f;
        public const float EnterOffsetY = -24f;

        public static CheckpointBannerFrame Evaluate(float elapsed, bool animate)
        {
            if (elapsed < 0f) elapsed = 0f;
            if (elapsed >= TotalSeconds) return new CheckpointBannerFrame(0f, 0f, true);
            if (!animate) return new CheckpointBannerFrame(1f, 0f, false);

            if (elapsed < EnterSeconds)
            {
                float k = PanelEasing.EaseOutCubic(elapsed / EnterSeconds);
                return new CheckpointBannerFrame(k, PanelEasing.Lerp(EnterOffsetY, 0f, k), false);
            }

            float exitStart = TotalSeconds - ExitSeconds;
            if (elapsed < exitStart) return new CheckpointBannerFrame(1f, 0f, false);

            float a = 1f - PanelEasing.Clamp01((elapsed - exitStart) / ExitSeconds);
            return new CheckpointBannerFrame(a, 0f, false); // saída: só fade, sem deslocamento
        }

        /// <summary>
        /// Chamar o banner de novo enquanto ele ainda aparece: reinicia a permanência sem repetir a entrada
        /// (se ainda estava entrando, continua entrando; se estava na permanência ou saindo, volta ao começo da permanência com opacidade cheia).
        /// </summary>
        public static float Retrigger(float elapsed)
        {
            if (elapsed < 0f) return 0f;
            return elapsed < EnterSeconds ? elapsed : EnterSeconds;
        }
    }
}
