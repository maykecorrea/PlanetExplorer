using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Sistema unificado de torres defensivas orbitais e retaliacao da Nave-Mae Planetaria (PlanetaryMothership_CentralBase_3D).
    /// Ativo tanto nos Atos da Historia Cosmica quanto em Voo Livre / Orbita Planetaria:
    /// - 4 pontos de tiro alternados no casco (bombordo, estibordo, dorsal e ventral).
    /// - Rastreamento de ameacas recentes (10s) com prioridade absoluta de retaliacao.
    /// - Fallback por proximidade dentro de 1400m (frota Arconte e guardas/piratas) e 1050m (monstros espaciais).
    /// - Modo showcaseOnly (intro/tutorial/video/invulnerabilidade) dispara feixes visiveis sem abater alvos.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private const int MothershipAttackerCode = -3;
        private const int MothershipMaxTargetsPerSalvo = 4;
        private const int MothershipMaxTrackedThreatsPerKind = 16;
        private const float MothershipDefenseRangeMeters = 1400f;
        private const float MothershipDefenseRangeSq = MothershipDefenseRangeMeters * MothershipDefenseRangeMeters;
        // Alcance de retaliacao cobre guardas (1500m) e frota Arconte no limite do perimetro.
        private const float MothershipRetaliationRangeMeters = 1550f;
        private const float MothershipRetaliationRangeSq = MothershipRetaliationRangeMeters * MothershipRetaliationRangeMeters;
        // Perimetro de monstros espaciais reduzido (1050m auto / 1150m retaliacao) para nao repuxar criaturas fora da zona de defesa.
        private const float MothershipMonsterDefenseRangeMeters = 1050f;
        private const float MothershipMonsterDefenseRangeSq = MothershipMonsterDefenseRangeMeters * MothershipMonsterDefenseRangeMeters;
        private const float MothershipMonsterRetaliationRangeMeters = 1150f;
        private const float MothershipMonsterRetaliationRangeSq = MothershipMonsterRetaliationRangeMeters * MothershipMonsterRetaliationRangeMeters;
        private const float MothershipThreatRetentionSeconds = 10f;
        private const float MothershipBaseSalvoIntervalSeconds = 1.05f;
        private const float MothershipRetaliationSalvoIntervalSeconds = 0.80f;
        private const float MothershipIdleScanIntervalSeconds = 0.12f;
        private const float MothershipShieldHitSfxCooldownSeconds = 0.55f;
        private const float MothershipHullAlarmSfxCooldownSeconds = 3.0f;
        private const float MothershipSfxMaxAudibleDistanceMeters = 1600f;

        private static readonly Vector3[] MothershipTurretLocalOffsets =
        {
            new Vector3(-58f, 22f, 42f),  // Bombordo (proa)
            new Vector3(58f, 22f, 42f),   // Estibordo (proa)
            new Vector3(0f, 28f, 42f),    // Dorsal (proa)
            new Vector3(0f, -28f, -42f),  // Ventral (popa)
        };

        private static readonly Vector3[] MothershipBreachLocalOffsets =
        {
            new Vector3(-48f, 16f, 26f),
            new Vector3(52f, -10f, 12f),
            new Vector3(-18f, 24f, -34f),
            new Vector3(28f, -18f, -28f),
        };

        private static readonly Color MothershipBeamCoreCyan = new Color(0.28f, 0.96f, 1.00f);
        private static readonly Color MothershipBeamFlareGold = new Color(1.00f, 0.86f, 0.30f);

        private enum MothershipTargetKind : byte
        {
            FleetHostile = 0,
            EnemyGuard = 1,
            SpaceMonster = 2,
        }

        private struct MothershipFleetThreatEntry
        {
            public int AgentIndex;
            public float TimeRemaining;
            public int HitOrder;
        }

        private struct MothershipGuardThreatEntry
        {
            public EnemyGuardShip Guard;
            public float TimeRemaining;
            public int HitOrder;
        }

        private struct MothershipMonsterThreatEntry
        {
            public SpaceMonsterEntity Monster;
            public float TimeRemaining;
            public int HitOrder;
        }

        private struct MothershipSelectedTarget
        {
            public MothershipTargetKind Kind;
            public int FleetAgentIndex;
            public EnemyGuardShip Guard;
            public SpaceMonsterEntity Monster;
            public Vector3 LocalPos;
            public float DistSq;
            public bool IsRetaliation;
            public int ThreatOrder;
        }

        private readonly List<MothershipFleetThreatEntry> _msFleetThreats = new List<MothershipFleetThreatEntry>(MothershipMaxTrackedThreatsPerKind);
        private readonly List<MothershipGuardThreatEntry> _msGuardThreats = new List<MothershipGuardThreatEntry>(MothershipMaxTrackedThreatsPerKind);
        private readonly List<MothershipMonsterThreatEntry> _msMonsterThreats = new List<MothershipMonsterThreatEntry>(MothershipMaxTrackedThreatsPerKind);
        private readonly MothershipSelectedTarget[] _msSelectedTargets = new MothershipSelectedTarget[MothershipMaxTargetsPerSalvo];

        private float _msDefenseSalvoTimer = 0.25f;
        private int _msDefenseSalvoCount;
        private int _msDefenseTurretCursor;
        private int _msDefenseThreatSeq;
        private float _msShieldHitSfxLastTime = -10f;
        private float _msHullAlarmSfxLastTime = -10f;
        private bool _msHullAlarm60Played;
        private bool _msHullAlarm30Played;
        private GameObject _msDamageVfxRoot;
        private ParticleSystem[] _msDamageSmokeSystems;
        private ParticleSystem[] _msDamageEmberSystems;
        private bool _msDamageVfxBuilt;

        internal int MothershipDefenseSalvoCount => _msDefenseSalvoCount;
        internal bool HasActiveMothershipThreat =>
            _msFleetThreats.Count > 0 || _msGuardThreats.Count > 0 || _msMonsterThreats.Count > 0;

        /// <summary>Registra nave hostil da frota Arconte que atingiu a Nave-Mae para retaliacao imediata.</summary>
        internal void RecordMothershipFleetThreat(int hostileAgentIndex)
        {
            if (hostileAgentIndex < 0 || _fleetEngine == null || hostileAgentIndex >= _fleetEngine.AgentCount)
                return;
            var agents = _fleetEngine.CurrentAgents;
            if (agents[hostileAgentIndex].Alive == 0 || agents[hostileAgentIndex].Faction != SpaceFleetFaction.HostileArchon)
                return;

            bool hadThreat = HasActiveMothershipThreat;
            int order = ++_msDefenseThreatSeq;

            for (int i = 0; i < _msFleetThreats.Count; i++)
            {
                if (_msFleetThreats[i].AgentIndex == hostileAgentIndex)
                {
                    _msFleetThreats[i] = new MothershipFleetThreatEntry
                    {
                        AgentIndex = hostileAgentIndex,
                        TimeRemaining = MothershipThreatRetentionSeconds,
                        HitOrder = order,
                    };
                    BoostRetaliationCadence(hadThreat);
                    return;
                }
            }

            if (_msFleetThreats.Count < MothershipMaxTrackedThreatsPerKind)
            {
                _msFleetThreats.Add(new MothershipFleetThreatEntry
                {
                    AgentIndex = hostileAgentIndex,
                    TimeRemaining = MothershipThreatRetentionSeconds,
                    HitOrder = order,
                });
            }
            else
            {
                int oldestIdx = 0;
                int oldestOrder = _msFleetThreats[0].HitOrder;
                for (int i = 1; i < _msFleetThreats.Count; i++)
                {
                    if (_msFleetThreats[i].HitOrder < oldestOrder)
                    {
                        oldestOrder = _msFleetThreats[i].HitOrder;
                        oldestIdx = i;
                    }
                }
                _msFleetThreats[oldestIdx] = new MothershipFleetThreatEntry
                {
                    AgentIndex = hostileAgentIndex,
                    TimeRemaining = MothershipThreatRetentionSeconds,
                    HitOrder = order,
                };
            }

            BoostRetaliationCadence(hadThreat);
        }

        /// <summary>Registra guarda ou pirata espacial que atacou a Nave-Mae para retaliacao imediata.</summary>
        internal void RecordMothershipGuardThreat(EnemyGuardShip guard)
        {
            if (guard == null || !guard.IsAlive)
                return;

            bool hadThreat = HasActiveMothershipThreat;
            int order = ++_msDefenseThreatSeq;

            for (int i = 0; i < _msGuardThreats.Count; i++)
            {
                if (ReferenceEquals(_msGuardThreats[i].Guard, guard))
                {
                    _msGuardThreats[i] = new MothershipGuardThreatEntry
                    {
                        Guard = guard,
                        TimeRemaining = MothershipThreatRetentionSeconds,
                        HitOrder = order,
                    };
                    BoostRetaliationCadence(hadThreat);
                    return;
                }
            }

            if (_msGuardThreats.Count < MothershipMaxTrackedThreatsPerKind)
            {
                _msGuardThreats.Add(new MothershipGuardThreatEntry
                {
                    Guard = guard,
                    TimeRemaining = MothershipThreatRetentionSeconds,
                    HitOrder = order,
                });
            }
            else
            {
                int oldestIdx = 0;
                int oldestOrder = _msGuardThreats[0].HitOrder;
                for (int i = 1; i < _msGuardThreats.Count; i++)
                {
                    if (_msGuardThreats[i].HitOrder < oldestOrder)
                    {
                        oldestOrder = _msGuardThreats[i].HitOrder;
                        oldestIdx = i;
                    }
                }
                _msGuardThreats[oldestIdx] = new MothershipGuardThreatEntry
                {
                    Guard = guard,
                    TimeRemaining = MothershipThreatRetentionSeconds,
                    HitOrder = order,
                };
            }

            BoostRetaliationCadence(hadThreat);
        }

        /// <summary>Registra monstro espacial que atacou a Nave-Mae para retaliacao imediata.</summary>
        internal void RecordMothershipMonsterThreat(SpaceMonsterEntity monster)
        {
            if (monster == null || !monster.IsAlive || monster.Loco.IsReturningHome)
                return;

            bool hadThreat = HasActiveMothershipThreat;
            int order = ++_msDefenseThreatSeq;

            for (int i = 0; i < _msMonsterThreats.Count; i++)
            {
                if (ReferenceEquals(_msMonsterThreats[i].Monster, monster))
                {
                    _msMonsterThreats[i] = new MothershipMonsterThreatEntry
                    {
                        Monster = monster,
                        TimeRemaining = MothershipThreatRetentionSeconds,
                        HitOrder = order,
                    };
                    BoostRetaliationCadence(hadThreat);
                    return;
                }
            }

            if (_msMonsterThreats.Count < MothershipMaxTrackedThreatsPerKind)
            {
                _msMonsterThreats.Add(new MothershipMonsterThreatEntry
                {
                    Monster = monster,
                    TimeRemaining = MothershipThreatRetentionSeconds,
                    HitOrder = order,
                });
            }
            else
            {
                int oldestIdx = 0;
                int oldestOrder = _msMonsterThreats[0].HitOrder;
                for (int i = 1; i < _msMonsterThreats.Count; i++)
                {
                    if (_msMonsterThreats[i].HitOrder < oldestOrder)
                    {
                        oldestOrder = _msMonsterThreats[i].HitOrder;
                        oldestIdx = i;
                    }
                }
                _msMonsterThreats[oldestIdx] = new MothershipMonsterThreatEntry
                {
                    Monster = monster,
                    TimeRemaining = MothershipThreatRetentionSeconds,
                    HitOrder = order,
                };
            }

            BoostRetaliationCadence(hadThreat);
        }

        /// <summary>Remove uma entrada especifica de ameaca de frota (usado ao abater ou reciclar slot de agente).</summary>
        internal void RemoveMothershipFleetThreat(int agentIndex)
        {
            for (int i = _msFleetThreats.Count - 1; i >= 0; i--)
            {
                if (_msFleetThreats[i].AgentIndex == agentIndex)
                {
                    int last = _msFleetThreats.Count - 1;
                    _msFleetThreats[i] = _msFleetThreats[last];
                    _msFleetThreats.RemoveAt(last);
                }
            }
        }

        /// <summary>Limpa rastreadores de ameaca, contadores de salva, alarmes, VFX de dano e cooldown das torres da Nave-Mae.</summary>
        internal void ResetMothershipDefenseState()
        {
            _msFleetThreats.Clear();
            _msGuardThreats.Clear();
            _msMonsterThreats.Clear();
            Array.Clear(_msSelectedTargets, 0, _msSelectedTargets.Length);
            _msDefenseSalvoTimer = 0.25f;
            _msDefenseSalvoCount = 0;
            _msDefenseTurretCursor = 0;
            _msDefenseThreatSeq = 0;
            _msShieldHitSfxLastTime = -10f;
            _msHullAlarmSfxLastTime = -10f;
            _msHullAlarm60Played = false;
            _msHullAlarm30Played = false;
            DisposeMothershipDamageVfx();
        }

        /// <summary>
        /// Executa o ciclo das torres defensivas da Nave-Mae Planetaria em todos os modos (Atos e Voo Livre).
        /// Em <paramref name="showcaseOnly"/>, dispara os feixes visuais sem aplicar dano letal nem avancar vitorias.
        /// Pos-vitoria de historia, continua defendendo contra ameacas ambientes nao-historia (guardas e monstros).
        /// </summary>
        internal void TickPlanetaryMothershipDefenses(float dt, bool showcaseOnly, bool allowDefenseFire)
        {
            if (dt > 0f)
                PruneAndDecayMothershipThreats(dt);

            if (!allowDefenseFire || _isSpaceShipDead)
                return;

            if (GetPlanetaryMothershipHub() == null && _planetaryMothershipVisual == null)
                return;

            Vector3 msLocal = GetMothershipLocalPosition();
            Vector3 msWorld = SpaceOriginOffset + msLocal;
            UpdateMothershipHullDamageFeedback(msWorld, allowSfx: !showcaseOnly);

            if (dt > 0f)
                _msDefenseSalvoTimer -= dt;

            if (_msDefenseSalvoTimer > 0f)
                return;

            bool skipStoryFleetTargets = IsCosmicStoryBattleActive && CosmicStoryBattleResolved;
            int selectedCount = GatherMothershipSalvoTargets(msLocal, skipStoryFleetTargets);
            if (selectedCount <= 0)
            {
                _msDefenseSalvoTimer = MothershipIdleScanIntervalSeconds;
                return;
            }

            bool applyDamage = !showcaseOnly && (_fleetEngine == null || !_fleetEngine.PreventHostileKillsDuringIntro);
            int shotsFired = 0;
            bool anySelectedIsRetaliation = false;

            for (int i = 0; i < selectedCount; i++)
            {
                var target = _msSelectedTargets[i];
                if (!IsMothershipTargetStillAlive(target))
                    continue;

                if (target.IsRetaliation)
                    anySelectedIsRetaliation = true;

                Vector3 localHullPt = MothershipTurretLocalOffsets[_msDefenseTurretCursor & 3];
                _msDefenseTurretCursor++;
                Vector3 muzzleWorld = _planetaryMothershipVisual != null
                    ? _planetaryMothershipVisual.TransformPoint(localHullPt)
                    : (msWorld + localHullPt);
                Vector3 targetWorld = SpaceOriginOffset + target.LocalPos;

                float beamWidth = target.IsRetaliation ? 3.1f : 2.6f;
                float beamDuration = target.IsRetaliation ? 0.50f : 0.44f;
                SpawnUniqueBeamVfx(muzzleWorld, targetWorld, MothershipBeamCoreCyan, MothershipBeamFlareGold, beamWidth, beamDuration);

                if (applyDamage)
                    ApplyMothershipDefenseDamageToTarget(target);

                shotsFired++;
            }

            if (shotsFired > 0)
            {
                _msDefenseSalvoCount++;
                _msDefenseSalvoTimer = anySelectedIsRetaliation
                    ? MothershipRetaliationSalvoIntervalSeconds
                    : MothershipBaseSalvoIntervalSeconds;

                if (_msDefenseSalvoCount % 3 == 0)
                    SpawnUniqueRingWaveVfx(msWorld, MothershipBeamCoreCyan, 115f, 320f, 0.85f);
            }
            else
            {
                _msDefenseSalvoTimer = MothershipIdleScanIntervalSeconds;
            }
        }

        private void BoostRetaliationCadence(bool alreadyUnderThreat)
        {
            float cap = alreadyUnderThreat ? MothershipRetaliationSalvoIntervalSeconds : 0.05f;
            if (_msDefenseSalvoTimer > cap)
                _msDefenseSalvoTimer = cap;
            if (GetPlanetaryMothershipHub() != null || _planetaryMothershipVisual != null)
                NotifyMothershipShieldHitSfx(SpaceOriginOffset + GetMothershipLocalPosition());
        }

        private float ResolveMothershipSfxAttenuation(Vector3 worldPos)
        {
            Vector3 listenerPos;
            if (_flightCamera != null)
                listenerPos = _flightCamera.transform.position;
            else if (PhysicsWorld?.Ship != null)
                listenerPos = SpaceOriginOffset + new Vector3(PhysicsWorld.Ship.Position.X, PhysicsWorld.Ship.Position.Y, PhysicsWorld.Ship.Position.Z);
            else
                return 0.6f;

            float dist = Vector3.Distance(worldPos, listenerPos);
            if (dist >= MothershipSfxMaxAudibleDistanceMeters) return 0f;
            if (dist <= 160f) return 1f;
            float t = Mathf.Clamp01(1f - (dist - 160f) / (MothershipSfxMaxAudibleDistanceMeters - 160f));
            return t * t;
        }

        internal void NotifyMothershipShieldHitSfx(Vector3 hitWorldPos)
        {
            if (!Application.isPlaying || _isSpaceShipDead) return;
            float now = Time.unscaledTime;
            if (now - _msShieldHitSfxLastTime < MothershipShieldHitSfxCooldownSeconds) return;
            float atten = ResolveMothershipSfxAttenuation(hitWorldPos);
            if (atten <= 0.04f) return;
            _msShieldHitSfxLastTime = now;
            MysticAudioRuntimeService.PlayGeneral("shield_aether_bloom", hitWorldPos, 0.42f * atten, is2D: true, pitchJitter: 0.05f);
        }

        private void UpdateMothershipHullDamageFeedback(Vector3 msWorld, bool allowSfx)
        {
            bool defendStoryMothership = IsMothershipDefenseMissionActive && !CosmicStoryBattleResolved && MothershipDefenseMaxHp > 0.1f;
            if (!defendStoryMothership)
            {
                if (_msDamageVfxRoot != null && _msDamageVfxRoot.activeSelf)
                    SetMothershipDamageVfxEmission(0f, 0f, active: false);
                return;
            }

            float hpFrac = MothershipDefenseHpNormalized;

            if (allowSfx && Application.isPlaying)
            {
                float now = Time.unscaledTime;
                if (hpFrac > 0.72f)
                {
                    _msHullAlarm60Played = false;
                    _msHullAlarm30Played = false;
                }
                else if (hpFrac > 0.40f)
                {
                    _msHullAlarm30Played = false;
                }

                if (!_msHullAlarm60Played && hpFrac <= 0.60f && hpFrac > 0.30f
                    && now - _msHullAlarmSfxLastTime >= MothershipHullAlarmSfxCooldownSeconds)
                {
                    _msHullAlarm60Played = true;
                    _msHullAlarmSfxLastTime = now;
                    float atten = Mathf.Max(0.45f, ResolveMothershipSfxAttenuation(msWorld));
                    MysticAudioRuntimeService.PlayGeneral("rts_warning_horn", msWorld, 0.52f * atten, is2D: true, pitchJitter: 0.02f);
                }
                else if (!_msHullAlarm30Played && hpFrac <= 0.30f && hpFrac > 0.001f
                         && now - _msHullAlarmSfxLastTime >= MothershipHullAlarmSfxCooldownSeconds)
                {
                    _msHullAlarm30Played = true;
                    _msHullAlarmSfxLastTime = now;
                    float atten = Mathf.Max(0.55f, ResolveMothershipSfxAttenuation(msWorld));
                    MysticAudioRuntimeService.PlayGeneral("rts_warning_horn", msWorld, 0.74f * atten, is2D: true, pitchJitter: 0.03f);
                }
            }

            if (_planetaryMothershipVisual != null && hpFrac < 0.70f)
            {
                EnsureMothershipDamageVfx();
                float sev = Mathf.Clamp01((0.70f - hpFrac) / 0.55f);
                int activePoints = hpFrac <= 0.30f ? MothershipBreachLocalOffsets.Length : (hpFrac <= 0.50f ? 3 : 2);
                SetMothershipDamageVfxEmission(Mathf.Lerp(6f, 20f, sev), Mathf.Lerp(5f, 18f, sev), active: true, activeBreachCount: activePoints);
            }
            else if (_msDamageVfxRoot != null && _msDamageVfxRoot.activeSelf)
            {
                SetMothershipDamageVfxEmission(0f, 0f, active: false);
            }
        }

        private void EnsureMothershipDamageVfx()
        {
            if (_msDamageVfxBuilt && _msDamageVfxRoot != null) return;
            if (_planetaryMothershipVisual == null) return;

            _msDamageVfxRoot = new GameObject("MothershipDamageVfxRoot");
            _msDamageVfxRoot.transform.SetParent(_planetaryMothershipVisual, false);
            _msDamageVfxRoot.transform.localPosition = Vector3.zero;
            _msDamageVfxRoot.transform.localRotation = Quaternion.identity;

            int count = MothershipBreachLocalOffsets.Length;
            _msDamageSmokeSystems = new ParticleSystem[count];
            _msDamageEmberSystems = new ParticleSystem[count];

            Texture2D softTex = CreateSoftSpaceDustTexture();
            Material smokeMat = SkillWorldVfx.MaterialFor(softTex, additive: false);
            Material emberMat = SkillWorldVfx.MaterialFor(softTex, additive: true);

            for (int i = 0; i < count; i++)
            {
                var breachGo = new GameObject($"MsHullBreach_{i}");
                breachGo.transform.SetParent(_msDamageVfxRoot.transform, false);
                breachGo.transform.localPosition = MothershipBreachLocalOffsets[i];

                // Smoke plume
                var smokeGo = new GameObject("Smoke");
                smokeGo.transform.SetParent(breachGo.transform, false);
                var smokePs = smokeGo.AddComponent<ParticleSystem>();
                var sm = smokePs.main;
                sm.loop = true;
                sm.playOnAwake = false;
                sm.simulationSpace = ParticleSystemSimulationSpace.World;
                sm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
                sm.startSpeed = new ParticleSystem.MinMaxCurve(4f, 11f);
                sm.startSize = new ParticleSystem.MinMaxCurve(6.5f, 16.0f);
                sm.maxParticles = 48;
                sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.18f, 0.14f, 0.13f, 0.55f), new Color(0.42f, 0.22f, 0.12f, 0.42f));
                var sem = smokePs.emission;
                sem.rateOverTime = 0f;
                var ssh = smokePs.shape;
                ssh.enabled = true;
                ssh.shapeType = ParticleSystemShapeType.Sphere;
                ssh.radius = 5.5f;
                var scol = smokePs.colorOverLifetime;
                scol.enabled = true;
                var sgrad = new Gradient();
                sgrad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.95f, 0.46f, 0.16f), 0f), new GradientColorKey(new Color(0.16f, 0.14f, 0.14f), 0.35f), new GradientColorKey(new Color(0.08f, 0.08f, 0.10f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.48f, 0.18f), new GradientAlphaKey(0f, 1f) });
                scol.color = sgrad;
                var spr = smokeGo.GetComponent<ParticleSystemRenderer>();
                if (spr != null)
                {
                    if (smokeMat != null) spr.sharedMaterial = smokeMat;
                    spr.shadowCastingMode = ShadowCastingMode.Off;
                    spr.receiveShadows = false;
                }
                _msDamageSmokeSystems[i] = smokePs;

                // Incandescent ember/spark burst
                var emberGo = new GameObject("Embers");
                emberGo.transform.SetParent(breachGo.transform, false);
                var emberPs = emberGo.AddComponent<ParticleSystem>();
                var em = emberPs.main;
                em.loop = true;
                em.playOnAwake = false;
                em.simulationSpace = ParticleSystemSimulationSpace.World;
                em.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
                em.startSpeed = new ParticleSystem.MinMaxCurve(10f, 26f);
                em.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.9f);
                em.maxParticles = 40;
                em.startColor = new ParticleSystem.MinMaxGradient(new Color(1.00f, 0.90f, 0.42f, 1f), new Color(1.00f, 0.38f, 0.10f, 1f));
                var eem = emberPs.emission;
                eem.rateOverTime = 0f;
                var esh = emberPs.shape;
                esh.enabled = true;
                esh.shapeType = ParticleSystemShapeType.Sphere;
                esh.radius = 4.2f;
                var ecol = emberPs.colorOverLifetime;
                ecol.enabled = true;
                var egrad = new Gradient();
                egrad.SetKeys(
                    new[] { new GradientColorKey(new Color(1.00f, 0.94f, 0.56f), 0f), new GradientColorKey(new Color(1.00f, 0.42f, 0.10f), 0.55f), new GradientColorKey(new Color(0.75f, 0.12f, 0.03f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
                ecol.color = egrad;
                var epr = emberGo.GetComponent<ParticleSystemRenderer>();
                if (epr != null)
                {
                    if (emberMat != null) epr.sharedMaterial = emberMat;
                    epr.renderMode = ParticleSystemRenderMode.Stretch;
                    epr.velocityScale = 0.06f;
                    epr.lengthScale = 2.4f;
                    epr.shadowCastingMode = ShadowCastingMode.Off;
                    epr.receiveShadows = false;
                }
                _msDamageEmberSystems[i] = emberPs;
            }

            _msDamageVfxBuilt = true;
        }

        private void SetMothershipDamageVfxEmission(float smokeRate, float emberRate, bool active, int activeBreachCount = 4)
        {
            if (_msDamageVfxRoot != null && _msDamageVfxRoot.activeSelf != active)
                _msDamageVfxRoot.SetActive(active);

            if (_msDamageSmokeSystems != null)
            {
                for (int i = 0; i < _msDamageSmokeSystems.Length; i++)
                {
                    var ps = _msDamageSmokeSystems[i];
                    if (ps == null) continue;
                    bool on = active && i < activeBreachCount && smokeRate > 0.05f;
                    var em = ps.emission;
                    em.rateOverTime = on ? smokeRate : 0f;
                    if (on && !ps.isPlaying) ps.Play();
                    else if (!on && ps.isPlaying) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
            }
            if (_msDamageEmberSystems != null)
            {
                for (int i = 0; i < _msDamageEmberSystems.Length; i++)
                {
                    var ps = _msDamageEmberSystems[i];
                    if (ps == null) continue;
                    bool on = active && i < activeBreachCount && emberRate > 0.05f;
                    var em = ps.emission;
                    em.rateOverTime = on ? emberRate : 0f;
                    if (on && !ps.isPlaying) ps.Play();
                    else if (!on && ps.isPlaying) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        private void DisposeMothershipDamageVfx()
        {
            if (_msDamageVfxRoot != null)
                SafeDestroy(_msDamageVfxRoot);
            _msDamageVfxRoot = null;
            _msDamageSmokeSystems = null;
            _msDamageEmberSystems = null;
            _msDamageVfxBuilt = false;
        }

        private void PruneAndDecayMothershipThreats(float dt)
        {
            int fleetCount = _fleetEngine != null ? _fleetEngine.AgentCount : 0;
            var agents = _fleetEngine != null ? _fleetEngine.CurrentAgents : null;

            for (int i = _msFleetThreats.Count - 1; i >= 0; i--)
            {
                var entry = _msFleetThreats[i];
                entry.TimeRemaining -= dt;
                bool valid = entry.TimeRemaining > 0f
                    && agents != null
                    && entry.AgentIndex >= 0
                    && entry.AgentIndex < fleetCount
                    && agents[entry.AgentIndex].Alive != 0
                    && agents[entry.AgentIndex].Faction == SpaceFleetFaction.HostileArchon;

                if (!valid)
                {
                    int last = _msFleetThreats.Count - 1;
                    _msFleetThreats[i] = _msFleetThreats[last];
                    _msFleetThreats.RemoveAt(last);
                }
                else
                {
                    _msFleetThreats[i] = entry;
                }
            }

            for (int i = _msGuardThreats.Count - 1; i >= 0; i--)
            {
                var entry = _msGuardThreats[i];
                entry.TimeRemaining -= dt;
                if (entry.TimeRemaining <= 0f || entry.Guard == null || !entry.Guard.IsAlive)
                {
                    int last = _msGuardThreats.Count - 1;
                    _msGuardThreats[i] = _msGuardThreats[last];
                    _msGuardThreats.RemoveAt(last);
                }
                else
                {
                    _msGuardThreats[i] = entry;
                }
            }

            for (int i = _msMonsterThreats.Count - 1; i >= 0; i--)
            {
                var entry = _msMonsterThreats[i];
                entry.TimeRemaining -= dt;
                if (entry.TimeRemaining <= 0f || entry.Monster == null || !entry.Monster.IsAlive || entry.Monster.Loco.IsReturningHome)
                {
                    int last = _msMonsterThreats.Count - 1;
                    _msMonsterThreats[i] = _msMonsterThreats[last];
                    _msMonsterThreats.RemoveAt(last);
                }
                else
                {
                    _msMonsterThreats[i] = entry;
                }
            }
        }

        private int GatherMothershipSalvoTargets(Vector3 msLocal, bool skipStoryFleetTargets)
        {
            int selected = 0;

            // Prioridade 1: atacantes recentes da Nave-Mae (retaliacao imediata, do mais recente ao mais antigo).
            while (selected < MothershipMaxTargetsPerSalvo)
            {
                if (!TryFindBestThreatTarget(msLocal, selected, skipStoryFleetTargets, out var bestThreat))
                    break;
                _msSelectedTargets[selected++] = bestThreat;
            }

            // Prioridade 2: agentes hostis Arconte mais proximos dentro de 1400m (ignora pos-vitoria da historia).
            if (!skipStoryFleetTargets)
            {
                while (selected < MothershipMaxTargetsPerSalvo)
                {
                    if (!TryFindClosestFleetHostile(msLocal, selected, out var bestFleet))
                        break;
                    _msSelectedTargets[selected++] = bestFleet;
                }
            }

            // Prioridade 3: guardas/piratas espaciais mais proximos dentro de 1400m.
            while (selected < MothershipMaxTargetsPerSalvo)
            {
                if (!TryFindClosestEnemyGuard(msLocal, selected, out var bestGuard))
                    break;
                _msSelectedTargets[selected++] = bestGuard;
            }

            // Prioridade 4: monstros espaciais hostis mais proximos dentro de 1050m.
            while (selected < MothershipMaxTargetsPerSalvo)
            {
                if (!TryFindClosestSpaceMonster(msLocal, selected, out var bestMonster))
                    break;
                _msSelectedTargets[selected++] = bestMonster;
            }

            return selected;
        }

        private bool TryFindBestThreatTarget(Vector3 msLocal, int selectedCount, bool skipStoryFleetTargets, out MothershipSelectedTarget best)
        {
            best = default;
            bool found = false;
            int bestOrder = int.MinValue;
            float bestDistSq = float.MaxValue;

            if (!skipStoryFleetTargets && _fleetEngine != null)
            {
                var agents = _fleetEngine.CurrentAgents;
                int agentCount = _fleetEngine.AgentCount;
                for (int i = 0; i < _msFleetThreats.Count; i++)
                {
                    var th = _msFleetThreats[i];
                    if (th.AgentIndex < 0 || th.AgentIndex >= agentCount) continue;
                    var a = agents[th.AgentIndex];
                    if (a.Alive == 0 || a.Faction != SpaceFleetFaction.HostileArchon) continue;
                    if (IsFleetAgentAlreadySelected(th.AgentIndex, selectedCount)) continue;

                    Vector3 localPos = new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                    float dSq = (localPos - msLocal).sqrMagnitude;
                    if (dSq > MothershipRetaliationRangeSq) continue;

                    if (!found || th.HitOrder > bestOrder || (th.HitOrder == bestOrder && dSq < bestDistSq))
                    {
                        found = true;
                        bestOrder = th.HitOrder;
                        bestDistSq = dSq;
                        best = new MothershipSelectedTarget
                        {
                            Kind = MothershipTargetKind.FleetHostile,
                            FleetAgentIndex = th.AgentIndex,
                            LocalPos = localPos,
                            DistSq = dSq,
                            IsRetaliation = true,
                            ThreatOrder = th.HitOrder,
                        };
                    }
                }
            }

            for (int i = 0; i < _msGuardThreats.Count; i++)
            {
                var th = _msGuardThreats[i];
                var g = th.Guard;
                if (g == null || !g.IsAlive || g.Root == null) continue;
                if (IsGuardAlreadySelected(g, selectedCount)) continue;

                Vector3 localPos = g.Root.position - SpaceOriginOffset;
                float dSq = (localPos - msLocal).sqrMagnitude;
                if (dSq > MothershipRetaliationRangeSq) continue;

                if (!found || th.HitOrder > bestOrder || (th.HitOrder == bestOrder && dSq < bestDistSq))
                {
                    found = true;
                    bestOrder = th.HitOrder;
                    bestDistSq = dSq;
                    best = new MothershipSelectedTarget
                    {
                        Kind = MothershipTargetKind.EnemyGuard,
                        FleetAgentIndex = -1,
                        Guard = g,
                        LocalPos = localPos,
                        DistSq = dSq,
                        IsRetaliation = true,
                        ThreatOrder = th.HitOrder,
                    };
                }
            }

            for (int i = 0; i < _msMonsterThreats.Count; i++)
            {
                var th = _msMonsterThreats[i];
                var m = th.Monster;
                if (m == null || !m.IsAlive || m.Loco.IsReturningHome) continue;
                if (IsMonsterAlreadySelected(m, selectedCount)) continue;

                Vector3 localPos = GetMonsterLocalPositionForDefense(m);
                float dSq = (localPos - msLocal).sqrMagnitude;
                if (dSq > MothershipMonsterRetaliationRangeSq) continue;

                if (!found || th.HitOrder > bestOrder || (th.HitOrder == bestOrder && dSq < bestDistSq))
                {
                    found = true;
                    bestOrder = th.HitOrder;
                    bestDistSq = dSq;
                    best = new MothershipSelectedTarget
                    {
                        Kind = MothershipTargetKind.SpaceMonster,
                        FleetAgentIndex = -1,
                        Monster = m,
                        LocalPos = localPos,
                        DistSq = dSq,
                        IsRetaliation = true,
                        ThreatOrder = th.HitOrder,
                    };
                }
            }

            return found;
        }

        private bool TryFindClosestFleetHostile(Vector3 msLocal, int selectedCount, out MothershipSelectedTarget best)
        {
            best = default;
            if (_fleetEngine == null) return false;

            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            bool found = false;
            float bestDistSq = MothershipDefenseRangeSq;

            for (int i = 0; i < count; i++)
            {
                var a = agents[i];
                if (a.Alive == 0 || a.Faction != SpaceFleetFaction.HostileArchon) continue;
                if (IsFleetAgentAlreadySelected(i, selectedCount)) continue;

                Vector3 localPos = new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                float dSq = (localPos - msLocal).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    found = true;
                    bestDistSq = dSq;
                    best = new MothershipSelectedTarget
                    {
                        Kind = MothershipTargetKind.FleetHostile,
                        FleetAgentIndex = i,
                        LocalPos = localPos,
                        DistSq = dSq,
                        IsRetaliation = false,
                    };
                }
            }

            return found;
        }

        private bool TryFindClosestEnemyGuard(Vector3 msLocal, int selectedCount, out MothershipSelectedTarget best)
        {
            best = default;
            bool found = false;
            float bestDistSq = MothershipDefenseRangeSq;

            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g == null || !g.IsAlive || g.Root == null) continue;
                if (IsGuardAlreadySelected(g, selectedCount)) continue;

                Vector3 localPos = g.Root.position - SpaceOriginOffset;
                float dSq = (localPos - msLocal).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    found = true;
                    bestDistSq = dSq;
                    best = new MothershipSelectedTarget
                    {
                        Kind = MothershipTargetKind.EnemyGuard,
                        FleetAgentIndex = -1,
                        Guard = g,
                        LocalPos = localPos,
                        DistSq = dSq,
                        IsRetaliation = false,
                    };
                }
            }

            return found;
        }

        private bool TryFindClosestSpaceMonster(Vector3 msLocal, int selectedCount, out MothershipSelectedTarget best)
        {
            best = default;
            bool found = false;
            float bestDistSq = MothershipMonsterDefenseRangeSq;

            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Loco.IsReturningHome) continue;
                if (IsMonsterAlreadySelected(m, selectedCount)) continue;

                Vector3 localPos = GetMonsterLocalPositionForDefense(m);
                float dSq = (localPos - msLocal).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    found = true;
                    bestDistSq = dSq;
                    best = new MothershipSelectedTarget
                    {
                        Kind = MothershipTargetKind.SpaceMonster,
                        FleetAgentIndex = -1,
                        Monster = m,
                        LocalPos = localPos,
                        DistSq = dSq,
                        IsRetaliation = false,
                    };
                }
            }

            return found;
        }

        private bool IsFleetAgentAlreadySelected(int agentIndex, int selectedCount)
        {
            for (int i = 0; i < selectedCount; i++)
            {
                if (_msSelectedTargets[i].Kind == MothershipTargetKind.FleetHostile
                    && _msSelectedTargets[i].FleetAgentIndex == agentIndex)
                    return true;
            }
            return false;
        }

        private bool IsGuardAlreadySelected(EnemyGuardShip guard, int selectedCount)
        {
            for (int i = 0; i < selectedCount; i++)
            {
                if (_msSelectedTargets[i].Kind == MothershipTargetKind.EnemyGuard
                    && ReferenceEquals(_msSelectedTargets[i].Guard, guard))
                    return true;
            }
            return false;
        }

        private bool IsMonsterAlreadySelected(SpaceMonsterEntity monster, int selectedCount)
        {
            for (int i = 0; i < selectedCount; i++)
            {
                if (_msSelectedTargets[i].Kind == MothershipTargetKind.SpaceMonster
                    && ReferenceEquals(_msSelectedTargets[i].Monster, monster))
                    return true;
            }
            return false;
        }

        private Vector3 GetMonsterLocalPositionForDefense(SpaceMonsterEntity m)
        {
            if (m.Root != null)
                return m.Root.position - SpaceOriginOffset;
            return ToV3(m.Loco.Position);
        }

        private bool IsMothershipTargetStillAlive(MothershipSelectedTarget target)
        {
            switch (target.Kind)
            {
                case MothershipTargetKind.FleetHostile:
                    return _fleetEngine != null
                        && target.FleetAgentIndex >= 0
                        && target.FleetAgentIndex < _fleetEngine.AgentCount
                        && _fleetEngine.CurrentAgents[target.FleetAgentIndex].Alive != 0;
                case MothershipTargetKind.EnemyGuard:
                    return target.Guard != null && target.Guard.IsAlive;
                case MothershipTargetKind.SpaceMonster:
                    return target.Monster != null && target.Monster.IsAlive && !target.Monster.Loco.IsReturningHome;
                default:
                    return false;
            }
        }

        private float ResolveMothershipDefenseCapScale()
        {
            string planetId = _session?.ActivePlanet?.PlanetId ?? PhysicsWorld?.Telemetry.DominantBodyId ?? "";
            int enemyLv = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel(
                planetId,
                _session?.Galaxy,
                ResolveMainHeroLevel(),
                isBoss: false,
                isRoamer: !IsCosmicStoryBattleActive);
            float scale = SpaceEnemyScalingRules.EvaluateFleetProgressionHpMult(enemyLv);
            if (IsCosmicStoryBattleActive && ActiveCosmicStoryAct != null)
            {
                float actScale = SpaceEnemyScalingRules.EvaluateStoryActHostileHpMult(ActiveCosmicStoryAct.ActNumber);
                scale = Mathf.Max(scale, actScale);
            }
            return Mathf.Clamp(scale, 1.0f, 3.0f);
        }

        private void ApplyMothershipDefenseDamageToTarget(MothershipSelectedTarget target)
        {
            float capScale = ResolveMothershipDefenseCapScale();
            float minScale = Mathf.Lerp(1.0f, capScale, 0.5f);

            switch (target.Kind)
            {
                case MothershipTargetKind.FleetHostile:
                {
                    if (_fleetEngine == null || target.FleetAgentIndex < 0 || target.FleetAgentIndex >= _fleetEngine.AgentCount)
                        return;
                    float fleetCapScale = IsPlayerKillQuotaMissionActive ? Mathf.Min(capScale, 1.35f) : capScale;
                    float maxHp = _fleetEngine.CurrentAgents[target.FleetAgentIndex].MaxHealth;
                    float dmg = Mathf.Clamp(
                        maxHp * (target.IsRetaliation ? 0.14f : 0.12f),
                        18f * Mathf.Lerp(1.0f, fleetCapScale, 0.5f),
                        (target.IsRetaliation ? 58f : 48f) * fleetCapScale);
                    // fromPlayer: false indica origem apenas das torres da Nave-Mae (sem hitmarker/popup do jogador).
                    // DamageSingleHostileFleetAgent concede credito de kill ao jogador se o alvo foi marcado recentemente (TagAgentByPlayer).
                    DamageSingleHostileFleetAgent(target.FleetAgentIndex, dmg, isCrit: false, fromPlayer: false);
                    break;
                }
                case MothershipTargetKind.EnemyGuard:
                {
                    var g = target.Guard;
                    if (g == null || !g.IsAlive) return;
                    float totalPool = Mathf.Max(1f, g.MaxHp + g.MaxShield);
                    float pct = g.IsBoss ? 0.05f : (target.IsRetaliation ? 0.13f : 0.10f);
                    float maxCap = (g.IsBoss ? 110f : (target.IsRetaliation ? 85f : 65f)) * capScale;
                    float dmg = Mathf.Clamp(totalPool * pct, 24f * minScale, maxCap);
                    ApplyAllyDamageToEnemyGuard(g, MothershipAttackerCode, dmg, target.LocalPos, isFromMothership: true);
                    break;
                }
                case MothershipTargetKind.SpaceMonster:
                {
                    var m = target.Monster;
                    if (m == null || !m.IsAlive || m.Loco.IsReturningHome) return;
                    bool isApex = m.Species != null && m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss;
                    float totalPool = Mathf.Max(1f, m.MaxHp + m.MaxShield);
                    float pct = isApex ? 0.04f : (target.IsRetaliation ? 0.11f : 0.08f);
                    float maxCap = (isApex ? 120f : (target.IsRetaliation ? 95f : 72f)) * capScale;
                    float dmg = Mathf.Clamp(totalPool * pct, 26f * minScale, maxCap);
                    DamageSingleSpaceMonsterFromAlly(m, MothershipAttackerCode, dmg, target.LocalPos, isFromMothership: true);
                    break;
                }
            }
        }
    }
}
