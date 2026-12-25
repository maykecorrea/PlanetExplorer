using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.VaelMora
{
    public sealed class VmMobPlacement
    {
        public VaelMoraMobKind Kind;
        public string Id;
        public VaelMoraZone Zone;
        public VmVec2 Pos;
        /// <summary>Bônus de nível por profundidade no mapa (+0..+3): quanto mais fundo no mapa/caverna, maior o nível.</summary>
        public int DepthLevelBonus;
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
            // Ruínas externas (anel 30–50 m do centro das ruínas 704,504, longe do pedestal, da elite e da Passagem Partida)
            P(VaelMoraMobKind.SlimeRapido, "slime_rapido_ruinas_1", VaelMoraZone.RuinasAfundadas, 738f, 504f, 744f, 500f),
            P(VaelMoraMobKind.SlimeRapido, "slime_rapido_ruinas_2", VaelMoraZone.RuinasAfundadas, 747f, 520f, 753f, 516f),
            P(VaelMoraMobKind.SlimeAtirador, "slime_atirador_ruinas_1", VaelMoraZone.RuinasAfundadas, 730f, 526f),
            P(VaelMoraMobKind.SlimeAtirador, "slime_atirador_ruinas_2", VaelMoraZone.RuinasAfundadas, 727f, 544f),
            P(VaelMoraMobKind.SlimeBruto, "slime_bruto_ruinas", VaelMoraZone.RuinasAfundadas, 710f, 537f, 716f, 533f),
            // Rota do Abismo (margem seca ao nordeste da lagoa, < 80 m de AbyssDivePoint 756,252; píer livre)
            P(VaelMoraMobKind.SlimeRapido, "slime_rapido_abismo", VaelMoraZone.AbismoSubmerso, 810f, 283f, 816f, 279f),
            P(VaelMoraMobKind.SlimeAtirador, "slime_atirador_abismo", VaelMoraZone.AbismoSubmerso, 786f, 282f),
            P(VaelMoraMobKind.SlimeBruto, "slime_bruto_abismo", VaelMoraZone.AbismoSubmerso, 800f, 296f, 806f, 292f),
            // Bosque de Vidro: Guardiões errantes nas clareiras (folga >= 4 m de obstáculos e troncos)
            P(VaelMoraMobKind.GuardiaoCristalBosque, "guardiao_bosque_1", VaelMoraZone.BosqueDeVidro, 328f, 504f, 334f, 501f, 330f, 509f),
            P(VaelMoraMobKind.GuardiaoCristalBosque, "guardiao_bosque_2", VaelMoraZone.BosqueDeVidro, 344f, 504f, 350f, 501f, 346f, 509f),
            P(VaelMoraMobKind.GuardiaoCristalBosque, "guardiao_bosque_3", VaelMoraZone.BosqueDeVidro, 360f, 504f, 366f, 501f, 362f, 509f),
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

        /// <summary>Raio do corpo para colisão com troncos/pilares (m).</summary>
        public static float BodyRadius(VaelMoraMobKind k)
        {
            switch (k)
            {
                case VaelMoraMobKind.AracnideoVenenoCaverna: return 1.45f;
                case VaelMoraMobKind.AracnideoOsseo: return 1.05f;
                case VaelMoraMobKind.GuardiaoCristalBosque: case VaelMoraMobKind.SlimeBruto: case VaelMoraMobKind.CriaturaDaFossa: return 1.0f;
                case VaelMoraMobKind.SlimeAtirador: return 0.7f;
                default: return 0.5f;
            }
        }

        private static VmMobPlacement[] _cavernCache;

        /// <summary>
        /// 36 Aracnídeos (22 Aracnídeos Ósseos + 14 Matriarcas Abissais de Obsidiana) espalhados por todas as galerias,
        /// naves laterais e corredores da Grande Caverna Subterrânea da Serpente (112×112 m) para gameplay intenso e duradouro,
        /// mantendo um raio limpo de 17 m ao redor do Altar de Julgamento.
        /// </summary>
        public static VmMobPlacement[] SerpentCavern => _cavernCache ?? (_cavernCache = BuildSerpentCavernSpawns());

        private static VmMobPlacement[] BuildSerpentCavernSpawns()
        {
            // (kind, id, lx, lz, patrolDx, patrolDz) em coordenadas locais da Grande Caverna (lx ∈ [-50..+50], lz ∈ [-68..+30])
            var specs = new (VaelMoraMobKind kind, string id, float lx, float lz, float px, float pz)[]
            {
                // ---- Ala 1: Galeria de Entrada Sul (lz = -67 .. -50) — primeira emboscada ao atravessar o Portal Sul
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_01", -11f, -66f,  -5f, -59f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_02",  11f, -66f,   5f, -59f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_01",  0f, -57f,   7f, -55f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_03", -26f, -64f, -19f, -58f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_04",  26f, -64f,  19f, -58f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_02",-42f, -62f, -35f, -55f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_03", 42f, -62f,  35f, -55f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_05", -43f, -55f, -41f, -45f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_06",  43f, -55f,  41f, -45f),

                // ---- Ala 2: Nave Inferior & Colunata Sul (lz = -48 .. -28)
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_07", -14f, -46f,  -8f, -39f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_08",  14f, -46f,   8f, -39f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_04",-28f, -39f, -23f, -32f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_05", 28f, -39f,  23f, -32f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_09",  -4f, -34f,   6f, -33f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_10", -44f, -36f, -43f, -27f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_11",  44f, -36f,  43f, -27f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_06",-16f, -29f,  -9f, -24f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_07", 16f, -29f,   9f, -24f),

                // ---- Ala 3: Galerias Laterais Oeste e Leste (lx = ±30..±49, lz = -22 .. +8) — flancos sombrios
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_12", -46f, -20f, -41f, -12f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_08",-32f, -14f, -29f,  -6f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_13", -46f,  -4f, -41f,   3f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_14", -25f,  -8f, -22f,   2f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_15",  46f, -20f,  41f, -12f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_09", 32f, -14f,  29f,  -6f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_16",  46f,  -4f,  41f,   3f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_17",  25f,  -8f,  22f,   2f),

                // ---- Ala 4: Transepto & Câmaras Superiores antes do Trono da Serpente (lz = +10 .. +31)
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_10",-45f,  10f, -42f,  18f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_18", -32f,  21f, -26f,  26f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_11",-46f,  27f, -43f,  20f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_19", -22f,  27f, -15f,  29f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_12", 45f,  10f,  42f,  18f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_20",  32f,  21f,  26f,  26f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_13", 46f,  27f,  43f,  20f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_21",  22f,  27f,  15f,  29f),
                (VaelMoraMobKind.AracnideoVenenoCaverna,"cavern_veneno_14",  0f,  26f,   8f,  28f),
                (VaelMoraMobKind.AracnideoOsseo,        "cavern_osseo_22",  -9f,  24f,   9f,  24f),
            };

            var list = new VmMobPlacement[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                var p0 = VaelMoraLayout.SerpentLocalToWorld(sp.lx, sp.lz);
                var p1 = VaelMoraLayout.SerpentLocalToWorld(sp.px, sp.pz);
                list[i] = new VmMobPlacement
                {
                    Kind = sp.kind,
                    Id = sp.id,
                    Zone = VaelMoraZone.CovilDaSerpente,
                    Pos = p0,
                    DepthLevelBonus = MapDepthLevelRules.ComputeVaelMoraSerpentCavernDepthBonusFromLocalZ(sp.lz),
                    Patrol = new[] { p0, p1 }
                };
            }
            return list;
        }

        /// <summary>
        /// Patrulhas iniciais ao redor dos arredores da Margem dos Destroços (24 m – 62 m do ponto de chegada),
        /// garantindo ação, vida e combate já nos primeiros minutos da Fase 2 sem invadir a base segura imediata da nave.
        /// </summary>
        public static readonly VmMobPlacement[] MargemEarlyOutskirts =
        {
            P(VaelMoraMobKind.SlimeRapido,   "margem_slime_rapido_1",   VaelMoraZone.MargemDosDestrocos, 532f, 116f, 538f, 112f),
            P(VaelMoraMobKind.SlimeRapido,   "margem_slime_rapido_2",   VaelMoraZone.MargemDosDestrocos, 556f, 116f, 562f, 112f),
            P(VaelMoraMobKind.SlimeAtirador, "margem_slime_atirador_1", VaelMoraZone.MargemDosDestrocos, 519f, 142f, 525f, 138f),
            P(VaelMoraMobKind.SlimeAtirador, "margem_slime_atirador_2", VaelMoraZone.MargemDosDestrocos, 533f, 161f, 539f, 157f),
            P(VaelMoraMobKind.SlimeRapido,   "margem_slime_rapido_3",   VaelMoraZone.MargemDosDestrocos, 515f, 162f, 521f, 158f),
            P(VaelMoraMobKind.SlimeRapido,   "margem_slime_rapido_4",   VaelMoraZone.MargemDosDestrocos, 500f, 144f, 506f, 140f),
            P(VaelMoraMobKind.SlimeBruto,    "margem_slime_bruto_1",    VaelMoraZone.MargemDosDestrocos, 500f, 160f, 506f, 156f),
            P(VaelMoraMobKind.SlimeBruto,    "margem_slime_bruto_2",    VaelMoraZone.MargemDosDestrocos, 488f, 154f, 494f, 150f),
            P(VaelMoraMobKind.SlimeAtirador, "margem_slime_atirador_3", VaelMoraZone.MargemDosDestrocos, 476f, 148f, 482f, 144f),
        };

        public const int SwarmMultiplier = 14;
        public const int DefaultSwarmExtraCount = 152; // densidade vibrante pelo mapa 1000x1000 incluindo arredores da chegada

        private static VmMobPlacement[] _swarmCache;

        /// <summary>
        /// Enxame determinístico distribuído pela superfície caminhável de 1000×1000 m,
        /// respeitando estritamente todas as zonas proibidas (Portão/Pontes/Covil), a base segura imediata da nave,
        /// ácido, ravina, troncos e zonas seguras de spawn/NPC.
        /// </summary>
        public static VmMobPlacement[] SwarmSurface => _swarmCache ?? (_swarmCache = GenerateSwarmSurface(DefaultSwarmExtraCount));

        public static VmMobPlacement[] GenerateSwarmSurface(int targetCount)
        {
            var result = new List<VmMobPlacement>(targetCount);
            var placed = new List<VmVec2>(targetCount + Surface.Length + MargemEarlyOutskirts.Length);
            for (int i = 0; i < Surface.Length; i++) placed.Add(Surface[i].Pos);
            for (int i = 0; i < MargemEarlyOutskirts.Length; i++) placed.Add(MargemEarlyOutskirts[i].Pos);

            var rng = new System.Random(30501);
            var pier = new VmCapsule("pier", new VmVec2(VaelMoraLayout.AbyssLagoonCenter.X - 82f, VaelMoraLayout.AbyssLagoonCenter.Z + 28f), VaelMoraLayout.AbyssDivePoint, 2f);
            var southBridge = VaelMoraLayout.GetRoute("ponte_sul")?.Shape;
            const float minSpacing = 10.5f;

            int attempts = 0;
            int maxAttempts = targetCount * 60;
            while (result.Count < targetCount && attempts < maxAttempts)
            {
                attempts++;
                float x = 24f + (float)rng.NextDouble() * (VaelMoraLayout.Size - 48f);
                float z = 24f + (float)rng.NextDouble() * (VaelMoraLayout.Size - 48f);
                var p = new VmVec2(x, z);

                if (IsForbidden(p) || VaelMoraLayout.IsAcidWater(p, false) || VaelMoraLayout.IsChasm(p)) continue;

                // Mantém livre apenas o acampamento imediato ao redor do spawn/nave/descanso (20–24 m) para que o início já tenha vida ao redor
                if (VmVec2.Distance(p, VaelMoraLayout.PlayerSpawn) < 24f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.LandingShip) < 22f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.RestPoint) < 16f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.ScannerOutpost) < 15f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.AureliaEncounterSpot) < 18f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) < VaelMoraLayout.TempleHallRadius + 8f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.TemplePortico) < 14f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.GiantTreeArena) < 24f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.RuinsHouseCheckpoint) < 14f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.RuinsPrismPedestal) < 16f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.RuinsEliteSpot) < 14f) continue;
                if (pier.DistanceTo(p) < 10f) continue;
                if (southBridge != null && southBridge.DistanceTo(p) < 16f) continue;

                var zone = VaelMoraLayout.ZoneAt(p, eastShortcutOpen: false);
                VaelMoraMobKind kind = PickSwarmKind(zone, p, rng);
                float body = BodyRadius(kind);
                if (TreeClearance(p) < body + 0.7f) continue;

                bool tooClose = false;
                for (int i = 0; i < placed.Count; i++)
                {
                    if (VmVec2.Distance(p, placed[i]) < minSpacing) { tooClose = true; break; }
                }
                if (tooClose) continue;

                // Ronda curta (2 pontos) se o destino próximo também estiver livre
                var patrol = System.Array.Empty<VmVec2>();
                float ang = (float)(rng.NextDouble() * System.Math.PI * 2.0);
                float stepDist = 4.5f + (float)rng.NextDouble() * 5.0f;
                var p2 = new VmVec2(p.X + (float)System.Math.Cos(ang) * stepDist, p.Z + (float)System.Math.Sin(ang) * stepDist);
                if (VaelMoraLayout.IsInsideMap(p2) && !IsForbidden(p2) && !VaelMoraLayout.IsAcidWater(p2, false)
                    && !VaelMoraLayout.IsChasm(p2) && TreeClearance(p2) >= body + 0.7f)
                {
                    patrol = new[] { p, p2 };
                }

                placed.Add(p);
                result.Add(new VmMobPlacement
                {
                    Kind = kind,
                    Id = $"swarm_{result.Count + 1:000}",
                    Zone = zone,
                    Pos = p,
                    DepthLevelBonus = MapDepthLevelRules.ComputeVaelMoraSurfaceDepthBonus(p.X, p.Z),
                    Patrol = patrol
                });
            }

            return result.ToArray();
        }

        private static VaelMoraMobKind PickSwarmKind(VaelMoraZone zone, VmVec2 p, System.Random rng)
        {
            double r = rng.NextDouble();
            if (zone == VaelMoraZone.BosqueDeVidro || zone == VaelMoraZone.ClareiraAncestral || p.X < 370f)
            {
                if (r < 0.45) return VaelMoraMobKind.GuardiaoCristalBosque;
                if (r < 0.72) return VaelMoraMobKind.SlimeRapido;
                if (r < 0.88) return VaelMoraMobKind.SlimeAtirador;
                return VaelMoraMobKind.SlimeBruto;
            }
            if (zone == VaelMoraZone.TemploDoPendulo || p.Z > 640f)
            {
                if (r < 0.40) return VaelMoraMobKind.GuardiaoCristalBosque;
                if (r < 0.65) return VaelMoraMobKind.SlimeAtirador;
                if (r < 0.85) return VaelMoraMobKind.SlimeRapido;
                return VaelMoraMobKind.SlimeBruto;
            }
            if (r < 0.46) return VaelMoraMobKind.SlimeRapido;
            if (r < 0.76) return VaelMoraMobKind.SlimeAtirador;
            if (r < 0.92) return VaelMoraMobKind.SlimeBruto;
            return VaelMoraMobKind.GuardiaoCristalBosque;
        }

        private static VmCapsule Expanded(VmCapsule c, float by) => new VmCapsule(c.Id, c.A, c.B, c.HalfWidth + by);

        private static VmMobPlacement P(VaelMoraMobKind k, string id, VaelMoraZone z, float x, float zz, params float[] patrol)
        {
            var pts = new List<VmVec2>();
            if (patrol.Length > 0) pts.Add(new VmVec2(x, zz));
            for (int i = 0; i + 1 < patrol.Length; i += 2) pts.Add(new VmVec2(patrol[i], patrol[i + 1]));
            return new VmMobPlacement
            {
                Kind = k,
                Id = id,
                Zone = z,
                Pos = new VmVec2(x, zz),
                DepthLevelBonus = MapDepthLevelRules.ComputeVaelMoraSurfaceDepthBonus(x, zz),
                Patrol = pts.ToArray()
            };
        }
    }
}
