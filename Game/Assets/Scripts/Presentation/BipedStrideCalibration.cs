using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Correção de passada por rig bípede: a tabela de clips (ClipMotionTable) foi medida no herói; num rig com outra
    /// proporção perna/quadril o retarget Humanoid anda um pouco mais/menos por ciclo. Razão = velocidade amostrada no rig
    /// ÷ (norma da tabela × quadril), por clip. Chave: malha#vértices|clip (mesma ideia do MonsterStrideTable).
    /// GERADO por /var/tmp/locomotion_caps/tools/bake_biped_calib.py a partir do calib.csv da LocomotionFootSlideCapture.
    /// </summary>
    public static class BipedStrideCalibration
    {
        private static readonly Dictionary<string, float> Ratio = new Dictionary<string, float>
        {
            //@@CALIB@@
        };

        public static int Count => Ratio.Count;

        public static string RigSignature(Component c)
        {
            if (c == null) return null;
            foreach (var smr in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || smr.bones == null) continue;
                foreach (var b in smr.bones)
                    if (b != null && (b.name == "Hips" || b.name.EndsWith(":Hips"))) return smr.sharedMesh.name + "#" + smr.sharedMesh.vertexCount;
            }
            return null;
        }

        /// <summary>Fator (≈1) a multiplicar na velocidade nativa do clip neste rig; 1 se não calibrado.</summary>
        public static float Factor(string rigSig, string clipName)
        {
            if (string.IsNullOrEmpty(rigSig) || string.IsNullOrEmpty(clipName)) return 1f;
            return Ratio.TryGetValue(rigSig + "|" + clipName, out float r) ? r : 1f;
        }
    }
}
