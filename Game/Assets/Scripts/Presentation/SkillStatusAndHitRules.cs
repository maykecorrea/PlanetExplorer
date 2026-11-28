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
    public static class MapStatusRules
    {
        /// <summary>1 turno = 4 s: CODEX "+2 turnos extras (+8s)" (ora_temporal_collapse) e "3+ turnos (20s)".</summary>
        public const float TurnSeconds = 4f;
        public const float HasteActionMultiplier = 1.5f;     // Haste: +50% velocidade (CODEX §4.3 buff 3)
        public const float SlowActionMultiplier = 0.5f;      // Slow: -50% velocidade (CODEX §4.3 debuff 7)
        public const float ProtectShellDamageMultiplier = 0.67f; // Protect/Shell: -33% dano recebido (buffs 1 e 2)
        public const float RegenMaxHpFractionPerTurn = 0.10f;    // Regen: 10% do HP máx por turno (buff 4)
        public const float PoisonMaxHpFractionPerTurn = 0.125f;  // Poison: 12,5% do HP máx por turno (debuff 1)
        public const int DoomTurns = 3;                          // Doom: 3 turnos até o nocaute (debuff 13)

        /// <summary>Status que o mapa em tempo real resolve hoje. Os demais ficam de fora (ver relatório).</summary>
        public static bool IsSupportedOnMap(StatusEffectType t)
        {
            switch (t)
            {
                case StatusEffectType.Haste: case StatusEffectType.Slow: case StatusEffectType.Regen: case StatusEffectType.Poison:
                case StatusEffectType.Protect: case StatusEffectType.Shell: case StatusEffectType.Stun: case StatusEffectType.Stop:
                case StatusEffectType.Sleep: case StatusEffectType.Immobilize: case StatusEffectType.Disable: case StatusEffectType.Doom:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsPositive(StatusEffectType t) => ClassSkillBarAndCooldownSystem.IsPositiveStatus(t);

        /// <summary>Duração: Doom = 3 turnos (doc); senão StatusDuration do JobCatalog; sem registro, o padrão do próprio SkillDefinition.</summary>
        public static float ResolveDurationSeconds(string skillId, StatusEffectType t)
        {
            if (t == StatusEffectType.Doom) return DoomTurns * TurnSeconds;
            var def = string.IsNullOrEmpty(skillId) ? null : JobCatalog.GetSkill(skillId);
            return def != null && def.StatusDuration > 0f ? def.StatusDuration : new SkillDefinition().StatusDuration;
        }

        public static void ApplyOrRefresh(List<ActiveStatusEffect> list, StatusEffectType t, float seconds)
        {
            if (list == null || t == StatusEffectType.None || seconds <= 0f) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Type != t) continue;
                if (t != StatusEffectType.Doom) list[i].RemainingSeconds = Math.Max(list[i].RemainingSeconds, seconds); // Doom não reinicia a contagem
                return;
            }
            list.Add(new ActiveStatusEffect { Type = t, RemainingSeconds = seconds, TickTimer = 0f });
        }

        public static bool Has(List<ActiveStatusEffect> list, StatusEffectType t)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++) if (list[i].Type == t && list[i].RemainingSeconds > 0f) return true;
            return false;
        }

        /// <summary>Velocidade de ação (ataque/cadência). Slow tem prioridade sobre Haste (mesma ordem do RealTimeTacticalCombatEngine).</summary>
        public static float ActionSpeedMultiplier(List<ActiveStatusEffect> list)
        {
            if (Has(list, StatusEffectType.Slow)) return SlowActionMultiplier;
            if (Has(list, StatusEffectType.Haste)) return HasteActionMultiplier;
            return 1f;
        }

        /// <summary>Stop congela movimento; Stun/Sleep param a unidade; Immobilize zera movimento (CODEX §4.3).</summary>
        public static bool CanMove(List<ActiveStatusEffect> list)
            => !(Has(list, StatusEffectType.Stop) || Has(list, StatusEffectType.Stun) || Has(list, StatusEffectType.Sleep) || Has(list, StatusEffectType.Immobilize));

        /// <summary>Disable impede ataques (anda); Stop/Stun/Sleep impedem tudo.</summary>
        public static bool CanAct(List<ActiveStatusEffect> list)
            => !(Has(list, StatusEffectType.Stop) || Has(list, StatusEffectType.Stun) || Has(list, StatusEffectType.Sleep) || Has(list, StatusEffectType.Disable));

        public static float MoveSpeedMultiplier(List<ActiveStatusEffect> list)
            => !CanMove(list) ? 0f : (Has(list, StatusEffectType.Slow) ? SlowActionMultiplier : 1f);

        public static float IncomingDamageMultiplier(List<ActiveStatusEffect> list, bool physical)
            => Has(list, physical ? StatusEffectType.Protect : StatusEffectType.Shell) ? ProtectShellDamageMultiplier : 1f;

        /// <summary>Sleep: acorda ao sofrer dano físico (CODEX §4.3 debuff 4).</summary>
        public static bool BreakSleepOnPhysicalHit(List<ActiveStatusEffect> list)
        {
            if (list == null) return false;
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i].Type == StatusEffectType.Sleep) { list.RemoveAt(i); return true; }
            return false;
        }

        public struct TickResult
        {
            public int Heal;
            public int Damage;
            public bool DoomKnockout;
        }

        /// <summary>Avança os status: Regen/Poison a cada turno (4 s) em % do HP máx; Doom ao expirar = nocaute.</summary>
        public static TickResult Tick(List<ActiveStatusEffect> list, float dt, int maxHp)
        {
            var r = new TickResult();
            if (list == null || dt <= 0f) return r;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var s = list[i];
                float before = s.RemainingSeconds;
                s.RemainingSeconds -= dt;
                s.TickTimer += Math.Min(dt, Math.Max(0f, before));
                while (s.TickTimer >= TurnSeconds - 1e-4f)
                {
                    s.TickTimer -= TurnSeconds;
                    if (s.Type == StatusEffectType.Regen) r.Heal += Math.Max(1, (int)Math.Round(maxHp * RegenMaxHpFractionPerTurn));
                    else if (s.Type == StatusEffectType.Poison) r.Damage += Math.Max(1, (int)Math.Round(maxHp * PoisonMaxHpFractionPerTurn));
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

    /// <summary>Multi-hit, canal e ricochete: o total sai UMA vez da fórmula documentada e é repartido sem perder nada.</summary>
    public static class SkillHitRules
    {
        private static readonly Regex ExactCount = new Regex(
            @"\b(\d+|dois|duas|três|tres|quatro|cinco|seis|sete|oito|nove)\s+(cortes|golpes|disparos|impactos|cometas|socos|tiros|estocadas)\b",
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

        /// <summary>Faixa "3 a 6 impactos": a doc não diz como escolher dentro da faixa → pergunta pendente ao Mayke (fica 1 acerto).</summary>
        public static bool HasHitCountRange(string mechanics) => !string.IsNullOrEmpty(mechanics) && RangeCount.IsMatch(mechanics);

        /// <summary>Contagem exata do texto ("3 cortes", "Três cortes", "4 disparos", "6 cometas"); 1 se não houver.</summary>
        public static int ParseExactHitCount(string mechanics)
        {
            if (string.IsNullOrEmpty(mechanics) || HasHitCountRange(mechanics)) return 1;
            var m = ExactCount.Match(mechanics);
            if (!m.Success) return 1;
            return Mathf.Clamp(WordToInt(m.Groups[1].Value), 1, 12);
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
