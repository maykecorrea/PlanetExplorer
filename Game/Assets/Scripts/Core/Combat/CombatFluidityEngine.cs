using System;

namespace PlanetDiscover.Core.Combat
{
    public enum BufferedCombatActionKind
    {
        None = 0,
        BasicAttack = 1,
        SkillSlot = 2,
        RelicGenesis = 3,
        Dodge = 4
    }

    public enum CombatFlowRank
    {
        D = 0,
        C = 1,
        B = 2,
        A = 3,
        S = 4,
        SS = 5,
        ANU = 6
    }

    public struct BufferedCombatCommand
    {
        public BufferedCombatActionKind Kind;
        public int SlotIndex;
        public float TimeRemaining;
        public bool FromGamepad;

        public bool IsActive => Kind != BufferedCombatActionKind.None && TimeRemaining > 0.0001f;
    }

    public struct PerfectDodgeResult
    {
        public bool Triggered;
        public float TimeDilationScale;
        public float TimeDilationSeconds;
        public float SkillCooldownRefundSeconds;
        public int MpRestored;
        public float FlowGained;
        public float CounterWindowSeconds;
    }

    /// <summary>
    /// Motor puro (C# sem UnityEngine) de Fluidez AAA de Combate:
    /// - Input Buffer com TTL (0.38s) e prioridade (Esquiva > Relíquia > Skill > Básico) — elimina comandos perdidos;
    /// - Tolerância de recarga (0.25s) para enfileirar skills pressionadas um instante antes do CD zerar;
    /// - Janelas reais de Cancelamento (Recovery Cancel de ataque→skill e Emergency Dodge-Cancel);
    /// - Ritmo fluido de Weaving (Básico ↔ Skill não trava o ataque básico por 2.20s inteiros);
    /// - Soft-Lock aderente durante movimentação WASD lateral (sem cancelar perseguição à força do teste);
    /// - Esquiva Perfeita (Perfect Dodge) com micro dilatação temporal, devolução de CD/MP e janela de contra-ataque;
    /// - Medidor de Fluxo / Ritmo de Combate (D → C → B → A → S → SS → ANU).
    /// </summary>
    public sealed class CombatInputBuffer
    {
        public const float DefaultBufferTtlSeconds = 0.38f;
        public const float CooldownQueueToleranceSeconds = 0.25f;

        private BufferedCombatCommand _current;

        public BufferedCombatCommand Current => _current;
        public bool HasBufferedAction => _current.IsActive;
        public int BufferedSkillSlot => _current.IsActive && _current.Kind == BufferedCombatActionKind.SkillSlot ? _current.SlotIndex : -1;
        public bool HasBufferedDodge => _current.IsActive && _current.Kind == BufferedCombatActionKind.Dodge;
        public bool HasBufferedBasic => _current.IsActive && _current.Kind == BufferedCombatActionKind.BasicAttack;
        public bool HasBufferedRelic => _current.IsActive && _current.Kind == BufferedCombatActionKind.RelicGenesis;

        private static int PriorityOf(BufferedCombatActionKind kind)
        {
            switch (kind)
            {
                case BufferedCombatActionKind.Dodge: return 40;
                case BufferedCombatActionKind.RelicGenesis: return 30;
                case BufferedCombatActionKind.SkillSlot: return 20;
                case BufferedCombatActionKind.BasicAttack: return 10;
                default: return 0;
            }
        }

        public bool Queue(BufferedCombatActionKind kind, int slotIndex = -1, bool fromGamepad = false, float ttlSeconds = DefaultBufferTtlSeconds)
        {
            if (kind == BufferedCombatActionKind.None) return false;
            int incomingPrio = PriorityOf(kind);
            int currentPrio = _current.IsActive ? PriorityOf(_current.Kind) : 0;
            if (incomingPrio < currentPrio) return false;

            _current = new BufferedCombatCommand
            {
                Kind = kind,
                SlotIndex = slotIndex,
                TimeRemaining = Math.Max(0.08f, ttlSeconds),
                FromGamepad = fromGamepad
            };
            return true;
        }

        public void Tick(float dt)
        {
            if (!_current.IsActive || dt <= 0f) return;
            _current.TimeRemaining -= dt;
            if (_current.TimeRemaining <= 0f)
                Clear();
        }

        public bool TryConsume(BufferedCombatActionKind expected, out BufferedCombatCommand cmd)
        {
            if (_current.IsActive && _current.Kind == expected)
            {
                cmd = _current;
                Clear();
                return true;
            }
            cmd = default;
            return false;
        }

        public bool TryConsumeAny(out BufferedCombatCommand cmd)
        {
            if (_current.IsActive)
            {
                cmd = _current;
                Clear();
                return true;
            }
            cmd = default;
            return false;
        }

        public void Clear()
        {
            _current = default;
        }
    }

    public sealed class CombatFlowTracker
    {
        public const float ComboDecaySeconds = 5.5f;
        public const float PerfectDodgeCounterDuration = 2.4f;

        private float _flow01;
        private float _comboDecayTimer;
        private float _perfectDodgeWindowTimer;
        private float _weaveReadyTimer;
        private string _lastSkillId = "";
        private int _comboChain;
        private int _consecutiveWeaves;
        private int _perfectDodgesThisFight;

        public float Flow01 => _flow01;
        public float FlowPercent => _flow01 * 100f;
        public int ComboChain => _comboChain;
        public int ConsecutiveWeaves => _consecutiveWeaves;
        public int PerfectDodgesThisFight => _perfectDodgesThisFight;
        public bool IsPerfectDodgeCounterActive => _perfectDodgeWindowTimer > 0.001f;
        public float PerfectDodgeCounterRemaining => Math.Max(0f, _perfectDodgeWindowTimer);
        public bool IsWeaveBonusReady => _weaveReadyTimer > 0.001f;
        public float ComboDecayRemaining01 => _comboChain > 0 ? Math.Max(0f, Math.Min(1f, _comboDecayTimer / ComboDecaySeconds)) : 0f;

        public CombatFlowRank CurrentRank
        {
            get
            {
                float pct = FlowPercent;
                if (pct >= 94f) return CombatFlowRank.ANU;
                if (pct >= 80f) return CombatFlowRank.SS;
                if (pct >= 64f) return CombatFlowRank.S;
                if (pct >= 46f) return CombatFlowRank.A;
                if (pct >= 28f) return CombatFlowRank.B;
                if (pct >= 12f) return CombatFlowRank.C;
                return CombatFlowRank.D;
            }
        }

        public string CurrentRankLabel
        {
            get
            {
                switch (CurrentRank)
                {
                    case CombatFlowRank.ANU: return "ANU";
                    case CombatFlowRank.SS:  return "SS";
                    case CombatFlowRank.S:   return "S";
                    case CombatFlowRank.A:   return "A";
                    case CombatFlowRank.B:   return "B";
                    case CombatFlowRank.C:   return "C";
                    default:                 return "D";
                }
            }
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            if (_perfectDodgeWindowTimer > 0f)
                _perfectDodgeWindowTimer = Math.Max(0f, _perfectDodgeWindowTimer - dt);

            if (_weaveReadyTimer > 0f)
                _weaveReadyTimer = Math.Max(0f, _weaveReadyTimer - dt);

            if (_comboDecayTimer > 0f)
            {
                _comboDecayTimer -= dt;
                if (_comboDecayTimer <= 0f)
                {
                    _comboDecayTimer = 0f;
                    _comboChain = 0;
                    _consecutiveWeaves = 0;
                    _lastSkillId = "";
                }
            }

            // Smooth decay when idle out of chain
            float decayRate = _comboChain > 0 ? 0.015f : 0.085f;
            _flow01 = Math.Max(0f, _flow01 - decayRate * dt);
        }

        public void RegisterBasicHit(int comboStep, bool isCritical)
        {
            _comboChain++;
            _comboDecayTimer = ComboDecaySeconds;
            _weaveReadyTimer = 1.65f;
            float gain = 0.055f + (AttackTimingRules.IsFourHitFinisher(comboStep) ? 0.045f : 0f) + (isCritical ? 0.03f : 0f);
            _flow01 = Math.Min(1f, _flow01 + gain);
        }

        public void RegisterSkillCast(string skillId, bool isUltimate, bool cancelledRecovery)
        {
            _comboChain++;
            _comboDecayTimer = ComboDecaySeconds;
            bool distinctSkill = !string.IsNullOrEmpty(skillId) && !string.Equals(skillId, _lastSkillId, StringComparison.OrdinalIgnoreCase);
            _lastSkillId = skillId ?? "";

            bool weave = _weaveReadyTimer > 0.001f || cancelledRecovery;
            if (weave) _consecutiveWeaves++;
            _weaveReadyTimer = 0f;

            float gain = (isUltimate ? 0.22f : 0.11f)
                       + (distinctSkill ? 0.04f : 0f)
                       + (weave ? 0.05f : 0f)
                       + (IsPerfectDodgeCounterActive ? 0.08f : 0f);
            _flow01 = Math.Min(1f, _flow01 + gain);
        }

        public PerfectDodgeResult RegisterPerfectDodge()
        {
            _perfectDodgesThisFight++;
            _comboChain++;
            _comboDecayTimer = ComboDecaySeconds;
            _perfectDodgeWindowTimer = PerfectDodgeCounterDuration;
            _weaveReadyTimer = PerfectDodgeCounterDuration;
            _flow01 = Math.Min(1f, _flow01 + 0.24f);

            return new PerfectDodgeResult
            {
                Triggered = true,
                TimeDilationScale = 0.28f,
                TimeDilationSeconds = 0.24f,
                SkillCooldownRefundSeconds = 2.0f,
                MpRestored = 10,
                FlowGained = 24f,
                CounterWindowSeconds = PerfectDodgeCounterDuration
            };
        }

        public bool ConsumePerfectDodgeCounter()
        {
            if (!IsPerfectDodgeCounterActive) return false;
            _perfectDodgeWindowTimer = 0f;
            return true;
        }

        public void RegisterHeroDamaged()
        {
            _flow01 = Math.Max(0f, _flow01 - 0.14f);
            _consecutiveWeaves = 0;
        }

        public void Reset()
        {
            _flow01 = 0f;
            _comboDecayTimer = 0f;
            _perfectDodgeWindowTimer = 0f;
            _weaveReadyTimer = 0f;
            _lastSkillId = "";
            _comboChain = 0;
            _consecutiveWeaves = 0;
            _perfectDodgesThisFight = 0;
        }

        /// <summary>Reduz levemente o blend-in das animações conforme o Fluxo sobe (combate mais ágil e responsivo).</summary>
        public float ComputeAnimBlendSeconds(float baseBlend = 0.10f)
        {
            return Math.Max(0.045f, baseBlend * (1f - _flow01 * 0.42f));
        }

        /// <summary>Bônus de dano no contra-ataque após Esquiva Perfeita ou finisher de combo.</summary>
        public float ComputeFlowWeaveMultiplier(bool isFinisher, bool consumeCounter)
        {
            float m = 1f;
            if (isFinisher) m *= 1.28f;
            if (_flow01 >= 0.64f) m *= 1.06f; // Rank S+
            if (_flow01 >= 0.94f) m *= 1.06f; // Rank ANU
            if (consumeCounter && ConsumePerfectDodgeCounter()) m *= 1.25f;
            return m;
        }
    }

    /// <summary>
    /// Regras matemáticas puras de responsividade, cancelamento de animação, weaving e soft-lock.
    /// </summary>
    public static class CombatFluidityRules
    {
        public const float EarlyWindupDodgeCancelMaxSeconds = 0.16f;
        public const float PostSkillWeaveBasicCooldownFloor = 0.34f;
        public const float SoftLockMaxBreakDistanceMeters = 9.0f;
        public const float MinHitStopGapSeconds = 0.095f;
        public const float ComboFinisherDamageMultiplier = 1.28f;

        /// <summary>
        /// Permite cancelar a animação atual com Esquiva se o herói ainda está no início do windup (&lt;= 0.16s,
        /// antes do golpe conectar) OU se o impacto já passou (janela de recuperação).
        /// </summary>
        public static bool CanDodgeCancelTimedAction(bool timedActive, float elapsed, float impactSeconds, bool isCurrentActionDodge)
        {
            if (isCurrentActionDodge) return false;
            if (!timedActive) return true;
            return elapsed <= EarlyWindupDodgeCancelMaxSeconds || elapsed >= impactSeconds;
        }

        /// <summary>
        /// Permite cancelar a cauda de recuperação de um ataque básico com uma Skill assim que o impacto já ocorreu!
        /// </summary>
        public static bool CanSkillCancelBasicRecovery(bool timedActive, bool isBasicAction, float elapsed, float impactSeconds)
        {
            if (!timedActive) return true;
            if (!isBasicAction) return false;
            return elapsed >= impactSeconds + 0.02f;
        }

        /// <summary>
        /// Calcula o tempo restante do ataque básico logo após soltar uma skill: em vez de travar por 2.20s inteiros,
        /// libera uma janela curta de weaving (0.34s..0.52s) para emendar o próximo golpe básico com fluidez!
        /// </summary>
        public static float ComputePostSkillBasicCooldown(float fullBasicInterval, float flow01)
        {
            float clampedFlow = Math.Max(0f, Math.Min(1f, flow01));
            float weave = Math.Min(fullBasicInterval * 0.24f, 0.52f - clampedFlow * 0.18f);
            return Math.Max(PostSkillWeaveBasicCooldownFloor, weave);
        }

        /// <summary>
        /// Calcula a janela de combo garantindo que ela SEMPRE dure mais que o cooldown do ataque básico (+1.35s),
        /// corrigindo o bug em que o passo 2/3 do combo expirava antes do próximo golpe!
        /// </summary>
        public static float ComputeSafeComboWindowSeconds(float attackCooldownSeconds, float baseWindowSeconds = 1.45f)
        {
            return Math.Max(baseWindowSeconds, attackCooldownSeconds + 1.35f);
        }

        /// <summary>
        /// Corrige o bug do debuff Slow travando permanentemente _basicCd > 0:
        /// Slow desacelera a contagem regressiva apenas quando já existe cooldown ativo (> 0).
        /// </summary>
        public static float TickBasicCooldownWithHasteMultiplier(float currentCd, float dt, float hasteMultiplier)
        {
            if (currentCd <= 0f || dt <= 0f) return 0f;
            float speed = Math.Max(0.25f, Math.Min(2.5f, hasteMultiplier));
            return Math.Max(0f, currentCd - dt * speed);
        }

        /// <summary>
        /// Verifica se uma skill quase pronta (CD restante <= 0.25s) pode ser aceita pelo Input Buffer.
        /// </summary>
        public static bool IsWithinCooldownQueueTolerance(float cooldownRemainingSeconds)
        {
            return cooldownRemainingSeconds <= CombatInputBuffer.CooldownQueueToleranceSeconds;
        }

        /// <summary>
        /// Determina se o alvo em Soft-Lock deve continuar marcado enquanto o jogador se movimenta com WASD
        /// para flanquear/desviar sem precisar clicar no inimigo a cada passo.
        /// </summary>
        public static bool ShouldKeepSoftLockWhileMoving(bool targetAlive, float distanceMeters, bool manualEscapePressed)
        {
            if (manualEscapePressed || !targetAlive) return false;
            return distanceMeters <= SoftLockMaxBreakDistanceMeters;
        }
    }

    /// <summary>
    /// Fachada unificada do motor de fluidez de combate combinando <see cref="CombatInputBuffer"/>
    /// e <see cref="CombatFlowTracker"/> para consumo direto por controladores de cena (Fases 3–6).
    /// </summary>
    public sealed class CombatFluidityEngine
    {
        public CombatInputBuffer InputBuffer { get; } = new CombatInputBuffer();
        public CombatFlowTracker Flow { get; } = new CombatFlowTracker();

        public float Flow01 => Flow.Flow01;
        public CombatFlowRank CurrentRank => Flow.CurrentRank;
        public string CurrentRankLabel => Flow.CurrentRankLabel;
        public int ComboChain => Flow.ComboChain;

        public void Tick(float dt)
        {
            InputBuffer.Tick(dt);
            Flow.Tick(dt);
        }

        public void RegisterBasicHit(int comboStep, bool isCritical) => Flow.RegisterBasicHit(comboStep, isCritical);

        public void RegisterSkillCast(string skillId, bool isUltimate, bool cancelledRecovery)
            => Flow.RegisterSkillCast(skillId, isUltimate, cancelledRecovery);

        public PerfectDodgeResult RegisterPerfectDodge() => Flow.RegisterPerfectDodge();

        public void RegisterHeroDamaged() => Flow.RegisterHeroDamaged();

        public void Reset()
        {
            InputBuffer.Clear();
            Flow.Reset();
        }

        public float ComputeAnimBlendSeconds(float baseBlend = 0.10f) => Flow.ComputeAnimBlendSeconds(baseBlend);

        public float ComputeFlowWeaveMultiplier(bool isFinisher, bool consumeCounter)
            => Flow.ComputeFlowWeaveMultiplier(isFinisher, consumeCounter);
    }
}
