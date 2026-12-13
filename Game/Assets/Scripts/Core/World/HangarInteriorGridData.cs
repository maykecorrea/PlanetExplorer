using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.World
{
    public enum HangarStationKind
    {
        Spawn = 0,
        Starfighter = 1,
        ShipForge = 2,
        TacticalDesk = 3,
        BlastDoor = 4,
        ExitAirlock = 5
    }

    [Serializable]
    public sealed class HangarSocketDefinition
    {
        public string SocketId;
        public HangarStationKind Kind;
        public string AnchorName;
        public string LabelPt;
        public string LabelEn;
        public float X;
        public float Y;
        public float Z;
        public float YawDegrees;
        public float InteractionRadiusMeters;
        public float VisualSearchRadiusMeters;
        public string PropModelResourcePath;
    }

    [Serializable]
    public struct HangarObstacleBox
    {
        public string Name;
        public float MinX;
        public float MaxX;
        public float MinZ;
        public float MaxZ;

        public HangarObstacleBox(string name, float minX, float maxX, float minZ, float maxZ)
        {
            Name = name;
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
        }

        public bool ContainsXZ(float x, float z, float padding)
        {
            return x >= (MinX - padding) && x <= (MaxX + padding)
                && z >= (MinZ - padding) && z <= (MaxZ + padding);
        }
    }

    /// <summary>
    /// Planta baixa oficial, colisões, limites de câmera 360° e sockets do Hangar Espacial 360°
    /// (<c>Models/Hangar/hangar_360_interior.fbx</c>).
    ///
    /// Coordenadas calibradas 1:1 com a exportação Blender (<c>bake_space_transform=True</c> →
    /// <c>Unity_Local = (-X_b, +Z_b, -Y_b)</c>):
    /// - Largura útil (X): 24,70 m (<c>-12,35 .. +12,35</c>)
    /// - Comprimento útil (Z): 32,05 m (<c>-16,55</c> Comporta Norte .. <c>+15,50</c> Comporta Sul / Entrada)
    /// - Pé-direito da abóbada (Y): 10,85 m (domo central da escotilha retrátil: 12,65 m)
    /// - Ambiente 100% fechado em 360° (teto abobadado rochoso/blindado, antepara sul, mezanino e janelas).
    /// </summary>
    public static class HangarInteriorGridData
    {
        public const string SceneName = "Scene_Hangar_360";
        public const string LoadingMapId = "hangar_360_interior";
        public const string ModelResourcePath = "Models/Hangar/hangar_360_interior";
        public const string MaterialsManifestResourcePath = "Textures/Hangar/hangar_360_interior_materials";

        public const float InteriorHalfWidthMeters = 12.35f;
        public const float InteriorWidthMeters = InteriorHalfWidthMeters * 2f; // 24.70 m
        public const float InteriorNorthWallZ = -16.55f;                       // Blender +Y_north = +16.55
        public const float InteriorSouthWallZ = 15.50f;                        // Blender -Y_south = -15.50
        public const float InteriorLengthMeters = InteriorSouthWallZ - InteriorNorthWallZ; // 32.05 m
        public const float WallVerticalHeightMeters = 5.55f;
        public const float MainCeilingHeightMeters = 10.85f;
        public const float SkylightCeilingHeightMeters = 12.65f;
        public const float DefaultFloorY = 0.0f;
        public const float FlightDaisFloorY = 0.045f;
        public const float DefaultAgentRadius = 0.38f;

        // Área caminhável segura (margem interna descontando pilastras e comportas)
        public const float WalkMinX = -11.35f;
        public const float WalkMaxX = 11.35f;
        public const float WalkMinZ = -14.55f;
        public const float WalkMaxZ = 14.35f;

        // Centro e raio da plataforma octogonal central do Caça Estelar (Unity_Local = (-0.20, 0.045, +1.70))
        public const float DaisCenterX = -0.20f;
        public const float DaisCenterZ = 1.70f;
        public const float DaisRadiusMeters = 5.55f;

        // Obstáculos sólidos calibrados com as bounding boxes finais dos props 3D em escala humana (2.45x)
        private static readonly HangarObstacleBox[] StaticObstacles =
        {
            // Caça Estelar Leve (14.glb) — área central do casco e trens de pouso
            new HangarObstacleBox("Hangar_Starfighter_Hull", -4.10f, 3.80f, -1.95f, 5.75f),
            // Forja de Naves / Cadinho Fundido (forja.glb) — lado Oeste (+X Unity)
            new HangarObstacleBox("Hangar_ShipForge_Crucible", 7.15f, 10.85f, -2.65f, 0.90f),
            // Braços Robóticos Industriais Duplos (15.glb) — flanqueando a Forja (+X Unity)
            new HangarObstacleBox("Hangar_RobotArms_15", 8.30f, 12.20f, -5.95f, -0.95f),
            // Console Âmbar da Forja (19.glb) — frente da Forja (+X Unity)
            new HangarObstacleBox("Hangar_ForgeConsole_19", 6.45f, 7.65f, 2.30f, 4.65f),
            // Mesa Tática Holográfica Ciano (18.glb) — lado Leste (-X Unity)
            new HangarObstacleBox("Hangar_TacticalDesk_18", -8.85f, -6.65f, -0.60f, 3.65f),
            // Carrinho Móvel de Energia (17.glb) — frente Leste do Caça (-X Unity)
            new HangarObstacleBox("Hangar_PowerCart_17", -4.55f, -2.45f, 4.75f, 7.15f),
            // Tanques e Caixotes dos Cantos Sul (flanqueando a Comporta de Entrada)
            new HangarObstacleBox("Hangar_SouthWest_TanksAndCrates", 4.45f, 11.40f, 12.40f, 14.95f),
            new HangarObstacleBox("Hangar_SouthEast_TanksAndCrates", -11.40f, -4.45f, 12.40f, 14.95f),
            // Pilha de Caixotes Leste junto à parede (-X Unity)
            new HangarObstacleBox("Hangar_EastWall_Crates", -11.35f, -7.80f, -12.60f, -3.20f),
        };

        public static IReadOnlyList<HangarObstacleBox> GetObstacles() => StaticObstacles;

        /// <summary>Retorna a cota Y real do piso (0,00 m no deck principal; 0,045 m sobre a plataforma octogonal).</summary>
        public static float ResolveFloorY(float localX, float localZ)
        {
            float dx = localX - DaisCenterX;
            float dz = localZ - DaisCenterZ;
            // Aproximação octogonal fiel: max(|dx|, |dz|) <= R e (|dx| + |dz|) <= R * sqrt(2)
            float ax = Math.Abs(dx);
            float az = Math.Abs(dz);
            float octLim = DaisRadiusMeters * 0.9239f; // cos(22.5°)
            if (ax <= octLim && az <= octLim && (ax + az) <= octLim * 1.4142f)
                return FlightDaisFloorY;
            return DefaultFloorY;
        }

        /// <summary>Retorna o teto máximo seguro da abóbada para uma posição lateral X (garantindo câmera 360° 100% interna).</summary>
        public static float ResolveVaultCeilingYAtX(float localX, float localZ)
        {
            float ax = Math.Abs(localX);
            // Dentro do recorte central da escotilha de lançamento: teto mais alto (12.1m seguro)
            if (ax <= 4.75f && localZ >= -8.0f && localZ <= 7.0f)
                return SkylightCeilingHeightMeters - 0.55f;

            if (ax <= 5.30f)
                return MainCeilingHeightMeters - 0.45f;

            if (ax <= 9.70f)
            {
                float t = (ax - 5.30f) / (9.70f - 5.30f);
                return (MainCeilingHeightMeters - 0.45f) * (1f - t) + (9.35f - 0.45f) * t;
            }

            float tWall = Math.Min(1f, Math.Max(0f, (ax - 9.70f) / (InteriorHalfWidthMeters - 9.70f)));
            return (9.35f - 0.45f) * (1f - tWall) + (WallVerticalHeightMeters - 0.35f) * tWall;
        }

        /// <summary>
        /// Mantém qualquer câmera orbital 360° estritamente dentro do casco blindado fechado do Hangar
        /// (sem nunca atravessar paredes, piso ou a abóbada do teto).
        /// </summary>
        public static void ClampCameraInsideEnclosure(
            float x, float y, float z,
            out float clampedX, out float clampedY, out float clampedZ,
            float wallMargin = 0.65f)
        {
            float maxAbsX = Math.Max(1.0f, InteriorHalfWidthMeters - wallMargin);
            clampedX = Math.Max(-maxAbsX, Math.Min(maxAbsX, x));
            clampedZ = Math.Max(InteriorNorthWallZ + wallMargin, Math.Min(InteriorSouthWallZ - wallMargin, z));
            float maxCeilY = ResolveVaultCeilingYAtX(clampedX, clampedZ);
            float minCamY = ResolveFloorY(clampedX, clampedZ) + 0.55f;
            clampedY = Math.Max(minCamY, Math.Min(maxCeilY, y));
        }

        public static bool IsPointWalkable(float localX, float localZ, out float floorY, float agentRadius = DefaultAgentRadius)
        {
            floorY = ResolveFloorY(localX, localZ);
            if (localX < WalkMinX + agentRadius || localX > WalkMaxX - agentRadius ||
                localZ < WalkMinZ + agentRadius || localZ > WalkMaxZ - agentRadius)
            {
                return false;
            }

            for (int i = 0; i < StaticObstacles.Length; i++)
            {
                if (StaticObstacles[i].ContainsXZ(localX, localZ, agentRadius))
                    return false;
            }
            return true;
        }

        /// <summary>Move o herói com deslizamento suave em paredes e obstáculos (X e Z independentes).</summary>
        public static bool TryMoveWithSlide(
            float curX, float curZ, float targetX, float targetZ,
            out float outX, out float outZ, out float floorY,
            float agentRadius = DefaultAgentRadius)
        {
            if (IsPointWalkable(targetX, targetZ, out floorY, agentRadius))
            {
                outX = targetX;
                outZ = targetZ;
                return true;
            }

            if (IsPointWalkable(targetX, curZ, out floorY, agentRadius))
            {
                outX = targetX;
                outZ = curZ;
                return true;
            }

            if (IsPointWalkable(curX, targetZ, out floorY, agentRadius))
            {
                outX = curX;
                outZ = targetZ;
                return true;
            }

            outX = curX;
            outZ = curZ;
            floorY = ResolveFloorY(curX, curZ);
            return false;
        }

        /// <summary>Busca em espiral o ponto caminhável mais próximo (ex.: clique em cima de um console ou nave).</summary>
        public static bool ResolveNearestWalkable(
            float x, float z,
            out float outX, out float outZ, out float floorY,
            float agentRadius = DefaultAgentRadius,
            float maxSearchRadius = 6.5f)
        {
            if (IsPointWalkable(x, z, out floorY, agentRadius))
            {
                outX = x;
                outZ = z;
                return true;
            }

            const int angleSteps = 16;
            for (float r = 0.45f; r <= maxSearchRadius; r += 0.45f)
            {
                for (int a = 0; a < angleSteps; a++)
                {
                    double rad = (2.0 * Math.PI * a) / angleSteps;
                    float tx = x + (float)Math.Cos(rad) * r;
                    float tz = z + (float)Math.Sin(rad) * r;
                    if (IsPointWalkable(tx, tz, out floorY, agentRadius))
                    {
                        outX = tx;
                        outZ = tz;
                        return true;
                    }
                }
            }

            // Fallback seguro no ponto de spawn diante da comporta Sul
            outX = 0f;
            outZ = 11.80f;
            floorY = ResolveFloorY(outX, outZ);
            return false;
        }

        public static List<HangarSocketDefinition> GetAllSockets()
        {
            return new List<HangarSocketDefinition>
            {
                new HangarSocketDefinition
                {
                    SocketId = "Socket_Hangar_HeroSpawn",
                    Kind = HangarStationKind.Spawn,
                    AnchorName = "Anchor_HeroSpawn",
                    LabelPt = "Entrada do Hangar",
                    LabelEn = "Hangar Entrance",
                    X = 0.00f, Y = 0.00f, Z = 11.80f, YawDegrees = 180f,
                    InteractionRadiusMeters = 0f,
                    VisualSearchRadiusMeters = 1.5f,
                    PropModelResourcePath = ""
                },
                new HangarSocketDefinition
                {
                    SocketId = "Socket_Hangar_Starfighter",
                    Kind = HangarStationKind.Starfighter,
                    AnchorName = "Anchor_Starfighter",
                    LabelPt = "Caça Estelar Leve · Decolar para o Espaço 3D / Equipar",
                    LabelEn = "Light Starfighter · Launch into 3D Space / Equip",
                    X = -0.25f, Y = 0.045f, Z = 1.85f, YawDegrees = 35f,
                    InteractionRadiusMeters = 6.20f,
                    VisualSearchRadiusMeters = 3.5f,
                    PropModelResourcePath = "Models/Hangar/Props/hangar_starfighter_light"
                },
                new HangarSocketDefinition
                {
                    SocketId = "Socket_Hangar_ForgeConsole",
                    Kind = HangarStationKind.ShipForge,
                    AnchorName = "Anchor_ForgeConsole",
                    LabelPt = "Forja Espacial · Arsenal & Módulos da Nave",
                    LabelEn = "Ship Forge · Armory & Vessel Modules",
                    X = 7.03f, Y = 0.00f, Z = 3.48f, YawDegrees = -94f,
                    InteractionRadiusMeters = 4.20f,
                    VisualSearchRadiusMeters = 2.0f,
                    PropModelResourcePath = "Models/Hangar/Props/hangar_forge_console"
                },
                new HangarSocketDefinition
                {
                    SocketId = "Socket_Hangar_TacticalDesk",
                    Kind = HangarStationKind.TacticalDesk,
                    AnchorName = "Anchor_TacticalDesk",
                    LabelPt = "Console Tático do Hangar · Frota & Equipamentos da Nave",
                    LabelEn = "Hangar Tactical Console · Fleet & Ship Loadout",
                    X = -7.70f, Y = 0.00f, Z = 1.52f, YawDegrees = 90f,
                    InteractionRadiusMeters = 4.30f,
                    VisualSearchRadiusMeters = 2.2f,
                    PropModelResourcePath = "Models/Hangar/Props/hangar_tactical_desk"
                },
                new HangarSocketDefinition
                {
                    SocketId = "Socket_Hangar_BlastDoor",
                    Kind = HangarStationKind.BlastDoor,
                    AnchorName = "Anchor_BlastDoor",
                    LabelPt = "Comporta de Lançamento Orbital · Mapa Estelar / Voo 3D",
                    LabelEn = "Orbital Launch Blast Door · Star Map / 3D Flight",
                    X = -1.84f, Y = 0.00f, Z = -15.60f, YawDegrees = 0f,
                    InteractionRadiusMeters = 4.80f,
                    VisualSearchRadiusMeters = 3.8f,
                    PropModelResourcePath = "Models/Hangar/Props/hangar_blast_door"
                },
                new HangarSocketDefinition
                {
                    SocketId = "Socket_Hangar_ExitAirlock",
                    Kind = HangarStationKind.ExitAirlock,
                    AnchorName = "Anchor_ExitAirlock",
                    LabelPt = "Comporta do Hangar · Retornar à Base / Nave-Mãe",
                    LabelEn = "Hangar Airlock · Return to Base / Mothership",
                    X = 0.00f, Y = 0.00f, Z = 14.70f, YawDegrees = 180f,
                    InteractionRadiusMeters = 3.80f,
                    VisualSearchRadiusMeters = 3.2f,
                    PropModelResourcePath = ""
                },
            };
        }
    }
}
