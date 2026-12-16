using System;

namespace PlanetDiscover.Presentation
{
    public enum GunFamily { None = 0, Pistol = 1, Rifle = 2 }

    /// <summary>
    /// Animações das armas de fogo (pistola / rifle). Antes pistola e rifle usavam o preset do ARCO:
    /// idle de combate do arco (braço do arco esticado, mão da corda baixa → pistola pendurada junto à coxa) e o disparo
    /// "Shooting Arrow" (puxar a corda até o rosto → rifle atravessando a cabeça/corpo). Agora:
    /// - Rifle: clips do próprio Mayke (Drive "cofre"): idle de mira, andar com rifle, correr→parar com rifle, atirar com rifle.
    /// - Pistola: idle de combate num ÚNICO slot (<see cref="PistolCombatIdleClip"/>) para trocar pelo arquivo do Mayke;
    ///   até chegar, usa o idle de mira do rifle (duas mãos à frente, pistola apontada para frente) em vez do idle do arco.
    ///   O disparo da pistola usa o "Rifle_Fire" (braços estendidos mirando à frente, recuo curto).
    /// Armas de fogo não fazem combo de clips: todo disparo repete o mesmo clip de tiro.
    /// </summary>
    public static class GunAnimationRules
    {
        // ===== Slots (trocar aqui) =====
        /// <summary>Idle de combate da PISTOLA. Trocar por "Pistol_Idle_Combate" quando o arquivo do Mayke for importado.</summary>
        public const string PistolCombatIdleClip = RifleCombatIdleClip;
        public const string RifleCombatIdleClip = "Rifle_Idle_Automatico";
        public const string RifleWalkClip = "Rifle_Walk";
        /// <summary>Correr com rifle mirando → desacelerar → parar em mira (clip inteiro; o estado de parada toca o fim).</summary>
        public const string RifleRunStopClip = "Rifle_Run_Stop";
        public const string RifleFireClip = "Rifle_Fire";
        public const string PistolFireClip = "Rifle_Fire";

        /// <summary>Fração do "Rifle_Run_Stop" em que a corrida termina e começa a desaceleração (medido: ~quadro 22 de 62).</summary>
        public const float RunStopRunEndNormalized = 0.34f;

        public static GunFamily FamilyForModelPath(string modelPath)
        {
            if (string.IsNullOrWhiteSpace(modelPath)) return GunFamily.None;
            string p = modelPath.ToLowerInvariant();
            if (p.Contains("pistola") || p.Contains("pistol")) return GunFamily.Pistol;
            if (p.Contains("rifle") || p.Contains("engenheiro") || p.Contains("canhao")) return GunFamily.Rifle;
            return GunFamily.None;
        }

        public static bool IsGun(GunFamily f) => f == GunFamily.Pistol || f == GunFamily.Rifle;

        /// <summary>Idle de combate (guarda) da família; null se não for arma de fogo.</summary>
        public static string CombatIdleClip(GunFamily f) =>
            f == GunFamily.Pistol ? PistolCombatIdleClip : f == GunFamily.Rifle ? RifleCombatIdleClip : null;

        /// <summary>Clip de disparo do ataque básico; null se não for arma de fogo.</summary>
        public static string FireClip(GunFamily f) =>
            f == GunFamily.Pistol ? PistolFireClip : f == GunFamily.Rifle ? RifleFireClip : null;

        /// <summary>Clip de locomoção de combate com rifle para o estado; null = mantém o clip atual.</summary>
        public static string RifleCombatLocomotionClip(HeroMotionState state)
        {
            switch (state)
            {
                case HeroMotionState.HeroWalk1:
                case HeroMotionState.Jog:
                    return RifleWalkClip;
                case HeroMotionState.RunForward:
                case HeroMotionState.SprintForward:
                    return RifleWalkClip; // não há ciclo de corrida com rifle: andar com rifle acelerado pela passada medida
                case HeroMotionState.RunStopTransition:
                    return RifleRunStopClip;
                default:
                    return null;
            }
        }

        /// <summary>Estados de locomoção que o rifle troca em combate.</summary>
        public static readonly HeroMotionState[] RifleLocomotionStates =
        {
            HeroMotionState.HeroWalk1, HeroMotionState.Jog, HeroMotionState.RunForward, HeroMotionState.SprintForward,
            HeroMotionState.RunStopTransition
        };
    }
}
