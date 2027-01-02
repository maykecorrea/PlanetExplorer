using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Orienta baús do tesouro para o lado de aproximação (o corredor / chão aberto por onde o jogador chega).
    /// O FBX com <c>bakeAxisConversion=1</c> traz o fecho âmbar frontal em -Z local no Unity, então
    /// <see cref="ModelFrontYawOffsetDegrees"/> (180°) gira apenas o modelo filho para alinhar a frente visual
    /// com o +Z (Vector3.forward) do socket. Após esse alinhamento, o yaw do socket representa a frente mundial do baú.
    /// </summary>
    /// <remarks>Lógica pura (assembly Core, sem UnityEngine). Transformações: <c>PlanetDiscover.Presentation.TreasureChestFacingTransforms</c>.</remarks>
    public static class TreasureChestApproachFacing
    {
        /// <summary>
        /// Yaw local extra para alinhar a frente visual do FBX (fecho âmbar em -Z local no Unity com
        /// <c>bakeAxisConversion=1</c>, confirmado em <c>chest_zoom.png</c>) com o +Z (Vector3.forward) do socket.
        /// </summary>
        public const float ModelFrontYawOffsetDegrees = 180f;

        /// <summary>Yaw padrão da câmera de jogo em Khar-Dûn (olha para NNW).</summary>
        public const float GameplayCameraDefaultYawDegrees = -35f;

        /// <summary>Yaw que aponta a frente do baú para a câmera padrão (a câmera olha para +forward dela).</summary>
        public static float DefaultCameraFacingYawDegrees =>
            Normalize180(GameplayCameraDefaultYawDegrees + 180f);

        /// <summary>
        /// Retorna true se a frente do socket (<paramref name="yawDegrees"/>) aponta para o hemisfério visível
        /// da câmera padrão de jogo (produto escalar positivo com o vetor rumo à câmera — sem ficar "de costas").
        /// </summary>
        public static bool IsCameraFacingYaw(float yawDegrees)
        {
            if (float.IsNaN(yawDegrees) || float.IsInfinity(yawDegrees))
                return false;
            double camRad = DefaultCameraFacingYawDegrees * Math.PI / 180.0;
            double rad = yawDegrees * Math.PI / 180.0;
            double dot = Math.Sin(rad) * Math.Sin(camRad) + Math.Cos(rad) * Math.Cos(camRad);
            return dot > 0.01;
        }

        /// <summary>
        /// Yaw cardinal do socket (0 / 90 / 180 / -90) que orienta a frente do baú para um lado andável SEM deixá-lo
        /// invertido/de costas para a câmera padrão do jogo (yaw -35°, olhando para NNW):
        /// - Se houver ao menos um lado andável virado para a câmera (Sul 180° ou Leste 90°), escolhe o que
        ///   melhor enfrenta a câmera (priorizando Sul 180° — frente voltada ao jogador e à câmera — e usando
        ///   corrida reta + largura apenas para desempate).
        /// - Só cai em Norte (0°) ou Oeste (-90°) se todos os lados voltados para a câmera forem parede.
        /// - Se nenhum vizinho for andável, cai no yaw que enfrenta a câmera padrão.
        /// </summary>
        public static float ComputeYawDegrees(bool[,] walkable, int width, int height, int gx, int gy)
        {
            if (walkable == null || width <= 0 || height <= 0
                || walkable.GetLength(0) <= 0 || walkable.GetLength(1) <= 0)
                return DefaultCameraFacingYawDegrees;

            int safeW = Math.Min(width, walkable.GetLength(0));
            int safeH = Math.Min(height, walkable.GetLength(1));

            // dir: North, East, South, West — face yaw 0, 90, 180, -90
            int[] dx = { 0, 1, 0, -1 };
            int[] dy = { -1, 0, 1, 0 };
            float[] faceYaw = { 0f, 90f, 180f, -90f };

            double camRad = DefaultCameraFacingYawDegrees * Math.PI / 180.0;
            double camX = Math.Sin(camRad);
            double camZ = Math.Cos(camRad);

            const double camDotTieEpsilon = 1e-4;
            int bestCamIdx = -1;
            double bestCamDot = double.NegativeInfinity;
            long bestCamOpenScore = long.MinValue;
            int bestAnyIdx = -1;
            long bestAnyScore = long.MinValue;

            for (int i = 0; i < 4; i++)
            {
                if (!IsWalkable(walkable, safeW, safeH, gx + dx[i], gy + dy[i]))
                    continue;
                int run = StraightRun(walkable, safeW, safeH, gx, gy, dx[i], dy[i]);
                int breadth = CorridorBreadth(walkable, safeW, safeH, gx, gy, dx[i], dy[i], run);
                long openScore = (long)run * 100L + breadth;

                if (openScore > bestAnyScore)
                {
                    bestAnyScore = openScore;
                    bestAnyIdx = i;
                }

                // O yaw do socket já aponta a frente visual (Orient aplica ModelFrontYawOffsetDegrees apenas no modelo).
                double rad = faceYaw[i] * Math.PI / 180.0;
                double camDot = Math.Sin(rad) * camX + Math.Cos(rad) * camZ;
                if (camDot > 0.01)
                {
                    // Alinhamento com a câmera manda estritamente sobre openScore (Sul +0,82 vence Leste +0,57
                    // mesmo em corridas enormes), evitando que o baú abra de costas para o jogador.
                    bool betterCam = bestCamIdx < 0
                        || camDot > bestCamDot + camDotTieEpsilon
                        || (Math.Abs(camDot - bestCamDot) <= camDotTieEpsilon && openScore > bestCamOpenScore);
                    if (betterCam)
                    {
                        bestCamDot = camDot;
                        bestCamOpenScore = openScore;
                        bestCamIdx = i;
                    }
                }
            }

            if (bestCamIdx >= 0) return faceYaw[bestCamIdx];
            return bestAnyIdx < 0 ? DefaultCameraFacingYawDegrees : faceYaw[bestAnyIdx];
        }

        public static float Normalize180(float yaw)
        {
            if (float.IsNaN(yaw) || float.IsInfinity(yaw)) return 0f;
            yaw %= 360f;
            if (yaw > 180f) yaw -= 360f;
            if (yaw <= -180f) yaw += 360f;
            return yaw;
        }

        public static bool YawMatches(float actual, float expected, float toleranceDegrees = 1f)
        {
            return Math.Abs(Normalize180(expected - actual)) <= toleranceDegrees; // = Mathf.DeltaAngle (Core sem UnityEngine)
        }

        private static bool IsWalkable(bool[,] walkable, int w, int h, int x, int y)
        {
            int maxW = Math.Min(w, walkable.GetLength(0));
            int maxH = Math.Min(h, walkable.GetLength(1));
            return x >= 0 && y >= 0 && x < maxW && y < maxH && walkable[x, y];
        }

        private static int StraightRun(bool[,] walkable, int w, int h, int gx, int gy, int dx, int dy)
        {
            int n = 0;
            int x = gx + dx, y = gy + dy;
            while (IsWalkable(walkable, w, h, x, y))
            {
                n++;
                x += dx;
                y += dy;
            }
            return n;
        }

        /// <summary>
        /// Soma, ao longo da corrida, quantos tiles andáveis existem na perpendicular (largura do corredor).
        /// Evita preferir uma fresta de 1 tile contra um corredor largo um pouco mais curto.
        /// </summary>
        private static int CorridorBreadth(bool[,] walkable, int w, int h, int gx, int gy, int dx, int dy, int run)
        {
            int px = -dy, py = dx;
            int sum = 0;
            int x = gx + dx, y = gy + dy;
            for (int i = 0; i < run; i++)
            {
                int widthHere = 1;
                if (IsWalkable(walkable, w, h, x + px, y + py)) widthHere++;
                if (IsWalkable(walkable, w, h, x - px, y - py)) widthHere++;
                sum += widthHere;
                x += dx;
                y += dy;
            }
            return sum;
        }
    }
}
