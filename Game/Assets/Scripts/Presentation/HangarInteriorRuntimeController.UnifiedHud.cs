using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Fonte oficial de minimapa holográfico AAA para o Hangar Espacial 360° (<c>Scene_Hangar_360</c>):
    /// constrói o <see cref="WalkGridNavGraph"/> diretamente da planta analítica (<see cref="HangarInteriorGridData"/>)
    /// e projeta todas as 5 estações [F] (Nave Ativa, Forja Espacial, Mesa Tática, Comporta Norte e Comporta Sul).
    /// </summary>
    internal sealed class HangarMinimapSceneSource : IKharDunMinimapSource, IKharDunMapWalkTargetSource
    {
        private const int GridSize = 40;
        private const float TileMeters = 1.0f;
        private const float StepMeters = 0.5f;
        private const float OriginMeters = -20.0f;

        private readonly HangarInteriorRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public HangarMinimapSceneSource(HangarInteriorRuntimeController ctrl)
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
                    return HangarInteriorGridData.IsPointWalkable(wx, wz, out _, 0.35f);
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    return Mathf.RoundToInt(HangarInteriorGridData.ResolveFloorY(wx, wz) / StepMeters);
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;

        public string ZoneTitle => LocalizationCatalog.T("HANGAR ESPACIAL 360°", "360° SPACE HANGAR");
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.HangarCamera != null
            ? _ctrl.HangarCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 180f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectMinimapMarkers(into);
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            return _ctrl != null && _ctrl.TryNavigateToMapWorldPoint(worldX, worldZ);
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_ctrl != null)
                return _ctrl.TryGetActiveMapWalkDestination(out worldX, out worldZ);
            worldX = 0f;
            worldZ = 0f;
            return false;
        }
    }

    public sealed partial class HangarInteriorRuntimeController
    {
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private KharDunHudMinimap _minimap;
        private HangarMinimapSceneSource _minimapSource;
        private HudQuestTrackerCard _questTracker;
        private HudSideItemsDock _itemsDock;
        private GameplayUiRuntime _gameplayUi;
        private SaveSlotsModalPanel _saveSlotsPanel;
        private GameObject _toastRoot;
        private bool _unifiedHudInitialized;
        private string _lastHeroLeaderId = "";

        private void EnsureUnifiedHangarHudAndSystems()
        {
            if (_unifiedHudInitialized) return;
            _unifiedHudInitialized = true;

            Font font = PartyUiKit.BodyFont ?? _hudFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _hudFont = font;

            if (_hudCanvas == null)
            {
                var canvasGo = new GameObject("Hangar360_HudCanvas");
                canvasGo.transform.SetParent(transform, false);
                _hudCanvas = canvasGo.AddComponent<Canvas>();
                _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _hudCanvas.sortingOrder = 110;
                var scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                canvasGo.AddComponent<GraphicRaycaster>();
            }

            // Toast superior moldurado (oculto em repouso — zero barra fixa ou botões legados no topo)
            _toastText = BuildFramedHangarToast(_hudCanvas.transform, font, out _toastRoot);
            if (_toastRoot != null) _toastRoot.SetActive(false);

            // Prompt flutuante AAA [F] das estações 3D
            _worldPrompt.Ensure(_hudCanvas.transform, font, () => _activePromptClick?.Invoke());

            // 1. HUD Unificado AAA oficial (Cartão do Herói/Grupo topo-esquerdo + Dock de Skills & Poções no rodapé)
            _unifiedCompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                              ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            _unifiedCompactHud.Initialize(_hudCanvas.transform, _session, font, showSkillSlots: true);

            // 2. Minimapa Holográfico AAA do Hangar 360° ([N] alternar canto/expandido/oculto + Saída rápida)
            _minimapSource = new HangarMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, font, _minimapSource);
            _minimap?.SetMapWalkTargetSource(_minimapSource);
            _minimap?.SetTeleportToShipHandler(ExitHangarToReturnScene, () => true);

            // 3. Rastreador "Crônicas de ANU" sob o minimapa + Dock de Poções / Atalhos PAINÉIS / Câmera
            _questTracker = HudQuestTrackerCard.MountBelowMinimapRightRail(
                _hudCanvas.transform,
                _session,
                font,
                onOpenJournal: () => EnsureGameplayUi()?.ToggleJournal(_session, CurrentHangarObjectiveText()),
                onClaimFeedback: msg => ShowToast(msg, 3.6f),
                sceneObjectiveFallbackProvider: CurrentHangarObjectiveText);

            _itemsDock = HudSideItemsDock.Build(
                _hudCanvas.transform,
                font,
                _session,
                BuildHangarShortcutHost,
                msg => ShowToast(msg, 3.2f));

            LootFeedOverlay.Ensure();
            LowHpBloodOverlay.Ensure().BindSession(_session);

            // 4. Modais Globais ([I] Inventário, [C] Ficha/Equip, [K] Skills, [J] Missões, [F5] Salvar, [ESC] Config; Bestiário via menu/UI)
            _gameplayUi = EnsureGameplayUi();
            var shortcutsMenu = _hudCanvas.GetComponentInChildren<HudShortcutsMenu>(true)
                             ?? FindFirstObjectByType<HudShortcutsMenu>();
            shortcutsMenu?.SetHostFactory(BuildHangarShortcutHost);

            // 5. Chat Online Global (idêntico às demais cenas)
            if (Application.isPlaying)
                GlobalOnlineChatOverlay.EnsureActive(_session);

            // 6. Sincroniza visual 3D do herói sempre que equipamento ou líder mudar na Ficha [I]/[C]
            if (_session != null)
            {
                _session.OnStateChanged -= HandleSessionStateChangedInHangar;
                _session.OnStateChanged += HandleSessionStateChangedInHangar;
                var leader = _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
                _lastHeroLeaderId = leader != null ? (leader.UnitId ?? leader.Name ?? "") : "";
            }
        }

        private void CleanupUnifiedHangarHudSubscriptions()
        {
            if (_session != null)
                _session.OnStateChanged -= HandleSessionStateChangedInHangar;
        }

        private void ClearClickMoveTarget()
        {
            _hasClickTarget = false;
            _clickWaypoints.Clear();
            _clickWaypointIndex = 0;
            _pendingInteractSpot = null;
        }

        private bool IsBlockingNonMapModalOpen()
        {
            if (IsShipSelectModalOpen ||
                IsShipEquipmentModalOpen ||
                IsShipForgeModalOpen ||
                IsFleetBuilderModalOpen ||
                IsCosmicStoryModalOpen ||
                (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing) ||
                HudShortcutsMenu.IsAnyBlockingInput)
            {
                return true;
            }

            var ui = _gameplayUi != null ? _gameplayUi : GetComponent<GameplayUiRuntime>();
            if (ui != null && ui.Theme != null)
            {
                if (ui.Theme.IsPanelVisibleOrClosing(ExclusivePanelId.SplitCharacterModal) ||
                    ui.Theme.IsPanelVisibleOrClosing(ExclusivePanelId.BestiaryCodex) ||
                    ui.Theme.IsPanelVisibleOrClosing(ExclusivePanelId.Settings) ||
                    ui.Theme.IsPanelVisibleOrClosing(ExclusivePanelId.Journal))
                {
                    return true;
                }
            }
            return false;
        }

        internal bool TryNavigateToMapWorldPoint(float worldX, float worldZ)
        {
            // Nao bloqueia em MenuOpenState.BigMapOpen: o minimapa chama antes de fechar [M].
            if (_heroActor == null || IsBlockingNonMapModalOpen())
                return false;
            if (float.IsNaN(worldX) || float.IsInfinity(worldX) ||
                float.IsNaN(worldZ) || float.IsInfinity(worldZ))
                return false;
            if (worldX < -HangarInteriorGridData.InteriorHalfWidthMeters ||
                worldX > HangarInteriorGridData.InteriorHalfWidthMeters ||
                worldZ < HangarInteriorGridData.InteriorNorthWallZ ||
                worldZ > HangarInteriorGridData.InteriorSouthWallZ)
                return false;

            WalkGridNavGraph nav = _minimapSource != null ? _minimapSource.Nav : null;
            float resolvedX;
            float resolvedZ;
            float resolvedY;
            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav,
                    worldX,
                    worldZ,
                    MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                    out resolvedX,
                    out resolvedZ))
            {
                if (!HangarInteriorGridData.ResolveNearestWalkable(
                        worldX,
                        worldZ,
                        out resolvedX,
                        out resolvedZ,
                        out resolvedY,
                        HangarInteriorGridData.DefaultAgentRadius,
                        3.0f))
                {
                    return false;
                }
            }
            else if (HangarInteriorGridData.IsPointWalkable(
                         worldX,
                         worldZ,
                         out float directY,
                         HangarInteriorGridData.DefaultAgentRadius))
            {
                resolvedX = worldX;
                resolvedZ = worldZ;
                resolvedY = directY;
            }
            else if (!HangarInteriorGridData.ResolveNearestWalkable(
                         resolvedX,
                         resolvedZ,
                         out resolvedX,
                         out resolvedZ,
                         out resolvedY,
                         HangarInteriorGridData.DefaultAgentRadius,
                         2.0f))
            {
                return false;
            }

            _clickWaypoints.Clear();
            _clickWaypointIndex = 0;

            if (nav != null)
            {
                bool hasPath = nav.FindPathWorld(
                    _heroActor.position.x,
                    _heroActor.position.z,
                    resolvedX,
                    resolvedZ,
                    _clickWaypoints,
                    MapDoubleClickWalkRules.DefaultSnapRadiusCells);

                if (!hasPath)
                {
                    float dx = resolvedX - _heroActor.position.x;
                    float dz = resolvedZ - _heroActor.position.z;
                    if (dx * dx + dz * dz > 2.25f)
                    {
                        _clickWaypoints.Clear();
                        return false;
                    }
                }
                else
                {
                    if (_clickWaypoints.Count > 1 &&
                        MapDoubleClickWalkRules.HasArrivedXZ(
                            _heroActor.position.x,
                            _heroActor.position.z,
                            _clickWaypoints[0].X,
                            _clickWaypoints[0].Z,
                            0.72f) &&
                        HangarInteriorGridData.IsPointWalkable(
                            (_heroActor.position.x + _clickWaypoints[1].X) * 0.5f,
                            (_heroActor.position.z + _clickWaypoints[1].Z) * 0.5f,
                            out _,
                            HangarInteriorGridData.DefaultAgentRadius))
                    {
                        _clickWaypointIndex = 1;
                    }

                    if (_clickWaypoints.Count > 0)
                    {
                        int lastIdx = _clickWaypoints.Count - 1;
                        NavPoint last = _clickWaypoints[lastIdx];
                        float ldx = last.X - resolvedX;
                        float ldz = last.Z - resolvedZ;
                        if (ldx * ldx + ldz * ldz <= nav.TileSize * nav.TileSize &&
                            HangarInteriorGridData.IsPointWalkable(
                                (last.X + resolvedX) * 0.5f,
                                (last.Z + resolvedZ) * 0.5f,
                                out _,
                                HangarInteriorGridData.DefaultAgentRadius))
                        {
                            _clickWaypoints[lastIdx] = new NavPoint(resolvedX, resolvedY, resolvedZ, last.GridX, last.GridY);
                        }
                    }
                }
            }

            _hasClickTarget = true;
            _clickTarget = new Vector3(resolvedX, resolvedY, resolvedZ);
            _pendingInteractSpot = null;
            return true;
        }

        internal bool TryGetActiveMapWalkDestination(out float worldX, out float worldZ)
        {
            if (_hasClickTarget && _heroActor != null)
            {
                worldX = _clickTarget.x;
                worldZ = _clickTarget.z;
                return true;
            }
            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private GameplayUiRuntime EnsureGameplayUi()
        {
            if (_gameplayUi == null)
                _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);
            return _gameplayUi;
        }

        private string CurrentHangarObjectiveText()
        {
            return LocalizationCatalog.T(
                "Hangar Espacial 360°: gerencie sua Nave, forje módulos na Forja Espacial, monte sua Frota ou decole pela Comporta Norte.",
                "360° Space Hangar: manage your Ship, craft modules in the Ship Forge, assemble your Fleet, or launch via the North Airlock.");
        }

        public GameplayShortcutHost BuildHangarShortcutHost()
        {
            var ui = EnsureGameplayUi();
            if (ui == null) return null;
            return ui.BuildHost(
                _session,
                CurrentHangarObjectiveText(),
                toggleMap: () => OpenShipSelectModal(),
                quickSave: OpenHangarSaveSlots,
                cycleMinimap: () => _minimap?.CycleMode(),
                tryCloseLegacy: TryCloseHangarModals);
        }

        private void OpenHangarSaveSlots()
        {
            if (_session == null) return;
            EnsureUiAndModals();
            if (_saveSlotsPanel == null)
            {
                _saveSlotsPanel = GetComponent<SaveSlotsModalPanel>()
                    ?? FindFirstObjectByType<SaveSlotsModalPanel>()
                    ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            }
            _saveSlotsPanel.Open(_session, LocalizationCatalog.T("Hangar Espacial 360°", "360° Space Hangar"));
        }

        private bool TryCloseHangarModals()
        {
            if (IsFleetBuilderModalOpen) { CloseFleetBuilderModal(); return true; }
            if (IsCosmicStoryModalOpen) { CloseCosmicStoryModal(); return true; }
            if (IsShipSelectModalOpen) { CloseShipSelectModal(); return true; }
            if (IsShipForgeModalOpen) { _shipForgeModal.HandleEscape(); return true; }
            if (IsShipEquipmentModalOpen) { CloseShipEquipmentModal(); return true; }
            if (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing)
            {
                _saveSlotsPanel.Close();
                return true;
            }
            return false;
        }

        private void PollGlobalShortcutsInHangar()
        {
            var host = BuildHangarShortcutHost();
            if (host != null)
                GameplayShortcutRouter.Poll(host);
        }

        internal void CollectMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
            for (int i = 0; i < _spots.Count; i++)
            {
                var sp = _spots[i];
                if (sp == null || sp.Def == null) continue;
                KharDunHudMinimap.MarkerKind kind;
                string label;
                switch (sp.Def.Kind)
                {
                    case HangarStationKind.Starfighter:
                        kind = KharDunHudMinimap.MarkerKind.Base;
                        label = LocalizationCatalog.T("NAVE", "SHIP");
                        break;
                    case HangarStationKind.ShipForge:
                        kind = KharDunHudMinimap.MarkerKind.Chest;
                        label = LocalizationCatalog.T("FORJA", "FORGE");
                        break;
                    case HangarStationKind.TacticalDesk:
                        kind = KharDunHudMinimap.MarkerKind.Checkpoint;
                        label = LocalizationCatalog.T("MÓDULOS", "MODULES");
                        break;
                    case HangarStationKind.BlastDoor:
                        kind = KharDunHudMinimap.MarkerKind.Mission;
                        label = LocalizationCatalog.T("DECOLAR", "LAUNCH");
                        break;
                    case HangarStationKind.ExitAirlock:
                        kind = KharDunHudMinimap.MarkerKind.Exit;
                        label = LocalizationCatalog.T("SAIR", "EXIT");
                        break;
                    default:
                        continue;
                }
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = kind,
                    WorldX = sp.WorldPos.x,
                    WorldZ = sp.WorldPos.z,
                    Label = label,
                    AlwaysVisible = true
                });
            }
        }

        private void HandleSessionStateChangedInHangar()
        {
            _questTracker?.Refresh(_session);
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
                    fallbackSpawnPos: new Vector3(prevPos.x, _currentFloorY, prevPos.z),
                    fallbackYawDegrees: prevYaw,
                    session: _session,
                    parent: null,
                    combatStance: false,
                    equipWeapon: true);
                if (replaced != null && replaced.Transform != null)
                {
                    _heroRig = replaced;
                    _heroActor = replaced.Transform;
                    _heroActor.name = "Hangar360_HeroActor";
                    _heroActor.position = new Vector3(prevPos.x, _currentFloorY + _heroRig.FootOffsetY, prevPos.z);
                    _heroActor.rotation = Quaternion.Euler(0f, prevYaw, 0f);
                }
            }
            else
            {
                OnModalUnitEquipmentChanged(leader);
            }
        }

        private static Text BuildFramedHangarToast(Transform parent, Font font, out GameObject rootOut)
        {
            var root = new GameObject("HangarToast", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(680f, 118f);
            HudUiKit.ApplyTopCenterSafeArea(rt, 680f, 118f, -18f);

            var frameGo = new GameObject("Frame", typeof(RectTransform));
            frameGo.transform.SetParent(root.transform, false);
            var frt = (RectTransform)frameGo.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            var raw = frameGo.AddComponent<RawImage>();
            raw.texture = Resources.Load<Texture2D>(HudUiKit.TexBanner);
            raw.color = raw.texture != null ? Color.white : new Color(0.04f, 0.08f, 0.16f, 0.90f);
            raw.raycastTarget = false;

            var txtGo = new GameObject("Label", typeof(RectTransform));
            txtGo.transform.SetParent(frameGo.transform, false);
            var trt = (RectTransform)txtGo.transform;
            trt.anchorMin = new Vector2(0.10f, 0.24f);
            trt.anchorMax = new Vector2(0.90f, 0.76f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            var txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 16;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.52f, 0.96f, 1.00f, 1f);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 12;
            txt.resizeTextMaxSize = 16;
            txt.raycastTarget = false;

            var shadow = txtGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.92f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);

            rootOut = root;
            return txt;
        }
    }
}
