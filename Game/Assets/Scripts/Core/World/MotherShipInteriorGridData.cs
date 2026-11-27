using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.World
{
    public enum MotherShipDeckLevel
    {
        Level1_Cockpit = 1,       // Cockpit & Ponte Central (Mapa Estelar + Navegação)
        Level2_EngineRoom = 2,    // Sala de Máquinas / Motores + Baía do Anão (Loja & Ferreiro)
        Level3_CrewQuarters = 3   // Cozinha, Refeitório & Quartos da Tripulação (Banters & Culinária)
    }

    [Serializable]
    public sealed class MotherShipSocketDefinition
    {
        public string SocketId;
        public MotherShipDeckLevel Deck;
        public string Category; // "NPC", "Prop3D", "Trigger", "Elevator", "Spawn", "Checkpoint"
        public float X;
        public float Y;
        public float Z;
        public float YawDegrees;
        public string ResourcePath; // Caminho em Resources/Models/... (ou vazio se trigger/socket)
        public bool RequiresDwarfRescued;
        public string Notes;
    }

    [Serializable]
    public struct MotherShipObstacleBox
    {
        public string Name;
        public float MinX;
        public float MaxX;
        public float MinZ;
        public float MaxZ;

        public MotherShipObstacleBox(string name, float minX, float maxX, float minZ, float maxZ)
        {
            Name = name;
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
        }

        public bool ContainsXZ(float localX, float localZ, float padding = 0.35f)
        {
            return localX >= (MinX - padding) && localX <= (MaxX + padding)
                && localZ >= (MinZ - padding) && localZ <= (MaxZ + padding);
        }
    }

    [Serializable]
    public sealed class MotherShipDeckNavBounds
    {
        public MotherShipDeckLevel Deck;
        public float OffsetX;
        public float MinLocalX;
        public float MaxLocalX;
        public float MinLocalZ;
        public float MaxLocalZ;
        public float DefaultFloorY;
        public float FixedCameraVerticalFov16x9;
        public List<MotherShipObstacleBox> Obstacles = new List<MotherShipObstacleBox>();

        public bool IsWorldPointWalkable(float worldX, float worldZ, out float floorY, float agentRadius = 0.35f)
        {
            float lx = worldX - OffsetX;
            float lz = worldZ;
            floorY = ResolveFloorY(lx, lz);

            if (lx < MinLocalX + agentRadius || lx > MaxLocalX - agentRadius ||
                lz < MinLocalZ + agentRadius || lz > MaxLocalZ - agentRadius)
            {
                return false;
            }

            if (Obstacles != null)
            {
                for (int i = 0; i < Obstacles.Count; i++)
                {
                    if (Obstacles[i].ContainsXZ(lx, lz, agentRadius))
                        return false;
                }
            }

            return true;
        }

        public float ResolveFloorY(float localX, float localZ)
        {
            if (Deck == MotherShipDeckLevel.Level1_Cockpit)
            {
                // Plataforma elevada da cadeira/console diante da janela panorâmica (+X local)
                if (localX >= 2.25f && localZ >= -4.60f && localZ <= 2.40f)
                    return 0.660f;
                if (localX <= -2.90f && localZ <= -4.40f)
                    return 0.185f;
                return 0.145f;
            }

            if (Deck == MotherShipDeckLevel.Level2_EngineRoom)
            {
                // Degrau sutil do nicho do Ferreiro (lado direito da tela -> -X local)
                if (localX <= -3.75f && localZ >= 4.90f && localZ <= 10.60f)
                    return 0.364f;
                return 0.232f;
            }

            return DefaultFloorY;
        }
    }

    /// <summary>
    /// Dados Oficiais da Planta Baixa da Nave-Mãe de ANU (Base Principal pós-Cap. I · 3 Níveis Reais · Sem produção de recursos).
    /// Coordenadas calibradas 100% com a transformação real FBX (bake_space_transform=True -> Unity_Local = (-X_b, +Z_b, -Y_b) + DeckOffsetX):
    /// - Nível 1 (Cockpit &amp; Ponte Central): 16.53m × 18.50m (Deck1OffsetX = -32m · FOV vertical 16:9 = 36.0°)
    /// - Nível 2 (Sala de Máquinas &amp; Baía do Anão): 10.86m × 32.50m (Deck2OffsetX = 0m · FOV vertical 16:9 = 41.6°)
    ///   com Elevador à esquerda (+X local), Reator Ciano ao centro e Nicho do Anão à direita (-X local: Balcão, Anão e Bigorna+Martelo).
    /// - Nível 3 (Cozinha &amp; Quartos da Tripulação): 11.35m × 25.00m (Deck3OffsetX = +32m · FOV vertical 16:9 = 34.6° · Câmera fixa reta).
    /// </summary>
    public static class MotherShipInteriorGridData
    {
        public const float Deck1OffsetX = -32.0f;
        public const float Deck2OffsetX =   0.0f;
        public const float Deck3OffsetX =  32.0f;

        // Dimensões reais medidas dos 3 FBXs exportados do Blender 3.3.21 LTS
        public const float Deck1WidthM = 16.53f;
        public const float Deck1DepthM = 18.50f;
        public const float Deck1VerticalFov = 35.98f;

        public const float Deck2WidthM = 10.86f;
        public const float Deck2DepthM = 32.50f;
        public const float Deck2VerticalFov = 41.56f;

        public const float Deck3WidthM = 11.35f;
        public const float Deck3DepthM = 25.00f;
        public const float Deck3VerticalFov = 34.64f;

        public static float GetDeckOffsetX(MotherShipDeckLevel deck)
        {
            switch (deck)
            {
                case MotherShipDeckLevel.Level1_Cockpit: return Deck1OffsetX;
                case MotherShipDeckLevel.Level3_CrewQuarters: return Deck3OffsetX;
                default: return Deck2OffsetX;
            }
        }

        public static float GetDefaultVerticalFov(MotherShipDeckLevel deck)
        {
            switch (deck)
            {
                case MotherShipDeckLevel.Level1_Cockpit: return Deck1VerticalFov;
                case MotherShipDeckLevel.Level3_CrewQuarters: return Deck3VerticalFov;
                default: return Deck2VerticalFov;
            }
        }

        public static MotherShipDeckNavBounds GetNavBounds(MotherShipDeckLevel deck)
        {
            switch (deck)
            {
                case MotherShipDeckLevel.Level1_Cockpit:
                    return new MotherShipDeckNavBounds
                    {
                        Deck = deck,
                        OffsetX = Deck1OffsetX,
                        MinLocalX = -6.50f,
                        MaxLocalX = 5.40f,
                        MinLocalZ = -6.80f,
                        MaxLocalZ = 6.80f,
                        DefaultFloorY = 0.145f,
                        FixedCameraVerticalFov16x9 = Deck1VerticalFov,
                        Obstacles = new List<MotherShipObstacleBox>
                        {
                            new MotherShipObstacleBox("Deck1_StarMapHoloTable", -1.05f, 1.85f, -0.45f, 2.30f),
                            new MotherShipObstacleBox("Deck1_HelmConsoleDesk", 3.30f, 5.10f, -2.70f, -0.40f),
                        }
                    };

                case MotherShipDeckLevel.Level3_CrewQuarters:
                    return new MotherShipDeckNavBounds
                    {
                        Deck = deck,
                        OffsetX = Deck3OffsetX,
                        MinLocalX = -4.60f,
                        MaxLocalX = 4.40f,
                        MinLocalZ = -11.40f,
                        MaxLocalZ = 9.40f,
                        DefaultFloorY = 0.250f,
                        FixedCameraVerticalFov16x9 = Deck3VerticalFov,
                        Obstacles = new List<MotherShipObstacleBox>
                        {
                            new MotherShipObstacleBox("Deck3_KitchenCounterIsland", 2.05f, 4.40f, 4.45f, 8.10f),
                        }
                    };

                default:
                    return new MotherShipDeckNavBounds
                    {
                        Deck = MotherShipDeckLevel.Level2_EngineRoom,
                        OffsetX = Deck2OffsetX,
                        MinLocalX = -3.85f,
                        MaxLocalX = 4.25f,
                        MinLocalZ = -4.20f,
                        MaxLocalZ = 14.10f,
                        DefaultFloorY = 0.232f,
                        FixedCameraVerticalFov16x9 = Deck2VerticalFov,
                        Obstacles = new List<MotherShipObstacleBox>
                        {
                            new MotherShipObstacleBox("Deck2_ReactorCoreCylinder", -1.45f, 1.90f, -0.15f, 2.95f),
                            new MotherShipObstacleBox("Deck2_TurbineLeft", 1.95f, 4.25f, 1.35f, 4.45f),
                            new MotherShipObstacleBox("Deck2_TurbineRight", -3.85f, -1.85f, 1.35f, 4.45f),
                        }
                    };
            }
        }

        public static List<MotherShipSocketDefinition> GetAllSockets()
        {
            return new List<MotherShipSocketDefinition>
            {
                // ==================== NÍVEL 1 — COCKPIT & PONTE CENTRAL (16.53m × 18.50m) ====================
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L1_Elevator",
                    Deck = MotherShipDeckLevel.Level1_Cockpit,
                    Category = "Elevator",
                    X = Deck1OffsetX - 3.85f, Y = 0.185f, Z = -5.80f, YawDegrees = 135f,
                    Notes = "Elevador circular da Ponte ligando N1 <-> N2 <-> N3"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L1_HeroSpawn",
                    Deck = MotherShipDeckLevel.Level1_Cockpit,
                    Category = "Spawn",
                    X = Deck1OffsetX + 0.00f, Y = 0.145f, Z = 3.50f, YawDegrees = 180f,
                    Notes = "Spawn do herói no piso circular da Ponte de Comando"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L1_StarMapHolo",
                    Deck = MotherShipDeckLevel.Level1_Cockpit,
                    Category = "Trigger",
                    X = Deck1OffsetX + 0.41f, Y = 0.145f, Z = 0.93f, YawDegrees = 0f,
                    Notes = "Mesa Holográfica do Mapa Estelar (Viajar entre os 11 Planetas)"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L1_PilotHelm",
                    Deck = MotherShipDeckLevel.Level1_Cockpit,
                    Category = "Trigger",
                    X = Deck1OffsetX + 3.80f, Y = 0.660f, Z = -1.60f, YawDegrees = 0f,
                    Notes = "Cadeira e Console de Comando diante da Janela Panorâmica da Nebulosa"
                },

                // ==================== NÍVEL 2 — SALA DE MÁQUINAS & BAÍA DO ANÃO (10.86m × 32.50m) ====================
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L2_Elevator",
                    Deck = MotherShipDeckLevel.Level2_EngineRoom,
                    Category = "Elevator",
                    X = Deck2OffsetX + 4.00f, Y = 0.232f, Z = 8.54f, YawDegrees = 270f,
                    Notes = "Portas do Elevador na parede esquerda da tela (+X local)"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L2_HeroSpawn",
                    Deck = MotherShipDeckLevel.Level2_EngineRoom,
                    Category = "Spawn",
                    X = Deck2OffsetX + 2.20f, Y = 0.232f, Z = 8.60f, YawDegrees = 270f,
                    Notes = "Spawn do Herói saindo do Elevador olhando para o corredor central e oficina do Anão"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L2_ReactorCore",
                    Deck = MotherShipDeckLevel.Level2_EngineRoom,
                    Category = "Trigger",
                    X = Deck2OffsetX + 0.22f, Y = 0.232f, Z = 1.37f, YawDegrees = 0f,
                    Notes = "Núcleo / Reator Quântico Ciano & Âmbar no centro"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L2_ShipCheckpoint",
                    Deck = MotherShipDeckLevel.Level2_EngineRoom,
                    Category = "Checkpoint",
                    X = Deck2OffsetX + 0.00f, Y = 0.232f, Z = 12.50f, YawDegrees = 0f,
                    ResourcePath = "Models/Stage01Props/base_checkpoint_anu",
                    Notes = "Disco Checkpoint Oficial da Nave (Save nos 4 Slots + Cura 100%)"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L2_DwarfCounter3D",
                    Deck = MotherShipDeckLevel.Level2_EngineRoom,
                    Category = "Prop3D",
                    X = Deck2OffsetX - 4.42f, Y = 0.3644f, Z = 8.55f, YawDegrees = 0f,
                    ResourcePath = "Models/Ship/prop_dwarf_merchant_counter",
                    RequiresDwarfRescued = true,
                    Notes = "Balcão 3D do Anão no nicho direito (>>): emblema dourado voltado para o corredor central (+X local)"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L2_DwarfNpc3D",
                    Deck = MotherShipDeckLevel.Level2_EngineRoom,
                    Category = "NPC",
                    X = Deck2OffsetX - 4.98f, Y = 0.3644f, Z = 8.55f, YawDegrees = 90f,
                    ResourcePath = "Models/KharDun/npc_koor_dwarf_merchant",
                    RequiresDwarfRescued = true,
                    Notes = "O Anão 3D atrás do balcão olhando para o corredor (+X local); só aparece se salvou a Cidade do Korr!"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L2_DwarfAnvil3D",
                    Deck = MotherShipDeckLevel.Level2_EngineRoom,
                    Category = "Prop3D",
                    X = Deck2OffsetX - 4.58f, Y = 0.3644f, Z = 6.15f, YawDegrees = 110f,
                    ResourcePath = "Models/Ship/prop_dwarf_blacksmith_anvil",
                    RequiresDwarfRescued = true,
                    Notes = "Bigorna 3D + Martelo da Forja (+0 -> +11 e Desmontagem) no lado fundo do nicho direito (>>)"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Trigger_L2_DwarfShopAndForge",
                    Deck = MotherShipDeckLevel.Level2_EngineRoom,
                    Category = "Trigger",
                    X = Deck2OffsetX - 2.85f, Y = 0.232f, Z = 7.45f, YawDegrees = 270f,
                    RequiresDwarfRescued = true,
                    Notes = "Zona de interação [E] diante do nicho do Ferreiro -> abre DwarfMerchantAndBlacksmithModal"
                },

                // ==================== NÍVEL 3 — COZINHA, REFEITÓRIO & QUARTOS (11.35m × 25.00m) ====================
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L3_Elevator",
                    Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                    Category = "Elevator",
                    X = Deck3OffsetX - 2.42f, Y = 0.250f, Z = -11.40f, YawDegrees = 0f,
                    Notes = "Elevador ao fundo do corredor ligando N3 <-> N2 <-> N1"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L3_HeroSpawn",
                    Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                    Category = "Spawn",
                    X = Deck3OffsetX + 0.00f, Y = 0.250f, Z = 5.50f, YawDegrees = 180f,
                    Notes = "Spawn do herói no corredor central do Convés Habitacional"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L3_KitchenCounter",
                    Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                    Category = "Trigger",
                    X = Deck3OffsetX + 2.50f, Y = 0.250f, Z = 6.00f, YawDegrees = 270f,
                    Notes = "Cozinha, Cafeteira & Culinária Especial da Tripulação (Cura 100% HP/MP)"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L3_BanterDiningTable",
                    Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                    Category = "Trigger",
                    X = Deck3OffsetX + 2.00f, Y = 0.250f, Z = 3.50f, YawDegrees = 0f,
                    Notes = "Mesa de Refeições & Banters Domésticos da Tripulação"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L3_CaptainCabin",
                    Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                    Category = "Trigger",
                    X = Deck3OffsetX - 3.80f, Y = 0.250f, Z = 3.00f, YawDegrees = 90f,
                    Notes = "Quarto do Capitão (Descanso 100% + Cenas de Vínculo)"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L3_KorrAndLegendariesCabins",
                    Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                    Category = "Trigger",
                    X = Deck3OffsetX - 3.80f, Y = 0.250f, Z = -1.50f, YawDegrees = 90f,
                    Notes = "Cabines de Valerius Korr e Heróis Lendários (Descanso + Diálogos)"
                }
            };
        }
    }
}
