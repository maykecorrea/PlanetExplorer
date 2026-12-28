using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Categoria de leitura do número flutuante (independente do elemento, que define a cor).</summary>
    public enum DamagePopupCategory
    {
        Normal = 0,
        Critical = 1,
        Heal = 2,
        Status = 3,
        Defensive = 4 // esquiva / bloqueio
    }

    /// <summary>Parâmetros de movimento/escala de um número flutuante.</summary>
    public struct DamagePopupStyle
    {
        public DamagePopupCategory Category;
        public float Scale;
        public float Duration;
        public float RiseSpeed;
        public float PopPeak;
        /// <summary>0..1: quanto o crítico clareia o mesmo matiz (sem puxar para ouro). Físico permanece 0 (branco).</summary>
        public float CritBrighten;
        public float ShakeAmplitude;
        public float ShakeSeconds;
        /// <summary>Camadas de contorno: 8 (normal) ou 4 cardeais (modo leve).</summary>
        public int OutlineLayers;
    }

    /// <summary>
    /// Estilo por tipo do número de dano (normal, crítico, cura, status, defensivo), puro e testável.
    /// Os valores de Normal/Defensivo são exatamente os que o popup já usava; crítico, cura e status ganham identidade própria:
    /// - Crítico: maior, sobe mais rápido, "pop" mais forte, mesmo matiz clareado e um tremor curto.
    /// - Cura: sobe devagar e fica mais tempo, pop suave.
    /// - Status: menor e mais lento (texto, não número), pop discreto.
    /// Modo leve: 4 camadas de contorno em vez de 8 e sem tremor.
    /// </summary>
    public static class DamagePopupStyleCatalog
    {
        public const float ElementCritBrighten = 0.30f;
        public const int FullOutlineLayers = 8;
        public const int CheapOutlineLayers = 4;

        public static DamagePopupCategory Classify(DamagePopupKind kind, bool isCritical, bool isHeadshot)
        {
            if (kind == DamagePopupKind.Dodge || kind == DamagePopupKind.Block) return DamagePopupCategory.Defensive;
            if (kind == DamagePopupKind.Heal || kind == DamagePopupKind.Mana) return DamagePopupCategory.Heal;
            if (kind == DamagePopupKind.Status) return DamagePopupCategory.Status;
            if (kind == DamagePopupKind.IncomingEnemyCrit || isCritical || isHeadshot) return DamagePopupCategory.Critical;
            return DamagePopupCategory.Normal;
        }

        public static DamagePopupStyle Resolve(DamagePopupKind kind, bool isCritical, bool isHeadshot, bool cheap)
        {
            var s = new DamagePopupStyle
            {
                Category = Classify(kind, isCritical, isHeadshot),
                OutlineLayers = cheap ? CheapOutlineLayers : FullOutlineLayers
            };
            switch (s.Category)
            {
                case DamagePopupCategory.Critical:
                    s.Scale = isHeadshot ? 1.42f : 1.30f;
                    s.Duration = 1.25f;
                    s.RiseSpeed = 2.05f;
                    s.PopPeak = 1.45f;
                    // Físico permanece branco e dano recebido (vermelho/carmesim) não clareia para rosa-salmão.
                    s.CritBrighten = (kind == DamagePopupKind.Physical
                                      || kind == DamagePopupKind.IncomingEnemyDamage
                                      || kind == DamagePopupKind.IncomingEnemyCrit)
                        ? 0f
                        : ElementCritBrighten;
                    s.ShakeAmplitude = cheap ? 0f : 0.045f;
                    s.ShakeSeconds = 0.16f;
                    break;
                case DamagePopupCategory.Heal:
                    s.Scale = 1.05f;
                    s.Duration = 1.15f;
                    s.RiseSpeed = 1.30f;
                    s.PopPeak = 1.14f;
                    break;
                case DamagePopupCategory.Status:
                    s.Scale = 0.86f;
                    s.Duration = 1.30f;
                    s.RiseSpeed = 1.10f;
                    s.PopPeak = 1.10f;
                    break;
                case DamagePopupCategory.Defensive:
                    s.Scale = 0.92f;
                    s.Duration = 1.00f;
                    s.RiseSpeed = 1.68f;
                    s.PopPeak = 1.24f;
                    break;
                default:
                    s.Scale = 1.05f;
                    s.Duration = 1.00f;
                    s.RiseSpeed = 1.68f;
                    s.PopPeak = 1.24f;
                    break;
            }
            return s;
        }

        /// <summary>Cor final: a do elemento, clareada no crítico sem trocar o matiz. Físico permanece branco.</summary>
        public static Color ApplyTint(Color elementColor, DamagePopupStyle style)
            => ElementalColorPalette.BrightenSameHue(elementColor, style.CritBrighten);
    }
}
