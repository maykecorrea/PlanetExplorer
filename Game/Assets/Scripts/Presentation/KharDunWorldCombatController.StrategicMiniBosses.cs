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
            public GameObject MiniBossTelegraphRing;
            public GameObject MiniBossWardDome;
            public float MiniBossDefendTimer;
            public float MiniBossReactiveDefendCd;
            public float MiniBossSustainedFocusTimer;
            public float MiniBossTimeSinceDamaged = 999f;
            public Color MiniBossPrimaryColor = Color.white;
            public Color MiniBossSecondaryColor = Color.white;
            public float MiniBossAnimPhase;
        }

        private const float MiniBossDefendStanceDurationSec = 2.40f;
        private const float MiniBossDefendStanceCooldownSec = 14.0f;
        private const float MiniBossDefendMitigationMult = 0.60f;
        private const float MiniBossSustainedFocusThresholdSec = 14.0f;
        private const float MiniBossWardRegenDelaySec = 8.0f;
        private const float MiniBossWardRegenPctPerSec = 0.08f;
        private const float MiniBossAutoCardRangeMeters = 18.0f;

        private sealed class MiniBossDebuffEntry
        {
            public StatusEffectType Effect;
            public string IconPath;
            public float RemainingSec;
            public float TotalDurationSec;
            public string PrimaryHex;
        }

        private PlanetaryMonsterSkillUxOverlay _miniBossOverlay;
        private readonly List<MiniBossDebuffEntry> _miniBossDebuffs = new List<MiniBossDebuffEntry>(6);
        private readonly List<PlanetaryMonsterSkillUxOverlay.PlanetaryDebuffPillData> _miniBossDebuffSnapshot =
            new List<PlanetaryMonsterSkillUxOverlay.PlanetaryDebuffPillData>(6);
        private Transform _miniBossVfxRoot;

        private void EnsureMiniBossInfrastructure()
        {
            if (_miniBossVfxRoot == null)
            {
                var go = new GameObject("PD_StrategicMiniBoss_Vfx");
                go.transform.SetParent(transform, false);
                _miniBossVfxRoot = go.transform;
            }
            if (_miniBossOverlay == null && Application.isPlaying)
            {
                _miniBossOverlay = new PlanetaryMonsterSkillUxOverlay();
                _miniBossOverlay.EnsureMounted(null);
                _miniBossOverlay.HideAll();
            }
        }

        private void DisposeStrategicMiniBossOverlay()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.IsStrategicMiniBoss)
                {
                    CleanupMiniBossTelegraph(e);
                    CleanupMiniBossWardDome(e);
                }
            }
            if (_miniBossOverlay != null)
            {
                _miniBossOverlay.Dispose();
                _miniBossOverlay = null;
            }
            _miniBossDebuffs.Clear();
            _miniBossDebuffSnapshot.Clear();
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
                if (prefab == null) continue;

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

                ArmWorldEnemy(e);
                _enemies.Add(e);

                // Persiste o respawn de 15 minutos (900 s) mesmo se o jogador trocou de cena e voltou
                float remRespawn = StrategicMiniBossRespawnTracker.Shared.GetRemainingRespawnSeconds(placement.SpeciesId, nowSec);
                if (remRespawn > 0f)
                {
                    e.Hp = 0;
                    e.State = EnemyState.Dead;
                    e.Respawn.Begin(remRespawn);
                    root.SetActive(false);
                }
                else
                {
                    animDriver.TriggerSpawn();
                    if (_miniBossVfxRoot != null)
                        PlanetaryMonsterVfxFactory.SpawnEmergenceRing(_miniBossVfxRoot, new Vector3(wx, groundY + 0.08f, wz), placement.Species.HitRadiusMeters * 1.45f, pri);
                }
            }
        }

        private bool IsAnyStrategicMiniBossTelegraphing(WorldEnemy except)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var o = _enemies[i];
                if (o == null || o == except || !o.IsStrategicMiniBoss) continue;
                if (o.State != EnemyState.Dead && o.State != EnemyState.Dying && o.MiniBossCastingSkillIndex >= 0)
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

            if (e.MiniBossAnim != null && e.State != EnemyState.Dead && e.State != EnemyState.Dying)
            {
                float planarSpeed = Mathf.Sqrt(e.Velocity.x * e.Velocity.x + e.Velocity.z * e.Velocity.z);
                float speed01 = Mathf.Clamp01(planarSpeed / Mathf.Max(0.5f, e.MoveSpeed));
                e.MiniBossAnim.TickAnimation(dt, speed01, 0f, e.MiniBossDefendTimer > 0f, e.MiniBossAnimPhase);
            }
        }

        private bool TickStrategicMiniBossCombat(WorldEnemy e, Vector3 targetPos, float distToTarget, bool targetPartner, float dt)
        {
            if (e == null || !e.IsStrategicMiniBoss || e.MiniBossSpecies == null) return false;

            // 1. Se já está conjurando uma das 3 habilidades exclusivas, avança telégrafo e dispara no fim
            if (e.MiniBossCastingSkillIndex >= 0)
            {
                var skill = e.MiniBossSpecies.GetSkill(e.MiniBossCastingSkillIndex);
                e.MiniBossCastElapsed += dt;
                FaceTowards(e, targetPos, dt);

                if (e.MiniBossTelegraphRing != null && skill != null && IsSelfCenteredMiniBossDelivery(skill.DeliveryKind))
                    e.MiniBossTelegraphRing.transform.position = new Vector3(e.T.position.x, e.GroundY + 0.08f, e.T.position.z);

                if (e.MiniBossCastElapsed >= e.MiniBossCastDuration)
                {
                    ResolveStrategicMiniBossSkill(e, skill, targetPos, targetPartner);
                }
                return true;
            }

            if (IsCrowdControlled(e) || e.AttackImpactTimer >= 0f || e.MiniBossDefendTimer > 0f)
                return false;

            // 2. Seleciona próxima habilidade pronta (regra justa: máx. 1 telégrafo simultâneo)
            int nextIdx = StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                e.MiniBossSpecies,
                e.MiniBossSkillCooldowns,
                distToTarget,
                e.MiniBossWard,
                e.MiniBossMaxWard,
                IsAnyStrategicMiniBossTelegraphing(e));

            if (nextIdx >= 0)
            {
                StartStrategicMiniBossSkillCast(e, nextIdx, targetPos);
                return true;
            }

            return false;
        }

        private void StartStrategicMiniBossSkillCast(WorldEnemy e, int slotIndex, Vector3 targetPos)
        {
            var skill = e.MiniBossSpecies?.GetSkill(slotIndex);
            if (skill == null) return;

            e.MiniBossCastingSkillIndex = slotIndex;
            e.MiniBossCastElapsed = 0f;
            e.MiniBossCastDuration = Mathf.Max(0.75f, skill.CastTimeSec);
            e.MiniBossCastOrigin = IsSelfCenteredMiniBossDelivery(skill.DeliveryKind) ? e.T.position : targetPos;
            e.ShowBarTimer = Mathf.Max(e.ShowBarTimer, e.MiniBossCastDuration + 1.5f);

            if (skill.AnimState == PlanetaryMonsterAnimState.Defend)
                e.MiniBossAnim?.TriggerDefend(e.MiniBossCastDuration);
            else if (skill.AnimState == PlanetaryMonsterAnimState.CastMagic)
                e.MiniBossAnim?.TriggerCastMagic(e.MiniBossCastDuration);
            else
                e.MiniBossAnim?.TriggerSkill(e.MiniBossCastDuration);
            if (e.T != null)
                MysticAudioRuntimeService.PlayMonster(e.SpeciesId, MysticMonsterAction.Skill, e.T.position, skill.IsUltimate ? 1.0f : 0.9f);

            // Anel telégrafo 3D no solo
            CleanupMiniBossTelegraph(e);
            float radius = skill.IsUltimate ? Mathf.Max(6.5f, skill.RangeMeters * 0.78f) : Mathf.Max(4.2f, skill.RangeMeters * 0.58f);
            e.MiniBossTelegraphRing = SpawnMiniBossTelegraphRing(
                new Vector3(e.MiniBossCastOrigin.x, e.GroundY + 0.09f, e.MiniBossCastOrigin.z),
                radius,
                e.MiniBossPrimaryColor,
                e.MiniBossCastDuration);
        }

        private void ResolveStrategicMiniBossSkill(WorldEnemy e, PlanetaryMonsterSkillDef skill, Vector3 targetPos, bool targetPartner)
        {
            int slot = e.MiniBossCastingSkillIndex;
            e.MiniBossCastingSkillIndex = -1;
            e.MiniBossCastElapsed = 0f;
            e.MiniBossCastDuration = 0f;
            CleanupMiniBossTelegraph(e);

            if (skill == null) return;
            if (e.MiniBossSkillCooldowns != null && slot >= 0 && slot < e.MiniBossSkillCooldowns.Length)
                e.MiniBossSkillCooldowns[slot] = Mathf.Max(4.0f, skill.CooldownSec);

            Color pri = ParseMiniBossHex(skill.PrimaryHex, e.MiniBossPrimaryColor);
            Color sec = ParseMiniBossHex(skill.SecondaryHex, e.MiniBossSecondaryColor);
            Vector3 impactOrigin = IsSelfCenteredMiniBossDelivery(skill.DeliveryKind) ? e.T.position : e.MiniBossCastOrigin;

            if (_miniBossVfxRoot != null)
            {
                PlanetaryMonsterVfxFactory.SpawnSkillPayload(
                    _miniBossVfxRoot,
                    skill.DeliveryKind,
                    e.T.position + Vector3.up * 0.9f,
                    impactOrigin + Vector3.up * 0.2f,
                    skill.RangeMeters,
                    pri,
                    sec,
                    skill.IsUltimate ? 1.45f : 0.95f);
            }

            // Habilidade de Ward / Defesa
            if (skill.GrantsWardPct > 0f)
            {
                float grant = e.MiniBossMaxWard * skill.GrantsWardPct;
                e.MiniBossWard = Mathf.Min(e.MiniBossMaxWard, e.MiniBossWard + grant);
                e.MiniBossDefendTimer = MiniBossDefendStanceDurationSec;
                CleanupMiniBossWardDome(e);
                e.MiniBossWardDome = PlanetaryMonsterVfxFactory.SpawnWardDome(
                    e.T,
                    Mathf.Max(2.2f, e.Radius * 1.35f),
                    pri,
                    MiniBossDefendStanceDurationSec);
                FloatingDamageNumberSystem.Spawn(
                    EnemyPos(e) + Vector3.up * (e.Height + 0.5f),
                    Mathf.RoundToInt(grant),
                    DamagePopupKind.Block,
                    false,
                    false,
                    "WARD +SHIELD");
                return;
            }

            // Aplica dano e status no alvo se dentro do alcance efetivo da habilidade
            float hitRadius = skill.IsUltimate ? Mathf.Max(6.8f, skill.RangeMeters * 0.85f) : Mathf.Max(5.2f, skill.RangeMeters * 0.72f);
            float distHero = FlatDist(impactOrigin, HeroPos);
            bool hitHero = _heroDeathTimer <= 0f && Hero != null && !Hero.IsDowned && Hero.CurrentHp > 0 && distHero <= hitRadius;

            if (hitHero)
            {
                int raw = Mathf.Max(2, Mathf.RoundToInt(e.MiniBossSpecies.SkillPower * skill.DamageMultiplier));
                ElementType el = skill.StatusEffect == StatusEffectType.Burn ? ElementType.Fire
                               : (skill.StatusEffect == StatusEffectType.Poison ? ElementType.Earth : ElementType.Dark);
                ApplyDamageToParty(Hero, false, raw, e.T.position, hitStop: skill.IsUltimate, element: el);
                RegisterMiniBossPlayerDebuff(skill);
            }

            if ((targetPartner || skill.IsUltimate) && PartnerUnit != null && !PartnerUnit.IsDowned && PartnerUnit.CurrentHp > 0 && _scene.PartnerTransform != null)
            {
                float distP = FlatDist(impactOrigin, _scene.PartnerTransform.position);
                if (distP <= hitRadius)
                {
                    int raw = Mathf.Max(2, Mathf.RoundToInt(e.MiniBossSpecies.SkillPower * skill.DamageMultiplier * 0.85f));
                    ApplyDamageToParty(PartnerUnit, true, raw, e.T.position, hitStop: false, element: ElementType.Dark);
                }
            }
        }

        private void ApplyStrategicMiniBossDamageMitigation(WorldEnemy e, ref int dealt, bool isCrit, bool isSkill)
        {
            if (e == null || !e.IsStrategicMiniBoss || dealt <= 0) return;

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
                    "DEFEND -40%");
            }

            if (e.MiniBossWard > 0f)
            {
                float absorb = Mathf.Min(e.MiniBossWard, dealt);
                e.MiniBossWard -= absorb;
                dealt = Mathf.Max(1, Mathf.RoundToInt(dealt - absorb * 0.65f));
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
                e.MiniBossWardDome = PlanetaryMonsterVfxFactory.SpawnWardDome(
                    e.T,
                    Mathf.Max(2.2f, e.Radius * 1.35f),
                    new Color(0.32f, 0.92f, 1.0f),
                    MiniBossDefendStanceDurationSec);
            }
        }

        private void OnStrategicMiniBossKilled(WorldEnemy e)
        {
            if (e == null || !e.IsStrategicMiniBoss || e.MiniBossPlacement == null) return;

            CleanupMiniBossTelegraph(e);
            CleanupMiniBossWardDome(e);
            e.MiniBossCastingSkillIndex = -1;
            e.MiniBossDefendTimer = 0f;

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
                    e.T.position + Vector3.up * (e.Height * 0.45f),
                    Mathf.Max(2.2f, e.Radius * 1.45f),
                    e.MiniBossPrimaryColor,
                    e.MiniBossSecondaryColor);
            }

            // Registra derrota no tracker de sessão -> 15 minutos exatos (900 s)
            StrategicMiniBossRespawnTracker.Shared.RecordDefeat(e.SpeciesId, Time.realtimeSinceStartup, StrategicMiniBossRules.RespawnDelaySeconds);

            bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;
            string name = e.Name;
            _scene?.Toast(isEng
                ? $"MINI-BOSS DEFEATED: {name} · Respawns in 15:00"
                : $"MINI-BOSS DERROTADO: {name} · Renasce em 15:00");
        }

        private void OnStrategicMiniBossRespawned(WorldEnemy e)
        {
            if (e == null || !e.IsStrategicMiniBoss || e.MiniBossPlacement == null) return;

            StrategicMiniBossRespawnTracker.Shared.Clear(e.SpeciesId);
            CleanupMiniBossTelegraph(e);
            CleanupMiniBossWardDome(e);
            e.MiniBossCastingSkillIndex = -1;
            e.MiniBossDefendTimer = 0f;
            e.MiniBossReactiveDefendCd = 0f;
            e.MiniBossSustainedFocusTimer = 0f;
            e.MiniBossWard = e.MiniBossMaxWard;
            if (e.MiniBossSkillCooldowns != null)
            {
                e.MiniBossSkillCooldowns[0] = 2.0f;
                e.MiniBossSkillCooldowns[1] = 5.5f;
                e.MiniBossSkillCooldowns[2] = 9.5f;
            }

            e.MiniBossAnim?.ResetAfterRespawn();
            if (e.T != null)
                MysticAudioRuntimeService.PlayMonster(e.SpeciesId, MysticMonsterAction.Spawn, e.T.position, 0.95f);
            if (_miniBossVfxRoot != null && e.T != null)
            {
                PlanetaryMonsterVfxFactory.SpawnEmergenceRing(
                    _miniBossVfxRoot,
                    e.T.position + Vector3.up * 0.08f,
                    Mathf.Max(2.2f, e.Radius * 1.55f),
                    e.MiniBossPrimaryColor);
            }

            bool isEng = Session != null && Session.ActiveLanguage == Core.GameLanguage.EN;
            string arena = e.MiniBossPlacement.GetArenaName(isEng);
            _scene?.Toast(isEng
                ? $"MINI-BOSS RESPAWNED: {e.Name} emerged at {arena}"
                : $"MINI-BOSS RENASCEU: {e.Name} emergiu em {arena}");
        }

        private void TickStrategicMiniBossOverlay(float dt, Vector3 heroPos)
        {
            if (_miniBossOverlay == null || !Application.isPlaying) return;

            // Atualiza debuffs aplicados pelos Mini-Bosses
            for (int i = _miniBossDebuffs.Count - 1; i >= 0; i--)
            {
                _miniBossDebuffs[i].RemainingSec -= dt;
                if (_miniBossDebuffs[i].RemainingSec <= 0f)
                    _miniBossDebuffs.RemoveAt(i);
            }

            // Encontra o Mini-Boss alvo (ou o mais próximo em combate/<= 18m) e qualquer telégrafo ativo
            WorldEnemy cardBoss = null;
            float bestDistSq = MiniBossAutoCardRangeMeters * MiniBossAutoCardRangeMeters;
            WorldEnemy castingBoss = null;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.IsStrategicMiniBoss || e.T == null) continue;
                if (e.State == EnemyState.Dead || e.State == EnemyState.Dying || e.Hp <= 0) continue;

                if (castingBoss == null && e.MiniBossCastingSkillIndex >= 0)
                    castingBoss = e;

                if (_target == e)
                {
                    cardBoss = e;
                }
                else if (cardBoss != _target)
                {
                    Vector3 p = e.T.position;
                    float dx = p.x - heroPos.x;
                    float dz = p.z - heroPos.z;
                    float dSq = dx * dx + dz * dz;
                    if (dSq <= bestDistSq && (e.State == EnemyState.Chase || e.State == EnemyState.Attack || dSq <= 169f))
                    {
                        bestDistSq = dSq;
                        cardBoss = e;
                    }
                }
            }

            bool isPt = Session == null || Session.ActiveLanguage != Core.GameLanguage.EN;
            PlanetaryMonsterSkillUxOverlay.PlanetaryTargetCardData targetData = default;
            if (cardBoss != null && cardBoss.MiniBossSpecies != null)
            {
                var sp = cardBoss.MiniBossSpecies;
                var sk0 = sp.GetSkill(0);
                var sk1 = sp.GetSkill(1);
                var sk2 = sp.GetSkill(2);
                var cds = cardBoss.MiniBossSkillCooldowns;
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
                    Skill0Cooldown01 = sk0 != null && cds != null && sk0.CooldownSec > 0.01f ? Mathf.Clamp01(cds[0] / sk0.CooldownSec) : 0f,
                    Skill1Cooldown01 = sk1 != null && cds != null && sk1.CooldownSec > 0.01f ? Mathf.Clamp01(cds[1] / sk1.CooldownSec) : 0f,
                    Skill2Cooldown01 = sk2 != null && cds != null && sk2.CooldownSec > 0.01f ? Mathf.Clamp01(cds[2] / sk2.CooldownSec) : 0f,
                    Skill0Ready = cds == null || cds[0] <= 0.01f,
                    Skill1Ready = cds == null || cds[1] <= 0.01f,
                    Skill2Ready = cds == null || cds[2] <= 0.01f
                };
            }

            PlanetaryMonsterSkillUxOverlay.PlanetaryTelegraphData telegraphData = default;
            if (castingBoss != null && castingBoss.MiniBossSpecies != null)
            {
                var sk = castingBoss.MiniBossSpecies.GetSkill(castingBoss.MiniBossCastingSkillIndex);
                if (sk != null)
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
                string label = alive
                    ? shortLbl
                    : $"{shortLbl} · {StrategicMiniBossRules.FormatRespawnCountdown(e.Respawn.Remaining)}";

                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Boss,
                    WorldX = pos.x,
                    WorldZ = pos.z,
                    Label = label,
                    AlwaysVisible = true
                });
            }
        }

        private void RegisterMiniBossPlayerDebuff(PlanetaryMonsterSkillDef skill)
        {
            if (skill == null || skill.StatusEffect == StatusEffectType.None || skill.StatusDurationSec <= 0f) return;
            for (int i = 0; i < _miniBossDebuffs.Count; i++)
            {
                if (_miniBossDebuffs[i].Effect == skill.StatusEffect)
                {
                    _miniBossDebuffs[i].RemainingSec = Mathf.Max(_miniBossDebuffs[i].RemainingSec, skill.StatusDurationSec);
                    _miniBossDebuffs[i].TotalDurationSec = Mathf.Max(_miniBossDebuffs[i].TotalDurationSec, skill.StatusDurationSec);
                    _miniBossDebuffs[i].IconPath = skill.IconResourcePath;
                    _miniBossDebuffs[i].PrimaryHex = skill.PrimaryHex;
                    return;
                }
            }
            if (_miniBossDebuffs.Count >= 6) _miniBossDebuffs.RemoveAt(0);
            _miniBossDebuffs.Add(new MiniBossDebuffEntry
            {
                Effect = skill.StatusEffect,
                IconPath = skill.IconResourcePath,
                RemainingSec = skill.StatusDurationSec,
                TotalDurationSec = skill.StatusDurationSec,
                PrimaryHex = skill.PrimaryHex
            });
        }

        private GameObject SpawnMiniBossTelegraphRing(Vector3 groundPos, float radius, Color accent, float durationSec)
        {
            var go = new GameObject("MiniBoss_TelegraphRing");
            if (_miniBossVfxRoot != null) go.transform.SetParent(_miniBossVfxRoot, false);
            go.transform.position = groundPos;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 40;
            lr.startWidth = 0.28f;
            lr.endWidth = 0.28f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (sh != null)
            {
                var mat = new Material(sh);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(accent.r, accent.g, accent.b, 0.92f));
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(accent.r, accent.g, accent.b, 0.92f));
                lr.material = mat;
            }
            for (int i = 0; i < 40; i++)
            {
                float a = (i / 40f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            Destroy(go, Mathf.Max(0.5f, durationSec + 0.15f));
            return go;
        }

        private static void CleanupMiniBossTelegraph(WorldEnemy e)
        {
            if (e != null && e.MiniBossTelegraphRing != null)
            {
                Destroy(e.MiniBossTelegraphRing);
                e.MiniBossTelegraphRing = null;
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
