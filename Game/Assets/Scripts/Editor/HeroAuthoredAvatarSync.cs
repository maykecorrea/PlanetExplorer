using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    // Idles autorados: o esqueleto da T-pose de referência no .meta (copiado do Kael, quadril a 0,98 m) passa a ter as
    // medidas do PRÓPRIO modelo. Sem isso o Unity normalizava a altura do corpo pela proporção do Kael e quem tem quadril
    // mais baixo descia (paladina 12 cm; a quebradora, com o mesmo quadril do Kael, dava 0).
    // Mantém o mapeamento humano e as rotações de repouso do .meta; troca só as posições dos ossos mixamorig pelas do
    // avatar do modelo (convertidas pela escala do nó Armature, de cm locais para metros).
    // Uso (batch): -executeMethod PlanetDiscover.Editor.HeroAuthoredAvatarSync.Run  (HAS_OUT=<arquivo de log>)
    public static class HeroAuthoredAvatarSync
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("Idle_Authored_ t:Model", new[] { "Assets/Resources/Animations/Hero" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!HeroModelAndAnimationImporter.IsAuthoredIdle(path)) continue;
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                var src = imp.sourceAvatar;
                if (imp.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || src == null || !src.isHuman) { sb.AppendLine($"SKIP {path} setup={imp.avatarSetup} src={(src ? src.name : "null")}"); continue; }
                var model = new Dictionary<string, SkeletonBone>();
                Vector3 armScale = Vector3.one; Quaternion armRot = Quaternion.identity; Vector3 armPos = Vector3.zero;
                foreach (var b in src.humanDescription.skeleton)
                {
                    model[b.name] = b;
                    if (b.name == "Armature") { armScale = b.scale; armRot = b.rotation; armPos = b.position; }
                }
                var hd = imp.humanDescription; var sk = hd.skeleton; int changed = 0, missing = 0; float hips0 = float.NaN, hips1 = float.NaN;
                for (int i = 0; i < sk.Length; i++)
                {
                    if (!sk[i].name.StartsWith("mixamorig:")) continue;
                    if (!model.TryGetValue(sk[i].name, out var mb)) { missing++; continue; }
                    Vector3 p = Vector3.Scale(mb.position, armScale);
                    if (sk[i].name == "mixamorig:Hips") { hips0 = sk[i].position.y; p = armPos + armRot * p; hips1 = p.y; }
                    sk[i].position = p; changed++;
                }
                hd.skeleton = sk; imp.humanDescription = hd;
                imp.SaveAndReimport();
                sb.AppendLine($"SYNC {path} src={AssetDatabase.GetAssetPath(src)} armScale={armScale.x:F6} bones={changed} missing={missing} hipsY {hips0:F4} -> {hips1:F4}");
            }
            string outp = System.Environment.GetEnvironmentVariable("HAS_OUT");
            if (!string.IsNullOrEmpty(outp)) File.WriteAllText(outp, sb.ToString()); else Debug.Log(sb.ToString());
        }
    }
}
