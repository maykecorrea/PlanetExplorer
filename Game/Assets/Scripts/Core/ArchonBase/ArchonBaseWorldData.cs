using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.ArchonBase
{
    public enum ArchonBaseInteractKind
    {
        None = 0,
        WarTable = 1,
        GeneralsAltar = 2,
        StarshipDock = 3,
        DarkExtractor = 4,
        CitadelPortal = 5,
        GeneralPedestal = 6,
        CitadelBuilding = 7
    }

    public enum ArchonBaseAssetCategory
    {
        Building = 0,
        General = 1
    }

    /// <summary>
    /// Contrato plug-and-play para artistas 3D: especifica exatamente quais arquivos .fbx
    /// colar em <c>Game/Assets/Resources/Models/ArchonBase/</c> para substituir automaticamente
    /// os fallbacks reais em tempo de execucao (zero retrabalho de cena ou codigo).
    /// </summary>
    public sealed class ArchonBaseAssetManifestEntry
    {
        public string AssetKey;
        public ArchonBaseAssetCategory Category;
        public string CatalogId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public string PrimaryResourcePath;
        public string FallbackResourcePath;
        public string ExpectedDiskRelativePath;
        public float RecommendedHeightMeters;
        public int FootprintTiles;
        public string NotesPt;
    }

    /// <summary>
    /// Tabela publica oficial dos 15 slots plug-and-play da Base Archon:
    /// 9 predios imperiais (<c>Models/ArchonBase/*</c>) + 6 Generais Arcondes (<c>Models/ArchonBase/Generals/*</c>).
    /// </summary>
    public static class ArchonBaseAssetManifest
    {
        public const string ResourcesModelsFolder = "Models/ArchonBase";
        public const string ResourcesGeneralsFolder = "Models/ArchonBase/Generals";
        public const string DiskModelsRelativeFolder = "Game/Assets/Resources/Models/ArchonBase";
        public const string DiskGeneralsRelativeFolder = "Game/Assets/Resources/Models/ArchonBase/Generals";

        private static List<ArchonBaseAssetManifestEntry> _allEntries;
        private static List<ArchonBaseAssetManifestEntry> _buildingEntries;
        private static List<ArchonBaseAssetManifestEntry> _generalEntries;
        private static Dictionary<string, ArchonBaseAssetManifestEntry> _byAssetKey;
        private static Dictionary<string, ArchonBaseAssetManifestEntry> _byCatalogId;

        public static IReadOnlyList<ArchonBaseAssetManifestEntry> AllEntries { get { EnsureBuilt(); return _allEntries; } }
        public static IReadOnlyList<ArchonBaseAssetManifestEntry> BuildingEntries { get { EnsureBuilt(); return _buildingEntries; } }
        public static IReadOnlyList<ArchonBaseAssetManifestEntry> GeneralEntries { get { EnsureBuilt(); return _generalEntries; } }

        public static bool TryGetByAssetKey(string assetKey, out ArchonBaseAssetManifestEntry entry)
        {
            EnsureBuilt();
            if (string.IsNullOrWhiteSpace(assetKey)) { entry = null; return false; }
            return _byAssetKey.TryGetValue(assetKey.Trim(), out entry);
        }

        public static bool TryGetByCatalogId(string catalogId, out ArchonBaseAssetManifestEntry entry)
        {
            EnsureBuilt();
            if (string.IsNullOrWhiteSpace(catalogId)) { entry = null; return false; }
            return _byCatalogId.TryGetValue(catalogId.Trim(), out entry);
        }

        private static void EnsureBuilt()
        {
            if (_allEntries != null) return;

            _allEntries = new List<ArchonBaseAssetManifestEntry>(15);
            _buildingEntries = new List<ArchonBaseAssetManifestEntry>(9);
            _generalEntries = new List<ArchonBaseAssetManifestEntry>(6);
            _byAssetKey = new Dictionary<string, ArchonBaseAssetManifestEntry>(StringComparer.OrdinalIgnoreCase);
            _byCatalogId = new Dictionary<string, ArchonBaseAssetManifestEntry>(StringComparer.OrdinalIgnoreCase);

            var buildings = ArchonBaseWorldData.GetBuildings();
            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                var entry = new ArchonBaseAssetManifestEntry
                {
                    AssetKey = b.AssetKey,
                    Category = ArchonBaseAssetCategory.Building,
                    CatalogId = b.CatalogBuildingId,
                    DisplayNamePt = b.DisplayNamePt,
                    DisplayNameEn = b.DisplayNameEn,
                    PrimaryResourcePath = b.PrimaryModelResourcePath,
                    FallbackResourcePath = b.FallbackModelResourcePath,
                    ExpectedDiskRelativePath = DiskModelsRelativeFolder + "/" + b.AssetKey + ".fbx",
                    RecommendedHeightMeters = b.TargetHeightMeters,
                    FootprintTiles = b.FootprintTiles,
                    NotesPt = "Base com pivo no chao (Y=0), frente voltada para +Z, escala real ou auto-ajustada."
                };
                _allEntries.Add(entry);
                _buildingEntries.Add(entry);
                _byAssetKey[entry.AssetKey] = entry;
                _byCatalogId[entry.CatalogId] = entry;
            }

            var generals = ArchonBaseWorldData.GetGenerals();
            for (int i = 0; i < generals.Count; i++)
            {
                var g = generals[i];
                var entry = new ArchonBaseAssetManifestEntry
                {
                    AssetKey = g.GeneralId,
                    Category = ArchonBaseAssetCategory.General,
                    CatalogId = g.GeneralId,
                    DisplayNamePt = g.DisplayNamePt,
                    DisplayNameEn = g.DisplayNameEn,
                    PrimaryResourcePath = g.PrimaryModelResourcePath,
                    FallbackResourcePath = g.FallbackModelResourcePath,
                    ExpectedDiskRelativePath = DiskGeneralsRelativeFolder + "/" + g.GeneralId + ".fbx",
                    RecommendedHeightMeters = 2.65f,
                    FootprintTiles = 1,
                    NotesPt = "Rig humanoide/criatura com pivo nos pes (Y=0), frente +Z, materiais URP Lit."
                };
                _allEntries.Add(entry);
                _generalEntries.Add(entry);
                _byAssetKey[entry.AssetKey] = entry;
                _byCatalogId[entry.CatalogId] = entry;
            }
        }
    }

    public sealed class ArchonBaseBuildingSpec
    {
        public string CatalogBuildingId;
        public string AssetKey;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public SquadStructureBranch StructureBranch;
        public string PrimaryModelResourcePath;
        public string FallbackModelResourcePath;
        public string ArchitecturalFallbackPath;
        public float PosX;
        public float PosZ;
        public float YawDegrees;
        public float TargetHeightMeters;
        public float ExpectedRadiusMeters;
        public int FootprintTiles;
        public bool SolidCollider;
    }

    public sealed class ArchonBaseGeneralSpec
    {
        public string GeneralId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public string TitlePt;
        public string RolePt;
        public string LorePt;
        public int MinPlanetTier;
        public SquadLaneId PreferredLane;
        public string PrimaryModelResourcePath;
        public string FallbackModelResourcePath;
        public string PortraitResourcePath;
        public string TargetPlanetId;
        public string TargetPlanetNamePt;
        public float PosX;
        public float PosZ;
        public float YawDegrees;
        public float TargetHeightMeters;
    }

    public sealed class ArchonBaseInteractableSpec
    {
        public string StationId;
        public ArchonBaseInteractKind Kind;
        public string RefId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public string PrimaryModelResourcePath;
        public string FallbackModelResourcePath;
        public string AttachToBuildingAssetKey;
        public float PosX;
        public float PosZ;
        public float YawDegrees;
        public float TargetHeightMeters;
        public float SearchRadiusMeters;
        public bool SolidCollider;
    }

    public sealed class ArchonBasePropSpec
    {
        public string SlotId;
        public string ResourcePath;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float YawDegrees;
        public float TargetHeightMeters;
        public bool SolidCollider;
        public bool ApplyObsidianTint;
        public bool IsFloatingShip;
    }

    /// <summary>
    /// Planta analitica 100% C# puro (zero UnityEngine) da <b>Fortaleza Imperial Arconde</b>
    /// (<c>Scene_ArchonBase.unity</c>, 1000m x 1000m).
    /// Espelha fielmente os 9 predios plug-and-play e os 6 Generais Arcondes de
    /// <see cref="SquadConquestCatalog"/> com fallbacks 3D reais conferidos no disco.
    /// </summary>
    public static class ArchonBaseWorldData
    {
        public const string SceneName = "Scene_ArchonBase";
        public const string ConquestSceneName = "Scene_PlanetaryConquest";
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.YinYangEclipseHemispheres;

        public const float HalfExtentMeters = 500f;
        public const float DefaultSpawnX = 0f;
        public const float DefaultSpawnZ = -188f;
        public const float DefaultSpawnYaw = 0f;

        public const float WarTableX = 0f;
        public const float WarTableZ = -28f;
        public const float AltarCenterX = 0f;
        public const float AltarCenterZ = 32f;
        public const float CitadelCenterX = 0f;
        public const float CitadelCenterZ = 148f;
        public const float CitadelPortalX = 0f;
        public const float CitadelPortalZ = 108f;
        public const float StarshipDockX = 162f;
        public const float StarshipDockZ = -45f;
        public const float DarkExtractorX = 118f;
        public const float DarkExtractorZ = -142f;
        public const float AbyssLevelY = -8.5f;
        public const float MaxInteractableHorizontalExtentMeters = 22.5f;

        // IDs canonicos dos 9 predios Arcondes em SquadCatalog / SquadConquestCatalog
        public const string KeyCathedralCitadel = "archon_cathedral_citadel";
        public const string KeyLegionCrypt = "archon_legion_crypt";
        public const string KeyGeneralsAltar = "archon_generals_altar";
        public const string KeyWarObelisk = "archon_war_obelisk";
        public const string KeyVoidPylon = "archon_void_pylon";
        public const string KeyCrimsonSpireTower = "archon_crimson_spire_tower";
        public const string KeyMonsterAbyssPit = "archon_monster_abyss_pit";
        public const string KeyStarshipDock = "archon_starship_dock";
        public const string KeyDarkExtractor = "archon_dark_extractor";

        public static IReadOnlyList<ArchonBaseBuildingSpec> GetBuildings()
        {
            return new[]
            {
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadCatalog.VoidMain,
                    AssetKey = KeyCathedralCitadel,
                    DisplayNamePt = "Cidadela Catedral Arconde",
                    DisplayNameEn = "Archon Cathedral Citadel",
                    DescriptionPt = "Nucleo Supremo do Imperio Arconde. Governa todas as invasoes planetarias.",
                    DescriptionEn = "Supreme Core of the Archon Empire. Commands every planetary invasion.",
                    StructureBranch = SquadStructureBranch.Citadel,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyCathedralCitadel,
                    FallbackModelResourcePath = "Models/TerraNova/tn_rts_nexus_core",
                    ArchitecturalFallbackPath = "Models/AureaNexo/Buildings/building_conclave_citadel_north",
                    PosX = CitadelCenterX, PosZ = CitadelCenterZ, YawDegrees = 180f,
                    TargetHeightMeters = 26f, ExpectedRadiusMeters = 18f, FootprintTiles = 4, SolidCollider = true
                },
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadCatalog.VoidBarracks,
                    AssetKey = KeyLegionCrypt,
                    DisplayNamePt = "Cripta de Legioes Arconde",
                    DisplayNameEn = "Archon Legion Crypt",
                    DescriptionPt = "Quartel imperial responsavel por treinar e despachar a infantaria corrompida.",
                    DescriptionEn = "Imperial barracks that trains and deploys corrupted infantry legions.",
                    StructureBranch = SquadStructureBranch.GroundBarracks,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyLegionCrypt,
                    FallbackModelResourcePath = "Models/TerraNova/tn_rts_archon_bastion",
                    ArchitecturalFallbackPath = "Models/AureaNexo/Buildings/building_chamber_of_contracts_hall",
                    PosX = -86f, PosZ = 54f, YawDegrees = 135f,
                    TargetHeightMeters = 13.5f, ExpectedRadiusMeters = 10f, FootprintTiles = 3, SolidCollider = true
                },
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadCatalog.VoidForge,
                    AssetKey = KeyGeneralsAltar,
                    DisplayNamePt = "Altar dos Generais Arconde",
                    DisplayNameEn = "Altar of Archon Generals",
                    DescriptionPt = "Base de Criacao e Ressurreicao dos 6 Generais Especiais do Imperio Arconde.",
                    DescriptionEn = "Summoning and revival altar of the 6 Archon Generals.",
                    StructureBranch = SquadStructureBranch.GeneralAltar,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyGeneralsAltar,
                    FallbackModelResourcePath = "Models/TerraNova/tn_rts_faction_plinth",
                    ArchitecturalFallbackPath = "Models/Stage01Props/base_warp_crucible",
                    PosX = AltarCenterX, PosZ = AltarCenterZ, YawDegrees = 180f,
                    TargetHeightMeters = 8.5f, ExpectedRadiusMeters = 7.5f, FootprintTiles = 3, SolidCollider = true
                },
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadCatalog.VoidSanctum,
                    AssetKey = KeyWarObelisk,
                    DisplayNamePt = "Obelisco de Guerra Arconde",
                    DisplayNameEn = "Archon War Obelisk",
                    DescriptionPt = "Monolito de comando astral que canaliza relampagos e rituais de cerco.",
                    DescriptionEn = "Astral command monolith channeling siege lightning and war rituals.",
                    StructureBranch = SquadStructureBranch.GroundBarracks,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyWarObelisk,
                    FallbackModelResourcePath = "Models/TerraNova/tn_rts_ascension_pillar",
                    ArchitecturalFallbackPath = "Models/AureaNexo/Buildings/building_prismatic_exchange_spire",
                    PosX = 86f, PosZ = 54f, YawDegrees = -135f,
                    TargetHeightMeters = 16.5f, ExpectedRadiusMeters = 7.5f, FootprintTiles = 3, SolidCollider = true
                },
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadCatalog.VoidSupply,
                    AssetKey = KeyVoidPylon,
                    DisplayNamePt = "Pilar de Sifao do Vazio",
                    DisplayNameEn = "Void Siphon Pylon",
                    DescriptionPt = "Amplifica o suprimento de tropas e alimenta o campo de defesa sombrio.",
                    DescriptionEn = "Expands troop supply and powers the dark defensive grid.",
                    StructureBranch = SquadStructureBranch.None,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyVoidPylon,
                    FallbackModelResourcePath = "Models/TerraNova/tn_colony_beacon",
                    ArchitecturalFallbackPath = "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                    PosX = -54f, PosZ = -74f, YawDegrees = 45f,
                    TargetHeightMeters = 12f, ExpectedRadiusMeters = 5.5f, FootprintTiles = 2, SolidCollider = true
                },
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadCatalog.VoidTower,
                    AssetKey = KeyCrimsonSpireTower,
                    DisplayNamePt = "Torre Espinho Carmesim Arconde",
                    DisplayNameEn = "Archon Crimson Spire Tower",
                    DescriptionPt = "Defesa anti-solo e anti-aerea que protege o portao sul da fortaleza.",
                    DescriptionEn = "Anti-ground and anti-air spire defending the southern fortress gate.",
                    StructureBranch = SquadStructureBranch.Tower,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyCrimsonSpireTower,
                    FallbackModelResourcePath = "Models/TerraNova/tn_rts_turret_pylon",
                    ArchitecturalFallbackPath = "Models/AureaNexo/Buildings/building_quantum_bank_vault",
                    PosX = -46f, PosZ = -152f, YawDegrees = 0f,
                    TargetHeightMeters = 15f, ExpectedRadiusMeters = 5.0f, FootprintTiles = 2, SolidCollider = true
                },
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadConquestCatalog.VoidMonsterPit,
                    AssetKey = KeyMonsterAbyssPit,
                    DisplayNamePt = "Fossa Abissal de Monstros Arconde",
                    DisplayNameEn = "Archon Monster Abyss Pit",
                    DescriptionPt = "Fornalha biologica onde monstros corrompidos sao preparados para ondas RTS.",
                    DescriptionEn = "Biological abyssal pit preparing corrupted monsters for RTS waves.",
                    StructureBranch = SquadStructureBranch.MonsterDen,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyMonsterAbyssPit,
                    FallbackModelResourcePath = "Models/TerraNova/tn_magnetic_ore_pod",
                    ArchitecturalFallbackPath = "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                    PosX = -152f, PosZ = -34f, YawDegrees = 90f,
                    TargetHeightMeters = 11.5f, ExpectedRadiusMeters = 9.5f, FootprintTiles = 3, SolidCollider = true
                },
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadConquestCatalog.VoidShipyard,
                    AssetKey = KeyStarshipDock,
                    DisplayNamePt = "Doca Orbital Arconde",
                    DisplayNameEn = "Archon Orbital Shipyard",
                    DescriptionPt = "Plataforma de lancamento de Foices do Vazio, Dreadnoughts e Leviatas.",
                    DescriptionEn = "Launch dock for Void Scythes, Dreadnoughts, and Leviathans.",
                    StructureBranch = SquadStructureBranch.ShipHangar,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyStarshipDock,
                    FallbackModelResourcePath = "Models/TerraNova/tn_base_pad",
                    ArchitecturalFallbackPath = "Models/Stage01Props/base_hangar_crown",
                    PosX = StarshipDockX, PosZ = StarshipDockZ, YawDegrees = -90f,
                    TargetHeightMeters = 12.5f, ExpectedRadiusMeters = 11.25f, FootprintTiles = 3, SolidCollider = true
                },
                new ArchonBaseBuildingSpec
                {
                    CatalogBuildingId = SquadConquestCatalog.VoidMineExtractor,
                    AssetKey = KeyDarkExtractor,
                    DisplayNamePt = "Extrator Sombrio Arconde",
                    DisplayNameEn = "Archon Dark Extractor",
                    DescriptionPt = "Refinaria de coleta e amplificacao de minerais e metais sob controle Arconde.",
                    DescriptionEn = "Mineral and metal harvesting refinery operated by Archon drones.",
                    StructureBranch = SquadStructureBranch.MineRefinery,
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyDarkExtractor,
                    FallbackModelResourcePath = "Models/TerraNova/tn_collector_rig",
                    ArchitecturalFallbackPath = "Models/Stage01Props/base_singularity_mine",
                    PosX = DarkExtractorX, PosZ = DarkExtractorZ, YawDegrees = -135f,
                    TargetHeightMeters = 10.5f, ExpectedRadiusMeters = 7.5f, FootprintTiles = 3, SolidCollider = true
                }
            };
        }

        public static IReadOnlyList<ArchonBaseGeneralSpec> GetGenerals()
        {
            SquadConquestCatalog.EnsureInitialized();

            ArchonBaseGeneralSpec Build(string id, string displayNameEn, string planetId, string planetNamePt, float x, float z, float yaw, float height)
            {
                var def = SquadConquestCatalog.GetArchonGeneral(id);
                return new ArchonBaseGeneralSpec
                {
                    GeneralId = id,
                    DisplayNamePt = def != null ? def.NamePt : id,
                    DisplayNameEn = displayNameEn,
                    TitlePt = def != null ? def.TitlePt : "General Arconde",
                    RolePt = def != null ? def.RolePt : "Comandante",
                    LorePt = def != null ? def.LorePt : "",
                    MinPlanetTier = def != null ? def.MinPlanetTier : 1,
                    PreferredLane = def != null ? def.PreferredLane : SquadLaneId.Mid,
                    PrimaryModelResourcePath = def != null ? def.ModelPath : ("Models/ArchonBase/Generals/" + id),
                    FallbackModelResourcePath = def != null ? def.FallbackModelPath : "Models/Monsters/monster_abyssal_paladin",
                    PortraitResourcePath = def != null ? def.PortraitPath : ("Textures/UI/PlanetaryConquest/Generals/" + id),
                    TargetPlanetId = planetId,
                    TargetPlanetNamePt = planetNamePt,
                    PosX = x,
                    PosZ = z,
                    YawDegrees = yaw,
                    TargetHeightMeters = height
                };
            }

            return new[]
            {
                Build("gen_archon_vorath", "Lord Vorath", "planet_terra_verde", "Terra Nova", -22f, 16f, 155f, 2.75f),
                Build("gen_archon_nyxara", "Archduchess Nyxara", "planet_oceania", "Oceania Prime", 22f, 16f, -155f, 2.45f),
                Build("gen_archon_kralox", "Marshal Kralox", "planet_ferrum", "Ferrum-IX", -32f, 36f, 132f, 3.05f),
                Build("gen_archon_zephyra", "Inquisitor Zephyra", "planet_cristal", "Aetherion", 32f, 36f, -132f, 2.55f),
                Build("gen_archon_morthael", "High Priest Morthael", "planet_vyr", "Selva de Vyr", -18f, 54f, 165f, 2.65f),
                Build("gen_archon_malakor_avatar", "Avatar of Malakor", "planet_anu_core", "Coração de ANU", 18f, 54f, -165f, 3.25f)
            };
        }

        public static IReadOnlyList<ArchonBaseInteractableSpec> GetInteractables()
        {
            return new[]
            {
                new ArchonBaseInteractableSpec
                {
                    StationId = "war_table_imperial",
                    Kind = ArchonBaseInteractKind.WarTable,
                    RefId = "war_table_imperial",
                    DisplayNamePt = "Mesa de Guerra Imperial",
                    DisplayNameEn = "Imperial War Table",
                    DescriptionPt = "Planeje e inicie imediatamente um desafio de Conquista Planetaria RTS contra os 6 Generais Arcondes.",
                    DescriptionEn = "Plan and launch a Planetary Conquest RTS challenge against the 6 Archon Generals.",
                    PrimaryModelResourcePath = "Models/ArchonBase/archon_war_table",
                    FallbackModelResourcePath = "Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk",
                    PosX = WarTableX, PosZ = WarTableZ, YawDegrees = 0f,
                    TargetHeightMeters = 2.8f, SearchRadiusMeters = 5.8f, SolidCollider = true
                },
                new ArchonBaseInteractableSpec
                {
                    StationId = "altar_generals_terminal",
                    Kind = ArchonBaseInteractKind.GeneralsAltar,
                    RefId = SquadCatalog.VoidForge,
                    DisplayNamePt = "Altar dos Generais",
                    DisplayNameEn = "Altar of the Generals",
                    DescriptionPt = "Examine o Conselho de Guerra e consulte o dossie completo dos 6 Generais Arcondes.",
                    DescriptionEn = "Inspect the War Council and review the dossier of all 6 Archon Generals.",
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyGeneralsAltar,
                    FallbackModelResourcePath = "Models/TerraNova/tn_rts_faction_plinth",
                    AttachToBuildingAssetKey = KeyGeneralsAltar,
                    PosX = AltarCenterX, PosZ = AltarCenterZ, YawDegrees = 180f,
                    TargetHeightMeters = 8.5f, SearchRadiusMeters = 8.2f, SolidCollider = false
                },
                new ArchonBaseInteractableSpec
                {
                    StationId = "starship_dock_portal",
                    Kind = ArchonBaseInteractKind.StarshipDock,
                    RefId = SquadConquestCatalog.VoidShipyard,
                    DisplayNamePt = "Doca Estelar Imperial",
                    DisplayNameEn = "Imperial Starship Dock",
                    DescriptionPt = "Retorne imediatamente a Nave-Mae Planetaria e ao mapa espacial.",
                    DescriptionEn = "Return immediately to the Planetary Mothership and star map.",
                    PrimaryModelResourcePath = "Models/ArchonBase/archon_dock_beacon",
                    FallbackModelResourcePath = "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                    PosX = 136f, PosZ = -45f, YawDegrees = -90f,
                    TargetHeightMeters = 4.8f, SearchRadiusMeters = 6.0f, SolidCollider = true
                },
                new ArchonBaseInteractableSpec
                {
                    StationId = "starship_dock_building",
                    Kind = ArchonBaseInteractKind.StarshipDock,
                    RefId = SquadConquestCatalog.VoidShipyard,
                    DisplayNamePt = "Doca Orbital Arconde",
                    DisplayNameEn = "Archon Orbital Shipyard",
                    DescriptionPt = "Plataforma de lancamento da armada Arconde e embarque direto para a Nave-Mae.",
                    DescriptionEn = "Archon armada launch dock and direct boarding access to the Mothership.",
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyStarshipDock,
                    FallbackModelResourcePath = "Models/TerraNova/tn_base_pad",
                    AttachToBuildingAssetKey = KeyStarshipDock,
                    PosX = StarshipDockX, PosZ = StarshipDockZ, YawDegrees = -90f,
                    TargetHeightMeters = 12.5f, SearchRadiusMeters = 13.5f, SolidCollider = false
                },
                new ArchonBaseInteractableSpec
                {
                    StationId = "dark_extractor_console",
                    Kind = ArchonBaseInteractKind.DarkExtractor,
                    RefId = SquadConquestCatalog.VoidMineExtractor,
                    DisplayNamePt = "Extrator Sombrio",
                    DisplayNameEn = "Dark Extractor",
                    DescriptionPt = "Monitora a extracao mineral Arconde e exibe o status dos modelos plug-and-play em Models/ArchonBase/.",
                    DescriptionEn = "Monitors Archon extraction and displays the plug-and-play status of Models/ArchonBase/.",
                    PrimaryModelResourcePath = "Models/ArchonBase/" + KeyDarkExtractor,
                    FallbackModelResourcePath = "Models/TerraNova/tn_collector_rig",
                    AttachToBuildingAssetKey = KeyDarkExtractor,
                    PosX = DarkExtractorX, PosZ = DarkExtractorZ, YawDegrees = -135f,
                    TargetHeightMeters = 10.5f, SearchRadiusMeters = 8.0f, SolidCollider = false
                },
                new ArchonBaseInteractableSpec
                {
                    StationId = "citadel_portal_gate",
                    Kind = ArchonBaseInteractKind.CitadelPortal,
                    RefId = SquadCatalog.VoidMain,
                    DisplayNamePt = "Portal da Cidadela",
                    DisplayNameEn = "Citadel Portal",
                    DescriptionPt = "Desafie diretamente o Avatar de Malakor na campanha suprema de Conquista Planetaria.",
                    DescriptionEn = "Challenge the Avatar of Malakor directly in the supreme Planetary Conquest battle.",
                    PrimaryModelResourcePath = "Models/ArchonBase/archon_citadel_portal",
                    FallbackModelResourcePath = "Models/AureaNexo/Architecture/door_gothic_arched_portal",
                    PosX = CitadelPortalX, PosZ = CitadelPortalZ, YawDegrees = 180f,
                    TargetHeightMeters = 10.5f, SearchRadiusMeters = 6.8f, SolidCollider = true
                }
            };
        }

        public static IReadOnlyList<ArchonBasePropSpec> GetScenicProps()
        {
            var list = new List<ArchonBasePropSpec>(78);
            void Add(string id, string path, float x, float z, float yaw, float height, bool solid = true, bool tint = false, float yOverride = float.NaN, bool floatingShip = false)
            {
                float y = float.IsNaN(yOverride) ? SampleTerrainVisualY(x, z) : yOverride;
                list.Add(new ArchonBasePropSpec
                {
                    SlotId = id,
                    ResourcePath = path,
                    PosX = x, PosY = y, PosZ = z,
                    YawDegrees = yaw,
                    TargetHeightMeters = height,
                    SolidCollider = solid,
                    ApplyObsidianTint = tint,
                    IsFloatingShip = floatingShip
                });
            }

            // 1. Portao Imperial Sul, Torre de Defesa Leste e Espiral da Cidadela (FBXs PBR nativos Arconde)
            Add("South_DoubleGate", "Models/ArchonBase/archon_citadel_portal", 0f, -158f, 0f, 13.5f, solid: false, tint: false);
            Add("South_Tower_East_Mirror", "Models/ArchonBase/Props/archon_defense_turret", 46f, -152f, 0f, 13.5f, solid: true, tint: false);
            Add("South_Tower_West_Turret", "Models/ArchonBase/Props/archon_defense_turret", -62f, -150f, 0f, 11.5f, solid: true, tint: false);
            Add("Outer_Pylon_East_Mirror", "Models/ArchonBase/Props/archon_dark_citadel_spire", 54f, -74f, -45f, 16.5f, solid: true, tint: false);
            Add("Outer_Spire_North_W", "Models/ArchonBase/Props/archon_dark_citadel_spire", -62f, 146f, 25f, 22f, solid: true, tint: false);
            Add("Outer_Spire_North_E", "Models/ArchonBase/Props/archon_dark_citadel_spire", 62f, 146f, -25f, 22f, solid: true, tint: false);

            // 2. Muralhas e Torres de Muralha Arconde flanqueando a entrada
            Add("Wall_S_W1", "Models/ArchonBase/Props/archon_wall_straight", -24f, -158f, 0f, 9.5f);
            Add("Wall_S_W2", "Models/ArchonBase/Props/archon_wall_straight", -78f, -150f, 12f, 9.5f);
            Add("Wall_S_E1", "Models/ArchonBase/Props/archon_wall_straight", 24f, -158f, 0f, 9.5f);
            Add("Wall_S_E2", "Models/ArchonBase/Props/archon_wall_straight", 74f, -150f, -12f, 9.5f);
            Add("Corner_SW", "Models/ArchonBase/Props/archon_wall_tower", -114f, -138f, 35f, 13.5f);
            Add("Corner_SE", "Models/ArchonBase/Props/archon_wall_tower", 104f, -138f, -35f, 13.5f);
            Add("WallTower_N_W", "Models/ArchonBase/Props/archon_wall_tower", -96f, 112f, 15f, 14f);
            Add("WallTower_N_E", "Models/ArchonBase/Props/archon_wall_tower", 96f, 112f, -15f, 14f);

            // 3. Barricadas taticas e Pontes Arconde (rotacionadas 90 graus: eixo da ponte perpendicular a +Z!)
            Add("Barricade_S_W", "Models/ArchonBase/Props/archon_barricade", -14f, -168f, 8f, 2.8f, solid: true);
            Add("Barricade_S_E", "Models/ArchonBase/Props/archon_barricade", 14f, -168f, -8f, 2.8f, solid: true);
            Add("Barricade_Flank_W", "Models/ArchonBase/Props/archon_barricade", -36f, -54f, 45f, 2.8f, solid: true);
            Add("Barricade_Flank_E", "Models/ArchonBase/Props/archon_barricade", 36f, -54f, -45f, 2.8f, solid: true);
            Add("Bridge_SouthCauseway", "Models/ArchonBase/Props/archon_bridge", 0f, -116f, 90f, 3.8f, solid: false);
            Add("Bridge_CitadelRamp", "Models/ArchonBase/Props/archon_bridge", 0f, 84f, 90f, 4.4f, solid: false);

            // 4. Lajes de piso ornamentadas da avenida (sem sobrepor CouncilDais z=32 r=34 nem pontes -116/84)
            float[] floorZ = { -178f, -142f, -128f, -100f, -74f, -56f, -42f, -14f, 70f, 98f, 122f };
            for (int i = 0; i < floorZ.Length; i++)
            {
                Add($"FloorTile_Avenue_{i}", "Models/ArchonBase/Props/archon_floor_tile", 0f, floorZ[i], 0f, 0.26f, solid: false);
            }

            // 5. Estandartes de Guerra e Braseiros Carmesim na avenida da Cidadela
            float[] avenueZ = { -134f, -86f, -46f, 14f, 66f, 122f };
            for (int i = 0; i < avenueZ.Length; i++)
            {
                float z = avenueZ[i];
                Add($"Banner_W_{i}", "Models/ArchonBase/Props/archon_war_banner", -20f, z, 90f, 7.6f, solid: false);
                Add($"Banner_E_{i}", "Models/ArchonBase/Props/archon_war_banner", 20f, z, -90f, 7.6f, solid: false);
                if (i % 2 == 0)
                {
                    Add($"Brazier_W_{i}", "Models/ArchonBase/Props/archon_crimson_brazier", -14f, z + 6f, 0f, 3.4f, solid: false);
                    Add($"Brazier_E_{i}", "Models/ArchonBase/Props/archon_crimson_brazier", 14f, z + 6f, 0f, 3.4f, solid: false);
                }
            }

            // 6. Estatuas guardias Arconde nos flancos da Mesa de Guerra, Altar e Cidadela
            Add("Guardian_WT_W", "Models/ArchonBase/Props/archon_guardian_statue", -16f, -28f, 90f, 7.8f);
            Add("Guardian_WT_E", "Models/ArchonBase/Props/archon_guardian_statue", 16f, -28f, -90f, 7.8f);
            Add("Guardian_Citadel_W", "Models/ArchonBase/Props/archon_guardian_statue", -22f, 110f, 145f, 9.6f);
            Add("Guardian_Citadel_E", "Models/ArchonBase/Props/archon_guardian_statue", 22f, 110f, -145f, 9.6f);

            // 7. Aneis de Acampamento/Ritual + Monolitos em Ruinas + Cristais Carmesim + Nos de Esporos Organicos
            Add("CreepRing_WestPit", "Models/ArchonBase/Props/prop_creep_camp_ring", -124f, -34f, 0f, 0.45f, solid: false);
            Add("CreepRing_EastDock", "Models/ArchonBase/Props/prop_creep_camp_ring", 104f, -45f, 0f, 0.45f, solid: false);

            float[,] monoliths =
            {
                { -68f, -184f }, { 68f, -184f }, { -126f, -108f }, { -198f, -98f },
                { 192f, -118f }, { -168f, 142f }, { 168f, 142f }, { -96f, 198f }, { 96f, 198f }
            };
            for (int i = 0; i < monoliths.GetLength(0); i++)
            {
                Add($"RuinedMonolith_{i}", "Models/ArchonBase/Props/prop_ruined_monolith", monoliths[i, 0], monoliths[i, 1], i * 47f, 8.5f + (i % 3) * 2.5f);
            }

            float[,] crystals =
            {
                { -32f, -128f }, { 32f, -128f }, { -72f, 2f }, { 72f, 2f },
                { -134f, -66f }, { 96f, -122f }, { -46f, 134f }, { 46f, 134f }
            };
            for (int i = 0; i < crystals.GetLength(0); i++)
            {
                Add($"CrimsonCrystal_{i}", "Models/ArchonBase/Props/archon_crimson_crystal_node", crystals[i, 0], crystals[i, 1], i * 33f, 5.5f + (i % 2) * 2.0f, solid: false);
            }

            Add("SporeNode_Pit_W", "Models/ArchonBase/Props/resource_organic_spore_node", -138f, -12f, 18f, 4.4f, solid: false);
            Add("SporeNode_Pit_S", "Models/ArchonBase/Props/resource_organic_spore_node", -138f, -58f, 112f, 4.1f, solid: false);
            Add("SporeNode_Ext_E", "Models/ArchonBase/Props/resource_organic_spore_node", 136f, -162f, -45f, 4.2f, solid: false);

            // 8. Espirais secundarias & Armada Arconde estacionada em orbita baixa sobre a Doca Estelar
            Add("Sec_Citadel_Crown", "Models/ArchonBase/Props/archon_dark_citadel_spire", 0f, 198f, 180f, 26f);
            Add("Sec_Barracks_Vault", "Models/ArchonBase/Props/archon_wall_tower", -136f, 96f, 130f, 16f);
            Add("Sec_Sanctum_Spire", "Models/ArchonBase/Props/archon_dark_citadel_spire", 136f, 96f, -130f, 19f);
            Add("Sec_Refinery_Mine", "Models/ArchonBase/Props/archon_crimson_crystal_node", 156f, -168f, -120f, 7.5f, solid: false);

            Add("ArchonShip_Dreadnought", "Models/Ships/Armada/ship_archon_siege_dreadnought", 232f, -38f, -70f, 16f, solid: false, tint: false, yOverride: 26f, floatingShip: true);
            Add("ArchonShip_Scythe_01", "Models/Ships/Armada/ship_archon_void_scythe", 184f, -92f, -40f, 6.5f, solid: false, tint: false, yOverride: 16f, floatingShip: true);
            Add("ArchonShip_Lance_01", "Models/Ships/Armada/ship_archon_lightning_lance", 196f, 18f, -125f, 11f, solid: false, tint: false, yOverride: 21f, floatingShip: true);

            return list;
        }

        public static IReadOnlyList<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new[]
            {
                new PlanetaryHabitatDef
                {
                    Id = "archon_portao_sul",
                    NamePt = "Portao da Espinha Carmesim",
                    NameEn = "Crimson Spine Gate",
                    SubtitlePt = "Avenida de entrada vigiada pelas torres do Imperio Arconde",
                    SubtitleEn = "Entry causeway guarded by Archon spire towers",
                    CenterX = 0f, CenterZ = -152f, RadiusX = 95f, RadiusZ = 80f, PrimaryElevationY = 0f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.UmbralChillPolarity,
                    FogTintRgb = new HabitatRgb(0.14f, 0.06f, 0.10f),
                    GroundTintRgb = new HabitatRgb(0.24f, 0.20f, 0.24f),
                    LightTintRgb = new HabitatRgb(0.96f, 0.42f, 0.36f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 200, ExplorerDustReward = 20, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "archon_patio_guerra",
                    NamePt = "Patio da Mesa de Guerra",
                    NameEn = "War Table Courtyard",
                    SubtitlePt = "Centro tatico para lancar invasoes de Conquista Planetaria RTS",
                    SubtitleEn = "Tactical hub to launch Planetary Conquest RTS battles",
                    CenterX = 0f, CenterZ = -28f, RadiusX = 92f, RadiusZ = 75f, PrimaryElevationY = 0.8f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.UmbralChillPolarity,
                    FogTintRgb = new HabitatRgb(0.12f, 0.05f, 0.10f),
                    GroundTintRgb = new HabitatRgb(0.20f, 0.18f, 0.22f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.48f, 0.34f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 250, ExplorerDustReward = 25, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "archon_conselho_generais",
                    NamePt = "Conselho dos Seis Generais",
                    NameEn = "Council of the Six Generals",
                    SubtitlePt = "Altar de invocacao cercado pelos pedestais de Vorath a Malakor",
                    SubtitleEn = "Summoning altar ringed by pedestals from Vorath to Malakor",
                    CenterX = AltarCenterX, CenterZ = AltarCenterZ, RadiusX = 72f, RadiusZ = 62f, PrimaryElevationY = 1.6f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.SolarHeatPolarity,
                    FogTintRgb = new HabitatRgb(0.18f, 0.05f, 0.09f),
                    GroundTintRgb = new HabitatRgb(0.26f, 0.16f, 0.20f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.36f, 0.30f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 300, ExplorerDustReward = 30, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "archon_acropole_cidadela",
                    NamePt = "Acropole da Cidadela Catedral",
                    NameEn = "Cathedral Citadel Acropolis",
                    SubtitlePt = "Trono sombrio sob a silhueta do Avatar de Malakor",
                    SubtitleEn = "Dark throne beneath the silhouette of Malakor's Avatar",
                    CenterX = CitadelCenterX, CenterZ = CitadelCenterZ, RadiusX = 96f, RadiusZ = 82f, PrimaryElevationY = 4.2f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.UmbralChillPolarity,
                    FogTintRgb = new HabitatRgb(0.16f, 0.04f, 0.08f),
                    GroundTintRgb = new HabitatRgb(0.18f, 0.14f, 0.18f),
                    LightTintRgb = new HabitatRgb(0.95f, 0.30f, 0.28f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 350, ExplorerDustReward = 35, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "archon_doca_estelar",
                    NamePt = "Doca Estelar Imperial",
                    NameEn = "Imperial Starship Dock",
                    SubtitlePt = "Atracadouro de Dreadnoughts e portal de retorno a Nave-Mae",
                    SubtitleEn = "Dreadnought berth and return beacon to the Mothership",
                    CenterX = 148f, CenterZ = -45f, RadiusX = 76f, RadiusZ = 72f, PrimaryElevationY = 1.2f,
                    MinLevel = 1, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.GeothermalUpdraft,
                    FogTintRgb = new HabitatRgb(0.10f, 0.07f, 0.14f),
                    GroundTintRgb = new HabitatRgb(0.22f, 0.22f, 0.28f),
                    LightTintRgb = new HabitatRgb(0.86f, 0.44f, 0.62f),
                    NativeSpeciesIds = Array.Empty<string>(),
                    ExplorerXpReward = 250, ExplorerDustReward = 25, IsSafeSanctuary = true
                }
            };
        }

        public static float SampleTerrainVisualY(float x, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return 0f;

            float dist = (float)Math.Sqrt(x * x + z * z);

            // Base plana do patio principal (0.8m)
            float baseY = 0.0f;

            // Elevacao da praca da Mesa de Guerra
            float courtyard = 1f - PlanetaryHabitatSystem.Smoothstep(75f, 130f, Distance2(x, z, 0f, -28f));
            baseY = PlanetaryHabitatSystem.Lerp(baseY, 0.8f, courtyard);

            // Dais elevado do Conselho dos Generais (1.6m)
            float councilDais = 1f - PlanetaryHabitatSystem.Smoothstep(38f, 62f, Distance2(x, z, AltarCenterX, AltarCenterZ));
            baseY = Math.Max(baseY, PlanetaryHabitatSystem.Lerp(0.8f, 1.6f, councilDais));

            // Acropole elevada da Cidadela Catedral (4.2m) com rampa suave no eixo X=0
            float acropolis = 1f - PlanetaryHabitatSystem.Smoothstep(62f, 96f, Distance2(x, z, CitadelCenterX, CitadelCenterZ));
            float northRamp = PlanetaryHabitatSystem.Smoothstep(62f, 112f, z)
                            * (1f - PlanetaryHabitatSystem.Smoothstep(22f, 48f, Math.Abs(x)));
            baseY = Math.Max(baseY, Math.Max(acropolis * 4.2f, northRamp * 4.0f));

            // Plataforma da Doca Estelar (1.2m)
            float dockPad = 1f - PlanetaryHabitatSystem.Smoothstep(42f, 72f, Distance2(x, z, 148f, -45f));
            baseY = Math.Max(baseY, dockPad * 1.2f);

            // Ondulacao suave fora do nucleo caminhavel
            float outerMask = PlanetaryHabitatSystem.Smoothstep(175f, 250f, dist);
            float ridgeNoise = (float)(Math.Sin(x * 0.014) * Math.Cos(z * 0.013) + Math.Sin((x - z) * 0.022) * 0.5);
            float calderaWall = PlanetaryHabitatSystem.Smoothstep(245f, 445f, dist) * (24f + ridgeNoise * 8.5f);

            // Leve depressao no fosso sudoeste/sudeste
            float pitMask = 1f - PlanetaryHabitatSystem.Smoothstep(16f, 42f, Distance2(x, z, -152f, -34f));
            float finalY = baseY + outerMask * ridgeNoise * 1.4f + calderaWall - pitMask * 0.6f;

            // Garante avenida sul lisa entre spawn (0, -188) e portao (0, -158)
            float southRoad = (1f - PlanetaryHabitatSystem.Smoothstep(14f, 26f, Math.Abs(x)))
                            * PlanetaryHabitatSystem.Smoothstep(-220f, -195f, z)
                            * (1f - PlanetaryHabitatSystem.Smoothstep(-85f, -55f, z));
            finalY = PlanetaryHabitatSystem.Lerp(finalY, 0.0f, southRoad * (1f - courtyard));

            return finalY;
        }

        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
            {
                walkable = false;
                return 0f;
            }

            float dist = (float)Math.Sqrt(x * x + z * z);
            bool inFortress = dist <= 228f;
            bool onSouthApproach = Math.Abs(x) <= 28f && z >= -218f && z <= -120f;
            bool onDock = Distance2(x, z, 148f, -45f) <= 64f;
            bool onPit = Distance2(x, z, -152f, -34f) <= 52f;
            bool onExtractor = Distance2(x, z, DarkExtractorX, DarkExtractorZ) <= 44f;

            walkable = inFortress || onSouthApproach || onDock || onPit || onExtractor;
            return SampleTerrainVisualY(x, z);
        }

        public static PlanetarySoilSample ComputeSoilWeights(float x, float z, float h, float slope)
        {
            float dist = (float)Math.Sqrt(x * x + z * z);
            float roadMask = (1f - PlanetaryHabitatSystem.Smoothstep(12f, 24f, Math.Abs(x)))
                           * (z >= -210f && z <= 140f ? 1f : 0f);
            float daisMask = 1f - PlanetaryHabitatSystem.Smoothstep(28f, 52f, Distance2(x, z, AltarCenterX, AltarCenterZ));
            float dockMask = 1f - PlanetaryHabitatSystem.Smoothstep(34f, 62f, Distance2(x, z, 148f, -45f));
            float slopeRock = PlanetaryHabitatSystem.Smoothstep(0.18f, 0.55f, slope);
            float ridgeMask = PlanetaryHabitatSystem.Smoothstep(220f, 360f, dist);

            // 6 camadas PBR: [0] ground_rock, [1] mat_basalt_ore, [2] mat_slate_armor, [3] crystal_vein_bedrock, [4] ground_asphalt, [5] ground_mud
            float w0 = 0.25f + ridgeMask * 0.55f;
            float w1 = 0.35f + slopeRock * 1.15f;
            float w2 = daisMask * 1.45f + dockMask * 0.90f;
            float w3 = (1f - PlanetaryHabitatSystem.Smoothstep(18f, 44f, Distance2(x, z, CitadelCenterX, CitadelCenterZ))) * 1.35f + daisMask * 0.35f;
            float w4 = roadMask * 1.25f;
            float w5 = Math.Max(0f, 0.22f - Math.Abs(h) * 0.04f);

            float wetness = PlanetaryHabitatSystem.Clamp01(roadMask * 0.25f + daisMask * 0.45f + dockMask * 0.55f);
            float crimsonRing = Math.Max(
                1f - PlanetaryHabitatSystem.Smoothstep(0f, 8f, Math.Abs(Distance2(x, z, AltarCenterX, AltarCenterZ) - 24f)),
                1f - PlanetaryHabitatSystem.Smoothstep(0f, 10f, Math.Abs(Distance2(x, z, CitadelCenterX, CitadelCenterZ) - 36f)));
            float emissive = PlanetaryHabitatSystem.Clamp01(crimsonRing * 0.72f + daisMask * 0.22f);

            return PlanetarySoilSample.CreateNormalized(w0, w1, w2, w3, w4, w5, wetness, emissive);
        }

        private static float Distance2(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
