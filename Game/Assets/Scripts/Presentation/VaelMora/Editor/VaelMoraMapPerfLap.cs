using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PlanetDiscover.Core.VaelMora;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora.EditorTools
{
    /// <summary>
    /// Volta de desempenho no mapa da fase 3 (Play Mode): o herói percorre a rota principal (Margem → Portão → Bosque/ponte de raízes →
    /// Ruínas/Covil → Templo) 3 vezes. Volta 1 = fria (streaming dos chunks), 2 = quente com render, 3 = quente sem câmera (só CPU, tira o
    /// rasterizador por software do xvfb da conta). Resultado em $VM_MAP_CAPS/perf_lap.txt.
    /// Batch: -executeMethod PlanetDiscover.Presentation.VaelMora.EditorTools.VaelMoraMapPerfLap.Run
    /// </summary>
    public static class VaelMoraMapPerfLap
    {
        private const string Key = "VM_MAP_PERF_LAP";
        private static readonly Vector2[] Route =
        {
            new Vector2(250, 58), new Vector2(250, 150), new Vector2(250, 204), new Vector2(250, 250), new Vector2(204, 250), new Vector2(160, 254),
            new Vector2(118, 256), new Vector2(84, 260), new Vector2(118, 256), new Vector2(204, 250), new Vector2(250, 250), new Vector2(296, 250),
            new Vector2(352, 250), new Vector2(372, 292), new Vector2(408, 354), new Vector2(372, 292), new Vector2(296, 250), new Vector2(250, 250),
            new Vector2(250, 296), new Vector2(250, 396), new Vector2(250, 296), new Vector2(250, 204), new Vector2(250, 58),
        };

        public static void Run()
        {
            EditorSceneManager.OpenScene(VaelMoraIds.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }

        private static int _lap = -1, _seg; private static float _t, _wait, _total;
        private static readonly List<float>[] _dt = { new List<float>(), new List<float>(), new List<float>() };
        private static VaelMoraSceneRuntimeController _ctrl;

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) { _total += 0.01f; if (_total > 60f) Finish("não entrou no Play"); return; }
            if (_ctrl == null) { _ctrl = Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>(); _wait = Time.realtimeSinceStartup; return; }
            if (!_ctrl.Initialized || _ctrl.Hero == null) return;
            _ctrl.DebugSkipDialogue();
            var d = _ctrl.MapDresser;
            if (_lap < 0)
            {
                // relógio real: o 1º quadro do Play tem unscaledDeltaTime enorme (carga da cena) e estourava a espera
                float waited = Time.realtimeSinceStartup - _wait;
                if (d != null && d.Done && waited > 2f) { _lap = 0; _seg = 0; _t = 0f; }
                if (waited > 300f) Finish("dresser não terminou");
                return;
            }
            if (_lap < 3) _dt[_lap].Add(Time.unscaledDeltaTime * 1000f);
            // avança 9 m por quadro "de jogo" fixo (1/60 s) para que as 3 voltas sejam idênticas
            float step = 9f / 60f;
            var a = Route[_seg]; var b = Route[_seg + 1]; float len = Vector2.Distance(a, b);
            _t += step / Mathf.Max(0.01f, len);
            while (_t >= 1f && _seg < Route.Length - 2) { _t -= 1f; _seg++; a = Route[_seg]; b = Route[_seg + 1]; len = Vector2.Distance(a, b); }
            if (_t >= 1f)
            {
                _lap++; _seg = 0; _t = 0f;
                if (_lap == 2) foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.enabled = false;
                if (_lap >= 3) { Finish(null); return; }
            }
            var p = Vector2.Lerp(a, b, Mathf.Clamp01(_t));
            _ctrl.DebugTeleport(new Vector3(p.x, 3f, p.y));
        }

        private static void Finish(string err)
        {
            EditorApplication.update -= Tick; SessionState.SetBool(Key, false);
            var sb = new StringBuilder();
            if (err != null) sb.AppendLine("ERRO: " + err);
            string[] names = { "volta1_fria_render", "volta2_quente_render", "volta3_quente_sem_camera(CPU)" };
            for (int i = 0; i < 3; i++)
            {
                var l = _dt[i]; if (l.Count == 0) { sb.AppendLine(names[i] + ": sem dados"); continue; }
                var s = l.OrderBy(x => x).ToList();
                sb.AppendLine($"{names[i]}: quadros={l.Count} média={l.Average():0.0}ms p50={s[s.Count / 2]:0.0} p95={s[(int)(s.Count * 0.95)]:0.0} p99={s[(int)(s.Count * 0.99)]:0.0} max={s[s.Count - 1]:0.0} >50ms={l.Count(x => x > 50f)} >33ms={l.Count(x => x > 33f)}");
            }
            var d = _ctrl != null ? _ctrl.MapDresser : null;
            if (d != null) sb.AppendLine($"dresser: peças={d.Instantiated} faltando={d.MissingPrefabs} pior fatia de montagem={d.WorstSliceMs:0.0}ms trocas de chunk={d.ChunkToggles} pior troca={d.WorstToggleMs:0.0}ms");
            sb.AppendLine("gpu=" + SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType);
            string dir = System.Environment.GetEnvironmentVariable("VM_MAP_CAPS") ?? "/var/tmp/phase3_assets/caps/map";
            Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "perf_lap.txt"), sb.ToString());
            Debug.Log("[MapPerf]\n" + sb);
            EditorApplication.isPlaying = false;
            if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(err == null ? 0 : 2);
        }
    }
}
