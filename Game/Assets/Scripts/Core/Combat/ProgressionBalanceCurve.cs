using System;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// As 4 faixas oficiais de dificuldade contínua do Planet Discover (Lv. 1 → 100):
    /// - Band1_Easy      (Lv. 1  – 15): Fácil / Fluido — curva de entrada rápida e acolhedora.
    /// - Band2_Hard      (Lv. 16 – 35): Difícil — exige equipamentos T2, poções %HP/s e tática real.
    /// - Band3_VeryHard  (Lv. 36 – 75): Bem Difícil — exige Party coordenada, T3–T5, gemas, encantamento +4..+8 e sinergias.
    /// - Band4_Extreme   (Lv. 76 – 100): Extremamente Difícil (justo, sem parede de 30 dias!) — exige domínio total T5–T6, +8..+11 e 4–5 gemas.
    /// </summary>
    public enum ProgressionDifficultyBand
    {
        Band1_Easy = 0,
        Band2_Hard = 1,
        Band3_VeryHard = 2,
        Band4_Extreme = 3
    }

    public struct DifficultyBandProfile
    {
        public ProgressionDifficultyBand Band;
        public string LabelPt;
        public int MinLevel;
        public int MaxLevel;
        public float EnemyHpMultiplier;
        public float EnemyAtkMultiplier;
        public float EnemyDefMultiplier;
        public float EnemyCritChanceBonus;
        public float EnemyAiPressureMultiplier;
        public float TargetNormalBattlesForLevel;
        public int ExpectedWeaponEnhanceLevel;
        public int ExpectedSocketedGems;
        public int RecommendedGearTier;
    }

    public struct BalancedEnemySnapshot
    {
        public int Level;
        public MonsterCombatRank Rank;
        public bool IsBoss;
        public bool IsElite;
        public ProgressionDifficultyBand DifficultyBand;
        public string DifficultyLabelPt;
        public int RecommendedGearTier;
        public int MaxHp;
        public int Atk;
        public int Mag;
        public int Def;
        public int MDef;
        public float CritChance;
        public float AiPressureMultiplier;
        public int XpReward;
        public int JobPointsReward;
        public int JpReward => JobPointsReward;
        public int SovereignsReward;
        public int CrystalDustReward;
    }

    public struct MidEndgameDuelSimulationResult
    {
        public int Level;
        public ProgressionDifficultyBand Band;
        public bool PreparedBuild;
        public bool HeroWon;
        public int RoundsElapsed;
        public int HeroRemainingHp;
        public int HeroMaxHp;
        public int EnemyRemainingHp;
        public int EnemyMaxHp;
        public int HeroAvgHitDamage;
        public int EnemyAvgHitDamage;
    }

    /// <summary>
    /// Curva Oficial Contínua de Balanceamento Numérico do Planet Discover (Lv. 1 → 100 / Inimigos até Lv. 105):
    /// - Fonte única de verdade para XP, ritmo de up, dificuldade em 4 faixas, atributos de inimigos, economia em Soberanos e custo de MP.
    /// - Regras do Diretor:
    ///     * Lv. 1  → 15 : Fácil (4 a 6 batalhas/nível; 1ª luta sobe pro Lv.2, 3–4 lutas pro Lv.3).
    ///     * Lv. 16 → 35 : Difícil (7,5 a 13,5 batalhas/nível; inimigos com escala real de HP/ATK/DEF/IA).
    ///     * Lv. 36 → 75 : Bem Difícil (14,5 a 28,5 batalhas/nível; exige Party, gemas, encantamentos e combos).
    ///     * Lv. 76 → 100: Extremamente Difícil, MAS JUSTO (29,5 a 45 batalhas/nível no pico Lv.99 — ~1h–1h30/nível, JAMAIS 30 dias!).
    /// - Sincronizada com os 6 Tiers de Equipamentos (T1: 1–18, T2: 19–35, T3: 36–54, T4: 55–72, T5: 73–88, T6: 89–100).
    /// - Todas as recompensas monetárias expressas oficialmente em Soberanos.
    /// - Multiplicadores globais vigentes: <see cref="MonsterHpScaleMultiplier"/> (3,0x HP de monstros, +200%)
    ///   e <see cref="XpRequirementMultiplier"/> (3,5x XP exigido por nível, +250%, preservando a razão entre níveis).
    /// </summary>
    public static class ProgressionBalanceCurve
    {
        public const int MinHeroLevel = 1;
        public const int MaxHeroLevel = 100;
        public const int NormalBattleEnemyCount = 3;
        public const float MaxAllowedNormalBattlesPerLevel = 46.0f; // Garantia anti-parede (nunca 30 dias p/ 1 nível!)
        /// <summary>Multiplicador global de HP dos monstros (+200% = 3,0x).</summary>
        public const float MonsterHpScaleMultiplier = 3.0f;
        /// <summary>Multiplicador global de XP exigido por nível (+250% = 3,5x, preservando a razão de crescimento).</summary>
        public const float XpRequirementMultiplier = 3.5f;

        public static ProgressionDifficultyBand GetDifficultyBand(int level)
        {
            if (level <= 15) return ProgressionDifficultyBand.Band1_Easy;
            if (level <= 35) return ProgressionDifficultyBand.Band2_Hard;
            if (level <= 75) return ProgressionDifficultyBand.Band3_VeryHard;
            return ProgressionDifficultyBand.Band4_Extreme;
        }

        public static string GetDifficultyBandLabelPt(ProgressionDifficultyBand band)
        {
            switch (band)
            {
                case ProgressionDifficultyBand.Band1_Easy:     return "Fácil (Lv. 1–15)";
                case ProgressionDifficultyBand.Band2_Hard:     return "Difícil (Lv. 16–35)";
                case ProgressionDifficultyBand.Band3_VeryHard: return "Bem Difícil (Lv. 36–75)";
                default:                                       return "Extremamente Difícil (Lv. 76–100)";
            }
        }

        /// <summary>
        /// Quantidade-alvo de batalhas normais (grupos de 3 inimigos do mesmo nível) necessárias para subir 1 nível.
        /// Cresce de forma suave e justa sem parede absurda no endgame (máximo 45 batalhas no Lv.99 ≈ 1h15 de jogo!).
        /// </summary>
        public static float GetTargetNormalBattlesForLevel(int level)
        {
            int lv = Math.Clamp(level, MinHeroLevel, MaxHeroLevel);
            if (lv == 1) return 1.0f;
            if (lv == 2) return 1.30f; // 310 XP (~3.2 lutas de inimigos Lv.1 ou 1.3 lutas Lv.2)
            if (lv == 3) return 1.67f; // 680 XP (> 2x Lv.2)

            if (lv <= 15)
            {
                // Faixa 1 (Fácil): Lv.4 = 2.4 -> Lv.15 = 6.2 batalhas (~5–11 min)
                float t = (lv - 4) / 11f;
                return Lerp(2.40f, 6.20f, t);
            }
            if (lv <= 35)
            {
                // Faixa 2 (Difícil): Lv.16 = 7.4 -> Lv.35 = 13.5 batalhas (~14–25 min)
                float t = (lv - 16) / 19f;
                return Lerp(7.40f, 13.50f, t);
            }
            if (lv <= 75)
            {
                // Faixa 3 (Bem Difícil): Lv.36 = 14.4 -> Lv.75 = 28.5 batalhas (~27–54 min)
                float t = (lv - 36) / 39f;
                return Lerp(14.40f, 28.50f, t);
            }
            {
                // Faixa 4 (Extremamente Difícil, mas justo!): Lv.76 = 29.5 -> Lv.100 = 45.0 batalhas (~55–85 min, ZERO parede de 30 dias!)
                float t = (lv - 76) / 24f;
                return Lerp(29.50f, 45.00f, t);
            }
        }

        /// <summary>
        /// XP base concedido ao abater 1 inimigo Soldado do nível indicado.
        /// Lv.1 = 32 XP (3 monstros Lv.1 = 96 XP >= 90 XP -> sobe direto pro Lv.2!).
        /// </summary>
        public static int ComputeNormalEnemyKillXp(int enemyLevel)
        {
            int lv = Math.Clamp(enemyLevel, 1, 105);
            if (lv == 1) return 32;
            return (int)Math.Round(32.0 * Math.Pow(lv, 1.32));
        }

        /// <summary>
        /// XP necessário para avançar do nível `level` para `level + 1` (Lv. 1 -> 100).
        /// Aplica <see cref="XpRequirementMultiplier"/> (3,5x, +250%) sobre os marcos base (Lv.1=90->315, Lv.2=310->1085, Lv.3=680->2380)
        /// e escala de forma estritamente monotônica preservando a razão entre níveis.
        /// </summary>
        public static int XpRequiredForLevel(int level)
        {
            int lv = Math.Clamp(level, MinHeroLevel, MaxHeroLevel);
            int baseReq;
            if (lv == 1)
            {
                baseReq = 90;
            }
            else if (lv == 2)
            {
                baseReq = 310;
            }
            else if (lv == 3)
            {
                baseReq = 680;
            }
            else
            {
                int battleXp = ComputeNormalEnemyKillXp(lv) * NormalBattleEnemyCount;
                float targetBattles = GetTargetNormalBattlesForLevel(lv);
                baseReq = Math.Max(750, (int)Math.Round(battleXp * targetBattles));
            }
            return Math.Max(1, (int)Math.Round(baseReq * XpRequirementMultiplier));
        }

        /// <summary>
        /// Tier de equipamento recomendada (1..6) para o nível do jogador/monstro.
        /// </summary>
        public static int GetRecommendedGearTierForLevel(int level)
        {
            if (level >= 89) return 6;
            if (level >= 73) return 5;
            if (level >= 55) return 4;
            if (level >= 36) return 3;
            if (level >= 19) return 2;
            return 1;
        }

        /// <summary>
        /// Retorna o perfil completo de dificuldade contínua para o nível informado (1..105).
        /// </summary>
        public static DifficultyBandProfile GetDifficultyProfile(int level)
        {
            int lv = Math.Clamp(level, 1, 105);
            var band = GetDifficultyBand(lv);
            int gearTier = GetRecommendedGearTierForLevel(lv);

            float hpMult, atkMult, defMult, critBonus, aiPressure;
            int minLv, maxLv, expectedEnhance, expectedGems;

            switch (band)
            {
                case ProgressionDifficultyBand.Band1_Easy:
                {
                    minLv = 1; maxLv = 15;
                    float t = (lv - 1) / 14f;
                    hpMult = Lerp(0.95f, 1.04f, t);
                    atkMult = Lerp(0.92f, 1.02f, t);
                    defMult = Lerp(0.92f, 1.02f, t);
                    critBonus = Lerp(0.00f, 0.02f, t);
                    aiPressure = 1.00f;
                    expectedEnhance = lv >= 10 ? 2 : 0;
                    expectedGems = lv >= 15 ? 1 : 0;
                    break;
                }
                case ProgressionDifficultyBand.Band2_Hard:
                {
                    minLv = 16; maxLv = 35;
                    float t = (lv - 16) / 19f;
                    hpMult = Lerp(1.08f, 1.38f, t);
                    atkMult = Lerp(1.06f, 1.24f, t);
                    defMult = Lerp(1.05f, 1.22f, t);
                    critBonus = Lerp(0.03f, 0.07f, t);
                    aiPressure = Lerp(1.12f, 1.24f, t);
                    expectedEnhance = (int)Math.Round(Lerp(2f, 4f, t));
                    expectedGems = lv >= 30 ? 2 : 1;
                    break;
                }
                case ProgressionDifficultyBand.Band3_VeryHard:
                {
                    minLv = 36; maxLv = 75;
                    float t = (lv - 36) / 39f;
                    hpMult = Lerp(1.42f, 2.18f, t);
                    atkMult = Lerp(1.26f, 1.62f, t);
                    defMult = Lerp(1.24f, 1.56f, t);
                    critBonus = Lerp(0.08f, 0.14f, t);
                    aiPressure = Lerp(1.28f, 1.44f, t);
                    expectedEnhance = (int)Math.Round(Lerp(5f, 8f, t));
                    expectedGems = lv >= 70 ? 4 : (lv >= 50 ? 3 : 2);
                    break;
                }
                default:
                {
                    minLv = 76; maxLv = 100;
                    float t = Math.Clamp((lv - 76) / 24f, 0f, 1.20f);
                    hpMult = Lerp(2.24f, 3.05f, t);
                    atkMult = Lerp(1.65f, 2.08f, t);
                    defMult = Lerp(1.59f, 1.98f, t);
                    critBonus = Lerp(0.15f, 0.22f, t);
                    aiPressure = Lerp(1.48f, 1.65f, t);
                    expectedEnhance = (int)Math.Round(Lerp(8f, 11f, Math.Min(1f, t)));
                    expectedGems = lv >= 85 ? 5 : 4;
                    break;
                }
            }

            return new DifficultyBandProfile
            {
                Band = band,
                LabelPt = GetDifficultyBandLabelPt(band),
                MinLevel = minLv,
                MaxLevel = maxLv,
                EnemyHpMultiplier = hpMult,
                EnemyAtkMultiplier = atkMult,
                EnemyDefMultiplier = defMult,
                EnemyCritChanceBonus = critBonus,
                EnemyAiPressureMultiplier = aiPressure,
                TargetNormalBattlesForLevel = GetTargetNormalBattlesForLevel(Math.Min(lv, MaxHeroLevel)),
                ExpectedWeaponEnhanceLevel = expectedEnhance,
                ExpectedSocketedGems = expectedGems,
                RecommendedGearTier = gearTier
            };
        }

        /// <summary>
        /// JP canônico concedido por abate de inimigo no nível/patente indicados (unificado em todas as 6 fases + Espaço).
        /// Fórmula oficial: Math.Max(15, (int)Math.Round(12.0 + enemyLevel * 1.8 * rankProfile.XpMultiplier)).
        /// </summary>
        public static int ComputeEnemyKillJobPoints(int enemyLevel, MonsterCombatRank rank = MonsterCombatRank.Soldier)
        {
            int lv = Math.Clamp(enemyLevel, 1, 105);
            var profile = CombatEarlyGameBalanceSystem.GetRankCombatProfile(rank);
            return Math.Max(15, (int)Math.Round(12.0 + lv * 1.8 * profile.XpMultiplier));
        }

        /// <summary>
        /// Sobrecarga retrocompatível (bool isBoss / isElite) delegando para a assinatura canônica por <see cref="MonsterCombatRank"/>.
        /// </summary>
        public static BalancedEnemySnapshot EvaluateEnemyStatsForLevel(int level, bool isBoss = false, bool isElite = false)
        {
            var rank = isBoss ? MonsterCombatRank.UniqueBoss : (isElite ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
            return EvaluateEnemyStatsForLevel(level, rank);
        }

        /// <summary>
        /// Fonte única de verdade (Lv.1 -> 105) para HP, ATK, MAG, DEF, MDEF, XP, JP, Soberanos (SOB) e Pó de Cristal.
        /// Curva contínua e estritamente monotônica sem degrau no Lv.10->11; MaxHp aplica <see cref="MonsterHpScaleMultiplier"/> (3,0x, +200%),
        /// preservando ATK, MAG, DEF, MDEF, XP, JP, SOB e Pó de Cristal. Generais ~2.2x HP; Chefes ~6.8x HP.
        /// </summary>
        public static BalancedEnemySnapshot EvaluateEnemyStatsForLevel(int enemyLevel, MonsterCombatRank rank)
        {
            int lv = Math.Clamp(enemyLevel, 1, 105);
            var diff = GetDifficultyProfile(lv);
            int gearTier = diff.RecommendedGearTier;
            var rankProfile = CombatEarlyGameBalanceSystem.GetRankCombatProfile(rank);
            MonsterCombatRank normalizedRank = rankProfile.Rank;
            bool isBoss = normalizedRank == MonsterCombatRank.UniqueBoss;
            bool isElite = normalizedRank == MonsterCombatRank.General;

            double x = lv - 1.0;
            double smoothEra = 1.0 + x * 0.0064;
            double earlyScale = CombatEarlyGameBalanceSystem.ComputeEarlyGameNumberScale(lv);
            double earlyHpBlend = 0.22 + 0.78 * ((earlyScale - 0.18) / 0.82);

            double rawHp = (86.0 + 35.4 * x + 0.62 * Math.Pow(x, 1.42)) * earlyHpBlend * smoothEra * diff.EnemyHpMultiplier;
            double rawAtk = (12.0 + 3.20 * x + 0.055 * Math.Pow(x, 1.42)) * smoothEra * diff.EnemyAtkMultiplier;
            double rawMag = (11.0 + 3.00 * x + 0.050 * Math.Pow(x, 1.42)) * smoothEra * diff.EnemyAtkMultiplier;
            double rawDef = (5.0 + 1.55 * x + 0.020 * Math.Pow(x, 1.38)) * smoothEra * diff.EnemyDefMultiplier;
            double rawMDef = (4.5 + 1.45 * x + 0.018 * Math.Pow(x, 1.38)) * smoothEra * diff.EnemyDefMultiplier;

            int xpBase = ComputeNormalEnemyKillXp(lv);
            int xpReward = (int)Math.Round(xpBase * rankProfile.XpMultiplier);
            int jpReward = ComputeEnemyKillJobPoints(lv, normalizedRank);

            // Recompensas em Soberanos & Pó de Estrela escalam com a dificuldade p/ sustentar poções e forja +2..+11 sem sufoco artificial
            double bandRewardBonus = diff.Band == ProgressionDifficultyBand.Band4_Extreme ? 1.45
                : (diff.Band == ProgressionDifficultyBand.Band3_VeryHard ? 1.25
                : (diff.Band == ProgressionDifficultyBand.Band2_Hard ? 1.10 : 1.00));

            int sovReward = (int)Math.Round((20.0 + lv * 7.8 + Math.Pow(lv, 1.35) * 1.1 + gearTier * 18.0) * bandRewardBonus * rankProfile.GoldMultiplier);
            int dustReward = (int)Math.Round((2.0 + gearTier * 1.6 + (lv / 18.0)) * bandRewardBonus * (isBoss ? 5.0 : (isElite ? 2.4 : 1.0)));

            return new BalancedEnemySnapshot
            {
                Level = lv,
                Rank = normalizedRank,
                IsBoss = isBoss,
                IsElite = isElite,
                DifficultyBand = diff.Band,
                DifficultyLabelPt = diff.LabelPt,
                RecommendedGearTier = gearTier,
                MaxHp = Math.Max(16, (int)Math.Round(rawHp * rankProfile.HpMultiplier * MonsterHpScaleMultiplier)),
                Atk = Math.Max(8, (int)Math.Round(rawAtk * rankProfile.AtkMultiplier)),
                Mag = Math.Max(8, (int)Math.Round(rawMag * rankProfile.AtkMultiplier)),
                Def = Math.Max(4, (int)Math.Round(rawDef * rankProfile.DefMultiplier)),
                MDef = Math.Max(4, (int)Math.Round(rawMDef * rankProfile.DefMultiplier)),
                CritChance = Math.Min(0.45f, 0.05f + diff.EnemyCritChanceBonus + (isBoss ? 0.06f : (isElite ? 0.03f : 0f))),
                AiPressureMultiplier = diff.EnemyAiPressureMultiplier,
                XpReward = xpReward,
                JobPointsReward = jpReward,
                SovereignsReward = sovReward,
                CrystalDustReward = Math.Max(1, dustReward)
            };
        }

        /// <summary>
        /// Custo de MP balanceado por Tier de Skill (1..5), evitando sufoco de mana no early-game (Lv.1–15)
        /// e mantendo relevância de gestão de MP + equipamentos T5/T6 no mid/endgame (Lv.36–100).
        /// </summary>
        public static int EvaluateBalancedSkillMpCost(int skillTier, int casterLevel)
        {
            int tier = Math.Clamp(skillTier, 1, 5);
            int lv = Math.Clamp(casterLevel, MinHeroLevel, MaxHeroLevel);
            int baseCost = tier * 7 + (tier >= 4 ? 9 : 0);
            float bandFactor = lv <= 15 ? 0.90f : (lv <= 35 ? 1.00f : (lv <= 75 ? 1.12f : 1.24f));
            float lvFactor = 1f + (lv - 1) * 0.0075f;
            return Math.Max(6, (int)Math.Round(baseCost * bandFactor * lvFactor));
        }

        /// <summary>
        /// Cria um perfil auditável de Herói no nível indicado para simular e validar a justeza das 4 faixas:
        /// - `preparedBuild = true`: equipamento da Tier recomendada, encantamento esperado (+0..+11) e gemas da faixa.
        /// - `preparedBuild = false`: jogador apressado / sub-equipado (sem atualizar gear/gemas/forja).
        /// </summary>
        public static CombatUnitState CreateBenchmarkHeroForLevel(int level, bool preparedBuild)
        {
            int lv = Math.Clamp(level, MinHeroLevel, MaxHeroLevel);
            var diff = GetDifficultyProfile(lv);
            int gearTier = preparedBuild ? diff.RecommendedGearTier : Math.Max(1, diff.RecommendedGearTier - 2);
            int enhance = preparedBuild ? diff.ExpectedWeaponEnhanceLevel : Math.Max(0, diff.ExpectedWeaponEnhanceLevel - 5);
            int gems = preparedBuild ? diff.ExpectedSocketedGems : 0;

            float gearMult = 1f + (gearTier - 1) * 0.24f + enhance * 0.048f + gems * 0.055f;
            float preparedBonus = preparedBuild ? 1.0f : 0.72f;

            int hp = (int)Math.Round((92.0 + lv * 26.0 + Math.Pow(lv, 1.52) * 2.15) * gearMult * preparedBonus);
            int mp = (int)Math.Round((30.0 + lv * 7.5 + gearTier * 18.0) * (preparedBuild ? 1.0f : 0.85f));
            int atk = (int)Math.Round((16.0 + lv * 3.10) * gearMult * preparedBonus);
            int def = (int)Math.Round((10.5 + lv * 2.25) * gearMult * preparedBonus);

            return new CombatUnitState
            {
                UnitId = $"benchmark_hero_lv{lv}_{(preparedBuild ? "prep" : "raw")}",
                Name = preparedBuild ? $"Herói Preparado Lv.{lv}" : $"Herói Despreparado Lv.{lv}",
                IsPlayerTeam = true,
                Level = lv,
                BaseMaxHp = hp,
                CurrentHp = hp,
                BaseMaxMp = mp,
                CurrentMp = mp,
                BaseAtk = atk,
                BaseMag = atk,
                BaseDef = def,
                BaseSpeed = 12 + lv
            };
        }

        /// <summary>
        /// Simulador determinístico auditável das 4 faixas de dificuldade (Lv. 1 → 100):
        /// prova matematicamente que o jogo escala de Fácil (1–15) → Difícil (16–35) → Bem Difícil (36–75)
        /// → Extremamente Difícil (76–100) mantendo justiça total para quem se prepara com build, poções e tática!
        /// </summary>
        public static MidEndgameDuelSimulationResult SimulateBandEncounter(
            int level,
            bool preparedBuild,
            bool useTacticalSkillsAndPotions,
            bool isElite = false)
        {
            int lv = Math.Clamp(level, MinHeroLevel, MaxHeroLevel);
            var hero = CreateBenchmarkHeroForLevel(lv, preparedBuild);
            var enemy = EvaluateEnemyStatsForLevel(lv, isBoss: false, isElite: isElite);

            int heroHp = hero.BaseMaxHp;
            int enemyHp = enemy.MaxHp;
            int potionTier = Math.Clamp(enemy.RecommendedGearTier, 1, 6);
            var potSpec = CombatEarlyGameBalanceSystem.HealingPotionTiers[potionTier - 1];
            int potionsLeft = useTacticalSkillsAndPotions ? (lv >= 76 ? 6 : (lv >= 36 ? 3 : 2)) : 0;

            int heroTotalDmg = 0;
            int enemyTotalDmg = 0;
            int rounds = 0;
            const int maxRounds = 80;
            // Mesma escala de números do início de jogo (Lv.1 → 0,18x … Lv.20 → 1,0x) que o dano real aplica
            // em CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage: sem ela o simulador mataria o
            // inimigo Lv.1 em 1 golpe enquanto o jogo real leva vários (HP do inimigo já usa a mesma mistura).
            float earlyScale = CombatEarlyGameBalanceSystem.ComputeEarlyGameNumberScale(lv);

            while (heroHp > 0 && enemyHp > 0 && rounds < maxRounds)
            {
                rounds++;

                // Turno do Herói (skills/combos + crítico tático quando usa tática)
                float skillMult = useTacticalSkillsAndPotions
                    ? (rounds % 3 == 0 ? 1.85f : (rounds % 2 == 0 ? 1.32f : 1.08f))
                    : 1.00f;
                bool heroCrit = useTacticalSkillsAndPotions && (rounds % 4 == 0);
                float hRaw = Math.Max(3f, (hero.BaseAtk * 1.08f - enemy.Def * 0.44f)) * skillMult * (heroCrit ? 1.65f : 1.0f) * earlyScale;
                int hDmg = Math.Max(1, (int)Math.Round(hRaw));
                enemyHp = Math.Max(0, enemyHp - hDmg);
                heroTotalDmg += hDmg;

                if (enemyHp <= 0) break;

                // Turno do Inimigo (pressão de IA + golpe pesado telegráfico cresce nas faixas mais altas!)
                bool enemyHeavyTelegraph = rounds % 3 == 0;
                float mitigation = (useTacticalSkillsAndPotions && enemyHeavyTelegraph) ? 0.68f : 1.0f;
                float enemySkillMult = enemyHeavyTelegraph ? (1.12f * enemy.AiPressureMultiplier) : enemy.AiPressureMultiplier;
                bool enemyCrit = !useTacticalSkillsAndPotions && (rounds % 5 == 0);
                float eRaw = Math.Max(2f, (enemy.Atk * 1.02f - hero.BaseDef * 0.46f)) * enemySkillMult * mitigation * (enemyCrit ? 1.45f : 1.0f) * earlyScale;
                int eDmg = Math.Max(1, (int)Math.Round(eRaw));
                heroHp = Math.Max(0, heroHp - eDmg);
                enemyTotalDmg += eDmg;

                // Uso tático de Poção % HP/s quando HP < 55%
                if (heroHp > 0 && potionsLeft > 0 && heroHp < (int)(hero.BaseMaxHp * 0.55f))
                {
                    potionsLeft--;
                    int heal = Math.Max(10, (int)Math.Round(hero.BaseMaxHp * potSpec.HealPercentPerSecond * 4.2f));
                    heroHp = Math.Min(hero.BaseMaxHp, heroHp + heal);
                }
            }

            return new MidEndgameDuelSimulationResult
            {
                Level = lv,
                Band = enemy.DifficultyBand,
                PreparedBuild = preparedBuild,
                HeroWon = enemyHp <= 0 && heroHp > 0,
                RoundsElapsed = rounds,
                HeroRemainingHp = heroHp,
                HeroMaxHp = hero.BaseMaxHp,
                EnemyRemainingHp = enemyHp,
                EnemyMaxHp = enemy.MaxHp,
                HeroAvgHitDamage = rounds > 0 ? Math.Max(1, heroTotalDmg / rounds) : 0,
                EnemyAvgHitDamage = rounds > 0 ? Math.Max(1, enemyTotalDmg / rounds) : 0
            };
        }

        private static float Lerp(float a, float b, float t)
        {
            float clamped = Math.Clamp(t, 0f, 1f);
            return a + (b - a) * clamped;
        }
    }
}
