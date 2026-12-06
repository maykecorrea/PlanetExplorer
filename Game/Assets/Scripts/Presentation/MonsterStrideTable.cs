using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Passada MEDIDA dos clips de andar/correr de monstros, chefe e pets (MonsterStrideMeasure, Unity batch):
    /// velocidade do pé apoiado em relação ao corpo, normalizada pela altura do modelo (bounds). Em jogo:
    /// velocidade nativa do clip = norma × altura atual → playback = velocidade real / nativa (sem patinar).
    /// Chave = nome do clip + duração (ms), para não confundir "Walk" de modelos diferentes.
    /// </summary>
    public static class MonsterStrideTable
    {
        // GERADO por /var/tmp/locomotion_caps/tools/bake_strides.py a partir de monster_strides.csv
        private static readonly Dictionary<string, float> NormPerHeight = new Dictionary<string, float>
        {
            //@@STRIDES@@
        };

        public static string Key(string clipName, float lengthSeconds) =>
            clipName + "@" + Mathf.RoundToInt(lengthSeconds * 1000f).ToString(CultureInfo.InvariantCulture);

        public static bool TryGetNormPerHeight(AnimationClip clip, out float norm)
        {
            norm = 0f;
            return clip != null && NormPerHeight.TryGetValue(Key(clip.name, clip.length), out norm) && norm > 0f;
        }

        /// <summary>Velocidade nativa (m/s a 1,0x) do clip para um bicho desta altura; false = não medido.</summary>
        public static bool TryGetNativeSpeed(AnimationClip clip, float heightMeters, out float speed)
        {
            speed = 0f;
            if (!TryGetNormPerHeight(clip, out float n) || heightMeters <= 0f) return false;
            speed = n * heightMeters;
            return true;
        }

        public static int Count => NormPerHeight.Count;
    }
}
