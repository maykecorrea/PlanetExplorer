using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Passada MEDIDA dos clips de andar/correr de monstros, chefe e pets (MonsterStrideMeasure, Unity batch):
    /// velocidade do pé apoiado em relação ao corpo, normalizada pela altura do modelo (bounds). Em jogo:
    /// velocidade nativa do clip = norma × altura atual → playback = velocidade real / nativa (sem patinar).
    /// Chave = assinatura do rig | nome do clip @ duração (ms), para não confundir "Walk" de modelos diferentes.
    /// </summary>
    public static class MonsterStrideTable
    {
        // GERADO por /var/tmp/locomotion_caps/tools/bake_strides.py a partir de monster_strides.csv
        private static readonly Dictionary<string, float> NormPerHeight = new Dictionary<string, float>
        {
            //@@STRIDES@@
            { "Cilindro#396|Walk@1000", 0.5215f }, // Models/Monsters/monster_obsidian_hound
            { "GermanShepherd#4077|Run@542", 3.7521f }, // Models/Pets/pet_partoralemao
            { "GermanShepherd#4077|Walk@1042", 0.8689f }, // Models/Pets/pet_partoralemao
            { "KintanLOW.001#14495|Walk@1000", 0.3180f }, // Models/Monsters/monster_iron_general
            { "Pug#1389|Run@542", 4.6483f }, // Models/Pets/pet_pug
            { "Pug#1389|Walk@1042", 1.0877f }, // Models/Pets/pet_pug
            { "crown_n_horns#2452|Walk@1625", 0.4516f }, // Models/Monsters/monster_abyssal_paladin
        };

        public static string Key(string clipName, float lengthSeconds) =>
            clipName + "@" + Mathf.RoundToInt(lengthSeconds * 1000f).ToString(CultureInfo.InvariantCulture);

        /// <summary>Assinatura do modelo (malha skinned + nº de vértices): vários FBX têm "Walk" de 1,0 s com
        /// passadas diferentes, então a chave precisa saber de qual bicho é.</summary>
        public static string RigSignature(Transform modelRoot)
        {
            if (modelRoot == null) return "";
            var smr = modelRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null || smr.sharedMesh == null) return "";
            return smr.sharedMesh.name + "#" + smr.sharedMesh.vertexCount.ToString(CultureInfo.InvariantCulture);
        }

        public static bool TryGetNormPerHeight(AnimationClip clip, Transform modelRoot, out float norm)
        {
            norm = 0f;
            if (clip == null) return false;
            string k = Key(clip.name, clip.length);
            string sig = RigSignature(modelRoot);
            if (sig.Length > 0 && NormPerHeight.TryGetValue(sig + "|" + k, out norm) && norm > 0f) return true;
            return NormPerHeight.TryGetValue(k, out norm) && norm > 0f; // só existe quando o clip é inequívoco
        }

        /// <summary>Velocidade nativa (m/s a 1,0x) do clip para um bicho desta altura; false = não medido.</summary>
        public static bool TryGetNativeSpeed(AnimationClip clip, Transform modelRoot, float heightMeters, out float speed)
        {
            speed = 0f;
            if (!TryGetNormPerHeight(clip, modelRoot, out float n) || heightMeters <= 0f) return false;
            speed = n * heightMeters;
            return true;
        }

        public static int Count => NormPerHeight.Count;
    }
}
