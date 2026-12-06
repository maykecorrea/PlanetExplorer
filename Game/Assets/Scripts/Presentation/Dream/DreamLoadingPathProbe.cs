using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Presentation.Loading;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Medição (dev/batch) do caminho REAL: cena qualquer → tela de loading (vídeo + aquecimentos) → ativação do sonho →
    /// montagem orçada sob o portão → fade → sonho jogável; opcionalmente acorda e mede o spawn do herói na volta.
    /// Registra o tempo de cada frame por fase e os relatórios de aquecimento/montagem. Escreve <see cref="Report"/>.
    /// </summary>
    public sealed class DreamLoadingPathProbe : MonoBehaviour
    {
        public int Crystals = 1;
        public string ReturnScene = "Scene_KharDun_CenarioB";
        public bool MeasureWake;
        /// <summary>Voltas completas (sonho → acordar). A 2ª volta mede o caminho já sem custos de 1ª vez do editor (JIT, compilação de shader, validação de fonte).</summary>
        public int Laps = 1;
        public static int CurrentLap { get; private set; } = 1;
        public static bool Done { get; private set; }
        public static string Report { get; private set; }
        public static readonly List<string> Errors = new List<string>();

        private enum Phase { Settle, Loading, Gate, Fade, Dream, Waking, Back, Finished }
        private Phase _phase;
        private int _n;
        private readonly Dictionary<string, List<float>> _ms = new Dictionary<string, List<float>>();
        private readonly List<string> _order = new List<string>();
        private readonly StringBuilder _log = new StringBuilder();
        private float _t0;
        private GameSession _session;

        private void OnEnable() { Application.logMessageReceived += OnLog; }
        private void OnDisable() { Application.logMessageReceived -= OnLog; }
        private void OnLog(string msg, string st, LogType t)
        {
            if ((t == LogType.Exception || t == LogType.Error) && Errors.Count < 40) Errors.Add(msg + (t == LogType.Exception ? "\n" + st : ""));
            if (msg.StartsWith("[FontWarm]") || msg.StartsWith("[HeroWarm]") || msg.StartsWith("[DreamBuild]")) _log.AppendLine($"  t={Time.realtimeSinceStartup - _t0:0.00}s {msg}");
        }

        private void Start()
        {
            Application.targetFrameRate = 1000; QualitySettings.vSyncCount = 0; // frame time = trabalho real (sem teto de 30/60 Hz)
            _session = new GameSession(7742);
        }

        private void Add(Phase p, float ms) => AddKey(Laps > 1 ? $"V{CurrentLap}.{p}" : p.ToString(), ms);

        private void AddKey(string k, float ms)
        {
            if (!_ms.TryGetValue(k, out var l)) { _ms[k] = l = new List<float>(); _order.Add(k); }
            l.Add(ms);
        }

        private bool _visPrev;

        private void Update()
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            // o delta deste Update é a duração do frame anterior: conta como "vídeo" se o overlay estava na tela nele
            if (_visPrev && _phase != Phase.Settle && _phase != Phase.Finished) AddKey(Laps > 1 ? $"V{CurrentLap}.VIDEO" : "VIDEO", ms);
            _visPrev = MapTransitionLoadingController.OverlayVisible;
            // rótulo do frame para o profiler (t564u): volta|fase|vídeo|etapa da transição|passo do init
            string tag = $"PD|V{CurrentLap}|{_phase}|vid={(_visPrev ? 1 : 0)}|{FrameTag.Stage}|{FrameTag.Init}";
            UnityEngine.Profiling.Profiler.BeginSample(tag); UnityEngine.Profiling.Profiler.EndSample();
            string active = SceneManager.GetActiveScene().name;
            bool trans = MapTransitionLoadingController.IsAnyTransitioning;
            switch (_phase)
            {
                case Phase.Settle:
                    if (++_n < 60) break;
                    if (CurrentLap == 1) _t0 = Time.realtimeSinceStartup;
                    else _log.AppendLine($"--- volta {CurrentLap} (t={Time.realtimeSinceStartup - _t0:0.00}s, partindo de {active}) ---");
                    DreamWorldState.ResetForTests();
                    var ticket = new DreamReturnTicket { IsValid = true, SceneName = ReturnScene, MapId = MapTransitionLoadingController.ResolveDefaultMapIdForScene(ReturnScene), X = 0, Y = 0, Z = 0 };
                    bool ok = DreamWorldDirector.BeginDream(_session, ticket, Crystals, true);
                    _log.AppendLine($"BeginDream ok={ok} tier={DreamWorldState.Tier} crystals={Crystals}");
                    if (!ok) { Finish(); return; }
                    _phase = Phase.Loading; _n = 0;
                    break;
                case Phase.Loading:
                    Add(Phase.Loading, ms);
                    if (active == DreamWorldRules.SceneName) { _phase = Phase.Gate; _log.AppendLine($"  t={Time.realtimeSinceStartup - _t0:0.00}s cena do sonho ativa (1º frame={ms:0.0}ms)"); }
                    break;
                case Phase.Gate:
                    Add(Phase.Gate, ms);
                    if (!LoadingSceneReadyGate.IsHeld) { _phase = Phase.Fade; _log.AppendLine($"  t={Time.realtimeSinceStartup - _t0:0.00}s portão liberado"); }
                    break;
                case Phase.Fade:
                    Add(Phase.Fade, ms);
                    if (!trans) { _phase = Phase.Dream; _n = 0; _log.AppendLine($"  t={Time.realtimeSinceStartup - _t0:0.00}s loading fechou"); }
                    break;
                case Phase.Dream:
                    Add(Phase.Dream, ms);
                    if (++_n >= 240)
                    {
                        var ctl = FindFirstObjectByType<DreamWorldSceneRuntimeController>();
                        if (ctl != null && ctl.World != null) foreach (var l in ctl.World.Log) if (l.StartsWith("[DreamActors]")) _log.AppendLine("  " + l);
                        _log.AppendLine($"  herói={(ctl != null && ctl.Hero != null)} tier={(ctl != null ? ctl.Tier.ToString() : "-")}");
                        if (!MeasureWake) { Finish(); return; }
                        DreamWorldDirector.Wake(DreamWakeReason.Button);
                        _phase = Phase.Waking; _n = 0;
                    }
                    break;
                case Phase.Waking:
                    Add(Phase.Waking, ms);
                    if (active == ReturnScene && !trans) { _phase = Phase.Back; _n = 0; _log.AppendLine($"  t={Time.realtimeSinceStartup - _t0:0.00}s voltou para {ReturnScene}; spawn do herói: {HeroRuntimeSpawnAndLocomotion.LastSpawnTimings}"); }
                    else if (++_n > 20000) Finish();
                    break;
                case Phase.Back:
                    Add(Phase.Back, ms);
                    if (++_n >= 120) { _log.AppendLine("  KharDun init (etapas, ms): " + KharDunSceneRuntimeController.LastInitTimings);
                        _log.AppendLine("    vitals: " + UI.CompactSceneVitalsAndClassBarHud.LastInitTimings);
                        _log.AppendLine("    gameplayUi: " + PlanetDiscover.Presentation.Input.GameplayUiRuntime.LastInitTimings);
                        _log.AppendLine("    init piores frames: " + KharDunSceneRuntimeController.LastInitWorstFrames);
                        _log.AppendLine("  troca de cena: " + UI.MapTransitionLoadingController.LastSwapReport);
                        _log.AppendLine("  por baixo do overlay (pausados): " + UI.MapTransitionLoadingController.LastUnderlayReport);
                        _log.AppendLine("  limpeza de assets depois do fade: " + UI.MapTransitionLoadingController.LastPostFadeCleanupReport);
                        _log.AppendLine("  fonte do overlay: " + UI.MapTransitionLoadingController.LastOverlayWarmReport);
                        _log.AppendLine("  shaders: " + LoadingShaderPrewarm.LastReport);
                        _log.AppendLine("  ícones do HUD: " + LoadingWarmup.LastUiIconsReport);
                        if (CurrentLap < Laps) { CurrentLap++; _phase = Phase.Settle; _n = 0; }
                        else Finish(); }
                    break;
            }
        }

        private void Finish()
        {
            if (_phase == Phase.Finished) return;
            _phase = Phase.Finished;
            var sb = new StringBuilder();
            sb.AppendLine("# Caminho real loading → sonho (frame time sem teto, ms)");
            sb.AppendLine($"unity={Application.unityVersion} editor={Application.isEditor} batch={Application.isBatchMode}");
            foreach (var key in _order)
            {
                var kv = new KeyValuePair<string, List<float>>(key, _ms[key]);
                var l = new List<float>(kv.Value); if (l.Count == 0) continue; l.Sort();
                float sum = 0; foreach (var v in l) sum += v;
                int over16 = 0, over33 = 0, over50 = 0; foreach (var v in l) { if (v > 16.7f) over16++; if (v > 33.4f) over33++; if (v > 50f) over50++; }
                sb.AppendLine($"{kv.Key,-12}: n={l.Count} avg={sum / l.Count:0.0} p50={l[l.Count / 2]:0.0} p95={l[(int)(l.Count * 0.95f)]:0.0} pior={l[l.Count - 1]:0.0} >16.7={over16} >33={over33} >50={over50}");
                // 5 piores frames
                sb.Append("          piores: "); for (int i = l.Count - 1; i >= Math.Max(0, l.Count - 5); i--) sb.Append(l[i].ToString("0.0")).Append(' '); sb.AppendLine();
            }
            sb.AppendLine("eventos:"); sb.Append(_log);
            sb.AppendLine(LoadingWarmup.LastFontReport);
            sb.AppendLine(LoadingWarmup.LastHeroReport);
            sb.AppendLine($"erros/exceções no log: {Errors.Count}");
            foreach (var e in Errors) sb.AppendLine("  - " + e);
            Report = sb.ToString();
            Done = true;
        }
    }
}
