using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Mede a passada REAL dos clips de andar/correr de monstros (Legacy/Generic) e pets, como o calib dos humanoides:
    /// amostra o ciclo (60 amostras/s), acha os "pés" (pontas da hierarquia que tocam o chão) e mede a velocidade
    /// horizontal deles em relação ao osso raiz do esqueleto enquanto estão no chão (mediana). Resultado normalizado
    /// pela altura do bicho (bounds) → MonsterStrideTable (velocidade nativa = norm × altura em jogo).
    /// Saída: $PD_LOCO_OUT/monster_strides.csv
    /// </summary>
    public static class MonsterStrideMeasure
    {
        private static readonly string[] Models =
        {
            "Models/Monsters/monster_abyssal_eye", "Models/Monsters/monster_abyssal_paladin", "Models/Monsters/monster_anu_titan",
            "Models/Monsters/monster_carnivore_plant", "Models/Monsters/monster_crystal_wyvern", "Models/Monsters/monster_eclipse_hollow_knight",
            "Models/Monsters/monster_iron_general", "Models/Monsters/monster_mecha_bee", "Models/Monsters/monster_mecha_flamingo",
            "Models/Monsters/monster_mecha_frog", "Models/Monsters/monster_mecha_raccoon", "Models/Monsters/monster_mechanical_dragon",
            "Models/Monsters/monster_obsidian_hound", "Models/Monsters/monster_photon_scorpion", "Models/Monsters/monster_rift_reaper",
            "Models/Monsters/monster_shadow_inquisitor", "Models/Monsters/monster_shroom_warden", "Models/Monsters/monster_slag_hound",
            "Models/Monsters/monster_venom_stalker", "Models/Monsters/monster_void_beetle",
            "Models/KharDun/boss_colosso_caranguejo_cosmico", "Models/KharDun/boss_colosso_subterraneo",
            "Models/Pets/pet_partoralemao", "Models/Pets/pet_pug",
        };

        public static void Run()
        {
            var sb = new StringBuilder("model,clip,len_s,height_m,feet,stride_speed_mps,norm_per_height,direction_ok,notes\n");
            foreach (var path in Models)
            {
                try { MeasureModel(path, sb); }
                catch (Exception ex) { sb.AppendLine($"{path},ERROR,,,,,,,\"{ex.Message.Replace('"', '\'')}\""); }
            }
            string root = Environment.GetEnvironmentVariable("PD_LOCO_OUT") ?? "/var/tmp/locomotion_caps";
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "monster_strides.csv"), sb.ToString());
            Debug.Log("[MonsterStride]\n" + sb);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void MeasureModel(string resPath, StringBuilder sb)
        {
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) { sb.AppendLine($"{resPath},MISSING,,,,,,,"); return; }
            string assetPath = AssetDatabase.GetAssetPath(prefab);
            var clips = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            var go = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                if (clips.Count == 0) { sb.AppendLine($"{resPath},NO_CLIPS,,,,,,,static mesh / no rig"); return; }
                HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b0);
                float h = Mathf.Max(0.05f, b0.size.y);
                foreach (var clip in clips)
                {
                    string n = clip.name.ToLowerInvariant();
                    bool loco = n.Contains("walk") || n.Contains("run") || n.Contains("move") || n.Contains("lizard_000002") || n.Contains("lizard_000000") || n.Contains("trot");
                    if (!loco) continue;
                    MeasureClip(resPath, go, clip, h, sb);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        private static Transform SkeletonRoot(Transform model)
        {
            Transform best = null; int bestCount = 0;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t == model || t.GetComponent<Renderer>() != null) continue;
                int c = t.GetComponentsInChildren<Transform>(true).Length;
                if (t.parent != null && t.parent != model && t.parent.GetComponent<Renderer>() == null && t.parent.GetComponentsInChildren<Transform>(true).Length >= c && t.parent != model) continue;
                if (c > bestCount) { bestCount = c; best = t; }
            }
            // desce até o primeiro osso que se move (Armature → Hips/Root)
            return best;
        }

        private static void MeasureClip(string resPath, GameObject go, AnimationClip clip, float h, StringBuilder sb)
        {
            var bones = go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && t.GetComponent<Renderer>() == null).ToArray();
            var skel = SkeletonRoot(go.transform);
            int n = Mathf.Max(16, Mathf.RoundToInt(clip.length * 60f));
            var pos = new Vector3[bones.Length, n + 1];
            var refPos = new Vector3[n + 1];
            // osso de referência = o mais alto que se move (quadril/pelvis): o filho do skel com mais descendentes
            Transform pelvis = skel;
            if (skel != null)
            {
                int best = -1;
                foreach (Transform c in skel) { int k = c.GetComponentsInChildren<Transform>(true).Length; if (k > best) { best = k; pelvis = c; } }
            }
            bool wasLegacy = clip.legacy;
            for (int i = 0; i <= n; i++)
            {
                clip.SampleAnimation(go, clip.length * i / n);
                for (int k = 0; k < bones.Length; k++) pos[k, i] = go.transform.InverseTransformPoint(bones[k].position);
                refPos[i] = pelvis != null ? go.transform.InverseTransformPoint(pelvis.position) : Vector3.zero;
            }
            // pés = folhas (sem filhos-osso) cujo ponto mais baixo fica a ≤ 4% da altura do chão da pose
            float globalMin = float.MaxValue;
            for (int k = 0; k < bones.Length; k++) for (int i = 0; i <= n; i++) globalMin = Mathf.Min(globalMin, pos[k, i].y);
            var feet = new List<int>();
            for (int k = 0; k < bones.Length; k++)
            {
                bool leaf = bones[k].Cast<Transform>().All(c => c.GetComponent<Renderer>() != null) || bones[k].childCount == 0;
                if (!leaf) continue;
                float mn = float.MaxValue; for (int i = 0; i <= n; i++) mn = Mathf.Min(mn, pos[k, i].y);
                if (mn <= globalMin + 0.04f * h) feet.Add(k);
            }
            if (feet.Count == 0)
                for (int k = 0; k < bones.Length; k++) { float mn = float.MaxValue; for (int i = 0; i <= n; i++) mn = Mathf.Min(mn, pos[k, i].y); if (mn <= globalMin + 0.04f * h) feet.Add(k); }
            float dt = clip.length / n;
            var speeds = new List<float>(); int backward = 0, forward = 0;
            foreach (int k in feet)
            {
                float mn = float.MaxValue; for (int i = 0; i <= n; i++) mn = Mathf.Min(mn, pos[k, i].y);
                float thr = mn + 0.03f * h;
                for (int i = 1; i <= n; i++)
                {
                    if (pos[k, i].y > thr || pos[k, i - 1].y > thr) continue;
                    Vector3 a = pos[k, i] - refPos[i], b = pos[k, i - 1] - refPos[i - 1];
                    Vector3 d = a - b; d.y = 0f;
                    float v = d.magnitude / dt;
                    if (v < 1e-4f) continue;
                    speeds.Add(v);
                    if (d.z < 0f) backward++; else forward++;
                }
            }
            if (speeds.Count == 0) { sb.AppendLine($"{resPath},{clip.name},{clip.length:F3},{h:F3},{feet.Count},,,,no ground contact found (flyer/hover?)"); return; }
            speeds.Sort();
            float med = speeds[speeds.Count / 2];
            bool dirOk = backward >= forward; // pé apoiado vai para trás em relação ao corpo
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:F3},{3:F3},{4},{5:F3},{6:F4},{7},{8}",
                resPath, clip.name, clip.length, h, feet.Count, med, med / h, dirOk, wasLegacy ? "legacy" : "generic"));
        }
    }
}
