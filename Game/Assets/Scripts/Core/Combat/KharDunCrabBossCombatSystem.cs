using System;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Todos os movimentos e animações reais embutidos em `boss_colosso_caranguejo_cosmico.fbx`:
    /// - Idle, Walk, Run, HitReact, Death
    /// - 3 Ataques: Attack1 (Garra), Attack2 (Pinça Esmagadora COM STUN!), Attack3 (Varredura das Espadas)
    /// - Charge (Investida Furiosa)
    /// - Special (`Swim Run`): Lança um BOLÃO DE LUZ E ENERGIA, some lá pra trás, espera DELAY EXATO DE 2,0s
    ///   para o jogador correr, e volta detonando a área do balão com DANO MASSIVO!
    /// </summary>
    public enum CrabBossMoveKind
    {
        Idle = 0,
        Walk = 1,
        Run = 2,
        Attack1_ClawSmash = 3,
        Attack2_PincerStun = 4,
        Attack3_SwordCleave = 5,
        Charge = 6,
        HitReact = 7,
        Special_SwimRun_LightOrb = 8,
        Death = 9
    }

    [Serializable]
    public sealed class CrabBossEnergyOrbZone
    {
        public bool IsActive;
        public float CenterX;
        public float CenterZ;
        public float RadiusMeters = 7.5f;
        public float TotalDelaySeconds = 2.0f;
        public float RemainingDelaySeconds;
        public bool HasDetonated;

        public float ProgressNormalized =>
            TotalDelaySeconds > 0.001f
                ? Math.Max(0f, Math.Min(1f, 1f - (RemainingDelaySeconds / TotalDelaySeconds)))
                : 1f;
    }

    public sealed class CrabBossHitOutcome
    {
        public CrabBossMoveKind Move;
        public int DamageDealt;
        public StatusEffectType AppliedStatus = StatusEffectType.None;
        public float StunDurationSeconds;
        public bool WasDodgedOutOfArea;
        public bool IsMassiveSpecialHit;
        public string Summary;
    }

    /// <summary>
    /// Cérebro determinístico de combate do BOSS ÚNICO da 1ª Fase ("Colosso Caranguejo Cósmico das Espadas"):
    /// - Mapeia exatamente os 10 clipes do FBX (`lizard_000000_Armature` .. `lizard_000012_Armature`).
    /// - Executa os 3 ataques (sendo o 2º com STUN garantido!), Charge, HitReact, Walk, Run, Death.
    /// - Executa o Especial do Bolão de Luz (`Swim Run`) com desaparecimento para trás + delay exato de 2,0s + retorno devastador!
    /// </summary>
    public sealed class CrabBossCombatBrain
    {
        public const string BossSpeciesId = "khardun_crust_devourer";
        public const string BossDisplayName = "Colosso Caranguejo Cósmico das Espadas";
        public const float SpecialOrbDelaySeconds = 2.0f;
        public const float SpecialOrbRadiusMeters = 7.5f;
        public const float SpecialMassiveDamageMultiplier = 3.15f;
        public const float PincerStunDurationSeconds = 2.5f;

        public int Level { get; }
        public int MaxHp { get; }
        public int CurrentHp { get; private set; }
        public int AttackPower { get; }
        public int DefensePower { get; }

        public float PosX { get; set; }
        public float PosZ { get; set; }
        public float RetreatOriginX { get; private set; }
        public float RetreatOriginZ { get; private set; }

        public CrabBossMoveKind CurrentMove { get; private set; } = CrabBossMoveKind.Idle;
        public bool IsVanishedInSpecial { get; private set; }
        public bool IsDead => CurrentHp <= 0;

        public float MoveStateTimer { get; private set; }
        public float AttackCooldown { get; private set; }
        public float SpecialCooldown { get; private set; } = 6.5f;
        public float ChargeCooldown { get; private set; } = 4.5f;

        public CrabBossEnergyOrbZone ActiveLightOrb { get; } = new CrabBossEnergyOrbZone();

        // Ambiente do Boss no MAPA (Khar-Dûn Cenário C, tempo real). Sem Arena Paralela:
        // - ElevationSampler: altura do piso andável (grid de dados) em (x,z).
        // - WalkableCheck: só anda/corre/investe por células andáveis (sem atravessar rocha nem cair de penhasco).
        // - Bounds: área da câmara do Boss (centro + meia-extensão em metros).
        public Func<float, float, float> ElevationSampler;
        public Func<float, float, float, float, bool> CanMoveCheck;
        public float BoundsCenterX;
        public float BoundsCenterZ;
        public float BoundsHalfExtent = 25.8f;

        public float SampleElevation(float x, float z) => ElevationSampler != null ? ElevationSampler(x, z) : 0f;

        private int _meleeCycleIndex;
        private bool _pendingMeleeStrikeFired;

        public CrabBossCombatBrain(int bossLevel = 6, float startX = 0f, float startZ = 10.5f)
        {
            Level = Math.Max(6, bossLevel);
            var rankProfile = CombatEarlyGameBalanceSystem.GetRankCombatProfile(MonsterCombatRank.UniqueBoss);
            var baseUnit = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(Level, isMiniBoss: false, BossDisplayName);

            MaxHp = (int)Math.Round(baseUnit.BaseMaxHp * rankProfile.HpMultiplier);
            CurrentHp = MaxHp;
            AttackPower = (int)Math.Round(baseUnit.BaseAtk * rankProfile.AtkMultiplier);
            DefensePower = (int)Math.Round(baseUnit.BaseDef * rankProfile.DefMultiplier);

            PosX = startX;
            PosZ = startZ;
            BoundsCenterX = startX;
            BoundsCenterZ = startZ;
        }

        /// <summary>
        /// Mapeia cada movimento oficial do Boss ao nome real do clipe embutido em `boss_colosso_caranguejo_cosmico.fbx`.
        /// </summary>
        public static string GetAnimationClipName(CrabBossMoveKind move)
        {
            switch (move)
            {
                case CrabBossMoveKind.Idle:                     return "lizard_000001_Armature"; // 95f idle/breathing
                case CrabBossMoveKind.Walk:                     return "lizard_000002_Armature"; // 12f walk cycle
                case CrabBossMoveKind.Run:                      return "lizard_000000_Armature"; // 8f fast run
                case CrabBossMoveKind.Attack1_ClawSmash:        return "lizard_000003_Armature"; // 40f ataque 1
                case CrabBossMoveKind.Attack2_PincerStun:       return "lizard_000006_Armature"; // 72f ataque 2 (COM STUN!)
                case CrabBossMoveKind.Attack3_SwordCleave:      return "lizard_000007_Armature"; // 48f ataque 3
                case CrabBossMoveKind.Charge:                   return "lizard_000012_Armature"; // 48f investida Charge
                case CrabBossMoveKind.HitReact:                 return "lizard_000009_Armature"; // 40f tomando hit
                case CrabBossMoveKind.Special_SwimRun_LightOrb: return "lizard_000010_Armature"; // 72f Swim Run (maxLoc=9.465!)
                case CrabBossMoveKind.Death:                    return "lizard_000004_Armature"; // 96f morrendo (maxRot=2.0)
                default:                                        return "lizard_000001_Armature";
            }
        }

        /// <summary>
        /// Aplica dano no Boss (ignorado se ele estiver desaparecido no ar durante o Especial do Bolão de Luz).
        /// Golpes fortes disparam `HitReact`; ao chegar a 0 HP entra em `Death`.
        /// </summary>
        public int TakeDamage(int rawDamage, float attackerY = 0f, float bossY = 0f)
        {
            if (IsDead || IsVanishedInSpecial) return 0;

            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(attackerY, bossY);
            int finalDmg = Math.Max(1, (int)Math.Round(rawDamage * heightMult));
            CurrentHp = Math.Max(0, CurrentHp - finalDmg);

            if (CurrentHp <= 0)
            {
                CurrentMove = CrabBossMoveKind.Death;
                IsVanishedInSpecial = false;
                ActiveLightOrb.IsActive = false;
                MoveStateTimer = 3.2f;
                return finalDmg;
            }

            // Se não está no meio do Especial nem de um golpe pesado, mostra animação de HitReact ao tomar dano relevante
            bool canStagger = CurrentMove == CrabBossMoveKind.Idle || CurrentMove == CrabBossMoveKind.Walk || CurrentMove == CrabBossMoveKind.Run;
            if (canStagger && finalDmg >= Math.Max(4, MaxHp / 35))
            {
                CurrentMove = CrabBossMoveKind.HitReact;
                MoveStateTimer = 0.45f;
            }

            return finalDmg;
        }

        /// <summary>
        /// Dispara o Especial signature ("Bolão de Luz & Retorno Devastador" — clipe Swim Run):
        /// 1) Lança um Bolão de Luz e Energia na posição do alvo (`Radius = 7.5m`).
        /// 2) O Boss some lá pra trás (`IsVanishedInSpecial = true`).
        /// 3) Inicia a contagem exata de 2,0 segundos para o jogador correr da área!
        /// </summary>
        public void TriggerSpecialLightOrb(float targetX, float targetZ)
        {
            if (IsDead) return;

            RetreatOriginX = PosX;
            RetreatOriginZ = PosZ;
            CurrentMove = CrabBossMoveKind.Special_SwimRun_LightOrb;
            IsVanishedInSpecial = true;
            MoveStateTimer = SpecialOrbDelaySeconds + 0.85f;
            SpecialCooldown = 13.5f;

            ActiveLightOrb.IsActive = true;
            ActiveLightOrb.CenterX = targetX;
            ActiveLightOrb.CenterZ = targetZ;
            ActiveLightOrb.RadiusMeters = SpecialOrbRadiusMeters;
            ActiveLightOrb.TotalDelaySeconds = SpecialOrbDelaySeconds;
            ActiveLightOrb.RemainingDelaySeconds = SpecialOrbDelaySeconds;
            ActiveLightOrb.HasDetonated = false;

            // Boss recua lá pra trás fora do centro da arena (direção oposta ao alvo)
            float dx = PosX - targetX;
            float dz = PosZ - targetZ;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.01f) { dx = 0f; dz = 1f; len = 1f; }
            float rx = targetX + (dx / len) * 24.0f;
            float rz = targetZ + (dz / len) * 24.0f;
            ClampToBounds(ref rx, ref rz);
            // Só "some lá pra trás" se o ponto for andável; senão fica sumido no próprio lugar (nunca dentro de rocha).
            if (CanMoveCheck == null || CanMoveCheck(rx, rz, rx, rz))
            {
                PosX = rx;
                PosZ = rz;
            }
        }

        private void ClampToBounds(ref float x, ref float z)
        {
            float b = BoundsHalfExtent;
            x = Math.Max(BoundsCenterX - b, Math.Min(BoundsCenterX + b, x));
            z = Math.Max(BoundsCenterZ - b, Math.Min(BoundsCenterZ + b, z));
        }

        /// <summary>
        /// Avança a IA e os timers do Boss por `dt` segundos.
        /// Retorna `hitOutcome` não-nulo exatamente no instante em que um golpe ou a explosão de 2s do Bolão de Luz resolve!
        /// </summary>
        public void Tick(
            float dt,
            float targetX,
            float targetZ,
            float targetY,
            int targetDef,
            int targetLevel,
            out CrabBossHitOutcome hitOutcome)
        {
            hitOutcome = null;
            if (IsDead || dt <= 0f) return;

            AttackCooldown = Math.Max(0f, AttackCooldown - dt);
            SpecialCooldown = Math.Max(0f, SpecialCooldown - dt);
            ChargeCooldown = Math.Max(0f, ChargeCooldown - dt);

            // 1) ESPECIAL ATIVO: Contagem regressiva exata de 2,0s do Bolão de Luz!
            if (CurrentMove == CrabBossMoveKind.Special_SwimRun_LightOrb && ActiveLightOrb.IsActive && !ActiveLightOrb.HasDetonated)
            {
                ActiveLightOrb.RemainingDelaySeconds -= dt;
                if (ActiveLightOrb.RemainingDelaySeconds <= 0f)
                {
                    ActiveLightOrb.RemainingDelaySeconds = 0f;
                    ActiveLightOrb.HasDetonated = true;
                    ActiveLightOrb.IsActive = false;
                    IsVanishedInSpecial = false;

                    // Boss volta com impacto colossal EXATAMENTE no centro do Bolão de Luz!
                    PosX = ActiveLightOrb.CenterX;
                    PosZ = ActiveLightOrb.CenterZ;
                    MoveStateTimer = 0.85f;
                    AttackCooldown = 1.6f;

                    float distToOrb = Dist2D(targetX, targetZ, ActiveLightOrb.CenterX, ActiveLightOrb.CenterZ);
                    if (distToOrb <= ActiveLightOrb.RadiusMeters)
                    {
                        float bossY = SampleElevation(PosX, PosZ);
                        float hMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(bossY, targetY);
                        int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(
                            Level, targetLevel, AttackPower, targetDef,
                            isCritical: true, flankOrBackMult: hMult, skillMultiplier: SpecialMassiveDamageMultiplier);
                        hitOutcome = new CrabBossHitOutcome
                        {
                            Move = CrabBossMoveKind.Special_SwimRun_LightOrb,
                            DamageDealt = dmg,
                            AppliedStatus = StatusEffectType.None,
                            WasDodgedOutOfArea = false,
                            IsMassiveSpecialHit = true,
                            Summary = $"COLOSSO RETORNOU NO BOLÃO DE LUZ! Dano massivo de {dmg} na área!"
                        };
                    }
                    else
                    {
                        hitOutcome = new CrabBossHitOutcome
                        {
                            Move = CrabBossMoveKind.Special_SwimRun_LightOrb,
                            DamageDealt = 0,
                            WasDodgedOutOfArea = true,
                            IsMassiveSpecialHit = true,
                            Summary = "ESQUIVA PERFEITA! Você saiu da área do Bolão de Luz antes do retorno (2s)!"
                        };
                    }
                }
                return;
            }

            // 2) Se está em animação de ataque, Charge ou HitReact
            if (MoveStateTimer > 0f)
            {
                MoveStateTimer -= dt;

                // Charge avança rapidamente em direção ao alvo
                if (CurrentMove == CrabBossMoveKind.Charge)
                {
                    MoveToward(targetX, targetZ, 13.5f * dt);
                }

                // Dispara o impacto no meio da animação de ataque/Charge
                if (!_pendingMeleeStrikeFired && MoveStateTimer <= 0.35f &&
                    (CurrentMove == CrabBossMoveKind.Attack1_ClawSmash ||
                     CurrentMove == CrabBossMoveKind.Attack2_PincerStun ||
                     CurrentMove == CrabBossMoveKind.Attack3_SwordCleave ||
                     CurrentMove == CrabBossMoveKind.Charge))
                {
                    _pendingMeleeStrikeFired = true;
                    float dist = Dist2D(PosX, PosZ, targetX, targetZ);
                    float bossY = SampleElevation(PosX, PosZ);
                    hitOutcome = ResolveMeleeMoveImpact(CurrentMove, dist, bossY, targetY, targetDef, targetLevel);
                }

                if (MoveStateTimer <= 0f)
                {
                    CurrentMove = CrabBossMoveKind.Idle;
                    _pendingMeleeStrikeFired = false;
                }
                return;
            }

            // 3) Decisão de IA: Especial -> Charge -> Perseguição (Run/Walk) -> 3 Ataques!
            float distToTarget = Dist2D(PosX, PosZ, targetX, targetZ);

            if (SpecialCooldown <= 0f)
            {
                TriggerSpecialLightOrb(targetX, targetZ);
                return;
            }

            if (ChargeCooldown <= 0f && distToTarget >= 9.5f && distToTarget <= 24.0f)
            {
                StartAttackMove(CrabBossMoveKind.Charge, durationSec: 1.05f, cooldownSec: 1.5f);
                ChargeCooldown = 8.0f;
                return;
            }

            if (distToTarget <= 5.4f && AttackCooldown <= 0f)
            {
                CrabBossMoveKind nextAttack;
                switch (_meleeCycleIndex % 3)
                {
                    case 0: nextAttack = CrabBossMoveKind.Attack1_ClawSmash; break;
                    case 1: nextAttack = CrabBossMoveKind.Attack2_PincerStun; break; // ATAQUE COM STUN!
                    default: nextAttack = CrabBossMoveKind.Attack3_SwordCleave; break;
                }
                _meleeCycleIndex++;
                float dur = nextAttack == CrabBossMoveKind.Attack2_PincerStun ? 1.15f : 0.85f;
                StartAttackMove(nextAttack, dur, cooldownSec: 1.45f);
                return;
            }

            // Locomoção: longe = Run | perto = Walk
            if (distToTarget > 10.0f)
            {
                CurrentMove = CrabBossMoveKind.Run;
                MoveToward(targetX, targetZ, 7.2f * dt);
            }
            else if (distToTarget > 4.2f)
            {
                CurrentMove = CrabBossMoveKind.Walk;
                MoveToward(targetX, targetZ, 4.4f * dt);
            }
            else
            {
                CurrentMove = CrabBossMoveKind.Idle;
            }
        }

        public CrabBossHitOutcome ResolveMeleeMoveImpact(
            CrabBossMoveKind move,
            float distanceToTarget,
            float bossY,
            float targetY,
            int targetDef,
            int targetLevel)
        {
            float reach = move == CrabBossMoveKind.Attack3_SwordCleave ? 6.2f
                        : (move == CrabBossMoveKind.Charge ? 5.8f : 5.4f);

            if (distanceToTarget > reach)
            {
                return new CrabBossHitOutcome
                {
                    Move = move,
                    DamageDealt = 0,
                    WasDodgedOutOfArea = true,
                    Summary = $"{move} desviado fora do alcance!"
                };
            }

            float skillMult = 1.15f;
            StatusEffectType status = StatusEffectType.None;
            float stunSec = 0f;

            switch (move)
            {
                case CrabBossMoveKind.Attack1_ClawSmash:
                    skillMult = 1.15f;
                    break;
                case CrabBossMoveKind.Attack2_PincerStun:
                    skillMult = 1.35f;
                    status = StatusEffectType.Stun; // 1 DOS 3 ATAQUES COM STUN GARANTIDO!
                    stunSec = PincerStunDurationSeconds;
                    break;
                case CrabBossMoveKind.Attack3_SwordCleave:
                    skillMult = 1.45f;
                    break;
                case CrabBossMoveKind.Charge:
                    skillMult = 1.65f;
                    break;
            }

            float hMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(bossY, targetY);
            int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(
                Level, targetLevel, AttackPower, targetDef,
                isCritical: false, flankOrBackMult: hMult, skillMultiplier: skillMult);

            string stunTag = status == StatusEffectType.Stun ? $" + STUN ({stunSec:0.0}s)!" : "!";
            return new CrabBossHitOutcome
            {
                Move = move,
                DamageDealt = dmg,
                AppliedStatus = status,
                StunDurationSeconds = stunSec,
                WasDodgedOutOfArea = false,
                Summary = $"{BossDisplayName} acertou {move} causando {dmg} de dano{stunTag}"
            };
        }

        private void StartAttackMove(CrabBossMoveKind move, float durationSec, float cooldownSec)
        {
            CurrentMove = move;
            MoveStateTimer = durationSec;
            AttackCooldown = cooldownSec;
            _pendingMeleeStrikeFired = false;
        }

        private void MoveToward(float tx, float tz, float maxStep)
        {
            float dx = tx - PosX;
            float dz = tz - PosZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d <= 0.001f) return;
            float step = Math.Min(d, maxStep);
            float nx = PosX + (dx / d) * step;
            float nz = PosZ + (dz / d) * step;
            ClampToBounds(ref nx, ref nz);

            if (CanMoveCheck == null || CanMoveCheck(PosX, PosZ, nx, nz)) { PosX = nx; PosZ = nz; return; }
            // Desliza por eixo (X ou Z) como o herói; se nenhum passar, fica parado na borda andável.
            if (CanMoveCheck(PosX, PosZ, nx, PosZ)) { PosX = nx; return; }
            if (CanMoveCheck(PosX, PosZ, PosX, nz)) { PosZ = nz; }
        }

        private static float Dist2D(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
