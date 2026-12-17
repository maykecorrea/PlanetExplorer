using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PlanetDiscover.Core.VaelMora;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora.EditorTools
{
    /// <summary>
    /// Mapa da fase 3 com os modelos do Mayke (Drive 06/12/2026, pasta ASSET): FBX otimizados no Blender (LOD0/LOD1, pivô no pé,
    /// metros) em Assets/Art/VaelMora/Map. Este passo cria os materiais URP e os prefabs com LODGroup em
    /// Resources/Models/VaelMora/Map (lidos por <see cref="VaelMoraMapDresser"/>) e nos slots de <see cref="VaelMoraMapPlan.SlotArt"/>.
    /// Batch: -executeMethod PlanetDiscover.Presentation.VaelMora.EditorTools.VaelMoraMapArtSetup.BatchSetupAndCapture
    /// </summary>
    public static class VaelMoraMapArtSetup
    {
        public const string ArtDir = "Assets/Art/VaelMora/Map";
        public const string PieceDir = "Assets/Resources/Models/VaelMora/Map";
        public const string SlotDir = "Assets/Resources/Models/VaelMora";
        public static string CapsDir => System.Environment.GetEnvironmentVariable("VM_MAP_CAPS") ?? "/var/tmp/phase3_assets/caps/map";

        private static readonly HashSet<string> Big = new HashSet<string> { "vm_glass_tree_a", "vm_glass_tree_b", "vm_root_arch_bridge", "vm_marble_bridge", "vm_ruined_building", "vm_slime_castle", "vm_temple_arch", "vm_broken_bridge" };
        private static readonly HashSet<string> Walkable = new HashSet<string> { "vm_root_arch_bridge", "vm_marble_bridge" };

        [MenuItem("Planet Discover/Vael-Mora/Mapa: materiais e prefabs da arte do Mayke")]
        public static void SetupArt()
        {
            AssetDatabase.Refresh();
            var tex = ImportTextures();
            var colors = LoadColors();
            Directory.CreateDirectory(PieceDir);
            var built = new Dictionary<string, string>();
            foreach (var piece in VaelMoraMapPlan.Pieces)
            {
                string fbx = ArtDir + "/Models/" + piece.Id + ".fbx";
                var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (mi == null) { Debug.LogError("[MapArt] sem " + fbx); continue; }
                mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true; mi.isReadable = Walkable.Contains(piece.Id);
                mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false; mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None; mi.meshCompression = ModelImporterMeshCompression.Off; mi.addCollider = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.importNormals = ModelImporterNormals.Calculate; mi.normalSmoothingAngle = 60f; mi.optimizeMeshPolygons = true; mi.optimizeMeshVertices = true;
                mi.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                inst.name = piece.Id;
                Renderer r0 = null, r1 = null;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.EndsWith("_LOD1")) r1 = r; else r0 = r;
                    var sm = r.sharedMaterials;
                    for (int i = 0; i < sm.Length; i++) sm[i] = MaterialFor(piece.Id, sm[i] != null ? Base(sm[i].name) : "", tex, colors);
                    r.sharedMaterials = sm;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    if (r == r1 && !Big.Contains(piece.Id)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                if (r0 != null && r1 != null)
                {
                    var lg = inst.GetComponent<LODGroup>() ?? inst.AddComponent<LODGroup>();
                    float cull = Big.Contains(piece.Id) ? 0.006f : 0.012f;
                    lg.SetLODs(new[] { new LOD(Big.Contains(piece.Id) ? 0.16f : 0.12f, new[] { r0 }), new LOD(cull, new[] { r1 }) });
                    lg.fadeMode = LODFadeMode.None;
                    lg.RecalculateBounds();
                }
                var b = Bounds(inst);
                PrefabUtility.SaveAsPrefabAsset(inst, PieceDir + "/" + piece.Id + ".prefab");
                Object.DestroyImmediate(inst);
                built[piece.Id] = $"{piece.Id}: {b.size.x:0.0}×{b.size.y:0.0}×{b.size.z:0.0} m, pé y={b.min.y:0.00}";
                Debug.Log("[MapArt] " + built[piece.Id]);
            }
            // slots do registro → prefab com o nome do slot (o builder carrega Resources/Models/VaelMora/<slot>)
            foreach (var kv in VaelMoraMapPlan.SlotArt)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(PieceDir + "/" + kv.Value + ".prefab");
                if (src == null) { Debug.LogError("[MapArt] slot sem peça " + kv.Key); continue; }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.name = kv.Key;
                PrefabUtility.SaveAsPrefabAsset(inst, SlotDir + "/" + kv.Key + ".prefab");
                Object.DestroyImmediate(inst);
            }
            AssetDatabase.SaveAssets();
            File.WriteAllLines(Path.Combine(CapsDir, "pieces.txt"), built.Values);
            Debug.Log("[MapArt] prefabs prontos: " + built.Count + " peças, " + VaelMoraMapPlan.SlotArt.Count + " slots");
        }

        private static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        private static Dictionary<string, Texture2D> ImportTextures()
        {
            var d = new Dictionary<string, Texture2D>();
            var dirs = new[] { ArtDir + "/Textures", "Assets/Resources/Textures/VaelMoraMap" };
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", dirs))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                string n = Path.GetFileNameWithoutExtension(p);
                bool normal = n.EndsWith("_normal") || n.EndsWith("_N"), mask = n.EndsWith("_mask");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !(normal || mask);
                ti.mipmapEnabled = true; ti.streamingMipmaps = true; ti.anisoLevel = n.StartsWith("T_Map_Layer") ? 8 : 4;
                ti.maxTextureSize = n.StartsWith("T_Map_") ? 1024 : (n.Contains("debris") || n.Contains("drone") || mask ? 1024 : 2048);
                ti.wrapMode = n.StartsWith("T_Map_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
                d[n] = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return d;
        }

        private struct Col { public Color C; public float Metal, Rough; public Color E; public bool Blend; }

        private static Dictionary<string, Col> LoadColors()
        {
            var d = new Dictionary<string, Col>();
            foreach (var line in File.ReadAllLines(ArtDir + "/Materials/map_mayke_colors.txt"))
            {
                if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                var p = line.Split(';');
                d[p[0] + "|" + p[1]] = new Col { C = new Color(F(p[2]), F(p[3]), F(p[4]), F(p[5])), Metal = F(p[6]), Rough = F(p[7]), E = new Color(F(p[8]), F(p[9]), F(p[10])), Blend = p.Length > 11 && p[11] == "BLEND" };
            }
            return d;
        }

        private static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        private static Material MaterialFor(string piece, string matName, Dictionary<string, Texture2D> tex, Dictionary<string, Col> colors)
        {
            if (colors.TryGetValue(piece + "|" + matName, out var c))
            {
                string safe = Regex.Replace(matName, "[^A-Za-z0-9]+", "");
                return Mat("Map_" + piece + "_" + safe, m =>
                {
                    m.SetColor("_BaseColor", new Color(c.C.r, c.C.g, c.C.b).gamma.WithA(c.C.a)); m.SetFloat("_Metallic", c.Metal); m.SetFloat("_Smoothness", Mathf.Clamp01(1f - c.Rough));
                    if (c.E.maxColorComponent > 0.01f) Emission(m, c.E * (piece == "vm_crystal_mineral" ? 2.2f : 2.6f));
                    if (c.Blend) Transparent(m);
                });
            }
            tex.TryGetValue(piece + "_albedo", out var alb);
            tex.TryGetValue(piece + "_normal", out var nrm);
            tex.TryGetValue(piece + "_mask", out var msk);
            tex.TryGetValue(piece + "_emit", out var emi);
            return Mat("Map_" + piece, m =>
            {
                m.SetTexture("_BaseMap", alb); m.SetColor("_BaseColor", Color.white);
                if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
                if (msk != null) { m.SetTexture("_MetallicGlossMap", msk); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 0.85f); m.SetFloat("_SmoothnessTextureChannel", 0f); }
                else { m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.3f); }
                if (emi != null) Emission(m, piece.StartsWith("vm_glass_tree") ? new Color(1.6f, 1.9f, 2.0f) : new Color(1.4f, 1.6f, 1.4f), emi);
                else if (piece.StartsWith("vm_glass_tree")) Emission(m, new Color(0.18f, 0.42f, 0.46f), alb);
                else if (piece == "vm_slime_castle") Emission(m, new Color(0.35f, 0.32f, 0.5f), alb);
                m.SetFloat("_Cull", 2f);
                if (piece.StartsWith("vm_glass_tree") || piece.Contains("bridge") || piece.Contains("walkway") || piece.Contains("stairs") || piece == "vm_slime_castle") m.SetFloat("_Cull", 0f); // malhas do gerador vêm com faces simples
            });
        }

        private static Color WithA(this Color c, float a) { c.a = a; return c; }

        private static Material Mat(string name, System.Action<Material> cfg)
        {
            string path = ArtDir + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Lit); AssetDatabase.CreateAsset(m, path); }
            cfg(m); m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        private static void Emission(Material m, Color hdr, Texture map = null)
        {
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", hdr); if (map != null) m.SetTexture("_EmissionMap", map);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        private static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        private static string Base(string n) => Regex.Replace(n.Replace(" (Instance)", ""), @"\.\d+$", "");
        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ captura (batch)
        public static void BatchSetupAndCapture()
        {
            int code = 0;
            try { Directory.CreateDirectory(CapsDir); SetupArt(); Capture(); }
            catch (System.Exception e) { Debug.LogError("[MapArt] FALHA: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static void BatchCaptureOnly()
        {
            int code = 0;
            try { Directory.CreateDirectory(CapsDir); Capture(); }
            catch (System.Exception e) { Debug.LogError("[MapArt] FALHA: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        [MenuItem("Planet Discover/Vael-Mora/Mapa: capturas")]
        public static void Capture()
        {
            Directory.CreateDirectory(CapsDir);
            EditorSceneManager.OpenScene(VaelMoraIds.ScenePath, OpenSceneMode.Single);
            var ctrl = Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
            ctrl.PlayArrivalCutscene = false; ctrl.DebugAssumeGenesisCrystal = true;
            ctrl.InitializeRuntime();
            var cam = Camera.main;
            var brain = cam.GetComponent<CinemachineBrain>(); if (brain != null) brain.enabled = false;
            foreach (var v in Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None)) v.enabled = false;
            var hud = Object.FindFirstObjectByType<VaelMoraHud>(); if (hud != null) hud.gameObject.SetActive(false);
            var d = ctrl.MapDresser;
            var log = new List<string>();
            log.Add($"dresser: done={d != null && d.Done} pecas={d?.Instantiated} faltando={d?.MissingPrefabs}");
            if (d != null) log.AddRange(d.Log);
            void Shot(string name, Vector3 pos, Vector3 look, float fov = 55f)
            {
                cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = fov;
                var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(CapsDir, name + ".png"), t.EncodeToPNG()); Object.DestroyImmediate(t); rt.Release();
                log.Add(name);
            }
            Vector3 W(float x, float y, float z) => new Vector3(x, y, z);
            ctrl.RefreshWorldFromProgress();
            VaelMoraMapDresser.ApplyFog(); // o Play reaplica no Update; aqui o controlador acabou de pôr a névoa padrão
            var camData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); if (camData != null) camData.renderPostProcessing = true;
            RenderSettings.fog = false;
            Shot("00_overview", W(250f, 330f, 20f), W(250f, 0f, 270f), 58f);
            RenderSettings.fog = true;
            Shot("01_margem_chegada", W(250f, 4.5f, 46f), W(250f, 3f, 120f), 60f);
            Shot("01b_margem_scanner", W(262f, 3f, 60f), W(272f, 3f, 70f), 55f);
            Shot("02_ponte_sul_portao", W(250f, 6f, 180f), W(250f, 4f, 250f), 58f);
            Shot("03_portao_de_luz", W(232f, 9f, 226f), W(250f, 5f, 252f), 58f);
            Shot("04_bosque_vidro", W(214f, 15f, 238f), W(150f, 3f, 262f), 60f);
            Shot("04b_bosque_trilha_raizes", W(132f, 7f, 206f), W(158f, 4f, 254f), 58f);
            Shot("04c_bosque_drone", W(186f, 5f, 240f), W(160f, 4f, 266f), 55f);
            Shot("04d_trilha_travessia_corredor", W(172f, 1.9f, 256f), W(157f, 2.2f, 255f), 62f);
            Shot("04e_trilha_vao_rampas_alto", W(146f, 6.5f, 258f), W(160f, 1.2f, 252f), 64f);
            Shot("05_ponte_raizes_clareira", W(112f, 16f, 212f), W(98f, 4f, 258f), 60f);
            Shot("06_ruinas", W(288f, 8f, 230f), W(352f, 4f, 256f), 60f);
            Shot("06b_ruinas_pedestal", W(340f, 4f, 222f), W(352f, 2f, 238f), 58f);
            Shot("07_templo_fachada", W(250f, 12f, 360f), W(250f, 6f, 432f), 60f);
            ctrl.Temple.Time.ForceLayer(TimeLayer.Presente); ctrl.ApplyLayerVisuals();
            Shot("07b_templo_interior_presente", W(236f, 3.5f, 412f), W(252f, 2f, 436f), 62f);
            ctrl.Temple.Time.ForceLayer(TimeLayer.Passado); ctrl.ApplyLayerVisuals();
            Shot("07c_templo_interior_passado", W(236f, 3.5f, 412f), W(252f, 2f, 436f), 62f);
            ctrl.Temple.Time.ForceLayer(TimeLayer.Presente); ctrl.ApplyLayerVisuals();
            Shot("08_covil_caminho", W(366f, 6f, 282f), W(406f, 4f, 352f), 58f);
            Shot("09_abismo_castelo", W(372f, 10f, 128f), W(436f, 8f, 80f), 58f);
            Shot("11_clareira_moldura", W(84f, 4.5f, 254f), W(50f, 9f, 263f), 64f);
            Shot("11b_clareira_alto", W(112f, 34f, 262f), W(52f, 4f, 262f), 60f);
            Shot("10_hero_eye_bosque", W(186f, 1.9f, 252f), W(150f, 3f, 256f), 60f);
            if (d != null) foreach (var a in d.Anchors) log.Add($"anchor {a.Key} {a.Value.position}");
            File.WriteAllLines(Path.Combine(CapsDir, "captures.txt"), log);
            File.WriteAllText(Path.Combine(CapsDir, "placeholder_log.txt"), string.Join("\n", ctrl.World.PlaceholderLog.Distinct()));
        }
    }
}
