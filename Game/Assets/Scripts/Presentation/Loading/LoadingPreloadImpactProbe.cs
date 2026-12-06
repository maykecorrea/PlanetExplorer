using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.Loading;
using UnityEngine;

namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>
    /// Medição (dev/batch): frame time ANTES vs DURANTE o pré-carregamento parqueado de uma cena (Low, ativação travada),
    /// e DEPOIS de parqueada (custo de manter). Escreve um relatório e marca <see cref="Done"/>.
    /// </summary>
    public sealed class LoadingPreloadImpactProbe : MonoBehaviour
    {
        public string SceneToPark = "Scene_KharDun_CenarioB";
        public int WarmupFrames = 90, BaselineFrames = 300, AfterFrames = 180, MaxDuringFrames = 6000;
        public static bool Done { get; private set; }
        public static string Report { get; private set; }
        public static readonly List<string> Errors = new List<string>();

        private enum Phase { Warmup, Baseline, During, After, Finished }
        private Phase _phase;
        private int _n;
        private readonly List<float> _base = new List<float>(), _during = new List<float>(), _after = new List<float>();
        private float _parkStart;
        private double _startCallMs; private int _gateFrames;
        private readonly List<float> _firstDuring = new List<float>();

        private void OnEnable() { Application.logMessageReceived += OnLog; }
        private void OnDisable() { Application.logMessageReceived -= OnLog; }
        private static void OnLog(string msg, string st, LogType t)
        {
            if ((t == LogType.Exception || t == LogType.Error) && Errors.Count < 40) Errors.Add(msg + (t == LogType.Exception ? "\n" + st : ""));
        }

        private void Update()
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            var dir = LoadingPreloadDirector.Ensure();
            switch (_phase)
            {
                case Phase.Warmup:
                    if (LoadingSceneReadyGate.IsHeld) { _gateFrames++; break; } // espera a cena atual terminar de montar (sonho orçado)
                    if (++_n >= WarmupFrames) { _n = 0; _phase = Phase.Baseline; }
                    break;
                case Phase.Baseline:
                    _base.Add(ms);
                    if (++_n >= BaselineFrames)
                    {
                        _n = 0; _phase = Phase.During; _parkStart = Time.realtimeSinceStartup;
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        bool ok = dir.StartParked(SceneToPark);
                        _startCallMs = sw.Elapsed.TotalMilliseconds;
                        if (!ok) { Finish("StartParked falhou para " + SceneToPark); }
                    }
                    break;
                case Phase.During:
                    _during.Add(ms);
                    if (_firstDuring.Count < 8) _firstDuring.Add(ms);
                    if (dir.ParkedProgress >= 0.9f - 1e-4f || ++_n >= MaxDuringFrames) { _n = 0; _phase = Phase.After; }
                    break;
                case Phase.After:
                    _after.Add(ms);
                    if (++_n >= AfterFrames) Finish(null);
                    break;
            }
        }

        private static string Stats(List<float> v)
        {
            if (v.Count == 0) return "n=0";
            var s = new List<float>(v); s.Sort();
            float avg = 0f; foreach (var x in s) avg += x; avg /= s.Count;
            float P(float p) => s[Mathf.Clamp(Mathf.CeilToInt(p * s.Count) - 1, 0, s.Count - 1)];
            int hitches = 0; foreach (var x in s) if (x > ScenePreloadRules.HitchMs) hitches++;
            return $"n={s.Count} avg={avg:0.00}ms p50={P(0.5f):0.00} p95={P(0.95f):0.00} p99={P(0.99f):0.00} worst={s[s.Count - 1]:0.00} hitches>{ScenePreloadRules.HitchMs:0}ms={hitches}";
        }

        private void Finish(string error)
        {
            _phase = Phase.Finished;
            var dir = LoadingPreloadDirector.Instance;
            var sb = new StringBuilder();
            sb.AppendLine("# Impacto do pré-carregamento (frame time, ms)");
            sb.AppendLine($"cena={SceneToPark} prioridade=Low allowSceneActivation=false unity={Application.unityVersion} editor={Application.isEditor} batch={Application.isBatchMode}");
            sb.AppendLine($"segundos até parquear (0.9) = {Time.realtimeSinceStartup - _parkStart:0.00}  progress={(dir != null ? dir.ParkedProgress : -1f):0.00}");
            sb.AppendLine($"chamada StartParked (LoadSceneAsync) = {_startCallMs:0.00} ms  · primeiros frames durante: {string.Join(" ", _firstDuring.ConvertAll(x => x.ToString("0.0")))}");
            sb.AppendLine($"shader nebulosa: cargas síncronas = {LoadingVideoBackdrop.SyncNebulaLoads}");
            sb.AppendLine($"montagem da cena atual (portão): {_gateFrames} frames · {LoadingSceneReadyGate.LastReport}");
            sb.AppendLine("ANTES   : " + Stats(_base));
            sb.AppendLine("DURANTE : " + Stats(_during));
            sb.AppendLine("DEPOIS  : " + Stats(_after) + "  (cena parqueada mantida)");
            if (dir != null) sb.AppendLine("diretor : " + dir.LastImpact);
            if (error != null) sb.AppendLine("ERRO: " + error);
            sb.AppendLine($"erros/exceções no log: {Errors.Count}");
            foreach (var e in Errors) sb.AppendLine("  - " + e.Replace("\n", "\n    "));
            Report = sb.ToString();
            Debug.Log(Report);
            Done = true;
        }
    }
}
