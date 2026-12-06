using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.EditorTools;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// fx/colosso-power-aaa — capturas em batchmode do Especial do Colosso ("Bolão de Luz") na arena REAL
    /// (Scene_KharDun_CenarioC), com o KharDunCrabBossController real dirigido pelo CrabBossCombatBrain real:
    /// carga inicial, meio, hold de antecipação, impacto, pós-impacto e rachaduras esfriando; câmera tática + closeup.
    /// Usa só API pública que existe antes e depois da mudança (serve para o "antes" também).
    /// Unity -batchmode -executeMethod PlanetDiscover.Editor.ColossoPowerVfxCapture.Run  (saída: $PD_CVFX_OUT)
    /// </summary>
    public static class ColossoPowerVfxCapture
    {
        private const int W = 1600, H = 900;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly StringBuilder Log = new StringBuilder();
        private static readonly List<UnityEngine.Object> Spawned = new List<UnityEngine.Object>();
        private static Camera _cam;
        private static KharDunSceneRuntimeController _ctrl;
        private static WalkGridNavGraph _nav;
        private static Vector3 _O;
        private static Quaternion _R;
        private static string _out;

        public static void Run()
        {
            RunBody(Env("PD_CVFX_OUT", "/var/tmp/boss_vfx/caps/after_art"), procedural: false, exit: true);
        }

        /// <summary>Play Mode (DisableDomainReload). A cena abre em Edit Mode; OpenScene é ilegal depois do EnterPlaymode.</summary>
        public static void RunPlay()
        {
            EnterPlayThen(() =>
            {
                int code = 0;
                try
                {
                    RunPass(Env("PD_CVFX_OUT", "/var/tmp/boss_vfx/caps/after_art_play"), procedural: false);
                    Debug.Log("[ColossoVfxCap] OK\n" + Log);
                }
                catch (Exception ex) { Debug.LogException(ex); code = 1; try { File.WriteAllText(Path.Combine(Env("PD_CVFX_OUT", "/var/tmp/boss_vfx/caps/after_art_play"), "capture_log.txt"), Log + "\n" + ex); } catch { } }
                finally { CleanupSpawned(); }
                if (Application.isBatchMode) EditorApplication.Exit(code);
            });
        }

        /// <summary>Um único lock em Edit Mode: procedural ("antes") e arte Flow ("depois").</summary>
        public static void RunCompare()
        {
            int code = 0;
            try
            {
                SetupArena();
                string root = Env("PD_CVFX_OUT", "/var/tmp/boss_vfx/caps/flow_compare");
                RunPass(Path.Combine(root, "before_proc"), procedural: true);
                CleanupSpawned();
                RunPass(Path.Combine(root, "after_art"), procedural: false);
                Debug.Log("[ColossoVfxCap] compare OK\n" + Log);
            }
            catch (Exception ex) { Debug.LogException(ex); code = 1; try { File.WriteAllText(Path.Combine(Env("PD_CVFX_OUT", "/var/tmp/boss_vfx/caps/flow_compare"), "capture_log.txt"), Log + "\n" + ex); } catch { } }
            finally { CleanupSpawned(); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Compare em Play Mode. SetupArena roda em Edit Mode (OpenScene); o EnterPlaymode só dispara as passes.</summary>
        public static void RunPlayCompare()
        {
            EnterPlayThen(() =>
            {
                int code = 0;
                try
                {
                    string root = Env("PD_CVFX_OUT", "/var/tmp/boss_vfx/caps/flow_compare");
                    RunPass(Path.Combine(root, "before_proc"), procedural: true);
                    CleanupSpawned();
                    RunPass(Path.Combine(root, "after_art"), procedural: false);
                    Debug.Log("[ColossoVfxCap] compare OK\n" + Log);
                }
                catch (Exception ex) { Debug.LogException(ex); code = 1; try { File.WriteAllText(Path.Combine(Env("PD_CVFX_OUT", "/var/tmp/boss_vfx/caps/flow_compare"), "capture_log.txt"), Log + "\n" + ex); } catch { } }
                finally { CleanupSpawned(); }
                if (Application.isBatchMode) EditorApplication.Exit(code);
            });
        }

        /// <summary>Abre a arena em Edit Mode e só então entra em Play (DisableDomainReload + DisableSceneReload).</summary>
        private static void EnterPlayThen(Action go)
        {
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            if (EditorApplication.isPlaying)
            {
                go();
                return;
            }
            try { SetupArena(); }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode) return;
                go();
            };
            EditorApplication.EnterPlaymode();
        }

        private static void RunBody(string outDir, bool procedural, bool exit)
        {
            int code = 0;
            try
            {
                SetupArena();
                RunPass(outDir, procedural);
                Debug.Log("[ColossoVfxCap] OK\n" + Log);
            }
            catch (Exception ex) { Debug.LogException(ex); code = 1; try { File.WriteAllText(Path.Combine(outDir, "capture_log.txt"), Log + "\n" + ex); } catch { } }
            finally { CleanupSpawned(); }
            if (exit && Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static void RunPass(string outDir, bool procedural)
        {
            _out = outDir;
            Directory.CreateDirectory(_out);
            Log.AppendLine("pass out=" + _out + " procedural=" + procedural + " playing=" + Application.isPlaying);
            ColossoPowerVfx.ForceProcedural = procedural;
            CapSpecial();
            File.WriteAllText(Path.Combine(_out, "capture_log.txt"), Log.ToString());
        }

        private static void CleanupSpawned()
        {
            foreach (var o in Spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            Spawned.Clear();
            ColossoPowerVfx.ForceProcedural = false;
        }

        private static string Env(string k, string d) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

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
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name.StartsWith("npc_", StringComparison.OrdinalIgnoreCase) && t.GetComponent<AudioSource>() == null) t.gameObject.AddComponent<AudioSource>();
            _ctrl.InitializeRuntime(session, createHudAndModals: false);
            Physics.SyncTransforms();
            Animate(0.05f); Animate(0.15f);
            _nav = _ctrl.NavGraph;
            var gameBoss = GameObject.Find(KharDunCrabRules.BossObjectName);
            var socket = GameObject.Find(KharDunCrabRules.BossSocketName);
            if (gameBoss != null) { _O = gameBoss.transform.position; _R = Quaternion.Euler(0f, gameBoss.transform.eulerAngles.y, 0f); gameBoss.SetActive(false); }
            else if (socket != null) { _O = socket.transform.position; _R = Quaternion.Euler(0f, socket.transform.eulerAngles.y, 0f); }
            else throw new Exception("arena do Boss não encontrada");
            _O.y = GroundAt(_O.x, _O.z);
            _cam = _ctrl.TacticalCamera != null ? _ctrl.TacticalCamera : Camera.main;
            if (_cam == null) throw new Exception("câmera ausente");
            _cam.enabled = true;
            var urp = _cam.GetComponent<UniversalAdditionalCameraData>() ?? _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            _cam.farClipPlane = Mathf.Max(_cam.farClipPlane, 300f);
            // ganchos do VFX novo (se existir): câmera da captura e log do tremor
            var fxType = Type.GetType("PlanetDiscover.Presentation.ColossoPowerVfx, PlanetDiscover.Presentation");
            if (fxType != null)
            {
                fxType.GetField("ViewCamera", BindingFlags.Public | BindingFlags.Static)?.SetValue(null, (Func<Camera>)(() => _cam));
                fxType.GetField("CameraShake", BindingFlags.Public | BindingFlags.Static)?.SetValue(null,
                    (Action<float, float>)((a, d) => Log.AppendLine(string.Format(Inv, "  camShake amp={0:F2} dur={1:F2}", a, d))));
            }
            Log.AppendLine(string.Format(Inv, "arena O={0} yaw={1:F1} newVfx={2}", _O.ToString("F2"), _R.eulerAngles.y, fxType != null));
        }

        private static void Animate(float dt)
        {
            foreach (var a in UnityEngine.Object.FindObjectsByType<HeroAnimationController>(FindObjectsSortMode.None))
                if (a != null) a.EvaluateGraphStepForBatch(dt);
        }

        private static float GroundAt(float x, float z) =>
            _nav != null && _nav.WorldToCell(x, z, out int cx, out int cy) ? _nav.CellWorldY(cx, cy) : _O.y;

        private static Vector3 L(float x, float z, float up = 0f)
        {
            Vector3 p = _O + _R * new Vector3(x, 0f, z);
            p.y = GroundAt(p.x, p.z) + up;
            return p;
        }

        private static void Place(Transform actor, Vector3 pos, Vector3 look)
        {
            if (actor == null) return;
            Vector3 d = look - pos; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) actor.rotation = Quaternion.LookRotation(d.normalized);
            actor.position = pos;
            Physics.SyncTransforms();
            float gy = HeroRuntimeSpawnAndLocomotion.SampleGroundY(pos, pos.y, actor, null);
            float foot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(actor);
            actor.position = new Vector3(pos.x, gy + foot, pos.z);
        }

        private static void CapSpecial()
        {
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + KharDunCrabRules.BossAssetId);
            if (prefab == null) throw new Exception("FBX do Boss ausente");
            var boss = UnityEngine.Object.Instantiate(prefab, _O, _R);
            boss.name = KharDunCrabRules.BossObjectName + "_Cap";
            Spawned.Add(boss);
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(boss);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(boss.transform, 5.8f);
            Physics.SyncTransforms();
            float foot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(boss.transform);
            var brain = new CrabBossCombatBrain(6, _O.x, _O.z) { BoundsHalfExtent = 14f, BoundsCenterX = _O.x, BoundsCenterZ = _O.z, ElevationSampler = GroundAt };
            var ctl = boss.AddComponent<KharDunCrabBossController>();
            ctl.FootOffsetY = foot;
            ctl.Initialize(brain);

            Vector3 hero = L(0.6f, 9.5f);
            Vector3 partner = L(-5.6f, 12.5f);
            Place(_ctrl.HeroTransform, hero, _O);
            Place(_ctrl.PartnerTransform, partner, _O);
            _ctrl.EnsureDarkCavernRuntimeAtmosphere(); // clima/lanterna da zona do herói (arena), como no jogo
            var zone = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
            if (zone != null) zone.ApplyAt(hero);
            DynamicGI.UpdateEnvironment();
            for (int i = 0; i < 6; i++) Animate(0.1f);
            Vector3 heroPos = _ctrl.HeroTransform.position;
            Vector3 orbC = new Vector3(hero.x, GroundAt(hero.x, hero.z), hero.z);

            // 0) antes do especial (referência)
            Step(ctl, brain, heroPos, 0.4f);
            Shots("00_idle");

            brain.TriggerSpecialLightOrb(hero.x, hero.z);
            // herói foge para a borda: fica dentro da área no início, sai no fim (lê-se o telegraph e o personagem)
            float t = 0f;
            var marks = new[] { (0.30f, "01_charge_start"), (1.00f, "02_charge_mid"), (1.62f, "03_charge_late"), (1.92f, "04_hold_anticipation") };
            int mi = 0;
            bool detonated = false; float sinceBoom = 0f;
            var post = new[] {
                (0.04f, "05_impact_burst_small"),
                (0.12f, "05b_impact_burst_mid"),
                (0.20f, "05c_impact_burst_prefull"),
                (0.30f, "05d_impact_burst_full"),
                (0.42f, "06_impact_shockwave"),
                (0.9f, "07_aftermath_dust"),
                (2.6f, "08_aftermath_cracks_cooling")
            };
            int pi = 0;
            const float dt = 1f / 30f;
            for (int guard = 0; guard < 400; guard++)
            {
                bool boomNow = StepOnce(ctl, brain, heroPos, dt);
                t += dt;
                if (!detonated && boomNow) { detonated = true; sinceBoom = 0f; Log.AppendLine(string.Format(Inv, "  detonou em t={0:F2}s", t)); }
                else if (detonated) sinceBoom += dt;
                if (!detonated && mi < marks.Length && t >= marks[mi].Item1) { Shots(marks[mi].Item2); LogState(ctl, marks[mi].Item2); mi++; }
                if (detonated && pi < post.Length && sinceBoom >= post[pi].Item1) { Shots(post[pi].Item2); LogState(ctl, post[pi].Item2); pi++; }
                if (pi >= post.Length) break;
            }
            // pool liberado depois do tempo de vida
            Step(ctl, brain, heroPos, 3.0f);
            LogState(ctl, "99_after_lifetime");
        }

        private static void LogState(KharDunCrabBossController ctl, string tag)
        {
            var p = ctl.GetType().GetProperty("PowerVfx");
            var fx = p != null ? p.GetValue(ctl) : null;
            if (fx == null) { Log.AppendLine("  " + tag); return; }
            var ty = fx.GetType();
            object G(string n) => ty.GetProperty(n)?.GetValue(fx);
            Log.AppendLine(string.Format(Inv, "  {0}: phase={1} charge={2:F2} hold={3:F2} teleR={4:F2} arcs={5} lod={6} impacts act={7} pooled={8} created={9}",
                tag, G("CurrentPhase"), G("ChargeNormalized"), G("HoldNormalized"), G("TelegraphRadiusMeters"), G("ActiveArcCount"), G("Lod"),
                G("ImpactsActive"), G("ImpactsPooled"), G("ImpactsCreated")));
        }

        private static void Step(KharDunCrabBossController ctl, CrabBossCombatBrain brain, Vector3 heroPos, float seconds)
        {
            for (float t = 0f; t < seconds; t += 1f / 30f) StepOnce(ctl, brain, heroPos, 1f / 30f);
        }

        private static bool StepOnce(KharDunCrabBossController ctl, CrabBossCombatBrain brain, Vector3 heroPos, float dt)
        {
            bool wasActive = brain.ActiveLightOrb.IsActive;
            brain.Tick(dt, heroPos.x, heroPos.z, heroPos.y, 10, 6, out var outcome);
            ctl.TickVisuals(dt, heroPos);
            bool boom = wasActive && brain.ActiveLightOrb.HasDetonated;
            if (outcome != null && outcome.IsMassiveSpecialHit) ctl.TriggerReturnImpactFlash(new Vector3(brain.PosX, heroPos.y, brain.PosZ));
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps != null) ps.Simulate(dt, false, false, false);
            Animate(dt);
            return boom;
        }

        private static void Shots(string tag)
        {
            Vector3 focus = L(0.6f, 6.5f);
            // câmera tática do jogo
            float yaw = _R.eulerAngles.y + 180f - 35f;
            Quaternion rot = Quaternion.Euler(_ctrl.CameraPitchDegrees, yaw, 0f);
            _cam.fieldOfView = 42f;
            _cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * _ctrl.CameraDistance, rot);
            Render(Path.Combine(_out, tag + "_game.png"));
            // closeup baixo e de lado
            Vector3 c = L(0.6f, 9.5f);
            _cam.transform.position = c + _R * new Vector3(-11f, 4.2f, 9.5f);
            _cam.transform.LookAt(c + Vector3.up * 1.8f);
            Render(Path.Combine(_out, tag + "_close.png"));
        }

        private static void Render(string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var prevT = _cam.targetTexture; Rect prevRect = _cam.rect;
            _cam.rect = new Rect(0f, 0f, 1f, 1f);
            _cam.targetTexture = rt; _cam.aspect = W / (float)H; _cam.Render();
            _cam.rect = prevRect; _cam.ResetAspect();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; _cam.targetTexture = prevT; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
