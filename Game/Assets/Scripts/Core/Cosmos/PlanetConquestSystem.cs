using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Etapas oficiais do ciclo de conquista planetária (100% desacoplado do sistema de combate espacial):
    /// Inexplorado -> Órbita Contestada (hook futuro do Combate Cósmico) -> Superfície Contestada
    /// (limpar guardiões do terreno) -> Pronto para Pouso da Nave-Mãe (Gota d'Água -> QG) -> Conquistado (Colônia ativa).
    /// </summary>
    public enum PlanetConquestStage
    {
        Unexplored = 0,
        OrbitalContested = 1,
        SurfaceLandingContested = 2,
        ReadyForMothershipLanding = 3,
        Conquered = 4
    }

    [Serializable]
    public class PlanetConquestRecord
    {
        public string PlanetId;
        public PlanetConquestStage Stage = PlanetConquestStage.Unexplored;
        public bool OrbitCleared;
        public int RequiredGuardianClears = 2;
        public int GuardiansDefeated;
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
        public int GuardiansRemaining => Math.Max(0, RequiredGuardianClears - GuardiansDefeated);
        public float SurfaceClearProgress01 =>
            RequiredGuardianClears <= 0
                ? 1f
                : Math.Max(0f, Math.Min(1f, (float)GuardiansDefeated / RequiredGuardianClears));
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

    /// <summary>
    /// Gerenciador mestre da conquista de planetas e produção passiva das colônias.
    /// Linha oficial: F1 (Khar-Dûn) -> Nave-Mãe -> Conquista da 1ª Base (Terra Nova) -> Expansão Galáctica.
    /// O estágio <see cref="PlanetConquestStage.OrbitalContested"/> expõe o hook
    /// <see cref="MarkOrbitalPhaseCleared"/> pronto para o futuro sistema de Combate Cósmico plugar direto.
    /// </summary>
    [Serializable]
    public class PlanetConquestManager
    {
        public const string RecommendedFirstBasePlanetId = "planet_terra_verde";
        public const string Chapter01OriginPlanetId = "planet_khardun";
        public const float ProductionCycleSeconds = 60f;
        public const int MaxColonyLevel = 5;

        public List<PlanetConquestRecord> Records = new List<PlanetConquestRecord>();
        public string ActiveConquestPlanetId = "";
        public string FirstBasePlanetId = "";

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
            if (galaxy == null || galaxy.Planets == null) return;

            for (int i = 0; i < galaxy.Planets.Count; i++)
            {
                var p = galaxy.Planets[i];
                if (p == null || string.IsNullOrWhiteSpace(p.PlanetId)) continue;
                GetOrCreateRecord(p);
            }
        }

        public void ResetForNewCampaign(StarGalaxySystem galaxy)
        {
            Records = new List<PlanetConquestRecord>();
            ActiveConquestPlanetId = "";
            FirstBasePlanetId = "";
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

            int guardians = ComputeRequiredGuardians(planet);
            bool orbitCleared = isRecommendedFirstBase || isOriginKharDun || planet.OrbitalDefenseCleared || !planet.IsColonized;

            PlanetConquestStage initialStage;
            if (isOriginKharDun)
                initialStage = PlanetConquestStage.Unexplored;
            else if (isRecommendedFirstBase)
                initialStage = PlanetConquestStage.SurfaceLandingContested;
            else
                initialStage = orbitCleared ? PlanetConquestStage.SurfaceLandingContested : PlanetConquestStage.OrbitalContested;

            var rec = new PlanetConquestRecord
            {
                PlanetId = planet.PlanetId,
                Stage = initialStage,
                OrbitCleared = orbitCleared,
                RequiredGuardianClears = guardians,
                GuardiansDefeated = 0,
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

        public static int ComputeRequiredGuardians(PlanetNode planet)
        {
            if (planet == null) return 2;
            if (string.Equals(planet.PlanetId, RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase))
                return 2; // 1ª Base acessível: 2 confrontos de purificação antes de pousar a Nave-Mãe
            int baseCount = planet.Rarity == PlanetRarity.Legendary ? 4
                          : planet.Rarity == PlanetRarity.Rare ? 3
                          : 2;
            return Math.Max(2, Math.Min(5, baseCount + Math.Max(0, planet.DangerLevel - 1) / 2));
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
                rec.GuardiansDefeated = Math.Max(rec.GuardiansDefeated, rec.RequiredGuardianClears);
                rec.MothershipLanded = true;
                rec.Stage = PlanetConquestStage.Conquered;
                rec.ConqueredOrder = Math.Max(1, TotalConqueredCount);
                if (string.IsNullOrEmpty(rec.ConqueredTimestampIso))
                    rec.ConqueredTimestampIso = DateTime.UtcNow.ToString("O");
            }

            if (string.IsNullOrEmpty(FirstBasePlanetId))
                FirstBasePlanetId = rec.PlanetId;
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
                    ? PlanetConquestStage.SurfaceLandingContested
                    : PlanetConquestStage.OrbitalContested;
            }

            if (rec.Stage == PlanetConquestStage.OrbitalContested && planet.OrbitalDefenseCleared)
            {
                rec.OrbitCleared = true;
                rec.Stage = PlanetConquestStage.SurfaceLandingContested;
            }

            resultingStage = rec.Stage;

            if (rec.Stage == PlanetConquestStage.OrbitalContested)
            {
                reason = $"Órbita de {planet.Name} sob patrulha hostil! Sistema de Combate Cósmico pronto para romper o bloqueio orbital.";
                return true;
            }

            if (rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
            {
                reason = $"Zona de pouso em {planet.Name} purificada! Convoque a Nave-Mãe (Gota d'Água) para fundar sua base.";
                return true;
            }

            reason = $"Desembarque de Conquista em {planet.Name}: derrote {rec.GuardiansRemaining} Guardião(ões) para liberar o pouso da Nave-Mãe!";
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
                rec.Stage = PlanetConquestStage.SurfaceLandingContested;

            string pName = planet != null ? planet.Name : planetId;
            reason = $"Órbita de {pName} limpa! Desembarque liberado para purificar {rec.GuardiansRemaining} Guardião(ões) na superfície.";
            return true;
        }

        /// <summary>
        /// Registra Guardiões do Território abatidos durante a fase de superfície da conquista.
        /// Ao zerar os guardiões restantes, libera o Sinalizador de Pouso da Nave-Mãe (Gota d'Água).
        /// </summary>
        public bool RegisterSurfaceGuardianDefeated(
            string planetId,
            int count,
            out bool readyForLanding,
            out string reason)
        {
            readyForLanding = false;
            if (string.IsNullOrWhiteSpace(planetId) || count <= 0)
            {
                reason = "Nenhum guardião registrado.";
                return false;
            }

            var rec = GetRecord(planetId);
            if (rec == null)
            {
                reason = "Planeta sem operação de conquista registrada.";
                return false;
            }

            if (rec.IsConquered)
            {
                reason = "Este planeta já está conquistado.";
                return false;
            }

            if (rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
            {
                readyForLanding = true;
                reason = "Zona de pouso já purificada! Pouse a Nave-Mãe (Gota d'Água) para fundar a base.";
                return true;
            }

            if (rec.Stage == PlanetConquestStage.OrbitalContested)
            {
                reason = "Limpe a órbita do planeta antes da fase terrestre.";
                return false;
            }

            rec.Stage = PlanetConquestStage.SurfaceLandingContested;
            rec.GuardiansDefeated = Math.Min(rec.RequiredGuardianClears, rec.GuardiansDefeated + count);

            if (rec.GuardiansRemaining <= 0)
            {
                rec.Stage = PlanetConquestStage.ReadyForMothershipLanding;
                readyForLanding = true;
                reason = "TERRENO PURIFICADO! Sinalizador de Colonização ativo — pressione [L] ou clique em CONVOCAR NAVE-MÃE para pousar e fundar a base!";
                return true;
            }

            reason = $"Guardião do Território derrotado ({rec.GuardiansDefeated}/{rec.RequiredGuardianClears})! Faltam {rec.GuardiansRemaining} para liberar o pouso da Nave-Mãe.";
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

            if (rec.Stage != PlanetConquestStage.ReadyForMothershipLanding)
            {
                reason = rec.Stage == PlanetConquestStage.OrbitalContested
                    ? $"Rompa primeiro o bloqueio orbital de {planet.Name}!"
                    : $"Purifique primeiro os {rec.GuardiansRemaining} Guardião(ões) restantes em {planet.Name} antes de pousar a Nave-Mãe!";
                return false;
            }

            bool isFirst = !HasFirstBase;
            int order = TotalConqueredCount + 1;

            rec.OrbitCleared = true;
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
                ? $"1ª BASE FUNDADA EM {planet.Name.ToUpperInvariant()}! Quartel General, Coletores Gravitacionais, Mina e Hangar desbloqueados!"
                : $"COLÔNIA #{order} FUNDADA EM {planet.Name.ToUpperInvariant()}! Produção passiva de recursos e Soberanos ativada!";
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
        /// Acumula produção passiva em tempo real em todos os planetas conquistados.
        /// Retorna quantos ciclos foram fechados neste tick.
        /// </summary>
        public int TickColonyProduction(float deltaSeconds, StarGalaxySystem galaxy)
        {
            if (deltaSeconds <= 0f || Records == null || galaxy == null) return 0;

            int cyclesCompleted = 0;
            for (int i = 0; i < Records.Count; i++)
            {
                var rec = Records[i];
                if (rec == null || !rec.IsConquered) continue;

                rec.ProductionTimerSeconds += deltaSeconds;
                while (rec.ProductionTimerSeconds >= ProductionCycleSeconds)
                {
                    rec.ProductionTimerSeconds -= ProductionCycleSeconds;
                    var planet = galaxy.GetPlanet(rec.PlanetId);
                    var (sov, met, min, org) = ComputeCycleYield(planet, rec.ColonyLevel);

                    // Teto de armazenamento por colônia (até 12 ciclos acumulados)
                    int capMult = 12;
                    rec.AccumulatedSovereigns = Math.Min(sov * capMult, rec.AccumulatedSovereigns + sov);
                    rec.AccumulatedMetals = Math.Min(Math.Max(20, met * capMult), rec.AccumulatedMetals + met);
                    rec.AccumulatedMinerals = Math.Min(Math.Max(20, min * capMult), rec.AccumulatedMinerals + min);
                    rec.AccumulatedOrganic = Math.Min(Math.Max(20, org * capMult), rec.AccumulatedOrganic + org);
                    cyclesCompleted++;
                }
            }
            return cyclesCompleted;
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
                organic: 8 * lv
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
            if (inv.Gold < sov || resources.Metals < met || resources.Minerals < min || resources.OrganicMatter < org)
            {
                reason = $"Para evoluir para Colônia Nv. {rec.ColonyLevel + 1} requer: {sov:N0} Soberanos, {met} Metais, {min} Minerais, {org} Orgânicos.";
                return false;
            }

            inv.Gold -= sov;
            resources.ConsumeResource(PlanetResourceType.Metals, met, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, min, inv);
            resources.ConsumeResource(PlanetResourceType.OrganicMatter, org, inv);
            rec.ColonyLevel++;

            reason = $"Colônia evoluída para Nível {rec.ColonyLevel}! Produção passiva de recursos e Soberanos ampliada.";
            return true;
        }

        public static string GetStageLabel(PlanetConquestStage stage)
        {
            switch (stage)
            {
                case PlanetConquestStage.OrbitalContested:
                    return LocalizationCatalog.T("ÓRBITA HOSTIL", "HOSTILE ORBIT");
                case PlanetConquestStage.SurfaceLandingContested:
                    return LocalizationCatalog.T("PURIFICAR TERRENO", "PURGE LANDING ZONE");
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
                    return $"Romper bloqueio orbital de {name} (Combate Cósmico)";
                case PlanetConquestStage.SurfaceLandingContested:
                    return $"Purificar zona de pouso em {name}: derrotar {record.GuardiansRemaining} Guardião(ões) ({record.GuardiansDefeated}/{record.RequiredGuardianClears})";
                case PlanetConquestStage.ReadyForMothershipLanding:
                    return $"Terreno limpo em {name}! Convoque a Nave-Mãe [L] e escolha onde pousar a Base";
                case PlanetConquestStage.Conquered:
                    return $"Colônia ativa em {name} (Nv. {record.ColonyLevel}) — gerando recursos e Soberanos";
                default:
                    return $"Explorar {name} a partir do Mapa Estelar da Nave-Mãe";
            }
        }
    }
}
