using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Regras puras da aura vermelha de combate: borda de tela suave, fina e lenta que aparece quando o herói está em
    /// combate (<see cref="HeroCombatReadyRules.IsInCombat"/>) e um painel em tela cheia (inventário/ficha/diário/loja)
    /// cobre o mundo, lembrando que a luta continua. Visualmente distinta do aviso de pouca vida
    /// (<see cref="LowHpBloodOverlayRules"/>: sangue escuro, lub-dub rápido, mancha grossa): aqui é escarlate vivo,
    /// pulso senoidal lento (~2,8 s) e faixa fina de borda. Entra/sai com fade.
    /// </summary>
    public static class CombatEdgeAuraRules
    {
        public const float FadeInSeconds = 0.35f;
        public const float FadeOutSeconds = 0.65f;
        /// <summary>Período do pulso (s). O aviso de pouca vida bate a 1,15–1,9 Hz; a aura respira a ~0,36 Hz.</summary>
        public const float PulsePeriodSeconds = 2.8f;
        public const float AlphaMin = 0.14f;
        public const float AlphaMax = 0.40f;
        /// <summary>Espessura da faixa em px a 1080p de altura (escala com a altura da tela).</summary>
        public const float ThicknessPxAt1080 = 56f;
        /// <summary>Acima da ficha (UITK 200) e abaixo dos painéis de party (270+).</summary>
        public const int SortingOrder = 210;
        /// <summary>Escarlate vivo (rosado), distinto do vermelho-sangue escuro do aviso de pouca vida.</summary>
        public static readonly Color AuraColor = new Color(1.00f, 0.16f, 0.24f, 1f);

        public static bool ShouldShow(bool inCombat, bool fullScreenPanelOpen, bool heroDead, bool suppress)
            => inCombat && fullScreenPanelOpen && !heroDead && !suppress;

        /// <summary>Respiração senoidal 0..1 (começa em 0).</summary>
        public static float ComputePulse(float unscaledTime)
        {
            float t = (unscaledTime % PulsePeriodSeconds) / PulsePeriodSeconds;
            if (t < 0f) t += 1f;
            return 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f);
        }

        public static float ImageAlpha(float pulse, float visibility)
            => Mathf.Lerp(AlphaMin, AlphaMax, Mathf.Clamp01(pulse)) * Mathf.Clamp01(visibility);

        /// <summary>Fade linear: entra em ~0,35 s e some em ~0,65 s. <paramref name="snapHide"/> zera na hora (vídeo/loading).</summary>
        public static float StepVisibility(float current, bool wantVisible, bool snapHide, float dt)
        {
            if (snapHide) return 0f;
            float target = wantVisible ? 1f : 0f;
            current = Mathf.Clamp01(current);
            if (dt <= 0f) return current;
            float dur = wantVisible ? FadeInSeconds : FadeOutSeconds;
            float step = dur <= 0f ? 1f : dt / dur;
            if (current < target) return Mathf.Min(target, current + step);
            if (current > target) return Mathf.Max(target, current - step);
            return current;
        }

        /// <summary>Multiplicador de ppu do Image fatiado para manter a faixa com espessura proporcional à altura da tela.</summary>
        public static float PixelsPerUnitMultiplier(float screenHeight)
            => Mathf.Clamp(1080f / Mathf.Max(240f, screenHeight), 0.35f, 3f);

        /// <summary>
        /// Textura 128x128 para 9-slice (borda 64): alpha cai da borda para dentro (curva suave), cantos arredondados por
        /// mínimo suave entre as duas distâncias; o centro é totalmente transparente.
        /// </summary>
        public const int TextureSize = 128;
        public const int TextureBorder = 64;
        public static float EdgeAlpha(int x, int y, int size)
        {
            float dx = Mathf.Min(x, size - 1 - x) + 0.5f;
            float dy = Mathf.Min(y, size - 1 - y) + 0.5f;
            float d = Mathf.Pow(Mathf.Pow(dx, -3f) + Mathf.Pow(dy, -3f), -1f / 3f);
            float u = Mathf.Clamp01(1f - d / (TextureBorder * 0.88f));
            return Mathf.Pow(u, 2.2f);
        }
    }
}
