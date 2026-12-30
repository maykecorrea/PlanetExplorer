using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.World
{
    public enum AureaNexoDistrict
    {
        AtrioDoSoberano = 0,
        CidadelaDoConclave = 1,
        DocasImperiaisBolsa = 2,
        LiceuAstralArquivo = 3,
        CamaraDosContratos = 4,
        AnelPerimetral = 5,
        BancoCofreQuantico = 6,
        BoticaReliquiasCosmicas = 7,
        TavernaTermasImperiais = 8,
        ForjaEstaleiroAether = 9
    }

    public enum AureaNexoAssetCategory
    {
        MacroOrbital = 0,
        Building = 1,
        Ship = 2,
        Tech = 3,
        Npc = 4,
        Prop = 5,
        Vehicle = 6,
        Fauna = 7,
        Architecture = 8
    }

    public enum AureaNexoStationKind
    {
        None = 0,
        AstrolabeFastTravel = 1,
        PrismaticExchangeMarket = 2,
        ImperialDocksLaunchSpace = 3,
        ShipyardEquipment = 4,
        ContractsBoard = 5,
        AstralLyceumCodex = 6,
        CosmicObservatoryView = 7,
        ConclaveDiplomacy = 8,
        NpcDialogue = 9,
        ReturnMotherShip = 10,
        GrandEmporiumShop = 11,
        QuantumBankExchange = 12,
        CosmicApothecary = 13,
        ImperialForgeWorkshop = 14,
        ImperialTavernKitchen = 15,
        ClanCitadelHall = 16,
        CheckpointSaveVault = 17
    }

    public enum AureaNexoAmbientMotionKind
    {
        None = 0,
        Spin = 1,
        HoverOrbitVehicle = 2,
        GlideSkyManta = 3,
        SwimCanalKoi = 4,
        CirclePrismOwl = 5,
        EntrancePortalBeacon = 6
    }

    /// <summary>
    /// Especificação completa de um Slot 3D em Áurea-Nexo (Cidade Estelar Circular de 9 Distritos).
    /// Carrega automaticamente o <c>.fbx</c> real em <c>Game/Assets/Resources/Models/AureaNexo/{SubFolder}/{AssetFileName}</c>
    /// com materiais PBR URP vinculados pelo manifesto <c>aurea_nexo_assets_materials.json</c>.
    /// </summary>
    [Serializable]
    public sealed class AureaNexoAssetSlotSpec
    {
        public string SlotId = "";
        public string AssetFileName = "";
        public string SubFolder = "Props";
        public AureaNexoAssetCategory Category = AureaNexoAssetCategory.Prop;
        public AureaNexoDistrict District = AureaNexoDistrict.AtrioDoSoberano;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float YawDegrees;
        public float Scale = 1f;
        public float ExpectedSizeX = 2f;
        public float ExpectedSizeY = 2f;
        public float ExpectedSizeZ = 2f;
        public bool SolidCollider = true;
        public bool AutoFitToExpectedBounds = false;
        public float AmbientSpinDegPerSec = 0f;
        public AureaNexoAmbientMotionKind MotionKind = AureaNexoAmbientMotionKind.None;
        public float MotionOrbitRadius = 0f;
        public float MotionSpeed = 0f;
        public float MotionPhaseOffset = 0f;
        public AureaNexoStationKind StationKind = AureaNexoStationKind.None;
        public float InteractRadiusMeters = 4.2f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public string RoleNotePt = "";
        public string NpcDialoguePt = "";
        public string NpcDialogueEn = "";

        public string ResourcePath => $"Models/AureaNexo/{SubFolder}/{AssetFileName}";
        public string FlatFallbackResourcePath => $"Models/AureaNexo/{AssetFileName}";
        public bool IsInteractable => StationKind != AureaNexoStationKind.None;
    }

    /// <summary>
    /// Círculo de colisão horizontal determinístico para mobiliário/props sólidos nas vias caminháveis
    /// de Áurea-Nexo (compartilhado entre herói, pet e multidão ambiente em C# puro).
    /// </summary>
    public readonly struct WalkableObstacleCircle
    {
        public readonly float X;
        public readonly float Z;
        public readonly float Y;
        public readonly float Radius;
        public readonly string SlotId;

        public WalkableObstacleCircle(float x, float z, float y, float radius, string slotId)
        {
            X = x;
            Z = z;
            Y = y;
            Radius = radius;
            SlotId = slotId ?? string.Empty;
        }
    }

    /// <summary>
    /// Planta oficial, geometria caminhável analítica, coordenadas dos 9 distritos e catálogo completo
    /// dos assets 3D reais da Capital Orbital Circular Estelar <b>Áurea-Nexo</b>.
    /// 100% C# puro (zero <c>UnityEngine</c>), sincronizado milimetricamente com
    /// <c>BlenderSource/Scripts/build_aurea_nexo_world.py</c>.
    /// </summary>
    public static class AureaNexoWorldData
    {
        public const string SceneName = "Scene_AureaNexo";
        public const string ScenePath = "Assets/Scenes/Scene_AureaNexo.unity";
        public const string HubBodyId = "hub_aurea_nexo";
        public const string MapLoadingId = "aurea_nexo_orbital";

        public const string ConfederatedPlanetNamePt = "Planeta Confederado Galáctico";
        public const string ConfederatedPlanetNameEn = "Galactic Confederated Planet";
        public const string ConfederatedPlanetSubtitlePt = "Áurea-Nexo · Cidade Principal";
        public const string ConfederatedPlanetSubtitleEn = "Aurea-Nexo · Capital City";
        public const string ConfederatedPlanetTexturePrefix = "Textures/Planets/planet_confederado_galactico";
        /// <summary>Raio base pré-escala do Planeta Confederado Galáctico (×84 = 873,6 m — Super-Terra Ecumenópole maior que planetas padrão).</summary>
        public const float ConfederatedPlanetBaseRadius = 10.4f;

        public const string OrbitalMacroModelPath = "Models/AureaNexo/aurea_nexo_orbital_macro";
        public const string OrbitalMacroManifestPath = "Textures/AureaNexo/aurea_nexo_orbital_macro_materials";
        public const string CityBaseModelPath = "Models/AureaNexo/aurea_nexo_city_base";
        public const string CityBaseManifestPath = "Textures/AureaNexo/aurea_nexo_city_base_materials";
        public const string AssetsMaterialManifestPath = "Textures/AureaNexo/aurea_nexo_assets_materials";
        public const string LoadingBannerPath = "Textures/UI/Loading/loading_aurea_nexo";
        public const string TextureRoot = "Textures/AureaNexo/";

        // Dimensões canônicas da Capital Circular Estelar (sincronizadas 1:1 com aurea_nexo_city_base.fbx)
        public const float CentralPlazaRadius = 38.0f;
        public const float FountainObstacleRadius = 8.9f;
        public const float InnerRingMinRadius = 55.0f;
        public const float InnerRingMaxRadius = 64.0f;
        public const float OuterRingMinRadius = 163.8f;
        public const float OuterRingMaxRadius = 180.2f;
        public const float BridgeHalfWidth = 7.6f;
        public const float DiagonalBridgeHalfWidth = 6.8f;
        public const float StarFacetHalfWidth = 5.3f;
        public const float BridgeRampStart = 66.0f;
        public const float BridgeRampEnd = 88.0f;

        public const float NorthDistrictCenterZ = 118.0f;
        public const float NorthDistrictRadius = 38.5f;
        public const float NorthDistrictFloorY = 4.5f;

        public const float EastDistrictCenterX = 122.0f;
        public const float EastDistrictHalfX = 35.5f;
        public const float EastDistrictHalfZ = 36.5f;
        public const float EastDistrictFloorY = 1.5f;

        public const float WestDistrictCenterX = -118.0f;
        public const float WestDistrictRadius = 37.5f;
        public const float WestDistrictFloorY = 2.5f;

        public const float SouthDistrictCenterZ = -118.0f;
        public const float SouthDistrictRadius = 35.5f;
        public const float SouthDistrictFloorY = 2.5f;

        public const float DiagonalDistrictCenterDist = 118.0f;
        public const float DiagonalDistrictRadius = 28.8f;
        public const float DiagonalDistrictFloorY = 2.0f;

        // Spawn padrão no Átrio do Soberano olhando Norte para a Fonte Cristalina e a Cidadela do Conclave
        public const float DefaultSpawnX = 0.0f;
        public const float DefaultSpawnY = 0.0f;
        public const float DefaultSpawnZ = -24.0f;

        private const float Deg2Rad = (float)(Math.PI / 180.0);

        public static string GetDistrictDisplayName(AureaNexoDistrict d, bool english = false)
        {
            switch (d)
            {
                case AureaNexoDistrict.AtrioDoSoberano:
                    return english ? "Sovereign Atrium · Star Plaza" : "Átrio do Soberano · Praça da Estrela";
                case AureaNexoDistrict.CidadelaDoConclave:
                    return english ? "Citadel of the Conclave · North Star" : "Cidadela do Conclave · Ponta Norte";
                case AureaNexoDistrict.DocasImperiaisBolsa:
                    return english ? "Imperial Docks & Grand Emporium · East Star" : "Docas Imperiais & Grande Empório · Ponta Leste";
                case AureaNexoDistrict.LiceuAstralArquivo:
                    return english ? "Astral Lyceum & Observatory · West Star" : "Liceu Astral & Observatório · Ponta Oeste";
                case AureaNexoDistrict.CamaraDosContratos:
                    return english ? "Chamber of Contracts · South Star" : "Câmara dos Contratos · Ponta Sul";
                case AureaNexoDistrict.BancoCofreQuantico:
                    return english ? "Quantum Exchange Bank · Northeast Star" : "Banco & Cofre Quântico · Ponta Nordeste";
                case AureaNexoDistrict.BoticaReliquiasCosmicas:
                    return english ? "Cosmic Relics Apothecary · Northwest Star" : "Botica de Relíquias Cósmicas · Ponta Noroeste";
                case AureaNexoDistrict.TavernaTermasImperiais:
                    return english ? "Imperial Tavern & Cosmic Galley · Southwest Star" : "Taverna & Galé Imperial · Ponta Sudoeste";
                case AureaNexoDistrict.ForjaEstaleiroAether:
                    return english ? "Hydro-Aether Forge & Shipyard · Southeast Star" : "Forja Hidrelétrica Aether · Ponta Sudeste";
                default:
                    return english ? "Grand Circular Star Promenade" : "Grande Avenida Circular Estelar";
            }
        }

        public static string GetDistrictDisplayName(AureaNexoDistrict d, GameLanguage language)
        {
            return AureaNexoLocalizationCatalog.GetDistrictName(d, language);
        }

        public static void GetDistrictFastTravelPoint(AureaNexoDistrict d, out float x, out float y, out float z, out float yawDeg)
        {
            switch (d)
            {
                case AureaNexoDistrict.CidadelaDoConclave:
                    x = 0f; y = NorthDistrictFloorY; z = 96f; yawDeg = 0f; return;
                case AureaNexoDistrict.DocasImperiaisBolsa:
                    x = 122f; y = EastDistrictFloorY; z = -6f; yawDeg = 90f; return;
                case AureaNexoDistrict.LiceuAstralArquivo:
                    x = -102f; y = WestDistrictFloorY; z = 0f; yawDeg = -90f; return;
                case AureaNexoDistrict.CamaraDosContratos:
                    x = 0f; y = SouthDistrictFloorY; z = -96f; yawDeg = 180f; return;
                case AureaNexoDistrict.BancoCofreQuantico:
                    x = 76f; y = DiagonalDistrictFloorY; z = 76f; yawDeg = 45f; return;
                case AureaNexoDistrict.BoticaReliquiasCosmicas:
                    x = -76f; y = DiagonalDistrictFloorY; z = 76f; yawDeg = -45f; return;
                case AureaNexoDistrict.TavernaTermasImperiais:
                    x = -76f; y = DiagonalDistrictFloorY; z = -76f; yawDeg = -135f; return;
                case AureaNexoDistrict.ForjaEstaleiroAether:
                    x = 76f; y = DiagonalDistrictFloorY; z = -76f; yawDeg = 135f; return;
                default:
                    x = DefaultSpawnX; y = DefaultSpawnY; z = DefaultSpawnZ; yawDeg = 0f; return;
            }
        }

        /// <summary>Identifica em qual dos 9 distritos estelares de Áurea-Nexo o jogador está.</summary>
        public static AureaNexoDistrict ClassifyDistrict(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            if (r <= CentralPlazaRadius + 4f) return AureaNexoDistrict.AtrioDoSoberano;
            if (z >= 74f && Math.Abs(x) <= 44f) return AureaNexoDistrict.CidadelaDoConclave;
            if (x >= 74f && Math.Abs(z) <= 44f) return AureaNexoDistrict.DocasImperiaisBolsa;
            if (x <= -74f && Math.Abs(z) <= 44f) return AureaNexoDistrict.LiceuAstralArquivo;
            if (z <= -74f && Math.Abs(x) <= 44f) return AureaNexoDistrict.CamaraDosContratos;

            float diag = DiagonalDistrictCenterDist * 0.70710678f; // ~83.44m
            if (Dist2(x, z,  diag,  diag) <= 36f) return AureaNexoDistrict.BancoCofreQuantico;
            if (Dist2(x, z, -diag,  diag) <= 36f) return AureaNexoDistrict.BoticaReliquiasCosmicas;
            if (Dist2(x, z, -diag, -diag) <= 36f) return AureaNexoDistrict.TavernaTermasImperiais;
            if (Dist2(x, z,  diag, -diag) <= 36f) return AureaNexoDistrict.ForjaEstaleiroAether;

            return AureaNexoDistrict.AnelPerimetral;
        }

        /// <summary>
        /// Amostra a altura caminhável analítica exata da malha base <c>aurea_nexo_city_base.fbx</c>:
        /// Praça Central, Anel Interno, todas as 8 Avenidas Radiais da Estrela, as 16 Avenidas-Aresta do Octagrama,
        /// todos os 8 Distritos da Estrela, os 8 Jardins/Quarteirões Residenciais e a Grande Avenida Circular 360°!
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            float r = (float)Math.Sqrt(x * x + z * z);

            // 1. Praça Central — Átrio do Soberano (exclui bacia central da Fonte de Cristal)
            if (r <= CentralPlazaRadius)
            {
                walkable = r >= FountainObstacleRadius;
                return 0f;
            }

            // 2. Anel Circular Interno sobre os canais de energia (Y = 0.0m)
            if (r >= InnerRingMinRadius && r <= InnerRingMaxRadius)
            {
                walkable = true;
                return 0f;
            }

            // 3. 4 Pontes & Rampas Cardeais (N / E / W / S — preservam alturas canônicas exatas!)
            if (z > 36f && z <= 90f && Math.Abs(x) <= BridgeHalfWidth)
            {
                walkable = true;
                if (z <= BridgeRampStart) return 0f;
                return Clamp01((z - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart)) * NorthDistrictFloorY;
            }
            if (x > 36f && x <= 90f && Math.Abs(z) <= BridgeHalfWidth)
            {
                walkable = true;
                if (x <= BridgeRampStart) return 0f;
                return Clamp01((x - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart)) * EastDistrictFloorY;
            }
            if (x < -36f && x >= -90f && Math.Abs(z) <= BridgeHalfWidth)
            {
                walkable = true;
                float ax = -x;
                if (ax <= BridgeRampStart) return 0f;
                return Clamp01((ax - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart)) * WestDistrictFloorY;
            }
            if (z < -36f && z >= -90f && Math.Abs(x) <= BridgeHalfWidth)
            {
                walkable = true;
                float az = -z;
                if (az <= BridgeRampStart) return 0f;
                return Clamp01((az - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart)) * SouthDistrictFloorY;
            }

            // 4. 4 Distritos Cardeais (Norte, Leste + 3 Píeres, Oeste + Observatório, Sul)
            float dn = Dist2(x, z, 0f, NorthDistrictCenterZ);
            if (dn <= NorthDistrictRadius)
            {
                walkable = true;
                float dnPlinth = Dist2(x, z, 0f, 132f);
                // Rampa radial de 3.0m ao redor do plinto da Cidadela (4.50 <-> 6.00)
                float plinthY = NorthDistrictFloorY + Clamp01((23.5f - dnPlinth) / 3.0f) * 1.5f;
                if (Math.Abs(x) <= 9.0f && z >= 105.5f && z <= 114.5f)
                {
                    float stairSide = Clamp01((9.0f - Math.Abs(x)) / 3.0f);
                    float stairT = Clamp01((z - 105.5f) / 6.0f);
                    float stairY = NorthDistrictFloorY + stairT * 1.5f * stairSide;
                    if (stairY > plinthY) plinthY = stairY;
                }
                if (z < BridgeRampEnd && Math.Abs(x) <= 14.0f)
                {
                    float bridgeY = Clamp01((z - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart)) * NorthDistrictFloorY;
                    float sideT = Clamp01((Math.Abs(x) - BridgeHalfWidth) / 6.4f);
                    return bridgeY * (1f - sideT) + plinthY * sideT;
                }
                return plinthY;
            }
            // Rampa Norte externa iniciando exatamente na borda do raio da Cidadela (z = 156.5 -> 164.0)
            if (z > 151f && z <= 173f && Math.Abs(x) <= 7.0f)
            {
                walkable = true;
                float t = Clamp01((z - 156.5f) / 7.5f);
                return NorthDistrictFloorY * (1f - t) + 2.0f * t;
            }

            if (Math.Abs(x - EastDistrictCenterX) <= EastDistrictHalfX && Math.Abs(z) <= EastDistrictHalfZ)
            {
                walkable = true;
                // Rampas suaves de 3.5m nas bordas do terraço do Empório (1.50 <-> 2.30)
                float txL = Clamp01((x - 90.0f) / 3.5f);
                float txR = Clamp01((117.5f - x) / 3.5f);
                float tz = Clamp01((24.5f - Math.Abs(z)) / 3.5f);
                float terraceT = Math.Min(txL, Math.Min(txR, tz));
                float eastY = EastDistrictFloorY + terraceT * 0.8f;
                if (x < BridgeRampEnd && Math.Abs(z) <= 12.0f)
                {
                    float bridgeY = Clamp01((x - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart)) * EastDistrictFloorY;
                    float sideT = Clamp01((Math.Abs(z) - BridgeHalfWidth) / 4.4f);
                    return bridgeY * (1f - sideT) + eastY * sideT;
                }
                return eastY;
            }
            if (x >= 154f && x <= 182f)
            {
                if (Math.Abs(z - 22f) <= 4.6f || Math.Abs(z) <= 4.6f || Math.Abs(z + 22f) <= 4.6f)
                {
                    walkable = true;
                    return EastDistrictFloorY;
                }
            }

            float dw = Dist2(x, z, WestDistrictCenterX, 0f);
            if (dw <= WestDistrictRadius)
            {
                walkable = dw >= 7.0f;
                // Rampas suaves de 3.0m no anel elevado Oeste (dw=34..37 e dw=19..22)
                float tOut = Clamp01((37.0f - dw) / 3.0f);
                float tIn = Clamp01((dw - 19.0f) / 3.0f);
                float wRingT = Math.Min(tOut, tIn);
                // Rebaixo suave na chegada da ponte Oeste (x=-90) para evitar degrau de +0.55m
                if (x > -93.0f && Math.Abs(z) <= 10.6f)
                {
                    float bridgeClear = Math.Max(
                        Clamp01((-90.0f - x) / 3.0f),
                        Clamp01((Math.Abs(z) - BridgeHalfWidth) / 3.0f));
                    wRingT *= bridgeClear;
                }
                float westY = WestDistrictFloorY + wRingT * 0.55f;
                if (-x < BridgeRampEnd && Math.Abs(z) <= 12.0f)
                {
                    float bridgeY = Clamp01((-x - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart)) * WestDistrictFloorY;
                    float sideT = Clamp01((Math.Abs(z) - BridgeHalfWidth) / 4.4f);
                    return bridgeY * (1f - sideT) + westY * sideT;
                }
                return westY;
            }
            if (x <= -153f && x >= -170.2f && Math.Abs(z) <= 11.8f)
            {
                walkable = true;
                return WestDistrictFloorY;
            }

            float ds = Dist2(x, z, 0f, SouthDistrictCenterZ);
            if (ds <= SouthDistrictRadius)
            {
                walkable = true;
                // Rampa suave de 2.0m ao redor do estrado central Sul (2.50 <-> 2.85)
                float southY = SouthDistrictFloorY + Clamp01((12.0f - ds) / 2.0f) * 0.35f;
                if (-z < BridgeRampEnd && Math.Abs(x) <= 12.0f)
                {
                    float bridgeY = Clamp01((-z - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart)) * SouthDistrictFloorY;
                    float sideT = Clamp01((Math.Abs(x) - BridgeHalfWidth) / 4.4f);
                    return bridgeY * (1f - sideT) + southY * sideT;
                }
                return southY;
            }
            // Rampa Sul externa iniciando exatamente na borda do raio da Câmara (z = -153.5 -> -164.0)
            if (z < -147f && z >= -173f && Math.Abs(x) <= 7.0f)
            {
                walkable = true;
                float t = Clamp01((-z - 153.5f) / 10.5f);
                return SouthDistrictFloorY * (1f - t) + 2.0f * t;
            }

            // 5. 4 Avenidas Radiais Diagonais da Estrela (NE 45°, NW 135°, SW 225°, SE 315°) + 4 Distritos Diagonais!
            // Rampa unificada R=64..76 (alinha Anel Interno 0m, Distritos Diagonais 2m e Vales/Terraços 2m sem degrau!)
            const float diagRampStart = InnerRingMaxRadius;
            const float diagRampEnd = 76.0f;
            float diagD = DiagonalDistrictCenterDist * 0.70710678f;
            float[] diagAngles = { 45f, 135f, 225f, 315f };
            for (int i = 0; i < 4; i++)
            {
                float rad = diagAngles[i] * Deg2Rad;
                float ca = (float)Math.Cos(rad), sa = (float)Math.Sin(rad);
                // Praça do Distrito Diagonal com rampa radial suave (evita pico flutuante +2.0m sobre o anel interno)
                if (Dist2(x, z, diagD * ca, diagD * sa) <= DiagonalDistrictRadius)
                {
                    walkable = true;
                    float rampT = Clamp01((r - diagRampStart) / (diagRampEnd - diagRampStart));
                    return DiagonalDistrictFloorY * rampT;
                }
                // Avenida Radial (Ponte R=36..64 Y=0 -> Rampa R=64..76 Y=0..2 -> Saída R=76..174 Y=2)
                float proj = x * ca + z * sa;
                float perp = Math.Abs(-x * sa + z * ca);
                if (proj >= 36f && proj <= 174f && perp <= DiagonalBridgeHalfWidth)
                {
                    walkable = true;
                    if (proj <= diagRampStart) return 0f;
                    if (proj < diagRampEnd)
                        return Clamp01((proj - diagRampStart) / (diagRampEnd - diagRampStart)) * DiagonalDistrictFloorY;
                    return DiagonalDistrictFloorY;
                }
            }

            // 6. 8 Vales da Estrela (rampas curtas R=62..76 em 22.5° + k*45°) + 16 Avenidas-Aresta do Octagrama!
            for (int k = 0; k < 8; k++)
            {
                float av = (22.5f + k * 45f) * Deg2Rad;
                float cv = (float)Math.Cos(av), sv = (float)Math.Sin(av);
                float rx = 76f * cv, rz = 76f * sv;

                // Rampa de entrada do Vale (R=62..76, Y=0 -> 2.0)
                float vProj = x * cv + z * sv;
                float vPerp = Math.Abs(-x * sv + z * cv);
                if (vProj >= 62f && vProj <= 77f && vPerp <= 5.6f)
                {
                    walkable = true;
                    return Clamp01((vProj - 64f) / 12f) * 2.0f;
                }
                // Terraço Octogonal do Vale
                if (Dist2(x, z, rx, rz) <= 10.4f)
                {
                    walkable = true;
                    return 2.0f;
                }

                // 2 Avenidas-Aresta formando a Estrela de 8 Pontas vista de cima
                int p0 = k;
                int p1 = (k + 1) % 8;
                for (int side = 0; side < 2; side++)
                {
                    int pi = side == 0 ? p0 : p1;
                    float px, pz, zp;
                    if (pi == 0) { px = 152f; pz = k == 0 ? 24f : -24f; zp = 1.5f; }
                    else if (pi == 4) { px = -150f; pz = k == 3 ? 20f : -20f; zp = 2.5f; }
                    else
                    {
                        float ap = (pi * 45f) * Deg2Rad;
                        px = 171f * (float)Math.Cos(ap);
                        pz = 171f * (float)Math.Sin(ap);
                        zp = 2.0f;
                    }
                    if (PointOnSegment(x, z, rx, rz, px, pz, StarFacetHalfWidth, out float segT))
                    {
                        walkable = true;
                        return 2.0f * (1f - segT) + zp * segT;
                    }
                }
            }

            // 7. Grande Avenida Circular Perimetral 360° (R = 163.8..180.2m, Y = 2.0m)
            if (r >= OuterRingMinRadius && r <= OuterRingMaxRadius)
            {
                float deg = (float)(Math.Atan2(z, x) * (180.0 / Math.PI));
                if (deg < 0f) deg += 360f;
                bool inEastGap = deg < 13.5f || deg > 346.5f;
                bool inWestGap = deg > 171.5f && deg < 188.5f;
                if (!inEastGap && !inWestGap)
                {
                    walkable = true;
                    return 2.0f;
                }
            }

            // 8. 8 Quarteirões Residenciais & Jardins Estelares (fecha lacunas r=85.5..92 e r=163..164.2!)
            if (r >= 85.5f && r <= 164.2f)
            {
                float deg = (float)(Math.Atan2(z, x) * (180.0 / Math.PI));
                if (deg < 0f) deg += 360f;
                float mod = deg % 45f;
                if (Math.Abs(mod - 22.5f) <= 14.2f)
                {
                    walkable = true;
                    float qy = 1.82f;
                    if (r < 92.0f)
                    {
                        float t = Clamp01((r - 85.5f) / 6.5f);
                        qy = 2.0f * (1f - t) + 1.82f * t;
                    }
                    else if (r > 158.0f)
                    {
                        float t = Clamp01((r - 158.0f) / 6.0f);
                        qy = 1.82f * (1f - t) + 2.0f * t;
                    }

                    // Transição suave de 2.0m nas bordas com os distritos Leste/Oeste/Sul e píeres Leste
                    float deX = Math.Max(Math.Abs(x - EastDistrictCenterX) - EastDistrictHalfX, 0f);
                    float deZ = Math.Max(Math.Abs(z) - EastDistrictHalfZ, 0f);
                    float de = (float)Math.Sqrt(deX * deX + deZ * deZ);
                    if (de < 2.0f)
                    {
                        float et = Clamp01(de / 2.0f);
                        qy = EastDistrictFloorY * (1f - et) + qy * et;
                    }
                    if (dw - WestDistrictRadius < 2.0f)
                    {
                        float wt = Clamp01((dw - WestDistrictRadius) / 2.0f);
                        qy = WestDistrictFloorY * (1f - wt) + qy * wt;
                    }
                    if (ds - SouthDistrictRadius < 2.0f)
                    {
                        float st = Clamp01((ds - SouthDistrictRadius) / 2.0f);
                        qy = SouthDistrictFloorY * (1f - st) + qy * st;
                    }
                    if (x >= 152.0f)
                    {
                        float dzMid = Math.Abs(z) - 4.6f;
                        float dzSide = Math.Abs(Math.Abs(z) - 22.0f) - 4.6f;
                        float dpZ = Math.Max(Math.Min(dzMid, dzSide), 0f);
                        float dpX = Math.Max(154.0f - x, 0f);
                        float dp = (float)Math.Sqrt(dpX * dpX + dpZ * dpZ);
                        if (dp < 2.0f)
                        {
                            float pt = Clamp01(dp / 2.0f);
                            qy = EastDistrictFloorY * (1f - pt) + qy * pt;
                        }
                    }

                    return qy;
                }
            }

            walkable = false;
            return 0f;
        }

        /// <summary>Impede o jogador de cair nos canais/espaço aplicando deslizamento suave pelas bordas.</summary>
        public static void ClampWalkablePosition(
            float curX, float curZ,
            float nextX, float nextZ,
            out float outX, out float outZ, out float floorY)
        {
            float yFull = SampleWalkableFloorY(nextX, nextZ, out bool okFull);
            if (okFull)
            {
                outX = nextX; outZ = nextZ; floorY = yFull;
                return;
            }

            float ySlideX = SampleWalkableFloorY(nextX, curZ, out bool okX);
            if (okX)
            {
                outX = nextX; outZ = curZ; floorY = ySlideX;
                return;
            }

            float ySlideZ = SampleWalkableFloorY(curX, nextZ, out bool okZ);
            if (okZ)
            {
                outX = curX; outZ = nextZ; floorY = ySlideZ;
                return;
            }

            outX = curX;
            outZ = curZ;
            floorY = SampleWalkableFloorY(curX, curZ, out _);
        }

        private static readonly object ObstacleCacheLock = new object();
        private static IReadOnlyList<WalkableObstacleCircle> _cachedWalkableObstacles;

        /// <summary>
        /// Lista imutável e em cache dos obstáculos circulares sólidos nas vias caminháveis exteriores
        /// (bancos, jardineiras, fontes secundárias, postes, estátuas, holotickers, quiosques e disco de checkpoint).
        /// Exclui fonte central (coberta por <see cref="FountainObstacleRadius"/>), portas, arcos/pisos/pontes e NPCs internos.
        /// </summary>
        public static IReadOnlyList<WalkableObstacleCircle> GetWalkableObstacleCircles()
        {
            if (_cachedWalkableObstacles != null)
                return _cachedWalkableObstacles;

            lock (ObstacleCacheLock)
            {
                if (_cachedWalkableObstacles != null)
                    return _cachedWalkableObstacles;

                var slots = GetCityAssetSlots();
                var list = new List<WalkableObstacleCircle>(96);
                for (int i = 0; i < slots.Count; i++)
                {
                    var slot = slots[i];
                    if (slot == null || string.IsNullOrEmpty(slot.SlotId))
                        continue;

                    if (TryBuildWalkableObstacleCircle(slot, out var circle))
                        list.Add(circle);
                }

                _cachedWalkableObstacles = list.AsReadOnly();
                return _cachedWalkableObstacles;
            }
        }

        /// <summary>
        /// Empurra radialmente para fora em XZ qualquer ator (herói, pet ou cidadão) que sobreponha um
        /// <see cref="WalkableObstacleCircle"/> no mesmo andar (<c>|ob.Y - y| &lt;= maxVerticalDelta</c>).
        /// Executa até 2 passagens e trata sobreposição degenerada (<c>dist &lt; 1e-4f</c>) com segurança.
        /// </summary>
        public static bool ResolveObstaclePushOutXZ(
            ref float x,
            ref float z,
            float y,
            float actorRadius,
            float maxVerticalDelta = 2.2f)
        {
            var obstacles = GetWalkableObstacleCircles();
            float safeActorRadius = actorRadius > 0f ? actorRadius : 0f;
            bool pushedAny = false;

            for (int pass = 0; pass < 2; pass++)
            {
                bool pushedThisPass = false;
                for (int i = 0; i < obstacles.Count; i++)
                {
                    var ob = obstacles[i];
                    if (Math.Abs(ob.Y - y) > maxVerticalDelta)
                        continue;

                    float minDist = ob.Radius + safeActorRadius;
                    float dx = x - ob.X;
                    float dz = z - ob.Z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq >= minDist * minDist)
                        continue;

                    float dist = (float)Math.Sqrt(distSq);
                    if (dist < 1e-4f)
                    {
                        float rr = (float)Math.Sqrt(ob.X * ob.X + ob.Z * ob.Z);
                        if (rr >= 1e-4f)
                        {
                            x = ob.X + (ob.X / rr) * minDist;
                            z = ob.Z + (ob.Z / rr) * minDist;
                        }
                        else
                        {
                            x = ob.X;
                            z = ob.Z + minDist;
                        }
                    }
                    else
                    {
                        float scale = minDist / dist;
                        x = ob.X + dx * scale;
                        z = ob.Z + dz * scale;
                    }

                    pushedAny = true;
                    pushedThisPass = true;
                }

                if (!pushedThisPass)
                    break;
            }

            return pushedAny;
        }

        private static bool TryBuildWalkableObstacleCircle(AureaNexoAssetSlotSpec slot, out WalkableObstacleCircle circle)
        {
            string id = slot.SlotId;
            string asset = slot.AssetFileName ?? string.Empty;

            if (string.Equals(id, "Tech_Sovereign_Astrolabe", StringComparison.OrdinalIgnoreCase) ||
                IsInteriorOnlyNpcSlot(id) ||
                slot.Category == AureaNexoAssetCategory.Npc ||
                slot.Category == AureaNexoAssetCategory.Fauna ||
                slot.Category == AureaNexoAssetCategory.Ship ||
                slot.Category == AureaNexoAssetCategory.MacroOrbital ||
                id.StartsWith("Door_", StringComparison.OrdinalIgnoreCase) ||
                id.StartsWith("Arch_", StringComparison.OrdinalIgnoreCase))
            {
                circle = default;
                return false;
            }

            if (string.Equals(id, "Tech_AureaNexo_Checkpoint_Disc", StringComparison.OrdinalIgnoreCase))
            {
                circle = new WalkableObstacleCircle(slot.PosX, slot.PosZ, slot.PosY, 2.05f, id);
                return true;
            }

            if (!slot.SolidCollider)
            {
                circle = default;
                return false;
            }

            float maxHoriz = Math.Max(slot.ExpectedSizeX, slot.ExpectedSizeZ);
            float radius;
            if (ContainsIgnoreCase(id, "bench") || ContainsIgnoreCase(asset, "bench"))
            {
                radius = ClampRange(maxHoriz * 0.42f, 0.95f, 2.0f);
            }
            else if (ContainsIgnoreCase(id, "planter") || ContainsIgnoreCase(asset, "planter"))
            {
                radius = ClampRange(maxHoriz * 0.44f, 1.05f, 2.2f);
            }
            else if (ContainsIgnoreCase(id, "fountain") || ContainsIgnoreCase(asset, "fountain"))
            {
                radius = ClampRange(maxHoriz * 0.46f, 1.8f, 4.5f);
            }
            else if (ContainsIgnoreCase(id, "lamp") || ContainsIgnoreCase(asset, "lamp") ||
                     ContainsIgnoreCase(id, "lantern") || ContainsIgnoreCase(asset, "lantern") ||
                     ContainsIgnoreCase(id, "signpost") || ContainsIgnoreCase(asset, "signpost"))
            {
                radius = ClampRange(maxHoriz * 0.36f, 0.72f, 1.25f);
            }
            else if (ContainsIgnoreCase(id, "statue") || ContainsIgnoreCase(asset, "statue") ||
                     ContainsIgnoreCase(id, "stall") || ContainsIgnoreCase(asset, "stall"))
            {
                radius = ClampRange(maxHoriz * 0.26f, 0.72f, 1.25f);
            }
            else if (ContainsIgnoreCase(id, "holoticker") || ContainsIgnoreCase(id, "holoconsole") ||
                     ContainsIgnoreCase(id, "alchemybasin"))
            {
                radius = ClampRange(maxHoriz * 0.41f, 0.72f, 1.25f);
            }
            else
            {
                circle = default;
                return false;
            }

            circle = new WalkableObstacleCircle(slot.PosX, slot.PosZ, slot.PosY, radius, id);
            return true;
        }

        private static bool ContainsIgnoreCase(string value, string token) =>
            !string.IsNullOrEmpty(value) && value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

        private static float ClampRange(float v, float min, float max) =>
            v < min ? min : (v > max ? max : v);

        /// <summary>
        /// Retorna os <b>28 Slots Macro 3D</b> da <b>Vista Cósmica (<c>00_Mapa_Geral_Orbital</c>)</b>
        /// com os 5 nomes canônicos exatos (todos agora abastecidos por FBXs 3D reais em <c>Models/AureaNexo/Macro/</c>!).
        /// </summary>
        public static List<AureaNexoAssetSlotSpec> GetOrbitalMacroAssetSlots()
        {
            var list = new List<AureaNexoAssetSlotSpec>(28);

            // 1. Cidadela Suprema do Conclave (Setor Norte, Unity +Z)
            list.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Macro_Citadel_North",
                AssetFileName = "building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                SubFolder = "Macro",
                Category = AureaNexoAssetCategory.MacroOrbital,
                District = AureaNexoDistrict.CidadelaDoConclave,
                PosX = 0f, PosY = 16f, PosZ = 185f, YawDegrees = 180f, Scale = 1f,
                ExpectedSizeX = 90f, ExpectedSizeY = 140f, ExpectedSizeZ = 90f,
                SolidCollider = false,
                DisplayNamePt = "Cidadela Suprema do Conclave (Macro)",
                DisplayNameEn = "Supreme Citadel of the Conclave (Macro)",
                RoleNotePt = "Destaque Norte na Vista Cósmica (90×90×140m)"
            });

            // 2. Rotunda e Cúpula do Liceu Astral (Setor Oeste, Unity -X)
            list.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Macro_Lyceum_West",
                AssetFileName = "building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome",
                SubFolder = "Macro",
                Category = AureaNexoAssetCategory.MacroOrbital,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -185f, PosY = 10f, PosZ = 0f, YawDegrees = 90f, Scale = 1f,
                ExpectedSizeX = 84f, ExpectedSizeY = 62f, ExpectedSizeZ = 84f,
                SolidCollider = false,
                DisplayNamePt = "Rotunda do Liceu Astral (Macro)",
                DisplayNameEn = "Astral Lyceum Rotunda (Macro)",
                RoleNotePt = "Destaque Oeste na Vista Cósmica (84×84×62m)"
            });

            // 3. 6 Pavilhões Imperiais (Leste Bolsa/Docas, Sul Câmara, 4 Pontas Diagonais da Estrela)
            var hallSpecs = new (string id, float x, float y, float z, float yaw, float sc)[]
            {
                ("Macro_TradeHall_East",   185f, 7.5f,    0f, -90f, 1.10f),
                ("Macro_TradeHall_South",    0f, 8.5f, -185f,   0f, 1.00f),
                ("Macro_TradeHall_NE",   123.7f, 5.2f,  123.7f, 135f, 0.88f),
                ("Macro_TradeHall_NW",  -123.7f, 5.2f,  123.7f, 225f, 0.88f),
                ("Macro_TradeHall_SW",  -123.7f, 5.2f, -123.7f, 315f, 0.88f),
                ("Macro_TradeHall_SE",   123.7f, 5.2f, -123.7f,  45f, 0.88f),
            };
            for (int i = 0; i < hallSpecs.Length; i++)
            {
                var h = hallSpecs[i];
                list.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = h.id,
                    AssetFileName = "building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof",
                    SubFolder = "Macro",
                    Category = AureaNexoAssetCategory.MacroOrbital,
                    District = AureaNexoDistrict.DocasImperiaisBolsa,
                    PosX = h.x, PosY = h.y, PosZ = h.z, YawDegrees = h.yaw, Scale = h.sc,
                    ExpectedSizeX = 64f, ExpectedSizeY = 38f, ExpectedSizeZ = 40f,
                    SolidCollider = false,
                    DisplayNamePt = "Pavilhão Imperial (Macro)",
                    DisplayNameEn = "Imperial Trade Hall (Macro)",
                    RoleNotePt = "6 instâncias nos setores Leste, Sul e diagonais (64×40×38m)"
                });
            }

            // 4. 8 Obeliscos Estabilizadores de Cristal Ciano (Anel Perimetral R=278m)
            for (int k = 0; k < 8; k++)
            {
                float deg = k * 45f;
                float rad = deg * Deg2Rad;
                list.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Macro_Obelisk_{k:00}",
                    AssetFileName = "prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire",
                    SubFolder = "Macro",
                    Category = AureaNexoAssetCategory.MacroOrbital,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 278f * (float)Math.Cos(rad), PosY = 3.5f, PosZ = 278f * (float)Math.Sin(rad),
                    YawDegrees = deg, Scale = 1f,
                    ExpectedSizeX = 16f, ExpectedSizeY = 56f, ExpectedSizeZ = 16f,
                    SolidCollider = false,
                    DisplayNamePt = "Obelisco Estabilizador de Cristal (Macro)",
                    DisplayNameEn = "Crystal Stabilizer Obelisk (Macro)",
                    RoleNotePt = "8 torres no anel perimetral (16×16×56m)"
                });
            }

            // 5. 12 Fragatas Mercantes nos Anéis Gravitacionais (R=445m e R=532m)
            for (int k = 0; k < 12; k++)
            {
                float deg = k * 30f + 7.5f;
                float rad = deg * Deg2Rad;
                float rOrbit = (k % 2 == 0) ? 445f : 532f;
                list.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Macro_MerchantFrigate_{k:00}",
                    AssetFileName = "vehicle_macro_imperial_merchant_frigate_spaceship_lowpoly_dark_metal_gold_trim_cyan_thrusters",
                    SubFolder = "Macro",
                    Category = AureaNexoAssetCategory.MacroOrbital,
                    District = AureaNexoDistrict.DocasImperiaisBolsa,
                    PosX = rOrbit * (float)Math.Cos(rad), PosY = 2.0f, PosZ = rOrbit * (float)Math.Sin(rad),
                    YawDegrees = deg + 180f, Scale = 1f,
                    ExpectedSizeX = 24f, ExpectedSizeY = 14f, ExpectedSizeZ = 52f,
                    SolidCollider = false,
                    DisplayNamePt = "Fragata Mercante Imperial (Macro)",
                    DisplayNameEn = "Imperial Merchant Frigate (Macro)",
                    RoleNotePt = "12 naves atracadas/orbitando os anéis gravitacionais (24×52×14m)"
                });
            }

            return list;
        }

        /// <summary>
        /// Retorna o Catálogo Mestre Completo da Capital Estelar Circular <b>Áurea-Nexo</b> (<c>Scene_AureaNexo.unity</c>):
        /// utiliza <b>TODOS os 57 modelos 3D reais</b> (Prédios Monumentais, Entradas Interativas [F] com Portas 3D reais,
        /// Casas Residenciais nos 8 Quarteirões da Estrela, Arquitetura Modular, Naves, Veículos Hover em Órbita Circular,
        /// Tecnologias, NPCs, Props e Fauna Cósmica Animada!).
        /// Regra <c>InteractableVisualGuard</c>: todo slot interativo (<c>StationKind != None</c>) possui porte &lt; 18m!
        /// </summary>
        public static List<AureaNexoAssetSlotSpec> GetCityAssetSlots()
        {
            var s = new List<AureaNexoAssetSlotSpec>(240);

            // =========================================================================
            // 1. PRÉDIOS MONUMENTAIS & FUNCIONAIS DOS 8 DISTRITOS DA ESTRELA
            //    (Prédios gigantes têm StationKind = None; suas ENTRADAS 3D dedicadas
            //     logo abaixo têm [F] e respeitam limite < 30m do InteractableVisualGuard!)
            // =========================================================================

            // NORTE (+Z): Cidadela Suprema do Conclave + Chancelaria de Clãs
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Conclave_Citadel",
                AssetFileName = "building_conclave_citadel_north",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.CidadelaDoConclave,
                PosX = 0f, PosY = 6.0f, PosZ = 138f, YawDegrees = 180f, Scale = 1.0f,
                ExpectedSizeX = 31.0f, ExpectedSizeY = 54.0f, ExpectedSizeZ = 33.6f,
                SolidCollider = true,
                DisplayNamePt = "Cidadela Suprema do Conclave",
                DisplayNameEn = "Supreme Citadel of the Conclave",
                RoleNotePt = "Sede monumental do Alto Conclave das 5 Facções (Setor Norte)"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Clan_Chancellery_NorthW",
                AssetFileName = "building_noble_spire_house2",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.CidadelaDoConclave,
                PosX = -27f, PosY = 4.5f, PosZ = 122f, YawDegrees = 115f, Scale = 0.92f,
                ExpectedSizeX = 14f, ExpectedSizeY = 20f, ExpectedSizeZ = 14f,
                SolidCollider = true,
                DisplayNamePt = "Torre da Chancelaria de Clãs",
                DisplayNameEn = "Clan Chancellery Tower",
                RoleNotePt = "Sede oficial de Organização e Guerras de Clãs no pátio do Conclave"
            });

            // OESTE (-X): Liceu Astral & Arquivo Vivo (2 alas flanqueando a Esfera Celeste e a vista aberta do Observatório!)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Astral_Lyceum_NorthWing",
                AssetFileName = "building_astral_lyceum_rotunda_dome",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -124f, PosY = 2.5f, PosZ = 28f, YawDegrees = 180f, Scale = 0.90f,
                ExpectedSizeX = 32f, ExpectedSizeY = 24f, ExpectedSizeZ = 28f,
                SolidCollider = true,
                DisplayNamePt = "Liceu Astral & Arquivo Vivo (Ala Norte)",
                DisplayNameEn = "Astral Lyceum & Living Archive (North Wing)",
                RoleNotePt = "Domo cósmico violeta e salão de estudos do Liceu Astral"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Astral_Lyceum_SouthWing",
                AssetFileName = "building_astral_lyceum_rotunda_dome",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -124f, PosY = 2.5f, PosZ = -28f, YawDegrees = 0f, Scale = 0.90f,
                ExpectedSizeX = 32f, ExpectedSizeY = 24f, ExpectedSizeZ = 28f,
                SolidCollider = true,
                DisplayNamePt = "Observatório & Biblioteca de Relíquias (Ala Sul)",
                DisplayNameEn = "Observatory & Relics Library (South Wing)",
                RoleNotePt = "Ala Sul do Liceu voltada para a Esfera Celeste central"
            });

            // LESTE (+X): Grande Empório Imperial & Bolsa Prismática (Docas Leste)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Grand_Emporium_East",
                AssetFileName = "building_grand_emporium_hall",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 104f, PosY = 2.3f, PosZ = -26f, YawDegrees = 0f, Scale = 1.0f,
                ExpectedSizeX = 24.0f, ExpectedSizeY = 18.5f, ExpectedSizeZ = 23.2f,
                SolidCollider = true,
                DisplayNamePt = "Grande Empório & Loja Imperial",
                DisplayNameEn = "Grand Imperial Emporium",
                RoleNotePt = "Mercado geral de equipamentos, poções e comércio das Docas Leste"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Prismatic_Exchange_East",
                AssetFileName = "building_prismatic_exchange_spire",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 104f, PosY = 2.3f, PosZ = 26f, YawDegrees = 180f, Scale = 1.0f,
                ExpectedSizeX = 17.7f, ExpectedSizeY = 24.5f, ExpectedSizeZ = 19.2f,
                SolidCollider = true,
                DisplayNamePt = "Bolsa Prismática de Cotações",
                DisplayNameEn = "Prismatic Exchange Hall",
                RoleNotePt = "Palácio de negociação galáctica em SOB no terraço Leste"
            });

            // SUL (-Z): Câmara dos Contratos & Diplomacia
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Chamber_Contracts_Hall",
                AssetFileName = "building_chamber_of_contracts_hall",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.CamaraDosContratos,
                PosX = 0f, PosY = 2.5f, PosZ = -134f, YawDegrees = 0f, Scale = 1.0f,
                ExpectedSizeX = 28f, ExpectedSizeY = 24f, ExpectedSizeZ = 26f,
                SolidCollider = true,
                DisplayNamePt = "Câmara dos Contratos & Diplomacia",
                DisplayNameEn = "Chamber of Contracts & Diplomacy",
                RoleNotePt = "Sede monumental de missões galácticas no Setor Sul"
            });

            // NORDESTE (+83.4, +83.4): Banco de Câmbio & Cofre Quântico
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Quantum_Bank_NE",
                AssetFileName = "building_quantum_bank_vault",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.BancoCofreQuantico,
                PosX = 95f, PosY = 2.0f, PosZ = 95f, YawDegrees = -135f, Scale = 1.0f,
                ExpectedSizeX = 21.7f, ExpectedSizeY = 20.5f, ExpectedSizeZ = 22.8f,
                SolidCollider = true,
                DisplayNamePt = "Banco de Câmbio & Cofre Quântico",
                DisplayNameEn = "Quantum Exchange Bank & Vault",
                RoleNotePt = "Câmbio oficial de Metais, Minerais, Orgânicos e Pó de Estrela em SOB"
            });

            // NOROESTE (-83.4, +83.4): Botica de Relíquias Cósmicas
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Cosmic_Apothecary_NW",
                AssetFileName = "building_cosmic_apothecary_house1",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.BoticaReliquiasCosmicas,
                PosX = -94f, PosY = 2.0f, PosZ = 94f, YawDegrees = 135f, Scale = 1.15f,
                ExpectedSizeX = 16f, ExpectedSizeY = 21f, ExpectedSizeZ = 16f,
                SolidCollider = true,
                DisplayNamePt = "Botica de Relíquias Cósmicas",
                DisplayNameEn = "Cosmic Relics Apothecary",
                RoleNotePt = "Pavilhão cristalino de poções raras, elixires e bebidas lendárias"
            });

            // SUDOESTE (-83.4, -83.4): Taverna, Galé & Termas Imperiais
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Imperial_Tavern_SW",
                AssetFileName = "building_imperial_tavern_salon",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.TavernaTermasImperiais,
                PosX = -95f, PosY = 2.0f, PosZ = -95f, YawDegrees = 45f, Scale = 1.0f,
                ExpectedSizeX = 20.0f, ExpectedSizeY = 23.5f, ExpectedSizeZ = 21.1f,
                SolidCollider = true,
                DisplayNamePt = "Taverna & Galé Imperial de Áurea-Nexo",
                DisplayNameEn = "Imperial Tavern & Cosmic Galley",
                RoleNotePt = "Cozinha Cósmica, Banquetes de Combate e Descanso da Equipe"
            });

            // SUDESTE (+83.4, -83.4): Forja Hidrelétrica Aether & Estaleiro
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Hydro_Aether_Forge_SE",
                AssetFileName = "building_hydro_aether_forge",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.ForjaEstaleiroAether,
                PosX = 95f, PosY = 2.0f, PosZ = -95f, YawDegrees = -45f, Scale = 1.0f,
                ExpectedSizeX = 25.5f, ExpectedSizeY = 22.0f, ExpectedSizeZ = 28.9f,
                SolidCollider = true,
                DisplayNamePt = "Forja Hidrelétrica Aether & Oficina de Gemas",
                DisplayNameEn = "Hydro-Aether Forge & Gem Workshop",
                RoleNotePt = "Aprimoramento de Armas (+0..+11), Fusão de Gemas e Desmonte"
            });

            // =========================================================================
            // 2. ENTRADAS INTERATIVAS 3D [F] PARA TODOS OS PRÉDIOS COM FUNÇÃO
            //    (Portas 3D reais: porta dupla, porta gótica, portal cósmico, vitral;
            //     todas com 4.8m–6.8m de porte -> 100% aprovadas pelo InteractableVisualGuard!)
            // =========================================================================
            var buildingEntrances = new (string id, string doorAsset, AureaNexoDistrict dist, float x, float y, float z, float yaw, AureaNexoStationKind kind, string pt, string en)[]
            {
                ("Door_Entrance_Conclave_Citadel",  "door_imperial_double_gate", AureaNexoDistrict.CidadelaDoConclave,      0f,   6.0f,  118.5f,  180f, AureaNexoStationKind.ConclaveDiplomacy,
                 "Entrar na Cidadela do Conclave · Conselho das 5 Facções", "Enter Citadel of the Conclave · 5 Factions Council"),
                ("Door_Entrance_Clan_Chancellery",  "door_gothic_arched_portal", AureaNexoDistrict.CidadelaDoConclave,    -18.5f, 4.5f,  118.0f,  115f, AureaNexoStationKind.ClanCitadelHall,
                 "Entrar na Chancelaria de Clãs · Organização & Guerras", "Enter Clan Chancellery · Management & Wars"),
                ("Door_Entrance_Astral_Lyceum",     "door_cosmic_portal_arch",   AureaNexoDistrict.LiceuAstralArquivo,   -124f,   2.5f,   12.0f,  180f, AureaNexoStationKind.AstralLyceumCodex,
                 "Entrar no Liceu Astral · Arquivo Vivo & Bestiário", "Enter Astral Lyceum · Living Archive & Bestiary"),
                ("Door_Entrance_Observatory_Wing",  "door_stained_glass_arch",   AureaNexoDistrict.LiceuAstralArquivo,   -124f,   2.5f,  -12.0f,    0f, AureaNexoStationKind.CosmicObservatoryView,
                 "Entrar na Ala do Observatório · Vista Cósmica Orbital [V]", "Enter Observatory Wing · Cosmic Orbital View [V]"),
                ("Door_Entrance_Grand_Emporium",    "door_imperial_double_gate", AureaNexoDistrict.DocasImperiaisBolsa,   104f,   2.3f,  -12.5f,    0f, AureaNexoStationKind.GrandEmporiumShop,
                 "Entrar no Grande Empório · Loja Imperial de Equipamentos", "Enter Grand Emporium · Imperial Gear & Shop"),
                ("Door_Entrance_Prismatic_Exchange","door_cosmic_portal_arch",   AureaNexoDistrict.DocasImperiaisBolsa,   104f,   2.3f,   12.5f,  180f, AureaNexoStationKind.PrismaticExchangeMarket,
                 "Entrar na Bolsa Prismática · Cotações Galácticas (SOB)", "Enter Prismatic Exchange · Live SOB Quotes"),
                ("Door_Entrance_Contracts_Chamber", "door_gothic_arched_portal", AureaNexoDistrict.CamaraDosContratos,      0f,   2.5f, -118.5f,    0f, AureaNexoStationKind.ContractsBoard,
                 "Entrar na Câmara dos Contratos · Missões Imperiais", "Enter Chamber of Contracts · Imperial Bounties"),
                ("Door_Entrance_Quantum_Bank",      "door_imperial_double_gate", AureaNexoDistrict.BancoCofreQuantico,     83.5f, 2.0f,   83.5f, -135f, AureaNexoStationKind.QuantumBankExchange,
                 "Entrar no Banco Quântico · Câmbio de Recursos & Cofre", "Enter Quantum Bank · Resource Exchange & Vault"),
                ("Door_Entrance_Cosmic_Apothecary", "door_cosmic_portal_arch",   AureaNexoDistrict.BoticaReliquiasCosmicas,-83.5f,2.0f,   83.5f,  135f, AureaNexoStationKind.CosmicApothecary,
                 "Entrar na Botica Cósmica · Poções, Bebidas & Relíquias", "Enter Cosmic Apothecary · Potions, Drinks & Relics"),
                ("Door_Entrance_Imperial_Tavern",   "door_gothic_arched_portal", AureaNexoDistrict.TavernaTermasImperiais,-83.5f, 2.0f,  -83.5f,   45f, AureaNexoStationKind.ImperialTavernKitchen,
                 "Entrar na Taverna & Galé Imperial · Cozinha & Descanso", "Enter Imperial Tavern & Galley · Kitchen & Rest"),
                ("Door_Entrance_Aether_Forge",      "door_imperial_double_gate", AureaNexoDistrict.ForjaEstaleiroAether,   83.5f, 2.0f,  -83.5f,  -45f, AureaNexoStationKind.ImperialForgeWorkshop,
                 "Entrar na Forja Hidrelétrica Aether · Armas & Gemas", "Enter Hydro-Aether Forge · Weapons & Gems"),
                // 3 Portões de Embarque nos Píeres Leste (substituem interação na fragata >30m -> 100% VisualGuard!)
                ("Door_Dock_Launch_Space",          "door_cosmic_portal_arch",   AureaNexoDistrict.DocasImperiaisBolsa,   158.0f, 1.5f,    0.0f,  -90f, AureaNexoStationKind.ImperialDocksLaunchSpace,
                 "Píer Central · Embarcar e Decolar ao Espaço 3D", "Central Pier · Board & Launch into 3D Space"),
                ("Door_Dock_Shipyard_Equip",        "door_imperial_double_gate", AureaNexoDistrict.DocasImperiaisBolsa,   158.0f, 1.5f,   22.0f,  -90f, AureaNexoStationKind.ShipyardEquipment,
                 "Píer Norte · Estaleiro Imperial & Equipar Nave", "North Pier · Imperial Shipyard & Ship Modules"),
                ("Door_Dock_Return_MotherShip",     "door_stained_glass_arch",   AureaNexoDistrict.DocasImperiaisBolsa,   158.0f, 1.5f,  -22.0f,  -90f, AureaNexoStationKind.ReturnMotherShip,
                 "Píer Sul · Transporte Direto à Nave-Mãe de ANU", "South Pier · Shuttle to ANU MotherShip"),
            };

            for (int i = 0; i < buildingEntrances.Length; i++)
            {
                var e = buildingEntrances[i];
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = e.id,
                    AssetFileName = e.doorAsset,
                    SubFolder = "Architecture",
                    Category = AureaNexoAssetCategory.Architecture,
                    District = e.dist,
                    PosX = e.x, PosY = e.y, PosZ = e.z, YawDegrees = e.yaw, Scale = 1.0f,
                    ExpectedSizeX = 5.4f, ExpectedSizeY = 5.8f, ExpectedSizeZ = 1.8f,
                    SolidCollider = false, // Permite encostar no portal suavemente sem travar
                    MotionKind = AureaNexoAmbientMotionKind.EntrancePortalBeacon,
                    StationKind = e.kind,
                    InteractRadiusMeters = 5.6f,
                    DisplayNamePt = e.pt,
                    DisplayNameEn = e.en,
                    RoleNotePt = "Portal de entrada 3D real com moldura arquitetônica e aura luminosa [F]"
                });
            }

            // =========================================================================
            // 3. QUARTEIRÕES RESIDENCIAIS DA CIDADE (NOS 8 SETORES TRIANGULARES DA ESTRELA!)
            //    Usa Casa Tipo 1, Casa Tipo 2, Casa Tipo 3 e Prédio Imperial em todos os 8 gomos!
            // =========================================================================
            string[] houseAssets =
            {
                "building_cosmic_apothecary_house1",
                "building_noble_spire_house2",
                "building_imperial_mansion_house3"
            };
            for (int k = 0; k < 8; k++)
            {
                float midDeg = 22.5f + k * 45f;
                float leftDeg = midDeg - 8.5f;
                float rightDeg = midDeg + 8.5f;

                // Casa principal nobre no coração do quarteirão (R = 132m)
                float radM = midDeg * Deg2Rad;
                string hMain = houseAssets[k % 3];
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Bld_Quarter_{k:00}_Main",
                    AssetFileName = hMain,
                    SubFolder = "Buildings",
                    Category = AureaNexoAssetCategory.Building,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 132f * (float)Math.Cos(radM), PosY = 1.82f, PosZ = 132f * (float)Math.Sin(radM),
                    YawDegrees = 90f - midDeg + 180f, Scale = 0.82f,
                    ExpectedSizeX = 14f, ExpectedSizeY = 18f, ExpectedSizeZ = 14f,
                    SolidCollider = true,
                    DisplayNamePt = "Residência Nobre Estelar",
                    DisplayNameEn = "Star Quarter Noble Residence"
                });

                // 2 Casas menores flanqueando perto da Avenida Circular Externa (R = 148m)
                float radL = leftDeg * Deg2Rad;
                float radR = rightDeg * Deg2Rad;
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Bld_Quarter_{k:00}_SubL",
                    AssetFileName = houseAssets[(k + 1) % 3],
                    SubFolder = "Buildings",
                    Category = AureaNexoAssetCategory.Building,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 148f * (float)Math.Cos(radL), PosY = 1.82f, PosZ = 148f * (float)Math.Sin(radL),
                    YawDegrees = 90f - leftDeg + 180f, Scale = 0.65f,
                    ExpectedSizeX = 10f, ExpectedSizeY = 14f, ExpectedSizeZ = 10f,
                    SolidCollider = true,
                    DisplayNamePt = "Pavilhão Residencial",
                    DisplayNameEn = "Residential Pavilion"
                });
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Bld_Quarter_{k:00}_SubR",
                    AssetFileName = houseAssets[(k + 2) % 3],
                    SubFolder = "Buildings",
                    Category = AureaNexoAssetCategory.Building,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 148f * (float)Math.Cos(radR), PosY = 1.82f, PosZ = 148f * (float)Math.Sin(radR),
                    YawDegrees = 90f - rightDeg + 180f, Scale = 0.65f,
                    ExpectedSizeX = 10f, ExpectedSizeY = 14f, ExpectedSizeZ = 10f,
                    SolidCollider = true,
                    DisplayNamePt = "Pavilhão Residencial",
                    DisplayNameEn = "Residential Pavilion"
                });

                // Mobiliario urbano e ancoras de vida no patamar frontal do quarteirao (R=105..114m, livre das casas R=132/148m)
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_Quarter_{k:00}_Lamp",
                    AssetFileName = (k % 2 == 0) ? "prop_imperial_gold_street_lamp" : "prop_crystal_lantern_cage",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 105f * (float)Math.Cos(radM), PosY = 1.82f, PosZ = 105f * (float)Math.Sin(radM),
                    YawDegrees = 90f - midDeg, Scale = 1.0f,
                    ExpectedSizeX = 1.6f, ExpectedSizeY = 4.6f, ExpectedSizeZ = 1.8f,
                    SolidCollider = true,
                    DisplayNamePt = "Luminária do Quarteirão Estelar",
                    DisplayNameEn = "Star Quarter Street Lantern"
                });
                float radPlanter = (midDeg - 3.0f) * Deg2Rad;
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_Quarter_{k:00}_Planter",
                    AssetFileName = "prop_crystal_flora_planter",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 116f * (float)Math.Cos(radPlanter), PosY = 1.82f, PosZ = 116f * (float)Math.Sin(radPlanter),
                    YawDegrees = 90f - midDeg, Scale = 0.85f,
                    ExpectedSizeX = 3.2f, ExpectedSizeY = 2.1f, ExpectedSizeZ = 1.8f,
                    SolidCollider = true,
                    DisplayNamePt = "Jardineira Residencial Cristalina",
                    DisplayNameEn = "Residential Crystal Planter"
                });
                float radBench = (midDeg + 3.0f) * Deg2Rad;
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_Quarter_{k:00}_Bench",
                    AssetFileName = "prop_imperial_crystal_bench",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 116f * (float)Math.Cos(radBench), PosY = 1.82f, PosZ = 116f * (float)Math.Sin(radBench),
                    YawDegrees = 90f - midDeg + 180f, Scale = 1.0f,
                    ExpectedSizeX = 3.6f, ExpectedSizeY = 1.8f, ExpectedSizeZ = 1.6f,
                    SolidCollider = true,
                    DisplayNamePt = "Banco do Jardim Estelar",
                    DisplayNameEn = "Star Garden Bench"
                });
            }

            // 6 Quiosques / Barracas de Mercado Imperial (Praça Central & Docas/Empório)
            var stallCoords = new (string id, AureaNexoDistrict d, float x, float y, float z, float yaw)[]
            {
                ("Bld_MarketStall_Plaza_W", AureaNexoDistrict.AtrioDoSoberano, -21f, 0.0f, -15f,  55f),
                ("Bld_MarketStall_Plaza_E", AureaNexoDistrict.AtrioDoSoberano,  21f, 0.0f, -15f, -55f),
                ("Bld_MarketStall_Dock_01", AureaNexoDistrict.DocasImperiaisBolsa, 114f, 1.5f,  15f, -90f),
                ("Bld_MarketStall_Dock_02", AureaNexoDistrict.DocasImperiaisBolsa, 114f, 1.5f,  -15f, -90f),
                ("Bld_MarketStall_SW_01",   AureaNexoDistrict.TavernaTermasImperiais, -96.5f, 2.0f, -70.5f, 135f),
                ("Bld_MarketStall_NW_01",   AureaNexoDistrict.BoticaReliquiasCosmicas, -63.5f, 2.0f,  78.5f, 135f),
            };
            foreach (var st in stallCoords)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = st.id,
                    AssetFileName = "building_imperial_market_stall",
                    SubFolder = "Buildings",
                    Category = AureaNexoAssetCategory.Building,
                    District = st.d,
                    PosX = st.x, PosY = st.y, PosZ = st.z, YawDegrees = st.yaw,
                    ExpectedSizeX = 5.2f, ExpectedSizeY = 5.2f, ExpectedSizeZ = 5.2f,
                    SolidCollider = true,
                    DisplayNamePt = "Quiosque Imperial da Praça",
                    DisplayNameEn = "Imperial Plaza Kiosk"
                });
            }

            // =========================================================================
            // 4. ARQUITETURA MODULAR REAL 3D (TODOS OS 17 MÓDULOS DO PACK DO DRIVE!)
            //    Portões abobadados, pontes ornamentais, escadarias, rampas, pilares,
            //    muralhas, arcobotantes, dutos hidráulicos e pisos em estrela!
            // =========================================================================

            // 8 Portões Abobadados nas 8 saídas da Estrela na Praça Central (4 Cardeais + 4 Diagonais)
            for (int k = 0; k < 8; k++)
            {
                float deg = k * 45f;
                float rad = deg * Deg2Rad;
                bool cardinal = (k % 2 == 0);
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Arch_StarGate_{k:00}",
                    AssetFileName = cardinal ? "arch_bridge_vault_gate" : "arch_bridge_tunnel",
                    SubFolder = "Architecture",
                    Category = AureaNexoAssetCategory.Architecture,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = 37.5f * (float)Math.Cos(rad), PosY = 0f, PosZ = 37.5f * (float)Math.Sin(rad),
                    YawDegrees = 90f - deg, Scale = cardinal ? 1.10f : 1.25f,
                    ExpectedSizeX = 16.5f, ExpectedSizeY = 12f, ExpectedSizeZ = 10f,
                    SolidCollider = false, // Vão livre para atravessar caminhando!
                    DisplayNamePt = "Portão Monumental da Estrela",
                    DisplayNameEn = "Star Boulevard Gateway"
                });
            }

            // 4 Pontes Ornamentais sobre o canal interno nas 4 Avenidas Diagonais (R=38..55m).
            // Encaixe arquitetônico intencional: sobreposição de ~1,58m com Arch_StarGate_01/03/05/07 (R=37,5m)
            // para soldar a soleira do portal ao encontro da ponte sobre o canal (ambos SolidCollider=false).
            for (int i = 0; i < 4; i++)
            {
                float deg = 45f + i * 90f;
                float rad = deg * Deg2Rad;
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Arch_DiagBridge_{i:00}",
                    AssetFileName = "arch_bridge_ornate",
                    SubFolder = "Architecture",
                    Category = AureaNexoAssetCategory.Architecture,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = 46.5f * (float)Math.Cos(rad), PosY = -0.35f, PosZ = 46.5f * (float)Math.Sin(rad),
                    YawDegrees = -deg, Scale = 1.0f,
                    ExpectedSizeX = 16f, ExpectedSizeY = 6f, ExpectedSizeZ = 9f,
                    SolidCollider = false,
                    DisplayNamePt = "Ponte Ornamental Estelar",
                    DisplayNameEn = "Ornate Star Bridge"
                });
            }

            // 16 Pilares Coríntios Obsidiana-Ouro formando colunata nobre na Praça Central & Vales da Estrela
            for (int k = 0; k < 8; k++)
            {
                float deg = 22.5f + k * 45f;
                float rad = deg * Deg2Rad;
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Arch_PlazaPillar_{k:00}",
                    AssetFileName = "arch_pillar_corinthian",
                    SubFolder = "Architecture",
                    Category = AureaNexoAssetCategory.Architecture,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = 33.5f * (float)Math.Cos(rad), PosY = 0f, PosZ = 33.5f * (float)Math.Sin(rad),
                    YawDegrees = -deg, Scale = 1.0f,
                    ExpectedSizeX = 3.2f, ExpectedSizeY = 9.0f, ExpectedSizeZ = 3.2f,
                    SolidCollider = true,
                    DisplayNamePt = "Coluna Imperial Coríntia",
                    DisplayNameEn = "Imperial Corinthian Pillar"
                });
                // Piso Estelar Inlaid em cada um dos 8 Vales da Estrela (R = 76m)
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Arch_ValleyFloor_{k:00}",
                    AssetFileName = (k % 2 == 0) ? "arch_floor_star_inlay" : "arch_floor_curb_grate",
                    SubFolder = "Architecture",
                    Category = AureaNexoAssetCategory.Architecture,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 76f * (float)Math.Cos(rad), PosY = 1.92f, PosZ = 76f * (float)Math.Sin(rad),
                    YawDegrees = -deg, Scale = 1.0f,
                    ExpectedSizeX = 10f, ExpectedSizeY = 0.6f, ExpectedSizeZ = 10f,
                    SolidCollider = false,
                    DisplayNamePt = "Pavimento Estelar do Vale",
                    DisplayNameEn = "Star Valley Floor Medallion"
                });
            }

            // Escadarias, Rampas, Degraus Flutuantes, Muralhas, Arcobotantes, Dutos & Piso de Grade (completando 100% dos 17 módulos!)
            var archAccents = new (string id, string asset, AureaNexoDistrict dist, float x, float y, float z, float yaw, float sc, bool solid)[]
            {
                ("Arch_Stairs_Citadel",        "arch_stairs_grand",          AureaNexoDistrict.CidadelaDoConclave,      0f,  4.45f, 108.5f, 180f, 1.15f, false),
                ("Arch_Stairs_Contracts",      "arch_stairs_grand",          AureaNexoDistrict.CamaraDosContratos,      0f,  2.45f,-109.0f,   0f, 1.10f, false),
                ("Arch_Ramp_Emporium",         "arch_ramp_gold_rail",        AureaNexoDistrict.DocasImperiaisBolsa,   116f,  1.45f,   0.0f, -90f, 0.90f, false),
                ("Arch_CrystalSteps_LyceumN",  "arch_floating_crystal_steps",AureaNexoDistrict.LiceuAstralArquivo,   -108f,  2.45f,  19.0f, 155f, 0.90f, false),
                ("Arch_CrystalSteps_Apoth",    "arch_floating_crystal_steps",AureaNexoDistrict.BoticaReliquiasCosmicas,-78f, 1.95f,  78.0f, 135f, 0.90f, false),
                ("Arch_Buttress_Citadel_W",    "arch_flying_buttress",       AureaNexoDistrict.CidadelaDoConclave,    -20f,  4.5f,  134.0f,  90f, 1.10f, true),
                ("Arch_Buttress_Citadel_E",    "arch_flying_buttress",       AureaNexoDistrict.CidadelaDoConclave,     20f,  4.5f,  134.0f, -90f, 1.10f, true),
                // Bastiões Norte reposicionados para dentro do raio do terraço da Cidadela (R=38.5m)
                // eliminando a penetração OBB (-2.38m) com Bld_Quarter_02_SubL / Bld_Quarter_01_SubR.
                ("Arch_Wall_Bastion_N1",       "arch_wall_straight",         AureaNexoDistrict.CidadelaDoConclave,    -24.0f,4.5f,  145.0f,  135f, 1.00f, true),
                ("Arch_Wall_Bastion_N2",       "arch_wall_straight",         AureaNexoDistrict.CidadelaDoConclave,     24.0f,4.5f,  145.0f, -135f, 1.00f, true),
                ("Arch_Wall_Corner_SW",        "arch_wall_corner",           AureaNexoDistrict.TavernaTermasImperiais,-108f, 2.0f,  -78.0f,  45f, 1.00f, true),
                ("Arch_Wall_Corner_NE",        "arch_wall_corner",           AureaNexoDistrict.BancoCofreQuantico,    108f,  2.0f,   78.0f,-135f, 1.00f, true),
                ("Arch_Wall_Bay_Contracts_W",  "arch_wall_bay_window",       AureaNexoDistrict.CamaraDosContratos,    -24f,  2.5f, -128.0f,  25f, 1.00f, true),
                ("Arch_Wall_Bay_Contracts_E",  "arch_wall_bay_window",       AureaNexoDistrict.CamaraDosContratos,     24f,  2.5f, -128.0f, -25f, 1.00f, true),
                ("Arch_Duct_Pipes_Forge_01",   "arch_duct_pipes_wall",       AureaNexoDistrict.ForjaEstaleiroAether,   76f,  2.0f, -104.0f,  45f, 1.00f, true),
                ("Arch_Duct_Pipes_Forge_02",   "arch_duct_pipes_wall",       AureaNexoDistrict.ForjaEstaleiroAether,  104f,  2.0f,  -76.0f, -45f, 1.00f, true),
                ("Arch_Duct_Outfall_Docks_N",  "arch_duct_outfall_wall",     AureaNexoDistrict.DocasImperiaisBolsa,   138f,  1.5f,   32.0f, 180f, 1.00f, true),
                ("Arch_Duct_Outfall_Docks_S",  "arch_duct_outfall_wall",     AureaNexoDistrict.DocasImperiaisBolsa,   138f,  1.5f,  -32.0f,   0f, 1.00f, true),
                ("Arch_Sidewalk_Corner_E1",    "arch_floor_corner_sidewalk", AureaNexoDistrict.DocasImperiaisBolsa,   126f,  1.45f,  26.0f,   0f, 1.00f, false),
                ("Arch_Sidewalk_Corner_E2",    "arch_floor_corner_sidewalk", AureaNexoDistrict.DocasImperiaisBolsa,   126f,  1.45f, -26.0f,  90f, 1.00f, false),
                ("Arch_BridgeGrate_East",      "arch_floor_bridge_grate",    AureaNexoDistrict.DocasImperiaisBolsa,   148f,  1.45f,   0.0f,   0f, 1.00f, false),
            };
            foreach (var a in archAccents)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = a.id,
                    AssetFileName = a.asset,
                    SubFolder = "Architecture",
                    Category = AureaNexoAssetCategory.Architecture,
                    District = a.dist,
                    PosX = a.x, PosY = a.y, PosZ = a.z, YawDegrees = a.yaw, Scale = a.sc,
                    ExpectedSizeX = 8f, ExpectedSizeY = 5f, ExpectedSizeZ = 4f,
                    SolidCollider = a.solid,
                    DisplayNamePt = "Módulo Arquitetônico Imperial",
                    DisplayNameEn = "Imperial Architectural Module"
                });
            }

            // =========================================================================
            // 5. NAVES ESPACIAIS NAS DOCAS LESTE & PATRULHA ORBITAL (2 modelos reais)
            //    (Interação de embarque nos portais Door_Dock_* para 100% VisualGuard!)
            // =========================================================================
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Docked_Frigate_Center",
                AssetFileName = "ship_imperial_merchant_frigate",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 182f, PosY = 2.2f, PosZ = 0f, YawDegrees = 90f, Scale = 1.0f,
                ExpectedSizeX = 16f, ExpectedSizeY = 12f, ExpectedSizeZ = 34f,
                SolidCollider = true,
                DisplayNamePt = "Fragata Mercante Imperial · Píer Central",
                DisplayNameEn = "Imperial Merchant Frigate · Central Pier"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Docked_Frigate_North",
                AssetFileName = "ship_imperial_merchant_frigate",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 182f, PosY = 2.2f, PosZ = 22f, YawDegrees = 90f, Scale = 0.90f,
                ExpectedSizeX = 15f, ExpectedSizeY = 11f, ExpectedSizeZ = 30f,
                SolidCollider = true,
                DisplayNamePt = "Fragata do Estaleiro · Píer Norte",
                DisplayNameEn = "Shipyard Frigate · North Pier"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Docked_Shuttle_South",
                AssetFileName = "ship_imperial_cargo_freighter",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 174f, PosY = 2.0f, PosZ = -22f, YawDegrees = 90f, Scale = 1.0f,
                ExpectedSizeX = 12f, ExpectedSizeY = 8f, ExpectedSizeZ = 18f,
                SolidCollider = true,
                DisplayNamePt = "Interceptadora de Transporte · Píer Sul",
                DisplayNameEn = "ANU Shuttle Interceptor · South Pier"
            });
            // 2 Fragatas em Patrulha Alta acima dos Anéis Orbitais (movimento suave contínuo!)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Patrol_Frigate_Orbit1",
                AssetFileName = "ship_imperial_merchant_frigate",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.AnelPerimetral,
                PosX = 0f, PosY = 48f, PosZ = 225f, YawDegrees = 90f, Scale = 0.95f,
                ExpectedSizeX = 16f, ExpectedSizeY = 12f, ExpectedSizeZ = 34f,
                SolidCollider = false,
                MotionKind = AureaNexoAmbientMotionKind.HoverOrbitVehicle,
                MotionOrbitRadius = 225f, MotionSpeed = 0.055f, MotionPhaseOffset = 0.0f,
                DisplayNamePt = "Fragata Mercante em Aproximação",
                DisplayNameEn = "Approaching Merchant Frigate"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Patrol_Interceptor_Orbit2",
                AssetFileName = "ship_imperial_cargo_freighter",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.AnelPerimetral,
                PosX = 0f, PosY = 36f, PosZ = -215f, YawDegrees = -90f, Scale = 0.90f,
                ExpectedSizeX = 12f, ExpectedSizeY = 8f, ExpectedSizeZ = 18f,
                SolidCollider = false,
                MotionKind = AureaNexoAmbientMotionKind.HoverOrbitVehicle,
                MotionOrbitRadius = 215f, MotionSpeed = -0.09f, MotionPhaseOffset = 3.14f,
                DisplayNamePt = "Nave de Patrulha Orbital",
                DisplayNameEn = "Orbital Patrol Interceptor"
            });

            // =========================================================================
            // 6. VEÍCULOS IMPERIAIS HOVER (CIRCULANDO NA AVENIDA CIRCULAR + ESTACIONADOS!)
            // =========================================================================
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Veh_Cruiser_Gondola_01",
                AssetFileName = "vehicle_diplomatic_gondola",
                SubFolder = "Vehicles",
                Category = AureaNexoAssetCategory.Vehicle,
                District = AureaNexoDistrict.AnelPerimetral,
                PosX = 172f, PosY = 5.4f, PosZ = 0f, YawDegrees = 0f, Scale = 1.0f,
                ExpectedSizeX = 3.5f, ExpectedSizeY = 2.4f, ExpectedSizeZ = 6.2f,
                SolidCollider = false,
                MotionKind = AureaNexoAmbientMotionKind.HoverOrbitVehicle,
                MotionOrbitRadius = 172f, MotionSpeed = 0.14f, MotionPhaseOffset = 0.4f,
                DisplayNamePt = "Gôndola Diplomática em Trânsito",
                DisplayNameEn = "Diplomatic Hover Gondola"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Veh_Cruiser_Gondola_02",
                AssetFileName = "vehicle_diplomatic_gondola",
                SubFolder = "Vehicles",
                Category = AureaNexoAssetCategory.Vehicle,
                District = AureaNexoDistrict.AnelPerimetral,
                PosX = -172f, PosY = 5.4f, PosZ = 0f, YawDegrees = 180f, Scale = 1.0f,
                ExpectedSizeX = 3.5f, ExpectedSizeY = 2.4f, ExpectedSizeZ = 6.2f,
                SolidCollider = false,
                MotionKind = AureaNexoAmbientMotionKind.HoverOrbitVehicle,
                MotionOrbitRadius = 172f, MotionSpeed = 0.14f, MotionPhaseOffset = 3.54f,
                DisplayNamePt = "Gôndola Diplomática em Trânsito",
                DisplayNameEn = "Diplomatic Hover Gondola"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Veh_Cruiser_Transit_01",
                AssetFileName = "vehicle_imperial_transit_shuttle",
                SubFolder = "Vehicles",
                Category = AureaNexoAssetCategory.Vehicle,
                District = AureaNexoDistrict.AnelPerimetral,
                PosX = 0f, PosY = 6.8f, PosZ = 172f, YawDegrees = 90f, Scale = 1.0f,
                ExpectedSizeX = 5.4f, ExpectedSizeY = 3.6f, ExpectedSizeZ = 9.0f,
                SolidCollider = false,
                MotionKind = AureaNexoAmbientMotionKind.HoverOrbitVehicle,
                MotionOrbitRadius = 172f, MotionSpeed = -0.11f, MotionPhaseOffset = 1.6f,
                DisplayNamePt = "Transporte Coletivo Orbital",
                DisplayNameEn = "Imperial Hover Transit Shuttle"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Veh_Cruiser_Transit_02",
                AssetFileName = "vehicle_imperial_transit_shuttle",
                SubFolder = "Vehicles",
                Category = AureaNexoAssetCategory.Vehicle,
                District = AureaNexoDistrict.AnelPerimetral,
                PosX = 0f, PosY = 6.8f, PosZ = -172f, YawDegrees = -90f, Scale = 1.0f,
                ExpectedSizeX = 5.4f, ExpectedSizeY = 3.6f, ExpectedSizeZ = 9.0f,
                SolidCollider = false,
                MotionKind = AureaNexoAmbientMotionKind.HoverOrbitVehicle,
                MotionOrbitRadius = 172f, MotionSpeed = -0.11f, MotionPhaseOffset = 4.74f,
                DisplayNamePt = "Transporte Coletivo Orbital",
                DisplayNameEn = "Imperial Hover Transit Shuttle"
            });
            // Veículos estacionados nas Docas, Forja & Conclave
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Veh_Parked_Hauler_Docks",
                AssetFileName = "vehicle_crystal_cargo_hauler",
                SubFolder = "Vehicles",
                Category = AureaNexoAssetCategory.Vehicle,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 144f, PosY = 1.65f, PosZ = 12f, YawDegrees = -70f, Scale = 1.0f,
                ExpectedSizeX = 4.0f, ExpectedSizeY = 3.1f, ExpectedSizeZ = 7.4f,
                SolidCollider = true,
                DisplayNamePt = "Veículo Blindado de Carga Cristalina",
                DisplayNameEn = "Armored Crystal Cargo Hauler"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Veh_Parked_Hauler_Forge",
                AssetFileName = "vehicle_crystal_cargo_hauler",
                SubFolder = "Vehicles",
                Category = AureaNexoAssetCategory.Vehicle,
                District = AureaNexoDistrict.ForjaEstaleiroAether,
                PosX = 72f, PosY = 2.15f, PosZ = -88f, YawDegrees = 35f, Scale = 1.0f,
                ExpectedSizeX = 4.0f, ExpectedSizeY = 3.1f, ExpectedSizeZ = 7.4f,
                SolidCollider = true,
                DisplayNamePt = "Transportador de Minérios da Forja",
                DisplayNameEn = "Forge Ore Cargo Hauler"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Veh_Parked_Gondola_Conclave",
                AssetFileName = "vehicle_diplomatic_gondola",
                SubFolder = "Vehicles",
                Category = AureaNexoAssetCategory.Vehicle,
                District = AureaNexoDistrict.CidadelaDoConclave,
                PosX = 20f, PosY = 4.8f, PosZ = 104f, YawDegrees = -135f, Scale = 1.0f,
                ExpectedSizeX = 3.5f, ExpectedSizeY = 2.4f, ExpectedSizeZ = 6.2f,
                SolidCollider = true,
                DisplayNamePt = "Gôndola Oficial do Chanceler",
                DisplayNameEn = "Chancellor's Diplomatic Gondola"
            });

            // =========================================================================
            // 7. TECNOLOGIAS & MONUMENTOS INTERATIVOS (TODOS OS 7 MODELOS REAIS!)
            // =========================================================================

            // 1) FONTE CENTRAL DE CRISTAL & ASTROLÁBIO DO SOBERANO (Centro da Estrela!)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Sovereign_Astrolabe",
                AssetFileName = "tech_sovereign_astrolabe_monument",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.AtrioDoSoberano,
                PosX = 0f, PosY = 0.55f, PosZ = 0f, YawDegrees = 0f, Scale = 1.0f,
                ExpectedSizeX = 11.5f, ExpectedSizeY = 16.5f, ExpectedSizeZ = 11.5f,
                SolidCollider = false,
                AmbientSpinDegPerSec = 5.5f,
                StationKind = AureaNexoStationKind.AstrolabeFastTravel,
                InteractRadiusMeters = 12.2f,
                DisplayNamePt = "Fonte & Astrolábio do Soberano · Viagem Rápida & Vista Cósmica [V]",
                DisplayNameEn = "Sovereign Crystal Fountain & Astrolabe · Fast Travel [V]"
            });

            // 2) DISCO DE CHECKPOINT / COFRE DE SAVE DE ÁUREA-NEXO (logo ao sul da Fonte!)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_AureaNexo_Checkpoint_Disc",
                AssetFileName = "tech_astral_fast_travel_beacon",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.AtrioDoSoberano,
                PosX = 0f, PosY = 0.0f, PosZ = -17.5f, YawDegrees = 0f, Scale = 0.85f,
                ExpectedSizeX = 3.8f, ExpectedSizeY = 1.8f, ExpectedSizeZ = 3.8f,
                SolidCollider = false,
                AmbientSpinDegPerSec = 10f,
                StationKind = AureaNexoStationKind.CheckpointSaveVault,
                InteractRadiusMeters = 4.6f,
                DisplayNamePt = "Disco de Checkpoint de Áurea-Nexo · Salvar / Carregar",
                DisplayNameEn = "Áurea-Nexo Checkpoint Disc · Save / Load"
            });

            // 3) ESFERA CELESTE DO LICEU ASTRAL (Centro Oeste)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Lyceum_Celestial_Sphere",
                AssetFileName = "tech_lyceum_celestial_armillary_sphere",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -118f, PosY = 3.05f, PosZ = 0f, YawDegrees = 0f, Scale = 1.0f,
                ExpectedSizeX = 6.5f, ExpectedSizeY = 9.5f, ExpectedSizeZ = 6.5f,
                SolidCollider = false,
                AmbientSpinDegPerSec = -14f,
                StationKind = AureaNexoStationKind.AstralLyceumCodex,
                InteractRadiusMeters = 10.2f,
                DisplayNamePt = "Esfera Celeste do Liceu · Arquivo Vivo & Pesquisa Cósmica",
                DisplayNameEn = "Lyceum Celestial Sphere · Living Archive & Research"
            });

            // 4) 2 TELESCÓPIOS ASTRAIS NA VARANDA DO OBSERVATÓRIO OESTE
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Observatory_Telescope_N",
                AssetFileName = "tech_astral_brass_telescope",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -165f, PosY = 2.5f, PosZ = 6.5f, YawDegrees = -82f, Scale = 1.0f,
                ExpectedSizeX = 2.1f, ExpectedSizeY = 3.6f, ExpectedSizeZ = 3.6f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.CosmicObservatoryView,
                InteractRadiusMeters = 5.5f,
                DisplayNamePt = "Telescópio Astral · Abrir Vista Cósmica Orbital",
                DisplayNameEn = "Astral Telescope · Open Cosmic Orbital View"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Observatory_Telescope_S",
                AssetFileName = "tech_astral_brass_telescope",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -165f, PosY = 2.5f, PosZ = -6.5f, YawDegrees = -98f, Scale = 1.0f,
                ExpectedSizeX = 2.1f, ExpectedSizeY = 3.6f, ExpectedSizeZ = 3.6f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.CosmicObservatoryView,
                InteractRadiusMeters = 5.5f,
                DisplayNamePt = "Telescópio Astral · Abrir Vista Cósmica Orbital",
                DisplayNameEn = "Astral Telescope · Open Cosmic Orbital View"
            });

            // 5) CONSOLES HOLOGRÁFICOS DA BOLSA PRISMÁTICA & BANCO QUÂNTICO (ORNAMENTAIS; SERVIÇOS NO INTERIOR)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Exchange_HoloTicker_Main",
                AssetFileName = "tech_prismatic_exchange_holo_pillar",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 126f, PosY = 1.5f, PosZ = 0f, YawDegrees = -90f, Scale = 1.15f,
                ExpectedSizeX = 2.8f, ExpectedSizeY = 2.8f, ExpectedSizeZ = 2.0f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.None,
                InteractRadiusMeters = 0f,
                DisplayNamePt = "Painel Holográfico da Bolsa Prismática (Vitrine)",
                DisplayNameEn = "Prismatic Exchange Holo Display (Showcase)",
                RoleNotePt = "Vitrine ornamental; negocie com o Mestre-Corretor Valen dentro da Bolsa Prismática."
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Exchange_HoloTicker_N",
                AssetFileName = "tech_prismatic_exchange_holo_pillar",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 124f, PosY = 1.5f, PosZ = 14f, YawDegrees = -90f, Scale = 1.0f,
                ExpectedSizeX = 2.4f, ExpectedSizeY = 2.4f, ExpectedSizeZ = 1.8f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.None,
                InteractRadiusMeters = 0f,
                DisplayNamePt = "Painel Holográfico da Bolsa Prismática",
                DisplayNameEn = "Prismatic Exchange Holo Display",
                RoleNotePt = "Vitrine ornamental; negocie dentro da Bolsa Prismática."
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Bank_HoloConsole_NE",
                AssetFileName = "tech_quantum_vault_terminal",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.BancoCofreQuantico,
                PosX = 81.5f, PosY = 2.0f, PosZ = 66.5f, YawDegrees = -135f, Scale = 1.0f,
                ExpectedSizeX = 2.14f, ExpectedSizeY = 2.54f, ExpectedSizeZ = 1.45f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.None,
                InteractRadiusMeters = 0f,
                DisplayNamePt = "Painel Ornamental do Banco Quântico",
                DisplayNameEn = "Quantum Bank Ornamental Display",
                RoleNotePt = "Vitrine ornamental; faça câmbio com o Magister Orion dentro do Banco Quântico."
            });

            // 6) CONTÊINERES BLINDADOS & COFRES DE CRISTAL (Docas + Banco Quântico + Forja)
            var cratePos = new (float x, float y, float z, float yaw, AureaNexoDistrict d)[]
            {
                (142f, 1.5f,  22f,   0f, AureaNexoDistrict.DocasImperiaisBolsa),
                (148f, 1.5f,  19f,  15f, AureaNexoDistrict.DocasImperiaisBolsa),
                (142f, 1.5f, -22f,   0f, AureaNexoDistrict.DocasImperiaisBolsa),
                (148f, 1.5f, -19f, -15f, AureaNexoDistrict.DocasImperiaisBolsa),
                ( 92f, 2.0f,  74f,-135f, AureaNexoDistrict.BancoCofreQuantico),
                ( 74f, 2.0f, -92f, -45f, AureaNexoDistrict.ForjaEstaleiroAether),
            };
            for (int i = 0; i < cratePos.Length; i++)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Tech_CrystalContainer_{i + 1:00}",
                    AssetFileName = "tech_crystal_energy_cargo_container",
                    SubFolder = "Tech",
                    Category = AureaNexoAssetCategory.Tech,
                    District = cratePos[i].d,
                    PosX = cratePos[i].x, PosY = cratePos[i].y, PosZ = cratePos[i].z, YawDegrees = cratePos[i].yaw,
                    ExpectedSizeX = 3.6f, ExpectedSizeY = 3.0f, ExpectedSizeZ = 2.7f,
                    SolidCollider = true,
                    DisplayNamePt = "Cofre Blindado de Cristal Energético",
                    DisplayNameEn = "Armored Crystal Energy Vault"
                });
            }

            // 7) BACIAS DE VIDÊNCIA ASTRAL / BANCADAS DE ESTUDO (Liceu & Botica)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Lyceum_ResearchDesk_N",
                AssetFileName = "tech_lyceum_holographic_study_desk",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -108f, PosY = 2.5f, PosZ = 10f, YawDegrees = 145f,
                ExpectedSizeX = 2.2f, ExpectedSizeY = 2.1f, ExpectedSizeZ = 2.2f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.AstralLyceumCodex,
                InteractRadiusMeters = 4.5f,
                DisplayNamePt = "Bacia de Vidência Astral · Liceu",
                DisplayNameEn = "Astral Scrying Basin · Lyceum"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Lyceum_ResearchDesk_S",
                AssetFileName = "tech_lyceum_holographic_study_desk",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -108f, PosY = 2.5f, PosZ = -10f, YawDegrees = 35f,
                ExpectedSizeX = 2.2f, ExpectedSizeY = 2.1f, ExpectedSizeZ = 2.2f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.AstralLyceumCodex,
                InteractRadiusMeters = 4.5f,
                DisplayNamePt = "Bacia de Vidência Astral · Liceu",
                DisplayNameEn = "Astral Scrying Basin · Lyceum"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Apothecary_AlchemyBasin",
                AssetFileName = "tech_apothecary_aether_cauldron",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.BoticaReliquiasCosmicas,
                PosX = -96.5f, PosY = 2.0f, PosZ = 70.5f, YawDegrees = 135f, Scale = 1.0f,
                ExpectedSizeX = 2.02f, ExpectedSizeY = 2.31f, ExpectedSizeZ = 2.12f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.None,
                InteractRadiusMeters = 0f,
                DisplayNamePt = "Caldeirão Ornamental da Botica Cósmica",
                DisplayNameEn = "Cosmic Apothecary Ornamental Basin",
                RoleNotePt = "Peça ornamental; compre poções e elixires com a Alquimista Lyria dentro da Botica Cósmica."
            });

            // 8) 8 PLATAFORMAS DE TELETRANSPORTE ASTRAL (1 EM CADA DISTRITO DA ESTRELA!)
            var wpDefs = new (string id, AureaNexoDistrict d, float x, float y, float z)[]
            {
                ("Tech_Waypoint_North", AureaNexoDistrict.CidadelaDoConclave,      -11f, 4.5f,  96f),
                ("Tech_Waypoint_East",  AureaNexoDistrict.DocasImperiaisBolsa,      96f, 1.5f, -12f),
                ("Tech_Waypoint_West",  AureaNexoDistrict.LiceuAstralArquivo,      -96f, 2.5f,  12f),
                ("Tech_Waypoint_South", AureaNexoDistrict.CamaraDosContratos,       11f, 2.5f, -96f),
                ("Tech_Waypoint_NE",    AureaNexoDistrict.BancoCofreQuantico,       69f, 2.0f,  79f),
                ("Tech_Waypoint_NW",    AureaNexoDistrict.BoticaReliquiasCosmicas, -79f, 2.0f,  69f),
                ("Tech_Waypoint_SW",    AureaNexoDistrict.TavernaTermasImperiais,  -69f, 2.0f, -79f),
                ("Tech_Waypoint_SE",    AureaNexoDistrict.ForjaEstaleiroAether,     79f, 2.0f, -69f),
            };
            foreach (var w in wpDefs)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = w.id,
                    AssetFileName = "tech_astral_fast_travel_beacon",
                    SubFolder = "Tech",
                    Category = AureaNexoAssetCategory.Tech,
                    District = w.d,
                    PosX = w.x, PosY = w.y, PosZ = w.z, YawDegrees = 0f,
                    ExpectedSizeX = 4.6f, ExpectedSizeY = 2.2f, ExpectedSizeZ = 4.6f,
                    SolidCollider = false,
                    AmbientSpinDegPerSec = 18f,
                    StationKind = AureaNexoStationKind.AstrolabeFastTravel,
                    InteractRadiusMeters = 5.0f,
                    DisplayNamePt = "Plataforma Astral · Teletransporte entre os 9 Distritos",
                    DisplayNameEn = "Astral Pad · Fast Travel Across All 9 Districts"
                });
            }

            // =========================================================================
            // 8. NPCs 3D REAIS EXTERIORES (2 guardiões/guias da Praça da Estrela;
            //    os 12 mercadores/oficiais de prédios vivem em GetInteriorHostNpcSpecs())
            // =========================================================================
            s.AddRange(BuildExteriorPlazaNpcSpecs());

            // =========================================================================
            // 9. FAUNA CÓSMICA ANIMADA (ARRAIAS-DO-ÉTER, CARPAS & CORUJAS-DE-PRISMA!)
            // =========================================================================
            // 4 Arraias-do-Éter planando majestosamente sobre a Estrela Central e os Distritos!
            for (int i = 0; i < 4; i++)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Fauna_EtherManta_{i:00}",
                    AssetFileName = "fauna_ether_manta_ray",
                    SubFolder = "Fauna",
                    Category = AureaNexoAssetCategory.Fauna,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = 0f, PosY = 26f + i * 5.5f, PosZ = 0f, YawDegrees = i * 90f, Scale = 1.0f + (i % 2) * 0.25f,
                    ExpectedSizeX = 8.5f, ExpectedSizeY = 4.2f, ExpectedSizeZ = 9.0f,
                    SolidCollider = false,
                    MotionKind = AureaNexoAmbientMotionKind.GlideSkyManta,
                    MotionOrbitRadius = 48f + i * 24f,
                    MotionSpeed = (i % 2 == 0 ? 0.16f : -0.13f),
                    MotionPhaseOffset = i * 1.57f,
                    DisplayNamePt = "Arraia-do-Éter Celeste",
                    DisplayNameEn = "Celestial Ether Manta Ray"
                });
            }
            // 8 Carpas Cósmicas Bioluminescentes nadando no fosso interno de cristal e na fonte central!
            for (int i = 0; i < 8; i++)
            {
                bool inFountain = i < 2;
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Fauna_CosmicKoi_{i:00}",
                    AssetFileName = "fauna_cosmic_koi_carp",
                    SubFolder = "Fauna",
                    Category = AureaNexoAssetCategory.Fauna,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = 0f, PosY = inFountain ? 0.35f : -1.05f, PosZ = 0f, YawDegrees = i * 45f,
                    Scale = inFountain ? 0.55f : 1.15f,
                    ExpectedSizeX = 1.6f, ExpectedSizeY = 1.6f, ExpectedSizeZ = 2.4f,
                    SolidCollider = false,
                    MotionKind = AureaNexoAmbientMotionKind.SwimCanalKoi,
                    MotionOrbitRadius = inFountain ? 5.6f : (43.5f + (i % 3) * 3.2f),
                    MotionSpeed = inFountain ? 0.48f : (i % 2 == 0 ? 0.19f : -0.17f),
                    MotionPhaseOffset = i * 0.785f,
                    DisplayNamePt = "Carpa Cósmica Bioluminescente",
                    DisplayNameEn = "Bioluminescent Cosmic Koi"
                });
            }
            // 4 Corujas-de-Prisma Imperiais circulando o Liceu Astral, Conclave e Praça da Estrela!
            var owlCenters = new (float cx, float cy, float cz, float rad, float spd, float ph)[]
            {
                (-118f, 18f,   0f, 24f,  0.38f, 0.0f),
                (-118f, 23f,   0f, 34f, -0.30f, 2.2f),
                (   0f, 22f, 118f, 28f,  0.34f, 1.1f),
                (   0f, 17f,   0f, 30f, -0.36f, 4.1f),
            };
            for (int i = 0; i < owlCenters.Length; i++)
            {
                var oc = owlCenters[i];
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Fauna_PrismOwl_{i:00}",
                    AssetFileName = "fauna_prism_imperial_owl",
                    SubFolder = "Fauna",
                    Category = AureaNexoAssetCategory.Fauna,
                    District = AureaNexoDistrict.LiceuAstralArquivo,
                    PosX = oc.cx, PosY = oc.cy, PosZ = oc.cz, YawDegrees = 0f, Scale = 0.85f,
                    ExpectedSizeX = 3.2f, ExpectedSizeY = 1.5f, ExpectedSizeZ = 1.6f,
                    SolidCollider = false,
                    MotionKind = AureaNexoAmbientMotionKind.CirclePrismOwl,
                    MotionOrbitRadius = oc.rad, MotionSpeed = oc.spd, MotionPhaseOffset = oc.ph,
                    DisplayNamePt = "Coruja-de-Prisma Imperial",
                    DisplayNameEn = "Imperial Prism Owl"
                });
            }

            // =========================================================================
            // 10. PROPS & CENOGRAFIA URBANA AAA (TODOS OS 11 PROPS REAIS DO PACK!)
            // =========================================================================

            // 8 Obeliscos Estabilizadores de Cristal no Anel Perimetral (R = 184m, 22.5 + k*45)
            for (int k = 0; k < 8; k++)
            {
                float deg = 22.5f + k * 45f;
                float rad = deg * Deg2Rad;
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_Perimeter_Obelisk_{k:00}",
                    AssetFileName = "prop_floating_cyan_crystal_obelisk",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 184f * (float)Math.Cos(rad), PosY = 4.3f, PosZ = 184f * (float)Math.Sin(rad),
                    YawDegrees = -deg, Scale = 1.0f,
                    ExpectedSizeX = 14f, ExpectedSizeY = 28f, ExpectedSizeZ = 14f,
                    SolidCollider = false,
                    AmbientSpinDegPerSec = (k % 2 == 0) ? 7f : -7f,
                    DisplayNamePt = "Obelisco Estabilizador de Cristal",
                    DisplayNameEn = "Crystal Stabilizer Obelisk"
                });
            }

            // 16 Postes Imperiais Lua-Crescente (8 na Praça Central + 8 no Anel Interno da Estrela!)
            for (int k = 0; k < 8; k++)
            {
                float deg = k * 45f + 22.5f;
                float rad = deg * Deg2Rad;
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_Plaza_Lamp_{k:00}",
                    AssetFileName = "prop_imperial_gold_street_lamp",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = 24.7f * (float)Math.Cos(rad), PosY = 0f, PosZ = 24.7f * (float)Math.Sin(rad),
                    YawDegrees = 90f - deg, Scale = 1.0f,
                    ExpectedSizeX = 1.2f, ExpectedSizeY = 5.2f, ExpectedSizeZ = 2.0f,
                    SolidCollider = true,
                    DisplayNamePt = "Poste Imperial Lunar",
                    DisplayNameEn = "Imperial Crescent Street Lamp"
                });
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_StarRing_Lamp_{k:00}",
                    AssetFileName = "prop_imperial_gold_street_lamp",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 165.5f * (float)Math.Cos(rad), PosY = 2.0f, PosZ = 165.5f * (float)Math.Sin(rad),
                    YawDegrees = 90f - deg + 180f, Scale = 1.05f,
                    ExpectedSizeX = 1.2f, ExpectedSizeY = 5.5f, ExpectedSizeZ = 2.0f,
                    SolidCollider = true,
                    DisplayNamePt = "Poste da Avenida Circular",
                    DisplayNameEn = "Circular Promenade Lamp"
                });
            }

            // 8 Placas de Sinalização Cristalina nos 8 Vales da Estrela + 8 Jardineiras de Flora Cristalina
            for (int k = 0; k < 8; k++)
            {
                float deg = 22.5f + k * 45f;
                float rad = deg * Deg2Rad;
                float signX = 69f * (float)Math.Cos(rad);
                float signZ = 69f * (float)Math.Sin(rad);
                float signY = SampleWalkableFloorY(signX, signZ, out _);
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_StarSignpost_{k:00}",
                    AssetFileName = "prop_crystal_street_signpost",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = signX, PosY = signY, PosZ = signZ,
                    YawDegrees = -deg, Scale = 1.0f,
                    ExpectedSizeX = 2.4f, ExpectedSizeY = 3.8f, ExpectedSizeZ = 1.4f,
                    SolidCollider = true,
                    DisplayNamePt = "Sinalizador Estelar dos Distritos",
                    DisplayNameEn = "Star District Crystal Signpost"
                });
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_Plaza_Planter_{k:00}",
                    AssetFileName = "prop_crystal_flora_planter",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = 16.5f * (float)Math.Cos(rad), PosY = 0f, PosZ = 16.5f * (float)Math.Sin(rad),
                    YawDegrees = 90f - deg, Scale = 0.85f,
                    ExpectedSizeX = 3.6f, ExpectedSizeY = 2.2f, ExpectedSizeZ = 1.8f,
                    SolidCollider = true,
                    DisplayNamePt = "Jardineira de Flora Cristalina",
                    DisplayNameEn = "Crystal Flora Planter"
                });
            }

            // 4 Fontes Secundárias nos jardins laterais ornamentais dos 4 Distritos Diagonais (fora do eixo central da avenida!)
            var diagFountains = new (string id, AureaNexoDistrict d, float x, float z)[]
            {
                ("Prop_DistrictFountain_NE", AureaNexoDistrict.BancoCofreQuantico,       69.5f,  97.5f),
                ("Prop_DistrictFountain_NW", AureaNexoDistrict.BoticaReliquiasCosmicas, -69.5f,  97.5f),
                ("Prop_DistrictFountain_SW", AureaNexoDistrict.TavernaTermasImperiais,  -69.5f, -97.5f),
                ("Prop_DistrictFountain_SE", AureaNexoDistrict.ForjaEstaleiroAether,     62.0f, -79.0f),
            };
            foreach (var f in diagFountains)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = f.id,
                    AssetFileName = "prop_district_crystal_fountain",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = f.d,
                    PosX = f.x, PosY = 2.0f, PosZ = f.z, YawDegrees = 0f, Scale = 0.90f,
                    ExpectedSizeX = 6.2f, ExpectedSizeY = 4.2f, ExpectedSizeZ = 6.2f,
                    SolidCollider = true,
                    DisplayNamePt = "Fonte Cristalina do Distrito",
                    DisplayNameEn = "District Crystal Fountain"
                });
            }

            // 4 Estátuas Guardiãs Aladas flanqueando a Cidadela do Conclave & a Câmara dos Contratos
            var statues = new (string id, AureaNexoDistrict d, float x, float y, float z, float yaw)[]
            {
                ("Prop_GuardianStatue_Conclave_W", AureaNexoDistrict.CidadelaDoConclave, -12f, 4.5f,  106f, 170f),
                ("Prop_GuardianStatue_Conclave_E", AureaNexoDistrict.CidadelaDoConclave,  12f, 4.5f,  106f,-170f),
                ("Prop_GuardianStatue_Contracts_W",AureaNexoDistrict.CamaraDosContratos, -12f, 2.5f, -104f,  15f),
                ("Prop_GuardianStatue_Contracts_E",AureaNexoDistrict.CamaraDosContratos,  12f, 2.5f, -104f, -15f),
            };
            foreach (var st in statues)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = st.id,
                    AssetFileName = "prop_winged_guardian_statue",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = st.d,
                    PosX = st.x, PosY = st.y, PosZ = st.z, YawDegrees = st.yaw, Scale = 1.0f,
                    ExpectedSizeX = 4.6f, ExpectedSizeY = 6.8f, ExpectedSizeZ = 4.8f,
                    SolidCollider = true,
                    DisplayNamePt = "Estátua do Guardião Astral",
                    DisplayNameEn = "Winged Astral Guardian Statue"
                });
            }

            // Bancos Imperiais, Lanternas de Alquimia, Barreiras de Energia, Grades Douradas & Balaustradas (100% dos 11 props!)
            var urbanDressing = new (string id, string asset, AureaNexoDistrict d, float x, float y, float z, float yaw, bool solid)[]
            {
                ("Prop_Bench_Plaza_NW",       "prop_imperial_crystal_bench",  AureaNexoDistrict.AtrioDoSoberano,       -14f, 0.0f,  14f,  135f, true),
                ("Prop_Bench_Plaza_NE",       "prop_imperial_crystal_bench",  AureaNexoDistrict.AtrioDoSoberano,        14f, 0.0f,  14f, -135f, true),
                ("Prop_Bench_Plaza_SW",       "prop_imperial_crystal_bench",  AureaNexoDistrict.AtrioDoSoberano,       -14f, 0.0f, -14f,   45f, true),
                ("Prop_Bench_Plaza_SE",       "prop_imperial_crystal_bench",  AureaNexoDistrict.AtrioDoSoberano,        14f, 0.0f, -14f,  -45f, true),
                ("Prop_Lantern_Apoth_01",     "prop_crystal_lantern_cage",    AureaNexoDistrict.BoticaReliquiasCosmicas,-76f,2.0f,  84f,  135f, true),
                ("Prop_Lantern_Apoth_02",     "prop_crystal_lantern_cage",    AureaNexoDistrict.BoticaReliquiasCosmicas,-84f,2.0f,  76f,  135f, true),
                ("Prop_Lantern_Tavern_01",    "prop_crystal_lantern_cage",    AureaNexoDistrict.TavernaTermasImperiais,-76f, 2.0f, -84f,   45f, true),
                ("Prop_Lantern_Tavern_02",    "prop_crystal_lantern_cage",    AureaNexoDistrict.TavernaTermasImperiais,-84f, 2.0f, -76f,   45f, true),
                ("Prop_Barrier_Dock_N",       "prop_cyan_energy_barrier",     AureaNexoDistrict.DocasImperiaisBolsa,   154f, 1.5f,  12f,   90f, true),
                ("Prop_Barrier_Dock_S",       "prop_cyan_energy_barrier",     AureaNexoDistrict.DocasImperiaisBolsa,   154f, 1.5f, -12f,   90f, true),
                ("Prop_Barrier_Forge_01",     "prop_cyan_energy_barrier",     AureaNexoDistrict.ForjaEstaleiroAether,   88f, 2.0f, -70f,  -45f, true),
                ("Prop_EnergyGrate_Docks_01", "prop_energy_floor_grate",      AureaNexoDistrict.DocasImperiaisBolsa,   136f, 1.48f,  0f,    0f, false),
                ("Prop_EnergyGrate_Forge_01", "prop_energy_floor_grate",      AureaNexoDistrict.ForjaEstaleiroAether,   78f, 1.98f,-78f,   45f, false),
                ("Prop_EnergyGrate_Bank_01",  "prop_energy_floor_grate",      AureaNexoDistrict.BancoCofreQuantico,     78f, 1.98f, 78f,   45f, false),
                ("Prop_Balustrade_Obs_N",     "prop_crystal_gold_balustrade", AureaNexoDistrict.LiceuAstralArquivo,   -162f, 2.5f,  11.5f,  0f, true),
                ("Prop_Balustrade_Obs_S",     "prop_crystal_gold_balustrade", AureaNexoDistrict.LiceuAstralArquivo,   -162f, 2.5f, -11.5f,  0f, true),
                ("Prop_Balustrade_Citadel_W", "prop_crystal_gold_balustrade", AureaNexoDistrict.CidadelaDoConclave,    -18f, 4.5f,  94f,   18f, true),
                ("Prop_Balustrade_Citadel_E", "prop_crystal_gold_balustrade", AureaNexoDistrict.CidadelaDoConclave,     18f, 4.5f,  94f,  -18f, true),
            };
            foreach (var u in urbanDressing)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = u.id,
                    AssetFileName = u.asset,
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = u.d,
                    PosX = u.x, PosY = u.y, PosZ = u.z, YawDegrees = u.yaw, Scale = 1.0f,
                    ExpectedSizeX = 4.2f, ExpectedSizeY = 2.6f, ExpectedSizeZ = 2.2f,
                    SolidCollider = u.solid,
                    DisplayNamePt = "Ornamento Imperial de Áurea-Nexo",
                    DisplayNameEn = "Áurea-Nexo Imperial Ornament"
                });
            }

            return s;
        }

        /// <summary>
        /// Retorna os 12 NPCs mercadores e oficiais hospedados exclusivamente dentro dos prédios
        /// (Pocket Rooms de <see cref="AureaNexoInteriorCatalog"/>), nunca duplicados no exterior.
        /// </summary>
        public static List<AureaNexoAssetSlotSpec> GetInteriorHostNpcSpecs()
        {
            var defs = new (string id, string asset, AureaNexoDistrict d, float x, float y, float z, float yaw, AureaNexoStationKind kind, string pt, string en, string dlgPt, string dlgEn)[]
            {
                ("Npc_Chancellor_Conclave", "npc_aurea_chanceler_aurelius", AureaNexoDistrict.CidadelaDoConclave, 4.5f, 4.5f, 104f, 180f, AureaNexoStationKind.ConclaveDiplomacy,
                 "Chanceler Aurelius · Alto Conclave", "Chancellor Aurelius · High Conclave",
                 "Bem-vindo à capital estelar de Áurea-Nexo! Todas as 8 pontas da estrela ligam o Conclave aos distritos imperiais.",
                 "Welcome to the star capital of Áurea-Nexo! All 8 star points connect the Conclave to the imperial districts."),
                ("Npc_Clan_Herald", "npc_aurea_arauto_valerius", AureaNexoDistrict.CidadelaDoConclave, -15.5f, 4.5f, 114f, 120f, AureaNexoStationKind.ClanCitadelHall,
                 "Arauto Valerius · Chancelaria de Clãs", "Herald Valerius · Clan Chancellery",
                 "Organize seu Clã, reivindique territórios estelares e monitore o ranking das alianças galácticas.",
                 "Organize your Clan, claim star territories, and track the galactic alliance leaderboard."),
                ("Npc_MasterBroker_Exchange", "npc_aurea_corretor_valen", AureaNexoDistrict.DocasImperiaisBolsa, 118f, 1.5f, 6.5f, -110f, AureaNexoStationKind.PrismaticExchangeMarket,
                 "Mestre-Corretor Valen · Bolsa Prismática", "Master Broker Valen · Prismatic Exchange",
                 "Cristais de Aetherion em alta hoje! Entre no Grande Empório ou consulte nossas cotações em SOB.",
                 "Aetherion crystals are surging today! Step into the Grand Emporium or check our live SOB quotes."),
                ("Npc_DockAdmiral_Starport", "npc_aurea_almirante_kora", AureaNexoDistrict.DocasImperiaisBolsa, 152f, 1.5f, -5.5f, -80f, AureaNexoStationKind.ImperialDocksLaunchSpace,
                 "Almirante Kora · Docas Imperiais", "Admiral Kora · Imperial Docks",
                 "Anéis gravitacionais sincronizados. Use os portais nos píeres para decolar ao Espaço 3D, equipar sua nave ou voltar à Nave-Mãe.",
                 "Gravitational rings synchronized. Use the pier gates to launch into 3D Space, equip your ship, or return to the MotherShip."),
                ("Npc_Archivist_Lyceum", "npc_aurea_arquivista_selene", AureaNexoDistrict.LiceuAstralArquivo, -104f, 2.5f, 0f, 90f, AureaNexoStationKind.AstralLyceumCodex,
                 "Arquivista-Chefe Selene · Liceu Astral", "Chief Archivist Selene · Astral Lyceum",
                 "Cada constelação na Esfera Celeste registra os segredos de ANU. Suba à varanda Oeste para contemplar o cosmos.",
                 "Every constellation in the Celestial Sphere records ANU's secrets. Walk to the West balcony to gaze upon the cosmos."),
                ("Npc_Magistrate_Contracts", "npc_aurea_magistrada_lyra", AureaNexoDistrict.CamaraDosContratos, 5.5f, 2.5f, -112f, 0f, AureaNexoStationKind.ContractsBoard,
                 "Magistrada Lyra · Câmara dos Contratos", "Magistrate Lyra · Chamber of Contracts",
                 "Contratos imperiais selados em ouro e pagos em SOB vivo. Entre na Câmara para aceitar novas ordens!",
                 "Imperial contracts sealed in gold and paid in pure SOB. Enter the Chamber to accept new charters!"),
                ("Npc_Bank_Magister_NE", "npc_aurea_magister_orion", AureaNexoDistrict.BancoCofreQuantico, 78.5f, 2.0f, 79.5f, -135f, AureaNexoStationKind.QuantumBankExchange,
                 "Magister Orion · Banco Quântico", "Magister Orion · Quantum Bank",
                 "Converta Metais, Minerais, Matéria Orgânica e Pó de Estrela em SOB com lastro garantido pelo Conclave.",
                 "Exchange Metals, Minerals, Organic Matter, and Star Dust into SOB backed by the Conclave."),
                ("Npc_Apothecary_Alchemist_NW", "npc_aurea_alquimista_lyria", AureaNexoDistrict.BoticaReliquiasCosmicas, -79.5f, 2.0f, 78.5f, 135f, AureaNexoStationKind.CosmicApothecary,
                 "Alquimista Lyria · Botica Cósmica", "Alchemist Lyria · Cosmic Apothecary",
                 "Elixires supremos, Panacéia Estelar e bebidas raras destiladas com néctar de cristal ciano!",
                 "Supreme elixirs, Stellar Panacea, and rare cosmic drinks distilled with cyan crystal nectar!"),
                ("Npc_Tavern_Master_SW", "npc_aurea_mestre_cuca_thalor", AureaNexoDistrict.TavernaTermasImperiais, -78.5f, 2.0f, -79.5f, 45f, AureaNexoStationKind.ImperialTavernKitchen,
                 "Mestre-Cuca Thalor · Galé Imperial", "Master Chef Thalor · Imperial Galley",
                 "Prepare banquetes estelares na nossa Cozinha Cósmica ou descanse a equipe para restaurar 100% de HP e MP!",
                 "Cook stellar banquets in our Cosmic Kitchen or rest your squad to restore 100% HP and MP!"),
                ("Npc_Forge_Artificer_SE", "npc_aurea_artifice_solon", AureaNexoDistrict.ForjaEstaleiroAether, 79.5f, 2.0f, -78.5f, -45f, AureaNexoStationKind.ImperialForgeWorkshop,
                 "Artífice Solon · Forja Aether", "Artificer Solon · Aether Forge",
                 "A energia dos canais abastece nossas forjas! Aprimore armas, funda gemas ou desmonte equipamentos aqui.",
                 "Canal energy fuels our forges! Enhance weapons, fuse gems, or dismantle gear right here."),
                ("Npc_Plaza_Merchant_W", "npc_aurea_mercador_emporio", AureaNexoDistrict.AtrioDoSoberano, -17.5f, 0.0f, -12.0f, 55f, AureaNexoStationKind.GrandEmporiumShop,
                 "Mercador do Grande Empório", "Grand Emporium Merchant",
                 "Precisando de suprimentos rápidos? Posso abrir o catálogo do Grande Empório agora mesmo!",
                 "Need quick supplies? I can open the Grand Emporium catalog right away!"),
                ("Npc_Lyceum_Scholar_01", "npc_aurea_erudito_observatorio", AureaNexoDistrict.LiceuAstralArquivo, -114f, 3.05f, 20f, 180f, AureaNexoStationKind.NpcDialogue,
                 "Erudito do Arquivo Vivo", "Living Archive Scholar",
                 "As Corujas-de-Prisma sobrevoam o Liceu desde a fundação dos oito obeliscos estabilizadores.",
                 "The Prism Owls have soared above the Lyceum since the eight stabilizer obelisks were raised."),
            };

            var list = new List<AureaNexoAssetSlotSpec>(defs.Length);
            foreach (var n in defs)
                list.Add(BuildNpcSpec(n));
            return list;
        }

        /// <summary>
        /// Procura a especificação de um NPC pelo SlotId tanto nos NPCs exteriores
        /// (<see cref="GetCityAssetSlots"/>) quanto nos 12 anfitriões internos
        /// (<see cref="GetInteriorHostNpcSpecs"/>).
        /// </summary>
        public static AureaNexoAssetSlotSpec FindNpcSpecBySlotId(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return null;
            string key = slotId.Trim();

            var exterior = BuildExteriorPlazaNpcSpecs();
            for (int i = 0; i < exterior.Count; i++)
            {
                if (string.Equals(exterior[i].SlotId, key, StringComparison.OrdinalIgnoreCase))
                    return exterior[i];
            }

            var interior = GetInteriorHostNpcSpecs();
            for (int i = 0; i < interior.Count; i++)
            {
                if (string.Equals(interior[i].SlotId, key, StringComparison.OrdinalIgnoreCase))
                    return interior[i];
            }

            return null;
        }

        /// <summary>Indica se o SlotId pertence a um NPC exclusivo de interior de prédio.</summary>
        public static bool IsInteriorOnlyNpcSlot(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return false;
            string key = slotId.Trim();
            var interior = GetInteriorHostNpcSpecs();
            for (int i = 0; i < interior.Count; i++)
            {
                if (string.Equals(interior[i].SlotId, key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static List<AureaNexoAssetSlotSpec> BuildExteriorPlazaNpcSpecs()
        {
            var defs = new (string id, string asset, AureaNexoDistrict d, float x, float y, float z, float yaw, AureaNexoStationKind kind, string pt, string en, string dlgPt, string dlgEn)[]
            {
                ("Npc_Plaza_Guide_E", "npc_cosmic_imperial_scholar", AureaNexoDistrict.AtrioDoSoberano, 17.5f, 0.0f, -12.0f, -55f, AureaNexoStationKind.NpcDialogue,
                 "Cronista de Áurea-Nexo", "Chronicler of Áurea-Nexo",
                 "Pressione [V] para ver nossa cidade circular e as 8 avenidas em formato de estrela do alto do cosmos, ou [M] para viagem rápida!",
                 "Press [V] to admire our circular city and 8 star-shaped avenues from orbit, or [M] for fast travel!"),
                ("Npc_Plaza_Sentinel_N", "npc_citadel_sentinel", AureaNexoDistrict.AtrioDoSoberano, -7.5f, 0.0f, 22f, 180f, AureaNexoStationKind.NpcDialogue,
                 "Sentinela da Trégua Cósmica", "Cosmic Truce Sentinel",
                 "Áurea-Nexo é santuário de paz orbital. Explore livremente os 9 distritos e a grande avenida circular!",
                 "Áurea-Nexo is a sanctuary of orbital peace. Freely explore all 9 districts and the grand circular avenue!"),
            };

            var list = new List<AureaNexoAssetSlotSpec>(defs.Length);
            foreach (var n in defs)
                list.Add(BuildNpcSpec(n));
            return list;
        }

        private static AureaNexoAssetSlotSpec BuildNpcSpec(
            (string id, string asset, AureaNexoDistrict d, float x, float y, float z, float yaw, AureaNexoStationKind kind, string pt, string en, string dlgPt, string dlgEn) n)
        {
            bool isSentinel = n.asset == "npc_citadel_sentinel";
            return new AureaNexoAssetSlotSpec
            {
                SlotId = n.id,
                AssetFileName = n.asset,
                SubFolder = "NPCs",
                Category = AureaNexoAssetCategory.Npc,
                District = n.d,
                PosX = n.x, PosY = n.y, PosZ = n.z, YawDegrees = n.yaw,
                ExpectedSizeX = isSentinel ? 1.14f : 0.9f,
                ExpectedSizeY = isSentinel ? 2.24f : 1.88f,
                ExpectedSizeZ = 0.9f,
                SolidCollider = false,
                StationKind = n.kind,
                InteractRadiusMeters = 4.2f,
                DisplayNamePt = n.pt,
                DisplayNameEn = n.en,
                NpcDialoguePt = n.dlgPt,
                NpcDialogueEn = n.dlgEn
            };
        }

        private static bool PointOnSegment(float px, float pz, float ax, float az, float bx, float bz, float halfWidth, out float t)
        {
            float dx = bx - ax;
            float dz = bz - az;
            float lenSq = dx * dx + dz * dz;
            if (lenSq < 1e-4f) { t = 0f; return false; }
            t = ((px - ax) * dx + (pz - az) * dz) / lenSq;
            if (t < -0.02f || t > 1.02f) return false;
            t = Clamp01(t);
            float cx = ax + dx * t;
            float cz = az + dz * t;
            float ex = px - cx;
            float ez = pz - cz;
            return (ex * ex + ez * ez) <= (halfWidth * halfWidth);
        }

        private static float Dist2(float x1, float z1, float x2, float z2)
        {
            float dx = x1 - x2;
            float dz = z1 - z2;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
