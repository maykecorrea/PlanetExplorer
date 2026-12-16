using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Regras puras (sem UnityEngine) do visual das barras de vida de combate:
    /// efeito de cor animado ("gradiente CSS" / brilho varrendo) das barras sobre a cabeça dos monstros,
    /// e a linha do tempo de entrada/saída + pulso de vida baixa da barra épica de Boss.
    /// </summary>
    public static class CombatBarVisualRules
    {
        // ===== Monstros: brilho que corre pela barra =====
        /// <summary>Velocidade do fluxo de cor ao longo da barra (ciclos por segundo).</summary>
        public const float MobFlowSpeed = 0.55f;
        /// <summary>Velocidade da varredura de luz (passagens por segundo).</summary>
        public const float MobSweepSpeed = 0.42f;
        /// <summary>Largura da faixa de luz da varredura (fração da barra).</summary>
        public const float MobSweepWidth = 0.16f;

        private static float Frac(float v) => v - (float)Math.Floor(v);

        /// <summary>Deslocamento de fase estável por barra (0..1) para os monstros não pulsarem todos juntos.</summary>
        /// <summary>Barra de mob: redesenha se HP/cor mudou ou se o intervalo do redesenho animado venceu.</summary>
        /// <summary>Boss sumiu mas a saída animada da barra ainda roda (ou começa neste quadro): não desativar o objeto.</summary>
        public static bool BossBarHoldsActiveForOutro(bool bossOn, bool wasOn, float outroT) => !bossOn && (wasOn || outroT >= 0f);

        public static bool ShimmerShouldRebuild(bool valuesChanged, float now, float nextRebuildAt) => valuesChanged || now >= nextRebuildAt;

        public static float PhaseOffsetFor(int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u;
                h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }

        /// <summary>
        /// Multiplicador de brilho (≈0.72..1.35) num ponto <paramref name="u"/> (0..1 ao longo do preenchimento)
        /// no instante <paramref name="time"/>. Combina uma onda suave de cor que flui com uma faixa de luz que varre.
        /// A cor base (que indica a vida) é multiplicada por este valor, então o matiz do HP nunca muda.
        /// </summary>
        public static float MobShimmer(float u, float time, float phaseOffset)
        {
            float wave = 0.5f + 0.5f * (float)Math.Sin((u * 1.6f - time * MobFlowSpeed + phaseOffset) * Math.PI * 2.0);
            // varredura: a faixa atravessa a barra e descansa um pouco fora dela
            float sweepPos = Frac(time * MobSweepSpeed + phaseOffset * 0.7f) * 1.6f - 0.3f;
            float d = (u - sweepPos) / MobSweepWidth;
            float sweep = (float)Math.Exp(-d * d);
            float v = 0.80f + 0.16f * wave + 0.36f * sweep;
            return v < 0.6f ? 0.6f : (v > 1.4f ? 1.4f : v);
        }

        /// <summary>Brilho especular vertical (0..1) na altura <paramref name="v"/> (0 base, 1 topo) para dar volume.</summary>
        public static float VerticalGloss(float v)
        {
            if (v > 0.55f) return 0.10f + 0.22f * (v - 0.55f) / 0.45f;
            return 0.10f * (1f - v / 0.55f) - 0.10f * (v < 0.2f ? 1f : 0f);
        }

        // ===== Boss: entrada, saída e pulso =====
        public const float BossIntroSeconds = 0.85f;
        public const float BossOutroSeconds = 0.55f;
        public const float BossLowHpThreshold = 0.25f;

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        /// <summary>Progresso 0..1 da entrada com desaceleração (ease-out cúbico).</summary>
        public static float BossIntroEase(float introTime)
        {
            float t = Clamp01(introTime / BossIntroSeconds);
            float k = 1f - t;
            return 1f - k * k * k;
        }

        /// <summary>Fração do preenchimento revelada na entrada: a vida "enche" da esquerda durante a introdução.</summary>
        public static float BossIntroFillReveal(float introTime)
        {
            float t = Clamp01((introTime - 0.15f) / 0.60f);
            float k = 1f - t;
            return 1f - k * k * k;
        }

        /// <summary>Escala horizontal da moldura na entrada: começa esticada a partir do centro (0.35 → 1) com leve overshoot.</summary>
        public static float BossIntroScaleX(float introTime)
        {
            float t = Clamp01(introTime / BossIntroSeconds);
            const float c1 = 1.2f, c3 = c1 + 1f;
            float k = t - 1f;
            float e = 1f + c3 * k * k * k + c1 * k * k;
            return 0.35f + 0.65f * e;
        }

        public static float BossIntroAlpha(float introTime) => Clamp01(introTime / (BossIntroSeconds * 0.45f));

        public static float BossOutroAlpha(float outroTime) => 1f - Clamp01(outroTime / BossOutroSeconds);

        /// <summary>Intensidade 0..1 do pulso de vida baixa (0 acima do limite; cresce conforme a vida cai).</summary>
        public static float BossLowHpPulse(float hp01, float time)
        {
            if (hp01 <= 0f || hp01 > BossLowHpThreshold) return 0f;
            float depth = 1f - hp01 / BossLowHpThreshold;           // 0 no limite, 1 perto de morrer
            float beat = 0.5f + 0.5f * (float)Math.Sin(time * (5.5f + 3f * depth) );
            return (0.35f + 0.65f * beat) * (0.45f + 0.55f * depth);
        }

        /// <summary>Um marcador de fase em <paramref name="mark"/> (0..1) já foi ultrapassado quando a vida está abaixo dele.</summary>
        public static bool PhaseMarkPassed(float hp01, float mark) => hp01 <= mark + 0.0001f;
    
        // ===== Monstros: gradiente multicolorido fluindo (estilo CSS animated gradient) =====
        /// <summary>Velocidade do fluxo de matiz ao longo da barra (ciclos por segundo).</summary>
        public const float MobHueFlowSpeed = 0.28f;
        /// <summary>Deslocamento máximo de matiz (fração do círculo, 0.075 ≈ 27°) para cada lado.</summary>
        public const float MobHueSwing = 0.075f;

        /// <summary>
        /// Deslocamento de matiz (-MobHueSwing..+MobHueSwing) em <paramref name="u"/> no instante <paramref name="time"/>.
        /// Duas ondas de períodos diferentes somadas dão um fluxo orgânico que nunca repete de forma óbvia.
        /// </summary>
        public static float MobHueShift(float u, float time, float phaseOffset)
        {
            double a = (u * 1.35f - time * MobHueFlowSpeed + phaseOffset) * Math.PI * 2.0;
            double b = (u * 2.7f + time * MobHueFlowSpeed * 0.63f + phaseOffset * 1.7f) * Math.PI * 2.0;
            return MobHueSwing * (float)(0.68 * Math.Sin(a) + 0.32 * Math.Sin(b));
        }

        private static float Hue2Rgb(float p, float q, float t)
        {
            if (t < 0f) t += 1f;
            if (t > 1f) t -= 1f;
            if (t < 1f / 6f) return p + (q - p) * 6f * t;
            if (t < 0.5f) return q;
            if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
            return p;
        }

        /// <summary>
        /// Cor base do HP com o matiz deslocado por <paramref name="hueShift"/> (círculo 0..1), preservando
        /// saturação, valor e alfa: a família de cor da faixa de vida (vermelho, laranja de elite...) continua legível.
        /// </summary>
        public static void ShiftHue(float r, float g, float b, float hueShift, out float or, out float og, out float ob)
        {
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            float d = max - min;
            if (d < 1e-5f || Math.Abs(hueShift) < 1e-6f) { or = r; og = g; ob = b; return; }
            float h;
            if (max == r) h = (g - b) / d + (g < b ? 6f : 0f);
            else if (max == g) h = (b - r) / d + 2f;
            else h = (r - g) / d + 4f;
            h = Frac(h / 6f + hueShift);
            float s = d / max, v = max;
            float p = v * (1f - s), q = v * (1f - Frac(h * 6f) * s), t = v * (1f - (1f - Frac(h * 6f)) * s);
            int i = (int)Math.Floor(h * 6f) % 6;
            switch (i)
            {
                case 0: or = v; og = t; ob = p; break;
                case 1: or = q; og = v; ob = p; break;
                case 2: or = p; og = v; ob = t; break;
                case 3: or = p; og = q; ob = v; break;
                case 4: or = t; og = p; ob = v; break;
                default: or = v; og = p; ob = q; break;
            }
        }
}
}
