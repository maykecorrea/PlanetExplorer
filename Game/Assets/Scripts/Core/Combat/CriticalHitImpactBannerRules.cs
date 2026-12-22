using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Snapshot determinístico de um frame da animação hardcore do banner de Golpe Crítico.
    /// </summary>
    public struct CriticalHitBannerFrame
    {
        public bool Active;
        public float MainAlpha;
        public float ScaleX;
        public float ScaleY;
        public float ShakeOffsetX;
        public float ShakeOffsetY;
        public float DriftY;
        public float RotationDegrees;
        public float GhostAlpha;
        public float GhostScale;
        public float FlashAlpha;
        public float FlashScaleX;
        public float FlashScaleY;
    }

    /// <summary>
    /// Regras puras (C# sem UnityEngine) do banner hardcore localizado de Golpe Crítico:
    /// - Mapeia todos os 7 idiomas oficiais (<see cref="GameLanguage"/>) para suas artes exclusivas em
    ///   <c>Resources/Textures/UI/Combat/crit_hit_banner_{lang}.png</c>.
    /// - Calcula a coreografia hardcore de 4 estágios (Slam + Fade-In explosivo → Rebound + Micro-Shake →
    ///   Hold energizado → Dissolve + Stretch Fade-Out), com afterimage fantasma, flash de lâmina e
    ///   anti-spam / escalonamento de combo para múltiplos críticos consecutivos.
    /// </summary>
    public static class CriticalHitImpactBannerRules
    {
        public const int SortingOrder = 275;

        /// <summary>
        /// Camada usada enquanto um menu/modal de interface está aberto: abaixo do painel principal de UI Toolkit
        /// (<c>UIThemeAndPanelManager</c>, sortingOrder 200, que hospeda ficha/inventário e os demais menus exclusivos).
        /// </summary>
        public const int SortingOrderBehindMenus = 190;

        /// <summary>Camada do banner: normal (275) em jogo; atrás dos menus (190) enquanto houver menu aberto.</summary>
        public static int ResolveSortingOrder(bool interfaceMenuOpen)
            => interfaceMenuOpen ? SortingOrderBehindMenus : SortingOrder;
        public const string ResourcePathPrefix = "Textures/UI/Combat/crit_hit_banner_";
        public const string FlankResourcePathPrefix = "Textures/UI/Combat/crit_hit_flank_";
        public const string BackResourcePathPrefix = "Textures/UI/Combat/crit_hit_back_";

        public const float TotalDurationSeconds = 1.05f;
        public const float FadeInSeconds = 0.11f;
        public const float ReboundEndSeconds = 0.28f;
        public const float HoldEndSeconds = 0.66f;

        public const float CoalesceDebounceSeconds = 0.08f;
        public const float ComboChainWindowSeconds = 1.60f;
        public const int MaxComboStack = 5;

        public static readonly GameLanguage[] AllSupportedLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

        public static string GetLanguageCode(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "br";
                case GameLanguage.PT: return "pt";
                case GameLanguage.CH: return "ch";
                case GameLanguage.FR: return "fr";
                case GameLanguage.AL: return "al";
                case GameLanguage.AR: return "ar";
                default: return "en";
            }
        }

        public static string GetBannerResourcePath(GameLanguage language)
            => ResourcePathPrefix + GetLanguageCode(language);

        /// <summary>
        /// Resolve o caminho de <c>Resources</c> da arte hardcore do Golpe Crítico considerando o arco direcional:
        /// - <see cref="RelativeArc.Back"/>: arte exclusiva de Crítico Traseiro (<c>crit_hit_back_{lang}</c>).
        /// - <see cref="RelativeArc.Flank"/>: arte exclusiva de Crítico de Flanco (<c>crit_hit_flank_{lang}</c>).
        /// - <see cref="RelativeArc.Front"/> ou nulo: arte padrão/frontal (<c>crit_hit_banner_{lang}</c>).
        /// </summary>
        public static string GetBannerResourcePath(GameLanguage language, RelativeArc? attackArc)
        {
            string code = GetLanguageCode(language);
            if (attackArc == RelativeArc.Back)
                return BackResourcePathPrefix + code;
            if (attackArc == RelativeArc.Flank)
                return FlankResourcePathPrefix + code;
            return ResourcePathPrefix + code;
        }

        public static string GetLocalizedHeadline(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "GOLPE CRÍTICO!";
                case GameLanguage.PT: return "ACERTO CRÍTICO!";
                case GameLanguage.CH: return "暴击!";
                case GameLanguage.FR: return "COUP CRITIQUE!";
                case GameLanguage.AL: return "KRITISCHER TREFFER!";
                case GameLanguage.AR: return "ضربة حرجة!";
                default: return "CRITICAL HIT!";
            }
        }

        public static string GetLocalizedHeadline(GameLanguage language, RelativeArc? attackArc)
        {
            if (attackArc == RelativeArc.Back)
            {
                switch (language)
                {
                    case GameLanguage.BR: return "CRÍTICO TRASEIRO!";
                    case GameLanguage.PT: return "CRÍTICO PELAS COSTAS!";
                    case GameLanguage.CH: return "背击暴击!";
                    case GameLanguage.FR: return "CRITIQUE DOS!";
                    case GameLanguage.AL: return "RÜCKEN-KRIT!";
                    case GameLanguage.AR: return "حرج خلفي!";
                    default: return "BACK CRITICAL!";
                }
            }
            if (attackArc == RelativeArc.Flank)
            {
                switch (language)
                {
                    case GameLanguage.BR: return "CRÍTICO LATERAL!";
                    case GameLanguage.PT: return "CRÍTICO DE FLANCO!";
                    case GameLanguage.CH: return "侧击暴击!";
                    case GameLanguage.FR: return "CRITIQUE FLANC!";
                    case GameLanguage.AL: return "FLANKEN-KRIT!";
                    case GameLanguage.AR: return "حرج جانبي!";
                    default: return "FLANK CRITICAL!";
                }
            }
            return GetLocalizedHeadline(language);
        }

        /// <summary>
        /// Somente acertos críticos reais de dano (&gt; 0, sem rótulos de status/cura/esquiva) disparam o banner hardcore.
        /// </summary>
        public static bool ShouldTriggerForHit(
            bool isCritical,
            bool isHeadshot,
            int damageAmount,
            bool isNonDamageCategory,
            bool hasCustomLabel)
        {
            return (isCritical || isHeadshot)
                && damageAmount > 0
                && !isNonDamageCategory
                && !hasCustomLabel;
        }

        public static bool ShouldSuppress(
            bool showDamagePopups,
            bool cutscenePlaying,
            bool rewindPlaying,
            bool loadingTransition,
            bool interfaceMenuOpen = false)
        {
            return !showDamagePopups || cutscenePlaying || rewindPlaying || loadingTransition || interfaceMenuOpen;
        }

        /// <summary>
        /// Evita empilhamento sujo quando uma habilidade em área acerta vários críticos no mesmo frame.
        /// </summary>
        public static bool ShouldCoalesce(float elapsedSinceLastTrigger)
            => elapsedSinceLastTrigger >= 0f && elapsedSinceLastTrigger < CoalesceDebounceSeconds;

        public static int ComputeNextComboCount(int previousComboCount, float secondsSinceLastTrigger)
        {
            if (secondsSinceLastTrigger >= 0f && secondsSinceLastTrigger <= ComboChainWindowSeconds)
                return Math.Min(MaxComboStack, Math.Max(1, previousComboCount) + 1);
            return 1;
        }

        public static CriticalHitBannerFrame Evaluate(
            float elapsed,
            int comboCount = 1,
            bool isHeadshot = false,
            bool flipAngle = false,
            float totalDuration = TotalDurationSeconds)
        {
            var frame = new CriticalHitBannerFrame();
            float dur = totalDuration > 0.25f ? totalDuration : TotalDurationSeconds;
            if (elapsed < 0f || elapsed >= dur)
                return frame;

            frame.Active = true;
            float normScale = dur / TotalDurationSeconds;
            float tFadeIn = FadeInSeconds * normScale;
            float tRebound = ReboundEndSeconds * normScale;
            float tHoldEnd = HoldEndSeconds * normScale;

            int clampedCombo = Math.Max(1, Math.Min(MaxComboStack, comboCount));
            float intensityMult = 1.0f + (clampedCombo - 1) * 0.035f + (isHeadshot ? 0.10f : 0f);
            float dirSign = flipAngle ? 1f : -1f;

            // 1) Alpha: Fade-In explosivo cúbico -> pico 1.0 -> Fade-Out hardcore acelerado
            if (elapsed < tFadeIn)
            {
                float p = Clamp01(elapsed / tFadeIn);
                float inv = 1f - p;
                frame.MainAlpha = 1f - (inv * inv * inv);
            }
            else if (elapsed <= tHoldEnd)
            {
                frame.MainAlpha = 1f;
            }
            else
            {
                float u = Clamp01((elapsed - tHoldEnd) / Math.Max(0.01f, dur - tHoldEnd));
                frame.MainAlpha = (float)Math.Pow(1f - u, 2.2);
            }

            // 2) Escala & Drift: Slam violento (2.15 -> 0.94) -> Rebound (1.07 -> 1.00) -> Hold pulsante -> Razor Stretch exit
            if (elapsed < tFadeIn)
            {
                float p = Clamp01(elapsed / tFadeIn);
                float ease = 1f - (1f - p) * (1f - p) * (1f - p);
                float s = Lerp(2.15f, 0.94f, ease) * intensityMult;
                frame.ScaleX = s;
                frame.ScaleY = s;
                frame.DriftY = Lerp(-16f, 0f, ease);
                frame.RotationDegrees = Lerp(dirSign * 9.5f, dirSign * 2.8f, ease);
            }
            else if (elapsed < tRebound)
            {
                float p = Clamp01((elapsed - tFadeIn) / Math.Max(0.01f, tRebound - tFadeIn));
                // Overshoot elástico: 0.94 -> 1.07 (pico em p=0.45) -> 1.00
                float sBase = p < 0.45f
                    ? Lerp(0.94f, 1.07f, p / 0.45f)
                    : Lerp(1.07f, 1.00f, (p - 0.45f) / 0.55f);
                float s = sBase * intensityMult;
                frame.ScaleX = s;
                frame.ScaleY = s;
                frame.DriftY = Lerp(0f, 4f, p);
                frame.RotationDegrees = Lerp(dirSign * 2.8f, dirSign * 1.8f, p);
            }
            else if (elapsed <= tHoldEnd)
            {
                float p = Clamp01((elapsed - tRebound) / Math.Max(0.01f, tHoldEnd - tRebound));
                float s = Lerp(1.00f, 1.045f, p) * intensityMult;
                frame.ScaleX = s;
                frame.ScaleY = s;
                frame.DriftY = Lerp(4f, 12f, p);
                frame.RotationDegrees = Lerp(dirSign * 1.8f, dirSign * 0.9f, p);
            }
            else
            {
                float u = Clamp01((elapsed - tHoldEnd) / Math.Max(0.01f, dur - tHoldEnd));
                float easeIn = u * u;
                frame.ScaleX = Lerp(1.045f, 1.28f, easeIn) * intensityMult;
                frame.ScaleY = Lerp(1.045f, 0.82f, easeIn) * intensityMult;
                frame.DriftY = Lerp(12f, 40f, easeIn);
                frame.RotationDegrees = Lerp(dirSign * 0.9f, 0f, easeIn);
            }

            // 3) Micro-shake de impacto de alta frequência na aterrissagem (0.04s .. 0.28s)
            float shakeStart = tFadeIn * 0.45f;
            if (elapsed >= shakeStart && elapsed <= tRebound)
            {
                float sp = Clamp01((elapsed - shakeStart) / Math.Max(0.01f, tRebound - shakeStart));
                float damp = (1f - sp) * (1f - sp);
                float shakeBoost = isHeadshot ? 1.25f : (1f + (clampedCombo - 1) * 0.08f);
                frame.ShakeOffsetX = (float)Math.Sin(elapsed * 138.0) * 16f * damp * shakeBoost;
                frame.ShakeOffsetY = (float)Math.Cos(elapsed * 114.0) * 9f * damp * shakeBoost;
            }

            // 4) Ghost Afterimage explosivo (onda de choque duplicada expandindo para fora)
            float ghostStart = tFadeIn * 0.55f;
            float ghostEnd = 0.32f * normScale;
            if (elapsed >= ghostStart && elapsed <= ghostEnd)
            {
                float gp = Clamp01((elapsed - ghostStart) / Math.Max(0.01f, ghostEnd - ghostStart));
                float easeOut = 1f - (1f - gp) * (1f - gp);
                frame.GhostScale = Lerp(1.00f, 1.56f, easeOut) * intensityMult;
                frame.GhostAlpha = 0.76f * (1f - gp) * (1f - gp);
            }

            // 5) Flash incandescente de lâmina horizontal atrás do emblema (0.00s .. 0.20s)
            float flashEnd = 0.20f * normScale;
            if (elapsed < flashEnd)
            {
                float fp = Clamp01(elapsed / Math.Max(0.01f, flashEnd));
                float easeOut = 1f - (1f - fp) * (1f - fp);
                frame.FlashAlpha = 0.90f * (1f - fp);
                frame.FlashScaleX = Lerp(0.35f, 1.78f, easeOut) * intensityMult;
                frame.FlashScaleY = Lerp(1.18f, 0.10f, easeOut);
            }

            return frame;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
