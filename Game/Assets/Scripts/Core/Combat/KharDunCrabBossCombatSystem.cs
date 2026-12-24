using System;
using System.Collections.Generic;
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
        Death = 9,
        // ── Cristal da Gênese Viva (feat/boss-genese) ──
        /// <summary>Raízes Sísmicas: bate as duas pinças no chão e solta linhas/cone de raízes (telegrafado).</summary>
        SeismicRootSlam = 10,
        /// <summary>Quebra de Postura: derrubado, sem atacar, toma +50% de dano.</summary>
        Staggered = 11,
        /// <summary>Virada de fase (50% / 25%): a árvore do cristal acende / a casca troca.</summary>
        PhaseShift = 12,
        /// <summary>Fase 3: núcleo exposto logo após a investida (janela de finalização).</summary>
        CoreExposed = 13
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
        public const string BossDisplayNameEn = "Cosmic Sword Crab Colossus";
        public static string LocalizedDisplayName =>
            PlanetDiscover.Core.LocalizationCatalog.T(BossDisplayName, BossDisplayNameEn);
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

        /// <summary>Cristal da Gênese Viva: Pinça Regenerativa, Raízes Sísmicas, Nódulos Vitais, Troca de Casca e Postura.</summary>
        public CrabGenesisMechanics Genesis { get; }
        /// <summary>Unidades que o golpe das raízes pode prender (id, x, z). Sem provider: só o alvo do Tick ("hero").</summary>
        public Func<IEnumerable<(string id, float x, float z)>> RootTargetsProvider;
        /// <summary>Quem ficou preso no último golpe das raízes (a apresentação aplica dano + Immobilize em cada um).</summary>
        public readonly List<string> LastRootedUnitIds = new List<string>();
        /// <summary>Alvo que a IA quer neste momento: "hero" ou o id preso que a investida de punição persegue.</summary>
        public string DesiredTargetUnitId => !string.IsNullOrEmpty(ChargeTargetUnitId) ? ChargeTargetUnitId
            : (!string.IsNullOrEmpty(Genesis.FollowUpChargeUnitId) ? Genesis.FollowUpChargeUnitId : HeroTargetId);
        public const string HeroTargetId = "hero";
        public string ChargeTargetUnitId { get; private set; }

        /// <summary>Lentidão externa (skill Raízes da Gênese no chefe: ×0,5 por 3 s). O chefe nunca fica preso.</summary>
        public float ExternalSlowRemaining { get; private set; }
        public float SlowMultiplier => ExternalSlowRemaining > 0f ? GenesisRootsSkill.SlowMoveMultiplier : 1f;
        public void ApplyExternalSlow(float seconds) { if (seconds > ExternalSlowRemaining) ExternalSlowRemaining = seconds; }

        // Ambiente do Boss no MAPA (Khar-Dûn Cenário C, tempo real). Sem Arena Paralela:
        // - ElevationSampler: altura do piso andável (grid de dados) em (x,z).
        // - WalkableCheck: só anda/corre/investe por células andáveis (sem atravessar rocha nem cair de penhasco).
        // - Bounds: área da câmara do Boss (centro + meia-extensão em metros).
        public Func<float, float, float> ElevationSampler;
        public Func<float, float, float, float, bool> CanMoveCheck;
        public float BoundsCenterX;
        public float BoundsCenterZ;
        public float BoundsHalfExtent = 25.8f;
        public float BoundsMinX, BoundsMaxX, BoundsMinZ, BoundsMaxZ;
        public bool HasRectangularBounds => BoundsMaxX > BoundsMinX && BoundsMaxZ > BoundsMinZ;

        public void SetArenaBounds(float minX, float maxX, float minZ, float maxZ)
        {
            BoundsMinX = minX;
            BoundsMaxX = maxX;
            BoundsMinZ = minZ;
            BoundsMaxZ = maxZ;
            BoundsCenterX = (minX + maxX) * 0.5f;
            BoundsCenterZ = (minZ + maxZ) * 0.5f;
            float hx = (maxX - minX) * 0.5f;
            float hz = (maxZ - minZ) * 0.5f;
            BoundsHalfExtent = hx > hz ? hx : hz;
        }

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
            Genesis = new CrabGenesisMechanics(MaxHp);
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
                case CrabBossMoveKind.SeismicRootSlam:          return "lizard_000006_Armature"; // 72f ergue e crava as duas pinças
                case CrabBossMoveKind.Staggered:                return "lizard_000009_Armature"; // HitReact segurado (+ tombo procedural)
                case CrabBossMoveKind.PhaseShift:               return "lizard_000006_Armature"; // urro de fase (pinças erguidas)
                case CrabBossMoveKind.CoreExposed:              return "lizard_000009_Armature"; // recua ofegante, núcleo aberto
                default:                                        return "lizard_000001_Armature";
            }
        }

        /// <summary>
        /// Aplica dano no Boss (ignorado se ele estiver desaparecido no ar durante o Especial do Bolão de Luz).
        /// Golpes fortes disparam `HitReact`; ao chegar a 0 HP entra em `Death`.
        /// </summary>
        public int TakeDamage(int rawDamage, float attackerY = 0f, float bossY = 0f, CrabHitZone zone = CrabHitZone.Body)
        {
            if (IsDead || IsVanishedInSpecial) return 0;

            zone = Genesis.EffectiveZone(zone);
            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(attackerY, bossY);
            float genesisMult = Genesis.IncomingDamageMultiplier(zone); // ponto fraco / Stagger / núcleo / nódulos
            int finalDmg = Math.Max(1, (int)Math.Round(rawDamage * heightMult * genesisMult));
            CurrentHp = Math.Max(0, CurrentHp - finalDmg);
            if (CurrentHp > 0) Genesis.OnDamageApplied(finalDmg, zone);

            if (CurrentHp <= 0)
            {
                CurrentMove = CrabBossMoveKind.Death;
                IsVanishedInSpecial = false;
                ActiveLightOrb.IsActive = false;
                MoveStateTimer = 3.2f;
                return finalDmg;
            }

            if (Genesis.IsStaggered && CurrentMove != CrabBossMoveKind.Staggered) { EnterStagger(); return finalDmg; }
            if (Genesis.UpdatePhase(CurrentHp, IsWalkablePoint, BoundsCenterX, BoundsCenterZ, BoundsHalfExtent, PosX, PosZ)
                && !Genesis.IsStaggered)
            {
                CurrentMove = CrabBossMoveKind.PhaseShift;
                MoveStateTimer = CrabGenesisTuning.PhaseShiftSeconds;
                _pendingMeleeStrikeFired = true;
                Genesis.RootStrike.IsTelegraphing = false;
                Genesis.PulseAbilityGlow(CrabGenesisTuning.PhaseShiftSeconds);
                return finalDmg;
            }
            if (CurrentMove == CrabBossMoveKind.Staggered || CurrentMove == CrabBossMoveKind.PhaseShift) return finalDmg;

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
            if (IsDead || Genesis.IsStaggered) return;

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

        private bool IsWalkablePoint(float x, float z) => CanMoveCheck == null || CanMoveCheck(x, z, x, z);

        private void EnterStagger()
        {
            CurrentMove = CrabBossMoveKind.Staggered;
            MoveStateTimer = 0f;
            _pendingMeleeStrikeFired = true;
            ChargeTargetUnitId = null;
        }

        /// <summary>Cura dos Nódulos Vitais (o teto de 50% é aplicado pela Genesis).</summary>
        private void HealFromNodes(int amount)
        {
            if (IsDead || amount <= 0) return;
            CurrentHp = Math.Min(MaxHp, CurrentHp + amount);
        }

        /// <summary>Dano num Nódulo Vital (golpe do grupo). true = estourou.</summary>
        public bool DamageVitalNode(int index, int dmg, out int dealt)
        {
            dealt = Genesis.DamageNode(index, dmg);
            return dealt > 0 && index >= 0 && index < Genesis.Nodes.Count && !Genesis.Nodes[index].IsAlive;
        }

        private void ClampToBounds(ref float x, ref float z)
        {
            if (HasRectangularBounds)
            {
                x = Math.Max(BoundsMinX, Math.Min(BoundsMaxX, x));
                z = Math.Max(BoundsMinZ, Math.Min(BoundsMaxZ, z));
                return;
            }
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
            LastRootedUnitIds.Clear();
            if (ExternalSlowRemaining > 0f) ExternalSlowRemaining = Math.Max(0f, ExternalSlowRemaining - dt);
            Genesis.Tick(dt, CurrentHp, HealFromNodes);

            // 0) QUEBRA DE POSTURA: derrubado, sem IA nem golpes (a janela de dano do jogador).
            // Nunca bloqueia o countdown de retorno se o Especial (sumido) estiver ativo — evita ficar invisível/inalvejável!
            if (Genesis.IsStaggered && !IsVanishedInSpecial)
            {
                if (CurrentMove != CrabBossMoveKind.Staggered) EnterStagger();
                return;
            }
            if (CurrentMove == CrabBossMoveKind.Staggered && !Genesis.IsStaggered)
            {
                CurrentMove = CrabBossMoveKind.Idle;
                AttackCooldown = Math.Max(AttackCooldown, 0.8f);
            }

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
                    MoveToward(targetX, targetZ, 13.5f / Genesis.AttackDurationScale * dt);
                }

                // Raízes Sísmicas: ao fim do telegraph as raízes rasgam o chão e prendem quem ficou na área
                if (CurrentMove == CrabBossMoveKind.SeismicRootSlam && Genesis.RootStrike.IsTelegraphing && Genesis.RootStrike.TelegraphRemaining <= 0f)
                {
                    var units = RootTargetsProvider != null ? RootTargetsProvider() : new[] { (HeroTargetId, targetX, targetZ) };
                    var rooted = Genesis.ResolveRootStrike(units);
                    LastRootedUnitIds.AddRange(rooted);
                    if (rooted.Count > 0)
                    {
                        float bossY = SampleElevation(PosX, PosZ);
                        float hMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(bossY, targetY);
                        int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(
                            Level, targetLevel, AttackPower, targetDef, isCritical: false, flankOrBackMult: hMult,
                            skillMultiplier: CrabGenesisTuning.RootStrikeDamageMultiplier * Genesis.AttackDamageScale);
                        hitOutcome = new CrabBossHitOutcome
                        {
                            Move = CrabBossMoveKind.SeismicRootSlam,
                            DamageDealt = dmg,
                            AppliedStatus = StatusEffectType.Immobilize,
                            StunDurationSeconds = CrabGenesisTuning.RootedSeconds,
                            Summary = $"RAÍZES SÍSMICAS! {rooted.Count} preso(s) por {CrabGenesisTuning.RootedSeconds:0.#}s — corte as raízes ou saia da investida!"
                        };
                    }
                    else
                    {
                        hitOutcome = new CrabBossHitOutcome
                        {
                            Move = CrabBossMoveKind.SeismicRootSlam,
                            WasDodgedOutOfArea = true,
                            Summary = "Raízes Sísmicas evitadas! Bom posicionamento."
                        };
                    }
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
                    bool wasCharge = CurrentMove == CrabBossMoveKind.Charge;
                    CurrentMove = CrabBossMoveKind.Idle;
                    _pendingMeleeStrikeFired = false;
                    if (wasCharge)
                    {
                        ChargeTargetUnitId = null;
                        Genesis.OnChargeFinished(); // fase 3: núcleo exposto
                        if (Genesis.IsCoreExposed)
                        {
                            CurrentMove = CrabBossMoveKind.CoreExposed;
                            MoveStateTimer = CrabGenesisTuning.CoreExposedSeconds;
                            _pendingMeleeStrikeFired = true;
                        }
                    }
                }
                return;
            }

            // 3) Decisão de IA: Especial -> Charge -> Perseguição (Run/Walk) -> 3 Ataques!
            float distToTarget = Dist2D(PosX, PosZ, targetX, targetZ);

            // Investida de punição: logo após as raízes, persegue quem ficou preso (aliado pode cortar antes)
            if (!string.IsNullOrEmpty(Genesis.FollowUpChargeUnitId) && Genesis.FollowUpChargeDelay <= 0f)
            {
                ChargeTargetUnitId = Genesis.FollowUpChargeUnitId;
                Genesis.FollowUpChargeUnitId = null;
                Genesis.FollowUpChargeDelay = -1f;
                StartAttackMove(CrabBossMoveKind.Charge, durationSec: 1.05f * Genesis.AttackDurationScale, cooldownSec: 1.5f);
                ChargeCooldown = Genesis.IsShellHardened ? CrabGenesisTuning.MoltChargeCooldownSeconds : 8.0f;
                return;
            }

            if (SpecialCooldown <= 0f)
            {
                TriggerSpecialLightOrb(targetX, targetZ);
                return;
            }

            if (Genesis.RootSlamCooldown <= 0f && distToTarget <= 16f)
            {
                float tScale = Genesis.AttackDurationScale;
                Genesis.BeginRootStrike(PosX, PosZ, targetX, targetZ, tScale);
                StartAttackMove(CrabBossMoveKind.SeismicRootSlam,
                    durationSec: Genesis.RootStrike.TelegraphTotal + CrabGenesisTuning.RootSlamRecoverSeconds * tScale, cooldownSec: 1.2f);
                _pendingMeleeStrikeFired = true; // não é golpe corpo a corpo
                Genesis.RootSlamCooldown = Genesis.Phase == CrabGenesisPhase.Phase1 ? CrabGenesisTuning.RootSlamCooldownPhase1 : CrabGenesisTuning.RootSlamCooldownLater;
                return;
            }

            if (ChargeCooldown <= 0f && distToTarget >= 9.5f && distToTarget <= 24.0f)
            {
                StartAttackMove(CrabBossMoveKind.Charge, durationSec: 1.05f * Genesis.AttackDurationScale, cooldownSec: 1.5f);
                ChargeCooldown = Genesis.IsShellHardened ? CrabGenesisTuning.MoltChargeCooldownSeconds : 8.0f;
                return;
            }

            if (distToTarget <= 5.9f && AttackCooldown <= 0f)
            {
                CrabBossMoveKind nextAttack;
                switch (_meleeCycleIndex % 3)
                {
                    case 0: nextAttack = CrabBossMoveKind.Attack1_ClawSmash; break;
                    case 1: nextAttack = CrabBossMoveKind.Attack2_PincerStun; break; // ATAQUE COM STUN!
                    default: nextAttack = CrabBossMoveKind.Attack3_SwordCleave; break;
                }
                _meleeCycleIndex++;
                float dur = (nextAttack == CrabBossMoveKind.Attack2_PincerStun ? 1.15f : 0.85f) * Genesis.AttackDurationScale;
                StartAttackMove(nextAttack, dur, cooldownSec: 1.45f * Genesis.AttackDurationScale);
                return;
            }

            // Locomoção: longe = Run | perto = Walk
            if (distToTarget > 10.0f)
            {
                CurrentMove = CrabBossMoveKind.Run;
                MoveToward(targetX, targetZ, 7.2f * dt);
            }
            else if (distToTarget > 4.8f)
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
            float reach = move == CrabBossMoveKind.Attack3_SwordCleave ? 6.7f
                        : (move == CrabBossMoveKind.Charge ? 6.3f : 5.9f);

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

            skillMult *= Genesis.AttackDamageScale; // fase 3 (Troca de Casca): golpes mais pesados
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
            Genesis.PulseAbilityGlow(durationSec); // raízes da casca brilham em esmeralda ao preparar a habilidade
        }

        private void MoveToward(float tx, float tz, float maxStep)
        {
            maxStep *= SlowMultiplier; // Raízes da Gênese (skill do Portador): chefe fica Lento, nunca preso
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

    /// <summary>
    /// Regras puras (sem Unity) das correções de combate do Colosso Caranguejo:
    /// - Stun só aplica se o golpe realmente conectou (respeita esquiva/i-frames, imunidade a debuff e DR pós-stun);
    /// - Skills em fila não são descartadas ao esperar apenas o GCD global (só se o cooldown próprio estiver ativo);
    /// - Recursos de skill direcionada (MP/CD/GCD) nunca são cobrados se o alvo sumiu ou está obstruído;
    /// - Ponto fraco esmeralda só brilha quando a pinça está de fato regenerando com o Boss vivo e visível.
    /// </summary>
    public static class CrabBossCombatFixRules
    {
        public const float MaxRealtimeHeroStunSeconds = 1.5f;
        public const float PostBossStunImmunitySeconds = 6.0f;

        public static bool ShouldApplyBossStun(
            bool partyHitLanded,
            bool heroAlive,
            bool hasDebuffImmunity,
            bool gearBlocked,
            float postStunImmunityRemaining)
        {
            if (!partyHitLanded || !heroAlive) return false;
            if (hasDebuffImmunity || gearBlocked) return false;
            return postStunImmunityRemaining <= 0.001f;
        }

        public static float ComputeRealtimeHeroStunSeconds(float rawStunSeconds)
        {
            if (rawStunSeconds <= 0f) return 0f;
            return Math.Min(rawStunSeconds, MaxRealtimeHeroStunSeconds);
        }

        public static bool ShouldDropQueuedSkillForCooldown(float ownSkillCooldownRemaining, float effectiveCooldownRemaining)
        {
            // Se apenas o GCD global está segurando a habilidade, mantém na fila até liberar.
            return ownSkillCooldownRemaining > 0.01f;
        }

        public static bool CanCommitSkillResources(bool requiresTarget, bool targetAlive, bool targetTargetable, bool hasClearLos)
        {
            if (!requiresTarget) return true;
            return targetAlive && targetTargetable && hasClearLos;
        }

        public static bool ShouldDisplayWeakPointEmerald(bool clawIsWeakPoint, bool bossDead, bool bossVanished)
        {
            return clawIsWeakPoint && !bossDead && !bossVanished;
        }
    }
}
