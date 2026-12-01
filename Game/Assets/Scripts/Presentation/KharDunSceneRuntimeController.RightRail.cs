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
        private KharDunMinimapSceneSource _railMinimapSource;
        private HudSideItemsDock _railItemsDock;
        private VitalCrystalHintOverlay _lowHpHints;

        public KharDunHudMinimap RailMinimap => _railMinimap;
        public HudSideItemsDock RailItemsDock => _railItemsDock;

        private void EnsureRightRailHud(Transform hudCanvas, Font font)
        {
            if (hudCanvas == null) return;
            LootFeedOverlay.ConfigureRightColumn(LootFeedLayout.Top, LootFeedLayout.DefaultBottomReserve);
            if (_railMinimap == null)
            {
                _railMinimapSource = new KharDunMinimapSceneSource(this);
                _railMinimap = KharDunHudMinimap.Build(hudCanvas, font, _railMinimapSource);
            }
            if (_railItemsDock == null)
                _railItemsDock = HudSideItemsDock.Build(hudCanvas, font, Session, BuildShortcutHost, ShowToast);
            else
                _railItemsDock.Bind(Session, BuildShortcutHost, ShowToast);

            // Conecta os 2 avisos de vida baixa (tecla da Poção + revelação única da Base no mapa)
            var compactHud = GetComponent<CompactSceneVitalsAndClassBarHud>();
            var hints = compactHud != null ? compactHud.CrystalHints : null;
            if (hints != null && hints != _lowHpHints)
            {
                if (_lowHpHints != null) _lowHpHints.OnBaseHealRevealRequested -= RevealBaseOnMinimapFromLowHp;
                _lowHpHints = hints;
                _lowHpHints.OnBaseHealRevealRequested += RevealBaseOnMinimapFromLowHp;
            }
            if (GameSettingsManager.BaseHealHintTriggeredOnce)
                RevealBaseOnMinimapFromLowHp();
        }

        private void RevealBaseOnMinimapFromLowHp()
        {
            if (_railMinimap == null || _railMinimapSource == null) return;
            if (_railMinimapSource.TryGetBaseWorldPosition(out float bx, out float bz))
                _railMinimap.RevealAndMarkBase(bx, bz);
        }

        private void NotifyLowHpHintsRestedAtBase()
        {
            _lowHpHints?.NotifyRestedAtBase();
        }

        private void CycleRightRailMinimap()
        {
            _railMinimap?.CycleMode();
        }
    }
}
