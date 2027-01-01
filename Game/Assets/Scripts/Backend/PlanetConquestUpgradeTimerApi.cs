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
    /// Shim retrocompatível fino sobre <see cref="PlanetConquestApiClient"/> para rotas e payloads
    /// de timer real-time de evolução de colônia (<c>GET /api/conquest/state</c>,
    /// <c>POST /api/conquest/upgrade-colony</c>, <c>POST /api/conquest/cancel-colony-upgrade</c>).
    /// Mantém todos os DTOs e assinaturas públicas existentes sem duplicar lógica HTTP/JSON/erros.
    /// </summary>
    public sealed class PlanetConquestUpgradeTimerApi
    {
        public const int DefaultTimeoutSeconds = PlanetConquestApiClient.DefaultTimeoutSeconds;
        public const string StateRoute = PlanetConquestApiClient.StateRoute;
        public const string UpgradeColonyRoute = PlanetConquestApiClient.UpgradeColonyRoute;
        public const string CancelColonyUpgradeRoute = PlanetConquestApiClient.CancelColonyUpgradeRoute;

        private readonly PlanetConquestApiClient _inner;

        public PlanetConquestUpgradeTimerApi()
            : this(BackendEndpointConfig.ResolveApiBaseUrl(), new UnityWebRequestVpsTransport())
        {
        }

        public PlanetConquestUpgradeTimerApi(string baseUrl, IVpsHttpTransport transport = null)
        {
            _inner = new PlanetConquestApiClient(baseUrl, transport);
        }

        public PlanetConquestUpgradeTimerApi(PlanetConquestApiClient sharedClient)
        {
            _inner = sharedClient ?? new PlanetConquestApiClient();
        }

        public string BaseUrl => _inner.BaseUrl;
        public IVpsHttpTransport Transport => _inner.Transport;

        public static string BuildStateRoute(string accountId) =>
            PlanetConquestApiClient.BuildStateRoute(accountId);

        public static string SerializeUpgradeColonyJson(ConquestUpgradeColonyBody body) =>
            PlanetConquestApiClient.SerializeUpgradeColonyJson(body);

        public static string SerializeCancelColonyUpgradeJson(ConquestCancelColonyUpgradeRequest body) =>
            PlanetConquestApiClient.SerializeCancelColonyUpgradeJson(
                body != null ? body.accountId : null,
                body != null ? body.planetId : null);

        public static ConquestPendingOpDto CreateCancelColonyUpgradePendingOp(
            string accountId,
            string planetId,
            string idempotencyKey = null,
            long? nowUtcMs = null) =>
            PlanetConquestApiClient.CreateCancelColonyUpgradePendingOp(accountId, planetId, idempotencyKey, nowUtcMs);

        public void GetStateWithTimers(
            string accountId,
            string token,
            bool blocking,
            Action<VpsResult<ConquestTimerStateResponseDto>> cb)
        {
            _inner.GetState(accountId, token, blocking, res =>
            {
                cb?.Invoke(MapStateResult(res));
            });
        }

        public void UpgradeColonyWithTimers(
            string token,
            string accountId,
            string planetId,
            ConquestWalletDto wallet,
            bool blocking,
            Action<VpsResult<ConquestTimerUpgradeColonyResponseDto>> cb)
        {
            _inner.UpgradeColony(token, accountId, planetId, wallet, blocking, res =>
            {
                cb?.Invoke(MapUpgradeResult(res));
            });
        }

        public void CancelColonyUpgrade(
            string token,
            string accountId,
            string planetId,
            bool blocking,
            Action<VpsResult<ConquestCancelColonyUpgradeResponseDto>> cb)
        {
            _inner.CancelColonyUpgrade(token, accountId, planetId, blocking, res =>
            {
                cb?.Invoke(MapCancelResult(res));
            });
        }

        public static string FormatTimerError(string code, string serverFallbackError = null, int httpStatus = 0) =>
            PlanetConquestApiClient.FormatLocalizedError(code, serverFallbackError, httpStatus);

        private static VpsResult<ConquestTimerStateResponseDto> MapStateResult(VpsResult<ConquestStateResponseDto> res)
        {
            if (res == null)
                return null;
            var mapped = new VpsResult<ConquestTimerStateResponseDto> { Status = res.Status };
            if (res.Body != null)
            {
                mapped.Body = new ConquestTimerStateResponseDto
                {
                    ok = res.Body.ok,
                    code = res.Body.code,
                    error = res.Body.error,
                    siegeExpired = res.Body.siegeExpired,
                    expiredSiegePlanetIds = res.Body.expiredSiegePlanetIds ?? new List<string>(),
                    state = res.Body.HasServerState ? MapStateDto(res.Body.state) : null
                };
            }
            return mapped;
        }

        private static VpsResult<ConquestTimerUpgradeColonyResponseDto> MapUpgradeResult(VpsResult<ConquestUpgradeColonyResponseDto> res)
        {
            if (res == null)
                return null;
            var mapped = new VpsResult<ConquestTimerUpgradeColonyResponseDto> { Status = res.Status };
            if (res.Body != null)
            {
                mapped.Body = new ConquestTimerUpgradeColonyResponseDto
                {
                    ok = res.Body.ok,
                    code = res.Body.code,
                    error = res.Body.error,
                    planetId = res.Body.planetId,
                    colonyLevel = res.Body.colonyLevel,
                    upgrading = res.Body.upgrading,
                    upgradingTargetLevel = res.Body.upgradingTargetLevel,
                    upgradeDurationSeconds = res.Body.upgradeDurationSeconds,
                    upgradeStartedAtIso = res.Body.upgradeStartedAtIso,
                    upgradeCompletesAtIso = res.Body.upgradeCompletesAtIso,
                    cost = res.Body.cost ?? new ConquestCostDto(),
                    nextUpgradeCost = res.Body.nextUpgradeCost,
                    hasNextUpgradeCost = res.Body.hasNextUpgradeCost,
                    newWallet = res.Body.newWallet,
                    record = MapRecordDto(res.Body.record),
                    state = MapStateDto(res.Body.state)
                };
            }
            return mapped;
        }

        private static VpsResult<ConquestCancelColonyUpgradeResponseDto> MapCancelResult(VpsResult<ConquestCancelColonyUpgradeApiResponseDto> res)
        {
            if (res == null)
                return null;
            var mapped = new VpsResult<ConquestCancelColonyUpgradeResponseDto> { Status = res.Status };
            if (res.Body != null)
            {
                mapped.Body = new ConquestCancelColonyUpgradeResponseDto
                {
                    ok = res.Body.ok,
                    code = res.Body.code,
                    error = res.Body.error,
                    planetId = res.Body.planetId,
                    canceledTargetLevel = res.Body.canceledTargetLevel,
                    refund = res.Body.refund ?? new ConquestCostDto(),
                    newWallet = res.Body.newWallet,
                    record = MapRecordDto(res.Body.record),
                    state = MapStateDto(res.Body.state)
                };
            }
            return mapped;
        }

        private static ConquestTimerRecordDto MapRecordDto(ConquestRecordDto r)
        {
            if (r == null)
                return null;
            return new ConquestTimerRecordDto
            {
                planetId = r.planetId,
                planetName = r.planetName,
                rarity = r.rarity,
                biome = r.biome,
                isSecret = r.isSecret,
                isOrigin = r.isOrigin,
                supportsRts = r.supportsRts,
                dangerLevel = r.dangerLevel,
                requiredMinLevel = r.requiredMinLevel,
                stage = r.stage,
                orbitCleared = r.orbitCleared,
                groundBattleWon = r.groundBattleWon,
                groundBattlesWonCount = r.groundBattlesWonCount,
                mothershipLanded = r.mothershipLanded,
                landingTileX = r.landingTileX,
                landingTileZ = r.landingTileZ,
                conqueredOrder = r.conqueredOrder,
                conqueredTimestampIso = r.conqueredTimestampIso,
                colonyLevel = r.colonyLevel,
                upgrading = r.upgrading,
                upgradingTargetLevel = r.upgradingTargetLevel,
                upgradeStartedAtIso = r.upgradeStartedAtIso,
                upgradeCompletesAtIso = r.upgradeCompletesAtIso,
                upgradeTotalSeconds = r.upgradeTotalSeconds,
                upgradeRemainingSeconds = r.upgradeRemainingSeconds,
                upgradeProgress01 = r.upgradeProgress01,
                productionLastCollectedMs = r.productionLastCollectedMs,
                lastCollectedAt = r.lastCollectedAt,
                lastCollectedAtMs = r.lastCollectedAtMs,
                pendingSovereigns = r.pendingSovereigns,
                pendingMetals = r.pendingMetals,
                pendingMinerals = r.pendingMinerals,
                pendingOrganic = r.pendingOrganic,
                pendingCycles = r.pendingCycles,
                accumulatedSovereigns = r.accumulatedSovereigns,
                accumulatedMetals = r.accumulatedMetals,
                accumulatedMinerals = r.accumulatedMinerals,
                accumulatedOrganic = r.accumulatedOrganic,
                siegeActive = r.siegeActive,
                siegeStrength = r.siegeStrength,
                siegeStartedAtIso = r.siegeStartedAtIso,
                siegeExpiresAtIso = r.siegeExpiresAtIso,
                siegeLastResolvedAtIso = r.siegeLastResolvedAtIso,
                siege_last_resolved_at_iso = r.siege_last_resolved_at_iso,
                totalBattlesFought = r.totalBattlesFought,
                totalCreepsKilled = r.totalCreepsKilled,
                totalGeneralsDefeated = r.totalGeneralsDefeated,
                updatedAt = r.updatedAt
            };
        }

        private static ConquestTimerStateDto MapStateDto(ConquestStateDto s)
        {
            if (s == null)
                return null;
            var mapped = new ConquestTimerStateDto
            {
                firstBasePlanetId = s.firstBasePlanetId,
                totalConquered = s.totalConquered,
                galacticBonuses = s.galacticBonuses ?? new ConquestGalacticBonusesDto(),
                records = new List<ConquestTimerRecordDto>(),
                activeSieges = s.activeSieges ?? new List<ConquestSiegeDto>()
            };
            if (s.records != null)
            {
                for (int i = 0; i < s.records.Count; i++)
                {
                    var rec = MapRecordDto(s.records[i]);
                    if (rec != null)
                        mapped.records.Add(rec);
                }
            }
            return mapped;
        }
    }
}
