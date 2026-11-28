using PlanetDiscover.Core.Navigation;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Renascimento dos monstros comuns de mundo aberto (lógica pura, sem UnityEngine, determinística).
    /// - Tempo FIXO (sem sorteio): comum = 60 s, General ("coronel", aggro 10 m) = 300 s, contados desde a morte.
    /// - Boss (UniqueBoss) nunca renasce por aqui (tem cérebro próprio).
    /// - Opcional (desligado por padrão): adiar o renascimento enquanto o grupo está perto de casa/à vista.
    /// - Ponto de renascimento = casa; se a célula não for andável, a célula andável mais próxima.
    /// </summary>
    public static class EnemyRespawnRules
    {
        // ===== Afinação (todas ajustáveis) =====
        public const float RegularRespawnSeconds = 60f;
        public const float GeneralRespawnSeconds = 300f;

        /// <summary>Liga/desliga o adiamento "não nascer na cara do herói". Padrão: DESLIGADO (nasce exatamente no tempo).</summary>
        public const bool PostponeNearHeroDefault = false;
        public const float PostponeRadiusMeters = 15f;      // herói/parceiro a menos disso da casa → adia
        public const float PostponeViewRadiusMeters = 28f;  // casa na tela e herói a menos disso → adia
        public const float PostponeRecheckSeconds = 2f;
        public const int SpawnSearchRadiusCells = 6;

        /// <summary>Tempo de renascimento (s) do posto. UniqueBoss/inválido → -1 (não renasce).</summary>
        public static float RespawnSeconds(MonsterCombatRank rank)
        {
            switch (rank)
            {
                case MonsterCombatRank.Soldier: return RegularRespawnSeconds;
                case MonsterCombatRank.General: return GeneralRespawnSeconds;
                default: return -1f;
            }
        }

        public static bool CanRespawn(MonsterCombatRank rank) => RespawnSeconds(rank) > 0f;

        /// <summary>
        /// Encontros comuns e Generais (Socket_Encounter_ / Socket_MiniBoss_) sempre nascem no carregamento do mapa,
        /// mesmo com a 1ª derrota já gravada no save (recompensa/objetivo). O Boss (Socket_Boss_) não entra nesta regra.
        /// </summary>
        public static bool AlwaysSpawnOnMapLoad(string socketName) =>
            !string.IsNullOrEmpty(socketName) &&
            (socketName.StartsWith("Socket_Encounter_") || socketName.StartsWith("Socket_MiniBoss_"));

        /// <summary>
        /// Adia? Só quando `enabled`. Herói/parceiro (se válidos) a menos de `radius` da casa, ou a casa à vista
        /// (na tela) com alguém a menos de `viewRadius`.
        /// </summary>
        public static bool ShouldPostpone(bool enabled, float homeX, float homeZ,
            bool heroValid, float heroX, float heroZ, bool partnerValid, float partnerX, float partnerZ,
            bool homeOnScreen, float radius = PostponeRadiusMeters, float viewRadius = PostponeViewRadiusMeters)
        {
            if (!enabled) return false;
            float dh = heroValid ? Dist(homeX, homeZ, heroX, heroZ) : float.MaxValue;
            float dp = partnerValid ? Dist(homeX, homeZ, partnerX, partnerZ) : float.MaxValue;
            float d = dh < dp ? dh : dp;
            if (d < radius) return true;
            return homeOnScreen && d < viewRadius;
        }

        /// <summary>Casa andável → a própria casa; senão a célula andável mais próxima (centro da célula).</summary>
        public static bool TryResolveSpawnPoint(WalkGridNavGraph nav, float homeX, float homeZ, out float x, out float z)
        {
            x = homeX; z = homeZ;
            if (nav == null) return true; // sem grid: usa a casa como está
            if (!nav.WorldToCell(homeX, homeZ, out int gx, out int gy)) return false;
            if (nav.IsWalkable(gx, gy)) return true;
            if (!nav.FindNearestWalkable(gx, gy, SpawnSearchRadiusCells, out int nx, out int ny)) return false;
            x = nav.CellCenterX(nx); z = nav.CellCenterZ(ny);
            return true;
        }

        private static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)System.Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>Relógio de renascimento de UM monstro: conta do instante da morte; opcionalmente reavalia a cada 2 s.</summary>
    public sealed class EnemyRespawnClock
    {
        public bool Active { get; private set; }
        public float Remaining { get; private set; }
        public float RecheckIn { get; private set; }
        public int Deaths { get; private set; }
        public int Postpones { get; private set; }

        public void Begin(float seconds)
        {
            Active = seconds > 0f;
            Remaining = seconds;
            RecheckIn = 0f;
            Postpones = 0;
            Deaths++;
        }

        public void Cancel() { Active = false; Remaining = 0f; RecheckIn = 0f; }

        /// <summary>Avança o tempo. true = é hora de checar (tempo esgotado e, se adiado, o recheck venceu).</summary>
        public bool Advance(float dt)
        {
            if (!Active) return false;
            if (Remaining > 0f) { Remaining -= dt; if (Remaining > 0f) return false; Remaining = 0f; }
            if (RecheckIn > 0f) { RecheckIn -= dt; if (RecheckIn > 0f) return false; RecheckIn = 0f; }
            return true;
        }

        /// <summary>Resolve a checagem: blocked=true adia (recheck em `recheckSeconds`); false → renasce (true) e encerra.</summary>
        public bool Resolve(bool blocked, float recheckSeconds = EnemyRespawnRules.PostponeRecheckSeconds)
        {
            if (!Active) return false;
            if (blocked) { RecheckIn = recheckSeconds; Postpones++; return false; }
            Active = false;
            return true;
        }
    }
}
