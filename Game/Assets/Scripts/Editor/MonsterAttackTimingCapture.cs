using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// fix/monster-attack-speed — capturas em batchmode (pose avaliada por PlayableGraph, não SampleAnimation):
    ///  • $PD_MONATK_OUT/{antes,depois}: golpe do Batedor Fraco em TEMPO DE JOGO a cada 0,1 s (timing antigo × novo) + timing.csv
    ///  • $PD_MONIDLE_OUT/golpes: quadro a quadro de cada golpe (golpe A/B, investida, combo duplo) — impacto marcado
    ///  • $PD_MONIDLE_OUT/combat_idle: monstro detecta o herói, gira suave e fica em CombatIdle encarando; caranguejo em alerta
    ///  • $PD_MONIDLE_OUT/emergir: saída da TERRA (fendas, poeira, pedrinhas) — raiz nunca acima do chão
    /// Cada sequência também vira uma tira única (*_tira.png; borda vermelha = impacto).
    /// Unity -batchmode -executeMethod PlanetDiscover.Editor.MonsterAttackTimingCapture.Run
    /// </summary>
    public static class MonsterAttackTimingCapture
    {
        private const string ScenePath = "Assets/Scenes/Scene_KharDun_CenarioB.unity";
        private const string Scout = "khardun_scout_weak";
        private const string HeroModel = "Models/Characters/Hero_Male_Base";
        private const string Idle = "MONSTROPARADO";
        private const string HeroIdle = "IdleSOLDADOPARADO";
        private const string GuardClip = "Pro_Melee_Axe_Pack_standing idle";
        private const string RiseClip = "Pro_Melee_Axe_Pack_crouch to standing idle";
        private const int W = 640, H = 480;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static Camera _cam;
        private static readonly List<UnityEngine.Object> Spawned = new List<UnityEngine.Object>();
        private static readonly List<Actor> Actors = new List<Actor>();
        private static readonly StringBuilder Log = new StringBuilder();

        public static void Run()
        {
            string atkOut = Env("PD_MONATK_OUT", "/workspace/games/PlanetExplorer_CONTEXTO/monstros_ataque");
            string idleOut = Env("PD_MONIDLE_OUT", "/workspace/games/PlanetExplorer_CONTEXTO/monstro_idle");
            int code = 0;
            try
            {
                Directory.CreateDirectory(atkOut); Directory.CreateDirectory(idleOut);
                Vector3 ground = SetupStage();
                Section("antes/depois", () => CaptureBeforeAfter(atkOut, ground));
                Section("golpes", () => CaptureMoves(Path.Combine(idleOut, "golpes"), ground));
                Section("combat_idle", () => CaptureCombatIdle(Path.Combine(idleOut, "combat_idle"), ground));
                Section("emergir", () => CaptureEmergence(Path.Combine(idleOut, "emergir"), ground));
                File.AppendAllText(Path.Combine(idleOut, "capturas_resumo.txt"), "── " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\n" + Log);
                Debug.Log("[MonAtk] OK\n" + Log);
            }
            catch (Exception ex) { Debug.LogException(ex); code = 1; }
            finally { Cleanup(); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static void Section(string name, Action a)
        {
            string only = Environment.GetEnvironmentVariable("PD_MONATK_ONLY");
            if (!string.IsNullOrEmpty(only) && only.IndexOf(name, StringComparison.Ordinal) < 0) { Log.AppendLine("[pulado] " + name); return; }
            try { a(); Log.AppendLine("[ok] " + name); }
            catch (Exception ex) { Log.AppendLine("[FALHA] " + name + ": " + ex.Message); Debug.LogException(ex); }
            finally { ClearSpawned(); }
        }

        private static string Env(string k, string d) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

        // ───────────────────────── palco ─────────────────────────
        private static Vector3 SetupStage()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.enabled = false;
            var camGo = new GameObject("MonAtkCam", typeof(Camera));
            _cam = camGo.GetComponent<Camera>();
            _cam.fieldOfView = 38f; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 300f;
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.03f, 0.03f, 0.045f); _cam.allowHDR = true;
            var key = new GameObject("MonAtkKey", typeof(Light)).GetComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.25f; key.color = new Color(1f, 0.93f, 0.84f);
            key.transform.rotation = Quaternion.Euler(48f, -30f, 0f); key.shadows = LightShadows.Soft;
            Shot(camGo.transform.position + Vector3.up * 5f, camGo.transform.position, Path.Combine(Path.GetTempPath(), "monatk_warmup.png")); // 1º render pós-load sai preto

            // chão: centro dos sockets dos pilares (área aberta e andável da cena B)
            Vector3 center = Vector3.zero; int n = 0;
            foreach (var s in KharDunPillarPuzzleData.PillarSocketNames)
            {
                var g = GameObject.Find(s); if (g == null) continue; center += g.transform.position; n++;
            }
            if (n > 0) center /= n;
            center.y = HeroRuntimeSpawnAndLocomotion.SampleGroundY(center, center.y);
            Log.AppendLine(string.Format(Inv, "palco: {0:0.00},{1:0.00},{2:0.00}", center.x, center.y, center.z));
            return center;
        }

        private sealed class Actor
        {
            public GameObject Go; public Animator Anim; public float Height = 2f, Foot;
            private PlayableGraph _graph; private AnimationPlayableOutput _out; private AnimationClipPlayable _play; private AnimationClip _cur;

            public void Pose(AnimationClip clip, float t)
            {
                if (Anim == null || clip == null) return;
                if (!_graph.IsValid())
                {
                    _graph = PlayableGraph.Create("MonAtkCapture");
                    _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    _out = AnimationPlayableOutput.Create(_graph, "out", Anim);
                }
                if (_cur != clip)
                {
                    if (_play.IsValid()) _play.Destroy();
                    _play = AnimationClipPlayable.Create(_graph, clip);
                    _play.SetApplyFootIK(true);
                    _out.SetSourcePlayable(_play);
                    _cur = clip;
                }
                _play.SetTime(t); _play.SetTime(t); // 2× zera o delta (sem root delta)
                _graph.Evaluate(0f);
            }

            public void Dispose() { if (_graph.IsValid()) _graph.Destroy(); }
        }

        private static Actor Spawn(string resource, Vector3 ground, float targetHeight, Vector3 forward)
        {
            var prefab = Resources.Load<GameObject>(resource);
            if (prefab == null) throw new Exception("modelo ausente: " + resource);
            var go = UnityEngine.Object.Instantiate(prefab);
            Spawned.Add(go);
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            if (resource.StartsWith("Models/KharDun/", StringComparison.Ordinal))
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, resource);
            go.transform.position = ground;
            go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            var a = new Actor { Go = go, Anim = go.GetComponentInChildren<Animator>() };
            if (a.Anim != null) { a.Anim.applyRootMotion = false; a.Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b) && b.size.y > 0.01f)
            {
                go.transform.localScale *= targetHeight / b.size.y;
                HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out b);
                a.Height = b.size.y;
                a.Foot = go.transform.position.y - b.min.y;
                go.transform.position = ground + Vector3.up * a.Foot;
            }
            Actors.Add(a);
            return a;
        }

        private static void ClearSpawned()
        {
            foreach (var a in Actors) a.Dispose();
            Actors.Clear();
            foreach (var o in Spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            Spawned.Clear();
        }

        private static void Cleanup()
        {
            ClearSpawned();
            if (_cam != null) UnityEngine.Object.DestroyImmediate(_cam.gameObject);
        }

        private static float Loop(AnimationClip c, float t) => c != null ? t % Mathf.Max(0.05f, c.length) : 0f;

        private static Texture2D Shot(Vector3 camPos, Vector3 look, string path)
        {
            _cam.transform.position = camPos;
            _cam.transform.rotation = Quaternion.LookRotation((look - camPos).normalized, Vector3.up);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            _cam.targetTexture = rt; _cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; _cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            return tex;
        }

        /// <summary>Junta quadros numa tira (máx. 6 por linha, meia resolução); quadros marcados ganham borda vermelha.</summary>
        private static void Strip(List<Texture2D> frames, List<bool> mark, string path)
        {
            if (frames.Count == 0) return;
            int cw = W / 2, ch = H / 2, cols = Mathf.Min(6, frames.Count), rows = (frames.Count + cols - 1) / cols;
            var sheet = new Texture2D(cols * cw, rows * ch, TextureFormat.RGB24, false);
            var px = new Color32[cols * cw * rows * ch];
            for (int i = 0; i < frames.Count; i++)
            {
                int cx = (i % cols) * cw, cy = (rows - 1 - i / cols) * ch;
                bool m = mark != null && i < mark.Count && mark[i];
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        Color c = frames[i].GetPixelBilinear((x + 0.5f) / cw, (y + 0.5f) / ch);
                        if (m && (x < 4 || y < 4 || x >= cw - 4 || y >= ch - 4)) c = new Color(1f, 0.15f, 0.1f);
                        else if (x == 0 || y == 0) c = Color.black;
                        px[(cy + y) * cols * cw + cx + x] = c;
                    }
            }
            sheet.SetPixels32(px);
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
            foreach (var f in frames) UnityEngine.Object.DestroyImmediate(f);
            frames.Clear();
        }

        private static (Vector3 pos, Vector3 look) SideCam(Vector3 ground, Vector3 fwd, float h, float dist)
        {
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 mid = ground + fwd * 0.9f + Vector3.up * (h * 0.5f);
            return (mid + right * dist + fwd * 0.9f + Vector3.up * (h * 0.35f), mid);
        }

        // ───────────────────────── antes × depois (tempo de jogo) ─────────────────────────
        private static void CaptureBeforeAfter(string outDir, Vector3 ground)
        {
            const string clipName = MonsterAttackRules.HumanoidStrikeClipA;
            var atk = HeroAnimationController.LoadClipByResourceName(clipName);
            var idle = HeroAnimationController.LoadClipByResourceName(Idle);
            if (atk == null) throw new Exception("clip ausente " + clipName);
            var oldInfo = HeroAnimationController.ComputeTimedAction(clipName, atk, MonsterAttackRules.LegacyImpactSeconds, 0.7f, 2.0f, 1.0f);
            var newInfo = HeroAnimationController.ComputeTimedAction(clipName, atk, MonsterAttackRules.RegularImpactSeconds,
                MonsterAttackRules.MinAttackPlayback, MonsterAttackRules.MaxAttackPlayback, MonsterAttackRules.MaxAttackActionSeconds);
            Vector3 fwd = Vector3.forward;
            var mon = Spawn("Models/KharDun/" + Scout, ground, 2.05f, fwd);
            var hero = Spawn(HeroModel, ground + fwd * 1.7f, 1.8f, -fwd);
            var heroIdle = HeroAnimationController.LoadClipByResourceName(HeroIdle) ?? idle;
            var cam = SideCam(ground, fwd, mon.Height, 4.4f);
            Sequence(outDir, "antes", mon, hero, heroIdle, atk, idle, oldInfo, MonsterAttackRules.LegacyCycleSeconds, cam);
            Sequence(outDir, "depois", mon, hero, heroIdle, atk, idle, newInfo, MonsterAttackRules.RegularAttackIntervalSeconds, cam);
            File.WriteAllText(Path.Combine(outDir, "resumo.txt"), string.Format(Inv,
                "Quadros a cada 0,1 s de TEMPO DE JOGO (2,6 s). Borda vermelha na tira = quadro do impacto.\n" +
                "antes: playback={0:F3}x impacto={1:F3}s acao={2:F3}s ciclo={3:F2}s (intervalo 2,1 s + 0,45 s de antecipação fora da recarga)\n" +
                "depois: playback={4:F3}x impacto={5:F3}s acao={6:F3}s ciclo={7:F2}s\n",
                oldInfo.Playback, oldInfo.ImpactSeconds, oldInfo.DurationSeconds, MonsterAttackRules.LegacyCycleSeconds,
                newInfo.Playback, newInfo.ImpactSeconds, newInfo.DurationSeconds, MonsterAttackRules.RegularAttackIntervalSeconds));
            Log.AppendLine(string.Format(Inv, "antes pb={0:F3} imp={1:F3} acao={2:F3} | depois pb={3:F3} imp={4:F3} acao={5:F3}",
                oldInfo.Playback, oldInfo.ImpactSeconds, oldInfo.DurationSeconds, newInfo.Playback, newInfo.ImpactSeconds, newInfo.DurationSeconds));
        }

        private static void Sequence(string outDir, string tag, Actor mon, Actor hero, AnimationClip heroIdle, AnimationClip atk, AnimationClip idle,
            HeroAnimationController.TimedActionInfo info, float cycle, (Vector3 pos, Vector3 look) cam)
        {
            string dir = Path.Combine(outDir, tag);
            Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir, "f_*.png")) File.Delete(f);
            var csv = new StringBuilder("frame,t_jogo,estado,t_clip,impacto\n");
            var frames = new List<Texture2D>(); var marks = new List<bool>();
            const float step = 0.1f; const int n = 26;
            float start = info.StartNormalized * atk.length;
            for (int i = 0; i <= n; i++)
            {
                float t = i * step, phase = t % cycle;
                bool attacking = phase < info.DurationSeconds;
                bool impact = attacking && Mathf.Abs(phase - info.ImpactSeconds) <= step * 0.5f;
                float clipT;
                if (attacking) { clipT = start + phase * info.Playback; mon.Pose(atk, clipT); }
                else { clipT = Loop(idle, t); mon.Pose(idle ?? atk, clipT); }
                hero.Pose(heroIdle, Loop(heroIdle, t));
                frames.Add(Shot(cam.pos, cam.look, Path.Combine(dir, $"f_{i:00}.png"))); marks.Add(impact);
                csv.AppendLine(string.Format(Inv, "{0},{1:F2},{2},{3:F3},{4}", i, t, attacking ? "golpe" : "parado", clipT, impact ? 1 : 0));
            }
            File.WriteAllText(Path.Combine(dir, "timing.csv"), csv.ToString());
            Strip(frames, marks, Path.Combine(outDir, tag + "_tira.png"));
        }

        // ───────────────────────── golpes (quadro a quadro) ─────────────────────────
        private static void CaptureMoves(string outDir, Vector3 ground)
        {
            Directory.CreateDirectory(outDir);
            Vector3 fwd = Vector3.forward;
            var mon = Spawn("Models/KharDun/" + Scout, ground, 2.05f, fwd);
            var hero = Spawn(HeroModel, ground + fwd * 3.2f, 1.8f, -fwd);
            var heroIdle = HeroAnimationController.LoadClipByResourceName(HeroIdle);
            var csv = new StringBuilder("golpe,quadro,t,clip,t_clip,avanco_m,impacto\n");
            var moves = new (string tag, MonsterAttackMove move, int strike)[]
            {
                ("golpe_a", MonsterAttackMove.Golpe, 0), ("golpe_b", MonsterAttackMove.Golpe, 1),
                ("investida", MonsterAttackMove.Investida, 0), ("combo_duplo", MonsterAttackMove.ComboDuplo, 0),
            };
            const float dt = 1f / 30f;
            foreach (var mv in moves)
            {
                float heroDist = mv.move == MonsterAttackMove.Investida ? 3.6f : 1.6f;
                hero.Go.transform.position = ground + fwd * heroDist + Vector3.up * hero.Foot;
                var frames = new List<Texture2D>(); var marks = new List<bool>();
                int hits = MonsterAttackRules.HitsFor(mv.move);
                float t0 = 0f, traveled = 0f; int q = 0;
                for (int h = 0; h < hits; h++)
                {
                    string clipName = MonsterAttackRules.HumanoidClipFor(mv.move, h, mv.strike);
                    var clip = HeroAnimationController.LoadClipByResourceName(clipName);
                    if (clip == null) { Log.AppendLine("clip ausente: " + clipName); continue; }
                    float want = MonsterAttackRules.DesiredImpactFor(mv.move, h, MonsterCombatRank.Soldier);
                    var info = HeroAnimationController.ComputeTimedAction(clipName, clip, want,
                        MonsterAttackRules.MinAttackPlayback, MonsterAttackRules.MaxAttackPlayback, MonsterAttackRules.MaxAttackActionSeconds);
                    float end = h < hits - 1 ? info.ImpactSeconds + 0.1f : info.DurationSeconds; // combo encadeia logo após o 1º impacto
                    float start = info.StartNormalized * clip.length;
                    bool impactMarked = false;
                    MonsterSwingArcFx arc = null;
                    for (float t = 0f; t <= end + 1e-4f; t += dt, q++)
                    {
                        if (t <= info.ImpactSeconds)
                        {
                            float maxTravel = mv.move == MonsterAttackMove.Investida
                                ? Mathf.Min(MonsterAggressionRules.LungeMaxMeters, heroDist - MonsterAggressionRules.StrikeStopMeters)
                                : Mathf.Min(MonsterAggressionRules.StepInMaxMeters * 0.4f, heroDist - MonsterAggressionRules.StrikeStopMeters);
                            float speed = mv.move == MonsterAttackMove.Investida ? MonsterAggressionRules.LungeSpeed : 3f;
                            traveled = Mathf.Clamp(traveled + speed * dt, 0f, Mathf.Max(traveled, maxTravel));
                        }
                        mon.Go.transform.position = ground + fwd * traveled + Vector3.up * mon.Foot;
                        mon.Pose(clip, start + t * info.Playback);
                        hero.Pose(heroIdle, Loop(heroIdle, t0 + t));
                        bool impact = !impactMarked && t >= info.ImpactSeconds - dt * 0.5f;
                        if (impact)
                        {
                            impactMarked = true;
                            arc = MonsterSwingArcFx.Play(ground + fwd * traveled, fwd, mon.Height, mv.move, h, mv.strike);
                        }
                        else arc?.StepForCapture(dt);
                        if (impact || q % 2 == 0) // 15 fps + sempre o impacto
                        {
                            var cam = SideCam(ground + fwd * traveled, fwd, mon.Height, 4.6f);
                            frames.Add(Shot(cam.pos, cam.look, Path.Combine(outDir, mv.tag, $"q_{q:00}{(impact ? "_IMPACTO" : "")}.png")));
                            marks.Add(impact);
                        }
                        csv.AppendLine(string.Format(Inv, "{0},{1},{2:F3},{3},{4:F3},{5:F2},{6}", mv.tag, q, t0 + t, clipName, start + t * info.Playback, traveled, impact ? 1 : 0));
                    }
                    arc?.Release();
                    Log.AppendLine(string.Format(Inv, "{0} golpe {1}: {2} pb={3:F2}x impacto={4:F3}s acao={5:F3}s", mv.tag, h + 1, clipName, info.Playback, info.ImpactSeconds, info.DurationSeconds));
                    t0 += end;
                }
                Strip(frames, marks, Path.Combine(outDir, mv.tag + "_tira.png"));
                mon.Go.transform.position = ground + Vector3.up * mon.Foot;
            }
            File.WriteAllText(Path.Combine(outDir, "golpes.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(outDir, "LEIA.txt"),
                "Quadros a 15 fps de tempo de jogo; o quadro do impacto tem _IMPACTO no nome e borda vermelha na tira.\n" +
                "No jogo, no impacto: hit-stop de 60 ms (máx. 1 a cada 0,35 s), micro-tremor de câmera e VFX/som de impacto existentes. Dano = 1.\n");
        }

        // ───────────────────────── CombatIdle encarando o herói ─────────────────────────
        private static void CaptureCombatIdle(string outDir, Vector3 ground)
        {
            Directory.CreateDirectory(outDir);
            const float dt = 1f / 30f;
            var heroIdle = HeroAnimationController.LoadClipByResourceName(HeroIdle);
            var idle = HeroAnimationController.LoadClipByResourceName(Idle);
            var guard = HeroAnimationController.LoadClipByResourceName(GuardClip) ?? heroIdle;

            // Batedor: herói chega por trás-lado (~130°); o monstro detecta, gira suave e fica em guarda encarando
            Vector3 heroPos = ground + new Vector3(2.4f, 0f, -2.0f);
            var mon = Spawn("Models/KharDun/" + Scout, ground, 2.05f, Vector3.forward);
            var hero = Spawn(HeroModel, heroPos, 1.8f, (ground - heroPos).normalized);
            float yaw = 0f, targetYaw = MonsterPerceptionRules.YawTo(ground.x, ground.z, heroPos.x, heroPos.z);
            var frames = new List<Texture2D>(); var marks = new List<bool>();
            Vector3 camPos = ground + new Vector3(-3.6f, 2.3f, -4.2f), look = (ground + heroPos) * 0.5f + Vector3.up * 1.0f;
            int shot = 0;
            for (int i = 0; i <= 45; i++)
            {
                float t = i * dt;
                bool engaged = t >= 0.1f; // proximidade: engaja no 1º tick de sentidos (0,1 s)
                if (engaged) yaw = MonsterPerceptionRules.TurnTowardsYaw(yaw, targetYaw, dt);
                mon.Go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (engaged) mon.Pose(guard, Loop(guard, t - 0.1f)); else mon.Pose(idle, Loop(idle, t));
                hero.Pose(heroIdle, Loop(heroIdle, t));
                if (i % 5 == 0)
                {
                    frames.Add(Shot(camPos, look, Path.Combine(outDir, string.Format(Inv, "batedor_{0:00}_t{1:0.00}s.png", shot, t)))); marks.Add(false);
                    shot++;
                }
            }
            Strip(frames, marks, Path.Combine(outDir, "batedor_detecta_gira_combatidle_tira.png"));
            Vector3 dirToHero = (heroPos - ground).normalized;
            Shot(ground + dirToHero * 1.4f + Vector3.Cross(Vector3.up, dirToHero) * 2.4f + Vector3.up * 1.9f, ground + Vector3.up * 1.2f, Path.Combine(outDir, "batedor_combatidle_close.png"));
            Log.AppendLine(string.Format(Inv, "combat idle batedor: guarda={0} giro {1:0.0}° → alvo {2:0.0}°", guard != null ? guard.name : "-", yaw, targetYaw));
            ClearSpawned();

            // Caranguejo comum: alerta (garras erguidas, balanço) encarando o herói
            var crabA = Spawn("Models/KharDun/" + KharDunCrabRules.CommonCrabAssetId, ground, 1.3f, Vector3.forward);
            var crab = KharDunCrabCreatureAnimator.Attach(crabA.Go.transform);
            Spawned.Add(crab.gameObject); // o wrapper do caranguejo é a raiz que gira/anda (como no jogo)
            Vector3 heroPos2 = ground + new Vector3(-2.2f, 0f, 2.6f);
            var hero2 = Spawn(HeroModel, heroPos2, 1.8f, (ground - heroPos2).normalized);
            float cyaw = 0f, ctarget = MonsterPerceptionRules.YawTo(ground.x, ground.z, heroPos2.x, heroPos2.z);
            Vector3 camC = ground + new Vector3(2.8f, 1.9f, 3.4f), lookC = (ground + heroPos2) * 0.5f + Vector3.up * 0.6f;
            frames = new List<Texture2D>(); marks = new List<bool>();
            for (int i = 0; i <= 60; i++)
            {
                float t = i * dt;
                bool alert = t >= 0.1f;
                crab.CombatAlert = alert;
                if (alert) cyaw = MonsterPerceptionRules.TurnTowardsYaw(cyaw, ctarget, dt);
                crab.transform.rotation = Quaternion.Euler(0f, cyaw, 0f);
                crab.Step(dt);
                hero2.Pose(heroIdle, Loop(heroIdle, t));
                if (i % 10 == 0) { frames.Add(Shot(camC, lookC, Path.Combine(outDir, string.Format(Inv, "caranguejo_{0:00}_t{1:0.00}s.png", i / 10, t)))); marks.Add(false); }
            }
            Strip(frames, marks, Path.Combine(outDir, "caranguejo_alerta_tira.png"));
            Vector3 cd = (heroPos2 - ground).normalized;
            Shot(ground + cd * 1.6f + Vector3.Cross(Vector3.up, cd) * 1.2f + Vector3.up * 1.0f, ground + Vector3.up * 0.45f, Path.Combine(outDir, "caranguejo_combatidle_close.png"));
            Log.AppendLine(string.Format(Inv, "caranguejo: clipes={0} alerta={1:0.00} giro {2:0.0}° → alvo {3:0.0}°", crab.UsingClips, crab.CombatAlertWeight, cyaw, ctarget));

            // golpe do caranguejo comum (rate 1,9×): quadros até depois do impacto
            crab.AttackRate = MonsterAttackRules.CommonCrabAttackRate;
            int imp = -1; float impT = -1f, tt = 0f;
            crab.AttackImpact += () => { if (imp < 0) { imp = 0; impT = tt; } };
            crab.PlayAttack();
            frames = new List<Texture2D>(); marks = new List<bool>();
            Vector3 camG = ground + cd * 1.4f + Vector3.Cross(Vector3.up, cd) * 2.4f + Vector3.up * 1.3f;
            for (int i = 0; i <= 18; i++)
            {
                tt += dt; crab.Step(dt);
                bool mark = imp == 0; if (mark) imp = 1;
                if (i % 2 == 0 || mark) { frames.Add(Shot(camG, ground + Vector3.up * 0.4f, Path.Combine(outDir, "caranguejo_golpe", $"q_{i:00}{(mark ? "_IMPACTO" : "")}.png"))); marks.Add(mark); }
            }
            Strip(frames, marks, Path.Combine(outDir, "caranguejo_golpe_tira.png"));
            Log.AppendLine(string.Format(Inv, "caranguejo golpe: impacto em {0:F3}s (rate {1:F1}×)", impT, crab.AttackRate));
        }

        // ───────────────────────── emergir da terra ─────────────────────────
        private static void CaptureEmergence(string outDir, Vector3 ground)
        {
            Directory.CreateDirectory(outDir);
            var rise = HeroAnimationController.LoadClipByResourceName(RiseClip);
            var idle = HeroAnimationController.LoadClipByResourceName(Idle);
            string[] species = { Scout, KharDunCrabRules.CommonCrabAssetId, "monster_besta_crosta" };
            const float dt = 1f / 30f;
            foreach (var sp in species)
            {
                var profile = MonsterEmergenceStyleCatalog.Resolve(sp);
                Vector3 camDir = new Vector3(0.45f, 0f, -1f).normalized;
                float targetH = profile.Body == MonsterEmergenceBody.HumanoidClaw ? 2.05f : 1.4f;
                Actor a;
                try { a = Spawn("Models/KharDun/" + sp, ground, targetH, camDir); }
                catch (Exception ex) { Log.AppendLine("emergir: " + ex.Message); continue; }
                var crab = sp == KharDunCrabRules.CommonCrabAssetId ? KharDunCrabCreatureAnimator.Attach(a.Go.transform) : null;
                if (crab != null) Spawned.Add(crab.gameObject);
                Transform root = crab != null ? crab.transform : a.Go.transform; // no jogo e.T do caranguejo é o wrapper
                var fx = DarkSpawnVfxPool.Acquire();
                float draw = MonsterEmergenceStyleCatalog.SigilDrawSeconds, riseS = profile.EmergeSeconds, roar = MonsterEmergenceStyleCatalog.RoarBeatSeconds;
                fx.Play(ground, camDir, profile, draw, riseS, roar, earthOnly: true);
                // câmera baixa e lateral: a linha do chão fica clara (o corpo sai DE BAIXO, nunca de cima)
                Vector3 right = Vector3.Cross(Vector3.up, camDir);
                // câmera de jogo (ARPG ~45°, 6 m): mostra o decal no chão, a poeira subindo e o corpo saindo de baixo
                Vector3 camPos = ground + camDir * 5.4f + right * 1.0f + Vector3.up * 5.0f;
                Vector3 look = ground + Vector3.up * 0.55f;
                var frames = new List<Texture2D>(); var marks = new List<bool>();
                var csv = new StringBuilder("quadro,t,fase,subida01,dy_m,acima_do_chao\n");
                float total = draw + riseS + roar + 0.3f, maxAbove = 0f;
                int q = 0;
                for (float t = 0f; t <= total + 1e-4f; t += dt, q++)
                {
                    fx.StepForCapture(dt);
                    float r01 = Mathf.Clamp01((t - draw) / riseS);
                    KharDunWorldCombatController.ComputeEmergencePose(profile.Body, profile.IsBoss, r01, t, a.Height,
                        out float dy, out float pitch, out float roll, out float spin, out float side, out float scale);
                    if (t < draw) dy = -a.Height * 1.3f; // ainda enterrado (só o chão racha)
                    root.position = ground + Vector3.up * (a.Foot + dy) + right * side;
                    root.rotation = Quaternion.LookRotation(camDir, Vector3.up) * Quaternion.Euler(pitch, spin, roll);
                    maxAbove = Mathf.Max(maxAbove, dy);
                    if (profile.Body == MonsterEmergenceBody.HumanoidClaw)
                    {
                        if (t >= draw && t < draw + riseS && rise != null) a.Pose(rise, Mathf.Clamp((t - draw) / riseS, 0f, 1f) * rise.length);
                        else if (idle != null) a.Pose(idle, Loop(idle, t));
                    }
                    if (crab != null) crab.Step(dt);
                    string fase = t < draw ? "terra_racha" : t < draw + riseS ? "subindo" : "fora";
                    csv.AppendLine(string.Format(Inv, "{0},{1:F3},{2},{3:F2},{4:F3},{5}", q, t, fase, r01, dy, dy > 0.001f ? 1 : 0));
                    if (q % 3 == 0) { frames.Add(Shot(camPos, look, Path.Combine(outDir, sp, $"q_{q:00}_{fase}.png"))); marks.Add(false); }
                }
                fx.Stop();
                File.WriteAllText(Path.Combine(outDir, sp + "_emergir.csv"), csv.ToString());
                Strip(frames, marks, Path.Combine(outDir, sp + "_emergir_tira.png"));
                Log.AppendLine(string.Format(Inv, "emergir {0}: corpo={1} subida={2:F2}s max_acima_do_chao={3:F3}m", sp, profile.Body, riseS, maxAbove));
                ClearSpawned();
            }
        }
    }
}
