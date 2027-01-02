using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.FendaDestrocos
{
    internal sealed class FendaDestrocosMinimapSceneSource :
        IKharDunMinimapSource,
        IKharDunExtraBeamTargetsSource,
        IKharDunHabitatMapSource,
        IKharDunFastTravelSource,
        IKharDunMapWalkTargetSource
    {
        private const int GridSize = 160;
        private const float OriginMeters = -FendaDestrocosWorldData.HalfExtentMeters; // -1000m .. +1000m (2000m x 2000m)
        private const float TileMeters = (FendaDestrocosWorldData.HalfExtentMeters * 2.0f) / GridSize; // 12.5m/cell
        private const float StepMeters = 0.5f;

        private readonly FendaDestrocosRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public FendaDestrocosMinimapSceneSource(FendaDestrocosRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, TileMeters, StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    FendaDestrocosWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = FendaDestrocosWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null
            ? (_ctrl.HabitatDirector?.CurrentHabitat != null
                ? $"FENDA DOS DESTROCOS · {_ctrl.HabitatDirector.CurrentHabitat.GetName(GameSettingsManager.CurrentLanguage == GameLanguage.EN).ToUpperInvariant()}"
                : $"FENDA DOS DESTROCOS · {FendaDestrocosWorldData.GetZoneDisplayName(_ctrl.CurrentZone).ToUpperInvariant()}")
            : "FENDA DOS DESTROCOS · CAP. VII";
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => _ctrl != null ? _ctrl.KieranTransform : null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectFendaDestrocosMinimapMarkers(into);
        }

        public void CollectExtraBeamTargets(List<Transform> into)
        {
            if (_ctrl != null && _ctrl.KieranTransform != null && into != null)
                into.Add(_ctrl.KieranTransform);
        }

        public void CollectHabitatLabels(List<HabitatMapLabel> into)
        {
            if (_ctrl?.HabitatDirector == null || into == null) return;
            _ctrl.HabitatDirector.CollectHabitatLabels(into);
        }

        public void CollectFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (_ctrl?.Progress == null || into == null) return;
            bool en = GameSettingsManager.CurrentLanguage == GameLanguage.EN;
            for (int i = 0; i < FendaDestrocosWorldData.FastTravelCheckpoints.Length; i++)
            {
                var cp = FendaDestrocosWorldData.FastTravelCheckpoints[i];
                into.Add(new FastTravelMapPoint
                {
                    CheckpointId = cp.id,
                    Label = en ? cp.labelEn : cp.labelPt,
                    WorldX = cp.x,
                    WorldZ = cp.z,
                    Unlocked = _ctrl.Progress.ActivatedCheckpoints.Contains(cp.id)
                });
            }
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

    public sealed partial class FendaDestrocosRuntimeController
    {
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private CombatTargetHeaderHud _targetHeader;
        private KharDunHudMinimap _minimap;
        private FendaDestrocosMinimapSceneSource _minimapSource;
        private HudQuestTrackerCard _questTracker;
        private HudSideItemsDock _itemsDock;
        private AutoAttackToggleButton _autoAttackBtn;
        private HudPartyFrame _partyFrame;
        private GameplayUiRuntime _gameplayUi;
        private bool _unifiedHudInitialized;
        private string _lastHeroLeaderId = "";

        private void EnsureUnifiedFendaHudAndSystems()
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

            _minimapSource = new FendaDestrocosMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, font, _minimapSource);
            _minimap?.SetHabitatMapSource(_minimapSource);
            _minimap?.SetFastTravelSource(_minimapSource);
            _minimap?.SetMapWalkTargetSource(_minimapSource);
            _minimap?.SetTeleportToShipHandler(ReturnToMotherShipFromFendaDestrocos, () => true);

            _questTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                _hudCanvas.transform,
                _session,
                font,
                onOpenJournal: () => EnsureGameplayUi()?.ToggleJournal(_session, CurrentFendaObjective()),
                onClaimFeedback: msg => ShowToast(msg, 3.6f),
                sceneObjectiveFallbackProvider: CurrentFendaObjective);

            _itemsDock = HudSideItemsDock.Build(
                _hudCanvas.transform,
                font,
                _session,
                BuildFendaShortcutHost,
                msg => ShowToast(msg, 3.0f));

            _autoAttackBtn = AutoAttackToggleButton.EnsureAbovePotionDock(_hudCanvas.transform, font);
            _partyFrame = HudPartyFrame.Build(_hudCanvas.transform);
            _worldPrompt.Ensure(_hudCanvas.transform, font, ExecuteCurrentInteract);
            LowHpBloodOverlay.Ensure().BindSession(_session);
            LootFeedOverlay.Ensure();

            _saveSlotsModal = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _gameplayUi = EnsureGameplayUi();
            var shortcutsMenu = _hudCanvas.GetComponentInChildren<HudShortcutsMenu>(true) ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(BuildFendaShortcutHost);

            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);

                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    _usedDropInBgm = false;
                    bgm.PlayBgm(GameBgmTrack.FendaDestrocos);

                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }

                if (_heroActor != null)
                {
                    var dropCtrl = WorldGroundDroppedItemsController.EnsureForScene(gameObject.scene, _session);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) => FendaDestrocosWorldData.SampleWalkableFloorY(pos.x, pos.z, out _));
                }
            }

            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChangedInFenda;
                _session.OnStateChanged += HandleSessionStateChangedInFenda;
                _lastHeroLeaderId = _heroUnit != null ? (_heroUnit.UnitId ?? _heroUnit.Name ?? "") : "";
            }
        }

        private void CleanupUnifiedFendaHudSubscriptions()
        {
            if (_session != null)
                _session.OnStateChanged -= HandleSessionStateChangedInFenda;
        }

        private GameplayUiRuntime EnsureGameplayUi()
        {
            if (_gameplayUi == null)
                _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);
            return _gameplayUi;
        }

        private bool IsGameplayUiBlockingWorld() => _gameplayUi != null && _gameplayUi.IsBlockingWorld();

        private string CurrentFendaObjective()
        {
            if (_progress == null) return "Explore a Fenda dos Destrocos (Cap. VII).";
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
                    FendaDestrocosIds.SceneName);
            }
            string label = $"Fenda dos Destrocos · {FendaDestrocosWorldData.GetZoneDisplayName(CurrentZone, IsEnglish)}";
            _session.CurrentSaveLocationLabel = label;
            int slot = _session.ActiveSaveSlot >= 1
                ? _session.ActiveSaveSlot
                : (_session.LastCheckpointSaveSlot >= 1 ? _session.LastCheckpointSaveSlot : 1);
            if (slot >= 1 && slot <= LocalJsonSaveRepository.TotalManualSaveSlots)
            {
                var res = _session.SaveToManualSlot(slot, label);
                ShowToast(res.Ok
                    ? LocalizationCatalog.T($"✦ Progresso salvo no Slot {slot} ({label}).", $"✦ Progress saved to Slot {slot} ({label}).")
                    : LocalizationCatalog.T($"Falha ao salvar: {res.Message}", $"Save failed: {res.Message}"), 3.2f);
            }
        }

        private GameplayShortcutHost BuildFendaShortcutHost()
        {
            var ui = EnsureGameplayUi();
            if (ui == null) return null;
            return ui.BuildHost(
                _session,
                CurrentFendaObjective(),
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

        private void PollGlobalShortcutsInFenda()
        {
            var host = BuildFendaShortcutHost();
            if (host != null)
                GameplayShortcutRouter.Poll(host);
        }

        private void HandleSessionStateChangedInFenda()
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
                    _heroActor.gameObject, prevPos, prevYaw, _session, null, combatStance: true, equipWeapon: true);
                if (replaced != null && replaced.Transform != null)
                {
                    _heroRig = replaced;
                    _heroActor = replaced.Transform;
                    _heroActor.name = "Hero_FendaDestrocos";
                    _heroActor.position = new Vector3(prevPos.x, _floorY + _heroRig.FootOffsetY, prevPos.z);
                    _heroActor.rotation = Quaternion.Euler(0f, prevYaw, 0f);
                }
            }

            HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        internal void CollectFendaDestrocosMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;

            if (_progress != null)
            {
                var wp = FendaDestrocosWorldData.GetNextObjectiveWaypoint(_progress);
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Mission,
                    WorldX = wp.x,
                    WorldZ = wp.z,
                    Label = wp.label,
                    AlwaysVisible = true
                });
            }

            if (_world != null)
            {
                for (int i = 0; i < _world.Interactables.Count; i++)
                {
                    var st = _world.Interactables[i];
                    if (st == null || !st.gameObject.activeInHierarchy) continue;
                    Vector3 p = st.transform.position;
                    switch (st.InteractKind)
                    {
                        case FendaDestrocosInteractKind.Checkpoint:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "CP", AlwaysVisible = true });
                            break;
                        case FendaDestrocosInteractKind.MothershipExtractionPad:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = "NAVE", AlwaysVisible = true });
                            break;
                        case FendaDestrocosInteractKind.TreasureChest:
                        case FendaDestrocosInteractKind.SuperChest:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Chest, WorldX = p.x, WorldZ = p.z });
                            break;
                        case FendaDestrocosInteractKind.KieranCompanion:
                        case FendaDestrocosInteractKind.VexDilemma:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Ally, WorldX = p.x, WorldZ = p.z, AlwaysVisible = true });
                            break;
                    }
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
                    Label = e.Spec.IsFinalBoss ? "COMANDANTE" : (e.Spec.IsMiniBoss ? "CARCEREIRO" : ""),
                    AlwaysVisible = isBoss
                });
            }
            _planetaryDirector?.CollectMinimapMarkers(into);
        }
    }
}
