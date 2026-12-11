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
            var e = EnsureRightRailHudCore(hudCanvas, font, false);
            while (e.MoveNext()) { }
        }

        /// <summary>Mesmo trilho; fatiado (t563u) cede um frame entre minimapa, dock e avisos.</summary>
        private System.Collections.IEnumerator EnsureRightRailHudCore(Transform hudCanvas, Font font, bool sliced)
        {
            if (hudCanvas == null) yield break;
            LootFeedOverlay.ConfigureRightColumn(LootFeedLayout.Top, LootFeedLayout.DefaultBottomReserve);
            if (_railMinimap == null)
            {
                _railMinimapSource = new KharDunMinimapSceneSource(this);
                if (sliced) { var mb = KharDunHudMinimap.BuildSliced(hudCanvas, font, _railMinimapSource, m => _railMinimap = m); while (mb.MoveNext()) { yield return mb.Current; _initSw.Restart(); } }
                else _railMinimap = KharDunHudMinimap.Build(hudCanvas, font, _railMinimapSource);
            }
            _railMinimap?.SetTeleportToShipHandler(TeleportToMotherShipFromField);
            { InitStep("hud.rail.minimap"); if (sliced) { yield return null; _initSw.Restart(); } }
            if (_railItemsDock == null)
                _railItemsDock = HudSideItemsDock.Build(hudCanvas, font, Session, BuildShortcutHost, ShowToast);
            else
                _railItemsDock.Bind(Session, BuildShortcutHost, ShowToast);
            { InitStep("hud.rail.dock"); if (sliced) { yield return null; _initSw.Restart(); } }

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
