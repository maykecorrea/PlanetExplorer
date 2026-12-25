using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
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
            ? $"CONFEDERADO · {AureaNexoWorldData.GetDistrictDisplayName(_ctrl.CurrentDistrict).ToUpperInvariant()}"
            : "PLANETA CONFEDERADO GALÁCTICO";

        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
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

    public sealed partial class AureaNexoRuntimeController
    {
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private KharDunHudMinimap _minimap;
        private AureaNexoMinimapSceneSource _minimapSource;
        private HudQuestTrackerCard _questTracker;
        private HudSideItemsDock _itemsDock;
        private GameplayUiRuntime _gameplayUi;
        private bool _unifiedHudInitialized;
        private string _lastHeroLeaderId = "";

        private void EnsureUnifiedCityHudAndSystems()
        {
            if (_unifiedHudInitialized || _hudCanvas == null) return;
            _unifiedHudInitialized = true;

            Font font = PartyUiKit.BodyFont ?? _hudFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _hudFont = font;

            // 1. HUD Unificado AAA (Cartão do Herói ANU topo-esquerdo, Vitais HP/MP/EXP + Skills no rodapé + Atalhos)
            _unifiedCompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                              ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            _unifiedCompactHud.Initialize(_hudCanvas.transform, _session, font, showSkillSlots: true);

            // 2. Minimapa Holográfico da Cidade Estelar de 8 Pontas ([N] alternar canto/mapa completo/oculto + Teletransporte Nave-Mãe)
            _minimapSource = new AureaNexoMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, font, _minimapSource);
            _minimap?.SetTeleportToShipHandler(
                ReturnToMotherShip,
                () => true);

            // 3. Rastreador Cósmico AAA "Crônicas de ANU" sob o minimapa + Dock Lateral de Poções/Itens + Botão de Câmera Auto/Livre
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
            LowHpBloodOverlay.Ensure().BindSession(_session);

            // 4. Modais Globais ([I] Inventário, [C] Equipamento, [K] Skills, [B] Bestiário, [J] Missões, [ESC] Config, [F5] Salvar)
            _gameplayUi = EnsureGameplayUi();
            var shortcutsMenu = _hudCanvas.GetComponentInChildren<HudShortcutsMenu>(true)
                             ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(BuildAureaNexoShortcutHost);

            // 5. Chat Online Global + Rádio Cósmica + Drops no Chão (Zona Pública Compartilhada de Áurea-Nexo!)
            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);

                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    bgm.PlayBgm(GameBgmTrack.AureaNexo);
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }

                if (_heroActor != null)
                {
                    var dropCtrl = WorldGroundDroppedItemsController.EnsureForScene(gameObject.scene, _session);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) => AureaNexoWorldData.SampleWalkableFloorY(pos.x, pos.z, out _));
                }
            }

            // 6. Sincroniza visual 3D do herói sempre que equipamento ou líder mudar na Ficha [I]/[C]
            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChangedInCity;
                _session.OnStateChanged += HandleSessionStateChangedInCity;
                var leader = _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
                _lastHeroLeaderId = leader != null ? (leader.UnitId ?? leader.Name ?? "") : "";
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
            return _gameplayUi;
        }

        private bool IsGameplayUiBlockingWorld()
        {
            return _gameplayUi != null && _gameplayUi.IsBlockingWorld();
        }

        private string CurrentCityObjectiveText()
        {
            return $"Planeta Confederado Galáctico · Áurea-Nexo ({AureaNexoWorldData.GetDistrictDisplayName(CurrentDistrict)}): visite os 9 distritos, negocie na Bolsa ou decole nas Docas Imperiais.";
        }

        private GameplayShortcutHost BuildAureaNexoShortcutHost()
        {
            var ui = EnsureGameplayUi();
            if (ui == null) return null;
            return ui.BuildHost(
                _session,
                CurrentCityObjectiveText(),
                toggleMap: OpenFastTravelModal,
                quickSave: () => ActivateAndAutoSaveCheckpointVault(openSaveSlotsModal: false),
                cycleMinimap: () => _minimap?.CycleMode(),
                tryCloseLegacy: TryCloseCityServiceModals);
        }

        private bool TryCloseCityServiceModals()
        {
            if (IsNpcDialogueOpen)
            {
                CloseNpcDialogue(triggerFollowup: false);
                return true;
            }
            if (_serviceModalOpen)
            {
                CloseServiceModal();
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
            if (_kitchenModal != null && _kitchenModal.IsOpen)
            {
                _kitchenModal.Hide();
                return true;
            }
            return false;
        }

        private void PollGlobalShortcutsInCity()
        {
            if (IsNpcDialogueOpen || PartyUiInputGate.Has("dialogue") || _npcDialogueClosedFrame == Time.frameCount)
                return;
            var host = BuildAureaNexoShortcutHost();
            if (host != null)
                GameplayShortcutRouter.Poll(host);
        }

        private void HandleSessionStateChangedInCity()
        {
            SyncContractsFromSession();
            if (_session == null || _heroActor == null) return;
            var leader = _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            if (leader == null) return;

            string leaderId = leader.UnitId ?? leader.Name ?? "";
            if (!string.Equals(leaderId, _lastHeroLeaderId, StringComparison.OrdinalIgnoreCase))
            {
                _lastHeroLeaderId = leaderId;
                Vector3 prevPos = _heroActor.position;
                float prevYaw = _heroActor.eulerAngles.y;
                var replaced = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                    existingPlaceholder: _heroActor.gameObject,
                    fallbackSpawnPos: new Vector3(prevPos.x, _floorY, prevPos.z),
                    fallbackYawDegrees: prevYaw,
                    session: _session,
                    parent: null,
                    combatStance: false,
                    equipWeapon: true);
                if (replaced != null && replaced.Transform != null)
                {
                    _heroRig = replaced;
                    _heroActor = replaced.Transform;
                    _heroActor.name = "Hero_AureaNexo";
                    _heroActor.position = new Vector3(prevPos.x, _floorY + _heroRig.FootOffsetY, prevPos.z);
                    _heroActor.rotation = Quaternion.Euler(0f, prevYaw, 0f);
                    var dropCtrl = WorldGroundDroppedItemsController.FindForScene(gameObject.scene);
                    dropCtrl?.RegisterHeroAnchor(
                        _heroActor,
                        (pos, fallbackY) => AureaNexoWorldData.SampleWalkableFloorY(pos.x, pos.z, out _));
                }
            }

            if (_heroActor != null)
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        internal void CollectMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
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
                            Label = "COFRE",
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
                            Label = st.Spec.StationKind == AureaNexoStationKind.ImperialDocksLaunchSpace ? "DOCAS" : "NAVE",
                            AlwaysVisible = true
                        });
                        break;
                    case AureaNexoStationKind.AstrolabeFastTravel:
                    case AureaNexoStationKind.ImperialForgeWorkshop:
                    case AureaNexoStationKind.GrandEmporiumShop:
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
                            Label = ShortStationTag(st.Spec.StationKind),
                            AlwaysVisible = false
                        });
                        break;
                }
            }
        }

        private static string ShortStationTag(AureaNexoStationKind kind)
        {
            switch (kind)
            {
                case AureaNexoStationKind.AstrolabeFastTravel: return "ÁTRIO";
                case AureaNexoStationKind.ImperialForgeWorkshop: return "FORJA";
                case AureaNexoStationKind.GrandEmporiumShop: return "EMPÓRIO";
                case AureaNexoStationKind.QuantumBankExchange: return "BANCO";
                case AureaNexoStationKind.CosmicApothecary: return "BOTICA";
                case AureaNexoStationKind.ImperialTavernKitchen: return "TAVERNA";
                case AureaNexoStationKind.ClanCitadelHall: return "CLÃS";
                case AureaNexoStationKind.ContractsBoard: return "CONTRATOS";
                case AureaNexoStationKind.AstralLyceumCodex: return "LICEU";
                default: return "";
            }
        }
    }
}
