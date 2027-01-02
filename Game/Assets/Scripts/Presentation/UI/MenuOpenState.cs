using UnityEngine;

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

        /// <summary>Mapa grande em overlay (estado 1 do minimapa).</summary>
        public static bool BigMapOpen { get; set; }

        /// <summary>Teste/edição: força o estado (null = usa as fontes reais).</summary>
        public static bool? ForcedForTests { get; set; }

        public static ExclusivePanelId ActiveExclusivePanel => _activePanel;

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
                return Evaluate(_activePanel, PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpen, BigMapOpen);
            }
        }

        /// <summary>Chamado pelo UIThemeAndPanelManager em OpenExclusive/CloseAll.</summary>
        public static void ReportExclusivePanel(object owner, ExclusivePanelId id)
        {
            if (id == ExclusivePanelId.None && _panelOwner != null && !ReferenceEquals(_panelOwner, owner)) return;
            _panelOwner = owner;
            _activePanel = id;
        }

        /// <summary>O dono sumiu (troca de cena / destroy): não deixa o estado "preso" em aberto.</summary>
        public static void ReleaseExclusivePanel(object owner)
        {
            if (!ReferenceEquals(_panelOwner, owner)) return;
            _panelOwner = null;
            _activePanel = ExclusivePanelId.None;
        }

        // Play Mode sem domain reload: começa limpo (evita estado preso da sessão anterior).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => ResetForTests();

        public static void ResetForTests()
        {
            _panelOwner = null;
            _activePanel = ExclusivePanelId.None;
            BigMapOpen = false;
            ForcedForTests = null;
        }
    }
}
