using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetDiscover.Core.VaelMora;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora.EditorTools
{
    /// <summary>
    /// Mobs comuns da fase 3 com os modelos do Mayke (Drive 06/12/2026, pasta ASSET): scans de 500 mil triângulos decimados no Blender
    /// em 3 LODs, armature + pesos gerados por script (sem rig original), FBX em Assets/Art/VaelMora/Mobs/Models.
    /// Este passo cria materiais URP, prefabs com LODGroup + <see cref="VaelMoraMobRig"/> em Resources/Models/VaelMora/Mobs e as
    /// variantes com o nome de cada slot de mob (Resources/Models/VaelMora/&lt;slot&gt;), e tira as capturas (poses + no mapa + labirinto).
    /// Batch: -executeMethod PlanetDiscover.Presentation.VaelMora.EditorTools.VaelMoraMobArtSetup.BatchSetupAndCapture
    /// </summary>
    public static class VaelMoraMobArtSetup
    {
        public const string ArtDir = "Assets/Art/VaelMora/Mobs";
        public const string PrefabDir = "Assets/Resources/Models/VaelMora/Mobs";
        public const string SlotDir = "Assets/Resources/Models/VaelMora";
        public static string CapsDir => Path.Combine(System.Environment.GetEnvironmentVariable("VM_MAP_CAPS") ?? "/var/tmp/phase3_assets/caps/map", "mobs");

        public sealed class MobArt { public string Id, Source; public MobRigArchetype Arch; public float Height, Stride; public string[] Slots; }

        public static readonly MobArt[] Mobs =
        {
            new MobArt { Id = "vm_mob_slime_rapido", Source = "SLIMERAPIDO", Arch = MobRigArchetype.Quadruped, Height = 1.5f, Stride = 1.0f, Slots = new[] { "mob_slime_rapido", "mob_slime_acido_comum" } },
            new MobArt { Id = "vm_mob_slime_atirador", Source = "rangeslime", Arch = MobRigArchetype.Quadruped, Height = 1.9f, Stride = 0.9f, Slots = new[] { "mob_slime_atirador", "mob_slime_espinho_cristal" } },
            new MobArt { Id = "vm_mob_slime_bruto", Source = "monstrobrutoslime", Arch = MobRigArchetype.Biped, Height = 2.7f, Stride = 1.1f, Slots = new[] { "mob_slime_bruto", "mob_slime_divisor_meduso" } },
            new MobArt { Id = "vm_mob_criatura_fossa", Source = "MONSTRO1", Arch = MobRigArchetype.Biped, Height = 2.6f, Stride = 1.2f, Slots = new[] { "mob_criatura_fossa" } },
            new MobArt { Id = "vm_mob_guardiao_cristal", Source = "monstro43d", Arch = MobRigArchetype.Biped, Height = 3.0f, Stride = 1.3f, Slots = new[] { "mob_guardiao_cristal_bosque" } },
            new MobArt { Id = "vm_mob_aracnideo_osseo", Source = "base_basic_pbr", Arch = MobRigArchetype.Quadruped, Height = 1.55f, Stride = 1.15f, Slots = new[] { "mob_aracnideo_osseo" } },
            new MobArt { Id = "vm_mob_aracnideo_veneno", Source = "base_basic_pbr_matriarch", Arch = MobRigArchetype.Quadruped, Height = 2.20f, Stride = 1.25f, Slots = new[] { "mob_aracnideo_veneno" } },
        };

        [MenuItem("Planet Discover/Vael-Mora/Mobs: prefabs da arte do Mayke")]
        public static void SetupArt()
        {
            AssetDatabase.Refresh();
            Directory.CreateDirectory(PrefabDir); Directory.CreateDirectory(ArtDir + "/Materials");
            var tex = ImportTextures();
            foreach (var a in Mobs)
            {
                string fbx = ArtDir + "/Models/" + a.Id + ".fbx";
                var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (mi == null) { Debug.LogError("[MobArt] sem " + fbx); continue; }
                mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true; mi.isReadable = false;
                mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false; mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.Generic; mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar; mi.optimizeGameObjects = false;
                mi.skinWeights = ModelImporterSkinWeights.Standard; mi.meshCompression = ModelImporterMeshCompression.Off; mi.addCollider = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importNormals = ModelImporterNormals.Calculate; mi.normalSmoothingAngle = 60f; mi.optimizeMeshPolygons = true; mi.optimizeMeshVertices = true;
                mi.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var root = new GameObject(a.Id);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                foreach (var an in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(an);
                foreach (var g in inst.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g); // o importador cria um LODGroup pelos nomes _LODn; o nosso fica na raiz
                var mat = MaterialFor(a.Id, tex);
                var lods = new SkinnedMeshRenderer[3];
                foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var glow = GlowMaterialFor(a.Id, tex);
                    bool lod2 = r.name.EndsWith("_LOD2");
                    r.sharedMaterials = glow != null && !lod2 ? new[] { mat, glow } : new[] { mat };
                    r.updateWhenOffscreen = false; r.skinnedMotionVectors = false; r.quality = SkinQuality.Bone4;
                    for (int i = 0; i < 3; i++) if (r.name.EndsWith("_LOD" + i)) lods[i] = r;
                }
                // frente = +Z: se a cabeça ficou atrás do pé, gira o modelo
                var head = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "head");
                if (head != null && root.transform.InverseTransformPoint(head.position).z < 0f) inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * inst.transform.localRotation;
                for (int i = 0; i < 3; i++)
                {
                    if (lods[i] == null) continue;
                    lods[i].shadowCastingMode = i == 2 ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                    // limites largos (ataque/morte saem da pose de repouso): evita sumir na borda da tela
                    var lb = lods[i].localBounds; lb.Expand(lb.size.magnitude * 0.35f); lods[i].localBounds = lb;
                }
                var lg = root.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.22f, new Renderer[] { lods[0] }), new LOD(0.07f, new Renderer[] { lods[1] }), new LOD(0.012f, new Renderer[] { lods[2] }) });
                lg.fadeMode = LODFadeMode.None; lg.RecalculateBounds();
                var rig = root.AddComponent<VaelMoraMobRig>(); rig.Archetype = a.Arch; rig.Height = a.Height; rig.Stride = a.Stride;
                string path = PrefabDir + "/" + a.Id + ".prefab";
                var tris = lods.Where(l => l != null).Select(l => l.sharedMesh.triangles.Length / 3).ToArray();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
                Debug.Log($"[MobArt] {a.Id} ({a.Source}): LODs {string.Join("/", tris)} tris, {prefab.GetComponentsInChildren<Transform>(true).Length} transforms");
                foreach (var slot in a.Slots)
                {
                    var v = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    v.name = slot;
                    PrefabUtility.SaveAsPrefabAsset(v, SlotDir + "/" + slot + ".prefab");
                    Object.DestroyImmediate(v);
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static Dictionary<string, Texture2D> ImportTextures()
        {
            var d = new Dictionary<string, Texture2D>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtDir + "/Textures" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                string n = Path.GetFileNameWithoutExtension(p);
                bool normal = n.EndsWith("_normal"), mask = n.EndsWith("_mask");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !(normal || mask); ti.mipmapEnabled = true; ti.streamingMipmaps = true; ti.anisoLevel = 4;
                ti.maxTextureSize = mask ? 1024 : 2048; ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
                d[n] = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return d;
        }

        private static Material MaterialFor(string id, Dictionary<string, Texture2D> tex)
        {
            string path = ArtDir + "/Materials/Mob_" + id + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            var pbr = VaelMoraMobCombatRules.GetAntiPlasticPbrProfile(id);
            tex.TryGetValue(id + "_albedo", out var alb); tex.TryGetValue(id + "_normal", out var nrm); tex.TryGetValue(id + "_mask", out var msk);
            m.SetTexture("_BaseMap", alb); m.SetColor("_BaseColor", Color.white);
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", pbr.BumpScale); m.EnableKeyword("_NORMALMAP"); }
            if (msk != null)
            {
                m.SetTexture("_MetallicGlossMap", msk);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", pbr.MaxSmoothness);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.SetTexture("_OcclusionMap", msk);
                m.SetFloat("_OcclusionStrength", pbr.OcclusionStrength);
            }
            // Emissão seletiva exclusiva nos cristais/núcleos (_emis): elimina o aspecto plastificado/brilhante na pele orgânica!
            if (tex.TryGetValue(id + "_emis", out var emis) && emis != null)
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", emis);
                m.SetColor("_EmissionColor", new Color(pbr.EmisR, pbr.EmisG, pbr.EmisB));
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", null);
                m.SetColor("_EmissionColor", Color.black);
            }
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.enableInstancing = false; EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Passe aditivo de brilho (PlanetDiscover/VaelMora/MobGlow): acentos que pulsam + aro. Só quem tem mapa _emis.</summary>
        public static Material GlowMaterialFor(string id, Dictionary<string, Texture2D> tex)
        {
            if (!tex.TryGetValue(id + "_emis", out var emis) || emis == null) return null;
            string path = ArtDir + "/Materials/Mob_" + id + "_glow.mat";
            var sh = Shader.Find("PlanetDiscover/VaelMora/MobGlow");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.SetTexture("_GlowMap", emis);
            if (id.Contains("fossa"))
            {   // bioluminescência da Fossa: verde-água, pulso lento, aro forte (silhueta contra as rochas escuras)
                m.SetColor("_GlowColor", new Color(1.3f, 1.7f, 1.6f)); m.SetFloat("_GlowBase", 0.9f); m.SetFloat("_PulseAmp", 1.0f); m.SetFloat("_PulseSpeed", 1.3f);
                m.SetColor("_RimColor", new Color(0.22f, 0.95f, 0.82f) * 0.85f); m.SetFloat("_RimPower", 2.8f); m.SetFloat("_RimPulse", 0.45f);
            }
            else if (id.Contains("slime_rapido"))
            {   // predador cristalino: olhos e cristas turquesa com pulso predatório sutil (zero brilho na pele!)
                m.SetColor("_GlowColor", new Color(0.55f, 1.25f, 1.35f)); m.SetFloat("_GlowBase", 0.25f); m.SetFloat("_PulseAmp", 0.85f); m.SetFloat("_PulseSpeed", 2.4f);
                m.SetColor("_RimColor", new Color(0.18f, 0.65f, 0.72f) * 0.45f); m.SetFloat("_RimPower", 4.0f); m.SetFloat("_RimPulse", 0.35f);
            }
            else if (id.Contains("slime_atirador"))
            {   // morteiro ácido: núcleo bioluminescente esmeralda pulsando antes dos disparos
                m.SetColor("_GlowColor", new Color(0.42f, 1.35f, 0.78f)); m.SetFloat("_GlowBase", 0.30f); m.SetFloat("_PulseAmp", 0.90f); m.SetFloat("_PulseSpeed", 2.0f);
                m.SetColor("_RimColor", new Color(0.24f, 0.78f, 0.48f) * 0.45f); m.SetFloat("_RimPower", 3.8f); m.SetFloat("_RimPulse", 0.35f);
            }
            else if (id.Contains("slime_bruto"))
            {   // colosso sísmico: fendas solares douradas e pontas prismáticas
                m.SetColor("_GlowColor", new Color(1.45f, 1.05f, 0.45f)); m.SetFloat("_GlowBase", 0.32f); m.SetFloat("_PulseAmp", 0.95f); m.SetFloat("_PulseSpeed", 1.5f);
                m.SetColor("_RimColor", new Color(0.75f, 0.45f, 0.95f) * 0.40f); m.SetFloat("_RimPower", 3.8f); m.SetFloat("_RimPulse", 0.30f);
            }
            else if (id.Contains("aracnideo_veneno"))
            {   // matriarca de obsidiana da caverna: veios esmeralda pulsantes + aro violeta abissal
                m.SetColor("_GlowColor", new Color(0.65f, 1.65f, 1.05f)); m.SetFloat("_GlowBase", 0.75f); m.SetFloat("_PulseAmp", 1.15f); m.SetFloat("_PulseSpeed", 2.1f);
                m.SetColor("_RimColor", new Color(0.55f, 0.18f, 0.95f) * 0.95f); m.SetFloat("_RimPower", 2.6f); m.SetFloat("_RimPulse", 0.55f);
            }
            else if (id.Contains("aracnideo_osseo"))
            {   // aracnídeo ósseo fóssil: medula esmeralda sutil destacando nas galerias sombrias
                m.SetColor("_GlowColor", new Color(0.75f, 1.35f, 0.95f)); m.SetFloat("_GlowBase", 0.45f); m.SetFloat("_PulseAmp", 0.70f); m.SetFloat("_PulseSpeed", 1.6f);
                m.SetColor("_RimColor", new Color(0.18f, 0.65f, 0.42f) * 0.65f); m.SetFloat("_RimPower", 3.5f); m.SetFloat("_RimPulse", 0.35f);
            }
            else
            {   // guardião: cristais ciano que pulsam em onda subindo pelo corpo, aro discreto
                m.SetColor("_GlowColor", new Color(1.1f, 1.45f, 1.7f)); m.SetFloat("_GlowBase", 0.35f); m.SetFloat("_PulseAmp", 1.5f); m.SetFloat("_PulseSpeed", 1.9f);
                m.SetColor("_RimColor", new Color(0.16f, 0.5f, 0.7f)); m.SetFloat("_RimPower", 3.2f); m.SetFloat("_RimPulse", 0.6f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ capturas
        public static void BatchSetupAndCapture()
        {
            int code = 0;
            try { SetupArt(); CapturePoses(); CaptureWorld(); }
            catch (System.Exception e) { Debug.LogError("[MobArt] FALHA: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static void BatchCaptureOnly()
        {
            int code = 0;
            try { CapturePoses(); CaptureWorld(); }
            catch (System.Exception e) { Debug.LogError("[MobArt] FALHA: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Em edit mode (batch) o skinning da GPU não roda entre poses: assa o LOD0 na pose atual num MeshRenderer temporário.</summary>
        private static GameObject BakePose(GameObject mob)
        {
            var smrs = mob.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var smr0 = smrs.FirstOrDefault(r => r.name.EndsWith("_LOD0"));
            if (smr0 == null) return null;
            var mesh = new Mesh { name = "BAKE_" + mob.name }; smr0.BakeMesh(mesh, true);
            var tmp = new GameObject("BAKE_" + mob.name);
            tmp.transform.SetPositionAndRotation(smr0.transform.position, smr0.transform.rotation);
            tmp.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = tmp.AddComponent<MeshRenderer>(); mr.sharedMaterials = smr0.sharedMaterials;
            var mpb = new MaterialPropertyBlock(); smr0.GetPropertyBlock(mpb); mr.SetPropertyBlock(mpb);
            foreach (var r in smrs) r.enabled = false;
            return tmp;
        }

        private static void Unbake(GameObject mob, GameObject tmp)
        {
            if (tmp == null) return;
            Object.DestroyImmediate(tmp.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(tmp);
            foreach (var r in mob.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.enabled = true;
        }

        private static void Save(Camera cam, string file, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            cam.targetTexture = null; RenderTexture.active = null;
            File.WriteAllBytes(file, t.EncodeToPNG()); Object.DestroyImmediate(t); rt.Release();
        }

        /// <summary>Folha de poses por mob: idle, andar (2 quadros), preparo, golpe, dano, morte (2 quadros).</summary>
        [MenuItem("Planet Discover/Vael-Mora/Mobs: capturas de pose")]
        public static void CapturePoses()
        {
            Directory.CreateDirectory(CapsDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.15f, 0.2f); cam.fieldOfView = 32f;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.6f; sun.transform.rotation = Quaternion.Euler(40f, -35f, 0f); sun.shadows = LightShadows.Soft;
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.5f; fill.color = new Color(0.6f, 0.7f, 1f); fill.transform.rotation = Quaternion.Euler(20f, 150f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.4f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 3f;
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.25f, 0.24f, 0.26f) };
            var frames = new (string label, MobAnimState s, float t, float speed)[]
            {
                ("idle", MobAnimState.Idle, 0.8f, 0f), ("andar_a", MobAnimState.Walk, 0.25f, 2f), ("andar_b", MobAnimState.Walk, 0.75f, 2f),
                ("preparo", MobAnimState.Attack, 0.45f, 0f), ("golpe", MobAnimState.Attack, 0.5f + 0.16f, 0f), ("dano", MobAnimState.Hit, 0.14f, 0f),
                ("morte_a", MobAnimState.Death, 0.6f, 0f), ("morte_b", MobAnimState.Death, 1.25f, 0f),
            };
            var log = new List<string>();
            foreach (var a in Mobs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + a.Id + ".prefab");
                if (prefab == null) { log.Add("sem prefab " + a.Id); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.rotation = Quaternion.Euler(0f, 210f, 0f);
                var rig = go.GetComponent<VaelMoraMobRig>(); rig.Bind();
                float h = a.Height;
                cam.transform.position = new Vector3(0f, h * 0.62f, 0f) + new Vector3(0f, 0.25f, -1f).normalized * h * 3.6f;
                cam.transform.LookAt(new Vector3(0f, h * 0.45f, 0f));
                foreach (var f in frames)
                {
                    rig.Sample(f.s, f.t, f.speed, 0.5f);
                    var baked = BakePose(go);
                    Save(cam, Path.Combine(CapsDir, $"pose_{a.Id}_{f.label}.png"), 400, 400);
                    Unbake(go, baked);
                }
                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
                log.Add($"{a.Id}: bones={smr.bones.Length} rootBone={(smr.rootBone != null ? smr.rootBone.name : "-")} bounds={smr.bounds.size}");
                Object.DestroyImmediate(go);
            }
            File.WriteAllLines(Path.Combine(CapsDir, "poses.txt"), log);
        }

        /// <summary>Mobs no mapa (cena real, runtime inicializado em edit mode) e no labirinto 2.5D.</summary>
        [MenuItem("Planet Discover/Vael-Mora/Mobs: capturas no mapa")]
        public static void CaptureWorld()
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
            ctrl.RefreshWorldFromProgress();
            VaelMoraMapDresser.ApplyFog();
            var camData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); if (camData != null) camData.renderPostProcessing = true;
            var log = new List<string>();
            // esconde o grupo do herói (está na Margem; não deve aparecer, mas por garantia)
            void Shot(string name, Vector3 pos, Vector3 look, float fov)
            {
                cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = fov;
                Save(cam, Path.Combine(CapsDir, name + ".png"), 1600, 900); log.Add(name + " " + pos + " → " + look);
            }
            var byId = ctrl.SurfaceMobs.ToDictionary(m => m.Id, m => m);
            log.Add("surface mobs: " + ctrl.SurfaceMobs.Count + " (fase 3: " + ctrl.SurfaceMobs.Count(m => VaelMoraSceneRuntimeController.IsPhase3SurfaceMob(m.Kind)) + ", com rig: " + ctrl.SurfaceMobs.Count(m => m.Rig != null) + ")");
            void MobShot(string name, string id, MobAnimState st, float t, Vector3 camOff, float fov = 42f)
            {
                if (!byId.TryGetValue(id, out var m)) { log.Add("sem mob " + id); return; }
                var p = m.T.position; float h = VaelMoraSceneRuntimeController.MobHeight(m.Kind);
                m.Rig?.Sample(st, t, st == MobAnimState.Walk ? 2f : 0f, 0.6f);
                var baked = m.Rig != null ? BakePose(m.Rig.gameObject) : null;
                var tgt = p + Vector3.up * h * 0.5f;
                var cam = camOff == Vector3.zero ? ClearCamera(m.T, tgt, h) : p + camOff * h;
                Shot(name, cam, tgt, fov);
                Unbake(m.Rig != null ? m.Rig.gameObject : null, baked);
            }
            // câmera automática: procura um ângulo em que nenhum renderer (árvore, raiz, rocha) fique entre a câmera e o mob
            Renderer[] occluders = null;
            Vector3 ClearCamera(Transform mob, Vector3 tgt, float h)
            {
                if (occluders == null) occluders = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                Vector3 best = tgt + new Vector3(0f, h * 0.4f, -h * 2.4f); int bestHits = int.MaxValue;
                foreach (float dist in new[] { 2.4f, 1.8f, 3.2f })
                    for (int a = 0; a < 360; a += 20)
                    {
                        float rad = a * Mathf.Deg2Rad;
                        var c = tgt + new Vector3(Mathf.Sin(rad) * dist * h, h * 0.35f, Mathf.Cos(rad) * dist * h);
                        var dir = c - tgt; float len = dir.magnitude; var ray = new Ray(tgt, dir / len);
                        int hits = 0;
                        foreach (var r in occluders)
                        {
                            if (r == null || !r.enabled || r.transform.IsChildOf(mob) || r is ParticleSystemRenderer) continue;
                            var b = r.bounds; if (b.size.x > 40f || b.size.z > 40f) continue;
                            if (b.Contains(c)) { hits += 3; continue; }
                            if (b.IntersectRay(ray, out float d) && d < len) hits++;
                        }
                        if (hits < bestHits) { bestHits = hits; best = c; if (hits == 0) return best; }
                    }
                return best;
            }
            MobShot("m01_bosque_guardiao_ronda", "guardiao_bosque_1", MobAnimState.Walk, 0.3f, Vector3.zero);
            MobShot("m01b_bosque_guardiao_ronda", "guardiao_bosque_2", MobAnimState.Walk, 0.7f, Vector3.zero);
            MobShot("m02_bosque_guardiao_ataque", "guardiao_bosque_3", MobAnimState.Attack, 0.5f, Vector3.zero);
            MobShot("m03_ruinas_bruto", "slime_bruto_ruinas", MobAnimState.Attack, 0.45f, new Vector3(-2.8f, 0.9f, -2.4f));
            MobShot("m04_ruinas_atirador", "slime_atirador_ruinas_1", MobAnimState.Attack, 0.6f, new Vector3(2.4f, 0.8f, -2.8f));
            MobShot("m05_ruinas_rapido", "slime_rapido_ruinas_1", MobAnimState.Walk, 0.4f, new Vector3(-2.6f, 0.9f, -2.4f));
            MobShot("m06_rota_abismo_bruto", "slime_bruto_abismo", MobAnimState.Walk, 0.8f, new Vector3(2.2f, 0.8f, -2.2f));
            MobShot("m06b_rota_abismo_atirador", "slime_atirador_abismo", MobAnimState.Idle, 0.8f, new Vector3(-2.4f, 0.9f, -2.6f));
            if (byId.TryGetValue("slime_atirador_ruinas_2", out var r2)) Shot("m07_ruinas_externas_largo", r2.T.position + new Vector3(-26f, 9f, -24f), r2.T.position + new Vector3(-8f, 0f, 6f), 56f);
            // labirinto 2.5D (visual submerso de captura)
            try
            {
                ctrl.DebugAbyssLook(true);
                var org = ctrl.World.LabyrinthOrigin;
                Vector3 L(int c, int r) { VaelMoraAbyssLabyrinth.CellCenter(c, r, out float x, out float y); return org + new Vector3(x, y, 0f); }
                var bakes = new List<(GameObject, GameObject)>();
                var fossa = ctrl.AbyssSlimes.FirstOrDefault(s => s.Brain.Kind == VaelMoraMobKind.CriaturaDaFossa);
                foreach (var s in ctrl.AbyssSlimes)
                {
                    if (s.Rig == null) continue;
                    s.Visual.localRotation = Quaternion.Euler(0f, 115f, 0f);
                    if (s == fossa) s.Rig.Sample(MobAnimState.Attack, 0.5f, 0f, 0.55f); else s.Rig.Sample(MobAnimState.Walk, 0.3f, 2f);
                    bakes.Add((s.Rig.gameObject, BakePose(s.Rig.gameObject)));
                }
                if (fossa != null) { var fp = fossa.Go.transform.position; Shot("m08_labirinto_fossa", fp + new Vector3(0f, 1.5f, -17f), fp + Vector3.down * 0.5f, 40f); }
                Shot("m09_labirinto_galeria", L(20, 9) + new Vector3(0f, 1f, -26f), L(20, 9), 46f);
                Shot("m10_labirinto_corredor_baixo", L(18, 14) + new Vector3(0f, 1f, -24f), L(18, 14), 46f);
                foreach (var (g, b) in bakes) Unbake(g, b);
                ctrl.DebugAbyssLook(false);
            }
            catch (System.Exception e) { log.Add("labirinto: " + e.Message); }
            File.WriteAllLines(Path.Combine(CapsDir, "world.txt"), log);
        }
    }
}
