using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Regras puras (zero UnityEngine) do pipeline de 8 clipes esqueléticos dos Monstros Planetários AAA
    /// (<c>Spawn</c>, <c>Idle</c>, <c>Walk</c>, <c>Attack</c>, <c>Defend</c>, <c>CastMagic</c>, <c>Skill</c>, <c>Death</c>).
    /// Preserva <see cref="KharDunCustomMonsterClipRules"/> intacto para Fases 1 e 2.
    /// </summary>
    public static class PlanetaryMonsterAnimRules
    {
        public const int ClipCount = 8;

        private static readonly string[] CanonicalClipNames =
        {
            "Spawn",
            "Idle",
            "Walk",
            "Attack",
            "Defend",
            "CastMagic",
            "Skill",
            "Death"
        };

        private static readonly float[] ReferenceDurationsSec =
        {
            1.50f, // Spawn
            3.00f, // Idle
            1.60f, // Walk
            1.07f, // Attack
            1.20f, // Defend
            1.60f, // CastMagic
            1.80f, // Skill
            1.73f  // Death
        };

        public static bool IsLooping(PlanetaryMonsterAnimState state)
        {
            return state == PlanetaryMonsterAnimState.Idle || state == PlanetaryMonsterAnimState.Walk;
        }

        public static string GetClipName(PlanetaryMonsterAnimState state)
        {
            int idx = (int)state;
            if (idx < 0 || idx >= CanonicalClipNames.Length)
                return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Idle];
            return CanonicalClipNames[idx];
        }

        public static float GetReferenceDurationSec(PlanetaryMonsterAnimState state)
        {
            int idx = (int)state;
            if (idx < 0 || idx >= ReferenceDurationsSec.Length)
                return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Idle];
            return ReferenceDurationsSec[idx];
        }

        public static PlanetaryMonsterAnimState GetRedirectFallback(PlanetaryMonsterAnimState missing)
        {
            switch (missing)
            {
                case PlanetaryMonsterAnimState.CastMagic:
                    return PlanetaryMonsterAnimState.Skill;
                case PlanetaryMonsterAnimState.Skill:
                    return PlanetaryMonsterAnimState.Attack;
                case PlanetaryMonsterAnimState.Attack:
                    return PlanetaryMonsterAnimState.Idle;
                case PlanetaryMonsterAnimState.Spawn:
                case PlanetaryMonsterAnimState.Defend:
                case PlanetaryMonsterAnimState.Walk:
                case PlanetaryMonsterAnimState.Death:
                case PlanetaryMonsterAnimState.Idle:
                default:
                    return PlanetaryMonsterAnimState.Idle;
            }
        }

        public static bool TryParseClipName(string rawName, out PlanetaryMonsterAnimState state)
        {
            state = PlanetaryMonsterAnimState.Idle;
            if (string.IsNullOrWhiteSpace(rawName)) return false;
            if (rawName.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) return false;

            int bar = rawName.LastIndexOf('|');
            string clean = (bar >= 0 ? rawName.Substring(bar + 1) : rawName).Trim();
            if (clean.EndsWith(".001", StringComparison.Ordinal))
                clean = clean.Substring(0, clean.Length - 4).Trim();

            if (clean.Length == 0) return false;

            // 1) Correspondência exata pelos 8 nomes canônicos
            for (int i = 0; i < CanonicalClipNames.Length; i++)
            {
                if (string.Equals(clean, CanonicalClipNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    state = (PlanetaryMonsterAnimState)i;
                    return true;
                }
            }

            // 2) Aliases comuns de exportação FBX / Blender
            if (string.Equals(clean, "cast_magic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "cast", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "magic", StringComparison.OrdinalIgnoreCase))
            {
                state = PlanetaryMonsterAnimState.CastMagic;
                return true;
            }

            if (string.Equals(clean, "birth", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "emerge", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "appear", StringComparison.OrdinalIgnoreCase))
            {
                state = PlanetaryMonsterAnimState.Spawn;
                return true;
            }

            if (string.Equals(clean, "guard", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "block", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "brace", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "shield", StringComparison.OrdinalIgnoreCase))
            {
                state = PlanetaryMonsterAnimState.Defend;
                return true;
            }

            if (string.Equals(clean, "idle_loop", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "idl", StringComparison.OrdinalIgnoreCase)
                || clean.EndsWith("_idle", StringComparison.OrdinalIgnoreCase)
                || clean.EndsWith("_idle_loop", StringComparison.OrdinalIgnoreCase))
            {
                state = PlanetaryMonsterAnimState.Idle;
                return true;
            }

            if (string.Equals(clean, "move", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "run", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "fly", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "hover", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "float", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "wal", StringComparison.OrdinalIgnoreCase))
            {
                state = PlanetaryMonsterAnimState.Walk;
                return true;
            }

            if (string.Equals(clean, "att", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "strike", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "bite", StringComparison.OrdinalIgnoreCase))
            {
                state = PlanetaryMonsterAnimState.Attack;
                return true;
            }

            if (string.Equals(clean, "ski", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "special", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "ultimate", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "ult", StringComparison.OrdinalIgnoreCase))
            {
                state = PlanetaryMonsterAnimState.Skill;
                return true;
            }

            if (string.Equals(clean, "die", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clean, "dead", StringComparison.OrdinalIgnoreCase))
            {
                state = PlanetaryMonsterAnimState.Death;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Calcula os 8 pesos normalizados (soma = 1.0) seguindo prioridade estrita:
        /// Death &gt; Spawn &gt; Skill &gt; CastMagic &gt; Defend &gt; Attack &gt; Walk/Idle.
        /// </summary>
        public static void EvaluateMix8(
            float speed01,
            float spawn01,
            float attack01,
            float defend01,
            float castMagic01,
            float skill01,
            float death01,
            float[] weightsOut8)
        {
            if (weightsOut8 == null || weightsOut8.Length < ClipCount) return;

            for (int i = 0; i < ClipCount; i++)
                weightsOut8[i] = 0f;

            float spd = Clamp01(speed01);
            float wDeath = Clamp01(death01);
            float wSpawn = Clamp01(spawn01);
            float wSkill = Clamp01(skill01);
            float wCast = Clamp01(castMagic01);
            float wDef = Clamp01(defend01);
            float wAtk = Clamp01(attack01);

            float remaining = 1f;

            float take = Math.Min(remaining, wDeath);
            weightsOut8[(int)PlanetaryMonsterAnimState.Death] = take;
            remaining -= take;

            take = Math.Min(remaining, wSpawn);
            weightsOut8[(int)PlanetaryMonsterAnimState.Spawn] = take;
            remaining -= take;

            take = Math.Min(remaining, wSkill);
            weightsOut8[(int)PlanetaryMonsterAnimState.Skill] = take;
            remaining -= take;

            take = Math.Min(remaining, wCast);
            weightsOut8[(int)PlanetaryMonsterAnimState.CastMagic] = take;
            remaining -= take;

            take = Math.Min(remaining, wDef);
            weightsOut8[(int)PlanetaryMonsterAnimState.Defend] = take;
            remaining -= take;

            take = Math.Min(remaining, wAtk);
            weightsOut8[(int)PlanetaryMonsterAnimState.Attack] = take;
            remaining -= take;

            if (remaining > 0f)
            {
                weightsOut8[(int)PlanetaryMonsterAnimState.Walk] = remaining * spd;
                weightsOut8[(int)PlanetaryMonsterAnimState.Idle] = remaining * (1f - spd);
            }

            float sum = 0f;
            for (int i = 0; i < ClipCount; i++)
                sum += weightsOut8[i];

            if (sum <= 1e-6f)
            {
                weightsOut8[(int)PlanetaryMonsterAnimState.Idle] = 1f;
                return;
            }

            float inv = 1f / sum;
            for (int i = 0; i < ClipCount; i++)
                weightsOut8[i] *= inv;
        }

        private static float Clamp01(float v)
        {
            if (float.IsNaN(v) || v <= 0f) return 0f;
            if (float.IsInfinity(v) || v >= 1f) return 1f;
            return v;
        }
    }
}
