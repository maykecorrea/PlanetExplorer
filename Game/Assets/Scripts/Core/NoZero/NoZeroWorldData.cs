using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.NoZero
{
    public enum NoZeroZoneId
    {
        Zone04a_PracaOnzeMinutos = 0,
        Zone04b_AvenidaDosReflexos = 1,
        Zone04c_BastilhaServidores = 2,
        Zone04d_TorreMetronomo = 3
    }

    public enum NoZeroAssetCategory
    {
        Structure = 0,
        Bridge = 1,
        Monolith = 2,
        Tech = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum NoZeroInteractKind
    {
        None = 0,
        Checkpoint = 1,
        RheaCompanion = 2,
        SolenneDilemma = 3,
        FrequencyTowerLow = 4,
        FrequencyTowerMid = 5,
        FrequencyTowerHigh = 6,
        MetronomePhaseGate = 7,
        HarmonicHealStation = 8,
        TreasureChest = 9,
        SuperChest = 10,
        PastCrystalAltar = 11,
        MothershipExtractionPad = 12
    }

    public sealed class NoZeroAssetSlotSpec
    {
        public string SlotId;
        public NoZeroAssetCategory Category;
        public string DropInResourcePath;      // Caminho plug-and-play em Resources/Models/NoZero/...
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
        public NoZeroInteractKind InteractKind = NoZeroInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.2f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != NoZeroInteractKind.None;
    }

    public sealed class NoZeroEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public NoZeroZoneId Zone;
        public int Level;
        public bool IsMiniBoss;
        public bool IsFinalBoss;
        public bool IsHordeReinforcement; // Surge extra se escolher Provação da Sinfonia Quebrada ou Terceira Via
        public float PosX;
        public float PosZ;
        public float PatrolRadius;
        public string DropInModelPath;
        public string FallbackModelPath;
        public float VisualHeightMeters;
    }

    /// <summary>
    /// Planta analítica 100% C# puro (zero UnityEngine) da <b>4ª Fase — Nó-Zero: Megaestrutura dos Loops (400m × 400m)</b>,
    /// fiel à arte oficial <c>loading_no_zero.jpg</c>:
    /// - <b>04a Praça dos 11 Minutos</b> (Sul, Z = -185..-80, Y = 0.0m: Spawn, Pad de Extração Nave-Mãe, Relógio-Obelisco 11:00, Rhea Voss, CP 1, Baú 1);
    /// - <b>04b Avenida dos Reflexos</b> (Oeste, X = -175..-40, Y = +1.6m: Espelhos prismáticos, Violinista Solenne, Torres Grave &amp; Média, Estação Harmônica, CP 2, Baú 2);
    /// - <b>04c Bastilha dos Servidores</b> (Leste, X = +40..+175, Y = +2.4m: Servidores quânticos em loop, Torre Aguda, Baú 3, Mini-Boss Paladino Abissal Alado Lv. 42);
    /// - <b>04d Torre do Metrônomo</b> (Norte, Z = +70..+190, Y = +4.2m: Barreira de Fase [F], CP 3, Super Baú 4, Arena do Pêndulo Temporal,
    ///   Boss Final Sentinela do Ontem Lv. 44 e Altar do Fragmento 4/7 — Cristal do Passado).
    /// Progressão crescente de nível Sul → Norte: Lv. 30 → 44.
    /// </summary>
    public static class NoZeroWorldData
    {
        public const float HalfExtentMeters = 200f; // -200m .. +200m (400m × 400m)
        public const float DefaultSpawnX = 0f;
        public const float DefaultSpawnZ = -158f;
        public const float ArenaCenterX = 0f;
        public const float ArenaCenterZ = 150f;
        public const float ArenaRadius = 42f;

        public static string GetZoneDisplayName(NoZeroZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case NoZeroZoneId.Zone04a_PracaOnzeMinutos:
                    return english ? "04a · 11-Minute Plaza" : "04a · Praça dos 11 Minutos";
                case NoZeroZoneId.Zone04b_AvenidaDosReflexos:
                    return english ? "04b · Avenue of Reflections" : "04b · Avenida dos Reflexos";
                case NoZeroZoneId.Zone04c_BastilhaServidores:
                    return english ? "04c · Quantum Server Bastion" : "04c · Bastilha dos Servidores";
                case NoZeroZoneId.Zone04d_TorreMetronomo:
                    return english ? "04d · Central Metronome Tower" : "04d · Torre do Metrônomo";
                default:
                    return "Nó-Zero";
            }
        }

        public static NoZeroZoneId ClassifyZone(float x, float z)
        {
            if (z <= -62f) return NoZeroZoneId.Zone04a_PracaOnzeMinutos;
            if (z >= 64f) return NoZeroZoneId.Zone04d_TorreMetronomo;
            if (x <= -46f) return NoZeroZoneId.Zone04b_AvenidaDosReflexos;
            if (x >= 46f) return NoZeroZoneId.Zone04c_BastilhaServidores;
            return z < -12f ? NoZeroZoneId.Zone04a_PracaOnzeMinutos : NoZeroZoneId.Zone04d_TorreMetronomo;
        }

        public static bool IsTemporalRiftVoid(float x, float z)
        {
            // Fenda Temporal Sul (entre 04a Praça dos 11 Minutos e Anel Nexus Central)
            if (z >= -81f && z <= -51f) return true;
            // Fenda Temporal Norte (entre Anel Nexus Central e 04d Torre do Metrônomo)
            if (z >= 47f && z <= 71f && x >= -135f && x <= 135f) return true;
            // Abismo circular de loop ao redor da Arena do Pêndulo Temporal
            float dx = x - ArenaCenterX;
            float dz = z - ArenaCenterZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (z > 100f && d > ArenaRadius + 1.5f && d < ArenaRadius + 26f) return true;
            return false;
        }

        public static bool IsOpticFiberTrench(float x, float z)
        {
            // Canais de fibra óptica luminosa flanqueando 04b (Oeste) e 04c (Leste)
            if (x >= -176f && x <= -54f)
            {
                if (z >= -78f && z <= -58f) return true;
                if (z >= 58f && z <= 78f) return true;
            }
            if (x >= 54f && x <= 176f)
            {
                if (z >= -78f && z <= -58f) return true;
                if (z >= 62f && z <= 82f) return true;
            }
            return false;
        }

        /// <summary>
        /// Amostra a altura caminhável oficial <c>Y</c> em qualquer coordenada (X, Z).
        /// Todas as 4 zonas se conectam sem lacunas por passarelas de fibra óptica e viadutos de obsidiana.
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -8f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            // 1. 04a — Praça dos 11 Minutos (Sul: X [-48..48], Z [-185..-80], Y = 0.0m)
            if (x >= -48f && x <= 48f && z >= -185f && z <= -80f)
                TryPlate(0f);

            // 2. Três Passarelas de Fibra Óptica cruzando a Fenda Temporal Sul (Z [-84..-48], rampa 0.0m -> 1.0m)
            if (z >= -84f && z <= -48f)
            {
                bool onBridge = (x >= -16f && x <= 16f)
                             || (x >= -42f && x <= -28f)
                             || (x >= 28f && x <= 42f);
                if (onBridge)
                {
                    float t = Clamp01((z - (-82f)) / 32f);
                    TryPlate(Lerp(0f, 1.0f, t));
                }
            }

            // 3. Anel Nexus Central dos Loops (X [-52..52], Z [-52..48], Y = 1.0m)
            if (x >= -52f && x <= 52f && z >= -52f && z <= 48f)
                TryPlate(1.0f);

            // 4. 04b — Passarela de Fibra Óptica Oeste (X [-102..-46], Z [-22..22], rampa 1.0m -> 1.6m)
            if (x >= -102f && x <= -46f && z >= -22f && z <= 22f)
            {
                float t = Clamp01(((-48f) - x) / 50f);
                TryPlate(Lerp(1.0f, 1.6f, t));
            }

            // 5. 04b — Avenida dos Reflexos (Deck principal X [-175..-96], Z [-58..58], Y = 1.6m)
            if (x >= -175f && x <= -96f && z >= -58f && z <= 58f)
                TryPlate(1.6f);

            // 6. 04b — Rotunda Circular dos Espelhos em (-134, 0), R = 44m, Y = 1.6m
            {
                float dx = x - (-134f);
                float dz = z;
                if (dx * dx + dz * dz <= 44f * 44f)
                    TryPlate(1.6f);
            }

            // 7. 04c — Passarela Quântica Leste (X [46..102], Z [-24..24], rampa 1.0m -> 2.4m)
            if (x >= 46f && x <= 102f && z >= -24f && z <= 24f)
            {
                float t = Clamp01((x - 48f) / 50f);
                TryPlate(Lerp(1.0f, 2.4f, t));
            }

            // 8. 04c — Retorno de Fibra Nordeste (X [46..102], Z [32..46], rampa 1.0m -> 2.4m)
            if (x >= 46f && x <= 102f && z >= 32f && z <= 46f)
            {
                float t = Clamp01((x - 48f) / 50f);
                TryPlate(Lerp(1.0f, 2.4f, t));
            }

            // 9. 04c — Bastilha dos Servidores Quânticos (X [94..175], Z [-58..62], Y = 2.4m)
            if (x >= 94f && x <= 175f && z >= -58f && z <= 62f)
                TryPlate(2.4f);

            // 10. 04d — Viaduto do Cronômetro Norte (X [-18..18], Z [44..82], rampa 1.0m -> 3.2m)
            if (x >= -18f && x <= 18f && z >= 44f && z <= 82f)
            {
                float t = Clamp01((z - 46f) / 32f);
                TryPlate(Lerp(1.0f, 3.2f, t));
            }

            // 11. 04d — Antecâmara da Barreira de Fase (X [-50..50], Z [70..108], Y = 3.2m)
            if (x >= -50f && x <= 50f && z >= 70f && z <= 108f)
                TryPlate(3.2f);

            // 12. 04d — Rampa Ascendente do Pêndulo Temporal (X [-20..20], Z [104..120], rampa 3.2m -> 4.2m)
            if (x >= -20f && x <= 20f && z >= 104f && z <= 120f)
            {
                float t = Clamp01((z - 106f) / 12f);
                TryPlate(Lerp(3.2f, 4.2f, t));
            }

            // 13. 04d — Arena Circular do Pêndulo Temporal (Center (0, 150), R = 42m, Z = 108..192, Y = 4.2m)
            {
                float dx = x - ArenaCenterX;
                float dz = z - ArenaCenterZ;
                if (dx * dx + dz * dz <= ArenaRadius * ArenaRadius)
                    TryPlate(4.2f);
            }

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        /// <summary>Altura visual da malha sub-estrutural de obsidiana sob a megaestrutura.</summary>
        public static float SampleTerrainVisualY(float x, float z)
        {
            if (IsTemporalRiftVoid(x, z)) return -9.5f;
            if (IsOpticFiberTrench(x, z)) return -4.2f;

            // Borda aberta em declive suave até o abismo crepuscular do Horizonte Sem Fim (sem paredão!)
            float edgeX = Math.Max(0f, Math.Abs(x) - 170f);
            float edgeZ = Math.Max(0f, Math.Abs(z) - 180f);
            float openDrop = Math.Min(4.5f, (edgeX + edgeZ) * 0.08f);
            float facets = (float)(Math.Sin(x * 0.06) * Math.Cos(z * 0.06) * 0.95 + Math.Cos((x - z) * 0.03) * 0.75);
            return -5.4f - openDrop + facets;
        }

        /// <summary>
        /// Catálogo completo de slots 3D plug-and-play da 4ª Fase (Nó-Zero):
        /// cada slot tenta primeiro <c>Models/NoZero/...</c> e cai automaticamente em modelos 3D reais
        /// verificados no repositório (AureaNexo, VaelMora, Hangar/Props, Props, Characters, Crystals, World)
        /// respeitando 100% <c>InteractableVisualGuard</c> (todo interagível [F] &lt; 24m).
        /// </summary>
        public static List<NoZeroAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<NoZeroAssetSlotSpec>(96);

            void AddSlot(
                string id, NoZeroAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                NoZeroInteractKind interact = NoZeroInteractKind.None,
                string refId = "", float radius = 4.5f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new NoZeroAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{NoZeroIds.DropInModelsRoot}/{dropIn}",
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
            // 1. INTERAGÍVEIS [F] OFICIAIS (16 slots · 100% visual 3D real · todos < 24m!)
            // =========================================================================
            // 3 Checkpoints Monólitos Cósmicos
            AddSlot("CP_01_Plaza11Min", NoZeroAssetCategory.Interactive,
                "Props/checkpoint_nozero_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -18f, -150f, 30f, 2.6f, 3.0f, 2.6f, solid: true,
                NoZeroInteractKind.Checkpoint, NoZeroIds.Checkpoint01Plaza, 4.4f,
                "Ativar Checkpoint · 04a Praça dos 11 Minutos", "Activate Checkpoint · 04a 11-Minute Plaza");

            AddSlot("CP_02_MirrorAvenue", NoZeroAssetCategory.Interactive,
                "Props/checkpoint_nozero_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -116f, -14f, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                NoZeroInteractKind.Checkpoint, NoZeroIds.Checkpoint02Avenue, 4.4f,
                "Ativar Checkpoint · 04b Avenida dos Reflexos", "Activate Checkpoint · 04b Avenue of Reflections");

            AddSlot("CP_03_MetronomeTower", NoZeroAssetCategory.Interactive,
                "Props/checkpoint_nozero_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -20f, 90f, 20f, 2.6f, 3.0f, 2.6f, solid: true,
                NoZeroInteractKind.Checkpoint, NoZeroIds.Checkpoint03Metronome, 4.4f,
                "Ativar Checkpoint · 04d Torre do Metrônomo", "Activate Checkpoint · 04d Metronome Tower");

            // Pad de Extração para a Nave-Mãe (04a Praça dos 11 Minutos)
            AddSlot("Beacon_MothershipExtract", NoZeroAssetCategory.Interactive,
                "Tech/beacon_nozero_extraction_pad", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                0f, -174f, 0f, 3.4f, 4.6f, 3.4f, solid: true,
                NoZeroInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar à Nave-Mãe Planetária", "Return to Planetary Mothership");

            // Herói Lendário: Rhea Voss — Quebradora de Sistemas (modelo 3D real Legendary_06_RheaVoss!)
            AddSlot("NPC_RheaVoss", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_rhea_voss", "Models/Characters/Legendaries/Legendary_06_RheaVoss",
                14f, -142f, -145f, 1.0f, 1.85f, 1.0f, solid: false,
                NoZeroInteractKind.RheaCompanion, NoZeroIds.RheaHeroKey, 4.6f,
                "Conversar com Rhea Voss (Quebradora de Sistemas)", "Talk to Rhea Voss (System Breaker)");

            // NPC Âncora: Violinista Solenne (04b Avenida dos Reflexos — Dilema Moral 3 Vias)
            AddSlot("NPC_ViolinistSolenne", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_solenne_violinist", "Models/Characters/Classes/Class_17_TecelaNeon",
                -140f, 6f, 115f, 1.0f, 1.78f, 1.0f, solid: false,
                NoZeroInteractKind.SolenneDilemma, NoZeroIds.SolenneNpcId, 5.0f,
                "Falar com Violinista Solenne · Dilema do Metrônomo", "Speak with Violinist Solenne · Metronome Dilemma");

            // Estação Harmônica de Cura (04b Avenida dos Reflexos — 100% HP/MP para o esquadrão)
            AddSlot("Station_HarmonicHeal", NoZeroAssetCategory.Interactive,
                "Tech/station_nozero_harmonic_heal", "Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk",
                -158f, -4f, 90f, 3.4f, 2.4f, 2.4f, solid: true,
                NoZeroInteractKind.HarmonicHealStation, "harmonic_heal_avenue", 4.5f,
                "Estação Harmônica de Cura (Restaurar 100% HP/MP)", "Harmonic Healing Station (Restore 100% HP/MP)");

            // 3 Torres de Frequência do Enigma "A Sinfonia dos Três Tempos"
            AddSlot("Puzzle_FreqTower_Low", NoZeroAssetCategory.Interactive,
                "Tech/tower_nozero_freq_low", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                -126f, -42f, 35f, 3.0f, 5.2f, 3.0f, solid: true,
                NoZeroInteractKind.FrequencyTowerLow, "freq_low", 4.8f,
                "Sintonizar Torre de Frequência Grave (1/3)", "Tune Low Frequency Tower (1/3)");

            AddSlot("Puzzle_FreqTower_Mid", NoZeroAssetCategory.Interactive,
                "Tech/tower_nozero_freq_mid", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                -126f, 44f, 145f, 3.0f, 5.2f, 3.0f, solid: true,
                NoZeroInteractKind.FrequencyTowerMid, "freq_mid", 4.8f,
                "Sintonizar Torre de Frequência Média (2/3)", "Tune Mid Frequency Tower (2/3)");

            AddSlot("Puzzle_FreqTower_High", NoZeroAssetCategory.Interactive,
                "Tech/tower_nozero_freq_high", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                152f, 42f, -135f, 3.0f, 5.2f, 3.0f, solid: true,
                NoZeroInteractKind.FrequencyTowerHigh, "freq_high", 4.8f,
                "Sintonizar Torre de Frequência Aguda (3/3)", "Tune High Frequency Tower (3/3)");

            // Barreira de Fase do Metrônomo (bloqueia 04d até Sinfonia 3/3 ou Dilema de Solenne)
            AddSlot("Gate_MetronomePhaseBarrier", NoZeroAssetCategory.Interactive,
                "Architecture/gate_nozero_metronome_phase", "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                0f, 76f, 0f, 14.0f, 10.5f, 4.0f, solid: true,
                NoZeroInteractKind.MetronomePhaseGate, "gate_metronome_phase", 7.5f,
                "Romper Barreira de Fase do Metrônomo", "Breach Metronome Phase Barrier");

            // Altar do Fragmento 4/7 — Cristal do Passado (Modelo 3D real cristal_destino_04.fbx!)
            AddSlot("Altar_PastCrystal04", NoZeroAssetCategory.Interactive,
                "Props/altar_nozero_crystal_04", "Models/Crystals/cristal_destino_04",
                0f, 178f, 0f, 2.4f, 4.2f, 2.4f, solid: false,
                NoZeroInteractKind.PastCrystalAltar, NoZeroIds.DestinyCrystalItemId, 5.2f,
                "Recolher Fragmento 4/7 — Cristal do Passado", "Claim Fragment 4/7 — Crystal of the Past");

            // 4 Baús de Tesouro (3 Baús Quânticos + 1 Super Baú do Cofre do Metrônomo)
            AddSlot("Chest_01_Plaza", NoZeroAssetCategory.Interactive,
                "Props/chest_nozero_quantum_cache", "Models/Props/treasure_chest_anu",
                -36f, -110f, 45f, 2.0f, 1.5f, 1.6f, solid: true,
                NoZeroInteractKind.TreasureChest, NoZeroIds.Chest01Plaza, 3.8f,
                "Abrir Baú Quântico · Praça dos 11 Minutos", "Open Quantum Cache · 11-Minute Plaza");

            AddSlot("Chest_02_Avenue", NoZeroAssetCategory.Interactive,
                "Props/chest_nozero_quantum_cache", "Models/Props/treasure_chest_anu",
                -160f, 34f, 130f, 2.0f, 1.5f, 1.6f, solid: true,
                NoZeroInteractKind.TreasureChest, NoZeroIds.Chest02Avenue, 3.8f,
                "Abrir Baú Prismático · Avenida dos Reflexos", "Open Prismatic Chest · Avenue of Reflections");

            AddSlot("Chest_03_Servers", NoZeroAssetCategory.Interactive,
                "Props/chest_nozero_quantum_cache", "Models/Props/treasure_chest_anu",
                160f, -44f, -45f, 2.0f, 1.5f, 1.6f, solid: true,
                NoZeroInteractKind.TreasureChest, NoZeroIds.Chest03Servers, 3.8f,
                "Abrir Baú de Dados · Bastilha dos Servidores", "Open Data Vault Chest · Server Bastion");

            AddSlot("SuperChest_04_Metronome", NoZeroAssetCategory.Interactive,
                "Props/super_chest_nozero_metronome_vault", "Models/Props/super_treasure_chest_anu",
                28f, 92f, -135f, 2.4f, 1.9f, 2.0f, solid: true,
                NoZeroInteractKind.SuperChest, NoZeroIds.SuperChest04Metronome, 4.2f,
                "Abrir Super Baú · Cofre do Metrônomo", "Open Metronome Vault Super Chest");

            // =========================================================================
            // 2. ARQUITETURA MONUMENTAL DA MEGAESTRUTURA (Relógio 11:00, Torres, Cúpulas)
            // =========================================================================
            // Relógio-Obelisco Congelado em 11:00 (marco central da 04a Praça dos 11 Minutos!)
            AddSlot("Monument_ClockObelisk_1100", NoZeroAssetCategory.Monolith,
                "Architecture/monument_nozero_clock_11_00", "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument",
                0f, -124f, 0f, 8.5f, 13.5f, 8.5f, solid: true);

            // Cidadela Colossal do Metrônomo ao Norte (silhueta da megaestrutura)
            AddSlot("Citadel_MetronomeSpire_North", NoZeroAssetCategory.Structure,
                "Architecture/spire_nozero_metronome_citadel",
                "Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                0f, 214f, 180f, 56f, 98f, 56f, solid: false, yOverride: 0f);

            // Rotunda de Vitral Obsidiana-Violeta na Avenida dos Reflexos (04b)
            AddSlot("Rotunda_MirrorHall_West", NoZeroAssetCategory.Structure,
                "Architecture/rotunda_nozero_mirror_hall",
                "Models/AureaNexo/Macro/building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome",
                -182f, 0f, 90f, 38f, 34f, 38f, solid: false, yOverride: 1.6f);

            // Catedral de Servidores na Bastilha Quântica (04c)
            AddSlot("Hall_ServerBastion_East", NoZeroAssetCategory.Structure,
                "Architecture/bastion_nozero_server_cathedral",
                "Models/AureaNexo/Macro/building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof",
                184f, 4f, -90f, 40f, 34f, 36f, solid: false, yOverride: 2.4f);

            // 4 Agulhas de Obsidiana & Vidro Espelhado nos quadrantes da megaestrutura
            AddSlot("Spire_Obsidian_SW", NoZeroAssetCategory.Structure,
                "Architecture/tower_nozero_obsidian_needle", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                -74f, -86f, 25f, 26f, 62f, 26f, solid: false, yOverride: -8f);
            AddSlot("Spire_Obsidian_SE", NoZeroAssetCategory.Structure,
                "Architecture/tower_nozero_obsidian_needle", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                76f, -82f, -25f, 26f, 66f, 26f, solid: false, yOverride: -8f);
            AddSlot("Spire_Obsidian_NW", NoZeroAssetCategory.Structure,
                "Architecture/tower_nozero_obsidian_needle", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                -78f, 70f, 15f, 28f, 74f, 28f, solid: false, yOverride: -8f);
            AddSlot("Spire_Obsidian_NE", NoZeroAssetCategory.Structure,
                "Architecture/tower_nozero_obsidian_needle", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                80f, 72f, -20f, 28f, 72f, 28f, solid: false, yOverride: -8f);

            // 6 Obeliscos Flutuantes de Cristal Ciano-Obsidiana (assinatura de loading_no_zero.jpg!)
            float[,] obeliskCoords =
            {
                { -44f, -142f, 15f }, { 44f, -142f, -15f },
                { -96f, -48f, 40f }, { -96f, 48f, 140f },
                { 98f, -48f, -40f }, { 98f, 52f, -140f }
            };
            for (int i = 0; i < obeliskCoords.GetLength(0); i++)
            {
                AddSlot($"Obelisk_ChronoPylon_{i + 1:00}", NoZeroAssetCategory.Monolith,
                    "Architecture/obelisk_nozero_chrono_pylon",
                    "Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire",
                    obeliskCoords[i, 0], obeliskCoords[i, 1], obeliskCoords[i, 2], 7.5f, 22f, 7.5f, solid: true);
            }

            // =========================================================================
            // 3. AVENIDA DOS REFLEXOS (04b: Pilares de Espelho, Arcos, Cidadãos em Loop)
            // =========================================================================
            float[,] mirrorPillarCoords =
            {
                { -68f, -18f, 0f }, { -68f, 18f, 180f },
                { -90f, -18f, 0f }, { -90f, 18f, 180f },
                { -154f, -38f, 45f }, { -154f, 38f, 135f }
            };
            for (int i = 0; i < mirrorPillarCoords.GetLength(0); i++)
            {
                AddSlot($"MirrorPillar_Avenue_{i + 1:00}", NoZeroAssetCategory.Structure,
                    "Architecture/mirror_nozero_prism_pillar", "Models/VaelMora/arena_pilar_cristal",
                    mirrorPillarCoords[i, 0], mirrorPillarCoords[i, 1], mirrorPillarCoords[i, 2], 3.8f, 11.5f, 3.8f, solid: true);
            }

            AddSlot("Arch_ReflectionPortal_Entry", NoZeroAssetCategory.Bridge,
                "Architecture/arch_nozero_reflection_portal", "Models/VaelMora/portao_de_luz_arco",
                -56f, 0f, 90f, 14f, 11f, 3.8f);
            AddSlot("Arch_MirrorFrame_West", NoZeroAssetCategory.Structure,
                "Architecture/arch_nozero_mirror_frame", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                -134f, -54f, 0f, 10f, 9.5f, 3.2f, solid: true);
            AddSlot("Arch_MirrorFrame_North", NoZeroAssetCategory.Structure,
                "Architecture/arch_nozero_mirror_frame", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                -134f, 54f, 180f, 10f, 9.5f, 3.2f, solid: true);

            // Esculturas de Vidro & Fonte Congelada no Loop (04b)
            AddSlot("GlassSculpture_Avenue_01", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_glass_sculpture_a", "Models/VaelMora/arvore_vidro_a",
                -110f, -44f, 20f, 5.5f, 8.2f, 5.5f, solid: true);
            AddSlot("GlassSculpture_Avenue_02", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_glass_sculpture_b", "Models/VaelMora/arvore_vidro_b",
                -110f, 44f, -35f, 5.5f, 8.2f, 5.5f, solid: true);
            AddSlot("Fountain_FrozenChronos", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_chrono_fountain", "Models/AureaNexo/Props/prop_district_crystal_fountain",
                -134f, -18f, 0f, 7.2f, 4.8f, 7.2f, solid: true);

            // Cidadãos congelados na nostalgia de 11 minutos (NPCs decorativos de atmosfera)
            AddSlot("NPC_LoopCitizen_01", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_loop_citizen_a", "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar",
                -146f, 16f, 130f, 0.95f, 1.75f, 0.95f);
            AddSlot("NPC_LoopCitizen_02", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_loop_citizen_b", "Models/AureaNexo/NPCs/npc_elven_noble_diplomat",
                -122f, 14f, -125f, 0.95f, 1.75f, 0.95f);
            AddSlot("NPC_LoopCitizen_03", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_loop_citizen_a", "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar",
                -22f, -134f, 60f, 0.95f, 1.75f, 0.95f);

            // =========================================================================
            // 4. BASTILHA DOS SERVIDORES QUÂNTICOS (04c: Racks, Esferas Armilares, Cabos)
            // =========================================================================
            // Esferas Armilares Quânticas (núcleos de sincronização do loop)
            AddSlot("Core_TemporalGyro_Center", NoZeroAssetCategory.Tech,
                "Tech/core_nozero_temporal_gyro", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                122f, 0f, 0f, 6.2f, 7.6f, 6.2f, solid: true);
            AddSlot("Core_TemporalGyro_South", NoZeroAssetCategory.Tech,
                "Tech/core_nozero_temporal_gyro", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                140f, -44f, 45f, 5.4f, 6.6f, 5.4f, solid: true);
            AddSlot("Core_TemporalGyro_CentralNexus", NoZeroAssetCategory.Tech,
                "Tech/core_nozero_temporal_gyro", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                0f, 0f, 0f, 7.0f, 8.8f, 7.0f, solid: true);

            // Racks & Terminais de Servidores Quânticos em 04c
            float[,] serverRackCoords =
            {
                { 106f, -38f, 90f }, { 106f, -16f, 90f }, { 106f, 16f, 90f },
                { 164f, -24f, -90f }, { 164f, 8f, -90f }, { 164f, 34f, -90f }
            };
            for (int i = 0; i < serverRackCoords.GetLength(0); i++)
            {
                AddSlot($"ServerRack_Quantum_{i + 1:00}", NoZeroAssetCategory.Tech,
                    "Tech/server_nozero_quantum_rack", "Models/Hangar/Props/hangar_forge_console",
                    serverRackCoords[i, 0], serverRackCoords[i, 1], serverRackCoords[i, 2], 3.4f, 4.2f, 2.8f, solid: true);
            }

            // Contêineres de Memória Cristalina & Scanners de Relé Cronológico
            float[,] memCellCoords =
            {
                { 126f, -48f, 0f }, { 150f, -18f, 90f }, { 126f, 46f, 180f }, { 74f, 38f, 90f }
            };
            for (int i = 0; i < memCellCoords.GetLength(0); i++)
            {
                AddSlot($"MemoryCell_Quantum_{i + 1:00}", NoZeroAssetCategory.Tech,
                    "Tech/rack_nozero_memory_cell", "Models/AureaNexo/Tech/tech_crystal_energy_cargo_container",
                    memCellCoords[i, 0], memCellCoords[i, 1], memCellCoords[i, 2], 4.2f, 3.0f, 3.2f, solid: true);
            }

            AddSlot("Scanner_ChronosRelay_East", NoZeroAssetCategory.Tech,
                "Tech/scanner_nozero_chronos_relay", "Models/VaelMora/scanner_outpost",
                162f, 52f, -135f, 4.8f, 5.8f, 4.8f, solid: true);
            AddSlot("RobotArm_FiberLoom_01", NoZeroAssetCategory.Tech,
                "Tech/arm_nozero_fiber_loom", "Models/Hangar/Props/hangar_robot_arms",
                118f, -34f, 30f, 4.5f, 6.0f, 4.5f, solid: true);
            AddSlot("RobotArm_FiberLoom_02", NoZeroAssetCategory.Tech,
                "Tech/arm_nozero_fiber_loom", "Models/Hangar/Props/hangar_robot_arms",
                156f, 22f, -120f, 4.5f, 6.0f, 4.5f, solid: true);

            // =========================================================================
            // 5. PONTES DE FIBRA ÓPTICA, ARENA DO PÊNDULO TEMPORAL (04d) & PROPS CYBER-CÓSMICOS
            // =========================================================================
            // Arcos das Pontes Sul (04a -> Nexus) e Viaduto Norte (Nexus -> 04d)
            AddSlot("BridgeArch_SouthRift_S", NoZeroAssetCategory.Bridge,
                "Architecture/arch_nozero_bridge_span", "Models/AureaNexo/Architecture/arch_bridge_vault_gate",
                0f, -76f, 0f, 18f, 11.5f, 4.2f);
            AddSlot("BridgeArch_SouthRift_N", NoZeroAssetCategory.Bridge,
                "Architecture/arch_nozero_bridge_span", "Models/AureaNexo/Architecture/arch_bridge_vault_gate",
                0f, -56f, 0f, 18f, 11.5f, 4.2f);
            AddSlot("BridgeArch_NorthViaduct_S", NoZeroAssetCategory.Bridge,
                "Architecture/arch_nozero_bridge_span", "Models/AureaNexo/Architecture/arch_bridge_vault_gate",
                0f, 52f, 0f, 20f, 12.5f, 4.4f);
            AddSlot("BridgeArch_NorthViaduct_N", NoZeroAssetCategory.Bridge,
                "Architecture/arch_nozero_bridge_span", "Models/AureaNexo/Architecture/arch_bridge_vault_gate",
                0f, 68f, 0f, 20f, 12.5f, 4.4f);

            // Nichos & Pedestais Prismáticos em torno da Arena do Pêndulo Temporal (04d)
            float[,] arenaNicheAngles = { { -35f, 136f, 65f }, { 35f, 136f, -65f }, { -35f, 166f, 115f }, { 35f, 166f, -115f } };
            for (int i = 0; i < arenaNicheAngles.GetLength(0); i++)
            {
                AddSlot($"ArenaNiche_Pendulum_{i + 1:00}", NoZeroAssetCategory.Structure,
                    "Architecture/arch_nozero_pendulum_niche", "Models/VaelMora/arena_nicho_arco",
                    arenaNicheAngles[i, 0], arenaNicheAngles[i, 1], arenaNicheAngles[i, 2], 7.5f, 10.5f, 5.0f, solid: true);
            }

            AddSlot("Pedestal_Pendulum_West", NoZeroAssetCategory.Prop,
                "Architecture/pedestal_nozero_prism_ring", "Models/VaelMora/pedestal_prisma_secundario",
                -22f, 174f, 35f, 3.2f, 4.5f, 3.2f, solid: true);
            AddSlot("Pedestal_Pendulum_East", NoZeroAssetCategory.Prop,
                "Architecture/pedestal_nozero_prism_ring", "Models/VaelMora/pedestal_prisma_secundario",
                22f, 174f, -35f, 3.2f, 4.5f, 3.2f, solid: true);

            // Estátuas de Sentinelas Aladas flanqueando a Entrada do Metrônomo
            AddSlot("Statue_SentinelGuard_W", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_sentinel_statue", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                -24f, 80f, 15f, 4.2f, 7.6f, 4.2f, solid: true);
            AddSlot("Statue_SentinelGuard_E", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_sentinel_statue", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                24f, 80f, -15f, 4.2f, 7.6f, 4.2f, solid: true);

            // Lanternas Neon-Cristalinas ao longo das praças e passarelas
            float[,] lanternCoords =
            {
                { -16f, -162f, 0f }, { 16f, -162f, 0f },
                { -28f, -92f, 0f }, { 28f, -92f, 0f },
                { -32f, -34f, 0f }, { 32f, -34f, 0f },
                { -32f, 34f, 0f }, { 32f, 34f, 0f }
            };
            for (int i = 0; i < lanternCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_NeonLantern_{i + 1:00}", NoZeroAssetCategory.Prop,
                    "Props/prop_nozero_neon_lantern", "Models/AureaNexo/Props/prop_crystal_lantern_cage",
                    lanternCoords[i, 0], lanternCoords[i, 1], lanternCoords[i, 2], 1.8f, 4.6f, 1.8f, solid: true);
            }

            // Aglomerados de Cristal & Nódulos Quânticos nas fendas temporais e bordas
            float[,] shardClusterCoords =
            {
                { -58f, -124f, 20f }, { 58f, -120f, -35f },
                { -82f, -64f, 12f }, { 82f, -64f, -22f },
                { -68f, 148f, 40f }, { 68f, 148f, -45f }
            };
            for (int i = 0; i < shardClusterCoords.GetLength(0); i++)
            {
                AddSlot($"Shard_FloatingMonolith_{i + 1:00}", NoZeroAssetCategory.Monolith,
                    "Props/prop_nozero_floating_shard_obelisk", "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                    shardClusterCoords[i, 0], shardClusterCoords[i, 1], shardClusterCoords[i, 2], 9.0f, 24.0f, 9.0f, solid: false, yOverride: -4.5f);
            }

            float[,] nodeCoords =
            {
                { -36f, -166f, 15f }, { 36f, -166f, -25f },
                { -150f, -24f, 60f }, { 142f, -28f, -45f }
            };
            for (int i = 0; i < nodeCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_QuantumCrystalNode_{i + 1:00}", NoZeroAssetCategory.Prop,
                    "Props/prop_nozero_quantum_node", "Models/VaelMora/cristal_ciano_nodulo",
                    nodeCoords[i, 0], nodeCoords[i, 1], nodeCoords[i, 2], 3.0f, 3.2f, 3.0f, solid: true);
            }

            // Ônibus Espacial de Trânsito congelado no minuto 11:00 (04a Praça)
            AddSlot("Vehicle_FrozenTransitShuttle", NoZeroAssetCategory.Prop,
                "Props/vehicle_nozero_frozen_shuttle", "Models/AureaNexo/Vehicles/vehicle_imperial_transit_shuttle",
                34f, -158f, -125f, 6.2f, 3.8f, 9.5f, solid: true);

            return list;
        }

        /// <summary>
        /// Spawns oficiais de monstros, Mini-Boss e Chefe Final de Nó-Zero com progressão real de nível:
        /// 04a Praça dos 11 Minutos (Lv. 30–33) → 04b Avenida dos Reflexos (Lv. 34–37) →
        /// 04c Bastilha dos Servidores (Lv. 37–40 + Mini-Boss Lv. 42) → 04d Torre do Metrônomo (Lv. 40–42 + Boss Final Lv. 44).
        /// </summary>
        public static List<NoZeroEnemySpawnSpec> GetEnemySpawns()
        {
            return new List<NoZeroEnemySpawnSpec>
            {
                // --- 04a PRAÇA DOS 11 MINUTOS (Sul · Lv. 30–33) ---
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_01", SpeciesId = NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = "Caranguejo-Cristal da Praça", DisplayNameEn = "Plaza Crystal Crab",
                    Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, Level = 30,
                    PosX = -20f, PosZ = -118f, PatrolRadius = 7f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.65f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_02", SpeciesId = NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = "Caranguejo-Cristal Prismático", DisplayNameEn = "Prismatic Crystal Crab",
                    Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, Level = 31,
                    PosX = 20f, PosZ = -114f, PatrolRadius = 7f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.70f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_03", SpeciesId = NoZeroIds.LoopWraithSpeciesId,
                    DisplayNamePt = "Espectro de Loop Quântico", DisplayNameEn = "Quantum Loop Wraith",
                    Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, Level = 32,
                    PosX = 0f, PosZ = -96f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith",
                    FallbackModelPath = "Models/Monsters/monster_rift_reaper", VisualHeightMeters = 2.05f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_04", SpeciesId = NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = "Caranguejo-Cristal do Nexus", DisplayNameEn = "Nexus Crystal Crab",
                    Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, Level = 32,
                    PosX = -18f, PosZ = -32f, PatrolRadius = 8f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.75f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_05", SpeciesId = NoZeroIds.LoopWraithSpeciesId,
                    DisplayNamePt = "Espectro de Loop do Relógio", DisplayNameEn = "Clockwork Loop Wraith",
                    Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, Level = 33,
                    PosX = 18f, PosZ = -28f, PatrolRadius = 8f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith",
                    FallbackModelPath = "Models/Monsters/monster_rift_reaper", VisualHeightMeters = 2.10f
                },

                // --- 04b AVENIDA DOS REFLEXOS (Oeste · Lv. 34–37) ---
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_06", SpeciesId = NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = "Caranguejo-Cristal Espelhado", DisplayNameEn = "Mirrored Crystal Crab",
                    Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, Level = 34,
                    PosX = -72f, PosZ = -6f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.75f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_07", SpeciesId = NoZeroIds.LoopWraithSpeciesId,
                    DisplayNamePt = "Espectro dos Espelhos", DisplayNameEn = "Mirror Avenue Wraith",
                    Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, Level = 35,
                    PosX = -108f, PosZ = -28f, PatrolRadius = 7f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith",
                    FallbackModelPath = "Models/Monsters/monster_rift_reaper", VisualHeightMeters = 2.10f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_08", SpeciesId = NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = "Caranguejo-Cristal Harmônico", DisplayNameEn = "Harmonic Crystal Crab",
                    Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, Level = 36,
                    PosX = -112f, PosZ = 26f, PatrolRadius = 7f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.80f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_09", SpeciesId = NoZeroIds.LoopWraithSpeciesId,
                    DisplayNamePt = "Espectro Dissonante", DisplayNameEn = "Dissonant Loop Wraith",
                    Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, Level = 37,
                    PosX = -146f, PosZ = -34f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith",
                    FallbackModelPath = "Models/Monsters/monster_rift_reaper", VisualHeightMeters = 2.15f
                },

                // --- 04c BASTILHA DOS SERVIDORES (Leste · Lv. 37–40 + Mini-Boss Lv. 42) ---
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_10", SpeciesId = NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = "Caranguejo-Cristal de Fibra", DisplayNameEn = "Optic-Fiber Crystal Crab",
                    Zone = NoZeroZoneId.Zone04c_BastilhaServidores, Level = 37,
                    PosX = 74f, PosZ = 4f, PatrolRadius = 7f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.80f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_11", SpeciesId = NoZeroIds.LoopWraithSpeciesId,
                    DisplayNamePt = "Espectro dos Servidores", DisplayNameEn = "Server Bastion Wraith",
                    Zone = NoZeroZoneId.Zone04c_BastilhaServidores, Level = 38,
                    PosX = 114f, PosZ = -26f, PatrolRadius = 7f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith",
                    FallbackModelPath = "Models/Monsters/monster_rift_reaper", VisualHeightMeters = 2.15f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_12", SpeciesId = NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = "Caranguejo-Cristal Blindado", DisplayNameEn = "Armored Crystal Crab",
                    Zone = NoZeroZoneId.Zone04c_BastilhaServidores, Level = 39,
                    PosX = 116f, PosZ = 26f, PatrolRadius = 7f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.85f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_13", SpeciesId = NoZeroIds.LoopWraithSpeciesId,
                    DisplayNamePt = "Espectro Quântico Elite", DisplayNameEn = "Elite Quantum Wraith",
                    Zone = NoZeroZoneId.Zone04c_BastilhaServidores, Level = 40,
                    PosX = 148f, PosZ = 30f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith",
                    FallbackModelPath = "Models/Monsters/monster_rift_reaper", VisualHeightMeters = 2.20f
                },
                // Mini-Boss da Bastilha dos Servidores: Paladino Abissal Alado (Lv. 42 — modelo real!)
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_miniboss_abyssal_paladin", SpeciesId = NoZeroIds.AbyssalPaladinSpeciesId,
                    DisplayNamePt = "Paladino Abissal Alado", DisplayNameEn = "Winged Abyssal Paladin",
                    Zone = NoZeroZoneId.Zone04c_BastilhaServidores, Level = 42,
                    IsMiniBoss = true,
                    PosX = 138f, PosZ = 0f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Bosses/miniboss_nozero_abyssal_paladin",
                    FallbackModelPath = "Models/Monsters/monster_abyssal_paladin", VisualHeightMeters = 3.25f
                },

                // --- 04d TORRE DO METRÔNOMO (Norte · Lv. 40–42 + Boss Final Lv. 44) ---
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_14", SpeciesId = NoZeroIds.LoopWraithSpeciesId,
                    DisplayNamePt = "Guarda Espectral do Viaduto", DisplayNameEn = "Viaduct Loop Wraith",
                    Zone = NoZeroZoneId.Zone04d_TorreMetronomo, Level = 40,
                    PosX = -18f, PosZ = 28f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith",
                    FallbackModelPath = "Models/Monsters/monster_rift_reaper", VisualHeightMeters = 2.20f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_15", SpeciesId = NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = "Caranguejo-Cristal do Metrônomo", DisplayNameEn = "Metronome Crystal Crab",
                    Zone = NoZeroZoneId.Zone04d_TorreMetronomo, Level = 41,
                    PosX = 18f, PosZ = 28f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.90f
                },
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_mob_16", SpeciesId = NoZeroIds.LoopWraithSpeciesId,
                    DisplayNamePt = "Arauto da Barreira de Fase", DisplayNameEn = "Phase Barrier Wraith",
                    Zone = NoZeroZoneId.Zone04d_TorreMetronomo, Level = 42,
                    PosX = 0f, PosZ = 96f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith",
                    FallbackModelPath = "Models/Monsters/monster_rift_reaper", VisualHeightMeters = 2.25f
                },
                // Chefe Final da 4ª Fase: Sentinela do Ontem / Sentinela Prismática de Nó-Zero (Lv. 44)
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_boss_sentinel", SpeciesId = NoZeroIds.PrismArchitectBossId,
                    DisplayNamePt = "Sentinela do Ontem · Prismática de Nó-Zero", DisplayNameEn = "Sentinel of Yesterday · Node-Zero Prism",
                    Zone = NoZeroZoneId.Zone04d_TorreMetronomo, Level = 44,
                    IsFinalBoss = true,
                    PosX = 0f, PosZ = 156f, PatrolRadius = 5f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Bosses/boss_nozero_sentinel_of_yesterday",
                    FallbackModelPath = "Models/Monsters/monster_anu_titan", VisualHeightMeters = 3.85f
                }
            };
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
