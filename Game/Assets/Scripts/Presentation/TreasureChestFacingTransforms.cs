using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Parte Unity da orientação dos baús (a regra de yaw fica em Core: <see cref="TreasureChestApproachFacing"/>).</summary>
    public static class TreasureChestFacingTransforms
    {
        private const float ModelFrontYawOffsetDegrees = TreasureChestApproachFacing.ModelFrontYawOffsetDegrees;

        /// <summary>
        /// Frente mundial do baú para um yaw de socket (após alinhar o modelo com
        /// <see cref="AlignModelLocalYawToSocket"/> ou <see cref="Orient"/>, a frente visual coincide com +Z do socket).
        /// </summary>
        public static Vector3 FrontDirection(float socketYawDegrees)
        {
            float r = socketYawDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        /// <summary>Aplica só o yaw no chão (preserva pitch/roll locais se houver, na prática zera e aplica Y).</summary>
        public static void ApplyYaw(Transform t, float yawDegrees)
        {
            if (t == null) return;
            t.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
        }

        /// <summary>
        /// Depois que o modelo fechado de cena é adotado pelo socket, a rotação local recebe o offset do FBX
        /// (<see cref="TreasureChestApproachFacing.ModelFrontYawOffsetDegrees"/> = 180°) para alinhar a frente
        /// visual ao +Z do socket — evita o baú "de costas" se o prefab de cenário tiver um yaw diferente do socket.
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

    }
}
