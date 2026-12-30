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
        private const float SpaceMonsterTargetLockRange = 1150f;
        internal const float SpaceMonsterTelegraphMaxRange = 1150f;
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
            public float ReaggroCooldownTimer;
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
            public float BaseAuraIntensity;
            public GameObject CastSigilGo;
            public Material CastSigilMat;
        }

        private sealed class SpaceMonsterProjectileVfx
        {
            public GameObject Go;
            public GameObject VisualChild;
            public TrailRenderer Trail;
            public float BaseTrailWidth;
            public Vector3 OriginWorldPos;
            public float MaxTravelDist;
            public float MaxHomingRange;
            public float MaxHomingAge;
            public bool HomingBroken;
            public bool SkipSourceDistanceCheck;
            public Vector3 Velocity;
            public float Speed;
            public float TurnRate;
            public float LifeRemaining;
            public float Age;
            public float Damage;
            public float ShieldPierce01;
            public float HitRadius;
            public bool Homing;
            public Vector3 SpinEulerPerSec;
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
            public Transform CoreTf;
            public Transform CoreCounterTf;
            public Transform SheathTf;
            public Transform SheathCounterTf;
            public Material CoreMat;
            public Material SheathMat;
            public Color CoreBaseHdr;
            public Color GlowBaseHdr;
            public Color OuterBaseHdr;
            public Color SheathGlowBaseHdr;
            public Color SheathOuterBaseHdr;
            public float CoreBaseRadiusScale;
            public float SheathBaseRadiusScale;
            public SpaceMonsterEntity Source;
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
            public float OuterPeakAlpha;
            public float InnerPeakAlpha;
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
            public Color CoreBaseHdr;
            public Color GlowBaseHdr;
            public Color OuterBaseHdr;
            public SpaceMonsterEntity Source;
            public float MaxRange;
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

        private sealed class SpaceMonsterShockwaveVfx
        {
            public Vector3 OriginWorldPos;
            public SpaceMonsterEntity Source;
            public float StartRadius;
            public float MaxRadius;
            public float PrevRadius;
            public float Age;
            public float Duration;
            public bool HitPlayer;
            public float Damage;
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
            public float InitialDelay;
            public float DelayRemaining;
            public float MaxScale;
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
            public float StrengthScale = 1f;
            public Vector3 PullAnchorWorldPos;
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
        private readonly List<SpaceMonsterShockwaveVfx> _smShockwaves = new List<SpaceMonsterShockwaveVfx>(8);
        private readonly List<SpaceMonsterDelayedVolley> _smDelayedVolleys = new List<SpaceMonsterDelayedVolley>(16);

        private readonly List<SpaceMonsterDebuffEntry> _activeMonsterDebuffs = new List<SpaceMonsterDebuffEntry>(8);
        private readonly List<SpacePlayerMonsterDebuffSnapshot> _activeMonsterDebuffSnapshots = new List<SpacePlayerMonsterDebuffSnapshot>(8);
        private readonly Dictionary<string, Texture2D> _smSigilTextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Mesh> _smVfxMeshCache = new Dictionary<string, Mesh>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Texture2D> _smVfxTexCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Material> _smVfxSharedMatCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private MaterialPropertyBlock _smProjMpb;
        private Mesh _smCachedFeatherVaneMesh;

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

        private void ClearAllActiveSpaceMonsterSkillVfx()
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

            _smShockwaves.Clear();
        }

        private void AbortMonsterCast(SpaceMonsterEntity m)
        {
            if (m == null) return;
            bool wasCasting = m.CastingSkillIndex >= 0;
            m.CastingSkillIndex = -1;
            m.CastElapsed = 0f;
            m.PostCastFadeTimer = 0f;
            if (m.CastSigilGo != null && m.CastSigilGo.activeSelf)
                m.CastSigilGo.SetActive(false);
            if (_smLastCastingIdx == m.Index)
            {
                _smLastCastingIdx = -1;
                _smPostCastFadeTimer = 0f;
                ActiveSpaceMonsterTelegraph = default;
            }
            if (wasCasting && m.IsAlive)
                m.AnimDriver?.SetState(SpaceMonsterAnimState.Idle);
        }

        private void ResetMonsterCombatAndCastState(SpaceMonsterEntity m, bool keepReturningHome)
        {
            if (m == null) return;
            m.InCombat = false;
            m.Loco.InCombat = false;
            if (!keepReturningHome)
            {
                m.Loco.IsReturningHome = false;
                m.ReaggroCooldownTimer = 0f;
            }
            m.AggroHoldTimer = 0f;
            m.LastAttackerAllyTimer = 0f;
            m.LastAttackerAllyIndex = -1;
            m.AttackingMothership = false;
            m.PlayerTagged = false;
            if (m.LungeTimer > 0f)
                m.Loco.Velocity = CosmicVec3.Zero;
            m.LungeTimer = 0f;
            m.LungeHitDone = true;
            m.ActiveLungeSkill = null;
            AbortMonsterCast(m);
        }

        private void ClearSpaceMonsters()
        {
            ClearAllActiveSpaceMonsterSkillVfx();

            foreach (var kv in _smVfxSharedMatCache)
                if (kv.Value != null) SafeDestroy(kv.Value);
            _smVfxSharedMatCache.Clear();

            if (_smCachedFeatherVaneMesh != null)
            {
                SafeDestroy(_smCachedFeatherVaneMesh);
                _smCachedFeatherVaneMesh = null;
            }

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
            ClearAllActiveSpaceMonsterSkillVfx();
            _activeMonsterDebuffs.Clear();
            _activeMonsterDebuffSnapshots.Clear();
            _activeSpaceMonsterTelegraph = default;
            _smLastTelegraphSnap = default;
            _smLastCastingIdx = -1;
            _smPostCastFadeTimer = 0f;
            _lockedSpaceMonsterIndex = -1;
            for (int i = 0; i < _spaceMonsters.Count; i++)
                ResetMonsterCombatAndCastState(_spaceMonsters[i], keepReturningHome: false);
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
            float baseAuraIntensity = def.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 2.4f : 1.5f;
            auraLight.intensity = baseAuraIntensity;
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
                ReaggroCooldownTimer = 0f,
                Root = rootGo.transform,
                VisualGo = visualGo,
                AnimDriver = driver,
                PrimaryColor = pri,
                SecondaryColor = sec,
                AuraLight = auraLight,
                BaseAuraIntensity = baseAuraIntensity,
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
                    PreferredCombatRange = def.PreferredCombatRangeMeters,
                    HomePosition = sp.Position,
                    MaxLeashRadius = SpaceMonsterMovementRules.ComputeHomeLeashRadius(def.AggroRangeMeters),
                    IsReturningHome = false
                }
            };
            for (int s = 0; s < 3; s++)
                entity.SkillCooldowns[s] = 2.5f + s * 1.8f;

            if (driver != null) driver.TriggerSpawn();
            PlaySpaceMonsterCueIfAudible(entity, MysticMonsterAction.Spawn, maxVol: 0.55f, maxDist: 1100f, minCooldownSec: 1.0f);
            return entity;
        }

        private void PlaySpaceMonsterCueIfAudible(SpaceMonsterEntity m, MysticMonsterAction action, float maxVol, float maxDist, float minCooldownSec)
        {
            if (m == null || m.Species == null || m.Root == null || _shipRoot == null) return;
            float dist = Vector3.Distance(m.Root.position, _shipRoot.transform.position);
            if (dist > maxDist) return;
            float vol = Mathf.Lerp(maxVol, maxVol * 0.25f, Mathf.Clamp01(dist / Mathf.Max(1f, maxDist)));
            MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, action, m.Root.position, vol, minCooldownSec);
        }

        private void ClampSpaceMonsterPosition(ref CosmicVec3 pos, float clearanceRadius)
        {
            float maxY = SpaceMonsterMovementRules.MaxVerticalOffsetMeters;
            if (pos.Y > maxY) pos.Y = maxY;
            else if (pos.Y < -maxY) pos.Y = -maxY;

            for (int kz = 0; kz < _spaceMonsterKeepOutZones.Count; kz++)
            {
                var z = _spaceMonsterKeepOutZones[kz];
                float minClear = z.Radius + clearanceRadius;
                float dx = pos.X - z.Center.X;
                float dy = pos.Y - z.Center.Y;
                float dz = pos.Z - z.Center.Z;
                float dSq = dx * dx + dy * dy + dz * dz;
                if (dSq < minClear * minClear)
                {
                    if (dSq < 0.0001f)
                    {
                        dx = 1f;
                        dy = 0f;
                        dz = 0f;
                        dSq = 1f;
                    }
                    float inv = 1f / Mathf.Sqrt(dSq);
                    pos = new CosmicVec3(
                        z.Center.X + dx * inv * minClear,
                        Mathf.Clamp(z.Center.Y + dy * inv * minClear, -maxY, maxY),
                        z.Center.Z + dz * inv * minClear);
                }
            }
        }

        private static float ComputeMonsterEffectScale(SpaceMonsterEntity m)
        {
            if (m == null || m.Species == null) return 1f;
            float lvScale = 1f + Mathf.Max(0, m.Level - m.Species.MinLevel) * 0.018f;
            float spRatio = Mathf.Max(0.5f, m.Species.SkillPower / 58f);
            return Mathf.Clamp(spRatio * lvScale, 0.75f, 4.2f);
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

        private static bool IsSegmentBlockedByMothership(Vector3 a, Vector3 b, bool hasMothership, Vector3 msWorld)
        {
            if (!hasMothership) return false;
            float hullRadSq = SpaceMonsterMothershipHullRadius * SpaceMonsterMothershipHullRadius;
            if ((a - msWorld).sqrMagnitude <= hullRadSq || (b - msWorld).sqrMagnitude <= hullRadSq)
                return true;
            Vector3 seg = b - a;
            float segLen = seg.magnitude;
            if (segLen <= 0.001f) return false;
            return TryIntersectRaySphere(a, seg / segLen, msWorld, SpaceMonsterMothershipHullRadius, segLen, out _, out _, out _);
        }

        private static float ComputeRetaliationMaxRange(SpaceMonsterSpeciesDef species)
        {
            float aggro = species != null ? species.AggroRangeMeters : 600f;
            return Mathf.Min(SpaceMonsterTelegraphMaxRange, aggro * 1.50f);
        }

        private void TickSpaceMonstersAndCombat(float dt, bool readLiveInput)
        {
            if (_spaceMonsters.Count == 0 || _shipRoot == null || _worldRoot == null) return;

            bool invuln = InvulnerabilityGuard.IsInvulnerable;
            bool worldCombatBlocked = invuln || _isSpaceShipDead;
            bool warpDropped = PhysicsWorld != null && PhysicsWorld.Ship != null
                && EnemyWarpAggroRules.MustDropTarget(PhysicsWorld.Ship.WarpActive, _enemyReacquireCooldown);
            bool blockPlayerCombat = worldCombatBlocked || warpDropped || _spawnGraceTimer > 0f;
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
                    if (m == null || !m.IsAlive || m.Loco.IsReturningHome || m.CastingSkillIndex < 0) continue;
                    var sk = m.Species.GetSkill(m.CastingSkillIndex);
                    float maxTeleDist = sk != null
                        ? Mathf.Min(sk.RangeMeters * 1.08f, SpaceMonsterTelegraphMaxRange)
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
                float distFromHome = CosmicVec3.Distance(m.Loco.Position, m.Loco.HomePosition);
                bool withinHomeLeash = m.Loco.MaxLeashRadius <= 0f || distFromHome <= m.Loco.MaxLeashRadius;
                float retalMaxRange = ComputeRetaliationMaxRange(m.Species);

                if (m.ReaggroCooldownTimer > 0f)
                    m.ReaggroCooldownTimer = Mathf.Max(0f, m.ReaggroCooldownTimer - dt);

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
                bool wantPlayerCombat = false;
                CosmicVec3 retaliateLocalPos = CosmicVec3.Zero;

                if (m.Loco.IsReturningHome)
                {
                    ResetMonsterCombatAndCastState(m, keepReturningHome: true);
                    m.Loco.WanderTarget = m.Loco.HomePosition;
                    m.Loco.WanderTimer = 99f;
                }
                else if (m.ReaggroCooldownTimer > 0f)
                {
                    // Cooldown apos desengaje por leash: ignora auto-aggro (jogador, aliados e Nave-Mae)
                    m.AggroHoldTimer = 0f;
                    m.LastAttackerAllyTimer = 0f;
                    m.LastAttackerAllyIndex = -1;
                    m.AttackingMothership = false;
                    if (m.InCombat || m.CastingSkillIndex >= 0 || m.LungeTimer > 0f)
                        ResetMonsterCombatAndCastState(m, keepReturningHome: true);
                }
                else
                {
                    if (m.LastAttackerAllyTimer > 0f)
                    {
                        if (!withinHomeLeash)
                        {
                            m.LastAttackerAllyTimer = 0f;
                            m.LastAttackerAllyIndex = -1;
                            m.AttackingMothership = false;
                            m.Loco.IsReturningHome = true;
                            m.ReaggroCooldownTimer = SpaceMonsterMovementRules.DisengageReaggroCooldownSec;
                            ResetMonsterCombatAndCastState(m, keepReturningHome: true);
                            m.Loco.WanderTarget = m.Loco.HomePosition;
                            m.Loco.WanderTimer = 99f;
                        }
                        else if (m.AttackingMothership)
                        {
                            if (hasMothership && Vector3.Distance(ToV3(m.Loco.Position), msLocal) <= retalMaxRange)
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
                                 && Vector3.Distance(ToV3(m.Loco.Position), allyLocal) <= retalMaxRange)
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

                    if (!m.Loco.IsReturningHome)
                    {
                        if (m.AggroHoldTimer > 0f) m.AggroHoldTimer = Mathf.Max(0f, m.AggroHoldTimer - dt);
                        if (blockPlayerCombat)
                        {
                            m.AggroHoldTimer = 0f;
                            wantPlayerCombat = false;
                        }
                        else
                        {
                            bool wasChasingPlayer = m.InCombat && !retaliating;
                            bool leashBroken = SpaceMonsterMovementRules.ShouldDisengageByLeash(
                                m.Loco.Position, m.Loco.HomePosition, m.Loco.MaxLeashRadius,
                                playerLocalPos, m.Species.AggroRangeMeters);
                            if (leashBroken)
                            {
                                m.AggroHoldTimer = 0f;
                                wantPlayerCombat = false;
                                if (wasChasingPlayer || !withinHomeLeash)
                                {
                                    m.Loco.IsReturningHome = true;
                                    m.ReaggroCooldownTimer = SpaceMonsterMovementRules.DisengageReaggroCooldownSec;
                                    ResetMonsterCombatAndCastState(m, keepReturningHome: true);
                                    retaliating = false;
                                    m.Loco.WanderTarget = m.Loco.HomePosition;
                                    m.Loco.WanderTimer = 99f;
                                }
                            }
                            else
                            {
                                wantPlayerCombat = distToPlayer <= m.Species.AggroRangeMeters || m.AggroHoldTimer > 0f;
                            }
                        }
                    }
                }

                bool wantCombat = !m.Loco.IsReturningHome && m.ReaggroCooldownTimer <= 0f && (retaliating || wantPlayerCombat);
                m.InCombat = wantCombat;
                m.Loco.InCombat = wantCombat;
                m.Loco.CombatTargetPos = retaliating ? retaliateLocalPos : playerLocalPos;

                CosmicVec3 antiClump = SpaceMonsterMovementRules.ComputeAntiClumpRepulsion(k, _smScratchPositions, _smScratchSepRadii);

                if ((blockPlayerCombat || m.Loco.IsReturningHome) && m.LungeTimer > 0f)
                {
                    m.LungeTimer = 0f;
                    m.LungeHitDone = true;
                    m.ActiveLungeSkill = null;
                    m.Loco.Velocity = CosmicVec3.Zero;
                }

                if (m.LungeTimer > 0f)
                {
                    // Avanco rapido de LungeAmbush respeitando keep-outs planetarios/solares/buracos negros
                    m.LungeTimer = Mathf.Max(0f, m.LungeTimer - dt);
                    m.Loco.Velocity = CosmicVec3.Zero;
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
                            if (dSq < 0.0001f)
                            {
                                dx = 1f;
                                dy = 0f;
                                dz = 0f;
                                dSq = 1f;
                            }
                            float inv = 1f / Mathf.Sqrt(dSq);
                            candidatePos = new CosmicVec3(
                                z.Center.X + dx * inv * minClear,
                                z.Center.Y + dy * inv * minClear,
                                z.Center.Z + dz * inv * minClear);
                            blockedByKeepOut = true;
                        }
                    }
                    float maxY = SpaceMonsterMovementRules.MaxVerticalOffsetMeters;
                    candidatePos.Y = Mathf.Clamp(candidatePos.Y, -maxY, maxY);
                    m.Loco.Position = candidatePos;
                    if (blockedByKeepOut)
                    {
                        m.LungeTimer = 0f;
                        m.Loco.Velocity = CosmicVec3.Zero;
                    }
                    m.Loco.Forward = new CosmicVec3(m.LungeDir.x, m.LungeDir.y, m.LungeDir.z).Normalized;

                    if (!blockPlayerCombat && !m.LungeHitDone && m.ActiveLungeSkill != null)
                    {
                        Vector3 monsterWorldPos = ToV3(m.Loco.Position) + SpaceOriginOffset;
                        float hitD = Vector3.Distance(monsterWorldPos, playerWorldPos);
                        if (hitD <= m.Species.HitRadiusMeters + 22f
                            && !IsSegmentBlockedByMothership(monsterWorldPos, playerWorldPos, hasMothership, msWorld))
                        {
                            m.LungeHitDone = true;
                            float dmg = ComputeSpaceMonsterSkillDamage(m, m.ActiveLungeSkill);
                            ApplySpaceMonsterDamageToPlayer(dmg, m.ActiveLungeSkill.ShieldPierce01, playerWorldPos,
                                m.PrimaryColor, m.ActiveLungeSkill.StatusEffect, m.ActiveLungeSkill.StatusDurationSec,
                                m.ActiveLungeSkill.IconResourcePath, m.ActiveLungeSkill.PrimaryHex, m);
                            if (_isSpaceShipDead) return;
                            SpawnSpaceExplosion(playerWorldPos, scale: 1.55f, isBossExplosion: m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss);
                        }
                    }
                }
                else
                {
                    // StepMonsterLocomotion ja aplica ReturnToHomeSpeedMultiplier (1.15x) quando returningHome == true.
                    float speedMult = m.Loco.IsReturningHome
                        ? 1.0f
                        : (!blockPlayerCombat && m.CastingSkillIndex >= 0 ? 0.42f : 1.0f);
                    m.Loco.MaxSpeed = m.Species.MoveSpeed * speedMult;
                    bool wasReturningHome = m.Loco.IsReturningHome;
                    SpaceMonsterMovementRules.StepMonsterLocomotion(ref m.Loco, dt, antiClump, _spaceMonsterKeepOutZones, ref _smRngState);
                    if (wasReturningHome && !m.Loco.IsReturningHome)
                    {
                        m.Loco.WanderTimer = 0f;
                        m.ReaggroCooldownTimer = SpaceMonsterMovementRules.DisengageReaggroCooldownSec;
                    }
                }

                _smScratchPositions[k] = m.Loco.Position;
            }

            // 4. Separacao par-a-par garantida (nunca colapsa dois monstros no mesmo ponto!) + re-clamp Y/keep-outs
            SpaceMonsterMovementRules.EnforcePairwiseSeparation(_smScratchPositions, _smScratchSepRadii);
            for (int k = 0; k < _smScratchIndices.Count; k++)
            {
                var m = _spaceMonsters[_smScratchIndices[k]];
                CosmicVec3 clampedPos = _smScratchPositions[k];
                ClampSpaceMonsterPosition(ref clampedPos, m.Species != null ? m.Species.HitRadiusMeters : 24f);
                m.Loco.Position = clampedPos;
                if (m.Loco.IsReturningHome
                    && SpaceMonsterMovementRules.HasArrivedHome(m.Loco.Position, m.Loco.HomePosition, m.Loco.MaxLeashRadius))
                {
                    m.Loco.IsReturningHome = false;
                    m.Loco.WanderTimer = 0f;
                    m.ReaggroCooldownTimer = SpaceMonsterMovementRules.DisengageReaggroCooldownSec;
                }
            }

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

                // Regeneracao de bioescudo (acelerada se BarrierRegen ativo e escalada por nivel)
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
                    float regenRate = SpaceMonsterCatalog.ComputeScaledShieldRegen(m.Species, m.Level);
                    m.Shield = Mathf.Min(m.MaxShield, m.Shield + regenRate * dt);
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
                float distFromHomeNow = CosmicVec3.Distance(m.Loco.Position, m.Loco.HomePosition);
                bool withinHomeLeashNow = m.Loco.MaxLeashRadius <= 0f || distFromHomeNow <= m.Loco.MaxLeashRadius;
                float retalMaxRangeNow = ComputeRetaliationMaxRange(m.Species);
                if (!m.Loco.IsReturningHome && m.ReaggroCooldownTimer <= 0f && m.LastAttackerAllyTimer > 0f)
                {
                    if (!withinHomeLeashNow)
                    {
                        m.AttackingMothership = false;
                        m.LastAttackerAllyIndex = -1;
                        m.LastAttackerAllyTimer = 0f;
                    }
                    else if (m.AttackingMothership)
                    {
                        if (hasMothership && Vector3.Distance(ToV3(m.Loco.Position), msLocal) <= retalMaxRangeNow)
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
                             && Vector3.Distance(ToV3(m.Loco.Position), allyLocalNow) <= retalMaxRangeNow)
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
                else if (m.InCombat && m.CastingSkillIndex >= 0 && !blockPlayerCombat && !m.Loco.IsReturningHome)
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
                if (m.Loco.IsReturningHome)
                {
                    UpdateMonsterCastSigilVisual(m, false, 0f, cam, dt);
                }
                else if (retaliatingNow)
                {
                    if (m.CastingSkillIndex >= 0)
                        AbortMonsterCast(m);
                    UpdateMonsterCastSigilVisual(m, false, 0f, cam, dt);

                    if (m.AttackCooldown <= 0f && m.SpawnTimer <= 0f)
                    {
                        if (retaliatingMsNow)
                        {
                            FireSpaceMonsterRetaliationAtMothership(m, msWorld, worldCombatBlocked);
                            m.AttackCooldown = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 2.05f : 2.65f;
                        }
                        else if (retaliatingAllyNow)
                        {
                            FireSpaceMonsterRetaliationAtAlly(m, m.LastAttackerAllyIndex, retalTargetWorldPos, worldCombatBlocked);
                            m.AttackCooldown = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss ? 1.95f : 2.55f;
                        }
                    }
                }
                else if (m.CastingSkillIndex >= 0)
                {
                    if (blockPlayerCombat)
                    {
                        AbortMonsterCast(m);
                        UpdateMonsterCastSigilVisual(m, false, 0f, cam, dt);
                    }
                    else
                    {
                        var activeSkillDef = m.Species.GetSkill(m.CastingSkillIndex);
                        float maxCastDist = activeSkillDef != null
                            ? Mathf.Min(activeSkillDef.RangeMeters * 1.08f, SpaceMonsterTelegraphMaxRange)
                            : SpaceMonsterTelegraphMaxRange;
                        if (distToPlayer > maxCastDist)
                        {
                            AbortMonsterCast(m);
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
                                    if (!_isSpaceShipDead)
                                    {
                                        _smLastCastingIdx = m.Index;
                                        _smPostCastFadeTimer = SpaceMonsterPostCastFadeSec;
                                        _smLastTelegraphSnap = BuildTelegraphSnapshot(m, skIdx, skillDef, 1f, 1f, distToPlayer);
                                    }
                                }
                            }
                        }
                    }
                }
                else
                {
                    UpdateMonsterCastSigilVisual(m, false, 0f, cam, dt);

                    float maxStartDist = Mathf.Min(m.Species.AggroRangeMeters, SpaceMonsterTelegraphMaxRange);
                    if (!blockPlayerCombat && m.InCombat && m.SpawnTimer <= 0f && readLiveInput && distToPlayer <= maxStartDist)
                    {
                        float hpRatio = m.MaxHp > 0.1f ? m.Hp / m.MaxHp : 1f;
                        float shieldRatio = m.MaxShield > 0f ? m.Shield / m.MaxShield : 0f;
                        int pick = SpaceMonsterMovementRules.SelectNextReadySkill(
                            m.Species, hpRatio, distToPlayer, m.SkillCooldowns, anyOtherTelegraphing, ref _smRngState, shieldRatio);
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
                        else if (m.AttackCooldown <= 0f
                                 && distToPlayer <= Mathf.Max(420f, m.Species.PreferredCombatRangeMeters * 1.75f)
                                 && !IsSegmentBlockedByMothership(m.Root.position, playerWorldPos, hasMothership, msWorld))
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
                    float charge01 = !blockPlayerCombat && !retaliatingNow && !m.Loco.IsReturningHome && m.CastingSkillIndex >= 0
                        ? Mathf.Clamp01(m.CastElapsed / Mathf.Max(0.15f, m.CastDuration))
                        : 0f;
                    m.AnimDriver.TickAnimation(dt, speed01 > 0.14f, speed01, charge01, m.HitFlashTimer > 0f ? m.HitFlashTimer / 0.16f : 0f);
                }
            }

            // 6. Atualiza snapshot de telegrafia para o @sm-ui (re-le estado pos-execucao de skills)
            bool blockPlayerCombatNow = blockPlayerCombat || _isSpaceShipDead || _spawnGraceTimer > 0f;
            UpdateActiveTelegraphSnapshot(activeTelegraphMonsterIdx, playerWorldPos, dt, blockPlayerCombatNow);

            // 7. Tick VFX de skills (projeteis, feixes, zonas, correntes, ondas de choque, selos atrasados)
            TickSpaceMonsterSkillVfx(dt, playerWorldPos);

            // 8. Tick debuffs ativos no jogador
            TickSpacePlayerMonsterDebuffs(dt, playerWorldPos);
        }

        private void TickDeadSpaceMonster(SpaceMonsterEntity m, float dt, CosmicVec3 playerLocalPos)
        {
            if (m.DeathHideTimer > 0f)
            {
                m.DeathHideTimer -= dt;
                if (m.AuraLight != null)
                    m.AuraLight.intensity = m.BaseAuraIntensity * Mathf.Clamp01(m.DeathHideTimer / SpaceMonsterDeathPersistSec);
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
            m.ReaggroCooldownTimer = 0f;
            m.LastAttackerAllyIndex = -1;
            m.LastAttackerAllyTimer = 0f;
            m.AttackingMothership = false;
            m.PlayerTagged = false;
            m.BarrierRegenTimer = 0f;
            m.SpawnTimer = 1.55f;
            m.AttackCooldown = 2.0f;
            for (int s = 0; s < 3; s++) m.SkillCooldowns[s] = 2.5f + s * 1.8f;

            Vector3 radialDir = new Vector3(newPos.X, 0f, newPos.Z);
            Vector3 spawnFwd = radialDir.sqrMagnitude > 1f
                ? Vector3.Cross(Vector3.up, radialDir.normalized).normalized
                : Vector3.forward;
            if (spawnFwd.sqrMagnitude < 0.001f) spawnFwd = Vector3.forward;

            m.Loco.Position = newPos;
            m.Loco.Velocity = CosmicVec3.Zero;
            m.Loco.Forward = new CosmicVec3(spawnFwd.x, spawnFwd.y, spawnFwd.z).Normalized;
            m.Loco.WanderTarget = newPos;
            m.Loco.WanderTimer = 2f;
            m.Loco.HomePosition = newPos;
            m.Loco.MaxLeashRadius = SpaceMonsterMovementRules.ComputeHomeLeashRadius(m.Species.AggroRangeMeters);
            m.Loco.IsReturningHome = false;

            if (m.AuraLight != null)
                m.AuraLight.intensity = m.BaseAuraIntensity;
            if (m.Root != null)
            {
                m.Root.localPosition = ToV3(newPos);
                m.Root.rotation = Quaternion.LookRotation(spawnFwd, Vector3.up);
                m.Root.gameObject.SetActive(true);
            }
            if (m.AnimDriver != null)
                m.AnimDriver.ResetForRespawn();
            PlaySpaceMonsterCueIfAudible(m, MysticMonsterAction.Spawn, maxVol: 0.65f, maxDist: 1200f, minCooldownSec: 1.0f);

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

        private void UpdateActiveTelegraphSnapshot(int castingIdx, Vector3 playerWorldPos, float dt, bool blockPlayerCombat)
        {
            if (blockPlayerCombat)
            {
                _smPostCastFadeTimer = 0f;
                _smLastCastingIdx = -1;
                ActiveSpaceMonsterTelegraph = default;
                return;
            }

            if (castingIdx >= 0 && castingIdx < _spaceMonsters.Count)
            {
                var m = _spaceMonsters[castingIdx];
                if (m != null && m.IsAlive && !m.Loco.IsReturningHome && m.CastingSkillIndex >= 0)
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
                var lastSk = (lastM != null && lastM.Species != null)
                    ? lastM.Species.GetSkill(_smLastTelegraphSnap.SkillIndex)
                    : null;
                float maxFadeDist = lastSk != null
                    ? Mathf.Min(lastSk.RangeMeters * 1.10f, SpaceMonsterTelegraphMaxRange)
                    : SpaceMonsterTelegraphMaxRange;
                float fadeDist = (lastM != null && lastM.Root != null)
                    ? Vector3.Distance(lastM.Root.position, playerWorldPos)
                    : float.MaxValue;
                if (lastM == null || !lastM.IsAlive || !lastM.InCombat || lastM.Loco.IsReturningHome || lastM.Root == null || fadeDist > maxFadeDist)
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
                snap.DistanceMeters = fadeDist;
                snap.MonsterWorldPos = lastM.Root.position;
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
            if (m == null || !m.IsAlive || m.Root == null || m.Loco.IsReturningHome) return;
            if (m.AnimDriver != null) m.AnimDriver.TriggerAttack();
            if (m.Species != null)
                MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, MysticMonsterAction.Attack, m.Root.position, 0.85f);
            Vector3 origin = m.Root.position + m.Root.forward * (m.Species.HitRadiusMeters * 0.85f);
            Vector3 dir = (playerWorldPos - origin).normalized;
            float dmg = m.Species.Attack * (1f + (m.Level - m.Species.MinLevel) * 0.015f);
            const float boltSpeed = 122f;
            float maxTravel = Mathf.Max(420f, m.Species.PreferredCombatRangeMeters * 1.75f);
            float life = Mathf.Max(3.6f, (maxTravel / boltSpeed) + 0.5f);
            SpawnSmProjectile(m, origin, dir, speed: boltSpeed, dmg: dmg, pierce01: 0.1f, homing: false,
                turnRate: 0f, life: life, hitRad: 9f, scale: Mathf.Clamp(m.Species.ScaleMeters * 0.055f, 1.2f, 3.0f),
                priCol: m.PrimaryColor, secCol: m.SecondaryColor, status: SpaceMonsterStatusEffect.None, statusDur: 0f,
                iconPath: null, accentHex: m.Species.PrimaryHex,
                deliveryKind: SpaceMonsterSkillDelivery.HomingBarrage,
                uxArchetype: SpaceMonsterSkillUxArchetype.AbyssalLure,
                maxTravelDist: maxTravel, maxHomingRange: 0f, maxHomingAge: 0f, isBasicAttack: true);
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
            if (m == null || !m.IsAlive || m.Root == null || m.Species == null || m.Loco.IsReturningHome) return;

            Vector3 origin = m.Root.position + m.Root.forward * (m.Species.HitRadiusMeters * 0.85f);
            Vector3 toMs = msWorld - origin;
            float dist = toMs.magnitude;
            if (dist > ComputeRetaliationMaxRange(m.Species)) return;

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
            if (m == null || !m.IsAlive || m.Root == null || m.Species == null || m.Loco.IsReturningHome || _fleetEngine == null) return;

            Vector3 origin = m.Root.position + m.Root.forward * (m.Species.HitRadiusMeters * 0.85f);
            Vector3 toAlly = allyWorld - origin;
            float dist = toAlly.magnitude;
            if (dist > ComputeRetaliationMaxRange(m.Species)) return;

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
            if (m == null || !m.IsAlive || m.Root == null || m.Loco.IsReturningHome || sk == null) return;
            Color pri = ParseSmHex(sk.PrimaryHex, m.PrimaryColor);
            Color sec = ParseSmHex(sk.SecondaryHex, m.SecondaryColor);
            Vector3 origin = m.Root.position;
            if (m.Species != null)
                MysticAudioRuntimeService.PlayMonster(m.Species.SpeciesId, MysticMonsterAction.Skill, origin, sk.IsUltimate ? 1.0f : 0.90f);
            Vector3 toPlayer = playerWorldPos - origin;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 0.1f ? (toPlayer / dist) : m.Root.forward;
            float dmg = ComputeSpaceMonsterSkillDamage(m, sk);
            bool hasMothership = TryGetMothershipWorldCenter(out Vector3 msWorld);
            bool losBlocked = IsSegmentBlockedByMothership(origin, playerWorldPos, hasMothership, msWorld);
            float maxSkillDist = sk.RangeMeters * 1.15f;

            switch (sk.DeliveryKind)
            {
                case SpaceMonsterSkillDelivery.HomingBarrage:
                {
                    if (dist > maxSkillDist || losBlocked) break;
                    int count = sk.IsUltimate ? 5 : 3;
                    const float projSpeed = 108f;
                    float maxTravel = sk.RangeMeters * SpaceMonsterMovementRules.MaxTravelRangeFactor;
                    float maxHomingRange = sk.RangeMeters * SpaceMonsterMovementRules.MaxHomingRangeFactor;
                    float life = Mathf.Max(3.9f, (maxTravel / projSpeed) + 0.5f);
                    float turnRate = sk.IsUltimate ? 1.80f : 1.65f;
                    Vector3 muzzlePos = origin + m.Root.forward * (m.Species.HitRadiusMeters * 0.9f);
                    SpawnStarFlash(muzzlePos, pri, 2.2f, 0.16f, lightIntensity: 2.0f);
                    for (int i = 0; i < count; i++)
                    {
                        float spread = (i - (count - 1) * 0.5f) * 0.34f;
                        Vector3 launchDir = (dir + m.Root.right * spread + Vector3.up * (Mathf.Sin(i * 1.9f) * 0.22f)).normalized;
                        Color shotPri = i % 2 == 0 ? pri : Color.Lerp(pri, sec, 0.38f);
                        SpawnSmProjectile(m, muzzlePos, launchDir,
                            speed: projSpeed, dmg: dmg / Mathf.Max(1f, count * 0.72f), pierce01: sk.ShieldPierce01,
                            homing: true, turnRate: turnRate, life: life, hitRad: 11f,
                            scale: Mathf.Clamp(m.Species.ScaleMeters * 0.045f, 1.0f, 1.45f),
                            priCol: shotPri, secCol: sec, status: sk.StatusEffect, statusDur: sk.StatusDurationSec,
                            iconPath: sk.IconResourcePath, accentHex: sk.PrimaryHex,
                            deliveryKind: sk.DeliveryKind, uxArchetype: sk.UxArchetype,
                            maxTravelDist: maxTravel, maxHomingRange: maxHomingRange,
                            maxHomingAge: SpaceMonsterMovementRules.MaxHomingAgeSec, isBasicAttack: false);
                    }
                    break;
                }
                case SpaceMonsterSkillDelivery.SweepingBeam:
                {
                    if (dist > maxSkillDist || losBlocked) break;
                    SpawnSmSweepingBeam(m, sk, dir, pri, sec, dmg);
                    break;
                }
                case SpaceMonsterSkillDelivery.ShockwaveNova:
                {
                    float maxR = Mathf.Max(180f, sk.RangeMeters);
                    const float novaDur = 1.05f;
                    // UnitQuad tem vertices [-0.5..0.5], entao localScale = 2 * raio
                    SpawnSpaceShockwaveRing(origin, Quaternion.identity, pri, 12f, maxR * 2.0f, novaDur);
                    SpawnSpaceShockwaveRing(origin, Quaternion.Euler(78f, 25f, 0f), sec, 12f, maxR * 1.72f, 0.95f);
                    SpawnSpaceShockwaveRing(origin, Quaternion.Euler(-45f, 60f, 0f), Color.white, 8f, maxR * 1.32f, 0.68f);
                    _smShockwaves.Add(new SpaceMonsterShockwaveVfx
                    {
                        OriginWorldPos = origin,
                        Source = m,
                        StartRadius = 6f,
                        MaxRadius = maxR,
                        PrevRadius = 0f,
                        Age = 0f,
                        Duration = novaDur,
                        HitPlayer = false,
                        Damage = dmg,
                        ShieldPierce01 = sk.ShieldPierce01,
                        Status = sk.StatusEffect,
                        StatusDuration = sk.StatusDurationSec,
                        SkillIconPath = sk.IconResourcePath,
                        AccentHex = sk.PrimaryHex,
                        Color = pri
                    });
                    break;
                }
                case SpaceMonsterSkillDelivery.GravityTether:
                {
                    if (dist > maxSkillDist || losBlocked) break;
                    SpawnSmGravityTether(m, sk, pri, sec, dmg);
                    break;
                }
                case SpaceMonsterSkillDelivery.InkCloudZone:
                {
                    if (dist > maxSkillDist || losBlocked) break;
                    SpawnSmZoneVfx(m, sk, playerWorldPos, Mathf.Clamp(sk.RangeMeters * 0.28f, 85f, 185f), pri, sec, dmg * 0.26f);
                    break;
                }
                case SpaceMonsterSkillDelivery.LungeAmbush:
                {
                    if (dist > maxSkillDist || losBlocked) break;
                    m.Loco.Velocity = CosmicVec3.Zero;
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
                    if (dist > maxSkillDist || losBlocked) break;
                    int meteors = sk.IsUltimate ? 7 : 5;
                    float minMeteorR = SpaceMonsterMothershipHullRadius + 12f;
                    float maxTravel = Mathf.Max(380f, sk.RangeMeters * SpaceMonsterMovementRules.MaxTravelRangeFactor);
                    float meteorDmg = dmg / Mathf.Max(1f, meteors * 0.72f);
                    for (int i = 0; i < meteors; i++)
                    {
                        float ang = (i / (float)meteors) * Mathf.PI * 2f;
                        Vector3 offset = new Vector3(Mathf.Cos(ang) * 95f, 85f + (i % 3) * 38f, Mathf.Sin(ang) * 95f);
                        Vector3 start = playerWorldPos + offset + (origin - playerWorldPos).normalized * 90f;
                        if (hasMothership)
                        {
                            Vector3 fromMs = start - msWorld;
                            if (fromMs.sqrMagnitude < minMeteorR * minMeteorR)
                            {
                                Vector3 outDir = fromMs.sqrMagnitude > 0.01f ? fromMs.normalized : (origin - msWorld).normalized;
                                if (outDir.sqrMagnitude < 0.01f) outDir = Vector3.up;
                                start = msWorld + outDir * minMeteorR;
                            }
                        }
                        Vector3 mDir = (playerWorldPos - start).normalized;
                        float meteorSpeed = 94f + i * 8f;
                        float life = Mathf.Max(4.0f, (maxTravel / meteorSpeed) + 0.5f);
                        SpawnSmProjectile(m, start, mDir, speed: meteorSpeed, dmg: meteorDmg, pierce01: sk.ShieldPierce01,
                            homing: false, turnRate: 0f, life: life, hitRad: 15f, scale: 2.0f + (i % 3) * 0.55f,
                            priCol: i % 2 == 0 ? pri : sec, secCol: i % 2 == 0 ? sec : pri,
                            status: sk.StatusEffect, statusDur: sk.StatusDurationSec,
                            iconPath: sk.IconResourcePath, accentHex: sk.PrimaryHex,
                            deliveryKind: sk.DeliveryKind, uxArchetype: sk.UxArchetype,
                            maxTravelDist: maxTravel, maxHomingRange: 0f, maxHomingAge: 0f, isBasicAttack: false,
                            skipSourceDistCheck: true);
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
                    if (dist > maxSkillDist || losBlocked) break;
                    int petals = sk.IsUltimate ? 16 : 10;
                    const float petalSpeed = 112f;
                    float maxTravel = sk.RangeMeters * SpaceMonsterMovementRules.MaxTravelRangeFactor;
                    float maxHomingRange = sk.RangeMeters * SpaceMonsterMovementRules.MaxHomingRangeFactor;
                    float life = Mathf.Max(3.8f, (maxTravel / petalSpeed) + 0.5f);
                    float petalDmg = dmg / Mathf.Max(1f, petals * 0.72f);
                    for (int i = 0; i < petals; i++)
                    {
                        float ang = (i / (float)petals) * Mathf.PI * 2f;
                        Vector3 spawnPos = origin + new Vector3(Mathf.Cos(ang) * m.Species.HitRadiusMeters * 1.2f, Mathf.Sin(ang * 2f) * 14f, Mathf.Sin(ang) * m.Species.HitRadiusMeters * 1.2f);
                        Vector3 pDir = ((playerWorldPos - spawnPos).normalized + new Vector3(-Mathf.Sin(ang), 0.1f, Mathf.Cos(ang)) * 0.28f).normalized;
                        SpawnSmProjectile(m, spawnPos, pDir, speed: petalSpeed, dmg: petalDmg, pierce01: sk.ShieldPierce01,
                            homing: true, turnRate: 1.70f, life: life, hitRad: 11f, scale: sk.IsUltimate ? 1.15f : 0.95f,
                            priCol: i % 2 == 0 ? pri : sec, secCol: i % 2 == 0 ? sec : pri,
                            status: sk.StatusEffect, statusDur: sk.StatusDurationSec,
                            iconPath: sk.IconResourcePath, accentHex: sk.PrimaryHex,
                            deliveryKind: sk.DeliveryKind, uxArchetype: sk.UxArchetype,
                            maxTravelDist: maxTravel, maxHomingRange: maxHomingRange,
                            maxHomingAge: SpaceMonsterMovementRules.MaxHomingAgeSec, isBasicAttack: false);
                    }
                    SpawnSpaceShockwaveRing(origin, Quaternion.LookRotation(dir), pri, 8f, m.Species.ScaleMeters * 2.4f, 1.25f);
                    break;
                }
                case SpaceMonsterSkillDelivery.SixSealVolley:
                {
                    if (dist > maxSkillDist || losBlocked) break;
                    Camera cam = FlightCamera != null ? FlightCamera : Camera.main;
                    const int sealCount = 6;
                    float sealDmg = dmg / Mathf.Max(1f, sealCount * 0.72f);
                    for (int i = 0; i < sealCount; i++)
                    {
                        float ang = (i / (float)sealCount) * Mathf.PI * 2f;
                        Vector3 localOff = new Vector3(Mathf.Cos(ang) * (m.Species.HitRadiusMeters * 1.45f), Mathf.Sin(ang) * (m.Species.HitRadiusMeters * 1.1f), m.Species.HitRadiusMeters * 0.7f);
                        Color sealCol = i % 2 == 0 ? pri : sec;
                        var sealMat = CreateSmAdditiveTexMaterial(LoadSmSigilTexture(SpaceMonsterCatalog.SigilVoid), new Color(sealCol.r, sealCol.g, sealCol.b, 0.0f), 2.2f);
                        var sealGo = CreateMeshVisualObject("HierophantSeal", _worldRoot, GetOrCreateUnitQuadMesh(), sealMat);
                        sealGo.transform.position = origin + m.Root.rotation * localOff;
                        sealGo.transform.localScale = Vector3.one * (18f * 0.55f);
                        if (cam != null)
                        {
                            Vector3 toCam = cam.transform.position - sealGo.transform.position;
                            if (toCam.sqrMagnitude > 0.0001f)
                                sealGo.transform.rotation = Quaternion.LookRotation(-toCam.normalized, cam.transform.up);
                        }
                        float delay = 0.22f + i * 0.16f;
                        _smDelayedVolleys.Add(new SpaceMonsterDelayedVolley
                        {
                            Source = m,
                            Skill = sk,
                            SealGo = sealGo,
                            SealMat = sealMat,
                            LocalOffset = localOff,
                            InitialDelay = delay,
                            DelayRemaining = delay,
                            MaxScale = 18f,
                            Speed = sk.IsUltimate ? 148f : 122f,
                            Damage = sealDmg,
                            Color = sealCol
                        });
                    }
                    break;
                }
            }
        }

        private void SpawnSmProjectile(
            SpaceMonsterEntity src, Vector3 worldPos, Vector3 dir, float speed, float dmg, float pierce01,
            bool homing, float turnRate, float life, float hitRad, float scale, Color priCol, Color secCol,
            SpaceMonsterStatusEffect status, float statusDur, string iconPath, string accentHex,
            SpaceMonsterSkillDelivery deliveryKind, SpaceMonsterSkillUxArchetype uxArchetype,
            float maxTravelDist, float maxHomingRange, float maxHomingAge, bool isBasicAttack,
            bool skipSourceDistCheck = false)
        {
            if (_worldRoot == null) return;
            var root = new GameObject("SmProjectile");
            root.transform.SetParent(_worldRoot, true);
            root.transform.position = worldPos;
            Vector3 safeDir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
            root.transform.rotation = Quaternion.LookRotation(safeDir, Vector3.up);

            var visualChild = new GameObject("Visual");
            visualChild.transform.SetParent(root.transform, false);

            Vector3 spinEuler = Vector3.zero;
            float trailTime = 0.20f;
            float trailStartWidth = 0.48f;
            string trailTexPath = "Textures/VFX/Laser/vfx_laser_beam_core_tile";

            if (!isBasicAttack && uxArchetype == SpaceMonsterSkillUxArchetype.CelestialFeather && deliveryKind == SpaceMonsterSkillDelivery.HomingBarrage)
            {
                // Pluma celestial simetrica: duas laminas cruzadas afiladas + eixo central vfx_shard_spike (sem arco deformado)
                Color featherPri = new Color(0.48f, 0.38f, 1.0f, 1.0f); // #7B61FF
                Color featherSec = new Color(0.16f, 0.96f, 0.60f, 1.0f); // #2AF598
                priCol = Color.Lerp(featherPri, priCol, 0.35f);
                secCol = Color.Lerp(featherSec, secCol, 0.35f);

                Mesh vaneMesh = GetOrCreateCachedFeatherVaneMesh();
                Mesh spikeMesh = LoadSmVfxMesh("Models/VFX/vfx_shard_spike");
                Material quillMat = GetOrCreateSharedSmRibbonMat(
                    "feather_quill", "Textures/VFX/Laser/vfx_laser_beam_core_tile", "Textures/VFX/vfx_02_voronoi_energy",
                    additiveMix: 0.72f, emissionPower: 1.65f, alpha: 0.90f, maxOpacity: 0.80f,
                    verticalFade: new Vector4(0.18f, 0.18f, 0.08f, 1.0f),
                    scroll: new Vector4(-1.25f, 0.0f, -0.55f, 0.35f));

                float featherLen = Mathf.Clamp(4.6f * scale, 4.2f, 5.8f);
                float vaneWidth = Mathf.Clamp(0.92f * scale, 0.78f, 1.25f);

                if (vaneMesh != null)
                {
                    var vaneGo = CreateMeshVisualObject("FeatherVane", visualChild.transform, vaneMesh, quillMat);
                    vaneGo.transform.localRotation = Quaternion.identity;
                    vaneGo.transform.localScale = new Vector3(vaneWidth, vaneWidth, featherLen);
                    vaneGo.transform.localPosition = new Vector3(0f, 0f, -featherLen * 0.5f);
                    ApplySmProjectileMpb(vaneGo.GetComponent<MeshRenderer>(), priCol, secCol, Color.Lerp(priCol, Color.white, 0.45f) * 1.55f);
                }
                if (spikeMesh != null)
                {
                    // vfx_shard_spike bounds: X[-0.24, 0.24], Y[-0.208, 0.208], Z[0, 1.35] (ponta em +Z)
                    var rachisGo = CreateMeshVisualObject("FeatherRachis", visualChild.transform, spikeMesh, quillMat);
                    rachisGo.transform.localRotation = Quaternion.identity;
                    float rachisW = 0.16f * scale;
                    float rachisH = 0.12f * scale;
                    float rachisLen = featherLen * 1.04f;
                    rachisGo.transform.localScale = new Vector3(rachisW / 0.48f, rachisH / 0.416f, rachisLen / 1.35f);
                    rachisGo.transform.localPosition = new Vector3(0f, 0f, -featherLen * 0.5f);
                    ApplySmProjectileMpb(rachisGo.GetComponent<MeshRenderer>(), secCol, priCol, Color.white * 1.65f);
                }

                spinEuler = new Vector3(0f, 0f, 160f);
                trailTime = 0.22f;
                trailStartWidth = 0.56f;
                trailTexPath = "Textures/VFX/Laser/vfx_laser_beam_core_tile";
            }
            else if (!isBasicAttack && deliveryKind == SpaceMonsterSkillDelivery.PetalVortex)
            {
                Mesh petalMesh = LoadSmVfxMesh("Models/VFX/vfx_petal_lotus_bloom") ?? GetOrCreateUnitQuadMesh();
                Material petalMat = GetOrCreateSharedSmRibbonMat(
                    "petal_lotus", "Textures/VFX/Laser/vfx_laser_beam_plasma_tile", "Textures/VFX/vfx_02_voronoi_energy",
                    additiveMix: 0.65f, emissionPower: 1.55f, alpha: 0.88f, maxOpacity: 0.78f,
                    verticalFade: new Vector4(0.06f, 0.06f, 0.06f, 0.0f),
                    scroll: new Vector4(0.55f, 0.25f, -0.35f, 0.42f));
                var petalGo = CreateMeshVisualObject("PetalLotus", visualChild.transform, petalMesh, petalMat);
                float petalDiam = Mathf.Clamp(scale * 2.08f, 1.8f, 2.6f);
                float s = petalDiam / 2.08f;
                petalGo.transform.localScale = Vector3.one * s;
                ApplySmProjectileMpb(petalGo.GetComponent<MeshRenderer>(), priCol, secCol, Color.Lerp(priCol, Color.white, 0.5f) * 1.5f);

                spinEuler = new Vector3(0f, 150f, 220f);
                trailTime = 0.18f;
                trailStartWidth = 0.42f;
                trailTexPath = "Textures/VFX/Laser/vfx_laser_beam_plasma_tile";
            }
            else if (!isBasicAttack && deliveryKind == SpaceMonsterSkillDelivery.MeteorSwarm)
            {
                Mesh rockMesh = LoadSmVfxMesh("Models/VFX/vfx_meteor_rock_faceted") ?? GetOrCreateCachedSmoothSphereMesh(10, 8);
                float rockDiam = Mathf.Clamp(scale * 1.18f, 2.2f, 3.8f);
                float s = rockDiam / 1.18f;

                Material rockMat = GetOrCreateSharedSmRockMat();
                if (rockMat != null)
                {
                    var coreRock = CreateMeshVisualObject("MeteorRock", visualChild.transform, rockMesh, rockMat);
                    coreRock.transform.localScale = Vector3.one * s;
                }
                Material shellMat = GetOrCreateSharedSmFresnelMat("meteor_fresnel", "Textures/VFX/vfx_02_voronoi_energy", 2.1f, 2.0f, 0.85f);
                if (shellMat != null)
                {
                    var shell = CreateMeshVisualObject("MeteorCorona", visualChild.transform, rockMesh, shellMat);
                    shell.transform.localScale = Vector3.one * (s * 1.09f);
                    ApplySmFresnelMpb(shell.GetComponent<MeshRenderer>(), priCol, secCol * 1.55f, 0.80f);
                }

                spinEuler = new Vector3(110f, 165f, 75f);
                trailTime = 0.24f;
                trailStartWidth = Mathf.Clamp(rockDiam * 0.45f, 1.1f, 1.7f);
                trailTexPath = "Textures/VFX/vfx_missile_comet_flame";
            }
            else if (!isBasicAttack && deliveryKind == SpaceMonsterSkillDelivery.SixSealVolley)
            {
                Mesh orbMesh = LoadSmVfxMesh("Models/VFX/vfx_void_singularity_orb") ?? GetOrCreateCachedSmoothSphereMesh(12, 10);
                Material orbMat = GetOrCreateSharedSmFresnelMat("void_orb", "Textures/VFX/vfx_02_voronoi_energy", 2.4f, 2.2f, 0.90f);
                var orbGo = CreateMeshVisualObject("VoidOrb", visualChild.transform, orbMesh, orbMat);
                float orbDiam = Mathf.Clamp(scale * 2.0f, 2.0f, 2.8f);
                orbGo.transform.localScale = Vector3.one * (orbDiam / 2.0f);
                ApplySmFresnelMpb(orbGo.GetComponent<MeshRenderer>(), priCol, secCol * 1.65f, 0.85f);

                spinEuler = new Vector3(45f, 180f, 95f);
                trailTime = 0.22f;
                trailStartWidth = 0.64f;
                trailTexPath = "Textures/VFX/Laser/vfx_laser_beam_core_tile";
            }
            else
            {
                // Espinhos de HomingBarrage e disparos basicos (vfx_shard_spike fino)
                Mesh spikeMesh = LoadSmVfxMesh("Models/VFX/vfx_shard_spike") ?? GetOrCreateCachedLaserBoltMesh();
                Material spineMat = GetOrCreateSharedSmRibbonMat(
                    "spine_shard", "Textures/VFX/Laser/vfx_laser_beam_core_tile", "Textures/VFX/vfx_02_voronoi_energy",
                    additiveMix: 0.72f, emissionPower: 1.70f, alpha: 0.92f, maxOpacity: 0.82f,
                    verticalFade: new Vector4(0.16f, 0.16f, 0.08f, 1.0f),
                    scroll: new Vector4(1.35f, 0.0f, -0.60f, 0.30f));
                var spineGo = CreateMeshVisualObject("AstralSpine", visualChild.transform, spikeMesh, spineMat);
                float len = isBasicAttack ? Mathf.Clamp(3.8f * scale, 4.0f, 5.0f) : Mathf.Clamp(4.8f * scale, 4.5f, 6.5f);
                float width = isBasicAttack ? Mathf.Clamp(0.58f * scale, 0.55f, 0.85f) : Mathf.Clamp(0.75f * scale, 0.70f, 1.10f);
                spineGo.transform.localScale = spikeMesh.name.IndexOf("LaserBolt", StringComparison.OrdinalIgnoreCase) >= 0
                    ? new Vector3(width, width, len * 0.5f)
                    : new Vector3(width / 0.48f, width / 0.42f, len / 1.35f);
                ApplySmProjectileMpb(spineGo.GetComponent<MeshRenderer>(), priCol, secCol, Color.Lerp(priCol, Color.white, 0.5f) * 1.6f);

                trailTime = isBasicAttack ? 0.18f : 0.20f;
                trailStartWidth = isBasicAttack ? 0.42f : 0.52f;
                trailTexPath = "Textures/VFX/Laser/vfx_laser_beam_core_tile";
            }

            var tr = root.AddComponent<TrailRenderer>();
            tr.time = trailTime;
            tr.minVertexDistance = 0.65f;
            tr.startWidth = trailStartWidth;
            tr.endWidth = 0.02f;
            tr.textureMode = LineTextureMode.Stretch;
            tr.alignment = LineAlignment.View;
            tr.numCapVertices = 2;
            tr.numCornerVertices = 2;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            Material trailMat = GetOrCreateSharedSmTrailMat(trailTexPath);
            if (trailMat != null) tr.sharedMaterial = trailMat;
            tr.startColor = new Color(priCol.r, priCol.g, priCol.b, 0.88f);
            tr.endColor = new Color(secCol.r, secCol.g, secCol.b, 0f);
            tr.Clear();

            _smProjectiles.Add(new SpaceMonsterProjectileVfx
            {
                Go = root,
                VisualChild = visualChild,
                Trail = tr,
                BaseTrailWidth = trailStartWidth,
                OriginWorldPos = worldPos,
                MaxTravelDist = maxTravelDist,
                MaxHomingRange = maxHomingRange,
                MaxHomingAge = maxHomingAge,
                HomingBroken = !homing,
                SkipSourceDistanceCheck = skipSourceDistCheck,
                Velocity = safeDir * speed,
                Speed = speed,
                TurnRate = turnRate,
                LifeRemaining = life,
                Damage = dmg,
                ShieldPierce01 = pierce01,
                HitRadius = hitRad,
                Homing = homing,
                SpinEulerPerSec = spinEuler,
                Status = status,
                StatusDuration = statusDur,
                SkillIconPath = iconPath,
                AccentHex = accentHex,
                Color = priCol,
                Source = src
            });
        }

        private void SpawnSmSweepingBeam(SpaceMonsterEntity m, SpaceMonsterSkillDef sk, Vector3 baseDir, Color pri, Color sec, float totalDmg)
        {
            if (_worldRoot == null || m == null || m.Root == null || m.Species == null || sk == null) return;
            var root = new GameObject("SmSweepingBeam");
            root.transform.SetParent(_worldRoot, false);
            float len = Mathf.Clamp(sk.RangeMeters, 280f, 960f);
            float width = Mathf.Clamp(m.Species.ScaleMeters * 0.065f, 2.0f, 5.0f);

            Mesh tubeMesh = LoadSmVfxMesh("Models/VFX/vfx_beam_tube") ?? GetOrCreateCachedLaserBoltMesh();
            bool isTube = tubeMesh != null && tubeMesh.name.IndexOf("LaserBolt", StringComparison.OrdinalIgnoreCase) < 0;
            float coreBaseR = isTube ? (width * 0.46f) / 0.64f : width * 0.40f;
            float sheathBaseR = isTube ? width / 0.64f : width * 0.88f;

            // Contragiro de 180° dobra contribuicao aditiva; compensa com ~0.72x (espelha ShipUniqueSkills.cs)
            float twinBias = isTube ? 0.72f : 1.0f;
            Color coreHdr = Color.Lerp(pri, Color.white, 0.72f) * (3.4f * twinBias);
            coreHdr.a = 1f;
            Color glowHdr = pri * (2.15f * twinBias);
            glowHdr.a = 1f;
            Color outerHdr = sec * (1.45f * twinBias);
            outerHdr.a = 1f;
            Color sheathGlowHdr = pri * (1.45f * twinBias);
            sheathGlowHdr.a = 1f;
            Color sheathOuterHdr = sec * (1.95f * twinBias);
            sheathOuterHdr.a = 1f;

            var coreMat = CreateSmCosmicBeamMaterial(0, pri, sec, len, coreHdr, glowHdr, outerHdr);
            var sheathMat = CreateSmCosmicBeamMaterial(1, pri, sec, len, coreHdr * 0.45f, sheathGlowHdr, sheathOuterHdr);

            var core = CreateMeshVisualObject("BeamCore", root.transform, tubeMesh, coreMat);
            var sheath = CreateMeshVisualObject("BeamSheath", root.transform, tubeMesh, sheathMat);
            Transform coreCounterTf = null;
            Transform sheathCounterTf = null;
            if (isTube)
            {
                Quaternion baseTubeRot = Quaternion.Euler(90f, 0f, 0f);
                Quaternion counterTubeRot = Quaternion.AngleAxis(180f, Vector3.forward) * baseTubeRot;
                Vector3 initCoreScale = new Vector3(coreBaseR * 0.35f, len, coreBaseR * 0.35f);
                Vector3 initSheathScale = new Vector3(sheathBaseR * 0.35f, len, sheathBaseR * 0.35f);

                core.transform.localRotation = baseTubeRot;
                core.transform.localPosition = Vector3.zero;
                core.transform.localScale = initCoreScale;

                var coreCounter = CreateMeshVisualObject("BeamCoreCounter", root.transform, tubeMesh, coreMat);
                coreCounter.transform.localRotation = counterTubeRot;
                coreCounter.transform.localPosition = Vector3.zero;
                coreCounter.transform.localScale = initCoreScale;
                coreCounterTf = coreCounter.transform;

                sheath.transform.localRotation = baseTubeRot;
                sheath.transform.localPosition = Vector3.zero;
                sheath.transform.localScale = initSheathScale;

                var sheathCounter = CreateMeshVisualObject("BeamSheathCounter", root.transform, tubeMesh, sheathMat);
                sheathCounter.transform.localRotation = counterTubeRot;
                sheathCounter.transform.localPosition = Vector3.zero;
                sheathCounter.transform.localScale = initSheathScale;
                sheathCounterTf = sheathCounter.transform;
            }
            else
            {
                core.transform.localScale = new Vector3(coreBaseR * 0.35f, coreBaseR * 0.35f, len * 0.5f);
                core.transform.localPosition = new Vector3(0f, 0f, len * 0.5f);
                sheath.transform.localScale = new Vector3(sheathBaseR * 0.35f, sheathBaseR * 0.35f, len * 0.5f);
                sheath.transform.localPosition = new Vector3(0f, 0f, len * 0.5f);
            }

            _smBeams.Add(new SpaceMonsterBeamVfx
            {
                Root = root,
                CoreTf = core.transform,
                CoreCounterTf = coreCounterTf,
                SheathTf = sheath.transform,
                SheathCounterTf = sheathCounterTf,
                CoreMat = coreMat,
                SheathMat = sheathMat,
                CoreBaseHdr = coreHdr,
                GlowBaseHdr = glowHdr,
                OuterBaseHdr = outerHdr,
                SheathGlowBaseHdr = sheathGlowHdr,
                SheathOuterBaseHdr = sheathOuterHdr,
                CoreBaseRadiusScale = coreBaseR,
                SheathBaseRadiusScale = sheathBaseR,
                Source = m,
                CurrentDir = Quaternion.AngleAxis(-18f, Vector3.up) * baseDir,
                SweepAxis = Vector3.up,
                SweepSpeedRad = 0.45f,
                Length = len,
                Width = width,
                Duration = 1.65f,
                LifeRemaining = 1.65f,
                TickTimer = 0.25f,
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
            if (_worldRoot == null || sk == null) return;
            var root = new GameObject("SmCloudZone");
            root.transform.SetParent(_worldRoot, false);
            root.transform.position = worldPos;

            Mesh sphere = GetOrCreateCachedSmoothSphereMesh(18, 12);
            var outerMat = CreateSmFresnelZoneMaterial("Textures/VFX/vfx_03b_fluid_wisps", sec, pri * 1.4f, 2.5f, 1.55f, new Vector4(0.14f, 0.20f, -0.16f, 0.12f), 2.8f);
            var innerMat = CreateSmFresnelZoneMaterial("Textures/VFX/vfx_02_voronoi_energy", pri, Color.Lerp(pri, sec, 0.5f) * 1.6f, 3.0f, 1.75f, new Vector4(-0.22f, 0.16f, 0.18f, -0.24f), 3.4f);

            SetSmZoneMaterialAlpha(outerMat, 0f);
            SetSmZoneMaterialAlpha(innerMat, 0f);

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
                OuterPeakAlpha = 0.36f,
                InnerPeakAlpha = 0.26f,
                WorldPos = worldPos,
                Radius = radius,
                Duration = dur,
                LifeRemaining = dur,
                TickTimer = 0.55f,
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
            if (_worldRoot == null || m == null || sk == null) return;
            var root = new GameObject("SmGravityTether");
            root.transform.SetParent(_worldRoot, false);
            var lr = root.AddComponent<LineRenderer>();
            lr.positionCount = 8;
            lr.startWidth = 1.6f;
            lr.endWidth = 0.65f;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            float maxRange = sk.RangeMeters * 1.25f;
            Color coreHdr = Color.Lerp(pri, Color.white, 0.65f) * 2.8f;
            coreHdr.a = 1f;
            Color glowHdr = pri * 2.0f;
            glowHdr.a = 1f;
            Color outerHdr = sec * 1.4f;
            outerHdr.a = 1f;
            var mat = CreateSmCosmicBeamMaterial(2, pri, sec, maxRange, coreHdr, glowHdr, outerHdr);
            if (mat != null) lr.sharedMaterial = mat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = new Color(1f, 1f, 1f, 0f);
            lr.endColor = new Color(1f, 1f, 1f, 0f);

            float lvScale = 1f + Mathf.Max(0, m.Level - m.Species.MinLevel) * 0.018f;
            float scaledPull = Mathf.Clamp(58f + m.Species.SkillPower * 0.35f * lvScale, 60f, 155f);
            float dur = Mathf.Max(2.2f, sk.StatusDurationSec);
            _smTethers.Add(new SpaceMonsterTetherVfx
            {
                Root = root,
                Line = lr,
                LineMat = mat,
                CoreBaseHdr = coreHdr,
                GlowBaseHdr = glowHdr,
                OuterBaseHdr = outerHdr,
                Source = m,
                MaxRange = maxRange,
                Duration = dur,
                LifeRemaining = dur,
                TickTimer = 0.45f,
                DamagePerTick = totalDmg * 0.22f,
                PullStrength = scaledPull,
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
            bool skipDamage = InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead || _spawnGraceTimer > 0f;
            bool warpActive = PhysicsWorld != null && PhysicsWorld.Ship != null && PhysicsWorld.Ship.WarpActive;
            bool hasMothership = TryGetMothershipWorldCenter(out Vector3 msWorld);
            float msHullRadSq = SpaceMonsterMothershipHullRadius * SpaceMonsterMothershipHullRadius;
            Camera vfxCam = FlightCamera != null ? FlightCamera : Camera.main;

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

                if (p.Homing && !p.HomingBroken)
                {
                    Vector3 curPos = p.Go.transform.position;
                    Vector3 curDir = p.Velocity.sqrMagnitude > 0.01f ? p.Velocity.normalized : p.Go.transform.forward;
                    Vector3 toP = playerWorldPos - curPos;
                    float distToPlayer = toP.magnitude;
                    Vector3 wantDir = distToPlayer > 0.01f ? (toP / distToPlayer) : curDir;

                    bool mustBreak = p.Source == null
                        || !p.Source.IsAlive
                        || p.Source.Loco.IsReturningHome
                        || warpActive
                        || _isSpaceShipDead
                        || (p.MaxHomingRange > 0f && distToPlayer > p.MaxHomingRange)
                        || (p.MaxHomingAge > 0f && p.Age > p.MaxHomingAge)
                        || (p.Age > SpaceMonsterMovementRules.HomingBreakMinAgeSec
                            && Vector3.Dot(curDir, wantDir) < SpaceMonsterMovementRules.HomingBreakDotThreshold);

                    if (mustBreak)
                    {
                        p.HomingBroken = true;
                    }
                    else if (p.Age > 0.15f)
                    {
                        Vector3 nextDir = Vector3.Slerp(curDir, wantDir, Mathf.Clamp01(dt * p.TurnRate)).normalized;
                        p.Velocity = nextDir * p.Speed;
                        p.Go.transform.rotation = Quaternion.LookRotation(nextDir, Vector3.up);
                    }
                }

                Vector3 prevPos = p.Go.transform.position;
                Vector3 nextPos = prevPos + p.Velocity * dt;

                if (p.MaxTravelDist > 0f)
                {
                    bool exceededOrigin = Vector3.Distance(nextPos, p.OriginWorldPos) > p.MaxTravelDist;
                    bool exceededSource = !p.SkipSourceDistanceCheck
                        && p.Source != null && p.Source.Root != null
                        && Vector3.Distance(nextPos, p.Source.Root.position) > p.MaxTravelDist * 1.25f;
                    if (exceededOrigin || exceededSource)
                    {
                        SafeDestroy(p.Go);
                        _smProjectiles.RemoveAt(i);
                        continue;
                    }
                }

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
                if (p.VisualChild != null && p.SpinEulerPerSec.sqrMagnitude > 0.01f)
                    p.VisualChild.transform.Rotate(p.SpinEulerPerSec * dt, Space.Self);

                if (vfxCam != null)
                {
                    float camDist = Vector3.Distance(nextPos, vfxCam.transform.position);
                    float nearTrailFade = Mathf.InverseLerp(4.0f, 14.0f, camDist);
                    if (p.Trail != null) p.Trail.widthMultiplier = nearTrailFade;
                    if (p.VisualChild != null)
                    {
                        float nearScale = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(3.5f, 10f, camDist));
                        p.VisualChild.transform.localScale = Vector3.one * nearScale;
                    }
                }

                if (!skipDamage && DistSqPointToSegment(prevPos, nextPos, playerWorldPos) <= p.HitRadius * p.HitRadius)
                {
                    Vector3 seg = nextPos - prevPos;
                    float segLenSq = seg.sqrMagnitude;
                    float projT = segLenSq > 0.0001f ? Mathf.Clamp01(Vector3.Dot(playerWorldPos - prevPos, seg) / segLenSq) : 1f;
                    Vector3 impactPos = prevPos + seg * projT;
                    ApplySpaceMonsterDamageToPlayer(p.Damage, p.ShieldPierce01, impactPos, p.Color,
                        p.Status, p.StatusDuration, p.SkillIconPath, p.AccentHex, p.Source, p.OriginWorldPos);
                    if (_isSpaceShipDead) return;
                    SpawnStarFlash(impactPos, p.Color, 3.0f, 0.22f, lightIntensity: 3.2f);
                    SafeDestroy(p.Go);
                    _smProjectiles.RemoveAt(i);
                }
            }

            // Ondas de choque em expansao (dano acompanha exatamente a frente do anel visual)
            for (int i = _smShockwaves.Count - 1; i >= 0; i--)
            {
                var sw = _smShockwaves[i];
                sw.Age += dt;
                float t = Mathf.Clamp01(sw.Age / Mathf.Max(0.08f, sw.Duration));
                float easeOut = 1f - (1f - t) * (1f - t);
                float curRadius = Mathf.Lerp(sw.StartRadius, sw.MaxRadius, easeOut);

                if (!skipDamage && !warpActive && !sw.HitPlayer)
                {
                    Vector3 toPlayer = playerWorldPos - sw.OriginWorldPos;
                    float dist = toPlayer.magnitude;
                    const float frontBandMeters = 22f;
                    if (dist <= sw.MaxRadius + frontBandMeters
                        && dist >= sw.PrevRadius - frontBandMeters
                        && dist <= curRadius + frontBandMeters
                        && !IsSegmentBlockedByMothership(sw.OriginWorldPos, playerWorldPos, hasMothership, msWorld))
                    {
                        sw.HitPlayer = true;
                        ApplySpaceMonsterDamageToPlayer(sw.Damage, sw.ShieldPierce01, playerWorldPos, sw.Color,
                            sw.Status, sw.StatusDuration, sw.SkillIconPath, sw.AccentHex, sw.Source, sw.OriginWorldPos);
                        if (_isSpaceShipDead) return;
                        if (sw.Status == SpaceMonsterStatusEffect.SonicPush && PhysicsWorld?.Ship != null && !PhysicsWorld.Ship.WarpActive)
                        {
                            Vector3 pushDir = dist > 0.1f ? (toPlayer / dist) : Vector3.forward;
                            float pushScale = Mathf.Clamp(Mathf.Sqrt(ComputeMonsterEffectScale(sw.Source)), 0.90f, 1.45f);
                            Vector3 push = pushDir * (135f * pushScale);
                            PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity + new CosmicVec3(push.x, push.y, push.z);
                        }
                    }
                }

                sw.PrevRadius = curRadius;
                if (sw.Age >= sw.Duration)
                    _smShockwaves.RemoveAt(i);
            }

            // Feixes de varredura
            for (int i = _smBeams.Count - 1; i >= 0; i--)
            {
                var b = _smBeams[i];
                b.LifeRemaining -= dt;
                if (warpActive || b.Root == null || b.Source == null || !b.Source.IsAlive || b.Source.Root == null || b.Source.Species == null || b.Source.Loco.IsReturningHome || b.LifeRemaining <= 0f)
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

                float age = Mathf.Max(0f, b.Duration - b.LifeRemaining);
                float fadeIn = Mathf.Clamp01(age / 0.22f);
                float fadeOut = Mathf.Clamp01(b.LifeRemaining / 0.32f);
                float fade = fadeIn * fadeOut;
                float radFade = Mathf.Lerp(0.35f, 1f, fadeIn) * Mathf.Lerp(0.25f, 1f, fadeOut);

                b.Root.transform.position = start;
                b.Root.transform.rotation = Quaternion.LookRotation(b.CurrentDir, Vector3.up);
                b.Root.transform.localScale = Vector3.one;

                if (b.CoreTf != null && b.SheathTf != null)
                {
                    bool isTube = Mathf.Abs(b.CoreTf.localRotation.x) > 0.5f;
                    if (isTube)
                    {
                        Vector3 coreScale = new Vector3(b.CoreBaseRadiusScale * radFade, effectiveLen, b.CoreBaseRadiusScale * radFade);
                        Vector3 sheathScale = new Vector3(b.SheathBaseRadiusScale * radFade, effectiveLen, b.SheathBaseRadiusScale * radFade);
                        b.CoreTf.localScale = coreScale;
                        if (b.CoreCounterTf != null) b.CoreCounterTf.localScale = coreScale;
                        b.SheathTf.localScale = sheathScale;
                        if (b.SheathCounterTf != null) b.SheathCounterTf.localScale = sheathScale;
                    }
                    else
                    {
                        b.CoreTf.localScale = new Vector3(b.CoreBaseRadiusScale * radFade, b.CoreBaseRadiusScale * radFade, effectiveLen * 0.5f);
                        b.CoreTf.localPosition = new Vector3(0f, 0f, effectiveLen * 0.5f);
                        b.SheathTf.localScale = new Vector3(b.SheathBaseRadiusScale * radFade, b.SheathBaseRadiusScale * radFade, effectiveLen * 0.5f);
                        b.SheathTf.localPosition = new Vector3(0f, 0f, effectiveLen * 0.5f);
                    }
                }

                UpdateSmBeamMaterialFade(b.CoreMat, b.CoreBaseHdr, b.GlowBaseHdr, b.OuterBaseHdr, effectiveLen, fade);
                UpdateSmBeamMaterialFade(b.SheathMat, b.CoreBaseHdr * 0.45f, b.SheathGlowBaseHdr, b.SheathOuterBaseHdr, effectiveLen, fade);

                b.TickTimer -= dt;
                if (b.TickTimer <= 0f)
                {
                    b.TickTimer = 0.25f;
                    if (effectiveLen < b.Length && effectiveLen > 0.01f)
                        SpawnStarFlash(start + b.CurrentDir * effectiveLen, b.Color, 2.8f, 0.18f, lightIntensity: 2.6f);
                    if (!skipDamage)
                    {
                        Vector3 toP = playerWorldPos - start;
                        float proj = Vector3.Dot(toP, b.CurrentDir);
                        if (proj >= 0f && proj <= effectiveLen)
                        {
                            Vector3 closest = start + b.CurrentDir * proj;
                            if ((playerWorldPos - closest).sqrMagnitude <= (b.Width + 10f) * (b.Width + 10f))
                            {
                                ApplySpaceMonsterDamageToPlayer(b.DamagePerTick, b.ShieldPierce01, playerWorldPos, b.Color,
                                    b.Status, b.StatusDuration, b.SkillIconPath, b.AccentHex, b.Source, start);
                                if (_isSpaceShipDead) return;
                            }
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
                float age = Mathf.Max(0f, z.Duration - z.LifeRemaining);
                float fadeIn = Mathf.Clamp01(age / 0.35f);
                float fadeOut = Mathf.Clamp01(z.LifeRemaining / Mathf.Min(1.0f, z.Duration));
                float fade = fadeIn * fadeOut;
                SetSmZoneMaterialAlpha(z.OuterMat, z.OuterPeakAlpha * fade);
                SetSmZoneMaterialAlpha(z.InnerMat, z.InnerPeakAlpha * fade);

                z.TickTimer -= dt;
                if (z.TickTimer <= 0f)
                {
                    z.TickTimer = 0.55f;
                    if (!skipDamage && (playerWorldPos - z.WorldPos).sqrMagnitude <= z.Radius * z.Radius)
                    {
                        ApplySpaceMonsterDamageToPlayer(z.DamagePerTick, z.ShieldPierce01, playerWorldPos, z.Color,
                            z.Status, z.StatusDuration, z.SkillIconPath, z.AccentHex, z.Source, z.WorldPos);
                        if (_isSpaceShipDead) return;
                    }
                }
            }

            // Correntes gravitacionais
            for (int i = _smTethers.Count - 1; i >= 0; i--)
            {
                var t = _smTethers[i];
                t.LifeRemaining -= dt;
                if (warpActive || t.Root == null || t.Source == null || !t.Source.IsAlive || t.Source.Root == null || t.Source.Species == null || t.Source.Loco.IsReturningHome || t.LifeRemaining <= 0f)
                {
                    if (t.LineMat != null) SafeDestroy(t.LineMat);
                    if (t.Root != null) SafeDestroy(t.Root);
                    _smTethers.RemoveAt(i);
                    continue;
                }

                Vector3 a = t.Source.Root.position;
                Vector3 b = playerWorldPos;
                float d = Vector3.Distance(a, b);
                if (d > t.MaxRange || IsSegmentBlockedByMothership(a, b, hasMothership, msWorld))
                {
                    if (t.LineMat != null) SafeDestroy(t.LineMat);
                    if (t.Root != null) SafeDestroy(t.Root);
                    _smTethers.RemoveAt(i);
                    continue;
                }

                float age = Mathf.Max(0f, t.Duration - t.LifeRemaining);
                float fade = Mathf.Clamp01(age / 0.20f) * Mathf.Clamp01(t.LifeRemaining / 0.30f);
                t.Line.startColor = new Color(1f, 1f, 1f, fade);
                t.Line.endColor = new Color(1f, 1f, 1f, fade * 0.72f);
                UpdateSmBeamMaterialFade(t.LineMat, t.CoreBaseHdr, t.GlowBaseHdr, t.OuterBaseHdr, Mathf.Max(6f, d), fade);

                for (int k = 0; k < 8; k++)
                {
                    float u = k / 7f;
                    Vector3 pos = Vector3.Lerp(a, b, u);
                    float wob = Mathf.Sin(Time.time * 9f + u * 10f) * Mathf.Sin(u * Mathf.PI) * 5.5f;
                    pos += Vector3.up * wob;
                    t.Line.SetPosition(k, pos);
                }

                if (!skipDamage && PhysicsWorld?.Ship != null && !PhysicsWorld.Ship.WarpActive && d > t.Source.Species.HitRadiusMeters + 30f)
                {
                    Vector3 pullDir = (a - b).normalized;
                    Vector3 imp = pullDir * (t.PullStrength * dt);
                    PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity + new CosmicVec3(imp.x, imp.y, imp.z);
                }

                t.TickTimer -= dt;
                if (t.TickTimer <= 0f)
                {
                    t.TickTimer = 0.45f;
                    if (!skipDamage)
                    {
                        ApplySpaceMonsterDamageToPlayer(t.DamagePerTick, t.ShieldPierce01, playerWorldPos, t.Color,
                            t.Status, t.StatusDuration, t.SkillIconPath, t.AccentHex, t.Source, a);
                        if (_isSpaceShipDead) return;
                    }
                }
            }

            // Seis selos atrasados do Hierofante do Vazio
            for (int i = _smDelayedVolleys.Count - 1; i >= 0; i--)
            {
                var v = _smDelayedVolleys[i];
                v.DelayRemaining -= dt;
                if (warpActive || v.Source == null || !v.Source.IsAlive || v.Source.Root == null || v.Source.Species == null || v.Source.Loco.IsReturningHome || v.SealGo == null)
                {
                    if (v.SealMat != null) SafeDestroy(v.SealMat);
                    if (v.SealGo != null) SafeDestroy(v.SealGo);
                    _smDelayedVolleys.RemoveAt(i);
                    continue;
                }
                v.SealGo.transform.position = v.Source.Root.position + v.Source.Root.rotation * v.LocalOffset;
                v.SpinDeg = Mathf.Repeat(v.SpinDeg + 120f * dt, 360f);
                if (vfxCam != null)
                {
                    Vector3 toCam = vfxCam.transform.position - v.SealGo.transform.position;
                    if (toCam.sqrMagnitude > 0.0001f)
                        v.SealGo.transform.rotation = Quaternion.LookRotation(-toCam.normalized, vfxCam.transform.up);
                    v.SealGo.transform.Rotate(0f, 0f, v.SpinDeg, Space.Self);
                }
                else
                {
                    v.SealGo.transform.Rotate(0f, 0f, 120f * dt, Space.Self);
                }

                float sealAge = Mathf.Max(0f, v.InitialDelay - v.DelayRemaining);
                float sealFadeIn = Mathf.Clamp01(sealAge / 0.18f);
                float sealEndFade = Mathf.Clamp01(v.DelayRemaining / 0.12f);
                float sealScaleMult = Mathf.Lerp(0.55f, 1.0f, sealFadeIn) * Mathf.Lerp(1.15f, 1.0f, sealEndFade);
                v.SealGo.transform.localScale = Vector3.one * (v.MaxScale * sealScaleMult);
                SetMaterialAlphaBoth(v.SealMat, 0.90f * sealFadeIn * Mathf.Lerp(0.35f, 1.0f, sealEndFade));

                if (v.DelayRemaining <= 0f)
                {
                    Vector3 shootFrom = v.SealGo.transform.position;
                    float shootDist = Vector3.Distance(shootFrom, playerWorldPos);
                    if (!skipDamage
                        && v.Skill != null
                        && shootDist <= v.Skill.RangeMeters * 1.15f
                        && !IsSegmentBlockedByMothership(shootFrom, playerWorldPos, hasMothership, msWorld))
                    {
                        Vector3 sDir = shootDist > 0.01f ? (playerWorldPos - shootFrom) / shootDist : v.Source.Root.forward;
                        float maxTravel = v.Skill.RangeMeters * SpaceMonsterMovementRules.MaxTravelRangeFactor;
                        float maxHomingRange = v.Skill.RangeMeters * SpaceMonsterMovementRules.MaxHomingRangeFactor;
                        float life = Mathf.Max(3.8f, (maxTravel / Mathf.Max(1f, v.Speed)) + 0.5f);
                        float turnRate = v.Skill.IsUltimate ? 1.85f : 1.70f;
                        SpawnSmProjectile(v.Source, shootFrom, sDir, speed: v.Speed, dmg: v.Damage, pierce01: v.Skill.ShieldPierce01,
                            homing: true, turnRate: turnRate, life: life, hitRad: 11f, scale: v.Skill.IsUltimate ? 1.25f : 1.05f,
                            priCol: v.Color, secCol: Color.Lerp(v.Color, Color.white, 0.35f),
                            status: v.Skill.StatusEffect, statusDur: v.Skill.StatusDurationSec,
                            iconPath: v.Skill.IconResourcePath, accentHex: v.Skill.PrimaryHex,
                            deliveryKind: SpaceMonsterSkillDelivery.SixSealVolley,
                            uxArchetype: v.Skill.UxArchetype,
                            maxTravelDist: maxTravel, maxHomingRange: maxHomingRange,
                            maxHomingAge: SpaceMonsterMovementRules.MaxHomingAgeSec, isBasicAttack: false);
                        SpawnStarFlash(shootFrom, v.Color, 4.0f, 0.22f, lightIntensity: 3.2f);
                    }
                    if (v.SealMat != null) SafeDestroy(v.SealMat);
                    SafeDestroy(v.SealGo);
                    _smDelayedVolleys.RemoveAt(i);
                }
            }
        }

        private void ApplyOrRefreshPlayerDebuff(
            SpaceMonsterStatusEffect effect,
            float durationSec,
            string iconPath,
            string accentHex,
            SpaceMonsterEntity source,
            Vector3? pullAnchorWorldPos = null)
        {
            if (effect == SpaceMonsterStatusEffect.None
                || effect == SpaceMonsterStatusEffect.BarrierRegen
                || effect == SpaceMonsterStatusEffect.SonicPush
                || durationSec <= 0.1f)
                return;

            float strengthScale = ComputeMonsterEffectScale(source);
            Vector3 anchor = pullAnchorWorldPos ?? (source != null && source.Root != null ? source.Root.position : Vector3.zero);

            for (int i = 0; i < _activeMonsterDebuffs.Count; i++)
            {
                if (_activeMonsterDebuffs[i].Effect == effect)
                {
                    _activeMonsterDebuffs[i].RemainingSeconds = Mathf.Max(_activeMonsterDebuffs[i].RemainingSeconds, durationSec);
                    _activeMonsterDebuffs[i].DurationSeconds = Mathf.Max(_activeMonsterDebuffs[i].DurationSeconds, durationSec);
                    _activeMonsterDebuffs[i].StrengthScale = Mathf.Max(_activeMonsterDebuffs[i].StrengthScale, strengthScale);
                    _activeMonsterDebuffs[i].PullAnchorWorldPos = anchor;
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
                StrengthScale = strengthScale,
                PullAnchorWorldPos = anchor,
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

        private bool HasActiveGravityTetherFromSource(SpaceMonsterEntity source)
        {
            if (source == null) return false;
            for (int i = 0; i < _smTethers.Count; i++)
                if (_smTethers[i] != null && _smTethers[i].Source == source && _smTethers[i].LifeRemaining > 0f)
                    return true;
            return false;
        }

        private void TickSpacePlayerMonsterDebuffs(float dt, Vector3 playerWorldPos)
        {
            if (InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead)
            {
                _activeMonsterDebuffs.Clear();
                _activeMonsterDebuffSnapshots.Clear();
                return;
            }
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

                bool canAffectPlayer = _spawnGraceTimer <= 0f && !CombatState.IsDamageImmune && !ActiveUniqueSkills.PhaseInvulnerableActive;
                float scale = Mathf.Max(0.75f, d.StrengthScale);
                string srcNamePt = d.Source?.Species != null ? d.Source.Species.NamePt.ToUpperInvariant() : "MONSTRO ESPACIAL";
                string srcNameEn = d.Source?.Species != null ? d.Source.Species.NameEn.ToUpperInvariant() : "SPACE MONSTER";

                d.TickAccum += dt;
                if (d.Effect == SpaceMonsterStatusEffect.PlasmaBurn || d.Effect == SpaceMonsterStatusEffect.BlossomBarrage)
                {
                    if (d.TickAccum >= 0.75f)
                    {
                        d.TickAccum = 0f;
                        if (canAffectPlayer)
                        {
                            float rawDot = 6.5f * scale;
                            bool em = CombatState.ApplyIncomingDamage(rawDot, CurrentStats, out float finalDot);
                            PushDamagePopup(playerWorldPos, $"-{finalDot:0}", ElementalColorPalette.IncomingDamage, isCrit: false, isBig: false);
                            if (em)
                            {
                                bool isBlossom = d.Effect == SpaceMonsterStatusEffect.BlossomBarrage;
                                HandlePlayerSpaceShipFatalDeath(
                                    playerWorldPos,
                                    isBlossom ? $"CASCO DILACERADO POR PÉTALAS ASTRAIS ({srcNamePt})!" : $"CASCO CONSUMIDO POR PLASMA ({srcNamePt})!",
                                    isBlossom ? $"HULL SHREDDED BY ASTRAL PETALS ({srcNameEn})!" : $"HULL CONSUMED BY PLASMA ({srcNameEn})!",
                                    false);
                                return;
                            }
                        }
                    }
                }
                else if (d.Effect == SpaceMonsterStatusEffect.ShieldDrain)
                {
                    if (canAffectPlayer && CombatState.CurrentShieldHp >= 1f)
                    {
                        float drain = Mathf.Min(CombatState.CurrentShieldHp, 18f * scale * dt);
                        bool em = CombatState.ApplyIncomingDamage(drain, CurrentStats, out _);
                        if (em)
                        {
                            HandlePlayerSpaceShipFatalDeath(
                                playerWorldPos,
                                $"CASCO DRENADO NO VÁCUO ({srcNamePt})!",
                                $"HULL DRAINED IN VOID ({srcNameEn})!",
                                false);
                            return;
                        }
                    }
                }
                else if (d.Effect == SpaceMonsterStatusEffect.EmpDisrupt)
                {
                    if (canAffectPlayer)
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
                else if (d.Effect == SpaceMonsterStatusEffect.GravityPull)
                {
                    if (canAffectPlayer && PhysicsWorld?.Ship != null && !PhysicsWorld.Ship.WarpActive
                        && !HasActiveGravityTetherFromSource(d.Source))
                    {
                        bool liveSource = d.Source != null && d.Source.IsAlive && d.Source.Root != null;
                        Vector3 anchorPos = liveSource ? d.Source.Root.position : d.PullAnchorWorldPos;
                        float minPullDist = liveSource && d.Source.Species != null
                            ? d.Source.Species.HitRadiusMeters + 35f
                            : 35f;
                        Vector3 toAnchor = anchorPos - playerWorldPos;
                        float distToAnchor = toAnchor.magnitude;
                        if (distToAnchor > minPullDist && distToAnchor <= 1250f)
                        {
                            float pullAccel = Mathf.Clamp(44f * Mathf.Clamp(scale * 0.65f, 0.75f, 1.85f), 32f, 88f);
                            Vector3 imp = (toAnchor / distToAnchor) * (pullAccel * dt);
                            PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity + new CosmicVec3(imp.x, imp.y, imp.z);
                        }
                    }
                }
                else if ((d.Effect == SpaceMonsterStatusEffect.Slow || d.Effect == SpaceMonsterStatusEffect.ChronoDistort)
                         && PhysicsWorld?.Ship != null && !PhysicsWorld.Ship.WarpActive)
                {
                    float damp = 1f - Mathf.Clamp01(dt * (d.Effect == SpaceMonsterStatusEffect.ChronoDistort ? 0.55f : 0.42f));
                    PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity * damp;

                    if (d.Effect == SpaceMonsterStatusEffect.ChronoDistort && canAffectPlayer)
                    {
                        var wc = CombatState.WeaponCharges;
                        if (wc != null)
                        {
                            SpaceWeaponChargeChannel[] channels = { wc.Laser, wc.Missiles, wc.Mines };
                            for (int c = 0; c < channels.Length; c++)
                            {
                                var ch = channels[c];
                                if (ch == null) continue;
                                if (ch.FireCadenceRemaining > 0.001f)
                                    ch.FireCadenceRemaining += dt * 0.45f;
                                if (ch.RechargeDelayRemaining > 0.001f)
                                    ch.RechargeDelayRemaining += dt * 0.50f;
                                else if (ch.ChargePercent < 99.9f && !ch.IsOverloaded)
                                    ch.RechargeDelayRemaining = 0.08f;
                            }
                        }
                    }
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
            SpaceMonsterEntity source,
            Vector3? pullAnchorWorldPos = null)
        {
            if (_shipRoot == null) return;
            Vector3 playerPos = _shipRoot.transform.position;
            if (_spawnGraceTimer > 0f || CombatState.IsDamageImmune || ActiveUniqueSkills.PhaseInvulnerableActive || InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead)
                return;

            float dmg = Mathf.Max(1f, rawDamage);
            if (HasActivePlayerDebuff(SpaceMonsterStatusEffect.ArmorSunder)) dmg *= 1.25f;
            float dmgReduction = 1f - Mathf.Clamp01(ActiveUniqueSkills.DamageReductionFraction);
            float mitigatedDamage = Mathf.Max(0.5f, dmg * dmgReduction);

            // Divide dano mitigado entre escudo e perfuracao de casco sem cobrar o escudo duas vezes
            float pierce = Mathf.Clamp01(shieldPierce01);
            bool emergency;
            float finalDmg;
            if (pierce <= 0.001f || CombatState.CurrentShieldHp <= 0.001f)
            {
                emergency = CombatState.ApplyIncomingDamage(mitigatedDamage, CurrentStats, out finalDmg);
            }
            else
            {
                float defFactor = 100f / (100f + Mathf.Max(0f, CurrentStats.Defense) * 2.4f);
                float overchargeFactor = CombatState.IsForceFieldOvercharged ? 0.50f : 1.0f;
                finalDmg = Mathf.Max(1f, mitigatedDamage * defFactor * overchargeFactor);
                float shieldPart = finalDmg * (1f - pierce);
                float hullBypass = finalDmg * pierce;

                float shieldAbsorbed = Mathf.Min(CombatState.CurrentShieldHp, shieldPart);
                CombatState.CurrentShieldHp = Mathf.Max(0f, CombatState.CurrentShieldHp - shieldAbsorbed);
                float totalHullLoss = (shieldPart - shieldAbsorbed) + hullBypass;
                CombatState.CurrentHullHp = Mathf.Max(0f, CombatState.CurrentHullHp - totalHullLoss);
                emergency = CombatState.CurrentHullHp <= 0.1f && CombatState.ForceInstantFatalHullBreach();
            }

            ApplyOrRefreshPlayerDebuff(status, statusDur, skillIconPath, accentHex, source, pullAnchorWorldPos);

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
                string causePt = source?.Species != null
                    ? $"DESTRUÍDO POR {source.Species.NamePt.ToUpperInvariant()}!"
                    : "CASCO ROMPIDO POR MONSTRO ESPACIAL!";
                string causeEn = source?.Species != null
                    ? $"DESTROYED BY {source.Species.NameEn.ToUpperInvariant()}!"
                    : "HULL BREACHED BY SPACE MONSTER!";
                if (source?.Species != null && SpaceDeathNoticeRules.InferCause(causeEn) != SpaceDeathCause.SpaceMonster)
                {
                    causePt = $"{causePt} [{source.Species.SpeciesId}]";
                    causeEn = $"{causeEn} [{source.Species.SpeciesId}]";
                }
                HandlePlayerSpaceShipFatalDeath(playerPos, causePt, causeEn, relocateToPlanetaryMothership: false);
            }
        }

        // ===================== DANO, MORTE & RECOMPENSAS DO JOGADOR =====================
        private void DamageSingleSpaceMonster(
            int monsterIndex,
            float damage,
            bool isCrit,
            Vector3 hitWorldPos,
            bool ignoresShield = false,
            bool applyCritMultiplier = false)
        {
            if (monsterIndex < 0 || monsterIndex >= _spaceMonsters.Count) return;
            var m = _spaceMonsters[monsterIndex];
            if (m == null || !m.IsAlive || float.IsNaN(damage) || float.IsInfinity(damage) || damage <= 0f) return;

            if (isCrit && applyCritMultiplier)
                damage *= SpaceCosmicMineRules.CritDamageMultiplier;

            m.PlayerTagged = true;
            m.ShieldRegenDelay = 5.0f;
            m.HitFlashTimer = 0.16f;

            float homeDist = CosmicVec3.Distance(m.Loco.Position, m.Loco.HomePosition);
            bool nearHome = m.Loco.MaxLeashRadius <= 0f || homeDist <= m.Loco.MaxLeashRadius * 0.40f;
            bool withinHome = m.Loco.MaxLeashRadius <= 0f || homeDist <= m.Loco.MaxLeashRadius;
            float playerDistOnHit = (_shipRoot != null && m.Root != null)
                ? Vector3.Distance(m.Root.position, _shipRoot.transform.position)
                : float.MaxValue;
            float maxAggroOnHitDist = m.Species.AggroRangeMeters * SpaceMonsterMovementRules.CombatDisengageRangeFactor;
            bool warpBlocked = PhysicsWorld != null && PhysicsWorld.Ship != null
                && EnemyWarpAggroRules.MustDropTarget(PhysicsWorld.Ship.WarpActive, _enemyReacquireCooldown);
            bool blockPlayerAggro = InvulnerabilityGuard.IsInvulnerable || _isSpaceShipDead || _spawnGraceTimer > 0f || warpBlocked;
            if (!blockPlayerAggro && m.ReaggroCooldownTimer <= 0f && (!m.Loco.IsReturningHome || nearHome) && withinHome
                && playerDistOnHit <= maxAggroOnHitDist)
            {
                m.Loco.IsReturningHome = false;
                m.InCombat = true;
                m.AggroHoldTimer = 8f;
            }

            // Defesa escalada pelo nivel mitiga suavemente dano bruto
            float scaledDef = SpaceMonsterCatalog.ComputeScaledDefense(m.Species, m.Level);
            float defFactor = 100f / (100f + Mathf.Max(0f, scaledDef * 0.6f));
            float mitigatedDamage = Mathf.Max(1f, damage * defFactor);
            float remaining = mitigatedDamage;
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
                PlaySpaceMonsterCueIfAudible(m, MysticMonsterAction.Hurt, maxVol: 0.52f, maxDist: 1100f, minCooldownSec: 0.45f);
                PushDamagePopup(hitWorldPos, isCrit ? $"{mitigatedDamage:0}!" : $"{mitigatedDamage:0}", hitCol, isCrit, isBig: isCrit);
                NotifyPlayerHitHostile(SpaceMissileTargetKind.SpaceMonster, monsterIndex, BuildSpaceMonsterAimId(monsterIndex, m));
                return;
            }

            // Abate!
            m.Hp = 0f;
            m.Shield = 0f;
            m.IsAlive = false;
            ResetMonsterCombatAndCastState(m, keepReturningHome: false);
            m.PlayerTagged = false;
            m.DeathHideTimer = SpaceMonsterDeathPersistSec;
            m.RespawnTimer = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss
                ? SpaceMonsterRespawnApexSec
                : (m.Species.ThreatTier == SpaceMonsterThreatTier.Elite ? SpaceMonsterRespawnEliteSec : SpaceMonsterRespawnNormalSec);

            if (_lockedSpaceMonsterIndex == m.Index) _lockedSpaceMonsterIndex = -1;
            NotifyHostileInvalidated(SpaceMissileTargetKind.SpaceMonster, monsterIndex, BuildSpaceMonsterAimId(monsterIndex, m));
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
            NotifySpaceBountyEnemyKilled(isHeavyOrConvoy: false);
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

            float homeDist = CosmicVec3.Distance(m.Loco.Position, m.Loco.HomePosition);
            bool nearHome = m.Loco.MaxLeashRadius <= 0f || homeDist <= m.Loco.MaxLeashRadius * 0.40f;
            bool withinHome = m.Loco.MaxLeashRadius <= 0f || homeDist <= m.Loco.MaxLeashRadius;
            bool busyCastingVsPlayer = m.CastingSkillIndex >= 0 && !m.AttackingMothership && m.LastAttackerAllyTimer <= 0f;
            if (!busyCastingVsPlayer && m.ReaggroCooldownTimer <= 0f && (!m.Loco.IsReturningHome || nearHome) && withinHome)
            {
                m.Loco.IsReturningHome = false;
                m.InCombat = true;
                m.LastAttackerAllyIndex = isFromMothership ? -3 : attackerAllyIndex;
                m.LastAttackerAllyTimer = 6f;
                m.AttackingMothership = isFromMothership;
            }
            m.ShieldRegenDelay = 5.0f;
            m.HitFlashTimer = 0.16f;

            float scaledDef = SpaceMonsterCatalog.ComputeScaledDefense(m.Species, m.Level);
            float defFactor = 100f / (100f + Mathf.Max(0f, scaledDef * 0.6f));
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

            if (m.Hp > 0f)
            {
                PlaySpaceMonsterCueIfAudible(m, MysticMonsterAction.Hurt, maxVol: 0.36f, maxDist: 950f, minCooldownSec: 0.55f);
                return;
            }

            bool rewardPlayer = m.PlayerTagged;
            m.Hp = 0f;
            m.Shield = 0f;
            m.IsAlive = false;
            ResetMonsterCombatAndCastState(m, keepReturningHome: false);
            m.PlayerTagged = false;
            m.DeathHideTimer = SpaceMonsterDeathPersistSec;
            m.RespawnTimer = m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss
                ? SpaceMonsterRespawnApexSec
                : (m.Species.ThreatTier == SpaceMonsterThreatTier.Elite ? SpaceMonsterRespawnEliteSec : SpaceMonsterRespawnNormalSec);

            if (_lockedSpaceMonsterIndex == m.Index) _lockedSpaceMonsterIndex = -1;
            NotifyHostileInvalidated(SpaceMissileTargetKind.SpaceMonster, m.Index, BuildSpaceMonsterAimId(m.Index, m));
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
                NotifySpaceBountyEnemyKilled(isHeavyOrConvoy: false);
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

            string displayName = TLocal(def.NamePt, def.NameEn);
            bool isElite = def.ThreatTier == SpaceMonsterThreatTier.Elite;
            bool isBoss = def.ThreatTier == SpaceMonsterThreatTier.ApexBoss;

            // Toda rolagem e entrega de saque (minerios, metais, gemas, pocoes, gear, blueprints)
            // passa pelo pipeline deterministico direto para a mochila usando _session.Rng
            var lootResult = GrantAndAnnounceSpaceLoot(
                SpaceLootSourceKind.SpaceMonster,
                def.SpeciesId,
                "",
                m.Level,
                isElite,
                isBoss,
                displayName);

            string droppedBlueprintName = "";
            if (lootResult?.Entries != null)
            {
                for (int i = 0; i < lootResult.Entries.Count; i++)
                {
                    var entry = lootResult.Entries[i];
                    if (entry == null || !entry.IsBlueprint) continue;
                    var bpDef = ItemCatalog.Get(entry.ItemId);
                    droppedBlueprintName = bpDef != null && !string.IsNullOrEmpty(bpDef.Name) ? bpDef.Name : entry.ItemId;
                    _session?.Log($"[BLUEPRINT] {droppedBlueprintName} extraido de {def.NamePt}!");
                    break;
                }
            }

            EmitHardcoreKillHudEvent(
                targetName: displayName,
                coins: gold,
                xpGain: xp,
                levelsGained: leaderLevelsGained,
                isCrit: wasCrit,
                isBoss: isBoss,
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
                        SpawnMissileImpactVfxAndSplash(boltPos, damage, isCrit, directGuard: null, directFleetIdx: -1, directMonsterIdx: i);
                    return true;
                }
            }
            return false;
        }

        private void ApplyAreaDamageToSpaceMonsters(Vector3 centerWorld, float radius, float damage, bool ignoresShield = false)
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

        private static float ResolveSpaceMonsterMineHitRadius(SpaceMonsterEntity m)
        {
            if (m?.Species == null) return 16f;
            float hitR = m.Species.HitRadiusMeters;
            return (float.IsNaN(hitR) || float.IsInfinity(hitR)) ? 16f : Mathf.Max(hitR, 16f);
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
                float hitR = ResolveSpaceMonsterMineHitRadius(m);
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(centerWorld, m.Root.position), hitR);
                if (edge > radius) continue;
                float falloff = SpaceCosmicMineRules.EvaluateMineDamageFalloff(edge, radius, out bool isCrit);
                bool wasAlive = m.IsAlive;
                DamageSingleSpaceMonster(i, baseDamage * falloff, isCrit, m.Root.position, ignoresShield: false, applyCritMultiplier: true);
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
                CosmicVec3 nextPos = m.Loco.Position + dir * (pullDelta * massScale);
                ClampSpaceMonsterPosition(ref nextPos, m.Species != null ? m.Species.HitRadiusMeters : 24f);
                m.Loco.Position = nextPos;
            }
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
                float hitR = ResolveSpaceMonsterMineHitRadius(m);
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

        private Mesh GetOrCreateCachedFeatherVaneMesh()
        {
            if (_smCachedFeatherVaneMesh != null)
                return _smCachedFeatherVaneMesh;

            // 2 planos cruzados (0° e 90°) ao longo de Z=[0..1]: largura maxima em z=0.35, base fina e ponta afilada em z=1.0
            const int planeCount = 2;
            float[] zStations = new float[] { 0.00f, 0.14f, 0.35f, 0.60f, 0.82f, 1.00f };
            float[] halfWidths = new float[] { 0.06f, 0.34f, 0.50f, 0.40f, 0.20f, 0.00f };
            int stationCount = zStations.Length;
            int vertsPerPlane = stationCount * 2;
            int trisPerPlane = (stationCount - 1) * 6;

            var verts = new Vector3[planeCount * vertsPerPlane];
            var normals = new Vector3[planeCount * vertsPerPlane];
            var uvs = new Vector2[planeCount * vertsPerPlane];
            var colors = new Color[planeCount * vertsPerPlane];
            var tris = new int[planeCount * trisPerPlane];

            for (int p = 0; p < planeCount; p++)
            {
                float rad = p * (Mathf.PI * 0.5f);
                Vector3 side = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                Vector3 normal = new Vector3(-Mathf.Sin(rad), Mathf.Cos(rad), 0f);
                int vBase = p * vertsPerPlane;
                int tBase = p * trisPerPlane;

                for (int s = 0; s < stationCount; s++)
                {
                    float z = zStations[s];
                    float hw = halfWidths[s];
                    int v0 = vBase + s * 2;
                    int v1 = v0 + 1;

                    verts[v0] = -side * hw + new Vector3(0f, 0f, z);
                    verts[v1] = side * hw + new Vector3(0f, 0f, z);

                    normals[v0] = normal;
                    normals[v1] = normal;

                    // U ao longo de Z (0..1) e V transversal (0..1) para alinhar o nucleo de vfx_laser_beam_core_tile ao eixo
                    uvs[v0] = new Vector2(z, 0f);
                    uvs[v1] = new Vector2(z, 1f);

                    colors[v0] = Color.white;
                    colors[v1] = Color.white;
                }

                for (int s = 0; s < stationCount - 1; s++)
                {
                    int i0 = vBase + s * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    int ti = tBase + s * 6;
                    tris[ti + 0] = i0;
                    tris[ti + 1] = i2;
                    tris[ti + 2] = i3;
                    tris[ti + 3] = i0;
                    tris[ti + 4] = i3;
                    tris[ti + 5] = i1;
                }
            }

            var mesh = new Mesh
            {
                name = "SmCelestialFeatherVaneMesh",
                hideFlags = HideFlags.DontSave,
                vertices = verts,
                normals = normals,
                uv = uvs,
                colors = colors,
                triangles = tris
            };
            mesh.RecalculateBounds();
            _smCachedFeatherVaneMesh = mesh;
            return mesh;
        }

        private Mesh LoadSmVfxMesh(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_smVfxMeshCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            Mesh mesh = null;
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab != null)
            {
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null) mesh = mf.sharedMesh;
            }
            if (mesh == null)
                mesh = Resources.Load<Mesh>(resourcePath);
            if (mesh != null)
                _smVfxMeshCache[resourcePath] = mesh;
            return mesh;
        }

        private Texture2D LoadSmVfxTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_smVfxTexCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
                _smVfxTexCache[resourcePath] = tex;
            return tex;
        }

        private static Shader ResolveSmShader(string resourcePath, string shaderName)
        {
            if (!string.IsNullOrEmpty(resourcePath))
            {
                var sh = Resources.Load<Shader>(resourcePath);
                if (IsUsableUrpShader(sh)) return sh;
            }
            if (!string.IsNullOrEmpty(shaderName))
            {
                var sh = Shader.Find(shaderName);
                if (IsUsableUrpShader(sh)) return sh;
            }
            return null;
        }

        private Material GetOrCreateSharedSmRibbonMat(
            string key, string mainTexPath, string noiseTexPath,
            float additiveMix, float emissionPower, float alpha, float maxOpacity,
            Vector4 verticalFade, Vector4 scroll)
        {
            string cacheKey = "ribbon:" + key;
            if (_smVfxSharedMatCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var sh = ResolveSmShader("Shaders/VFX/VFX_SkillEnergyRibbon", "PlanetDiscover/VFX/SkillEnergyRibbon");
            Material mat = null;
            Texture2D mainTex = LoadSmVfxTexture(mainTexPath) ?? CreateSoftSpaceDustTexture();
            Texture2D noiseTex = LoadSmVfxTexture(noiseTexPath) ?? mainTex;

            if (sh != null)
            {
                mat = new Material(sh) { name = "SM_Ribbon_" + key, hideFlags = HideFlags.DontSave };
                if (mainTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
                if (noiseTex != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", Color.white);
                if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", new Color(1.6f, 1.6f, 1.7f, 1f));
                if (mat.HasProperty("_EmissionPower")) mat.SetFloat("_EmissionPower", emissionPower);
                if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
                if (mat.HasProperty("_MaxOpacity")) mat.SetFloat("_MaxOpacity", maxOpacity);
                if (mat.HasProperty("_AdditiveMix")) mat.SetFloat("_AdditiveMix", additiveMix);
                if (mat.HasProperty("_Dissolve")) mat.SetFloat("_Dissolve", 0.03f);
                if (mat.HasProperty("_EdgeSoftness")) mat.SetFloat("_EdgeSoftness", 0.16f);
                if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 2.4f);
                if (mat.HasProperty("_FresnelFade")) mat.SetFloat("_FresnelFade", 0.25f);
                if (mat.HasProperty("_ScrollSpeed")) mat.SetVector("_ScrollSpeed", scroll);
                if (mat.HasProperty("_Tiling")) mat.SetVector("_Tiling", new Vector4(1.0f, 1.0f, 2.0f, 2.0f));
                if (mat.HasProperty("_VerticalFade")) mat.SetVector("_VerticalFade", verticalFade);
                if (mat.HasProperty("_WaveAmp")) mat.SetFloat("_WaveAmp", 0.012f);
                if (mat.HasProperty("_WaveFreq")) mat.SetFloat("_WaveFreq", 2.8f);
                mat.renderQueue = (int)RenderQueue.Transparent + 18;
            }
            else
            {
                mat = CreateSmAdditiveTexMaterial(mainTex, Color.white, 1.25f);
            }

            if (mat != null)
                _smVfxSharedMatCache[cacheKey] = mat;
            return mat;
        }

        private Material GetOrCreateSharedSmTrailMat(string mainTexPath)
        {
            string key = string.IsNullOrEmpty(mainTexPath) ? "default_trail" : mainTexPath;
            string cacheKey = "trail:" + key;
            if (_smVfxSharedMatCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            Texture2D mainTex = LoadSmVfxTexture(mainTexPath) ?? LoadSmVfxTexture("Textures/VFX/Laser/vfx_laser_beam_core_tile") ?? CreateSoftSpaceDustTexture();
            Texture2D noiseTex = LoadSmVfxTexture("Textures/VFX/vfx_02_voronoi_energy") ?? mainTex;
            Material mat = null;

            var ribbonSh = ResolveSmShader("Shaders/VFX/VFX_SkillEnergyRibbon", "PlanetDiscover/VFX/SkillEnergyRibbon");
            if (ribbonSh != null)
            {
                mat = new Material(ribbonSh) { name = "SM_Trail_" + key, hideFlags = HideFlags.DontSave };
                if (mainTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
                if (noiseTex != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", Color.white);
                if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", new Color(1.55f, 1.55f, 1.65f, 1f));
                if (mat.HasProperty("_EmissionPower")) mat.SetFloat("_EmissionPower", 1.55f);
                if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 0.85f);
                if (mat.HasProperty("_MaxOpacity")) mat.SetFloat("_MaxOpacity", 0.72f);
                if (mat.HasProperty("_AdditiveMix")) mat.SetFloat("_AdditiveMix", 0.72f);
                if (mat.HasProperty("_Dissolve")) mat.SetFloat("_Dissolve", 0.04f);
                if (mat.HasProperty("_EdgeSoftness")) mat.SetFloat("_EdgeSoftness", 0.16f);
                if (mat.HasProperty("_FresnelFade")) mat.SetFloat("_FresnelFade", 0.0f);
                if (mat.HasProperty("_ScrollSpeed")) mat.SetVector("_ScrollSpeed", new Vector4(1.4f, 0.0f, -0.75f, 0.35f));
                if (mat.HasProperty("_Tiling")) mat.SetVector("_Tiling", new Vector4(1.0f, 1.0f, 2.2f, 1.8f));
                if (mat.HasProperty("_VerticalFade")) mat.SetVector("_VerticalFade", new Vector4(0.20f, 0.20f, 0.08f, 1.0f));
                if (mat.HasProperty("_WaveAmp")) mat.SetFloat("_WaveAmp", 0.0f);
                mat.renderQueue = (int)RenderQueue.Transparent + 18;
            }
            else
            {
                var partSh = ResolveSmShader("Shaders/VFX/VFX_SpaceCosmicParticle", "PlanetDiscover/VFX/SpaceCosmicParticle");
                if (partSh != null)
                {
                    mat = new Material(partSh) { name = "SM_TrailFallback_" + key, hideFlags = HideFlags.DontSave };
                    if (mainTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
                    if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", Color.white);
                    if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
                    if (mat.HasProperty("_UseTex")) mat.SetFloat("_UseTex", 1f);
                    if (mat.HasProperty("_CoreBoost")) mat.SetFloat("_CoreBoost", 1.35f);
                    if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", 3.6f);
                    mat.renderQueue = (int)RenderQueue.Transparent + 18;
                }
                else
                {
                    mat = CreateSmAdditiveTexMaterial(mainTex, Color.white, 1.25f);
                }
            }

            if (mat != null)
                _smVfxSharedMatCache[cacheKey] = mat;
            return mat;
        }

        private Material GetOrCreateSharedSmFresnelMat(string key, string noiseTexPath, float fresnelPower, float emissionPower, float alpha)
        {
            string cacheKey = "fresnel:" + key;
            if (_smVfxSharedMatCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            Material mat = CreateSmFresnelZoneMaterial(noiseTexPath, Color.white, Color.white, fresnelPower, emissionPower, new Vector4(0.22f, 0.35f, -0.18f, 0.28f), 2.5f);
            if (mat != null && mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
            if (mat != null)
                _smVfxSharedMatCache[cacheKey] = mat;
            return mat;
        }

        private Material GetOrCreateSharedSmRockMat()
        {
            const string cacheKey = "rock:meteor";
            if (_smVfxSharedMatCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!IsUsableUrpShader(sh)) return null;

            var mat = new Material(sh) { name = "SM_MeteorRockMat", hideFlags = HideFlags.DontSave };
            Texture2D albedo = LoadSmVfxTexture("Textures/VFX/vfx_comet_black_rock_albedo");
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            Color darkRock = new Color(0.32f, 0.25f, 0.24f, 1.0f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", darkRock);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", darkRock);
            _smVfxSharedMatCache[cacheKey] = mat;
            return mat;
        }

        private void ApplySmProjectileMpb(MeshRenderer mr, Color pri, Color sec, Color coreHdr)
        {
            if (mr == null) return;
            if (_smProjMpb == null) _smProjMpb = new MaterialPropertyBlock();
            _smProjMpb.Clear();
            _smProjMpb.SetColor("_Color", pri);
            _smProjMpb.SetColor("_RimColor", sec);
            _smProjMpb.SetColor("_CoreColor", coreHdr);
            _smProjMpb.SetColor("_BaseColor", pri);
            mr.SetPropertyBlock(_smProjMpb);
        }

        private void ApplySmFresnelMpb(MeshRenderer mr, Color pri, Color rimHdr, float alpha)
        {
            if (mr == null) return;
            if (_smProjMpb == null) _smProjMpb = new MaterialPropertyBlock();
            _smProjMpb.Clear();
            Color mainC = new Color(pri.r, pri.g, pri.b, Mathf.Clamp01(alpha));
            _smProjMpb.SetColor("_Color", mainC);
            _smProjMpb.SetColor("_RimColor", rimHdr);
            _smProjMpb.SetFloat("_Alpha", Mathf.Clamp01(alpha));
            _smProjMpb.SetColor("_BaseColor", mainC);
            mr.SetPropertyBlock(_smProjMpb);
        }

        private Material CreateSmCosmicBeamMaterial(int beamMode, Color pri, Color sec, float lengthMeters, Color coreHdr, Color glowHdr, Color outerHdr)
        {
            var sh = ResolveSmShader("Shaders/PD_CosmicLaserBeamHDR", "PlanetDiscover/VFX/CosmicLaserBeamHDR");
            string mainPath = beamMode == 2
                ? "Textures/VFX/Laser/vfx_laser_beam_arc_tile"
                : (beamMode == 1 ? "Textures/VFX/Laser/vfx_laser_beam_plasma_tile" : "Textures/VFX/Laser/vfx_laser_beam_core_tile");
            Texture2D mainTex = LoadSmVfxTexture(mainPath)
                ?? (beamMode == 2 ? LoadSmVfxTexture("Textures/VFX/vfx_04_lightning_arc") : null)
                ?? CreateSoftSpaceDustTexture();
            Texture2D noiseTex = LoadSmVfxTexture("Textures/VFX/Laser/vfx_laser_beam_plasma_tile")
                ?? LoadSmVfxTexture("Textures/VFX/vfx_03b_fluid_wisps")
                ?? mainTex;

            if (sh != null)
            {
                var mat = new Material(sh) { name = "SM_CosmicBeam_" + beamMode, hideFlags = HideFlags.DontSave };
                if (mainTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
                if (noiseTex != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
                if (mat.HasProperty("_BeamMode")) mat.SetFloat("_BeamMode", beamMode);
                if (mat.HasProperty("_BeamLengthMeters")) mat.SetFloat("_BeamLengthMeters", Mathf.Max(6f, lengthMeters));
                if (mat.HasProperty("_UseMainTex")) mat.SetFloat("_UseMainTex", 0.85f);
                if (mat.HasProperty("_ScrollSpeed")) mat.SetFloat("_ScrollSpeed", beamMode == 2 ? 32f : 42f);
                if (mat.HasProperty("_CritBlend")) mat.SetFloat("_CritBlend", 0f);
                if (mat.HasProperty("_ChargePulse")) mat.SetFloat("_ChargePulse", 0f);
                if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", coreHdr);
                if (mat.HasProperty("_GlowColor")) mat.SetColor("_GlowColor", glowHdr);
                if (mat.HasProperty("_OuterColor")) mat.SetColor("_OuterColor", outerHdr);
                mat.renderQueue = (int)RenderQueue.Transparent + 22;
                return mat;
            }

            var ribbonSh = ResolveSmShader("Shaders/VFX/VFX_SkillEnergyRibbon", "PlanetDiscover/VFX/SkillEnergyRibbon");
            if (ribbonSh != null)
            {
                var mat = new Material(ribbonSh) { name = "SM_CosmicBeamFallback_" + beamMode, hideFlags = HideFlags.DontSave };
                if (mainTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
                if (noiseTex != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", pri);
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", sec);
                if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", new Color(coreHdr.r, coreHdr.g, coreHdr.b, 1f));
                if (mat.HasProperty("_AdditiveMix")) mat.SetFloat("_AdditiveMix", 0.80f);
                if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 0.90f);
                mat.renderQueue = (int)RenderQueue.Transparent + 22;
                return mat;
            }

            return CreateSmAdditiveTexMaterial(mainTex, new Color(pri.r, pri.g, pri.b, 0.85f), 1.8f);
        }

        private static void UpdateSmBeamMaterialFade(Material mat, Color coreHdr, Color glowHdr, Color outerHdr, float lengthMeters, float fade01)
        {
            if (mat == null) return;
            float f = Mathf.Clamp01(fade01);
            if (mat.HasProperty("_BeamLengthMeters"))
                mat.SetFloat("_BeamLengthMeters", Mathf.Max(6f, lengthMeters));
            if (mat.HasProperty("_CoreColor") && mat.HasProperty("_GlowColor") && mat.HasProperty("_OuterColor"))
            {
                mat.SetColor("_CoreColor", coreHdr * f);
                mat.SetColor("_GlowColor", glowHdr * f);
                mat.SetColor("_OuterColor", outerHdr * f);
            }
            else if (mat.HasProperty("_Alpha"))
            {
                mat.SetFloat("_Alpha", f * 0.9f);
            }
            else
            {
                SetMaterialAlphaBoth(mat, f * 0.85f);
            }
        }

        private Material CreateSmFresnelZoneMaterial(string noiseTexPath, Color mainCol, Color rimHdr, float fresnelPower, float emissionPower, Vector4 scroll, float tiling)
        {
            Texture2D noiseTex = LoadSmVfxTexture(noiseTexPath) ?? LoadSmVfxTexture("Textures/VFX/vfx_02_voronoi_energy") ?? CreateSoftSpaceDustTexture();
            var sh = ResolveSmShader("Shaders/VFX/VFX_EnergyFresnel", "PlanetDiscover/VFX/EnergyFresnel");
            if (sh != null)
            {
                var mat = new Material(sh) { name = "SM_FresnelZone", hideFlags = HideFlags.DontSave };
                if (noiseTex != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", mainCol);
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimHdr);
                if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", fresnelPower);
                if (mat.HasProperty("_EmissionPower")) mat.SetFloat("_EmissionPower", emissionPower);
                if (mat.HasProperty("_ScrollSpeed")) mat.SetVector("_ScrollSpeed", scroll);
                if (mat.HasProperty("_Tiling")) mat.SetVector("_Tiling", new Vector4(tiling, tiling, 0f, 0f));
                if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 0.35f);
                mat.renderQueue = (int)RenderQueue.Transparent + 12;
                return mat;
            }
            return CreateSmAdditiveTexMaterial(noiseTex, new Color(mainCol.r, mainCol.g, mainCol.b, 0.25f), 1.35f);
        }

        private static void SetSmZoneMaterialAlpha(Material mat, float alpha)
        {
            if (mat == null) return;
            float a = Mathf.Clamp01(alpha);
            if (mat.HasProperty("_Alpha"))
                mat.SetFloat("_Alpha", a);
            SetMaterialAlphaBoth(mat, a);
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
            if (!IsUsableUrpShader(sh)) return null;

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
