using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Entrada e saída do modo Batalha de Esquadrão sem perder a campanha: cria uma cena aditiva em runtime,
    /// congela e oculta a cena atual (câmeras, luzes, volumes, canvases, UI Toolkit, áudio) e restaura tudo ao sair,
    /// aplicando a recompensa da vitória na economia real (ResourceMineSystem) e salvando.
    /// </summary>
    public static class SquadBattleLauncher
    {
        public const string RuntimeSceneName = "SquadBattle_Runtime";
        public const string InputOwner = "squad-battle";

        private static bool _active;
        private static Scene _scene;
        private static Scene _previousActive;
        private static float _prevTimeScale = 1f;
        private static readonly List<Behaviour> _disabled = new List<Behaviour>();
        private static readonly List<Renderer> _disabledRenderers = new List<Renderer>();
        private static readonly List<(VisualElement ve, DisplayStyle prev)> _hiddenUi = new List<(VisualElement, DisplayStyle)>();
        private static readonly List<AudioSource> _paused = new List<AudioSource>();
        private static GameBootstrapController _boot;

        public static bool IsActive => _active;

        public static void Launch(SquadAiDifficulty difficulty = SquadAiDifficulty.Normal)
        {
            if (_active) return;
            _active = true;
            _boot = Object.FindFirstObjectByType<GameBootstrapController>();
            string heroName = null;
            try { heroName = _boot != null && _boot.Session != null && _boot.Session.Journey != null ? _boot.Session.Journey.HeroName : null; } catch { heroName = null; }

            _previousActive = SceneManager.GetActiveScene();
            SuspendLoadedScenes();
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f; // congela a campanha; o modo esquadrão roda em tempo não escalado
            UIInputBlocker.OpenModal(InputOwner);

            _scene = SceneManager.CreateScene(RuntimeSceneName + "_" + Time.frameCount);
            SceneManager.SetActiveScene(_scene);
            var root = new GameObject("SquadBattleRoot");
            SceneManager.MoveGameObjectToScene(root, _scene);
            var ctrl = root.AddComponent<SquadBattleController>();
            ctrl.Init(null, heroName, difficulty);
        }

        /// <summary>Volta para a campanha. Recompensa só é aplicada em vitória/derrota (não ao desistir).</summary>
        public static void Exit(bool applyRewards, int metals, int minerals, int organic)
        {
            if (!_active) return;
            _active = false;
            if (_previousActive.IsValid() && _previousActive.isLoaded) SceneManager.SetActiveScene(_previousActive);
            if (_scene.IsValid() && _scene.isLoaded) SceneManager.UnloadSceneAsync(_scene);
            ResumeLoadedScenes();
            Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
            UIInputBlocker.CloseModal(InputOwner);
            if (applyRewards && _boot != null && _boot.Session != null && _boot.Session.ResourceMine != null)
            {
                var mine = _boot.Session.ResourceMine;
                mine.Metals += Mathf.Max(0, metals);
                mine.Minerals += Mathf.Max(0, minerals);
                mine.OrganicMatter += Mathf.Max(0, organic);
                try { _boot.SaveGame(); } catch (System.Exception ex) { Debug.LogWarning("[SquadBattle] Falha ao salvar recompensa: " + ex.Message); }
            }
            _boot = null;
        }

        private static void SuspendLoadedScenes()
        {
            _disabled.Clear(); _disabledRenderers.Clear(); _hiddenUi.Clear(); _paused.Clear();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var c in root.GetComponentsInChildren<Camera>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<AudioListener>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<Light>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<UnityEngine.Rendering.Volume>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<Canvas>(false)) if (c.isRootCanvas) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<EventSystem>(false)) Disable(c);
                    foreach (var d in root.GetComponentsInChildren<UIDocument>(false)) HideDocument(d);
                    foreach (var a in root.GetComponentsInChildren<AudioSource>(false)) if (a.isPlaying) { a.Pause(); _paused.Add(a); }
                }
            }
            // Overlays persistentes de UI Toolkit (chat, carregamento…) também saem da frente.
            foreach (var d in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (d != null && d.gameObject.scene.name == "DontDestroyOnLoad") HideDocument(d);
        }

        private static void Disable(Behaviour b)
        {
            if (b == null || !b.enabled) return;
            b.enabled = false;
            _disabled.Add(b);
        }

        private static void HideDocument(UIDocument d)
        {
            var ve = d != null ? d.rootVisualElement : null;
            if (ve == null) return;
            _hiddenUi.Add((ve, ve.style.display.value));
            ve.style.display = DisplayStyle.None;
        }

        private static void ResumeLoadedScenes()
        {
            foreach (var b in _disabled) if (b != null) b.enabled = true;
            foreach (var r in _disabledRenderers) if (r != null) r.enabled = true;
            foreach (var (ve, prev) in _hiddenUi) if (ve != null) ve.style.display = prev;
            foreach (var a in _paused) if (a != null) a.UnPause();
            _disabled.Clear(); _disabledRenderers.Clear(); _hiddenUi.Clear(); _paused.Clear();
        }
    }
}
