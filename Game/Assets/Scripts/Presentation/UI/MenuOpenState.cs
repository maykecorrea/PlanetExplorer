using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Estado CENTRAL de "há um menu/modal em tela cheia aberto?". Fonte única para widgets de HUD que não podem
    /// aparecer por cima de menus (rádio, avisos flutuantes, etc.) — nada de gambiarra por tela.
    /// Alimentado por: <see cref="UIThemeAndPanelManager"/> (painel exclusivo ativo: ficha, habilidades, inventário,
    /// loja, gemas, Speed, configurações, bestiário…), <see cref="PlanetDiscover.Presentation.Input.UIInputBlocker"/>
    /// (modais de cena: baú, puzzle, diálogos) e o mapa grande (<see cref="KharDunHudMinimap"/>).
    /// </summary>
    public static class MenuOpenState
    {
        private static object _panelOwner;
        private static ExclusivePanelId _activePanel = ExclusivePanelId.None;
        private static bool _sceneHooked;

        /// <summary>Mapa grande em overlay (estado 1 do minimapa).</summary>
        public static bool BigMapOpen { get; set; }

        /// <summary>Teste/edição: força o estado (null = usa as fontes reais).</summary>
        public static bool? ForcedForTests { get; set; }

        public static ExclusivePanelId ActiveExclusivePanel
        {
            get
            {
                PruneStaleOwner();
                return _activePanel;
            }
        }

        /// <summary>Painel exclusivo conta como "menu aberto"? (HUD de combate não é menu.)</summary>
        public static bool CountsAsMenu(ExclusivePanelId id) =>
            id != ExclusivePanelId.None && id != ExclusivePanelId.FFXICombatHUD;

        /// <summary>Regra pura (testável): qualquer fonte de menu aberta.</summary>
        public static bool Evaluate(ExclusivePanelId panel, bool inputModalOpen, bool bigMapOpen) =>
            CountsAsMenu(panel) || inputModalOpen || bigMapOpen;

        public static bool IsAnyFullMenuOpen
        {
            get
            {
                if (ForcedForTests.HasValue) return ForcedForTests.Value;
                PruneStaleOwner();
                return Evaluate(_activePanel, PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpen, BigMapOpen);
            }
        }

        /// <summary>Chamado pelo UIThemeAndPanelManager em OpenExclusive/CloseAll.</summary>
        public static void ReportExclusivePanel(object owner, ExclusivePanelId id)
        {
            EnsureSceneHook();
            PruneStaleOwner();
            if (id == ExclusivePanelId.None && _panelOwner != null && !ReferenceEquals(_panelOwner, owner)) return;
            if (id == ExclusivePanelId.None)
            {
                _panelOwner = null;
                _activePanel = ExclusivePanelId.None;
            }
            else
            {
                _panelOwner = owner;
                _activePanel = id;
            }
        }

        /// <summary>O dono sumiu (troca de cena / destroy): não deixa o estado "preso" em aberto.</summary>
        public static void ReleaseExclusivePanel(object owner)
        {
            if (!ReferenceEquals(_panelOwner, owner)) return;
            _panelOwner = null;
            _activePanel = ExclusivePanelId.None;
        }

        /// <summary>Limpa estado preso em trocas de cena, preservando apenas owner ativo em DontDestroyOnLoad.</summary>
        public static void ClearForSceneTransition()
        {
            BigMapOpen = false;
            PruneStaleOwner();
            if (_panelOwner is Component comp && comp != null && comp.gameObject.scene.name == "DontDestroyOnLoad" && comp.gameObject.activeInHierarchy)
                return;
            _panelOwner = null;
            _activePanel = ExclusivePanelId.None;
        }

        private static void EnsureSceneHook()
        {
            if (_sceneHooked) return;
            _sceneHooked = true;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private static void HandleSceneUnloaded(Scene unloaded)
        {
            BigMapOpen = false;
            PruneStaleOwner();
            if (_panelOwner is Component comp && (comp == null || !comp.gameObject.scene.IsValid() || comp.gameObject.scene == unloaded))
            {
                _panelOwner = null;
                _activePanel = ExclusivePanelId.None;
            }
        }

        private static void PruneStaleOwner()
        {
            if (_panelOwner == null) return;
            if (_panelOwner is UnityEngine.Object uo && uo == null)
            {
                _panelOwner = null;
                _activePanel = ExclusivePanelId.None;
                return;
            }
            if (_panelOwner is Behaviour bh && (!bh.isActiveAndEnabled || !bh.gameObject.scene.IsValid() || !bh.gameObject.scene.isLoaded))
            {
                _panelOwner = null;
                _activePanel = ExclusivePanelId.None;
                return;
            }
            if (_panelOwner is Component comp && (!comp.gameObject.activeInHierarchy || !comp.gameObject.scene.IsValid() || !comp.gameObject.scene.isLoaded))
            {
                _panelOwner = null;
                _activePanel = ExclusivePanelId.None;
                return;
            }
            if (_panelOwner is UIThemeAndPanelManager mgr && mgr.ActivePanel == ExclusivePanelId.None)
            {
                _panelOwner = null;
                _activePanel = ExclusivePanelId.None;
            }
        }

        // Play Mode sem domain reload: começa limpo (evita estado preso da sessão anterior).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => ResetForTests();

        public static void ResetForTests()
        {
            if (_sceneHooked)
            {
                SceneManager.sceneUnloaded -= HandleSceneUnloaded;
                _sceneHooked = false;
            }
            _panelOwner = null;
            _activePanel = ExclusivePanelId.None;
            BigMapOpen = false;
            ForcedForTests = null;
        }
    }
}
