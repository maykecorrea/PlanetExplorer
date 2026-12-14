using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Regras puras da Área Segura da base (t673u): monstros não entram, desistem da perseguição (leash) e o herói
    /// lá dentro não toma dano, sai do combate engajado e recupera HP/MP devagar. Sem cena: só decisões e geometria (plano XZ).
    /// </summary>
    public static class SafeAreaRules
    {
        /// <summary>Raio padrão da área segura em volta da nave/spawn inicial (metros). Ajustável via <see cref="RadiusMeters"/>.</summary>
        public const float DefaultRadiusMeters = 18f;
        /// <summary>Histerese de saída: depois de entrar, só "sai" ao passar do raio + isto (evita piscar o aviso na borda).</summary>
        public const float ExitHysteresisMeters = 1.0f;
        /// <summary>Folga extra além do raio ao afastar um spawn que cairia dentro da área.</summary>
        public const float SpawnClearanceMeters = 4.0f;
        /// <summary>Distância do checkpoint inicial ao spawn do herói (em direção à nave), em metros.</summary>
        public const float StartCheckpointOffsetMeters = 4.5f;
        /// <summary>Regeneração leve dentro da área (fração do máximo por segundo).</summary>
        public const float HpRegenFractionPerSecond = 0.02f;
        public const float MpRegenFractionPerSecond = 0.03f;

        public static float RadiusMeters
        {
            get => _radius;
            set => _radius = Mathf.Max(3f, value);
        }
        private static float _radius = DefaultRadiusMeters;

        public static bool IsInside(float x, float z, float cx, float cz, float radius)
        {
            float dx = x - cx, dz = z - cz;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>Próximo estado "herói dentro" com histerese: entra em &lt;= raio; só sai acima de raio + histerese.</summary>
        public static bool NextHeroInside(bool wasInside, float distanceToCenter, float radius)
            => wasInside ? distanceToCenter <= radius + ExitHysteresisMeters : distanceToCenter <= radius;

        /// <summary>Monstro perseguindo/atacando deve desistir (leash) se o herói está na área segura ou se ele mesmo entrou nela.</summary>
        public static bool ShouldLeashEnemy(bool heroInside, bool enemyInside, bool enemyHunting)
            => enemyHunting && (heroInside || enemyInside);

        /// <summary>Monstros ociosos não notam o herói enquanto ele está na área segura.</summary>
        public static bool BlocksAggro(bool heroInside) => heroInside;

        /// <summary>Dano de monstro no alvo que está dentro da área segura é ignorado.</summary>
        public static bool BlocksIncomingDamage(bool targetInside) => targetInside;

        /// <summary>Spawn/casa de monstro só vale fora da área.</summary>
        public static bool IsSpawnAllowed(float x, float z, float cx, float cz, float radius)
            => !IsInside(x, z, cx, cz, radius);

        /// <summary>Se (x,z) está dentro, devolve o ponto radial em raio + folga; senão mantém. Retorna true se moveu.</summary>
        public static bool TryPushOutside(float x, float z, float cx, float cz, float radius, float clearance, out float nx, out float nz)
        {
            nx = x; nz = z;
            if (!IsInside(x, z, cx, cz, radius)) return false;
            float dx = x - cx, dz = z - cz;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 0.01f) { dx = 1f; dz = 0f; len = 1f; }
            float r = radius + Mathf.Max(0f, clearance);
            nx = cx + dx / len * r;
            nz = cz + dz / len * r;
            return true;
        }

        /// <summary>Acumula regeneração fracionária e devolve os pontos inteiros a aplicar (0 se ainda não deu 1).</summary>
        public static int ConsumeRegen(ref float accumulator, int maxValue, float fractionPerSecond, float dt)
        {
            if (maxValue <= 0 || dt <= 0f) return 0;
            accumulator += maxValue * fractionPerSecond * dt;
            int whole = Mathf.FloorToInt(accumulator);
            if (whole <= 0) return 0;
            accumulator -= whole;
            return whole;
        }

        /// <summary>Centro da área segura: ponto médio entre a nave acidentada e o spawn do herói (plano XZ).</summary>
        public static Vector2 ComputeCenter(Vector2 ship, Vector2 spawn) => (ship + spawn) * 0.5f;

        /// <summary>Checkpoint inicial: a <paramref name="offset"/> metros do spawn, em direção à nave (herói passa por ele logo no começo).</summary>
        public static Vector2 ComputeStartCheckpoint(Vector2 spawn, Vector2 ship, float offset)
        {
            Vector2 d = ship - spawn;
            if (d.sqrMagnitude < 0.0001f) d = new Vector2(-1f, 1f);
            return spawn + d.normalized * offset;
        }
    }
}
