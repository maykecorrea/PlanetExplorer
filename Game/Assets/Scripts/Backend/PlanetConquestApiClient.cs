using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.SquadBattle;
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

        public bool IsZero => sovereigns == 0 && metals == 0 && minerals == 0 && organic == 0 && crystalDust == 0;
    }

    /// <summary>Custo de evolução de colônia retornado pelo servidor (sem campo crystalDust).</summary>
    [Serializable]
    public sealed class ConquestCostDto
    {
        public int sovereigns;
        public int metals;
        public int minerals;
        public int organic;

        public bool IsZero => sovereigns == 0 && metals == 0 && minerals == 0 && organic == 0;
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
        public string siege_last_resolved_at_iso;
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
        public int requiredMinLevel;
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
        public int requiredMinLevel;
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
        public bool repeatVictory;
        public bool defeatRewardSuppressed;
        public float minDurationSeconds;
        public float durationSeconds;
        public string battleId;
        public int requiredMinLevel;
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
        public bool allowRelocate;
    }

    [Serializable]
    public sealed class ConquestFoundColonyResponseDto
    {
        public bool ok;
        public bool alreadyConquered;
        public bool relocated;
        public bool hasReward;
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

        public bool HasEffectiveReward => hasReward || (reward != null && !reward.IsZero);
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
        public ConquestCostDto cost = new ConquestCostDto();
        public ConquestCostDto nextUpgradeCost;
        public bool hasNextUpgradeCost;
        public ConquestRecordDto record;
        public ConquestStateDto state;

        public bool HasEffectiveNextUpgradeCost => hasNextUpgradeCost || (nextUpgradeCost != null && !nextUpgradeCost.IsZero);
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
        public string startedAtIso;
        public string expiresAtIso;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestResolveSiegeBody
    {
        public string accountId;
        public string planetId;
        public bool won;
        public string battleId;
    }

    /// <summary>JsonUtility serializa battleId null como string vazia; este DTO omite battleId quando ausente.</summary>
    [Serializable]
    internal sealed class ConquestResolveSiegeNoBattleIdBody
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
        public float minDurationSeconds;
        public ConquestRewardsDto rewards = new ConquestRewardsDto();
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestGenericResponseDto
    {
        public bool ok;
        public string code;
        public string error;
    }

    /// <summary>Operação de conquista persistida na fila offline de retry.</summary>
    [Serializable]
    public sealed class ConquestPendingOpDto
    {
        public string idempotencyKey;
        public string method = "POST";
        public string route;
        public string accountId;
        public string planetId;
        public string jsonBody;
        public int attempts;
        public long createdAtUtcMs;
        public long nextAttemptAtUtcMs;
        public int lastStatus;
        public string lastErrorCode;
        public string lastError;
    }

    [Serializable]
    public sealed class ConquestPendingOpQueueDto
    {
        public int version = 1;
        public List<ConquestPendingOpDto> ops = new List<ConquestPendingOpDto>();
    }

    public sealed class ConquestPendingFlushResult
    {
        public int SentOk;
        public int Requeued;
        public int Dropped;
        public int DeferredAuth;
        public int DeferredDependency;
        public int Remaining;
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
        public const int MaxPendingQueueSize = 64;
        public const int MaxPendingRetryAttempts = 6;
        public const int BaseRetryBackoffSeconds = 5;
        public const int MaxRetryBackoffSeconds = 300;
        public const string PendingQueuePlayerPrefsPrefix = "PD_ConquestPendingOps_";

        public const string StateRoute = "/api/conquest/state";
        public const string ClearOrbitRoute = "/api/conquest/clear-orbit";
        public const string StartBattleRoute = "/api/conquest/start-battle";
        public const string StartSiegeBattleRoute = "/api/conquest/start-siege-battle";
        public const string ReportBattleRoute = "/api/conquest/report-battle";
        public const string FoundColonyRoute = "/api/conquest/found-colony";
        public const string UpgradeColonyRoute = "/api/conquest/upgrade-colony";
        public const string CollectTributesRoute = "/api/conquest/collect-tributes";
        public const string TriggerSiegeRoute = "/api/conquest/trigger-siege";
        public const string ResolveSiegeRoute = "/api/conquest/resolve-siege";

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _http;
        private readonly List<ConquestPendingOpDto> _pendingOps = new List<ConquestPendingOpDto>();
        private readonly object _pendingLock = new object();
        private bool _isFlushing;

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

        public int PendingOpCount
        {
            get
            {
                lock (_pendingLock)
                    return _pendingOps.Count;
            }
        }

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

        public static string SerializeResolveSiegeJson(ConquestResolveSiegeBody body)
        {
            if (body == null)
                return JsonUtility.ToJson(new ConquestResolveSiegeNoBattleIdBody());
            if (string.IsNullOrWhiteSpace(body.battleId))
            {
                return JsonUtility.ToJson(new ConquestResolveSiegeNoBattleIdBody
                {
                    accountId = body.accountId,
                    planetId = body.planetId,
                    won = body.won
                });
            }
            return JsonUtility.ToJson(body);
        }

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

        public void StartSiegeBattle(string token, ConquestStartBattleBody body, bool blocking, Action<VpsResult<ConquestStartBattleResponseDto>> cb) =>
            Send(Req("POST", StartSiegeBattleRoute, token, SerializeStartBattleJson(body)), blocking, cb);

        public void StartSiegeBattle(
            string token,
            string accountId,
            string planetId,
            int heroLevel,
            bool blocking,
            Action<VpsResult<ConquestStartBattleResponseDto>> cb)
        {
            StartSiegeBattle(token, new ConquestStartBattleBody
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
            => FoundColony(token, accountId, planetId, tileX, tileZ, allowRelocate: false, blocking: blocking, cb: cb);

        public void FoundColony(
            string token,
            string accountId,
            string planetId,
            int tileX,
            int tileZ,
            bool allowRelocate,
            bool blocking,
            Action<VpsResult<ConquestFoundColonyResponseDto>> cb)
        {
            FoundColony(token, new ConquestFoundColonyBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                tileX = tileX,
                tileZ = tileZ,
                allowRelocate = allowRelocate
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
            => ResolveSiege(token, accountId, planetId, won, battleId: null, blocking: blocking, cb: cb);

        public void ResolveSiege(
            string token,
            string accountId,
            string planetId,
            bool won,
            string battleId,
            bool blocking,
            Action<VpsResult<ConquestResolveSiegeResponseDto>> cb)
        {
            var body = new ConquestResolveSiegeBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                won = won,
                battleId = string.IsNullOrWhiteSpace(battleId) ? null : battleId.Trim()
            };
            Send(Req("POST", ResolveSiegeRoute, token, SerializeResolveSiegeJson(body)), blocking, cb);
        }

        // =========================================================================
        // Fila offline persistente de retry (idempotência + backoff exponencial)
        // =========================================================================

        public static bool IsTransientHttpStatus(int status) =>
            status <= 0 || status == 408 || status == 429 || status >= 500;

        public static long ComputeRetryBackoffMs(int attempts)
        {
            int clamped = Math.Max(1, Math.Min(10, attempts));
            long seconds = BaseRetryBackoffSeconds * (1L << (clamped - 1));
            return Math.Min(MaxRetryBackoffSeconds, seconds) * 1000L;
        }

        public static string BuildPendingQueuePrefsKey(string accountId)
        {
            string normalized = (accountId ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
                normalized = "default";
            return PendingQueuePlayerPrefsPrefix + ComputeFnv1a64Hex(normalized);
        }

        public static string BuildIdempotencyKey(string route, string accountId, string planetId, string jsonBody)
        {
            string cleanRoute = (route ?? string.Empty).Trim().ToLowerInvariant();
            string cleanAccount = (accountId ?? string.Empty).Trim().ToLowerInvariant();
            string cleanPlanet = (planetId ?? string.Empty).Trim().ToLowerInvariant();
            string payloadHash = ComputeFnv1a64Hex(jsonBody ?? string.Empty);
            return $"op_{EscapeKeyPart(cleanRoute)}_{EscapeKeyPart(cleanAccount)}_{EscapeKeyPart(cleanPlanet)}_{payloadHash}";
        }

        public static ConquestPendingOpDto CreateClearOrbitPendingOp(string accountId, string planetId, int heroLevel, string idempotencyKey = null, long? nowUtcMs = null)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string cleanPlanet = (planetId ?? string.Empty).Trim();
            string json = SerializeClearOrbitJson(new ConquestClearOrbitBody
            {
                accountId = cleanAccount,
                planetId = cleanPlanet,
                heroLevel = Math.Max(1, heroLevel)
            });
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? $"clear_orbit:{cleanAccount.ToLowerInvariant()}:{cleanPlanet.ToLowerInvariant()}"
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", ClearOrbitRoute, cleanAccount, cleanPlanet, json, key, nowUtcMs);
        }

        public static ConquestPendingOpDto CreateReportBattlePendingOp(ConquestReportBattleBody body, string idempotencyKey = null, long? nowUtcMs = null)
        {
            var safe = body ?? new ConquestReportBattleBody();
            string cleanAccount = (safe.accountId ?? string.Empty).Trim();
            string cleanPlanet = (safe.planetId ?? string.Empty).Trim();
            string json = SerializeReportBattleJson(new ConquestReportBattleBody
            {
                accountId = cleanAccount,
                planetId = cleanPlanet,
                won = safe.won,
                orbitCleared = safe.orbitCleared,
                heroLevel = Math.Max(1, safe.heroLevel),
                durationSeconds = Math.Max(0f, safe.durationSeconds),
                troopsTrained = Math.Max(0, safe.troopsTrained),
                creepsKilled = Math.Max(0, safe.creepsKilled),
                relaysCaptured = Math.Max(0, safe.relaysCaptured),
                generalsDefeated = Math.Max(0, safe.generalsDefeated),
                battleId = string.IsNullOrWhiteSpace(safe.battleId) ? null : safe.battleId.Trim()
            });
            string key;
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
                key = idempotencyKey.Trim();
            else if (!string.IsNullOrWhiteSpace(safe.battleId))
                key = $"report_battle:{cleanAccount.ToLowerInvariant()}:{cleanPlanet.ToLowerInvariant()}:{safe.battleId.Trim()}";
            else
                key = BuildIdempotencyKey(ReportBattleRoute, cleanAccount, cleanPlanet, json);
            return BuildPendingOp("POST", ReportBattleRoute, cleanAccount, cleanPlanet, json, key, nowUtcMs);
        }

        public static ConquestPendingOpDto CreateFoundColonyPendingOp(ConquestFoundColonyBody body, string idempotencyKey = null, long? nowUtcMs = null)
        {
            var safe = body ?? new ConquestFoundColonyBody();
            string cleanAccount = (safe.accountId ?? string.Empty).Trim();
            string cleanPlanet = (safe.planetId ?? string.Empty).Trim();
            string json = SerializeFoundColonyJson(new ConquestFoundColonyBody
            {
                accountId = cleanAccount,
                planetId = cleanPlanet,
                tileX = safe.tileX,
                tileZ = safe.tileZ,
                allowRelocate = safe.allowRelocate
            });
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? $"found_colony:{cleanAccount.ToLowerInvariant()}:{cleanPlanet.ToLowerInvariant()}:{safe.tileX}:{safe.tileZ}:{(safe.allowRelocate ? 1 : 0)}"
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", FoundColonyRoute, cleanAccount, cleanPlanet, json, key, nowUtcMs);
        }

        public static ConquestPendingOpDto CreateUpgradeColonyPendingOp(ConquestUpgradeColonyBody body, string idempotencyKey = null, long? nowUtcMs = null)
        {
            var safe = body ?? new ConquestUpgradeColonyBody();
            string cleanAccount = (safe.accountId ?? string.Empty).Trim();
            string cleanPlanet = (safe.planetId ?? string.Empty).Trim();
            string json = SerializeUpgradeColonyJson(new ConquestUpgradeColonyBody
            {
                accountId = cleanAccount,
                planetId = cleanPlanet,
                wallet = safe.wallet
            });
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? BuildIdempotencyKey(UpgradeColonyRoute, cleanAccount, cleanPlanet, json)
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", UpgradeColonyRoute, cleanAccount, cleanPlanet, json, key, nowUtcMs);
        }

        public static ConquestPendingOpDto CreateCollectTributesPendingOp(string accountId, string planetId = null, string idempotencyKey = null, long? nowUtcMs = null)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string cleanPlanet = string.IsNullOrWhiteSpace(planetId) ? string.Empty : planetId.Trim();
            string json = SerializeCollectTributesJson(cleanAccount, string.IsNullOrEmpty(cleanPlanet) ? null : cleanPlanet);
            string scope = string.IsNullOrEmpty(cleanPlanet) ? "all" : cleanPlanet.ToLowerInvariant();
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? $"collect_tributes:{cleanAccount.ToLowerInvariant()}:{scope}"
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", CollectTributesRoute, cleanAccount, cleanPlanet, json, key, nowUtcMs);
        }

        public static ConquestPendingOpDto CreateResolveSiegePendingOp(ConquestResolveSiegeBody body, string idempotencyKey = null, long? nowUtcMs = null)
        {
            var safe = body ?? new ConquestResolveSiegeBody();
            string cleanAccount = (safe.accountId ?? string.Empty).Trim();
            string cleanPlanet = (safe.planetId ?? string.Empty).Trim();
            string cleanBattleId = string.IsNullOrWhiteSpace(safe.battleId) ? null : safe.battleId.Trim();
            string json = SerializeResolveSiegeJson(new ConquestResolveSiegeBody
            {
                accountId = cleanAccount,
                planetId = cleanPlanet,
                won = safe.won,
                battleId = cleanBattleId
            });
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? $"resolve_siege:{cleanAccount.ToLowerInvariant()}:{cleanPlanet.ToLowerInvariant()}:{(safe.won ? 1 : 0)}:{(cleanBattleId ?? "none")}"
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", ResolveSiegeRoute, cleanAccount, cleanPlanet, json, key, nowUtcMs);
        }

        public static string SerializePendingOpsJson(IReadOnlyList<ConquestPendingOpDto> ops)
        {
            var dto = new ConquestPendingOpQueueDto { version = 1 };
            if (ops != null)
            {
                int limit = Math.Min(ops.Count, MaxPendingQueueSize);
                for (int i = 0; i < ops.Count && dto.ops.Count < limit; i++)
                {
                    var normalized = NormalizePendingOp(ops[i], nowUtcMs: null);
                    if (normalized != null)
                        dto.ops.Add(normalized);
                }
            }
            return JsonUtility.ToJson(dto);
        }

        public static List<ConquestPendingOpDto> DeserializePendingOpsJson(string json)
        {
            var result = new List<ConquestPendingOpDto>();
            if (string.IsNullOrWhiteSpace(json))
                return result;

            ConquestPendingOpQueueDto parsed;
            try
            {
                parsed = JsonUtility.FromJson<ConquestPendingOpQueueDto>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ConquestApi] Falha ao desserializar fila offline de conquista: {ex.Message}");
                return result;
            }

            if (parsed == null || parsed.ops == null || parsed.ops.Count == 0)
                return result;

            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parsed.ops.Count; i++)
            {
                var normalized = NormalizePendingOp(parsed.ops[i], nowUtcMs: null);
                if (normalized == null || !seenKeys.Add(normalized.idempotencyKey))
                    continue;
                result.Add(normalized);
                if (result.Count >= MaxPendingQueueSize)
                    break;
            }
            return result;
        }

        public List<ConquestPendingOpDto> GetPendingOpsSnapshot()
        {
            lock (_pendingLock)
            {
                var copy = new List<ConquestPendingOpDto>(_pendingOps.Count);
                for (int i = 0; i < _pendingOps.Count; i++)
                    copy.Add(ClonePendingOp(_pendingOps[i]));
                return copy;
            }
        }

        public bool EnqueuePendingOp(ConquestPendingOpDto op)
        {
            var normalized = NormalizePendingOp(op, nowUtcMs: null);
            if (normalized == null)
                return false;

            lock (_pendingLock)
            {
                return EnqueueNormalizedLocked(normalized);
            }
        }

        public ConquestPendingOpDto EnqueuePendingOp(
            string method,
            string route,
            string accountId,
            string planetId,
            string jsonBody,
            string idempotencyKey = null,
            long? nowUtcMs = null)
        {
            var op = BuildPendingOp(method, route, accountId, planetId, jsonBody, idempotencyKey, nowUtcMs);
            if (op == null)
                return null;
            lock (_pendingLock)
            {
                EnqueueNormalizedLocked(op);
            }
            return ClonePendingOp(op);
        }

        public bool RemovePendingOp(string idempotencyKey)
        {
            if (string.IsNullOrWhiteSpace(idempotencyKey))
                return false;
            string cleanKey = idempotencyKey.Trim();
            lock (_pendingLock)
            {
                for (int i = 0; i < _pendingOps.Count; i++)
                {
                    if (string.Equals(_pendingOps[i].idempotencyKey, cleanKey, StringComparison.Ordinal))
                    {
                        _pendingOps.RemoveAt(i);
                        return true;
                    }
                }
            }
            return false;
        }

        public void ClearPendingOps()
        {
            lock (_pendingLock)
                _pendingOps.Clear();
        }

        public string ExportPendingOpsJson()
        {
            lock (_pendingLock)
                return SerializePendingOpsJson(_pendingOps);
        }

        public int ImportPendingOpsJson(string json, bool merge = true)
        {
            var items = DeserializePendingOpsJson(json);
            int added = 0;
            lock (_pendingLock)
            {
                if (!merge)
                    _pendingOps.Clear();
                for (int i = 0; i < items.Count; i++)
                {
                    if (EnqueueNormalizedLocked(items[i]))
                        added++;
                }
            }
            return added;
        }

        public bool SavePendingOpsToPlayerPrefs(string accountId)
        {
            try
            {
                string key = BuildPendingQueuePrefsKey(accountId);
                string json;
                int count;
                lock (_pendingLock)
                {
                    count = _pendingOps.Count;
                    json = count > 0 ? SerializePendingOpsJson(_pendingOps) : null;
                }

                if (count == 0)
                    PlayerPrefs.DeleteKey(key);
                else
                    PlayerPrefs.SetString(key, json);
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ConquestApi] Falha ao salvar fila offline no PlayerPrefs: {ex.Message}");
                return false;
            }
        }

        public int LoadPendingOpsFromPlayerPrefs(string accountId, bool merge = true)
        {
            try
            {
                string key = BuildPendingQueuePrefsKey(accountId);
                string raw = PlayerPrefs.GetString(key, string.Empty);
                return ImportPendingOpsJson(raw, merge);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ConquestApi] Falha ao carregar fila offline do PlayerPrefs: {ex.Message}");
                return 0;
            }
        }

        public static void ClearPendingOpsFromPlayerPrefs(string accountId)
        {
            try
            {
                string key = BuildPendingQueuePrefsKey(accountId);
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ConquestApi] Falha ao limpar fila offline do PlayerPrefs: {ex.Message}");
            }
        }

        public void FlushPendingOps(string token, int maxItems = 10, long? nowUtcMs = null, Action<int, int> onDone = null)
        {
            FlushPendingOps(token, accountIdFilter: null, maxItems: maxItems, nowUtcMs: nowUtcMs, blocking: false, onDone: summary =>
            {
                onDone?.Invoke(summary.SentOk, summary.Remaining);
            });
        }

        public void FlushPendingOps(
            string token,
            string accountIdFilter,
            int maxItems,
            long? nowUtcMs,
            Action<ConquestPendingFlushResult> onDone)
        {
            FlushPendingOps(token, accountIdFilter, maxItems, nowUtcMs, blocking: false, onDone: onDone);
        }

        public void FlushPendingOps(
            string token,
            string accountIdFilter,
            int maxItems,
            long? nowUtcMs,
            bool blocking,
            Action<ConquestPendingFlushResult> onDone)
        {
            var summary = new ConquestPendingFlushResult();
            if (string.IsNullOrWhiteSpace(token) || maxItems <= 0)
            {
                summary.Remaining = PendingOpCount;
                onDone?.Invoke(summary);
                return;
            }

            long effectiveNowMs = nowUtcMs.HasValue && nowUtcMs.Value > 0
                ? nowUtcMs.Value
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string cleanFilter = string.IsNullOrWhiteSpace(accountIdFilter) ? null : accountIdFilter.Trim();

            List<ConquestPendingOpDto> batch;
            lock (_pendingLock)
            {
                if (_isFlushing)
                {
                    summary.Remaining = _pendingOps.Count;
                    batch = null;
                }
                else
                {
                    var unreadyMinPriorityByPlanet = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < _pendingOps.Count; i++)
                    {
                        var op = _pendingOps[i];
                        if (op == null) continue;
                        if (cleanFilter != null && !string.IsNullOrEmpty(op.accountId) && !string.Equals(op.accountId, cleanFilter, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (op.nextAttemptAtUtcMs <= effectiveNowMs)
                            continue;
                        string depKey = BuildDependencyKey(op.accountId, op.planetId);
                        int prio = ResolvePendingRoutePriority(op.route);
                        MarkBlockedDependency(unreadyMinPriorityByPlanet, depKey, prio);
                    }

                    var candidates = new List<int>();
                    for (int i = 0; i < _pendingOps.Count; i++)
                    {
                        var op = _pendingOps[i];
                        if (op == null) continue;
                        if (cleanFilter != null && !string.IsNullOrEmpty(op.accountId) && !string.Equals(op.accountId, cleanFilter, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (op.nextAttemptAtUtcMs > effectiveNowMs)
                            continue;
                        string depKey = BuildDependencyKey(op.accountId, op.planetId);
                        int prio = ResolvePendingRoutePriority(op.route);
                        if (!string.IsNullOrEmpty(depKey)
                            && unreadyMinPriorityByPlanet.TryGetValue(depKey, out int blockedPrio)
                            && prio > blockedPrio)
                        {
                            summary.DeferredDependency++;
                            continue;
                        }
                        candidates.Add(i);
                    }

                    candidates.Sort((a, b) => ComparePendingOps(_pendingOps[a], _pendingOps[b]));
                    int take = Math.Min(maxItems, candidates.Count);
                    batch = new List<ConquestPendingOpDto>(take);
                    var selectedSet = new HashSet<int>();
                    for (int i = 0; i < take; i++)
                    {
                        int idx = candidates[i];
                        selectedSet.Add(idx);
                        batch.Add(_pendingOps[idx]);
                    }
                    for (int i = _pendingOps.Count - 1; i >= 0; i--)
                    {
                        if (selectedSet.Contains(i))
                            _pendingOps.RemoveAt(i);
                    }
                    if (batch.Count > 0)
                        _isFlushing = true;
                    else
                        summary.Remaining = _pendingOps.Count;
                }
            }

            if (batch == null || batch.Count == 0)
            {
                onDone?.Invoke(summary);
                return;
            }

            var blockedPriorityByPlanet = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            bool authAborted = false;

            void FinishFlush()
            {
                lock (_pendingLock)
                {
                    _isFlushing = false;
                    summary.Remaining = _pendingOps.Count;
                }
                onDone?.Invoke(summary);
            }

            void ReenqueueUntouched(ConquestPendingOpDto item)
            {
                lock (_pendingLock)
                    EnqueueNormalizedLocked(item);
            }

            void Step(int index)
            {
                if (index >= batch.Count)
                {
                    FinishFlush();
                    return;
                }

                var item = batch[index];
                int priority = ResolvePendingRoutePriority(item.route);
                string depKey = BuildDependencyKey(item.accountId, item.planetId);

                if (authAborted)
                {
                    ReenqueueUntouched(item);
                    summary.DeferredAuth++;
                    Step(index + 1);
                    return;
                }

                if (!string.IsNullOrEmpty(depKey)
                    && blockedPriorityByPlanet.TryGetValue(depKey, out int blockedPrio)
                    && priority > blockedPrio)
                {
                    ReenqueueUntouched(item);
                    summary.DeferredDependency++;
                    Step(index + 1);
                    return;
                }

                string bodyForMethod = string.Equals(item.method, "GET", StringComparison.OrdinalIgnoreCase)
                    ? (string.IsNullOrEmpty(item.jsonBody) ? null : item.jsonBody)
                    : (string.IsNullOrEmpty(item.jsonBody) ? "{}" : item.jsonBody);
                var req = Req(item.method, item.route, token, bodyForMethod);
                bool stepped = false;

                Send<ConquestGenericResponseDto>(req, blocking, res =>
                {
                    if (stepped) return;
                    stepped = true;

                    int status = res != null ? res.Status : 0;
                    bool ok = res != null && status >= 200 && status < 300 && res.Body != null && res.Body.ok;

                    if (ok)
                    {
                        summary.SentOk++;
                    }
                    else if (status == 401)
                    {
                        item.lastStatus = status;
                        item.lastErrorCode = res?.Body?.code ?? "unauthorized";
                        item.lastError = res?.Body?.error ?? FormatLocalizedError("unauthorized", null, status);
                        item.nextAttemptAtUtcMs = effectiveNowMs + ComputeRetryBackoffMs(Math.Max(1, item.attempts + 1));
                        ReenqueueUntouched(item);
                        summary.DeferredAuth++;
                        authAborted = true;
                        MarkBlockedDependency(blockedPriorityByPlanet, depKey, priority);
                    }
                    else if (IsTransientHttpStatus(status))
                    {
                        item.attempts++;
                        item.lastStatus = status;
                        item.lastErrorCode = res?.Body?.code ?? (status <= 0 ? "network_error" : "http_error");
                        item.lastError = res?.Body?.error ?? FormatLocalizedError(item.lastErrorCode, null, status);
                        if (item.attempts < MaxPendingRetryAttempts)
                        {
                            item.nextAttemptAtUtcMs = effectiveNowMs + ComputeRetryBackoffMs(item.attempts);
                            ReenqueueUntouched(item);
                            summary.Requeued++;
                        }
                        else
                        {
                            summary.Dropped++;
                        }
                        MarkBlockedDependency(blockedPriorityByPlanet, depKey, priority);
                    }
                    else
                    {
                        item.lastStatus = status;
                        item.lastErrorCode = res?.Body?.code ?? "request_failed";
                        item.lastError = res?.Body?.error ?? FormatLocalizedError(item.lastErrorCode, null, status);
                        summary.Dropped++;
                        MarkBlockedDependency(blockedPriorityByPlanet, depKey, priority);
                    }

                    Step(index + 1);
                });
            }

            Step(0);
        }

        // =========================================================================
        // Mapeamento de códigos de erro do servidor via ConquestLocalization
        // =========================================================================

        public static string ResolveErrorLocalizationKey(string code)
        {
            string clean = NormalizeErrorCode(code);
            switch (clean)
            {
                case "orbit_not_cleared": return "err.requires_orbit";
                case "level_required": return "err.level_too_low";
                case "max_level_reached": return "err.max_level";
                case "cannot_afford": return "err.insufficient_resources";
                case "siege_cooldown": return "err.cooldown_active";
                default: return string.IsNullOrEmpty(clean) ? null : "err." + clean;
            }
        }

        public static string FormatLocalizedError(string code, string serverFallbackError = null, int httpStatus = 0)
        {
            string cleanCode = NormalizeErrorCode(code);
            string cleanServer = string.IsNullOrWhiteSpace(serverFallbackError) ? null : serverFallbackError.Trim();
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            bool preferPt = lang == GameLanguage.BR || lang == GameLanguage.PT;

            // Em PT/BR, preserva mensagens dinâmicas do servidor (nome do planeta, nível exigido etc.).
            if (preferPt && !string.IsNullOrEmpty(cleanServer))
                return cleanServer;

            if (!string.IsNullOrEmpty(cleanCode))
            {
                string directKey = "err." + cleanCode;
                string localized = TryLookupConquestKey(lang, directKey);
                if (!string.IsNullOrEmpty(localized))
                    return localized;

                string aliasKey = ResolveErrorLocalizationKey(cleanCode);
                if (!string.IsNullOrEmpty(aliasKey) && !string.Equals(aliasKey, directKey, StringComparison.Ordinal))
                {
                    localized = TryLookupConquestKey(lang, aliasKey);
                    if (!string.IsNullOrEmpty(localized))
                        return localized;
                }
            }

            if (TryGetBuiltInErrorFallback(cleanCode, httpStatus, out string fallbackPt, out string fallbackEn))
                return preferPt ? fallbackPt : fallbackEn;

            if (!string.IsNullOrEmpty(cleanServer))
                return cleanServer;

            if (httpStatus > 0)
                return preferPt
                    ? $"Erro HTTP {httpStatus} no servidor de conquista."
                    : $"HTTP {httpStatus} error on the conquest server.";

            return preferPt
                ? "Falha de comunicação com o servidor de conquista."
                : "Communication failure with the conquest server.";
        }

        private static string TryLookupConquestKey(GameLanguage lang, string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            try
            {
                string value = ConquestLocalization.Get(lang, key, null, null);
                if (!string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal))
                    return value;
            }
            catch
            {
                // Fallback silencioso caso o catálogo não esteja disponível.
            }
            return null;
        }

        private static string NormalizeErrorCode(string code) =>
            string.IsNullOrWhiteSpace(code) ? string.Empty : code.Trim().ToLowerInvariant();

        private static bool TryGetBuiltInErrorFallback(string code, int httpStatus, out string pt, out string en)
        {
            switch (code)
            {
                case "planet_not_found":
                    pt = "Planeta não encontrado no catálogo.";
                    en = "Planet not found in catalog.";
                    return true;
                case "level_required":
                    pt = "Nível insuficiente para este planeta.";
                    en = "Hero level too low for this planet.";
                    return true;
                case "origin_planet_locked":
                    pt = "Planeta de origem não pode ser alvo de conquista.";
                    en = "Origin planet cannot be targeted for conquest.";
                    return true;
                case "rts_not_supported":
                    pt = "Este planeta não suporta batalha RTS de conquista.";
                    en = "This planet does not support RTS conquest battles.";
                    return true;
                case "orbit_not_cleared":
                    pt = "Neutralize as defesas orbitais antes de avançar.";
                    en = "Clear orbital defenses before advancing.";
                    return true;
                case "invalid_battle_id":
                    pt = "Identificador de batalha inválido.";
                    en = "Invalid battle identifier.";
                    return true;
                case "battle_required":
                    pt = "Sessão de batalha obrigatória para reportar o resultado.";
                    en = "A valid battle session is required to report the result.";
                    return true;
                case "battle_not_found":
                    pt = "Sessão de batalha inválida ou expirada.";
                    en = "Battle session is invalid or expired.";
                    return true;
                case "battle_account_mismatch":
                    pt = "A sessão de batalha não pertence a esta conta.";
                    en = "Battle session does not belong to this account.";
                    return true;
                case "battle_planet_mismatch":
                    pt = "A sessão de batalha não corresponde ao planeta informado.";
                    en = "Battle session does not match the specified planet.";
                    return true;
                case "battle_already_reported":
                    pt = "Esta batalha já foi reportada.";
                    en = "This battle has already been reported.";
                    return true;
                case "battle_too_fast":
                    pt = "Duração mínima de batalha não atingida.";
                    en = "Minimum battle duration not reached.";
                    return true;
                case "invalid_tile_coords":
                    pt = "Coordenadas de pouso inválidas.";
                    en = "Invalid landing coordinates.";
                    return true;
                case "conquest_not_ready":
                    pt = "Conclua a órbita e a batalha antes de fundar a colônia.";
                    en = "Complete orbit and ground battle before founding the colony.";
                    return true;
                case "colony_not_founded":
                    pt = "Conquiste este planeta antes de gerenciar a colônia.";
                    en = "Conquer this planet before managing the colony.";
                    return true;
                case "max_level_reached":
                    pt = "A colônia já atingiu o nível máximo.";
                    en = "The colony has already reached maximum level.";
                    return true;
                case "wallet_required":
                    pt = "Saldos da carteira são obrigatórios para evoluir a colônia.";
                    en = "Wallet balances are required to upgrade the colony.";
                    return true;
                case "invalid_wallet":
                    pt = "Valores da carteira inválidos.";
                    en = "Invalid wallet values.";
                    return true;
                case "cannot_afford":
                    pt = "Recursos insuficientes para evoluir a colônia.";
                    en = "Insufficient resources to upgrade the colony.";
                    return true;
                case "colony_level_too_low":
                    pt = "Nível da colônia insuficiente para esta ação.";
                    en = "Colony level is too low for this action.";
                    return true;
                case "siege_already_active":
                    pt = "Já existe um cerco ativo neste planeta.";
                    en = "A siege is already active on this planet.";
                    return true;
                case "siege_not_active":
                    pt = "Não há cerco ativo neste planeta.";
                    en = "There is no active siege on this planet.";
                    return true;
                case "siege_cooldown":
                    pt = "Aguarde o tempo de recarga antes de um novo cerco.";
                    en = "Wait for cooldown before triggering another siege.";
                    return true;
                case "siege_forbidden":
                case "forbidden":
                    pt = "Ação de conquista não permitida para esta conta.";
                    en = "Conquest action is not permitted for this account.";
                    return true;
                case "unauthorized":
                    pt = "Autenticação obrigatória no servidor de conquista.";
                    en = "Authentication required on the conquest server.";
                    return true;
                case "rate_limited":
                    pt = "Muitas requisições de conquista. Aguarde alguns segundos.";
                    en = "Too many conquest requests. Please wait a moment.";
                    return true;
                case "account_mismatch":
                    pt = "A conta informada não corresponde à sessão autenticada.";
                    en = "Specified account does not match the authenticated session.";
                    return true;
                case "method_not_allowed":
                    pt = "Método HTTP não permitido para esta rota de conquista.";
                    en = "HTTP method not allowed for this conquest route.";
                    return true;
                case "invalid_payload":
                    pt = "Dados enviados ao servidor de conquista são inválidos.";
                    en = "Payload sent to the conquest server is invalid.";
                    return true;
                case "payload_too_large":
                    pt = "Dados enviados excedem o limite permitido.";
                    en = "Request payload exceeds the allowed limit.";
                    return true;
                case "invalid_siege_params":
                    pt = "Parâmetros de cerco inválidos.";
                    en = "Invalid siege parameters.";
                    return true;
                case "internal_error":
                    pt = "Erro interno no servidor de conquista.";
                    en = "Internal error on the conquest server.";
                    return true;
                case "no_response":
                    pt = "Sem resposta do servidor de conquista.";
                    en = "No response from the conquest server.";
                    return true;
                case "network_error":
                    pt = "Sem resposta de rede do servidor de conquista.";
                    en = "No network response from the conquest server.";
                    return true;
                case "invalid_json":
                    pt = httpStatus > 0
                        ? $"Resposta inválida do servidor (HTTP {httpStatus})."
                        : "Resposta inválida do servidor de conquista.";
                    en = httpStatus > 0
                        ? $"Invalid server response (HTTP {httpStatus})."
                        : "Invalid response from the conquest server.";
                    return true;
                case "invalid_request":
                    pt = "Configuração HTTP inválida para requisição de conquista.";
                    en = "Invalid HTTP configuration for conquest request.";
                    return true;
                case "request_exception":
                    pt = "Falha ao enviar requisição de conquista.";
                    en = "Failed to send conquest request.";
                    return true;
                case "request_failed":
                    pt = "Falha na operação de conquista.";
                    en = "Conquest operation failed.";
                    return true;
                case "http_error":
                    pt = httpStatus > 0
                        ? $"Erro HTTP {httpStatus} no servidor de conquista."
                        : "Erro no servidor de conquista.";
                    en = httpStatus > 0
                        ? $"HTTP {httpStatus} error on the conquest server."
                        : "Error on the conquest server.";
                    return true;
                default:
                    pt = null;
                    en = null;
                    return false;
            }
        }

        private static ConquestPendingOpDto BuildPendingOp(
            string method,
            string route,
            string accountId,
            string planetId,
            string jsonBody,
            string idempotencyKey,
            long? nowUtcMs)
        {
            long ts = nowUtcMs.HasValue && nowUtcMs.Value > 0
                ? nowUtcMs.Value
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string cleanRoute = (route ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cleanRoute))
                return null;
            string cleanMethod = string.IsNullOrWhiteSpace(method) ? "POST" : method.Trim().ToUpperInvariant();
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string cleanPlanet = (planetId ?? string.Empty).Trim();
            string cleanBody = jsonBody ?? string.Empty;
            string cleanKey = string.IsNullOrWhiteSpace(idempotencyKey)
                ? BuildIdempotencyKey(cleanRoute, cleanAccount, cleanPlanet, cleanBody)
                : idempotencyKey.Trim();
            return new ConquestPendingOpDto
            {
                idempotencyKey = cleanKey,
                method = cleanMethod,
                route = cleanRoute,
                accountId = cleanAccount,
                planetId = cleanPlanet,
                jsonBody = cleanBody,
                attempts = 0,
                createdAtUtcMs = ts,
                nextAttemptAtUtcMs = ts,
                lastStatus = 0,
                lastErrorCode = null,
                lastError = null
            };
        }

        private static ConquestPendingOpDto NormalizePendingOp(ConquestPendingOpDto op, long? nowUtcMs)
        {
            if (op == null || string.IsNullOrWhiteSpace(op.route))
                return null;
            long ts = nowUtcMs.HasValue && nowUtcMs.Value > 0
                ? nowUtcMs.Value
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string cleanMethod = string.IsNullOrWhiteSpace(op.method) ? "POST" : op.method.Trim().ToUpperInvariant();
            string cleanRoute = op.route.Trim();
            string cleanAccount = (op.accountId ?? string.Empty).Trim();
            string cleanPlanet = (op.planetId ?? string.Empty).Trim();
            string cleanBody = op.jsonBody ?? string.Empty;
            string cleanKey = string.IsNullOrWhiteSpace(op.idempotencyKey)
                ? BuildIdempotencyKey(cleanRoute, cleanAccount, cleanPlanet, cleanBody)
                : op.idempotencyKey.Trim();
            long created = op.createdAtUtcMs > 0 ? op.createdAtUtcMs : ts;
            long nextAttempt = op.nextAttemptAtUtcMs > 0 ? op.nextAttemptAtUtcMs : created;
            return new ConquestPendingOpDto
            {
                idempotencyKey = cleanKey,
                method = cleanMethod,
                route = cleanRoute,
                accountId = cleanAccount,
                planetId = cleanPlanet,
                jsonBody = cleanBody,
                attempts = Math.Max(0, op.attempts),
                createdAtUtcMs = created,
                nextAttemptAtUtcMs = nextAttempt,
                lastStatus = op.lastStatus,
                lastErrorCode = op.lastErrorCode,
                lastError = op.lastError
            };
        }

        private static ConquestPendingOpDto ClonePendingOp(ConquestPendingOpDto op)
        {
            if (op == null) return null;
            return new ConquestPendingOpDto
            {
                idempotencyKey = op.idempotencyKey,
                method = op.method,
                route = op.route,
                accountId = op.accountId,
                planetId = op.planetId,
                jsonBody = op.jsonBody,
                attempts = op.attempts,
                createdAtUtcMs = op.createdAtUtcMs,
                nextAttemptAtUtcMs = op.nextAttemptAtUtcMs,
                lastStatus = op.lastStatus,
                lastErrorCode = op.lastErrorCode,
                lastError = op.lastError
            };
        }

        private bool EnqueueNormalizedLocked(ConquestPendingOpDto op)
        {
            for (int i = 0; i < _pendingOps.Count; i++)
            {
                if (string.Equals(_pendingOps[i].idempotencyKey, op.idempotencyKey, StringComparison.Ordinal))
                    return false;
            }

            if (_pendingOps.Count >= MaxPendingQueueSize)
            {
                int evictIdx = SelectEvictionIndexLocked();
                if (evictIdx >= 0)
                    _pendingOps.RemoveAt(evictIdx);
            }

            _pendingOps.Add(op);
            return true;
        }

        private int SelectEvictionIndexLocked()
        {
            if (_pendingOps.Count == 0) return -1;
            int bestIdx = 0;
            int bestPrio = ResolvePendingRoutePriority(_pendingOps[0].route);
            long bestTs = _pendingOps[0].createdAtUtcMs;
            for (int i = 1; i < _pendingOps.Count; i++)
            {
                int prio = ResolvePendingRoutePriority(_pendingOps[i].route);
                long ts = _pendingOps[i].createdAtUtcMs;
                if (prio > bestPrio || (prio == bestPrio && ts < bestTs))
                {
                    bestIdx = i;
                    bestPrio = prio;
                    bestTs = ts;
                }
            }
            return bestIdx;
        }

        private static int ResolvePendingRoutePriority(string route)
        {
            if (string.IsNullOrWhiteSpace(route)) return 10;
            string r = route.Trim();
            if (r.StartsWith(ClearOrbitRoute, StringComparison.OrdinalIgnoreCase)) return 0;
            if (r.StartsWith(StartBattleRoute, StringComparison.OrdinalIgnoreCase)) return 1;
            if (r.StartsWith(ReportBattleRoute, StringComparison.OrdinalIgnoreCase)) return 2;
            if (r.StartsWith(FoundColonyRoute, StringComparison.OrdinalIgnoreCase)) return 3;
            if (r.StartsWith(UpgradeColonyRoute, StringComparison.OrdinalIgnoreCase)) return 4;
            if (r.StartsWith(ResolveSiegeRoute, StringComparison.OrdinalIgnoreCase)) return 5;
            if (r.StartsWith(CollectTributesRoute, StringComparison.OrdinalIgnoreCase)) return 6;
            return 10;
        }

        private static int ComparePendingOps(ConquestPendingOpDto a, ConquestPendingOpDto b)
        {
            int pa = ResolvePendingRoutePriority(a != null ? a.route : null);
            int pb = ResolvePendingRoutePriority(b != null ? b.route : null);
            if (pa != pb) return pa.CompareTo(pb);
            long ta = a != null ? a.createdAtUtcMs : 0L;
            long tb = b != null ? b.createdAtUtcMs : 0L;
            return ta.CompareTo(tb);
        }

        private static string BuildDependencyKey(string accountId, string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId))
                return string.Empty;
            string acc = (accountId ?? string.Empty).Trim().ToLowerInvariant();
            string pl = planetId.Trim().ToLowerInvariant();
            return acc + "|" + pl;
        }

        private static void MarkBlockedDependency(Dictionary<string, int> blockedMap, string depKey, int priority)
        {
            if (string.IsNullOrEmpty(depKey) || priority > 3)
                return;
            if (!blockedMap.TryGetValue(depKey, out int existing) || priority < existing)
                blockedMap[depKey] = priority;
        }

        private static string EscapeKeyPart(string value)
        {
            if (string.IsNullOrEmpty(value)) return "none";
            var chars = new char[value.Length];
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                chars[i] = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' ? c : '_';
            }
            return new string(chars).Trim('_');
        }

        private static string ComputeFnv1a64Hex(string input)
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;
            string text = input ?? string.Empty;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= prime;
            }
            return hash.ToString("x16");
        }

        // =========================================================================
        // Detecção leve de campos null no topo do JSON (contorno para JsonUtility)
        // =========================================================================

        private enum JsonFieldPresence
        {
            Missing,
            Null,
            NonNull
        }

        private static void ApplyServerNullFlags<T>(T dto, string rawJson) where T : class
        {
            if (dto == null || string.IsNullOrEmpty(rawJson))
                return;

            if (dto is ConquestFoundColonyResponseDto fc)
            {
                JsonFieldPresence rewardField = InspectTopLevelJsonField(rawJson, "reward");
                JsonFieldPresence hasRewardField = InspectTopLevelJsonField(rawJson, "hasReward");
                if (rewardField == JsonFieldPresence.Null)
                {
                    fc.reward = null;
                    fc.hasReward = false;
                }
                else if (hasRewardField == JsonFieldPresence.NonNull)
                {
                    if (!fc.hasReward && (fc.reward == null || fc.reward.IsZero))
                        fc.reward = null;
                }
                else if (fc.reward != null && !fc.reward.IsZero)
                {
                    fc.hasReward = true;
                }
                else
                {
                    fc.hasReward = false;
                    fc.reward = null;
                }
            }
            else if (dto is ConquestUpgradeColonyResponseDto uc)
            {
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
                                bool isMatch = keyLen == fieldName.Length && string.CompareOrdinal(json, keyStart, fieldName, 0, keyLen) == 0;
                                if (isMatch)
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

        // =========================================================================
        // Transporte HTTP interno
        // =========================================================================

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
                case ConquestGenericResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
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
                case ConquestGenericResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
            }
        }

        private static VpsResult<T> BuildErrorResult<T>(int status, string code, string error) where T : class, new()
        {
            string safeCode = string.IsNullOrWhiteSpace(code) ? "request_failed" : code.Trim();
            string safeError = FormatLocalizedError(safeCode, error, status);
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
                return BuildErrorResult<T>(0, "no_response", null);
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
                ApplyServerNullFlags(parsedBody, response.Body);
                if (TryExtractError(parsedBody, out bool ok, out string code, out string error) && (status >= 300 || !ok))
                {
                    string safeCode = !string.IsNullOrWhiteSpace(code)
                        ? code.Trim()
                        : (status >= 300 ? "http_error" : "request_failed");
                    string rawError = !string.IsNullOrWhiteSpace(error)
                        ? error.Trim()
                        : (!string.IsNullOrWhiteSpace(response.Error) ? response.Error.Trim() : null);
                    string safeError = FormatLocalizedError(safeCode, rawError, status);
                    SetErrorFields(parsedBody, safeCode, safeError, forceOkFalse: true);
                }
                return new VpsResult<T> { Status = status, Body = parsedBody };
            }

            if (status >= 200 && status < 300)
            {
                string detail = parseError ?? "corpo vazio ou JSON inválido";
                Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} retornou HTTP {status} com payload inválido: {detail}");
                return new VpsResult<T> { Status = status, Body = null };
            }

            string errCode;
            string errMsg;
            if (parseError != null)
            {
                errCode = "invalid_json";
                errMsg = $"Resposta inválida do servidor (HTTP {status}): {parseError}";
            }
            else if (!string.IsNullOrWhiteSpace(response.Error))
            {
                errCode = status <= 0 ? "network_error" : "http_error";
                errMsg = response.Error.Trim();
            }
            else if (status <= 0)
            {
                errCode = "network_error";
                errMsg = null;
            }
            else
            {
                errCode = "http_error";
                errMsg = null;
            }

            return BuildErrorResult<T>(status, errCode, errMsg);
        }

        private void Send<T>(VpsHttpRequest req, bool blocking, Action<VpsResult<T>> cb) where T : class, new()
        {
            if (string.IsNullOrEmpty(_baseUrl) || _http == null || req == null || string.IsNullOrEmpty(req.Url))
            {
                const string invalidMsg = "Configuração HTTP inválida para requisição de conquista.";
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
                    Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} exceção (blocking): {msg}");
                    parsed = BuildErrorResult<T>(0, "request_exception", $"Falha ao enviar requisição de conquista: {msg}");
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
                Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} exceção (async): {msg}");
                cb?.Invoke(BuildErrorResult<T>(0, "request_exception", $"Falha ao agendar requisição de conquista: {msg}"));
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
