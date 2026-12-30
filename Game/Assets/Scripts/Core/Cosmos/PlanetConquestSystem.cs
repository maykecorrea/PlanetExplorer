using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;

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

        public bool IsConquered => Stage == PlanetConquestStage.Conquered;
        public bool IsFirstBase => IsConquered && ConqueredOrder == 1;
        public int TotalPendingResources => AccumulatedMetals + AccumulatedMinerals + AccumulatedOrganic;
        public bool HasPendingTribute => AccumulatedSovereigns > 0 || TotalPendingResources > 0;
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
        public int ColonyLevel = 1;
        public string AttackerGeneralId = "";
        public string TriggeredTimestampIso = "";
        public float TributePenaltyFactor = PlanetConquestManager.SiegeTributeMultiplier;
        public PlanetRarity PlanetRarity = PlanetRarity.Common;
        public int PlanetDangerLevel = 1;
        public bool Active = true;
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
        public const int MaxColonyLevel = 5;
        public const int MinColonyLevelForSiege = 2;
        public const float SiegeTributeMultiplier = 0.5f;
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

        public PlanetConquestRecord GetOrCreateRecord(PlanetNode planet)
        {
            if (planet == null || string.IsNullOrWhiteSpace(planet.PlanetId)) return null;
            var existing = GetRecord(planet.PlanetId);
            if (existing != null) return existing;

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
        {
            if (string.IsNullOrWhiteSpace(planetId)) return;
            var planet = galaxy != null ? galaxy.GetPlanet(planetId) : null;
            var rec = planet != null ? GetOrCreateRecord(planet) : GetRecord(planetId);
            if (rec == null)
            {
                rec = new PlanetConquestRecord { PlanetId = planetId };
                if (Records == null) Records = new List<PlanetConquestRecord>();
                Records.Add(rec);
            }

            if (!rec.IsConquered)
            {
                rec.OrbitCleared = true;
                rec.GroundBattleWon = true;
                rec.MothershipLanded = true;
                rec.Stage = PlanetConquestStage.Conquered;
                rec.ConqueredOrder = Math.Max(1, TotalConqueredCount);
                if (string.IsNullOrEmpty(rec.ConqueredTimestampIso))
                    rec.ConqueredTimestampIso = DateTime.UtcNow.ToString("O");
            }

            if (string.IsNullOrEmpty(FirstBasePlanetId))
                FirstBasePlanetId = rec.PlanetId;
            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(rec.PlanetId))
                TerraNovaConquered = true;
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
        /// Hook oficial para o futuro Sistema de Combate Cósmico: ao vencer em órbita,
        /// chama este método para liberar o desembarque de conquista na superfície.
        /// </summary>
        public bool MarkOrbitalPhaseCleared(string planetId, StarGalaxySystem galaxy, out string reason)
        {
            if (string.IsNullOrWhiteSpace(planetId))
            {
                reason = "Planeta inválido.";
                return false;
            }

            var planet = galaxy != null ? galaxy.GetPlanet(planetId) : null;
            var rec = planet != null ? GetOrCreateRecord(planet) : GetRecord(planetId);
            if (rec == null)
            {
                reason = "Registro de conquista não encontrado.";
                return false;
            }

            rec.OrbitCleared = true;
            if (planet != null) planet.OrbitalDefenseCleared = true;

            if (rec.Stage == PlanetConquestStage.Unexplored || rec.Stage == PlanetConquestStage.OrbitalContested)
                rec.Stage = PlanetConquestStage.ReadyForMothershipLanding;

            string pName = planet != null ? planet.Name : planetId;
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
        {
            reward = null;
            if (planet == null)
            {
                reason = "Planeta inválido para fundação da base.";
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
                return false;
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
            int order = TotalConqueredCount + 1;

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
        /// Verifica se há cerco ativo ou dispara um novo alerta de cerco em colônias conquistadas de Nv. 2+.
        /// Enquanto cercada, o tributo cai pela metade (50%), mas a base NUNCA é deletada ou destruída.
        /// </summary>
        public bool TriggerOrCheckColonySiege(string planetId, StarGalaxySystem galaxy, out ColonySiegeAlert alert)
        {
            if (ActiveSieges == null) ActiveSieges = new List<ColonySiegeAlert>();
            alert = GetActiveSiege(planetId);
            if (alert != null) return true;

            var rec = GetRecord(planetId);
            if (rec == null || !rec.IsConquered || rec.ColonyLevel < MinColonyLevelForSiege)
                return false;

            var planet = galaxy != null ? galaxy.GetPlanetOrSecret(planetId) : null;
            string pName = planet != null ? planet.Name : rec.PlanetId;
            string attackerId = !string.IsNullOrEmpty(rec.DefendingArchonGeneralId)
                ? rec.DefendingArchonGeneralId
                : (rec.ColonyLevel >= 4 ? "gen_archon_nyxara" : "gen_archon_vorath");

            alert = new ColonySiegeAlert
            {
                PlanetId = rec.PlanetId,
                PlanetName = pName,
                ColonyLevel = rec.ColonyLevel,
                AttackerGeneralId = attackerId,
                TriggeredTimestampIso = DateTime.UtcNow.ToString("O"),
                TributePenaltyFactor = SiegeTributeMultiplier,
                PlanetRarity = planet != null ? planet.Rarity : PlanetRarity.Common,
                PlanetDangerLevel = planet != null ? Math.Max(1, planet.DangerLevel) : 1,
                Active = true
            };
            ActiveSieges.Add(alert);
            return true;
        }

        /// <summary>
        /// Encerra o cerco da colônia após vitória defensiva e concede recompensas escaladas por raridade e perigo do planeta
        /// (mantendo o piso base para Common/Perigo 1).
        /// </summary>
        public bool ResolveColonySiegeVictory(string planetId, out ColonySiegeReward reward, out string reason)
            => ResolveColonySiegeVictory(planetId, galaxy: null, out reward, out reason);

        public bool ResolveColonySiegeVictory(string planetId, StarGalaxySystem galaxy, out ColonySiegeReward reward, out string reason)
        {
            reward = null;
            var siege = GetActiveSiege(planetId);
            if (siege == null)
            {
                reason = "Nenhum cerco ativo nesta colônia.";
                return false;
            }

            siege.Active = false;
            ActiveSieges.Remove(siege);

            var rec = GetRecord(planetId);
            int lv = rec != null ? Math.Max(1, rec.ColonyLevel) : Math.Max(1, siege.ColonyLevel);
            string pName = !string.IsNullOrWhiteSpace(siege.PlanetName) ? siege.PlanetName : planetId;

            var planet = galaxy != null ? galaxy.GetPlanetOrSecret(siege.PlanetId) : null;
            var rarity = planet != null ? planet.Rarity : siege.PlanetRarity;
            int danger = Math.Max(1, planet != null ? planet.DangerLevel : siege.PlanetDangerLevel);
            int rarityMult = GetRarityMultiplier(rarity);
            // Common/Danger 1 => 1.0x (piso exato legado); Rare/Legendary e perigo maior escalam acima do piso.
            float scale = 1f + (rarityMult - 1) * 0.35f + (danger - 1) * 0.15f;

            int baseSov = 260 + lv * 140;
            int baseDust = 35 + lv * 20;
            int baseMet = 6 + lv * 4;
            int baseMin = 6 + lv * 4;
            int baseOrg = 4 + lv * 3;

            reward = new ColonySiegeReward
            {
                PlanetId = siege.PlanetId,
                PlanetName = pName,
                Sovereigns = Math.Max(baseSov, (int)Math.Round(baseSov * scale)),
                CrystalDust = Math.Max(baseDust, (int)Math.Round(baseDust * scale)),
                Metals = Math.Max(baseMet, (int)Math.Round(baseMet * scale)),
                Minerals = Math.Max(baseMin, (int)Math.Round(baseMin * scale)),
                Organic = Math.Max(baseOrg, (int)Math.Round(baseOrg * scale))
            };

            reason = $"Cerco repelido em {pName}! Tributo integral restaurado (+{reward.Sovereigns} SOB, +{reward.CrystalDust} Pó de Cristal).";
            return true;
        }

        /// <summary>
        /// Acumula produção passiva em tempo real em todos os planetas conquistados.
        /// Aplica o bônus galáctico (+4%/colônia) e a penalidade de 50% caso a colônia esteja sob cerco.
        /// Marca <see cref="LastTickCoveredTerraNovaColony"/> quando Terra Nova conquistada foi processada neste tick.
        /// Retorna quantos ciclos foram fechados neste tick.
        /// </summary>
        public int TickColonyProduction(float deltaSeconds, StarGalaxySystem galaxy)
        {
            LastTickCoveredTerraNovaColony = false;
            if (deltaSeconds <= 0f || Records == null || galaxy == null) return 0;

            float galacticMult = GetGalacticConquestBonuses().PassiveProductionMultiplier;
            int cyclesCompleted = 0;
            for (int i = 0; i < Records.Count; i++)
            {
                var rec = Records[i];
                if (rec == null || !rec.IsConquered) continue;

                if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(rec.PlanetId))
                    LastTickCoveredTerraNovaColony = true;

                rec.ProductionTimerSeconds += deltaSeconds;
                while (rec.ProductionTimerSeconds >= ProductionCycleSeconds)
                {
                    rec.ProductionTimerSeconds -= ProductionCycleSeconds;
                    var planet = galaxy.GetPlanet(rec.PlanetId);
                    var (rawSov, rawMet, rawMin, rawOrg) = ComputeCycleYield(planet, rec.ColonyLevel);
                    float mult = galacticMult * (IsPlanetUnderSiege(rec.PlanetId) ? SiegeTributeMultiplier : 1f);

                    int sov = rawSov > 0 ? Math.Max(1, (int)Math.Round(rawSov * mult)) : 0;
                    int met = rawMet > 0 ? Math.Max(1, (int)Math.Round(rawMet * mult)) : 0;
                    int min = rawMin > 0 ? Math.Max(1, (int)Math.Round(rawMin * mult)) : 0;
                    int org = rawOrg > 0 ? Math.Max(1, (int)Math.Round(rawOrg * mult)) : 0;

                    // Teto de armazenamento por colônia (até 12 ciclos acumulados sobre a produção base)
                    int capMult = 12;
                    int sovCap = Math.Max(sov, (int)Math.Round(rawSov * galacticMult)) * capMult;
                    int metCap = Math.Max(20, (int)Math.Round(rawMet * galacticMult) * capMult);
                    int minCap = Math.Max(20, (int)Math.Round(rawMin * galacticMult) * capMult);
                    int orgCap = Math.Max(20, (int)Math.Round(rawOrg * galacticMult) * capMult);

                    rec.AccumulatedSovereigns = Math.Min(sovCap, rec.AccumulatedSovereigns + sov);
                    rec.AccumulatedMetals = Math.Min(metCap, rec.AccumulatedMetals + met);
                    rec.AccumulatedMinerals = Math.Min(minCap, rec.AccumulatedMinerals + min);
                    rec.AccumulatedOrganic = Math.Min(orgCap, rec.AccumulatedOrganic + org);
                    cyclesCompleted++;
                }
            }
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
            if (!TerraNovaConquered || deltaSeconds <= 0f) return false;

            float dt = Math.Min(deltaSeconds, 60f);
            float minPerHour = TerraNovaMineralsPerHour > 0f ? TerraNovaMineralsPerHour : DefaultTerraNovaMineralsPerHour;
            float orgPerHour = TerraNovaOrganicPerHour > 0f ? TerraNovaOrganicPerHour : DefaultTerraNovaOrganicPerHour;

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

        public bool TryUpgradeColony(
            string planetId,
            InventorySystem inv,
            ResourceMineSystem resources,
            out string reason)
        {
            var rec = GetRecord(planetId);
            if (rec == null || !rec.IsConquered)
            {
                reason = "Conquiste este planeta primeiro para evoluir a colônia.";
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

            Spend(inv, resources, sov, met, min, org);
            rec.ColonyLevel++;

            reason = $"Colônia evoluída para Nível {rec.ColonyLevel}! Produção passiva de recursos e SOB ampliada.";
            return true;
        }

        /// <summary>Checagem única de custo da colônia (SOB + Metais/Minerais/Orgânicos), usada por upgrades e pelo Modo Construção.</summary>
        public static bool CanAfford(InventorySystem inv, ResourceMineSystem resources, int sovereigns, int metals, int minerals, int organic)
        {
            if (inv == null || resources == null) return false;
            return inv.Gold >= sovereigns && resources.Metals >= metals && resources.Minerals >= minerals && (organic <= 0 || resources.OrganicMatter >= organic);
        }

        /// <summary>Debita o custo já validado por <see cref="CanAfford"/>.</summary>
        public static void Spend(InventorySystem inv, ResourceMineSystem resources, int sovereigns, int metals, int minerals, int organic)
        {
            inv.Gold -= sovereigns;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);
            if (organic > 0) resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
        }

        public static string GetStageLabel(PlanetConquestStage stage)
        {
            switch (stage)
            {
                case PlanetConquestStage.OrbitalContested:
                    return LocalizationCatalog.T("ÓRBITA HOSTIL", "HOSTILE ORBIT");
                case PlanetConquestStage.GroundConquestBattle:
                    return LocalizationCatalog.T("CONQUISTA (RTS)", "CONQUEST (RTS)");
                case PlanetConquestStage.ReadyForMothershipLanding:
                    return LocalizationCatalog.T("POUSAR NAVE-MÃE", "LAND MOTHERSHIP");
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
