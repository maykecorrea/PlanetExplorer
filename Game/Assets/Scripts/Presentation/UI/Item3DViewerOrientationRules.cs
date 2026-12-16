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

        /// <summary>
        /// Correção de rolagem por modelo (graus somados a <see cref="PistolRollDegrees"/>): cada malha tem o cano
        /// levemente inclinado em relação a +Y. Medido no Blender pela linha dos centroides das fatias do cano e
        /// projetado na vista padrão do palco (yaw -28°, pitch 12°): depois da correção o cano fica a ≤1,3° da horizontal.
        /// </summary>
        private static readonly System.Collections.Generic.Dictionary<string, float> PistolRollCorrection =
            new System.Collections.Generic.Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
            {
                { "pistola_pulso", 13f },            // -13,3° → +0,9°
                { "pistola_caracol_acido", -5f },    // +4,8° → ~-0,9°
                { "pistola_polvo_tinta", -8f },      // +8,3° → -0,7°
                { "pistola_coracao_carmesim", -7f }, // +6,5° → -1,3°
                { "pistolas_quanticas", 7f },        // -7,3° → +0,6°
            };

        /// <summary>Correção de rolagem do modelo (0 se não houver entrada).</summary>
        public static float ResolvePistolRollCorrection(string resourcePath, string assetKey, string itemId)
        {
            foreach (var kv in PistolRollCorrection)
            {
                if (Contains(resourcePath, kv.Key) || Contains(assetKey, kv.Key) || Contains(itemId, kv.Key))
                    return kv.Value;
            }
            return 0f;
        }

        private static bool Contains(string s, string key) =>
            !string.IsNullOrEmpty(s) && s.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0;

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
                return Quaternion.Euler(0f, 0f, PistolRollDegrees + ResolvePistolRollCorrection(resourcePath, assetKey, itemId));
            return Quaternion.identity;
        }
    }
}
