using System;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Confere material/textura dos monstros como o jogo monta (prefab cru → ApplyKharDunMonsterTexturesIfUntextured → Attach).
    /// Env PD_MATAUDIT_PATHS (vírgulas, caminhos de Resources) e PD_MATAUDIT_OUT (arquivo). Renderiza um quadro com o material real.
    /// </summary>
    public static class MonsterMaterialAudit
    {
        public static void Run()
        {
            string outF = Environment.GetEnvironmentVariable("PD_MATAUDIT_OUT") ?? "/var/tmp/locomotion_caps/r6/mat/audit.txt";
            string paths = Environment.GetEnvironmentVariable("PD_MATAUDIT_PATHS") ?? "Models/KharDun/monster_besta_crosta";
            var sb = new StringBuilder(); int code = 0;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outF));
                var l = new GameObject("Sun").AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.2f; l.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
                var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
                var rt = new RenderTexture(512, 384, 24); cam.targetTexture = rt; cam.fieldOfView = 35f;
                foreach (var p in paths.Split(','))
                {
                    var prefab = Resources.Load<GameObject>(p.Trim());
                    sb.AppendLine("== " + p + (prefab == null ? " (NÃO ENCONTRADO)" : ""));
                    if (prefab == null) { code = 2; continue; }
                    string ap = AssetDatabase.GetAssetPath(prefab);
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ap))
                        if (o is Texture2D t) sb.AppendLine($"  textura no asset: {t.name} {t.width}x{t.height}");
                        else if (o is Material m0) sb.AppendLine($"  material no asset: {m0.name} shader={m0.shader.name} base={Tex(m0)}");
                    var go = UnityEngine.Object.Instantiate(prefab); go.name = Path.GetFileName(p);
                    Dump(sb, "  cru", go);
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, p.Trim());
                    Dump(sb, "  após ApplyKharDunMonsterTexturesIfUntextured", go);
                    if (KharDunLavaWolfRulesIs(p)) { var w = KharDunLavaWolfAnimator.Attach(go.transform); Dump(sb, "  após Attach (rig)", w != null ? w.gameObject : go); }
                    var b = new Bounds(go.transform.position, Vector3.zero);
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                    cam.transform.position = b.center + new Vector3(b.extents.magnitude * 2.2f, b.extents.magnitude * 0.8f, b.extents.magnitude * 1.2f);
                    cam.transform.LookAt(b.center);
                    cam.Render(); RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(outF), Path.GetFileName(p) + ".png"), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                    UnityEngine.Object.DestroyImmediate(go.transform.root.gameObject);
                }
            }
            catch (Exception ex) { sb.AppendLine("ERRO " + ex); code = 1; }
            File.WriteAllText(outF, sb.ToString());
            Debug.Log("[MatAudit]\n" + sb);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static bool KharDunLavaWolfRulesIs(string p) => p.IndexOf("besta", StringComparison.OrdinalIgnoreCase) >= 0;

        private static string Tex(Material m)
        {
            Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            if (t == null && m.HasProperty("_MainTex")) t = m.GetTexture("_MainTex");
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
            Texture n = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
            return (t != null ? $"{t.name} {t.width}x{t.height}" : "SEM TEXTURA") + $" cor={c}" + (n != null ? $" normal={n.name}" : "");
        }

        private static void Dump(StringBuilder sb, string tag, GameObject go)
        {
            sb.AppendLine(tag + ":");
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    sb.AppendLine($"    {r.GetType().Name} {r.name}: {(m == null ? "null" : m.name + " shader=" + m.shader.name + " base=" + Tex(m))}");
        }
    }
}
