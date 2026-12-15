using System.Text;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Monta o texto do tooltip de skill do HUD (puro, testável). Só usa dados que o slot já tem.</summary>
    public static class SkillTooltipFormatter
    {
        public static string Title(ClassSkillBarSlotData d)
        {
            if (d == null || !d.HasSkill) return "";
            return !string.IsNullOrEmpty(d.DisplayName) ? d.DisplayName : d.ShortLabel;
        }

        /// <summary>Linha de custos e regras: "12 MP · Recarga 8s · Alcance 3 · Fogo · Área".</summary>
        public static string MetaLine(ClassSkillBarSlotData d)
        {
            if (d == null || !d.HasSkill) return "";
            var sb = new StringBuilder(64);
            if (d.TpCost > 0) Append(sb, $"{d.TpCost} TP");
            if (d.MpCost > 0) Append(sb, $"{d.MpCost} MP");
            if (d.TpCost <= 0 && d.MpCost <= 0) Append(sb, "Sem custo");
            Append(sb, d.CooldownTotalSeconds > 0.01f ? $"Recarga {FormatSeconds(d.CooldownTotalSeconds)}" : "Sem recarga");
            if (d.RangeMax > 1) Append(sb, $"Alcance {d.RangeMax}");
            if (d.Element != ElementType.Physical) Append(sb, ElementName(d.Element));
            if (d.IsAreaOfEffect) Append(sb, "Área");
            if (d.IsHeal) Append(sb, "Cura");
            else if (d.IsSelfOrPartyBuff) Append(sb, "Bênção");
            if (d.AppliesKnockback) Append(sb, "Empurra");
            return sb.ToString();
        }

        /// <summary>Rótulo do tipo de dano ("Físico", "Mágico", "Misto", "Cura", "Suporte").</summary>
        public static string DamageTypeLabel(SkillDamageType type, bool english = false)
            => english ? SkillDamageTypeRules.LabelEn(type) : SkillDamageTypeRules.LabelPt(type);

        /// <summary>
        /// Linha do tipo de dano com a cor do tipo (rich text do HUD): "■ Mágico · Dano base 124".
        /// Cura/Suporte mostram só o rótulo (sem número). <paramref name="baseDamage"/> vem de
        /// <see cref="SkillDamageTypeRules.PreviewBaseDamage"/>.
        /// </summary>
        public static string DamageTypeLine(ClassSkillBarSlotData d, int baseDamage, bool english = false)
        {
            if (d == null || !d.HasSkill) return "";
            string hex = ColorUtility.ToHtmlStringRGB(PDDesignSystem.DamageTypeColor(d.DamageType));
            string label = DamageTypeLabel(d.DamageType, english);
            string text = d.DamageType.DealsDamage()
                ? (english ? $"{label} · Base damage {baseDamage}" : $"{label} · Dano base {baseDamage}")
                : label;
            return $"<color=#{hex}>■ {text}</color>";
        }

        /// <summary>Linha de estado (vazia quando pronta): bloqueio por nível ou recarga restante.</summary>
        public static string StateLine(ClassSkillBarSlotData d)
        {
            if (d == null || !d.HasSkill) return "";
            if (!d.IsUnlocked)
                return d.RequiresSkillTreeUnlock
                    ? "Desbloqueie na aba Magias"
                    : $"Libera no Nv.{d.RequiredLevel}";
            if (d.IsOnCooldown) return $"Recarregando: {SkillCooldownRadialModel.FormatRemaining(d.CooldownRemainingSeconds)}";
            return "";
        }

        /// <summary>Linha de teatro AAA da skill: Arquétipo UI-UX · 5–7 Estágios · Clima · Solo · Distorção Temporal/Gravidade.</summary>
        public static string CinematicsLine(ClassSkillBarSlotData d, bool english = false)
        {
            if (d == null || !d.HasSkill || string.IsNullOrEmpty(d.SkillId)) return "";
            var profile = SkillCinematicsAndUxCatalog.GetProfile(d.SkillId);
            if (profile == null) return "";

            var sb = new StringBuilder(96);
            string archetype = SkillCinematicsAndUxCatalog.GetUiUxArchetypeNamePt(profile.UiUxStyle);
            Append(sb, $"✦ {archetype}");
            Append(sb, english ? $"{profile.StageCount} Stages" : $"{profile.StageCount} Estágios");
            if (profile.Weather != null)
                Append(sb, english ? profile.Weather.LabelEn : profile.Weather.LabelPt);
            if (profile.Ground != null)
                Append(sb, english ? profile.Ground.LabelEn : profile.Ground.LabelPt);
            if (profile.TemporalGravity != null && profile.TemporalGravity.HasTemporalOrGravityEffect)
                Append(sb, english ? profile.TemporalGravity.StatusLabelEn : profile.TemporalGravity.StatusLabelPt);
            return sb.ToString();
        }

        /// <summary>Nome PT-BR do elemento — delega ao mapa único <see cref="ElementDisplayNames"/>.</summary>
        public static string ElementName(ElementType e) => ElementDisplayNames.Pt(e);

        private static string FormatSeconds(float s)
        {
            return (s - (int)s) < 0.05f ? $"{(int)s}s" : $"{s:0.#}s";
        }

        private static void Append(StringBuilder sb, string part)
        {
            if (string.IsNullOrEmpty(part)) return;
            if (sb.Length > 0) sb.Append("  ·  ");
            sb.Append(part);
        }
    }
}
