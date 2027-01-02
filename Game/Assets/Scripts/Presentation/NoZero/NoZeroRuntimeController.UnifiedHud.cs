using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.NoZero
{
    /// <summary>
    /// Fonte oficial de minimapa holográfico AAA para <b>Nó-Zero (2000m × 2000m · 3 Anéis Giroscópicos)</b>:
    /// implementa <see cref="IKharDunHabitatMapSource"/>, <see cref="IKharDunFastTravelSource"/> (5 checkpoints!)
    /// e <see cref="IKharDunMapWalkTargetSource"/> (duplo clique no mapa expandido com rota A*).
    /// </summary>
    internal sealed class NoZeroMinimapSceneSource :
        IKharDunMinimapSource,
        IKharDunExtraBeamTargetsSource,
        IKharDunHabitatMapSource,
        IKharDunFastTravelSource,
        IKharDunMapWalkTargetSource
    {
        private const int GridSize = 160;
        private const float OriginMeters = -NoZeroWorldData.HalfExtentMeters; // -1000m .. +1000m (2000m × 2000m)
        private const float TileMeters = (NoZeroWorldData.HalfExtentMeters * 2.0f) / GridSize; // 12.5m/cell
        private const float StepMeters = 0.5f;

        private readonly NoZeroRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public NoZeroMinimapSceneSource(NoZeroRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, TileMeters, StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    NoZeroWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = NoZeroWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null
            ? $"NÓ-ZERO · {NoZeroWorldData.GetZoneDisplayName(_ctrl.CurrentZone).ToUpperInvariant()}"
            : "NÓ-ZERO · MEGAESTRUTURA DOS LOOPS";
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => _ctrl != null ? _ctrl.RheaTransform : null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectNoZeroMinimapMarkers(into);
        }

        public void CollectExtraBeamTargets(List<Transform> into)
        {
            if (_ctrl != null && _ctrl.RheaTransform != null && into != null)
                into.Add(_ctrl.RheaTransform);
        }

        public void CollectHabitatLabels(List<HabitatMapLabel> into)
        {
            if (_ctrl?.HabitatDirector != null)
                _ctrl.HabitatDirector.CollectHabitatLabels(into);
        }

        public void CollectFastTravelPoints(List<FastTravelMapPoint> into)
        {
            _ctrl?.CollectCheckpointFastTravelPoints(into);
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

    public sealed partial class NoZeroRuntimeController
    {
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private CombatTargetHeaderHud _targetHeader;
        private KharDunHudMinimap _minimap;
        private NoZeroMinimapSceneSource _minimapSource;
        private HudQuestTrackerCard _questTracker;
        private HudSideItemsDock _itemsDock;
        private AutoAttackToggleButton _autoAttackBtn;
        private HudPartyFrame _partyFrame;
        private GameplayUiRuntime _gameplayUi;
        private bool _unifiedHudInitialized;
        private string _lastHeroLeaderId = "";

        private void EnsureUnifiedNoZeroHudAndSystems()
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

            _minimapSource = new NoZeroMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, font, _minimapSource);
            _minimap?.SetHabitatMapSource(_minimapSource);
            _minimap?.SetFastTravelSource(_minimapSource);
            _minimap?.SetMapWalkTargetSource(_minimapSource);
            _minimap?.SetTeleportToShipHandler(
                ReturnToMotherShipFromNoZero,
                () => _session?.Journey != null && _session.Journey.IsBeamToMotherShipUnlocked);

            _questTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                _hudCanvas.transform,
                _session,
                font,
                onOpenJournal: () => EnsureGameplayUi()?.ToggleJournal(_session, CurrentNoZeroObjective()),
                onClaimFeedback: msg => ShowToast(msg, 3.6f),
                sceneObjectiveFallbackProvider: CurrentNoZeroObjective);

            _itemsDock = HudSideItemsDock.Build(
                _hudCanvas.transform,
                font,
                _session,
                BuildNoZeroShortcutHost,
                msg => ShowToast(msg, 3.0f));

            _autoAttackBtn = AutoAttackToggleButton.EnsureAbovePotionDock(_hudCanvas.transform, font);

            _partyFrame = HudPartyFrame.Build(_hudCanvas.transform);
            _worldPrompt.Ensure(_hudCanvas.transform, font, ExecuteCurrentInteract);
            LowHpBloodOverlay.Ensure().BindSession(_session);
            LootFeedOverlay.Ensure();

            _saveSlotsModal = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _gameplayUi = EnsureGameplayUi();
            var shortcutsMenu = _hudCanvas.GetComponentInChildren<HudShortcutsMenu>(true) ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(BuildNoZeroShortcutHost);

            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);

                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    bgm.PlayBgm(GameBgmTrack.NoZero);
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }

                if (_heroActor != null)
                {
                    var dropCtrl = WorldGroundDroppedItemsController.EnsureForScene(gameObject.scene, _session);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) => NoZeroWorldData.SampleWalkableFloorY(pos.x, pos.z, out _));
                }
            }

            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChangedInNoZero;
                _session.OnStateChanged += HandleSessionStateChangedInNoZero;
                _lastHeroLeaderId = _heroUnit != null ? (_heroUnit.UnitId ?? _heroUnit.Name ?? "") : "";
            }
        }

        private void CleanupUnifiedNoZeroHudSubscriptions()
        {
            if (_session != null)
                _session.OnStateChanged -= HandleSessionStateChangedInNoZero;
        }

        private GameplayUiRuntime EnsureGameplayUi()
        {
            if (_gameplayUi == null)
                _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);
            return _gameplayUi;
        }

        private bool IsGameplayUiBlockingWorld()
        {
            return _gameplayUi != null && _gameplayUi.IsBlockingWorld();
        }

        private string CurrentNoZeroObjective()
        {
            if (_progress == null) return Tr("Explore Nó-Zero (Cap. IV).", "Explore Node-Zero (Ch. IV).");
            return IsEnglish ? _progress.GetChronologicalObjectiveSummaryEn() : Tr(_progress.GetChronologicalObjectiveSummaryPt(), _progress.GetChronologicalObjectiveSummaryEn());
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
                    NoZeroIds.SceneName);
            }
            string label = $"Nó-Zero · {NoZeroWorldData.GetZoneDisplayName(CurrentZone, IsEnglish)}";
            _session.CurrentSaveLocationLabel = label;
            int slot = _session.ActiveSaveSlot >= 1
                ? _session.ActiveSaveSlot
                : (_session.LastCheckpointSaveSlot >= 1 ? _session.LastCheckpointSaveSlot : 1);
            if (slot >= 1 && slot <= LocalJsonSaveRepository.TotalManualSaveSlots)
            {
                var res = _session.SaveToManualSlot(slot, label);
                ShowToast(res.Ok
                    ? Tr($"✦ Progresso salvo no Slot {slot} ({label}).", $"✦ Progress saved to Slot {slot} ({label}).")
                    : Tr($"Falha ao salvar: {res.Message}", $"Save failed: {res.Message}"), 3.2f);
            }
        }

        private GameplayShortcutHost BuildNoZeroShortcutHost()
        {
            var ui = EnsureGameplayUi();
            if (ui == null) return null;
            return ui.BuildHost(
                _session,
                CurrentNoZeroObjective(),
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

        private void PollGlobalShortcutsInNoZero()
        {
            var host = BuildNoZeroShortcutHost();
            if (host != null)
                GameplayShortcutRouter.Poll(host);
        }

        private void HandleSessionStateChangedInNoZero()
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
                    _heroActor.name = "Hero_NoZero";
                    _heroActor.position = new Vector3(prevPos.x, _floorY + _heroRig.FootOffsetY, prevPos.z);
                    _heroActor.rotation = Quaternion.Euler(0f, prevYaw, 0f);
                }
            }

            HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        private bool TryFindInteractablePos(NoZeroInteractKind kind, out Vector3 pos)
        {
            pos = Vector3.zero;
            if (_world == null) return false;
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st != null && st.InteractKind == kind)
                {
                    pos = st.transform.position;
                    return true;
                }
            }
            return false;
        }

        private (float x, float z, string label) ResolveLiveNoZeroWaypoint()
        {
            if (_progress == null) return (NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ, "NÓ-ZERO");
            if ((_progress.Chapter04Completed || _progress.CrystalClaimed) && TryFindInteractablePos(NoZeroInteractKind.MothershipExtractionPad, out var ext))
                return (ext.x, ext.z, "EXTRAÇÃO");
            if (_progress.SentinelBossDefeated && TryFindInteractablePos(NoZeroInteractKind.PastCrystalAltar, out var alt))
                return (alt.x, alt.z, "CRISTAL 4");
            if (_progress.MetronomeGateOpened)
            {
                for (int i = 0; i < _enemies.Count; i++)
                    if (_enemies[i].Alive && _enemies[i].Spec.IsFinalBoss && _enemies[i].Root != null)
                        return (_enemies[i].Root.position.x, _enemies[i].Root.position.z, "SENTINELA");
            }
            if (!_progress.RheaRecruited && TryFindInteractablePos(NoZeroInteractKind.RheaCompanion, out var rhea))
                return (rhea.x, rhea.z, "RHEA VOSS");
            if (!_progress.SymphonySolved && _progress.DilemmaChoice == NoZeroDilemmaChoice.None)
            {
                int[] seq = _harmonicEnigma.ExpectedSequence;
                for (int i = 0; i < seq.Length; i++)
                {
                    int t = seq[i];
                    bool tuned = t == 0 ? _progress.FrequencyLowTuned : (t == 1 ? _progress.FrequencyMidTuned : _progress.FrequencyHighTuned);
                    if (tuned) continue;
                    var kind = t == 0 ? NoZeroInteractKind.FrequencyTowerLow : (t == 1 ? NoZeroInteractKind.FrequencyTowerMid : NoZeroInteractKind.FrequencyTowerHigh);
                    string lbl = t == 0 ? "FREQ. GRAVE" : (t == 1 ? "FREQ. MÉDIA" : "FREQ. AGUDA");
                    if (TryFindInteractablePos(kind, out var fp))
                        return (fp.x, fp.z, lbl);
                }
            }
            if (_progress.DilemmaChoice == NoZeroDilemmaChoice.None && TryFindInteractablePos(NoZeroInteractKind.SolenneDilemma, out var sol))
                return (sol.x, sol.z, "SOLENNE");
            if (!_progress.PaladinMiniBossDefeated)
            {
                for (int i = 0; i < _enemies.Count; i++)
                    if (_enemies[i].Alive && _enemies[i].Spec.IsMiniBoss && _enemies[i].Root != null)
                        return (_enemies[i].Root.position.x, _enemies[i].Root.position.z, "PALADINO");
            }
            if (TryFindInteractablePos(NoZeroInteractKind.MetronomePhaseGate, out var gate))
                return (gate.x, gate.z, "BARREIRA");
            return (0f, -80f, "BARREIRA");
        }

        internal void CollectNoZeroMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;

            var wp = ResolveLiveNoZeroWaypoint();
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Mission,
                WorldX = wp.x,
                WorldZ = wp.z,
                Label = wp.label,
                AlwaysVisible = true
            });

            if (_world != null)
            {
                for (int i = 0; i < _world.Interactables.Count; i++)
                {
                    var st = _world.Interactables[i];
                    if (st == null || !st.gameObject.activeInHierarchy) continue;
                    Vector3 p = st.transform.position;
                    switch (st.InteractKind)
                    {
                        case NoZeroInteractKind.Checkpoint:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "CP", AlwaysVisible = true });
                            break;
                        case NoZeroInteractKind.MothershipExtractionPad:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = "NAVE", AlwaysVisible = true });
                            break;
                        case NoZeroInteractKind.TreasureChest:
                        case NoZeroInteractKind.SuperChest:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Chest, WorldX = p.x, WorldZ = p.z });
                            break;
                        case NoZeroInteractKind.SolenneDilemma:
                        case NoZeroInteractKind.RheaCompanion:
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
                    Label = e.Spec.IsFinalBoss ? "SENTINELA" : (e.Spec.IsMiniBoss ? "PALADINO" : ""),
                    AlwaysVisible = isBoss
                });
            }
            _planetaryDirector?.CollectMinimapMarkers(into);
        }
    }
}
