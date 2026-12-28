using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    // =========================================================================
    // DTOs JSON (compatíveis com JsonUtility do Unity e Server/planet_conquest.mjs)
    // =========================================================================

    [Serializable]
    public sealed class ConquestRewardsDto
    {
        public int sovereigns;
        public int metals;
        public int minerals;
        public int organic;
        public int crystalDust;
    }

    [Serializable]
    public sealed class ConquestGalacticBonusesDto
    {
        public int conqueredColonyCount;
        public float passiveProductionBonusPct;
        public float passiveProductionMultiplier;
        public float warpFuelDiscountPct;
        public float warpFuelCostMultiplier;
        public int initialRtsSupplyBonus;
        public float atkPercent;
        public float defPercent;
        public float magPercent;
        public float hpPercent;
        public float xpPercent;
        public float goldPercent;
        public float dustPercent;
        public float miningPercent;
        public string summary;
    }

    [Serializable]
    public sealed class ConquestRecordDto
    {
        public string planetId;
        public string planetName;
        public int stage;
        public bool orbitCleared;
        public bool groundBattleWon;
        public int groundBattlesWonCount;
        public bool mothershipLanded;
        public int landingTileX;
        public int landingTileZ;
        public int conqueredOrder;
        public string conqueredTimestampIso;
        public int colonyLevel;
        public string lastCollectedAt;
        public long lastCollectedAtMs;
        public int pendingSovereigns;
        public int pendingMetals;
        public int pendingMinerals;
        public int pendingOrganic;
        public int pendingCycles;
        public int accumulatedSovereigns;
        public int accumulatedMetals;
        public int accumulatedMinerals;
        public int accumulatedOrganic;
        public bool siegeActive;
        public int siegeStrength;
        public string siegeStartedAtIso;
        public string siegeExpiresAtIso;
    }

    [Serializable]
    public sealed class ConquestSiegeDto
    {
        public string planetId;
        public string siegeId;
        public bool active;
        public int enemyPower;
        public string startedAt;
        public string expiresAt;
        public int rewardSovereigns;
        public int rewardCrystalDust;
    }

    [Serializable]
    public sealed class ConquestStateDto
    {
        public string firstBasePlanetId;
        public int totalConquered;
        public ConquestGalacticBonusesDto galacticBonuses = new ConquestGalacticBonusesDto();
        public List<ConquestRecordDto> records = new List<ConquestRecordDto>();
        public List<ConquestSiegeDto> activeSieges = new List<ConquestSiegeDto>();
    }

    [Serializable]
    public sealed class ConquestStateResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public ConquestStateDto state = new ConquestStateDto();
    }

    [Serializable]
    public sealed class ConquestClearOrbitBody
    {
        public string accountId;
        public string planetId;
        public int heroLevel = 1;
    }

    [Serializable]
    public sealed class ConquestClearOrbitResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public bool orbitCleared;
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestReportBattleBody
    {
        public string accountId;
        public string planetId;
        public bool won;
        public bool orbitCleared;
        public int heroLevel = 1;
        public float durationSeconds;
        public int troopsTrained;
        public int creepsKilled;
        public int relaysCaptured;
        public int generalsDefeated;
    }

    [Serializable]
    public sealed class ConquestReportBattleResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public bool won;
        public bool groundBattleWon;
        public ConquestRewardsDto rewards = new ConquestRewardsDto();
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestFoundColonyBody
    {
        public string accountId;
        public string planetId;
        public int tileX;
        public int tileZ;
    }

    [Serializable]
    public sealed class ConquestFoundColonyResponseDto
    {
        public bool ok;
        public bool alreadyConquered;
        public string code;
        public string error;
        public string planetId;
        public bool isFirstBase;
        public int conqueredOrder;
        public int colonyLevel;
        public ConquestRewardsDto rewards = new ConquestRewardsDto();
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestWalletDto
    {
        public int sovereigns;
        public int metals;
        public int minerals;
        public int organic;
    }

    [Serializable]
    public sealed class ConquestUpgradeColonyBody
    {
        public string accountId;
        public string planetId;
        public ConquestWalletDto wallet;
    }

    /// <summary>JsonUtility serializa wallet null como objeto zerado; este DTO omite wallet quando ausente.</summary>
    [Serializable]
    internal sealed class ConquestUpgradeColonyNoWalletBody
    {
        public string accountId;
        public string planetId;
    }

    [Serializable]
    public sealed class ConquestUpgradeColonyResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public int colonyLevel;
        public ConquestRewardsDto cost = new ConquestRewardsDto();
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestCollectTributesBody
    {
        public string accountId;
        public string planetId;
    }

    /// <summary>JsonUtility serializa null como string vazia; este DTO omite planetId quando se coleta todos os planetas.</summary>
    [Serializable]
    internal sealed class ConquestCollectAllTributesBody
    {
        public string accountId;
    }

    [Serializable]
    public sealed class ConquestCollectTributesResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int planetsCollected;
        public ConquestRewardsDto collected = new ConquestRewardsDto();
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestResolveSiegeBody
    {
        public string accountId;
        public string planetId;
        public bool won;
    }

    [Serializable]
    public sealed class ConquestResolveSiegeResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public bool won;
        public bool siegeCleared;
        public ConquestRewardsDto rewards = new ConquestRewardsDto();
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    /// <summary>
    /// Cliente HTTP offline-first para sincronização de Conquista Planetária (/api/conquest/*)
    /// com o servidor Node.js/SQLite. Compartilha <see cref="IVpsHttpTransport"/> e
    /// <see cref="BackendEndpointConfig"/> com os demais clientes da VPS e nunca lança exceção
    /// quando o servidor está offline ou fora de PlayMode.
    /// </summary>
    public sealed class PlanetConquestApiClient
    {
        public const int DefaultTimeoutSeconds = 12;

        public const string StateRoute = "/api/conquest/state";
        public const string ClearOrbitRoute = "/api/conquest/clear-orbit";
        public const string ReportBattleRoute = "/api/conquest/report-battle";
        public const string FoundColonyRoute = "/api/conquest/found-colony";
        public const string UpgradeColonyRoute = "/api/conquest/upgrade-colony";
        public const string CollectTributesRoute = "/api/conquest/collect-tributes";
        public const string ResolveSiegeRoute = "/api/conquest/resolve-siege";

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _http;

        public PlanetConquestApiClient()
            : this(BackendEndpointConfig.ResolveApiBaseUrl(), new UnityWebRequestVpsTransport())
        {
        }

        public PlanetConquestApiClient(string baseUrl, IVpsHttpTransport transport = null)
        {
            _baseUrl = NormalizeBaseUrl(baseUrl);
            _http = transport ?? new UnityWebRequestVpsTransport();
        }

        public string BaseUrl => _baseUrl;
        public IVpsHttpTransport Transport => _http;

        public static string BuildStateRoute(string accountId)
        {
            string clean = EscapeQueryValue(accountId);
            return $"{StateRoute}?accountId={clean}";
        }

        public static string SerializeReportBattleJson(ConquestReportBattleBody body) =>
            JsonUtility.ToJson(body ?? new ConquestReportBattleBody());

        public static string SerializeFoundColonyJson(ConquestFoundColonyBody body) =>
            JsonUtility.ToJson(body ?? new ConquestFoundColonyBody());

        public static string SerializeUpgradeColonyJson(ConquestUpgradeColonyBody body)
        {
            if (body == null || body.wallet == null)
            {
                return JsonUtility.ToJson(new ConquestUpgradeColonyNoWalletBody
                {
                    accountId = body != null ? body.accountId : null,
                    planetId = body != null ? body.planetId : null
                });
            }
            return JsonUtility.ToJson(body);
        }

        public static string SerializeCollectTributesJson(string accountId, string planetId = null)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(planetId))
                return JsonUtility.ToJson(new ConquestCollectAllTributesBody { accountId = cleanAccount });
            return JsonUtility.ToJson(new ConquestCollectTributesBody
            {
                accountId = cleanAccount,
                planetId = planetId.Trim()
            });
        }

        public static string SerializeResolveSiegeJson(ConquestResolveSiegeBody body) =>
            JsonUtility.ToJson(body ?? new ConquestResolveSiegeBody());

        public void GetState(string accountId, string token, bool blocking, Action<VpsResult<ConquestStateResponseDto>> cb) =>
            Send(Req("GET", BuildStateRoute(accountId), token), blocking, cb);

        public static string SerializeClearOrbitJson(ConquestClearOrbitBody body) =>
            JsonUtility.ToJson(body ?? new ConquestClearOrbitBody());

        public void ClearOrbit(string token, ConquestClearOrbitBody body, bool blocking, Action<VpsResult<ConquestClearOrbitResponseDto>> cb) =>
            Send(Req("POST", ClearOrbitRoute, token, SerializeClearOrbitJson(body)), blocking, cb);

        public void ClearOrbit(string token, string accountId, string planetId, int heroLevel, bool blocking, Action<VpsResult<ConquestClearOrbitResponseDto>> cb)
        {
            ClearOrbit(token, new ConquestClearOrbitBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                heroLevel = Math.Max(1, heroLevel)
            }, blocking, cb);
        }

        public void ReportBattle(string token, ConquestReportBattleBody body, bool blocking, Action<VpsResult<ConquestReportBattleResponseDto>> cb) =>
            Send(Req("POST", ReportBattleRoute, token, SerializeReportBattleJson(body)), blocking, cb);

        public void ReportBattle(
            string token,
            string accountId,
            string planetId,
            bool won,
            float durationSeconds,
            int troopsTrained,
            int creepsKilled,
            int relaysCaptured,
            int generalsDefeated,
            bool blocking,
            Action<VpsResult<ConquestReportBattleResponseDto>> cb)
        {
            ReportBattle(token, new ConquestReportBattleBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                won = won,
                durationSeconds = Math.Max(0f, durationSeconds),
                troopsTrained = Math.Max(0, troopsTrained),
                creepsKilled = Math.Max(0, creepsKilled),
                relaysCaptured = Math.Max(0, relaysCaptured),
                generalsDefeated = Math.Max(0, generalsDefeated)
            }, blocking, cb);
        }

        public void FoundColony(string token, ConquestFoundColonyBody body, bool blocking, Action<VpsResult<ConquestFoundColonyResponseDto>> cb) =>
            Send(Req("POST", FoundColonyRoute, token, SerializeFoundColonyJson(body)), blocking, cb);

        public void FoundColony(
            string token,
            string accountId,
            string planetId,
            int tileX,
            int tileZ,
            bool blocking,
            Action<VpsResult<ConquestFoundColonyResponseDto>> cb)
        {
            FoundColony(token, new ConquestFoundColonyBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                tileX = tileX,
                tileZ = tileZ
            }, blocking, cb);
        }

        public void UpgradeColony(
            string token,
            string accountId,
            string planetId,
            bool blocking,
            Action<VpsResult<ConquestUpgradeColonyResponseDto>> cb)
            => UpgradeColony(token, accountId, planetId, null, blocking, cb);

        public void UpgradeColony(
            string token,
            string accountId,
            string planetId,
            ConquestWalletDto wallet,
            bool blocking,
            Action<VpsResult<ConquestUpgradeColonyResponseDto>> cb)
        {
            var body = new ConquestUpgradeColonyBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                wallet = wallet
            };
            Send(Req("POST", UpgradeColonyRoute, token, SerializeUpgradeColonyJson(body)), blocking, cb);
        }

        public void CollectTributes(
            string token,
            string accountId,
            string planetId,
            bool blocking,
            Action<VpsResult<ConquestCollectTributesResponseDto>> cb)
        {
            Send(Req("POST", CollectTributesRoute, token, SerializeCollectTributesJson(accountId, planetId)), blocking, cb);
        }

        public void ResolveSiege(
            string token,
            string accountId,
            string planetId,
            bool won,
            bool blocking,
            Action<VpsResult<ConquestResolveSiegeResponseDto>> cb)
        {
            var body = new ConquestResolveSiegeBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                won = won
            };
            Send(Req("POST", ResolveSiegeRoute, token, SerializeResolveSiegeJson(body)), blocking, cb);
        }

        private VpsHttpRequest Req(string method, string path, string token, string jsonBody = null)
        {
            return new VpsHttpRequest
            {
                Method = method,
                Url = _baseUrl + path,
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
            if (string.IsNullOrEmpty(_baseUrl) || _http == null || req == null || string.IsNullOrEmpty(req.Url))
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
