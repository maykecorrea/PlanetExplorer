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

        /// <summary>
    /// Obstáculos dinâmicos da nave (tripulação estacionada, base do checkpoint...) por deck, em coordenadas LOCAIS do deck.
    /// Valem para qualquer MotherShipDeckNavBounds do mesmo deck (herói, pet, clique-para-andar) e são removidos por dono.
    /// </summary>
    public static class MotherShipRuntimeBlockers
    {
        private static readonly Dictionary<MotherShipDeckLevel, List<(string owner, MotherShipObstacleBox box)>> Map =
            new Dictionary<MotherShipDeckLevel, List<(string, MotherShipObstacleBox)>>();

        public static int Count(MotherShipDeckLevel deck) => Map.TryGetValue(deck, out var l) ? l.Count : 0;

        public static void AddWorldDisc(MotherShipDeckLevel deck, float offsetX, string owner, float worldX, float worldZ, float halfSize)
        {
            if (!Map.TryGetValue(deck, out var l)) { l = new List<(string, MotherShipObstacleBox)>(); Map[deck] = l; }
            float lx = worldX - offsetX;
            l.Add((owner, new MotherShipObstacleBox(owner, lx - halfSize, lx + halfSize, worldZ - halfSize, worldZ + halfSize)));
        }

        public static void ClearOwnerPrefix(string ownerPrefix)
        {
            foreach (var kv in Map) kv.Value.RemoveAll(e => e.owner != null && e.owner.StartsWith(ownerPrefix, StringComparison.Ordinal));
        }

        public static bool Blocks(MotherShipDeckLevel deck, float localX, float localZ, float padding)
        {
            if (!Map.TryGetValue(deck, out var l)) return false;
            for (int i = 0; i < l.Count; i++) if (l[i].box.ContainsXZ(localX, localZ, padding)) return true;
            return false;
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

            if (MotherShipRuntimeBlockers.Blocks(Deck, lx, lz, agentRadius))
                return false;

            // Geometria real assada (paredes inclinadas, janelas, consoles, móveis): só restringe.
            var mask = UseWalkMask ? MotherShipWalkMasks.Get(Deck) : null;
            if (mask != null && !mask.IsWalkableLocal(lx, lz))
                return false;

            return true;
        }

        /// <summary>Desliga a máscara assada (auditorias comparam "antes/depois"; testes puros do retângulo).</summary>
        public bool UseWalkMask = true;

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
                        // Porta do elevador ao fundo fica em Z=-11.80 (Socket_L3_Elevator em Z=-11.40);
                        // com agentRadius=0.35 permite chegar até Z=-11.45 junto à porta, contido pela máscara 3D.
                        MinLocalZ = -11.80f,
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
                        // Impede o herói de atravessar o fundo atrás do Reator para o vazio preto fora da sala.
                        MinLocalZ = 0.50f,
                        MaxLocalZ = 14.00f,
                        DefaultFloorY = 0.232f,
                        FixedCameraVerticalFov16x9 = Deck2VerticalFov,
                        Obstacles = new List<MotherShipObstacleBox>
                        {
                            new MotherShipObstacleBox("Deck2_ReactorCoreCylinder", -1.35f, 1.80f, 0.20f, 2.85f),
                            new MotherShipObstacleBox("Deck2_TurbineLeft", 1.95f, 4.25f, 1.40f, 4.35f),
                            new MotherShipObstacleBox("Deck2_TurbineRight", -3.85f, -1.85f, 1.40f, 4.35f),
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
                    X = Deck2OffsetX + 0.00f, Y = 0.232f, Z = 8.60f, YawDegrees = 0f,
                    ResourcePath = "Models/Stage01Props/base_checkpoint_anu",
                    Notes = "Disco Checkpoint Oficial da Nave (Save nos 4 Slots; visível no corredor central do Deck 2 acima da HUD)"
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
                    Notes = "Cozinha da Nave-Mãe — Sistema Unificado de Culinária (mesmo sistema da Base Planetária)"
                },
                new MotherShipSocketDefinition
                {
                    SocketId = "Socket_L3_BanterDiningTable",
                    Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                    Category = "Trigger",
                    X = Deck3OffsetX + 2.00f, Y = 0.250f, Z = 3.50f, YawDegrees = 0f,
                    Notes = "Mesa de Refeições adjacente à Cozinha (âncora auxiliar da zona de cozinha)"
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

    /// <summary>
    /// Regras puras (Core · zero Unity) de navegação, deslizamento suave em obstáculos,
    /// resolução de destinos de Clique-para-Andar e contenção de altura de piso na Nave-Mãe.
    /// </summary>
    public static class MotherShipNavigationRules
    {
        public const float DefaultAgentRadius = 0.35f;
        public const float MaxGroundSnapAboveNavY = 0.45f;
        public const float MaxGroundSnapBelowNavY = 0.30f;

        private static readonly float[] SlideAngleRadians =
        {
            0.4363323f, -0.4363323f,   // ±25°
            0.8726646f, -0.8726646f,   // ±50°
            1.2566371f, -1.2566371f,   // ±72°
            1.4835299f, -1.4835299f    // ±85°
        };

        /// <summary>
        /// Converte input planar (X = esquerda/direita, Y = frente/trás) em direção de mundo
        /// estritamente alinhada ao forward horizontal da câmera (sistema left-handed Y-up).
        /// </summary>
        public static bool ComputeCameraRelativePlanarDirection(
            float camFwdX, float camFwdZ,
            float inputX, float inputY,
            out float dirX, out float dirZ)
        {
            dirX = 0f;
            dirZ = 0f;
            float inLenSq = inputX * inputX + inputY * inputY;
            if (inLenSq < 0.0001f)
                return false;

            float fwdLen = (float)Math.Sqrt(camFwdX * camFwdX + camFwdZ * camFwdZ);
            float fx = fwdLen > 0.0001f ? camFwdX / fwdLen : 0f;
            float fz = fwdLen > 0.0001f ? camFwdZ / fwdLen : 1f;

            // Em coordenadas Y-up left-handed (Unity): Cross(Up, Fwd) = (fz, 0, -fx)
            float rx = fz;
            float rz = -fx;

            float rawX = fx * inputY + rx * inputX;
            float rawZ = fz * inputY + rz * inputX;
            float rawLen = (float)Math.Sqrt(rawX * rawX + rawZ * rawZ);
            if (rawLen < 0.0001f)
                return false;

            float clampedInputMag = inLenSq > 1f ? 1f : (float)Math.Sqrt(inLenSq);
            dirX = (rawX / rawLen) * clampedInputMag;
            dirZ = (rawZ / rawLen) * clampedInputMag;
            return true;
        }

        /// <summary>
        /// Calcula o próximo passo caminhável com deslizamento inteligente em múltiplos ângulos
        /// para que o herói nunca enrosque nas quinas do Reator, Turbinas, Mesa Holo ou Balcão.
        /// </summary>
        public static bool ComputeSmartSlideStep(
            MotherShipDeckNavBounds bounds,
            float curX, float curZ,
            float deltaX, float deltaZ,
            float agentRadius,
            out float nextX, out float nextZ, out float floorY)
        {
            nextX = curX;
            nextZ = curZ;
            floorY = bounds != null ? bounds.DefaultFloorY : 0f;
            if (bounds == null)
                return false;

            float stepLen = (float)Math.Sqrt(deltaX * deltaX + deltaZ * deltaZ);
            if (stepLen < 0.00001f)
            {
                bounds.IsWorldPointWalkable(curX, curZ, out floorY, agentRadius);
                return false;
            }

            // 1) Passo completo livre
            float fullX = curX + deltaX;
            float fullZ = curZ + deltaZ;
            if (bounds.IsWorldPointWalkable(fullX, fullZ, out float fullY, agentRadius))
            {
                nextX = fullX;
                nextZ = fullZ;
                floorY = fullY;
                return true;
            }

            float dirX = deltaX / stepLen;
            float dirZ = deltaZ / stepLen;

            bool found = false;
            float bestScore = 0.0002f;
            float bestX = curX;
            float bestZ = curZ;
            float bestY = floorY;

            // 2) Projeções puras nos eixos X e Z (desliza rente às paredes/obstáculos alinhados)
            TryEvaluateSlideCandidate(bounds, curX, curZ, deltaX, 0f, dirX, dirZ, agentRadius,
                ref found, ref bestScore, ref bestX, ref bestZ, ref bestY);
            TryEvaluateSlideCandidate(bounds, curX, curZ, 0f, deltaZ, dirX, dirZ, agentRadius,
                ref found, ref bestScore, ref bestX, ref bestZ, ref bestY);

            // 3) Deflexões angulares progressivas para contornar quinas sem travar
            for (int i = 0; i < SlideAngleRadians.Length; i++)
            {
                float angle = SlideAngleRadians[i];
                float c = (float)Math.Cos(angle);
                float s = (float)Math.Sin(angle);
                float rotX = deltaX * c - deltaZ * s;
                float rotZ = deltaX * s + deltaZ * c;

                TryEvaluateSlideCandidate(bounds, curX, curZ, rotX * 0.90f, rotZ * 0.90f, dirX, dirZ, agentRadius,
                    ref found, ref bestScore, ref bestX, ref bestZ, ref bestY);
                if (!found)
                {
                    TryEvaluateSlideCandidate(bounds, curX, curZ, rotX * 0.55f, rotZ * 0.55f, dirX, dirZ, agentRadius,
                        ref found, ref bestScore, ref bestX, ref bestZ, ref bestY);
                }
            }

            if (found)
            {
                nextX = bestX;
                nextZ = bestZ;
                floorY = bestY;
                return true;
            }

            bounds.IsWorldPointWalkable(curX, curZ, out floorY, agentRadius);
            return false;
        }

        private static void TryEvaluateSlideCandidate(
            MotherShipDeckNavBounds bounds,
            float curX, float curZ,
            float candDx, float candDz,
            float intentDirX, float intentDirZ,
            float agentRadius,
            ref bool found, ref float bestScore,
            ref float bestX, ref float bestZ, ref float bestY)
        {
            if (candDx * candDx + candDz * candDz < 0.0000001f)
                return;

            float progress = candDx * intentDirX + candDz * intentDirZ;
            if (progress <= bestScore)
                return;

            float tx = curX + candDx;
            float tz = curZ + candDz;
            if (!bounds.IsWorldPointWalkable(tx, tz, out float ty, agentRadius))
                return;

            found = true;
            bestScore = progress;
            bestX = tx;
            bestZ = tz;
            bestY = ty;
        }

        /// <summary>
        /// Resolve qualquer clique (mesmo fora dos limites ou sobre um NPC/balcão/obstáculo)
        /// para o ponto caminhável mais próximo dentro do deck ativo.
        /// </summary>
        public static bool ResolveClickDestinationWalkable(
            MotherShipDeckNavBounds bounds,
            float targetX, float targetZ,
            float agentRadius,
            out float resolvedX, out float resolvedZ, out float floorY)
        {
            resolvedX = targetX;
            resolvedZ = targetZ;
            floorY = bounds != null ? bounds.DefaultFloorY : 0f;
            if (bounds == null)
                return false;

            float minWorldX = bounds.OffsetX + bounds.MinLocalX + agentRadius + 0.02f;
            float maxWorldX = bounds.OffsetX + bounds.MaxLocalX - agentRadius - 0.02f;
            float minWorldZ = bounds.MinLocalZ + agentRadius + 0.02f;
            float maxWorldZ = bounds.MaxLocalZ - agentRadius - 0.02f;

            float cx = Clamp(targetX, minWorldX, maxWorldX);
            float cz = Clamp(targetZ, minWorldZ, maxWorldZ);

            if (bounds.IsWorldPointWalkable(cx, cz, out float cy, agentRadius))
            {
                resolvedX = cx;
                resolvedZ = cz;
                floorY = cy;
                return true;
            }

            bool found = false;
            float bestDistSq = float.MaxValue;
            float bestX = cx;
            float bestZ = cz;
            float bestY = floorY;

            const int sectors = 16;
            for (int ring = 1; ring <= 18; ring++)
            {
                float radius = ring * 0.25f;
                for (int s = 0; s < sectors; s++)
                {
                    float a = (float)(s * (Math.PI * 2.0 / sectors));
                    float px = Clamp(cx + (float)Math.Cos(a) * radius, minWorldX, maxWorldX);
                    float pz = Clamp(cz + (float)Math.Sin(a) * radius, minWorldZ, maxWorldZ);
                    if (!bounds.IsWorldPointWalkable(px, pz, out float py, agentRadius))
                        continue;

                    float dx = px - targetX;
                    float dz = pz - targetZ;
                    float distSq = dx * dx + dz * dz;
                    if (distSq < bestDistSq)
                    {
                        found = true;
                        bestDistSq = distSq;
                        bestX = px;
                        bestZ = pz;
                        bestY = py;
                    }
                }
                if (found)
                    break;
            }

            if (found)
            {
                resolvedX = bestX;
                resolvedZ = bestZ;
                floorY = bestY;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Impede que o Raycast de piso encaixe o herói no topo de turbinas, arcos ou tetos.
        /// </summary>
        public static float ClampSampledFloorY(float sampledY, float navFloorY)
        {
            if (float.IsNaN(sampledY) || float.IsInfinity(sampledY))
                return navFloorY;
            return Clamp(sampledY, navFloorY - MaxGroundSnapBelowNavY, navFloorY + MaxGroundSnapAboveNavY);
        }

        private static float Clamp(float value, float min, float max)
        {
            if (min > max) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
