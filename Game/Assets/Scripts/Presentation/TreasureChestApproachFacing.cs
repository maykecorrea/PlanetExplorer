using System;
using UnityEngine;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Orienta baús do tesouro para o lado de aproximação (o corredor / chão aberto por onde o jogador chega).
    /// A frente visual do modelo (fechadura, tampa que abre, névoa dourada) coincide com <see cref="Vector3.forward"/>
    /// do transform após o yaw: offset 0. A tampa articula na face de trás (Z local negativo).
    /// </summary>
    public static class TreasureChestApproachFacing
    {
        /// <summary>Yaw extra para o eixo "frente" do FBX coincidir com <see cref="Vector3.forward"/>. 0: frente = +Z.</summary>
        public const float ModelFrontYawOffsetDegrees = 0f;

        /// <summary>Yaw padrão da câmera de jogo em Khar-Dûn (olha para NNW).</summary>
        public const float GameplayCameraDefaultYawDegrees = -35f;

        /// <summary>Yaw que aponta a frente do baú para a câmera padrão (a câmera olha para +forward dela).</summary>
        public static float DefaultCameraFacingYawDegrees =>
            Normalize180(GameplayCameraDefaultYawDegrees + 180f);

        /// <summary>
        /// Yaw cardinal (0 / 90 / 180 / -90) que aponta a frente do baú para o lado andável mais aberto
        /// a partir de (gx, gy): o "corredor de chegada" do bolso, medido por corrida reta + largura do corredor.
        /// Se nenhum vizinho é andável, cai no yaw que enfrenta a câmera padrão.
        /// </summary>
        public static float ComputeYawDegrees(bool[,] walkable, int width, int height, int gx, int gy)
        {
            if (walkable == null || width <= 0 || height <= 0)
                return DefaultCameraFacingYawDegrees;

            // dir: North, East, South, West — face yaw 0, 90, 180, -90
            int[] dx = { 0, 1, 0, -1 };
            int[] dy = { -1, 0, 1, 0 };
            float[] faceYaw = { 0f, 90f, 180f, -90f };

            int best = -1;
            int bestScore = int.MinValue;
            for (int i = 0; i < 4; i++)
            {
                if (!IsWalkable(walkable, width, height, gx + dx[i], gy + dy[i]))
                    continue;
                int run = StraightRun(walkable, width, height, gx, gy, dx[i], dy[i]);
                int breadth = CorridorBreadth(walkable, width, height, gx, gy, dx[i], dy[i], run);
                // Corrida reta manda (abertura do bolso); a largura desempata corredores iguais.
                int score = run * 100 + breadth;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            return best < 0 ? DefaultCameraFacingYawDegrees : faceYaw[best];
        }

        /// <summary>Frente mundial do baú para um yaw de socket (já inclui o offset do modelo).</summary>
        public static Vector3 FrontDirection(float socketYawDegrees)
        {
            float yaw = socketYawDegrees + ModelFrontYawOffsetDegrees;
            float r = yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        public static float Normalize180(float yaw)
        {
            yaw %= 360f;
            if (yaw > 180f) yaw -= 360f;
            if (yaw <= -180f) yaw += 360f;
            return yaw;
        }

        public static bool YawMatches(float actual, float expected, float toleranceDegrees = 1f)
        {
            return Mathf.Abs(Mathf.DeltaAngle(actual, expected)) <= toleranceDegrees;
        }

        /// <summary>Aplica só o yaw no chão (preserva pitch/roll locais se houver, na prática zera e aplica Y).</summary>
        public static void ApplyYaw(Transform t, float yawDegrees)
        {
            if (t == null) return;
            t.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
        }

        /// <summary>
        /// Depois que o modelo fechado de cena é adotado pelo socket, a rotação local fica identidade
        /// (ou o offset do FBX) para a frente acompanhar o socket — evita o baú "de costas" se o
        /// prefab de cenário tiver um yaw velho diferente do socket.
        /// </summary>
        public static void AlignModelLocalYawToSocket(Transform model)
        {
            if (model == null) return;
            model.localRotation = Quaternion.Euler(0f, ModelFrontYawOffsetDegrees, 0f);
        }

        /// <summary>Orienta o socket (e o modelo, se houver) para o yaw calculado.</summary>
        public static void Orient(Transform socket, Transform model, float yawDegrees)
        {
            ApplyYaw(socket, yawDegrees);
            if (model != null)
            {
                if (model.parent == socket)
                    AlignModelLocalYawToSocket(model);
                else
                    ApplyYaw(model, yawDegrees + ModelFrontYawOffsetDegrees);
            }
        }

        private static bool IsWalkable(bool[,] walkable, int w, int h, int x, int y)
        {
            return x >= 0 && y >= 0 && x < w && y < h && walkable[x, y];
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
