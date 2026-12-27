using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Calibração 3D oficial de empunhadura para TODAS as 84 armas e escudos do jogo.
    /// Fonte única de verdade: <see cref="WeaponMountMetricsCatalog"/> (medições reais no Blender em espaço local Unity LH).
    /// Corrige pivôs fora do eixo do cabo em 3D (X, Y, Z), mantém compatibilidade com <see cref="ResolveGripCenterLocal"/>
    /// e aplica a correção de 180° na arma de fogo invertida em X (<c>wpn_leg_engenheiro</c>) preservando
    /// <see cref="WeaponHandOrientationRules"/> intacto.
    /// </summary>
    public static class WeaponGripCalibration
    {
        /// <summary>Total de armas e escudos calibrados em 3D no catálogo oficial (84/84).</summary>
        public static int CalibratedCount => WeaponMountMetricsCatalog.WeaponCount;

        /// <summary>Centro 3D do cabo no espaço local do FBX (Unity LH, metros), ou Vector3.zero quando desconhecido.</summary>
        public static Vector3 ResolveGripCenterLocal(string resourcePath)
        {
            if (WeaponMountMetricsCatalog.TryGetWeaponMetrics(resourcePath, out var wm))
                return new Vector3(wm.GripX, wm.GripY, wm.GripZ);
            return Vector3.zero;
        }

        /// <summary>Indica se o FBX da arma de fogo tem o topo/cano em -X (invertido frente às demais 10 armas de fogo).</summary>
        public static bool IsInvertedFirearmX(string resourcePath)
        {
            return WeaponMountMetricsCatalog.TryGetWeaponMetrics(resourcePath, out var wm) && wm.IsInvertedFirearmX;
        }

        /// <summary>
        /// Resolve a rotação local final na mão preservando <see cref="WeaponHandOrientationRules.ResolveHandRotation"/>
        /// para todas as armas padrão e corrigindo apenas a arma invertida em X (<c>wpn_leg_engenheiro</c>).
        /// </summary>
        public static Quaternion ResolveHandGripRotation(string resourcePath, bool isFirearm, bool isLeftHand)
        {
            Quaternion baseRot = WeaponHandOrientationRules.ResolveHandRotation(isFirearm, isLeftHand);
            if (isFirearm && IsInvertedFirearmX(resourcePath))
                return baseRot * Quaternion.Euler(0f, 180f, 0f);
            return baseRot;
        }

        /// <summary>Move a arma (já com escala/rotação locais finais) para que o centro 3D do cabo caia na posição local atual.</summary>
        public static void ApplyGripCenter(Transform inst, string resourcePath)
        {
            if (inst == null) return;
            Vector3 c = ResolveGripCenterLocal(resourcePath);
            if (c == Vector3.zero) return;
            inst.localPosition -= inst.localRotation * Vector3.Scale(inst.localScale, c);
        }
    }
}
