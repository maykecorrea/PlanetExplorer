using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Cilindros achatados do greybox (piso do fosso, ilha do Templo, altar do Covil, ilha do Portão, arena…) não podem ter
    /// CapsuleCollider (vira esfera gigante); o herói anda por cima deles com as regras do TryMove.
    /// </summary>
    public class VaelMoraFlatCylinderTests
    {
        private const float R = VaelMoraSceneRuntimeController.HeroRadius, Step = 0.15f;
        private GameObject _go; private VaelMoraWorld _w;

        [SetUp]
        public void Build()
        {
            _go = new GameObject("VM_FlatCylTest");
            _w = VaelMoraWorldBuilder.Build(_go.transform);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Clean() { if (_go != null) Object.DestroyImmediate(_go); Physics.SyncTransforms(); }

        private static float Probe(Vector3 feet, out bool found)
        {
            float best = float.NegativeInfinity; found = false;
            foreach (var h in Physics.RaycastAll(feet + Vector3.up * 1.2f, Vector3.down, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            { if (h.normal.y < 0.45f || h.point.y > feet.y + 1.2f) continue; if (h.point.y > best) { best = h.point.y; found = true; } }
            return found ? best : feet.y;
        }

        private static string Blocker(Vector3 p)
        {
            var cs = Physics.OverlapCapsule(p + Vector3.up * (0.55f + R), p + Vector3.up * 1.7f, R, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (cs.Length == 0) return null;
            var sb = new System.Text.StringBuilder(); foreach (var c in cs) sb.Append(' ').Append(c.name).Append(':').Append(c.GetType().Name);
            return sb.ToString();
        }

        /// <summary>Anda em linha reta de <paramref name="from"/> até <paramref name="to"/> (xz); devolve o pé final. Falha com o motivo.</summary>
        private static Vector3 Walk(string what, Vector3 from, Vector3 to)
        {
            var feet = from; feet.y = Probe(new Vector3(from.x, from.y + 0.5f, from.z), out bool f0);
            Assert.IsTrue(f0, $"{what}: sem chão no início {from}");
            var d = to - from; d.y = 0f; float len = d.magnitude; d /= len;
            for (float s = 0f; s < len; s += Step)
            {
                var p = feet + d * Step; float gy = Probe(p, out bool f);
                Assert.IsFalse(f && gy - feet.y > 0.75f, $"{what}: degrau/parede em s={s:F1} ({feet.y:F2}→{gy:F2})");
                var b = Blocker(p); Assert.IsNull(b, $"{what}: bloqueado em s={s:F1} pos={p} por{b}");
                if (f) p.y = gy;
                feet = p;
            }
            return feet;
        }

        [Test]
        public void Scan_NoFlattenedCylinderHasSphereLikeCapsuleCollider()
        {
            if (_w.LayerPassado != null) _w.LayerPassado.gameObject.SetActive(true);
            if (_w.LayerPresente != null) _w.LayerPresente.gameObject.SetActive(true);
            var bad = new List<string>(); int cyl = 0;
            foreach (var mf in _go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.name.StartsWith("Cylinder")) continue;
                cyl++;
                var cap = mf.GetComponent<CapsuleCollider>(); if (cap == null) continue;
                var ls = mf.transform.lossyScale;
                float r = cap.radius * Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)), h = cap.height * Mathf.Abs(ls.y);
                if (h < 2f * r - 1e-3f) bad.Add($"{mf.name} r={r:F1} h={h:F1}");
            }
            TestContext.WriteLine($"cilindros={cyl}");
            Assert.Greater(cyl, 10);
            Assert.IsEmpty(bad, "cilindros achatados com colisor-esfera: " + string.Join("; ", bad));
            foreach (var n in new[] { "PitFloor", "CentralIsland", "JudgmentAltar_Tier1", "JudgmentAltar_Tier2", "JudgmentAltar_Tier3", "Gate_Island_Platform", "Arena_Floor" })
            {
                var t = VaelMoraMapDresser.FindDeep(_go.transform, n);
                Assert.IsNotNull(t, n);
                Assert.IsNotNull(t.GetComponent<MeshCollider>(), n + " sem MeshCollider");
            }
        }

        [Test]
        public void Temple_Past_HallToIslandOverBridge()
        {
            _w.LayerPassado.gameObject.SetActive(true); _w.LayerPresente.gameObject.SetActive(false);
            if (_w.TempleBarrier != null) _w.TempleBarrier.gameObject.SetActive(false); // barreira = enigma resolvido
            Physics.SyncTransforms();
            var c = VaelMoraLayout.TempleHallCenter;
            var end = Walk("templo(passado) salão→ilha", new Vector3(c.X, 0f, 401f), new Vector3(c.X, 0f, c.Z - VaelMoraWorldBuilder.TempleIslandRadius + 0.6f));
            Assert.Greater(end.z, VaelMoraLayout.TempleHallCenter.Z - VaelMoraWorldBuilder.TempleIslandRadius, "chegou à ilha central (antes: esfera de 8 m)");
            Assert.That(end.y, Is.InRange(-0.15f, 0.6f), "pé no topo da ilha/pedestal");
        }

        [Test]
        public void Temple_Present_PitFloorRing_AndIslandTop()
        {
            _w.LayerPassado.gameObject.SetActive(false); _w.LayerPresente.gameObject.SetActive(true);
            Physics.SyncTransforms();
            var c = new Vector3(VaelMoraLayout.TempleHallCenter.X, 0f, VaelMoraLayout.TempleHallCenter.Z);
            // fundo do fosso (antes: esfera de 20 m engolindo o salão)
            // arco oeste (leste tem as lajes altas da Trava 2; sul tem a ponte)
            var feet = c + new Vector3(Mathf.Cos(2.2f), 0f, Mathf.Sin(2.2f)) * 14f; feet.y = VaelMoraWorldBuilder.TemplePitFloorY;
            float lo = 99f, hi = -99f;
            for (int i = 1; i <= 10; i++) // até a rampa oeste do fosso (PitRamp_West)
            {
                float a = 2.2f + i * 0.1f; var to = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 14f; to.y = feet.y;
                feet = Walk($"fosso a={a:F1}", feet, to);
                lo = Mathf.Min(lo, feet.y); hi = Mathf.Max(hi, feet.y);
            }
            Assert.AreEqual(VaelMoraWorldBuilder.TemplePitFloorY, lo, 0.1f, "pisa no fundo do fosso");
            Assert.Less(hi, -1f, "fica no fosso (rampa da estátua caída ok; esfera levaria a ~+17 m)");
            // topo da ilha, da borda até perto do núcleo (diagonal, longe dos pedestais)
            var dir = new Vector3(1f, 0f, 1f).normalized;
            var e = Walk("ilha topo", c + dir * 7.4f, c + dir * 3.2f);
            Assert.That(e.y, Is.InRange(-0.15f, 0.6f), "topo da ilha (antes: esfera de 8 m, topo ~6,75)");
        }

        [Test]
        public void Covil_JudgmentAltar_ClimbTiersToTalkRadius()
        {
            var al = VaelMoraLayout.SerpentAltar;
            var talk = VaelMoraMapDresser.FindDeep(_go.transform, "Altar_Talk");
            Assert.IsNotNull(talk);
            float gy = Probe(new Vector3(al.X, 30f, al.Z + 15f), out _);
            var end = Walk("altar", new Vector3(al.X, gy, al.Z + 15f), new Vector3(al.X, gy, al.Z + 3.5f));
            float d = Vector2.Distance(new Vector2(end.x, end.z), new Vector2(talk.position.x, talk.position.z));
            var it = talk.GetComponent<VaelMoraInteractable>();
            Assert.LessOrEqual(d, it.Radius, "herói alcança o raio de fala do altar");
            Assert.LessOrEqual(Mathf.Abs(end.y - talk.position.y), 6f);
            Assert.Greater(end.y, gy + 1f, "subiu os níveis do altar");
        }

        [Test]
        public void Portao_GateIslandTop_Walkable()
        {
            var c = new Vector3(VaelMoraLayout.Center.X, 0f, VaelMoraLayout.Center.Z);
            var e = Walk("ilha do portão", c + new Vector3(-7f, 0.4f, -9f), c + new Vector3(7f, 0.4f, -9f));
            Assert.Less(e.y, 1f, "topo plano da ilha (antes: esfera de 15 m)");
        }
    }
}
