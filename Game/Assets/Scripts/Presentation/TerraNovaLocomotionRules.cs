using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Regras puras e determinísticas de locomoção, colisão, recuperação de travamento,
    /// aterramento contínuo e clique-para-andar na superfície de Terra Nova / colônias planetárias.
    /// Paridade 1:1 de velocidade (5,4 m/s corrida · 7,45 m/s sprint · pulo 7,6 m/s) e resposta
    /// com Khar-Dûn e Vael-Mora, sem dependência de UnityEngine para testes determinísticos.
    /// </summary>
    public static class TerraNovaLocomotionRules
    {
        public const float TileScaleMeters = 1.60f;
        public const float HeightStepMeters = 0.45f;
        public const float MinLandSurfaceY = 0.25f;
        public const float WaterSurfaceY = 0.18f;

        // Velocidades canônicas em m/s (idênticas a Khar-Dûn 5.4 m/s / Vael-Mora 5.4..7.6 m/s)
        // DS-215 (pt963u): fonte ÚNICA da velocidade de movimento do herói/party em TODOS os mapas.
        // Referência = Areias de Khar-Dûn (Cenário A, 6,5 m/s; sprint ×1,38). Os valores serializados nas cenas
        // (HeroMoveSpeed 9,5 em B/C, 6,8, 6,6, 6,2...) são sobrescritos por esta constante no Start de cada cena.
        public const float UnifiedHeroMoveSpeedMetersPerSec = 6.50f;
        public const float UnifiedHeroSprintMultiplier = 1.38f;
        public const float RunSpeedMetersPerSec = UnifiedHeroMoveSpeedMetersPerSec;
        public const float SprintSpeedMetersPerSec = UnifiedHeroMoveSpeedMetersPerSec * UnifiedHeroSprintMultiplier; // 8.97 m/s
        public const float WalkSpeedMetersPerSec = 2.40f;
        public const float CrouchSpeedMetersPerSec = 1.90f;
        public const float DodgeSpeedMetersPerSec = 13.50f;
        public const float DodgeDurationSeconds = 0.28f;
        public const float DodgeCooldownSeconds = 0.65f;

        // Física vertical de pulo (idêntica a Khar-Dûn)
        public const float JumpVelocity = 7.60f;
        public const float JumpGravity = 20.50f;

        // Colisão suave com raio corporal (~0.35m) e janela de chunks sem micro-stutter a cada tile
        public const float HeroBodyRadiusTiles = 0.22f;
        public const float ClickMoveStopDistanceTiles = 0.35f;
        public const float ClickMoveStuckTimeoutSeconds = 0.55f;
        public const int SurfaceChunkRebuildTileThreshold = 4;
        public const int MaxWalkableHeightStepDelta = 2;

        public const float AccelRateTilesPerSec2 = 28.0f;
        public const float BrakeDecelRateTilesPerSec2 = 16.0f;
        public const float TurnRateDegreesPerSec = 780.0f;

        /// <summary>
        /// Calcula a velocidade horizontal alvo em m/s respeitando postura (agachado/andar/correr/sprint),
        /// desaceleração na água e o atributo Speed do herói.
        /// </summary>
        public static float ComputeTargetSpeedMetersPerSec(
            bool isCrouching,
            bool isWalking,
            bool isSprinting,
            float waterMult,
            float speedStatMult)
        {
            float baseMetersPerSec = isCrouching
                ? CrouchSpeedMetersPerSec
                : (isWalking
                    ? WalkSpeedMetersPerSec
                    : (isSprinting ? SprintSpeedMetersPerSec : RunSpeedMetersPerSec));
            float safeWater = waterMult > 0.05f ? waterMult : 1.0f;
            float safeStat = speedStatMult > 0.05f ? speedStatMult : 1.0f;
            return baseMetersPerSec * safeWater * safeStat;
        }

        /// <summary>Converte a velocidade alvo (m/s) para unidades de tile/s.</summary>
        public static float ComputeTargetSpeedTilesPerSec(
            bool isCrouching,
            bool isWalking,
            bool isSprinting,
            float waterMult,
            float speedStatMult,
            float tileScale = TileScaleMeters)
        {
            float scale = tileScale > 0.01f ? tileScale : TileScaleMeters;
            return ComputeTargetSpeedMetersPerSec(isCrouching, isWalking, isSprinting, waterMult, speedStatMult) / scale;
        }

        /// <summary>
        /// Calcula a velocidade horizontal efetiva em m/s.
        /// Quando montado (<paramref name="mountSpeedOverrideMetersPerSec"/> &gt; 0,01 m/s),
        /// retorna diretamente a velocidade da montaria (sem distorção por postura a pé ou água,
        /// pois a antigravidade flutua sobre a superfície); caso contrário, delega para
        /// <see cref="ComputeTargetSpeedMetersPerSec"/>.
        /// </summary>
        public static float ComputeEffectiveSpeedMetersPerSec(
            bool isCrouching,
            bool isWalking,
            bool isSprinting,
            float waterMult,
            float speedStatMult,
            float mountSpeedOverrideMetersPerSec)
        {
            if (mountSpeedOverrideMetersPerSec > 0.01f)
                return mountSpeedOverrideMetersPerSec;
            return ComputeTargetSpeedMetersPerSec(isCrouching, isWalking, isSprinting, waterMult, speedStatMult);
        }

        /// <summary>
        /// Converte a velocidade horizontal efetiva (m/s) para unidades de tile/s,
        /// respeitando o override de montaria quando ativo.
        /// </summary>
        public static float ComputeEffectiveSpeedTilesPerSec(
            float tileSizeMeters,
            bool isCrouching,
            bool isWalking,
            bool isSprinting,
            float waterMult,
            float speedStatMult,
            float mountSpeedOverrideMetersPerSec)
        {
            float scale = tileSizeMeters > 0.01f ? tileSizeMeters : TileScaleMeters;
            return ComputeEffectiveSpeedMetersPerSec(
                isCrouching,
                isWalking,
                isSprinting,
                waterMult,
                speedStatMult,
                mountSpeedOverrideMetersPerSec) / scale;
        }

        /// <summary>
        /// Projeta a entrada 2D (WASD / analógico esquerdo) no plano horizontal usando o yaw da câmera
        /// (sem depender do transform atrasado por Lerp da câmera — zero deriva lateral ao girar).
        /// </summary>
        public static bool ComputeCameraRelativeMoveDir(
            float inputX,
            float inputZ,
            float cameraYawDegrees,
            out float dirX,
            out float dirZ)
        {
            float sqr = inputX * inputX + inputZ * inputZ;
            if (sqr < 0.0001f)
            {
                dirX = 0f;
                dirZ = 0f;
                return false;
            }

            float invLen = sqr > 1f ? (1f / (float)Math.Sqrt(sqr)) : 1f;
            float nx = inputX * invLen;
            float nz = inputZ * invLen;

            double rad = cameraYawDegrees * (Math.PI / 180.0);
            float sinY = (float)Math.Sin(rad);
            float cosY = (float)Math.Cos(rad);

            // Unity Y-up left-handed: forward = (sinY, cosY), right = (cosY, -sinY)
            float wx = sinY * nz + cosY * nx;
            float wz = cosY * nz - sinY * nx;
            float wLen = (float)Math.Sqrt(wx * wx + wz * wz);
            if (wLen < 1e-5f)
            {
                dirX = 0f;
                dirZ = 0f;
                return false;
            }

            dirX = wx / wLen;
            dirZ = wz / wLen;
            return true;
        }

        public static float ComputeYawDegrees(float dirX, float dirZ, float fallbackYaw)
        {
            if (dirX * dirX + dirZ * dirZ < 1e-6f)
                return fallbackYaw;
            return (float)(Math.Atan2(dirX, dirZ) * (180.0 / Math.PI));
        }

        public static int RoundTile(float tileCoord)
        {
            return (int)Math.Round(tileCoord, MidpointRounding.AwayFromZero);
        }

        public static float GetTileSurfaceY(WorldGrid3D grid, int tx, int tz)
        {
            if (grid == null) return HeightStepMeters;
            var cell = grid.PeekTile(tx, tz);
            if (cell == null) return HeightStepMeters;
            if (cell.Ground == GroundType.Water || cell.Ground == GroundType.LavaCrust)
                return WaterSurfaceY;
            float h = cell.Height * HeightStepMeters;
            return h < MinLandSurfaceY ? MinLandSurfaceY : h;
        }

        /// <summary>
        /// Amostra a altura contínua (Y em metros) na posição fracionária (tileX, tileZ) por interpolação bilinear
        /// entre os 4 tiles vizinhos caminháveis (ignorando água/lava quando em terra firme para não afundar na margem).
        /// Em platôs planos (toda a Base/Fazenda 33×33 de Terra Nova) retorna exatamente 0,45 m.
        /// </summary>
        public static float SampleSmoothSurfaceY(WorldGrid3D grid, float tileX, float tileZ)
        {
            if (grid == null) return HeightStepMeters;
            int centerX = RoundTile(tileX);
            int centerZ = RoundTile(tileZ);
            float centerY = GetTileSurfaceY(grid, centerX, centerZ);

            int x0 = (int)Math.Floor(tileX);
            int z0 = (int)Math.Floor(tileZ);
            float fx = tileX - x0;
            float fz = tileZ - z0;
            if (fx < 0f) fx = 0f;
            else if (fx > 1f) fx = 1f;
            if (fz < 0f) fz = 0f;
            else if (fz > 1f) fz = 1f;

            float w00 = (1f - fx) * (1f - fz);
            float w10 = fx * (1f - fz);
            float w01 = (1f - fx) * fz;
            float w11 = fx * fz;

            float sumY = 0f;
            float sumW = 0f;
            AccumulateCorner(grid, x0, z0, w00, ref sumY, ref sumW);
            AccumulateCorner(grid, x0 + 1, z0, w10, ref sumY, ref sumW);
            AccumulateCorner(grid, x0, z0 + 1, w01, ref sumY, ref sumW);
            AccumulateCorner(grid, x0 + 1, z0 + 1, w11, ref sumY, ref sumW);

            return sumW > 0.001f ? (sumY / sumW) : centerY;
        }

        private static void AccumulateCorner(WorldGrid3D grid, int tx, int tz, float weight, ref float sumY, ref float sumW)
        {
            if (weight <= 0.0001f) return;
            var cell = grid.PeekTile(tx, tz);
            if (cell == null) return;
            if (cell.Ground == GroundType.Water || cell.Ground == GroundType.LavaCrust)
                return;
            float h = cell.Height * HeightStepMeters;
            if (h < MinLandSurfaceY) h = MinLandSurfaceY;
            sumY += h * weight;
            sumW += weight;
        }

        /// <summary>
        /// Verifica se o ponto (tileX, tileZ) com raio corporal está livre de obstáculos sólidos, água e lava.
        /// </summary>
        public static bool IsFootprintWalkable(
            WorldGrid3D grid,
            float tileX,
            float tileZ,
            float radiusTiles = HeroBodyRadiusTiles)
        {
            if (grid == null) return true;
            if (!grid.IsWalkable(RoundTile(tileX), RoundTile(tileZ)))
                return false;

            if (radiusTiles <= 0.001f)
                return true;

            float r = radiusTiles;
            return grid.IsWalkable(RoundTile(tileX - r), RoundTile(tileZ - r))
                && grid.IsWalkable(RoundTile(tileX + r), RoundTile(tileZ - r))
                && grid.IsWalkable(RoundTile(tileX - r), RoundTile(tileZ + r))
                && grid.IsWalkable(RoundTile(tileX + r), RoundTile(tileZ + r));
        }

        /// <summary>
        /// Valida o passo entre duas posições, checando caminhabilidade do raio corporal e desnível máximo escalável.
        /// </summary>
        public static bool CanStepBetween(
            WorldGrid3D grid,
            float fromTileX,
            float fromTileZ,
            float toTileX,
            float toTileZ,
            float radiusTiles = HeroBodyRadiusTiles)
        {
            if (grid == null) return true;
            if (!IsFootprintWalkable(grid, toTileX, toTileZ, radiusTiles))
                return false;

            var fromCell = grid.PeekTile(RoundTile(fromTileX), RoundTile(fromTileZ));
            var toCell = grid.PeekTile(RoundTile(toTileX), RoundTile(toTileZ));
            if (fromCell != null && toCell != null)
            {
                if (Math.Abs(toCell.Height - fromCell.Height) > MaxWalkableHeightStepDelta)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Recuperação automática de herói preso (ex.: após pouso da Nave-Mãe / construção sobre o herói / save legado):
        /// busca em anéis concêntricos o tile caminhável mais próximo cuja pegada completa seja segura.
        /// </summary>
        public static bool TryFindNearestWalkableTile(
            WorldGrid3D grid,
            float tileX,
            float tileZ,
            out float safeTileX,
            out float safeTileZ,
            int maxSearchRadiusTiles = 14)
        {
            safeTileX = tileX;
            safeTileZ = tileZ;
            if (grid == null) return true;
            if (IsFootprintWalkable(grid, tileX, tileZ))
                return true;

            int baseX = RoundTile(tileX);
            int baseZ = RoundTile(tileZ);
            if (IsFootprintWalkable(grid, baseX, baseZ))
            {
                safeTileX = baseX;
                safeTileZ = baseZ;
                return true;
            }

            float bestDistSq = float.PositiveInfinity;
            bool found = false;
            for (int r = 1; r <= maxSearchRadiusTiles; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dz) != r) continue;
                        int cx = baseX + dx;
                        int cz = baseZ + dz;
                        if (!IsFootprintWalkable(grid, cx, cz)) continue;

                        float ddx = cx - tileX;
                        float ddz = cz - tileZ;
                        float distSq = ddx * ddx + ddz * ddz;
                        if (distSq < bestDistSq)
                        {
                            bestDistSq = distSq;
                            safeTileX = cx;
                            safeTileZ = cz;
                            found = true;
                        }
                    }
                }
                if (found) return true;
            }

            return false;
        }

        /// <summary>
        /// Move o herói no plano XZ com deslizamento suave independente por eixo:
        /// - Se já estiver preso num tile inválido, libera o passo em direção a uma célula válida ou recupera para a mais próxima;
        /// - Tenta passo completo (dx, dz); se bloqueado, desliza em X e/ou Z sem travar em quinas de prédios/água.
        /// </summary>
        public static bool StepMoveWithSlide(
            WorldGrid3D grid,
            float curX,
            float curZ,
            float deltaX,
            float deltaZ,
            out float outX,
            out float outZ,
            out bool blockedX,
            out bool blockedZ,
            float radiusTiles = HeroBodyRadiusTiles)
        {
            outX = curX;
            outZ = curZ;
            blockedX = false;
            blockedZ = false;

            if (grid == null)
            {
                outX = curX + deltaX;
                outZ = curZ + deltaZ;
                return (deltaX * deltaX + deltaZ * deltaZ) > 1e-10f;
            }

            // Recuperação automática caso o herói esteja preso dentro de obstáculo/água
            if (!IsFootprintWalkable(grid, curX, curZ, radiusTiles))
            {
                if (IsFootprintWalkable(grid, curX + deltaX, curZ + deltaZ, radiusTiles))
                {
                    outX = curX + deltaX;
                    outZ = curZ + deltaZ;
                    return true;
                }
                if (TryFindNearestWalkableTile(grid, curX, curZ, out float recX, out float recZ))
                {
                    curX = recX;
                    curZ = recZ;
                    outX = curX;
                    outZ = curZ;
                }
            }

            if (deltaX * deltaX + deltaZ * deltaZ < 1e-10f)
                return false;

            float candX = curX + deltaX;
            float candZ = curZ + deltaZ;
            if (CanStepBetween(grid, curX, curZ, candX, candZ, radiusTiles))
            {
                outX = candX;
                outZ = candZ;
                return true;
            }

            bool tryX = Math.Abs(deltaX) > 1e-5f;
            bool tryZ = Math.Abs(deltaZ) > 1e-5f;
            bool movedAny = false;

            if (tryX)
            {
                if (CanStepBetween(grid, curX, curZ, candX, curZ, radiusTiles))
                {
                    outX = candX;
                    movedAny = true;
                }
                else
                {
                    blockedX = true;
                }
            }

            if (tryZ)
            {
                if (CanStepBetween(grid, outX, curZ, outX, candZ, radiusTiles))
                {
                    outZ = candZ;
                    movedAny = true;
                }
                else
                {
                    blockedZ = true;
                }
            }

            return movedAny;
        }

        /// <summary>
        /// Determina quando a janela de blocos/estruturas do terreno deve ser reconstruída ao andar,
        /// evitando reconstruções completas (ClearDynamicObjects + re-equipamento) a cada 1 tile cruzado!
        /// </summary>
        public static bool ShouldRebuildChunkWindow(
            int lastCenterX,
            int lastCenterZ,
            int currentTileX,
            int currentTileZ,
            int thresholdTiles = SurfaceChunkRebuildTileThreshold)
        {
            int thresh = thresholdTiles < 1 ? 1 : thresholdTiles;
            return Math.Abs(currentTileX - lastCenterX) >= thresh
                || Math.Abs(currentTileZ - lastCenterZ) >= thresh;
        }
    }
}
