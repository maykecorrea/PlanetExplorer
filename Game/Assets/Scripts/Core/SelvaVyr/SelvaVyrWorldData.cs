using System;
using System.Collections.Generic;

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
        public bool IsHordeReinforcement; // Surge extra na Provação da Vida Frágil ou Terceira Via
        public float PosX;
        public float PosZ;
        public float PatrolRadius;
        public string DropInModelPath;
        public string FallbackModelPath;
        public float VisualHeightMeters;
    }

    /// <summary>
    /// Planta analítica 100% C# puro (zero UnityEngine) da <b>6ª Fase — Selva Venenosa de Vyr (400m × 400m)</b>,
    /// inspirada 1:1 na arte oficial <c>loading_selva_vyr.jpg</c>:
    /// - <b>06a Pântano de Esporos</b> (Sul, Z = -185..-80, Y = 0.0m: cais de raízes vivas, Extração, Nyra Astria,
    ///   Flor-Mãe Alfa, Checkpoint 1, Baú 1, poças de veneno ácido, mobs Lv. 65–68);
    /// - <b>06b Raízes da Copa-Mãe</b> (Oeste, X = -175..-40, Y = +2.0m: passarelas elevadas de raízes colossais,
    ///   Flores-Mãe Beta e Gama, Fonte de Néctar Purificador, Checkpoint 2, Baú 2, mobs Lv. 69–72);
    /// - <b>06c Berçário Dracônico</b> (Leste, X = +40..+175, Y = +2.6m: ninho de vitral orgânico, Cria Albina da Copa-Mãe
    ///   com Dilema Moral 3 Vias, Baú 3, Mini-Boss Soberana Bioluminescente de Vyr Lv. 75, mobs Lv. 72–75);
    /// - <b>06d Santuário da Draga Alquímica</b> (Norte, Z = +70..+190, Y = +4.0m: Barreira de Esporos / Comporta Alquímica,
    ///   Checkpoint 3, Super Baú 4, Arena da Draga Incendiária com Boss Final Alquimista Corrompido da Ordem Lv. 78
    ///   e Altar do Fragmento 6/7 — Cristal da Vida).
    /// </summary>
    public static class SelvaVyrWorldData
    {
        public const float HalfExtentMeters = 200f; // -200m .. +200m (400m × 400m)
        public const float DefaultSpawnX = 0f;
        public const float DefaultSpawnZ = -162f;
        public const float ArenaCenterX = 0f;
        public const float ArenaCenterZ = 148f;
        public const float ArenaRadius = 42f;

        public static string GetZoneDisplayName(SelvaVyrZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case SelvaVyrZoneId.Zone06a_PantanoDeEsporos:
                    return english ? "06a · Spore Swamp" : "06a · Pântano de Esporos";
                case SelvaVyrZoneId.Zone06b_RaizesDaCopaMae:
                    return english ? "06b · Mother-Canopy Roots" : "06b · Raízes da Copa-Mãe";
                case SelvaVyrZoneId.Zone06c_BercarioDraconico:
                    return english ? "06c · Draconic Nursery" : "06c · Berçário Dracônico";
                case SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica:
                    return english ? "06d · Alchemical Dredge Sanctuary" : "06d · Santuário da Draga Alquímica";
                default:
                    return "Selva de Vyr";
            }
        }

        public static SelvaVyrZoneId ClassifyZone(float x, float z)
        {
            if (z <= -66f) return SelvaVyrZoneId.Zone06a_PantanoDeEsporos;
            if (z >= 66f) return SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica;
            if (x <= -40f) return SelvaVyrZoneId.Zone06b_RaizesDaCopaMae;
            if (x >= 40f) return SelvaVyrZoneId.Zone06c_BercarioDraconico;
            return z < 0f ? SelvaVyrZoneId.Zone06a_PantanoDeEsporos : SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica;
        }

        /// <summary>Lagoas profundas de veneno ácido sob as pontes de raízes (fora dos decks caminháveis).</summary>
        public static bool IsVenomLagoonOrGorge(float x, float z)
        {
            // Lagoa Sul de Esporos Venenosos (entre 06a e Clareira Central)
            if (z >= -81f && z <= -51f) return true;
            // Garganta Corrosiva Norte (entre Clareira Central e 06d Santuário da Draga)
            if (z >= 49f && z <= 71f && x >= -140f && x <= 140f) return true;
            // Fosso tóxico-bioluminescente contornando a Arena da Draga Incendiária
            float dx = x - ArenaCenterX;
            float dz = z - ArenaCenterZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (z > 100f && d > ArenaRadius + 1.5f && d < ArenaRadius + 24f) return true;
            return false;
        }

        /// <summary>
        /// Poças rasas de veneno ácido sobre o solo do pântano (dano ambiental ao pisar dentro;
        /// jogador fica protegido fora das poças e sobre as passarelas elevadas de raízes!).
        /// </summary>
        public static bool IsSurfaceAcidVenomPool(float x, float z)
        {
            if (InCircle(x, z, -28f, -134f, 8.2f)) return true;
            if (InCircle(x, z, 30f, -138f, 8.2f)) return true;
            if (InCircle(x, z, -32f, -24f, 7.2f)) return true;
            if (InCircle(x, z, 32f, -22f, 7.2f)) return true;
            return false;
        }

        public static bool IsVenomHazard(float x, float z) =>
            IsVenomLagoonOrGorge(x, z) || IsSurfaceAcidVenomPool(x, z);

        /// <summary>
        /// Amostra a altura caminhável oficial <c>Y</c> em qualquer coordenada (X, Z).
        /// Todas as 4 zonas conectam-se por passarelas de raízes contínuas sem lacunas.
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -5f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            // 1. 06a — Pântano de Esporos & Cais de Raízes Vivas (Sul: X [-52..52], Z [-185..-80], Y = 0.0m)
            if (x >= -52f && x <= 52f && z >= -185f && z <= -80f)
                TryPlate(0.0f);

            // 2. Três Pontes de Raízes sobre a Lagoa Sul de Veneno (Z [-84..-48], rampa 0.0m -> 1.4m)
            if (z >= -84f && z <= -48f)
            {
                bool onBridge = (x >= -16f && x <= 16f)
                             || (x >= -44f && x <= -28f)
                             || (x >= 28f && x <= 44f);
                if (onBridge)
                {
                    float t = Clamp01((z - (-82f)) / 32f);
                    TryPlate(Lerp(0.0f, 1.4f, t));
                }
            }

            // 3. Clareira Bioluminescente Central (Encruzilhada da Copa-Mãe: X [-50..50], Z [-50..50], Y = 1.4m)
            if (x >= -50f && x <= 50f && z >= -50f && z <= 50f)
                TryPlate(1.4f);

            // 4. 06b — Passarela Elevada de Raízes Oeste (X [-106..-46], Z [-20..22], rampa 1.4m -> 2.0m)
            if (x >= -106f && x <= -46f && z >= -20f && z <= 22f)
            {
                float t = Clamp01(((-48f) - x) / 52f);
                TryPlate(Lerp(1.4f, 2.0f, t));
            }

            // 5. 06b — Raízes da Copa-Mãe (Oeste: X [-175..-92], Z [-58..64], Y = 2.0m + Coroa Circular)
            if (x >= -175f && x <= -92f && z >= -58f && z <= 64f)
                TryPlate(2.0f);
            if (InCircle(x, z, -134f, 4f, 44f))
                TryPlate(2.0f);

            // 6. 06b -> 06d Passarela Suspensa de Raízes Noroeste (X [-124..-36], Z [46..62], rampa 2.0m -> 4.0m)
            if (x >= -124f && x <= -36f && z >= 46f && z <= 62f)
            {
                float t = Clamp01((x - (-120f)) / 80f);
                TryPlate(Lerp(2.0f, 4.0f, t));
            }

            // 7. 06c — Passarela Leste do Berçário Dracônico (X [46..102], Z [-22..24], rampa 1.4m -> 2.6m)
            if (x >= 46f && x <= 102f && z >= -22f && z <= 24f)
            {
                float t = Clamp01((x - 48f) / 50f);
                TryPlate(Lerp(1.4f, 2.6f, t));
            }

            // 8. 06c — Berçário Dracônico de Vitral Orgânico (Leste: X [92..175], Z [-56..62], Y = 2.6m + Ninho Circular)
            if (x >= 92f && x <= 175f && z >= -56f && z <= 62f)
                TryPlate(2.6f);
            if (InCircle(x, z, 134f, 6f, 44f))
                TryPlate(2.6f);

            // 9. 06c -> 06d Passarela Suspensa de Raízes Nordeste (X [36..126], Z [46..62], rampa 2.6m -> 4.0m)
            if (x >= 36f && x <= 126f && z >= 46f && z <= 62f)
            {
                float t = Clamp01((122f - x) / 82f);
                TryPlate(Lerp(2.6f, 4.0f, t));
            }

            // 10. 06d — Grande Viaduto de Raízes sobre a Garganta Ácida (X [-18..18], Z [46..84], rampa 1.4m -> 4.0m)
            if (x >= -18f && x <= 18f && z >= 46f && z <= 84f)
            {
                float t = Clamp01((z - 48f) / 32f);
                TryPlate(Lerp(1.4f, 4.0f, t));
            }

            // 11. 06d — Antecâmara do Santuário da Draga Alquímica (X [-50..50], Z [70..112], Y = 4.0m)
            if (x >= -50f && x <= 50f && z >= 70f && z <= 112f)
                TryPlate(4.0f);

            // 12. 06d — Acesso Norte da Arena da Draga Incendiária (X [-20..20], Z [106..122], Y = 4.0m)
            if (x >= -20f && x <= 20f && z >= 106f && z <= 122f)
                TryPlate(4.0f);

            // 13. 06d — Arena Circular da Draga Incendiária (Center (0, 148), R = 42m, Z = 106..190, Y = 4.0m)
            if (InCircle(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius))
                TryPlate(4.0f);

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        /// <summary>Altura visual do relevo da ravina selvagem fora dos decks caminháveis.</summary>
        public static float SampleTerrainVisualY(float x, float z)
        {
            if (IsVenomLagoonOrGorge(x, z)) return -5.4f;

            // Borda aberta em declive suave até o vale infinito de copas e névoa (sem paredões!)
            float edgeX = Math.Max(0f, Math.Abs(x) - 168f);
            float edgeZ = Math.Max(0f, Math.Abs(z) - 178f);
            float openDrop = Math.Min(4.5f, (edgeX + edgeZ) * 0.08f);
            float organicUndulation = (float)(Math.Sin(x * 0.048) * Math.Cos(z * 0.048) * 1.35 + Math.Sin((x - z) * 0.024) * 1.0);
            return -2.4f - openDrop + organicUndulation;
        }

        /// <summary>
        /// Catálogo completo de slots 3D plug-and-play da 6ª Fase (Selva Venenosa de Vyr — 90+ slots):
        /// tenta primeiro <c>Models/SelvaVyr/{Architecture,Flora,Props,NPCs}/...</c> e cai automaticamente em
        /// modelos 3D reais existentes em <c>Resources/</c> (Stage01Props, VaelMora, KharDun, AureaNexo, Hangar,
        /// Characters/Legendaries, Monsters, Crystals, Prefabs/World).
        /// Todos os interagíveis [F] respeitam <c>ExpectedSizeX &lt; 24f</c>, <c>ExpectedSizeZ &lt; 24f</c>
        /// e passam 100% no <c>InteractableVisualGuard</c>.
        /// </summary>
        public static List<SelvaVyrAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<SelvaVyrAssetSlotSpec>(104);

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
            // 1. INTERAGÍVEIS [F] OFICIAIS (16 slots · todos com visual 3D real < 24m!)
            // =========================================================================
            // 3 Checkpoints Monólitos Cósmicos
            AddSlot("CP_01_Spores", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_checkpoint_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -18f, -152f, 25f, 2.6f, 3.0f, 2.6f, solid: true,
                SelvaVyrInteractKind.Checkpoint, SelvaVyrIds.Checkpoint01Spores, 4.5f,
                "Ativar Checkpoint · 06a Pântano de Esporos", "Activate Checkpoint · 06a Spore Swamp");

            AddSlot("CP_02_Canopy", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_checkpoint_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -110f, -14f, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                SelvaVyrInteractKind.Checkpoint, SelvaVyrIds.Checkpoint02Canopy, 4.5f,
                "Ativar Checkpoint · 06b Raízes da Copa-Mãe", "Activate Checkpoint · 06b Mother-Canopy Roots");

            AddSlot("CP_03_NurseryDredge", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_checkpoint_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -22f, 92f, 15f, 2.6f, 3.0f, 2.6f, solid: true,
                SelvaVyrInteractKind.Checkpoint, SelvaVyrIds.Checkpoint03Nursery, 4.5f,
                "Ativar Checkpoint · 06d Santuário da Draga", "Activate Checkpoint · 06d Dredge Sanctuary");

            // Pad de Extração para a Nave-Mãe (Cais de Raízes Vivas em 06a)
            AddSlot("Beacon_MothershipExtract", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_extraction_beacon", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                0f, -176f, 0f, 3.4f, 4.6f, 3.4f, solid: true,
                SelvaVyrInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar à Nave-Mãe Planetária", "Return to Planetary Mothership");

            // Herói Lendário: Nyra Astria (06a Pântano de Esporos — modelo 3D real Legendary_05_NyraAstria!)
            AddSlot("NPC_NyraAstria", SelvaVyrAssetCategory.Npc,
                "NPCs/npc_vyr_nyra_astria", "Models/Characters/Legendaries/Legendary_05_NyraAstria",
                14f, -142f, -140f, 1.0f, 1.85f, 1.0f, solid: false,
                SelvaVyrInteractKind.NyraCompanion, SelvaVyrIds.NyraHeroKey, 4.8f,
                "Conversar com Nyra Astria (Híbrida Dracônica)", "Speak with Nyra Astria (Draconic Hybrid)");

            // NPC Âncora do Dilema Moral (06c Berçário Dracônico): Cria Albina da Copa-Mãe
            AddSlot("NPC_CriaAlbina", SelvaVyrAssetCategory.Npc,
                "NPCs/npc_vyr_cria_albina", "Models/Monsters/monster_crystal_wyvern",
                146f, 12f, -120f, 1.6f, 1.55f, 1.6f, solid: false,
                SelvaVyrInteractKind.CriaAlbinaDilemma, SelvaVyrIds.CriaAlbinaNpcId, 5.2f,
                "Proteger a Cria Albina da Copa-Mãe · Dilema Moral", "Aid the Albino Hatchling · Moral Dilemma");

            // Puzzle "A Respiração da Copa-Mãe": 3 Flores-Mãe (Alfa em 06a, Beta e Gama em 06b)
            AddSlot("Puzzle_MotherFlower_Alpha", SelvaVyrAssetCategory.Interactive,
                "Flora/flora_vyr_mother_flower_alpha", "Models/Stage01Props/prop_flower_alien_01",
                -26f, -108f, 35f, 3.4f, 3.8f, 3.4f, solid: true,
                SelvaVyrInteractKind.MotherFlowerAlpha, "mother_flower_alpha", 4.8f,
                "Polinizar Flor-Mãe Alfa (Ventos Biológicos)", "Pollinate Mother-Flower Alpha (Bio-Winds)");

            AddSlot("Puzzle_MotherFlower_Beta", SelvaVyrAssetCategory.Interactive,
                "Flora/flora_vyr_mother_flower_beta", "Models/Stage01Props/prop_flower_alien_02",
                -126f, -34f, 90f, 3.4f, 3.8f, 3.4f, solid: true,
                SelvaVyrInteractKind.MotherFlowerBeta, "mother_flower_beta", 4.8f,
                "Polinizar Flor-Mãe Beta (Dutos Naturais da Copa)", "Pollinate Mother-Flower Beta (Canopy Ducts)");

            AddSlot("Puzzle_MotherFlower_Gamma", SelvaVyrAssetCategory.Interactive,
                "Flora/flora_vyr_mother_flower_gamma", "Models/Stage01Props/prop_flower_alien_01",
                -146f, 46f, 140f, 3.6f, 4.0f, 3.6f, solid: true,
                SelvaVyrInteractKind.MotherFlowerGamma, "mother_flower_gamma", 4.8f,
                "Polinizar Flor-Mãe Gama (Selo de Nuvens Tóxicas)", "Pollinate Mother-Flower Gamma (Toxic Cloud Seal)");

            // Fonte de Néctar Purificador em 06b (restaura 100% HP/MP + purifica veneno!)
            AddSlot("Fountain_PurifyingNectar", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_nectar_fountain", "Models/AureaNexo/Props/prop_district_crystal_fountain",
                -152f, 4f, 90f, 4.2f, 3.4f, 4.2f, solid: true,
                SelvaVyrInteractKind.NectarPurifyingFountain, "nectar_fountain_06b", 5.0f,
                "Fonte de Néctar Purificador (100% HP/MP & Antídoto)", "Purifying Nectar Fountain (100% HP/MP & Antidote)");

            // Barreira de Esporos / Comporta Alquímica (bloqueia 06d até Respiração da Copa-Mãe ou Dilema!)
            AddSlot("Gate_DredgeSporeBarrier", SelvaVyrAssetCategory.Interactive,
                "Architecture/arch_vyr_dredge_spore_gate", "Models/VaelMora/portao_de_luz_arco",
                0f, 74f, 0f, 14.0f, 10.2f, 4.0f, solid: true,
                SelvaVyrInteractKind.DredgeSporeBarrier, "gate_dredge_barrier", 7.5f,
                "Abrir Barreira de Esporos / Comporta Alquímica", "Open Spore Barrier / Alchemical Floodgate");

            // Altar do Fragmento 6/7 — Cristal da Vida (Modelo 3D real Models/Crystals/cristal_destino_06!)
            AddSlot("Altar_LifeCrystal06", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_life_crystal_altar", "Models/Crystals/cristal_destino_06",
                0f, 178f, 0f, 2.4f, 4.3f, 2.4f, solid: false,
                SelvaVyrInteractKind.LifeCrystalAltar, SelvaVyrIds.DestinyCrystalItemId, 5.4f,
                "Recolher Fragmento 6/7 — Cristal da Vida", "Claim Fragment 6/7 — Crystal of Life");

            // 4 Baús de Tesouro (3 Normais + 1 Super Baú no Santuário da Draga)
            AddSlot("Chest_01_Spores", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_spore_chest", "Models/KharDun/treasure_chest_anu",
                38f, -118f, -40f, 2.0f, 1.5f, 1.6f, solid: true,
                SelvaVyrInteractKind.TreasureChest, SelvaVyrIds.Chest01Spores, 3.8f,
                "Abrir Baú do Pântano de Esporos", "Open Spore Swamp Chest");

            AddSlot("Chest_02_Canopy", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_spore_chest", "Models/KharDun/treasure_chest_anu",
                -158f, -36f, 55f, 2.0f, 1.5f, 1.6f, solid: true,
                SelvaVyrInteractKind.TreasureChest, SelvaVyrIds.Chest02Canopy, 3.8f,
                "Abrir Baú das Raízes da Copa-Mãe", "Open Mother-Canopy Roots Chest");

            AddSlot("Chest_03_Nursery", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_spore_chest", "Models/KharDun/treasure_chest_anu",
                158f, -38f, -55f, 2.0f, 1.5f, 1.6f, solid: true,
                SelvaVyrInteractKind.TreasureChest, SelvaVyrIds.Chest03Nursery, 3.8f,
                "Abrir Baú do Berçário Dracônico", "Open Draconic Nursery Chest");

            AddSlot("SuperChest_04_Dredge", SelvaVyrAssetCategory.Interactive,
                "Props/prop_vyr_dredge_super_chest", "Models/KharDun/super_treasure_chest_anu",
                30f, 94f, -135f, 2.4f, 1.9f, 2.0f, solid: true,
                SelvaVyrInteractKind.SuperChest, SelvaVyrIds.SuperChest04Dredge, 4.2f,
                "Abrir Super Baú da Draga Alquímica", "Open Alchemical Dredge Super Chest");

            // =========================================================================
            // 2. COLOSSAL COPA-MÃE & ARQUITETURA ORGÂNICA (Silhueta de loading_selva_vyr.jpg!)
            // =========================================================================
            // Grande Tronco da Copa-Mãe erguendo-se ao Norte da Arena (marco colossal visível do mapa inteiro!)
            AddSlot("Landmark_ColossalMotherCanopy", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_mother_canopy_trunk", "Models/VaelMora/Bosses/boss_arvore_ancestral",
                0f, 214f, 180f, 58f, 108f, 58f, solid: false, yOverride: -2f);

            // Raízes-Ponte Monumentais em Arco cruzando as Lagoas e Gargantas
            AddSlot("RootArch_SouthLagoon_S", SelvaVyrAssetCategory.Bridge,
                "Architecture/arch_vyr_root_arch", "Models/VaelMora/Map/vm_root_arch_bridge",
                0f, -76f, 0f, 18f, 12f, 8f);
            AddSlot("RootArch_SouthLagoon_N", SelvaVyrAssetCategory.Bridge,
                "Architecture/arch_vyr_root_arch", "Models/VaelMora/Map/vm_root_arch_bridge",
                0f, -56f, 180f, 18f, 12f, 8f);
            AddSlot("RootArch_NorthGorge_S", SelvaVyrAssetCategory.Bridge,
                "Architecture/arch_vyr_root_arch", "Models/VaelMora/Map/vm_root_arch_bridge",
                0f, 54f, 0f, 20f, 13f, 8f);
            AddSlot("RootArch_NorthGorge_N", SelvaVyrAssetCategory.Bridge,
                "Architecture/arch_vyr_root_arch", "Models/VaelMora/Map/vm_root_arch_bridge",
                0f, 66f, 180f, 20f, 13f, 8f);

            // Arcos de Vitral Orgânico no Berçário Dracônico (06c)
            AddSlot("NurseryArch_StainedGlass_W", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_nursery_stained_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                104f, 6f, 90f, 12f, 11f, 3.6f);
            AddSlot("NurseryArch_StainedGlass_N", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_nursery_stained_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                146f, 30f, 180f, 12f, 11f, 3.6f);
            AddSlot("NurseryArch_StainedGlass_S", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_nursery_stained_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                146f, -16f, 0f, 12f, 11f, 3.6f);

            // Arcos do Santuário Norte (06d) e Planters Cristalinos do Ninho
            AddSlot("SanctuaryArch_North_W", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_sanctuary_arch", "Models/VaelMora/Map/vm_temple_arch",
                -28f, 112f, 25f, 13f, 12f, 4f);
            AddSlot("SanctuaryArch_North_E", SelvaVyrAssetCategory.Architecture,
                "Architecture/arch_vyr_sanctuary_arch", "Models/VaelMora/Map/vm_temple_arch",
                28f, 112f, -25f, 13f, 12f, 4f);
            AddSlot("NurseryPlanter_01", SelvaVyrAssetCategory.Prop,
                "Props/prop_vyr_nursery_nest_planter", "Models/AureaNexo/Props/prop_crystal_flora_planter",
                136f, 20f, 30f, 4.2f, 2.8f, 4.2f, solid: true);
            AddSlot("NurseryPlanter_02", SelvaVyrAssetCategory.Prop,
                "Props/prop_vyr_nursery_nest_planter", "Models/AureaNexo/Props/prop_crystal_flora_planter",
                156f, 20f, -45f, 4.2f, 2.8f, 4.2f, solid: true);

            // =========================================================================
            // 3. DRAGA INCENDIÁRIA DA ORDEM (06d Arena + Cilindros ameaçando 06c!)
            // =========================================================================
            AddSlot("DredgeCrane_Arena_West", SelvaVyrAssetCategory.DredgeMachinery,
                "Architecture/arch_vyr_alchemical_dredge_crane", "Models/Hangar/Props/hangar_gantry_crane",
                -35f, 150f, 90f, 14f, 17f, 10f, solid: true);
            AddSlot("DredgeCrane_Arena_East", SelvaVyrAssetCategory.DredgeMachinery,
                "Architecture/arch_vyr_alchemical_dredge_crane", "Models/Hangar/Props/hangar_gantry_crane",
                35f, 150f, -90f, 14f, 17f, 10f, solid: true);
            AddSlot("ChemicalVat_Arena_NW", SelvaVyrAssetCategory.DredgeMachinery,
                "Props/prop_vyr_chemical_vat", "Models/Hangar/Props/hangar_ship_forge",
                -26f, 168f, 45f, 8.5f, 7.5f, 8.5f, solid: true);
            AddSlot("ChemicalVat_Arena_NE", SelvaVyrAssetCategory.DredgeMachinery,
                "Props/prop_vyr_chemical_vat", "Models/Hangar/Props/hangar_ship_forge",
                26f, 168f, -45f, 8.5f, 7.5f, 8.5f, solid: true);
            AddSlot("AlchemicalPipeline_W", SelvaVyrAssetCategory.DredgeMachinery,
                "Architecture/arch_vyr_alchemical_pipeline", "Models/AureaNexo/Architecture/arch_duct_pipes_wall",
                -44f, 96f, 90f, 15f, 8.5f, 3.6f, solid: true);
            AddSlot("AlchemicalPipeline_E", SelvaVyrAssetCategory.DredgeMachinery,
                "Architecture/arch_vyr_alchemical_pipeline", "Models/AureaNexo/Architecture/arch_duct_pipes_wall",
                44f, 96f, -90f, 15f, 8.5f, 3.6f, solid: true);

            // Cilindros Incendiários Químicos despejados sobre 06c e estocados em 06d
            float[,] canisterCoords =
            {
                { 126f, 18f, 20f }, { 160f, 6f, -35f }, { -34f, 82f, 15f }, { 34f, 82f, -20f }
            };
            for (int i = 0; i < canisterCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_IncendiaryCanister_{i + 1:00}", SelvaVyrAssetCategory.DredgeMachinery,
                    "Props/prop_vyr_incendiary_canister", "Models/Hangar/Props/hangar_power_cart",
                    canisterCoords[i, 0], canisterCoords[i, 1], canisterCoords[i, 2], 3.2f, 2.6f, 2.4f, solid: true);
            }

            // =========================================================================
            // 4. FLORA COLOSSAL BIOLUMINESCENTE (Árvores, Cogumelos Gigantes, Orquídeas)
            // =========================================================================
            // 16 Árvores exuberantes da Selva de Vyr distribuídas pelas bordas das 4 zonas
            float[,] lushTreeCoords =
            {
                { -44f, -166f, 15f }, { 44f, -164f, -30f }, { -46f, -96f, 65f }, { 46f, -94f, -55f },
                { -44f, -38f, 110f }, { 44f, -36f, -125f }, { -44f, 36f, 25f }, { 44f, 38f, -40f },
                { -168f, -44f, 70f }, { -168f, 34f, -15f }, { -102f, -48f, 145f }, { -104f, 52f, -85f },
                { 168f, -44f, -60f }, { 168f, 38f, 20f }, { 102f, -46f, 130f }, { 104f, 50f, -110f }
            };
            for (int i = 0; i < lushTreeCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_CanopyTree_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    alt ? "Flora/flora_vyr_canopy_tree_02" : "Flora/flora_vyr_canopy_tree_01",
                    alt ? "Models/Stage01Props/prop_tree_lush_02" : "Models/Stage01Props/prop_tree_lush_01",
                    lushTreeCoords[i, 0], lushTreeCoords[i, 1], lushTreeCoords[i, 2],
                    11f, 17f + (i % 3) * 3f, 11f, solid: true);
            }

            // 8 Árvores de Vitral Bioluminescente em 06b (Copa-Mãe) e 06c (Berçário Dracônico)
            float[,] glassTreeCoords =
            {
                { -154f, -16f, 20f }, { -120f, 22f, -40f }, { -162f, 54f, 75f }, { -114f, -44f, 135f },
                { 120f, -34f, -30f }, { 162f, -10f, 50f }, { 118f, 32f, -95f }, { 160f, 48f, 140f }
            };
            for (int i = 0; i < glassTreeCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_GlassCanopy_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    alt ? "Flora/flora_vyr_glass_canopy_b" : "Flora/flora_vyr_glass_canopy_a",
                    alt ? "Models/VaelMora/arvore_vidro_b" : "Models/VaelMora/arvore_vidro_a",
                    glassTreeCoords[i, 0], glassTreeCoords[i, 1], glassTreeCoords[i, 2],
                    9f, 14f + (i % 2) * 3f, 9f, solid: true);
            }

            // 4 Árvores Ancestrais Queimadas pela Draga Incendiária em 06d
            float[,] scorchedTreeCoords =
            {
                { -44f, 104f, 35f }, { 44f, 104f, -40f }, { -34f, 126f, 80f }, { 34f, 126f, -85f }
            };
            for (int i = 0; i < scorchedTreeCoords.GetLength(0); i++)
            {
                AddSlot($"Flora_ScorchedRootTree_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    "Flora/flora_vyr_scorched_root_tree", "Models/Stage01Props/prop_tree_ancient_dead",
                    scorchedTreeCoords[i, 0], scorchedTreeCoords[i, 1], scorchedTreeCoords[i, 2],
                    9f, 14f, 9f, solid: true);
            }

            // 12 Cogumelos Bioluminescentes Gigantes (ícone visual de loading_selva_vyr.jpg!)
            float[,] mushroomCoords =
            {
                { -36f, -158f, 20f }, { 34f, -156f, -35f }, { -40f, -118f, 85f }, { 36f, -92f, -65f },
                { -36f, 14f, 40f }, { 36f, 14f, -50f }, { -140f, -12f, 15f }, { -128f, 28f, -70f },
                { 122f, -8f, 60f }, { 154f, 34f, -25f }, { -36f, 88f, 110f }, { 36f, 88f, -115f }
            };
            for (int i = 0; i < mushroomCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_BioMushroom_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    alt ? "Flora/flora_vyr_giant_mushroom_02" : "Flora/flora_vyr_giant_mushroom_01",
                    alt ? "Models/Stage01Props/prop_mushroom_bio_02" : "Models/Stage01Props/prop_mushroom_bio_01",
                    mushroomCoords[i, 0], mushroomCoords[i, 1], mushroomCoords[i, 2],
                    4.6f, 5.2f + (i % 3) * 1.1f, 4.6f, solid: true);
            }

            // 8 Orquídeas Alienígenas Bioluminescentes decorativas (beira das trilhas e poças)
            float[,] flowerCoords =
            {
                { -16f, -168f, 15f }, { 22f, -164f, -45f }, { -22f, -16f, 75f }, { 24f, -14f, -80f },
                { -116f, 6f, 30f }, { -156f, 24f, -60f }, { 112f, 24f, 120f }, { 158f, -24f, -135f }
            };
            for (int i = 0; i < flowerCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_VenomOrchid_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    alt ? "Flora/flora_vyr_venom_orchid_02" : "Flora/flora_vyr_venom_orchid_01",
                    alt ? "Models/Stage01Props/prop_flower_alien_02" : "Models/Stage01Props/prop_flower_alien_01",
                    flowerCoords[i, 0], flowerCoords[i, 1], flowerCoords[i, 2],
                    3.0f, 2.8f, 3.0f, solid: false);
            }

            // 4 Canteiros de Esporos e Flora Subterrânea + 4 Nódulos de Cristal Ciano-Esmeralda
            float[,] sporeBedCoords =
            {
                { -12f, -128f, 25f }, { 14f, -126f, -35f }, { -138f, -46f, 50f }, { 138f, -46f, -50f }
            };
            for (int i = 0; i < sporeBedCoords.GetLength(0); i++)
            {
                bool alt = (i % 2) == 1;
                AddSlot($"Flora_SporeBed_{i + 1:00}", SelvaVyrAssetCategory.Flora,
                    "Flora/flora_vyr_spore_bed",
                    alt ? "Models/KharDun/prop_cave_flora" : "Models/KharDun/prop_cave_mushrooms",
                    sporeBedCoords[i, 0], sporeBedCoords[i, 1], sporeBedCoords[i, 2],
                    3.8f, 2.2f, 3.8f, solid: false);
            }

            float[,] crystalNodeCoords =
            {
                { -24f, 148f, 25f }, { 24f, 148f, -25f }, { -146f, -8f, 60f }, { 146f, 2f, -60f }
            };
            for (int i = 0; i < crystalNodeCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_CrystalRootNode_{i + 1:00}", SelvaVyrAssetCategory.Prop,
                    "Props/prop_vyr_crystal_root_node", "Models/VaelMora/cristal_ciano_nodulo",
                    crystalNodeCoords[i, 0], crystalNodeCoords[i, 1], crystalNodeCoords[i, 2],
                    3.2f, 4.4f, 3.2f, solid: true);
            }

            // 6 Penhascos de Ravina Selvagem emoldurando o horizonte 400m×400m
            float[,] cliffCoords =
            {
                { -72f, -148f, 12f }, { 74f, -144f, -28f }, { -188f, 8f, 88f },
                { 188f, 6f, -86f }, { -72f, 158f, 42f }, { 72f, 158f, -42f }
            };
            for (int i = 0; i < cliffCoords.GetLength(0); i++)
            {
                AddSlot($"Rock_JungleRavineCliff_{i + 1:00}", SelvaVyrAssetCategory.Prop,
                    "Props/prop_vyr_ravine_cliff", "Models/KharDun/prop_basalt_columns",
                    cliffCoords[i, 0], cliffCoords[i, 1], cliffCoords[i, 2],
                    24f, 32f, 24f, solid: false, yOverride: -4f);
            }

            return list;
        }

        /// <summary>
        /// Spawns oficiais de monstros, Mini-Boss e Boss Final da Selva Venenosa de Vyr (progressão Sul → Norte: Lv. 65 → 78):
        /// 06a Pântano de Esporos (Lv. 65–68) → 06b Raízes da Copa-Mãe (Lv. 69–72) →
        /// 06c Berçário Dracônico (Lv. 72–75 · Mini-Boss Soberana Lv. 75) →
        /// 06d Santuário da Draga Alquímica (Lv. 75–78 · Boss Final Alquimista Corrompido Lv. 78).
        /// </summary>
        public static List<SelvaVyrEnemySpawnSpec> GetEnemySpawns()
        {
            return new List<SelvaVyrEnemySpawnSpec>
            {
                // --- 06a PÂNTANO DE ESPOROS (Sul · Lv. 65–68) ---
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_01", SpeciesId = SelvaVyrIds.CarnivoreBloomSpeciesId,
                    DisplayNamePt = "Planta Carnívora de Vyr", DisplayNameEn = "Vyr Carnivore Bloom",
                    Zone = SelvaVyrZoneId.Zone06a_PantanoDeEsporos, Level = 65,
                    PosX = -18f, PosZ = -118f, PatrolRadius = 6f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_carnivore_bloom",
                    FallbackModelPath = "Models/Monsters/monster_carnivore_plant", VisualHeightMeters = 2.15f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_02", SpeciesId = SelvaVyrIds.CarnivoreBloomSpeciesId,
                    DisplayNamePt = "Planta Carnívora de Vyr", DisplayNameEn = "Vyr Carnivore Bloom",
                    Zone = SelvaVyrZoneId.Zone06a_PantanoDeEsporos, Level = 66,
                    PosX = 20f, PosZ = -112f, PatrolRadius = 6f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_carnivore_bloom",
                    FallbackModelPath = "Models/Monsters/monster_carnivore_plant", VisualHeightMeters = 2.20f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_03", SpeciesId = SelvaVyrIds.VenomStalkerSpeciesId,
                    DisplayNamePt = "Predador de Esporos Ácidos", DisplayNameEn = "Acid Spore Stalker",
                    Zone = SelvaVyrZoneId.Zone06a_PantanoDeEsporos, Level = 66,
                    PosX = 0f, PosZ = -96f, PatrolRadius = 7f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_venom_stalker",
                    FallbackModelPath = "Models/Monsters/monster_venom_stalker", VisualHeightMeters = 1.85f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_04", SpeciesId = SelvaVyrIds.CarnivoreBloomSpeciesId,
                    DisplayNamePt = "Planta Carnívora do Pântano", DisplayNameEn = "Swamp Carnivore Bloom",
                    Zone = SelvaVyrZoneId.Zone06a_PantanoDeEsporos, Level = 67,
                    PosX = -16f, PosZ = -34f, PatrolRadius = 7f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_carnivore_bloom",
                    FallbackModelPath = "Models/Monsters/monster_carnivore_plant", VisualHeightMeters = 2.25f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_05", SpeciesId = SelvaVyrIds.VenomStalkerSpeciesId,
                    DisplayNamePt = "Predador de Esporos Alfa", DisplayNameEn = "Alpha Venom Stalker",
                    Zone = SelvaVyrZoneId.Zone06a_PantanoDeEsporos, Level = 68,
                    PosX = 18f, PosZ = -28f, PatrolRadius = 8f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_venom_stalker",
                    FallbackModelPath = "Models/Monsters/monster_venom_stalker", VisualHeightMeters = 1.95f
                },

                // --- 06b RAÍZES DA COPA-MÃE (Oeste · Lv. 69–72) ---
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_06", SpeciesId = SelvaVyrIds.VenomStalkerSpeciesId,
                    DisplayNamePt = "Predador das Raízes Vivas", DisplayNameEn = "Living-Root Venom Stalker",
                    Zone = SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, Level = 69,
                    PosX = -72f, PosZ = -4f, PatrolRadius = 6f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_venom_stalker",
                    FallbackModelPath = "Models/Monsters/monster_venom_stalker", VisualHeightMeters = 1.95f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_07", SpeciesId = SelvaVyrIds.VenomStalkerSpeciesId,
                    DisplayNamePt = "Emboscador Bioluminescente", DisplayNameEn = "Bioluminescent Stalker",
                    Zone = SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, Level = 70,
                    PosX = -116f, PosZ = -24f, PatrolRadius = 7f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_venom_stalker",
                    FallbackModelPath = "Models/Monsters/monster_venom_stalker", VisualHeightMeters = 2.00f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_08", SpeciesId = SelvaVyrIds.CrystalWyvernSpeciesId,
                    DisplayNamePt = "Serpe-Cristal de Vyr", DisplayNameEn = "Vyr Crystal Wyvern",
                    Zone = SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, Level = 71,
                    PosX = -142f, PosZ = 16f, PatrolRadius = 8f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_crystal_wyvern",
                    FallbackModelPath = "Models/Monsters/monster_crystal_wyvern", VisualHeightMeters = 2.45f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_09", SpeciesId = SelvaVyrIds.CrystalWyvernSpeciesId,
                    DisplayNamePt = "Serpe-Cristal da Copa-Mãe", DisplayNameEn = "Canopy Crystal Wyvern",
                    Zone = SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, Level = 72,
                    PosX = -134f, PosZ = 42f, PatrolRadius = 7f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_crystal_wyvern",
                    FallbackModelPath = "Models/Monsters/monster_crystal_wyvern", VisualHeightMeters = 2.55f
                },

                // --- 06c BERÇÁRIO DRACÔNICO (Leste · Lv. 72–75 · Mini-Boss Soberana Lv. 75!) ---
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_10", SpeciesId = SelvaVyrIds.VenomStalkerSpeciesId,
                    DisplayNamePt = "Rastreador do Berçário", DisplayNameEn = "Nursery Venom Stalker",
                    Zone = SelvaVyrZoneId.Zone06c_BercarioDraconico, Level = 72,
                    PosX = 74f, PosZ = 4f, PatrolRadius = 6f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_venom_stalker",
                    FallbackModelPath = "Models/Monsters/monster_venom_stalker", VisualHeightMeters = 2.00f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_11", SpeciesId = SelvaVyrIds.CarnivoreBloomSpeciesId,
                    DisplayNamePt = "Orquídea Predadora de Vitral", DisplayNameEn = "Stained-Glass Carnivore Bloom",
                    Zone = SelvaVyrZoneId.Zone06c_BercarioDraconico, Level = 73,
                    PosX = 114f, PosZ = -22f, PatrolRadius = 7f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_carnivore_bloom",
                    FallbackModelPath = "Models/Monsters/monster_carnivore_plant", VisualHeightMeters = 2.35f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_12", SpeciesId = SelvaVyrIds.CrystalWyvernSpeciesId,
                    DisplayNamePt = "Serpe-Cristal Guardiã", DisplayNameEn = "Guardian Crystal Wyvern",
                    Zone = SelvaVyrZoneId.Zone06c_BercarioDraconico, Level = 74,
                    PosX = 136f, PosZ = -12f, PatrolRadius = 7f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_crystal_wyvern",
                    FallbackModelPath = "Models/Monsters/monster_crystal_wyvern", VisualHeightMeters = 2.60f
                },
                // Mini-Boss: Soberana Bioluminescente de Vyr (Lv. 75)
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_miniboss_bio_sovereign", SpeciesId = SelvaVyrIds.BioSovereignMiniBossId,
                    DisplayNamePt = "Soberana Bioluminescente de Vyr", DisplayNameEn = "Bioluminescent Sovereign of Vyr",
                    Zone = SelvaVyrZoneId.Zone06c_BercarioDraconico, Level = 75,
                    IsMiniBoss = true,
                    PosX = 132f, PosZ = 44f, PatrolRadius = 5f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Bosses/boss_vyr_bio_sovereign",
                    FallbackModelPath = "Models/Monsters/monster_shroom_warden", VisualHeightMeters = 3.70f
                },

                // --- 06d SANTUÁRIO DA DRAGA ALQUÍMICA (Norte · Lv. 75–78 · Boss Final Lv. 78!) ---
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_13", SpeciesId = SelvaVyrIds.CrystalWyvernSpeciesId,
                    DisplayNamePt = "Serpe-Cristal Corrompida", DisplayNameEn = "Corrupted Crystal Wyvern",
                    Zone = SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, Level = 75,
                    PosX = -20f, PosZ = 32f, PatrolRadius = 6f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_crystal_wyvern",
                    FallbackModelPath = "Models/Monsters/monster_crystal_wyvern", VisualHeightMeters = 2.60f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_14", SpeciesId = SelvaVyrIds.VenomStalkerSpeciesId,
                    DisplayNamePt = "Predador Alquímico Elite", DisplayNameEn = "Elite Alchemical Stalker",
                    Zone = SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, Level = 76,
                    PosX = 20f, PosZ = 32f, PatrolRadius = 6f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_venom_stalker",
                    FallbackModelPath = "Models/Monsters/monster_venom_stalker", VisualHeightMeters = 2.10f
                },
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_mob_15", SpeciesId = SelvaVyrIds.CarnivoreBloomSpeciesId,
                    DisplayNamePt = "Flora Incendiada da Draga", DisplayNameEn = "Dredge-Scorched Carnivore Bloom",
                    Zone = SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, Level = 76,
                    PosX = 0f, PosZ = 96f, PatrolRadius = 6f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_carnivore_bloom",
                    FallbackModelPath = "Models/Monsters/monster_carnivore_plant", VisualHeightMeters = 2.50f
                },
                // Boss Final da 6ª Fase: Alquimista Corrompido da Ordem (Lv. 78 — dropa boss_manoplas_soberana_vyr!)
                new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = "vyr_boss_corrupted_alchemist", SpeciesId = SelvaVyrIds.CorruptedAlchemistBossId,
                    DisplayNamePt = "Alquimista Corrompido da Ordem", DisplayNameEn = "Corrupted Order Alchemist",
                    Zone = SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica, Level = 78,
                    IsFinalBoss = true,
                    PosX = 0f, PosZ = 152f, PatrolRadius = 4f,
                    DropInModelPath = $"{SelvaVyrIds.DropInModelsRoot}/Bosses/boss_vyr_corrupted_alchemist",
                    FallbackModelPath = "Models/Monsters/monster_shadow_inquisitor", VisualHeightMeters = 3.60f
                }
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
