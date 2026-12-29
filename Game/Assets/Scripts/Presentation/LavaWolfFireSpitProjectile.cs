using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Suíte VFX + UI-UX AAA completa para os ataques de fogo do Lobo de Magma ("monster_besta_crosta"):
    /// 1. Carga incandescente na boca (Muzzle Charge) com fagulhas sugadas para dentro durante o windup;
    /// 2. Anel de Alerta / Telegraph ARPG no solo com preenchimento progressivo (0 -> 1) para leitura e esquiva;
    /// 3. Bola de Fogo volumétrica em 5 camadas:
    ///    - Núcleo de magma com deslocamento turbulento 3D (VFX_LavaWolfFireball, modo 0),
    ///    - Coroa de línguas de fogo aditiva alongada em cometa (VFX_LavaWolfFireball, modo 1),
    ///    - Rastro Cometa Flamejante (TrailRenderer com VFX_FireballParticleAndRibbon, modo 3),
    ///    - 3 sistemas de partículas em World Space (línguas de chama + fagulhas esticadas + fumaça vulcânica escura),
    ///    - Luz pontual dinâmica cintilante iluminando o chão rochoso;
    /// 4. Explosão de impacto multiestágio (onda de choque + rajada de 36 fagulhas com gravidade + nuvem de fogo/fumaça
    ///    + marca rachada de lava incandescente no solo esfriando em 1,15 s + micro camera shake na Rajada de Magma).
    /// </summary>
    public sealed class LavaWolfFireSpitProjectile : MonoBehaviour
    {
        public const string FireballShaderResource = "Shaders/VFX/VFX_LavaWolfFireball";
        public const string FireballShaderName = "PlanetDiscover/VFX/LavaWolfFireball";
        public const string ParticleShaderResource = "Shaders/VFX/VFX_FireballParticleAndRibbon";
        public const string ParticleShaderName = "PlanetDiscover/VFX/FireballParticleAndRibbon";

        private static readonly RaycastHit[] FloorHits = new RaycastHit[32];
        private static readonly RaycastHit[] ObstacleHits = new RaycastHit[32];

        private static Mesh _sphereMesh;
        private static Mesh _quadMesh;
        private static Material _coreMat;
        private static Material _coronaMat;
        private static Material _flameParticleMat;
        private static Material _sparkParticleMat;
        private static Material _smokeParticleMat;
        private static Material _trailMat;
        private static Material _groundDecalBaseMat;

        private static readonly int PropFillProgress = Shader.PropertyToID("_FillProgress");
        private static readonly int PropScorchMode = Shader.PropertyToID("_ScorchMode");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropHotColor = Shader.PropertyToID("_HotColor");
        private static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
        private static readonly int PropCoolColor = Shader.PropertyToID("_CoolColor");

        private Vector3 _start;
        private Vector3 _targetPos;
        private Func<Vector3> _liveTargetPos;
        private float _speed;
        private float _travelTime;
        private float _elapsed;
        private float _arcHeight;
        private bool _isBarrage;
        private bool _impacted;
        private bool _ignoreArenaActors;
        private float _postImpactElapsed;
        private float _postImpactLifetime = 1.25f;
        private float _coreBaseScale;
        private float _telegraphRadius;
        private Action<Vector3> _onImpactAtPos;

        private Transform _core;
        private Transform _corona;
        private TrailRenderer _trail;
        private ParticleSystem _flameTrailPs;
        private ParticleSystem _sparkTrailPs;
        private ParticleSystem _smokeTrailPs;
        private Light _light;
        private LavaWolfGroundTelegraph _telegraph;

        // Nós de explosão de impacto
        private Transform _shockwaveQuad;
        private MeshRenderer _shockwaveRenderer;
        private MaterialPropertyBlock _shockwaveMpb;
        private Transform _scorchQuad;
        private MeshRenderer _scorchRenderer;
        private MaterialPropertyBlock _scorchMpb;

        public bool IsBarrage => _isBarrage;
        public bool HasImpacted => _impacted;
        public Vector3 CurrentTargetPosition => _targetPos;

        /// <summary>Sobrecarga retrocompatível usada por chamadores legados e testes.</summary>
        public static LavaWolfFireSpitProjectile Spawn(
            Vector3 startWorld,
            Vector3 initialTargetWorld,
            Func<Vector3> liveTargetPosGetter,
            float speed,
            Action onImpact,
            bool isMagmaBarrage = false)
        {
            return Spawn(
                startWorld,
                initialTargetWorld,
                liveTargetPosGetter,
                speed,
                onImpact != null ? (Action<Vector3>)(_ => onImpact()) : null,
                isMagmaBarrage,
                telegraphRadius: isMagmaBarrage ? 2.15f : 1.65f,
                existingTelegraph: null);
        }

        public static LavaWolfFireSpitProjectile Spawn(
            Vector3 startWorld,
            Vector3 initialTargetWorld,
            Func<Vector3> liveTargetPosGetter,
            float speed,
            Action<Vector3> onImpactAtPos,
            bool isMagmaBarrage = false,
            float telegraphRadius = 1.85f,
            LavaWolfGroundTelegraph existingTelegraph = null)
        {
            float dx = initialTargetWorld.x - startWorld.x;
            float dz = initialTargetWorld.z - startWorld.z;
            float distXZ = Mathf.Sqrt(dx * dx + dz * dz);
            float deltaY = Mathf.Abs(startWorld.y - initialTargetWorld.y);

            bool ignoreArenaActors = existingTelegraph == null;
            float maxDistXZ = ignoreArenaActors ? 28f : 16f;
            float maxDeltaY = ignoreArenaActors ? 6.0f : 4.0f;
            if (!(distXZ <= maxDistXZ) || !(deltaY <= maxDeltaY)
                || SegmentHitsNonActorWorldObstacle(startWorld, initialTargetWorld, out _, endpointTrim: 0.08f, ignoreArenaActors))
            {
                if (existingTelegraph != null)
                    existingTelegraph.CompleteAndFadeOut();
                return null;
            }

            EnsureSharedAssets();
            var go = new GameObject(isMagmaBarrage ? "WolfMagmaBarrageFireball" : "WolfFireSpitFireball");
            go.transform.position = startWorld;
            var proj = go.AddComponent<LavaWolfFireSpitProjectile>();
            proj.Initialize(
                startWorld,
                initialTargetWorld,
                liveTargetPosGetter,
                speed,
                onImpactAtPos,
                isMagmaBarrage,
                telegraphRadius,
                existingTelegraph);
            return proj;
        }

        /// <summary>
        /// Efeito de carga incandescente na boca do lobo durante o windup (antes de cuspir a bola de fogo).
        /// </summary>
        public static LavaWolfMuzzleChargeVfx SpawnMuzzleCharge(
            Transform wolfRoot,
            Func<Vector3> muzzlePosGetter,
            float durationSeconds,
            bool isMagmaBarrage)
        {
            EnsureSharedAssets();
            var go = new GameObject(isMagmaBarrage ? "WolfMagmaBarrageMuzzleCharge" : "WolfFireSpitMuzzleCharge");
            Vector3 pos = muzzlePosGetter != null ? muzzlePosGetter() : (wolfRoot != null ? wolfRoot.position + Vector3.up : Vector3.zero);
            go.transform.position = pos;
            var charge = go.AddComponent<LavaWolfMuzzleChargeVfx>();
            charge.Initialize(muzzlePosGetter, durationSeconds, isMagmaBarrage, _sphereMesh, _coreMat, _coronaMat, _sparkParticleMat);
            return charge;
        }

        /// <summary>
        /// Anel UI-UX de alerta no solo com preenchimento radial progressivo para o jogador ler e esquivar do ataque.
        /// </summary>
        public static LavaWolfGroundTelegraph SpawnGroundTelegraph(
            Vector3 groundWorldPos,
            float radiusMeters,
            float durationSeconds,
            bool isMagmaBarrage)
        {
            EnsureSharedAssets();
            var go = new GameObject(isMagmaBarrage ? "WolfMagmaTelegraphRing" : "WolfFireTelegraphRing");
            var tele = go.AddComponent<LavaWolfGroundTelegraph>();
            tele.Initialize(groundWorldPos, radiusMeters, durationSeconds, isMagmaBarrage, _quadMesh, _groundDecalBaseMat);
            return tele;
        }

        private void Initialize(
            Vector3 startWorld,
            Vector3 initialTargetWorld,
            Func<Vector3> liveTargetPosGetter,
            float speed,
            Action<Vector3> onImpactAtPos,
            bool isMagmaBarrage,
            float telegraphRadius,
            LavaWolfGroundTelegraph existingTelegraph)
        {
            _start = startWorld;
            _targetPos = initialTargetWorld;
            _liveTargetPos = liveTargetPosGetter;
            _speed = Mathf.Max(6f, speed);
            _onImpactAtPos = onImpactAtPos;
            _isBarrage = isMagmaBarrage;
            _ignoreArenaActors = existingTelegraph == null;
            _telegraphRadius = Mathf.Max(1.1f, telegraphRadius);

            float dist = Vector3.Distance(_start, _targetPos);
            _travelTime = Mathf.Clamp(dist / _speed, 0.18f, 1.35f);
            _arcHeight = Mathf.Clamp(dist * 0.11f, 0.22f, 1.15f);

            // Escala compacta e feroz (sem nunca virar bolha/disco gigante chapado!)
            _coreBaseScale = isMagmaBarrage ? 0.34f : 0.25f;

            Vector3 initDir = _targetPos - _start;
            if (initDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(initDir.normalized, Vector3.up);

            // 1. Núcleo Volumétrico de Magma (shader VFX_LavaWolfFireball, camada 0)
            var coreGo = new GameObject("FireballCore");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = Vector3.one * _coreBaseScale;
            coreGo.AddComponent<MeshFilter>().sharedMesh = _sphereMesh;
            var cmr = coreGo.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = _coreMat;
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cmr.receiveShadows = false;
            _core = coreGo.transform;

            // 2. Coroa Externa de Línguas de Fogo em Cometa (shader VFX_LavaWolfFireball, camada 1 aditiva)
            var coronaGo = new GameObject("FireballCorona");
            coronaGo.transform.SetParent(transform, false);
            coronaGo.transform.localScale = new Vector3(_coreBaseScale * 1.55f, _coreBaseScale * 1.48f, _coreBaseScale * 2.05f);
            coronaGo.AddComponent<MeshFilter>().sharedMesh = _sphereMesh;
            var omr = coronaGo.AddComponent<MeshRenderer>();
            omr.sharedMaterial = _coronaMat;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            omr.receiveShadows = false;
            _corona = coronaGo.transform;

            // 3. Rastro Cometa Flamejante (TrailRenderer com UV-scroll de fogo turbulento)
            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = _trailMat;
            _trail.time = isMagmaBarrage ? 0.27f : 0.21f;
            _trail.minVertexDistance = 0.07f;
            _trail.startWidth = isMagmaBarrage ? 0.56f : 0.40f;
            _trail.endWidth = 0.04f;
            _trail.numCornerVertices = 2;
            _trail.numCapVertices = 2;
            _trail.alignment = LineAlignment.View;
            _trail.textureMode = LineTextureMode.Stretch;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.colorGradient = BuildTrailGradient(isMagmaBarrage);

            // 4. Sistemas de Partículas World-Space (Línguas de Chama + Fagulhas Esticadas + Fumaça Vulcânica)
            _flameTrailPs = CreateFlameTrailParticles(isMagmaBarrage);
            _sparkTrailPs = CreateSparkTrailParticles(isMagmaBarrage);
            _smokeTrailPs = CreateSmokeTrailParticles(isMagmaBarrage);

            // Estouro rápido de ignição na boca ao disparar
            _flameTrailPs.Emit(isMagmaBarrage ? 8 : 5);
            _sparkTrailPs.Emit(isMagmaBarrage ? 16 : 10);

            // 5. Luz Dinâmica Quente Cintilante
            var lightGo = new GameObject("FireballDynamicLight");
            lightGo.transform.SetParent(transform, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1.00f, 0.46f, 0.10f);
            _light.range = isMagmaBarrage ? 7.5f : 5.6f;
            _light.intensity = isMagmaBarrage ? 6.8f : 4.8f;
            _light.shadows = LightShadows.None;

            // 6. Telegraph UI-UX de Solo (usa o já criado no windup ou cria um sincronizado ao voo)
            _telegraph = existingTelegraph;
            if (_telegraph == null)
            {
                Vector3 groundPos = new Vector3(_targetPos.x, Mathf.Max(0f, _targetPos.y - 0.90f), _targetPos.z);
                _telegraph = SpawnGroundTelegraph(groundPos, _telegraphRadius, _travelTime, isMagmaBarrage);
            }
            else
            {
                _telegraph.AttachToFlight(_travelTime);
            }
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            if (!_impacted)
            {
                _elapsed += dt;
                float t = Mathf.Clamp01(_elapsed / _travelTime);

                if (_liveTargetPos != null && t < 0.35f)
                {
                    // Acompanha suavemente o alvo apenas no inicio do voo (t < 0.35), travando o alvo depois para permitir esquiva limpa
                    float trackRatio = 1f - (t / 0.35f);
                    Vector3 livePos = _liveTargetPos();
                    if (!SegmentHitsNonActorWorldObstacle(_start, livePos, out _, endpointTrim: 0.08f, _ignoreArenaActors))
                        _targetPos = Vector3.Lerp(_targetPos, livePos, dt * 6.5f * trackRatio);
                }

                Vector3 pos = Vector3.Lerp(_start, _targetPos, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * _arcHeight;

                Vector3 prev = transform.position;
                if (t > 0.02f && t < 0.99f && SegmentHitsNonActorWorldObstacle(prev, pos, out Vector3 wallHit, endpointTrim: 0.005f, _ignoreArenaActors))
                {
                    transform.position = wallHit;
                    _onImpactAtPos = null; // bloqueado por obstáculo sólido: apenas efeito visual sem atravessar parede!
                    TriggerImpactExplosion();
                    return;
                }
                transform.position = pos;
                Vector3 dir = pos - prev;
                if (dir.sqrMagnitude > 0.00008f)
                    transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

                // Atualiza o anel UI-UX no solo acompanhando o ponto exato de queda + progresso 0 -> 1
                if (_telegraph != null)
                {
                    Vector3 gPos = new Vector3(_targetPos.x, _targetPos.y - 0.90f, _targetPos.z);
                    _telegraph.SyncFlightProgress(gPos, t);
                }

                // Pulsação orgânica do núcleo e da coroa + giro axial para dar volume 3D vivo
                float flicker = 0.90f + 0.16f * Mathf.Sin(Time.time * 38f) + 0.07f * Mathf.Cos(Time.time * 61f);
                if (_core != null)
                {
                    _core.localScale = Vector3.one * (_coreBaseScale * flicker);
                    _core.Rotate(0f, 0f, 260f * dt, Space.Self);
                }
                if (_corona != null)
                {
                    float cf = 0.92f + 0.14f * Mathf.Cos(Time.time * 31f);
                    _corona.localScale = new Vector3(
                        _coreBaseScale * 1.55f * cf,
                        _coreBaseScale * 1.48f * cf,
                        _coreBaseScale * 2.05f * (1.0f + 0.12f * Mathf.Sin(Time.time * 24f)));
                    _corona.Rotate(0f, 0f, -190f * dt, Space.Self);
                }
                if (_light != null)
                    _light.intensity = (_isBarrage ? 6.8f : 4.8f) * (0.85f + 0.25f * Mathf.Sin(Time.time * 34f));

                if (t >= 1f)
                    TriggerImpactExplosion();
            }
            else
            {
                _postImpactElapsed += dt;
                float uShock = Mathf.Clamp01(_postImpactElapsed / 0.28f);
                float uScorch = Mathf.Clamp01(_postImpactElapsed / _postImpactLifetime);

                // Onda de choque flamejante expandindo rapidamente no solo
                if (_shockwaveQuad != null && _shockwaveRenderer != null && _shockwaveMpb != null)
                {
                    if (uShock < 1f)
                    {
                        float easeOut = 1f - (1f - uShock) * (1f - uShock);
                        float dia = Mathf.Lerp(0.45f, _isBarrage ? 3.8f : 2.75f, easeOut);
                        _shockwaveQuad.localScale = new Vector3(dia, dia, 1f);
                        _shockwaveMpb.SetFloat(PropFillProgress, Mathf.Clamp01(0.35f + uShock * 0.65f));
                        _shockwaveMpb.SetFloat(PropAlpha, (1f - uShock) * (1f - uShock));
                        _shockwaveMpb.SetFloat(PropIntensity, Mathf.Lerp(2.8f, 0.5f, uShock));
                        _shockwaveRenderer.SetPropertyBlock(_shockwaveMpb);
                    }
                    else
                    {
                        _shockwaveQuad.gameObject.SetActive(false);
                    }
                }

                // Marca rachada de lava esfriando suavemente no solo
                if (_scorchQuad != null && _scorchRenderer != null && _scorchMpb != null)
                {
                    float heat = Mathf.Pow(1f - uScorch, 1.35f);
                    _scorchMpb.SetFloat(PropFillProgress, heat);
                    _scorchMpb.SetFloat(PropAlpha, Mathf.Clamp01((1f - uScorch) * 1.4f));
                    _scorchRenderer.SetPropertyBlock(_scorchMpb);
                }

                // Luz do clarão de explosão decaindo rápido e suave
                if (_light != null)
                {
                    float flash = Mathf.Pow(1f - Mathf.Clamp01(_postImpactElapsed / 0.42f), 2.1f);
                    _light.intensity = (_isBarrage ? 12.5f : 8.5f) * flash;
                }

                if (_postImpactElapsed >= _postImpactLifetime)
                    Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (!_impacted && _telegraph != null)
            {
                _telegraph.CompleteAndFadeOut();
                _telegraph = null;
            }
        }

        private void TriggerImpactExplosion()
        {
            _impacted = true;
            _postImpactElapsed = 0f;

            // Encerra o anel de alerta do solo no instante exato do impacto
            if (_telegraph != null)
            {
                _telegraph.CompleteAndFadeOut();
                _telegraph = null;
            }

            // Oculta o núcleo e para a emissão de voo (deixando cauda e partículas já emitidas se dissiparem naturalmente!)
            if (_core != null) _core.gameObject.SetActive(false);
            if (_corona != null) _corona.gameObject.SetActive(false);
            if (_trail != null) _trail.emitting = false;
            StopLoopEmission(_flameTrailPs);
            StopLoopEmission(_sparkTrailPs);
            StopLoopEmission(_smokeTrailPs);

            Vector3 impactPos = transform.position;
            Vector3 groundImpact = SampleGroundImpactPoint(impactPos);

            // 1. Onda de choque flamejante no solo
            var shockGo = new GameObject("MagmaImpactShockwave");
            shockGo.transform.SetParent(transform, false);
            shockGo.transform.position = groundImpact + Vector3.up * 0.08f;
            shockGo.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            shockGo.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            _shockwaveRenderer = shockGo.AddComponent<MeshRenderer>();
            _shockwaveRenderer.sharedMaterial = _groundDecalBaseMat;
            _shockwaveRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _shockwaveRenderer.receiveShadows = false;
            _shockwaveMpb = new MaterialPropertyBlock();
            _shockwaveMpb.SetFloat(PropScorchMode, 0f);
            _shockwaveMpb.SetFloat(PropFillProgress, 0.4f);
            _shockwaveMpb.SetFloat(PropAlpha, 1f);
            _shockwaveMpb.SetFloat(PropIntensity, 2.8f);
            _shockwaveMpb.SetColor(PropHotColor, new Color(4.0f, 3.2f, 1.5f, 1f));
            _shockwaveMpb.SetColor(PropMidColor, new Color(2.6f, 0.72f, 0.08f, 1f));
            _shockwaveMpb.SetColor(PropCoolColor, new Color(1.4f, 0.16f, 0.02f, 1f));
            _shockwaveRenderer.SetPropertyBlock(_shockwaveMpb);
            _shockwaveQuad = shockGo.transform;

            // 2. Marca rachada de lava incandescente no solo
            var scorchGo = new GameObject("MagmaImpactScorch");
            scorchGo.transform.SetParent(transform, false);
            scorchGo.transform.position = groundImpact + Vector3.up * 0.05f;
            scorchGo.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            float scorchDia = _isBarrage ? 2.45f : 1.75f;
            scorchGo.transform.localScale = new Vector3(scorchDia, scorchDia, 1f);
            scorchGo.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            _scorchRenderer = scorchGo.AddComponent<MeshRenderer>();
            _scorchRenderer.sharedMaterial = _groundDecalBaseMat;
            _scorchRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _scorchRenderer.receiveShadows = false;
            _scorchMpb = new MaterialPropertyBlock();
            _scorchMpb.SetFloat(PropScorchMode, 1f);
            _scorchMpb.SetFloat(PropFillProgress, 1f);
            _scorchMpb.SetFloat(PropAlpha, 0.95f);
            _scorchMpb.SetFloat(PropIntensity, 1.85f);
            _scorchMpb.SetColor(PropHotColor, new Color(3.6f, 2.5f, 0.95f, 1f));
            _scorchMpb.SetColor(PropMidColor, new Color(2.1f, 0.45f, 0.05f, 1f));
            _scorchMpb.SetColor(PropCoolColor, new Color(0.28f, 0.03f, 0.01f, 1f));
            _scorchRenderer.SetPropertyBlock(_scorchMpb);
            _scorchQuad = scorchGo.transform;

            // 3. Rajada explosiva de fagulhas com gravidade + bola de chamas + pluma de fumaça vulcânica
            SpawnImpactBurstParticles(groundImpact + Vector3.up * 0.25f, _isBarrage);

            if (_light != null)
            {
                _light.transform.position = groundImpact + Vector3.up * 0.85f;
                _light.range = _isBarrage ? 9.5f : 7.0f;
                _light.intensity = _isBarrage ? 12.5f : 8.5f;
            }

            // Micro tremor tátil na câmera durante a Rajada de Magma (Game Feel AAA)
            if (_isBarrage)
                HD2DCameraRig.TriggerGlobalMicroShake(0.16f, 0.12f);

            var cb = _onImpactAtPos;
            _onImpactAtPos = null;
            cb?.Invoke(impactPos);
        }

        private static Vector3 SampleGroundImpactPoint(Vector3 impactPos)
        {
            Vector3 fallback = new Vector3(impactPos.x, Mathf.Max(0f, impactPos.y - 0.85f), impactPos.z);
            return RaycastFloorPoint(impactPos, upOffset: 1.5f, maxDistance: 5.0f, maxAbovePos: 0.35f, fallback: fallback);
        }

        internal static Vector3 RaycastFloorPoint(
            Vector3 pos,
            float upOffset,
            float maxDistance,
            float maxAbovePos,
            Vector3 fallback)
        {
            Vector3 origin = pos + Vector3.up * upOffset;
            int count = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                FloorHits,
                maxDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float maxY = pos.y + maxAbovePos;
            float bestDist = float.MaxValue;
            Vector3 bestPoint = fallback;
            bool found = false;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = FloorHits[i];
                Collider col = hit.collider;
                if (col == null || col.isTrigger) continue;
                if (hit.distance <= 0.001f || hit.normal.y <= 0.5f) continue;
                if (hit.point.y > maxY) continue;
                if (col.GetComponentInParent<CharacterController>() != null) continue;
                if (col.GetComponentInParent<HeroAnimationController>() != null) continue;

                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    bestPoint = hit.point;
                    found = true;
                }
            }

            return found ? bestPoint : fallback;
        }

        private static bool SegmentHitsNonActorWorldObstacle(
            Vector3 from,
            Vector3 to,
            out Vector3 hitPoint,
            float endpointTrim,
            bool ignoreArenaActors)
        {
            if (!ignoreArenaActors)
                return CombatLineOfSightAndDetour.SegmentHitsWorldObstacle(from, to, out hitPoint, endpointTrim: endpointTrim);

            hitPoint = to;
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist <= Mathf.Max(0.05f, endpointTrim * 2f + 0.05f))
                return false;

            Vector3 dir = delta / dist;
            Vector3 rayStart = from + dir * endpointTrim;
            float rayDist = dist - endpointTrim * 2f;
            if (rayDist <= 0.05f)
                return false;

            int count = Physics.RaycastNonAlloc(
                rayStart,
                dir,
                ObstacleHits,
                rayDist,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float closest = float.MaxValue;
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = ObstacleHits[i];
                if (!IsArenaBlockingWorldObstacle(hit))
                    continue;
                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    hitPoint = hit.point;
                    blocked = true;
                }
            }
            return blocked;
        }

        private static bool IsArenaBlockingWorldObstacle(RaycastHit hit)
        {
            Collider col = hit.collider;
            if (col == null || col.isTrigger) return false;
            if (col is TerrainCollider) return false;
            if (hit.normal.y > 0.72f) return false;

            Transform tr = col.transform;
            if (tr == null) return false;
            if (tr.GetComponentInParent<HeroAnimationController>() != null) return false;
            if (tr.GetComponentInParent<CharacterController>() != null) return false;
            if (tr.GetComponentInParent<ArenaCombatantClickTag>() != null) return false;

            for (Transform cur = tr; cur != null; cur = cur.parent)
            {
                if (IsArenaOrKnownActorName(cur.name))
                    return false;
            }

            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            if (obstacleLayer > 0 && tr.gameObject.layer == obstacleLayer)
                return true;

            if (SolidWorldPropColliders.IsWalkableGroundCollider(col))
                return false;

            if (IsGroundOrWaterName(tr.name))
                return false;

            return true;
        }

        private static bool IsArenaOrKnownActorName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            if (n.StartsWith("Blender_Arena_", StringComparison.OrdinalIgnoreCase))
                return true;
            if (n.StartsWith("Arena_", StringComparison.OrdinalIgnoreCase))
            {
                return !n.StartsWith("Arena_Wall_", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_Pillar_", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_Barrier", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_Portal", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_Vestibule", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_RootCover_", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_Gate_Arch", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_Niche", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_GlassNiche", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Arena_DredgePerimeter", StringComparison.OrdinalIgnoreCase);
            }
            return n.StartsWith("Mob_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Enemy_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Monster_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Boss_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Pet_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("FX_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("WorldLoot", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Hero", StringComparison.OrdinalIgnoreCase)
                || (n.StartsWith("Valerius", StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("ValeriusPeak", StringComparison.OrdinalIgnoreCase))
                || n.StartsWith("Aurelia", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsGroundOrWaterName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("FloorCollider", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Acid_River", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void StopLoopEmission(ParticleSystem ps)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.rateOverDistance = 0f;
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        // =========================================================================
        // SISTEMAS DE PARTÍCULAS GPU (FOGO, FAGULHAS ESTICADAS E FUMAÇA VULCÂNICA)
        // =========================================================================
        private ParticleSystem CreateFlameTrailParticles(bool isBarrage)
        {
            var go = new GameObject("PS_FlameTrail");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.35f);
            main.startSize = isBarrage
                ? new ParticleSystem.MinMaxCurve(0.34f, 0.62f)
                : new ParticleSystem.MinMaxCurve(0.24f, 0.46f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.35f; // empuxo térmico: chamas sobem levemente
            main.maxParticles = isBarrage ? 60 : 42;

            var em = ps.emission;
            em.rateOverTime = isBarrage ? 28f : 20f;
            em.rateOverDistance = isBarrage ? 14f : 10f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = isBarrage ? 0.16f : 0.11f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = BuildFlameParticleGradient();

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f),
                new Keyframe(0.22f, 1.12f),
                new Keyframe(1f, 0.15f)));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = _flameParticleMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateSparkTrailParticles(bool isBarrage)
        {
            var go = new GameObject("PS_EmberSparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
            main.startSize = isBarrage
                ? new ParticleSystem.MinMaxCurve(0.06f, 0.13f)
                : new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
            main.gravityModifier = 0.55f;
            main.maxParticles = isBarrage ? 72 : 48;

            var em = ps.emission;
            em.rateOverTime = isBarrage ? 34f : 22f;
            em.rateOverDistance = isBarrage ? 10f : 7f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = isBarrage ? 0.20f : 0.14f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = BuildSparkGradient();

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.055f;
            r.lengthScale = 2.4f;
            r.sharedMaterial = _sparkParticleMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateSmokeTrailParticles(bool isBarrage)
        {
            var go = new GameObject("PS_VolcanicSmoke");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            main.startSize = isBarrage
                ? new ParticleSystem.MinMaxCurve(0.42f, 0.76f)
                : new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.22f;
            main.maxParticles = 36;

            var em = ps.emission;
            em.rateOverTime = isBarrage ? 16f : 11f;
            em.rateOverDistance = isBarrage ? 6f : 4f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.14f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.35f, 0.12f, 0.06f), 0f),
                    new GradientColorKey(new Color(0.10f, 0.08f, 0.09f), 0.45f),
                    new GradientColorKey(new Color(0.06f, 0.06f, 0.07f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.55f, 0.18f),
                    new GradientAlphaKey(0.32f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(1f, 1.55f)));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = _smokeParticleMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private void SpawnImpactBurstParticles(Vector3 burstOrigin, bool isBarrage)
        {
            // A) Rajada radial de fagulhas incandescentes com gravidade
            var sparksGo = new GameObject("PS_ImpactSparks");
            sparksGo.transform.SetParent(transform, false);
            sparksGo.transform.position = burstOrigin;
            var sps = sparksGo.AddComponent<ParticleSystem>();
            var sm = sps.main;
            sm.loop = false;
            sm.duration = 0.6f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.85f);
            sm.startSpeed = isBarrage
                ? new ParticleSystem.MinMaxCurve(4.2f, 10.5f)
                : new ParticleSystem.MinMaxCurve(3.2f, 8.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
            sm.gravityModifier = 1.35f;
            sm.maxParticles = 48;

            var sem = sps.emission;
            sem.rateOverTime = 0f;
            sem.SetBursts(new[] { new ParticleSystem.Burst(0f, isBarrage ? 36 : 24) });

            var ssh = sps.shape;
            ssh.enabled = true;
            ssh.shapeType = ParticleSystemShapeType.Hemisphere;
            ssh.radius = 0.22f;
            ssh.rotation = new Vector3(-90f, 0f, 0f);

            var scol = sps.colorOverLifetime;
            scol.enabled = true;
            scol.color = BuildSparkGradient();

            var sr = sparksGo.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.065f;
            sr.lengthScale = 2.8f;
            sr.sharedMaterial = _sparkParticleMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;

            // B) Pluma de bola de fogo subindo no impacto
            var flameGo = new GameObject("PS_ImpactFlames");
            flameGo.transform.SetParent(transform, false);
            flameGo.transform.position = burstOrigin;
            var fps = flameGo.AddComponent<ParticleSystem>();
            var fm = fps.main;
            fm.loop = false;
            fm.duration = 0.5f;
            fm.simulationSpace = ParticleSystemSimulationSpace.World;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.56f);
            fm.startSpeed = isBarrage
                ? new ParticleSystem.MinMaxCurve(1.4f, 3.8f)
                : new ParticleSystem.MinMaxCurve(1.0f, 2.8f);
            fm.startSize = isBarrage
                ? new ParticleSystem.MinMaxCurve(0.55f, 1.15f)
                : new ParticleSystem.MinMaxCurve(0.42f, 0.85f);
            fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            fm.gravityModifier = -0.55f;
            fm.maxParticles = 24;

            var fem = fps.emission;
            fem.rateOverTime = 0f;
            fem.SetBursts(new[] { new ParticleSystem.Burst(0f, isBarrage ? 16 : 10) });

            var fsh = fps.shape;
            fsh.enabled = true;
            fsh.shapeType = ParticleSystemShapeType.Hemisphere;
            fsh.radius = 0.30f;
            fsh.rotation = new Vector3(-90f, 0f, 0f);

            var fcol = fps.colorOverLifetime;
            fcol.enabled = true;
            fcol.color = BuildFlameParticleGradient();

            var fsol = fps.sizeOverLifetime;
            fsol.enabled = true;
            fsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.28f, 1.25f),
                new Keyframe(1f, 0.25f)));

            var fr = flameGo.GetComponent<ParticleSystemRenderer>();
            fr.renderMode = ParticleSystemRenderMode.Billboard;
            fr.sharedMaterial = _flameParticleMat;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fr.receiveShadows = false;

            // C) Nuvem de fumaça vulcânica escura subindo após a explosão
            var smokeGo = new GameObject("PS_ImpactSmoke");
            smokeGo.transform.SetParent(transform, false);
            smokeGo.transform.position = burstOrigin + Vector3.up * 0.20f;
            var kps = smokeGo.AddComponent<ParticleSystem>();
            var km = kps.main;
            km.loop = false;
            km.duration = 0.9f;
            km.simulationSpace = ParticleSystemSimulationSpace.World;
            km.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.10f);
            km.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2.0f);
            km.startSize = isBarrage
                ? new ParticleSystem.MinMaxCurve(0.75f, 1.35f)
                : new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            km.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            km.gravityModifier = -0.30f;
            km.maxParticles = 14;

            var kem = kps.emission;
            kem.rateOverTime = 0f;
            kem.SetBursts(new[] { new ParticleSystem.Burst(0.03f, isBarrage ? 9 : 6) });

            var ksh = kps.shape;
            ksh.enabled = true;
            ksh.shapeType = ParticleSystemShapeType.Hemisphere;
            ksh.radius = 0.35f;
            ksh.rotation = new Vector3(-90f, 0f, 0f);

            var kcol = kps.colorOverLifetime;
            kcol.enabled = true;
            var kg = new Gradient();
            kg.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.28f, 0.09f, 0.04f), 0f),
                    new GradientColorKey(new Color(0.08f, 0.07f, 0.08f), 0.4f),
                    new GradientColorKey(new Color(0.05f, 0.05f, 0.06f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.62f, 0.16f),
                    new GradientAlphaKey(0.32f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            kcol.color = new ParticleSystem.MinMaxGradient(kg);

            var kr = smokeGo.GetComponent<ParticleSystemRenderer>();
            kr.renderMode = ParticleSystemRenderMode.Billboard;
            kr.sharedMaterial = _smokeParticleMat;
            kr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            kr.receiveShadows = false;
        }

        private static Gradient BuildTrailGradient(bool isBarrage)
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.72f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.56f, 0.12f), 0.32f),
                    new GradientColorKey(new Color(0.92f, 0.18f, 0.04f), 0.72f),
                    new GradientColorKey(new Color(0.35f, 0.04f, 0.02f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(isBarrage ? 1.00f : 0.92f, 0.00f),
                    new GradientAlphaKey(0.82f, 0.35f),
                    new GradientAlphaKey(0.35f, 0.75f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            return g;
        }

        private static ParticleSystem.MinMaxGradient BuildFlameParticleGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.95f, 0.68f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.52f, 0.10f), 0.35f),
                    new GradientColorKey(new Color(0.82f, 0.14f, 0.03f), 0.75f),
                    new GradientColorKey(new Color(0.28f, 0.03f, 0.01f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.95f, 0.12f),
                    new GradientAlphaKey(0.65f, 0.58f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            return new ParticleSystem.MinMaxGradient(g);
        }

        private static ParticleSystem.MinMaxGradient BuildSparkGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.80f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.65f, 0.18f), 0.45f),
                    new GradientColorKey(new Color(0.95f, 0.22f, 0.04f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(1.00f, 0.00f),
                    new GradientAlphaKey(0.88f, 0.55f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            return new ParticleSystem.MinMaxGradient(g);
        }

        private static Shader LoadShaderSafe(string resourcePath, string shaderName)
        {
            Shader sh = Resources.Load<Shader>(resourcePath);
            if (sh != null) return sh;
            sh = Shader.Find(shaderName);
            if (sh != null) return sh;
            return Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
        }

        private static void EnsureSharedAssets()
        {
            if (_sphereMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            if (_quadMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _quadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }

            Shader fireballSh = LoadShaderSafe(FireballShaderResource, FireballShaderName);
            Shader particleSh = LoadShaderSafe(ParticleShaderResource, ParticleShaderName);

            if (_coreMat == null)
            {
                _coreMat = new Material(fireballSh) { name = "PD_WolfFireballCoreMat" };
                SetColorSafe(_coreMat, "_CoreColor", new Color(4.0f, 3.2f, 1.55f, 1f));
                SetColorSafe(_coreMat, "_MidColor", new Color(2.6f, 0.74f, 0.09f, 1f));
                SetColorSafe(_coreMat, "_EdgeColor", new Color(1.4f, 0.15f, 0.02f, 1f));
                SetColorSafe(_coreMat, "_CrustColor", new Color(0.14f, 0.02f, 0.01f, 1f));
                SetFloatSafe(_coreMat, "_Intensity", 1.30f);
                SetFloatSafe(_coreMat, "_NoiseScale", 3.4f);
                SetFloatSafe(_coreMat, "_FlowSpeed", 6.8f);
                SetFloatSafe(_coreMat, "_DisplaceAmp", 0.14f);
                SetFloatSafe(_coreMat, "_TailStretch", 0.65f);
                SetFloatSafe(_coreMat, "_LayerMode", 0f);
                SetFloatSafe(_coreMat, "_Additive", 0.22f);
                SetFloatSafe(_coreMat, "_Alpha", 1.0f);
            }

            if (_coronaMat == null)
            {
                _coronaMat = new Material(fireballSh) { name = "PD_WolfFireballCoronaMat" };
                SetColorSafe(_coronaMat, "_CoreColor", new Color(3.4f, 2.3f, 0.85f, 1f));
                SetColorSafe(_coronaMat, "_MidColor", new Color(2.4f, 0.58f, 0.06f, 1f));
                SetColorSafe(_coronaMat, "_EdgeColor", new Color(1.3f, 0.12f, 0.02f, 1f));
                SetFloatSafe(_coronaMat, "_Intensity", 1.45f);
                SetFloatSafe(_coronaMat, "_NoiseScale", 2.7f);
                SetFloatSafe(_coronaMat, "_FlowSpeed", 9.2f);
                SetFloatSafe(_coronaMat, "_DisplaceAmp", 0.22f);
                SetFloatSafe(_coronaMat, "_TailStretch", 1.15f);
                SetFloatSafe(_coronaMat, "_LayerMode", 1f);
                SetFloatSafe(_coronaMat, "_Additive", 0.96f);
                SetFloatSafe(_coronaMat, "_Alpha", 0.92f);
            }

            if (_flameParticleMat == null)
            {
                _flameParticleMat = new Material(particleSh) { name = "PD_WolfFlameParticleMat" };
                SetColorSafe(_flameParticleMat, "_HotColor", new Color(3.4f, 2.6f, 1.10f, 1f));
                SetColorSafe(_flameParticleMat, "_MidColor", new Color(2.3f, 0.56f, 0.07f, 1f));
                SetColorSafe(_flameParticleMat, "_CoolColor", new Color(0.95f, 0.10f, 0.02f, 1f));
                SetFloatSafe(_flameParticleMat, "_Intensity", 1.25f);
                SetFloatSafe(_flameParticleMat, "_Mode", 0f);
                SetFloatSafe(_flameParticleMat, "_Additive", 0.88f);
                SetFloatSafe(_flameParticleMat, "_NoiseScale", 2.2f);
                SetFloatSafe(_flameParticleMat, "_NoiseSpeed", 3.6f);
                SetFloatSafe(_flameParticleMat, "_Alpha", 1.0f);
            }

            if (_sparkParticleMat == null)
            {
                _sparkParticleMat = new Material(particleSh) { name = "PD_WolfSparkParticleMat" };
                SetColorSafe(_sparkParticleMat, "_HotColor", new Color(4.5f, 3.8f, 2.1f, 1f));
                SetColorSafe(_sparkParticleMat, "_MidColor", new Color(2.8f, 0.95f, 0.16f, 1f));
                SetColorSafe(_sparkParticleMat, "_CoolColor", new Color(1.4f, 0.18f, 0.02f, 1f));
                SetFloatSafe(_sparkParticleMat, "_Intensity", 1.55f);
                SetFloatSafe(_sparkParticleMat, "_Mode", 1f);
                SetFloatSafe(_sparkParticleMat, "_Additive", 1.0f);
                SetFloatSafe(_sparkParticleMat, "_Alpha", 1.0f);
            }

            if (_smokeParticleMat == null)
            {
                _smokeParticleMat = new Material(particleSh) { name = "PD_WolfSmokeParticleMat" };
                SetColorSafe(_smokeParticleMat, "_HotColor", new Color(0.9f, 0.35f, 0.08f, 1f));
                SetColorSafe(_smokeParticleMat, "_MidColor", new Color(0.45f, 0.14f, 0.05f, 1f));
                SetColorSafe(_smokeParticleMat, "_CoolColor", new Color(0.10f, 0.08f, 0.09f, 1f));
                SetFloatSafe(_smokeParticleMat, "_Intensity", 1.0f);
                SetFloatSafe(_smokeParticleMat, "_Mode", 2f);
                SetFloatSafe(_smokeParticleMat, "_Additive", 0.0f);
                SetFloatSafe(_smokeParticleMat, "_NoiseScale", 1.6f);
                SetFloatSafe(_smokeParticleMat, "_NoiseSpeed", 1.4f);
                SetFloatSafe(_smokeParticleMat, "_Alpha", 0.78f);
            }

            if (_trailMat == null)
            {
                _trailMat = new Material(particleSh) { name = "PD_WolfFireTrailRibbonMat" };
                SetColorSafe(_trailMat, "_HotColor", new Color(3.6f, 2.7f, 1.15f, 1f));
                SetColorSafe(_trailMat, "_MidColor", new Color(2.4f, 0.56f, 0.06f, 1f));
                SetColorSafe(_trailMat, "_CoolColor", new Color(1.1f, 0.10f, 0.02f, 1f));
                SetFloatSafe(_trailMat, "_Intensity", 1.35f);
                SetFloatSafe(_trailMat, "_Mode", 3f);
                SetFloatSafe(_trailMat, "_Additive", 0.92f);
                SetFloatSafe(_trailMat, "_NoiseScale", 2.6f);
                SetFloatSafe(_trailMat, "_NoiseSpeed", 3.4f);
                SetFloatSafe(_trailMat, "_Alpha", 1.0f);
            }

            if (_groundDecalBaseMat == null)
            {
                _groundDecalBaseMat = new Material(particleSh) { name = "PD_WolfGroundTelegraphAndScorchMat" };
                SetColorSafe(_groundDecalBaseMat, "_HotColor", new Color(3.4f, 2.6f, 1.1f, 1f));
                SetColorSafe(_groundDecalBaseMat, "_MidColor", new Color(2.2f, 0.45f, 0.06f, 1f));
                SetColorSafe(_groundDecalBaseMat, "_CoolColor", new Color(1.25f, 0.10f, 0.02f, 1f));
                SetFloatSafe(_groundDecalBaseMat, "_Intensity", 1.25f);
                SetFloatSafe(_groundDecalBaseMat, "_Mode", 4f);
                SetFloatSafe(_groundDecalBaseMat, "_Additive", 0.85f);
                SetFloatSafe(_groundDecalBaseMat, "_ScorchMode", 0f);
                SetFloatSafe(_groundDecalBaseMat, "_FillProgress", 0.1f);
                SetFloatSafe(_groundDecalBaseMat, "_Alpha", 0.85f);
            }
        }

        private static void SetColorSafe(Material m, string prop, Color c)
        {
            if (m != null && m.HasProperty(prop)) m.SetColor(prop, c);
        }

        private static void SetFloatSafe(Material m, string prop, float v)
        {
            if (m != null && m.HasProperty(prop)) m.SetFloat(prop, v);
        }
    }

    /// <summary>
    /// Orbe incandescente de carga na boca do Lobo de Magma durante o windup (com fagulhas sugadas para dentro).
    /// </summary>
    public sealed class LavaWolfMuzzleChargeVfx : MonoBehaviour
    {
        private Func<Vector3> _muzzlePosGetter;
        private float _duration;
        private float _elapsed;
        private float _maxScale;
        private Transform _core;
        private Transform _corona;

        public void Initialize(
            Func<Vector3> muzzlePosGetter,
            float durationSeconds,
            bool isMagmaBarrage,
            Mesh sphereMesh,
            Material coreMat,
            Material coronaMat,
            Material sparkMat)
        {
            _muzzlePosGetter = muzzlePosGetter;
            _duration = Mathf.Max(0.10f, durationSeconds);
            _maxScale = isMagmaBarrage ? 0.36f : 0.24f;

            var coreGo = new GameObject("ChargeCore");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = Vector3.one * 0.04f;
            coreGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var cmr = coreGo.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = coreMat;
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cmr.receiveShadows = false;
            _core = coreGo.transform;

            var coronaGo = new GameObject("ChargeCorona");
            coronaGo.transform.SetParent(transform, false);
            coronaGo.transform.localScale = Vector3.one * 0.06f;
            coronaGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var omr = coronaGo.AddComponent<MeshRenderer>();
            omr.sharedMaterial = coronaMat;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            omr.receiveShadows = false;
            _corona = coronaGo.transform;

            // Fagulhas convergindo para a boca do lobo (efeito visual imediato de "vai cuspir fogo!")
            var psGo = new GameObject("PS_ChargeSparks");
            psGo.transform.SetParent(transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = _duration;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(-2.8f, -1.6f); // velocidade negativa puxa para o centro!
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
            main.maxParticles = 28;

            var em = ps.emission;
            em.rateOverTime = isMagmaBarrage ? 55f : 34f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, isMagmaBarrage ? 14 : 8) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = isMagmaBarrage ? 0.65f : 0.45f;
            sh.radiusThickness = 0.25f;

            var r = psGo.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 2.2f;
            r.sharedMaterial = sparkMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            _elapsed += dt;
            if (_muzzlePosGetter != null)
                transform.position = _muzzlePosGetter();

            float u = Mathf.Clamp01(_elapsed / _duration);
            float pulse = 0.88f + 0.22f * Mathf.Sin(Time.time * 48f);
            float s = Mathf.Lerp(0.05f, _maxScale, u * u) * pulse;
            if (_core != null) _core.localScale = Vector3.one * s;
            if (_corona != null) _corona.localScale = Vector3.one * (s * 1.65f);

            if (_elapsed >= _duration + 0.06f)
                Destroy(gameObject);
        }
    }

    /// <summary>
    /// UI-UX de Solo (ARPG Telegraph Ring): mostra claramente onde a bola de fogo / Rajada de Magma vai cair
    /// com preenchimento radial 0 -> 1 para o jogador reagir e esquivar com clareza visual.
    /// </summary>
    public sealed class LavaWolfGroundTelegraph : MonoBehaviour
    {
        private static readonly int PropFillProgress = Shader.PropertyToID("_FillProgress");
        private static readonly int PropScorchMode = Shader.PropertyToID("_ScorchMode");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropHotColor = Shader.PropertyToID("_HotColor");
        private static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
        private static readonly int PropCoolColor = Shader.PropertyToID("_CoolColor");

        private MeshRenderer _renderer;
        private MaterialPropertyBlock _mpb;
        private float _radius;
        private float _totalDuration;
        private float _elapsed;
        private float _baseAlpha;
        private bool _attachedToFlight;
        private bool _positionLocked;
        private bool _completing;
        private float _fadeTimer;

        public void Initialize(
            Vector3 groundPos,
            float radiusMeters,
            float durationSeconds,
            bool isMagmaBarrage,
            Mesh quadMesh,
            Material baseMat)
        {
            _radius = Mathf.Max(0.95f, radiusMeters);
            _totalDuration = Mathf.Max(0.18f, durationSeconds);
            _baseAlpha = isMagmaBarrage ? 0.88f : 0.56f;

            Vector3 snapped = SnapToFloor(groundPos);
            transform.position = snapped + Vector3.up * 0.06f;
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            transform.localScale = new Vector3(_radius * 2f, _radius * 2f, 1f);

            gameObject.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = baseMat;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;

            _mpb = new MaterialPropertyBlock();
            _mpb.SetFloat(PropScorchMode, 0f);
            _mpb.SetFloat(PropFillProgress, 0.08f);
            _mpb.SetFloat(PropAlpha, _baseAlpha);
            _mpb.SetFloat(PropIntensity, isMagmaBarrage ? 1.45f : 1.05f);
            _mpb.SetColor(PropHotColor, isMagmaBarrage ? new Color(3.6f, 2.7f, 1.0f, 1f) : new Color(2.8f, 1.9f, 0.7f, 1f));
            _mpb.SetColor(PropMidColor, new Color(2.2f, 0.42f, 0.05f, 1f));
            _mpb.SetColor(PropCoolColor, new Color(1.2f, 0.08f, 0.02f, 1f));
            _renderer.SetPropertyBlock(_mpb);
        }

        public void AttachToFlight(float flightDuration)
        {
            if (!_attachedToFlight)
                _elapsed = 0f;
            _attachedToFlight = true;
            _positionLocked = false;
            _totalDuration = Mathf.Max(0.15f, flightDuration);
        }

        public void SyncFlightProgress(Vector3 targetGroundPos, float flightT)
        {
            if (_completing) return;
            float clampedT = Mathf.Clamp01(flightT);
            if (clampedT >= 0.35f)
                _positionLocked = true;
            if (!_positionLocked)
            {
                Vector3 snapped = SnapToFloor(targetGroundPos);
                transform.position = Vector3.Lerp(transform.position, snapped + Vector3.up * 0.06f, Mathf.Clamp01(Time.deltaTime * 14f));
            }
            float fill = Mathf.Lerp(0.32f, 1.0f, clampedT);
            ApplyBlock(fill, _baseAlpha);
        }

        public void CompleteAndFadeOut()
        {
            if (_completing) return;
            _completing = true;
            _fadeTimer = 0.14f;
            if (!Application.isPlaying)
                DestroyImmediate(gameObject);
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            if (_completing)
            {
                _fadeTimer -= dt;
                float a = Mathf.Clamp01(_fadeTimer / 0.14f) * _baseAlpha;
                ApplyBlock(1f, a);
                if (_fadeTimer <= 0f)
                    Destroy(gameObject);
                return;
            }

            _elapsed += dt;
            if (!_attachedToFlight)
            {
                float u = Mathf.Clamp01(_elapsed / _totalDuration);
                ApplyBlock(Mathf.Lerp(0.08f, 0.34f, u), _baseAlpha);
                // Timeout de segurança caso o lobo morra durante o windup antes de disparar
                if (_elapsed > _totalDuration + 0.55f)
                    CompleteAndFadeOut();
            }
            else if (_elapsed > _totalDuration + 1.2f)
            {
                // Timeout absoluto de seguranca mesmo anexado a voo (nenhum anel fica preso aceso para sempre)
                CompleteAndFadeOut();
            }
        }

        private void ApplyBlock(float fill, float alpha)
        {
            if (_renderer == null || _mpb == null) return;
            _mpb.SetFloat(PropFillProgress, Mathf.Clamp01(fill));
            _mpb.SetFloat(PropAlpha, Mathf.Clamp01(alpha));
            _renderer.SetPropertyBlock(_mpb);
        }

        private static Vector3 SnapToFloor(Vector3 pos)
        {
            return LavaWolfFireSpitProjectile.RaycastFloorPoint(pos, upOffset: 1.8f, maxDistance: 5.5f, maxAbovePos: 1.0f, fallback: pos);
        }
    }
}
