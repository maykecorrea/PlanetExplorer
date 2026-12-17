using System;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Simulação cinematográfica 3D de Buraco de Minhoca (Einstein-Rosen / Hiperespaço AAA)
    /// e despachante inteligente do [TAB]:
    /// - Segurando direção (W/A/S/D/Espaço/Ctrl/Setas) + [TAB] -> Dobra Livre na direção escolhida!
    /// - Pressionando [TAB] sem direcionar -> Dobra direta para o Planeta Base!
    /// - Túnel 3D curvo em tempo real (2 camadas contra-rotativas), lente gravitacional de horizonte
    ///   de eventos (VFX_WormholePortalLens), 6 anéis relativísticos, clarão "o mundo vira luz",
    ///   dolly-zoom cinematográfico de FOV (52° -> 104°) e iluminação dinâmica no casco da nave.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const string WormholeTunnelShaderResource = "Shaders/VFX/VFX_WormholeSpacetime";
        public const string WormholePortalShaderResource = "Shaders/VFX/VFX_WormholePortalLens";
        public const string WormholeNebulaTexResource = "Textures/VFX/vfx_wormhole_spacetime_nebula";
        public const string WormholeHorizonTexResource = "Textures/VFX/vfx_wormhole_event_horizon";
        public const string WormholeStreaksTexResource = "Textures/VFX/vfx_wormhole_light_streaks_overlay";
        public const string WormholeOverlayUssResource = "UI/SpaceWormholeOverlay";

        private const int WormholeTransitRingCount = 6;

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

        private bool _wasWarpActiveLastFrame;
        private float _wormholeVisualIntensity;
        private float _wormholeLightFlash;
        private float _wormholePortalPulse;
        private float _wormholeEntryTimer;
        private float _wormholeExitTimer;
        private float _wormholeLastBendX;
        private float _wormholeLastBendY;
        private bool _wormholeWasBaseReturn;

        public float WormholeVisualIntensity01 => _wormholeVisualIntensity;
        public float WormholeLightFlash01 => _wormholeLightFlash;
        public float WormholePortalPulse01 => _wormholePortalPulse;
        public bool IsWormholeBaseReturn => _wormholeWasBaseReturn;
        public bool HasWormholeRigBuilt => _wormholeRoot != null && _wormholeOuterMat != null && _wormholePortalMat != null;
        public float WormholeCurvaturePercent => Mathf.Clamp01(_wormholeVisualIntensity) * 99.6f;

        public float WormholeRelativisticFactorC
        {
            get
            {
                if (PhysicsWorld == null || !PhysicsWorld.Ship.WarpActive) return 0f;
                // Cresce continuamente rumo ao infinito junto com a velocidade real da Dobra (sem teto!)
                return 1.0f + PhysicsWorld.Telemetry.SpeedMetersPerSec / 220f;
            }
        }

        /// <summary>
        /// Resolve o ID do Planeta Base do jogador (primeira base conquistada ou Terra Nova padrão).
        /// </summary>
        public string ResolveBasePlanetId()
        {
            string firstBase = _session?.PlanetConquest?.FirstBasePlanetId;
            if (!string.IsNullOrEmpty(firstBase) && PhysicsWorld?.GetBody(firstBase) != null)
                return firstBase;
            return PlanetConquestManager.RecommendedFirstBasePlanetId;
        }

        /// <summary>
        /// Despachante oficial do [TAB] / [6] durante voo espacial:
        /// - Se já estiver em dobra: sai do Buraco de Minhoca com clarão de reentrada.
        /// - Se o piloto estiver pressionando direção (W/A/S/D/Espaço/Ctrl/Setas/Analógico): dobra livre nessa direção!
        /// - Se o piloto apertar [TAB] sem direcionar: dobra direta para o Planeta Base!
        /// </summary>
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

            // Sem direcionamento + alvo escolhido no Mapa do Universo (ou piloto automático ativo): dobra até esse alvo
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

            // Sem direcionamento: [TAB] retorna diretamente para o Planeta Base!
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
            _wormholeEntryTimer = 0.85f;
            _wormholeExitTimer = 0f;
            _wormholeLightFlash = 1.0f;
            _wormholePortalPulse = 1.0f;
            _cameraShakeTimer = 0.52f;
            _cameraShakePower = 0.36f;
        }

        internal void TriggerWormholeExitBurst()
        {
            _wormholeExitTimer = 0.62f;
            _wormholeLightFlash = Mathf.Max(_wormholeLightFlash, 0.88f);
            _wormholePortalPulse = Mathf.Max(_wormholePortalPulse, 0.92f);
            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.34f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.32f);
        }

        private void BuildWormholeSpacetimeRig()
        {
            if (_shipRoot == null) return;

            _wormholeRoot = new GameObject("WormholeSpacetimeRig3D");
            _wormholeRoot.transform.SetParent(_shipRoot.transform, false);
            _wormholeRoot.transform.localPosition = Vector3.zero;
            _wormholeRoot.transform.localRotation = Quaternion.identity;

            var tunnelShader = Resources.Load<Shader>(WormholeTunnelShaderResource)
                            ?? Shader.Find("PlanetDiscover/VFX/WormholeSpacetime")
                            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Sprites/Default");
            var portalShader = Resources.Load<Shader>(WormholePortalShaderResource)
                            ?? Shader.Find("PlanetDiscover/VFX/WormholePortalLens")
                            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Sprites/Default");

            var nebulaTex = Resources.Load<Texture2D>(WormholeNebulaTexResource) ?? CreateSoftSpaceDustTexture();
            var noiseTex = Resources.Load<Texture2D>("Textures/VFX/vfx_03b_fluid_wisps") ?? nebulaTex;
            var horizonTex = Resources.Load<Texture2D>(WormholeHorizonTexResource) ?? CreateSoftSpaceDustTexture();
            var ringTex = Resources.Load<Texture2D>("Textures/VFX/vfx_07b_shockwave_ring") ?? horizonTex;

            // 1. Túnel Externo do Buraco de Minhoca (envolve a nave e a câmera em 360°)
            Mesh outerMesh = BuildWormholeTunnelMesh("WormholeOuterTunnelMesh", radius: 20.5f, zStart: -28f, zEnd: 140f, radialSegs: 36, axialSegs: 42);
            var outerGo = new GameObject("WormholeSpacetimeTunnel_Outer");
            outerGo.transform.SetParent(_wormholeRoot.transform, false);
            outerGo.AddComponent<MeshFilter>().sharedMesh = outerMesh;
            _wormholeOuterRenderer = outerGo.AddComponent<MeshRenderer>();
            _wormholeOuterRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _wormholeOuterRenderer.receiveShadows = false;
            _wormholeOuterMat = new Material(tunnelShader) { name = "Mat_WormholeSpacetime_Outer" };
            ConfigureWormholeTunnelMaterial(_wormholeOuterMat, nebulaTex, noiseTex,
                coreHdr: new Color(3.2f, 3.8f, 4.6f, 1f),
                midHdr: new Color(0.18f, 1.95f, 3.30f, 1f),
                edgeHdr: new Color(1.22f, 0.34f, 2.75f, 1f),
                goldHdr: new Color(3.10f, 2.05f, 0.72f, 1f),
                speed: 3.4f, twist: 2.5f, alpha: 0.94f);
            _wormholeOuterRenderer.sharedMaterial = _wormholeOuterMat;

            // 2. Núcleo Helical Interno contra-rotativo (profundidade volumétrica dupla!)
            Mesh innerMesh = BuildWormholeTunnelMesh("WormholeInnerCoreMesh", radius: 12.6f, zStart: -20f, zEnd: 126f, radialSegs: 28, axialSegs: 32);
            var innerGo = new GameObject("WormholeSpacetimeTunnel_Inner");
            innerGo.transform.SetParent(_wormholeRoot.transform, false);
            innerGo.AddComponent<MeshFilter>().sharedMesh = innerMesh;
            _wormholeInnerRenderer = innerGo.AddComponent<MeshRenderer>();
            _wormholeInnerRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _wormholeInnerRenderer.receiveShadows = false;
            _wormholeInnerMat = new Material(tunnelShader) { name = "Mat_WormholeSpacetime_Inner" };
            ConfigureWormholeTunnelMaterial(_wormholeInnerMat, nebulaTex, noiseTex,
                coreHdr: new Color(3.6f, 3.9f, 4.5f, 1f),
                midHdr: new Color(0.42f, 2.25f, 3.50f, 1f),
                edgeHdr: new Color(0.68f, 0.28f, 2.35f, 1f),
                goldHdr: new Color(3.40f, 2.35f, 0.95f, 1f),
                speed: 5.2f, twist: -3.6f, alpha: 0.58f);
            _wormholeInnerRenderer.sharedMaterial = _wormholeInnerMat;

            // 3. Portal de Lente Gravitacional (Anel de Einstein no horizonte frontal)
            var portalGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            portalGo.name = "WormholeEventHorizonPortal";
            SafeDestroy(portalGo.GetComponent<Collider>());
            portalGo.transform.SetParent(_wormholeRoot.transform, false);
            portalGo.transform.localPosition = new Vector3(0f, 0f, 64f);
            portalGo.transform.localRotation = Quaternion.identity;
            portalGo.transform.localScale = Vector3.one * 34f;
            _wormholePortalTransform = portalGo.transform;
            _wormholePortalRenderer = portalGo.GetComponent<MeshRenderer>();
            _wormholePortalRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _wormholePortalRenderer.receiveShadows = false;
            _wormholePortalMat = new Material(portalShader) { name = "Mat_WormholeEventHorizonPortal" };
            if (_wormholePortalMat.HasProperty("_PortalTex")) _wormholePortalMat.SetTexture("_PortalTex", horizonTex);
            if (_wormholePortalMat.HasProperty("_MainTex")) _wormholePortalMat.SetTexture("_MainTex", horizonTex);
            if (_wormholePortalMat.HasProperty("_BaseMap")) _wormholePortalMat.SetTexture("_BaseMap", horizonTex);
            if (_wormholePortalMat.HasProperty("_NoiseTex")) _wormholePortalMat.SetTexture("_NoiseTex", noiseTex);
            if (_wormholePortalMat.HasProperty("_RimColor")) _wormholePortalMat.SetColor("_RimColor", new Color(1.65f, 2.85f, 4.20f, 1f));
            if (_wormholePortalMat.HasProperty("_CoreColor")) _wormholePortalMat.SetColor("_CoreColor", new Color(3.60f, 3.95f, 4.60f, 1f));
            if (_wormholePortalMat.HasProperty("_DistortionStrength")) _wormholePortalMat.SetFloat("_DistortionStrength", 0.12f);
            if (_wormholePortalMat.HasProperty("_ChromaticSplit")) _wormholePortalMat.SetFloat("_ChromaticSplit", 0.016f);
            if (_wormholePortalMat.HasProperty("_OpenProgress")) _wormholePortalMat.SetFloat("_OpenProgress", 0f);
            if (_wormholePortalMat.HasProperty("_FlashBloom")) _wormholePortalMat.SetFloat("_FlashBloom", 0f);
            _wormholePortalRenderer.sharedMaterial = _wormholePortalMat;

            // 4. 6 Anéis Relativísticos de Compressão passando continuamente pela nave
            Color[] ringPalette =
            {
                new Color(0.28f, 0.94f, 1.00f, 0.92f),
                new Color(0.76f, 0.42f, 1.00f, 0.88f),
                new Color(1.00f, 0.84f, 0.36f, 0.86f)
            };
            for (int i = 0; i < WormholeTransitRingCount; i++)
            {
                var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ringGo.name = $"WormholeTransitRing_{i}";
                SafeDestroy(ringGo.GetComponent<Collider>());
                ringGo.transform.SetParent(_wormholeRoot.transform, false);
                ringGo.transform.localRotation = Quaternion.identity;

                var mr = ringGo.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var rMat = SkillWorldVfx.MaterialFor(ringTex, additive: true);
                Color col = ringPalette[i % ringPalette.Length];
                if (rMat != null)
                {
                    if (rMat.HasProperty("_BaseColor")) rMat.SetColor("_BaseColor", col);
                    if (rMat.HasProperty("_Color")) rMat.SetColor("_Color", col);
                }
                mr.sharedMaterial = rMat;

                _wormholeTransitRings[i] = ringGo.transform;
                _wormholeRingPhases[i] = i / (float)WormholeTransitRingCount;
                _wormholeRingMats[i] = rMat;
            }

            // 5. Luzes Dinâmicas de Reflexo do Buraco de Minhoca no Casco da Nave
            var aheadLightGo = new GameObject("WormholeLight_SingularityAhead");
            aheadLightGo.transform.SetParent(_wormholeRoot.transform, false);
            aheadLightGo.transform.localPosition = new Vector3(0f, 2.2f, 14f);
            _wormholeAheadLight = aheadLightGo.AddComponent<Light>();
            _wormholeAheadLight.type = LightType.Point;
            _wormholeAheadLight.color = new Color(0.62f, 0.94f, 1.00f);
            _wormholeAheadLight.intensity = 0f;
            _wormholeAheadLight.range = 42f;
            _wormholeAheadLight.shadows = LightShadows.None;

            var rearLightGo = new GameObject("WormholeLight_WakeBehind");
            rearLightGo.transform.SetParent(_wormholeRoot.transform, false);
            rearLightGo.transform.localPosition = new Vector3(0f, -1.5f, -9f);
            _wormholeRearLight = rearLightGo.AddComponent<Light>();
            _wormholeRearLight.type = LightType.Point;
            _wormholeRearLight.color = new Color(0.76f, 0.44f, 1.00f);
            _wormholeRearLight.intensity = 0f;
            _wormholeRearLight.range = 34f;
            _wormholeRearLight.shadows = LightShadows.None;

            _wormholeRoot.SetActive(false);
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
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
        }

        /// <summary>
        /// Constrói um cilindro tubular aberto voltado para dentro (eixo +Z = frente da nave)
        /// com UVs contínuos (u = ângulo circunferencial, v = profundidade 0 atrás -> 1 horizonte frontal).
        /// </summary>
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
                    normals[idx] = new Vector3(-cx, -cy, 0f); // voltado para o interior do túnel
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

        private void SyncWormholeSpacetimeVisuals(float dt)
        {
            if (PhysicsWorld == null) return;
            var ship = PhysicsWorld.Ship;
            bool warpNow = ship.WarpActive;

            // Detecta transições automáticas de entrada/saída (ex.: Engage via API ou saída por chegada/freio)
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

            float targetIntensity = warpNow ? 1f : 0f;
            float lerpRate = warpNow ? 5.6f : 3.2f;
            _wormholeVisualIntensity = Mathf.MoveTowards(_wormholeVisualIntensity, targetIntensity, dt * lerpRate);

            // Decaimento suave do clarão "o mundo vira luz" e do pulso de horizonte de eventos
            _wormholeLightFlash = Mathf.MoveTowards(_wormholeLightFlash, 0f, dt * (warpNow ? 1.85f : 2.15f));
            _wormholePortalPulse = Mathf.MoveTowards(_wormholePortalPulse, warpNow ? 0.32f : 0f, dt * 1.45f);

            // Suaviza curvatura do túnel 3D conforme o piloto dobra o espaço-tempo
            _wormholeLastBendX = Mathf.Lerp(_wormholeLastBendX, warpNow ? ship.WarpTurnBendX : 0f, Mathf.Clamp01(dt * 6f));
            _wormholeLastBendY = Mathf.Lerp(_wormholeLastBendY, warpNow ? ship.WarpTurnBendY : 0f, Mathf.Clamp01(dt * 6f));

            bool visible = _wormholeVisualIntensity > 0.008f || _wormholeLightFlash > 0.01f;
            if (_wormholeRoot != null && _wormholeRoot.activeSelf != visible)
                _wormholeRoot.SetActive(visible);

            // Alongamento relativístico sutil da nave durante o salto + retorno elástico limpo
            if (_shipVisualPivot != null)
            {
                float stretchZ = 1f + _wormholeVisualIntensity * 0.11f + _wormholeLightFlash * 0.10f;
                float pinchXY = 1f - _wormholeVisualIntensity * 0.03f;
                _shipVisualPivot.localScale = new Vector3(pinchXY, pinchXY, stretchZ);
            }

            // Supercharge no túnel de estrelas-luz durante o Buraco de Minhoca
            if (_warpStreakVfx != null)
            {
                var wem = _warpStreakVfx.emission;
                var wmain = _warpStreakVfx.main;
                var wpr = _warpStreakVfx.GetComponent<ParticleSystemRenderer>();
                if (warpNow || _wormholeVisualIntensity > 0.15f)
                {
                    wem.rateOverTime = Mathf.Lerp(110f, 520f, _wormholeVisualIntensity);
                    wmain.startSpeed = new ParticleSystem.MinMaxCurve(110f, 185f);
                    wmain.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
                    if (wpr != null)
                    {
                        wpr.lengthScale = Mathf.Lerp(3.5f, 12.5f, _wormholeVisualIntensity);
                        wpr.velocityScale = Mathf.Lerp(0.065f, 0.15f, _wormholeVisualIntensity);
                    }
                }
                else
                {
                    float throttle = ship.CurrentThrottleNormalized;
                    wem.rateOverTime = CombatState.IsWarpSurgeActive ? 115f : (throttle > 1.05f ? 52f : 0f);
                    wmain.startSpeed = new ParticleSystem.MinMaxCurve(55f, 95f);
                    wmain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
                    if (wpr != null)
                    {
                        wpr.lengthScale = 3.2f;
                        wpr.velocityScale = 0.065f;
                    }
                }
            }

            if (!visible || _wormholeRoot == null) return;

            // Escala logarítmica contínua com a velocidade infinita da Dobra (quanto mais rápido, mais intenso o túnel!)
            float logWarpSurge = warpNow
                ? Mathf.Log(1f + PhysicsWorld.Telemetry.SpeedMetersPerSec / 420f)
                : 0f;
            float speedFactor = warpNow
                ? Mathf.Min(16.0f, 2.4f + logWarpSurge * 2.15f)
                : 1.8f;

            // Atualiza materiais das 2 camadas do túnel 3D curvo
            UpdateTunnelMat(_wormholeOuterMat, _wormholeVisualIntensity, speedFactor, _wormholeLastBendX, _wormholeLastBendY, _wormholeLightFlash);
            UpdateTunnelMat(_wormholeInnerMat, _wormholeVisualIntensity, speedFactor * 1.45f, _wormholeLastBendX * 0.85f, _wormholeLastBendY * 0.85f, _wormholeLightFlash * 1.15f);

            // Portal de Lente Gravitacional: abre diante do nariz, avança na travessia e pulsa no horizonte distante
            if (_wormholePortalTransform != null && _wormholePortalMat != null)
            {
                float portalZ;
                float portalScale;
                if (warpNow && _wormholeEntryTimer > 0.35f)
                {
                    // Fase de entrada: portal se abre à frente e engole a nave!
                    float p = Mathf.Clamp01((0.85f - _wormholeEntryTimer) / 0.50f);
                    portalZ = Mathf.Lerp(42f, 12f, p);
                    portalScale = Mathf.Lerp(12f, 52f, p);
                }
                else
                {
                    // Durante o túnel: lente gravitacional luminosa guia o horizonte do buraco de minhoca
                    portalZ = Mathf.Lerp(64f, 118f, _wormholeVisualIntensity);
                    portalScale = Mathf.Lerp(26f, 54f, _wormholeVisualIntensity) * (1f + _wormholeLightFlash * 0.45f);
                }

                float bendOffsetX = _wormholeLastBendX * 22f * _wormholeVisualIntensity;
                float bendOffsetY = _wormholeLastBendY * 22f * _wormholeVisualIntensity;
                _wormholePortalTransform.localPosition = new Vector3(bendOffsetX, bendOffsetY, portalZ);
                _wormholePortalTransform.localScale = Vector3.one * portalScale;

                if (_wormholePortalMat.HasProperty("_OpenProgress"))
                    _wormholePortalMat.SetFloat("_OpenProgress", Mathf.Max(_wormholeVisualIntensity, _wormholePortalPulse));
                if (_wormholePortalMat.HasProperty("_FlashBloom"))
                    _wormholePortalMat.SetFloat("_FlashBloom", _wormholeLightFlash * 1.65f);
            }

            // 6 Anéis Relativísticos deslizando cada vez mais rápido conforme a velocidade cresce ao infinito
            float ringTravelSpeed = Mathf.Lerp(0.85f, 1.95f, _wormholeVisualIntensity) + Mathf.Min(2.8f, logWarpSurge * 0.42f);
            for (int i = 0; i < WormholeTransitRingCount; i++)
            {
                var ring = _wormholeTransitRings[i];
                if (ring == null) continue;
                _wormholeRingPhases[i] = (_wormholeRingPhases[i] + dt * ringTravelSpeed) % 1f;
                float p = _wormholeRingPhases[i]; // 0 = horizonte distante, 1 = atrás da câmera
                float depth = 1f - p;
                float zPos = Mathf.Lerp(-26f, 125f, depth);
                float bendX = _wormholeLastBendX * (depth * depth) * 24f * _wormholeVisualIntensity;
                float bendY = _wormholeLastBendY * (depth * depth) * 24f * _wormholeVisualIntensity;
                float ringSize = Mathf.Lerp(34f, 15f, depth * depth) * (0.85f + _wormholeVisualIntensity * 0.25f);

                ring.localPosition = new Vector3(bendX, bendY, zPos);
                ring.localScale = Vector3.one * ringSize;
                ring.localRotation = Quaternion.Euler(0f, 0f, (Time.time * 75f + i * 60f) * (i % 2 == 0 ? 1f : -1f));

                var rMat = _wormholeRingMats[i];
                if (rMat != null)
                {
                    float edgeFade = Mathf.Sin(p * Mathf.PI);
                    float alpha = edgeFade * _wormholeVisualIntensity * 0.72f;
                    Color baseCol = i % 3 == 0
                        ? new Color(0.28f, 0.95f, 1.00f, alpha)
                        : (i % 3 == 1 ? new Color(0.76f, 0.42f, 1.00f, alpha) : new Color(1.00f, 0.84f, 0.36f, alpha));
                    if (rMat.HasProperty("_BaseColor")) rMat.SetColor("_BaseColor", baseCol);
                    if (rMat.HasProperty("_Color")) rMat.SetColor("_Color", baseCol);
                }
            }

            // Iluminação dinâmica de buraco de minhoca banhando a fuselagem da nave
            float pulse = 0.85f + Mathf.Sin(Time.time * 18f) * 0.15f;
            if (_wormholeAheadLight != null)
                _wormholeAheadLight.intensity = (_wormholeVisualIntensity * 7.5f + _wormholeLightFlash * 14f) * pulse;
            if (_wormholeRearLight != null)
                _wormholeRearLight.intensity = (_wormholeVisualIntensity * 5.2f + _wormholeLightFlash * 8f) * pulse;
        }

        private static void UpdateTunnelMat(Material mat, float intensity, float speed, float bendX, float bendY, float flash)
        {
            if (mat == null) return;
            if (mat.HasProperty("_WarpIntensity")) mat.SetFloat("_WarpIntensity", intensity);
            if (mat.HasProperty("_WarpSpeed")) mat.SetFloat("_WarpSpeed", speed);
            if (mat.HasProperty("_TurnBendX")) mat.SetFloat("_TurnBendX", bendX);
            if (mat.HasProperty("_TurnBendY")) mat.SetFloat("_TurnBendY", bendY);
            if (mat.HasProperty("_FlashBloom")) mat.SetFloat("_FlashBloom", flash);
        }

        /// <summary>
        /// Calcula o FOV cinematográfico (dolly-zoom implosivo na abertura -> visão túnel progressiva 95°..112° com aceleração infinita)
        /// e a distância extra da câmera para máximo impacto visual.
        /// </summary>
        private void ComputeWormholeCameraParams(float speedRatio, out float extraFollowDist, out float targetFov, out float subtleRumble)
        {
            float baseFov = Mathf.Lerp(60f, 72f, speedRatio);
            if (_wormholeVisualIntensity <= 0.01f && _wormholeEntryTimer <= 0.01f)
            {
                extraFollowDist = 0f;
                targetFov = baseFov;
                subtleRumble = 0f;
                return;
            }

            // Implosão rápida (0.00..0.18s) -> Explosão de Hipervelocidade (104°) -> Expansão relativística progressiva (até 112°)
            float entryPhase = 1f - Mathf.Clamp01(_wormholeEntryTimer / 0.85f);
            float logBoost = PhysicsWorld != null && PhysicsWorld.Ship.WarpActive
                ? Mathf.Min(12f, Mathf.Log(1f + PhysicsWorld.Telemetry.SpeedMetersPerSec / 900f) * 3.2f)
                : 0f;
            float warpFov;
            if (PhysicsWorld != null && PhysicsWorld.Ship.WarpActive && _wormholeEntryTimer > 0.65f)
            {
                warpFov = 52f; // Compressão cinematográfica antes de romper a barreira da luz!
            }
            else
            {
                float burstFov = Mathf.Lerp(104f, 95f, Mathf.Clamp01((entryPhase - 0.22f) / 0.78f));
                warpFov = Mathf.Min(114f, burstFov + logBoost + _wormholeLightFlash * 6f);
            }

            targetFov = Mathf.Lerp(baseFov, warpFov, _wormholeVisualIntensity);
            extraFollowDist = _wormholeVisualIntensity * (4.4f + logBoost * 0.22f) + _wormholeLightFlash * 1.8f;
            subtleRumble = _wormholeVisualIntensity * (0.075f + logBoost * 0.008f);
        }
    }
}
