using System;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Combat
{
    public sealed class MonsterRankCombatProfile
    {
        public MonsterCombatRank Rank;
        public string DisplayLabel;
        public float HpMultiplier;
        public float AtkMultiplier;
        public float DefMultiplier;
        public float XpMultiplier;
        public float GoldMultiplier;
        public float DropChanceMultiplier;
    }

    public sealed class HealingPotionTierSpec
    {
        public string ItemId;
        public string DisplayName;
        public int Tier;
        public float HealPercentPerSecond; // ex: 0.035f = 3.5% da Vida Máxima por segundo
        public float DurationSeconds;
        public float ManaPercentPerSecond; // ex: 0.010f = 1.0% da Mana Máxima por segundo (sobe por Tier!)
        public float ManaDurationSeconds;  // ex: 15s -> 15% Mana total na T1
        public int BasePrice;
        public float TotalPercentRestored => HealPercentPerSecond * DurationSeconds;
        public float TotalManaPercentRestored => ManaPercentPerSecond * ManaDurationSeconds;
    }

    public sealed class ManaPotionTierSpec
    {
        public string ItemId;
        public string DisplayName;
        public int Tier;
        public float ManaPercentPerSecond; // ex: 0.035f = 3.5% da Mana Máxima por segundo (igual à Poção de Vida!)
        public float DurationSeconds;
        public int BasePrice;
        public float TotalManaPercentRestored => ManaPercentPerSecond * DurationSeconds;
    }

    public sealed class EarlyCombatSimulationOutcome
    {
        public bool HeroWon;
        public int HeroRemainingHp;
        public int EnemyRemainingHp;
        public int HeroAvgHitDamage;
        public int EnemyAvgHitDamage;
        public int RoundsElapsed;
        public int TotalPotionHpHealed;
    }

    /// <summary>
    /// Sistema Oficial de Balanceamento Inicial & Curva de Perigo por Nível (Planet Discover):
    /// - Dano inicial pequeno e legível (1, 2, 3...) para sensação clássica de RPG tático.
    /// - Diferença de nível com risco real:
    ///     * Lv. 1 vs Lv. 1 = luta justa (2–3 dano por golpe; 1ª batalha sobe direto pro Lv. 2!).
    ///     * Lv. 1 vs Lv. 2 = difícil mas vencível com críticos/flanco + Poção de Vida T1 (% HP/s)!
    ///     * Lv. 1 vs Lv. 3 = MORTE CERTA (DEATH!) — quase não arranha (1 dano) e cai em 2–3 golpes!
    /// - Poções de Vida e Poções de Mana recuperam % do recurso máximo por segundo (T1 = 3.5%/s por 10s = 35%).
    /// - Progressão de XP: 1ª batalha -> Lv. 2; depois 3+ batalhas -> Lv. 3; cada nível exige mais.
    /// </summary>
    public static class CombatEarlyGameBalanceSystem
    {
        /// <summary>Balanceamento Global Oficial: monstros/bosses com +150% Vida (2,5×) e +50% Defesa (1,5×); herói com −50% movimento (0,5×) e −75% attack speed (0,25× → intervalo 4×).</summary>
        public const float GlobalMonsterHpMultiplier = 2.50f;
        public const float GlobalMonsterDefMultiplier = 1.50f;
        public const float GlobalHeroMoveSpeedMultiplier = 0.50f;
        public const float GlobalHeroAttackSpeedMultiplier = 0.25f;
        public const float GlobalHeroAttackIntervalMultiplier = 4.00f;

        public static readonly HealingPotionTierSpec[] HealingPotionTiers =
        {
            new HealingPotionTierSpec { ItemId = "pot_heal",    DisplayName = "Poção de Vida Inicial (T1)",      Tier = 1, HealPercentPerSecond = 0.035f, DurationSeconds = 10f, ManaPercentPerSecond = 0f, ManaDurationSeconds = 0f, BasePrice = 35 },
            new HealingPotionTierSpec { ItemId = "pot_heal_t2", DisplayName = "Poção de Vida Refinada (T2)",     Tier = 2, HealPercentPerSecond = 0.050f, DurationSeconds = 10f, ManaPercentPerSecond = 0f, ManaDurationSeconds = 0f, BasePrice = 95 },
            new HealingPotionTierSpec { ItemId = "pot_heal_t3", DisplayName = "Elixir Vital de Éter (T3)",       Tier = 3, HealPercentPerSecond = 0.065f, DurationSeconds = 12f, ManaPercentPerSecond = 0f, ManaDurationSeconds = 0f, BasePrice = 240 },
            new HealingPotionTierSpec { ItemId = "pot_heal_t4", DisplayName = "Soro Solar Concentrado (T4)",     Tier = 4, HealPercentPerSecond = 0.085f, DurationSeconds = 12f, ManaPercentPerSecond = 0f, ManaDurationSeconds = 0f, BasePrice = 620 },
            new HealingPotionTierSpec { ItemId = "pot_heal_t5", DisplayName = "Néctar da Nebulosa (T5)",         Tier = 5, HealPercentPerSecond = 0.110f, DurationSeconds = 14f, ManaPercentPerSecond = 0f, ManaDurationSeconds = 0f, BasePrice = 1550 },
            new HealingPotionTierSpec { ItemId = "pot_heal_t6", DisplayName = "Elixir Primordial de ANU (T6)",   Tier = 6, HealPercentPerSecond = 0.145f, DurationSeconds = 15f, ManaPercentPerSecond = 0f, ManaDurationSeconds = 0f, BasePrice = 3800 }
        };

        public static readonly ManaPotionTierSpec[] ManaPotionTiers =
        {
            new ManaPotionTierSpec { ItemId = "pot_mana",      DisplayName = "Poção de Mana Inicial (T1)",     Tier = 1, ManaPercentPerSecond = 0.035f, DurationSeconds = 10f, BasePrice = 45 },
            new ManaPotionTierSpec { ItemId = "pot_mana_rare", DisplayName = "Poção de Mana Estelar [Rara]",   Tier = 4, ManaPercentPerSecond = 0.085f, DurationSeconds = 12f, BasePrice = 1200 }
        };

        public static HealingPotionTierSpec GetHealingPotionSpec(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            if (string.Equals(itemId, "pot_heal_t1", StringComparison.OrdinalIgnoreCase))
                return HealingPotionTiers[0];
            if (string.Equals(itemId, "pot_heal_high", StringComparison.OrdinalIgnoreCase))
                return HealingPotionTiers[2];
            for (int i = 0; i < HealingPotionTiers.Length; i++)
            {
                if (string.Equals(HealingPotionTiers[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return HealingPotionTiers[i];
            }
            return null;
        }

        public static ManaPotionTierSpec GetManaPotionSpec(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            if (string.Equals(itemId, "pot_mana_t1", StringComparison.OrdinalIgnoreCase))
                return ManaPotionTiers[0];
            for (int i = 0; i < ManaPotionTiers.Length; i++)
            {
                if (string.Equals(ManaPotionTiers[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return ManaPotionTiers[i];
            }
            return null;
        }

        /// <summary>
        /// Multiplicador de perigo real por diferença de nível:
        /// - Bater em alvo +1 nível acima: 0.68× (difícil, exige crítico/flanco/poção).
        /// - Bater em alvo +2 níveis ou mais acima (ex: Lv.1 em Lv.3): 0.30× (arranha 1 de dano!).
        /// - Levar golpe de inimigo +1 nível acima: 1.55×.
        /// - Levar golpe de inimigo +2 níveis ou mais acima (ex: Lv.3 em Lv.1): 2.65× (DEATH em 2–3 golpes!).
        /// </summary>
        public static float ComputeLevelGapDamageMultiplier(int attackerLevel, int defenderLevel)
        {
            int diff = defenderLevel - attackerLevel; // >0 = alvo mais forte | <0 = atacante mais forte
            if (diff == 0) return 1.0f;
            if (diff == 1) return 0.68f;
            if (diff == 2) return 0.30f;
            if (diff >= 3) return Math.Max(0.15f, 0.30f - (diff - 2) * 0.06f);

            // Atacante é mais forte que o alvo (diff < 0)
            int adv = -diff;
            if (adv == 1) return 1.55f;
            if (adv == 2) return 2.65f;
            return Math.Min(4.0f, 2.65f + (adv - 2) * 0.55f);
        }

        /// <summary>
        /// Escala suave de dano para números pequenos no início (1, 2, 3 no Lv.1; cresce progressivamente até 1.0× no Lv.20+).
        /// </summary>
        public static float ComputeEarlyGameNumberScale(int attackerLevel)
        {
            if (attackerLevel >= 20) return 1.0f;
            int lv = Math.Max(1, attackerLevel);
            // Lv.1 -> 0.18x (números 1, 2, 3!), Lv.2 -> 0.24x, Lv.3 -> 0.31x, Lv.5 -> 0.45x ... Lv.20 -> 1.0x
            float t = (lv - 1) / 19f;
            return 0.18f + 0.82f * (t * t * 0.45f + t * 0.55f);
        }

        /// <summary>
        /// XP concedido por abater 1 inimigo do nível indicado:
        /// - 1ª batalha (3 batedores Lv.1 = 3 × 32 = 96 XP) >= 90 XP -> SOBE PARA LV. 2!
        /// - Para Lv. 3 precisa de 310 XP -> ~3+ batalhas!
        /// </summary>
        public static MonsterRankCombatProfile GetRankCombatProfile(MonsterCombatRank rank)
        {
            switch (rank)
            {
                case MonsterCombatRank.General:
                    return new MonsterRankCombatProfile
                    {
                        Rank = MonsterCombatRank.General,
                        DisplayLabel = "GENERAL",
                        HpMultiplier = 2.15f,
                        AtkMultiplier = 1.40f,
                        DefMultiplier = 1.30f,
                        XpMultiplier = 2.10f,
                        GoldMultiplier = 2.25f,
                        DropChanceMultiplier = 1.85f
                    };
                case MonsterCombatRank.UniqueBoss:
                    return new MonsterRankCombatProfile
                    {
                        Rank = MonsterCombatRank.UniqueBoss,
                        DisplayLabel = "ÚNICO (BOSS)",
                        HpMultiplier = 3.80f,
                        AtkMultiplier = 1.75f,
                        DefMultiplier = 1.55f,
                        XpMultiplier = 3.50f,
                        GoldMultiplier = 4.00f,
                        DropChanceMultiplier = 2.50f
                    };
                default:
                    return new MonsterRankCombatProfile
                    {
                        Rank = MonsterCombatRank.Soldier,
                        DisplayLabel = "SOLDADO",
                        HpMultiplier = 1.00f,
                        AtkMultiplier = 1.00f,
                        DefMultiplier = 1.00f,
                        XpMultiplier = 1.00f,
                        GoldMultiplier = 1.00f,
                        DropChanceMultiplier = 1.00f
                    };
            }
        }

        public static int ComputeRankedEnemyKillXp(int enemyLevel, MonsterCombatRank rank)
        {
            int lv = Math.Max(1, enemyLevel);
            int baseXp = ProgressionBalanceCurve.ComputeNormalEnemyKillXp(lv);
            var profile = GetRankCombatProfile(rank);
            return (int)Math.Round(baseXp * profile.XpMultiplier);
        }

        public static int ComputeEnemyKillXp(int enemyLevel, bool isMiniBoss = false)
        {
            return ComputeRankedEnemyKillXp(enemyLevel, isMiniBoss ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
        }

        public static int ComputeBattleXpReward(int enemyLevel, int enemyCount, bool isMiniBoss = false)
        {
            return ComputeEnemyKillXp(enemyLevel, isMiniBoss) * Math.Max(1, enemyCount);
        }

        /// <summary>
        /// Calcula o dano pequeno balanceado de um golpe no início da campanha (Lv. 1..10):
        /// Lv.1 vs Lv.1 = 2–3 | Lv.1 vs Lv.2 = 1–2 (3–4 crit) | Lv.1 vs Lv.3 = 1 | Lv.3 vs Lv.1 = 12–16 (DEATH!).
        /// </summary>
        public static int ComputeBalancedEarlyHitDamage(
            int attackerLevel,
            int defenderLevel,
            int attackerAtk,
            int defenderDef,
            bool isCritical = false,
            float flankOrBackMult = 1.0f,
            float skillMultiplier = 1.0f)
        {
            float raw = Math.Max(2.0f, (attackerAtk * 0.95f - defenderDef * 0.42f)) * skillMultiplier;
            float earlyScale = ComputeEarlyGameNumberScale(attackerLevel);
            float levelGap = ComputeLevelGapDamageMultiplier(attackerLevel, defenderLevel);
            float critMult = isCritical ? 1.80f : 1.0f;
            float finalF = raw * earlyScale * levelGap * critMult * Math.Max(0.85f, flankOrBackMult);
            return Math.Max(1, (int)Math.Round(finalF));
        }

        public static CombatUnitState CreateBalancedHeroForLevel(int level, string name = "Príncipe de ANU")
        {
            int lv = Math.Max(1, level);
            int hp = 20 + lv * 12 + (lv - 1) * (lv - 1) * 3; // Lv.1=32, Lv.2=47, Lv.3=68, Lv.4=95, Lv.5=128
            int mp = 14 + lv * 6;
            int atk = 14 + (lv - 1) * 6; // Lv.1=14, Lv.2=20, Lv.3=26
            int def = 6 + (lv - 1) * 4;  // Lv.1=6,  Lv.2=10, Lv.3=14
            return new CombatUnitState
            {
                UnitId = "hero_balanced",
                Name = name,
                IsPlayerTeam = true,
                Level = lv,
                BaseMaxHp = hp,
                CurrentHp = hp,
                BaseMaxMp = mp,
                CurrentMp = mp,
                BaseAtk = atk,
                BaseMag = atk,
                BaseDef = def,
                BaseSpeed = 10 + lv
            };
        }

        public static CombatUnitState CreateBalancedEnemyForLevel(int level, bool isMiniBoss = false, string name = null)
        {
            int lv = Math.Max(1, level);
            int hp, atk, mag, def;
            if (lv <= 10)
            {
                // Base da abertura escalada pelo Balanceamento Global (+150% HP = 2,5×; +50% DEF = 1,5×)
                hp = lv == 1 ? 10 : (lv == 2 ? 19 : 8 + lv * 6 + (lv - 1) * (lv - 1) * 5);
                atk = 11 + (lv - 1) * 6;
                mag = atk;
                def = 4 + (lv - 1) * 4;
                if (isMiniBoss)
                {
                    hp = (int)Math.Round(hp * 1.35f);
                    atk = (int)Math.Round(atk * 1.15f);
                    mag = atk;
                }
                hp = Math.Max(1, (int)Math.Round(hp * GlobalMonsterHpMultiplier));
                def = Math.Max(1, (int)Math.Round(def * GlobalMonsterDefMultiplier));
            }
            else
            {
                // Mid/Endgame contínuo (Lv.11 → 100) conectado às 4 faixas oficiais de dificuldade!
                var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, isBoss: false, isElite: isMiniBoss);
                hp = snap.MaxHp;
                atk = snap.Atk;
                mag = snap.Mag;
                def = snap.Def;
            }

            return new CombatUnitState
            {
                UnitId = $"enemy_lv{lv}_{(isMiniBoss ? "boss" : "std")}",
                Name = name ?? (isMiniBoss ? $"General Lv.{lv}" : $"Inimigo Lv.{lv}"),
                IsPlayerTeam = false,
                Level = lv,
                BaseMaxHp = hp,
                CurrentHp = hp,
                BaseMaxMp = 10 + lv * 4,
                CurrentMp = 10 + lv * 4,
                BaseAtk = atk,
                BaseMag = mag,
                BaseDef = def,
                BaseSpeed = 9 + lv
            };
        }

        /// <summary>
        /// Simulador determinístico auditável (usado nos testes de balanceamento):
        /// valida Lv.1 vs Lv.1 (vitória), Lv.1 vs Lv.2 (difícil mas vencível com críticos + Poção T1 %HP/s),
        /// e Lv.1 vs Lv.3 (DEATH certa mesmo com Poção T1!).
        /// </summary>
        public static EarlyCombatSimulationOutcome SimulateEarlyDuel(
            int heroLevel,
            int enemyLevel,
            bool useSkilledTacticsAndCrits,
            int healingPotionsTierToUse = 0, // 0 = sem poção | 1..6 = Tier da poção
            bool enemyIsMiniBoss = false)
        {
            var hero = CreateBalancedHeroForLevel(heroLevel);
            var enemy = CreateBalancedEnemyForLevel(enemyLevel, enemyIsMiniBoss);
            var potSpec = healingPotionsTierToUse >= 1 && healingPotionsTierToUse <= HealingPotionTiers.Length
                ? HealingPotionTiers[healingPotionsTierToUse - 1]
                : null;

            float potRemainingSec = 0f;
            float potCarry = 0f;
            int potionsLeft = potSpec != null ? 2 : 0;
            int totalPotHeal = 0;

            int heroHits = 0, heroDmgSum = 0;
            int enemyHits = 0, enemyDmgSum = 0;
            int round = 0;
            const float secondsPerRound = 2.0f;

            while (hero.CurrentHp > 0 && enemy.CurrentHp > 0 && round < 40)
            {
                round++;

                // Poção de Vida % HP/s ativa quando HP cai abaixo de 68%
                if (potSpec != null && potRemainingSec <= 0f && potionsLeft > 0 && hero.CurrentHp <= hero.MaxHp * 0.68f)
                {
                    potionsLeft--;
                    potRemainingSec = potSpec.DurationSeconds;
                }

                // Tick contínuo da Poção (% MaxHP por segundo durante o round)
                if (potSpec != null && potRemainingSec > 0f && hero.CurrentHp > 0)
                {
                    float tickSec = Math.Min(secondsPerRound, potRemainingSec);
                    potRemainingSec -= tickSec;
                    potCarry += hero.MaxHp * potSpec.HealPercentPerSecond * tickSec;
                    int heal = (int)Math.Floor(potCarry);
                    if (heal > 0)
                    {
                        potCarry -= heal;
                        int before = hero.CurrentHp;
                        hero.CurrentHp = Math.Min(hero.MaxHp, hero.CurrentHp + heal);
                        totalPotHeal += (hero.CurrentHp - before);
                    }
                }

                // Golpe do Herói (com tática: acerta flanco/costas 1.25x e dá crítico a cada 2 turnos!)
                bool heroCrit = useSkilledTacticsAndCrits && (round % 2 == 0);
                float flankMult = useSkilledTacticsAndCrits ? 1.25f : 1.0f;
                int hDmg = ComputeBalancedEarlyHitDamage(hero.Level, enemy.Level, hero.BaseAtk, enemy.BaseDef, heroCrit, flankMult);
                enemy.CurrentHp = Math.Max(0, enemy.CurrentHp - hDmg);
                heroHits++;
                heroDmgSum += hDmg;

                if (enemy.CurrentHp <= 0) break;

                // Golpe do Monstro
                int eDmg = ComputeBalancedEarlyHitDamage(enemy.Level, hero.Level, enemy.BaseAtk, hero.BaseDef, isCritical: false);
                hero.CurrentHp = Math.Max(0, hero.CurrentHp - eDmg);
                enemyHits++;
                enemyDmgSum += eDmg;
            }

            return new EarlyCombatSimulationOutcome
            {
                HeroWon = hero.CurrentHp > 0 && enemy.CurrentHp <= 0,
                HeroRemainingHp = hero.CurrentHp,
                EnemyRemainingHp = enemy.CurrentHp,
                HeroAvgHitDamage = heroHits > 0 ? (int)Math.Round((float)heroDmgSum / heroHits) : 0,
                EnemyAvgHitDamage = enemyHits > 0 ? (int)Math.Round((float)enemyDmgSum / enemyHits) : 0,
                RoundsElapsed = round,
                TotalPotionHpHealed = totalPotHeal
            };
        }
    }
}
