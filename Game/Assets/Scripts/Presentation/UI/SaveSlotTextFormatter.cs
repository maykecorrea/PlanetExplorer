using System;
using System.Globalization;
using System.Text;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Formatação personalizada e limpa dos dados exibidos nos cartões de Checkpoint / 4 Slots de Save:
    /// - Converte identificadores técnicos internos (ex.: <c>CenarioA_CrateraDaNave · Socket_Checkpoint_B</c>)
    ///   em títulos legíveis e imersivos (<c>Khar-Dûn — Cratera da Nave · Checkpoint Sul</c>);
    /// - Converte timestamps ISO-8601 UTC (<c>2026-12-11T11:42:20Z</c>) em data/hora legível (<c>11/12/2026 · 08:42</c>);
    /// - Gera algarismos romanos, códigos de slot e chips de telemetria sem alocações desnecessárias.
    /// </summary>
    public static class SaveSlotTextFormatter
    {
        private static readonly string[] RomanNumerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII" };

        public static string ToRoman(int slotIndex)
        {
            if (slotIndex >= 1 && slotIndex <= RomanNumerals.Length)
                return RomanNumerals[slotIndex - 1];
            return slotIndex.ToString(CultureInfo.InvariantCulture);
        }

        public static string FormatSlotCode(int slotIndex)
        {
            return $"SLOT {slotIndex:00}";
        }

        public static string FormatSaveSourceTag(string slotName, int slotIndex)
        {
            if (slotIndex >= 1)
                return $"SLOT {slotIndex:00}";
            if (string.Equals(slotName, "boss_autocheckpoint", StringComparison.OrdinalIgnoreCase))
                return "BOSS";
            if (!string.IsNullOrEmpty(slotName) &&
                (slotName.StartsWith("cp_", StringComparison.OrdinalIgnoreCase)
                 || slotName.StartsWith("checkpoint_slot_", StringComparison.OrdinalIgnoreCase)))
                return "AUTO-SAVE";
            return "SAVE";
        }

        /// <summary>
        /// Converte rótulos técnicos de cena/socket em nomes limpos de RPG para exibição nos cartões e no cabeçalho.
        /// Também sanitiza mensagens de status que contenham tokens brutos como <c>CenarioA_CrateraDaNave</c>.
        /// </summary>
        public static string FormatLocation(string rawLocation)
        {
            if (string.IsNullOrWhiteSpace(rawLocation))
                return "Khar-Dûn · Checkpoint";

            string cleaned = rawLocation.Trim();
            string[] parts = cleaned.Split(new[] { " · ", "·", "|", "/" }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                return HumanizeToken(cleaned);

            var sb = new StringBuilder(cleaned.Length + 16);
            string prev = null;
            for (int i = 0; i < parts.Length; i++)
            {
                string part = HumanizeToken(parts[i].Trim());
                if (string.IsNullOrWhiteSpace(part)) continue;
                if (prev != null && string.Equals(prev, part, StringComparison.OrdinalIgnoreCase)) continue;
                if (sb.Length > 0) sb.Append("  ·  ");
                sb.Append(part);
                prev = part;
            }

            return sb.Length > 0 ? sb.ToString() : "Khar-Dûn · Checkpoint";
        }

        /// <summary>
        /// Sanitiza mensagens retornadas por Save/Load que incluem rótulos técnicos entre parênteses.
        /// </summary>
        public static string FormatStatusMessage(string rawMessage)
        {
            if (string.IsNullOrWhiteSpace(rawMessage))
                return string.Empty;

            string s = rawMessage.Trim();
            s = ReplaceToken(s, "CenarioA_CrateraDaNave", "Khar-Dûn — Cratera da Nave");
            s = ReplaceToken(s, "CenarioB_CavernaDos4Pilares", "Khar-Dûn — Caverna dos 4 Pilares");
            s = ReplaceToken(s, "CenarioC_CidadeDoKoorEColosso", "Khar-Dûn — Cidade de Koor");
            s = ReplaceToken(s, "Socket_Checkpoint_CenarioB_Entry", "Entrada da Caverna");
            s = ReplaceToken(s, "Socket_Checkpoint_CidadeKoor", "Praça de Koor");
            s = ReplaceToken(s, "Socket_Checkpoint_SalaoAguas", "Salão das Águas");
            s = ReplaceToken(s, "Socket_Checkpoint_BossEntry", "Entrada do Colosso");
            s = ReplaceToken(s, "Socket_Checkpoint_Juncao", "Checkpoint da Junção");
            s = ReplaceToken(s, "Socket_Checkpoint_A", "Checkpoint da Cratera");
            s = ReplaceToken(s, "Socket_Checkpoint_B", "Checkpoint Sul");
            s = ReplaceToken(s, "Socket_Checkpoint_C", "Checkpoint Norte");
            s = ReplaceToken(s, "Socket_L2_ShipCheckpoint", "Nave-Mãe · Sala de Máquinas");
            return s;
        }

        /// <summary>
        /// Formata ISO-8601 (<c>2026-12-11T11:42:20Z</c>) para <c>dd/MM/yyyy · HH:mm</c>.
        /// </summary>
        public static string FormatTimestamp(string savedAtIso, bool convertToLocalTime = true)
        {
            if (string.IsNullOrWhiteSpace(savedAtIso))
                return "Registro recente";

            if (DateTimeOffset.TryParse(
                savedAtIso.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces,
                out DateTimeOffset dto))
            {
                DateTimeOffset display = convertToLocalTime ? dto.ToLocalTime() : dto;
                return display.ToString("dd/MM/yyyy  ·  HH:mm", CultureInfo.InvariantCulture);
            }

            return savedAtIso.Replace('T', ' ').TrimEnd('Z');
        }

        private static string HumanizeToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return string.Empty;

            switch (token)
            {
                case "CenarioA_CrateraDaNave": return "Khar-Dûn — Cratera da Nave";
                case "CenarioB_CavernaDos4Pilares": return "Khar-Dûn — Caverna dos 4 Pilares";
                case "CenarioC_CidadeDoKoorEColosso": return "Khar-Dûn — Cidade de Koor";
                case "Socket_Checkpoint_A": return "Checkpoint da Cratera";
                case "Socket_Checkpoint_B": return "Checkpoint Sul";
                case "Socket_Checkpoint_C": return "Checkpoint Norte";
                case "Socket_Checkpoint_Juncao": return "Checkpoint da Junção";
                case "Socket_Checkpoint_CenarioB_Entry": return "Entrada da Caverna";
                case "Socket_Checkpoint_CidadeKoor": return "Praça de Koor";
                case "Socket_Checkpoint_SalaoAguas": return "Salão das Águas";
                case "Socket_Checkpoint_BossEntry": return "Entrada do Colosso";
                case "Socket_L2_ShipCheckpoint": return "Nave-Mãe — Sala de Máquinas";
            }

            if (token.StartsWith("Socket_Checkpoint_", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = token.Substring("Socket_Checkpoint_".Length).Replace('_', ' ').Trim();
                return string.IsNullOrEmpty(suffix) ? "Checkpoint" : $"Checkpoint {SplitCamelCase(suffix)}";
            }

            if (token.StartsWith("Socket_", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = token.Substring("Socket_".Length).Replace('_', ' ').Trim();
                return SplitCamelCase(suffix);
            }

            if (token.IndexOf('_') >= 0)
                return SplitCamelCase(token.Replace('_', ' '));

            return token;
        }

        private static string SplitCamelCase(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var sb = new StringBuilder(input.Length + 8);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(input[i - 1]))
                    sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private static string ReplaceToken(string source, string token, string replacement)
        {
            if (string.IsNullOrEmpty(source) || source.IndexOf(token, StringComparison.Ordinal) < 0)
                return source;
            return source.Replace(token, replacement);
        }
    }
}
