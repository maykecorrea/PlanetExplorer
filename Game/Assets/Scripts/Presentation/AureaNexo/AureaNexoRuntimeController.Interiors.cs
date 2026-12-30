using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;
using UITK = UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.AureaNexo
{
    public sealed partial class AureaNexoRuntimeController
    {
        private const string InteriorModelsRoot = "Models/AureaNexo/Interiors/";
        private const string InteriorManifestPath = "Textures/AureaNexo/aurea_nexo_interiors_materials";
        private const float InteriorFadeTotalSeconds = 0.25f;
        private const float InteriorFadeMidSeconds = 0.125f;
        private const float InteriorWallMargin = 0.65f;
        private const float InteriorMinOrbitPitch = -16f;
        private const float InteriorMaxOrbitPitch = 48f;
        private const float InteriorPortalInteractRadius = 3.0f;
        private const float InteriorConsoleInteractRadius = 4.2f;
        private const float InteriorNpcInteractRadius = 3.8f;

        private enum InteriorStationActionKind
        {
            None = 0,
            ExitToExterior = 1,
            ExitToParentInterior = 2,
            EnterLinkedInterior = 3,
            HostNpc = 4,
            ServiceConsole = 5
        }

        private sealed class InteriorStationBinding
        {
            public InteriorStationActionKind ActionKind;
            public string TargetInteriorId = "";
            public AureaNexoStationKind ServiceKind;
            public string NpcSlotId = "";
            public string PromptPt = "";
            public string PromptEn = "";
            public Vector3 WorldPos;
        }

        private sealed class InteriorRoomInstance
        {
            public AureaNexoInteriorSpec Spec;
            public GameObject RootGo;
            public Vector3 PocketOrigin;
            public readonly List<RuntimeStation> Stations = new List<RuntimeStation>();
            public readonly List<Transform> NpcBodyTransforms = new List<Transform>();
            public readonly List<AureaNexoStaticNpcLivingDriver> NpcDrivers = new List<AureaNexoStaticNpcLivingDriver>();
            public readonly List<Light> RoomLights = new List<Light>();
            public ReflectionProbe WaterReflectionProbe;
            public bool HasWater;
            public bool ReflectionRendered;
        }

        public bool IsInsideInterior => _activeInteriorSpec != null && !_observatoryTempOverviewActive;
        public bool IsObservatoryOverviewActive => _observatoryTempOverviewActive;
        public string ActiveInteriorId => _activeInteriorSpec != null ? _activeInteriorSpec.InteriorId : "";
        public AureaNexoInteriorSpec ActiveInteriorSpec => _activeInteriorSpec;
        public int LoadedInteriorRoomCount => _builtInteriors.Count;
        public bool HasSavedExteriorReturnPose => _hasSavedExteriorReturnPose;

        private GameObject _interiorsHostRoot;
        private readonly Dictionary<string, InteriorRoomInstance> _builtInteriors = new Dictionary<string, InteriorRoomInstance>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<AureaNexoInteractableStation, InteriorStationBinding> _interiorStationBindings = new Dictionary<AureaNexoInteractableStation, InteriorStationBinding>();

        private AureaNexoInteriorSpec _activeInteriorSpec;
        private InteriorRoomInstance _activeInteriorRoom;
        private bool _observatoryTempOverviewActive;

        // Pose externa preservada enquanto o jogador visita qualquer Pocket Room (inclusive sub-sala termas_imperiais!)
        private bool _hasSavedExteriorReturnPose;
        private Vector3 _savedExteriorReturnPos;
        private float _savedExteriorReturnYaw;
        private AureaNexoDistrict _savedExteriorDistrict = AureaNexoDistrict.AtrioDoSoberano;
        private float _savedExteriorOrbitDistance = 9.5f;
        private float _savedExteriorOrbitPitch = 18f;
        private Transform _minimapExteriorAnchor;

        // Snapshot do ambiente exterior (Sol, Fog, Ambient, raízes da cidade)
        private bool _hasSavedExteriorEnvironment;
        private Light _exteriorSunLight;
        private bool _savedSunEnabled = true;
        private float _savedSunIntensity = 2.25f;
        private bool _savedFogEnabled = true;
        private AmbientMode _savedAmbientMode = AmbientMode.Trilight;
        private Color _savedAmbientLight;
        private float _savedAmbientIntensity = 1f;
        private Color _savedAmbientSky;
        private Color _savedAmbientEquator;
        private Color _savedAmbientGround;
        private bool _savedCityBaseActive = true;
        private bool _savedDropInActive = true;
        private bool _savedCosmosBackdropActive = true;

        // Fade veil não-bloqueante de 0.25s (mesmo padrão de MotherShipInteriorRuntimeController)
        private UITK.VisualElement _interiorFadeVeil;
        private float _interiorFadeElapsed = -1f;
        private bool _interiorFadeSwapped;
        private Action _pendingInteriorSwapAction;
        private bool IsInteriorFadeActive => _interiorFadeElapsed >= 0f;

        private sealed class SuppressedEntryPortal
        {
            public AureaNexoInteractableStation Station;
            public float SpawnHorizDist;
            public float InteractRadius;
        }

        private readonly List<SuppressedEntryPortal> _suppressedEntryPortals = new List<SuppressedEntryPortal>(2);
        private readonly List<RuntimeStation> _filteredInteriorStations = new List<RuntimeStation>(8);

        // ==================== API DE ENTRADA / SAIDA / TROCA ====================

        private bool TryEnterInteriorForDoor(RuntimeStation doorStation)
        {
            if (IsInteriorFadeActive) return true;
            if (doorStation?.Spec == null) return false;
            if (!AureaNexoInteriorCatalog.TryGetByEntryDoorSlotId(doorStation.Spec.SlotId, out var spec) || spec == null)
                return false;

            // Safety fallback: se o FBX do interior ainda nao existir em Resources/, abre o servico direto para nunca travar o jogador.
            if (Resources.Load<GameObject>(InteriorModelsRoot + spec.AssetFileName) == null)
            {
                Debug.LogWarning($"[AureaNexo.Interiors] FBX ausente em Resources/{InteriorModelsRoot}{spec.AssetFileName}; usando fallback de servico direto.");
                DispatchStationService(doorStation.Spec.StationKind, doorStation);
                return false;
            }

            CloseServiceModal();
            if (_activeInteriorSpec == null)
                CaptureExteriorReturnPose(doorStation);

            bool instant = !Application.isPlaying;
            QueueInteriorTransition(() => ActivateInteriorRoomImmediate(spec, spawnNearLinkedPortal: false), instant);
            return true;
        }

        public bool TryEnterInteriorById(string interiorId, bool skipFade = false)
        {
            if (IsInteriorFadeActive && !skipFade) return false;
            if (!AureaNexoInteriorCatalog.TryGetById(interiorId, out var spec) || spec == null)
                return false;

            if (Resources.Load<GameObject>(InteriorModelsRoot + spec.AssetFileName) == null)
            {
                Debug.LogWarning($"[AureaNexo.Interiors] FBX ausente em Resources/{InteriorModelsRoot}{spec.AssetFileName}.");
                return false;
            }

            CloseServiceModal();
            if (_activeInteriorSpec == null)
                CaptureExteriorReturnPose(null);

            QueueInteriorTransition(() => ActivateInteriorRoomImmediate(spec, spawnNearLinkedPortal: false), skipFade || !Application.isPlaying);
            return true;
        }

        public bool ExitInteriorToExterior(bool skipFade = false)
        {
            if (IsInteriorFadeActive && !skipFade) return false;
            if (_activeInteriorSpec == null && !_observatoryTempOverviewActive)
                return false;

            CloseServiceModal();
            QueueInteriorTransition(RestoreExteriorImmediate, skipFade || !Application.isPlaying);
            return true;
        }

        private void ReturnToParentInterior(AureaNexoInteriorSpec childSpec)
        {
            if (IsInteriorFadeActive) return;
            if (childSpec == null || string.IsNullOrEmpty(childSpec.ParentInteriorId))
            {
                ExitInteriorToExterior();
                return;
            }
            if (!AureaNexoInteriorCatalog.TryGetById(childSpec.ParentInteriorId, out var parentSpec) || parentSpec == null)
            {
                ExitInteriorToExterior();
                return;
            }

            CloseServiceModal();
            QueueInteriorTransition(() => ActivateInteriorRoomImmediate(parentSpec, spawnNearLinkedPortal: true), !Application.isPlaying);
        }

        private void OpenObservatoryOrbitalPreview()
        {
            if (IsInteriorFadeActive) return;
            if (_activeInteriorSpec == null || _observatoryTempOverviewActive)
            {
                ToggleCosmicOverview();
                return;
            }

            CloseServiceModal();
            QueueInteriorTransition(() =>
            {
                _observatoryTempOverviewActive = true;
                ClearSuppressedEntryPortals();
                if (_activeInteriorRoom != null)
                {
                    ClearInteriorNpcTalking(_activeInteriorRoom);
                    if (_activeInteriorRoom.RootGo != null)
                        _activeInteriorRoom.RootGo.SetActive(false);
                }
                RestoreExteriorRootsAndEnvironment();
                IsCosmicOverviewActive = true;
                _cosmicOverviewBlend = 1f;
                GameLanguage lang = CityLanguage;
                ShowToast(LocalizationCatalog.IsPortuguese(lang)
                    ? "Vista orbital do Observatorio - pressione [V] para voltar ao interior."
                    : "Observatory orbital view - press [V] to return inside.", 4.0f);
            }, !Application.isPlaying);
        }

        private void ReturnFromObservatoryOrbitalPreview()
        {
            if (IsInteriorFadeActive) return;
            if (!_observatoryTempOverviewActive || _activeInteriorSpec == null) return;
            var spec = _activeInteriorSpec;
            QueueInteriorTransition(() =>
            {
                _observatoryTempOverviewActive = false;
                IsCosmicOverviewActive = false;
                _cosmicOverviewBlend = 0f;
                ActivateInteriorRoomImmediate(spec, spawnNearLinkedPortal: false);
            }, !Application.isPlaying);
        }

        private void ForceExitInteriorForTeleport()
        {
            CancelPendingInteriorFade();
            if (_activeInteriorSpec == null && !_observatoryTempOverviewActive) return;
            _observatoryTempOverviewActive = false;
            ClearInteriorNpcTalking(_activeInteriorRoom);
            DeactivateAllInteriorRooms();
            RestoreExteriorRootsAndEnvironment();
            _activeInteriorSpec = null;
            _activeInteriorRoom = null;
            _hasSavedExteriorReturnPose = false;
            _jumpOffsetY = 0f;
            _jumpVelocityY = 0f;
            _nearestStation = null;
            _smartCamDist = float.NaN;
            _smartOccluderFader.RestoreAll();
            RefreshWorldDropsGroundAnchor();
        }

        // ==================== EXECUCAO DA TRANSICAO E FADE 0.25s ====================

        private void QueueInteriorTransition(Action swapAction, bool instant)
        {
            if (swapAction == null) return;
            if (instant)
            {
                CancelPendingInteriorFade();
                swapAction();
                return;
            }

            EnsureInteriorFadeVeil();
            _pendingInteriorSwapAction = swapAction;
            _interiorFadeSwapped = false;
            _interiorFadeElapsed = 0f;
            if (_interiorFadeVeil != null)
            {
                _interiorFadeVeil.style.display = UITK.DisplayStyle.Flex;
                _interiorFadeVeil.style.opacity = 0f;
                _interiorFadeVeil.BringToFront();
            }
            else
            {
                _interiorFadeSwapped = true;
                _interiorFadeElapsed = -1f;
                var act = _pendingInteriorSwapAction;
                _pendingInteriorSwapAction = null;
                act();
            }
        }

        private void CancelPendingInteriorFade()
        {
            _interiorFadeElapsed = -1f;
            _interiorFadeSwapped = false;
            _pendingInteriorSwapAction = null;
            if (_interiorFadeVeil != null)
            {
                _interiorFadeVeil.style.opacity = 0f;
                _interiorFadeVeil.style.display = UITK.DisplayStyle.None;
            }
        }

        private void EnsureInteriorFadeVeil()
        {
            if (_interiorFadeVeil != null && _interiorFadeVeil.parent != null)
                return;
            var theme = EnsureUiTheme();
            if (theme == null || theme.Root == null) return;

            _interiorFadeVeil = new UITK.VisualElement { name = "AureaNexoInteriorFadeVeil" };
            _interiorFadeVeil.pickingMode = UITK.PickingMode.Ignore;
            _interiorFadeVeil.AddToClassList(CosmicThemeApplier.SkipClass);
            _interiorFadeVeil.AddToClassList(SolidTextBackdrop.SkipClass);
            _interiorFadeVeil.style.position = UITK.Position.Absolute;
            _interiorFadeVeil.style.left = 0;
            _interiorFadeVeil.style.right = 0;
            _interiorFadeVeil.style.top = 0;
            _interiorFadeVeil.style.bottom = 0;
            _interiorFadeVeil.style.backgroundColor = new Color(0.015f, 0.025f, 0.065f, 1f);
            _interiorFadeVeil.style.opacity = 0f;
            _interiorFadeVeil.style.display = UITK.DisplayStyle.None;
            theme.Root.Add(_interiorFadeVeil);
        }

        private void UpdateInteriorFade(float dt)
        {
            if (_interiorFadeElapsed < 0f) return;
            _interiorFadeElapsed += Mathf.Max(0f, dt);

            if (!_interiorFadeSwapped && _interiorFadeElapsed >= InteriorFadeMidSeconds)
            {
                _interiorFadeSwapped = true;
                var act = _pendingInteriorSwapAction;
                _pendingInteriorSwapAction = null;
                act?.Invoke();
            }

            if (_interiorFadeVeil == null)
            {
                if (_interiorFadeSwapped)
                    _interiorFadeElapsed = -1f;
                return;
            }

            if (_interiorFadeElapsed >= InteriorFadeTotalSeconds)
            {
                _interiorFadeElapsed = -1f;
                _interiorFadeSwapped = false;
                _interiorFadeVeil.style.opacity = 0f;
                _interiorFadeVeil.style.display = UITK.DisplayStyle.None;
            }
            else if (_interiorFadeElapsed <= InteriorFadeMidSeconds)
            {
                float t = Mathf.Clamp01(_interiorFadeElapsed / InteriorFadeMidSeconds);
                _interiorFadeVeil.style.opacity = Mathf.SmoothStep(0f, 0.94f, t);
            }
            else
            {
                float t = Mathf.Clamp01((_interiorFadeElapsed - InteriorFadeMidSeconds) / (InteriorFadeTotalSeconds - InteriorFadeMidSeconds));
                _interiorFadeVeil.style.opacity = Mathf.SmoothStep(0.94f, 0f, t);
            }
        }

        // ==================== ATIVACAO DE SALA & AMBIENTE ====================

        private void CaptureExteriorReturnPose(RuntimeStation doorStation)
        {
            Vector3 candidate = _heroActor != null
                ? _heroActor.position
                : (doorStation != null ? doorStation.WorldPos : new Vector3(AureaNexoWorldData.DefaultSpawnX, AureaNexoWorldData.DefaultSpawnY, AureaNexoWorldData.DefaultSpawnZ));
            float extY = AureaNexoWorldData.SampleWalkableFloorY(candidate.x, candidate.z, out bool walkable);
            if (!walkable && doorStation != null)
            {
                candidate = doorStation.WorldPos;
                extY = AureaNexoWorldData.SampleWalkableFloorY(candidate.x, candidate.z, out _);
            }
            _savedExteriorReturnPos = new Vector3(candidate.x, extY, candidate.z);
            _savedExteriorReturnYaw = _heroActor != null ? _heroActor.eulerAngles.y : (doorStation?.Spec != null ? doorStation.Spec.YawDegrees : 0f);
            _savedExteriorDistrict = AureaNexoWorldData.ClassifyDistrict(_savedExteriorReturnPos.x, _savedExteriorReturnPos.z);
            _savedExteriorOrbitDistance = OrbitDistanceMeters;
            _savedExteriorOrbitPitch = OrbitPitchDegrees;
            _hasSavedExteriorReturnPose = true;
            UpdateMinimapExteriorAnchor();
        }

        private void UpdateMinimapExteriorAnchor()
        {
            if (_minimapExteriorAnchor == null)
            {
                var go = new GameObject("AureaNexo_MinimapExteriorAnchor");
                go.transform.SetParent(transform, false);
                _minimapExteriorAnchor = go.transform;
            }
            _minimapExteriorAnchor.position = _savedExteriorReturnPos;
            _minimapExteriorAnchor.rotation = Quaternion.Euler(0f, _savedExteriorReturnYaw, 0f);
        }

        private void CaptureExteriorEnvironmentIfNeeded()
        {
            if (_hasSavedExteriorEnvironment) return;
            _hasSavedExteriorEnvironment = true;

            _exteriorSunLight = FindExteriorSunLight();
            if (_exteriorSunLight != null)
            {
                _savedSunEnabled = _exteriorSunLight.enabled;
                _savedSunIntensity = _exteriorSunLight.intensity;
            }
            _savedFogEnabled = RenderSettings.fog;
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientLight = RenderSettings.ambientLight;
            _savedAmbientIntensity = RenderSettings.ambientIntensity;
            _savedAmbientSky = RenderSettings.ambientSkyColor;
            _savedAmbientEquator = RenderSettings.ambientEquatorColor;
            _savedAmbientGround = RenderSettings.ambientGroundColor;

            _savedCityBaseActive = _cityBaseRoot == null || _cityBaseRoot.activeSelf;
            _savedDropInActive = _dropInSlotsRoot == null || _dropInSlotsRoot.activeSelf;
            _savedCosmosBackdropActive = _cosmosBackdropRoot == null || _cosmosBackdropRoot.activeSelf;
        }

        private Light FindExteriorSunLight()
        {
            var named = GameObject.Find("Sun_AureaNexo_Astral");
            if (named != null)
            {
                var l = named.GetComponent<Light>();
                if (l != null) return l;
            }
            var lights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                    return lights[i];
            }
            return null;
        }

        private void ApplyInteriorEnvironment(AureaNexoInteriorSpec spec)
        {
            CaptureExteriorEnvironmentIfNeeded();

            if (_cityBaseRoot != null) _cityBaseRoot.SetActive(false);
            if (_dropInSlotsRoot != null) _dropInSlotsRoot.SetActive(false);
            if (_crowdController != null) _crowdController.SetCrowdVisible(false);
            if (_cosmosBackdropRoot != null) _cosmosBackdropRoot.SetActive(false);
            if (_plazaReflectionProbe != null) _plazaReflectionProbe.enabled = false;

            if (_exteriorSunLight != null)
            {
                float mult = Mathf.Max(0f, spec.SunMultiplier);
                _exteriorSunLight.intensity = _savedSunIntensity * mult;
                _exteriorSunLight.enabled = mult > 0.01f;
            }
            Color baseAmb = new Color(spec.AmbientR, spec.AmbientG, spec.AmbientB, 1f);
            Color keyCol = new Color(spec.KeyLightR, spec.KeyLightG, spec.KeyLightB, 1f);
            float ambScale = Mathf.Max(0.25f, spec.AmbientIntensity);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(baseAmb, keyCol, 0.38f) * (ambScale * 1.15f);
            RenderSettings.ambientEquatorColor = baseAmb * ambScale;
            RenderSettings.ambientGroundColor = Color.Lerp(baseAmb * 0.48f, new Color(0.06f, 0.08f, 0.12f, 1f), 0.35f) * ambScale;
            RenderSettings.ambientIntensity = ambScale;
        }

        private void RestoreExteriorRootsAndEnvironment()
        {
            if (!_hasSavedExteriorEnvironment) return;

            if (_cityBaseRoot != null) _cityBaseRoot.SetActive(_savedCityBaseActive);
            if (_dropInSlotsRoot != null) _dropInSlotsRoot.SetActive(_savedDropInActive);
            if (_crowdController != null) _crowdController.SetCrowdVisible(_savedDropInActive);
            if (_cosmosBackdropRoot != null) _cosmosBackdropRoot.SetActive(_savedCosmosBackdropActive);
            if (_plazaReflectionProbe != null) _plazaReflectionProbe.enabled = true;

            if (_exteriorSunLight != null)
            {
                _exteriorSunLight.intensity = _savedSunIntensity;
                _exteriorSunLight.enabled = _savedSunEnabled;
            }
            RenderSettings.fog = _savedFogEnabled;
            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientLight = _savedAmbientLight;
            RenderSettings.ambientIntensity = _savedAmbientIntensity;
            RenderSettings.ambientSkyColor = _savedAmbientSky;
            RenderSettings.ambientEquatorColor = _savedAmbientEquator;
            RenderSettings.ambientGroundColor = _savedAmbientGround;
        }

        private void DeactivateAllInteriorRooms()
        {
            ClearSuppressedEntryPortals();
            foreach (var kv in _builtInteriors)
            {
                var room = kv.Value;
                if (room == null) continue;
                ClearInteriorNpcTalking(room);
                if (room.RootGo != null && room.RootGo.activeSelf)
                    room.RootGo.SetActive(false);
            }
        }

        private static void ClearInteriorNpcTalking(InteriorRoomInstance room)
        {
            if (room == null) return;
            for (int i = 0; i < room.NpcDrivers.Count; i++)
            {
                var driver = room.NpcDrivers[i];
                if (driver != null)
                    driver.SetTalking(false);
            }
        }

        internal void BindHeroTargetToActiveInteriorRoom()
        {
            BindHeroTargetToInteriorRoom(_activeInteriorRoom);
        }

        private void BindHeroTargetToInteriorRoom(InteriorRoomInstance room)
        {
            if (room == null) return;
            Transform heroTr = _heroActor != null ? _heroActor.transform : null;
            for (int i = 0; i < room.NpcDrivers.Count; i++)
            {
                var driver = room.NpcDrivers[i];
                if (driver != null)
                    driver.SetHeroTarget(heroTr);
            }
        }

        private void ActivateInteriorRoomImmediate(AureaNexoInteriorSpec spec, bool spawnNearLinkedPortal)
        {
            var room = GetOrCreateInteriorRoom(spec);
            if (room == null)
            {
                RestoreExteriorImmediate();
                return;
            }

            _observatoryTempOverviewActive = false;
            IsCosmicOverviewActive = false;
            _cosmicOverviewBlend = 0f;
            _smartOccluderFader.RestoreAll();
            _nearestStation = null;
            _worldPrompt.Hide(1f);

            DeactivateAllInteriorRooms();
            ApplyInteriorEnvironment(spec);

            room.RootGo.SetActive(true);
            _activeInteriorSpec = spec;
            _activeInteriorRoom = room;
            if (Application.isPlaying && room.WaterReflectionProbe != null && !room.ReflectionRendered)
            {
                room.ReflectionRendered = true;
                room.WaterReflectionProbe.RenderProbe();
            }

            // Determina spawn local dentro da Pocket Room
            float spawnLocalX = spec.EntrySpawnX;
            float spawnLocalZ = spec.EntrySpawnZ;
            float spawnLocalY = spec.EntrySpawnY;
            float spawnYaw = spec.EntrySpawnYaw;

            if (spawnNearLinkedPortal && !string.IsNullOrEmpty(spec.LinkedInteriorId))
            {
                float toCenterX = -spec.SecondaryPortalX;
                float toCenterZ = -spec.SecondaryPortalZ;
                float len = Mathf.Sqrt(toCenterX * toCenterX + toCenterZ * toCenterZ);
                if (len > 0.01f)
                {
                    spawnLocalX = spec.SecondaryPortalX + (toCenterX / len) * 2.1f;
                    spawnLocalZ = spec.SecondaryPortalZ + (toCenterZ / len) * 2.1f;
                    spawnYaw = Mathf.Atan2(toCenterX, toCenterZ) * Mathf.Rad2Deg;
                }
                else
                {
                    spawnLocalX = spec.SecondaryPortalX;
                    spawnLocalZ = spec.SecondaryPortalZ + 2.1f;
                }
                spawnLocalY = spec.FloorY;
            }

            AureaNexoInteriorCatalog.ClampInteriorLocal(spec, ref spawnLocalX, ref spawnLocalZ, InteriorWallMargin);
            Vector3 worldSpawn = new Vector3(
                room.PocketOrigin.x + spawnLocalX,
                room.PocketOrigin.y + spawnLocalY,
                room.PocketOrigin.z + spawnLocalZ);

            MoveHeroAndCameraImmediate(worldSpawn, spawnYaw, spec.CameraDefaultDist, Mathf.Clamp(14f, InteriorMinOrbitPitch, InteriorMaxOrbitPitch));
            BindHeroTargetToInteriorRoom(room);
            CaptureEntryPortalsToSuppress(room, worldSpawn);
            RefreshWorldDropsGroundAnchor();
            UpdateDistrictHud();

            LastVisualGuardFailures = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, $"AureaNexo.Interior.{spec.InteriorId}");

            GameLanguage lang = CityLanguage;
            string roomName = LocalizationCatalog.IsPortuguese(lang) ? spec.DisplayNamePt : spec.DisplayNameEn;
            ShowToast(roomName, 3.0f);
        }

        private void RestoreExteriorImmediate()
        {
            _observatoryTempOverviewActive = false;
            IsCosmicOverviewActive = false;
            _cosmicOverviewBlend = 0f;
            _smartOccluderFader.RestoreAll();
            _nearestStation = null;
            _worldPrompt.Hide(1f);

            DeactivateAllInteriorRooms();
            RestoreExteriorRootsAndEnvironment();

            Vector3 retPos = _hasSavedExteriorReturnPose
                ? _savedExteriorReturnPos
                : new Vector3(AureaNexoWorldData.DefaultSpawnX, AureaNexoWorldData.DefaultSpawnY, AureaNexoWorldData.DefaultSpawnZ);
            float retYaw = _hasSavedExteriorReturnPose ? _savedExteriorReturnYaw : 0f;
            float extDist = _hasSavedExteriorReturnPose ? Mathf.Clamp(_savedExteriorOrbitDistance, MinOrbitDistance, MaxOrbitDistance) : OrbitDistanceMeters;
            float extPitch = _hasSavedExteriorReturnPose ? Mathf.Clamp(_savedExteriorOrbitPitch, MinOrbitPitch, MaxOrbitPitch) : OrbitPitchDegrees;

            _activeInteriorSpec = null;
            _activeInteriorRoom = null;
            _hasSavedExteriorReturnPose = false;

            MoveHeroAndCameraImmediate(retPos, retYaw, extDist, extPitch);
            RefreshWorldDropsGroundAnchor();
            UpdateDistrictHud();
            SyncLiveHeroPoseToSession(_session);
        }

        private void MoveHeroAndCameraImmediate(Vector3 floorWorldPos, float yawDegrees, float orbitDist, float orbitPitch)
        {
            _floorY = floorWorldPos.y;
            _jumpOffsetY = 0f;
            _jumpVelocityY = 0f;
            OrbitYawDegrees = yawDegrees;
            OrbitDistanceMeters = orbitDist;
            OrbitPitchDegrees = orbitPitch;
            _smartPitchLiftDeg = 0f;
            _smartYawOffsetDeg = 0f;
            _smartCamDist = float.NaN;

            if (_heroActor != null)
            {
                float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
                _heroActor.position = new Vector3(floorWorldPos.x, _floorY + footOff, floorWorldPos.z);
                _heroActor.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            }
            if (_petController != null)
            {
                _petController.NotifyHeroTeleported();
                UpdatePetCompanion(0f);
            }
        }

        // ==================== CONSTRUCAO LAZY DAS POCKET ROOMS ====================

        private InteriorRoomInstance GetOrCreateInteriorRoom(AureaNexoInteriorSpec spec)
        {
            if (spec == null) return null;
            if (_builtInteriors.TryGetValue(spec.InteriorId, out var existing) && existing?.RootGo != null)
                return existing;

            var prefab = Resources.Load<GameObject>(InteriorModelsRoot + spec.AssetFileName);
            if (prefab == null)
                return null;

            if (_interiorsHostRoot == null)
            {
                _interiorsHostRoot = new GameObject("AureaNexo_InteriorsHostRoot");
                _interiorsHostRoot.transform.SetParent(transform, false);
            }

            Vector3 pocketOrigin = new Vector3(AureaNexoInteriorCatalog.GetPocketOriginX(spec), 0f, 0f);
            var roomGo = new GameObject($"InteriorRoom_{spec.InteriorId}");
            roomGo.transform.SetParent(_interiorsHostRoot.transform, false);
            roomGo.transform.localPosition = pocketOrigin;
            roomGo.transform.localRotation = Quaternion.identity;
            roomGo.SetActive(false);

            var room = new InteriorRoomInstance
            {
                Spec = spec,
                RootGo = roomGo,
                PocketOrigin = pocketOrigin
            };

            // 1) Carrega FBX do interior (FORA de staticBatchBuckets!) e vincula PBR proprio
            var modelInst = Instantiate(prefab, roomGo.transform);
            modelInst.name = spec.AssetFileName;
            modelInst.transform.localPosition = Vector3.zero;
            modelInst.transform.localRotation = Quaternion.identity;
            modelInst.transform.localScale = Vector3.one;

            if (_loader == null)
                _loader = new AureaNexoAssetSlotLoader();
            _loader.ApplyInteriorMaterials(modelInst, spec.AssetFileName, InteriorManifestPath);
            bool hasWater = ConfigureInteriorSubmeshPhysicsAndFlags(modelInst);
            room.HasWater = hasWater;

            // 2) Colisores simples BoxCollider para piso, paredes de limite e teto (Layer 0 -> CameraCollisionRules encosta na parede sem atravessar!)
            BuildInteriorBoundaryColliders(roomGo.transform, spec);

            // 3) Luzes internas tematicas sem custo de shadow map + ReflectionProbe em salas com agua + VFX ambiente
            BuildInteriorLights(room, spec);
            if (hasWater)
                BuildInteriorWaterReflectionProbe(room, spec);
            BuildInteriorAmbientVfx(room, spec);

            // 4) Interagiveis 3D reais (100% compativeis com InteractableVisualGuard)
            BuildInteriorInteractables(room, spec);

            _builtInteriors[spec.InteriorId] = room;
            return room;
        }

        private bool ConfigureInteriorSubmeshPhysicsAndFlags(GameObject modelRoot)
        {
            if (modelRoot == null) return false;
            Transform stopAt = modelRoot.transform;
            bool hasWater = false;

            // Desliga/remove colisores em Backdrop_* e Water_*, e evita MeshColliders frageis em Shell_*/Prop_*
            var existingColliders = modelRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < existingColliders.Length; i++)
            {
                var col = existingColliders[i];
                if (col == null) continue;
                bool isBackdrop = HasAncestorPrefix(col.transform, stopAt, "Backdrop_");
                bool isWater = HasAncestorPrefix(col.transform, stopAt, "Water_");
                if (isBackdrop || isWater || col is MeshCollider)
                {
                    col.enabled = false;
                    SafeDestroy(col);
                }
            }

            var renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (HasAncestorPrefix(r.transform, stopAt, "Backdrop_"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                else if (HasAncestorPrefix(r.transform, stopAt, "Water_"))
                {
                    hasWater = true;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = true;
                    EnsureWaterMaterialSmoothness(r);
                }
            }
            return hasWater;
        }

        private readonly Dictionary<Material, Material> _waterMaterialClones = new Dictionary<Material, Material>();
        private readonly List<Material> _createdWaterMaterials = new List<Material>();

        private void EnsureWaterMaterialSmoothness(Renderer r)
        {
            if (r == null) return;
            var shared = r.sharedMaterials;
            if (shared == null || shared.Length == 0) return;
            bool changed = false;
            Material[] next = null;
            for (int i = 0; i < shared.Length; i++)
            {
                var m = shared[i];
                if (m == null) continue;
                bool needsSmooth = m.HasProperty("_Smoothness") && m.GetFloat("_Smoothness") < 0.90f;
                bool needsGloss = m.HasProperty("_Glossiness") && m.GetFloat("_Glossiness") < 0.90f;
                if (!needsSmooth && !needsGloss) continue;

                if (!_waterMaterialClones.TryGetValue(m, out var clone) || clone == null)
                {
                    clone = new Material(m) { name = m.name + "_WaterRuntime" };
                    if (needsSmooth) clone.SetFloat("_Smoothness", 0.92f);
                    if (needsGloss) clone.SetFloat("_Glossiness", 0.92f);
                    _waterMaterialClones[m] = clone;
                    _createdWaterMaterials.Add(clone);
                }

                if (next == null)
                {
                    next = new Material[shared.Length];
                    Array.Copy(shared, next, shared.Length);
                }
                next[i] = clone;
                changed = true;
            }
            if (changed && next != null)
                r.sharedMaterials = next;
        }

        private static bool HasAncestorPrefix(Transform node, Transform stopAt, string prefix)
        {
            Transform cur = node;
            while (cur != null)
            {
                if (cur.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (cur == stopAt) break;
                cur = cur.parent;
            }
            return false;
        }

        private static void BuildInteriorBoundaryColliders(Transform roomTransform, AureaNexoInteriorSpec spec)
        {
            var boundsGo = new GameObject("InteriorBoundColliders");
            boundsGo.transform.SetParent(roomTransform, false);
            boundsGo.layer = 0;

            float width = Mathf.Max(2f, spec.WalkMaxX - spec.WalkMinX);
            float depth = Mathf.Max(2f, spec.WalkMaxZ - spec.WalkMinZ);
            float height = Mathf.Max(3.2f, spec.CeilingY - spec.FloorY);
            float cx = (spec.WalkMinX + spec.WalkMaxX) * 0.5f;
            float cz = (spec.WalkMinZ + spec.WalkMaxZ) * 0.5f;
            float cy = spec.FloorY + height * 0.5f;
            const float thick = 0.5f;
            const float pad = 0.25f;

            AddInvisibleBox(boundsGo.transform, "InteriorBoundFloor", new Vector3(cx, spec.FloorY - thick * 0.5f, cz), new Vector3(width + 2f, thick, depth + 2f));
            AddInvisibleBox(boundsGo.transform, "InteriorBoundCeiling", new Vector3(cx, spec.CeilingY + thick * 0.5f, cz), new Vector3(width + 2f, thick, depth + 2f));
            AddInvisibleBox(boundsGo.transform, "InteriorBoundWall_N", new Vector3(cx, cy, spec.WalkMaxZ + pad + thick * 0.5f), new Vector3(width + 2f, height + 1f, thick));
            AddInvisibleBox(boundsGo.transform, "InteriorBoundWall_S", new Vector3(cx, cy, spec.WalkMinZ - pad - thick * 0.5f), new Vector3(width + 2f, height + 1f, thick));
            AddInvisibleBox(boundsGo.transform, "InteriorBoundWall_E", new Vector3(spec.WalkMaxX + pad + thick * 0.5f, cy, cz), new Vector3(thick, height + 1f, depth + 2f));
            AddInvisibleBox(boundsGo.transform, "InteriorBoundWall_W", new Vector3(spec.WalkMinX - pad - thick * 0.5f, cy, cz), new Vector3(thick, height + 1f, depth + 2f));
        }

        private static void AddInvisibleBox(Transform parent, string name, Vector3 localCenter, Vector3 size)
        {
            var go = new GameObject(name);
            go.layer = 0;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            var box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = size;
        }

        private static void BuildInteriorLights(InteriorRoomInstance room, AureaNexoInteriorSpec spec)
        {
            var lightsGo = new GameObject("InteriorLights");
            lightsGo.transform.SetParent(room.RootGo.transform, false);

            float cx = (spec.WalkMinX + spec.WalkMaxX) * 0.5f;
            float cz = (spec.WalkMinZ + spec.WalkMaxZ) * 0.5f;
            float mainY = Mathf.Clamp(spec.CeilingY - 1.1f, spec.FloorY + 3.0f, spec.FloorY + 12.0f);
            Color keyColor = new Color(spec.KeyLightR, spec.KeyLightG, spec.KeyLightB);

            var mainLight = CreateRoomPointLight(lightsGo.transform, "InteriorKeyLight_Main",
                new Vector3(cx, mainY, cz), keyColor, Mathf.Max(1.2f, spec.KeyLightIntensity), Mathf.Max(14f, spec.KeyLightRange));
            room.RoomLights.Add(mainLight);

            var fillColor = Color.Lerp(keyColor, new Color(spec.AmbientR, spec.AmbientG, spec.AmbientB), 0.45f);
            var fillLight = CreateRoomPointLight(lightsGo.transform, "InteriorFillLight_Entry",
                new Vector3(spec.EntrySpawnX, Mathf.Clamp(mainY - 0.8f, spec.FloorY + 2.6f, spec.FloorY + 9.0f), spec.EntrySpawnZ),
                fillColor, Mathf.Max(0.8f, spec.KeyLightIntensity * 0.48f), Mathf.Max(12f, spec.KeyLightRange * 0.72f));
            room.RoomLights.Add(fillLight);

            var focalLight = CreateRoomPointLight(lightsGo.transform, "InteriorFillLight_Console",
                new Vector3(spec.ConsolePosX, Mathf.Clamp(spec.FloorY + 3.2f, spec.FloorY + 2.4f, mainY), spec.ConsolePosZ),
                keyColor, Mathf.Max(0.9f, spec.KeyLightIntensity * 0.52f), Mathf.Max(10f, spec.KeyLightRange * 0.60f));
            room.RoomLights.Add(focalLight);

            var npcAccentColor = Color.Lerp(keyColor, Color.white, 0.35f);
            var npcLight = CreateRoomPointLight(lightsGo.transform, "InteriorAccentLight_Npc",
                new Vector3(spec.NpcPosX, Mathf.Clamp(spec.FloorY + 2.9f, spec.FloorY + 2.2f, mainY), spec.NpcPosZ),
                npcAccentColor, Mathf.Max(0.65f, spec.KeyLightIntensity * 0.34f), 10f);
            room.RoomLights.Add(npcLight);
        }

        private static Light CreateRoomPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = color;
            lt.intensity = intensity;
            lt.range = range;
            lt.shadows = LightShadows.None;
            lt.renderMode = LightRenderMode.Auto;
            return lt;
        }

        private static void BuildInteriorWaterReflectionProbe(InteriorRoomInstance room, AureaNexoInteriorSpec spec)
        {
            float width = Mathf.Max(4f, spec.WalkMaxX - spec.WalkMinX);
            float depth = Mathf.Max(4f, spec.WalkMaxZ - spec.WalkMinZ);
            float height = Mathf.Max(3.6f, spec.CeilingY - spec.FloorY);
            float cx = (spec.WalkMinX + spec.WalkMaxX) * 0.5f;
            float cz = (spec.WalkMinZ + spec.WalkMaxZ) * 0.5f;

            var probeGo = new GameObject($"InteriorWaterReflectionProbe_{spec.InteriorId}");
            probeGo.transform.SetParent(room.RootGo.transform, false);
            probeGo.transform.localPosition = new Vector3(cx, spec.FloorY + Mathf.Min(2.4f, height * 0.45f), cz);

            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.size = new Vector3(width + 4f, height + 2f, depth + 4f);
            probe.center = Vector3.zero;
            probe.hdr = true;
            probe.intensity = 0.95f;
            probe.blendDistance = 2f;
            probe.importance = 2;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(spec.AmbientR * 0.6f, spec.AmbientG * 0.6f, spec.AmbientB * 0.6f, 1f);
            probe.farClipPlane = Mathf.Max(width, depth) + 28f;

            room.WaterReflectionProbe = probe;
            room.ReflectionRendered = false;
        }

        private static void BuildInteriorAmbientVfx(InteriorRoomInstance room, AureaNexoInteriorSpec spec)
        {
            if (room?.RootGo == null || spec == null) return;
            float width = Mathf.Max(3f, spec.WalkMaxX - spec.WalkMinX);
            float depth = Mathf.Max(3f, spec.WalkMaxZ - spec.WalkMinZ);
            float cx = (spec.WalkMinX + spec.WalkMaxX) * 0.5f;
            float cz = (spec.WalkMinZ + spec.WalkMaxZ) * 0.5f;

            if (string.Equals(spec.InteriorId, "termas_imperiais", StringComparison.OrdinalIgnoreCase))
            {
                // Vapor suave termal subindo da piscina das Termas Imperiais
                BuildInteriorParticleEmitter(
                    room.RootGo.transform,
                    "VfxInterior_TermasSteam",
                    new Vector3(cx, spec.FloorY + 0.35f, cz),
                    new Vector3(width * 0.72f, 0.45f, depth * 0.68f),
                    maxParticles: 60,
                    rateOverTime: 14f,
                    lifeMin: 3.5f, lifeMax: 6.2f,
                    speedMin: 0.25f, speedMax: 0.55f,
                    sizeMin: 0.95f, sizeMax: 2.15f,
                    colorA: new Color(0.76f, 0.94f, 0.96f, 0.24f),
                    colorB: new Color(0.92f, 0.96f, 1.00f, 0.16f),
                    gravityModifier: -0.02f,
                    noiseStrength: 0.28f,
                    microMode: 0,
                    additive: false);
            }
            else if (string.Equals(spec.InteriorId, "forja_aether", StringComparison.OrdinalIgnoreCase))
            {
                // Brasas dourado-alaranjadas ascendentes da Forja Aether
                BuildInteriorParticleEmitter(
                    room.RootGo.transform,
                    "VfxInterior_ForgeEmbers",
                    new Vector3(spec.ConsolePosX * 0.65f, spec.FloorY + 0.75f, spec.ConsolePosZ * 0.65f),
                    new Vector3(width * 0.62f, 1.1f, depth * 0.55f),
                    maxParticles: 80,
                    rateOverTime: 24f,
                    lifeMin: 1.8f, lifeMax: 3.6f,
                    speedMin: 0.60f, speedMax: 1.60f,
                    sizeMin: 0.05f, sizeMax: 0.13f,
                    colorA: new Color(1.00f, 0.56f, 0.18f, 0.92f),
                    colorB: new Color(1.00f, 0.84f, 0.36f, 0.85f),
                    gravityModifier: -0.06f,
                    noiseStrength: 0.45f,
                    microMode: 1,
                    additive: true);
            }
            else if (string.Equals(spec.InteriorId, "liceu_astral", StringComparison.OrdinalIgnoreCase))
            {
                // Poeira dourada flutuando nos feixes de luz do Liceu Astral
                BuildInteriorParticleEmitter(
                    room.RootGo.transform,
                    "VfxInterior_LyceumGoldenDust",
                    new Vector3(cx, spec.FloorY + 2.8f, cz),
                    new Vector3(width * 0.78f, 3.8f, depth * 0.72f),
                    maxParticles: 70,
                    rateOverTime: 16f,
                    lifeMin: 4.5f, lifeMax: 8.0f,
                    speedMin: 0.04f, speedMax: 0.14f,
                    sizeMin: 0.04f, sizeMax: 0.12f,
                    colorA: new Color(1.00f, 0.88f, 0.48f, 0.52f),
                    colorB: new Color(0.95f, 0.78f, 0.38f, 0.35f),
                    gravityModifier: 0f,
                    noiseStrength: 0.18f,
                    microMode: 0,
                    additive: true);
            }
            else if (string.Equals(spec.InteriorId, "botica_cosmica", StringComparison.OrdinalIgnoreCase))
            {
                // Bolhas ciano-esmeralda suaves subindo ao redor do caldeirão da Botica Cósmica
                BuildInteriorParticleEmitter(
                    room.RootGo.transform,
                    "VfxInterior_ApothecaryBubbles",
                    new Vector3(spec.ConsolePosX * 0.65f, spec.FloorY + 0.95f, spec.ConsolePosZ * 0.65f),
                    new Vector3(width * 0.55f, 0.8f, depth * 0.55f),
                    maxParticles: 55,
                    rateOverTime: 14f,
                    lifeMin: 2.6f, lifeMax: 4.8f,
                    speedMin: 0.18f, speedMax: 0.42f,
                    sizeMin: 0.06f, sizeMax: 0.18f,
                    colorA: new Color(0.34f, 0.96f, 0.88f, 0.48f),
                    colorB: new Color(0.42f, 0.92f, 0.72f, 0.38f),
                    gravityModifier: -0.025f,
                    noiseStrength: 0.24f,
                    microMode: 0,
                    additive: true);
            }
        }

        private static void BuildInteriorParticleEmitter(
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 boxSize,
            int maxParticles,
            float rateOverTime,
            float lifeMin,
            float lifeMax,
            float speedMin,
            float speedMax,
            float sizeMin,
            float sizeMax,
            Color colorA,
            Color colorB,
            float gravityModifier,
            float noiseStrength,
            int microMode,
            bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // Rotaciona shape/eixo de velocidade para emitir para cima (+Y no espaco da sala)
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.gravityModifier = gravityModifier;

            var em = ps.emission;
            em.rateOverTime = rateOverTime;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            // Como o emissor foi rotacionado -90 em X, o eixo Y local do Box vira Z da sala e Z vira Y da sala
            shape.scale = new Vector3(boxSize.x, boxSize.z, boxSize.y);

            var noise = ps.noise;
            noise.enabled = noiseStrength > 0.001f;
            noise.strength = noiseStrength;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.25f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(1f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = additive
                ? (VfxObjectPoolAndLibrary.GetMicroParticleMaterial(microMode)
                    ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true))
                : SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: false);
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
        }

        private void BuildInteriorInteractables(InteriorRoomInstance room, AureaNexoInteriorSpec spec)
        {
            var host = new GameObject("InteriorInteractables");
            host.transform.SetParent(room.RootGo.transform, false);

            float roomHeight = Mathf.Max(3.6f, spec.CeilingY - spec.FloorY);
            float maxArchHeight = Mathf.Clamp(roomHeight - 0.45f, 3.0f, 5.4f);

            // 1) Porta de Saida real 3D (Voltar para Aurea-Nexo ou Voltar para a Taverna Imperial em termas_imperiais)
            bool hasParent = !string.IsNullOrEmpty(spec.ParentInteriorId);
            string exitPt = hasParent ? "Voltar para a Taverna Imperial" : "Voltar para Áurea-Nexo";
            string exitEn = hasParent ? "Return to Imperial Tavern" : "Return to Aurea-Nexo";
            AddInteriorStationProp(
                room,
                host.transform,
                slotId: $"InteriorExit_{spec.InteriorId}",
                modelRelPath: "Architecture/door_cosmic_portal_arch",
                localPos: new Vector3(spec.ExitDoorX, spec.FloorY, spec.ExitDoorZ),
                yawDeg: spec.ExitDoorYaw,
                maxHeightClamp: maxArchHeight,
                attachPortalVfx: true,
                stationKind: AureaNexoStationKind.None,
                interactRadius: InteriorPortalInteractRadius,
                binding: new InteriorStationBinding
                {
                    ActionKind = hasParent ? InteriorStationActionKind.ExitToParentInterior : InteriorStationActionKind.ExitToExterior,
                    TargetInteriorId = spec.ParentInteriorId ?? "",
                    PromptPt = exitPt,
                    PromptEn = exitEn
                },
                fallbackMatKey: "cyan_crystal");

            // 2) NPC Host real (NPCs/<HostNpcAssetFileName>, grounded y = FloorY)
            if (!string.IsNullOrEmpty(spec.HostNpcAssetFileName))
            {
                var extNpcSpec = FindExteriorSpecBySlotId(spec.HostNpcSlotId);
                string npcPt = extNpcSpec != null && !string.IsNullOrWhiteSpace(extNpcSpec.DisplayNamePt)
                    ? extNpcSpec.DisplayNamePt
                    : spec.DisplayNamePt;
                string npcEn = extNpcSpec != null && !string.IsNullOrWhiteSpace(extNpcSpec.DisplayNameEn)
                    ? extNpcSpec.DisplayNameEn
                    : spec.DisplayNameEn;
                var npcRoot = AddInteriorStationProp(
                    room,
                    host.transform,
                    slotId: $"InteriorNpc_{spec.InteriorId}",
                    modelRelPath: $"NPCs/{spec.HostNpcAssetFileName}",
                    localPos: new Vector3(spec.NpcPosX, spec.FloorY, spec.NpcPosZ),
                    yawDeg: spec.NpcYaw,
                    maxHeightClamp: 0f,
                    attachPortalVfx: false,
                    stationKind: extNpcSpec != null ? extNpcSpec.StationKind : AureaNexoStationKind.NpcDialogue,
                    interactRadius: InteriorNpcInteractRadius,
                    binding: new InteriorStationBinding
                    {
                        ActionKind = InteriorStationActionKind.HostNpc,
                        NpcSlotId = spec.HostNpcSlotId ?? "",
                        ServiceKind = extNpcSpec != null ? extNpcSpec.StationKind : AureaNexoStationKind.NpcDialogue,
                        PromptPt = npcPt,
                        PromptEn = npcEn
                    },
                    fallbackMatKey: "gold_trim");
                if (npcRoot != null)
                    room.NpcBodyTransforms.Add(npcRoot.transform);
            }

            // 3) Console / Altar de Servico principal
            if (!string.IsNullOrEmpty(spec.ConsoleAssetPath))
            {
                bool consoleIsPortal = spec.ConsoleAssetPath.IndexOf("door_", StringComparison.OrdinalIgnoreCase) >= 0;
                float maxConsoleH = consoleIsPortal ? maxArchHeight : Mathf.Clamp(roomHeight - 0.7f, 2.4f, 4.0f);
                string cPt = !string.IsNullOrWhiteSpace(spec.ConsolePromptPt)
                    ? spec.ConsolePromptPt
                    : AureaNexoLocalizationCatalog.GetShortStationTag(spec.PrimaryStationKind, GameLanguage.BR);
                string cEn = !string.IsNullOrWhiteSpace(spec.ConsolePromptEn)
                    ? spec.ConsolePromptEn
                    : AureaNexoLocalizationCatalog.GetShortStationTag(spec.PrimaryStationKind, GameLanguage.EN);
                AddInteriorStationProp(
                    room,
                    host.transform,
                    slotId: $"InteriorConsole_{spec.InteriorId}",
                    modelRelPath: spec.ConsoleAssetPath,
                    localPos: new Vector3(spec.ConsolePosX, spec.FloorY, spec.ConsolePosZ),
                    yawDeg: spec.ConsoleYaw,
                    maxHeightClamp: maxConsoleH,
                    attachPortalVfx: consoleIsPortal,
                    stationKind: spec.PrimaryStationKind,
                    interactRadius: consoleIsPortal ? InteriorPortalInteractRadius : InteriorConsoleInteractRadius,
                    binding: new InteriorStationBinding
                    {
                        ActionKind = InteriorStationActionKind.ServiceConsole,
                        ServiceKind = spec.PrimaryStationKind,
                        PromptPt = cPt,
                        PromptEn = cEn
                    },
                    fallbackMatKey: "cyan_crystal");
            }

            // 4) Portal secundario em taverna_gale -> termas_imperiais
            if (!string.IsNullOrEmpty(spec.LinkedInteriorId))
            {
                AddInteriorStationProp(
                    room,
                    host.transform,
                    slotId: $"InteriorLink_{spec.InteriorId}_{spec.LinkedInteriorId}",
                    modelRelPath: "Architecture/door_stained_glass_arch",
                    localPos: new Vector3(spec.SecondaryPortalX, spec.FloorY, spec.SecondaryPortalZ),
                    yawDeg: spec.SecondaryPortalYaw,
                    maxHeightClamp: maxArchHeight,
                    attachPortalVfx: true,
                    stationKind: AureaNexoStationKind.None,
                    interactRadius: InteriorPortalInteractRadius,
                    binding: new InteriorStationBinding
                    {
                        ActionKind = InteriorStationActionKind.EnterLinkedInterior,
                        TargetInteriorId = spec.LinkedInteriorId,
                        PromptPt = "Entrar nas Termas Imperiais",
                        PromptEn = "Enter Imperial Baths"
                    },
                    fallbackMatKey: "stained_glass");
            }

            // 5) Consoles extras das Docas Imperiais (Estaleiro + Nave-Mae) em terminal_docas
            // Launch fica em (-3.6, 8.2) e Almirante Kora em (0.0, 9.6); espelha ReturnMotherShip em (+3.6, 8.2)
            // e posiciona Estaleiro em (-3.6, 4.4) mantendo o corredor central livre e folga >= 3.8m entre estacoes.
            if (spec.HasSecondaryDockConsoles)
            {
                float shipX = spec.ConsolePosX;
                float shipZ = spec.ConsolePosZ - 3.8f;
                AureaNexoInteriorCatalog.ClampInteriorLocal(spec, ref shipX, ref shipZ, 1.35f);
                AddInteriorStationProp(
                    room,
                    host.transform,
                    slotId: "InteriorDock_ShipyardEquipment",
                    modelRelPath: "Tech/tech_quantum_vault_terminal",
                    localPos: new Vector3(shipX, spec.FloorY, shipZ),
                    yawDeg: spec.ConsoleYaw,
                    maxHeightClamp: Mathf.Clamp(roomHeight - 0.8f, 2.2f, 3.6f),
                    attachPortalVfx: false,
                    stationKind: AureaNexoStationKind.ShipyardEquipment,
                    interactRadius: InteriorConsoleInteractRadius,
                    binding: new InteriorStationBinding
                    {
                        ActionKind = InteriorStationActionKind.ServiceConsole,
                        ServiceKind = AureaNexoStationKind.ShipyardEquipment,
                        PromptPt = AureaNexoLocalizationCatalog.GetShortStationTag(AureaNexoStationKind.ShipyardEquipment, GameLanguage.BR),
                        PromptEn = AureaNexoLocalizationCatalog.GetShortStationTag(AureaNexoStationKind.ShipyardEquipment, GameLanguage.EN)
                    },
                    fallbackMatKey: "dock_metal");

                float motherX = Mathf.Abs(spec.ConsolePosX) > 1.5f ? -spec.ConsolePosX : 3.6f;
                float motherZ = spec.ConsolePosZ;
                float motherYaw = Mathf.Repeat(360f - spec.ConsoleYaw, 360f);
                AureaNexoInteriorCatalog.ClampInteriorLocal(spec, ref motherX, ref motherZ, 1.35f);
                AddInteriorStationProp(
                    room,
                    host.transform,
                    slotId: "InteriorDock_ReturnMotherShip",
                    modelRelPath: "Tech/tech_astral_fast_travel_beacon",
                    localPos: new Vector3(motherX, spec.FloorY, motherZ),
                    yawDeg: motherYaw,
                    maxHeightClamp: Mathf.Clamp(roomHeight - 0.8f, 2.4f, 4.0f),
                    attachPortalVfx: false,
                    stationKind: AureaNexoStationKind.ReturnMotherShip,
                    interactRadius: InteriorConsoleInteractRadius,
                    binding: new InteriorStationBinding
                    {
                        ActionKind = InteriorStationActionKind.ServiceConsole,
                        ServiceKind = AureaNexoStationKind.ReturnMotherShip,
                        PromptPt = AureaNexoLocalizationCatalog.GetShortStationTag(AureaNexoStationKind.ReturnMotherShip, GameLanguage.BR),
                        PromptEn = AureaNexoLocalizationCatalog.GetShortStationTag(AureaNexoStationKind.ReturnMotherShip, GameLanguage.EN)
                    },
                    fallbackMatKey: "cyan_crystal");
            }

            // 6) NPCs ambientes extras usando os 5 FBXs ociosos (nao-interagiveis; preserva regra de 14 NPCs no WorldData)
            BuildAmbientInteriorNpcIfMapped(room, host.transform, spec);
        }

        private void BuildAmbientInteriorNpcIfMapped(InteriorRoomInstance room, Transform parent, AureaNexoInteriorSpec spec)
        {
            if (room == null || parent == null || spec == null) return;
            string assetFileName;
            float localX;
            float localZ;
            float yawDeg;
            switch ((spec.InteriorId ?? string.Empty).ToLowerInvariant())
            {
                case "botica_cosmica":
                    assetFileName = "npc_aether_apothecary";
                    localX = 3.4f; localZ = 6.2f; yawDeg = 210f;
                    break;
                case "banco_quantico":
                    assetFileName = "npc_archon_banker";
                    localX = -2.4f; localZ = -1.2f; yawDeg = 135f;
                    break;
                case "camara_contratos":
                    assetFileName = "npc_guild_contractor";
                    localX = 2.3f; localZ = 3.6f; yawDeg = 205f;
                    break;
                case "bolsa_prismatica":
                    assetFileName = "npc_prismatic_broker";
                    localX = 5.4f; localZ = -2.8f; yawDeg = 245f;
                    break;
                case "taverna_gale":
                    assetFileName = "npc_star_tavern_keeper";
                    localX = -3.2f; localZ = -2.0f; yawDeg = 145f;
                    break;
                default:
                    return;
            }

            string resourcePath = $"Models/AureaNexo/NPCs/{assetFileName}";
            var prefab = Resources.Load<GameObject>(resourcePath)
                      ?? Resources.Load<GameObject>($"Models/AureaNexo/{assetFileName}");
            if (prefab == null) return;

            AureaNexoInteriorCatalog.ClampInteriorLocal(spec, ref localX, ref localZ, 0.9f);
            var slotRoot = new GameObject($"AmbientNpc_{assetFileName}");
            slotRoot.transform.SetParent(parent, false);
            slotRoot.transform.localPosition = new Vector3(localX, spec.FloorY, localZ);
            slotRoot.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            var inst = Instantiate(prefab, slotRoot.transform);
            inst.name = assetFileName;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            _loader.ApplyAssetMaterials(inst, assetFileName);
            float fittedHeight = FitAndGroundInteriorProp(inst, slotRoot.transform.position.y, maxHeightClamp: 0f);

            float npcHeight = fittedHeight > 0.25f ? Mathf.Clamp(fittedHeight, 0.8f, 3.5f) : 1.85f;
            var driver = AureaNexoStaticNpcLivingDriver.Attach(slotRoot, assetFileName, yawDeg, npcHeight);
            if (driver != null)
            {
                driver.SetHeroTarget(_heroActor != null ? _heroActor.transform : null);
                room.NpcDrivers.Add(driver);
            }
            room.NpcBodyTransforms.Add(slotRoot.transform);
        }

        private GameObject AddInteriorStationProp(
            InteriorRoomInstance room,
            Transform parent,
            string slotId,
            string modelRelPath,
            Vector3 localPos,
            float yawDeg,
            float maxHeightClamp,
            bool attachPortalVfx,
            AureaNexoStationKind stationKind,
            float interactRadius,
            InteriorStationBinding binding,
            string fallbackMatKey)
        {
            var slotRoot = new GameObject($"Slot_{slotId}");
            slotRoot.transform.SetParent(parent, false);
            slotRoot.transform.localPosition = localPos;
            slotRoot.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            string assetFileName = ExtractBaseAssetName(modelRelPath);
            string resourcePath = $"Models/AureaNexo/{modelRelPath}";
            var prefab = Resources.Load<GameObject>(resourcePath)
                      ?? Resources.Load<GameObject>($"Models/AureaNexo/{assetFileName}");
            float fittedHeight = 1.85f;
            if (prefab != null)
            {
                var inst = Instantiate(prefab, slotRoot.transform);
                inst.name = assetFileName;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                _loader.ApplyAssetMaterials(inst, assetFileName);
                fittedHeight = FitAndGroundInteriorProp(inst, slotRoot.transform.position.y, maxHeightClamp);
                if (assetFileName.IndexOf("door_cosmic_portal_arch", StringComparison.OrdinalIgnoreCase) >= 0)
                    CosmicPortalArchVfx.AttachIfNeeded(inst);
            }
            else
            {
                var fb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                fb.name = $"Fallback_{assetFileName}";
                SafeDestroy(fb.GetComponent<Collider>());
                fb.transform.SetParent(slotRoot.transform, false);
                fb.transform.localPosition = new Vector3(0f, 1.0f, 0f);
                fb.transform.localScale = new Vector3(1.1f, 1.0f, 1.1f);
                var mr = fb.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = _loader.GetOrCreateMasterMaterial(fallbackMatKey);
                fittedHeight = 2.0f;
            }

            if (attachPortalVfx)
                _loader.AttachEntrancePortalVfx(slotRoot);

            bool isNpcProp = binding.ActionKind == InteriorStationActionKind.HostNpc
                || (!string.IsNullOrEmpty(modelRelPath) && modelRelPath.StartsWith("NPCs/", StringComparison.OrdinalIgnoreCase));
            if (isNpcProp)
            {
                string driverKey = !string.IsNullOrWhiteSpace(assetFileName) ? assetFileName : slotId;
                float npcHeight = fittedHeight > 0.25f ? Mathf.Clamp(fittedHeight, 0.8f, 3.5f) : 1.85f;
                var driver = AureaNexoStaticNpcLivingDriver.Attach(slotRoot, driverKey, yawDeg, npcHeight);
                if (driver != null)
                {
                    driver.SetHeroTarget(_heroActor != null ? _heroActor.transform : null);
                    room.NpcDrivers.Add(driver);
                }
            }

            var stationComp = slotRoot.AddComponent<AureaNexoInteractableStation>();
            stationComp.SlotId = slotId;
            stationComp.StationKind = stationKind;
            stationComp.SearchRadiusMeters = Mathf.Max(2.0f, interactRadius * 0.72f);

            Vector3 worldPos = slotRoot.transform.position;
            binding.WorldPos = worldPos;
            _interiorStationBindings[stationComp] = binding;

            var runtimeSpec = new AureaNexoAssetSlotSpec
            {
                SlotId = slotId,
                AssetFileName = assetFileName,
                StationKind = stationKind,
                InteractRadiusMeters = interactRadius,
                DisplayNamePt = binding.PromptPt,
                DisplayNameEn = binding.PromptEn,
                Category = binding.ActionKind == InteriorStationActionKind.HostNpc ? AureaNexoAssetCategory.Npc : AureaNexoAssetCategory.Tech
            };
            room.Stations.Add(new RuntimeStation
            {
                Spec = runtimeSpec,
                WorldPos = worldPos,
                StationComponent = stationComp
            });
            return slotRoot;
        }

        private static float FitAndGroundInteriorProp(GameObject inst, float targetFloorWorldY, float maxHeightClamp)
        {
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return 1.85f;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            if (maxHeightClamp > 0.2f && b.size.y > maxHeightClamp)
            {
                float ratio = Mathf.Clamp(maxHeightClamp / b.size.y, 0.35f, 1.0f);
                inst.transform.localScale *= ratio;
                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            }

            float dy = targetFloorWorldY - b.min.y;
            if (Mathf.Abs(dy) > 0.005f && Mathf.Abs(dy) < 50f)
                inst.transform.position += new Vector3(0f, dy, 0f);
            return b.size.y;
        }

        private AureaNexoAssetSlotSpec FindExteriorSpecBySlotId(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return null;
            string trimmed = slotId.Trim();
            for (int i = 0; i < _stations.Count; i++)
            {
                var s = _stations[i]?.Spec;
                if (s != null && string.Equals(s.SlotId, trimmed, StringComparison.OrdinalIgnoreCase))
                    return s;
            }
            return AureaNexoWorldData.FindNpcSpecBySlotId(trimmed);
        }

        private bool TryFindActiveInteriorNpcWorldPos(string npcSlotId, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (!IsInsideInterior || _activeInteriorRoom == null || string.IsNullOrWhiteSpace(npcSlotId))
                return false;
            string trimmed = npcSlotId.Trim();
            for (int i = 0; i < _activeInteriorRoom.Stations.Count; i++)
            {
                var comp = _activeInteriorRoom.Stations[i]?.StationComponent;
                if (comp == null) continue;
                if (_interiorStationBindings.TryGetValue(comp, out var binding) &&
                    binding != null &&
                    binding.ActionKind == InteriorStationActionKind.HostNpc &&
                    string.Equals(binding.NpcSlotId, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    worldPos = binding.WorldPos;
                    return true;
                }
            }
            return false;
        }

        private static string ExtractBaseAssetName(string relPath)
        {
            if (string.IsNullOrEmpty(relPath)) return "";
            string clean = relPath.Replace('\\', '/').Trim('/');
            int slash = clean.LastIndexOf('/');
            return slash >= 0 ? clean.Substring(slash + 1) : clean;
        }

        // ==================== HOOKS DE RUNTIME (LOCOMOCAO, CAMERA, INTERACAO, HUD) ====================

        private bool TryInteractWithInteriorStation(RuntimeStation st)
        {
            if (st?.StationComponent == null) return false;
            if (!_interiorStationBindings.TryGetValue(st.StationComponent, out var binding) || binding == null)
                return false;

            switch (binding.ActionKind)
            {
                case InteriorStationActionKind.ExitToExterior:
                    ExitInteriorToExterior();
                    return true;
                case InteriorStationActionKind.ExitToParentInterior:
                    ReturnToParentInterior(_activeInteriorSpec);
                    return true;
                case InteriorStationActionKind.EnterLinkedInterior:
                    TryEnterInteriorById(binding.TargetInteriorId);
                    return true;
                case InteriorStationActionKind.HostNpc:
                {
                    var npcDriver = st.StationComponent.GetComponent<AureaNexoStaticNpcLivingDriver>();
                    if (npcDriver != null)
                    {
                        npcDriver.SetHeroTarget(_heroActor != null ? _heroActor.transform : null);
                        npcDriver.TriggerGreetingPulse();
                    }
                    if (!string.IsNullOrEmpty(binding.NpcSlotId) && OpenNpcDialogueBySlotId(binding.NpcSlotId))
                    {
                        if (_heroActor != null)
                        {
                            Vector3 look = binding.WorldPos - _heroActor.position;
                            look.y = 0f;
                            if (look.sqrMagnitude > 0.01f)
                                _heroActor.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
                        }
                        return true;
                    }
                    if (binding.ServiceKind != AureaNexoStationKind.None && binding.ServiceKind != AureaNexoStationKind.NpcDialogue)
                        DispatchStationService(binding.ServiceKind, null);
                    return true;
                }
                case InteriorStationActionKind.ServiceConsole:
                    if (binding.ServiceKind == AureaNexoStationKind.CosmicObservatoryView)
                        OpenObservatoryOrbitalPreview();
                    else
                        DispatchStationService(binding.ServiceKind, null);
                    return true;
                default:
                    return false;
            }
        }

        private void ClearSuppressedEntryPortals()
        {
            _suppressedEntryPortals.Clear();
            _filteredInteriorStations.Clear();
        }

        private void CaptureEntryPortalsToSuppress(InteriorRoomInstance room, Vector3 spawnWorldPos)
        {
            ClearSuppressedEntryPortals();
            if (room == null) return;
            for (int i = 0; i < room.Stations.Count; i++)
            {
                var st = room.Stations[i];
                if (st?.StationComponent == null || st.Spec == null) continue;
                if (!_interiorStationBindings.TryGetValue(st.StationComponent, out var binding) || binding == null)
                    continue;
                if (binding.ActionKind != InteriorStationActionKind.ExitToExterior
                    && binding.ActionKind != InteriorStationActionKind.ExitToParentInterior
                    && binding.ActionKind != InteriorStationActionKind.EnterLinkedInterior)
                    continue;

                float dx = spawnWorldPos.x - st.WorldPos.x;
                float dz = spawnWorldPos.z - st.WorldPos.z;
                float horizDist = Mathf.Sqrt(dx * dx + dz * dz);
                if (horizDist <= st.Spec.InteractRadiusMeters)
                {
                    _suppressedEntryPortals.Add(new SuppressedEntryPortal
                    {
                        Station = st.StationComponent,
                        SpawnHorizDist = horizDist,
                        InteractRadius = st.Spec.InteractRadiusMeters
                    });
                }
            }
        }

        private List<RuntimeStation> GetActiveStationsList()
        {
            if (!IsInsideInterior || _activeInteriorRoom == null)
                return _stations;
            if (_suppressedEntryPortals.Count == 0)
                return _activeInteriorRoom.Stations;

            if (_heroActor != null)
            {
                Vector3 hp = _heroActor.position;
                for (int i = _suppressedEntryPortals.Count - 1; i >= 0; i--)
                {
                    var entry = _suppressedEntryPortals[i];
                    if (entry?.Station == null)
                    {
                        _suppressedEntryPortals.RemoveAt(i);
                        continue;
                    }
                    Vector3 wp = entry.Station.transform.position;
                    float dx = hp.x - wp.x;
                    float dz = hp.z - wp.z;
                    float horizDist = Mathf.Sqrt(dx * dx + dz * dz);
                    // Libera o prompt assim que o jogador sai do raio ou recua em direcao a porta.
                    if (horizDist > entry.InteractRadius + 0.2f || horizDist <= entry.SpawnHorizDist - 0.25f)
                        _suppressedEntryPortals.RemoveAt(i);
                }
            }

            if (_suppressedEntryPortals.Count == 0)
                return _activeInteriorRoom.Stations;

            _filteredInteriorStations.Clear();
            var all = _activeInteriorRoom.Stations;
            for (int i = 0; i < all.Count; i++)
            {
                var st = all[i];
                bool suppressed = false;
                for (int j = 0; j < _suppressedEntryPortals.Count; j++)
                {
                    if (_suppressedEntryPortals[j].Station == st?.StationComponent)
                    {
                        suppressed = true;
                        break;
                    }
                }
                if (!suppressed)
                    _filteredInteriorStations.Add(st);
            }
            return _filteredInteriorStations;
        }

        private List<Transform> GetActiveNpcBodyTransforms()
        {
            if (IsInsideInterior && _activeInteriorRoom != null)
                return _activeInteriorRoom.NpcBodyTransforms;
            if (_crowdController == null || _crowdController.BodyTransforms.Count == 0)
                return _npcBodyTransforms;
            _allExteriorBodyTransforms.Clear();
            _allExteriorBodyTransforms.AddRange(_npcBodyTransforms);
            var crowdBodies = _crowdController.BodyTransforms;
            for (int i = 0; i < crowdBodies.Count; i++)
            {
                if (crowdBodies[i] != null)
                    _allExteriorBodyTransforms.Add(crowdBodies[i]);
            }
            return _allExteriorBodyTransforms;
        }

        private float SampleActiveWalkableFloorY(float worldX, float worldZ, out bool walkable)
        {
            if (IsInsideInterior && _activeInteriorSpec != null && _activeInteriorRoom != null)
            {
                float localX = worldX - _activeInteriorRoom.PocketOrigin.x;
                float localZ = worldZ - _activeInteriorRoom.PocketOrigin.z;
                walkable = AureaNexoInteriorCatalog.SampleInteriorWalkable(_activeInteriorSpec, localX, localZ, out float localFloorY);
                return _activeInteriorRoom.PocketOrigin.y + localFloorY;
            }
            return AureaNexoWorldData.SampleWalkableFloorY(worldX, worldZ, out walkable);
        }

        private void ClampActiveWalkablePosition(float curX, float curZ, float targetX, float targetZ, out float outX, out float outZ, out float floorY)
        {
            if (IsInsideInterior && _activeInteriorSpec != null && _activeInteriorRoom != null)
            {
                float lx = targetX - _activeInteriorRoom.PocketOrigin.x;
                float lz = targetZ - _activeInteriorRoom.PocketOrigin.z;
                AureaNexoInteriorCatalog.ClampInteriorLocal(_activeInteriorSpec, ref lx, ref lz, InteriorWallMargin);
                outX = _activeInteriorRoom.PocketOrigin.x + lx;
                outZ = _activeInteriorRoom.PocketOrigin.z + lz;
                floorY = _activeInteriorRoom.PocketOrigin.y + _activeInteriorSpec.FloorY;
                return;
            }
            AureaNexoWorldData.ClampWalkablePosition(curX, curZ, targetX, targetZ, out outX, out outZ, out floorY);
        }

        private float GetActiveMinOrbitDistance()
        {
            return (IsInsideInterior && _activeInteriorSpec != null) ? Mathf.Max(1.6f, _activeInteriorSpec.CameraMinDist) : MinOrbitDistance;
        }

        private float GetActiveMaxOrbitDistance()
        {
            return (IsInsideInterior && _activeInteriorSpec != null) ? Mathf.Max(GetActiveMinOrbitDistance() + 0.5f, _activeInteriorSpec.CameraMaxDist) : MaxOrbitDistance;
        }

        private float GetActiveMinOrbitPitch()
        {
            return IsInsideInterior ? InteriorMinOrbitPitch : MinOrbitPitch;
        }

        private float GetActiveMaxOrbitPitch()
        {
            return IsInsideInterior ? InteriorMaxOrbitPitch : MaxOrbitPitch;
        }

        private string GetActiveStationPromptTitle(RuntimeStation st)
        {
            if (st?.Spec == null) return "";
            if (IsInsideInterior && st.StationComponent != null && _interiorStationBindings.TryGetValue(st.StationComponent, out var b))
                return LocalizationCatalog.IsPortuguese(CityLanguage) ? b.PromptPt : b.PromptEn;
            return stDisplayTitle(st.Spec);
        }

        private void HandleInteriorToggleOverviewKey()
        {
            if (_observatoryTempOverviewActive)
            {
                ReturnFromObservatoryOrbitalPreview();
                return;
            }
            if (IsInsideInterior)
            {
                if (_activeInteriorSpec != null && _activeInteriorSpec.PrimaryStationKind == AureaNexoStationKind.CosmicObservatoryView)
                {
                    OpenObservatoryOrbitalPreview();
                    return;
                }
                GameLanguage lang = CityLanguage;
                ShowToast(LocalizationCatalog.IsPortuguese(lang)
                    ? "Vista orbital [V] disponivel apenas no exterior ou pelo telescopio do Observatorio."
                    : "Orbital overview [V] is available outdoors or from the Observatory telescope.", 2.6f);
                return;
            }
            ToggleCosmicOverview();
        }

        private void RefreshWorldDropsGroundAnchor()
        {
            if (!Application.isPlaying || _heroActor == null) return;
            var dropCtrl = WorldGroundDroppedItemsController.FindForScene(gameObject.scene);
            dropCtrl?.RegisterHeroAnchor(
                _heroActor,
                (pos, fallbackY) => SampleActiveWalkableFloorY(pos.x, pos.z, out _));
        }

        internal Transform GetMinimapAnchorTransform()
        {
            if ((IsInsideInterior || _observatoryTempOverviewActive) && _hasSavedExteriorReturnPose)
            {
                UpdateMinimapExteriorAnchor();
                return _minimapExteriorAnchor;
            }
            return _heroActor;
        }

        internal string GetActiveMinimapZoneTitle()
        {
            GameLanguage lang = CityLanguage;
            if ((IsInsideInterior || _observatoryTempOverviewActive) && _activeInteriorSpec != null)
            {
                string banner = LocalizationCatalog.IsPortuguese(lang)
                    ? _activeInteriorSpec.DistrictBannerPt
                    : _activeInteriorSpec.DistrictBannerEn;
                return banner.ToUpperInvariant();
            }
            return AureaNexoLocalizationCatalog.GetDistrictName(CurrentDistrict, lang).ToUpperInvariant();
        }

        private string GetActiveBannerSubtitle(GameLanguage lang)
        {
            if ((IsInsideInterior || _observatoryTempOverviewActive) && _activeInteriorSpec != null)
            {
                string roomTitle = LocalizationCatalog.IsPortuguese(lang)
                    ? _activeInteriorSpec.DisplayNamePt
                    : _activeInteriorSpec.DisplayNameEn;
                return roomTitle;
            }
            return AureaNexoLocalizationCatalog.GetDistrictBannerSubtitle(lang);
        }

        private void CleanupInteriorsOnDestroy()
        {
            CancelPendingInteriorFade();
            if (_activeInteriorSpec != null || _observatoryTempOverviewActive)
            {
                RestoreExteriorRootsAndEnvironment();
                _activeInteriorSpec = null;
                _activeInteriorRoom = null;
                _observatoryTempOverviewActive = false;
            }
            if (_interiorFadeVeil != null)
            {
                _interiorFadeVeil.RemoveFromHierarchy();
                _interiorFadeVeil = null;
            }
            for (int i = 0; i < _createdWaterMaterials.Count; i++)
            {
                if (_createdWaterMaterials[i] != null)
                    SafeDestroy(_createdWaterMaterials[i]);
            }
            _createdWaterMaterials.Clear();
            _waterMaterialClones.Clear();
            ClearSuppressedEntryPortals();
            _interiorStationBindings.Clear();
            _builtInteriors.Clear();
        }
    }
}
