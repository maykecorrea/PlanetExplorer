using System;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Pose de apresentação do visualizador 3D de itens (tooltip 3D-live, tela cheia, forja).
    /// Os FBX de arma têm o eixo longo em +Y (lâmina/cano para cima), o que serve para espadas em pé, mas deixa
    /// pistolas "em pé" com o cano para cima e a coronha saindo na diagonal ("a pistola torta").
    /// Pistolas/pistolas duplas são giradas para o cano ficar horizontal, coronha para baixo, vista de lado.
    /// </summary>
    public static class Item3DViewerOrientationRules
    {
        /// <summary>Giro em Z (graus) que leva o cano (+Y) para a horizontal com a coronha para baixo.</summary>
        public const float PistolRollDegrees = -90f;

        public static bool IsPistolModel(string resourcePathOrKey)
        {
            if (string.IsNullOrEmpty(resourcePathOrKey)) return false;
            string p = resourcePathOrKey.ToLowerInvariant();
            return p.Contains("pistola") || p.Contains("pistol");
        }

        /// <summary>Rotação local do modelo no palco; identidade para os demais itens.</summary>
        public static Quaternion ResolveDisplayRotation(string resourcePath, string assetKey, string itemId)
        {
            if (IsPistolModel(resourcePath) || IsPistolModel(assetKey) || IsPistolModel(itemId))
                return Quaternion.Euler(0f, 0f, PistolRollDegrees);
            return Quaternion.identity;
        }
    }
}
