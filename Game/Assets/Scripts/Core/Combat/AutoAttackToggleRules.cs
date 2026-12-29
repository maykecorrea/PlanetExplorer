using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>Candidato a alvo do modo Ataque Automático (botão da espada cósmica no HUD).</summary>
    public struct AutoAttackCandidate
    {
        public int Index;
        public float X, Z;
        public float BodyRadius;
        public bool Targetable;
        public bool Reachable;
        public bool Engaged;
        public bool PassiveNeutral;
        public bool IsPriorityTarget;

        public AutoAttackCandidate(int index, float x, float z, float bodyRadius, bool targetable)
            : this(index, x, z, bodyRadius, targetable, reachable: true, engaged: false, passiveNeutral: false, isPriorityTarget: false) { }

        public AutoAttackCandidate(int index, float x, float z, float bodyRadius, bool targetable, bool reachable, bool engaged, bool passiveNeutral)
            : this(index, x, z, bodyRadius, targetable, reachable, engaged, passiveNeutral, isPriorityTarget: false) { }

        public AutoAttackCandidate(int index, float x, float z, float bodyRadius, bool targetable, bool reachable, bool engaged, bool passiveNeutral, bool isPriorityTarget)
        {
            Index = index;
            X = x;
            Z = z;
            BodyRadius = bodyRadius;
            Targetable = targetable;
            Reachable = reachable;
            Engaged = engaged;
            PassiveNeutral = passiveNeutral;
            IsPriorityTarget = isPriorityTarget;
        }
    }

    /// <summary>O que o modo Ataque Automático faz neste quadro.</summary>
    public enum AutoAttackDecision
    {
        /// <summary>Modo desligado, herói morto, área segura ou pausado pelo movimento manual: não age.</summary>
        Inactive = 0,
        /// <summary>Mantém o alvo atual (ainda vivo, alcançável e dentro da coleira).</summary>
        KeepTarget = 1,
        /// <summary>Troca para o candidato devolvido (mais próximo e alcançável dentro do raio de agressão).</summary>
        Acquire = 2,
        /// <summary>Nenhum hostil alcançável no raio: fica parado esperando.</summary>
        Wait = 3
    }

    /// <summary>
    /// Regras puras do modo ATAQUE AUTOMÁTICO (toggle do botão da espada no HUD, t812u):
    /// ligado, o herói controlado engaja sozinho apenas hostis reais, alcançáveis e próximos (6,5 m; coleira de 10 m),
    /// priorizando quem já está atacando o grupo e alvos prioritários (ex.: Coletor Dourado / Golden Goblin),
    /// ignorando entidades passivas/neutras (ex.: NPCs neutros) e alvos bloqueados por paredes/abismos/desnível vertical.
    /// Movimento manual (WASD/setas/gamepad) solta alvos auto-adquiridos e pausa o modo até o herói parar por
    /// <see cref="ResumeIdleSeconds"/>. Sem dependência de UnityEngine.
    /// </summary>
    public static class AutoAttackToggleRules
    {
        /// <summary>Raio tático curto (6,5 m, até a superfície do corpo) em que um hostil alcançável é escolhido no Ataque Automático.</summary>
        public const float AggroRadiusMeters = 6.5f;
        /// <summary>Coleira tática (10 m, até a superfície): alvo auto-adquirido além disso é solto imediatamente.</summary>
        public const float LeashMeters = 10.0f;
        /// <summary>Tempo parado (s) depois do movimento manual para o modo retomar.</summary>
        public const float ResumeIdleSeconds = 0.55f;
        /// <summary>Cooldown (s) para ignorar um alvo que não possui caminho andável ou travou o herói.</summary>
        public const float UnreachableCooldownSeconds = 6f;
        /// <summary>Desnível vertical máximo (3 m) aceito para aquisição automática de alvo.</summary>
        public const float MaxVerticalDeltaMeters = 3.0f;
        /// <summary>Bônus de prioridade (m) para inimigos já engajados em combate contra inimigos passivos/patrulhando.</summary>
        public const float EngagedPriorityBonusMeters = 2.5f;
        /// <summary>Bônus de prioridade (m) para alvos prioritários/jackpot (ex.: Coletor Dourado / Golden Goblin).</summary>
        public const float JackpotPriorityBonusMeters = 3.0f;
        public const string PrefKey = "pd.combat.autoAttackToggle";

        public static float SurfaceDistance(float fromX, float fromZ, float cx, float cz, float bodyRadius)
        {
            float dx = cx - fromX, dz = cz - fromZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz) - Math.Max(0f, bodyRadius);
            return d < 0f ? 0f : d;
        }

        /// <summary>Desnível vertical entre dois pontos está dentro do limite tático <see cref="MaxVerticalDeltaMeters"/>?</summary>
        public static bool HasVerticalDeltaOk(float yA, float yB) => Math.Abs(yA - yB) <= MaxVerticalDeltaMeters;

        /// <summary>Índice (campo Index) do hostil golpeável e alcançável melhor pontuado dentro do raio; -1 se nenhum.</summary>
        public static int PickNearest(float heroX, float heroZ, IList<AutoAttackCandidate> candidates, float radius)
        {
            if (candidates == null) return -1;
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.Targetable || !c.Reachable || c.PassiveNeutral) continue;
                float d = SurfaceDistance(heroX, heroZ, c.X, c.Z, c.BodyRadius);
                if (d > radius) continue;
                float score = d - (c.Engaged ? EngagedPriorityBonusMeters : 0f) - (c.IsPriorityTarget ? JackpotPriorityBonusMeters : 0f);
                if (score < bestScore - 1e-4f) { bestScore = score; best = c.Index; }
            }
            return best;
        }

        /// <summary>Alvo atual ainda vale? Vivo/golpeável e dentro da coleira.</summary>
        public static bool KeepCurrentTarget(bool currentAliveAndTargetable, float currentSurfaceDistance)
        {
            return currentAliveAndTargetable && currentSurfaceDistance <= LeashMeters;
        }

        /// <summary>Versão inteligente: exige também que o alvo atual continue alcançável.</summary>
        public static bool KeepCurrentTarget(bool currentAliveAndTargetable, bool currentReachable, float currentSurfaceDistance)
        {
            return currentAliveAndTargetable && currentReachable && currentSurfaceDistance <= LeashMeters;
        }

        /// <summary>Ao andar manualmente com WASD, solta alvos auto-adquiridos para nunca brigar com o movimento do jogador.</summary>
        public static bool ShouldDropTargetOnManualMove(bool manualMove, bool explicitClickedTarget)
        {
            return manualMove && !explicitClickedTarget;
        }

        /// <summary>Movimento manual pausa; o modo só volta depois de <see cref="ResumeIdleSeconds"/> parado.</summary>
        public static bool UpdatePause(bool manualMove, float dt, ref float idleSeconds)
        {
            if (manualMove) { idleSeconds = 0f; return true; }
            idleSeconds += Math.Max(0f, dt);
            return idleSeconds < ResumeIdleSeconds;
        }

        /// <summary>O modo pode agir agora?</summary>
        public static bool CanAct(bool enabled, bool heroDead, bool safeArea, bool paused, bool inputBlocked)
        {
            return enabled && !heroDead && !safeArea && !paused && !inputBlocked;
        }

        /// <summary>
        /// Regra de revide imediato ao tomar golpe: com Ataque Automático ligado e herói vivo fora de área segura,
        /// qualquer golpe sofrido de um atacante vivo trava imediatamente o agressor para contra-atacar na hora.
        /// </summary>
        public static bool ShouldRetaliateOnHit(bool autoAttackEnabled, bool heroAlive, bool attackerAliveAndTargetable, bool safeArea)
        {
            return autoAttackEnabled && heroAlive && attackerAliveAndTargetable && !safeArea;
        }

        public static AutoAttackDecision Decide(bool canAct, bool currentAliveAndTargetable, float currentSurfaceDistance,
            float heroX, float heroZ, IList<AutoAttackCandidate> candidates, out int pickedIndex)
        {
            return Decide(canAct, currentAliveAndTargetable, currentReachable: true, currentSurfaceDistance, heroX, heroZ, candidates, out pickedIndex);
        }

        public static AutoAttackDecision Decide(bool canAct, bool currentAliveAndTargetable, bool currentReachable, float currentSurfaceDistance,
            float heroX, float heroZ, IList<AutoAttackCandidate> candidates, out int pickedIndex)
        {
            pickedIndex = -1;
            if (!canAct) return AutoAttackDecision.Inactive;
            if (KeepCurrentTarget(currentAliveAndTargetable, currentReachable, currentSurfaceDistance)) return AutoAttackDecision.KeepTarget;
            pickedIndex = PickNearest(heroX, heroZ, candidates, AggroRadiusMeters);
            return pickedIndex >= 0 ? AutoAttackDecision.Acquire : AutoAttackDecision.Wait;
        }
    }
}
