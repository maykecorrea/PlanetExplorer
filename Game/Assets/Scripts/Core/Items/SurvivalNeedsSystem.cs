using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Relatório de um passo de atualização do Sistema de Fome e Sede (herói + personagens secundários).
    /// </summary>
    public sealed class SurvivalTickReport
    {
        public bool AnyChanged;
        public bool TriggerGameOver;
        public string GameOverReason;
        public readonly List<string> WarningMessages = new List<string>();
        public readonly List<string> SecondaryDeathUnitIds = new List<string>();
        public readonly List<string> SecondaryDeathMessages = new List<string>();
    }

    /// <summary>
    /// Motor puro (zero UnityEngine) do Sistema de Sobrevivência: Fome e Sede para o Personagem Principal
    /// e todos os Personagens Secundários do esquadrão, sincronizado ao Relógio do Sol Central Cósmico.
    ///
    /// Regras oficiais:
    /// - Fome e Sede vão de 0 a 100 (100 = satisfeito/hidratado; 0 = faminto/desidratado).
    /// - Drenam gradualmente conforme as horas cósmicas passam (e de forma moderada durante 12h de sono).
    /// - Se um personagem ficar sem comer E sem beber (Fome == 0 e Sede == 0), ele morre.
    /// - Se o personagem principal (ou todo o esquadrão) morrer de Fome e Sede -> GAME OVER,
    ///   retornando automaticamente ao último Checkpoint.
    /// </summary>
    public static class SurvivalNeedsSystem
    {
        public const float MaxNeed = 100f;
        public const float LowWarningThreshold = 25f;
        public const float CriticalWarningThreshold = 10f;

        /// <summary>Consumo de Fome por 1 hora cósmica ativa (~31h cósmicas de 100 até 0).</summary>
        public const float HungerDrainPerCosmicHour = 3.2f;
        /// <summary>Consumo de Sede por 1 hora cósmica ativa (~22.7h cósmicas de 100 até 0).</summary>
        public const float ThirstDrainPerCosmicHour = 4.4f;
        /// <summary>Multiplicador suave durante sono de 12h (~13.4 Fome e ~18.5 Sede em 12h).</summary>
        public const float SleepDrainMultiplier = 0.35f;
        /// <summary>Se uma das necessidades já chegou a 0, a outra acelera 1.5x por exaustão.</summary>
        public const float ExhaustionCrossMultiplier = 1.5f;
        /// <summary>Mínimo seguro restaurado após Game Over / rewind para checkpoint (evita loop de morte).</summary>
        public const float PostRewindSafeMinimum = 45f;

        public static void EnsureInitialized(CombatUnitState unit)
        {
            if (unit == null) return;
            if (!unit.SurvivalNeedsInitialized)
            {
                if (unit.Hunger <= 0.01f && unit.Thirst <= 0.01f && !unit.DiedFromStarvationOrDehydration)
                {
                    unit.Hunger = MaxNeed;
                    unit.Thirst = MaxNeed;
                }
                else
                {
                    unit.Hunger = ClampNeed(unit.Hunger);
                    unit.Thirst = ClampNeed(unit.Thirst);
                }
                unit.SurvivalNeedsInitialized = true;
            }
            else
            {
                unit.Hunger = ClampNeed(unit.Hunger);
                unit.Thirst = ClampNeed(unit.Thirst);
            }
        }

        public static void EnsureInitialized(IEnumerable<CombatUnitState> units)
        {
            if (units == null) return;
            foreach (var u in units)
                EnsureInitialized(u);
        }

        /// <summary>
        /// Garante que, após um Game Over com retorno ao último Checkpoint, o esquadrão não volte
        /// preso em um loop instantâneo de morte por fome/sede.
        /// </summary>
        public static void EnsurePostRewindSafeMinimum(IEnumerable<CombatUnitState> units)
        {
            if (units == null) return;
            foreach (var u in units)
            {
                if (u == null) continue;
                EnsureInitialized(u);
                if (u.Hunger < PostRewindSafeMinimum) u.Hunger = PostRewindSafeMinimum;
                if (u.Thirst < PostRewindSafeMinimum) u.Thirst = PostRewindSafeMinimum;
                u.DiedFromStarvationOrDehydration = false;
            }
        }

        /// <summary>
        /// Aplica o desgaste de Fome e Sede correspondente às horas cósmicas decorridas no Sol Central
        /// para o Herói Principal (índice 0) e todos os Personagens Secundários (índices >= 1).
        /// </summary>
        public static SurvivalTickReport ApplyCosmicHoursDrain(
            IList<CombatUnitState> squad,
            float cosmicHoursElapsed,
            bool isSleeping = false)
        {
            var report = new SurvivalTickReport();
            if (squad == null || squad.Count == 0 || cosmicHoursElapsed <= 0f)
                return report;

            float mult = isSleeping ? SleepDrainMultiplier : 1.0f;
            float baseHungerDrain = HungerDrainPerCosmicHour * cosmicHoursElapsed * mult;
            float baseThirstDrain = ThirstDrainPerCosmicHour * cosmicHoursElapsed * mult;

            int aliveUnits = 0;
            bool leaderDiedNow = false;
            bool leaderAlreadyDeadFromSurvival = false;

            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u == null) continue;
                EnsureInitialized(u);

                bool isLeader = i == 0;
                if (!u.IsAlive)
                {
                    if (isLeader && u.DiedFromStarvationOrDehydration)
                        leaderAlreadyDeadFromSurvival = true;
                    continue;
                }

                float prevHunger = u.Hunger;
                float prevThirst = u.Thirst;

                float hDrain = baseHungerDrain * (prevThirst <= 0.01f ? ExhaustionCrossMultiplier : 1f);
                float hydrationShieldMult = DrinkAndHydrationSystem.ComputeEffectiveThirstDrainMultiplier(u);
                float tDrain = baseThirstDrain * hydrationShieldMult * (prevHunger <= 0.01f ? ExhaustionCrossMultiplier : 1f);

                u.Hunger = ClampNeed(u.Hunger - hDrain);
                u.Thirst = ClampNeed(u.Thirst - tDrain);
                DrinkAndHydrationSystem.TickHydrationShield(u, cosmicHoursElapsed);

                if (Math.Abs(u.Hunger - prevHunger) > 0.0001f || Math.Abs(u.Thirst - prevThirst) > 0.0001f)
                    report.AnyChanged = true;

                // Avisos de limiar (25% e 10%)
                if (prevHunger > LowWarningThreshold && u.Hunger <= LowWarningThreshold)
                    report.WarningMessages.Add($"⚠ {u.DisplayNameWithStars} está com Fome ({u.Hunger:0}%)! Alimente-se logo.");
                else if (prevHunger > CriticalWarningThreshold && u.Hunger <= CriticalWarningThreshold)
                    report.WarningMessages.Add($"⚠ FOME CRÍTICA em {u.DisplayNameWithStars} ({u.Hunger:0}%)!");

                if (prevThirst > LowWarningThreshold && u.Thirst <= LowWarningThreshold)
                    report.WarningMessages.Add($"⚠ {u.DisplayNameWithStars} está com Sede ({u.Thirst:0}%)! Beba água logo.");
                else if (prevThirst > CriticalWarningThreshold && u.Thirst <= CriticalWarningThreshold)
                    report.WarningMessages.Add($"⚠ SEDE CRÍTICA em {u.DisplayNameWithStars} ({u.Thirst:0}%)!");

                // Regra oficial: ficou sem comer E sem beber (Fome == 0 e Sede == 0) -> MORRE!
                if (u.Hunger <= 0.01f && u.Thirst <= 0.01f)
                {
                    u.Hunger = 0f;
                    u.Thirst = 0f;
                    u.HydrationShieldHours = 0f;
                    u.HydrationDrainReduction = 0f;
                    u.HydrationSourceName = "";
                    u.CurrentHp = 0;
                    u.IsDowned = true;
                    u.DiedFromStarvationOrDehydration = true;
                    report.AnyChanged = true;

                    if (isLeader)
                    {
                        leaderDiedNow = true;
                    }
                    else
                    {
                        report.SecondaryDeathUnitIds.Add(u.UnitId ?? string.Empty);
                        report.SecondaryDeathMessages.Add($"💀 {u.DisplayNameWithStars} morreu de Fome e Sede!");
                    }
                }
                else
                {
                    aliveUnits++;
                }
            }

            if (leaderDiedNow || (aliveUnits == 0 && (report.SecondaryDeathUnitIds.Count > 0 || leaderAlreadyDeadFromSurvival)))
            {
                string heroName = squad[0] != null ? squad[0].DisplayNameWithStars : "Herói";
                report.TriggerGameOver = true;
                report.GameOverReason = $"GAME OVER — {heroName} morreu de Fome e Sede! Retornando ao último Checkpoint...";
            }

            return report;
        }

        /// <summary>
        /// Resolve quanto de Fome e Sede um item do catálogo restaura (mesmo que não tenha preenchido explicitamente).
        /// </summary>
        public static void ResolveNutritionValues(ItemDefinition def, out float hunger, out float thirst)
        {
            hunger = 0f;
            thirst = 0f;
            if (def == null) return;

            hunger = Math.Max(0f, def.RestoreHunger);
            thirst = Math.Max(0f, def.RestoreThirst);

            if (hunger > 0f || thirst > 0f)
                return;

            if (def.Category == ItemCategory.Food)
            {
                if (def.IsDrink)
                {
                    thirst = 60f;
                }
                else if (def.IsSpecialFood)
                {
                    hunger = 95f;
                    thirst = 75f;
                }
                else
                {
                    hunger = 55f;
                    thirst = 10f;
                }
            }
            else if (def.Category == ItemCategory.Consumable && def.IsMedicalSupply)
            {
                // Poções líquidas hidratam levemente ao serem bebidas
                thirst = 12f;
            }
        }

        /// <summary>
        /// Aplica a restauração de Fome e/ou Sede em uma unidade (herói ou personagem secundário).
        /// </summary>
        public static bool ApplyConsumption(CombatUnitState unit, ItemDefinition def, out float hungerAdded, out float thirstAdded)
        {
            hungerAdded = 0f;
            thirstAdded = 0f;
            if (unit == null || def == null || !unit.IsAlive)
                return false;

            EnsureInitialized(unit);
            ResolveNutritionValues(def, out float hVal, out float tVal);
            if (hVal <= 0f && tVal <= 0f)
                return false;

            float beforeH = unit.Hunger;
            float beforeT = unit.Thirst;

            if (hVal > 0f)
                unit.Hunger = ClampNeed(unit.Hunger + hVal);
            if (tVal > 0f)
                unit.Thirst = ClampNeed(unit.Thirst + tVal);

            hungerAdded = Math.Max(0f, unit.Hunger - beforeH);
            thirstAdded = Math.Max(0f, unit.Thirst - beforeT);
            return hungerAdded > 0.01f || thirstAdded > 0.01f;
        }

        public static string FormatNeedsDeltaSuffix(float hungerAdded, float thirstAdded)
        {
            bool h = hungerAdded >= 0.5f;
            bool t = thirstAdded >= 0.5f;
            if (!h && !t) return string.Empty;
            if (h && t) return $" (+{hungerAdded:0} Fome, +{thirstAdded:0} Sede)";
            if (h) return $" (+{hungerAdded:0} Fome)";
            return $" (+{thirstAdded:0} Sede)";
        }

        private static float ClampNeed(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return MaxNeed;
            if (value < 0f) return 0f;
            if (value > MaxNeed) return MaxNeed;
            return value;
        }
    }
}
