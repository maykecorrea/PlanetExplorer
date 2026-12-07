using System.Collections.Generic;
using System.IO;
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
    /// Arena do boss final de Vael-Mora com a arte do Mayke (nicho com arco + cristal, limpos no Blender; piso = floor_circle,
    /// teto = sky_ceiling). FBX/texturas em Assets/Art/VaelMora/Arena; este passo cria os materiais URP (cores do Mayke) e os
    /// prefabs com LOD nos slots Resources/Models/VaelMora/arena_* (lidos por VaelMoraWorldBuilder.BuildGuardianArena).
    /// Batch: -executeMethod PlanetDiscover.Presentation.VaelMora.EditorTools.VaelMoraArenaArtSetup.BatchSetupAndCapture
    /// </summary>
    public static class VaelMoraArenaArtSetup
    {
        public const string ArtDir = "Assets/Art/VaelMora/Arena";
        public const string PrefabDir = "Assets/Resources/Models/VaelMora";
        public static string CapsDir = "/var/tmp/phase3_assets/caps/arena";

        private static readonly Dictionary<string, string> PieceSlot = new Dictionary<string, string>
        {
            { "arena_nicho_arco", "arena_nicho_arco" }, { "arena_passagem_arco", "arena_passagem_arco" }, { "arena_cristal", "arena_cristal" },
            { "arena_pilar_cristal", "arena_pilar_cristal" }, { "arena_piso_circulo", "arena_piso_circulo" }, { "arena_ceu_cosmico", "arena_ceu_cosmico" }, { "arena_raios_luz", "arena_raios_luz" },
            { "arena_vestibulo", "arena_vestibulo" },
        };

        [MenuItem("Planet Discover/Vael-Mora/Arena: materiais e prefabs da arte do Mayke")]
        public static void SetupArt()
        {
            AssetDatabase.Refresh();
            var tex = new Dictionary<string, Texture2D>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtDir + "/Textures" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                bool ch = false;
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; ch = true; }
                if (!ti.streamingMipmaps) { ti.streamingMipmaps = true; ch = true; }
                int max = p.Contains("Sky") ? 4096 : 2048; if (ti.maxTextureSize != max) { ti.maxTextureSize = max; ch = true; }
                var wrap = p.Contains("FloorCircle") || p.Contains("FloorMandala") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; if (ti.wrapMode != wrap) { ti.wrapMode = wrap; ch = true; }
                if (ti.anisoLevel != 8) { ti.anisoLevel = 8; ch = true; }
                if (p.EndsWith("T_Arena_FloorMandala.png") && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ch = true; }
                if (ch) ti.SaveAndReimport();
                tex[Path.GetFileNameWithoutExtension(p)] = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            var mats = BuildMaterials(tex);
            Directory.CreateDirectory(PrefabDir);
            foreach (var kv in PieceSlot)
            {
                string fbx = ArtDir + "/Models/" + kv.Key + ".fbx";
                var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (mi == null) { Debug.LogError("[ArenaArt] sem " + fbx); continue; }
                mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true; mi.isReadable = true;
                mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false; mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None; mi.meshCompression = ModelImporterMeshCompression.Off; mi.addCollider = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.importNormals = ModelImporterNormals.Import;
                mi.SaveAndReimport();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
                    if (o is Material m && mats.TryGetValue(Base(m.name), out var mine)) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mine);
                mi.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                inst.name = kv.Value;
                Renderer r0 = null, r1 = null;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.EndsWith("_LOD1")) { r1 = r; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } else r0 = r;
                    var sm = r.sharedMaterials;
                    for (int i = 0; i < sm.Length; i++) if (sm[i] != null && mats.TryGetValue(Base(sm[i].name), out var mm)) sm[i] = mm;
                    r.sharedMaterials = sm;
                    if (kv.Key == "arena_ceu_cosmico" || kv.Key == "arena_raios_luz") { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
                }
                if (r0 != null && r1 != null)
                {
                    var lg = inst.GetComponent<LODGroup>() ?? inst.AddComponent<LODGroup>(); // o import do FBX já cria o LODGroup (_LOD0/_LOD1)
                    lg.SetLODs(new[] { new LOD(0.18f, new[] { r0 }), new LOD(0.01f, new[] { r1 }) });
                    lg.RecalculateBounds();
                }
                if (kv.Key == "arena_piso_circulo") AddFloorOverlay(inst, mats["Arena_FloorOverlay"]);
                PrefabUtility.SaveAsPrefabAsset(inst, PrefabDir + "/" + kv.Value + ".prefab");
                Object.DestroyImmediate(inst);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[ArenaArt] prefabs prontos: " + string.Join(", ", PieceSlot.Values));
        }

        /// <summary>Mandala do Mayke (floor_circle) projetada no piso todo: anel plano r 13–38,5 m logo acima das lajes, UV planar
        /// (r 812 px da imagem = 37 m). Transparente (só as linhas), emissão endereçável pela paleta do rig.</summary>
        private static void AddFloorOverlay(GameObject floor, Material mat)
        {
            const float r0 = 13.05f, r1 = 40.9f, y = 0.05f, half = 37f * 1024f / 812f; const int seg = 256;
            var v = new Vector3[seg * 2]; var uv = new Vector2[seg * 2]; var nrm = new Vector3[seg * 2]; var tri = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg; var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v[i * 2] = d * r0 + Vector3.up * y; v[i * 2 + 1] = d * r1 + Vector3.up * y;
                for (int k = 0; k < 2; k++) { var p = v[i * 2 + k]; uv[i * 2 + k] = new Vector2(0.5f + p.x / (2f * half), 0.5f + p.z / (2f * half)); nrm[i * 2 + k] = Vector3.up; }
                int j = (i + 1) % seg, t = i * 6;
                tri[t] = i * 2; tri[t + 1] = i * 2 + 1; tri[t + 2] = j * 2; tri[t + 3] = i * 2 + 1; tri[t + 4] = j * 2 + 1; tri[t + 5] = j * 2; // face para cima
            }
            string mp = ArtDir + "/Models/ArenaFloorMandalaOverlay.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
            if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, mp); }
            mesh.Clear(); mesh.name = "ArenaFloorMandalaOverlay"; mesh.vertices = v; mesh.normals = nrm; mesh.uv = uv; mesh.triangles = tri;
            var tg = new Vector4[v.Length]; for (int q = 0; q < tg.Length; q++) tg[q] = new Vector4(1f, 0f, 0f, 1f); mesh.tangents = tg; mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
            var go = new GameObject("ArenaFloorMandalaOverlay"); go.transform.SetParent(floor.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static string Base(string n) => Regex.Replace(n.Replace(" (Instance)", ""), @"\.\d+$", "");

        private static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        private static Material Mat(string name, System.Action<Material> cfg, Shader sh = null)
        {
            string path = ArtDir + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh ?? Lit); AssetDatabase.CreateAsset(m, path); }
            else if (sh != null && m.shader != sh) m.shader = sh;
            cfg(m); EditorUtility.SetDirty(m);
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
            m.SetShaderPassEnabled("DepthOnly", false);
        }

        private static Dictionary<string, Material> BuildMaterials(Dictionary<string, Texture2D> tex)
        {
            var d = new Dictionary<string, Material>();
            Texture2D T(string n) => tex.TryGetValue("T_Arena_" + n, out var t) ? t : null;
            // cores originais do Mayke (gltf, linear) → materiais URP
            foreach (var line in File.ReadAllLines(ArtDir + "/Materials/arena_mayke_colors.txt"))
            {
                if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                var p = line.Split(';'); string name = Base(p[0]);
                if (d.ContainsKey(name)) continue;
                var lin = new Color(F(p[1]), F(p[2]), F(p[3]), 1f); var c = lin.gamma; float metal = F(p[4]), rough = F(p[5]); string kind = p[6];
                d[name] = Mat(name, m =>
                {
                    m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", Mathf.Clamp01(1f - rough));
                    if (kind == "stone") { m.SetTexture("_BaseMap", T("Stone")); m.SetColor("_BaseColor", (lin * 2.2f).gamma); m.SetTextureScale("_BaseMap", Vector2.one); }
                    else m.SetColor("_BaseColor", c);
                    if (kind == "crystal")
                    {
                        Transparent(m); m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.82f)); m.SetFloat("_Smoothness", 0.72f);
                        var e = lin * 1.4f; if (e.maxColorComponent > 0.55f) e *= 0.55f / e.maxColorComponent; Emission(m, e + new Color(0.02f, 0.01f, 0.05f)); // facetas claras não estouram
                    }
                });
            }
            // piso/teto/runas a partir das imagens do Mayke
            d["Hub_FloorStone"] = Mat("Arena_FloorStone", m => { m.SetTexture("_BaseMap", T("FloorStone")); m.SetColor("_BaseColor", new Color(0.46f, 0.48f, 0.58f)); m.SetFloat("_Smoothness", 0.38f); m.SetFloat("_Metallic", 0f); });
            d["Hub_FloorCircle"] = Mat("Arena_FloorCircle", m => { m.SetTexture("_BaseMap", T("FloorCircle")); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.7f); m.SetFloat("_Metallic", 0.15f); Emission(m, new Color(1.8f, 1.8f, 2.1f), T("FloorCircle_Emit")); });
            d["Hub_Runes"] = Mat("Arena_Runes", m => { m.SetTexture("_BaseMap", T("Runes")); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.6f); Emission(m, new Color(2.6f, 2.8f, 3.4f), T("Runes_Emit")); });
            d["Hub_Bronze"] = Mat("Arena_Bronze", m => { m.SetColor("_BaseColor", new Color(0.55f, 0.38f, 0.24f)); m.SetFloat("_Metallic", 0.9f); m.SetFloat("_Smoothness", 0.62f); });
            d["Hub_Stone"] = Mat("Arena_Stone", m => { m.SetTexture("_BaseMap", T("Stone")); m.SetColor("_BaseColor", new Color(0.42f, 0.44f, 0.52f)); m.SetFloat("_Smoothness", 0.35f); });
            d["Hub_Sky"] = Mat("Arena_Sky", m => { m.SetTexture("_BaseMap", T("Sky")); m.SetColor("_BaseColor", new Color(1.15f, 1.15f, 1.2f)); }, Shader.Find("Universal Render Pipeline/Unlit"));
            d["Arena_FloorOverlay"] = Mat("Arena_FloorOverlay", m =>
            {
                Transparent(m); m.SetTexture("_BaseMap", T("FloorMandala")); m.SetColor("_BaseColor", Color.white);
                m.SetColor("_BaseColor", new Color(0.72f, 0.72f, 0.8f, 1f)); m.SetFloat("_Smoothness", 0.3f); m.SetFloat("_Metallic", 0.1f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 20;
                Emission(m, new Color(0.95f, 0.9f, 1.2f), T("FloorMandala_Emit"));
            });
            d["Arena_GodRay"] = Mat("Arena_GodRay", m =>
            {
                m.SetTexture("_BaseMap", T("RayGradient")); m.SetColor("_BaseColor", new Color(0.3f, 0.33f, 0.48f, 1f));
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            }, Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.SaveAssets();
            return d;
        }

        private static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ captura + verificação (batch)
        public static void BatchSetupAndCapture()
        {
            int code = 0;
            try { SetupArt(); CaptureArena(); }
            catch (System.Exception e) { Debug.LogError("[ArenaArt] FALHA: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static void CaptureArena()
        {
            Directory.CreateDirectory(CapsDir);
            EditorSceneManager.OpenScene(VaelMoraIds.ScenePath, OpenSceneMode.Single);
            var ctrl = Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
            ctrl.PlayArrivalCutscene = false; ctrl.DebugAssumeGenesisCrystal = true;
            ctrl.InitializeRuntime();
            var cam = Camera.main;
            var brain = cam.GetComponent<CinemachineBrain>(); if (brain != null) brain.enabled = false;
            foreach (var v in Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None)) v.enabled = false;
            var w = ctrl.World;
            w.GuardianArenaRoot.gameObject.SetActive(true);
            ctrl.DebugArenaAtmosphere(true);
            var rep = new StringBuilder("[ArenaArt] relatório\n");
            var niche = Resources.Load<GameObject>("Models/VaelMora/arena_nicho_arco");
            if (niche != null) foreach (var mf in niche.GetComponentsInChildren<MeshFilter>(true)) rep.AppendLine($"bounds {mf.name} {mf.sharedMesh.bounds.min:F3} {mf.sharedMesh.bounds.max:F3} tris={mf.sharedMesh.triangles.Length / 3}");
            rep.AppendLine("art=" + VaelMoraWorldBuilder.ArenaArtActive);
            var c = w.GuardianArenaCenter;
            Physics.SyncTransforms();
            float R = VaelMoraWorldBuilder.ArenaWallRadius;
            foreach (var p in new[] { Vector3.zero, new Vector3(0, 0, -5), new Vector3(15, 0, 0), new Vector3(-26, 0, 8), new Vector3(0, 0, -R + 1.5f), VaelMoraWorldBuilder.ArenaGateLocal, new Vector3(0, 0, -R - 1.2f), VaelMoraWorldBuilder.ArenaCheckpointLocal })
            {
                bool hit = Physics.Raycast(c + p + Vector3.up * 1.2f, Vector3.down, out var h, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                rep.AppendLine($"chão {p} → {(hit ? h.point.y.ToString("F2") + " " + h.collider.name : "SEM CHÃO")}");
            }
            foreach (var ang in new[] { 0f, 45f, 95f, 135f, 225f, 270f, 180f })
            {
                var p = c + Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, R - 0.4f);
                rep.AppendLine($"parede {ang}° r={R - 0.4f} bloqueia={Physics.CheckCapsule(p + Vector3.up * 0.9f, p + Vector3.up * 1.7f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)}");
            }
            var gate = c + VaelMoraWorldBuilder.ArenaGateLocal;
            ctrl.DebugSealArena(true); Physics.SyncTransforms();
            rep.AppendLine("barreira selada bloqueia=" + Physics.CheckCapsule(gate + Vector3.up * 0.9f, gate + Vector3.up * 1.7f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            ctrl.DebugSealArena(false); Physics.SyncTransforms();
            rep.AppendLine("barreira aberta bloqueia=" + Physics.CheckCapsule(gate + Vector3.up * 0.9f, gate + Vector3.up * 1.7f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            rep.AppendLine($"boss spawn {VaelMoraWorldBuilder.BossSpawnWorld} yaw {VaelMoraWorldBuilder.BossSpawnYaw}");
            var rig = w.ArenaRig;
            rep.AppendLine(rig == null ? "rig=null" : $"rig anéis={rig.RingCount} nichos={rig.NicheCount} céu={(rig.Sky != null)} raios={(rig.GodRays != null)}");
            // proxies de escala (herói 1,8 m na entrada da mandala; Vael 17 m no spawn) — só na captura
            var proxyMat = new Material(Shader.Find("Universal Render Pipeline/Lit")); proxyMat.color = new Color(0.25f, 0.22f, 0.3f);
            GameObject Proxy(string n, Vector3 at, float h, float rad)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Capsule); g.name = n; g.transform.position = at + Vector3.up * h * 0.5f; g.transform.localScale = new Vector3(rad * 2f, h * 0.5f, rad * 2f);
                g.GetComponent<Renderer>().sharedMaterial = proxyMat; Object.DestroyImmediate(g.GetComponent<Collider>()); return g;
            }
            var pb = Proxy("PX_Vael17m", VaelMoraWorldBuilder.BossSpawnWorld, VaelMoraWorldBuilder.BossHeightMeters, 2.4f);
            var ph = Proxy("PX_Heroi1_8m", c + new Vector3(0f, 0f, -16f), 1.8f, 0.32f);

            void Shot(string name, Vector3 pos, Vector3 look, float fov = 70f)
            {
                cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = fov; cam.farClipPlane = 1500f;
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var t = new Texture2D(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
                cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(CapsDir, name + ".png"), t.EncodeToPNG()); Object.DestroyImmediate(t); rt.Release();
            }
            var hero = ph.transform.position;
            Shot("a1_combate_camera_recuada", hero + new Vector3(0f, 10.5f, -16f), hero + new Vector3(0f, 2.2f, 0f) + new Vector3(0, 4f, 12f), 70f);
            Shot("a2_layout_ref", c + new Vector3(0f, 6f, -37f), c + new Vector3(0f, 8f, 6f), 78f);
            Shot("a3_nicho_close", c + Quaternion.Euler(0, -30, 0) * new Vector3(0f, 4f, 30f), c + Quaternion.Euler(0, -30, 0) * new Vector3(0f, 5f, 40f), 60f);
            Shot("a4_topo_mandala", c + new Vector3(0f, 34f, -22f), c, 75f);
            Object.DestroyImmediate(pb); Object.DestroyImmediate(ph);
            if (rig != null) { rig.SetPalette(VaelArenaPalette.Ambar, 1.6f); for (int i = 0; i < rig.RingCount; i += 2) rig.SetRingGlow(i, 5f); for (int i = 0; i < rig.NicheCount; i += 9) rig.SetNicheLit(i, 5f); }
            Shot("a5_paleta_ambar_aneis_nichos", c + new Vector3(0f, 18f, -30f), c + new Vector3(0, 2f, 0), 72f);
            if (rig != null) { rig.SetPalette(VaelArenaPalette.Violeta); rig.SetAllNichesLit(1f); }
            Shot("a6_paleta_violeta", c + new Vector3(0f, 18f, -30f), c + new Vector3(0, 2f, 0), 72f);
            if (rig != null) rig.SetPalette(VaelArenaPalette.Azul);
            Shot("a7_vestibulo_entrada", c + new Vector3(0f, 3.5f, -54f), c + new Vector3(0f, 4f, -30f), 65f);
            if (rig != null) rig.SetAllNichesLit(1f);
            ctrl.DebugSealArena(true);
            Shot("a8_entrada_selada", c + new Vector3(0f, 3f, -26f), c + new Vector3(0f, 4f, -42f), 62f);
            ctrl.DebugSealArena(false);
            File.WriteAllText(Path.Combine(CapsDir, "report.txt"), rep.ToString());
            Debug.Log(rep.ToString());
        }
    }
}
