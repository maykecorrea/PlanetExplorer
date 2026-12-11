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
        public int level;
        public int xp;
        public int nextLevelXp;
        public int treasurySovereigns;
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
            Level = level > 0 ? level : 1,
            Xp = xp,
            NextLevelXp = nextLevelXp > 0 ? nextLevelXp : OnlineChatAndClanRules.XpRequiredForNextLevel(level > 0 ? level : 1),
            TreasurySovereigns = treasurySovereigns,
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

    [Serializable] internal sealed class ChatSendBody { public string channel; public string message; public string heroName; public int heroLevel; public string locationLabel; public string tradeItemId; public string tradeItemName; public int tradePrice; }
    [Serializable] internal sealed class CreateClanBody { public string name; public string tag; public string emblemId; public string accentHex; public string description; public string motd; public string recruitmentMode; public string heroName; public int heroLevel; public int powerScore; }
    [Serializable] internal sealed class JoinClanBody { public string heroName; public int heroLevel; public int powerScore; public string note; }
    [Serializable] internal sealed class InvitePlayerBody { public string targetUsername; }
    [Serializable] internal sealed class RespondInviteBody { public bool accept; public string heroName; public int heroLevel; public int powerScore; }
    [Serializable] internal sealed class RespondRequestBody { public bool approve; }
    [Serializable] internal sealed class SetMemberRoleBody { public string role; }
    [Serializable] internal sealed class UpdateClanSettingsBody { public string description; public string motd; public string recruitmentMode; public string emblemId; public string accentHex; }
    [Serializable] internal sealed class DonateClanBody { public int amount; }

    /// <summary>
    /// Cliente HTTP assíncrono/testável para as rotas /api/chat/* e /api/clans/* da VPS do Planet Discover.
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
        public void ListClans(string token, string search, int limit, bool blocking, Action<VpsResult<ClanListResponseDto>> cb)
        {
            string q = $"/api/clans?limit={Math.Max(1, Math.Min(60, limit))}";
            if (!string.IsNullOrWhiteSpace(search)) q += "&search=" + UnityWebRequest.EscapeURL(search.Trim());
            Send(Req("GET", q, token), blocking, cb);
        }

        public void GetMyClan(string token, string heroName, int heroLevel, int powerScore, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb)
        {
            string q = $"/api/clans/me?heroLevel={Math.Max(1, heroLevel)}&powerScore={Math.Max(1, powerScore)}";
            if (!string.IsNullOrEmpty(heroName)) q += "&heroName=" + UnityWebRequest.EscapeURL(heroName);
            Send(Req("GET", q, token), blocking, cb);
        }

        public void CreateClan(string token, string name, string tag, string emblemId, string accentHex, string description,
            ClanRecruitmentMode recruitmentMode, string heroName, int heroLevel, int powerScore, bool blocking, Action<VpsResult<ClanDetailResponseDto>> cb)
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
    }
}
