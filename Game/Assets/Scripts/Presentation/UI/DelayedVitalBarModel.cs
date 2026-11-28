using System;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Lógica pura (testável em EditMode, sem UnityEngine) da barra de HP/MP com perda atrasada:
    /// - <see cref="Front"/>: barra principal; persegue o valor real com suavização exponencial (ou salta no modo leve).
    /// - <see cref="Ghost"/>: barra fantasma (rastro). Na perda, fica parada onde a barra estava por
    ///   <see cref="HoldSeconds"/> e depois escorre até a principal, mais rápido quando o buraco é grande.
    ///   Golpes seguidos reiniciam a espera, então o rastro mostra o dano somado da sequência.
    /// - Na cura, o fantasma marca o novo valor (prévia da cura) e a principal sobe até ele.
    /// Valores sempre em fração 0..1.
    /// </summary>
    public sealed class DelayedVitalBarModel
    {
        public const float DefaultHoldSeconds = 0.45f;
        public const float DefaultDrainPerSecond = 0.35f;
        public const float DefaultDrainGapBoost = 2.6f;
        public const float DefaultFrontSharpness = 16f;
        public const float Epsilon = 0.0005f;

        /// <summary>Tempo parado do fantasma depois de uma perda (s).</summary>
        public float HoldSeconds = DefaultHoldSeconds;
        /// <summary>Velocidade mínima de escoamento do fantasma (fração da barra por segundo).</summary>
        public float DrainPerSecond = DefaultDrainPerSecond;
        /// <summary>Velocidade extra proporcional ao tamanho do rastro (ease-out: começa rápido e desacelera).</summary>
        public float DrainGapBoost = DefaultDrainGapBoost;
        /// <summary>Rigidez da suavização da barra principal (1/s). 0 = salta direto.</summary>
        public float FrontSharpness = DefaultFrontSharpness;
        /// <summary>Modo leve: a barra principal salta direto pro valor (o fantasma continua, custa 1 fillAmount).</summary>
        public bool Cheap;

        public float Target { get; private set; }
        public float Front { get; private set; }
        public float Ghost { get; private set; }
        public float HoldRemaining { get; private set; }

        /// <summary>True enquanto a barra principal ainda está subindo para o valor curado (pinta o fantasma como cura).</summary>
        public bool HealPreviewActive => Target - Front > Epsilon;

        /// <summary>True enquanto há algo a animar (a view pode pular trabalho quando false).</summary>
        public bool IsAnimating => Math.Abs(Target - Front) > Epsilon || Ghost - Front > Epsilon;

        public DelayedVitalBarModel(float initial = 1f)
        {
            Snap(initial);
        }

        /// <summary>Coloca tudo no valor sem animação (troca de herói, primeira leitura, renascimento).</summary>
        public void Snap(float value)
        {
            float v = Sanitize(value);
            Target = v;
            Front = v;
            Ghost = v;
            HoldRemaining = 0f;
        }

        /// <summary>Informa o novo valor real (0..1). Chamar sempre que ler o HP/MP; repetir o mesmo valor é barato.</summary>
        public void SetTarget(float value)
        {
            float v = Sanitize(value);
            if (Math.Abs(v - Target) < 0.00001f) return;

            if (v < Target)
            {
                // Perda: o rastro nasce onde a barra estava visível e a espera recomeça (empilha golpes seguidos).
                Ghost = Math.Max(Ghost, Front);
                HoldRemaining = HoldSeconds;
            }
            Target = v;
        }

        /// <summary>Avança a animação. Usar tempo não escalado (o HUD anima mesmo com o jogo pausado/câmera lenta).</summary>
        public void Step(float dt)
        {
            if (!(dt > 0f)) return;

            // Barra principal
            if (Cheap || FrontSharpness <= 0f)
            {
                Front = Target;
            }
            else
            {
                float k = 1f - (float)Math.Exp(-FrontSharpness * dt);
                Front += (Target - Front) * k;
                if (Math.Abs(Target - Front) < Epsilon) Front = Target;
            }

            // Fantasma: nunca abaixo da principal nem do alvo (na cura ele marca o alvo).
            float floor = Math.Max(Front, Target);
            if (Ghost <= floor)
            {
                Ghost = floor;
                HoldRemaining = 0f;
                return;
            }

            if (HoldRemaining > 0f)
            {
                HoldRemaining -= dt;
                if (HoldRemaining > 0f) return;
                dt = -HoldRemaining; // usa o tempo que sobrou neste quadro
                HoldRemaining = 0f;
            }

            float gap = Ghost - floor;
            float speed = DrainPerSecond + gap * DrainGapBoost;
            Ghost = Math.Max(floor, Ghost - speed * dt);
            if (Ghost - floor < Epsilon) Ghost = floor;
        }

        private static float Sanitize(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return 0f;
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
