using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Sistema AAA Dupla Perspectiva de Dobra Quântica / Buraco de Minhoca (Piloto + Observador Online 360°):
    /// - Perspectiva do Piloto: túnel curvo Einstein-Rosen em ampulheta (2 camadas dark-field contra-rotativas),
    ///   onda de choque de ignição (_EntryShock), 8 anéis cromáticos Mach (VFX_WarpShockwaveDisc),
    ///   lente gravitacional de núcleo abissal (VFX_WormholePortalLens), dolly-zoom (48° -> 108°..112°) e luzes dinâmicas.
    /// - Perspectiva Externa / Modo Espaço Online (visível por qualquer jogador ao redor em 360°):
    ///   bolha aerodinâmica Alcubierre (VFX_WarpAlcubierreBubble) que abraça o nariz sem lavar o casco,
    ///   2 fitas helicoidais de íons Cherenkov, portais fixos no espaço na Partida e na Chegada,
    ///   3 discos de choque supersônicos + cicatriz de slipstream marcando a direção exata do salto!
    /// - API pronta para rede: OnOnlineWarpVfxEvent, ReceiveRemoteOnlineWarpVfx, RegisterRemoteOnlineShipTransform.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const string WormholeTunnelShaderResource = "Shaders/VFX/VFX_WormholeSpacetime";
        public const string WormholePortalShaderResource = "Shaders/VFX/VFX_WormholePortalLens";
        public const string WarpAlcubierreShaderResource = "Shaders/VFX/VFX_WarpAlcubierreBubble";
        public const string WarpShockwaveShaderResource = "Shaders/VFX/VFX_WarpShockwaveDisc";
        public const string WormholeNebulaTexResource = "Textures/VFX/vfx_wormhole_spacetime_nebula";
        public const string WormholeHorizonTexResource = "Textures/VFX/vfx_wormhole_event_horizon";
        public const string WormholeStreaksTexResource = "Textures/VFX/vfx_wormhole_light_streaks_overlay";
        public const string WormholeOverlayUssResource = "UI/SpaceWormholeOverlay";

        private const int WormholeTransitRingCount = 8;
        private const int ExternalWarpBurstPoolSize = 8;
        private const int ExternalShockwaveRingsPerBurst = 3;
        private const int RemoteWarpRigPoolSize = 6;
        private const int HelixRibbonSegments = 18;

        /// <summary>Disparado sempre que a nave local inicia carga, salta, entra/sai do trânsito ou chega (pronto para envio online).</summary>
        public event Action<SpaceWarpVfxEvent> OnOnlineWarpVfxEvent;

        private sealed class ExternalWarpBurstSlot
        {
            public bool Active;
            public SpaceWarpVfxPhase Phase;
            public float Elapsed;
            public float Duration;
            public float ShipRadius;
            public Vector3 WorldOrigin;
            public Vector3 HeadingDir;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public Color GoldColor;
            public GameObject Root;
            public Transform ApertureTransform;
            public Material ApertureMat;
            public readonly Transform[] ShockRings = new Transform[ExternalShockwaveRingsPerBurst];
            public readonly Material[] ShockMats = new Material[ExternalShockwaveRingsPerBurst];
            public LineRenderer SlipstreamScar;
            public Material ScarMat;
            public Light FlashLight;
        }

        private sealed class RemoteWarpShipRig
        {
            public bool Active;
            public string ShipId;
            public Transform TargetTransform;
            public float ShipRadius;
            public float Intensity;
            public float TargetIntensity;
            public float SpeedFactor;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public Color GoldColor;
            public GameObject BubbleGo;
            public Material BubbleMat;
            public readonly LineRenderer[] HelixRibbons = new LineRenderer[2];
            public readonly Material[] HelixMats = new Material[2];
        }

        private GameObject _wormholeRoot;
        private MeshRenderer _wormholeOuterRenderer;
        private MeshRenderer _wormholeInnerRenderer;
        private Material _wormholeOuterMat;
        private Material _wormholeInnerMat;
        private Transform _wormholePortalTransform;
        private MeshRenderer _wormholePortalRenderer;
        private Material _wormholePortalMat;
        private readonly Transform[] _wormholeTransitRings = new Transform[WormholeTransitRingCount];
        private readonly float[] _wormholeRingPhases = new float[WormholeTransitRingCount];
        private readonly Material[] _wormholeRingMats = new Material[WormholeTransitRingCount];
        private Light _wormholeAheadLight;
        private Light _wormholeRearLight;

        // Camada 360° da nave local (visível de fora em qualquer ângulo!)
        private GameObject _localAlcubierreGo;
        private Material _localAlcubierreMat;
        private readonly LineRenderer[] _localHelixRibbons = new LineRenderer[2];
        private readonly Material[] _localHelixMats = new Material[2];

        // Pool zero-GC de fendas/choques fixos no espaço (partida/chegada/carga) & naves remotas online
        private GameObject _externalWarpPoolRoot;
        private readonly ExternalWarpBurstSlot[] _externalBurstPool = new ExternalWarpBurstSlot[ExternalWarpBurstPoolSize];
        private readonly RemoteWarpShipRig[] _remoteWarpPool = new RemoteWarpShipRig[RemoteWarpRigPoolSize];
        private readonly Dictionary<string, (Transform Transform, float Radius)> _remoteShipRegistry =
            new Dictionary<string, (Transform, float)>(StringComparer.Ordinal);
        private Shader _cachedPortalShader;
        private Shader _cachedAlcubierreShader;
        private Shader _cachedShockwaveShader;
        private Texture2D _cachedHorizonTex;
        private Texture2D _cachedNoiseTex;
        private Mesh _cachedTeardropBubbleMesh;
        private Material _cachedScarBaseMat;

        private bool _wasWarpActiveLastFrame;
        private float _wormholeVisualIntensity;
        private float _wormholeLightFlash;
        private float _wormholePortalPulse;
        private float _wormholeEntryTimer;
        private float _wormholeExitTimer;
        private float _wormholeEntryShockProgress = -0.2f;
        private float _wormholeLastBendX;
        private float _wormholeLastBendY;
        private bool _wormholeWasBaseReturn;
        private float _lastWarpJumpSfxUnscaledTime = -999f;
        private const float WarpJumpSfxCooldownSec = 0.45f;

        public float WormholeVisualIntensity01 => _wormholeVisualIntensity;
        public float WormholeLightFlash01 => _wormholeLightFlash;
        public float WormholePortalPulse01 => _wormholePortalPulse;
        public bool IsWormholeBaseReturn => _wormholeWasBaseReturn;
        public bool HasWormholeRigBuilt => _wormholeRoot != null && _wormholeOuterMat != null && _wormholePortalMat != null;
        public bool HasExternalWarpSystemBuilt => _externalWarpPoolRoot != null && _localAlcubierreGo != null;
        public float WormholeCurvaturePercent => Mathf.Clamp01(_wormholeVisualIntensity) * 99.6f;

        public float WormholeRelativisticFactorC
        {
            get
            {
                if (PhysicsWorld == null || !PhysicsWorld.Ship.WarpActive) return 0f;
                return 1.0f + PhysicsWorld.Telemetry.SpeedMetersPerSec / 220f;
            }
        }

        public string ResolveBasePlanetId()
        {
            string firstBase = _session?.PlanetConquest?.FirstBasePlanetId;
            if (!string.IsNullOrEmpty(firstBase) && PhysicsWorld?.GetBody(firstBase) != null)
                return firstBase;
            return PlanetConquestManager.RecommendedFirstBasePlanetId;
        }

        // ==================== API PÚBLICA MULTIPLAYER / OBSERVADOR EXTERNO ====================

        /// <summary>Registra o Transform de outro jogador online no setor para que sua bolha Alcubierre 360° e fitas acompanhem sua nave.</summary>
        public void RegisterRemoteOnlineShipTransform(string shipId, Transform shipTransform, float shipRadius = 7.5f)
        {
            if (string.IsNullOrWhiteSpace(shipId) || shipTransform == null) return;
            _remoteShipRegistry[shipId] = (shipTransform, Mathf.Max(2f, shipRadius));
        }

        public void UnregisterRemoteOnlineShipTransform(string shipId)
        {
            if (string.IsNullOrWhiteSpace(shipId)) return;
            _remoteShipRegistry.Remove(shipId);
            for (int i = 0; i < _remoteWarpPool.Length; i++)
            {
                var r = _remoteWarpPool[i];
                if (r != null && r.Active && string.Equals(r.ShipId, shipId, StringComparison.Ordinal))
                    r.TargetIntensity = 0f;
            }
        }

        /// <summary>Recebe um evento de Dobra vindo da rede (ou de frota aliada) e exibe o espetáculo 3D completo em coordenadas fixas do mundo.</summary>
        public void ReceiveRemoteOnlineWarpVfx(SpaceWarpVfxEvent evt)
        {
            if (!IsActive || _externalWarpPoolRoot == null) return;

            ResolveWarpAccentPalette(evt.IsBaseReturn, evt.AccentHex, out Color primary, out Color secondary, out Color gold);
            Vector3 worldPos = SpaceOriginOffset + new Vector3(evt.WorldPosition.X, evt.WorldPosition.Y, evt.WorldPosition.Z);
            Vector3 heading = new Vector3(evt.HeadingDir.X, evt.HeadingDir.Y, evt.HeadingDir.Z);
            if (heading.sqrMagnitude < 0.0001f) heading = Vector3.forward;
            heading.Normalize();
            float radius = Mathf.Max(3f, evt.ShipRadius);

            switch (evt.Phase)
            {
                case SpaceWarpVfxPhase.Charge:
                    SpawnExternalWarpBurst(SpaceWarpVfxPhase.Charge, worldPos, heading, radius, primary, secondary, gold);
                    break;
                case SpaceWarpVfxPhase.Departure:
                    SpawnExternalWarpBurst(SpaceWarpVfxPhase.Departure, worldPos, heading, radius, primary, secondary, gold);
                    SetRemoteShipWarpBubbleState(evt.ShipId, 1f, Mathf.Max(1.0f, evt.SpeedRatio01), radius, primary, secondary, gold);
                    break;
                case SpaceWarpVfxPhase.TransitStart:
                case SpaceWarpVfxPhase.TransitUpdate:
                    SetRemoteShipWarpBubbleState(evt.ShipId, 1f, Mathf.Max(1.0f, evt.SpeedRatio01), radius, primary, secondary, gold);
                    break;
                case SpaceWarpVfxPhase.Arrival:
                    SpawnExternalWarpBurst(SpaceWarpVfxPhase.Arrival, worldPos, heading, radius, primary, secondary, gold);
                    SetRemoteShipWarpBubbleState(evt.ShipId, 0f, 0f, radius, primary, secondary, gold);
                    break;
                case SpaceWarpVfxPhase.TransitEnd:
                case SpaceWarpVfxPhase.Cancel:
                    SetRemoteShipWarpBubbleState(evt.ShipId, 0f, 0f, radius, primary, secondary, gold);
                    break;
            }
        }

        private void EmitAndPlayLocalWarpEvent(SpaceWarpVfxPhase phase, bool includeLocalBurst = true)
        {
            if (PhysicsWorld == null) return;
            var ship = PhysicsWorld.Ship;
            CosmicVec3 heading = ship.WarpHeadingWorld.SqrMagnitude > 0.001f ? ship.WarpHeadingWorld : ship.Orientation.Forward;
            float speedRatio = Mathf.Clamp(PhysicsWorld.Telemetry.SpeedMetersPerSec / 650f, 0f, 2.5f);
            var evt = SpaceWarpVfxEvent.Create(
                "player",
                phase,
                ship.Position,
                heading,
                shipRadius: 7.2f,
                speedRatio01: speedRatio,
                isBaseReturn: _wormholeWasBaseReturn);

            if (includeLocalBurst && _externalWarpPoolRoot != null && (phase == SpaceWarpVfxPhase.Charge || phase == SpaceWarpVfxPhase.Departure || phase == SpaceWarpVfxPhase.Arrival))
            {
                ResolveWarpAccentPalette(evt.IsBaseReturn, evt.AccentHex, out Color primary, out Color secondary, out Color gold);
                Vector3 worldPos = _shipRoot != null ? _shipRoot.transform.position : (SpaceOriginOffset + ToV3(ship.Position));
                Vector3 fwd = ToV3(evt.HeadingDir).normalized;
                SpawnExternalWarpBurst(phase, worldPos, fwd, evt.ShipRadius, primary, secondary, gold);
            }

            OnOnlineWarpVfxEvent?.Invoke(evt);
        }

        private static void ResolveWarpAccentPalette(bool isBaseReturn, string accentHex, out Color primary, out Color secondary, out Color gold)
        {
            if (isBaseReturn)
            {
                primary = new Color(1.00f, 0.84f, 0.28f, 1f);     // Ouro Solar ANU
                secondary = new Color(0.24f, 0.90f, 1.00f, 1f);   // Ciano Quântico
                gold = new Color(1.00f, 0.96f, 0.72f, 1f);        // Branco-Ouro
                return;
            }
            primary = new Color(0.22f, 0.92f, 1.00f, 1f);         // Ciano Cherenkov
            if (!string.IsNullOrEmpty(accentHex) && ColorUtility.TryParseHtmlString(accentHex, out Color custom))
                primary = Color.Lerp(primary, custom, 0.55f);
            secondary = new Color(0.68f, 0.30f, 1.00f, 1f);       // Ultravioleta Relativístico
            gold = new Color(1.00f, 0.82f, 0.34f, 1f);            // Ouro Fóton
        }

        public bool TriggerQuantumWarpFromPilotInput(SpaceFlightControlInput pilotInput)
        {
            if (!IsActive || PhysicsWorld == null) return false;

            if (PhysicsWorld.Ship.WarpActive)
            {
                PhysicsWorld.DisengageWarp();
                TriggerWormholeExitBurst();
                CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 7, 1.8f);
                if (!CombatState.IsHullBreached)
                {
                    OnToastMessage?.Invoke(TLocal(
                        "Saída do Buraco de Minhoca concluída — controle manual retomado.",
                        "Exited Wormhole — manual flight control resumed."));
                }
                return true;
            }

            bool hasDirectionalInput =
                Mathf.Abs(pilotInput.ThrottleForward) > 0.08f ||
                Mathf.Abs(pilotInput.StrafeRight) > 0.08f ||
                Mathf.Abs(pilotInput.StrafeUp) > 0.08f ||
                Mathf.Abs(pilotInput.Pitch) > 0.12f ||
                Mathf.Abs(pilotInput.Yaw) > 0.12f;

            if (hasDirectionalInput)
            {
                CosmicVec3 fwd = PhysicsWorld.Ship.Orientation.Forward;
                CosmicVec3 right = PhysicsWorld.Ship.Orientation.Right;
                CosmicVec3 up = PhysicsWorld.Ship.Orientation.Up;

                CosmicVec3 desiredDir =
                    fwd * pilotInput.ThrottleForward +
                    right * (pilotInput.StrafeRight + pilotInput.Yaw * 0.65f) +
                    up * (pilotInput.StrafeUp - pilotInput.Pitch * 0.65f);

                if (desiredDir.SqrMagnitude < 0.01f)
                    desiredDir = fwd;

                _wormholeWasBaseReturn = false;
                PhysicsWorld.TryEngageDirectionalWarp(desiredDir.Normalized, out string dirMsg);
                if (PhysicsWorld.Ship.WarpActive)
                {
                    TriggerWormholeEntryBurst();
                    PlayQuantumWarpStartPhases();
                }
                OnToastMessage?.Invoke(dirMsg);
                return true;
            }

            string chosen = IsAutopilotEngaged ? AutopilotTargetBodyId : PlayerChosenWarpTargetId;
            if (!string.IsNullOrEmpty(chosen) && PhysicsWorld.GetBody(chosen) != null)
            {
                PhysicsWorld.SelectTargetBody(chosen);
                _wormholeWasBaseReturn = string.Equals(chosen, ResolveBasePlanetId(), StringComparison.OrdinalIgnoreCase);
                PhysicsWorld.TryEngageWarpToTarget(out string tgtMsg);
                if (PhysicsWorld.Ship.WarpActive)
                {
                    TriggerWormholeEntryBurst();
                    PlayQuantumWarpStartPhases();
                }
                OnToastMessage?.Invoke(tgtMsg);
                return true;
            }

            string baseId = ResolveBasePlanetId();
            _wormholeWasBaseReturn = true;
            PhysicsWorld.TryEngageWarpToBasePlanet(out string baseMsg, baseId);
            if (PhysicsWorld.Ship.WarpActive)
            {
                TriggerWormholeEntryBurst();
                PlayQuantumWarpStartPhases();
            }
            OnToastMessage?.Invoke(baseMsg);
            return true;
        }

        internal void TriggerWormholeEntryBurst()
        {
            _wormholeEntryTimer = 0.92f;
            _wormholeExitTimer = 0f;
            _wormholeEntryShockProgress = 0.0f;
            _wormholeLightFlash = 0.88f;
            _wormholePortalPulse = 1.0f;
            _cameraShakeTimer = 0.56f;
            _cameraShakePower = 0.38f;
            PlayWarpJumpSfx(volumeScale: 0.56f, pitchJitter: 0.02f);
            EmitAndPlayLocalWarpEvent(SpaceWarpVfxPhase.Departure, includeLocalBurst: true);
            EmitAndPlayLocalWarpEvent(SpaceWarpVfxPhase.TransitStart, includeLocalBurst: false);
        }

        internal void TriggerWormholeExitBurst()
        {
            _wormholeExitTimer = 0.72f;
            _wormholeLightFlash = Mathf.Max(_wormholeLightFlash, 0.78f);
            _wormholePortalPulse = Mathf.Max(_wormholePortalPulse, 0.96f);
            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.38f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.34f);
            PlayWarpJumpSfx(volumeScale: 0.44f, pitchJitter: 0.04f);
            EmitAndPlayLocalWarpEvent(SpaceWarpVfxPhase.Arrival, includeLocalBurst: true);
            EmitAndPlayLocalWarpEvent(SpaceWarpVfxPhase.TransitEnd, includeLocalBurst: false);
        }

        private void PlayWarpJumpSfx(float volumeScale, float pitchJitter)
        {
            if (!Application.isPlaying) return;
            float now = Time.unscaledTime;
            if ((now - _lastWarpJumpSfxUnscaledTime) < WarpJumpSfxCooldownSec) return;
            _lastWarpJumpSfxUnscaledTime = now;
            MysticAudioRuntimeService.PlayGeneral("space_warp_jump", Vector3.zero, volumeScale, is2D: true, pitchJitter: pitchJitter);
        }

        // ==================== CONSTRUÇÃO DO RIG (PILOTO + EXTERNO 360°) ====================

        private void BuildWormholeSpacetimeRig()
        {
            if (_shipRoot == null) return;

            var tunnelShader = Resources.Load<Shader>(WormholeTunnelShaderResource)
                            ?? Shader.Find("PlanetDiscover/VFX/WormholeSpacetime")
                            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Sprites/Default");
            _cachedPortalShader = Resources.Load<Shader>(WormholePortalShaderResource)
                               ?? Shader.Find("PlanetDiscover/VFX/WormholePortalLens")
                               ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                               ?? Shader.Find("Sprites/Default");
            _cachedAlcubierreShader = Resources.Load<Shader>(WarpAlcubierreShaderResource)
                                   ?? Shader.Find("PlanetDiscover/VFX/WarpAlcubierreBubble")
                                   ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                   ?? Shader.Find("Sprites/Default");
            _cachedShockwaveShader = Resources.Load<Shader>(WarpShockwaveShaderResource)
                                  ?? Shader.Find("PlanetDiscover/VFX/WarpShockwaveDisc")
                                  ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                  ?? Shader.Find("Sprites/Default");

            var nebulaTex = Resources.Load<Texture2D>(WormholeNebulaTexResource) ?? CreateSoftSpaceDustTexture();
            _cachedNoiseTex = Resources.Load<Texture2D>("Textures/VFX/vfx_03b_fluid_wisps") ?? nebulaTex;
            _cachedHorizonTex = Resources.Load<Texture2D>(WormholeHorizonTexResource) ?? CreateSoftSpaceDustTexture();
            _cachedTeardropBubbleMesh = BuildAlcubierreTeardropMesh("AlcubierreTeardropBubbleMesh", lonSegs: 28, latSegs: 20);
            _cachedScarBaseMat = _additiveTrailMat ?? _lineMat;

            // --- RIG INTERNO DO PILOTO ---
            _wormholeRoot = new GameObject("WormholeSpacetimeRig3D");
            _wormholeRoot.transform.SetParent(_shipRoot.transform, false);
            _wormholeRoot.transform.localPosition = Vector3.zero;
            _wormholeRoot.transform.localRotation = Quaternion.identity;

            // 1. Túnel Externo em ampulheta dark-field
            Mesh outerMesh = BuildWormholeTunnelMesh("WormholeOuterTunnelMesh", radius: 22.0f, zStart: -28f, zEnd: 148f, radialSegs: 40, axialSegs: 44);
            var outerGo = new GameObject("WormholeSpacetimeTunnel_Outer");
            outerGo.transform.SetParent(_wormholeRoot.transform, false);
            outerGo.AddComponent<MeshFilter>().sharedMesh = outerMesh;
            _wormholeOuterRenderer = outerGo.AddComponent<MeshRenderer>();
            _wormholeOuterRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _wormholeOuterRenderer.receiveShadows = false;
            _wormholeOuterMat = new Material(tunnelShader) { name = "Mat_WormholeSpacetime_Outer" };
            ConfigureWormholeTunnelMaterial(_wormholeOuterMat, nebulaTex, _cachedNoiseTex,
                coreHdr: new Color(2.8f, 3.6f, 4.6f, 1f),
                midHdr: new Color(0.14f, 1.98f, 3.45f, 1f),
                edgeHdr: new Color(1.18f, 0.24f, 2.85f, 1f),
                goldHdr: new Color(3.15f, 2.15f, 0.62f, 1f),
                speed: 3.8f, twist: 2.8f, alpha: 0.90f);
            _wormholeOuterRenderer.sharedMaterial = _wormholeOuterMat;

            // 2. Núcleo Helical Interno contra-rotativo
            Mesh innerMesh = BuildWormholeTunnelMesh("WormholeInnerCoreMesh", radius: 13.4f, zStart: -20f, zEnd: 132f, radialSegs: 32, axialSegs: 34);
            var innerGo = new GameObject("WormholeSpacetimeTunnel_Inner");
            innerGo.transform.SetParent(_wormholeRoot.transform, false);
            innerGo.AddComponent<MeshFilter>().sharedMesh = innerMesh;
            _wormholeInnerRenderer = innerGo.AddComponent<MeshRenderer>();
            _wormholeInnerRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _wormholeInnerRenderer.receiveShadows = false;
            _wormholeInnerMat = new Material(tunnelShader) { name = "Mat_WormholeSpacetime_Inner" };
            ConfigureWormholeTunnelMaterial(_wormholeInnerMat, nebulaTex, _cachedNoiseTex,
                coreHdr: new Color(3.4f, 3.8f, 4.6f, 1f),
                midHdr: new Color(0.32f, 2.30f, 3.60f, 1f),
                edgeHdr: new Color(0.75f, 0.22f, 2.55f, 1f),
                goldHdr: new Color(3.30f, 2.32f, 0.85f, 1f),
                speed: 5.8f, twist: -3.8f, alpha: 0.56f);
            _wormholeInnerRenderer.sharedMaterial = _wormholeInnerMat;

            // 3. Horizonte de Eventos frontal (núcleo abissal + anel duplo de Einstein)
            _wormholePortalMat = CreateWormholePortalMaterial("Mat_WormholeEventHorizonPortal");
            var portalGo = CreateMeshVisualObject("WormholeEventHorizonPortal", _wormholeRoot.transform, GetOrCreateUnitQuadMesh(), _wormholePortalMat);
            portalGo.transform.localPosition = new Vector3(0f, 0f, 76f);
            portalGo.transform.localRotation = Quaternion.identity;
            portalGo.transform.localScale = Vector3.one * 38f;
            _wormholePortalTransform = portalGo.transform;
            _wormholePortalRenderer = portalGo.GetComponent<MeshRenderer>();

            // 4. 8 Anéis Relativísticos Mach (VFX_WarpShockwaveDisc — nítidos com raios Cherenkov!)
            for (int i = 0; i < WormholeTransitRingCount; i++)
            {
                var rMat = new Material(_cachedShockwaveShader) { name = $"Mat_WormholeTransitShock_{i}" };
                if (rMat.HasProperty("_RingRadius")) rMat.SetFloat("_RingRadius", 0.72f);
                if (rMat.HasProperty("_RingWidth")) rMat.SetFloat("_RingWidth", 0.048f);
                if (rMat.HasProperty("_SpokeIntensity")) rMat.SetFloat("_SpokeIntensity", 0.92f);
                if (rMat.HasProperty("_Alpha")) rMat.SetFloat("_Alpha", 0f);

                var ringGo = CreateMeshVisualObject($"WormholeTransitRing_{i}", _wormholeRoot.transform, GetOrCreateUnitQuadMesh(), rMat);
                ringGo.transform.localRotation = Quaternion.identity;

                _wormholeTransitRings[i] = ringGo.transform;
                _wormholeRingPhases[i] = i / (float)WormholeTransitRingCount;
                _wormholeRingMats[i] = rMat;
            }

            // 5. Bolha Alcubierre 360° & 2 Fitas Helicoidais de Íons na nave LOCAL (visível em chase cam e por terceiros!)
            _localAlcubierreMat = CreateAlcubierreBubbleMaterial("Mat_LocalAlcubierreBubble");
            _localAlcubierreGo = CreateMeshVisualObject("LocalShip_AlcubierreBubble360", _wormholeRoot.transform, _cachedTeardropBubbleMesh, _localAlcubierreMat);
            _localAlcubierreGo.transform.localPosition = new Vector3(0f, 0.1f, 0.8f);
            _localAlcubierreGo.transform.localScale = new Vector3(6.8f, 4.6f, 11.4f);

            for (int h = 0; h < 2; h++)
            {
                var rib = CreateHelixRibbon(_wormholeRoot.transform, $"LocalWarpHelix_{h}", out var rMat);
                _localHelixRibbons[h] = rib;
                _localHelixMats[h] = rMat;
            }

            // 6. Luzes Dinâmicas banhando a fuselagem da nave
            var aheadLightGo = new GameObject("WormholeLight_SingularityAhead");
            aheadLightGo.transform.SetParent(_wormholeRoot.transform, false);
            aheadLightGo.transform.localPosition = new Vector3(0f, 2.4f, 14f);
            _wormholeAheadLight = aheadLightGo.AddComponent<Light>();
            _wormholeAheadLight.type = LightType.Point;
            _wormholeAheadLight.color = new Color(0.54f, 0.94f, 1.00f);
            _wormholeAheadLight.intensity = 0f;
            _wormholeAheadLight.range = 48f;
            _wormholeAheadLight.shadows = LightShadows.None;

            var rearLightGo = new GameObject("WormholeLight_WakeBehind");
            rearLightGo.transform.SetParent(_wormholeRoot.transform, false);
            rearLightGo.transform.localPosition = new Vector3(0f, -1.6f, -10f);
            _wormholeRearLight = rearLightGo.AddComponent<Light>();
            _wormholeRearLight.type = LightType.Point;
            _wormholeRearLight.color = new Color(0.76f, 0.36f, 1.00f);
            _wormholeRearLight.intensity = 0f;
            _wormholeRearLight.range = 38f;
            _wormholeRearLight.shadows = LightShadows.None;

            _wormholeRoot.SetActive(false);

            // --- POOL FIXO NO MUNDO PARA PARTIDAS / CHEGADAS / CARGAS & NAVES REMOTAS ONLINE ---
            BuildExternalWarpPools();
        }

        private void BuildExternalWarpPools()
        {
            if (_worldRoot == null) return;
            if (_externalWarpPoolRoot != null) SafeDestroy(_externalWarpPoolRoot);

            _externalWarpPoolRoot = new GameObject("ExternalOnlineWarpVfxPool");
            _externalWarpPoolRoot.transform.SetParent(_worldRoot, false);
            _externalWarpPoolRoot.transform.localPosition = Vector3.zero;

            for (int i = 0; i < ExternalWarpBurstPoolSize; i++)
            {
                var slot = new ExternalWarpBurstSlot();
                slot.Root = new GameObject($"ExternalWarpBurst_{i}");
                slot.Root.transform.SetParent(_externalWarpPoolRoot.transform, false);

                slot.ApertureMat = CreateWormholePortalMaterial($"Mat_ExtWarpAperture_{i}");
                if (slot.ApertureMat != null && slot.ApertureMat.HasProperty("_CoreVoidOpacity"))
                    slot.ApertureMat.SetFloat("_CoreVoidOpacity", 0.88f);
                var apGo = CreateMeshVisualObject("ApertureDisc", slot.Root.transform, GetOrCreateUnitQuadMesh(), slot.ApertureMat);
                slot.ApertureTransform = apGo.transform;

                for (int r = 0; r < ExternalShockwaveRingsPerBurst; r++)
                {
                    var sm = new Material(_cachedShockwaveShader) { name = $"Mat_ExtWarpShock_{i}_{r}" };
                    if (sm.HasProperty("_RingRadius")) sm.SetFloat("_RingRadius", 0.70f);
                    if (sm.HasProperty("_RingWidth")) sm.SetFloat("_RingWidth", 0.055f);
                    if (sm.HasProperty("_SpokeIntensity")) sm.SetFloat("_SpokeIntensity", 1.15f);
                    if (sm.HasProperty("_Alpha")) sm.SetFloat("_Alpha", 0f);
                    var sGo = CreateMeshVisualObject($"MachRing_{r}", slot.Root.transform, GetOrCreateUnitQuadMesh(), sm);
                    slot.ShockRings[r] = sGo.transform;
                    slot.ShockMats[r] = sm;
                }

                // Cicatriz luminosa de slipstream apontando a direção exata que a nave saltou
                var scarGo = new GameObject("SlipstreamScar");
                scarGo.transform.SetParent(slot.Root.transform, false);
                var scarLr = scarGo.AddComponent<LineRenderer>();
                scarLr.useWorldSpace = false;
                scarLr.positionCount = 2;
                scarLr.alignment = LineAlignment.View;
                scarLr.shadowCastingMode = ShadowCastingMode.Off;
                scarLr.receiveShadows = false;
                scarLr.numCapVertices = 4;
                slot.ScarMat = _cachedScarBaseMat != null ? new Material(_cachedScarBaseMat) : null;
                if (slot.ScarMat != null) scarLr.sharedMaterial = slot.ScarMat;
                scarLr.SetPosition(0, Vector3.zero);
                scarLr.SetPosition(1, Vector3.forward * 40f);
                slot.SlipstreamScar = scarLr;

                var lg = new GameObject("FlashLight");
                lg.transform.SetParent(slot.Root.transform, false);
                var lgt = lg.AddComponent<Light>();
                lgt.type = LightType.Point;
                lgt.range = 120f;
                lgt.intensity = 0f;
                lgt.shadows = LightShadows.None;
                slot.FlashLight = lgt;

                slot.Root.SetActive(false);
                _externalBurstPool[i] = slot;
            }

            for (int i = 0; i < RemoteWarpRigPoolSize; i++)
            {
                var rig = new RemoteWarpShipRig();
                rig.BubbleMat = CreateAlcubierreBubbleMaterial($"Mat_RemoteAlcubierre_{i}");
                rig.BubbleGo = CreateMeshVisualObject($"RemoteShip_WarpBubble_{i}", _externalWarpPoolRoot.transform, _cachedTeardropBubbleMesh, rig.BubbleMat);
                rig.BubbleGo.SetActive(false);
                for (int h = 0; h < 2; h++)
                {
                    var rib = CreateHelixRibbon(rig.BubbleGo.transform, $"RemoteHelix_{h}", out var rMat);
                    rig.HelixRibbons[h] = rib;
                    rig.HelixMats[h] = rMat;
                }
                _remoteWarpPool[i] = rig;
            }
        }

        private Material CreateWormholePortalMaterial(string matName)
        {
            var mat = new Material(_cachedPortalShader) { name = matName };
            if (mat.HasProperty("_PortalTex")) mat.SetTexture("_PortalTex", _cachedHorizonTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _cachedHorizonTex);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _cachedHorizonTex);
            if (mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", _cachedNoiseTex);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.28f, 2.35f, 4.20f, 1f));
            if (mat.HasProperty("_AccentColor")) mat.SetColor("_AccentColor", new Color(1.55f, 0.42f, 3.20f, 1f));
            if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", new Color(3.40f, 2.95f, 1.90f, 1f));
            if (mat.HasProperty("_DistortionStrength")) mat.SetFloat("_DistortionStrength", 0.14f);
            if (mat.HasProperty("_ChromaticSplit")) mat.SetFloat("_ChromaticSplit", 0.018f);
            if (mat.HasProperty("_OpenProgress")) mat.SetFloat("_OpenProgress", 0f);
            if (mat.HasProperty("_CoreVoidOpacity")) mat.SetFloat("_CoreVoidOpacity", 0.72f);
            if (mat.HasProperty("_FlashBloom")) mat.SetFloat("_FlashBloom", 0f);
            return mat;
        }

        private Material CreateAlcubierreBubbleMaterial(string matName)
        {
            var mat = new Material(_cachedAlcubierreShader) { name = matName };
            if (mat.HasProperty("_BowColor")) mat.SetColor("_BowColor", new Color(2.6f, 3.8f, 4.8f, 1f));
            if (mat.HasProperty("_MidColor")) mat.SetColor("_MidColor", new Color(0.18f, 1.95f, 3.60f, 1f));
            if (mat.HasProperty("_WakeColor")) mat.SetColor("_WakeColor", new Color(1.35f, 0.28f, 3.10f, 1f));
            if (mat.HasProperty("_GoldColor")) mat.SetColor("_GoldColor", new Color(3.20f, 2.18f, 0.64f, 1f));
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 0f);
            if (mat.HasProperty("_SpeedFactor")) mat.SetFloat("_SpeedFactor", 1f);
            if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 3.2f);
            return mat;
        }

        private LineRenderer CreateHelixRibbon(Transform parent, string objName, out Material mat)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = HelixRibbonSegments;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.widthCurve = AnimationCurve.Linear(0f, 0.36f, 1f, 0.02f);
            mat = _cachedScarBaseMat != null ? new Material(_cachedScarBaseMat) : null;
            if (mat != null) lr.sharedMaterial = mat;
            lr.enabled = false;
            return lr;
        }

        private void SpawnExternalWarpBurst(
            SpaceWarpVfxPhase phase, Vector3 worldPos, Vector3 heading, float shipRadius,
            Color primary, Color secondary, Color gold)
        {
            ExternalWarpBurstSlot chosen = null;
            float oldest = -1f;
            for (int i = 0; i < _externalBurstPool.Length; i++)
            {
                var s = _externalBurstPool[i];
                if (s == null) continue;
                if (!s.Active) { chosen = s; break; }
                float age = s.Duration > 0.001f ? s.Elapsed / s.Duration : 1f;
                if (age > oldest) { oldest = age; chosen = s; }
            }
            if (chosen == null || chosen.Root == null) return;

            chosen.Active = true;
            chosen.Phase = phase;
            chosen.Elapsed = 0f;
            chosen.Duration = phase == SpaceWarpVfxPhase.Charge ? 0.55f
                            : (phase == SpaceWarpVfxPhase.Departure ? 2.40f : 1.75f);
            chosen.ShipRadius = Mathf.Max(4f, shipRadius);
            chosen.WorldOrigin = worldPos;
            chosen.HeadingDir = heading.sqrMagnitude > 0.001f ? heading.normalized : Vector3.forward;
            chosen.PrimaryColor = primary;
            chosen.SecondaryColor = secondary;
            chosen.GoldColor = gold;

            chosen.Root.transform.position = worldPos;
            chosen.Root.transform.rotation = Quaternion.LookRotation(chosen.HeadingDir, Vector3.up);
            chosen.Root.SetActive(true);
            TickSingleExternalBurst(chosen, 0f);
        }

        private void SetRemoteShipWarpBubbleState(
            string shipId, float targetIntensity, float speedFactor, float shipRadius,
            Color primary, Color secondary, Color gold)
        {
            if (string.IsNullOrEmpty(shipId)) return;
            if (!_remoteShipRegistry.TryGetValue(shipId, out var entry) || entry.Transform == null)
                return;

            RemoteWarpShipRig chosen = null;
            for (int i = 0; i < _remoteWarpPool.Length; i++)
            {
                var r = _remoteWarpPool[i];
                if (r != null && r.Active && string.Equals(r.ShipId, shipId, StringComparison.Ordinal))
                {
                    chosen = r;
                    break;
                }
            }
            if (chosen == null)
            {
                if (targetIntensity <= 0.01f) return;
                for (int i = 0; i < _remoteWarpPool.Length; i++)
                {
                    if (_remoteWarpPool[i] != null && !_remoteWarpPool[i].Active)
                    {
                        chosen = _remoteWarpPool[i];
                        break;
                    }
                }
            }
            if (chosen == null) return;

            chosen.Active = true;
            chosen.ShipId = shipId;
            chosen.TargetTransform = entry.Transform;
            chosen.ShipRadius = Mathf.Max(3f, shipRadius > 0.5f ? shipRadius : entry.Radius);
            chosen.TargetIntensity = Mathf.Clamp01(targetIntensity);
            chosen.SpeedFactor = speedFactor;
            chosen.PrimaryColor = primary;
            chosen.SecondaryColor = secondary;
            chosen.GoldColor = gold;
            chosen.BubbleGo.SetActive(true);
        }

        private static void ConfigureWormholeTunnelMaterial(
            Material mat, Texture2D nebulaTex, Texture2D noiseTex,
            Color coreHdr, Color midHdr, Color edgeHdr, Color goldHdr,
            float speed, float twist, float alpha)
        {
            if (mat == null) return;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", nebulaTex);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", nebulaTex);
            if (mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
            if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", coreHdr);
            if (mat.HasProperty("_MidColor")) mat.SetColor("_MidColor", midHdr);
            if (mat.HasProperty("_EdgeColor")) mat.SetColor("_EdgeColor", edgeHdr);
            if (mat.HasProperty("_GoldColor")) mat.SetColor("_GoldColor", goldHdr);
            if (mat.HasProperty("_WarpIntensity")) mat.SetFloat("_WarpIntensity", 0f);
            if (mat.HasProperty("_WarpSpeed")) mat.SetFloat("_WarpSpeed", speed);
            if (mat.HasProperty("_TwistAmount")) mat.SetFloat("_TwistAmount", twist);
            if (mat.HasProperty("_EntryShock")) mat.SetFloat("_EntryShock", -0.2f);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
        }

        private static Mesh BuildWormholeTunnelMesh(string meshName, float radius, float zStart, float zEnd, int radialSegs, int axialSegs)
        {
            int ringVerts = radialSegs + 1;
            var verts = new Vector3[(axialSegs + 1) * ringVerts];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[axialSegs * radialSegs * 6];

            for (int iz = 0; iz <= axialSegs; iz++)
            {
                float v = iz / (float)axialSegs;
                float z = Mathf.Lerp(zStart, zEnd, v);
                for (int ir = 0; ir <= radialSegs; ir++)
                {
                    float u = ir / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ang);
                    float cy = Mathf.Sin(ang);
                    int idx = iz * ringVerts + ir;
                    verts[idx] = new Vector3(cx * radius, cy * radius, z);
                    normals[idx] = new Vector3(-cx, -cy, 0f);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < axialSegs; iz++)
            {
                for (int ir = 0; ir < radialSegs; ir++)
                {
                    int a = iz * ringVerts + ir;
                    int b = a + 1;
                    int c = (iz + 1) * ringVerts + ir;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Malha em gota aerodinâmica Alcubierre (+Z = arco de compressão frontal, -Z = cone de expansão).</summary>
        private static Mesh BuildAlcubierreTeardropMesh(string meshName, int lonSegs, int latSegs)
        {
            int ringVerts = lonSegs + 1;
            var verts = new Vector3[(latSegs + 1) * ringVerts];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[latSegs * lonSegs * 6];

            for (int il = 0; il <= latSegs; il++)
            {
                float v = il / (float)latSegs; // 0 = rear tail (-1), 1 = bow nose (+1)
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, v);
                float sp = Mathf.Sin(phi);
                float cp = Mathf.Cos(phi);
                // Aerodynamic teardrop: rounder compression nose at +Z, sharper trailing Mach cone toward -Z
                float z = sp;
                float taper = sp >= 0f ? 1.0f : Mathf.Lerp(1.0f, 0.36f, -sp);
                float r = cp * taper;
                for (int io = 0; io <= lonSegs; io++)
                {
                    float u = io / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(theta) * r;
                    float y = Mathf.Sin(theta) * r;
                    int idx = il * ringVerts + io;
                    verts[idx] = new Vector3(x, y, z);
                    Vector3 n = new Vector3(Mathf.Cos(theta) * cp, Mathf.Sin(theta) * cp, sp);
                    normals[idx] = n.sqrMagnitude > 0.0001f ? n.normalized : Vector3.forward;
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int ti = 0;
            for (int il = 0; il < latSegs; il++)
            {
                for (int io = 0; io < lonSegs; io++)
                {
                    int a = il * ringVerts + io;
                    int b = a + 1;
                    int c = (il + 1) * ringVerts + io;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        // ==================== ATUALIZAÇÃO POR FRAME ====================

        private void SyncWormholeSpacetimeVisuals(float dt)
        {
            TickExternalWarpPools(dt);
            if (PhysicsWorld == null) return;
            var ship = PhysicsWorld.Ship;
            bool warpNow = ship.WarpActive;

            if (warpNow && !_wasWarpActiveLastFrame)
            {
                if (_wormholeEntryTimer <= 0.01f)
                    TriggerWormholeEntryBurst();
            }
            else if (!warpNow && _wasWarpActiveLastFrame)
            {
                if (_wormholeExitTimer <= 0.01f)
                    TriggerWormholeExitBurst();
            }
            _wasWarpActiveLastFrame = warpNow;

            if (_wormholeEntryTimer > 0f)
                _wormholeEntryTimer = Mathf.Max(0f, _wormholeEntryTimer - dt);
            if (_wormholeExitTimer > 0f)
                _wormholeExitTimer = Mathf.Max(0f, _wormholeExitTimer - dt);
            if (_wormholeEntryShockProgress >= -0.05f && _wormholeEntryShockProgress <= 1.25f)
                _wormholeEntryShockProgress += dt * 2.15f;
            else if (!warpNow)
                _wormholeEntryShockProgress = -0.2f;

            float targetIntensity = warpNow ? 1f : 0f;
            float lerpRate = warpNow ? 6.2f : 3.4f;
            _wormholeVisualIntensity = Mathf.MoveTowards(_wormholeVisualIntensity, targetIntensity, dt * lerpRate);

            // Clarão curto e nítido (zero sopa branca!)
            _wormholeLightFlash = Mathf.MoveTowards(_wormholeLightFlash, 0f, dt * (warpNow ? 2.65f : 2.85f));
            _wormholePortalPulse = Mathf.MoveTowards(_wormholePortalPulse, warpNow ? 0.42f : 0f, dt * 1.65f);

            _wormholeLastBendX = Mathf.Lerp(_wormholeLastBendX, warpNow ? ship.WarpTurnBendX : 0f, Mathf.Clamp01(dt * 6.5f));
            _wormholeLastBendY = Mathf.Lerp(_wormholeLastBendY, warpNow ? ship.WarpTurnBendY : 0f, Mathf.Clamp01(dt * 6.5f));

            bool visible = _wormholeVisualIntensity > 0.008f || _wormholeLightFlash > 0.01f;
            if (_wormholeRoot != null && _wormholeRoot.activeSelf != visible)
                _wormholeRoot.SetActive(visible);

            // Alongamento relativístico sutil da nave (Dobra + Turbo)
            if (_shipVisualPivot != null)
            {
                float stretchZ = 1f + _wormholeVisualIntensity * 0.13f + _wormholeLightFlash * 0.09f + _turboVisualIntensity * 0.075f;
                float pinchXY = 1f - _wormholeVisualIntensity * 0.04f - _turboVisualIntensity * 0.025f;
                _shipVisualPivot.localScale = new Vector3(pinchXY, pinchXY, stretchZ);
            }

            // Túnel de agulhas estelares (intensificado em Turbo e máximo em Dobra)
            if (_warpStreakVfx != null)
            {
                var wem = _warpStreakVfx.emission;
                var wmain = _warpStreakVfx.main;
                var wpr = _warpStreakVfx.GetComponent<ParticleSystemRenderer>();
                if (warpNow || _wormholeVisualIntensity > 0.12f)
                {
                    wem.rateOverTime = Mathf.Lerp(120f, 560f, _wormholeVisualIntensity);
                    wmain.startSpeed = new ParticleSystem.MinMaxCurve(125f, 210f);
                    wmain.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
                    if (wpr != null)
                    {
                        wpr.lengthScale = Mathf.Lerp(4.2f, 15.0f, _wormholeVisualIntensity);
                        wpr.velocityScale = Mathf.Lerp(0.07f, 0.18f, _wormholeVisualIntensity);
                    }
                }
                else
                {
                    float tInt = _turboVisualIntensity;
                    wem.rateOverTime = tInt > 0.04f ? Mathf.Lerp(48f, CombatState.IsWarpSurgeActive ? 290f : 220f, tInt) : 0f;
                    wmain.startSpeed = new ParticleSystem.MinMaxCurve(
                        Mathf.Lerp(55f, 128f, tInt),
                        Mathf.Lerp(95f, 198f, tInt));
                    wmain.startLifetime = new ParticleSystem.MinMaxCurve(
                        Mathf.Lerp(0.32f, 0.24f, tInt),
                        Mathf.Lerp(0.62f, 0.44f, tInt));
                    if (wpr != null)
                    {
                        wpr.lengthScale = Mathf.Lerp(3.2f, 9.8f, tInt);
                        wpr.velocityScale = Mathf.Lerp(0.065f, 0.145f, tInt);
                    }
                }
            }

            if (!visible || _wormholeRoot == null) return;

            ResolveWarpAccentPalette(_wormholeWasBaseReturn, null, out Color primary, out Color secondary, out Color gold);

            float logWarpSurge = warpNow ? Mathf.Log(1f + PhysicsWorld.Telemetry.SpeedMetersPerSec / 400f) : 0f;
            float speedFactor = warpNow ? Mathf.Min(18.0f, 2.8f + logWarpSurge * 2.35f) : 1.9f;

            // Atualiza materiais do túnel 2 camadas (cor adapta se for retorno imperial à Base ou dobra quântica!)
            UpdateTunnelMat(_wormholeOuterMat, _wormholeVisualIntensity, speedFactor, _wormholeLastBendX, _wormholeLastBendY, _wormholeLightFlash, _wormholeEntryShockProgress, primary, secondary, gold);
            UpdateTunnelMat(_wormholeInnerMat, _wormholeVisualIntensity, speedFactor * 1.52f, _wormholeLastBendX * 0.85f, _wormholeLastBendY * 0.85f, _wormholeLightFlash * 0.85f, _wormholeEntryShockProgress - 0.06f, primary, secondary, gold);

            // Bolha Alcubierre 360° & 2 Fitas Helicoidais de Íons na nave local
            if (_localAlcubierreMat != null)
            {
                if (_localAlcubierreMat.HasProperty("_Intensity")) _localAlcubierreMat.SetFloat("_Intensity", Mathf.Clamp01(_wormholeVisualIntensity + _wormholeLightFlash * 0.35f));
                if (_localAlcubierreMat.HasProperty("_SpeedFactor")) _localAlcubierreMat.SetFloat("_SpeedFactor", speedFactor * 0.35f);
                if (_localAlcubierreMat.HasProperty("_MidColor")) _localAlcubierreMat.SetColor("_MidColor", primary * 1.65f);
                if (_localAlcubierreMat.HasProperty("_WakeColor")) _localAlcubierreMat.SetColor("_WakeColor", secondary * 1.55f);
                if (_localAlcubierreMat.HasProperty("_GoldColor")) _localAlcubierreMat.SetColor("_GoldColor", gold * 1.85f);
            }
            UpdateHelixRibbons(_localHelixRibbons, _localHelixMats, radius: 5.6f, length: 16.5f, intensity: _wormholeVisualIntensity, speedFactor: speedFactor, primary: primary, gold: gold);

            // Horizonte de Eventos frontal (núcleo abissal + anel duplo de Einstein nítido)
            if (_wormholePortalTransform != null && _wormholePortalMat != null)
            {
                float portalZ;
                float portalScale;
                if (warpNow && _wormholeEntryTimer > 0.42f)
                {
                    float p = Mathf.Clamp01((0.92f - _wormholeEntryTimer) / 0.50f);
                    portalZ = Mathf.Lerp(46f, 18f, p);
                    portalScale = Mathf.Lerp(10f, 52f, p);
                }
                else
                {
                    portalZ = Mathf.Lerp(78f, 128f, _wormholeVisualIntensity);
                    portalScale = Mathf.Lerp(26f, 54f, _wormholeVisualIntensity) * (1f + _wormholeLightFlash * 0.25f);
                }

                float bendOffsetX = _wormholeLastBendX * 26f * _wormholeVisualIntensity;
                float bendOffsetY = _wormholeLastBendY * 26f * _wormholeVisualIntensity;
                _wormholePortalTransform.localPosition = new Vector3(bendOffsetX, bendOffsetY, portalZ);
                _wormholePortalTransform.localScale = Vector3.one * portalScale;

                if (_wormholePortalMat.HasProperty("_OpenProgress"))
                    _wormholePortalMat.SetFloat("_OpenProgress", Mathf.Max(_wormholeVisualIntensity, _wormholePortalPulse));
                if (_wormholePortalMat.HasProperty("_FlashBloom"))
                    _wormholePortalMat.SetFloat("_FlashBloom", _wormholeLightFlash * 1.15f);
                if (_wormholePortalMat.HasProperty("_RimColor"))
                    _wormholePortalMat.SetColor("_RimColor", primary * 1.95f);
                if (_wormholePortalMat.HasProperty("_AccentColor"))
                    _wormholePortalMat.SetColor("_AccentColor", secondary * 1.65f);
                if (_wormholePortalMat.HasProperty("_CoreColor"))
                    _wormholePortalMat.SetColor("_CoreColor", gold * 1.95f);
            }

            // 8 Anéis Relativísticos Mach (triple chromatic split) deslizando pelo túnel
            float ringTravelSpeed = Mathf.Lerp(0.95f, 2.25f, _wormholeVisualIntensity) + Mathf.Min(3.2f, logWarpSurge * 0.46f);
            for (int i = 0; i < WormholeTransitRingCount; i++)
            {
                var ring = _wormholeTransitRings[i];
                if (ring == null) continue;
                _wormholeRingPhases[i] = (_wormholeRingPhases[i] + dt * ringTravelSpeed) % 1f;
                float p = _wormholeRingPhases[i];
                float depth = 1f - p;
                float zPos = Mathf.Lerp(-26f, 134f, depth);
                float bendX = _wormholeLastBendX * (depth * depth) * 28f * _wormholeVisualIntensity;
                float bendY = _wormholeLastBendY * (depth * depth) * 28f * _wormholeVisualIntensity;
                float ringSize = Mathf.Lerp(38f, 14f, depth * depth) * (0.90f + _wormholeVisualIntensity * 0.25f);

                ring.localPosition = new Vector3(bendX, bendY, zPos);
                ring.localScale = Vector3.one * ringSize;
                ring.localRotation = Quaternion.Euler(0f, 0f, (Time.time * 95f + i * 45f) * (i % 2 == 0 ? 1f : -1f));

                var rMat = _wormholeRingMats[i];
                if (rMat != null)
                {
                    float edgeFade = Mathf.Sin(p * Mathf.PI);
                    float alpha = edgeFade * _wormholeVisualIntensity * 0.85f;
                    if (rMat.HasProperty("_Alpha")) rMat.SetFloat("_Alpha", alpha);
                    if (rMat.HasProperty("_PrimaryColor")) rMat.SetColor("_PrimaryColor", (i % 3 == 1 ? secondary : primary) * 2.1f);
                    if (rMat.HasProperty("_SecondaryColor")) rMat.SetColor("_SecondaryColor", (i % 3 == 1 ? primary : secondary) * 1.6f);
                    if (rMat.HasProperty("_GoldColor")) rMat.SetColor("_GoldColor", gold * 2.1f);
                }
            }

            // Iluminação dinâmica de dobra banhando o casco da nave
            float pulse = 0.86f + Mathf.Sin(Time.time * 21f) * 0.14f;
            if (_wormholeAheadLight != null)
            {
                _wormholeAheadLight.color = primary;
                _wormholeAheadLight.intensity = (_wormholeVisualIntensity * 8.5f + _wormholeLightFlash * 16f) * pulse;
            }
            if (_wormholeRearLight != null)
            {
                _wormholeRearLight.color = secondary;
                _wormholeRearLight.intensity = (_wormholeVisualIntensity * 5.8f + _wormholeLightFlash * 9f) * pulse;
            }
        }

        private void TickExternalWarpPools(float dt)
        {
            for (int i = 0; i < _externalBurstPool.Length; i++)
            {
                var slot = _externalBurstPool[i];
                if (slot != null && slot.Active)
                    TickSingleExternalBurst(slot, dt);
            }

            for (int i = 0; i < _remoteWarpPool.Length; i++)
            {
                var rig = _remoteWarpPool[i];
                if (rig == null || !rig.Active) continue;
                if (rig.TargetTransform == null)
                {
                    rig.Active = false;
                    if (rig.BubbleGo != null) rig.BubbleGo.SetActive(false);
                    continue;
                }
                rig.Intensity = Mathf.MoveTowards(rig.Intensity, rig.TargetIntensity, dt * 4.5f);
                if (rig.Intensity <= 0.005f && rig.TargetIntensity <= 0.005f)
                {
                    rig.Active = false;
                    rig.BubbleGo.SetActive(false);
                    continue;
                }
                rig.BubbleGo.transform.position = rig.TargetTransform.position;
                rig.BubbleGo.transform.rotation = rig.TargetTransform.rotation;
                rig.BubbleGo.transform.localScale = new Vector3(rig.ShipRadius * 1.15f, rig.ShipRadius * 0.85f, rig.ShipRadius * 1.95f);
                if (rig.BubbleMat != null)
                {
                    if (rig.BubbleMat.HasProperty("_Intensity")) rig.BubbleMat.SetFloat("_Intensity", rig.Intensity);
                    if (rig.BubbleMat.HasProperty("_SpeedFactor")) rig.BubbleMat.SetFloat("_SpeedFactor", rig.SpeedFactor);
                    if (rig.BubbleMat.HasProperty("_MidColor")) rig.BubbleMat.SetColor("_MidColor", rig.PrimaryColor * 1.8f);
                    if (rig.BubbleMat.HasProperty("_WakeColor")) rig.BubbleMat.SetColor("_WakeColor", rig.SecondaryColor * 1.6f);
                    if (rig.BubbleMat.HasProperty("_GoldColor")) rig.BubbleMat.SetColor("_GoldColor", rig.GoldColor * 1.85f);
                }
                UpdateHelixRibbons(rig.HelixRibbons, rig.HelixMats, radius: 0.92f, length: 2.8f, intensity: rig.Intensity, speedFactor: rig.SpeedFactor * 2.5f, primary: rig.PrimaryColor, gold: rig.GoldColor);
            }
        }

        private static void TickSingleExternalBurst(ExternalWarpBurstSlot slot, float dt)
        {
            slot.Elapsed += dt;
            float u = Mathf.Clamp01(slot.Elapsed / Mathf.Max(0.1f, slot.Duration));
            if (u >= 1f)
            {
                slot.Active = false;
                slot.Root.SetActive(false);
                return;
            }

            float rad = slot.ShipRadius;
            // Abertura rápida -> sustentação -> cicatrização fechando no espaço!
            float openCurve;
            if (slot.Phase == SpaceWarpVfxPhase.Charge)
                openCurve = Mathf.Sin(u * Mathf.PI);
            else
                openCurve = u < 0.14f ? (u / 0.14f) : Mathf.Pow(1f - (u - 0.14f) / 0.86f, 1.35f);

            if (slot.ApertureTransform != null && slot.ApertureMat != null)
            {
                float apScale = slot.Phase == SpaceWarpVfxPhase.Charge
                    ? Mathf.Lerp(rad * 4.4f, rad * 0.65f, u * u)
                    : Mathf.Lerp(rad * 0.65f, rad * 5.6f, 1f - Mathf.Pow(1f - u, 3f));
                slot.ApertureTransform.localScale = Vector3.one * apScale;
                slot.ApertureTransform.localRotation = Quaternion.Euler(0f, 0f, slot.Elapsed * 140f);
                if (slot.ApertureMat.HasProperty("_OpenProgress")) slot.ApertureMat.SetFloat("_OpenProgress", openCurve);
                if (slot.ApertureMat.HasProperty("_FlashBloom")) slot.ApertureMat.SetFloat("_FlashBloom", Mathf.Max(0f, 1f - u * 4.5f) * 1.6f);
                if (slot.ApertureMat.HasProperty("_RimColor")) slot.ApertureMat.SetColor("_RimColor", slot.PrimaryColor * 2.15f);
                if (slot.ApertureMat.HasProperty("_AccentColor")) slot.ApertureMat.SetColor("_AccentColor", slot.SecondaryColor * 1.75f);
                if (slot.ApertureMat.HasProperty("_CoreColor")) slot.ApertureMat.SetColor("_CoreColor", slot.GoldColor * 2.1f);
            }

            // 3 Discos Mach supersônicos em cascata
            for (int r = 0; r < ExternalShockwaveRingsPerBurst; r++)
            {
                var rt = slot.ShockRings[r];
                var rm = slot.ShockMats[r];
                if (rt == null || rm == null) continue;
                float delay = r * 0.085f;
                float ru = Mathf.Clamp01((u - delay) / Mathf.Max(0.1f, 0.72f - delay));
                bool on = ru > 0.001f && ru < 0.999f;
                rt.gameObject.SetActive(on);
                if (!on) continue;

                float ease = 1f - Mathf.Pow(1f - ru, 2.4f);
                float rScale = slot.Phase == SpaceWarpVfxPhase.Charge
                    ? Mathf.Lerp(rad * 6.5f, rad * 0.4f, ease)
                    : Mathf.Lerp(rad * 1.2f, rad * (8.5f + r * 2.2f), ease);
                float zOff = slot.Phase == SpaceWarpVfxPhase.Departure ? ease * rad * (1.8f + r * 1.5f)
                           : (slot.Phase == SpaceWarpVfxPhase.Arrival ? -ease * rad * (1.4f + r * 1.1f) : 0f);
                rt.localPosition = new Vector3(0f, 0f, zOff);
                rt.localScale = Vector3.one * rScale;
                rt.localRotation = Quaternion.Euler(0f, 0f, (slot.Elapsed * 90f + r * 55f) * (r % 2 == 0 ? 1f : -1f));

                if (rm.HasProperty("_Alpha")) rm.SetFloat("_Alpha", (1f - ru) * 0.95f);
                if (rm.HasProperty("_PrimaryColor")) rm.SetColor("_PrimaryColor", (r == 1 ? slot.SecondaryColor : slot.PrimaryColor) * 2.3f);
                if (rm.HasProperty("_SecondaryColor")) rm.SetColor("_SecondaryColor", (r == 1 ? slot.PrimaryColor : slot.SecondaryColor) * 1.7f);
                if (rm.HasProperty("_GoldColor")) rm.SetColor("_GoldColor", slot.GoldColor * 2.2f);
            }

            // Cicatriz de slipstream marcando a direção exata que a nave saltou!
            if (slot.SlipstreamScar != null)
            {
                bool showScar = slot.Phase != SpaceWarpVfxPhase.Charge;
                slot.SlipstreamScar.enabled = showScar;
                if (showScar)
                {
                    float len = slot.Phase == SpaceWarpVfxPhase.Departure
                        ? Mathf.Lerp(rad * 1.5f, rad * 18.0f, Mathf.Pow(u, 0.55f))
                        : Mathf.Lerp(rad * 12.0f, rad * 1.0f, u);
                    float w = rad * 0.95f * Mathf.Pow(1f - u, 1.4f);
                    slot.SlipstreamScar.startWidth = w;
                    slot.SlipstreamScar.endWidth = w * 0.08f;
                    slot.SlipstreamScar.SetPosition(0, Vector3.zero);
                    slot.SlipstreamScar.SetPosition(1, new Vector3(0f, 0f, slot.Phase == SpaceWarpVfxPhase.Departure ? len : -len));
                    Color c0 = new Color(slot.GoldColor.r, slot.GoldColor.g, slot.GoldColor.b, (1f - u) * 0.92f);
                    Color c1 = new Color(slot.PrimaryColor.r, slot.PrimaryColor.g, slot.PrimaryColor.b, 0f);
                    slot.SlipstreamScar.startColor = c0;
                    slot.SlipstreamScar.endColor = c1;
                }
            }

            if (slot.FlashLight != null)
            {
                slot.FlashLight.color = Color.Lerp(slot.PrimaryColor, slot.GoldColor, Mathf.Clamp01(1f - u * 2.5f));
                slot.FlashLight.range = rad * 18f;
                slot.FlashLight.intensity = Mathf.Pow(1f - u, 2.2f) * (slot.Phase == SpaceWarpVfxPhase.Charge ? 14f : 28f);
            }
        }

        private static void UpdateHelixRibbons(
            LineRenderer[] ribbons, Material[] mats, float radius, float length,
            float intensity, float speedFactor, Color primary, Color gold)
        {
            if (ribbons == null) return;
            bool show = intensity > 0.05f;
            float t = Time.time * (5.2f + speedFactor * 0.6f);
            for (int h = 0; h < ribbons.Length; h++)
            {
                var lr = ribbons[h];
                if (lr == null) continue;
                lr.enabled = show;
                if (!show) continue;
                float phaseOff = h * Mathf.PI;
                for (int s = 0; s < HelixRibbonSegments; s++)
                {
                    float u = s / (float)(HelixRibbonSegments - 1);
                    float ang = u * Mathf.PI * 3.4f - t + phaseOff;
                    float rad = radius * Mathf.Lerp(0.42f, 1.08f, Mathf.Sin(u * Mathf.PI));
                    float z = Mathf.Lerp(length * 0.42f, -length * 0.72f, u);
                    lr.SetPosition(s, new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad, z));
                }
                Color c0 = h == 0
                    ? new Color(primary.r, primary.g, primary.b, intensity * 0.85f)
                    : new Color(gold.r, gold.g, gold.b, intensity * 0.78f);
                Color c1 = new Color(c0.r, c0.g, c0.b, 0f);
                lr.startColor = c0;
                lr.endColor = c1;
            }
        }

        private static void UpdateTunnelMat(
            Material mat, float intensity, float speed, float bendX, float bendY, float flash, float entryShock,
            Color primary, Color secondary, Color gold)
        {
            if (mat == null) return;
            if (mat.HasProperty("_WarpIntensity")) mat.SetFloat("_WarpIntensity", intensity);
            if (mat.HasProperty("_WarpSpeed")) mat.SetFloat("_WarpSpeed", speed);
            if (mat.HasProperty("_TurnBendX")) mat.SetFloat("_TurnBendX", bendX);
            if (mat.HasProperty("_TurnBendY")) mat.SetFloat("_TurnBendY", bendY);
            if (mat.HasProperty("_FlashBloom")) mat.SetFloat("_FlashBloom", flash);
            if (mat.HasProperty("_EntryShock")) mat.SetFloat("_EntryShock", entryShock);
            if (mat.HasProperty("_MidColor")) mat.SetColor("_MidColor", primary * 1.9f);
            if (mat.HasProperty("_EdgeColor")) mat.SetColor("_EdgeColor", secondary * 1.65f);
            if (mat.HasProperty("_GoldColor")) mat.SetColor("_GoldColor", gold * 2.0f);
        }

        private void DeactivateTransientWormholeVfx()
        {
            _wasWarpActiveLastFrame = false;
            _wormholeVisualIntensity = 0f;
            _wormholeLightFlash = 0f;
            _wormholePortalPulse = 0f;
            _wormholeEntryTimer = 0f;
            _wormholeExitTimer = 0f;
            _wormholeEntryShockProgress = -0.2f;
            _turboVisualIntensity = 0f;
            _turboWakeRingCooldown = 0f;
            if (_turboTimeLensGo != null) _turboTimeLensGo.SetActive(false);
            if (_wormholeRoot != null) _wormholeRoot.SetActive(false);
            if (_shipVisualPivot != null) _shipVisualPivot.localScale = Vector3.one;

            if (_externalBurstPool != null)
            {
                for (int i = 0; i < _externalBurstPool.Length; i++)
                {
                    var s = _externalBurstPool[i];
                    if (s == null) continue;
                    s.Active = false;
                    s.Elapsed = 0f;
                    if (s.Root != null) s.Root.SetActive(false);
                }
            }
            if (_remoteWarpPool != null)
            {
                for (int i = 0; i < _remoteWarpPool.Length; i++)
                {
                    var rig = _remoteWarpPool[i];
                    if (rig == null) continue;
                    rig.Active = false;
                    rig.Intensity = 0f;
                    rig.TargetIntensity = 0f;
                    if (rig.BubbleGo != null) rig.BubbleGo.SetActive(false);
                }
            }
        }

        private void ClearWormholeSpacetimeResources()
        {
            if (_externalBurstPool != null)
            {
                for (int i = 0; i < _externalBurstPool.Length; i++)
                {
                    var s = _externalBurstPool[i];
                    if (s == null) continue;
                    SafeDestroy(s.ApertureMat);
                    SafeDestroy(s.ScarMat);
                    for (int r = 0; r < s.ShockMats.Length; r++) SafeDestroy(s.ShockMats[r]);
                    s.Active = false;
                    _externalBurstPool[i] = null;
                }
            }
            if (_remoteWarpPool != null)
            {
                for (int i = 0; i < _remoteWarpPool.Length; i++)
                {
                    var rig = _remoteWarpPool[i];
                    if (rig == null) continue;
                    SafeDestroy(rig.BubbleMat);
                    for (int h = 0; h < rig.HelixMats.Length; h++) SafeDestroy(rig.HelixMats[h]);
                    rig.Active = false;
                    _remoteWarpPool[i] = null;
                }
            }
            SafeDestroy(_externalWarpPoolRoot);
            _externalWarpPoolRoot = null;
            if (_wormholeOuterRenderer != null)
            {
                var mf = _wormholeOuterRenderer.GetComponent<MeshFilter>();
                if (mf != null) SafeDestroy(mf.sharedMesh);
            }
            if (_wormholeInnerRenderer != null)
            {
                var mf = _wormholeInnerRenderer.GetComponent<MeshFilter>();
                if (mf != null) SafeDestroy(mf.sharedMesh);
            }
            SafeDestroy(_wormholeOuterMat); _wormholeOuterMat = null;
            SafeDestroy(_wormholeInnerMat); _wormholeInnerMat = null;
            SafeDestroy(_wormholePortalMat); _wormholePortalMat = null;
            SafeDestroy(_localAlcubierreMat); _localAlcubierreMat = null;
            for (int i = 0; i < _wormholeRingMats.Length; i++)
            {
                SafeDestroy(_wormholeRingMats[i]);
                _wormholeRingMats[i] = null;
            }
            for (int h = 0; h < _localHelixMats.Length; h++)
            {
                SafeDestroy(_localHelixMats[h]);
                _localHelixMats[h] = null;
            }
            SafeDestroy(_cachedTeardropBubbleMesh);
            _cachedTeardropBubbleMesh = null;
            _remoteShipRegistry.Clear();
        }

        private void ComputeWormholeCameraParams(float speedRatio, out float extraFollowDist, out float targetFov, out float subtleRumble)
        {
            float baseFov = Mathf.Lerp(60f, 72f, speedRatio);
            float turbo = _turboVisualIntensity;
            if (_wormholeVisualIntensity <= 0.01f && _wormholeEntryTimer <= 0.01f)
            {
                // Soco dinâmico de FOV, leve afastamento e vibração sutil durante Turbo ([B] / [4])
                extraFollowDist = turbo * 1.85f;
                targetFov = baseFov + turbo * 10.5f;
                subtleRumble = turbo * 0.036f;
                return;
            }

            float entryPhase = 1f - Mathf.Clamp01(_wormholeEntryTimer / 0.92f);
            float logBoost = PhysicsWorld != null && PhysicsWorld.Ship.WarpActive
                ? Mathf.Min(12f, Mathf.Log(1f + PhysicsWorld.Telemetry.SpeedMetersPerSec / 900f) * 3.2f)
                : 0f;
            float warpFov;
            if (PhysicsWorld != null && PhysicsWorld.Ship.WarpActive && _wormholeEntryTimer > 0.72f)
            {
                warpFov = 48f; // Implosão gravitacional dramática antes de romper a barreira da luz!
            }
            else
            {
                float burstFov = Mathf.Lerp(108f, 96f, Mathf.Clamp01((entryPhase - 0.22f) / 0.78f));
                warpFov = Mathf.Min(112f, burstFov + logBoost + _wormholeLightFlash * 4.5f);
            }

            targetFov = Mathf.Lerp(baseFov + turbo * 10.5f, warpFov, _wormholeVisualIntensity);
            extraFollowDist = Mathf.Lerp(turbo * 1.85f, 5.2f + logBoost * 0.24f, _wormholeVisualIntensity) + _wormholeLightFlash * 1.6f;
            subtleRumble = Mathf.Max(turbo * 0.036f, _wormholeVisualIntensity * (0.085f + logBoost * 0.009f));
        }
    }
}
