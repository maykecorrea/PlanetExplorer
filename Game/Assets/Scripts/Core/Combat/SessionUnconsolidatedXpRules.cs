using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Segmentos prontos para renderização da barra de XP (Espaço 3D e Superfície):
    /// - 0 .. ConsolidatedFill01: XP já consolidado/salvo (brilho normal).
    /// - ConsolidatedFill01 .. TotalFill01: XP adquirido nesta sessão, ainda NÃO consolidado
    ///   (renderizado com efeito levemente escuro; perdido ao morrer antes de retornar à Nave-Mãe Planetária).
    /// </summary>
    public readonly struct SessionXpBarSegments
    {
        public readonly float ConsolidatedFill01;
        public readonly float TotalFill01;
        public readonly float UnconsolidatedStart01;
        public readonly float UnconsolidatedEnd01;
        public readonly long UnconsolidatedXp;
        public readonly bool HasUnconsolidatedXp;
        public readonly bool HasUnconsolidatedLevelUp;

        public SessionXpBarSegments(
            float consolidatedFill01,
            float totalFill01,
            float unconsolidatedStart01,
            float unconsolidatedEnd01,
            long unconsolidatedXp,
            bool hasUnconsolidatedXp,
            bool hasUnconsolidatedLevelUp)
        {
            ConsolidatedFill01 = consolidatedFill01;
            TotalFill01 = totalFill01;
            UnconsolidatedStart01 = unconsolidatedStart01;
            UnconsolidatedEnd01 = unconsolidatedEnd01;
            UnconsolidatedXp = unconsolidatedXp;
            HasUnconsolidatedXp = hasUnconsolidatedXp;
            HasUnconsolidatedLevelUp = hasUnconsolidatedLevelUp;
        }
    }

    /// <summary>
    /// Regras puras (Core · zero UnityEngine) de XP de Sessão Não Consolidado (Risco vs. Retorno à Nave-Mãe Planetária):
    /// - Todo XP ganho durante a expedição começa como XP não consolidado (em risco).
    /// - Se o jogador morrer antes de retornar à Nave-Mãe Planetária (Base Central) ou salvar em Checkpoint,
    ///   perde TODO o XP não consolidado conquistado na sessão.
    /// - Ao retornar à Nave-Mãe Planetária e clicar para acoplar/retornar, o XP é consolidado e salvo como Checkpoint.
    /// </summary>
    public static class SessionUnconsolidatedXpRules
    {
        public static void EnsureBaselineInitialized(CombatUnitState unit)
        {
            if (unit == null) return;
            int safeLv = Math.Max(1, unit.Level);
            int safeXp = Math.Max(0, unit.Experience);

            if (unit.ConsolidatedLevel <= 0)
            {
                unit.ConsolidatedLevel = safeLv;
                unit.ConsolidatedExperience = safeXp;
                return;
            }

            long curTotal = DeathRewindNoticeRules.TotalXp(safeLv, safeXp);
            long baseTotal = DeathRewindNoticeRules.TotalXp(unit.ConsolidatedLevel, unit.ConsolidatedExperience);
            if (baseTotal > curTotal)
            {
                // Se o nível/XP atual foi reduzido externamente (ex.: rewind ou reset), sincroniza linha de base para baixo.
                unit.ConsolidatedLevel = safeLv;
                unit.ConsolidatedExperience = safeXp;
            }
        }

        public static void EnsureBaselineInitialized(IList<CombatUnitState> units)
        {
            if (units == null) return;
            for (int i = 0; i < units.Count; i++)
                EnsureBaselineInitialized(units[i]);
        }

        public static long GetUnconsolidatedXp(CombatUnitState unit)
        {
            if (unit == null) return 0L;
            EnsureBaselineInitialized(unit);
            long curTotal = DeathRewindNoticeRules.TotalXp(unit.Level, unit.Experience);
            long baseTotal = DeathRewindNoticeRules.TotalXp(unit.ConsolidatedLevel, unit.ConsolidatedExperience);
            return Math.Max(0L, curTotal - baseTotal);
        }

        public static SessionXpBarSegments ComputeBarSegments(CombatUnitState unit)
        {
            if (unit == null)
                return new SessionXpBarSegments(0f, 0f, 0f, 0f, 0L, false, false);

            EnsureBaselineInitialized(unit);
            return ComputeBarSegments(unit.Level, unit.Experience, unit.ConsolidatedLevel, unit.ConsolidatedExperience);
        }

        public static SessionXpBarSegments ComputeBarSegments(
            int currentLevel,
            int currentXp,
            int consolidatedLevel,
            int consolidatedXp)
        {
            int safeLv = Math.Max(1, currentLevel);
            int safeCurXp = Math.Max(0, currentXp);
            int safeConsLv = consolidatedLevel > 0 ? consolidatedLevel : safeLv;
            int safeConsXp = consolidatedLevel > 0 ? Math.Max(0, consolidatedXp) : safeCurXp;

            int req = Math.Max(1, ExperienceSystem.XpForNextLevel(safeLv));
            float totalFill = Clamp01(safeCurXp / (float)req);

            long curTotal = DeathRewindNoticeRules.TotalXp(safeLv, safeCurXp);
            long baseTotal = DeathRewindNoticeRules.TotalXp(safeConsLv, safeConsXp);
            long unconsolidated = Math.Max(0L, curTotal - baseTotal);

            if (unconsolidated <= 0L)
            {
                return new SessionXpBarSegments(
                    consolidatedFill01: totalFill,
                    totalFill01: totalFill,
                    unconsolidatedStart01: totalFill,
                    unconsolidatedEnd01: totalFill,
                    unconsolidatedXp: 0L,
                    hasUnconsolidatedXp: false,
                    hasUnconsolidatedLevelUp: false);
            }

            if (safeConsLv < safeLv)
            {
                // Subiu de nível durante a sessão sem consolidar: toda a barra do nível atual está pendente/escura!
                return new SessionXpBarSegments(
                    consolidatedFill01: 0f,
                    totalFill01: totalFill,
                    unconsolidatedStart01: 0f,
                    unconsolidatedEnd01: totalFill,
                    unconsolidatedXp: unconsolidated,
                    hasUnconsolidatedXp: true,
                    hasUnconsolidatedLevelUp: true);
            }

            float consFill = Math.Min(totalFill, Clamp01(safeConsXp / (float)req));
            return new SessionXpBarSegments(
                consolidatedFill01: consFill,
                totalFill01: totalFill,
                unconsolidatedStart01: consFill,
                unconsolidatedEnd01: totalFill,
                unconsolidatedXp: unconsolidated,
                hasUnconsolidatedXp: true,
                hasUnconsolidatedLevelUp: false);
        }

        /// <summary>
        /// Consolida permanentemente todo o XP da sessão para a party ativa e reserva.
        /// Retorna o XP consolidado do líder (ou o maior valor consolidado na party se o líder estiver em 0).
        /// </summary>
        public static long ConsolidateSquad(IList<CombatUnitState> activeSquad, IList<CombatUnitState> reserveSquad = null)
        {
            long leaderBanked = 0L;
            long maxBanked = 0L;

            if (activeSquad != null)
            {
                for (int i = 0; i < activeSquad.Count; i++)
                {
                    var u = activeSquad[i];
                    if (u == null) continue;
                    long banked = ConsolidateUnit(u);
                    if (i == 0) leaderBanked = banked;
                    if (banked > maxBanked) maxBanked = banked;
                }
            }

            if (reserveSquad != null)
            {
                for (int i = 0; i < reserveSquad.Count; i++)
                {
                    var u = reserveSquad[i];
                    if (u == null) continue;
                    long banked = ConsolidateUnit(u);
                    if (banked > maxBanked) maxBanked = banked;
                }
            }

            return leaderBanked > 0L ? leaderBanked : maxBanked;
        }

        private static long ConsolidateUnit(CombatUnitState unit)
        {
            EnsureBaselineInitialized(unit);
            long pending = GetUnconsolidatedXp(unit);
            unit.ConsolidatedLevel = Math.Max(1, unit.Level);
            unit.ConsolidatedExperience = Math.Max(0, unit.Experience);
            return pending;
        }

        /// <summary>
        /// Morte antes de retornar à Nave-Mãe Planetária: remove TODO o XP não consolidado de toda a party,
        /// restaurando cada unidade para (ConsolidatedLevel, ConsolidatedExperience) e removendo pontos de atributo não salvos ganhos nos níveis perdidos.
        /// </summary>
        public static bool ForfeitUnconsolidatedXp(
            IList<CombatUnitState> activeSquad,
            IList<CombatUnitState> reserveSquad,
            out long leaderXpLost,
            out int leaderLevelsLost)
        {
            leaderXpLost = 0L;
            leaderLevelsLost = 0;
            bool anyLost = false;

            if (activeSquad != null)
            {
                for (int i = 0; i < activeSquad.Count; i++)
                {
                    var u = activeSquad[i];
                    if (u == null) continue;
                    if (ForfeitUnit(u, out long xpLost, out int lvLost))
                    {
                        anyLost = true;
                        if (i == 0)
                        {
                            leaderXpLost = xpLost;
                            leaderLevelsLost = lvLost;
                        }
                    }
                }
            }

            if (reserveSquad != null)
            {
                for (int i = 0; i < reserveSquad.Count; i++)
                {
                    var u = reserveSquad[i];
                    if (u == null) continue;
                    if (ForfeitUnit(u, out _, out _))
                        anyLost = true;
                }
            }

            return anyLost;
        }

        private static bool ForfeitUnit(CombatUnitState unit, out long xpLost, out int levelsLost)
        {
            EnsureBaselineInitialized(unit);
            xpLost = GetUnconsolidatedXp(unit);
            levelsLost = Math.Max(0, unit.Level - unit.ConsolidatedLevel);
            if (xpLost <= 0L && levelsLost <= 0)
                return false;

            unit.Level = Math.Max(1, unit.ConsolidatedLevel);
            unit.Experience = Math.Max(0, unit.ConsolidatedExperience);

            if (levelsLost > 0)
            {
                int removePts = levelsLost * ExperienceSystem.AttributePointsPerLevel;
                unit.UnspentAttributePoints = Math.Max(0, unit.UnspentAttributePoints - removePts);
                if (unit.CurrentHp > unit.MaxHp) unit.CurrentHp = unit.MaxHp;
                if (unit.CurrentMp > unit.MaxMp) unit.CurrentMp = unit.MaxMp;
            }

            return true;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
