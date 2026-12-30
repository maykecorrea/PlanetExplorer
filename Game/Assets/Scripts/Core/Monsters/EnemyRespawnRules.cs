using System;
using System.Collections.Generic;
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
        public const float SpawnClearanceMeters = 1.1f;

        /// <summary>Folga radial mínima de spawn/respawn ajustada ao raio corporal do monstro.</summary>
        public static float ClearanceForRadius(float bodyRadiusMeters)
        {
            float r = float.IsNaN(bodyRadiusMeters) ? 0.35f : bodyRadiusMeters;
            return Math.Max(SpawnClearanceMeters, Math.Max(0.35f, r) + 0.35f);
        }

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
            (socketName.StartsWith("Socket_Encounter_") || socketName.StartsWith("Socket_MiniBoss_") || socketName.StartsWith("Socket_General_"));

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

        /// <summary>
        /// Resolve ponto de spawn estritamente alcançável pelo herói (via máscara BFS em <paramref name="reachableMask"/>),
        /// impedindo que monstros de emboscada/onda nasçam em ilhas isoladas, precipícios ou áreas bloqueadas.
        /// </summary>
        public static bool TryResolveReachableSpawnPoint(
            WalkGridNavGraph nav,
            bool[] reachableMask,
            float candX,
            float candZ,
            int maxSearchCells,
            Func<int, int, bool> extraAllowed,
            out float x,
            out float z)
        {
            x = candX;
            z = candZ;
            if (nav == null) return true;
            if (!nav.WorldToCell(candX, candZ, out int gx, out int gy))
            {
                gx = Math.Max(0, Math.Min(nav.Width - 1, gx));
                gy = Math.Max(0, Math.Min(nav.Height - 1, gy));
            }

            if (!nav.FindNearestReachable(gx, gy, maxSearchCells, reachableMask, extraAllowed, out int nx, out int ny))
                return false;

            x = nav.CellCenterX(nx);
            z = nav.CellCenterZ(ny);
            return true;
        }

        /// <summary>
        /// Gera <paramref name="count"/> posições de spawn para ondas/emboscadas em anéis ao redor de
        /// (<paramref name="ringCenterX"/>, <paramref name="ringCenterZ"/>), garantindo que 100% delas pertençam ao mesmo
        /// componente alcançável do herói (<paramref name="heroX"/>, <paramref name="heroZ"/>) e respeitem
        /// <paramref name="extraTileAllowed"/> (ex.: nunca Ilha Central isolada, Ponte inativa ou Precipício).
        /// </summary>
        public static List<(float x, float z)> BuildReachableRingSpawnPositions(
            WalkGridNavGraph nav,
            float heroX,
            float heroZ,
            float ringCenterX,
            float ringCenterZ,
            int count,
            Func<int, int, bool> extraTileAllowed = null,
            float minHeroSeparationMeters = 4.2f,
            float minRingRadiusMeters = 18.5f,
            float ringStepMeters = 1.8f)
        {
            var result = new List<(float x, float z)>(Math.Max(0, count));
            if (count <= 0) return result;

            if (nav == null)
            {
                for (int i = 0; i < count; i++)
                {
                    float ang = i * 2.39996f;
                    float rad = minRingRadiusMeters + (i % 4) * ringStepMeters;
                    result.Add((ringCenterX + (float)Math.Cos(ang) * rad, ringCenterZ + (float)Math.Sin(ang) * rad));
                }
                return result;
            }

            bool[] reachable = nav.ComputeReachableMaskWorld(heroX, heroZ, snapRadius: 4);
            var safePool = new List<(float x, float z, float angle)>(128);
            var relaxedPool = new List<(float x, float z, float angle)>(128);

            for (int y = 0; y < nav.Height; y++)
            {
                for (int x = 0; x < nav.Width; x++)
                {
                    if (!nav.IsWalkable(x, y)) continue;
                    if (!reachable[y * nav.Width + x]) continue;
                    if (extraTileAllowed != null && !extraTileAllowed(x, y)) continue;

                    float wx = nav.CellCenterX(x);
                    float wz = nav.CellCenterZ(y);
                    float ang = (float)Math.Atan2(wz - ringCenterZ, wx - ringCenterX);
                    float dHero = Dist(wx, wz, heroX, heroZ);
                    relaxedPool.Add((wx, wz, ang));
                    if (dHero >= minHeroSeparationMeters)
                        safePool.Add((wx, wz, ang));
                }
            }

            if (safePool.Count == 0)
                safePool = relaxedPool;

            if (safePool.Count == 0)
            {
                // Último recurso ainda garantindo célula alcançável próxima do herói
                if (TryResolveReachableSpawnPoint(nav, reachable, heroX, heroZ, SpawnSearchRadiusCells, extraTileAllowed, out float rx, out float rz))
                {
                    for (int i = 0; i < count; i++) result.Add((rx, rz));
                }
                return result;
            }

            safePool.Sort((a, b) => a.angle.CompareTo(b.angle));

            bool TooCloseToHero(float px, float pz) => Dist(px, pz, heroX, heroZ) < minHeroSeparationMeters;

            for (int i = 0; i < count; i++)
            {
                float ang = i * 2.39996f;
                float rad = minRingRadiusMeters + (i % 4) * ringStepMeters;
                float candX = ringCenterX + (float)Math.Cos(ang) * rad;
                float candZ = ringCenterZ + (float)Math.Sin(ang) * rad;

                if (TryResolveReachableSpawnPoint(nav, reachable, candX, candZ, 3, extraTileAllowed, out float rx, out float rz) &&
                    !TooCloseToHero(rx, rz))
                {
                    result.Add((rx, rz));
                    continue;
                }

                // Fallback determinístico espalhado exclusivamente pelas células alcançáveis do anel externo
                int poolIdx = (i * Math.Max(1, safePool.Count / Math.Max(1, count)) + (i % 5) * 3) % safePool.Count;
                var picked = safePool[poolIdx];
                result.Add((picked.x, picked.z));
            }

            return result;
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
