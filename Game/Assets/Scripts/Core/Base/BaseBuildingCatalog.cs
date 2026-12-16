using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Base
{
    /// <summary>Custo de um prédio da base, pago pela mesma economia da colônia (SOB + Metais/Minerais/Orgânicos).</summary>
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
        /// <summary>Miniatura do palete (Resources, sem extensão). Enquanto a arte não existe, a UI desenha um placeholder.</summary>
        public string ThumbnailResourcePath;
        /// <summary>Raio (tiles, a partir do centro do prédio) de terreno revelado para novas construções.</summary>
        public int RevealRadiusTiles = 6;
        public bool IsHeadquarters;
    }

    /// <summary>
    /// Catálogo único dos prédios da Base Planetária. Os IDs são os mesmos que o <c>WorldGrid3D</c> já guarda
    /// (saves antigos continuam válidos). O Quartel General (<see cref="HeadquartersId"/>) nasce do pouso da
    /// Nave-Mãe; todos os outros o jogador posiciona no Modo Construção.
    /// </summary>
    public static class BaseBuildingCatalog
    {
        public const string HeadquartersId = "base_hub";
        public const string ThumbnailFolder = "Textures/UI/BaseBuild/";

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
                Width = 2, Depth = 2, Cost = new BaseBuildCost(450, 12, 6, 4), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/prop_cyberpunk_platform", ModelScale = 1.25f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_barracks_factory", RevealRadiusTiles = 6
            },
            new BaseBuildingDefinition
            {
                Id = "planetary_mine", NamePt = "Mina Planetária", NameEn = "Planetary Mine",
                RolePt = "Robôs e seres extraem Metais e Minerais.", RoleEn = "Robots and beings extract Metals and Minerals.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(300, 6, 4, 2), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_singularity_mine", ModelScale = 1.05f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_planetary_mine", RevealRadiusTiles = 6
            },
            new BaseBuildingDefinition
            {
                Id = "hangar_building", NamePt = "Hangar Orbital", NameEn = "Orbital Hangar",
                RolePt = "Guarda e lança as naves da frota.", RoleEn = "Stores and launches the fleet ships.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(520, 14, 8, 2), MaxCount = 1,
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
                RolePt = "Abriga os animais e a produção orgânica.", RoleEn = "Houses animals and organic production.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(320, 6, 3, 8), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_cosmic_bonsai", ModelScale = 1.05f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_barn_building", RevealRadiusTiles = 5
            },
            new BaseBuildingDefinition
            {
                Id = "embassy_comms", NamePt = "Embaixada de Comunicações", NameEn = "Comms Embassy",
                RolePt = "Contratos, comércio e diplomacia galáctica.", RoleEn = "Contracts, trade and galactic diplomacy.",
                Width = 2, Depth = 2, Cost = new BaseBuildCost(420, 8, 10, 2), MaxCount = 1,
                ModelResourcePath = "Models/Stage01Props/base_warp_crucible", ModelScale = 1.0f,
                ThumbnailResourcePath = ThumbnailFolder + "thumb_embassy_comms", RevealRadiusTiles = 5
            }
        };

        public static IReadOnlyList<BaseBuildingDefinition> All => _all;

        /// <summary>Prédios do palete do Modo Construção (todos menos o Quartel General).</summary>
        public static List<BaseBuildingDefinition> Palette()
        {
            var list = new List<BaseBuildingDefinition>();
            for (int i = 0; i < _all.Count; i++)
                if (!_all[i].IsHeadquarters) list.Add(_all[i]);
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
            return false;
        }

        public static string FormatCost(BaseBuildCost c)
        {
            return $"{c.Sovereigns:N0} SOB · {c.Metals}M · {c.Minerals}Min · {c.Organic}Org";
        }
    }
}
