using System.IO;
using System.Linq;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// DS-15 r7: Colosso Subterrâneo — captura iluminada na cena real (Cenário C, socket do boss) do FBX antes do rig
    /// (env PD_COLOSSO_PRE = caminho em Resources) e do FBX rigado, cru e com o caminho de material do jogo
    /// (KharDunMonsterVisuals). Saída: PD_COLOSSO_OUT/{pre,rig}_{raw,game}.png + mesh.txt (UV/cores/materiais).
    /// </summary>
    public static class ColossoVisualCapture
    {
        public static void Run()
        {
            string outDir = System.Environment.GetEnvironmentVariable("PD_COLOSSO_OUT") ?? "/var/tmp/locomotion_caps/r7/colosso/vis";
            string prePath = System.Environment.GetEnvironmentVariable("PD_COLOSSO_PRE") ?? "Models/KharDun/R7Pre/boss_colosso_subterraneo";
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            int code = 0;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioC.unity", OpenSceneMode.Single);
                var socket = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .FirstOrDefault(t => t.name == "Socket_Boss_ColossoSubterraneo");
                Vector3 pos = socket != null ? socket.position : Vector3.zero;
                Quaternion rot = socket != null ? Quaternion.Euler(0f, socket.eulerAngles.y, 0f) : Quaternion.identity;
                log.AppendLine($"socket {(socket != null ? socket.name : "NÃO ACHADO")} pos {pos} yaw {rot.eulerAngles.y:F0}");
                // tira o que estiver montado no socket (o boss da arena é o caranguejo) para não tapar a câmera
                if (socket != null) for (int i = socket.childCount - 1; i >= 0; i--) socket.GetChild(i).gameObject.SetActive(false);

                var cam = new GameObject("R7_ColossoCam").AddComponent<Camera>();
                cam.fieldOfView = 35f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f;
                var rt = new RenderTexture(720, 720, 24); cam.targetTexture = rt;

                foreach (var (tag, path) in new[] { ("pre", prePath), ("rig", "Models/KharDun/boss_colosso_subterraneo") })
                {
                    var prefab = Resources.Load<GameObject>(path);
                    if (prefab == null) { log.AppendLine($"{tag}: prefab não encontrado em {path}"); code = 3; continue; }
                    foreach (bool game in new[] { false, true })
                    {
                        var go = Object.Instantiate(prefab, pos, rot);
                        go.name = "boss_colosso_subterraneo";
                        if (game) KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, "Models/KharDun/boss_colosso_subterraneo");
                        var rends = go.GetComponentsInChildren<Renderer>(true);
                        var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                        foreach (var r in rends)
                        {
                            Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                            var mat = r.sharedMaterial;
                            string tex = mat == null ? "-" : mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null ? mat.GetTexture("_BaseMap").name
                                : mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null ? mat.GetTexture("_MainTex").name : "SEM TEXTURA";
                            log.AppendLine($"{tag} {(game ? "game" : "raw")}: {r.GetType().Name} {r.name} verts {m?.vertexCount} uv0 {m?.uv.Length} uv1 {m?.uv2.Length} colors {m?.colors.Length} normals {m?.normals.Length} submesh {m?.subMeshCount} " +
                                $"mat {(mat != null ? mat.name : "-")} shader {(mat != null ? mat.shader.name : "-")} base {tex} uvBounds {UvBounds(m)} size {b.size}");
                        }
                        Vector3 c = b.center; float h = Mathf.Max(b.size.y, 1f);
                        Vector3 fwd = rot * Vector3.forward;
                        cam.transform.position = c + (fwd * 2.2f + rot * Vector3.right * 1.1f) * h + Vector3.up * h * 0.25f;
                        cam.transform.LookAt(c);
                        cam.Render();
                        RenderTexture.active = rt;
                        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(outDir, $"{tag}_{(game ? "game" : "raw")}.png"), t.EncodeToPNG());
                        Object.DestroyImmediate(t); Object.DestroyImmediate(go);
                    }
                }
            }
            catch (System.Exception ex) { log.AppendLine("ERRO " + ex); code = 2; }
            File.WriteAllText(Path.Combine(outDir, "mesh.txt"), log.ToString());
            Debug.Log("[R7Colosso]\n" + log);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static string UvBounds(Mesh m)
        {
            if (m == null || m.uv.Length == 0) return "-";
            var uv = m.uv; Vector2 mn = uv[0], mx = uv[0];
            foreach (var u in uv) { mn = Vector2.Min(mn, u); mx = Vector2.Max(mx, u); }
            return $"{mn}..{mx}";
        }
    }
}
