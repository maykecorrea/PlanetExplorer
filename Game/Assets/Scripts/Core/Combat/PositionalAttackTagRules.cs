using System;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Classificação hierárquica de impacto posicional (Frente / Flanco / Costas × Normal / Crítico).
    /// Segue a lógica canônica de 3 arcos de <see cref="RelativeArc"/> e <see cref="FFXIEnvironmentAndPhysicsSystem"/>.
    /// </summary>
    public enum PositionalHitTier
    {
        None = 0,
        FrontNormal = 1,
        FlankNormal = 2,
        BackNormal = 3,
        FrontCritical = 4,
        FlankCritical = 5,
        BackCritical = 6
    }

    /// <summary>
    /// Bônus de combate direcional (dano mínimo/máximo/médio e chance adicional de crítico)
    /// derivado da posição relativa do atacante em torno do alvo (Frente, Flanco ou Costas/Traseira).
    /// </summary>
    public readonly struct PositionalCombatBonus
    {
        public readonly RelativeArc Arc;
        public readonly float MinDamageMultiplier;
        public readonly float MaxDamageMultiplier;
        public readonly float AverageDamageMultiplier;
        public readonly float BonusCritChance;

        public bool IsRearAttack => Arc == RelativeArc.Back;
        public bool IsFlankAttack => Arc == RelativeArc.Flank;

        public PositionalCombatBonus(
            RelativeArc arc,
            float minDamageMultiplier,
            float maxDamageMultiplier,
            float bonusCritChance)
        {
            Arc = arc;
            MinDamageMultiplier = minDamageMultiplier;
            MaxDamageMultiplier = maxDamageMultiplier;
            AverageDamageMultiplier = (minDamageMultiplier + maxDamageMultiplier) * 0.5f;
            BonusCritChance = bonusCritChance;
        }
    }

    /// <summary>
    /// Especificação visual e textual imutável da tag posicional acoplada diretamente acima
    /// do número flutuante de dano (<c>FRONT</c>/<c>FLANK</c>/<c>BACK</c> e
    /// <c>FRONT CRITICAL</c>/<c>FLANK CRITICAL</c>/<c>BACK CRITICAL</c> localizados nos 7 idiomas).
    /// </summary>
    public readonly struct PositionalHitTagSpec
    {
        public readonly PositionalHitTier Tier;
        public readonly RelativeArc Arc;
        public readonly bool IsCritical;
        public readonly bool HasTag;
        public readonly string Text;
        public readonly string BannerSubtitle;
        public readonly float TextR;
        public readonly float TextG;
        public readonly float TextB;
        public readonly float GlowR;
        public readonly float GlowG;
        public readonly float GlowB;
        public readonly float GlowAlpha;
        public readonly float OutlineR;
        public readonly float OutlineG;
        public readonly float OutlineB;
        public readonly float RelativeScale;
        public readonly float VerticalOffset;
        public readonly float PopupScaleBoost;
        public readonly bool Italic;

        public bool IsRearAttack => Arc == RelativeArc.Back;
        public bool IsFlankAttack => Arc == RelativeArc.Flank;
        public bool IsFrontAttack => Arc == RelativeArc.Front;

        public PositionalHitTagSpec(
            PositionalHitTier tier,
            RelativeArc arc,
            bool isCritical,
            bool hasTag,
            string text,
            string bannerSubtitle,
            float textR, float textG, float textB,
            float glowR, float glowG, float glowB, float glowAlpha,
            float outlineR, float outlineG, float outlineB,
            float relativeScale,
            float verticalOffset,
            float popupScaleBoost,
            bool italic)
        {
            Tier = tier;
            Arc = arc;
            IsCritical = isCritical;
            HasTag = hasTag;
            Text = text ?? string.Empty;
            BannerSubtitle = bannerSubtitle ?? string.Empty;
            TextR = textR;
            TextG = textG;
            TextB = textB;
            GlowR = glowR;
            GlowG = glowG;
            GlowB = glowB;
            GlowAlpha = glowAlpha;
            OutlineR = outlineR;
            OutlineG = outlineG;
            OutlineB = outlineB;
            RelativeScale = relativeScale;
            VerticalOffset = verticalOffset;
            PopupScaleBoost = popupScaleBoost;
            Italic = italic;
        }
    }

    /// <summary>
    /// Regras puras (C# sem UnityEngine) para tags posicionais de combate Frente / Flanco / Costas (Traseira)
    /// em golpes normais e críticos:
    /// - Distingue visual e mecanicamente os 3 arcos (<see cref="RelativeArc.Front"/>,
    ///   <see cref="RelativeArc.Flank"/> e <see cref="RelativeArc.Back"/>), incluindo a hierarquia completa
    ///   de críticos posicionais (<c>FRONT CRITICAL</c>, <c>FLANK CRITICAL</c>, <c>BACK CRITICAL</c>) nos 7 idiomas oficiais.
    /// - Centraliza os bônus oficiais de crítico e multiplicador direcional (alinhados com
    ///   <see cref="FFXIEnvironmentAndPhysicsSystem"/> e <see cref="TacticalTerrainRules"/>) para que todas as fases
    ///   (Khar-Dûn, Vael-Mora, Fases 3–6, Terra Nova e Mundo dos Sonhos) compartilhem a mesma física posicional.
    /// </summary>
    public static class PositionalAttackTagRules
    {
        public const float FrontCritChanceBonus = 0.00f;
        public const float FlankCritChanceBonus = 0.06f;
        public const float BackCritChanceBonus = 0.18f;

        /// <summary>
        /// Somente números reais de dano (&gt; 0, categoria de dano e sem rótulo customizado de status/aviso)
        /// recebem a tag posicional acoplada acima do número.
        /// </summary>
        public static bool ShouldAttachPositionalTag(
            int damageAmount,
            bool isNonDamageCategory,
            bool hasCustomLabel)
        {
            return damageAmount > 0 && !isNonDamageCategory && !hasCustomLabel;
        }

        /// <summary>
        /// Retorna o bônus canônico de combate direcional (multiplicadores min/max/médio + bônus de crítico)
        /// para Frente, Flanco ou Costas/Traseira.
        /// </summary>
        public static PositionalCombatBonus ResolveCombatBonus(RelativeArc arc, int attackerDex = 0)
        {
            var (minMult, maxMult) = FFXIEnvironmentAndPhysicsSystem.ComputeDirectionalBounds(arc, attackerDex);
            float critBonus;
            switch (arc)
            {
                case RelativeArc.Back:
                    critBonus = BackCritChanceBonus;
                    break;
                case RelativeArc.Flank:
                    critBonus = FlankCritChanceBonus;
                    break;
                default:
                    critBonus = FrontCritChanceBonus;
                    break;
            }
            return new PositionalCombatBonus(arc, minMult, maxMult, critBonus);
        }

        /// <summary>
        /// Sorteia o multiplicador direcional respeitando a faixa canônica do arco (Frente 0,90–1,08 |
        /// Flanco 1,12–1,36 | Costas 1,30–1,65+).
        /// </summary>
        public static float RollDirectionalDamageMultiplier(RelativeArc arc, int attackerDex, Random rng)
        {
            var bonus = ResolveCombatBonus(arc, attackerDex);
            double r = rng != null ? rng.NextDouble() : 0.5;
            return (float)(bonus.MinDamageMultiplier + (bonus.MaxDamageMultiplier - bonus.MinDamageMultiplier) * r);
        }

        /// <summary>
        /// Classifica o tier posicional do impacto (Normal vs Crítico × Frente/Flanco/Costas).
        /// </summary>
        public static PositionalHitTier ResolveTier(RelativeArc arc, bool isCritical, bool isHeadshot = false)
        {
            bool crit = isCritical || isHeadshot;
            switch (arc)
            {
                case RelativeArc.Back:
                    return crit ? PositionalHitTier.BackCritical : PositionalHitTier.BackNormal;
                case RelativeArc.Flank:
                    return crit ? PositionalHitTier.FlankCritical : PositionalHitTier.FlankNormal;
                default:
                    return crit ? PositionalHitTier.FrontCritical : PositionalHitTier.FrontNormal;
            }
        }

        /// <summary>
        /// Retorna o texto localizado da tag posicional (normal ou crítica) nos 7 idiomas oficiais do jogo.
        /// </summary>
        public static string GetLocalizedTagText(RelativeArc arc, bool isCritical, GameLanguage language)
        {
            if (isCritical)
            {
                switch (language)
                {
                    case GameLanguage.BR:
                    case GameLanguage.PT:
                        switch (arc)
                        {
                            case RelativeArc.Back:  return "CRÍTICO TRASEIRO";
                            case RelativeArc.Flank: return "CRÍTICO LATERAL";
                            default:                return "CRÍTICO FRONTAL";
                        }
                    case GameLanguage.CH:
                        switch (arc)
                        {
                            case RelativeArc.Back:  return "背击暴击";
                            case RelativeArc.Flank: return "侧击暴击";
                            default:                return "正面暴击";
                        }
                    case GameLanguage.FR:
                        switch (arc)
                        {
                            case RelativeArc.Back:  return "CRITIQUE DOS";
                            case RelativeArc.Flank: return "CRITIQUE FLANC";
                            default:                return "CRITIQUE FRONTAL";
                        }
                    case GameLanguage.AL:
                        switch (arc)
                        {
                            case RelativeArc.Back:  return "RÜCKEN-KRIT";
                            case RelativeArc.Flank: return "FLANKEN-KRIT";
                            default:                return "FRONT-KRIT";
                        }
                    case GameLanguage.AR:
                        switch (arc)
                        {
                            case RelativeArc.Back:  return "حرج خلفي";
                            case RelativeArc.Flank: return "حرج جانبي";
                            default:                return "حرج أمامي";
                        }
                    default:
                        switch (arc)
                        {
                            case RelativeArc.Back:  return "BACK CRITICAL";
                            case RelativeArc.Flank: return "FLANK CRITICAL";
                            default:                return "FRONT CRITICAL";
                        }
                }
            }

            switch (language)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    switch (arc)
                    {
                        case RelativeArc.Back:  return "COSTAS";
                        case RelativeArc.Flank: return "FLANCO";
                        default:                return "FRENTE";
                    }
                case GameLanguage.CH:
                    switch (arc)
                    {
                        case RelativeArc.Back:  return "背击";
                        case RelativeArc.Flank: return "侧击";
                        default:                return "正面";
                    }
                case GameLanguage.FR:
                    switch (arc)
                    {
                        case RelativeArc.Back:  return "DOS";
                        case RelativeArc.Flank: return "FLANC";
                        default:                return "FACE";
                    }
                case GameLanguage.AL:
                    switch (arc)
                    {
                        case RelativeArc.Back:  return "RÜCKEN";
                        case RelativeArc.Flank: return "FLANKE";
                        default:                return "FRONT";
                    }
                case GameLanguage.AR:
                    switch (arc)
                    {
                        case RelativeArc.Back:  return "خلف";
                        case RelativeArc.Flank: return "جانب";
                        default:                return "أمام";
                    }
                default:
                    switch (arc)
                    {
                        case RelativeArc.Back:  return "BACK";
                        case RelativeArc.Flank: return "FLANK";
                        default:                return "FRONT";
                    }
            }
        }

        /// <summary>
        /// Subtítulo ornamental exibido no banner hardcore de Golpe Crítico quando o acerto tem arco posicional conhecido.
        /// </summary>
        public static string GetLocalizedBannerSubtitle(RelativeArc arc, GameLanguage language)
        {
            string core = GetLocalizedTagText(arc, isCritical: true, language: language);
            return $"✦ {core} ✦";
        }

        /// <summary>
        /// Resolve a especificação visual completa da tag posicional acima do número flutuante.
        /// </summary>
        public static PositionalHitTagSpec ResolveTag(
            RelativeArc arc,
            bool isCritical,
            bool isHeadshot,
            GameLanguage language,
            bool showFrontNormalTag = true)
        {
            bool crit = isCritical || isHeadshot;
            var tier = ResolveTier(arc, isCritical, isHeadshot);
            if (!crit && arc == RelativeArc.Front && !showFrontNormalTag)
            {
                return new PositionalHitTagSpec(
                    PositionalHitTier.None, arc, false, false, string.Empty, string.Empty,
                    1f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f,
                    0f, 0f, 1f, italic: true);
            }

            string text = GetLocalizedTagText(arc, crit, language);
            string subtitle = crit ? GetLocalizedBannerSubtitle(arc, language) : string.Empty;

            switch (tier)
            {
                // BACK CRITICAL — núcleo branco-rubi incandescente + halo carmesim-dourado explosivo (maior escala/destaque!)
                case PositionalHitTier.BackCritical:
                    return new PositionalHitTagSpec(
                        tier, arc, true, true, text, subtitle,
                        textR: 1.00f, textG: 0.96f, textB: 0.93f,
                        glowR: 1.00f, glowG: 0.28f, glowB: 0.24f, glowAlpha: 0.92f,
                        outlineR: 0.26f, outlineG: 0.03f, outlineB: 0.05f,
                        relativeScale: 0.78f,
                        verticalOffset: 0.48f,
                        popupScaleBoost: 1.12f,
                        italic: true);

                // FLANK CRITICAL — núcleo branco-celeste + halo ciano-dourado elétrico
                case PositionalHitTier.FlankCritical:
                    return new PositionalHitTagSpec(
                        tier, arc, true, true, text, subtitle,
                        textR: 0.96f, textG: 1.00f, textB: 1.00f,
                        glowR: 0.22f, glowG: 0.88f, glowB: 1.00f, glowAlpha: 0.86f,
                        outlineR: 0.03f, outlineG: 0.14f, outlineB: 0.24f,
                        relativeScale: 0.71f,
                        verticalOffset: 0.45f,
                        popupScaleBoost: 1.05f,
                        italic: true);

                // FRONT CRITICAL — núcleo branco puro incandescente + halo dourado-platina (idêntico ao estilo da referência)
                case PositionalHitTier.FrontCritical:
                    return new PositionalHitTagSpec(
                        tier, arc, true, true, text, subtitle,
                        textR: 1.00f, textG: 0.99f, textB: 0.94f,
                        glowR: 1.00f, glowG: 0.82f, glowB: 0.34f, glowAlpha: 0.82f,
                        outlineR: 0.14f, outlineG: 0.10f, outlineB: 0.04f,
                        relativeScale: 0.65f,
                        verticalOffset: 0.43f,
                        popupScaleBoost: 1.00f,
                        italic: true);

                // BACK (normal) — laranja-carmesim ardente para sinalizar bônus traseiro imediato
                case PositionalHitTier.BackNormal:
                    return new PositionalHitTagSpec(
                        tier, arc, false, true, text, string.Empty,
                        textR: 1.00f, textG: 0.48f, textB: 0.32f,
                        glowR: 1.00f, glowG: 0.24f, glowB: 0.16f, glowAlpha: 0.56f,
                        outlineR: 0.16f, outlineG: 0.03f, outlineB: 0.03f,
                        relativeScale: 0.56f,
                        verticalOffset: 0.37f,
                        popupScaleBoost: 1.04f,
                        italic: true);

                // FLANK (normal) — ciano-elétrico limpo para destacar ataque lateral
                case PositionalHitTier.FlankNormal:
                    return new PositionalHitTagSpec(
                        tier, arc, false, true, text, string.Empty,
                        textR: 0.45f, textG: 0.93f, textB: 1.00f,
                        glowR: 0.18f, glowG: 0.74f, glowB: 0.96f, glowAlpha: 0.48f,
                        outlineR: 0.03f, outlineG: 0.10f, outlineB: 0.18f,
                        relativeScale: 0.50f,
                        verticalOffset: 0.35f,
                        popupScaleBoost: 1.01f,
                        italic: true);

                // FRONT (normal) — âmbar-dourado compacto e discreto logo acima do dano (como `FRONT` na referência)
                default:
                    return new PositionalHitTagSpec(
                        PositionalHitTier.FrontNormal, arc, false, true, text, string.Empty,
                        textR: 0.98f, textG: 0.79f, textB: 0.40f,
                        glowR: 0.92f, glowG: 0.62f, glowB: 0.18f, glowAlpha: 0.34f,
                        outlineR: 0.12f, outlineG: 0.07f, outlineB: 0.02f,
                        relativeScale: 0.44f,
                        verticalOffset: 0.33f,
                        popupScaleBoost: 1.00f,
                        italic: true);
            }
        }
    }
}
