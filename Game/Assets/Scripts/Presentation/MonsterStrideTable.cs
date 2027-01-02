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
            { "BarbaraTheBee#5816|Walk@833", 2.1951f }, // Models/Monsters/monster_mecha_bee (B+C)
            { "Cilindro#396|Walk@1000", 0.5215f }, // Models/Monsters/monster_obsidian_hound (A)
            { "EclipseHollowKnight_Mesh#146272|Walk@1000", 0.4421f }, // Models/Monsters/monster_eclipse_hollow_knight (mean B=0.359,C=0.526)
            { "FernandoTheFlamingo#4658|Walk@833", 2.1521f }, // Models/Monsters/monster_mecha_flamingo (B+C)
            { "FinnTheFrog#6276|Walk@833", 0.2401f }, // Models/Monsters/monster_mecha_frog (R4 visual x0.25 da heuristica (contact sheet))
            { "GermanShepherd#4077|Run@542", 3.2046f }, // Models/Pets/pet_partoralemao (mean A=3.752,C=2.657)
            { "GermanShepherd#4077|Walk@1042", 0.8832f }, // Models/Pets/pet_partoralemao (A+B+C)
            { "Ghhhhk LOW#14878|Walk@1000", 0.2000f }, // Models/Monsters/monster_shadow_inquisitor (R4 visual x0.25 da heuristica (contact sheet))
            { "GrimtaashLOW#16085|Walk@1000", 0.4689f }, // Models/Monsters/monster_anu_titan (B)
            { "KintanLOW.001#14495|Walk@1000", 0.3112f }, // Models/Monsters/monster_iron_general (A+B)
            { "LOW#21715|Walk@1000", 0.1800f }, // Models/Monsters/monster_void_beetle (B)
            { "MechanicalHydra_Mesh#20214|Walk@1625", 0.1001f }, // Models/Monsters/monster_mechanical_dragon (C; r7: reexportado com Lower/Foot, 20262 → 20214 vértices; Batch C: re-rigged, pendente re-bake MonsterStrideMeasure)
            { "Monnok_LOW#16242|Walk@1000", 0.2000f }, // Models/Monsters/monster_rift_reaper (R4 visual x0.25 da heuristica (contact sheet))
            { "PhotonScorpion_Mesh#6660|Walk@1000", 0.2000f }, // Models/Monsters/monster_photon_scorpion (R4 visual x0.25 da heuristica (contact sheet))
            { "Pug#1389|Run@542", 3.9446f }, // Models/Pets/pet_pug (A+B+C)
            { "Pug#1389|Walk@1042", 1.1157f }, // Models/Pets/pet_pug (A+B+C)
            { "RaeTheRedPanda#4991|Walk@833", 9.2716f }, // Models/Monsters/monster_mecha_raccoon (R4 B+C+D B=9.379,C=9.147,D=9.289)
            { "ShroomWarden_Mesh#7236|Walk@1000", 0.2000f }, // Models/Monsters/monster_shroom_warden (R4 visual x0.25 da heuristica (contact sheet))
            { "crown_n_horns#2452|Walk@1625", 0.4690f }, // Models/Monsters/monster_abyssal_paladin (A+B)
            { "houjix Low#14552|Walk@1000", 0.2000f }, // Models/Monsters/monster_slag_hound (R4 visual x0.25 da heuristica (contact sheet))
            { "model#35669|Armature|lizard_000000_Armature@333", 3.2240f }, // Models/KharDun/boss_colosso_caranguejo_cosmico (C(named feet)) — OBSOLETO: lizard_000000 removido (6 clipes limpos: idle/walk/attack/skill/hit/death), pendente re-bake MonsterStrideMeasure
            { "model#35669|Armature|lizard_000002_Armature@500", 2.8022f }, // Models/KharDun/boss_colosso_caranguejo_cosmico (C(named feet) vs B=1.308) — OBSOLETO: lizard_000002 removido (6 clipes limpos: idle/walk/attack/skill/hit/death), pendente re-bake MonsterStrideMeasure
            { "ngokLOW#14685|Walk@1000", 0.2000f }, // Models/Monsters/monster_venom_stalker (R4 visual x0.25 da heuristica (contact sheet))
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
