using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.VaelMora
{
    public enum VmMode { Surface = 0, Dialogue = 1, Tribunal = 2, DiveTransition = 3, Abyss = 4, Dead = 5, Arena = 6 }

    /// <summary>
    /// Controlador de runtime da Fase 3 — VAEL-MORA. Gera o mundo (VaelMoraWorldBuilder), põe o [Portador] + Aurelia + Valerius,
    /// e liga a lógica pura do Core (Templo/TimeShift, Guardiões, Tribunal, Imunidade, Aquatic2D, slimes, banter).
    /// Teclas próprias da fase (livres no mapa do projeto): Z = Anel Dimensional (Alternância Temporal), U = Pausa Tática.
    /// O resto passa por GameInputBindings (F interagir, Espaço atacar, 1 golpe pesado, Shift esquiva/braçada, R poção, Q/E câmera).
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController : MonoBehaviour
    {
        public static VaelMoraSceneRuntimeController Instance { get; private set; }

        public bool AutoInitialize = true;
        public bool PlayArrivalCutscene = true;
        [Tooltip("Somente para testes/capturas sem Khar-Dûn: finge que o herói trouxe o Cristal da Gênese Viva.")]
        public bool DebugAssumeGenesisCrystal;
        public Key TimeShiftKey = Key.U; // Z é da Pausa Tática no jogo todo (DS-16); Alternância Temporal / Anel = U
        public Key TacticalPauseKey = Key.Z; // mesma tecla da Pausa Tática do mapa (GameInputAction.TacticalPause)

        public const float WalkSpeed = 6.2f, SprintSpeed = 9f;
        public const float HeroRadius = 0.38f;

        public GameSession Session;
        public VaelMoraWorld World { get; private set; }
        public VaelMoraProgress Progress { get; private set; } = new VaelMoraProgress();
        public readonly TemplePendulumPuzzle Temple = new TemplePendulumPuzzle();
        public readonly GiantTreeEncounter Tree = new GiantTreeEncounter();
        public readonly SerpentBossFight SerpentFight = new SerpentBossFight();
        public readonly SerpentTribunal Tribunal = new SerpentTribunal();
        public readonly CosmicSlimeEncounter Slime = new CosmicSlimeEncounter();
        public readonly VaelMoraBanterDirector Banter = new VaelMoraBanterDirector();
        public readonly RuinsPrismPuzzle RuinsPrisms = new RuinsPrismPuzzle();
        public readonly BreakableCrystalWall AbyssWall = new BreakableCrystalWall();
        public VmMode Mode { get; private set; } = VmMode.Surface;
        public bool TacticalPaused { get; private set; }
        public bool Initialized { get; private set; }

        public Transform Hero => _hero;
        public Transform Aurelia => _aurelia;
        public Transform Valerius => _valerius;
        public float HeroHp => _heroHp;

        private Transform _hero, _aurelia, _valerius;
        private HeroAnimationController _heroAnim, _aurAnim, _valAnim;
        private float _heroFoot, _aurFoot, _valFoot;
        private VaelMoraInteractable _aureliaInteractable;
        private GameObject _aureliaBeaconFx;
        private bool _aureliaEncounterInProgress;
        private bool IsAureliaInParty => Progress != null && Progress.AureliaRecruited;
        private Camera _cam;
        private CinemachineBrain _brain;
        private CinemachineCamera _vSurface, _vSide, _vBoss;
        private Transform _camPivot, _sideTarget;
        private float _camYaw;
        private float _camPitch = 33.11f;
        private float _camDist = 13.73f;
        private float _abyssLookYaw;
        private float _abyssLookPitch;
        private CinemachineFollow _vSurfaceFollow;
        private VaelMoraHud _hud;
        private VaelMoraAudio _audio;
        private float _heroHp = 1000f;
        private Vector3 _respawn;
        private Vector3 _heroVel;
        private float _vy;
        private float _dodgeT, _dodgeCd, _invulnT;
        private int _potions = 3;
        private VaelMoraInteractable _focus;
        private float _deadT;
        private string _lastZoneLabel;
        private GameLanguage Lang => GameSettingsManager.CurrentLanguage;
        private string HeroName => "Portador";

        /// <summary>Mapa da fase 3 com a arte do Mayke (streaming por chunks).</summary>
        public VaelMoraMapDresser MapDresser { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (AutoInitialize && Application.isPlaying) InitializeRuntime();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void InitializeRuntime()
        {
            if (Initialized) return;
            if (!VaelMoraFeature.Enabled)
            {
                // greybox fora da progressão normal: build de jogador sem -vaelmora volta ao jogo normal
                Debug.LogWarning("[VaelMora] recurso desligado — cena ignorada.");
                enabled = false;
                if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover")) { if (!PlanetDiscover.Presentation.UI.MapTransitionLoadingController.TransitionToScene("PlanetDiscover")) UnityEngine.SceneManagement.SceneManager.LoadScene("PlanetDiscover"); }
                return;
            }
            Initialized = true;
            Time.timeScale = 1f;
            GameSettingsManager.EnsureLoaded();
            if (Session == null) Session = KharDunSceneRuntimeController.SharedPhase1Session;
            Progress.HasCristalDaGeneseViva = DebugAssumeGenesisCrystal ||
                (Session != null && Session.Inventory != null && Session.Inventory.GetCount(VaelMoraIds.CristalDaGeneseVivaItemId) > 0);
            Progress.ItemGranted += OnItemGranted;
            InitCombatBridge();

            World = VaelMoraWorldBuilder.Build(transform);
            MapDresser = VaelMoraMapDresser.Attach(World, () => _hero != null ? _hero.position : VaelMoraVisuals.W(VaelMoraLayout.PlayerSpawn, 0f));
            SetupLightingAndAtmosphere();
            SetupCameras();
            _hud = VaelMoraHud.Create(_cam);
            _audio = VaelMoraAudio.Create(_cam.transform, VaelMoraVisuals.W(VaelMoraLayout.TempleHallCenter, 4f));
            SpawnParty();
            EnsureUnifiedGroundHud();
            Banter.AureliaInParty = IsAureliaInParty;
            SpawnMobs();
            SetupAbyssPresentation();
            Banter.LineStarted += l => { };
            RefreshWorldFromProgress();

            if (PlayArrivalCutscene && !Progress.ArrivalCutsceneSeen)
                PlayScene(VaelMoraDialogueCatalog.Cena1Chegada, false, () => { Progress.ArrivalCutsceneSeen = true; });
        }

        private void OnItemGranted(string itemId)
        {
            if (Session != null && Session.Inventory != null && !itemId.StartsWith("buff_", StringComparison.Ordinal))
                Session.Inventory.AddItem(itemId, 1);
            var def = PlanetDiscover.Core.Items.ItemCatalog.Get(itemId);
            _hud?.Toast("+ " + (def != null ? def.Name : itemId), 3f);
            _audio?.Play(_audio.Chime, 0.6f);
            TryAutoEquipAmulet(itemId);
        }

        // ================================================================ setup
        private void SetupLightingAndAtmosphere()
        {
            var sunGo = new GameObject("VaelMora_Sun");
            sunGo.transform.SetParent(World.Root, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.color = new Color(0.92f, 1f, 0.86f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun; _sunLight = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.72f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.48f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.2f, 0.16f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.55f, 0.70f, 0.60f); RenderSettings.fogStartDistance = 60f; RenderSettings.fogEndDistance = 420f;
        }

        private void SetupCameras()
        {
            _cam = Camera.main;
            if (_cam == null)
            {
                var cgo = new GameObject("Main Camera"); cgo.tag = "MainCamera";
                _cam = cgo.AddComponent<Camera>(); cgo.AddComponent<AudioListener>();
            }
            _cam.farClipPlane = 1500f; _cam.nearClipPlane = 0.2f;
            _camPivot = new GameObject("VM_CamPivot").transform; _camPivot.SetParent(World.Root, false);
            _sideTarget = new GameObject("VM_SideTarget").transform; _sideTarget.SetParent(World.Root, false);
            _brain = _cam.GetComponent<CinemachineBrain>(); if (_brain == null) _brain = _cam.gameObject.AddComponent<CinemachineBrain>();
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1f);

            _vSurface = new GameObject("VCam_Surface_ThirdPerson").AddComponent<CinemachineCamera>();
            _vSurface.transform.SetParent(World.Root, false);
            _vSurface.Target.TrackingTarget = _camPivot; _vSurface.Lens = LensSettings.Default; _vSurface.Lens.FieldOfView = 50f; _vSurface.Lens.FarClipPlane = 1500f;
            var fol = _vSurface.gameObject.AddComponent<CinemachineFollow>();
            _vSurfaceFollow = fol;
            fol.FollowOffset = new Vector3(0f, 7.5f, -11.5f);
            fol.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
            var rot = _vSurface.gameObject.AddComponent<CinemachineRotationComposer>();
            rot.TargetOffset = new Vector3(0f, 1.4f, 0f);
            _vSurface.Priority = 20;


            // Câmera lateral 2.5D do labirinto (Pass 2: FOV 32–36, distância 15–18, look-ahead, confinador)
            _vSide = MakeSideCam("VCam_Abyss_Side2_5D", 34f, 16.5f, 0.35f);
            // Câmara do Slime Cósmico: continua 2.5D, mais afastada (~Z 26)
            _vBoss = MakeSideCam("VCam_SlimeChamber_Wide", 36f, 26f, 0f);
        }

        private CinemachineCamera MakeSideCam(string name, float fov, float dist, float lookahead)
        {
            var v = new GameObject(name).AddComponent<CinemachineCamera>();
            v.transform.SetParent(World.Root, false);
            v.transform.rotation = Quaternion.identity; // olha para +Z (plano de jogo XY)
            v.Target.TrackingTarget = _sideTarget;
            v.Lens = LensSettings.Default; v.Lens.FieldOfView = fov; v.Lens.FarClipPlane = 400f;
            var pc = v.gameObject.AddComponent<CinemachinePositionComposer>();
            pc.CameraDistance = dist;
            pc.Lookahead.Enabled = lookahead > 0f; pc.Lookahead.Time = lookahead; pc.Lookahead.Smoothing = 6f;
            v.Priority = 0;
            return v;
        }

        private void SetActiveCam(CinemachineCamera c)
        {
            _vSurface.Priority = c == _vSurface ? 20 : 0;
            _vSide.Priority = c == _vSide ? 20 : 0;
            _vBoss.Priority = c == _vBoss ? 20 : 0;
        }

        private void SpawnParty()
        {
            var sp = VaelMoraLayout.PlayerSpawn;
            var spawn = new Vector3(sp.X, 2f, sp.Z);
            var rig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawn, 0f, Session, World.Root, false, true);
            _hero = rig.Transform; _heroAnim = rig.AnimatorController; _heroFoot = rig.FootOffsetY;
            StripColliders(_hero);
            PlaceOnGround(_hero, _heroFoot);
            _respawn = _hero.position;

            // Valerius já acompanha o Portador desde Khar-Dûn / Nave-Mãe
            _valerius = SpawnCompanion("party_valerius_korr", "grao_arquiteto_lamina", spawn + new Vector3(2.2f, 0f, -2f), HeroRuntimeSpawnAndLocomotion.DefaultPartnerHeightMeters, out _valAnim, out _valFoot, "Valerius_Korr");

            // Aurelia Solis NÃO brota do nada no spawn inicial: ela só acompanha desde a chegada se já foi recrutada antes;
            // caso contrário, é posicionada mais à frente no mapa (antes da Ponte Sul, de frente para o Portão de Luz) para ser encontrada!
            bool alreadyRecruited = Progress.AureliaRecruited
                || (Session?.MainStory?.RecruitedLegendaryIds != null
                    && Session.MainStory.RecruitedLegendaryIds.Contains("paladina_solar"));
            Progress.AureliaRecruited = alreadyRecruited;

            Vector3 aureliaPos = alreadyRecruited
                ? spawn + new Vector3(-2.2f, 0f, -2f)
                : new Vector3(VaelMoraLayout.AureliaEncounterSpot.X, 2f, VaelMoraLayout.AureliaEncounterSpot.Z);
            _aurelia = SpawnCompanion("party_aurelia_solis", "paladina_solar", aureliaPos, HeroRuntimeSpawnAndLocomotion.DefaultFemaleHeightMeters, out _aurAnim, out _aurFoot, "Aurelia_Solis");

            if (!alreadyRecruited && _aurelia != null)
            {
                // Olha para o norte (Portão de Luz / Ponte Sul) enquanto vigia a margem
                _aurelia.rotation = Quaternion.identity;
                SetupAureliaWaitingEncounter();
            }
        }

        private void SetupAureliaWaitingEncounter()
        {
            if (_aurelia == null) return;

            var it = _aurelia.gameObject.GetComponent<VaelMoraInteractable>() ?? _aurelia.gameObject.AddComponent<VaelMoraInteractable>();
            it.Id = "npc_aurelia_encounter";
            it.Kind = VmInteractKind.AureliaEncounter;
            it.Radius = 6.5f;
            it.Consumed = false;
            _aureliaInteractable = it;

            // Farol/aura solar dourada sutil no chão para orientar o jogador ao longe no caminho até a Ponte Sul
            var fx = new GameObject("FX_AureliaEncounterBeacon");
            fx.transform.SetParent(_aurelia, false);
            fx.transform.localPosition = new Vector3(0f, -_aurFoot + 0.08f, 0f);
            var lr = fx.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 32;
            lr.widthMultiplier = 0.14f;
            lr.sharedMaterial = VaelMoraVisuals.Gold(true);
            for (int i = 0; i < 32; i++)
            {
                float a = (i / 32f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.45f, 0.05f, Mathf.Sin(a) * 1.45f));
            }
            var lightGo = new GameObject("AureliaSolarBeaconLight");
            lightGo.transform.SetParent(fx.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.00f, 0.86f, 0.42f);
            pt.intensity = 2.6f;
            pt.range = 14f;
            pt.shadows = LightShadows.None;
            _aureliaBeaconFx = fx;
        }

        private void TriggerAureliaEncounter()
        {
            if (IsAureliaInParty || _aureliaEncounterInProgress) return;
            _aureliaEncounterInProgress = true;
            if (_aureliaInteractable != null) _aureliaInteractable.Consumed = true;
            _hud?.ShowPrompt(null);

            if (_aurelia != null && _hero != null)
            {
                var toHero = Flat(_hero.position - _aurelia.position);
                if (toHero.sqrMagnitude > 0.01f)
                    _aurelia.rotation = Quaternion.LookRotation(toHero.normalized, Vector3.up);
                var toAur = Flat(_aurelia.position - _hero.position);
                if (toAur.sqrMagnitude > 0.01f)
                    _hero.rotation = Quaternion.LookRotation(toAur.normalized, Vector3.up);
            }

            PlayScene(VaelMoraDialogueCatalog.CenaEncontroAurelia, false, CompleteAureliaRecruitment);
        }

        private void CompleteAureliaRecruitment()
        {
            _aureliaEncounterInProgress = false;
            Progress.AureliaRecruited = true;
            Banter.AureliaInParty = true;
            if (_aureliaInteractable != null)
            {
                _aureliaInteractable.Consumed = true;
                _aureliaInteractable.enabled = false;
            }
            if (_aureliaBeaconFx != null)
            {
                _aureliaBeaconFx.SetActive(false);
            }

            if (Session?.MainStory?.RecruitedLegendaryIds != null
                && !Session.MainStory.RecruitedLegendaryIds.Contains("paladina_solar"))
            {
                Session.MainStory.RecruitedLegendaryIds.Add("paladina_solar");
            }

            _hud?.Banner(Ui("vaelmora.ui.aurelia_joined"), 3.5f);
            _hud?.RadialFlash(new Color(1.00f, 0.88f, 0.45f), 0.45f);
            _audio?.Play(_audio.Chime, 0.9f);
        }

        private Transform SpawnCompanion(string slot, string profile, Vector3 pos, float height, out HeroAnimationController anim, out float foot, string name)
        {
            anim = null; foot = 0f;
            var go = VaelMoraVisuals.InstantiateSlot(slot, World.Root, out _);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.SetParent(World.Root, false);
                World.PlaceholderLog.Add(slot + ": cápsula (modelo não encontrado)");
            }
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one;
            StripColliders(go.transform);
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, height);
            anim = HeroRuntimeSpawnAndLocomotion.ConfigureExistingPartnerActor(go.transform, profile, pos.y, out foot, _hero);
            PlaceOnGround(go.transform, foot);
            return go.transform;
        }

        private static void StripColliders(Transform t)
        {
            foreach (var c in t.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
        }

        // ================================================================ ganchos de teste (PlayMode smoke) — não usados pelo jogo
        /// <summary>Quando definido, substitui o direcional (testes automatizados).</summary>
        public Vector2? DebugMove;
        public void DebugSkipDialogue() { for (int i = 0; i < 64 && Mode == VmMode.Dialogue; i++) NextDialogueLine(); }
        public void DebugTeleport(Vector3 feet)
        {
            _hero.position = feet + Vector3.up * _heroFoot; PlaceOnGround(_hero, _heroFoot);
            _heroVel = Vector3.zero; _vy = 0f;
            if (_camPivot != null) _camPivot.position = _hero.position;
        }
        public void DebugDive() => TryDive();

        // ================================================================ loop
        private void Update()
        {
            if (!Initialized) return;
            float rawDt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_arenaAtmo && (Mode == VmMode.Surface || Mode == VmMode.Abyss)) SetArenaAtmosphere(false); // saiu da arena

            float dt = rawDt;
            if (BossVideoBlocking) return; // vídeo de boss em tela cheia: jogo congelado até o crossfade

            switch (Mode)
            {
                case VmMode.Surface: TickSurface(dt); break;
                case VmMode.Dialogue: TickDialogue(rawDt); break;
                case VmMode.Tribunal: TickTribunal(rawDt); break;
                case VmMode.DiveTransition: TickDiveTransition(rawDt); break;
                case VmMode.Abyss: TickAbyss(dt); break;
                case VmMode.Dead: TickDead(rawDt); break;
                case VmMode.Arena: TickSurface(dt); break;
            }
            ApplyAmuletEffects();
            TickBanter(dt);
            UpdateHudStatus();
            TickUnifiedGroundHud();
        }

        // ================================================================ superfície
        private void TickSurface(float dt)
        {
            if (dt <= 0f) return;
            var kb = Keyboard.current;
            // câmera Q/E + órbita global padrão com botão direito do mouse (yaw 360° + pitch livre) + zoom
            if (GameInputBindings.IsHeld(GameInputAction.CameraLeft)) _camYaw -= 90f * dt;
            if (GameInputBindings.IsHeld(GameInputAction.CameraRight)) _camYaw += 90f * dt;
            Vector2 surfaceOrbit = CameraOrbitInput.Poll().OrbitDelta;
            if (surfaceOrbit.sqrMagnitude > 0f)
            {
                _camYaw = CameraOrbitRules.ApplyYaw(_camYaw, surfaceOrbit.x);
                _camPitch = CameraOrbitRules.ApplyPitch(_camPitch, surfaceOrbit.y, 10f, 72f);
            }
            if (!UIInputBlocker.IsWorldPointerBlocked && !UIInputBlocker.IsModalOpen)
            {
                float zoomDelta = DesktopInputRouter.GetCameraZoomDelta(dt);
                if (Mathf.Abs(zoomDelta) > 0.0001f)
                    _camDist = Mathf.Clamp(_camDist - zoomDelta * 6.5f, 6.5f, 26f);
            }

            Vector2 mv = DebugMove ?? DesktopInputRouter.GetMoveVector();
            var fwd = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.forward;
            var right = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.right;
            var wish = (fwd * mv.y + right * mv.x);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            bool sprint = GameInputBindings.IsHeld(GameInputAction.SprintDodge) && wish.sqrMagnitude > 0.01f;
            _dodgeCd -= dt; _dodgeT -= dt; _invulnT -= dt;
            if (GameInputBindings.WasPressed(GameInputAction.SprintDodge) && _dodgeCd <= 0f && wish.sqrMagnitude > 0.01f && !SerpentDodgeLocked)
            {
                NotifySerpentDodge();
                _dodgeT = 0.3f; _dodgeCd = 0.8f * SerpentDodgeCooldownScale; _invulnT = 0.35f; _heroAnim?.TriggerDodge();
                if (Mode == VmMode.Arena) NotifyVaelDash(_hero.position, wish);
            }
            float speed = (_dodgeT > 0f ? 14f : (sprint ? SprintSpeed : WalkSpeed)) * (Mode == VmMode.Arena ? VaelMoveScale : 1f);
            if (RootSnared) speed = 0f;
            var target = wish * speed;
            _heroVel = Vector3.MoveTowards(_heroVel, target, 40f * dt);
            var delta = _heroVel * dt;
            Vector3 pos = _hero.position - Vector3.up * _heroFoot;
            if (delta.sqrMagnitude > 1e-6f)
            {
                if (TryMove(pos, delta, out Vector3 np)) pos = np;
                else _heroVel = Vector3.zero;
                if (wish.sqrMagnitude > 0.01f) _hero.rotation = Quaternion.Slerp(_hero.rotation, Quaternion.LookRotation(wish), 1f - Mathf.Exp(-14f * dt));
            }
            // gravidade / chão
            float gy = ProbeGround(pos, out bool found);
            if (found && pos.y - gy <= 0.35f && _vy <= 0f) { pos.y = Mathf.Lerp(pos.y, gy, 1f - Mathf.Exp(-25f * dt)); _vy = 0f; }
            else { _vy -= 24f * dt; pos.y += _vy * dt; if (found && pos.y < gy) { pos.y = gy; _vy = 0f; } }
            _hero.position = pos + Vector3.up * _heroFoot;
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_heroAnim, _heroVel, pos.y, dt, sprint, SprintSpeed);

            _camPivot.position = Vector3.Lerp(_camPivot.position, _hero.position, 1f - Mathf.Exp(-12f * dt));
            _camPivot.rotation = Quaternion.Euler(0f, _camYaw, 0f);
            if (_vSurfaceFollow != null && SerpentCamBlend <= 0.01f)
            {
                float rad = _camPitch * Mathf.Deg2Rad;
                Vector3 desiredOffset = new Vector3(0f, Mathf.Sin(rad) * _camDist, -Mathf.Cos(rad) * _camDist);
                _vSurfaceFollow.FollowOffset = Vector3.Lerp(_vSurfaceFollow.FollowOffset, desiredOffset, CameraOrbitRules.DampingFactor(dt));
            }

            // hazards
            if (pos.y < VaelMoraWorldBuilder.RavineY + 8f) { Die(VaelMoraDialogueCatalog.UiText("vaelmora.ui.fall_death", Lang)); return; }
            if (IsHeroInAcid(pos))
            {
                var r = Progress.EvaluateAcidContact(true);
                if (r == AcidContactResult.MorteInstantanea) { _audio.Play(_audio.AcidHiss); Die(VaelMoraDialogueCatalog.UiText("vaelmora.ui.acid_death", Lang)); return; }
            }

            TickCompanionsSurface(dt);
            TickTemple(dt, pos);
            TickGuardiansSurface(dt, pos);
            TickSurfaceCombat(dt, pos);
            if (Mode == VmMode.Arena) TickArena(dt, pos);
            UpdateInteractFocus(pos);
            if (_focus != null && GameInputBindings.WasPressed(GameInputAction.Interact)) HandleInteract(_focus);
            if (_focus != null && _focus.Kind == VmInteractKind.AcidPocket) HandleHoldPurify(_focus, dt);
            if (GameInputBindings.WasPressed(GameInputAction.Potion)) DrinkPotion();
            if (kb != null && GameInputBindings.KeyWasPressed(kb, TimeShiftKey)) { if (Mode == VmMode.Arena) ArenaRingSlow(); else RequestTimeShift(); }

            var zone = VaelMoraLayout.ZoneAt(new VmVec2(pos.x, pos.z), Progress.EastBridgeShortcutOpen);
            string zl = ZoneLabel(zone);
            if (zl != _lastZoneLabel) { _lastZoneLabel = zl; _hud.SetZone(zl); }
            _bannerZone = zone; _heroMovingForBanter = _heroVel.sqrMagnitude > 0.5f;
            _acidImmuneContact = Progress.HasAcidImmunity && IsHeroInAcid(pos);
            _hud.SetObjective(CurrentObjective());
        }

        private VaelMoraZone _bannerZone; private bool _heroMovingForBanter, _acidImmuneContact;

        /// <summary>Ácido físico: pé abaixo da superfície do rio sobre água ácida do layout, ou no fosso do Templo no Presente.</summary>
        public bool IsHeroInAcid(Vector3 feet)
        {
            var p = new VmVec2(feet.x, feet.z);
            if (feet.y < VaelMoraWorldBuilder.AcidSurfaceY + 0.15f && VaelMoraLayout.IsAcidWater(p, Progress.EastBridgeShortcutOpen)) return true;
            if (!Temple.IsPast && !Temple.Solved && VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) < VaelMoraWorldBuilder.TemplePitOuterRadius
                && VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) > VaelMoraWorldBuilder.TempleIslandRadius && feet.y < VaelMoraWorldBuilder.TemplePitFloorY + 0.6f)
                return true;
            return false;
        }

        private readonly RaycastHit[] _hits = new RaycastHit[16];

        /// <summary>Altura do chão (colisores sólidos, ignora personagens e triggers).</summary>
        public float ProbeGround(Vector3 feet, out bool found)
        {
            int n = Physics.RaycastNonAlloc(feet + Vector3.up * 1.2f, Vector3.down, _hits, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity; found = false;
            for (int i = 0; i < n; i++)
            {
                if (_hits[i].normal.y < 0.45f) continue;
                float y = _hits[i].point.y;
                if (y > feet.y + 1.2f) continue;
                if (y > best) { best = y; found = true; }
            }
            return found ? best : feet.y;
        }

        private bool TryMove(Vector3 feet, Vector3 delta, out Vector3 result)
        {
            result = feet;
            Vector3[] tries = { delta, new Vector3(delta.x, 0f, 0f), new Vector3(0f, 0f, delta.z) };
            foreach (var d in tries)
            {
                if (d.sqrMagnitude < 1e-8f) continue;
                var p = feet + d;
                float gy = ProbeGround(p, out bool found);
                if (found && gy - feet.y > 0.75f) continue; // degrau alto demais / parede
                if (Physics.CheckCapsule(p + Vector3.up * (0.55f + HeroRadius), p + Vector3.up * 1.7f, HeroRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                result = p;
                return true;
            }
            return false;
        }

        private void PlaceOnGround(Transform t, float foot)
        {
            var feet = t.position - Vector3.up * foot;
            feet.y += 3f;
            float gy = ProbeGround(feet, out bool f);
            if (f) t.position = new Vector3(t.position.x, gy + foot, t.position.z);
        }

        private void TickCompanionsSurface(float dt)
        {
            if (IsAureliaInParty)
            {
                FollowSurface(_aurelia, _aurAnim, _aurFoot, -2.4f, -2.2f, dt, _aureliaOverride);
            }
            else if (_aurelia != null)
            {
                // Mantém Aurelia aguardando em vigília antes da Ponte Sul até o jogador encontrá-la!
                var aurFeet = _aurelia.position - Vector3.up * _aurFoot;
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_aurAnim, Vector3.zero, aurFeet.y, dt, false, SprintSpeed);
                if (_hero != null && !_aureliaEncounterInProgress && Mode == VmMode.Surface)
                {
                    var toHero = Flat(_hero.position - _aurelia.position);
                    float dist = toHero.magnitude;
                    if (dist < 14f && dist > 0.05f)
                        _aurelia.rotation = Quaternion.Slerp(_aurelia.rotation, Quaternion.LookRotation(toHero / dist), 1f - Mathf.Exp(-6f * dt));
                    if (dist <= 5.0f)
                        TriggerAureliaEncounter();
                }
            }
            FollowSurface(_valerius, _valAnim, _valFoot, 2.4f, -2.2f, dt, _valeriusOverride);
        }

        private Vector3? _aureliaOverride, _valeriusOverride;

        private void FollowSurface(Transform c, HeroAnimationController anim, float foot, float side, float back, float dt, Vector3? overrideTarget)
        {
            if (c == null) return;
            var feet = c.position - Vector3.up * foot;
            Vector3 goal = overrideTarget ?? (_hero.position - Vector3.up * _heroFoot + _hero.right * side + _hero.forward * back);
            var to = goal - feet; to.y = 0f;
            float dist = to.magnitude;
            Vector3 vel = Vector3.zero;
            if (dist > 30f) { feet = goal; }
            else if (dist > 0.6f)
            {
                float sp = Mathf.Clamp(dist * 2f, 2f, SprintSpeed);
                var step = to / dist * Mathf.Min(dist, sp * dt);
                var np = feet + step;
                float gy = ProbeGround(np, out bool f);
                if (f && gy - feet.y < 0.9f && !IsHeroInAcid(new Vector3(np.x, gy, np.z))) { np.y = gy; feet = np; vel = step / Mathf.Max(dt, 1e-4f); }
                else if (dist > 12f) feet = goal; // aliados contornam por "atalho" (teleporte curto fora de vista)
                c.rotation = Quaternion.Slerp(c.rotation, Quaternion.LookRotation(to / dist), 1f - Mathf.Exp(-10f * dt));
            }
            c.position = feet + Vector3.up * foot;
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(anim, vel, feet.y, dt, vel.magnitude > WalkSpeed, SprintSpeed);
        }

        // ================================================================ interação
        private readonly List<VaelMoraInteractable> _interactables = new List<VaelMoraInteractable>();

        private void UpdateInteractFocus(Vector3 feet)
        {
            if (_interactables.Count == 0) _interactables.AddRange(World.GetComponentsInChildren<VaelMoraInteractable>(true));
            VaelMoraInteractable best = null; float bestD = float.MaxValue;
            foreach (var it in _interactables)
            {
                if (it == null || it.Consumed || !it.enabled || it.Radius <= 0f || !it.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(Flat(feet), Flat(it.transform.position));
                if (Mathf.Abs(feet.y - it.transform.position.y) > 6f) continue;
                if (d <= it.Radius && d < bestD) { best = it; bestD = d; }
            }
            _focus = best;
            _hud.ShowPrompt(best != null ? PromptFor(best) : null);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private string Ui(string key) => VaelMoraDialogueCatalog.UiText(key, Lang);

        private string PromptFor(VaelMoraInteractable it)
        {
            string k = "[F] ";
            switch (it.Kind)
            {
                case VmInteractKind.Scanner: return Progress.ScannerOutpostActivated ? null : k + Ui("vaelmora.ui.scanner");
                case VmInteractKind.Rest: return k + Ui("vaelmora.ui.rest");
                case VmInteractKind.CyanCrystal: return k + Ui("vaelmora.ui.crystal");
                case VmInteractKind.Inscription: return k + Ui("vaelmora.ui.inscription");
                case VmInteractKind.PrismRotate: return RuinsPrisms.Solved ? null : k + Ui("vaelmora.ui.prism_rotate");
                case VmInteractKind.Chest: case VmInteractKind.AbyssChest: return Progress.IsChestOpened(it.Id) ? null : k + Ui("vaelmora.ui.chest");
                case VmInteractKind.TreeTalk: return Tree.IsResolved ? null : k + Ui("vaelmora.ui.talk_tree");
                case VmInteractKind.AcidPocket: return Tree.Phase == GuardianPhase.MissaoDePaz && !Tree.IsPocketPurified(it.Index) ? Ui("vaelmora.ui.purify") : null;
                case VmInteractKind.SerpentAltar: return SerpentFight.IsResolved || SerpentFight.Phase == GuardianPhase.Combate ? null : k + Ui("vaelmora.ui.talk_serpent");
                case VmInteractKind.DivePoint: return Progress.CanDiveIntoAbyss ? k + Ui("vaelmora.ui.dive") : Ui("vaelmora.ui.dive_locked");
                case VmInteractKind.KeySocket: return Progress.KeysOwned > Progress.KeysInserted.Count ? k + Ui("vaelmora.ui.key_insert") : null;
                case VmInteractKind.GateEnter: return Progress.GateOpened ? k + Ui("vaelmora.ui.gate_open") : null;
                case VmInteractKind.TempleChain: return Temple.ChainPhysicallyPresent ? k + Ui("vaelmora.ui.chain") : null;
                case VmInteractKind.TemplePrism: return !Temple.Lock2Broken && !Temple.IsPast && !Temple.AureliaChanneling ? k + Ui("vaelmora.ui.prism") : null;
                case VmInteractKind.TempleLock3: return Temple.Lock3ExposedRemaining > 0f ? "[Espaço/F] " + Ui("vaelmora.ui.lock3") : null;
                case VmInteractKind.AbyssAnchor: return k + Ui("vaelmora.ui.anchor_use");
                case VmInteractKind.AureliaEncounter: return IsAureliaInParty ? null : k + Ui("vaelmora.ui.talk_aurelia");
                default: return null;
            }
        }

        private void HandleInteract(VaelMoraInteractable it)
        {
            switch (it.Kind)
            {
                case VmInteractKind.Scanner:
                    if (Progress.ActivateScanner()) { _hud.Toast(Ui("vaelmora.ui.scanner_done"), 4f); RefreshWorldFromProgress(); _audio.Play(_audio.Chime); }
                    break;
                case VmInteractKind.Rest:
                    _heroHp = HeroMaxHp; _respawn = _hero.position; _potions = Mathf.Max(_potions, 3);
                    if (Session != null)
                    {
                        foreach (var u in Session.PlayerSquad) { if (u != null) { u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; } }
                        Session.RememberCheckpointSnapshot();
                    }
                    _hud.Toast(LocalizationCatalog.T("Ponto de Controle salvo · HP/MP 100% restaurados!", "Checkpoint saved · HP/MP 100% restored!", Lang), 3f);
                    break;
                case VmInteractKind.CyanCrystal:
                    it.Consumed = true; it.gameObject.SetActive(false);
                    Progress.CyanCrystalsCollected++; Progress.Grant(VaelMoraIds.CristalCianoItemId);
                    break;
                case VmInteractKind.Inscription:
                    Progress.InscriptionsRead.Add(it.Id);
                    var insc = SerpentTribunal.RuinsInscriptions[Mathf.Clamp(it.Index, 0, SerpentTribunal.RuinsInscriptions.Length - 1)];
                    PlayLines(new List<VaelMoraLine> { new VaelMoraLine { Key = insc.id, Speaker = Ui("vaelmora.ui.inscription_speaker"), TextPt = insc.pt, TextEn = insc.en, Seconds = 6f } }, null);
                    break;
                case VmInteractKind.PrismRotate:
                    if (RuinsPrisms.Rotate(it.Index)) { }
                    World.RuinsPrisms[it.Index].localRotation = Quaternion.Euler(0f, RuinsPrisms.Steps[it.Index] * 45f, 0f);
                    _audio.Play(_audio.Impact, 0.4f, 1.6f);
                    if (RuinsPrisms.Solved) { _hud.Toast(Ui("vaelmora.ui.prism_solved"), 3f); _audio.Play(_audio.Chime); }
                    else _hud.Toast(string.Format(Ui("vaelmora.ui.prism_progress"), RuinsPrisms.LitSegments()), 1.5f);
                    break;
                case VmInteractKind.Chest:
                case VmInteractKind.AbyssChest:
                    TryOpenChest(it);
                    break;
                case VmInteractKind.TreeTalk: InteractTree(); break;
                case VmInteractKind.SerpentAltar: InteractSerpentAltar(); break;
                case VmInteractKind.DivePoint: TryDive(); break;
                case VmInteractKind.KeySocket: TryInsertNextKey(); break;
                case VmInteractKind.GateEnter: EnterGate(); break;
                case VmInteractKind.TempleChain: TempleChainStrike(); break;
                case VmInteractKind.TemplePrism: TemplePrismChannel(); break;
                case VmInteractKind.TempleLock3: TempleLock3Strike(); break;
                case VmInteractKind.AbyssAnchor: UseAnchor(it); break;
                case VmInteractKind.AureliaEncounter: TriggerAureliaEncounter(); break;
            }
        }

        private void TryOpenChest(VaelMoraInteractable it)
        {
            if (Progress.IsChestOpened(it.Id)) return;
            if (it.Id == "vm_chest_ruinas_prisma" && !RuinsPrisms.Solved) { _hud.Toast(Ui("vaelmora.ui.chest_sealed_prism"), 2.5f); return; }
            if (it.Id == "vm_chest_bosque_tronco" && !Progress.ScannerOutpostActivated) { _hud.Toast(Ui("vaelmora.ui.chest_hidden"), 2.5f); return; }
            if (!Progress.MarkChestOpened(it.Id)) return;
            foreach (var reward in ChestRewards(it.Id)) Progress.Grant(reward);
            if (it.Id == "vm_chest_ruinas_prisma") Progress.RuinsPrismRelicOpened = true;
            it.transform.localScale = Vector3.Scale(it.transform.localScale, new Vector3(1f, 0.6f, 1f));
            _audio.Play(_audio.Chime, 0.7f);
        }

        public static IEnumerable<string> ChestRewards(string chestId)
        {
            foreach (var c in VaelMoraAbyssLabyrinth.Chests) if (c.Id == chestId) return c.RewardItemIds;
            switch (chestId)
            {
                case "vm_chest_bosque_tronco": return new[] { "pot_heal_t2", VaelMoraIds.CristalCianoItemId };
                case "vm_chest_ruinas_prisma": return new[] { "ore_meteor", "pot_mana" };
                case "vm_chest_estatua_rampa": return new[] { "pot_heal_t2", "pot_heal_t2" };
                default: return Array.Empty<string>();
            }
        }

        private void DrinkPotion()
        {
            if (_potions <= 0 || _heroHp >= HeroMaxHp) return;
            _potions--; _heroHp = Mathf.Min(HeroMaxHp, _heroHp + HeroMaxHp * 0.35f);
            _hud.Toast(string.Format(Ui("vaelmora.ui.potion"), _potions), 1.5f);
        }

        // ================================================================ dano / morte
        /// <summary>Testes/capturas: o herói recebe os golpes (reação, som) mas não perde vida.</summary>
        public bool DebugGodMode;
        public float LastHeroDamageTaken { get; private set; }

        public void DamageHero(float amount, Vector3 from)
        {
            if (_invulnT > 0f || Mode == VmMode.Dead || amount <= 0f) return;
            LastHeroDamageTaken = amount;
            if (!DebugGodMode) _heroHp -= amount;
            _heroAnim?.TriggerTimedHitReact(from);
            _audio.Play(Mode == VmMode.Abyss ? _audio.DeepImpact : _audio.Impact, 0.7f);
            _invulnT = 0.4f;
            if (_heroHp <= 0f) Die(Ui("vaelmora.ui.party_down"));
        }

        private VmMode _modeBeforeDeath;
        private bool _deathRewindApplied;

        private void Die(string reason)
        {
            if (Mode == VmMode.Dead) return;
            _modeBeforeDeath = Mode == VmMode.Abyss ? VmMode.Abyss : Mode == VmMode.Arena ? VmMode.Arena : VmMode.Surface;
            Mode = VmMode.Dead;
            _deathRewindApplied = false;
            _deadT = TimeLoopRewindOverlay.DurationSeconds;
            _heroVel = Vector3.zero;
            _vy = 0f;

            if (_heroAnim != null)
            {
                var dc = _heroAnim.GetLoadedClip(HeroMotionState.Dying);
                float fall = HeroAnimationController.GetDeathFallClipSeconds(dc != null ? HeroAnimationController.GetResourceNameOfClip(dc) : "");
                _heroAnim.TriggerDeath(Mathf.Clamp(fall / 1.3f, 1f, 2.4f));
            }
            Banter.Suspended = true;

            string lore = LocalizationCatalog.Get("checkpoint.rewind.line", Lang);
            if (string.IsNullOrWhiteSpace(lore))
                lore = !string.IsNullOrWhiteSpace(reason) ? reason : LocalizationCatalog.T("Retornando ao último Ponto de Controle...", "Returning to last Checkpoint...", Lang);
            TimeLoopRewindOverlay.Play(lore, midRestore: CompleteDeathRewindToCheckpoint);
            _hud?.Toast(lore, 3.2f);
        }

        private void TickDead(float dt)
        {
            _deadT -= dt;
            if (_deadT > 0f) return;
            CompleteDeathRewindToCheckpoint();
        }

        private void CompleteDeathRewindToCheckpoint()
        {
            if (_deathRewindApplied) return;
            _deathRewindApplied = true;

            _heroHp = HeroMaxHp;
            _vy = 0f;
            _heroVel = Vector3.zero;
            _invulnT = 2.5f;
            Banter.Suspended = false;

            if (Session != null)
            {
                Session.TryRewindToLastCheckpoint(out _);
                foreach (var u in Session.PlayerSquad)
                {
                    if (u != null) { u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; }
                }
            }

            if (_modeBeforeDeath == VmMode.Abyss)
            {
                _heroAnim?.ResetAlive(true);
                _aurAnim?.ResetAlive(true);
                _valAnim?.ResetAlive(true);
                RespawnInAbyss();
                return;
            }
            if (_modeBeforeDeath == VmMode.Arena)
            {
                _heroAnim?.ResetAlive(true);
                _aurAnim?.ResetAlive(true);
                _valAnim?.ResetAlive(true);
                RespawnOutsideArena();
                return;
            }

            Vector3 targetRespawn = _respawn.sqrMagnitude > 1f
                ? _respawn
                : VaelMoraVisuals.W(VaelMoraLayout.RestPoint, _heroFoot);

            _hero.position = targetRespawn;
            _heroAnim?.ResetAlive(true);
            _heroAnim?.SetCombatStance(false, false);
            _heroAnim?.SetExplorationLocomotion(0f, false, targetRespawn.y - _heroFoot, 0.1f, 0f);

            if (IsAureliaInParty && _aurelia != null)
            {
                _aurelia.position = targetRespawn + new Vector3(-2f, 0f, -2f);
                _aurAnim?.ResetAlive(true);
            }
            if (_valerius != null)
            {
                _valerius.position = targetRespawn + new Vector3(2f, 0f, -2f);
                _valAnim?.ResetAlive(true);
            }
            if (_camPivot != null)
                _camPivot.position = targetRespawn;

            Mode = VmMode.Surface;
        }

        // ================================================================ estado do mundo
        public void RefreshWorldFromProgress()
        {
            foreach (var g in World.HiddenRouteVisuals) g.SetActive(Progress.ScannerOutpostActivated);
            if (World.EastBridge != null) World.EastBridge.gameObject.SetActive(Progress.EastBridgeShortcutOpen);
            SetLines(World.GoldenLinesTree, Progress.GoldenPathsRevealed, Progress.IsGoldenLineLit(VaelMoraGuardian.GiganteArvore));
            SetLines(World.GoldenLinesSerpent, Progress.GoldenPathsRevealed, Progress.IsGoldenLineLit(VaelMoraGuardian.SerpenteTresCabecas));
            SetLines(World.GoldenLinesSlime, Progress.GoldenPathsRevealed, Progress.IsGoldenLineLit(VaelMoraGuardian.SlimeCosmico));
            for (int i = 0; i < World.KeySocketGlows.Count; i++)
                World.KeySocketGlows[i].sharedMaterial = VaelMoraVisuals.Gold(i < Progress.KeysInserted.Count);
            var portal = World.GateRoot != null ? World.GateRoot.Find("GatePortal_Light") : null;
            if (portal != null) portal.gameObject.SetActive(Progress.GateOpened);
            if (World.TempleDome != null) World.TempleDome.gameObject.SetActive(!Temple.Solved && !Progress.TempleSolved);
        }

        private static void SetLines(List<LineRenderer> lines, bool visible, bool lit)
        {
            foreach (var l in lines)
            {
                l.gameObject.SetActive(visible || lit);
                l.sharedMaterial = VaelMoraVisuals.Gold(lit);
                l.widthMultiplier = lit ? 0.7f : 0.35f;
            }
        }

        private string ZoneLabel(VaelMoraZone z)
        {
            var d = VaelMoraLayout.GetZone(z);
            if (d != null) return LocalizationCatalog.T(d.NamePt, d.NameEn, Lang);
            if (z == VaelMoraZone.RioAcido) return LocalizationCatalog.T("Rio Ácido", "Acid River", Lang);
            if (z == VaelMoraZone.PontesSobreORio) return LocalizationCatalog.T("Pontes sobre o Rio", "Bridges over the River", Lang);
            return "Vael-Mora";
        }

        private string CurrentObjective()
        {
            if (!Progress.ScannerOutpostActivated) return Ui("vaelmora.obj.scanner");
            if (!Progress.AureliaRecruited) return Ui("vaelmora.obj.find_aurelia");
            if (Progress.GateOpened) return Ui("vaelmora.obj.enter_gate");
            if (Progress.KeysOwned >= 3) return Ui("vaelmora.obj.insert_keys");
            var parts = new List<string>();
            if (!Progress.TempleSolved) parts.Add(Ui("vaelmora.obj.temple"));
            if (!Tree.IsResolved) parts.Add(Ui("vaelmora.obj.tree"));
            if (!SerpentFight.IsResolved) parts.Add(Ui("vaelmora.obj.serpent"));
            else if (!Slime.IsResolved) parts.Add(Ui("vaelmora.obj.abyss"));
            return string.Join("\n", parts);
        }

        private void UpdateHudStatus()
        {
            if (_hud == null) return;
            _hud.SetHp(_heroHp / HeroMaxHp);
            var sb = new System.Text.StringBuilder();
            sb.Append(Ui("vaelmora.ui.keys")).Append(' ').Append(Progress.KeysOwned).Append("/3");
            if (Progress.KeysInserted.Count > 0) sb.Append("  (").Append(Progress.KeysInserted.Count).Append(' ').Append(Ui("vaelmora.ui.inserted")).Append(')');
            sb.Append('\n');
            if (Temple.Time.Awakened) sb.Append("[U] ").Append(Temple.IsPast ? Ui("vaelmora.ui.layer_past") : Ui("vaelmora.ui.layer_present")).Append('\n');
            if (Progress.HasAcidImmunity) sb.Append(Ui("vaelmora.ui.immunity")).Append('\n');
            if (Progress.HasMemoriaIntactaAnu) sb.Append(Ui("vaelmora.ui.memory")).Append('\n');
            sb.Append(Ui("vaelmora.ui.potions")).Append(' ').Append(_potions);
            _hud.SetStatus(sb.ToString());
        }
    }
}
