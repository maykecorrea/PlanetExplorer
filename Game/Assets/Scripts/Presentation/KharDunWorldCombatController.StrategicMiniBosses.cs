using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador parcial dos 4 Mini-Bosses Estratégicos AAA em Khar-Dûn (Cenário A):
    /// - Instancia os 4 modelos articulados com esqueleto completo e 8 clipes (Spawn, Idle, Walk, Attack, Defend, CastMagic, Skill, Death).
    /// - Executa 3 habilidades únicas por Mini-Boss (12 skills no total) com telégrafo 3D, VFX URP,
    ///   postura defensiva reativa (-40% dano + domo Ward) e UI-UX exclusiva via PlanetaryMonsterSkillUxOverlay.
    /// - Respawn exato de 15 minutos (900 s) persistido na sessão (StrategicMiniBossRespawnTracker.Shared),
    ///   exibindo marcador sempre visível no minimapa com contagem regressiva MM:SS quando derrotado.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public bool IsStrategicMiniBoss;
            public StrategicMiniBossPlacementDef MiniBossPlacement;
            public PlanetaryMonsterSpeciesDef MiniBossSpecies;
            public PlanetaryMonsterAnimationDriver MiniBossAnim;
            public float MiniBossWard;
            public float MiniBossMaxWard;
            public float[] MiniBossSkillCooldowns;
            public int MiniBossCastingSkillIndex = -1;
            public float MiniBossCastElapsed;
            public float MiniBossCastDuration;
            public Vector3 MiniBossCastOrigin;
            public Vector3 MiniBossCastDir = Vector3.forward;
            public GameObject MiniBossTelegraphRing;
            public float MiniBossTelegraphRemaining;
            public GameObject MiniBossWardDome;
            public float MiniBossDefendTimer;
            public float MiniBossReactiveDefendCd;
            public float MiniBossSustainedFocusTimer;
            public float MiniBossTimeSinceDamaged = 999f;
            public Color MiniBossPrimaryColor = Color.white;
            public Color MiniBossSecondaryColor = Color.white;
            public float MiniBossAnimPhase;
            public ElementType MiniBossLastReflectElement = ElementType.Physical;
            public bool MiniBossHasReflectElement;
        }

        private const float MiniBossDefendStanceDurationSec = 2.40f;
        private const float MiniBossDefendStanceCooldownSec = 14.0f;
        private const float MiniBossDefendMitigationMult = 0.60f;
        private const float MiniBossSustainedFocusThresholdSec = 14.0f;
        private const float MiniBossWardRegenDelaySec = 8.0f;
        private const float MiniBossWardRegenPctPerSec = 0.08f;
        private const float MiniBossAutoCardRangeMeters = 18.0f;
        private const float MiniBossTelegraphMaxRangeMeters = 28.0f;
        private const float MiniBossConeHalfAngleDeg = 30.0f;
        private const float MiniBossReflectRatio = 0.25f;
        private const float MiniBossMaxAttackYDeltaMeters = 3.5f;

        private sealed class MiniBossDebuffEntry
        {
            public StatusEffectType Effect;
            public string SourceSpeciesId;
            public string IconPath;
            public float RemainingSec;
            public float TotalDurationSec;
            public string PrimaryHex;
        }

        private PlanetaryMonsterSkillUxOverlay _miniBossOverlay;
        private WorldEnemy _miniBossCardOwner;
        private CombatUnitState _miniBossDebuffOwner;
        private readonly System.Random _fallbackMiniBossRng = new System.Random();
        private readonly Dictionary<Color32, Material> _miniBossTelegraphMaterials = new Dictionary<Color32, Material>(8);
        private readonly List<MiniBossDebuffEntry> _miniBossDebuffs = new List<MiniBossDebuffEntry>(6);
        private readonly Dictionary<CombatUnitState, List<MiniBossDebuffEntry>> _miniBossDebuffsByUnit =
            new Dictionary<CombatUnitState, List<MiniBossDebuffEntry>>(4);
        private readonly List<PlanetaryMonsterSkillUxOverlay.PlanetaryDebuffPillData> _miniBossDebuffSnapshot =
            new List<PlanetaryMonsterSkillUxOverlay.PlanetaryDebuffPillData>(6);
        private Transform _miniBossVfxRoot;

        private bool ShouldSuppressMiniBossOverlay()
        {
            return MenuOpenState.IsAnyFullMenuOpen || _heroDeathTimer > 0f || Hero == null;
        }

        private bool IsStrategicMiniBossCardActive()
        {
            if (_miniBossOverlay == null || !_miniBossOverlay.IsMounted || !Application.isPlaying || ShouldSuppressMiniBossOverlay())
                return false;
            if (_miniBossCardOwner == null || !_miniBossCardOwner.IsStrategicMiniBoss || !IsAlive(_miniBossCardOwner))
                return false;
            if (_target != null && IsAlive(_target) && !_target.IsStrategicMiniBoss)
                return false;
            return true;
        }

        private bool IsStrategicMiniBossOverlayOwningTarget(WorldEnemy e)
        {
            if (e == null || !e.IsStrategicMiniBoss || _miniBossOverlay == null || !_miniBossOverlay.IsMounted || !Application.isPlaying)
                return false;
            if (ShouldSuppressMiniBossOverlay())
                return false;
            return _miniBossCardOwner == e || _target == e;
        }

        private bool HasAnyStrategicMiniBoss()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                if (_enemies[i] != null && _enemies[i].IsStrategicMiniBoss)
                    return true;
            }
            return false;
        }

        private void ClearMiniBossDebuffs()
        {
            _miniBossDebuffs.Clear();
            _miniBossDebuffsByUnit.Clear();
            _miniBossDebuffSnapshot.Clear();
            _miniBossDebuffOwner = Hero;
        }

        private void RebuildMiniBossDebuffsForUnit(CombatUnitState unit)
        {
            _miniBossDebuffs.Clear();
            _miniBossDebuffSnapshot.Clear();
            _miniBossDebuffOwner = unit;
            if (unit == null) return;
            if (!_miniBossDebuffsByUnit.TryGetValue(unit, out var list) || list == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var d = list[i];
                float liveRem = GetLiveStatusRemainingSeconds(unit, d.Effect);
                if (liveRem <= 0f)
                {
                    list.RemoveAt(i);
                    continue;
                }
                d.RemainingSec = liveRem;
                if (d.RemainingSec > d.TotalDurationSec)
                    d.TotalDurationSec = d.RemainingSec;
            }
            for (int i = 0; i < list.Count; i++)
                _miniBossDebuffs.Add(list[i]);
        }

        private void ClearMiniBossDebuffsForSpecies(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId)) return;
            for (int i = _miniBossDebuffs.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_miniBossDebuffs[i].SourceSpeciesId, speciesId, StringComparison.OrdinalIgnoreCase))
                    _miniBossDebuffs.RemoveAt(i);
            }
            foreach (var kv in _miniBossDebuffsByUnit)
            {
                var list = kv.Value;
                if (list == null) continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(list[i].SourceSpeciesId, speciesId, StringComparison.OrdinalIgnoreCase))
                        list.RemoveAt(i);
                }
            }
        }

        private void HideStrategicMiniBossOverlay()
        {
            _miniBossCardOwner = null;
            if (_miniBossOverlay != null)
            {
                _miniBossOverlay.HideAll();
                _miniBossOverlay.SetVisible(false);
            }
        }

        private void EnsureMiniBossInfrastructure()
        {
            if (_miniBossVfxRoot == null)
            {
                var go = new GameObject("PD_StrategicMiniBoss_Vfx");
                go.transform.SetParent(transform, false);
                _miniBossVfxRoot = go.transform;
            }
            if (Application.isPlaying)
            {
                if (_miniBossOverlay == null)
                    _miniBossOverlay = new PlanetaryMonsterSkillUxOverlay();
                if (!_miniBossOverlay.IsMounted)
                {
                    _miniBossOverlay.EnsureMounted(null);
                    if (_miniBossOverlay.IsMounted)
                    {
                        _miniBossOverlay.HideAll();
                        _miniBossOverlay.SetVisible(false);
                    }
                }
            }
        }

        private void DisposeStrategicMiniBossOverlay()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.IsStrategicMiniBoss)
                    AbortStrategicMiniBossCast(e, clearDefend: true);
            }
            _miniBossCardOwner = null;
            if (_miniBossOverlay != null)
            {
                _miniBossOverlay.HideAll();
                _miniBossOverlay.Dispose();
                _miniBossOverlay = null;
            }
            foreach (var kv in _miniBossTelegraphMaterials)
            {
                if (kv.Value != null)
                    Destroy(kv.Value);
            }
            _miniBossTelegraphMaterials.Clear();
            ClearMiniBossDebuffs();
        }

        private void SpawnStrategicMiniBossesIfCenarioA()
        {
            if (_scene == null || _scene.SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave)
                return;

            EnsureMiniBossInfrastructure();
            var placements = StrategicMiniBossCatalog.AllCenarioAMiniBosses;
            var nav = Nav;
            float nowSec = Time.realtimeSinceStartup;
            bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;

            for (int i = 0; i < placements.Count; i++)
            {
                var placement = placements[i];
                if (placement?.Species == null) continue;

                // Evita duplicação caso rebuild seja chamado mais de uma vez
                bool exists = false;
                for (int k = 0; k < _enemies.Count; k++)
                {
                    if (_enemies[k] != null && string.Equals(_enemies[k].SpeciesId, placement.SpeciesId, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists) continue;

                var prefab = Resources.Load<GameObject>(placement.Species.ModelResourcePath);
                if (prefab == null)
                {
                    Debug.LogError($"[StrategicMiniBosses] Missing prefab for '{placement.SpeciesId}' at Resources/{placement.Species.ModelResourcePath}");
                    continue;
                }

                float wx = KharDunCenarioAGridData.GridToWorldX(placement.GridX);
                float wz = KharDunCenarioAGridData.GridToWorldZ(placement.GridY);
                if (nav != null && EnemyRespawnRules.TryResolveSpawnPoint(nav, wx, wz, out float rx, out float rz))
                {
                    wx = rx;
                    wz = rz;
                }
                float gridY = nav != null && nav.WorldToCell(wx, wz, out int gx, out int gy) ? nav.CellWorldY(gx, gy) : 0.45f;
                float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(wx, gridY + 2f, wz), gridY, null, _scene.HeroTransform, 1.2f);

                var root = new GameObject($"StrategicMiniBoss_{placement.SpeciesId}");
                root.transform.SetParent(transform, false);
                root.transform.position = new Vector3(wx, groundY, wz);
                root.transform.rotation = Quaternion.Euler(0f, placement.YawDegrees, 0f);

                var modelGo = Instantiate(prefab, root.transform, false);
                modelGo.name = $"{placement.SpeciesId}_Model";
                modelGo.transform.localPosition = Vector3.zero;
                modelGo.transform.localRotation = Quaternion.identity;

                // Remove qualquer MeshCollider estático vindo do FBX e mantém apenas um CapsuleCollider trigger de seleção
                foreach (var oldCol in modelGo.GetComponentsInChildren<Collider>(true))
                    if (oldCol != null) Destroy(oldCol);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(modelGo.transform, placement.Species.ScaleMeters);

                // Alinha base do modelo no chão local da raiz
                if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(modelGo.transform, out Bounds mb))
                {
                    float lift = root.transform.position.y - mb.min.y;
                    modelGo.transform.localPosition += new Vector3(0f, lift, 0f);
                }

                var cap = root.AddComponent<CapsuleCollider>();
                cap.isTrigger = true;
                cap.radius = Mathf.Max(1.05f, placement.Species.HitRadiusMeters * 0.72f);
                cap.height = Mathf.Max(2.4f, placement.Species.ScaleMeters);
                cap.center = new Vector3(0f, cap.height * 0.5f, 0f);

                var animDriver = root.AddComponent<PlanetaryMonsterAnimationDriver>();
                animDriver.Initialize(placement.Species, modelGo.transform);

                Color pri = ParseMiniBossHex(placement.Species.PrimaryHex, new Color(0.95f, 0.45f, 0.30f));
                Color sec = ParseMiniBossHex(placement.Species.SecondaryHex, new Color(1.00f, 0.85f, 0.48f));

                string socketName = string.Equals(placement.SpeciesId, StrategicMiniBossCatalog.IdHydraGeneral, StringComparison.OrdinalIgnoreCase)
                    ? StrategicMiniBossCatalog.QuarryHydraSocketName
                    : ("Strategic_" + placement.ArenaId);

                var e = new WorldEnemy
                {
                    Id = "miniboss_" + placement.SpeciesId,
                    SocketName = socketName,
                    SpeciesId = placement.SpeciesId,
                    Name = isEng ? placement.Species.NameEn : placement.Species.NamePt,
                    Rank = MonsterCombatRank.General,
                    Level = placement.Level,
                    MaxHp = Mathf.Max(1, Mathf.RoundToInt(placement.Species.MaxHp)),
                    Hp = Mathf.Max(1, Mathf.RoundToInt(placement.Species.MaxHp)),
                    Atk = Mathf.Max(1, Mathf.RoundToInt(placement.Species.Attack)),
                    Def = Mathf.Max(0, Mathf.RoundToInt(placement.Species.Defense)),
                    T = root.transform,
                    GroundY = groundY,
                    FootOffsetY = 0f,
                    Height = placement.Species.ScaleMeters,
                    Radius = placement.Species.HitRadiusMeters,
                    Home = new Vector3(wx, groundY, wz),
                    HomeYaw = placement.YawDegrees,
                    HomeYawSet = true,
                    State = EnemyState.Idle,
                    AttackRange = Mathf.Max(3.6f, placement.Species.PreferredCombatRangeMeters),
                    MoveSpeed = placement.Species.MoveSpeed,
                    AttackCd = MonsterAttackRules.FirstAttackDelaySeconds,
                    IsStrategicMiniBoss = true,
                    MiniBossPlacement = placement,
                    MiniBossSpecies = placement.Species,
                    MiniBossAnim = animDriver,
                    MiniBossMaxWard = placement.Species.MaxWard,
                    MiniBossWard = placement.Species.MaxWard,
                    MiniBossSkillCooldowns = new[] { 2.5f + i * 0.6f, 6.0f + i * 0.8f, 10.0f + i * 1.0f },
                    MiniBossPrimaryColor = pri,
                    MiniBossSecondaryColor = sec,
                    MiniBossAnimPhase = i * 1.37f
                };

                SnapSpawnToGround(e, root.transform, placement.Species.HitRadiusMeters, placement.Species.ScaleMeters, updateHome: true);
                wx = root.transform.position.x;
                wz = root.transform.position.z;
                groundY = e.GroundY;

                ArmWorldEnemy(e);
                _enemies.Add(e);

                // Persiste o respawn de 15 minutos (900 s) mesmo se o jogador trocou de cena e voltou
                float remRespawn = StrategicMiniBossRespawnTracker.Shared.GetRemainingRespawnSeconds(placement.SpeciesId, nowSec);
                if (remRespawn > 0f)
                {
                    e.Hp = 0;
                    e.State = EnemyState.Dead;
                    e.Respawn.Begin(remRespawn);
                    e.StrategicTrackerArmed = true;
                    root.SetActive(false);
                }
                else
                {
                    animDriver.TriggerSpawn();
                    if (_miniBossVfxRoot != null)
                        PlanetaryMonsterVfxFactory.SpawnEmergenceRing(_miniBossVfxRoot, new Vector3(wx, groundY, wz), placement.Species.HitRadiusMeters * 1.45f, pri);
                }
            }
        }

        private void AbortStrategicMiniBossCast(WorldEnemy e, bool clearDefend = false)
        {
            if (e == null) return;
            if (e.IsStrategicMiniBoss)
            {
                e.MiniBossCastingSkillIndex = -1;
                e.MiniBossCastElapsed = 0f;
                e.MiniBossCastDuration = 0f;
                e.MiniBossCastDir = Vector3.forward;
                CleanupMiniBossTelegraph(e);
                if (clearDefend)
                {
                    e.MiniBossDefendTimer = 0f;
                    e.MiniBossHasReflectElement = false;
                    e.MiniBossLastReflectElement = ElementType.Physical;
                    CleanupMiniBossWardDome(e);
                }
                e.MiniBossAnim?.CancelActionOneShot(clearDefend: clearDefend);
            }
            CancelCustomMonsterSkill(e);
        }

        private bool IsAnyStrategicMiniBossTelegraphing(WorldEnemy except)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var o = _enemies[i];
                if (o == null || o == except || !o.IsStrategicMiniBoss || o.T == null || !o.T.gameObject.activeInHierarchy) continue;
                if (o.State == EnemyState.Dead || o.State == EnemyState.Dying || o.State == EnemyState.Idle || o.State == EnemyState.Return || o.Hp <= 0) continue;
                if (o.IsPhysicsLevitated || IsCrowdControlled(o)) continue;
                if (o.MiniBossCastingSkillIndex < 0 || o.MiniBossCastDuration <= 0.01f || o.MiniBossCastElapsed >= o.MiniBossCastDuration) continue;
                var sk = o.MiniBossSpecies?.GetSkill(o.MiniBossCastingSkillIndex);
                if (!IsOffensiveTelegraphSkill(sk)) continue;
                return true;
            }
            return false;
        }

        private void TickStrategicMiniBossTimers(WorldEnemy e, float dt)
        {
            if (e == null || !e.IsStrategicMiniBoss) return;
            e.MiniBossTimeSinceDamaged += dt;
            if (e.MiniBossDefendTimer > 0f) e.MiniBossDefendTimer = Mathf.Max(0f, e.MiniBossDefendTimer - dt);
            if (e.MiniBossReactiveDefendCd > 0f) e.MiniBossReactiveDefendCd = Mathf.Max(0f, e.MiniBossReactiveDefendCd - dt);

            if (e.MiniBossTelegraphRemaining > 0f)
            {
                e.MiniBossTelegraphRemaining = Mathf.Max(0f, e.MiniBossTelegraphRemaining - dt);
                if (e.MiniBossTelegraphRemaining <= 0f && e.MiniBossCastingSkillIndex < 0)
                    CleanupMiniBossTelegraph(e);
            }
            else if (e.MiniBossTelegraphRing != null && e.MiniBossCastingSkillIndex < 0)
            {
                CleanupMiniBossTelegraph(e);
            }

            // Auto-cura de invariante: nenhum cast/telégrafo sobrevive fora de combate ou sem skill válida
            if (e.MiniBossCastingSkillIndex >= 0)
            {
                bool invalidOwner = e.T == null
                    || !e.T.gameObject.activeInHierarchy
                    || e.State == EnemyState.Idle
                    || e.State == EnemyState.Return
                    || e.State == EnemyState.Dead
                    || e.State == EnemyState.Dying
                    || e.Hp <= 0
                    || e.MiniBossCastDuration <= 0.01f
                    || e.MiniBossSpecies?.GetSkill(e.MiniBossCastingSkillIndex) == null;
                if (invalidOwner)
                    AbortStrategicMiniBossCast(e, clearDefend: e.State == EnemyState.Idle || e.State == EnemyState.Return || e.State == EnemyState.Dead || e.State == EnemyState.Dying);
            }

            if (e.MiniBossSkillCooldowns != null)
            {
                for (int s = 0; s < e.MiniBossSkillCooldowns.Length; s++)
                    if (e.MiniBossSkillCooldowns[s] > 0f)
                        e.MiniBossSkillCooldowns[s] = Mathf.Max(0f, e.MiniBossSkillCooldowns[s] - dt);
            }

            // Regenera Ward lentamente fora de combate
            if (e.State == EnemyState.Idle && e.MiniBossTimeSinceDamaged >= MiniBossWardRegenDelaySec && e.MiniBossWard < e.MiniBossMaxWard)
                e.MiniBossWard = Mathf.Min(e.MiniBossMaxWard, e.MiniBossWard + e.MiniBossMaxWard * MiniBossWardRegenPctPerSec * dt);

            // Se estava sendo focado mas o jogador fugiu/parou, decai timer
            if (e.MiniBossTimeSinceDamaged > 3.5f)
                e.MiniBossSustainedFocusTimer = Mathf.Max(0f, e.MiniBossSustainedFocusTimer - dt * 2f);
            else if (e.State == EnemyState.Chase || e.State == EnemyState.Attack)
                e.MiniBossSustainedFocusTimer += dt;

            if (e.State == EnemyState.Idle)
                TryTriggerStrategicMiniBossBuffWarning(e);

            if (e.MiniBossAnim != null && e.State != EnemyState.Dead && e.State != EnemyState.Dying)
            {
                bool staleOrStationary = (_moveFrame - e.LastMoveFrame) > 1
                    || e.State == EnemyState.Idle
                    || e.MiniBossCastingSkillIndex >= 0;
                if (staleOrStationary)
                    e.Velocity = Vector3.zero;
                float planarSpeed = staleOrStationary ? 0f : Mathf.Sqrt(e.Velocity.x * e.Velocity.x + e.Velocity.z * e.Velocity.z);
                float speed01 = Mathf.Clamp01(planarSpeed / Mathf.Max(0.5f, e.MoveSpeed));
                e.MiniBossAnim.TickAnimation(dt, speed01, 0f, e.MiniBossDefendTimer > 0f, e.MiniBossAnimPhase);
            }
        }

        private void TryTriggerStrategicMiniBossBuffWarning(WorldEnemy e)
        {
            if (e == null || !e.IsStrategicMiniBoss || e.MiniBossSpecies == null || e.T == null) return;
            if (!IsAlive(e) || !e.T.gameObject.activeInHierarchy) return;
            if (ShouldSuppressMiniBossOverlay() || _heroInSafeArea || BossBuffWarningModalOverlay.IsAnyOpen || Session == null) return;

            var sp = e.MiniBossSpecies;
            string bossId = !string.IsNullOrEmpty(sp.SpeciesId) ? sp.SpeciesId : e.SpeciesId;
            if (string.IsNullOrEmpty(bossId)) return;

            float aggroRadius = sp.AggroRangeMeters > 0f ? sp.AggroRangeMeters : 18f;
            if (FlatDist(HeroPos, e.T.position) > aggroRadius + 6f) return;

            if (!BossBuffWarningModalOverlay.CanTriggerForBoss(Session, bossId, false)) return;

            bool isEng = Session.ActiveLanguage == Core.GameLanguage.EN;
            string displayName = isEng
                ? (!string.IsNullOrEmpty(sp.NameEn) ? sp.NameEn : (!string.IsNullOrEmpty(sp.NamePt) ? sp.NamePt : e.Name))
                : (!string.IsNullOrEmpty(sp.NamePt) ? sp.NamePt : (!string.IsNullOrEmpty(sp.NameEn) ? sp.NameEn : e.Name));
            int level = e.Level > 0 ? e.Level : (e.MiniBossPlacement != null && e.MiniBossPlacement.Level > 0 ? e.MiniBossPlacement.Level : sp.MinLevel);

            BossBuffWarningModalOverlay.TryShowForBoss(
                Session,
                bossId,
                fallbackDisplayName: displayName,
                fallbackLevel: level,
                isFinalBoss: false,
                isBossDefeated: false,
                isKoorCenarioC: false);
        }

        private bool TickStrategicMiniBossCombat(WorldEnemy e, Vector3 targetPos, float distToTarget, bool targetPartner, float dt)
        {
            if (e == null || e.T == null || !e.IsStrategicMiniBoss || e.MiniBossSpecies == null) return false;

            TryTriggerStrategicMiniBossBuffWarning(e);
            if (BossBuffWarningModalOverlay.IsAnyOpen)
                return true;

            if (IsCrowdControlled(e))
            {
                if (e.MiniBossCastingSkillIndex >= 0)
                    AbortStrategicMiniBossCast(e, clearDefend: false);
                return false;
            }

            Transform targetTransform = ResolveMonsterSkillTargetTransform(targetPos, targetPartner, out bool targetIsExtraAlly);
            bool targetInSafeArea = targetIsExtraAlly
                ? (_safeAreaEnabled && SafeAreaRules.BlocksIncomingDamage(IsInSafeArea(targetPos)))
                : SafeAreaBlocksDamage(targetPartner);

            // 1. Se já está conjurando uma das 3 habilidades exclusivas, avança telégrafo e dispara no fim
            if (e.MiniBossCastingSkillIndex >= 0)
            {
                var skill = e.MiniBossSpecies.GetSkill(e.MiniBossCastingSkillIndex);
                if (skill == null || e.MiniBossCastDuration <= 0.01f)
                {
                    AbortStrategicMiniBossCast(e, clearDefend: false);
                    return false;
                }

                if (!IsSelfCenteredMiniBossDelivery(skill.DeliveryKind) && targetInSafeArea)
                {
                    AbortStrategicMiniBossCast(e, clearDefend: false);
                    return false;
                }

                e.MiniBossCastElapsed += dt;
                if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath)
                {
                    FaceTowards(e, e.T.position + e.MiniBossCastDir * 4f, dt);
                    if (e.MiniBossTelegraphRing != null)
                        e.MiniBossTelegraphRing.transform.SetPositionAndRotation(
                            new Vector3(e.T.position.x, e.GroundY + 0.09f, e.T.position.z),
                            Quaternion.LookRotation(e.MiniBossCastDir, Vector3.up));
                }
                else
                {
                    FaceTowards(e, targetPos, dt);
                    if (e.MiniBossTelegraphRing != null && IsSelfCenteredMiniBossDelivery(skill.DeliveryKind))
                        e.MiniBossTelegraphRing.transform.position = new Vector3(e.T.position.x, e.GroundY + 0.09f, e.T.position.z);
                }

                if (e.MiniBossCastElapsed >= e.MiniBossCastDuration)
                {
                    ResolveStrategicMiniBossSkill(e, skill, targetPos, targetPartner);
                }
                return true;
            }

            if (e.AttackImpactTimer >= 0f || e.MiniBossDefendTimer > 0f)
                return false;

            // 2. Seleciona próxima habilidade pronta (regra justa: máx. 1 telégrafo ofensivo simultâneo)
            int nextIdx = StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                e.MiniBossSpecies,
                e.MiniBossSkillCooldowns,
                distToTarget,
                e.MiniBossWard,
                e.MiniBossMaxWard,
                IsAnyStrategicMiniBossTelegraphing(e));

            if (nextIdx >= 0)
            {
                var selectedSkill = e.MiniBossSpecies.GetSkill(nextIdx);
                bool isPureSelfWard = selectedSkill != null
                    && selectedSkill.GrantsWardPct > 0f
                    && selectedSkill.DamageMultiplier <= 0f
                    && IsSelfCenteredMiniBossDelivery(selectedSkill.DeliveryKind);

                if (!isPureSelfWard)
                {
                    Vector3 alignedTargetPos = targetIsExtraAlly && _scene != null
                        ? new Vector3(targetPos.x, targetPos.y - _scene.ExtraAllyFootOffsetY, targetPos.z)
                        : targetPos;
                    if (targetInSafeArea || Mathf.Abs(GroundAt(e).y - alignedTargetPos.y) > MiniBossMaxAttackYDeltaMeters)
                        return false;

                    bool hasClearLos = HasDirectAttackLineOfSight(e, GroundAt(e), alignedTargetPos, targetTransform);
                    if (!hasClearLos)
                        return false;
                }

                StartStrategicMiniBossSkillCast(e, nextIdx, targetPos);
                return true;
            }

            return false;
        }

        private void StartStrategicMiniBossSkillCast(WorldEnemy e, int slotIndex, Vector3 targetPos)
        {
            var skill = e.MiniBossSpecies?.GetSkill(slotIndex);
            if (skill == null || e.T == null) return;

            e.Velocity = Vector3.zero;
            e.MiniBossCastingSkillIndex = slotIndex;
            e.MiniBossCastElapsed = 0f;
            e.MiniBossCastDuration = Mathf.Max(0.75f, skill.CastTimeSec);

            // Inicia o cooldown no começo do cast para que interrupções por CC não permitam reconjurar imediatamente
            if (e.MiniBossSkillCooldowns != null && slotIndex >= 0 && slotIndex < e.MiniBossSkillCooldowns.Length)
                e.MiniBossSkillCooldowns[slotIndex] = Mathf.Max(4.0f, skill.CooldownSec);

            Vector3 monsterGround = GroundAt(e);
            Vector3 flatDir = targetPos - monsterGround;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.001f)
            {
                flatDir = e.T.forward;
                flatDir.y = 0f;
            }
            e.MiniBossCastDir = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.forward;

            bool isSelfCentered = IsSelfCenteredMiniBossDelivery(skill.DeliveryKind);
            e.MiniBossCastOrigin = isSelfCentered ? monsterGround : targetPos;
            e.ShowBarTimer = Mathf.Max(e.ShowBarTimer, e.MiniBossCastDuration + 1.5f);

            if (skill.AnimState == PlanetaryMonsterAnimState.Defend)
                e.MiniBossAnim?.TriggerDefend(e.MiniBossCastDuration);
            else if (skill.AnimState == PlanetaryMonsterAnimState.CastMagic)
                e.MiniBossAnim?.TriggerCastMagic(e.MiniBossCastDuration);
            else if (skill.AnimState == PlanetaryMonsterAnimState.Attack)
                e.MiniBossAnim?.TriggerAttack(e.MiniBossCastDuration);
            else
                e.MiniBossAnim?.TriggerSkill(e.MiniBossCastDuration);
            MysticAudioRuntimeService.PlayMonster(e.SpeciesId, MysticMonsterAction.Skill, e.T.position, skill.IsUltimate ? 1.0f : 0.9f);

            // Anel ou cone telégrafo 3D no solo com raio idêntico ao raio real de impacto
            CleanupMiniBossTelegraph(e);
            float radius = ComputeMiniBossSkillHitRadius(e, skill);
            bool isCone = skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath;
            bool isWardOnly = !IsOffensiveTelegraphSkill(skill);
            Color ringColor = isWardOnly ? new Color(0.32f, 0.92f, 1.0f) : e.MiniBossPrimaryColor;
            float telegraphGroundY = SampleMiniBossTelegraphGroundY(e, e.MiniBossCastOrigin, isSelfCentered ? e.GroundY : targetPos.y);
            e.MiniBossTelegraphRing = SpawnMiniBossTelegraphRing(
                new Vector3(e.MiniBossCastOrigin.x, telegraphGroundY + 0.09f, e.MiniBossCastOrigin.z),
                radius,
                ringColor,
                isCone,
                e.MiniBossCastDir);
            e.MiniBossTelegraphRemaining = e.MiniBossCastDuration;
        }

        private void ResolveStrategicMiniBossSkill(WorldEnemy e, PlanetaryMonsterSkillDef skill, Vector3 targetPos, bool targetPartner)
        {
            int slot = e.MiniBossCastingSkillIndex;
            Vector3 castDir = e.MiniBossCastDir;
            e.MiniBossCastingSkillIndex = -1;
            e.MiniBossCastElapsed = 0f;
            e.MiniBossCastDuration = 0f;
            e.MiniBossCastDir = Vector3.forward;
            CleanupMiniBossTelegraph(e);

            if (skill == null || e.T == null) return;
            if (e.MiniBossSkillCooldowns != null && slot >= 0 && slot < e.MiniBossSkillCooldowns.Length)
                e.MiniBossSkillCooldowns[slot] = Mathf.Max(4.0f, skill.CooldownSec);

            Color pri = ParseMiniBossHex(skill.PrimaryHex, e.MiniBossPrimaryColor);
            Color sec = ParseMiniBossHex(skill.SecondaryHex, e.MiniBossSecondaryColor);
            bool isSelfCentered = IsSelfCenteredMiniBossDelivery(skill.DeliveryKind);
            Vector3 monsterGround = GroundAt(e);
            Vector3 impactOrigin = isSelfCentered ? monsterGround : e.MiniBossCastOrigin;
            bool checkFromLiveCaster = isSelfCentered || skill.DeliveryKind != PlanetaryMonsterSkillDelivery.HazardZone;
            bool isConeBreath = skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath;
            bool isWardSkill = skill.GrantsWardPct > 0f || skill.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion;
            bool isPureWardOnly = isWardSkill && skill.DamageMultiplier <= 0f;
            bool skipVfxPayload = isPureWardOnly || skill.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion;
            bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;

            if (!isPureWardOnly)
                MysticAudioRuntimeService.PlayMonster(e.SpeciesId, MysticMonsterAction.Attack, e.T.position, skill.IsUltimate ? 1.0f : 0.85f);

            // Não chama BuildWardBastion via SpawnSkillPayload para evitar WardDome duplicado e órfão (parent=null)
            if (_miniBossVfxRoot != null && !skipVfxPayload)
            {
                Vector3 vfxOrigin;
                Vector3 vfxTarget;
                if (isConeBreath)
                {
                    if (e.MiniBossAnim != null && e.MiniBossAnim.TryGetPrimaryHeadWorldPosition(out Vector3 headPos))
                        vfxOrigin = headPos;
                    else
                        vfxOrigin = e.T.position + Vector3.up * (e.Height * 0.62f);

                    Vector3 aimDir = new Vector3(castDir.x, 0f, castDir.z);
                    if (aimDir.sqrMagnitude < 0.001f) aimDir = Vector3.forward;
                    aimDir.Normalize();
                    float coneDist = Mathf.Max(4.5f, skill.RangeMeters);
                    float targetY = targetPos.y + 1.0f;
                    vfxTarget = new Vector3(vfxOrigin.x + aimDir.x * coneDist, targetY, vfxOrigin.z + aimDir.z * coneDist);
                }
                else
                {
                    vfxOrigin = monsterGround;
                    float vfxTargetY = isSelfCentered
                        ? e.GroundY
                        : SampleMiniBossTelegraphGroundY(e, impactOrigin, impactOrigin.y);
                    vfxTarget = new Vector3(impactOrigin.x, vfxTargetY, impactOrigin.z);
                }

                float hitRadiusOverride = (!isConeBreath && !isWardSkill) ? ComputeMiniBossSkillHitRadius(e, skill) : -1f;
                PlanetaryMonsterVfxFactory.SpawnSkillPayload(
                    _miniBossVfxRoot,
                    skill.DeliveryKind,
                    vfxOrigin,
                    vfxTarget,
                    skill.RangeMeters,
                    pri,
                    sec,
                    skill.IsUltimate ? 1.45f : 0.95f,
                    PlanetaryMonsterThreatTier.Apex,
                    coneHalfAngleDeg: MiniBossConeHalfAngleDeg,
                    coneLengthScale: 1.0f,
                    coneMaxLength: Mathf.Max(12f, skill.RangeMeters),
                    overrideRadius: hitRadiusOverride);
            }

            // Habilidade de Ward / Defesa / Reflect (sem early-return: aplica Ward, Reflect E eventual dano ofensivo)
            if (skill.GrantsWardPct > 0f)
            {
                float grant = e.MiniBossMaxWard * skill.GrantsWardPct;
                e.MiniBossWard = Mathf.Min(e.MiniBossMaxWard, e.MiniBossWard + grant);
                float domeDur = isWardSkill && skill.StatusEffect == StatusEffectType.Reflect && skill.StatusDurationSec > 0f
                    ? Mathf.Max(MiniBossDefendStanceDurationSec, skill.StatusDurationSec)
                    : MiniBossDefendStanceDurationSec;
                bool playedDefendDuringCast = skill.AnimState == PlanetaryMonsterAnimState.Defend;
                bool defendAlreadyActive = e.MiniBossDefendTimer > 0.05f;
                e.MiniBossDefendTimer = domeDur;
                if (!defendAlreadyActive && !playedDefendDuringCast)
                    e.MiniBossAnim?.TriggerDefend(MiniBossDefendStanceDurationSec);
                CleanupMiniBossWardDome(e);
                float domeRadius = Mathf.Max(2.2f, e.Radius * 1.35f, e.Height * 0.62f);
                e.MiniBossWardDome = PlanetaryMonsterVfxFactory.SpawnWardDome(
                    e.T,
                    domeRadius,
                    pri,
                    domeDur,
                    domeCenterYOverride: e.Height * 0.50f);
                FloatingDamageNumberSystem.Spawn(
                    EnemyPos(e) + Vector3.up * (e.Height + 0.5f),
                    Mathf.RoundToInt(grant),
                    DamagePopupKind.Block,
                    false,
                    false,
                    isEng ? "WARD +SHIELD" : "ÉGIDE +ESCUDO");
            }

            ElementType skillEl = ResolveMiniBossSkillElement(e.MiniBossSpecies, skill);
            if (isWardSkill && (skill.StatusEffect == StatusEffectType.Reflect || skill.StatusEffect == StatusEffectType.Protect) && skill.StatusDurationSec > 0f)
            {
                var bossStatus = EnemyStatus(e, true);
                if (bossStatus != null && bossStatus.Statuses != null)
                {
                    MapStatusRules.ApplyOrRefresh(bossStatus.Statuses, skill.StatusEffect, skill.StatusDurationSec);
                    if (skill.StatusEffect == StatusEffectType.Reflect)
                    {
                        e.MiniBossLastReflectElement = skillEl;
                        e.MiniBossHasReflectElement = true;
                    }
                    BindStatusVfx(e.T, bossStatus);
                    StatusPopup(EnemyPos(e), skill.StatusEffect, e.Height + 0.6f);
                }
            }

            if (skill.DamageMultiplier <= 0f)
                return;

            // Aplica dano e status real no alvo se dentro do alcance/cone efetivo, com LOS, desnível <= 3.5 m e fora de SafeArea
            float hitRadius = ComputeMiniBossSkillHitRadius(e, skill);
            bool isAreaOrCone = IsOffensiveTelegraphSkill(skill);
            Vector3 heroPos = HeroPos;
            Transform heroTransform = _scene != null ? _scene.HeroTransform : null;
            bool hitHero = _heroDeathTimer <= 0f
                && Hero != null
                && !Hero.IsDowned
                && Hero.CurrentHp > 0
                && IsPointInsideMiniBossSkillArea(impactOrigin, castDir, skill, hitRadius, heroPos)
                && CanMiniBossImpactHitPoint(e, impactOrigin, heroPos, heroTransform, isPartner: false, checkFromLiveCaster: checkFromLiveCaster);

            ElementType el = skillEl;

            if (hitHero)
            {
                var targetHero = Hero;
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(
                    e.Level,
                    targetHero.Level,
                    Mathf.RoundToInt(e.MiniBossSpecies.SkillPower),
                    targetHero.EffectiveDef,
                    false,
                    1f,
                    skill.DamageMultiplier);
                _incomingMonsterHit = null;
                ApplyDamageToParty(targetHero, false, raw, e.T.position, hitStop: skill.IsUltimate, element: el);
                if (!InvulnerabilityGuard.IsInvulnerable
                    && targetHero != null && ReferenceEquals(targetHero, Hero) && !targetHero.IsDowned && targetHero.CurrentHp > 0 && _heroDeathTimer <= 0f)
                    ApplyMiniBossStatusToHeroAndRegisterPill(e, skill, targetHero, el);
            }

            if ((targetPartner || isAreaOrCone) && PartnerUnit != null && !PartnerUnit.IsDowned && PartnerUnit.CurrentHp > 0 && _scene != null && _scene.PartnerTransform != null)
            {
                Transform partnerTransform = _scene.PartnerTransform;
                Vector3 partnerPos = partnerTransform.position;
                Vector3 partnerFeet = new Vector3(partnerPos.x, partnerPos.y - _scene.PartnerFootOffsetY, partnerPos.z);
                if (IsPointInsideMiniBossSkillArea(impactOrigin, castDir, skill, hitRadius, partnerFeet)
                    && CanMiniBossImpactHitPoint(e, impactOrigin, partnerFeet, partnerTransform, isPartner: true, checkFromLiveCaster: checkFromLiveCaster))
                {
                    var targetPartnerUnit = PartnerUnit;
                    int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(
                        e.Level,
                        targetPartnerUnit.Level,
                        Mathf.RoundToInt(e.MiniBossSpecies.SkillPower),
                        targetPartnerUnit.EffectiveDef,
                        false,
                        1f,
                        skill.DamageMultiplier * 0.85f);
                    _incomingMonsterHit = null;
                    ApplyDamageToParty(targetPartnerUnit, true, raw, e.T.position, hitStop: false, element: el);
                    if (!InvulnerabilityGuard.IsInvulnerable
                        && targetPartnerUnit != null && !targetPartnerUnit.IsDowned && targetPartnerUnit.CurrentHp > 0
                        && skill.StatusEffect != StatusEffectType.None && skill.StatusDurationSec > 0f
                        && PlanetDiscover.Core.Items.PotionBuffSystem.IsDebuff(skill.StatusEffect))
                    {
                        var offer = BuildMiniBossDebuffOffer(skill, el);
                        var outcome = WorldMonsterStatusRules.TryInflict(targetPartnerUnit, offer, e.Rng ?? Session?.Rng ?? _fallbackMiniBossRng);
                        if (outcome == WorldMonsterStatusRules.Outcome.Applied || outcome == WorldMonsterStatusRules.Outcome.Refreshed)
                        {
                            BindStatusVfx(partnerTransform, targetPartnerUnit);
                            RegisterMiniBossPlayerDebuff(e.SpeciesId, skill, offer.Seconds, targetPartnerUnit);
                        }
                    }
                }
            }

            var extraUnit = _scene != null ? _scene.ExtraAllyUnit : null;
            Transform extraTransform = _scene != null ? _scene.ExtraAllyTransform : null;
            bool extraTargeted = e.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly || isAreaOrCone;
            if (extraTargeted
                && extraUnit != null
                && !ReferenceEquals(extraUnit, Hero)
                && !ReferenceEquals(extraUnit, PartnerUnit)
                && !extraUnit.IsDowned
                && extraUnit.CurrentHp > 0
                && extraTransform != null
                && extraTransform.gameObject.activeInHierarchy)
            {
                Vector3 extraPos = extraTransform.position;
                Vector3 extraFeet = new Vector3(extraPos.x, extraPos.y - _scene.ExtraAllyFootOffsetY, extraPos.z);
                bool extraSafe = _safeAreaEnabled && SafeAreaRules.BlocksIncomingDamage(IsInSafeArea(extraPos));
                if (!extraSafe
                    && IsPointInsideMiniBossSkillArea(impactOrigin, castDir, skill, hitRadius, extraFeet)
                    && CanMiniBossImpactHitPoint(e, impactOrigin, extraFeet, extraTransform, isPartner: false, checkFromLiveCaster: checkFromLiveCaster, isExtraAlly: true))
                {
                    int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(
                        e.Level,
                        extraUnit.Level,
                        Mathf.RoundToInt(e.MiniBossSpecies.SkillPower),
                        extraUnit.EffectiveDef,
                        false,
                        1f,
                        skill.DamageMultiplier * 0.85f);
                    _incomingMonsterHit = null;
                    ApplyDamageToParty(extraUnit, false, raw, e.T.position, hitStop: false, element: el);
                    if (!InvulnerabilityGuard.IsInvulnerable
                        && extraUnit != null && !extraUnit.IsDowned && extraUnit.CurrentHp > 0
                        && skill.StatusEffect != StatusEffectType.None && skill.StatusDurationSec > 0f
                        && PlanetDiscover.Core.Items.PotionBuffSystem.IsDebuff(skill.StatusEffect))
                    {
                        var offer = BuildMiniBossDebuffOffer(skill, el);
                        var outcome = WorldMonsterStatusRules.TryInflict(extraUnit, offer, e.Rng ?? Session?.Rng ?? _fallbackMiniBossRng);
                        if (outcome == WorldMonsterStatusRules.Outcome.Applied || outcome == WorldMonsterStatusRules.Outcome.Refreshed)
                        {
                            BindStatusVfx(extraTransform, extraUnit);
                            RegisterMiniBossPlayerDebuff(e.SpeciesId, skill, offer.Seconds, extraUnit);
                        }
                    }
                }
            }
        }

        private void ApplyStrategicMiniBossDamageMitigation(WorldEnemy e, ref int dealt, bool isCrit, bool isSkill)
        {
            if (e == null || !e.IsStrategicMiniBoss || dealt <= 0) return;

            bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;
            e.MiniBossTimeSinceDamaged = 0f;
            bool defended = e.MiniBossDefendTimer > 0f;
            if (defended)
            {
                dealt = Mathf.Max(1, Mathf.RoundToInt(dealt * MiniBossDefendMitigationMult));
                FloatingDamageNumberSystem.Spawn(
                    EnemyPos(e) + Vector3.up * (e.Height + 0.9f),
                    0,
                    DamagePopupKind.Block,
                    false,
                    false,
                    isEng ? "DEFEND -40%" : "DEFESA -40%");
            }

            if (e.MiniBossWard > 0f)
            {
                int maxMitigated = Mathf.Max(0, dealt - 1);
                float rawMitigated = Mathf.Min(e.MiniBossWard, maxMitigated * 0.65f);
                int absorbed = Mathf.Clamp(Mathf.RoundToInt(rawMitigated), 0, maxMitigated);
                e.MiniBossWard = Mathf.Max(0f, e.MiniBossWard - absorbed);
                dealt = Mathf.Max(1, dealt - absorbed);
            }

            e.MiniBossAnim?.TriggerHitFlash();
            if (e.Hp - dealt > 0 && e.T != null)
                MysticAudioRuntimeService.PlayMonster(e.SpeciesId, MysticMonsterAction.Hurt, e.T.position, 0.8f);
            if (_miniBossVfxRoot != null)
                PlanetaryMonsterVfxFactory.SpawnHitSpark(_miniBossVfxRoot, EnemyPos(e) + Vector3.up * (e.Height * 0.55f), e.MiniBossPrimaryColor);

            // Postura Defend reativa em crítico pesado ou foco sustentado (~14s)
            bool heavyCrit = isCrit && dealt >= e.MaxHp * 0.06f;
            bool sustained = e.MiniBossSustainedFocusTimer >= MiniBossSustainedFocusThresholdSec;
            if (e.Hp - dealt > 0 && e.MiniBossReactiveDefendCd <= 0f && e.MiniBossCastingSkillIndex < 0 && (heavyCrit || sustained))
            {
                e.MiniBossReactiveDefendCd = MiniBossDefendStanceCooldownSec;
                e.MiniBossSustainedFocusTimer = 0f;
                e.MiniBossDefendTimer = MiniBossDefendStanceDurationSec;
                if (e.MiniBossWard < e.MiniBossMaxWard * 0.6f)
                    e.MiniBossWard = Mathf.Min(e.MiniBossMaxWard, e.MiniBossWard + e.MiniBossMaxWard * 0.25f);
                e.MiniBossAnim?.TriggerDefend(MiniBossDefendStanceDurationSec);
                CleanupMiniBossWardDome(e);
                float domeRadius = Mathf.Max(2.2f, e.Radius * 1.35f, e.Height * 0.62f);
                e.MiniBossWardDome = PlanetaryMonsterVfxFactory.SpawnWardDome(
                    e.T,
                    domeRadius,
                    new Color(0.32f, 0.92f, 1.0f),
                    MiniBossDefendStanceDurationSec,
                    domeCenterYOverride: e.Height * 0.50f);
            }
        }

        private void TryApplyStrategicMiniBossReflect(
            WorldEnemy e,
            int dealt,
            bool attackerIsPartner,
            ElementType element = ElementType.Physical,
            bool attackerIsExtraAlly = false)
        {
            if (e == null || !e.IsStrategicMiniBoss || e.Hp <= 0 || dealt <= 0) return;
            if (InvulnerabilityGuard.IsInvulnerable) return;
            var st = EnemyStatus(e, false);
            if (st == null || !MapStatusRules.Has(st.Statuses, StatusEffectType.Reflect)) return;
            CombatUnitState target = attackerIsExtraAlly
                ? (_scene != null ? _scene.ExtraAllyUnit : null)
                : (attackerIsPartner ? PartnerUnit : Hero);
            if (target == null || target.IsDowned || target.CurrentHp <= 0 || _heroDeathTimer > 0f) return;
            bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;
            int reflectDmg = Mathf.Max(1, Mathf.RoundToInt(dealt * MiniBossReflectRatio));
            Vector3 fromPos = e.T != null ? e.T.position : EnemyPos(e);
            ElementType reflectEl = e.MiniBossHasReflectElement
                ? e.MiniBossLastReflectElement
                : (element != ElementType.Physical ? element : ResolveMiniBossSkillElement(e.MiniBossSpecies, null));
            _incomingMonsterHit = null;
            ApplyDamageToParty(target, attackerIsPartner && !attackerIsExtraAlly, reflectDmg, fromPos, hitStop: false, element: reflectEl);
            Transform tt = attackerIsExtraAlly
                ? (_scene != null ? _scene.ExtraAllyTransform : null)
                : (attackerIsPartner ? _scene?.PartnerTransform : _scene?.HeroTransform);
            if (tt != null)
                FloatingDamageNumberSystem.Spawn(tt.position + Vector3.up * 2.15f, 0, FloatingDamageNumberSystem.ResolveKindFromElement(reflectEl), false, false, isEng ? "REFLECT!" : "REFLEXO!");
        }

        private void OnStrategicMiniBossKilled(WorldEnemy e)
        {
            if (e == null || !e.IsStrategicMiniBoss || e.MiniBossPlacement == null) return;

            AbortStrategicMiniBossCast(e, clearDefend: true);

            if (e.MiniBossAnim != null)
            {
                e.MiniBossAnim.TriggerDeath();
                e.DyingTimer = 2.15f;
            }
            if (e.T != null)
                MysticAudioRuntimeService.PlayMonster(e.SpeciesId, MysticMonsterAction.Death, e.T.position, 1.0f);
            if (_miniBossVfxRoot != null && e.T != null)
            {
                PlanetaryMonsterVfxFactory.SpawnDeathDissolveBurst(
                    _miniBossVfxRoot,
                    GroundAt(e),
                    Mathf.Max(2.2f, e.Radius * 1.45f),
                    e.MiniBossPrimaryColor,
                    e.MiniBossSecondaryColor);
            }

            // Registra derrota no tracker de sessão -> 15 minutos exatos (900 s)
            StrategicMiniBossRespawnTracker.Shared.RecordDefeat(e.SpeciesId, Time.realtimeSinceStartup, StrategicMiniBossRules.RespawnDelaySeconds);
            e.Respawn.Begin(StrategicMiniBossRules.RespawnDelaySeconds);
            e.StrategicTrackerArmed = true;

            bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;
            string name = e.Name;
            _scene?.Toast(isEng
                ? $"MINI-BOSS DEFEATED: {name} · Respawns in 15:00"
                : $"MINI-BOSS DERROTADO: {name} · Renasce em 15:00");
        }

        private void OnStrategicMiniBossRespawned(WorldEnemy e, bool silent = false)
        {
            if (e == null || !e.IsStrategicMiniBoss || e.MiniBossPlacement == null) return;

            StrategicMiniBossRespawnTracker.Shared.Clear(e.SpeciesId);
            e.StrategicTrackerArmed = false;
            ClearMiniBossDebuffsForSpecies(e.SpeciesId);
            AbortStrategicMiniBossCast(e, clearDefend: true);
            e.MiniBossReactiveDefendCd = 0f;
            e.MiniBossSustainedFocusTimer = 0f;
            e.MiniBossTimeSinceDamaged = 999f;
            e.MiniBossWard = e.MiniBossMaxWard;
            if (e.MiniBossSkillCooldowns != null)
            {
                if (e.MiniBossSkillCooldowns.Length > 0) e.MiniBossSkillCooldowns[0] = 2.0f;
                if (e.MiniBossSkillCooldowns.Length > 1) e.MiniBossSkillCooldowns[1] = 5.5f;
                if (e.MiniBossSkillCooldowns.Length > 2) e.MiniBossSkillCooldowns[2] = 9.5f;
            }

            e.MiniBossAnim?.ResetAfterRespawn();
            if (!silent)
            {
                if (e.T != null)
                    MysticAudioRuntimeService.PlayMonster(e.SpeciesId, MysticMonsterAction.Spawn, e.T.position, 0.95f);
                if (_miniBossVfxRoot != null && e.T != null)
                {
                    PlanetaryMonsterVfxFactory.SpawnEmergenceRing(
                        _miniBossVfxRoot,
                        GroundAt(e),
                        Mathf.Max(2.2f, e.Radius * 1.55f),
                        e.MiniBossPrimaryColor);
                }

                bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;
                string arena = e.MiniBossPlacement.GetArenaName(isEng);
                _scene?.Toast(isEng
                    ? $"MINI-BOSS RESPAWNED: {e.Name} emerged at {arena}"
                    : $"MINI-BOSS RENASCEU: {e.Name} emergiu em {arena}");
            }
        }

        private void TickStrategicMiniBossOverlay(float dt, Vector3 heroPos)
        {
            if (!Application.isPlaying) return;
            if (_miniBossOverlay == null || !_miniBossOverlay.IsMounted)
            {
                if (!HasAnyStrategicMiniBoss()) return;
                EnsureMiniBossInfrastructure();
                if (_miniBossOverlay == null || !_miniBossOverlay.IsMounted)
                {
                    _miniBossCardOwner = null;
                    return;
                }
            }

            // Detecta troca de líder (ex.: [TAB] em PartnerAi.cs) e reconstrói pills do novo herói
            var currentHero = Hero;
            if (!ReferenceEquals(_miniBossDebuffOwner, currentHero))
                RebuildMiniBossDebuffsForUnit(currentHero);

            if (ShouldSuppressMiniBossOverlay())
            {
                HideStrategicMiniBossOverlay();
                return;
            }

            // Atualiza debuffs e sincroniza com Hero.Statuses real (remove imediatamente se limpo por Esuna/Remédio)
            for (int i = _miniBossDebuffs.Count - 1; i >= 0; i--)
            {
                var d = _miniBossDebuffs[i];
                float liveRem = GetLiveStatusRemainingSeconds(currentHero, d.Effect);
                if (liveRem <= 0f)
                {
                    _miniBossDebuffs.RemoveAt(i);
                    continue;
                }
                d.RemainingSec = liveRem;
                if (d.RemainingSec > d.TotalDurationSec)
                    d.TotalDurationSec = d.RemainingSec;
            }

            // Encontra o Mini-Boss alvo (sem travar card quando jogador troca alvo para mob comum!) e telégrafo ofensivo próximo
            bool targetingOtherEnemy = _target != null && IsAlive(_target) && !_target.IsStrategicMiniBoss;
            WorldEnemy cardBoss = null;
            float bestDistSq = MiniBossAutoCardRangeMeters * MiniBossAutoCardRangeMeters;
            WorldEnemy castingBoss = null;
            float bestCastDistSq = MiniBossTelegraphMaxRangeMeters * MiniBossTelegraphMaxRangeMeters;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.IsStrategicMiniBoss || e.T == null) continue;
                if (e.State == EnemyState.Dead || e.State == EnemyState.Dying || e.Hp <= 0) continue;

                Vector3 p = e.T.position;
                float dx = p.x - heroPos.x;
                float dz = p.z - heroPos.z;
                float dSq = dx * dx + dz * dz;

                if (!e.IsPhysicsLevitated
                    && !IsCrowdControlled(e)
                    && (e.State == EnemyState.Chase || e.State == EnemyState.Attack)
                    && e.MiniBossCastingSkillIndex >= 0
                    && e.MiniBossCastDuration > 0.01f
                    && dSq <= bestCastDistSq)
                {
                    var castSk = e.MiniBossSpecies?.GetSkill(e.MiniBossCastingSkillIndex);
                    if (IsOffensiveTelegraphSkill(castSk))
                    {
                        bestCastDistSq = dSq;
                        castingBoss = e;
                    }
                }

                if (targetingOtherEnemy) continue;

                if (_target == e)
                {
                    cardBoss = e;
                }
                else if (cardBoss != _target)
                {
                    if (_hovered == e)
                    {
                        cardBoss = e;
                    }
                    else if (cardBoss != _hovered && dSq <= bestDistSq && (e.State == EnemyState.Chase || e.State == EnemyState.Attack || dSq <= 169f))
                    {
                        bestDistSq = dSq;
                        cardBoss = e;
                    }
                }
            }

            _miniBossCardOwner = cardBoss;

            bool isPt = Session == null || Session.ActiveLanguage != Core.GameLanguage.EN;
            PlanetaryMonsterSkillUxOverlay.PlanetaryTargetCardData targetData = default;
            if (cardBoss != null && cardBoss.MiniBossSpecies != null)
            {
                var sp = cardBoss.MiniBossSpecies;
                var sk0 = sp.GetSkill(0);
                var sk1 = sp.GetSkill(1);
                var sk2 = sp.GetSkill(2);
                var cds = cardBoss.MiniBossSkillCooldowns;
                float cd0 = cds != null && cds.Length > 0 ? cds[0] : 0f;
                float cd1 = cds != null && cds.Length > 1 ? cds[1] : 0f;
                float cd2 = cds != null && cds.Length > 2 ? cds[2] : 0f;
                targetData = new PlanetaryMonsterSkillUxOverlay.PlanetaryTargetCardData
                {
                    Visible = true,
                    Species = sp,
                    Level = cardBoss.Level,
                    DistanceMeters = FlatDist(heroPos, cardBoss.T.position),
                    Hp = cardBoss.Hp,
                    MaxHp = cardBoss.MaxHp,
                    Ward = cardBoss.MiniBossWard,
                    MaxWard = cardBoss.MiniBossMaxWard,
                    IsDefendingStance = cardBoss.MiniBossDefendTimer > 0f,
                    ActiveCastSlotIndex = cardBoss.MiniBossCastingSkillIndex,
                    ActiveCastProgress01 = cardBoss.MiniBossCastingSkillIndex >= 0 && cardBoss.MiniBossCastDuration > 0.01f
                        ? Mathf.Clamp01(cardBoss.MiniBossCastElapsed / cardBoss.MiniBossCastDuration) : 0f,
                    Skill0Cooldown01 = sk0 != null && sk0.CooldownSec > 0.01f ? Mathf.Clamp01(cd0 / sk0.CooldownSec) : 0f,
                    Skill1Cooldown01 = sk1 != null && sk1.CooldownSec > 0.01f ? Mathf.Clamp01(cd1 / sk1.CooldownSec) : 0f,
                    Skill2Cooldown01 = sk2 != null && sk2.CooldownSec > 0.01f ? Mathf.Clamp01(cd2 / sk2.CooldownSec) : 0f,
                    Skill0Ready = cd0 <= 0.01f,
                    Skill1Ready = cd1 <= 0.01f,
                    Skill2Ready = cd2 <= 0.01f
                };
            }

            PlanetaryMonsterSkillUxOverlay.PlanetaryTelegraphData telegraphData = default;
            if (castingBoss != null && castingBoss.MiniBossSpecies != null)
            {
                var sk = castingBoss.MiniBossSpecies.GetSkill(castingBoss.MiniBossCastingSkillIndex);
                if (IsOffensiveTelegraphSkill(sk))
                {
                    telegraphData = new PlanetaryMonsterSkillUxOverlay.PlanetaryTelegraphData
                    {
                        Active = true,
                        Species = castingBoss.MiniBossSpecies,
                        Skill = sk,
                        CastProgress01 = castingBoss.MiniBossCastDuration > 0.01f
                            ? Mathf.Clamp01(castingBoss.MiniBossCastElapsed / castingBoss.MiniBossCastDuration) : 0f,
                        DistanceMeters = FlatDist(heroPos, castingBoss.T.position)
                    };
                }
            }

            _miniBossDebuffSnapshot.Clear();
            for (int i = 0; i < _miniBossDebuffs.Count; i++)
            {
                var d = _miniBossDebuffs[i];
                _miniBossDebuffSnapshot.Add(new PlanetaryMonsterSkillUxOverlay.PlanetaryDebuffPillData
                {
                    SkillIconResourcePath = d.IconPath,
                    Effect = d.Effect,
                    RemainingSec = d.RemainingSec,
                    TotalDurationSec = d.TotalDurationSec,
                    PrimaryHex = d.PrimaryHex
                });
            }

            bool anyVisible = targetData.Visible || telegraphData.Active || _miniBossDebuffSnapshot.Count > 0;
            _miniBossOverlay.SetVisible(anyVisible);
            if (anyVisible)
                _miniBossOverlay.UpdateFrame(dt, isPt, in targetData, in telegraphData, _miniBossDebuffSnapshot);
            else
                _miniBossOverlay.HideAll();
        }

        public void CollectStrategicMiniBossMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
            bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.IsStrategicMiniBoss || e.MiniBossPlacement == null) continue;
                string shortLbl = e.MiniBossPlacement.GetMinimapShortLabel(isEng);
                bool alive = e.State != EnemyState.Dead && e.State != EnemyState.Dying && e.Hp > 0;
                Vector3 pos = alive && e.T != null ? e.T.position : e.Home;
                string label;
                if (alive)
                {
                    label = shortLbl;
                }
                else
                {
                    float rem = e.StrategicTrackerArmed
                        ? StrategicMiniBossRespawnTracker.Shared.GetRemainingRespawnSeconds(e.SpeciesId, Time.realtimeSinceStartup)
                        : (e.Respawn.Active ? e.Respawn.Remaining : 0f);
                    if (!e.StrategicTrackerArmed && rem <= 0f)
                        rem = StrategicMiniBossRespawnTracker.Shared.GetRemainingRespawnSeconds(e.SpeciesId, Time.realtimeSinceStartup);
                    label = $"{shortLbl} · {StrategicMiniBossRules.FormatRespawnCountdown(rem)}";
                }

                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Boss,
                    WorldX = pos.x,
                    WorldZ = pos.z,
                    Label = label,
                    Level = e.Level,
                    AlwaysVisible = true
                });
            }
        }

        private static WorldMonsterStatusRules.Offer BuildMiniBossDebuffOffer(PlanetaryMonsterSkillDef skill, ElementType el)
        {
            bool heavy = WorldMonsterStatusRules.IsHeavyControl(skill.StatusEffect);
            float sec = heavy
                ? Mathf.Min(WorldMonsterStatusRules.HeavyControlMaxSeconds, Mathf.Max(1f, skill.StatusDurationSec))
                : Mathf.Clamp(skill.StatusDurationSec, WorldMonsterStatusRules.MinSeconds, WorldMonsterStatusRules.MaxSeconds);
            return new WorldMonsterStatusRules.Offer
            {
                Type = skill.StatusEffect,
                Seconds = sec,
                BaseChance = 1.0f,
                Element = el
            };
        }

        private void ApplyMiniBossStatusToHeroAndRegisterPill(WorldEnemy e, PlanetaryMonsterSkillDef skill, CombatUnitState targetHero, ElementType el)
        {
            if (skill == null || targetHero == null || targetHero.Statuses == null) return;
            if (skill.StatusEffect == StatusEffectType.None || skill.StatusDurationSec <= 0f) return;
            if (!PlanetDiscover.Core.Items.PotionBuffSystem.IsDebuff(skill.StatusEffect)) return;

            var offer = BuildMiniBossDebuffOffer(skill, el);
            var outcome = WorldMonsterStatusRules.TryInflict(targetHero, offer, e?.Rng ?? Session?.Rng ?? _fallbackMiniBossRng);
            if (outcome == WorldMonsterStatusRules.Outcome.Applied || outcome == WorldMonsterStatusRules.Outcome.Refreshed)
            {
                BindStatusVfx(_scene != null ? _scene.HeroTransform : null, targetHero);
                if (_scene != null && _scene.HeroTransform != null && Application.isPlaying && outcome == WorldMonsterStatusRules.Outcome.Applied)
                    StatusPopup(_scene.HeroTransform.position, skill.StatusEffect, 2.1f);
                RegisterMiniBossPlayerDebuff(e != null ? e.SpeciesId : null, skill, offer.Seconds, targetHero);
            }
            else if (outcome == WorldMonsterStatusRules.Outcome.Immune || outcome == WorldMonsterStatusRules.Outcome.GearBlocked)
            {
                if (_scene != null && _scene.HeroTransform != null && Application.isPlaying)
                {
                    bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;
                    string lbl = outcome == WorldMonsterStatusRules.Outcome.Immune
                        ? (isEng ? "Immune" : "Imune")
                        : (isEng ? "Blocked" : "Bloqueado");
                    StatusPopupText(_scene.HeroTransform.position, lbl, 2.1f);
                }
            }
        }

        private void RegisterMiniBossPlayerDebuff(string sourceSpeciesId, PlanetaryMonsterSkillDef skill, float durationSec, CombatUnitState owner)
        {
            if (skill == null || skill.StatusEffect == StatusEffectType.None || durationSec <= 0f || owner == null) return;
            if (!_miniBossDebuffsByUnit.TryGetValue(owner, out var unitList) || unitList == null)
            {
                unitList = new List<MiniBossDebuffEntry>(6);
                _miniBossDebuffsByUnit[owner] = unitList;
            }

            MiniBossDebuffEntry entry = null;
            for (int i = 0; i < unitList.Count; i++)
            {
                if (unitList[i].Effect == skill.StatusEffect)
                {
                    entry = unitList[i];
                    entry.RemainingSec = Mathf.Max(entry.RemainingSec, durationSec);
                    entry.TotalDurationSec = Mathf.Max(entry.TotalDurationSec, durationSec);
                    entry.SourceSpeciesId = sourceSpeciesId;
                    entry.IconPath = skill.IconResourcePath;
                    entry.PrimaryHex = skill.PrimaryHex;
                    break;
                }
            }
            if (entry == null)
            {
                if (unitList.Count >= 6) unitList.RemoveAt(0);
                entry = new MiniBossDebuffEntry
                {
                    Effect = skill.StatusEffect,
                    SourceSpeciesId = sourceSpeciesId,
                    IconPath = skill.IconResourcePath,
                    RemainingSec = durationSec,
                    TotalDurationSec = durationSec,
                    PrimaryHex = skill.PrimaryHex
                };
                unitList.Add(entry);
            }

            if (ReferenceEquals(owner, Hero))
            {
                _miniBossDebuffOwner = owner;
                RebuildMiniBossDebuffsForUnit(owner);
            }
        }

        private static float GetLiveStatusRemainingSeconds(CombatUnitState unit, StatusEffectType effect)
        {
            if (unit?.Statuses == null) return 0f;
            for (int i = 0; i < unit.Statuses.Count; i++)
            {
                var s = unit.Statuses[i];
                if (s != null && s.Type == effect)
                    return s.RemainingSeconds;
            }
            return 0f;
        }

        private static bool IsOffensiveTelegraphSkill(PlanetaryMonsterSkillDef skill)
        {
            return skill != null
                && skill.DamageMultiplier > 0f
                && skill.DeliveryKind != PlanetaryMonsterSkillDelivery.WardBastion;
        }

        private static ElementType ResolveMiniBossSkillElement(PlanetaryMonsterSpeciesDef species, PlanetaryMonsterSkillDef skill)
        {
            if (skill == null) return ElementType.Physical;
            if (skill.StatusEffect == StatusEffectType.Burn)
                return ElementType.Fire;
            if (skill.StatusEffect == StatusEffectType.Poison)
                return ElementType.Earth;
            if (skill.UxArchetype == PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra
                || (species != null && string.Equals(species.SpeciesId, StrategicMiniBossCatalog.IdHydraGeneral, StringComparison.OrdinalIgnoreCase)))
                return skill.StatusEffect == StatusEffectType.Stun ? ElementType.Earth : ElementType.Fire;
            if (skill.UxArchetype == PlanetaryMonsterSkillUxArchetype.VolcanicBasaltHound)
                return ElementType.Fire;
            return ElementType.Dark;
        }

        private static float ComputeMiniBossSkillHitRadius(WorldEnemy e, PlanetaryMonsterSkillDef skill)
        {
            if (skill == null) return 4.5f;
            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion || (skill.GrantsWardPct > 0f && skill.DamageMultiplier <= 0f))
                return e != null ? Mathf.Max(2.2f, e.Radius * 1.45f) : 2.5f;
            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath)
                return Mathf.Max(4.5f, skill.RangeMeters);
            return skill.IsUltimate
                ? Mathf.Max(6.5f, skill.RangeMeters * 0.80f)
                : Mathf.Max(4.5f, skill.RangeMeters * 0.65f);
        }

        private bool CanMiniBossImpactHitPoint(
            WorldEnemy e,
            Vector3 impactOrigin,
            Vector3 point,
            Transform targetTransform,
            bool isPartner,
            bool checkFromLiveCaster = false,
            bool isExtraAlly = false)
        {
            bool blockedBySafe = isExtraAlly
                ? (_safeAreaEnabled && SafeAreaRules.BlocksIncomingDamage(IsInSafeArea(point)))
                : SafeAreaBlocksDamage(isPartner);
            if (blockedBySafe)
                return false;
            if (Mathf.Abs(point.y - impactOrigin.y) > MiniBossMaxAttackYDeltaMeters)
                return false;
            Vector3 liveOrigin = (checkFromLiveCaster && e != null && e.T != null) ? GroundAt(e) : impactOrigin;
            if (!HasClearAttackLineOfSight(liveOrigin, point, e != null ? e.T : null, targetTransform))
                return false;
            if (checkFromLiveCaster && (liveOrigin - impactOrigin).sqrMagnitude > 0.04f)
                return HasClearAttackLineOfSight(impactOrigin, point, e != null ? e.T : null, targetTransform);
            return true;
        }

        private float SampleMiniBossTelegraphGroundY(WorldEnemy e, Vector3 worldPos, float fallbackY)
        {
            float safeFallback = !float.IsNaN(fallbackY) && !float.IsInfinity(fallbackY)
                ? fallbackY
                : (e != null ? e.GroundY : 0f);
            if (float.IsNaN(worldPos.x) || float.IsInfinity(worldPos.x)
                || float.IsNaN(worldPos.y) || float.IsInfinity(worldPos.y)
                || float.IsNaN(worldPos.z) || float.IsInfinity(worldPos.z))
            {
                return safeFallback;
            }

            Transform heroTransform = _scene != null ? _scene.HeroTransform : null;
            Transform partnerTransform = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAllyTransform = _scene != null ? _scene.ExtraAllyTransform : null;
            Transform enemyTransform = e != null ? e.T : null;
            Vector3 rayOrigin = new Vector3(worldPos.x, worldPos.y + 4.0f, worldPos.z);
            var hits = Physics.RaycastAll(rayOrigin, Vector3.down, 12.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return safeFallback;

            float bestY = safeFallback;
            float bestDelta = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null || col.isTrigger) continue;
                Transform tr = col.transform;
                if (enemyTransform != null && (tr == enemyTransform || tr.IsChildOf(enemyTransform))) continue;
                if (heroTransform != null && (tr == heroTransform || tr.IsChildOf(heroTransform))) continue;
                if (partnerTransform != null && (tr == partnerTransform || tr.IsChildOf(partnerTransform))) continue;
                if (extraAllyTransform != null && (tr == extraAllyTransform || tr.IsChildOf(extraAllyTransform))) continue;
                if (hits[i].normal.y <= 0.5f) continue;

                float hy = hits[i].point.y;
                if (float.IsNaN(hy) || float.IsInfinity(hy)) continue;
                float delta = Mathf.Abs(hy - safeFallback);
                if (delta > 6.0f) continue;

                // Escolhe a superfície caminhável mais próxima do fallback para evitar tetos/arcos acima do alvo
                if (!found || delta < bestDelta)
                {
                    bestDelta = delta;
                    bestY = hy;
                    found = true;
                }
            }

            return found ? bestY : safeFallback;
        }

        private static bool IsPointInsideMiniBossSkillArea(
            Vector3 impactOrigin,
            Vector3 castDir,
            PlanetaryMonsterSkillDef skill,
            float hitRadius,
            Vector3 point)
        {
            if (Mathf.Abs(point.y - impactOrigin.y) > MiniBossMaxAttackYDeltaMeters) return false;
            Vector3 delta = point - impactOrigin;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist > hitRadius) return false;
            if (skill != null && skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath)
            {
                if (dist <= 0.65f) return true;
                Vector3 fwd = castDir;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) return true;
                fwd.Normalize();
                float cosHalf = Mathf.Cos(MiniBossConeHalfAngleDeg * Mathf.Deg2Rad);
                return Vector3.Dot(delta / dist, fwd) >= cosHalf;
            }
            return true;
        }

        private static bool IsValidMiniBossShader(Shader sh)
        {
            return sh != null && sh.isSupported && !string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);
        }

        private static Shader ResolveMiniBossTelegraphShader()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (IsValidMiniBossShader(sh)) return sh;
            sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (IsValidMiniBossShader(sh)) return sh;
            sh = Shader.Find("Sprites/Default");
            if (IsValidMiniBossShader(sh)) return sh;
            return null;
        }

        private Material GetOrCreateMiniBossTelegraphMaterial(Color accent, float alpha)
        {
            Color c = new Color(accent.r, accent.g, accent.b, Mathf.Clamp01(alpha));
            Color32 key = c;
            if (_miniBossTelegraphMaterials.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader sh = ResolveMiniBossTelegraphShader();
            if (sh == null) return null;

            var mat = new Material(sh) { hideFlags = HideFlags.DontSave };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            _miniBossTelegraphMaterials[key] = mat;
            return mat;
        }

        private GameObject SpawnMiniBossTelegraphRing(Vector3 groundPos, float radius, Color accent, bool isConeSector, Vector3 castDir)
        {
            var go = new GameObject("MiniBoss_TelegraphRing");
            if (_miniBossVfxRoot != null) go.transform.SetParent(_miniBossVfxRoot, false);
            go.transform.position = groundPos;
            if (isConeSector && castDir.sqrMagnitude > 0.001f)
                go.transform.rotation = Quaternion.LookRotation(new Vector3(castDir.x, 0f, castDir.z).normalized, Vector3.up);

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = 0.28f;
            lr.endWidth = 0.28f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var mat = GetOrCreateMiniBossTelegraphMaterial(accent, 0.90f);
            if (mat != null)
                lr.sharedMaterial = mat;

            if (isConeSector)
            {
                const int arcSteps = 20;
                lr.positionCount = arcSteps + 2;
                lr.SetPosition(0, Vector3.zero);
                for (int i = 0; i <= arcSteps; i++)
                {
                    float t = i / (float)arcSteps;
                    float deg = Mathf.Lerp(-MiniBossConeHalfAngleDeg, MiniBossConeHalfAngleDeg, t);
                    float rad = deg * Mathf.Deg2Rad;
                    lr.SetPosition(i + 1, new Vector3(Mathf.Sin(rad) * radius, 0f, Mathf.Cos(rad) * radius));
                }
            }
            else
            {
                lr.positionCount = 40;
                for (int i = 0; i < 40; i++)
                {
                    float a = (i / 40f) * Mathf.PI * 2f;
                    lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                }
            }
            return go;
        }

        private static void CleanupMiniBossTelegraph(WorldEnemy e)
        {
            if (e != null)
            {
                e.MiniBossTelegraphRemaining = 0f;
                if (e.MiniBossTelegraphRing != null)
                {
                    Destroy(e.MiniBossTelegraphRing);
                    e.MiniBossTelegraphRing = null;
                }
            }
        }

        private static void CleanupMiniBossWardDome(WorldEnemy e)
        {
            if (e != null && e.MiniBossWardDome != null)
            {
                Destroy(e.MiniBossWardDome);
                e.MiniBossWardDome = null;
            }
        }

        private static bool IsSelfCenteredMiniBossDelivery(PlanetaryMonsterSkillDelivery delivery)
        {
            return delivery == PlanetaryMonsterSkillDelivery.GroundNova
                || delivery == PlanetaryMonsterSkillDelivery.WardBastion
                || delivery == PlanetaryMonsterSkillDelivery.ConeBreath;
        }

        private static Color ParseMiniBossHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }
    }
}
