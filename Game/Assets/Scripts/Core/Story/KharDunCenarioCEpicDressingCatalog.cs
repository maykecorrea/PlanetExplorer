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

            // =========================================================================
            // ZONA 1 — ENTRADA LESTE & CORREDOR ANU INICIAL (gx 160..176, gy 28..42)
            // =========================================================================
            const KharDunCenarioCEpicZone Z1 = KharDunCenarioCEpicZone.EntryTunnel;
            Add("Z1_Arch_CosmicEntry", Z1, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.OverheadArch,
                "Models/AureaNexo/Architecture/door_cosmic_portal_arch", 169.5f, 32.5f, 90f, 7.6f, -0.10f);
            Add("Z1_Statue_GuardianNorth", Z1, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 168.0f, 29.3f, 180f, 3.3f);
            Add("Z1_Statue_GuardianSouth", Z1, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 168.0f, 35.8f, 0f, 3.3f);
            Add("Z1_Pillar_RuinedEastA", Z1, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/pilar_anu_quebrado", 163.4f, 29.2f, 25f, 3.6f);
            Add("Z1_Pillar_RuinedEastB", Z1, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/pilar_anu_quebrado", 165.4f, 39.2f, -40f, 3.1f);
            Add("Z1_Wreckage_RelicNorth", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/wreckage_debris_03", 173.5f, 30.2f, 115f, 1.5f);
            Add("Z1_Wreckage_RelicSouth", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/wreckage_debris_04", 163.2f, 36.2f, -35f, 1.4f);
            Add("Z1_Tablet_EntryLore", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "Models/KharDun/floor_inscription_tablet", 169.0f, 32.5f, 90f, 0.22f, 0.02f);
            Add("Z1_Lamp_TurnToKoor", Z1, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 166.4f, 37.2f, -15f, 3.4f);
            Add("Z1_Mushrooms_EntryNorth", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 174.2f, 35.1f, 30f, 0.95f);
            Add("Z1_BioMush_Bifurcation", Z1, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 164.0f, 34.8f, 80f, 1.05f, -0.04f, "cyan");
            Add("Z1_Flora_EntryCorner", Z1, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_flora", 170.5f, 30.1f, 140f, 1.15f);

            // =========================================================================
            // ZONA 2 — CIDADE DO KOOR: REFÚGIO SUBTERRÂNEO & BAZAR DOS ANÕES
            // (gx 147..166, gy 40..53 — Merchant 157,47 | Checkpoint 162,45 | Shelter 152,50)
            // =========================================================================
            const KharDunCenarioCEpicZone Z2 = KharDunCenarioCEpicZone.CidadeDoKoor;
            // Arquitetura da cidade encaixada no perímetro rochoso do refúgio (dá profundidade de cidade viva!)
            Add("Z2_Building_AetherForgeSE", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Buildings/building_hydro_aether_forge", 165.3f, 52.2f, -135f, 5.6f, -0.12f);
            Add("Z2_Building_RefugeHouseNW", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Buildings/building_cosmic_apothecary_house1", 148.4f, 42.6f, 35f, 5.2f, -0.12f);
            Add("Z2_Building_RefugeSpireSW", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Buildings/building_noble_spire_house2", 147.8f, 52.3f, 55f, 5.8f, -0.12f);
            // Bazar & Oficina do Anão Comerciante (sem obstruir a aproximação ao NPC em 157,47!)
            Add("Z2_Dwarf_MerchantCounter", Z2, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.CityLandmark,
                "Models/Ship/prop_dwarf_merchant_counter", 157.0f, 44.6f, 180f, 1.35f);
            Add("Z2_Dwarf_BlacksmithAnvil", Z2, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.CityLandmark,
                "Models/Ship/prop_dwarf_blacksmith_anvil", 154.6f, 46.8f, 40f, 1.15f);
            Add("Z2_Bazaar_MarketStallNorth", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Buildings/building_imperial_market_stall", 159.4f, 42.4f, 175f, 3.2f);
            Add("Z2_Bazaar_MarketStallSouth", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Buildings/building_imperial_market_stall", 161.2f, 52.4f, 0f, 3.2f);
            // Praça da Fonte, Mobiliário Urbano, Iluminação Quente & Suprimentos de Mineração
            Add("Z2_City_CrystalFountain", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_district_crystal_fountain", 150.2f, 46.8f, 0f, 2.85f);
            Add("Z2_City_StarFloorInlay", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.FloorInlay,
                "Models/AureaNexo/Architecture/arch_floor_star_inlay", 157.0f, 48.6f, 0f, 0.14f, 0.01f);
            Add("Z2_City_VaultGateWest", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.OverheadArch,
                "Models/AureaNexo/Architecture/arch_bridge_vault_gate", 147.2f, 46.0f, 90f, 6.2f, -0.10f);
            Add("Z2_City_LampNorthGate", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 162.8f, 40.6f, 0f, 3.35f);
            Add("Z2_City_LampPlazaSouth", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 156.6f, 52.5f, 180f, 3.35f);
            Add("Z2_City_LampFountainSide", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 151.4f, 43.2f, 90f, 3.25f);
            Add("Z2_City_LanternCageEast", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 165.4f, 45.8f, -90f, 2.4f);
            Add("Z2_City_LanternCageShelter", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 152.5f, 52.6f, 0f, 2.3f);
            Add("Z2_City_BenchSouth", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_imperial_crystal_bench", 158.6f, 52.0f, 0f, 1.15f);
            Add("Z2_City_BenchNorth", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_imperial_crystal_bench", 154.5f, 42.3f, 180f, 1.15f);
            Add("Z2_City_BalustradeSouth", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_crystal_gold_balustrade", 155.8f, 50.8f, 0f, 1.25f);
            Add("Z2_City_FloraPlanterA", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_crystal_flora_planter", 156.6f, 42.3f, 10f, 1.55f);
            Add("Z2_City_FloraPlanterB", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_crystal_flora_planter", 150.2f, 49.4f, -20f, 1.55f);
            Add("Z2_City_SignpostCrossroads", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Props/prop_crystal_street_signpost", 164.8f, 41.6f, -45f, 2.95f);
            Add("Z2_Supply_EnergyContainer", Z2, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Tech/tech_crystal_energy_cargo_container", 165.0f, 49.2f, 90f, 1.75f);
            Add("Z2_Supply_HangarCrate", Z2, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.CityLandmark,
                "Models/Hangar/Props/hangar_cargo_crate", 163.2f, 51.8f, 18f, 1.35f);
            Add("Z2_Supply_PowerCart", Z2, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.CityLandmark,
                "Models/Hangar/Props/hangar_power_cart", 165.2f, 47.4f, -80f, 1.55f);
            Add("Z2_Supply_OrePileDwarf", Z2, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.CityLandmark,
                "Models/Props/ore_pile_unit", 154.0f, 52.4f, 45f, 1.05f);
            Add("Z2_Supply_AmberCrystalForge", Z2, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Stage01Props/prop_orange_crystal_01", 166.0f, 43.2f, 30f, 2.0f, -0.06f, "amber");
            // Plantaçãozinha bioluminescente abraçando a margem úmida da Lagoa da Fonte na Cidade do Koor
            Add("Z2_LagoonMush_KoorSW", Z2, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 148.6f, 48.2f, 32f, 0.88f, -0.04f, "cyan");
            Add("Z2_LagoonMush_KoorNE", Z2, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 152.3f, 44.9f, -55f, 0.94f, -0.04f, "cyan");
            Add("Z2_LagoonMush_KoorSE", Z2, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 152.7f, 48.5f, 120f, 0.85f, -0.04f);

            // =========================================================================
            // ZONA 3 — LOOPS E1..E5 & SALÃO DOS ECOS (RUÍNAS ANU AFUNDADAS, gx 121..160)
            // =========================================================================
            const KharDunCenarioCEpicZone Z3 = KharDunCenarioCEpicZone.LoopsAndEchoHall;
            Add("Z3_Arch_GeneralGateTemple", Z3, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/Map/vm_temple_arch", 136.0f, 32.0f, 90f, 6.8f, -0.10f);
            Add("Z3_Arch_EchoHallNorth", Z3, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/Map/vm_temple_arch", 126.5f, 24.0f, 0f, 6.6f, -0.10f);
            Add("Z3_Arch_EchoHallSouth", Z3, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/Map/vm_temple_arch", 126.5f, 49.0f, 0f, 6.6f, -0.10f);
            Add("Z3_Ruins_EchoNorthBuilding", Z3, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_ruined_building", 133.8f, 18.2f, -90f, 4.8f, -0.10f);
            Add("Z3_Ruins_EchoSouthBuilding", Z3, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_ruined_building", 133.8f, 55.2f, -90f, 4.8f, -0.10f);
            Add("Z3_Buttress_EchoWestN", Z3, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_flying_buttress", 121.8f, 28.2f, 90f, 6.2f, -0.12f);
            Add("Z3_Buttress_EchoWestS", Z3, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_flying_buttress", 121.8f, 44.2f, 90f, 6.2f, -0.12f);
            Add("Z3_Buttress_EchoEastN", Z3, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_flying_buttress", 134.8f, 26.8f, -90f, 6.0f, -0.12f);
            Add("Z3_Buttress_EchoEastS", Z3, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_flying_buttress", 134.8f, 46.2f, -90f, 6.0f, -0.12f);
            Add("Z3_SwordRock_GateGuardA", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_a", 140.2f, 28.4f, 130f, 3.8f);
            Add("Z3_SwordRock_EchoHallB", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_b", 123.0f, 34.5f, 45f, 4.1f);
            Add("Z3_MineArch_LoopCorridor", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.OverheadArch,
                "Models/KharDun/prop_mine_support_arch", 150.5f, 31.5f, 0f, 4.8f, -0.08f);
            Add("Z3_MineArch_SouthChestPath", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.OverheadArch,
                "Models/KharDun/prop_mine_support_arch", 139.5f, 46.0f, 0f, 4.8f, -0.08f);
            Add("Z3_Pillar_BrokenLoopNorth", Z3, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/pilar_anu_quebrado", 150.5f, 24.4f, 70f, 3.4f);
            Add("Z3_Vault_FallenBlockLoop", Z3, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/bloco_caido_cobertura", 145.2f, 35.6f, 15f, 1.85f);
            Add("Z3_Debris_LoopE1", Z3, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_debris_09", 156.5f, 26.2f, 35f, 1.45f);
            Add("Z3_Debris_LoopE3", Z3, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_debris_11", 143.2f, 23.0f, -55f, 1.55f);
            Add("Z3_Debris_EchoNorth", Z3, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_debris_12", 122.2f, 17.5f, 110f, 1.75f);
            Add("Z3_Debris_EchoSouth", Z3, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_debris_14", 122.2f, 54.8f, -20f, 1.75f);
            Add("Z3_MetalVein_NorthChest", Z3, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Props/resource_source_metals", 142.8f, 18.2f, 40f, 1.65f);
            Add("Z3_BioMush_EchoBasinN", Z3, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 128.8f, 20.5f, 25f, 1.15f, -0.04f, "cyan");
            Add("Z3_BioMush_EchoBasinN2", Z3, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 126.4f, 19.6f, 140f, 0.92f, -0.04f, "violet");
            Add("Z3_CaveMush_EchoBasinS", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 126.8f, 53.2f, 40f, 0.98f, -0.04f);
            Add("Z3_CaveFlora_EchoBasinS", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_flora", 129.2f, 52.8f, -65f, 1.25f);
            Add("Z3_LightPillar_EchoCenterN", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/cavern_light_pillar_4sides", 132.5f, 30.2f, 0f, 3.6f);
            Add("Z3_LightPillar_EchoCenterS", Z3, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/cavern_light_pillar_4sides", 132.5f, 42.2f, 0f, 3.6f);

            // =========================================================================
            // ZONA 4 — GALERIAS DAS ÁGUAS SUBTERRÂNEAS (AQUEDUTO IMPERIAL, gx 72..120)
            // =========================================================================
            const KharDunCenarioCEpicZone Z4 = KharDunCenarioCEpicZone.SubterraneanWaters;
            // Grande Portal Gótico de Entrada para as Galerias Alagadas
            Add("Z4_Arch_GothicWatersGate", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.OverheadArch,
                "Models/AureaNexo/Architecture/door_gothic_arched_portal", 118.0f, 36.0f, 90f, 8.2f, -0.12f);
            Add("Z4_Arch_NorthPassageBridge", Z4, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/Map/vm_broken_bridge", 116.5f, 20.5f, 90f, 5.2f, -0.10f);
            Add("Z4_Arch_SouthPassageVault", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.OverheadArch,
                "Models/AureaNexo/Architecture/arch_bridge_vault_gate", 116.5f, 52.0f, 90f, 6.4f, -0.10f);
            // Dutos & Desaguadouros de Aqueduto embutidos nas paredes sobre as piscinas naturais!
            Add("Z4_Aqueduct_OutfallCenterNW", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_duct_outfall_wall", 93.0f, 27.2f, 180f, 4.8f, -0.10f);
            Add("Z4_Aqueduct_OutfallCenterSE", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_duct_outfall_wall", 108.0f, 44.8f, 0f, 4.8f, -0.10f);
            Add("Z4_Aqueduct_PipesNorthLake", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_duct_pipes_wall", 91.0f, 8.2f, 180f, 4.6f, -0.10f);
            Add("Z4_Aqueduct_PipesSouthLake", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_duct_pipes_wall", 91.0f, 64.8f, 0f, 4.6f, -0.10f);
            // Ilha Central do Salão das Águas: Monumento Astrolábio Soberano + 4 Colunas Coríntias!
            Add("Z4_Monument_SovereignAstrolabe", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CityLandmark,
                "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument", 97.6f, 38.4f, 0f, 4.0f, -0.04f, "cyan", 10f);
            Add("Z4_Pillar_IslandNW", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 95.2f, 32.2f, 0f, 4.8f);
            Add("Z4_Pillar_IslandNE", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 105.8f, 32.2f, 0f, 4.8f);
            Add("Z4_Pillar_IslandSW", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 95.2f, 39.8f, 0f, 4.8f);
            Add("Z4_Pillar_IslandSE", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/arch_pillar_corinthian", 105.8f, 40.4f, 0f, 4.8f);
            Add("Z4_FloorGrate_WaterBridgeN", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.FloorInlay,
                "Models/AureaNexo/Architecture/arch_floor_bridge_grate", 100.0f, 26.0f, 0f, 0.16f, 0.02f);
            Add("Z4_FloorGrate_WaterBridgeS", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.FloorInlay,
                "Models/AureaNexo/Props/prop_energy_floor_grate", 98.0f, 47.0f, 0f, 0.14f, 0.02f);
            Add("Z4_LanternCage_WatersEast", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 112.5f, 32.0f, 0f, 2.6f);
            Add("Z4_LanternCage_WatersWest", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 89.2f, 40.5f, 90f, 2.6f);
            // Nichos dos Baús Profundos Norte e Sul (molduras monumentais de Vael-Mora!)
            Add("Z4_Arch_DeepNorthChestNiche", Z4, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/arena_nicho_arco", 96.0f, 8.6f, 180f, 5.4f, -0.10f);
            Add("Z4_Arch_DeepSouthChestNiche", Z4, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/arena_nicho_arco", 96.0f, 64.4f, 0f, 5.4f, -0.10f);
            Add("Z4_CrystalPillar_DeepNorth", Z4, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/arena_pilar_cristal", 99.0f, 8.8f, 0f, 3.8f);
            Add("Z4_CrystalPillar_DeepSouth", Z4, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/arena_pilar_cristal", 93.0f, 64.2f, 0f, 3.8f);
            // Posto de Pesquisa Subterrâneo Abandonado (Ala Norte & Ala Sul — narrativa ambiental AAA!)
            Add("Z4_Tech_AstralBeaconNorth", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon", 79.6f, 16.8f, 45f, 3.2f, -0.05f, "cyan", 14f);
            Add("Z4_Tech_ArmillarySouth", Z4, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere", 111.5f, 50.4f, -30f, 3.1f, -0.05f, "cyan", 12f);
            Add("Z4_Outpost_TacticalDeskS", Z4, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Hangar/Props/hangar_tactical_desk", 111.8f, 62.8f, -130f, 1.35f);
            Add("Z4_Outpost_ForgeConsoleS", Z4, KharDunCenarioCAssetLibrary.ShipOrHangar, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Hangar/Props/hangar_forge_console", 113.0f, 60.5f, -90f, 1.85f);
            Add("Z4_WaterBasin_NorthWing", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_water_basin", 109.2f, 9.5f, 20f, 1.25f);
            // Flora Aquática Bioluminescente & Plantaçãozinha de Cogumelos ao Redor de TODAS as Lagoas Subterrâneas!
            // — Lagoa 4A: Bacia NO do Salão Central das Águas (gx 90..96, gy 28..32)
            Add("Z4_BioMush_WatersCenter", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 89.0f, 32.6f, -40f, 1.15f, -0.04f, "cyan");
            Add("Z4_GroveMush_SalaoNO_W1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 88.8f, 30.8f, 25f, 0.92f, -0.04f, "cyan");
            Add("Z4_GroveMush_SalaoNO_W2", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WaterMargin,
                "Models/KharDun/prop_cave_mushrooms", 88.9f, 29.0f, 105f, 0.86f, -0.04f);
            Add("Z4_GroveMush_SalaoNO_N1", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 90.4f, 27.6f, 165f, 1.05f, -0.04f, "violet");
            Add("Z4_GroveMush_SalaoNO_N2", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 95.6f, 27.8f, -75f, 1.02f, -0.04f, "cyan");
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
                "Models/Stage01Props/prop_mushroom_bio_02", 104.8f, 44.3f, 145f, 0.94f, -0.04f, "violet");
            Add("Z4_GroveMush_SalaoSE_S2", Z4, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 110.2f, 44.3f, -110f, 0.96f, -0.04f, "cyan");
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
                "Models/KharDun/prop_crystal_cluster", 112.0f, 27.6f, 40f, 2.4f, -0.08f, "cyan");
            Add("Z4_Crystal_NorthWingW", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 79.2f, 9.6f, 130f, 2.3f, -0.08f, "violet");
            Add("Z4_Crystal_SouthWingW", Z4, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 77.5f, 50.6f, -55f, 2.4f, -0.08f, "cyan");
            Add("Z4_Debris_WatersBridge", Z4, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_debris_16", 86.2f, 22.4f, 80f, 1.65f);

            // =========================================================================
            // ZONA 5 — ABISMO DOS CRISTAIS & AVENIDA DO COLOSSO (CATEDRAL SUBTERRÂNEA, gx 27..72)
            // =========================================================================
            const KharDunCenarioCEpicZone Z5 = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue;
            // Portão de Luz Monumental marcando a entrada do Abismo dos Cristais
            Add("Z5_Arch_PortalOfLight", Z5, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/portao_de_luz_arco", 72.0f, 36.0f, 90f, 8.2f, -0.12f);
            // Câmara dos Cristais Gigantes: Arcos de Vitral Cósmico nas paredes + Obeliscos + Relíquias
            Add("Z5_WallArch_StainedGlassN", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/door_stained_glass_arch", 57.0f, 28.2f, 180f, 6.2f, -0.10f);
            Add("Z5_WallArch_StainedGlassS", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Architecture/door_stained_glass_arch", 57.0f, 43.8f, 0f, 6.2f, -0.10f);
            Add("Z5_Obelisk_CrystalChamberNE", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk", 65.8f, 29.0f, -45f, 4.4f, -0.06f, "cyan", 8f);
            Add("Z5_Obelisk_CrystalChamberSW", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk", 47.4f, 43.0f, 135f, 4.4f, -0.06f, "violet", -8f);
            Add("Z5_Tech_HoloPillarChamber", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar", 65.8f, 42.8f, 0f, 3.6f, -0.05f, "cyan", 10f);
            Add("Z5_Tech_BrassTelescopeN", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Tech/tech_astral_brass_telescope", 48.2f, 29.2f, 120f, 2.8f);
            // Galeria Cristalina Norte & Lago Subterrâneo Sul: Ruínas Monumentais da Serpente + Cristais!
            Add("Z5_SerpentArch_NorthWing", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_wall_arch", 50.0f, 8.4f, 180f, 5.4f, -0.10f);
            Add("Z5_SerpentBroken_NorthWing", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_wall_broken", 33.2f, 10.2f, 90f, 4.4f, -0.10f);
            Add("Z5_SerpentRibs_NorthLake", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_ribs", 64.2f, 22.8f, -35f, 3.8f, -0.10f);
            Add("Z5_SerpentArch_SouthLake", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_wall_arch", 50.0f, 64.6f, 0f, 5.4f, -0.10f);
            Add("Z5_SerpentRibs_SouthLake", Z5, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_serpent_ribs", 33.4f, 63.2f, 45f, 4.0f, -0.10f);
            Add("Z5_PrismPedestal_AbyssNorth", Z5, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_prism_pedestal", 42.4f, 8.6f, 0f, 2.8f);
            Add("Z5_PrismPedestal_AbyssSouth", Z5, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.WallPerimeter,
                "Models/VaelMora/Map/vm_prism_pedestal", 47.6f, 64.4f, 180f, 2.8f);
            Add("Z5_OrnateBridge_AbyssLink", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.OverheadArch,
                "Models/AureaNexo/Architecture/arch_bridge_ornate", 56.0f, 25.8f, 0f, 4.6f, -0.10f);
            Add("Z5_MarbleBridge_SouthLink", Z5, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/Map/vm_marble_bridge", 56.0f, 46.5f, 0f, 4.4f, -0.10f);
            Add("Z5_Crystal_NorthAbyss", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 63.6f, 9.2f, 20f, 2.7f, -0.08f, "violet");
            Add("Z5_Crystal_SouthAbyss", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 63.6f, 49.0f, 140f, 2.6f, -0.08f, "cyan");
            Add("Z5_AlienFlower_AbyssSouth", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_flower_alien_01", 34.4f, 54.0f, 60f, 1.32f, -0.04f, "violet");
            // Plantaçãozinha de cogumelos bioluminescentes no Espelho Cristalino Norte (gx 46..54, gy 12..21)
            Add("Z5_GroveMush_AbyssN_W1", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_01", 45.4f, 13.8f, 35f, 1.05f, -0.04f, "cyan");
            Add("Z5_GroveMush_AbyssN_W2", Z5, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WaterMargin,
                "Models/Stage01Props/prop_mushroom_bio_02", 45.5f, 19.2f, -50f, 0.96f, -0.04f, "violet");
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
            // AVENIDA DO COLOSSO (gx 27..47, gy 32..40): Procissão monumental de Estátuas Aladas + Espadas Gigantes!
            Add("Z5_Avenue_GuardianEastN", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 45.0f, 32.1f, 180f, 4.0f);
            Add("Z5_Avenue_GuardianEastS", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 45.0f, 39.9f, 0f, 4.0f);
            Add("Z5_Avenue_GuardianWestN", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 33.2f, 32.1f, 180f, 4.2f);
            Add("Z5_Avenue_GuardianWestS", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 33.2f, 39.9f, 0f, 4.2f);
            Add("Z5_Avenue_SwordRockN", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_a", 30.0f, 32.1f, 155f, 4.3f);
            Add("Z5_Avenue_SwordRockS", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_b", 30.0f, 39.9f, -25f, 4.3f);
            Add("Z5_Avenue_LightPillarN", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/cavern_light_pillar_4sides", 42.0f, 32.2f, 0f, 3.8f);
            Add("Z5_Avenue_LightPillarS", Z5, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/cavern_light_pillar_4sides", 42.0f, 39.8f, 0f, 3.8f);
            Add("Z5_Avenue_LampWest", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_imperial_gold_street_lamp", 28.5f, 32.3f, 180f, 3.7f);
            Add("Z5_Arch_VestibuleCosmicGate", Z5, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.OverheadArch,
                "Models/AureaNexo/Architecture/door_cosmic_portal_arch", 27.0f, 35.5f, 90f, 9.0f, -0.12f);

            // =========================================================================
            // ZONA 6 — VESTÍBULO FINAL (EXATA ÁREA DA 11.png!) & CIDADELA FINAL DO BOSS
            // (gx 3..26, gy 16..56 — Checkpoint 23,35 | Gate0 x=20,y=33..38 | Boss 11,36)
            // =========================================================================
            const KharDunCenarioCEpicZone Z6 = KharDunCenarioCEpicZone.FinalBossCitadel;
            // Vestíbulo Final (substitui os 3 pedestais feios por Portão Imperial Duplo + Sentinelas Aladas + Lanternas!)
            Add("Z6_Vestibule_ImperialDoubleGate", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.OverheadArch,
                "Models/AureaNexo/Architecture/door_imperial_double_gate", 20.2f, 35.5f, 90f, 8.6f, -0.12f);
            Add("Z6_Vestibule_SentinelNorth", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 24.4f, 30.3f, 180f, 4.1f);
            Add("Z6_Vestibule_SentinelSouth", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 24.4f, 40.7f, 0f, 4.1f);
            Add("Z6_Vestibule_LanternCageNE", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 26.2f, 30.6f, -135f, 2.75f);
            Add("Z6_Vestibule_LanternCageSE", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.WallPerimeter,
                "Models/AureaNexo/Props/prop_crystal_lantern_cage", 26.2f, 40.4f, -45f, 2.75f);
            Add("Z6_Vestibule_AmberCrystalNW", Z6, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Stage01Props/prop_orange_crystal_05", 21.4f, 30.4f, 40f, 2.4f, -0.06f, "amber");
            Add("Z6_Vestibule_SwordRelicSW", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_sword_rock_b", 21.6f, 40.6f, 35f, 3.2f);
            Add("Z6_Vestibule_FloorInscription", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.FloorInlay,
                "Models/KharDun/floor_inscription_tablet", 25.4f, 35.5f, 90f, 0.20f, 0.02f);

            // Cidadela Final do Colosso (APENAS perímetro externo — 100% da arena de luta livre!)
            Add("Z6_Citadel_ButtressNorthW", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Architecture/arch_flying_buttress", 7.8f, 16.3f, 180f, 7.2f, -0.12f);
            Add("Z6_Citadel_ButtressNorthE", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Architecture/arch_flying_buttress", 15.6f, 16.3f, 180f, 7.2f, -0.12f);
            Add("Z6_Citadel_ButtressSouthW", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Architecture/arch_flying_buttress", 7.8f, 55.7f, 0f, 7.2f, -0.12f);
            Add("Z6_Citadel_ButtressSouthE", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Architecture/arch_flying_buttress", 15.6f, 55.7f, 0f, 7.2f, -0.12f);
            Add("Z6_Citadel_SerpentAltarNorth", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/VaelMora/Map/vm_serpent_altar", 11.6f, 16.5f, 180f, 3.6f, -0.08f);
            Add("Z6_Citadel_SerpentAltarSouth", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/VaelMora/Map/vm_serpent_altar", 11.6f, 55.5f, 0f, 3.6f, -0.08f);
            Add("Z6_Citadel_SerpentPillarWestN", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/VaelMora/Map/vm_serpent_pillar", 3.4f, 27.0f, 90f, 5.2f, -0.08f);
            Add("Z6_Citadel_SerpentPillarWestS", Z6, KharDunCenarioCAssetLibrary.VaelMoraMapFbx, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/VaelMora/Map/vm_serpent_pillar", 3.4f, 41.0f, 90f, 5.2f, -0.08f);
            Add("Z6_Citadel_GuardianEastN", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 18.8f, 27.2f, -90f, 4.6f);
            Add("Z6_Citadel_GuardianEastS", Z6, KharDunCenarioCAssetLibrary.AureaNexo, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/AureaNexo/Props/prop_winged_guardian_statue", 18.8f, 44.8f, -90f, 4.6f);
            Add("Z6_Citadel_ColossusBladeNE", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_sword_rock_a", 18.5f, 20.5f, -120f, 5.0f);
            Add("Z6_Citadel_ColossusBladeNW", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_sword_rock_b", 3.8f, 20.5f, 120f, 5.0f);
            Add("Z6_Citadel_ColossusBladeSE", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.CitadelSentinel,
                "Models/KharDun/prop_sword_rock_a", 18.4f, 54.5f, -55f, 4.8f);
            Add("Z6_Citadel_MagmaCrystalA", Z6, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Stage01Props/prop_orange_crystal_03", 5.4f, 44.2f, 20f, 2.8f, -0.06f, "amber");
            Add("Z6_Citadel_MagmaCrystalB", Z6, KharDunCenarioCAssetLibrary.Stage01OrProps, KharDunCenarioCPropRole.WallPerimeter,
                "Models/Stage01Props/prop_orange_crystal_06", 5.4f, 53.6f, 155f, 2.9f, -0.06f, "amber");
            Add("Z6_Citadel_CrystalNorthRim", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 18.2f, 17.0f, -40f, 2.8f, -0.08f, "violet");
            Add("Z6_Citadel_CrystalWestRim", Z6, KharDunCenarioCAssetLibrary.KharDunNative, KharDunCenarioCPropRole.WallPerimeter,
                "Models/KharDun/prop_crystal_cluster", 3.6f, 34.0f, 90f, 2.9f, -0.08f, "cyan");
            Add("Z6_Gallery_EscapeArch", Z6, KharDunCenarioCAssetLibrary.VaelMoraPrefab, KharDunCenarioCPropRole.OverheadArch,
                "Models/VaelMora/arena_passagem_arco", 27.5f, 51.5f, 90f, 5.4f, -0.10f);

            return list;
        }

        public static IReadOnlyList<KharDunCenarioCEpicLightSpec> BuildAccentLights()
        {
            return new[]
            {
                // Cidade do Koor — calor acolhedor de bazar subterrâneo + reflexo cristalino na fonte
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_KoorBazaarWarm", Zone = KharDunCenarioCEpicZone.CidadeDoKoor, GridX = 158.0f, GridY = 44.5f, HeightAboveFloor = 4.6f, R = 1.00f, G = 0.74f, B = 0.36f, Intensity = 11.5f, Range = 22f, PulseCrystal = false },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_KoorFountainCyan", Zone = KharDunCenarioCEpicZone.CidadeDoKoor, GridX = 150.2f, GridY = 46.8f, HeightAboveFloor = 4.2f, R = 0.34f, G = 0.88f, B = 1.00f, Intensity = 9.5f, Range = 19f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_KoorForgeAmber", Zone = KharDunCenarioCEpicZone.CidadeDoKoor, GridX = 164.0f, GridY = 50.5f, HeightAboveFloor = 4.4f, R = 1.00f, G = 0.56f, B = 0.24f, Intensity = 10.5f, Range = 20f, PulseCrystal = false },
                // Salão dos Ecos
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_EchoHallCenter", Zone = KharDunCenarioCEpicZone.LoopsAndEchoHall, GridX = 128.0f, GridY = 36.0f, HeightAboveFloor = 5.4f, R = 0.56f, G = 0.78f, B = 1.00f, Intensity = 12.0f, Range = 26f, PulseCrystal = true },
                // Galerias das Águas Subterrâneas
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersGateEast", Zone = KharDunCenarioCEpicZone.SubterraneanWaters, GridX = 114.0f, GridY = 36.0f, HeightAboveFloor = 5.2f, R = 0.38f, G = 0.88f, B = 1.00f, Intensity = 13.5f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersAstrolabe", Zone = KharDunCenarioCEpicZone.SubterraneanWaters, GridX = 99.0f, GridY = 36.5f, HeightAboveFloor = 5.5f, R = 0.45f, G = 0.92f, B = 1.00f, Intensity = 14.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersNorthLake", Zone = KharDunCenarioCEpicZone.SubterraneanWaters, GridX = 95.0f, GridY = 15.0f, HeightAboveFloor = 5.2f, R = 0.36f, G = 0.90f, B = 1.00f, Intensity = 13.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_WatersSouthLake", Zone = KharDunCenarioCEpicZone.SubterraneanWaters, GridX = 95.0f, GridY = 57.0f, HeightAboveFloor = 5.2f, R = 0.42f, G = 0.86f, B = 1.00f, Intensity = 13.0f, Range = 28f, PulseCrystal = true },
                // Abismo dos Cristais & Avenida do Colosso
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_PortalOfLight", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 76.0f, GridY = 36.0f, HeightAboveFloor = 5.4f, R = 0.70f, G = 0.62f, B = 1.00f, Intensity = 13.5f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_CrystalCathedral", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 57.0f, GridY = 36.0f, HeightAboveFloor = 5.6f, R = 0.68f, G = 0.56f, B = 1.00f, Intensity = 14.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_AbyssNorthGallery", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 50.0f, GridY = 16.0f, HeightAboveFloor = 5.2f, R = 0.42f, G = 0.92f, B = 1.00f, Intensity = 13.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_AbyssSouthLake", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 48.0f, GridY = 56.0f, HeightAboveFloor = 5.2f, R = 0.36f, G = 0.90f, B = 1.00f, Intensity = 13.0f, Range = 28f, PulseCrystal = true },
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_ColossusAvenue", Zone = KharDunCenarioCEpicZone.CrystalAbyssAndColossusAvenue, GridX = 38.0f, GridY = 36.0f, HeightAboveFloor = 5.6f, R = 0.86f, G = 0.58f, B = 1.00f, Intensity = 14.0f, Range = 28f, PulseCrystal = true },
                // Vestíbulo Final (área do Checkpoint antes do Boss — iluminação dourada-ciano épica!)
                new KharDunCenarioCEpicLightSpec { Name = "Light_Epic_FinalVestibuleWarm", Zone = KharDunCenarioCEpicZone.FinalBossCitadel, GridX = 24.5f, GridY = 35.5f, HeightAboveFloor = 5.4f, R = 1.00f, G = 0.76f, B = 0.42f, Intensity = 12.5f, Range = 24f, PulseCrystal = false },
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
        /// Valida matematicamente todo o catálogo contra o grid 180×74:
        /// limites do mapa, folga de sockets críticos, arena livre do Boss e ausência de sobreposição de IDs/mesmo asset.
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
                if (gx < 2 || gx >= KharDunCenarioCGridData.Width - 2 || gy < 2 || gy >= KharDunCenarioCGridData.Height - 2)
                    issues.Add($"Prop '{p.Id}' fora dos limites seguros do mapa: ({p.GridX:F1},{p.GridY:F1})");
                else if (!grid.Walkable[gx, gy])
                    issues.Add($"Prop '{p.Id}' cai sobre célula não-andável ({grid.Kinds[gx, gy]}, elev={grid.ElevationSteps[gx, gy]}) em ({gx},{gy}) — ficaria enterrado no paredão.");

                if (p.TargetHeightMeters <= 0.05f || p.TargetHeightMeters > 12f)
                    issues.Add($"Prop '{p.Id}' com altura fora da faixa saudável: {p.TargetHeightMeters}m");

                // Nunca coloca prop no miolo de combate da arena do Boss (x 6..16, y 25..46)
                if (p.Role != KharDunCenarioCPropRole.OverheadArch
                    && p.Role != KharDunCenarioCPropRole.FloorInlay
                    && p.GridX >= 6.0f && p.GridX <= 16.5f
                    && p.GridY >= 25.0f && p.GridY <= 46.5f)
                {
                    issues.Add($"Prop '{p.Id}' invade o centro de combate do Boss em ({p.GridX:F1},{p.GridY:F1}).");
                }

                // Folga obrigatória de sockets de gameplay (exceto FloorInlay plano ou OverheadArch suspenso)
                if (p.Role != KharDunCenarioCPropRole.OverheadArch && p.Role != KharDunCenarioCPropRole.FloorInlay)
                {
                    float wx = KharDunCenarioCGridData.GridToWorldX(p.GridX);
                    float wz = KharDunCenarioCGridData.GridToWorldZ(p.GridY);
                    for (int s = 0; s < grid.Sockets.Count; s++)
                    {
                        var sock = grid.Sockets[s];
                        if (sock == null) continue;
                        float sx = KharDunCenarioCGridData.GridToWorldX(sock.GridX);
                        float sz = KharDunCenarioCGridData.GridToWorldZ(sock.GridY);
                        float dist = (float)Math.Sqrt((wx - sx) * (wx - sx) + (wz - sz) * (wz - sz));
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

                // Anti-empilhamento: flora/cogumelos em plantaçãozinha podem ficar próximos (>= 1.10m / mesmo asset >= 1.95m),
                // enquanto estruturas/estátuas/edifícios exigem >= 1.90m (e mesmo modelo >= 4.20m).
                bool pFlora = IsWalkableFloraOrMushroomPath(p.ResourcePath);
                for (int j = i + 1; j < props.Count; j++)
                {
                    var q = props[j];
                    if (p.Role == KharDunCenarioCPropRole.FloorInlay || q.Role == KharDunCenarioCPropRole.FloorInlay) continue;
                    bool qFlora = IsWalkableFloraOrMushroomPath(q.ResourcePath);
                    float dx = (p.GridX - q.GridX) * KharDunCenarioCGridData.TileSizeMeters;
                    float dz = (p.GridY - q.GridY) * KharDunCenarioCGridData.TileSizeMeters;
                    float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                    float minDist = (pFlora || qFlora) ? 1.10f : 1.90f;
                    float sameAssetMin = (pFlora && qFlora) ? 1.95f : 4.20f;
                    if (dist < minDist)
                        issues.Add($"Props '{p.Id}' e '{q.Id}' colados demais ({dist:F2}m < {minDist:F2}m).");
                    if (string.Equals(p.ResourcePath, q.ResourcePath, StringComparison.OrdinalIgnoreCase) && dist < sameAssetMin)
                        issues.Add($"Mesmo asset repetido perto demais: '{p.Id}' e '{q.Id}' ({dist:F2}m < {sameAssetMin:F2}m).");
                }
            }

            if (distinctPaths.Count < 30)
                issues.Add($"Diversidade de assets abaixo do alvo AAA: {distinctPaths.Count} < 30 modelos únicos.");

            return issues;
        }
    }
}
