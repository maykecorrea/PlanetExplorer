using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Online;
using UnityEngine;
using UnityEngine.Networking;

namespace PlanetDiscover.Backend
{
    // =========================================================================
    // DTOs JSON (compatíveis com JsonUtility do Unity e Server/social_chat_clans.mjs)
    // =========================================================================
    [Serializable]
    public sealed class ChatMessageDto
    {
        public long id;
        public string channel;
        public string clanId;
        public string senderAccountId;
        public string senderName;
        public string senderClanTag;
        public string senderClanRole;
        public int senderLevel;
        public string message;
        public string tradeItemId;
        public string tradeItemName;
        public int tradePrice;
        public bool isSystem;
        public string createdAt;

        public OnlineChatMessage ToModel() => new OnlineChatMessage
        {
            Id = id,
            Channel = OnlineChatAndClanRules.ParseChannel(channel),
            ClanId = clanId ?? "",
            SenderAccountId = senderAccountId ?? "",
            SenderName = senderName ?? "",
            SenderClanTag = senderClanTag ?? "",
            SenderClanRole = OnlineChatAndClanRules.ParseRole(senderClanRole),
            SenderLevel = senderLevel > 0 ? senderLevel : 1,
            Message = message ?? "",
            TradeItemId = tradeItemId ?? "",
            TradeItemName = tradeItemName ?? "",
            TradePrice = tradePrice,
            IsSystem = isSystem,
            CreatedAtUtc = createdAt ?? ""
        };
    }

    [Serializable]
    public sealed class ChatMessagesResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string channel;
        public bool inClan;
        public string clanId;
        public string clanTag;
        public int onlineCount;
        public List<ChatMessageDto> messages = new List<ChatMessageDto>();
    }

    [Serializable]
    public sealed class ChatSendResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public int onlineCount;
        public ChatMessageDto message;
    }

    [Serializable]
    public sealed class ClanSummaryDto
    {
        public string clanId;
        public string name;
        public string tag;
        public string emblemId;
        public string accentHex;
        public string description;
        public string motd;
        public string recruitmentMode;
        public string factionId;
        public int level;
        public int xp;
        public int nextLevelXp;
        public int treasurySovereigns;
        public int warPoints;
        public int warWins;
        public int warLosses;
        public int territoriesHeld;
        public int maxMembers;
        public int memberCount;
        public int onlineCount;
        public string leaderAccountId;
        public string createdAt;

        public ClanSummary ToModel() => new ClanSummary
        {
            ClanId = clanId ?? "",
            Name = name ?? "",
            Tag = tag ?? "",
            EmblemId = string.IsNullOrEmpty(emblemId) ? OnlineChatAndClanRules.DefaultEmblemId : emblemId,
            AccentHex = string.IsNullOrEmpty(accentHex) ? "#38E8FF" : accentHex,
            Description = description ?? "",
            Motd = motd ?? "",
            RecruitmentMode = OnlineChatAndClanRules.ParseRecruitmentMode(recruitmentMode),
            FactionId = FactionConflictRules.NormalizeFactionId(factionId),
            Level = level > 0 ? level : 1,
            Xp = xp,
            NextLevelXp = nextLevelXp > 0 ? nextLevelXp : OnlineChatAndClanRules.XpRequiredForNextLevel(level > 0 ? level : 1),
            TreasurySovereigns = treasurySovereigns,
            WarPoints = warPoints,
            WarWins = warWins,
            WarLosses = warLosses,
            TerritoriesHeld = territoriesHeld,
            MaxMembers = maxMembers > 0 ? maxMembers : 30,
            MemberCount = memberCount,
            OnlineCount = onlineCount,
            LeaderAccountId = leaderAccountId ?? "",
            CreatedAtUtc = createdAt ?? ""
        };
    }

    [Serializable]
    public sealed class ClanMemberDto
    {
        public string accountId;
        public string username;
        public string heroName;
        public string role;
        public int heroLevel;
        public int powerScore;
        public int contributionXp;
        public int donatedSovereigns;
        public bool isOnline;
        public string locationLabel;
        public string joinedAt;

        public ClanMemberInfo ToModel() => new ClanMemberInfo
        {
            AccountId = accountId ?? "",
            Username = username ?? "",
            HeroName = heroName ?? "",
            Role = OnlineChatAndClanRules.ParseRole(role),
            HeroLevel = heroLevel > 0 ? heroLevel : 1,
            PowerScore = powerScore,
            ContributionXp = contributionXp,
            DonatedSovereigns = donatedSovereigns,
            IsOnline = isOnline,
            LocationLabel = locationLabel ?? "",
            JoinedAtUtc = joinedAt ?? ""
        };
    }

    [Serializable]
    public sealed class ClanJoinRequestDto
    {
        public long requestId;
        public string accountId;
        public string username;
        public string heroName;
        public int heroLevel;
        public string note;
        public string createdAt;

        public ClanJoinRequestInfo ToModel() => new ClanJoinRequestInfo
        {
            RequestId = requestId,
            AccountId = accountId ?? "",
            Username = username ?? "",
            HeroName = heroName ?? "",
            HeroLevel = heroLevel > 0 ? heroLevel : 1,
            Note = note ?? "",
            CreatedAtUtc = createdAt ?? ""
        };
    }

    [Serializable]
    public sealed class ClanInviteDto
    {
        public long inviteId;
        public string clanId;
        public string clanName;
        public string clanTag;
        public string emblemId;
        public int clanLevel;
        public string invitedByName;
        public string createdAt;

        public ClanInviteInfo ToModel() => new ClanInviteInfo
        {
            InviteId = inviteId,
            ClanId = clanId ?? "",
            ClanName = clanName ?? "",
            ClanTag = clanTag ?? "",
            EmblemId = string.IsNullOrEmpty(emblemId) ? OnlineChatAndClanRules.DefaultEmblemId : emblemId,
            ClanLevel = clanLevel > 0 ? clanLevel : 1,
            InvitedByName = invitedByName ?? "",
            CreatedAtUtc = createdAt ?? ""
        };
    }

    [Serializable]
    public sealed class ClanListResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int onlineCount;
        public List<ClanSummaryDto> clans = new List<ClanSummaryDto>();
    }

    [Serializable]
    public sealed class ClanDetailResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string status;
        public string message;
        public bool inClan;
        public string myRole;
        public bool disbanded;
        public bool accepted;
        public bool approved;
        public bool leveledUp;
        public int newLevel;
        public int donatedAmount;
        public int onlineCount;
        public ClanSummaryDto clan;
        public List<ClanMemberDto> members = new List<ClanMemberDto>();
        public List<ClanJoinRequestDto> pendingRequests = new List<ClanJoinRequestDto>();
        public List<ClanInviteDto> myPendingInvites = new List<ClanInviteDto>();

        public ClanDetailState ToModel()
        {
            var state = new ClanDetailState
            {
                InClan = inClan && clan != null && !string.IsNullOrEmpty(clan.clanId),
                MyRole = OnlineChatAndClanRules.ParseRole(myRole),
                Clan = clan != null && !string.IsNullOrEmpty(clan.clanId) ? clan.ToModel() : null,
                GlobalOnlineCount = onlineCount > 0 ? onlineCount : 1
            };
            if (members != null)
                for (int i = 0; i < members.Count; i++)
                    if (members[i] != null) state.Members.Add(members[i].ToModel());
            if (pendingRequests != null)
                for (int i = 0; i < pendingRequests.Count; i++)
                    if (pendingRequests[i] != null) state.PendingRequests.Add(pendingRequests[i].ToModel());
            if (myPendingInvites != null)
                for (int i = 0; i < myPendingInvites.Count; i++)
                    if (myPendingInvites[i] != null) state.MyPendingInvites.Add(myPendingInvites[i].ToModel());
            return state;
        }
    }

    [Serializable]
    public sealed class FactionSeasonDto
    {
        public string seasonId;
        public int seasonNumber;
        public string title;
        public string status;
        public string startsAt;
        public string endsAt;

        public FactionSeasonInfo ToModel() => new FactionSeasonInfo
        {
            SeasonId = seasonId ?? "",
            SeasonNumber = seasonNumber > 0 ? seasonNumber : 1,
            Title = title ?? "Temporada I — Guerra do Éter Partido",
            Status = status ?? "active",
            StartsAtUtc = startsAt ?? "",
            EndsAtUtc = endsAt ?? ""
        };
    }

    [Serializable]
    public sealed class FactionStandingDto
    {
        public string factionId;
        public string shortTag;
        public string name;
        public string nameEn;
        public string accentHex;
        public string motto;
        public string perkBadge;
        public string perkDescription;
        public int totalInfluence;
        public float dominancePercent;
        public int controlledSectors;
        public int memberCount;
        public int clanCount;

        public FactionStandingSummary ToModel() => new FactionStandingSummary
        {
            FactionId = factionId ?? "",
            ShortTag = shortTag ?? "",
            Name = name ?? "",
            NameEn = nameEn ?? "",
            AccentHex = string.IsNullOrEmpty(accentHex) ? "#4CC9F0" : accentHex,
            Motto = motto ?? "",
            PerkBadge = perkBadge ?? "",
            PerkDescription = perkDescription ?? "",
            TotalInfluence = totalInfluence,
            DominancePercent = dominancePercent,
            ControlledSectors = controlledSectors,
            MemberCount = memberCount,
            ClanCount = clanCount
        };
    }

    [Serializable]
    public sealed class PlayerFactionProfileDto
    {
        public bool hasPledged;
        public string factionId;
        public string factionName;
        public int seasonMerit;
        public int lifetimeMerit;
        public int contributionsCount;
        public int sectorsCaptured;
        public string rankId;
        public string rankLabel;
        public int nextRankMerit;
        public string clanFactionId;
        public bool hasClanSynergy;
        public int switchCooldownRemainingSec;

        public PlayerFactionProfile ToModel() => new PlayerFactionProfile
        {
            HasPledged = hasPledged,
            FactionId = factionId ?? "",
            FactionName = factionName ?? "",
            SeasonMerit = seasonMerit,
            LifetimeMerit = lifetimeMerit,
            ContributionsCount = contributionsCount,
            SectorsCaptured = sectorsCaptured,
            RankId = string.IsNullOrEmpty(rankId) ? "recruit" : rankId,
            RankLabel = string.IsNullOrEmpty(rankLabel) ? "Recruta" : rankLabel,
            NextRankMerit = nextRankMerit > 0 ? nextRankMerit : 300,
            ClanFactionId = clanFactionId ?? "",
            HasClanSynergy = hasClanSynergy,
            SwitchCooldownRemainingSec = switchCooldownRemainingSec
        };
    }

    [Serializable]
    public sealed class SectorFactionInfluenceDto
    {
        public string factionId;
        public string factionName;
        public string shortTag;
        public string accentHex;
        public int points;
        public float percent;

        public SectorFactionInfluenceEntry ToModel() => new SectorFactionInfluenceEntry
        {
            FactionId = factionId ?? "",
            FactionName = factionName ?? "",
            ShortTag = shortTag ?? "",
            AccentHex = string.IsNullOrEmpty(accentHex) ? "#4CC9F0" : accentHex,
            Points = points,
            Percent = percent
        };
    }

    [Serializable]
    public sealed class FactionSectorDto
    {
        public string sectorId;
        public string planetId;
        public string name;
        public string regionLabel;
        public int tier;
        public string bonusType;
        public string bonusLabel;
        public string controllingFactionId;
        public string controllingFactionName;
        public string controllingFactionHex;
        public string controllingClanId;
        public string controllingClanTag;
        public string controllingClanName;
        public int captureThreshold;
        public int totalInfluence;
        public bool isContested;
        public string lastCapturedAt;
        public List<SectorFactionInfluenceDto> influences = new List<SectorFactionInfluenceDto>();

        public FactionSectorState ToModel()
        {
            var m = new FactionSectorState
            {
                SectorId = sectorId ?? "",
                PlanetId = planetId ?? "",
                Name = name ?? "",
                RegionLabel = regionLabel ?? "",
                Tier = tier > 0 ? tier : 1,
                BonusType = bonusType ?? "",
                BonusLabel = bonusLabel ?? "",
                ControllingFactionId = string.IsNullOrEmpty(controllingFactionId) ? "neutral" : controllingFactionId,
                ControllingFactionName = controllingFactionName ?? "Zona Neutra",
                ControllingFactionHex = string.IsNullOrEmpty(controllingFactionHex) ? "#90A4AE" : controllingFactionHex,
                ControllingClanId = controllingClanId ?? "",
                ControllingClanTag = controllingClanTag ?? "",
                ControllingClanName = controllingClanName ?? "",
                CaptureThreshold = captureThreshold > 0 ? captureThreshold : 600,
                TotalInfluence = totalInfluence,
                IsContested = isContested,
                LastCapturedAtUtc = lastCapturedAt ?? ""
            };
            if (influences != null)
                for (int i = 0; i < influences.Count; i++)
                    if (influences[i] != null) m.Influences.Add(influences[i].ToModel());
            return m;
        }
    }

    [Serializable]
    public sealed class FactionContributionResultDto
    {
        public string sectorId;
        public string actionType;
        public int influenceDelta;
        public int meritAwarded;
        public int sovereignsSpent;
        public bool clanSynergyApplied;
        public bool sectorCaptured;
        public int warBonusScoreApplied;
    }

    [Serializable]
    public sealed class FactionOverviewResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string message;
        public int retryAfterSec;
        public FactionSeasonDto season;
        public List<FactionStandingDto> factions = new List<FactionStandingDto>();
        public List<FactionSectorDto> sectors = new List<FactionSectorDto>();
        public PlayerFactionProfileDto playerProfile;
        public List<ClanSummaryDto> topClans = new List<ClanSummaryDto>();
        public FactionContributionResultDto contribution;

        public FactionConflictOverview ToModel()
        {
            var ov = new FactionConflictOverview
            {
                Season = season != null ? season.ToModel() : new FactionSeasonInfo(),
                PlayerProfile = playerProfile != null ? playerProfile.ToModel() : new PlayerFactionProfile()
            };
            if (factions != null)
                for (int i = 0; i < factions.Count; i++)
                    if (factions[i] != null) ov.Factions.Add(factions[i].ToModel());
            if (sectors != null)
                for (int i = 0; i < sectors.Count; i++)
                    if (sectors[i] != null) ov.Sectors.Add(sectors[i].ToModel());
            if (topClans != null)
                for (int i = 0; i < topClans.Count; i++)
                    if (topClans[i] != null) ov.TopClans.Add(topClans[i].ToModel());
            return ov;
        }
    }

    [Serializable]
    public sealed class ClanWarDto
    {
        public long warId;
        public string seasonId;
        public string status;
        public string attackerClanId;
        public string attackerName;
        public string attackerTag;
        public string attackerEmblemId;
        public string attackerFactionId;
        public string attackerFactionName;
        public string defenderClanId;
        public string defenderName;
        public string defenderTag;
        public string defenderEmblemId;
        public string defenderFactionId;
        public string defenderFactionName;
        public int wagerSovereigns;
        public int targetScore;
        public int attackerScore;
        public int defenderScore;
        public string winnerClanId;
        public string startsAt;
        public string endsAt;
        public string finishedAt;
        public string createdAt;

        public ClanWarInfo ToModel() => new ClanWarInfo
        {
            WarId = warId,
            SeasonId = seasonId ?? "",
            Status = FactionConflictRules.ParseWarStatus(status),
            AttackerClanId = attackerClanId ?? "",
            AttackerName = attackerName ?? "",
            AttackerTag = attackerTag ?? "",
            AttackerEmblemId = string.IsNullOrEmpty(attackerEmblemId) ? OnlineChatAndClanRules.DefaultEmblemId : attackerEmblemId,
            AttackerFactionId = FactionConflictRules.NormalizeFactionId(attackerFactionId),
            AttackerFactionName = attackerFactionName ?? "",
            DefenderClanId = defenderClanId ?? "",
            DefenderName = defenderName ?? "",
            DefenderTag = defenderTag ?? "",
            DefenderEmblemId = string.IsNullOrEmpty(defenderEmblemId) ? OnlineChatAndClanRules.DefaultEmblemId : defenderEmblemId,
            DefenderFactionId = FactionConflictRules.NormalizeFactionId(defenderFactionId),
            DefenderFactionName = defenderFactionName ?? "",
            WagerSovereigns = wagerSovereigns,
            TargetScore = targetScore > 0 ? targetScore : 500,
            AttackerScore = attackerScore,
            DefenderScore = defenderScore,
            WinnerClanId = winnerClanId ?? "",
            StartsAtUtc = startsAt ?? "",
            EndsAtUtc = endsAt ?? "",
            FinishedAtUtc = finishedAt ?? "",
            CreatedAtUtc = createdAt ?? ""
        };
    }

    [Serializable]
    public sealed class ClanWarsResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string message;
        public string myClanId;
        public bool accepted;
        public bool warFinished;
        public int pointsAdded;
        public string winnerClanId;
        public ClanWarDto war;
        public List<ClanWarDto> wars = new List<ClanWarDto>();
    }

    [Serializable]
    public sealed class ClanActivityDto
    {
        public long id;
        public string eventType;
        public string actorName;
        public string summary;
        public string createdAt;

        public ClanActivityEntry ToModel() => new ClanActivityEntry
        {
            Id = id,
            EventType = eventType ?? "",
            ActorName = actorName ?? "",
            Summary = summary ?? "",
            CreatedAtUtc = createdAt ?? ""
        };
    }

    [Serializable]
    public sealed class ClanActivityResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public bool inClan;
        public string clanId;
        public List<ClanActivityDto> activities = new List<ClanActivityDto>();
    }

    [Serializable]
    public sealed class ClanFactionUpdateResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string message;
        public string clanId;
        public string factionId;
        public string factionName;
    }

    [Serializable] internal sealed class ChatSendBody { public string channel; public string message; public string heroName; public int heroLevel; public string locationLabel; public string tradeItemId; public string tradeItemName; public int tradePrice; }
    [Serializable] internal sealed class CreateClanBody { public string name; public string tag; public string emblemId; public string accentHex; public string description; public string motd; public string recruitmentMode; public string factionId; public string heroName; public int heroLevel; public int powerScore; }
    [Serializable] internal sealed class JoinClanBody { public string heroName; public int heroLevel; public int powerScore; public string note; }
    [Serializable] internal sealed class InvitePlayerBody { public string targetUsername; }
    [Serializable] internal sealed class RespondInviteBody { public bool accept; public string heroName; public int heroLevel; public int powerScore; }
    [Serializable] internal sealed class RespondRequestBody { public bool approve; }
    [Serializable] internal sealed class SetMemberRoleBody { public string role; }
    [Serializable] internal sealed class UpdateClanSettingsBody { public string description; public string motd; public string recruitmentMode; public string emblemId; public string accentHex; }
    [Serializable] internal sealed class DonateClanBody { public int amount; }
    [Serializable] internal sealed class PledgeFactionBody { public string factionId; public string heroName; }
    [Serializable] internal sealed class ContributeSectorBody { public string actionType; public int sovereignsAmount; public string heroName; public string factionId; }
    [Serializable] internal sealed class SetClanFactionBody { public string factionId; }
    [Serializable] internal sealed class DeclareClanWarBody { public string defenderClanId; public int wagerSovereigns; public int targetScore; public int durationHours; }
    [Serializable] internal sealed class RespondClanWarBody { public bool accept; }
    [Serializable] internal sealed class SubmitClanWarScoreBody { public string actionType; }

    /// <summary>
    /// Cliente HTTP assíncrono/testável para as rotas <c>/api/chat/*</c>, <c>/api/clans/*</c> e <c>/api/factions/*</c> da VPS do Planet Discover.
    /// Compartilha <see cref="IVpsHttpTransport"/> e <see cref="BackendEndpointConfig"/> com a autenticação de conta.
    /// </summary>
    public sealed class OnlineSocialApiClient
    {
        public const int DefaultTimeoutSeconds = 10;

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _http;

        public OnlineSocialApiClient(string baseUrl, IVpsHttpTransport transport)
        {
            _baseUrl = (baseUrl ?? BackendEndpointConfig.DefaultProductionApiUrl).Trim().TrimEnd('/');
            _http = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        public string BaseUrl => _baseUrl;

        private VpsHttpRequest Req(string method, string path, string token, object body = null) =>
            new VpsHttpRequest
            {
                Method = method,
                Url = _baseUrl + path,
                BearerToken = token,
                JsonBody = body != null ? JsonUtility.ToJson(body) : null
            };

        private static VpsResult<T> Parse<T>(VpsHttpResponse r) where T : class
        {
            var res = new VpsResult<T> { Status = r != null ? r.Status : 0 };
            if (r != null && r.Status > 0 && !string.IsNullOrEmpty(r.Body))
            {
                try { res.Body = JsonUtility.FromJson<T>(r.Body); }
                catch { res.Body = null; }
            }
            return res;
        }

        private void Send<T>(VpsHttpRequest req, bool blocking, Action<VpsResult<T>> cb) where T : class
        {
            if (blocking)
            {
                cb?.Invoke(Parse<T>(_http.SendBlocking(req, DefaultTimeoutSeconds)));
                return;
            }
            _http.SendAsync(req, DefaultTimeoutSeconds, r => cb?.Invoke(Parse<T>(r)));
        }

        // ---- CHAT ----
        public void GetMessages(string token, OnlineChatChannel channel, long sinceId, int limit, string heroName, string location, bool blocking, Action<VpsResult<ChatMessagesResponseDto>> cb)
        {
            string ch = OnlineChatAndClanRules.ChannelToApiKey(channel);
            string q = $"/api/chat/messages?channel={ch}&sinceId={sinceId}&limit={Math.Max(1, Math.Min(100, limit))}";
            if (!string.IsNullOrEmpty(heroName)) q += "&heroName=" + UnityWebRequest.EscapeURL(heroName);
            if (!string.IsNullOrEmpty(location)) q += "&location=" + UnityWebRequest.EscapeURL(location);
            Send(Req("GET", q, token), blocking, cb);
        }

        public void SendMessage(string token, OnlineChatChannel channel, string message, string heroName, int heroLevel, string location,
            string tradeItemId, string tradeItemName, int tradePrice, bool blocking, Action<VpsResult<ChatSendResponseDto>> cb)
        {
            Send(Req("POST", "/api/chat/send", token, new ChatSendBody
            {
                channel = OnlineChatAndClanRules.ChannelToApiKey(channel),
                message = message,
                heroName = heroName,
                heroLevel = heroLevel,
                locationLabel = location,
                tradeItemId = tradeItemId ?? "",
                tradeItemName = tradeItemName ?? "",
                tradePrice = tradePrice
            }), blocking, cb);
        }

        // ---- CLÃS ----
        public void ListClans(string token, string search, int limit, bool blocking, Action<VpsResult<ClanListResponseDto>> cb, string factionId = "")
        {
            string q = $"/api/clans?limit={Math.Max(1, Math.Min(60, limit))}";
            if (!string.IsNullOrWhiteSpace(search)) q += "&search=" + UnityWebRequest.EscapeURL(search.Trim());
            if (!string.IsNullOrWhiteSpace(factionId)) q += "&factionId=" + UnityWebRequest.EscapeURL(factionId.Trim());
            Send(Req("GET", q, token), blocking, cb);
        }

        public void GetMyClan(string token, string heroName, int heroLevel, int powerScore, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb)
        {
            string q = $"/api/clans/me?heroLevel={Math.Max(1, heroLevel)}&powerScore={Math.Max(1, powerScore)}";
            if (!string.IsNullOrEmpty(heroName)) q += "&heroName=" + UnityWebRequest.EscapeURL(heroName);
            Send(Req("GET", q, token), blocking, cb);
        }

        public void CreateClan(string token, string name, string tag, string emblemId, string accentHex, string description,
            ClanRecruitmentMode recruitmentMode, string heroName, int heroLevel, int powerScore, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb,
            string factionId = FactionConflictRules.DefaultFactionId)
        {
            Send(Req("POST", "/api/clans", token, new CreateClanBody
            {
                name = name,
                tag = tag,
                emblemId = emblemId,
                accentHex = accentHex,
                description = description,
                motd = "",
                recruitmentMode = OnlineChatAndClanRules.RecruitmentToApiKey(recruitmentMode),
                factionId = FactionConflictRules.NormalizeFactionId(factionId),
                heroName = heroName,
                heroLevel = heroLevel,
                powerScore = powerScore
            }), blocking, cb);
        }

        public void JoinClan(string token, string clanId, string heroName, int heroLevel, int powerScore, string note, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb)
        {
            Send(Req("POST", $"/api/clans/{UnityWebRequest.EscapeURL(clanId)}/join", token, new JoinClanBody
            {
                heroName = heroName,
                heroLevel = heroLevel,
                powerScore = powerScore,
                note = note ?? ""
            }), blocking, cb);
        }

        public void LeaveClan(string token, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("POST", "/api/clans/leave", token, new DonateClanBody()), blocking, cb);

        public void DisbandClan(string token, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("DELETE", "/api/clans/me", token), blocking, cb);

        public void InvitePlayer(string token, string targetUsername, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("POST", "/api/clans/invite", token, new InvitePlayerBody { targetUsername = targetUsername }), blocking, cb);

        public void RespondInvite(string token, long inviteId, bool accept, string heroName, int heroLevel, int powerScore, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("POST", $"/api/clans/invites/{inviteId}/respond", token, new RespondInviteBody
            {
                accept = accept,
                heroName = heroName,
                heroLevel = heroLevel,
                powerScore = powerScore
            }), blocking, cb);

        public void RespondJoinRequest(string token, long requestId, bool approve, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("POST", $"/api/clans/requests/{requestId}/respond", token, new RespondRequestBody { approve = approve }), blocking, cb);

        public void SetMemberRole(string token, string targetAccountId, ClanRole role, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("POST", $"/api/clans/members/{UnityWebRequest.EscapeURL(targetAccountId)}/role", token,
                new SetMemberRoleBody { role = OnlineChatAndClanRules.RoleToApiKey(role) }), blocking, cb);

        public void KickMember(string token, string targetAccountId, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("POST", $"/api/clans/members/{UnityWebRequest.EscapeURL(targetAccountId)}/kick", token, new DonateClanBody()), blocking, cb);

        public void UpdateSettings(string token, string description, string motd, ClanRecruitmentMode mode, string emblemId, string accentHex,
            bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("POST", "/api/clans/settings", token, new UpdateClanSettingsBody
            {
                description = description,
                motd = motd,
                recruitmentMode = OnlineChatAndClanRules.RecruitmentToApiKey(mode),
                emblemId = emblemId,
                accentHex = accentHex
            }), blocking, cb);

        public void DonateToTreasury(string token, int amount, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb) =>
            Send(Req("POST", "/api/clans/donate", token, new DonateClanBody { amount = amount }), blocking, cb);

        public void SetClanFaction(string token, string factionId, bool blocking, Action<VpsResult<ClanFactionUpdateResponseDto>> cb) =>
            Send(Req("POST", "/api/clans/faction", token, new SetClanFactionBody { factionId = FactionConflictRules.NormalizeFactionId(factionId) }), blocking, cb);

        public void GetClanLeaderboard(string token, string factionId, int limit, bool blocking, Action<VpsResult<ClanListResponseDto>> cb)
        {
            string q = $"/api/clans/leaderboard?limit={Math.Max(1, Math.Min(60, limit))}";
            if (!string.IsNullOrWhiteSpace(factionId)) q += "&factionId=" + UnityWebRequest.EscapeURL(factionId.Trim());
            Send(Req("GET", q, token), blocking, cb);
        }

        public void GetClanActivity(string token, int limit, bool blocking, Action<VpsResult<ClanActivityResponseDto>> cb) =>
            Send(Req("GET", $"/api/clans/activity?limit={Math.Max(1, Math.Min(80, limit))}", token), blocking, cb);

        // ---- CONFLITO DE FACÇÕES & GUERRAS DE CLÃ ----
        public void GetFactionOverview(string token, bool blocking, Action<VpsResult<FactionOverviewResponseDto>> cb) =>
            Send(Req("GET", "/api/factions/overview", token), blocking, cb);

        public void PledgeFaction(string token, string factionId, string heroName, bool blocking, Action<VpsResult<FactionOverviewResponseDto>> cb) =>
            Send(Req("POST", "/api/factions/pledge", token, new PledgeFactionBody
            {
                factionId = FactionConflictRules.NormalizeFactionId(factionId),
                heroName = heroName ?? ""
            }), blocking, cb);

        public void ContributeToSector(string token, string sectorId, FactionContributionActionType actionType, int sovereignsAmount,
            string heroName, string factionId, bool blocking, Action<VpsResult<FactionOverviewResponseDto>> cb) =>
            Send(Req("POST", $"/api/factions/sectors/{UnityWebRequest.EscapeURL(sectorId)}/contribute", token, new ContributeSectorBody
            {
                actionType = FactionConflictRules.ActionToApiKey(actionType),
                sovereignsAmount = sovereignsAmount,
                heroName = heroName ?? "",
                factionId = factionId ?? ""
            }), blocking, cb);

        public void GetClanWars(string token, string scope, int limit, bool blocking, Action<VpsResult<ClanWarsResponseDto>> cb)
        {
            string sc = string.IsNullOrWhiteSpace(scope) ? "mine" : scope.Trim();
            Send(Req("GET", $"/api/clans/wars?scope={UnityWebRequest.EscapeURL(sc)}&limit={Math.Max(1, Math.Min(50, limit))}", token), blocking, cb);
        }

        public void DeclareClanWar(string token, string defenderClanId, int wagerSovereigns, int targetScore, int durationHours,
            bool blocking, Action<VpsResult<ClanWarsResponseDto>> cb) =>
            Send(Req("POST", "/api/clans/wars/declare", token, new DeclareClanWarBody
            {
                defenderClanId = defenderClanId,
                wagerSovereigns = wagerSovereigns,
                targetScore = targetScore,
                durationHours = durationHours
            }), blocking, cb);

        public void RespondClanWar(string token, long warId, bool accept, bool blocking, Action<VpsResult<ClanWarsResponseDto>> cb) =>
            Send(Req("POST", $"/api/clans/wars/{warId}/respond", token, new RespondClanWarBody { accept = accept }), blocking, cb);

        public void SubmitClanWarScore(string token, long warId, FactionContributionActionType actionType, bool blocking, Action<VpsResult<ClanWarsResponseDto>> cb) =>
            Send(Req("POST", $"/api/clans/wars/{warId}/score", token, new SubmitClanWarScoreBody
            {
                actionType = FactionConflictRules.ActionToApiKey(actionType)
            }), blocking, cb);
    }
}

