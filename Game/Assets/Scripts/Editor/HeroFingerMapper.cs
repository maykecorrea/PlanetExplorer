using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Mapeia as 30 falanges (Thumb/Index/Middle/Ring/Little × Proximal/Intermediate/Distal × 2 mãos) no Avatar Humanoid dos
    /// protagonistas. O auto-mapper do Unity ignora os dedos do esqueleto Mixamo com 4 juntas por dedo (a 4ª é só ponta), então
    /// Hero_Male_Base/Hero_Female_Base ficavam sem dedos: nenhum clip animava a mão do herói e o "punho" procedural não fazia efeito.
    /// Hero_TPose_Avatar (fonte dos clips Mixamo) já mapeia os 30.
    /// </summary>
    public static class HeroFingerMapper
    {
        public static readonly string[] HeroModelPaths =
        {
            "Assets/Resources/Models/Characters/Hero_Male_Base.fbx",
            "Assets/Resources/Models/Characters/Hero_Female_Base.fbx",
        };

        /// <summary>(nome Humanoid, osso Mixamo) das 30 falanges.</summary>
        public static List<(string Human, string Bone)> FingerPairs()
        {
            var r = new List<(string, string)>();
            string[] sides = { "Left", "Right" };
            string[] human = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] mixamo = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            string[] stage = { "Proximal", "Intermediate", "Distal" };
            foreach (var s in sides)
                for (int f = 0; f < 5; f++)
                    for (int k = 0; k < 3; k++)
                        r.Add(($"{s} {human[f]} {stage[k]}", $"mixamorig:{s}Hand{mixamo[f]}{k + 1}"));
            return r;
        }

        /// <summary>Acrescenta as falanges que faltam (só se o osso existe no esqueleto). Retorna true se alterou a descrição.</summary>
        public static bool EnsureFingersMapped(ModelImporter imp)
        {
            if (imp == null) return false;
            var hd = imp.humanDescription;
            if (hd.human == null || hd.human.Length == 0 || hd.skeleton == null || hd.skeleton.Length == 0) return false;
            var skel = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in hd.skeleton) skel.Add(s.name);
            var have = new HashSet<string>(StringComparer.Ordinal);
            foreach (var h in hd.human) have.Add(h.humanName);
            var list = new List<HumanBone>(hd.human);
            bool changed = false;
            foreach (var (human, bone) in FingerPairs())
            {
                if (have.Contains(human) || !skel.Contains(bone)) continue;
                list.Add(new HumanBone { humanName = human, boneName = bone, limit = new HumanLimit { useDefaultValues = true } });
                changed = true;
            }
            if (changed) { hd.human = list.ToArray(); imp.humanDescription = hd; }
            return changed;
        }

        /// <summary>Todos os personagens Humanoid Mixamo jogáveis: protagonistas + Classes + Lendários.</summary>
        public static List<string> AllCharacterModelPaths()
        {
            var l = new List<string>(HeroModelPaths);
            foreach (var dir in new[] { "Assets/Resources/Models/Characters/Classes", "Assets/Resources/Models/Characters/Legendaries" })
                if (System.IO.Directory.Exists(dir))
                    foreach (var f in System.IO.Directory.GetFiles(dir, "*.fbx")) l.Add(f.Replace("\\", "/"));
            return l;
        }

        [MenuItem("Planet Discover/Map Hero Fingers (Humanoid, 30 bones)")]
        public static void MapAll()
        {
            foreach (var p in AllCharacterModelPaths())
            {
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null) continue;
                if (EnsureFingersMapped(imp)) { imp.SaveAndReimport(); Debug.Log("[HeroFingerMapper] dedos mapeados em " + p); }
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Batchmode: -executeMethod PlanetDiscover.Editor.HeroFingerMapper.MapAllAndExit</summary>
        public static void MapAllAndExit()
        {
            MapAll();
            foreach (var p in AllCharacterModelPaths())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var go = UnityEngine.Object.Instantiate(prefab);
                var anim = go.GetComponentInChildren<Animator>();
                int n = 0;
                if (anim != null && anim.avatar != null && anim.avatar.isHuman)
                    for (int b = (int)HumanBodyBones.LeftThumbProximal; b <= (int)HumanBodyBones.RightLittleDistal; b++)
                        if (anim.GetBoneTransform((HumanBodyBones)b) != null) n++;
                Debug.Log($"[HeroFingerMapper] RESULT {p} human={(anim != null && anim.avatar != null && anim.avatar.isHuman)} fingerBonesMapped={n}/30");
                UnityEngine.Object.DestroyImmediate(go);
            }
            EditorApplication.Exit(0);
        }
    }
}
