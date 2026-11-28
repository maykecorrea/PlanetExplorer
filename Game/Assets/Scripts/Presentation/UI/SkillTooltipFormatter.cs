using System.Text;
using PlanetDiscover.Core.Combat;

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

        /// <summary>Linha de estado (vazia quando pronta): bloqueio por nível ou recarga restante.</summary>
        public static string StateLine(ClassSkillBarSlotData d)
        {
            if (d == null || !d.HasSkill) return "";
            if (!d.IsUnlocked) return $"Libera no Nv.{d.RequiredLevel}";
            if (d.IsOnCooldown) return $"Recarregando: {SkillCooldownRadialModel.FormatRemaining(d.CooldownRemainingSeconds)}";
            return "";
        }

        public static string ElementName(ElementType e)
        {
            switch (e)
            {
                case ElementType.Physical: return "Físico";
                case ElementType.Fire: return "Fogo";
                case ElementType.Water: return "Água";
                case ElementType.Lightning: return "Raio";
                case ElementType.Cosmic: return "Cósmico";
                case ElementType.Ice: return "Gelo";
                case ElementType.Earth: return "Terra";
                case ElementType.Wind: return "Vento";
                case ElementType.Light: return "Luz";
                case ElementType.Dark: return "Trevas";
                default: return e.ToString();
            }
        }

        private static string FormatSeconds(float s)
        {
            return (s - (int)s) < 0.05f ? $"{(int)s}s" : $"{s:0.#}s";
        }

        private static void Append(StringBuilder sb, string part)
        {
            if (sb.Length > 0) sb.Append("  ·  ");
            sb.Append(part);
        }
    }
}
