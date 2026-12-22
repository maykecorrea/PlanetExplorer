using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador AAA zero-GC por cena do Sistema de Sangue, Fluido Interno e Faíscas dos Inimigos.
    /// Coreografia física completa em 4 estágios:
    /// 1) <b>Explosão interna</b> saindo do tronco do inimigo (névoa pressurizada + gotas balísticas 2×2 + faíscas elétricas/metálicas em robôs);
    /// 2) <b>Queda balística no chão</b> sincronizada ao tempo de voo (<c>VfxGroundAlign.TrySampleGround</c> + micro-splash de impacto);
    /// 3) <b>Escorrimento viscoso no chão</b> (shader URP <c>PlanetDiscover/VFX/EnemyFluidPuddle</c> expandindo pelos canais orgânicos + declive real do solo + reflexo úmido);
    /// 4) <b>Evaporação orgânica</b> das bordas para o centro até sumir completamente, reciclando o quad no pool sem GC.
    /// </summary>
    public sealed class EnemyBloodFluidVfxController : MonoBehaviour
    {
        public const int MaxActivePuddles = 48;
        public const float HitSprayCooldownSeconds = 0.18f;

        private const string ShaderResourcePath = "Shaders/VFX/VFX_EnemyFluidPuddle";
        private const string ShaderName = "PlanetDiscover/VFX/EnemyFluidPuddle";
        private const string TexRoot = "Textures/VFX/Blood/";

        private static readonly Dictionary<int, EnemyBloodFluidVfxController> BySceneHandle =
            new Dictionary<int, EnemyBloodFluidVfxController>();

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropBumpMap = Shader.PropertyToID("_BumpMap");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int PropEmissionStrength = Shader.PropertyToID("_EmissionStrength");
        private static readonly int PropSpreadProgress = Shader.PropertyToID("_SpreadProgress");
        private static readonly int PropDissolveProgress = Shader.PropertyToID("_DissolveProgress");
        private static readonly int PropCreepVector = Shader.PropertyToID("_CreepVector");
        private static readonly int PropWetness = Shader.PropertyToID("_Wetness");
        private static readonly int PropBumpScale = Shader.PropertyToID("_BumpScale");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");

        private sealed class PendingLanding
        {
            public Vector3 OriginWorld;
            public float FallbackGroundY;
            public PlannedFluidPuddle Plan;
            public EnemyFluidPalette Palette;
            public Func<Vector3, float, float> GroundYSampler;
            public float TimeRemaining;
            public bool SpawnLandingCrown;
        }

        private sealed class ActivePuddle
        {
            public GameObject Go;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb;
            public PlannedFluidPuddle Plan;
            public EnemyFluidPalette Palette;
            public Vector2 LocalCreepUv;
            public float Elapsed;
            public float SpawnOrder;
            public bool InUse;
        }

        private readonly List<PendingLanding> _pendingLandings = new List<PendingLanding>(32);
        private readonly List<ActivePuddle> _activePuddles = new List<ActivePuddle>(MaxActivePuddles);
        private readonly Stack<ActivePuddle> _puddlePool = new Stack<ActivePuddle>(MaxActivePuddles);
        private readonly Dictionary<int, float> _hitSprayCooldowns = new Dictionary<int, float>(32);

        private Transform _puddleContainer;
        private int _sceneHandle = -1;
        private int _seedCounter = 4099;
        private int _layerOrderCounter;
        private float _simClock;

        // Recursos compartilhados (zero vazamento de Material por morte)
        private static Mesh _sharedQuadMesh;
        private static Shader _puddleShader;
        private static Texture2D _splatTexA;
        private static Texture2D _splatTexB;
        private static Texture2D _normalTexA;
        private static Texture2D _normalTexB;
        private static Texture2D _flowNoiseTex;
        private static Texture2D _dropletSheetTex;
        private static Texture2D _burstMistTex;
        private static Texture2D _sparkArcTex;
        private static Texture2D _sparkNeedleTex;
        private static Material _puddleMatA;
        private static Material _puddleMatB;
        private static Material _dropletMat;
        private static Material _mistMat;
        private static Material _sparkNeedleMat;
        private static Material _sparkArcMat;

        public int ActivePuddleCount => _activePuddles.Count;
        public int PendingLandingCount => _pendingLandings.Count;
        public int TotalExplosionsTriggered { get; private set; }
        public int TotalPuddlesSpawned { get; private set; }
        public int TotalPuddlesRecycled { get; private set; }
        public int LastSparkBurstCount { get; private set; }
        public EnemyBloodArchetype LastTriggeredArchetype { get; private set; }

        private static readonly List<EnemyBloodFluidVfxController> ActiveControllers =
            new List<EnemyBloodFluidVfxController>(4);

        private bool _hasSceneHandle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            BySceneHandle.Clear();
            ActiveControllers.Clear();
        }

        public static EnemyBloodFluidVfxController FindForSceneHandle(int handle)
        {
            if (handle == 0) return null;
            return BySceneHandle.TryGetValue(handle, out var ctrl) && ctrl != null ? ctrl : null;
        }

        public static EnemyBloodFluidVfxController FindForScene(Scene scene)
        {
            if (!scene.IsValid()) return null;
            int handle = scene.handle.LegacyHandle();
            var cached = FindForSceneHandle(handle);
            if (cached != null)
                return cached;

            for (int i = ActiveControllers.Count - 1; i >= 0; i--)
            {
                var candidate = ActiveControllers[i];
                if (candidate == null)
                {
                    ActiveControllers.RemoveAt(i);
                    continue;
                }
                if (candidate.gameObject.scene.handle.LegacyHandle() == handle)
                {
                    candidate.RegisterForSceneHandle(handle);
                    return candidate;
                }
            }
            return null;
        }

        public static EnemyBloodFluidVfxController EnsureForScene(Scene scene)
        {
            if (!scene.IsValid())
                scene = SceneManager.GetActiveScene();

            var existing = FindForScene(scene);
            if (existing != null)
                return existing;

            var go = new GameObject("VfxEnemyBloodFluidController");
            if (scene.IsValid())
                SceneManager.MoveGameObjectToScene(go, scene);

            var ctrl = go.AddComponent<EnemyBloodFluidVfxController>();
            ctrl.EnsureContainer();
            Scene boundScene = go.scene.IsValid() ? go.scene : scene;
            if (boundScene.IsValid())
                ctrl.RegisterForSceneHandle(boundScene.handle.LegacyHandle());
            return ctrl;
        }

        private void Awake()
        {
            if (!ActiveControllers.Contains(this))
                ActiveControllers.Add(this);
            if (gameObject.scene.IsValid())
                RegisterForSceneHandle(gameObject.scene.handle.LegacyHandle());
        }

        public void RegisterForSceneHandle(int handle)
        {
            if (_hasSceneHandle && _sceneHandle != handle
                && BySceneHandle.TryGetValue(_sceneHandle, out var prev) && prev == this)
            {
                BySceneHandle.Remove(_sceneHandle);
            }
            _sceneHandle = handle;
            _hasSceneHandle = true;
            BySceneHandle[handle] = this;
        }

        private void EnsureContainer()
        {
            if (_puddleContainer != null) return;
            var root = new GameObject("VfxFluidPuddleDecalsRoot");
            root.transform.SetParent(transform, false);
            _puddleContainer = root.transform;
        }

        private void OnDestroy()
        {
            ActiveControllers.Remove(this);
            if (_hasSceneHandle && BySceneHandle.TryGetValue(_sceneHandle, out var cur) && cur == this)
                BySceneHandle.Remove(_sceneHandle);
            _hasSceneHandle = false;
            _pendingLandings.Clear();
            _activePuddles.Clear();
            _puddlePool.Clear();
            _hitSprayCooldowns.Clear();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            StepSimulation(Time.deltaTime);
        }

        /// <summary>
        /// Dispara a explosão interna completa de morte do inimigo:
        /// - Humanoides → Sangue vermelho arterial realista;
        /// - Robôs → Líquido azul elétrico + explosão intensa de faíscas e arcos elétricos;
        /// - Cristais / Aracnídeos / Slimes / Alienígenas → Sangue verde fluorescente HDR.
        /// </summary>
        public EnemyBloodArchetype TriggerDeathFluidExplosion(
            Vector3 enemyFeetPos,
            float bodyHeightMeters,
            string speciesId,
            string displayName,
            bool isBoss,
            bool isElite,
            Vector3 hitDirection,
            Func<Vector3, float, float> groundYSampler = null,
            string assetHint = null)
        {
            var archetype = EnemyBloodFluidRules.ClassifyEnemy(speciesId, displayName, assetHint);
            TriggerDeathFluidExplosionByArchetype(
                enemyFeetPos,
                bodyHeightMeters,
                archetype,
                isBoss,
                isElite,
                hitDirection,
                groundYSampler);
            return archetype;
        }

        /// <summary>Versão direta quando o chamador já conhece o <see cref="EnemyBloodArchetype"/>.</summary>
        public void TriggerDeathFluidExplosionByArchetype(
            Vector3 enemyFeetPos,
            float bodyHeightMeters,
            EnemyBloodArchetype archetype,
            bool isBoss,
            bool isElite,
            Vector3 hitDirection,
            Func<Vector3, float, float> groundYSampler = null)
        {
            EnsureSharedAssets();
            EnsureContainer();

            int seed = unchecked(++_seedCounter * 1103515245 + 12345);
            Vector3 flatDir = new Vector3(hitDirection.x, 0f, hitDirection.z);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
            else flatDir.Normalize();

            var plan = EnemyBloodFluidRules.BuildDeathExplosionPlan(
                archetype,
                bodyHeightMeters,
                isBoss,
                isElite,
                flatDir.x,
                flatDir.z,
                seed);

            LastTriggeredArchetype = archetype;
            LastSparkBurstCount = plan.RobotSparkCount;
            TotalExplosionsTriggered++;

            float groundY = SampleGroundHeight(enemyFeetPos, enemyFeetPos.y, groundYSampler, out _);
            Vector3 burstOrigin = new Vector3(enemyFeetPos.x, groundY + plan.OriginHeightOffsetMeters, enemyFeetPos.z);

            // 1) EXPLOSÃO INTERNA (T = 0): Névoa pressurizada + Gotas balísticas + Faíscas elétricas em Robôs!
            if (Application.isPlaying)
            {
                SpawnInternalMistBurst(burstOrigin, plan, isBoss ? 1.55f : (isElite ? 1.25f : 1.0f));
                SpawnBallisticDropletsBurst(burstOrigin, groundY, flatDir, plan, isDeath: true);

                if (plan.Palette.EmitsDeathSparks && plan.RobotSparkCount > 0)
                {
                    SpawnRobotElectricExplosion(burstOrigin, groundY, plan, isBoss ? 1.55f : (isElite ? 1.22f : 1.0f));
                }

                if (plan.Palette.FlashLightIntensity > 0.5f)
                {
                    VfxDynamicLightPool.SpawnFlashLight(
                        burstOrigin,
                        ToColor(plan.Palette.FlashLightColor),
                        peakIntensity: plan.Palette.FlashLightIntensity * (isBoss ? 1.45f : 1.0f),
                        range: isBoss ? 10.5f : (isElite ? 7.5f : 5.6f),
                        duration: plan.Palette.EmitsDeathSparks ? 0.34f : 0.28f);
                }
            }

            // 2) AGENDAMENTO BALÍSTICO DAS POÇAS NO CHÃO (caem no chão exatamente quando as gotas chegam!)
            for (int i = 0; i < plan.Puddles.Length; i++)
            {
                var p = plan.Puddles[i];
                _pendingLandings.Add(new PendingLanding
                {
                    OriginWorld = enemyFeetPos,
                    FallbackGroundY = groundY,
                    Plan = p,
                    Palette = plan.Palette,
                    GroundYSampler = groundYSampler,
                    TimeRemaining = p.LandingDelaySeconds,
                    SpawnLandingCrown = p.IsMainCorePool || (i <= 2)
                });
            }
        }

        /// <summary>
        /// Dispara um respingo direcional de golpe (com cooldown por alvo para evitar poluição visual em combos rápidos).
        /// Também deixa uma pequena mancha no chão que escorre de leve e seca rapidamente.
        /// </summary>
        public EnemyBloodArchetype TriggerHitFluidSpray(
            Vector3 enemyFeetPos,
            float bodyHeightMeters,
            string speciesId,
            string displayName,
            Vector3 hitDirection,
            bool isCritical,
            int targetKey = 0,
            Func<Vector3, float, float> groundYSampler = null,
            string assetHint = null)
        {
            var archetype = EnemyBloodFluidRules.ClassifyEnemy(speciesId, displayName, assetHint);

            int key = targetKey != 0 ? targetKey : (Mathf.RoundToInt(enemyFeetPos.x * 2f) * 73856093 ^ Mathf.RoundToInt(enemyFeetPos.z * 2f) * 19349663);
            if (_hitSprayCooldowns.TryGetValue(key, out float nextAllowed) && _simClock < nextAllowed)
                return archetype;
            _hitSprayCooldowns[key] = _simClock + HitSprayCooldownSeconds;

            EnsureSharedAssets();
            EnsureContainer();

            int seed = unchecked(++_seedCounter * 1664525 + 1013904223);
            Vector3 flatDir = new Vector3(hitDirection.x, 0f, hitDirection.z);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
            else flatDir.Normalize();

            var plan = EnemyBloodFluidRules.BuildHitSprayPlan(archetype, bodyHeightMeters, isCritical, flatDir.x, flatDir.z, seed);
            float groundY = SampleGroundHeight(enemyFeetPos, enemyFeetPos.y, groundYSampler, out _);
            Vector3 burstOrigin = new Vector3(enemyFeetPos.x, groundY + plan.OriginHeightOffsetMeters, enemyFeetPos.z);

            if (Application.isPlaying)
            {
                SpawnBallisticDropletsBurst(burstOrigin, groundY, flatDir, plan, isDeath: false);
                if (plan.Palette.EmitsDeathSparks && plan.RobotSparkCount > 0)
                    SpawnRobotBouncingSparks(burstOrigin, groundY, plan.Palette, plan.RobotSparkCount, 0.72f);
            }

            for (int i = 0; i < plan.Puddles.Length; i++)
            {
                _pendingLandings.Add(new PendingLanding
                {
                    OriginWorld = enemyFeetPos,
                    FallbackGroundY = groundY,
                    Plan = plan.Puddles[i],
                    Palette = plan.Palette,
                    GroundYSampler = groundYSampler,
                    TimeRemaining = plan.Puddles[i].LandingDelaySeconds,
                    SpawnLandingCrown = false
                });
            }

            return archetype;
        }

        /// <summary>Avança toda a simulação (aterrissagens balísticas, escorrimento viscoso e evaporação orgânica). Chamável em testes EditMode.</summary>
        public void StepSimulation(float dt)
        {
            if (dt <= 0f) return;
            _simClock += dt;

            // 1. Aterrissagens balísticas pendentes
            for (int i = _pendingLandings.Count - 1; i >= 0; i--)
            {
                var item = _pendingLandings[i];
                item.TimeRemaining -= dt;
                if (item.TimeRemaining <= 0f)
                {
                    SpawnLandedPuddle(item);
                    _pendingLandings.RemoveAt(i);
                }
            }

            // 2. Evolução de cada poça ativa (escorrer no chão → manter brilho úmido → evaporar das bordas e reciclar)
            for (int i = _activePuddles.Count - 1; i >= 0; i--)
            {
                var p = _activePuddles[i];
                if (p == null || p.Go == null)
                {
                    _activePuddles.RemoveAt(i);
                    continue;
                }

                p.Elapsed += dt;
                float spreadDur = Mathf.Max(0.08f, p.Plan.SpreadDurationSeconds);
                float holdEnd = spreadDur + Mathf.Max(0.1f, p.Plan.HoldDurationSeconds);
                float dissolveDur = Mathf.Max(0.15f, p.Plan.DissolveDurationSeconds);
                float totalDur = holdEnd + dissolveDur;

                if (p.Elapsed >= totalDur)
                {
                    RecyclePuddleAt(i);
                    continue;
                }

                float spreadProgress = EnemyBloodFluidRules.EvaluateViscousSpread(p.Elapsed / spreadDur);
                float dissolveProgress = p.Elapsed > holdEnd
                    ? EnemyBloodFluidRules.EvaluateDissolveCurve((p.Elapsed - holdEnd) / dissolveDur)
                    : 0f;

                // Crescimento físico suave enquanto escorre no chão
                float curDiameter = Mathf.Lerp(p.Plan.StartRadiusMeters, p.Plan.FinalRadiusMeters, spreadProgress) * 2f;
                p.Go.transform.localScale = new Vector3(curDiameter, curDiameter, 1f);

                p.Mpb.SetFloat(PropSpreadProgress, spreadProgress);
                p.Mpb.SetFloat(PropDissolveProgress, dissolveProgress);
                p.Mpb.SetVector(PropCreepVector, new Vector4(
                    p.LocalCreepUv.x,
                    p.LocalCreepUv.y,
                    p.Elapsed,
                    p.Plan.IsMainCorePool ? 1.15f : 1.0f));
                p.Mpb.SetFloat(PropAlpha, 1f - dissolveProgress * 0.15f);
                p.Mr.SetPropertyBlock(p.Mpb);
            }
        }

        private void SpawnLandedPuddle(PendingLanding pending)
        {
            Vector3 probePos = new Vector3(
                pending.OriginWorld.x + pending.Plan.OffsetX,
                pending.FallbackGroundY,
                pending.OriginWorld.z + pending.Plan.OffsetZ);

            float groundY = SampleGroundHeight(probePos, pending.FallbackGroundY, pending.GroundYSampler, out Vector3 normal);
            Vector3 landPos = new Vector3(probePos.x, groundY, probePos.z);

            // Micro-splash ao atingir o solo!
            if (Application.isPlaying && pending.SpawnLandingCrown)
            {
                SpawnGroundImpactSplash(landPos + normal * 0.04f, pending.Palette, pending.Plan.FinalRadiusMeters);
            }

            var puddle = AcquirePuddleSlot();
            puddle.Plan = pending.Plan;
            puddle.Palette = pending.Palette;
            puddle.Elapsed = 0f;
            puddle.SpawnOrder = _simClock;
            puddle.InUse = true;

            // Pequeno escalonamento de altura (0.022m..0.048m) para evitar z-fighting entre poças vizinhas
            float microLift = 0.024f + ((_layerOrderCounter++ & 15) * 0.0016f);
            puddle.Go.transform.position = landPos + normal * microLift;

            // Alinha o quad 100% plano na normal do solo (regra VfxGroundAlign: +Z da frente do quad olhando p/ baixo -> -normal)
            Vector3 forwardOnGround = Vector3.ProjectOnPlane(
                Quaternion.Euler(0f, pending.Plan.YawDegrees, 0f) * Vector3.forward,
                normal);
            if (forwardOnGround.sqrMagnitude < 0.0001f)
                forwardOnGround = Vector3.ProjectOnPlane(Vector3.forward, normal);
            forwardOnGround.Normalize();
            // Unity Quad normal aponta em -Z local; olhando ao longo de -normal com up = forwardOnGround deixa a face visível voltada p/ +normal!
            puddle.Go.transform.rotation = Quaternion.LookRotation(-normal, forwardOnGround);

            // Vetor de escorrimento no espaço UV do quad: combina declive real do terreno + inércia do impacto!
            Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal);
            Vector3 momentum = new Vector3(pending.Plan.CreepDirX, 0f, pending.Plan.CreepDirZ);
            Vector3 worldCreep = Vector3.ProjectOnPlane(momentum * 0.65f + downhill * 2.2f, normal);
            if (worldCreep.sqrMagnitude > 0.0001f) worldCreep.Normalize();

            Vector3 quadRight = puddle.Go.transform.right;
            Vector3 quadUp = puddle.Go.transform.up;
            float creepU = Vector3.Dot(worldCreep, quadRight) * pending.Plan.CreepDistanceUv;
            float creepV = Vector3.Dot(worldCreep, quadUp) * pending.Plan.CreepDistanceUv;
            puddle.LocalCreepUv = new Vector2(creepU, creepV);

            float startDia = pending.Plan.StartRadiusMeters * 2f;
            puddle.Go.transform.localScale = new Vector3(startDia, startDia, 1f);

            bool useVariantB = pending.Plan.TextureVariant != 0 && _puddleMatB != null;
            puddle.Mr.sharedMaterial = useVariantB ? _puddleMatB : _puddleMatA;

            puddle.Mpb.Clear();
            puddle.Mpb.SetColor(PropCoreColor, ToColor(pending.Palette.PuddleCoreColor));
            puddle.Mpb.SetColor(PropEdgeColor, ToColor(pending.Palette.PuddleEdgeColor));
            puddle.Mpb.SetColor(PropEmissionColor, ToColor(pending.Palette.EmissionColor));
            puddle.Mpb.SetFloat(PropEmissionStrength, pending.Palette.EmissionStrength);
            puddle.Mpb.SetFloat(PropWetness, pending.Palette.Wetness);
            puddle.Mpb.SetFloat(PropBumpScale, pending.Plan.IsMainCorePool ? 1.25f : 1.05f);
            puddle.Mpb.SetFloat(PropSpreadProgress, 0.04f);
            puddle.Mpb.SetFloat(PropDissolveProgress, 0f);
            puddle.Mpb.SetVector(PropCreepVector, new Vector4(creepU, creepV, 0f, pending.Plan.IsMainCorePool ? 1.15f : 1.0f));
            puddle.Mpb.SetFloat(PropAlpha, 1f);
            puddle.Mr.SetPropertyBlock(puddle.Mpb);

            puddle.Go.SetActive(true);
            _activePuddles.Add(puddle);
            TotalPuddlesSpawned++;
        }

        private ActivePuddle AcquirePuddleSlot()
        {
            if (_activePuddles.Count >= MaxActivePuddles)
            {
                // Recicla a poça mais antiga (FIFO) para manter orçamento constante de draw calls!
                int oldestIdx = 0;
                float oldestTime = float.MaxValue;
                for (int i = 0; i < _activePuddles.Count; i++)
                {
                    if (_activePuddles[i].SpawnOrder < oldestTime)
                    {
                        oldestTime = _activePuddles[i].SpawnOrder;
                        oldestIdx = i;
                    }
                }
                RecyclePuddleAt(oldestIdx);
            }

            while (_puddlePool.Count > 0)
            {
                var reused = _puddlePool.Pop();
                if (reused != null && reused.Go != null)
                    return reused;
            }

            var go = new GameObject($"VfxFluidPuddleDecal_{TotalPuddlesSpawned}");
            go.transform.SetParent(_puddleContainer, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sharedQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _puddleMatA;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            return new ActivePuddle
            {
                Go = go,
                Mr = mr,
                Mpb = new MaterialPropertyBlock()
            };
        }

        private void RecyclePuddleAt(int index)
        {
            var p = _activePuddles[index];
            _activePuddles.RemoveAt(index);
            if (p != null && p.Go != null)
            {
                p.InUse = false;
                p.Go.SetActive(false);
                _puddlePool.Push(p);
                TotalPuddlesRecycled++;
            }
        }

        // ==================== PARTÍCULAS AAA (POOLED VIA VfxPool) ====================

        private void SpawnInternalMistBurst(Vector3 origin, EnemyFluidBurstPlan plan, float scale)
        {
            var pooled = VfxPool.Acquire("enemy_fluid_mist", () => new GameObject("VfxEnemyFluidMistBurst", typeof(ParticleSystem)));
            pooled.SetSafetyLifetime(1.3f);
            var go = pooled.gameObject;
            go.transform.position = origin;
            go.transform.rotation = Quaternion.identity;

            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.7f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f * scale, 4.2f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.65f * scale, 1.45f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.45f;
            main.startColor = ToColor(plan.Palette.MistColor);
            main.maxParticles = 24;
            main.stopAction = ParticleSystemStopAction.Callback;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.burstCount = 1;
            em.SetBurst(0, new ParticleSystem.Burst(0f, (short)Mathf.Max(3, VfxQuality.Count(plan.MistParticleCount))));

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.24f * scale;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.28f, 1.15f),
                new Keyframe(1f, 1.75f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            Color baseC = ToColor(plan.Palette.MistColor);
            grad.SetKeys(
                new[] { new GradientColorKey(baseC, 0f), new GradientColorKey(ToColor(plan.Palette.DropletDarkColor), 1f) },
                new[] { new GradientAlphaKey(baseC.a, 0f), new GradientAlphaKey(baseC.a * 0.72f, 0.40f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = _mistMat;

            ps.Play();
        }

        private void SpawnBallisticDropletsBurst(Vector3 origin, float groundY, Vector3 hitDir, EnemyFluidBurstPlan plan, bool isDeath)
        {
            var pooled = VfxPool.Acquire("enemy_fluid_droplets", () => new GameObject("VfxEnemyFluidDroplets", typeof(ParticleSystem)));
            pooled.SetSafetyLifetime(1.6f);
            var go = pooled.gameObject;
            go.transform.position = origin;
            go.transform.rotation = isDeath
                ? Quaternion.identity
                : Quaternion.LookRotation((hitDir + Vector3.up * 0.38f).normalized, Vector3.up);

            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.9f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, isDeath ? 0.78f : 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(plan.DropletSpeedMin, plan.DropletSpeedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(isDeath ? 0.16f : 0.11f, isDeath ? 0.44f : 0.28f);
            main.gravityModifier = plan.GravityMetersPerSecondSq / 9.81f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                ToColor(plan.Palette.DropletBrightColor),
                ToColor(plan.Palette.DropletDarkColor));
            main.maxParticles = 96;
            main.stopAction = ParticleSystemStopAction.Callback;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.burstCount = 1;
            em.SetBurst(0, new ParticleSystem.Burst(0f, (short)Mathf.Max(6, VfxQuality.Count(plan.DropletParticleCount))));

            var shape = ps.shape;
            shape.enabled = true;
            if (isDeath)
            {
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.28f;
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 44f;
                shape.radius = 0.14f;
            }

            // Impulso suave para cima + vetor do golpe fatal para formar arco parabólico cinematográfico!
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(hitDir.x * (isDeath ? 1.45f : 0.8f));
            vel.y = new ParticleSystem.MinMaxCurve(isDeath ? 2.4f : 1.1f);
            vel.z = new ParticleSystem.MinMaxCurve(hitDir.z * (isDeath ? 1.45f : 0.8f));

            // 2×2 sprite sheet aleatório por gota!
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.99f);

            // Colisão física com plano do solo para gotas baterem no chão e espalharem!
            ConfigureFloorCollision(ps, groundY + 0.03f, bounce: 0.14f, dampen: 0.72f, lifetimeLoss: 0.45f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.95f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.085f;
            psr.lengthScale = 1.75f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = _dropletMat;

            ps.Play();
        }

        private void SpawnGroundImpactSplash(Vector3 groundPos, EnemyFluidPalette palette, float puddleRadius)
        {
            var pooled = VfxPool.Acquire("enemy_fluid_impact_crown", () => new GameObject("VfxEnemyFluidLandingSplash", typeof(ParticleSystem)));
            pooled.SetSafetyLifetime(0.8f);
            var go = pooled.gameObject;
            go.transform.position = groundPos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.35f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.8f * Mathf.Clamp(puddleRadius, 0.6f, 1.8f));
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            main.gravityModifier = 1.85f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                ToColor(palette.DropletBrightColor),
                ToColor(palette.DropletDarkColor));
            main.maxParticles = 18;
            main.stopAction = ParticleSystemStopAction.Callback;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.burstCount = 1;
            em.SetBurst(0, new ParticleSystem.Burst(0f, (short)Mathf.Max(4, VfxQuality.Count(10))));

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 58f;
            shape.radius = Mathf.Clamp(puddleRadius * 0.24f, 0.08f, 0.45f);

            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(1f); // quadrante coroa de splash!

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.06f;
            psr.lengthScale = 1.45f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = _dropletMat;

            ps.Play();
        }

        private void SpawnRobotElectricExplosion(Vector3 origin, float groundY, EnemyFluidBurstPlan plan, float scale)
        {
            // 1) Explosão de 56..96 faíscas metálicas incandescentes quicando no chão!
            SpawnRobotBouncingSparks(origin, groundY, plan.Palette, plan.RobotSparkCount, scale);

            // 2) Clarão central de curto-circuito elétrico com arcos recortados (vfx_robot_spark_arc)
            var pooledArc = VfxPool.Acquire("enemy_robot_arc_burst", () => new GameObject("VfxRobotElectricArcBurst", typeof(ParticleSystem)));
            pooledArc.SetSafetyLifetime(0.85f);
            var go = pooledArc.gameObject;
            go.transform.position = origin;
            go.transform.rotation = Quaternion.identity;

            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.38f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.15f * scale, 2.35f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                ToColor(plan.Palette.SparkCoreColor),
                ToColor(plan.Palette.SparkOuterColor));
            main.maxParticles = 16;
            main.stopAction = ParticleSystemStopAction.Callback;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.burstCount = 2;
            em.SetBurst(0, new ParticleSystem.Burst(0.00f, (short)Mathf.Max(2, plan.RobotArcCount / 2)));
            em.SetBurst(1, new ParticleSystem.Burst(0.09f, (short)Mathf.Max(2, plan.RobotArcCount / 2)));

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f * scale;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(ToColor(plan.Palette.SparkOuterColor), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.88f, 0.38f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = _sparkArcMat;
            ps.Play();

            // 3) Raios fractais elétricos 3D adicionais saindo do chassi do robô!
            ProceduralFractalLightningRenderer.SpawnRadialImpactStreaks(
                origin,
                2.8f * scale,
                ToColor(plan.Palette.SparkOuterColor),
                streakCount: Mathf.Clamp(plan.RobotArcCount, 5, 14),
                duration: 0.30f);
        }

        private void SpawnRobotBouncingSparks(Vector3 origin, float groundY, EnemyFluidPalette palette, int sparkCount, float scale)
        {
            var pooled = VfxPool.Acquire("enemy_robot_sparks", () => new GameObject("VfxRobotDeathSparks", typeof(ParticleSystem)));
            pooled.SetSafetyLifetime(1.6f);
            var go = pooled.gameObject;
            go.transform.position = origin;
            go.transform.rotation = Quaternion.identity;

            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.85f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.36f, 0.92f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.8f * scale, 13.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.gravityModifier = 1.65f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                ToColor(palette.SparkCoreColor),
                new Color(1.0f, 0.72f, 0.24f, 1f)); // mescla faísca branca-elétrica + brasa metálica dourada!
            main.maxParticles = 112;
            main.stopAction = ParticleSystemStopAction.Callback;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.burstCount = 2;
            short firstWave = (short)Mathf.Max(10, VfxQuality.Count(Mathf.RoundToInt(sparkCount * 0.72f)));
            short secondWave = (short)Mathf.Max(4, VfxQuality.Count(Mathf.RoundToInt(sparkCount * 0.28f)));
            em.SetBurst(0, new ParticleSystem.Burst(0.00f, firstWave));
            em.SetBurst(1, new ParticleSystem.Burst(0.11f, secondWave));

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.22f * scale;

            // Quica no chão como faíscas incandescentes de solda / curto-circuito!
            ConfigureFloorCollision(ps, groundY + 0.03f, bounce: 0.50f, dampen: 0.24f, lifetimeLoss: 0.18f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(1.0f, 0.80f, 0.32f), 0.42f),
                    new GradientColorKey(ToColor(palette.SparkOuterColor), 0.82f),
                    new GradientColorKey(new Color(0.12f, 0.45f, 1.0f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.95f, 0.65f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.11f;
            psr.lengthScale = 3.2f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = _sparkNeedleMat;

            ps.Play();
        }

        private static void ConfigureFloorCollision(ParticleSystem ps, float floorY, float bounce, float dampen, float lifetimeLoss)
        {
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.bounce = new ParticleSystem.MinMaxCurve(bounce);
            col.dampen = new ParticleSystem.MinMaxCurve(dampen);
            col.lifetimeLoss = new ParticleSystem.MinMaxCurve(lifetimeLoss);
            col.minKillSpeed = 0.25f;
            col.radiusScale = 0.25f;
            col.collidesWith = Physics.DefaultRaycastLayers;
            // Mantém colisão barata em partículas mesmo em cenas lotadas
            col.quality = ParticleSystemCollisionQuality.Low;
        }

        private static float SampleGroundHeight(
            Vector3 probePos,
            float fallbackGroundY,
            Func<Vector3, float, float> groundYSampler,
            out Vector3 normal)
        {
            normal = Vector3.up;
            float y = fallbackGroundY;

            if (groundYSampler != null)
            {
                try { y = groundYSampler(probePos, fallbackGroundY); }
                catch { y = fallbackGroundY; }
            }

            if (VfxGroundAlign.TrySampleGround(new Vector3(probePos.x, y, probePos.z), out Vector3 hitPt, out Vector3 hitNorm, maxUp: 1.5f, maxDown: 3.5f))
            {
                normal = hitNorm;
                // Usa a altura física do collider se estiver próxima do sampler do mapa
                if (groundYSampler == null || Mathf.Abs(hitPt.y - y) < 1.25f)
                    y = hitPt.y;
            }

            return y;
        }

        private static Color ToColor(FluidColorRgba c) => new Color(c.R, c.G, c.B, c.A);

        // ==================== CARREGAMENTO ÚNICO DE SHADERS, TEXTURAS E MATERIAIS ====================

        private static void EnsureSharedAssets()
        {
            if (_sharedQuadMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _sharedQuadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Destroy(tmp);
                else DestroyImmediate(tmp);
            }

            if (_puddleShader == null)
                _puddleShader = Resources.Load<Shader>(ShaderResourcePath)
                             ?? Shader.Find(ShaderName)
                             ?? Shader.Find("Universal Render Pipeline/Unlit")
                             ?? Shader.Find("Sprites/Default");

            if (_splatTexA == null) _splatTexA = Resources.Load<Texture2D>(TexRoot + "vfx_fluid_puddle_splatter_a") ?? CreateFallbackWhiteTex();
            if (_splatTexB == null) _splatTexB = Resources.Load<Texture2D>(TexRoot + "vfx_fluid_puddle_splatter_b") ?? _splatTexA;
            if (_normalTexA == null) _normalTexA = Resources.Load<Texture2D>(TexRoot + "vfx_fluid_puddle_normal_a") ?? CreateFallbackNormalTex();
            if (_normalTexB == null) _normalTexB = Resources.Load<Texture2D>(TexRoot + "vfx_fluid_puddle_normal_b") ?? _normalTexA;
            if (_flowNoiseTex == null) _flowNoiseTex = Resources.Load<Texture2D>(TexRoot + "vfx_fluid_flow_noise") ?? CreateFallbackWhiteTex();
            if (_dropletSheetTex == null) _dropletSheetTex = Resources.Load<Texture2D>(TexRoot + "vfx_fluid_droplet_sheet") ?? CreateFallbackWhiteTex();
            if (_burstMistTex == null) _burstMistTex = Resources.Load<Texture2D>(TexRoot + "vfx_fluid_burst_mist") ?? CreateFallbackWhiteTex();
            if (_sparkArcTex == null) _sparkArcTex = Resources.Load<Texture2D>(TexRoot + "vfx_robot_spark_arc") ?? CreateFallbackWhiteTex();
            if (_sparkNeedleTex == null) _sparkNeedleTex = Resources.Load<Texture2D>(TexRoot + "vfx_robot_spark_needle") ?? CreateFallbackWhiteTex();

            if (_puddleMatA == null)
                _puddleMatA = CreatePuddleMaterial("MAT_EnemyFluidPuddle_A", _splatTexA, _normalTexA);
            if (_puddleMatB == null)
                _puddleMatB = CreatePuddleMaterial("MAT_EnemyFluidPuddle_B", _splatTexB, _normalTexB);
            if (_dropletMat == null)
                _dropletMat = CreateParticleMaterial("MAT_EnemyFluidDroplets", _dropletSheetTex, additive: false);
            if (_mistMat == null)
                _mistMat = CreateParticleMaterial("MAT_EnemyFluidMist", _burstMistTex, additive: false);
            if (_sparkNeedleMat == null)
                _sparkNeedleMat = CreateParticleMaterial("MAT_RobotSparkNeedle", _sparkNeedleTex, additive: true);
            if (_sparkArcMat == null)
                _sparkArcMat = CreateParticleMaterial("MAT_RobotSparkArc", _sparkArcTex, additive: true);
        }

        private static Material CreatePuddleMaterial(string matName, Texture2D splat, Texture2D normal)
        {
            var mat = new Material(_puddleShader) { name = matName };
            mat.SetTexture(PropMainTex, splat);
            mat.SetTexture(PropBumpMap, normal);
            mat.SetTexture(PropNoiseTex, _flowNoiseTex);
            mat.renderQueue = (int)RenderQueue.Transparent + 12;
            return mat;
        }

        private static Material CreateParticleMaterial(string matName, Texture2D tex, bool additive)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Sprites/Default")
                     ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(sh) { name = matName };
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f); // 0=Alpha, 2=Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            if (additive) mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + (additive ? 24 : 18);
            return mat;
        }

        private static Texture2D CreateFallbackWhiteTex()
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static Texture2D CreateFallbackNormalTex()
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.5f, 0.5f, 1f, 1f);
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }
}
