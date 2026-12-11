using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Auditoria e capturas de fix/hero-run-collision (batchmode):
    /// 1) mede a postura das corridas/andares do herói (giro tronco x quadril, rumo do quadril, inclinação);
    /// 2) conta colliders por categoria (plantinha / pedra / árvore / estrutura...) nas cenas A, B, C (Koor);
    /// 3) capturas: pose de corrida (lado/frente/topo) e vista de gizmo dos colliders da zona A.
    /// Saída em PD_RUNCOL_OUT/&lt;fase&gt; (fase = PD_RUNCOL_PHASE: antes|depois).
    /// </summary>
    public static partial class HeroRunCollisionAudit
    {
        private static readonly string[] Scenes =
        {
            "Assets/Scenes/Scene_KharDun_CenarioA.unity",
            "Assets/Scenes/Scene_KharDun_CenarioB.unity",
            "Assets/Scenes/Scene_KharDun_CenarioC.unity",
        };

        private static readonly string[] Clips =
        {
            "Sword_and_Shield_Pack_sword and shield run",
            "Sword_and_Shield_Pack_sword and shield run (2)",
            "Running",
            "masculinocorrendo",
            "Pro_Melee_Axe_Pack_standing run forward",
            "Pro_Melee_Axe_Pack_unarmed run forward",
            "Longbow_Locomotion_Pack_standing run forward",
            "Sword_and_Shield_Pack_sword and shield walk",
            "Sword_and_Shield_Pack_sword and shield walk (2)",
            "ANDARDOHEROI1",
            "Pro_Melee_Axe_Pack_standing walk forward",
            "Pro_Melee_Axe_Pack_unarmed walk forward",
            "Longbow_Locomotion_Pack_standing walk forward",
            "masculinocorreepara",
            "Sword_and_Shield_Pack_sword and shield idle (3)",
            "Sword_and_Shield_Pack_sword and shield idle",
            "Sword_and_Shield_Pack_sword and shield idle (4)",
            "parado",
        };

        private static string Inv(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);

        public static void Run()
        {
            string phase = Environment.GetEnvironmentVariable("PD_RUNCOL_PHASE") ?? "antes";
            string root = Environment.GetEnvironmentVariable("PD_RUNCOL_OUT") ?? "/workspace/games/PlanetExplorer_CONTEXTO/corrida_colisao";
            string outDir = Path.Combine(root, phase);
            Directory.CreateDirectory(outDir);
            int code = 0;
            if ((Environment.GetEnvironmentVariable("PD_RUNCOL_MODE") ?? "") == "guarda")
            {
                try { RunStanceAudit(root); } catch (Exception e) { Debug.LogException(e); code = 5; }
                Debug.Log("[RunCol] guarda done code=" + code);
                EditorApplication.Exit(code);
                return;
            }
            try { AnalyzeClips(outDir); } catch (Exception e) { Debug.LogException(e); code = 2; }
            try { AuditScenes(outDir); } catch (Exception e) { Debug.LogException(e); code = 3; }
            try { CaptureRunPoses(outDir); } catch (Exception e) { Debug.LogException(e); code = 4; }
            Debug.Log("[RunCol] done code=" + code);
            EditorApplication.Exit(code);
        }

        // ============================================================== POSE
        private struct PoseStats
        {
            public float HipYawMean, HipYawMaxAbs, ChestYawMean, TwistMean, TwistMaxAbs, LeanMean, LeanMaxAbs, PitchMean, HeadYawMean;
        }

        private static GameObject SpawnHero(bool female)
        {
            var prefab = Resources.Load<GameObject>(female ? "Models/Characters/Hero_Female_Base" : "Models/Characters/Hero_Male_Base");
            if (prefab == null) return null;
            var go = UnityEngine.Object.Instantiate(prefab);
            go.name = female ? "RunCol_Aelira" : "RunCol_Kael";
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            return go;
        }

        private static AnimationClip Clip(string name) => HeroAnimationController.LoadClipByResourceName(name);

        private static void SamplePose(Animator anim, AnimationClip clip, float t)
        {
            var g = PlayableGraph.Create("RunColSample");
            try
            {
                var o = AnimationPlayableOutput.Create(g, "o", anim);
                var p = AnimationClipPlayable.Create(g, clip);
                p.SetApplyFootIK(false);
                o.SetSourcePlayable(p);
                p.SetTime(t);
                g.Evaluate(0f);
            }
            finally { g.Destroy(); }
        }

        private static PoseStats Measure(Animator anim, AnimationClip clip, int n = 48)
        {
            var s = new PoseStats();
            Transform root = anim.transform;
            Transform lUL = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg), rUL = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform lUA = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), rUA = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips), neck = anim.GetBoneTransform(HumanBodyBones.Neck) ?? anim.GetBoneTransform(HumanBodyBones.Head);
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            for (int i = 0; i < n; i++)
            {
                SamplePose(anim, clip, clip.length * i / n);
                Vector3 up = Vector3.up, fwd = root.forward, right = root.right;
                Vector3 hr = Vector3.ProjectOnPlane(rUL.position - lUL.position, up);
                Vector3 sr = Vector3.ProjectOnPlane(rUA.position - lUA.position, up);
                Vector3 hf = Vector3.Cross(hr, up).normalized, cf = Vector3.Cross(sr, up).normalized;
                float hy = Vector3.SignedAngle(fwd, hf, up), cy = Vector3.SignedAngle(fwd, cf, up), tw = Vector3.SignedAngle(hf, cf, up);
                Vector3 sp = neck.position - hips.position;
                float lean = Mathf.Atan2(Vector3.Dot(sp, right), Vector3.Dot(sp, up)) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(Vector3.Dot(sp, fwd), Vector3.Dot(sp, up)) * Mathf.Rad2Deg;
                Vector3 headF = Vector3.ProjectOnPlane(head.forward, up);
                float hdy = headF.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(fwd, headF, up) : 0f;
                s.HipYawMean += hy / n; s.ChestYawMean += cy / n; s.TwistMean += tw / n; s.LeanMean += lean / n; s.PitchMean += pitch / n; s.HeadYawMean += hdy / n;
                s.HipYawMaxAbs = Mathf.Max(s.HipYawMaxAbs, Mathf.Abs(hy));
                s.TwistMaxAbs = Mathf.Max(s.TwistMaxAbs, Mathf.Abs(tw));
                s.LeanMaxAbs = Mathf.Max(s.LeanMaxAbs, Mathf.Abs(lean));
            }
            return s;
        }

        private static void AnalyzeClips(string outDir)
        {
            var sb = new StringBuilder();
            sb.AppendLine("hero,clip,length,loop,keepOriginalOrientation,hipYawMean,hipYawMaxAbs,chestYawMean,twistMean,twistMaxAbs,leanMean,leanMaxAbs,pitchMean,headYawMean");
            foreach (bool female in new[] { false, true })
            {
                var go = SpawnHero(female);
                if (go == null) { sb.AppendLine((female ? "aelira" : "kael") + ",MISSING_MODEL"); continue; }
                var anim = go.GetComponentInChildren<Animator>(true);
                foreach (var cn in Clips)
                {
                    var c = Clip(cn);
                    if (c == null) { sb.AppendLine($"{(female ? "aelira" : "kael")},\"{cn}\",MISSING"); continue; }
                    string meta = "?";
                    string path = AssetDatabase.GetAssetPath(c);
                    if (AssetImporter.GetAtPath(path) is ModelImporter mi && mi.clipAnimations.Length > 0)
                        meta = mi.clipAnimations[0].keepOriginalOrientation ? "1" : "0";
                    var st = Measure(anim, c);
                    sb.AppendLine($"{(female ? "aelira" : "kael")},\"{cn}\",{Inv(c.length)},{(c.isLooping ? 1 : 0)},{meta},{Inv(st.HipYawMean)},{Inv(st.HipYawMaxAbs)},{Inv(st.ChestYawMean)},{Inv(st.TwistMean)},{Inv(st.TwistMaxAbs)},{Inv(st.LeanMean)},{Inv(st.LeanMaxAbs)},{Inv(st.PitchMean)},{Inv(st.HeadYawMean)}");
                }
                UnityEngine.Object.DestroyImmediate(go);
            }
            // Qual clip o SPRINT usa (EnsureFastGaitClip: maior StrideSpeedNorm entre RunForward, RunClip do perfil e "Running")
            foreach (var pid in new[] { "hero_prince_anu", "hero_princess_anu" })
            {
                var prof = CharacterActionProfileCatalog.GetProfile(pid);
                foreach (var cn in new[] { prof?.RunClip, prof?.WalkClip, "Running", "Sword_and_Shield_Pack_sword and shield run" })
                {
                    var c = Clip(cn);
                    if (c != null && HeroAnimationController.TryGetClipMotion(c, out var md))
                        sb.AppendLine($"#gait,{pid},\"{cn}\",strideNorm={Inv(md.StrideSpeedNorm)},avgSpeed={Inv(c.averageSpeed.magnitude)}");
                }
            }
            File.WriteAllText(Path.Combine(outDir, "pose_clips.csv"), sb.ToString());
            Debug.Log("[RunCol] pose_clips.csv\n" + sb);
        }

        // ============================================================== COLLIDERS
        private sealed class Unit
        {
            public GameObject Go; public string Name; public string Path; public Bounds B; public int Cols; public string Types = "";
        }

        private static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var x = t; x != null; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static List<Unit> CollectUnits(Scene scene)
        {
            var map = new Dictionary<GameObject, Unit>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!(r is MeshRenderer) || !r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var u = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
                if (!map.TryGetValue(u, out var unit))
                {
                    unit = new Unit { Go = u, Name = u.name, Path = PathOf(u.transform), B = r.bounds };
                    map[u] = unit;
                }
                else unit.B.Encapsulate(r.bounds);
            }
            foreach (var unit in map.Values)
            {
                var types = new SortedSet<string>();
                foreach (var c in unit.Go.GetComponentsInChildren<Collider>(false))
                {
                    if (!c.enabled || c.isTrigger) continue;
                    unit.Cols++;
                    string t = c.GetType().Name.Replace("Collider", "");
                    if (c is MeshCollider mc) t += mc.convex ? "Convex" : "NonConvex";
                    types.Add(t + "@" + LayerMask.LayerToName(c.gameObject.layer));
                }
                unit.Types = string.Join("|", types);
            }
            return new List<Unit>(map.Values);
        }

        private static void AuditScenes(string outDir)
        {
            var csv = new StringBuilder();
            csv.AppendLine("scene,category,name,path,sizeX,sizeY,sizeZ,colliders,types");
            var summary = new StringBuilder();
            var looseCsv = new StringBuilder();
            looseCsv.AppendLine("scene,path,type,layer,cx,cy,cz,sx,sy,sz,active");
            foreach (var sp in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                // Igual ao runtime (KharDunSceneRuntimeController): binder de colliders antes do herói.
                int added = SolidWorldPropColliders.EnsureOnScene(scene);
                var units = CollectUnits(scene);
                var counts = new SortedDictionary<string, int[]>();
                foreach (var u in units)
                {
                    string cat = SolidWorldPropColliders.CategoryFor(u.Go).ToString();
                    if (!counts.TryGetValue(cat, out var a)) counts[cat] = a = new int[3];
                    a[0]++; if (u.Cols > 0) a[1]++; a[2] += u.Cols;
                    Vector3 s = u.B.size;
                    csv.AppendLine($"{System.IO.Path.GetFileNameWithoutExtension(sp)},{cat},\"{u.Name}\",\"{u.Path}\",{Inv(s.x)},{Inv(s.y)},{Inv(s.z)},{u.Cols},{u.Types}");
                }
                int loose = 0;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var c in root.GetComponentsInChildren<Collider>(false))
                    if (c.enabled && !c.isTrigger && c.GetComponentInParent<Renderer>() == null && c.GetComponentInChildren<Renderer>() == null)
                    {
                        loose++;
                        var bb = c.bounds;
                        looseCsv.AppendLine($"{System.IO.Path.GetFileNameWithoutExtension(sp)},\"{PathOf(c.transform)}\",{c.GetType().Name},{LayerMask.LayerToName(c.gameObject.layer)},{Inv(bb.center.x)},{Inv(bb.center.y)},{Inv(bb.center.z)},{Inv(bb.size.x)},{Inv(bb.size.y)},{Inv(bb.size.z)},{(c.gameObject.activeInHierarchy ? 1 : 0)}");
                    }
                summary.AppendLine($"## {System.IO.Path.GetFileNameWithoutExtension(sp)} (binder adicionou {added}; colliders sem renderer: {loose})");
                foreach (var kv in counts) summary.AppendLine($"  {kv.Key}: unidades={kv.Value[0]} comCollider={kv.Value[1]} colliders={kv.Value[2]}");
                try { summary.AppendLine("  " + NavReachability(sp)); } catch (Exception e) { summary.AppendLine("  nav: erro " + e.Message); }
                var veg = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAVegetation>();
                if (veg != null) summary.AppendLine("  (vegetação GPU instanciada da zona A: sem GameObject/collider por construção)");
            }
            File.WriteAllText(Path.Combine(outDir, "colliders_units.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(outDir, "colliders_summary.txt"), summary.ToString());
            File.WriteAllText(Path.Combine(outDir, "colliders_soltos_sem_renderer.csv"), looseCsv.ToString());
            Debug.Log("[RunCol] colliders\n" + summary);
        }

        /// <summary>
        /// Malha de navegação do runtime + bloqueio de props (WalkGridPropOccupancy): quantas células andáveis
        /// ficam bloqueadas e quantas continuam alcançáveis a partir do spawn (o herói não pode ficar preso).
        /// </summary>
        private static string NavReachability(string scenePath)
        {
            PlanetDiscover.Core.Navigation.WalkGridNavGraph nav;
            string spawnName;
            if (scenePath.Contains("CenarioA"))
            {
                var g = PlanetDiscover.Core.Story.KharDunCenarioAGridData.Build();
                nav = new PlanetDiscover.Core.Navigation.WalkGridNavGraph(PlanetDiscover.Core.Story.KharDunCenarioAGridData.Width, PlanetDiscover.Core.Story.KharDunCenarioAGridData.Height,
                    PlanetDiscover.Core.Story.KharDunCenarioAGridData.TileSizeMeters, PlanetDiscover.Core.Story.KharDunCenarioAGridData.HeightStepMeters, (x, y) => g.Walkable[x, y], (x, y) => g.ElevationSteps[x, y]);
                spawnName = "Socket_PlayerSpawn";
            }
            else if (scenePath.Contains("CenarioB"))
            {
                var g = PlanetDiscover.Core.Story.KharDunCenarioBGridData.Build();
                nav = new PlanetDiscover.Core.Navigation.WalkGridNavGraph(PlanetDiscover.Core.Story.KharDunCenarioBGridData.Width, PlanetDiscover.Core.Story.KharDunCenarioBGridData.Height,
                    PlanetDiscover.Core.Story.KharDunCenarioBGridData.TileSizeMeters, PlanetDiscover.Core.Story.KharDunCenarioBGridData.HeightStepMeters, (x, y) => g.IsWalkable(x, y, true), (x, y) => g.ElevationSteps[x, y]);
                spawnName = "Socket_PlayerSpawn_B";
            }
            else
            {
                var g = PlanetDiscover.Core.Story.KharDunCenarioCGridData.Build();
                nav = new PlanetDiscover.Core.Navigation.WalkGridNavGraph(PlanetDiscover.Core.Story.KharDunCenarioCGridData.Width, PlanetDiscover.Core.Story.KharDunCenarioCGridData.Height,
                    PlanetDiscover.Core.Story.KharDunCenarioCGridData.TileSizeMeters, PlanetDiscover.Core.Story.KharDunCenarioCGridData.HeightStepMeters, (x, y) => g.Walkable[x, y], (x, y) => g.ElevationSteps[x, y],
                    PlanetDiscover.Core.Story.KharDunCenarioCGridData.WorldOriginX, PlanetDiscover.Core.Story.KharDunCenarioCGridData.WorldOriginZ);
                spawnName = "Socket_PlayerSpawn_CenarioC";
            }
            WalkGridPropOccupancy.Refresh(nav);
            int terrain = 0, blocked = 0;
            for (int y = 0; y < nav.Height; y++) for (int x = 0; x < nav.Width; x++)
                if (nav.IsTerrainWalkable(x, y)) { terrain++; if (nav.IsPropBlocked(x, y)) blocked++; }
            var sp = GameObject.Find(spawnName);
            int sx = -1, sy = -1;
            if (sp != null) nav.WorldToCell(sp.transform.position.x, sp.transform.position.z, out sx, out sy);
            int reach = 0, terrainReach = 0;
            if (sx >= 0)
            {
                var seen = new bool[nav.Width, nav.Height]; var q = new Queue<(int, int)>();
                var seenT = new bool[nav.Width, nav.Height]; var qT = new Queue<(int, int)>();
                if (nav.IsWalkable(sx, sy)) { q.Enqueue((sx, sy)); seen[sx, sy] = true; }
                if (nav.IsTerrainWalkable(sx, sy)) { qT.Enqueue((sx, sy)); seenT[sx, sy] = true; }
                int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
                while (q.Count > 0) { var (x, y) = q.Dequeue(); reach++; for (int k = 0; k < 4; k++) { int nx = x + dx[k], ny = y + dy[k]; if (nav.InBounds(nx, ny) && !seen[nx, ny] && nav.IsWalkable(nx, ny)) { seen[nx, ny] = true; q.Enqueue((nx, ny)); } } }
                while (qT.Count > 0) { var (x, y) = qT.Dequeue(); terrainReach++; for (int k = 0; k < 4; k++) { int nx = x + dx[k], ny = y + dy[k]; if (nav.InBounds(nx, ny) && !seenT[nx, ny] && nav.IsTerrainWalkable(nx, ny)) { seenT[nx, ny] = true; qT.Enqueue((nx, ny)); } } }
            }
            return $"nav: células andáveis={terrain} bloqueadasPorProp={blocked} alcançáveisDoSpawn={reach}/{terrainReach} (spawn {spawnName} cell {sx},{sy}, bloqueado={(sx >= 0 && nav.IsPropBlocked(sx, sy))})";
        }

        // ============================================================== CAPTURES
        private const int W = 1280, H = 960;

        private static void Render(Camera cam, string file, int w = W, int h = H)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture; var act = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt; cam.Render(); cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                File.WriteAllBytes(file, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = prev; RenderTexture.active = act; RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static Camera MakeCam(out GameObject tmp)
        {
            tmp = new GameObject("RunCol_Cam");
            var cam = tmp.AddComponent<Camera>();
            cam.fieldOfView = 32f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 600f;
            var data = tmp.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            var main = Camera.main;
            if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
            return cam;
        }

        private static void CaptureRunPoses(string outDir)
        {
            var scene = EditorSceneManager.OpenScene(Scenes[0], OpenSceneMode.Single);
            SolidWorldPropColliders.EnsureOnScene(scene);
            var main = Camera.main; if (main != null) main.enabled = false;
            var spawn = GameObject.Find("Socket_PlayerSpawn");
            Vector3 p0 = spawn != null ? spawn.transform.position : Vector3.zero;
            if (Physics.Raycast(p0 + Vector3.up * 30f, Vector3.down, out var hit, 80f, SolidWorldPropColliders.GroundPickLayerMask, QueryTriggerInteraction.Ignore)) p0 = hit.point;
            var cam = MakeCam(out var camGo);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) ps.gameObject.SetActive(false);
            // Personagens já na cena (NPC/placeholder no spawn) saem da foto: só o herói medido aparece.
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) smr.enabled = false;
            foreach (var an in UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                foreach (var mr in an.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
            try
            {
                var runs = new List<(string tag, string clip, bool female)>
                {
                    ("kael_bainha_run", "Sword_and_Shield_Pack_sword and shield run", false),
                    ("kael_sacada_run", "Running", false),
                    ("kael_bainha_walk", "Sword_and_Shield_Pack_sword and shield walk", false),
                    ("aelira_bainha_run", "Sword_and_Shield_Pack_sword and shield run", true),
                };
                // depois: usa as corridas que o perfil/arma realmente tocam agora
                if ((Environment.GetEnvironmentVariable("PD_RUNCOL_PHASE") ?? "antes") == "depois")
                {
                    var prof = CharacterActionProfileCatalog.GetProfile("hero_prince_anu");
                    var profF = CharacterActionProfileCatalog.GetProfile("hero_princess_anu");
                    var blade = WeaponMotionStyleCatalog.GetPreset(WeaponMotionStyle.OneHandBlade);
                    runs = new List<(string, string, bool)>
                    {
                        ("kael_bainha_run", prof.RunClip, false),
                        ("kael_sacada_run", blade.RunForwardClip, false),
                        ("kael_bainha_walk", prof.WalkClip, false),
                        ("aelira_bainha_run", profF.RunClip, true),
                    };
                }
                var log = new StringBuilder();
                foreach (var r in runs)
                {
                    var go = SpawnHero(r.female);
                    var c = Clip(r.clip);
                    if (go == null || c == null) { log.AppendLine($"{r.tag}: faltando ({r.clip})"); continue; }
                    go.transform.position = p0; go.transform.rotation = Quaternion.identity;
                    HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, r.female ? 1.72f : 1.86f);
                    var anim = go.GetComponentInChildren<Animator>(true);
                    SamplePose(anim, c, c.length * 0.3f);
                    Vector3 chest = p0 + Vector3.up * 1.0f;
                    log.AppendLine($"{r.tag}: {r.clip}");
                    var views = new (string v, Vector3 off)[]
                    {
                        ("lado", new Vector3(4.2f, 0.35f, 0f)), ("frente", new Vector3(0f, 0.35f, 4.2f)), ("topo", new Vector3(0.001f, 5.2f, 0f))
                    };
                    foreach (var v in views)
                    {
                        cam.transform.position = chest + v.off;
                        cam.transform.LookAt(chest, v.v == "topo" ? Vector3.forward : Vector3.up);
                        Render(cam, Path.Combine(outDir, $"pose_{r.tag}_{v.v}.png"), 900, 900);
                    }
                    UnityEngine.Object.DestroyImmediate(go);
                }
                File.WriteAllText(Path.Combine(outDir, "pose_captures.txt"), log.ToString());

                // ---------- 360°: 8 direções relativas à câmera do jogo + giro em círculo + reversão 180°
                var dirLog = new StringBuilder();
                foreach (var r in runs)
                {
                    if (r.tag.StartsWith("aelira") && !r.tag.EndsWith("run")) continue;
                    CaptureDirectionSheet(cam, p0, r.clip, r.female, Path.Combine(outDir, $"dir8_{r.tag}.png"), dirLog, r.tag);
                }
                CaptureTurnSequences(cam, p0, runs[0].clip, false, outDir, dirLog, runs[0].tag);
                CaptureTurnSequences(cam, p0, runs[1].clip, false, outDir, dirLog, runs[1].tag);
                File.WriteAllText(Path.Combine(outDir, "dir360_metrics.txt"), dirLog.ToString());
                if ((Environment.GetEnvironmentVariable("PD_RUNCOL_PHASE") ?? "antes") == "depois")
                {
                    // Refaz as folhas do ANTES (clips antigos) sem o NPC/placeholder que aparecia no spawn.
                    string antes = Path.Combine(Path.GetDirectoryName(outDir), "antes");
                    var oldLog = new StringBuilder();
                    CaptureDirectionSheet(cam, p0, "Sword_and_Shield_Pack_sword and shield run", false, Path.Combine(antes, "dir8_kael_bainha_run.png"), oldLog, "kael_bainha_run");
                    CaptureDirectionSheet(cam, p0, "Sword_and_Shield_Pack_sword and shield walk", false, Path.Combine(antes, "dir8_kael_bainha_walk.png"), oldLog, "kael_bainha_walk");
                    CaptureDirectionSheet(cam, p0, "Sword_and_Shield_Pack_sword and shield run", true, Path.Combine(antes, "dir8_aelira_bainha_run.png"), oldLog, "aelira_bainha_run");
                    CaptureTurnSequences(cam, p0, "Sword_and_Shield_Pack_sword and shield run", false, antes, oldLog, "kael_bainha_run");
                    File.WriteAllText(Path.Combine(antes, "dir360_metrics_refeito.txt"), oldLog.ToString());
                }

                // ---------- gizmo de colliders da zona A
                var overlays = BuildColliderOverlays(scene);
                overlays.AddRange(BuildGridOverlays());
                try
                {
                    Bounds walk = new Bounds(p0, Vector3.one);
                    foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                        if (mr.name.StartsWith("ZA_Chao_", StringComparison.Ordinal)) walk.Encapsulate(mr.bounds);
                    cam.orthographic = true;
                    cam.orthographicSize = Mathf.Max(walk.extents.x, walk.extents.z) * 0.75f;
                    cam.transform.position = walk.center + Vector3.up * 220f;
                    cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    cam.farClipPlane = 600f;
                    Render(cam, Path.Combine(outDir, "gizmo_zonaA_topo.png"), 1600, 1600);
                    cam.orthographic = false; cam.fieldOfView = 40f;
                    foreach (var (n, focus) in GizmoFocus(p0))
                    {
                        cam.transform.position = focus + new Vector3(0f, 16f, -16f);
                        cam.transform.LookAt(focus);
                        Render(cam, Path.Combine(outDir, $"gizmo_zonaA_{n}.png"), 1600, 1000);
                    }
                }
                finally { foreach (var o in overlays) if (o != null) UnityEngine.Object.DestroyImmediate(o); }
            }
            finally { UnityEngine.Object.DestroyImmediate(camGo); }
        }

        private const float GameCamYaw = -35f, GameCamPitch = 38f;
        private static readonly string[] DirNames = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        private static void PlaceGameCam(Camera cam, Vector3 focus, float dist)
        {
            Quaternion rot = Quaternion.Euler(GameCamPitch, GameCamYaw, 0f);
            cam.orthographic = false; cam.fieldOfView = 30f;
            cam.transform.position = focus - rot * Vector3.forward * dist;
            cam.transform.LookAt(focus + Vector3.up * 0.95f);
        }

        private static Texture2D Grab(Camera cam, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture; var act = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.Render(); cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                return tex;
            }
            finally { cam.targetTexture = prev; RenderTexture.active = act; RenderTexture.ReleaseTemporary(rt); }
        }

        private static void SaveSheet(List<Texture2D> tiles, int cols, string file)
        {
            if (tiles.Count == 0) return;
            int tw = tiles[0].width, th = tiles[0].height, rows = (tiles.Count + cols - 1) / cols;
            var sheet = new Texture2D(tw * cols, th * rows, TextureFormat.RGB24, false);
            var fill = new Color32[tw * cols * th * rows];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(16, 16, 20, 255);
            sheet.SetPixels32(fill);
            for (int i = 0; i < tiles.Count; i++)
            {
                int cx = i % cols, cy = rows - 1 - i / cols;
                sheet.SetPixels(cx * tw, cy * th, tw, th, tiles[i].GetPixels());
                UnityEngine.Object.DestroyImmediate(tiles[i]);
            }
            sheet.Apply();
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
        }

        private static float TorsoTwist(Animator anim, out float hipVsRoot, out float lean)
        {
            Transform root = anim.transform;
            Vector3 up = Vector3.up;
            Vector3 hr = Vector3.ProjectOnPlane(anim.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position, up);
            Vector3 sr = Vector3.ProjectOnPlane(anim.GetBoneTransform(HumanBodyBones.RightUpperArm).position - anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position, up);
            Vector3 hf = Vector3.Cross(hr, up), cf = Vector3.Cross(sr, up);
            hipVsRoot = Vector3.SignedAngle(root.forward, hf, up);
            Vector3 sp = anim.GetBoneTransform(HumanBodyBones.Neck).position - anim.GetBoneTransform(HumanBodyBones.Hips).position;
            lean = Mathf.Atan2(Vector3.Dot(sp, root.right), Vector3.Dot(sp, up)) * Mathf.Rad2Deg;
            return Vector3.SignedAngle(hf, cf, up);
        }

        /// <summary>8 direções (N = para longe da câmera do jogo, yaw -35°, pitch 38°), mesma fase de passada.</summary>
        private static void CaptureDirectionSheet(Camera cam, Vector3 p0, string clipName, bool female, string file, StringBuilder log, string tag)
        {
            var go = SpawnHero(female); var c = Clip(clipName);
            if (go == null || c == null) { log.AppendLine($"{tag}: faltando {clipName}"); if (go) UnityEngine.Object.DestroyImmediate(go); return; }
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, female ? 1.72f : 1.86f);
            var anim = go.GetComponentInChildren<Animator>(true);
            var tiles = new List<Texture2D>();
            log.AppendLine($"== {tag} ({clipName}) 8 direções: twist tronco-quadril / quadril-vs-rumo / inclinação lateral (graus, fase 0.3)");
            for (int i = 0; i < 8; i++)
            {
                float yaw = GameCamYaw + i * 45f;
                go.transform.SetPositionAndRotation(p0, Quaternion.Euler(0f, yaw, 0f));
                SamplePose(anim, c, c.length * 0.3f);
                float tw = TorsoTwist(anim, out float hip, out float lean);
                log.AppendLine($"  {DirNames[i],-2} yaw={Inv(yaw)} twist={Inv(tw)} quadril={Inv(hip)} lean={Inv(lean)}");
                PlaceGameCam(cam, p0, 6f);
                tiles.Add(Grab(cam, 420, 420));
            }
            SaveSheet(tiles, 4, file);
            UnityEngine.Object.DestroyImmediate(go);
        }

        /// <summary>
        /// Simula o giro do runtime (KharDunSceneRuntimeController: rotation = Slerp(rot, LookRotation(passo), dt*14))
        /// em um círculo de 5 m e numa reversão de 180°, a 9 m/s, 60 fps; captura 12 quadros de cada.
        /// </summary>
        private static void CaptureTurnSequences(Camera cam, Vector3 p0, string clipName, bool female, string outDir, StringBuilder log, string tag)
        {
            var go = SpawnHero(female); var c = Clip(clipName);
            if (go == null || c == null) { if (go) UnityEngine.Object.DestroyImmediate(go); return; }
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, female ? 1.72f : 1.86f);
            var anim = go.GetComponentInChildren<Animator>(true);
            const float dt = 1f / 60f, speed = 9f;
            foreach (string kind in new[] { "circulo", "reversao180" })
            {
                var tiles = new List<Texture2D>();
                Vector3 pos = p0; Quaternion rot = Quaternion.Euler(0f, 90f, 0f);
                float t = 0f, maxMis = 0f, maxTw = 0f, maxLean = 0f;
                int frames = kind == "circulo" ? 210 : 96;
                for (int f = 0; f < frames; f++)
                {
                    Vector3 dir;
                    if (kind == "circulo") { float a = f * dt * speed / 5f; dir = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)); }
                    else dir = f < 36 ? Vector3.right : Vector3.left;
                    pos += dir * speed * dt;
                    rot = Quaternion.Slerp(rot, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(dt * 14f));
                    go.transform.SetPositionAndRotation(pos, rot);
                    t += dt * HeroRunPlaybackFor(c, speed);
                    SamplePose(anim, c, t % c.length);
                    float tw = TorsoTwist(anim, out _, out float lean);
                    float mis = Vector3.Angle(go.transform.forward, dir);
                    maxMis = Mathf.Max(maxMis, mis); maxTw = Mathf.Max(maxTw, Mathf.Abs(tw)); maxLean = Mathf.Max(maxLean, Mathf.Abs(lean));
                    bool snap = kind == "circulo" ? f % 18 == 0 && tiles.Count < 12 : (f >= 30 && f % 5 == 0 && tiles.Count < 12);
                    if (snap) { PlaceGameCam(cam, pos, 9f); tiles.Add(Grab(cam, 380, 380)); }
                }
                SaveSheet(tiles, 6, Path.Combine(outDir, $"giro_{kind}_{tag}.png"));
                log.AppendLine($"== giro {kind} {tag}: maxTwist={Inv(maxTw)} maxLean={Inv(maxLean)} maxDesalinhamentoRumo={Inv(maxMis)}");
            }
            UnityEngine.Object.DestroyImmediate(go);
        }

        private static float HeroRunPlaybackFor(AnimationClip c, float groundSpeed)
        {
            // passada medida pela velocidade média do quadril no clip (bake no pose deixa o clip no lugar)
            float v = c.averageSpeed.magnitude;
            if (v < 0.5f) return 1.3f;
            return Mathf.Clamp(groundSpeed / v, 0.6f, 2.5f);
        }

        private static IEnumerable<(string, Vector3)> GizmoFocus(Vector3 spawn)
        {
            yield return ("spawn", spawn);
            var ship = GameObject.Find("ZA_Nave_Queda");
            if (ship != null)
            {
                var rs = ship.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) if (r is MeshRenderer) b.Encapsulate(r.bounds); yield return ("nave", b.center); }
            }
            var cr = GameObject.Find("ZA_Cristais_EntradaCaverna");
            if (cr != null && cr.transform.childCount > 0) yield return ("cristais", cr.transform.GetChild(0).position);
        }

        /// <summary>Grid da zona A: vermelho = célula NÃO andável (parede do grid), laranja = andável mas bloqueada por prop (A*).</summary>
        private static List<GameObject> BuildGridOverlays()
        {
            var list = new List<GameObject>();
            var g = PlanetDiscover.Core.Story.KharDunCenarioAGridData.Build();
            var nav = new PlanetDiscover.Core.Navigation.WalkGridNavGraph(PlanetDiscover.Core.Story.KharDunCenarioAGridData.Width, PlanetDiscover.Core.Story.KharDunCenarioAGridData.Height,
                PlanetDiscover.Core.Story.KharDunCenarioAGridData.TileSizeMeters, PlanetDiscover.Core.Story.KharDunCenarioAGridData.HeightStepMeters, (x, y) => g.Walkable[x, y], (x, y) => g.ElevationSteps[x, y]);
            WalkGridPropOccupancy.Refresh(nav);
            var red = OverlayMat(new Color(1f, 0f, 0f, 0.22f));
            var orange = OverlayMat(new Color(1f, 0.55f, 0f, 0.55f));
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            float ts = nav.TileSize * 0.94f;
            for (int y = 0; y < nav.Height; y++)
            for (int x = 0; x < nav.Width; x++)
            {
                Material m = !nav.IsTerrainWalkable(x, y) ? red : (nav.IsPropBlocked(x, y) ? orange : null);
                if (m == null) continue;
                var go = new GameObject("RunCol_Grid");
                go.hideFlags = HideFlags.DontSave;
                go.AddComponent<MeshFilter>().sharedMesh = cube;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
                go.transform.position = new Vector3(nav.CellCenterX(x), nav.CellWorldY(x, y) + 0.2f, nav.CellCenterZ(y));
                go.transform.localScale = new Vector3(ts, 0.05f, ts);
                list.Add(go);
            }
            return list;
        }

        private static Material OverlayMat(Color c)
        {
            var m = new Material(Shader.Find("Hidden/Internal-Colored"));
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_Cull", (int)CullMode.Off); m.SetInt("_ZWrite", 0); m.SetInt("_ZTest", (int)CompareFunction.Always);
            m.SetColor("_Color", c); m.renderQueue = 4000;
            return m;
        }

        /// <summary>Ciano = collider de prop sólido; vermelho = plantinha/rasteiro com collider (errado); magenta = sólido SEM collider (bounds).</summary>
        private static List<GameObject> BuildColliderOverlays(Scene scene)
        {
            var list = new List<GameObject>();
            var ok = OverlayMat(new Color(0f, 1f, 1f, 0.45f));
            var bad = OverlayMat(new Color(1f, 0.1f, 0.1f, 0.6f));
            var miss = OverlayMat(new Color(1f, 0f, 1f, 0.5f));
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"), sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx"), capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            GameObject Add(Mesh m, Matrix4x4 trs, Material mat)
            {
                var g = new GameObject("RunCol_Overlay");
                g.hideFlags = HideFlags.DontSave;
                g.AddComponent<MeshFilter>().sharedMesh = m;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
                g.transform.position = trs.GetColumn(3);
                g.transform.rotation = trs.rotation;
                g.transform.localScale = trs.lossyScale;
                list.Add(g); return g;
            }
            foreach (var u in CollectUnits(scene))
            {
                var cat = SolidWorldPropColliders.CategoryFor(u.Go);
                if (cat == SolidWorldPropColliders.PropCollisionCategory.Ground) continue;
                bool solid = SolidWorldPropColliders.IsSolidCategory(cat);
                bool visualOnly = cat == SolidWorldPropColliders.PropCollisionCategory.PlantVisualOnly || cat == SolidWorldPropColliders.PropCollisionCategory.SmallClutter;
                if (u.Cols == 0)
                {
                    if (solid) Add(cube, Matrix4x4.TRS(u.B.center, Quaternion.identity, u.B.size), miss);
                    continue;
                }
                var mat = visualOnly ? bad : ok;
                foreach (var c in u.Go.GetComponentsInChildren<Collider>(false))
                {
                    if (!c.enabled || c.isTrigger) continue;
                    var t = c.transform;
                    switch (c)
                    {
                        case BoxCollider bc:
                            Add(cube, t.localToWorldMatrix * Matrix4x4.TRS(bc.center, Quaternion.identity, bc.size), mat); break;
                        case SphereCollider sc:
                            Add(sphere, t.localToWorldMatrix * Matrix4x4.TRS(sc.center, Quaternion.identity, Vector3.one * sc.radius * 2f), mat); break;
                        case CapsuleCollider cc:
                        {
                            Quaternion q = cc.direction == 0 ? Quaternion.Euler(0, 0, 90) : cc.direction == 2 ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
                            Add(capsule, t.localToWorldMatrix * Matrix4x4.TRS(cc.center, q, new Vector3(cc.radius * 2f, cc.height * 0.5f, cc.radius * 2f)), mat); break;
                        }
                        case MeshCollider mc when mc.sharedMesh != null:
                            Add(mc.sharedMesh, t.localToWorldMatrix, mat); break;
                    }
                }
            }
            return list;
        }
    }
}
