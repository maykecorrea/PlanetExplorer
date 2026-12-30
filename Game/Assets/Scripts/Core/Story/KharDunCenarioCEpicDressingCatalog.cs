using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    public enum KharDunCenarioCEpicZone
    {
        EntryTunnel = 0,
        CidadeDoKoor = 1,
        LoopsAndEchoHall = 2,
        SubterraneanWaters = 3,
        CrystalAbyssAndColossusAvenue = 4,
        FinalBossCitadel = 5
    }

    public enum KharDunCenarioCAssetLibrary
    {
        AureaNexo = 0,
        VaelMoraMapFbx = 1,
        VaelMoraPrefab = 2,
        KharDunNative = 3,
        ShipOrHangar = 4,
        Stage01OrProps = 5
    }

    public enum KharDunCenarioCPropRole
    {
        WallPerimeter = 0,
        OverheadArch = 1,
        CityLandmark = 2,
        FloorInlay = 3,
        WaterMargin = 4,
        CitadelSentinel = 5
    }

    public sealed class KharDunCenarioCEpicPropSpec
    {
        public string Id;
        public KharDunCenarioCEpicZone Zone;
        public KharDunCenarioCAssetLibrary Library;
        public KharDunCenarioCPropRole Role;
        public string ResourcePath;
        public float GridX;
        public float GridY;
        public float YawDegrees;
        public float TargetHeightMeters;
        public float VerticalOffsetMeters;
        public string ColorVariant;
        public float GentleSpinDegPerSec;
        public string DriveAssetId;
    }

    public sealed class KharDunCenarioCEpicLightSpec
    {
        public string Name;
        public KharDunCenarioCEpicZone Zone;
        public float GridX;
        public float GridY;
        public float HeightAboveFloor;
        public float R;
        public float G;
        public float B;
        public float Intensity;
        public float Range;
        public bool PulseCrystal;
    }

    /// <summary>
    /// Catálogo curado AAA (puro C#, determinístico e testável) de ambientação épica para todo o Cenário C
    /// de Khar-Dûn (<c>Scene_KharDun_CenarioC.unity</c> — 180×74 = 288 m × 118,4 m):
    /// - Reaproveita de forma coerente e variada 40+ modelos 3D reais já presentes na biblioteca do projeto:
    ///   Cidade Estelar (<c>AureaNexo/*</c>), Ruínas &amp; Templo da Serpente (<c>VaelMora/*</c>),
    ///   Forja/Bazar do Anão &amp; Hangar (<c>Ship/*</c>, <c>Hangar/Props/*</c>), Caverna Nativa (<c>KharDun/*</c>)
    ///   e Flora Bioluminescente &amp; Minérios (<c>Stage01Props/*</c>, <c>Props/*</c>);
    /// - Elimina a repetição de pedestais brancos/sem textura amontoados ao redor de checkpoints e portões;
    /// - Garante folga rigorosa em torno de todos os sockets de gameplay e do piso central de combate do Colosso.
    /// </summary>
    public static class KharDunCenarioCEpicDressingCatalog
    {
        public const float DefaultSocketClearanceMeters = 2.15f;
        public const float CriticalSocketClearanceMeters = 2.60f;
        public const float CheckpointLegacyRetireRadiusMeters = 5.80f;

        /// <summary>
        /// Modelo AAA que substitui o antigo <c>prop_crystal_pedestal</c> branco sem textura nos 2 portões do Boss.
        /// Mantém os nomes canônicos <c>BossGate{i}_Pylon_{North,South}</c> exigidos pelos testes e minimapa.
        /// </summary>
        public static void GetBossGatePylonSpec(
            int gateIndex,
            out string resourcePath,
            out KharDunCenarioCAssetLibrary library,
            out float targetHeightMeters,
            out float extraOutwardZOffset)
        {
            if (gateIndex == 0)
            {
                resourcePath = "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk";
                library = KharDunCenarioCAssetLibrary.AureaNexo;
                targetHeightMeters = 4.65f;
                extraOutwardZOffset = 1.55f;
            }
            else
            {
                resourcePath = "Models/VaelMora/Map/vm_serpent_pillar";
                library = KharDunCenarioCAssetLibrary.VaelMoraMapFbx;
                targetHeightMeters = 4.20f;
                extraOutwardZOffset = 1.30f;
            }
        }

        /// <summary>
        /// Regra pura para revisar/ocultar props legados mal posicionados ou duplicados da cena assada:
        /// - Remove qualquer <c>prop_crystal_pedestal</c> colado em Checkpoints (ex.: Cidade do Koor, Vestíbulo Final)
        ///   ou na antiga câmara do Boss (agora Salão dos Ecos);
        /// - Remove clusters de cristal legados colados diretamente em Checkpoints;
        /// - Nunca desativa NPCs, Baús, Checkpoints, Abrigo de Korr, Portal de Entrada ou Cristal do Destino.
        /// </summary>
        public static bool ShouldRetireLegacyBakedProp(string objectName, float worldX, float worldZ, KharDunCenarioCGridData grid)
        {
            if (string.IsNullOrEmpty(objectName) || grid == null) return false;
            string low = objectName.ToLowerInvariant();

            if (low.StartsWith("socket_", StringComparison.Ordinal)
                || low.StartsWith("npc_", StringComparison.Ordinal)
                || low.Contains("checkpoint")
                || low.Contains("chest")
                || low.Contains("camp_shelter")
                || low.Contains("cristal_destino")
                || low.Contains("cave_entrance_arch"))
                return false;

            bool isLegacyPedestal = low.StartsWith("prop_crystal_pedestal", StringComparison.Ordinal);
            bool isLegacyCluster = low.StartsWith("prop_crystal_cluster", StringComparison.Ordinal);
            if (!isLegacyPedestal && !isLegacyCluster) return false;

            // Retira qualquer pedestal ou cluster legado colado em Checkpoints (causava o amontoado da Cidade do Koor / Vestíbulo)
            float clearRadius = isLegacyPedestal ? CheckpointLegacyRetireRadiusMeters : 4.2f;
            float clearRadiusSq = clearRadius * clearRadius;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s == null || s.Category != KharDunCenarioCSocketCategory.Checkpoint) continue;
                float sx = KharDunCenarioCGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioCGridData.GridToWorldZ(s.GridY);
                float dx = worldX - sx;
                float dz = worldZ - sz;
                if (dx * dx + dz * dz <= clearRadiusSq)
                    return true;
            }

            // Pedestais legados no extremo oeste da planta antiga (Salão dos Ecos antigo Boss) são substituídos pelo novo dressing
            if (isLegacyPedestal && worldX < 30f)
                return true;

            return false;
        }

        public static IReadOnlyList<KharDunCenarioCEpicPropSpec> BuildAllProps()
        {
            var list = new List<KharDunCenarioCEpicPropSpec>(140);

            void Add(
                string id,
                KharDunCenarioCEpicZone zone,
                KharDunCenarioCAssetLibrary lib,
                KharDunCenarioCPropRole role,
                string path,
                float gx, float gy,
                float yaw,
                float height,
                float yOff = -0.06f,
                string variant = "",
                float spinDeg = 0f)
            {
                list.Add(new KharDunCenarioCEpicPropSpec
                {
                    Id = id,
                    Zone = zone,
                    Library = lib,
                    Role = role,
                    ResourcePath = path,
                    GridX = gx,
                    GridY = gy,
                    YawDegrees = yaw,
                    TargetHeightMeters = height,
                    VerticalOffsetMeters = yOff,
                    ColorVariant = variant,
                    GentleSpinDegPerSec = spinDeg
                });
            }

            void AddDrive(
                string id,
                KharDunCenarioCEpicZone zone,
                KharDunCenarioCAssetLibrary lib,
                KharDunCenarioCPropRole role,
                string driveAssetId,
                float gx, float gy,
                float yaw,
                float height,
                float yOff = -0.06f,
                string variant = "",
                float spinDeg = 0f)
            {
                string fallbackPath = KharDunPhase1DriveAssetCatalog.GetFallbackResourcesPath(driveAssetId);
                list.Add(new KharDunCenarioCEpicPropSpec
                {
                    Id = id,
                    Zone = zone,
                    Library = lib,
                    Role = role,
                    DriveAssetId = driveAssetId,
                    ResourcePath = fallbackPath,
                    GridX = gx,
                    GridY = gy,
                    YawDegrees = yaw,
                    TargetHeightMeters = height,
                    VerticalOffsetMeters = yOff,
                    ColorVariant = variant,
                    GentleSpinDegPerSec = spinDeg
                });
            }

            // =========================================================================
            // ZONA 1 — ENTRADA LESTE & CORREDOR ANU INICIAL (gx 160..176, gy 28..42)
            // Composição limpa: sem portal falso no meio do corredor (a entrada real já tem arco + aura neon).
            // =========================================================================
            const KharDunCenarioCEpicZone Z1 = KharDunCenarioCEpicZone.EntryTunnel;
            Add("Z1_Basalt_EntryN", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_basalt_columns", 167.2f, 30.0f, 15f, 3.8f, -0.10f);
            Add("Z1_Stalagmite_EntryS", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_stalagmite_a", 166.7f, 35.7f, -35f, 3.2f, -0.08f);
            Add("Z1_Pillar_RuinedEastA", Z1, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/pilar_anu_quebrado", 163.4f, 29.2f, 25f, 3.4f);
            Add("Z1_Pillar_RuinedEastB", Z1, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/pilar_anu_quebrado", 165.4f, 39.2f, -40f, 3.1f);
            Add("Z1_Tablet_EntryLore", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "Models/KharDun/floor_inscription_tablet", 169.0f, 32.5f, 90f, 0.22f, 0.02f);
            Add("Z1_Lamp_TurnToKoor", Z1, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 164.6f, 37.0f, -15f, 3.35f);
            Add("Z1_BioMush_Bifurcation", Z1, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 164.0f, 34.8f, 80f, 1.00f, -0.04f, "cyan");

            // =========================================================================
            // ZONA 2 — CIDADE DO KOOR: REFÚGIO SUBTERRÂNEO & OFICINA DO ANÃO (CLEAN AAA)
            // (gx 147..166, gy 40..53 — Merchant 157,47 | Checkpoint 162,45 | Shelter 152,50)
            // =========================================================================
            const KharDunCenarioCEpicZone Z2 = KharDunCenarioCEpicZone.CidadeDoKoor;
            Add("Z2_Dwarf_MerchantCounter", Z2, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.CityLandmark,
                "Models/Ship/prop_dwarf_merchant_counter", 157.0f, 44.6f, 180f, 1.30f);
            Add("Z2_Dwarf_BlacksmithAnvil", Z2, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.CityLandmark,
                "Models/Ship/prop_dwarf_blacksmith_anvil", 154.6f, 46.8f, 40f, 1.12f);
            Add("Z2_Supply_OrePileDwarf", Z2, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.CityLandmark,
                "Models/Props/ore_pile_unit", 154.0f, 52.4f, 45f, 1.00f);
            Add("Z2_City_StarFloorInlay", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "Models/KharDun/floor_inscription_tablet", 157.0f, 48.6f, 0f, 0.22f, 0.02f);
            Add("Z2_City_CrystalFountain", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_district_crystal_fountain", 150.2f, 46.8f, 0f, 2.70f);
            // Saída oeste da Cidade do Koor emoldurada por 2 colunas limpas (sem bloco de túnel solto!)
            Add("Z2_City_WestExitPillarN", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 147.8f, 42.6f, 0f, 4.6f);
            Add("Z2_City_WestExitPillarS", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 147.8f, 49.4f, 0f, 4.6f);
            // Iluminação arquitetônica simétrica nas bordas da praça
            Add("Z2_City_LampNorthGate", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 162.8f, 40.6f, 0f, 3.30f);
            Add("Z2_City_LampPlazaSouth", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 156.6f, 52.5f, 180f, 3.30f);
            Add("Z2_City_LampFountainSide", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 151.4f, 43.2f, 90f, 3.20f);
            Add("Z2_Supply_AmberCrystalForge", Z2, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Stage01Props/prop_orange_crystal_01", 166.0f, 43.2f, 30f, 1.90f, -0.06f, "amber");
            Add("Z2_LagoonMush_KoorSW", Z2, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 147.8f, 52.0f, 32f, 0.85f, -0.04f, "cyan");
            Add("Z2_LagoonMush_KoorNE", Z2, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 152.3f, 44.9f, -55f, 0.90f, -0.04f, "cyan");

            // =========================================================================
            // ZONA 3 — LOOPS E1..E5 & SALÃO DOS ECOS (LIMPO & NATURAL, gx 121..160)
            // Removidos os 3 arcos caixotes flutuando na água/corredor e os 4 arcobotantes góticos fora de contexto.
            // =========================================================================
            const KharDunCenarioCEpicZone Z3 = KharDunCenarioCEpicZone.LoopsAndEchoHall;
            Add("Z3_Basalt_EchoWestN", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_basalt_columns", 120.1f, 23.0f, 15f, 4.8f, -0.12f);
            Add("Z3_Basalt_EchoWestS", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_basalt_columns", 122.6f, 43.0f, -20f, 4.8f, -0.12f);
            Add("Z3_Stalagmite_EchoEastN", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_stalagmite_b", 134.0f, 26.2f, 45f, 4.2f, -0.10f);
            Add("Z3_RockCluster_EchoEastS", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_rock_cluster", 133.6f, 46.8f, -35f, 2.3f, -0.08f);
            Add("Z3_SwordRock_GateGuardA", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_a", 140.2f, 28.4f, 130f, 3.8f);
            Add("Z3_SwordRock_EchoHallB", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_b", 123.2f, 31.0f, 45f, 4.1f);
            Add("Z3_Pillar_BrokenLoopNorth", Z3, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/pilar_anu_quebrado", 150.5f, 24.4f, 70f, 3.4f);
            Add("Z3_MetalVein_NorthChest", Z3, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Props/resource_source_metals", 142.3f, 18.7f, 40f, 1.65f);
            Add("Z3_BioMush_EchoBasinN", Z3, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 130.3f, 20.5f, 25f, 1.15f, -0.04f, "cyan");
            Add("Z3_BioMush_EchoBasinN2", Z3, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 126.4f, 18.8f, 140f, 0.92f, -0.04f, "violet");
            Add("Z3_CaveMush_EchoBasinS", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 126.8f, 54.0f, 40f, 0.98f, -0.04f);
            Add("Z3_CaveFlora_EchoBasinS", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_flora", 130.0f, 52.8f, -65f, 1.25f);

            // =========================================================================
            // ZONA 4 — GALERIAS DAS ÁGUAS SUBTERRÂNEAS (AQUEDUTO LIMPO, gx 72..120)
            // Removidas: porta gótica fechada sem colisão/abertura, ponte aérea, bloco de túnel e nichos soltos.
            // =========================================================================
            const KharDunCenarioCEpicZone Z4 = KharDunCenarioCEpicZone.SubterraneanWaters;
            // Entrada das Galerias Alagadas emoldurada por 2 colunas coríntias abertas (passagem 100% livre!)
            Add("Z4_GatePillar_WatersN", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 117.6f, 32.6f, 0f, 5.2f);
            Add("Z4_GatePillar_WatersS", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 117.6f, 39.4f, 0f, 5.2f);
            Add("Z4_Stalagmite_NorthPassN", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_stalagmite_a", 116.5f, 18.1f, 25f, 3.6f, -0.08f);
            Add("Z4_Basalt_SouthPassS", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_basalt_columns", 116.5f, 53.9f, -15f, 4.2f, -0.10f);
            // Dutos & Desaguadouros de Aqueduto embutidos nas paredes sobre as piscinas naturais!
            Add("Z4_Aqueduct_OutfallCenterNW", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_duct_outfall_wall", 93.0f, 27.4f, 180f, 4.0f, -0.10f);
            Add("Z4_Aqueduct_OutfallCenterSE", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_duct_outfall_wall", 108.0f, 44.6f, 0f, 4.0f, -0.10f);
            Add("Z4_Aqueduct_PipesNorthLake", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_duct_pipes_wall", 91.0f, 8.2f, 180f, 4.6f, -0.10f);
            Add("Z4_Aqueduct_PipesSouthLake", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_duct_pipes_wall", 88.6f, 64.4f, 0f, 4.6f, -0.10f);
            // Ilha Central do Salão das Águas: Monumento Astrolábio + 4 Colunas Coríntias simétricas em piso SECO!
            Add("Z4_Monument_SovereignAstrolabe", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument", 97.0f, 35.9f, 0f, 4.0f, -0.04f, "cyan", 10f);
            Add("Z4_Pillar_IslandNW", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 96.4f, 32.6f, 0f, 4.8f);
            Add("Z4_Pillar_IslandNE", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 105.6f, 32.6f, 0f, 4.8f);
            Add("Z4_Pillar_IslandSW", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 96.4f, 39.2f, 0f, 4.8f);
            Add("Z4_Pillar_IslandSE", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 105.6f, 38.7f, 0f, 4.8f);
            Add("Z4_FloorGrate_WaterBridgeN", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "Models/KharDun/floor_inscription_tablet", 100.0f, 26.0f, 90f, 0.22f, 0.02f);
            Add("Z4_FloorGrate_WaterBridgeS", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "Models/KharDun/floor_inscription_tablet", 98.0f, 47.0f, 90f, 0.22f, 0.02f);
            Add("Z4_LanternCage_WatersEast", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 112.5f, 32.0f, 0f, 2.6f);
            Add("Z4_LanternCage_WatersWest", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 89.2f, 40.5f, 90f, 2.6f);
            // Marcos cristalinos dos corredores dos Baús Profundos Norte e Sul (sem nichos flutuantes!)
            Add("Z4_CrystalPillar_DeepNorth", Z4, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/arena_pilar_cristal", 99.0f, 8.8f, 0f, 3.8f);
            Add("Z4_CrystalPillar_DeepSouth", Z4, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/arena_pilar_cristal", 94.2f, 64.4f, 0f, 3.8f);
            // Posto de Pesquisa Subterrâneo encostado nas margens secas (narrativa ambiental limpa!)
            Add("Z4_Tech_AstralBeaconNorth", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon", 80.4f, 20.6f, 45f, 2.88f, -0.05f, "cyan", 14f);
            Add("Z4_Tech_ArmillarySouth", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere", 111.5f, 50.4f, -30f, 3.1f, -0.05f, "cyan", 12f);
            Add("Z4_Outpost_TacticalDeskS", Z4, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Hangar/Props/hangar_tactical_desk", 111.8f, 62.8f, -130f, 1.35f);
            Add("Z4_Outpost_ForgeConsoleS", Z4, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Hangar/Props/hangar_forge_console", 113.0f, 60.5f, -90f, 1.85f);
            Add("Z4_WaterBasin_NorthWing", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_water_basin", 111.8f, 12.6f, 20f, 1.25f);
            // Flora Aquática Bioluminescente & Plantaçãozinha de Cogumelos ao Redor de TODAS as Lagoas Subterrâneas!
            // — Lagoa 4A: Bacia NO do Salão Central das Águas (gx 90..96, gy 28..32)
            Add("Z4_BioMush_WatersCenter", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 89.0f, 32.6f, -40f, 1.15f, -0.04f, "cyan");
            Add("Z4_GroveMush_SalaoNO_W1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 88.8f, 30.8f, 25f, 0.92f, -0.04f, "cyan");
            Add("Z4_GroveMush_SalaoNO_W2", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 88.9f, 29.0f, 105f, 0.86f, -0.04f);
            Add("Z4_GroveMush_SalaoNO_N1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 88.8f, 28.1f, 165f, 1.05f, -0.04f, "violet");
            Add("Z4_GroveMush_SalaoNO_N2", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 96.8f, 28.0f, -75f, 1.02f, -0.04f, "cyan");
            Add("Z4_GroveMush_SalaoNO_E1", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 97.2f, 29.6f, 55f, 0.90f, -0.04f);
            Add("Z4_GroveMush_SalaoNO_S1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 91.2f, 33.6f, 15f, 0.88f, -0.04f, "cyan");
            Add("Z4_GroveFlower_SalaoNO_S2", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_flower_alien_01", 93.2f, 33.4f, -30f, 1.12f, -0.04f, "cyan");
            // — Lagoa 4B: Bacia SE do Salão Central das Águas (gx 104..111, gy 40..44)
            Add("Z4_GroveMush_SalaoSE_W1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 103.3f, 42.2f, 40f, 1.08f, -0.04f, "cyan");
            Add("Z4_GroveMush_SalaoSE_S1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 103.3f, 44.2f, 145f, 0.94f, -0.04f, "violet");
            Add("Z4_GroveMush_SalaoSE_S2", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 109.8f, 38.7f, -110f, 0.96f, -0.04f, "cyan");
            Add("Z4_GroveMush_SalaoSE_E1", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 112.0f, 40.8f, 70f, 0.92f, -0.04f);
            Add("Z4_GroveFlower_SalaoSE_N1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_flower_alien_02", 108.4f, 39.2f, -15f, 1.18f, -0.04f, "violet");
            // — Lagoa 4C: Lago Raso da Ala Norte Alagada (gx 90..97, gy 11..19)
            Add("Z4_AlienFlower_NorthA", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_flower_alien_01", 89.8f, 20.4f, 30f, 1.25f, -0.04f, "cyan");
            Add("Z4_GroveMush_NorthLake_W1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 89.2f, 12.6f, 65f, 1.04f, -0.04f, "cyan");
            Add("Z4_GroveMush_NorthLake_W2", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 89.1f, 16.0f, -20f, 0.96f, -0.04f, "violet");
            Add("Z4_GroveMush_NorthLake_S1", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 92.6f, 20.2f, 130f, 0.92f, -0.04f);
            Add("Z4_GroveMush_NorthLake_SE", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 96.4f, 20.1f, -95f, 1.12f, -0.04f, "cyan");
            Add("Z4_GroveMush_NorthLake_E1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 97.8f, 14.4f, 10f, 0.98f, -0.04f, "cyan");
            Add("Z4_GroveFlower_NorthLake_N1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_flower_alien_02", 93.4f, 10.2f, 160f, 1.15f, -0.04f, "cyan");
            // — Lagoa 4D: Espelho d'Água da Ala Sul Submersa (gx 91..97, gy 53..62)
            Add("Z4_AlienFlower_SouthB", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_flower_alien_02", 89.8f, 52.4f, 145f, 1.28f, -0.04f, "violet");
            Add("Z4_GroveMush_SouthLake_W1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 90.2f, 55.8f, 45f, 1.06f, -0.04f, "cyan");
            Add("Z4_GroveMush_SouthLake_W2", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 90.3f, 59.6f, -55f, 0.95f, -0.04f, "violet");
            Add("Z4_GroveMush_SouthLake_S1", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 93.6f, 62.8f, 95f, 0.94f, -0.04f);
            Add("Z4_GroveMush_SouthLake_E1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 97.6f, 61.6f, -140f, 1.08f, -0.04f, "cyan");
            Add("Z4_GroveMush_SouthLake_NE", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 97.4f, 53.0f, 20f, 0.90f, -0.04f, "cyan");
            Add("Z4_BioMush_SouthLake", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 77.6f, 61.5f, 75f, 1.20f, -0.04f, "cyan");
            Add("Z4_CaveMush_NorthCorner", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 112.4f, 10.2f, 110f, 1.10f);
            Add("Z4_CaveFlora_WatersSE", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_flora", 111.5f, 43.2f, -25f, 1.25f);
            Add("Z4_Crystal_WatersEastN", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 112.0f, 27.8f, 40f, 2.4f, -0.08f, "cyan");
            Add("Z4_Crystal_NorthWingW", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 79.2f, 9.6f, 130f, 2.3f, -0.08f, "violet");
            Add("Z4_Crystal_SouthWingW", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 77.5f, 50.6f, -55f, 2.4f, -0.08f, "cyan");
            Add("Z4_Debris_WatersBridge", Z4, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_debris_16", 86.2f, 22.4f, 80f, 1.65f);

            // =========================================================================
            // ZONA 5 — ABISMO DOS CRISTAIS & AVENIDA DO COLOSSO (LIMPO & ÉPICO, gx 27..72)
            // Removidos: caixote Portão de Luz solto, vitrais fechados flutuantes, pontes em piso plano e portal falso.
            // =========================================================================
            const KharDunCenarioCEpicZone Z5 = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue;
            // Entrada do Abismo dos Cristais emoldurada por 2 pilares da serpente nas margens laterais
            Add("Z5_Gate_SerpentPillarN", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_pillar", 72.0f, 32.6f, 90f, 4.8f, -0.08f);
            Add("Z5_Gate_SerpentPillarS", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_pillar", 72.0f, 39.4f, 90f, 4.8f, -0.08f);
            // Câmara dos Cristais Gigantes: nichos naturais de cristal + obeliscos + instrumentos em piso seco
            Add("Z5_Crystal_ChamberNorthWall", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 57.0f, 28.6f, 25f, 2.8f, -0.08f, "violet");
            Add("Z5_Crystal_ChamberSouthWall", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 57.0f, 43.4f, -155f, 2.8f, -0.08f, "cyan");
            Add("Z5_Obelisk_CrystalChamberNE", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk", 65.8f, 29.0f, -45f, 4.4f, -0.06f, "cyan", 8f);
            Add("Z5_Obelisk_CrystalChamberSW", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk", 47.4f, 43.0f, 135f, 4.4f, -0.06f, "violet", -8f);
            Add("Z5_Tech_HoloPillarChamber", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar", 66.8f, 34.0f, 0f, 3.6f, -0.05f, "cyan", 10f);
            Add("Z5_Tech_BrassTelescopeN", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Tech/tech_astral_brass_telescope", 50.8f, 34.8f, 120f, 2.8f);
            // Galeria Cristalina Norte & Lago Subterrâneo Sul: Ruínas da Serpente encostadas nas paredes!
            Add("Z5_SerpentArch_NorthWing", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_wall_arch", 50.0f, 9.2f, 180f, 5.4f, -0.10f);
            Add("Z5_SerpentBroken_NorthWing", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_wall_broken", 33.2f, 10.2f, 90f, 4.4f, -0.10f);
            Add("Z5_SerpentRibs_NorthLake", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_ribs", 64.0f, 19.7f, -35f, 3.8f, -0.10f);
            Add("Z5_SerpentArch_SouthLake", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_wall_arch", 50.0f, 63.8f, 0f, 5.4f, -0.10f);
            Add("Z5_SerpentRibs_SouthLake", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_ribs", 33.9f, 63.2f, 45f, 3.28f, -0.10f);
            Add("Z5_PrismPedestal_AbyssNorth", Z5, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_prism_pedestal", 42.4f, 8.6f, 0f, 2.8f);
            Add("Z5_PrismPedestal_AbyssSouth", Z5, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_prism_pedestal", 44.8f, 63.8f, 180f, 2.8f);
            Add("Z5_Crystal_NorthAbyss", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 63.6f, 9.2f, 20f, 2.7f, -0.08f, "violet");
            Add("Z5_Crystal_SouthAbyss", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 63.6f, 51.0f, 140f, 2.6f, -0.08f, "cyan");
            Add("Z5_AlienFlower_AbyssSouth", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_flower_alien_01", 34.4f, 54.0f, 60f, 1.32f, -0.04f, "violet");
            // Plantaçãozinha de cogumelos bioluminescentes no Espelho Cristalino Norte (gx 46..54, gy 12..21)
            Add("Z5_GroveMush_AbyssN_W1", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 45.4f, 13.8f, 35f, 1.05f, -0.04f, "cyan");
            Add("Z5_GroveMush_AbyssN_W2", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 44.8f, 19.2f, -50f, 0.96f, -0.04f, "violet");
            Add("Z5_GroveMush_AbyssN_E1", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 54.6f, 12.6f, 125f, 0.92f, -0.04f);
            Add("Z5_GroveMush_AbyssN_S1", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 51.2f, 21.8f, -15f, 1.02f, -0.04f, "cyan");
            // Plantaçãozinha de cogumelos e flores no Grande Lago Subterrâneo Sul (gx 36..47, gy 51..61)
            Add("Z5_GroveMush_AbyssS_W1", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 35.2f, 51.8f, 80f, 1.02f, -0.04f, "cyan");
            Add("Z5_GroveMush_AbyssS_W2", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 35.3f, 58.2f, -35f, 1.12f, -0.04f, "violet");
            Add("Z5_GroveMush_AbyssS_S1", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 39.4f, 61.8f, 150f, 0.96f, -0.04f);
            Add("Z5_GroveMush_AbyssS_S2", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 44.2f, 61.6f, -110f, 1.05f, -0.04f, "cyan");
            Add("Z5_GroveMush_AbyssS_E1", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 47.6f, 52.8f, 20f, 0.98f, -0.04f, "cyan");
            Add("Z5_GroveFlower_AbyssS_E2", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_flower_alien_02", 47.8f, 58.6f, -75f, 1.22f, -0.04f, "violet");
            // AVENIDA & ARENA AMPLIADA DO BESOURO DE CRISTAL ALFA (gx 21..38, gy 25..47 — centro 29,36 100% livre!)
            Add("Z5_Avenue_GuardianEastN", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 37.2f, 25.4f, 180f, 4.0f);
            Add("Z5_Avenue_GuardianEastS", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 37.2f, 46.6f, 0f, 4.0f);
            Add("Z5_Avenue_GuardianWestN", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 22.8f, 25.6f, 180f, 4.2f);
            Add("Z5_Avenue_GuardianWestS", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 22.8f, 46.4f, 0f, 4.2f);
            Add("Z5_Avenue_SwordRockN", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_a", 29.5f, 25.8f, 165f, 4.3f);
            Add("Z5_Avenue_SwordRockS", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_b", 29.5f, 45.4f, -15f, 4.3f);
            Add("Z5_Avenue_LightPillarN", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/cavern_light_pillar_4sides", 33.8f, 25.4f, 0f, 3.8f);
            Add("Z5_Avenue_LightPillarS", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/cavern_light_pillar_4sides", 33.8f, 46.6f, 0f, 3.8f);
            Add("Z5_Avenue_LampWest", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 21.4f, 29.8f, 90f, 3.7f);
            Add("Z5_Avenue_LampWestS", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 21.4f, 42.2f, 90f, 3.7f);

            // =========================================================================
            // ZONA 6 — SANTUÁRIO DO CHECKPOINT (45,36) & CIDADELA FINAL DO BOSS
            // (Checkpoint seguro ANTES do Mini-Chefe 29,36 | Gate0 x=20,y=33..38 | Boss 11,36)
            // =========================================================================
            const KharDunCenarioCEpicZone Z6 = KharDunCenarioCEpicZone.FinalBossCitadel;
            Add("Z6_Vestibule_SentinelNorth", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 42.6f, 32.4f, 180f, 4.1f);
            Add("Z6_Vestibule_SentinelSouth", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 42.6f, 39.6f, 0f, 4.1f);
            Add("Z6_Vestibule_LanternCageNE", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 47.8f, 33.0f, -135f, 2.75f);
            Add("Z6_Vestibule_LanternCageSE", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 48.2f, 39.4f, -45f, 2.75f);
            Add("Z6_Vestibule_AmberCrystalNW", Z6, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Stage01Props/prop_orange_crystal_05", 37.4f, 28.6f, 40f, 2.4f, -0.06f, "amber");
            Add("Z6_Vestibule_SwordRelicSW", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_b", 36.4f, 43.4f, 35f, 3.2f);
            Add("Z6_Vestibule_FloorInscription", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "Models/KharDun/floor_inscription_tablet", 41.2f, 36.0f, 90f, 0.20f, 0.02f);

            // Cidadela Final do Colosso (APENAS perímetro externo — 100% da arena de luta livre!)
            Add("Z6_Citadel_BasaltNorthW", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_basalt_columns", 8.2f, 17.1f, 180f, 4.65f, -0.12f);
            Add("Z6_Citadel_BasaltNorthE", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_basalt_columns", 15.1f, 17.4f, 160f, 4.65f, -0.12f);
            Add("Z6_Citadel_BasaltSouthW", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_basalt_columns", 7.8f, 54.9f, 10f, 4.65f, -0.12f);
            Add("Z6_Citadel_BasaltSouthE", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_basalt_columns", 15.8f, 54.2f, -25f, 4.65f, -0.12f);
            Add("Z6_Citadel_SerpentAltarNorth", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/VaelMora/Map/vm_serpent_altar", 11.6f, 16.8f, 180f, 3.6f, -0.08f);
            Add("Z6_Citadel_SerpentAltarSouth", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/VaelMora/Map/vm_serpent_altar", 11.6f, 55.2f, 0f, 3.6f, -0.08f);
            Add("Z6_Citadel_SerpentPillarWestN", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/VaelMora/Map/vm_serpent_pillar", 3.4f, 27.0f, 90f, 5.2f, -0.08f);
            Add("Z6_Citadel_SerpentPillarWestS", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/VaelMora/Map/vm_serpent_pillar", 3.4f, 41.0f, 90f, 5.2f, -0.08f);
            Add("Z6_Citadel_GuardianEastN", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 18.3f, 27.2f, -90f, 4.6f);
            Add("Z6_Citadel_GuardianEastS", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 18.3f, 44.8f, -90f, 4.6f);
            Add("Z6_Citadel_ColossusBladeNE", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_sword_rock_a", 17.8f, 20.2f, -120f, 5.0f);
            Add("Z6_Citadel_ColossusBladeNW", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_sword_rock_b", 4.0f, 24.5f, 90f, 3.75f);
            Add("Z6_Citadel_ColossusBladeSE", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_sword_rock_a", 18.6f, 51.0f, -55f, 4.8f);
            Add("Z6_Citadel_MagmaCrystalA", Z6, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Stage01Props/prop_orange_crystal_03", 5.4f, 44.2f, 20f, 2.8f, -0.06f, "amber");
            Add("Z6_Citadel_MagmaCrystalB", Z6, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Stage01Props/prop_orange_crystal_06", 4.2f, 55.4f, 155f, 2.9f, -0.06f, "amber");
            Add("Z6_Citadel_CrystalNorthRim", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 15.0f, 20.4f, -40f, 2.8f, -0.08f, "violet");
            Add("Z6_Citadel_CrystalWestRim", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 3.6f, 34.0f, 90f, 2.9f, -0.08f, "cyan");
            Add("Z6_Gallery_EscapeArch", Z6, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/arena_passagem_arco", 27.5f, 51.5f, 90f, 5.4f, -0.10f);

            // =========================================================================
            // KIT FASE 1 DRIVE (COBERTURA DAS 6 ZONAS — resolve Drive FBX em runtime
            // via DriveAssetId, com ResourcePath apontando para fallback verificado!)
            // =========================================================================
            // Z1 — Entrada Leste
            AddDrive("Z1_Drive_WaystoneSign", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "clt_waystone_signpost", 171.2f, 30.8f, -120f, 2.2f);
            AddDrive("Z1_Drive_RubbleSkirt", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "cav_rubble_cavein_skirt", 163.6f, 31.8f, 90f, 1.8f, -0.10f);

            // Z2 — Cidade do Koor (tendas, barris, lanternas e fogueira)
            AddDrive("Z2_Drive_CampTent", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CityLandmark,
                "clt_explorer_camp_tent", 164.2f, 51.4f, -145f, 2.8f);
            AddDrive("Z2_Drive_BarrelsCrates", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CityLandmark,
                "clt_supply_barrels_crates", 159.8f, 43.2f, 20f, 1.25f);
            AddDrive("Z2_Drive_IronLantern", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CityLandmark,
                "clt_iron_lantern_post", 149.2f, 42.0f, 90f, 3.1f);
            AddDrive("Z2_Drive_FirePit", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CityLandmark,
                "kd_stone_fire_pit", 157.8f, 50.8f, 0f, 0.85f);
            // Vignette central equilibrada da praça do Koor (bazar/lanterna/barris sem bloquear rotas)
            AddDrive("Z2_Drive_CentralFirePit", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CityLandmark,
                "kd_stone_fire_pit", 154.0f, 49.0f, 18f, 0.90f);
            AddDrive("Z2_Drive_CentralCrates", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CityLandmark,
                "clt_supply_barrels_crates", 149.2f, 50.8f, 42f, 1.20f);
            AddDrive("Z2_Drive_CentralLantern", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CityLandmark,
                "clt_iron_lantern_post", 154.4f, 44.2f, -15f, 3.0f);

            // Z3 — Galerias & Salão dos Ecos (escoras de madeira, trilhos, vagoneta e cogumelos)
            AddDrive("Z3_Drive_MineBrace", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "cav_timber_mine_brace", 125.0f, 28.1f, 0f, 3.8f);
            AddDrive("Z3_Drive_MineRail", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "cav_mine_rail_straight_4m", 125.5f, 36.0f, 90f, 0.16f, 0.02f);
            AddDrive("Z3_Drive_MineCart", Z3, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "cav_mine_cart_derailed", 124.2f, 18.2f, 35f, 1.45f);
            AddDrive("Z3_Drive_MushroomEcho", Z3, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "kd_mushroom_cluster", 122.2f, 50.6f, 110f, 0.92f, -0.04f, "cyan");

            // Z4 — Galerias das Águas Subterrâneas (escoras, trilhos, vagoneta, veio de cristal e cogumelos)
            AddDrive("Z4_Drive_MineBraceN", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "cav_timber_mine_brace", 108.4f, 10.6f, 90f, 3.9f);
            AddDrive("Z4_Drive_MineRailS", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "cav_mine_rail_straight_4m", 106.0f, 51.0f, 0f, 0.16f, 0.0f);
            AddDrive("Z4_Drive_MineCartS", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "cav_mine_cart_derailed", 109.6f, 52.8f, -40f, 1.50f, -0.08f);
            AddDrive("Z4_Drive_CrystalWallVein", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "cav_crystal_wall_vein", 84.2f, 22.4f, 180f, 2.8f, -0.08f, "cyan");
            AddDrive("Z4_Drive_MushroomPool", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "kd_mushroom_cluster", 83.6f, 18.6f, 45f, 0.95f, -0.04f, "cyan");

            // Z5 — Abismo dos Cristais (santuário fóssil, cristais iridescentes/violetas e cogumelos)
            AddDrive("Z5_Drive_BoneFossilShrine", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "cav_bone_fossil_shrine", 36.2f, 10.6f, 135f, 3.0f);
            AddDrive("Z5_Drive_CrystalIrid", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "kd_crystal_iridescent", 58.1f, 41.1f, -35f, 2.7f, -0.08f, "cyan");
            AddDrive("Z5_Drive_CrystalViolet", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "kd_crystal_violet", 54.2f, 28.3f, 55f, 2.6f, -0.08f, "violet");
            AddDrive("Z5_Drive_MushroomAbyss", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "kd_mushroom_cluster", 59.2f, 41.7f, 160f, 0.96f, -0.04f, "violet");

            // Z6 — Cidadela Final do Boss (braseiros, arandelas, basalto, obeliscos de Xulazar, altar e ânforas — perímetro livre!)
            AddDrive("Z6_Drive_BrazierFireN", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "int_standing_brazier_fire", 18.6f, 31.2f, -90f, 2.15f, -0.04f);
            AddDrive("Z6_Drive_BrazierFireS", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "int_standing_brazier_fire", 18.6f, 40.8f, -90f, 2.15f, -0.04f);
            AddDrive("Z6_Drive_ChainedSconceN", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "int_chained_column_sconce", 18.8f, 24.0f, -90f, 3.6f, -0.05f);
            AddDrive("Z6_Drive_ChainedSconceS", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "int_chained_column_sconce", 18.8f, 48.0f, -90f, 3.6f, -0.05f);
            AddDrive("Z6_Drive_SanctuaryBraziersN", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "kd_sanctuary_braziers", 4.8f, 29.8f, 90f, 2.0f, -0.04f);
            AddDrive("Z6_Drive_SanctuaryBraziersS", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "kd_sanctuary_braziers", 4.8f, 38.2f, 90f, 2.0f, -0.04f);
            AddDrive("Z6_Drive_BasaltWallN", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "kd_basalt_column_wall", 3.6f, 17.6f, 180f, 4.65f, -0.14f);
            AddDrive("Z6_Drive_BasaltWallS", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "kd_basalt_column_wall", 15.2f, 51.2f, 90f, 4.6f, -0.14f);
            AddDrive("Z6_Drive_ObeliskXulazarN", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "kd_obelisk_xulazar", 15.8f, 22.8f, 180f, 5.2f, -0.08f);
            AddDrive("Z6_Drive_ObeliskXulazarS", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "kd_obelisk_xulazar", 15.8f, 49.2f, 0f, 5.2f, -0.08f);
            AddDrive("Z6_Drive_AltarDaisVestibule", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "int_ritual_altar_dais", 45.0f, 32.8f, 180f, 1.80f, -0.04f);
            AddDrive("Z6_Drive_AmphoraVestibule", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "clt_mystic_amphora_candles", 40.2f, 37.8f, 45f, 1.15f, -0.03f);

            return list;
        }

        public static IReadOnlyList<KharDunCenarioCEpicLightSpec> BuildAccentLights()
        {
            return new[]
            {
                // Cidade do Koor — leitura limpa e equilibrada: foco quente na Oficina/Forja do Anão × cristais frios na fonte e corredor
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_KoorBazaarWarm", Zone = KharDunCenarioCEpicZone.CidadeDoKoor, GridX = 157.0f, GridY = 46.5f, HeightAboveFloor = 5.0f, R = 1.00f, G = 0.78f, B = 0.44f, Intensity = 15.0f, Range = 28f, PulseCrystal = false },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_KoorFountainCyan", Zone = KharDunCenarioCEpicZone.CidadeDoKoor, GridX = 150.2f, GridY = 46.8f, HeightAboveFloor = 4.6f, R = 0.42f, G = 0.88f, B = 1.00f, Intensity = 11.5f, Range = 24f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_KoorForgeAmber", Zone = KharDunCenarioCEpicZone.CidadeDoKoor, GridX = 162.8f, GridY = 45.0f, HeightAboveFloor = 4.8f, R = 1.00f, G = 0.68f, B = 0.34f, Intensity = 13.5f, Range = 26f, PulseCrystal = false },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_KoorEntryCorridor", Zone = KharDunCenarioCEpicZone.EntryTunnel, GridX = 167.5f, GridY = 34.5f, HeightAboveFloor = 5.0f, R = 0.70f, G = 0.84f, B = 1.00f, Intensity = 11.5f, Range = 24f, PulseCrystal = false },
                // Salão dos Ecos
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_EchoHallCenter", Zone = KharDunCenarioCEpicZone.LoopsAndEchoHall, GridX = 128.0f, GridY = 36.0f, HeightAboveFloor = 5.4f, R = 0.56f, G = 0.78f, B = 1.00f, Intensity = 15.5f, Range = 30f, PulseCrystal = true },
                // Galerias das Águas Subterrâneas
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersGateApproach", Zone = KharDunCenarioCEpicZone.LoopsAndEchoHall, GridX = 121.0f, GridY = 36.0f, HeightAboveFloor = 5.2f, R = 0.62f, G = 0.80f, B = 1.00f, Intensity = 12.5f, Range = 26f, PulseCrystal = false },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersGateEast", Zone = KharDunCenarioCEpicZone.SubterraneanWaters, GridX = 114.0f, GridY = 36.0f, HeightAboveFloor = 5.2f, R = 0.38f, G = 0.88f, B = 1.00f, Intensity = 16.0f, Range = 30f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersAstrolabe", Zone = KharDunCenarioCEpicZone.SubterraneanWaters, GridX = 99.0f, GridY = 36.5f, HeightAboveFloor = 5.5f, R = 0.45f, G = 0.92f, B = 1.00f, Intensity = 14.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersNorthLake", Zone = KharDunCenarioCEpicZone.SubterraneanWaters, GridX = 95.0f, GridY = 15.0f, HeightAboveFloor = 5.2f, R = 0.36f, G = 0.90f, B = 1.00f, Intensity = 13.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersSouthLake", Zone = KharDunCenarioCEpicZone.SubterraneanWaters, GridX = 95.0f, GridY = 57.0f, HeightAboveFloor = 5.2f, R = 0.42f, G = 0.86f, B = 1.00f, Intensity = 13.0f, Range = 28f, PulseCrystal = true },
                // Abismo dos Cristais & Avenida do Colosso
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_PortalOfLight", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 76.0f, GridY = 36.0f, HeightAboveFloor = 5.4f, R = 0.70f, G = 0.62f, B = 1.00f, Intensity = 13.5f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_CrystalCathedral", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 57.0f, GridY = 36.0f, HeightAboveFloor = 5.6f, R = 0.68f, G = 0.56f, B = 1.00f, Intensity = 14.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_AbyssNorthGallery", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 50.0f, GridY = 16.0f, HeightAboveFloor = 5.2f, R = 0.42f, G = 0.92f, B = 1.00f, Intensity = 13.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_AbyssSouthLake", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 48.0f, GridY = 56.0f, HeightAboveFloor = 5.2f, R = 0.36f, G = 0.90f, B = 1.00f, Intensity = 13.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_ColossusAvenue", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 29.0f, GridY = 36.0f, HeightAboveFloor = 5.6f, R = 0.86f, G = 0.58f, B = 1.00f, Intensity = 14.0f, Range = 28f, PulseCrystal = true },
                // Vestíbulo Final (Santuário seguro do Checkpoint ANTES do Mini-Chefe — iluminação dourada-ciano épica!)
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_FinalVestibuleWarm", Zone = KharDunCenarioCEpicZone.FinalBossCitadel, GridX = 45.0f, GridY = 36.0f, HeightAboveFloor = 5.4f, R = 1.00f, G = 0.76f, B = 0.42f, Intensity = 12.5f, Range = 24f, PulseCrystal = false },
            };
        }

        /// <summary>
        /// True para flora/cogumelos delicados de margem de lagoa (andáveis, sem colisão, podem formar plantaçãozinha orgânica).
        /// </summary>
        public static bool IsWalkableFloraOrMushroomPath(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return false;
            string low = resourcePath.ToLowerInvariant();
            if (low.Contains("planter")) return false; // vaso/floreira pesada de pedra tem colisão sólida!
            return low.Contains("mushroom") || low.Contains("flower") || low.Contains("cave_flora") || low.Contains("grass");
        }

        /// <summary>
        /// True para pontes, escadas ou rampas 3D elevadas (ex.: <c>vm_marble_bridge</c>, <c>arch_bridge_ornate</c>,
        /// <c>prop_stone_stairs</c>, <c>arch_stairs_grand</c>), excluindo grades/mosaicos planos de piso.
        /// Nunca devem usar <see cref="KharDunCenarioCPropRole.OverheadArch"/> (que remove o deck caminhável)
        /// nem atravessar corredores planos onde enterrariam personagens/inimigos dentro dos degraus.
        /// </summary>
        public static bool IsBridgeOrStairAssetPath(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return false;
            string low = resourcePath.ToLowerInvariant();
            if (low.Contains("floor_bridge_grate") || low.Contains("floor_grate") || low.Contains("floor_inlay"))
                return false;
            return low.Contains("stair")
                || low.Contains("escada")
                || low.Contains("ramp")
                || low.Contains("bridge")
                || low.Contains("crystal_steps");
        }

        public const float DefaultFallbackHalfExtentMeters = 0.95f;
        public const float MinSolidObbGapMeters = 0.25f;
        public const float MinFloraObbGapMeters = 0.05f;

        /// <summary>
        /// Dimensões brutas (X, Y, Z) medidas em Blender 4.0.2 (eixos convertidos para Unity Y-up)
        /// de todos os 73 modelos 3D efetivos (Drive + nativos/AureaNexo/VaelMora/Ship/Hangar/Stage01Props)
        /// usados no Cenário C. Modelos futuros ausentes desta tabela caem no raio padrão seguro
        /// (<see cref="DefaultFallbackHalfExtentMeters"/>).
        /// </summary>
        private static readonly Dictionary<string, (float X, float Y, float Z)> MeasuredModelRawSizes =
            new Dictionary<string, (float X, float Y, float Z)>(StringComparer.OrdinalIgnoreCase)
            {
                { "Models/AureaNexo/Architecture/arch_duct_outfall_wall", (10.000f, 6.564f, 3.892f) },
                { "Models/AureaNexo/Architecture/arch_duct_pipes_wall", (8.999f, 6.215f, 2.500f) },
                { "Models/AureaNexo/Architecture/arch_floor_bridge_grate", (10.000f, 1.756f, 10.260f) },
                { "Models/AureaNexo/Architecture/arch_floor_star_inlay", (10.000f, 1.406f, 9.917f) },
                { "Models/AureaNexo/Architecture/arch_pillar_corinthian", (3.226f, 9.000f, 3.273f) },
                { "Models/AureaNexo/Props/prop_crystal_lantern_cage", (1.636f, 2.401f, 1.507f) },
                { "Models/AureaNexo/Props/prop_district_crystal_fountain", (6.799f, 4.480f, 6.768f) },
                { "Models/AureaNexo/Props/prop_energy_floor_grate", (4.800f, 1.454f, 4.605f) },
                { "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk", (20.045f, 28.009f, 19.855f) },
                { "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", (1.174f, 5.210f, 2.107f) },
                { "Models/AureaNexo/Props/prop_winged_guardian_statue", (4.744f, 6.799f, 4.910f) },
                { "Models/AureaNexo/Tech/tech_astral_brass_telescope", (2.039f, 3.599f, 3.665f) },
                { "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon", (4.599f, 2.044f, 4.599f) },
                { "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere", (6.366f, 9.500f, 6.366f) },
                { "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar", (2.357f, 2.400f, 1.626f) },
                { "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument", (11.485f, 16.501f, 11.485f) },
                { "Models/EnvironmentKit/Phase1/cav_bone_fossil_shrine", (2.960f, 2.137f, 2.360f) },
                { "Models/EnvironmentKit/Phase1/cav_crystal_wall_vein", (2.893f, 2.747f, 1.705f) },
                { "Models/EnvironmentKit/Phase1/cav_mine_cart_derailed", (1.871f, 1.480f, 1.734f) },
                { "Models/EnvironmentKit/Phase1/cav_mine_rail_straight_4m", (4.000f, 0.240f, 1.500f) },
                { "Models/EnvironmentKit/Phase1/cav_rubble_cavein_skirt", (3.800f, 1.300f, 1.600f) },
                { "Models/EnvironmentKit/Phase1/cav_timber_mine_brace", (3.964f, 4.389f, 1.391f) },
                { "Models/EnvironmentKit/Phase1/clt_explorer_camp_tent", (3.591f, 2.340f, 3.719f) },
                { "Models/EnvironmentKit/Phase1/clt_iron_lantern_post", (1.361f, 3.512f, 0.860f) },
                { "Models/EnvironmentKit/Phase1/clt_mystic_amphora_candles", (1.912f, 1.292f, 2.010f) },
                { "Models/EnvironmentKit/Phase1/clt_supply_barrels_crates", (2.415f, 1.453f, 1.711f) },
                { "Models/EnvironmentKit/Phase1/clt_waystone_signpost", (1.956f, 3.123f, 1.622f) },
                { "Models/EnvironmentKit/Phase1/int_chained_column_sconce", (1.586f, 4.500f, 1.688f) },
                { "Models/EnvironmentKit/Phase1/int_ritual_altar_dais", (3.141f, 2.445f, 2.587f) },
                { "Models/EnvironmentKit/Phase1/int_standing_brazier_fire", (1.429f, 2.402f, 1.429f) },
                { "Models/EnvironmentKit/Phase1/kd_basalt_column_wall", (4.241f, 7.301f, 7.559f) },
                { "Models/EnvironmentKit/Phase1/kd_crystal_iridescent", (1.997f, 1.947f, 1.998f) },
                { "Models/EnvironmentKit/Phase1/kd_crystal_violet", (0.970f, 1.125f, 0.857f) },
                { "Models/EnvironmentKit/Phase1/kd_mushroom_cluster", (1.374f, 2.000f, 1.148f) },
                { "Models/EnvironmentKit/Phase1/kd_obelisk_xulazar", (3.034f, 6.950f, 2.977f) },
                { "Models/EnvironmentKit/Phase1/kd_sanctuary_braziers", (3.298f, 2.400f, 1.339f) },
                { "Models/EnvironmentKit/Phase1/kd_stone_fire_pit", (1.448f, 0.388f, 1.433f) },
                { "Models/Hangar/Props/hangar_forge_console", (0.896f, 1.078f, 2.099f) },
                { "Models/Hangar/Props/hangar_tactical_desk", (1.902f, 3.022f, 3.980f) },
                { "Models/KharDun/cavern_light_pillar_4sides", (1.996f, 3.982f, 1.996f) },
                { "Models/KharDun/floor_inscription_tablet", (0.714f, 0.062f, 0.440f) },
                { "Models/KharDun/prop_basalt_columns", (1.925f, 1.892f, 1.652f) },
                { "Models/KharDun/prop_cave_flora", (1.947f, 1.784f, 1.562f) },
                { "Models/KharDun/prop_cave_mushrooms", (1.758f, 2.004f, 1.234f) },
                { "Models/KharDun/prop_crystal_cluster", (1.905f, 1.649f, 1.996f) },
                { "Models/KharDun/prop_rock_cluster", (1.929f, 0.964f, 1.198f) },
                { "Models/KharDun/prop_stalagmite_a", (1.935f, 1.870f, 1.878f) },
                { "Models/KharDun/prop_stalagmite_b", (1.819f, 2.010f, 1.149f) },
                { "Models/KharDun/prop_sword_rock_a", (1.554f, 1.926f, 1.337f) },
                { "Models/KharDun/prop_sword_rock_b", (1.945f, 1.306f, 1.534f) },
                { "Models/KharDun/prop_water_basin", (2.018f, 0.510f, 1.992f) },
                { "Models/Props/ore_pile_unit", (0.369f, 0.298f, 0.378f) },
                { "Models/Props/resource_source_metals", (1.779f, 1.456f, 1.939f) },
                { "Models/Ship/prop_dwarf_blacksmith_anvil", (1.798f, 0.920f, 0.746f) },
                { "Models/Ship/prop_dwarf_merchant_counter", (1.053f, 1.195f, 2.208f) },
                { "Models/Stage01Props/prop_flower_alien_01", (0.548f, 1.250f, 0.530f) },
                { "Models/Stage01Props/prop_flower_alien_02", (0.978f, 1.350f, 1.045f) },
                { "Models/Stage01Props/prop_mushroom_bio_01", (1.339f, 1.101f, 1.850f) },
                { "Models/Stage01Props/prop_mushroom_bio_02", (2.100f, 1.178f, 1.695f) },
                { "Models/Stage01Props/prop_orange_crystal_01", (1.494f, 2.400f, 1.178f) },
                { "Models/Stage01Props/prop_orange_crystal_03", (2.915f, 2.909f, 3.091f) },
                { "Models/Stage01Props/prop_orange_crystal_05", (3.053f, 3.911f, 2.634f) },
                { "Models/Stage01Props/prop_orange_crystal_06", (1.788f, 2.500f, 1.748f) },
                { "Models/VaelMora/Map/vm_debris_16", (2.613f, 2.272f, 2.263f) },
                { "Models/VaelMora/Map/vm_prism_pedestal", (2.120f, 2.600f, 2.120f) },
                { "Models/VaelMora/Map/vm_serpent_altar", (4.633f, 4.285f, 4.602f) },
                { "Models/VaelMora/Map/vm_serpent_pillar", (1.896f, 5.622f, 2.072f) },
                { "Models/VaelMora/Map/vm_serpent_ribs", (2.804f, 2.937f, 6.233f) },
                { "Models/VaelMora/Map/vm_serpent_wall_arch", (5.035f, 3.930f, 3.608f) },
                { "Models/VaelMora/Map/vm_serpent_wall_broken", (4.873f, 4.368f, 2.360f) },
                { "Models/VaelMora/arena_passagem_arco", (7.068f, 11.235f, 3.643f) },
                { "Models/VaelMora/arena_pilar_cristal", (3.410f, 9.175f, 3.406f) },
                { "Models/VaelMora/pilar_anu_quebrado", (1.696f, 3.400f, 1.798f) },
            };

        public static string ResolveEffectiveResourcePath(KharDunCenarioCEpicPropSpec spec)
        {
            if (spec == null) return string.Empty;
            if (!string.IsNullOrEmpty(spec.DriveAssetId))
            {
                string drivePath = KharDunPhase1DriveAssetCatalog.GetResourcesPath(spec.DriveAssetId);
                if (!string.IsNullOrEmpty(drivePath))
                    return drivePath;
            }
            return spec.ResourcePath ?? string.Empty;
        }

        public static bool TryGetMeasuredModelSize(string resourcePath, out float sizeX, out float sizeY, out float sizeZ)
        {
            if (!string.IsNullOrEmpty(resourcePath) && MeasuredModelRawSizes.TryGetValue(resourcePath, out var sz))
            {
                sizeX = sz.X;
                sizeY = sz.Y;
                sizeZ = sz.Z;
                return true;
            }
            sizeX = 0f;
            sizeY = 0f;
            sizeZ = 0f;
            return false;
        }

        /// <summary>
        /// Calcula o footprint horizontal escalado (meia-largura X, meia-profundidade Z e raio diagonal)
        /// seguindo exatamente o escalonamento em runtime de <c>KharDunCenarioCExpansionBuilder.ScaleAndGroundProp</c>.
        /// Se o modelo não estiver na tabela medida, aplica fallback seguro (<see cref="DefaultFallbackHalfExtentMeters"/>).
        /// </summary>
        public static bool ComputePropFootprint(
            KharDunCenarioCEpicPropSpec spec,
            out float halfWidthX,
            out float halfDepthZ,
            out float boundingRadius)
        {
            if (spec == null)
            {
                halfWidthX = DefaultFallbackHalfExtentMeters;
                halfDepthZ = DefaultFallbackHalfExtentMeters;
                boundingRadius = (float)Math.Sqrt(halfWidthX * halfWidthX + halfDepthZ * halfDepthZ);
                return false;
            }

            string effectivePath = ResolveEffectiveResourcePath(spec);
            if (!TryGetMeasuredModelSize(effectivePath, out float sx, out float sy, out float sz)
                && !TryGetMeasuredModelSize(spec.ResourcePath, out sx, out sy, out sz))
            {
                float fallback = IsWalkableFloraOrMushroomPath(effectivePath) ? 0.55f : DefaultFallbackHalfExtentMeters;
                halfWidthX = fallback;
                halfDepthZ = fallback;
                boundingRadius = fallback;
                return false;
            }

            float factor;
            if (spec.Role == KharDunCenarioCPropRole.FloorInlay)
            {
                float span = Math.Max(sx, sz);
                factor = span > 0.05f ? Math.Max(0.25f, Math.Min(3.5f, 3.2f / span)) : 1f;
            }
            else
            {
                factor = sy > 0.05f ? Math.Max(0.01f, Math.Min(100f, spec.TargetHeightMeters / sy)) : 1f;
            }

            halfWidthX = sx * factor * 0.5f;
            halfDepthZ = sz * factor * 0.5f;
            boundingRadius = (float)Math.Sqrt(halfWidthX * halfWidthX + halfDepthZ * halfDepthZ);
            return true;
        }

        /// <summary>
        /// Folga horizontal mínima (m) entre duas caixas orientadas (OBB 2D no plano XZ via SAT,
        /// usando a convenção de rotação Y-up do Unity). Retorna valor negativo quando há penetração.
        /// </summary>
        public static float ComputeHorizontalObbGapMeters(
            float ax, float az, float aHalfX, float aHalfZ, float aYawDeg,
            float bx, float bz, float bHalfX, float bHalfZ, float bYawDeg)
        {
            const double Deg2Rad = Math.PI / 180.0;
            double ra = aYawDeg * Deg2Rad;
            double rb = bYawDeg * Deg2Rad;
            double ac = Math.Cos(ra), aS = Math.Sin(ra);
            double bc = Math.Cos(rb), bS = Math.Sin(rb);

            // Eixos locais Unity Quaternion.Euler(0, yaw, 0): +X = (cos, -sin), +Z = (sin, cos)
            double auxX = ac, auxZ = -aS;
            double auzX = aS, auzZ = ac;
            double buxX = bc, buxZ = -bS;
            double buzX = bS, buzZ = bc;

            double vx = bx - ax;
            double vz = bz - az;

            double maxGap = double.NegativeInfinity;
            double[] axisXs = { auxX, auzX, buxX, buzX };
            double[] axisZs = { auxZ, auzZ, buxZ, buzZ };
            for (int k = 0; k < 4; k++)
            {
                double nx = axisXs[k];
                double nz = axisZs[k];
                double dist = Math.Abs(vx * nx + vz * nz);
                double projA = aHalfX * Math.Abs(auxX * nx + auxZ * nz) + aHalfZ * Math.Abs(auzX * nx + auzZ * nz);
                double projB = bHalfX * Math.Abs(buxX * nx + buxZ * nz) + bHalfZ * Math.Abs(buzX * nx + buzZ * nz);
                double gap = dist - (projA + projB);
                if (gap > maxGap)
                    maxGap = gap;
            }
            return (float)maxGap;
        }

        public const float MinLanternWaterEdgeClearanceMeters = 0.65f;

        private static bool IsAllowedWaterOverhangAsset(string effectivePath)
        {
            if (string.IsNullOrEmpty(effectivePath)) return false;
            string low = effectivePath.ToLowerInvariant();
            return low.Contains("arch_duct_outfall_wall")
                || low.Contains("kd_basalt_column_wall")
                || low.Contains("prop_basalt_columns")
                || low.Contains("prop_sword_rock_b")
                || low.Contains("arch_pillar_corinthian")
                || low.Contains("cav_timber_mine_brace");
        }

        private static float ComputeMinDistanceToSubmergedWaterMeters(float wx, float wz, int centerGx, int centerGy, KharDunCenarioCGridData grid)
        {
            double minDist = double.PositiveInfinity;
            int x0 = Math.Max(0, centerGx - 4);
            int x1 = Math.Min(KharDunCenarioCGridData.Width - 1, centerGx + 4);
            int y0 = Math.Max(0, centerGy - 4);
            int y1 = Math.Min(KharDunCenarioCGridData.Height - 1, centerGy + 4);
            float halfTile = KharDunCenarioCGridData.TileSizeMeters * 0.5f;

            for (int gx = x0; gx <= x1; gx++)
            for (int gy = y0; gy <= y1; gy++)
            {
                if (!grid.Walkable[gx, gy] || grid.ElevationSteps[gx, gy] > 0) continue;
                float cx = KharDunCenarioCGridData.GridToWorldX(gx);
                float cz = KharDunCenarioCGridData.GridToWorldZ(gy);
                float dx = Math.Max(0f, Math.Max((cx - halfTile) - wx, wx - (cx + halfTile)));
                float dz = Math.Max(0f, Math.Max((cz - halfTile) - wz, wz - (cz + halfTile)));
                double d = Math.Sqrt(dx * dx + dz * dz);
                if (d < minDist) minDist = d;
            }
            return (float)minDist;
        }

        private static void ValidatePropObbCorners(
            KharDunCenarioCEpicPropSpec p,
            string effectivePath,
            float halfX,
            float halfZ,
            KharDunCenarioCGridData grid,
            int centerGx,
            int centerGy,
            List<string> issues)
        {
            const double Deg2Rad = Math.PI / 180.0;
            float wx = KharDunCenarioCGridData.GridToWorldX(p.GridX);
            float wz = KharDunCenarioCGridData.GridToWorldZ(p.GridY);
            double rad = p.YawDegrees * Deg2Rad;
            double cos = Math.Cos(rad), sin = Math.Sin(rad);
            // Mesmos eixos locais Unity Y-up usados em ComputeHorizontalObbGapMeters: +X = (cos, -sin), +Z = (sin, cos)
            double uxX = cos, uxZ = -sin;
            double uzX = sin, uzZ = cos;

            bool isWaterMargin = p.Role == KharDunCenarioCPropRole.WaterMargin;
            bool isLanternCage = !string.IsNullOrEmpty(effectivePath)
                && effectivePath.IndexOf("prop_crystal_lantern_cage", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isTelescope = !string.IsNullOrEmpty(effectivePath)
                && effectivePath.IndexOf("tech_astral_brass_telescope", StringComparison.OrdinalIgnoreCase) >= 0;
            bool centerOnDryGround = grid.Walkable[centerGx, centerGy] && grid.ElevationSteps[centerGx, centerGy] > 0;
            bool allowWaterOverhang = isWaterMargin || IsAllowedWaterOverhangAsset(effectivePath);

            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float cx = (float)(wx + sx * halfX * uxX + sz * halfZ * uzX);
                float cz = (float)(wz + sx * halfX * uxZ + sz * halfZ * uzZ);
                if (!KharDunCenarioCGridData.TryWorldToCell(cx, cz, out int cgx, out int cgy))
                {
                    issues.Add($"Prop '{p.Id}' tem canto da OBB fora dos limites do mapa em world=({cx:F2},{cz:F2}).");
                    continue;
                }

                bool cornerWalkable = grid.Walkable[cgx, cgy];
                int cornerElev = grid.ElevationSteps[cgx, cgy];

                if (!cornerWalkable && (isLanternCage || isTelescope))
                {
                    issues.Add($"Prop '{p.Id}' tem canto da OBB sobre célula não-andável ({grid.Kinds[cgx, cgy]}, elev={cornerElev}) em ({cgx},{cgy}).");
                }
                else if (centerOnDryGround && !allowWaterOverhang && cornerWalkable && cornerElev <= 0)
                {
                    issues.Add($"Prop '{p.Id}' tem canto da OBB avançando sobre água/nível 0 (elev={cornerElev}) em ({cgx},{cgy}).");
                }
                else if (centerOnDryGround && !allowWaterOverhang && cornerElev < 0 && p.Role != KharDunCenarioCPropRole.WallPerimeter)
                {
                    issues.Add($"Prop '{p.Id}' tem canto da OBB sobre fenda/magma (elev={cornerElev}) em ({cgx},{cgy}).");
                }

                if (isLanternCage)
                {
                    float waterDist = ComputeMinDistanceToSubmergedWaterMeters(cx, cz, centerGx, centerGy, grid);
                    if (waterDist < MinLanternWaterEdgeClearanceMeters)
                    {
                        issues.Add($"Prop '{p.Id}' tem canto da OBB próximo demais da água ({waterDist:F2}m < {MinLanternWaterEdgeClearanceMeters:F2}m) em ({cgx},{cgy}).");
                    }
                }
            }
        }

        /// <summary>
        /// Valida matematicamente todo o catálogo contra o grid 180×74:
        /// limites do mapa, 4 cantos da OBB escalada contra bordas/água (elev > 0), folga de sockets críticos,
        /// arena livre do Boss, ausência de sobreposição de IDs/mesmo asset e folga horizontal real por OBB escalada (+ margem mínima).
        /// </summary>
        public static List<string> ValidateCatalog(KharDunCenarioCGridData grid)
        {
            var issues = new List<string>();
            if (grid == null)
            {
                issues.Add("Grid C nulo.");
                return issues;
            }

            var props = BuildAllProps();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var distinctPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var halfX = new float[props.Count];
            var halfZ = new float[props.Count];
            var effectivePaths = new string[props.Count];
            for (int i = 0; i < props.Count; i++)
            {
                effectivePaths[i] = ResolveEffectiveResourcePath(props[i]);
                ComputePropFootprint(props[i], out halfX[i], out halfZ[i], out _);
            }

            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                if (string.IsNullOrWhiteSpace(p.Id) || !seenIds.Add(p.Id))
                    issues.Add($"Prop sem ID único: '{p.Id}'");
                if (string.IsNullOrWhiteSpace(p.ResourcePath))
                    issues.Add($"Prop '{p.Id}' sem ResourcePath.");
                else
                    distinctPaths.Add(p.ResourcePath);

                int gx = (int)Math.Round(p.GridX);
                int gy = (int)Math.Round(p.GridY);
                bool centerInSafeBounds = gx >= 2 && gx < KharDunCenarioCGridData.Width - 2 && gy >= 2 && gy < KharDunCenarioCGridData.Height - 2;
                if (!centerInSafeBounds)
                    issues.Add($"Prop '{p.Id}' fora dos limites seguros do mapa: ({p.GridX:F1},{p.GridY:F1})");
                else if (!grid.Walkable[gx, gy])
                    issues.Add($"Prop '{p.Id}' cai sobre célula não-andável ({grid.Kinds[gx, gy]}, elev={grid.ElevationSteps[gx, gy]}) em ({gx},{gy}) — ficaria enterrado no paredão.");

                if (centerInSafeBounds && p.Role != KharDunCenarioCPropRole.OverheadArch && p.Role != KharDunCenarioCPropRole.FloorInlay)
                {
                    ValidatePropObbCorners(p, effectivePaths[i], halfX[i], halfZ[i], grid, gx, gy, issues);
                }

                if (p.TargetHeightMeters <= 0.05f || p.TargetHeightMeters > 12f)
                    issues.Add($"Prop '{p.Id}' com altura fora da faixa saudável: {p.TargetHeightMeters}m");

                if (IsBridgeOrStairAssetPath(p.ResourcePath) && p.Role != KharDunCenarioCPropRole.FloorInlay)
                {
                    issues.Add(
                        $"Prop '{p.Id}' usa ponte/escada/rampa ('{p.ResourcePath}') com Role={p.Role} sobre piso plano do Cenário C — " +
                        "isso cria degraus ocos sem rampa caminhável ou bloqueia o corredor enterrando personagens e inimigos.");
                }

                // Nunca coloca prop no miolo de combate da arena do Boss (x 6..16, y 25..46)
                if (p.Role != KharDunCenarioCPropRole.OverheadArch
                    && p.Role != KharDunCenarioCPropRole.FloorInlay
                    && p.GridX >= 6.0f && p.GridX <= 16.5f
                    && p.GridY >= 25.0f && p.GridY <= 46.5f)
                {
                    issues.Add($"Prop '{p.Id}' invade o centro de combate do Boss em ({p.GridX:F1},{p.GridY:F1}).");
                }

                float pWx = KharDunCenarioCGridData.GridToWorldX(p.GridX);
                float pWz = KharDunCenarioCGridData.GridToWorldZ(p.GridY);

                // Folga obrigatória de sockets de gameplay (exceto FloorInlay plano ou OverheadArch suspenso)
                if (p.Role != KharDunCenarioCPropRole.OverheadArch && p.Role != KharDunCenarioCPropRole.FloorInlay)
                {
                    for (int s = 0; s < grid.Sockets.Count; s++)
                    {
                        var sock = grid.Sockets[s];
                        if (sock == null) continue;
                        float sx = KharDunCenarioCGridData.GridToWorldX(sock.GridX);
                        float sz = KharDunCenarioCGridData.GridToWorldZ(sock.GridY);
                        float dist = (float)Math.Sqrt((pWx - sx) * (pWx - sx) + (pWz - sz) * (pWz - sz));
                        float minClear = (sock.Category == KharDunCenarioCSocketCategory.Checkpoint
                                          || sock.Category == KharDunCenarioCSocketCategory.TreasureChest
                                          || sock.Category == KharDunCenarioCSocketCategory.FinalBoss
                                          || sock.Category == KharDunCenarioCSocketCategory.DwarfMerchantNpc)
                            ? CriticalSocketClearanceMeters
                            : DefaultSocketClearanceMeters;
                        if (dist < minClear)
                            issues.Add($"Prop '{p.Id}' muito próximo do socket '{sock.Name}' ({dist:F2}m < {minClear:F2}m).");
                    }
                }

                // Anti-empilhamento real: checa distância centro-a-centro mínima E folga horizontal OBB escalada + margem!
                // Flora/cogumelos em plantaçãozinha podem ficar mais próximos; estruturas/estátuas exigem folga positiva limpa.
                bool pFlora = IsWalkableFloraOrMushroomPath(effectivePaths[i]);
                for (int j = i + 1; j < props.Count; j++)
                {
                    var q = props[j];
                    if (p.Role == KharDunCenarioCPropRole.FloorInlay || q.Role == KharDunCenarioCPropRole.FloorInlay) continue;
                    bool qFlora = IsWalkableFloraOrMushroomPath(effectivePaths[j]);
                    float qWx = KharDunCenarioCGridData.GridToWorldX(q.GridX);
                    float qWz = KharDunCenarioCGridData.GridToWorldZ(q.GridY);
                    float dx = pWx - qWx;
                    float dz = pWz - qWz;
                    float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                    float minDist = (pFlora || qFlora) ? 1.10f : 1.90f;
                    float sameAssetMin = (pFlora && qFlora) ? 1.95f : 4.20f;
                    if (dist < minDist)
                        issues.Add($"Props '{p.Id}' e '{q.Id}' colados demais ({dist:F2}m < {minDist:F2}m).");
                    if (string.Equals(effectivePaths[i], effectivePaths[j], StringComparison.OrdinalIgnoreCase) && dist < sameAssetMin)
                        issues.Add($"Mesmo asset repetido perto demais: '{p.Id}' e '{q.Id}' ({dist:F2}m < {sameAssetMin:F2}m).");

                    float obbGap = ComputeHorizontalObbGapMeters(
                        pWx, pWz, halfX[i], halfZ[i], p.YawDegrees,
                        qWx, qWz, halfX[j], halfZ[j], q.YawDegrees);
                    float minObbGap = (pFlora || qFlora) ? MinFloraObbGapMeters : MinSolidObbGapMeters;
                    if (obbGap < minObbGap)
                        issues.Add($"Sobreposição/folga OBB insuficiente entre '{p.Id}' e '{q.Id}' (gap={obbGap:F2}m < {minObbGap:F2}m, dist={dist:F2}m).");
                }
            }

            if (distinctPaths.Count < 30)
                issues.Add($"Diversidade de assets abaixo do alvo AAA: {distinctPaths.Count} < 30 modelos únicos.");

            return issues;
        }
    }
}
