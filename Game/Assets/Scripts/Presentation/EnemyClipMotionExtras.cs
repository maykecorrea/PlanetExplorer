using System;
using System.Collections.Generic;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Tempos medidos (Blender, pico de velocidade da mão que empunha) dos clips Mixamo novos dos inimigos humanoides
    /// (pasta Drive de animações, Dez/2026). Ficam fora de ClipMotionTable (arquivo gerado) para não serem apagados
    /// quando a tabela for regenerada. Todos in-place, pés plantados, sem chute.
    /// Colunas: duração, passada, fase do pé, fim da antecipação, IMPACTO, início da recuperação (normalizados 0..1).
    /// </summary>
    public static class EnemyClipMotionExtras
    {
        public const string GuardIdle = "Enemy_Guard_Idle";       // guarda de combate em loop (peso nos pés, arma pronta)
        public const string StrikeSword = "Enemy_Strike_Sword";   // corte de 1 mão com peso (golpe A / combo 1 / combo armado 1)
        public const string StrikeOverhead = "Enemy_Strike_Overhead"; // golpe amplo por cima (golpe B / investida / combo armado 2)
        public const string StrikeBlunt = "Enemy_Strike_Blunt";   // varrida lateral pesada (combo 2 / finalizador armado)
        public const string SkillTwoHand = "Enemy_Skill_TwoHand"; // golpe de duas mãos (skills de arma)

        private static readonly Dictionary<string, ClipMotionData> _data = new Dictionary<string, ClipMotionData>(StringComparer.OrdinalIgnoreCase)
        {
            { GuardIdle,       new ClipMotionData(3.633f, 0.040f, -1f, 0.000f, 0.716f, 1.000f, "LeftHand") },
            { StrikeSword,     new ClipMotionData(2.033f, 0.000f, -1f, 0.230f, 0.426f, 0.541f, "RightHand") },
            { StrikeOverhead,  new ClipMotionData(2.200f, 0.000f, -1f, 0.439f, 0.561f, 0.727f, "RightHand") },
            { StrikeBlunt,     new ClipMotionData(2.400f, 0.000f, -1f, 0.250f, 0.389f, 0.458f, "RightHand") },
            { SkillTwoHand,    new ClipMotionData(5.200f, 0.000f, -1f, 0.410f, 0.494f, 0.558f, "RightHand") },
        };

        public static bool TryGet(string clipName, out ClipMotionData data) => _data.TryGetValue(clipName ?? "", out data);
    }
}
