using System;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Pose de apresentação do visualizador 3D de itens (tooltip 3D-live, tela cheia, forja).
    /// Os FBX de arma têm o eixo longo em +Y (lâmina/cano para cima), o que serve para espadas em pé, mas deixa
    /// pistolas e rifles "em pé" com o cano para cima.
    /// Pistolas/pistolas duplas e rifles/canhões são girados em Z para o cano ficar horizontal e a coronha para baixo.
    ///
    /// Sinal: em Unity, Quaternion.Euler(0,0,+90) leva +Y para +X; com a câmera do palco em +Z olhando para -Z,
    /// +X aparece à esquerda e a coronha (lado -X das pistolas) desce. O v107 usava -90 nas pistolas, o que levava a
    /// coronha para cima (pistola de ponta-cabeça).
    /// </summary>
    public static class Item3DViewerOrientationRules
    {
        /// <summary>Giro em Z (graus) das pistolas: cano horizontal, coronha para baixo.</summary>
        public const float PistolRollDegrees = 90f;

        /// <summary>Giro em Z (graus) dos rifles/canhões: cano horizontal, coronha para baixo.</summary>
        public const float RifleRollDegrees = 90f;

        /// <summary>
        /// Correção de rolagem por modelo de pistola (graus somados a <see cref="PistolRollDegrees"/>): cada malha tem o
        /// cano levemente inclinado em relação a +Y. Valores do v107 com sinal invertido junto com o giro base.
        /// </summary>
        private static readonly System.Collections.Generic.Dictionary<string, float> PistolRollCorrection =
            new System.Collections.Generic.Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
            {
                { "pistola_pulso", -13f },
                { "pistola_caracol_acido", 5f },
                { "pistola_polvo_tinta", 8f },
                { "pistola_coracao_carmesim", 7f },
                { "pistolas_quanticas", -7f },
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

        /// <summary>Rifle ou canhão de mão (não arco, não arma de nave).</summary>
        public static bool IsRifleModel(string resourcePathOrKey)
        {
            if (string.IsNullOrEmpty(resourcePathOrKey)) return false;
            string p = resourcePathOrKey.ToLowerInvariant();
            if (p.Contains("ship") || p.Contains("nave")) return false;
            return p.Contains("rifle") || p.Contains("engenheiro") || p.Contains("canhao");
        }

        /// <summary>Giro Z final em graus (0 = sem alteração).</summary>
        public static float ResolveRollDegrees(string resourcePath, string assetKey, string itemId)
        {
            if (IsPistolModel(resourcePath) || IsPistolModel(assetKey) || IsPistolModel(itemId))
                return PistolRollDegrees + ResolvePistolRollCorrection(resourcePath, assetKey, itemId);
            if (IsRifleModel(resourcePath) || IsRifleModel(assetKey) || IsRifleModel(itemId))
                return RifleRollDegrees;
            return 0f;
        }

        /// <summary>Rotação local do modelo no palco; identidade para os demais itens.</summary>
        public static Quaternion ResolveDisplayRotation(string resourcePath, string assetKey, string itemId)
        {
            float roll = ResolveRollDegrees(resourcePath, assetKey, itemId);
            return roll == 0f ? Quaternion.identity : Quaternion.Euler(0f, 0f, roll);
        }
    }
}
