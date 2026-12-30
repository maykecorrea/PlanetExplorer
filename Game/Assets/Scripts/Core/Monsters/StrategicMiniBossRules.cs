using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Regras puras (zero UnityEngine) dos 4 Mini-Bosses Estratégicos AAA:
    /// - Respawn exato de 15 minutos (900 s), persistindo na sessão mesmo ao trocar de mapa.
    /// - Seleção justa de skills (máx. 1 telégrafo ativo entre os 4 Mini-Bosses).
    /// - Validação determinística das 4 arenas estratégicas em Khar-Dûn Cenário A.
    /// </summary>
    public static class StrategicMiniBossRules
    {
        /// <summary>Tempo oficial de renascimento de todo Mini-Boss Estratégico: 15 minutos (900 segundos).</summary>
        public const float RespawnDelaySeconds = 900f;

        public const float MinHeroSpawnClearanceMeters = 45f;
        public const float MinSocketSeparationMeters = 14f;
        public const float MinPairwiseMiniBossSeparationMeters = 24f;

        /// <summary>Formata o tempo restante de renascimento em "MM:SS" limpo (sem emojis/glifos quebrados).</summary>
        public static string FormatRespawnCountdown(float remainingSeconds)
        {
            if (float.IsNaN(remainingSeconds) || float.IsInfinity(remainingSeconds) || remainingSeconds <= 0f)
                return "00:00";

            int totalSec = (int)Math.Ceiling(remainingSeconds);
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            return $"{mins:00}:{secs:00}";
        }

        /// <summary>
        /// Seleciona o próximo índice de skill (0..2) de forma justa:
        /// prioriza a Suprema (slot 2) quando pronta e o alvo está ao alcance, senão Ward/Defend se escudo baixo,
        /// senão skill de dano pronta de maior alcance. Retorna -1 se nenhuma estiver pronta ou houver telégrafo ativo.
        /// </summary>
        public static int SelectNextMiniBossSkillIndex(
            PlanetaryMonsterSpeciesDef species,
            float[] cooldowns,
            float distToTargetMeters,
            float currentWard,
            float maxWard,
            bool anotherMiniBossTelegraphing)
        {
            if (species == null || species.Skills == null || species.Skills.Count < 3) return -1;
            if (cooldowns == null || cooldowns.Length < 3) return -1;
            if (anotherMiniBossTelegraphing) return -1;

            bool IsSelfWard(PlanetaryMonsterSkillDef sk) =>
                sk != null && (sk.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion || sk.GrantsWardPct > 0f);

            bool Ready(int idx)
            {
                var sk = species.Skills[idx];
                if (sk == null || cooldowns[idx] > 0.01f) return false;
                if (IsSelfWard(sk)) return true;
                return distToTargetMeters <= sk.RangeMeters;
            }

            float wardPct = maxWard > 1f ? (currentWard / maxWard) : 0f;
            bool skipWard = maxWard > 1f && wardPct >= 0.90f;

            // 1) Se tem habilidade de Ward/Protect (normalmente slot 1) e escudo caiu abaixo de 45%, tenta defender
            for (int i = 0; i < 3; i++)
            {
                var sk = species.Skills[i];
                if (IsSelfWard(sk) && maxWard > 1f && wardPct < 0.45f && Ready(i))
                    return i;
            }

            // 2) Suprema (slot 2) quando pronta e no alcance (sem desperdiçar ward >= 90%)
            if (Ready(2) && !(skipWard && IsSelfWard(species.Skills[2]))) return 2;

            // 3) Skills 0 ou 1 prontas (não desperdiça WardBastion quando escudo >= 90%)
            if (Ready(1) && !(skipWard && IsSelfWard(species.Skills[1]))) return 1;
            if (Ready(0) && !(skipWard && IsSelfWard(species.Skills[0]))) return 0;

            return -1;
        }

        /// <summary>
        /// Valida em C# puro que todas as 5 arenas estratégicas (4 do Drive + General Hidra da Pedreira) são andáveis,
        /// alcançáveis a partir de Socket_PlayerSpawn, afastadas do spawn inicial e livres de conflito com baús,
        /// checkpoints e Generais existentes (permitindo o par da Pedreira (53,37) vs Socket_MiniBoss_B (53,38) em células distintas).
        /// </summary>
        public static bool ValidateStrategicPlacements(KharDunCenarioAGridData grid, out List<string> errors)
        {
            errors = new List<string>();
            if (grid == null)
            {
                errors.Add("Grid de Khar-Dûn Cenário A é nulo.");
                return false;
            }

            var corePlacements = StrategicMiniBossCatalog.AllPlacements;
            if (corePlacements == null || corePlacements.Count != 4)
            {
                errors.Add($"Esperados 4 Mini-Bosses estratégicos base, encontrados {corePlacements?.Count ?? 0}.");
                return false;
            }

            var placements = StrategicMiniBossCatalog.AllCenarioAMiniBosses;
            if (placements == null || placements.Count != 5)
            {
                errors.Add($"Esperados 5 Mini-Bosses estratégicos ativos em Cenário A (incl. Hidra da Pedreira), encontrados {placements?.Count ?? 0}.");
                return false;
            }

            var hydra = StrategicMiniBossCatalog.QuarryHydraPlacement;
            if (hydra == null)
            {
                errors.Add("QuarryHydraPlacement (khardun_general_dragao_tres_cabecas) é nulo.");
                return false;
            }

            var reachable = grid.ComputeReachableFromSpawn(maxStepDelta: 1);
            var spawn = grid.Sockets.Find(s => s.Name == "Socket_PlayerSpawn");
            float spawnX = spawn != null ? KharDunCenarioAGridData.GridToWorldX(spawn.GridX) : 36.8f;
            float spawnZ = spawn != null ? KharDunCenarioAGridData.GridToWorldZ(spawn.GridY) : 72.0f;

            for (int i = 0; i < placements.Count; i++)
            {
                var p = placements[i];
                if (p == null)
                {
                    errors.Add($"Placement[{i}] é nulo.");
                    continue;
                }

                if (p.GridX < 1 || p.GridX >= KharDunCenarioAGridData.Width - 1
                    || p.GridY < 1 || p.GridY >= KharDunCenarioAGridData.Height - 1)
                {
                    errors.Add($"{p.SpeciesId}: fora dos limites internos do grid ({p.GridX},{p.GridY}).");
                    continue;
                }

                if (!grid.Walkable[p.GridX, p.GridY])
                    errors.Add($"{p.SpeciesId}: célula ({p.GridX},{p.GridY}) não é andável.");

                if (!reachable[p.GridX, p.GridY])
                    errors.Add($"{p.SpeciesId}: célula ({p.GridX},{p.GridY}) não é alcançável a partir do spawn.");

                float wx = KharDunCenarioAGridData.GridToWorldX(p.GridX);
                float wz = KharDunCenarioAGridData.GridToWorldZ(p.GridY);

                float distSpawn = FlatDist(wx, wz, spawnX, spawnZ);
                if (distSpawn < MinHeroSpawnClearanceMeters)
                    errors.Add($"{p.SpeciesId}: perto demais do spawn ({distSpawn:F1}m < {MinHeroSpawnClearanceMeters:F1}m).");

                // Separação entre os 5 Mini-Bosses
                for (int j = i + 1; j < placements.Count; j++)
                {
                    var q = placements[j];
                    if (q == null) continue;
                    float qx = KharDunCenarioAGridData.GridToWorldX(q.GridX);
                    float qz = KharDunCenarioAGridData.GridToWorldZ(q.GridY);
                    float d = FlatDist(wx, wz, qx, qz);
                    if (d < MinPairwiseMiniBossSeparationMeters)
                        errors.Add($"{p.SpeciesId} e {q.SpeciesId} muito próximos ({d:F1}m).");
                }

                bool isHydra = string.Equals(p.SpeciesId, StrategicMiniBossCatalog.IdHydraGeneral, StringComparison.OrdinalIgnoreCase);

                // Separação de baús, checkpoints, entrada da caverna e generais existentes
                for (int s = 0; s < grid.Sockets.Count; s++)
                {
                    var sock = grid.Sockets[s];
                    if (sock == null) continue;
                    bool protectedCat = sock.Category == KharDunSocketCategory.Chest
                                        || sock.Category == KharDunSocketCategory.Checkpoint
                                        || sock.Category == KharDunSocketCategory.CaveEntrance
                                        || sock.Category == KharDunSocketCategory.PersonagemLeste
                                        || sock.Category == KharDunSocketCategory.MiniBoss;
                    if (!protectedCat) continue;

                    // O socket próprio da Hidra representa ela mesma no grid.
                    if (isHydra && string.Equals(sock.Name, StrategicMiniBossCatalog.QuarryHydraSocketName, StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Na Pedreira do General, Hidra (53,37) e Socket_MiniBoss_B (53,38) dividem a arena em células adjacentes distintas.
                    if (isHydra && string.Equals(sock.Name, "Socket_MiniBoss_B", StringComparison.OrdinalIgnoreCase))
                    {
                        if (p.GridX == sock.GridX && p.GridY == sock.GridY)
                            errors.Add($"{p.SpeciesId}: ocupa a mesma célula que {sock.Name} ({p.GridX},{p.GridY}).");
                        continue;
                    }

                    float sx = KharDunCenarioAGridData.GridToWorldX(sock.GridX);
                    float sz = KharDunCenarioAGridData.GridToWorldZ(sock.GridY);
                    float d = FlatDist(wx, wz, sx, sz);
                    if (d < MinSocketSeparationMeters)
                        errors.Add($"{p.SpeciesId}: conflita com {sock.Name} ({d:F1}m < {MinSocketSeparationMeters:F1}m).");
                }
            }

            return errors.Count == 0;
        }

        private static float FlatDist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>
    /// Rastreador persistente em sessão (tempo monotônico) do respawn de 15 minutos (900 s) dos Mini-Bosses.
    /// Sobrevive a transições de cena (Caverna B/C / Nave-Mãe) para que o jogador não burle o timer recarregando o mapa.
    /// </summary>
    public sealed class StrategicMiniBossRespawnTracker
    {
        public static readonly StrategicMiniBossRespawnTracker Shared = new StrategicMiniBossRespawnTracker();

        private readonly Dictionary<string, float> _respawnAtSec =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        public void RecordDefeat(string speciesId, float nowSec, float delaySeconds = StrategicMiniBossRules.RespawnDelaySeconds)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return;
            float safeDelay = delaySeconds > 0f ? delaySeconds : StrategicMiniBossRules.RespawnDelaySeconds;
            _respawnAtSec[speciesId.Trim()] = nowSec + safeDelay;
        }

        public float GetRemainingRespawnSeconds(string speciesId, float nowSec)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return 0f;
            if (!_respawnAtSec.TryGetValue(speciesId.Trim(), out float readyAt))
                return 0f;
            float rem = readyAt - nowSec;
            if (rem <= 0f)
            {
                _respawnAtSec.Remove(speciesId.Trim());
                return 0f;
            }
            return rem;
        }

        public bool IsRespawning(string speciesId, float nowSec) => GetRemainingRespawnSeconds(speciesId, nowSec) > 0f;

        public void Clear(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return;
            _respawnAtSec.Remove(speciesId.Trim());
        }

        public void ResetAll()
        {
            _respawnAtSec.Clear();
        }
    }
}
