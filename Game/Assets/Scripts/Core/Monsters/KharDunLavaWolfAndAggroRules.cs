using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>Pose procedural quadrúpede do Lobo Vulcânico / Besta da Crosta (metros / graus).</summary>
    public struct LavaWolfGaitPose
    {
        public float BobY;
        public float PitchDeg;
        public float RollDeg;
        public float YawWobbleDeg;
        public float ForwardOffset;
        public float SinkY;
        public float ScalePulse;
    }

    /// <summary>
    /// Regras puras (sem Unity) do Lobo Vulcânico / Besta da Crosta (monster_besta_crosta):
    /// - Ranged de fogo: cospe bolas de fogo de longe (AttackRange = 11,5m) em vez de ficar parado ou tentar bater melee.
    /// - Habilidade Especial ativa: "Rajada de Magma" (3 projéteis de fogo + Queimadura a cada 7,5s).
    /// - Movimento procedural vivo de quadrúpede (respiração, galope elástico, recuo ao puxar ar e cuspe para frente, hit e morte)
    ///   para o FBX estático sem rig nunca parecer congelado.
    /// </summary>
    public static class KharDunLavaWolfRules
    {
        public const string WolfAssetId = "monster_besta_crosta";
        public const string WolfSpeciesId = "khardun_lava_wolf";
        public const string WolfDisplayName = "Lobo de Magma da Crosta";

        public const float MoveSpeedMetersPerSecond = 5.6f;
        public const float FireSpitAttackRangeMeters = 11.5f;
        public const float PreferredMinDistanceMeters = 5.2f;
        public const float FireSpitIntervalSeconds = 2.0f;
        public const float FireSpitWindupSeconds = 0.34f;
        public const float FireSpitTotalSeconds = 0.72f;
        public const float FireSpitProjectileSpeed = 16.5f;

        public const float MagmaBarrageCooldownSeconds = 7.5f;
        public const float MagmaBarrageDamageMultiplier = 1.30f;
        public const int MagmaBarrageProjectileCount = 3;
        public const float MagmaBarrageSpreadDeg = 14f;
        public const float MagmaBarrageBurnChance = 0.55f;

        public const float HitReactSeconds = 0.26f;
        public const float HitAttackSeconds = 0.05f;
        public const float DeathSeconds = 1.15f;

        private static bool Has(string s, string part) =>
            !string.IsNullOrEmpty(s) && s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Reconhece o Lobo Vulcânico / Besta da Crosta pelo nome do objeto, asset ou espécie.</summary>
        public static bool IsLavaWolfName(string nameOrSpecies)
        {
            if (string.IsNullOrEmpty(nameOrSpecies)) return false;
            return Has(nameOrSpecies, WolfAssetId)
                || Has(nameOrSpecies, "besta_crosta")
                || Has(nameOrSpecies, "lava_wolf")
                || Has(nameOrSpecies, "magma_stalker")
                || Has(nameOrSpecies, "lobo");
        }

        /// <summary>Retorna true quando a habilidade especial Rajada de Magma está pronta e o alvo está no alcance.</summary>
        public static bool ShouldCastMagmaBarrage(float skillCooldown, float targetDistance)
        {
            return skillCooldown <= 0f && targetDistance <= FireSpitAttackRangeMeters + 1.5f;
        }

        /// <summary>Inclinação do corpo na direção do passo (graus; + = nariz para baixo): leve à frente, para trás ao dar ré.</summary>
        public static float LocomotionLeanDeg(float localForwardSpeed, float maxSpeed)
        {
            if (maxSpeed <= 0.01f) return 0f;
            float u = localForwardSpeed / maxSpeed;
            u = u < -1f ? -1f : (u > 1f ? 1f : u);
            return u >= 0f ? 4.5f * u : 6.0f * u; // ré: traseiro abaixa e peito sobe (peso nas patas de trás)
        }

        public static LavaWolfGaitPose EvaluatePose(
            float time,
            float speed,
            float spitT,
            float hitT,
            float deathT,
            float size,
            bool combatAlert)
        {
            var p = new LavaWolfGaitPose { ScalePulse = 1f };
            float s = Math.Max(0.4f, size);
            float move = Clamp01(speed / MoveSpeedMetersPerSecond);

            // Respiração viva parada + galope elástico de lobo ao correr
            float breath = (float)Math.Sin(time * 3.1f);
            float gallopFreq = 8.5f + 5.5f * move;
            float gallop = (float)Math.Sin(time * gallopFreq);
            float gallopCos = (float)Math.Cos(time * gallopFreq);

            p.BobY = breath * 0.022f * s + Math.Abs(gallop) * 0.11f * s * move;
            p.PitchDeg = gallopCos * 11.5f * move + breath * 1.4f;
            p.RollDeg = (float)Math.Sin(time * gallopFreq * 0.5f) * 4.5f * move;
            p.YawWobbleDeg = (float)Math.Sin(time * gallopFreq * 0.5f) * 5.2f * move + (float)Math.Sin(time * 1.6f) * 2.2f * (1f - move);
            p.ScalePulse = 1f + breath * 0.014f;

            // Alerta em combate: postura de caça levemente agachada pronta para cuspir fogo
            if (combatAlert && spitT < 0f && hitT < 0f && deathT < 0f)
            {
                float still = 1f - move;
                float tension = (float)Math.Sin(time * 5.2f);
                p.BobY -= 0.04f * s * still;
                p.PitchDeg += (6.5f + tension * 2.0f) * still;
                p.ScalePulse += 0.018f * (0.5f + 0.5f * tension) * still;
            }

            // Cuspe de fogo / Rajada de Magma: puxa a cabeça e o peito para trás (windup) e projeta o focinho para frente!
            if (spitT >= 0f && spitT < FireSpitTotalSeconds)
            {
                if (spitT < FireSpitWindupSeconds)
                {
                    float u = Clamp01(spitT / FireSpitWindupSeconds);
                    float ease = u * u;
                    p.PitchDeg += -20f * ease;        // empina/puxa ar
                    p.BobY += 0.14f * s * ease;
                    p.ForwardOffset -= 0.18f * s * ease;
                    p.ScalePulse = 1f + 0.07f * ease; // peito inflamado de magma
                }
                else
                {
                    float releaseDur = Math.Max(0.05f, FireSpitTotalSeconds - FireSpitWindupSeconds);
                    float u = Clamp01((spitT - FireSpitWindupSeconds) / releaseDur);
                    float snap = u < 0.35f ? (u / 0.35f) : (1f - (u - 0.35f) / 0.65f);
                    p.PitchDeg += 16f * snap;         // joga cabeça para frente cuspindo fogo
                    p.ForwardOffset += 0.28f * s * snap;
                    p.BobY += 0.05f * s * snap;
                    p.ScalePulse = 1f + 0.04f * snap;
                }
            }

            // Recuo ao receber golpe
            if (hitT >= 0f && hitT < HitReactSeconds)
            {
                // entra em 0,05 s (antes: tranco de 0,29 m num quadro só — o corpo "pulava" e as patas eram replantadas)
                float u = hitT < HitAttackSeconds ? Smooth01(hitT / HitAttackSeconds)
                    : 1f - Clamp01((hitT - HitAttackSeconds) / (HitReactSeconds - HitAttackSeconds));
                p.ForwardOffset -= 0.22f * s * u;
                p.PitchDeg -= 12f * u;
                p.RollDeg += 11f * u;
            }

            // Morte: cai de lado e afunda
            if (deathT >= 0f)
            {
                float u = Clamp01(deathT / DeathSeconds);
                float fall = u < 0.55f ? (u / 0.55f) : 1f;
                p.RollDeg = 86f * fall * fall;
                p.PitchDeg = 8f * fall;
                p.BobY = 0f;
                p.SinkY = -0.35f * s * Math.Max(0f, (u - 0.45f) / 0.55f);
                p.ScalePulse = 1f;
            }

            return p;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Smooth01(float v) { v = Clamp01(v); return v * v * (3f - 2f * v); }
    }

    public enum EnemyPriorityTargetKind
    {
        None = 0,
        Hero = 1,
        Partner = 2,
        ExtraAlly = 3
    }

    /// <summary>
    /// Regra universal de prioridade da IA dos monstros (Herói e Aliados):
    /// 1º PRIORIDADE: Quem está batendo no monstro (ao tomar dano, vira NA HORA e foca no atacante!).
    /// 2º PRIORIDADE: Quem chegou mais próximo dele (se ninguém bateu ainda, avança no alvo vivo mais próximo — seja Herói ou Aliado!).
    /// </summary>
    public static class EnemyAggroPriorityRules
    {
        public const float RecentAttackerMemorySeconds = 6.0f;

        /// <summary>
        /// Escolhe o alvo prioritário do monstro em combate respeitando rigorosamente:
        /// 1º quem bateu nele recentemente (se estiver vivo);
        /// 2º quem está mais próximo entre Herói e Aliado vivos.
        /// </summary>
        public static EnemyPriorityTargetKind SelectCombatTarget(
            EnemyPriorityTargetKind lastAttacker,
            float lastAttackerRemainingSeconds,
            bool heroAlive,
            float heroDistance,
            bool partnerAlive,
            float partnerDistance)
        {
            if (!heroAlive && !partnerAlive) return EnemyPriorityTargetKind.None;

            // 1º Prioridade: quem está batendo nele (vira na hora e mantém foco enquanto estiver vivo na janela)
            if (lastAttackerRemainingSeconds > 0f)
            {
                if (lastAttacker == EnemyPriorityTargetKind.Partner && partnerAlive)
                    return EnemyPriorityTargetKind.Partner;
                if (lastAttacker == EnemyPriorityTargetKind.Hero && heroAlive)
                    return EnemyPriorityTargetKind.Hero;
            }

            // 2º Prioridade: quem chegou mais próximo dele (Herói ou Aliado)
            if (heroAlive && !partnerAlive) return EnemyPriorityTargetKind.Hero;
            if (partnerAlive && !heroAlive) return EnemyPriorityTargetKind.Partner;

            return partnerDistance < heroDistance
                ? EnemyPriorityTargetKind.Partner
                : EnemyPriorityTargetKind.Hero;
        }

        /// <summary>
        /// Escolhe o alvo prioritário entre Herói, Parceiro e 3º membro (ExtraAlly), respeitando:
        /// 1º quem bateu recentemente (se vivo);
        /// 2º o alvo vivo mais próximo.
        /// </summary>
        public static EnemyPriorityTargetKind SelectCombatTarget(
            EnemyPriorityTargetKind lastAttacker,
            float lastAttackerRemainingSeconds,
            bool heroAlive,
            float heroDistance,
            bool partnerAlive,
            float partnerDistance,
            bool extraAllyAlive,
            float extraAllyDistance)
        {
            if (!heroAlive && !partnerAlive && !extraAllyAlive) return EnemyPriorityTargetKind.None;

            if (lastAttackerRemainingSeconds > 0f)
            {
                if (lastAttacker == EnemyPriorityTargetKind.ExtraAlly && extraAllyAlive)
                    return EnemyPriorityTargetKind.ExtraAlly;
                if (lastAttacker == EnemyPriorityTargetKind.Partner && partnerAlive)
                    return EnemyPriorityTargetKind.Partner;
                if (lastAttacker == EnemyPriorityTargetKind.Hero && heroAlive)
                    return EnemyPriorityTargetKind.Hero;
            }

            return SelectClosestLivingTarget(
                heroAlive, heroDistance,
                partnerAlive, partnerDistance,
                extraAllyAlive, extraAllyDistance);
        }

        /// <summary>
        /// Em Idle, determina qual unidade viva (Herói ou Aliado) está mais próxima para percepção/avanço.
        /// </summary>
        public static EnemyPriorityTargetKind SelectClosestLivingTarget(
            bool heroAlive,
            float heroDistance,
            bool partnerAlive,
            float partnerDistance)
        {
            if (!heroAlive && !partnerAlive) return EnemyPriorityTargetKind.None;
            if (heroAlive && !partnerAlive) return EnemyPriorityTargetKind.Hero;
            if (partnerAlive && !heroAlive) return EnemyPriorityTargetKind.Partner;
            return partnerDistance < heroDistance
                ? EnemyPriorityTargetKind.Partner
                : EnemyPriorityTargetKind.Hero;
        }

        /// <summary>
        /// Em Idle, determina qual unidade viva (Herói, Parceiro ou 3º membro ExtraAlly) está mais próxima.
        /// </summary>
        public static EnemyPriorityTargetKind SelectClosestLivingTarget(
            bool heroAlive,
            float heroDistance,
            bool partnerAlive,
            float partnerDistance,
            bool extraAllyAlive,
            float extraAllyDistance)
        {
            EnemyPriorityTargetKind best = EnemyPriorityTargetKind.None;
            float bestDist = float.PositiveInfinity;

            if (heroAlive)
            {
                best = EnemyPriorityTargetKind.Hero;
                bestDist = heroDistance;
            }
            if (partnerAlive && (best == EnemyPriorityTargetKind.None || partnerDistance < bestDist))
            {
                best = EnemyPriorityTargetKind.Partner;
                bestDist = partnerDistance;
            }
            if (extraAllyAlive && (best == EnemyPriorityTargetKind.None || extraAllyDistance < bestDist))
            {
                best = EnemyPriorityTargetKind.ExtraAlly;
                bestDist = extraAllyDistance;
            }
            return best;
        }
    }
}
