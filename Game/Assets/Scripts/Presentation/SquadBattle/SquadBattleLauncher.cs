using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Entrada e saída do modo Batalha de Esquadrão sem perder a campanha: cria uma cena aditiva em runtime,
    /// congela e oculta a cena atual (câmeras, luzes, volumes, canvases, UI Toolkit, áudio) preservando o
    /// <see cref="EventSystem"/> único (evitando que o <see cref="InputSystemUIInputModule"/> e o UI Toolkit percam
    /// cliques ao descarregar a cena aditiva) e restaura tudo ao sair, aplicando a recompensa na economia real.
    /// </summary>
    public static class SquadBattleLauncher
    {
        public const string RuntimeSceneName = "SquadBattle_Runtime";
        public const string InputOwner = "squad-battle";

        private struct RenderSettingsSnapshot
        {
            public bool Valid;
            public AmbientMode AmbientMode;
            public Color AmbientLight;
            public Color AmbientSkyColor;
            public Color AmbientEquatorColor;
            public Color AmbientGroundColor;
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogStartDistance;
            public float FogEndDistance;
            public float FogDensity;
            public Material Skybox;
        }

        private static bool _active;
        private static Scene _scene;
        private static Scene _previousActive;
        private static float _prevTimeScale = 1f;
        private static CursorLockMode _prevCursorLock = CursorLockMode.None;
        private static bool _prevCursorVisible = true;
        private static RenderSettingsSnapshot _renderSnapshot;
        private static readonly List<Behaviour> _disabled = new List<Behaviour>();
        private static readonly List<Renderer> _disabledRenderers = new List<Renderer>();
        private static readonly List<(VisualElement ve, StyleEnum<DisplayStyle> prev)> _hiddenUi = new List<(VisualElement, StyleEnum<DisplayStyle>)>();
        private static readonly HashSet<VisualElement> _hiddenUiSet = new HashSet<VisualElement>();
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
            _prevCursorLock = Cursor.lockState;
            _prevCursorVisible = Cursor.visible;
            CaptureRenderSettings();

            // Garante o EventSystem único na cena base ANTES de criar a cena aditiva.
            // Nunca desativamos nem duplicamos o EventSystem: desativá-lo e criar outro na cena aditiva
            // fazia o InputSystemUIInputModule desabilitar as ações padrão compartilhadas e quebrar o
            // PanelEventHandler do UI Toolkit quando UnloadSceneAsync rodava na saída!
            UguiEventSystemBootstrap.Ensure();
            SuspendLoadedScenes();

            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f; // congela a campanha; o modo esquadrão roda em tempo não escalado
            UIInputBlocker.OpenModal(InputOwner);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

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

            var sceneToUnload = _scene;
            _scene = default;

            // Desativa imediatamente toda a árvore da cena RTS (HUD sortingOrder 400, câmera, volume, controlador)
            // ANTES de reexibir o menu/cena anterior, evitando bloqueio de clique/raycast durante o UnloadSceneAsync.
            if (sceneToUnload.IsValid() && sceneToUnload.isLoaded)
            {
                foreach (var rootGo in sceneToUnload.GetRootGameObjects())
                {
                    if (rootGo != null) rootGo.SetActive(false);
                }
            }

            if (_previousActive.IsValid() && _previousActive.isLoaded)
                SceneManager.SetActiveScene(_previousActive);

            RestoreRenderSettings();
            ResumeLoadedScenes();
            Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
            Cursor.lockState = _prevCursorLock;
            Cursor.visible = _prevCursorVisible;
            UIInputBlocker.CloseModal(InputOwner);
            RestoreEventSystemAndInput();

            if (sceneToUnload.IsValid() && sceneToUnload.isLoaded)
            {
                var unloadOp = SceneManager.UnloadSceneAsync(sceneToUnload);
                if (unloadOp != null)
                    unloadOp.completed += _ => RestoreEventSystemAndInput();
            }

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
            _disabled.Clear(); _disabledRenderers.Clear(); _hiddenUi.Clear(); _hiddenUiSet.Clear(); _paused.Clear();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var c in root.GetComponentsInChildren<Camera>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<AudioListener>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<Light>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<Volume>(false)) Disable(c);
                    foreach (var c in root.GetComponentsInChildren<Canvas>(false)) if (c.isRootCanvas) Disable(c);
                    // EventSystem permanece ativo (reutilizado pela cena RTS para manter o UI Toolkit e InputSystem intactos).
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
            if (d == null || !d.enabled) return;
            var ve = d.rootVisualElement;
            if (ve == null || !_hiddenUiSet.Add(ve)) return;
            var prev = ve.style.display;
            if (prev.keyword == StyleKeyword.Undefined && prev.value == DisplayStyle.None) return;
            _hiddenUi.Add((ve, prev));
            ve.style.display = DisplayStyle.None;
        }

        private static void ResumeLoadedScenes()
        {
            foreach (var b in _disabled) if (b != null) b.enabled = true;
            foreach (var r in _disabledRenderers) if (r != null) r.enabled = true;
            foreach (var (ve, prev) in _hiddenUi) if (ve != null) ve.style.display = prev;
            foreach (var a in _paused) if (a != null) a.UnPause();
            _disabled.Clear(); _disabledRenderers.Clear(); _hiddenUi.Clear(); _hiddenUiSet.Clear(); _paused.Clear();
        }

        private static void RestoreEventSystemAndInput()
        {
            if (_active) return;

            var esGo = UguiEventSystemBootstrap.Ensure();
            var es = esGo != null ? esGo.GetComponent<EventSystem>() : EventSystem.current;
            if (es != null)
            {
                if (!es.gameObject.activeSelf) es.gameObject.SetActive(true);
                if (!es.enabled) es.enabled = true;
                es.SetSelectedGameObject(null);

                var uiMod = es.GetComponent<InputSystemUIInputModule>();
                if (uiMod != null)
                {
                    if (!uiMod.enabled) uiMod.enabled = true;
                    if (uiMod.actionsAsset != null && !uiMod.actionsAsset.enabled)
                        uiMod.actionsAsset.Enable();
                    if (uiMod.point != null && uiMod.point.action != null && !uiMod.point.action.enabled)
                        uiMod.point.action.Enable();
                    if (uiMod.leftClick != null && uiMod.leftClick.action != null && !uiMod.leftClick.action.enabled)
                        uiMod.leftClick.action.Enable();
                    if (uiMod.rightClick != null && uiMod.rightClick.action != null && !uiMod.rightClick.action.enabled)
                        uiMod.rightClick.action.Enable();
                    if (uiMod.scrollWheel != null && uiMod.scrollWheel.action != null && !uiMod.scrollWheel.action.enabled)
                        uiMod.scrollWheel.action.Enable();
                    if (uiMod.submit != null && uiMod.submit.action != null && !uiMod.submit.action.enabled)
                        uiMod.submit.action.Enable();
                    if (uiMod.cancel != null && uiMod.cancel.action != null && !uiMod.cancel.action.enabled)
                        uiMod.cancel.action.Enable();
                }
            }
        }

        private static void CaptureRenderSettings()
        {
            _renderSnapshot = new RenderSettingsSnapshot
            {
                Valid = true,
                AmbientMode = RenderSettings.ambientMode,
                AmbientLight = RenderSettings.ambientLight,
                AmbientSkyColor = RenderSettings.ambientSkyColor,
                AmbientEquatorColor = RenderSettings.ambientEquatorColor,
                AmbientGroundColor = RenderSettings.ambientGroundColor,
                Fog = RenderSettings.fog,
                FogMode = RenderSettings.fogMode,
                FogColor = RenderSettings.fogColor,
                FogStartDistance = RenderSettings.fogStartDistance,
                FogEndDistance = RenderSettings.fogEndDistance,
                FogDensity = RenderSettings.fogDensity,
                Skybox = RenderSettings.skybox
            };
        }

        private static void RestoreRenderSettings()
        {
            if (!_renderSnapshot.Valid) return;
            RenderSettings.ambientMode = _renderSnapshot.AmbientMode;
            RenderSettings.ambientLight = _renderSnapshot.AmbientLight;
            RenderSettings.ambientSkyColor = _renderSnapshot.AmbientSkyColor;
            RenderSettings.ambientEquatorColor = _renderSnapshot.AmbientEquatorColor;
            RenderSettings.ambientGroundColor = _renderSnapshot.AmbientGroundColor;
            RenderSettings.fog = _renderSnapshot.Fog;
            RenderSettings.fogMode = _renderSnapshot.FogMode;
            RenderSettings.fogColor = _renderSnapshot.FogColor;
            RenderSettings.fogStartDistance = _renderSnapshot.FogStartDistance;
            RenderSettings.fogEndDistance = _renderSnapshot.FogEndDistance;
            RenderSettings.fogDensity = _renderSnapshot.FogDensity;
            RenderSettings.skybox = _renderSnapshot.Skybox;
            _renderSnapshot.Valid = false;
        }
    }
}
