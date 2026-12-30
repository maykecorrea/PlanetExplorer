using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Status em tempo real no mapa (valores do CODEX §4.3) e regras de multi-hit/canal/ricochete.
    /// Puro e determinístico (só dt): testável em EditMode.
    /// </summary>
    /// <summary>Patamar do alvo para imunidades/meia duração (Boss = WorldEnemy.IsBoss; General = MonsterCombatRank.General).</summary>
    public enum StatusTargetRank { Common, General, Boss }

    public static class MapStatusRules
    {
        /// <summary>1 turno = 1 tick de status = 4 s (decisão do 3d Specialist). Durações em turnos (Doom 3, Stop +2…) usam 4 s. Regen/Poison/Burn em % do HP máx por tick.</summary>
        public const float StatusTickSeconds = 4f;
        public const float HasteActionMultiplier = 1.5f;          // Haste: +50% (CODEX §4.3 buff 3)
        public const float SlowActionMultiplier = 0.5f;           // Slow: -50% (CODEX §4.3 debuff 7)
        public const float ProtectShellDamageMultiplier = 0.67f;  // Protect/Shell: -33% (buffs 1 e 2)
        public const float RegenMaxHpFractionPerTick = 0.10f;     // Regen: 10% do HP máx por tick (buff 4)
        public const float PoisonMaxHpFractionPerTick = 0.125f;   // Poison: 12,5% do HP máx por tick (debuff 1)
        public const float BurnMaxHpFractionPerTick = 0.125f;     // Burn: DoT igual ao Poison, elemento Fogo (3d Specialist)
        public const int DoomTicks = 3;                           // Doom: 3 turnos até o nocaute (debuff 13)
        public const float BlindPhysicalMissChance = 0.5f;        // Blind: -50% precisão física (debuff 2)
        public const float BurnGeneralMaxHpFractionPerTick = 0.03f;   // General: teto de Poison/Burn por tick (3d Specialist)
        public const float BurnBossMaxHpFractionPerTick = 0.015f;     // Boss: teto de Poison/Burn por tick (3d Specialist)
        public const float BerserkAtkMultiplier = 1.5f;           // Berserk: +50% PA (CODEX §4.3 debuff 11)
        public const float BerserkDefMultiplier = 0.75f;          // Berserk: -25% DEF (o doc não cita DEF; 3d Specialist)
        public const float InvisibleOpenerDamageMultiplier = 2f;  // Invisible: o próximo ataque dá dano dobrado (CODEX §4.3 buff 8)
        public const float FaithMagicMultiplier = 1.2f;           // Faith: +20% poder mágico (3d Specialist)
        public const float ReraiseHpFraction = 0.25f;             // Reraise: revive uma vez com 25% do HP (3d Specialist)
        public const int StopExtensionTurns = 2;
        public const float StopExtensionSeconds = StopExtensionTurns * StatusTickSeconds; // CODEX ora_temporal_collapse: "+2 turnos extras (+8s)" = 8 s com turno de 4 s
        public const int DefaultStatusDurationTurns = 2;
        public const float DefaultStatusDurationSeconds = DefaultStatusDurationTurns * StatusTickSeconds; // sem valor no doc: 2 turnos (8 s)
        public const int DefaultEscalatedStopTurns = 2;
        public const float DefaultEscalatedStopSeconds = DefaultEscalatedStopTurns * StatusTickSeconds; // Slow→Stop sem valor no doc: 2 turnos (8 s)

        public const float ShieldDamageMultiplier = 0.70f;        // Shield: -30% dano recebido (paridade com TacticalCombatEngine)

        /// <summary>Status resolvidos no mapa. Toad (fora por decisão) e Atheist (sem regra de mapa) não entram.</summary>
        public static bool IsSupportedOnMap(StatusEffectType t)
        {
            switch (t)
            {
                case StatusEffectType.None:
                case StatusEffectType.Toad:
                case StatusEffectType.Atheist:
                    return false;
                default:
                    return true;
            }
        }

        public static bool IsPositive(StatusEffectType t) => ClassSkillBarAndCooldownSystem.IsPositiveStatus(t);

        private static readonly float SkillDefinitionDefaultStatusSeconds = new SkillDefinition().StatusDuration;
        /// <summary>Skills do JobCatalog que escrevem StatusDuration = 6 s de propósito (as demais com 6 s só herdaram o padrão).</summary>
        private static readonly HashSet<string> ExplicitSixSecondSkills = new HashSet<string>
            { "skill_flare_burst", "skill_grad_tier1", "skill_grad_tier2", "anu_passo_dimensional" };

        /// <summary>
        /// Duração: Doom = 3 turnos (doc); senão StatusDuration do JobCatalog (já bate com o CODEX: 14 s, 20 s…);
        /// senão 2 turnos (8 s). Não usa o padrão 6 s do SkillDefinition (esse valor vale no combate tático).
        /// </summary>
        public static float ResolveDurationSeconds(string skillId, StatusEffectType t)
        {
            if (t == StatusEffectType.Doom) return DoomTicks * StatusTickSeconds;
            var def = string.IsNullOrEmpty(skillId) ? null : JobCatalog.GetSkill(skillId);
            if (def == null || def.StatusDuration <= 0f) return DefaultStatusDurationSeconds;
            // SkillDefinition.StatusDuration nasce em 6 s (valor do combate tático) em TODA skill; 6 s só vale quando o
            // catálogo o escreve de propósito. Sem valor no doc/catálogo = 2 turnos (8 s).
            if (Mathf.Approximately(def.StatusDuration, SkillDefinitionDefaultStatusSeconds) && !ExplicitSixSecondSkills.Contains(skillId))
                return DefaultStatusDurationSeconds;
            return def.StatusDuration;
        }

        /// <summary>
        /// Multiplicador de duração pelo patamar: 0 = imune, 0,5 = meia duração.
        /// Boss: imune a Doom/Stop/Sleep/Petrify/Charm/Confuse/Toad/Stun/Immobilize/Disable/Berserk/Undead (e a todo status
        /// fora da lista); Poison/Burn/Slow/Blind/Silence pela metade. General: imune a Doom/Charm; CC pesado (Stop/Sleep/Stun/Petrify) pela metade.
        /// </summary>
        public static float RankDurationScale(StatusTargetRank rank, StatusEffectType t)
        {
            if (rank == StatusTargetRank.Boss)
            {
                switch (t)
                {
                    case StatusEffectType.Pressagio:
                        return 1.0f; // Aura de Presságio afeta TODOS os monstros do mapa próximos, inclusive Chefes!
                    case StatusEffectType.Poison: case StatusEffectType.Burn: case StatusEffectType.Slow:
                    case StatusEffectType.Blind: case StatusEffectType.Silence:
                        return 0.5f;
                    default:
                        return 0f; // Doom/Stop/Sleep/Petrify/Charm/Confuse/Toad/Stun/Immobilize/Disable/Berserk/Undead…
                }
            }
            if (rank == StatusTargetRank.General)
            {
                switch (t)
                {
                    case StatusEffectType.Doom: case StatusEffectType.Charm: return 0f;
                    case StatusEffectType.Stop: case StatusEffectType.Sleep: case StatusEffectType.Stun: case StatusEffectType.Petrify: return 0.5f;
                    default: return 1f;
                }
            }
            return 1f;
        }

        /// <summary>Duração final no alvo (0 = não aplica).</summary>
        public static float ResolveDurationFor(string skillId, StatusEffectType t, StatusTargetRank rank)
            => IsSupportedOnMap(t) ? ResolveDurationSeconds(skillId, t) * RankDurationScale(rank, t) : 0f;

        public static void ApplyOrRefresh(List<ActiveStatusEffect> list, StatusEffectType t, float seconds)
        {
            if (list == null || t == StatusEffectType.None || seconds <= 0f) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Type != t) continue;
                if (t != StatusEffectType.Doom) list[i].RemainingSeconds = Math.Max(list[i].RemainingSeconds, seconds); // Doom não reinicia
                return;
            }
            list.Add(new ActiveStatusEffect { Type = t, RemainingSeconds = seconds, TickTimer = 0f });
        }

        /// <summary>ora_temporal_collapse: quem já está em Stop ganha +extensão; senão recebe Stop com a duração base. true = estendeu.</summary>
        public static bool ExtendOrApplyStop(List<ActiveStatusEffect> list, float baseSeconds, float extensionSeconds)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Type != StatusEffectType.Stop || list[i].RemainingSeconds <= 0f) continue;
                list[i].RemainingSeconds += extensionSeconds;
                return true;
            }
            ApplyOrRefresh(list, StatusEffectType.Stop, baseSeconds);
            return false;
        }

        public static bool Has(List<ActiveStatusEffect> list, StatusEffectType t)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++) if (list[i].Type == t && list[i].RemainingSeconds > 0f) return true;
            return false;
        }

        public static bool Remove(List<ActiveStatusEffect> list, StatusEffectType t)
        {
            if (list == null) return false;
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i].Type == t) { list.RemoveAt(i); return true; }
            return false;
        }

        /// <summary>Velocidade de ação. Slow tem prioridade sobre Haste (mesma ordem do RealTimeTacticalCombatEngine).</summary>
        public static float ActionSpeedMultiplier(List<ActiveStatusEffect> list)
        {
            if (Has(list, StatusEffectType.Slow)) return SlowActionMultiplier;
            if (Has(list, StatusEffectType.Haste)) return HasteActionMultiplier;
            return 1f;
        }

        private static bool Frozen(List<ActiveStatusEffect> list)
            => Has(list, StatusEffectType.Stop) || Has(list, StatusEffectType.Petrify) || Has(list, StatusEffectType.Stun) || Has(list, StatusEffectType.Sleep);

        /// <summary>Stop/Petrify congelam; Stun/Sleep param; Immobilize zera movimento.</summary>
        public static bool CanMove(List<ActiveStatusEffect> list) => !(Frozen(list) || Has(list, StatusEffectType.Immobilize));

        /// <summary>Disable impede ataques (anda); Stop/Petrify/Stun/Sleep impedem tudo.</summary>
        public static bool CanAct(List<ActiveStatusEffect> list) => !(Frozen(list) || Has(list, StatusEffectType.Disable));

        /// <summary>Silence: só o ataque básico (sem skills).</summary>
        public static bool CanUseSkills(List<ActiveStatusEffect> list) => CanAct(list) && !Has(list, StatusEffectType.Silence);

        public static float MoveSpeedMultiplier(List<ActiveStatusEffect> list)
            => !CanMove(list) ? 0f : (Has(list, StatusEffectType.Slow) ? SlowActionMultiplier : 1f);

        public static float IncomingDamageMultiplier(List<ActiveStatusEffect> list, bool physical)
        {
            float mult = Has(list, physical ? StatusEffectType.Protect : StatusEffectType.Shell) ? ProtectShellDamageMultiplier : 1f;
            if (Has(list, StatusEffectType.Shield)) mult *= ShieldDamageMultiplier;
            return mult;
        }

        /// <summary>
        /// Dano físico recebido: acorda do Sleep (CODEX) e cura Confuse/Charm (registro: "cura com dano físico").
        /// Stop e Petrify NÃO quebram com golpe. Retorna true se removeu algo.
        /// </summary>
        public static bool BreakOnPhysicalHit(List<ActiveStatusEffect> list)
        {
            bool any = Remove(list, StatusEffectType.Sleep);
            any |= Remove(list, StatusEffectType.Confuse);
            any |= Remove(list, StatusEffectType.Charm);
            return any;
        }

        /// <summary>Blind: golpe físico erra com 50% (roll01 vem do RNG semeado da sessão).</summary>
        public static bool StrikeMisses(List<ActiveStatusEffect> list, bool physical, double roll01)
            => physical && Has(list, StatusEffectType.Blind) && roll01 < BlindPhysicalMissChance;

        /// <summary>Fração do HP máx por tick de Poison/Burn: comum = doc (12,5%); General limitado a 3%; Boss a 1,5%.</summary>
        public static float DotFractionPerTick(StatusTargetRank rank, StatusEffectType t)
        {
            float basePct = t == StatusEffectType.Burn ? BurnMaxHpFractionPerTick : PoisonMaxHpFractionPerTick;
            if (rank == StatusTargetRank.Boss) return Math.Min(basePct, BurnBossMaxHpFractionPerTick);
            if (rank == StatusTargetRank.General) return Math.Min(basePct, BurnGeneralMaxHpFractionPerTick);
            return basePct;
        }

        /// <summary>Invisible: o primeiro ataque depois de sair da invisibilidade dá dano dobrado (CODEX). 2 enquanto Invisible; 1 sem.</summary>
        public static float OpenerDamageMultiplier(List<ActiveStatusEffect> list) => Has(list, StatusEffectType.Invisible) ? InvisibleOpenerDamageMultiplier : 1f;

        /// <summary>
        /// Dobra só o primeiro acerto de uma resolução (pending passa a false). Partes seguintes, alvos do ricochete
        /// e ticks do canal ficam com o dano normal. amount ≤ 0 não consome o bônus.
        /// </summary>
        public static int ApplyOpenerToHit(int amount, ref bool openerPending)
        {
            if (!openerPending || amount <= 0) return amount;
            openerPending = false;
            return Math.Max(1, (int)Math.Round(amount * (double)InvisibleOpenerDamageMultiplier));
        }

        public static float AttackMultiplier(List<ActiveStatusEffect> list) => Has(list, StatusEffectType.Berserk) ? BerserkAtkMultiplier : 1f;
        public static float DefenseMultiplier(List<ActiveStatusEffect> list) => DefenseMultiplierForRank(list, StatusTargetRank.Common);

        /// <summary>Multiplicador de Defesa Física (Berserk -25% + Presságio -25% comuns/Generais ou -15% Boss).</summary>
        public static float DefenseMultiplierForRank(List<ActiveStatusEffect> list, StatusTargetRank rank)
        {
            float m = Has(list, StatusEffectType.Berserk) ? BerserkDefMultiplier : 1f;
            if (Has(list, StatusEffectType.Pressagio))
                m *= rank == StatusTargetRank.Boss
                    ? SpecialCosmicMageClassSystem.PressagioBossDefMultiplier
                    : SpecialCosmicMageClassSystem.PressagioPhysicalDefMultiplier;
            return m;
        }

        /// <summary>Multiplicador de Defesa Mágica (Presságio -25% comuns/Generais ou -15% Boss).</summary>
        public static float MagicDefenseMultiplierForRank(List<ActiveStatusEffect> list, StatusTargetRank rank)
        {
            if (!Has(list, StatusEffectType.Pressagio)) return 1f;
            return rank == StatusTargetRank.Boss
                ? SpecialCosmicMageClassSystem.PressagioBossDefMultiplier
                : SpecialCosmicMageClassSystem.PressagioMagicDefMultiplier;
        }

        public static float MagicPowerMultiplier(List<ActiveStatusEffect> list) => Has(list, StatusEffectType.Faith) ? FaithMagicMultiplier : 1f;

        /// <summary>Undead: cura vira dano (valor negativo = dano).</summary>
        public static int ResolveHealAmount(List<ActiveStatusEffect> list, int amount) => Has(list, StatusEffectType.Undead) ? -amount : amount;

        /// <summary>Reraise: ao chegar a 0 HP revive uma vez com 25% do HP máx (consome o status).</summary>
        public static bool TryConsumeReraise(List<ActiveStatusEffect> list, int maxHp, ref int hp)
        {
            if (hp > 0 || !Has(list, StatusEffectType.Reraise)) return false;
            Remove(list, StatusEffectType.Reraise);
            hp = Math.Max(1, (int)Math.Round(maxHp * ReraiseHpFraction));
            return true;
        }

        /// <summary>Reflect: rebate a próxima magia de alvo único (consome o status).</summary>
        public static bool TryReflect(List<ActiveStatusEffect> list, bool isMagic, bool singleTarget)
            => isMagic && singleTarget && Has(list, StatusEffectType.Reflect) && Remove(list, StatusEffectType.Reflect);

        /// <summary>Float: imune a área no chão e ao elemento Terra.</summary>
        public static bool IsImmuneToHit(List<ActiveStatusEffect> list, bool groundAoe, ElementType element)
            => Has(list, StatusEffectType.Float) && (groundAoe || element == ElementType.Earth);

        /// <summary>Invisible: sem aggro por visão (som continua).</summary>
        public static bool BlocksSightAggro(List<ActiveStatusEffect> list) => Has(list, StatusEffectType.Invisible);

        /// <summary>Invisible acaba ao atacar.</summary>
        public static bool BreakInvisibleOnAttack(List<ActiveStatusEffect> list) => Remove(list, StatusEffectType.Invisible);

        public struct TickResult
        {
            public int Heal;
            public int Damage;      // Poison
            public int BurnDamage;  // Burn (Fogo)
            public bool DoomKnockout;
        }

        /// <summary>Avança os status: Regen/Poison/Burn a cada tick (4 s) em % do HP máx (Poison/Burn com teto por patamar); Doom ao expirar = nocaute.</summary>
        public static TickResult Tick(List<ActiveStatusEffect> list, float dt, int maxHp, StatusTargetRank rank = StatusTargetRank.Common)
            => TickCore(list, dt, maxHp, rank, false);

        /// <summary>
        /// Herói/parceiro: Poison/Burn batem a cada <see cref="PartyDotTickSeconds"/> com <see cref="PartyPoisonMaxHpFractionPerTick"/> /
        /// <see cref="PartyBurnMaxHpFractionPerTick"/> do HP máx (o DoT de 12,5% a cada 4 s dos inimigos mataria o herói em segundos,
        /// já que o golpe comum do monstro dá 1 de dano). Regen e Doom seguem o tick normal de 4 s.
        /// ATENÇÃO: aqui Damage/BurnDamage = NÚMERO DE TICKS ocorridos; converta com <see cref="PartyDotDamage"/> (aplica a resistência).
        /// </summary>
        public static TickResult TickParty(List<ActiveStatusEffect> list, float dt, int maxHp)
            => TickCore(list, dt, maxHp, StatusTargetRank.Common, true);

        /// <summary>Herói/parceiro: Queimadura a cada 2 s (2,5% do HP máx).</summary>
        public const float PartyDotTickSeconds = 2f;
        public const float PartyBurnMaxHpFractionPerTick = 0.025f;
        public const float PartyPoisonMaxHpFractionPerTick = 0.035f;

        /// <summary>Dano de um tick de DoT no herói/parceiro, já com a resistência (0–100 %) do alvo. Mínimo 1 se a resistência não for total.</summary>
        public static int PartyDotDamage(StatusEffectType t, int maxHp, float resistPercent)
        {
            float frac = t == StatusEffectType.Burn ? PartyBurnMaxHpFractionPerTick : PartyPoisonMaxHpFractionPerTick;
            float res = Math.Min(100f, Math.Max(0f, resistPercent));
            if (res >= 100f) return 0;
            int raw = Math.Max(1, (int)Math.Round(Math.Max(1, maxHp) * frac));
            return Math.Max(1, (int)Math.Round(raw * (1f - res / 100f)));
        }

        /// <summary>DoT nunca derruba o herói/parceiro (mínimo 1 HP): só um golpe de monstro nocauteia. Retorna o dano realmente aplicado.</summary>
        public static int ApplyDotKeepingOneHp(ref int hp, int damage)
        {
            if (damage <= 0 || hp <= 1) return 0;
            int dealt = Math.Min(damage, hp - 1);
            hp -= dealt;
            return dealt;
        }

        private static TickResult TickCore(List<ActiveStatusEffect> list, float dt, int maxHp, StatusTargetRank rank, bool party)
        {
            var r = new TickResult();
            if (list == null || dt <= 0f) return r;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var s = list[i];
                float before = s.RemainingSeconds;
                s.RemainingSeconds -= dt;
                s.TickTimer += Math.Min(dt, Math.Max(0f, before));
                bool partyDot = party && (s.Type == StatusEffectType.Poison || s.Type == StatusEffectType.Burn);
                float period = partyDot ? PartyDotTickSeconds : StatusTickSeconds;
                while (s.TickTimer >= period - 1e-4f)
                {
                    s.TickTimer -= period;
                    if (s.Type == StatusEffectType.Regen) r.Heal += Math.Max(1, (int)Math.Round(maxHp * RegenMaxHpFractionPerTick));
                    else if (s.Type == StatusEffectType.Poison) r.Damage += partyDot ? 1 : Math.Max(1, (int)Math.Round(maxHp * DotFractionPerTick(rank, StatusEffectType.Poison)));
                    else if (s.Type == StatusEffectType.Burn) r.BurnDamage += partyDot ? 1 : Math.Max(1, (int)Math.Round(maxHp * DotFractionPerTick(rank, StatusEffectType.Burn)));
                }
                if (s.RemainingSeconds <= 0f)
                {
                    if (s.Type == StatusEffectType.Doom) r.DoomKnockout = true;
                    list.RemoveAt(i);
                }
            }
            return r;
        }
    }

    /// <summary>Regras de status específicas de skill que o CODEX descreve (Oráculo Quântico).</summary>
    public static class SkillStatusSpecials
    {
        /// <summary>ora_temporal_collapse / ete_juizo_eternidade: estende Stop em +2 turnos (+8 s) em quem já está em Stop; senão aplica Stop base.</summary>
        public static bool ExtendsStop(string skillId)
            => skillId == "ora_temporal_collapse"
            || string.Equals(skillId, ClonePathCatalog.EteJuizoEternidade, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// CODEX: ora_chrono_dart — quem já estava em Slow vai direto para Stop (16 s); ora_time_dilation / ete_campo_estase — idem (8 s).
        /// </summary>
        public static bool TryEscalateSlowToStop(string skillId, out float stopSeconds)
        {
            stopSeconds = 0f;
            if (skillId == "ora_chrono_dart") { stopSeconds = 16f; return true; }
            if (skillId == "ora_time_dilation" || string.Equals(skillId, ClonePathCatalog.EteCampoEstase, StringComparison.OrdinalIgnoreCase))
            {
                stopSeconds = MapStatusRules.DefaultEscalatedStopSeconds;
                return true;
            }
            return false;
        }
    }

    /// <summary>Multi-hit, canal e ricochete: o total sai UMA vez da fórmula documentada e é repartido sem perder nada.</summary>
    public static class SkillHitRules
    {
        private static readonly Regex ExactCount = new Regex(
            @"\b(\d+|duplo|dupla|dois|duas|três|tres|quatro|cinco|seis|sete|oito|nove)\s+(cortes?|golpes?|disparos?|impactos?|cometas?|socos?|tiros?|estocadas?)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex SuffixDoubleCount = new Regex(
            @"\b(corte|golpe|disparo|impacto|cometa|soco|tiro|estocada)\s+(duplo|dupla)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex RangeCount = new Regex(@"\b(\d+)\s+a\s+(\d+)\s+(cortes|golpes|disparos|impactos|cometas|socos|tiros)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex ChainCount = new Regex(@"ricochete\w*\s+em\s+até\s+(\d+)\s+alvos",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Raio do salto do ricochete: "alvos próximos" = padrão de área de 1 célula (JobCatalog AoeRadius 1 → 1,5 célula).</summary>
        public const float ChainJumpRadiusMeters = 1.5f * SkillDeliveryRules.TileMeters;

        private static int WordToInt(string w)
        {
            switch (w.ToLowerInvariant())
            {
                case "duplo": case "dupla":
                case "dois": case "duas": return 2;
                case "três": case "tres": return 3;
                case "quatro": return 4;
                case "cinco": return 5;
                case "seis": return 6;
                case "sete": return 7;
                case "oito": return 8;
                case "nove": return 9;
                default: return int.TryParse(w, out int n) ? n : 1;
            }
        }

        /// <summary>Faixa "3 a 9 impactos" no texto do registro.</summary>
        public static bool HasHitCountRange(string mechanics) => !string.IsNullOrEmpty(mechanics) && RangeCount.IsMatch(mechanics);

        /// <summary>Rank máximo das skills ativas na árvore (SkillTreeSystem: ativas MaxRank 5).</summary>
        public const int ActiveSkillMaxRank = 5;

        public static bool TryParseHitCountRange(string mechanics, out int min, out int max)
        {
            min = max = 1;
            if (string.IsNullOrEmpty(mechanics)) return false;
            var m = RangeCount.Match(mechanics);
            if (!m.Success) return false;
            int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value);
            min = Mathf.Clamp(Math.Min(a, b), 1, 12);
            max = Mathf.Clamp(Math.Max(a, b), 1, 12);
            return true;
        }

        /// <summary>
        /// Número de acertos pelo nível da skill: faixa "3 a 9" é determinística e linear (mínimo no Lv1, máximo no rank máximo;
        /// decisão do 3d Specialist). Rank 0 (skill na barra sem rank na árvore) conta como Lv1. Sem faixa = contagem exata do texto.
        /// A soma das partes continua igual ao dano de 1 golpe (SplitTotal).
        /// </summary>
        public static int HitCountForRank(string mechanics, int rank, int maxRank = ActiveSkillMaxRank)
        {
            if (!TryParseHitCountRange(mechanics, out int min, out int max)) return ParseExactHitCount(mechanics);
            if (maxRank <= 1) return max;
            int r = Mathf.Clamp(rank, 1, maxRank);
            return min + (int)Math.Round((r - 1) * (max - min) / (double)(maxRank - 1), MidpointRounding.AwayFromZero);
        }

        /// <summary>Contagem exata do texto ("3 cortes", "Três cortes", "duplo golpe", "corte duplo", "4 disparos", "6 cometas"); 1 se não houver.</summary>
        public static int ParseExactHitCount(string mechanics)
        {
            if (string.IsNullOrEmpty(mechanics) || HasHitCountRange(mechanics)) return 1;
            var m = ExactCount.Match(mechanics);
            if (m.Success) return Mathf.Clamp(WordToInt(m.Groups[1].Value), 1, 12);
            if (SuffixDoubleCount.IsMatch(mechanics)) return 2;
            return 1;
        }

        public static int ParseChainTargets(string mechanics)
        {
            if (string.IsNullOrEmpty(mechanics)) return 1;
            var m = ChainCount.Match(mechanics);
            return m.Success && int.TryParse(m.Groups[1].Value, out int n) ? Mathf.Clamp(n, 1, 12) : 1;
        }

        /// <summary>Canalizada: "feixe contínuo"/"canaliz". ("dano contínuo" é DoT de status, não canal.)</summary>
        public static bool IsChanneled(string mechanics)
        {
            if (string.IsNullOrEmpty(mechanics)) return false;
            string t = mechanics.ToLowerInvariant();
            return t.Contains("feixe contínuo") || t.Contains("feixe continuo") || t.Contains("canaliz");
        }

        /// <summary>"DOBRA o dano (2.0x) em alvos sob Slow/Stop" (CODEX ora_temporal_collapse).</summary>
        public static bool DoublesVsSlowOrStop(string mechanics)
        {
            if (string.IsNullOrEmpty(mechanics)) return false;
            string t = mechanics.ToLowerInvariant();
            return t.Contains("dobra o dano") && t.Contains("slow") && t.Contains("stop");
        }

        /// <summary>Reparte o total em partes inteiras cuja soma é exatamente o total. O resto da divisão vai para as
        /// ÚLTIMAS partes (o golpe/tick final nunca é menor que os anteriores); partes diferem no máximo em 1.</summary>
        public static int[] SplitTotal(int total, int parts)
        {
            parts = Math.Max(1, parts);
            total = Math.Max(0, total);
            var r = new int[parts];
            int baseV = total / parts, rem = total % parts;
            for (int i = 0; i < parts; i++) r[i] = baseV + (i >= parts - rem ? 1 : 0);
            return r;
        }

        /// <summary>Ricochete: a partir do primeiro alvo, salta para o mais próximo ainda não atingido dentro do raio (linha livre no grid).</summary>
        public static void ResolveChain(int firstIdx, int maxTargets, float jumpRadius, IList<Vector3> positions,
            Func<Vector3, Vector3, bool> lineClear, List<int> outOrder)
        {
            outOrder.Clear();
            if (firstIdx < 0 || firstIdx >= positions.Count) return;
            outOrder.Add(firstIdx);
            int cur = firstIdx;
            while (outOrder.Count < maxTargets)
            {
                int best = -1;
                float bd = jumpRadius;
                for (int i = 0; i < positions.Count; i++)
                {
                    if (outOrder.Contains(i)) continue;
                    float d = SkillDeliveryRules.FlatDistance(positions[cur], positions[i]);
                    if (d > bd) continue;
                    if (lineClear != null && !lineClear(positions[cur], positions[i])) continue;
                    bd = d; best = i;
                }
                if (best < 0) break;
                outOrder.Add(best);
                cur = best;
            }
        }
    }
}
