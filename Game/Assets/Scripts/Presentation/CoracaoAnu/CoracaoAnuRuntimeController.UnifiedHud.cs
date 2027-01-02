using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.CoracaoAnu
{
    internal sealed class CoracaoAnuMinimapSceneSource :
        IKharDunMinimapSource,
        IKharDunHabitatMapSource,
        IKharDunFastTravelSource,
        IKharDunMapWalkTargetSource
    {
        private const int GridSize = 160;
        private const float OriginMeters = -CoracaoAnuWorldData.HalfExtentMeters; // -1000m .. +1000m (2000m x 2000m)
        private const float TileMeters = (CoracaoAnuWorldData.HalfExtentMeters * 2.0f) / GridSize; // 12.5m/cell
        private const float StepMeters = 0.5f;

        private readonly CoracaoAnuRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public CoracaoAnuMinimapSceneSource(CoracaoAnuRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, TileMeters, StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    CoracaoAnuWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = CoracaoAnuWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null
            ? $"CORACAO DE ANU · {CoracaoAnuWorldData.GetZoneDisplayName(_ctrl.CurrentZone).ToUpperInvariant()}"
            : "CORACAO DE ANU · CAP. X";
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectCoracaoAnuMinimapMarkers(into);
        }

        public void CollectHabitatLabels(List<HabitatMapLabel> into)
        {
            if (_ctrl?.BuiltWorld?.HabitatDirector != null)
                _ctrl.BuiltWorld.HabitatDirector.CollectHabitatLabels(into);
        }

        public void CollectFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectFastTravelCheckpoints(into);
        }

        public bool TryFastTravelTo(string checkpointId)
        {
            return _ctrl != null && _ctrl.TryFastTravelToCheckpoint(checkpointId);
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            return _ctrl != null && _ctrl.TryNavigateToWorldPoint(worldX, worldZ);
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_ctrl != null)
                return _ctrl.TryGetActiveWalkDestination(out worldX, out worldZ);
            worldX = 0f;
            worldZ = 0f;
            return false;
        }
    }

    public sealed partial class CoracaoAnuRuntimeController
    {
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private CombatTargetHeaderHud _targetHeader;
        private KharDunHudMinimap _minimap;
        private CoracaoAnuMinimapSceneSource _minimapSource;
        private HudQuestTrackerCard _questTracker;
        private HudSideItemsDock _itemsDock;
        private AutoAttackToggleButton _autoAttackBtn;
        private HudPartyFrame _partyFrame;
        private GameplayUiRuntime _gameplayUi;
        private bool _unifiedHudInitialized;
        private string _lastHeroLeaderId = "";

        private void EnsureUnifiedCoracaoAnuHudAndSystems()
        {
            if (_unifiedHudInitialized || _hudCanvas == null) return;
            _unifiedHudInitialized = true;

            Font font = _hudFont ?? PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _unifiedCompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                              ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            _unifiedCompactHud.Initialize(_hudCanvas.transform, _session, font, showSkillSlots: true);

            _targetHeader = gameObject.GetComponent<CombatTargetHeaderHud>()
                         ?? gameObject.AddComponent<CombatTargetHeaderHud>();
            _targetHeader.Initialize(_hudCanvas.transform, font);
            _targetHeader.Hide();

            _minimapSource = new CoracaoAnuMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, font, _minimapSource);
            _minimap?.SetMapWalkTargetSource(_minimapSource);
            _minimap?.SetHabitatMapSource(_world?.HabitatDirector != null ? (IKharDunHabitatMapSource)_world.HabitatDirector : _minimapSource);
            _minimap?.SetFastTravelSource(_minimapSource);
            _minimap?.SetTeleportToShipHandler(ReturnToMotherShipFromCoracaoAnu, () => true);

            _questTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                _hudCanvas.transform,
                _session,
                font,
                onOpenJournal: () => EnsureGameplayUi()?.ToggleJournal(_session, CurrentCoracaoAnuObjective()),
                onClaimFeedback: msg => ShowToast(msg, 3.6f),
                sceneObjectiveFallbackProvider: CurrentCoracaoAnuObjective);

            _itemsDock = HudSideItemsDock.Build(
                _hudCanvas.transform,
                font,
                _session,
                BuildCoracaoAnuShortcutHost,
                msg => ShowToast(msg, 3.0f));

            _autoAttackBtn = AutoAttackToggleButton.EnsureAbovePotionDock(_hudCanvas.transform, font);
            _partyFrame = HudPartyFrame.Build(_hudCanvas.transform);
            _worldPrompt.Ensure(_hudCanvas.transform, font, ExecuteCurrentInteract);
            LowHpBloodOverlay.Ensure().BindSession(_session);
            LootFeedOverlay.Ensure();

            _saveSlotsModal = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _gameplayUi = EnsureGameplayUi();
            var shortcutsMenu = _hudCanvas.GetComponentInChildren<HudShortcutsMenu>(true) ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(BuildCoracaoAnuShortcutHost);

            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);
                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    bgm.PlayBgm(GameBgmTrack.CoracaoAnu);
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }

                if (_heroActor != null)
                {
                    var dropCtrl = WorldGroundDroppedItemsController.EnsureForScene(gameObject.scene, _session);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) => CoracaoAnuWorldData.SampleWalkableFloorY(pos.x, pos.z, out _));
                }
            }

            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChangedInCoracaoAnu;
                _session.OnStateChanged += HandleSessionStateChangedInCoracaoAnu;
                _lastHeroLeaderId = _heroUnit != null ? (_heroUnit.UnitId ?? _heroUnit.Name ?? "") : "";
            }
        }

        private void CleanupUnifiedCoracaoAnuHudSubscriptions()
        {
            if (_session != null)
                _session.OnStateChanged -= HandleSessionStateChangedInCoracaoAnu;
        }

        private GameplayUiRuntime EnsureGameplayUi()
        {
            if (_gameplayUi == null) _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);
            return _gameplayUi;
        }

        private bool IsGameplayUiBlockingWorld() => _gameplayUi != null && _gameplayUi.IsBlockingWorld();

        private string CurrentCoracaoAnuObjective()
        {
            if (_progress == null) return "Conclua o Coracao Estilhacado de ANU (Cap. X).";
            return IsEnglish ? _progress.GetChronologicalObjectiveSummaryEn() : _progress.GetChronologicalObjectiveSummaryPt();
        }

        private void QuickSaveSessionOnly()
        {
            if (_session == null) return;
            PersistProgress();
            if (_heroActor != null)
            {
                _session.UpdateLiveHeroPose(
                    _heroActor.position.x,
                    _heroActor.position.z,
                    _heroActor.eulerAngles.y,
                    CoracaoAnuIds.SceneName);
            }
            string label = $"Coracao de ANU · {CoracaoAnuWorldData.GetZoneDisplayName(CurrentZone, IsEnglish)}";
            _session.CurrentSaveLocationLabel = label;
            int slot = _session.ActiveSaveSlot >= 1
                ? _session.ActiveSaveSlot
                : (_session.LastCheckpointSaveSlot >= 1 ? _session.LastCheckpointSaveSlot : 1);
            if (slot >= 1 && slot <= LocalJsonSaveRepository.TotalManualSaveSlots)
            {
                var res = _session.SaveToManualSlot(slot, label);
                ShowToast(res.Ok
                    ? PlanetDiscover.Core.LocalizationCatalog.T($"✦ Progresso salvo no Slot {slot} ({label}).", $"✦ Progress saved to Slot {slot} ({label}).")
                    : PlanetDiscover.Core.LocalizationCatalog.T($"Falha ao salvar: {res.Message}", $"Save failed: {res.Message}"), 3.2f);
            }
        }

        private GameplayShortcutHost BuildCoracaoAnuShortcutHost()
        {
            var ui = EnsureGameplayUi();
            if (ui == null) return null;
            return ui.BuildHost(
                _session,
                CurrentCoracaoAnuObjective(),
                toggleMap: () => _minimap?.ToggleExpanded(),
                quickSave: QuickSaveSessionOnly,
                cycleMinimap: () => _minimap?.CycleMode(),
                tryCloseLegacy: () =>
                {
                    if (_minimap != null && _minimap.CloseExpandedIfOpen()) return true;
                    if (_narrativeModalOpen) { CloseNarrativeModal(); return true; }
                    if (_saveSlotsModal != null && _saveSlotsModal.IsOpen) { _saveSlotsModal.Close(); return true; }
                    return false;
                });
        }

        private void PollGlobalShortcutsInCoracaoAnu()
        {
            var host = BuildCoracaoAnuShortcutHost();
            if (host != null) GameplayShortcutRouter.Poll(host);
        }

        private void HandleSessionStateChangedInCoracaoAnu()
        {
            if (_session == null || _heroActor == null) return;
            var leader = _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            if (leader == null) return;
            _heroUnit = leader;
            string lid = leader.UnitId ?? leader.Name ?? "";
            if (!string.Equals(lid, _lastHeroLeaderId, StringComparison.OrdinalIgnoreCase))
            {
                _lastHeroLeaderId = lid;
                Vector3 prevPos = _heroActor.position;
                float prevYaw = _heroActor.eulerAngles.y;
                var replaced = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                    _heroActor.gameObject, prevPos, prevYaw, _session, null, true, true);
                if (replaced != null && replaced.Transform != null)
                {
                    _heroRig = replaced;
                    _heroActor = replaced.Transform;
                    _heroActor.name = "Hero_CoracaoAnu";
                    _heroActor.position = new Vector3(prevPos.x, _floorY + _heroRig.FootOffsetY, prevPos.z);
                    _heroActor.rotation = Quaternion.Euler(0f, prevYaw, 0f);
                }
            }
            HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        internal void CollectFastTravelCheckpoints(List<FastTravelMapPoint> into)
        {
            if (into == null || _world == null) return;
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != CoracaoAnuInteractKind.Checkpoint) continue;
                Vector3 p = st.transform.position;
                bool unlocked = _progress != null && _progress.ActivatedCheckpoints.Contains(st.InteractRefId);
                into.Add(new FastTravelMapPoint
                {
                    CheckpointId = st.InteractRefId,
                    Label = IsEnglish ? st.DisplayNameEn : st.DisplayNamePt,
                    WorldX = p.x,
                    WorldZ = p.z,
                    Unlocked = unlocked
                });
            }
        }

        internal bool TryFastTravelToCheckpoint(string checkpointId)
        {
            if (_heroActor == null || _world == null || string.IsNullOrEmpty(checkpointId)) return false;
            if (HasAliveDilemmaWaveEnemies())
            {
                ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                    "Viagem rapida bloqueada durante a horda do dilema!",
                    "Fast-Travel locked during dilemma horde!"), 3.2f);
                return false;
            }
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != CoracaoAnuInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, checkpointId, StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 tp = st.transform.position;
                float fy = CoracaoAnuWorldData.SampleWalkableFloorY(tp.x, tp.z, out _);
                _floorY = fy;
                _heroActor.position = new Vector3(tp.x, fy + (_heroRig != null ? _heroRig.FootOffsetY : 0f), tp.z);
                _hasMoveTarget = false;
                ClearMapWalkPath();
                _world.HabitatDirector?.ForceEvaluateNow(snapFog: false);
                ShowToast(IsEnglish ? $"Fast travel: {st.DisplayNameEn}" : $"Viagem rapida: {st.DisplayNamePt}", 2.8f);
                return true;
            }
            return false;
        }

        internal void CollectCoracaoAnuMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null || _world == null) return;
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                Vector3 p = st.transform.position;
                switch (st.InteractKind)
                {
                    case CoracaoAnuInteractKind.Checkpoint:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "CP", AlwaysVisible = true });
                        break;
                    case CoracaoAnuInteractKind.MothershipExtractionPad:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = "NAVE", AlwaysVisible = true });
                        break;
                    case CoracaoAnuInteractKind.TreasureChest:
                    case CoracaoAnuInteractKind.SuperChest:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Chest, WorldX = p.x, WorldZ = p.z });
                        break;
                    case CoracaoAnuInteractKind.FreeWillDilemma:
                    case CoracaoAnuInteractKind.AssembleTenHeroes:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Ally, WorldX = p.x, WorldZ = p.z, AlwaysVisible = true });
                        break;
                    case CoracaoAnuInteractKind.ButterflyMonumentAltar:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Mission, WorldX = p.x, WorldZ = p.z, Label = "BORBOLETA", AlwaysVisible = true });
                        break;
                }
            }
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!e.Alive || e.Root == null) continue;
                bool isBoss = e.Spec.IsMiniBoss || e.Spec.IsFinalBoss;
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = isBoss ? KharDunHudMinimap.MarkerKind.Boss : KharDunHudMinimap.MarkerKind.Enemy,
                    WorldX = e.Root.position.x,
                    WorldZ = e.Root.position.z,
                    Label = e.Spec.IsFinalBoss ? "MALAKOR" : "",
                    AlwaysVisible = isBoss
                });
            }
        }
    }
}
