using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.Online
{
    /// <summary>
    /// Canais oficiais do Chat Global Online do Planet Discover.
    /// </summary>
    public enum OnlineChatChannel
    {
        Chat = 0,
        Trade = 1,
        Clan = 2
    }

    /// <summary>
    /// Hierarquia oficial de patentes dentro de um Clã.
    /// </summary>
    public enum ClanRole
    {
        Member = 0,
        Veteran = 1,
        Officer = 2,
        Leader = 3
    }

    /// <summary>
    /// Política de recrutamento configurada pelo Líder / Oficiais do Clã.
    /// </summary>
    public enum ClanRecruitmentMode
    {
        Open = 0,
        Approval = 1,
        InviteOnly = 2
    }

    [Serializable]
    public sealed class OnlineChatMessage
    {
        public long Id;
        public OnlineChatChannel Channel;
        public string ClanId = "";
        public string SenderAccountId = "";
        public string SenderName = "";
        public string SenderClanTag = "";
        public ClanRole SenderClanRole = ClanRole.Member;
        public int SenderLevel = 1;
        public string Message = "";
        public string TradeItemId = "";
        public string TradeItemName = "";
        public int TradePrice;
        public bool IsSystem;
        public string CreatedAtUtc = "";
    }

    [Serializable]
    public sealed class ClanSummary
    {
        public string ClanId = "";
        public string Name = "";
        public string Tag = "";
        public string EmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        public string AccentHex = "#38E8FF";
        public string Description = "";
        public string Motd = "";
        public ClanRecruitmentMode RecruitmentMode = ClanRecruitmentMode.Open;
        public string FactionId = FactionConflictRules.DefaultFactionId;
        public int Level = 1;
        public int Xp;
        public int NextLevelXp = 1000;
        public int TreasurySovereigns;
        public int WarPoints;
        public int WarWins;
        public int WarLosses;
        public int TerritoriesHeld;
        public int MaxMembers = 30;
        public int MemberCount;
        public int OnlineCount;
        public string LeaderAccountId = "";
        public string CreatedAtUtc = "";
    }

    [Serializable]
    public sealed class ClanMemberInfo
    {
        public string AccountId = "";
        public string Username = "";
        public string HeroName = "";
        public ClanRole Role = ClanRole.Member;
        public int HeroLevel = 1;
        public int PowerScore = 100;
        public int ContributionXp;
        public int DonatedSovereigns;
        public bool IsOnline;
        public string LocationLabel = "";
        public string JoinedAtUtc = "";
    }

    [Serializable]
    public sealed class ClanJoinRequestInfo
    {
        public long RequestId;
        public string AccountId = "";
        public string Username = "";
        public string HeroName = "";
        public int HeroLevel = 1;
        public string Note = "";
        public string CreatedAtUtc = "";
    }

    [Serializable]
    public sealed class ClanInviteInfo
    {
        public long InviteId;
        public string ClanId = "";
        public string ClanName = "";
        public string ClanTag = "";
        public string EmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        public int ClanLevel = 1;
        public string InvitedByName = "";
        public string CreatedAtUtc = "";
    }

    [Serializable]
    public sealed class ClanDetailState
    {
        public bool InClan;
        public ClanRole MyRole = ClanRole.Member;
        public ClanSummary Clan;
        public List<ClanMemberInfo> Members = new List<ClanMemberInfo>();
        public List<ClanJoinRequestInfo> PendingRequests = new List<ClanJoinRequestInfo>();
        public List<ClanInviteInfo> MyPendingInvites = new List<ClanInviteInfo>();
        public int GlobalOnlineCount = 1;
    }

    public readonly struct ClanPerkDefinition
    {
        public readonly int RequiredLevel;
        public readonly string TitlePt;
        public readonly string TitleEn;
        public readonly string BonusBadge;
        public readonly string DescriptionPt;
        public readonly string DescriptionEn;

        public ClanPerkDefinition(int level, string titlePt, string titleEn, string badge, string descPt, string descEn)
        {
            RequiredLevel = level;
            TitlePt = titlePt;
            TitleEn = titleEn;
            BonusBadge = badge;
            DescriptionPt = descPt;
            DescriptionEn = descEn;
        }
    }

    public readonly struct ClanEmblemOption
    {
        public readonly string Id;
        public readonly string ResourcePath;
        public readonly string LabelPt;
        public readonly string LabelEn;

        public ClanEmblemOption(string id, string resourcePath, string labelPt, string labelEn)
        {
            Id = id;
            ResourcePath = resourcePath;
            LabelPt = labelPt;
            LabelEn = labelEn;
        }
    }

    /// <summary>
    /// Regras puras (sem UnityEngine) do Chat Global Online (Chat · Trade · Clan) e do Sistema de Clãs:
    /// validação de nome/TAG/mensagem, curva de XP/nível/vagas, permissões de patente, comandos barra (`/chat`, `/trade`, `/clan`)
    /// e catálogo de brasões e benefícios passivos do Clã.
    /// </summary>
    public static class OnlineChatAndClanRules
    {
        public const int MaxMessageLength = 280;
        public const int MinClanNameLength = 3;
        public const int MaxClanNameLength = 28;
        public const int MinClanTagLength = 2;
        public const int MaxClanTagLength = 5;
        public const int MaxDescriptionLength = 240;
        public const int MaxMotdLength = 180;
        public const int MaxClanLevel = 20;
        public const int ClanCreationCostSovereigns = 500;
        public const int MinDonationSovereigns = 10;
        public const int MaxDonationSovereigns = 1000000;
        public const string DefaultEmblemId = "crest_clan_solar_crown";

        public static readonly ClanEmblemOption[] EmblemCatalog =
        {
            new ClanEmblemOption("crest_clan_solar_crown", "Textures/UI/Clans/crest_clan_solar_crown", "Coroa Solar", "Solar Crown"),
            new ClanEmblemOption("crest_clan_void_wolf", "Textures/UI/Clans/crest_clan_void_wolf", "Lobo Astral", "Astral Wolf"),
            new ClanEmblemOption("crest_clan_nebula_phoenix", "Textures/UI/Clans/crest_clan_nebula_phoenix", "Fênix Nebulosa", "Nebula Phoenix"),
            new ClanEmblemOption("crest_clan_aether_shield", "Textures/UI/Clans/crest_clan_aether_shield", "Égide do Éter", "Aether Aegis"),
        };

        public static readonly string[] BannerAccentPalette =
        {
            "#38E8FF", // Ciano Cósmico
            "#FFD166", // Ouro de Anu
            "#B983FF", // Violeta Astral
            "#3BF29D", // Esmeralda Vael-Mora
            "#FF6B6B", // Carmesim Solar
            "#FF9E44", // Âmbar Forja
        };

        public static readonly ClanPerkDefinition[] ClanPerks =
        {
            new ClanPerkDefinition(1, "Estandarte & Canal do Clã", "Banner & Clan Channel", "NV. 1",
                "Desbloqueia a aba exclusiva de Chat do Clã, brasão cósmico e TAG [CLÃ] ao lado do nome.",
                "Unlocks the private Clan Chat tab, cosmic crest, and [CLAN] TAG beside your name."),
            new ClanPerkDefinition(2, "Sintonização de Combate", "Combat Attunement", "+4% EXP",
                "Todos os membros ganham +4% de EXP bônus ao derrotar monstros e chefes.",
                "All members gain +4% bonus EXP from monsters and bosses."),
            new ClanPerkDefinition(4, "Rota Comercial do Clã", "Clan Trade Route", "+5% SOB.",
                "Aumenta em +5% os Soberanos coletados em saques e contratos planetários.",
                "Increases Sovereigns earned from loot and planetary contracts by +5%."),
            new ClanPerkDefinition(6, "Forja Cooperativa", "Cooperative Forge", "-5% FORJA",
                "Reduz em 5% o custo de encantamento e refino no Anão Ferreiro.",
                "Reduces enchanting and refining cost at the Dwarf Blacksmith by 5%."),
            new ClanPerkDefinition(10, "Legião Cósmica Suprema", "Supreme Cosmic Legion", "+8% PODER",
                "Aura permanente de Clã que concede +8% de Poder Cósmico em expedições e raids.",
                "Permanent Clan aura granting +8% Cosmic Power in expeditions and raids."),
        };

        public static string GetEmblemResourcePath(string emblemId)
        {
            for (int i = 0; i < EmblemCatalog.Length; i++)
            {
                if (string.Equals(EmblemCatalog[i].Id, emblemId, StringComparison.OrdinalIgnoreCase))
                    return EmblemCatalog[i].ResourcePath;
            }
            return EmblemCatalog[0].ResourcePath;
        }

        public static string ChannelToApiKey(OnlineChatChannel channel)
        {
            switch (channel)
            {
                case OnlineChatChannel.Trade: return "trade";
                case OnlineChatChannel.Clan: return "clan";
                default: return "chat";
            }
        }

        public static OnlineChatChannel ParseChannel(string apiKey)
        {
            if (string.Equals(apiKey, "trade", StringComparison.OrdinalIgnoreCase)) return OnlineChatChannel.Trade;
            if (string.Equals(apiKey, "clan", StringComparison.OrdinalIgnoreCase)) return OnlineChatChannel.Clan;
            return OnlineChatChannel.Chat;
        }

        public static string RoleToApiKey(ClanRole role)
        {
            switch (role)
            {
                case ClanRole.Leader: return "leader";
                case ClanRole.Officer: return "officer";
                case ClanRole.Veteran: return "veteran";
                default: return "member";
            }
        }

        public static ClanRole ParseRole(string apiKey)
        {
            if (string.Equals(apiKey, "leader", StringComparison.OrdinalIgnoreCase)) return ClanRole.Leader;
            if (string.Equals(apiKey, "officer", StringComparison.OrdinalIgnoreCase)) return ClanRole.Officer;
            if (string.Equals(apiKey, "veteran", StringComparison.OrdinalIgnoreCase)) return ClanRole.Veteran;
            return ClanRole.Member;
        }

        public static string RecruitmentToApiKey(ClanRecruitmentMode mode)
        {
            switch (mode)
            {
                case ClanRecruitmentMode.Approval: return "approval";
                case ClanRecruitmentMode.InviteOnly: return "invite_only";
                default: return "open";
            }
        }

        public static ClanRecruitmentMode ParseRecruitmentMode(string apiKey)
        {
            if (string.Equals(apiKey, "approval", StringComparison.OrdinalIgnoreCase)) return ClanRecruitmentMode.Approval;
            if (string.Equals(apiKey, "invite_only", StringComparison.OrdinalIgnoreCase)) return ClanRecruitmentMode.InviteOnly;
            return ClanRecruitmentMode.Open;
        }

        public static string GetChannelLabel(OnlineChatChannel channel, bool pt)
        {
            switch (channel)
            {
                case OnlineChatChannel.Trade: return "TRADE";
                case OnlineChatChannel.Clan: return "CLAN";
                default: return "CHAT";
            }
        }

        public static string GetRoleLabel(ClanRole role, bool pt)
        {
            switch (role)
            {
                case ClanRole.Leader: return pt ? "Líder" : "Leader";
                case ClanRole.Officer: return pt ? "Oficial" : "Officer";
                case ClanRole.Veteran: return pt ? "Veterano" : "Veteran";
                default: return pt ? "Membro" : "Member";
            }
        }

        public static string GetRecruitmentLabel(ClanRecruitmentMode mode, bool pt)
        {
            switch (mode)
            {
                case ClanRecruitmentMode.Approval: return pt ? "Sob Aprovação" : "Approval";
                case ClanRecruitmentMode.InviteOnly: return pt ? "Somente Convite" : "Invite Only";
                default: return pt ? "Aberto" : "Open";
            }
        }

        public static int MaxMembersForLevel(int level)
        {
            int lv = Math.Max(1, Math.Min(MaxClanLevel, level));
            return Math.Min(60, 30 + (lv - 1) * 2);
        }

        public static int XpRequiredForNextLevel(int level)
        {
            int lv = Math.Max(1, Math.Min(MaxClanLevel, level));
            return 1000 * lv * lv;
        }

        public static int ComputeClanLevelFromXp(int totalXp)
        {
            int xp = Math.Max(0, totalXp);
            int lv = 1;
            while (lv < MaxClanLevel)
            {
                int need = XpRequiredForNextLevel(lv);
                if (xp < need) break;
                xp -= need;
                lv++;
            }
            return lv;
        }

        public static float ComputeLevelProgress01(int level, int totalXp)
        {
            if (level >= MaxClanLevel) return 1f;
            int remaining = Math.Max(0, totalXp);
            for (int lv = 1; lv < level; lv++)
                remaining -= XpRequiredForNextLevel(lv);
            int need = Math.Max(1, XpRequiredForNextLevel(level));
            float p = remaining / (float)need;
            if (p < 0f) return 0f;
            if (p > 1f) return 1f;
            return p;
        }

        public static bool CanInvite(ClanRole role) => role == ClanRole.Leader || role == ClanRole.Officer;
        public static bool CanApproveRequests(ClanRole role) => role == ClanRole.Leader || role == ClanRole.Officer;
        public static bool CanEditSettings(ClanRole role) => role == ClanRole.Leader || role == ClanRole.Officer;
        public static bool CanManageRoles(ClanRole role) => role == ClanRole.Leader;
        public static bool CanDisband(ClanRole role) => role == ClanRole.Leader;
        public static bool CanKick(ClanRole actor, ClanRole target) =>
            (actor == ClanRole.Leader || actor == ClanRole.Officer) && (int)actor > (int)target;

        public static string SanitizeText(string raw, int maxLen)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder(Math.Min(raw.Length, maxLen));
            bool lastSpace = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '\r' || c == '\n' || c == '\t') c = ' ';
                if (char.IsControl(c)) continue;
                if (c == ' ')
                {
                    if (sb.Length == 0 || lastSpace) continue;
                    lastSpace = true;
                }
                else
                {
                    lastSpace = false;
                }
                sb.Append(c);
                if (sb.Length >= maxLen) break;
            }
            return sb.ToString().Trim();
        }

        public static string ValidateClanName(string name, bool pt = true)
        {
            string clean = SanitizeText(name, MaxClanNameLength + 4);
            if (clean.Length < MinClanNameLength || clean.Length > MaxClanNameLength)
                return pt
                    ? $"Nome do Clã deve ter entre {MinClanNameLength} e {MaxClanNameLength} caracteres."
                    : $"Clan name must be between {MinClanNameLength} and {MaxClanNameLength} characters.";
            for (int i = 0; i < clean.Length; i++)
            {
                char c = clean[i];
                if (!(char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '\'' || c == '.'))
                    return pt ? "Nome do Clã contém caracteres inválidos." : "Clan name contains invalid characters.";
            }
            return null;
        }

        public static string ValidateClanTag(string tag, bool pt = true)
        {
            string clean = SanitizeText(tag, MaxClanTagLength + 2).ToUpperInvariant();
            if (clean.Length < MinClanTagLength || clean.Length > MaxClanTagLength)
                return pt
                    ? $"TAG do Clã deve ter entre {MinClanTagLength} e {MaxClanTagLength} letras/números."
                    : $"Clan TAG must be {MinClanTagLength}-{MaxClanTagLength} letters/digits.";
            for (int i = 0; i < clean.Length; i++)
            {
                char c = clean[i];
                bool ok = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
                if (!ok)
                    return pt ? "TAG deve usar apenas letras (A-Z) e números (0-9)." : "TAG may only contain A-Z and 0-9.";
            }
            return null;
        }

        /// <summary>
        /// Interpreta prefixos rápidos de canal (`/chat`, `/trade`, `/t`, `/clan`, `/c`, `/g`) no campo de mensagem.
        /// Retorna true se um comando de troca de canal foi detectado e extrai o texto restante.
        /// </summary>
        public static bool TryParseChannelSlashCommand(string rawInput, out OnlineChatChannel targetChannel, out string remainder)
        {
            targetChannel = OnlineChatChannel.Chat;
            remainder = rawInput ?? "";
            if (string.IsNullOrWhiteSpace(rawInput)) return false;

            string trimmed = rawInput.TrimStart();
            if (!trimmed.StartsWith("/", StringComparison.Ordinal)) return false;

            int sp = trimmed.IndexOf(' ');
            string cmd = (sp > 0 ? trimmed.Substring(0, sp) : trimmed).ToLowerInvariant();
            string rest = sp > 0 ? trimmed.Substring(sp + 1).Trim() : "";

            switch (cmd)
            {
                case "/chat":
                case "/global":
                case "/all":
                    targetChannel = OnlineChatChannel.Chat;
                    remainder = rest;
                    return true;
                case "/trade":
                case "/t":
                case "/comercio":
                    targetChannel = OnlineChatChannel.Trade;
                    remainder = rest;
                    return true;
                case "/clan":
                case "/cla":
                case "/c":
                case "/g":
                    targetChannel = OnlineChatChannel.Clan;
                    remainder = rest;
                    return true;
                default:
                    return false;
            }
        }

        public static string FormatTimestampHm(string isoUtc)
        {
            if (!string.IsNullOrEmpty(isoUtc) && DateTime.TryParse(isoUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime dt))
                return dt.ToLocalTime().ToString("HH:mm");
            return DateTime.Now.ToString("HH:mm");
        }
    }
}
