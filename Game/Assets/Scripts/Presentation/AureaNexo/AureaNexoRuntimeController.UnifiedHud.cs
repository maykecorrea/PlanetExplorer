using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.AureaNexo
{
    /// <summary>
    /// Fonte oficial de minimapa holográfico AAA para a Capital Ecumenópole
    /// <b>Planeta Confederado Galáctico · Áurea-Nexo</b> (<c>Scene_AureaNexo</c>):
    /// constrói o <see cref="WalkGridNavGraph"/> diretamente da planta analítica em Estrela de 8 Pontas
    /// (<see cref="AureaNexoWorldData.SampleWalkableFloorY"/>) e projeta todas as estações [F], Cofre de Checkpoint
    /// e Docas Imperiais no minimapa holográfico (<c>[N]</c>).
    /// </summary>
    internal sealed class AureaNexoMinimapSceneSource : IKharDunMinimapSource
    {
        private const int GridSize = 96;
        private const float TileMeters = 4.0f;
        private const float StepMeters = 0.5f;
        private const float OriginMeters = -192.0f; // cobre -192m..+192m (toda a Estrela de 8 Pontas!)

        private readonly AureaNexoRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public AureaNexoMinimapSceneSource(AureaNexoRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize,
                GridSize,
                TileMeters,
                StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    AureaNexoWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = AureaNexoWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;

        public string ZoneTitle => _ctrl != null
            ? _ctrl.GetActiveMinimapZoneTitle()
            : AureaNexoLocalizationCatalog.GetDistrictName(AureaNexoDistrict.AtrioDoSoberano, GameSettingsManager.CurrentLanguage).ToUpperInvariant();

        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.GetMinimapAnchorTransform() : null;
        public Transform Partner => null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectMinimapMarkers(into);
        }
    }

    public sealed partial class AureaNexoRuntimeController : IKharDunMapWalkTargetSource
    {
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private KharDunHudMinimap _minimap;
        private AureaNexoMinimapSceneSource _minimapSource;
        private HudQuestTrackerCard _questTracker;
        private HudSideItemsDock _itemsDock;
        private GameplayUiRuntime _gameplayUi;
        private bool _unifiedHudInitialized;
        private string _lastHeroLeaderId = "";

        // Auto-caminhada por duplo clique no mapa [M] (A* sobre WalkGridNavGraph da Estrela de 8 Pontas)
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>(64);
        private int _mapWalkIndex;
        private bool _hasMapWalkTarget;
        private float _mapWalkDestX;
        private float _mapWalkDestZ;
        private float _mapWalkStuckTimer;

        private void EnsureUnifiedCityHudAndSystems()
        {
            if (_unifiedHudInitialized || _hudCanvas == null) return;
            _unifiedHudInitialized = true;

            Font font = PartyUiKit.BodyFont ?? _hudFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _hudFont = font;

            // 1. HUD Unificado AAA em Modo Tregua (sem dock agressivo de combate nem auto-ataque; mantem vitais HP/MP/EXP + pocoes/bolsa)
            _unifiedCompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                              ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            _unifiedCompactHud.Initialize(_hudCanvas.transform, _session, font, showSkillSlots: false);

            // 2. Minimapa Holografico da Cidade Estelar de 8 Pontas ([N] alternar canto/mapa completo/oculto + Teletransporte Nave-Mae)
            _minimapSource = new AureaNexoMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, font, _minimapSource);
            _minimap?.SetMapWalkTargetSource(this);
            _minimap?.SetTeleportToShipHandler(
                ReturnToMotherShip,
                () => true);

            // 3. Rastreador Cosmico AAA "Cronicas de ANU" sob o minimapa + Dock Lateral de Pocoes/Itens + Botao de Camera Auto/Livre
            _questTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                _hudCanvas.transform,
                _session,
                font,
                onOpenJournal: () => EnsureGameplayUi()?.ToggleJournal(_session, CurrentCityObjectiveText()),
                onClaimFeedback: msg => ShowToast(msg, 3.6f),
                sceneObjectiveFallbackProvider: CurrentCityObjectiveText);

            _itemsDock = HudSideItemsDock.Build(
                _hudCanvas.transform,
                font,
                _session,
                BuildAureaNexoShortcutHost,
                msg => ShowToast(msg, 3.2f));

            LootFeedOverlay.Ensure();

            // 4. Modais Globais ([I] Inventario, [C] Equipamento, [K] Skills, [J] Missoes, [ESC] Config, [F5] Salvar; Bestiario via menu/UI)
            _gameplayUi = EnsureGameplayUi();
            SuppressLowHpBloodOverlayForTruceMode();

            var shortcutsMenu = _hudCanvas.GetComponentInChildren<HudShortcutsMenu>(true)
                             ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(BuildAureaNexoShortcutHost);

            // 5. Chat Online Global + Radio Cosmica + Drops no Chao (Zona Publica Compartilhada de Aurea-Nexo!)
            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);

                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                    bgm.SetBgmSuspended(false);
                    if (!bgm.IsManualTrackOverrideActive &&
                        (bgm.CurrentBgm == GameBgmTrack.None ||
                         bgm.CurrentBgm == GameBgmTrack.MainMenu ||
                         bgm.CurrentBgm == GameBgmTrack.Login ||
                         string.IsNullOrEmpty(bgm.CurrentEntryId)))
                    {
                        bgm.PlayBgm(GameBgmTrack.AureaNexo);
                    }
                }

                if (_heroActor != null)
                {
                    var dropCtrl = WorldGroundDroppedItemsController.EnsureForScene(gameObject.scene, _session);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) =>
                        {
                            float fy = SampleActiveWalkableFloorY(pos.x, pos.z, out bool walkable);
                            return walkable ? fy : fallbackY;
                        });
                }
            }

            // 6. Sincroniza visual 3D do heroi sempre que equipamento ou lider mudar na Ficha [I]/[C]
            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChangedInCity;
                _session.OnStateChanged += HandleSessionStateChangedInCity;
                var leader = _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
                _lastHeroLeaderId = leader != null ? (leader.UnitId ?? leader.Name ?? "") : "";
            }
        }

        private void SuppressLowHpBloodOverlayForTruceMode()
        {
            var blood = LowHpBloodOverlay.Instance;
            if (blood == null) return;
            if (blood.OverlayCanvas != null && blood.OverlayCanvas.enabled)
                blood.OverlayCanvas.enabled = false;
            if (blood.gameObject.activeSelf)
                blood.gameObject.SetActive(false);
        }

        private void EnforceHeroTruceHolster()
        {
            if (_heroActor == null) return;
            var wepCtrl = _heroActor.GetComponent<CharacterWeaponAttachmentController>();
            if (wepCtrl != null)
            {
                wepCtrl.AllowAutoHolster = false;
                wepCtrl.SetWeaponsHolstered(true);
            }
        }

        private void CleanupUnifiedCityHudSubscriptions()
        {
            if (_session != null)
                _session.OnStateChanged -= HandleSessionStateChangedInCity;
        }

        private GameplayUiRuntime EnsureGameplayUi()
        {
            if (_gameplayUi == null)
                _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);
            SuppressLowHpBloodOverlayForTruceMode();
            return _gameplayUi;
        }

        private bool IsGameplayUiBlockingWorld()
        {
            return _gameplayUi != null && _gameplayUi.IsBlockingWorld();
        }

        private string CurrentCityObjectiveText()
        {
            GameLanguage lang = CityLanguage;
            if (IsInsideInterior)
                return $"{GetActiveMinimapZoneTitle()} - {GetActiveBannerSubtitle(lang)}";
            string district = AureaNexoLocalizationCatalog.GetDistrictName(CurrentDistrict, lang);
            string sub = AureaNexoLocalizationCatalog.GetDistrictSubtitle(CurrentDistrict, lang);
            return $"{district} - {sub}";
        }

        private bool HasCityOverlayModalOpen()
        {
            return _serviceModalOpen
                || UIInputBlocker.IsModalOpen
                || PartyUiInputGate.IsBlocking
                || IsNpcDialogueOpen
                || (_shipEquipModal != null && _shipEquipModal.IsOpen)
                || (_dwarfModal != null && _dwarfModal.IsOpen)
                || (_aureaShopPanel != null && _aureaShopPanel.IsOpen)
                || (_kitchenModal != null && _kitchenModal.IsOpen)
                || (_saveSlotsModal != null && _saveSlotsModal.IsVisibleOrClosing);
        }

        private bool IsAureaShopClosedThisFrame()
        {
            return _aureaShopPanel != null
                && _aureaShopPanel.LastClosedFrame >= 0
                && Time.frameCount <= _aureaShopPanel.LastClosedFrame;
        }

        private GameplayShortcutHost BuildAureaNexoShortcutHost()
        {
            var ui = EnsureGameplayUi();
            if (ui == null) return null;
            var host = ui.BuildHost(
                _session,
                CurrentCityObjectiveText(),
                toggleMap: OpenFastTravelModal,
                quickSave: () => ActivateAndAutoSaveCheckpointVault(openSaveSlotsModal: false),
                cycleMinimap: () => _minimap?.CycleMode(),
                tryCloseLegacy: TryCloseCityServiceModals);
            if (host != null && (HasCityOverlayModalOpen() || (IsAureaShopClosedThisFrame() && GameInputBindings.WasPressed(GameInputAction.Cancel))))
                host.BlocksShortcuts = true;
            return host;
        }

        private bool TryCloseCityServiceModals()
        {
            // Ordem estrita de cima para baixo por sortingOrder:
            // _kitchenModal (9955) -> _aureaShopPanel (9950) -> NPC Dialogue (270)
            // -> _shipEquipModal (266 standalone / 200 no _uiTheme.Root) -> _dwarfModal (200) -> _serviceModalOpen (200).
            if (_kitchenModal != null && _kitchenModal.IsOpen)
            {
                if (!Item3DFullInspectorModal.IsOpenOrClosedThisFrame || Item3DFullInspectorModal.IsAnyOpen)
                    _kitchenModal.RequestClose();
                return true;
            }
            if (_aureaShopPanel != null && _aureaShopPanel.IsOpen)
            {
                _aureaShopPanel.Close();
                return true;
            }
            if (IsNpcDialogueOpen)
            {
                CloseNpcDialogue(triggerFollowup: false);
                return true;
            }
            if (_shipEquipModal != null && _shipEquipModal.IsOpen)
            {
                if (_shipEquipModal.TryDismissEquipAlert()) return true;
                _shipEquipModal.Hide();
                return true;
            }
            if (_dwarfModal != null && _dwarfModal.IsOpen)
            {
                _dwarfModal.Close();
                return true;
            }
            if (_serviceModalOpen)
            {
                CloseServiceModal();
                return true;
            }
            return false;
        }

        private void PollGlobalShortcutsInCity()
        {
            if (IsNpcDialogueOpen || PartyUiInputGate.Has("dialogue") || _npcDialogueClosedFrame == Time.frameCount)
                return;

            var host = BuildAureaNexoShortcutHost();
            if (host == null) return;

            bool cancelPressed = GameInputBindings.WasPressed(GameInputAction.Cancel);
            if (IsAureaShopClosedThisFrame() && cancelPressed)
            {
                host.BlocksShortcuts = true;
                GameplayShortcutRouter.Poll(host);
                return;
            }

            if (HasCityOverlayModalOpen())
            {
                host.BlocksShortcuts = true;
                GameplayShortcutRouter.Poll(host);
                if (!cancelPressed) return;

                if (GlobalChatTutorial.ConsumesCancelNow
                    || DeathRewindNoticeDriver.ConsumesCancelNow
                    || UIInputBlocker.IsModalOpenFor(SpaceDeathModalOverlay.InputGateOwner)
                    || LevelUpPointsTutorial.ConsumesCancelNow
                    || HudShortcutsMenu.TryConsumeCancel()
                    || (_saveSlotsModal != null && _saveSlotsModal.IsVisibleOrClosing))
                {
                    return;
                }

                if (PotionActivationAlertModal.IsAnyOpen)
                {
                    PotionActivationAlertModal.DismissIfOpen();
                    return;
                }

                if (Time.frameCount <= PotionActivationAlertModal.LastDismissedFrame)
                    return;

                TryCloseCityServiceModals();
                return;
            }

            GameplayShortcutRouter.Poll(host);
        }

        private void HandleSessionStateChangedInCity()
        {
            SyncContractsFromSession();
            SuppressLowHpBloodOverlayForTruceMode();
            if (_session == null || _heroActor == null) return;
            var leader = _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            if (leader == null) return;

            string leaderId = leader.UnitId ?? leader.Name ?? "";
            if (!string.Equals(leaderId, _lastHeroLeaderId, StringComparison.OrdinalIgnoreCase))
            {
                _lastHeroLeaderId = leaderId;
                Vector3 prevPos = _heroActor.position;
                float prevYaw = _heroActor.eulerAngles.y;
                float resolvedFloorY;
                if (IsInsideInterior && _activeInteriorSpec != null && _activeInteriorRoom != null)
                {
                    float sampledInteriorY = SampleActiveWalkableFloorY(prevPos.x, prevPos.z, out bool interiorWalkable);
                    resolvedFloorY = interiorWalkable
                        ? sampledInteriorY
                        : _activeInteriorRoom.PocketOrigin.y + _activeInteriorSpec.FloorY;
                }
                else
                {
                    float sampledFloorY = AureaNexoWorldData.SampleWalkableFloorY(prevPos.x, prevPos.z, out bool walkable);
                    resolvedFloorY = walkable ? sampledFloorY : _floorY;
                }
                var replaced = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                    existingPlaceholder: _heroActor.gameObject,
                    fallbackSpawnPos: new Vector3(prevPos.x, resolvedFloorY, prevPos.z),
                    fallbackYawDegrees: prevYaw,
                    session: _session,
                    parent: null,
                    combatStance: false,
                    equipWeapon: false);
                if (replaced != null && replaced.Transform != null)
                {
                    _heroRig = replaced;
                    _heroActor = replaced.Transform;
                    _heroActor.name = "Hero_AureaNexo";
                    _jumpOffsetY = 0f;
                    _jumpVelocityY = 0f;
                    _floorY = resolvedFloorY;
                    _heroActor.position = new Vector3(prevPos.x, _floorY + _heroRig.FootOffsetY, prevPos.z);
                    _heroActor.rotation = Quaternion.Euler(0f, prevYaw, 0f);
                    EnforceHeroTruceHolster();
                    var npcDrivers = FindObjectsByType<AureaNexoStaticNpcLivingDriver>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None);
                    for (int i = 0; i < npcDrivers.Length; i++)
                        npcDrivers[i]?.SetHeroTarget(_heroActor);
                    var dropCtrl = WorldGroundDroppedItemsController.FindForScene(gameObject.scene);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) =>
                        {
                            float fy = SampleActiveWalkableFloorY(pos.x, pos.z, out bool walkable);
                            return walkable ? fy : fallbackY;
                        });
                }
            }

            if (_heroActor != null)
            {
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
                EnforceHeroTruceHolster();
            }
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
            if (_itemsDock != null) _itemsDock.Refresh();
            RefreshServiceModalIfOpen();
        }

        internal void CollectMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
            GameLanguage lang = CityLanguage;
            for (int i = 0; i < _stations.Count; i++)
            {
                var st = _stations[i];
                if (st?.Spec == null) continue;
                switch (st.Spec.StationKind)
                {
                    case AureaNexoStationKind.CheckpointSaveVault:
                        into.Add(new KharDunHudMinimap.Marker
                        {
                            Kind = KharDunHudMinimap.MarkerKind.Checkpoint,
                            WorldX = st.WorldPos.x,
                            WorldZ = st.WorldPos.z,
                            Label = AureaNexoHubRules.GetShortStationTag(st.Spec.StationKind, lang),
                            AlwaysVisible = true
                        });
                        break;
                    case AureaNexoStationKind.ImperialDocksLaunchSpace:
                    case AureaNexoStationKind.ReturnMotherShip:
                        into.Add(new KharDunHudMinimap.Marker
                        {
                            Kind = KharDunHudMinimap.MarkerKind.Exit,
                            WorldX = st.WorldPos.x,
                            WorldZ = st.WorldPos.z,
                            Label = AureaNexoHubRules.GetShortStationTag(st.Spec.StationKind, lang),
                            AlwaysVisible = true
                        });
                        break;
                    case AureaNexoStationKind.AstrolabeFastTravel:
                    case AureaNexoStationKind.ImperialForgeWorkshop:
                    case AureaNexoStationKind.GrandEmporiumShop:
                    case AureaNexoStationKind.PrismaticExchangeMarket:
                    case AureaNexoStationKind.QuantumBankExchange:
                    case AureaNexoStationKind.CosmicApothecary:
                    case AureaNexoStationKind.ImperialTavernKitchen:
                    case AureaNexoStationKind.ClanCitadelHall:
                    case AureaNexoStationKind.ContractsBoard:
                    case AureaNexoStationKind.AstralLyceumCodex:
                        into.Add(new KharDunHudMinimap.Marker
                        {
                            Kind = KharDunHudMinimap.MarkerKind.Base,
                            WorldX = st.WorldPos.x,
                            WorldZ = st.WorldPos.z,
                            Label = ShortStationTag(st.Spec.StationKind, lang),
                            AlwaysVisible = false
                        });
                        break;
                }
            }
        }

        private static string ShortStationTag(AureaNexoStationKind kind, GameLanguage lang)
        {
            return AureaNexoHubRules.GetShortStationTag(kind, lang);
        }

        private void ClearMapWalkTarget()
        {
            _hasMapWalkTarget = false;
            _mapWalkPath.Clear();
            _mapWalkIndex = 0;
            _mapWalkDestX = 0f;
            _mapWalkDestZ = 0f;
            _mapWalkStuckTimer = 0f;
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            if (_isTearingDown || _heroActor == null || IsInsideInterior || _observatoryTempOverviewActive || IsInteriorFadeActive)
                return false;
            if (HasCityOverlayModalOpen())
                return false;
            if (_gameplayUi != null && (_gameplayUi.IsGameplayMenuOpen() || _gameplayUi.IsSettingsOpen()))
                return false;

            var nav = _minimapSource?.Nav;
            if (nav == null)
                return false;

            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav, worldX, worldZ, MapDoubleClickWalkRules.DefaultSnapRadiusCells, out float rx, out float rz))
            {
                return false;
            }

            float destFy = AureaNexoWorldData.SampleWalkableFloorY(rx, rz, out bool destWalkable);
            if (!destWalkable)
                return false;

            float px = rx;
            float pz = rz;
            if (AureaNexoWorldData.ResolveObstaclePushOutXZ(
                    ref px, ref pz, destFy, CharacterBodyConflictRules.HeroBodyRadius))
            {
                float pushedFy = AureaNexoWorldData.SampleWalkableFloorY(px, pz, out bool pushedOk);
                if (pushedOk)
                {
                    rx = px;
                    rz = pz;
                    destFy = pushedFy;
                }
            }

            Vector3 heroPos = _heroActor.position;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x, heroPos.z, rx, rz, MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget();
                return true;
            }

            _mapWalkPath.Clear();
            bool hasPath = nav.FindPathWorld(
                heroPos.x, heroPos.z, rx, rz, _mapWalkPath, MapDoubleClickWalkRules.DefaultSnapRadiusCells)
                && _mapWalkPath.Count > 0;
            if (!hasPath)
            {
                _mapWalkPath.Clear();
                _mapWalkPath.Add(new NavPoint(rx, destFy, rz, 0, 0));
            }
            else
            {
                int lastIdx = _mapWalkPath.Count - 1;
                _mapWalkPath[lastIdx] = new NavPoint(rx, destFy, rz, _mapWalkPath[lastIdx].GridX, _mapWalkPath[lastIdx].GridY);
            }

            _mapWalkIndex = 0;
            float initialSkipRadius = Mathf.Max(MapDoubleClickWalkRules.DefaultArrivalDistanceMeters, nav.TileSize * 0.45f);
            float tileSq = nav.TileSize * nav.TileSize;
            while (_mapWalkIndex < _mapWalkPath.Count - 1)
            {
                var wp = _mapWalkPath[_mapWalkIndex];
                if (MapDoubleClickWalkRules.HasArrivedXZ(heroPos.x, heroPos.z, wp.X, wp.Z, initialSkipRadius))
                {
                    _mapWalkIndex++;
                    continue;
                }
                var nextWp = _mapWalkPath[_mapWalkIndex + 1];
                float segX = nextWp.X - wp.X;
                float segZ = nextWp.Z - wp.Z;
                float toHeroX = heroPos.x - wp.X;
                float toHeroZ = heroPos.z - wp.Z;
                if ((toHeroX * segX + toHeroZ * segZ) > 0f && (toHeroX * toHeroX + toHeroZ * toHeroZ) <= tileSq)
                {
                    _mapWalkIndex++;
                    continue;
                }
                break;
            }

            if (IsCosmicOverviewActive)
                IsCosmicOverviewActive = false;

            _mapWalkDestX = rx;
            _mapWalkDestZ = rz;
            _hasMapWalkTarget = true;
            _mapWalkStuckTimer = 0f;
            return true;
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (!_hasMapWalkTarget || _isTearingDown || _heroActor == null || IsInsideInterior || _observatoryTempOverviewActive)
            {
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
            worldX = _mapWalkDestX;
            worldZ = _mapWalkDestZ;
            return true;
        }
    }
}
