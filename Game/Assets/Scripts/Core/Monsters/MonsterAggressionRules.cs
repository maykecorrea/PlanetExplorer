using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// IA agressiva estilo Diablo dos monstros comuns/Generais (pedido do Mayke): nada de zumbi lento.
    /// - Engaja em &lt; 0,2 s com o herói perto e já pode bater (golpe de oportunidade).
    /// - Bote (lunge): com o herói a até 4 m, avança rápido durante a antecipação e bate; todo golpe "acompanha"
    ///   o alvo um pouco (passo de entrada) — correr colado a 9 m/s não passa sem levar ao menos 1 golpe.
    /// - Arrancada para engajar (mais rápido que a corrida normal) quando longe.
    /// - Entre golpes, troca de flanco no anel em volta do alvo (cerco em grupo).
    /// O Boss caranguejo NÃO usa estas regras.
    /// </summary>
    public static class MonsterAggressionRules
    {
        /// <summary>Até esta distância o monstro dá o bote em vez de só perseguir.</summary>
        public const float LungeTriggerMeters = 4.5f;
        /// <summary>Antecipação do bote (mais curta que o golpe parado, ainda legível).</summary>
        public const float LungeImpactSeconds = MonsterAttackRules.LungeImpactSeconds;
        public const float LungeSpeed = 10f;
        public const float LungeMaxMeters = 2.6f;
        /// <summary>Passo de entrada do golpe parado (acompanha quem tenta sair, sem colar peito a peito).</summary>
        public const float StepInMaxMeters = 0.90f;
        /// <summary>Não avança mais que isto para dentro do alvo (mantém folga natural de espada/garra).</summary>
        public const float StrikeStopMeters = 1.75f;
        public const float LungeCooldownSeconds = 2.2f;
        /// <summary>O bote pode sair um pouco antes do fim da recarga normal.</summary>
        public const float LungeCdSlackSeconds = 0.3f;
        /// <summary>Fator do raio corporal usado na varredura física antes do bote.</summary>
        public const float LungeSafeBodyRadiusFactor = 0.82f;

        /// <summary>Arrancada: longe do alvo, corre 35% mais rápido.</summary>
        public const float SprintBeyondMeters = 5f;
        public const float SprintMultiplier = 1.35f;

        /// <summary>Troca de flanco entre golpes (radianos no anel em volta do alvo).</summary>
        public const float FlankStepRadians = 0.6f;
        public const float MaxFlankOffsetRadians = 1.1f;

        /// <summary>Alcance de resolução do golpe = AttackRange + esta folga (igual ao combate).</summary>
        public const float DodgeExtraMeters = 0.6f;

        public static float ChaseSpeed(float baseSpeed, float distanceToTarget) =>
            distanceToTarget > SprintBeyondMeters ? baseSpeed * SprintMultiplier : baseSpeed;

        public static bool CanStrikeInPlace(float distance, float attackRange, float attackCd) =>
            distance <= attackRange && attackCd <= 0f;

        public static bool ShouldLunge(float distance, float attackRange, float attackCd, float lungeCd) =>
            distance > attackRange && distance <= LungeTriggerMeters && attackCd <= LungeCdSlackSeconds && lungeCd <= 0f;

        /// <summary>Só autoriza o bote quando o corredor comporta o corpo inteiro do monstro até o alvo.</summary>
        public static bool ShouldLungeSafe(float distance, float attackRange, float attackCd, float lungeCd, bool hasBodyClearLunge) =>
            hasBodyClearLunge && ShouldLunge(distance, attackRange, attackCd, lungeCd);

        /// <summary>
        /// Distância mínima centro-a-centro durante o passo de entrada / bote para o bicho bater no alcance natural
        /// da arma/garra sem colar peito com peito nem invadir o corpo do alvo.
        /// </summary>
        public static float PreferredStrikeStopMeters(float attackRange, float enemyRadius, float targetRadius)
        {
            float byBody = Math.Max(0f, enemyRadius) + Math.Max(0f, targetRadius) + 0.85f;
            float byRange = Math.Max(0f, attackRange) * 0.72f;
            float stop = Math.Max(StrikeStopMeters, Math.Max(byBody, byRange));
            return attackRange > 0.25f ? Math.Min(stop, attackRange - 0.20f) : stop;
        }

        /// <summary>Quanto andar neste quadro do golpe na direção do alvo (m).</summary>
        public static float StrikeStepMeters(float distance, float traveled, float maxTravel, float dt) =>
            StrikeStepMeters(distance, traveled, maxTravel, dt, StrikeStopMeters);

        /// <summary>Quanto andar neste quadro do golpe respeitando uma distância mínima de parada personalizada (m).</summary>
        public static float StrikeStepMeters(float distance, float traveled, float maxTravel, float dt, float stopMeters)
        {
            float stop = Math.Max(StrikeStopMeters, stopMeters);
            if (dt <= 0f || distance <= stop || traveled >= maxTravel) return 0f;
            float s = LungeSpeed * dt;
            if (s > distance - stop) s = distance - stop;
            if (s > maxTravel - traveled) s = maxTravel - traveled;
            return s < 0f ? 0f : s;
        }

        public static bool StrikeConnects(float distanceAtImpact, float attackRange) =>
            distanceAtImpact <= attackRange + DodgeExtraMeters;

        /// <summary>Próximo deslocamento de flanco (alterna o lado, limitado).</summary>
        public static float NextFlankOffset(float current, int sign)
        {
            float n = current + FlankStepRadians * (sign >= 0 ? 1f : -1f);
            if (n > MaxFlankOffsetRadians) n = MaxFlankOffsetRadians - FlankStepRadians;
            if (n < -MaxFlankOffsetRadians) n = -MaxFlankOffsetRadians + FlankStepRadians;
            return n;
        }

        /// <summary>
        /// Simulação 2D determinística (as MESMAS regras do controlador): herói passa em linha reta a
        /// <paramref name="heroSpeed"/> m/s, passando a <paramref name="closestApproach"/> m de um monstro parado de costas.
        /// Retorna o tempo do 1º golpe que acerta, ou -1 se passou ileso.
        /// </summary>
        public static float SimulateRunPast(float closestApproach, float heroSpeed, MonsterSenseProfile senses,
            float attackRange, float baseMoveSpeed, float attackInterval, float strikeImpactSeconds, float senseStartPhase = SenseIntervalWorstCase)
        {
            const float dt = 1f / 60f;
            float hx = -25f, hz = closestApproach, mx = 0f, mz = 0f, yaw = 180f; // de costas para a trajetória
            float sense = senseStartPhase, attackCd = 0f, lungeCd = 0f, windup = -1f, traveled = 0f, maxTravel = 0f, t = 0f;
            bool engaged = false;
            while (hx < 25f)
            {
                hx += heroSpeed * dt; t += dt;
                float dx = hx - mx, dz = hz - mz, d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (!engaged)
                {
                    sense -= dt;
                    if (sense > 0f) continue;
                    sense = MonsterPerceptionRules.SenseIntervalSeconds;
                    bool prox = MonsterPerceptionRules.InProximity(senses, mx, mz, hx, hz);
                    bool sees = MonsterPerceptionRules.Sees(senses, mx, mz, yaw, hx, hz, true, false);
                    if (MonsterPerceptionRules.NextAwareness(MonsterAwareness.Unaware, senses, d, prox, sees, 0f, 0f) == MonsterAwareness.Engaged)
                    { engaged = true; attackCd = 0f; }
                    continue;
                }
                yaw = MonsterPerceptionRules.TurnTowardsYaw(yaw, MonsterPerceptionRules.YawTo(mx, mz, hx, hz), dt);
                attackCd -= dt; lungeCd -= dt;
                if (windup >= 0f)
                {
                    windup -= dt;
                    float s = StrikeStepMeters(d, traveled, maxTravel, dt);
                    if (s > 0f) { mx += dx / d * s; mz += dz / d * s; traveled += s; }
                    if (windup < 0f)
                    {
                        float ex = hx - mx, ez = hz - mz;
                        if (StrikeConnects((float)Math.Sqrt(ex * ex + ez * ez), attackRange)) return t;
                    }
                    continue;
                }
                if (CanStrikeInPlace(d, attackRange, attackCd))
                { windup = strikeImpactSeconds; maxTravel = StepInMaxMeters; traveled = 0f; attackCd += attackInterval; }
                else if (ShouldLunge(d, attackRange, attackCd, lungeCd))
                { windup = LungeImpactSeconds; maxTravel = LungeMaxMeters; traveled = 0f; attackCd = attackInterval; lungeCd = LungeCooldownSeconds; }
                else
                {
                    float sp = ChaseSpeed(baseMoveSpeed, d) * dt;
                    float room = d - attackRange * 0.8f;
                    if (room > 0f) { if (sp > room) sp = room; mx += dx / d * sp; mz += dz / d * sp; }
                }
            }
            return -1f;
        }

        /// <summary>Pior caso dos sentidos: o tique acabou de passar.</summary>
        public const float SenseIntervalWorstCase = MonsterPerceptionRules.SenseIntervalSeconds;
    }
}
