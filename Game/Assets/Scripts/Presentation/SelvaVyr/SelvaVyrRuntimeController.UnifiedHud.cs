using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.SelvaVyr
{
    /// <summary>
    /// Fonte oficial de minimapa holografico AAA para <b>Selva Venenosa de Vyr (6a Fase - Cap. VI, 1000m x 1000m)</b>:
    /// grade 125x125 (8m/tile, origem -500m), 7 habitats (<see cref="IKharDunHabitatMapSource"/>) e
    /// viagem rapida entre os 5 checkpoints (<see cref="IKharDunFastTravelSource"/>).
    /// </summary>
    internal sealed class SelvaVyrMinimapSceneSource :
        IKharDunMinimapSource,
        IKharDunExtraBeamTargetsSource,
        IKharDunHabitatMapSource,
        IKharDunFastTravelSource
    {
        public const int GridSize = 125;
        public const float TileMeters = 8.0f;
        public const float StepMeters = 0.5f;
        public const float OriginMeters = -500.0f; // -500m .. +500m (1000m x 1000m)

        private readonly SelvaVyrRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public SelvaVyrMinimapSceneSource(SelvaVyrRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, TileMeters, StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    SelvaVyrWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = SelvaVyrWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null
            ? $"SELVA DE VYR - {SelvaVyrWorldData.GetZoneDisplayName(_ctrl.CurrentZone).ToUpperInvariant()}"
            : "SELVA VENENOSA DE VYR - COPA-MAE";
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => _ctrl != null ? _ctrl.NyraTransform : null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectSelvaVyrMinimapMarkers(into);
        }

        public void CollectExtraBeamTargets(List<Transform> into)
        {
            if (_ctrl != null && _ctrl.NyraTransform != null && into != null)
                into.Add(_ctrl.NyraTransform);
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
            var habitats = SelvaVyrWorldData.GetPlanetaryHabitats();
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
            _ctrl.CollectSelvaVyrFastTravelPoints(into);
        }

        public bool TryFastTravelTo(string checkpointId)
        {
            return _ctrl != null && _ctrl.TryFastTravelToCheckpoint(checkpointId);
        }
    }

    public sealed partial class SelvaVyrRuntimeController
    {
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private CombatTargetHeaderHud _targetHeader;
        private KharDunHudMinimap _minimap;
        private SelvaVyrMinimapSceneSource _minimapSource;
        private HudQuestTrackerCard _questTracker;
        private HudSideItemsDock _itemsDock;
        private AutoAttackToggleButton _autoAttackBtn;
        private HudPartyFrame _partyFrame;
        private GameplayUiRuntime _gameplayUi;
        private bool _unifiedHudInitialized;
        private string _lastHeroLeaderId = "";

        private void EnsureUnifiedSelvaVyrHudAndSystems()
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

            // 3. Minimapa Holografico 1000m x 1000m + Habitats + Fast-Travel [M] + Teletransporte a Nave-Mae
            _minimapSource = new SelvaVyrMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, font, _minimapSource);
            _minimap?.SetHabitatMapSource(_minimapSource);
            _minimap?.SetFastTravelSource(_minimapSource);
            _minimap?.SetTeleportToShipHandler(
                ReturnToMotherShipFromSelvaVyr,
                () => _session?.Journey != null && _session.Journey.IsBeamToMotherShipUnlocked);

            // 4. Rastreador, Dock de Itens, Auto-Attack, Party Frame & Prompt [F]
            _questTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                _hudCanvas.transform,
                _session,
                font,
                onOpenJournal: () => EnsureGameplayUi()?.ToggleJournal(_session, CurrentSelvaVyrObjective()),
                onClaimFeedback: msg => ShowToast(msg, 3.6f),
                sceneObjectiveFallbackProvider: CurrentSelvaVyrObjective);

            _itemsDock = HudSideItemsDock.Build(
                _hudCanvas.transform,
                font,
                _session,
                BuildSelvaVyrShortcutHost,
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
            shortcutsMenu?.SetHostFactory(BuildSelvaVyrShortcutHost);

            // 6. Chat Online Global + BGM Audio/BGM/bgm_selva_vyr (fallback automatico para GameBgmTrack.VaelMora)
            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);

                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    var dropInClip = Resources.Load<AudioClip>("Audio/BGM/bgm_selva_vyr");
                    if (dropInClip != null)
                    {
                        _usedDropInSelvaBgm = true;
                        bgm.SelectPlayerTrack(new BgmPlaylistEntry
                        {
                            Id = "radio:bgm_selva_vyr",
                            FileStem = "bgm_selva_vyr",
                            Track = GameBgmTrack.SelvaVyr,
                            Category = BgmRadioCategory.Nature,
                            Title = "Selva Venenosa de Vyr",
                            Subtitle = "Capitulo VI - Copa-Mae",
                            IsCustomFile = false
                        });
                    }
                    else
                    {
                        _usedDropInSelvaBgm = false;
                        bgm.PlayBgm(GameBgmTrack.SelvaVyr);
                    }

                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }

                if (_heroActor != null)
                {
                    var dropCtrl = WorldGroundDroppedItemsController.EnsureForScene(gameObject.scene, _session);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) => SelvaVyrWorldData.SampleWalkableFloorY(pos.x, pos.z, out _));
                }
            }

            // 7. Sincronia 3D ao vivo de equipamento / lider
            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChangedInSelvaVyr;
                _session.OnStateChanged += HandleSessionStateChangedInSelvaVyr;
                _lastHeroLeaderId = _heroUnit != null ? (_heroUnit.UnitId ?? _heroUnit.Name ?? "") : "";
            }
        }

        private void CleanupUnifiedSelvaVyrHudSubscriptions()
        {
            if (_session != null)
                _session.OnStateChanged -= HandleSessionStateChangedInSelvaVyr;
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

        private string CurrentSelvaVyrObjective()
        {
            if (_progress == null) return Tr("Explore a Selva Venenosa de Vyr (Cap. VI).", "Explore the Poisonous Jungle of Vyr (Ch. VI).");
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
                    SelvaVyrIds.SceneName);
            }
            string label = $"Selva de Vyr · {SelvaVyrWorldData.GetZoneDisplayName(CurrentZone, IsEnglish)}";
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

        private GameplayShortcutHost BuildSelvaVyrShortcutHost()
        {
            var ui = EnsureGameplayUi();
            if (ui == null) return null;
            return ui.BuildHost(
                _session,
                CurrentSelvaVyrObjective(),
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

        private void PollGlobalShortcutsInSelvaVyr()
        {
            var host = BuildSelvaVyrShortcutHost();
            if (host != null)
                GameplayShortcutRouter.Poll(host);
        }

        private void HandleSessionStateChangedInSelvaVyr()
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
                    _heroActor.name = "Hero_SelvaVyr";
                    _heroActor.position = new Vector3(prevPos.x, _floorY + _heroRig.FootOffsetY, prevPos.z);
                    _heroActor.rotation = Quaternion.Euler(0f, prevYaw, 0f);
                }
            }

            HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        private bool TryFindInteractablePos(SelvaVyrInteractKind kind, out Vector3 pos)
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

        internal void CollectSelvaVyrFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (into == null || _world == null) return;
            for (int i = 0; i < _world.Interactables.Count; i++)
            {
                var st = _world.Interactables[i];
                if (st == null || st.InteractKind != SelvaVyrInteractKind.Checkpoint) continue;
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
                if (st == null || st.InteractKind != SelvaVyrInteractKind.Checkpoint) continue;
                if (!string.Equals(st.InteractRefId, checkpointId, StringComparison.OrdinalIgnoreCase)) continue;

                Vector3 dest = st.transform.position + new Vector3(2.8f, 0f, -2.8f);
                float fy = SelvaVyrWorldData.SampleWalkableFloorY(dest.x, dest.z, out bool ok);
                if (!ok)
                {
                    dest = st.transform.position;
                    fy = SelvaVyrWorldData.SampleWalkableFloorY(dest.x, dest.z, out _);
                }
                _floorY = fy;
                _heroActor.position = new Vector3(dest.x, fy + (_heroRig != null ? _heroRig.FootOffsetY : 0f), dest.z);
                if (_nyraFollowActor != null)
                {
                    float nx = dest.x - 1.8f;
                    float nz = dest.z - 1.5f;
                    float ny = SelvaVyrWorldData.SampleWalkableFloorY(nx, nz, out bool nOk);
                    _nyraFollowActor.position = new Vector3(nx, nOk ? ny : fy, nz);
                }
                _hasMoveTarget = false;
                _world.HabitatDirector?.ForceEvaluateNow(snapFog: false);
                _minimap?.CloseExpandedIfOpen();
                ShowToast(Tr($"[VIAGEM RÁPIDA] {st.DisplayNamePt}", $"[FAST TRAVEL] {st.DisplayNameEn}"), 3.0f);
                return true;
            }
            return false;
        }

        private (float x, float z, string label) ResolveDynamicSelvaVyrWaypoint()
        {
            if (_progress == null) return (SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ, "INICIO");

            if ((_progress.Chapter06Completed || _progress.CrystalClaimed) && TryFindInteractablePos(SelvaVyrInteractKind.MothershipExtractionPad, out var ext))
                return (ext.x, ext.z, "NAVE");
            if (_progress.AlchemistBossDefeated && TryFindInteractablePos(SelvaVyrInteractKind.LifeCrystalAltar, out var alt))
                return (alt.x, alt.z, "CRISTAL 6/7");
            if (_progress.DredgeBarrierOpened)
                return (SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ, "ALQUIMISTA");
            if (!_progress.NyraRecruited && TryFindInteractablePos(SelvaVyrInteractKind.NyraCompanion, out var nyra))
                return (nyra.x, nyra.z, "NYRA");
            if (!_progress.CanopyBreathSolved && _progress.DilemmaChoice == SelvaVyrDilemmaChoice.None)
            {
                int[] seq = _pollinationEnigma.ExpectedSequence;
                for (int i = 0; i < seq.Length; i++)
                {
                    int f = seq[i];
                    bool pol = f == 0 ? _progress.MotherFlowerAlphaPollinated : (f == 1 ? _progress.MotherFlowerBetaPollinated : _progress.MotherFlowerGammaPollinated);
                    if (pol) continue;
                    var kind = f == 0 ? SelvaVyrInteractKind.MotherFlowerAlpha : (f == 1 ? SelvaVyrInteractKind.MotherFlowerBeta : SelvaVyrInteractKind.MotherFlowerGamma);
                    string lbl = f == 0 ? "FLOR ALFA" : (f == 1 ? "FLOR BETA" : "FLOR GAMA");
                    if (TryFindInteractablePos(kind, out var fp))
                        return (fp.x, fp.z, lbl);
                }
            }
            if (_progress.DilemmaChoice == SelvaVyrDilemmaChoice.None && TryFindInteractablePos(SelvaVyrInteractKind.CriaAlbinaDilemma, out var cria))
                return (cria.x, cria.z, "CRIA ALBINA");
            if (!_progress.SovereignMiniBossDefeated)
            {
                for (int i = 0; i < _enemies.Count; i++)
                    if (_enemies[i].Alive && _enemies[i].Spec.IsMiniBoss && _enemies[i].Root != null)
                        return (_enemies[i].Root.position.x, _enemies[i].Root.position.z, "SOBERANA");
                return (358f, 122f, "SOBERANA");
            }
            return (SelvaVyrWorldData.BarrierGateX, SelvaVyrWorldData.BarrierGateZ, "BARREIRA");
        }

        internal void CollectSelvaVyrMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;

            // 1. Marcador dourado dinamico sincronizado ao mundo 1000m x 1000m
            var wp = ResolveDynamicSelvaVyrWaypoint();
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
                        case SelvaVyrInteractKind.Checkpoint:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "CP", AlwaysVisible = true });
                            break;
                        case SelvaVyrInteractKind.MothershipExtractionPad:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = "NAVE", AlwaysVisible = true });
                            break;
                        case SelvaVyrInteractKind.TreasureChest:
                        case SelvaVyrInteractKind.SuperChest:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Chest, WorldX = p.x, WorldZ = p.z });
                            break;
                        case SelvaVyrInteractKind.CriaAlbinaDilemma:
                        case SelvaVyrInteractKind.NyraCompanion:
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Ally, WorldX = p.x, WorldZ = p.z, AlwaysVisible = true });
                            break;
                    }
                }
            }

            // 3. Inimigos vivos, Mini-Boss Soberana e Boss Final Alquimista Corrompido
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
                    Label = e.Spec.IsFinalBoss ? "ALQUIMISTA" : (e.Spec.IsMiniBoss ? "SOBERANA" : ""),
                    AlwaysVisible = isBoss
                });
            }
            _planetaryDirector?.CollectMinimapMarkers(into);
        }
    }
}
