using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>
    /// Troca de cena aditiva sob a tela de loading (t563u). Com LoadSceneMode.Single o Unity descarrega a cena antiga,
    /// roda GC.Collect e UnloadUnusedAssets dentro do MESMO frame da ativação (no editor: 321 ms só de GC) — o vídeo
    /// congela. Aqui:
    /// 1. antes da ativação, as raízes da cena antiga são desligadas uma a uma, dentro de um orçamento por frame;
    /// 2. no sceneLoaded da cena nova (depois de Awake/OnEnable, antes dos Start) os objetos que os Awake criaram na
    ///    cena antiga (ainda ativa) são movidos para a nova, e a nova vira a cena ativa — os Start já a veem ativa;
    /// 3. a cena antiga é descarregada com UnloadSceneAsync; a limpeza de assets fica para o início da próxima
    ///    transição (<see cref="UnloadUnusedAssetsBeforeNextTransition"/>), antes do vídeo aparecer.
    /// </summary>
    public sealed class AdditiveSceneSwap
    {
        public static bool PendingAssetCleanup { get; private set; }

        private readonly string _target;
        private readonly List<Scene> _old;
        private readonly HashSet<GameObject> _known = new HashSet<GameObject>();
        private bool _armed;
        public Scene NewScene { get; private set; }
        public string Report => _report.ToString().Trim();
        private readonly System.Text.StringBuilder _report = new System.Text.StringBuilder();

        public AdditiveSceneSwap(string targetScene, List<Scene> oldScenes)
        {
            _target = targetScene; _old = oldScenes ?? new List<Scene>();
        }

        public IEnumerator DeactivateOldRoots(double budgetMs)
        {
            var frame = Stopwatch.StartNew(); var total = Stopwatch.StartNew();
            double worst = 0, worstRoot = 0; string worstName = ""; int roots = 0, frames = 1;
            var list = new List<GameObject>();
            foreach (var sc in _old)
            {
                if (!sc.IsValid() || !sc.isLoaded) continue;
                list.Clear(); sc.GetRootGameObjects(list);
                foreach (var go in list)
                {
                    if (go == null) continue;
                    _known.Add(go);
                    if (!go.activeSelf) continue;
                    // raízes grandes: filhos diretos primeiro, um a um no orçamento (a cena vai ser descarregada inteira)
                    var tr = go.transform;
                    if (tr.childCount > 1)
                        for (int c = 0; c < tr.childCount; c++)
                        {
                            var ch = tr.GetChild(c).gameObject;
                            if (!ch.activeSelf) continue;
                            ch.SetActive(false);
                            if (frame.Elapsed.TotalMilliseconds >= budgetMs)
                            {
                                worst = System.Math.Max(worst, frame.Elapsed.TotalMilliseconds);
                                total.Stop(); yield return null; total.Start(); frame.Restart(); frames++;
                            }
                        }
                    var one = Stopwatch.StartNew();
                    go.SetActive(false);
                    double ms = one.Elapsed.TotalMilliseconds; roots++;
                    if (ms > worstRoot) { worstRoot = ms; worstName = go.name; }
                    if (frame.Elapsed.TotalMilliseconds >= budgetMs)
                    {
                        worst = System.Math.Max(worst, frame.Elapsed.TotalMilliseconds);
                        total.Stop(); yield return null; total.Start(); frame.Restart(); frames++;
                    }
                }
            }
            worst = System.Math.Max(worst, frame.Elapsed.TotalMilliseconds);
            _report.Append($"desligar_antiga: raízes={roots} frames={frames} trabalho={total.Elapsed.TotalMilliseconds:0.0}ms maior_frame={worst:0.0}ms maior_raiz={worstRoot:0.0}ms ({worstName}) ");
        }

        public void Arm()
        {
            if (_armed) return; _armed = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene sc, LoadSceneMode mode)
        {
            if (sc.name != _target) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            NewScene = sc;
            int moved = 0;
            var list = new List<GameObject>();
            foreach (var old in _old)
            {
                if (!old.IsValid() || !old.isLoaded) continue;
                list.Clear(); old.GetRootGameObjects(list);
                foreach (var go in list)
                    if (go != null && !_known.Contains(go)) { SceneManager.MoveGameObjectToScene(go, sc); moved++; }
            }
            SceneManager.SetActiveScene(sc);
            _report.Append($"ativa={sc.name} movidos_do_awake={moved} ");
        }

        /// <summary>Garante a cena nova ativa mesmo se o sceneLoaded não tiver vindo (ex.: cena já carregada).</summary>
        public void EnsureActive()
        {
            if (_armed) SceneManager.sceneLoaded -= OnSceneLoaded;
            if (!NewScene.IsValid()) NewScene = SceneManager.GetSceneByName(_target);
            if (NewScene.IsValid() && NewScene.isLoaded && SceneManager.GetActiveScene() != NewScene) SceneManager.SetActiveScene(NewScene);
        }

        public IEnumerator UnloadOld()
        {
            var sw = Stopwatch.StartNew(); int frames = 0;
            foreach (var sc in _old)
            {
                if (!sc.IsValid() || !sc.isLoaded || sc == NewScene) continue;
                var op = SceneManager.UnloadSceneAsync(sc);
                while (op != null && !op.isDone) { frames++; yield return null; }
            }
            PendingAssetCleanup = true;
            _report.Append($"descarregar_antiga: frames={frames} parede={sw.Elapsed.TotalMilliseconds:0}ms");
        }

        private static AsyncOperation _cleanupOp;

        /// <summary>
        /// Limpeza de assets da troca anterior (Resources.UnloadUnusedAssets: no editor 28–75 ms de GC.MarkDependencies
        /// num frame). Nunca com o vídeo na tela (t564u): roda depois que o loading fechou e o fade terminou
        /// (<see cref="StartPendingAssetCleanup"/>) ou, se outra transição vier antes, no começo dela, antes do overlay.
        /// Devolve a operação em curso, se já houver uma.
        /// </summary>
        public static AsyncOperation StartPendingAssetCleanup()
        {
            if (_cleanupOp != null && !_cleanupOp.isDone) return _cleanupOp;
            _cleanupOp = null;
            if (!PendingAssetCleanup) return null;
            PendingAssetCleanup = false;
            return _cleanupOp = Resources.UnloadUnusedAssets();
        }

        /// <summary>Mesmo que <see cref="StartPendingAssetCleanup"/> (o início da transição seguinte espera por ela).</summary>
        public static AsyncOperation UnloadUnusedAssetsBeforeNextTransition() => StartPendingAssetCleanup();
    }
}
