using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    // =========================================================================
    // DTOs JSON (compatíveis com JsonUtility do Unity e Server/space_missions.mjs)
    // =========================================================================

    [Serializable]
    public sealed class SpaceRewardsDto
    {
        public int sovereigns;
        public int pilotXp;
        public int crystalDust;
        public int metals;
        public int minerals;
        public int organic;
        public string blueprintId;
        public string[] unlockedShipCatalogIds;
    }

    [Serializable]
    public sealed class SpaceActRecordDto
    {
        public string actId;
        public int playerKills;
        public float objectiveIntegrity01;
        public float durationSeconds;
        public float bestDurationSeconds;
        public int completions;
        public string revealedPlanetId;
        public string completedAt;
    }

    [Serializable]
    public sealed class SpaceBountyDto
    {
        public string bountyId;
        public string type;
        public string kind;
        public string title;
        public string titlePt;
        public string titleEn;
        public string description;
        public string descriptionPt;
        public string descriptionEn;
        public string utcDay;
        public string sectorKey;
        public string sectorName;
        public string planetId;
        public int pilotLevel;
        public int levelTier;
        public int chapterOrder;
        public int difficulty;
        public int targetCount;
        public int recommendedPower;
        public int progress;
        public int timeLimitSeconds;
        public float elapsedSeconds;
        public int rewardSovereigns;
        public int rewardPilotXp;
        public int rewardCrystalDust;
        public string blueprintId;
        public string status;
        public bool rewardGranted;
        public bool accepted;
        public bool completed;
        public bool expired;
        public string acceptedAt;
        public string completedAt;
    }

    [Serializable]
    public sealed class SpaceStateResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public List<string> completedActIds = new List<string>();
        public List<SpaceActRecordDto> actRecords = new List<SpaceActRecordDto>();
        public List<SpaceBountyDto> activeBounties = new List<SpaceBountyDto>();
        public List<string> completedBountyIds = new List<string>();
    }

    [Serializable]
    public sealed class SpaceActCompleteBody
    {
        public string accountId;
        public string actId;
        public int playerKills;
        public int enemyShipsDestroyed;
        public float objectiveIntegrity01;
        public float durationSeconds;
    }

    [Serializable]
    public sealed class SpaceActCompleteResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public bool firstTime;
        public string actId;
        public string revealedPlanetId;
        public SpaceRewardsDto rewards = new SpaceRewardsDto();
    }

    [Serializable]
    public sealed class SpaceBountiesResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string seedDayKey;
        public int pilotLevel;
        public int chapterOrder;
        public List<SpaceBountyDto> bounties = new List<SpaceBountyDto>();
    }

    [Serializable]
    public sealed class SpaceBountyAcceptBody
    {
        public string accountId;
        public string bountyId;
        public int pilotLevel;
    }

    [Serializable]
    public sealed class SpaceBountyAcceptResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string bountyId;
        public bool accepted;
        public bool alreadyActive;
        public SpaceBountyDto bounty;
        public List<SpaceBountyDto> activeBounties = new List<SpaceBountyDto>();
    }

    [Serializable]
    public sealed class SpaceBountyCompleteBody
    {
        public string accountId;
        public string bountyId;
        public bool success;
        public float elapsedSeconds;
    }

    [Serializable]
    public sealed class SpaceBountyCompleteResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string bountyId;
        public bool success;
        public bool firstTime;
        public bool alreadyClaimed;
        public SpaceRewardsDto rewards = new SpaceRewardsDto();
    }

    /// <summary>
    /// Cliente HTTP offline-first para sincronização de Missões Espaciais (/api/space/*):
    /// Atos Cósmicos I-X e Contratos/Bounties espaciais diários por setor.
    /// Compartilha <see cref="IVpsHttpTransport"/> e <see cref="BackendEndpointConfig"/>
    /// com os demais clientes da VPS e nunca lança exceção quando o servidor está offline
    /// ou fora de PlayMode.
    /// </summary>
    public sealed class SpaceMissionsApiClient
    {
        public const int DefaultTimeoutSeconds = 12;

        public const string StateRoute = "/api/space/state";
        public const string ActCompleteRoute = "/api/space/act/complete";
        public const string BountiesRoute = "/api/space/bounties";
        public const string BountyAcceptRoute = "/api/space/bounties/accept";
        public const string BountyCompleteRoute = "/api/space/bounties/complete";

        private readonly string _baseUrl;
        private readonly bool _useDynamicBaseUrl;
        private readonly IVpsHttpTransport _http;

        public SpaceMissionsApiClient()
            : this(null, new UnityWebRequestVpsTransport(), useDynamicBaseUrl: true)
        {
        }

        public SpaceMissionsApiClient(string baseUrl, IVpsHttpTransport transport = null)
            : this(baseUrl, transport, useDynamicBaseUrl: string.IsNullOrWhiteSpace(baseUrl))
        {
        }

        private SpaceMissionsApiClient(string baseUrl, IVpsHttpTransport transport, bool useDynamicBaseUrl)
        {
            _useDynamicBaseUrl = useDynamicBaseUrl;
            _baseUrl = useDynamicBaseUrl ? string.Empty : NormalizeBaseUrl(baseUrl);
            _http = transport ?? new UnityWebRequestVpsTransport();
        }

        public string BaseUrl => ResolveActiveBaseUrl();
        public IVpsHttpTransport Transport => _http;

        private string ResolveActiveBaseUrl()
        {
            if (!_useDynamicBaseUrl && !string.IsNullOrEmpty(_baseUrl))
                return _baseUrl;
            var active = VpsAccountBackend.ActiveBackend;
            if (active != null && !string.IsNullOrWhiteSpace(active.ActiveApiBaseUrl))
                return NormalizeBaseUrl(active.ActiveApiBaseUrl);
            return NormalizeBaseUrl(BackendEndpointConfig.ResolveApiBaseUrl());
        }

        public static string BuildStateRoute(string accountId)
        {
            string clean = EscapeQueryValue(accountId);
            return $"{StateRoute}?accountId={clean}";
        }

        public static string BuildBountiesRoute(string accountId, int pilotLevel, int chapterOrder)
        {
            string cleanAccount = EscapeQueryValue(accountId);
            int safePilotLevel = Math.Max(1, pilotLevel);
            int safeChapterOrder = Math.Max(0, Math.Min(11, chapterOrder));
            return $"{BountiesRoute}?accountId={cleanAccount}&pilotLevel={safePilotLevel}&chapterOrder={safeChapterOrder}";
        }

        public static string SerializeActCompleteJson(SpaceActCompleteBody body) =>
            JsonUtility.ToJson(body ?? new SpaceActCompleteBody());

        public static string SerializeBountyAcceptJson(SpaceBountyAcceptBody body) =>
            JsonUtility.ToJson(body ?? new SpaceBountyAcceptBody());

        public static string SerializeBountyCompleteJson(SpaceBountyCompleteBody body) =>
            JsonUtility.ToJson(body ?? new SpaceBountyCompleteBody());

        public void GetState(string accountId, string token, bool blocking, Action<VpsResult<SpaceStateResponseDto>> cb) =>
            Send(Req("GET", BuildStateRoute(accountId), token), blocking, cb);

        public void CompleteAct(string token, SpaceActCompleteBody body, bool blocking, Action<VpsResult<SpaceActCompleteResponseDto>> cb)
        {
            var src = body ?? new SpaceActCompleteBody();
            int playerKills = Math.Max(0, src.playerKills);
            int enemyShipsDestroyed = Math.Max(0, src.enemyShipsDestroyed);
            if (playerKills <= 0 && enemyShipsDestroyed > 0)
                playerKills = enemyShipsDestroyed;
            if (enemyShipsDestroyed <= 0 && playerKills > 0)
                enemyShipsDestroyed = playerKills;
            var normalized = new SpaceActCompleteBody
            {
                accountId = (src.accountId ?? string.Empty).Trim(),
                actId = (src.actId ?? string.Empty).Trim(),
                playerKills = playerKills,
                enemyShipsDestroyed = enemyShipsDestroyed,
                objectiveIntegrity01 = src.objectiveIntegrity01 < 0f ? 0f : (src.objectiveIntegrity01 > 1f ? 1f : src.objectiveIntegrity01),
                durationSeconds = Math.Max(0f, src.durationSeconds)
            };
            Send(Req("POST", ActCompleteRoute, token, SerializeActCompleteJson(normalized)), blocking, cb);
        }

        public void CompleteAct(
            string token,
            string accountId,
            string actId,
            int playerKills,
            float objectiveIntegrity01,
            float durationSeconds,
            bool blocking,
            Action<VpsResult<SpaceActCompleteResponseDto>> cb)
        {
            float clampedIntegrity = objectiveIntegrity01 < 0f ? 0f : (objectiveIntegrity01 > 1f ? 1f : objectiveIntegrity01);
            int safeKills = Math.Max(0, playerKills);
            CompleteAct(token, new SpaceActCompleteBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                actId = (actId ?? string.Empty).Trim(),
                playerKills = safeKills,
                enemyShipsDestroyed = safeKills,
                objectiveIntegrity01 = clampedIntegrity,
                durationSeconds = Math.Max(0f, durationSeconds)
            }, blocking, cb);
        }

        public void GetBounties(
            string accountId,
            int pilotLevel,
            int chapterOrder,
            string token,
            bool blocking,
            Action<VpsResult<SpaceBountiesResponseDto>> cb)
        {
            Send(Req("GET", BuildBountiesRoute(accountId, pilotLevel, chapterOrder), token), blocking, cb);
        }

        public void AcceptBounty(
            string token,
            string accountId,
            string bountyId,
            bool blocking,
            Action<VpsResult<SpaceBountyAcceptResponseDto>> cb)
        {
            AcceptBounty(token, accountId, bountyId, pilotLevel: 0, blocking: blocking, cb: cb);
        }

        public void AcceptBounty(
            string token,
            string accountId,
            string bountyId,
            int pilotLevel,
            bool blocking,
            Action<VpsResult<SpaceBountyAcceptResponseDto>> cb)
        {
            var body = new SpaceBountyAcceptBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                bountyId = (bountyId ?? string.Empty).Trim(),
                pilotLevel = pilotLevel > 0 ? Math.Min(120, pilotLevel) : 0
            };
            Send(Req("POST", BountyAcceptRoute, token, SerializeBountyAcceptJson(body)), blocking, cb);
        }

        public void CompleteBounty(string token, SpaceBountyCompleteBody body, bool blocking, Action<VpsResult<SpaceBountyCompleteResponseDto>> cb) =>
            Send(Req("POST", BountyCompleteRoute, token, SerializeBountyCompleteJson(body)), blocking, cb);

        public void CompleteBounty(
            string token,
            string accountId,
            string bountyId,
            bool success,
            float elapsedSeconds,
            bool blocking,
            Action<VpsResult<SpaceBountyCompleteResponseDto>> cb)
        {
            CompleteBounty(token, new SpaceBountyCompleteBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                bountyId = (bountyId ?? string.Empty).Trim(),
                success = success,
                elapsedSeconds = Math.Max(0f, elapsedSeconds)
            }, blocking, cb);
        }

        private VpsHttpRequest Req(string method, string path, string token, string jsonBody = null)
        {
            string baseUrl = ResolveActiveBaseUrl();
            return new VpsHttpRequest
            {
                Method = method,
                Url = string.IsNullOrEmpty(baseUrl) ? string.Empty : baseUrl + path,
                BearerToken = string.IsNullOrWhiteSpace(token) ? null : token.Trim(),
                JsonBody = jsonBody
            };
        }

        private static VpsResult<T> Parse<T>(VpsHttpResponse response) where T : class
        {
            var result = new VpsResult<T> { Status = response != null ? response.Status : 0 };
            if (response != null && response.Status > 0 && !string.IsNullOrEmpty(response.Body))
            {
                try { result.Body = JsonUtility.FromJson<T>(response.Body); }
                catch { result.Body = null; }
            }
            return result;
        }

        private void Send<T>(VpsHttpRequest req, bool blocking, Action<VpsResult<T>> cb) where T : class
        {
            if (_http == null || req == null || string.IsNullOrEmpty(req.Url) || string.IsNullOrWhiteSpace(req.BearerToken))
            {
                cb?.Invoke(new VpsResult<T> { Status = 0, Body = null });
                return;
            }

            if (blocking)
            {
                VpsResult<T> parsed;
                try
                {
                    parsed = Parse<T>(_http.SendBlocking(req, DefaultTimeoutSeconds));
                }
                catch
                {
                    parsed = new VpsResult<T> { Status = 0, Body = null };
                }
                cb?.Invoke(parsed);
                return;
            }

            try
            {
                _http.SendAsync(req, DefaultTimeoutSeconds, r => cb?.Invoke(Parse<T>(r)));
            }
            catch
            {
                cb?.Invoke(new VpsResult<T> { Status = 0, Body = null });
            }
        }

        private static string NormalizeBaseUrl(string baseUrl)
        {
            string raw = string.IsNullOrWhiteSpace(baseUrl)
                ? BackendEndpointConfig.DefaultProductionApiUrl
                : baseUrl;
            return raw.Trim().TrimEnd('/');
        }

        private static string EscapeQueryValue(string value) =>
            Uri.EscapeDataString(string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim());
    }
}
