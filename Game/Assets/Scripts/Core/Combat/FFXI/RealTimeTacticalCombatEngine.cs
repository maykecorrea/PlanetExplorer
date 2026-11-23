using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public enum TrustAiRole
    {
        PlayerControlled = 0,
        Tank = 1,
        Healer = 2,
        Support = 3,
        DamageDealer = 4,
        MagicBurster = 5,
        MonsterEnemy = 6
    }

    public sealed class PendingArenaSpellCast
    {
        public string TargetId;
        public ElementType Element;
        public int BaseSpellDamage;
        public int MpCost;
        public float CastTimeRemaining;
        public string SpellName;
    }

    public sealed class FFXICombatant
    {
        public string UnitId;
        public string Name;
        public bool IsPlayerTeam;
        public TrustAiRole Role = TrustAiRole.PlayerControlled;
        public int Level = 99;
        public int ItemLevel = 119;
        public int MaxHp = 2200;
        public int CurrentHp = 2200;
        public int MaxMp = 600;
        public int CurrentMp = 600;
        public int Str = 110;
        public int Dex = 100;
        public int Vit = 100;
        public int Agi = 95;
        public int Int = 95;
        public int Mnd = 95;
        public int Attack = 1150;
        public int Defense = 980;
        public int MagicAttackBonus = 180;
        public int MagicDefenseBonus = 120;
        public ElementalResistanceProfile Resistances = new ElementalResistanceProfile();

        public void SyncFromCombatUnit(CombatUnitState src)
        {
            if (src == null) return;
            int intD = Math.Max(0, src.Intelligence - CombatUnitState.BaseAttributeBaseline);
            int dexD = Math.Max(0, src.Dexterity - CombatUnitState.BaseAttributeBaseline);
            int staD = Math.Max(0, src.Stamina - CombatUnitState.BaseAttributeBaseline);

            Level = Math.Max(15, src.Level * 8);
            MaxHp = Math.Max(1400, src.MaxHp * 12);
            CurrentHp = MaxHp;
            MaxMp = Math.Max(420, src.MaxMp * 9);
            CurrentMp = MaxMp;
            Str = 95 + src.EffectiveAtk;
            Dex = 95 + dexD * 2;
            Vit = 90 + staD * 2;
            Int = 90 + src.EffectiveMag;
            Mnd = 90 + intD;
            Attack = 920 + src.EffectiveAtk * 10;
            Defense = 780 + src.EffectiveDef * 10;
            MagicAttackBonus = 180 + intD * 3;
            Resistances = (src.Resistances ?? new ElementalResistanceProfile()).Clone();
        }
        public int WeaponDamage = 180;
        public int WeaponDelay = 240;
        public bool IsDualWielding;
        public bool IsTwoHanded;
        public bool IsMonkOrMartialArtist; // Cibermonge / Monk: Crítico arremessa 3.5m+ (vs 1.5m padrão)!
        public string ArcanaClassId = "";
        public string VisualModelResourcePath = "";
        public bool EffectiveIsMonk => IsMonkOrMartialArtist || FFXIEnvironmentAndPhysicsSystem.IsMonkClassId(ArcanaClassId);
        public bool HasAeonicAftermath;

        // ==================== ARENA LIVRE 360° + MOVE POINTS & ALTURA (FFT EM MUNDO LIVRE) ====================
        public float PositionX;
        public float PositionZ;
        public float ElevationY;
        public float FacingYawDeg;
        public float AttackRange = 2.8f;           // Melee = ~2.8m | Ranged/Magos = 10m–14m
        public float PreferredCombatRange = 2.2f;  // Distância ideal que a IA tenta manter
        public bool IsRangedArchetype;
        public float MoveSpeedMetersPerSec = 4.2f; // Ritmo tático calmo e cadenciado
        public float MovePoints = 7.0f;            // Move Points atuais (gasta ao andar na arena!)
        public float MaxMovePoints = 7.0f;         // Reserva máxima de Move Points (estilo FFT)
        public float MoveCostPerMeter = 1.0f;
        public float MoveRegenPerSecond = 0.85f;   // Regenera quando parado / cadência tática
        public float JumpHeight = 1.4f;            // Altura máxima de degrau escalável sem rampa (Dragoon/Ninja = 3.2m+)
        public float MaxMeleeVerticalReach = 1.8f; // Alcance vertical máximo corpo-a-corpo (além disso exige subir!)
        public bool MovedThisTick;

        // ==================== FÍSICA FFXI, SENTIDOS, TP FEED, SOMBRAS & LEIS FFT ====================
        public PhysicalDamageType PhysicalWeaponType = PhysicalDamageType.Slashing;
        public MonsterFamilyKind MonsterFamily = MonsterFamilyKind.Beast;
        public MonsterSenseFlags MonsterSenses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound;
        public bool HasTailSpikeFlail;             // Dragões/Wyrms punem alvo com top-hate nas costas!
        public bool IsSneaking;
        public bool InWater;
        public float SubtleBlowPercent;            // 0..75% reduz TP alimentado ao inimigo (TP Feed)
        public int UtsusemiShadows;                // Sombras Ninja Blink Tank (absorve ataque físico com -25 CE)
        public bool SneakAttackReady;              // Próximo golpe pelas costas = Crítico + DEX garantido
        public bool TrickAttackReady;              // Próximo golpe atrás de aliado transfere 100% CE+VE para ele!

        // Leis do FFT: 25 Status Effects + Rollback Quântico + Morte em 3 Rounds (Cristal / Ossada)
        public List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>();
        public QuantumRollbackSnapshot QuantumRollback = new QuantumRollbackSnapshot();
        public bool IsDowned;
        public int DownedRoundsRemaining;
        public bool IsPermanentlyDead;
        public string MonsterProfileId = "";
        public MonsterAiState AiState = MonsterAiState.PatrolIdle;
        public Dictionary<string, float> MonsterSkillCooldowns = new Dictionary<string, float>();
        public PendingMonsterTelegraph ActiveTelegraph;
        public string MonsterTpMoveName = "Onda Abissal";
        public PendingArenaSpellCast ActiveCast;

        public int Tp; // 0..3000
        public bool IsEngaged;
        public string EngagedTargetId;
        public float AutoAttackTimer;
        public float AiActionCooldown;

        public HasteProfile Haste;
        public GearSwapLoadout GearSwap = new GearSwapLoadout();
        public EnmityTable Enmity = new EnmityTable(); // Usado por monstros para rastrear aggro dos jogadores/Trusts
        public ActiveSkillchainState SkillchainState = new ActiveSkillchainState();
        public FFXIProgressionState Progression = new FFXIProgressionState();

        public string PreferredWeaponSkillId = "ws_savage_blade";
        public bool IsAlive => CurrentHp > 0 && !IsDowned && !IsPermanentlyDead;
        public bool CanBeRevived => IsDowned && !IsPermanentlyDead && DownedRoundsRemaining > 0;

        public bool HasStatus(StatusEffectType type) => Statuses != null && Statuses.Exists(s => s.Type == type && s.RemainingSeconds > 0f);
    }

    /// <summary>
    /// Motor Oficial de Combate Híbrido: Arena Fechada Livre 360° (FFXI) + Leis Táticas do FFT.
    /// - Movimentação contínua 360° dentro de arena fechada com custo real de Move Points (sem kiting infinito)
    /// - Auto-Attack cadenciado por Delay/Haste (cap 80%) + Alcance Real (Melee cola no bicho; Monstro persegue Ranged)
    /// - TP 0–3000 + TP Feed/Subtle Blow + Monster TP Move imediato abaixo de 25% HP + Spike Flail
    /// - Skillchains Lv.1–4 + Magic Burst 10s + Precast/Midcast/DT (-50%) GearSwap
    /// - Enmity CE/VE (30k+30k=60k, -60 VE/s) + Utsusemi Blink + Sneak/Trick Attack + High/Super Jump
    /// - Física Slashing/Piercing/Blunt + Posicionamento Real (Front/Flank/Back + Elevação FFT) + 8 Dias Elementais/Clima + 5 Sentidos
    /// - Leis do FFT: 25 Status Effects (Slow->Stop), Rollback Quântico e Morte em 3 Rounds (Cristal/Ossada)
    /// </summary>
    public sealed class RealTimeTacticalCombatEngine
    {
        public readonly List<FFXICombatant> Combatants = new List<FFXICombatant>();
        public readonly List<string> CombatLog = new List<string>();
        public readonly List<MonsterCombatActionEvent> PendingMonsterActionEvents = new List<MonsterCombatActionEvent>();
        private readonly Random _rng;

        // Configuração da Arena Fechada Livre 360°
        public float ArenaCenterX;
        public float ArenaCenterZ;
        public float ArenaRadius = 18.0f;
        public bool IsTacticalPaused;
        public ElementalWeekday CurrentDay = ElementalWeekday.Lightsday;
        public ArenaWeatherKind CurrentWeather = ArenaWeatherKind.Clear;
        public ArenaTerrainMap TerrainMap; // Platôs elevados, rampas, fosso e água com impacto real na batalha!
        public Func<float, float, float> ElevationSampler; // fallback opcional: amostra altura do grid

        private float _downedRoundTimer;
        public const float SecondsPerDownedRound = 5.0f;

        public float SampleArenaElevation(float x, float z)
        {
            if (TerrainMap != null) return TerrainMap.SampleElevation(x, z);
            if (ElevationSampler != null) return ElevationSampler(x, z);
            return 0f;
        }

        public bool SampleArenaIsWater(float x, float z) => TerrainMap != null && TerrainMap.IsInWater(x, z);

        public TacticalPositioningAdvantage EvaluateTacticalAdvantage(string attackerId, string targetId)
        {
            var a = Get(attackerId);
            var t = Get(targetId);
            if (a == null || t == null) return default;
            return EvaluateTacticalAdvantage(a, t);
        }

        public CombatImpactRollResult LastImpactRoll { get; private set; }
        public float LastCriticalKnockbackMeters { get; private set; }

        public TacticalPositioningAdvantage EvaluateTacticalAdvantage(FFXICombatant attacker, FFXICombatant target)
        {
            var otherAllies = new List<(float x, float z)>();
            foreach (var c in Combatants)
            {
                if (c.IsAlive && c.IsPlayerTeam == attacker.IsPlayerTeam && c.UnitId != attacker.UnitId)
                    otherAllies.Add((c.PositionX, c.PositionZ));
            }
            bool pincer = FFXIEnvironmentAndPhysicsSystem.IsFlankingPincerFormed(
                attacker.PositionX, attacker.PositionZ, target.PositionX, target.PositionZ, otherAllies);
            bool inWater = target.InWater || SampleArenaIsWater(target.PositionX, target.PositionZ);

            float attElev = attacker.ElevationY + (attacker.HasStatus(StatusEffectType.Float) ? 1.0f : 0f);
            float tgtElev = target.ElevationY + (target.HasStatus(StatusEffectType.Float) ? 1.0f : 0f);

            var adv = FFXIEnvironmentAndPhysicsSystem.EvaluateTacticalAdvantage(
                attacker.PositionX, attacker.PositionZ, attElev,
                target.PositionX, target.PositionZ, tgtElev, target.FacingYawDeg,
                pincer, inWater, attacker.MaxMeleeVerticalReach);

            // Personaliza as chances exatas de Crítico, Cabeça e faixa do Arco com os atributos reais (DEX/VIT/Ranged/Sneak)!
            var (minA, maxA) = FFXIEnvironmentAndPhysicsSystem.ComputeDirectionalBounds(adv.AttackArc, attacker.Dex);
            adv.ArcMinMultiplier = minA;
            adv.ArcMaxMultiplier = maxA;
            adv.EstimatedCritChance = FFXIEnvironmentAndPhysicsSystem.ComputeCritChance(
                adv.AttackArc, adv.HeightDelta, adv.IsFlankingPincer,
                attacker.Dex, target.Vit, 0f, attacker.SneakAttackReady);
            adv.EstimatedHeadshotChance = FFXIEnvironmentAndPhysicsSystem.ComputeHeadshotChance(
                adv.AttackArc, adv.HeightDelta, attacker.IsRangedArchetype,
                attacker.Dex, 0f, attacker.SneakAttackReady);
            return adv;
        }

        public float GetEffectiveAttackRange(FFXICombatant attacker, FFXICombatant target)
        {
            if (attacker == null) return 0f;
            if (target == null) return attacker.AttackRange;
            var adv = EvaluateTacticalAdvantage(attacker, target);
            // Terreno alto expande o alcance real (especialmente para Arqueiros, Rifles e Magos!)
            float bonusScale = attacker.IsRangedArchetype ? 1.0f : 0.25f;
            return Math.Max(1.5f, attacker.AttackRange + adv.EffectiveRangeBonusMeters * bonusScale);
        }

        public RealTimeTacticalCombatEngine(Random rng = null)
        {
            _rng = rng ?? new Random(119);
        }

        public void AddCombatant(FFXICombatant c)
        {
            if (c != null) Combatants.Add(c);
        }

        public FFXICombatant Get(string unitId) => Combatants.Find(c => c.UnitId == unitId);

        public bool IsVictory() => Combatants.Exists(c => c.IsPlayerTeam) && Combatants.TrueForAll(c => c.IsPlayerTeam || !c.IsAlive);
        public bool IsDefeat() => Combatants.Exists(c => !c.IsPlayerTeam) && Combatants.TrueForAll(c => !c.IsPlayerTeam || !c.IsAlive);

        public static float Distance2D(FFXICombatant a, FFXICombatant b)
        {
            if (a == null || b == null) return float.MaxValue;
            float dx = a.PositionX - b.PositionX;
            float dz = a.PositionZ - b.PositionZ;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static float ComputeYawTowards(float fromX, float fromZ, float toX, float toZ, float fallbackYaw)
        {
            float dx = toX - fromX;
            float dz = toZ - fromZ;
            if (dx * dx + dz * dz < 0.0001f) return fallbackYaw;
            return (float)(Math.Atan2(dx, dz) * (180.0 / Math.PI));
        }

        public void Engage(string attackerId, string targetId)
        {
            var a = Get(attackerId);
            var t = Get(targetId);
            if (a == null || t == null || !a.IsAlive || !t.IsAlive) return;
            a.IsEngaged = true;
            a.EngagedTargetId = targetId;
            a.FacingYawDeg = ComputeYawTowards(a.PositionX, a.PositionZ, t.PositionX, t.PositionZ, a.FacingYawDeg);
            a.AutoAttackTimer = 0.25f;
            a.GearSwap.SwapTo(EquipsetContext.TpEngaged, null, ref a.Tp);
            Log($"{a.Name} engajou {t.Name}!");
        }

        /// <summary>
        /// Movimentação livre 360° na arena fechada gastando Move Points (lei do FFT em mundo aberto).
        /// </summary>
        public bool TryMoveCombatant(string unitId, float dirX, float dirZ, float dt, out float distanceMoved)
        {
            distanceMoved = 0f;
            var u = Get(unitId);
            if (u == null || !u.IsAlive || dt <= 0f) return false;
            if (u.HasStatus(StatusEffectType.Stop) || u.HasStatus(StatusEffectType.Immobilize) ||
                u.HasStatus(StatusEffectType.Petrify) || u.HasStatus(StatusEffectType.Sleep) || u.HasStatus(StatusEffectType.Stun))
                return false;

            float mag = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
            if (mag < 0.001f) return false;

            float nx = dirX / mag;
            float nz = dirZ / mag;
            float desiredDist = u.MoveSpeedMetersPerSec * dt;
            float maxAffordable = u.MoveCostPerMeter > 0f ? (u.MovePoints / u.MoveCostPerMeter) : desiredDist;
            if (maxAffordable <= 0.005f) return false;

            float stepDist = Math.Min(desiredDist, maxAffordable);
            float nextX = u.PositionX + nx * stepDist;
            float nextZ = u.PositionZ + nz * stepDist;

            // Mantém dentro da Arena Fechada (círculo de raio ArenaRadius)
            float relX = nextX - ArenaCenterX;
            float relZ = nextZ - ArenaCenterZ;
            float radDist = (float)Math.Sqrt(relX * relX + relZ * relZ);
            if (radDist > ArenaRadius && radDist > 0.001f)
            {
                float clampScale = ArenaRadius / radDist;
                nextX = ArenaCenterX + relX * clampScale;
                nextZ = ArenaCenterZ + relZ * clampScale;
            }

            float actualDx = nextX - u.PositionX;
            float actualDz = nextZ - u.PositionZ;
            distanceMoved = (float)Math.Sqrt(actualDx * actualDx + actualDz * actualDz);
            if (distanceMoved <= 0.0001f) return false;

            // Lei FFT de Altura na Movimentação: bloqueia escalar paredão > JumpHeight (exceto com Float/Antigravidade!)
            float nextElev = TerrainMap != null || ElevationSampler != null ? SampleArenaElevation(nextX, nextZ) : u.ElevationY;
            float climbDelta = nextElev - u.ElevationY;
            bool isFloating = u.HasStatus(StatusEffectType.Float);
            if (!isFloating && climbDelta > u.JumpHeight + 0.05f)
            {
                distanceMoved = 0f;
                return false;
            }

            // Subir terreno inclinado consome +35% Move Points (exceto com Float/Antigravidade, que flutua sobre qualquer altura!)
            float slopeCostMult = (!isFloating && climbDelta > 0.05f) ? 1.35f : 1.0f;
            float mpCost = distanceMoved * u.MoveCostPerMeter * slopeCostMult;
            if (mpCost > u.MovePoints + 0.01f && u.MoveCostPerMeter > 0f)
            {
                float ratio = Math.Max(0f, u.MovePoints / Math.Max(0.001f, mpCost));
                nextX = u.PositionX + actualDx * ratio;
                nextZ = u.PositionZ + actualDz * ratio;
                distanceMoved *= ratio;
                mpCost = u.MovePoints;
                if (distanceMoved <= 0.0001f) return false;
                nextElev = TerrainMap != null || ElevationSampler != null ? SampleArenaElevation(nextX, nextZ) : u.ElevationY;
            }

            u.PositionX = nextX;
            u.PositionZ = nextZ;
            u.ElevationY = nextElev;
            if (TerrainMap != null) u.InWater = TerrainMap.IsInWater(u.PositionX, u.PositionZ);
            u.FacingYawDeg = ComputeYawTowards(0f, 0f, actualDx, actualDz, u.FacingYawDeg);
            u.MovePoints = Math.Max(0f, u.MovePoints - mpCost);
            u.MovedThisTick = true;

            // Andar cancela cast em andamento (regra clássica FFXI!)
            if (u.ActiveCast != null)
            {
                Log($"{u.Name} moveu-se e interrompeu a conjuração de {u.ActiveCast.SpellName}.");
                u.ActiveCast = null;
            }

            return true;
        }

        private bool MoveTowardsTarget(FFXICombatant mover, FFXICombatant target, float dt, float desiredRange)
        {
            float dist = Distance2D(mover, target);
            if (dist <= desiredRange) return false;
            float dx = target.PositionX - mover.PositionX;
            float dz = target.PositionZ - mover.PositionZ;
            float stepCap = Math.Min(dt, (dist - desiredRange + 0.05f) / Math.Max(0.5f, mover.MoveSpeedMetersPerSec));
            return TryMoveCombatant(mover.UnitId, dx, dz, stepCap, out _);
        }

        private bool MoveAwayFromTarget(FFXICombatant mover, FFXICombatant threat, float dt)
        {
            float dx = mover.PositionX - threat.PositionX;
            float dz = mover.PositionZ - threat.PositionZ;
            if (dx * dx + dz * dz < 0.01f) { dx = 1f; dz = 0f; }
            return TryMoveCombatant(mover.UnitId, dx, dz, dt, out _);
        }

        public void Tick(float dt)
        {
            if (dt <= 0f || IsTacticalPaused) return;

            // Contagem dos 3 rounds de unidades caídas (Lei FFT)
            _downedRoundTimer += dt;
            while (_downedRoundTimer >= SecondsPerDownedRound)
            {
                _downedRoundTimer -= SecondsPerDownedRound;
                AdvanceDownedCounters();
            }

            foreach (var c in Combatants)
            {
                if (!c.IsAlive) continue;

                c.MovedThisTick = false;
                c.Enmity.Tick(dt);
                c.SkillchainState.Tick(dt);
                TickStatuses(c, dt);
                if (!c.IsAlive) continue;

                if (c.AiActionCooldown > 0f)
                    c.AiActionCooldown = Math.Max(0f, c.AiActionCooldown - dt);

                // Stop / Petrify / Sleep / Stun congelam todas as ações e timers!
                if (c.HasStatus(StatusEffectType.Stop) || c.HasStatus(StatusEffectType.Petrify) ||
                    c.HasStatus(StatusEffectType.Sleep) || c.HasStatus(StatusEffectType.Stun))
                    continue;

                // Resolve magia em conjuração (Precast -> Midcast!)
                if (c.ActiveCast != null)
                {
                    c.ActiveCast.CastTimeRemaining -= dt;
                    if (c.ActiveCast.CastTimeRemaining <= 0f)
                    {
                        var cast = c.ActiveCast;
                        c.ActiveCast = null;
                        c.GearSwap.SwapTo(EquipsetContext.Midcast, null, ref c.Tp);
                        CastElementalMagic(c.UnitId, cast.TargetId, cast.Element, cast.BaseSpellDamage, cast.MpCost);
                        c.GearSwap.SwapTo(c.IsEngaged ? EquipsetContext.TpEngaged : EquipsetContext.Idle, null, ref c.Tp);
                    }
                    continue;
                }

                // 1. IA DOS MONSTROS: Sentidos de Aggro + Topo da Enmity + Perseguição de Ranged + TP Moves + Spike Flail
                if (!c.IsPlayerTeam)
                {
                    RunMonsterAiStep(c, dt);
                }
                // 2. IA DOS TRUSTS ALIADOS: Melee cola no monstro; Ranged/Magos mantêm distância; Tank segura Enmity
                else if (c.Role != TrustAiRole.PlayerControlled)
                {
                    RunTrustAiStep(c, dt);
                }

                // 3. CICLO SEMI-AUTO-ATTACK (Somente se estiver dentro do AttackRange real!)
                if (c.IsEngaged && !string.IsNullOrEmpty(c.EngagedTargetId))
                {
                    var target = Get(c.EngagedTargetId);
                    if (target == null || !target.IsAlive)
                    {
                        c.IsEngaged = false;
                        c.GearSwap.SwapTo(EquipsetContext.Idle, null, ref c.Tp);
                        continue;
                    }

                    float dist = Distance2D(c, target);
                    float effRange = GetEffectiveAttackRange(c, target);
                    var posAdv = EvaluateTacticalAdvantage(c, target);
                    bool canStrikeVertically = c.IsRangedArchetype || posAdv.CanMeleeReachVertically;
                    if (dist <= effRange + 0.05f && canStrikeVertically)
                    {
                        c.FacingYawDeg = ComputeYawTowards(c.PositionX, c.PositionZ, target.PositionX, target.PositionZ, c.FacingYawDeg);
                        float timeRate = c.HasStatus(StatusEffectType.Slow) ? 0.50f : (c.HasStatus(StatusEffectType.Haste) ? 1.25f : 1.0f);
                        c.AutoAttackTimer -= dt * timeRate;
                        if (c.AutoAttackTimer <= 0f)
                        {
                            ExecuteAutoAttack(c, target);
                            var delayRes = DelayAndHasteCalculator.Compute(c.WeaponDelay, c.Haste, c.IsDualWielding);
                            c.AutoAttackTimer = Math.Max(0.25f, delayRes.FinalDelaySeconds);
                        }
                    }
                }

                // 4. Regeneração cadenciada de Move Points quando parado (mais rápida em Idle)
                if (!c.MovedThisTick && c.MovePoints < c.MaxMovePoints)
                {
                    float regenMult = c.IsEngaged ? 0.70f : 1.25f;
                    c.MovePoints = Math.Min(c.MaxMovePoints, c.MovePoints + c.MoveRegenPerSecond * regenMult * dt);
                }
            }
        }

        private void EmitMonsterActionEvent(
            FFXICombatant monster,
            FFXICombatant target,
            string animationClip,
            string skillId = "",
            string vfxCueId = "",
            ElementType element = ElementType.Physical,
            bool isTelegraphStart = false)
        {
            if (monster == null || monster.IsPlayerTeam) return;
            PendingMonsterActionEvents.Add(new MonsterCombatActionEvent
            {
                MonsterUnitId = monster.UnitId,
                MonsterProfileId = monster.MonsterProfileId,
                TargetUnitId = target != null ? target.UnitId : "",
                SkillId = skillId ?? "",
                AnimationClip = animationClip ?? "Attack",
                VfxCueId = vfxCueId ?? "",
                Element = element,
                IsTelegraphStart = isTelegraphStart
            });
            if (PendingMonsterActionEvents.Count > 64)
                PendingMonsterActionEvents.RemoveAt(0);
        }

        private static float GetMonsterSkillCooldown(FFXICombatant monster, string skillId)
        {
            if (monster?.MonsterSkillCooldowns == null || string.IsNullOrEmpty(skillId)) return 0f;
            return monster.MonsterSkillCooldowns.TryGetValue(skillId, out float cd) ? cd : 0f;
        }

        private static void TickMonsterSkillCooldowns(FFXICombatant monster, float dt)
        {
            if (monster?.MonsterSkillCooldowns == null || monster.MonsterSkillCooldowns.Count == 0) return;
            var keys = new List<string>(monster.MonsterSkillCooldowns.Keys);
            foreach (var k in keys)
            {
                float next = monster.MonsterSkillCooldowns[k] - dt;
                if (next <= 0f) monster.MonsterSkillCooldowns.Remove(k);
                else monster.MonsterSkillCooldowns[k] = next;
            }
        }

        private static void ApplyOrRefreshStatus(FFXICombatant unit, StatusEffectType type, float duration)
        {
            if (unit == null || type == StatusEffectType.None || duration <= 0f) return;
            if (unit.Statuses == null) unit.Statuses = new List<ActiveStatusEffect>();
            var existing = unit.Statuses.Find(s => s.Type == type);
            if (existing != null)
                existing.RemainingSeconds = Math.Max(existing.RemainingSeconds, duration);
            else
                unit.Statuses.Add(new ActiveStatusEffect { Type = type, RemainingSeconds = duration });
        }

        private void RunMonsterAiStep(FFXICombatant monster, float dt)
        {
            TickMonsterSkillCooldowns(monster, dt);

            string topHate = monster.Enmity.GetTopHateUnitId(id => { var u = Get(id); return u != null && u.IsAlive; });
            if (!string.IsNullOrEmpty(topHate))
            {
                monster.EngagedTargetId = topHate;
                monster.IsEngaged = true;
            }
            else if (!monster.IsEngaged)
            {
                // Checa os 5 Sentidos dos Monstros (Visão, Som, Magia, Sangue <75% HP, Cheiro)
                foreach (var hero in Combatants)
                {
                    if (!hero.IsPlayerTeam || !hero.IsAlive) continue;
                    var (detected, sense) = FFXIEnvironmentAndPhysicsSystem.CheckMonsterAggroDetection(
                        monster.MonsterSenses,
                        monster.PositionX, monster.PositionZ, monster.FacingYawDeg,
                        hero.PositionX, hero.PositionZ,
                        hero.MaxHp > 0 ? (float)hero.CurrentHp / hero.MaxHp : 1f,
                        hero.IsSneaking,
                        hero.ActiveCast != null,
                        hero.InWater);
                    if (detected)
                    {
                        monster.Enmity.AddEnmity(hero.UnitId, 300f, 500f);
                        monster.EngagedTargetId = hero.UnitId;
                        monster.IsEngaged = true;
                        Log($"[Aggro · {sense}] {monster.Name} detectou {hero.Name}!");
                        break;
                    }
                }
            }

            if (!monster.IsEngaged || string.IsNullOrEmpty(monster.EngagedTargetId))
            {
                monster.AiState = MonsterAiState.PatrolIdle;
                return;
            }
            var target = Get(monster.EngagedTargetId);
            if (target == null || !target.IsAlive)
            {
                monster.AiState = MonsterAiState.PatrolIdle;
                return;
            }

            // 1. Resolve Telegrafia de Habilidade Especial em andamento (pausa o monstro para o jogador reagir!)
            if (monster.ActiveTelegraph != null)
            {
                monster.AiState = MonsterAiState.TelegraphingSkill;
                monster.FacingYawDeg = ComputeYawTowards(monster.PositionX, monster.PositionZ, target.PositionX, target.PositionZ, monster.FacingYawDeg);
                monster.ActiveTelegraph.RemainingSeconds -= dt;
                if (monster.ActiveTelegraph.RemainingSeconds <= 0f)
                {
                    var finishedTele = monster.ActiveTelegraph;
                    monster.ActiveTelegraph = null;
                    var teleTarget = Get(finishedTele.TargetUnitId);
                    if (teleTarget == null || !teleTarget.IsAlive) teleTarget = target;
                    ExecuteMonsterProfileSkill(monster, finishedTele.Skill, teleTarget);
                }
                return;
            }

            var prof = MonsterBattleCatalog.Get(monster.MonsterProfileId);
            float hpFrac = monster.MaxHp > 0 ? (float)monster.CurrentHp / monster.MaxHp : 1f;
            float dist = Distance2D(monster, target);

            // 2. Arquétipo FloatingEyeCaster (Olho Abissal): Void Blink se Melee colar <3.2m + busca Platô Elevado!
            if (prof != null && prof.Archetype == MonsterArchetypeKind.FloatingEyeCaster)
            {
                var blinkSkill = prof.Skills.Find(s => s.TargetKind == MonsterSkillTargetKind.BlinkToHighGround);
                if (blinkSkill != null && GetMonsterSkillCooldown(monster, blinkSkill.SkillId) <= 0f)
                {
                    FFXICombatant closeThreat = null;
                    foreach (var hero in Combatants)
                    {
                        if (!hero.IsPlayerTeam || !hero.IsAlive) continue;
                        if (Distance2D(monster, hero) <= blinkSkill.RangeMeters)
                        {
                            closeThreat = hero;
                            break;
                        }
                    }
                    if (closeThreat != null)
                    {
                        ExecuteMonsterProfileSkill(monster, blinkSkill, closeThreat);
                        return;
                    }
                }

                if (TerrainMap != null && monster.ElevationY < 1.5f)
                {
                    ArenaTerrainZone bestPlateau = FindBestHighGroundPlateauForEscape(monster, target);
                    if (bestPlateau != null)
                    {
                        monster.AiState = MonsterAiState.SeekingHighGround;
                        TryMoveCombatant(monster.UnitId, bestPlateau.CenterX - monster.PositionX, bestPlateau.CenterZ - monster.PositionZ, dt, out _);
                    }
                }
                else if (dist < 5.0f && monster.MovePoints > 1.0f)
                {
                    monster.AiState = MonsterAiState.SeekingHighGround;
                    MoveAwayFromTarget(monster, target, dt);
                }
                else if (dist > monster.AttackRange - 0.5f)
                {
                    monster.AiState = MonsterAiState.PursuingTarget;
                    MoveTowardsTarget(monster, target, dt, Math.Max(6.0f, monster.AttackRange - 1.5f));
                }
                else
                {
                    monster.AiState = hpFrac <= 0.35f ? MonsterAiState.EnragedPhase2 : MonsterAiState.PursuingTarget;
                }
                dist = Distance2D(monster, target);
            }
            else
            {
                monster.AiState = hpFrac <= 0.35f ? MonsterAiState.EnragedPhase2 : MonsterAiState.PursuingTarget;
                // Se o alvo (ex: Mago/Arqueiro) está longe ou no terreno alto, o monstro PERSEGUE (e contorna pela rampa se paredão bloquear)!
                var monsterAdvMove = EvaluateTacticalAdvantage(monster, target);
                bool canStrikeVertMove = monster.IsRangedArchetype || monsterAdvMove.CanMeleeReachVertically;
                if (dist > monster.AttackRange - 0.15f || !canStrikeVertMove)
                {
                    bool moved = MoveTowardsTarget(monster, target, dt, Math.Max(0.8f, monster.AttackRange - 0.3f));
                    if (!moved && TerrainMap != null)
                    {
                        ArenaTerrainZone bestRamp = null;
                        float bestScore = float.MaxValue;
                        foreach (var z in TerrainMap.Zones)
                        {
                            if (z.Kind != ArenaTerrainZoneKind.AccessRamp) continue;
                            float dx = z.RampEndX - target.PositionX;
                            float dz = z.RampEndZ - target.PositionZ;
                            float score = dx * dx + dz * dz;
                            if (score < bestScore) { bestScore = score; bestRamp = z; }
                        }
                        if (bestRamp != null)
                        {
                            float rampDist = (float)Math.Sqrt((bestRamp.RampStartX - monster.PositionX) * (bestRamp.RampStartX - monster.PositionX) +
                                                              (bestRamp.RampStartZ - monster.PositionZ) * (bestRamp.RampStartZ - monster.PositionZ));
                            float goalX = rampDist > 1.5f ? bestRamp.RampStartX : bestRamp.RampEndX;
                            float goalZ = rampDist > 1.5f ? bestRamp.RampStartZ : bestRamp.RampEndZ;
                            TryMoveCombatant(monster.UnitId, goalX - monster.PositionX, goalZ - monster.PositionZ, dt, out _);
                        }
                    }
                    dist = Distance2D(monster, target);
                }
            }

            var monsterAdv = EvaluateTacticalAdvantage(monster, target);
            bool canStrikeVert = monster.IsRangedArchetype || monsterAdv.CanMeleeReachVertically;

            // 3. Regra FFXI: Dragão/Wyrm com alvo principal nas COSTAS dispara SPIKE FLAIL!
            if (canStrikeVert && monster.HasTailSpikeFlail && monster.AiActionCooldown <= 0f && dist <= Math.Max(6.5f, monster.AttackRange + 2.5f))
            {
                var arc = FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc(
                    target.PositionX, target.PositionZ,
                    monster.PositionX, monster.PositionZ, monster.FacingYawDeg);
                if (arc == RelativeArc.Back)
                {
                    var flailSkill = prof?.Skills.Find(s => s.IsTailBackPunisher);
                    if (flailSkill != null && GetMonsterSkillCooldown(monster, flailSkill.SkillId) <= 0f)
                        ExecuteMonsterProfileSkill(monster, flailSkill, target);
                    else
                        ExecuteMonsterSpikeFlail(monster);
                    monster.AiActionCooldown = 8f;
                    return;
                }
            }

            // 4. Seleção Inteligente das 12 Habilidades Exclusivas de Batalha (Perfil de Monstro)
            if (prof != null && monster.AiActionCooldown <= 0f)
            {
                MonsterSkillDefinition chosen = SelectBestMonsterProfileSkill(monster, prof, target, dist, hpFrac, canStrikeVert);
                if (chosen != null)
                {
                    if (chosen.TelegraphSeconds > 0.01f)
                    {
                        monster.ActiveTelegraph = new PendingMonsterTelegraph
                        {
                            Skill = chosen,
                            TargetUnitId = target.UnitId,
                            RemainingSeconds = chosen.TelegraphSeconds
                        };
                        monster.AiState = MonsterAiState.TelegraphingSkill;
                        monster.FacingYawDeg = ComputeYawTowards(monster.PositionX, monster.PositionZ, target.PositionX, target.PositionZ, monster.FacingYawDeg);
                        if (!string.IsNullOrEmpty(chosen.TelegraphWarningText))
                            Log(chosen.TelegraphWarningText);
                        EmitMonsterActionEvent(monster, target, "Skill", chosen.SkillId, chosen.VfxCueId, chosen.Element, isTelegraphStart: true);
                    }
                    else
                    {
                        ExecuteMonsterProfileSkill(monster, chosen, target);
                    }
                    return;
                }
            }

            // 5. Fallback genérico FFXI de TP dos Monstros (para monstros sem perfil customizado):
            // abaixo de 25% HP dispara TP Move IMEDIATAMENTE ao atingir 1000 TP!
            bool below25Hp = hpFrac <= 0.25f;
            int tpThreshold = below25Hp ? 1000 : 1500;
            if (canStrikeVert && monster.Tp >= tpThreshold && dist <= monster.AttackRange + 2.0f && monster.AiActionCooldown <= 0f)
            {
                ExecuteMonsterTpMove(monster, target);
                monster.AiActionCooldown = below25Hp ? 2.5f : 5.0f;
            }
        }

        private ArenaTerrainZone FindBestHighGroundPlateauForEscape(FFXICombatant monster, FFXICombatant threat)
        {
            if (TerrainMap == null) return null;
            ArenaTerrainZone best = null;
            float bestScore = float.MinValue;
            foreach (var z in TerrainMap.Zones)
            {
                if (z.Kind != ArenaTerrainZoneKind.HighGroundPlateau) continue;
                float dxT = z.CenterX - threat.PositionX;
                float dzT = z.CenterZ - threat.PositionZ;
                float distFromThreat = (float)Math.Sqrt(dxT * dxT + dzT * dzT);
                float score = distFromThreat + z.ElevationY * 2.5f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = z;
                }
            }
            return best;
        }

        private MonsterSkillDefinition SelectBestMonsterProfileSkill(
            FFXICombatant monster,
            MonsterBattleProfile prof,
            FFXICombatant target,
            float dist,
            float hpFrac,
            bool canStrikeVert)
        {
            MonsterSkillDefinition best = null;
            int bestPriority = int.MinValue;

            foreach (var s in prof.Skills)
            {
                if (s.IsTailBackPunisher || s.TargetKind == MonsterSkillTargetKind.BlinkToHighGround) continue;
                if (hpFrac > s.TriggerBelowHpFraction) continue;
                if (monster.Tp < s.MinTpCost) continue;
                if (GetMonsterSkillCooldown(monster, s.SkillId) > 0f) continue;

                if (s.TargetKind != MonsterSkillTargetKind.SelfBuff)
                {
                    if (dist > s.RangeMeters + 0.5f) continue;
                    if (!s.IsMagical && !monster.IsRangedArchetype && !canStrikeVert) continue;
                }

                int priority = 10;
                if (s.TriggerBelowHpFraction <= 0.35f) priority = 100;       // Ultimates de Fase Crítica!
                else if (s.TargetKind == MonsterSkillTargetKind.SelfBuff) priority = 75; // Defesa/Cura tática!
                else if (s.TelegraphSeconds > 0f) priority = 50;             // Golpe assinatura telegrafado!
                else if (s.KnockbackMeters > 0f) priority = 35;

                if (priority > bestPriority)
                {
                    bestPriority = priority;
                    best = s;
                }
            }
            return best;
        }

        /// <summary>
        /// Dispara imediatamente uma habilidade catalogada de monstro (usado pela IA e disponível para testes determinísticos).
        /// </summary>
        public bool TryExecuteMonsterSkillNow(string monsterUnitId, string skillId, string targetUnitId = null)
        {
            var monster = Get(monsterUnitId);
            if (monster == null || !monster.IsAlive) return false;
            var prof = MonsterBattleCatalog.Get(monster.MonsterProfileId);
            var skill = prof?.Skills.Find(s => string.Equals(s.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            if (skill == null) return false;
            var target = !string.IsNullOrEmpty(targetUnitId)
                ? Get(targetUnitId)
                : Combatants.Find(c => c.IsPlayerTeam && c.IsAlive);
            ExecuteMonsterProfileSkill(monster, skill, target);
            return true;
        }

        private void ExecuteMonsterProfileSkill(FFXICombatant monster, MonsterSkillDefinition skill, FFXICombatant primaryTarget)
        {
            if (monster == null || skill == null || !monster.IsAlive) return;

            monster.Tp = Math.Max(0, monster.Tp - skill.MinTpCost);
            monster.MonsterSkillCooldowns[skill.SkillId] = skill.CooldownSeconds;
            monster.AiActionCooldown = Math.Max(2.2f, Math.Min(4.5f, skill.CooldownSeconds * 0.38f));
            var delayRes = DelayAndHasteCalculator.Compute(monster.WeaponDelay, monster.Haste, monster.IsDualWielding);
            monster.AutoAttackTimer = Math.Max(1.6f, delayRes.FinalDelaySeconds);

            EmitMonsterActionEvent(monster, primaryTarget, "Skill", skill.SkillId, skill.VfxCueId, skill.Element, isTelegraphStart: false);

            // A) Self Buffs embutidos (ex: Carapaça Férrea ou Overdrive Haste)
            if (skill.InflictsSelfStatus != StatusEffectType.None)
                ApplyOrRefreshStatus(monster, skill.InflictsSelfStatus, skill.SelfStatusDuration);
            if (skill.InflictsSelfStatus2 != StatusEffectType.None)
                ApplyOrRefreshStatus(monster, skill.InflictsSelfStatus2, skill.SelfStatusDuration);

            // B) Piscar Dimensional (Void Blink para Platô Elevado!)
            if (skill.TargetKind == MonsterSkillTargetKind.BlinkToHighGround)
            {
                float destX = -monster.PositionX * 0.7f;
                float destZ = -monster.PositionZ * 0.7f;
                var plateau = primaryTarget != null ? FindBestHighGroundPlateauForEscape(monster, primaryTarget) : null;
                if (plateau != null)
                {
                    destX = plateau.CenterX;
                    destZ = plateau.CenterZ;
                }
                else
                {
                    float len = (float)Math.Sqrt(destX * destX + destZ * destZ);
                    if (len < 1f) { destX = 8.0f; destZ = 2.5f; }
                    else { destX = destX / len * (ArenaRadius * 0.65f); destZ = destZ / len * (ArenaRadius * 0.65f); }
                }
                monster.PositionX = destX;
                monster.PositionZ = destZ;
                monster.ElevationY = SampleArenaElevation(destX, destZ);
                if (TerrainMap != null) monster.InWater = TerrainMap.IsInWater(destX, destZ);
                if (primaryTarget != null)
                    monster.FacingYawDeg = ComputeYawTowards(monster.PositionX, monster.PositionZ, primaryTarget.PositionX, primaryTarget.PositionZ, monster.FacingYawDeg);
                Log($"✨ [{skill.DisplayName}] {monster.Name} piscou dimensionalmente para ({destX:0.1}, {destZ:0.1} · Alt +{monster.ElevationY:0.1}m)!");
                return;
            }

            // C) Habilidade puramente de SelfBuff + Cura (ex: Carapaça Férrea)
            if (skill.TargetKind == MonsterSkillTargetKind.SelfBuff)
            {
                int heal = skill.SelfHealPercent > 0f ? Math.Max(40, (int)Math.Round(monster.MaxHp * skill.SelfHealPercent)) : 0;
                if (heal > 0) monster.CurrentHp = Math.Min(monster.MaxHp, monster.CurrentHp + heal);
                Log($"🛡 [{skill.DisplayName}] {monster.Name} reforçou sua defesa ({skill.InflictsSelfStatus}/{skill.InflictsSelfStatus2}, +{heal} HP)!");
                return;
            }

            // D) Coleta alvos atingidos (SingleTarget, FrontalCone, RadialAroundSelf)
            var targets = new List<FFXICombatant>();
            if (skill.TargetKind == MonsterSkillTargetKind.SingleTarget)
            {
                if (primaryTarget != null && primaryTarget.IsAlive)
                    targets.Add(primaryTarget);
            }
            else if (skill.TargetKind == MonsterSkillTargetKind.RadialAroundSelf)
            {
                float rad = Math.Max(skill.AoeRadiusMeters, skill.RangeMeters);
                foreach (var hero in Combatants)
                {
                    if (hero.IsPlayerTeam && hero.IsAlive && Distance2D(monster, hero) <= rad + 0.25f)
                        targets.Add(hero);
                }
            }
            else if (skill.TargetKind == MonsterSkillTargetKind.FrontalCone)
            {
                if (primaryTarget != null)
                    monster.FacingYawDeg = ComputeYawTowards(monster.PositionX, monster.PositionZ, primaryTarget.PositionX, primaryTarget.PositionZ, monster.FacingYawDeg);
                float rad = Math.Max(skill.RangeMeters, skill.AoeRadiusMeters);
                float fwdRad = monster.FacingYawDeg * (float)(Math.PI / 180.0);
                float fx = (float)Math.Sin(fwdRad);
                float fz = (float)Math.Cos(fwdRad);
                foreach (var hero in Combatants)
                {
                    if (!hero.IsPlayerTeam || !hero.IsAlive) continue;
                    float d = Distance2D(monster, hero);
                    if (d > rad + 0.25f) continue;
                    if (d < 1.2f) { targets.Add(hero); continue; }
                    float nx = (hero.PositionX - monster.PositionX) / d;
                    float nz = (hero.PositionZ - monster.PositionZ) / d;
                    float dot = nx * fx + nz * fz;
                    if (dot >= 0.35f) // Cone frontal de ~140°
                        targets.Add(hero);
                }
            }

            if (skill.IsTailBackPunisher)
                Log($"⚠ SPIKE FLAIL! {monster.Name} disparou {skill.DisplayName} punindo quem atacou pelas costas!");
            else
                Log($"⚡ [{skill.DisplayName}] {monster.Name} desencadeou técnica ({skill.Element}) em {targets.Count} alvo(s)!");

            foreach (var hero in targets)
            {
                if (!hero.IsAlive) continue;
                if (skill.Element == ElementType.Earth && hero.HasStatus(StatusEffectType.Float))
                {
                    Log($"ANTIGRAVIDADE (FLOAT)! {hero.Name} esquivou da técnica terrestre {skill.DisplayName}!");
                    continue;
                }

                float waterBonus = (skill.Element == ElementType.Lightning && hero.InWater) ? 1.30f : 1.0f;
                float resistMult = (hero.Resistances != null && skill.Element != ElementType.Physical)
                    ? Math.Max(0f, 1f - hero.Resistances.GetResistance(skill.Element) / 100f)
                    : 1.0f;
                int raw = resistMult <= 0.001f
                    ? 0
                    : Math.Max(45, (int)Math.Round(monster.WeaponDamage * skill.DamageMultiplier * waterBonus * resistMult));
                bool ignoreShadows = skill.IsMagical || skill.TargetKind != MonsterSkillTargetKind.SingleTarget;
                if (raw > 0)
                    ApplyDamage(monster, hero, raw, isPhysical: !skill.IsMagical, ignoreShadows: ignoreShadows);

                if (hero.IsAlive)
                {
                    if (skill.RequiresTargetFacingFront)
                    {
                        var heroView = FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc(
                            monster.PositionX, monster.PositionZ,
                            hero.PositionX, hero.PositionZ, hero.FacingYawDeg);
                        if (heroView == RelativeArc.Front)
                        {
                            ApplyOrRefreshStatus(hero, skill.InflictsStatus, skill.StatusDuration);
                            Log($"🗿 [OLHAR PETRIFICANTE] {hero.Name} encarou {monster.Name} de frente e sofreu {skill.InflictsStatus}!");
                        }
                        else
                        {
                            ApplyOrRefreshStatus(hero, StatusEffectType.Slow, skill.StatusDuration);
                            Log($"👁 {hero.Name} virou o rosto a tempo — evitou {skill.InflictsStatus} (sofreu apenas Slow)!");
                        }
                    }
                    else if (skill.InflictsStatus != StatusEffectType.None)
                    {
                        ApplyOrRefreshStatus(hero, skill.InflictsStatus, skill.StatusDuration);
                    }

                    if (skill.ManaDrain > 0)
                        hero.CurrentMp = Math.Max(0, hero.CurrentMp - skill.ManaDrain);
                    if (skill.TpDrain > 0)
                        hero.Tp = Math.Max(0, hero.Tp - skill.TpDrain);
                    if (skill.SelfHealPercent > 0f && skill.TargetKind != MonsterSkillTargetKind.SelfBuff)
                    {
                        int vampHeal = Math.Max(30, (int)Math.Round(monster.MaxHp * skill.SelfHealPercent));
                        monster.CurrentHp = Math.Min(monster.MaxHp, monster.CurrentHp + vampHeal);
                    }

                    if (skill.KnockbackMeters > 0.01f && hero.IsAlive)
                        ApplyPushDisplacementWithPhysics(monster, hero, skill.KnockbackMeters, isCriticalPush: false);
                }
            }
        }

        private void ExecuteMonsterSpikeFlail(FFXICombatant dragon)
        {
            dragon.Tp = Math.Max(0, dragon.Tp - 500);
            var delayRes = DelayAndHasteCalculator.Compute(dragon.WeaponDelay, dragon.Haste, dragon.IsDualWielding);
            dragon.AutoAttackTimer = Math.Max(1.8f, delayRes.FinalDelaySeconds);
            EmitMonsterActionEvent(dragon, null, "Skill", "ms_dragon_spike_flail", "mon_shock", ElementType.Physical);
            Log($"⚠ SPIKE FLAIL! {dragon.Name} chicoteou a cauda punindo quem atacou pelas costas!");
            foreach (var hero in Combatants)
            {
                if (!hero.IsPlayerTeam || !hero.IsAlive) continue;
                if (Distance2D(dragon, hero) <= 6.5f)
                {
                    int raw = Math.Max(80, (int)Math.Round(dragon.WeaponDamage * 2.4f));
                    ApplyDamage(dragon, hero, raw, isPhysical: true, ignoreShadows: false);
                }
            }
        }

        private void ExecuteMonsterTpMove(FFXICombatant monster, FFXICombatant primaryTarget)
        {
            float tpScale = 1.6f + ((Math.Min(3000, monster.Tp) - 1000) / 2000f) * 0.9f;
            monster.Tp = 0;
            var delayRes = DelayAndHasteCalculator.Compute(monster.WeaponDelay, monster.Haste, monster.IsDualWielding);
            monster.AutoAttackTimer = Math.Max(1.8f, delayRes.FinalDelaySeconds);
            int dmg = Math.Max(60, (int)Math.Round(monster.WeaponDamage * tpScale));
            EmitMonsterActionEvent(monster, primaryTarget, "Skill", "tp_move", "mon_shock", ElementType.Physical);
            Log($"⚠ [TP MOVE] {monster.Name} disparou {monster.MonsterTpMoveName} em {primaryTarget.Name}!");
            ApplyDamage(monster, primaryTarget, dmg, isPhysical: true, ignoreShadows: false);
        }

        private void ExecuteAutoAttack(FFXICombatant attacker, FFXICombatant target)
        {
            if (!attacker.IsPlayerTeam)
                EmitMonsterActionEvent(attacker, target, "Attack");
            var delayRes = DelayAndHasteCalculator.Compute(attacker.WeaponDelay, attacker.Haste, attacker.IsDualWielding);
            var adv = EvaluateTacticalAdvantage(attacker, target);
            var arc = adv.AttackArc;

            bool isSneakCrit = attacker.SneakAttackReady && arc == RelativeArc.Back;
            bool isTrick = attacker.TrickAttackReady;
            FFXICombatant trickAlly = isTrick ? FindAllyInFrontForTrickAttack(attacker, target) : null;

            // Vantagem real de Evasão/Acerto: atacar de baixo para cima contra Terreno Alto pode errar/ser esquivado!
            float hitChance = Math.Max(0.45f, Math.Min(1.0f, 1.0f + adv.HitChanceBonus - adv.TargetEvasionBonus));
            if (!isSneakCrit && hitChance < 0.999f && _rng.NextDouble() > hitChance)
            {
                Log($"[ESQUIVA · TERRENO ALTO] {target.Name} desviou do ataque de {attacker.Name} ({adv.SummaryTag})!");
                return;
            }

            // Rolagem randômica oficial e auditável: Frente/Lateral/Costas (%) + Crítico (% + Arremesso 1.5m/3.5m+ Monk!) + Dano na Cabeça (Headshot %)!
            var roll = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
            {
                AttackArc = arc,
                HeightDelta = adv.HeightDelta,
                IsFlankingPincer = adv.IsFlankingPincer,
                IsRangedOrPrecision = attacker.IsRangedArchetype,
                IsSneakBackGuaranteedCrit = isSneakCrit,
                IsMonkOrMartialArtist = attacker.EffectiveIsMonk,
                IsHeavyWeapon = attacker.IsTwoHanded || attacker.PhysicalWeaponType == PhysicalDamageType.Blunt,
                IsGiantBossTarget = target.HasTailSpikeFlail || target.MonsterFamily == MonsterFamilyKind.DragonOrWyrm,
                AttackerStr = attacker.Str,
                AttackerDex = attacker.Dex,
                TargetVit = target.Vit,
                TargetInWater = adv.TargetInWater
            }, _rng);
            LastImpactRoll = roll;
            LastCriticalKnockbackMeters = roll.CriticalKnockbackMeters;

            int baseDmg = FFXIDamageFormula.ComputePhysicalDamage(new PhysicalAttackParams
            {
                WeaponDamage = attacker.WeaponDamage,
                AttackerStr = attacker.Str,
                DefenderVit = target.Vit,
                AttackerAttack = attacker.Attack,
                DefenderDefense = target.Defense,
                AttackerLevel = attacker.Level,
                DefenderLevel = target.Level,
                WscBonus = isSneakCrit ? attacker.Dex : 0,
                FtpMultiplier = 1f,
                IsCritical = false, // Multiplicador randômico real do Crítico (135%–175%) vem de roll.CombinedCritHeadMultiplier!
                IsTwoHanded = attacker.IsTwoHanded
            }, _rng);

            float physTypeMult = FFXIEnvironmentAndPhysicsSystem.ComputePhysicalTypeMultiplier(attacker.PhysicalWeaponType, target.MonsterFamily);
            int finalDmg = Math.Max(1, (int)Math.Round(baseDmg * physTypeMult * roll.TotalMultiplier));

            if (isSneakCrit)
            {
                attacker.SneakAttackReady = false;
                Log($"SNEAK ATTACK! {attacker.Name} acertou {target.Name} ({finalDmg} dano · {roll.BreakdownTag})!");
            }
            else if (roll.IsHeadshot || roll.IsCritical)
            {
                Log($"[{roll.BreakdownTag}] {attacker.Name} atingiu {target.Name} ({finalDmg} dano)!");
            }
            if (isTrick) attacker.TrickAttackReady = false;

            ApplyDamage(attacker, target, finalDmg, isPhysical: true, ignoreShadows: false, redirectEnmityToAlly: trickAlly);
            if (roll.IsHeadshot && target.IsAlive)
                target.Tp = Math.Max(0, target.Tp - roll.HeadshotTpDrain);

            // Regra FFT/Planet Discover: Golpe Crítico físico arremessa o inimigo para trás (1.5m padrão | 3.5m+ Monk)!
            if (roll.CriticalKnockbackMeters > 0.01f && target.IsAlive)
                ApplyPushDisplacementWithPhysics(attacker, target, roll.CriticalKnockbackMeters, isCriticalPush: true);

            if (trickAlly != null)
                Log($"TRICK ATTACK! {attacker.Name} transferiu 100% da Enmity do golpe para {trickAlly.Name}!");

            attacker.Tp = Math.Min(DelayAndHasteCalculator.MaxTp, attacker.Tp + delayRes.FinalTpPerHit);
            // Regra FFXI: TP Feed reduzido por Subtle Blow (até 75%)!
            float subtleFactor = 1f - Math.Max(0f, Math.Min(75f, attacker.SubtleBlowPercent)) / 100f;
            int fedTp = Math.Max(5, (int)Math.Round(Math.Max(10, delayRes.FinalTpPerHit / 3f) * subtleFactor));
            target.Tp = Math.Min(DelayAndHasteCalculator.MaxTp, target.Tp + fedTp);
        }

        private FFXICombatant FindAllyInFrontForTrickAttack(FFXICombatant rogue, FFXICombatant enemy)
        {
            foreach (var ally in Combatants)
            {
                if (!ally.IsAlive || ally.IsPlayerTeam != rogue.IsPlayerTeam || ally.UnitId == rogue.UnitId) continue;
                if (FFXIEnvironmentAndPhysicsSystem.IsBehindAllyForTrickAttack(
                    rogue.PositionX, rogue.PositionZ, ally.PositionX, ally.PositionZ, enemy.PositionX, enemy.PositionZ))
                    return ally;
            }
            return null;
        }

        public SkillchainResolution ExecuteWeaponSkill(string attackerId, string targetId, string wsId)
        {
            var attacker = Get(attackerId);
            var target = Get(targetId);
            var ws = WeaponSkillCatalog.Get(wsId);
            if (attacker == null || target == null || ws == null || !attacker.IsAlive || !target.IsAlive)
                return default;
            if (attacker.Tp < DelayAndHasteCalculator.MinWsTp)
                return default;

            var adv = EvaluateTacticalAdvantage(attacker, target);
            float effRange = GetEffectiveAttackRange(attacker, target);
            float dist = Distance2D(attacker, target);
            if (dist > effRange + 1.2f)
            {
                Log($"{attacker.Name} está fora do alcance ({dist:0.1}m > {effRange:0.1}m) para usar {ws.Name}!");
                return default;
            }
            if (!attacker.IsRangedArchetype && ws.DamageType != WeaponSkillDamageType.Magical && !adv.CanMeleeReachVertically)
            {
                Log($"⚠ BLOQUEIO VERTICAL! {attacker.Name} (Alt {attacker.ElevationY:0.1}m) não alcança {target.Name} (Alt {target.ElevationY:0.1}m) em melee — suba pela rampa ou use ataque à distância!");
                return default;
            }

            var wsSet = attacker.GearSwap.GetSet(EquipsetContext.WeaponSkill);
            int effectiveTp = Math.Min(DelayAndHasteCalculator.MaxTp, attacker.Tp + wsSet.TpBonus);
            float ftp = ws.EvaluateFtp(effectiveTp);
            int wsc = ws.ComputeWsc(attacker.Str, attacker.Dex, attacker.Vit, attacker.Agi, attacker.Int, attacker.Mnd);

            var arc = adv.AttackArc;
            bool isSneakCrit = attacker.SneakAttackReady && arc == RelativeArc.Back;
            FFXICombatant trickAlly = attacker.TrickAttackReady ? FindAllyInFrontForTrickAttack(attacker, target) : null;
            attacker.SneakAttackReady = false;
            attacker.TrickAttackReady = false;

            // Rolagem randômica oficial de Direção (Frente/Lateral/Costas) + Crítico (c/ Arremesso 1.5m / 3.5m+ Monk!) + Cabeça (Headshot)!
            var roll = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
            {
                AttackArc = arc,
                HeightDelta = adv.HeightDelta,
                IsFlankingPincer = adv.IsFlankingPincer,
                IsRangedOrPrecision = attacker.IsRangedArchetype,
                IsSneakBackGuaranteedCrit = isSneakCrit,
                IsMonkOrMartialArtist = attacker.EffectiveIsMonk,
                IsHeavyWeapon = attacker.IsTwoHanded || attacker.PhysicalWeaponType == PhysicalDamageType.Blunt,
                IsGiantBossTarget = target.HasTailSpikeFlail || target.MonsterFamily == MonsterFamilyKind.DragonOrWyrm,
                AttackerStr = attacker.Str,
                AttackerDex = attacker.Dex,
                TargetVit = target.Vit,
                TargetInWater = adv.TargetInWater,
                IsMagicalSpell = ws.DamageType == WeaponSkillDamageType.Magical
            }, _rng);
            LastImpactRoll = roll;
            LastCriticalKnockbackMeters = roll.CriticalKnockbackMeters;

            int totalDmg = 0;
            for (int hit = 0; hit < Math.Max(1, ws.HitCount); hit++)
            {
                float hitFtp = (hit == 0 || ws.ReplicateFtpOnAllHits) ? ftp : 1.0f;
                int hitDmg = FFXIDamageFormula.ComputePhysicalDamage(new PhysicalAttackParams
                {
                    WeaponDamage = attacker.WeaponDamage,
                    AttackerStr = attacker.Str,
                    DefenderVit = target.Vit,
                    AttackerAttack = attacker.Attack,
                    DefenderDefense = target.Defense,
                    AttackerLevel = attacker.Level,
                    DefenderLevel = target.Level,
                    WscBonus = hit == 0 ? (wsc + (isSneakCrit ? attacker.Dex : 0)) : 0,
                    FtpMultiplier = hitFtp,
                    WeaponSkillDamageBonusPercent = wsSet.WeaponSkillDamageBonus,
                    IsCritical = false, // Multiplicador randômico real aplicado via roll.TotalMultiplier!
                    IsTwoHanded = attacker.IsTwoHanded
                }, _rng);
                totalDmg += hitDmg;
            }

            float physMult = ws.DamageType == WeaponSkillDamageType.Magical
                ? 1f
                : FFXIEnvironmentAndPhysicsSystem.ComputePhysicalTypeMultiplier(attacker.PhysicalWeaponType, target.MonsterFamily);
            totalDmg = Math.Max(1, (int)Math.Round(totalDmg * physMult * roll.TotalMultiplier));

            attacker.Tp = 0;
            ApplyDamage(attacker, target, totalDmg, isPhysical: ws.DamageType != WeaponSkillDamageType.Magical, ignoreShadows: true, redirectEnmityToAlly: trickAlly);
            if (roll.IsHeadshot && target.IsAlive)
                target.Tp = Math.Max(0, target.Tp - roll.HeadshotTpDrain);

            Log($"{attacker.Name} usou {ws.Name} em {target.Name} ({totalDmg} dano · {roll.BreakdownTag})!");

            // Regra FFT/Planet Discover: Weapon Skill Crítica física arremessa para trás (1.5m padrão | 3.5m+ Monk), podendo derrubar de platô ou bater na barreira!
            if (roll.CriticalKnockbackMeters > 0.01f && target.IsAlive)
                ApplyPushDisplacementWithPhysics(attacker, target, roll.CriticalKnockbackMeters, isCriticalPush: true);

            var scRes = SkillchainAndBurstEngine.ApplyWeaponSkillHit(
                target.SkillchainState, ws, totalDmg, attacker.HasAeonicAftermath);

            if (scRes.Formed)
            {
                ApplyDamage(attacker, target, scRes.BonusDamage, isPhysical: false, ignoreShadows: true);
                Log($"SKILLCHAIN [{scRes.ResultingSkillchain} Lv.{scRes.Level}]! +{scRes.BonusDamage} dano ({scRes.ChosenElement}) — Janela Magic Burst 10s aberta!");
            }

            attacker.GearSwap.SwapTo(EquipsetContext.TpEngaged, null, ref attacker.Tp);
            return scRes;
        }

        /// <summary>
        /// Inicia conjuração de magia usando Precast (Fast Cast até 80%) e trocando automaticamente para Midcast no disparo!
        /// </summary>
        public bool BeginCastElementalMagic(string casterId, string targetId, ElementType element, int baseSpellDmg, int mpCost, float baseCastSeconds, string spellName = null)
        {
            var caster = Get(casterId);
            var target = Get(targetId);
            if (caster == null || target == null || !caster.IsAlive || !target.IsAlive || caster.CurrentMp < mpCost)
                return false;
            if (caster.HasStatus(StatusEffectType.Silence)) return false;

            caster.GearSwap.SwapTo(EquipsetContext.Precast, null, ref caster.Tp);
            float effectiveCast = caster.GearSwap.ComputeEffectiveCastTime(baseCastSeconds);
            caster.ActiveCast = new PendingArenaSpellCast
            {
                TargetId = targetId,
                Element = element,
                BaseSpellDamage = baseSpellDmg,
                MpCost = mpCost,
                CastTimeRemaining = effectiveCast,
                SpellName = spellName ?? $"Magia {element}"
            };
            Log($"{caster.Name} iniciou Precast de {caster.ActiveCast.SpellName} ({effectiveCast:0.2}s)...");
            return true;
        }

        public int CastElementalMagic(string casterId, string targetId, ElementType element, int baseSpellDmg, int mpCost)
        {
            var caster = Get(casterId);
            var target = Get(targetId);
            if (caster == null || target == null || !caster.IsAlive || !target.IsAlive || caster.CurrentMp < mpCost)
                return 0;
            if (caster.HasStatus(StatusEffectType.Silence)) return 0;

            // Antigravidade (Float): flutua 1m acima do piso e é 100% imune a magias/ataques terrestres (Earth)!
            if (element == ElementType.Earth && target.HasStatus(StatusEffectType.Float))
            {
                Log($"ANTIGRAVIDADE (FLOAT)! {target.Name} flutuou 1m acima do piso — imune a dano de Terra!");
                return 0;
            }

            var adv = EvaluateTacticalAdvantage(caster, target);
            float spellRange = Math.Max(10.0f, caster.AttackRange) + adv.EffectiveRangeBonusMeters;
            float dist = Distance2D(caster, target);
            if (dist > spellRange + 0.5f)
            {
                Log($"{caster.Name} está fora do alcance mágico ({dist:0.1}m > {spellRange:0.1}m — suba um platô para ganhar +alcance!).");
                return 0;
            }

            caster.CurrentMp -= mpCost;
            var midSet = caster.GearSwap.GetSet(EquipsetContext.Midcast);
            bool isMb = SkillchainAndBurstEngine.CanMagicBurstWithElement(target.SkillchainState, element);
            float dayWeatherBonus = FFXIEnvironmentAndPhysicsSystem.ComputeDayAndWeatherBonus(element, CurrentDay, CurrentWeather);

            int dmg = FFXIDamageFormula.ComputeMagicalDamage(new MagicalAttackParams
            {
                BaseSpellDamage = baseSpellDmg,
                AttackerIntOrMnd = caster.Int,
                DefenderIntOrMnd = target.Int,
                IntMultiplier = 1.5f,
                MagicAttackBonus = caster.MagicAttackBonus,
                MagicDefenseBonus = target.MagicDefenseBonus,
                DayWeatherBonus = dayWeatherBonus,
                ElementalAffinity = 1.0f,
                IsMagicBurst = isMb,
                SkillchainStepCount = target.SkillchainState.StepCount,
                MagicBurstBonus1 = midSet.MagicBurstBonus1,
                MagicBurstBonus2 = midSet.MagicBurstBonus2
            });

            // Vantagem real de Altura na Magia (+8%/m até +30%; -8%/m até -20%) + Sinergia Água & Raio (+30%) + Resistência Elemental!
            float magicHeightMult = Math.Max(0.80f, Math.Min(1.30f, 1.0f + adv.HeightDelta * 0.08f));
            bool waterLightningSynergy = element == ElementType.Lightning && adv.TargetInWater;
            float waterSynergyMult = waterLightningSynergy ? 1.30f : 1.0f;
            float elemResistMult = (target.Resistances != null && element != ElementType.Physical)
                ? Math.Max(0f, 1f - target.Resistances.GetResistance(element) / 100f)
                : 1.0f;
            dmg = elemResistMult <= 0.001f
                ? 0
                : Math.Max(1, (int)Math.Round(dmg * magicHeightMult * waterSynergyMult * elemResistMult));

            if (dmg > 0)
                ApplyDamage(caster, target, dmg, isPhysical: false, ignoreShadows: true);
            string extraTag = waterLightningSynergy ? " · CONDUTIVIDADE ÁGUA+RAIO (+30%)!" : (adv.IsHighGround ? $" · TERRENO ALTO (+{adv.HeightDelta:0.1}m)" : "");
            Log(isMb
                ? $"MAGIC BURST! {caster.Name} lançou {element} em {target.Name} ({dmg} dano · Clima/Dia {dayWeatherBonus * 100f:+0;-0;0}%{extraTag})!"
                : $"{caster.Name} lançou magia {element} em {target.Name} ({dmg} dano{extraTag}).");
            return dmg;
        }

        // ==================== HABILIDADES TÁTICAS FFXI + ORÁCULO QUÂNTICO NA ARENA ====================
        public void CastUtsusemiShadows(string unitId, int shadowCount = 4)
        {
            var u = Get(unitId);
            if (u == null || !u.IsAlive) return;
            u.UtsusemiShadows = Math.Max(u.UtsusemiShadows, shadowCount);
            Log($"{u.Name} conjurou Utsusemi ({u.UtsusemiShadows} sombras de evasão)!");
        }

        public void ExecuteJumpEnmityReduction(string unitId, string targetId, bool isSuperJump)
        {
            var u = Get(unitId);
            var t = Get(targetId);
            if (u == null || t == null || !u.IsAlive || !t.IsAlive) return;
            if (isSuperJump)
            {
                t.Enmity.ResetEnmity(u.UnitId);
                Log($"{u.Name} executou SUPER JUMP — Enmity zerada em {t.Name}!");
            }
            else
            {
                t.Enmity.HalveEnmity(u.UnitId);
                Log($"{u.Name} executou HIGH JUMP — Enmity reduzida pela metade em {t.Name}!");
            }
        }

        /// <summary>
        /// Lei FFT de Empurrão &amp; Queda de Penhasco/Platô:
        /// Empurra o alvo na direção do impacto; se despencar >= 1.5m (sem Float), sofre 12% MaxHP por metro caído + perde 250 TP!
        /// Se cair na Poça d'Água, fica vulnerável a +30% Raio!
        /// </summary>
        public int ApplyKnockbackAndFallDamage(string attackerId, string targetId, float pushMeters = 3.5f)
        {
            var attacker = Get(attackerId);
            var target = Get(targetId);
            if (attacker == null || target == null || !attacker.IsAlive || !target.IsAlive) return 0;

            float dist = Distance2D(attacker, target);
            var adv = EvaluateTacticalAdvantage(attacker, target);
            if (dist > attacker.AttackRange + 1.5f)
            {
                Log($"{attacker.Name} precisa se aproximar para empurrar {target.Name} ({dist:0.1}m).");
                return 0;
            }
            if (!attacker.IsRangedArchetype && !adv.CanMeleeReachVertically)
            {
                Log($"⚠ BLOQUEIO VERTICAL! {attacker.Name} não alcança {target.Name} para empurrar.");
                return 0;
            }

            int impactDmg = Math.Max(30, (int)Math.Round(attacker.WeaponDamage * 0.70f * adv.DamageMultiplier));
            ApplyDamage(attacker, target, impactDmg, isPhysical: true, ignoreShadows: true);
            int extraPhysDmg = target.IsAlive
                ? ApplyPushDisplacementWithPhysics(attacker, target, pushMeters, isCriticalPush: false)
                : 0;
            if (extraPhysDmg == 0)
                Log($"💥 EMPURRÃO TÁTICO! {attacker.Name} empurrou {target.Name} {pushMeters:0.1}m ({impactDmg} dano).");

            return impactDmg + extraPhysDmg;
        }

        /// <summary>
        /// Aplica o deslocamento físico real de empurrão (seja por Golpe Crítico 1.5m / 3.5m+ Monk ou por habilidade [7] Empurrão):
        /// - Impacto na Barreira Fechada da Arena (Wall Slam: +6% MaxHP, cap 450)
        /// - Queda de Platô >= 1.5m (sem Float): 12% MaxHP por metro caído + -250 TP!
        /// - Queda no Riacho Energético (WaterPool -> vulnerável +30% Raio!)
        /// </summary>
        private int ApplyPushDisplacementWithPhysics(FFXICombatant attacker, FFXICombatant target, float pushMeters, bool isCriticalPush)
        {
            if (attacker == null || target == null || !target.IsAlive || pushMeters <= 0.01f) return 0;

            float dx = target.PositionX - attacker.PositionX;
            float dz = target.PositionZ - attacker.PositionZ;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.05f)
            {
                float rad = attacker.FacingYawDeg * (float)(Math.PI / 180.0);
                dx = (float)Math.Sin(rad);
                dz = (float)Math.Cos(rad);
                len = 1f;
            }
            dx /= len; dz /= len;

            float oldY = target.ElevationY;
            float nextX = target.PositionX + dx * pushMeters;
            float nextZ = target.PositionZ + dz * pushMeters;

            bool slammedArenaWall = false;
            float relX = nextX - ArenaCenterX;
            float relZ = nextZ - ArenaCenterZ;
            float radDist = (float)Math.Sqrt(relX * relX + relZ * relZ);
            if (radDist > ArenaRadius && radDist > 0.001f)
            {
                slammedArenaWall = (radDist - ArenaRadius) >= 0.35f;
                float clamp = ArenaRadius / radDist;
                nextX = ArenaCenterX + relX * clamp;
                nextZ = ArenaCenterZ + relZ * clamp;
            }

            target.PositionX = nextX;
            target.PositionZ = nextZ;
            float newY = TerrainMap != null || ElevationSampler != null ? SampleArenaElevation(nextX, nextZ) : oldY;
            target.ElevationY = newY;
            bool wasInWater = target.InWater;
            if (TerrainMap != null) target.InWater = TerrainMap.IsInWater(nextX, nextZ);

            int bonusDmg = 0;

            // 1. Queda de Platô (>= 1.5m sem Float)
            float drop = oldY - newY;
            if (drop >= 1.5f && !target.HasStatus(StatusEffectType.Float) && target.IsAlive)
            {
                int fallDmg = Math.Max(40, (int)Math.Round(target.MaxHp * 0.12f * drop));
                target.Tp = Math.Max(0, target.Tp - 250);
                target.CurrentHp = Math.Max(0, target.CurrentHp - fallDmg);
                bonusDmg += fallDmg;
                string src = isCriticalPush ? (attacker.EffectiveIsMonk ? "CRÍTICO DE MONK" : "GOLPE CRÍTICO") : "EMPURRÃO";
                Log($"⬇ QUEDA DE PLATÔ ({src})! {attacker.Name} arremessou {target.Name} {pushMeters:0.1}m — queda de {drop:0.1}m (-{fallDmg} HP · -250 TP)!");
                if (target.CurrentHp <= 0) HandleCombatantZeroHp(target);
            }

            // 2. Impacto na Barreira Fechada da Arena (Wall Slam!)
            if (slammedArenaWall && target.IsAlive)
            {
                int wallDmg = Math.Max(35, Math.Min(450, (int)Math.Round(target.MaxHp * 0.06f)));
                target.CurrentHp = Math.Max(0, target.CurrentHp - wallDmg);
                bonusDmg += wallDmg;
                Log($"💥 IMPACTO NA BARREIRA! {target.Name} foi arremessado contra a borda da arena (-{wallDmg} HP extra)!");
                if (target.CurrentHp <= 0) HandleCombatantZeroHp(target);
            }

            // 3. Queda no Riacho Energético (WaterPool)
            if (target.InWater && !wasInWater && target.IsAlive)
                Log($"💧 {target.Name} caiu no Riacho Energético — vulnerável a +30% dano de Raio!");

            return bonusDmg;
        }

        public bool CastQuantumRollback(string casterId, string allyId, float durationSeconds = 45f)
        {
            var c = Get(casterId);
            var ally = Get(allyId);
            if (c == null || ally == null || !c.IsAlive || !ally.IsAlive || c.CurrentMp < 26) return false;
            c.CurrentMp -= 26;
            ally.QuantumRollback.IsActive = true;
            ally.QuantumRollback.RemainingSeconds = durationSeconds;
            ally.QuantumRollback.SnapshotHp = ally.CurrentHp;
            ally.QuantumRollback.SnapshotMp = ally.CurrentMp;
            ally.QuantumRollback.SnapshotPosition = new TileCoord((int)Math.Round(ally.PositionX), (int)Math.Round(ally.PositionZ));
            Log($"⏳ ROLLBACK QUÂNTICO gravado em {ally.Name} (HP {ally.CurrentHp} · MP {ally.CurrentMp} · {durationSeconds:0}s)!");
            return true;
        }

        public void ApplyTimeSlowOrStop(string casterId, string targetId)
        {
            var t = Get(targetId);
            if (t == null || !t.IsAlive) return;
            if (t.HasStatus(StatusEffectType.Slow))
            {
                t.Statuses.RemoveAll(s => s.Type == StatusEffectType.Slow);
                t.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Stop, RemainingSeconds = 12f });
                Log($"⏱ TEMPO CONGELADO! {t.Name} escalou de Slow para STOP por múltiplos turnos!");
            }
            else
            {
                t.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 14f });
                Log($"⏱ {t.Name} sofreu SLOW (-50% velocidade temporal)!");
            }
        }

        private void ApplyDamage(
            FFXICombatant attacker,
            FFXICombatant target,
            int dmg,
            bool isPhysical,
            bool ignoreShadows = false,
            FFXICombatant redirectEnmityToAlly = null)
        {
            if (dmg < 0)
            {
                target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + (-dmg));
                return;
            }

            // Ninja Blink Tank (Utsusemi): absorve golpe físico com perda mínima de CE (-25) em vez de HP!
            if (isPhysical && !ignoreShadows && target.UtsusemiShadows > 0)
            {
                target.UtsusemiShadows--;
                if (!attacker.IsPlayerTeam && target.IsPlayerTeam)
                    attacker.Enmity.ApplyShadowLossPenalty(target.UnitId);
                Log($"[UTSUSEMI] Sombra de {target.Name} absorveu o ataque de {attacker.Name}! ({target.UtsusemiShadows} restantes)");
                return;
            }

            // GearSwap DT Set (-DT% até cap de -50%) + Protect/Shell (Leis FFT) + Carapaça Frontal de Monstro (ex: Paladino -28%!)
            float dtMult = target.GearSwap.ComputeActiveDamageTakenMultiplier();
            if (isPhysical && target.HasStatus(StatusEffectType.Protect)) dtMult *= 0.67f;
            if (!isPhysical && target.HasStatus(StatusEffectType.Shell)) dtMult *= 0.67f;
            if (isPhysical && !target.IsPlayerTeam && attacker != null && attacker != target)
            {
                var targetProf = MonsterBattleCatalog.Get(target.MonsterProfileId);
                if (targetProf != null && targetProf.FrontDamageMitigation > 0.01f)
                {
                    var hitArc = FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc(
                        attacker.PositionX, attacker.PositionZ,
                        target.PositionX, target.PositionZ, target.FacingYawDeg);
                    if (hitArc == RelativeArc.Front)
                        dtMult *= (1f - targetProf.FrontDamageMitigation);
                }
            }

            int mitigated = Math.Max(1, (int)Math.Round(dmg * dtMult));
            target.CurrentHp = Math.Max(0, target.CurrentHp - mitigated);
            if (!target.IsPlayerTeam && mitigated > 0 && target.CurrentHp > 0)
                EmitMonsterActionEvent(target, attacker, "Hit");

            string enmityOwnerId = redirectEnmityToAlly != null ? redirectEnmityToAlly.UnitId : attacker.UnitId;
            if (!target.IsPlayerTeam && attacker.IsPlayerTeam)
            {
                target.Enmity.AddEnmity(enmityOwnerId, mitigated * 0.45f, mitigated * 1.10f);
            }
            else if (target.IsPlayerTeam && !attacker.IsPlayerTeam)
            {
                attacker.Enmity.ApplyDamageTakenPenalty(target.UnitId, mitigated, target.MaxHp);
            }

            // Checa morte -> Rollback Quântico -> Reraise -> Caído 3 Rounds (Lei FFT!)
            if (target.CurrentHp <= 0)
                HandleCombatantZeroHp(target);
        }

        private void HandleCombatantZeroHp(FFXICombatant target)
        {
            // 1º: Rollback Quântico (Oráculo Quântico) rebobina HP/MP/Posição mantendo todo dano nos inimigos!
            if (target.QuantumRollback != null && target.QuantumRollback.IsActive)
            {
                target.QuantumRollback.IsActive = false;
                target.QuantumRollback.TriggersCount++;
                target.CurrentHp = Math.Max(1, Math.Min(target.MaxHp, target.QuantumRollback.SnapshotHp));
                target.CurrentMp = Math.Max(0, Math.Min(target.MaxMp, target.QuantumRollback.SnapshotMp));
                target.PositionX = target.QuantumRollback.SnapshotPosition.X;
                target.PositionZ = target.QuantumRollback.SnapshotPosition.Z;
                if (TerrainMap != null || ElevationSampler != null)
                {
                    target.ElevationY = SampleArenaElevation(target.PositionX, target.PositionZ);
                    if (TerrainMap != null) target.InWater = TerrainMap.IsInWater(target.PositionX, target.PositionZ);
                }
                target.Statuses.RemoveAll(s => PotionBuffSystem.IsDebuff(s.Type));
                Log($"⏪ ROLLBACK QUÂNTICO! {target.Name} voltou no tempo (HP {target.CurrentHp} · MP {target.CurrentMp}) mantendo TODO o dano nos inimigos!");
                return;
            }

            // 2º: Reraise
            if (target.HasStatus(StatusEffectType.Reraise))
            {
                target.Statuses.RemoveAll(s => s.Type == StatusEffectType.Reraise);
                target.CurrentHp = Math.Max(1, target.MaxHp / 2);
                Log($"BACKUP VITAL (RERAISE)! {target.Name} levantou com {target.CurrentHp} HP!");
                return;
            }

            // 3º: Lei FFT — 3 rounds caído antes de virar Cristal/Ossada
            target.IsDowned = true;
            target.DownedRoundsRemaining = 3;
            target.IsEngaged = false;
            target.ActiveTelegraph = null;
            if (!target.IsPlayerTeam)
                EmitMonsterActionEvent(target, null, "Death");
            Log($"{target.Name} caiu! Restam 3 rounds para reanimação (Lei FFT).");
        }

        private void AdvanceDownedCounters()
        {
            foreach (var c in Combatants)
            {
                if (!c.IsDowned || c.IsPermanentlyDead) continue;
                c.DownedRoundsRemaining--;
                if (c.DownedRoundsRemaining <= 0)
                {
                    c.IsDowned = false;
                    c.IsPermanentlyDead = true;
                    Log(c.IsPlayerTeam
                        ? $"CRISTALIZAÇÃO (FFT): {c.Name} tornou-se um Cristal de Éter na arena!"
                        : $"OSSADA: {c.Name} deixou restos de batalha na arena!");
                }
            }
        }

        private void TickStatuses(FFXICombatant u, float dt)
        {
            if (u.QuantumRollback != null && u.QuantumRollback.IsActive)
            {
                u.QuantumRollback.RemainingSeconds -= dt;
                if (u.QuantumRollback.RemainingSeconds <= 0f)
                    u.QuantumRollback.IsActive = false;
            }

            if (u.Statuses == null || u.Statuses.Count == 0) return;
            for (int i = u.Statuses.Count - 1; i >= 0; i--)
            {
                var s = u.Statuses[i];
                s.RemainingSeconds -= dt;
                s.TickTimer += dt;
                if (s.Type == StatusEffectType.Regen && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    u.CurrentHp = Math.Min(u.MaxHp, u.CurrentHp + Math.Max(10, u.MaxHp / 15));
                }
                else if (s.Type == StatusEffectType.Poison && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    int rawDot = Math.Max(10, u.MaxHp / 12);
                    int resistPct = u.Resistances != null ? u.Resistances.GetResistanceForStatus(StatusEffectType.Poison) : 0;
                    int dot = (int)Math.Round(rawDot * Math.Max(0f, 1f - resistPct / 100f));
                    u.CurrentHp = Math.Max(0, u.CurrentHp - dot);
                    if (u.CurrentHp <= 0) HandleCombatantZeroHp(u);
                }
                else if (s.Type == StatusEffectType.Burn && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    int rawDot = Math.Max(12, u.MaxHp / 16);
                    int resistPct = u.Resistances != null ? u.Resistances.GetResistanceForStatus(StatusEffectType.Burn) : 0;
                    int dot = (int)Math.Round(rawDot * Math.Max(0f, 1f - resistPct / 100f));
                    u.CurrentHp = Math.Max(0, u.CurrentHp - dot);
                    if (u.CurrentHp <= 0) HandleCombatantZeroHp(u);
                }

                if (s.RemainingSeconds <= 0f)
                {
                    bool wasDoom = s.Type == StatusEffectType.Doom;
                    u.Statuses.RemoveAt(i);
                    if (wasDoom && u.IsAlive)
                    {
                        u.CurrentHp = 0;
                        HandleCombatantZeroHp(u);
                    }
                }
            }
        }

        private void RunTrustAiStep(FFXICombatant trust, float dt)
        {
            var enemy = Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            if (enemy == null) return;

            if (!trust.IsEngaged)
                Engage(trust.UnitId, enemy.UnitId);

            // Posicionamento tático na Arena Livre 360°:
            // - Melee (Tank / DD) COLA no monstro!
            // - Ranged (Healer / Support / MagicBurster) mantém distância segura (~8m)!
            float dist = Distance2D(trust, enemy);
            if (trust.IsRangedArchetype || trust.Role == TrustAiRole.Healer || trust.Role == TrustAiRole.Support || trust.Role == TrustAiRole.MagicBurster)
            {
                if (dist < 5.5f && trust.MovePoints > 1.0f)
                    MoveAwayFromTarget(trust, enemy, dt);
                else if (dist > trust.AttackRange - 1.0f)
                    MoveTowardsTarget(trust, enemy, dt, trust.AttackRange - 2.0f);
            }
            else if (dist > trust.AttackRange - 0.25f)
            {
                MoveTowardsTarget(trust, enemy, dt, Math.Max(0.8f, trust.AttackRange - 0.35f));
            }

            if (trust.AiActionCooldown > 0f) return;

            switch (trust.Role)
            {
                case TrustAiRole.Tank:
                    if (enemy.Enmity.GetTopHateUnitId() != trust.UnitId)
                    {
                        enemy.Enmity.ApplyProvoke(trust.UnitId, 50f);
                        trust.AiActionCooldown = 6f;
                        Log($"[Trust Tank] {trust.Name} usou Provoke em {enemy.Name}!");
                    }
                    break;

                case TrustAiRole.Healer:
                    var injured = Combatants.Find(c => c.IsPlayerTeam && c.IsAlive && c.CurrentHp < c.MaxHp * 0.65f);
                    if (injured != null && trust.CurrentMp >= 30)
                    {
                        trust.CurrentMp -= 30;
                        int heal = Math.Max(150, trust.Mnd * 4);
                        injured.CurrentHp = Math.Min(injured.MaxHp, injured.CurrentHp + heal);
                        enemy.Enmity.AddEnmity(trust.UnitId, heal * 0.25f, heal * 0.50f);
                        trust.AiActionCooldown = 4f;
                        Log($"[Trust Healer] {trust.Name} curou {injured.Name} (+{heal} HP).");
                    }
                    break;

                case TrustAiRole.Support:
                    var leader = Combatants.Find(c => c.IsPlayerTeam && c.Role == TrustAiRole.PlayerControlled && c.IsAlive);
                    if (leader != null && leader.Haste.MagicHaste < 0.30f)
                    {
                        leader.Haste.MagicHaste = 0.30f;
                        trust.AiActionCooldown = 10f;
                        Log($"[Trust Support] {trust.Name} lançou Haste II (+30% Magic Haste) em {leader.Name}!");
                    }
                    break;

                case TrustAiRole.DamageDealer:
                    if (trust.Tp >= DelayAndHasteCalculator.MinWsTp && Distance2D(trust, enemy) <= trust.AttackRange + 1.0f)
                    {
                        ExecuteWeaponSkill(trust.UnitId, enemy.UnitId, trust.PreferredWeaponSkillId);
                        trust.AiActionCooldown = 2f;
                    }
                    break;

                case TrustAiRole.MagicBurster:
                    if (enemy.SkillchainState.IsMagicBurstOpen && trust.CurrentMp >= 40)
                    {
                        var elems = SkillchainAndBurstEngine.GetElementsForSkillchain(enemy.SkillchainState.LastFormedSkillchain);
                        if (elems.Length > 0)
                        {
                            CastElementalMagic(trust.UnitId, enemy.UnitId, elems[0], 420, 40);
                            trust.AiActionCooldown = 3.5f;
                        }
                    }
                    break;
            }
        }

        private void Log(string msg)
        {
            CombatLog.Add(msg);
            if (CombatLog.Count > 60) CombatLog.RemoveAt(0);
        }
    }
}
