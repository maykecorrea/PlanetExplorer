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
            string canonical = ResolveClipAlias(rawName);
            if (canonical.Length == 0) return false;

            for (int i = 0; i < CanonicalClipNames.Length; i++)
            {
                if (string.Equals(canonical, CanonicalClipNames[i], StringComparison.Ordinal))
                {
                    state = (PlanetaryMonsterAnimState)i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Normaliza um nome de clipe vindo de FBX/Blender (removendo prefixo <c>Armature|</c> e sufixo <c>.001</c>)
        /// e mapeia aliases comuns para um dos 8 nomes canônicos (<c>Spawn</c>, <c>Idle</c>, <c>Walk</c>,
        /// <c>Attack</c>, <c>Defend</c>, <c>CastMagic</c>, <c>Skill</c>, <c>Death</c>).
        /// Retorna <see cref="string.Empty"/> para nulo/vazio, <c>__preview__*</c> ou aliases desconhecidos.
        /// </summary>
        public static string ResolveClipAlias(string rawClipName)
        {
            if (string.IsNullOrWhiteSpace(rawClipName)) return string.Empty;
            if (rawClipName.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) return string.Empty;

            int bar = rawClipName.LastIndexOf('|');
            string clean = (bar >= 0 ? rawClipName.Substring(bar + 1) : rawClipName).Trim();
            if (clean.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) return string.Empty;
            if (clean.EndsWith(".001", StringComparison.Ordinal))
                clean = clean.Substring(0, clean.Length - 4).Trim();

            if (clean.Length == 0) return string.Empty;

            // 1) Correspondência exata pelos 8 nomes canônicos
            for (int i = 0; i < CanonicalClipNames.Length; i++)
            {
                if (string.Equals(clean, CanonicalClipNames[i], StringComparison.OrdinalIgnoreCase))
                    return CanonicalClipNames[i];
            }

            // Normaliza hifens e espaços internos para lookup consistente de aliases snake_case
            string key = NormalizeKey(clean);

            // 2) Aliases comuns de exportação FBX / Blender
            switch (key)
            {
                case "cast_magic":
                case "cast":
                case "magic":
                case "ultimate_cast":
                case "cast_ult":
                    return CanonicalClipNames[(int)PlanetaryMonsterAnimState.CastMagic];

                case "birth":
                case "emerge":
                case "appear":
                case "rebirth":
                case "respawn":
                    return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Spawn];

                case "guard":
                case "block":
                case "brace":
                case "shield":
                case "burrow":
                case "stagger":
                case "vulnerable":
                    return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Defend];

                case "idle_loop":
                case "idl":
                case "fly_idle":
                    return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Idle];

                case "move":
                case "run":
                case "fly":
                case "hover":
                case "float":
                case "wal":
                case "wing_beat":
                case "wingbeat":
                case "flap":
                case "slither":
                case "crawl":
                    return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Walk];

                case "att":
                case "strike":
                case "bite":
                case "beak_lunge":
                case "talon_dive":
                case "tentacle_sweep":
                case "tentacle_lash":
                case "multi_arm_flurry":
                    return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Attack];

                case "ski":
                case "special":
                case "ultimate":
                case "ult":
                case "breath_sweep":
                case "roar":
                    return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Skill];

                case "die":
                case "dead":
                    return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Death];
            }

            if (clean.EndsWith("_idle", StringComparison.OrdinalIgnoreCase)
                || clean.EndsWith("_idle_loop", StringComparison.OrdinalIgnoreCase))
            {
                return CanonicalClipNames[(int)PlanetaryMonsterAnimState.Idle];
            }

            return string.Empty;
        }

        /// <summary>
        /// Informa se um nome canônico ou alias de clipe deve reproduzir em loop.
        /// Apenas estados mapeados para <see cref="PlanetaryMonsterAnimState.Idle"/> ou
        /// <see cref="PlanetaryMonsterAnimState.Walk"/> retornam <c>true</c>.
        /// </summary>
        public static bool ShouldLoopClip(string canonicalOrAlias)
        {
            return TryParseClipName(canonicalOrAlias, out PlanetaryMonsterAnimState state)
                && IsLooping(state);
        }

        /// <summary>
        /// Retorna a duração recomendada em segundos para um estilo de ataque, ação ou estado canônico.
        /// </summary>
        public static float GetRecommendedAttackDurationSec(string attackStyleKey)
        {
            if (string.IsNullOrWhiteSpace(attackStyleKey))
                return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Attack];

            string key = NormalizeKey(attackStyleKey.Trim());
            switch (key)
            {
                case "spawn":
                case "emerge":
                case "rebirth":
                case "respawn":
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Spawn];

                case "idle":
                case "fly_idle":
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Idle];

                case "walk":
                case "hover":
                case "slither":
                case "crawl":
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Walk];

                case "attack":
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Attack];

                case "defend":
                case "guard":
                case "block":
                case "brace":
                case "shield":
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Defend];

                case "castmagic":
                case "cast_magic":
                case "cast":
                case "magic":
                case "spell":
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.CastMagic];

                case "skill":
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Skill];

                case "death":
                case "die":
                case "dead":
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Death];

                case "beak_lunge":
                case "beak":
                case "bite":
                    return 0.78f;

                case "claw_swipe":
                case "claw":
                case "slash":
                case "strike":
                    return 0.85f;

                case "wing_beat":
                case "wingbeat":
                case "flap":
                case "wing_buffet":
                case "wing_gust":
                    return 0.90f;

                case "talon_dive":
                case "dive":
                case "aerial_dive":
                case "lunge":
                    return 0.95f;

                case "tentacle_lash":
                case "lash":
                case "whip":
                case "tail_whip":
                    return 1.05f;

                case "ranged":
                case "kite":
                case "spit":
                case "volley":
                case "projectile":
                    return 1.10f;

                case "burrow":
                    return 1.30f;

                case "tentacle_sweep":
                case "sweep":
                    return 1.35f;

                case "roar":
                case "howl":
                case "screech":
                    return 1.40f;

                case "slam":
                case "heavy_slam":
                case "colossal_slam":
                case "smash":
                case "crush":
                case "stomp":
                    return 1.45f;

                case "multi_arm_flurry":
                case "flurry":
                case "combo":
                case "multi_strike":
                    return 1.55f;

                case "breath_sweep":
                case "breath":
                case "cone_breath":
                case "beam":
                case "laser":
                    return 1.85f;

                case "ultimate":
                case "ultimate_cast":
                case "cast_ult":
                case "ult":
                    return 2.20f;

                case "stagger":
                case "hit":
                case "recoil":
                    return 0.55f;

                case "vulnerable":
                    return 3.50f;

                default:
                    return ReferenceDurationsSec[(int)PlanetaryMonsterAnimState.Attack];
            }
        }

        private static string NormalizeKey(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            char[] buf = new char[raw.Length];
            int len = 0;
            bool prevUnderscore = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '-' || c == ' ' || c == '\t' || c == '_')
                {
                    if (len > 0 && !prevUnderscore)
                    {
                        buf[len++] = '_';
                        prevUnderscore = true;
                    }
                }
                else
                {
                    buf[len++] = char.ToLowerInvariant(c);
                    prevUnderscore = false;
                }
            }
            if (len > 0 && buf[len - 1] == '_')
                len--;
            return new string(buf, 0, len);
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
