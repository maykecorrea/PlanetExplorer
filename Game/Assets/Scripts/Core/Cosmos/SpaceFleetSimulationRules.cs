using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    public enum FleetSkillCastPhase
    {
        Telegraph = 0,
        Release = 1
    }

    public readonly struct FleetSkillCastEvent
    {
        public readonly int AgentIndex;
        public readonly int TargetIndex;
        public readonly string SkillId;
        public readonly FleetSkillCastPhase Phase;
        public readonly float WorldX;
        public readonly float WorldY;
        public readonly float WorldZ;
        public readonly float TargetX;
        public readonly float TargetY;
        public readonly float TargetZ;
        public readonly float RadiusMeters;
        public readonly float Damage;
        public readonly float ShieldDrain;
        public readonly EnemyShipVfxPattern VfxPattern;

        public FleetSkillCastEvent(
            int agentIndex,
            int targetIndex,
            string skillId,
            FleetSkillCastPhase phase,
            float worldX,
            float worldY,
            float worldZ,
            float targetX,
            float targetY,
            float targetZ,
            float radiusMeters,
            float damage,
            float shieldDrain,
            EnemyShipVfxPattern vfxPattern)
        {
            AgentIndex = agentIndex;
            TargetIndex = targetIndex;
            SkillId = skillId ?? string.Empty;
            Phase = phase;
            WorldX = worldX;
            WorldY = worldY;
            WorldZ = worldZ;
            TargetX = targetX;
            TargetY = targetY;
            TargetZ = targetZ;
            RadiusMeters = radiusMeters;
            Damage = damage;
            ShieldDrain = shieldDrain;
            VfxPattern = vfxPattern;
        }
    }

    public enum SpaceFleetFaction : byte
    {
        AlliedAnu = 0,
        HostileArchon = 1
    }

    public enum SpaceFleetTacticalOrder : byte
    {
        FocusTarget_F1 = 0,
        EscortDome_F2 = 1,
        FreeBreakOrbit_F3 = 2
    }

    public enum SpaceFleetShipClass : byte
    {
        Interceptor = 0,
        Frigate = 1,
        SiegeCruiser = 2
    }

    /// <summary>IA multi-estado de voo espacial (substitui órbita infinita por passagens retas, curvas amplas e evasão ocasional).</summary>
    public enum SpaceFlightAiManeuverState : byte
    {
        ApproachStraight = 0,
        WideCurveTurn = 1,
        OccasionalOrbitEvade = 2
    }

    public struct SpaceFleetAgent
    {
        public CosmicVec3 Position;
        public CosmicVec3 Forward;
        public CosmicVec3 Velocity;
        public float Health;
        public float MaxHealth;
        public float CruiseSpeed;
        public float TurnSpeedRad;
        public float WeaponRange;
        public float WeaponDamage;
        public float FireInterval;
        public float FireCooldown;
        public int AssignedTargetIndex;
        public uint RngState;
        public SpaceFleetFaction Faction;
        public SpaceFleetShipClass ShipClass;
        public int TagId;
        public float SpecialSkillCooldown;
        public string PendingSkillId;
        public float PendingSkillTimer;
        public int PendingTargetIndex;
        public SpaceFlightAiManeuverState AiState;
        public float AiStateTimer;
        public sbyte AiTurnSign;
        public byte Alive;
        public int LastAttackerIndex;
        public float LastAttackerTimer;
        public float PlayerTagTimer;
    }

    public struct SpaceFleetShotEvent
    {
        public CosmicVec3 Origin;
        public CosmicVec3 EndPoint;
        /// <summary>&gt;= 0: índice de agente da frota | -2: alvo/Dreadnought travado em [R] | -3: Nave-Mãe.</summary>
        public int VictimAgentIndex;
        public int AttackerAgentIndex;
        public float Damage;
        public SpaceFleetFaction Faction;
    }

    /// <summary>
    /// Núcleo puro Zero-GC da Simulação de Frota Orbital 3D (double-buffer, 3 anéis de LOD lógico,
    /// separação Boids, evasão Keep-Out planetária, break-off tangencial, ordens táticas [F1]/[F2]/[F3]
    /// e cálculo de Supremacia Orbital por peso de classe). 100% determinístico e testável fora do Unity.
    /// </summary>
    public sealed class SpaceFleetSimulationEngine
    {
        public const int VictimLockedEnemyCode = -2;
        public const int VictimPlayerMothershipCode = -3;

        public const int TagRegularShip = 1;
        public const int TagPlayerHangarShip = 100;
        public const int TagBossShip = 999;

        public const float SafeSmallObjectiveRadiusMeters = 28f;
        public const float NearLodRadiusMeters = 1200f;
        public const float MidLodRadiusMeters = 3000f;
        public const float EscortDomeRadiusMeters = 360f;
        public const float SeparationRadiusMeters = 40f;
        public const float BreakOffRadiusMeters = 95f;
        public const float RetaliationDurationSeconds = 8.0f;

        // DS-224: dogfight legível — hostis mais lentos e mais resistentes; corridas de ataque retas + curvas decisivas de retorno.
        /// <summary>Multiplicador de velocidade de cruzeiro das naves hostis (≈ -38%).</summary>
        public const float HostileSpeedMultiplier = 0.62f;
        /// <summary>Multiplicador base de casco das naves hostis (-25% base: 1.90f -> 1.425f); progressão escalada no spawn via SpaceEnemyScalingRules.</summary>
        public const float HostileHullMultiplier = SpaceEnemyScalingRules.HostileFleetBaseHullMultiplier;
        /// <summary>Multiplicador de taxa de giro das naves hostis (curvas decisivas de engajamento).</summary>
        public const float HostileTurnRateMultiplier = 0.72f;
        /// <summary>Distância do alvo a partir da qual a curva ampla de retorno termina e começa nova corrida reta.</summary>
        public const float WideTurnReengageDistanceMeters = 330f;
        /// <summary>Duração máxima de segurança de uma curva ampla (s).</summary>
        public const float WideTurnMaxSeconds = 7.5f;
        public const float FireConeMinCos = 0.951f; // ~18 graus (legado/referência)
        public const float InterceptorFireConeMinCos = 0.766f;  // ~40 graus
        public const float FrigateFireConeMinCos = 0.469f;      // ~62 graus (torretas/costados)
        public const float SiegeCruiserFireConeMinCos = 0.139f; // ~82 graus (baterias de costado)
        public const float MothershipSupremacyWeight = 15f;
        private const float MothershipLeashRadiusMeters = 2100f;
        private const float MothershipLeashSq = MothershipLeashRadiusMeters * MothershipLeashRadiusMeters;

        private readonly SpaceFleetAgent[] _bufA;
        private readonly SpaceFleetAgent[] _bufB;
        private readonly SpaceFleetShotEvent[] _shots;
        private readonly List<FleetSkillCastEvent> _lastStepSkillEvents = new List<FleetSkillCastEvent>(16);
        private readonly int[] _skillCycleIndices;
        private bool _readingFromA = true;
        private int _count;
        private int _shotCount;
        private uint _frameCounter;
        private float _alliedStoryDamageCapMult = 1f;
        private float _alliedSkillDamageBuffMult = 1f;

        public int Capacity => _bufA.Length;
        public int AgentCount => _count;
        public int ShotEventCount => _shotCount;
        public List<FleetSkillCastEvent> LastStepSkillEvents => _lastStepSkillEvents;
        public float AlliedStoryDamageCapMult => _alliedStoryDamageCapMult;
        public float AlliedSkillDamageBuffMult => _alliedSkillDamageBuffMult;
        public SpaceFleetTacticalOrder CurrentOrder { get; private set; } = SpaceFleetTacticalOrder.EscortDome_F2;
        public float OrbitalSupremacyRatio { get; private set; } = 0.5f;
        public int AliveAlliedCount { get; private set; }
        public int AliveHostileCount { get; private set; }

        public SpaceFleetSimulationEngine(int maxAgents = 160, int maxShotsPerStep = 256)
        {
            int cap = Math.Max(8, maxAgents);
            _bufA = new SpaceFleetAgent[cap];
            _bufB = new SpaceFleetAgent[cap];
            _shots = new SpaceFleetShotEvent[Math.Max(16, maxShotsPerStep)];
            _skillCycleIndices = new int[cap];
        }

        public SpaceFleetAgent[] CurrentAgents => _readingFromA ? _bufA : _bufB;
        public SpaceFleetShotEvent GetShotEvent(int index) => _shots[index];

        public static float GetFireConeMinCos(SpaceFleetShipClass shipClass)
        {
            switch (shipClass)
            {
                case SpaceFleetShipClass.SiegeCruiser: return SiegeCruiserFireConeMinCos;
                case SpaceFleetShipClass.Frigate: return FrigateFireConeMinCos;
                default: return InterceptorFireConeMinCos;
            }
        }

        public bool TryGetAgentPositionAndFaction(int index, out CosmicVec3 pos, out SpaceFleetFaction faction, out bool alive)
        {
            if (index < 0 || index >= _count)
            {
                pos = CosmicVec3.Zero;
                faction = SpaceFleetFaction.AlliedAnu;
                alive = false;
                return false;
            }

            var a = CurrentAgents[index];
            pos = a.Position;
            faction = a.Faction;
            alive = a.Alive != 0;
            return true;
        }

        public bool TryGetAgentSnapshot(int index, out SpaceFleetAgent snapshot)
        {
            if (index < 0 || index >= _count)
            {
                snapshot = default;
                return false;
            }

            snapshot = CurrentAgents[index];
            return true;
        }

        public void SetTacticalOrder(SpaceFleetTacticalOrder order)
        {
            CurrentOrder = order;
        }

        /// <summary>Quando true (ex.: introdução do Ato 1 do Cosmos), naves voam em aproximação limpa sem abrir fogo.</summary>
        public bool PauseCombatForIntro { get; set; }

        /// <summary>Quando true (ex.: Defesa da Nave-Mãe no Ato I), naves Arconte priorizam atacar diretamente a Nave-Mãe mesmo com escolta aliada viva (exceto ao retaliar atacante vivo).</summary>
        public bool HostilesPrioritizeMothership { get; set; }

        /// <summary>Raio real da fuselagem da Nave-Mãe (em metros) para que tiros acertem o casco e naves desviem sem atravessá-la.</summary>
        public float MothershipHullRadiusMeters { get; set; }

        /// <summary>Quando true (ex.: Arca móvel do Ato V ou comboio do Ato IX), substitui a âncora estática da Nave-Mãe por posição/raio dinâmicos.</summary>
        public bool HasDynamicObjectiveAnchor { get; set; }

        /// <summary>Posição dinâmica (local espacial) do objetivo protegido quando <see cref="HasDynamicObjectiveAnchor"/> está ativo.</summary>
        public CosmicVec3 DynamicObjectiveAnchorPos { get; set; }

        /// <summary>Raio dinâmico do objetivo protegido quando <see cref="HasDynamicObjectiveAnchor"/> está ativo.</summary>
        public float DynamicObjectiveAnchorRadiusMeters { get; set; }

        public void SetDynamicObjectiveAnchor(CosmicVec3 pos, float radiusMeters)
        {
            HasDynamicObjectiveAnchor = true;
            DynamicObjectiveAnchorPos = pos;
            DynamicObjectiveAnchorRadiusMeters = radiusMeters > 0f ? radiusMeters : 0f;
        }

        public void ClearDynamicObjectiveAnchor()
        {
            HasDynamicObjectiveAnchor = false;
            DynamicObjectiveAnchorPos = CosmicVec3.Zero;
            DynamicObjectiveAnchorRadiusMeters = 0f;
        }

        /// <summary>Quando true (durante modal/diálogo de abertura do Ato I), o combate visual rola solto mas nenhuma nave morre antes do jogador assumir.</summary>
        public bool PreventHostileKillsDuringIntro { get; set; }

        /// <summary>Posição real (local espacial) da Nave-Mãe Planetária para desvio suave e colisão sólida em qualquer modo.</summary>
        public CosmicVec3 RealMothershipPos;

        /// <summary>Raio real de colisão da Nave-Mãe Planetária em metros (0 desativa o obstáculo).</summary>
        public float RealMothershipCollisionRadius;

        public void SetPlanetaryMothershipObstacle(CosmicVec3 pos, float radiusMeters)
        {
            RealMothershipPos = pos;
            RealMothershipCollisionRadius = radiusMeters > 0f ? radiusMeters : 0f;
        }

        public void SetAlliedStoryDamageCapMult(float mult)
        {
            _alliedStoryDamageCapMult = Math.Max(0.10f, Math.Min(3.0f, mult));
        }

        public void SetAlliedSkillDamageBuff(float mult)
        {
            _alliedSkillDamageBuffMult = Math.Max(0.25f, Math.Min(3.0f, mult));
        }

        /// <summary>Compatibilidade retroativa: aplica o buff de habilidades sem sobrescrever o teto de dano da história.</summary>
        public void SetAlliedDamageBuff(float mult)
        {
            SetAlliedSkillDamageBuff(mult);
        }

        public void SetAgentForward(int index, CosmicVec3 forward, float initialFireCooldown = -1f)
        {
            if (index < 0 || index >= _count || forward.SqrMagnitude <= 0.0001f) return;
            CosmicVec3 n = forward.Normalized;
            var cur = CurrentAgents;
            var other = _readingFromA ? _bufB : _bufA;
            var a = cur[index];
            a.Forward = n;
            a.Velocity = Scale(n, a.CruiseSpeed * 0.65f);
            if (initialFireCooldown >= 0f) a.FireCooldown = initialFireCooldown;
            cur[index] = a;
            other[index] = a;
        }

        public bool DamageAgent(int targetIndex, float dmg)
        {
            return DamageAgent(targetIndex, dmg, out _, -1);
        }

        public bool DamageAgent(int targetIndex, float dmg, int attackerIndex)
        {
            return DamageAgent(targetIndex, dmg, out _, attackerIndex);
        }

        public bool DamageAgent(int index, float amount, out bool killed)
        {
            return DamageAgent(index, amount, out killed, -1);
        }

        public bool DamageAgent(int index, float amount, out bool killed, int attackerIndex)
        {
            killed = false;
            if (index < 0 || index >= _count || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return false;
            var cur = CurrentAgents;
            var other = _readingFromA ? _bufB : _bufA;
            var a = cur[index];
            if (a.Alive == 0) return false;
            if (attackerIndex >= 0 && attackerIndex < _count && attackerIndex != index)
            {
                var attacker = cur[attackerIndex];
                if (attacker.Alive != 0 && attacker.Faction != a.Faction)
                {
                    a.LastAttackerIndex = attackerIndex;
                    a.LastAttackerTimer = RetaliationDurationSeconds;
                    a.AssignedTargetIndex = attackerIndex;
                }
            }
            a.Health -= amount;
            if (PreventHostileKillsDuringIntro)
            {
                float floorHp = a.MaxHealth * 0.25f;
                if (a.Health < floorHp) a.Health = floorHp;
            }
            else if (a.Health <= 0f)
            {
                a.Health = 0f;
                a.Alive = 0;
                a.LastAttackerIndex = -1;
                a.LastAttackerTimer = 0f;
                a.PendingSkillId = string.Empty;
                a.PendingSkillTimer = 0f;
                a.PendingTargetIndex = -1;
                killed = true;
            }
            cur[index] = a;
            other[index] = a;
            RecomputeSupremacy(cur, extraHostileWeight: 0f);
            return true;
        }

        public void TagAgentByPlayer(int agentIndex, float durationSeconds = 12f)
        {
            if (agentIndex < 0 || agentIndex >= _count || durationSeconds <= 0f) return;
            var cur = CurrentAgents;
            var other = _readingFromA ? _bufB : _bufA;
            var a = cur[agentIndex];
            if (a.Alive == 0) return;
            a.PlayerTagTimer = Math.Max(a.PlayerTagTimer, durationSeconds);
            cur[agentIndex] = a;
            other[agentIndex] = a;
        }

        public bool WasRecentlyTaggedByPlayer(int agentIndex)
        {
            if (agentIndex < 0 || agentIndex >= _count) return false;
            return CurrentAgents[agentIndex].PlayerTagTimer > 0f;
        }

        public int HealAllAllies(float fractionOfMaxHp)
        {
            if (fractionOfMaxHp <= 0f) return 0;
            var cur = CurrentAgents;
            var other = _readingFromA ? _bufB : _bufA;
            int healedCount = 0;
            for (int i = 0; i < _count; i++)
            {
                var a = cur[i];
                if (a.Alive == 0 || a.Faction != SpaceFleetFaction.AlliedAnu) continue;
                float add = a.MaxHealth * fractionOfMaxHp;
                a.Health = Math.Min(a.MaxHealth, a.Health + add);
                cur[i] = a;
                other[i] = a;
                healedCount++;
            }
            return healedCount;
        }

        public void PullHostilesToward(CosmicVec3 center, float radiusMeters, float pullMeters)
        {
            float radSq = radiusMeters * radiusMeters;
            var cur = CurrentAgents;
            var other = _readingFromA ? _bufB : _bufA;
            for (int i = 0; i < _count; i++)
            {
                var a = cur[i];
                if (a.Alive == 0 || a.Faction != SpaceFleetFaction.HostileArchon) continue;
                CosmicVec3 toCenter = Sub(center, a.Position);
                float dSq = toCenter.SqrMagnitude;
                if (dSq > 16f && dSq <= radSq)
                {
                    float d = (float)Math.Sqrt(dSq);
                    float step = Math.Min(pullMeters, d - 4f);
                    if (step > 0f)
                    {
                        a.Position = Add(a.Position, Scale(toCenter, step / d));
                        cur[i] = a;
                        other[i] = a;
                    }
                }
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _count; i++)
            {
                _bufA[i].PlayerTagTimer = 0f;
                _bufB[i].PlayerTagTimer = 0f;
                _bufA[i].PendingSkillId = string.Empty;
                _bufB[i].PendingSkillId = string.Empty;
                _bufA[i].PendingSkillTimer = 0f;
                _bufB[i].PendingSkillTimer = 0f;
                _bufA[i].PendingTargetIndex = -1;
                _bufB[i].PendingTargetIndex = -1;
                _skillCycleIndices[i] = 0;
            }
            _count = 0;
            _shotCount = 0;
            _lastStepSkillEvents.Clear();
            _frameCounter = 0;
            _alliedStoryDamageCapMult = 1f;
            _alliedSkillDamageBuffMult = 1f;
            PauseCombatForIntro = false;
            HostilesPrioritizeMothership = false;
            MothershipHullRadiusMeters = 0f;
            ClearDynamicObjectiveAnchor();
            RealMothershipPos = CosmicVec3.Zero;
            RealMothershipCollisionRadius = 0f;
            PreventHostileKillsDuringIntro = false;
            AliveAlliedCount = 0;
            AliveHostileCount = 0;
            OrbitalSupremacyRatio = 1f;
        }

        public static void GetClassDefaults(
            SpaceFleetShipClass cls,
            out float hp,
            out float speed,
            out float turnDegPerSec,
            out float range,
            out float dmg,
            out float interval)
        {
            switch (cls)
            {
                case SpaceFleetShipClass.Frigate:
                    hp = 1650f; speed = 40f; turnDegPerSec = 32f; range = 950f; dmg = 26f; interval = 0.90f;
                    break;
                case SpaceFleetShipClass.SiegeCruiser:
                    hp = 4500f; speed = 26f; turnDegPerSec = 16f; range = 1450f; dmg = 75f; interval = 1.95f;
                    break;
                default:
                    hp = 460f; speed = 66f; turnDegPerSec = 68f; range = 680f; dmg = 11f; interval = 0.48f;
                    break;
            }
        }

        public static float ClassSupremacyWeight(SpaceFleetShipClass cls)
        {
            switch (cls)
            {
                case SpaceFleetShipClass.SiegeCruiser: return 8f;
                case SpaceFleetShipClass.Frigate: return 3f;
                default: return 1f;
            }
        }

        public int RegisterAgent(
            SpaceFleetFaction faction,
            SpaceFleetShipClass shipClass,
            CosmicVec3 position,
            CosmicVec3 forward)
        {
            return RegisterCustomAgent(faction, shipClass, position, forward, 1f, 1f, 1f, 1f, 0);
        }

        public int RegisterCustomAgent(
            SpaceFleetFaction faction,
            SpaceFleetShipClass shipClass,
            CosmicVec3 position,
            CosmicVec3 forward,
            float hpScale,
            float dmgScale,
            float speedScale,
            float rangeScale,
            int tagId = 0)
        {
            return RegisterCustomAgent(faction, shipClass, position, forward, hpScale, dmgScale, speedScale, rangeScale, tagId, out _);
        }

        public int RegisterCustomAgent(
            SpaceFleetFaction faction,
            SpaceFleetShipClass shipClass,
            CosmicVec3 position,
            CosmicVec3 forward,
            float hpScale,
            float dmgScale,
            float speedScale,
            float rangeScale,
            int tagId,
            out bool recycled)
        {
            recycled = false;
            int idx;
            if (_count < _bufA.Length)
            {
                idx = _count++;
            }
            else
            {
                idx = FindRecyclableDeadSlot(CurrentAgents);
                if (idx < 0) return -1;
                recycled = true;
                ClearStaleReferencesToSlot(idx);
            }

            GetClassDefaults(shipClass, out float hp, out float speed, out float turnDeg, out float range, out float dmg, out float interval);
            hp *= Math.Max(0.25f, hpScale);
            dmg *= Math.Max(0.25f, dmgScale);
            speed *= Math.Max(0.35f, speedScale);
            range *= Math.Max(0.50f, rangeScale);
            if (faction == SpaceFleetFaction.HostileArchon)
            {
                // DS-224: inimigos mais lentos (fáceis de acompanhar na mira) e com mais vida (combate com peso)
                hp *= HostileHullMultiplier;
                speed *= HostileSpeedMultiplier;
                turnDeg *= HostileTurnRateMultiplier;
            }

            CosmicVec3 fwd = forward.SqrMagnitude > 0.0001f ? forward.Normalized : CosmicVec3.Forward;
            uint salt = recycled ? (_frameCounter * 16777619u + 0x9E3779B9u) : 0u;
            uint seed = (uint)((idx + 1) * 747796405u + 2891336453u) ^ salt;
            if (seed == 0u) seed = 1u;
            float initialCd = interval * (0.2f + NextFloat01(ref seed) * 0.8f);

            var agent = new SpaceFleetAgent
            {
                Position = position,
                Forward = fwd,
                Velocity = Scale(fwd, speed * 0.6f),
                Health = hp,
                MaxHealth = hp,
                CruiseSpeed = speed,
                TurnSpeedRad = turnDeg * (float)(Math.PI / 180.0),
                WeaponRange = range,
                WeaponDamage = dmg,
                FireInterval = interval,
                FireCooldown = initialCd,
                AssignedTargetIndex = -1,
                RngState = seed,
                Faction = faction,
                ShipClass = shipClass,
                TagId = tagId,
                SpecialSkillCooldown = 4f + NextFloat01(ref seed) * 6f,
                PendingSkillId = string.Empty,
                PendingSkillTimer = 0f,
                PendingTargetIndex = -1,
                AiState = SpaceFlightAiManeuverState.ApproachStraight,
                AiStateTimer = 0f,
                AiTurnSign = (sbyte)((idx & 1) == 0 ? 1 : -1),
                Alive = 1,
                LastAttackerIndex = -1,
                LastAttackerTimer = 0f,
                PlayerTagTimer = 0f
            };

            _skillCycleIndices[idx] = 0;
            _bufA[idx] = agent;
            _bufB[idx] = agent;
            RecomputeSupremacy(CurrentAgents, extraHostileWeight: 0f);
            return idx;
        }

        private int FindRecyclableDeadSlot(SpaceFleetAgent[] cur)
        {
            for (int i = 0; i < _count; i++)
            {
                if (cur[i].Alive == 0
                    && cur[i].TagId != TagBossShip
                    && cur[i].TagId != TagPlayerHangarShip)
                {
                    return i;
                }
            }
            return -1;
        }

        private void ClearStaleReferencesToSlot(int slotIndex)
        {
            for (int i = 0; i < _count; i++)
            {
                if (i == slotIndex) continue;
                if (_bufA[i].AssignedTargetIndex == slotIndex) _bufA[i].AssignedTargetIndex = -1;
                if (_bufA[i].LastAttackerIndex == slotIndex)
                {
                    _bufA[i].LastAttackerIndex = -1;
                    _bufA[i].LastAttackerTimer = 0f;
                }
                if (_bufA[i].PendingTargetIndex == slotIndex)
                {
                    _bufA[i].PendingTargetIndex = -1;
                    _bufA[i].PendingSkillTimer = 0f;
                    _bufA[i].PendingSkillId = string.Empty;
                }
                if (_bufB[i].AssignedTargetIndex == slotIndex) _bufB[i].AssignedTargetIndex = -1;
                if (_bufB[i].LastAttackerIndex == slotIndex)
                {
                    _bufB[i].LastAttackerIndex = -1;
                    _bufB[i].LastAttackerTimer = 0f;
                }
                if (_bufB[i].PendingTargetIndex == slotIndex)
                {
                    _bufB[i].PendingTargetIndex = -1;
                    _bufB[i].PendingSkillTimer = 0f;
                    _bufB[i].PendingSkillId = string.Empty;
                }
            }
        }

        public void ReviveAllAround(CosmicVec3 mothershipPos, float alliedRadius = 90f, float hostileRadius = 560f)
        {
            var cur = CurrentAgents;
            var other = _readingFromA ? _bufB : _bufA;
            _lastStepSkillEvents.Clear();
            int alliedIdx = 0;
            int hostileIdx = 0;
            for (int i = 0; i < _count; i++)
            {
                var a = cur[i];
                uint reviveSeed = a.RngState != 0u ? a.RngState : (uint)(i + 1) * 747796405u;
                a.Alive = 1;
                a.Health = a.MaxHealth;
                a.AssignedTargetIndex = -1;
                a.FireCooldown = 0f;
                a.SpecialSkillCooldown = 4f + NextFloat01(ref reviveSeed) * 6f;
                a.PendingSkillId = string.Empty;
                a.PendingSkillTimer = 0f;
                a.PendingTargetIndex = -1;
                a.RngState = reviveSeed;
                _skillCycleIndices[i] = 0;
                a.AiState = SpaceFlightAiManeuverState.ApproachStraight;
                a.AiStateTimer = 0f;
                a.LastAttackerIndex = -1;
                a.LastAttackerTimer = 0f;
                a.PlayerTagTimer = 0f;

                if (a.Faction == SpaceFleetFaction.AlliedAnu)
                {
                    float ang = alliedIdx * 0.85f;
                    float rad = alliedRadius + (alliedIdx % 3) * 28f;
                    float elev = ((alliedIdx % 3) - 1) * 18f;
                    a.Position = new CosmicVec3(
                        mothershipPos.X + (float)Math.Cos(ang) * rad,
                        mothershipPos.Y + elev,
                        mothershipPos.Z + (float)Math.Sin(ang) * rad);
                    alliedIdx++;
                }
                else
                {
                    float ang = hostileIdx * 0.78f + 0.4f;
                    float rad = hostileRadius + (hostileIdx % 3) * 75f;
                    float elev = ((hostileIdx % 3) - 1) * 34f;
                    a.Position = new CosmicVec3(
                        mothershipPos.X + (float)Math.Cos(ang) * rad,
                        mothershipPos.Y + elev,
                        mothershipPos.Z + (float)Math.Sin(ang) * rad);
                    hostileIdx++;
                }
                cur[i] = a;
                other[i] = a;
            }
            RecomputeSupremacy(cur, extraHostileWeight: 0f);
        }

        /// <summary>
        /// Executa 1 passo Zero-GC da simulação de frotas (double-buffer, 3 anéis LOD, Boids, Keep-Out, ordens F1/F2/F3).
        /// Retorna a quantidade de disparos gerados neste passo (acessíveis via GetShotEvent).
        /// </summary>
        public int Step(
            float dt,
            CosmicVec3 mothershipPos,
            CosmicVec3 nearestPlanetCenter,
            float planetKeepOutRadius,
            bool hasPlayerLockedTarget,
            CosmicVec3 playerLockedTargetPos,
            float extraHostileSupremacyWeight = 0f)
        {
            _shotCount = 0;
            _lastStepSkillEvents.Clear();
            if (_count <= 0 || !(dt > 0f))
            {
                RecomputeSupremacy(CurrentAgents, extraHostileSupremacyWeight);
                return 0;
            }

            float safeDt = dt > 0.05f ? 0.05f : dt;
            _frameCounter++;

            var readBuf = _readingFromA ? _bufA : _bufB;
            var writeBuf = _readingFromA ? _bufB : _bufA;

            const float nearSq = NearLodRadiusMeters * NearLodRadiusMeters;
            const float midSq = MidLodRadiusMeters * MidLodRadiusMeters;
            const float leashSq = MothershipLeashSq;

            for (int i = 0; i < _count; i++)
            {
                SpaceFleetAgent self = readBuf[i];
                if (self.Alive == 0)
                {
                    writeBuf[i] = self;
                    continue;
                }

                uint rng = self.RngState ^ (_frameCounter * 2654435761u);
                if (rng == 0u) rng = 1u;

                float distToPlayerSq = DistSq(self.Position, mothershipPos);
                bool isNear = distToPlayerSq <= nearSq;
                bool isMid = !isNear && distToPlayerSq <= midSq;
                bool runHeavy = isNear
                    || (isMid && ((_frameCounter + (uint)i) & 3u) == 0u)
                    || (((_frameCounter + (uint)i) & 15u) == 0u);

                self.FireCooldown -= safeDt;
                if (self.LastAttackerTimer > 0f)
                {
                    self.LastAttackerTimer -= safeDt;
                    if (self.LastAttackerTimer <= 0f)
                    {
                        self.LastAttackerTimer = 0f;
                        self.LastAttackerIndex = -1;
                    }
                }
                if (self.PlayerTagTimer > 0f)
                {
                    self.PlayerTagTimer -= safeDt;
                    if (self.PlayerTagTimer < 0f) self.PlayerTagTimer = 0f;
                }

                bool hasLiveAttacker = self.LastAttackerTimer > 0f
                    && self.LastAttackerIndex >= 0
                    && self.LastAttackerIndex < _count
                    && self.LastAttackerIndex != i
                    && readBuf[self.LastAttackerIndex].Alive == 1
                    && readBuf[self.LastAttackerIndex].Faction != self.Faction;
                if (!hasLiveAttacker && self.LastAttackerIndex >= 0)
                {
                    self.LastAttackerIndex = -1;
                    self.LastAttackerTimer = 0f;
                }

                // 1. Seleção de alvo por ordem tática (com retaliação imediata ao último atacante vivo)
                CosmicVec3 objectivePos = HasDynamicObjectiveAnchor ? DynamicObjectiveAnchorPos : mothershipPos;
                float objectiveRadius = HasDynamicObjectiveAnchor
                    ? Math.Max(0f, DynamicObjectiveAnchorRadiusMeters)
                    : MothershipHullRadiusMeters;
                float distToObjectiveSq = DistSq(self.Position, objectivePos);

                CosmicVec3 goalPos = objectivePos;
                bool hasCombatTarget = false;
                CosmicVec3 combatTargetPos = CosmicVec3.Zero;
                int victimCode = -1;

                if (self.Faction == SpaceFleetFaction.AlliedAnu
                    && CurrentOrder == SpaceFleetTacticalOrder.FocusTarget_F1
                    && hasPlayerLockedTarget)
                {
                    hasCombatTarget = true;
                    combatTargetPos = playerLockedTargetPos;
                    goalPos = playerLockedTargetPos;
                    victimCode = VictimLockedEnemyCode;
                }
                else
                {
                    if (hasLiveAttacker)
                    {
                        self.AssignedTargetIndex = self.LastAttackerIndex;
                    }
                    else if (runHeavy
                             || self.AssignedTargetIndex < 0
                             || self.AssignedTargetIndex >= _count
                             || readBuf[self.AssignedTargetIndex].Alive == 0
                             || readBuf[self.AssignedTargetIndex].Faction == self.Faction)
                    {
                        self.AssignedTargetIndex = FindBestOpponent(readBuf, i, in self, objectivePos);
                    }

                    bool attackMothershipNow = HostilesPrioritizeMothership
                        && !hasLiveAttacker
                        && self.Faction == SpaceFleetFaction.HostileArchon
                        && distToObjectiveSq <= leashSq
                        && (self.ShipClass != SpaceFleetShipClass.Interceptor || (i % 4) != 0 || self.AssignedTargetIndex < 0);

                    if (attackMothershipNow)
                    {
                        hasCombatTarget = true;
                        combatTargetPos = objectivePos;
                        goalPos = objectivePos;
                        victimCode = VictimPlayerMothershipCode;
                    }
                    else if (self.AssignedTargetIndex >= 0)
                    {
                        SpaceFleetAgent foe = readBuf[self.AssignedTargetIndex];
                        if (foe.Alive == 1)
                        {
                            hasCombatTarget = true;
                            combatTargetPos = foe.Position;
                            goalPos = foe.Position;
                            victimCode = self.AssignedTargetIndex;
                        }
                    }
                    else if (self.Faction == SpaceFleetFaction.HostileArchon && distToObjectiveSq <= leashSq)
                    {
                        hasCombatTarget = true;
                        combatTargetPos = objectivePos;
                        goalPos = objectivePos;
                        victimCode = VictimPlayerMothershipCode;
                    }
                    else if (self.Faction == SpaceFleetFaction.AlliedAnu)
                    {
                        // Sem inimigos de frota próximos: mantém formação circular ao redor da Nave-Mãe / âncora protegida
                        float formAng = _frameCounter * 0.008f + i * 0.95f;
                        float escRad = Math.Max(115f, objectiveRadius + 60f);
                        goalPos = new CosmicVec3(
                            objectivePos.X + (float)Math.Cos(formAng) * escRad,
                            objectivePos.Y + ((i % 3) - 1) * 22f,
                            objectivePos.Z + (float)Math.Sin(formAng) * escRad);
                    }
                }

                // Ordem [F2] Cúpula de Escolta: aliados mantêm perímetro ao redor da Nave-Mãe / âncora sem abandonar alvos dentro da zona de escolta
                if (self.Faction == SpaceFleetFaction.AlliedAnu && CurrentOrder == SpaceFleetTacticalOrder.EscortDome_F2)
                {
                    float minEscort = Math.Max(EscortDomeRadiusMeters, objectiveRadius + 210f);
                    float maxEngageRadius = minEscort * 1.45f;
                    bool targetOutsideTether = hasCombatTarget && DistSq(combatTargetPos, objectivePos) > maxEngageRadius * maxEngageRadius;
                    if ((!hasCombatTarget || targetOutsideTether) && distToObjectiveSq > minEscort * minEscort)
                        goalPos = objectivePos;
                }

                // 2. IA Multi-Estado de Dogfight (ApproachStraight -> WideCurveTurn -> OccasionalOrbitEvade; sem órbita infinita!)
                CosmicVec3 toGoal = Sub(goalPos, self.Position);
                float distToGoal = toGoal.Magnitude;
                CosmicVec3 toGoalDir = distToGoal > 0.1f ? Scale(toGoal, 1f / distToGoal) : self.Forward;
                CosmicVec3 desiredDir = toGoalDir;

                if (self.AiTurnSign == 0) self.AiTurnSign = (sbyte)((i & 1) == 0 ? 1 : -1);

                if (hasCombatTarget)
                {
                    self.AiStateTimer -= safeDt;
                    CosmicVec3 lateral = Cross(toGoalDir, new CosmicVec3(0f, 1f, 0f));
                    lateral = lateral.SqrMagnitude > 0.0001f ? lateral.Normalized : new CosmicVec3(1f, 0f, 0f);
                    float sign = self.AiTurnSign;
                    bool targetingMothership = victimCode == VictimPlayerMothershipCode && objectiveRadius > 1f;
                    float breakOff = self.Faction == SpaceFleetFaction.HostileArchon ? BreakOffRadiusMeters * 1.15f : BreakOffRadiusMeters;
                    float effectiveReengage = WideTurnReengageDistanceMeters;
                    if (targetingMothership)
                    {
                        if (objectiveRadius > SafeSmallObjectiveRadiusMeters)
                        {
                            breakOff = Math.Max(breakOff, objectiveRadius + 85f);
                            effectiveReengage = Math.Max(effectiveReengage, objectiveRadius + 220f);
                        }
                        else
                        {
                            breakOff = Math.Max(breakOff, objectiveRadius + 25f);
                            effectiveReengage = Math.Max(effectiveReengage, objectiveRadius + 80f);
                        }
                    }

                    // Passou pelo alvo: está perto e o alvo ficou para trás do nariz da nave
                    if (self.AiState == SpaceFlightAiManeuverState.ApproachStraight) self.AiStateTimer += 2f * safeDt; // conta o tempo da corrida (timer decresce 1x acima)
                    float approachElapsed = self.AiState == SpaceFlightAiManeuverState.ApproachStraight ? self.AiStateTimer : 0f;
                    // Passou pelo alvo só vale depois de 1,5 s de corrida (evita reentrar na curva logo ao voltar ainda de costas)
                    bool passedTarget = approachElapsed > 1.5f && distToGoal < breakOff * 2.4f && Dot(self.Forward, toGoalDir) < -0.10f;

                    if (self.AiState == SpaceFlightAiManeuverState.ApproachStraight)
                    {
                        // Corrida de ataque RETA contra o alvo (sem abortar por tempo enquanto ainda está longe)
                        desiredDir = toGoalDir;
                        if (distToGoal < breakOff || passedTarget)
                        {
                            if (NextFloat01(ref rng) < 0.35f) self.AiTurnSign = (sbyte)(-self.AiTurnSign);
                            self.AiState = SpaceFlightAiManeuverState.WideCurveTurn;
                            self.AiStateTimer = WideTurnMaxSeconds;
                        }
                    }
                    else
                    {
                        // Curva ampla de passagem/retorno: afasta-se em arco largo e volta a encarar o alvo de frente.
                        // (OccasionalOrbitEvade foi convertido no mesmo arco amplo — nunca gira colado em órbita.)
                        float elapsed = WideTurnMaxSeconds - self.AiStateTimer;
                        float outward = elapsed < 2.4f ? 0.50f : 0.22f; // sempre abre distância em arco largo (espiral de saída), nunca órbita fechada
                        CosmicVec3 wideDir = Add(
                            Add(Scale(toGoalDir, -outward), Scale(lateral, sign * 0.86f)),
                            new CosmicVec3(0f, 0.10f * sign, 0f));
                        desiredDir = wideDir.SqrMagnitude > 0.0001f ? wideDir.Normalized : lateral;

                        bool farEnough = distToGoal >= effectiveReengage && elapsed >= 2.6f;
                        // Já está longe e de frente para o alvo: inicia a nova corrida reta
                        bool facingBack = distToGoal >= breakOff * 2.2f && Dot(self.Forward, toGoalDir) > 0.80f && elapsed >= 2.6f;
                        // Só reinicia a corrida quando está realmente longe; se o tempo máximo acabar ainda perto, estende a curva ampla
                        if (self.AiStateTimer <= 0f && distToGoal < effectiveReengage * 0.8f)
                            self.AiStateTimer = 2.5f;
                        if (farEnough || facingBack || (self.AiStateTimer <= 0f && distToGoal >= breakOff * 1.8f))
                        {
                            self.AiState = SpaceFlightAiManeuverState.ApproachStraight;
                            self.AiStateTimer = 0f;
                        }
                    }
                }

                // 3. Separação Boids (anéis próximo/médio) + Evasão Keep-Out do planeta mais próximo
                if (runHeavy && (isNear || isMid))
                {
                    CosmicVec3 sep = ComputeSeparation(readBuf, i, self.Position);
                    CosmicVec3 combined = Add(desiredDir, Scale(sep, 1.35f));
                    if (combined.SqrMagnitude > 0.0001f) desiredDir = combined.Normalized;
                }

                // Keep-out da fuselagem da Nave-Mãe (ou raio leve <= 28m quando âncora não é o casco estático de 175m)
                if (objectiveRadius > 1f)
                {
                    CosmicVec3 fromMs = Sub(self.Position, objectivePos);
                    float msDist = fromMs.Magnitude;
                    bool largeHull = objectiveRadius > SafeSmallObjectiveRadiusMeters;
                    float msKeepOut = objectiveRadius + (largeHull ? 38f : 8f);
                    float msBuffer = largeHull ? 72f : 20f;
                    if (msDist < msKeepOut + msBuffer && msDist > 0.1f)
                    {
                        float push = Clamp01(1f - (msDist - msKeepOut) / msBuffer);
                        CosmicVec3 outDir = Scale(fromMs, 1f / msDist);
                        desiredDir = LerpNormalized(desiredDir, outDir, push * 0.96f);
                    }
                }

                // Desvio suave da Nave-Mãe Planetária real mesmo quando mothershipPos acompanha o jogador/objetivo
                if (RealMothershipCollisionRadius > 1f)
                {
                    CosmicVec3 fromRealMs = Sub(self.Position, RealMothershipPos);
                    float realMsDist = fromRealMs.Magnitude;
                    float realKeepOut = RealMothershipCollisionRadius + 8f;
                    float realSteerOuter = RealMothershipCollisionRadius + 55f;
                    float realSpan = realSteerOuter - realKeepOut;
                    if (realMsDist < realSteerOuter && realMsDist > 0.1f)
                    {
                        float push = Clamp01((realSteerOuter - realMsDist) / realSpan);
                        CosmicVec3 outDir = Scale(fromRealMs, 1f / realMsDist);
                        desiredDir = LerpNormalized(desiredDir, outDir, push * 0.96f);
                    }
                    else if (realMsDist <= 0.1f)
                    {
                        desiredDir = self.Forward.SqrMagnitude > 0.0001f ? self.Forward.Normalized : new CosmicVec3(0f, 1f, 0f);
                    }
                }

                if (planetKeepOutRadius > 1f)
                {
                    CosmicVec3 fromPlanet = Sub(self.Position, nearestPlanetCenter);
                    float planetDist = fromPlanet.Magnitude;
                    float buffer = 140f;
                    if (planetDist < planetKeepOutRadius + buffer && planetDist > 0.1f)
                    {
                        float push = Clamp01(1f - (planetDist - planetKeepOutRadius) / buffer);
                        CosmicVec3 outDir = Scale(fromPlanet, 1f / planetDist);
                        desiredDir = LerpNormalized(desiredDir, outDir, push * 0.92f);
                    }
                }

                // 4. Integração esférica suave de orientação (trata vetores antiparalelos 180° sem travar) e posição
                self.Forward = RotateTowardsUnit(self.Forward, desiredDir, self.TurnSpeedRad * safeDt);
                self.Velocity = Scale(self.Forward, self.CruiseSpeed);
                self.Position = Add(self.Position, Scale(self.Velocity, safeDt));

                // Colisão sólida de casco da Nave-Mãe (ou âncora dinâmica ativa; raio pequeno estático <= 28m evita parede invisível)
                if (objectiveRadius >= 100f || (HasDynamicObjectiveAnchor && objectiveRadius > 1f))
                {
                    ApplyMothershipHardClamp(
                        ref self.Position,
                        ref self.Forward,
                        ref self.Velocity,
                        self.CruiseSpeed,
                        objectivePos,
                        objectiveRadius + (objectiveRadius >= 100f ? 8f : 4f));
                }
                if (RealMothershipCollisionRadius > 1f)
                {
                    ApplyMothershipHardClamp(
                        ref self.Position,
                        ref self.Forward,
                        ref self.Velocity,
                        self.CruiseSpeed,
                        RealMothershipPos,
                        RealMothershipCollisionRadius + 8f);
                }

                // 5. Disparo hitscan em cone de tiro por classe (torretas/costados) com dispersão sutil (pausado durante a introdução cinemática se solicitado)
                if (!PauseCombatForIntro && hasCombatTarget && self.FireCooldown <= 0f && _shotCount < _shots.Length)
                {
                    CosmicVec3 toVictim = Sub(combatTargetPos, self.Position);
                    float victimDist = toVictim.Magnitude;
                    float surfaceDist = (victimCode == VictimPlayerMothershipCode && objectiveRadius > 1f)
                        ? Math.Max(10f, victimDist - objectiveRadius * 0.65f)
                        : victimDist;
                    if (surfaceDist <= self.WeaponRange && victimDist > 5f)
                    {
                        CosmicVec3 dirToVictim = Scale(toVictim, 1f / victimDist);
                        float cosAng = Dot(self.Forward, dirToVictim);
                        if (cosAng >= GetFireConeMinCos(self.ShipClass))
                        {
                            self.FireCooldown = self.FireInterval * (0.88f + NextFloat01(ref rng) * 0.27f);
                            CosmicVec3 jitter = new CosmicVec3(
                                (NextFloat01(ref rng) - 0.5f) * 5f,
                                (NextFloat01(ref rng) - 0.5f) * 5f,
                                (NextFloat01(ref rng) - 0.5f) * 5f);

                            CosmicVec3 hitPoint = combatTargetPos;
                            if (victimCode == VictimPlayerMothershipCode && objectiveRadius > 1f)
                            {
                                // Impacta visualmente a carcaça/escudo externo da Nave-Mãe ou âncora protegida
                                hitPoint = Sub(combatTargetPos, Scale(dirToVictim, objectiveRadius * 0.68f));
                                jitter = Scale(jitter, objectiveRadius > SafeSmallObjectiveRadiusMeters ? 6.0f : 1.5f);
                            }

                            float effectiveDamage = self.Faction == SpaceFleetFaction.AlliedAnu
                                ? self.WeaponDamage * _alliedStoryDamageCapMult * _alliedSkillDamageBuffMult
                                : self.WeaponDamage;

                            _shots[_shotCount++] = new SpaceFleetShotEvent
                            {
                                Origin = Add(self.Position, Scale(self.Forward, 4.5f)),
                                EndPoint = Add(hitPoint, jitter),
                                VictimAgentIndex = victimCode,
                                AttackerAgentIndex = i,
                                Damage = effectiveDamage,
                                Faction = self.Faction
                            };
                        }
                    }
                }

                // 6. Habilidades especiais da frota hostil (Telegraph -> Release) via EnemyShipSkillCatalog
                if (!PauseCombatForIntro && self.Faction == SpaceFleetFaction.HostileArchon)
                {
                    StepHostileSpecialSkill(readBuf, i, ref self, ref rng, safeDt, hasCombatTarget, victimCode, combatTargetPos, objectivePos);
                }

                self.RngState = rng;
                writeBuf[i] = self;
            }

            _readingFromA = !_readingFromA;
            var latest = CurrentAgents;

            // Aplica dano interno entre agentes de frota (vítimas >= 0) e registra retaliação
            for (int s = 0; s < _shotCount; s++)
            {
                int vIdx = _shots[s].VictimAgentIndex;
                if (vIdx < 0 || vIdx >= _count) continue;
                var victim = latest[vIdx];
                if (victim.Alive == 0) continue;
                int aIdx = _shots[s].AttackerAgentIndex;
                if (aIdx >= 0 && aIdx < _count && aIdx != vIdx
                    && latest[aIdx].Alive == 1
                    && latest[aIdx].Faction != victim.Faction)
                {
                    victim.LastAttackerIndex = aIdx;
                    victim.LastAttackerTimer = RetaliationDurationSeconds;
                }
                victim.Health -= _shots[s].Damage;
                if (PreventHostileKillsDuringIntro)
                {
                    float floorHp = victim.MaxHealth * 0.25f;
                    if (victim.Health < floorHp) victim.Health = floorHp;
                }
                else if (victim.Health <= 0f)
                {
                    victim.Health = 0f;
                    victim.Alive = 0;
                    victim.LastAttackerIndex = -1;
                    victim.LastAttackerTimer = 0f;
                    victim.PendingSkillId = string.Empty;
                    victim.PendingSkillTimer = 0f;
                    victim.PendingTargetIndex = -1;
                }
                latest[vIdx] = victim;
            }

            // Aplica dano interno de habilidades liberadas (Release) entre agentes de frota
            for (int e = 0; e < _lastStepSkillEvents.Count; e++)
            {
                FleetSkillCastEvent ev = _lastStepSkillEvents[e];
                if (ev.Phase != FleetSkillCastPhase.Release || ev.Damage <= 0f) continue;
                int vIdx = ev.TargetIndex;
                if (vIdx < 0 || vIdx >= _count) continue;
                var victim = latest[vIdx];
                if (victim.Alive == 0) continue;
                int aIdx = ev.AgentIndex;
                if (aIdx >= 0 && aIdx < _count && aIdx != vIdx)
                {
                    if (latest[aIdx].Faction == victim.Faction) continue;
                    if (latest[aIdx].Alive == 1)
                    {
                        victim.LastAttackerIndex = aIdx;
                        victim.LastAttackerTimer = RetaliationDurationSeconds;
                    }
                }
                victim.Health -= ev.Damage;
                if (PreventHostileKillsDuringIntro)
                {
                    float floorHp = victim.MaxHealth * 0.25f;
                    if (victim.Health < floorHp) victim.Health = floorHp;
                }
                else if (victim.Health <= 0f)
                {
                    victim.Health = 0f;
                    victim.Alive = 0;
                    victim.LastAttackerIndex = -1;
                    victim.LastAttackerTimer = 0f;
                    victim.PendingSkillId = string.Empty;
                    victim.PendingSkillTimer = 0f;
                    victim.PendingTargetIndex = -1;
                }
                latest[vIdx] = victim;
            }

            RecomputeSupremacy(latest, extraHostileSupremacyWeight);
            return _shotCount;
        }

        private void StepHostileSpecialSkill(
            SpaceFleetAgent[] readBuf,
            int agentIndex,
            ref SpaceFleetAgent self,
            ref uint rng,
            float safeDt,
            bool hasCombatTarget,
            int victimCode,
            CosmicVec3 combatTargetPos,
            CosmicVec3 objectivePos)
        {
            if (!string.IsNullOrEmpty(self.PendingSkillId))
            {
                self.PendingSkillTimer -= safeDt;
                if (self.PendingSkillTimer > 0f)
                    return;

                EnemyShipSkillDef pendingSkill;
                EnemyShipSkillCatalog.TryGetById(self.PendingSkillId, out pendingSkill);

                bool isSelfShieldPulse = pendingSkill != null
                    && pendingSkill.VfxPattern == EnemyShipVfxPattern.ShieldPulse
                    && pendingSkill.DamageMultiplier <= 0.01f;

                int resolvedTargetIdx = -1;
                CosmicVec3 targetPos = self.Position;
                bool hasValidTarget = false;

                if (isSelfShieldPulse)
                {
                    resolvedTargetIdx = agentIndex;
                    targetPos = self.Position;
                    hasValidTarget = true;
                }
                else if (self.PendingTargetIndex == VictimPlayerMothershipCode)
                {
                    float skillRange = pendingSkill != null ? pendingSkill.RangeMeters : 0f;
                    float releaseEffectiveRange = Math.Max(self.WeaponRange * 1.15f, skillRange);
                    float maxReleaseRange = Math.Min(releaseEffectiveRange, MothershipLeashRadiusMeters);
                    if (DistSq(self.Position, objectivePos) <= maxReleaseRange * maxReleaseRange)
                    {
                        resolvedTargetIdx = VictimPlayerMothershipCode;
                        targetPos = objectivePos;
                        hasValidTarget = true;
                    }
                }
                else if (self.PendingTargetIndex >= 0
                         && self.PendingTargetIndex < _count
                         && readBuf[self.PendingTargetIndex].Alive == 1
                         && readBuf[self.PendingTargetIndex].Faction != self.Faction)
                {
                    resolvedTargetIdx = self.PendingTargetIndex;
                    targetPos = readBuf[resolvedTargetIdx].Position;
                    hasValidTarget = true;
                }
                else if (hasCombatTarget)
                {
                    resolvedTargetIdx = victimCode;
                    targetPos = combatTargetPos;
                    hasValidTarget = true;
                }

                if (hasValidTarget)
                {
                    float damage = 0f;
                    float shieldDrain = pendingSkill != null ? Clamp01(pendingSkill.ShieldDrainFraction) : 0f;
                    float radius = pendingSkill != null ? Math.Max(0f, pendingSkill.RadiusMeters) : 0f;
                    EnemyShipVfxPattern pattern = pendingSkill != null ? pendingSkill.VfxPattern : EnemyShipVfxPattern.LineBeam;

                    if (isSelfShieldPulse)
                    {
                        self.Health = Math.Min(self.MaxHealth, self.Health + self.MaxHealth * 0.08f);
                    }
                    else
                    {
                        float dmgMult = pendingSkill != null ? Math.Max(0f, pendingSkill.DamageMultiplier) : 1.0f;
                        damage = Math.Max(0f, self.WeaponDamage * dmgMult);
                    }

                    _lastStepSkillEvents.Add(new FleetSkillCastEvent(
                        agentIndex: agentIndex,
                        targetIndex: resolvedTargetIdx,
                        skillId: self.PendingSkillId,
                        phase: FleetSkillCastPhase.Release,
                        worldX: self.Position.X,
                        worldY: self.Position.Y,
                        worldZ: self.Position.Z,
                        targetX: targetPos.X,
                        targetY: targetPos.Y,
                        targetZ: targetPos.Z,
                        radiusMeters: radius,
                        damage: damage,
                        shieldDrain: shieldDrain,
                        vfxPattern: pattern));

                    float nextCooldown = pendingSkill != null && pendingSkill.CooldownSec > 1f
                        ? pendingSkill.CooldownSec
                        : 7.5f;
                    self.SpecialSkillCooldown = nextCooldown * (0.90f + NextFloat01(ref rng) * 0.20f);
                }
                else
                {
                    self.SpecialSkillCooldown = 2.0f;
                }

                self.PendingSkillId = string.Empty;
                self.PendingSkillTimer = 0f;
                self.PendingTargetIndex = -1;
                return;
            }

            self.SpecialSkillCooldown -= safeDt;
            if (self.SpecialSkillCooldown > 0f)
                return;

            if (!hasCombatTarget)
            {
                self.SpecialSkillCooldown = 0.5f;
                return;
            }

            float distToTarget = (float)Math.Sqrt(DistSq(self.Position, combatTargetPos));
            bool isBoss = self.TagId == TagBossShip;
            string classKey = GetShipClassSkillKey(self.ShipClass);
            int cycleIdx = _skillCycleIndices[agentIndex];
            EnemyShipSkillDef skill = EnemyShipSkillCatalog.SelectNextSkill(classKey, cycleIdx, distToTarget, isBoss);
            if (skill == null || string.IsNullOrEmpty(skill.SkillId))
            {
                self.SpecialSkillCooldown = 2.0f;
                return;
            }

            float effectiveRange = Math.Max(self.WeaponRange * 1.15f, skill.RangeMeters);
            if (distToTarget > effectiveRange)
            {
                self.SpecialSkillCooldown = 0.5f;
                return;
            }

            float windup = skill.TelegraphSec > 0f
                ? Math.Max(1.2f, Math.Min(2.2f, skill.TelegraphSec))
                : 1.5f;
            self.PendingSkillId = skill.SkillId;
            self.PendingSkillTimer = windup;
            self.PendingTargetIndex = victimCode;
            _skillCycleIndices[agentIndex] = cycleIdx + 1;

            _lastStepSkillEvents.Add(new FleetSkillCastEvent(
                agentIndex: agentIndex,
                targetIndex: victimCode,
                skillId: skill.SkillId,
                phase: FleetSkillCastPhase.Telegraph,
                worldX: self.Position.X,
                worldY: self.Position.Y,
                worldZ: self.Position.Z,
                targetX: combatTargetPos.X,
                targetY: combatTargetPos.Y,
                targetZ: combatTargetPos.Z,
                radiusMeters: Math.Max(0f, skill.RadiusMeters),
                damage: 0f,
                shieldDrain: 0f,
                vfxPattern: skill.VfxPattern));
        }

        private static string GetShipClassSkillKey(SpaceFleetShipClass shipClass)
        {
            switch (shipClass)
            {
                case SpaceFleetShipClass.SiegeCruiser: return "SiegeCruiser";
                case SpaceFleetShipClass.Frigate: return "Frigate";
                default: return "Interceptor";
            }
        }

        private void RecomputeSupremacy(SpaceFleetAgent[] agents, float extraHostileWeight)
        {
            float alliedWeight = MothershipSupremacyWeight;
            float hostileWeight = Math.Max(0f, extraHostileWeight);
            int aliveA = 0;
            int aliveH = 0;

            for (int i = 0; i < _count; i++)
            {
                if (agents[i].Alive == 0) continue;
                float w = ClassSupremacyWeight(agents[i].ShipClass);
                if (agents[i].Faction == SpaceFleetFaction.AlliedAnu)
                {
                    alliedWeight += w;
                    aliveA++;
                }
                else
                {
                    hostileWeight += w;
                    aliveH++;
                }
            }

            AliveAlliedCount = aliveA;
            AliveHostileCount = aliveH;
            float total = alliedWeight + hostileWeight;
            OrbitalSupremacyRatio = total > 0.01f ? (alliedWeight / total) : 1f;
        }

        private int FindBestOpponent(SpaceFleetAgent[] readBuf, int selfIdx, in SpaceFleetAgent self, CosmicVec3 mothershipPos)
        {
            int bestIdx = -1;
            float bestScoreSq = float.MaxValue;
            CosmicVec3 anchor = (self.Faction == SpaceFleetFaction.AlliedAnu && CurrentOrder == SpaceFleetTacticalOrder.EscortDome_F2)
                ? mothershipPos
                : self.Position;

            for (int i = 0; i < _count; i++)
            {
                if (i == selfIdx) continue;
                var other = readBuf[i];
                if (other.Alive == 0 || other.Faction == self.Faction) continue;
                float dSq = DistSq(anchor, other.Position);
                if (dSq < bestScoreSq)
                {
                    bestScoreSq = dSq;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private CosmicVec3 ComputeSeparation(SpaceFleetAgent[] readBuf, int selfIdx, CosmicVec3 myPos)
        {
            const float sepSq = SeparationRadiusMeters * SeparationRadiusMeters;
            float rx = 0f, ry = 0f, rz = 0f;
            int neighbors = 0;

            for (int i = 0; i < _count && neighbors < 8; i++)
            {
                if (i == selfIdx || readBuf[i].Alive == 0) continue;
                float dx = myPos.X - readBuf[i].Position.X;
                float dy = myPos.Y - readBuf[i].Position.Y;
                float dz = myPos.Z - readBuf[i].Position.Z;
                float dSq = dx * dx + dy * dy + dz * dz;
                if (dSq < sepSq && dSq > 0.01f)
                {
                    float invD = 1f / (float)Math.Sqrt(dSq);
                    rx += dx * invD;
                    ry += dy * invD;
                    rz += dz * invD;
                    neighbors++;
                }
            }

            if (neighbors == 0) return CosmicVec3.Zero;
            float invN = 1f / neighbors;
            return new CosmicVec3(rx * invN, ry * invN, rz * invN);
        }

        private static void ApplyMothershipHardClamp(
            ref CosmicVec3 position,
            ref CosmicVec3 forward,
            ref CosmicVec3 velocity,
            float cruiseSpeed,
            CosmicVec3 center,
            float minRadius)
        {
            CosmicVec3 fromCenter = Sub(position, center);
            float distSq = fromCenter.SqrMagnitude;
            if (distSq >= minRadius * minRadius) return;

            CosmicVec3 outDir;
            if (distSq > 0.0001f)
            {
                float invDist = 1f / (float)Math.Sqrt(distSq);
                outDir = Scale(fromCenter, invDist);
            }
            else
            {
                outDir = forward.SqrMagnitude > 0.0001f ? forward.Normalized : new CosmicVec3(1f, 0f, 0f);
            }

            position = Add(center, Scale(outDir, minRadius));

            float vn = Dot(velocity, outDir);
            if (vn < 0f)
            {
                float speed = velocity.Magnitude;
                CosmicVec3 tangent = Sub(velocity, Scale(outDir, vn));
                if (tangent.SqrMagnitude < 0.0001f)
                {
                    CosmicVec3 ortho = Cross(outDir, new CosmicVec3(0f, 1f, 0f));
                    if (ortho.SqrMagnitude < 0.0001f)
                        ortho = Cross(outDir, new CosmicVec3(1f, 0f, 0f));
                    tangent = ortho;
                }
                CosmicVec3 deflected = Add(tangent.Normalized, Scale(outDir, 0.20f)).Normalized;
                float targetSpeed = speed > 0.01f ? speed : cruiseSpeed;
                velocity = Scale(deflected, targetSpeed);
                forward = deflected;
            }
        }

        private static CosmicVec3 Add(CosmicVec3 a, CosmicVec3 b) => new CosmicVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        private static CosmicVec3 Sub(CosmicVec3 a, CosmicVec3 b) => new CosmicVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        private static CosmicVec3 Scale(CosmicVec3 a, float s) => new CosmicVec3(a.X * s, a.Y * s, a.Z * s);
        private static float Dot(CosmicVec3 a, CosmicVec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        private static float DistSq(CosmicVec3 a, CosmicVec3 b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        private static CosmicVec3 Cross(CosmicVec3 a, CosmicVec3 b) => new CosmicVec3(
            a.Y * b.Z - a.Z * b.Y,
            a.Z * b.X - a.X * b.Z,
            a.X * b.Y - a.Y * b.X);

        private static CosmicVec3 LerpNormalized(CosmicVec3 a, CosmicVec3 b, float t)
        {
            CosmicVec3 r = new CosmicVec3(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t);
            return r.SqrMagnitude > 0.00001f ? r.Normalized : (a.SqrMagnitude > 0.00001f ? a.Normalized : CosmicVec3.Forward);
        }

        private static CosmicVec3 RotateTowardsUnit(CosmicVec3 from, CosmicVec3 to, float maxRadians)
        {
            CosmicVec3 a = from.SqrMagnitude > 0.00001f ? from.Normalized : CosmicVec3.Forward;
            CosmicVec3 b = to.SqrMagnitude > 0.00001f ? to.Normalized : a;
            if (maxRadians <= 0f) return a;

            float dot = Dot(a, b);
            if (dot > 0.9999f) return b;
            if (dot < -0.9999f)
            {
                // Antiparalelo (180°): gira ao redor de eixo ortogonal limpo para nunca travar em linha reta
                CosmicVec3 ortho = Cross(a, new CosmicVec3(0f, 1f, 0f));
                if (ortho.SqrMagnitude < 0.0001f)
                    ortho = Cross(a, new CosmicVec3(1f, 0f, 0f));
                ortho = ortho.Normalized;
                float step = Math.Min(maxRadians, (float)Math.PI);
                return Add(Scale(a, (float)Math.Cos(step)), Scale(ortho, (float)Math.Sin(step))).Normalized;
            }

            float angle = (float)Math.Acos(dot < -1f ? -1f : (dot > 1f ? 1f : dot));
            if (maxRadians >= angle) return b;

            float t = maxRadians / angle;
            float sinA = (float)Math.Sin(angle);
            float wA = (float)Math.Sin((1f - t) * angle) / sinA;
            float wB = (float)Math.Sin(t * angle) / sinA;
            return Add(Scale(a, wA), Scale(b, wB)).Normalized;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static float NextFloat01(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) / 16777216f;
        }
    }
}
