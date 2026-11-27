using System;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Regras táticas estilo FFT usadas no combate em tempo real no próprio mapa (substitui a antiga Arena Paralela):
    /// - Altura: mesmos números da Arena (|Δ| &lt; 0,35 m = neutro; acima +10%..+30%; abaixo -8%..-20%).
    /// - Arco (Frente/Flanco/Costas): FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc + ComputeDirectionalBounds.
    /// Altura só é ganha andando por rampas/escadas andáveis (WalkGridNavGraph, Δ máx. 1 degrau) — sem pulo de penhasco
    /// e sem dano de queda.
    /// </summary>
    public static class TacticalTerrainRules
    {
        public static float ComputeHeightAdvantageMultiplier(float attackerY, float defenderY)
        {
            float delta = attackerY - defenderY;
            if (Math.Abs(delta) < 0.35f) return 1.0f;
            if (delta > 0f)
            {
                float t = Math.Min(1.0f, (delta - 0.35f) / 1.45f);
                return 1.10f + 0.20f * t; // +10% .. +30%
            }
            else
            {
                float t = Math.Min(1.0f, (-delta - 0.35f) / 1.45f);
                return 0.92f - 0.12f * t; // -8% .. -20%
            }
        }

        public static RelativeArc ComputeArc(float attackerX, float attackerZ, float targetX, float targetZ, float targetFacingYawDeg) =>
            FFXI.FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc(attackerX, attackerZ, targetX, targetZ, targetFacingYawDeg);

        /// <summary>Multiplicador de arco sorteado dentro das faixas oficiais (Frente 0,90–1,08 | Flanco 1,12–1,36 | Costas 1,30–1,65).</summary>
        public static float RollArcMultiplier(RelativeArc arc, int attackerDex, Random rng)
        {
            var (min, max) = FFXI.FFXIEnvironmentAndPhysicsSystem.ComputeDirectionalBounds(arc, attackerDex);
            double r = rng != null ? rng.NextDouble() : 0.5;
            return (float)(min + (max - min) * r);
        }

        public static string ArcLabel(RelativeArc arc) =>
            arc == RelativeArc.Back ? "COSTAS" : (arc == RelativeArc.Flank ? "FLANCO" : "");
    }
}
