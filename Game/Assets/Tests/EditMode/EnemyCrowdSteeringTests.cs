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
    }
}
