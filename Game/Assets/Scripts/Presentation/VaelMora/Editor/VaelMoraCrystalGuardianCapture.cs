using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.VaelMora;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Boss final da Fase 3: monta o prefab (material PBR + componente) e captura o boss ao lado do herói
    /// (17 m, ~10× o herói), vistas frente/lado/3/4 e quadros-chave de cada clipe; grava métricas (altura, pés) em JSON.
    /// Uso: -executeMethod PlanetDiscover.EditorTools.VaelMoraCrystalGuardianCapture.Run  (VG_CAP_DIR = saída)
    /// </summary>
    public static class VaelMoraCrystalGuardianCapture
    {
        public const string PrefabPath = "Assets/Resources/Prefabs/VaelMora/boss_guardiao_cristal.prefab";
        public const string MaterialPath = "Assets/Resources/Materials/VaelMora/boss_guardiao_cristal.mat";
        const int W = 900, H = 1000;

        [MenuItem("Planet Discover/Vael-Mora/Build Crystal Guardian Prefab")]
        public static void BuildPrefab()
        {
            var model = Resources.Load<GameObject>(VaelMoraCrystalGuardianBoss.ModelResourcePath);
            if (model == null) throw new IOException("FBX do boss ausente");
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath)); Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var built = VaelMoraCrystalGuardianBoss.BuildMaterial();
            if (mat == null) { AssetDatabase.CreateAsset(built, MaterialPath); mat = built; }
            else { mat.shader = built.shader; mat.CopyPropertiesFromMaterial(built); mat.shaderKeywords = built.shaderKeywords; EditorUtility.SetDirty(mat); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            VaelMoraCrystalGuardianBoss.ApplyMaterial(go, mat);
            if (go.GetComponent<VaelMoraCrystalGuardianBoss>() == null) go.AddComponent<VaelMoraCrystalGuardianBoss>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
        }

        public static void Run()
        {
            int code = 0;
            try { Capture(); } catch (System.Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static void Capture()
        {
            string dir = System.Environment.GetEnvironmentVariable("VG_CAP_DIR") ?? "/var/tmp/phase3_assets/caps/unity";
            Directory.CreateDirectory(dir);
            BuildPrefab();
            AssetDatabase.Refresh();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(40f, 150f, 0f); sun.shadows = LightShadows.Soft;
            var fill = new GameObject("Rim").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.7f; fill.color = new Color(0.55f, 0.65f, 1f);
            fill.transform.rotation = Quaternion.Euler(20f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.38f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.transform.localScale = Vector3.one * 6f;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")); gm.SetColor("_BaseColor", new Color(0.22f, 0.22f, 0.25f)); ground.GetComponent<Renderer>().sharedMaterial = gm;
            for (int i = -10; i <= 10; i++)
            {   // linhas de 1 m para ler escala/pés
                var l = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(l.GetComponent<Collider>());
                l.transform.position = new Vector3(i, 0.005f, 0f); l.transform.localScale = new Vector3(0.02f, 0.01f, 20f);
                var lm = new Material(gm); lm.SetColor("_BaseColor", i == 0 ? new Color(0.6f, 0.2f, 0.2f) : new Color(0.35f, 0.35f, 0.4f)); l.GetComponent<Renderer>().sharedMaterial = lm;
            }

            var boss = VaelMoraCrystalGuardianBoss.Spawn(null, Vector3.zero, Quaternion.identity);
            if (boss == null) throw new IOException("Spawn do boss falhou");
            var heroPrefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            GameObject hero = null;
            if (heroPrefab != null)
            {
                hero = Object.Instantiate(heroPrefab); hero.name = "Hero_Ref";
                hero.transform.position = new Vector3(7.5f, 0f, 5.5f); hero.transform.rotation = Quaternion.LookRotation(new Vector3(-7.5f, 0f, -5.5f));
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(hero.transform, HeroRuntimeSpawnAndLocomotion.DefaultMaleHeightMeters);
            }

            var sb = new StringBuilder("{\n");
            var anim = boss.Anim;
            Sample(boss, VaelMoraCrystalGuardianBoss.Idle, 0f);
            var bb = Bounds(boss.gameObject);
            float heroH = hero != null ? Bounds(hero).size.y : -1f;
            float heroMin = hero != null ? Bounds(hero).min.y : 0f;
            var tf = boss.transform;
            var front = Find(tf, "handC.L"); var staff = Find(tf, "handA.L");
            sb.AppendFormat("\"bossHeight\":{0:F3},\"bossMinY\":{1:F3},\"heroHeight\":{2:F3},\"heroMinY\":{3:F3},\"ratio\":{4:F3},\n", bb.size.y, bb.min.y, heroH, heroMin, heroH > 0 ? bb.size.y / heroH : 0f);
            if (front != null) sb.AppendFormat("\"claspedHandLocal\":\"{0}\",\"staffHandLocal\":\"{1}\",\n", tf.InverseTransformPoint(front.position).ToString("F3"), staff != null ? tf.InverseTransformPoint(staff.position).ToString("F3") : "-");
            var lod = boss.GetComponentInChildren<LODGroup>();
            sb.AppendFormat("\"lodCount\":{0},\n", lod != null ? lod.lodCount : 0);
            foreach (var smr in boss.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                sb.AppendFormat("\"tris_{0}\":{1},\n", smr.name, smr.sharedMesh != null ? smr.sharedMesh.triangles.Length / 3 : 0);

            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.fieldOfView = 35f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.07f, 0.07f, 0.1f);
            float hgt = bb.size.y;
            void Shot(string name, float yawDeg, float dist, float lookY)
            {
                var dirv = Quaternion.Euler(0f, yawDeg, 0f) * Vector3.forward;
                cam.transform.position = new Vector3(2f, lookY, 1f) + dirv * dist + Vector3.up * 0.6f;
                cam.transform.LookAt(new Vector3(2f, lookY, 1f));
                Render(cam, Path.Combine(dir, name + ".png"));
            }
            Shot("view_front", 0f, hgt * 2.1f, hgt * 0.5f);
            Shot("view_side", 90f, hgt * 2.1f, hgt * 0.5f);
            Shot("view_34", 35f, hgt * 2.1f, hgt * 0.5f);
            Shot("feet_close", 20f, hgt * 0.55f, hgt * 0.06f);
            if (hero != null) hero.SetActive(false);

            var keyFrames = new Dictionary<string, int[]>
            {
                { "Intro", new[] { 0, 38, 80, 112 } }, { "Idle", new[] { 0, 45 } }, { "Walk", new[] { 0, 12, 24, 36 } },
                { "Attack_Chuva", new[] { 8, 24, 39 } }, { "Attack_Feixe", new[] { 10, 28, 40 } }, { "Attack_Onda", new[] { 10, 26, 38 } },
                { "Attack_Varredura", new[] { 12, 24 } }, { "Cast", new[] { 15 } }, { "Hit", new[] { 3 } }, { "Stagger", new[] { 16 } },
                { "Death", new[] { 26, 64, 98, 120 } }, { "Attack_Sentenca", new[] { 12, 30 } }, { "Attack_Estase", new[] { 15, 45 } },
                { "Kneel", new[] { 20, 60 } }, { "Bow", new[] { 30, 90 } },
            };
            var footL = Find(tf, "foot.L"); var footR = Find(tf, "foot.R");
            float restFoot = 0f;
            Sample(boss, "Idle", 0f); if (footL != null) restFoot = (footL.position.y + footR.position.y) * 0.5f;
            sb.AppendFormat("\"restAnkleY\":{0:F3},\n\"clips\":{{\n", restFoot);
            bool first = true;
            foreach (var kv in keyFrames)
            {
                if (anim[kv.Key] == null) { sb.AppendFormat("{0}\"{1}\":\"MISSING\"", first ? "" : ",\n", kv.Key); first = false; continue; }
                float len = anim[kv.Key].clip.length; float minAnk = 99f, maxAnk = -99f, minVert = 99f, minSole = 99f;
                for (float t = 0f; t <= len + 1e-4f; t += 1f / 15f)
                {
                    Sample(boss, kv.Key, t);
                    if (footL != null) { float a = Mathf.Min(footL.position.y, footR.position.y); minAnk = Mathf.Min(minAnk, a); maxAnk = Mathf.Max(maxAnk, Mathf.Max(footL.position.y, footR.position.y)); }
                    minVert = Mathf.Min(minVert, MinVertexY(boss.gameObject));
                    if (footL != null) minSole = Mathf.Min(minSole, MinVertexNear(boss.gameObject, footL.position, footR.position, 0.17f * VaelMoraCrystalGuardianBoss.WorldScale));
                }
                sb.AppendFormat("{0}\"{1}\":{{\"len\":{2:F2},\"ankleMin\":{3:F3},\"ankleMax\":{4:F3},\"minVertexY\":{5:F3},\"soleMinY\":{6:F3} }}", first ? "" : ",\n", kv.Key, len, minAnk, maxAnk, minVert, minSole);
                first = false;
                foreach (int f in kv.Value)
                {
                    Sample(boss, kv.Key, f / 30f);
                    Shot($"clip_{kv.Key}_{f:000}", 35f, hgt * 2.1f, hgt * 0.5f);
                }
            }
            sb.Append("\n},\n");
            CaptureFight(dir, sb, heroPrefab);
            sb.Append("\"done\":true\n}\n");
            File.WriteAllText(Path.Combine(dir, "metrics.json"), sb.ToString());
            Debug.Log("[VG_CAP] OK " + dir);
        }

        sealed class CapHost : IVaelBossHost
        {
            public Vector3 Feet; public Camera Cam; public float Dmg;
            public Vector3 HeroFeet => Feet; public bool HeroInvulnerable => false;
            public void DamageHero(float p, Vector3 from) => Dmg += p;
            public Camera Camera => Cam; public PlanetDiscover.Core.GameLanguage Language => PlanetDiscover.Core.GameLanguage.BR;
        }

        /// <summary>Luta com arena proxy: cada skill em momentos-chave (VFX da arte do Mayke + HUD + legendas), câmera larga fixa.</summary>
        static void CaptureFight(string dir, StringBuilder sb, GameObject heroPrefab)
        {
            foreach (var b in Object.FindObjectsByType<VaelMoraCrystalGuardianBoss>(FindObjectsSortMode.None)) Object.DestroyImmediate(b.gameObject);
            var root = new GameObject("FightRoot");
            var arena = VaelArenaProxy.Build(root.transform, Vector3.zero);
            var cam = Object.FindAnyObjectByType<Camera>();
            cam.fieldOfView = 62f;
            var host = new CapHost { Feet = new Vector3(4f, 0f, 14f), Cam = cam };
            var p = VaelBossPresenter.Create(arena, host, root.transform);
            GameObject hero = null;
            if (heroPrefab != null)
            {
                hero = Object.Instantiate(heroPrefab); HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(hero.transform, HeroRuntimeSpawnAndLocomotion.DefaultMaleHeightMeters);
            }
            p.Begin();
            void Place(Vector3 feet)
            {
                host.Feet = feet; if (hero != null) { hero.transform.position = feet; hero.transform.rotation = Quaternion.LookRotation(-new Vector3(feet.x, 0, feet.z)); }
                var back = new Vector3(feet.x, 0f, feet.z).normalized; if (back.sqrMagnitude < 0.01f) back = Vector3.forward;
                cam.transform.position = feet + back * 16f + Vector3.up * 11f;
                cam.transform.LookAt(new Vector3(0f, 7f, 0f));
            }
            void Advance(float sec) { for (float t = 0; t < sec; t += 1f / 30f) { p.Tick(1f / 30f); p.Vfx.Step(1f / 30f); var a = p.Model != null ? p.Model.Anim : null; if (a != null && p.Model.Current != null && a[p.Model.Current] != null) { var st = a[p.Model.Current]; st.time += st.speed / 30f; st.clip.SampleAnimation(a.gameObject, Mathf.Repeat(st.time, st.clip.length)); } } Canvas.ForceUpdateCanvases(); }
            var shots = new (VaelSkill skill, Vector3 feet, float[] at)[]
            {
                (VaelSkill.EcoDoPassado, new Vector3(6f, 0f, 14f), new[] { 0.7f, 1.1f, 3.6f }),
                (VaelSkill.SentencaDoFuturo, new Vector3(-8f, 0f, 13f), new[] { 1.2f, 2.35f, 4.2f }),
                (VaelSkill.PenduloDaMandala, new Vector3(3f, 0f, 16f), new[] { 1.3f, 2.6f, 4.2f }),
                (VaelSkill.MaosDosNichos, new Vector3(0f, 0f, 18f), new[] { 0.5f, 2.2f, 4.5f }),
                (VaelSkill.EstaseDasCostelas, new Vector3(-5f, 0f, 15f), new[] { 1.4f, 3.2f, 4.05f }),
                (VaelSkill.Especial, new Vector3(4f, 0f, 15f), new[] { 2.0f, 5.0f, 10.65f, 11.6f }),
                (VaelSkill.Porrada, new Vector3(2f, 0f, 7f), new[] { 0.6f, 0.95f }),
                (VaelSkill.Cajado, new Vector3(-6f, 0f, 20f), new[] { 0.7f, 1.05f }),
            };
            foreach (var sh in shots)
            {
                Place(sh.feet); Advance(0.3f);
                p.Fight.ForceSkill(sh.skill, null); p.Model?.PlaySkill(sh.skill);
                if (sh.skill == VaelSkill.Especial) { p.Fight.ForceSkill(VaelSkill.Especial, null); }
                float t = 0f;
                foreach (var at in sh.at) { Advance(at - t); t = at; Render(cam, Path.Combine(dir, $"fight_{sh.skill}_{at:0.00}.png")); }
                Advance(1.5f);
            }
            // Estase interrompida no cristal → ajoelha 4 s (recuperação da animação)
            p.Fight.ForceSkill(VaelSkill.EstaseDasCostelas, null); p.Model?.PlaySkill(VaelSkill.EstaseDasCostelas); Advance(VaelBossFight.StasisWindup + 0.5f);
            p.HeroStrike(60, false, new Vector3(-6f, 0f, 20f), 3f, true);
            Place(new Vector3(2f, 0f, 9f)); Advance(0.8f); Render(cam, Path.Combine(dir, "fight_Kneel.png"));
            sb.AppendFormat("\"fight\":{{\"heroDamagePerMil\":{0:F0},\"vfxActive\":{1},\"budget\":{2:F2},\"lock\":\"{3}\"}},\n", host.Dmg, VaelVfx.ActiveCount, VaelVfx.LastBudgetScale, p.Lock);
        }

        static void Sample(VaelMoraCrystalGuardianBoss b, string clip, float t)
        {
            var st = b.Anim[clip]; if (st == null) return;
            st.clip.SampleAnimation(b.Anim.gameObject, Mathf.Min(t, st.clip.length));
        }

        static Transform Find(Transform root, string n)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        static float MinVertexY(GameObject go)
        {
            float m = 99f;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.name.EndsWith("LOD2")) continue; // amostra barata (mesma pele por transferência)
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                var l2w = smr.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) m = Mathf.Min(m, l2w.MultiplyPoint3x4(v).y);
                Object.DestroyImmediate(mesh);
            }
            return m;
        }

        /// <summary>Menor Y dos vértices (LOD0) a até r (horizontal) de cada pé — "sola" para checar pés no chão sem a barra do manto.</summary>
        static float MinVertexNear(GameObject go, Vector3 fl, Vector3 fr, float r)
        {
            float m = 99f, r2 = r * r;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.name.EndsWith("LOD2")) continue;
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                var l2w = smr.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var w = l2w.MultiplyPoint3x4(v);
                    float a = (w.x - fl.x) * (w.x - fl.x) + (w.z - fl.z) * (w.z - fl.z), b = (w.x - fr.x) * (w.x - fr.x) + (w.z - fr.z) * (w.z - fr.z);
                    if ((a < r2 || b < r2) && w.y < fl.y + r) m = Mathf.Min(m, w.y);
                }
                Object.DestroyImmediate(mesh);
            }
            return m;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = default; bool any = false;
            foreach (var r in rs)
            {
                Bounds rb;
                if (r is SkinnedMeshRenderer smr)
                {
                    if (!smr.name.EndsWith("LOD0") && smr.name.Contains("LOD")) continue;
                    var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                    var l2w = smr.transform.localToWorldMatrix; var vs = mesh.vertices;
                    rb = new Bounds(l2w.MultiplyPoint3x4(vs[0]), Vector3.zero); foreach (var v in vs) rb.Encapsulate(l2w.MultiplyPoint3x4(v));
                    Object.DestroyImmediate(mesh);
                }
                else rb = r.bounds;
                if (!any) { b = rb; any = true; } else b.Encapsulate(rb);
            }
            return b;
        }

        static void Render(Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            // No editor em batch a pele não é refeita entre amostragens: renderiza a malha assada (LOD0) no lugar do SkinnedMeshRenderer.
            var baked = new List<(SkinnedMeshRenderer smr, GameObject go, Mesh mesh)>();
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                if (!smr.enabled || !smr.gameObject.activeInHierarchy || smr.GetComponentInParent<VaelMoraCrystalGuardianBoss>() == null) continue;
                var m = new Mesh(); smr.BakeMesh(m, true);
                var g = new GameObject("baked"); g.transform.SetParent(smr.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                bool lod0 = smr.name.EndsWith("LOD0") || !smr.name.Contains("LOD");
                g.SetActive(lod0); smr.enabled = false; baked.Add((smr, g, m));
            }
            cam.targetTexture = rt; cam.Render();
            foreach (var b in baked) { b.smr.enabled = true; Object.DestroyImmediate(b.go); Object.DestroyImmediate(b.mesh); }
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
