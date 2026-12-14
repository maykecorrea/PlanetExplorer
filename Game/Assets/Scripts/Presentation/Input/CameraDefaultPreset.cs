using UnityEngine;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Preset padrão da câmera de jogo em campo (Khar-Dûn): terceira pessoa ATRÁS do herói, levemente acima,
    /// com distância média-perto, herói no centro-inferior e horizonte no terço de cima (pedido t666u). Valores puros, sem estado: o controlador
    /// de cena os usa na entrada, na migração dos valores antigos e no botão/tecla de resetar a câmera.
    /// A câmera de campo não persiste pitch/zoom em save nem em PlayerPrefs; logo, todo jogador (novo ou com save antigo)
    /// recebe o preset a cada entrada de cena, e só muda o que ele mexer naquela sessão (órbita/zoom).
    /// </summary>
    public static class CameraDefaultPreset
    {
        /// <summary>Inclinação padrão moderada (≈ 35–40°).</summary>
        public const float PitchDegrees = 36f;
        /// <summary>Distância padrão do braço da câmera (dentro da faixa de zoom das cenas: 12–40 m).</summary>
        public const float Distance = 15f;

        /// <summary>Valores antigos (isométrico alto) que as cenas serializavam antes do preset. Só estes são migrados.</summary>
        public const float LegacyPitchDegrees = 38f;
        public const float LegacyDistance = 24f;

        /// <summary>
        /// True quando a cena ainda carrega exatamente o antigo padrão isométrico (38° / 24 m), ou seja, ninguém
        /// customizou de propósito: pode migrar para o preset. Qualquer outro valor é mantido.
        /// </summary>
        public static bool IsLegacyDefault(float pitchDegrees, float distance) =>
            Mathf.Approximately(pitchDegrees, LegacyPitchDegrees) && Mathf.Approximately(distance, LegacyDistance);

        /// <summary>Yaw para ficar atrás do herói, pelo caminho mais curto a partir do yaw atual (yaw acumulado sem clamp).</summary>
        public static float YawBehindHero(float currentYawDegrees, float heroYawDegrees) =>
            currentYawDegrees + Mathf.DeltaAngle(currentYawDegrees, heroYawDegrees);
    }
}
