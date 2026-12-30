using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Regras puras (sem Unity) do golpe dos monstros comuns/Generais no mapa (Boss caranguejo tem cérebro próprio
    /// em KharDunCrabBossCombatSystem e NÃO passa por aqui).
    ///
    /// Antes (build 7944c20) o golpe parecia câmera lenta:
    /// - intervalo de 2,1 s (portado da Arena por turnos) e a recarga NÃO corria durante o telegrafado:
    ///   na prática um golpe a cada 2,55 s, com o monstro parado ~1,8 s entre golpes;
    /// - impacto pedido em 0,45 s com playback mínimo 0,7x: o clip "Standing Melee Attack Downward" tem o impacto
    ///   a 0,40 s do início cortado, então tocava a 0,89x (mais lento que o autorado = slow-motion literal);
    /// - todo golpe de monstro no herói disparava hit-stop global (Time.timeScale 0,04).
    ///
    /// Agora (pedido do Mayke: "dano 1, porém muito mais rápido"): golpe a cada 0,95 s (início a início),
    /// impacto em 0,22 s, clip nunca abaixo de 1,0x, dano 1 nos comuns; no herói, hit-stop curto de 25 ms limitado (1 a cada 1,5 s).
    /// </summary>
    /// <summary>Ataques dos monstros comuns (2–3 por tipo).</summary>
    public enum MonsterAttackMove { Golpe = 0, Investida = 1, ComboDuplo = 2 }

    public static class MonsterAttackRules
    {
        /// <summary>Dano fixo de um golpe de Soldado tutorial (Nv.1–2 em paridade ou abaixo do herói).</summary>
        public const int RegularMonsterHitDamage = 1;

        /// <summary>Nível máximo de Soldado que recebe dano fixo tutorial (1) quando em paridade ou abaixo do herói.</summary>
        public const int TutorialParityMaxLevel = 2;

        /// <summary>Escala de dano por golpe de Soldado Nv.3+ em paridade (compensa a cadência rápida estilo Diablo para DEF/Protect/Poções importarem).</summary>
        public const float SoldierParityDamageScale = 0.45f;

        /// <summary>Intervalo início-a-início do golpe do monstro comum (s).</summary>
        public const float RegularAttackIntervalSeconds = 0.95f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        /// <summary>General (mini-chefe) é um pouco mais pesado.</summary>
        public const float GeneralAttackIntervalSeconds = 1.10f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;

        /// <summary>Antecipação: do início do golpe até o impacto (curta e legível; Mayke t414u: "severo e letal").</summary>
        public const float RegularImpactSeconds = 0.22f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        public const float GeneralImpactSeconds = 0.25f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        /// <summary>2º golpe do combo duplo: sai no impacto do 1º e acerta em 0,20 s.</summary>
        public const float ComboSecondImpactSeconds = 0.20f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        /// <summary>Investida (bote): antecipação.</summary>
        public const float LungeImpactSeconds = 0.20f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;

        /// <summary>Primeiro golpe depois de nascer/renascer e chegar no alcance.</summary>
        public const float FirstAttackDelaySeconds = 0.35f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;

        /// <summary>O clip de ataque nunca toca mais lento que o autorado (era 0,7x).</summary>
        public const float MinAttackPlayback = 1.0f;
        public const float MaxAttackPlayback = 2.2f * PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        /// <summary>Teto da ação de ataque (volta para idle/locomoção) — cabe no intervalo.</summary>
        public const float MaxAttackActionSeconds = 0.75f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;

        /// <summary>Caranguejo comum: o bote rigado (impacto no frame 27 = 0,45 s) toca a 1,9x → impacto ~0,24 s
        /// (pinça com aceleração forte); no combo, o 2º beliscão a 2,2x.</summary>
        public const float CommonCrabAttackRate = 1.9f * PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        public const float CommonCrabComboRate = 2.2f * PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;

        // ===== Impacto no herói: hit-stop curto + tremor leve (limitado para bando não travar o jogo) =====
        // 25 ms / 1,5 s evita empilhamento de Time.timeScale em bandos (antes 60 ms a cada 0,35 s travava junto com o hit-stop do herói).
        public const float IncomingHitStopSeconds = 0.025f;
        public const float IncomingHitStopMinGapSeconds = 1.5f;
        public const float IncomingShakeAmplitude = 0.2f;
        public const float IncomingShakeSeconds = 0.12f;

        public static bool ShouldApplyIncomingHitStop(float now, float lastHitStopAt) =>
            now - lastHitStopAt >= IncomingHitStopMinGapSeconds;

        /// <summary>
        /// Rastro de garra (MonsterSwingArcFx) só em monstro DESARMADO que não é chefe único. Monstro com arma equipada
        /// (feat/monster-weapons, nível 4+) mostra só o VFX da própria arma (MonsterWeaponSkillVfx), sem garra por cima.
        /// </summary>
        public static bool ShouldPlayClawTrail(MonsterCombatRank rank, bool hasEquippedWeapon) =>
            rank != MonsterCombatRank.UniqueBoss && !hasEquippedWeapon;

        // ===== Variedade: golpe, investida, combo duplo =====
        // Dez/2026 (t669u): o golpe antigo (pack Axe sped-up 2,2x + chute/passo atrás) ficou feio. Clips novos da pasta
        // de animações (Mixamo, pés plantados, corte com peso). Nomes = Resources/Animations/Hero/Enemy_*.
        public const string HumanoidStrikeClipA = "Enemy_Strike_Sword";     // corte de 1 mão
        public const string HumanoidStrikeClipB = "Enemy_Strike_Overhead";  // golpe amplo por cima
        public const string HumanoidComboClip1 = "Enemy_Strike_Sword";
        public const string HumanoidComboClip2 = "Enemy_Strike_Blunt";      // varrida lateral pesada
        public const string HumanoidLungeClip = "Enemy_Strike_Overhead";    // investida: avança no código, golpe por cima
        /// <summary>Guarda de combate do humanoide engajado (loop). Reserva: idles antigos.</summary>
        public const string HumanoidGuardIdleClip = "Enemy_Guard_Idle";

        // Antecipação legível (o clip novo toca ~1,1-1,5x, não mais 2,2x): impacto 0,34 s base; t679u: tudo /1,5 (+50% attack speed), cap de playback *1,5.
        public const float HumanoidStrikeImpactSeconds = 0.34f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        public const float HumanoidGeneralStrikeImpactSeconds = 0.38f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        public const float HumanoidComboSecondImpactSeconds = 0.30f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        public const float HumanoidMaxPlayback = 1.6f * PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;
        /// <summary>Teto da ação do humanoide (cabe no intervalo de 0,95 s; t679u: /1,5 → 0,63 s).</summary>
        public const float HumanoidMaxActionSeconds = 0.92f / PlanetDiscover.Core.Combat.CombatTuning.BaseAttackSpeedMultiplier;

        /// <summary>Chance de combo duplo num golpe parado.</summary>
        public const double ComboChance = 0.35;

        /// <summary>Escolhe o ataque: bote → investida; parado → combo duplo (35%) ou golpe (alterna arco/de cima).</summary>
        public static MonsterAttackMove ChooseMove(bool lunge, double roll) =>
            lunge ? MonsterAttackMove.Investida : (roll < ComboChance ? MonsterAttackMove.ComboDuplo : MonsterAttackMove.Golpe);

        /// <summary>Clip humanoide do ataque (hit 0/1 do combo; golpe alterna pelo contador).</summary>
        public static string HumanoidClipFor(MonsterAttackMove move, int hitIndex, int strikeCounter)
        {
            switch (move)
            {
                case MonsterAttackMove.Investida: return HumanoidLungeClip;
                case MonsterAttackMove.ComboDuplo: return hitIndex == 0 ? HumanoidComboClip1 : HumanoidComboClip2;
                default: return (strikeCounter & 1) == 0 ? HumanoidStrikeClipA : HumanoidStrikeClipB;
            }
        }

        public static float DesiredImpactFor(MonsterAttackMove move, int hitIndex, MonsterCombatRank rank)
        {
            if (move == MonsterAttackMove.Investida) return LungeImpactSeconds + 0.04f; // = teto do bote no combate (0,24 s)
            if (move == MonsterAttackMove.ComboDuplo && hitIndex > 0) return HumanoidComboSecondImpactSeconds;
            return rank == MonsterCombatRank.General ? HumanoidGeneralStrikeImpactSeconds : HumanoidStrikeImpactSeconds;
        }

        public static int HitsFor(MonsterAttackMove move) => move == MonsterAttackMove.ComboDuplo ? 2 : 1;

        // Valores antigos (referência para o General manter o mesmo DPS com a cadência nova)
        public const float LegacyAttackIntervalSeconds = 2.1f;
        public const float LegacyImpactSeconds = 0.45f;
        /// <summary>Ciclo real antigo: a recarga parava durante o telegrafado (2,1 + 0,45).</summary>
        public const float LegacyCycleSeconds = LegacyAttackIntervalSeconds + LegacyImpactSeconds;
        /// <summary>Cadência do General usada só para o dano por golpe (não muda com BaseAttackSpeedMultiplier).</summary>
        public const float GeneralDamageCadenceSeconds = 1.10f;

        public static float AttackIntervalSeconds(MonsterCombatRank rank) =>
            rank == MonsterCombatRank.General ? GeneralAttackIntervalSeconds : RegularAttackIntervalSeconds;

        public static float DesiredImpactSeconds(MonsterCombatRank rank) =>
            rank == MonsterCombatRank.General ? GeneralImpactSeconds : RegularImpactSeconds;

        public static float CommonCrabImpactSeconds => KharDunCrabClipRules.AttackImpactSeconds / CommonCrabAttackRate;
        public static float CommonCrabComboImpactSeconds => KharDunCrabClipRules.AttackImpactSeconds / CommonCrabComboRate;

        public static bool UsesTutorialFixedHitDamage(MonsterCombatRank rank, int mobLevel, int heroLevel)
        {
            int safeMob = Math.Max(1, mobLevel);
            int safeHero = Math.Max(1, heroLevel);
            return rank == MonsterCombatRank.Soldier && safeMob <= TutorialParityMaxLevel && safeMob <= safeHero;
        }

        /// <summary>Sobrecarga legada (assume paridade Nv.1 vs Nv.1 para Soldados; General/Boss inalterados).</summary>
        public static int ResolveHitDamage(MonsterCombatRank rank, int formulaDamage) =>
            ResolveHitDamage(rank, formulaDamage, mobLevel: 1, heroLevel: 1);

        /// <summary>
        /// Dano final de um golpe de monstro no grupo:
        /// - Soldado Nv.1–2 em paridade ou abaixo do herói (safeMob &lt;= 2 &amp;&amp; safeMob &lt;= safeHero): fixo 1 (abertura acolhedora);
        /// - Soldado de nível SUPERIOR ao herói (safeMob &gt; safeHero): dano cheio da fórmula (preserva letalidade do levelGap);
        /// - Soldado Nv.3+ em paridade ou abaixo (safeMob &gt; 2 &amp;&amp; safeMob &lt;= safeHero): fórmula × 0,45 (DEF, Protect, esquiva e poções importam!);
        /// - General: fórmula escalada pela cadência nova (1,10 / 2,55) mantendo o DPS;
        /// - Boss: fórmula intacta.
        /// </summary>
        public static int ResolveHitDamage(MonsterCombatRank rank, int formulaDamage, int mobLevel, int heroLevel)
        {
            int safeMob = Math.Max(1, mobLevel);
            int safeHero = Math.Max(1, heroLevel);
            int clampedFormula = Math.Max(1, formulaDamage);

            switch (rank)
            {
                case MonsterCombatRank.Soldier:
                {
                    if (safeMob <= TutorialParityMaxLevel && safeMob <= safeHero)
                        return RegularMonsterHitDamage;
                    if (safeMob > safeHero)
                        return clampedFormula;
                    return Math.Max(1, (int)Math.Round(clampedFormula * (double)SoldierParityDamageScale));
                }
                case MonsterCombatRank.General:
                {
                    // dano por golpe fixado na cadência de 1,10 s (antes do +50% de t679u): mais golpes = +50% DPS, não dano menor
                    double scaled = clampedFormula * ((double)GeneralDamageCadenceSeconds / (double)LegacyCycleSeconds);
                    return Math.Max(1, (int)Math.Round(scaled));
                }
                default:
                    return clampedFormula;
            }
        }
    }
}
