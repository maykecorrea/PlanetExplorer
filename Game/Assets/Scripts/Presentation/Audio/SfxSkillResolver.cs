using System;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Skill → referências "pasta/nome" (puro; testado em EditMode): usa o SKILL_SFX_MAP.csv (SkillSfxCatalog)
    /// e, para skill fora da tabela, cai no padrão do SfxLibrary (elemento + tipo de entrega).
    /// </summary>
    public static class SfxSkillResolver
    {
        public static bool IsSummonSkillId(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            string s = skillId.Trim();
            return string.Equals(s, ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase)
                || s.StartsWith("inv_", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsVoidSpecterBoltTag(string tag, out bool isOvercharge)
        {
            isOvercharge = false;
            if (string.IsNullOrWhiteSpace(tag)) return false;
            string s = tag.Trim();
            if (string.Equals(s, ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase))
                return true;
            bool looksLikeBolt =
                s.StartsWith(ClonePathCatalog.VazInvocarEspectro + "_", StringComparison.OrdinalIgnoreCase)
                || s.StartsWith(ClonePathCatalog.VazInvocarEspectro + ":", StringComparison.OrdinalIgnoreCase)
                || s.IndexOf("specter_bolt", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("espectro_bolt", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!looksLikeBolt) return false;
            isOvercharge = s.IndexOf("overcharge", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("sobrecarga", StringComparison.OrdinalIgnoreCase) >= 0;
            return true;
        }

        private static bool IsVoidSpecterRootId(string skillId)
            => !string.IsNullOrWhiteSpace(skillId)
               && string.Equals(skillId.Trim(), ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase);

        public static string[] SummonSpawnRefs(string skillId) =>
            new[] { "skills/support_summon", "skills/cast_dark" };

        public static string[] SummonBoltCastRefs() =>
            new[] { "skills/cast_dark", "skills/line_dark" };

        public static string[] SummonBoltImpactRefs(bool isOvercharge) =>
            isOvercharge
                ? new[] { "skills/area_dark", "skills/impact_dark" }
                : new[] { "skills/impact_dark", "skills/area_dark" };

        public static string[] SummonDismissRefs() =>
            new[] { "skills/blink_out", "status/debuff_end" };

        public static ElementType ElementOf(string skillId)
        {
            if (SkillSfxCatalog.TryGet(skillId, out var e) && !string.IsNullOrEmpty(e.Element)
                && Enum.TryParse(e.Element, true, out ElementType el))
                return el;
            if (ClonePathCatalog.TryGetSkill(skillId, out var csk))
                return csk.Element;
            if (IsVoidSpecterBoltTag(skillId, out _))
                return ElementType.Dark;
            if (AetherChroniclesCatalog.TryFindSkillEntry(skillId, out var aetherSk) && aetherSk != null)
                return aetherSk.Element;
            return ElementType.Physical;
        }

        /// <summary>Som do início do gesto; null = suporte (o som sai no efeito).</summary>
        public static string CastRef(string skillId)
        {
            if (SkillSfxCatalog.TryGet(skillId, out var e)) return string.IsNullOrEmpty(e.Cast) ? null : e.Cast;
            if (ClonePathCatalog.TryGetSkill(skillId, out var csk))
            {
                if (csk.IsPureSupport) return null;
                return "skills/" + SfxLibrary.CastName(csk.Element);
            }
            if (IsVoidSpecterBoltTag(skillId, out _))
                return "skills/cast_dark";
            if (AetherChroniclesCatalog.TryFindSkillEntry(skillId, out var aetherSk) && aetherSk != null)
                return "skills/" + SfxLibrary.CastName(aetherSk.Element);
            return "skills/" + SfxLibrary.CastName(ElementType.Physical);
        }

        /// <summary>Impacto: o do CSV; fora dele, candidatos por tipo (area_/line_/cone_ → impact_).</summary>
        public static string[] ImpactRefs(string skillId, SkillDeliveryType type)
        {
            if (SkillSfxCatalog.TryGet(skillId, out var e) && !string.IsNullOrEmpty(e.Impact))
                return new[] { e.Impact };
            if (IsVoidSpecterBoltTag(skillId, out bool isOvercharge) && !IsVoidSpecterRootId(skillId))
                return SummonBoltImpactRefs(isOvercharge);
            if (IsSummonSkillId(skillId))
                return new[] { "skills/support_summon" };
            if (ClonePathCatalog.TryGetSkill(skillId, out var csk) && csk.IsPureSupport)
                return new[] { csk.IsSupportHeal ? "skills/support_heal" : "skills/support_buff" };
            var names = SfxLibrary.ImpactNames(type, ElementOf(skillId));
            var refs = new string[names.Length + 1];
            for (int i = 0; i < names.Length; i++) refs[i] = "skills/" + names[i];
            refs[names.Length] = "skills/impact_physical";
            return refs;
        }

        /// <summary>Loop do projétil em voo: CSV; senão o do elemento; senão o físico.</summary>
        public static string[] FlightLoopRefs(string skillId)
        {
            if (SkillSfxCatalog.TryGet(skillId, out var e) && !string.IsNullOrEmpty(e.FlightLoop))
                return new[] { e.FlightLoop, "skills/projectile_loop_physical" };
            var el = ElementOf(skillId);
            if (el == ElementType.Dark)
                return new[] { "skills/" + SfxLibrary.ProjectileLoopName(el), "skills/projectile_loop_cosmic", "skills/projectile_loop_physical" };
            return new[] { "skills/" + SfxLibrary.ProjectileLoopName(el), "skills/projectile_loop_physical" };
        }

        public static bool HasExtra(string skillId, string reference)
        {
            if (SkillSfxCatalog.TryGet(skillId, out var e) && e.HasExtra(reference))
                return true;
            if (ClonePathCatalog.TryGetSkill(skillId, out var csk))
            {
                if (string.Equals(csk.SkillId, ClonePathCatalog.EteDobraRealidade, StringComparison.OrdinalIgnoreCase)
                    && (reference == "skills/blink_out" || reference == "skills/blink_in"))
                    return true;
                if ((string.Equals(csk.SkillId, ClonePathCatalog.SolPilaresFogo, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(csk.SkillId, ClonePathCatalog.SolSupernovaEterna, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(csk.SkillId, ClonePathCatalog.VazChuvaMeteoros, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(csk.SkillId, ClonePathCatalog.VazBuracoNegro, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(csk.SkillId, ClonePathCatalog.VazColapsoApocalipse, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(csk.SkillId, ClonePathCatalog.EteJuizoEternidade, StringComparison.OrdinalIgnoreCase))
                    && (reference == "skills/ground_incoming" || reference == "skills/telegraph_loop"))
                    return true;
            }
            return false;
        }

        /// <summary>Som do status aplicado: status/{tipo}_apply; senão o status_sfx do CSV.</summary>
        public static string[] StatusApplyRefs(string skillId, StatusEffectType st)
        {
            string a = "status/" + SfxLibrary.StatusApplyName(st);
            if (SkillSfxCatalog.TryGet(skillId, out var e) && !string.IsNullOrEmpty(e.StatusSfx) && e.StatusSfx != a)
                return new[] { a, e.StatusSfx };
            return new[] { a };
        }

        /// <summary>Tick de 4 s com som próprio (Poison/Burn/Regen/Doom); null = sem som.</summary>
        public static string StatusTickRef(StatusEffectType t)
        {
            switch (t)
            {
                case StatusEffectType.Poison: return "status/poison_tick";
                case StatusEffectType.Burn: return "status/burn_tick";
                case StatusEffectType.Regen: return "status/regen_tick";
                case StatusEffectType.Doom: return "status/doom_tick";
                default: return null;
            }
        }

        /// <summary>Fim do status: específico (Doom/Stop/Petrify) ou buff_end / debuff_end.</summary>
        public static string StatusEndRef(StatusEffectType t, bool positive)
        {
            switch (t)
            {
                case StatusEffectType.Doom: return "status/doom_end";
                case StatusEffectType.Stop: return "status/stop_end";
                case StatusEffectType.Petrify: return "status/petrify_break";
                default: return positive ? "status/buff_end" : "status/debuff_end";
            }
        }

        /// <summary>Golpe do Boss pelo movimento; null = sem som de entrada.</summary>
        public static string BossMoveRef(CrabBossMoveKind m)
        {
            switch (m)
            {
                case CrabBossMoveKind.Attack1_ClawSmash: return "boss/crab_claw";
                case CrabBossMoveKind.Attack2_PincerStun: return "boss/crab_pincer";
                case CrabBossMoveKind.Attack3_SwordCleave: return "boss/crab_cleave";
                case CrabBossMoveKind.Charge: return "boss/crab_charge";
                case CrabBossMoveKind.HitReact: return "boss/crab_hit";
                case CrabBossMoveKind.Death: return "boss/crab_death";
                case CrabBossMoveKind.SeismicRootSlam: return "boss/crab_claw";   // as duas pinças batem no chão
                case CrabBossMoveKind.Staggered: return "boss/crab_hit";          // Quebra de Postura
                case CrabBossMoveKind.PhaseShift: return "boss/crab_roar";        // árvore do cristal acende / troca de casca
                default: return null;
            }
        }

        /// <summary>Prefixo do monstro; espécie sem som próprio usa o do batedor fraco (nunca fica mudo).</summary>
        public static string MonsterKeyOrFallback(string speciesId) => SfxLibrary.MonsterKey(speciesId) ?? "scout_weak";

        /// <summary>Herói: dano &lt; 15 % do HP máx. = hurt_light; senão hurt_heavy.</summary>
        public static string HeroHurtRef(int damage, int maxHp) =>
            maxHp > 0 && (long)damage * 100 < (long)maxHp * 15 ? "hero/hurt_light" : "hero/hurt_heavy"; // inteiro: 0.15f*100 = 15.000001 punha 15 % como leve

        /// <summary>Toast: erro (sem MP, sem alvo, bloqueado, recarga), missão concluída ou aviso comum.</summary>
        public static string ToastSfxName(string message)
        {
            if (string.IsNullOrEmpty(message)) return null;
            string m = message.ToLowerInvariant();
            if (m.EndsWith(" ativado.") || m.EndsWith(" ativado")) return null; // buff ligado: o som já veio da skill (antes do erro: "sobrecarga" contém "recarga")
            // Evita falso positivo em "desbloqueado/desbloquear" ("bloque"), "sobrecarga" fora de alerta crítico ("recarga")
            // e referências ao Espectro/Caminho do Vazio ou invocação ("vazio") fora de erro real de slot/inventário vazio.
            string errScan = (" " + m)
                .Replace("desbloque", " ")
                .Replace("fonte de silêncio", " ")
                .Replace("fonte de silencio", " ")
                .Replace("espectros do vazio", " ")
                .Replace("espectro do vazio", " ")
                .Replace(" do vazio", " ")
                .Replace("(do vazio", " ")
                .Replace(" no vazio", " ")
                .Replace(" ao vazio", " ")
                .Replace(" pelo vazio", " ")
                .Replace(" vazio cósmico", " ")
                .Replace(" vazio cosmico", " ")
                .Replace(" vazio transcendental", " ");
            if (!errScan.Contains("sobrecarga crít") && !errScan.Contains("sobrecarga crit"))
                errScan = errScan.Replace("sobrecarga", " ");
            if (m.Contains("não conclu") || m.Contains("nao conclu"))
                return "error";
            if ((m.Contains("missão") || m.Contains("missao") || m.Contains("quest")) && m.Contains("conclu"))
                return "quest_complete";
            bool hasEmptyVazio = errScan.Contains("vazio")
                && (!m.Contains("invocad") || errScan.Contains("slot vazio") || errScan.Contains("inventário vazio") || errScan.Contains("inventario vazio"));
            if (m.Contains("insuficiente") || m.Contains("sem alvo") || hasEmptyVazio || m.Contains("libera no")
                || errScan.Contains("bloque") || m.Contains("não pode") || m.Contains("nao pode") || errScan.Contains("recarga")
                || errScan.Contains("silenc") || m.Contains("falh") || m.StartsWith("erro") || m.Contains(" erro")) // palavra "erro": "derrotado" contém "erro"
                return "error";
            return "notification";
        }
    }
}
