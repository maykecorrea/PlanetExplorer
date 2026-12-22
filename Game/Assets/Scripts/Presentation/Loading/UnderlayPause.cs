using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>
    /// Com o overlay de loading opaco na tela, nada do mundo por baixo precisa ser desenhado (t564u): desliga as câmeras
    /// e os Canvas raiz das cenas carregadas (a que sai e a que entra), deixando só a câmera e o Canvas do loading
    /// (DontDestroyOnLoad). <see cref="Capture"/> pode ser chamado todo frame: pega também o que a cena nova cria
    /// durante a montagem. Só o que ESTE objeto desligou é religado, aos poucos, antes do fade.
    /// Cena que sai (<see cref="IsOld"/>): câmeras desligadas e Canvas raiz DESATIVADOS (GameObject — senão os Text
    /// dela ainda refazem a malha a cada rebuild da textura da fonte). Cena que entra: só Canvas.enabled=false (a
    /// montagem segue igual) e as câmeras ficam (Camera.main precisa achar a câmera do mapa no init).
    /// </summary>
    public sealed class UnderlayPause
    {
        private readonly List<Camera> _cams = new List<Camera>();
        private readonly List<Canvas> _canvases = new List<Canvas>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly List<GameObject> _oldCanvasGos = new List<GameObject>();

        /// <summary>Cena que está saindo (definida antes da ativação da nova).</summary>
        public System.Func<UnityEngine.SceneManagement.Scene, bool> IsOld = _ => true;
        private static readonly List<Camera> CamBuf = new List<Camera>();

        public int PausedCameras => _cams.Count;
        public int PausedCanvases => _canvases.Count;

        /// <summary>Raiz que nunca é pausada (o Canvas/câmera do próprio loading).</summary>
        public Transform Keep;

        private bool IsUnderlay(GameObject go) =>
            go != null && go.scene.IsValid() && go.scene.name != "DontDestroyOnLoad"
            && (Keep == null || !go.transform.IsChildOf(Keep));

        /// <param name="maxOldCanvasDeactivations">quantos Canvas da cena que sai desativar neste frame (OnDisable custa).</param>
        public void Capture(int maxOldCanvasDeactivations = 1)
        {
            CamBuf.Clear();
            CamBuf.AddRange(Camera.allCameras); // só as habilitadas
            foreach (var cam in CamBuf)
            {
                if (cam == null || !cam.enabled || !IsUnderlay(cam.gameObject) || !IsOld(cam.gameObject.scene)) continue;
                cam.enabled = false; _cams.Add(cam);
            }
            int deact = 0;
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (cv == null || !cv.isRootCanvas || !IsUnderlay(cv.gameObject)) continue;
                if (IsOld(cv.gameObject.scene))
                {
                    if (deact >= maxOldCanvasDeactivations || !cv.gameObject.activeSelf) continue;
                    cv.gameObject.SetActive(false); _oldCanvasGos.Add(cv.gameObject); deact++;
                    continue;
                }
                if (!cv.enabled || !_seen.Add(Unity67IdCompat.LegacyInstanceId(cv))) continue; // religado por outro sistema: não briga com ele
                cv.enabled = false; _canvases.Add(cv);
            }
        }

        /// <summary>A cena antiga foi descarregada (ou vai ser): os Canvas dela não são reativados.</summary>
        public void ForgetOldScene() => _oldCanvasGos.Clear();

        /// <summary>Transição abortada (a cena antiga fica): reativa os Canvas dela.</summary>
        public void RestoreOldCanvases()
        {
            foreach (var g in _oldCanvasGos) if (g != null) g.SetActive(true);
            _oldCanvasGos.Clear();
        }

        /// <summary>Religa tudo num frame (fim/aborto da transição).</summary>
        public void RestoreAll()
        {
            RestoreOldCanvases();
            foreach (var c in _cams) if (c != null) c.enabled = true;
            foreach (var c in _canvases) if (c != null) c.enabled = true;
            _cams.Clear(); _canvases.Clear(); _seen.Clear();
        }

        /// <summary>
        /// Religa um item por frame (câmeras primeiro, depois Canvas), ainda sob o overlay opaco, para o 1º desenho
        /// de cada um não cair junto num frame só do fade.
        /// </summary>
        public IEnumerator RestoreGradually()
        {
            for (int i = 0; i < _cams.Count; i++) { if (_cams[i] != null) { _cams[i].enabled = true; yield return null; } }
            for (int i = 0; i < _canvases.Count; i++) { if (_canvases[i] != null) { _canvases[i].enabled = true; yield return null; } }
            _cams.Clear(); _canvases.Clear(); _seen.Clear();
            _oldCanvasGos.Clear(); // a cena antiga já saiu (ou sai depois do fade): não reativa
        }
    }
}
