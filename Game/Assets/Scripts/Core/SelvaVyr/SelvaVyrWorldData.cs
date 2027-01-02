using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.SelvaVyr
{
    public enum SelvaVyrZoneId
    {
        Zone06a_PantanoDeEsporos = 0,
        Zone06b_RaizesDaCopaMae = 1,
        Zone06c_BercarioDraconico = 2,
        Zone06d_SantuarioDragaAlquimica = 3
    }

    public enum SelvaVyrAssetCategory
    {
        Architecture = 0,
        Bridge = 1,
        Flora = 2,
        DredgeMachinery = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum SelvaVyrInteractKind
    {
        None = 0,
        Checkpoint = 1,
        NyraCompanion = 2,
        CriaAlbinaDilemma = 3,
        MotherFlowerAlpha = 4,
        MotherFlowerBeta = 5,
        MotherFlowerGamma = 6,
        DredgeSporeBarrier = 7,
        NectarPurifyingFountain = 8,
        TreasureChest = 9,
        SuperChest = 10,
        LifeCrystalAltar = 11,
        MothershipExtractionPad = 12
    }

    public sealed class SelvaVyrAssetSlotSpec
    {
        public string SlotId;
        public SelvaVyrAssetCategory Category;
        public string DropInResourcePath;      // Caminho plug-and-play em Resources/Models/SelvaVyr/...
        public string FallbackResourcePath;    // Modelo 3D real ja existente em Resources/ (zero caixa cinza)
        public float PosX;
        public float PosY;
        public float PosZ;
        public float YawDegrees;
        public float Scale = 1f;
        public float ExpectedSizeX = 4f;
        public float ExpectedSizeY = 4f;
        public float ExpectedSizeZ = 4f;
        public bool SolidCollider;
        public bool AutoFitHeight = true;
        public SelvaVyrInteractKind InteractKind = SelvaVyrInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.4f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != SelvaVyrInteractKind.None;
    }

    public sealed class SelvaVyrEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public SelvaVyrZoneId Zone;
        public int Level;
        public bool IsMiniBoss;
        public bool IsFinalBoss;
        public bool IsHordeReinforcement;
        public float PosX;
        public float PosZ;
        public float PatrolRadius;
        public string DropInModelPath;
        public string FallbackModelPath;
        public float VisualHeightMeters;
    }

    /// <summary>
    /// Planta analitica 100% C# puro (zero UnityEngine) da <b>6a Fase - Selva Venenosa de Vyr (2000m x 2000m)</b>,
    /// topologia <see cref="OpenWorldTopologyKind.TwoTierWetlandDeltaAndCanopy"/>:
    /// - <b>Nucleo narrativo interno (+-480m, intacto):</b> 6 ilhas de pantano organico (Nivel 1, Y = 0..4m) e
    ///   Rodovia Elevada de Raizes da Copa-Mae (Nivel 2, Y = +18m) com 6 rampas suaves;
    /// - <b>Anel Externo da Copa da Selva (R = 460..920m):</b> costurado suavemente da borda interna com
    ///   4 amplas pontes/trilhas de raizes (N/S/E/W) ate +-980m e crista natural de selva em R = 940..1000m;
    /// - 7 Habitats autenticos, 6 Santuarios de Lore, 5 Checkpoints para Fast-Travel [M] e 28 spawns escalando (Lv. 64 -> 78).
    /// </summary>
    public static class SelvaVyrWorldData
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.TwoTierWetlandDeltaAndCanopy;
        public const float HalfExtentMeters = 1000f; // -1000m .. +1000m (2000m x 2000m)
        public const float DefaultSpawnX = -320f;
        public const float DefaultSpawnZ = -360f;

        // Anel Externo da Copa da Selva (R = 460..920m), 4 pontes/trilhas largas (N/S/E/W) ate +-980m e crista 940..1000m
        public const float OuterRingInnerRadius = 460f;
        public const float OuterRingOuterRadius = 920f;
        public const float OuterWalkableInnerRadius = 520f;
        public const float OuterTrailEndMeters = 980f;
        public const float OuterTrailHalfWidth = 22f;
        public const float OuterRidgeInnerRadius = 940f;
        public const float OuterRidgeOuterRadius = 1000f;
        public const float OuterRingBaseFloorY = 1.8f;

        // Coordenadas canonicas das 4 pontes/trilhas cardeais de raizes (+ conector da Fonte NO)
        public const float TrailNorthConnectorAx = -280f;
        public const float TrailNorthConnectorAz = 386f;
        public const float TrailNorthConnectorBx = -280f;
        public const float TrailNorthConnectorBz = 560f;
        public const float TrailNorthConnectorHalfWidth = 20f;
        public const float TrailNorthConnectorStartY = 3.2f;

        public const float TrailNorthAx = 0f;
        public const float TrailNorthAz = 540f;
        public const float TrailNorthBx = 0f;
        public const float TrailNorthBz = OuterTrailEndMeters;

        public const float TrailSouthAx = 60f;
        public const float TrailSouthAz = -313f;
        public const float TrailSouthBx = 60f;
        public const float TrailSouthBz = -OuterTrailEndMeters;
        public const float TrailSouthStartY = 0.76f;

        public const float TrailEastAx = 358f;
        public const float TrailEastAz = -18f;
        public const float TrailEastBx = OuterTrailEndMeters;
        public const float TrailEastBz = -18f;
        public const float TrailEastStartY = 2.6f;

        public const float TrailWestAx = -368f;
        public const float TrailWestAz = -64f;
        public const float TrailWestBx = -OuterTrailEndMeters;
        public const float TrailWestBz = -64f;
        public const float TrailWestStartY = 1.91f;

        // Centros canonicos dos 7 habitats
        public const float DeltaCenterX = -320f;
        public const float DeltaCenterZ = -360f;
        public const float MangroveCenterX = 280f;
        public const float MangroveCenterZ = -290f;
        public const float MushroomCenterX = -350f;
        public const float MushroomCenterZ = 40f;
        public const float CanopyCenterX = 0f;
        public const float CanopyCenterZ = 0f;
        public const float CanopyElevationY = 18.0f;
        public const float CanopyInnerRadius = 82f;
        public const float CanopyOuterRadius = 114f;
        public const float NurseryCenterX = 340f;
        public const float NurseryCenterZ = 80f;
        public const float SpringCenterX = -280f;
        public const float SpringCenterZ = 310f;
        public const float AntechamberCenterX = 60f;
        public const float AntechamberCenterZ = 260f;

        public const float ArenaCenterX = 60f;
        public const float ArenaCenterZ = 370f;
        public const float ArenaRadius = 56f;

        // Barreira de Esporos / Comporta Alquimica (acesso a Arena da Draga Incendiaria)
        public const float BarrierGateX = 60f;
        public const float BarrierGateZ = 308f;
        public const float BarrierGateHalfWidth = 24f;

        // Checkpoints adicionais para Fast-Travel [M] (5 checkpoints totais)
        public const string Checkpoint04Mangrove = "cp_vyr_04_mangrove";
        public const string Checkpoint05NectarSpring = "cp_vyr_05_nectar_spring";

        public static string GetZoneDisplayName(SelvaVyrZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case SelvaVyrZoneId.Zone06a_PantanoDeEsporos:
                    return english ? "06a - Spore Delta & Mangrove" : "06a - Delta de Esporos & Manguezal";
                case SelvaVyrZoneId.Zone06b_RaizesDaCopaMae:
                    return english ? "06b - Canopy Highway & Spring" : "06b - Copa-Mae, Cogumelos & Fonte";
                case SelvaVyrZoneId.Zone06c_BercarioDraconico:
                    return english ? "06c - Draconic Nursery" : "06c - Bercario Draconico";
                case SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica:
                    return english ? "06d - Alchemical Dredge Sanctuary" : "06d - Santuario da Draga Alquimica";
                default:
                    return "Selva de Vyr";
            }
        }

        public static SelvaVyrZoneId ClassifyZone(float x, float z)
        {
            if (z >= 200f && x >= -70f && x <= 210f)
                return SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica;
            if (x >= 165f && z >= -105f)
                return SelvaVyrZoneId.Zone06c_BercarioDraconico;
            if (z <= -155f)
                return SelvaVyrZoneId.Zone06a_PantanoDeEsporos;
            return SelvaVyrZoneId.Zone06b_RaizesDaCopaMae;
        }

        /// <summary>
        /// Rios e lagoas profundas de veneno acido bioluminescente sob as pontes de raizes e a Copa-Mae.
        /// </summary>
        public static bool IsVenomLagoonOrGorge(float x, float z)
        {
            // Grande Lagoa Central Bioluminescente sob a Rodovia Elevada da Copa-Mae (Tier 2)
            float distCenter = (float)Math.Sqrt(x * x + z * z);
            if (distCenter < 228f)
                return true;

            // Rio acido sul entre Delta SO e Manguezal SE
            if (PlanetaryHabitatSystem.DistanceToSegment(x, z, -20f, -490f, 0f, -180f) < 42f)
                return true;

            // Garganta toxica norte contornando a Arena da Draga Incendiaria
            float dx = x - ArenaCenterX;
            float dz = z - ArenaCenterZ;
            float dArena = (float)Math.Sqrt(dx * dx + dz * dz);
            if (dArena > ArenaRadius + 2f && dArena < ArenaRadius + 34f)
                return true;

            // Canal leste entre Manguezal SE e Bercario Draconico
            if (PlanetaryHabitatSystem.DistanceToSegment(x, z, 195f, -135f, 470f, -110f) < 28f)
                return true;

            // Canal oeste entre Floresta de Cogumelos e Fonte Ancestral
            if (PlanetaryHabitatSystem.DistanceToSegment(x, z, -470f, 180f, -195f, 175f) < 26f)
                return true;

            return false;
        }

        /// <summary>
        /// Pocas rasas de veneno acido sobre o solo das ilhas (dano ambiental fora de BioNectarSanctuary).
        /// O cais de spawn SO (-320, -360) e toda a Copa-Mae (+18m) ficam 100% livres de dano.
        /// </summary>
        public static bool IsSurfaceAcidVenomPool(float x, float z)
        {
            if (InCircle(x, z, 260f, -252f, 12.0f)) return true;
            if (InCircle(x, z, 322f, -318f, 11.5f)) return true;
            if (InCircle(x, z, -318f, -302f, 9.5f)) return true;
            if (InCircle(x, z, -398f, 22f, 11.0f)) return true;
            if (InCircle(x, z, 60f, 242f, 7.5f)) return true;
            if (InCircle(x, z, 304f, 122f, 9.5f)) return true;
            return false;
        }

        public static bool IsVenomHazard(float x, float z) =>
            IsVenomLagoonOrGorge(x, z) || IsSurfaceAcidVenomPool(x, z);

        /// <summary>
        /// Os 7 habitats autenticos de Selva Venenosa de Vyr (2000m x 2000m).
        /// </summary>
        public static List<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new List<PlanetaryHabitatDef>(7)
            {
                new PlanetaryHabitatDef
                {
                    Id = "vyr_delta_esporos_turquesa",
                    NamePt = "Delta dos Esporos Turquesa",
                    NameEn = "Turquoise Spore Delta",
                    SubtitlePt = "Cais seguro de bio-nectar sobre o delta bioluminescente",
                    SubtitleEn = "Safe bio-nectar pier over the bioluminescent delta",
                    CenterX = DeltaCenterX, CenterZ = DeltaCenterZ,
                    RadiusX = 122f, RadiusZ = 112f,
                    PrimaryElevationY = 0f,
                    MinLevel = 64, MaxLevel = 65,
                    EnvironmentEffect = HabitatEnvironmentEffect.BioNectarSanctuary,
                    FogTintRgb = new HabitatRgb(0.06f, 0.24f, 0.22f),
                    GroundTintRgb = new HabitatRgb(0.18f, 0.50f, 0.42f),
                    LightTintRgb = new HabitatRgb(0.56f, 0.96f, 0.84f),
                    NativeSpeciesIds = new[] { SelvaVyrIds.CarnivoreBloomSpeciesId },
                    ExplorerXpReward = 300, ExplorerDustReward = 160,
                    IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "vyr_manguezal_acido",
                    NamePt = "Manguezal Acido das Aguas-Vivas",
                    NameEn = "Acid Jellyfish Mangrove",
                    SubtitlePt = "Ilha sudeste saturada por esporos acidos e nevoa violeta",
                    SubtitleEn = "Southeastern island steeped in acid spores and violet mist",
                    CenterX = MangroveCenterX, CenterZ = MangroveCenterZ,
                    RadiusX = 132f, RadiusZ = 120f,
                    PrimaryElevationY = 1.2f,
                    MinLevel = 70, MaxLevel = 72,
                    EnvironmentEffect = HabitatEnvironmentEffect.AcidSporeMist,
                    FogTintRgb = new HabitatRgb(0.11f, 0.16f, 0.24f),
                    GroundTintRgb = new HabitatRgb(0.24f, 0.34f, 0.38f),
                    LightTintRgb = new HabitatRgb(0.68f, 0.82f, 0.98f),
                    NativeSpeciesIds = new[] { SelvaVyrIds.CarnivoreBloomSpeciesId, SelvaVyrIds.VenomStalkerSpeciesId },
                    ExplorerXpReward = 380, ExplorerDustReward = 200,
                    IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "vyr_floresta_cogumelos",
                    NamePt = "Floresta de Cogumelos Gigantes",
                    NameEn = "Giant Mushroom Forest",
                    SubtitlePt = "Raizes luminosas e as Flores-Mae da Copa",
                    SubtitleEn = "Luminous roots sheltering the Mother-Flowers",
                    CenterX = MushroomCenterX, CenterZ = MushroomCenterZ,
                    RadiusX = 124f, RadiusZ = 136f,
                    PrimaryElevationY = 2.0f,
                    MinLevel = 68, MaxLevel = 70,
                    EnvironmentEffect = HabitatEnvironmentEffect.AcidSporeMist,
                    FogTintRgb = new HabitatRgb(0.08f, 0.22f, 0.18f),
                    GroundTintRgb = new HabitatRgb(0.20f, 0.44f, 0.30f),
                    LightTintRgb = new HabitatRgb(0.76f, 0.96f, 0.56f),
                    NativeSpeciesIds = new[] { SelvaVyrIds.VenomStalkerSpeciesId, SelvaVyrIds.CrystalWyvernSpeciesId },
                    ExplorerXpReward = 420, ExplorerDustReward = 230,
                    IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "vyr_copa_mae_alta",
                    NamePt = "Passarelas Altas da Copa-Mae",
                    NameEn = "Mother-Canopy Skywalks",
                    SubtitlePt = "Rodovia elevada de raizes a +18m acima da lagoa toxica",
                    SubtitleEn = "Elevated living-root highway +18m above the toxic lagoon",
                    CenterX = CanopyCenterX, CenterZ = CanopyCenterZ,
                    RadiusX = 132f, RadiusZ = 132f,
                    PrimaryElevationY = CanopyElevationY,
                    MinLevel = 69, MaxLevel = 71,
                    EnvironmentEffect = HabitatEnvironmentEffect.BioNectarSanctuary,
                    FogTintRgb = new HabitatRgb(0.10f, 0.28f, 0.26f),
                    GroundTintRgb = new HabitatRgb(0.30f, 0.62f, 0.48f),
                    LightTintRgb = new HabitatRgb(0.92f, 0.94f, 0.66f),
                    NativeSpeciesIds = new[] { SelvaVyrIds.CrystalWyvernSpeciesId },
                    ExplorerXpReward = 500, ExplorerDustReward = 280,
                    IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "vyr_bercario_draconico",
                    NamePt = "Bercario Draconico de Vitral",
                    NameEn = "Stained-Glass Draconic Nursery",
                    SubtitlePt = "Ninho da Cria Albina guardado pela Soberana Bioluminescente",
                    SubtitleEn = "Nest of the Albino Hatchling guarded by the Bio Sovereign",
                    CenterX = NurseryCenterX, CenterZ = NurseryCenterZ,
                    RadiusX = 122f, RadiusZ = 132f,
                    PrimaryElevationY = 2.6f,
                    MinLevel = 73, MaxLevel = 75,
                    EnvironmentEffect = HabitatEnvironmentEffect.None,
                    FogTintRgb = new HabitatRgb(0.08f, 0.24f, 0.30f),
                    GroundTintRgb = new HabitatRgb(0.24f, 0.48f, 0.50f),
                    LightTintRgb = new HabitatRgb(0.62f, 0.94f, 1.00f),
                    NativeSpeciesIds = new[] { SelvaVyrIds.CrystalWyvernSpeciesId, SelvaVyrIds.BioSovereignMiniBossId },
                    ExplorerXpReward = 540, ExplorerDustReward = 300,
                    IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "vyr_fonte_ancestral",
                    NamePt = "Fonte Ancestral de Nectar Purificador",
                    NameEn = "Ancestral Purifying Nectar Spring",
                    SubtitlePt = "Santuario noroeste cuja seiva neutraliza qualquer veneno",
                    SubtitleEn = "Northwestern sanctuary whose sap neutralizes all venom",
                    CenterX = SpringCenterX, CenterZ = SpringCenterZ,
                    RadiusX = 118f, RadiusZ = 114f,
                    PrimaryElevationY = 3.2f,
                    MinLevel = 72, MaxLevel = 73,
                    EnvironmentEffect = HabitatEnvironmentEffect.BioNectarSanctuary,
                    FogTintRgb = new HabitatRgb(0.08f, 0.30f, 0.24f),
                    GroundTintRgb = new HabitatRgb(0.26f, 0.58f, 0.46f),
                    LightTintRgb = new HabitatRgb(0.74f, 1.00f, 0.80f),
                    NativeSpeciesIds = new[] { SelvaVyrIds.VenomStalkerSpeciesId, SelvaVyrIds.CrystalWyvernSpeciesId },
                    ExplorerXpReward = 520, ExplorerDustReward = 290,
                    IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "vyr_draga_alquimica",
                    NamePt = "Draga Alquimica & Altar da Vida",
                    NameEn = "Alchemical Dredge & Life Altar",
                    SubtitlePt = "Arena do Alquimista Corrompido e Fragmento 6/7",
                    SubtitleEn = "Corrupted Alchemist arena and Crystal of Life fragment",
                    CenterX = ArenaCenterX, CenterZ = ArenaCenterZ,
                    RadiusX = 118f, RadiusZ = 114f,
                    PrimaryElevationY = 4.0f,
                    MinLevel = 73, MaxLevel = 78,
                    EnvironmentEffect = HabitatEnvironmentEffect.AcidSporeMist,
                    FogTintRgb = new HabitatRgb(0.16f, 0.12f, 0.24f),
                    GroundTintRgb = new HabitatRgb(0.32f, 0.24f, 0.38f),
                    LightTintRgb = new HabitatRgb(0.92f, 0.64f, 0.42f),
                    NativeSpeciesIds = new[] { SelvaVyrIds.CrystalWyvernSpeciesId, SelvaVyrIds.CorruptedAlchemistBossId },
                    ExplorerXpReward = 680, ExplorerDustReward = 400,
                    IsSafeSanctuary = false
                }
            };
        }

        /// <summary>
        /// 6 Santuarios de Lore distribuidos nos habitats de Selva de Vyr (fallbacks 100% verificados em disco).
        /// </summary>
        public static List<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new List<HabitatLoreShrineDef>(6)
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_vyr_delta",
                    HabitatId = "vyr_delta_esporos_turquesa",
                    PosX = -302f, PosZ = -396f,
                    TitlePt = "Juramento do Cais Vivo",
                    TitleEn = "Oath of the Living Pier",
                    LoreTextPt = "Os esporos turquesa nao curam por compaixao: eles mantem vivos aqueles que aceitam respirar no ritmo da Copa-Mae.",
                    LoreTextEn = "The turquoise spores do not heal out of mercy: they sustain those who consent to breathe in rhythm with the Mother-Canopy.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_vyr_mangrove",
                    HabitatId = "vyr_manguezal_acido",
                    PosX = 288f, PosZ = -336f,
                    TitlePt = "Cancao das Aguas-Vivas",
                    TitleEn = "Song of the Floating Jellies",
                    LoreTextPt = "Antes da Draga chegar, as aguas-vivas guiavam as correntes luminosas entre o manguezal e o bercario sem queimar uma unica folha.",
                    LoreTextEn = "Before the Dredge arrived, the jellyfish guided luminous currents between mangrove and nursery without scorching a single leaf.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_vyr_mushrooms",
                    HabitatId = "vyr_floresta_cogumelos",
                    PosX = -376f, PosZ = 66f,
                    TitlePt = "Cronica dos Dutos de Polinizaçao",
                    TitleEn = "Chronicle of the Pollination Ducts",
                    LoreTextPt = "Cada Flor-Mae atua como um pulmao planetario. Quando as tres respiram em coro, ate a nevoa da Ordem recua.",
                    LoreTextEn = "Each Mother-Flower acts as a planetary lung. When all three breathe in unison, even the Order's toxic fog retreats.",
                    FallbackModelPath = "Models/Stage01Props/prop_mushroom_bio_01"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_vyr_canopy",
                    HabitatId = "vyr_copa_mae_alta",
                    PosX = 0f, PosZ = 22f,
                    TitlePt = "Memoria da Rodovia Elevada",
                    TitleEn = "Memory of the Skyway Roots",
                    LoreTextPt = "A dezoito metros acima do veneno, a Copa-Mae entrelaçou suas raizes para oferecer uma estrada sagrada a todas as especies.",
                    LoreTextEn = "Eighteen meters above the venom, the Mother-Canopy wove her roots into a sacred skyway shared by every species.",
                    FallbackModelPath = "Models/VaelMora/cristal_ciano_nodulo"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_vyr_nursery",
                    HabitatId = "vyr_bercario_draconico",
                    PosX = 376f, PosZ = 98f,
                    TitlePt = "Vigia da Cria Albina",
                    TitleEn = "Vigil of the Albino Hatchling",
                    LoreTextPt = "Nascida sem pigmento protetor, a pequena serpe carrega em suas escamas a chave para purificar as cinzas da Draga.",
                    LoreTextEn = "Born without protective pigment, the hatchling carries in her scales the key to purifying the Dredge's ashes.",
                    FallbackModelPath = "Models/AureaNexo/Props/prop_crystal_flora_planter"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_vyr_spring",
                    HabitatId = "vyr_fonte_ancestral",
                    PosX = -312f, PosZ = 338f,
                    TitlePt = "Manancial do Cristal da Vida",
                    TitleEn = "Wellspring of the Life Crystal",
                    LoreTextPt = "A seiva dourada desta fonte brota diretamente da raiz que guarda o sexto fragmento do destino.",
                    LoreTextEn = "The golden sap of this spring wells directly from the root cradling the sixth fragment of destiny.",
                    FallbackModelPath = "Models/AureaNexo/Props/prop_district_crystal_fountain"
                }
            };
        }

        /// <summary>
        /// Amostra a altura caminhavel oficial Y em qualquer coordenada (X, Z) do delta em 2 niveis (2000m x 2000m).
        /// Nivel 1: 6 ilhas de pantano (Y = 0..4m). Nivel 2: Rodovia elevada da Copa-Mae (Y = +18m) sobre a lagoa central.
        /// Externo: Anel da Copa da Selva (R = 520..920m) e 4 amplas pontes/trilhas de raizes (N/S/E/W) ate +-980m.
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -7f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            void TryBridge(float ax, float az, float bx, float bz, float halfW, float yA, float yB)
            {
                float abx = bx - ax;
                float abz = bz - az;
                float lenSq = abx * abx + abz * abz;
                if (lenSq < 1e-6f) return;
                float t = Clamp01(((x - ax) * abx + (z - az) * abz) / lenSq);
                float px = ax + abx * t;
                float pz = az + abz * t;
                float dx = x - px;
                float dz = z - pz;
                if (dx * dx + dz * dz <= halfW * halfW)
                    TryPlate(Lerp(yA, yB, t));
            }

            // === NIVEL 1: 6 ILHAS DE PANTANO ORGANICO (Y = 0..4m) ===
            if (InCircle(x, z, DeltaCenterX, DeltaCenterZ, 94f))
                TryPlate(0.0f);

            if (InCircle(x, z, MangroveCenterX, MangroveCenterZ, 96f))
                TryPlate(1.2f);

            if (PlanetaryHabitatSystem.InEllipse(x, z, MushroomCenterX, MushroomCenterZ, 92f, 108f))
                TryPlate(2.0f);

            if (PlanetaryHabitatSystem.InEllipse(x, z, NurseryCenterX, NurseryCenterZ, 92f, 108f))
                TryPlate(2.6f);

            if (InCircle(x, z, SpringCenterX, SpringCenterZ, 90f))
                TryPlate(3.2f);

            if (InCircle(x, z, AntechamberCenterX, AntechamberCenterZ, 48f))
                TryPlate(4.0f);

            if (InCircle(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius))
                TryPlate(4.0f);

            // Pontes perimetrais de raizes (Nivel 1)
            TryBridge(-238f, -342f, 196f, -300f, 17f, 0.0f, 1.2f);   // SW Delta <-> SE Mangrove
            TryBridge(-330f, -276f, -348f, -54f, 17f, 0.0f, 2.0f);   // SW Delta <-> W Mushrooms
            TryBridge(298f, -204f, 336f, -18f, 17f, 1.2f, 2.6f);     // SE Mangrove <-> E Nursery
            TryBridge(-342f, 134f, -296f, 228f, 17f, 2.0f, 3.2f);    // W Mushrooms <-> NW Spring
            TryBridge(-198f, 298f, 22f, 264f, 17f, 3.2f, 4.0f);      // NW Spring <-> N Antechamber
            TryBridge(266f, 138f, 96f, 238f, 17f, 2.6f, 4.0f);       // E Nursery <-> N Antechamber
            TryBridge(60f, 296f, 60f, 326f, 19f, 4.0f, 4.0f);        // N Antechamber <-> Arena (Barrier at z=308)

            // === NIVEL 2: RODOVIA ELEVADA DA COPA-MAE (Y = +18m sobre a lagoa central!) ===
            float rCenter = (float)Math.Sqrt(x * x + z * z);
            if (rCenter >= CanopyInnerRadius && rCenter <= CanopyOuterRadius)
                TryPlate(CanopyElevationY);
            if (rCenter <= 44f)
                TryPlate(CanopyElevationY);

            // 4 Passarelas radiais ligando o anel externo ao santuario central da Copa-Mae
            TryBridge(0f, 38f, 0f, 88f, 14f, CanopyElevationY, CanopyElevationY);
            TryBridge(0f, -38f, 0f, -88f, 14f, CanopyElevationY, CanopyElevationY);
            TryBridge(38f, 0f, 88f, 0f, 14f, CanopyElevationY, CanopyElevationY);
            TryBridge(-38f, 0f, -88f, 0f, 14f, CanopyElevationY, CanopyElevationY);

            // 6 Rampas suaves de raiz conectando Nivel 1 -> Nivel 2 (inclinacao maxima ~6.5 graus!)
            TryBridge(-246f, -298f, -72f, -68f, 16f, 0.0f, CanopyElevationY);  // SW Delta -> Canopy
            TryBridge(206f, -220f, 72f, -68f, 15f, 1.2f, CanopyElevationY);    // SE Mangrove -> Canopy
            TryBridge(-266f, 26f, -98f, 10f, 15f, 2.0f, CanopyElevationY);     // W Mushrooms -> Canopy
            TryBridge(258f, 60f, 98f, 22f, 15f, 2.6f, CanopyElevationY);       // E Nursery -> Canopy
            TryBridge(-212f, 244f, -66f, 76f, 15f, 3.2f, CanopyElevationY);    // NW Spring -> Canopy
            TryBridge(44f, 218f, 22f, 96f, 16f, 4.0f, CanopyElevationY);       // N Antechamber -> Canopy

            // === ANEL EXTERNO 2000m: 4 PONTES/TRILHAS LARGAS (N/S/E/W ate +-980m) + CONECTOR NORTE ===
            TryBridge(TrailNorthConnectorAx, TrailNorthConnectorAz, TrailNorthConnectorBx, TrailNorthConnectorBz,
                TrailNorthConnectorHalfWidth, TrailNorthConnectorStartY, OuterRingBaseFloorY);
            TryBridge(TrailNorthAx, TrailNorthAz, TrailNorthBx, TrailNorthBz,
                OuterTrailHalfWidth, OuterRingBaseFloorY, OuterRingBaseFloorY);
            TryBridge(TrailSouthAx, TrailSouthAz, TrailSouthBx, TrailSouthBz,
                OuterTrailHalfWidth, TrailSouthStartY, OuterRingBaseFloorY);
            TryBridge(TrailEastAx, TrailEastAz, TrailEastBx, TrailEastBz,
                OuterTrailHalfWidth, TrailEastStartY, OuterRingBaseFloorY);
            TryBridge(TrailWestAx, TrailWestAz, TrailWestBx, TrailWestBz,
                OuterTrailHalfWidth, TrailWestStartY, OuterRingBaseFloorY);

            // Solo caminhavel do Anel Externo da Copa da Selva (R = 520..920m, fora de ilhas/lagoas/fosso da Arena)
            if (!found && rCenter >= OuterWalkableInnerRadius && rCenter <= OuterRingOuterRadius
                && Math.Abs(x) <= OuterRingOuterRadius && Math.Abs(z) <= OuterRingOuterRadius
                && !IsVenomLagoonOrGorge(x, z))
            {
                float adx = x - ArenaCenterX;
                float adz = z - ArenaCenterZ;
                float moatR = ArenaRadius + 38f;
                if (adx * adx + adz * adz > moatR * moatR)
                    TryPlate(SampleTerrainVisualY(x, z));
            }

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        /// <summary>Altura visual do relevo organico do delta, anel externo da selva (R=460..920m), crista natural (940..1000m) e declive aberto 2000m x 2000m.</summary>
        public static float SampleTerrainVisualY(float x, float z)
        {
            if (IsVenomLagoonOrGorge(x, z))
                return -5.8f;

            float fbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.009f, z * 0.009f, seed: 606, octaves: 4);
            float organicUndulation = (float)(Math.Sin(x * 0.025) * Math.Cos(z * 0.025) * 1.45 + Math.Sin((x - z) * 0.016) * 0.95);
            float innerY = -2.6f + (fbm - 0.5f) * 3.2f + organicUndulation;

            float r = (float)Math.Sqrt(x * x + z * z);
            if (r <= OuterRingInnerRadius)
                return innerY;

            // Solo ondulado do Anel Externo da Copa da Selva (R = 460..920m)
            float fbmOuter = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0065f + 3.2f, z * 0.0065f - 2.1f, seed: 619, octaves: 4);
            double angle = Math.Atan2(z, x);
            float terrace = (float)Math.Sin(r * 0.024 + Math.Sin(angle * 4.0) * 0.9) * 0.85f;
            float outerFloorY = 1.0f + (fbmOuter - 0.5f) * 2.8f + terrace;

            // Costura suave a partir da borda interna (+-480m)
            float stitchT = Smoothstep01(OuterRingInnerRadius, 550f, r);
            float y = Lerp(innerY, outerFloorY, stitchT);

            // Rebaixa suavemente o leito sob as 4 pontes/trilhas largas de raizes para evitar z-fighting
            float trailClear = SampleOuterTrailGradeMask(x, z, out float trailDeckY);
            if (trailClear > 0.001f)
            {
                float bedY = trailDeckY - 1.35f;
                if (y > bedY)
                    y = Lerp(y, bedY, trailClear);
            }

            // Crista natural de selva em R = 940..1000m (aberta nos mirantes N/S/E/W em +-980m)
            float maxAbs = Math.Max(Math.Abs(x), Math.Abs(z));
            float ridgeRise = Smoothstep01(OuterRingOuterRadius, 956f, r) * (1f - Smoothstep01(974f, 998f, maxAbs));
            float ridgeNotch = 1f - Smoothstep01(0.05f, 0.85f, trailClear);
            float ridgeFbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.015f - 4.7f, z * 0.015f + 6.3f, seed: 641, octaves: 3);
            y += (15.0f + ridgeFbm * 11.0f) * ridgeRise * ridgeNotch;

            // Queda aberta para o horizonte infinito alem de +-968..1004m (encaixa sob o skirt em R=992m, Y=-3m)
            float borderT = Smoothstep01(968f, 1004f, maxAbs);
            float extraOut = Math.Max(0f, maxAbs - 1004f) * 0.09f;
            y = Lerp(y, -7.2f, borderT) - extraOut;
            if (maxAbs >= 998f)
                y = Math.Min(y, -4.5f - Math.Max(0f, maxAbs - 998f) * 0.09f);

            return y;
        }

        private static float SampleOuterTrailGradeMask(float x, float z, out float deckY)
        {
            float bestMask = 0f;
            float bestDeckY = OuterRingBaseFloorY;

            void EvalTrail(float ax, float az, float bx, float bz, float halfW, float yA, float yB)
            {
                float abx = bx - ax;
                float abz = bz - az;
                float lenSq = abx * abx + abz * abz;
                if (lenSq < 1e-6f) return;
                float t = Clamp01(((x - ax) * abx + (z - az) * abz) / lenSq);
                float px = ax + abx * t;
                float pz = az + abz * t;
                float d = (float)Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                float w = 1f - Smoothstep01(halfW, halfW + 18f, d);
                if (w > bestMask)
                {
                    bestMask = w;
                    bestDeckY = Lerp(yA, yB, t);
                }
            }

            EvalTrail(TrailNorthConnectorAx, TrailNorthConnectorAz, TrailNorthConnectorBx, TrailNorthConnectorBz,
                TrailNorthConnectorHalfWidth, TrailNorthConnectorStartY, OuterRingBaseFloorY);
            EvalTrail(TrailNorthAx, TrailNorthAz, TrailNorthBx, TrailNorthBz,
                OuterTrailHalfWidth, OuterRingBaseFloorY, OuterRingBaseFloorY);
            EvalTrail(TrailSouthAx, TrailSouthAz, TrailSouthBx, TrailSouthBz,
                OuterTrailHalfWidth, TrailSouthStartY, OuterRingBaseFloorY);
            EvalTrail(TrailEastAx, TrailEastAz, TrailEastBx, TrailEastBz,
                OuterTrailHalfWidth, TrailEastStartY, OuterRingBaseFloorY);
            EvalTrail(TrailWestAx, TrailWestAz, TrailWestBx, TrailWestBz,
                OuterTrailHalfWidth, TrailWestStartY, OuterRingBaseFloorY);

            deckY = bestDeckY;
            return bestMask;
        }

        private static float Smoothstep01(float edge0, float edge1, float x)
        {
            float span = edge1 - edge0;
            if (Math.Abs(span) < 1e-6f)
                return x >= edge1 ? 1f : 0f;
            float t = Clamp01((x - edge0) / span);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Catalogo completo de slots 3D plug-and-play da 6a Fase (Selva Venenosa de Vyr - 2000m x 2000m).
        /// Todos os Fallbacks existem em Game/Assets/Resources/ e todos os interagiveis [F] tem footprint menor que 24m.
        /// </summary>
        public static List<SelvaVyrAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<SelvaVyrAssetSlotSpec>(116);

            void AddSlot(
                string id, SelvaVyrAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                SelvaVyrInteractKind interact = SelvaVyrInteractKind.None,
                string refId = "", float radius = 4.6f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new SelvaVyrAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{SelvaVyrIds.DropInModelsRoot}/{dropIn}",
                    FallbackResourcePath = fallback,
                    PosX = x,
                    PosY = y,
                    PosZ = z,
                    YawDegrees = yaw,
                    ExpectedSizeX = sx,
                    ExpectedSizeY = sy,
                    ExpectedSizeZ = sz,
                    SolidCollider = solid,
                    InteractKind = interact,
                    InteractRefId = refId,
                    InteractRadiusMeters = radius,
                    DisplayNamePt = namePt,
                    DisplayNameEn = nameEn
                });
            }

            // =========================================================================
            // 1. INTERAGIVEIS [F] OFICIAIS (18 slots - todos com visual 3D real < 24m)
            // =========================================================================
            // 5 Checkpoints Monolitos Cosmicos (Fast-Travel [M])
            AddSlot("CP_01_Spores", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_checkpoint_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -344f, -356f, 25f, 2.6f, 3.0f, 2.6f, solid: true,
                SelvaVyrInteractKind.Checkpoint, SelvaVyrIds.Checkpoint01Spores, 4.5f,
                "Ativar Checkpoint - Delta dos Esporos", "Activate Checkpoint - Spore Delta");

            AddSlot("CP_04_Mangrove", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_checkpoint_monolith", "Prefabs/World/PD_CheckpointMonolith",
                248f, -284f, -35f, 2.6f, 3.0f, 2.6f, solid: true,
                SelvaVyrInteractKind.Checkpoint, Checkpoint04Mangrove, 4.5f,
                "Ativar Checkpoint - Manguezal Acido", "Activate Checkpoint - Acid Mangrove");

            AddSlot("CP_02_Canopy", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_checkpoint_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -322f, 16f, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                SelvaVyrInteractKind.Checkpoint, SelvaVyrIds.Checkpoint02Canopy, 4.5f,
                "Ativar Checkpoint - Floresta de Cogumelos", "Activate Checkpoint - Mushroom Forest");

            AddSlot("CP_05_NectarSpring", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_checkpoint_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -252f, 286f, 130f, 2.6f, 3.0f, 2.6f, solid: true,
                SelvaVyrInteractKind.Checkpoint, Checkpoint05NectarSpring, 4.5f,
                "Ativar Checkpoint - Fonte Purificadora", "Activate Checkpoint - Purifying Spring");

            AddSlot("CP_03_NurseryDredge", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_checkpoint_monolith", "Prefabs/World/PD_CheckpointMonolith",
                36f, 258f, 15f, 2.6f, 3.0f, 2.6f, solid: true,
                SelvaVyrInteractKind.Checkpoint, SelvaVyrIds.Checkpoint03Nursery, 4.5f,
                "Ativar Checkpoint - Santuario da Draga", "Activate Checkpoint - Dredge Sanctuary");

            // Pad de Extracao para a Nave-Mae (Delta dos Esporos SO)
            AddSlot("Beacon_MothershipExtract", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_extraction_beacon", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                -320f, -396f, 0f, 3.4f, 4.6f, 3.4f, solid: true,
                SelvaVyrInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar a Nave-Mae Planetaria", "Return to Planetary Mothership");

            // Heroi Lendario: Nyra Astria (Delta dos Esporos SO)
            AddSlot("NPC_NyraAstria", SelvaVyrAssetCategory.Npc,
                "NPCs/npc_vyr_nyra_astria", "Models/Characters/Legendaries/Legendary_05_NyraAstria",
                -300f, -350f, -140f, 1.0f, 1.85f, 1.0f, solid: false,
                SelvaVyrInteractKind.NyraCompanion, SelvaVyrIds.NyraHeroKey, 4.8f,
                "Conversar com Nyra Astria (Hibrida Draconica)", "Speak with Nyra Astria (Draconic Hybrid)");

            // NPC Ancora do Dilema Moral (Bercario Draconico Leste): Cria Albina da Copa-Mae
            AddSlot("NPC_CriaAlbina", SelvaVyrAssetCategory.Npc,
                "NPCs/npc_vyr_cria_albina", "Models/Monsters/monster_crystal_wyvern",
                344f, 72f, -120f, 1.6f, 1.55f, 1.6f, solid: false,
                SelvaVyrInteractKind.CriaAlbinaDilemma, SelvaVyrIds.CriaAlbinaNpcId, 5.2f,
                "Proteger a Cria Albina da Copa-Mae - Dilema Moral", "Aid the Albino Hatchling - Moral Dilemma");

            // Puzzle "A Respiracao da Copa-Mae": 3 Flores-Mae (Alfa no Delta SO, Beta e Gama na Floresta Oeste)
            AddSlot("Puzzle_MotherFlower_Alpha", SelvaVyrAssetCategory.Interactive,
                "Flora/flora_vyr_mother_flower_alpha", "Models/Stage01Props/prop_flower_alien_01",
                -276f, -330f, 35f, 3.4f, 3.8f, 3.4f, solid: true,
                SelvaVyrInteractKind.MotherFlowerAlpha, "mother_flower_alpha", 4.8f,
                "Polinizar Flor-Mae Alfa (Ventos Biologicos)", "Pollinate Mother-Flower Alpha (Bio-Winds)");

            AddSlot("Puzzle_MotherFlower_Beta", SelvaVyrAssetCategory.Interactive,
                "Flora/flora_vyr_mother_flower_beta", "Models/Stage01Props/prop_flower_alien_02",
                -354f, -4f, 90f, 3.4f, 3.8f, 3.4f, solid: true,
                SelvaVyrInteractKind.MotherFlowerBeta, "mother_flower_beta", 4.8f,
                "Polinizar Flor-Mae Beta (Dutos Naturais da Copa)", "Pollinate Mother-Flower Beta (Canopy Ducts)");

            AddSlot("Puzzle_MotherFlower_Gamma", SelvaVyrAssetCategory.Interactive,
                "Flora/flora_vyr_mother_flower_gamma", "Models/Stage01Props/prop_flower_alien_01",
                -362f, 86f, 140f, 3.6f, 4.0f, 3.6f, solid: true,
                SelvaVyrInteractKind.MotherFlowerGamma, "mother_flower_gamma", 4.8f,
                "Polinizar Flor-Mae Gama (Selo de Nuvens Toxicas)", "Pollinate Mother-Flower Gamma (Toxic Cloud Seal)");

            // Fonte de Nectar Purificador (Habitat NO - restaura 100% HP/MP + antidoto)
            AddSlot("Fountain_PurifyingNectar", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_nectar_fountain", "Models/AureaNexo/Props/prop_district_crystal_fountain",
                -286f, 318f, 90f, 4.6f, 3.6f, 4.6f, solid: true,
                SelvaVyrInteractKind.NectarPurifyingFountain, "nectar_fountain_06b", 5.0f,
                "Fonte de Nectar Purificador (100% HP/MP & Antidoto)", "Purifying Nectar Fountain (100% HP/MP & Antidote)");

            // Barreira de Esporos / Comporta Alquimica (bloqueia Arena da Draga ate Respiracao ou Dilema)
            AddSlot("Gate_DredgeSporeBarrier", SelvaVyrAssetCategory.Interactive,
                "Architecture/arch_vyr_dredge_spore_gate", "Models/VaelMora/portao_de_luz_arco",
                BarrierGateX, BarrierGateZ, 0f, 14.0f, 10.2f, 4.0f, solid: true,
                SelvaVyrInteractKind.DredgeSporeBarrier, "gate_dredge_barrier", 8.0f,
                "Abrir Barreira de Esporos / Comporta Alquímica", "Open Spore Barrier / Alchemical Floodgate");

            // Altar do Fragmento 6/7 - Cristal da Vida
            AddSlot("Altar_LifeCrystal06", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_life_crystal_altar", "Models/Crystals/cristal_destino_06",
                ArenaCenterX, 412f, 0f, 2.4f, 4.3f, 2.4f, solid: false,
                SelvaVyrInteractKind.LifeCrystalAltar, SelvaVyrIds.DestinyCrystalItemId, 5.4f,
                "Recolher Fragmento 6/7 - Cristal da Vida", "Claim Fragment 6/7 - Crystal of Life");

            // 4 Baus de Tesouro (3 Normais + 1 Super Bau na Antecamara Norte)
            AddSlot("Chest_01_Spores", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_spore_chest", "Models/KharDun/treasure_chest_anu",
                -362f, -326f, 145f, 2.0f, 1.5f, 1.6f, solid: true,
                SelvaVyrInteractKind.TreasureChest, SelvaVyrIds.Chest01Spores, 4.0f,
                "Abrir Baú do Delta dos Esporos", "Open Spore Delta Chest");

            AddSlot("Chest_02_Canopy", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_spore_chest", "Models/KharDun/treasure_chest_anu",
                -394f, 48f, 145f, 2.0f, 1.5f, 1.6f, solid: true,
                SelvaVyrInteractKind.TreasureChest, SelvaVyrIds.Chest02Canopy, 4.0f,
                "Abrir Baú da Floresta de Cogumelos", "Open Mushroom Forest Chest");

            AddSlot("Chest_03_Nursery", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_spore_chest", "Models/KharDun/treasure_chest_anu",
                374f, 34f, 160f, 2.0f, 1.5f, 1.6f, solid: true,
                SelvaVyrInteractKind.TreasureChest, SelvaVyrIds.Chest03Nursery, 4.0f,
                "Abrir Baú do Berçário Dracônico", "Open Draconic Nursery Chest");

            AddSlot("SuperChest_04_Dredge", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_dredge_super_chest", "Models/KharDun/super_treasure_chest_anu",
                88f, 256f, -135f, 2.4f, 1.9f, 2.0f, solid: true,
                SelvaVyrInteractKind.SuperChest, SelvaVyrIds.SuperChest04Dredge, 4.2f,
                "Abrir Super Baú da Draga Alquímica", "Open Alchemical Dredge Super Chest");

            // =========================================================================
            // 2. COLOSSAL COPA-MAE, ARCOS DE RAIZ & ARQUITETURA ORGANICA
            // =========================================================================
            AddSlot("Landmark_ColossalMotherCanopy", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_mother_canopy_trunk", "Models/VaelMora/Bosses/boss_arvore_ancestral",
                ArenaCenterX, 452f, 180f, 72f, 128f, 72f, solid: false, yOverride: -3f);

            AddSlot("RootArch_CanopyCenter_N", SelvaVyrAssetCategory.Bridge,
                "Architecture/arch_vyr_root_arch", "Models/VaelMora/Map/vm_root_arch_bridge",
                0f, 94f, 0f, 24f, 16f, 10f, yOverride: CanopyElevationY - 0.5f);
            AddSlot("RootArch_CanopyCenter_S", SelvaVyrAssetCategory.Bridge,
                "Architecture/arch_vyr_root_arch", "Models/VaelMora/Map/vm_root_arch_bridge",
                0f, -94f, 180f, 24f, 16f, 10f, yOverride: CanopyElevationY - 0.5f);
            AddSlot("RootArch_CanopyCenter_E", SelvaVyrAssetCategory.Bridge,
                "Architecture/arch_vyr_root_arch", "Models/VaelMora/Map/vm_root_arch_bridge",
                94f, 0f, 90f, 24f, 16f, 10f, yOverride: CanopyElevationY - 0.5f);
            AddSlot("RootArch_CanopyCenter_W", SelvaVyrAssetCategory.Bridge,
                "Architecture/arch_vyr_root_arch", "Models/VaelMora/Map/vm_root_arch_bridge",
                -94f, 0f, -90f, 24f, 16f, 10f, yOverride: CanopyElevationY - 0.5f);

            // Arcos de Vitral Organico no Bercario Draconico (Leste)
            AddSlot("NurseryArch_StainedGlass_W", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_nursery_stained_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                288f, 80f, 90f, 13f, 12f, 3.8f);
            AddSlot("NurseryArch_StainedGlass_N", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_nursery_stained_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                340f, 136f, 180f, 13f, 12f, 3.8f);
            AddSlot("NurseryArch_StainedGlass_S", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_nursery_stained_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                340f, 24f, 0f, 13f, 12f, 3.8f);

            // Arcos do Santuario Norte
            AddSlot("SanctuaryArch_North_W", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_sanctuary_arch", "Models/VaelMora/Map/vm_temple_arch",
                30f, 326f, 25f, 14f, 13f, 4f);
            AddSlot("SanctuaryArch_North_E", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_sanctuary_arch", "Models/VaelMora/Map/vm_temple_arch",
                90f, 326f, -25f, 14f, 13f, 4f);

            // =========================================================================
            // 3. DRAGA INCENDIARIA DA ORDEM (Arena Norte)
            // =========================================================================
            AddSlot("DredgeCrane_Arena_West", SelvaVyrAssetCategory.DredgeMachinery,
                "Architecture/arch_vyr_alchemical_dredge_crane", "Models/Hangar/Props/hangar_gantry_crane",
                14f, 370f, 90f, 16f, 20f, 11f, solid: true);
            AddSlot("DredgeCrane_Arena_East", SelvaVyrAssetCategory.DredgeMachinery,
                "Architecture/arch_vyr_alchemical_dredge_crane", "Models/Hangar/Props/hangar_gantry_crane",
                106f, 370f, -90f, 16f, 20f, 11f, solid: true);
            AddSlot("ChemicalVat_Arena_NW", SelvaVyrAssetCategory.DredgeMachinery,
                "Props/prop_vyr_chemical_vat", "Models/Hangar/Props/hangar_ship_forge",
                28f, 398f, 45f, 9.0f, 8.2f, 9.0f, solid: true);
            AddSlot("ChemicalVat_Arena_NE", SelvaVyrAssetCategory.DredgeMachinery,
                "Props/prop_vyr_chemical_vat", "Models/Hangar/Props/hangar_ship_forge",
                92f, 398f, -45f, 9.0f, 8.2f, 9.0f, solid: true);
            AddSlot("AlchemicalPipeline_W", SelvaVyrAssetCategory.DredgeMachinery,
                "Architecture/arch_vyr_alchemical_pipeline", "Models/AureaNexo/Architecture/arch_duct_pipes_wall",
                18f, 276f, 90f, 15f, 8.5f, 3.6f, solid: true);
            AddSlot("AlchemicalPipeline_E", SelvaVyrAssetCategory.DredgeMachinery,
                "Architecture/arch_vyr_alchemical_pipeline", "Models/AureaNexo/Architecture/arch_duct_pipes_wall",
                102f, 276f, -90f, 15f, 8.5f, 3.6f, solid: true);

            // =========================================================================
            // 4. FLORA COLOSSAL BIOLUMINESCENTE (Arvores, Cogumelos Gigantes, Orquideas)
            // =========================================================================
            float[,] lushTreeCoords =
            {
                { -388f, -384f, 15f }, { -270f, -412f, -30f }, { -384f, -304f, 65f },
                { 222f, -342f, -55f }, { 346f, -264f, 110f },  { 312f, -366f, -125f },
                { -418f, -10f, 25f },  { -416f, 108f, -40f },  { -294f, -42f, 70f },
                { 404f, 28f, -15f },   { 408f, 134f, 145f },   { 284f, 152f, -85f },
                { -342f, 280f, -60f }, { -228f, 366f, 20f },   { -344f, 368f, 130f },
                { 20f, 232f, -110f }
            };
            for (int i = 0; i < lushTreeCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_CanopyTree_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    alt ? "Flora/flora_vyr_canopy_tree_02" : "Flora/flora_vyr_canopy_tree_01",
                    alt ? "Models/Stage01Props/prop_tree_lush_02" : "Models/Stage01Props/prop_tree_lush_01",
                    lushTreeCoords[i, 0], lushTreeCoords[i, 1], lushTreeCoords[i, 2],
                    12f, 18f + (i % 3) * 3.5f, 12f, solid: true);
            }

            // Arvores de Vitral Bioluminescente no Bercario Draconico, Fonte NO e Copa-Mae (+18m)
            float[,] glassTreeCoords =
            {
                { 314f, 18f, 20f },   { 378f, 62f, -40f },  { 364f, 150f, 75f },
                { -318f, 268f, 135f }, { -248f, 344f, -30f },
                { -28f, -28f, 50f },  { 28f, 28f, -95f },   { -28f, 28f, 140f }
            };
            for (int i = 0; i < glassTreeCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_GlassCanopy_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    alt ? "Flora/flora_vyr_glass_canopy_b" : "Flora/flora_vyr_glass_canopy_a",
                    alt ? "Models/VaelMora/arvore_vidro_b" : "Models/VaelMora/arvore_vidro_a",
                    glassTreeCoords[i, 0], glassTreeCoords[i, 1], glassTreeCoords[i, 2],
                    9.5f, 15f + (i % 2) * 3.5f, 9.5f, solid: true);
            }

            // Cogumelos Bioluminescentes Gigantes
            float[,] mushroomCoords =
            {
                { -368f, -368f, 20f }, { -276f, -384f, -35f }, { 244f, -326f, 85f }, { 334f, -234f, -65f },
                { -414f, 38f, 40f },   { -322f, 108f, -50f },  { -388f, -34f, 15f }, { -312f, 62f, -70f },
                { 294f, 42f, 60f },    { 382f, 114f, -25f },   { -298f, 346f, 110f }, { -232f, 314f, -115f }
            };
            for (int i = 0; i < mushroomCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_BioMushroom_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    alt ? "Flora/flora_vyr_giant_mushroom_02" : "Flora/flora_vyr_giant_mushroom_01",
                    alt ? "Models/Stage01Props/prop_mushroom_bio_02" : "Models/Stage01Props/prop_mushroom_bio_01",
                    mushroomCoords[i, 0], mushroomCoords[i, 1], mushroomCoords[i, 2],
                    5.0f, 6.2f + (i % 3) * 1.4f, 5.0f, solid: true);
            }

            // Orquideas Alienigenas & Cristais
            float[,] flowerCoords =
            {
                { -336f, -380f, 15f }, { -290f, -366f, -45f }, { 268f, -296f, 75f }, { 310f, -264f, -80f },
                { -356f, 26f, 30f },   { -342f, 72f, -60f },   { 322f, 92f, 120f },  { -268f, 298f, -135f }
            };
            for (int i = 0; i < flowerCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_VenomOrchid_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    alt ? "Flora/flora_vyr_venom_orchid_02" : "Flora/flora_vyr_venom_orchid_01",
                    alt ? "Models/Stage01Props/prop_flower_alien_02" : "Models/Stage01Props/prop_flower_alien_01",
                    flowerCoords[i, 0], flowerCoords[i, 1], flowerCoords[i, 2],
                    3.2f, 3.0f, 3.2f, solid: false);
            }

            float[,] crystalNodeCoords =
            {
                { 28f, -28f, 25f }, { 96f, 0f, -25f }, { -96f, 0f, 60f },
                { 34f, 370f, 45f }, { 86f, 370f, -45f }
            };
            for (int i = 0; i < crystalNodeCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_CrystalRootNode_{i + 1:00}", SelvaVyrAssetCategory.Prop,
                    "Props/prop_vyr_crystal_root_node", "Models/VaelMora/cristal_ciano_nodulo",
                    crystalNodeCoords[i, 0], crystalNodeCoords[i, 1], crystalNodeCoords[i, 2],
                    3.6f, 4.8f, 3.6f, solid: true);
            }

            // 8 Penhascos de Ravina Selvagem emoldurando o nucleo interno do delta (preservados em +-480m)
            float[,] cliffCoords =
            {
                { -445f, -430f, 12f }, { 420f, -380f, -28f }, { -468f, 40f, 88f },
                { 468f, 90f, -86f },   { -415f, 395f, 42f },  { 210f, 420f, -42f },
                { 10f, -460f, 15f },   { -140f, 465f, -55f }
            };
            for (int i = 0; i < cliffCoords.GetLength(0); i++)
            {
                AddSlot($"Rock_JungleRavineCliff_{i + 1:00}", SelvaVyrAssetCategory.Prop,
                    "Props/prop_vyr_ravine_cliff", "Models/KharDun/prop_basalt_columns",
                    cliffCoords[i, 0], cliffCoords[i, 1], cliffCoords[i, 2],
                    28f, 38f + (i % 3) * 8f, 28f, solid: false, yOverride: -4.5f);
            }

            // 5. Understory de esporos (Delta, Cogumelos e Fonte), ninho da Cria Albina e storytelling queimado da Draga
            float[,] sporeBedCoords =
            {
                { -358f, -378f, 18f }, { -286f, -396f, 132f }, { -366f, -342f, 245f },
                { -382f, -16f, 40f },  { -328f, -28f, 195f },  { -388f, 92f, 285f }, { -326f, 86f, 75f },
                { -296f, 266f, 15f },  { -256f, 356f, 118f },  { -326f, 326f, 224f }
            };
            for (int i = 0; i < sporeBedCoords.GetLength(0); i++)
            {
                AddSlot($"Flora_SporeBed_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    "Flora/flora_vyr_spore_bed", "Models/EnvironmentKit/Phase6/vy_mushroom_shelf_cluster",
                    sporeBedCoords[i, 0], sporeBedCoords[i, 1], sporeBedCoords[i, 2],
                    3.8f, 1.55f + (i % 3) * 0.25f, 3.8f, solid: false);
            }

            float[] nurseryPlanterAngles = { 18f, 72f, 128f, 228f, 288f, 336f };
            for (int i = 0; i < nurseryPlanterAngles.Length; i++)
            {
                double rad = nurseryPlanterAngles[i] * Math.PI / 180.0;
                float px = 344f + (float)Math.Cos(rad) * 11.5f;
                float pz = 72f + (float)Math.Sin(rad) * 11.5f;
                float faceCriaYaw = (float)(Math.Atan2(344f - px, 72f - pz) * 180.0 / Math.PI);
                AddSlot($"Prop_NurseryNestPlanter_{i + 1:00}", SelvaVyrAssetCategory.Prop,
                    "Props/prop_vyr_nursery_nest_planter", "Models/AureaNexo/Props/prop_crystal_flora_planter",
                    px, pz, faceCriaYaw,
                    2.8f, 1.85f, 2.8f, solid: false);
            }

            // Storytelling queimado vs selva na Antecamara e perimetro da Arena da Draga Incendiaria
            float[,] scorchedTreeCoords =
            {
                { 22f, 246f, 25f },   { 98f, 246f, -32f },
                { 28f, 282f, 140f },  { 92f, 282f, -145f },
                { -32f, 344f, 68f },  { 152f, 344f, -68f },
                { -28f, 416f, 118f }, { 148f, 416f, -118f }
            };
            for (int i = 0; i < scorchedTreeCoords.GetLength(0); i++)
            {
                AddSlot($"Flora_ScorchedRootTree_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    "Flora/flora_vyr_scorched_root_tree", "Models/Stage01Props/prop_tree_ancient_dead",
                    scorchedTreeCoords[i, 0], scorchedTreeCoords[i, 1], scorchedTreeCoords[i, 2],
                    9.0f, 13.5f + (i % 3) * 2.2f, 9.0f, solid: false);
            }

            float[,] canisterCoords =
            {
                { 26f, 268f, 15f },  { 94f, 268f, -15f },
                { 36f, 294f, 45f },  { 84f, 294f, -45f },
                { 22f, 358f, 90f },  { 98f, 358f, -90f },
                { 22f, 386f, 125f }, { 98f, 386f, -125f }
            };
            for (int i = 0; i < canisterCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_IncendiaryCanister_{i + 1:00}", SelvaVyrAssetCategory.DredgeMachinery,
                    "Props/prop_vyr_incendiary_canister", "Models/Hangar/Props/hangar_cargo_crate",
                    canisterCoords[i, 0], canisterCoords[i, 1], canisterCoords[i, 2],
                    1.6f, 2.35f + (i % 2) * 0.25f, 1.6f, solid: false);
            }

            return list;
        }

        /// <summary>
        /// 28 Spawns oficiais escalando pelos 7 habitats (Lv. 64 SO -> Lv. 75 Soberana -> Lv. 78 Alquimista Corrompido).
        /// </summary>
        public static List<SelvaVyrEnemySpawnSpec> GetEnemySpawns()
        {
            return new List<SelvaVyrEnemySpawnSpec>(28)
            {
                // --- 06a DELTA DOS ESPOROS SO (Lv. 64-66) ---
                Mob("vyr_mob_01", SelvaVyrIds.CarnivoreBloomSpeciesId, "Planta Carnivora de Vyr", "Vyr Carnivore Bloom", SelvaVyrZoneId.Zone06a_PantanoDeEsporos, -274f, -366f, 7f, 2.15f),
                Mob("vyr_mob_02", SelvaVyrIds.CarnivoreBloomSpeciesId, "Planta Carnivora do Cais", "Pier Carnivore Bloom", SelvaVyrZoneId.Zone06a_PantanoDeEsporos, -242f, -338f, 7f, 2.20f),
                Mob("vyr_mob_03", SelvaVyrIds.VenomStalkerSpeciesId, "Predador de Esporos Acidos", "Acid Spore Stalker", SelvaVyrZoneId.Zone06a_PantanoDeEsporos, -150f, -334f, 8f, 1.85f),
                Mob("vyr_mob_04", SelvaVyrIds.CarnivoreBloomSpeciesId, "Planta Carnivora da Ponte", "Bridge Carnivore Bloom", SelvaVyrZoneId.Zone06a_PantanoDeEsporos, -336f, -238f, 8f, 2.25f),

                // --- 06a MANGUEZAL ACIDO SE (Lv. 70-72) ---
                Mob("vyr_mob_05", SelvaVyrIds.VenomStalkerSpeciesId, "Predador do Manguezal", "Mangrove Venom Stalker", SelvaVyrZoneId.Zone06a_PantanoDeEsporos, 198f, -296f, 8f, 1.95f),
                Mob("vyr_mob_06", SelvaVyrIds.CarnivoreBloomSpeciesId, "Orquidea do Manguezal Acido", "Acid-Mangrove Bloom", SelvaVyrZoneId.Zone06a_PantanoDeEsporos, 286f, -280f, 8f, 2.25f),
                Mob("vyr_mob_07", SelvaVyrIds.VenomStalkerSpeciesId, "Emboscador das Aguas-Vivas", "Jellyfish-Mist Stalker", SelvaVyrZoneId.Zone06a_PantanoDeEsporos, 326f, -240f, 8f, 2.00f),
                Mob("vyr_mob_08", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe Jovem do Manguezal", "Young Mangrove Wyvern", SelvaVyrZoneId.Zone06a_PantanoDeEsporos, 294f, -214f, 8f, 2.40f),

                // --- 06b FLORESTA DE COGUMELOS OESTE (Lv. 68-70) ---
                Mob("vyr_mob_09", SelvaVyrIds.VenomStalkerSpeciesId, "Predador das Raizes Vivas", "Living-Root Stalker", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, -346f, -40f, 8f, 1.95f),
                Mob("vyr_mob_10", SelvaVyrIds.CarnivoreBloomSpeciesId, "Cogumelo Predador Gigante", "Giant Predator Bloom", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, -310f, 38f, 8f, 2.30f),
                Mob("vyr_mob_11", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe-Cristal de Vyr", "Vyr Crystal Wyvern", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, -372f, 44f, 8f, 2.45f),
                Mob("vyr_mob_12", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe-Cristal da Floresta", "Forest Crystal Wyvern", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, -338f, 118f, 8f, 2.55f),

                // --- 06b PASSARELAS ALTAS DA COPA-MAE CENTRO (Y = +18m · Lv. 69-71) ---
                Mob("vyr_mob_13", SelvaVyrIds.VenomStalkerSpeciesId, "Sentinela da Copa Alta", "High-Canopy Sentinel", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, 0f, -96f, 8f, 2.00f),
                Mob("vyr_mob_14", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe Planadora da Copa", "Gliding Canopy Wyvern", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, 94f, -28f, 8f, 2.50f),
                Mob("vyr_mob_15", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe do Coracao da Arvore", "Tree-Heart Wyvern", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, -94f, -28f, 8f, 2.55f),
                Mob("vyr_mob_16", SelvaVyrIds.VenomStalkerSpeciesId, "Guardiao Elevado da Copa", "Elevated Canopy Guardian", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, 0f, 96f, 8f, 2.05f),

                // --- 06b FONTE ANCESTRAL NO (Lv. 72-73) ---
                Mob("vyr_mob_17", SelvaVyrIds.VenomStalkerSpeciesId, "Rastreador da Seiva", "Sap-Spring Stalker", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, -310f, 272f, 8f, 2.05f),
                Mob("vyr_mob_18", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe da Fonte Ancestral", "Ancestral Spring Wyvern", SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, -220f, 304f, 8f, 2.55f),

                // --- 06c BERCARIO DRACONICO LESTE (Lv. 73-75 + Mini-Boss Soberana Lv. 75) ---
                Mob("vyr_mob_19", SelvaVyrIds.VenomStalkerSpeciesId, "Rastreador do Bercario", "Nursery Venom Stalker", SelvaVyrZoneId.Zone06c_BercarioDraconico, 326f, -12f, 7f, 2.00f),
                Mob("vyr_mob_20", SelvaVyrIds.CarnivoreBloomSpeciesId, "Orquidea Predadora de Vitral", "Stained-Glass Bloom", SelvaVyrZoneId.Zone06c_BercarioDraconico, 306f, 64f, 7f, 2.35f),
                Mob("vyr_mob_21", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe-Cristal Guardia", "Guardian Crystal Wyvern", SelvaVyrZoneId.Zone06c_BercarioDraconico, 376f, 80f, 7f, 2.60f),
                Mob("vyr_mob_22", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe de Vitral Norte", "North Stained-Glass Wyvern", SelvaVyrZoneId.Zone06c_BercarioDraconico, 302f, 128f, 7f, 2.60f),
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_miniboss_bio_sovereign", SpeciesId = SelvaVyrIds.BioSovereignMiniBossId,
                    DisplayNamePt = "Soberana Bioluminescente de Vyr", DisplayNameEn = "Bioluminescent Sovereign of Vyr",
                    Zone = SelvaVyrZoneId.Zone06c_BercarioDraconico, Level = 75,
                    IsMiniBoss = true,
                    PosX = 358f, PosZ = 122f, PatrolRadius = 6f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Bosses/boss_vyr_bio_sovereign",
                    FallbackModelPath = "Models/Monsters/monster_shroom_warden", VisualHeightMeters = 3.70f
                },

                // --- 06d SANTUARIO DA DRAGA ALQUIMICA NORTE (Lv. 73-78 + Boss Final Lv. 78) ---
                Mob("vyr_mob_23", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe-Cristal Corrompida", "Corrupted Crystal Wyvern", SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, 42f, 272f, 7f, 2.60f),
                Mob("vyr_mob_24", SelvaVyrIds.VenomStalkerSpeciesId, "Predador Alquimico Elite", "Elite Alchemical Stalker", SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, 80f, 272f, 7f, 2.10f),
                Mob("vyr_mob_25", SelvaVyrIds.CrystalWyvernSpeciesId, "Serpe da Draga Incendiaria", "Incendiary Dredge Wyvern", SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, 36f, 344f, 7f, 2.65f),
                Mob("vyr_mob_26", SelvaVyrIds.VenomStalkerSpeciesId, "Executor de Esporos da Ordem", "Order Spore Enforcer", SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, 84f, 344f, 7f, 2.15f),
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_boss_corrupted_alchemist", SpeciesId = SelvaVyrIds.CorruptedAlchemistBossId,
                    DisplayNamePt = "Alquimista Corrompido da Ordem", DisplayNameEn = "Corrupted Order Alchemist",
                    Zone = SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, Level = 78,
                    IsFinalBoss = true,
                    PosX = ArenaCenterX, PosZ = ArenaCenterZ, PatrolRadius = 5f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Bosses/boss_vyr_corrupted_alchemist",
                    FallbackModelPath = "Models/Monsters/monster_shadow_inquisitor", VisualHeightMeters = 3.60f
                }
            };
        }

        private static SelvaVyrEnemySpawnSpec Mob(
            string id, string species, string pt, string en,
            SelvaVyrZoneId zone, float x, float z, float patrol, float height)
        {
            string drop;
            string fb;
            if (species == SelvaVyrIds.CrystalWyvernSpeciesId)
            {
                drop = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_crystal_wyvern";
                fb = "Models/Monsters/monster_crystal_wyvern";
            }
            else if (species == SelvaVyrIds.VenomStalkerSpeciesId)
            {
                drop = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_venom_stalker";
                fb = "Models/Monsters/monster_venom_stalker";
            }
            else
            {
                drop = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_carnivore_bloom";
                fb = "Models/Monsters/monster_carnivore_plant";
            }

            return new SelvaVyrEnemySpawnSpec
            {
                SpawnId = id,
                SpeciesId = species,
                DisplayNamePt = pt,
                DisplayNameEn = en,
                Zone = zone,
                Level = MapDepthLevelRules.ComputeLinearDepthLevel(x, z, DefaultSpawnX, DefaultSpawnZ, 45f, 825f, 64, 74),
                PosX = x,
                PosZ = z,
                PatrolRadius = patrol,
                DropInModelPath = drop,
                FallbackModelPath = fb,
                VisualHeightMeters = height
            };
        }

        private static bool InCircle(float x, float z, float cx, float cz, float r)
        {
            float dx = x - cx;
            float dz = z - cz;
            return dx * dx + dz * dz <= r * r;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
