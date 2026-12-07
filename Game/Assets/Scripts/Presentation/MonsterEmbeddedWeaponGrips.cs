using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Armas que vêm dentro do FBX do monstro como malha solta na raiz, sem peso nem pai de osso. No asset, o martelo do
    /// iron_general e a vara do rift_reaper ficam parados ao lado do corpo em todos os clipes. Na importação
    /// (MonsterModelImportPostprocessor.OnPostprocessModel) cada arma vira filha do osso da mão, mantendo a orientação do
    /// asset, e é transladada para que o ponto de pega autorado (no cabo) caia no centro do punho. Daí em diante ela segue
    /// Idle, Idle_Authored, Walk, Attack, Skill, Hit e Death.
    /// Pontos no espaço da raiz do modelo em repouso (Unity = Blender (-x, z, -y); medidos no Blender com weapon_shape.py).
    /// </summary>
    public static class MonsterEmbeddedWeaponGrips
    {
        public struct Grip
        {
            public string ModelId, Weapon, HandBone;
            public bool WeaponHandIsLeft;  // o modelo olha para +Z no Unity; a arma fica no -X = mão esquerda
            public string OtherHandBone;   // mão sem arma (espelho de HandBone), para o MonsterWeaponRig.FindHandBone
            public Vector3 GripRoot;  // ponto do cabo onde a mão fecha (posição original da arma)
            public Vector3 PalmRoot;  // centro do punho (entre a base do polegar e a dos dedos)
        }

        public static readonly Grip[] All =
        {
            // Martelo em pé, cabeça para cima: cabo z 2,41..3,04 no Blender; pega a 0,19 m da ponta do cabo.
            // Mão Bone.016 (+x), punho entre Bone.019 (polegar, sobe) e Bone.021 (dedos, descem).
            new Grip { ModelId = "monster_iron_general", Weapon = "martillo para sp", HandBone = "Bone.016", WeaponHandIsLeft = true, OtherHandBone = "Bone.037",
                       GripRoot = new Vector3(-2.080f, 2.600f, -0.174f), PalmRoot = new Vector3(-1.600f, 1.850f, 0.110f) },
            // Vara em pé (0..1,635 m), pé grosso embaixo e ornamento em cima; pega na haste fina do meio (z 0,80).
            // Mão no fim de Bone.003 (+x), dedos Bone.004/005/006 são filhos.
            new Grip { ModelId = "monster_rift_reaper", Weapon = "vara", HandBone = "Bone.003", WeaponHandIsLeft = true, OtherHandBone = "Bone.040",
                       GripRoot = new Vector3(-2.136f, 0.800f, 0.625f), PalmRoot = new Vector3(-0.050f, 2.400f, 0.550f) },
        };

        public static bool TryGet(string modelId, out Grip grip)
        {
            foreach (var g in All) if (g.ModelId == modelId) { grip = g; return true; }
            grip = default; return false;
        }

        /// <summary>Arma embutida já presa na mão desta hierarquia (o modelo pode estar dentro de um wrapper).</summary>
        public static bool TryFindEmbedded(Transform root, out Grip grip, out Transform weapon)
        {
            foreach (var g in All)
            {
                var hand = root != null ? FindDeep(root, g.HandBone) : null;
                var w = hand != null ? hand.Find(g.Weapon) : null;
                if (w != null) { grip = g; weapon = w; return true; }
            }
            grip = default; weapon = null; return false;
        }

        /// <summary>Mão de um rig "Bone.0xx" com arma embutida: esquerda/direita pela tabela de pegas.</summary>
        public static Transform FindHand(Transform root, bool isLeftHand)
        {
            if (!TryFindEmbedded(root, out var g, out _)) return null;
            return FindDeep(root, isLeftHand == g.WeaponHandIsLeft ? g.HandBone : g.OtherHandBone);
        }

        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
            return null;
        }
    }
}
