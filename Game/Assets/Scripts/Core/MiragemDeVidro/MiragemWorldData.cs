using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.MiragemDeVidro
{
    public enum MiragemZoneId
    {
        Zone05a_PonteDeCorrentes = 0,
        Zone05b_PatioDoTabuleiro = 1,
        Zone05c_CriptaBranca = 2,
        Zone05d_LabirintoPsiquico = 3
    }

    public enum MiragemAssetCategory
    {
        Structure = 0,
        Bridge = 1,
        Monastery = 2,
        Puzzle = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum MiragemInteractKind
    {
        None = 0,
        Checkpoint = 1,
        LucienCompanion = 2,
        ElienDilemma = 3,
        ChessRook = 4,
        ChessBishop = 5,
        ChessKing = 6,
        LabyrinthSeal = 7,
        SilenceFountain = 8,
        TreasureChest = 9,
        SuperChest = 10,
        FutureCrystalAltar = 11,
        MothershipExtractionPad = 12
    }

    public sealed class MiragemAssetSlotSpec
    {
        public string SlotId;
        public MiragemAssetCategory Category;
        public string DropInResourcePath;      // Caminho plug-and-play em Resources/Models/MiragemDeVidro/...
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
        public MiragemInteractKind InteractKind = MiragemInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.4f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != MiragemInteractKind.None;
    }

    public sealed class MiragemEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public MiragemZoneId Zone;
        public int Level;
        public bool IsMiniBoss;
        public bool IsFinalBoss;
        public bool IsHordeReinforcement; // Surge extra se o jogador escolher Provação do Ponto Cego ou Terceira Via
        public float PosX;
        public float PosZ;
        public float PatrolRadius;
        public string DropInModelPath;
        public string FallbackModelPath;
        public float VisualHeightMeters;
    }

    /// <summary>
    /// Planta analítica 100% C# puro (zero UnityEngine) da <b>5ª Fase — Miragem de Vidro (400m × 400m)</b>,
    /// inspirada 1:1 na arte oficial <c>loading_miragem_vidro.jpg</c>:
    /// - <b>05a Ponte de Correntes</b> (Sul: cais suspenso sobre abismo de areia vitrificada, Lucien Vey, Pad de Extração, 3 pontes suspensas);
    /// - <b>05b Pátio do Tabuleiro</b> (Oeste: Grande Tabuleiro de Xadrez de Vidro Preto e Ouro, 3 Peças da Causalidade Invertida, Noviço Cego Elien, Fonte de Silêncio);
    /// - <b>05c Cripta Branca</b> (Leste: mosteiro translúcido de mármore branco, pilares espelhados, Mini-Boss Esfinge de Vidro da Miragem Lv. 65);
    /// - <b>05d Labirinto Psíquico &amp; Arena do Oráculo Silencioso</b> (Norte: Viaduto de Prisma, Selo do Ponto Cego,
    ///   Chefe Final Parasita Psíquico da Noite Eterna Lv. 68 e Altar do Fragmento 5/7 — Cristal do Futuro).
    /// Progressão crescente de níveis dos monstros do Sul (Lv. 54) até o Oráculo ao Norte (Lv. 68).
    /// </summary>
    public static class MiragemWorldData
    {
        public const float HalfExtentMeters = 200f; // -200m .. +200m (400m × 400m)
        public const float DefaultSpawnX = 0f;
        public const float DefaultSpawnZ = -162f;
        public const float ArenaCenterX = 0f;
        public const float ArenaCenterZ = 150f;
        public const float ArenaRadius = 40f;

        public static string GetZoneDisplayName(MiragemZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case MiragemZoneId.Zone05a_PonteDeCorrentes:
                    return english ? "05a · Chain Bridge Pier" : "05a · Ponte de Correntes";
                case MiragemZoneId.Zone05b_PatioDoTabuleiro:
                    return english ? "05b · Chessboard Courtyard" : "05b · Pátio do Tabuleiro";
                case MiragemZoneId.Zone05c_CriptaBranca:
                    return english ? "05c · White Marble Crypt" : "05c · Cripta Branca";
                case MiragemZoneId.Zone05d_LabirintoPsiquico:
                    return english ? "05d · Psychic Labyrinth & Oracle" : "05d · Labirinto Psíquico";
                default:
                    return "Miragem de Vidro";
            }
        }

        public static MiragemZoneId ClassifyZone(float x, float z)
        {
            if (z < -62f) return MiragemZoneId.Zone05a_PonteDeCorrentes;
            if (z > 64f) return MiragemZoneId.Zone05d_LabirintoPsiquico;
            if (x < -44f) return MiragemZoneId.Zone05b_PatioDoTabuleiro;
            if (x > 44f) return MiragemZoneId.Zone05c_CriptaBranca;
            return z < 0f ? MiragemZoneId.Zone05a_PonteDeCorrentes : MiragemZoneId.Zone05d_LabirintoPsiquico;
        }

        public static bool IsMirrorAbyssChannel(float x, float z)
        {
            // Abismo de areia vitrificada espelhada #1 (sob a Ponte de Correntes entre 05a e Claustro Central)
            if (z >= -88f && z <= -54f) return true;
            // Fosso Espelhado do Oráculo (entre Claustro Central e Labirinto Psíquico 05d)
            if (z >= 47f && z <= 75f && x >= -140f && x <= 140f) return true;
            // Espelho d'água vitrificado circular ao redor da Arena do Oráculo Silencioso
            float dx = x - ArenaCenterX;
            float dz = z - ArenaCenterZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (z > 100f && d > ArenaRadius + 1.5f && d < ArenaRadius + 28f) return true;
            return false;
        }

        public static bool IsPsychicMirageRift(float x, float z)
        {
            // Fendas de névoa psíquica ametista flanqueando o Pátio do Tabuleiro (05b) e a Cripta Branca (05c)
            if (x >= -176f && x <= -54f && ((z >= -70f && z <= -54f) || (z >= 58f && z <= 74f)))
                return true;
            if (x >= 54f && x <= 176f && ((z >= -70f && z <= -54f) || (z >= 60f && z <= 76f)))
                return true;
            return false;
        }

        /// <summary>
        /// Amostra a altura caminhável oficial <c>Y</c> em qualquer coordenada (X, Z).
        /// Todas as 4 zonas se conectam por passarelas e rampas contínuas sem lacunas.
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

            // 1. 05a — Cais da Ponte de Correntes (Sul: X [-48..48], Z [-182..-86], Y = 0.0m)
            if (x >= -48f && x <= 48f && z >= -182f && z <= -86f)
                TryPlate(0f);

            // 2. 05a — Três Pontes Suspensas por Correntes (Z [-90..-52], rampa 0.0m -> 1.8m)
            if (z >= -90f && z <= -52f)
            {
                bool onBridge = (x >= -14f && x <= 14f)
                             || (x >= -40f && x <= -28f)
                             || (x >= 28f && x <= 40f);
                if (onBridge)
                {
                    float t = Clamp01((z - (-88f)) / 34f);
                    TryPlate(Lerp(0f, 1.8f, t));
                }
            }

            // 3. Claustro Central dos Espelhos (Encruzilhada: X [-52..52], Z [-54..48], Y = 1.8m)
            if (x >= -52f && x <= 52f && z >= -54f && z <= 48f)
                TryPlate(1.8f);

            // 4. 05b — Passarela Oeste de Vidro Preto e Ouro (X [-94..-48], Z [-22..26], Y = 1.8m)
            if (x >= -94f && x <= -48f && z >= -22f && z <= 26f)
                TryPlate(1.8f);

            // 5. 05b — Pátio do Tabuleiro de Xadrez (Oeste: X [-174..-86], Z [-54..58], Y = 1.8m)
            if (x >= -174f && x <= -86f && z >= -54f && z <= 58f)
                TryPlate(1.8f);

            // 6. 05c — Colunata Leste da Cripta Branca (X [48..98], Z [-22..26], rampa 1.8m -> 2.5m)
            if (x >= 48f && x <= 98f && z >= -22f && z <= 26f)
            {
                float t = Clamp01((x - 50f) / 44f);
                TryPlate(Lerp(1.8f, 2.5f, t));
            }

            // 7. 05c — Nave Translúcida da Cripta Branca (Leste: X [92..172], Z [-54..60], Y = 2.5m)
            if (x >= 92f && x <= 172f && z >= -54f && z <= 60f)
                TryPlate(2.5f);

            // 8. 05c -> 05d Galeria Espelhada Nordeste (X [36..126], Z [46..60], rampa 2.5m -> 4.0m)
            if (x >= 36f && x <= 126f && z >= 46f && z <= 60f)
            {
                float t = Clamp01((122f - x) / 80f);
                TryPlate(Lerp(2.5f, 4.0f, t));
            }

            // 9. 05d — Grande Viaduto de Prisma Cristalino (X [-16..16], Z [44..84], rampa 1.8m -> 4.0m)
            if (x >= -16f && x <= 16f && z >= 44f && z <= 84f)
            {
                float t = Clamp01((z - 46f) / 34f);
                TryPlate(Lerp(1.8f, 4.0f, t));
            }

            // 10. 05d — Antecâmara do Labirinto Psíquico (X [-50..50], Z [74..110], Y = 4.0m)
            if (x >= -50f && x <= 50f && z >= 74f && z <= 110f)
                TryPlate(4.0f);

            // 11. 05d — Passarela da Arena do Oráculo (X [-18..18], Z [106..122], Y = 4.0m)
            if (x >= -18f && x <= 18f && z >= 106f && z <= 122f)
                TryPlate(4.0f);

            // 12. 05d — Arena Circular do Oráculo Silencioso (Centro (0, 150), R = 40m, Y = 4.0m)
            {
                float dx = x - ArenaCenterX;
                float dz = z - ArenaCenterZ;
                if (dx * dx + dz * dz <= ArenaRadius * ArenaRadius)
                    TryPlate(4.0f);
            }

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        /// <summary>Altura visual das dunas vitrificadas e espelhos de areia fora das plataformas.</summary>
        public static float SampleTerrainVisualY(float x, float z)
        {
            if (IsMirrorAbyssChannel(x, z)) return -5.8f;
            if (IsPsychicMirageRift(x, z)) return -3.8f;

            // Dunas abertas descendo suavemente até o mar de espelhos sem fim (sem paredões!)
            float edgeX = Math.Max(0f, Math.Abs(x) - 168f);
            float edgeZ = Math.Max(0f, Math.Abs(z) - 178f);
            float openDrop = Math.Min(3.8f, (edgeX + edgeZ) * 0.07f);
            float sandWaves = (float)(Math.Sin(x * 0.045) * Math.Cos(z * 0.045) * 1.15 + Math.Sin((x - z) * 0.022) * 0.80);
            return -4.2f - openDrop + sandWaves;
        }

        /// <summary>
        /// Catálogo completo de 89 slots 3D plug-and-play da 5ª Fase (Miragem de Vidro):
        /// cada slot tenta primeiro <c>Models/MiragemDeVidro/...</c> e cai automaticamente em modelos 3D reais
        /// já existentes no repositório (AureaNexo, VaelMora, KharDûn, Crystals, Characters, Prefabs)
        /// respeitando 100% <c>InteractableVisualGuard</c> (todos interagíveis com modelo 3D real &lt; 24m).
        /// </summary>
        public static List<MiragemAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<MiragemAssetSlotSpec>(96);

            void AddSlot(
                string id, MiragemAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                MiragemInteractKind interact = MiragemInteractKind.None,
                string refId = "", float radius = 4.5f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new MiragemAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{MiragemIds.DropInModelsRoot}/{dropIn}",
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
            // 1. INTERAGÍVEIS [F] OFICIAIS (16 slots · 100% modelo 3D real < 24m!)
            // =========================================================================
            // 3 Checkpoints Monólitos Cósmicos
            AddSlot("CP_01_Chains", MiragemAssetCategory.Interactive,
                "Props/checkpoint_miragem_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -16f, -150f, 25f, 2.6f, 3.0f, 2.6f, solid: true,
                MiragemInteractKind.Checkpoint, MiragemIds.Checkpoint01Chains, 4.4f,
                "Ativar Checkpoint · 05a Ponte de Correntes", "Activate Checkpoint · 05a Chain Bridge Pier");

            AddSlot("CP_02_Chessboard", MiragemAssetCategory.Interactive,
                "Props/checkpoint_miragem_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -104f, -12f, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                MiragemInteractKind.Checkpoint, MiragemIds.Checkpoint02Chessboard, 4.4f,
                "Ativar Checkpoint · 05b Pátio do Tabuleiro", "Activate Checkpoint · 05b Chessboard Courtyard");

            AddSlot("CP_03_Crypt", MiragemAssetCategory.Interactive,
                "Props/checkpoint_miragem_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -20f, 90f, 15f, 2.6f, 3.0f, 2.6f, solid: true,
                MiragemInteractKind.Checkpoint, MiragemIds.Checkpoint03Crypt, 4.4f,
                "Ativar Checkpoint · 05d Antecâmara do Labirinto", "Activate Checkpoint · 05d Labyrinth Antechamber");

            // Pad de Extração para a Nave-Mãe (Cais da Ponte de Correntes)
            AddSlot("Beacon_MothershipExtract", MiragemAssetCategory.Interactive,
                "Props/beacon_miragem_orbital_extraction", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                0f, -174f, 0f, 3.4f, 4.6f, 3.4f, solid: true,
                MiragemInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar à Nave-Mãe Planetária", "Return to Planetary Mothership");

            // Herói Lendário: Lucien Vey (05a Ponte de Correntes — modelo 3D real!)
            AddSlot("NPC_LucienVey", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_lucien_vey", "Models/Characters/Legendaries/Legendary_04_LucienVey",
                12f, -142f, -145f, 1.0f, 1.88f, 1.0f, solid: false,
                MiragemInteractKind.LucienCompanion, MiragemIds.LucienHeroKey, 4.6f,
                "Conversar com Lucien Vey (Inquisidor Psiônico)", "Talk to Lucien Vey (Psionic Inquisitor)");

            // NPC Âncora: Noviço Cego Elien (05b Pátio do Tabuleiro — Dilema Moral 3 Vias)
            AddSlot("NPC_NoviceElien", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_novico_elien", "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar",
                -126f, 16f, 130f, 1.0f, 1.76f, 1.0f, solid: false,
                MiragemInteractKind.ElienDilemma, MiragemIds.ElienNpcId, 5.0f,
                "Falar com Noviço Cego Elien · Dilema do Oráculo", "Speak with Blind Novice Elien · Oracle Dilemma");

            // Fonte de Silêncio (cura 100% HP/MP gratuita para toda a equipe)
            AddSlot("Fountain_SilenceHeal", MiragemAssetCategory.Interactive,
                "Props/prop_miragem_silence_fountain", "Models/AureaNexo/Props/prop_district_crystal_fountain",
                -158f, -18f, 90f, 4.8f, 3.6f, 4.8f, solid: true,
                MiragemInteractKind.SilenceFountain, "fountain_silence", 4.8f,
                "Fonte de Silêncio (Restaurar 100% HP/MP)", "Fountain of Silence (Restore 100% HP/MP)");

            // 3 Peças/Casas Proféticas do Enigma "O Xadrez da Causalidade Invertida" (05b)
            AddSlot("Puzzle_Chess_Rook", MiragemAssetCategory.Puzzle,
                "Puzzle/puzzle_miragem_chess_rook", "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                -108f, -34f, 45f, 2.6f, 3.8f, 2.6f, solid: true,
                MiragemInteractKind.ChessRook, "chess_rook", 4.6f,
                "Inverter Torre do Destino (Ruído de Rhea)", "Invert Rook of Destiny (Rhea's Static Noise)");

            AddSlot("Puzzle_Chess_Bishop", MiragemAssetCategory.Puzzle,
                "Puzzle/puzzle_miragem_chess_bishop", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                -152f, 4f, 90f, 2.6f, 3.9f, 2.6f, solid: true,
                MiragemInteractKind.ChessBishop, "chess_bishop", 4.6f,
                "Inverter Bispo do Espelho (Recuo de Dante)", "Invert Mirror Bishop (Dante's Recoil Shot)");

            AddSlot("Puzzle_Chess_King", MiragemAssetCategory.Puzzle,
                "Puzzle/puzzle_miragem_chess_king", "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument",
                -140f, 42f, 135f, 3.2f, 4.4f, 3.2f, solid: true,
                MiragemInteractKind.ChessKing, "chess_king", 4.6f,
                "Inverter Rei Invertido (Ponto Cego do Anel)", "Invert Inverted King (Ring Blind-Spot Pulse)");

            // Selo do Ponto Cego (bloqueia entrada em 05d até Enigma ou Dilema — < 24m!)
            AddSlot("Gate_BlindSpotSeal", MiragemAssetCategory.Interactive,
                "Architecture/arch_miragem_blindspot_seal", "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                0f, 76f, 0f, 14.0f, 11.0f, 4.2f, solid: true,
                MiragemInteractKind.LabyrinthSeal, "seal_blind_spot", 7.5f,
                "Romper Selo do Ponto Cego (Labirinto Psíquico)", "Unseal Blind-Spot Gate (Psychic Labyrinth)");

            // Altar do Fragmento 5/7 — Cristal do Futuro (Modelo 3D real cristal_destino_05.fbx!)
            AddSlot("Altar_FutureCrystal05", MiragemAssetCategory.Interactive,
                "Puzzle/altar_miragem_future_crystal", "Models/Crystals/cristal_destino_05",
                0f, 178f, 0f, 2.4f, 4.2f, 2.4f, solid: false,
                MiragemInteractKind.FutureCrystalAltar, MiragemIds.DestinyCrystalItemId, 5.2f,
                "Recolher Fragmento 5/7 — Cristal do Futuro", "Claim Fragment 5/7 — Future Crystal");

            // 4 Baús de Tesouro (3 Normais + 1 Super Baú no Labirinto — todos < 4m com modelos reais!)
            AddSlot("Chest_01_Chains", MiragemAssetCategory.Interactive,
                "Props/chest_miragem_reliquary", "Models/KharDun/treasure_chest_anu",
                -36f, -112f, 45f, 2.0f, 1.5f, 1.6f, solid: true,
                MiragemInteractKind.TreasureChest, MiragemIds.Chest01Chains, 3.8f,
                "Abrir Baú da Ponte de Correntes", "Open Chain Bridge Chest");

            AddSlot("Chest_02_Chessboard", MiragemAssetCategory.Interactive,
                "Props/chest_miragem_reliquary", "Models/KharDun/treasure_chest_anu",
                -160f, 32f, 130f, 2.0f, 1.5f, 1.6f, solid: true,
                MiragemInteractKind.TreasureChest, MiragemIds.Chest02Chessboard, 3.8f,
                "Abrir Baú do Pátio do Tabuleiro", "Open Chessboard Courtyard Chest");

            AddSlot("Chest_03_Crypt", MiragemAssetCategory.Interactive,
                "Props/chest_miragem_reliquary", "Models/KharDun/treasure_chest_anu",
                158f, -38f, -45f, 2.0f, 1.5f, 1.6f, solid: true,
                MiragemInteractKind.TreasureChest, MiragemIds.Chest03Crypt, 3.8f,
                "Abrir Relicário da Cripta Branca", "Open White Crypt Reliquary");

            AddSlot("SuperChest_04_Labyrinth", MiragemAssetCategory.Interactive,
                "Props/super_chest_miragem_oracle_vault", "Models/KharDun/super_treasure_chest_anu",
                28f, 92f, -135f, 2.4f, 1.9f, 2.0f, solid: true,
                MiragemInteractKind.SuperChest, MiragemIds.SuperChest04Labyrinth, 4.2f,
                "Abrir Super Baú do Cofre do Oráculo", "Open Silent Oracle Vault Super Chest");

            // =========================================================================
            // 2. ARQUITETURA MONUMENTAL DO MOSTEIRO DE VIDRO (1:1 com loading_miragem_vidro.jpg!)
            // =========================================================================
            AddSlot("Cathedral_OracleSanctum_North", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_oracle_cathedral",
                "Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                0f, 212f, 180f, 54f, 94f, 54f, solid: false, yOverride: 1.5f);

            AddSlot("Rotunda_GlassMonastery_West", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_glass_rotunda",
                "Models/AureaNexo/Buildings/building_astral_lyceum_rotunda_dome",
                -194f, 4f, 90f, 38f, 34f, 38f, solid: false, yOverride: -1.5f);

            AddSlot("Rotunda_WhiteCrypt_East", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_crypt_dome",
                "Models/AureaNexo/Macro/building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome",
                194f, 6f, -90f, 40f, 38f, 40f, solid: false, yOverride: -1.0f);

            AddSlot("Hall_WhiteCryptNave_East", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_white_crypt_hall",
                "Models/AureaNexo/Buildings/building_chamber_of_contracts_hall",
                168f, 76f, -150f, 28f, 24f, 24f, solid: false, yOverride: -1.5f);

            // 4 Torres Espelhadas de Mármore e Ouro flanqueando os abismos vitrificados
            AddSlot("Spire_MirrorTower_SW", MiragemAssetCategory.Structure,
                "Architecture/arch_miragem_mirror_spire", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                -74f, -84f, 25f, 28f, 56f, 28f, solid: false, yOverride: -4.5f);
            AddSlot("Spire_MirrorTower_SE", MiragemAssetCategory.Structure,
                "Architecture/arch_miragem_mirror_spire", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                76f, -80f, -20f, 28f, 58f, 28f, solid: false, yOverride: -4.5f);
            AddSlot("Spire_MirrorTower_NW", MiragemAssetCategory.Structure,
                "Architecture/arch_miragem_mirror_spire", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                -74f, 68f, 15f, 32f, 64f, 32f, solid: false, yOverride: -4.0f);
            AddSlot("Spire_MirrorTower_NE", MiragemAssetCategory.Structure,
                "Architecture/arch_miragem_mirror_spire", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                78f, 82f, -35f, 32f, 62f, 32f, solid: false, yOverride: -4.0f);

            // =========================================================================
            // 3. ARCOS GÓTICOS DE VIDRO, VITRAIS E PORTAIS DE PASSAGEM (8 slots)
            // =========================================================================
            AddSlot("BridgeArch_Chains_S", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_chain_portal", "Models/AureaNexo/Architecture/door_gothic_arched_portal",
                0f, -84f, 0f, 16f, 12f, 4f);
            AddSlot("BridgeArch_Chains_N", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_chain_portal", "Models/AureaNexo/Architecture/door_gothic_arched_portal",
                0f, -58f, 0f, 16f, 12f, 4f);
            AddSlot("Arch_WestChessEntry", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_prism_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                -56f, 2f, 90f, 16f, 11.5f, 4f);
            AddSlot("Arch_EastCryptEntry", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_prism_arch", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                56f, 2f, 90f, 16f, 11.5f, 4f);
            AddSlot("BridgeArch_Prism_S", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_labyrinth_arch", "Models/VaelMora/portao_de_luz_arco",
                0f, 50f, 0f, 18f, 12.5f, 4f);
            AddSlot("BridgeArch_Prism_N", MiragemAssetCategory.Bridge,
                "Architecture/arch_miragem_labyrinth_arch", "Models/VaelMora/portao_de_luz_arco",
                0f, 66f, 0f, 18f, 12.5f, 4f);
            AddSlot("Arena_GlassNiche_W", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_oracle_niche", "Models/VaelMora/arena_nicho_arco",
                -35f, 150f, 90f, 10f, 11f, 5f, solid: true);
            AddSlot("Arena_GlassNiche_E", MiragemAssetCategory.Monastery,
                "Architecture/arch_miragem_oracle_niche", "Models/VaelMora/arena_nicho_arco",
                35f, 150f, -90f, 10f, 11f, 5f, solid: true);

            // =========================================================================
            // 4. COLUNATA DE MÁRMORE BRANCO & OBELISCOS ESPELHADOS (16 slots)
            // =========================================================================
            float[,] pillarCoords =
            {
                { -26f, -156f, 0f }, { 26f, -156f, 0f },
                { -38f, -38f, 0f }, { 38f, -38f, 0f },
                { -38f, 34f, 0f }, { 38f, 34f, 0f },
                { 106f, -38f, 0f }, { 106f, 44f, 0f },
                { 162f, -18f, 0f }, { 162f, 34f, 0f }
            };
            for (int i = 0; i < pillarCoords.GetLength(0); i++)
            {
                AddSlot($"Pillar_Marble_{i + 1:00}", MiragemAssetCategory.Monastery,
                    "Architecture/arch_miragem_marble_pillar", "Models/AureaNexo/Architecture/arch_pillar_corinthian",
                    pillarCoords[i, 0], pillarCoords[i, 1], pillarCoords[i, 2], 3.4f, 11.5f, 3.4f, solid: true);
            }

            float[,] obeliskCoords =
            {
                { -92f, -44f, 30f }, { -164f, -44f, -30f },
                { -92f, 48f, 150f }, { 126f, -44f, 0f },
                { -26f, 126f, 40f }, { 26f, 126f, -40f }
            };
            for (int i = 0; i < obeliskCoords.GetLength(0); i++)
            {
                AddSlot($"Obelisk_Mirror_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_mirror_obelisk",
                    "Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire",
                    obeliskCoords[i, 0], obeliskCoords[i, 1], obeliskCoords[i, 2], 4.2f, 12.5f, 4.2f, solid: true);
            }

            // =========================================================================
            // 5. ESFERAS ARMILARES, PÚLPITOS DO ORÁCULO, ESTÁTUAS & NOVIÇOS (15 slots)
            // =========================================================================
            float[,] armillaryCoords =
            {
                { -24f, -104f, 20f }, { 24f, -104f, -20f },
                { 0f, 0f, 0f }, { 132f, 48f, 180f }
            };
            for (int i = 0; i < armillaryCoords.GetLength(0); i++)
            {
                AddSlot($"Tech_Armillary_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_celestial_armillary", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                    armillaryCoords[i, 0], armillaryCoords[i, 1], armillaryCoords[i, 2], 4.2f, 5.2f, 4.2f, solid: true);
            }

            float[,] deskCoords =
            {
                { -32f, -18f, 45f }, { 32f, 16f, -135f },
                { 120f, -12f, 90f }, { -34f, 84f, 35f }
            };
            for (int i = 0; i < deskCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_OracleDesk_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_oracle_lectern", "Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk",
                    deskCoords[i, 0], deskCoords[i, 1], deskCoords[i, 2], 3.0f, 2.2f, 2.4f, solid: true);
            }

            float[,] statueCoords =
            {
                { -96f, 26f, 110f }, { 104f, -8f, -90f },
                { 104f, 16f, -90f }, { -34f, 100f, 30f }
            };
            for (int i = 0; i < statueCoords.GetLength(0); i++)
            {
                AddSlot($"Statue_SilentMonk_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_oracle_statue", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                    statueCoords[i, 0], statueCoords[i, 1], statueCoords[i, 2], 3.2f, 6.2f, 3.2f, solid: true);
            }

            // 3 Noviços silenciosos do mosteiro (ambientação narrativa da Cripta e do Claustro)
            AddSlot("NPC_MonasteryNovice_01", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_monk_novice", "Models/AureaNexo/NPCs/npc_elven_noble_diplomat",
                -22f, -128f, 40f, 0.95f, 1.74f, 0.95f);
            AddSlot("NPC_MonasteryNovice_02", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_monk_novice", "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar",
                -114f, 28f, 145f, 0.95f, 1.74f, 0.95f);
            AddSlot("NPC_MonasteryNovice_03", MiragemAssetCategory.Npc,
                "NPCs/npc_miragem_monk_novice", "Models/AureaNexo/NPCs/npc_elven_noble_diplomat",
                -28f, 84f, -30f, 0.95f, 1.74f, 0.95f);

            // =========================================================================
            // 6. LUMINÁRIAS DE OURO, ÁRVORES DE VIDRO, BANCOS & CRISTAIS DAS DUNAS (26 slots)
            // =========================================================================
            float[,] lampCoords =
            {
                { -14f, -166f, 0f }, { 14f, -166f, 0f },
                { -18f, -46f, 0f }, { 18f, -46f, 0f },
                { -82f, -16f, 90f }, { -82f, 20f, 90f },
                { 82f, -16f, -90f }, { 82f, 20f, -90f }
            };
            for (int i = 0; i < lampCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_GoldLamp_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_prism_lamp", "Models/AureaNexo/Props/prop_imperial_gold_street_lamp",
                    lampCoords[i, 0], lampCoords[i, 1], lampCoords[i, 2], 1.6f, 5.4f, 1.6f, solid: true);
            }

            float[,] glassTreeCoords =
            {
                { -42f, -142f, 15f }, { 42f, -142f, -25f },
                { -166f, 6f, 45f }, { -114f, -44f, 120f },
                { 162f, -28f, -60f }, { 38f, 102f, -110f }
            };
            for (int i = 0; i < glassTreeCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_GlassTree_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_glass_tree",
                    i % 2 == 0 ? "Models/VaelMora/arvore_vidro_a" : "Models/VaelMora/arvore_vidro_b",
                    glassTreeCoords[i, 0], glassTreeCoords[i, 1], glassTreeCoords[i, 2], 5.0f, 8.5f, 5.0f, solid: true);
            }

            float[,] benchCoords =
            {
                { -30f, -138f, 90f }, { 30f, -138f, -90f },
                { -26f, 20f, 0f }, { 26f, -20f, 180f },
                { 126f, 34f, 180f }, { 34f, 82f, -90f }
            };
            for (int i = 0; i < benchCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_MarbleBench_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_marble_bench", "Models/AureaNexo/Props/prop_imperial_crystal_bench",
                    benchCoords[i, 0], benchCoords[i, 1], benchCoords[i, 2], 3.2f, 1.6f, 1.6f, solid: true);
            }

            // Cristais pontiagudos emergindo do mar espelhado (fiel às lascas refletidas em loading_miragem_vidro.jpg!)
            float[,] duneShardCoords =
            {
                { -68f, -144f, 18f }, { 68f, -138f, -24f },
                { -188f, -52f, 70f }, { 188f, -48f, -75f },
                { -66f, 162f, 35f }, { 66f, 162f, -42f }
            };
            for (int i = 0; i < duneShardCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_GlassDuneShard_{i + 1:00}", MiragemAssetCategory.Prop,
                    "Props/prop_miragem_vitrified_shard", "Models/VaelMora/arena_pilar_cristal",
                    duneShardCoords[i, 0], duneShardCoords[i, 1], duneShardCoords[i, 2], 14f, 24f, 14f, solid: false, yOverride: -5.2f);
            }

            return list;
        }

        /// <summary>
        /// Spawns oficiais de monstros, Mini-Boss e Chefe Final de Miragem de Vidro com progressão real de nível:
        /// 05a Ponte de Correntes (Lv. 54–57) → 05b Pátio do Tabuleiro (Lv. 58–61) → 05c Cripta Branca (Lv. 61–65) → 05d Labirinto Psíquico (Lv. 65–68).
        /// </summary>
        public static List<MiragemEnemySpawnSpec> GetEnemySpawns()
        {
            return new List<MiragemEnemySpawnSpec>
            {
                // --- 05a PONTE DE CORRENTES (Sul · Lv. 54–57) ---
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_01", SpeciesId = MiragemIds.VoidBeetleSpeciesId,
                    DisplayNamePt = "Besouro do Vazio", DisplayNameEn = "Void Beetle",
                    Zone = MiragemZoneId.Zone05a_PonteDeCorrentes, Level = 46,
                    PosX = -18f, PosZ = -120f, PatrolRadius = 7f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_void_beetle",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.75f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_02", SpeciesId = MiragemIds.VoidBeetleSpeciesId,
                    DisplayNamePt = "Besouro do Vazio Vitrificado", DisplayNameEn = "Vitrified Void Beetle",
                    Zone = MiragemZoneId.Zone05a_PonteDeCorrentes, Level = 47,
                    PosX = 18f, PosZ = -114f, PatrolRadius = 7f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_void_beetle",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.75f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_03", SpeciesId = MiragemIds.PhotonScorpionSpeciesId,
                    DisplayNamePt = "Escorpião-Fóton das Dunas", DisplayNameEn = "Dune Photon Scorpion",
                    Zone = MiragemZoneId.Zone05a_PonteDeCorrentes, Level = 48,
                    PosX = 0f, PosZ = -96f, PatrolRadius = 6f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_photon_scorpion",
                    FallbackModelPath = "Models/Monsters/monster_photon_scorpion", VisualHeightMeters = 1.85f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_04", SpeciesId = MiragemIds.VoidBeetleSpeciesId,
                    DisplayNamePt = "Besouro do Vazio do Claustro", DisplayNameEn = "Cloister Void Beetle",
                    Zone = MiragemZoneId.Zone05a_PonteDeCorrentes, Level = 49,
                    PosX = -18f, PosZ = -34f, PatrolRadius = 8f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_void_beetle",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.80f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_05", SpeciesId = MiragemIds.PhotonScorpionSpeciesId,
                    DisplayNamePt = "Escorpião-Fóton Espelhado", DisplayNameEn = "Mirrored Photon Scorpion",
                    Zone = MiragemZoneId.Zone05a_PonteDeCorrentes, Level = 50,
                    PosX = 20f, PosZ = -28f, PatrolRadius = 8f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_photon_scorpion",
                    FallbackModelPath = "Models/Monsters/monster_photon_scorpion", VisualHeightMeters = 1.85f
                },

                // --- 05b PÁTIO DO TABULEIRO (Oeste · Lv. 53–57) ---
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_06", SpeciesId = MiragemIds.VoidBeetleSpeciesId,
                    DisplayNamePt = "Escaravelho da Casa Negra", DisplayNameEn = "Black-Square Beetle",
                    Zone = MiragemZoneId.Zone05b_PatioDoTabuleiro, Level = 53,
                    PosX = -72f, PosZ = -6f, PatrolRadius = 6f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_void_beetle",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.85f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_07", SpeciesId = MiragemIds.PhotonScorpionSpeciesId,
                    DisplayNamePt = "Escorpião-Fóton do Tabuleiro", DisplayNameEn = "Chessboard Photon Scorpion",
                    Zone = MiragemZoneId.Zone05b_PatioDoTabuleiro, Level = 54,
                    PosX = -100f, PosZ = 12f, PatrolRadius = 7f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_photon_scorpion",
                    FallbackModelPath = "Models/Monsters/monster_photon_scorpion", VisualHeightMeters = 1.90f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_08", SpeciesId = MiragemIds.PhotonScorpionSpeciesId,
                    DisplayNamePt = "Escorpião-Fóton Caçador", DisplayNameEn = "Hunter Photon Scorpion",
                    Zone = MiragemZoneId.Zone05b_PatioDoTabuleiro, Level = 56,
                    PosX = -134f, PosZ = -20f, PatrolRadius = 7f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_photon_scorpion",
                    FallbackModelPath = "Models/Monsters/monster_photon_scorpion", VisualHeightMeters = 1.95f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_09", SpeciesId = MiragemIds.VoidBeetleSpeciesId,
                    DisplayNamePt = "Guardião Carapaça-de-Vidro", DisplayNameEn = "Glass-Shell Beetle",
                    Zone = MiragemZoneId.Zone05b_PatioDoTabuleiro, Level = 57,
                    PosX = -130f, PosZ = 34f, PatrolRadius = 6f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_void_beetle",
                    FallbackModelPath = "Models/Monsters/monster_void_beetle", VisualHeightMeters = 1.90f
                },

                // --- 05c CRIPTA BRANCA (Leste · Lv. 61–64 + Mini-Boss Esfinge Lv. 65) ---
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_10", SpeciesId = MiragemIds.PhotonScorpionSpeciesId,
                    DisplayNamePt = "Escorpião-Fóton da Colunata", DisplayNameEn = "Colonnade Photon Scorpion",
                    Zone = MiragemZoneId.Zone05c_CriptaBranca, Level = 61,
                    PosX = 74f, PosZ = 4f, PatrolRadius = 7f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_photon_scorpion",
                    FallbackModelPath = "Models/Monsters/monster_photon_scorpion", VisualHeightMeters = 1.95f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_11", SpeciesId = MiragemIds.AbyssalEyeSpeciesId,
                    DisplayNamePt = "Olho Abissal Flutuante", DisplayNameEn = "Floating Abyssal Eye",
                    Zone = MiragemZoneId.Zone05c_CriptaBranca, Level = 62,
                    PosX = 112f, PosZ = -24f, PatrolRadius = 7f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_abyssal_eye",
                    FallbackModelPath = "Models/Monsters/monster_abyssal_eye", VisualHeightMeters = 2.10f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_12", SpeciesId = MiragemIds.AbyssalEyeSpeciesId,
                    DisplayNamePt = "Olho Abissal da Cripta", DisplayNameEn = "White Crypt Abyssal Eye",
                    Zone = MiragemZoneId.Zone05c_CriptaBranca, Level = 63,
                    PosX = 116f, PosZ = 26f, PatrolRadius = 7f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_abyssal_eye",
                    FallbackModelPath = "Models/Monsters/monster_abyssal_eye", VisualHeightMeters = 2.15f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_13", SpeciesId = MiragemIds.PhotonScorpionSpeciesId,
                    DisplayNamePt = "Escorpião-Fóton Prismatico", DisplayNameEn = "Prismatic Photon Scorpion",
                    Zone = MiragemZoneId.Zone05c_CriptaBranca, Level = 64,
                    PosX = 142f, PosZ = 42f, PatrolRadius = 6f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_photon_scorpion",
                    FallbackModelPath = "Models/Monsters/monster_photon_scorpion", VisualHeightMeters = 2.05f
                },
                // Mini-Boss da Cripta Branca: Esfinge de Vidro da Miragem (Lv. 65)
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_miniboss_oracle_sphinx", SpeciesId = MiragemIds.OracleSphinxMiniBossId,
                    DisplayNamePt = "Esfinge de Vidro da Miragem", DisplayNameEn = "Mirage Glass Sphinx",
                    Zone = MiragemZoneId.Zone05c_CriptaBranca, Level = 65,
                    IsMiniBoss = true,
                    PosX = 146f, PosZ = 8f, PatrolRadius = 5f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Bosses/boss_miragem_oracle_sphinx",
                    FallbackModelPath = "Models/Monsters/monster_eclipse_hollow_knight", VisualHeightMeters = 3.45f
                },

                // --- 05d LABIRINTO PSÍQUICO (Norte · Lv. 65–68 · Chefe Final!) ---
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_14", SpeciesId = MiragemIds.AbyssalEyeSpeciesId,
                    DisplayNamePt = "Olho Vigia do Labirinto", DisplayNameEn = "Labyrinth Watcher Eye",
                    Zone = MiragemZoneId.Zone05d_LabirintoPsiquico, Level = 65,
                    PosX = -18f, PosZ = 96f, PatrolRadius = 6f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_abyssal_eye",
                    FallbackModelPath = "Models/Monsters/monster_abyssal_eye", VisualHeightMeters = 2.20f
                },
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_mob_15", SpeciesId = MiragemIds.AbyssalEyeSpeciesId,
                    DisplayNamePt = "Olho Profético do Oráculo", DisplayNameEn = "Prophetic Oracle Eye",
                    Zone = MiragemZoneId.Zone05d_LabirintoPsiquico, Level = 66,
                    PosX = 18f, PosZ = 96f, PatrolRadius = 6f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_abyssal_eye",
                    FallbackModelPath = "Models/Monsters/monster_abyssal_eye", VisualHeightMeters = 2.20f
                },
                // Chefe Final da 5ª Fase: Parasita Psíquico da Noite Eterna (Lv. 68 — dropa boss_coroa_oraculo_miragem!)
                new MiragemEnemySpawnSpec
                {
                    SpawnId = "miragem_boss_psychic_parasite", SpeciesId = MiragemIds.PsychicParasiteBossId,
                    DisplayNamePt = "Parasita Psíquico da Noite Eterna", DisplayNameEn = "Psychic Parasite of Eternal Night",
                    Zone = MiragemZoneId.Zone05d_LabirintoPsiquico, Level = 68,
                    IsFinalBoss = true,
                    PosX = 0f, PosZ = 152f, PatrolRadius = 4f,
                    DropInModelPath = $"{MiragemIds.DropInModelsRoot}/Bosses/boss_miragem_psychic_parasite",
                    FallbackModelPath = "Models/Monsters/monster_shadow_inquisitor", VisualHeightMeters = 3.70f
                }
            };
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
