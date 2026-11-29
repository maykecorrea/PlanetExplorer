using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Trilho direito do HUD das cenas de Khar-Dûn: minimapa (topo-direita, N alterna),
    /// feed de loot com aba « / » abaixo dele e dock de itens/consumíveis com aba » / « embaixo.
    /// Antes nenhum dos dois primeiros existia aqui: o minimapa e a coluna de consumíveis só eram montados
    /// pelo GameHUDController do GameBootstrap (cena PlanetDiscover), que morre no LoadScene.
    /// </summary>
    public sealed partial class KharDunSceneRuntimeController
    {
        private KharDunHudMinimap _railMinimap;
        private HudSideItemsDock _railItemsDock;

        public KharDunHudMinimap RailMinimap => _railMinimap;
        public HudSideItemsDock RailItemsDock => _railItemsDock;

        private void EnsureRightRailHud(Transform hudCanvas, Font font)
        {
            if (hudCanvas == null) return;
            LootFeedOverlay.ConfigureRightColumn(LootFeedLayout.Top, LootFeedLayout.DefaultBottomReserve);
            if (_railMinimap == null)
                _railMinimap = KharDunHudMinimap.Build(hudCanvas, font, new KharDunMinimapSceneSource(this));
            if (_railItemsDock == null)
                _railItemsDock = HudSideItemsDock.Build(hudCanvas, font, Session, BuildShortcutHost);
            else
                _railItemsDock.Bind(Session, BuildShortcutHost);
        }

        private void CycleRightRailMinimap()
        {
            _railMinimap?.CycleMode();
        }
    }
}
