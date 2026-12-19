using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.FerrumIX
{
    public enum FerrumIXZoneId
    {
        Zone03a_PlataformaOxidada = 0,
        Zone03b_CupulasCivis = 1,
        Zone03c_MalhaDePressao = 2,
        Zone03d_NucleoDaRefinaria = 3
    }

    public enum FerrumIXAssetCategory
    {
        Structure = 0,
        Bridge = 1,
        Dome = 2,
        Machinery = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum FerrumIXInteractKind
    {
        None = 0,
        Checkpoint = 1,
        DanteCompanion = 2,
        DoctorNedaDilemma = 3,
        ManometerAlpha = 4,
        ManometerBeta = 5,
        ManometerGamma = 6,
        RefineryBlastGate = 7,
        MedicStation = 8,
        TreasureChest = 9,
        SuperChest = 10,
        KineticCrystalAltar = 11,
        MothershipExtractionPad = 12
    }

    public sealed class FerrumIXAssetSlotSpec
    {
        public string SlotId;
        public FerrumIXAssetCategory Category;
        public string DropInResourcePath;      // Caminho plug-and-play em Resources/Models/FerrumIX/...
        public string FallbackResourcePath;    // Modelo 3D real já existente em Resources/ (zero caixa cinza!)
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
        public FerrumIXInteractKind InteractKind = FerrumIXInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.2f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != FerrumIXInteractKind.None;
    }

    public sealed class FerrumIXEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public FerrumIXZoneId Zone;
        public int Level;
        public bool IsMiniBoss;
        public bool IsFinalBoss;
        public bool IsHordeReinforcement; // Surge extra se o jogador escolher Provação Termodinâmica ou Terceira Via
        public float PosX;
        public float PosZ;
        public float PatrolRadius;
        public string DropInModelPath;
        public string FallbackModelPath;
        public float VisualHeightMeters;
    }

    /// <summary>
    /// Planta analítica 100% C# puro (zero UnityEngine) da <b>3ª Fase — Ferrum-IX (400m × 400m)</b>,
    /// inspirada 1:1 na arte oficial <c>loading_ferrum_ix.jpg</c>:
    /// - <b>03a Plataforma Oxidada</b> (Sul: pouso, Dante Ferros, guindastes, pontes de aço sobre o Rio de Ferro Líquido #1);
    /// - <b>03b Cúpulas Civis / Cúpula Sul</b> (Oeste: Dra. Neda &amp; 400 Operários, dutos ácidos, Dilema Moral, Estação Médica);
    /// - <b>03c A Malha de Pressão</b> (Leste: passarelas suspensas, 3 Manômetros Alfa/Beta/Gama para o Bypass Cinético);
    /// - <b>03d Núcleo da Refinaria &amp; Caldeira de Kargos</b> (Norte: Viaduto da Cascata de Lava, Portão Blindado,
    ///   Mini-Boss Andarilho de Cerco, Chefe Final General Blindado Kargos e Pedestal do Cristal Cinético 3/7).
    /// Progressão crescente de níveis dos monstros do Sul (Lv. 22) até o Núcleo ao Norte (Lv. 34).
    /// </summary>
    public static class FerrumIXWorldData
    {
        public const float HalfExtentMeters = 200f; // -200m .. +200m (400m × 400m)
        public const float DefaultSpawnX = 0f;
        public const float DefaultSpawnZ = -158f;
        public const float ArenaCenterX = 0f;
        public const float ArenaCenterZ = 146f;
        public const float ArenaRadius = 40f;

        public static string GetZoneDisplayName(FerrumIXZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case FerrumIXZoneId.Zone03a_PlataformaOxidada:
                    return english ? "03a · Oxidized Platform" : "03a · Plataforma Oxidada";
                case FerrumIXZoneId.Zone03b_CupulasCivis:
                    return english ? "03b · South Civic Dome" : "03b · Cúpulas Civis (Cúpula Sul)";
                case FerrumIXZoneId.Zone03c_MalhaDePressao:
                    return english ? "03c · The Pressure Grid" : "03c · A Malha de Pressão";
                case FerrumIXZoneId.Zone03d_NucleoDaRefinaria:
                    return english ? "03d · Refinery Core & Furnace" : "03d · Núcleo da Refinaria";
                default:
                    return "Ferrum-IX";
            }
        }

        public static FerrumIXZoneId ClassifyZone(float x, float z)
        {
            if (z < -62f) return FerrumIXZoneId.Zone03a_PlataformaOxidada;
            if (z > 64f) return FerrumIXZoneId.Zone03d_NucleoDaRefinaria;
            if (x < -48f) return FerrumIXZoneId.Zone03b_CupulasCivis;
            if (x > 48f) return FerrumIXZoneId.Zone03c_MalhaDePressao;
            return z < -18f ? FerrumIXZoneId.Zone03a_PlataformaOxidada : FerrumIXZoneId.Zone03d_NucleoDaRefinaria;
        }

        public static bool IsMoltenLavaChannel(float x, float z)
        {
            // Rio de Ferro Líquido #1 (entre 03a Plataforma Oxidada e Encruzilhada Central)
            if (z >= -89f && z <= -55f) return true;
            // Grande Garganta de Lava da Cascata (entre Encruzilhada Central e 03d Núcleo da Refinaria)
            if (z >= 47f && z <= 75f && x >= -135f && x <= 135f) return true;
            // Fosso circular de lava ao redor da Caldeira de Kargos
            float dx = x - ArenaCenterX;
            float dz = z - ArenaCenterZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (z > 98f && d > ArenaRadius + 1.5f && d < ArenaRadius + 24f) return true;
            return false;
        }

        public static bool IsAcidTrench(float x, float z)
        {
            // Trincheiras de dutos ácidos rompidos flanqueando a Cúpula Sul (03b)
            if (x >= -176f && x <= -54f)
            {
                if (z >= -44f && z <= -20f) return true;
                if (z >= 24f && z <= 46f) return true;
            }
            return false;
        }

        /// <summary>
        /// Amostra a altura caminhável oficial <c>Y</c> em qualquer coordenada (X, Z).
        /// Todas as 4 zonas se conectam por rampas contínuas e pontes de aço sobre os rios de lava.
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -6f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            // 1. 03a — Plataforma Oxidada (Sul: X [-46..46], Z [-178..-88], Y = 0.0m)
            if (x >= -46f && x <= 46f && z >= -178f && z <= -88f)
                TryPlate(0f);

            // 2. Três Pontes Rebitadas cruzando o Rio de Ferro Líquido #1 (Z [-92..-52], rampa 0.0m -> 3.0m)
            if (z >= -92f && z <= -52f)
            {
                bool onBridge = (x >= -14f && x <= 14f)
                             || (x >= -40f && x <= -28f)
                             || (x >= 28f && x <= 40f);
                if (onBridge)
                {
                    float t = Clamp01((z - (-90f)) / 36f);
                    TryPlate(Lerp(0f, 3.0f, t));
                }
            }

            // 3. Encruzilhada Industrial Central (X [-52..52], Z [-54..48], Y = 3.0m)
            if (x >= -52f && x <= 52f && z >= -54f && z <= 48f)
                TryPlate(3.0f);

            // 4. 03b — Passarela da Cúpula Sul (Oeste: X [-108..-48], Z [-18..22], rampa 3.0m -> 4.5m)
            if (x >= -108f && x <= -48f && z >= -18f && z <= 22f)
            {
                float t = Clamp01(((-50f) - x) / 52f);
                TryPlate(Lerp(3.0f, 4.5f, t));
            }

            // 5. 03b — Cúpula Sul (Plataforma circular em (-132, +4), R = 42m, Y = 4.5m)
            {
                float dx = x - (-132f);
                float dz = z - 4f;
                if (dx * dx + dz * dz <= 42f * 42f)
                    TryPlate(4.5f);
            }

            // 6. 03c — Acesso Leste à Malha de Pressão (X [48..98], Z [-22..26], rampa 3.0m -> 5.0m)
            if (x >= 48f && x <= 98f && z >= -22f && z <= 26f)
            {
                float t = Clamp01((x - 50f) / 44f);
                TryPlate(Lerp(3.0f, 5.0f, t));
            }

            // 7. 03c — Plataforma Principal da Malha de Pressão (X [92..168], Z [-54..62], Y = 5.0m)
            if (x >= 92f && x <= 168f && z >= -54f && z <= 62f)
                TryPlate(5.0f);

            // 8. 03c — Passarela Elevada do Manômetro Gama (X [124..164], Z [20..58], rampa 5.0m -> 6.5m)
            if (x >= 124f && x <= 164f && z >= 20f && z <= 58f)
            {
                float t = Clamp01((z - 22f) / 16f);
                TryPlate(Lerp(5.0f, 6.5f, t));
            }

            // 9. 03c -> 03d Passarela de Manutenção Nordeste (X [36..128], Z [46..60], rampa 5.0m -> 6.5m)
            if (x >= 36f && x <= 128f && z >= 46f && z <= 60f)
            {
                float t = Clamp01((124f - x) / 80f);
                TryPlate(Lerp(5.0f, 6.5f, t));
            }

            // 10. 03d — Grande Viaduto da Cascata de Lava (X [-16..16], Z [44..84], rampa 3.0m -> 6.5m)
            if (x >= -16f && x <= 16f && z >= 44f && z <= 84f)
            {
                float t = Clamp01((z - 46f) / 34f);
                TryPlate(Lerp(3.0f, 6.5f, t));
            }

            // 11. 03d — Antecâmara da Refinaria (X [-48..48], Z [74..106], Y = 6.5m)
            if (x >= -48f && x <= 48f && z >= 74f && z <= 106f)
                TryPlate(6.5f);

            // 12. 03d — Rampa da Caldeira (X [-18..18], Z [102..118], rampa 6.5m -> 8.5m)
            if (x >= -18f && x <= 18f && z >= 102f && z <= 118f)
            {
                float t = Clamp01((z - 104f) / 12f);
                TryPlate(Lerp(6.5f, 8.5f, t));
            }

            // 13. 03d — Arena Circular da Caldeira do General Kargos (Center (0, 146), R = 40m, Y = 8.5m)
            {
                float dx = x - ArenaCenterX;
                float dz = z - ArenaCenterZ;
                if (dx * dx + dz * dz <= ArenaRadius * ArenaRadius)
                    TryPlate(8.5f);
            }

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        /// <summary>Altura visual do relevo do cânion fora das plataformas (para a malha 3D do terreno).</summary>
        public static float SampleTerrainVisualY(float x, float z)
        {
            if (IsMoltenLavaChannel(x, z)) return -6.2f;
            if (IsAcidTrench(x, z)) return -2.6f;

            // Borda aberta em declive suave até o mar de cinzas/lava do Horizonte Sem Fim (sem paredão fechando a visão!)
            float edgeX = Math.Max(0f, Math.Abs(x) - 165f);
            float edgeZ = Math.Max(0f, Math.Abs(z) - 172f);
            float openDrop = Math.Min(4.2f, (edgeX + edgeZ) * 0.075f);
            float ripple = (float)(Math.Sin(x * 0.055) * Math.Cos(z * 0.055) * 1.15 + Math.Sin((x + z) * 0.025) * 0.85);
            return -2.2f - openDrop + ripple;
        }

        /// <summary>
        /// Catálogo completo de slots 3D plug-and-play da 3ª Fase (Ferrum-IX):
        /// cada slot tenta primeiro <c>Models/FerrumIX/...</c> e cai automaticamente em modelos 3D reais
        /// já existentes no repositório (Hangar, AureaNexo, KharDûn, VaelMora, Crystals, Characters)
        /// respeitando 100% <c>InteractableVisualGuard</c> (todos interagíveis com modelo 3D real &lt; 24m).
        /// </summary>
        public static List<FerrumIXAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<FerrumIXAssetSlotSpec>(96);

            void AddSlot(
                string id, FerrumIXAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                FerrumIXInteractKind interact = FerrumIXInteractKind.None,
                string refId = "", float radius = 4.5f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new FerrumIXAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{FerrumIXIds.DropInModelsRoot}/{dropIn}",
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
            // 1. INTERAGÍVEIS [F] OFICIAIS (100% com visual 3D real < 24m!)
            // =========================================================================
            // 3 Checkpoints Monólitos Cósmicos
            AddSlot("CP_01_Platform", FerrumIXAssetCategory.Interactive,
                "Interactives/checkpoint_ferrum_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -16f, -148f, 30f, 2.6f, 3.0f, 2.6f, solid: true,
                FerrumIXInteractKind.Checkpoint, FerrumIXIds.Checkpoint01Platform, 4.4f,
                "Ativar Checkpoint · 03a Plataforma Oxidada", "Activate Checkpoint · 03a Oxidized Platform");

            AddSlot("CP_02_SouthDome", FerrumIXAssetCategory.Interactive,
                "Interactives/checkpoint_ferrum_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -116f, -14f, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                FerrumIXInteractKind.Checkpoint, FerrumIXIds.Checkpoint02SouthDome, 4.4f,
                "Ativar Checkpoint · 03b Cúpula Sul", "Activate Checkpoint · 03b South Dome");

            AddSlot("CP_03_Refinery", FerrumIXAssetCategory.Interactive,
                "Interactives/checkpoint_ferrum_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -18f, 88f, 20f, 2.6f, 3.0f, 2.6f, solid: true,
                FerrumIXInteractKind.Checkpoint, FerrumIXIds.Checkpoint03Refinery, 4.4f,
                "Ativar Checkpoint · 03d Antecâmara da Refinaria", "Activate Checkpoint · 03d Refinery Antechamber");

            // Farol de Extração para a Nave-Mãe (Plataforma de Pouso)
            AddSlot("Beacon_MothershipExtract", FerrumIXAssetCategory.Interactive,
                "Interactives/beacon_ferrum_orbital_extraction", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                0f, -170f, 0f, 3.4f, 4.6f, 3.4f, solid: true,
                FerrumIXInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar à Nave-Mãe Planetária", "Return to Planetary Mothership");

            // Herói Lendário: Dante Ferros (03a Plataforma Oxidada — modelo 3D real já no projeto!)
            AddSlot("NPC_DanteFerros", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_dante_ferros", "Models/Characters/Legendaries/Legendary_03_DanteFerros",
                12f, -138f, -145f, 1.0f, 1.85f, 1.0f, solid: false,
                FerrumIXInteractKind.DanteCompanion, FerrumIXIds.DanteHeroKey, 4.6f,
                "Conversar com Dante Ferros (Engenheiro Balístico)", "Talk to Dante Ferros (Ballistic Engineer)");

            // NPC Âncora: Doutora Neda (03b Cúpula Sul — Dilema Moral)
            AddSlot("NPC_DoctorNeda", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_dra_neda", "Models/Characters/Classes/Class_01_BioAlquimista",
                -132f, 12f, 125f, 1.0f, 1.78f, 1.0f, solid: false,
                FerrumIXInteractKind.DoctorNedaDilemma, FerrumIXIds.DoctorNedaNpcId, 5.0f,
                "Falar com Dra. Neda · Dilema da Cúpula Sul", "Speak with Dr. Neda · South Dome Dilemma");

            // Estação Médica da Cúpula Sul (cura 100% HP/MP gratuita para toda a equipe)
            AddSlot("Station_SouthDomeMedic", FerrumIXAssetCategory.Interactive,
                "Interactives/station_ferrum_medical_pod", "Models/Hangar/Props/hangar_tactical_desk",
                -148f, 4f, 90f, 3.6f, 2.4f, 2.4f, solid: true,
                FerrumIXInteractKind.MedicStation, "medic_south_dome", 4.5f,
                "Posto Médico da Cúpula Sul (Restaurar 100% HP/MP)", "South Dome Medical Pod (Restore 100% HP/MP)");

            // 3 Estações de Manômetro do Puzzle "A Malha de Pressão" (03c)
            AddSlot("Puzzle_Manometer_Alpha", FerrumIXAssetCategory.Interactive,
                "Interactives/mach_ferrum_manometer_console", "Models/Hangar/Props/hangar_forge_console",
                112f, -34f, -45f, 2.8f, 2.9f, 2.4f, solid: true,
                FerrumIXInteractKind.ManometerAlpha, "manometer_alpha", 4.6f,
                "Equalizar Manômetro Alfa (Pinos Condutores de Dante)", "Equalize Manometer Alpha (Dante's Conductor Pins)");

            AddSlot("Puzzle_Manometer_Beta", FerrumIXAssetCategory.Interactive,
                "Interactives/mach_ferrum_manometer_console", "Models/Hangar/Props/hangar_forge_console",
                150f, 4f, -90f, 2.8f, 2.9f, 2.4f, solid: true,
                FerrumIXInteractKind.ManometerBeta, "manometer_beta", 4.6f,
                "Equalizar Manômetro Beta (Trava de Força de Korr)", "Equalize Manometer Beta (Korr's Hydraulic Lock)");

            AddSlot("Puzzle_Manometer_Gamma", FerrumIXAssetCategory.Interactive,
                "Interactives/mach_ferrum_manometer_console", "Models/Hangar/Props/hangar_forge_console",
                144f, 44f, -135f, 2.8f, 2.9f, 2.4f, solid: true,
                FerrumIXInteractKind.ManometerGamma, "manometer_gamma", 4.6f,
                "Equalizar Manômetro Gama (Selo Criogênico do Anel)", "Equalize Manometer Gamma (Ring Cryo-Seal)");

            // Portão Blindado da Refinaria (bloqueia 03d até Malha de Pressão ou Dilema)
            AddSlot("Gate_RefineryBlastDoor", FerrumIXAssetCategory.Interactive,
                "Architecture/arch_ferrum_refinery_blast_gate", "Models/Hangar/Props/hangar_blast_door",
                0f, 76f, 0f, 14.0f, 10.5f, 4.0f, solid: true,
                FerrumIXInteractKind.RefineryBlastGate, "gate_refinery", 7.5f,
                "Destravar Portão Blindado da Refinaria", "Unlock Refinery Blast Gate");

            // Pedestal do Fragmento 3/7 — Cristal Cinético (Modelo 3D real cristal_destino_03.fbx!)
            AddSlot("Altar_KineticCrystal03", FerrumIXAssetCategory.Interactive,
                "Crystals/cristal_destino_03", "Models/Crystals/cristal_destino_03",
                0f, 174f, 0f, 2.4f, 4.2f, 2.4f, solid: false,
                FerrumIXInteractKind.KineticCrystalAltar, FerrumIXIds.DestinyCrystalItemId, 5.2f,
                "Recolher Fragmento 3/7 — Cristal Cinético", "Claim Fragment 3/7 — Kinetic Crystal");

            // 4 Baús de Tesouro (3 Normais + 1 Super Baú antes do Núcleo — todos < 4m com modelos reais!)
            AddSlot("Chest_01_Platform", FerrumIXAssetCategory.Interactive,
                "Interactives/chest_ferrum_supply", "Models/KharDun/treasure_chest_anu",
                -36f, -112f, 45f, 2.0f, 1.5f, 1.6f, solid: true,
                FerrumIXInteractKind.TreasureChest, FerrumIXIds.Chest01Platform, 3.8f,
                "Abrir Baú da Plataforma Oxidada", "Open Oxidized Platform Chest");

            AddSlot("Chest_02_SouthDome", FerrumIXAssetCategory.Interactive,
                "Interactives/chest_ferrum_supply", "Models/KharDun/treasure_chest_anu",
                -154f, 22f, 130f, 2.0f, 1.5f, 1.6f, solid: true,
                FerrumIXInteractKind.TreasureChest, FerrumIXIds.Chest02SouthDome, 3.8f,
                "Abrir Baú de Suprimentos da Cúpula Sul", "Open South Dome Supply Chest");

            AddSlot("Chest_03_PressureGrid", FerrumIXAssetCategory.Interactive,
                "Interactives/chest_ferrum_supply", "Models/KharDun/treasure_chest_anu",
                158f, -40f, -45f, 2.0f, 1.5f, 1.6f, solid: true,
                FerrumIXInteractKind.TreasureChest, FerrumIXIds.Chest03PressureGrid, 3.8f,
                "Abrir Baú da Malha de Pressão", "Open Pressure Grid Chest");

            AddSlot("SuperChest_04_Refinery", FerrumIXAssetCategory.Interactive,
                "Interactives/super_chest_ferrum_vault", "Models/KharDun/super_treasure_chest_anu",
                28f, 92f, -135f, 2.4f, 1.9f, 2.0f, solid: true,
                FerrumIXInteractKind.SuperChest, FerrumIXIds.SuperChest04Refinery, 4.2f,
                "Abrir Super Baú do Cofre da Refinaria", "Open Refinery Vault Super Chest");

            // =========================================================================
            // 2. ARQUITETURA MONUMENTAL DA FORNALHA (Torreões, Pontes, Guindastes, Cúpula Sul)
            // =========================================================================
            // Torres Gigantes de Fundição (com cascatas de lava — silhueta exata da loading_ferrum_ix.jpg!)
            AddSlot("Tower_Foundry_SW", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_foundry_tower", "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                -74f, -86f, 25f, 36f, 64f, 36f, solid: false, yOverride: -5f);
            AddSlot("Tower_Foundry_SE", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_foundry_tower", "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                76f, -82f, -20f, 36f, 68f, 36f, solid: false, yOverride: -5f);
            AddSlot("Tower_Foundry_NW", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_foundry_tower", "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                -76f, 64f, 15f, 40f, 76f, 40f, solid: false, yOverride: -5f);
            AddSlot("Tower_Foundry_NE", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_foundry_tower", "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                80f, 82f, -35f, 40f, 74f, 40f, solid: false, yOverride: -5f);
            AddSlot("Tower_RefineryCore_North", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_refinery_citadel", "Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                0f, 208f, 180f, 54f, 96f, 54f, solid: false, yOverride: 2f);

            // Cúpula Civil da Cúpula Sul (03b)
            AddSlot("Dome_SouthCivic_Shell", FerrumIXAssetCategory.Dome,
                "Architecture/arch_ferrum_civic_dome", "Models/AureaNexo/Buildings/building_astral_lyceum_rotunda_dome",
                -132f, 4f, 0f, 26f, 18f, 26f, solid: false, yOverride: 4.5f);

            // Abrigos dos 400 Operários e NPCs Operários na Cúpula Sul
            AddSlot("Shelter_SouthDome_A", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_worker_shelter", "Models/KharDun/camp_shelter_khardun",
                -154f, -14f, 40f, 7.5f, 4.5f, 6.0f, solid: true);
            AddSlot("Shelter_SouthDome_B", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_worker_shelter", "Models/KharDun/camp_shelter_khardun",
                -114f, 24f, -135f, 7.5f, 4.5f, 6.0f, solid: true);
            AddSlot("NPC_Worker_01", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_operario", "Models/KharDun/npc_koor_miner_a",
                -142f, -8f, 55f, 0.95f, 1.72f, 0.95f);
            AddSlot("NPC_Worker_02", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_operario", "Models/KharDun/npc_koor_scavenger_b",
                -122f, 18f, -140f, 0.95f, 1.72f, 0.95f);
            AddSlot("NPC_Worker_03", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_operario", "Models/KharDun/npc_koor_miner_a",
                -138f, 20f, 170f, 0.95f, 1.72f, 0.95f);

            // Guindastes Pórticos Industriais (Homenagem ao salto de Dante no guindaste!)
            AddSlot("Crane_Platform_East", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_gantry_crane", "Models/Hangar/Props/hangar_gantry_crane",
                34f, -134f, -90f, 14f, 16f, 10f, solid: true);
            AddSlot("Crane_Platform_West", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_gantry_crane", "Models/Hangar/Props/hangar_gantry_crane",
                -34f, -132f, 90f, 14f, 16f, 10f, solid: true);
            AddSlot("Crane_Crossroads_NW", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_gantry_crane", "Models/Hangar/Props/hangar_gantry_crane",
                -38f, 24f, 45f, 14f, 16f, 10f, solid: true);
            AddSlot("Crane_PressureGrid_Center", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_gantry_crane", "Models/Hangar/Props/hangar_gantry_crane",
                128f, -4f, 0f, 14f, 16f, 10f, solid: true);

            // Fornalhas / Cadinhos de Metal Líquido (Hangar Ship Forge reutilizado!)
            AddSlot("Crucible_Crossroads_W", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_slag_crucible", "Models/Hangar/Props/hangar_ship_forge",
                -42f, -38f, 35f, 9f, 8f, 9f, solid: true);
            AddSlot("Crucible_Crossroads_E", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_slag_crucible", "Models/Hangar/Props/hangar_ship_forge",
                42f, -38f, -35f, 9f, 8f, 9f, solid: true);
            AddSlot("Crucible_Arena_West", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_slag_crucible", "Models/Hangar/Props/hangar_ship_forge",
                -34f, 146f, 90f, 10f, 9f, 10f, solid: true);
            AddSlot("Crucible_Arena_East", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_slag_crucible", "Models/Hangar/Props/hangar_ship_forge",
                34f, 146f, -90f, 10f, 9f, 10f, solid: true);

            // Braços Robóticos de Solda & Dutos de Vapor na Malha de Pressão (03c)
            AddSlot("RobotArm_Grid_01", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_welding_arm", "Models/Hangar/Props/hangar_robot_arms",
                104f, -12f, 40f, 5f, 6.5f, 5f, solid: true);
            AddSlot("RobotArm_Grid_02", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_welding_arm", "Models/Hangar/Props/hangar_robot_arms",
                156f, 24f, -110f, 5f, 6.5f, 5f, solid: true);
            AddSlot("PipeWall_Grid_N", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_acid_pipe_wall", "Models/AureaNexo/Architecture/arch_duct_pipes_wall",
                130f, -52f, 0f, 16f, 9f, 4f, solid: true);
            AddSlot("PipeWall_Dome_AcidN", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_acid_pipe_wall", "Models/AureaNexo/Architecture/arch_duct_outfall_wall",
                -82f, 26f, 180f, 14f, 8f, 4f, solid: false, yOverride: 1.5f);
            AddSlot("PipeWall_Dome_AcidS", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_acid_pipe_wall", "Models/AureaNexo/Architecture/arch_duct_outfall_wall",
                -82f, -22f, 0f, 14f, 8f, 4f, solid: false, yOverride: 1.5f);

            // Arcos Metálicos nas Pontes de Aço (03a -> Central e Central -> 03d)
            AddSlot("BridgeArch_River1_S", FerrumIXAssetCategory.Bridge,
                "Architecture/arch_ferrum_riveted_bridge_arch", "Models/KharDun/prop_mine_support_arch",
                0f, -84f, 0f, 16f, 11f, 4f);
            AddSlot("BridgeArch_River1_N", FerrumIXAssetCategory.Bridge,
                "Architecture/arch_ferrum_riveted_bridge_arch", "Models/KharDun/prop_mine_support_arch",
                0f, -60f, 0f, 16f, 11f, 4f);
            AddSlot("BridgeArch_Waterfall_S", FerrumIXAssetCategory.Bridge,
                "Architecture/arch_ferrum_riveted_bridge_arch", "Models/KharDun/prop_mine_support_arch",
                0f, 52f, 0f, 18f, 12f, 4f);
            AddSlot("BridgeArch_Waterfall_N", FerrumIXAssetCategory.Bridge,
                "Architecture/arch_ferrum_riveted_bridge_arch", "Models/KharDun/prop_mine_support_arch",
                0f, 68f, 0f, 18f, 12f, 4f);

            // Props Industriais (Caixotes, Geradores, Contêineres, Pilares Basálticos)
            float[,] crateCoords =
            {
                { -26f, -156f, 15f }, { 26f, -152f, -25f }, { -22f, -104f, 60f }, { 24f, -106f, -40f },
                { -32f, -12f, 10f }, { 34f, 18f, -55f }, { 102f, 22f, 80f }, { 142f, -24f, 15f },
                { -34f, 84f, 25f }, { 34f, 84f, -35f }
            };
            for (int i = 0; i < crateCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_CargoCrate_{i + 1:00}", FerrumIXAssetCategory.Prop,
                    "Props/prop_ferrum_ballistic_crate", "Models/Hangar/Props/hangar_cargo_crate",
                    crateCoords[i, 0], crateCoords[i, 1], crateCoords[i, 2], 3.0f, 2.2f, 3.0f, solid: true);
            }

            float[,] powerCoords =
            {
                { 18f, -162f, 35f }, { -126f, -22f, 70f }, { 124f, 34f, -20f }, { -26f, 96f, 45f }
            };
            for (int i = 0; i < powerCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_PowerCart_{i + 1:00}", FerrumIXAssetCategory.Prop,
                    "Props/prop_ferrum_sulfur_tank", "Models/Hangar/Props/hangar_power_cart",
                    powerCoords[i, 0], powerCoords[i, 1], powerCoords[i, 2], 3.2f, 2.6f, 2.4f, solid: true);
            }

            // Penhascos Basálticos Vulcânicos nas bordas do cânion
            float[,] cliffCoords =
            {
                { -68f, -148f, 12f }, { 70f, -142f, -30f }, { -184f, 8f, 90f },
                { 186f, 4f, -85f }, { -68f, 156f, 40f }, { 68f, 158f, -45f }
            };
            for (int i = 0; i < cliffCoords.GetLength(0); i++)
            {
                AddSlot($"Rock_BasaltCliff_{i + 1:00}", FerrumIXAssetCategory.Prop,
                    "Props/prop_ferrum_slag_cliff", "Models/KharDun/prop_basalt_columns",
                    cliffCoords[i, 0], cliffCoords[i, 1], cliffCoords[i, 2], 22f, 28f, 22f, solid: false, yOverride: -4f);
            }

            return list;
        }

        /// <summary>
        /// Spawns oficiais de monstros, Mini-Boss e Chefe Final de Ferrum-IX com progressão real de nível:
        /// 03a Plataforma (Lv. 22–25) → 03b Cúpulas Civis (Lv. 25–28) → 03c Malha de Pressão (Lv. 27–31) → 03d Núcleo (Lv. 30–34).
        /// </summary>
        public static List<FerrumIXEnemySpawnSpec> GetEnemySpawns()
        {
            return new List<FerrumIXEnemySpawnSpec>
            {
                // --- 03a PLATAFORMA OXIDADA (Sul · Lv. 22–25) ---
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_01", SpeciesId = FerrumIXIds.SlagHoundSpeciesId,
                    DisplayNamePt = "Cão de Escória Industrial", DisplayNameEn = "Industrial Slag Hound",
                    Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 22,
                    PosX = -18f, PosZ = -118f, PatrolRadius = 7f,
                    DropInModelPath = "Models/Monsters/monster_slag_hound",
                    FallbackModelPath = "Models/Monsters/monster_slag_hound", VisualHeightMeters = 1.65f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_02", SpeciesId = FerrumIXIds.SlagHoundSpeciesId,
                    DisplayNamePt = "Cão de Escória Industrial", DisplayNameEn = "Industrial Slag Hound",
                    Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 23,
                    PosX = 18f, PosZ = -112f, PatrolRadius = 7f,
                    DropInModelPath = "Models/Monsters/monster_slag_hound",
                    FallbackModelPath = "Models/Monsters/monster_slag_hound", VisualHeightMeters = 1.65f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_03", SpeciesId = FerrumIXIds.SmogDroneSpeciesId,
                    DisplayNamePt = "Drone de Fumaça Ácida", DisplayNameEn = "Acid Smog Drone",
                    Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 24,
                    PosX = 0f, PosZ = -98f, PatrolRadius = 6f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_smog_drone",
                    FallbackModelPath = "Models/Props/collector_concept_02_hover_drone", VisualHeightMeters = 1.85f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_04", SpeciesId = FerrumIXIds.SlagHoundSpeciesId,
                    DisplayNamePt = "Cão de Escória Alfa", DisplayNameEn = "Alpha Slag Hound",
                    Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 25,
                    PosX = -16f, PosZ = -34f, PatrolRadius = 8f,
                    DropInModelPath = "Models/Monsters/monster_slag_hound",
                    FallbackModelPath = "Models/Monsters/monster_slag_hound", VisualHeightMeters = 1.75f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_05", SpeciesId = FerrumIXIds.SmogDroneSpeciesId,
                    DisplayNamePt = "Drone de Fumaça Ácida", DisplayNameEn = "Acid Smog Drone",
                    Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 25,
                    PosX = 20f, PosZ = -26f, PatrolRadius = 8f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_smog_drone",
                    FallbackModelPath = "Models/Props/collector_concept_02_hover_drone", VisualHeightMeters = 1.85f
                },

                // --- 03b ACESSO ÀS CÚPULAS CIVIS (Oeste · Lv. 26–28) ---
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_06", SpeciesId = FerrumIXIds.SmogDroneSpeciesId,
                    DisplayNamePt = "Drone de Fumaça Ácida", DisplayNameEn = "Acid Smog Drone",
                    Zone = FerrumIXZoneId.Zone03b_CupulasCivis, Level = 26,
                    PosX = -68f, PosZ = -6f, PatrolRadius = 6f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_smog_drone",
                    FallbackModelPath = "Models/Props/collector_concept_02_hover_drone", VisualHeightMeters = 1.85f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_07", SpeciesId = FerrumIXIds.SlagHoundSpeciesId,
                    DisplayNamePt = "Cão de Escória das Trincheiras", DisplayNameEn = "Trench Slag Hound",
                    Zone = FerrumIXZoneId.Zone03b_CupulasCivis, Level = 27,
                    PosX = -86f, PosZ = 8f, PatrolRadius = 6f,
                    DropInModelPath = "Models/Monsters/monster_slag_hound",
                    FallbackModelPath = "Models/Monsters/monster_slag_hound", VisualHeightMeters = 1.75f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_08", SpeciesId = FerrumIXIds.RailTrooperSpeciesId,
                    DisplayNamePt = "Soldado Balístico da Ordem", DisplayNameEn = "Order Rail Trooper",
                    Zone = FerrumIXZoneId.Zone03b_CupulasCivis, Level = 28,
                    PosX = -32f, PosZ = 18f, PatrolRadius = 7f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_rail_trooper",
                    FallbackModelPath = "Models/Characters/Classes/Class_07_LancadorOrbital", VisualHeightMeters = 2.0f
                },

                // --- 03c MALHA DE PRESSÃO (Leste · Lv. 28–31) ---
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_09", SpeciesId = FerrumIXIds.RailTrooperSpeciesId,
                    DisplayNamePt = "Soldado Balístico da Ordem", DisplayNameEn = "Order Rail Trooper",
                    Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 28,
                    PosX = 74f, PosZ = 4f, PatrolRadius = 7f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_rail_trooper",
                    FallbackModelPath = "Models/Characters/Classes/Class_07_LancadorOrbital", VisualHeightMeters = 2.0f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_10", SpeciesId = FerrumIXIds.SlagHoundSpeciesId,
                    DisplayNamePt = "Cão de Escória da Caldeira", DisplayNameEn = "Boiler Slag Hound",
                    Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 29,
                    PosX = 114f, PosZ = -22f, PatrolRadius = 7f,
                    DropInModelPath = "Models/Monsters/monster_slag_hound",
                    FallbackModelPath = "Models/Monsters/monster_slag_hound", VisualHeightMeters = 1.80f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_11", SpeciesId = FerrumIXIds.SmogDroneSpeciesId,
                    DisplayNamePt = "Drone Tóxico de Alta Pressão", DisplayNameEn = "High-Pressure Smog Drone",
                    Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 30,
                    PosX = 138f, PosZ = 6f, PatrolRadius = 7f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_smog_drone",
                    FallbackModelPath = "Models/Props/collector_concept_02_hover_drone", VisualHeightMeters = 1.95f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_12", SpeciesId = FerrumIXIds.RailTrooperSpeciesId,
                    DisplayNamePt = "Atirador Balístico Elite", DisplayNameEn = "Elite Rail Trooper",
                    Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 31,
                    PosX = 136f, PosZ = 38f, PatrolRadius = 6f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_rail_trooper",
                    FallbackModelPath = "Models/Characters/Classes/Class_07_LancadorOrbital", VisualHeightMeters = 2.05f
                },

                // --- 03d NÚCLEO DA REFINARIA (Norte · Lv. 31–34 · Mini-Boss + Chefe Final!) ---
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_13", SpeciesId = FerrumIXIds.RailTrooperSpeciesId,
                    DisplayNamePt = "Guarda Balístico da Refinaria", DisplayNameEn = "Refinery Rail Guard",
                    Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 31,
                    PosX = -18f, PosZ = 32f, PatrolRadius = 6f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_rail_trooper",
                    FallbackModelPath = "Models/Characters/Classes/Class_07_LancadorOrbital", VisualHeightMeters = 2.05f
                },
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_mob_14", SpeciesId = FerrumIXIds.RailTrooperSpeciesId,
                    DisplayNamePt = "Guarda Balístico da Refinaria", DisplayNameEn = "Refinery Rail Guard",
                    Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 32,
                    PosX = 18f, PosZ = 32f, PatrolRadius = 6f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_rail_trooper",
                    FallbackModelPath = "Models/Characters/Classes/Class_07_LancadorOrbital", VisualHeightMeters = 2.05f
                },
                // Mini-Boss da Antecâmara: Andarilho de Cerco de Ferrum-IX (Lv. 32)
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_miniboss_siege_walker", SpeciesId = FerrumIXIds.SiegeWalkerSpeciesId,
                    DisplayNamePt = "Andarilho de Cerco de Ferrum-IX", DisplayNameEn = "Ferrum-IX Siege Walker",
                    Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 32,
                    IsMiniBoss = true,
                    PosX = 0f, PosZ = 94f, PatrolRadius = 5f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Bosses/boss_ferrum_siege_walker",
                    FallbackModelPath = "Models/Monsters/monster_mechanical_dragon", VisualHeightMeters = 3.6f
                },
                // Chefe Final da 3ª Fase: General Blindado Kargos (Lv. 34 — modelo 3D real monster_iron_general.fbx!)
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_boss_kargos", SpeciesId = FerrumIXIds.IronGeneralBossId,
                    DisplayNamePt = "General Blindado Kargos", DisplayNameEn = "Armored General Kargos",
                    Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 34,
                    IsFinalBoss = true,
                    PosX = 0f, PosZ = 154f, PatrolRadius = 4f,
                    DropInModelPath = "Models/Monsters/monster_iron_general",
                    FallbackModelPath = "Models/Monsters/monster_iron_general", VisualHeightMeters = 3.55f
                }
            };
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
