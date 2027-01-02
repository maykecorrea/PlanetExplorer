using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.MiragemDeVidro
{
    /// <summary>
    /// Fonte oficial de minimapa holografico AAA para <b>Miragem de Vidro (5a Fase - Cap. V, 2000m x 2000m)</b>:
    /// grade 160x160 (12.5m/tile, origem -1000m), 7 habitats (<see cref="IKharDunHabitatMapSource"/>) e
    /// viagem rapida entre os 5 checkpoints (<see cref="IKharDunFastTravelSource"/>).
    /// </summary>
    internal sealed class MiragemMinimapSceneSource :
        IKharDunMinimapSource,
        IKharDunExtraBeamTargetsSource,
        IKharDunHabitatMapSource,
        IKharDunFastTravelSource,
        IKharDunMapWalkTargetSource
    {
        public const int GridSize = 160;
        public const float OriginMeters = -MiragemWorldData.HalfExtentMeters; // -1000m .. +1000m (2000m x 2000m)
        public const float TileMeters = (MiragemWorldData.HalfExtentMeters * 2.0f) / GridSize; // 12.5m/cell
        public const float StepMeters = 0.5f;

        private readonly MiragemRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public MiragemMinimapSceneSource(MiragemRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, TileMeters, StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    MiragemWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = MiragemWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null
            ? $"MIRAGEM DE VIDRO - {MiragemWorldData.GetZoneDisplayName(_ctrl.CurrentZone).ToUpperInvariant()}"
            : "MIRAGEM DE VIDRO - ORACULO SILENCIOSO";
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => _ctrl != null ? _ctrl.LucienTransform : null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectMiragemMinimapMarkers(into);
        }

        public void CollectExtraBeamTargets(List<Transform> into)
        {
            if (_ctrl != null && _ctrl.LucienTransform != null && into != null)
                into.Add(_ctrl.LucienTransform);
        }

        public void CollectHabitatLabels(List<HabitatMapLabel> into)
        {
            if (_ctrl == null || into == null) return;
            var dir = _ctrl.BuiltWorld?.HabitatDirector;
            if (dir != null)
            {
                dir.CollectHabitatLabels(into);
                return;
            }
            var habitats = MiragemWorldData.GetPlanetaryHabitats();
            for (int i = 0; i < habitats.Count; i++)
            {
                var h = habitats[i];
                if (h == null) continue;
                into.Add(new HabitatMapLabel
                {
                    Name = h.GetName(false),
                    WorldX = h.CenterX,
                    WorldZ = h.CenterZ,
                    Tint = new Color(h.FogTintRgb.R, h.FogTintRgb.G, h.FogTintRgb.B, 1f),
                    Discovered = false
                });
            }
        }

        public void CollectFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectMiragemFastTravelPoints(into);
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

    public sealed partial class MiragemRuntimeController
    {
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private CombatTargetHeaderHud _targetHeader;
        private KharDunHudMinimap _minimap;
        private MiragemMinimapSceneSource _minimapSource;
        private HudQuestTrackerCard _questTracker;
        private HudSideItemsDock _itemsDock;
        private AutoAttackToggleButton _autoAttackBtn;
        private HudPartyFrame _partyFrame;
        private GameplayUiRuntime _gameplayUi;
        private bool _unifiedHudInitialized;
        private string _lastHeroLeaderId = "";

        private void EnsureUnifiedMiragemHudAndSystems()
        {
            if (_unifiedHudInitialized || _hudCanvas == null) return;
            _unifiedHudInitialized = true;

            Font font = _hudFont ?? PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. HUD Unificado AAA
            _unifiedCompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                              ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            _unifiedCompactHud.Initialize(_hudCanvas.transform, _session, font, showSkillSlots: true);

            // 2. Barra de Alvo / Chefe no topo central
            _targetHeader = gameObject.GetComponent<CombatTargetHeaderHud>()
                         ?? gameObject.AddComponent<CombatTargetHeaderHud>();
            _targetHeader.Initialize(_hudCanvas.transform, font);
            _targetHeader.Hide();

            // 3. Minimapa Holografico 2000m x 2000m + Habitats + Fast-Travel [M] + Teletransporte a Nave-Mae
            _minimapSource = new MiragemMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, font, _minimapSource);
            _minimap?.SetMapWalkTargetSource(_minimapSource);
            _minimap?.SetHabitatMapSource(_minimapSource);
            _minimap?.SetFastTravelSource(_minimapSource);
            _minimap?.SetTeleportToShipHandler(
                ReturnToMotherShipFromMiragem,
                () => _session?.Journey != null && _session.Journey.IsBeamToMotherShipUnlocked);

            // 4. Rastreador, Dock de Itens, Auto-Attack, Party Frame & Prompt [F]
            _questTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                _hudCanvas.transform,
                _session,
                font,
                onOpenJournal: () => EnsureGameplayUi()?.ToggleJournal(_session, CurrentMiragemObjective()),
                onClaimFeedback: msg => ShowToast(msg, 3.6f),
                sceneObjectiveFallbackProvider: CurrentMiragemObjective);

            _itemsDock = HudSideItemsDock.Build(
                _hudCanvas.transform,
                font,
                _session,
                BuildMiragemShortcutHost,
                msg => ShowToast(msg, 3.0f));

            _autoAttackBtn = AutoAttackToggleButton.EnsureAbovePotionDock(_hudCanvas.transform, font);

            _partyFrame = HudPartyFrame.Build(_hudCanvas.transform);
            _worldPrompt.Ensure(_hudCanvas.transform, font, ExecuteCurrentInteract);
            LowHpBloodOverlay.Ensure().BindSession(_session);
            LootFeedOverlay.Ensure();

            // 5. Modais globais + Save Slots
            _saveSlotsModal = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _gameplayUi = EnsureGameplayUi();
            var shortcutsMenu = _hudCanvas.GetComponentInChildren<HudShortcutsMenu>(true) ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(BuildMiragemShortcutHost);

            // 6. Chat Online Global + Trilha oficial + Drops no Chao
            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);

                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    bgm.PlayBgm(GameBgmTrack.MiragemDeVidro);
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }

                if (_heroActor != null)
                {
                    var dropCtrl = WorldGroundDroppedItemsController.EnsureForScene(gameObject.scene, _session);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) => MiragemWorldData.SampleWalkableFloorY(pos.x, pos.z, out _));
                }
            }

            // 7. Sincronia 3D ao vivo de equipamento / lider
            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChangedInMiragem;
                _session.OnStateChanged += HandleSessionStateChangedInMiragem;
                _lastHeroLeaderId = _heroUnit != null ? (_heroUnit.UnitId ?? _heroUnit.Name ?? "") : "";
            }
        }

        private void CleanupUnifiedMiragemHudSubscriptions()
        {
            if (_session != null)
                _session.OnStateChanged -= HandleSessionStateChangedInMiragem;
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

        private string CurrentMiragemObjective()
        {
            if (_progress == null) return Tr("Explore Miragem de Vidro (Cap. V).", "Explore Glass Mirage (Ch. V).");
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
                    MiragemIds.SceneName);
            }
            string label = $"Miragem de Vidro · {MiragemWorldData.GetZoneDisplayName(CurrentZone, IsEnglish)}";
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

        private GameplayShortcutHost BuildMiragemShortcutHost()
        {
            var ui = EnsureGameplayUi();
            if (ui == null) return null;
            return ui.BuildHost(
                _session,
                CurrentMiragemObjective(),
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

        private void PollGlobalShortcutsInMiragem()
        {
            var host = BuildMiragemShortcutHost();
            if (host != null)
                GameplayShortcutRouter.Poll(host);
        }

        private void HandleSessionStateChangedInMiragem()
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
                    _heroActor.name = "Hero_MiragemDeVidro";
                    _heroActor.position = new Vector3(prevPos.x, _floorY + _heroRig.FootOffsetY, prevPos.z);
                    _heroActor.rotation = Quaternion.Euler(0f, prevYaw, 0f);
                }
            }

            HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        private bool TryFindInteractablePos(MiragemInteractKind kind, out Vector3 pos)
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

        internal void CollectMiragemFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (into == null || _world == null) return;
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != MiragemInteractKind.Checkpoint) continue;
                bool unlocked = _progress != null && _progress.ActivatedCheckpoints.Contains(st.InteractRefId);
                string label = IsEnglish ? st.DisplayNameEn : st.DisplayNamePt;
                if (!string.IsNullOrEmpty(label))
                {
                    int sep = label.IndexOf('-');
                    if (sep >= 0 && sep + 1 < label.Length)
                        label = label.Substring(sep + 1).Trim();
                }
                Vector3 p = st.transform.position;
                into.Add(new FastTravelMapPoint
                {
                    CheckpointId = st.InteractRefId,
                    Label = label,
                    WorldX = p.x,
                    WorldZ = p.z,
                    Unlocked = unlocked
                });
            }
        }

        internal bool TryFastTravelToCheckpoint(string checkpointId)
        {
            if (string.IsNullOrEmpty(checkpointId) || _world == null || _heroActor == null || _progress == null) return false;
            if (!_progress.ActivatedCheckpoints.Contains(checkpointId))
            {
                ShowToast(Tr("Ative este checkpoint antes de viajar rapidamente.", "Activate this checkpoint first to fast-travel."), 3.0f);
                return false;
            }

            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != MiragemInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, checkpointId, StringComparison.OrdinalIgnoreCase)) continue;

                Vector3 dest = st.transform.position + new Vector3(2.8f, 0f, -2.8f);
                float fy = MiragemWorldData.SampleWalkableFloorY(dest.x, dest.z, out bool ok);
                if (!ok)
                {
                    dest = st.transform.position;
                    fy = MiragemWorldData.SampleWalkableFloorY(dest.x, dest.z, out _);
                }
                _floorY = fy;
                _heroActor.position = new Vector3(dest.x, fy + (_heroRig != null ? _heroRig.FootOffsetY : 0f), dest.z);
                if (_lucienFollowActor != null)
                {
                    float lx = dest.x - 1.8f;
                    float lz = dest.z - 1.5f;
                    float ly = MiragemWorldData.SampleWalkableFloorY(lx, lz, out bool lOk);
                    _lucienFollowActor.position = new Vector3(lx, lOk ? ly : fy, lz);
                }
                ClearMoveAndMapWalkTarget();
                _world.HabitatDirector?.ForceEvaluateNow(snapFog: false);
                _minimap?.CloseExpandedIfOpen();
                ShowToast(Tr($"[VIAGEM RÁPIDA] {st.DisplayNamePt}", $"[FAST TRAVEL] {st.DisplayNameEn}"), 3.0f);
                return true;
            }
            return false;
        }

        private (float x, float z, string label) ResolveDynamicMiragemWaypoint()
        {
            if (_progress == null) return (MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ, "INICIO");

            if ((_progress.Chapter05Completed || _progress.CrystalClaimed) && TryFindInteractablePos(MiragemInteractKind.MothershipExtractionPad, out var ext))
                return (ext.x, ext.z, "NAVE");
            if (_progress.ParasiteBossDefeated && TryFindInteractablePos(MiragemInteractKind.FutureCrystalAltar, out var alt))
                return (alt.x, alt.z, "CRISTAL 5/7");
            if (_progress.LabyrinthSealOpened)
                return (MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ, "PARASITA");
            if (!_progress.LucienRecruited && TryFindInteractablePos(MiragemInteractKind.LucienCompanion, out var lucien))
                return (lucien.x, lucien.z, "LUCIEN");
            if (!_progress.ChessPuzzleSolved && _progress.DilemmaChoice == MiragemDilemmaChoice.None)
            {
                int[] seq = _chessEnigma.ExpectedSequence;
                for (int i = 0; i < seq.Length; i++)
                {
                    int p = seq[i];
                    bool inv = p == 0 ? _progress.ChessRookInverted : (p == 1 ? _progress.ChessBishopInverted : _progress.ChessKingInverted);
                    if (inv) continue;
                    var kind = p == 0 ? MiragemInteractKind.ChessRook : (p == 1 ? MiragemInteractKind.ChessBishop : MiragemInteractKind.ChessKing);
                    string lbl = p == 0 ? "TORRE" : (p == 1 ? "BISPO" : "REI INVERTIDO");
                    if (TryFindInteractablePos(kind, out var cp))
                        return (cp.x, cp.z, lbl);
                }
                return (MiragemWorldData.ChessboardCenterX, MiragemWorldData.ChessboardCenterZ, "XADREZ 8x8");
            }
            if (_progress.DilemmaChoice == MiragemDilemmaChoice.None && TryFindInteractablePos(MiragemInteractKind.ElienDilemma, out var elien))
                return (elien.x, elien.z, "ELIEN");
            if (!_progress.SphinxMiniBossDefeated)
            {
                for (int i = 0; i < _enemies.Count; i++)
                    if (_enemies[i].Alive && _enemies[i].Spec.IsMiniBoss && _enemies[i].Root != null)
                        return (_enemies[i].Root.position.x, _enemies[i].Root.position.z, "ESFINGE");
                return (346f, -58f, "ESFINGE");
            }
            return (MiragemWorldData.SealGateX, MiragemWorldData.SealGateZ, "SELO NE");
        }

        internal void CollectMiragemMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;

            // 1. Marcador dourado dinamico sincronizado ao mundo 2000m x 2000m
            var wp = ResolveDynamicMiragemWaypoint();
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Mission,
                WorldX = wp.x,
                WorldZ = wp.z,
                Label = wp.label,
                AlwaysVisible = true
            });

            // 2. Checkpoints, Baus, Aliados e Extracao
            if (_world != null)
            {
                for (int i = 0; i < _world.Interactables.Count; i++)
                {
                    var st = _world.Interactables[i];
                    if (st == null || !st.gameObject.activeInHierarchy) continue;
                    Vector3 p = st.transform.position;
                    switch (st.InteractKind)
                    {
                        case MiragemInteractKind.Checkpoint:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "CP", AlwaysVisible = true });
                            break;
                        case MiragemInteractKind.MothershipExtractionPad:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = "NAVE", AlwaysVisible = true });
                            break;
                        case MiragemInteractKind.TreasureChest:
                        case MiragemInteractKind.SuperChest:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Chest, WorldX = p.x, WorldZ = p.z });
                            break;
                        case MiragemInteractKind.ElienDilemma:
                        case MiragemInteractKind.LucienCompanion:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Ally, WorldX = p.x, WorldZ = p.z, AlwaysVisible = true });
                            break;
                    }
                }
            }

            // 3. Inimigos vivos, Mini-Boss Esfinge e Chefe Final Parasita Psiquico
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
                    Label = e.Spec.IsFinalBoss ? "PARASITA" : (e.Spec.IsMiniBoss ? "ESFINGE" : ""),
                    AlwaysVisible = isBoss
                });
            }
            _planetaryDirector?.CollectMinimapMarkers(into);
        }
    }
}
