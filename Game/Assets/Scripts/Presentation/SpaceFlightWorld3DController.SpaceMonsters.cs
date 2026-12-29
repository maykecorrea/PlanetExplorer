using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public struct SpaceMonsterSkillTelegraphSnapshot
    {
        public bool IsActive;
        public string SpeciesId;
        public string MonsterName;
        public int MonsterLevel;
        public int ThreatTier;
        public int SkillIndex;
        public string SkillId;
        public string SkillName;
        public string SkillDescription;
        public string CounterplayHint;
        public string IconResourcePath;
        public string PortraitResourcePath;
        public SpaceMonsterSkillUxArchetype UxArchetype;
        public SpaceMonsterStatusEffect StatusEffect;
        public float CastProgress01;
        public float PostCastFade01;
        public bool IsUltimate;
        public float DistanceMeters;
        public Vector3 MonsterWorldPos;
        public string PrimaryHex;
        public string SecondaryHex;
    }

    public struct SpacePlayerMonsterDebuffSnapshot
    {
        public SpaceMonsterStatusEffect Effect;
        public float RemainingSeconds;
        public float DurationSeconds;
        public string SourceSkillIconPath;
        public string LabelPt;
        public string LabelEn;
        public string AccentHex;
    }

    /// <summary>
    /// Runtime 3D completo dos 11 Monstros Espaciais (33 criaturas vivas simultaneas):
    /// - Distribuicao estratificada 3D sem sobreposicao nem keep-out de planetas/hubs/buracos negros.
    /// - Locomocao zero-G anti-amontoamento (repulsao suave + dura cubica + swirl + separacao par-a-par).
    /// - IA de combate + todas as 33 skills unicas com 10 arquetipos de VFX 3D reais.
    /// - Debuffs temporizados na nave do jogador + recompensas completas de RPG + Bestiario + respawn.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private const float SpaceMonsterTargetLockRange = 850f;
        private const float SpaceMonsterTelegraphMaxRange = 1100f;
        private const float SpaceMonsterDeathPersistSec = 2.10f;
        private const float SpaceMonsterPostCastFadeSec = 1.45f;
        private const float SpaceMonsterRespawnNormalSec = 35f;
        private const float SpaceMonsterRespawnEliteSec = 55f;
        private const float SpaceMonsterRespawnApexSec = 90f;
        private const float SpaceMonsterMothershipHullRadius = 180f;

        private sealed class SpaceMonsterHitTag
        {
            public int MonsterIndex;
        }

        internal sealed class SpaceMonsterEntity
        {
            public int Index;
            public SpaceMonsterSpeciesDef Species;
            public int InstanceIndex;
            public int Level;
            public float Hp;
            public float MaxHp;
            public float Shield;
            public float MaxShield;
            public float ShieldRegenDelay;
            public bool IsAlive;
            public float RespawnTimer;
            public float DeathHideTimer;
            public float SpawnTimer;
            public float HitFlashTimer;
            public float AttackCooldown;
            public readonly float[] SkillCooldowns = new float[3];
            public int CastingSkillIndex = -1;
            public float CastElapsed;
            public float CastDuration;
            public float PostCastFadeTimer;
            public bool InCombat;
            public float AggroHoldTimer;
            public int LastAttackerAllyIndex = -1;
            public float LastAttackerAllyTimer;
            public bool AttackingMothership;
            public bool PlayerTagged;
            public float BarrierRegenTimer;
            public float LungeTimer;
            public Vector3 LungeDir;
            public float LungeSpeed;
            public bool LungeHitDone;
            public SpaceMonsterSkillDef ActiveLungeSkill;
            public SpaceMonsterLocomotionState Loco;
            public Transform Root;
            public GameObject VisualGo;
            public SpaceMonsterAnimationDriver AnimDriver;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public Light AuraLight;
            public GameObject CastSigilGo;
            public Material CastSigilMat;
        }

        private sealed class SpaceMonsterProjectileVfx
        {
            public GameObject Go;
            public Vector3 Velocity;
            public float Speed;
            public float TurnRate;
            public float LifeRemaining;
            public float Age;
            public float Damage;
            public float ShieldPierce01;
            public float HitRadius;
            public bool Homing;
            public SpaceMonsterStatusEffect Status;
            public float StatusDuration;
            public string SkillIconPath;
            public string AccentHex;
            public Color Color;
            public SpaceMonsterEntity Source;
        }

        private sealed class SpaceMonsterBeamVfx
        {
            public GameObject Root;
            public Material CoreMat;
            public Material SheathMat;
            public SpaceMonsterEntity Source;
            public Vector3 StartOffset;
            public Vector3 CurrentDir;
            public Vector3 SweepAxis;
            public float SweepSpeedRad;
            public float Length;
            public float Width;
            public float LifeRemaining;
            public float Duration;
            public float TickTimer;
            public float DamagePerTick;
            public float ShieldPierce01;
            public SpaceMonsterStatusEffect Status;
            public float StatusDuration;
            public string SkillIconPath;
            public string AccentHex;
            public Color Color;
        }

        private sealed class SpaceMonsterZoneVfx
        {
            public GameObject Root;
            public Material OuterMat;
            public Material InnerMat;
            public Vector3 WorldPos;
            public float Radius;
            public float LifeRemaining;
            public float Duration;
            public float TickTimer;
            public float DamagePerTick;
            public float ShieldPierce01;
            public SpaceMonsterStatusEffect Status;
            public float StatusDuration;
            public string SkillIconPath;
            public string AccentHex;
            public Color Color;
            public SpaceMonsterEntity Source;
        }

        private sealed class SpaceMonsterTetherVfx
        {
            public GameObject Root;
            public LineRenderer Line;
            public Material LineMat;
            public SpaceMonsterEntity Source;
            public float LifeRemaining;
            public float Duration;
            public float TickTimer;
            public float DamagePerTick;
            public float PullStrength;
            public float ShieldPierce01;
            public SpaceMonsterStatusEffect Status;
            public float StatusDuration;
            public string SkillIconPath;
            public string AccentHex;
            public Color Color;
        }

        private sealed class SpaceMonsterDelayedVolley
        {
            public SpaceMonsterEntity Source;
            public SpaceMonsterSkillDef Skill;
            public GameObject SealGo;
            public Material SealMat;
            public Vector3 LocalOffset;
            public float DelayRemaining;
            public float Speed;
            public float Damage;
            public Color Color;
            public float SpinDeg;
        }

        private sealed class SpaceMonsterDebuffEntry
        {
            public SpaceMonsterStatusEffect Effect;
            public float RemainingSeconds;
            public float DurationSeconds;
            public float TickAccum;
            public string SourceSkillIconPath;
            public string AccentHex;
            public SpaceMonsterEntity Source;
        }

        private readonly List<SpaceMonsterEntity> _spaceMonsters = new List<SpaceMonsterEntity>(36);
        private readonly List<SpaceMonsterKeepOutZone> _spaceMonsterKeepOutZones = new List<SpaceMonsterKeepOutZone>(48);
        private readonly List<CosmicVec3> _smScratchPositions = new List<CosmicVec3>(36);
        private readonly List<float> _smScratchSepRadii = new List<float>(36);
        private readonly List<int> _smScratchIndices = new List<int>(36);

        private readonly List<SpaceMonsterProjectileVfx> _smProjectiles = new List<SpaceMonsterProjectileVfx>(64);
        private readonly List<SpaceMonsterBeamVfx> _smBeams = new List<SpaceMonsterBeamVfx>(8);
        private readonly List<SpaceMonsterZoneVfx> _smZones = new List<SpaceMonsterZoneVfx>(8);
        private readonly List<SpaceMonsterTetherVfx> _smTethers = new List<SpaceMonsterTetherVfx>(6);
        private readonly List<SpaceMonsterDelayedVolley> _smDelayedVolleys = new List<SpaceMonsterDelayedVolley>(16);

        private readonly List<SpaceMonsterDebuffEntry> _activeMonsterDebuffs = new List<SpaceMonsterDebuffEntry>(8);
        private readonly List<SpacePlayerMonsterDebuffSnapshot> _activeMonsterDebuffSnapshots = new List<SpacePlayerMonsterDebuffSnapshot>(8);
        private readonly Dictionary<string, Texture2D> _smSigilTextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private Transform _spaceMonstersRoot;
        private int _lockedSpaceMonsterIndex = -1;
        private uint _smRngState = 0x5A17C93Du;
        private int _smSessionSeed = 1337;
        private int _smRespawnSeq;
        private SpaceMonsterSkillTelegraphSnapshot _activeSpaceMonsterTelegraph;
        private int _smLastCastingIdx = -1;
        private float _smPostCastFadeTimer;
        private SpaceMonsterSkillTelegraphSnapshot _smLastTelegraphSnap;

        public SpaceMonsterSkillTelegraphSnapshot ActiveSpaceMonsterTelegraph
        {
            get => _activeSpaceMonsterTelegraph;
            private set => _activeSpaceMonsterTelegraph = value;
        }

        public IReadOnlyList<SpacePlayerMonsterDebuffSnapshot> ActiveSpaceMonsterDebuffs => _activeMonsterDebuffSnapshots;

        public int AliveSpaceMonsterCount
        {
            get
            {
                int alive = 0;
                for (int i = 0; i < _spaceMonsters.Count; i++)
                    if (_spaceMonsters[i] != null && _spaceMonsters[i].IsAlive) alive++;
                return alive;
            }
        }

        public int TotalSpaceMonstersKilled { get; private set; }

        private void BuildSpaceMonsters()
        {
            ClearSpaceMonsters();
            if (_worldRoot == null || PhysicsWorld == null) return;

            SpaceMonsterCatalog.EnsureInitialized();

            var container = new GameObject("SpaceMonstersRoot");
            _spaceMonstersRoot = container.transform;
            _spaceMonstersRoot.SetParent(_worldRoot, false);

            _smSessionSeed = unchecked(System.Environment.TickCount ^ (int)(DateTime.UtcNow.Ticks & 0xFFFFFFFFL) ^ GetHashCode());
            if (_smSessionSeed == 0) _smSessionSeed = 7919;
            _smRngState = (uint)(_smSessionSeed ^ unchecked((int)0x9E3779B9));
            if (_smRngState == 0u) _smRngState = 0x6D2B79F5u;

            RefreshSpaceMonsterKeepOutZones();

            CosmicVec3 playerStartLocal = PhysicsWorld.Ship != null ? PhysicsWorld.Ship.Position : CosmicVec3.Zero;
            var spawns = SpaceMonsterMovementRules.GenerateInitialUniverseSpawns(_smSessionSeed, _spaceMonsterKeepOutZones, playerStartLocal);

            for (int i = 0; i < spawns.Count; i++)
            {
                var sp = spawns[i];
                var def = SpaceMonsterCatalog.GetSpecies(sp.SpeciesId);
                if (def == null) continue;

                var entity = CreateSpaceMonsterEntity(i, def, sp);
                _spaceMonsters.Add(entity);
            }
        }

        private void ClearSpaceMonsters()
        {
            for (int i = 0; i < _smProjectiles.Count; i++)
                if (_smProjectiles[i]?.Go != null) SafeDestroy(_smProjectiles[i].Go);
            _smProjectiles.Clear();

            for (int i = 0; i < _smBeams.Count; i++)
            {
                var b = _smBeams[i];
                if (b?.CoreMat != null) SafeDestroy(b.CoreMat);
                if (b?.SheathMat != null) SafeDestroy(b.SheathMat);
                if (b?.Root != null) SafeDestroy(b.Root);
            }
            _smBeams.Clear();

            for (int i = 0; i < _smZones.Count; i++)
            {
                var z = _smZones[i];
                if (z?.OuterMat != null) SafeDestroy(z.OuterMat);
                if (z?.InnerMat != null) SafeDestroy(z.InnerMat);
                if (z?.Root != null) SafeDestroy(z.Root);
            }
            _smZones.Clear();

            for (int i = 0; i < _smTethers.Count; i++)
            {
                var t = _smTethers[i];
                if (t?.LineMat != null) SafeDestroy(t.LineMat);
                if (t?.Root != null) SafeDestroy(t.Root);
            }
            _smTethers.Clear();

            for (int i = 0; i < _smDelayedVolleys.Count; i++)
            {
                var v = _smDelayedVolleys[i];
                if (v?.SealMat != null) SafeDestroy(v.SealMat);
                if (v?.SealGo != null) SafeDestroy(v.SealGo);
            }
            _smDelayedVolleys.Clear();

            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m?.CastSigilMat != null) SafeDestroy(m.CastSigilMat);
                if (m?.Root != null) SafeDestroy(m.Root.gameObject);
            }
            _spaceMonsters.Clear();

            if (_spaceMonstersRoot != null)
            {
                SafeDestroy(_spaceMonstersRoot.gameObject);
                _spaceMonstersRoot = null;
            }

            _activeMonsterDebuffs.Clear();
            _activeMonsterDebuffSnapshots.Clear();
            _activeSpaceMonsterTelegraph = default;
            _smLastTelegraphSnap = default;
            _smLastCastingIdx = -1;
            _smPostCastFadeTimer = 0f;
            _lockedSpaceMonsterIndex = -1;
        }

        internal void ClearSpaceMonsterCombatStateOnDeath()
        {
            _activeMonsterDebuffs.Clear();
            _activeMonsterDebuffSnapshots.Clear();
            _activeSpaceMonsterTelegraph = default;
            _smLastTelegraphSnap = default;
            _smLastCastingIdx = -1;
            _smPostCastFadeTimer = 0f;
            _lockedSpaceMonsterIndex = -1;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null) continue;
                m.CastingSkillIndex = -1;
                m.CastElapsed = 0f;
                m.PostCastFadeTimer = 0f;
                if (m.CastSigilGo != null && m.CastSigilGo.activeSelf)
                    m.CastSigilGo.SetActive(false);
            }
        }

        private void RefreshSpaceMonsterKeepOutZones()
        {
            _spaceMonsterKeepOutZones.Clear();
            if (PhysicsWorld == null) return;

            if (PhysicsWorld.Bodies != null)
            {
                for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
                {
                    var b = PhysicsWorld.Bodies[i];
                    if (b == null) continue;
                    float r = b.IsStar
                        ? Mathf.Max(b.AtmosphereRadius, b.SurfaceRadius * 1.6f) + 220f
                        : Mathf.Max(b.SurfaceRadius, b.AtmosphereRadius) + 80f;
                    _spaceMonsterKeepOutZones.Add(new SpaceMonsterKeepOutZone(b.Position, r));
                }
            }

            if (PhysicsWorld.OrbitalHubs != null)
            {
                for (int i = 0; i < PhysicsWorld.OrbitalHubs.Count; i++)
                {
                    var h = PhysicsWorld.OrbitalHubs[i];
                    if (h == null) continue;
                    float r = Mathf.Max(h.SurfaceRadius, h.AtmosphereRadius) + 90f;
                    _spaceMonsterKeepOutZones.Add(new SpaceMonsterKeepOutZone(h.Position, r));
                }
            }

            if (PhysicsWorld.BlackHoles != null)
            {
                for (int i = 0; i < PhysicsWorld.BlackHoles.Count; i++)
                {
                    var bh = PhysicsWorld.BlackHoles[i];
                    if (bh == null) continue;
                    float r = Mathf.Max(bh.AccretionOuterRadius, bh.NoEscapeCaptureRadius) + 120f;
                    _spaceMonsterKeepOutZones.Add(new SpaceMonsterKeepOutZone(bh.Position, r));
                }
            }
        }

        private SpaceMonsterEntity CreateSpaceMonsterEntity(int index, SpaceMonsterSpeciesDef def, SpaceMonsterSpawnResult sp)
        {
            float levelRatio = def.MaxLevel > def.MinLevel
                ? (sp.Level - def.MinLevel) / (float)(def.MaxLevel - def.MinLevel)
                : 0f;
            float statScale = Mathf.Lerp(1.0f, 1.38f, Mathf.Clamp01(levelRatio));

            Color pri = ParseSmHex(def.PrimaryHex, new Color(0.25f, 0.90f, 1.0f));
            Color sec = ParseSmHex(def.SecondaryHex, new Color(0.65f, 0.35f, 1.0f));

            var rootGo = new GameObject($"SpaceMonster_{def.SpeciesId}_{sp.InstanceIndex}");
            rootGo.transform.SetParent(_spaceMonstersRoot, false);
            rootGo.transform.localPosition = ToV3(sp.Position);
            Vector3 fwd = ToV3(sp.InitialForward);
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            rootGo.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);

            GameObject visualGo = BuildSpaceMonsterVisual(def, pri, sec, rootGo.transform);
            var driver = SpaceMonsterAnimationDriver.Attach(visualGo, def);

            // Luz suave de aura para destacar monstros cosmicos no espaco profundo
            var auraGo = new GameObject("AuraLight");
            auraGo.transform.SetParent(rootGo.transform, false);
            var auraLight = auraGo.AddComponent<Light>();
            auraLight.type = LightType.Point;
            auraLight.color = pri;
            auraLight.range = Mathf.Clamp(def.ScaleMeters * 2.1f, 36f, 145f);
            auraLight.intensity = def.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 2.4f : 1.5f;
            auraLight.shadows = LightShadows.None;

            // Sigilo sagrado 3D para telegrafar conjuracao de skill
            var sigilMat = CreateSmAdditiveTexMaterial(LoadSmSigilTexture(def.SigilResourcePath), pri, 1.8f);
            var sigilGo = CreateMeshVisualObject("CastSigil3D", rootGo.transform, GetOrCreateUnitQuadMesh(), sigilMat);
            sigilGo.transform.localPosition = Vector3.zero;
            sigilGo.transform.localScale = Vector3.one * (def.ScaleMeters * 0.9f);
            sigilGo.SetActive(false);

            var entity = new SpaceMonsterEntity
            {
                Index = index,
                Species = def,
                InstanceIndex = sp.InstanceIndex,
                Level = sp.Level,
                MaxHp = def.MaxHp * statScale,
                Hp = def.MaxHp * statScale,
                MaxShield = def.MaxBioShield * statScale,
                Shield = def.MaxBioShield * statScale,
                IsAlive = true,
                SpawnTimer = 1.5f,
                AttackCooldown = 1.2f + (index % 5) * 0.35f,
                Root = rootGo.transform,
                VisualGo = visualGo,
                AnimDriver = driver,
                PrimaryColor = pri,
                SecondaryColor = sec,
                AuraLight = auraLight,
                CastSigilGo = sigilGo,
                CastSigilMat = sigilMat,
                Loco = new SpaceMonsterLocomotionState
                {
                    Position = sp.Position,
                    Velocity = CosmicVec3.Zero,
                    Forward = sp.InitialForward.SqrMagnitude > 0.0001f ? sp.InitialForward.Normalized : CosmicVec3.Forward,
                    WanderTarget = sp.WanderAnchor,
                    WanderTimer = 2.5f + (index % 7) * 1.4f,
                    BobPhase = (index * 1.37f) % 6.283185f,
                    SeparationRadius = def.SeparationRadiusMeters,
                    MaxSpeed = def.MoveSpeed,
                    TurnRateRad = def.TurnRateRad,
                    MinZoneRadius = def.MinZoneRadius,
                    MaxZoneRadius = def.MaxZoneRadius,
                    InCombat = false,
                    PreferredCombatRange = def.PreferredCombatRangeMeters
                }
            };

            if (driver != null) driver.TriggerSpawn();
            return entity;
        }

        private GameObject BuildSpaceMonsterVisual(SpaceMonsterSpeciesDef def, Color pri, Color sec, Transform parent)
        {
            GameObject prefab = null;
            if (!string.IsNullOrEmpty(def.ModelResourcePath))
                prefab = Resources.Load<GameObject>(def.ModelResourcePath);

            GameObject visual;
            if (prefab != null)
            {
                visual = Instantiate(prefab, parent, false);
                visual.name = "Model_" + def.SpeciesId;
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;

                // Normaliza escala pelo maior eixo dos bounds renderizaveis (suporta FBX 4m ou qualquer escala)
                float maxDim = ComputeHierarchyMaxDimension(visual);
                float targetScale = def.ScaleMeters / Mathf.Max(0.25f, maxDim);
                visual.transform.localScale = Vector3.one * targetScale;
            }
            else
            {
                // Fallback 3D procedural caso o FBX ainda esteja sendo processado ou em teste headless
                visual = new GameObject("ProceduralFallback_" + def.SpeciesId);
                visual.transform.SetParent(parent, false);
                visual.transform.localPosition = Vector3.zero;

                var bodyMesh = GetOrCreateCachedSmoothSphereMesh(18, 12);
                var bodyGo = CreateMeshVisualObject("CoreHull", visual.transform, bodyMesh);
                bodyGo.transform.localScale = new Vector3(def.ScaleMeters * 0.42f, def.ScaleMeters * 0.34f, def.ScaleMeters * 0.92f);
                ApplyAdditiveGlowMat(bodyGo.GetComponent<MeshRenderer>(), pri, 1.35f);

                var wingGo = CreateMeshVisualObject("AstralCrest", visual.transform, bodyMesh);
                wingGo.transform.localScale = new Vector3(def.ScaleMeters * 1.05f, def.ScaleMeters * 0.12f, def.ScaleMeters * 0.38f);
                ApplyAdditiveGlowMat(wingGo.GetComponent<MeshRenderer>(), sec, 1.15f);
            }

            return visual;
        }

        private static float ComputeHierarchyMaxDimension(GameObject go)
        {
            if (go == null) return 4.0f;
            bool hasBounds = false;
            Bounds localBounds = default;
            Matrix4x4 worldToRoot = go.transform.worldToLocalMatrix;

            var meshFilters = go.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, mf.sharedMesh.bounds, worldToRoot * mf.transform.localToWorldMatrix);
            }

            var skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || smr.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, smr.sharedMesh.bounds, worldToRoot * smr.transform.localToWorldMatrix);
            }

            if (!hasBounds) return 4.0f;
            return Mathf.Max(localBounds.size.x, localBounds.size.y, localBounds.size.z);
        }

        private void TickSpaceMonstersAndCombat(float dt, bool readLiveInput)
        {
            if (_spaceMonsters.Count == 0 || _shipRoot == null || _worldRoot == null) return;

            bool invuln = InvulnerabilityGuard.IsInvulnerable;
            bool blockPlayerCombat = invuln || _isSpaceShipDead;
            RefreshSpaceMonsterKeepOutZones();

            bool hasMothership = TryGetMothershipWorldCenter(out Vector3 msWorld);
            Vector3 msLocal = hasMothership ? (msWorld - SpaceOriginOffset) : Vector3.zero;
            Vector3 playerWorldPos = _shipRoot.transform.position;
            CosmicVec3 playerLocalPos = PhysicsWorld != null && PhysicsWorld.Ship != null
                ? PhysicsWorld.Ship.Position
                : new CosmicVec3(playerWorldPos.x - SpaceOriginOffset.x, playerWorldPos.y - SpaceOriginOffset.y, playerWorldPos.z - SpaceOriginOffset.z);

            // 1. Prepara listas de posicoes/raios de monstros vivos para anti-clumping
            _smScratchPositions.Clear();
            _smScratchSepRadii.Clear();
            _smScratchIndices.Clear();
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive) continue;
                _smScratchPositions.Add(m.Loco.Position);
                _smScratchSepRadii.Add(m.Loco.SeparationRadius);
                _smScratchIndices.Add(i);
            }

            // 2. Checa se algum monstro ja esta telegrafando skill (evita spam visual simultaneo)
            int activeTelegraphMonsterIdx = -1;
            float bestTelegraphDist = float.MaxValue;
            if (!blockPlayerCombat)
            {
                for (int i = 0; i < _spaceMonsters.Count; i++)
                {
                    var m = _spaceMonsters[i];
                    if (m == null || !m.IsAlive || m.CastingSkillIndex < 0) continue;
                    var sk = m.Species.GetSkill(m.CastingSkillIndex);
                    float maxTeleDist = sk != null
                        ? Mathf.Max(sk.RangeMeters * 1.20f, SpaceMonsterTargetLockRange)
                        : SpaceMonsterTelegraphMaxRange;
                    float d = Vector3.Distance(m.Root.position, playerWorldPos);
                    if (d <= maxTeleDist && d < bestTelegraphDist)
                    {
                        bestTelegraphDist = d;
                        activeTelegraphMonsterIdx = i;
                    }
                }
            }
            bool anyOtherTelegraphing = activeTelegraphMonsterIdx >= 0;

            // 3. Atualiza movimento anti-amontoamento para cada monstro vivo
            for (int k = 0; k < _smScratchIndices.Count; k++)
            {
                int idx = _smScratchIndices[k];
                var m = _spaceMonsters[idx];
                float distToPlayer = CosmicVec3.Distance(m.Loco.Position, playerLocalPos);

                if (m.LastAttackerAllyTimer > 0f)
                {
                    m.LastAttackerAllyTimer = Mathf.Max(0f, m.LastAttackerAllyTimer - dt);
                    if (m.LastAttackerAllyTimer <= 0f)
                    {
                        m.LastAttackerAllyIndex = -1;
                        m.AttackingMothership = false;
                    }
                }

                bool retaliating = false;
                CosmicVec3 retaliateLocalPos = CosmicVec3.Zero;
                if (m.LastAttackerAllyTimer > 0f)
                {
                    if (m.AttackingMothership)
                    {
                        if (hasMothership && Vector3.Distance(ToV3(m.Loco.Position), msLocal) <= 1450f)
                        {
                            retaliating = true;
                            retaliateLocalPos = new CosmicVec3(msLocal.x, msLocal.y, msLocal.z);
                        }
                        else
                        {
                            m.AttackingMothership = false;
                            m.LastAttackerAllyTimer = 0f;
                        }
                    }
                    else if (m.LastAttackerAllyIndex >= 0
                             && TryResolveAliveAlliedFleetAgentLocalPos(m.LastAttackerAllyIndex, out Vector3 allyLocal)
                             && Vector3.Distance(ToV3(m.Loco.Position), allyLocal) <= Mathf.Max(m.Species.AggroRangeMeters * 1.65f, 1450f))
                    {
                        retaliating = true;
                        retaliateLocalPos = new CosmicVec3(allyLocal.x, allyLocal.y, allyLocal.z);
                    }
                    else
                    {
                        m.LastAttackerAllyIndex = -1;
                        m.LastAttackerAllyTimer = 0f;
                    }
                }

                if (m.AggroHoldTimer > 0f) m.AggroHoldTimer = Mathf.Max(0f, m.AggroHoldTimer - dt);
                bool wantPlayerCombat = !blockPlayerCombat && (distToPlayer <= m.Species.AggroRangeMeters || m.AggroHoldTimer > 0f);
                if (distToPlayer > m.Species.AggroRangeMeters * 1.65f && m.AggroHoldTimer <= 0f)
                    wantPlayerCombat = false;

                bool wantCombat = retaliating || wantPlayerCombat;
                m.InCombat = wantCombat;
                m.Loco.InCombat = wantCombat;
                m.Loco.CombatTargetPos = retaliating ? retaliateLocalPos : playerLocalPos;

                CosmicVec3 antiClump = SpaceMonsterMovementRules.ComputeAntiClumpRepulsion(k, _smScratchPositions, _smScratchSepRadii);

                if (blockPlayerCombat && m.LungeTimer > 0f)
                {
                    m.LungeTimer = 0f;
                    m.LungeHitDone = true;
                    m.ActiveLungeSkill = null;
                }

                if (m.LungeTimer > 0f)
                {
                    // Avanco rapido de LungeAmbush respeitando keep-outs planetarios/solares/buracos negros
                    m.LungeTimer = Mathf.Max(0f, m.LungeTimer - dt);
                    Vector3 step = m.LungeDir * (m.LungeSpeed * dt);
                    CosmicVec3 candidatePos = m.Loco.Position + new CosmicVec3(step.x, step.y, step.z);
                    bool blockedByKeepOut = false;
                    for (int kz = 0; kz < _spaceMonsterKeepOutZones.Count; kz++)
                    {
                        var z = _spaceMonsterKeepOutZones[kz];
                        float minClear = z.Radius + m.Species.HitRadiusMeters;
                        float dx = candidatePos.X - z.Center.X;
                        float dy = candidatePos.Y - z.Center.Y;
                        float dz = candidatePos.Z - z.Center.Z;
                        float dSq = dx * dx + dy * dy + dz * dz;
                        if (dSq < minClear * minClear)
                        {
                            float d = Mathf.Sqrt(Mathf.Max(0.0001f, dSq));
                            float inv = 1f / d;
                            candidatePos = new CosmicVec3(
                                z.Center.X + dx * inv * minClear,
                                z.Center.Y + dy * inv * minClear,
                                z.Center.Z + dz * inv * minClear);
                            blockedByKeepOut = true;
                        }
                    }
                    m.Loco.Position = candidatePos;
                    if (blockedByKeepOut) m.LungeTimer = 0f;
                    m.Loco.Forward = new CosmicVec3(m.LungeDir.x, m.LungeDir.y, m.LungeDir.z).Normalized;

                    if (!blockPlayerCombat && !m.LungeHitDone && m.ActiveLungeSkill != null)
                    {
                        float hitD = Vector3.Distance(ToV3(m.Loco.Position) + SpaceOriginOffset, playerWorldPos);
                        if (hitD <= m.Species.HitRadiusMeters + 22f)
                        {
                            m.LungeHitDone = true;
                            float dmg = ComputeSpaceMonsterSkillDamage(m, m.ActiveLungeSkill);
                            ApplySpaceMonsterDamageToPlayer(dmg, m.ActiveLungeSkill.ShieldPierce01, playerWorldPos,
                                m.PrimaryColor, m.ActiveLungeSkill.StatusEffect, m.ActiveLungeSkill.StatusDurationSec,
                                m.ActiveLungeSkill.IconResourcePath, m.ActiveLungeSkill.PrimaryHex, m);
                            SpawnSpaceExplosion(playerWorldPos, scale: 1.55f, isBossExplosion: m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss);
                        }
                    }
                }
                else
                {
                    float speedMult = !blockPlayerCombat && m.CastingSkillIndex >= 0 ? 0.42f : 1.0f;
                    m.Loco.MaxSpeed = m.Species.MoveSpeed * speedMult;
                    SpaceMonsterMovementRules.StepMonsterLocomotion(ref m.Loco, dt, antiClump, _spaceMonsterKeepOutZones, ref _smRngState);
                }

                _smScratchPositions[k] = m.Loco.Position;
            }

            // 4. Separacao par-a-par garantida (nunca colapsa dois monstros no mesmo ponto!)
            SpaceMonsterMovementRules.EnforcePairwiseSeparation(_smScratchPositions, _smScratchSepRadii);
            for (int k = 0; k < _smScratchIndices.Count; k++)
                _spaceMonsters[_smScratchIndices[k]].Loco.Position = _smScratchPositions[k];

            // 5. Sync visual, animacoes, combate, skills e respawns
            Camera cam = FlightCamera != null ? FlightCamera : Camera.main;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null) continue;

                if (!m.IsAlive)
                {
                    TickDeadSpaceMonster(m, dt, playerLocalPos);
                    continue;
                }

                if (m.HitFlashTimer > 0f) m.HitFlashTimer = Mathf.Max(0f, m.HitFlashTimer - dt);
                if (m.SpawnTimer > 0f) m.SpawnTimer = Mathf.Max(0f, m.SpawnTimer - dt);
                if (m.PostCastFadeTimer > 0f) m.PostCastFadeTimer = Mathf.Max(0f, m.PostCastFadeTimer - dt);

                // Regeneracao de bioescudo (acelerada se BarrierRegen ativo)
                if (m.BarrierRegenTimer > 0f)
                {
                    m.BarrierRegenTimer = Mathf.Max(0f, m.BarrierRegenTimer - dt);
                    m.Shield = Mathf.Min(m.MaxShield, m.Shield + m.MaxShield * 0.14f * dt);
                }
                else if (m.ShieldRegenDelay > 0f)
                {
                    m.ShieldRegenDelay = Mathf.Max(0f, m.ShieldRegenDelay - dt);
                }
                else if (m.Shield < m.MaxShield)
                {
                    m.Shield = Mathf.Min(m.MaxShield, m.Shield + m.Species.ShieldRegenPerSec * dt);
                }

                // Cooldowns de ataque e skills
                if (m.AttackCooldown > 0f) m.AttackCooldown = Mathf.Max(0f, m.AttackCooldown - dt);
                for (int s = 0; s < 3; s++)
                    if (m.SkillCooldowns[s] > 0f) m.SkillCooldowns[s] = Mathf.Max(0f, m.SkillCooldowns[s] - dt);

                // Sync transform + alvo de retaliacao ao vivo (Nave-Mae ou nave aliada)
                m.Root.localPosition = ToV3(m.Loco.Position);
                bool retaliatingMsNow = false;
                bool retaliatingAllyNow = false;
                Vector3 retalTargetWorldPos = Vector3.zero;
                if (m.LastAttackerAllyTimer > 0f)
                {
                    if (m.AttackingMothership)
                    {
                        if (hasMothership && Vector3.Distance(ToV3(m.Loco.Position), msLocal) <= 1450f)
                        {
                            retaliatingMsNow = true;
                            retalTargetWorldPos = msWorld;
                        }
                        else
                        {
                            m.AttackingMothership = false;
                            m.LastAttackerAllyTimer = 0f;
                        }
                    }
                    else if (m.LastAttackerAllyIndex >= 0
                             && TryResolveAliveAlliedFleetAgentLocalPos(m.LastAttackerAllyIndex, out Vector3 allyLocalNow)
                             && Vector3.Distance(ToV3(m.Loco.Position), allyLocalNow) <= Mathf.Max(m.Species.AggroRangeMeters * 1.65f, 1450f))
                    {
                        retaliatingAllyNow = true;
                        retalTargetWorldPos = SpaceOriginOffset + allyLocalNow;
                    }
                    else
                    {
                        m.LastAttackerAllyIndex = -1;
                        m.LastAttackerAllyTimer = 0f;
                    }
                }
                bool retaliatingNow = retaliatingMsNow || retaliatingAllyNow;

                Vector3 fwd = ToV3(m.Loco.Forward);
                if (retaliatingNow)
                {
                    Vector3 toRetal = retalTargetWorldPos - m.Root.position;
                    if (toRetal.sqrMagnitude > 1f) fwd = Vector3.Slerp(fwd, toRetal.normalized, Mathf.Clamp01(dt * 4.2f));
                }
                else if (m.InCombat && m.CastingSkillIndex >= 0 && !blockPlayerCombat)
                {
                    Vector3 toPlayer = playerWorldPos - m.Root.position;
                    if (toPlayer.sqrMagnitude > 1f) fwd = Vector3.Slerp(fwd, toPlayer.normalized, Mathf.Clamp01(dt * 3.5f));
                }
                if (fwd.sqrMagnitude > 0.0001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                    m.Root.rotation = Quaternion.Slerp(m.Root.rotation, targetRot, Mathf.Clamp01(dt * 5.0f));
                }

                // IA de combate
                float distToPlayer = Vector3.Distance(m.Root.position, playerWorldPos);
                if (retaliatingNow)
                {
                    if (m.CastingSkillIndex >= 0)
                    {
                        m.CastingSkillIndex = -1;
                        m.CastElapsed = 0f;
                        m.PostCastFadeTimer = 0f;
                        if (_smLastCastingIdx == m.Index)
                        {
                            _smLastCastingIdx = -1;
                            _smPostCastFadeTimer = 0f;
                        }
                    }
                    UpdateMonsterCastSigilVisual(m, false, 0f, cam, dt);

                    if (m.AttackCooldown <= 0f && m.SpawnTimer <= 0f)
                    {
                        if (retaliatingMsNow)
                        {
                            FireSpaceMonsterRetaliationAtMothership(m, msWorld, blockPlayerCombat);
                            m.AttackCooldown = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 2.05f : 2.65f;
                        }
                        else if (retaliatingAllyNow)
                        {
                            FireSpaceMonsterRetaliationAtAlly(m, m.LastAttackerAllyIndex, retalTargetWorldPos, blockPlayerCombat);
                            m.AttackCooldown = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 1.95f : 2.55f;
                        }
                    }
                }
                else if (m.CastingSkillIndex >= 0)
                {
                    if (blockPlayerCombat)
                    {
                        m.CastingSkillIndex = -1;
                        m.CastElapsed = 0f;
                        m.PostCastFadeTimer = 0f;
                        if (_smLastCastingIdx == m.Index)
                        {
                            _smLastCastingIdx = -1;
                            _smPostCastFadeTimer = 0f;
                        }
                        UpdateMonsterCastSigilVisual(m, false, 0f, cam, dt);
                    }
                    else
                    {
                        var activeSkillDef = m.Species.GetSkill(m.CastingSkillIndex);
                        float maxCastDist = activeSkillDef != null
                            ? Mathf.Max(activeSkillDef.RangeMeters * 1.25f, SpaceMonsterTargetLockRange)
                            : SpaceMonsterTelegraphMaxRange;
                        if (distToPlayer > maxCastDist)
                        {
                            m.CastingSkillIndex = -1;
                            m.CastElapsed = 0f;
                            m.PostCastFadeTimer = 0f;
                            if (_smLastCastingIdx == m.Index)
                            {
                                _smLastCastingIdx = -1;
                                _smPostCastFadeTimer = 0f;
                            }
                            UpdateMonsterCastSigilVisual(m, false, 0f, cam, dt);
                        }
                        else
                        {
                            m.CastElapsed += dt;
                            float progress = Mathf.Clamp01(m.CastElapsed / Mathf.Max(0.15f, m.CastDuration));
                            UpdateMonsterCastSigilVisual(m, true, progress, cam, dt);
                            if (m.CastElapsed >= m.CastDuration)
                            {
                                int skIdx = m.CastingSkillIndex;
                                m.CastingSkillIndex = -1;
                                m.CastElapsed = 0f;
                                m.PostCastFadeTimer = SpaceMonsterPostCastFadeSec;
                                var skillDef = m.Species.GetSkill(skIdx);
                                if (skillDef != null)
                                {
                                    m.SkillCooldowns[skIdx] = skillDef.CooldownSec;
                                    ExecuteSpaceMonsterSkill(m, skillDef, playerWorldPos);
                                    _smLastCastingIdx = m.Index;
                                    _smPostCastFadeTimer = SpaceMonsterPostCastFadeSec;
                                    _smLastTelegraphSnap = BuildTelegraphSnapshot(m, skIdx, skillDef, 1f, 1f, distToPlayer);
                                }
                            }
                        }
                    }
                }
                else
                {
                    UpdateMonsterCastSigilVisual(m, false, 0f, cam, dt);

                    if (!blockPlayerCombat && m.InCombat && m.SpawnTimer <= 0f && readLiveInput && distToPlayer <= m.Species.AggroRangeMeters * 1.15f)
                    {
                        float hpRatio = m.MaxHp > 0.1f ? m.Hp / m.MaxHp : 1f;
                        int pick = SpaceMonsterMovementRules.SelectNextReadySkill(
                            m.Species, hpRatio, distToPlayer, m.SkillCooldowns, anyOtherTelegraphing, ref _smRngState);
                        if (pick >= 0)
                        {
                            var skill = m.Species.GetSkill(pick);
                            if (skill != null)
                            {
                                m.CastingSkillIndex = pick;
                                m.CastElapsed = 0f;
                                m.CastDuration = Mathf.Max(0.6f, skill.CastTimeSec);
                                anyOtherTelegraphing = true;
                                activeTelegraphMonsterIdx = m.Index;
                                Color skillPri = ParseSmHex(skill.PrimaryHex, m.PrimaryColor);
                                if (m.AnimDriver != null)
                                    m.AnimDriver.TriggerSkill(m.CastDuration, skillPri);
                                SpawnSpaceShockwaveRing(m.Root.position, Quaternion.identity, skillPri,
                                    m.Species.ScaleMeters * 0.25f, m.Species.ScaleMeters * 1.45f, Mathf.Min(1.0f, m.CastDuration));
                            }
                        }
                        else if (m.AttackCooldown <= 0f && distToPlayer <= Mathf.Max(340f, m.Species.PreferredCombatRangeMeters * 1.6f))
                        {
                            FireSpaceMonsterBasicAttack(m, playerWorldPos);
                            m.AttackCooldown = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 2.15f : 2.85f;
                        }
                    }
                }

                // Tick animacao 6-clipes / procedural / emissao
                if (m.AnimDriver != null)
                {
                    float speed01 = Mathf.Clamp01(m.Loco.Velocity.Magnitude / Mathf.Max(1f, m.Species.MoveSpeed));
                    float charge01 = !blockPlayerCombat && !retaliatingNow && m.CastingSkillIndex >= 0
                        ? Mathf.Clamp01(m.CastElapsed / Mathf.Max(0.15f, m.CastDuration))
                        : 0f;
                    m.AnimDriver.TickAnimation(dt, speed01 > 0.14f, speed01, charge01, m.HitFlashTimer > 0f ? m.HitFlashTimer / 0.16f : 0f);
                }
            }

            // 6. Atualiza snapshot de telegrafia para o @sm-ui
            UpdateActiveTelegraphSnapshot(activeTelegraphMonsterIdx, playerWorldPos, dt);

            // 7. Tick VFX de skills (projeteis, feixes, zonas, correntes, selos atrasados)
            TickSpaceMonsterSkillVfx(dt, playerWorldPos);

            // 8. Tick debuffs ativos no jogador
            TickSpacePlayerMonsterDebuffs(dt, playerWorldPos);
        }

        private void TickDeadSpaceMonster(SpaceMonsterEntity m, float dt, CosmicVec3 playerLocalPos)
        {
            if (m.DeathHideTimer > 0f)
            {
                m.DeathHideTimer -= dt;
                if (m.AnimDriver != null)
                    m.AnimDriver.TickAnimation(dt, false, 0f, 0f, 0f);
                if (m.DeathHideTimer <= 0f && m.Root != null)
                    m.Root.gameObject.SetActive(false);
            }

            m.RespawnTimer -= dt;
            if (m.RespawnTimer > 0f) return;

            // Respawn em coordenada nova distante do jogador e de outros monstros
            _smScratchPositions.Clear();
            _smScratchSepRadii.Clear();
            for (int j = 0; j < _spaceMonsters.Count; j++)
            {
                var other = _spaceMonsters[j];
                if (other == null || !other.IsAlive || other == m) continue;
                _smScratchPositions.Add(other.Loco.Position);
                _smScratchSepRadii.Add(other.Loco.SeparationRadius);
            }

            CosmicVec3 newPos;
            bool ok = SpaceMonsterMovementRules.TryPickRespawnPosition(
                unchecked(_smSessionSeed + (++_smRespawnSeq) * 7919),
                m.Species,
                _spaceMonsterKeepOutZones,
                _smScratchPositions,
                _smScratchSepRadii,
                playerLocalPos,
                out newPos);
            if (!ok)
            {
                float angle = (_smRespawnSeq * 2.39996f) % 6.283185f;
                float r = (m.Species.MinZoneRadius + m.Species.MaxZoneRadius) * 0.5f;
                newPos = new CosmicVec3(Mathf.Cos(angle) * r, Mathf.Sin(_smRespawnSeq * 1.4f) * 320f, Mathf.Sin(angle) * r);
            }

            m.Hp = m.MaxHp;
            m.Shield = m.MaxShield;
            m.ShieldRegenDelay = 0f;
            m.IsAlive = true;
            m.CastingSkillIndex = -1;
            m.CastElapsed = 0f;
            m.LungeTimer = 0f;
            m.LungeHitDone = false;
            m.ActiveLungeSkill = null;
            m.HitFlashTimer = 0f;
            m.PostCastFadeTimer = 0f;
            m.InCombat = false;
            m.AggroHoldTimer = 0f;
            m.LastAttackerAllyIndex = -1;
            m.LastAttackerAllyTimer = 0f;
            m.AttackingMothership = false;
            m.PlayerTagged = false;
            m.BarrierRegenTimer = 0f;
            m.SpawnTimer = 1.55f;
            m.AttackCooldown = 2.0f;
            for (int s = 0; s < 3; s++) m.SkillCooldowns[s] = 2.5f + s * 1.8f;

            m.Loco.Position = newPos;
            m.Loco.Velocity = CosmicVec3.Zero;
            m.Loco.WanderTarget = newPos;
            m.Loco.WanderTimer = 2f;

            if (m.Root != null)
            {
                m.Root.localPosition = ToV3(newPos);
                m.Root.gameObject.SetActive(true);
            }
            if (m.AnimDriver != null)
                m.AnimDriver.ResetForRespawn();

            // Rift de emergencia 3D no respawn
            SpawnSpaceShockwaveRing(m.Root.position, Quaternion.identity, m.PrimaryColor,
                1.5f, m.Species.ScaleMeters * 2.1f, 0.95f);
            SpawnSpaceShockwaveRing(m.Root.position, Quaternion.Euler(90f, 0f, 0f), m.SecondaryColor,
                1.5f, m.Species.ScaleMeters * 1.85f, 0.85f);
        }

        private void UpdateMonsterCastSigilVisual(SpaceMonsterEntity m, bool active, float progress01, Camera cam, float dt)
        {
            if (m.CastSigilGo == null) return;
            if (!active)
            {
                if (m.CastSigilGo.activeSelf) m.CastSigilGo.SetActive(false);
                return;
            }
            if (!m.CastSigilGo.activeSelf) m.CastSigilGo.SetActive(true);
            float scale = m.Species.ScaleMeters * Mathf.Lerp(0.45f, 1.55f, progress01);
            m.CastSigilGo.transform.localScale = new Vector3(scale, scale, scale);
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - m.CastSigilGo.transform.position;
                if (toCam.sqrMagnitude > 0.0001f)
                    m.CastSigilGo.transform.rotation = Quaternion.LookRotation(-toCam.normalized, cam.transform.up);
                m.CastSigilGo.transform.Rotate(0f, 0f, Mathf.Repeat(Time.time * 85f, 360f), Space.Self);
            }
            else
            {
                m.CastSigilGo.transform.Rotate(0f, 0f, 85f * dt, Space.Self);
            }
            if (m.CastSigilMat != null)
            {
                Color c = Color.Lerp(m.PrimaryColor, m.SecondaryColor, progress01);
                c.a = Mathf.Lerp(0.28f, 0.92f, progress01);
                if (m.CastSigilMat.HasProperty("_BaseColor")) m.CastSigilMat.SetColor("_BaseColor", c);
                if (m.CastSigilMat.HasProperty("_Color")) m.CastSigilMat.SetColor("_Color", c);
            }
        }

        private void UpdateActiveTelegraphSnapshot(int castingIdx, Vector3 playerWorldPos, float dt)
        {
            if (castingIdx >= 0 && castingIdx < _spaceMonsters.Count)
            {
                var m = _spaceMonsters[castingIdx];
                if (m != null && m.IsAlive && m.CastingSkillIndex >= 0)
                {
                    var sk = m.Species.GetSkill(m.CastingSkillIndex);
                    if (sk != null)
                    {
                        float prog = Mathf.Clamp01(m.CastElapsed / Mathf.Max(0.15f, m.CastDuration));
                        float dist = Vector3.Distance(m.Root.position, playerWorldPos);
                        ActiveSpaceMonsterTelegraph = BuildTelegraphSnapshot(m, m.CastingSkillIndex, sk, prog, 0f, dist);
                        return;
                    }
                }
            }

            if (_smPostCastFadeTimer > 0f && _smLastCastingIdx >= 0 && _smLastCastingIdx < _spaceMonsters.Count)
            {
                var lastM = _spaceMonsters[_smLastCastingIdx];
                if (lastM == null || !lastM.IsAlive || lastM.Root == null
                    || Vector3.Distance(lastM.Root.position, playerWorldPos) > SpaceMonsterTelegraphMaxRange)
                {
                    _smPostCastFadeTimer = 0f;
                    _smLastCastingIdx = -1;
                    ActiveSpaceMonsterTelegraph = default;
                    return;
                }
                _smPostCastFadeTimer = Mathf.Max(0f, _smPostCastFadeTimer - dt);
                var snap = _smLastTelegraphSnap;
                snap.IsActive = false;
                snap.CastProgress01 = 1f;
                snap.PostCastFade01 = Mathf.Clamp01(_smPostCastFadeTimer / SpaceMonsterPostCastFadeSec);
                ActiveSpaceMonsterTelegraph = snap;
                if (_smPostCastFadeTimer <= 0f) _smLastCastingIdx = -1;
                return;
            }

            _smPostCastFadeTimer = 0f;
            _smLastCastingIdx = -1;
            ActiveSpaceMonsterTelegraph = default;
        }

        private static SpaceMonsterSkillTelegraphSnapshot BuildTelegraphSnapshot(
            SpaceMonsterEntity m, int skIdx, SpaceMonsterSkillDef sk, float cast01, float postFade01, float distMeters)
        {
            bool pt = IsPortugueseLanguage();
            return new SpaceMonsterSkillTelegraphSnapshot
            {
                IsActive = postFade01 <= 0.001f,
                SpeciesId = m.Species.SpeciesId,
                MonsterName = pt ? m.Species.NamePt : m.Species.NameEn,
                MonsterLevel = m.Level,
                ThreatTier = (int)m.Species.ThreatTier,
                SkillIndex = skIdx,
                SkillId = sk.SkillId,
                SkillName = pt ? sk.NamePt : sk.NameEn,
                SkillDescription = pt ? sk.DescriptionPt : sk.DescriptionEn,
                CounterplayHint = pt ? sk.CounterplayHintPt : sk.CounterplayHintEn,
                IconResourcePath = sk.IconResourcePath,
                PortraitResourcePath = m.Species.PortraitResourcePath,
                UxArchetype = sk.UxArchetype,
                StatusEffect = sk.StatusEffect,
                CastProgress01 = cast01,
                PostCastFade01 = postFade01,
                IsUltimate = sk.IsUltimate,
                DistanceMeters = distMeters,
                MonsterWorldPos = m.Root != null ? m.Root.position : Vector3.zero,
                PrimaryHex = sk.PrimaryHex,
                SecondaryHex = sk.SecondaryHex
            };
        }

        private void FireSpaceMonsterBasicAttack(SpaceMonsterEntity m, Vector3 playerWorldPos)
        {
            if (m.AnimDriver != null) m.AnimDriver.TriggerAttack();
            if (m.Root != null && m.Species != null)
                MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, MysticMonsterAction.Attack, m.Root.position, 0.85f);
            Vector3 origin = m.Root.position + m.Root.forward * (m.Species.HitRadiusMeters * 0.85f);
            Vector3 dir = (playerWorldPos - origin).normalized;
            float dmg = m.Species.Attack * (1f + (m.Level - m.Species.MinLevel) * 0.015f);
            SpawnSmProjectile(m, origin, dir, speed: 122f, dmg: dmg, pierce01: 0.1f, homing: false,
                turnRate: 0f, life: 4.5f, hitRad: 9f, scale: Mathf.Clamp(m.Species.ScaleMeters * 0.06f, 1.4f, 4.0f),
                col: m.PrimaryColor, status: SpaceMonsterStatusEffect.None, statusDur: 0f, iconPath: null, accentHex: m.Species.PrimaryHex);
        }

        private bool TryResolveAliveAlliedFleetAgentLocalPos(int agentIndex, out Vector3 localPos)
        {
            localPos = Vector3.zero;
            if (_fleetEngine == null || agentIndex < 0 || agentIndex >= _fleetEngine.AgentCount)
                return false;
            if (!_fleetEngine.TryGetAgentPositionAndFaction(agentIndex, out CosmicVec3 pos, out SpaceFleetFaction faction, out bool alive))
                return false;
            if (!alive || faction != SpaceFleetFaction.AlliedAnu)
                return false;
            localPos = new Vector3(pos.X, pos.Y, pos.Z);
            return true;
        }

        private bool TryGetMothershipWorldCenter(out Vector3 msWorld)
        {
            var hub = GetPlanetaryMothershipHub();
            if (hub != null)
            {
                msWorld = SpaceOriginOffset + ToV3(hub.Position);
                return true;
            }
            if (_planetaryMothershipVisual != null)
            {
                msWorld = _planetaryMothershipVisual.position;
                return true;
            }
            msWorld = Vector3.zero;
            return false;
        }

        private void FireSpaceMonsterRetaliationAtMothership(SpaceMonsterEntity m, Vector3 msWorld, bool showcaseOnly)
        {
            if (m == null || !m.IsAlive || m.Root == null || m.Species == null) return;

            Vector3 origin = m.Root.position + m.Root.forward * (m.Species.HitRadiusMeters * 0.85f);
            Vector3 toMs = msWorld - origin;
            float dist = toMs.magnitude;
            if (dist > 1450f) return;

            RecordMothershipMonsterThreat(m);

            Vector3 dir = dist > 0.1f ? (toMs / dist) : m.Root.forward;
            Vector3 impactWorld = dist > SpaceMonsterMothershipHullRadius
                ? msWorld - dir * SpaceMonsterMothershipHullRadius
                : origin;

            if (m.AnimDriver != null) m.AnimDriver.TriggerAttack();
            float playerDist = _shipRoot != null ? Vector3.Distance(m.Root.position, _shipRoot.transform.position) : 9999f;
            if (playerDist <= 1200f)
            {
                float vol = Mathf.Lerp(0.85f, 0.25f, playerDist / 1200f);
                MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, MysticMonsterAction.Attack, m.Root.position, vol);
            }

            float width = Mathf.Clamp(m.Species.ScaleMeters * 0.085f, 1.4f, 4.2f);
            SpawnUniqueBeamVfx(origin, impactWorld, m.PrimaryColor, m.SecondaryColor, width, 0.44f);
            SpawnStarFlash(origin, m.PrimaryColor, 2.4f, 0.16f, lightIntensity: 2.8f);
            SpawnStarFlash(impactWorld, m.PrimaryColor, 3.6f, 0.24f, lightIntensity: 3.4f);
            SpawnSpaceShockwaveRing(impactWorld, Quaternion.LookRotation(-dir, Vector3.up), m.SecondaryColor, 2.2f, 18f, 0.42f);

            if (!showcaseOnly && !IsCosmicAct1IntroPaused && !IsAct1CutscenePlaying)
            {
                float rawDmg = Mathf.Max(8f, m.Species.Attack * (1f + (m.Level - m.Species.MinLevel) * 0.015f) * 0.85f);
                ApplyMothershipDefenseDamage(rawDmg);
            }
        }

        private void FireSpaceMonsterRetaliationAtAlly(SpaceMonsterEntity m, int allyIndex, Vector3 allyWorld, bool showcaseOnly)
        {
            if (m == null || !m.IsAlive || m.Root == null || m.Species == null || _fleetEngine == null) return;

            Vector3 origin = m.Root.position + m.Root.forward * (m.Species.HitRadiusMeters * 0.85f);
            Vector3 toAlly = allyWorld - origin;
            float dist = toAlly.magnitude;
            if (dist > Mathf.Max(950f, m.Species.PreferredCombatRangeMeters * 2.1f)) return;

            if (m.AnimDriver != null) m.AnimDriver.TriggerAttack();
            float playerDist = _shipRoot != null ? Vector3.Distance(m.Root.position, _shipRoot.transform.position) : 9999f;
            if (playerDist <= 1100f)
            {
                float vol = Mathf.Lerp(0.80f, 0.22f, playerDist / 1100f);
                MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, MysticMonsterAction.Attack, m.Root.position, vol);
            }

            float width = Mathf.Clamp(m.Species.ScaleMeters * 0.065f, 1.1f, 3.2f);
            SpawnUniqueBeamVfx(origin, allyWorld, m.PrimaryColor, m.SecondaryColor, width, 0.34f);
            SpawnStarFlash(origin, m.PrimaryColor, 2.2f, 0.14f, lightIntensity: 2.6f);
            SpawnStarFlash(allyWorld, m.SecondaryColor, 2.8f, 0.18f, lightIntensity: 2.8f);
            SpawnSparkBurst(allyWorld, m.PrimaryColor, 10, speed: 20f);

            if (!showcaseOnly && !IsCosmicAct1IntroPaused && !IsAct1CutscenePlaying)
            {
                float dmg = Mathf.Max(8f, m.Species.Attack * (1f + (m.Level - m.Species.MinLevel) * 0.015f) * 0.72f);
                if (_fleetEngine.DamageAgent(allyIndex, dmg, out bool allyKilled) && allyKilled)
                {
                    m.LastAttackerAllyIndex = -1;
                    m.LastAttackerAllyTimer = 0f;
                    if (allyIndex >= 0 && allyIndex < _fleetShipObjects.Count && _fleetShipObjects[allyIndex] != null)
                        _fleetShipObjects[allyIndex].SetActive(false);
                    SpawnSpaceExplosion(allyWorld, scale: 1.05f, isBossExplosion: false);
                    SpawnSpaceShockwaveRing(allyWorld, Quaternion.identity, m.PrimaryColor, 2.5f, 22f, 0.55f);
                }
            }
        }

        private float ComputeSpaceMonsterSkillDamage(SpaceMonsterEntity m, SpaceMonsterSkillDef sk)
        {
            float lvScale = 1f + Mathf.Max(0, m.Level - m.Species.MinLevel) * 0.018f;
            return Mathf.Max(12f, m.Species.SkillPower * sk.DamageMultiplier * lvScale * 0.45f);
        }

        // ===================== EXECUCAO DOS 10 DELIVERY KINDS (33 SKILLS) =====================
        private void ExecuteSpaceMonsterSkill(SpaceMonsterEntity m, SpaceMonsterSkillDef sk, Vector3 playerWorldPos)
        {
            Color pri = ParseSmHex(sk.PrimaryHex, m.PrimaryColor);
            Color sec = ParseSmHex(sk.SecondaryHex, m.SecondaryColor);
            Vector3 origin = m.Root.position;
            if (m.Species != null)
                MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, MysticMonsterAction.Skill, origin, sk.IsUltimate ? 1.0f : 0.90f);
            Vector3 toPlayer = playerWorldPos - origin;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 0.1f ? (toPlayer / dist) : m.Root.forward;
            float dmg = ComputeSpaceMonsterSkillDamage(m, sk);

            switch (sk.DeliveryKind)
            {
                case SpaceMonsterSkillDelivery.HomingBarrage:
                {
                    int count = sk.IsUltimate ? 5 : 3;
                    for (int i = 0; i < count; i++)
                    {
                        float spread = (i - (count - 1) * 0.5f) * 0.35f;
                        Vector3 launchDir = (dir + m.Root.right * spread + Vector3.up * (Mathf.Sin(i * 1.9f) * 0.22f)).normalized;
                        SpawnSmProjectile(m, origin + m.Root.forward * (m.Species.HitRadiusMeters * 0.9f), launchDir,
                            speed: 108f, dmg: dmg / Mathf.Max(1f, count * 0.72f), pierce01: sk.ShieldPierce01,
                            homing: true, turnRate: 2.3f, life: 6.2f, hitRad: 11f,
                            scale: Mathf.Clamp(m.Species.ScaleMeters * 0.07f, 1.8f, 4.6f),
                            col: i % 2 == 0 ? pri : sec, status: sk.StatusEffect, statusDur: sk.StatusDurationSec,
                            iconPath: sk.IconResourcePath, accentHex: sk.PrimaryHex);
                    }
                    break;
                }
                case SpaceMonsterSkillDelivery.SweepingBeam:
                {
                    SpawnSmSweepingBeam(m, sk, dir, pri, sec, dmg);
                    break;
                }
                case SpaceMonsterSkillDelivery.ShockwaveNova:
                {
                    float maxR = Mathf.Max(180f, sk.RangeMeters * 0.92f);
                    SpawnSpaceShockwaveRing(origin, Quaternion.identity, pri, 6f, maxR * 0.75f, 1.05f);
                    SpawnSpaceShockwaveRing(origin, Quaternion.Euler(78f, 25f, 0f), sec, 6f, maxR * 0.65f, 0.95f);
                    SpawnSpaceShockwaveRing(origin, Quaternion.Euler(-45f, 60f, 0f), Color.white, 4f, maxR * 0.45f, 0.68f);
                    if (dist <= sk.RangeMeters)
                    {
                        ApplySpaceMonsterDamageToPlayer(dmg, sk.ShieldPierce01, playerWorldPos, pri,
                            sk.StatusEffect, sk.StatusDurationSec, sk.IconResourcePath, sk.PrimaryHex, m);
                        if (sk.StatusEffect == SpaceMonsterStatusEffect.SonicPush && PhysicsWorld?.Ship != null)
                        {
                            Vector3 push = dir * 135f;
                            PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity + new CosmicVec3(push.x, push.y, push.z);
                        }
                    }
                    break;
                }
                case SpaceMonsterSkillDelivery.GravityTether:
                {
                    SpawnSmGravityTether(m, sk, pri, sec, dmg);
                    break;
                }
                case SpaceMonsterSkillDelivery.InkCloudZone:
                {
                    if (dist > Mathf.Max(sk.RangeMeters * 1.20f, 220f)) break;
                    SpawnSmZoneVfx(m, sk, playerWorldPos, Mathf.Clamp(sk.RangeMeters * 0.28f, 85f, 185f), pri, sec, dmg * 0.26f);
                    break;
                }
                case SpaceMonsterSkillDelivery.LungeAmbush:
                {
                    m.LungeDir = dir;
                    m.LungeSpeed = Mathf.Clamp(dist * 1.45f, 160f, 360f);
                    m.LungeTimer = Mathf.Clamp(dist / Mathf.Max(80f, m.LungeSpeed), 0.45f, 1.25f);
                    m.LungeHitDone = false;
                    m.ActiveLungeSkill = sk;
                    SpawnSpaceShockwaveRing(origin, Quaternion.LookRotation(dir), pri, 4f, m.Species.ScaleMeters * 1.5f, 0.55f);
                    break;
                }
                case SpaceMonsterSkillDelivery.MeteorSwarm:
                {
                    if (dist > Mathf.Max(sk.RangeMeters * 1.20f, 220f)) break;
                    int meteors = sk.IsUltimate ? 7 : 5;
                    bool hasMsForMeteor = TryGetMothershipWorldCenter(out Vector3 msWorldForMeteor);
                    float minMeteorR = SpaceMonsterMothershipHullRadius + 12f;
                    for (int i = 0; i < meteors; i++)
                    {
                        float ang = (i / (float)meteors) * Mathf.PI * 2f;
                        Vector3 offset = new Vector3(Mathf.Cos(ang) * 95f, 85f + (i % 3) * 38f, Mathf.Sin(ang) * 95f);
                        Vector3 start = playerWorldPos + offset + (origin - playerWorldPos).normalized * 90f;
                        if (hasMsForMeteor)
                        {
                            Vector3 fromMs = start - msWorldForMeteor;
                            if (fromMs.sqrMagnitude < minMeteorR * minMeteorR)
                            {
                                Vector3 outDir = fromMs.sqrMagnitude > 0.01f ? fromMs.normalized : (origin - msWorldForMeteor).normalized;
                                if (outDir.sqrMagnitude < 0.01f) outDir = Vector3.up;
                                start = msWorldForMeteor + outDir * minMeteorR;
                            }
                        }
                        Vector3 mDir = (playerWorldPos - start).normalized;
                        SpawnSmProjectile(m, start, mDir, speed: 94f + i * 8f, dmg: dmg / 2.6f, pierce01: sk.ShieldPierce01,
                            homing: false, turnRate: 0f, life: 5.5f, hitRad: 15f, scale: 5.2f + (i % 2) * 2.1f,
                            col: i % 2 == 0 ? pri : sec, status: sk.StatusEffect, statusDur: sk.StatusDurationSec,
                            iconPath: sk.IconResourcePath, accentHex: sk.PrimaryHex);
                    }
                    break;
                }
                case SpaceMonsterSkillDelivery.ShieldRegenSpores:
                {
                    m.BarrierRegenTimer = Mathf.Max(4.5f, sk.StatusDurationSec);
                    m.Shield = Mathf.Min(m.MaxShield, m.Shield + m.MaxShield * 0.25f);
                    for (int i = 0; i < 14; i++)
                    {
                        float ang = (i / 14f) * Mathf.PI * 2f;
                        Vector3 p = origin + new Vector3(Mathf.Cos(ang) * m.Species.HitRadiusMeters, (i % 4) * 6f - 8f, Mathf.Sin(ang) * m.Species.HitRadiusMeters);
                        SpawnSparkBurst(p, pri, 3, speed: 12f);
                    }
                    SpawnSpaceShockwaveRing(origin, Quaternion.identity, sec, 5f, m.Species.ScaleMeters * 1.6f, 1.1f);
                    break;
                }
                case SpaceMonsterSkillDelivery.PetalVortex:
                {
                    int petals = sk.IsUltimate ? 16 : 10;
                    for (int i = 0; i < petals; i++)
                    {
                        float ang = (i / (float)petals) * Mathf.PI * 2f;
                        Vector3 spawnPos = origin + new Vector3(Mathf.Cos(ang) * m.Species.HitRadiusMeters * 1.2f, Mathf.Sin(ang * 2f) * 14f, Mathf.Sin(ang) * m.Species.HitRadiusMeters * 1.2f);
                        Vector3 pDir = ((playerWorldPos - spawnPos).normalized + new Vector3(-Mathf.Sin(ang), 0.1f, Mathf.Cos(ang)) * 0.28f).normalized;
                        SpawnSmProjectile(m, spawnPos, pDir, speed: 112f, dmg: dmg / 3.8f, pierce01: sk.ShieldPierce01,
                            homing: true, turnRate: 2.1f, life: 5.8f, hitRad: 11f, scale: 2.4f,
                            col: i % 2 == 0 ? pri : sec, status: sk.StatusEffect, statusDur: sk.StatusDurationSec,
                            iconPath: sk.IconResourcePath, accentHex: sk.PrimaryHex);
                    }
                    SpawnSpaceShockwaveRing(origin, Quaternion.LookRotation(dir), pri, 8f, m.Species.ScaleMeters * 2.4f, 1.25f);
                    break;
                }
                case SpaceMonsterSkillDelivery.SixSealVolley:
                {
                    Camera cam = FlightCamera != null ? FlightCamera : Camera.main;
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = (i / 6f) * Mathf.PI * 2f;
                        Vector3 localOff = new Vector3(Mathf.Cos(ang) * (m.Species.HitRadiusMeters * 1.45f), Mathf.Sin(ang) * (m.Species.HitRadiusMeters * 1.1f), m.Species.HitRadiusMeters * 0.7f);
                        var sealMat = CreateSmAdditiveTexMaterial(LoadSmSigilTexture(SpaceMonsterCatalog.SigilVoid), i % 2 == 0 ? pri : sec, 2.4f);
                        var sealGo = CreateMeshVisualObject("HierophantSeal", _worldRoot, GetOrCreateUnitQuadMesh(), sealMat);
                        sealGo.transform.position = origin + m.Root.rotation * localOff;
                        sealGo.transform.localScale = Vector3.one * 18f;
                        if (cam != null)
                        {
                            Vector3 toCam = cam.transform.position - sealGo.transform.position;
                            if (toCam.sqrMagnitude > 0.0001f)
                                sealGo.transform.rotation = Quaternion.LookRotation(-toCam.normalized, cam.transform.up);
                        }
                        _smDelayedVolleys.Add(new SpaceMonsterDelayedVolley
                        {
                            Source = m,
                            Skill = sk,
                            SealGo = sealGo,
                            SealMat = sealMat,
                            LocalOffset = localOff,
                            DelayRemaining = 0.22f + i * 0.16f,
                            Speed = sk.IsUltimate ? 148f : 122f,
                            Damage = dmg / 2.2f,
                            Color = i % 2 == 0 ? pri : sec
                        });
                    }
                    break;
                }
            }
        }

        private void SpawnSmProjectile(
            SpaceMonsterEntity src, Vector3 worldPos, Vector3 dir, float speed, float dmg, float pierce01,
            bool homing, float turnRate, float life, float hitRad, float scale, Color col,
            SpaceMonsterStatusEffect status, float statusDur, string iconPath, string accentHex)
        {
            if (_worldRoot == null) return;
            var root = new GameObject("SmProjectile");
            root.transform.SetParent(_worldRoot, true);
            root.transform.position = worldPos;
            Vector3 safeDir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
            root.transform.rotation = Quaternion.LookRotation(safeDir, Vector3.up);

            Mesh msh = GetOrCreateCachedLaserBoltMesh();
            var core = CreateMeshVisualObject("Core", root.transform, msh);
            core.transform.localScale = new Vector3(scale * 0.48f, scale * 0.48f, scale * 2.2f);
            ApplyAdditiveGlowMat(core.GetComponent<MeshRenderer>(), Color.Lerp(col, Color.white, 0.55f), 2.8f);

            var halo = CreateMeshVisualObject("Halo", root.transform, msh);
            halo.transform.localScale = new Vector3(scale * 0.92f, scale * 0.92f, scale * 2.6f);
            ApplyAdditiveGlowMat(halo.GetComponent<MeshRenderer>(), new Color(col.r, col.g, col.b, 0.45f), 1.9f);

            var tr = root.AddComponent<TrailRenderer>();
            tr.time = 0.35f;
            tr.minVertexDistance = 0.6f;
            tr.startWidth = scale * 0.65f;
            tr.endWidth = 0.05f;
            var trailMat = _additiveTrailMat ?? _lineMat;
            if (trailMat != null) tr.sharedMaterial = trailMat;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.startColor = new Color(col.r, col.g, col.b, 0.85f);
            tr.endColor = new Color(col.r, col.g, col.b, 0f);

            _smProjectiles.Add(new SpaceMonsterProjectileVfx
            {
                Go = root,
                Velocity = safeDir * speed,
                Speed = speed,
                TurnRate = turnRate,
                LifeRemaining = life,
                Damage = dmg,
                ShieldPierce01 = pierce01,
                HitRadius = hitRad,
                Homing = homing,
                Status = status,
                StatusDuration = statusDur,
                SkillIconPath = iconPath,
                AccentHex = accentHex,
                Color = col,
                Source = src
            });
        }

        private void SpawnSmSweepingBeam(SpaceMonsterEntity m, SpaceMonsterSkillDef sk, Vector3 baseDir, Color pri, Color sec, float totalDmg)
        {
            var root = new GameObject("SmSweepingBeam");
            root.transform.SetParent(_worldRoot, false);
            float len = Mathf.Clamp(sk.RangeMeters, 320f, 880f);
            float width = Mathf.Clamp(m.Species.ScaleMeters * 0.16f, 5f, 16f);

            Mesh msh = GetOrCreateCachedLaserBoltMesh();
            var coreMat = CreateSmAdditiveColorMaterial(Color.Lerp(pri, Color.white, 0.65f), 3.4f);
            var sheathMat = CreateSmAdditiveColorMaterial(new Color(sec.r, sec.g, sec.b, 0.48f), 2.2f);
            var core = CreateMeshVisualObject("BeamCore", root.transform, msh, coreMat);
            core.transform.localScale = new Vector3(width * 0.45f, width * 0.45f, len * 0.5f);
            core.transform.localPosition = new Vector3(0f, 0f, len * 0.5f);

            var sheath = CreateMeshVisualObject("BeamSheath", root.transform, msh, sheathMat);
            sheath.transform.localScale = new Vector3(width, width, len * 0.5f);
            sheath.transform.localPosition = new Vector3(0f, 0f, len * 0.5f);

            _smBeams.Add(new SpaceMonsterBeamVfx
            {
                Root = root,
                CoreMat = coreMat,
                SheathMat = sheathMat,
                Source = m,
                StartOffset = m.Root.forward * (m.Species.HitRadiusMeters * 0.85f),
                CurrentDir = Quaternion.AngleAxis(-18f, Vector3.up) * baseDir,
                SweepAxis = Vector3.up,
                SweepSpeedRad = 0.45f,
                Length = len,
                Width = width,
                Duration = 1.65f,
                LifeRemaining = 1.65f,
                DamagePerTick = totalDmg * 0.28f,
                ShieldPierce01 = sk.ShieldPierce01,
                Status = sk.StatusEffect,
                StatusDuration = sk.StatusDurationSec,
                SkillIconPath = sk.IconResourcePath,
                AccentHex = sk.PrimaryHex,
                Color = pri
            });
        }

        private void SpawnSmZoneVfx(SpaceMonsterEntity m, SpaceMonsterSkillDef sk, Vector3 worldPos, float radius, Color pri, Color sec, float dmgPerTick)
        {
            var root = new GameObject("SmCloudZone");
            root.transform.SetParent(_worldRoot, false);
            root.transform.position = worldPos;

            Mesh sphere = GetOrCreateCachedSmoothSphereMesh(18, 12);
            var outerMat = CreateSmAdditiveColorMaterial(new Color(sec.r, sec.g, sec.b, 0.22f), 1.35f);
            var innerMat = CreateSmAdditiveColorMaterial(new Color(pri.r, pri.g, pri.b, 0.16f), 1.55f);

            var outer = CreateMeshVisualObject("ZoneOuter", root.transform, sphere, outerMat);
            outer.transform.localScale = Vector3.one * (radius * 2f);
            var inner = CreateMeshVisualObject("ZoneInner", root.transform, sphere, innerMat);
            inner.transform.localScale = Vector3.one * (radius * 1.25f);

            float dur = Mathf.Max(3.5f, sk.StatusDurationSec);
            _smZones.Add(new SpaceMonsterZoneVfx
            {
                Root = root,
                OuterMat = outerMat,
                InnerMat = innerMat,
                WorldPos = worldPos,
                Radius = radius,
                Duration = dur,
                LifeRemaining = dur,
                DamagePerTick = dmgPerTick,
                ShieldPierce01 = sk.ShieldPierce01,
                Status = sk.StatusEffect,
                StatusDuration = 2.0f,
                SkillIconPath = sk.IconResourcePath,
                AccentHex = sk.PrimaryHex,
                Color = pri,
                Source = m
            });
        }

        private void SpawnSmGravityTether(SpaceMonsterEntity m, SpaceMonsterSkillDef sk, Color pri, Color sec, float totalDmg)
        {
            var root = new GameObject("SmGravityTether");
            root.transform.SetParent(_worldRoot, false);
            var lr = root.AddComponent<LineRenderer>();
            lr.positionCount = 8;
            lr.startWidth = 5.2f;
            lr.endWidth = 2.4f;
            var mat = CreateSmAdditiveColorMaterial(Color.Lerp(pri, sec, 0.45f), 2.5f);
            if (mat != null) lr.sharedMaterial = mat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = pri;
            lr.endColor = sec;

            float dur = Mathf.Max(2.2f, sk.StatusDurationSec);
            _smTethers.Add(new SpaceMonsterTetherVfx
            {
                Root = root,
                Line = lr,
                LineMat = mat,
                Source = m,
                Duration = dur,
                LifeRemaining = dur,
                DamagePerTick = totalDmg * 0.22f,
                PullStrength = 72f,
                ShieldPierce01 = sk.ShieldPierce01,
                Status = sk.StatusEffect,
                StatusDuration = 1.6f,
                SkillIconPath = sk.IconResourcePath,
                AccentHex = sk.PrimaryHex,
                Color = pri
            });
        }

        private void TickSpaceMonsterSkillVfx(float dt, Vector3 playerWorldPos)
        {
            if (InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead) return;
            bool hasMothership = TryGetMothershipWorldCenter(out Vector3 msWorld);
            float msHullRadSq = SpaceMonsterMothershipHullRadius * SpaceMonsterMothershipHullRadius;

            // Projeteis
            for (int i = _smProjectiles.Count - 1; i >= 0; i--)
            {
                var p = _smProjectiles[i];
                p.Age += dt;
                p.LifeRemaining -= dt;
                if (p.Go == null || p.LifeRemaining <= 0f)
                {
                    if (p.Go != null) SafeDestroy(p.Go);
                    _smProjectiles.RemoveAt(i);
                    continue;
                }

                if (p.Homing && p.Age > 0.15f)
                {
                    Vector3 curDir = p.Velocity.sqrMagnitude > 0.01f ? p.Velocity.normalized : p.Go.transform.forward;
                    Vector3 wantDir = (playerWorldPos - p.Go.transform.position).normalized;
                    Vector3 nextDir = Vector3.Slerp(curDir, wantDir, Mathf.Clamp01(dt * p.TurnRate)).normalized;
                    p.Velocity = nextDir * p.Speed;
                    p.Go.transform.rotation = Quaternion.LookRotation(nextDir, Vector3.up);
                }

                Vector3 prevPos = p.Go.transform.position;
                Vector3 nextPos = prevPos + p.Velocity * dt;
                if (hasMothership)
                {
                    Vector3 seg = nextPos - prevPos;
                    float segLen = seg.magnitude;
                    Vector3 msHitPt = Vector3.zero;
                    Vector3 msHitNrm = Vector3.up;
                    bool hitByRay = segLen > 0.001f && TryIntersectRaySphere(
                        prevPos, seg / segLen, msWorld, SpaceMonsterMothershipHullRadius, segLen, out _, out msHitPt, out msHitNrm);
                    bool insideHull = (nextPos - msWorld).sqrMagnitude <= msHullRadSq;
                    if (hitByRay || insideHull)
                    {
                        Vector3 impactPt;
                        Vector3 impactNrm;
                        if (hitByRay)
                        {
                            impactPt = msHitPt;
                            impactNrm = msHitNrm.sqrMagnitude > 0.001f ? msHitNrm : Vector3.up;
                        }
                        else
                        {
                            Vector3 fromMs = nextPos - msWorld;
                            impactNrm = fromMs.sqrMagnitude > 0.01f ? fromMs.normalized : Vector3.up;
                            impactPt = msWorld + impactNrm * SpaceMonsterMothershipHullRadius;
                        }
                        SpawnStarFlash(impactPt, p.Color, 2.8f, 0.20f, lightIntensity: 2.8f);
                        SpawnSpaceShockwaveRing(impactPt, Quaternion.LookRotation(impactNrm, Vector3.up), p.Color, 1.4f, 10f, 0.30f);
                        SafeDestroy(p.Go);
                        _smProjectiles.RemoveAt(i);
                        continue;
                    }
                }

                p.Go.transform.position = nextPos;
                if ((nextPos - playerWorldPos).sqrMagnitude <= p.HitRadius * p.HitRadius)
                {
                    ApplySpaceMonsterDamageToPlayer(p.Damage, p.ShieldPierce01, nextPos, p.Color,
                        p.Status, p.StatusDuration, p.SkillIconPath, p.AccentHex, p.Source);
                    SpawnStarFlash(nextPos, p.Color, 3.0f, 0.22f, lightIntensity: 3.2f);
                    SafeDestroy(p.Go);
                    _smProjectiles.RemoveAt(i);
                }
            }

            // Feixes de varredura
            for (int i = _smBeams.Count - 1; i >= 0; i--)
            {
                var b = _smBeams[i];
                b.LifeRemaining -= dt;
                if (b.Root == null || b.Source == null || !b.Source.IsAlive || b.LifeRemaining <= 0f)
                {
                    if (b.CoreMat != null) SafeDestroy(b.CoreMat);
                    if (b.SheathMat != null) SafeDestroy(b.SheathMat);
                    if (b.Root != null) SafeDestroy(b.Root);
                    _smBeams.RemoveAt(i);
                    continue;
                }

                Vector3 start = b.Source.Root.position + b.Source.Root.forward * (b.Source.Species.HitRadiusMeters * 0.85f);
                b.CurrentDir = (Quaternion.AngleAxis(Mathf.Rad2Deg * b.SweepSpeedRad * dt, b.SweepAxis) * b.CurrentDir).normalized;
                float effectiveLen = b.Length;
                if (hasMothership)
                {
                    if ((start - msWorld).sqrMagnitude <= msHullRadSq)
                        effectiveLen = 0f;
                    else if (TryIntersectRaySphere(start, b.CurrentDir, msWorld, SpaceMonsterMothershipHullRadius, effectiveLen, out float msHitDist, out _, out _))
                        effectiveLen = msHitDist;
                }
                b.Root.transform.position = start;
                b.Root.transform.rotation = Quaternion.LookRotation(b.CurrentDir, Vector3.up);
                b.Root.transform.localScale = new Vector3(1f, 1f, Mathf.Clamp01(effectiveLen / Mathf.Max(1f, b.Length)));

                b.TickTimer -= dt;
                if (b.TickTimer <= 0f)
                {
                    b.TickTimer = 0.25f;
                    if (effectiveLen < b.Length && effectiveLen > 0.01f)
                        SpawnStarFlash(start + b.CurrentDir * effectiveLen, b.Color, 2.8f, 0.18f, lightIntensity: 2.6f);
                    Vector3 toP = playerWorldPos - start;
                    float proj = Vector3.Dot(toP, b.CurrentDir);
                    if (proj >= 0f && proj <= effectiveLen)
                    {
                        Vector3 closest = start + b.CurrentDir * proj;
                        if ((playerWorldPos - closest).sqrMagnitude <= (b.Width + 10f) * (b.Width + 10f))
                        {
                            ApplySpaceMonsterDamageToPlayer(b.DamagePerTick, b.ShieldPierce01, playerWorldPos, b.Color,
                                b.Status, b.StatusDuration, b.SkillIconPath, b.AccentHex, b.Source);
                        }
                    }
                }
            }

            // Zonas de nuvem / fenda criogenica
            for (int i = _smZones.Count - 1; i >= 0; i--)
            {
                var z = _smZones[i];
                z.LifeRemaining -= dt;
                if (z.Root == null || z.LifeRemaining <= 0f)
                {
                    if (z.OuterMat != null) SafeDestroy(z.OuterMat);
                    if (z.InnerMat != null) SafeDestroy(z.InnerMat);
                    if (z.Root != null) SafeDestroy(z.Root);
                    _smZones.RemoveAt(i);
                    continue;
                }
                z.Root.transform.Rotate(0f, 18f * dt, 6f * dt, Space.Self);
                float fade = Mathf.Clamp01(z.LifeRemaining / Mathf.Min(1.2f, z.Duration));
                SetMaterialAlphaBoth(z.OuterMat, 0.22f * fade);
                SetMaterialAlphaBoth(z.InnerMat, 0.16f * fade);

                z.TickTimer -= dt;
                if (z.TickTimer <= 0f)
                {
                    z.TickTimer = 0.55f;
                    if ((playerWorldPos - z.WorldPos).sqrMagnitude <= z.Radius * z.Radius)
                    {
                        ApplySpaceMonsterDamageToPlayer(z.DamagePerTick, z.ShieldPierce01, playerWorldPos, z.Color,
                            z.Status, z.StatusDuration, z.SkillIconPath, z.AccentHex, z.Source);
                    }
                }
            }

            // Correntes gravitacionais
            for (int i = _smTethers.Count - 1; i >= 0; i--)
            {
                var t = _smTethers[i];
                t.LifeRemaining -= dt;
                if (t.Root == null || t.Source == null || !t.Source.IsAlive || t.LifeRemaining <= 0f)
                {
                    if (t.LineMat != null) SafeDestroy(t.LineMat);
                    if (t.Root != null) SafeDestroy(t.Root);
                    _smTethers.RemoveAt(i);
                    continue;
                }

                Vector3 a = t.Source.Root.position;
                Vector3 b = playerWorldPos;
                float d = Vector3.Distance(a, b);
                if (d > 980f) { t.LifeRemaining = 0f; continue; }

                for (int k = 0; k < 8; k++)
                {
                    float u = k / 7f;
                    Vector3 pos = Vector3.Lerp(a, b, u);
                    float wob = Mathf.Sin(Time.time * 9f + u * 10f) * Mathf.Sin(u * Mathf.PI) * 8f;
                    pos += Vector3.up * wob;
                    t.Line.SetPosition(k, pos);
                }

                if (PhysicsWorld?.Ship != null && !PhysicsWorld.Ship.WarpActive && d > t.Source.Species.HitRadiusMeters + 30f)
                {
                    Vector3 pullDir = (a - b).normalized;
                    Vector3 imp = pullDir * (t.PullStrength * dt);
                    PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity + new CosmicVec3(imp.x, imp.y, imp.z);
                }

                t.TickTimer -= dt;
                if (t.TickTimer <= 0f)
                {
                    t.TickTimer = 0.45f;
                    ApplySpaceMonsterDamageToPlayer(t.DamagePerTick, t.ShieldPierce01, playerWorldPos, t.Color,
                        t.Status, t.StatusDuration, t.SkillIconPath, t.AccentHex, t.Source);
                }
            }

            // Seis selos atrasados do Hierofante do Vazio
            Camera sealCam = FlightCamera != null ? FlightCamera : Camera.main;
            for (int i = _smDelayedVolleys.Count - 1; i >= 0; i--)
            {
                var v = _smDelayedVolleys[i];
                v.DelayRemaining -= dt;
                if (v.Source == null || !v.Source.IsAlive || v.SealGo == null)
                {
                    if (v.SealMat != null) SafeDestroy(v.SealMat);
                    if (v.SealGo != null) SafeDestroy(v.SealGo);
                    _smDelayedVolleys.RemoveAt(i);
                    continue;
                }
                v.SealGo.transform.position = v.Source.Root.position + v.Source.Root.rotation * v.LocalOffset;
                v.SpinDeg = Mathf.Repeat(v.SpinDeg + 120f * dt, 360f);
                if (sealCam != null)
                {
                    Vector3 toCam = sealCam.transform.position - v.SealGo.transform.position;
                    if (toCam.sqrMagnitude > 0.0001f)
                        v.SealGo.transform.rotation = Quaternion.LookRotation(-toCam.normalized, sealCam.transform.up);
                    v.SealGo.transform.Rotate(0f, 0f, v.SpinDeg, Space.Self);
                }
                else
                {
                    v.SealGo.transform.Rotate(0f, 0f, 120f * dt, Space.Self);
                }
                if (v.DelayRemaining <= 0f)
                {
                    Vector3 shootFrom = v.SealGo.transform.position;
                    Vector3 sDir = (playerWorldPos - shootFrom).normalized;
                    SpawnSmProjectile(v.Source, shootFrom, sDir, speed: v.Speed, dmg: v.Damage, pierce01: v.Skill.ShieldPierce01,
                        homing: true, turnRate: 2.0f, life: 5.5f, hitRad: 11f, scale: 3.1f, col: v.Color,
                        status: v.Skill.StatusEffect, statusDur: v.Skill.StatusDurationSec,
                        iconPath: v.Skill.IconResourcePath, accentHex: v.Skill.PrimaryHex);
                    SpawnStarFlash(shootFrom, v.Color, 4.5f, 0.25f, lightIntensity: 3.4f);
                    if (v.SealMat != null) SafeDestroy(v.SealMat);
                    SafeDestroy(v.SealGo);
                    _smDelayedVolleys.RemoveAt(i);
                }
            }
        }

        private void ApplyOrRefreshPlayerDebuff(SpaceMonsterStatusEffect effect, float durationSec, string iconPath, string accentHex, SpaceMonsterEntity source)
        {
            if (effect == SpaceMonsterStatusEffect.None || effect == SpaceMonsterStatusEffect.BarrierRegen || durationSec <= 0.1f)
                return;

            for (int i = 0; i < _activeMonsterDebuffs.Count; i++)
            {
                if (_activeMonsterDebuffs[i].Effect == effect)
                {
                    _activeMonsterDebuffs[i].RemainingSeconds = Mathf.Max(_activeMonsterDebuffs[i].RemainingSeconds, durationSec);
                    _activeMonsterDebuffs[i].DurationSeconds = Mathf.Max(_activeMonsterDebuffs[i].DurationSeconds, durationSec);
                    _activeMonsterDebuffs[i].Source = source;
                    if (!string.IsNullOrEmpty(iconPath))
                        _activeMonsterDebuffs[i].SourceSkillIconPath = iconPath;
                    if (!string.IsNullOrEmpty(accentHex))
                        _activeMonsterDebuffs[i].AccentHex = accentHex;
                    return;
                }
            }

            _activeMonsterDebuffs.Add(new SpaceMonsterDebuffEntry
            {
                Effect = effect,
                RemainingSeconds = durationSec,
                DurationSeconds = durationSec,
                SourceSkillIconPath = iconPath,
                AccentHex = accentHex,
                Source = source
            });

            if (effect == SpaceMonsterStatusEffect.EmpDisrupt)
            {
                OnToastMessage?.Invoke(TLocal(
                    "SISTEMAS DE MIRA E RECARGA PERTURBADOS (PEM)!",
                    "TARGETING & RECHARGE DISRUPTED (EMP)!"));
            }
            else if (effect == SpaceMonsterStatusEffect.InkBlind)
            {
                OnToastMessage?.Invoke(TLocal(
                    "VISÃO OBSCURECIDA POR TINTA CÓSMICA!",
                    "VISION OBSCURED BY COSMIC INK!"));
            }
        }

        private bool HasActivePlayerDebuff(SpaceMonsterStatusEffect effect)
        {
            for (int i = 0; i < _activeMonsterDebuffs.Count; i++)
                if (_activeMonsterDebuffs[i].Effect == effect && _activeMonsterDebuffs[i].RemainingSeconds > 0f)
                    return true;
            return false;
        }

        private void TickSpacePlayerMonsterDebuffs(float dt, Vector3 playerWorldPos)
        {
            if (InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead) return;
            _activeMonsterDebuffSnapshots.Clear();
            if (CombatState.IsHullBreached)
            {
                _activeMonsterDebuffs.Clear();
                return;
            }
            for (int i = _activeMonsterDebuffs.Count - 1; i >= 0; i--)
            {
                if (i >= _activeMonsterDebuffs.Count) continue;
                var d = _activeMonsterDebuffs[i];
                d.RemainingSeconds -= dt;
                if (d.RemainingSeconds <= 0f)
                {
                    _activeMonsterDebuffs.RemoveAt(i);
                    continue;
                }

                d.TickAccum += dt;
                if (d.Effect == SpaceMonsterStatusEffect.PlasmaBurn || d.Effect == SpaceMonsterStatusEffect.BlossomBarrage)
                {
                    if (d.TickAccum >= 0.75f)
                    {
                        d.TickAccum = 0f;
                        if (_spawnGraceTimer <= 0f && !CombatState.IsDamageImmune && !ActiveUniqueSkills.PhaseInvulnerableActive)
                        {
                            bool em = CombatState.ApplyIncomingDamage(6.5f, CurrentStats, out float finalDot);
                            PushDamagePopup(playerWorldPos, $"-{finalDot:0}", ElementalColorPalette.IncomingDamage, isCrit: false, isBig: false);
                            if (em)
                            {
                                bool isBlossom = d.Effect == SpaceMonsterStatusEffect.BlossomBarrage;
                                HandlePlayerSpaceShipFatalDeath(
                                    playerWorldPos,
                                    isBlossom ? "CASCO DILACERADO POR PÉTALAS ASTRAIS!" : "CASCO CONSUMIDO POR PLASMA!",
                                    isBlossom ? "HULL SHREDDED BY ASTRAL PETALS!" : "HULL CONSUMED BY PLASMA!",
                                    false);
                                return;
                            }
                        }
                    }
                }
                else if (d.Effect == SpaceMonsterStatusEffect.ShieldDrain)
                {
                    if (_spawnGraceTimer <= 0f && !CombatState.IsDamageImmune && !ActiveUniqueSkills.PhaseInvulnerableActive && CombatState.CurrentShieldHp >= 1f)
                    {
                        float drain = Mathf.Min(CombatState.CurrentShieldHp, 18f * dt);
                        bool em = CombatState.ApplyIncomingDamage(drain, CurrentStats, out _);
                        if (em)
                        {
                            HandlePlayerSpaceShipFatalDeath(playerWorldPos, "CASCO DRENADO NO VÁCUO!", "HULL DRAINED IN VOID!", false);
                            return;
                        }
                    }
                }
                else if (d.Effect == SpaceMonsterStatusEffect.EmpDisrupt)
                {
                    if (_spawnGraceTimer <= 0f && !CombatState.IsDamageImmune && !ActiveUniqueSkills.PhaseInvulnerableActive)
                    {
                        var wc = CombatState.WeaponCharges;
                        if (wc != null)
                        {
                            wc.Laser.RechargeDelayRemaining = Mathf.Max(wc.Laser.RechargeDelayRemaining, 0.20f);
                            wc.Missiles.RechargeDelayRemaining = Mathf.Max(wc.Missiles.RechargeDelayRemaining, 0.20f);
                            wc.Mines.RechargeDelayRemaining = Mathf.Max(wc.Mines.RechargeDelayRemaining, 0.20f);
                        }
                    }
                }
                else if ((d.Effect == SpaceMonsterStatusEffect.Slow || d.Effect == SpaceMonsterStatusEffect.ChronoDistort) && PhysicsWorld?.Ship != null && !PhysicsWorld.Ship.WarpActive)
                {
                    float damp = 1f - Mathf.Clamp01(dt * (d.Effect == SpaceMonsterStatusEffect.ChronoDistort ? 0.55f : 0.42f));
                    PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity * damp;
                }

                _activeMonsterDebuffSnapshots.Add(new SpacePlayerMonsterDebuffSnapshot
                {
                    Effect = d.Effect,
                    RemainingSeconds = d.RemainingSeconds,
                    DurationSeconds = d.DurationSeconds,
                    SourceSkillIconPath = d.SourceSkillIconPath,
                    LabelPt = SpaceMonsterCatalog.FormatStatusLabel(d.Effect, true),
                    LabelEn = SpaceMonsterCatalog.FormatStatusLabel(d.Effect, false),
                    AccentHex = d.AccentHex
                });
            }
        }

        private void ApplySpaceMonsterDamageToPlayer(
            float rawDamage,
            float shieldPierce01,
            Vector3 hitPos,
            Color vfxCol,
            SpaceMonsterStatusEffect status,
            float statusDur,
            string skillIconPath,
            string accentHex,
            SpaceMonsterEntity source)
        {
            if (_shipRoot == null) return;
            Vector3 playerPos = _shipRoot.transform.position;
            if (_spawnGraceTimer > 0f || CombatState.IsDamageImmune || ActiveUniqueSkills.PhaseInvulnerableActive || InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead)
                return;

            float dmg = Mathf.Max(1f, rawDamage);
            if (HasActivePlayerDebuff(SpaceMonsterStatusEffect.ArmorSunder)) dmg *= 1.25f;
            float dmgReduction = 1f - Mathf.Clamp01(ActiveUniqueSkills.DamageReductionFraction);
            float mitigatedDamage = Mathf.Max(0.5f, dmg * dmgReduction);

            // Se houver perfuracao de escudo, drena uma fracao extra do escudo antes do impacto principal
            if (shieldPierce01 > 0.01f && CombatState.CurrentShieldHp > 0f)
                CombatState.CurrentShieldHp = Mathf.Max(0f, CombatState.CurrentShieldHp - mitigatedDamage * Mathf.Clamp01(shieldPierce01) * 0.4f);

            bool emergency = CombatState.ApplyIncomingDamage(mitigatedDamage, CurrentStats, out float finalDmg);
            ApplyOrRefreshPlayerDebuff(status, statusDur, skillIconPath, accentHex, source);

            NotifyShieldImpactPulse(0.60f, heavyImpact: rawDamage >= 45f);
            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.22f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.30f);
            SpawnStarFlash(hitPos, vfxCol, 2.6f, 0.18f, lightIntensity: 3.1f);
            SpawnSpaceShockwaveRing(hitPos, Quaternion.LookRotation((hitPos - playerPos).sqrMagnitude > 0.01f ? (hitPos - playerPos).normalized : Vector3.up),
                vfxCol, 0.5f, 4.2f, 0.26f);
            PushDamagePopup(hitPos, $"-{finalDmg:0}", ElementalColorPalette.IncomingDamage, isCrit: false, isBig: rawDamage >= 60f);

            if (ActiveUniqueSkills.ThornsShieldActive && source != null && source.IsAlive)
                DamageSingleSpaceMonster(source.Index, Mathf.Max(12f, rawDamage * 0.38f), isCrit: false, source.Root.position);

            if (emergency)
            {
                string causePt = source != null ? $"DESTRUIDO POR {source.Species.NamePt.ToUpperInvariant()}!" : "CASCO ROMPIDO POR MONSTRO ESPACIAL!";
                string causeEn = source != null ? $"DESTROYED BY {source.Species.NameEn.ToUpperInvariant()}!" : "HULL BREACHED BY SPACE MONSTER!";
                HandlePlayerSpaceShipFatalDeath(playerPos, causePt, causeEn, relocateToPlanetaryMothership: false);
            }
        }

        // ===================== DANO, MORTE & RECOMPENSAS DO JOGADOR =====================
        private void DamageSingleSpaceMonster(int monsterIndex, float damage, bool isCrit, Vector3 hitWorldPos, bool ignoresShield = false)
        {
            if (monsterIndex < 0 || monsterIndex >= _spaceMonsters.Count) return;
            var m = _spaceMonsters[monsterIndex];
            if (m == null || !m.IsAlive || damage <= 0f) return;

            m.PlayerTagged = true;
            m.InCombat = true;
            m.AggroHoldTimer = 18f;
            m.ShieldRegenDelay = 5.0f;
            m.HitFlashTimer = 0.16f;

            // Defesa mitiga suavemente dano bruto
            float defFactor = 100f / (100f + Mathf.Max(0f, m.Species.Defense * 0.6f));
            float remaining = Mathf.Max(1f, damage * defFactor);
            bool shieldAbsorbed = false;

            if (!ignoresShield && m.Shield > 0f)
            {
                shieldAbsorbed = true;
                float used = Mathf.Min(m.Shield, remaining);
                m.Shield -= used;
                remaining -= used;
            }
            if (remaining > 0f)
                m.Hp -= remaining;

            bool killed = m.Hp <= 0f;
            if (killed || HitMarkerKind != SpaceHitMarkerKind.Kill || HitMarkerTimer <= 0f)
            {
                HitMarkerKind = killed ? SpaceHitMarkerKind.Kill : (isCrit ? SpaceHitMarkerKind.Crit : SpaceHitMarkerKind.Normal);
                HitMarkerTimer = killed ? 0.38f : 0.20f;
            }

            Color hitCol = shieldAbsorbed
                ? new Color(0.32f, 0.92f, 1.00f)
                : (isCrit ? new Color(1.00f, 0.86f, 0.28f) : m.PrimaryColor);
            SpawnStarFlash(hitWorldPos, hitCol, isCrit ? 4.2f : 2.6f, 0.18f, lightIntensity: 3.4f);
            SpawnSparkBurst(hitWorldPos, hitCol, isCrit ? 18 : 10, speed: 22f);

            if (!killed)
            {
                PushDamagePopup(hitWorldPos, isCrit ? $"{damage * defFactor:0}!" : $"{damage * defFactor:0}", hitCol, isCrit, isBig: isCrit);
                return;
            }

            // Abate!
            m.Hp = 0f;
            m.Shield = 0f;
            m.IsAlive = false;
            m.CastingSkillIndex = -1;
            m.LastAttackerAllyIndex = -1;
            m.LastAttackerAllyTimer = 0f;
            m.AttackingMothership = false;
            m.PlayerTagged = false;
            m.DeathHideTimer = SpaceMonsterDeathPersistSec;
            m.RespawnTimer = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss
                ? SpaceMonsterRespawnApexSec
                : (m.Species.ThreatTier == SpaceMonsterThreatTier.Elite ? SpaceMonsterRespawnEliteSec : SpaceMonsterRespawnNormalSec);

            if (_lockedSpaceMonsterIndex == m.Index) _lockedSpaceMonsterIndex = -1;
            if (m.CastSigilGo != null) m.CastSigilGo.SetActive(false);
            if (m.AnimDriver != null) m.AnimDriver.TriggerDeath();

            Vector3 boomPos = m.Root != null ? m.Root.position : hitWorldPos;
            if (m.Species != null)
                MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, MysticMonsterAction.Death, boomPos, 1.0f);
            bool isApex = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss;
            bool isElite = m.Species.ThreatTier == SpaceMonsterThreatTier.Elite;

            SpawnSpaceExplosion(boomPos, scale: isApex ? 4.2f : (isElite ? 2.6f : 1.85f), isBossExplosion: isApex);
            SpawnSpaceShockwaveRing(boomPos, Quaternion.identity, m.PrimaryColor, 4f, m.Species.ScaleMeters * 2.3f, 1.1f);
            SpawnSpaceShockwaveRing(boomPos, Quaternion.Euler(70f, 35f, 0f), m.SecondaryColor, 4f, m.Species.ScaleMeters * 1.95f, 0.95f);
            SpawnSparkBurst(boomPos, m.PrimaryColor, isApex ? 38 : 22, speed: 34f);

            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, isApex ? 0.52f : 0.28f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, isApex ? 0.52f : 0.28f);

            TotalSpaceKills++;
            TotalSpaceMonstersKilled++;
            CurrentKillStreak++;
            NotifySpaceBountyEnemyKilled(isHeavyOrConvoy: isApex || isElite);
            GrantSpaceMonsterKillRewards(m, boomPos, isCrit);
        }

        internal void DamageSingleSpaceMonsterFromAlly(
            SpaceMonsterEntity m,
            int attackerAllyIndex,
            float damage,
            Vector3 hitLocalPos,
            bool isFromMothership = false)
        {
            if (m == null || !m.IsAlive || damage <= 0f) return;

            m.InCombat = true;
            m.AggroHoldTimer = 18f;
            m.LastAttackerAllyIndex = isFromMothership ? -3 : attackerAllyIndex;
            m.LastAttackerAllyTimer = 12f;
            m.AttackingMothership = isFromMothership;
            m.ShieldRegenDelay = 5.0f;
            m.HitFlashTimer = 0.16f;

            float defFactor = 100f / (100f + Mathf.Max(0f, m.Species.Defense * 0.6f));
            float remaining = Mathf.Max(1f, damage * defFactor);
            bool shieldAbsorbed = false;

            if (m.Shield > 0f)
            {
                shieldAbsorbed = true;
                float used = Mathf.Min(m.Shield, remaining);
                m.Shield -= used;
                remaining -= used;
            }
            if (remaining > 0f)
                m.Hp -= remaining;

            Vector3 hitWorldPos = SpaceOriginOffset + hitLocalPos;
            Color hitCol = shieldAbsorbed
                ? new Color(0.32f, 0.92f, 1.00f)
                : (isFromMothership ? new Color(1.00f, 0.86f, 0.30f) : new Color(0.35f, 0.95f, 1.00f));
            SpawnStarFlash(hitWorldPos, hitCol, isFromMothership ? 3.8f : 2.6f, 0.18f, lightIntensity: 3.0f);
            SpawnSparkBurst(hitWorldPos, hitCol, isFromMothership ? 14 : 9, speed: 20f);

            if (m.Hp > 0f) return;

            bool rewardPlayer = m.PlayerTagged;
            m.Hp = 0f;
            m.Shield = 0f;
            m.IsAlive = false;
            m.CastingSkillIndex = -1;
            m.LastAttackerAllyIndex = -1;
            m.LastAttackerAllyTimer = 0f;
            m.AttackingMothership = false;
            m.PlayerTagged = false;
            m.DeathHideTimer = SpaceMonsterDeathPersistSec;
            m.RespawnTimer = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss
                ? SpaceMonsterRespawnApexSec
                : (m.Species.ThreatTier == SpaceMonsterThreatTier.Elite ? SpaceMonsterRespawnEliteSec : SpaceMonsterRespawnNormalSec);

            if (_lockedSpaceMonsterIndex == m.Index) _lockedSpaceMonsterIndex = -1;
            if (m.CastSigilGo != null) m.CastSigilGo.SetActive(false);
            if (m.AnimDriver != null) m.AnimDriver.TriggerDeath();

            Vector3 boomPos = m.Root != null ? m.Root.position : hitWorldPos;
            if (m.Species != null)
                MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, MysticMonsterAction.Death, boomPos, 1.0f);
            bool isApex = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss;
            bool isElite = m.Species.ThreatTier == SpaceMonsterThreatTier.Elite;

            SpawnSpaceExplosion(boomPos, scale: isApex ? 4.2f : (isElite ? 2.6f : 1.85f), isBossExplosion: isApex);
            SpawnSpaceShockwaveRing(boomPos, Quaternion.identity, m.PrimaryColor, 4f, m.Species.ScaleMeters * 2.3f, 1.1f);
            SpawnSpaceShockwaveRing(boomPos, Quaternion.Euler(70f, 35f, 0f), m.SecondaryColor, 4f, m.Species.ScaleMeters * 1.95f, 0.95f);
            SpawnSparkBurst(boomPos, m.PrimaryColor, isApex ? 38 : 22, speed: 34f);

            if (rewardPlayer)
            {
                TotalSpaceKills++;
                TotalSpaceMonstersKilled++;
                CurrentKillStreak++;
                NotifySpaceBountyEnemyKilled(isHeavyOrConvoy: isApex || isElite);
                GrantSpaceMonsterKillRewards(m, boomPos, wasCrit: false);
            }
        }

        internal SpaceMonsterEntity FindNearestAliveSpaceMonster(Vector3 localPos, float maxDist)
        {
            if (maxDist <= 0f) return null;
            float bestSq = maxDist * maxDist;
            SpaceMonsterEntity best = null;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                Vector3 mLocal = ToV3(m.Loco.Position);
                float dSq = (mLocal - localPos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = m;
                }
            }
            return best;
        }

        private void GrantSpaceMonsterKillRewards(SpaceMonsterEntity m, Vector3 boomPos, bool wasCrit)
        {
            var def = m.Species;
            float lvRatio = def.MaxLevel > def.MinLevel
                ? (m.Level - def.MinLevel) / (float)(def.MaxLevel - def.MinLevel)
                : 0f;
            float rewardMult = Mathf.Lerp(1.0f, 1.35f, Mathf.Clamp01(lvRatio));

            int gold = Mathf.RoundToInt(def.BaseSovereignsReward * rewardMult);
            int xp = Mathf.RoundToInt(def.BaseXpReward * rewardMult);
            int jp = Mathf.RoundToInt(def.BaseJpReward * rewardMult);
            int dust = Mathf.RoundToInt(def.BaseCrystalDustReward * rewardMult);
            int leaderLevelsGained = 0;

            if (_session != null)
            {
                if (_session.Inventory != null)
                    _session.Inventory.Gold += gold;
                _session.CrystalDust += dust;
                _session.Bestiary?.RecordKill(def.SpeciesId, 1);

                if (_session.PlayerSquad != null)
                {
                    for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    {
                        var u = _session.PlayerSquad[i];
                        if (u != null && u.IsAlive)
                        {
                            var res = ExperienceSystem.AwardExperience(u, xp, jp, null);
                            if (i == 0) leaderLevelsGained = res.levelsGained;
                        }
                    }
                }
            }

            string droppedBlueprintName = "";
            if (_session != null && _session.Inventory != null && _session.Rng != null)
            {
                float luck = 1f;
                if (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                    luck = _session.PlayerSquad[0].DropLuckMultiplier;
                int tier = def.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 5 : (def.ThreatTier == SpaceMonsterThreatTier.Elite ? 3 : 2);
                if (UnityEngine.Random.value <= def.BlueprintDropChance)
                {
                    var bpDrop = ShipBlueprintDropRules.RollOrbitalShipBlueprintDrop(
                        def.ThreatTier == SpaceMonsterThreatTier.ApexBoss,
                        def.ThreatTier != SpaceMonsterThreatTier.Normal,
                        tier,
                        _session.Rng,
                        luck);
                    if (bpDrop != null && !string.IsNullOrEmpty(bpDrop.ItemId) && _session.Inventory.AddItem(bpDrop.ItemId, 1))
                    {
                        var bpDef = ItemCatalog.Get(bpDrop.ItemId);
                        droppedBlueprintName = bpDef != null ? bpDef.Name : bpDrop.ItemId;
                        _session.Log($"[BLUEPRINT] {droppedBlueprintName} extraido de {def.NamePt}!");
                    }
                }
            }

            EmitHardcoreKillHudEvent(
                targetName: TLocal(def.NamePt, def.NameEn),
                coins: gold,
                xpGain: xp,
                levelsGained: leaderLevelsGained,
                isCrit: wasCrit,
                isBoss: def.ThreatTier == SpaceMonsterThreatTier.ApexBoss,
                isPlayerBreakup: false,
                explosionWorldPos: boomPos);

            string bpSuffix = string.IsNullOrEmpty(droppedBlueprintName)
                ? ""
                : TLocal($" | DROP: {droppedBlueprintName}!", $" | DROP: {droppedBlueprintName}!");
            OnToastMessage?.Invoke(TLocal(
                $"{def.NamePt} abatido! (+{gold} SOB | +{xp} XP | +{dust} Po Estelar){bpSuffix}",
                $"{def.NameEn} defeated! (+{gold} SOB | +{xp} XP | +{dust} Star Dust){bpSuffix}"));
        }

        // ===================== HOOKS INTERNOS DE INTEGRACAO COM ARMAS/RADAR =====================
        private bool TryIntersectSpaceMonsterWithLaserRay(
            Vector3 origin, Vector3 dir, ref float bestDist, out Vector3 hitPt, out Vector3 hitNrm, out SpaceMonsterHitTag tag)
        {
            hitPt = Vector3.zero;
            hitNrm = Vector3.up;
            tag = null;
            bool hit = false;

            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                if (TryIntersectRaySphere(origin, dir, m.Root.position, m.Species.HitRadiusMeters, bestDist, out float t, out Vector3 pt, out Vector3 nrm))
                {
                    bestDist = t;
                    hitPt = pt;
                    hitNrm = nrm;
                    tag = new SpaceMonsterHitTag { MonsterIndex = i };
                    hit = true;
                }
            }
            return hit;
        }

        private bool HitSpaceMonstersWithBolt(Vector3 boltPos, float damage, bool isCrit, bool isHomingMissile)
        {
            float extra = isHomingMissile ? 6.5f : 2.5f;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                float rad = m.Species.HitRadiusMeters + extra;
                if ((m.Root.position - boltPos).sqrMagnitude <= rad * rad)
                {
                    DamageSingleSpaceMonster(i, damage, isCrit, boltPos);
                    if (isHomingMissile)
                        SpawnMissileImpactVfxAndSplash(boltPos, damage, isCrit, directGuard: null);
                    return true;
                }
            }
            return false;
        }

        private void ApplyAreaDamageToSpaceMonsters(Vector3 centerWorld, float radius, float damage, bool ignoresShield = false, bool countHits = false)
        {
            if (damage <= 0f) return;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                float effR = radius + m.Species.HitRadiusMeters;
                if ((m.Root.position - centerWorld).sqrMagnitude <= effR * effR)
                    DamageSingleSpaceMonster(i, damage, ignoresShield, m.Root.position, ignoresShield);
            }
        }

        private int ApplyAreaDamageToSpaceMonstersWithFalloff(Vector3 centerWorld, float radius, float baseDamage, out int killedCount)
        {
            killedCount = 0;
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f ||
                float.IsNaN(baseDamage) || float.IsInfinity(baseDamage) || baseDamage <= 0f)
                return 0;
            int hits = 0;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                float hitR = m.Species != null ? m.Species.HitRadiusMeters : 16f;
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(centerWorld, m.Root.position), hitR);
                if (edge > radius) continue;
                float falloff = SpaceCosmicMineRules.EvaluateMineDamageFalloff(edge, radius, out bool isCrit);
                bool wasAlive = m.IsAlive;
                DamageSingleSpaceMonster(i, baseDamage * falloff, isCrit, m.Root.position);
                hits++;
                if (wasAlive && !m.IsAlive) killedCount++;
            }
            return hits;
        }

        private void ApplyBeamLineDamageToSpaceMonsters(Vector3 origin, Vector3 dir, float length, float corridorRadius, float damage, bool ignoresShield = false)
        {
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                Vector3 toM = m.Root.position - origin;
                float proj = Vector3.Dot(toM, dir);
                if (proj < 0f || proj > length) continue;
                Vector3 closest = origin + dir * proj;
                float effR = corridorRadius + m.Species.HitRadiusMeters;
                if ((m.Root.position - closest).sqrMagnitude <= effR * effR)
                    DamageSingleSpaceMonster(i, damage, true, closest, ignoresShield);
            }
        }

        private void PullSpaceMonstersToward(CosmicVec3 localCenter, float pullRadius, float pullDelta)
        {
            float radSq = pullRadius * pullRadius;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive) continue;
                CosmicVec3 delta = localCenter - m.Loco.Position;
                float dSq = delta.SqrMagnitude;
                if (dSq > radSq || dSq < 100f) continue;
                CosmicVec3 dir = delta.Normalized;
                float massScale = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 0.35f : 0.72f;
                m.Loco.Position = m.Loco.Position + dir * (pullDelta * massScale);
            }
        }

        private float GetNearestSpaceMonsterDistSqr(Vector3 worldPos)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                float dSq = (m.Root.position - worldPos).sqrMagnitude;
                if (dSq < best) best = dSq;
            }
            return best;
        }

        internal bool TryGetNearestSpaceMonsterEdgeDistance(Vector3 worldPos, out float edgeDist, out Vector3 nearestWorldPos)
        {
            edgeDist = float.PositiveInfinity;
            nearestWorldPos = Vector3.zero;
            bool found = false;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                float hitR = m.Species != null ? m.Species.HitRadiusMeters : 16f;
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(worldPos, m.Root.position), hitR);
                if (edge < edgeDist)
                {
                    edgeDist = edge;
                    nearestWorldPos = m.Root.position;
                    found = true;
                }
            }
            return found;
        }

        private void ReflectThornsToSpaceMonsters(Vector3 playerPos, float reflected)
        {
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                if ((m.Root.position - playerPos).sqrMagnitude <= 260f * 260f)
                {
                    DamageSingleSpaceMonster(i, reflected, false, m.Root.position);
                    break;
                }
            }
        }

        private bool TryFindNearestSpaceMonsterPos(Vector3 curPos, float maxRange, out int idx, out Vector3 worldPos, out Vector3 vel)
        {
            idx = -1;
            worldPos = Vector3.zero;
            vel = Vector3.zero;
            float bestSq = maxRange * maxRange;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                float dSq = (m.Root.position - curPos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    idx = i;
                    worldPos = m.Root.position;
                    vel = ToV3(m.Loco.Velocity);
                }
            }
            return idx >= 0;
        }

        private bool TryResolveSpaceMonsterKinematics(int idx, out Vector3 worldPos, out Vector3 vel)
        {
            worldPos = Vector3.zero;
            vel = Vector3.zero;
            if (idx < 0 || idx >= _spaceMonsters.Count) return false;
            var m = _spaceMonsters[idx];
            if (m == null || !m.IsAlive || m.Root == null) return false;
            worldPos = m.Root.position;
            vel = ToV3(m.Loco.Velocity);
            return true;
        }

        private bool TryFindNearestSpaceMonsterForAiAim(Vector3 shipPos, Vector3 fwd, float maxRange, float minCosAngle, out int bestIdx, out Vector3 leadPos, out float bestDot)
        {
            bestIdx = -1;
            leadPos = Vector3.zero;
            bestDot = -1f;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                Vector3 to = m.Root.position - shipPos;
                float dist = to.magnitude;
                if (dist <= 1f || dist > maxRange) continue;
                float flightTime = Mathf.Clamp(dist / 235f, 0f, 1.35f);
                Vector3 lead = m.Root.position + ToV3(m.Loco.Velocity) * flightTime;
                Vector3 toLead = lead - shipPos;
                float ld = toLead.magnitude;
                if (ld <= 0.1f) continue;
                float dot = Vector3.Dot(fwd, toLead / ld);
                if (dot < minCosAngle) continue;
                float score = dist * 0.45f + (1f - dot) * 420f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                    leadPos = lead;
                    bestDot = dot;
                }
            }
            return bestIdx >= 0;
        }

        private bool TryResolveSpaceMonsterTargetLock(Vector3 playerPos, Vector3 fwd, out SpaceTargetLockSnapshot snap)
        {
            snap = default;
            if (_lockedSpaceMonsterIndex >= 0 && _lockedSpaceMonsterIndex < _spaceMonsters.Count)
            {
                var cur = _spaceMonsters[_lockedSpaceMonsterIndex];
                if (cur == null || !cur.IsAlive || cur.Root == null || Vector3.Distance(cur.Root.position, playerPos) > SpaceMonsterTargetLockRange)
                    _lockedSpaceMonsterIndex = -1;
            }

            if (_lockedSpaceMonsterIndex < 0)
            {
                float bestScore = float.MaxValue;
                int bestIdx = -1;
                for (int i = 0; i < _spaceMonsters.Count; i++)
                {
                    var m = _spaceMonsters[i];
                    if (m == null || !m.IsAlive || m.Root == null) continue;
                    Vector3 to = m.Root.position - playerPos;
                    float dist = to.magnitude;
                    if (dist > SpaceMonsterTargetLockRange || dist < 0.1f) continue;
                    float dot = Vector3.Dot(fwd, to / dist);
                    float score = dist * (1.45f - Mathf.Clamp01((dot + 1f) * 0.5f)) * (m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 0.80f : 1f);
                    if (score < bestScore) { bestScore = score; bestIdx = i; }
                }
                _lockedSpaceMonsterIndex = bestIdx;
            }

            if (_lockedSpaceMonsterIndex < 0) return false;
            var target = _spaceMonsters[_lockedSpaceMonsterIndex];
            Vector3 tgtPos = target.Root.position;
            float tgtDist = Vector3.Distance(playerPos, tgtPos);
            Vector3 vel = ToV3(target.Loco.Velocity);
            float flightTime = Mathf.Clamp(tgtDist / 235f, 0f, 1.35f);
            bool pt = IsPortugueseLanguage();

            float cd0 = target.Species.GetSkill(0) != null ? Mathf.Clamp01(target.SkillCooldowns[0] / Mathf.Max(0.1f, target.Species.GetSkill(0).CooldownSec)) : 0f;
            float cd1 = target.Species.GetSkill(1) != null ? Mathf.Clamp01(target.SkillCooldowns[1] / Mathf.Max(0.1f, target.Species.GetSkill(1).CooldownSec)) : 0f;
            float cd2 = target.Species.GetSkill(2) != null ? Mathf.Clamp01(target.SkillCooldowns[2] / Mathf.Max(0.1f, target.Species.GetSkill(2).CooldownSec)) : 0f;
            float cast01 = target.CastingSkillIndex >= 0 ? Mathf.Clamp01(target.CastElapsed / Mathf.Max(0.15f, target.CastDuration)) : 0f;

            snap = new SpaceTargetLockSnapshot
            {
                HasTarget = true,
                TargetName = pt ? target.Species.NamePt : target.Species.NameEn,
                RoleTag = SpaceMonsterCatalog.FormatThreatLabel(target.Species.ThreatTier, pt),
                IsBoss = target.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss,
                WorldPos = tgtPos,
                LeadWorldPos = tgtPos + vel * flightTime,
                Hp = target.Hp,
                MaxHp = target.MaxHp,
                Shield = target.Shield,
                MaxShield = target.MaxShield,
                DistanceMeters = tgtDist,
                PlanetId = "",
                IsSpaceMonster = true,
                SpaceMonsterSpeciesId = target.Species.SpeciesId,
                SpaceMonsterLevel = target.Level,
                SpaceMonsterThreatTier = (int)target.Species.ThreatTier,
                ActiveSkillIndex = target.CastingSkillIndex,
                ActiveSkillCast01 = cast01,
                Skill0Cooldown01 = cd0,
                Skill1Cooldown01 = cd1,
                Skill2Cooldown01 = cd2,
                AccentHex = target.Species.PrimaryHex
            };
            return true;
        }

        private bool TryCycleLockedSpaceMonster(Vector3 playerPos)
        {
            var cands = new List<int>(8);
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                if (Vector3.Distance(m.Root.position, playerPos) <= SpaceMonsterTargetLockRange)
                    cands.Add(i);
            }
            if (cands.Count == 0) { _lockedSpaceMonsterIndex = -1; return false; }

            cands.Sort((a, b) => Vector3.Distance(_spaceMonsters[a].Root.position, playerPos)
                .CompareTo(Vector3.Distance(_spaceMonsters[b].Root.position, playerPos)));
            int curPos = cands.IndexOf(_lockedSpaceMonsterIndex);
            _lockedSpaceMonsterIndex = cands[(curPos + 1) % cands.Count];
            var sel = _spaceMonsters[_lockedSpaceMonsterIndex];
            float d = Vector3.Distance(sel.Root.position, playerPos);
            OnToastMessage?.Invoke(TLocal(
                $"Alvo travado: {sel.Species.NamePt} ({d:0} m)",
                $"Target locked: {sel.Species.NameEn} ({d:0} m)"));
            return true;
        }

        private Transform TryGetSpaceMonsterLockTransform()
        {
            var m = TryGetLockedSpaceMonster();
            return m != null ? m.Root : null;
        }

        internal SpaceMonsterEntity TryGetLockedSpaceMonster()
        {
            if (_lockedSpaceMonsterIndex >= 0 && _lockedSpaceMonsterIndex < _spaceMonsters.Count)
            {
                var m = _spaceMonsters[_lockedSpaceMonsterIndex];
                if (m != null && m.IsAlive && m.Root != null)
                    return m;
            }
            return null;
        }

        private void AppendSpaceMonsterStarMapBlips(List<StarMapEnemyBlip> into)
        {
            if (into == null) return;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                Vector3 p = m.Root.position - SpaceOriginOffset;
                into.Add(new StarMapEnemyBlip
                {
                    X = p.x,
                    Z = p.z,
                    IsBoss = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss,
                    IsRoamer = true,
                    IsSpaceMonster = true,
                    AccentHex = m.Species.PrimaryHex
                });
            }
        }

        private Texture2D LoadSmSigilTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return _shockwaveRingTex ?? CreateSoftSpaceDustTexture();
            if (_smSigilTextureCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) tex = _shockwaveRingTex ?? CreateSoftSpaceDustTexture();
            _smSigilTextureCache[resourcePath] = tex;
            return tex;
        }

        private static bool IsUsableUrpShader(Shader sh)
        {
            return sh != null
                && sh.isSupported
                && !string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);
        }

        private static Shader ResolveSmAdditiveShader()
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (IsUsableUrpShader(sh)) return sh;
            sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (IsUsableUrpShader(sh)) return sh;
            return null;
        }

        private static Material CreateConfiguredSmAdditiveMaterial(Color c)
        {
            var sh = ResolveSmAdditiveShader();
            if (sh == null) return null;

            var mat = new Material(sh) { hideFlags = HideFlags.DontSave };
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_BLENDMODE_ADD");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
            mat.renderQueue = (int)RenderQueue.Transparent;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            return mat;
        }

        private static void SetMaterialAlphaBoth(Material mat, float alpha)
        {
            if (mat == null) return;
            float a = Mathf.Clamp01(alpha);
            if (mat.HasProperty("_BaseColor"))
            {
                Color c = mat.GetColor("_BaseColor");
                c.a = a;
                mat.SetColor("_BaseColor", c);
            }
            if (mat.HasProperty("_Color"))
            {
                Color c = mat.GetColor("_Color");
                c.a = a;
                mat.SetColor("_Color", c);
            }
        }

        private static Material CreateSmAdditiveTexMaterial(Texture2D tex, Color col, float mult)
        {
            Color c = col * mult;
            c.a = Mathf.Clamp01(col.a <= 0f ? 0.85f : col.a);
            var mat = CreateConfiguredSmAdditiveMaterial(c);
            if (mat == null) return null;
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            return mat;
        }

        private static Material CreateSmAdditiveColorMaterial(Color col, float mult)
        {
            Color c = new Color(col.r * mult, col.g * mult, col.b * mult, Mathf.Clamp01(col.a));
            return CreateConfiguredSmAdditiveMaterial(c);
        }

        private static Color ParseSmHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c))
                return c;
            return fallback;
        }
    }
}
