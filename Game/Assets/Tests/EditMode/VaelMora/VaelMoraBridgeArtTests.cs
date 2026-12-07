using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Pontes com arte do Mayke (escala não-uniforme sx/sy/sz): mundo greybox + dresser como no jogo; o herói cruza cada ponte
    /// sem degrau/parede, e o convés visual (colisor caminhável da arte) cobre e acompanha o convés jogável.
    /// </summary>
    public class VaelMoraBridgeArtTests
    {
        private const float R = VaelMoraSceneRuntimeController.HeroRadius, Step = 0.15f;
        private static GameObject _go; private static Transform _art;

        [OneTimeSetUp]
        public void Build()
        {
            _go = new GameObject("VM_BridgeArtTest");
            var w = VaelMoraWorldBuilder.Build(_go.transform);
            VaelMoraMapDresser.Attach(w, null);
            _art = VaelMoraMapDresser.FindDeep(_go.transform, "12_Map_MaykeArt");
            foreach (var t in _art.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void Clean() { if (_go != null) Object.DestroyImmediate(_go); }

        private static float Probe(Vector3 feet, out bool found)
        {
            float best = float.NegativeInfinity; found = false;
            foreach (var h in Physics.RaycastAll(feet + Vector3.up * 1.2f, Vector3.down, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            { if (h.normal.y < 0.45f || h.point.y > feet.y + 1.2f) continue; if (h.point.y > best) { best = h.point.y; found = true; } }
            return found ? best : feet.y;
        }

        private static bool Blocked(Vector3 p) =>
            Physics.CheckCapsule(p + Vector3.up * (0.55f + R), p + Vector3.up * 1.7f, R, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        /// <summary>Topo (y) mais alto vindo de cima, só da arte ou só do resto.</summary>
        private static bool Top(Vector3 xz, bool art, out float y)
        {
            y = float.NegativeInfinity; bool any = false;
            foreach (var h in Physics.RaycastAll(new Vector3(xz.x, 60f, xz.z), Vector3.down, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // arte = a malha visual do Mayke (objetos _LODn); o resto = greybox
                bool isArt = h.collider.transform.IsChildOf(_art);
                if (isArt && !h.collider.name.Contains("_LOD")) continue;
                if (isArt != art || h.point.y < -30f) continue;
                if (h.point.y > y) { y = h.point.y; any = true; }
            }
            return any;
        }

        /// <summary>Regressão: Add(..., yaw, a, b, c) com 3 floats posicionais cai no overload uniforme (escala a, pitch b, roll c).</summary>
        [Test]
        public void MapPlan_NonUniformScaleCallSites_UseNamedArgs()
        {
            var path = System.IO.Path.Combine(Application.dataPath, "Scripts/Core/VaelMora/VaelMoraMapPlan.cs");
            var src = System.IO.File.ReadAllText(path); var bad = new List<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(src, @"\bAdd\(L,"))
            {
                int i = m.Index + 4, d = 1, j = i; while (d > 0) { char ch = src[j]; if (ch == '(') d++; else if (ch == ')') d--; j++; }
                var body = src.Substring(i, j - i - 1); var args = new List<string>(); int dd = 0; var cur = new System.Text.StringBuilder();
                foreach (char ch in body) { if (ch == '(' || ch == '[') dd++; if (ch == ')' || ch == ']') dd--; if (ch == ',' && dd == 0) { args.Add(cur.ToString()); cur.Clear(); } else cur.Append(ch); }
                args.Add(cur.ToString());
                if (args.Count >= 10 && !args.Exists(x => x.Contains(":"))) bad.Add("linha " + (src.Substring(0, m.Index).Split('\n').Length) + ": " + args[1].Trim());
            }
            Assert.IsEmpty(bad, "Add com 3+ floats posicionais após o yaw (ambíguo): " + string.Join("; ", bad));
        }

        [TestCase("ponte_norte")] [TestCase("ponte_sul")] [TestCase("ponte_leste")] [TestCase("ponte_oeste")] [TestCase("ponte_raizes_clareira")]
        public void Hero_CrossesBridge_ArtDeckCoversAndMatchesWalkSurface(string id)
        {
            var sh = VaelMoraLayout.GetRoute(id).Shape;
            var a = new Vector3(sh.A.X, 0f, sh.A.Z); var b = new Vector3(sh.B.X, 0f, sh.B.Z); var dir = (b - a).normalized; float len = Vector3.Distance(a, b);
            // caminhada (mesmas regras do TryMove)
            var feet = a - dir * 3f; feet.y = Probe(feet + Vector3.up * 2f, out _);
            float minY = 99f, maxStep = 0f; string fail = null; var walk = new Dictionary<int, float>();
            var trace = new System.Text.StringBuilder($"start y={feet.y:F2}");
            for (float s = -3f; s < len + 3f && fail == null; s += Step)
            {
                var p = feet + dir * Step; float gy = Probe(p, out bool f);
                if (f && gy - feet.y > 0.75f) { fail = $"degrau/parede em s={s:F1} ({feet.y:F2}→{gy:F2})"; break; }
                if (Blocked(p))
                {
                    var who = new System.Text.StringBuilder();
                    foreach (var c in Physics.OverlapCapsule(p + Vector3.up * (0.55f + R), p + Vector3.up * 1.7f, R, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        who.Append(' ').Append(c.transform.parent != null ? c.transform.parent.name + "/" : "").Append(c.name).Append(c.transform.IsChildOf(_art) ? "[arte]" : "");
                    fail = $"cápsula bloqueada em s={s:F1} y={feet.y:F2} por{who} | {trace}"; break;
                }
                if (f) { maxStep = Mathf.Max(maxStep, Mathf.Abs(gy - feet.y)); p.y = gy; }
                feet = p; walk[Mathf.RoundToInt((s + Step) * 2f)] = feet.y;
                if (trace.Length < 300 && Mathf.Repeat(s, 1.5f) < Step) trace.Append($" {s:F1}:{feet.y:F2}");
                if (s > 0f && s < len) minY = Mathf.Min(minY, feet.y);
            }
            // convés visual (malha LOD1 do Mayke, colisor temporário onde a peça usa colisor gerado) × altura onde o herói pisa
            var temp = new List<Collider>();
            foreach (var mf in _art.GetComponentsInChildren<MeshFilter>(true))
                if (mf.name.EndsWith("_LOD1") && mf.GetComponent<Collider>() == null && Vector3.Distance(mf.transform.position, (a + b) * 0.5f) < len)
                { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc); }
            Physics.SyncTransforms();
            int n = 0, cov = 0, ok = 0, low = 0; var bad = new System.Text.StringBuilder(); var prof = new System.Text.StringBuilder();
            for (float s = 1f; s < len - 1f; s += 0.5f)
            {
                var p = a + dir * s; n++;
                bool hg = Top(p, false, out float g);
                if (!Top(p, true, out float v)) { bad.Append($" s={s:F1}:sem arte"); continue; }
                cov++;
                if (Mathf.RoundToInt(s * 2f) % 8 == 0) prof.Append($" {s:F0}:{v:F2}/{(hg ? g : -99f):F2}");
                if (!walk.TryGetValue(Mathf.RoundToInt(s * 2f), out float wy)) continue;
                float d = v - wy;
                if (Mathf.Abs(d) < 0.5f) ok++; else if (bad.Length < 400) bad.Append($" s={s:F1}:{v:F2}/{wy:F2}");
                if (d < -0.5f) low++;
            }
            foreach (var c in temp) Object.DestroyImmediate(c);
            Physics.SyncTransforms();
            TestContext.WriteLine($"{id}: pts={n} cobertura={cov}/{n} pé-na-arte(±0,5m)={ok}/{cov} herói flutuando={low} passo máx={maxStep:F2} perfil arte/greybox:{prof}");
            Assert.IsNull(fail, $"{id}: {fail} | perfil arte/greybox:{prof}");
            Assert.Greater(minY, -2.5f, $"{id}: herói caiu da ponte");
            Assert.GreaterOrEqual(cov, n * 0.9f, $"{id}: arte não cobre a ponte:" + bad);
            Assert.GreaterOrEqual(ok, cov * 0.75f, $"{id}: herói não pisa no convés visual:" + bad);
        }
    }
}
