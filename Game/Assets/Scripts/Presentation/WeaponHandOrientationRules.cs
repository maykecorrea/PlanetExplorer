using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Rotação local da arma presa ao osso da mão (mixamorig:RightHand/LeftHand, Unity LH).
    /// Mão direita: +Y = punho→dedos, +Z = para dentro da palma, -X = polegar (mão esquerda: +X = polegar).
    /// FBX das armas: pivô na empunhadura, +Y = cabo→ponta / boca do cano.
    /// - Lâminas, cajados e armas de 2 mãos: Euler(0,0,±78) — lâmina sai pelo lado do polegar.
    /// - Armas de fogo (pistolas, pistolas gêmeas, rifles, canhões): os FBX têm o ferrolho/topo em +X e a coronha em -X.
    ///   Com identidade a coronha ficava do lado do polegar = arma de cabeça para baixo na mão (auditoria Blender 15/12,
    ///   Pistol_Fire / Rifle_Fire). Giro de 180° em Y põe o topo no polegar e a coronha descendo pelo mindinho, cano
    ///   ainda ao longo dos dedos (+Y). Na mão esquerda a escala X espelhada + o mesmo giro dá o resultado simétrico.
    /// O visualizador 3D de itens usa outra regra (Item3DViewerOrientationRules) e não passa por aqui.
    /// </summary>
    public static class WeaponHandOrientationRules
    {
        public const float BladeThumbRollDegrees = 78f;
        public const float FirearmYawDegrees = 180f;

        public static Quaternion ResolveHandRotation(bool isFirearm, bool isLeftHand)
        {
            if (isFirearm) return Quaternion.Euler(0f, FirearmYawDegrees, 0f);
            return Quaternion.Euler(0f, 0f, isLeftHand ? -BladeThumbRollDegrees : BladeThumbRollDegrees);
        }

        /// <summary>Lado do polegar no espaço do osso da mão (direita: -X, esquerda: +X).</summary>
        public static Vector3 ThumbSide(bool isLeftHand) => isLeftHand ? Vector3.right : Vector3.left;

        /// <summary>Topo (ferrolho) da arma de fogo no espaço da mão: rotação * escala espelhada (mão esquerda) * (+X do FBX).</summary>
        public static Vector3 FirearmTopInHand(bool isLeftHand)
        {
            Vector3 top = new Vector3(isLeftHand ? -1f : 1f, 0f, 0f);
            return ResolveHandRotation(true, isLeftHand) * top;
        }
    }
}
