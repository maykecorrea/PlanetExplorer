using System;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Lógica pura (testável) do cooldown radial de um slot de skill:
    /// - <see cref="Fill"/>: fração restante (0..1) desenhada como véu escuro radial (Radial360, a partir do topo).
    /// - <see cref="ReadyFlash"/>: brilho curto (0..1, decai) no quadro em que o slot volta a ficar pronto.
    ///   No modo leve o brilho é desligado.
    /// Usa o mesmo limiar de "em cooldown" do <c>ClassSkillBarSlotData.IsOnCooldown</c> (&gt; 0,05 s).
    /// </summary>
    public sealed class SkillCooldownRadialModel
    {
        public const float OnCooldownThreshold = 0.05f;
        public const float ReadyFlashSeconds = 0.38f;

        private bool _wasOnCooldown;
        private float _flashRemaining;

        public float Fill { get; private set; }
        public bool IsOnCooldown { get; private set; }
        public float ReadyFlash => _flashRemaining <= 0f ? 0f : Math.Min(1f, _flashRemaining / ReadyFlashSeconds);

        /// <summary>Avança um quadro. <paramref name="available"/> = slot tem skill e está desbloqueado.</summary>
        public void Update(float remainingSeconds, float totalSeconds, float dt, bool cheap, bool available = true)
        {
            bool on = available && totalSeconds > 0.01f && remainingSeconds > OnCooldownThreshold;
            Fill = on ? Clamp01(remainingSeconds / totalSeconds) : 0f;

            if (_wasOnCooldown && !on && available && !cheap)
                _flashRemaining = ReadyFlashSeconds;
            _wasOnCooldown = on;
            IsOnCooldown = on;

            if (_flashRemaining > 0f && dt > 0f)
            {
                _flashRemaining -= dt;
                if (_flashRemaining < 0f) _flashRemaining = 0f;
            }
            if (cheap) _flashRemaining = 0f;
        }

        /// <summary>Troca de classe/skill no slot: esquece o estado anterior (não pisca à toa).</summary>
        public void Reset()
        {
            _wasOnCooldown = false;
            _flashRemaining = 0f;
            Fill = 0f;
            IsOnCooldown = false;
        }

        /// <summary>Texto do contador: "4m59s" acima de 60 s, "12s" entre 10–59 s, "3,4s"/"3.4s" abaixo de 10 s.</summary>
        public static string FormatRemaining(float remainingSeconds)
        {
            if (remainingSeconds <= 0f) return "";
            if (remainingSeconds >= 60f)
            {
                int total = (int)Math.Ceiling(remainingSeconds);
                return $"{total / 60}m{total % 60:00}s";
            }
            return remainingSeconds >= 10f
                ? $"{(int)Math.Ceiling(remainingSeconds)}s"
                : $"{remainingSeconds:0.0}s";
        }

        private static float Clamp01(float v)
        {
            if (float.IsNaN(v)) return 0f;
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }
    }
}
