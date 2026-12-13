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
        AnelPerimetral = 5
    }

    public enum AureaNexoAssetCategory
    {
        MacroOrbital = 0,
        Building = 1,
        Ship = 2,
        Tech = 3,
        Npc = 4,
        Prop = 5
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
        ReturnMotherShip = 10
    }

    /// <summary>
    /// Especificação completa de um Slot 3D Plug-and-Play em Áurea-Nexo.
    /// Basta salvar o arquivo <c>.fbx</c> ou <c>.glb</c> com o nome <see cref="AssetFileName"/> dentro de
    /// <c>Game/Assets/Resources/Models/AureaNexo/{SubFolder}/</c> que o jogo troca automaticamente o proxy
    /// pelo seu modelo 3D real em tempo de execução e no Editor!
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
    /// Planta oficial, geometria caminhável, coordenadas de distritos e catálogo completo de Slots 3D Drop-In
    /// da Cidade Orbital Capital <b>Áurea-Nexo</b> (Vista Cósmica + Mundo Básico Jogável 1:1).
    /// 100% C# puro (zero <c>UnityEngine</c>), sincronizado milimetricamente com
    /// <c>BlenderSource/Scripts/build_aurea_nexo_world.py</c>.
    /// </summary>
    public static class AureaNexoWorldData
    {
        public const string SceneName = "Scene_AureaNexo";
        public const string ScenePath = "Assets/Scenes/Scene_AureaNexo.unity";
        public const string HubBodyId = "hub_aurea_nexo";
        public const string MapLoadingId = "aurea_nexo_orbital";

        public const string OrbitalMacroModelPath = "Models/AureaNexo/aurea_nexo_orbital_macro";
        public const string OrbitalMacroManifestPath = "Textures/AureaNexo/aurea_nexo_orbital_macro_materials";
        public const string CityBaseModelPath = "Models/AureaNexo/aurea_nexo_city_base";
        public const string CityBaseManifestPath = "Textures/AureaNexo/aurea_nexo_city_base_materials";
        public const string LoadingBannerPath = "Textures/UI/Loading/loading_aurea_nexo";
        public const string TextureRoot = "Textures/AureaNexo/";

        // Dimensões canônicas do Mundo Básico Jogável (sincronizadas com aurea_nexo_city_base.fbx)
        public const float CentralPlazaRadius = 38.0f;
        public const float FountainObstacleRadius = 8.9f;
        public const float InnerRingMinRadius = 55.2f;
        public const float InnerRingMaxRadius = 63.6f;
        public const float BridgeHalfWidth = 7.4f;
        public const float BridgeRampStart = 66.0f;
        public const float BridgeRampEnd = 88.0f;

        public const float NorthDistrictCenterZ = 118.0f;
        public const float NorthDistrictRadius = 37.8f;
        public const float NorthDistrictFloorY = 4.5f;

        public const float EastDistrictCenterX = 122.0f;
        public const float EastDistrictHalfX = 34.5f;
        public const float EastDistrictHalfZ = 35.5f;
        public const float EastDistrictFloorY = 1.5f;

        public const float WestDistrictCenterX = -118.0f;
        public const float WestDistrictRadius = 36.8f;
        public const float WestDistrictFloorY = 2.5f;

        public const float SouthDistrictCenterZ = -118.0f;
        public const float SouthDistrictRadius = 34.2f;
        public const float SouthDistrictFloorY = 2.5f;

        // Spawn padrão do jogador no Átrio do Soberano olhando Norte para o Astrolábio e a Cidadela do Conclave
        public const float DefaultSpawnX = 0.0f;
        public const float DefaultSpawnY = 0.0f;
        public const float DefaultSpawnZ = -24.0f;

        public static string GetDistrictDisplayName(AureaNexoDistrict d, bool english = false)
        {
            switch (d)
            {
                case AureaNexoDistrict.AtrioDoSoberano:
                    return english ? "Sovereign Atrium · Central Plaza" : "Átrio do Soberano · Praça Central";
                case AureaNexoDistrict.CidadelaDoConclave:
                    return english ? "Citadel of the Conclave · North Sector" : "Cidadela do Conclave · Setor Norte";
                case AureaNexoDistrict.DocasImperiaisBolsa:
                    return english ? "Imperial Docks & Prismatic Exchange · East" : "Docas Imperiais & Bolsa Prismática · Leste";
                case AureaNexoDistrict.LiceuAstralArquivo:
                    return english ? "Astral Lyceum & Living Archive · West" : "Liceu Astral & Arquivo Vivo · Oeste";
                case AureaNexoDistrict.CamaraDosContratos:
                    return english ? "Chamber of Contracts & Diplomacy · South" : "Câmara dos Contratos & Diplomacia · Sul";
                default:
                    return english ? "Orbital Perimeter Promenade" : "Anel Perimetral Orbital";
            }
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
                default:
                    x = DefaultSpawnX; y = DefaultSpawnY; z = DefaultSpawnZ; yawDeg = 0f; return;
            }
        }

        /// <summary>Identifica em qual distrito de Áurea-Nexo o jogador está.</summary>
        public static AureaNexoDistrict ClassifyDistrict(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            if (r <= CentralPlazaRadius + 4f) return AureaNexoDistrict.AtrioDoSoberano;
            if (z >= 74f && Math.Abs(x) <= 52f) return AureaNexoDistrict.CidadelaDoConclave;
            if (x >= 74f && Math.Abs(z) <= 52f) return AureaNexoDistrict.DocasImperiaisBolsa;
            if (x <= -74f && Math.Abs(z) <= 52f) return AureaNexoDistrict.LiceuAstralArquivo;
            if (z <= -74f && Math.Abs(x) <= 52f) return AureaNexoDistrict.CamaraDosContratos;
            return AureaNexoDistrict.AnelPerimetral;
        }

        /// <summary>
        /// Amostra a altura caminhável analítica exata da malha base <c>aurea_nexo_city_base.fbx</c>,
        /// cobrindo a Praça Central, o Anel de Passeio, as 4 Pontes + Rampas e os 4 Distritos Cardeais.
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            float r = (float)Math.Sqrt(x * x + z * z);

            // 1. Praça Central — Átrio do Soberano (exclui bacia central da fonte)
            if (r <= CentralPlazaRadius)
            {
                walkable = r >= FountainObstacleRadius;
                return 0f;
            }

            // 2. Anel Circular Interno sobre os canais de energia (Z=0.0m)
            if (r >= InnerRingMinRadius && r <= InnerRingMaxRadius)
            {
                walkable = true;
                return 0f;
            }

            // 3. Ponte & Rampa Norte (+Z -> Cidadela +4.5m)
            if (z > 36f && z <= 90f && Math.Abs(x) <= BridgeHalfWidth)
            {
                walkable = true;
                if (z <= BridgeRampStart) return 0f;
                float t = Clamp01((z - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart));
                return t * NorthDistrictFloorY;
            }

            // 4. Ponte & Rampa Leste (+X -> Docas Imperiais +1.5m)
            if (x > 36f && x <= 90f && Math.Abs(z) <= BridgeHalfWidth)
            {
                walkable = true;
                if (x <= BridgeRampStart) return 0f;
                float t = Clamp01((x - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart));
                return t * EastDistrictFloorY;
            }

            // 5. Ponte & Rampa Oeste (-X -> Liceu Astral +2.5m)
            if (x < -36f && x >= -90f && Math.Abs(z) <= BridgeHalfWidth)
            {
                walkable = true;
                float ax = -x;
                if (ax <= BridgeRampStart) return 0f;
                float t = Clamp01((ax - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart));
                return t * WestDistrictFloorY;
            }

            // 6. Ponte & Rampa Sul (-Z -> Câmara dos Contratos +2.5m)
            if (z < -36f && z >= -90f && Math.Abs(x) <= BridgeHalfWidth)
            {
                walkable = true;
                float az = -z;
                if (az <= BridgeRampStart) return 0f;
                float t = Clamp01((az - BridgeRampStart) / (BridgeRampEnd - BridgeRampStart));
                return t * SouthDistrictFloorY;
            }

            // 7. Setor Norte — Cidadela do Conclave
            float dn = Dist2(x, z, 0f, NorthDistrictCenterZ);
            if (dn <= NorthDistrictRadius)
            {
                walkable = true;
                float dc = Dist2(x, z, 0f, 132f);
                if (dc <= 20.5f) return 6.0f;
                if (Math.Abs(x) <= 6f && z >= 105.5f && z <= 111.5f)
                    return NorthDistrictFloorY + Clamp01((z - 105.5f) / 6f) * 1.5f;
                return NorthDistrictFloorY;
            }

            // 8. Setor Leste — Docas Imperiais & Bolsa Prismática + 3 Píeres sobre o Espaço
            if (Math.Abs(x - EastDistrictCenterX) <= EastDistrictHalfX && Math.Abs(z) <= EastDistrictHalfZ)
            {
                walkable = true;
                // Terraço elevado da Bolsa Prismática
                if (x >= 90f && x <= 114f && Math.Abs(z) <= 21f) return 2.3f;
                if (x > 114f && x <= 118f && Math.Abs(z) <= 5f)
                    return EastDistrictFloorY + Clamp01((118f - x) / 4f) * 0.8f;
                return EastDistrictFloorY;
            }
            if (x >= 154f && x <= 181f)
            {
                if (Math.Abs(z - 22f) <= 4.3f || Math.Abs(z) <= 4.3f || Math.Abs(z + 22f) <= 4.3f)
                {
                    walkable = true;
                    return EastDistrictFloorY;
                }
            }

            // 9. Setor Oeste — Liceu Astral & Observatório Cósmico
            float dw = Dist2(x, z, WestDistrictCenterX, 0f);
            if (dw <= WestDistrictRadius)
            {
                walkable = dw >= 7.0f; // deixa o plinto da Esfera Celeste livre no centro
                if (dw >= 22.0f && dw <= 34.0f) return 3.05f;
                return WestDistrictFloorY;
            }
            // Varanda do Observatório Cósmico voltada ao espaço profundo (Oeste)
            if (x <= -153f && x >= -169.8f && Math.Abs(z) <= 11.6f)
            {
                walkable = true;
                return WestDistrictFloorY;
            }

            // 10. Setor Sul — Câmara dos Contratos & Diplomacia
            float ds = Dist2(x, z, 0f, SouthDistrictCenterZ);
            if (ds <= SouthDistrictRadius)
            {
                walkable = true;
                return ds <= 10.0f ? 2.85f : SouthDistrictFloorY;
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

        /// <summary>
        /// Retorna os <b>28 Slots Macro 3D</b> da <b>Vista Cósmica (`00_Mapa_Geral_Orbital` — 4º print)</b>
        /// com os 5 nomes ultra-descritivos exatos, bounding boxes e instâncias para a visão orbital no Espaço 3D!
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

            // 3. 6 Pavilhões Imperiais (Leste Bolsa/Docas, Sul Câmara, 4 Quadras Diagonais)
            var hallSpecs = new (string id, float x, float y, float z, float yaw, float sc)[]
            {
                ("Macro_TradeHall_East",  185f, 7.5f,   0f, -90f, 1.10f),
                ("Macro_TradeHall_South",   0f, 8.5f, -185f,  0f, 1.00f),
                ("Macro_TradeHall_NE",    123.7f, 3.5f,  123.7f, 135f, 0.88f),
                ("Macro_TradeHall_NW",   -123.7f, 3.5f,  123.7f, 225f, 0.88f),
                ("Macro_TradeHall_SW",   -123.7f, 3.5f, -123.7f, 315f, 0.88f),
                ("Macro_TradeHall_SE",    123.7f, 3.5f, -123.7f,  45f, 0.88f),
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
                float rad = deg * (float)(Math.PI / 180.0);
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
                float rad = deg * (float)(Math.PI / 180.0);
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
        /// Retorna o Catálogo Mestre completo de <b>Todos os Slots 3D em Escala Humana</b> do Mundo Jogável
        /// (<c>Scene_AureaNexo.unity</c>): Prédios, Naves, Tecnologias, NPCs e Props prontos para receber os `.fbx`/`.glb` do usuário!
        /// </summary>
        public static List<AureaNexoAssetSlotSpec> GetCityAssetSlots()
        {
            var s = new List<AureaNexoAssetSlotSpec>(80);

            // ==================== PRÉDIOS (Models/AureaNexo/Buildings/) ====================
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Conclave_Citadel",
                AssetFileName = "building_conclave_citadel_north",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.CidadelaDoConclave,
                PosX = 0f, PosY = 6.0f, PosZ = 138f, YawDegrees = 180f,
                ExpectedSizeX = 34f, ExpectedSizeY = 58f, ExpectedSizeZ = 34f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.ConclaveDiplomacy,
                InteractRadiusMeters = 10.5f,
                DisplayNamePt = "Cidadela do Conclave · Conselho das 5 Facções",
                DisplayNameEn = "Citadel of the Conclave · Five Factions Council",
                RoleNotePt = "Prédio monumental do Setor Norte (topo do pódio +6m)"
            });

            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Astral_Lyceum_Dome",
                AssetFileName = "building_astral_lyceum_rotunda_dome",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -118f, PosY = 2.5f, PosZ = 0f, YawDegrees = 90f,
                ExpectedSizeX = 56f, ExpectedSizeY = 34f, ExpectedSizeZ = 56f,
                SolidCollider = false, // Interior aberto caminhável! Colisores nos arcos externos do FBX
                DisplayNamePt = "Cúpula de Vitral Cósmico · Liceu Astral",
                DisplayNameEn = "Cosmic Stained-Glass Dome · Astral Lyceum",
                RoleNotePt = "Estrutura externa/cúpula aberta por dentro envolvendo a rotunda Oeste (Print 1)"
            });

            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Imperial_Exchange_Hall",
                AssetFileName = "building_prismatic_exchange_pavilion",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 102f, PosY = 2.3f, PosZ = -26f, YawDegrees = 0f,
                ExpectedSizeX = 22f, ExpectedSizeY = 18f, ExpectedSizeZ = 16f,
                SolidCollider = true,
                DisplayNamePt = "Pavilhão da Bolsa Prismática",
                DisplayNameEn = "Prismatic Exchange Pavilion",
                RoleNotePt = "Cobertura gótico-industrial da Bolsa de Comércio (Print 2)"
            });

            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Bld_Chamber_Contracts_Hall",
                AssetFileName = "building_chamber_of_contracts_hall",
                SubFolder = "Buildings",
                Category = AureaNexoAssetCategory.Building,
                District = AureaNexoDistrict.CamaraDosContratos,
                PosX = 0f, PosY = 2.5f, PosZ = -134f, YawDegrees = 0f,
                ExpectedSizeX = 32f, ExpectedSizeY = 26f, ExpectedSizeZ = 24f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.ContractsBoard,
                InteractRadiusMeters = 9.0f,
                DisplayNamePt = "Câmara dos Contratos · Mural de Missões Galácticas",
                DisplayNameEn = "Chamber of Contracts · Galactic Missions Board",
                RoleNotePt = "Sede diplomática e contratos de alto nível no Setor Sul"
            });

            // 4 Portões / Arcos Góticos Monumentais nas entradas N/E/S/W da Praça Central (Print 3)
            var gateCoords = new (string id, float x, float z, float yaw, string label)[]
            {
                ("Bld_Plaza_Arch_North",  0f,  36f,   0f, "Arco Norte · Caminho do Conclave"),
                ("Bld_Plaza_Arch_East",  36f,   0f,  90f, "Arco Leste · Caminho das Docas"),
                ("Bld_Plaza_Arch_West", -36f,   0f, -90f, "Arco Oeste · Caminho do Liceu"),
                ("Bld_Plaza_Arch_South",  0f, -36f, 180f, "Arco Sul · Caminho dos Contratos"),
            };
            foreach (var g in gateCoords)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = g.id,
                    AssetFileName = "building_plaza_gothic_gateway_arch",
                    SubFolder = "Buildings",
                    Category = AureaNexoAssetCategory.Building,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = g.x, PosY = 0f, PosZ = g.z, YawDegrees = g.yaw,
                    ExpectedSizeX = 18f, ExpectedSizeY = 16f, ExpectedSizeZ = 4.5f,
                    SolidCollider = false, // Vão central livre para passar caminhando!
                    DisplayNamePt = g.label,
                    DisplayNameEn = g.label,
                    RoleNotePt = "Arco gótico obsidiana/ouro com vão livre de 12m"
                });
            }

            // 6 Barracas / Estandes de Mercado Imperial (2 na Praça Central Print 3 + 4 nas Docas/Bolsa Print 2)
            var stallCoords = new (string id, AureaNexoDistrict d, float x, float y, float z, float yaw)[]
            {
                ("Bld_MarketStall_Plaza_W", AureaNexoDistrict.AtrioDoSoberano, -22f, 0.0f, -15f,  55f),
                ("Bld_MarketStall_Plaza_E", AureaNexoDistrict.AtrioDoSoberano,  22f, 0.0f, -15f, -55f),
                ("Bld_MarketStall_Dock_01", AureaNexoDistrict.DocasImperiaisBolsa, 102f, 2.3f,  14f,  90f),
                ("Bld_MarketStall_Dock_02", AureaNexoDistrict.DocasImperiaisBolsa, 102f, 2.3f,   4f,  90f),
                ("Bld_MarketStall_Dock_03", AureaNexoDistrict.DocasImperiaisBolsa, 102f, 2.3f,  -6f,  90f),
                ("Bld_MarketStall_Dock_04", AureaNexoDistrict.DocasImperiaisBolsa, 102f, 2.3f, -15f,  90f),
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
                    ExpectedSizeX = 5.5f, ExpectedSizeY = 3.8f, ExpectedSizeZ = 4.0f,
                    SolidCollider = true,
                    DisplayNamePt = "Barraca de Comércio Imperial",
                    DisplayNameEn = "Imperial Market Stall",
                    RoleNotePt = "Tenda dourada e balcão de mercadorias (Prints 2 e 3)"
                });
            }

            // ==================== NAVES (Models/AureaNexo/Ships/) ====================
            // 3 Fragatas Mercantes Atracadas nos 3 Píeres Leste (Print 2)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Docked_Frigate_Center",
                AssetFileName = "ship_imperial_merchant_frigate",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 178f, PosY = 1.5f, PosZ = 0f, YawDegrees = 90f,
                ExpectedSizeX = 16f, ExpectedSizeY = 10f, ExpectedSizeZ = 34f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.ImperialDocksLaunchSpace,
                InteractRadiusMeters = 12.0f,
                DisplayNamePt = "Doca Principal · Decolar para o Espaço 3D (Vista Cósmica)",
                DisplayNameEn = "Main Docking Pier · Launch into 3D Space (Cosmic View)",
                RoleNotePt = "Fragata principal atracada no Píer Central — interação [F] decola para a órbita!"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Docked_Frigate_North",
                AssetFileName = "ship_imperial_merchant_frigate",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 178f, PosY = 1.5f, PosZ = 22f, YawDegrees = 90f, Scale = 0.92f,
                ExpectedSizeX = 16f, ExpectedSizeY = 10f, ExpectedSizeZ = 34f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.ShipyardEquipment,
                InteractRadiusMeters = 11.0f,
                DisplayNamePt = "Estaleiro Imperial · Equipar Nave & Módulos",
                DisplayNameEn = "Imperial Shipyard · Ship Equipment & Modules",
                RoleNotePt = "Fragata no Píer Norte — abre o Arsenal/Equipamentos da Nave!"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Docked_Frigate_South",
                AssetFileName = "ship_imperial_cargo_freighter",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 178f, PosY = 1.5f, PosZ = -22f, YawDegrees = 90f,
                ExpectedSizeX = 14f, ExpectedSizeY = 9f, ExpectedSizeZ = 30f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.ReturnMotherShip,
                InteractRadiusMeters = 11.0f,
                DisplayNamePt = "Nave de Transporte · Retornar à Nave-Mãe de ANU",
                DisplayNameEn = "Shuttle Transport · Return to ANU MotherShip",
                RoleNotePt = "Cargueiro no Píer Sul — transporte imediato para Scene_MotherShip_Base"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Ship_Orbital_Crane_01",
                AssetFileName = "tech_dock_orbital_cargo_crane",
                SubFolder = "Ships",
                Category = AureaNexoAssetCategory.Ship,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 146f, PosY = 1.5f, PosZ = 12f, YawDegrees = -90f,
                ExpectedSizeX = 10f, ExpectedSizeY = 18f, ExpectedSizeZ = 16f,
                SolidCollider = true,
                DisplayNamePt = "Guindaste Orbital das Docas",
                DisplayNameEn = "Dock Orbital Cargo Crane",
                RoleNotePt = "Guindaste metálico com contêiner suspenso (Print 2)"
            });

            // ==================== TECNOLOGIAS (Models/AureaNexo/Tech/) ====================
            // 1. Astrolábio Monumental do Soberano (Centro da Praça — Print 3)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Sovereign_Astrolabe",
                AssetFileName = "tech_sovereign_astrolabe_monument",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.AtrioDoSoberano,
                PosX = 0f, PosY = 1.8f, PosZ = 0f, YawDegrees = 0f,
                ExpectedSizeX = 12f, ExpectedSizeY = 14f, ExpectedSizeZ = 12f,
                SolidCollider = false,
                AmbientSpinDegPerSec = 11f,
                StationKind = AureaNexoStationKind.AstrolabeFastTravel,
                InteractRadiusMeters = 11.5f,
                DisplayNamePt = "Astrolábio do Soberano · Viagem Rápida & Vista Cósmica [V]",
                DisplayNameEn = "Sovereign Astrolabe · Fast Travel & Cosmic View [V]",
                RoleNotePt = "Monumento giratório central sobre a fonte ciano (Print 3)"
            });

            // 2. Esfera Celeste Holográfica do Liceu Astral (Centro Oeste — Print 1)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Lyceum_Celestial_Sphere",
                AssetFileName = "tech_lyceum_celestial_armillary_sphere",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -118f, PosY = 3.05f, PosZ = 0f, YawDegrees = 0f,
                ExpectedSizeX = 10f, ExpectedSizeY = 12f, ExpectedSizeZ = 10f,
                SolidCollider = false,
                AmbientSpinDegPerSec = -14f,
                StationKind = AureaNexoStationKind.AstralLyceumCodex,
                InteractRadiusMeters = 10.0f,
                DisplayNamePt = "Esfera Celeste do Liceu · Arquivo Vivo & Pesquisa Cósmica",
                DisplayNameEn = "Lyceum Celestial Sphere · Living Archive & Research",
                RoleNotePt = "Esfera armilar holográfica ciano/roxa no centro do Liceu (Print 1)"
            });

            // 3. 2 Telescópios Astrais no Observatório Cósmico Oeste (Print 1)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Observatory_Telescope_N",
                AssetFileName = "tech_astral_brass_telescope",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -165f, PosY = 2.5f, PosZ = 6.5f, YawDegrees = -82f,
                ExpectedSizeX = 2.4f, ExpectedSizeY = 3.4f, ExpectedSizeZ = 4.2f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.CosmicObservatoryView,
                InteractRadiusMeters = 5.5f,
                DisplayNamePt = "Telescópio Astral · Abrir Vista Cósmica Orbital",
                DisplayNameEn = "Astral Telescope · Open Cosmic Orbital View",
                RoleNotePt = "Telescópio dourado apontado para o espaço profundo (Print 1)"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Observatory_Telescope_S",
                AssetFileName = "tech_astral_brass_telescope",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -165f, PosY = 2.5f, PosZ = -6.5f, YawDegrees = -98f,
                ExpectedSizeX = 2.4f, ExpectedSizeY = 3.4f, ExpectedSizeZ = 4.2f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.CosmicObservatoryView,
                InteractRadiusMeters = 5.5f,
                DisplayNamePt = "Telescópio Astral · Abrir Vista Cósmica Orbital",
                DisplayNameEn = "Astral Telescope · Open Cosmic Orbital View",
                RoleNotePt = "Segundo telescópio da varanda do Observatório (Print 1)"
            });

            // 4. 3 Colunas Holográficas da Bolsa Prismática (Print 2)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Exchange_HoloTicker_Main",
                AssetFileName = "tech_prismatic_exchange_holo_pillar",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 126f, PosY = 1.5f, PosZ = 0f, YawDegrees = -90f,
                ExpectedSizeX = 3.2f, ExpectedSizeY = 5.8f, ExpectedSizeZ = 3.2f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.PrismaticExchangeMarket,
                InteractRadiusMeters = 6.5f,
                DisplayNamePt = "Terminal da Bolsa Prismática · Comprar/Vender & Cotações Galácticas",
                DisplayNameEn = "Prismatic Exchange Terminal · Trade & Galactic Quotes",
                RoleNotePt = "Totem holográfico ciano de cotações nas Docas (Print 2)"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Exchange_HoloTicker_N",
                AssetFileName = "tech_prismatic_exchange_holo_pillar",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 122f, PosY = 1.5f, PosZ = 18f, YawDegrees = -90f,
                ExpectedSizeX = 2.6f, ExpectedSizeY = 4.8f, ExpectedSizeZ = 2.6f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.PrismaticExchangeMarket,
                InteractRadiusMeters = 5.5f,
                DisplayNamePt = "Terminal da Bolsa Prismática",
                DisplayNameEn = "Prismatic Exchange Terminal",
                RoleNotePt = "Totem secundário Norte da Bolsa"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Exchange_HoloTicker_S",
                AssetFileName = "tech_prismatic_exchange_holo_pillar",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 122f, PosY = 1.5f, PosZ = -18f, YawDegrees = -90f,
                ExpectedSizeX = 2.6f, ExpectedSizeY = 4.8f, ExpectedSizeZ = 2.6f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.PrismaticExchangeMarket,
                InteractRadiusMeters = 5.5f,
                DisplayNamePt = "Terminal da Bolsa Prismática",
                DisplayNameEn = "Prismatic Exchange Terminal",
                RoleNotePt = "Totem secundário Sul da Bolsa"
            });

            // 5. 4 Contêineres de Cristal Energético nas Docas (Print 2)
            var cratePos = new (float x, float z, float yaw)[]
            {
                (142f,  22f, 0f), (148f,  19f, 15f),
                (142f, -22f, 0f), (148f, -19f, -15f),
            };
            for (int i = 0; i < cratePos.Length; i++)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Tech_CrystalContainer_{i + 1:00}",
                    AssetFileName = "tech_crystal_energy_cargo_container",
                    SubFolder = "Tech",
                    Category = AureaNexoAssetCategory.Tech,
                    District = AureaNexoDistrict.DocasImperiaisBolsa,
                    PosX = cratePos[i].x, PosY = 1.5f, PosZ = cratePos[i].z, YawDegrees = cratePos[i].yaw,
                    ExpectedSizeX = 4.2f, ExpectedSizeY = 2.8f, ExpectedSizeZ = 2.6f,
                    SolidCollider = true,
                    DisplayNamePt = "Contêiner de Cristal Energético",
                    DisplayNameEn = "Crystal Energy Cargo Container",
                    RoleNotePt = "Contêiner blindado com núcleo cristalino ciano (Print 2)"
                });
            }

            // 6. 2 Bancadas Holográficas de Estudo no Liceu Astral (Print 1)
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Lyceum_ResearchDesk_N",
                AssetFileName = "tech_lyceum_holographic_study_desk",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -112f, PosY = 3.05f, PosZ = 24f, YawDegrees = 165f,
                ExpectedSizeX = 5.0f, ExpectedSizeY = 1.5f, ExpectedSizeZ = 2.2f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.AstralLyceumCodex,
                InteractRadiusMeters = 4.5f,
                DisplayNamePt = "Bancada de Pesquisa do Liceu",
                DisplayNameEn = "Lyceum Research Desk",
                RoleNotePt = "Mesa de estudo com globo holográfico ciano (Print 1)"
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Tech_Lyceum_ResearchDesk_S",
                AssetFileName = "tech_lyceum_holographic_study_desk",
                SubFolder = "Tech",
                Category = AureaNexoAssetCategory.Tech,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -112f, PosY = 3.05f, PosZ = -24f, YawDegrees = 15f,
                ExpectedSizeX = 5.0f, ExpectedSizeY = 1.5f, ExpectedSizeZ = 2.2f,
                SolidCollider = true,
                StationKind = AureaNexoStationKind.AstralLyceumCodex,
                InteractRadiusMeters = 4.5f,
                DisplayNamePt = "Bancada de Pesquisa do Liceu",
                DisplayNameEn = "Lyceum Research Desk",
                RoleNotePt = "Mesa de estudo Sul no anfiteatro do Liceu (Print 1)"
            });

            // 7. 4 Faróis de Viagem Rápida Astral (1 em cada Distrito para voltar à Praça ou saltar entre Distritos!)
            var wpDefs = new (string id, AureaNexoDistrict d, float x, float y, float z)[]
            {
                ("Tech_Waypoint_North", AureaNexoDistrict.CidadelaDoConclave,  -12f, 4.5f,  96f),
                ("Tech_Waypoint_East",  AureaNexoDistrict.DocasImperiaisBolsa,  96f, 1.5f, -12f),
                ("Tech_Waypoint_West",  AureaNexoDistrict.LiceuAstralArquivo,  -96f, 2.5f,  12f),
                ("Tech_Waypoint_South", AureaNexoDistrict.CamaraDosContratos,   12f, 2.5f, -96f),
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
                    ExpectedSizeX = 2.4f, ExpectedSizeY = 4.2f, ExpectedSizeZ = 2.4f,
                    SolidCollider = true,
                    AmbientSpinDegPerSec = 25f,
                    StationKind = AureaNexoStationKind.AstrolabeFastTravel,
                    InteractRadiusMeters = 4.8f,
                    DisplayNamePt = "Farol Astral · Teletransporte entre Distritos",
                    DisplayNameEn = "Astral Beacon · District Fast Travel",
                    RoleNotePt = "Pilar holográfico de viagem rápida dentro de Áurea-Nexo"
                });
            }

            // ==================== NPCs (Models/AureaNexo/NPCs/) ====================
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Npc_Chancellor_Conclave",
                AssetFileName = "npc_chancellor_conclave_aurelius",
                SubFolder = "NPCs",
                Category = AureaNexoAssetCategory.Npc,
                District = AureaNexoDistrict.CidadelaDoConclave,
                PosX = 0f, PosY = 4.5f, PosZ = 104f, YawDegrees = 180f,
                ExpectedSizeX = 0.9f, ExpectedSizeY = 1.92f, ExpectedSizeZ = 0.9f,
                SolidCollider = false,
                StationKind = AureaNexoStationKind.ConclaveDiplomacy,
                InteractRadiusMeters = 4.2f,
                DisplayNamePt = "Chanceler Aurelius · Alto Conclave",
                DisplayNameEn = "Chancellor Aurelius · High Conclave",
                RoleNotePt = "Líder diplomático das 5 Facções em Áurea-Nexo",
                NpcDialoguePt = "Bem-vindo ao coração de Áurea-Nexo, Portador. Aqui as cinco facções mantêm a trégua orbital enquanto estudamos os fragmentos de ANU.",
                NpcDialogueEn = "Welcome to the heart of Áurea-Nexo, Bearer. Here the five factions uphold the orbital truce while we study the fragments of ANU."
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Npc_MasterBroker_Exchange",
                AssetFileName = "npc_master_broker_valen",
                SubFolder = "NPCs",
                Category = AureaNexoAssetCategory.Npc,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 119f, PosY = 1.5f, PosZ = 4.5f, YawDegrees = -110f,
                ExpectedSizeX = 0.9f, ExpectedSizeY = 1.85f, ExpectedSizeZ = 0.9f,
                SolidCollider = false,
                StationKind = AureaNexoStationKind.PrismaticExchangeMarket,
                InteractRadiusMeters = 4.2f,
                DisplayNamePt = "Mestre-Corretor Valen · Bolsa Prismática",
                DisplayNameEn = "Master Broker Valen · Prismatic Exchange",
                RoleNotePt = "Comerciante chefe da Bolsa Prismática (Print 2)",
                NpcDialoguePt = "Cristais de Aetherion em alta hoje! Traga carga dos planetas colonizados e converta tudo em SOB na Bolsa Prismática.",
                NpcDialogueEn = "Aetherion crystals are surging today! Bring cargo from colonized worlds and trade it for SOB at the Prismatic Exchange."
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Npc_DockAdmiral_Starport",
                AssetFileName = "npc_dock_admiral_kora",
                SubFolder = "NPCs",
                Category = AureaNexoAssetCategory.Npc,
                District = AureaNexoDistrict.DocasImperiaisBolsa,
                PosX = 152f, PosY = 1.5f, PosZ = -4.5f, YawDegrees = -80f,
                ExpectedSizeX = 0.9f, ExpectedSizeY = 1.82f, ExpectedSizeZ = 0.9f,
                SolidCollider = false,
                StationKind = AureaNexoStationKind.ImperialDocksLaunchSpace,
                InteractRadiusMeters = 4.6f,
                DisplayNamePt = "Almirante Kora · Controle das Docas Imperiais",
                DisplayNameEn = "Admiral Kora · Imperial Docks Control",
                RoleNotePt = "Oficial de tráfego orbital que autoriza decolagem ao espaço",
                NpcDialoguePt = "Anéis gravitacionais sincronizados e corredor de saída livre. Quando quiser decolar para a Vista Cósmica, basta autorizar na Doca Principal.",
                NpcDialogueEn = "Gravitational rings synchronized and departure lane clear. Whenever you are ready to launch into Cosmic Space, clear departure at the Main Pier."
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Npc_Archivist_Lyceum",
                AssetFileName = "npc_chief_archivist_selene",
                SubFolder = "NPCs",
                Category = AureaNexoAssetCategory.Npc,
                District = AureaNexoDistrict.LiceuAstralArquivo,
                PosX = -106f, PosY = 2.5f, PosZ = 0f, YawDegrees = 90f,
                ExpectedSizeX = 0.9f, ExpectedSizeY = 1.80f, ExpectedSizeZ = 0.9f,
                SolidCollider = false,
                StationKind = AureaNexoStationKind.AstralLyceumCodex,
                InteractRadiusMeters = 4.4f,
                DisplayNamePt = "Arquivista-Chefe Selene · Liceu Astral",
                DisplayNameEn = "Chief Archivist Selene · Astral Lyceum",
                RoleNotePt = "Guardiã do Arquivo Vivo e das relíquias estelares (Print 1)",
                NpcDialoguePt = "Cada constelação projetada na Esfera Celeste registra um mundo antigo de ANU. Use os telescópios da varanda Oeste para observar a órbita.",
                NpcDialogueEn = "Every constellation projected in the Celestial Sphere records an ancient world of ANU. Use the telescopes on the West balcony to observe orbit."
            });
            s.Add(new AureaNexoAssetSlotSpec
            {
                SlotId = "Npc_Magistrate_Contracts",
                AssetFileName = "npc_magistrate_lyra_contracts",
                SubFolder = "NPCs",
                Category = AureaNexoAssetCategory.Npc,
                District = AureaNexoDistrict.CamaraDosContratos,
                PosX = 0f, PosY = 2.85f, PosZ = -114f, YawDegrees = 0f,
                ExpectedSizeX = 0.9f, ExpectedSizeY = 1.82f, ExpectedSizeZ = 0.9f,
                SolidCollider = false,
                StationKind = AureaNexoStationKind.ContractsBoard,
                InteractRadiusMeters = 4.5f,
                DisplayNamePt = "Magistrada Lyra · Câmara dos Contratos",
                DisplayNameEn = "Magistrate Lyra · Chamber of Contracts",
                RoleNotePt = "Emite contratos galácticos de comércio, caça e exploração",
                NpcDialoguePt = "Contratos imperiais selados em ouro e pagos em SOB vivo. Escolha sua ordem de missão no mural da Câmara.",
                NpcDialogueEn = "Imperial contracts sealed in gold and paid in pure SOB. Pick your mission charter from the Chamber board."
            });

            // 6 NPCs Ambientais (Mercadores da Praça, Guardas Imperiais, Eruditos do Liceu)
            var ambientNpcs = new (string id, string asset, AureaNexoDistrict d, float x, float y, float z, float yaw, string pt, string en, string dlgPt, string dlgEn)[]
            {
                ("Npc_Plaza_Merchant_W", "npc_imperial_merchant_citizen", AureaNexoDistrict.AtrioDoSoberano, -19.5f, 0.0f, -12.5f,  55f,
                 "Mercador de Especiarias Astrais", "Astral Spice Merchant",
                 "Relíquias, poções e especiarias vindas direto das docas Leste! Passe na Bolsa Prismática para negociações em grande escala.",
                 "Relics, potions, and spices fresh from the East docks! Visit the Prismatic Exchange for bulk trading."),
                ("Npc_Plaza_Merchant_E", "npc_imperial_merchant_citizen", AureaNexoDistrict.AtrioDoSoberano,  19.5f, 0.0f, -12.5f, -55f,
                 "Artesã de Cristais da Praça", "Plaza Crystal Artisan",
                 "Os canais ciano sob nossos pés alimentam toda a gravidade artificial de Áurea-Nexo.",
                 "The cyan canals beneath our feet power all of Áurea-Nexo's artificial gravity."),
                ("Npc_Imperial_Guard_Plaza_W", "npc_imperial_sentinel_guard", AureaNexoDistrict.AtrioDoSoberano, -6.5f, 0.0f, 18.0f, 180f,
                 "Guarda Imperial do Átrio", "Atrium Imperial Guard",
                 "Áurea-Nexo é zona neutra sob proteção dos oito Obeliscos. Armas travadas dentro da capital.",
                 "Áurea-Nexo is a neutral sanctuary protected by the eight Obelisks. Weapons remain holstered inside the capital."),
                ("Npc_Imperial_Guard_Plaza_E", "npc_imperial_sentinel_guard", AureaNexoDistrict.AtrioDoSoberano,  6.5f, 0.0f, 18.0f, 180f,
                 "Guarda Imperial do Átrio", "Atrium Imperial Guard",
                 "A escadaria Norte leva diretamente à Cidadela do Conclave.",
                 "The Northern stairway leads straight to the Citadel of the Conclave."),
                ("Npc_Lyceum_Scholar_01", "npc_astral_lyceum_scholar", AureaNexoDistrict.LiceuAstralArquivo, -114f, 3.05f, 21.5f, 180f,
                 "Erudito do Arquivo Vivo", "Living Archive Scholar",
                 "As lentes da cúpula refratam a luz da nebulosa sem perder uma única estrela do horizonte.",
                 "The dome lenses refract nebula light without losing a single star on the horizon."),
                ("Npc_Lyceum_Scholar_02", "npc_astral_lyceum_scholar", AureaNexoDistrict.LiceuAstralArquivo, -114f, 3.05f, -21.5f, 0f,
                 "Astrônoma Imperial", "Imperial Astronomer",
                 "A órbita de Áurea-Nexo mantém alinhamento harmônico com Terra Nova e os anéis externos.",
                 "Áurea-Nexo's orbit maintains harmonic alignment with Terra Nova and the outer rings."),
            };
            foreach (var n in ambientNpcs)
            {
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = n.id,
                    AssetFileName = n.asset,
                    SubFolder = "NPCs",
                    Category = AureaNexoAssetCategory.Npc,
                    District = n.d,
                    PosX = n.x, PosY = n.y, PosZ = n.z, YawDegrees = n.yaw,
                    ExpectedSizeX = 0.85f, ExpectedSizeY = 1.80f, ExpectedSizeZ = 0.85f,
                    SolidCollider = false,
                    StationKind = AureaNexoStationKind.NpcDialogue,
                    InteractRadiusMeters = 3.5f,
                    DisplayNamePt = n.pt,
                    DisplayNameEn = n.en,
                    RoleNotePt = "NPC ambiental 3D de Áurea-Nexo",
                    NpcDialoguePt = n.dlgPt,
                    NpcDialogueEn = n.dlgEn
                });
            }

            // ==================== PROPS & OBELISCOS (Models/AureaNexo/Props/) ====================
            // 8 Obeliscos Estabilizadores de Cristal no Anel Perimetral (R=158m, livres dos píeres cardeais!)
            for (int k = 0; k < 8; k++)
            {
                float deg = 22.5f + k * 45f;
                float rad = deg * (float)(Math.PI / 180.0);
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_Perimeter_Obelisk_{k:00}",
                    AssetFileName = "prop_floating_cyan_crystal_obelisk",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AnelPerimetral,
                    PosX = 158f * (float)Math.Cos(rad), PosY = 3.5f, PosZ = 158f * (float)Math.Sin(rad),
                    YawDegrees = deg,
                    ExpectedSizeX = 9f, ExpectedSizeY = 36f, ExpectedSizeZ = 9f,
                    SolidCollider = false,
                    AmbientSpinDegPerSec = (k % 2 == 0) ? 7f : -7f,
                    DisplayNamePt = "Obelisco de Cristal Flutuante",
                    DisplayNameEn = "Floating Crystal Obelisk",
                    RoleNotePt = "8 pilares estabilizadores flutuantes de cristal ciano (Prints 3 e 4)"
                });
            }

            // 8 Postes Imperiais Dourados na Praça Central (Print 3)
            for (int k = 0; k < 8; k++)
            {
                float deg = k * 45f + 22.5f;
                float rad = deg * (float)(Math.PI / 180.0);
                s.Add(new AureaNexoAssetSlotSpec
                {
                    SlotId = $"Prop_Plaza_Lamp_{k:00}",
                    AssetFileName = "prop_imperial_gold_street_lamp",
                    SubFolder = "Props",
                    Category = AureaNexoAssetCategory.Prop,
                    District = AureaNexoDistrict.AtrioDoSoberano,
                    PosX = 24.7f * (float)Math.Cos(rad), PosY = 0f, PosZ = 24.7f * (float)Math.Sin(rad),
                    YawDegrees = deg + 90f,
                    ExpectedSizeX = 1.1f, ExpectedSizeY = 4.8f, ExpectedSizeZ = 1.1f,
                    SolidCollider = true,
                    DisplayNamePt = "Poste Imperial Dourado",
                    DisplayNameEn = "Imperial Gold Street Lamp",
                    RoleNotePt = "Luminária clássica ouro/obsidiana com luz quente (Print 3)"
                });
            }

            return s;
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
