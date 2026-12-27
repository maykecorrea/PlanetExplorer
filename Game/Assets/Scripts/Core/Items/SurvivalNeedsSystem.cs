using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Relatório de um passo de atualização do Sistema de Fome e Sede (somente o personagem principal/líder).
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
    /// Motor puro (zero UnityEngine) do Sistema de Sobrevivência: Fome e Sede exclusivamente para o
    /// personagem principal controlado pelo jogador (índice 0 do esquadrão), sincronizado ao Relógio
    /// do Sol Central Cósmico e pausado enquanto a tripulação está dentro da Nave-Mãe.
    ///
    /// Regras oficiais:
    /// - Apenas o líder/personagem do jogador (PlayerSquad[0]) sente Fome e Sede (0 a 100).
    /// - Companheiros da party (índices >= 1) e reservas permanecem sempre saciados (100/100) e nunca
    ///   sofrem dreno, alertas, penalidade de desidratação ou morte por inanição/desidratação.
    /// - Dentro da Nave-Mãe (IsInsideMotherShip == true), Fome e Sede não drenam nem para o herói.
    /// - Ao trocar de personagem controlado ([TAB]), Fome/Sede/Escudo de Hidratação acompanham o
    ///   slot ativo para evitar reset indevido ou companheiro faminto fora de tela.
    /// - Se o personagem principal ficar sem comer E sem beber (Fome == 0 e Sede == 0) -> GAME OVER,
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
        /// Mantém um companheiro da party/reserva totalmente saciado e livre de Fome/Sede.
        /// </summary>
        public static void KeepCompanionSatiated(CombatUnitState unit)
        {
            if (unit == null) return;
            unit.Hunger = MaxNeed;
            unit.Thirst = MaxNeed;
            unit.DiedFromStarvationOrDehydration = false;
            unit.SurvivalNeedsInitialized = true;
        }

        /// <summary>
        /// Inicializa Fome/Sede no líder (índice 0) e mantém todos os demais membros da party
        /// e reservas permanentemente saciados (sem Fome/Sede).
        /// </summary>
        public static void EnsureSquadCompanionsSatiated(
            IList<CombatUnitState> playerSquad,
            IEnumerable<CombatUnitState> reserveSquad = null)
        {
            if (playerSquad != null)
            {
                for (int i = 0; i < playerSquad.Count; i++)
                {
                    var u = playerSquad[i];
                    if (u == null) continue;
                    if (i == 0) EnsureInitialized(u);
                    else KeepCompanionSatiated(u);
                }
            }
            if (reserveSquad != null)
            {
                foreach (var r in reserveSquad)
                    KeepCompanionSatiated(r);
            }
        }

        /// <summary>
        /// Transfere Fome, Sede e Escudo de Hidratação do líder anterior para o novo líder ao trocar
        /// personagem controlado ([TAB]), mantendo o antigo líder (agora companheiro) saciado em 100/100.
        /// </summary>
        public static void TransferLeaderNeedsOnSwap(CombatUnitState previousLeader, CombatUnitState newLeader)
        {
            if (previousLeader == null || newLeader == null || ReferenceEquals(previousLeader, newLeader))
                return;

            EnsureInitialized(previousLeader);
            EnsureInitialized(newLeader);

            newLeader.Hunger = ClampNeed(previousLeader.Hunger);
            newLeader.Thirst = ClampNeed(previousLeader.Thirst);
            newLeader.HydrationShieldHours = previousLeader.HydrationShieldHours;
            newLeader.HydrationDrainReduction = previousLeader.HydrationDrainReduction;
            newLeader.HydrationSourceName = previousLeader.HydrationSourceName ?? "";
            newLeader.DiedFromStarvationOrDehydration = false;
            newLeader.SurvivalNeedsInitialized = true;

            KeepCompanionSatiated(previousLeader);
            previousLeader.HydrationShieldHours = 0f;
            previousLeader.HydrationDrainReduction = 0f;
            previousLeader.HydrationSourceName = "";
        }

        /// <summary>
        /// Garante que, após um Game Over com retorno ao último Checkpoint, o líder não volte
        /// preso em um loop instantâneo de morte por fome/sede e mantém companheiros em 100/100.
        /// </summary>
        public static void EnsurePostRewindSafeMinimum(IEnumerable<CombatUnitState> units)
        {
            if (units == null) return;
            int idx = 0;
            foreach (var u in units)
            {
                if (u == null) { idx++; continue; }
                if (idx == 0)
                {
                    EnsureInitialized(u);
                    if (u.Hunger < PostRewindSafeMinimum) u.Hunger = PostRewindSafeMinimum;
                    if (u.Thirst < PostRewindSafeMinimum) u.Thirst = PostRewindSafeMinimum;
                    u.DiedFromStarvationOrDehydration = false;
                }
                else
                {
                    KeepCompanionSatiated(u);
                }
                idx++;
            }
        }

        /// <summary>
        /// Aplica o desgaste de Fome e Sede correspondente às horas cósmicas decorridas no Sol Central
        /// EXCLUSIVAMENTE para o personagem principal/líder (índice 0). Companheiros (índices >= 1) são
        /// sempre mantidos em 100/100 sem alertas nem morte por Fome/Sede.
        /// </summary>
        public static SurvivalTickReport ApplyCosmicHoursDrain(
            IList<CombatUnitState> squad,
            float cosmicHoursElapsed,
            bool isSleeping = false)
        {
            var report = new SurvivalTickReport();
            if (squad == null || squad.Count == 0)
                return report;

            for (int i = 1; i < squad.Count; i++)
                KeepCompanionSatiated(squad[i]);

            if (cosmicHoursElapsed <= 0f)
                return report;

            var hero = squad[0];
            if (hero == null)
                return report;
            EnsureInitialized(hero);

            if (!hero.IsAlive)
            {
                if (hero.DiedFromStarvationOrDehydration)
                {
                    string deadHeroName = hero.DisplayNameWithStars;
                    report.TriggerGameOver = true;
                    report.GameOverReason = $"GAME OVER — {deadHeroName} morreu de Fome e Sede! Retornando ao último Checkpoint...";
                }
                return report;
            }

            float mult = isSleeping ? SleepDrainMultiplier : 1.0f;
            float baseHungerDrain = HungerDrainPerCosmicHour * cosmicHoursElapsed * mult;
            float baseThirstDrain = ThirstDrainPerCosmicHour * cosmicHoursElapsed * mult;

            float prevHunger = hero.Hunger;
            float prevThirst = hero.Thirst;

            float hDrain = baseHungerDrain * (prevThirst <= 0.01f ? ExhaustionCrossMultiplier : 1f);
            float hydrationShieldMult = DrinkAndHydrationSystem.ComputeEffectiveThirstDrainMultiplier(hero);
            float tDrain = baseThirstDrain * hydrationShieldMult * (prevHunger <= 0.01f ? ExhaustionCrossMultiplier : 1f);

            hero.Hunger = ClampNeed(hero.Hunger - hDrain);
            hero.Thirst = ClampNeed(hero.Thirst - tDrain);
            DrinkAndHydrationSystem.TickHydrationShield(hero, cosmicHoursElapsed);

            if (Math.Abs(hero.Hunger - prevHunger) > 0.0001f || Math.Abs(hero.Thirst - prevThirst) > 0.0001f)
                report.AnyChanged = true;

            // Avisos de limiar (10% e 25%) apenas para o personagem principal — checa crítico antes de baixo para não perder aviso ao pular de >25% para <=10%
            if (prevHunger > CriticalWarningThreshold && hero.Hunger <= CriticalWarningThreshold)
                report.WarningMessages.Add($"FOME CRÍTICA em {hero.DisplayNameWithStars} ({hero.Hunger:0}%)!");
            else if (prevHunger > LowWarningThreshold && hero.Hunger <= LowWarningThreshold)
                report.WarningMessages.Add($"{hero.DisplayNameWithStars} está com Fome ({hero.Hunger:0}%)! Alimente-se logo.");

            if (prevThirst > CriticalWarningThreshold && hero.Thirst <= CriticalWarningThreshold)
                report.WarningMessages.Add($"SEDE CRÍTICA em {hero.DisplayNameWithStars} ({hero.Thirst:0}%)!");
            else if (prevThirst > LowWarningThreshold && hero.Thirst <= LowWarningThreshold)
                report.WarningMessages.Add($"{hero.DisplayNameWithStars} está com Sede ({hero.Thirst:0}%)! Beba água logo.");

            // Regra oficial: ficou sem comer E sem beber (Fome == 0 e Sede == 0) -> MORRE e GAME OVER!
            if (hero.Hunger <= 0.01f && hero.Thirst <= 0.01f)
            {
                hero.Hunger = 0f;
                hero.Thirst = 0f;
                hero.HydrationShieldHours = 0f;
                hero.HydrationDrainReduction = 0f;
                hero.HydrationSourceName = "";
                hero.CurrentHp = 0;
                hero.IsDowned = true;
                if (!hero.IsPermanentlyDead)
                    hero.DownedRoundsRemaining = 3;
                hero.DiedFromStarvationOrDehydration = true;
                report.AnyChanged = true;

                string heroName = hero.DisplayNameWithStars;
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
