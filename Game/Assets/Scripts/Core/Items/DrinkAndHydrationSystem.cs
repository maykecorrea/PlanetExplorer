using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Arquétipo funcional de uma bebida no Sistema de Hidratação &amp; Bebidas de Planet Discover.
    /// </summary>
    public enum BeverageKind
    {
        None = 0,
        PureWater = 1,       // Águas, nascentes e isotônicos (alta hidratação + longo Escudo de Hidratação)
        NaturalJuice = 2,    // Sucos, néctares e vitaminas lácteas (Sede + Fome leve + cura HP + buffs suaves)
        StimulantBrew = 3,   // Cafés e energéticos de plasma (Sede + impulso imediato de CT + Velocidade/Agilidade)
        ArcaneInfusion = 4,  // Chás, infusões herbais e elixires místicos (Sede + MAG/MP Máx + purificação de debuffs)
        TavernElixir = 5     // Cervejas de Koor, cidras e hidroméis reais (Sede + buffs de combate robustos empilháveis com comida sólida)
    }

    /// <summary>
    /// Perfil de purificação de estados negativos ao beber certas bebidas medicinais/criogênicas/arcanas.
    /// </summary>
    public enum DrinkCleanseMode
    {
        None = 0,
        MinorFatigue = 1,    // Remove Lentidão (Slow) e Sono (Sleep)
        ThermalAndVenom = 2, // Remove Queimadura (Burn) e Veneno/Radiação (Poison)
        MindAndVenom = 3,    // Remove Veneno (Poison), Silêncio (Silence) e Cegueira (Blind)
        FullPurify = 4       // Remove todos os debuffs de combate ativos (Burn, Poison, Slow, Blind, Silence, Sleep, Immobilize, Disable)
    }

    /// <summary>
    /// Estado fisiológico atual de hidratação da unidade em combate e exploração.
    /// </summary>
    public enum HydrationStateTier
    {
        SevereDehydration = 0, // Sede <= 10%: -2 VEL, -6% Acerto
        Dehydrated = 1,        // Sede 11%..25%: -1 VEL
        Normal = 2,            // Sede 26%..100% sem Escudo de Hidratação ativo: neutro
        ShieldedHydrated = 3   // Escudo de Hidratação ativo + Sede >= 50%: +1 VEL, +4% Acerto e drenagem de sede reduzida
    }

    /// <summary>
    /// Motor puro C# (zero UnityEngine) da Lógica Completa de Bebidas &amp; Hidratação:
    /// - 5 arquétipos reais de bebidas (<see cref="BeverageKind"/>) empilháveis com pratos sólidos;
    /// - Escudo de Hidratação que reduz a taxa de drenagem de Sede por horas cósmicas e concede bônus de Vigor Hidratado (+1 VEL, +4% Acerto);
    /// - Penalidades reais de desidratação quando a Sede cai para &lt;= 25% ou &lt;= 10%;
    /// - Purificação de debuffs negativos em águas astrais, tônicos criogênicos, infusões herbais e elixires reais;
    /// - Impulso imediato de CT (Charge Time) em bebidas estimulantes (café cósmico, energético de plasma, cidra e hidromel).
    /// </summary>
    public static class DrinkAndHydrationSystem
    {
        public const float ShieldedHydratedMinThirst = 50f;
        public const float MaxHydrationDrainReduction = 0.70f;
        public const float MaxHydrationShieldHours = 24f;

        public const int ShieldedHydratedSpeedBonus = 1;
        public const float ShieldedHydratedHitBonus = 0.04f;
        public const int DehydratedSpeedPenalty = -1;
        public const int SevereDehydrationSpeedPenalty = -2;
        public const float SevereDehydrationHitPenalty = -0.06f;

        /// <summary>
        /// Retorna o estado fisiológico de hidratação atual de uma unidade.
        /// Unidades sem inicialização de sobrevivência (ex.: inimigos) retornam <see cref="HydrationStateTier.Normal"/>.
        /// </summary>
        public static HydrationStateTier GetHydrationState(CombatUnitState unit)
        {
            if (unit == null || !unit.IsPlayerTeam)
                return HydrationStateTier.Normal;

            float thirst = unit.Thirst;
            if (thirst <= SurvivalNeedsSystem.CriticalWarningThreshold)
                return HydrationStateTier.SevereDehydration;
            if (thirst <= SurvivalNeedsSystem.LowWarningThreshold)
                return HydrationStateTier.Dehydrated;
            if (unit.HydrationShieldHours > 0.01f && thirst >= ShieldedHydratedMinThirst)
                return HydrationStateTier.ShieldedHydrated;
            return HydrationStateTier.Normal;
        }

        public static int GetHydrationSpeedModifier(CombatUnitState unit)
        {
            switch (GetHydrationState(unit))
            {
                case HydrationStateTier.ShieldedHydrated:  return ShieldedHydratedSpeedBonus;
                case HydrationStateTier.Dehydrated:        return DehydratedSpeedPenalty;
                case HydrationStateTier.SevereDehydration: return SevereDehydrationSpeedPenalty;
                default:                                   return 0;
            }
        }

        public static float GetHydrationHitModifier(CombatUnitState unit)
        {
            switch (GetHydrationState(unit))
            {
                case HydrationStateTier.ShieldedHydrated:  return ShieldedHydratedHitBonus;
                case HydrationStateTier.SevereDehydration: return SevereDehydrationHitPenalty;
                default:                                   return 0f;
            }
        }

        /// <summary>
        /// Multiplicador efetivo aplicado ao dreno de Sede (ex.: 0.65f quando o escudo reduz 35% da perda de sede).
        /// </summary>
        public static float ComputeEffectiveThirstDrainMultiplier(CombatUnitState unit)
        {
            if (unit == null || unit.HydrationShieldHours <= 0.01f || unit.HydrationDrainReduction <= 0.001f)
                return 1f;
            float clamped = Math.Max(0f, Math.Min(MaxHydrationDrainReduction, unit.HydrationDrainReduction));
            return 1f - clamped;
        }

        /// <summary>
        /// Avança o relógio do Escudo de Hidratação conforme as horas cósmicas do Sol Central passam.
        /// </summary>
        public static void TickHydrationShield(CombatUnitState unit, float cosmicHoursElapsed)
        {
            if (unit == null || cosmicHoursElapsed <= 0f || unit.HydrationShieldHours <= 0f)
                return;

            unit.HydrationShieldHours = Math.Max(0f, unit.HydrationShieldHours - cosmicHoursElapsed);
            if (unit.HydrationShieldHours <= 0.001f)
            {
                unit.HydrationShieldHours = 0f;
                unit.HydrationDrainReduction = 0f;
                unit.HydrationSourceName = "";
            }
        }

        /// <summary>
        /// Resolve os parâmetros oficiais do Escudo de Hidratação de uma bebida (com bônus automático para versões ★ Reserva/Obra-Prima).
        /// </summary>
        public static void ResolveHydrationShield(ItemDefinition def, out float drainReduction, out float durationHours)
        {
            drainReduction = 0f;
            durationHours = 0f;
            if (def == null || !def.IsDrink)
                return;

            if (def.HydrationDrainReduction > 0f || def.HydrationShieldHours > 0f)
            {
                drainReduction = Math.Max(0f, Math.Min(MaxHydrationDrainReduction, def.HydrationDrainReduction));
                durationHours = Math.Max(0f, Math.Min(MaxHydrationShieldHours, def.HydrationShieldHours));
                return;
            }

            // Fallback coerente para qualquer bebida sem campos explícitos
            switch (def.BeverageKind)
            {
                case BeverageKind.PureWater:
                    drainReduction = 0.25f; durationHours = 5f; break;
                case BeverageKind.NaturalJuice:
                    drainReduction = 0.25f; durationHours = 6f; break;
                case BeverageKind.StimulantBrew:
                    drainReduction = 0.20f; durationHours = 5f; break;
                case BeverageKind.ArcaneInfusion:
                    drainReduction = 0.30f; durationHours = 7f; break;
                case BeverageKind.TavernElixir:
                    drainReduction = 0.35f; durationHours = 8f; break;
                default:
                    drainReduction = 0.20f; durationHours = 4f; break;
            }
            if (def.IsSuperiorQuality)
            {
                drainReduction = Math.Min(MaxHydrationDrainReduction, drainReduction + 0.10f);
                durationHours = Math.Min(MaxHydrationShieldHours, durationHours + 4f);
            }
        }

        /// <summary>
        /// Aplica ou fortalece o Escudo de Hidratação na unidade ao consumir uma bebida.
        /// Nunca rebaixa uma proteção mais forte ainda ativa.
        /// </summary>
        public static bool ApplyHydrationShield(
            CombatUnitState unit,
            ItemDefinition def,
            out float reductionApplied,
            out float hoursApplied)
        {
            reductionApplied = 0f;
            hoursApplied = 0f;
            if (unit == null || def == null || !def.IsDrink || !unit.IsAlive)
                return false;

            ResolveHydrationShield(def, out float newRed, out float newHours);
            if (newRed <= 0.001f || newHours <= 0.01f)
                return false;

            bool improved = newRed > unit.HydrationDrainReduction + 0.001f
                            || newHours > unit.HydrationShieldHours + 0.25f;

            unit.HydrationDrainReduction = Math.Max(unit.HydrationDrainReduction, newRed);
            unit.HydrationShieldHours = Math.Min(MaxHydrationShieldHours, Math.Max(unit.HydrationShieldHours, newHours));
            if (improved || string.IsNullOrEmpty(unit.HydrationSourceName))
                unit.HydrationSourceName = def.Name ?? "";

            reductionApplied = unit.HydrationDrainReduction;
            hoursApplied = unit.HydrationShieldHours;
            return true;
        }

        /// <summary>
        /// Verifica se a unidade possui algum debuff removível pelo modo de purificação desta bebida.
        /// </summary>
        public static bool HasCleanseableStatus(CombatUnitState unit, DrinkCleanseMode mode)
        {
            if (unit?.Statuses == null || mode == DrinkCleanseMode.None)
                return false;

            for (int i = 0; i < unit.Statuses.Count; i++)
            {
                var st = unit.Statuses[i];
                if (st != null && st.RemainingSeconds > 0f && MatchesCleanseMode(st.Type, mode))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Remove da unidade os debuffs correspondentes ao perfil de purificação da bebida.
        /// </summary>
        public static List<StatusEffectType> ApplyDrinkCleanse(CombatUnitState unit, DrinkCleanseMode mode)
        {
            var removed = new List<StatusEffectType>();
            if (unit?.Statuses == null || mode == DrinkCleanseMode.None)
                return removed;

            for (int i = unit.Statuses.Count - 1; i >= 0; i--)
            {
                var st = unit.Statuses[i];
                if (st == null || !MatchesCleanseMode(st.Type, mode)) continue;
                removed.Add(st.Type);
                unit.Statuses.RemoveAt(i);
            }
            return removed;
        }

        public static bool MatchesCleanseMode(StatusEffectType type, DrinkCleanseMode mode)
        {
            switch (mode)
            {
                case DrinkCleanseMode.MinorFatigue:
                    return type == StatusEffectType.Slow || type == StatusEffectType.Sleep;
                case DrinkCleanseMode.ThermalAndVenom:
                    return type == StatusEffectType.Burn || type == StatusEffectType.Poison;
                case DrinkCleanseMode.MindAndVenom:
                    return type == StatusEffectType.Poison || type == StatusEffectType.Silence || type == StatusEffectType.Blind;
                case DrinkCleanseMode.FullPurify:
                    return type == StatusEffectType.Burn
                        || type == StatusEffectType.Poison
                        || type == StatusEffectType.Slow
                        || type == StatusEffectType.Stun
                        || type == StatusEffectType.Blind
                        || type == StatusEffectType.Silence
                        || type == StatusEffectType.Sleep
                        || type == StatusEffectType.Immobilize
                        || type == StatusEffectType.Disable;
                default:
                    return false;
            }
        }

        public static string GetBeverageKindLabel(BeverageKind kind, bool english = false)
        {
            switch (kind)
            {
                case BeverageKind.PureWater:      return english ? "Pure Water / Isotonic" : "Água & Isotônico";
                case BeverageKind.NaturalJuice:   return english ? "Juice / Cosmic Dairy" : "Suco & Vitamina";
                case BeverageKind.StimulantBrew:  return english ? "Stimulant Brew" : "Café & Energético";
                case BeverageKind.ArcaneInfusion: return english ? "Arcane Infusion" : "Infusão Arcana";
                case BeverageKind.TavernElixir:   return english ? "Cosmic Tavern Brew" : "Bebida de Taverna";
                default:                          return english ? "Beverage" : "Bebida";
            }
        }

        public static string GetCleanseModeSummary(DrinkCleanseMode mode, bool english = false)
        {
            switch (mode)
            {
                case DrinkCleanseMode.MinorFatigue:
                    return english ? "Cleanses Slow/Sleep" : "Limpa Lentidão/Sono";
                case DrinkCleanseMode.ThermalAndVenom:
                    return english ? "Cleanses Burn/Poison" : "Limpa Queimadura/Veneno";
                case DrinkCleanseMode.MindAndVenom:
                    return english ? "Cleanses Poison/Silence/Blind" : "Limpa Veneno/Silêncio/Cegueira";
                case DrinkCleanseMode.FullPurify:
                    return english ? "Purifies all combat debuffs" : "Purifica todos os debuffs";
                default:
                    return "";
            }
        }

        public static string GetHydrationStateLabel(HydrationStateTier tier, bool english = false)
        {
            switch (tier)
            {
                case HydrationStateTier.ShieldedHydrated:
                    return english ? "Hydration Shield (+1 SPD, +4% Hit)" : "Vigor Hidratado (+1 VEL, +4% Acerto)";
                case HydrationStateTier.Dehydrated:
                    return english ? "Thirsty (-1 SPD)" : "Com Sede (-1 VEL)";
                case HydrationStateTier.SevereDehydration:
                    return english ? "Severe Dehydration (-2 SPD, -6% Hit)" : "Desidratação Crítica (-2 VEL, -6% Acerto)";
                default:
                    return english ? "Hydrated" : "Hidratado";
            }
        }

        public static string FormatDrinkExtrasSummary(ItemDefinition def, bool english = false)
        {
            if (def == null || !def.IsDrink) return "";
            var parts = new List<string>(4);
            ResolveHydrationShield(def, out float red, out float hrs);
            if (red > 0.001f && hrs > 0.1f)
            {
                int pct = (int)Math.Round(red * 100f);
                parts.Add(english
                    ? $"Hydration Shield (-{pct}% thirst drain · {hrs:0}h)"
                    : $"Escudo Hidratação (-{pct}% sede · {hrs:0}h)");
            }
            if (def.CtBoost > 0.5f)
                parts.Add($"+{def.CtBoost:0}% CT");
            string cleanse = GetCleanseModeSummary(def.DrinkCleanse, english);
            if (!string.IsNullOrEmpty(cleanse))
                parts.Add(cleanse);
            return string.Join(" · ", parts);
        }
    }
}
