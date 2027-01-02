using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.MarDeNevoa
{
    /// <summary>
    /// Controlador Runtime da <b>9a Fase — Capitulo IX: Mar de Nevoa Omega</b> (<c>Scene_MarDeNevoa.unity</c>):
    /// - Zonas 09a-09d com zonas periodicas de raio/EMP na tempestade ionica;
    /// - Enigma do Sextante da Mare Gravitacional (<see cref="MarDeNevoaSextantEnigma"/>);
    /// - Recrutamento de <b>Darian Locke</b> (<c>corsario_estelar</c>, <c>wpn_leg_corsario</c>);
    /// - Dilema dos 180 Refugiados (Atalho / Horda Brutal real / Terceira Via);
    /// - Chefe <c>nevoa_imperial_dreadnought_captain</c> + Reliquia <c>relic_sextante_vivo</c>;
    /// - Ao retornar a Nave-Mae apos concluir, seta <c>PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act10Id</c>.
    /// </summary>
    public sealed partial class MarDeNevoaRuntimeController : MonoBehaviour
    {
        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 20f;
        public float OrbitDistanceMeters = 10.6f;

        public MarDeNevoaZoneId CurrentZone { get; private set; } = MarDeNevoaZoneId.Zone09a_ProaMareSemMapa;
        public Transform HeroTransform => _heroActor;
        public Transform DarianTransform => _darianFollowActor;
        public MarDeNevoaProgress Progress => _progress;
        public MarDeNevoaBuiltWorld BuiltWorld => _world;

        private GameSession _session;
        private CombatUnitState _heroUnit;
        private MarDeNevoaProgress _progress;
        private MarDeNevoaBuiltWorld _world;
        private readonly MarDeNevoaSextantEnigma _sextantEnigma = new MarDeNevoaSextantEnigma();

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private float _jumpVelY;
        private bool _grounded = true;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        private bool _hasMoveTarget;
        private Vector3 _moveTargetPos;

        private const float MapWalkIntermediateWaypointRadiusMeters = 1.6f;
        private const float MapWalkStuckTimeoutSeconds = 1.25f;
        private const float MapWalkStuckProgressMinMeters = 0.2f;
        private readonly List<NavPoint> _mapWalkNavScratch = new List<NavPoint>(64);
        private readonly List<Vector3> _mapWalkPath = new List<Vector3>(64);
        private int _mapWalkIndex;
        private bool _hasMapWalkPath;
        private float _mapWalkDestX;
        private float _mapWalkDestZ;
        private Vector3 _expectedMapWalkTarget;
        private Vector3 _mapWalkProgressAnchor;
        private float _mapWalkStuckTimer;

        private Transform _darianFollowActor;
        private float _darianCooldown;

        private MarDeNevoaInteractableStation _nearestStation;
        private HabitatLoreShrineStation _nearestShrine;
        private WorldLootDrop3D _nearestLootDrop;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private Action<WorldLootDrop3D> _onPickLootDrop;
        private bool _narrativeModalOpen;
        private PartyDialogueBoxPanel _unifiedDialogueModal;
        private Text _zoneBannerText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;
        private float _empHazardTick;
        private bool _isRewindingDeath;

        private Canvas _hudCanvas;
        private Font _hudFont;
        private SaveSlotsModalPanel _saveSlotsModal;

        private bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;

        private bool IsUiBlockingMovement =>
            _narrativeModalOpen
            || _isRewindingDeath
            || IsGameplayUiBlockingWorld()
            || (_saveSlotsModal != null && _saveSlotsModal.IsOpen)
            || UIInputBlocker.IsModalOpen;

        private void Awake()
        {
            HeroMoveSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec;
            if (MainCamera == null) MainCamera = Camera.main;
            if (MainCamera == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                MainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            MainCamera.farClipPlane = Mathf.Max(6400f, PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters);
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.backgroundColor = new Color(0.05f, 0.12f, 0.18f, 1f);
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_world != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(9090);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;

            _progress = MarDeNevoaProgress.FromSaveString(_session.MarDeNevoaProgressSerialized);
            SyncEnigmaFromProgress();

            _session.CurrentSaveSceneName = MarDeNevoaIds.SceneName;
            _session.CurrentSaveLocationLabel = "Mar de Nevoa Omega — 09a Proa";
            _session.NotifyWorldPlanetVisited(MarDeNevoaIds.SectorId);

            if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                _heroUnit = _session.PlayerSquad[0];
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
                if (_heroUnit.CurrentHp <= 0) _heroUnit.CurrentHp = _heroUnit.MaxHp;
            }

            _world = new MarDeNevoaWorldBuilder().Build(transform);
            SpawnHeroAtStartOrSavedPose();
            SpawnAllMarDeNevoaEnemies();
            InitializePlanetaryMonsters();
            ApplySavedWorldVisualState();

            _world.HabitatDirector?.Initialize(
                _session,
                MarDeNevoaIds.SectorId,
                MarDeNevoaWorldData.GetPlanetaryHabitats(),
                MarDeNevoaWorldData.GetLoreShrines(),
                () => _heroActor != null ? _heroActor.position : Vector3.zero,
                (msg, sec) => ShowToast(msg, sec),
                IsEnglish,
                _world.ShrinesHost,
                (x, z) => MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out _));

            BuildOverlayHud();
            EnsureUnifiedMarDeNevoaHudAndSystems();

            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    MarDeNevoaIds.SectorId,
                    "Mar de Nevoa Omega · 09a Proa",
                    MarDeNevoaIds.SceneName,
                    out _);
            }
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "MarDeNevoa");

            if (!_progress.IntroSeen && Application.isPlaying)
            {
                _progress.IntroSeen = true;
                PersistProgress();
                ShowToast(LocalizationCatalog.T(
                    "✦ Mar de Nevoa Omega (Cap. IX)! Fale com Darian Locke [F] na proa da fragata.",
                    "✦ Omega Mist Sea (Ch. IX)! Speak with Darian Locke [F] on the bow deck."), 4.6f);
            }
        }

        private const string GravitySextantEnigmaFlagId = "mar_nevoa_gravity_sextant_enigma";

        private void SyncEnigmaFromProgress()
        {
            if (_progress == null) return;
            bool flagSolved = _session != null && _session.IsPhaseEnigmaSolved(GravitySextantEnigmaFlagId);
            if (flagSolved && !_progress.GravitySextantSolved)
            {
                _progress.CurrentAlphaAligned = true;
                _progress.CurrentBetaAligned = true;
                _progress.CurrentGammaAligned = true;
                _progress.ConvoyMaskedByEclipse = true;
            }
            else if (_progress.GravitySextantSolved && _session != null && !flagSolved)
            {
                _session.MarkPhaseEnigmaSolved(GravitySextantEnigmaFlagId);
            }
            if (_progress.CurrentAlphaAligned) _sextantEnigma.AlignCurrent(0);
            if (_progress.CurrentBetaAligned) _sextantEnigma.AlignCurrent(1);
            if (_progress.CurrentGammaAligned) _sextantEnigma.AlignCurrent(2);
            if (_progress.ConvoyMaskedByEclipse) _sextantEnigma.TryActivateEclipseMask(out _);
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(_heroActor.position.x, _heroActor.position.z, _heroActor.eulerAngles.y, MarDeNevoaIds.SceneName);
            targetSession.CurrentSaveLocationLabel = $"Mar de Nevoa · {MarDeNevoaWorldData.GetZoneDisplayName(CurrentZone)}";
            if (_progress != null) targetSession.SaveMarDeNevoaProgress(_progress.ToSaveString());
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[2];

        private void OnDisable()
        {
            ClearMoveAndMapWalkPath();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("mar_nevoa_modal", false);
            HideLegacyTargetAndOverheadUi();
            HidePlanetaryOverlay();
        }

        private void OnDestroy()
        {
            ClearMoveAndMapWalkPath();
            _smartOccluderFader.RestoreAll();
            DisposePlanetaryMonsters();
            _combatService?.Dispose();
            CleanupUnifiedMarDeNevoaHudSubscriptions();
            if (_world != null)
            {
                var disposed = new HashSet<Material>();
                for (int i = 0; i < _world.StormZones.Count; i++)
                {
                    var sv = _world.StormZones[i];
                    if (sv == null) continue;
                    if (sv.RingMaterial != null && disposed.Add(sv.RingMaterial))
                        Destroy(sv.RingMaterial);
                    if (sv.BoltMaterial != null && disposed.Add(sv.BoltMaterial))
                        Destroy(sv.BoltMaterial);
                }
            }
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("mar_nevoa_modal", false);
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        private void Update()
        {
            if (_world == null || _heroActor == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            TickIonicStormHazards(dt);
            TickToast(dt);
            PollGlobalShortcutsInMarDeNevoa();

            bool hideTargetUi = MenuOpenState.BigMapOpen || MenuOpenState.IsAnyFullMenuOpen;
            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput();
                TickHeroLocomotion(dt);
                TickDarianCompanion(dt);
                TickCombatAndEnemies(dt);
                TickPlanetaryMonsters(dt, uiBlocked: hideTargetUi);
                TickInteractionProximity(dt);
            }
            else
            {
                if (_isRewindingDeath)
                    ClearMoveAndMapWalkPath();
                TickPlanetaryMonsters(dt, uiBlocked: true);
                HideLegacyTargetAndOverheadUi();
                _worldPrompt.Hide(dt);
                var kb = Keyboard.current;
                if (_narrativeModalOpen && kb != null && kb.escapeKey.wasPressedThisFrame)
                    CloseNarrativeModal();
            }

            UpdateCameraTransform();
            UpdateZoneBanner();
        }

        private void SpawnHeroAtStartOrSavedPose()
        {
            float sx = MarDeNevoaWorldData.DefaultSpawnX;
            float sz = MarDeNevoaWorldData.DefaultSpawnZ;
            float syaw = 0f;

            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                if (string.Equals(_session.CurrentSaveSceneName, MarDeNevoaIds.SceneName, StringComparison.OrdinalIgnoreCase))
                {
                    MarDeNevoaWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool ok);
                    if (ok) { sx = _session.HeroWorldX; sz = _session.HeroWorldZ; syaw = _session.HeroYawDegrees; }
                }
            }

            _floorY = MarDeNevoaWorldData.SampleWalkableFloorY(sx, sz, out _);
            Vector3 spawnPos = new Vector3(sx, _floorY, sz);
            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawnPos, syaw, _session, null, true, true);
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_MarDeNevoa";
                _heroActor.position = new Vector3(sx, _floorY + _heroRig.FootOffsetY, sz);
                _heroActor.rotation = Quaternion.Euler(0f, syaw, 0f);
                if (_heroUnit != null) HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, _heroUnit, _session?.Avatar);
            }
            else
            {
                var fb = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_MarDeNevoa";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }
            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_MarDeNevoa");
        }

        private void ApplySavedWorldVisualState()
        {
            if (_world == null || _progress == null) return;
            UpdateSextantBeacon(MarDeNevoaInteractKind.SextantCurrentAlpha, _progress.CurrentAlphaAligned);
            UpdateSextantBeacon(MarDeNevoaInteractKind.SextantCurrentBeta, _progress.CurrentBetaAligned);
            UpdateSextantBeacon(MarDeNevoaInteractKind.SextantCurrentGamma, _progress.CurrentGammaAligned);
            UpdateSextantBeacon(MarDeNevoaInteractKind.EclipseMaskConsole, _progress.ConvoyMaskedByEclipse);

            if (_world.EclipseShieldDome != null)
                _world.EclipseShieldDome.SetActive(_progress.ConvoyMaskedByEclipse);

            foreach (var cp in _world.Checkpoints)
                if (cp.Value != null) cp.Value.SetActivated(_progress.ActivatedCheckpoints.Contains(cp.Key), instant: true);

            foreach (var ch in _world.ChestRoots)
                if (ch.Value != null && _progress.OpenedChests.Contains(ch.Key)) ch.Value.SetActive(false);

            if (_world.LivingSextantAltarRoot != null)
                _world.LivingSextantAltarRoot.SetActive(_progress.DreadnoughtBossDefeated && !_progress.LivingSextantClaimed);

            if (_progress.DarianRecruited) ActivateDarianInField();
        }

        private void UpdateSextantBeacon(MarDeNevoaInteractKind kind, bool active)
        {
            if (_world == null || !_world.SextantBeacons.TryGetValue(kind, out var mr) || mr == null || mr.sharedMaterial == null) return;
            Color col = active ? new Color(1.00f, 0.86f, 0.28f) : new Color(0.28f, 0.76f, 1.00f);
            if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", col);
            if (mr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                mr.sharedMaterial.EnableKeyword("_EMISSION");
                mr.sharedMaterial.SetColor("_EmissionColor", col * 2.8f);
            }
        }

        private void ActivateDarianInField()
        {
            if (_world?.DarianNpcRoot != null) _world.DarianNpcRoot.SetActive(false);
            if (_darianFollowActor != null) return;
            var prefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_09_DarianLocke");
            if (prefab == null) return;
            var go = Instantiate(prefab);
            go.name = "Companion_DarianLocke";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            go.transform.position = _heroActor != null ? _heroActor.position + new Vector3(2.4f, 0f, -1.8f) : Vector3.zero;
            _darianFollowActor = go.transform;
        }

        private void TickIonicStormHazards(float dt)
        {
            if (_world == null) return;
            float t = Time.time;

            if (_world.StormFollowVfxRig != null && _heroActor != null)
            {
                _world.StormFollowVfxRig.position = new Vector3(_heroActor.position.x, _floorY, _heroActor.position.z);
            }

            if (_world.StormKeyLight != null)
            {
                float sheetPhase = Mathf.Repeat(t, 9.4f);
                float sheetGlint = 0f;
                if (sheetPhase > 8.85f && sheetPhase < 9.08f)
                    sheetGlint = 0.36f * Mathf.Sin(((sheetPhase - 8.85f) / 0.23f) * Mathf.PI);
                else if (sheetPhase > 9.14f && sheetPhase < 9.28f)
                    sheetGlint = 0.20f * Mathf.Sin(((sheetPhase - 9.14f) / 0.14f) * Mathf.PI);
                _world.StormKeyLight.intensity = _world.BaseStormKeyIntensity + sheetGlint;
            }

            for (int i = 0; i < _world.StormZones.Count; i++)
            {
                var sv = _world.StormZones[i];
                int state = sv.Zone.EvaluateState(t);
                float baseRadius = Mathf.Max(1f, sv.Zone.Radius);
                if (state == 0)
                {
                    if (sv.BoltColumn != null) sv.BoltColumn.SetActive(false);
                    if (sv.StrikeLight != null) sv.StrikeLight.intensity = 0f;
                    if (sv.RingRenderer != null)
                        sv.RingRenderer.transform.localScale = new Vector3(baseRadius, 1f, baseRadius);
                    if (sv.RingMaterial != null)
                    {
                        if (sv.UsesEnergyFresnel)
                        {
                            sv.RingMaterial.SetColor("_Color", new Color(0.18f, 0.56f, 0.82f, 0.24f));
                            sv.RingMaterial.SetColor("_RimColor", new Color(0.32f, 0.78f, 1.00f, 0.45f));
                            sv.RingMaterial.SetFloat("_Alpha", 0.28f);
                            sv.RingMaterial.SetFloat("_EmissionPower", 0.90f);
                        }
                        else
                        {
                            if (sv.RingMaterial.HasProperty("_BaseColor"))
                                sv.RingMaterial.SetColor("_BaseColor", new Color(0.16f, 0.44f, 0.66f, 0.18f));
                            if (sv.RingMaterial.HasProperty("_EmissionColor"))
                                sv.RingMaterial.SetColor("_EmissionColor", new Color(0.10f, 0.36f, 0.56f) * 0.5f);
                        }
                    }
                }
                else if (state == 1)
                {
                    if (sv.BoltColumn != null) sv.BoltColumn.SetActive(false);
                    float pulse = 0.70f + 0.30f * Mathf.Sin(t * 16f);
                    float breath = 1f + 0.025f * Mathf.Sin(t * 12f);
                    if (sv.StrikeLight != null) sv.StrikeLight.intensity = 1.8f * pulse;
                    if (sv.RingRenderer != null)
                        sv.RingRenderer.transform.localScale = new Vector3(baseRadius * breath, 1f, baseRadius * breath);
                    if (sv.RingMaterial != null)
                    {
                        if (sv.UsesEnergyFresnel)
                        {
                            sv.RingMaterial.SetColor("_Color", new Color(0.30f, 0.88f, 1.00f, 0.62f));
                            sv.RingMaterial.SetColor("_RimColor", new Color(1.00f, 0.96f, 0.72f, 1.00f));
                            sv.RingMaterial.SetFloat("_Alpha", 0.50f + 0.38f * pulse);
                            sv.RingMaterial.SetFloat("_EmissionPower", 1.80f + 1.50f * pulse);
                        }
                        else
                        {
                            if (sv.RingMaterial.HasProperty("_BaseColor"))
                                sv.RingMaterial.SetColor("_BaseColor", new Color(0.32f, 0.88f, 1.00f, 0.32f));
                            if (sv.RingMaterial.HasProperty("_EmissionColor"))
                                sv.RingMaterial.SetColor("_EmissionColor", new Color(0.28f, 0.86f, 1.00f) * (1.8f * pulse));
                        }
                    }
                }
                else
                {
                    if (sv.BoltColumn != null)
                    {
                        sv.BoltColumn.SetActive(true);
                        float jitterYaw = Mathf.Repeat(t * 260f + i * 73f, 360f);
                        sv.BoltColumn.transform.localRotation = Quaternion.Euler(0f, jitterYaw, 0f);
                    }
                    float flash = 0.80f + 0.20f * Mathf.Sin(t * 52f + i * 2.1f);
                    if (sv.StrikeLight != null) sv.StrikeLight.intensity = 8.5f * flash;
                    if (sv.RingRenderer != null)
                        sv.RingRenderer.transform.localScale = new Vector3(baseRadius * 1.04f, 1f, baseRadius * 1.04f);
                    if (sv.RingMaterial != null)
                    {
                        if (sv.UsesEnergyFresnel)
                        {
                            sv.RingMaterial.SetColor("_Color", new Color(0.84f, 0.97f, 1.00f, 0.90f));
                            sv.RingMaterial.SetColor("_RimColor", new Color(1.00f, 1.00f, 1.00f, 1.00f));
                            sv.RingMaterial.SetFloat("_Alpha", 0.92f);
                            sv.RingMaterial.SetFloat("_EmissionPower", 4.20f * flash);
                        }
                        else
                        {
                            if (sv.RingMaterial.HasProperty("_BaseColor"))
                                sv.RingMaterial.SetColor("_BaseColor", new Color(0.92f, 0.98f, 1.00f, 0.38f));
                            if (sv.RingMaterial.HasProperty("_EmissionColor"))
                                sv.RingMaterial.SetColor("_EmissionColor", new Color(0.68f, 0.94f, 1.00f) * (3.6f * flash));
                        }
                    }
                }
            }

            if (_heroActor == null || IsUiBlockingMovement) return;
            _empHazardTick -= dt;
            if (_empHazardTick <= 0f)
            {
                if (MarDeNevoaWorldData.IsPointInActiveIonicStrike(_heroActor.position.x, _heroActor.position.z, t, out _))
                {
                    _empHazardTick = 0.95f;
                    int empDmg = Mathf.Max(35, _heroUnit != null ? _heroUnit.MaxHp / 14 : 60);
                    ApplyDamageToHero(empDmg, "RAIO IONICO EMP", DamagePopupKind.Lightning);
                }
            }
        }

        private void TickCameraOrbitInput()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var kb = Keyboard.current;
            bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
            if (mouse.rightButton.isPressed || (ctrl && (_orbitDragging || !UIInputBlocker.IsWorldPointerBlocked)))
            {
                Vector2 pos = mouse.position.ReadValue();
                if (_orbitDragging)
                {
                    Vector2 delta = pos - _lastPointer;
                    OrbitYawDegrees += delta.x * 0.24f;
                    OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - delta.y * 0.18f, 8f, 62f);
                }
                _orbitDragging = true;
                _lastPointer = pos;
            }
            else _orbitDragging = false;

            if (!KharDunHudMinimap.PointerCapturesScroll && !UIInputBlocker.IsWorldPointerBlocked)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - scroll * 0.012f, 5.5f, 20f);
            }
        }

        private Transform[] RefreshMarDeNevoaIgnore()
        {
            _heroIgnoreScratch[0] = _heroActor;
            _heroIgnoreScratch[1] = _darianFollowActor;
            return _heroIgnoreScratch;
        }

        private bool TryStepMarDeNevoaCandidate(Vector3 cur, float candX, float candZ, out float nextY)
        {
            nextY = MarDeNevoaWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            if (!ok || Mathf.Abs(nextY - _floorY) > 2.8f) return false;
            float sweepY = Mathf.Abs(nextY - _floorY) <= 0.75f ? nextY : _floorY;
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(cur.x, _floorY, cur.z),
                    new Vector3(candX, nextY, candZ),
                    sweepY,
                    CharacterCollisionSweep.DefaultRadius,
                    CharacterCollisionSweep.DefaultHeight,
                    0.75f,
                    RefreshMarDeNevoaIgnore()))
                return false;
            return true;
        }

        internal bool TryNavigateToMapWorldPoint(float worldX, float worldZ)
        {
            // Do not reject on MenuOpenState.BigMapOpen: the map is open when double-clicked.
            if (_world == null || _heroActor == null || _isRewindingDeath || (_heroUnit != null && _heroUnit.CurrentHp <= 0))
                return false;
            if (_narrativeModalOpen || (_saveSlotsModal != null && _saveSlotsModal.IsOpen) || UIInputBlocker.IsModalOpen)
                return false;

            WalkGridNavGraph nav = _minimapSource != null ? _minimapSource.Nav : null;
            if (nav == null)
                return false;

            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav,
                    worldX,
                    worldZ,
                    MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                    out float resolvedX,
                    out float resolvedZ))
            {
                return false;
            }

            Vector3 cur = _heroActor.position;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    cur.x,
                    cur.z,
                    resolvedX,
                    resolvedZ,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                if (_combatService != null)
                {
                    _combatService.CancelJackpotChase();
                    _combatService.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                }
                ClearMoveAndMapWalkPath();
                return true;
            }

            float goalY = MarDeNevoaWorldData.SampleWalkableFloorY(resolvedX, resolvedZ, out bool goalFloorOk);
            if (!goalFloorOk)
                goalY = _floorY;

            _mapWalkPath.Clear();
            _mapWalkNavScratch.Clear();
            if (nav.FindPathWorld(
                    cur.x,
                    cur.z,
                    resolvedX,
                    resolvedZ,
                    _mapWalkNavScratch,
                    MapDoubleClickWalkRules.DefaultSnapRadiusCells)
                && _mapWalkNavScratch.Count > 0)
            {
                int startIdx = _mapWalkNavScratch.Count > 1 ? 1 : 0;
                for (int i = startIdx; i < _mapWalkNavScratch.Count; i++)
                {
                    NavPoint pt = _mapWalkNavScratch[i];
                    float wpY = MarDeNevoaWorldData.SampleWalkableFloorY(pt.X, pt.Z, out bool wpOk);
                    _mapWalkPath.Add(new Vector3(pt.X, wpOk ? wpY : pt.Y, pt.Z));
                }
            }

            if (_mapWalkPath.Count == 0)
            {
                _mapWalkPath.Add(new Vector3(resolvedX, goalY, resolvedZ));
            }
            else
            {
                int lastIdx = _mapWalkPath.Count - 1;
                Vector3 last = _mapWalkPath[lastIdx];
                float dx = last.x - resolvedX;
                float dz = last.z - resolvedZ;
                if (dx * dx + dz * dz > 0.01f)
                    _mapWalkPath.Add(new Vector3(resolvedX, goalY, resolvedZ));
                else
                    _mapWalkPath[lastIdx] = new Vector3(resolvedX, goalY, resolvedZ);
            }

            if (_combatService != null)
            {
                _combatService.CancelJackpotChase();
                _combatService.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
            }

            _mapWalkIndex = 0;
            _mapWalkDestX = resolvedX;
            _mapWalkDestZ = resolvedZ;
            _hasMapWalkPath = true;
            _mapWalkProgressAnchor = cur;
            _mapWalkStuckTimer = 0f;
            _moveTargetPos = _mapWalkPath[0];
            _expectedMapWalkTarget = _moveTargetPos;
            _hasMoveTarget = true;
            return true;
        }

        internal bool TryGetActiveMapWalkDestination(out float worldX, out float worldZ)
        {
            if (_isRewindingDeath)
            {
                ClearMoveAndMapWalkPath();
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
            if (!_hasMapWalkPath || !_hasMoveTarget || _heroActor == null)
            {
                if (_hasMapWalkPath)
                    ClearMapWalkPath();
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
            if ((_moveTargetPos - _expectedMapWalkTarget).sqrMagnitude > 0.0001f)
            {
                ClearMapWalkPath();
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    _heroActor.position.x,
                    _heroActor.position.z,
                    _mapWalkDestX,
                    _mapWalkDestZ,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMoveAndMapWalkPath();
                worldX = 0f;
                worldZ = 0f;
                return false;
            }
            worldX = _mapWalkDestX;
            worldZ = _mapWalkDestZ;
            return true;
        }

        private void ClearMapWalkPath()
        {
            _mapWalkPath.Clear();
            _mapWalkNavScratch.Clear();
            _mapWalkIndex = 0;
            _hasMapWalkPath = false;
            _mapWalkDestX = 0f;
            _mapWalkDestZ = 0f;
            _expectedMapWalkTarget = Vector3.zero;
            _mapWalkProgressAnchor = Vector3.zero;
            _mapWalkStuckTimer = 0f;
        }

        private void ClearMoveAndMapWalkPath()
        {
            ClearMapWalkPath();
            _hasMoveTarget = false;
        }

        private bool AdvanceAndSampleMapWalkWish(Vector3 curPos, float dt, out Vector3 wish, out float remainingToFinalDist)
        {
            wish = Vector3.zero;
            remainingToFinalDist = float.MaxValue;
            if (!_hasMapWalkPath || _mapWalkPath.Count == 0)
                return false;

            while (_mapWalkIndex < _mapWalkPath.Count - 1)
            {
                Vector3 wp = _mapWalkPath[_mapWalkIndex];
                if (!MapDoubleClickWalkRules.HasArrivedXZ(curPos.x, curPos.z, wp.x, wp.z, MapWalkIntermediateWaypointRadiusMeters))
                    break;
                _mapWalkIndex++;
            }

            bool isFinal = _mapWalkIndex >= _mapWalkPath.Count - 1;
            Vector3 target = isFinal ? _mapWalkPath[_mapWalkPath.Count - 1] : _mapWalkPath[_mapWalkIndex];
            _moveTargetPos = target;
            _expectedMapWalkTarget = target;
            _hasMoveTarget = true;

            if (isFinal && MapDoubleClickWalkRules.HasArrivedXZ(
                    curPos.x,
                    curPos.z,
                    _mapWalkDestX,
                    _mapWalkDestZ,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                return false;
            }

            Vector3 progress = curPos - _mapWalkProgressAnchor;
            progress.y = 0f;
            if (progress.sqrMagnitude >= MapWalkStuckProgressMinMeters * MapWalkStuckProgressMinMeters)
            {
                _mapWalkProgressAnchor = curPos;
                _mapWalkStuckTimer = 0f;
            }
            else
            {
                _mapWalkStuckTimer += dt;
                if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                    return false;
            }

            Vector3 to = target - curPos;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist <= 0.0001f)
                return false;
            if (isFinal)
                remainingToFinalDist = dist;
            wish = to / dist;
            return true;
        }

        private void TickHeroLocomotion(float dt)
        {
            if (_hasMapWalkPath && (!_hasMoveTarget || (_moveTargetPos - _expectedMapWalkTarget).sqrMagnitude > 0.0001f))
                ClearMapWalkPath();

            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !UIInputBlocker.IsWorldPointerBlocked)
            {
                bool checkClickOverride = _hasMapWalkPath;
                var prevEnemy = checkClickOverride ? _selectedEnemy : null;
                var prevPlanetary = checkClickOverride ? _selectedPlanetaryEnemy : null;
                string prevDb = checkClickOverride ? _selectedDriveBossId : "";
                string prevDm = checkClickOverride ? _selectedDriveMonsterId : "";
                bool prevAutoAttack = checkClickOverride && AutoAttackToggleState.Enabled;

                HandleWorldLeftClick(mouse.position.ReadValue());

                if (checkClickOverride)
                {
                    bool targetChanged = _selectedEnemy != prevEnemy
                        || _selectedPlanetaryEnemy != prevPlanetary
                        || !string.Equals(_selectedDriveBossId, prevDb, StringComparison.Ordinal)
                        || !string.Equals(_selectedDriveMonsterId, prevDm, StringComparison.Ordinal);
                    if ((!prevAutoAttack && AutoAttackToggleState.Enabled) || (AutoAttackToggleState.Enabled && targetChanged))
                        ClearMoveAndMapWalkPath();
                    else if (!_hasMoveTarget || (_moveTargetPos - _expectedMapWalkTarget).sqrMagnitude > 0.0001f)
                        ClearMapWalkPath();
                }
            }

            Vector3 wish = Vector3.zero;
            float remainingToFinalDist = float.MaxValue;
            if (move.sqrMagnitude > 0.01f)
            {
                ClearMoveAndMapWalkPath();
                wish = (Quaternion.Euler(0f, OrbitYawDegrees, 0f) * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMoveTarget)
            {
                if (_hasMapWalkPath)
                {
                    if (!AdvanceAndSampleMapWalkWish(_heroActor.position, dt, out wish, out remainingToFinalDist))
                        ClearMoveAndMapWalkPath();
                }
                else
                {
                    Vector3 to = _moveTargetPos - _heroActor.position; to.y = 0f;
                    if (to.magnitude > 0.9f) wish = to.normalized;
                    else _hasMoveTarget = false;
                }
            }

            float habSpeed = _world?.HabitatDirector != null ? _world.HabitatDirector.CurrentMoveSpeedMultiplier : 1f;
            bool isMounted = _session != null && _session.IsMounted && _session.ActiveMountSpeedMetersPerSec > 0.01f;
            bool isFlying = isMounted && _session.ActiveMountMode == MountTravelMode.Flight;
            float speed = isMounted
                ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(false, false, sprint, habSpeed, 1f, _session.ActiveMountSpeedMetersPerSec)
                : HeroMoveSpeed * habSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f);
            Vector3 cur = _heroActor.position;
            MarDeNevoaWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
            if (!isFlying && !curOk)
            {
                if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                        cur,
                        (Vector3 p, out float gy) =>
                        {
                            gy = MarDeNevoaWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                            return ok && !CharacterCollisionSweep.IsBlockedAt(p, gy, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight, 0.75f, RefreshMarDeNevoaIgnore());
                        },
                        out Vector3 snapped, out float snappedY, 16f))
                {
                    cur.x = snapped.x; cur.z = snapped.z; _floorY = snappedY;
                }
            }
            if (wish.sqrMagnitude > 0.001f)
            {
                float stepLen = speed * dt;
                if (_hasMapWalkPath && remainingToFinalDist < stepLen)
                    stepLen = remainingToFinalDist;
                float dx = wish.x * stepLen;
                float dz = wish.z * stepLen;
                if (isFlying)
                {
                    float maxExtent = MarDeNevoaWorldData.HalfExtentMeters;
                    float candX = Mathf.Clamp(cur.x + dx, -maxExtent, maxExtent);
                    float candZ = Mathf.Clamp(cur.z + dz, -maxExtent, maxExtent);
                    float flyFloorY = MarDeNevoaWorldData.SampleWalkableFloorY(candX, candZ, out bool flyOk);
                    cur.x = candX;
                    cur.z = candZ;
                    if (flyOk) _floorY = Mathf.Lerp(_floorY, flyFloorY, 1f - Mathf.Exp(-8f * dt));
                }
                else if (TryStepMarDeNevoaCandidate(cur, cur.x + dx, cur.z + dz, out float nextY))
                { cur.x += dx; cur.z += dz; _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepMarDeNevoaCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepMarDeNevoaCandidate(cur, cur.x, cur.z + dz, out float yZ))
                { cur.z += dz; _floorY = yZ; }
                else
                {
                    for (int a = 0; a < MoveSlideAnglesDeg.Length; a++)
                    {
                        float rad = MoveSlideAnglesDeg[a] * Mathf.Deg2Rad;
                        float cos = Mathf.Cos(rad);
                        float sin = Mathf.Sin(rad);
                        float scale = Mathf.Max(0.45f, cos) * stepLen;
                        float rx = cur.x + (wish.x * cos - wish.z * sin) * scale;
                        float rz = cur.z + (wish.x * sin + wish.z * cos) * scale;
                        if (TryStepMarDeNevoaCandidate(cur, rx, rz, out float ry))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wish, Vector3.up), 1f - Mathf.Exp(-12f * dt));
            }

            if (!isMounted && _grounded && !keysBlocked && DesktopInputRouter.WasJumpPressed())
            {
                _jumpVelY = 6.8f; _grounded = false;
            }
            if (!_grounded)
            {
                _jumpVelY -= 19.5f * dt;
                cur.y += _jumpVelY * dt;
                float g = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
                if (cur.y <= g) { cur.y = g; _jumpVelY = 0f; _grounded = true; }
            }
            else cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);

            _heroActor.position = cur;
            if (_hasMapWalkPath && MapDoubleClickWalkRules.HasArrivedXZ(
                    cur.x,
                    cur.z,
                    _mapWalkDestX,
                    _mapWalkDestZ,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMoveAndMapWalkPath();
            }
            if (!isMounted)
            {
                var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
                animCtrl?.SetExplorationLocomotion(wish.sqrMagnitude > 0.01f ? (sprint ? 1.0f : 0.65f) : 0f, sprint, _floorY, dt);
            }
        }

        private void TickDarianCompanion(float dt)
        {
            if (_darianFollowActor == null || _heroActor == null) return;
            Vector3 desired = _heroActor.position - _heroActor.forward * 2.5f + _heroActor.right * 2.0f;
            float gy = MarDeNevoaWorldData.SampleWalkableFloorY(desired.x, desired.z, out bool ok);
            desired.y = ok ? gy : _floorY;
            Vector3 d = desired - _darianFollowActor.position; d.y = 0f;
            if (d.magnitude > 1.4f)
            {
                Vector3 next = _darianFollowActor.position + d.normalized * Mathf.Min(d.magnitude, HeroMoveSpeed * 1.18f * dt);
                float ny = MarDeNevoaWorldData.SampleWalkableFloorY(next.x, next.z, out bool okS);
                if (okS) _darianFollowActor.position = new Vector3(next.x, ny, next.z);
                _darianFollowActor.rotation = Quaternion.Slerp(_darianFollowActor.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), 10f * dt);
            }

            _darianCooldown -= dt;
            if (_darianCooldown <= 0f)
            {
                int dmg = Mathf.Max(100, (_heroUnit != null ? _heroUnit.EffectiveAtk : 260) * 65 / 100);
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && Vector3.Distance(_darianFollowActor.position, _selectedEnemy.Root.position) <= 22f)
                {
                    _darianCooldown = CombatTuning.PlayerAdjustedSeconds(2.8f);
                    DealDamageToEnemy(_selectedEnemy, dmg, false, "DARIAN · DISPARO CORSARIO", ElementType.Lightning);
                }
                else if (TryFireCompanionAtPlanetaryTarget(_darianFollowActor, 22f, dmg, "DARIAN · DISPARO CORSARIO"))
                {
                    _darianCooldown = CombatTuning.PlayerAdjustedSeconds(2.8f);
                }
            }
        }

        private void TickInteractionProximity(float dt)
        {
            _nearestStation = null;
            _nearestShrine = null;
            _nearestLootDrop = null;
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && _heroActor != null)
                _nearestLootDrop = lootMgr.FindNearestCollectible(_heroActor.position, 4.2f);

            float best = float.MaxValue;
            if (_nearestLootDrop == null && _world != null && _heroActor != null)
            {
                for (int i = 0; i < _world.Interactables.Count; i++)
                {
                    var st = _world.Interactables[i];
                    if (st == null || !st.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(_heroActor.position, st.transform.position);
                    if (d <= st.SearchRadiusMeters && d < best) { best = d; _nearestStation = st; }
                }
                if (_nearestStation == null && _world.HabitatDirector != null)
                    _nearestShrine = _world.HabitatDirector.FindNearestShrine(_heroActor.position, 5.2f);
            }

            if (_nearestLootDrop != null && lootMgr != null && _heroActor != null)
            {
                if (_onPickLootDrop == null) _onPickLootDrop = CollectLootDrop;
                lootMgr.ConfigureLateralLootPrompt(
                    _worldPrompt,
                    _nearestLootDrop,
                    _heroActor.position,
                    4.2f,
                    GameSettingsManager.CurrentLanguage,
                    _onPickLootDrop);
            }
            else if (_nearestStation != null)
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                _worldPrompt.Tick(MainCamera, _nearestStation.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(IsEnglish ? _nearestStation.DisplayNameEn : _nearestStation.DisplayNamePt, false), true, dt);
            }
            else if (_nearestShrine != null)
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                _worldPrompt.Tick(MainCamera, _nearestShrine.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(_nearestShrine.GetTitle(IsEnglish), false), true, dt);
            }
            else
            {
                _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
                _worldPrompt.Hide(dt);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame && !UIInputBlocker.AreGameplayKeysBlocked) ExecuteCurrentInteract();
        }

        private void ExecuteCurrentInteract()
        {
            if (_nearestLootDrop != null)
            {
                CollectLootDrop(_nearestLootDrop);
                return;
            }
            if (_nearestStation != null) HandleStation(_nearestStation);
            else if (_nearestShrine != null) _world?.HabitatDirector?.TryReadShrine(_nearestShrine, out _);
        }

        private void CollectLootDrop(WorldLootDrop3D drop)
        {
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && _session != null && drop != null)
            {
                lootMgr.TryCollect(drop, _session, _heroActor, msg => ShowToast(msg, 3.0f));
                _unifiedCompactHud?.Refresh(_session);
            }
        }

        private void HandleStation(MarDeNevoaInteractableStation st)
        {
            switch (st.InteractKind)
            {
                case MarDeNevoaInteractKind.Checkpoint:
                    ActivateCheckpoint(st.InteractRefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt, true);
                    break;
                case MarDeNevoaInteractKind.DarianCompanion:
                    OpenDarianModal();
                    break;
                case MarDeNevoaInteractKind.SextantCurrentAlpha:
                    AlignSextantCurrent(0, st.InteractKind, "Corrente Ionica Norte (Alfa)");
                    break;
                case MarDeNevoaInteractKind.SextantCurrentBeta:
                    AlignSextantCurrent(1, st.InteractKind, "Corrente Ionica Sul (Beta)");
                    break;
                case MarDeNevoaInteractKind.SextantCurrentGamma:
                    AlignSextantCurrent(2, st.InteractKind, "Corrente Ionica Zenite (Gama)");
                    break;
                case MarDeNevoaInteractKind.EclipseMaskConsole:
                    ActivateEclipseMask();
                    break;
                case MarDeNevoaInteractKind.ConvoyDilemma:
                    OpenConvoyDilemmaModal();
                    break;
                case MarDeNevoaInteractKind.TreasureChest:
                case MarDeNevoaInteractKind.SuperChest:
                    OpenChest(st.InteractRefId, st.InteractKind == MarDeNevoaInteractKind.SuperChest);
                    break;
                case MarDeNevoaInteractKind.LivingSextantAltar:
                    ClaimLivingSextant();
                    break;
                case MarDeNevoaInteractKind.MothershipExtractionPad:
                    ReturnToMotherShipFromMarDeNevoa();
                    break;
            }
        }

        private void OpenDarianModal()
        {
            bool en = IsEnglish;
            var btns = new List<(string, Action)>();
            if (!_progress.DarianRecruited)
            {
                btns.Add((LocalizationCatalog.T(
                    "✦ Recrutar Darian Locke (Corsario Estelar · 9/9)",
                    "✦ Recruit Darian Locke (Star Corsair · 9/9)"), () =>
                {
                    _progress.DarianRecruited = true;
                    _session?.EnsureDarianLockeInPlayerSquad();
                    ActivateDarianInField();
                    PersistProgress();
                    CloseNarrativeModal();
                    ShowToast(LocalizationCatalog.T(
                        "✦ Darian Locke juntou-se ao esquadrao (corsario_estelar · wpn_leg_corsario)!",
                        "✦ Darian Locke joined your squad (corsario_estelar · wpn_leg_corsario)!"), 4.5f);
                }));
            }
            else
            {
                btns.Add((LocalizationCatalog.T("Seguir rumo na tempestade!", "Steady on course!"), CloseNarrativeModal));
            }
            OpenNarrativeModal(
                MarDeNevoaDialogueCatalog.GetDarianIntroTitle(en),
                MarDeNevoaDialogueCatalog.GetDarianIntroBody(en),
                btns,
                portraitKey: "darian_locke");
        }

        private void AlignSextantCurrent(int idx, MarDeNevoaInteractKind kind, string labelPt)
        {
            _sextantEnigma.AlignCurrent(idx);
            _sextantEnigma.ApplyToProgress(_progress);
            UpdateSextantBeacon(kind, true);
            PersistProgress();
            ShowToast(LocalizationCatalog.T(
                $"✦ {labelPt} alinhada ao Sextante Vivo!",
                $"✦ {labelPt} aligned to the Living Sextant!"), 3.6f);
        }

        private void ActivateEclipseMask()
        {
            if (!_sextantEnigma.TryActivateEclipseMask(out string feedback))
            {
                ShowToast(feedback, 4.0f);
                return;
            }
            _sextantEnigma.ApplyToProgress(_progress);
            if (_progress.GravitySextantSolved)
                _session?.MarkPhaseEnigmaSolved(GravitySextantEnigmaFlagId);
            UpdateSextantBeacon(MarDeNevoaInteractKind.EclipseMaskConsole, true);
            if (_world?.EclipseShieldDome != null) _world.EclipseShieldDome.SetActive(true);
            PersistProgress();
            ShowToast("✦ " + feedback, 4.8f);
        }

        private void OpenConvoyDilemmaModal()
        {
            bool en = IsEnglish;
            _progress.FreightersContacted = true;
            var btns = new List<(string, Action)>();
            if (_progress.DilemmaChoice == MarDeNevoaDilemmaChoice.None)
            {
                if (_progress.CanChooseThirdWay)
                {
                    btns.Add((LocalizationCatalog.T(
                        "✦ [TERCEIRA VIA] Sextante da Mare (1.6x tatico · Salva os 180 Refugiados)",
                        "✦ [THIRD WAY] Gravity Sextant (1.6x tactical · Saves 180 Refugees)"),
                        () => ResolveConvoyDilemma(MarDeNevoaDilemmaChoice.ThirdWayGravitySextant)));
                }
                btns.Add((LocalizationCatalog.T(
                    "[COMPAIXAO] Provacao da Mare Inteira (Horda 9x + Chefe em Furia · +240 Po · Salva 180)",
                    "[COMPASSION] Full Tide Trial (Brutal Horde 9x + Enraged Boss · +240 Dust · Saves 180)"),
                    () => ResolveConvoyDilemma(MarDeNevoaDilemmaChoice.CompassionFullTide)));
                btns.Add((LocalizationCatalog.T(
                    "[ATALHO] Fenda Calma (+900 SOB · Sacrifica os 180 Refugiados)",
                    "[SHORTCUT] Calm Rift (+900 SOB · Sacrifices 180 Refugees)"),
                    () => ResolveConvoyDilemma(MarDeNevoaDilemmaChoice.ShortcutCalmRift)));
            }
            else
            {
                btns.Add((LocalizationCatalog.T(
                    "Enfrentar o Capitao do Encouracado",
                    "Confront the Dreadnought Captain"), CloseNarrativeModal));
            }
            OpenNarrativeModal(
                MarDeNevoaDialogueCatalog.GetConvoyDilemmaTitle(en),
                MarDeNevoaDialogueCatalog.GetConvoyDilemmaBody(_progress, en),
                btns,
                portraitKey: "darian_locke");
        }

        private void ResolveConvoyDilemma(MarDeNevoaDilemmaChoice choice)
        {
            if (_progress == null || choice == MarDeNevoaDilemmaChoice.None) return;
            if (_progress.DilemmaChoice != MarDeNevoaDilemmaChoice.None)
            {
                CloseNarrativeModal();
                return;
            }
            if (choice == MarDeNevoaDilemmaChoice.ThirdWayGravitySextant && !_progress.CanChooseThirdWay)
            {
                ShowToast(LocalizationCatalog.T(
                    "Ative o Manto do Eclipse no Farol antes de escolher a Terceira Via!",
                    "Activate the Eclipse Mask at the Lighthouse before choosing the Third Way!"), 4.0f);
                return;
            }

            _progress.DilemmaChoice = choice;
            bool rewardGranted = _session != null && _session.TryMarkDilemmaRewardPaid(9);
            ChapterConsequenceStance stance;
            if (choice == MarDeNevoaDilemmaChoice.ShortcutCalmRift)
            {
                stance = ChapterConsequenceStance.ShortcutAtCost;
                if (rewardGranted && _session.Inventory != null) _session.Inventory.Gold += 900;
            }
            else if (choice == MarDeNevoaDilemmaChoice.CompassionFullTide)
            {
                stance = ChapterConsequenceStance.CompassionBrutalHorde;
                if (rewardGranted) _session.CrystalDust += 240;
            }
            else
            {
                stance = ChapterConsequenceStance.AwakenedThirdWay;
                if (rewardGranted) _session.CrystalDust += 200;
            }

            if (_session?.MainStory != null)
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(_session.MainStory, 9, stance);

            ApplyDilemmaStateToBossAndHorde();
            PersistProgress();
            CloseNarrativeModal();

            string msg = choice == MarDeNevoaDilemmaChoice.ThirdWayGravitySextant
                ? LocalizationCatalog.T(
                    "✦ TERCEIRA VIA ATIVADA! Os 3 cargueiros civis estao mascarados pelo eclipse!",
                    "✦ THIRD WAY ACTIVATED! All 3 civilian freighters are masked by the eclipse!")
                : choice == MarDeNevoaDilemmaChoice.CompassionFullTide
                    ? LocalizationCatalog.T(
                        "PROVACAO DA MARE INTEIRA! Horda brutal de 9 inimigos e Capitao em furia no conves!",
                        "FULL TIDE TRIAL! Brutal horde of 9 enemies and an enraged Captain on deck!")
                    : LocalizationCatalog.T(
                        rewardGranted
                            ? "ATALHO DA FENDA CALMA (+900 SOB). O silencio dos cargueiros fica gravado no Memorial."
                            : "ATALHO DA FENDA CALMA (recompensa ja resgatada). O silencio dos cargueiros fica gravado no Memorial.",
                        rewardGranted
                            ? "CALM RIFT SHORTCUT (+900 SOB). The silence of the freighters is etched onto the Memorial."
                            : "CALM RIFT SHORTCUT (reward already claimed). The silence of the freighters is etched onto the Memorial.");
            ShowToast(msg, 5.0f);
        }

        private void ClaimLivingSextant()
        {
            if (!_progress.DreadnoughtBossDefeated)
            {
                ShowToast(LocalizationCatalog.T(
                    "Derrote o Capitao do Encouracado Imperial primeiro!",
                    "Defeat the Imperial Dreadnought Captain first!"), 3.0f);
                return;
            }
            if (HasAliveDilemmaWaveEnemies())
            {
                int left = CountAliveDilemmaWaveEnemies();
                ShowToast(LocalizationCatalog.T(
                    $"Horda do dilema ainda ativa! Derrote os {left} inimigos restantes primeiro.",
                    $"Dilemma horde still active! Defeat the remaining {left} enemies first."), 3.6f);
                return;
            }
            if (_progress.LivingSextantClaimed) return;

            _progress.LivingSextantClaimed = true;
            _progress.Chapter09Completed = true;
            if (_world?.LivingSextantAltarRoot != null) _world.LivingSextantAltarRoot.SetActive(false);

            _session?.CompleteChapter09MarDeNevoa(out _);
            if (_session != null) _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act10Id;
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);

            var btns = new List<(string, Action)>
            {
                (LocalizationCatalog.T(
                    "✦ Retornar a Nave-Mae (Libera Ato Cosmico X)",
                    "✦ Return to MotherShip (Next: Cosmic Act X)"), ReturnToMotherShipFromMarDeNevoa),
                (LocalizationCatalog.T("Continuar Explorando", "Continue Exploring"), CloseNarrativeModal)
            };
            OpenNarrativeModal(
                LocalizationCatalog.T(
                    "✦ Sextante Vivo Conquistado — Capitulo IX Completo!",
                    "✦ Living Sextant Claimed — Chapter IX Complete!"),
                LocalizationCatalog.T(
                    "Os 9 Herois Lendarios estao unidos! Retorne a Nave-Mae para iniciar o Ato Cosmico X — Convergencia no Coracao de ANU!",
                    "All 9 Legendary Heroes stand united. Return to the MotherShip to launch Cosmic Act X — Convergence at the Heart of ANU!"),
                btns,
                portraitKey: "cronicas_de_anu");
        }

        private void OpenChest(string chestId, bool isSuper)
        {
            if (string.IsNullOrEmpty(chestId) || _progress.OpenedChests.Contains(chestId)) return;
            _progress.OpenedChests.Add(chestId);
            if (_world != null && _world.ChestRoots.TryGetValue(chestId, out var go) && go != null) go.SetActive(false);

            var rng = new System.Random(chestId.GetHashCode() ^ System.Environment.TickCount);
            var chestKind = isSuper ? TreasureChestKind.Super : TreasureChestKind.Common;
            var res = TreasureChestCatalog.RollChestContents(
                chestId, MarDeNevoaIds.SpaceAnchorPlanetId, rng, planetDangerLevel: 6,
                chestKind: chestKind,
                displayName: isSuper ? "Super Bau do Porao Corsario" : "Bau do Mar de Nevoa");
            _session?.TreasureChests?.MarkOpened(chestId, res != null && res.IsJackpot, chestKind);

            int gold = res != null ? res.GoldEarned : (isSuper ? 1400 : 620);
            int dust = res != null ? res.CrystalDustEarned : (isSuper ? 80 : 30);
            var droppedLabels = new List<string>();
            var overflowDrops = new List<PlanetDiscover.Core.Monsters.RolledDropResult>();
            if (_session?.Inventory != null)
            {
                _session.Inventory.Gold += gold;
                _session.CrystalDust += dust;
            }
            if (res?.DroppedItems != null)
            {
                foreach (var d in res.DroppedItems)
                {
                    if (d == null || string.IsNullOrEmpty(d.ItemId)) continue;
                    int qty = Math.Max(1, d.Quantity);
                    var def = ItemCatalog.Get(d.ItemId);
                    string itemName = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : d.ItemId;
                    droppedLabels.Add(qty > 1 ? $"{qty}x {itemName}" : itemName);
                    if (_session?.Inventory != null && !_session.Inventory.TryAddItemWithReason(d.ItemId, qty, out _))
                    {
                        overflowDrops.Add(new PlanetDiscover.Core.Monsters.RolledDropResult
                        {
                            ItemId = d.ItemId,
                            Quantity = qty,
                            RarityTier = def != null ? def.RarityTier : EquipmentRarityTier.Normal
                        });
                    }
                }
            }
            string chestLabelPt = isSuper ? "SUPER BAU" : "BAU";
            string chestLabelEn = isSuper ? "SUPER CHEST" : "CHEST";
            string itemsSuffix = droppedLabels.Count > 0 ? $" · {string.Join(", ", droppedLabels)}" : "";
            if (overflowDrops.Count > 0 && _heroActor != null)
            {
                WorldLootDropManager.EnsureForScene(gameObject.scene)?.SpawnMonsterLootDrops(
                    _heroActor.position, 0, overflowDrops,
                    (p, unused) => MarDeNevoaWorldData.SampleWalkableFloorY(p.x, p.z, out _),
                    p => { MarDeNevoaWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; });
                ShowToast(LocalizationCatalog.T(
                    $"{chestLabelPt}: +{gold} SOB · +{dust} Po{itemsSuffix} · Inventario cheio (colete no chao com [F]).",
                    $"{chestLabelEn}: +{gold} SOB · +{dust} Dust{itemsSuffix} · Inventory full (collect on ground with [F])."), 4.6f);
            }
            else
            {
                ShowToast(LocalizationCatalog.T(
                    $"{chestLabelPt} ABERTO: +{gold} SOB · +{dust} Po{itemsSuffix}!",
                    $"{chestLabelEn} OPENED: +{gold} SOB · +{dust} Dust{itemsSuffix}!"), 4.2f);
            }
            PersistProgress();
            _unifiedCompactHud?.Refresh(_session);
        }

        private void ActivateCheckpoint(string cpId, string label, bool openModal)
        {
            if (_session == null) return;
            _progress.ActivatedCheckpoints.Add(cpId);
            if (_world != null && _world.Checkpoints.TryGetValue(cpId, out var vis) && vis != null)
                vis.SetActivated(true, instant: false);
            if (_session.PlayerSquad != null)
                foreach (var u in _session.PlayerSquad)
                    if (u != null) { u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; }
            PersistProgress();
            float px = _heroActor != null ? _heroActor.position.x : MarDeNevoaWorldData.DefaultSpawnX;
            float pz = _heroActor != null ? _heroActor.position.z : MarDeNevoaWorldData.DefaultSpawnZ;
            _session.ActivateAndPersistCheckpoint(cpId, label, MarDeNevoaIds.SceneName, out _, px, pz, _heroActor != null ? _heroActor.eulerAngles.y : 0f);
            _unifiedCompactHud?.Refresh(_session);
            ShowToast(LocalizationCatalog.T($"✦ Checkpoint Salvo: {label}", $"✦ Checkpoint Saved: {label}"), 3.4f);
            if (openModal && _saveSlotsModal != null)
                _saveSlotsModal.Open(_session, label, () => ShowToast(LocalizationCatalog.T($"Save sincronizado em {label}.", $"Save synced at {label}.")));
        }

        public void ReturnToMotherShipFromMarDeNevoa()
        {
            if (HasAliveDilemmaWaveEnemies())
            {
                int left = CountAliveDilemmaWaveEnemies();
                ShowToast(LocalizationCatalog.T(
                    $"Saida travada! Derrote a horda do dilema ({left} restantes) primeiro!",
                    $"Exit locked! Defeat the dilemma horde ({left} remaining) first!"), 3.8f);
                return;
            }
            ClearMoveAndMapWalkPath();
            PersistProgress();
            if (_session != null)
            {
                if (_progress != null && (_progress.LivingSextantClaimed || _progress.Chapter09Completed))
                    _session.PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act10Id;
                _session.EnterMotherShipDeck(PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void PersistProgress()
        {
            if (_session != null && _progress != null)
                _session.SaveMarDeNevoaProgress(_progress.ToSaveString());
        }

        private float _smartPitchLiftDeg;
        private float _smartYawOffsetDeg;
        private float _smartCamDist = float.NaN;
        private readonly SmartCameraOccluderFader _smartOccluderFader = new SmartCameraOccluderFader();
        private readonly Transform[] _camIgnore = new Transform[1];

        private void UpdateCameraTransform()
        {
            if (MainCamera == null || _heroActor == null) return;
            _camIgnore[0] = _heroActor;
            Vector3 feet = _heroActor.position;
            Vector3 pivot = feet + Vector3.up * 1.75f;
            float floorMinY = feet.y + 0.42f;
            float emergencyFloor = Mathf.Min(OrbitDistanceMeters, CameraCollisionRules.EmergencyMinDistance);
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                pivot, OrbitYawDegrees, OrbitPitchDegrees, OrbitDistanceMeters, 2.2f, emergencyFloor,
                _smartYawOffsetDeg, _camIgnore, out float smartYawOffset, out float smartPitch, out float smartDist, floorMinY: floorMinY);
            float dt = Time.unscaledDeltaTime;
            _smartYawOffsetDeg = CameraCollisionRules.SmoothSmartYawOffset(_smartYawOffsetDeg, smartYawOffset, dt);
            _smartPitchLiftDeg = CameraCollisionRules.SmoothSmartPitchOffset(_smartPitchLiftDeg, Mathf.Max(0f, smartPitch - OrbitPitchDegrees), dt);
            float effYaw = OrbitYawDegrees + _smartYawOffsetDeg;
            float effPitch = Mathf.Clamp(OrbitPitchDegrees + _smartPitchLiftDeg, CameraOrbitRules.MinPitchDegrees, CameraCollisionRules.MaxSmartPitchDegrees);
            Vector3 effFullPos = CameraCollisionRules.ComputeCandidateCameraPosition(pivot, effYaw, effPitch, OrbitDistanceMeters, floorMinY);
            float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(pivot, effFullPos, emergencyFloor, _camIgnore);
            float targetDist = Mathf.Min(smartDist, liveBlocked);
            _smartCamDist = float.IsNaN(_smartCamDist) ? targetDist : CameraCollisionRules.SmoothDistance(_smartCamDist, targetDist, dt);
            Vector3 delta = effFullPos - pivot;
            float len = delta.magnitude;
            Vector3 camPos = len > 0.05f ? pivot + (delta / len) * Mathf.Min(_smartCamDist, len) : effFullPos;
            if (camPos.y < floorMinY) camPos.y = floorMinY;
            MainCamera.transform.position = camPos;
            MainCamera.transform.LookAt(pivot);
            _smartOccluderFader.Update(MainCamera, feet, pivot, _camIgnore);
        }

        private void UpdateZoneBanner()
        {
            if (_heroActor == null) return;
            var z = MarDeNevoaWorldData.ClassifyZone(_heroActor.position.x, _heroActor.position.z);
            if (z != CurrentZone)
            {
                CurrentZone = z;
                if (_zoneBannerText != null)
                    _zoneBannerText.text = $"MAR DE NEVOA · {MarDeNevoaWorldData.GetZoneDisplayName(z, IsEnglish).ToUpperInvariant()}";
            }
        }

        private void BuildOverlayHud()
        {
            var canvasGo = new GameObject("MarDeNevoa_HudCanvas");
            canvasGo.transform.SetParent(transform, false);
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 100;
            canvasGo.AddComponent<GraphicRaycaster>();
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _hudFont = PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var banner = new GameObject("ZoneBanner", typeof(RectTransform));
            banner.transform.SetParent(canvasGo.transform, false);
            var brt = banner.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f); brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -24f); brt.sizeDelta = new Vector2(600f, 38f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(0.52f, 0.88f, 1.00f), Vector2.zero, new Vector2(580f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = $"MAR DE NEVOA · {MarDeNevoaWorldData.GetZoneDisplayName(CurrentZone, IsEnglish).ToUpperInvariant()}";

            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.86f); trt.anchorMax = new Vector2(0.5f, 0.86f);
            trt.sizeDelta = new Vector2(820f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(0.84f, 0.96f, 1.00f), Vector2.zero, new Vector2(780f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);
        }

        private void OpenNarrativeModal(string title, string body, List<(string Label, Action OnClick)> buttons, string portraitKey = "")
        {
            if (_unifiedDialogueModal == null)
            {
                _unifiedDialogueModal = GetComponent<PartyDialogueBoxPanel>() ?? gameObject.AddComponent<PartyDialogueBoxPanel>();
                _unifiedDialogueModal.Build(transform);
            }
            _narrativeModalOpen = true;
            UIInputBlocker.SetModalOpen("mar_nevoa_modal", true);
            _unifiedDialogueModal.ShowInteractiveDialogue(title, portraitKey, body, buttons, () =>
            {
                _narrativeModalOpen = false;
                UIInputBlocker.SetModalOpen("mar_nevoa_modal", false);
            }, LocalizationCatalog.T("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseNarrativeModal()
        {
            if (_unifiedDialogueModal != null && _unifiedDialogueModal.IsOpen) _unifiedDialogueModal.Close();
            _narrativeModalOpen = false;
            UIInputBlocker.SetModalOpen("mar_nevoa_modal", false);
        }

        public void ShowToast(string msg, float seconds = 3.2f)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            if (_toastRootGo != null) _toastRootGo.SetActive(true);
            _toastTimer = seconds;
            SfxBus.RaiseToast(msg);
        }

        private void TickToast(float dt)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= dt;
            if (_toastTimer <= 0f && _toastRootGo != null) _toastRootGo.SetActive(false);
        }

        private static Text CreateUiText(string name, Transform parent, Font font, int fontSize, TextAnchor align, Color color, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = fontSize; t.alignment = align; t.color = color;
            return t;
        }
    }
}
