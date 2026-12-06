using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Core.Loading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>Medição de impacto do pré-carregamento (frame time antes × durante), exposta para testes e log.</summary>
    public struct PreloadImpactSample
    {
        public string SceneName;
        public float BaselineAvgMs, BaselineP95Ms, BaselineWorstMs;
        public float DuringAvgMs, DuringP95Ms, DuringWorstMs;
        public int DuringFrames;
        public float SecondsToParked;
        public override string ToString() =>
            $"[Preload] {SceneName}: antes avg {BaselineAvgMs:0.00} / p95 {BaselineP95Ms:0.00} / pior {BaselineWorstMs:0.00} ms · " +
            $"durante avg {DuringAvgMs:0.00} / p95 {DuringP95Ms:0.00} / pior {DuringWorstMs:0.00} ms ({DuringFrames} frames, parqueou em {SecondsToParked:0.00} s)";
    }

    /// <summary>
    /// Pré-carregamento invisível (t547u/t548u). Enquanto o jogador joga:
    /// 1) mantém preparado (pausado no 1º frame) o vídeo de loading da(s) próxima(s) transição(ões) provável(is);
    /// 2) ao se aproximar de uma entrada (25–40 m, se aproximando, fora de combate, frame estável) começa
    ///    LoadSceneAsync da cena destino com allowSceneActivation=false e backgroundLoadingPriority=Low;
    ///    ao cruzar, <see cref="UI.MapTransitionLoadingController"/> usa a cena parqueada (ativação quase instantânea).
    /// Regras puras em <see cref="ScenePreloadRules"/>. Nunca roda trabalho em frame com hitch ou em combate.
    /// </summary>
    public sealed class LoadingPreloadDirector : MonoBehaviour
    {
        /// <summary>Fonte de candidatos da cena atual (KharDun, Nave, Sonho). Retorna false se a cena não quer pré-load agora.</summary>
        public delegate bool CandidateSource(List<PreloadCandidate> into, out bool inHeavyCombat);

        private static LoadingPreloadDirector _instance;
        public static LoadingPreloadDirector Instance => _instance;

        /// <summary>Durante o descarte de uma cena parqueada errada, os controladores de cena não inicializam (Start sai cedo).</summary>
        public static bool SuppressSceneInitialization { get; private set; }

        /// <summary>Desliga só o LoadSceneAsync preditivo (ex.: QA). Vídeos continuam sendo preparados.</summary>
        public static bool PredictiveSceneLoadEnabled = true;
        public static float TargetFrameMs = 16.67f;
        public static long MemoryBudgetBytes = ScenePreloadRules.DefaultMemoryBudgetBytes;

        private CandidateSource _source;
        private UnityEngine.Object _sourceOwner;
        private readonly List<PreloadCandidate> _candidates = new List<PreloadCandidate>(8);
        private readonly Dictionary<string, float> _lastDistance = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _dwell = new Dictionary<string, float>();
        private readonly FrameTimeWindow _frames = new FrameTimeWindow(60);
        private readonly FrameTimeWindow _during = new FrameTimeWindow(600);
        private float _evalTimer;
        private bool _inCombat;

        private AsyncOperation _parkedOp;
        private string _parkedScene;
        private float _parkedStartedAt;
        private bool _parkedMeasured;
        private PreloadImpactSample _pendingSample;

        public string ParkedScene => _parkedOp != null ? _parkedScene : null;
        public bool HasParked => _parkedOp != null;
        public float ParkedProgress => _parkedOp != null ? _parkedOp.progress : 0f;
        public bool ParkedIsStale { get; private set; }
        public PreloadImpactSample LastImpact { get; private set; }
        public IReadOnlyList<PreloadCandidate> Candidates => _candidates;

        public static LoadingPreloadDirector Ensure()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("[LoadingPreloadDirector]");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<LoadingPreloadDirector>();
            go.AddComponent<LoadingVideoBackdrop>();
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; SuppressSceneInitialization = false; PredictiveSceneLoadEnabled = true; }

        private void Awake() { if (_instance == null) _instance = this; }
        private void OnDestroy() { if (_instance == this) _instance = null; }

        /// <summary>A cena atual registra quem fornece os candidatos (troca sozinho quando o dono morre).</summary>
        public void RegisterSource(UnityEngine.Object owner, CandidateSource source)
        {
            _sourceOwner = owner; _source = source;
            _lastDistance.Clear(); _dwell.Clear();
        }

        public void UnregisterSource(UnityEngine.Object owner)
        {
            if (_sourceOwner == owner) { _source = null; _sourceOwner = null; }
        }

        private void Update()
        {
            float dtMs = Time.unscaledDeltaTime * 1000f;
            _frames.Push(dtMs);
            if (_parkedOp != null && !_parkedMeasured)
            {
                _during.Push(dtMs);
                if (_parkedOp.progress >= 0.9f - 1e-4f) FinishMeasurement();
            }

            if (UI.MapTransitionLoadingController.IsAnyTransitioning) return;
            _evalTimer -= Time.unscaledDeltaTime;
            if (_evalTimer > 0f) return;
            _evalTimer = 0.25f;

            _candidates.Clear();
            if (_source == null || _sourceOwner == null) { _source = null; return; }
            bool ok;
            try { ok = _source(_candidates, out _inCombat); }
            catch (Exception ex) { Debug.LogWarning("[Preload] fonte falhou: " + ex.Message); ok = false; }
            if (!ok) return;

            // dwell / aproximação
            for (int i = 0; i < _candidates.Count; i++)
            {
                var c = _candidates[i];
                string k = c.Id ?? c.SceneName;
                bool approaching = _lastDistance.TryGetValue(k, out float last) && c.Distance < last - 0.05f;
                _lastDistance[k] = c.Distance;
                c.Approaching = approaching;
                _dwell[k] = c.Distance <= c.StartRadius ? (_dwell.TryGetValue(k, out float d) ? d + 0.25f : 0.25f) : 0f;
                _candidates[i] = c;
            }

            bool budgetOk = ScenePreloadRules.FrameBudgetAllows(_frames.AverageMs, _frames.WorstMs, TargetFrameMs, _inCombat);
            if (!budgetOk) return; // t548u: frame ruim ou combate → nenhum trabalho novo

            TickVideoPrewarm();
            TickScenePreload();
        }

        private void TickVideoPrewarm()
        {
            var backdrop = LoadingVideoBackdrop.Ensure();
            var ids = ScenePreloadRules.MapIdsToPrepare(_candidates);
            var keep = new List<string>(ids.Count);
            foreach (var id in ids)
            {
                string scene = null;
                foreach (var c in _candidates) if (c.MapId == id) { scene = c.SceneName; break; }
                var meta = UI.MapTransitionLoadingController.GetMetadataForMap(id);
                string rel = LoadingVideoBackdrop.ResolveVideo(id, meta?.BackgroundResourcePath, scene);
                if (rel == null) continue;
                keep.Add(rel);
                backdrop.Prewarm(rel); // no máximo 1 Prepare em voo por vez
            }
            backdrop.TrimPreparedTo(keep);
        }

        private void TickScenePreload()
        {
            if (_parkedOp != null)
            {
                ParkedIsStale = ScenePreloadRules.IsStale(_parkedScene, _candidates);
                return; // Unity não aborta: mantém (custo de 1 cena) e resolve no próximo pedido
            }
            if (!PredictiveSceneLoadEnabled) return;
            int best = ScenePreloadRules.PickBest(_candidates, 1f, true);
            if (best < 0) return;
            var cand = _candidates[best];
            string k = cand.Id ?? cand.SceneName;
            float dwell = _dwell.TryGetValue(k, out float d) ? d : 0f;
            long free = EstimateFreeBytes();
            bool memOk = ScenePreloadRules.WithinMemoryBudget(free, MemoryBudgetBytes);
            if (!ScenePreloadRules.ShouldStartSceneLoad(cand, dwell, false, true, memOk, UI.MapTransitionLoadingController.IsAnyTransitioning)) return;
            if (string.Equals(SceneManager.GetActiveScene().name, cand.SceneName, StringComparison.Ordinal)) return;
            if (!Application.CanStreamedLevelBeLoaded(cand.SceneName)) return;
            StartParked(cand.SceneName);
        }

        private static long EstimateFreeBytes()
        {
            try
            {
                long total = (long)SystemInfo.systemMemorySize * 1024L * 1024L;
                long used = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
                return total > 0 ? total - used : -1;
            }
            catch { return -1; }
        }

        /// <summary>Começa a cena em segundo plano, parqueada a 90%. Público para o teste de impacto.</summary>
        public bool StartParked(string sceneName)
        {
            if (_parkedOp != null || string.IsNullOrEmpty(sceneName)) return false;
            Application.backgroundLoadingPriority = ThreadPriority.Low; // ~2 ms/frame de integração na main thread
            bool additive = UI.MapTransitionLoadingController.AdditiveSceneSwap;
            var op = SceneManager.LoadSceneAsync(sceneName, additive ? LoadSceneMode.Additive : LoadSceneMode.Single);
            if (op == null) { Application.backgroundLoadingPriority = ThreadPriority.Normal; return false; }
            _parkedAdditive = additive;
            op.allowSceneActivation = false;
            op.priority = -10;
            _parkedOp = op; _parkedScene = sceneName; _parkedStartedAt = Time.realtimeSinceStartup;
            ParkedIsStale = false;
            _parkedMeasured = false;
            _pendingSample = new PreloadImpactSample
            {
                SceneName = sceneName,
                BaselineAvgMs = _frames.AverageMs, BaselineP95Ms = _frames.Percentile(0.95f), BaselineWorstMs = _frames.WorstMs
            };
            _during.Clear();
            Debug.Log($"[Preload] cena '{sceneName}' pré-carregando em segundo plano (Low, ativação travada).");
            return true;
        }

        private void FinishMeasurement()
        {
            _parkedMeasured = true;
            var s = _pendingSample;
            s.DuringAvgMs = _during.AverageMs; s.DuringP95Ms = _during.Percentile(0.95f); s.DuringWorstMs = _during.WorstMs;
            s.DuringFrames = _during.Count;
            s.SecondsToParked = Time.realtimeSinceStartup - _parkedStartedAt;
            LastImpact = s;
            Debug.Log(s.ToString());
        }

        /// <summary>
        /// Chamado pela transição real: devolve a operação parqueada se for a cena pedida (e a remove do diretor),
        /// ou indica que precisa descartar outra. Sobe a prioridade para High (só na transição real).
        /// </summary>
        private bool _parkedAdditive;
        /// <summary>A última operação devolvida por <see cref="Claim"/> foi parqueada em modo aditivo.</summary>
        public bool LastClaimAdditive { get; private set; }

        public PreloadRequestResolution Claim(string requestedScene, out AsyncOperation op)
        {
            op = null;
            LastClaimAdditive = false;
            var res = ScenePreloadRules.ResolveRequest(ParkedScene, requestedScene);
            Application.backgroundLoadingPriority = ThreadPriority.High;
            if (res == PreloadRequestResolution.UseParked)
            {
                op = _parkedOp; op.priority = 10; LastClaimAdditive = _parkedAdditive;
                if (!_parkedMeasured) FinishMeasurement();
                _parkedOp = null; _parkedScene = null;
            }
            return res;
        }

        /// <summary>
        /// Ativa a cena parqueada ERRADA sob a tela de loading com init dos controladores suprimido; a seguir a
        /// transição carrega a cena certa em modo Single (que descarta esta). Nada do jogador é tocado.
        /// </summary>
        public IEnumerator DiscardParkedRoutine()
        {
            if (_parkedOp == null) yield break;
            var op = _parkedOp; string scene = _parkedScene;
            _parkedOp = null; _parkedScene = null;
            SuppressSceneInitialization = true;
            bool additive = _parkedAdditive;
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            yield return null; yield return null; // deixa os Start() suprimidos passarem
            SuppressSceneInitialization = false;
            if (additive)
            {
                // aditiva: a cena errada entrou AO LADO da atual — descarrega só ela
                var sc = SceneManager.GetSceneByName(scene);
                if (sc.IsValid() && sc.isLoaded && sc != SceneManager.GetActiveScene())
                {
                    var un = SceneManager.UnloadSceneAsync(sc);
                    while (un != null && !un.isDone) yield return null;
                }
            }
            Debug.Log($"[Preload] cena parqueada '{scene}' descartada sob o loading (outra transição pedida).");
        }

        /// <summary>Restaura a prioridade padrão depois que a transição real termina.</summary>
        public static void RestoreDefaultPriority() { Application.backgroundLoadingPriority = ThreadPriority.Normal; }
    }
}
