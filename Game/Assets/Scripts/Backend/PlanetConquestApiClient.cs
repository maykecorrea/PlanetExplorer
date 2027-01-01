using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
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
    public sealed class ConquestSiegeDto
    {
        public string planetId;
        public string planetName;
        public string biome;
        public bool isSecret;
        public bool isOrigin;
        public bool supportsRts = true;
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
    public sealed class ConquestStateResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public bool siegeExpired;
        public List<string> expiredSiegePlanetIds = new List<string>();
        public ConquestStateDto state = new ConquestStateDto();
        [NonSerialized]
        internal bool HasServerState;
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
        public string kind;
    }

    /// <summary>JsonUtility serializa kind null como string vazia (que falha com invalid_battle_kind); este DTO omite kind quando ausente.</summary>
    [Serializable]
    internal sealed class ConquestStartBattleNoKindBody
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
        public string kind;
        public long startedAtMs;
        public string startedAtIso;
        public long expiresAtMs;
        public float minDurationSeconds;
        public int requiredMinLevel;
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    [Serializable]
    public class ConquestLootItemDto
    {
        public string itemId;
        public int quantity;
        public string rarity;
        public string category;
        public string sourceTag;
        public bool pendingEquipmentRoll;
        public int equipmentTier;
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
        // Telemetria opcional: omitida por SerializeReportBattleJson quando 0/false para compatibilidade retroativa.
        public int structuresDestroyed;
        public int campsCleared;
        public int losses;
        public int damageDealt;
        public int peakSupply;
        public int wavesDispatched;
        public bool draw;
        public bool surrendered;
    }

    /// <summary>Snapshot dos 11 campos base de report-battle para omitir telemetria opcional quando 0/false.</summary>
    [Serializable]
    internal sealed class ConquestReportBattleBaseBody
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
        public bool wasAlreadyConquered;
        public bool repeatVictory;
        public bool defeatRewardSuppressed;
        public float minDurationSeconds;
        public float durationSeconds;
        public string battleId;
        public int requiredMinLevel;
        public bool hasReward;
        public ConquestRewardsDto rewards = new ConquestRewardsDto();
        public bool hasLoot;
        public string rank;
        public int rankScore;
        public int stars;
        public int xpAwarded;
        public int jpAwarded;
        public ConquestLootItemDto[] loot;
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
        public int heroLevel = 1;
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
        public bool upgrading;
        public int upgradingTargetLevel;
        public float upgradeDurationSeconds;
        public string upgradeStartedAtIso;
        public string upgradeCompletesAtIso;
        public ConquestCostDto cost = new ConquestCostDto();
        public ConquestCostDto nextUpgradeCost;
        public bool hasNextUpgradeCost;
        public ConquestWalletDto newWallet;
        public ConquestRecordDto record;
        public ConquestStateDto state;

        public bool HasEffectiveNextUpgradeCost => hasNextUpgradeCost || (nextUpgradeCost != null && !nextUpgradeCost.IsZero);
    }

    [Serializable]
    public sealed class ConquestCancelColonyUpgradeBody
    {
        public string accountId;
        public string planetId;
    }

    [Serializable]
    public sealed class ConquestCancelColonyUpgradeApiResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string planetId;
        public int canceledTargetLevel;
        public ConquestCostDto refund = new ConquestCostDto();
        public ConquestWalletDto newWallet;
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
        public string startedAtIso;
        public string expiresAtIso;
        public int retryAfterSec;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestResolveSiegeBody
    {
        public string accountId;
        public string planetId;
        public bool won;
        public string battleId;
        public float durationSeconds;
    }

    /// <summary>JsonUtility serializa battleId null como string vazia; este DTO omite battleId quando ausente.</summary>
    [Serializable]
    internal sealed class ConquestResolveSiegeNoBattleIdBody
    {
        public string accountId;
        public string planetId;
        public bool won;
        public float durationSeconds;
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
        public bool hasReward;
        public string battleId;
        public float minDurationSeconds;
        public ConquestRewardsDto rewards = new ConquestRewardsDto();
        public bool hasLoot;
        public string rank;
        public int rankScore;
        public int stars;
        public int xpAwarded;
        public int jpAwarded;
        public ConquestLootItemDto[] loot;
        public ConquestRecordDto record;
        public ConquestStateDto state;
    }

    [Serializable]
    public sealed class ConquestResetBody
    {
        public string accountId;
    }

    [Serializable]
    public sealed class ConquestResetResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public bool reset;
        public int clearedRecords;
        public ConquestStateDto state = new ConquestStateDto();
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
        public const string CancelColonyUpgradeRoute = "/api/conquest/cancel-colony-upgrade";
        public const string CollectTributesRoute = "/api/conquest/collect-tributes";
        public const string TriggerSiegeRoute = "/api/conquest/trigger-siege";
        public const string ResolveSiegeRoute = "/api/conquest/resolve-siege";
        public const string ResetRoute = "/api/conquest/reset";
        private const long FlushStuckTimeoutMs = (DefaultTimeoutSeconds + 15) * 1000L;

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _http;
        private readonly List<ConquestPendingOpDto> _pendingOps = new List<ConquestPendingOpDto>();
        private readonly object _pendingLock = new object();
        private bool _isFlushing;
        private int _flushGeneration;
        private long _lastFlushActivityUtcMs;
        private List<ConquestPendingOpDto> _inFlightBatch;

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

        private static float SanitizeDurationSeconds(float durationSeconds)
        {
            if (float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds))
                return 0f;
            return Math.Max(0f, durationSeconds);
        }

        public static string SerializeStartBattleJson(ConquestStartBattleBody body)
        {
            if (body == null)
                return JsonUtility.ToJson(new ConquestStartBattleNoKindBody());
            if (string.IsNullOrWhiteSpace(body.kind))
            {
                return JsonUtility.ToJson(new ConquestStartBattleNoKindBody
                {
                    accountId = body.accountId,
                    planetId = body.planetId,
                    heroLevel = body.heroLevel,
                    orbitCleared = body.orbitCleared
                });
            }
            return JsonUtility.ToJson(new ConquestStartBattleBody
            {
                accountId = body.accountId,
                planetId = body.planetId,
                heroLevel = body.heroLevel,
                orbitCleared = body.orbitCleared,
                kind = body.kind.Trim().ToLowerInvariant()
            });
        }

        public static string SerializeReportBattleJson(ConquestReportBattleBody body)
        {
            if (body == null)
                return JsonUtility.ToJson(new ConquestReportBattleNoBattleIdBody());
            float safeDuration = SanitizeDurationSeconds(body.durationSeconds);
            string baseJson;
            if (string.IsNullOrWhiteSpace(body.battleId))
            {
                baseJson = JsonUtility.ToJson(new ConquestReportBattleNoBattleIdBody
                {
                    accountId = body.accountId,
                    planetId = body.planetId,
                    won = body.won,
                    orbitCleared = body.orbitCleared,
                    heroLevel = body.heroLevel,
                    durationSeconds = safeDuration,
                    troopsTrained = body.troopsTrained,
                    creepsKilled = body.creepsKilled,
                    relaysCaptured = body.relaysCaptured,
                    generalsDefeated = body.generalsDefeated
                });
            }
            else
            {
                baseJson = JsonUtility.ToJson(new ConquestReportBattleBaseBody
                {
                    accountId = body.accountId,
                    planetId = body.planetId,
                    won = body.won,
                    orbitCleared = body.orbitCleared,
                    heroLevel = body.heroLevel,
                    durationSeconds = safeDuration,
                    troopsTrained = body.troopsTrained,
                    creepsKilled = body.creepsKilled,
                    relaysCaptured = body.relaysCaptured,
                    generalsDefeated = body.generalsDefeated,
                    battleId = body.battleId
                });
            }
            return AppendOptionalReportBattleTelemetry(baseJson, body);
        }

        private static string AppendOptionalReportBattleTelemetry(string baseJson, ConquestReportBattleBody body)
        {
            if (string.IsNullOrEmpty(baseJson) || body == null)
                return baseJson;
            bool hasOptional =
                body.structuresDestroyed > 0 ||
                body.campsCleared > 0 ||
                body.losses > 0 ||
                body.damageDealt > 0 ||
                body.peakSupply > 0 ||
                body.wavesDispatched > 0 ||
                body.draw ||
                body.surrendered;
            if (!hasOptional)
                return baseJson;
            int closeIdx = baseJson.LastIndexOf('}');
            if (closeIdx < 0)
                return baseJson;
            var sb = new System.Text.StringBuilder(baseJson.Length + 128);
            sb.Append(baseJson, 0, closeIdx);
            bool needComma = closeIdx > 1;
            if (body.structuresDestroyed > 0) AppendOptionalIntField(sb, "structuresDestroyed", body.structuresDestroyed, ref needComma);
            if (body.campsCleared > 0) AppendOptionalIntField(sb, "campsCleared", body.campsCleared, ref needComma);
            if (body.losses > 0) AppendOptionalIntField(sb, "losses", body.losses, ref needComma);
            if (body.damageDealt > 0) AppendOptionalIntField(sb, "damageDealt", body.damageDealt, ref needComma);
            if (body.peakSupply > 0) AppendOptionalIntField(sb, "peakSupply", body.peakSupply, ref needComma);
            if (body.wavesDispatched > 0) AppendOptionalIntField(sb, "wavesDispatched", body.wavesDispatched, ref needComma);
            if (body.draw) AppendOptionalBoolTrueField(sb, "draw", ref needComma);
            if (body.surrendered) AppendOptionalBoolTrueField(sb, "surrendered", ref needComma);
            sb.Append(baseJson, closeIdx, baseJson.Length - closeIdx);
            return sb.ToString();
        }

        private static void AppendOptionalIntField(System.Text.StringBuilder sb, string key, int value, ref bool needComma)
        {
            if (needComma) sb.Append(',');
            sb.Append('"').Append(key).Append("\":").Append(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            needComma = true;
        }

        private static void AppendOptionalBoolTrueField(System.Text.StringBuilder sb, string key, ref bool needComma)
        {
            if (needComma) sb.Append(',');
            sb.Append('"').Append(key).Append("\":true");
            needComma = true;
        }

        public static string SerializeFoundColonyJson(ConquestFoundColonyBody body)
        {
            if (body == null)
                return JsonUtility.ToJson(new ConquestFoundColonyBody());
            return JsonUtility.ToJson(new ConquestFoundColonyBody
            {
                accountId = body.accountId,
                planetId = body.planetId,
                tileX = body.tileX,
                tileZ = body.tileZ,
                allowRelocate = body.allowRelocate,
                heroLevel = Math.Max(1, body.heroLevel)
            });
        }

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

        public static string SerializeCancelColonyUpgradeJson(string accountId, string planetId) =>
            JsonUtility.ToJson(new ConquestCancelColonyUpgradeBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim()
            });

        public static string SerializeCancelColonyUpgradeJson(ConquestCancelColonyUpgradeBody body) =>
            SerializeCancelColonyUpgradeJson(body != null ? body.accountId : null, body != null ? body.planetId : null);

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
            float safeDuration = SanitizeDurationSeconds(body.durationSeconds);
            if (string.IsNullOrWhiteSpace(body.battleId))
            {
                return JsonUtility.ToJson(new ConquestResolveSiegeNoBattleIdBody
                {
                    accountId = body.accountId,
                    planetId = body.planetId,
                    won = body.won,
                    durationSeconds = safeDuration
                });
            }
            return JsonUtility.ToJson(new ConquestResolveSiegeBody
            {
                accountId = body.accountId,
                planetId = body.planetId,
                won = body.won,
                battleId = body.battleId.Trim(),
                durationSeconds = safeDuration
            });
        }

        public static string SerializeResetJson(string accountId) =>
            JsonUtility.ToJson(new ConquestResetBody { accountId = (accountId ?? string.Empty).Trim() });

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
            => FoundColony(token, accountId, planetId, tileX, tileZ, allowRelocate, blocking, cb, heroLevel: 1);

        public void FoundColony(
            string token,
            string accountId,
            string planetId,
            int tileX,
            int tileZ,
            bool allowRelocate,
            bool blocking,
            Action<VpsResult<ConquestFoundColonyResponseDto>> cb,
            int heroLevel)
        {
            FoundColony(token, new ConquestFoundColonyBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                tileX = tileX,
                tileZ = tileZ,
                allowRelocate = allowRelocate,
                heroLevel = Math.Max(1, heroLevel)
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

        public void CancelColonyUpgrade(
            string token,
            string accountId,
            string planetId,
            bool blocking,
            Action<VpsResult<ConquestCancelColonyUpgradeApiResponseDto>> cb)
        {
            string json = SerializeCancelColonyUpgradeJson(accountId, planetId);
            Send(Req("POST", CancelColonyUpgradeRoute, token, json), blocking, cb);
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

        public void TriggerSiege(
            string token,
            ConquestTriggerSiegeBody body,
            bool blocking,
            Action<VpsResult<ConquestTriggerSiegeResponseDto>> cb,
            string internalApiKey = null)
        {
            Dictionary<string, string> headers = null;
            if (!string.IsNullOrWhiteSpace(internalApiKey))
            {
                headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["x-internal-key"] = internalApiKey.Trim()
                };
            }
            Send(Req("POST", TriggerSiegeRoute, token, SerializeTriggerSiegeJson(body), headers), blocking, cb);
        }

        public void TriggerSiege(
            string token,
            string accountId,
            string planetId,
            int strength,
            int durationSeconds,
            bool blocking,
            Action<VpsResult<ConquestTriggerSiegeResponseDto>> cb,
            string internalApiKey = null)
        {
            var body = new ConquestTriggerSiegeBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                strength = Math.Max(1, Math.Min(5, strength)),
                durationSeconds = Math.Max(60, durationSeconds)
            };
            TriggerSiege(token, body, blocking, cb, internalApiKey);
        }

        public void ResolveSiege(
            string token,
            string accountId,
            string planetId,
            bool won,
            bool blocking,
            Action<VpsResult<ConquestResolveSiegeResponseDto>> cb)
            => ResolveSiege(token, accountId, planetId, won, battleId: null, blocking: blocking, cb: cb, durationSeconds: 0f);

        public void ResolveSiege(
            string token,
            string accountId,
            string planetId,
            bool won,
            string battleId,
            bool blocking,
            Action<VpsResult<ConquestResolveSiegeResponseDto>> cb,
            float durationSeconds = 0f)
        {
            var body = new ConquestResolveSiegeBody
            {
                accountId = (accountId ?? string.Empty).Trim(),
                planetId = (planetId ?? string.Empty).Trim(),
                won = won,
                battleId = string.IsNullOrWhiteSpace(battleId) ? null : battleId.Trim(),
                durationSeconds = Math.Max(0f, durationSeconds)
            };
            Send(Req("POST", ResolveSiegeRoute, token, SerializeResolveSiegeJson(body)), blocking, cb);
        }

        public void ResetConquestState(string accountId, Action<VpsResult<ConquestResetResponseDto>> onComplete = null)
        {
            string token = null;
            try
            {
                token = VpsAccountBackend.ActiveBackend != null ? VpsAccountBackend.ActiveBackend.ActivePlayToken : null;
            }
            catch
            {
                token = null;
            }
            ResetConquestState(token, accountId, blocking: false, cb: onComplete);
        }

        public void ResetConquestState(
            string token,
            string accountId,
            bool blocking,
            Action<VpsResult<ConquestResetResponseDto>> cb)
        {
            Send(Req("POST", ResetRoute, token, SerializeResetJson(accountId)), blocking, cb);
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
                battleId = string.IsNullOrWhiteSpace(safe.battleId) ? null : safe.battleId.Trim(),
                structuresDestroyed = Math.Max(0, safe.structuresDestroyed),
                campsCleared = Math.Max(0, safe.campsCleared),
                losses = Math.Max(0, safe.losses),
                damageDealt = Math.Max(0, safe.damageDealt),
                peakSupply = Math.Max(0, safe.peakSupply),
                wavesDispatched = Math.Max(0, safe.wavesDispatched),
                draw = safe.draw,
                surrendered = safe.surrendered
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
                allowRelocate = safe.allowRelocate,
                heroLevel = Math.Max(1, safe.heroLevel)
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

        public static ConquestPendingOpDto CreateCancelColonyUpgradePendingOp(
            string accountId,
            string planetId,
            string idempotencyKey = null,
            long? nowUtcMs = null)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string cleanPlanet = (planetId ?? string.Empty).Trim();
            string json = SerializeCancelColonyUpgradeJson(cleanAccount, cleanPlanet);
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? BuildIdempotencyKey(CancelColonyUpgradeRoute, cleanAccount, cleanPlanet, json)
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", CancelColonyUpgradeRoute, cleanAccount, cleanPlanet, json, key, nowUtcMs);
        }

        public static ConquestPendingOpDto CreateCollectTributesPendingOp(string accountId, string planetId = null, string idempotencyKey = null, long? nowUtcMs = null)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string cleanPlanet = string.IsNullOrWhiteSpace(planetId) ? string.Empty : planetId.Trim();
            string json = SerializeCollectTributesJson(cleanAccount, string.IsNullOrEmpty(cleanPlanet) ? null : cleanPlanet);
            string scope = string.IsNullOrEmpty(cleanPlanet) ? "all" : cleanPlanet.ToLowerInvariant();
            long effectiveTs = nowUtcMs.HasValue && nowUtcMs.Value > 0
                ? nowUtcMs.Value
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long minuteBucket = effectiveTs / 60000L;
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? $"collect_tributes:{cleanAccount.ToLowerInvariant()}:{scope}:{minuteBucket}"
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", CollectTributesRoute, cleanAccount, cleanPlanet, json, key, effectiveTs);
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
                battleId = cleanBattleId,
                durationSeconds = Math.Max(0f, safe.durationSeconds)
            });
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? $"resolve_siege:{cleanAccount.ToLowerInvariant()}:{cleanPlanet.ToLowerInvariant()}:{(safe.won ? 1 : 0)}:{(cleanBattleId ?? "none")}"
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", ResolveSiegeRoute, cleanAccount, cleanPlanet, json, key, nowUtcMs);
        }

        public static ConquestPendingOpDto CreateResetPendingOp(string accountId, string idempotencyKey = null, long? nowUtcMs = null)
        {
            string cleanAccount = (accountId ?? string.Empty).Trim();
            string json = SerializeResetJson(cleanAccount);
            long effectiveTs = nowUtcMs.HasValue && nowUtcMs.Value > 0
                ? nowUtcMs.Value
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string key = string.IsNullOrWhiteSpace(idempotencyKey)
                ? $"reset:{cleanAccount.ToLowerInvariant()}:{effectiveTs}"
                : idempotencyKey.Trim();
            return BuildPendingOp("POST", ResetRoute, cleanAccount, string.Empty, json, key, effectiveTs);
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
            {
                _pendingOps.Clear();
                _inFlightBatch = null;
                _isFlushing = false;
                _flushGeneration++;
            }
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
            if (merge)
                return LoadAndMergePendingOpsFromPlayerPrefs(accountId);
            try
            {
                string key = BuildPendingQueuePrefsKey(accountId);
                string raw = PlayerPrefs.GetString(key, string.Empty);
                return ImportPendingOpsJson(raw, merge: false);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ConquestApi] Falha ao carregar fila offline do PlayerPrefs: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Carrega a fila offline persistida no PlayerPrefs e mescla em <c>_pendingOps</c>
        /// deduplicando por <c>idempotencyKey</c> sem sobrescrever operacoes mais novas em memoria.
        /// </summary>
        public int LoadAndMergePendingOpsFromPlayerPrefs(string accountId)
        {
            try
            {
                string key = BuildPendingQueuePrefsKey(accountId);
                string raw = PlayerPrefs.GetString(key, string.Empty);
                if (string.IsNullOrWhiteSpace(raw))
                    return 0;

                var items = DeserializePendingOpsJson(raw);
                if (items.Count == 0)
                    return 0;

                int merged = 0;
                lock (_pendingLock)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        var incoming = items[i];
                        if (incoming == null)
                            continue;

                        int existingIdx = FindPendingOpIndexByKeyLocked(incoming.idempotencyKey);
                        if (existingIdx < 0)
                        {
                            if (EnqueueNormalizedLocked(incoming))
                                merged++;
                            continue;
                        }

                        var existing = _pendingOps[existingIdx];
                        if (ShouldIncomingReplaceExistingOnMerge(existing, incoming))
                        {
                            _pendingOps[existingIdx] = incoming;
                            merged++;
                        }
                    }
                }
                return merged;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ConquestApi] Falha ao carregar e mesclar fila offline do PlayerPrefs: {ex.Message}");
                return 0;
            }
        }

        private int FindPendingOpIndexByKeyLocked(string idempotencyKey)
        {
            for (int i = 0; i < _pendingOps.Count; i++)
            {
                if (string.Equals(_pendingOps[i].idempotencyKey, idempotencyKey, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        private static bool ShouldIncomingReplaceExistingOnMerge(ConquestPendingOpDto existing, ConquestPendingOpDto incoming)
        {
            if (existing == null) return true;
            if (incoming == null) return false;
            // Preserva operacoes mais novas ou com mais progresso de retry em memoria.
            if (existing.createdAtUtcMs > incoming.createdAtUtcMs) return false;
            if (existing.attempts > incoming.attempts) return false;
            if (existing.nextAttemptAtUtcMs > incoming.nextAttemptAtUtcMs) return false;
            return incoming.attempts > existing.attempts
                && incoming.nextAttemptAtUtcMs >= existing.nextAttemptAtUtcMs
                && incoming.createdAtUtcMs >= existing.createdAtUtcMs;
        }

        private void PersistAffectedAccountsAfterFlush(string cleanFilter, HashSet<string> affectedAccounts)
        {
            var snapshots = new List<KeyValuePair<string, List<ConquestPendingOpDto>>>();
            lock (_pendingLock)
            {
                var keysToPersist = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (cleanFilter != null)
                    keysToPersist.Add(cleanFilter);
                if (affectedAccounts != null)
                {
                    foreach (string acc in affectedAccounts)
                        keysToPersist.Add(acc ?? string.Empty);
                }

                if (keysToPersist.Count == 0)
                    return;

                foreach (string targetAccount in keysToPersist)
                {
                    bool hasForeignOp = false;
                    var matching = new List<ConquestPendingOpDto>();
                    for (int i = 0; i < _pendingOps.Count; i++)
                    {
                        var op = _pendingOps[i];
                        if (op == null) continue;
                        string opAcc = (op.accountId ?? string.Empty).Trim();
                        if (string.Equals(opAcc, targetAccount, StringComparison.OrdinalIgnoreCase))
                            matching.Add(ClonePendingOp(op));
                        else
                            hasForeignOp = true;
                    }

                    // Quando nao ha operacoes de outra conta na fila, usa SavePendingOpsToPlayerPrefs diretamente.
                    if (!hasForeignOp)
                        snapshots.Add(new KeyValuePair<string, List<ConquestPendingOpDto>>(targetAccount, null));
                    else
                        snapshots.Add(new KeyValuePair<string, List<ConquestPendingOpDto>>(targetAccount, matching));
                }
            }

            for (int i = 0; i < snapshots.Count; i++)
            {
                string acc = snapshots[i].Key;
                List<ConquestPendingOpDto> partition = snapshots[i].Value;
                if (partition == null)
                {
                    SavePendingOpsToPlayerPrefs(acc);
                    continue;
                }
                try
                {
                    string prefsKey = BuildPendingQueuePrefsKey(acc);
                    if (partition.Count == 0)
                        PlayerPrefs.DeleteKey(prefsKey);
                    else
                        PlayerPrefs.SetString(prefsKey, SerializePendingOpsJson(partition));
                    PlayerPrefs.Save();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[ConquestApi] Falha ao salvar fila offline particionada no PlayerPrefs: {ex.Message}");
                }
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
            Action<ConquestPendingFlushResult> onDone,
            Action<ConquestStateResponseDto> onStateSynced = null,
            Action<ConquestPendingOpDto> onOpDropped = null)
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
            long realNowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string cleanFilter = string.IsNullOrWhiteSpace(accountIdFilter) ? null : accountIdFilter.Trim();

            List<ConquestPendingOpDto> batch = null;
            List<int> batchEpochs = null;
            var affectedAccounts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var blockedState = new PendingDependencyState();
            var resetTimestampsByAccount = new Dictionary<string, List<long>>(StringComparer.OrdinalIgnoreCase);
            int myFlushGen = 0;
            bool recoveredOrphans = false;

            lock (_pendingLock)
            {
                if (_isFlushing)
                {
                    if (realNowMs - _lastFlushActivityUtcMs > FlushStuckTimeoutMs)
                    {
                        Debug.LogWarning("[ConquestApi] Flush anterior excedeu limite de seguranca sem callback; reiniciando trava _isFlushing e reenfileirando lote orfao.");
                        if (_inFlightBatch != null && _inFlightBatch.Count > 0)
                        {
                            for (int i = 0; i < _inFlightBatch.Count; i++)
                            {
                                var orphan = _inFlightBatch[i];
                                if (orphan == null) continue;
                                if (EnqueueNormalizedLocked(orphan))
                                {
                                    affectedAccounts.Add((orphan.accountId ?? string.Empty).Trim());
                                    recoveredOrphans = true;
                                }
                            }
                        }
                        _inFlightBatch = null;
                        _isFlushing = false;
                        _flushGeneration++;
                    }
                    else
                    {
                        summary.Remaining = _pendingOps.Count;
                        batch = null;
                    }
                }

                if (!_isFlushing)
                {
                    for (int i = 0; i < _pendingOps.Count; i++)
                    {
                        var op = _pendingOps[i];
                        if (op == null || !IsResetRoute(op.route)) continue;
                        string opAcc = (op.accountId ?? string.Empty).Trim();
                        if (!resetTimestampsByAccount.TryGetValue(opAcc, out var list))
                        {
                            list = new List<long>();
                            resetTimestampsByAccount[opAcc] = list;
                        }
                        list.Add(op.createdAtUtcMs);
                    }
                    foreach (var kv in resetTimestampsByAccount)
                        kv.Value.Sort();

                    for (int i = 0; i < _pendingOps.Count; i++)
                    {
                        var op = _pendingOps[i];
                        if (op == null) continue;
                        string opAcc = (op.accountId ?? string.Empty).Trim();
                        if (cleanFilter != null && !string.Equals(opAcc, cleanFilter, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (op.nextAttemptAtUtcMs <= effectiveNowMs)
                            continue;
                        int epoch = ResolveAccountResetEpoch(resetTimestampsByAccount, opAcc, op.createdAtUtcMs);
                        blockedState.MarkBlocked(opAcc, op.planetId, op.route, epoch);
                    }

                    var candidates = new List<(int index, int epoch, int priority, long createdAt)>();
                    for (int i = 0; i < _pendingOps.Count; i++)
                    {
                        var op = _pendingOps[i];
                        if (op == null) continue;
                        string opAcc = (op.accountId ?? string.Empty).Trim();
                        if (cleanFilter != null && !string.Equals(opAcc, cleanFilter, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (op.nextAttemptAtUtcMs > effectiveNowMs)
                            continue;
                        int epoch = ResolveAccountResetEpoch(resetTimestampsByAccount, opAcc, op.createdAtUtcMs);
                        if (blockedState.IsBlocked(opAcc, op.planetId, op.route, epoch))
                        {
                            summary.DeferredDependency++;
                            continue;
                        }
                        candidates.Add((i, epoch, ResolvePendingRoutePriority(op.route), op.createdAtUtcMs));
                    }

                    candidates.Sort((a, b) =>
                    {
                        int cmp = a.epoch.CompareTo(b.epoch);
                        if (cmp != 0) return cmp;
                        cmp = a.priority.CompareTo(b.priority);
                        if (cmp != 0) return cmp;
                        cmp = a.createdAt.CompareTo(b.createdAt);
                        if (cmp != 0) return cmp;
                        return a.index.CompareTo(b.index);
                    });

                    int take = Math.Min(maxItems, candidates.Count);
                    batch = new List<ConquestPendingOpDto>(take);
                    batchEpochs = new List<int>(take);
                    var selectedSet = new HashSet<int>();
                    for (int i = 0; i < take; i++)
                    {
                        var cand = candidates[i];
                        selectedSet.Add(cand.index);
                        var selectedOp = _pendingOps[cand.index];
                        batch.Add(selectedOp);
                        batchEpochs.Add(cand.epoch);
                        affectedAccounts.Add((selectedOp.accountId ?? string.Empty).Trim());
                    }
                    for (int i = _pendingOps.Count - 1; i >= 0; i--)
                    {
                        if (selectedSet.Contains(i))
                            _pendingOps.RemoveAt(i);
                    }
                    if (batch.Count > 0)
                    {
                        _isFlushing = true;
                        myFlushGen = ++_flushGeneration;
                        _lastFlushActivityUtcMs = realNowMs;
                        _inFlightBatch = new List<ConquestPendingOpDto>(batch);
                    }
                    else
                    {
                        summary.Remaining = _pendingOps.Count;
                    }
                }
            }

            if (recoveredOrphans && (batch == null || batch.Count == 0))
                PersistAffectedAccountsAfterFlush(cleanFilter, affectedAccounts);

            if (batch == null || batch.Count == 0)
            {
                onDone?.Invoke(summary);
                return;
            }

            bool authAborted = false;
            bool queueDirty = recoveredOrphans;
            bool finished = false;

            void NotifyStateSynced(ConquestStateResponseDto stateDto)
            {
                if (onStateSynced == null || stateDto == null || !stateDto.HasServerState || stateDto.state == null)
                    return;
                try
                {
                    onStateSynced(stateDto);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[ConquestApi] Excecao no callback onStateSynced: {ex.Message}");
                }
            }

            void NotifyOpDropped(ConquestPendingOpDto droppedOp)
            {
                if (onOpDropped == null || droppedOp == null)
                    return;
                try
                {
                    onOpDropped(ClonePendingOp(droppedOp));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[ConquestApi] Excecao no callback onOpDropped: {ex.Message}");
                }
            }

            void FinishFlush()
            {
                bool isCurrent;
                lock (_pendingLock)
                {
                    if (finished)
                        return;
                    finished = true;
                    isCurrent = myFlushGen == _flushGeneration;
                    if (isCurrent)
                    {
                        _isFlushing = false;
                        _inFlightBatch = null;
                    }
                    summary.Remaining = _pendingOps.Count;
                }
                if (queueDirty)
                    PersistAffectedAccountsAfterFlush(cleanFilter, affectedAccounts);
                if (isCurrent)
                    onDone?.Invoke(summary);
            }

            void ReenqueueUntouched(ConquestPendingOpDto item)
            {
                lock (_pendingLock)
                    EnqueueNormalizedLocked(item);
            }

            void RemoveInFlight(ConquestPendingOpDto item)
            {
                lock (_pendingLock)
                {
                    if (_inFlightBatch == null || item == null) return;
                    for (int i = 0; i < _inFlightBatch.Count; i++)
                    {
                        if (ReferenceEquals(_inFlightBatch[i], item)
                            || string.Equals(_inFlightBatch[i]?.idempotencyKey, item.idempotencyKey, StringComparison.Ordinal))
                        {
                            _inFlightBatch.RemoveAt(i);
                            break;
                        }
                    }
                }
            }

            void TouchFlushActivity()
            {
                lock (_pendingLock)
                {
                    if (myFlushGen == _flushGeneration)
                        _lastFlushActivityUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                }
            }

            void Step(int index)
            {
                try
                {
                    lock (_pendingLock)
                    {
                        if (finished || myFlushGen != _flushGeneration)
                            return;
                        _lastFlushActivityUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    }

                    if (index >= batch.Count)
                    {
                        FinishFlush();
                        return;
                    }

                    var item = batch[index];
                    int itemEpoch = batchEpochs[index];

                    if (authAborted)
                    {
                        RemoveInFlight(item);
                        ReenqueueUntouched(item);
                        summary.DeferredAuth++;
                        Step(index + 1);
                        return;
                    }

                    if (blockedState.IsBlocked(item.accountId, item.planetId, item.route, itemEpoch))
                    {
                        RemoveInFlight(item);
                        ReenqueueUntouched(item);
                        summary.DeferredDependency++;
                        Step(index + 1);
                        return;
                    }

                    string bodyForMethod = string.Equals(item.method, "GET", StringComparison.OrdinalIgnoreCase)
                        ? (string.IsNullOrEmpty(item.jsonBody) ? null : item.jsonBody)
                        : (string.IsNullOrEmpty(item.jsonBody) ? "{}" : item.jsonBody);
                    Dictionary<string, string> headers = null;
                    if (!string.IsNullOrWhiteSpace(item.idempotencyKey))
                    {
                        headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["Idempotency-Key"] = item.idempotencyKey.Trim()
                        };
                    }
                    var req = Req(item.method, item.route, token, bodyForMethod, headers);
                    bool stepped = false;

                    Send<ConquestStateResponseDto>(req, blocking, res =>
                    {
                        if (stepped) return;
                        stepped = true;

                        bool ok = false;
                        try
                        {
                            lock (_pendingLock)
                            {
                                if (finished || myFlushGen != _flushGeneration)
                                    return;
                                _lastFlushActivityUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            }

                            RemoveInFlight(item);

                            long callbackNowMs = nowUtcMs.HasValue && nowUtcMs.Value > 0
                                ? nowUtcMs.Value
                                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            int status = res != null ? res.Status : 0;
                            bool isInvalid2xxPayload = res != null && status >= 200 && status < 300 && res.Body == null;
                            ok = res != null && status >= 200 && status < 300 && res.Body != null && res.Body.ok;

                            if (ok)
                            {
                                summary.SentOk++;
                                queueDirty = true;
                                NotifyStateSynced(res.Body);
                            }
                            else if (status == 401)
                            {
                                item.lastStatus = status;
                                item.lastErrorCode = res?.Body?.code ?? "unauthorized";
                                item.lastError = res?.Body?.error ?? FormatLocalizedError("unauthorized", null, status);
                                item.nextAttemptAtUtcMs = callbackNowMs + 1000L;
                                ReenqueueUntouched(item);
                                summary.DeferredAuth++;
                                queueDirty = true;
                                authAborted = true;
                                blockedState.MarkBlocked(item.accountId, item.planetId, item.route, itemEpoch);
                            }
                            else if (isInvalid2xxPayload || IsTransientHttpStatus(status))
                            {
                                if (isInvalid2xxPayload)
                                {
                                    Debug.LogWarning($"[ConquestApi] Resposta HTTP {status} com JSON vazio/malformado em {item.route} (op={item.idempotencyKey}); tratando como falha transitoria.");
                                }
                                item.attempts++;
                                item.lastStatus = status;
                                item.lastErrorCode = isInvalid2xxPayload
                                    ? "invalid_json"
                                    : (res?.Body?.code ?? (status <= 0 ? "network_error" : "http_error"));
                                item.lastError = isInvalid2xxPayload
                                    ? FormatLocalizedError("invalid_json", null, status)
                                    : (res?.Body?.error ?? FormatLocalizedError(item.lastErrorCode, null, status));
                                queueDirty = true;
                                if (item.attempts < MaxPendingRetryAttempts)
                                {
                                    item.nextAttemptAtUtcMs = callbackNowMs + ComputeRetryBackoffMs(item.attempts);
                                    ReenqueueUntouched(item);
                                    summary.Requeued++;
                                }
                                else
                                {
                                    summary.Dropped++;
                                    NotifyOpDropped(item);
                                }
                                blockedState.MarkBlocked(item.accountId, item.planetId, item.route, itemEpoch);
                            }
                            else
                            {
                                item.lastStatus = status;
                                item.lastErrorCode = res?.Body?.code ?? "request_failed";
                                item.lastError = res?.Body?.error ?? FormatLocalizedError(item.lastErrorCode, null, status);
                                summary.Dropped++;
                                queueDirty = true;
                                NotifyStateSynced(res?.Body);
                                NotifyOpDropped(item);
                                blockedState.MarkBlocked(item.accountId, item.planetId, item.route, itemEpoch);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[ConquestApi] Excecao ao processar resposta do flush ({item.route}): {ex.Message}");
                            if (!ok)
                            {
                                ReenqueueUntouched(item);
                                queueDirty = true;
                                summary.Requeued++;
                                blockedState.MarkBlocked(item.accountId, item.planetId, item.route, itemEpoch);
                            }
                        }

                        TouchFlushActivity();
                        Step(index + 1);
                    });
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[ConquestApi] Excecao durante flush da fila offline: {ex.Message}");
                    for (int i = index; i < batch.Count; i++)
                    {
                        RemoveInFlight(batch[i]);
                        ReenqueueUntouched(batch[i]);
                    }
                    queueDirty = true;
                    FinishFlush();
                }
            }

            try
            {
                Step(0);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ConquestApi] Falha inesperada ao iniciar flush: {ex.Message}");
                FinishFlush();
            }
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

            if (TryGetBuiltInErrorFallback(cleanCode, lang, httpStatus, out string localizedFallback))
                return localizedFallback;

            if (!string.IsNullOrEmpty(cleanServer))
                return cleanServer;

            if (httpStatus > 0)
            {
                return PickLang(lang,
                    $"HTTP {httpStatus} error on the conquest server.",
                    $"Erro HTTP {httpStatus} no servidor de conquista.",
                    $"Erro HTTP {httpStatus} no servidor de conquista.",
                    $"征服服务器返回 HTTP {httpStatus} 错误。",
                    $"Erreur HTTP {httpStatus} sur le serveur de conquête.",
                    $"HTTP-Fehler {httpStatus} auf dem Eroberungsserver.",
                    $"خطأ HTTP {httpStatus} في خادم الفتح.");
            }

            return PickLang(lang,
                "Communication failure with the conquest server.",
                "Falha de comunicação com o servidor de conquista.",
                "Falha de comunicação com o servidor de conquista.",
                "与征服服务器通信失败。",
                "Échec de communication avec le serveur de conquête.",
                "Kommunikationsfehler mit dem Eroberungsserver.",
                "فشل الاتصال بخادم الفتح.");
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

        private static bool TryGetBuiltInErrorFallback(string code, GameLanguage lang, int httpStatus, out string message)
        {
            switch (code)
            {
                case "planet_not_found":
                    message = PickLang(lang,
                        "Planet not found in catalog.",
                        "Planeta não encontrado no catálogo.",
                        "Planeta não encontrado no catálogo.",
                        "目录中未找到该星球。",
                        "Planète introuvable dans le catalogue.",
                        "Planet nicht im Katalog gefunden.",
                        "لم يُعثر على الكوكب في الدليل.");
                    return true;
                case "invalid_planet_id":
                    message = PickLang(lang,
                        "Invalid planet identifier.",
                        "Identificador de planeta inválido.",
                        "Identificador de planeta inválido.",
                        "星球编号无效。",
                        "Identifiant de planète invalide.",
                        "Ungültige Planeten-ID.",
                        "معرّف الكوكب غير صالح.");
                    return true;
                case "account_id_required":
                    message = PickLang(lang,
                        "Account identifier is required.",
                        "Identificador de conta obrigatório.",
                        "Identificador de conta obrigatório.",
                        "需要提供账号编号。",
                        "Identifiant de compte requis.",
                        "Konto-ID ist erforderlich.",
                        "معرّف الحساب مطلوب.");
                    return true;
                case "level_required":
                    message = PickLang(lang,
                        "Hero level too low for this planet.",
                        "Nível insuficiente para este planeta.",
                        "Nível insuficiente para este planeta.",
                        "英雄等级不足，无法进入此星球。",
                        "Niveau de héros insuffisant pour cette planète.",
                        "Heldenstufe zu niedrig für diesen Planeten.",
                        "مستوى البطل منخفض جداً لهذا الكوكب.");
                    return true;
                case "origin_planet_locked":
                    message = PickLang(lang,
                        "Origin planet cannot be targeted for conquest.",
                        "Planeta de origem não pode ser alvo de conquista.",
                        "O planeta de origem não pode ser alvo de conquista.",
                        "母星无法作为征服目标。",
                        "La planète d'origine ne peut pas être conquise.",
                        "Der Heimatplanet kann nicht erobert werden.",
                        "لا يمكن استهداف الكوكب الأم للفتح.");
                    return true;
                case "rts_not_supported":
                    message = PickLang(lang,
                        "This planet does not support RTS conquest battles.",
                        "Este planeta não suporta batalha RTS de conquista.",
                        "Este planeta não suporta batalha RTS de conquista.",
                        "此星球不支持行星 RTS 征服战斗。",
                        "Cette planète ne prend pas en charge la bataille RTS de conquête.",
                        "Dieser Planet unterstützt keine RTS-Eroberungsschlachten.",
                        "هذا الكوكب لا يدعم معارك الفتح الاستراتيجية.");
                    return true;
                case "orbit_not_cleared":
                    message = PickLang(lang,
                        "Clear orbital defenses before advancing.",
                        "Neutralize as defesas orbitais antes de avançar.",
                        "Neutralize as defesas orbitais antes de avançar.",
                        "推进前请先清除轨道防御。",
                        "Éliminez les défenses orbitales avant d'avancer.",
                        "Beseitigen Sie zuerst die Orbitalverteidigung.",
                        "دمّر الدفاعات المدارية قبل التقدم.");
                    return true;
                case "invalid_battle_id":
                    message = PickLang(lang,
                        "Invalid battle identifier.",
                        "Identificador de batalha inválido.",
                        "Identificador de batalha inválido.",
                        "战斗编号无效。",
                        "Identifiant de bataille invalide.",
                        "Ungültige Kampf-ID.",
                        "معرّف المعركة غير صالح.");
                    return true;
                case "battle_id_required":
                    message = PickLang(lang,
                        "A valid battle session ID is required.",
                        "É obrigatório informar um identificador de batalha válido.",
                        "É obrigatório indicar um identificador de batalha válido.",
                        "需要提供有效的战斗会话编号。",
                        "Un identifiant de session de bataille valide est requis.",
                        "Eine gültige Kampfsitzungs-ID ist erforderlich.",
                        "مطلوب معرّف جلسة معركة صالح.");
                    return true;
                case "battle_kind_mismatch":
                    message = PickLang(lang,
                        "Battle session does not match the expected battle type.",
                        "A sessão de batalha não corresponde ao tipo de batalha esperado.",
                        "A sessão de batalha não corresponde ao tipo de batalha esperado.",
                        "战斗会话与预期的战斗类型不匹配。",
                        "La session de bataille ne correspond pas au type attendu.",
                        "Die Kampfsitzung entspricht nicht dem erwarteten Kampftyp.",
                        "جلسة المعركة لا تتطابق مع نوع المعركة المتوقع.");
                    return true;
                case "invalid_battle_kind":
                    message = PickLang(lang,
                        "Invalid battle type (use ground or siege).",
                        "Tipo de batalha inválido (use ground ou siege).",
                        "Tipo de batalha inválido (utilize ground ou siege).",
                        "无效的战斗类型（请使用 ground 或 siege）。",
                        "Type de bataille invalide (utilisez ground ou siege).",
                        "Ungültiger Kampftyp (ground oder siege verwenden).",
                        "نوع معركة غير صالح (استخدم ground أو siege).");
                    return true;
                case "battle_required":
                    message = PickLang(lang,
                        "A valid battle session is required to report the result.",
                        "Sessão de batalha obrigatória para reportar o resultado.",
                        "Sessão de batalha obrigatória para registar o resultado.",
                        "需要有效的战斗会话才能上报结果。",
                        "Une session de bataille valide est requise pour enregistrer le résultat.",
                        "Zum Melden des Ergebnisses ist eine gültige Kampfsitzung erforderlich.",
                        "يلزم وجود جلسة معركة صالحة لإرسال النتيجة.");
                    return true;
                case "battle_not_found":
                    message = PickLang(lang,
                        "Battle session is invalid or expired.",
                        "Sessão de batalha inválida ou expirada.",
                        "Sessão de batalha inválida ou expirada.",
                        "战斗会话无效或已过期。",
                        "Session de bataille invalide ou expirée.",
                        "Kampfsitzung ungültig oder abgelaufen.",
                        "جلسة المعركة غير صالحة أو منتهية.");
                    return true;
                case "battle_account_mismatch":
                    message = PickLang(lang,
                        "Battle session does not belong to this account.",
                        "A sessão de batalha não pertence a esta conta.",
                        "A sessão de batalha não pertence a esta conta.",
                        "该战斗会话不属于此账号。",
                        "La session de bataille n'appartient pas à ce compte.",
                        "Die Kampfsitzung gehört nicht zu diesem Konto.",
                        "جلسة المعركة لا تنتمي إلى هذا الحساب.");
                    return true;
                case "battle_planet_mismatch":
                    message = PickLang(lang,
                        "Battle session does not match the specified planet.",
                        "A sessão de batalha não corresponde ao planeta informado.",
                        "A sessão de batalha não corresponde ao planeta indicado.",
                        "战斗会话与指定星球不匹配。",
                        "La session de bataille ne correspond pas à la planète indiquée.",
                        "Die Kampfsitzung stimmt nicht mit dem angegebenen Planeten überein.",
                        "جلسة المعركة لا تتطابق مع الكوكب المحدد.");
                    return true;
                case "battle_already_reported":
                    message = PickLang(lang,
                        "This battle has already been reported.",
                        "Esta batalha já foi reportada.",
                        "Esta batalha já foi registada.",
                        "此战斗结果已被上报。",
                        "Cette bataille a déjà été enregistrée.",
                        "Diese Schlacht wurde bereits gemeldet.",
                        "تم إرسال نتيجة هذه المعركة بالفعل.");
                    return true;
                case "battle_too_fast":
                    message = PickLang(lang,
                        "Minimum battle duration not reached.",
                        "Duração mínima de batalha não atingida.",
                        "Duração mínima de batalha não atingida.",
                        "未达到最短战斗时长。",
                        "La durée minimale de la bataille n'a pas été atteinte.",
                        "Die Mindestkampfdauer wurde nicht erreicht.",
                        "لم يتم بلوغ الحد الأدنى لمدة المعركة.");
                    return true;
                case "invalid_tile_coords":
                    message = PickLang(lang,
                        "Invalid landing coordinates.",
                        "Coordenadas de pouso inválidas.",
                        "Coordenadas de aterragem inválidas.",
                        "着陆坐标无效。",
                        "Coordonnées d'atterrissage invalides.",
                        "Ungültige Landekoordinaten.",
                        "إحداثيات الهبوط غير صالحة.");
                    return true;
                case "conquest_not_ready":
                    message = PickLang(lang,
                        "Complete orbit and ground battle before founding the colony.",
                        "Conclua a órbita e a batalha antes de fundar a colônia.",
                        "Conclua a órbita e a batalha antes de fundar a colónia.",
                        "建立殖民地前请先完成轨道战和地面战。",
                        "Terminez l'orbite et la bataille avant de fonder la colonie.",
                        "Schließen Sie Orbit und Bodenschlacht vor der Koloniegründung ab.",
                        "أكمل المدار والمعركة البرية قبل تأسيس المستعمرة.");
                    return true;
                case "colony_not_founded":
                    message = PickLang(lang,
                        "Conquer this planet before managing the colony.",
                        "Conquiste este planeta antes de gerenciar a colônia.",
                        "Conquiste este planeta antes de gerir a colónia.",
                        "管理殖民地前请先征服此星球。",
                        "Conquérez cette planète avant de gérer la colonie.",
                        "Erobern Sie diesen Planeten, bevor Sie die Kolonie verwalten.",
                        "افتح هذا الكوكب قبل إدارة المستعمرة.");
                    return true;
                case "max_level_reached":
                    message = PickLang(lang,
                        "The colony has already reached maximum level.",
                        "A colônia já atingiu o nível máximo.",
                        "A colónia já atingiu o nível máximo.",
                        "殖民地已达到最高等级。",
                        "La colonie a déjà atteint le niveau maximum.",
                        "Die Kolonie hat bereits die Maximalstufe erreicht.",
                        "بلغت المستعمرة المستوى الأقصى بالفعل.");
                    return true;
                case "wallet_required":
                    message = PickLang(lang,
                        "Wallet balances are required to upgrade the colony.",
                        "Saldos da carteira são obrigatórios para evoluir a colônia.",
                        "Os saldos da carteira são obrigatórios para melhorar a colónia.",
                        "升级殖民地需要提供钱包余额。",
                        "Les soldes du portefeuille sont requis pour améliorer la colonie.",
                        "Für den Kolonieausbau sind Kontostände erforderlich.",
                        "أرصدة المحفظة مطلوبة لترقية المستعمرة.");
                    return true;
                case "invalid_wallet":
                    message = PickLang(lang,
                        "Invalid wallet values.",
                        "Valores da carteira inválidos.",
                        "Valores da carteira inválidos.",
                        "钱包数值无效。",
                        "Valeurs du portefeuille invalides.",
                        "Ungültige Kontostandswerte.",
                        "قيم المحفظة غير صالحة.");
                    return true;
                case "cannot_afford":
                    message = PickLang(lang,
                        "Insufficient resources to upgrade the colony.",
                        "Recursos insuficientes para evoluir a colônia.",
                        "Recursos insuficientes para melhorar a colónia.",
                        "资源不足，无法升级殖民地。",
                        "Ressources insuffisantes pour améliorer la colonie.",
                        "Nicht genug Ressourcen für den Kolonieausbau.",
                        "الموارد غير كافية لترقية المستعمرة.");
                    return true;
                case "colony_level_too_low":
                    message = PickLang(lang,
                        "Colony level is too low for this action.",
                        "Nível da colônia insuficiente para esta ação.",
                        "Nível da colónia insuficiente para esta ação.",
                        "殖民地等级不足，无法执行此操作。",
                        "Le niveau de la colonie est trop bas pour cette action.",
                        "Die Koloniestufe ist zu niedrig für diese Aktion.",
                        "مستوى المستعمرة منخفض جداً لهذا الإجراء.");
                    return true;
                case "siege_already_active":
                    message = PickLang(lang,
                        "A siege is already active on this planet.",
                        "Já existe um cerco ativo neste planeta.",
                        "Já existe um cerco ativo neste planeta.",
                        "该星球当前已存在活跃围城。",
                        "Un siège est déjà actif sur cette planète.",
                        "Auf diesem Planeten läuft bereits eine Belagerung.",
                        "يوجد حصار نشط بالفعل على هذا الكوكب.");
                    return true;
                case "siege_not_active":
                    message = PickLang(lang,
                        "There is no active siege on this planet.",
                        "Não há cerco ativo neste planeta.",
                        "Não há cerco ativo neste planeta.",
                        "此星球当前没有活跃围城。",
                        "Il n'y a aucun siège actif sur cette planète.",
                        "Auf diesem Planeten läuft keine aktive Belagerung.",
                        "لا يوجد حصار نشط على هذا الكوكب.");
                    return true;
                case "siege_cooldown":
                    message = PickLang(lang,
                        "Wait for cooldown before triggering another siege.",
                        "Aguarde o tempo de recarga antes de um novo cerco.",
                        "Aguarde o tempo de recarga antes de iniciar novo cerco.",
                        "请等待冷却时间结束后再触发新的围城。",
                        "Attendez la fin du délai avant de déclencher un nouveau siège.",
                        "Warten Sie die Abklingzeit vor einer neuen Belagerung ab.",
                        "انتظر انتهاء فترة التهدئة قبل بدء حصار جديد.");
                    return true;
                case "invalid_siege_duration":
                    message = PickLang(lang,
                        "Siege duration must be between 60 and 604800 seconds.",
                        "A duração do cerco deve estar entre 60 e 604800 segundos.",
                        "A duração do cerco deve estar entre 60 e 604800 segundos.",
                        "围城持续时间须在 60 至 604800 秒之间。",
                        "La durée du siège doit être comprise entre 60 et 604800 secondes.",
                        "Die Belagerungsdauer muss zwischen 60 und 604800 Sekunden liegen.",
                        "يجب أن تتراوح مدة الحصار بين 60 و604800 ثانية.");
                    return true;
                case "invalid_siege_strength":
                    message = PickLang(lang,
                        "Siege strength must be an integer between 1 and 5.",
                        "A força do cerco deve ser um número inteiro entre 1 e 5.",
                        "A força do cerco deve ser um número inteiro entre 1 e 5.",
                        "围城强度须为 1 至 5 之间的整数。",
                        "La force du siège doit être un entier entre 1 et 5.",
                        "Die Belagerungsstärke muss eine ganze Zahl zwischen 1 und 5 sein.",
                        "يجب أن تكون قوة الحصار عدداً صحيحاً بين 1 و5.");
                    return true;
                case "forbidden_internal_route":
                    message = PickLang(lang,
                        "This route is restricted to internal server services.",
                        "Esta rota é restrita a serviços internos do servidor.",
                        "Esta rota está restrita a serviços internos do servidor.",
                        "此接口仅限服务器内部服务调用。",
                        "Cette route est réservée aux services internes du serveur.",
                        "Diese Route ist internen Serverdiensten vorbehalten.",
                        "هذا المسار مقصور على خدمات الخادم الداخلية.");
                    return true;
                case "siege_forbidden":
                case "forbidden":
                    message = PickLang(lang,
                        "Conquest action is not permitted for this account.",
                        "Ação de conquista não permitida para esta conta.",
                        "Ação de conquista não permitida para esta conta.",
                        "此账号无权执行该征服操作。",
                        "Action de conquête non autorisée pour ce compte.",
                        "Eroberungsaktion ist für dieses Konto nicht zulässig.",
                        "إجراء الفتح غير مسموح به لهذا الحساب.");
                    return true;
                case "unauthorized":
                    message = PickLang(lang,
                        "Authentication required on the conquest server.",
                        "Autenticação obrigatória no servidor de conquista.",
                        "Autenticação obrigatória no servidor de conquista.",
                        "征服服务器需要身份验证。",
                        "Authentification requise sur le serveur de conquête.",
                        "Authentifizierung auf dem Eroberungsserver erforderlich.",
                        "المصادقة مطلوبة على خادم الفتح.");
                    return true;
                case "rate_limited":
                    message = PickLang(lang,
                        "Too many conquest requests. Please wait a moment.",
                        "Muitas requisições de conquista. Aguarde alguns segundos.",
                        "Demasiados pedidos de conquista. Aguarde alguns segundos.",
                        "征服请求过于频繁，请稍候。",
                        "Trop de requêtes de conquête. Veuillez patienter.",
                        "Zu viele Eroberungsanfragen. Bitte kurz warten.",
                        "طلبات فتح كثيرة جداً. يرجى الانتظار قليلاً.");
                    return true;
                case "account_mismatch":
                    message = PickLang(lang,
                        "Specified account does not match the authenticated session.",
                        "A conta informada não corresponde à sessão autenticada.",
                        "A conta indicada não corresponde à sessão autenticada.",
                        "指定账号与当前登录会话不匹配。",
                        "Le compte indiqué ne correspond pas à la session authentifiée.",
                        "Das angegebene Konto stimmt nicht mit der Sitzung überein.",
                        "الحساب المحدد لا يتطابق مع الجلسة المصادق عليها.");
                    return true;
                case "method_not_allowed":
                    message = PickLang(lang,
                        "HTTP method not allowed for this conquest route.",
                        "Método HTTP não permitido para esta rota de conquista.",
                        "Método HTTP não permitido para esta rota de conquista.",
                        "此征服接口不支持该 HTTP 方法。",
                        "Méthode HTTP non autorisée pour cette route de conquête.",
                        "HTTP-Methode für diese Eroberungsroute nicht zulässig.",
                        "طريقة HTTP غير مسموح بها لهذا المسار.");
                    return true;
                case "not_found":
                    message = PickLang(lang,
                        "Conquest route not found.",
                        "Rota de conquista não encontrada.",
                        "Rota de conquista não encontrada.",
                        "未找到该征服接口路径。",
                        "Route de conquête introuvable.",
                        "Eroberungsroute nicht gefunden.",
                        "مسار الفتح غير موجود.");
                    return true;
                case "bad_request":
                    message = PickLang(lang,
                        "Invalid request sent to the conquest server.",
                        "Requisição inválida enviada ao servidor de conquista.",
                        "Pedido inválido enviado ao servidor de conquista.",
                        "发送到征服服务器的请求无效。",
                        "Requête invalide envoyée au serveur de conquête.",
                        "Ungültige Anfrage an den Eroberungsserver gesendet.",
                        "تم إرسال طلب غير صالح إلى خادم الفتح.");
                    return true;
                case "invalid_payload":
                    message = PickLang(lang,
                        "Payload sent to the conquest server is invalid.",
                        "Dados enviados ao servidor de conquista são inválidos.",
                        "Os dados enviados ao servidor de conquista são inválidos.",
                        "发送到征服服务器的数据无效。",
                        "Les données envoyées au serveur de conquête sont invalides.",
                        "Die an den Eroberungsserver gesendeten Daten sind ungültig.",
                        "البيانات المرسلة إلى خادم الفتح غير صالحة.");
                    return true;
                case "payload_too_large":
                    message = PickLang(lang,
                        "Request payload exceeds the allowed limit.",
                        "Dados enviados excedem o limite permitido.",
                        "Os dados enviados excedem o limite permitido.",
                        "请求数据超出允许上限。",
                        "La taille des données dépasse la limite autorisée.",
                        "Die Anfragedaten überschreiten das zulässige Limit.",
                        "البيانات المرسلة تتجاوز الحد المسموح به.");
                    return true;
                case "invalid_siege_params":
                    message = PickLang(lang,
                        "Invalid siege parameters.",
                        "Parâmetros de cerco inválidos.",
                        "Parâmetros de cerco inválidos.",
                        "围城参数无效。",
                        "Paramètres de siège invalides.",
                        "Ungültige Belagerungsparameter.",
                        "معلمات الحصار غير صالحة.");
                    return true;
                case "internal_error":
                    message = PickLang(lang,
                        "Internal error on the conquest server.",
                        "Erro interno no servidor de conquista.",
                        "Erro interno no servidor de conquista.",
                        "征服服务器内部错误。",
                        "Erreur interne sur le serveur de conquête.",
                        "Interner Fehler auf dem Eroberungsserver.",
                        "خطأ داخلي في خادم الفتح.");
                    return true;
                case "no_response":
                    message = PickLang(lang,
                        "No response from the conquest server.",
                        "Sem resposta do servidor de conquista.",
                        "Sem resposta do servidor de conquista.",
                        "征服服务器无响应。",
                        "Aucune réponse du serveur de conquête.",
                        "Keine Antwort vom Eroberungsserver.",
                        "لا توجد استجابة من خادم الفتح.");
                    return true;
                case "network_error":
                    message = PickLang(lang,
                        "No network response from the conquest server.",
                        "Sem resposta de rede do servidor de conquista.",
                        "Sem resposta de rede do servidor de conquista.",
                        "无法通过网络连接到征服服务器。",
                        "Aucune réponse réseau du serveur de conquête.",
                        "Keine Netzwerkantwort vom Eroberungsserver.",
                        "لا توجد استجابة شبكة من خادم الفتح.");
                    return true;
                case "invalid_json":
                    message = httpStatus > 0
                        ? PickLang(lang,
                            $"Invalid server response (HTTP {httpStatus}).",
                            $"Resposta inválida do servidor (HTTP {httpStatus}).",
                            $"Resposta inválida do servidor (HTTP {httpStatus}).",
                            $"服务器响应无效 (HTTP {httpStatus})。",
                            $"Réponse serveur invalide (HTTP {httpStatus}).",
                            $"Ungültige Serverantwort (HTTP {httpStatus}).",
                            $"استجابة غير صالحة من الخادم (HTTP {httpStatus}).")
                        : PickLang(lang,
                            "Invalid response from the conquest server.",
                            "Resposta inválida do servidor de conquista.",
                            "Resposta inválida do servidor de conquista.",
                            "征服服务器响应无效。",
                            "Réponse invalide du serveur de conquête.",
                            "Ungültige Antwort vom Eroberungsserver.",
                            "استجابة غير صالحة من خادم الفتح.");
                    return true;
                case "invalid_request":
                    message = PickLang(lang,
                        "Invalid HTTP configuration for conquest request.",
                        "Configuração HTTP inválida para requisição de conquista.",
                        "Configuração HTTP inválida para o pedido de conquista.",
                        "征服请求的 HTTP 配置无效。",
                        "Configuration HTTP invalide pour la requête de conquête.",
                        "Ungültige HTTP-Konfiguration für die Eroberungsanfrage.",
                        "إعداد HTTP غير صالح لطلب الفتح.");
                    return true;
                case "request_exception":
                    message = PickLang(lang,
                        "Failed to send conquest request.",
                        "Falha ao enviar requisição de conquista.",
                        "Falha ao enviar o pedido de conquista.",
                        "发送征服请求失败。",
                        "Échec de l'envoi de la requête de conquête.",
                        "Eroberungsanfrage konnte nicht gesendet werden.",
                        "تعذر إرسال طلب الفتح.");
                    return true;
                case "request_failed":
                    message = PickLang(lang,
                        "Conquest operation failed.",
                        "Falha na operação de conquista.",
                        "Falha na operação de conquista.",
                        "征服操作失败。",
                        "Échec de l'opération de conquête.",
                        "Eroberungsvorgang fehlgeschlagen.",
                        "فشلت عملية الفتح.");
                    return true;
                case "http_error":
                    message = httpStatus > 0
                        ? PickLang(lang,
                            $"HTTP {httpStatus} error on the conquest server.",
                            $"Erro HTTP {httpStatus} no servidor de conquista.",
                            $"Erro HTTP {httpStatus} no servidor de conquista.",
                            $"征服服务器返回 HTTP {httpStatus} 错误。",
                            $"Erreur HTTP {httpStatus} sur le serveur de conquête.",
                            $"HTTP-Fehler {httpStatus} auf dem Eroberungsserver.",
                            $"خطأ HTTP {httpStatus} في خادم الفتح.")
                        : PickLang(lang,
                            "Error on the conquest server.",
                            "Erro no servidor de conquista.",
                            "Erro no servidor de conquista.",
                            "征服服务器发生错误。",
                            "Erreur sur le serveur de conquête.",
                            "Fehler auf dem Eroberungsserver.",
                            "حدث خطأ في خادم الفتح.");
                    return true;
                case "upgrade_in_progress":
                    message = PickLang(lang,
                        "A colony upgrade is already in progress on this planet.",
                        "Já existe uma evolução de colônia em andamento neste planeta.",
                        "Já existe uma evolução de colónia em curso neste planeta.",
                        "该星球已有殖民地升级正在进行中。",
                        "Une amélioration de colonie est déjà en cours sur cette planète.",
                        "Auf diesem Planeten läuft bereits eine Kolonieverbesserung.",
                        "توجد ترقية مستعمرة قيد التنفيذ بالفعل على هذا الكوكب.");
                    return true;
                case "no_upgrade_in_progress":
                    message = PickLang(lang,
                        "There is no colony upgrade in progress to cancel.",
                        "Não há evolução de colônia em andamento para cancelar.",
                        "Não há evolução de colónia em curso para cancelar.",
                        "当前没有可取消的殖民地升级。",
                        "Aucune amélioration de colonie en cours à annuler.",
                        "Es läuft keine Kolonieverbesserung zum Abbrechen.",
                        "لا توجد ترقية مستعمرة قيد التنفيذ لإلغائها.");
                    return true;
                case "invalid_body":
                    message = PickLang(lang,
                        "Invalid request body sent to the conquest server.",
                        "Corpo da requisição inválido enviado ao servidor de conquista.",
                        "Corpo do pedido inválido enviado ao servidor de conquista.",
                        "发送到征服服务器的请求正文无效。",
                        "Corps de requête invalide envoyé au serveur de conquête.",
                        "Ungültiger Anfragetext an den Eroberungsserver gesendet.",
                        "محتوى الطلب المرسل إلى خادم الفتح غير صالح.");
                    return true;
                default:
                    message = null;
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

        private static bool IsResetRoute(string route)
        {
            if (string.IsNullOrWhiteSpace(route)) return false;
            return route.Trim().StartsWith(ResetRoute, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsCollectTributesRoute(string route)
        {
            if (string.IsNullOrWhiteSpace(route)) return false;
            return route.Trim().StartsWith(CollectTributesRoute, StringComparison.OrdinalIgnoreCase);
        }

        private static int ResolveAccountResetEpoch(Dictionary<string, List<long>> resetTimestampsByAccount, string accountId, long createdAtUtcMs)
        {
            if (resetTimestampsByAccount == null || string.IsNullOrEmpty(accountId))
                return 0;
            if (!resetTimestampsByAccount.TryGetValue(accountId, out var list) || list == null || list.Count == 0)
                return 0;
            int epoch = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] < createdAtUtcMs)
                    epoch++;
                else
                    break;
            }
            return epoch;
        }

        private sealed class PendingDependencyState
        {
            private readonly Dictionary<string, int> _blockedKeyPrios = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, int> _minBlockedEpochByAccount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, int> _minBlockedNonResetEpochByAccount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, int> _minBlockedResetEpochByAccount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, int> _minCollectAllBlockedPrioByAccountEpoch = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            public void MarkBlocked(string accountId, string planetId, string route, int epoch)
            {
                string acc = (accountId ?? string.Empty).Trim().ToLowerInvariant();
                int prio = ResolvePendingRoutePriority(route);
                bool isReset = IsResetRoute(route);
                string depKey = BuildDependencyKey(acc, planetId, route);

                if (!string.IsNullOrEmpty(acc))
                {
                    SetMin(_minBlockedEpochByAccount, acc, epoch);
                    if (isReset)
                        SetMin(_minBlockedResetEpochByAccount, acc, epoch);
                    else
                        SetMin(_minBlockedNonResetEpochByAccount, acc, epoch);

                    if (!isReset && prio <= 8)
                    {
                        string accEpochKey = acc + "|" + epoch;
                        SetMin(_minCollectAllBlockedPrioByAccountEpoch, accEpochKey, prio);
                    }
                }

                if (!string.IsNullOrEmpty(depKey))
                {
                    string scopedKey = epoch + "|" + depKey;
                    SetMin(_blockedKeyPrios, scopedKey, prio);
                }
            }

            public bool IsBlocked(string accountId, string planetId, string route, int epoch)
            {
                string acc = (accountId ?? string.Empty).Trim().ToLowerInvariant();
                int prio = ResolvePendingRoutePriority(route);
                bool isReset = IsResetRoute(route);
                bool isCollectAll = IsCollectTributesRoute(route) && string.IsNullOrWhiteSpace(planetId);

                if (!string.IsNullOrEmpty(acc))
                {
                    if (_minBlockedEpochByAccount.TryGetValue(acc, out int minAnyEpoch) && epoch > minAnyEpoch)
                        return true;
                    if (isReset)
                    {
                        if (_minBlockedNonResetEpochByAccount.TryGetValue(acc, out int minNonResetEpoch) && epoch >= minNonResetEpoch)
                            return true;
                        if (_minBlockedResetEpochByAccount.TryGetValue(acc, out int minResetEpoch) && epoch >= minResetEpoch)
                            return true;
                    }
                    if (isCollectAll)
                    {
                        string accEpochKey = acc + "|" + epoch;
                        if (_minCollectAllBlockedPrioByAccountEpoch.TryGetValue(accEpochKey, out int minPrioForAll) && prio >= minPrioForAll)
                            return true;
                    }
                    string collectAllKey = epoch + "|" + acc + "|__all__";
                    if (_blockedKeyPrios.TryGetValue(collectAllKey, out int blockedAllPrio) && prio >= blockedAllPrio)
                        return true;
                }

                string depKey = BuildDependencyKey(acc, planetId, route);
                if (!string.IsNullOrEmpty(depKey))
                {
                    string scopedKey = epoch + "|" + depKey;
                    if (_blockedKeyPrios.TryGetValue(scopedKey, out int blockedPrio) && prio >= blockedPrio)
                        return true;
                }
                return false;
            }

            private static void SetMin(Dictionary<string, int> map, string key, int value)
            {
                if (!map.TryGetValue(key, out int existing) || value < existing)
                    map[key] = value;
            }
        }

        private static int ResolvePendingRoutePriority(string route)
        {
            if (string.IsNullOrWhiteSpace(route)) return 10;
            string r = route.Trim();
            if (r.StartsWith(ClearOrbitRoute, StringComparison.OrdinalIgnoreCase)) return 0;
            if (r.StartsWith(StartBattleRoute, StringComparison.OrdinalIgnoreCase)) return 1;
            if (r.StartsWith(ReportBattleRoute, StringComparison.OrdinalIgnoreCase)) return 2;
            if (r.StartsWith(FoundColonyRoute, StringComparison.OrdinalIgnoreCase)) return 3;
            if (r.StartsWith(TriggerSiegeRoute, StringComparison.OrdinalIgnoreCase)) return 4;
            if (r.StartsWith(StartSiegeBattleRoute, StringComparison.OrdinalIgnoreCase)) return 5;
            if (r.StartsWith(ResolveSiegeRoute, StringComparison.OrdinalIgnoreCase)) return 6;
            if (r.StartsWith(UpgradeColonyRoute, StringComparison.OrdinalIgnoreCase)) return 7;
            if (r.StartsWith(CancelColonyUpgradeRoute, StringComparison.OrdinalIgnoreCase)) return 7;
            if (r.StartsWith(CollectTributesRoute, StringComparison.OrdinalIgnoreCase)) return 8;
            if (r.StartsWith(ResetRoute, StringComparison.OrdinalIgnoreCase)) return 9;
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

        private static string BuildDependencyKey(string accountId, string planetId, string route = null)
        {
            string acc = (accountId ?? string.Empty).Trim().ToLowerInvariant();
            if (IsResetRoute(route))
                return acc + "|*";
            if (string.IsNullOrWhiteSpace(planetId))
                return IsCollectTributesRoute(route) ? (acc + "|__all__") : string.Empty;
            string pl = planetId.Trim().ToLowerInvariant();
            return acc + "|" + pl;
        }

        private static void MarkBlockedDependency(Dictionary<string, int> blockedMap, string depKey, int priority)
        {
            if (string.IsNullOrEmpty(depKey))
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

            if (dto is ConquestStateResponseDto st)
            {
                st.HasServerState = InspectTopLevelJsonField(rawJson, "state") == JsonFieldPresence.NonNull;
                if (!st.HasServerState)
                    st.state = null;
            }
            else if (dto is ConquestClearOrbitResponseDto co)
            {
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    co.record = null;
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    co.state = null;
            }
            else if (dto is ConquestStartBattleResponseDto sb)
            {
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    sb.record = null;
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    sb.state = null;
            }
            else if (dto is ConquestReportBattleResponseDto rb)
            {
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    rb.record = null;
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    rb.state = null;
                if (InspectTopLevelJsonField(rawJson, "rewards") != JsonFieldPresence.NonNull)
                    rb.rewards = new ConquestRewardsDto();
                if (InspectTopLevelJsonField(rawJson, "loot") != JsonFieldPresence.NonNull)
                    rb.loot = null;
            }
            else if (dto is ConquestFoundColonyResponseDto fc)
            {
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    fc.record = null;
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    fc.state = null;
                if (InspectTopLevelJsonField(rawJson, "rewards") != JsonFieldPresence.NonNull)
                    fc.rewards = new ConquestRewardsDto();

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
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    uc.record = null;
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    uc.state = null;
                if (InspectTopLevelJsonField(rawJson, "newWallet") != JsonFieldPresence.NonNull)
                    uc.newWallet = null;
                if (InspectTopLevelJsonField(rawJson, "cost") != JsonFieldPresence.NonNull)
                    uc.cost = new ConquestCostDto();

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
            else if (dto is ConquestCancelColonyUpgradeApiResponseDto cc)
            {
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    cc.record = null;
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    cc.state = null;
                if (InspectTopLevelJsonField(rawJson, "newWallet") != JsonFieldPresence.NonNull)
                    cc.newWallet = null;
                if (InspectTopLevelJsonField(rawJson, "refund") != JsonFieldPresence.NonNull)
                    cc.refund = new ConquestCostDto();
            }
            else if (dto is ConquestCollectTributesResponseDto ct)
            {
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    ct.state = null;
                if (InspectTopLevelJsonField(rawJson, "collected") != JsonFieldPresence.NonNull)
                    ct.collected = new ConquestCollectedTributesDto();
            }
            else if (dto is ConquestTriggerSiegeResponseDto ts)
            {
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    ts.state = null;
            }
            else if (dto is ConquestResolveSiegeResponseDto rs)
            {
                if (InspectTopLevelJsonField(rawJson, "record") != JsonFieldPresence.NonNull)
                    rs.record = null;
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    rs.state = null;
                if (InspectTopLevelJsonField(rawJson, "rewards") != JsonFieldPresence.NonNull)
                    rs.rewards = new ConquestRewardsDto();
                if (InspectTopLevelJsonField(rawJson, "loot") != JsonFieldPresence.NonNull)
                    rs.loot = null;
            }
            else if (dto is ConquestResetResponseDto rr)
            {
                if (InspectTopLevelJsonField(rawJson, "state") != JsonFieldPresence.NonNull)
                    rr.state = null;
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

        private VpsHttpRequest Req(
            string method,
            string path,
            string token,
            string jsonBody = null,
            Dictionary<string, string> headers = null)
        {
            return new VpsHttpRequest
            {
                Method = method,
                Url = _baseUrl + path,
                BearerToken = string.IsNullOrWhiteSpace(token) ? null : token.Trim(),
                JsonBody = jsonBody,
                Headers = headers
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
                case ConquestCancelColonyUpgradeApiResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestCollectTributesResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestTriggerSiegeResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestResolveSiegeResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
                case ConquestResetResponseDto r: ok = r.ok; code = r.code; error = r.error; return true;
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
                case ConquestCancelColonyUpgradeApiResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestCollectTributesResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestTriggerSiegeResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestResolveSiegeResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
                case ConquestResetResponseDto r: if (forceOkFalse) r.ok = false; r.code = code; r.error = error; break;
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
                errMsg = null;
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
                Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)}: Configuração HTTP inválida para requisição de conquista.");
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
                    string msg = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message;
                    Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} exceção (blocking): {msg}");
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
                string msg = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message;
                Debug.LogWarning($"[ConquestApi] {SafeEndpoint(req)} exceção (async): {msg}");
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

        private static string EscapeQueryValue(string value) =>
            Uri.EscapeDataString(string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim());
    }
}
