using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.EditorTools;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// feat/boss-genese — capturas em batchmode do 1º Boss (Devorador de Crosta) com o Cristal da Gênese Viva,
    /// DENTRO da arena real (Scene_KharDun_CenarioC, Socket_Boss_ColossoSubterraneo) com a luz/pós-processo da cena,
    /// herói e parceiro reais animados (PlayableGraph avaliado em batch), câmera tática do jogo (pitch 38°, dist 24) + closeups.
    /// Unity -batchmode -executeMethod PlanetDiscover.Editor.CrabGenesisBossCapture.Run  (saída: $PD_BOSS_CAPS ou /var/tmp/boss_caps/after)
    /// PD_BOSS_ONLY=mats|idle|telegraph|roots|claw|nodes|core|stagger|skill limita as seções.
    /// </summary>
    public static class CrabGenesisBossCapture
    {
        private const int W = 1600, H = 900;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static Camera _cam;
        private static readonly List<UnityEngine.Object> Spawned = new List<UnityEngine.Object>();
        private static readonly StringBuilder Log = new StringBuilder();
        private static string _out;

        // arena real
        private static KharDunSceneRuntimeController _ctrl;
        private static WalkGridNavGraph _nav;
        private static Vector3 _O;            // posição do Boss (spawn real do jogo)
        private static Quaternion _R;         // frente do Boss
        private static Vector3 _heroHome, _partnerHome;
        private static bool _loggedAtmo;

        public static void Run()
        {
            _out = Env("PD_BOSS_CAPS", "/var/tmp/boss_caps/after");
            int code = 0;
            try
            {
                Directory.CreateDirectory(_out);
                SkillWorldVfx.AllowEditModeForTests = true;
                Section("mats", EnsureMaterialAssets);
                SetupArena();
                KharDunGenesisArenaVfx.CameraShake = (a, d) => Log.AppendLine(string.Format(Inv, "  camShake amp={0:F2} dur={1:F2}", a, d));
                Section("idle", CapIdle);
                Section("telegraph", CapTelegraph);
                Section("roots", CapRoots);
                Section("claw", CapClaw);
                Section("nodes", CapNodes);
                Section("core", CapCore);
                Section("stagger", CapStagger);
                Section("skill", CapSkill);
                File.WriteAllText(Path.Combine(_out, "capture_log.txt"), Log.ToString());
                Debug.Log("[BossGenese] OK\n" + Log);
            }
            catch (Exception ex) { Debug.LogException(ex); code = 1; try { File.WriteAllText(Path.Combine(_out, "capture_log.txt"), Log + "\n" + ex); } catch { } }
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

        private static void SetupArena()
        {
            var scene = EditorSceneManager.OpenScene(KharDunCenarioCBuilder.ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new Exception("cena C inválida");
            _ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (_ctrl == null) throw new Exception("KharDunSceneRuntimeController ausente");
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
            var session = new GameSession();
            session.Journey.HeroCreated = true; session.Journey.HeroIsFemale = false; session.Journey.HeroName = "Kael";
            // DwarfBlacksmithLivingController usa "GetComponent<AudioSource>() ?? AddComponent" (o null falso do editor não
            // aciona o ??) → no editor dá MissingComponentException. Só para a captura: NPCs da cena recebem a fonte antes.
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name.StartsWith("npc_", StringComparison.OrdinalIgnoreCase) && t.GetComponent<AudioSource>() == null) t.gameObject.AddComponent<AudioSource>();
            _ctrl.InitializeRuntime(session, createHudAndModals: false);
            Physics.SyncTransforms();
            Animate(0.05f); Animate(0.15f);
            _nav = _ctrl.NavGraph;

            // Spawn real do Boss (o próprio jogo o coloca na arena); usamos a pose e desligamos a cópia do jogo.
            var gameBoss = GameObject.Find(KharDunCrabRules.BossObjectName);
            var socket = GameObject.Find(KharDunCrabRules.BossSocketName);
            if (gameBoss != null) { _O = gameBoss.transform.position; _R = Quaternion.Euler(0f, gameBoss.transform.eulerAngles.y, 0f); gameBoss.SetActive(false); }
            else if (socket != null) { _O = Snap(socket.transform.position); _R = Quaternion.Euler(0f, socket.transform.eulerAngles.y, 0f); }
            else throw new Exception("arena do Boss não encontrada");
            _O.y = GroundAt(_O.x, _O.z);
            Log.AppendLine(string.Format(Inv, "arena O={0} yaw={1:F1} gameBoss={2} socket={3}", _O.ToString("F2"), _R.eulerAngles.y, gameBoss != null, socket != null));

            _cam = _ctrl.TacticalCamera != null ? _ctrl.TacticalCamera : Camera.main;
            if (_cam == null) throw new Exception("câmera tática ausente");
            _cam.enabled = true;
            var urp = _cam.GetComponent<UniversalAdditionalCameraData>() ?? _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.High;
            _cam.farClipPlane = Mathf.Max(_cam.farClipPlane, 300f);
            Log.AppendLine(string.Format(Inv, "cam fov={0:F1} hdr={1} volumes={2} decals={3}", _cam.fieldOfView, _cam.allowHDR,
                UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).Length, GenesisVfxKit.DecalsSupported));
            _heroHome = L(0.4f, 9.0f);
            _partnerHome = L(3.6f, 7.2f);
            Shot(_O + _R * new Vector3(0, 6, 12), _O, Path.Combine(Path.GetTempPath(), "boss_warmup.png"));
        }

        private static void Animate(float dt)
        {
            foreach (var a in UnityEngine.Object.FindObjectsByType<HeroAnimationController>(FindObjectsSortMode.None))
                if (a != null) a.EvaluateGraphStepForBatch(dt);
        }

        private static float GroundAt(float x, float z) =>
            _nav != null && _nav.WorldToCell(x, z, out int cx, out int cy) ? _nav.CellWorldY(cx, cy) : _O.y;

        private static Vector3 Snap(Vector3 p)
        {
            if (_nav != null && _nav.WorldToCell(p.x, p.z, out int gx, out int gy) && _nav.FindNearestWalkable(gx, gy, 4, out int nx, out int ny))
                return new Vector3(_nav.CellCenterX(nx), _nav.CellWorldY(nx, ny), _nav.CellCenterZ(ny));
            return p;
        }

        /// <summary>Ponto do chão no referencial do Boss (x = direita dele, z = frente dele).</summary>
        private static Vector3 L(float x, float z, float up = 0f)
        {
            Vector3 p = _O + _R * new Vector3(x, 0f, z);
            p.y = GroundAt(p.x, p.z) + up;
            return p;
        }
        private static Vector3 Dir(float x, float z) => _R * new Vector3(x, 0f, z).normalized;

        private static GameObject SpawnBoss()
        {
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + KharDunCrabRules.BossAssetId);
            if (prefab == null) throw new Exception("FBX do Boss ausente");
            var go = UnityEngine.Object.Instantiate(prefab, _O, _R);
            go.name = KharDunCrabRules.BossObjectName + "_Cap";
            Spawned.Add(go);
            SectionObjs.Add(go);
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, 5.8f);
            KharDunCrabMaterials.ApplyBossMaterial(go);
            SampleClip(go, CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.Idle), 0.3f);
            Physics.SyncTransforms();
            float foot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            go.transform.position = new Vector3(_O.x, _O.y + foot, _O.z);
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

        /// <summary>Gera/atualiza os .mat em Resources/VFX/BossGenesis (shaders da Gênese entram no build pelos .mat).</summary>
        private static void EnsureMaterialAssets()
        {
            const string dir = "Assets/Resources/VFX/BossGenesis";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Resources/VFX", "BossGenesis");
            WriteMat(dir + "/GenesisCrystal.mat", GenesisVfxKit.BuildCrystalMaterial(Shader.Find(GenesisVfxKit.CrystalShader)));
            WriteMat(dir + "/GenesisRoot.mat", GenesisVfxKit.BuildRootMaterial(Shader.Find(GenesisVfxKit.RootShader)));
            WriteMat(dir + "/GenesisGroundFx.mat", GenesisVfxKit.BuildGroundMaterial(Shader.Find(GenesisVfxKit.GroundShader)));
            WriteMat(dir + "/GenesisGroundDecal.mat", GenesisVfxKit.BuildDecalMaterial(Shader.Find(GenesisVfxKit.DecalShader)));
            WriteMat(dir + "/GenesisDebris.mat", GenesisVfxKit.BuildDebrisMaterial(Shader.Find("Universal Render Pipeline/Particles/Lit")));
            WriteMat(dir + "/GenesisDust.mat", GenesisVfxKit.BuildDustMaterial(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            AssetDatabase.SaveAssets();
        }

        private static void WriteMat(string path, Material m)
        {
            if (m == null) { Log.AppendLine("  SHADER AUSENTE p/ " + path); return; }
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old != null && old.shader == m.shader) { Log.AppendLine("  mat ok " + path); return; }
            if (old != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            Log.AppendLine("  mat criado " + path + " (" + m.shader.name + ")");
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

        private static Stage NewStage(string clip = null, float clipT = 0.3f, bool boss = true)
        {
            ClearSection();
            var st = new Stage();
            st.Brain = new CrabBossCombatBrain(6, _O.x, _O.z) { BoundsHalfExtent = 14f, BoundsCenterX = _O.x, BoundsCenterZ = _O.z, ElevationSampler = GroundAt };
            if (boss)
            {
                st.Boss = SpawnBoss();
                if (clip != null) SampleClip(st.Boss, clip, clipT);
                st.Vis = st.Boss.AddComponent<KharDunGenesisCrystalVisuals>();
                st.Vis.Init(st.Brain);
            }
            st.Arena = KharDunGenesisArenaVfx.Create(st.Brain.Genesis, GroundAt);
            if (st.Vis != null) st.Arena.BossCorePosition = () => st.Vis.CoreWorldPos;
            st.Arena.UnitPosition = id => id == "hero" ? _ctrl.HeroTransform.position : (id == "partner" && _ctrl.PartnerTransform != null ? _ctrl.PartnerTransform.position : (Vector3?)null);
            SectionObjs.Add(st.Arena.gameObject);
            PlaceParty(_heroHome, _partnerHome);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.main.loop) ps.Simulate(1.6f, true, true);
            return st;
        }

        private static void PlaceParty(Vector3 hero, Vector3 partner, Vector3? lookAt = null)
        {
            Place(_ctrl.HeroTransform, hero, lookAt ?? _O, _ctrl.PartnerTransform);
            Place(_ctrl.PartnerTransform, partner, lookAt ?? _O, _ctrl.HeroTransform);
            Physics.SyncTransforms();
            _ctrl.EnsureDarkCavernRuntimeAtmosphere(); // clima/lanterna da zona onde o herói está (arena do Boss)
            var zone = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
            if (zone != null) zone.ApplyAt(hero);
            DynamicGI.UpdateEnvironment(); // no jogo o probe de ambiente é recalculado sozinho; no editor em batch, não
            if (!_loggedAtmo)
            {
                _loggedAtmo = true;
                float pe = float.NaN;
                foreach (var vol in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                    if (vol.sharedProfile != null && vol.sharedProfile.TryGet(out ColorAdjustments ca)) pe = ca.postExposure.value;
                Log.AppendLine(string.Format(Inv, "  atmo zone={0} sky={1} eq={2} fog={3:F4} postExp={4:F2}", zone != null, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.fogDensity, pe));
            }
            for (int i = 0; i < 6; i++) Animate(0.1f);
        }

        private static void Place(Transform actor, Vector3 pos, Vector3 look, Transform ignore)
        {
            if (actor == null) return;
            Vector3 d = look - pos; d.y = 0f;
            actor.rotation = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d.normalized) : actor.rotation;
            actor.position = pos;
            Physics.SyncTransforms();
            float gy = HeroRuntimeSpawnAndLocomotion.SampleGroundY(pos, pos.y, actor, ignore);
            float foot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(actor);
            actor.position = new Vector3(pos.x, gy + foot, pos.z);
        }

        /// <summary>Avança o tempo de tudo em passos de 50 ms (VFX, partículas de rajada, animação do herói).</summary>
        private static void Settle(Stage st, float seconds)
        {
            var all = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
            for (float t = 0f; t < seconds; t += 0.05f)
            {
                st.Vis?.Tick(0.05f);
                st.Arena?.Tick(0.05f);
                all = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
                foreach (var ps in all) if (ps != null) ps.Simulate(0.05f, false, false, false);
                Animate(0.05f);
            }
            if (st.Vis != null) st.Vis.ForceSettle(0.05f);
        }

        private static Vector3 Up(float y) => Vector3.up * y;

        /// <summary>Câmera tática do jogo: pitch 38°, distância 24 (KharDunSceneRuntimeController), yaw olhando na direção dada.</summary>
        /// <summary>Câmera do jogo com yaw padrão (-35°) centrada entre herói e Boss.</summary>
        private static void GameShot(Vector3 focus, Vector3 viewDirUnused, string name)
        {
            float yaw = -35f;
            Quaternion rot = Quaternion.Euler(_ctrl.CameraPitchDegrees, yaw, 0f);
            Vector3 pos = focus - rot * Vector3.forward * _ctrl.CameraDistance;
            _cam.transform.SetPositionAndRotation(pos, rot);
            Render(P(name));
        }

        private static void CapIdle()
        {
            var st = NewStage();
            Settle(st, 1.5f);
            Vector3 core = st.Vis.CoreWorldPos;
            GameShot(L(0f, 4.5f), Dir(0.35f, -1f), "01_idle_game_camera.png");
            Shot(core + _R * new Vector3(-2.4f, 1.3f, 2.9f), core + Up(-0.35f), P("02_idle_crystal_closeup.png"));
            Shot(core + _R * new Vector3(1.2f, 0.5f, 2.2f), core + Up(-0.15f), P("02b_crystal_macro_tree_roots.png"));
            Shot(L(-6.5f, 9.5f, 4.5f), L(0f, 0f, 2.6f), P("03_idle_front_hero.png"));
            Log.AppendLine("  core=" + core.ToString("F2"));
        }

        private static void CapTelegraph()
        {
            var st = NewStage(CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.SeismicRootSlam), 0.35f);
            var g = st.Brain.Genesis;
            Vector3 tgt = L(0.4f, 10f);
            g.BeginRootStrike(_O.x, _O.z, tgt.x, tgt.z);
            g.PulseAbilityGlow(2f);
            g.RootStrike.TelegraphRemaining = g.RootStrike.TelegraphTotal * 0.45f;
            Settle(st, 0.5f);
            GameShot(L(0f, 6f), Dir(0.4f, -1f), "04_telegraph_line_game_camera.png");
            if (Environment.GetEnvironmentVariable("PD_BOSS_DBG") == "1")
            {
                var rs = st.Arena.GetComponentsInChildren<Renderer>(true);
                var off = new List<Renderer>();
                foreach (var r in rs) if (r.enabled && r.gameObject.name == "RootTelegraph") { r.enabled = false; off.Add(r); }
                Log.AppendLine("  dbg telegraph renderers=" + off.Count);
                GameShot(L(0f, 6f), Dir(0.4f, -1f), "dbg_04_without_telegraph.png");
                foreach (var r in off) r.enabled = true;
                var dm = GenesisVfxKit.DecalMaterial(2, 0);
                if (dm != null) { dm.SetFloat("_Dbg", 1f); GameShot(L(0f, 6f), Dir(0.4f, -1f), "dbg_04_decal_uv.png"); dm.SetFloat("_Dbg", 2f); GameShot(L(0f, 6f), Dir(0.4f, -1f), "dbg_04_alpha_green.png"); dm.SetFloat("_Dbg", 3f); GameShot(L(0f, 6f), Dir(0.4f, -1f), "dbg_04_fade_prog_mode.png"); dm.SetFloat("_Dbg", 4f); GameShot(L(0f, 6f), Dir(0.4f, -1f), "dbg_04_cracks_filled_e.png"); dm.SetFloat("_Dbg", 0f); Log.AppendLine("  dbg decal color=" + dm.GetColor("_Color") + " c2=" + dm.GetColor("_Color2") + " mode=" + dm.GetFloat("_Mode") + " cs=" + dm.GetFloat("_CrackScale") + " kw=" + string.Join(",", dm.shaderKeywords) + " inst=" + dm.enableInstancing); }
                foreach (var r in off) Log.AppendLine("  dbg tele pos=" + r.transform.position.ToString("F2") + " scale=" + r.transform.lossyScale.ToString("F2") + " mat=" + r.sharedMaterial.name + " shape=" + r.sharedMaterial.GetFloat("_Shape") + " mode=" + r.sharedMaterial.GetFloat("_Mode"));
            }
            Shot(st.Vis.CoreWorldPos + _R * new Vector3(-2.6f, 1.5f, 3.0f), st.Vis.CoreWorldPos + Up(-0.3f), P("05_telegraph_crystal_closeup.png"));
            g.ResolveRootStrike(new (string, float, float)[0]);
            g.DrainEvents();
            Settle(st, 2.2f); // raízes da linha recuam
            g.BeginRootStrike(_O.x, _O.z, tgt.x, tgt.z);
            g.RootStrike.TelegraphRemaining = g.RootStrike.TelegraphTotal * 0.3f;
            Settle(st, 0.2f);
            Log.AppendLine("  2º golpe forma=" + g.RootStrike.Shape);
            GameShot(L(0f, 5f), Dir(-0.3f, -1f), "06_telegraph_cone_game_camera.png");
        }

        private static void CapRoots()
        {
            var st = NewStage(CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.SeismicRootSlam), 0.7f);
            var g = st.Brain.Genesis;
            Vector3 h = _ctrl.HeroTransform.position, pa = _ctrl.PartnerTransform != null ? _ctrl.PartnerTransform.position : h;
            g.BeginRootStrike(_O.x, _O.z, h.x, h.z);
            g.ResolveRootStrike(new[] { ("hero", h.x, h.z), ("partner", pa.x, pa.z) });
            st.Arena.EruptStrike(g.RootStrike);
            Log.AppendLine($"  forma={g.RootStrike.Shape} snares={g.Snares.Count}");
            // instantes: crescendo (0,12 s), cheio + detritos no ar (0,45 s)
            Settle(st, 0.12f);
            Shot(L(-7.5f, 3.5f, 4.2f), L(0.4f, 7f, 0.8f), P("07a_roots_growing_0p12s.png"));
            Settle(st, 0.33f);
            Shot(L(-7.5f, 3.5f, 4.2f), L(0.4f, 7f, 0.8f), P("07_roots_line_eruption_rooted.png"));
            GameShot(L(0f, 6f), Dir(0.35f, -1f), "07g_roots_eruption_game_camera.png");
            Vector3 hp = _ctrl.HeroTransform.position;
            Shot(hp + _R * new Vector3(-2.4f, 1.7f, 2.2f), hp + Up(0.9f), P("08_rooted_hero_cage.png"));
            Settle(st, 1.6f);
            Shot(L(-7.5f, 3.5f, 4.2f), L(0.4f, 7f, 0.8f), P("07c_roots_receding_crack_fading.png"));
        }

        private static void CapClaw()
        {
            var st = NewStage();
            var g = st.Brain.Genesis;
            for (int i = 0; i < 60 && g.Claws[0].State == CrabClawState.Armored; i++) g.OnDamageApplied(st.Brain.MaxHp / 50, CrabHitZone.LeftClaw);
            g.Claws[0].RegenRemaining = CrabGenesisTuning.ClawRegenSeconds * 0.45f;
            Settle(st, 0.3f);
            Vector3 c = st.Vis.ClawWorldPos(0);
            Vector3 side = (c - _O); side.y = 0f; side.Normalize();
            Shot(c + side * 2.6f + _R * new Vector3(0f, 1.4f, 2.4f), c + Up(-0.2f), P("09_claw_regen_weakpoint.png"));
            GameShot(L(0f, 3f), Dir(0.5f, -1f), "10_claw_regen_game_camera.png");
            g.OnDamageApplied(st.Brain.MaxHp / 10, CrabHitZone.LeftClaw);
            Settle(st, 0.6f);
            Shot(c + side * 2.6f + _R * new Vector3(0f, 1.4f, 2.4f), c + Up(-0.2f), P("11_claw_severed_after_cancel.png"));
            Log.AppendLine($"  claw0={g.Claws[0].State} staggered={g.IsStaggered}");
        }

        private static bool Walk(float x, float z) => _nav == null || (_nav.WorldToCell(x, z, out int gx, out int gy) && _nav.IsWalkable(gx, gy));

        private static void CapNodes()
        {
            var st = NewStage();
            var g = st.Brain.Genesis;
            g.UpdatePhase(st.Brain.MaxHp / 2, Walk, _O.x, _O.z, 14f, _O.x, _O.z);
            Settle(st, 1.8f);
            GameShot(L(0f, 3f), Dir(0.3f, -1f), "12_phase2_nodes_game_camera.png");
            var n = g.Nodes[0];
            Vector3 np = new Vector3(n.X, GroundAt(n.X, n.Z), n.Z);
            Vector3 toO = (_O - np); toO.y = 0f; toO.Normalize();
            Shot(np + toO * 3.4f + Up(2.2f) + Vector3.Cross(Vector3.up, toO) * 1.2f, np + Up(0.9f), P("13_vital_node_closeup.png"));
            Shot(st.Vis.CoreWorldPos + _R * new Vector3(-2.6f, 1.5f, 3.0f), st.Vis.CoreWorldPos + Up(-0.3f), P("14_phase2_inner_tree_lit.png"));
            g.DamageNode(0, n.MaxHp);
            Settle(st, 0.8f);
            PlaceParty(np + toO * 1.2f, _partnerHome);
            Shot(np + toO * 4.5f + Up(3.2f) + Vector3.Cross(Vector3.up, toO) * 1.5f, np + Up(0.3f), P("15_node_destroyed_heal_pool.png"));
            Log.AppendLine($"  nodes={g.Nodes.Count} alive={g.AliveNodeCount} pools={g.Pools.Count} DR={g.NodeDamageReduction:0.00}");
        }

        private static void CapCore()
        {
            var st = NewStage(CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.CoreExposed), 0.4f);
            var g = st.Brain.Genesis;
            g.UpdatePhase(st.Brain.MaxHp / 2, Walk, _O.x, _O.z, 14f, _O.x, _O.z);
            g.UpdatePhase(st.Brain.MaxHp / 4, Walk, _O.x, _O.z, 14f, _O.x, _O.z);
            foreach (var n in g.Nodes) g.DamageNode(n.Index, n.MaxHp);
            g.Pools.Clear();
            Settle(st, 1.0f);
            Vector3 core = st.Vis.CoreWorldPos;
            Shot(core + _R * new Vector3(-2.8f, 1.8f, 3.2f), core + Up(-0.25f), P("16a_phase3_before_exposed.png"));
            g.OnChargeFinished();
            Settle(st, 0.3f);
            Shot(core + _R * new Vector3(-2.8f, 1.8f, 3.2f), core + Up(-0.25f), P("16b_plates_opening_0p25s.png"));
            Settle(st, 0.5f);
            Shot(core + _R * new Vector3(-2.8f, 1.8f, 3.2f), core + Up(-0.25f), P("16_phase3_core_exposed_closeup.png"));
            GameShot(L(0f, 3f), Dir(0.35f, -1f), "17_phase3_core_exposed_game_camera.png");
        }

        private static void CapStagger()
        {
            var st = NewStage(CrabBossCombatBrain.GetAnimationClipName(CrabBossMoveKind.Staggered), 0.3f);
            st.Brain.Genesis.AddPosture(CrabGenesisTuning.PostureMax);
            Settle(st, 0.6f);
            GameShot(L(0f, 3f), Dir(-0.4f, -1f), "18_posture_break_stagger_game_camera.png");
            Shot(L(-7f, 6f, 4.5f), L(0f, 0f, 2.0f), P("18b_stagger_closeup.png"));
        }

        private static void CapSkill()
        {
            var st = NewStage(boss: false);
            Vector3 hp = L(0f, 3.5f), fwd = Dir(0f, 1f);
            PlaceParty(hp, L(-2.2f, 2.0f), hp + fwd * 5f);
            var crabPrefab = Resources.Load<GameObject>("Models/KharDun/" + KharDunCrabRules.CommonCrabAssetId);
            Vector3[] spots = { L(-2.4f, 6.0f), L(2.4f, 6.8f), L(0f, 8.6f) };
            int i = 0;
            foreach (var sp in spots)
            {
                GameObject c = crabPrefab != null ? UnityEngine.Object.Instantiate(crabPrefab) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(c);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(c.transform, 0.75f);
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(c, "Models/KharDun/" + KharDunCrabRules.CommonCrabAssetId);
                c.transform.position = sp; c.transform.rotation = Quaternion.LookRotation(hp - sp);
                SectionObjs.Add(c);
                st.Arena.ShowCage("crab_" + i++, GenesisRootsSkill.CommonRootSeconds, sp);
            }
            st.Arena.SkillWave(hp + fwd * 0.6f, fwd);
            Settle(st, 0.62f);
            Shot(hp + _R * new Vector3(-5.5f, 4.2f, -3.5f), hp + fwd * 4.5f + Up(0.5f), P("19_skill_raizes_da_genese_wave.png"));
            GameShot(hp + fwd * 3.5f, Dir(0.3f, 1f), "20_skill_wave_game_camera.png");
        }

        private static void Render(string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var prevT = _cam.targetTexture;
            Rect prevRect = _cam.rect; float prevAspect = _cam.aspect;
            _cam.rect = new Rect(0f, 0f, 1f, 1f); // o jogo reserva a faixa do painel direito (RightRail) no viewport
            _cam.targetTexture = rt; _cam.aspect = W / (float)H; _cam.Render();
            _cam.rect = prevRect; _cam.ResetAspect();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; _cam.targetTexture = prevT; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static string P(string n) => Path.Combine(_out, n);

        private static void Shot(Vector3 pos, Vector3 look, string path)
        {
            float fov = _cam.fieldOfView; _cam.fieldOfView = 42f;
            _cam.transform.position = pos; _cam.transform.LookAt(look);
            Render(path);
            _cam.fieldOfView = fov;
        }
    }
}
