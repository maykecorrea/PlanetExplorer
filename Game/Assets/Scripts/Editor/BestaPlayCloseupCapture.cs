using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Round 5: captura em Play (player loop de verdade: KharDunLavaWolfAnimator.LateUpdate → Step → clips + IK) da
    /// Besta da Crosta em close — chase, turn e empurrão (mesma curva de ApplyKnockback, finisher+crit 0,70 m + PlayHit).
    /// Revisão da pata rígida no osso do pé. Saída: /var/tmp/locomotion_caps/r5/play/{*.png, play_frames.csv, play_metrics.csv}.
    /// Batch: -executeMethod PlanetDiscover.EditorTools.BestaPlayCloseupCapture.Run (sem -quit; sai sozinho).
    /// </summary>
    [InitializeOnLoad]
    public static class BestaPlayCloseupCapture
    {
        private const string Flag = "R5BestaPlayCapture";
        private const string Out = "/var/tmp/locomotion_caps/r5/play";
        private const float Dt = 1f / 60f;

        static BestaPlayCloseupCapture()
        {
            if (!SessionState.GetBool(Flag, false)) return;
            Debug.Log("[R5Play] reload, isPlaying=" + EditorApplication.isPlaying);
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (EditorApplication.isPlaying) EditorApplication.delayCall += Begin;
        }

        public static void Run()
        {
            Directory.CreateDirectory(Out);
            SessionState.SetBool(Flag, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode) Begin();
        }

        private struct Scen { public string Name; public int Frames; public Scen(string n, int f) { Name = n; Frames = f; } }
        private static readonly Scen[] Scens = { new Scen("chase", 210), new Scen("turn", 180), new Scen("push", 210) };

        private static bool _begun;
        private static int _si = -1, _f;
        private static GameObject _visual; private static KharDunLavaWolfAnimator _wolf; private static ProceduralQuadrupedRig _rig;
        private static Camera _cam; private static RenderTexture _rt;
        private static Vector3 _knock, _kbStart; private static float _yaw;
        private static readonly Vector3[] _prevFoot = new Vector3[8];
        private static readonly bool[] _prevPlantedCap = new bool[8];
        private static readonly StringBuilder Frames = new StringBuilder("scenario,frame,t,leg,planted,foot_bone_slip_mps,planner_foot_slip_mps,ik_err_m,twist_deg,root_x,root_z,yaw,pelvis_h,head_h,sole_mesh_slip_mps\n");
        private static readonly StringBuilder Log = new StringBuilder();
        private static readonly List<float>[] Slip = new List<float>[3];
        private static float _tWall;

        private static string F(float v) => v.ToString("F4", CultureInfo.InvariantCulture);

        private static void Begin()
        {
            if (_begun) return; _begun = true;
            Debug.Log("[R5Play] begin");
            _tWall = (float)EditorApplication.timeSinceStartup;
            try
            {
                Time.captureFramerate = 60;
                Stage();
                EditorApplication.update += OnFrame;
                EditorApplication.update += Watchdog;
                NextScenario();
            }
            catch (Exception ex) { Debug.LogException(ex); Finish(4); }
        }

        private static void Watchdog()
        {
            if (EditorApplication.timeSinceStartup - _tWall > 600) { Log.AppendLine("watchdog: tempo esgotado"); Finish(5); }
        }

        private static void Stage()
        {
            var l = new GameObject("Sun").AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f;
            l.transform.rotation = Quaternion.Euler(40f, -35f, 0f); l.shadows = LightShadows.Soft;
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.55f;
            fill.transform.rotation = Quaternion.Euler(20f, 150f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 60f;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.32f, 0.30f, 0.30f) };
            ground.GetComponent<Renderer>().sharedMaterial = gm;
            var mm = new Material(gm) { color = new Color(0.8f, 0.78f, 0.7f) };
            for (int i = -60; i <= 60; i++)
                foreach (bool alongX in new[] { true, false })
                {
                    var m = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.Destroy(m.GetComponent<Collider>());
                    m.transform.position = alongX ? new Vector3(0f, 0.002f, i * 0.25f) : new Vector3(i * 0.25f, 0.002f, 0f);
                    m.transform.localScale = alongX ? new Vector3(30f, 0.004f, 0.01f) : new Vector3(0.01f, 0.004f, 30f);
                    m.GetComponent<Renderer>().sharedMaterial = mm;
                }
            _cam = new GameObject("CloseupCam").AddComponent<Camera>();
            _cam.enabled = false; _cam.fieldOfView = 30f; _cam.nearClipPlane = 0.03f;
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
            _rt = new RenderTexture(480, 360, 24); _cam.targetTexture = _rt;
        }

        private static void Spawn()
        {
            if (_wolf != null) UnityEngine.Object.Destroy(_wolf.gameObject);
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + KharDunLavaWolfRules.WolfAssetId);
            _visual = UnityEngine.Object.Instantiate(prefab);
            _visual.name = KharDunLavaWolfRules.WolfAssetId;
            _visual.transform.position = Vector3.zero;
            _wolf = KharDunLavaWolfAnimator.Attach(_visual.transform);
            _wolf.CombatAlert = false; // sem o brilho vermelho da boca na revisão
            // o material do FBX sai branco estourado fora da cena de Khar-Dûn: cinza fosco só para ler a forma da pata
            var gray = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.42f, 0.40f, 0.38f) };
            if (gray.HasProperty("_Smoothness")) gray.SetFloat("_Smoothness", 0.15f);
            foreach (var r in _visual.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = gray; r.sharedMaterials = ms; }
            _rig = _wolf.Legs;
            _yaw = 0f; _knock = Vector3.zero; _pelvis = null; _head = null; _sole = null; _soleFrame = -1;
            Log.AppendLine($"spawn: rig={(_rig != null && _rig.Active)} skeletal={_rig?.IsSkeletal} legs={_rig?.Legs} size={_wolf.Size:F2}");
        }

        private static void NextScenario()
        {
            _si++; _f = 0;
            if (_si >= Scens.Length) { Finish(0); return; }
            Slip[_si] = new List<float>();
            Spawn();
        }

        // EditorApplication.update (em batch não há Game view, então onBeforeRender não dispara): uma vez por quadro, depois do LateUpdate (Step da besta já rodou): mede + fotografa; depois move o wrapper
        // para o próximo quadro, como o combate faz no Update.
        private static int _lastFrame = -1;
        private static void OnFrame()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == _lastFrame) return; // um tick por quadro do player loop
            _lastFrame = Time.frameCount;
            if (_si < 0 || _si >= Scens.Length || _wolf == null) return;
            try { Tick(); } catch (Exception ex) { Debug.LogException(ex); Finish(6); }
        }

        private static void Tick()
        {
            var sc = Scens[_si]; float t = _f * Dt;
            var w = _wolf.transform;
            if (_rig != null && _rig.Active && _sole == null && _f == 1) BuildSoles();
            if (_rig != null && _rig.Active && _f > 0)
                for (int c = 0; c < _rig.Legs; c++)
                {
                    var fb = _rig.FootBone(c) ?? _rig.LowerBone(c);
                    Vector3 p = fb.position; Vector3 d = p - _prevFoot[c]; d.y = 0f;
                    float slip = d.magnitude / Dt; bool pl = _rig.IsFootPlanted(c);
                    if (pl && _prevPlantedCap[c] && _f > 20) Slip[_si].Add(slip); // pouso entra no 2º quadro apoiado (mesma regra das outras capturas)
                    _prevPlantedCap[c] = pl;
                    Frames.AppendLine($"{sc.Name},{_f},{F(t)},{c},{(pl ? 1 : 0)},{F(slip)},{F(PlannerSlip(c))},{F(_rig.LastIkError[c])},{_rig.LastTwist[c]:F1},{F(w.position.x)},{F(w.position.z)},{_yaw:F1},{F(PelvisH())},{F(HeadH())},{F(SoleSlip(c))}");
                }
            if (_rig != null) for (int c = 0; c < _rig.Legs; c++) _prevFoot[c] = (_rig.FootBone(c) ?? _rig.LowerBone(c)).position;

            Shoot(sc.Name, _f % 6 == 0); // renderiza todo quadro (como a câmera do jogo; sem isso o Animation legado fica culled), salva a cada 6

            // movimento do próximo quadro
            float run = KharDunLavaWolfRules.MoveSpeedMetersPerSecond;
            switch (sc.Name)
            {
                case "chase":
                {
                    float v = t < 0.4f ? 0f : t < 2.6f ? run * Mathf.Clamp01((t - 0.4f) / 0.35f) : run * Mathf.Clamp01(1f - (t - 2.6f) / 0.3f);
                    w.position += w.forward * v * Dt; break;
                }
                case "turn":
                    if (t > 0.3f && t < 2.7f) { _yaw += 150f * Dt; w.rotation = Quaternion.Euler(0f, _yaw, 0f); }
                    break;
                case "push":
                    if (_f == 30) { _wolf.PlayHit(); _knock += -w.forward * 0.70f; _kbStart = w.position; }
                    if (_f == 120) { _wolf.PlayHit(); _knock += w.right * 0.37f; }
                    if (_knock.sqrMagnitude > 0.0004f)
                    {
                        Vector3 step = _knock * Mathf.Clamp01(Dt / 0.12f * 1.6f);
                        _knock -= step; if (_knock.sqrMagnitude < 0.0004f) _knock = Vector3.zero;
                        w.position += step;
                    }
                    break;
            }
            _f++;
            if (_f >= sc.Frames)
            {
                var s = Slip[_si]; s.Sort();
                float med = s.Count > 0 ? s[s.Count / 2] : 0f, p90 = s.Count > 0 ? s[(int)(s.Count * 0.9f)] : 0f, mx = s.Count > 0 ? s[s.Count - 1] : 0f;
                Log.AppendLine($"{sc.Name}: osso do pé apoiado med {med:F3} p90 {p90:F3} max {mx:F3} m/s (n {s.Count})");
                NextScenario();
            }
        }

        private static readonly Vector3[] _prevPl = new Vector3[8];
        private static Transform _pelvis;
        private static float PelvisH()
        {
            if (_pelvis == null) foreach (var t in _visual.GetComponentsInChildren<Transform>(true)) if (t.name == "Pelvis" || t.name.EndsWith(":Pelvis")) { _pelvis = t; break; }
            return _pelvis != null ? _pelvis.position.y : -1f;
        }

        private static Transform _head;
        private static float HeadH()
        {
            if (_head == null) foreach (var t in _visual.GetComponentsInChildren<Transform>(true)) if (t.name == "Head" || t.name.EndsWith(":Head")) { _head = t; break; }
            return _head != null ? _head.position.y : -1f;
        }

        // sola da MALHA por perna: vértices com osso dominante na cadeia da perna, 3% mais baixos dela (pega peso de canela na sola)
        private static List<int>[] _sole; private static Mesh _bake; private static SkinnedMeshRenderer _smr;
        private static readonly Vector3[] _prevSole = new Vector3[8]; private static int _soleFrame = -1;
        private static readonly Vector3[] _soleNow = new Vector3[8];
        private static void BuildSoles()
        {
            _smr = null; foreach (var r in _visual.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (_smr == null || r.sharedMesh.vertexCount > _smr.sharedMesh.vertexCount) _smr = r;
            _bake = new Mesh(); _smr.BakeMesh(_bake, true);
            var v = _bake.vertices; var bw = _smr.sharedMesh.boneWeights; var bones = _smr.bones;
            var legOf = new Dictionary<Transform, int>();
            for (int c = 0; c < _rig.Legs; c++) foreach (var t in _rig.LegBone(c).GetComponentsInChildren<Transform>(true)) legOf[t] = c;
            var per = new List<KeyValuePair<int, float>>[_rig.Legs];
            for (int c = 0; c < _rig.Legs; c++) per[c] = new List<KeyValuePair<int, float>>();
            for (int i = 0; i < v.Length; i++)
            {
                var b = bw[i]; int bi = b.boneIndex0; // dominante
                if (bi < bones.Length && bones[bi] != null && legOf.TryGetValue(bones[bi], out int c)) per[c].Add(new KeyValuePair<int, float>(i, _smr.transform.TransformPoint(v[i]).y));
            }
            _sole = new List<int>[_rig.Legs];
            for (int c = 0; c < _rig.Legs; c++)
            {
                per[c].Sort((a, b) => a.Value.CompareTo(b.Value));
                int n = Mathf.Max(3, (int)(per[c].Count * 0.03f));
                _sole[c] = new List<int>(); for (int k = 0; k < n && k < per[c].Count; k++) _sole[c].Add(per[c][k].Key);
            }
            Log.AppendLine("sola da malha: " + string.Join(", ", System.Linq.Enumerable.Select(_sole, l => l.Count.ToString())) + " vértices por perna");
        }
        private static float SoleSlip(int c)
        {
            if (_sole == null) return 0f;
            if (_soleFrame != _f)
            {
                _soleFrame = _f; _smr.BakeMesh(_bake, true); var v = _bake.vertices;
                for (int l = 0; l < _sole.Length; l++) { Vector3 a = Vector3.zero; foreach (int i in _sole[l]) a += _smr.transform.TransformPoint(v[i]); _soleNow[l] = a / Mathf.Max(1, _sole[l].Count); }
            }
            Vector3 d = _soleNow[c] - _prevSole[c]; d.y = 0f; _prevSole[c] = _soleNow[c]; return d.magnitude / Dt;
        }

        private static float PlannerSlip(int c)
        {
            Vector3 p = _rig.FootWorld(c), d = p - _prevPl[c]; d.y = 0f; _prevPl[c] = p; return d.magnitude / Dt;
        }

        private static void Shoot(string scen, bool save)
        {
            Vector3 body = _wolf.transform.position; float sz = _wolf.Size;
            // close lateral-baixo no corpo inteiro + close na pata dianteira esquerda (osso do pé)
            Vector3 fwd = _wolf.transform.forward, right = _wolf.transform.right;
            if (scen == "turn") { fwd = Vector3.forward; right = Vector3.right; }
            Vector3 c = body + Vector3.up * sz * 0.35f;
            Render(c - right * sz * 2.4f + fwd * sz * 0.9f + Vector3.up * sz * 0.35f, c, save ? $"{scen}_body_f{_f:000}" : null);
            if (_rig != null && _rig.Active)
            {
                var fb = _rig.FootBone(0) ?? _rig.LowerBone(0);
                Vector3 p = fb.position; p.y = Mathf.Max(p.y, 0.05f);
                if (save) Render(p - right * sz * 1.5f + fwd * sz * 0.7f + Vector3.up * sz * 0.35f, p + Vector3.up * sz * 0.12f, $"{scen}_paw_f{_f:000}");
            }
        }

        private static void Render(Vector3 from, Vector3 at, string name)
        {
            _cam.transform.position = from; _cam.transform.LookAt(at);
            _cam.Render();
            if (name == null) return;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Out, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        private static bool _done;
        private static void Finish(int code)
        {
            if (_done) return; _done = true;
            EditorApplication.update -= OnFrame;
            EditorApplication.update -= Watchdog;
            SessionState.SetBool(Flag, false);
            try
            {
                File.WriteAllText(Path.Combine(Out, "play_frames.csv"), Frames.ToString());
                File.WriteAllText(Path.Combine(Out, "play_log.txt"), Log.ToString());
            }
            catch (Exception ex) { Debug.LogException(ex); }
            Debug.Log("[R5Play] fim " + code + "\n" + Log);
            if (Application.isBatchMode) { EditorApplication.isPlaying = false; EditorApplication.delayCall += () => EditorApplication.Exit(code); }
        }
    }
}
