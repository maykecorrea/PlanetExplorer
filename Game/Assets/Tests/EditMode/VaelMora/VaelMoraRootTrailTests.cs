using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Trilha Elevada de Raízes: caminho elevado de verdade — herói anda por cima (rampas ↔ tabuleiro), cruza o corredor
    /// z≈255 pelo chão no vão, e nunca atravessa raízes (colisores do dresser + malha visual do Mayke).
    /// </summary>
    public class VaelMoraRootTrailTests
    {
        private const float R = VaelMoraSceneRuntimeController.HeroRadius, Step = 0.12f;
        private readonly List<GameObject> _made = new List<GameObject>();
        private VmCapsuleShape _trail;
        private float _len, _sc;
        private Vector3 _dir;

        private struct VmCapsuleShape { public VmVec2 A, B; }

        [SetUp]
        public void SetUp()
        {
            var t = VaelMoraLayout.GetRoute("flanco_raizes_bosque").Shape;
            _trail = new VmCapsuleShape { A = t.A, B = t.B }; _len = t.Length; _sc = VaelMoraMapPlan.RootTrailCrossingS();
            _dir = new Vector3(t.B.X - t.A.X, 0f, t.B.Z - t.A.Z).normalized;
        }

        [TearDown]
        public void TearDown() { foreach (var g in _made) if (g != null) Object.DestroyImmediate(g); _made.Clear(); Physics.SyncTransforms(); }

        private static IEnumerable<VmPlacement> TrailPieces() =>
            VaelMoraMapPlan.Placements.Where(p => p.Piece == "vm_root_walkway" || p.Piece == "vm_green_stairs");

        /// <summary>Monta a trilha em chão plano (y=0) como o dresser monta; gameplay = colisores do dresser, senão só a malha visual.</summary>
        private void Build(bool gameplay)
        {
            var ground = new GameObject("TestGround"); _made.Add(ground);
            var gb = ground.AddComponent<BoxCollider>(); gb.center = new Vector3(160f, -0.5f, 255f); gb.size = new Vector3(400f, 1f, 400f);
            foreach (var pl in TrailPieces())
            {
                var pf = Resources.Load<GameObject>("Models/VaelMora/Map/" + pl.Piece);
                Assert.IsNotNull(pf, pl.Piece);
                var go = Object.Instantiate(pf); _made.Add(go);
                go.transform.SetPositionAndRotation(new Vector3(pl.Pos.X, pl.Y, pl.Pos.Z), Quaternion.Euler(pl.Pitch, pl.Yaw, pl.Roll));
                go.transform.localScale = new Vector3(pl.ScaleX, pl.ScaleY, pl.ScaleZ);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                if (gameplay) VaelMoraMapDresser.AddRaisedPathColliders(go, pl.Collider, p => 0f);
                else
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null && mf.name.EndsWith("_LOD0")) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
            Physics.SyncTransforms();
        }

        private static float Probe(Vector3 feet, out bool found)
        {
            var hits = Physics.RaycastAll(feet + Vector3.up * 1.2f, Vector3.down, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity; found = false;
            foreach (var h in hits) { if (h.normal.y < 0.45f || h.point.y > feet.y + 1.2f) continue; if (h.point.y > best) { best = h.point.y; found = true; } }
            return found ? best : feet.y;
        }

        private static bool Blocked(Vector3 p) =>
            Physics.CheckCapsule(p + Vector3.up * (0.55f + R), p + Vector3.up * 1.7f, R, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        /// <summary>Mesmo teste do TryMove do runtime (degrau ≤ 0,75 m e cápsula livre), só a direção pedida; cai/assenta no chão.</summary>
        private static bool Move(ref Vector3 feet, Vector3 delta)
        {
            var p = feet + delta;
            float gy = Probe(p, out bool found);
            if (found && gy - feet.y > 0.75f) return false;
            if (Blocked(p)) return false;
            if (found) p.y = gy;
            feet = p; return true;
        }

        private Vector3 OnTrail(float s) => new Vector3(_trail.A.X, 0f, _trail.A.Z) + _dir * s;

        [Test]
        public void Layout_DeckSplitAtCorridor_RampsMeetDeckEnds()
        {
            var decks = TrailPieces().Where(p => p.Piece == "vm_root_walkway").ToList();
            var ramps = TrailPieces().Where(p => p.Piece == "vm_green_stairs").ToList();
            Assert.AreEqual(4, ramps.Count, "rampas: 2 pontas + 2 no vão do corredor");
            Assert.GreaterOrEqual(decks.Count, 5);
            foreach (var d in decks)
            {
                float s = Vector3.Dot(new Vector3(d.Pos.X - _trail.A.X, 0f, d.Pos.Z - _trail.A.Z), _dir);
                float half = 7f * d.ScaleZ;
                Assert.IsTrue(s + half < _sc - VaelMoraMapPlan.RootTrailGapHalf + 0.6f || s - half > _sc + VaelMoraMapPlan.RootTrailGapHalf - 0.6f, $"tabuleiro em s={s:F1} invade o vão do corredor");
                Assert.AreEqual(VmPieceCollider.RaisedDeck, d.Collider);
            }
            foreach (var r in ramps) Assert.AreEqual(VmPieceCollider.RootRamp, r.Collider);
        }

        [Test]
        public void Hero_WalksOverWholeTrail_UpRampsAcrossDecksDownIntoCorridor()
        {
            Build(true);
            float s = -(VaelMoraMapPlan.RampHighOffset + VaelMoraMapPlan.RampHalfLen + 1.5f), end = _len - s;
            var feet = OnTrail(s); feet.y = Probe(feet + Vector3.up * 2f, out _);
            float maxDeck = 0f, atGap = 99f, lastY = feet.y;
            while (s < end)
            {
                Assert.IsTrue(Move(ref feet, _dir * Step), $"travou em s={s:F2} y={feet.y:F2} (trilha não é caminhável)");
                Assert.Less(Mathf.Abs(feet.y - lastY), 0.75f, $"degrau em s={s:F2}"); lastY = feet.y;
                s += Step;
                bool onDeck = (s > 1f && s < _sc - VaelMoraMapPlan.RootTrailGapHalf - 1f) || (s > _sc + VaelMoraMapPlan.RootTrailGapHalf + 1f && s < _len - 1f);
                if (onDeck) { Assert.Greater(feet.y, 3.1f, $"fora do tabuleiro em s={s:F2} (y={feet.y:F2})"); maxDeck = Mathf.Max(maxDeck, feet.y); }
                if (Mathf.Abs(s - _sc) < 0.5f) atGap = Mathf.Min(atGap, feet.y);
            }
            Assert.Less(atGap, 0.3f, "no vão do corredor o herói desce ao chão");
            Assert.Less(feet.y, 0.3f, "desce a rampa da ponta norte");
            TestContext.WriteLine($"deck max y={maxDeck:F2}");
        }

        [Test]
        public void Hero_CorridorCrossesTrailOnGround_NothingInTheWay()
        {
            Build(true);
            var feet = new Vector3(122f, 0f, VaelMoraMapPlan.RootTrailCorridorZ);
            while (feet.x < 196f)
            {
                Assert.IsTrue(Move(ref feet, Vector3.right * Step), $"corredor bloqueado em x={feet.x:F2}");
                Assert.Less(feet.y, 0.3f, $"corredor subiu em x={feet.x:F2}");
            }
        }

        [Test]
        public void Hero_CannotPassThroughTrailAnywhereElse()
        {
            Build(true);
            var side = Vector3.Cross(Vector3.up, _dir);
            int tested = 0;
            for (float s = -6f; s < _len + 6f; s += 2f)
            {
                if (Mathf.Abs(s - _sc) < 4.5f) continue; // vão de chão (entre as pontas baixas das rampas)
                if (s < -6f + 0.1f || s > _len + 5f) continue;
                var feet = OnTrail(s) + side * 5f; feet.y = 0f;
                bool crossed = false; float maxY = 0f;
                for (int i = 0; i < 90; i++)
                {
                    if (!Move(ref feet, -side * Step)) break;
                    maxY = Mathf.Max(maxY, feet.y);
                    // passar para o outro lado sem ter subido = atravessou as raízes (subir e descer por cima da rampa é legítimo)
                    if (Vector3.Dot(feet - OnTrail(s), side) < -4.5f) { crossed = maxY < 0.3f; break; }
                }
                Assert.IsFalse(crossed, $"atravessou a trilha pelo chão em s={s:F1}");
                tested++;
            }
            Assert.Greater(tested, 30);
        }

        [Test]
        public void Visual_MaykeMeshClearOfCorridorAndMatchesWalkSurface()
        {
            Build(false);
            // corredor: a cápsula do herói não encosta na malha das raízes em nenhum ponto
            for (float x = 122f; x < 196f; x += Step)
                Assert.IsFalse(Blocked(new Vector3(x, 0f, VaelMoraMapPlan.RootTrailCorridorZ)), $"malha das raízes no corredor em x={x:F1}");
            // em cima: superfície visual (centro da trilha) acompanha a altura de caminhada dos colisores
            var vis = new List<(float s, float y)>();
            for (float s = -8f; s < _len + 8f; s += 0.5f)
            {
                var top = OnTrail(s) + Vector3.up * 8f;
                if (Physics.Raycast(top, Vector3.down, out var h, 9f) && h.point.y > 0.05f) vis.Add((s, h.point.y));
            }
            TearDown(); Build(true);
            int ok = 0, buried = 0; var bad = new System.Text.StringBuilder();
            foreach (var (s, vy) in vis)
            {
                Physics.Raycast(OnTrail(s) + Vector3.up * 8f, Vector3.down, out var h, 9f);
                float d = vy - h.point.y;
                if (Mathf.Abs(d) < 0.5f) ok++;
                if (d > 0.75f) { buried++; bad.Append($" s={s:F1}:{vy:F2}/{h.point.y:F2}"); }
            }
            float frac = vis.Count > 0 ? ok / (float)vis.Count : 0f;
            TestContext.WriteLine($"visual pts={vis.Count} ±0.5m={frac:P0} enterrado={buried}");
            Assert.Greater(vis.Count, 120);
            Assert.Greater(frac, 0.75f, "malha visual não acompanha o caminho jogável:" + bad);
            Assert.LessOrEqual(buried, vis.Count / 20, "herói afundaria na malha visual:" + bad);
        }

        [Test]
        public void Mobs_TreatTrailAsSolid_CrossAtCorridorGap()
        {
            var side = Vector3.Cross(Vector3.up, _dir);
            for (float s = 0f; s < _len; s += 3f)
            {
                if (Mathf.Abs(s - _sc) < VaelMoraMapPlan.RootTrailGapHalf + 1f) continue;
                var p = OnTrail(s);
                Assert.Less(VaelMoraMobObstacles.Clearance(new VmVec2(p.x, p.z)), 0f, $"mob atravessaria o tabuleiro em s={s:F1}");
            }
            var gap = OnTrail(_sc);
            Assert.Greater(VaelMoraMobObstacles.Clearance(new VmVec2(gap.x, gap.z)), 1.5f, "vão do corredor deve ficar livre para mobs");
            foreach (var r in TrailPieces().Where(p => p.Piece == "vm_green_stairs"))
                Assert.Less(VaelMoraMobObstacles.Clearance(r.Pos), 0f, "rampa sólida para mobs");
        }
    }
}
