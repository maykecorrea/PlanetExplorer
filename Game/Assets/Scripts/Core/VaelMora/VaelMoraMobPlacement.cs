using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    public sealed class VmMobPlacement
    {
        public VaelMoraMobKind Kind;
        public string Id;
        public VaelMoraZone Zone;
        public VmVec2 Pos;
        /// <summary>Ronda (waypoints em XZ). Vazio = fica no ponto até ver o herói.</summary>
        public VmVec2[] Patrol = new VmVec2[0];
    }

    /// <summary>
    /// Mobs comuns da fase 3 com os modelos do Mayke (06/12/2026):
    /// slimes nas Ruínas externas e na rota seca até o píer do Abismo (no labirinto eles entram pelos marcadores 1/2/3),
    /// Criatura da Fossa no labirinto (marcador 4) e Guardiões de Cristal errantes no Bosque de Vidro.
    /// Regra: NENHUM mob no caminho final (Portão de Luz + 4 pontes) nem no Covil da Serpente (zona, Passagem Partida e atalho leste).
    /// </summary>
    public static class VaelMoraMobPlacement
    {
        public const float FinalPathClearance = 14f;
        public const float LairClearance = 10f;

        public static readonly VmMobPlacement[] Surface =
        {
            // Ruínas externas (anel 35–50 m do centro das ruínas, longe do pedestal, da elite e da Passagem Partida)
            P(VaelMoraMobKind.SlimeRapido, "slime_rapido_ruinas_1", VaelMoraZone.RuinasAfundadas, 318f, 232f, 326f, 218f, 312f, 222f),
            P(VaelMoraMobKind.SlimeRapido, "slime_rapido_ruinas_2", VaelMoraZone.RuinasAfundadas, 326f, 280f, 314f, 270f),
            P(VaelMoraMobKind.SlimeAtirador, "slime_atirador_ruinas_1", VaelMoraZone.RuinasAfundadas, 338f, 212f),
            P(VaelMoraMobKind.SlimeAtirador, "slime_atirador_ruinas_2", VaelMoraZone.RuinasAfundadas, 390f, 232f),
            P(VaelMoraMobKind.SlimeBruto, "slime_bruto_ruinas", VaelMoraZone.RuinasAfundadas, 394f, 252f, 398f, 238f),
            // Rota do Abismo (margem seca ao sul do braço SE, antes do píer de mergulho; o píer fica livre)
            P(VaelMoraMobKind.SlimeRapido, "slime_rapido_abismo", VaelMoraZone.AbismoSubmerso, 330f, 92f, 342f, 100f),
            P(VaelMoraMobKind.SlimeAtirador, "slime_atirador_abismo", VaelMoraZone.AbismoSubmerso, 304f, 100f),
            P(VaelMoraMobKind.SlimeBruto, "slime_bruto_abismo", VaelMoraZone.AbismoSubmerso, 316f, 124f, 306f, 116f),
            // Bosque de Vidro: Guardiões errantes (1 e 3 no corredor sem árvores (z≈255) que vem da ponte de raízes; 2 entre as árvores a oeste da trilha de raízes)
            P(VaelMoraMobKind.GuardiaoCristalBosque, "guardiao_bosque_1", VaelMoraZone.BosqueDeVidro, 126f, 256f, 144f, 254f, 134f, 250f),
            P(VaelMoraMobKind.GuardiaoCristalBosque, "guardiao_bosque_2", VaelMoraZone.BosqueDeVidro, 154f, 284f, 157f, 273f, 162f, 290f),
            P(VaelMoraMobKind.GuardiaoCristalBosque, "guardiao_bosque_3", VaelMoraZone.BosqueDeVidro, 172f, 255f, 182f, 253f, 176f, 261f),
        };

        /// <summary>Caminho final (Portão de Luz e as 4 pontes) ou Covil da Serpente (zona, Passagem Partida, atalho leste do Templo).</summary>
        public static bool IsForbidden(VmVec2 p)
        {
            if (VmVec2.Distance(p, VaelMoraLayout.Center) <= VaelMoraLayout.GateIslandRadius + FinalPathClearance) return true;
            foreach (var r in VaelMoraLayout.Routes)
            {
                if (r.Kind == VmRouteKind.Ponte && Expanded(r.Shape, FinalPathClearance).Contains(p)) return true;
                if ((r.Kind == VmRouteKind.PassagemPartida || r.Kind == VmRouteKind.AtalhoLesteDoTemplo) && Expanded(r.Shape, FinalPathClearance).Contains(p)) return true;
            }
            var lair = VaelMoraLayout.GetZone(VaelMoraZone.CovilDaSerpente);
            return lair != null && VmVec2.Distance(p, lair.Center) <= lair.Radius + LairClearance;
        }

        /// <summary>Raio "visual" de um tronco de árvore de vidro (raízes abertas) em múltiplos do raio do colisor.</summary>
        public const float TrunkVisualFactor = 2.6f;
        private static List<(VmVec2 p, float r)> _trunks;

        /// <summary>Folga (m) entre o ponto e o tronco de árvore mais próximo (já descontado o raio visual). Positivo = livre.</summary>
        public static float TreeClearance(VmVec2 p)
        {
            if (_trunks == null)
            {
                _trunks = new List<(VmVec2, float)>();
                foreach (var pl in VaelMoraMapPlan.Placements)
                {
                    var piece = VaelMoraMapPlan.GetPiece(pl.Piece);
                    if (piece == null || piece.Collider != VmPieceCollider.Trunk) continue;
                    _trunks.Add((pl.Pos, piece.TrunkRadius * System.Math.Max(pl.ScaleX, pl.ScaleZ) * TrunkVisualFactor));
                }
            }
            float best = float.MaxValue;
            foreach (var t in _trunks)
            {
                float d = VmVec2.Distance(p, t.p) - t.r;
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>Raio do corpo para colisão com troncos (m).</summary>
        public static float BodyRadius(VaelMoraMobKind k)
        {
            switch (k)
            {
                case VaelMoraMobKind.GuardiaoCristalBosque: case VaelMoraMobKind.SlimeBruto: case VaelMoraMobKind.CriaturaDaFossa: return 1.0f;
                case VaelMoraMobKind.SlimeAtirador: return 0.7f;
                default: return 0.5f;
            }
        }

        private static VmCapsule Expanded(VmCapsule c, float by) => new VmCapsule(c.Id, c.A, c.B, c.HalfWidth + by);

        private static VmMobPlacement P(VaelMoraMobKind k, string id, VaelMoraZone z, float x, float zz, params float[] patrol)
        {
            var pts = new List<VmVec2>();
            if (patrol.Length > 0) pts.Add(new VmVec2(x, zz));
            for (int i = 0; i + 1 < patrol.Length; i += 2) pts.Add(new VmVec2(patrol[i], patrol[i + 1]));
            return new VmMobPlacement { Kind = k, Id = id, Zone = z, Pos = new VmVec2(x, zz), Patrol = pts.ToArray() };
        }
    }
}
