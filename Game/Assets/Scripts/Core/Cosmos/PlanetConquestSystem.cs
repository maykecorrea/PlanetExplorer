using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Etapas oficiais do ciclo de conquista planetária (fluxo novo, Dez/2026):
    /// Inexplorado -> Órbita Contestada (limpa no Voo Espacial 3D) -> Pronto para Pouso da Nave-Mãe
    /// (Gota d'Água -> QG) -> Conquistado (Colônia ativa; o jogador ergue a base no Modo Construção).
    /// O antigo passo "Purificar Terreno / Guardiões" (valor 2) foi aposentado: saves antigos nele
    /// migram para <see cref="ReadyForMothershipLanding"/> em <see cref="PlanetConquestManager.EnsureInitializedForGalaxy"/>.
    /// </summary>
    public enum PlanetConquestStage
    {
        Unexplored = 0,
        OrbitalContested = 1,
        ReadyForMothershipLanding = 3,
        Conquered = 4,
        /// <summary>Batalha de Conquista Planetária (Modo StarCraft: Base ANU vs Base Arconde).</summary>
        GroundConquestBattle = 5
    }

    [Serializable]
    public class PlanetConquestRecord
    {
        public string PlanetId;
        public PlanetConquestStage Stage = PlanetConquestStage.Unexplored;
        public bool OrbitCleared;
        public bool GroundBattleWon;
        public int GroundBattlesWonCount;
        public string DefendingArchonGeneralId;
        public bool MothershipLanded;
        public int LandingTileX = 9;
        public int LandingTileZ = -2;
        public int ConqueredOrder;
        public string ConqueredTimestampIso;

        // Economia passiva da colônia (ativa somente quando Stage == Conquered)
        public int ColonyLevel = 1;
        public float ProductionTimerSeconds;
        public int AccumulatedSovereigns;
        public int AccumulatedMetals;
        public int AccumulatedMinerals;
        public int AccumulatedOrganic;

        // Controle de cerco e telemetria hidratada do servidor
        public int SiegeStrength;
        public string SiegeExpiresAtIso = "";
        public string SiegeLastResolvedAtIso = "";
        public int TotalBattlesFought;
        public int TotalCreepsKilled;
        public int TotalGeneralsDefeated;

        // Timer persistente em tempo real (UTC) de evolução da colônia
        public int UpgradingTargetLevel;
        public string UpgradeStartedAtIso = "";
        public string UpgradeCompletesAtIso = "";
        public float UpgradeTotalSeconds;
        public float UpgradeRemainingSeconds;

        public bool IsConquered => Stage == PlanetConquestStage.Conquered;
        public bool IsFirstBase => IsConquered && ConqueredOrder == 1;
        public int TotalPendingResources => AccumulatedMetals + AccumulatedMinerals + AccumulatedOrganic;
        public bool HasPendingTribute => AccumulatedSovereigns > 0 || TotalPendingResources > 0;
        public bool IsUpgrading => UpgradingTargetLevel > ColonyLevel;
        public float UpgradeProgress01 =>
            UpgradeTotalSeconds > 0f
            && !float.IsNaN(UpgradeTotalSeconds)
            && !float.IsInfinity(UpgradeTotalSeconds)
            && !float.IsNaN(UpgradeRemainingSeconds)
            && !float.IsInfinity(UpgradeRemainingSeconds)
                ? Math.Max(0f, Math.Min(1f, 1f - UpgradeRemainingSeconds / UpgradeTotalSeconds))
                : (IsUpgrading ? 0f : 1f);
    }

    [Serializable]
    public class ColonyFoundingReward
    {
        public string PlanetId;
        public string PlanetName;
        public bool IsFirstBase;
        public int ConqueredOrder;
        public int Sovereigns;
        public int Metals;
        public int Minerals;
        public int Organic;
        public int CrystalDust;
    }

    [Serializable]
    public class ColonyTributeSummary
    {
        public int PlanetsCollected;
        public int Sovereigns;
        public int Metals;
        public int Minerals;
        public int Organic;

        public bool HasAny => Sovereigns > 0 || Metals > 0 || Minerals > 0 || Organic > 0;
    }

    [Serializable]
    public class ColonySiegeAlert
    {
        public string PlanetId = "";
        public string PlanetName = "";
        public string SiegeId = "";
        public int ColonyLevel = 1;
        public int SiegeStrength = 1;
        public string AttackerGeneralId = "";
        public string TriggeredTimestampIso = "";
        public string ExpiresAtIso = "";
        public string SiegeLastResolvedAtIso = "";
        public float TributePenaltyFactor = PlanetConquestManager.SiegeTributeMultiplier;
        public PlanetRarity PlanetRarity = PlanetRarity.Common;
        public int PlanetDangerLevel = 1;
        public bool Active = true;
    }

    [Serializable]
    public sealed class ConquestServerRecordSnapshot
    {
        public string PlanetId = "";
        public int Stage;
        public bool OrbitCleared;
        public bool GroundBattleWon;
        public int GroundBattlesWonCount;
        public bool MothershipLanded;
        public int LandingTileX = 9;
        public int LandingTileZ = -2;
        public int ConqueredOrder;
        public string ConqueredTimestampIso = "";
        public int ColonyLevel = 1;
        public int PendingSovereigns;
        public int PendingMetals;
        public int PendingMinerals;
        public int PendingOrganic;
        public int AccumulatedSovereigns;
        public int AccumulatedMetals;
        public int AccumulatedMinerals;
        public int AccumulatedOrganic;
        public bool SiegeActive;
        public int SiegeStrength;
        public string SiegeStartedAtIso = "";
        public string SiegeExpiresAtIso = "";
        public string SiegeLastResolvedAtIso = "";
        public int TotalBattlesFought;
        public int TotalCreepsKilled;
        public int TotalGeneralsDefeated;
        public bool Upgrading;
        public int UpgradingTargetLevel;
        public string UpgradeStartedAtIso = "";
        public string UpgradeCompletesAtIso = "";
        public float UpgradeTotalSeconds;
        public float UpgradeRemainingSeconds;
    }

    [Serializable]
    public sealed class ConquestServerSiegeSnapshot
    {
        public string PlanetId = "";
        public string PlanetName = "";
        public string SiegeId = "";
        public bool Active = true;
        public int ColonyLevel = 1;
        public int SiegeStrength = 1;
        public string StartedAtIso = "";
        public string ExpiresAtIso = "";
        public string SiegeLastResolvedAtIso = "";
    }

    [Serializable]
    public sealed class ConquestServerStateSnapshot
    {
        public string FirstBasePlanetId = "";
        public int TotalConquered;
        public List<ConquestServerRecordSnapshot> Records = new List<ConquestServerRecordSnapshot>();
        public List<ConquestServerSiegeSnapshot> ActiveSieges = new List<ConquestServerSiegeSnapshot>();
    }

    [Serializable]
    public class ColonySiegeReward
    {
        public string PlanetId = "";
        public string PlanetName = "";
        public int Sovereigns;
        public int CrystalDust;
        public int Metals;
        public int Minerals;
        public int Organic;
    }

    /// <summary>
    /// Formula unica oficial de recompensas de batalha de Conquista Planetaria.
    /// Espelha 1:1 <c>computeBattleRewards</c> em <c>Server/planet_conquest.mjs</c>.
    /// </summary>
    [Serializable]
    public struct ConquestBattleReward
    {
        public int Sovereigns;
        public int Metals;
        public int Minerals;
        public int Organic;
        public int CrystalDust;
    }

    [Serializable]
    public class GalacticConquestBonuses
    {
        public int ConqueredColonyCount;
        public float PassiveProductionMultiplier = 1f;
        public float PassiveProductionBonusPct;
        public float WarpFuelDiscountPct;
        public float WarpFuelCostMultiplier = 1f;
        public int InitialRtsSupplyBonus;
    }

    /// <summary>
    /// Gerenciador mestre da conquista de planetas e produção passiva das colônias.
    /// Linha oficial: F1 (Khar-Dûn) -> Nave-Mãe -> Órbita -> Conquista Planetária (Modo StarCraft) ->
    /// Pouso da Nave-Mãe & Modo Base (Terra Nova) -> Expansão Galáctica.
    /// </summary>
    [Serializable]
    public class PlanetConquestManager
    {
        public const string RecommendedFirstBasePlanetId = "planet_terra_verde";
        public const string Chapter01OriginPlanetId = "planet_khardun";
        public const float ProductionCycleSeconds = 60f;
        public const int MaxAccumulatedCycles = 12;
        public const int MaxColonyLevel = 5;
        public const float ColonyUpgradeCancelRefundRatio = 0.75f;
        public const int MinColonyLevelForSiege = 2;
        public const int DefaultSiegeDurationSeconds = 1800;
        public const int DefaultSiegeCooldownSeconds = 1800;
        public const float SiegeTributeMultiplier = 0.5f;
        public const float MaxDefenseSiegeMitigation = 0.60f;
        public const float PassiveProductionBonusPerColony = 0.04f;
        public const float WarpFuelDiscountPctPerColony = 5f;
        public const float MaxWarpFuelDiscountPct = 25f;
        public const int InitialRtsSupplyBonusPerColony = 2;

        public const float DefaultTerraNovaMineralsPerHour = 120f;
        public const float DefaultTerraNovaOrganicPerHour = 80f;

        public const float RepeatSkirmishRewardFactor = 0.20f;
        public const int RepeatSkirmishMaxSovereigns = 150;
        public const int RepeatSkirmishMaxCrystalDust = 25;
        public const int RepeatSkirmishMaxMetals = 12;
        public const int RepeatSkirmishMaxMinerals = 12;
        public const int RepeatSkirmishMaxOrganic = 10;

        public List<PlanetConquestRecord> Records = new List<PlanetConquestRecord>();
        public List<ColonySiegeAlert> ActiveSieges = new List<ColonySiegeAlert>();
        public string ActiveConquestPlanetId = "";
        public string FirstBasePlanetId = "";

        // Renda passiva persistente pós-conquista de Terra Nova (Minerais + Matéria Orgânica por hora de jogo)
        public bool TerraNovaConquered;
        public float TerraNovaMineralsPerHour = DefaultTerraNovaMineralsPerHour;
        public float TerraNovaOrganicPerHour = DefaultTerraNovaOrganicPerHour;
        public double TerraNovaPassivePlaytimeSeconds;
        public float TerraNovaMineralsFractionalAccrual;
        public float TerraNovaOrganicFractionalAccrual;
        public int TerraNovaTotalPassiveMineralsCredited;
        public int TerraNovaTotalPassiveOrganicCredited;
        public string TerraNovaLastAccrualTimestampIso = "";

        /// <summary>
        /// Guarda interna (não serializada) marcada por <see cref="TickColonyProduction"/> quando o mesmo tick
        /// já processou ciclos de produção da colônia de Terra Nova, evitando renda passiva duplicada.
        /// </summary>
        [NonSerialized]
        public bool LastTickCoveredTerraNovaColony;

        /// <summary>IDs das colônias que concluíram upgrade no último <see cref="TickColonyProduction"/> ou catch-up.</summary>
        [NonSerialized]
        public List<string> LastCompletedUpgradePlanetIds = new List<string>();

        /// <summary>Disparado quando uma colônia conclui upgrade em tempo real (planetId, newColonyLevel).</summary>
        [field: NonSerialized]
        public event Action<string, int> OnColonyUpgradeCompleted;

        [NonSerialized]
        private StarGalaxySystem _lastGalaxy;

        public bool IsTerraNovaColonyProductionActive =>
            TerraNovaConquered && IsPlanetConquered(RecommendedFirstBasePlanetId);

        /// <summary>
        /// Indica se o tutorial da Batalha de Conquista RTS de Terra Nova já foi concluído/pulado nesta campanha.
        /// Campo público (e não auto-property) para persistir via Unity JsonUtility no SaveRepository
        /// (PlanetDiscover.Core tem noEngineReferences: true).
        /// </summary>
        public bool TerraNovaRtsTutorialCompleted;

        public void MarkTerraNovaRtsTutorialCompleted() => TerraNovaRtsTutorialCompleted = true;

        public int TotalConqueredCount
        {
            get
            {
                int count = 0;
                if (Records == null) return 0;
                for (int i = 0; i < Records.Count; i++)
                {
                    if (Records[i] != null && Records[i].IsConquered) count++;
                }
                return count;
            }
        }

        public bool HasFirstBase => !string.IsNullOrEmpty(FirstBasePlanetId) || TotalConqueredCount > 0;

        public void EnsureInitializedForGalaxy(StarGalaxySystem galaxy)
        {
            if (Records == null) Records = new List<PlanetConquestRecord>();
            if (ActiveSieges == null) ActiveSieges = new List<ColonySiegeAlert>();
            if (galaxy != null) _lastGalaxy = galaxy;
            if (galaxy == null || galaxy.Planets == null) return;

            for (int i = 0; i < galaxy.Planets.Count; i++)
            {
                var p = galaxy.Planets[i];
                if (p == null || string.IsNullOrWhiteSpace(p.PlanetId)) continue;
                GetOrCreateRecord(p);
            }
            MigrateRetiredGuardianStage();
            if (IsPlanetConquered(RecommendedFirstBasePlanetId))
                TerraNovaConquered = true;
            if (TerraNovaMineralsPerHour <= 0f) TerraNovaMineralsPerHour = DefaultTerraNovaMineralsPerHour;
            if (TerraNovaOrganicPerHour <= 0f) TerraNovaOrganicPerHour = DefaultTerraNovaOrganicPerHour;
        }

        /// <summary>Valor numérico do antigo passo "Purificar Terreno / Guardiões" (aposentado).</summary>
        public const int RetiredGuardianStageValue = 2;

        /// <summary>Saves antigos parados no passo aposentado dos Guardiões vão direto ao pouso da Nave-Mãe.</summary>
        public void MigrateRetiredGuardianStage()
        {
            if (Records == null) return;
            for (int i = 0; i < Records.Count; i++)
            {
                var r = Records[i];
                if (r != null && (int)r.Stage == RetiredGuardianStageValue)
                {
                    r.OrbitCleared = true;
                    r.Stage = PlanetConquestStage.ReadyForMothershipLanding;
                }
            }
        }

        public void ResetForNewCampaign(StarGalaxySystem galaxy)
        {
            Records = new List<PlanetConquestRecord>();
            ActiveSieges = new List<ColonySiegeAlert>();
            ActiveConquestPlanetId = "";
            FirstBasePlanetId = "";
            TerraNovaConquered = false;
            TerraNovaRtsTutorialCompleted = false;
            TerraNovaMineralsPerHour = DefaultTerraNovaMineralsPerHour;
            TerraNovaOrganicPerHour = DefaultTerraNovaOrganicPerHour;
            TerraNovaPassivePlaytimeSeconds = 0d;
            TerraNovaMineralsFractionalAccrual = 0f;
            TerraNovaOrganicFractionalAccrual = 0f;
            TerraNovaTotalPassiveMineralsCredited = 0;
            TerraNovaTotalPassiveOrganicCredited = 0;
            TerraNovaLastAccrualTimestampIso = "";
            LastTickCoveredTerraNovaColony = false;
            if (LastCompletedUpgradePlanetIds == null)
                LastCompletedUpgradePlanetIds = new List<string>();
            else
                LastCompletedUpgradePlanetIds.Clear();
            _lastGalaxy = galaxy;
            EnsureInitializedForGalaxy(galaxy);
        }

        public PlanetConquestRecord GetRecord(string planetId)
        {
            if (Records == null || string.IsNullOrWhiteSpace(planetId)) return null;
            for (int i = 0; i < Records.Count; i++)
            {
                var rec = Records[i];
                if (rec != null && string.Equals(rec.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    return rec;
            }
            return null;
        }

        private static bool IsOriginKharDun(string planetId)
        {
            return !string.IsNullOrWhiteSpace(planetId)
                && string.Equals(planetId.Trim(), Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsBlockedBySecretNonRtsSpec(string planetId)
        {
            return TerraNovaOrbitalEntryRules.IsSecretPlanetAetherId(planetId)
                || (!string.IsNullOrWhiteSpace(planetId)
                    && SecretPlanetSceneCatalog.TryGetByPlanetId(planetId.Trim(), out var spec)
                    && !spec.SupportsPlanetaryConquestRts);
        }

        private static string ResolvePrimaryDefendingGeneralId(PlanetNode planet)
        {
            if (planet == null || string.IsNullOrWhiteSpace(planet.PlanetId)) return "";
            if (string.Equals(planet.PlanetId, Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase)) return "";
            if (IsBlockedBySecretNonRtsSpec(planet.PlanetId)) return "";
            var generals = SquadConquestCatalog.GetDefendingGeneralsForPlanet(planet.PlanetId, Math.Max(1, planet.DangerLevel));
            return (generals != null && generals.Count > 0 && generals[0] != null)
                ? (generals[0].GeneralId ?? "")
                : "";
        }

        public PlanetConquestRecord GetOrCreateRecord(PlanetNode planet)
        {
            if (planet == null || string.IsNullOrWhiteSpace(planet.PlanetId)) return null;
            var existing = GetRecord(planet.PlanetId);
            if (existing != null)
            {
                if (string.IsNullOrEmpty(existing.DefendingArchonGeneralId))
                    existing.DefendingArchonGeneralId = ResolvePrimaryDefendingGeneralId(planet);
                return existing;
            }

            bool isOriginKharDun = string.Equals(planet.PlanetId, Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase);
            bool isRecommendedFirstBase = string.Equals(planet.PlanetId, RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);

            // Terra Nova: a órbita só é dada como limpa pelo bloqueio real do Voo Espacial 3D (TerraNovaOrbitalEntryRules).
            bool orbitCleared = !isRecommendedFirstBase && (isOriginKharDun || planet.OrbitalDefenseCleared || !planet.IsColonized);

            PlanetConquestStage initialStage;
            if (isOriginKharDun)
                initialStage = PlanetConquestStage.Unexplored;
            else
                initialStage = orbitCleared ? PlanetConquestStage.ReadyForMothershipLanding : PlanetConquestStage.OrbitalContested;

            var rec = new PlanetConquestRecord
            {
                PlanetId = planet.PlanetId,
                Stage = initialStage,
                OrbitCleared = orbitCleared,
                GroundBattleWon = false,
                DefendingArchonGeneralId = ResolvePrimaryDefendingGeneralId(planet),
                MothershipLanded = false,
                LandingTileX = 9,
                LandingTileZ = -2,
                ConqueredOrder = 0,
                ColonyLevel = 1
            };
            if (Records == null) Records = new List<PlanetConquestRecord>();
            Records.Add(rec);
            return rec;
        }

        public bool IsPlanetConquered(string planetId)
        {
            var rec = GetRecord(planetId);
            return rec != null && rec.IsConquered;
        }

        /// <summary>
        /// Sincroniza conquistas registradas externamente (ex.: saves antigos ou chamadas diretas de MarkPlanetConquered).
        /// </summary>
        public void SyncExternalConqueredPlanet(string planetId, StarGalaxySystem galaxy)
            => SyncExternalConqueredPlanetCore(planetId, galaxy, heroLevel: null, devOverride: false);

        /// <summary>
        /// Sincroniza conquista externa validando também o nível mínimo exigido pelo planeta (<see cref="PlanetNode.RequiredMinLevel"/>).
        /// </summary>
        public void SyncExternalConqueredPlanet(string planetId, StarGalaxySystem galaxy, int heroLevel, bool devOverride = false)
            => SyncExternalConqueredPlanetCore(planetId, galaxy, heroLevel, devOverride);

        private void SyncExternalConqueredPlanetCore(string planetId, StarGalaxySystem galaxy, int? heroLevel, bool devOverride)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return;
            string cleanId = planetId.Trim();
            if (IsOriginKharDun(cleanId) || IsBlockedBySecretNonRtsSpec(cleanId)) return;

            if (galaxy != null) _lastGalaxy = galaxy;
            var planet = galaxy != null ? galaxy.GetPlanetOrSecret(cleanId) : null;
            if (heroLevel.HasValue && !devOverride && planet != null && heroLevel.Value < planet.RequiredMinLevel)
                return;

            var rec = planet != null ? GetOrCreateRecord(planet) : GetRecord(cleanId);
            if (rec == null)
            {
                rec = new PlanetConquestRecord { PlanetId = cleanId };
                if (Records == null) Records = new List<PlanetConquestRecord>();
                Records.Add(rec);
            }

            if (!rec.IsConquered)
            {
                int nextOrder = GetNextConqueredOrder();
                rec.OrbitCleared = true;
                rec.GroundBattleWon = true;
                rec.MothershipLanded = true;
                rec.Stage = PlanetConquestStage.Conquered;
                rec.ConqueredOrder = nextOrder;
                if (string.IsNullOrEmpty(rec.ConqueredTimestampIso))
                    rec.ConqueredTimestampIso = DateTime.UtcNow.ToString("O");
            }

            if (string.IsNullOrEmpty(FirstBasePlanetId))
                FirstBasePlanetId = rec.PlanetId;
            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(rec.PlanetId))
                TerraNovaConquered = true;
        }

        private int GetNextConqueredOrder()
        {
            int maxExisting = 0;
            int count = 0;
            if (Records != null)
            {
                for (int i = 0; i < Records.Count; i++)
                {
                    var r = Records[i];
                    if (r == null || !r.IsConquered) continue;
                    count++;
                    if (r.ConqueredOrder > maxExisting)
                        maxExisting = r.ConqueredOrder;
                }
            }
            return Math.Max(maxExisting, count) + 1;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static DateTime NormalizeUtc(DateTime d)
        {
            if (d == default) return DateTime.UtcNow;
            return d.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(d, DateTimeKind.Utc)
                : d.ToUniversalTime();
        }

        /// <summary>
        /// Inicia ou retoma a operação de conquista de um planeta a partir da Ponte da Nave-Mãe.
        /// </summary>
        public bool BeginConquestOperation(
            PlanetNode planet,
            int heroLevel,
            bool devOverride,
            out PlanetConquestStage resultingStage,
            out string reason)
        {
            resultingStage = PlanetConquestStage.Unexplored;
            if (planet == null)
            {
                reason = "Planeta inválido para operação de conquista.";
                return false;
            }

            if (string.Equals(planet.PlanetId, Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Khar-Dûn é o planeta de origem da Fase 1 e não pode ser colonizado como Base Planetária.";
                return false;
            }

            if (IsBlockedBySecretNonRtsSpec(planet.PlanetId))
            {
                reason = $"{planet.Name} é um santuário secreto e não suporta conquista planetária RTS.";
                return false;
            }

            if (!devOverride && heroLevel < planet.RequiredMinLevel)
            {
                reason = $"BLOQUEADO POR NÍVEL: {planet.Name} exige Herói Nível {planet.RequiredMinLevel} (atual: Nv. {heroLevel}).";
                return false;
            }

            var rec = GetOrCreateRecord(planet);
            ActiveConquestPlanetId = planet.PlanetId;

            if (rec.IsConquered)
            {
                resultingStage = PlanetConquestStage.Conquered;
                reason = $"Retornando à Colônia {planet.Name} (Colônia Nv. {rec.ColonyLevel}).";
                return true;
            }

            if (rec.Stage == PlanetConquestStage.Unexplored)
            {
                rec.Stage = rec.OrbitCleared
                    ? PlanetConquestStage.ReadyForMothershipLanding
                    : PlanetConquestStage.OrbitalContested;
            }

            // Terra Nova exige limpeza orbital explícita via MarkOrbitalPhaseCleared (não permite bypass por flag legado de planeta).
            bool isTerraNova = string.Equals(planet.PlanetId, RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
            if (rec.Stage == PlanetConquestStage.OrbitalContested && !isTerraNova && planet.OrbitalDefenseCleared)
            {
                rec.OrbitCleared = true;
                rec.Stage = PlanetConquestStage.ReadyForMothershipLanding;
            }

            resultingStage = rec.Stage;

            if (rec.Stage == PlanetConquestStage.OrbitalContested)
            {
                reason = $"Órbita de {planet.Name} sob patrulha hostil! Destrua as naves em órbita no Voo Espacial 3D para liberar a conquista.";
                return true;
            }

            if (rec.Stage == PlanetConquestStage.GroundConquestBattle && !rec.GroundBattleWon)
            {
                reason = $"Batalha de Conquista Planetária em andamento em {planet.Name}! Derrote a Base Arconde para liberar o Modo Base.";
                return true;
            }

            reason = rec.GroundBattleWon
                ? $"Batalha de Conquista vencida em {planet.Name}! Convoque a Nave-Mãe [L] para fundar sua base."
                : $"Órbita de {planet.Name} limpa! Vença a Batalha de Conquista Planetária [C] para liberar o pouso da Nave-Mãe.";
            return true;
        }

        /// <summary>
        /// Inicia oficialmente a etapa de Batalha de Conquista Planetária (Modo StarCraft: Base ANU vs Base Arconde).
        /// </summary>
        public bool BeginGroundConquestBattle(PlanetNode planet, int heroLevel, bool devOverride, out string reason)
        {
            if (planet == null)
            {
                reason = "Planeta inválido para Conquista Planetária.";
                return false;
            }
            if (string.Equals(planet.PlanetId, Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Khar-Dûn é o planeta de origem da campanha e não usa batalha de conquista.";
                return false;
            }
            if (IsBlockedBySecretNonRtsSpec(planet.PlanetId))
            {
                reason = $"{planet.Name} é um santuário secreto e não suporta batalha de conquista RTS.";
                return false;
            }
            if (!devOverride && heroLevel < planet.RequiredMinLevel)
            {
                reason = $"BLOQUEADO POR NÍVEL: {planet.Name} exige Herói Nível {planet.RequiredMinLevel} (atual: Nv. {heroLevel}).";
                return false;
            }

            var rec = GetOrCreateRecord(planet);
            if (rec.Stage == PlanetConquestStage.OrbitalContested && !devOverride)
            {
                reason = $"Rompa primeiro a frota orbital de {planet.Name} no espaço 3D antes de iniciar a invasão terrestre.";
                return false;
            }

            if (devOverride)
            {
                rec.OrbitCleared = true;
                planet.OrbitalDefenseCleared = true;
            }

            ActiveConquestPlanetId = planet.PlanetId;
            if (!rec.IsConquered)
                rec.Stage = PlanetConquestStage.GroundConquestBattle;

            reason = $"Batalha de Conquista Planetária iniciada em {planet.Name}! Destrua a Cidadela Arconde para liberar o Modo Base.";
            return true;
        }

        /// <summary>
        /// Registra a vitória na Batalha de Conquista Planetária (Modo StarCraft), liberando o Pouso e Modo Base.
        /// </summary>
        public bool MarkGroundConquestBattleWon(PlanetNode planet, out string reason)
        {
            if (planet == null)
            {
                reason = "Planeta inválido.";
                return false;
            }
            if (IsBlockedBySecretNonRtsSpec(planet.PlanetId))
            {
                reason = $"{planet.Name} é um santuário secreto e não suporta batalha de conquista RTS.";
                return false;
            }
            var rec = GetOrCreateRecord(planet);
            rec.OrbitCleared = true;
            rec.GroundBattleWon = true;
            rec.GroundBattlesWonCount++;
            planet.OrbitalDefenseCleared = true;

            if (!rec.IsConquered)
                rec.Stage = PlanetConquestStage.ReadyForMothershipLanding;

            reason = $"Base Arconde destruída em {planet.Name}! Planeta liberado para fundação da Base ANU (Modo Base).";
            return true;
        }

        /// <summary>
        /// Marca a fase orbital como concluída para liberar o desembarque de conquista na superfície.
        /// Chamado via <c>GameSession.ClearOrbitalConquestHook</c> (vitória orbital em
        /// <c>SpaceFlightWorld3DController</c> e fluxo dev em <c>GameBootstrapController</c>) ou
        /// <c>devOverride</c> em <c>StartPlanetConquestFromMotherShip</c>.
        /// </summary>
        public bool MarkOrbitalPhaseCleared(string planetId, StarGalaxySystem galaxy, out string reason)
            => MarkOrbitalPhaseClearedCore(planetId, galaxy, heroLevel: null, devOverride: false, out reason);

        /// <summary>
        /// Marca a fase orbital como concluída validando também o nível mínimo exigido pelo planeta.
        /// </summary>
        public bool MarkOrbitalPhaseCleared(string planetId, StarGalaxySystem galaxy, int heroLevel, bool devOverride, out string reason)
            => MarkOrbitalPhaseClearedCore(planetId, galaxy, heroLevel, devOverride, out reason);

        private bool MarkOrbitalPhaseClearedCore(string planetId, StarGalaxySystem galaxy, int? heroLevel, bool devOverride, out string reason)
        {
            if (string.IsNullOrWhiteSpace(planetId))
            {
                reason = "Planeta inválido.";
                return false;
            }
            string cleanId = planetId.Trim();
            if (IsOriginKharDun(cleanId))
            {
                reason = "Khar-Dûn é o planeta de origem da Fase 1 e não participa do ciclo de conquista planetária.";
                return false;
            }
            if (IsBlockedBySecretNonRtsSpec(cleanId))
            {
                reason = "Este planeta secreto é um santuário e não suporta conquista planetária RTS.";
                return false;
            }

            if (galaxy != null) _lastGalaxy = galaxy;
            var planet = galaxy != null ? galaxy.GetPlanetOrSecret(cleanId) : null;
            if (heroLevel.HasValue && !devOverride && planet != null && heroLevel.Value < planet.RequiredMinLevel)
            {
                reason = $"BLOQUEADO POR NÍVEL: {planet.Name} exige Herói Nível {planet.RequiredMinLevel} (atual: Nv. {heroLevel.Value}).";
                return false;
            }

            var rec = planet != null ? GetOrCreateRecord(planet) : GetRecord(cleanId);
            if (rec == null)
            {
                reason = "Registro de conquista não encontrado.";
                return false;
            }

            rec.OrbitCleared = true;
            if (planet != null) planet.OrbitalDefenseCleared = true;

            if (rec.Stage == PlanetConquestStage.Unexplored || rec.Stage == PlanetConquestStage.OrbitalContested)
                rec.Stage = PlanetConquestStage.ReadyForMothershipLanding;

            string pName = planet != null ? planet.Name : cleanId;
            reason = $"Órbita de {pName} limpa! Conquista Planetária e pouso da Nave-Mãe liberados.";
            return true;
        }

        /// <summary>
        /// Conclui a conquista no momento exato em que a Nave-Mãe (Gota d'Água) pousa e conclui a
        /// metamorfose em Quartel General Central (`base_hub`).
        /// </summary>
        public bool CompleteMothershipLanding(
            PlanetNode planet,
            int tileX,
            int tileZ,
            out ColonyFoundingReward reward,
            out string reason)
            => CompleteMothershipLandingCore(planet, tileX, tileZ, heroLevel: null, devOverride: false, out reward, out reason);

        /// <summary>
        /// Conclui o pouso da Nave-Mãe validando também o nível mínimo exigido pelo planeta.
        /// </summary>
        public bool CompleteMothershipLanding(
            PlanetNode planet,
            int tileX,
            int tileZ,
            int heroLevel,
            bool devOverride,
            out ColonyFoundingReward reward,
            out string reason)
            => CompleteMothershipLandingCore(planet, tileX, tileZ, heroLevel, devOverride, out reward, out reason);

        private bool CompleteMothershipLandingCore(
            PlanetNode planet,
            int tileX,
            int tileZ,
            int? heroLevel,
            bool devOverride,
            out ColonyFoundingReward reward,
            out string reason)
        {
            reward = null;
            if (planet == null)
            {
                reason = "Planeta inválido para fundação da base.";
                return false;
            }
            if (IsOriginKharDun(planet.PlanetId))
            {
                reason = "Khar-Dûn é o planeta de origem da Fase 1 e não pode ser colonizado como Base Planetária.";
                return false;
            }
            if (IsBlockedBySecretNonRtsSpec(planet.PlanetId))
            {
                reason = $"{planet.Name} é um santuário secreto e não pode ser colonizado como Base Planetária.";
                return false;
            }
            if (heroLevel.HasValue && !devOverride && heroLevel.Value < planet.RequiredMinLevel)
            {
                reason = $"BLOQUEADO POR NÍVEL: {planet.Name} exige Herói Nível {planet.RequiredMinLevel} (atual: Nv. {heroLevel.Value}).";
                return false;
            }

            var rec = GetOrCreateRecord(planet);
            if (rec.IsConquered)
            {
                // Já era conquistado: apenas reposiciona o QG sem pagar recompensa duplicada
                rec.LandingTileX = tileX;
                rec.LandingTileZ = tileZ;
                rec.MothershipLanded = true;
                reason = $"Quartel General reposicionado em {planet.Name} ({tileX}, {tileZ}).";
                return true;
            }

            bool ready = rec.GroundBattleWon
                && (rec.Stage == PlanetConquestStage.ReadyForMothershipLanding
                    || rec.Stage == PlanetConquestStage.GroundConquestBattle);
            if (!ready)
            {
                reason = !rec.OrbitCleared && rec.Stage == PlanetConquestStage.OrbitalContested
                    ? $"Rompa primeiro o bloqueio orbital de {planet.Name} no Voo Espacial 3D!"
                    : $"Vença primeiro a Batalha de Conquista Planetária [C] em {planet.Name}!";
                return false;
            }

            bool isFirst = !HasFirstBase;
            int order = GetNextConqueredOrder();

            rec.OrbitCleared = true;
            rec.GroundBattleWon = true;
            rec.MothershipLanded = true;
            rec.LandingTileX = tileX;
            rec.LandingTileZ = tileZ;
            rec.Stage = PlanetConquestStage.Conquered;
            rec.ConqueredOrder = order;
            rec.ConqueredTimestampIso = DateTime.UtcNow.ToString("O");
            rec.ColonyLevel = 1;
            rec.ProductionTimerSeconds = 0f;

            if (isFirst)
                FirstBasePlanetId = planet.PlanetId;

            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planet.PlanetId))
            {
                TerraNovaConquered = true;
                if (string.IsNullOrEmpty(TerraNovaLastAccrualTimestampIso))
                    TerraNovaLastAccrualTimestampIso = DateTime.UtcNow.ToString("O");
            }

            if (string.Equals(ActiveConquestPlanetId, planet.PlanetId, StringComparison.OrdinalIgnoreCase))
                ActiveConquestPlanetId = "";

            int rarityBonus = planet.Rarity == PlanetRarity.Legendary ? 3
                            : planet.Rarity == PlanetRarity.Rare ? 2
                            : 1;

            reward = new ColonyFoundingReward
            {
                PlanetId = planet.PlanetId,
                PlanetName = planet.Name,
                IsFirstBase = isFirst,
                ConqueredOrder = order,
                Sovereigns = (isFirst ? 500 : 350) + rarityBonus * 220 + planet.DangerLevel * 90,
                Metals = 16 + rarityBonus * 10,
                Minerals = 14 + rarityBonus * 8,
                Organic = 12 + rarityBonus * 8,
                CrystalDust = 45 + rarityBonus * 30
            };

            reason = isFirst
                ? $"1ª BASE FUNDADA EM {planet.Name.ToUpperInvariant()}! Quartel General erguido — Modo Base & coletores Warcraft ativos!"
                : $"COLÔNIA #{order} FUNDADA EM {planet.Name.ToUpperInvariant()}! Modo Base e produção passiva de recursos ativados!";
            return true;
        }

        /// <summary>
        /// Calcula a produção por ciclo de 60s de uma colônia conquistada conforme raridade e nível.
        /// </summary>
        public static (int sovereigns, int metals, int minerals, int organic) ComputeCycleYield(PlanetNode planet, int colonyLevel)
        {
            int lv = Math.Max(1, Math.Min(MaxColonyLevel, colonyLevel));
            int rarityMult = planet != null && planet.Rarity == PlanetRarity.Legendary ? 3
                           : planet != null && planet.Rarity == PlanetRarity.Rare ? 2
                           : 1;

            int sovereigns = (35 + rarityMult * 20) * lv;
            int metals = 0;
            int minerals = 0;
            int organic = 0;

            if (planet != null && planet.AvailableResources != null && planet.AvailableResources.Count > 0)
            {
                for (int i = 0; i < planet.AvailableResources.Count; i++)
                {
                    switch (planet.AvailableResources[i])
                    {
                        case PlanetResourceType.Metals:
                            metals += (3 + rarityMult) * lv;
                            break;
                        case PlanetResourceType.Minerals:
                            minerals += (3 + rarityMult) * lv;
                            break;
                        case PlanetResourceType.OrganicMatter:
                            organic += (3 + rarityMult) * lv;
                            break;
                    }
                }
            }
            else
            {
                organic = 3 * lv;
            }

            // A 1ª Base (Terra Nova) produz uma pequena cota base de Metais/Minerais além de Orgânicos
            if (planet != null && string.Equals(planet.PlanetId, RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase))
            {
                metals = Math.Max(metals, 2 * lv);
                minerals = Math.Max(minerals, 2 * lv);
            }

            return (sovereigns, metals, minerals, organic);
        }

        /// <summary>
        /// Calcula os bônus galácticos acumulados pelas colônias conquistadas:
        /// +4% produção passiva por colônia, até -25% desconto em combustível warp e +2 suprimento inicial RTS por colônia.
        /// </summary>
        public GalacticConquestBonuses GetGalacticConquestBonuses()
        {
            int count = TotalConqueredCount;
            float bonusPct = count * (PassiveProductionBonusPerColony * 100f);
            float warpDiscountPct = Math.Min(MaxWarpFuelDiscountPct, count * WarpFuelDiscountPctPerColony);
            return new GalacticConquestBonuses
            {
                ConqueredColonyCount = count,
                PassiveProductionBonusPct = bonusPct,
                PassiveProductionMultiplier = 1f + count * PassiveProductionBonusPerColony,
                WarpFuelDiscountPct = warpDiscountPct,
                WarpFuelCostMultiplier = Math.Max(0.75f, 1f - warpDiscountPct / 100f),
                InitialRtsSupplyBonus = count * InitialRtsSupplyBonusPerColony
            };
        }

        private static bool TryParseUtcIso(string iso, out DateTime utcResult)
        {
            utcResult = default;
            if (string.IsNullOrWhiteSpace(iso)) return false;
            return DateTime.TryParse(
                iso.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out utcResult);
        }

        public static bool IsSiegeExpired(ColonySiegeAlert siege, DateTime utcNow)
        {
            if (siege == null || !siege.Active) return false;
            if (!TryParseUtcIso(siege.ExpiresAtIso, out var expiresUtc)) return false;
            return NormalizeUtc(utcNow) >= expiresUtc;
        }

        public bool IsColonySiegeOnCooldown(string planetId, DateTime utcNow, int cooldownSeconds = DefaultSiegeCooldownSeconds)
        {
            if (cooldownSeconds <= 0) return false;
            var rec = GetRecord(planetId);
            if (rec == null || !TryParseUtcIso(rec.SiegeLastResolvedAtIso, out var lastResolvedUtc))
                return false;
            return (NormalizeUtc(utcNow) - lastResolvedUtc).TotalSeconds < cooldownSeconds;
        }

        /// <summary>
        /// Limpa cercos expirados (sem remover colônia), carimbando <see cref="PlanetConquestRecord.SiegeLastResolvedAtIso"/>
        /// para respeitar o cooldown pós-cerco.
        /// </summary>
        public List<string> ClearExpiredSieges(DateTime? utcNow = null)
        {
            var expired = new List<string>();
            var nowUtc = utcNow.HasValue ? NormalizeUtc(utcNow.Value) : DateTime.UtcNow;
            string nowIso = nowUtc.ToString("O");

            if (ActiveSieges != null && ActiveSieges.Count > 0)
            {
                for (int i = ActiveSieges.Count - 1; i >= 0; i--)
                {
                    var siege = ActiveSieges[i];
                    if (siege == null || !siege.Active)
                    {
                        ActiveSieges.RemoveAt(i);
                        continue;
                    }
                    if (!IsSiegeExpired(siege, nowUtc)) continue;

                    siege.Active = false;
                    siege.SiegeLastResolvedAtIso = nowIso;
                    var rec = GetRecord(siege.PlanetId);
                    if (rec != null)
                    {
                        rec.SiegeStrength = 0;
                        rec.SiegeExpiresAtIso = "";
                        rec.SiegeLastResolvedAtIso = nowIso;
                    }
                    expired.Add(siege.PlanetId);
                    ActiveSieges.RemoveAt(i);
                }
            }

            // Limpa registros com SiegeExpiresAtIso/SiegeStrength obsoletos que nao estao mais em ActiveSieges.
            if (Records != null)
            {
                for (int i = 0; i < Records.Count; i++)
                {
                    var rec = Records[i];
                    if (rec == null) continue;
                    if (string.IsNullOrEmpty(rec.SiegeExpiresAtIso) && rec.SiegeStrength <= 0) continue;
                    if (GetActiveSiege(rec.PlanetId) != null) continue;

                    if (TryParseUtcIso(rec.SiegeExpiresAtIso, out var expUtc) && nowUtc >= expUtc)
                    {
                        rec.SiegeStrength = 0;
                        rec.SiegeExpiresAtIso = "";
                        if (string.IsNullOrEmpty(rec.SiegeLastResolvedAtIso))
                            rec.SiegeLastResolvedAtIso = nowIso;
                        if (!expired.Contains(rec.PlanetId))
                            expired.Add(rec.PlanetId);
                    }
                    else
                    {
                        rec.SiegeStrength = 0;
                        rec.SiegeExpiresAtIso = "";
                    }
                }
            }

            return expired;
        }

        public ColonySiegeAlert GetActiveSiege(string planetId)
        {
            if (ActiveSieges == null || string.IsNullOrWhiteSpace(planetId)) return null;
            for (int i = 0; i < ActiveSieges.Count; i++)
            {
                var s = ActiveSieges[i];
                if (s != null && s.Active && string.Equals(s.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    return s;
            }
            return null;
        }

        public bool IsPlanetUnderSiege(string planetId) => GetActiveSiege(planetId) != null;

        /// <summary>
        /// Calcula o multiplicador efetivo de tributo da colônia considerando cerco ativo e
        /// mitigação defensiva opcional (fortificações da base / guarnição, de 0 até <see cref="MaxDefenseSiegeMitigation"/>).
        /// </summary>
        public float EvaluateColonySiegePenalty(string planetId, float fortificationMitigation = 0f)
        {
            if (!IsPlanetUnderSiege(planetId)) return 1f;
            float clampedMitigation = !IsFinite(fortificationMitigation)
                ? 0f
                : Math.Max(0f, Math.Min(MaxDefenseSiegeMitigation, fortificationMitigation));
            float basePenalty = 1f - SiegeTributeMultiplier;
            float effectivePenalty = basePenalty * (1f - clampedMitigation);
            return Math.Max(SiegeTributeMultiplier, Math.Min(1f, 1f - effectivePenalty));
        }

        /// <summary>
        /// Verifica se há cerco ativo ou dispara um novo alerta de cerco em colônias conquistadas de Nv. 2+.
        /// Enquanto cercada, o tributo cai pela metade (50%, mitigável por defesas), mas a base NUNCA é deletada ou destruída.
        /// </summary>
        public bool TriggerOrCheckColonySiege(string planetId, StarGalaxySystem galaxy, out ColonySiegeAlert alert)
            => TriggerOrCheckColonySiege(
                planetId,
                galaxy,
                DateTime.UtcNow,
                DefaultSiegeDurationSeconds,
                DefaultSiegeCooldownSeconds,
                siegeStrengthOverride: 0,
                out alert);

        public bool TriggerOrCheckColonySiege(
            string planetId,
            StarGalaxySystem galaxy,
            DateTime utcNow,
            int durationSeconds,
            int cooldownSeconds,
            int siegeStrengthOverride,
            out ColonySiegeAlert alert)
        {
            if (ActiveSieges == null) ActiveSieges = new List<ColonySiegeAlert>();
            var nowUtc = NormalizeUtc(utcNow);
            ClearExpiredSieges(nowUtc);

            alert = GetActiveSiege(planetId);
            if (alert != null) return true;

            if (IsBlockedBySecretNonRtsSpec(planetId))
                return false;

            var rec = GetRecord(planetId);
            if (rec == null || !rec.IsConquered || rec.ColonyLevel < MinColonyLevelForSiege)
                return false;

            if (IsColonySiegeOnCooldown(rec.PlanetId, nowUtc, cooldownSeconds))
                return false;

            var planet = galaxy != null ? galaxy.GetPlanetOrSecret(planetId) : null;
            string pName = planet != null ? planet.Name : rec.PlanetId;
            string attackerId = !string.IsNullOrEmpty(rec.DefendingArchonGeneralId)
                ? rec.DefendingArchonGeneralId
                : (rec.ColonyLevel >= 4 ? "gen_archon_nyxara" : "gen_archon_vorath");

            int safeDuration = Math.Max(60, Math.Min(7 * 24 * 3600, durationSeconds > 0 ? durationSeconds : DefaultSiegeDurationSeconds));
            int strength = siegeStrengthOverride > 0
                ? Math.Max(1, Math.Min(5, siegeStrengthOverride))
                : Math.Max(1, Math.Min(5, rec.ColonyLevel));
            string nowIso = nowUtc.ToString("O");
            string expiresIso = nowUtc.AddSeconds(safeDuration).ToString("O");

            alert = new ColonySiegeAlert
            {
                PlanetId = rec.PlanetId,
                PlanetName = pName,
                SiegeId = $"siege_{rec.PlanetId}",
                ColonyLevel = rec.ColonyLevel,
                SiegeStrength = strength,
                AttackerGeneralId = attackerId,
                TriggeredTimestampIso = nowIso,
                ExpiresAtIso = expiresIso,
                SiegeLastResolvedAtIso = rec.SiegeLastResolvedAtIso ?? "",
                TributePenaltyFactor = SiegeTributeMultiplier,
                PlanetRarity = planet != null ? planet.Rarity : PlanetRarity.Common,
                PlanetDangerLevel = planet != null ? Math.Max(1, planet.DangerLevel) : 1,
                Active = true
            };
            rec.SiegeStrength = strength;
            rec.SiegeExpiresAtIso = expiresIso;
            ActiveSieges.Add(alert);
            return true;
        }

        /// <summary>
        /// Encerra o cerco da colônia após derrota defensiva (sem apagar a colônia), em paridade com
        /// <c>resolveSiege(won: false)</c> em <c>Server/planet_conquest.mjs</c>.
        /// </summary>
        public bool ResolveColonySiegeDefeat(string planetId, out string reason)
            => ResolveColonySiegeDefeat(planetId, DateTime.UtcNow, out reason);

        public bool ResolveColonySiegeDefeat(string planetId, DateTime utcNow, out string reason)
        {
            var siege = GetActiveSiege(planetId);
            if (siege == null)
            {
                reason = "Nenhum cerco ativo nesta colônia.";
                return false;
            }

            var nowUtc = NormalizeUtc(utcNow);
            string nowIso = nowUtc.ToString("O");
            var rec = GetRecord(siege.PlanetId);

            if (IsSiegeExpired(siege, nowUtc))
            {
                siege.Active = false;
                siege.SiegeLastResolvedAtIso = nowIso;
                ActiveSieges.Remove(siege);
                if (rec != null)
                {
                    rec.SiegeStrength = 0;
                    rec.SiegeExpiresAtIso = "";
                    rec.SiegeLastResolvedAtIso = nowIso;
                }
                reason = "O cerco expirou antes da resolução.";
                return false;
            }

            string pName = !string.IsNullOrWhiteSpace(siege.PlanetName) ? siege.PlanetName : planetId;

            siege.Active = false;
            siege.SiegeLastResolvedAtIso = nowIso;
            ActiveSieges.Remove(siege);

            if (rec != null)
            {
                rec.SiegeStrength = 0;
                rec.SiegeExpiresAtIso = "";
                rec.SiegeLastResolvedAtIso = nowIso;
            }

            reason = $"Defesa de {pName} falhou; cerco encerrado e colônia mantida intacta.";
            return true;
        }

        /// <summary>
        /// Encerra o cerco da colônia após vitória defensiva e concede recompensas escaladas por raridade e perigo do planeta
        /// (mantendo o piso base para Common/Perigo 1).
        /// </summary>
        public bool ResolveColonySiegeVictory(string planetId, out ColonySiegeReward reward, out string reason)
            => ResolveColonySiegeVictory(planetId, galaxy: null, DateTime.UtcNow, out reward, out reason);

        public bool ResolveColonySiegeVictory(string planetId, StarGalaxySystem galaxy, out ColonySiegeReward reward, out string reason)
            => ResolveColonySiegeVictory(planetId, galaxy, DateTime.UtcNow, out reward, out reason);

        public bool ResolveColonySiegeVictory(string planetId, StarGalaxySystem galaxy, DateTime utcNow, out ColonySiegeReward reward, out string reason)
        {
            reward = null;
            var siege = GetActiveSiege(planetId);
            if (siege == null)
            {
                reason = "Nenhum cerco ativo nesta colônia.";
                return false;
            }

            var nowUtc = NormalizeUtc(utcNow);
            string nowIso = nowUtc.ToString("O");
            var rec = GetRecord(siege.PlanetId);

            if (IsSiegeExpired(siege, nowUtc))
            {
                siege.Active = false;
                siege.SiegeLastResolvedAtIso = nowIso;
                ActiveSieges.Remove(siege);
                if (rec != null)
                {
                    rec.SiegeStrength = 0;
                    rec.SiegeExpiresAtIso = "";
                    rec.SiegeLastResolvedAtIso = nowIso;
                }
                reason = "O cerco expirou antes da resolução.";
                return false;
            }

            siege.Active = false;
            siege.SiegeLastResolvedAtIso = nowIso;
            ActiveSieges.Remove(siege);

            if (rec != null)
            {
                rec.SiegeStrength = 0;
                rec.SiegeExpiresAtIso = "";
                rec.SiegeLastResolvedAtIso = nowIso;
            }

            int lv = rec != null ? Math.Max(1, rec.ColonyLevel) : Math.Max(1, siege.ColonyLevel);
            string pName = !string.IsNullOrWhiteSpace(siege.PlanetName) ? siege.PlanetName : planetId;

            var planet = galaxy != null ? galaxy.GetPlanetOrSecret(siege.PlanetId) : null;
            var rarity = planet != null ? planet.Rarity : siege.PlanetRarity;
            int danger = Math.Max(1, planet != null ? planet.DangerLevel : siege.PlanetDangerLevel);
            reward = ComputeSiegeVictoryRewards(rarity, danger, lv, siege.SiegeStrength, siege.PlanetId, pName);

            reason = $"Cerco repelido em {pName}! Tributo integral restaurado (+{reward.Sovereigns} SOB, +{reward.CrystalDust} Pó de Cristal).";
            return true;
        }

        /// <summary>
        /// Calcula a recompensa oficial por repelir um cerco de colônia, escalada por raridade, perigo e força do cerco.
        /// Espelha 1:1 <c>computeSiegeVictoryRewards</c> em <c>Server/planet_conquest.mjs</c>.
        /// </summary>
        public static ColonySiegeReward ComputeSiegeVictoryRewards(
            PlanetRarity rarity,
            int dangerLevel,
            int colonyLevel,
            int siegeStrength = 1,
            string planetId = "",
            string planetName = "")
        {
            int lv = Math.Max(1, Math.Min(MaxColonyLevel, colonyLevel));
            int rarityMult = GetRarityMultiplier(rarity);
            int danger = Math.Max(1, dangerLevel);
            int str = Math.Max(1, Math.Min(5, siegeStrength));
            // Common/Danger 1/Strength 1 => 1.0x (piso exato legado); raridade, perigo e força do cerco escalam acima do piso.
            // decimal evita deriva binaria IEEE 754 em .5, espelhando 1:1 roundHalfToEven em Server/planet_conquest.mjs.
            decimal scale = (1m + (rarityMult - 1) * 0.35m + (danger - 1) * 0.15m) * (1m + (str - 1) * 0.10m);

            int baseSov = 260 + lv * 140;
            int baseDust = 35 + lv * 20;
            int baseMet = 6 + lv * 4;
            int baseMin = 6 + lv * 4;
            int baseOrg = 4 + lv * 3;

            return new ColonySiegeReward
            {
                PlanetId = planetId ?? "",
                PlanetName = planetName ?? "",
                Sovereigns = Math.Max(baseSov, (int)Math.Round(baseSov * scale)),
                CrystalDust = Math.Max(baseDust, (int)Math.Round(baseDust * scale)),
                Metals = Math.Max(baseMet, (int)Math.Round(baseMet * scale)),
                Minerals = Math.Max(baseMin, (int)Math.Round(baseMin * scale)),
                Organic = Math.Max(baseOrg, (int)Math.Round(baseOrg * scale))
            };
        }

        /// <summary>
        /// Hidrata um único registro planetário (incluindo timer de upgrade em tempo real) a partir de snapshot autoritativo do servidor.
        /// </summary>
        public bool ApplyServerRecord(ConquestServerRecordSnapshot sr, StarGalaxySystem galaxy = null)
        {
            if (sr == null || string.IsNullOrWhiteSpace(sr.PlanetId)) return false;
            if (Records == null) Records = new List<PlanetConquestRecord>();
            if (galaxy != null) _lastGalaxy = galaxy;
            return ApplyServerRecordCore(sr, galaxy ?? _lastGalaxy, DateTime.UtcNow);
        }

        private bool ApplyServerRecordCore(ConquestServerRecordSnapshot sr, StarGalaxySystem galaxy, DateTime nowUtc)
        {
            if (sr == null || string.IsNullOrWhiteSpace(sr.PlanetId)) return false;
            string pid = sr.PlanetId.Trim();
            if (IsBlockedBySecretNonRtsSpec(pid)) return false;

            var planet = galaxy != null ? galaxy.GetPlanetOrSecret(pid) : null;
            var rec = planet != null ? GetOrCreateRecord(planet) : GetRecord(pid);
            if (rec == null)
            {
                rec = new PlanetConquestRecord { PlanetId = pid };
                Records.Add(rec);
            }

            int stageValue = sr.Stage;
            if (stageValue == RetiredGuardianStageValue)
            {
                rec.Stage = PlanetConquestStage.ReadyForMothershipLanding;
                rec.OrbitCleared = true;
            }
            else if (Enum.IsDefined(typeof(PlanetConquestStage), stageValue))
            {
                rec.Stage = (PlanetConquestStage)stageValue;
                rec.OrbitCleared = sr.OrbitCleared;
            }
            else
            {
                rec.OrbitCleared = sr.OrbitCleared;
            }

            rec.GroundBattleWon = sr.GroundBattleWon;
            rec.GroundBattlesWonCount = Math.Max(0, sr.GroundBattlesWonCount);
            rec.MothershipLanded = sr.MothershipLanded;

            if (sr.MothershipLanded || rec.IsConquered || sr.LandingTileX != 0 || sr.LandingTileZ != 0)
            {
                rec.LandingTileX = sr.LandingTileX;
                rec.LandingTileZ = sr.LandingTileZ;
            }

            rec.ConqueredOrder = Math.Max(0, sr.ConqueredOrder);
            if (!string.IsNullOrEmpty(sr.ConqueredTimestampIso))
                rec.ConqueredTimestampIso = sr.ConqueredTimestampIso;

            rec.ColonyLevel = Math.Max(1, Math.Min(MaxColonyLevel, sr.ColonyLevel));
            rec.AccumulatedSovereigns = Math.Max(0, sr.PendingSovereigns);
            rec.AccumulatedMetals = Math.Max(0, sr.PendingMetals);
            rec.AccumulatedMinerals = Math.Max(0, sr.PendingMinerals);
            rec.AccumulatedOrganic = Math.Max(0, sr.PendingOrganic);
            rec.SiegeStrength = sr.SiegeActive ? Math.Max(1, Math.Min(5, sr.SiegeStrength)) : 0;
            rec.SiegeExpiresAtIso = sr.SiegeActive ? (sr.SiegeExpiresAtIso ?? "") : "";
            if (!string.IsNullOrEmpty(sr.SiegeLastResolvedAtIso))
                rec.SiegeLastResolvedAtIso = sr.SiegeLastResolvedAtIso;
            rec.TotalBattlesFought = Math.Max(0, sr.TotalBattlesFought);
            rec.TotalCreepsKilled = Math.Max(0, sr.TotalCreepsKilled);
            rec.TotalGeneralsDefeated = Math.Max(0, sr.TotalGeneralsDefeated);

            if (sr.Upgrading && sr.UpgradingTargetLevel > rec.ColonyLevel && sr.UpgradingTargetLevel <= MaxColonyLevel)
            {
                rec.UpgradingTargetLevel = sr.UpgradingTargetLevel;
                rec.UpgradeStartedAtIso = sr.UpgradeStartedAtIso ?? "";
                rec.UpgradeCompletesAtIso = sr.UpgradeCompletesAtIso ?? "";
                float defaultTotal = GetColonyUpgradeDurationSeconds(rec.UpgradingTargetLevel);
                rec.UpgradeTotalSeconds = sr.UpgradeTotalSeconds > 0f && IsFinite(sr.UpgradeTotalSeconds)
                    ? sr.UpgradeTotalSeconds
                    : defaultTotal;

                bool hasCompletesIso = TryParseUtcIso(rec.UpgradeCompletesAtIso, out var completesUtc);
                if (!hasCompletesIso && TryParseUtcIso(rec.UpgradeStartedAtIso, out var startedUtc))
                {
                    completesUtc = startedUtc.AddSeconds(rec.UpgradeTotalSeconds);
                    rec.UpgradeCompletesAtIso = completesUtc.ToString("O");
                    hasCompletesIso = true;
                }

                bool hasFiniteRem = sr.UpgradeRemainingSeconds > 0f && IsFinite(sr.UpgradeRemainingSeconds);
                if (hasCompletesIso)
                {
                    double utcRem = (completesUtc - nowUtc).TotalSeconds;
                    if (utcRem <= 0d)
                    {
                        rec.UpgradeRemainingSeconds = 0f;
                    }
                    else
                    {
                        float boundedUtc = (float)Math.Min(rec.UpgradeTotalSeconds, utcRem);
                        rec.UpgradeRemainingSeconds = hasFiniteRem
                            ? Math.Min(boundedUtc, sr.UpgradeRemainingSeconds)
                            : boundedUtc;
                    }
                }
                else if (hasFiniteRem)
                {
                    rec.UpgradeRemainingSeconds = Math.Min(rec.UpgradeTotalSeconds, sr.UpgradeRemainingSeconds);
                }
                else
                {
                    rec.UpgradeRemainingSeconds = 0f;
                }
            }
            else
            {
                ClearColonyUpgradeFields(rec);
            }

            if (planet != null)
            {
                if (rec.OrbitCleared)
                    planet.OrbitalDefenseCleared = true;
                else if (rec.Stage == PlanetConquestStage.OrbitalContested)
                    planet.OrbitalDefenseCleared = false;
                if (string.IsNullOrEmpty(rec.DefendingArchonGeneralId))
                    rec.DefendingArchonGeneralId = ResolvePrimaryDefendingGeneralId(planet);
            }

            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(rec.PlanetId))
                TerraNovaConquered = rec.IsConquered;

            return true;
        }

        /// <summary>
        /// Hidrata o estado local de conquistas, tributos pendentes e cercos ativos a partir de um snapshot
        /// autoritativo do servidor (<c>/api/conquest/*</c>), sem acoplar <c>Core</c> à camada <c>Backend</c>.
        /// </summary>
        public int ApplyServerState(ConquestServerStateSnapshot serverState, StarGalaxySystem galaxy = null)
        {
            if (serverState == null) return 0;
            if (Records == null) Records = new List<PlanetConquestRecord>();
            if (ActiveSieges == null) ActiveSieges = new List<ColonySiegeAlert>();
            if (galaxy != null) _lastGalaxy = galaxy;

            if (!string.IsNullOrWhiteSpace(serverState.FirstBasePlanetId))
                FirstBasePlanetId = serverState.FirstBasePlanetId.Trim();

            var nowUtc = DateTime.UtcNow;
            int updatedCount = 0;

            if (serverState.Records != null)
            {
                for (int i = 0; i < serverState.Records.Count; i++)
                {
                    if (ApplyServerRecordCore(serverState.Records[i], galaxy, nowUtc))
                        updatedCount++;
                }
            }

            ActiveSieges.Clear();
            if (serverState.ActiveSieges != null)
            {
                for (int i = 0; i < serverState.ActiveSieges.Count; i++)
                {
                    var ss = serverState.ActiveSieges[i];
                    if (ss == null || !ss.Active || string.IsNullOrWhiteSpace(ss.PlanetId)) continue;
                    string pid = ss.PlanetId.Trim();
                    if (IsBlockedBySecretNonRtsSpec(pid)) continue;

                    var planet = galaxy != null ? galaxy.GetPlanetOrSecret(pid) : null;
                    var rec = GetRecord(pid);
                    var alert = new ColonySiegeAlert
                    {
                        PlanetId = pid,
                        PlanetName = !string.IsNullOrWhiteSpace(ss.PlanetName) ? ss.PlanetName : (planet != null ? planet.Name : pid),
                        SiegeId = !string.IsNullOrWhiteSpace(ss.SiegeId) ? ss.SiegeId : $"siege_{pid}",
                        ColonyLevel = Math.Max(1, ss.ColonyLevel > 0 ? ss.ColonyLevel : (rec != null ? rec.ColonyLevel : 1)),
                        SiegeStrength = Math.Max(1, Math.Min(5, ss.SiegeStrength)),
                        AttackerGeneralId = rec != null && !string.IsNullOrEmpty(rec.DefendingArchonGeneralId)
                            ? rec.DefendingArchonGeneralId
                            : ((rec != null && rec.ColonyLevel >= 4) ? "gen_archon_nyxara" : "gen_archon_vorath"),
                        TriggeredTimestampIso = ss.StartedAtIso ?? "",
                        ExpiresAtIso = ss.ExpiresAtIso ?? "",
                        SiegeLastResolvedAtIso = !string.IsNullOrEmpty(ss.SiegeLastResolvedAtIso)
                            ? ss.SiegeLastResolvedAtIso
                            : (rec != null ? (rec.SiegeLastResolvedAtIso ?? "") : ""),
                        TributePenaltyFactor = SiegeTributeMultiplier,
                        PlanetRarity = planet != null ? planet.Rarity : PlanetRarity.Common,
                        PlanetDangerLevel = planet != null ? Math.Max(1, planet.DangerLevel) : 1,
                        Active = true
                    };
                    if (!IsSiegeExpired(alert, nowUtc))
                    {
                        ActiveSieges.Add(alert);
                        if (rec != null)
                        {
                            rec.SiegeStrength = alert.SiegeStrength;
                            rec.SiegeExpiresAtIso = alert.ExpiresAtIso;
                        }
                    }
                }
            }
            else if (serverState.Records != null)
            {
                for (int i = 0; i < serverState.Records.Count; i++)
                {
                    var sr = serverState.Records[i];
                    if (sr == null || !sr.SiegeActive || string.IsNullOrWhiteSpace(sr.PlanetId)) continue;
                    string pid = sr.PlanetId.Trim();
                    if (IsBlockedBySecretNonRtsSpec(pid)) continue;
                    var planet = galaxy != null ? galaxy.GetPlanetOrSecret(pid) : null;
                    var rec = GetRecord(pid);
                    var alert = new ColonySiegeAlert
                    {
                        PlanetId = pid,
                        PlanetName = planet != null ? planet.Name : pid,
                        SiegeId = $"siege_{pid}",
                        ColonyLevel = Math.Max(1, sr.ColonyLevel),
                        SiegeStrength = Math.Max(1, Math.Min(5, sr.SiegeStrength)),
                        AttackerGeneralId = rec != null && !string.IsNullOrEmpty(rec.DefendingArchonGeneralId)
                            ? rec.DefendingArchonGeneralId
                            : (sr.ColonyLevel >= 4 ? "gen_archon_nyxara" : "gen_archon_vorath"),
                        TriggeredTimestampIso = sr.SiegeStartedAtIso ?? "",
                        ExpiresAtIso = sr.SiegeExpiresAtIso ?? "",
                        SiegeLastResolvedAtIso = sr.SiegeLastResolvedAtIso ?? "",
                        TributePenaltyFactor = SiegeTributeMultiplier,
                        PlanetRarity = planet != null ? planet.Rarity : PlanetRarity.Common,
                        PlanetDangerLevel = planet != null ? Math.Max(1, planet.DangerLevel) : 1,
                        Active = true
                    };
                    if (!IsSiegeExpired(alert, nowUtc))
                        ActiveSieges.Add(alert);
                }
            }

            if (string.IsNullOrEmpty(FirstBasePlanetId))
            {
                for (int i = 0; i < Records.Count; i++)
                {
                    var r = Records[i];
                    if (r != null && r.IsConquered && r.ConqueredOrder == 1)
                    {
                        FirstBasePlanetId = r.PlanetId;
                        break;
                    }
                }
            }

            ClearExpiredSieges(nowUtc);
            return updatedCount;
        }

        /// <summary>
        /// Acumula produção passiva em tempo real em todos os planetas conquistados.
        /// Aplica o bônus galáctico (+4%/colônia) e a penalidade de 50% caso a colônia esteja sob cerco
        /// (mitigável por fortificações/guarnição via <paramref name="fortificationMitigationProvider"/>).
        /// Marca <see cref="LastTickCoveredTerraNovaColony"/> quando Terra Nova conquistada foi processada neste tick.
        /// Retorna quantos ciclos foram fechados neste tick.
        /// </summary>
        public int TickColonyProduction(float deltaSeconds, StarGalaxySystem galaxy)
            => TickColonyProduction(deltaSeconds, galaxy, fortificationMitigationProvider: null);

        private int SettleRecordPendingCycles(
            PlanetConquestRecord rec,
            StarGalaxySystem galaxy,
            float deltaSeconds,
            float galacticMult,
            Func<string, float> fortificationMitigationProvider)
        {
            if (rec == null || !rec.IsConquered) return 0;

            if (float.IsNaN(rec.ProductionTimerSeconds) || float.IsInfinity(rec.ProductionTimerSeconds) || rec.ProductionTimerSeconds < 0f)
                rec.ProductionTimerSeconds = 0f;

            double safeDelta = deltaSeconds > 0f && !float.IsNaN(deltaSeconds) && !float.IsInfinity(deltaSeconds)
                ? deltaSeconds
                : 0d;
            double totalTimer = (double)rec.ProductionTimerSeconds + safeDelta;
            double rawCycles = Math.Floor(totalTimer / ProductionCycleSeconds);
            if (rawCycles < 1d || double.IsNaN(rawCycles) || double.IsInfinity(rawCycles))
            {
                if (double.IsNaN(totalTimer) || double.IsInfinity(totalTimer) || totalTimer < 0d)
                    rec.ProductionTimerSeconds = 0f;
                else
                    rec.ProductionTimerSeconds = (float)Math.Min(ProductionCycleSeconds - 0.001d, totalTimer);
                return 0;
            }

            bool capped = rawCycles > MaxAccumulatedCycles;
            int cyclesToProcess = capped ? MaxAccumulatedCycles : (int)rawCycles;
            if (capped)
            {
                rec.ProductionTimerSeconds = 0f;
            }
            else
            {
                double remainder = totalTimer - rawCycles * ProductionCycleSeconds;
                if (double.IsNaN(remainder) || double.IsInfinity(remainder) || remainder < 0d)
                    rec.ProductionTimerSeconds = 0f;
                else if (remainder >= ProductionCycleSeconds)
                    rec.ProductionTimerSeconds = ProductionCycleSeconds - 0.001f;
                else
                    rec.ProductionTimerSeconds = (float)remainder;
            }

            var planet = galaxy != null ? galaxy.GetPlanetOrSecret(rec.PlanetId) : null;
            var (rawSov, rawMet, rawMin, rawOrg) = ComputeCycleYield(planet, rec.ColonyLevel);
            float mitigation = fortificationMitigationProvider != null && IsPlanetUnderSiege(rec.PlanetId)
                ? fortificationMitigationProvider(rec.PlanetId)
                : 0f;
            float siegeFactor = EvaluateColonySiegePenalty(rec.PlanetId, mitigation);
            float mult = galacticMult * siegeFactor;

            int sov = rawSov > 0 ? Math.Max(1, (int)Math.Round(rawSov * mult)) : 0;
            int met = rawMet > 0 ? Math.Max(1, (int)Math.Round(rawMet * mult)) : 0;
            int min = rawMin > 0 ? Math.Max(1, (int)Math.Round(rawMin * mult)) : 0;
            int org = rawOrg > 0 ? Math.Max(1, (int)Math.Round(rawOrg * mult)) : 0;

            // Teto de armazenamento por colônia (paridade 1:1 com MAX_ACCUMULATED_CYCLES = 12 no servidor)
            int capMult = MaxAccumulatedCycles;
            long sovCap = (long)Math.Max(sov, (int)Math.Round(rawSov * galacticMult)) * capMult;
            long metCap = Math.Max(20L, (long)Math.Round(rawMet * galacticMult) * capMult);
            long minCap = Math.Max(20L, (long)Math.Round(rawMin * galacticMult) * capMult);
            long orgCap = Math.Max(20L, (long)Math.Round(rawOrg * galacticMult) * capMult);

            rec.AccumulatedSovereigns = (int)Math.Min(sovCap, Math.Max(0L, rec.AccumulatedSovereigns) + (long)sov * cyclesToProcess);
            rec.AccumulatedMetals = (int)Math.Min(metCap, Math.Max(0L, rec.AccumulatedMetals) + (long)met * cyclesToProcess);
            rec.AccumulatedMinerals = (int)Math.Min(minCap, Math.Max(0L, rec.AccumulatedMinerals) + (long)min * cyclesToProcess);
            rec.AccumulatedOrganic = (int)Math.Min(orgCap, Math.Max(0L, rec.AccumulatedOrganic) + (long)org * cyclesToProcess);
            return cyclesToProcess;
        }

        private void EnsureLastCompletedList()
        {
            if (LastCompletedUpgradePlanetIds == null)
                LastCompletedUpgradePlanetIds = new List<string>();
        }

        private static void ClearColonyUpgradeFields(PlanetConquestRecord rec)
        {
            if (rec == null) return;
            rec.UpgradingTargetLevel = 0;
            rec.UpgradeStartedAtIso = "";
            rec.UpgradeCompletesAtIso = "";
            rec.UpgradeTotalSeconds = 0f;
            rec.UpgradeRemainingSeconds = 0f;
        }

        public static float GetColonyUpgradeDurationSeconds(int nextLevel)
        {
            int clamped = Math.Max(2, Math.Min(MaxColonyLevel, nextLevel));
            switch (clamped)
            {
                case 2: return 30f;
                case 3: return 60f;
                case 4: return 120f;
                case 5: return 180f;
                default: return 180f;
            }
        }

        private bool CompleteSingleReadyUpgrade(
            PlanetConquestRecord rec,
            StarGalaxySystem effectiveGalaxy,
            Func<string, float> fortificationMitigationProvider,
            ref float? galacticMultCache,
            bool invokeEvent,
            out int completedLevel)
        {
            completedLevel = 0;
            if (rec == null || !rec.IsUpgrading) return false;
            int targetLevel = Math.Min(MaxColonyLevel, rec.UpgradingTargetLevel);
            if (!rec.IsConquered)
            {
                ClearColonyUpgradeFields(rec);
                return false;
            }

            if (!galacticMultCache.HasValue)
                galacticMultCache = GetGalacticConquestBonuses().PassiveProductionMultiplier;

            // Liquida ciclos pendentes no nível ANTIGO antes de promover ColonyLevel.
            SettleRecordPendingCycles(rec, effectiveGalaxy, deltaSeconds: 0f, galacticMultCache.Value, fortificationMitigationProvider);
            rec.ColonyLevel = Math.Max(rec.ColonyLevel, targetLevel);
            completedLevel = rec.ColonyLevel;
            ClearColonyUpgradeFields(rec);
            if (invokeEvent)
                OnColonyUpgradeCompleted?.Invoke(rec.PlanetId, completedLevel);
            return true;
        }

        private void TickAndCompleteUpgrades(
            DateTime nowUtc,
            float deltaSeconds,
            bool refreshFromUtc,
            StarGalaxySystem galaxy,
            Func<string, float> fortificationMitigationProvider,
            List<string> completedPlanetIds)
        {
            if (Records == null || Records.Count == 0) return;

            var effectiveGalaxy = galaxy ?? _lastGalaxy;
            float safeDt = deltaSeconds > 0f && IsFinite(deltaSeconds) ? deltaSeconds : 0f;
            float? galacticMultCache = null;
            List<(string planetId, int level)> completedEvents = null;

            for (int i = 0; i < Records.Count; i++)
            {
                var rec = Records[i];
                if (rec == null || !rec.IsUpgrading) continue;

                int clampedTarget = Math.Min(MaxColonyLevel, rec.UpgradingTargetLevel);
                if (!IsFinite(rec.UpgradeTotalSeconds) || rec.UpgradeTotalSeconds <= 0f)
                    rec.UpgradeTotalSeconds = GetColonyUpgradeDurationSeconds(clampedTarget);

                if (!IsFinite(rec.UpgradeRemainingSeconds) || rec.UpgradeRemainingSeconds < 0f)
                    rec.UpgradeRemainingSeconds = 0f;

                bool hasIso = TryParseUtcIso(rec.UpgradeCompletesAtIso, out var completesUtc);
                if (!hasIso && TryParseUtcIso(rec.UpgradeStartedAtIso, out var startedUtc))
                {
                    completesUtc = startedUtc.AddSeconds(rec.UpgradeTotalSeconds);
                    rec.UpgradeCompletesAtIso = completesUtc.ToString("O");
                    hasIso = true;
                }

                if (refreshFromUtc)
                {
                    if (hasIso)
                    {
                        double utcRem = (completesUtc - nowUtc).TotalSeconds;
                        rec.UpgradeRemainingSeconds = utcRem <= 0d
                            ? 0f
                            : (float)Math.Min(rec.UpgradeTotalSeconds, utcRem);
                    }
                    else if (rec.UpgradeRemainingSeconds > 0f)
                    {
                        rec.UpgradeRemainingSeconds = Math.Min(rec.UpgradeTotalSeconds, rec.UpgradeRemainingSeconds);
                        rec.UpgradeCompletesAtIso = nowUtc.AddSeconds(rec.UpgradeRemainingSeconds).ToString("O");
                    }
                }
                else
                {
                    float nextRem = Math.Max(0f, rec.UpgradeRemainingSeconds - safeDt);
                    if (hasIso)
                    {
                        double utcRem = Math.Max(0d, (completesUtc - nowUtc).TotalSeconds);
                        nextRem = (float)Math.Min(nextRem, utcRem);
                    }
                    rec.UpgradeRemainingSeconds = Math.Min(rec.UpgradeTotalSeconds, nextRem);
                }

                if (rec.UpgradeRemainingSeconds > 0f) continue;

                if (CompleteSingleReadyUpgrade(rec, effectiveGalaxy, fortificationMitigationProvider, ref galacticMultCache, invokeEvent: false, out int newLv))
                {
                    completedPlanetIds.Add(rec.PlanetId);
                    if (completedEvents == null) completedEvents = new List<(string, int)>();
                    completedEvents.Add((rec.PlanetId, newLv));
                }
            }

            if (completedEvents != null)
            {
                for (int i = 0; i < completedEvents.Count; i++)
                    OnColonyUpgradeCompleted?.Invoke(completedEvents[i].planetId, completedEvents[i].level);
            }
        }

        public bool CompleteReadyColonyUpgrades(DateTime utcNow, out List<string> completedPlanetIds)
            => CompleteReadyColonyUpgrades(utcNow, _lastGalaxy, fortificationMitigationProvider: null, out completedPlanetIds);

        public bool CompleteReadyColonyUpgrades(
            DateTime utcNow,
            StarGalaxySystem galaxy,
            Func<string, float> fortificationMitigationProvider,
            out List<string> completedPlanetIds)
        {
            completedPlanetIds = new List<string>();
            if (galaxy != null) _lastGalaxy = galaxy;
            var nowUtc = NormalizeUtc(utcNow);

            EnsureLastCompletedList();
            LastCompletedUpgradePlanetIds.Clear();
            TickAndCompleteUpgrades(nowUtc, deltaSeconds: 0f, refreshFromUtc: true, galaxy ?? _lastGalaxy, fortificationMitigationProvider, completedPlanetIds);
            if (completedPlanetIds.Count > 0)
                LastCompletedUpgradePlanetIds.AddRange(completedPlanetIds);

            return completedPlanetIds.Count > 0;
        }

        public List<string> CatchUpColonyUpgrades(DateTime utcNow)
            => CatchUpColonyUpgrades(utcNow, galaxy: null);

        public List<string> CatchUpColonyUpgrades(DateTime utcNow, StarGalaxySystem galaxy)
        {
            if (galaxy != null) _lastGalaxy = galaxy;
            CompleteReadyColonyUpgrades(utcNow, galaxy ?? _lastGalaxy, fortificationMitigationProvider: null, out var completed);
            return completed;
        }

        public int TickColonyProduction(
            float deltaSeconds,
            StarGalaxySystem galaxy,
            Func<string, float> fortificationMitigationProvider)
        {
            LastTickCoveredTerraNovaColony = false;
            EnsureLastCompletedList();
            LastCompletedUpgradePlanetIds.Clear();
            if (!IsFinite(deltaSeconds) || deltaSeconds <= 0f || Records == null)
                return 0;

            var nowUtc = DateTime.UtcNow;
            // Limpa cercos expirados ANTES de liquidar ciclos pendentes para nao penalizar producao com cerco vencido.
            ClearExpiredSieges(nowUtc);

            if (galaxy == null)
            {
                TickAndCompleteUpgrades(nowUtc, deltaSeconds, refreshFromUtc: false, _lastGalaxy, fortificationMitigationProvider, LastCompletedUpgradePlanetIds);
                return 0;
            }

            _lastGalaxy = galaxy;
            float galacticMult = GetGalacticConquestBonuses().PassiveProductionMultiplier;
            int cyclesCompleted = 0;
            for (int i = 0; i < Records.Count; i++)
            {
                var rec = Records[i];
                if (rec == null || !rec.IsConquered) continue;

                if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(rec.PlanetId))
                    LastTickCoveredTerraNovaColony = true;

                cyclesCompleted += SettleRecordPendingCycles(rec, galaxy, deltaSeconds, galacticMult, fortificationMitigationProvider);
            }

            // Liquida ciclos do período anterior ANTES de promover upgrades prontos.
            TickAndCompleteUpgrades(nowUtc, deltaSeconds, refreshFromUtc: false, galaxy, fortificationMitigationProvider, LastCompletedUpgradePlanetIds);
            return cyclesCompleted;
        }

        /// <summary>
        /// Gera renda passiva contínua legada de Minerais e Matéria Orgânica por hora de gameplay enquanto
        /// Terra Nova estiver conquistada, creditando unidades inteiras com acumulador fracionário preciso.
        /// Nota: quando <see cref="TickColonyProduction"/> já processa o mesmo tick para Terra Nova
        /// (<see cref="LastTickCoveredTerraNovaColony"/> == true), chamadores integrados devem pular este método
        /// para evitar crédito duplo; chamadas isoladas continuam funcionando normalmente.
        /// </summary>
        public bool TickTerraNovaPassiveIncome(float deltaSeconds, out int creditedMinerals, out int creditedOrganic)
        {
            creditedMinerals = 0;
            creditedOrganic = 0;
            if (!IsTerraNovaColonyProductionActive || !IsFinite(deltaSeconds) || deltaSeconds <= 0f) return false;

            float dt = Math.Min(deltaSeconds, 60f);
            float minPerHour = IsFinite(TerraNovaMineralsPerHour) && TerraNovaMineralsPerHour > 0f
                ? TerraNovaMineralsPerHour
                : DefaultTerraNovaMineralsPerHour;
            float orgPerHour = IsFinite(TerraNovaOrganicPerHour) && TerraNovaOrganicPerHour > 0f
                ? TerraNovaOrganicPerHour
                : DefaultTerraNovaOrganicPerHour;

            if (double.IsNaN(TerraNovaPassivePlaytimeSeconds) || double.IsInfinity(TerraNovaPassivePlaytimeSeconds) || TerraNovaPassivePlaytimeSeconds < 0d)
                TerraNovaPassivePlaytimeSeconds = 0d;
            if (!IsFinite(TerraNovaMineralsFractionalAccrual) || TerraNovaMineralsFractionalAccrual < 0f)
                TerraNovaMineralsFractionalAccrual = 0f;
            if (!IsFinite(TerraNovaOrganicFractionalAccrual) || TerraNovaOrganicFractionalAccrual < 0f)
                TerraNovaOrganicFractionalAccrual = 0f;

            TerraNovaPassivePlaytimeSeconds += dt;
            TerraNovaMineralsFractionalAccrual += (dt / 3600f) * minPerHour;
            TerraNovaOrganicFractionalAccrual += (dt / 3600f) * orgPerHour;

            if (TerraNovaMineralsFractionalAccrual >= 1f)
            {
                creditedMinerals = (int)Math.Floor(TerraNovaMineralsFractionalAccrual);
                TerraNovaMineralsFractionalAccrual -= creditedMinerals;
                TerraNovaTotalPassiveMineralsCredited += creditedMinerals;
            }

            if (TerraNovaOrganicFractionalAccrual >= 1f)
            {
                creditedOrganic = (int)Math.Floor(TerraNovaOrganicFractionalAccrual);
                TerraNovaOrganicFractionalAccrual -= creditedOrganic;
                TerraNovaTotalPassiveOrganicCredited += creditedOrganic;
            }

            if (creditedMinerals > 0 || creditedOrganic > 0)
            {
                TerraNovaLastAccrualTimestampIso = DateTime.UtcNow.ToString("O");
                return true;
            }
            return false;
        }

        public ColonyTributeSummary GetTotalPendingTributes()
        {
            var sum = new ColonyTributeSummary();
            if (Records == null) return sum;
            for (int i = 0; i < Records.Count; i++)
            {
                var rec = Records[i];
                if (rec == null || !rec.IsConquered || !rec.HasPendingTribute) continue;
                sum.PlanetsCollected++;
                sum.Sovereigns += rec.AccumulatedSovereigns;
                sum.Metals += rec.AccumulatedMetals;
                sum.Minerals += rec.AccumulatedMinerals;
                sum.Organic += rec.AccumulatedOrganic;
            }
            return sum;
        }

        public bool CollectTributes(string planetIdOrNull, out ColonyTributeSummary collected)
        {
            ClearExpiredSieges(DateTime.UtcNow);
            collected = new ColonyTributeSummary();
            if (Records == null) return false;

            for (int i = 0; i < Records.Count; i++)
            {
                var rec = Records[i];
                if (rec == null || !rec.IsConquered || !rec.HasPendingTribute) continue;
                if (!string.IsNullOrWhiteSpace(planetIdOrNull) &&
                    !string.Equals(rec.PlanetId, planetIdOrNull, StringComparison.OrdinalIgnoreCase))
                    continue;

                collected.PlanetsCollected++;
                collected.Sovereigns += rec.AccumulatedSovereigns;
                collected.Metals += rec.AccumulatedMetals;
                collected.Minerals += rec.AccumulatedMinerals;
                collected.Organic += rec.AccumulatedOrganic;

                rec.AccumulatedSovereigns = 0;
                rec.AccumulatedMetals = 0;
                rec.AccumulatedMinerals = 0;
                rec.AccumulatedOrganic = 0;
            }

            return collected.HasAny;
        }

        public static (int sovereigns, int metals, int minerals, int organic) GetColonyUpgradeCost(int currentLevel)
        {
            int lv = Math.Max(1, currentLevel);
            return (
                sovereigns: 380 * lv,
                metals: 14 * lv,
                minerals: 10 * lv,
                organic: 0
            );
        }

        public bool TryStartColonyUpgrade(
            string planetId,
            float currentGold,
            int currentMetals,
            int currentMinerals,
            int currentOrganic,
            DateTime utcNow,
            out float remainingGold,
            out int remainingMetals,
            out int remainingMinerals,
            out int remainingOrganic,
            out float durationSeconds,
            out string error)
            => TryStartColonyUpgrade(
                planetId, currentGold, currentMetals, currentMinerals, currentOrganic, utcNow,
                fortificationMitigationProvider: null,
                out remainingGold, out remainingMetals, out remainingMinerals, out remainingOrganic,
                out durationSeconds, out error);

        public bool TryStartColonyUpgrade(
            string planetId,
            float currentGold,
            int currentMetals,
            int currentMinerals,
            int currentOrganic,
            DateTime utcNow,
            Func<string, float> fortificationMitigationProvider,
            out float remainingGold,
            out int remainingMetals,
            out int remainingMinerals,
            out int remainingOrganic,
            out float durationSeconds,
            out string error)
        {
            remainingGold = currentGold;
            remainingMetals = currentMetals;
            remainingMinerals = currentMinerals;
            remainingOrganic = currentOrganic;
            durationSeconds = 0f;
            error = "";

            var nowUtc = NormalizeUtc(utcNow);
            var rec = GetRecord(planetId);
            if (rec == null || !rec.IsConquered)
            {
                error = "Conquiste este planeta primeiro para evoluir a colônia.";
                return false;
            }

            if (rec.IsUpgrading)
            {
                bool readyNow = TryParseUtcIso(rec.UpgradeCompletesAtIso, out var completesUtc)
                    ? nowUtc >= completesUtc
                    : (!IsFinite(rec.UpgradeRemainingSeconds) || rec.UpgradeRemainingSeconds <= 0f);
                if (readyNow)
                {
                    float? cachedMult = null;
                    EnsureLastCompletedList();
                    LastCompletedUpgradePlanetIds.Clear();
                    if (CompleteSingleReadyUpgrade(rec, _lastGalaxy, fortificationMitigationProvider, ref cachedMult, invokeEvent: false, out int newLv))
                    {
                        LastCompletedUpgradePlanetIds.Add(rec.PlanetId);
                        OnColonyUpgradeCompleted?.Invoke(rec.PlanetId, newLv);
                        error = rec.ColonyLevel >= MaxColonyLevel
                            ? $"Evolução concluída! Colônia atingiu o nível máximo (Nv. {MaxColonyLevel})."
                            : $"Evolução da colônia para Nv. {newLv} concluída! Confirme novamente para iniciar Nv. {newLv + 1}.";
                        return false;
                    }
                }
                else
                {
                    if (TryParseUtcIso(rec.UpgradeCompletesAtIso, out var activeCompletesUtc))
                    {
                        double utcRem = Math.Max(0d, (activeCompletesUtc - nowUtc).TotalSeconds);
                        rec.UpgradeRemainingSeconds = rec.UpgradeTotalSeconds > 0f && IsFinite(rec.UpgradeTotalSeconds)
                            ? (float)Math.Min(rec.UpgradeTotalSeconds, utcRem)
                            : (float)utcRem;
                    }
                    error = $"Evolução da colônia para Nv. {rec.UpgradingTargetLevel} já está em andamento.";
                    return false;
                }
            }

            if (rec.ColonyLevel >= MaxColonyLevel)
            {
                error = $"Colônia já está no nível máximo (Nv. {MaxColonyLevel}).";
                return false;
            }

            var (sov, met, min, org) = GetColonyUpgradeCost(rec.ColonyLevel);
            float safeGold = !IsFinite(currentGold) ? 0f : currentGold;
            if ((double)safeGold < sov || currentMetals < met || currentMinerals < min || (org > 0 && currentOrganic < org))
            {
                error = $"Para evoluir para Colônia Nv. {rec.ColonyLevel + 1} requer: {sov:N0} SOB, {met} Metais, {min} Minerais.";
                return false;
            }

            int targetLevel = rec.ColonyLevel + 1;
            durationSeconds = GetColonyUpgradeDurationSeconds(targetLevel);
            remainingGold = (float)((double)safeGold - sov);
            remainingMetals = currentMetals - met;
            remainingMinerals = currentMinerals - min;
            remainingOrganic = currentOrganic - org;

            rec.UpgradingTargetLevel = targetLevel;
            rec.UpgradeStartedAtIso = nowUtc.ToString("O");
            rec.UpgradeCompletesAtIso = nowUtc.AddSeconds(durationSeconds).ToString("O");
            rec.UpgradeTotalSeconds = durationSeconds;
            rec.UpgradeRemainingSeconds = durationSeconds;
            return true;
        }

        public bool TryCancelColonyUpgrade(
            string planetId,
            out int canceledTargetLevel,
            out int refundSovereigns,
            out int refundMetals,
            out int refundMinerals,
            out int refundOrganic)
            => TryCancelColonyUpgradeCore(
                planetId, checkCompletesIso: false, default,
                out canceledTargetLevel, out refundSovereigns, out refundMetals, out refundMinerals, out refundOrganic);

        public bool TryCancelColonyUpgrade(
            string planetId,
            DateTime utcNow,
            out int canceledTargetLevel,
            out int refundSovereigns,
            out int refundMetals,
            out int refundMinerals,
            out int refundOrganic)
            => TryCancelColonyUpgradeCore(
                planetId, checkCompletesIso: true, NormalizeUtc(utcNow),
                out canceledTargetLevel, out refundSovereigns, out refundMetals, out refundMinerals, out refundOrganic);

        private bool TryCancelColonyUpgradeCore(
            string planetId,
            bool checkCompletesIso,
            DateTime nowUtc,
            out int canceledTargetLevel,
            out int refundSovereigns,
            out int refundMetals,
            out int refundMinerals,
            out int refundOrganic)
        {
            canceledTargetLevel = 0;
            refundSovereigns = 0;
            refundMetals = 0;
            refundMinerals = 0;
            refundOrganic = 0;

            var rec = GetRecord(planetId);
            if (rec == null || !rec.IsConquered || !rec.IsUpgrading)
                return false;

            // Impede reembolso de 75% sobre upgrades ja concluidos/vencidos.
            if (!IsFinite(rec.UpgradeRemainingSeconds) || rec.UpgradeRemainingSeconds <= 0f)
                return false;
            if (checkCompletesIso
                && TryParseUtcIso(rec.UpgradeCompletesAtIso, out var completesUtc)
                && nowUtc >= completesUtc)
            {
                return false;
            }

            canceledTargetLevel = rec.UpgradingTargetLevel;
            int paidFromLevel = Math.Max(1, canceledTargetLevel - 1);
            var (sov, met, min, org) = GetColonyUpgradeCost(paidFromLevel);
            refundSovereigns = (int)Math.Floor(sov * (double)ColonyUpgradeCancelRefundRatio);
            refundMetals = (int)Math.Floor(met * (double)ColonyUpgradeCancelRefundRatio);
            refundMinerals = (int)Math.Floor(min * (double)ColonyUpgradeCancelRefundRatio);
            refundOrganic = (int)Math.Floor(org * (double)ColonyUpgradeCancelRefundRatio);
            ClearColonyUpgradeFields(rec);
            return true;
        }

        public bool TryUpgradeColony(
            string planetId,
            InventorySystem inv,
            ResourceMineSystem resources,
            out string reason)
            => TryUpgradeColony(planetId, inv, resources, galaxy: null, fortificationMitigationProvider: null, out reason);

        public bool TryUpgradeColony(
            string planetId,
            InventorySystem inv,
            ResourceMineSystem resources,
            StarGalaxySystem galaxy,
            out string reason)
            => TryUpgradeColony(planetId, inv, resources, galaxy, fortificationMitigationProvider: null, out reason);

        public bool TryUpgradeColony(
            string planetId,
            InventorySystem inv,
            ResourceMineSystem resources,
            StarGalaxySystem galaxy,
            Func<string, float> fortificationMitigationProvider,
            out string reason)
        {
            var rec = GetRecord(planetId);
            if (rec == null || !rec.IsConquered)
            {
                reason = "Conquiste este planeta primeiro para evoluir a colônia.";
                return false;
            }
            if (rec.IsUpgrading)
            {
                reason = $"Evolução da colônia para Nv. {rec.UpgradingTargetLevel} já está em andamento.";
                return false;
            }
            if (rec.ColonyLevel >= MaxColonyLevel)
            {
                reason = $"Colônia já está no nível máximo (Nv. {MaxColonyLevel}).";
                return false;
            }

            var (sov, met, min, org) = GetColonyUpgradeCost(rec.ColonyLevel);
            if (inv == null || resources == null)
            {
                reason = "Sistemas de inventário/recursos indisponíveis.";
                return false;
            }
            if (!CanAfford(inv, resources, sov, met, min, org))
            {
                reason = $"Para evoluir para Colônia Nv. {rec.ColonyLevel + 1} requer: {sov:N0} SOB, {met} Metais, {min} Minerais.";
                return false;
            }

            if (galaxy != null) _lastGalaxy = galaxy;
            var effectiveGalaxy = galaxy ?? _lastGalaxy;
            Spend(inv, resources, sov, met, min, org);
            // Liquida ciclos pendentes no nível ANTIGO antes de incrementar ColonyLevel (paridade com Server/planet_conquest.mjs:1760).
            ClearExpiredSieges(DateTime.UtcNow);
            float galacticMult = GetGalacticConquestBonuses().PassiveProductionMultiplier;
            SettleRecordPendingCycles(rec, effectiveGalaxy, deltaSeconds: 0f, galacticMult, fortificationMitigationProvider);
            rec.ColonyLevel++;
            if (rec.UpgradingTargetLevel > 0 && rec.ColonyLevel >= rec.UpgradingTargetLevel)
                ClearColonyUpgradeFields(rec);

            reason = $"Colônia evoluída para Nível {rec.ColonyLevel}! Produção passiva de recursos e SOB ampliada.";
            OnColonyUpgradeCompleted?.Invoke(rec.PlanetId, rec.ColonyLevel);
            return true;
        }

        /// <summary>Checagem única de custo da colônia (SOB + Metais/Minerais/Orgânicos), usada por upgrades e pelo Modo Construção.</summary>
        public static bool CanAfford(InventorySystem inv, ResourceMineSystem resources, int sovereigns, int metals, int minerals, int organic)
        {
            if (inv == null || resources == null) return false;
            if (sovereigns < 0 || metals < 0 || minerals < 0 || organic < 0) return false;
            return inv.Gold >= sovereigns && resources.Metals >= metals && resources.Minerals >= minerals && (organic <= 0 || resources.OrganicMatter >= organic);
        }

        /// <summary>Debita o custo já validado por <see cref="CanAfford"/>.</summary>
        public static void Spend(InventorySystem inv, ResourceMineSystem resources, int sovereigns, int metals, int minerals, int organic)
        {
            if (inv == null || resources == null) return;
            int safeSov = Math.Max(0, sovereigns);
            int safeMet = Math.Max(0, metals);
            int safeMin = Math.Max(0, minerals);
            int safeOrg = Math.Max(0, organic);
            inv.Gold -= safeSov;
            if (safeMet > 0) resources.ConsumeResource(PlanetResourceType.Metals, safeMet, inv);
            if (safeMin > 0) resources.ConsumeResource(PlanetResourceType.Minerals, safeMin, inv);
            if (safeOrg > 0) resources.ConsumeResource(PlanetResourceType.OrganicMatter, safeOrg, inv);
        }

        public static string GetStageLabel(PlanetConquestStage stage)
            => GetStageLabel(stage, groundBattleWon: false);

        public static string GetStageLabel(PlanetConquestRecord record)
            => record == null
                ? GetStageLabel(PlanetConquestStage.Unexplored, groundBattleWon: false)
                : GetStageLabel(record.Stage, record.GroundBattleWon);

        public static string GetStageLabel(PlanetConquestStage stage, bool groundBattleWon)
        {
            switch (stage)
            {
                case PlanetConquestStage.OrbitalContested:
                    return LocalizationCatalog.T("ÓRBITA HOSTIL", "HOSTILE ORBIT");
                case PlanetConquestStage.GroundConquestBattle:
                    return LocalizationCatalog.T("CONQUISTA (RTS)", "CONQUEST (RTS)");
                case PlanetConquestStage.ReadyForMothershipLanding:
                    return groundBattleWon
                        ? LocalizationCatalog.T("POUSAR NAVE-MÃE", "LAND MOTHERSHIP")
                        : LocalizationCatalog.T("BATALHA RTS PENDENTE", "RTS BATTLE PENDING");
                case PlanetConquestStage.Conquered:
                    return LocalizationCatalog.T("CONQUISTADO", "CONQUERED");
                default:
                    return LocalizationCatalog.T("INEXPLORADO", "UNEXPLORED");
            }
        }

        public static string GetNextObjectiveText(PlanetNode planet, PlanetConquestRecord record)
        {
            string name = planet != null ? planet.Name : (record != null ? record.PlanetId : "Planeta");
            if (record == null)
                return $"Selecione {name} no Mapa Estelar para iniciar a conquista.";

            switch (record.Stage)
            {
                case PlanetConquestStage.OrbitalContested:
                    return $"Romper bloqueio orbital de {name} no Voo Espacial 3D";
                case PlanetConquestStage.GroundConquestBattle:
                    return $"Vencer a Batalha de Conquista Planetária (Base ANU vs Base Arconde) em {name}";
                case PlanetConquestStage.ReadyForMothershipLanding:
                    return record.GroundBattleWon
                        ? $"Base Arconde derrotada em {name}! Convoque a Nave-Mãe [L] para fundar sua base"
                        : $"Órbita limpa em {name}! Vença a Batalha de Conquista Planetária [C] para liberar sua base";
                case PlanetConquestStage.Conquered:
                    return $"Colônia ativa em {name} (Nv. {record.ColonyLevel}) — Modo Base e coletores Warcraft ativos";
                default:
                    return $"Explorar {name} a partir do Mapa Estelar da Nave-Mãe";
            }
        }

        public static int GetRarityMultiplier(PlanetRarity rarity)
        {
            if (rarity == PlanetRarity.Legendary) return 3;
            if (rarity == PlanetRarity.Rare) return 2;
            return 1;
        }

        /// <summary>
        /// Formula unica oficial de recompensas de batalha RTS (Conquista Planetaria).
        /// Mantida identica a <c>computeBattleRewards</c> em <c>Server/planet_conquest.mjs</c>.
        /// </summary>
        public static ConquestBattleReward ComputeBattleRewards(
            PlanetRarity rarity,
            int dangerLevel,
            bool won,
            int creepsKilled = 0,
            int relaysCaptured = 0,
            int generalsDefeated = 0,
            int troopsTrained = 0)
        {
            int rarityMult = GetRarityMultiplier(rarity);
            int danger = Math.Max(1, dangerLevel);
            int creeps = Math.Max(0, Math.Min(500, creepsKilled));
            int relays = Math.Max(0, Math.Min(20, relaysCaptured));
            int generals = Math.Max(0, Math.Min(10, generalsDefeated));
            int troops = Math.Max(0, Math.Min(200, troopsTrained));

            if (!won)
            {
                return new ConquestBattleReward
                {
                    Sovereigns = 40 * danger + Math.Min(60, creeps / 2),
                    Metals = 2,
                    Minerals = 2,
                    Organic = 1,
                    CrystalDust = 5
                };
            }

            return new ConquestBattleReward
            {
                Sovereigns = 180 * rarityMult + 120 * danger + Math.Min(200, creeps) * 4 + relays * 35 + generals * 120,
                Metals = 10 + rarityMult * 6 + creeps / 8 + generals * 4,
                Minerals = 8 + rarityMult * 5 + relays * 3 + generals * 3,
                Organic = 6 + rarityMult * 4 + troops / 10,
                CrystalDust = 25 + rarityMult * 20 + danger * 10 + generals * 25
            };
        }

        /// <summary>
        /// Recompensa reduzida (20% com teto fixo) para vitórias repetidas em planetas já conquistados,
        /// impedindo farm infinito de espólios de primeira conquista.
        /// </summary>
        public static ConquestBattleReward ComputeRepeatSkirmishRewards(
            PlanetRarity rarity,
            int dangerLevel,
            int bonusMetals = 0,
            int bonusMinerals = 0,
            int bonusOrganic = 0)
        {
            var canonical = ComputeBattleRewards(rarity, dangerLevel, won: true);
            int baseMet = Math.Max(canonical.Metals, Math.Max(0, bonusMetals));
            int baseMin = Math.Max(canonical.Minerals, Math.Max(0, bonusMinerals));
            int baseOrg = Math.Max(canonical.Organic, Math.Max(0, bonusOrganic));
            return new ConquestBattleReward
            {
                Sovereigns = Math.Min(RepeatSkirmishMaxSovereigns, Math.Max(20, (int)Math.Round(canonical.Sovereigns * RepeatSkirmishRewardFactor))),
                CrystalDust = Math.Min(RepeatSkirmishMaxCrystalDust, Math.Max(5, (int)Math.Round(canonical.CrystalDust * RepeatSkirmishRewardFactor))),
                Metals = Math.Min(RepeatSkirmishMaxMetals, Math.Max(1, (int)Math.Round(baseMet * RepeatSkirmishRewardFactor))),
                Minerals = Math.Min(RepeatSkirmishMaxMinerals, Math.Max(1, (int)Math.Round(baseMin * RepeatSkirmishRewardFactor))),
                Organic = Math.Min(RepeatSkirmishMaxOrganic, Math.Max(1, (int)Math.Round(baseOrg * RepeatSkirmishRewardFactor)))
            };
        }
    }
}
