using System;
using System.Collections.Generic;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>Categoria de mixagem (volume próprio × SfxVolume das opções, 2D/3D, limite de vozes).</summary>
    public enum SfxCategory
    {
        Hero = 0,
        Weapons = 1,
        Monsters = 2,
        Boss = 3,
        Skills = 4,
        Status = 5,
        World = 6,
        Ui = 7,
        Ambience = 8
    }

    /// <summary>Regras puras da mixagem (sem UnityEngine: testáveis em EditMode).</summary>
    public static class SfxCategoryRules
    {
        public const int CategoryCount = 9;

        /// <summary>Pasta de Resources/Audio/SFX → categoria. "world/amb_*" vira Ambiente (loop 2D).</summary>
        public static SfxCategory FromFolder(string folder, string name = null)
        {
            switch (folder)
            {
                case "hero": return SfxCategory.Hero;
                case "weapons": return SfxCategory.Weapons;
                case "monsters": return SfxCategory.Monsters;
                case "boss": return SfxCategory.Boss;
                case "skills": return SfxCategory.Skills;
                case "status": return SfxCategory.Status;
                case "ui": return SfxCategory.Ui;
                case "world":
                    return name != null && name.StartsWith("amb_", StringComparison.Ordinal) ? SfxCategory.Ambience : SfxCategory.World;
                default: return SfxCategory.World;
            }
        }

        /// <summary>Ganho padrão da categoria (antes do SfxVolume das opções).</summary>
        public static float DefaultGain(SfxCategory c)
        {
            switch (c)
            {
                case SfxCategory.Hero: return 0.85f;
                case SfxCategory.Weapons: return 0.90f;
                case SfxCategory.Monsters: return 0.85f;
                case SfxCategory.Boss: return 1.00f;
                case SfxCategory.Skills: return 0.95f;
                case SfxCategory.Status: return 0.75f;
                case SfxCategory.World: return 0.85f;
                case SfxCategory.Ui: return 0.70f;
                case SfxCategory.Ambience: return 0.45f;
                default: return 1f;
            }
        }

        /// <summary>0 = 2D (UI, ambiente), 1 = 3D cheio (monstros, Boss, mundo); herói/armas/skills/status 0,85 (perto da câmera).</summary>
        public static float SpatialBlend(SfxCategory c)
        {
            switch (c)
            {
                case SfxCategory.Ui:
                case SfxCategory.Ambience: return 0f;
                case SfxCategory.Monsters:
                case SfxCategory.Boss:
                case SfxCategory.World: return 1f;
                default: return 0.85f;
            }
        }

        public static bool Is3D(SfxCategory c) => SpatialBlend(c) > 0f;

        /// <summary>Rolloff linear (m): som cheio até Min, some em Max.</summary>
        public static float MinDistance(SfxCategory c) => c == SfxCategory.Boss ? 6f : 4f;
        public static float MaxDistance(SfxCategory c) => c == SfxCategory.Boss ? 60f : c == SfxCategory.World ? 35f : 45f;

        /// <summary>Vozes idênticas (mesmo clipe) tocando ao mesmo tempo.</summary>
        public static int MaxVoicesPerSound(SfxCategory c)
        {
            switch (c)
            {
                case SfxCategory.Ui: return 2;
                case SfxCategory.Ambience: return 1;
                case SfxCategory.Boss: return 3;
                case SfxCategory.Status: return 3;
                default: return 4; // ex.: no máximo 4 impactos iguais juntos
            }
        }

        /// <summary>Intervalo mínimo entre dois disparos do mesmo som (anti-spam).</summary>
        public static float CooldownSeconds(SfxCategory c)
        {
            switch (c)
            {
                case SfxCategory.Ui: return 0.06f;
                case SfxCategory.Status: return 0.10f;
                case SfxCategory.Ambience: return 0f;
                default: return 0.045f;
            }
        }
    }

    /// <summary>
    /// Variação AAA: pitch e volume em ±5 %, em degraus discretos, nunca o mesmo degrau duas vezes seguidas
    /// para o mesmo som (o repetido "metralhadora" some).
    /// </summary>
    public sealed class SfxVariationPicker
    {
        public const float Range = 0.05f;
        public const int Steps = 9; // -5 %, -3,75 %, ..., +5 %

        private readonly System.Random _rng;
        private readonly Dictionary<string, int> _lastPitch = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _lastVolume = new Dictionary<string, int>();

        public SfxVariationPicker(int seed) { _rng = new System.Random(seed); }
        public SfxVariationPicker() : this(System.Environment.TickCount) { }

        public static float StepToFactor(int step) => 1f - Range + (2f * Range) * step / (Steps - 1);

        private int NextStep(Dictionary<string, int> last, string key)
        {
            key = key ?? string.Empty;
            bool had = last.TryGetValue(key, out int prev);
            int s;
            if (!had) s = _rng.Next(Steps);
            else
            {
                s = _rng.Next(Steps - 1); // sorteia entre os outros 8 degraus
                if (s >= prev) s++;
            }
            last[key] = s;
            return s;
        }

        public float NextPitch(string key) => StepToFactor(NextStep(_lastPitch, key));
        public float NextVolume(string key) => StepToFactor(NextStep(_lastVolume, key));

        public void Forget(string key)
        {
            _lastPitch.Remove(key ?? string.Empty);
            _lastVolume.Remove(key ?? string.Empty);
        }
    }

    /// <summary>
    /// Limite de vozes por som + cooldown anti-spam. Tempo em segundos (relógio de quem chama, ex. Time.unscaledTime).
    /// TryAcquire reserva uma voz até now + duração; voz vencida libera sozinha.
    /// </summary>
    public sealed class SfxVoiceLimiter
    {
        private sealed class KeyState
        {
            public readonly List<double> Ends = new List<double>(4);
            public double LastStart = double.NegativeInfinity;
        }

        private readonly Dictionary<string, KeyState> _keys = new Dictionary<string, KeyState>();

        public bool TryAcquire(string key, double now, double durationSeconds, int maxVoices, double cooldownSeconds)
        {
            key = key ?? string.Empty;
            if (!_keys.TryGetValue(key, out var st)) { st = new KeyState(); _keys[key] = st; }
            Prune(st, now);
            if (cooldownSeconds > 0 && now - st.LastStart < cooldownSeconds) return false;
            if (maxVoices > 0 && st.Ends.Count >= maxVoices) return false;
            st.Ends.Add(now + Math.Max(0.01, durationSeconds));
            st.LastStart = now;
            return true;
        }

        /// <summary>Libera uma voz antes do fim (fonte parada/roubada).</summary>
        public void Release(string key, double now)
        {
            if (key == null || !_keys.TryGetValue(key, out var st)) return;
            Prune(st, now);
            if (st.Ends.Count == 0) return;
            int idx = 0;
            for (int i = 1; i < st.Ends.Count; i++) if (st.Ends[i] < st.Ends[idx]) idx = i;
            st.Ends.RemoveAt(idx);
        }

        public int ActiveVoices(string key, double now)
        {
            if (key == null || !_keys.TryGetValue(key, out var st)) return 0;
            Prune(st, now);
            return st.Ends.Count;
        }

        public void Clear() => _keys.Clear();

        private static void Prune(KeyState st, double now)
        {
            for (int i = st.Ends.Count - 1; i >= 0; i--)
                if (st.Ends[i] <= now) st.Ends.RemoveAt(i);
        }
    }

    /// <summary>"categoria/nome" do CSV → (pasta, nome).</summary>
    public static class SfxRef
    {
        public static bool TrySplit(string reference, out string folder, out string name)
        {
            folder = null; name = null;
            if (string.IsNullOrEmpty(reference)) return false;
            int i = reference.IndexOf('/');
            if (i <= 0 || i >= reference.Length - 1) return false;
            folder = reference.Substring(0, i);
            name = reference.Substring(i + 1);
            return true;
        }
    }
}
