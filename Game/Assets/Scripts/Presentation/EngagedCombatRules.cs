using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Regras puras do "modo de combate engajado" (t667u/t668u): ao usar uma habilidade ou clicar para bater, o herói
    /// entra em combate e ataca sozinho TODO bicho hostil vivo num raio curto ao redor dele (padrão 3 m), um por vez,
    /// do mais próximo ao mais distante. Sem cena, sem dano: só decisões.
    /// </summary>
    public static class EngagedCombatRules
    {
        /// <summary>Raio de engajamento padrão (metros, medido até a SUPERFÍCIE do corpo do inimigo).</summary>
        public const float DefaultRadiusMeters = 3.0f;
        /// <summary>Quanto tempo o modo sobrevive sem nenhum inimigo no raio antes de sair (evita piscar a postura entre abates).</summary>
        public const float ExitLingerSeconds = 0.75f;
        /// <summary>Tempo que um alvo inalcançável fica de fora da escolha (evita repetir "sem caminho").</summary>
        public const float UnreachableBlacklistSeconds = 3.0f;

        /// <summary>Raio configurável (jogo/ajuste de balanceamento). Nunca abaixo de 0,5 m.</summary>
        public static float RadiusMeters
        {
            get => _radius;
            set => _radius = Mathf.Max(0.5f, value);
        }
        private static float _radius = DefaultRadiusMeters;

        public static bool IsWithinRadius(float surfaceDistance, float radius) => surfaceDistance <= radius;

        /// <summary>Índice do candidato elegível mais próximo dentro do raio, ou -1.</summary>
        public static int PickNearest(IList<float> surfaceDistances, IList<bool> eligible, float radius)
        {
            int best = -1;
            float bd = float.MaxValue;
            if (surfaceDistances == null) return -1;
            for (int i = 0; i < surfaceDistances.Count; i++)
            {
                if (eligible != null && (i >= eligible.Count || !eligible[i])) continue;
                float d = surfaceDistances[i];
                if (!IsWithinRadius(d, radius) || d >= bd) continue;
                bd = d; best = i;
            }
            return best;
        }

        /// <summary>Saídas imediatas do modo: herói morto, menu/diálogo/cutscene aberto, área segura ou movimento manual (WASD).</summary>
        public static bool ShouldExitImmediately(bool heroDead, bool menuOrCutsceneOpen, bool safeArea, bool manualMove)
            => heroDead || menuOrCutsceneOpen || safeArea || manualMove;

        /// <summary>Sem alvo vivo, sem skill na fila e sem ninguém no raio por <see cref="ExitLingerSeconds"/>: sai do modo.</summary>
        public static bool ShouldExitAfterLinger(float emptySeconds) => emptySeconds >= ExitLingerSeconds;
    }
}
