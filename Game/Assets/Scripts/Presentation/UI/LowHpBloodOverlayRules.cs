using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Regras puras do overlay de sangue em vida baixa: estágio sutil de aviso (HP ≤ 22%, sai > 25%)
    /// fechando a zona morta da barra de vida, e estágio crítico lub-dub (HP ≤ 12%, sai > 14%;
    /// constantes legadas 10%/12% e ShouldLatchActive preservadas para compatibilidade de testes),
    /// fade e enquadramento cover (sem distorcer em ultrawide / 4:3).
    /// </summary>
    public static class LowHpBloodOverlayRules
    {
        public const float EnterThreshold = 0.10f;
        public const float ExitThreshold = 0.12f;
        public const float WarningEnterThreshold = 0.22f;
        public const float WarningExitThreshold = 0.25f;
        public const float CriticalEnterThreshold = 0.12f;
        public const float CriticalExitThreshold = 0.14f;
        public const float WarningAlphaMin = 0.04f;
        public const float WarningAlphaMax = 0.12f;
        public const float WarningPulseRate = 0.72f;
        public const float FadeSeconds = 0.40f;
        public const float AlphaMin = 0.12f;
        public const float AlphaMax = 0.50f;
        public const float BasePulseRate = 1.15f;
        public const float MaxPulseRate = 1.90f;
        public const float Beat1Center = 0.15f;
        public const float Beat2Center = 0.32f;
        public const string TextureResourcePath = "Textures/UI/LowHp/hud_low_hp_blood_overlay";
        public const int SortingOrder = 185;

        /// <summary>Fonte de vida que alimenta o overlay: herói a pé ou casco (CASCO) da nave no modo nave.</summary>
        public enum VitalsSource { OnFoot = 0, ShipHull = 1 }

        /// <summary>Modo nave (Nave-Mãe 3D 6-DOF) usa o casco; qualquer outro modo usa o HP do personagem.</summary>
        public static VitalsSource ResolveSource(bool shipModeActive)
        {
            return shipModeActive ? VitalsSource.ShipHull : VitalsSource.OnFoot;
        }

        /// <summary>Casco da nave em 0..1 (maxHull inválido = cheio, nunca dispara o overlay).</summary>
        public static float HullPercent(float currentHull, float maxHull)
        {
            if (maxHull <= 0.1f) return 1f;
            if (currentHull <= 0f) return 0f;
            return Mathf.Clamp01(currentHull / maxHull);
        }

        public static float HpPercent(int currentHp, int maxHp)
        {
            if (maxHp <= 0) return 1f;
            if (currentHp <= 0) return 0f;
            return Mathf.Clamp01(currentHp / (float)maxHp);
        }

        /// <summary>
        /// Entra em HP ≤ 10%. Só sai acima de 12% (histerese), para não piscar na borda do limiar.
        /// </summary>
        public static bool ShouldLatchActive(float hpPercent, bool wasActive)
        {
            if (hpPercent <= EnterThreshold) return true;
            if (wasActive && hpPercent <= ExitThreshold) return true;
            return false;
        }

        /// <summary>Estágio sutil de aviso nas bordas: entra em HP ≤ 22% e só sai acima de 25% (histerese).</summary>
        public static bool ShouldLatchWarning(float hpPercent, bool wasActive)
        {
            if (hpPercent <= WarningEnterThreshold) return true;
            if (wasActive && hpPercent <= WarningExitThreshold) return true;
            return false;
        }

        /// <summary>Estágio crítico com pulso carmesim forte: entra em HP ≤ 12% e só sai acima de 14% (histerese).</summary>
        public static bool ShouldLatchCritical(float hpPercent, bool wasActive)
        {
            if (hpPercent <= CriticalEnterThreshold) return true;
            if (wasActive && hpPercent <= CriticalExitThreshold) return true;
            return false;
        }

        public static float WarningImageAlpha(float pulse, float visibility)
        {
            return Mathf.Lerp(WarningAlphaMin, WarningAlphaMax, Mathf.Clamp01(pulse)) * Mathf.Clamp01(visibility);
        }

        public static bool ShouldSuppress(bool heroMissing, bool heroDead, bool cutsceneOrVideo, bool rewind, bool loading)
        {
            return heroMissing || heroDead || cutsceneOrVideo || rewind || loading;
        }

        public static bool ShouldSuppress(bool heroMissing, bool heroDead, bool cutsceneOrVideo, bool rewind, bool loading, bool fullMenuOpen)
        {
            return ShouldSuppress(heroMissing, heroDead, cutsceneOrVideo, rewind, loading) || fullMenuOpen;
        }

        /// <summary>O pulso acelera conforme o HP se aproxima de 0 (pânico suave, ainda lub-dub).</summary>
        public static float PulseRate(float hpPercent)
        {
            float danger = 1f - Mathf.Clamp01(hpPercent / EnterThreshold);
            return Mathf.Lerp(BasePulseRate, MaxPulseRate, danger);
        }

        public static float ComputePulse(float unscaledTime, float rate)
        {
            if (rate <= 0f) rate = BasePulseRate;
            float t = (unscaledTime * rate) % 1f;
            if (t < 0f) t += 1f;
            float beat1 = Mathf.Exp(-Mathf.Pow((t - Beat1Center) * 14f, 2f));
            float beat2 = Mathf.Exp(-Mathf.Pow((t - Beat2Center) * 16f, 2f)) * 0.7f;
            return Mathf.Clamp01(beat1 + beat2);
        }

        public static float ImageAlpha(float pulse, float visibility)
        {
            return Mathf.Lerp(AlphaMin, AlphaMax, Mathf.Clamp01(pulse)) * Mathf.Clamp01(visibility);
        }

        /// <summary>Fade linear de ~0,4 s. <paramref name="snapHide"/> zera na hora (vídeo / loading).</summary>
        public static float StepVisibility(float current, bool wantVisible, bool snapHide, float dt)
        {
            if (snapHide) return 0f;
            float target = wantVisible ? 1f : 0f;
            current = Mathf.Clamp01(current);
            if (FadeSeconds <= 0f || dt >= FadeSeconds) return target;
            if (dt <= 0f) return current;
            float step = dt / FadeSeconds;
            if (current < target) return Mathf.Min(target, current + step);
            if (current > target) return Mathf.Max(target, current - step);
            return current;
        }

        /// <summary>
        /// Tamanho do overlay para preencher a tela inteira sem esticar a arte (cover / scale-and-crop).
        /// </summary>
        public static Vector2 CoverSize(float texW, float texH, float screenW, float screenH)
        {
            if (texW <= 0.01f || texH <= 0.01f || screenW <= 0.01f || screenH <= 0.01f)
                return new Vector2(Mathf.Max(0f, screenW), Mathf.Max(0f, screenH));
            float texAspect = texW / texH;
            float screenAspect = screenW / screenH;
            if (screenAspect > texAspect)
                return new Vector2(screenW, screenW / texAspect);
            return new Vector2(screenH * texAspect, screenH);
        }
    }
}
