using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Dream;
using PlanetDiscover.Presentation.Loading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// feat/dream-world: capturas offscreen do Mundo dos Sonhos (vários pontos × tiers) e da nebulosa de loading procedural.
    /// Batch: -executeMethod PlanetDiscover.Editor.DreamWorldCapture.Run   (saída: PD_DREAM_CAPS ou /var/tmp/dream_caps)
    /// Medição de impacto do pré-load: -executeMethod PlanetDiscover.Editor.DreamWorldCapture.RunPreloadImpact
    /// </summary>
    public static class DreamWorldCapture
    {
        private const int W = 1600, H = 900;
        private static readonly StringBuilder Log = new StringBuilder();
        private static string _out;

        private struct View { public string Name; public Vector3 Cam, Look, Hero; public float HeroYaw, Fov; public bool PlaceHero; }

        private static View V(string n, Vector3 cam, Vector3 look, float fov = 55f) => new View { Name = n, Cam = cam, Look = look, Fov = fov };
        private static View VH(string n, Vector3 hero, float yaw, Vector3 camOffset, Vector3 lookOffset, float fov = 55f) =>
            new View { Name = n, Hero = hero, HeroYaw = yaw, PlaceHero = true, Cam = hero + camOffset, Look = hero + lookOffset, Fov = fov };

        public static void Run()
        {
            _out = Env("PD_DREAM_CAPS", "/var/tmp/dream_caps");
            string only = Env("PD_DREAM_ONLY", "");
            int code = 0;
            try
            {
                Directory.CreateDirectory(_out);
                CaptureNebulaModes();
                var tiers = new List<(string, DreamTier, int)>
                {
                    ("errante", DreamTier.Errante, 1), ("lucido", DreamTier.Lucido, 4), ("fissuras", DreamTier.Lucido, 6), ("pesadelo", DreamTier.Pesadelo, 7),
                };
                foreach (var (name, tier, c) in tiers)
                {
                    if (only.Length > 0 && !only.Contains(name)) continue;
                    CaptureTier(name, tier, c);
                }
                File.WriteAllText(Path.Combine(_out, "capture_log.txt"), Log.ToString());
                Debug.Log("[DreamCapture] OK\n" + Log);
            }
            catch (Exception ex) { Debug.LogException(ex); code = 1; try { File.WriteAllText(Path.Combine(_out, "capture_log.txt"), Log + "\n" + ex); } catch { } }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static string Env(string k, string d) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

        private static void CaptureNebulaModes()
        {
            var sh = Resources.Load<Shader>("Shaders/Loading/PD_LoadingCosmicNebula") ?? Shader.Find("Hidden/PlanetDiscover/LoadingCosmicNebula");
            if (sh == null) { Log.AppendLine("nebula shader NÃO encontrado"); return; }
            var m = new Material(sh);
            string[] names = { "default", "dream_errante", "dream_lucido", "dream_pesadelo", "dream_wake" };
            Color[] acc = { new Color(0.45f, 0.75f, 1f), new Color(1f, 0.78f, 0.42f), new Color(1f, 0.86f, 0.45f), new Color(0.92f, 0.12f, 0.28f), new Color(0.95f, 0.92f, 0.85f) };
            for (int i = 0; i < names.Length; i++)
            {
                m.SetFloat("_Mode", i); m.SetColor("_Accent", acc[i]); m.SetColor("_Accent2", Color.Lerp(acc[i], new Color(0.5f, 0.3f, 1f), 0.6f));
                m.SetFloat("_T", 7.3f); m.SetFloat("_Aspect", W / (float)H);
                var rt = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(null, rt, m);
                Save(rt, Path.Combine(_out, $"loading_nebula_{i}_{names[i]}.png"));
                RenderTexture.ReleaseTemporary(rt);
            }
            UnityEngine.Object.DestroyImmediate(m);
            Log.AppendLine("nebula: 5 modos");
        }

        private static void CaptureTier(string name, DreamTier tier, int crystals)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            DreamWorldState.ResetForTests();
            var go = new GameObject("DreamWorld_Runtime");
            var ctl = go.AddComponent<DreamWorldSceneRuntimeController>();
            var t0 = DateTime.Now;
            ctl.Initialize(tier, crystals, true, false);
            Physics.SyncTransforms();
            Log.AppendLine($"[{name}] build {(DateTime.Now - t0).TotalMilliseconds:0} ms, renderers={go.GetComponentsInChildren<Renderer>().Length}, hero={(ctl.Hero != null)}, partner={(ctl.Partner != null)}");
            foreach (var l in ctl.World.Log) Log.AppendLine("   " + l);
            if (tier == DreamTier.Lucido) ctl.CaptureRevealBridges();
            if (tier == DreamTier.Pesadelo) ctl.CaptureSpawnEchoes(DreamWorldBuilder.Hearth + new Vector3(0, 0, 4), 4);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(6f, true, true);
            SettlePoses(go);

            var H0 = DreamWorldBuilder.Hearth; var HG = DreamWorldBuilder.Hourglass; var LB = DreamWorldBuilder.Library; var DR = DreamWorldBuilder.Doors;
            var SE = DreamWorldBuilder.Sea; var SK = DreamWorldBuilder.SkyIsle; var CO = DreamWorldBuilder.Cocoon;
            var views = new List<View>
            {
                V("00_overview", new Vector3(-150f, 140f, -230f), new Vector3(20f, 0f, 20f), 60f),
                VH("01_hearth_hero", H0 + new Vector3(0, 0, -6f), 20f, new Vector3(-2.5f, 2.6f, -6.5f), new Vector3(1.2f, 1.6f, 3f)),
                V("02_hearth_wide", H0 + new Vector3(-22f, 12f, -26f), H0 + new Vector3(0, 3f, 0)),
                V("03_hourglass_garden", HG + new Vector3(-30f, 14f, -38f), HG + new Vector3(0, 6f, 0)),
                V("04_library_stair", LB + new Vector3(-30f, 10f, -24f), LB + new Vector3(0, 14f, 0)),
                VH("05_hall_doors", DR + new Vector3(16f, 0f, 2f), -90f, new Vector3(5f, 3.5f, -4f), new Vector3(-12f, 2f, 0f)),
                V("06_upward_sea", SE + new Vector3(30f, 10f, 34f), SE + new Vector3(0, 8f, -10f)),
                V("07_sky_isle_lift", SE + new Vector3(-28f, 18f, 10f), SK + new Vector3(0, -6f, 0)),
                V("08_cocoon_heart", CO + new Vector3(-34f, 10f, -30f), CO + new Vector3(0, 8f, 4f)),
                V("09_bridges_from_hearth", H0 + new Vector3(0, 30f, -40f), H0 + new Vector3(40f, 0f, 60f), 65f),
            };
            if (tier == DreamTier.Pesadelo) views.Add(VH("10_nightmare_echoes", H0 + new Vector3(0, 0, -4f), 0f, new Vector3(-3f, 3.2f, -8f), new Vector3(1f, 1.6f, 6f)));
            foreach (var v in views)
            {
                if (v.PlaceHero) ctl.CapturePlaceHero(v.Hero, v.HeroYaw);
                else ctl.CapturePlaceHero(H0 + new Vector3(0, 0, -6f), 0f);
                ctl.CaptureLook(v.Cam, v.Look, v.Fov);
                Render(ctl.Cam, Path.Combine(_out, $"{name}_{v.Name}.png"));
            }
            UnityEngine.Object.DestroyImmediate(go);
            DreamMaterials.ReleaseAll();
        }

        private static void SettlePoses(GameObject root)
        {
            foreach (var a in root.GetComponentsInChildren<HeroAnimationController>(true))
            {
                try { a.EvaluateGraphStepForBatch(0.35f); } catch (Exception ex) { Log.AppendLine("pose: " + ex.Message); }
            }
        }

        private static void Render(Camera cam, string path)
        {
            if (cam == null) { Log.AppendLine("sem câmera"); return; }
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var prevT = cam.targetTexture;
            cam.targetTexture = rt; cam.aspect = W / (float)H; cam.Render();
            cam.targetTexture = prevT; cam.ResetAspect();
            Save(rt, path);
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }

        private static void Save(RenderTexture rt, string path)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        // ------------------------------------------------------------------ impacto do pré-carregamento (PlayMode em batch)
        private const string ImpactKey = "PD_DREAM_IMPACT_RUNNING";

        public static void RunPreloadImpact()
        {
            SessionState.SetBool(ImpactKey, true);
            EditorSceneManager.OpenScene("Assets/Scenes/Scene_DreamWorld.unity", OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void HookImpact()
        {
            if (!SessionState.GetBool(ImpactKey, false)) return;
            EditorApplication.update -= ImpactTick;
            EditorApplication.update += ImpactTick;
        }

        private static double _impactStarted;
        private static void ImpactTick()
        {
            if (!EditorApplication.isPlaying) return;
            if (_impactStarted <= 0)
            {
                _impactStarted = EditorApplication.timeSinceStartup;
                var probe = new GameObject("[PreloadImpactProbe]").AddComponent<LoadingPreloadImpactProbe>();
                probe.SceneToPark = Env("PD_PRELOAD_SCENE", "Scene_KharDun_CenarioB");
                UnityEngine.Object.DontDestroyOnLoad(probe.gameObject);
            }
            bool timeout = EditorApplication.timeSinceStartup - _impactStarted > 420;
            if (!LoadingPreloadImpactProbe.Done && !timeout) return;
            string outDir = Env("PD_DREAM_CAPS", "/var/tmp/dream_caps");
            Directory.CreateDirectory(outDir);
            var ctl = UnityEngine.Object.FindFirstObjectByType<DreamWorldSceneRuntimeController>();
            string extra = $"\nDreamWorld em PlayMode: inicializado={(ctl != null && ctl.Initialized)} tier={(ctl != null ? ctl.Tier.ToString() : "-")} hero={(ctl != null && ctl.Hero != null)} sleep={(ctl != null ? ctl.SleepTotal : 0):0}s\n";
            File.WriteAllText(Path.Combine(outDir, "preload_impact.txt"), (LoadingPreloadImpactProbe.Report ?? "TIMEOUT sem relatório") + extra);
            SessionState.SetBool(ImpactKey, false);
            EditorApplication.update -= ImpactTick;
            EditorApplication.Exit(LoadingPreloadImpactProbe.Done ? 0 : 2);
        }

        // ------------------------------------------------------------------ caminho real loading → sonho (PlayMode em batch)
        private const string PathKey = "PD_DREAM_PATH_RUNNING";

        public static void RunLoadingPath()
        {
            SessionState.SetBool(PathKey, true);
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void HookPath()
        {
            if (!SessionState.GetBool(PathKey, false)) return;
            EditorApplication.update -= PathTick;
            EditorApplication.update += PathTick;
        }

        private static double _pathStarted;
        private static bool _prof; private static int _profNext = -1; private static readonly StringBuilder ProfLog = new StringBuilder();
        private static int _profHits;

        // Dump hierárquico (Profiler do editor) de todo frame do PlayMode acima de 50 ms: quem pesa na ativação.
        private static void ProfTick()
        {
            if (!_prof) return;
            int last = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
            if (_profNext < 0) _profNext = Math.Max(UnityEditorInternal.ProfilerDriver.firstFrameIndex, 0);
            if (_profNext < UnityEditorInternal.ProfilerDriver.firstFrameIndex) _profNext = UnityEditorInternal.ProfilerDriver.firstFrameIndex;
            for (; _profNext <= last; _profNext++)
            {
                using (var v = UnityEditorInternal.ProfilerDriver.GetHierarchyFrameDataView(_profNext, 0,
                           UnityEditor.Profiling.HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                           UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime, false))
                {
                    if (v == null || !v.valid) continue;
                    if (v.frameTimeMs < 50f) continue;
                    _profHits++;
                    string tag = FindTag(v, v.GetRootItemID(), 0) ?? "PD|?";
                    string cat = Classify(v, tag);
                    ProfLog.AppendLine($"=== frame {_profNext} {v.frameTimeMs:0.0} ms  (volta {DreamLoadingPathProbe.CurrentLap}, cena ativa: {SceneManager.GetActiveScene().name}, t={EditorApplication.timeSinceStartup - _pathStarted:0.0}s) {tag} [{cat}]");
                    ProfSummary.Add($"{v.frameTimeMs,7:0.0} ms  {cat,-24} {tag}  (frame {_profNext})");
                    int lines = 0;
                    void Walk(int id, int depth)
                    {
                        var kids = new List<int>(); v.GetItemChildren(id, kids);
                        foreach (var k in kids)
                        {
                            float ms = v.GetItemColumnDataAsFloat(k, UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime);
                            if (ms < (depth > 8 ? 4f : 2f) || lines > 420) continue;
                            lines++;
                            ProfLog.Append(' ', depth * 2).Append(ms.ToString("0.0")).Append("  ").AppendLine(v.GetItemName(k));
                            if (depth < 16) Walk(k, depth + 1);
                        }
                    }
                    Walk(v.GetRootItemID(), 0);
                }
            }
        }

        private static readonly List<string> ProfSummary = new List<string>();

        // rótulo PD|... que a sonda grava a cada frame (amostra de 0 ms, achada sem limiar de tempo)
        private static string FindTag(UnityEditor.Profiling.HierarchyFrameDataView v, int id, int depth)
        {
            var kids = new List<int>(); v.GetItemChildren(id, kids);
            foreach (var k in kids)
            {
                string nm = v.GetItemName(k);
                if (nm.StartsWith("PD|")) return nm;
                if (depth < 7) { var r = FindTag(v, k, depth + 1); if (r != null) return r; }
            }
            return null;
        }

        // Só-editor: o maior bloco do frame é do editor (EditorLoop, validação de fonte, compilação de shader, JIT,
        // banco de busca). Lado do jogo: o resto. A volta 1 é marcada como fria (custos de 1ª execução).
        private static readonly string[] EditorOnlyMarkers = { "EditorLoop", "OnValidate", "CompileGPUProgram", "CreateGPUProgram", "ShaderCompiler", "Shader.Compile", "JIT", "SearchDatabase", "AssetDatabase", "Inspector", "SceneView", "BuildPipelineInterfaces", "OnProcessScene" };
        // GPU de software (llvmpipe/xvfb): a CPU espera o rasterizador em Blit/render de câmera/apresentação.
        private static readonly string[] SwrastMarkers = { "Graphics.Blit", "Gfx.Wait", "WaitForPresent", "Gfx.PresentFrame", "Camera.Render", "Camera.CustomRender", "Inl_RenderCameraStack", "DrawProcedural" };
        private static string Classify(UnityEditor.Profiling.HierarchyFrameDataView v, string tag)
        {
            float frame = v.frameTimeMs; float editorMs = 0f, gpuMs = 0f; string edWhat = null, gpuWhat = null;
            void Walk(int id, int depth)
            {
                var kids = new List<int>(); v.GetItemChildren(id, kids);
                foreach (var k in kids)
                {
                    float ms = v.GetItemColumnDataAsFloat(k, UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime);
                    if (ms < 2f) continue;
                    string nm = v.GetItemName(k);
                    bool ed = false, gp = false;
                    foreach (var m in EditorOnlyMarkers) if (nm.Contains(m)) { ed = true; break; }
                    if (!ed) foreach (var m in SwrastMarkers) if (nm.Contains(m)) { gp = true; break; }
                    if (ed) { editorMs += ms; if (edWhat == null) edWhat = nm; continue; }
                    if (gp) { gpuMs += ms; if (gpuWhat == null) gpuWhat = nm; continue; }
                    if (depth < 14) Walk(k, depth + 1);
                }
            }
            Walk(v.GetRootItemID(), 0);
            string Cut(string x) => x == null ? "" : (x.Length > 18 ? x.Substring(0, 18) : x);
            float game = frame - editorMs - gpuMs;
            if (game > 50f) return $"JOGO({game:0})";
            if (editorMs >= gpuMs) return $"SÓ-EDITOR({Cut(edWhat)}) jogo={game:0}";
            return $"SWRAST({Cut(gpuWhat)}) jogo={game:0}";
        }

        private static string SummaryCounts()
        {
            var sb = new StringBuilder("# contagem de frames > 50 ms por volta (vid=1: overlay/vídeo na tela):\n");
            for (int lap = 1; lap <= DreamLoadingPathProbe.CurrentLap; lap++)
                foreach (var vid in new[] { "vid=1", "vid=0" })
                {
                    int jogo = 0, ed = 0, gpu = 0;
                    foreach (var l in ProfSummary)
                    {
                        if (!l.Contains($"PD|V{lap}|") || !l.Contains(vid)) continue;
                        if (l.Contains("JOGO(")) jogo++; else if (l.Contains("SÓ-EDITOR")) ed++; else gpu++;
                    }
                    sb.AppendLine($"#   volta {lap} {vid}: JOGO={jogo} SÓ-EDITOR={ed} SWRAST={gpu}");
                }
            return sb.ToString();
        }

        private static void PathTick()
        {
            if (!EditorApplication.isPlaying) return;
            ProfTick();
            if (_pathStarted <= 0)
            {
                _prof = Env("PD_PROFILE", "0") == "1";
                if (_prof)
                {
                    UnityEditorInternal.ProfilerDriver.ClearAllFrames();
                    UnityEditorInternal.ProfilerDriver.profileEditor = false;
                    UnityEditorInternal.ProfilerDriver.enabled = true;
                    UnityEngine.Profiling.Profiler.enabled = true;
                }
                _pathStarted = EditorApplication.timeSinceStartup;
                var probe = new GameObject("[DreamLoadingPathProbe]").AddComponent<DreamLoadingPathProbe>();
                int.TryParse(Env("PD_DREAM_CRYSTALS", "1"), out probe.Crystals);
                probe.MeasureWake = Env("PD_DREAM_WAKE", "0") == "1";
                probe.ReturnScene = Env("PD_DREAM_RETURN", "Scene_KharDun_CenarioB");
                int.TryParse(Env("PD_DREAM_LAPS", "1"), out probe.Laps);
                UnityEngine.Object.DontDestroyOnLoad(probe.gameObject);
            }
            bool timeout = EditorApplication.timeSinceStartup - _pathStarted > 780;
            if (!DreamLoadingPathProbe.Done && !timeout) return;
            string outDir = Env("PD_DREAM_CAPS", "/var/tmp/dream_caps");
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, Env("PD_DREAM_PATH_OUT", "loading_path.txt")), DreamLoadingPathProbe.Report ?? "TIMEOUT sem relatório");
            if (_prof)
            {
                ProfTick();
                File.WriteAllText(Path.Combine(outDir, Path.GetFileNameWithoutExtension(Env("PD_DREAM_PATH_OUT", "loading_path.txt")) + "_profile.txt"),
                    $"# frames > 50 ms com hierarquia do Profiler (≥ 2 ms)  frames_lidos até {_profNext}  picos={_profHits}\n"
                    + "# resumo (ms, categoria, rótulo PD|volta|fase|vid=overlay na tela|etapa da transição|passo do init):\n"
                    + string.Join("\n", ProfSummary) + "\n" + SummaryCounts() + "\n\n" + ProfLog);
            }
            SessionState.SetBool(PathKey, false);
            EditorApplication.update -= PathTick;
            EditorApplication.Exit(DreamLoadingPathProbe.Done ? 0 : 2);
        }
    }
}
