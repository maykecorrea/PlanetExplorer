using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// DTO de registro de conquista estendido com os campos de timer real-time (UTC)
    /// de evolucao de colonia retornados por <c>Server/planet_conquest.mjs</c>.
    /// Isolado em arquivo proprio para evitar conflito com <c>PlanetConquestApiClient.cs</c>.
    /// </summary>
    [Serializable]
    public sealed class ConquestTimerRecordDto
    {
        public string planetId;
        public string planetName;
        public string rarity;
        public string biome;
        public bool isSecret;
        public bool isOrigin;
        public bool supportsRts = true;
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
        public bool upgrading;
        public int upgradingTargetLevel;
        public string upgradeStartedAtIso;
        public string upgradeCompletesAtIso;
        public float upgradeTotalSeconds;
        public float upgradeRemainingSeconds;
        public float upgradeProgress01;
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
        public string siegeLastResolvedAtIso;
        public string siege_last_resolved_at_iso;
        public int totalBattlesFought;
        public int totalCreepsKilled;
        public int totalGeneralsDefeated;
        public string updatedAt;

        public ConquestServerRecordSnapshot ToSnapshot()
        {
            return new ConquestServerRecordSnapshot
            {
                PlanetId = planetId ?? string.Empty,
                Stage = stage,
                OrbitCleared = orbitCleared,
                GroundBattleWon = groundBattleWon,
                GroundBattlesWonCount = groundBattlesWonCount,
                MothershipLanded = mothershipLanded,
                LandingTileX = landingTileX,
                LandingTileZ = landingTileZ,
                ConqueredOrder = conqueredOrder,
                ConqueredTimestampIso = conqueredTimestampIso ?? string.Empty,
                ColonyLevel = colonyLevel,
                PendingSovereigns = pendingSovereigns,
                PendingMetals = pendingMetals,
                PendingMinerals = pendingMinerals,
                PendingOrganic = pendingOrganic,
                AccumulatedSovereigns = accumulatedSovereigns,
                AccumulatedMetals = accumulatedMetals,
                AccumulatedMinerals = accumulatedMinerals,
                AccumulatedOrganic = accumulatedOrganic,
                SiegeActive = siegeActive,
                SiegeStrength = siegeStrength,
                SiegeStartedAtIso = siegeStartedAtIso ?? string.Empty,
                SiegeExpiresAtIso = siegeExpiresAtIso ?? string.Empty,
                SiegeLastResolvedAtIso = !string.IsNullOrEmpty(siegeLastResolvedAtIso)
                    ? siegeLastResolvedAtIso
                    : (siege_last_resolved_at_iso ?? string.Empty),
                TotalBattlesFought = totalBattlesFought,
                TotalCreepsKilled = totalCreepsKilled,
                TotalGeneralsDefeated = totalGeneralsDefeated,
                Upgrading = upgrading,
                UpgradingTargetLevel = upgradingTargetLevel,
                UpgradeStartedAtIso = upgradeStartedAtIso ?? string.Empty,
                UpgradeCompletesAtIso = upgradeCompletesAtIso ?? string.Empty,
                UpgradeTotalSeconds = upgradeTotalSeconds,
                UpgradeRemainingSeconds = upgradeRemainingSeconds
            };
        }
    }

    [Serializable]
    public sealed class ConquestTimerStateDto
    {
        public string firstBasePlanetId;
        public int totalConquered;
        public ConquestGalacticBonusesDto galacticBonuses = new ConquestGalacticBonusesDto();
        public List<ConquestTimerRecordDto> records = new List<ConquestTimerRecordDto>();
        public List<ConquestSiegeDto> activeSieges = new List<ConquestSiegeDto>();

        public ConquestServerStateSnapshot ToSnapshot()
        {
            var snap = new ConquestServerStateSnapshot
            {
                FirstBasePlanetId = firstBasePlanetId ?? string.Empty,
                TotalConquered = totalConquered
            };
            if (records != null)
            {
                for (int i = 0; i < records.Count; i++)
                {
                    var r = records[i];
                    if (r == null || string.IsNullOrWhiteSpace(r.planetId)) continue;
                    snap.Records.Add(r.ToSnapshot());
                }
            }
            if (activeSieges != null)
            {
                for (int i = 0; i < activeSieges.Count; i++)
                {
                    var s = activeSieges[i];
                    if (s == null || string.IsNullOrWhiteSpace(s.planetId)) continue;
                    snap.ActiveSieges.Add(new ConquestServerSiegeSnapshot
                    {
                        PlanetId = s.planetId,
                        PlanetName = s.planetName ?? string.Empty,
                        SiegeId = s.siegeId ?? string.Empty,
                        Active = s.active,
                        ColonyLevel = s.colonyLevel,
                        SiegeStrength = s.siegeStrength,
                        StartedAtIso = !string.IsNullOrWhiteSpace(s.startedAtIso) ? s.startedAtIso : (s.startedAt ?? string.Empty),
                        ExpiresAtIso = !string.IsNullOrWhiteSpace(s.expiresAtIso) ? s.expiresAtIso : (s.expiresAt ?? string.Empty),
                        SiegeLastResolvedAtIso = string.Empty
                    });
                }
            }
            return snap;
        }
    }

    [Serializable]
    public sealed class ConquestTimerStateResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public bool siegeExpired;
        public List<string> expiredSiegePlanetIds = new List<string>();
        public ConquestTimerStateDto state;
    }

    [Serializable]
    public sealed class ConquestTimerUpgradeColonyResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public int colonyLevel;
        public bool upgrading;
        public int upgradingTargetLevel;
        public float upgradeDurationSeconds;
        public string upgradeStartedAtIso;
        public string upgradeCompletesAtIso;
        public ConquestCostDto cost = new ConquestCostDto();
        public ConquestCostDto nextUpgradeCost;
        public bool hasNextUpgradeCost;
        public ConquestWalletDto newWallet;
        public ConquestTimerRecordDto record;
        public ConquestTimerStateDto state;

        public bool HasEffectiveNextUpgradeCost => hasNextUpgradeCost || (nextUpgradeCost != null && !nextUpgradeCost.IsZero);
    }

    [Serializable]
    public sealed class ConquestCancelColonyUpgradeRequest
    {
        public string accountId;
        public string planetId;
    }

    [Serializable]
    public sealed class ConquestCancelColonyUpgradeResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public int canceledTargetLevel;
        public ConquestCostDto refund = new ConquestCostDto();
        public ConquestWalletDto newWallet;
        public ConquestTimerRecordDto record;
        public ConquestTimerStateDto state;
    }

    /// <summary>
    /// Helper HTTP offline-first para rotas e payloads de timer real-time de evolucao de colonia
    /// (<c>GET /api/conquest/state</c>, <c>POST /api/conquest/upgrade-colony</c>,
    /// <c>POST /api/conquest/cancel-colony-upgrade</c>).
    /// Mantido separado de <see cref="PlanetConquestApiClient"/> para zero conflito de reserva.
    /// </summary>
    public sealed class PlanetConquestUpgradeTimerApi
    {
        public const int DefaultTimeoutSeconds = PlanetConquestApiClient.DefaultTimeoutSeconds;
        public const string StateRoute = "/api/conquest/state";
        public const string UpgradeColonyRoute = "/api/conquest/upgrade-colony";
        public const string CancelColonyUpgradeRoute = "/api/conquest/cancel-colony-upgrade";

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _http;

        public PlanetConquestUpgradeTimerApi()
            : this(BackendEndpointConfig.ResolveApiBaseUrl(), new UnityWebRequestVpsTransport())
        {
        }

        public PlanetConquestUpgradeTimerApi(string baseUrl, IVpsHttpTransport transport = null)
        {
            _baseUrl = NormalizeBaseUrl(baseUrl);
            _http = transport ?? new UnityWebRequestVpsTransport();
        }

        public string BaseUrl => _baseUrl;
        public IVpsHttpTransport Transport => _http;

        public static string BuildStateRoute(string accountId) =>
            $"{StateRoute}?accountId={Uri.EscapeDataString(string.IsNullOrWhiteSpace(accountId) ? string.Empty : accountId.Trim())}";

        public static string SerializeUpgradeColonyJson(ConquestUpgradeColonyBody body) =>
            PlanetConquestApiClient.SerializeUpgradeColonyJson(body);

        public static string SerializeCancelColonyUpgradeJson(ConquestCancelColonyUpgradeRequest body) =>
            JsonUtility.ToJson(new ConquestCancelColonyUpgradeRequest
            {
                accountId = body != null ? (body.accountId ?? string.Empty).Trim() : string.Empty,
                planetId = body != null ? (body.planetId ?? string.Empty).Trim() : string.Empty
            });

        public static ConquestPendingOpDto CreateCancelColonyUpgradePendingOp(
            string accountId,
            string planetId,
            string idempotencyKey = null,
            long? nowUtcMs = null)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string cleanPlanet = (planetId ?? string.Empty).Trim();
            string json = SerializeCancelColonyUpgradeJson(new ConquestCancelColonyUpgradeRequest
            {
                accountId = cleanAccount,
                planetId = cleanPlanet
            });
            long ts = nowUtcMs.HasValue && nowUtcMs.Value > 0
                ? nowUtcMs.Value
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? PlanetConquestApiClient.BuildIdempotencyKey(CancelColonyUpgradeRoute, cleanAccount, cleanPlanet, json)
                : idempotencyKey.Trim();
            return new ConquestPendingOpDto
            {
                idempotencyKey = key,
                method = "POST",
                route = CancelColonyUpgradeRoute,
                accountId = cleanAccount,
                planetId = cleanPlanet,
                jsonBody = json,
                attempts = 0,
                createdAtUtcMs = ts,
                nextAttemptAtUtcMs = ts
            };
        }

        public void GetStateWithTimers(
            string accountId,
            string token,
            bool blocking,
            Action<VpsResult<ConquestTimerStateResponseDto>> cb)
        {
            Send(Req("GET", BuildStateRoute(accountId), token), blocking, cb);
        }

        public void UpgradeColonyWithTimers(
            string token,
            string accountId,
            string planetId,
            ConquestWalletDto wallet,
            bool blocking,
            Action<VpsResult<ConquestTimerUpgradeColonyResponseDto>> cb)
        {
            var body = new ConquestUpgradeColonyBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                wallet = wallet
            };
            Send(Req("POST", UpgradeColonyRoute, token, SerializeUpgradeColonyJson(body)), blocking, cb);
        }

        public void CancelColonyUpgrade(
            string token,
            string accountId,
            string planetId,
            bool blocking,
            Action<VpsResult<ConquestCancelColonyUpgradeResponseDto>> cb)
        {
            var body = new ConquestCancelColonyUpgradeRequest
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim()
            };
            Send(Req("POST", CancelColonyUpgradeRoute, token, SerializeCancelColonyUpgradeJson(body)), blocking, cb);
        }

        public static string FormatTimerError(string code, string serverFallbackError = null, int httpStatus = 0)
        {
            string cleanCode = string.IsNullOrWhiteSpace(code) ? string.Empty : code.Trim().ToLowerInvariant();
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;

            if (cleanCode == "upgrade_in_progress")
            {
                return PickLang(
                    lang,
                    "A colony upgrade is already in progress on this planet.",
                    "Ja existe uma evolucao de colonia em andamento neste planeta.",
                    "Ja existe uma evolucao de colonia em curso neste planeta.",
                    "This planet already has a colony upgrade in progress.",
                    "Une amelioration de colonie est deja en cours sur cette planete.",
                    "Auf diesem Planeten laeuft bereits eine Kolonieverbesserung.",
                    "A colony upgrade is already in progress on this planet.");
            }
            if (cleanCode == "no_upgrade_in_progress")
            {
                return PickLang(
                    lang,
                    "There is no colony upgrade in progress to cancel.",
                    "Nao ha evolucao de colonia em andamento para cancelar.",
                    "Nao ha evolucao de colonia em curso para cancelar.",
                    "There is no colony upgrade in progress to cancel.",
                    "Aucune amelioration de colonie en cours a annuler.",
                    "Es laeuft keine Kolonieverbesserung zum Abbrechen.",
                    "There is no colony upgrade in progress to cancel.");
            }

            return PlanetConquestApiClient.FormatLocalizedError(cleanCode, serverFallbackError, httpStatus);
        }

        private static string PickLang(
            GameLanguage lang,
            string en,
            string br,
            string pt,
            string ch,
            string fr,
            string al,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.CH: return ch;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.AR: return ar;
                default: return en;
            }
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

        private static bool TryExtractError(object dto, out bool ok, out string code, out string error)
        {
            switch (dto)
            {
                case ConquestTimerStateResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestTimerUpgradeColonyResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestCancelColonyUpgradeResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                default: ok = false; code = null; error = null; return false;
            }
        }

        private static void SetErrorFields(object dto, string code, string error, bool forceOkFalse)
        {
            switch (dto)
            {
                case ConquestTimerStateResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestTimerUpgradeColonyResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestCancelColonyUpgradeResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
            }
        }

        private enum JsonFieldPresence
        {
            Missing,
            Null,
            NonNull
        }

        private static void ApplyNullGuards<T>(T dto, string rawJson) where T : class
        {
            if (dto == null || string.IsNullOrEmpty(rawJson)) return;

            if (dto is ConquestTimerStateResponseDto st)
            {
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    st.state = null;
            }
            else if (dto is ConquestTimerUpgradeColonyResponseDto uc)
            {
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    uc.state = null;
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    uc.record = null;
                if (InspectTopLevelJsonField(rawJson, "newWallet") != JsonFieldPresence.NonNull)
                    uc.newWallet = null;

                JsonFieldPresence nextCostField = InspectTopLevelJsonField(rawJson, "nextUpgradeCost");
                JsonFieldPresence hasNextCostField = InspectTopLevelJsonField(rawJson, "hasNextUpgradeCost");
                if (nextCostField == JsonFieldPresence.Null)
                {
                    uc.nextUpgradeCost = null;
                    uc.hasNextUpgradeCost = false;
                }
                else if (hasNextCostField == JsonFieldPresence.NonNull)
                {
                    if (!uc.hasNextUpgradeCost && (uc.nextUpgradeCost == null || uc.nextUpgradeCost.IsZero))
                        uc.nextUpgradeCost = null;
                }
                else if (uc.nextUpgradeCost != null && !uc.nextUpgradeCost.IsZero)
                {
                    uc.hasNextUpgradeCost = true;
                }
                else
                {
                    uc.hasNextUpgradeCost = false;
                    uc.nextUpgradeCost = null;
                }
            }
            else if (dto is ConquestCancelColonyUpgradeResponseDto cc)
            {
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    cc.state = null;
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    cc.record = null;
                if (InspectTopLevelJsonField(rawJson, "newWallet") != JsonFieldPresence.NonNull)
                    cc.newWallet = null;
                if (InspectTopLevelJsonField(rawJson, "refund") != JsonFieldPresence.NonNull)
                    cc.refund = new ConquestCostDto();
            }
        }

        private static JsonFieldPresence InspectTopLevelJsonField(string json, string fieldName)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(fieldName))
                return JsonFieldPresence.Missing;

            int len = json.Length;
            int depth = 0;
            bool inString = false;
            bool escaped = false;

            for (int i = 0; i < len; i++)
            {
                char c = json[i];
                if (inString)
                {
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    continue;
                }

                if (c == '"')
                {
                    if (depth == 1)
                    {
                        int keyStart = i + 1;
                        int keyEnd = keyStart;
                        bool keyEsc = false;
                        while (keyEnd < len)
                        {
                            char kc = json[keyEnd];
                            if (keyEsc) keyEsc = false;
                            else if (kc == '\\') keyEsc = true;
                            else if (kc == '"') break;
                            keyEnd++;
                        }

                        if (keyEnd < len)
                        {
                            int afterKey = keyEnd + 1;
                            while (afterKey < len && char.IsWhiteSpace(json[afterKey])) afterKey++;
                            if (afterKey < len && json[afterKey] == ':')
                            {
                                int keyLen = keyEnd - keyStart;
                                if (keyLen == fieldName.Length && string.CompareOrdinal(json, keyStart, fieldName, 0, keyLen) == 0)
                                {
                                    int valStart = afterKey + 1;
                                    while (valStart < len && char.IsWhiteSpace(json[valStart])) valStart++;
                                    if (valStart + 4 <= len
                                        && string.CompareOrdinal(json, valStart, "null", 0, 4) == 0
                                        && (valStart + 4 == len || json[valStart + 4] == ',' || json[valStart + 4] == '}' || char.IsWhiteSpace(json[valStart + 4])))
                                    {
                                        return JsonFieldPresence.Null;
                                    }
                                    return JsonFieldPresence.NonNull;
                                }
                                i = afterKey;
                                continue;
                            }
                            i = keyEnd;
                            continue;
                        }
                    }
                    inString = true;
                }
                else if (c == '{' || c == '[')
                {
                    depth++;
                }
                else if (c == '}' || c == ']')
                {
                    depth--;
                }
            }

            return JsonFieldPresence.Missing;
        }

        private static VpsResult<T> BuildErrorResult<T>(int status, string code, string error) where T : class, new()
        {
            string safeCode = string.IsNullOrWhiteSpace(code) ? "request_failed" : code.Trim();
            string safeError = FormatTimerError(safeCode, error, status);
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
                return BuildErrorResult<T>(0, "no_response", null);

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
                    Debug.LogWarning($"[ConquestTimerApi] JSON invalido em {req?.Method} {req?.Url} (HTTP {status}): {parseError}");
                }
            }

            if (parsedBody != null)
            {
                ApplyNullGuards(parsedBody, response.Body);
                if (TryExtractError(parsedBody, out bool ok, out string code, out string error) && (status >= 300 || !ok))
                {
                    string safeCode = !string.IsNullOrWhiteSpace(code)
                        ? code.Trim()
                        : (status >= 300 ? "http_error" : "request_failed");
                    string rawError = !string.IsNullOrWhiteSpace(error)
                        ? error.Trim()
                        : (!string.IsNullOrWhiteSpace(response.Error) ? response.Error.Trim() : null);
                    string safeError = FormatTimerError(safeCode, rawError, status);
                    SetErrorFields(parsedBody, safeCode, safeError, forceOkFalse: true);
                }
                return new VpsResult<T> { Status = status, Body = parsedBody };
            }

            if (status >= 200 && status < 300)
                return new VpsResult<T> { Status = status, Body = null };

            string errCode = parseError != null
                ? "invalid_json"
                : (!string.IsNullOrWhiteSpace(response.Error)
                    ? (status <= 0 ? "network_error" : "http_error")
                    : (status <= 0 ? "network_error" : "http_error"));
            string errMsg = parseError == null && !string.IsNullOrWhiteSpace(response.Error)
                ? response.Error.Trim()
                : null;
            return BuildErrorResult<T>(status, errCode, errMsg);
        }

        private void Send<T>(VpsHttpRequest req, bool blocking, Action<VpsResult<T>> cb) where T : class, new()
        {
            if (string.IsNullOrEmpty(_baseUrl) || _http == null || req == null || string.IsNullOrEmpty(req.Url))
            {
                cb?.Invoke(BuildErrorResult<T>(0, "invalid_request", null));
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
                    Debug.LogWarning("[ConquestTimerApi] Excecao HTTP (blocking): " + ex.Message);
                    parsed = BuildErrorResult<T>(0, "request_exception", null);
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
                Debug.LogWarning("[ConquestTimerApi] Excecao HTTP (async): " + ex.Message);
                cb?.Invoke(BuildErrorResult<T>(0, "request_exception", null));
            }
        }

        private static string NormalizeBaseUrl(string baseUrl)
        {
            string raw = string.IsNullOrWhiteSpace(baseUrl)
                ? BackendEndpointConfig.DefaultProductionApiUrl
                : baseUrl;
            return raw.Trim().TrimEnd('/');
        }
    }
}
