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
            { "BarbaraTheBee#5816|Walk@833", 2.1121f }, // Models/Monsters/monster_mecha_bee (B)
            { "Cilindro#396|Walk@1000", 0.5215f }, // Models/Monsters/monster_obsidian_hound (A)
            { "EclipseHollowKnight_Mesh#146272|Walk@1000", 0.3586f }, // Models/Monsters/monster_eclipse_hollow_knight (B)
            { "FernandoTheFlamingo#4658|Walk@833", 2.1570f }, // Models/Monsters/monster_mecha_flamingo (B)
            { "GermanShepherd#4077|Run@542", 3.7521f }, // Models/Pets/pet_partoralemao (A)
            { "GermanShepherd#4077|Walk@1042", 0.8588f }, // Models/Pets/pet_partoralemao (A+B)
            { "GrimtaashLOW#16085|Walk@1000", 0.4689f }, // Models/Monsters/monster_anu_titan (B)
            { "KintanLOW.001#14495|Walk@1000", 0.3112f }, // Models/Monsters/monster_iron_general (A+B)
            { "LOW#21715|Walk@1000", 0.1800f }, // Models/Monsters/monster_void_beetle (B)
            { "Pug#1389|Run@542", 4.2817f }, // Models/Pets/pet_pug (A+B)
            { "Pug#1389|Walk@1042", 1.1083f }, // Models/Pets/pet_pug (A+B)
            { "ShroomWarden_Mesh#7236|Walk@1000", 0.2182f }, // Models/Monsters/monster_shroom_warden (B)
            { "crown_n_horns#2452|Walk@1625", 0.4690f }, // Models/Monsters/monster_abyssal_paladin (A+B)
            { "model#35669|Armature|lizard_000002_Armature@500", 1.3084f }, // Models/KharDun/boss_colosso_caranguejo_cosmico (B)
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
