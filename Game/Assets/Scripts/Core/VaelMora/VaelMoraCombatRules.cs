using System;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>
    /// Ponte de Vael-Mora para o sistema de combate REAL do projeto (CombatEarlyGameBalanceSystem — mesma fórmula
    /// usada por KharDunWorldCombatController.PerformHeroStrike e pelos ataques inimigos de Khar-Dûn).
    /// Os mobs usam a curva oficial de inimigo do nível (CreateBalancedEnemyForLevel) ponderada pelo papel de cada
    /// espécie (tanque, artilheiro, enxame…) definido em VaelMoraMobCatalog.
    /// </summary>
    public static class VaelMoraCombatRules
    {
        /// <summary>Nível de referência do herói nesta fase quando não há sessão (mobs Lv.17–22; guardiões Lv.20–26 conforme MapDepthLevelRules).</summary>
        public const int DefaultHeroLevel = 21;
        /// <summary>Referências do catálogo de papéis (média dos mobs comuns) — 1,0× = inimigo padrão da curva.</summary>
        public const float RoleRefHp = 420f, RoleRefAtk = 36f, RoleRefDef = 16f;
        /// <summary>Golpe pesado (G) = potência 1,8× e quebra de postura; skills com Power ≥ 1,5 também contam como pesadas.</summary>
        public const float HeavyPower = 1.8f, HeavySkillThreshold = 1.5f;
        public const float BaseCritChance = 0.08f;

        /// <summary>
        /// Unidade de combate do mob: curva oficial de inimigo do NÍVEL (sem o multiplicador de elite — a elite já vem no papel),
        /// vida × √(HP do papel / referência) (0,35–2,5), ataque e defesa × √(razão do papel) limitada a 0,6–1,6 (a fórmula real já pune
        /// muito a diferença de nível; razões cheias deixariam o tanque/elite imbatíveis).
        /// </summary>
        public static CombatUnitState MobUnit(VaelMoraMobDef d)
        {
            var b = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(d.Level, false, d.NamePt);
            int curveAtk = b.BaseAtk, curveDef = b.BaseDef;
            b.BaseAtk = Math.Max(1, (int)Math.Round(curveAtk * RoleScale(d.Atk / RoleRefAtk)));
            b.BaseMag = b.BaseAtk;
            b.BaseDef = Math.Max(0, (int)Math.Round(curveDef * RoleScale(d.Def / RoleRefDef)));
            int scaledHp = MobMaxHp(d);
            b.BaseMaxHp += scaledHp - b.MaxHp;
            b.CurrentHp = scaledHp;
            return b;
        }

        /// <summary>Vida do mob = HP máx. da curva do nível × √(HP do papel / 420), limitada a 0,35–2,5.</summary>
        public static int MobMaxHp(VaelMoraMobDef d)
        {
            var b = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(d.Level, false, d.NamePt);
            return Math.Max(1, (int)Math.Round(b.MaxHp * Math.Min(2.5f, Math.Max(0.35f, (float)Math.Sqrt(d.MaxHp / RoleRefHp)))));
        }

        public static float RoleScale(float ratio) => Math.Min(1.6f, Math.Max(0.6f, (float)Math.Sqrt(Math.Max(0f, ratio))));

        /// <summary>Defesa de um guardião = defesa da curva oficial do nível × fator do corpo.</summary>
        public static int GuardianDef(int level, float factor = 1f) =>
            Math.Max(0, (int)Math.Round(CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(level, false, "guardian").BaseDef * factor));

        /// <summary>Herói → alvo (mesma chamada de PerformHeroStrike: nível, ataque efetivo, defesa do alvo, crítico, flanco, potência).</summary>
        public static int HeroHit(int heroLevel, int heroAtk, int targetLevel, int targetDef, float power, bool crit, float flankMult = 1f) =>
            CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(heroLevel, targetLevel, heroAtk, targetDef, crit, flankMult, power);

        /// <summary>Mob → herói (mesma chamada dos ataques inimigos de Khar-Dûn).</summary>
        public static int MobHit(int mobLevel, int mobAtk, int heroLevel, int heroDef, float mult = 1f) =>
            CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(mobLevel, heroLevel, mobAtk, heroDef, false, mult);

        /// <summary>Golpes de mecânica de chefe (telegrafados, esquiváveis) são em fração da vida máxima: "por mil" × HP máx.</summary>
        public static float HazardDamage(float perThousandOfMaxHp, float heroMaxHp) => perThousandOfMaxHp / 1000f * heroMaxHp;

        public static bool IsHeavySkill(float powerMultiplier) => powerMultiplier >= HeavySkillThreshold;

        // Perfis de defesa dos guardiões (alvos sem CombatUnitState próprio) — alinhados a MapDepthLevelRules e BossEncounterCatalog.
        public const int TreeLevel = MapDepthLevelRules.Phase2ForestLevel;
        public const int SerpentLevel = MapDepthLevelRules.Phase2SerpentLevel;
        public const int SlimeLevel = MapDepthLevelRules.Phase2GlobCavernLevel;
        public const int CrystalGuardianLevel = MapDepthLevelRules.Phase2VaelLevel;
        public static int TreeDef => GuardianDef(TreeLevel, 1.1f);
        public static int SerpentHeadDef => GuardianDef(SerpentLevel, 1.0f);
        public static int SlimeDef => GuardianDef(SlimeLevel, 0.8f);
        public static int CrystalGuardianDef => GuardianDef(CrystalGuardianLevel, 1.0f);
    }

    /// <summary>Nuvem corrosiva do Slime Ácido Comum: a Pele de Névoa (imunidade ácida) anula o dano.</summary>
    public static class AcidCloudRules
    {
        public const float DamagePerSecond = 60f; // "por mil" da vida máxima por segundo
        public static float DamagePerSecondFor(bool heroHasAcidImmunity) => heroHasAcidImmunity ? 0f : DamagePerSecond;
    }

    /// <summary>Amuleto da Corrente Abissal (baú secreto do labirinto) — efeito só quando EQUIPADO no slot de Colar.</summary>
    public static class AbyssAmuletRules
    {
        public const float SwimSpeedBonus = 1.15f, RingCooldownFactor = 0.90f;
        public static bool IsEquipped(string equippedNecklaceId) => equippedNecklaceId == VaelMoraIds.AmuletoCorrenteAbissalItemId;
        public static float SwimSpeedMultiplier(bool equipped) => equipped ? SwimSpeedBonus : 1f;
        public static float RingCooldownMultiplier(bool equipped) => equipped ? RingCooldownFactor : 1f;
        /// <summary>Ao abrir o baú: equipa automaticamente se o slot de Colar estiver vazio (não troca o colar do jogador).</summary>
        public static bool ShouldAutoEquip(string currentNecklaceId) => string.IsNullOrEmpty(currentNecklaceId);
        /// <summary>Recarga do Anel Dimensional: base × amuleto × (paz com a Serpente na arena final). Mínimo 0,1 s.</summary>
        public static float RingCooldownSeconds(float baseSeconds, bool amuletEquipped, float serpentPeaceMultiplier = 1f) =>
            Math.Max(0.1f, baseSeconds * RingCooldownMultiplier(amuletEquipped) * (serpentPeaceMultiplier <= 0f ? 1f : serpentPeaceMultiplier));
    }
}
