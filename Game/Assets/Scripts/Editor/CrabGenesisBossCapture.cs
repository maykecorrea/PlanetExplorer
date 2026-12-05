using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// feat/boss-genese — capturas em batchmode do 1º Boss (Devorador de Crosta) com o Cristal da Gênese Viva.
    /// Unity -batchmode -executeMethod PlanetDiscover.Editor.CrabGenesisBossCapture.Run  (saída: $PD_BOSS_CAPS ou /var/tmp/boss_caps)
    /// PD_BOSS_ONLY=probe|idle|telegraph|roots|nodes|core|skill limita as seções.
    /// </summary>
    public static class CrabGenesisBossCapture
    {
        private const int W = 1280, H = 720;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static Camera _cam;
        private static readonly List<UnityEngine.Object> Spawned = new List<UnityEngine.Object>();
        private static readonly StringBuilder Log = new StringBuilder();
        private static string _out;

        public static void Run()
        {
            _out = Env("PD_BOSS_CAPS", "/var/tmp/boss_caps");
            int code = 0;
            try
            {
                Directory.CreateDirectory(_out);
                SetupStage();
                SkillWorldVfx.AllowEditModeForTests = true;
                Section("probe", Probe);
                Section("hmap", HeightProbe);
                Section("mats", EnsureMaterialAssets);
                Section("idle", CapIdle);
                Section("telegraph", CapTelegraph);
                Section("roots", CapRoots);
                Section("claw", CapClaw);
                Section("nodes", CapNodes);
                Section("core", CapCore);
                Section("stagger", CapStagger);
                Section("skill", CapSkill);
                Section("icons", CapIcons);
                File.WriteAllText(Path.Combine(_out, "capture_log.txt"), Log.ToString());
                Debug.Log("[BossGenese] OK\n" + Log);
            }
            catch (Exception ex) { Debug.LogException(ex); code = 1; }
            finally { SkillWorldVfx.AllowEditModeForTests = false; foreach (var o in Spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static string Env(string k, string d) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

        private static void Section(string name, Action a)
        {
            string only = Environment.GetEnvironmentVariable("PD_BOSS_ONLY");
            if (!string.IsNullOrEmpty(only) && only.IndexOf(name, StringComparison.Ordinal) < 0) { Log.AppendLine("[pulado] " + name); return; }
            try { a(); Log.AppendLine("[ok] " + name); }
            catch (Exception ex) { Log.AppendLine("[FALHA] " + name + ": " + ex); Debug.LogException(ex); }
        }

        private static void SetupStage()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("BossCapCam", typeof(Camera));
            _cam = camGo.GetComponent<Camera>();
            _cam.fieldOfView = 40f; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 400f;
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.02f, 0.025f, 0.035f); _cam.allowHDR = true;
            var key = new GameObject("BossCapKey", typeof(Light)).GetComponent<Light>();
            key.type = LightType.Directional; key.intensity = 0.9f; key.color = new Color(1f, 0.9f, 0.8f);
            key.transform.rotation = Quaternion.Euler(52f, -35f, 0f); key.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.15f, 0.2f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CapFloor"; floor.transform.localScale = Vector3.one * 8f;
            var fm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            fm.SetColor("_BaseColor", new Color(0.16f, 0.13f, 0.12f)); fm.SetFloat("_Smoothness", 0.15f);
            floor.GetComponent<Renderer>().sharedMaterial = fm;
            Spawned.Add(camGo); Spawned.Add(key.gameObject); Spawned.Add(floor);
            var camData = _cam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;
            var volGo = new GameObject("BossCapVolume");
            var vol = volGo.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = prof.Add<Bloom>(true); bloom.intensity.Override(1.1f); bloom.threshold.Override(0.95f); bloom.scatter.Override(0.72f);
            var tone = prof.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(0.35f);
            vol.sharedProfile = prof;
            Spawned.Add(volGo); Spawned.Add(prof);
            Shot(new Vector3(0, 5, -10), Vector3.zero, Path.Combine(Path.GetTempPath(), "boss_warmup.png"));
        }

        private static GameObject SpawnBoss()
        {
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + KharDunCrabRules.BossAssetId);
            if (prefab == null) throw new Exception("FBX do Boss ausente");
            var go = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            go.name = KharDunCrabRules.BossObjectName;
            Spawned.Add(go);
            SectionObjs.Add(go); // o próximo ClearSection remove (inclusive os Boss das sondagens)
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, 5.8f);
            KharDunCrabMaterials.ApplyBossMaterial(go);
            SampleClip(go, CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.Idle), 0.3f);
            float foot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            go.transform.position = new Vector3(0f, foot, 0f);
            return go;
        }

        private static void SampleClip(GameObject go, string clipName, float t)
        {
            var anim = go.GetComponentInChildren<Animation>(true);
            if (anim == null) return;
            AnimationClip clip = anim.GetClip(clipName);
            if (clip == null)
                foreach (AnimationState st in anim) if (st != null && st.name.IndexOf(clipName, StringComparison.OrdinalIgnoreCase) >= 0) { clip = st.clip; break; }
            if (clip != null) clip.SampleAnimation(anim.gameObject, Mathf.Min(t, clip.length));
        }

        private static void Probe()
        {
            var go = SpawnBoss();
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            Log.AppendLine(string.Format(Inv, "bounds c={0} s={1} scale={2}", b.center, b.size, go.transform.localScale));
            foreach (var t in go.GetComponentsInChildren<Transform>())
                Log.AppendLine(string.Format(Inv, "  bone {0,-18} parent={1,-16} pos={2}", t.name, t.parent != null ? t.parent.name : "-", t.position.ToString("F2")));
            Vector3 c = b.center;
            Shot(c + new Vector3(0, 3, -16), c, P("probe_front.png"));
            Shot(c + new Vector3(16, 4, 0), c, P("probe_side.png"));
            Shot(c + new Vector3(0, 18, -0.5f), c, P("probe_top.png"));
            Shot(c + new Vector3(-11, 9, -11), c, P("probe_34.png"));
        }

        /// <summary>Mapa de altura da carapaça (máx. y por célula de 0,25 m) para posicionar cristal e raízes nas fissuras.</summary>
        private static void HeightProbe()
        {
            var go = SpawnBoss();
            var spine = FindBone(go.transform, "Spine2");
            var pts = new List<Vector3>();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh(); smr.BakeMesh(m, true);
                var mtx = smr.transform.localToWorldMatrix;
                foreach (var v in m.vertices) pts.Add(mtx.MultiplyPoint3x4(v));
                UnityEngine.Object.DestroyImmediate(m);
            }
            Log.AppendLine("hmap verts=" + pts.Count + " spine2=" + (spine != null ? spine.position.ToString("F2") : "-"));
            const float cell = 0.25f; const int R = 14;
            var grid = new float[2 * R + 1, 2 * R + 1];
            for (int i = 0; i <= 2 * R; i++) for (int j = 0; j <= 2 * R; j++) grid[i, j] = -1f;
            Vector3 c = spine != null ? spine.position : Vector3.zero;
            foreach (var p in pts)
            {
                int ix = Mathf.RoundToInt((p.x - c.x) / cell) + R, iz = Mathf.RoundToInt((p.z - c.z) / cell) + R;
                if (ix < 0 || iz < 0 || ix > 2 * R || iz > 2 * R) continue;
                if (p.y > grid[ix, iz]) grid[ix, iz] = p.y;
            }
            for (int iz = 2 * R; iz >= 0; iz -= 1)
            {
                var sb = new StringBuilder(string.Format(Inv, "z{0,5:F2} ", (iz - R) * cell));
                for (int ix = 0; ix <= 2 * R; ix++) sb.Append(grid[ix, iz] < 0 ? " .." : string.Format(Inv, "{0,3}", Mathf.RoundToInt(grid[ix, iz] * 10f)));
                Log.AppendLine(sb.ToString());
            }
        }

        private static Transform FindBone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>Gera os .mat em Resources/VFX/BossGenesis (variantes URP Lit transparente/emissiva entram no build).</summary>
        private static void EnsureMaterialAssets()
        {
            const string dir = "Assets/Resources/VFX/BossGenesis";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Resources/VFX", "BossGenesis");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            WriteMat(dir + "/GenesisCrystal.mat", GenesisVfxKit.BuildCrystalMaterial(lit));
            WriteMat(dir + "/GenesisRootGold.mat", GenesisVfxKit.BuildRootMaterial(lit, true));
            WriteMat(dir + "/GenesisRootWhite.mat", GenesisVfxKit.BuildRootMaterial(lit, false));
            AssetDatabase.SaveAssets();
        }

        private static void WriteMat(string path, Material m)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) { Log.AppendLine("  mat existe " + path); return; }
            AssetDatabase.CreateAsset(m, path);
            Log.AppendLine("  mat criado " + path);
        }


        // ===================== Capturas do Boss da Gênese =====================

        private sealed class Stage
        {
            public GameObject Boss;
            public CrabBossCombatBrain Brain;
            public KharDunGenesisCrystalVisuals Vis;
            public KharDunGenesisArenaVfx Arena;
        }

        private static readonly List<GameObject> SectionObjs = new List<GameObject>();

        private static void ClearSection()
        {
            foreach (var o in SectionObjs) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            SectionObjs.Clear();
        }

        private static Stage NewStage(string clip = null, float clipT = 0.3f)
        {
            ClearSection();
            var st = new Stage();
            st.Boss = SpawnBoss();
            SectionObjs.Add(st.Boss);
            if (clip != null) SampleClip(st.Boss, clip, clipT);
            st.Brain = new CrabBossCombatBrain(6, 0f, 0f) { BoundsHalfExtent = 14f };
            st.Vis = st.Boss.AddComponent<KharDunGenesisCrystalVisuals>();
            st.Vis.Init(st.Brain);
            st.Arena = KharDunGenesisArenaVfx.Create(st.Brain.Genesis, (x, z) => 0f);
            st.Arena.BossCorePosition = () => st.Vis.CoreWorldPos;
            SectionObjs.Add(st.Arena.gameObject);
            return st;
        }

        private static GameObject Hero(Vector3 pos, Vector3 look)
        {
            var prefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            GameObject h;
            if (prefab != null)
            {
                h = UnityEngine.Object.Instantiate(prefab);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(h);
                foreach (var a in h.GetComponentsInChildren<Animator>(true)) a.enabled = false;
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(h.transform, 1.8f);
            }
            else h = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            foreach (var c in h.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            h.name = "CapHero";
            h.transform.position = pos;
            Vector3 d = look - pos; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) h.transform.rotation = Quaternion.LookRotation(d.normalized);
            SectionObjs.Add(h);
            return h;
        }

        private static void Settle(Stage st, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f)
            {
                st.Vis.Tick(0.05f);
                st.Arena.Tick(0.05f);
            }
            st.Vis.ForceSettle(0.05f);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.main.loop || ps.isPlaying) ps.Simulate(1.6f, true, true);
        }

        private static void CapIdle()
        {
            var st = NewStage();
            Settle(st, 1.5f);
            Vector3 core = st.Vis.CoreWorldPos;
            Shot(new Vector3(-9.5f, 7.5f, -9.5f), new Vector3(0f, 2.6f, 0f), P("01_idle_crystal_34.png"));
            Shot(core + new Vector3(-2.6f, 1.7f, -3.2f), core + Vector3.down * 0.25f, P("02_idle_crystal_closeup.png"));
            Shot(new Vector3(0f, 5.5f, 11f), new Vector3(0f, 2.8f, 0f), P("03_idle_front.png"));
            Log.AppendLine("  core=" + core.ToString("F2"));
        }

        private static void CapTelegraph()
        {
            var st = NewStage(CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.SeismicRootSlam), 0.35f);
            st.Brain.Genesis.BeginRootStrike(0f, 0f, 0f, 10f);
            st.Brain.Genesis.PulseAbilityGlow(2f);
            st.Brain.Genesis.RootStrike.TelegraphRemaining = st.Brain.Genesis.RootStrike.TelegraphTotal * 0.45f;
            Settle(st, 0.5f);
            Hero(new Vector3(0.4f, 0f, 9f), Vector3.zero);
            Shot(new Vector3(-10f, 9f, -6f), new Vector3(0f, 1.5f, 5f), P("04_telegraph_line_crystal_glow.png"));
            Shot(st.Vis.CoreWorldPos + new Vector3(-2.8f, 1.8f, -3.2f), st.Vis.CoreWorldPos + Vector3.down * 0.3f, P("05_telegraph_crystal_closeup.png"));
            // segundo golpe: leque
            st.Brain.Genesis.ResolveRootStrike(new (string, float, float)[0]);
            st.Brain.Genesis.DrainEvents();
            st.Brain.Genesis.BeginRootStrike(0f, 0f, 0f, 10f);
            st.Brain.Genesis.RootStrike.TelegraphRemaining = st.Brain.Genesis.RootStrike.TelegraphTotal * 0.3f;
            Settle(st, 0.2f);
            Shot(new Vector3(0f, 17f, -7f), new Vector3(0f, 0f, 5f), P("06_telegraph_cone_top.png"));
        }

        private static void CapRoots()
        {
            var st = NewStage(CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.SeismicRootSlam), 0.7f);
            var g = st.Brain.Genesis;
            g.BeginRootStrike(0f, 0f, 0f, 10f);
            var hero = Hero(new Vector3(0.3f, 0f, 8.5f), Vector3.zero);
            var ally = Hero(new Vector3(3.8f, 0f, 6.5f), Vector3.zero);
            g.ResolveRootStrike(new[] { ("hero", 0.3f, 8.5f), ("partner", 3.8f, 6.5f) });
            st.Arena.UnitPosition = id => id == "hero" ? hero.transform.position : (id == "partner" ? ally.transform.position : (Vector3?)null);
            st.Arena.EruptStrike(g.RootStrike);
            Settle(st, 0.55f);
            Shot(new Vector3(-8.5f, 6.5f, 1.5f), new Vector3(0.5f, 0.8f, 7.5f), P("07_roots_line_eruption_rooted.png"));
            Shot(hero.transform.position + new Vector3(-2.6f, 2.0f, -2.4f), hero.transform.position + Vector3.up * 0.9f, P("08_rooted_hero_cage.png"));
        }

        private static void CapClaw()
        {
            var st = NewStage();
            var g = st.Brain.Genesis;
            for (int i = 0; i < 60 && g.Claws[0].State == CrabClawState.Armored; i++) g.OnDamageApplied(st.Brain.MaxHp / 50, CrabHitZone.LeftClaw);
            g.Claws[0].RegenRemaining = CrabGenesisTuning.ClawRegenSeconds * 0.45f; // ~55% regenerada
            Settle(st, 0.3f);
            Vector3 c = st.Vis.ClawWorldPos(0);
            Shot(c + new Vector3(-3.2f, 1.6f, 3.4f), c + Vector3.down * 0.2f, P("09_claw_regen_weakpoint.png"));
            Shot(new Vector3(-8f, 5f, 8f), new Vector3(0f, 2.2f, 0.5f), P("10_claw_regen_wide.png"));
            g.OnDamageApplied(st.Brain.MaxHp / 10, CrabHitZone.LeftClaw); // foco cancela → decepada + Stagger
            Settle(st, 0.6f);
            Shot(c + new Vector3(-3.2f, 1.6f, 3.4f), c + Vector3.down * 0.2f, P("11_claw_severed_after_cancel.png"));
            Log.AppendLine($"  claw0={g.Claws[0].State} staggered={g.IsStaggered}");
        }

        private static void CapNodes()
        {
            var st = NewStage();
            var g = st.Brain.Genesis;
            g.UpdatePhase(st.Brain.MaxHp / 2, (x, z) => true, 0f, 0f, 14f, 0f, 0f);
            Settle(st, 1.8f);
            Shot(new Vector3(-16f, 17f, -16f), new Vector3(0f, 0f, 0f), P("12_phase2_nodes_overview.png"));
            var n = g.Nodes[0];
            Shot(new Vector3(n.X * 0.62f, 3.2f, n.Z * 0.62f), new Vector3(n.X, 1.0f, n.Z), P("13_vital_node_closeup.png"));
            Shot(st.Vis.CoreWorldPos + new Vector3(-2.8f, 1.8f, -3.2f), st.Vis.CoreWorldPos + Vector3.down * 0.3f, P("14_phase2_inner_tree_lit.png"));
            g.DamageNode(0, n.MaxHp);
            Settle(st, 0.8f);
            var hero = Hero(new Vector3(n.X + 0.8f, 0f, n.Z), Vector3.zero);
            Shot(new Vector3(n.X * 0.55f, 4.0f, n.Z * 0.55f), new Vector3(n.X, 0.4f, n.Z), P("15_node_destroyed_heal_pool.png"));
            Log.AppendLine($"  nodes={g.Nodes.Count} alive={g.AliveNodeCount} pools={g.Pools.Count} DR={g.NodeDamageReduction:0.00}");
        }

        private static void CapCore()
        {
            var st = NewStage(CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.CoreExposed), 0.4f);
            var g = st.Brain.Genesis;
            g.UpdatePhase(st.Brain.MaxHp / 2, (x, z) => true, 0f, 0f, 14f, 0f, 0f);
            g.UpdatePhase(st.Brain.MaxHp / 4, (x, z) => true, 0f, 0f, 14f, 0f, 0f);
            foreach (var n in g.Nodes) g.DamageNode(n.Index, n.MaxHp);
            g.Pools.Clear();
            g.OnChargeFinished();
            Settle(st, 1.2f);
            Shot(st.Vis.CoreWorldPos + new Vector3(-3.0f, 2.2f, -3.4f), st.Vis.CoreWorldPos + Vector3.down * 0.2f, P("16_phase3_core_exposed_closeup.png"));
            Shot(new Vector3(-9.5f, 7.5f, -9.5f), new Vector3(0f, 2.6f, 0f), P("17_phase3_core_exposed_34.png"));
        }

        private static void CapStagger()
        {
            var st = NewStage(CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.Staggered), 0.3f);
            st.Brain.Genesis.AddPosture(CrabGenesisTuning.PostureMax);
            Settle(st, 0.6f);
            Shot(new Vector3(-9.5f, 6.0f, 7f), new Vector3(0f, 2.0f, 0f), P("18_posture_break_stagger.png"));
        }

        private static void CapSkill()
        {
            ClearSection();
            var arena = KharDunGenesisArenaVfx.Create(new CrabGenesisMechanics(1), (x, z) => 0f);
            SectionObjs.Add(arena.gameObject);
            var hero = Hero(new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 4f));
            var crabs = new List<GameObject>();
            var crabPrefab = Resources.Load<GameObject>("Models/KharDun/" + KharDunCrabRules.CommonCrabAssetId);
            Vector3[] spots = { new Vector3(-2.4f, 0f, 1.0f), new Vector3(2.4f, 0f, 1.8f), new Vector3(0.0f, 0f, 3.6f) };
            foreach (var sp in spots)
            {
                GameObject c = crabPrefab != null ? UnityEngine.Object.Instantiate(crabPrefab) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(c);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(c.transform, 0.75f);
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(c, "Models/KharDun/" + KharDunCrabRules.CommonCrabAssetId);
                c.transform.position = sp; c.transform.rotation = Quaternion.LookRotation(-sp.normalized + Vector3.back * 0.2f);
                SectionObjs.Add(c);
                arena.ShowCage("crab_" + crabs.Count, GenesisRootsSkill.CommonRootSeconds, sp);
                crabs.Add(c);
            }
            arena.SkillWave(new Vector3(0f, 0f, -4f), Vector3.forward);
            for (float t = 0f; t < 0.62f; t += 0.05f) arena.Tick(0.05f);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) ps.Simulate(0.4f, true, true);
            Shot(new Vector3(-6.5f, 5.0f, -9f), new Vector3(0f, 0.5f, 0.5f), P("19_skill_raizes_da_genese_wave.png"));
            Shot(new Vector3(0f, 12f, -7f), new Vector3(0f, 0f, 0.5f), P("20_skill_wave_top.png"));
        }

        /// <summary>Ícones provisórios (render dos próprios VFX/cristal) até a arte do Google Flow.</summary>
        private static void CapIcons()
        {
            var st = NewStage();
            Settle(st, 1.2f);
            Color bg = _cam.backgroundColor;
            _cam.backgroundColor = new Color(0.01f, 0.05f, 0.035f);
            var floor = GameObject.Find("CapFloor"); if (floor != null) floor.SetActive(false);
            var bossRends = st.Boss.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in bossRends) r.enabled = false; // só o cristal
            Vector3 core = st.Vis.CoreWorldPos;
            const string itemPath = "Assets/Resources/Textures/UI/Items/relic_cristal_genese_viva.png";
            ShotSquare(core + new Vector3(-1.5f, 0.9f, -1.9f), core + Vector3.up * 0.15f, itemPath, 256);
            foreach (var r in bossRends) r.enabled = true;
            if (floor != null) floor.SetActive(true);
            ClearSection();
            var arena = KharDunGenesisArenaVfx.Create(new CrabGenesisMechanics(1), (x, z) => 0f);
            SectionObjs.Add(arena.gameObject);
            arena.SkillWave(Vector3.zero, Vector3.forward);
            for (float t = 0f; t < 0.6f; t += 0.05f) arena.Tick(0.05f);
            const string skillPath = "Assets/Resources/Textures/UI/Skills/relic_raizes_genese.png";
            ShotSquare(new Vector3(0f, 6.5f, -3.5f), new Vector3(0f, 0f, 3.2f), skillPath, 256);
            _cam.backgroundColor = bg;
            AssetDatabase.ImportAsset(itemPath);
            AssetDatabase.ImportAsset(skillPath);
            File.Copy(itemPath, P("21_icon_relic_placeholder.png"), true);
            File.Copy(skillPath, P("22_icon_skill_placeholder.png"), true);
        }

        private static void ShotSquare(Vector3 pos, Vector3 look, string path, int size)
        {
            _cam.transform.position = pos; _cam.transform.LookAt(look);
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _cam.targetTexture = rt; _cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply();
            RenderTexture.active = prev; _cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static string P(string n) => Path.Combine(_out, n);

        private static void Shot(Vector3 pos, Vector3 look, string path)
        {
            _cam.transform.position = pos; _cam.transform.LookAt(look);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _cam.targetTexture = rt; _cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; _cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
