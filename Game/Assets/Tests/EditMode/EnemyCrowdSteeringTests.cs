using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Movimento dos monstros de Khar-Dûn (EnemyCrowdSteering): separação/cerco, string-pulling, aggro em bando,
    /// passeio do Idle e escalonamento do repath — sempre validados no grid 1/0 (nunca célula 0, nunca penhasco).
    /// </summary>
    public class EnemyCrowdSteeringTests
    {
        private const float Tile = 1.6f;

        /// <summary>Grid a partir de linhas (linha 0 = norte, gy = 0). '1' anda, '0' bloqueado.</summary>
        private static WalkGridNavGraph Grid(params string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            return new WalkGridNavGraph(w, h, Tile, 0.45f, (x, y) => rows[y][x] == '1', (x, y) => 0);
        }

        private static WalkGridNavGraph Open(int w, int h)
        {
            var rows = new string[h];
            for (int i = 0; i < h; i++) rows[i] = new string('1', w);
            return Grid(rows);
        }

        private static void AssertSegmentOnWalkable(WalkGridNavGraph g, float ax, float az, float bx, float bz)
        {
            float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            int n = Math.Max(1, (int)Math.Ceiling(len / 0.05f));
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n;
                float x = ax + (bx - ax) * t, z = az + (bz - az) * t;
                Assert.IsTrue(g.WorldToCell(x, z, out int cx, out int cy) && g.IsWalkable(cx, cy),
                    $"Trecho ({ax:0.00},{az:0.00})→({bx:0.00},{bz:0.00}) passa por célula 0 em ({x:0.00},{z:0.00}).");
            }
        }

        // ===================== Separação / cerco =====================

        [Test]
        public void Separation_SoftPush_PointsAwayFromNeighbor()
        {
            var agents = new List<SteerAgent> { new SteerAgent(5f, 5f, 0.45f, true), new SteerAgent(5.5f, 5f, 0.45f, true) };
            EnemyCrowdSteering.SeparationPush(0, agents, 0.4f, out float sx, out float sz);
            Assert.Less(sx, 0f, "Vizinho a leste empurra para oeste.");
            Assert.AreEqual(0f, sz, 1e-4f);
            EnemyCrowdSteering.SeparationPush(1, agents, 0.4f, out float sx1, out _);
            Assert.Greater(sx1, 0f);

            var far = new List<SteerAgent> { new SteerAgent(0f, 0f, 0.45f, true), new SteerAgent(3f, 0f, 0.45f, true) };
            EnemyCrowdSteering.SeparationPush(0, far, 0.4f, out float fx, out float fz);
            Assert.AreEqual(0f, fx, 1e-6f, "Longe não empurra.");
            Assert.AreEqual(0f, fz, 1e-6f);
        }

        [Test]
        public void Separation_HardCorrection_NoOneStaysInsideAnother_Deterministic()
        {
            // Três monstros empilhados no MESMO ponto + um quase em cima
            var agents = new List<SteerAgent>
            {
                new SteerAgent(8f, 8f, 0.45f, true), new SteerAgent(8f, 8f, 0.45f, true),
                new SteerAgent(8f, 8f, 0.45f, true), new SteerAgent(8.1f, 8f, 0.45f, true),
            };
            var g = Open(12, 12);
            var dx = new float[agents.Count];
            var dz = new float[agents.Count];
            for (int iter = 0; iter < 200; iter++)
            {
                EnemyCrowdSteering.ComputeOverlapCorrections(agents, dx, dz, 0.2f);
                for (int i = 0; i < agents.Count; i++)
                {
                    var a = agents[i];
                    if (EnemyCrowdSteering.TryMoveOnGrid(g, a.X, a.Z, dx[i], dz[i], out float nx, out float nz)) { a.X = nx; a.Z = nz; }
                    agents[i] = a;
                }
            }
            for (int i = 0; i < agents.Count; i++)
            for (int j = i + 1; j < agents.Count; j++)
            {
                float d = (float)Math.Sqrt((agents[i].X - agents[j].X) * (agents[i].X - agents[j].X) + (agents[i].Z - agents[j].Z) * (agents[i].Z - agents[j].Z));
                Assert.GreaterOrEqual(d, 0.9f - 0.02f, $"Monstros {i} e {j} continuam um dentro do outro (d={d:0.000}).");
            }

            // Determinístico: mesma entrada → mesma correção
            var a1 = new List<SteerAgent> { new SteerAgent(1f, 1f, 0.45f, true), new SteerAgent(1f, 1f, 0.45f, true) };
            var o1x = new float[2]; var o1z = new float[2]; var o2x = new float[2]; var o2z = new float[2];
            EnemyCrowdSteering.ComputeOverlapCorrections(a1, o1x, o1z, 0f);
            EnemyCrowdSteering.ComputeOverlapCorrections(a1, o2x, o2z, 0f);
            Assert.AreEqual(o1x[0], o2x[0]); Assert.AreEqual(o1z[1], o2z[1]);
            Assert.AreEqual(-o1x[0], o1x[1], 1e-6f, "Coincidentes: cada um vai para um lado.");
        }

        [Test]
        public void Separation_ImmovableHeroOrBoss_OnlyMonsterMoves()
        {
            var agents = new List<SteerAgent> { new SteerAgent(0f, 0f, 0.45f, false), new SteerAgent(0.3f, 0f, 0.45f, true) };
            var dx = new float[2]; var dz = new float[2];
            EnemyCrowdSteering.ComputeOverlapCorrections(agents, dx, dz, 0f);
            Assert.AreEqual(0f, dx[0], 1e-6f, "Herói/Boss (fixo) não é empurrado.");
            Assert.AreEqual(0.6f, dx[1], 1e-4f, "O monstro sai inteiro da sobreposição (0,9 − 0,3).");
        }

        [Test]
        public void Separation_PushIntoWallOrCliff_IsRejectedByGrid()
        {
            // Coluna x=2 bloqueada; monstro encostado na parede é empurrado para dentro dela
            var g = Grid("11011", "11011", "11011");
            float x = 2f * Tile - 0.1f, z = g.CellCenterZ(1);
            bool moved = EnemyCrowdSteering.TryMoveOnGrid(g, x, z, 0.6f, 0f, out float nx, out float nz);
            Assert.IsFalse(moved, "Empurrão para a célula 0 é rejeitado.");
            Assert.AreEqual(x, nx); Assert.AreEqual(z, nz);

            // Empurrão diagonal contra a parede: desliza só no eixo livre (Z) e continua em célula andável
            moved = EnemyCrowdSteering.TryMoveOnGrid(g, x, z, 0.6f, 0.5f, out nx, out nz);
            Assert.IsTrue(moved, "Desliza na parede em vez de travar.");
            Assert.AreEqual(x, nx, 1e-5f);
            Assert.IsTrue(g.WorldToCell(nx, nz, out int cx, out int cy) && g.IsWalkable(cx, cy));

            // Penhasco (degrau 3): também rejeitado
            int[,] elev = { { 0, 0 }, { 0, 0 }, { 3, 3 } };
            var cliff = new WalkGridNavGraph(3, 2, Tile, 0.45f, (a, b) => true, (a, b) => elev[a, b]);
            float cx0 = 2f * Tile - 0.05f, cz0 = cliff.CellCenterZ(0);
            Assert.IsFalse(EnemyCrowdSteering.TryMoveOnGrid(cliff, cx0, cz0, 0.3f, 0f, out _, out _), "Ninguém sobe/desce penhasco empurrado.");
        }

        [Test]
        public void Surround_PackFromSameSide_GetsDistinctSpreadSlots_AndIsSticky()
        {
            const float tx = 10f, tz = 10f;
            // 4 monstros chegando todos pelo leste, quase em fila
            var ax = new List<float> { 13f, 13.4f, 13.2f, 13.6f };
            var az = new List<float> { 10f, 10.5f, 9.6f, 10.2f };
            var idx = new int[4]; var ang = new float[4];
            float baseAngle = EnemyCrowdSteering.ClosestBearing(tx, tz, ax, az, 4);
            Assert.AreEqual(0f, baseAngle, 1e-5f, "Âncora = rumo do mais próximo (o monstro 0, a leste).");
            int n = EnemyCrowdSteering.AssignSurroundSlots(tx, tz, ax, az, 4, baseAngle, null, 0, idx, ang);
            Assert.AreEqual(0, idx[0], "O mais próximo fica no slot do seu próprio rumo (não dá volta à toa).");
            Assert.AreEqual(4, n);
            var seen = new HashSet<int>();
            for (int i = 0; i < 4; i++) { Assert.GreaterOrEqual(idx[i], 0); Assert.IsTrue(seen.Add(idx[i]), "Dois monstros no mesmo slot."); }
            for (int i = 0; i < 4; i++)
            for (int j = i + 1; j < 4; j++)
                Assert.GreaterOrEqual(Math.Abs(EnemyCrowdSteering.WrapAngle(ang[i] - ang[j])), EnemyCrowdSteering.TwoPi / 4f - 1e-3f,
                    "Slots espalhados em volta do alvo (cerco), não um bolo.");
            // Slots no anel de 1,54 m não se sobrepõem (corpos de 0,45 m)
            const float ring = 2.2f * 0.7f;
            for (int i = 0; i < 4; i++)
            for (int j = i + 1; j < 4; j++)
            {
                float dx = (float)(Math.Cos(ang[i]) - Math.Cos(ang[j])) * ring, dz = (float)(Math.Sin(ang[i]) - Math.Sin(ang[j])) * ring;
                Assert.Greater(Math.Sqrt(dx * dx + dz * dz), 0.9f);
            }

            // Estável: com a mesma entrada e preferência anterior, ninguém troca de slot
            var idx2 = new int[4]; var ang2 = new float[4];
            EnemyCrowdSteering.AssignSurroundSlots(tx, tz, ax, az, 4, baseAngle, idx, n, idx2, ang2);
            CollectionAssert.AreEqual(idx, idx2);
        }

        [Test]
        public void Surround_SlotBehindWall_IsMovedToWalkableReachableSpot()
        {
            // Alvo no meio; a oeste dele há parede (coluna x=1 bloqueada)
            var g = Grid("11111", "10111", "10111", "10111", "11111");
            float tx = g.CellCenterX(2), tz = g.CellCenterZ(2);
            Assert.IsTrue(EnemyCrowdSteering.TryResolveSlot(g, tx, tz, (float)Math.PI, 1.54f, 0.2f, out float sx, out float sz));
            Assert.IsTrue(g.WorldToCell(sx, sz, out int cx, out int cy) && g.IsWalkable(cx, cy), "Slot nunca em célula 0.");
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(g, tx, tz, sx, sz), "Slot alcançável em linha reta a partir do alvo.");

            // Alvo encurralado (tudo bloqueado em volta): sem slot → persegue o alvo direto
            var box = Grid("000", "010", "000");
            Assert.IsFalse(EnemyCrowdSteering.TryResolveSlot(box, box.CellCenterX(1), box.CellCenterZ(1), 0f, 1.54f, 0.2f, out _, out _));
        }

        // ===================== String-pulling =====================

        [Test]
        public void StringPull_ZigZagCellPath_BecomesStraightLine()
        {
            var g = Open(10, 10);
            // Escada célula a célula (o zigue-zague de centro em centro)
            var raw = new List<NavPoint>();
            for (int k = 0; k < 6; k++)
            {
                raw.Add(g.CellToPoint(k, k));
                if (k < 5) raw.Add(g.CellToPoint(k + 1, k));
            }
            var pulled = new List<NavPoint>();
            var start = raw[0];
            EnemyCrowdSteering.StringPull(g, start.X, start.Z, raw, pulled);
            Assert.AreEqual(1, pulled.Count, "Campo aberto: vai reto até o fim, sem cantos.");
            Assert.AreEqual(5, pulled[0].GridX); Assert.AreEqual(5, pulled[0].GridY);

            // Em voo: do começo já mira o último waypoint visível dentro do lookahead
            int vis = EnemyCrowdSteering.FurthestVisibleIndex(g, start.X, start.Z, raw, 1, 3, 0.27f);
            Assert.AreEqual(4, vis);
        }

        [Test]
        public void StringPull_AroundCorner_KeepsCorner_NeverCrossesZeroCell()
        {
            // Corredor em L: sai do topo-esquerda, desce pela direita
            var g = Grid(
                "1111111",
                "1111111",
                "0000011",
                "0000011",
                "0000011");
            var raw = new List<NavPoint>();
            Assert.IsTrue(g.FindPath(0, 0, 5, 4, raw));
            var pulled = new List<NavPoint>();
            EnemyCrowdSteering.StringPull(g, raw[0].X, raw[0].Z, raw, pulled, 0.27f);
            Assert.GreaterOrEqual(pulled.Count, 2, "Tem que dobrar a quina (não atravessa a rocha).");
            Assert.LessOrEqual(pulled.Count, raw.Count);
            float ax = raw[0].X, az = raw[0].Z;
            foreach (var p in pulled)
            {
                Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(g, ax, az, p.X, p.Z));
                AssertSegmentOnWalkable(g, ax, az, p.X, p.Z);
                ax = p.X; az = p.Z;
            }
            Assert.AreEqual(5, pulled[pulled.Count - 1].GridX); Assert.AreEqual(4, pulled[pulled.Count - 1].GridY);
        }

        [Test]
        public void LineOfSight_BlocksCliffAndCornerCut_AllowsRamp()
        {
            // x=2 é penhasco (degrau 3) exceto a linha y=2, rampa 0→1→2 (mesmo grid do teste de navegação)
            int[,] elev = { { 0, 0, 0 }, { 0, 0, 0 }, { 3, 3, 1 }, { 3, 3, 2 }, { 3, 3, 2 } };
            var g = new WalkGridNavGraph(5, 3, Tile, 0.45f, (x, y) => true, (x, y) => elev[x, y]);
            Assert.IsFalse(EnemyCrowdSteering.HasWorldLineOfSight(g, g.CellCenterX(0), g.CellCenterZ(0), g.CellCenterX(4), g.CellCenterZ(0)),
                "Não 'enxerga' rota reta por cima do penhasco.");
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(g, g.CellCenterX(0), g.CellCenterZ(2), g.CellCenterX(4), g.CellCenterZ(2)),
                "Pela rampa de 1 degrau dá.");

            // Diagonal não corta a quina de uma célula 0
            var c = Grid("10", "11");
            Assert.IsFalse(EnemyCrowdSteering.HasWorldLineOfSight(c, c.CellCenterX(0), c.CellCenterZ(1), c.CellCenterX(1), c.CellCenterZ(0)));
            Assert.IsFalse(EnemyCrowdSteering.HasWorldLineOfSight(c, c.CellCenterX(0), c.CellCenterZ(0), c.CellCenterX(1), c.CellCenterZ(1)));
        }

        [Test]
        public void Acceleration_RampsUpAndBrakes_NoInstantMaxOrDeadStop()
        {
            float vx = 0f, vz = 0f;
            EnemyCrowdSteering.Accelerate(ref vx, ref vz, 4.8f, 0f, 16f, 22f, 0.1f);
            Assert.AreEqual(1.6f, vx, 1e-4f, "Sai de 0 com aceleração, não vai direto ao máximo.");
            for (int i = 0; i < 10; i++) EnemyCrowdSteering.Accelerate(ref vx, ref vz, 4.8f, 0f, 16f, 22f, 0.1f);
            Assert.AreEqual(4.8f, vx, 1e-4f, "Nunca passa do máximo.");
            EnemyCrowdSteering.Accelerate(ref vx, ref vz, 0f, 0f, 16f, 22f, 0.1f);
            Assert.AreEqual(2.6f, vx, 1e-4f, "Freia com desaceleração (sem parada seca).");

            Assert.AreEqual(0f, EnemyCrowdSteering.ArrivalSpeed(4.8f, 0f, 22f));
            Assert.Less(EnemyCrowdSteering.ArrivalSpeed(4.8f, 0.1f, 22f), EnemyCrowdSteering.ArrivalSpeed(4.8f, 0.3f, 22f));
            Assert.AreEqual(4.8f, EnemyCrowdSteering.ArrivalSpeed(4.8f, 10f, 22f));
        }

        // ===================== Aggro em bando =====================

        [Test]
        public void SocialAggro_IdleNeighborsWithinRadiusAndWithPath_JoinByDistance()
        {
            var c = new List<SocialAggroCandidate>
            {
                new SocialAggroCandidate(0f, 0f, false),   // 0: quem puxou (já em Chase)
                new SocialAggroCandidate(5f, 0f, true),    // 1: 5 m, Idle, com rota → entra
                new SocialAggroCandidate(7.5f, 0f, true),  // 2: 7,5 m > 7 → fica
                new SocialAggroCandidate(0f, 3f, false),   // 3: perto, mas já ocupado (Return/Chase) → fica
                new SocialAggroCandidate(-4f, 0f, true),   // 4: 4 m, Idle, SEM rota andável (penhasco) → fica
                new SocialAggroCandidate(0f, -6f, true),   // 5: 6 m, Idle, com rota → entra
            };
            var outIdx = new List<int>();
            int n = EnemyCrowdSteering.SelectSocialAggroJoiners(0, c, 7f, i => i != 4, outIdx, 4);
            Assert.AreEqual(2, n);
            CollectionAssert.AreEqual(new[] { 1, 5 }, outIdx, "Os mais próximos primeiro; sem rota ou longe não entram.");

            EnemyCrowdSteering.SelectSocialAggroJoiners(0, c, 7f, i => i != 4, outIdx, 1);
            CollectionAssert.AreEqual(new[] { 1 }, outIdx, "Limite de quantos entram junto.");

            EnemyCrowdSteering.SelectSocialAggroJoiners(0, c, 8f, i => true, outIdx, 10);
            CollectionAssert.AreEqual(new[] { 4, 1, 5, 2 }, outIdx);
            CollectionAssert.DoesNotContain(outIdx, 0, "Quem puxou não entra de novo.");
            CollectionAssert.DoesNotContain(outIdx, 3);
        }

        // ===================== Idle vivo / performance =====================

        [Test]
        public void Wander_StaysNearHome_OnWalkable_Deterministic()
        {
            var g = Grid("1111111", "1110111", "1111111", "1111111", "1111111");
            float hx = g.CellCenterX(3), hz = g.CellCenterZ(3);
            var r1 = new Random(1234); var r2 = new Random(1234);
            for (int k = 0; k < 30; k++)
            {
                bool ok1 = EnemyCrowdSteering.PickWanderPoint(g, hx, hz, hx, hz, 2.5f, 22f, r1, 0.2f, out float x1, out float z1);
                bool ok2 = EnemyCrowdSteering.PickWanderPoint(g, hx, hz, hx, hz, 2.5f, 22f, r2, 0.2f, out float x2, out float z2);
                Assert.AreEqual(ok1, ok2); Assert.AreEqual(x1, x2); Assert.AreEqual(z1, z2);
                if (!ok1) continue;
                float d = (float)Math.Sqrt((x1 - hx) * (x1 - hx) + (z1 - hz) * (z1 - hz));
                Assert.LessOrEqual(d, 2.5f + 1e-4f, "Passeio dentro do raio pequeno (bem dentro do leash).");
                Assert.IsTrue(g.WorldToCell(x1, z1, out int cx, out int cy) && g.IsWalkable(cx, cy));
                AssertSegmentOnWalkable(g, hx, hz, x1, z1);
            }
        }

        [Test]
        public void Repath_IsStaggered_AndReusedWhenTargetMovedLittle()
        {
            var seen = new HashSet<float>();
            for (int i = 0; i < 8; i++)
            {
                float o = EnemyCrowdSteering.StaggerOffset(i, 8, 0.5f);
                Assert.Greater(o, 0f); Assert.Less(o, 0.5f);
                Assert.IsTrue(seen.Add(o), "Dois inimigos recalculando no mesmo frame.");
            }
            Assert.IsTrue(EnemyCrowdSteering.CanReusePath(0f, 0f, 0.5f, 0.3f, 0.8f));
            Assert.IsFalse(EnemyCrowdSteering.CanReusePath(0f, 0f, 1f, 0.5f, 0.8f));
            Assert.AreEqual(EnemyCrowdSteering.StableHash("enemy_Socket_Encounter_01"), EnemyCrowdSteering.StableHash("enemy_Socket_Encounter_01"));
            Assert.AreNotEqual(EnemyCrowdSteering.StableHash("enemy_Socket_Encounter_01"), EnemyCrowdSteering.StableHash("enemy_Socket_Encounter_02"));
        }

        [Test]
        public void TryMoveOnGrid_AllowsEscapeFromBlockedOriginToWalkableCell()
        {
            // Coluna x=2 bloqueada; se um General nascer ou for empurrado para (2,1), consegue escapar para (1,1) ou (3,1)
            var g = Grid("11011", "11011", "11011");
            float bx = g.CellCenterX(2), bz = g.CellCenterZ(1);
            Assert.IsTrue(g.WorldToCell(bx, bz, out int gx, out int gy) && !g.IsWalkable(gx, gy));

            bool escaped = EnemyCrowdSteering.TryMoveOnGrid(g, bx, bz, Tile, 0f, out float nx, out float nz);
            Assert.IsTrue(escaped, "Origem em célula bloqueada deve permitir passo de escape para célula andável.");
            Assert.IsTrue(g.WorldToCell(nx, nz, out int ex, out int ey) && g.IsWalkable(ex, ey));

            // Passo pequeno na direção da célula andável mais próxima também avança para destravar progressivamente
            bool nudged = EnemyCrowdSteering.TryMoveOnGrid(g, bx, bz, 0.35f, 0f, out float mx, out float mz);
            Assert.IsTrue(nudged, "Passo pequeno que aproxima da célula andável mais próxima deve ser permitido.");
            Assert.Greater(mx, bx);
            Assert.AreEqual(bz, mz, 1e-5f);
        }

        [Test]
        public void FindNearestWalkableWorld_SnapsBlockedSpawnToWalkableCell()
        {
            var g = Grid(
                "11111",
                "10001",
                "10001",
                "11111");
            float bx = g.CellCenterX(2), bz = g.CellCenterZ(1);
            Assert.IsTrue(EnemyCrowdSteering.FindNearestWalkableWorld(g, bx, bz, 4, out float wx, out float wz));
            Assert.IsTrue(g.WorldToCell(wx, wz, out int cx, out int cy) && g.IsWalkable(cx, cy),
                "Snap de spawn bloqueado precisa cair numa célula andável.");
        }

        [Test]
        public void PerimeterPatrol_CirclesAroundHome_AndReversesOnObstacle()
        {
            // Campo aberto: vários trechos consecutivos circulam ao redor de Home em pontos distintos dentro do raio
            var open = Open(15, 15);
            float hx = open.CellCenterX(7), hz = open.CellCenterZ(7);
            float cx = hx, cz = hz;
            float angle = 0f;
            int dir = 1;
            var visited = new List<(float x, float z)>();
            for (int leg = 0; leg < 6; leg++)
            {
                bool ok = EnemyCrowdSteering.PickPerimeterPatrolPoint(
                    open, hx, hz, cx, cz, 4.6f, 22f, angle, ref dir, 0.25f,
                    out float wx, out float wz, out float nextAngle);
                Assert.IsTrue(ok, $"Trecho {leg} do perímetro em campo aberto deveria achar destino.");
                float distHome = (float)Math.Sqrt((wx - hx) * (wx - hx) + (wz - hz) * (wz - hz));
                Assert.LessOrEqual(distHome, 4.6f + 1e-4f, "Perímetro nunca ultrapassa o raio configurado.");
                Assert.GreaterOrEqual(distHome, 2.0f, "Perímetro mantém distância visível ao redor do centro.");
                AssertSegmentOnWalkable(open, cx, cz, wx, wz);
                visited.Add((wx, wz));
                cx = wx; cz = wz; angle = nextAngle;
            }
            // Garante que realmente circulou (cobre lados opostos em X e Z)
            bool hasEast = false, hasWest = false, hasNorth = false, hasSouth = false;
            foreach (var p in visited)
            {
                if (p.x > hx + 1.5f) hasEast = true;
                if (p.x < hx - 1.5f) hasWest = true;
                if (p.z > hz + 1.5f) hasNorth = true;
                if (p.z < hz - 1.5f) hasSouth = true;
            }
            Assert.IsTrue(hasEast && hasWest && hasNorth && hasSouth, "Patrulha precisa circular os 4 quadrantes do perímetro.");

            // Com obstáculo bloqueando o avanço no sentido atual, inverte o sentido sem travar
            var semi = Grid(
                "0000000",
                "0000000",
                "0000000",
                "1111111",
                "1111111",
                "1111111",
                "1111111");
            float shx = semi.CellCenterX(3), shz = semi.CellCenterZ(4);
            // Começa a leste (+0 rad) indo anti-horário (+1, em direção ao norte bloqueado): deve inverter ou ajustar sem travar
            int sdir = 1;
            bool okSemi = EnemyCrowdSteering.PickPerimeterPatrolPoint(
                semi, shx, shz, semi.CellCenterX(5), shz, 3.2f, 22f, 0f, ref sdir, 0.2f,
                out float swx, out float swz, out _);
            Assert.IsTrue(okSemi, "Mesmo com parede ao norte, patrulha precisa achar trecho livre sem travar.");
            AssertSegmentOnWalkable(semi, semi.CellCenterX(5), shz, swx, swz);
        }

        // ===================== Navegacao com folga de props & desvio inteligente (Wave 2) =====================

        [Test]
        public void WalkGrid_SetPropClearance_WideAgentAvoidsNarrowGapWhileSmallAgentPasses()
        {
            // Grid 9x9: barreira vertical na coluna x=4 com abertura central em (4,4) e desvios abertos em y=0..1 e y=7..8
            var g = Grid(
                "111111111",
                "111111111",
                "111101111",
                "111101111",
                "111111111",
                "111101111",
                "111101111",
                "111111111",
                "111111111");
            g.SetPropClearance(4, 4, 0.70f);
            Assert.AreEqual(0.70f, g.GetPropClearance(4, 4), 1e-5f);

            float sx = g.CellCenterX(2), sz = g.CellCenterZ(4);
            float tx = g.CellCenterX(6), tz = g.CellCenterZ(4);

            var smallPath = new List<NavPoint>();
            bool smallOk = g.FindPathWorldWithClearance(sx, sz, tx, tz, 0.45f, smallPath);
            Assert.IsTrue(smallOk, "Agente pequeno (0.45m) deve encontrar rota pela fenda de 0.70m.");
            Assert.GreaterOrEqual(smallPath.Count, 2);
            for (int i = 0; i < smallPath.Count; i++)
                Assert.AreEqual(4, smallPath[i].GridY, "Agente pequeno atravessa direto pelo corredor central y=4.");

            bool smallCrossedGap = false;
            for (int i = 0; i + 1 < smallPath.Count; i++)
            {
                float ax = smallPath[i].X, az = smallPath[i].Z;
                float bx = smallPath[i + 1].X, bz = smallPath[i + 1].Z;
                AssertSegmentOnWalkable(g, ax, az, bx, bz);
                float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                int steps = Math.Max(1, (int)Math.Ceiling(len / 0.05f));
                for (int s = 0; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    float qx = ax + (bx - ax) * t, qz = az + (bz - az) * t;
                    if (g.WorldToCell(qx, qz, out int qcx, out int qcy) && qcx == 4 && qcy == 4)
                        smallCrossedGap = true;
                }
            }
            Assert.IsTrue(smallCrossedGap, "Rota do agente pequeno deve passar diretamente pela celula central (4,4).");

            var widePath = new List<NavPoint>();
            bool wideOk = g.FindPathWorldWithClearance(sx, sz, tx, tz, 1.45f, widePath);
            Assert.IsTrue(wideOk, "Agente largo (1.45m) deve achar desvio ao redor da fenda estreita.");
            Assert.GreaterOrEqual(widePath.Count, 3);

            bool hasDetourWaypoint = false;
            for (int i = 0; i < widePath.Count; i++)
            {
                Assert.IsFalse(widePath[i].GridX == 4 && widePath[i].GridY == 4,
                    "Rota do agente largo nao pode usar a celula estreita (4,4) como waypoint.");
                if (widePath[i].GridY != 4)
                    hasDetourWaypoint = true;
            }
            Assert.IsTrue(hasDetourWaypoint, "Rota do agente largo deve desviar para fora da linha y=4.");

            for (int i = 0; i + 1 < widePath.Count; i++)
            {
                float ax = widePath[i].X, az = widePath[i].Z;
                float bx = widePath[i + 1].X, bz = widePath[i + 1].Z;
                AssertSegmentOnWalkable(g, ax, az, bx, bz);
                float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                int steps = Math.Max(1, (int)Math.Ceiling(len / 0.05f));
                for (int s = 0; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    float qx = ax + (bx - ax) * t, qz = az + (bz - az) * t;
                    Assert.IsTrue(g.WorldToCell(qx, qz, out int qcx, out int qcy));
                    Assert.IsFalse(qcx == 4 && qcy == 4,
                        "Segmento da rota do agente largo nao pode cruzar a celula com folga 0.70m.");
                }
            }
        }

        [Test]
        public void HasWorldLineOfSight_AndFurthestVisibleIndex_RespectsExtraBlockedTransientCells()
        {
            var g = Open(7, 5);
            float ax = g.CellCenterX(1), az = g.CellCenterZ(2);
            float midClearX = g.CellCenterX(2), midClearZ = g.CellCenterZ(2);
            float bx = g.CellCenterX(5), bz = g.CellCenterZ(2);

            Func<int, int, bool> extraBlocked = (cx, cy) => cx == 3 && cy == 2;

            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(g, ax, az, bx, bz, 0.35f, null),
                "Sem extraBlocked o corredor aberto tem linha de visada livre.");
            Assert.IsFalse(EnemyCrowdSteering.HasWorldLineOfSight(g, ax, az, bx, bz, 0.35f, extraBlocked),
                "Celula transitoria bloqueada em (3,2) precisa bloquear HasWorldLineOfSight.");
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(g, ax, az, midClearX, midClearZ, 0.35f, extraBlocked),
                "Trecho ate (2,2) antes da celula bloqueada deve permanecer livre.");

            // Mesmo com o agente parado sobre uma celula marcada, ele consegue olhar para fora rumo a (2,2)
            Func<int, int, bool> originAlsoBlocked = (cx, cy) => (cx == 1 || cx == 3) && cy == 2;
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(g, ax, az, midClearX, midClearZ, 0.35f, originAlsoBlocked),
                "Celula inicial marcada como extraBlocked nao deve impedir visada imediata para vizinha livre.");

            // Caminho colinear passando por (3,2): sem extraBlocked puxa ate o fim (indice 4); com extraBlocked para em (2,2) (indice 1)
            var straightPath = new List<NavPoint>
            {
                g.CellToPoint(1, 2),
                g.CellToPoint(2, 2),
                g.CellToPoint(3, 2),
                g.CellToPoint(4, 2),
                g.CellToPoint(5, 2)
            };
            int freeFurthest = EnemyCrowdSteering.FurthestVisibleIndex(
                g, ax, az, straightPath, 0, 10, 0.35f, null, useGoalForLast: true, goalX: bx, goalZ: bz);
            int blockedFurthest = EnemyCrowdSteering.FurthestVisibleIndex(
                g, ax, az, straightPath, 0, 10, 0.35f, extraBlocked, useGoalForLast: true, goalX: bx, goalZ: bz);
            Assert.AreEqual(4, freeFurthest, "Sem bloqueio transitorio o string-pulling salta para o ultimo waypoint.");
            Assert.AreEqual(1, blockedFurthest, "Com bloqueio transitorio em (3,2), FurthestVisibleIndex para antes da celula bloqueada.");

            // Caminho desviando de (3,2): extraBlocked impede atalho direto sobre (3,2) ate o alvo final
            var detourPath = new List<NavPoint>
            {
                g.CellToPoint(1, 2),
                g.CellToPoint(2, 2),
                g.CellToPoint(2, 1),
                g.CellToPoint(3, 1),
                g.CellToPoint(4, 1),
                g.CellToPoint(4, 2),
                g.CellToPoint(5, 2)
            };
            int freeDetourIdx = EnemyCrowdSteering.FurthestVisibleIndex(g, ax, az, detourPath, 0, 10, 0.35f, null);
            int blockedDetourIdx = EnemyCrowdSteering.FurthestVisibleIndex(g, ax, az, detourPath, 0, 10, 0.35f, extraBlocked);
            Assert.AreEqual(6, freeDetourIdx);
            Assert.Less(blockedDetourIdx, 5, "FurthestVisibleIndex nao pode fazer string-pulling cruzando (3,2) ate (4,2) ou (5,2).");
        }

        [Test]
        public void TryResolveSlot_WithPhysicalBlockCallback_SelectsClearAlternateFlankSlot()
        {
            var g = Open(11, 11);
            float tx = g.CellCenterX(5), tz = g.CellCenterZ(5);
            float ring = 2.4f;
            float angle = 0f;
            float directX = tx + ring, directZ = tz;

            // Sem bloqueio fisico, escolhe o ponto direto em angle = 0
            Assert.IsTrue(EnemyCrowdSteering.TryResolveSlot(g, tx, tz, angle, ring, 0.35f, null, out float openX, out float openZ));
            Assert.AreEqual(directX, openX, 1e-4f);
            Assert.AreEqual(directZ, openZ, 1e-4f);

            // Bloqueio fisico ao redor do ponto direto (directX, directZ)
            Func<float, float, bool> pillarAtDirect = (px, pz) =>
            {
                float dx = px - directX, dz = pz - directZ;
                return dx * dx + dz * dz <= 0.85f * 0.85f;
            };
            bool resolved = EnemyCrowdSteering.TryResolveSlot(
                g, tx, tz, angle, ring, 0.35f, pillarAtDirect, out float sx, out float sz);
            Assert.IsTrue(resolved, "Deve encontrar slot alternativo desobstruido no anel.");
            Assert.IsFalse(pillarAtDirect(sx, sz), "Slot escolhido nao pode estar dentro do bloqueio fisico.");
            Assert.IsFalse(pillarAtDirect((tx + sx) * 0.5f, (tz + sz) * 0.5f),
                "Ponto medio ate o slot tambem precisa estar livre.");
            float distDirect = (float)Math.Sqrt((sx - directX) * (sx - directX) + (sz - directZ) * (sz - directZ));
            Assert.Greater(distDirect, 0.85f, "Slot alternativo deve rejeitar o ponto direto bloqueado.");
            float distTarget = (float)Math.Sqrt((sx - tx) * (sx - tx) + (sz - tz) * (sz - tz));
            Assert.AreEqual(ring, distTarget, 1e-3f, "Slot alternativo permanece sobre o raio do anel.");
            Assert.IsTrue(g.WorldToCell(sx, sz, out int sgx, out int sgy) && g.IsWalkable(sgx, sgy));
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(g, tx, tz, sx, sz, 0.35f));

            // Bloqueio apenas no ponto medio do angulo direto tambem rejeita o slot direto
            float midDirectX = (tx + directX) * 0.5f, midDirectZ = (tz + directZ) * 0.5f;
            Func<float, float, bool> midProp = (px, pz) =>
            {
                float dx = px - midDirectX, dz = pz - midDirectZ;
                return dx * dx + dz * dz <= 0.40f * 0.40f;
            };
            Assert.IsTrue(EnemyCrowdSteering.TryResolveSlot(
                g, tx, tz, angle, ring, 0.35f, midProp, out float msx, out float msz));
            Assert.Greater(Math.Abs(msz - directZ), 0.25f,
                "Bloqueio fisico no ponto medio precisa deslocar o slot para um flanco livre.");

            // Se todos os pontos candidatos estiverem fisicamente bloqueados, retorna false sem travar
            Assert.IsFalse(EnemyCrowdSteering.TryResolveSlot(g, tx, tz, angle, ring, 0.35f, (px, pz) => true, out _, out _));
        }

        [Test]
        public void TryFindBestEscapePointWorld_MovesWedgedMonsterOntoClearTileTowardGoal()
        {
            // Grid 9x9: parede em x=2 entala o monstro em (3,3); norte/sul tem props apertados, leste (4,3) esta fisicamente bloqueado,
            // sudeste (4,4) tem folga apertada e nordeste (4,2) e a unica saida ampla em direcao ao objetivo (7,3).
            var g = Grid(
                "111111111",
                "111111111",
                "110111111",
                "110111111",
                "110111111",
                "111111111",
                "111111111",
                "111111111",
                "111111111");

            float agentRadius = 1.45f; // minClearance = 1.45 * 0.7 = 1.015m
            g.SetPropClearance(3, 2, 0.35f);
            g.SetPropClearance(3, 4, 0.35f);
            g.SetPropClearance(4, 4, 0.40f);

            float blockedEastX = g.CellCenterX(4), blockedEastZ = g.CellCenterZ(3);
            Func<float, float, bool> isPhysBlocked = (px, pz) =>
            {
                float dx = px - blockedEastX, dz = pz - blockedEastZ;
                return dx * dx + dz * dz <= 0.70f * 0.70f;
            };

            float startX = g.CellCenterX(3), startZ = g.CellCenterZ(3);
            float goalX = g.CellCenterX(7), goalZ = g.CellCenterZ(3);

            bool ok = EnemyCrowdSteering.TryFindBestEscapePointWorld(
                g, startX, startZ, agentRadius, isPhysBlocked, goalX, goalZ, out float wx, out float wz);
            Assert.IsTrue(ok, "Monstro entalado precisa receber ponto de escape valido.");
            Assert.IsTrue(g.WorldToCell(wx, wz, out int ex, out int ey) && g.IsWalkable(ex, ey));
            Assert.IsFalse(isPhysBlocked(wx, wz), "Ponto de escape nao pode cair em celula fisicamente bloqueada.");
            Assert.GreaterOrEqual(g.GetPropClearance(ex, ey), agentRadius * 0.7f,
                "Ponto de escape precisa respeitar a folga minima do agente quando existe alternativa livre.");
            Assert.Greater(wx, startX, "Ponto de escape deve avancar em direcao ao objetivo a leste.");
            Assert.AreEqual(4, ex, "Deve escolher a coluna x=4 rumo ao objetivo.");
            Assert.AreEqual(2, ey, "Entre as celulas da coluna x=4, (4,2) e a unica desobstruida e com folga.");

            // Tambem desentala monstro empurrado para dentro da parede (2,3) na direcao de (goalX, goalZ)
            float wedgedWallX = g.CellCenterX(2), wedgedWallZ = g.CellCenterZ(3);
            bool escapedWall = EnemyCrowdSteering.TryFindBestEscapePointWorld(
                g, wedgedWallX, wedgedWallZ, agentRadius, isPhysBlocked, goalX, goalZ, out float ewx, out float ewz);
            Assert.IsTrue(escapedWall, "Monstro preso em celula nao andavel precisa escapar para tile livre.");
            Assert.IsTrue(g.WorldToCell(ewx, ewz, out int wgx, out int wgy) && g.IsWalkable(wgx, wgy));
            Assert.IsFalse(isPhysBlocked(ewx, ewz));
            Assert.GreaterOrEqual(g.GetPropClearance(wgx, wgy), agentRadius * 0.7f);
            Assert.AreEqual(3, wgx);
            Assert.AreEqual(3, wgy);
        }

        [Test]
        public void PickPerimeterPatrolPoint_UsesSpecifiedClearanceAndSafelyFallsBack()
        {
            // 1) Evita celula apertada por prop no anel externo (r = 4.8m em 0 rad) quando anel interno aberto existe
            var ringNav = Open(15, 15);
            float hx = ringNav.CellCenterX(7), hz = ringNav.CellCenterZ(7);
            ringNav.SetPropBlocked(10, 6, true); // prop ao norte da pista externa em x=10 (angulo 0 rad)

            int dirNarrow = 1;
            Assert.IsTrue(EnemyCrowdSteering.PickPerimeterPatrolPoint(
                ringNav, hx, hz, hx, hz, 4.8f, 22f, -(float)(Math.PI / 3.0), ref dirNarrow, 0.25f,
                out float narrowWx, out float narrowWz, out float narrowAng));
            Assert.AreEqual(0f, narrowAng, 1e-4f, "Com clearance pequeno (0.25m), segue pelo anel externo em 0 rad.");
            Assert.AreEqual(hx + 4.8f, narrowWx, 1e-3f);
            Assert.AreEqual(hz, narrowWz, 1e-3f);

            int dirWide = 1;
            Assert.IsTrue(EnemyCrowdSteering.PickPerimeterPatrolPoint(
                ringNav, hx, hz, hx, hz, 4.8f, 22f, -(float)(Math.PI / 3.0), ref dirWide, 1.45f,
                out float wideWx, out float wideWz, out float wideAng));
            Assert.AreEqual(0f, wideAng, 1e-4f);
            float wideDist = (float)Math.Sqrt((wideWx - hx) * (wideWx - hx) + (wideWz - hz) * (wideWz - hz));
            Assert.Less(wideDist, 4.0f, "Com clearance largo (1.45m), evita o trecho externo apertado pelo prop e escolhe raio interno aberto.");
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(ringNav, hx, hz, wideWx, wideWz, 1.45f));

            // 2) Se toda a faixa leste (0 rad) estiver apertada por props na borda, desvia para outro setor aberto do anel
            ringNav.SetPropBlocked(9, 6, true);
            ringNav.SetPropBlocked(8, 6, true);
            ringNav.SetPropBlocked(7, 6, true);
            int dirSector = 1;
            Assert.IsTrue(EnemyCrowdSteering.PickPerimeterPatrolPoint(
                ringNav, hx, hz, hx, hz, 4.8f, 22f, -(float)(Math.PI / 3.0), ref dirSector, 1.45f,
                out float sectorWx, out float sectorWz, out float sectorAng));
            Assert.Greater(Math.Abs(EnemyCrowdSteering.WrapAngle(sectorAng)), 0.5f,
                "Com toda a faixa em 0 rad estreita para clearance 1.45m, escolhe setor aberto do perimetro.");
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(ringNav, hx, hz, sectorWx, sectorWz, 1.45f));

            // 3) Fallback seguro para clearance * 0.65f quando folga total (1.45m) raspa mas 0.65x (0.9425m) passa
            var corridor = Grid(
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000011111100", // gy=6 sera bloqueada por props (1.10m ao norte de fromZ=11.70m)
                "000000011111100", // gy=7 [11.2, 12.8]
                "000000011111100", // gy=8 [9.6, 11.2]
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000");
            for (int px = 7; px <= 12; px++)
                corridor.SetPropBlocked(px, 6, true);
            float chx = corridor.CellCenterX(7), chz = 11.70f;
            Assert.IsFalse(EnemyCrowdSteering.HasWorldLineOfSight(corridor, chx, chz, chx + 4.8f, chz, 1.45f));
            Assert.IsTrue(EnemyCrowdSteering.HasWorldLineOfSight(corridor, chx, chz, chx + 4.8f, chz, 1.45f * 0.65f));

            int dirFallback = 1;
            bool okFallback = EnemyCrowdSteering.PickPerimeterPatrolPoint(
                corridor, chx, chz, chx, chz, 4.8f, 22f, -(float)(Math.PI / 3.0), ref dirFallback, 1.45f,
                out float fbWx, out float fbWz, out float fbAng);
            Assert.IsTrue(okFallback, "Deve fazer fallback seguro para clearance * 0.65f em corredor apertado.");
            Assert.AreEqual(0f, fbAng, 1e-4f);
            Assert.AreEqual(chx + 4.8f, fbWx, 1e-3f);
            Assert.AreEqual(chz, fbWz, 1e-3f);

            // 4) Sem pontos viaveis, retorna false com seguranca e preserva estado inicial
            var boxed = Grid("000", "010", "000");
            float bx = boxed.CellCenterX(1), bz = boxed.CellCenterZ(1);
            int boxedDir = -1;
            bool okBoxed = EnemyCrowdSteering.PickPerimeterPatrolPoint(
                boxed, bx, bz, bx, bz, 3.0f, 10f, 0.75f, ref boxedDir, 1.45f,
                out float bwx, out float bwz, out float bang);
            Assert.IsFalse(okBoxed);
            Assert.AreEqual(bx, bwx, 1e-5f);
            Assert.AreEqual(bz, bwz, 1e-5f);
            Assert.AreEqual(0.75f, bang, 1e-5f);
        }
    }
}
