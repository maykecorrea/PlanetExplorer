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
    public sealed class ConquestCollectedTributesDto
    {
        public int planetsCollected;
        public int sovereigns;
        public int metals;
        public int minerals;
        public int organic;
        public List<string> planetIds = new List<string>();
    }

    [Serializable]
    public sealed class ConquestGalacticBonusesDto
    {
        public int totalConquered;
        public int conqueredColonyCount;
        public int totalColonyLevels;
        public int conqueredCommon;
        public int conqueredRare;
        public int conqueredLegendary;
        public float passiveProductionBonusPct;
        public float passiveProductionMultiplier;
        public float warpFuelDiscountPct;
        public float warpFuelCostMultiplier;
        public int initialRtsSupplyBonus;
        public float xpBonusPercent;
        public float tributeBonusPercent;
        public float attackBonusPercent;
        public float miningBonusPercent;
        public float fleetPowerBonusPercent;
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
        public string rarity;
        public int dangerLevel;
        public int requiredMinLevel;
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
        public long productionLastCollectedMs;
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
        public int totalBattlesFought;
        public int totalCreepsKilled;
        public int totalGeneralsDefeated;
        public string updatedAt;
    }

    [Serializable]
    public sealed class ConquestSiegeDto
    {
        public string planetId;
        public string planetName;
        public string siegeId;
        public bool active;
        public int colonyLevel;
        public int siegeStrength;
        public int enemyPower;
        public string startedAtIso;
        public string expiresAtIso;
        public string startedAt;
        public string expiresAt;
        public int rewardSovereigns;
        public int rewardCrystalDust;
        public int rewardMetals;
        public int rewardMinerals;
        public int rewardOrganic;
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
        public bool siegeExpired;
        public List<string> expiredSiegePlanetIds = new List<string>();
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
        public int stage;
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestStartBattleBody
    {
        public string accountId;
        public string planetId;
        public int heroLevel = 1;
        public bool orbitCleared;
    }

    [Serializable]
    public sealed class ConquestStartBattleResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public string battleId;
        public long startedAtMs;
        public long expiresAtMs;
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
        public string battleId;
    }

    /// <summary>JsonUtility serializa battleId null como string vazia; este DTO omite battleId quando ausente.</summary>
    [Serializable]
    internal sealed class ConquestReportBattleNoBattleIdBody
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
        public bool alreadyConquered;
        public float durationSeconds;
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
        public int tileX;
        public int tileZ;
        public bool isFirstBase;
        public int conqueredOrder;
        public int colonyLevel;
        public ConquestRewardsDto reward;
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
        public ConquestRewardsDto nextUpgradeCost;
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
        public ConquestCollectedTributesDto collected = new ConquestCollectedTributesDto();
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestTriggerSiegeBody
    {
        public string accountId;
        public string planetId;
        public int strength = 1;
        public int durationSeconds = 1800;
    }

    [Serializable]
    public sealed class ConquestTriggerSiegeResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public bool siegeActive;
        public int siegeStrength;
        public string expiresAtIso;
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
        public bool alreadyResolved;
        public bool colonyRetained;
        public bool siegeExpired;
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
        public const string StartBattleRoute = "/api/conquest/start-battle";
        public const string ReportBattleRoute = "/api/conquest/report-battle";
        public const string FoundColonyRoute = "/api/conquest/found-colony";
        public const string UpgradeColonyRoute = "/api/conquest/upgrade-colony";
        public const string CollectTributesRoute = "/api/conquest/collect-tributes";
        public const string TriggerSiegeRoute = "/api/conquest/trigger-siege";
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

        public static string SerializeStartBattleJson(ConquestStartBattleBody body) =>
            JsonUtility.ToJson(body ?? new ConquestStartBattleBody());

        public static string SerializeReportBattleJson(ConquestReportBattleBody body)
        {
            if (body == null)
                return JsonUtility.ToJson(new ConquestReportBattleNoBattleIdBody());
            if (string.IsNullOrWhiteSpace(body.battleId))
            {
                return JsonUtility.ToJson(new ConquestReportBattleNoBattleIdBody
                {
                    accountId = body.accountId,
                    planetId = body.planetId,
                    won = body.won,
                    orbitCleared = body.orbitCleared,
                    heroLevel = body.heroLevel,
                    durationSeconds = body.durationSeconds,
                    troopsTrained = body.troopsTrained,
                    creepsKilled = body.creepsKilled,
                    relaysCaptured = body.relaysCaptured,
                    generalsDefeated = body.generalsDefeated
                });
            }
            return JsonUtility.ToJson(body);
        }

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

        public static string SerializeTriggerSiegeJson(ConquestTriggerSiegeBody body) =>
            JsonUtility.ToJson(body ?? new ConquestTriggerSiegeBody());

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

        public void StartBattle(string token, ConquestStartBattleBody body, bool blocking, Action<VpsResult<ConquestStartBattleResponseDto>> cb) =>
            Send(Req("POST", StartBattleRoute, token, SerializeStartBattleJson(body)), blocking, cb);

        public void StartBattle(
            string token,
            string accountId,
            string planetId,
            int heroLevel,
            bool blocking,
            Action<VpsResult<ConquestStartBattleResponseDto>> cb)
        {
            StartBattle(token, new ConquestStartBattleBody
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
            ReportBattle(
                token,
                accountId,
                planetId,
                won,
                durationSeconds,
                troopsTrained,
                creepsKilled,
                relaysCaptured,
                generalsDefeated,
                heroLevel: 1,
                orbitCleared: false,
                blocking: blocking,
                cb: cb);
        }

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
            int heroLevel,
            bool orbitCleared,
            bool blocking,
            Action<VpsResult<ConquestReportBattleResponseDto>> cb,
            string battleId = null)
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
                generalsDefeated = Math.Max(0, generalsDefeated),
                heroLevel = Math.Max(1, heroLevel),
                orbitCleared = orbitCleared,
                battleId = string.IsNullOrWhiteSpace(battleId) ? null : battleId.Trim()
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

        public void TriggerSiege(string token, ConquestTriggerSiegeBody body, bool blocking, Action<VpsResult<ConquestTriggerSiegeResponseDto>> cb) =>
            Send(Req("POST", TriggerSiegeRoute, token, SerializeTriggerSiegeJson(body)), blocking, cb);

        public void TriggerSiege(
            string token,
            string accountId,
            string planetId,
            int strength,
            int durationSeconds,
            bool blocking,
            Action<VpsResult<ConquestTriggerSiegeResponseDto>> cb)
        {
            var body = new ConquestTriggerSiegeBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                strength = Math.Max(1, Math.Min(5, strength)),
                durationSeconds = Math.Max(60, durationSeconds)
            };
            TriggerSiege(token, body, blocking, cb);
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

        private static string SafeEndpoint(VpsHttpRequest req)
        {
            string method = req != null && !string.IsNullOrWhiteSpace(req.Method) ? req.Method.Trim() : "HTTP";
            string url = req != null ? req.Url : null;
            if (string.IsNullOrWhiteSpace(url)) return $"{method} (url-vazia)";
            int qIdx = url.IndexOf('?');
            string clean = qIdx >= 0 ? url.Substring(0, qIdx) : url;
            return $"{method} {clean}";
        }

        private static bool TryExtractError(object dto, out bool ok, out string code, out string error)
        {
            switch (dto)
            {
                case ConquestStateResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestClearOrbitResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestStartBattleResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestReportBattleResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestFoundColonyResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestUpgradeColonyResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestCollectTributesResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestTriggerSiegeResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestResolveSiegeResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                default: ok = false; code = null; error = null; return false;
            }
        }

        private static void SetErrorFields(object dto, string code, string error, bool forceOkFalse)
        {
            switch (dto)
            {
                case ConquestStateResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestClearOrbitResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestStartBattleResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestReportBattleResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestFoundColonyResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestUpgradeColonyResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestCollectTributesResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestTriggerSiegeResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestResolveSiegeResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
            }
        }

        private static VpsResult<T> BuildErrorResult<T>(int status, string code, string error) where T : class, new()
        {
            string safeCode = string.IsNullOrWhiteSpace(code) ? "request_failed" : code.Trim();
            string safeError = string.IsNullOrWhiteSpace(error)
                ? (status <= 0 ? "Falha de comunicacao com o servidor de conquista." : $"Erro HTTP {status} no servidor de conquista.")
                : error.Trim();
            var result = new VpsResult<T> { Status = status };
            if (status < 200 || status >= 300)
            {
                var body = new T();
                SetErrorFields(body, safeCode, safeError, forceOkFalse: true);
                result.Body = body;
            }
            return result;
        }

        private static VpsResult<T> Parse<T>(VpsHttpResponse response, VpsHttpRequest req) where T : class, new()
        {
            if (response == null)
            {
                Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} retornou resposta nula.");
                return BuildErrorResult<T>(0, "no_response", "Sem resposta do servidor de conquista.");
            }

            int status = response.Status;
            T parsedBody = null;
            string parseError = null;
            if (status > 0 && !string.IsNullOrEmpty(response.Body))
            {
                try
                {
                    parsedBody = JsonUtility.FromJson<T>(response.Body);
                }
                catch (Exception ex)
                {
                    parsedBody = null;
                    parseError = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message;
                    Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} falhou ao desserializar JSON (HTTP {status}): {parseError}");
                }
            }

            if (parsedBody != null)
            {
                if (TryExtractError(parsedBody, out bool ok, out string code, out string error) && (status >= 300 || !ok))
                {
                    string safeCode = !string.IsNullOrWhiteSpace(code)
                        ? code.Trim()
                        : (status >= 300 ? "http_error" : "request_failed");
                    string safeError;
                    if (!string.IsNullOrWhiteSpace(error))
                        safeError = error.Trim();
                    else if (!string.IsNullOrWhiteSpace(response.Error))
                        safeError = response.Error.Trim();
                    else if (!string.IsNullOrWhiteSpace(code))
                        safeError = code.Trim();
                    else
                        safeError = status >= 300 ? $"Erro HTTP {status} no servidor de conquista." : "Falha na operacao de conquista.";
                    SetErrorFields(parsedBody, safeCode, safeError, forceOkFalse: true);
                }
                return new VpsResult<T> { Status = status, Body = parsedBody };
            }

            if (status >= 200 && status < 300)
            {
                string detail = parseError ?? "corpo vazio ou JSON invalido";
                Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} retornou HTTP {status} com payload invalido: {detail}");
                return new VpsResult<T> { Status = status, Body = null };
            }

            string errCode;
            string errMsg;
            if (parseError != null)
            {
                errCode = "invalid_json";
                errMsg = $"Resposta invalida do servidor (HTTP {status}): {parseError}";
            }
            else if (!string.IsNullOrWhiteSpace(response.Error))
            {
                errCode = status <= 0 ? "network_error" : "http_error";
                errMsg = response.Error.Trim();
            }
            else if (status <= 0)
            {
                errCode = "network_error";
                errMsg = "Sem resposta de rede do servidor de conquista.";
            }
            else
            {
                errCode = "http_error";
                errMsg = $"Erro HTTP {status} no servidor de conquista.";
            }

            return BuildErrorResult<T>(status, errCode, errMsg);
        }

        private void Send<T>(VpsHttpRequest req, bool blocking, Action<VpsResult<T>> cb) where T : class, new()
        {
            if (string.IsNullOrEmpty(_baseUrl) || _http == null || req == null || string.IsNullOrEmpty(req.Url))
            {
                const string invalidMsg = "Configuracao HTTP invalida para requisicao de conquista.";
                Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)}: {invalidMsg}");
                cb?.Invoke(BuildErrorResult<T>(0, "invalid_request", invalidMsg));
                return;
            }

            if (blocking)
            {
                VpsResult<T> parsed;
                try
                {
                    parsed = Parse<T>(_http.SendBlocking(req, DefaultTimeoutSeconds), req);
                }
                catch (Exception ex)
                {
                    string msg = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message;
                    Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} excecao (blocking): {msg}");
                    parsed = BuildErrorResult<T>(0, "request_exception", $"Falha ao enviar requisicao de conquista: {msg}");
                }
                cb?.Invoke(parsed);
                return;
            }

            try
            {
                _http.SendAsync(req, DefaultTimeoutSeconds, r => cb?.Invoke(Parse<T>(r, req)));
            }
            catch (Exception ex)
            {
                string msg = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message;
                Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} excecao (async): {msg}");
                cb?.Invoke(BuildErrorResult<T>(0, "request_exception", $"Falha ao agendar requisicao de conquista: {msg}"));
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
