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
                ThumbnailResourcePath = ThumbnailFolder + "thumb_base_hub", RevealRadiusTiles = 10, IsHeadquarters = true
            },
            new BaseBuildingDefinition
            {
                Id = "barracks_factory", NamePt = "Quartel", NameEn = "Barracks",
                RolePt = "Treina tropas e defende a colônia.", RoleEn = "Trains troops and defends the colony.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(450, 12, 6, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/prop_cyberpunk_platform", ModelScale = 1.25f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_barracks_factory", RevealRadiusTiles = 6
            },
            new BaseBuildingDefinition
            {
                Id = "planetary_mine", NamePt = "Mina Planetária", NameEn = "Planetary Mine",
                RolePt = "Robôs e seres extraem Metais e Minerais.", RoleEn = "Robots and beings extract Metals and Minerals.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(300, 6, 4, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_singularity_mine", ModelScale = 1.05f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_planetary_mine", RevealRadiusTiles = 6
            },
            new BaseBuildingDefinition
            {
                Id = "hangar_building", NamePt = "Hangar Orbital", NameEn = "Orbital Hangar",
                RolePt = "Guarda e lança as naves da frota.", RoleEn = "Stores and launches the fleet ships.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(520, 14, 8, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_hangar_crown", ModelScale = 1.08f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_hangar_building", RevealRadiusTiles = 6
            },
            new BaseBuildingDefinition
            {
                Id = "starship_pad", NamePt = "Plataforma Estelar", NameEn = "Starship Pad",
                RolePt = "Pista de pouso e reabastecimento das naves.", RoleEn = "Landing and refuel pad for ships.",
                Width = 3, Depth = 2, Cost = new BaseBuildCost(380, 10, 6, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_singularity_pad", ModelScale = 1.05f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_starship_pad", RevealRadiusTiles = 5
            },
            new BaseBuildingDefinition
            {
                Id = "barn_building", NamePt = "Biodomo Celeiro", NameEn = "Biodome Barn",
                RolePt = "Abriga os animais da fazenda e recursos para tropas vivas.", RoleEn = "Houses farm animals and supplies for living troops.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(320, 6, 3, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_cosmic_bonsai", ModelScale = 1.05f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_barn_building", RevealRadiusTiles = 5
            },
            new BaseBuildingDefinition
            {
                Id = "embassy_comms", NamePt = "Embaixada de Comunicações", NameEn = "Comms Embassy",
                RolePt = "Contratos, comércio e diplomacia galáctica.", RoleEn = "Contracts, trade and galactic diplomacy.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(420, 8, 10, 0), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_warp_crucible", ModelScale = 1.0f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_embassy_comms", RevealRadiusTiles = 5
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
                ThumbnailResourcePath = ShipPartsIconFolder + "ship_part_plasma_laser_turret", RevealRadiusTiles = 8
            },
            new BaseBuildingDefinition
            {
                Id = "anu_wall_straight", NamePt = "Muralha ANU", NameEn = "ANU Wall Segment",
                RolePt = "Segmento de muralha fortificada para fechar perímetros.", RoleEn = "Fortified wall segment to seal perimeters.",
                Width = 2, Depth = 1, Cost = new BaseBuildCost(90, 4, 2, 0), MaxCount = 24,
                ModelResourcePath = RtsBasePropsModelFolder + "anu_wall_straight", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_supply_pylon", RevealRadiusTiles = 4
            },
            new BaseBuildingDefinition
            {
                Id = "anu_gatehouse", NamePt = "Portão Fortificado ANU", NameEn = "ANU Gatehouse",
                RolePt = "Entrada blindada para comboios e escolta da base.", RoleEn = "Armored gateway for base convoys and escorts.",
                Width = 3, Depth = 1, Cost = new BaseBuildCost(260, 10, 6, 0), MaxCount = 4,
                ModelResourcePath = RtsBasePropsModelFolder + "anu_gatehouse", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_citadel", RevealRadiusTiles = 6
            },
            new BaseBuildingDefinition
            {
                Id = "anu_bridge", NamePt = "Ponte Modular ANU", NameEn = "ANU Modular Bridge",
                RolePt = "Passarela estrutural entre platôs, águas e defesas.", RoleEn = "Structural walkway spanning plateaus, water and defenses.",
                Width = 3, Depth = 1, Cost = new BaseBuildCost(140, 6, 4, 0), MaxCount = 8,
                ModelResourcePath = RtsBasePropsModelFolder + "anu_bridge", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_forge", RevealRadiusTiles = 4,
                CanPlaceOnWater = true
            },
            new BaseBuildingDefinition
            {
                Id = "anu_relay_beacon", NamePt = "Sinalizador Relé ANU", NameEn = "ANU Relay Beacon",
                RolePt = "Amplia a visão da base e acelera a logística colonial.", RoleEn = "Expands base sight radius and colony logistics.",
                Width = 1, Depth = 1, Cost = new BaseBuildCost(280, 6, 10, 0), MaxCount = 4,
                ModelResourcePath = RtsBaseModelFolder + "anu_relay_beacon", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_relay_beacon", RevealRadiusTiles = 12
            },
            new BaseBuildingDefinition
            {
                Id = "anu_spire_tower", NamePt = "Torre Espiral Orbital", NameEn = "Orbital Spire Tower",
                RolePt = "Torre de longo alcance preparada contra ameaças cósmicas.", RoleEn = "Long-range spire fortified against cosmic threats.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(480, 14, 12, 0), MaxCount = 4,
                ModelResourcePath = RtsBaseModelFolder + "anu_spire_tower", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_spire_tower", RevealRadiusTiles = 10
            },
            new BaseBuildingDefinition
            {
                Id = "anu_astral_shrine", NamePt = "Santuário Astral", NameEn = "Astral Shrine",
                RolePt = "Potencializa moral e vitalidade das tropas vivas do esquadrão.", RoleEn = "Boosts morale and vitality of living squad troops.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(420, 8, 10, 0), MaxCount = 2,
                ModelResourcePath = RtsBaseModelFolder + "anu_astral_shrine", ModelScale = 1.0f,
                ThumbnailResourcePath = RtsModuleIconFolder + "icon_mod_anu_astral_shrine", RevealRadiusTiles = 8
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
    }
}
