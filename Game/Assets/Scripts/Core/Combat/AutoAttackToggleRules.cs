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
        public AutoAttackCandidate(int index, float x, float z, float bodyRadius, bool targetable)
        { Index = index; X = x; Z = z; BodyRadius = bodyRadius; Targetable = targetable; }
    }

    /// <summary>O que o modo Ataque Automático faz neste quadro.</summary>
    public enum AutoAttackDecision
    {
        /// <summary>Modo desligado, herói morto, área segura ou pausado pelo movimento manual: não age.</summary>
        Inactive = 0,
        /// <summary>Mantém o alvo atual (ainda vivo e dentro da coleira).</summary>
        KeepTarget = 1,
        /// <summary>Troca para o candidato devolvido (mais próximo dentro do raio de agressão).</summary>
        Acquire = 2,
        /// <summary>Nenhum hostil no raio: fica parado esperando.</summary>
        Wait = 3
    }

    /// <summary>
    /// Regras puras do modo ATAQUE AUTOMÁTICO (toggle do botão da espada no HUD, t812u):
    /// ligado, o herói controlado engaja sozinho o hostil mais próximo dentro do raio de agressão, segue para o próximo
    /// quando o alvo cai e solta o alvo se ele passar da coleira. Movimento manual (WASD/setas/gamepad) pausa o modo;
    /// ele retoma quando o herói fica parado. Sem dependência de UnityEngine (Core não referencia o motor).
    /// </summary>
    public static class AutoAttackToggleRules
    {
        /// <summary>Raio ampliado (m, até a superfície do corpo) em que um hostil é escolhido no Ataque Automático.</summary>
        public const float AggroRadiusMeters = 18f;
        /// <summary>Coleira ampliada (m, até a superfície): alvo atual além disso é solto.</summary>
        public const float LeashMeters = 26f;
        /// <summary>Tempo parado (s) depois do movimento manual para o modo retomar.</summary>
        public const float ResumeIdleSeconds = 0.35f;
        public const string PrefKey = "pd.combat.autoAttackToggle";

        public static float SurfaceDistance(float fromX, float fromZ, float cx, float cz, float bodyRadius)
        {
            float dx = cx - fromX, dz = cz - fromZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz) - Math.Max(0f, bodyRadius);
            return d < 0f ? 0f : d;
        }

        /// <summary>Índice (campo Index) do hostil golpeável mais próximo dentro do raio; -1 se nenhum.</summary>
        public static int PickNearest(float heroX, float heroZ, IList<AutoAttackCandidate> candidates, float radius)
        {
            if (candidates == null) return -1;
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.Targetable) continue;
                float d = SurfaceDistance(heroX, heroZ, c.X, c.Z, c.BodyRadius);
                if (d > radius) continue;
                if (d < bestD - 1e-4f) { bestD = d; best = c.Index; }
            }
            return best;
        }

        /// <summary>Alvo atual ainda vale? Vivo/golpeável e dentro da coleira.</summary>
        public static bool KeepCurrentTarget(bool currentAliveAndTargetable, float currentSurfaceDistance)
        {
            return currentAliveAndTargetable && currentSurfaceDistance <= LeashMeters;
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
            pickedIndex = -1;
            if (!canAct) return AutoAttackDecision.Inactive;
            if (KeepCurrentTarget(currentAliveAndTargetable, currentSurfaceDistance)) return AutoAttackDecision.KeepTarget;
            pickedIndex = PickNearest(heroX, heroZ, candidates, AggroRadiusMeters);
            return pickedIndex >= 0 ? AutoAttackDecision.Acquire : AutoAttackDecision.Wait;
        }
    }
}
