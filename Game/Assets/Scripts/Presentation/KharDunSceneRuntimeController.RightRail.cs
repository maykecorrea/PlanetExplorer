using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Trilho direito do HUD das cenas de Khar-Dûn: minimapa ampliado (topo-direita, N alterna),
    /// rastreador cósmico AAA de Missões / Crônicas de ANU logo abaixo do minimapa e
    /// dock de itens/consumíveis com aba » / « no canto inferior-direito.
    /// </summary>
    public sealed partial class KharDunSceneRuntimeController
    {
        private KharDunHudMinimap _railMinimap;
        private KharDunMinimapSceneSource _railMinimapSource;
        private MapWalkTargetAdapter _railMapWalkAdapter;
        private HudQuestTrackerCard _railQuestTracker;
        private HudSideItemsDock _railItemsDock;
        private VitalCrystalHintOverlay _lowHpHints;

        public KharDunHudMinimap RailMinimap => _railMinimap;
        public HudQuestTrackerCard RailQuestTracker => _railQuestTracker;
        public HudSideItemsDock RailItemsDock => _railItemsDock;

        private void EnsureRightRailHud(Transform hudCanvas, Font font)
        {
            var e = EnsureRightRailHudCore(hudCanvas, font, false);
            while (e.MoveNext()) { }
        }

        /// <summary>Mesmo trilho; fatiado (t563u) cede um frame entre minimapa, missões, dock e avisos.</summary>
        private System.Collections.IEnumerator EnsureRightRailHudCore(Transform hudCanvas, Font font, bool sliced)
        {
            if (hudCanvas == null) yield break;
            if (_railMinimap == null)
            {
                _railMinimapSource = new KharDunMinimapSceneSource(this);
                if (sliced) { var mb = KharDunHudMinimap.BuildSliced(hudCanvas, font, _railMinimapSource, m => _railMinimap = m); while (mb.MoveNext()) { yield return mb.Current; _initSw.Restart(); } }
                else _railMinimap = KharDunHudMinimap.Build(hudCanvas, font, _railMinimapSource);
            }
            _railMinimap?.SetTeleportToShipHandler(TeleportToMotherShipFromField, CanBeamToMotherShipFromField);
            _railMinimap?.SetMapWalkTargetSource(_railMapWalkAdapter ??= new MapWalkTargetAdapter(this));
            { InitStep("hud.rail.minimap"); if (sliced) { yield return null; _initSw.Restart(); } }

            _railQuestTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                hudCanvas,
                Session,
                font,
                onOpenJournal: () => BuildShortcutHost()?.ToggleJournal?.Invoke(),
                onClaimFeedback: ShowToast);
            { InitStep("hud.rail.quests"); if (sliced) { yield return null; _initSw.Restart(); } }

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

        private sealed class MapWalkTargetAdapter : IKharDunMapWalkTargetSource
        {
            private readonly KharDunSceneRuntimeController _owner;

            public MapWalkTargetAdapter(KharDunSceneRuntimeController owner)
            {
                _owner = owner;
            }

            public bool TryNavigateToWorldPoint(float worldX, float worldZ)
                => _owner != null && _owner.TryNavigateToMapWorldPoint(worldX, worldZ);

            public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
            {
                if (_owner != null)
                    return _owner.TryGetActiveMapWalkDestination(out worldX, out worldZ);
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
        }
    }
}
