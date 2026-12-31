using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Base
{
    /// <summary>Custo de um prédio da base, pago pela mesma economia da colônia (SOB + Metais/Minerais).</summary>
    [Serializable]
    public struct BaseBuildCost
    {
        public int Sovereigns;
        public int Metals;
        public int Minerals;
        public int Organic;

        public BaseBuildCost(int sovereigns, int metals, int minerals, int organic)
        {
            Sovereigns = sovereigns;
            Metals = metals;
            Minerals = minerals;
            Organic = organic;
        }

        public bool IsFree => Sovereigns <= 0 && Metals <= 0 && Minerals <= 0 && Organic <= 0;
    }

    /// <summary>Bônus passivos reais concedidos por um prédio construído na colônia (cumulativos até <c>MaxCount</c>).</summary>
    [Serializable]
    public struct BaseColonyBonus
    {
        /// <summary>Valor defensivo estrutural/tático somado à guarnição da colônia.</summary>
        public int DefenseRating;
        /// <summary>Aceleração percentual de logística, conexões e escoamento colonial (ex.: 5 = +5%).</summary>
        public float LogisticsBonusPct;
        /// <summary>Aumento percentual de moral e vitalidade das tropas vivas do esquadrão (ex.: 8 = +8%).</summary>
        public float LivingTroopVitalityPct;
        /// <summary>Bônus adicional de alcance da rede de visão/relé da colônia (em tiles).</summary>
        public int SightRadiusBonusTiles;

        public BaseColonyBonus(
            int defenseRating,
            float logisticsBonusPct,
            float livingTroopVitalityPct,
            int sightRadiusBonusTiles)
        {
            DefenseRating = defenseRating;
            LogisticsBonusPct = logisticsBonusPct;
            LivingTroopVitalityPct = livingTroopVitalityPct;
            SightRadiusBonusTiles = sightRadiusBonusTiles;
        }

        public bool HasAny =>
            DefenseRating > 0
            || LogisticsBonusPct > 0f
            || LivingTroopVitalityPct > 0f
            || SightRadiusBonusTiles > 0;

        public BaseColonyBonus Scale(int count)
        {
            if (count <= 0) return default;
            return new BaseColonyBonus(
                DefenseRating * count,
                LogisticsBonusPct * count,
                LivingTroopVitalityPct * count,
                SightRadiusBonusTiles * count);
        }

        public void Add(BaseColonyBonus other)
        {
            DefenseRating += other.DefenseRating;
            LogisticsBonusPct += other.LogisticsBonusPct;
            LivingTroopVitalityPct += other.LivingTroopVitalityPct;
            SightRadiusBonusTiles += other.SightRadiusBonusTiles;
        }

        public string FormatSummary(bool preferPortuguese)
        {
            var parts = new List<string>(4);
            if (DefenseRating > 0)
                parts.Add($"+{DefenseRating} Def");
            if (LogisticsBonusPct > 0f)
                parts.Add(preferPortuguese ? $"+{LogisticsBonusPct:0.#}% Logística" : $"+{LogisticsBonusPct:0.#}% Logistics");
            if (LivingTroopVitalityPct > 0f)
                parts.Add(preferPortuguese ? $"+{LivingTroopVitalityPct:0.#}% Vitalidade Viva" : $"+{LivingTroopVitalityPct:0.#}% Living Vitality");
            if (SightRadiusBonusTiles > 0)
                parts.Add(preferPortuguese ? $"+{SightRadiusBonusTiles}t Visão" : $"+{SightRadiusBonusTiles}t Sight");
            return parts.Count == 0 ? string.Empty : string.Join(" | ", parts);
        }
    }

    /// <summary>Ficha de um prédio construível no Modo Construção da Base Planetária.</summary>
    public sealed class BaseBuildingDefinition
    {
        public string Id;
        public string NamePt;
        public string NameEn;
        public string RolePt;
        public string RoleEn;
        /// <summary>Largura (X) e profundidade (Z) em tiles com rotação 0.</summary>
        public int Width;
        public int Depth;
        public BaseBuildCost Cost;
        public int MaxCount = 1;
        public string ModelResourcePath;
        public float ModelScale = 1f;
        /// <summary>Miniatura do palete (Resources, sem extensão). Os PNGs oficiais residem em Textures/UI/BaseBuild/ (com fallback seguro na UI).</summary>
        public string ThumbnailResourcePath;
        /// <summary>Raio (tiles, a partir do centro do prédio) de terreno revelado para novas construções.</summary>
        public int RevealRadiusTiles = 6;
        public bool IsHeadquarters;
        /// <summary>Permite posicionamento sobre tiles de água (<c>GroundType.Water</c>) quando ancorado em terra adjacente (ex.: pontes).</summary>
        public bool CanPlaceOnWater;
        /// <summary>
        /// Módulo de upgrade colonial vinculado a este prédio, ou <c>null</c> quando o prédio possui papel
        /// estrutural/tático próprio ou está desacoplado de subsistemas exclusivos da Nave-Mãe (ex.: <c>PlanetaryShield</c>).
        /// </summary>
        public BaseModuleType? LinkedUpgradeModule;
        /// <summary>Bônus passivos reais concedidos por instância construída deste prédio (respeitando <see cref="MaxCount"/>).</summary>
        public BaseColonyBonus ColonyBonus;

        public string NameLocKey => BaseBuildingCatalog.GetNameLocalizationKey(Id);
        public string RoleLocKey => BaseBuildingCatalog.GetRoleLocalizationKey(Id);
    }

    /// <summary>
    /// Catálogo único dos prédios da Base Planetária. Os IDs principais são os mesmos que o <c>WorldGrid3D</c> e
    /// <c>Server/terra_nova_base.mjs</c> já guardam (saves antigos continuam válidos). O Quartel General
    /// (<see cref="HeadquartersId"/>) nasce do pouso da Nave-Mãe; os demais prédios e defesas Drive
    /// (<see cref="ExpandedPalette"/>) são posicionados no Modo Construção.
    /// </summary>
    public static class BaseBuildingCatalog
    {
        public const string HeadquartersId = "base_hub";
        public const string ThumbnailFolder = "Textures/UI/BaseBuild/";
        public const string RtsBaseModelFolder = "Models/SquadBattle/Base/";
        public const string RtsBasePropsModelFolder = "Models/SquadBattle/Base/Props/";
        public const string RtsModuleIconFolder = "Textures/UI/PlanetaryConquest/Modules/";
        public const string ShipPartsIconFolder = "Textures/UI/Hangar/ShipParts/";

        private static readonly List<BaseBuildingDefinition> _all = new List<BaseBuildingDefinition>
        {
            new BaseBuildingDefinition
            {
                Id = HeadquartersId, NamePt = "Quartel General", NameEn = "Headquarters",
                RolePt = "Nave-Mãe pousada: centro de comando da colônia.", RoleEn = "Landed Mothership: colony command center.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(0, 0, 0, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_sovereign_citadel", ModelScale = 1.08f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_base_hub", RevealRadiusTiles = 10, IsHeadquarters = true,
                LinkedUpgradeModule = BaseModuleType.Silo,
                ColonyBonus = new BaseColonyBonus(defenseRating: 20, logisticsBonusPct: 0f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "barracks_factory", NamePt = "Quartel", NameEn = "Barracks",
                RolePt = "Treina tropas e defende a colônia.", RoleEn = "Trains troops and defends the colony.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(450, 12, 6, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/prop_cyberpunk_platform", ModelScale = 1.25f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_barracks_factory", RevealRadiusTiles = 6,
                LinkedUpgradeModule = BaseModuleType.ArmoryLab,
                ColonyBonus = new BaseColonyBonus(defenseRating: 12, logisticsBonusPct: 0f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "planetary_mine", NamePt = "Mina Planetária", NameEn = "Planetary Mine",
                RolePt = "Robôs e seres extraem Metais e Minerais.", RoleEn = "Robots and beings extract Metals and Minerals.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(300, 6, 4, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_singularity_mine", ModelScale = 1.05f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_planetary_mine", RevealRadiusTiles = 6,
                LinkedUpgradeModule = BaseModuleType.Silo,
                ColonyBonus = new BaseColonyBonus(defenseRating: 0, logisticsBonusPct: 8f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "hangar_building", NamePt = "Hangar Orbital", NameEn = "Orbital Hangar",
                RolePt = "Guarda e lança as naves da frota.", RoleEn = "Stores and launches the fleet ships.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(520, 14, 8, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_hangar_crown", ModelScale = 1.08f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_hangar_building", RevealRadiusTiles = 6,
                LinkedUpgradeModule = BaseModuleType.WarpDock,
                ColonyBonus = new BaseColonyBonus(defenseRating: 6, logisticsBonusPct: 4f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "starship_pad", NamePt = "Plataforma Estelar", NameEn = "Starship Pad",
                RolePt = "Pista de pouso e reabastecimento das naves.", RoleEn = "Landing and refuel pad for ships.",
                Width = 3, Depth = 2, Cost = new BaseBuildCost(380, 10, 6, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_singularity_pad", ModelScale = 1.05f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_starship_pad", RevealRadiusTiles = 5,
                LinkedUpgradeModule = BaseModuleType.WarpDock,
                ColonyBonus = new BaseColonyBonus(defenseRating: 0, logisticsBonusPct: 4f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "barn_building", NamePt = "Biodomo Celeiro", NameEn = "Biodome Barn",
                RolePt = "Abriga os animais da fazenda e recursos para tropas vivas.", RoleEn = "Houses farm animals and supplies for living troops.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(320, 6, 3, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_cosmic_bonsai", ModelScale = 1.05f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_barn_building", RevealRadiusTiles = 5,
                LinkedUpgradeModule = BaseModuleType.Barn,
                ColonyBonus = new BaseColonyBonus(defenseRating: 0, logisticsBonusPct: 0f, livingTroopVitalityPct: 3f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "embassy_comms", NamePt = "Embaixada de Comunicações", NameEn = "Comms Embassy",
                RolePt = "Contratos, comércio e diplomacia galáctica.", RoleEn = "Contracts, trade and galactic diplomacy.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(420, 8, 10, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_warp_crucible", ModelScale = 1.0f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_embassy_comms", RevealRadiusTiles = 5,
                // Desacoplada de BaseModuleType.PlanetaryShield (que hoje é compartilhado com o escudo térmico da Nave-Mãe).
                LinkedUpgradeModule = null,
                ColonyBonus = new BaseColonyBonus(defenseRating: 0, logisticsBonusPct: 4f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 2)
            }
        };

        /// <summary>Novos prédios e fortificações PBR Drive (<c>Models/SquadBattle/Base/*</c>) para expansão da colônia.</summary>
        private static readonly List<BaseBuildingDefinition> _expandedDefenses = new List<BaseBuildingDefinition>
        {
            new BaseBuildingDefinition
            {
                Id = "anu_defense_turret", NamePt = "Torreta de Defesa ANU", NameEn = "ANU Defense Turret",
                RolePt = "Defesa automática antiaérea e terrestre da colônia.", RoleEn = "Automated colony ground and air defense.",
                Width = 1, Depth = 1, Cost = new BaseBuildCost(220, 8, 6, 0), MaxCount = 8,
                ModelResourcePath = RtsBaseModelFolder + "anu_defense_turret", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_defense_turret", RevealRadiusTiles = 8,
                // Defesa tática da colônia: vinculada a ArmoryLab (desacoplada do escudo térmico da Nave-Mãe).
                LinkedUpgradeModule = BaseModuleType.ArmoryLab,
                ColonyBonus = new BaseColonyBonus(defenseRating: 15, logisticsBonusPct: 0f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "anu_wall_straight", NamePt = "Muralha ANU", NameEn = "ANU Wall Segment",
                RolePt = "Segmento de muralha fortificada para fechar perímetros.", RoleEn = "Fortified wall segment to seal perimeters.",
                Width = 2, Depth = 1, Cost = new BaseBuildCost(90, 4, 2, 0), MaxCount = 24,
                ModelResourcePath = RtsBasePropsModelFolder + "anu_wall_straight", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_wall_straight", RevealRadiusTiles = 4,
                LinkedUpgradeModule = null,
                ColonyBonus = new BaseColonyBonus(defenseRating: 5, logisticsBonusPct: 0f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "anu_gatehouse", NamePt = "Portão Fortificado ANU", NameEn = "ANU Gatehouse",
                RolePt = "Entrada blindada para comboios e escolta da base.", RoleEn = "Armored gateway for base convoys and escorts.",
                Width = 3, Depth = 1, Cost = new BaseBuildCost(260, 10, 6, 0), MaxCount = 4,
                ModelResourcePath = RtsBasePropsModelFolder + "anu_gatehouse", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_gatehouse", RevealRadiusTiles = 6,
                LinkedUpgradeModule = null,
                ColonyBonus = new BaseColonyBonus(defenseRating: 18, logisticsBonusPct: 2f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "anu_bridge", NamePt = "Ponte Modular ANU", NameEn = "ANU Modular Bridge",
                RolePt = "Passarela estrutural entre platôs, águas e defesas.", RoleEn = "Structural walkway spanning plateaus, water and defenses.",
                Width = 3, Depth = 1, Cost = new BaseBuildCost(140, 6, 4, 0), MaxCount = 8,
                ModelResourcePath = RtsBasePropsModelFolder + "anu_bridge", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_bridge", RevealRadiusTiles = 4,
                CanPlaceOnWater = true,
                LinkedUpgradeModule = null,
                ColonyBonus = new BaseColonyBonus(defenseRating: 2, logisticsBonusPct: 2.5f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 0)
            },
            new BaseBuildingDefinition
            {
                Id = "anu_relay_beacon", NamePt = "Sinalizador Relé ANU", NameEn = "ANU Relay Beacon",
                RolePt = "Amplia a visão da base e acelera a logística colonial.", RoleEn = "Expands base sight radius and colony logistics.",
                Width = 1, Depth = 1, Cost = new BaseBuildCost(280, 6, 10, 0), MaxCount = 4,
                ModelResourcePath = RtsBaseModelFolder + "anu_relay_beacon", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_relay_beacon", RevealRadiusTiles = 12,
                LinkedUpgradeModule = null,
                ColonyBonus = new BaseColonyBonus(defenseRating: 0, logisticsBonusPct: 5f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 2)
            },
            new BaseBuildingDefinition
            {
                Id = "anu_spire_tower", NamePt = "Torre Espiral Orbital", NameEn = "Orbital Spire Tower",
                RolePt = "Torre de longo alcance preparada contra ameaças cósmicas.", RoleEn = "Long-range spire fortified against cosmic threats.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(480, 14, 12, 0), MaxCount = 4,
                ModelResourcePath = RtsBaseModelFolder + "anu_spire_tower", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_spire_tower", RevealRadiusTiles = 10,
                LinkedUpgradeModule = BaseModuleType.ArmoryLab,
                ColonyBonus = new BaseColonyBonus(defenseRating: 30, logisticsBonusPct: 0f, livingTroopVitalityPct: 0f, sightRadiusBonusTiles: 1)
            },
            new BaseBuildingDefinition
            {
                Id = "anu_astral_shrine", NamePt = "Santuário Astral", NameEn = "Astral Shrine",
                RolePt = "Potencializa moral e vitalidade das tropas vivas do esquadrão.", RoleEn = "Boosts morale and vitality of living squad troops.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(420, 8, 10, 0), MaxCount = 2,
                ModelResourcePath = RtsBaseModelFolder + "anu_astral_shrine", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_astral_shrine", RevealRadiusTiles = 8,
                LinkedUpgradeModule = null,
                ColonyBonus = new BaseColonyBonus(defenseRating: 0, logisticsBonusPct: 0f, livingTroopVitalityPct: 8f, sightRadiusBonusTiles: 0)
            }
        };

        /// <summary>Os 7 prédios nucleares da colônia (compatibilidade estrita com testes e Server).</summary>
        public static IReadOnlyList<BaseBuildingDefinition> All => _all;

        /// <summary>Os 7 novos prédios e fortificações Drive (<c>Models/SquadBattle/Base/*</c>).</summary>
        public static IReadOnlyList<BaseBuildingDefinition> ExpandedDefenses => _expandedDefenses;

        /// <summary>Todos os 14 prédios (nucleares + defesas/fortificações Drive).</summary>
        public static List<BaseBuildingDefinition> AllIncludingDefenses()
        {
            var list = new List<BaseBuildingDefinition>(_all.Count + _expandedDefenses.Count);
            list.AddRange(_all);
            list.AddRange(_expandedDefenses);
            return list;
        }

        /// <summary>Prédios nucleares do palete do Modo Construção (6 prédios, sem o QG).</summary>
        public static List<BaseBuildingDefinition> Palette()
        {
            var list = new List<BaseBuildingDefinition>();
            for (int i = 0; i < _all.Count; i++)
                if (!_all[i].IsHeadquarters) list.Add(_all[i]);
            return list;
        }

        /// <summary>Palete completo paginável do Modo Construção (6 nucleares + 7 defesas/fortificações Drive = 13).</summary>
        public static List<BaseBuildingDefinition> ExpandedPalette()
        {
            var list = Palette();
            list.AddRange(_expandedDefenses);
            return list;
        }

        public static bool TryGet(string id, out BaseBuildingDefinition def)
        {
            def = null;
            if (string.IsNullOrWhiteSpace(id)) return false;
            for (int i = 0; i < _all.Count; i++)
            {
                if (string.Equals(_all[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    def = _all[i];
                    return true;
                }
            }
            for (int i = 0; i < _expandedDefenses.Count; i++)
            {
                if (string.Equals(_expandedDefenses[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    def = _expandedDefenses[i];
                    return true;
                }
            }
            return false;
        }

        public static string GetNameLocalizationKey(string id)
        {
            return string.IsNullOrWhiteSpace(id)
                ? "base_build.bldg.unknown.name"
                : $"base_build.bldg.{id.Trim().ToLowerInvariant()}.name";
        }

        public static string GetRoleLocalizationKey(string id)
        {
            return string.IsNullOrWhiteSpace(id)
                ? "base_build.bldg.unknown.role"
                : $"base_build.bldg.{id.Trim().ToLowerInvariant()}.role";
        }

        public static string GetDisplayName(BaseBuildingDefinition def, bool preferPortuguese)
        {
            if (def == null) return preferPortuguese ? "Prédio" : "Building";
            if (preferPortuguese) return !string.IsNullOrEmpty(def.NamePt) ? def.NamePt : def.NameEn;
            return !string.IsNullOrEmpty(def.NameEn) ? def.NameEn : def.NamePt;
        }

        public static string GetDisplayRole(BaseBuildingDefinition def, bool preferPortuguese)
        {
            if (def == null) return string.Empty;
            if (preferPortuguese) return !string.IsNullOrEmpty(def.RolePt) ? def.RolePt : def.RoleEn;
            return !string.IsNullOrEmpty(def.RoleEn) ? def.RoleEn : def.RolePt;
        }

        public static string FormatCost(BaseBuildCost c)
        {
            return c.Organic > 0
                ? $"{c.Sovereigns:N0} SOB · {c.Metals}M · {c.Minerals}Min · {c.Organic}Org"
                : $"{c.Sovereigns:N0} SOB · {c.Metals}M · {c.Minerals}Min";
        }

        /// <summary>
        /// Indica se o módulo pertence exclusivamente ao subsistema térmico/orbital da Nave-Mãe
        /// (<see cref="BaseModuleType.PlanetaryShield"/>), não devendo ser vinculado a prédios da colônia.
        /// </summary>
        public static bool IsMothershipOnlyModule(BaseModuleType module)
        {
            return module == BaseModuleType.PlanetaryShield;
        }

        /// <summary>
        /// Mapeamento canônico desacoplado de prédio da colônia para módulo de upgrade.
        /// Prédios defensivos e estruturais puros (ex.: <c>anu_wall_straight</c>, <c>anu_gatehouse</c>,
        /// <c>anu_bridge</c>, <c>anu_relay_beacon</c>, <c>anu_astral_shrine</c>) e <c>embassy_comms</c>
        /// nunca são acoplados ao escudo térmico da Nave-Mãe (<see cref="BaseModuleType.PlanetaryShield"/>).
        /// </summary>
        public static BaseModuleType? GetUpgradeModuleForBuilding(string buildingId)
        {
            return TryGetUpgradeModuleForBuilding(buildingId, out var module) ? module : (BaseModuleType?)null;
        }

        /// <summary>Tenta resolver o módulo de upgrade colonial vinculado ao prédio (exclui subsistemas da Nave-Mãe).</summary>
        public static bool TryGetUpgradeModuleForBuilding(string buildingId, out BaseModuleType module)
        {
            module = default;
            if (!TryGet(buildingId, out var def) || !def.LinkedUpgradeModule.HasValue)
                return false;

            var candidate = def.LinkedUpgradeModule.Value;
            if (IsMothershipOnlyModule(candidate))
                return false;

            module = candidate;
            return true;
        }

        /// <summary>
        /// Retorna o ID do prédio principal que representa o módulo na colônia, ou <c>string.Empty</c>
        /// quando o módulo não possui prédio dedicado (<see cref="BaseModuleType.Greenhouse"/>) ou é
        /// exclusivo da Nave-Mãe (<see cref="BaseModuleType.PlanetaryShield"/>).
        /// </summary>
        public static string GetPrimaryBuildingIdForModule(BaseModuleType module)
        {
            switch (module)
            {
                case BaseModuleType.Silo: return HeadquartersId;
                case BaseModuleType.Barn: return "barn_building";
                case BaseModuleType.ArmoryLab: return "barracks_factory";
                case BaseModuleType.WarpDock: return "hangar_building";
                case BaseModuleType.Greenhouse:
                case BaseModuleType.PlanetaryShield:
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// Fonte única de progresso de construção da colônia (núcleo x/6 + defesas y/54), sem alocações.
        /// Aceita <paramref name="footprint"/> nulo (retorna 0 construídos e máximos do catálogo),
        /// atendendo <c>BaseBuildModeController</c> diretamente.
        /// </summary>
        public static ColonyBuildProgress ComputeColonyBuildProgress(BaseFootprintGrid footprint)
        {
            return ComputeColonyBuildProgress(footprint, colonyFounded: footprint != null);
        }

        /// <summary>
        /// Fonte única de progresso de construção da colônia respeitando explicitamente <paramref name="colonyFounded"/>
        /// (atende <c>PlanetConquestHudOverlay</c> quando a colônia ainda não foi fundada).
        /// </summary>
        public static ColonyBuildProgress ComputeColonyBuildProgress(BaseFootprintGrid footprint, bool colonyFounded)
        {
            int coreBuilt = 0;
            int coreMax = 0;
            int defensesBuilt = 0;
            int defensesMax = 0;
            int uniqueBuilt = 0;
            int uniqueCore = 0;
            int uniqueDefensesBuilt = 0;

            bool canCount = colonyFounded && footprint != null;

            for (int i = 0; i < _all.Count; i++)
            {
                var def = _all[i];
                if (def.IsHeadquarters) continue;
                uniqueCore++;
                int cap = Math.Max(1, def.MaxCount);
                coreMax += cap;
                if (!canCount) continue;
                int count = Math.Min(cap, footprint.CountOf(def.Id));
                coreBuilt += count;
                if (count > 0) uniqueBuilt++;
            }

            for (int i = 0; i < _expandedDefenses.Count; i++)
            {
                var def = _expandedDefenses[i];
                int cap = Math.Max(1, def.MaxCount);
                defensesMax += cap;
                if (!canCount) continue;
                int count = Math.Min(cap, footprint.CountOf(def.Id));
                defensesBuilt += count;
                if (count > 0)
                {
                    uniqueBuilt++;
                    uniqueDefensesBuilt++;
                }
            }

            return new ColonyBuildProgress(
                coreBuilt,
                coreMax,
                defensesBuilt,
                defensesMax,
                uniqueBuilt,
                uniqueCore + _expandedDefenses.Count,
                uniqueDefensesBuilt,
                _expandedDefenses.Count);
        }

        /// <summary>Retorna os bônus passivos unitários de um prédio do catálogo.</summary>
        public static BaseColonyBonus GetBuildingBonus(string buildingId)
        {
            return TryGet(buildingId, out var def) ? def.ColonyBonus : default;
        }

        /// <summary>Soma os bônus passivos de todos os prédios erguidos na grade da colônia (limitado ao <c>MaxCount</c>).</summary>
        public static BaseColonyBonus ComputeColonyBonuses(BaseFootprintGrid footprint)
        {
            if (footprint == null) return default;

            BaseColonyBonus total = default;
            AccumulateBonuses(_all, footprint, ref total);
            AccumulateBonuses(_expandedDefenses, footprint, ref total);
            return total;
        }

        private static void AccumulateBonuses(List<BaseBuildingDefinition> defs, BaseFootprintGrid footprint, ref BaseColonyBonus total)
        {
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (!def.ColonyBonus.HasAny) continue;
                int cap = Math.Max(1, def.MaxCount);
                int count = Math.Min(cap, footprint.CountOf(def.Id));
                if (count > 0)
                    total.Add(def.ColonyBonus.Scale(count));
            }
        }
    }
}
