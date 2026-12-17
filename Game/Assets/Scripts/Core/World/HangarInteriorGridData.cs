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

    public enum HangarObstacleKind
    {
        AxisAlignedBox = 0,
        OrientedBox = 1,
        Circle = 2
    }

    [Serializable]
    public struct HangarObstacleBox
    {
        public string Name;
        public HangarObstacleKind Kind;
        public float MinX;
        public float MaxX;
        public float MinZ;
        public float MaxZ;
        public float CenterX;
        public float CenterZ;
        public float HalfWidth;
        public float HalfDepth;
        public float CosYaw;
        public float SinYaw;
        public float Radius;

        public HangarObstacleBox(string name, float minX, float maxX, float minZ, float maxZ)
        {
            Name = name;
            Kind = HangarObstacleKind.AxisAlignedBox;
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
            CenterX = (minX + maxX) * 0.5f;
            CenterZ = (minZ + maxZ) * 0.5f;
            HalfWidth = (maxX - minX) * 0.5f;
            HalfDepth = (maxZ - minZ) * 0.5f;
            CosYaw = 1f;
            SinYaw = 0f;
            Radius = 0f;
        }

        public static HangarObstacleBox CreateOriented(string name, float centerX, float centerZ, float halfWidth, float halfDepth, float yawDegrees)
        {
            double rad = yawDegrees * Math.PI / 180.0;
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            float extX = Math.Abs(halfWidth * cos) + Math.Abs(halfDepth * sin);
            float extZ = Math.Abs(halfWidth * sin) + Math.Abs(halfDepth * cos);
            return new HangarObstacleBox
            {
                Name = name,
                Kind = HangarObstacleKind.OrientedBox,
                MinX = centerX - extX,
                MaxX = centerX + extX,
                MinZ = centerZ - extZ,
                MaxZ = centerZ + extZ,
                CenterX = centerX,
                CenterZ = centerZ,
                HalfWidth = halfWidth,
                HalfDepth = halfDepth,
                CosYaw = cos,
                SinYaw = sin,
                Radius = 0f
            };
        }

        public static HangarObstacleBox CreateCircle(string name, float centerX, float centerZ, float radius)
        {
            return new HangarObstacleBox
            {
                Name = name,
                Kind = HangarObstacleKind.Circle,
                MinX = centerX - radius,
                MaxX = centerX + radius,
                MinZ = centerZ - radius,
                MaxZ = centerZ + radius,
                CenterX = centerX,
                CenterZ = centerZ,
                HalfWidth = radius,
                HalfDepth = radius,
                CosYaw = 1f,
                SinYaw = 0f,
                Radius = radius
            };
        }

        public bool ContainsXZ(float x, float z, float padding)
        {
            // Rejeição rápida por AABB envolvente
            if (x < (MinX - padding) || x > (MaxX + padding) || z < (MinZ - padding) || z > (MaxZ + padding))
                return false;

            if (Kind == HangarObstacleKind.Circle)
            {
                float dx = x - CenterX;
                float dz = z - CenterZ;
                float r = Radius + padding;
                return (dx * dx + dz * dz) <= (r * r);
            }

            if (Kind == HangarObstacleKind.OrientedBox)
            {
                float dx = x - CenterX;
                float dz = z - CenterZ;
                float localX = dx * CosYaw - dz * SinYaw;
                float localZ = dx * SinYaw + dz * CosYaw;
                return Math.Abs(localX) <= (HalfWidth + padding)
                    && Math.Abs(localZ) <= (HalfDepth + padding);
            }

            return true;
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
        public const float DefaultAgentRadius = 0.28f;

        /// <summary>
        /// Posição Z inicial do Herói na pista central aberta ao entrar no Hangar 360°:
        /// 1,30 m ao sul do casco do Caça Estelar (Z=5,75) e 5,60 m à frente da borda do Mezanino Sul (Z=12,65),
        /// garantindo enquadramento inicial limpo (Herói + Caça + Forja + Mesa Tática + Comporta) com >1,15 m de folga livre diante do mezanino.
        /// </summary>
        public const float HeroRunwaySpawnZ = 7.05f;
        public const float SouthMezzanineFrontZ = 12.65f;
        public const float CatwalkUndersideY = 2.88f;

        // Área caminhável segura (margem interna descontando pilastras, suportes diagonais Leste e comportas)
        public const float WalkMinX = -11.05f;
        public const float WalkMaxX = 11.35f;
        public const float WalkMinZ = -14.55f;
        public const float WalkMaxZ = 14.30f;

        // Centro e raio da plataforma octogonal central do Caça Estelar (Unity_Local = (-0.20, 0.045, +1.70))
        public const float DaisCenterX = -0.20f;
        public const float DaisCenterZ = 1.70f;
        public const float DaisRadiusMeters = 5.55f;

        private struct CameraOcclusionBox
        {
            public float MinX, MaxX, MinY, MaxY, MinZ, MaxZ;
            public CameraOcclusionBox(float minX, float maxX, float minY, float maxY, float minZ, float maxZ)
            {
                MinX = minX; MaxX = maxX;
                MinY = minY; MaxY = maxY;
                MinZ = minZ; MaxZ = maxZ;
            }

            public bool Contains(float x, float y, float z)
            {
                return x >= MinX && x <= MaxX && y >= MinY && y <= MaxY && z >= MinZ && z <= MaxZ;
            }
        }

        // Volumes sólidos aéreos do Hangar (Mezanino Sul, verga da Comporta Sul e Galerias/Passarelas laterais)
        // calibrados 1:1 com build_complete_360_hangar.py para impedir que a câmera 360° entre ou fique atrás das chapas de aço.
        private static readonly CameraOcclusionBox[] CameraStructureBlockers =
        {
            // Ponte do Mezanino Sul (deck + viga I inferior: Z=[12.65..15.25], Y=[2.88..3.36]) + margem de lente
            new CameraOcclusionBox(-12.35f, 12.35f, 2.70f, 3.58f, 12.40f, 15.50f),
            // Guarda-corpo frontal do Mezanino Sul (Z=12.73, Y=[3.36..4.40])
            new CameraOcclusionBox(-12.35f, 12.35f, 3.30f, 4.46f, 12.45f, 13.08f),
            // Verga blindada superior da Comporta Sul (X=[-2.98..+2.98], Z=[14.50..15.40], Y=[3.38..3.93])
            new CameraOcclusionBox(-3.20f, 3.20f, 3.18f, 4.15f, 14.25f, 15.50f),
            // Galeria Leste (-X Unity: X=[-12.30..-9.35], Z=[-14.50..+12.70], Y=[2.88..3.36])
            new CameraOcclusionBox(-12.35f, -9.12f, 2.70f, 3.58f, -14.70f, 12.90f),
            // Galeria Oeste-Sul (+X Unity: X=[+9.35..+12.30], Z=[+5.20..+12.70], Y=[2.88..3.36])
            new CameraOcclusionBox(9.12f, 12.35f, 2.70f, 3.58f, 5.00f, 12.90f),
            // Galeria Oeste-Norte (+X Unity: X=[+6.20..+12.30], Z=[-16.30..-7.60], Y=[2.88..3.36])
            new CameraOcclusionBox(5.98f, 12.35f, 2.70f, 3.58f, -16.50f, -7.40f),
        };

        // Obstáculos sólidos calibrados 1:1 com os vértices reais de hangar_360_complete.blend (Y ∈ [0,10..1,85m]):
        // 0 paredes invisíveis em espaços vazios (Caça em 3 OBBs rotacionados + Mesa Tática em L + Forja circular +
        // 2 Braços Robóticos separados + Carrinho sem cabos + todas as 9 pilhas reais de caixotes + tanques + pilares).
        private static readonly HangarObstacleBox[] StaticObstacles =
        {
            // Caça Estelar Leve (14.glb, eixo +16°) — fuselagem + asas + nacele direita sem cantos invisíveis
            HangarObstacleBox.CreateOriented("Hangar_Starfighter_Fuselage",  0.15f,  1.88f, 1.23f, 3.95f, 16.0f),
            HangarObstacleBox.CreateOriented("Hangar_Starfighter_Wings",    -0.17f,  0.39f, 4.28f, 1.12f, 16.0f),
            HangarObstacleBox.CreateOriented("Hangar_Starfighter_RightPod", -1.13f,  2.40f, 2.50f, 0.75f, 16.0f),

            // Forja de Naves / Cadinho Fundido (forja.glb) — círculo exato do cadinho (+X Unity)
            HangarObstacleBox.CreateCircle("Hangar_ShipForge_Crucible", 8.94f, -0.88f, 1.66f),

            // Braços Robóticos Industriais Duplos (15.glb) — 2 pedestais circulares independentes (+X Unity)
            HangarObstacleBox.CreateCircle("Hangar_RobotArm_North",  9.32f, -4.82f, 0.78f),
            HangarObstacleBox.CreateCircle("Hangar_RobotArm_South", 11.33f, -2.06f, 0.78f),

            // Console Âmbar da Forja (19.glb) — pegada exata (+X Unity)
            new HangarObstacleBox("Hangar_ForgeConsole_19", 6.55f, 7.45f, 2.40f, 4.55f),

            // Mesa Tática Holográfica Ciano (18.glb) — 2 pernas em L (deixa piso livre diante das telas!)
            new HangarObstacleBox("Hangar_TacticalDesk_NorthWing", -8.62f, -6.72f, -0.48f, 0.72f),
            new HangarObstacleBox("Hangar_TacticalDesk_MainWing",  -8.65f, -7.66f,  0.70f, 3.55f),

            // Carrinho Móvel de Energia (17.glb) — OBB compacto apenas no corpo do carrinho (sem os cabos no piso!)
            HangarObstacleBox.CreateOriented("Hangar_PowerCart_17", -3.72f, 6.02f, 0.52f, 0.68f, -44.0f),

            // Todas as 9 pilhas reais de Caixotes de Carga (Hangar_CargoCrates_Body) — zero paredes invisíveis no corredor Leste!
            new HangarObstacleBox("Hangar_CargoCrate_NE_01", -7.62f, -6.52f, -12.56f, -11.67f),
            new HangarObstacleBox("Hangar_CargoCrate_NE_02", -8.40f, -6.98f,  -9.51f,  -8.66f),
            new HangarObstacleBox("Hangar_CargoCrate_NE_03", -7.72f, -5.98f,  -5.69f,  -4.74f),
            new HangarObstacleBox("Hangar_CargoCrate_NE_04", -8.62f, -7.36f,  -3.94f,  -3.10f),
            new HangarObstacleBox("Hangar_CargoCrate_SE_Mid", -8.17f, -5.83f,  5.44f,   6.50f),
            HangarObstacleBox.CreateOriented("Hangar_CargoCrate_SW_Diag", 4.11f, 8.06f, 1.09f, 0.60f, -42.0f),
            new HangarObstacleBox("Hangar_CargoCrate_NW_Far",  5.59f, 6.86f, -14.62f, -13.76f),
            HangarObstacleBox.CreateOriented("Hangar_CargoCrate_NW_Mid", 7.25f, -10.54f, 0.58f, 0.42f, -36.0f),
            new HangarObstacleBox("Hangar_CargoCrate_NW_Forge", 7.10f, 8.04f, -5.67f, -4.72f),

            // Caixotes e Tanques dos Cantos Sul (separados entre si, sem invadir a pista de entrada)
            new HangarObstacleBox("Hangar_SouthCrates_SW",   4.58f,  7.62f, 12.94f, 14.62f),
            new HangarObstacleBox("Hangar_SouthCrates_SE",  -7.46f, -4.50f, 12.98f, 14.62f),
            new HangarObstacleBox("Hangar_SouthTanks_SW",    8.50f, 11.15f, 13.10f, 14.32f),
            new HangarObstacleBox("Hangar_SouthTanks_SE",  -11.20f, -8.55f, 13.10f, 14.32f),

            // Pilares estruturais verticais do Mezanino Sul e da Galeria NW (0,36m exatos)
            new HangarObstacleBox("Hangar_Column_South_W",   4.02f,  4.38f, 12.77f, 13.13f),
            new HangarObstacleBox("Hangar_Column_South_E",  -4.38f, -4.02f, 12.77f, 13.13f),
            new HangarObstacleBox("Hangar_Column_NW_Inner",  6.42f,  6.78f, -8.03f, -7.67f),
            new HangarObstacleBox("Hangar_Column_NW_Outer", 10.62f, 10.98f, -8.03f, -7.67f),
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

        /// <summary>Indica se um ponto da câmera está embutido no deck/vigas do Mezanino Sul, verga da Comporta ou Galerias.</summary>
        public static bool IsPointInsideCameraBlocker(float x, float y, float z)
        {
            for (int i = 0; i < CameraStructureBlockers.Length; i++)
            {
                if (CameraStructureBlockers[i].Contains(x, y, z))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Mantém qualquer câmera orbital 360° estritamente dentro do casco blindado fechado do Hangar
        /// (sem nunca atravessar paredes, piso, teto abobadado ou a chapa de aço do Mezanino Sul).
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

            // Evita deixar a lente presa dentro do piso/viga de aço do Mezanino Sul ou Galerias laterais
            if (IsPointInsideCameraBlocker(clampedX, clampedY, clampedZ))
                clampedY = Math.Max(minCamY, Math.Min(clampedY, 2.55f));
        }

        /// <summary>
        /// Resolve a posição final da câmera 360° partindo do pivô do herói até o ponto desejado,
        /// garantindo 0% de obstrução visual pelo Mezanino Sul, verga da Comporta ou Galerias laterais.
        /// </summary>
        public static void ResolveUnobstructedCameraPosition(
            float pivotX, float pivotY, float pivotZ,
            float desiredX, float desiredY, float desiredZ,
            out float outX, out float outY, out float outZ,
            float wallMargin = 0.72f,
            float minDistanceFromPivot = 1.35f)
        {
            ClampCameraInsideEnclosure(desiredX, desiredY, desiredZ, out float cx, out float cy, out float cz, wallMargin);

            float dx = cx - pivotX;
            float dy = cy - pivotY;
            float dz = cz - pivotZ;
            float segLen = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (segLen < 0.001f)
            {
                outX = cx; outY = cy; outZ = cz;
                return;
            }

            float bestT = 1.0f;
            bool hitAny = false;
            for (int i = 0; i < CameraStructureBlockers.Length; i++)
            {
                if (RayIntersectsBox(pivotX, pivotY, pivotZ, dx, dy, dz, CameraStructureBlockers[i], out float tHit))
                {
                    if (tHit < bestT)
                    {
                        bestT = tHit;
                        hitAny = true;
                    }
                }
            }

            if (hitAny)
            {
                float safeDist = Math.Max(minDistanceFromPivot, Math.Min(segLen, bestT * segLen - 0.28f));
                float ratio = safeDist / segLen;
                cx = pivotX + dx * ratio;
                cy = pivotY + dy * ratio;
                cz = pivotZ + dz * ratio;
                ClampCameraInsideEnclosure(cx, cy, cz, out cx, out cy, out cz, wallMargin);
            }

            outX = cx;
            outY = cy;
            outZ = cz;
        }

        private static bool RayIntersectsBox(
            float ox, float oy, float oz,
            float dx, float dy, float dz,
            CameraOcclusionBox b,
            out float tHit)
        {
            tHit = 1.0f;
            float tMin = 0.0f;
            float tMax = 1.0f;

            if (!SlabTest(ox, dx, b.MinX, b.MaxX, ref tMin, ref tMax)) return false;
            if (!SlabTest(oy, dy, b.MinY, b.MaxY, ref tMin, ref tMax)) return false;
            if (!SlabTest(oz, dz, b.MinZ, b.MaxZ, ref tMin, ref tMax)) return false;

            tHit = Math.Max(0.0f, tMin);
            return true;
        }

        private static bool SlabTest(float origin, float dir, float minB, float maxB, ref float tMin, ref float tMax)
        {
            if (Math.Abs(dir) < 1e-6f)
                return origin >= minB && origin <= maxB;

            float invD = 1.0f / dir;
            float t0 = (minB - origin) * invD;
            float t1 = (maxB - origin) * invD;
            if (t0 > t1)
            {
                float tmp = t0; t0 = t1; t1 = tmp;
            }
            if (t0 > tMin) tMin = t0;
            if (t1 < tMax) tMax = t1;
            return tMax >= tMin;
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

            // Fallback seguro no ponto de spawn na pista central aberta
            outX = 0f;
            outZ = HeroRunwaySpawnZ;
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
                    X = 0.00f, Y = 0.00f, Z = HeroRunwaySpawnZ, YawDegrees = 180f,
                    InteractionRadiusMeters = 0f,
                    VisualSearchRadiusMeters = 1.5f,
                    PropModelResourcePath = ""
                },
                new HangarSocketDefinition
                {
                    SocketId = "Socket_Hangar_Starfighter",
                    Kind = HangarStationKind.Starfighter,
                    AnchorName = "Anchor_Starfighter",
                    LabelPt = "Plataforma de Naves · Selecionar Nave 3D & Decolar",
                    LabelEn = "Ship Launch Pad · Select 3D Ship & Launch",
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
                    LabelPt = "Forja Espacial · Comprar & Fabricar Módulos da Nave",
                    LabelEn = "Ship Forge · Buy & Craft Vessel Modules",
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
                    LabelPt = "Console Tático · Administrar Itens & Skills da Nave",
                    LabelEn = "Tactical Console · Manage Ship Items & Skills",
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
