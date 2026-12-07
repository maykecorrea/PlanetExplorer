using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Mobs da fase 3: colisão/contorno da Trilha Elevada de Raízes e destroços, leitura da Criatura da Fossa e dos Guardiões.</summary>
    public class VaelMoraMobNavTests
    {
        private const float Step = 0.12f;

        /// <summary>Mesmo laço do runtime (sem física): caminho A* quando a reta está bloqueada + leque local. Falha se pisar em obstáculo.</summary>
        private static float Chase(VmVec2 start, VmVec2 goal, float body, out int steps, out string why)
        {
            System.Func<VmVec2, bool> blocked = p => VaelMoraMobObstacles.Blocked(p, body);
            var pos = start; int side = 1; List<VmVec2> path = null; int idx = 0; float pathAge = 99f;
            why = null;
            for (steps = 0; steps < 4000; steps++)
            {
                if (VmVec2.Distance(pos, goal) < 1.2f) break;
                var desired = goal - pos;
                if (!VaelMoraMobSteering.LineClear(pos, goal, blocked))
                {
                    if (path == null || pathAge > 6f) { path = VaelMoraMobSteering.FindPath(pos, goal, blocked); idx = 0; pathAge = 0f; }
                    pathAge += Step;
                    if (path != null && path.Count > 0)
                    {
                        while (idx < path.Count - 1 && VmVec2.Distance(pos, path[idx]) < 1f) idx++;
                        desired = path[idx] - pos;
                    }
                }
                else path = null;
                if (!VaelMoraMobSteering.Choose(pos, desired, Step, 1.4f, ref side, blocked, out var next)) { why = "travou em " + pos; break; }
                if (blocked(next)) { why = "pisou em obstáculo em " + next; break; }
                pos = next;
            }
            return VmVec2.Distance(pos, goal);
        }

        [Test]
        public void Obstacles_RootTrailAndDebrisBlock_CorridorCrossingStaysOpen()
        {
            var trail = VaelMoraLayout.GetRoute("flanco_raizes_bosque").Shape;
            var onTrail = new VmVec2(trail.A.X + (trail.B.X - trail.A.X) * 0.25f, trail.A.Z + (trail.B.Z - trail.A.Z) * 0.25f);
            Assert.IsTrue(VaelMoraMobObstacles.Clearance(onTrail) < 0f, "trilha de raízes deve ser obstáculo");
            float tz = (VaelMoraMobObstacles.CorridorZ - trail.A.Z) / (trail.B.Z - trail.A.Z);
            var crossing = new VmVec2(trail.A.X + (trail.B.X - trail.A.X) * tz, VaelMoraMobObstacles.CorridorZ);
            Assert.IsTrue(VaelMoraMobObstacles.Clearance(crossing) > 1f, "corredor z≈255 deve atravessar a trilha");
            int boxes = 0;
            foreach (var pl in VaelMoraMapPlan.Placements)
            {
                var pc = VaelMoraMapPlan.GetPiece(pl.Piece);
                if (pc == null || pc.Collider != VmPieceCollider.Box) continue;
                Assert.IsTrue(VaelMoraMobObstacles.Footprint.ContainsKey(pc.Id), "sem pegada: " + pc.Id);
                Assert.IsTrue(VaelMoraMobObstacles.Clearance(pl.Pos) < 0f, $"{pl.Piece} em {pl.Pos} não bloqueia");
                boxes++;
            }
            Assert.Greater(boxes, 50);
        }

        [Test]
        public void Footprints_MatchMaykePrefabBounds()
        {
            foreach (var kv in VaelMoraMobObstacles.Footprint)
            {
                var pf = Resources.Load<GameObject>("Models/VaelMora/Map/" + kv.Key);
                Assert.IsNotNull(pf, kv.Key);
                var rs = pf.GetComponentsInChildren<Renderer>();
                var go = Object.Instantiate(pf); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); go.transform.localScale = Vector3.one;
                var b = new Bounds(); bool init = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds); }
                Object.DestroyImmediate(go);
                Assert.AreEqual(b.size.x, kv.Value.X, b.size.x * 0.06f + 0.05f, kv.Key + " X");
                Assert.AreEqual(b.size.z, kv.Value.Z, b.size.z * 0.06f + 0.05f, kv.Key + " Z");
            }
        }

        [Test]
        public void Chase_AcrossRootTrail_PathsAroundWithoutClipping()
        {
            // a reta de um lado ao outro da trilha atravessa as raízes; o mob tem que contornar (pelo corredor ou pela ponta)
            var start = new VmVec2(141f, 238f); var goal = new VmVec2(162f, 233f);
            float body = VaelMoraMobPlacement.BodyRadius(VaelMoraMobKind.GuardiaoCristalBosque);
            System.Func<VmVec2, bool> blocked = p => VaelMoraMobObstacles.Blocked(p, body);
            Assert.IsFalse(blocked(start), "início livre"); Assert.IsFalse(blocked(goal), "alvo livre");
            Assert.IsFalse(VaelMoraMobSteering.LineClear(start, goal, blocked), "a reta precisa cruzar a trilha");
            float left = Chase(start, goal, body, out int steps, out string why);
            Assert.IsNull(why, why);
            Assert.Less(left, 1.3f, $"não chegou (faltou {left:F1} m em {steps} passos)");
        }

        [Test]
        public void Chase_AroundRuinsDebris_PathsAroundWithoutClipping()
        {
            float body = VaelMoraMobPlacement.BodyRadius(VaelMoraMobKind.SlimeBruto);
            System.Func<VmVec2, bool> blocked = p => VaelMoraMobObstacles.Blocked(p, body);
            int tested = 0;
            foreach (var pl in VaelMoraMapPlan.Placements.Where(p => p.Chunk == "ruinas" && VaelMoraMapPlan.GetPiece(p.Piece)?.Collider == VmPieceCollider.Box))
            {
                var a = new VmVec2(pl.Pos.X - 5f, pl.Pos.Z + 0.3f); var b = new VmVec2(pl.Pos.X + 5f, pl.Pos.Z - 0.3f);
                if (blocked(a) || blocked(b) || VaelMoraMobSteering.LineClear(a, b, blocked)) continue;
                float left = Chase(a, b, body, out int steps, out string why);
                Assert.IsNull(why, $"{pl.Piece}: {why}");
                Assert.Less(left, 1.3f, $"{pl.Piece} em {pl.Pos}: faltou {left:F1} m");
                tested++;
            }
            Assert.GreaterOrEqual(tested, 3, "poucos destroços testados");
        }

        [Test]
        public void Perf_PathSearchBudget_UnreachableGoalStaysCheap()
        {
            float body = 1f;
            System.Func<VmVec2, bool> blocked = p => VaelMoraMobObstacles.Blocked(p, body);
            // alvo cercado (dentro de um prédio das Ruínas): busca esgota o limite — tem que continuar barata
            var bld = VaelMoraMapPlan.Placements.First(p => p.Piece == "vm_ruined_building");
            var start = bld.Pos;
            for (int a = 0; a < 360 && (blocked(start) || VmVec2.Distance(start, bld.Pos) < 1f); a += 15)
                for (float r = 12f; r <= 22f; r += 2f)
                {
                    var c = bld.Pos + VaelMoraMobSteering.Rotate(new VmVec2(r, 0f), a);
                    if (!blocked(c)) { start = c; break; }
                }
            Assert.IsFalse(blocked(start), "sem ponto livre perto do prédio");
            VaelMoraMobSteering.FindPath(start, bld.Pos, blocked); // aquece
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) VaelMoraMobSteering.FindPath(start, bld.Pos, blocked);
            double perSearch = sw.Elapsed.TotalMilliseconds / 10.0;
            Assert.LessOrEqual(VaelMoraMobSteering.LastExpanded, 1800);
            Assert.Greater(VaelMoraMobSteering.LastExpanded, 200, "a busca deveria explorar (alvo inalcançável)");
            sw.Restart();
            for (int i = 0; i < 200; i++) VaelMoraMobSteering.LineClear(start, new VmVec2(start.X + 20f, start.Z + 6f), blocked);
            double perLine = sw.Elapsed.TotalMilliseconds / 200.0;
            TestContext.WriteLine($"A* {perSearch:F2} ms/busca ({VaelMoraMobSteering.LastExpanded} nós), reta {perLine:F3} ms");
            Assert.Less(perSearch, 10.0, $"A* caro: {perSearch:F2} ms");
            Assert.Less(perLine, 0.5, $"LineClear caro: {perLine:F3} ms");
        }

        [Test]
        public void Placements_PatrolLoops_ClearOfAllObstacles_GuardiansInClearings()
        {
            var bad = new List<string>();
            foreach (var p in VaelMoraMobPlacement.Surface)
            {
                float need = VaelMoraMobPlacement.BodyRadius(p.Kind) + (p.Kind == VaelMoraMobKind.GuardiaoCristalBosque ? 3f : 0f);
                var pts = p.Patrol.Length > 0 ? p.Patrol : new[] { p.Pos };
                for (int i = 0; i < pts.Length; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Length];
                    int n = Mathf.Max(1, (int)(VmVec2.Distance(a, b) / 0.5f));
                    for (int k = 0; k <= n; k++)
                    {
                        var q = new VmVec2(a.X + (b.X - a.X) * k / n, a.Z + (b.Z - a.Z) * k / n);
                        float c = VaelMoraMobObstacles.Clearance(q);
                        if (c < need) { bad.Add($"{p.Id} ({q.X:F1},{q.Z:F1}) folga {c:F2} < {need:F1}"); break; }
                    }
                }
            }
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        [Test]
        public void Readability_FossaGlowRimAndLocalLight_GuardianCrystalPulse()
        {
            foreach (var (id, minPulse) in new[] { ("vm_mob_criatura_fossa", 0.5f), ("vm_mob_guardiao_cristal", 1.0f) })
            {
                var pf = Resources.Load<GameObject>("Models/VaelMora/Mobs/" + id);
                Assert.IsNotNull(pf, id);
                var lod0 = pf.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.EndsWith("_LOD0"));
                var glow = lod0.sharedMaterials.FirstOrDefault(m => m != null && m.shader.name == "PlanetDiscover/VaelMora/MobGlow");
                Assert.IsNotNull(glow, id + ": sem passe de brilho no LOD0");
                Assert.IsNotNull(glow.GetTexture("_GlowMap"), id + ": sem mapa de brilho");
                Assert.GreaterOrEqual(glow.GetFloat("_PulseAmp"), minPulse, id + ": pulso fraco");
                Assert.Greater(glow.GetColor("_RimColor").maxColorComponent, 0.1f, id + ": sem aro");
                var lit = lod0.sharedMaterials[0];
                Assert.IsTrue(lit.IsKeywordEnabled("_EMISSION"));
                Assert.IsTrue(lit.GetTexture("_EmissionMap").name.EndsWith("_emis"), id + ": emissão deve vir do mapa de acentos");
            }
            var root = new GameObject("fossa_test");
            try
            {
                var l = VaelMoraSceneRuntimeController.AddFossaLight(root.transform);
                Assert.AreEqual(LightType.Point, l.type);
                Assert.Greater(l.range, 5f); Assert.Greater(l.intensity, 2f);
                Assert.Less(l.transform.localPosition.z, 0f, "luz do lado da câmera do labirinto");
                Assert.Greater(l.color.g, l.color.r, "bioluz verde-água");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
