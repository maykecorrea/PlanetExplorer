using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Alinhamento de todas as auras/arcos (t418u "tá tudo torto"): malhas com eixo certo, arco de golpe
    /// no plano do swing centrado no peito e virado para o ataque em 8 direções, efeitos de chão planos
    /// na normal do terreno (também em rampa) e âncora que ignora pitch/roll de bone.
    /// </summary>
    public class VfxAuraAlignmentTests
    {
        const float AngTol = 4.0f;

        static readonly Vector3[] EightDirs =
        {
            new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, -1f),
            new Vector3(0f, 0f, -1f), new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 0f), new Vector3(-1f, 0f, 1f),
        };

        // ===================== Malhas =====================

        static bool TryCorrectedExtents(VfxMeshKind kind, out Vector3 min, out Vector3 max, out Vector3 mean)
        {
            min = max = mean = Vector3.zero;
            var mesh = VfxObjectPoolAndLibrary.GetMesh(kind);
            if (mesh == null) return false;
            var v = mesh.vertices;
            if (v == null || v.Length == 0) return false;
            Quaternion c = VfxMeshBasis.CorrectionRotation(kind);
            min = Vector3.one * float.MaxValue; max = Vector3.one * float.MinValue;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = c * v[i];
                min = Vector3.Min(min, p); max = Vector3.Max(max, p); mean += p;
            }
            mean /= v.Length;
            return true;
        }

        [Test]
        public void SlashArcMesh_AfterCorrection_LiesInSwingPlane_WithBellyForward()
        {
            foreach (var kind in new[] { VfxMeshKind.SlashArc, VfxMeshKind.SlashDoubleCross })
            {
                if (!TryCorrectedExtents(kind, out var mn, out var mx, out var mean)) { Assert.Inconclusive($"{kind} não carregou."); return; }
                Vector3 size = mx - mn;
                float planar = Mathf.Max(size.x, size.z);
                // o X duplo são dois arcos cruzados inclinados (±~32°): só a meia-lua simples é chapada
                Assert.Less(size.y, planar * (kind == VfxMeshKind.SlashArc ? 0.35f : 0.7f), $"{kind}: depois da correção a meia-lua deve ficar DEITADA no plano do swing (alt {size.y:0.00} vs plano {planar:0.00}).");
                Assert.Greater(mean.z, 0.15f, $"{kind}: a barriga do arco deve apontar para +Z (direção do ataque), média z={mean.z:0.00}.");
                Assert.Less(Mathf.Abs(mean.x), 0.1f, $"{kind}: arco simétrico em X (média x={mean.x:0.00}).");
            }
        }

        [Test]
        public void BeamTubeMesh_AfterCorrection_GrowsAlongForward()
        {
            if (!TryCorrectedExtents(VfxMeshKind.BeamTube, out var mn, out var mx, out _)) { Assert.Inconclusive("BeamTube não carregou."); return; }
            Assert.AreEqual(0f, mn.z, 0.05f, "o feixe nasce em z=0");
            Assert.AreEqual(1f, mx.z, 0.05f, "o feixe vai até z=1 (escala z = comprimento)");
            Assert.Less(mx.y - mn.y, 0.8f, "o feixe não pode virar poste em Y");
        }

        [Test]
        public void ForwardAndZUpCorrections_AreExclusive_AndPoolUsesThem()
        {
            foreach (VfxMeshKind k in System.Enum.GetValues(typeof(VfxMeshKind)))
                Assert.IsFalse(VfxMeshBasis.NeedsZUpCorrection(k) && VfxMeshBasis.NeedsForwardCorrection(k), k.ToString());

            var node = VfxObjectPoolAndLibrary.AcquireMeshNode(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, null);
            try
            {
                Assert.IsNotNull(node);
                Transform axis = node.Tr.Find("MeshAxis");
                Assert.IsNotNull(axis, "nó do pool precisa do filho MeshAxis");
                Assert.Less(Quaternion.Angle(axis.localRotation, Quaternion.Euler(90f, 0f, 0f)), 0.5f, "SlashArc: +90° em X no MeshAxis");
            }
            finally { if (node != null && node.Go != null) Object.DestroyImmediate(node.Go); }
        }

        // ===================== Arco de golpe =====================

        [Test]
        public void ArcMeshRotation_PointsBellyAtLineAngle()
        {
            var frames = new[] { Quaternion.identity, VfxGroundAlign.SwingFrame(new Vector3(1f, 0f, 1f), -12f), Quaternion.Euler(10f, 135f, -14f) };
            foreach (var f in frames)
                for (float th = -180f; th <= 180f; th += 45f)
                {
                    Vector3 line = f * new Vector3(Mathf.Cos(th * Mathf.Deg2Rad), 0f, Mathf.Sin(th * Mathf.Deg2Rad));
                    Vector3 belly = VfxGroundAlign.ArcMeshRotation(f, th) * Vector3.forward;
                    Assert.Less(Vector3.Angle(line, belly), 0.5f, $"θ={th}");
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(th, VfxGroundAlign.ArcAngleOf(f, line))), 0.5f);
                }
        }

        [Test]
        public void BasicStrikeSlash_In8Directions_IsCenteredOnChest_FlatAndFacingAttack()
        {
            var spec = CharacterActionProfileCatalog.GetSkillChoreography("skill_basic_strike");
            Assert.IsNotNull(spec);
            Assert.AreEqual(MagicArtEffectPattern.BasicAetherSlash, spec.VfxPattern);
            Mesh arcMesh = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.SlashArc);

            Vector3 caster = new Vector3(5f, 0f, -3f);
            foreach (var d in EightDirs)
            {
                Vector3 dir = d.normalized;
                var go = AetherMagicArtEffect3DController.SpawnNow(spec, caster, caster + dir * 1.6f);
                try
                {
                    var runner = go.GetComponent<MagicArtEffectRunner>();
                    Assert.Greater(runner.SlashCountForTests, 0);
                    for (int i = 0; i < runner.SlashCountForTests; i++)
                    {
                        Assert.IsTrue(runner.TryGetSlashForTests(i, out var c, out var frame, out var r, out var start, out var sweep));
                        Assert.Less(VfxMeshBasis.XzDistance(c, caster), 0.05f, $"dir {d}: arco corpo a corpo centrado no herói");
                        Assert.AreEqual(VfxGroundAlign.ChestHeight, c.y - caster.y, 0.05f, $"dir {d}: na altura do peito");
                        Assert.LessOrEqual(Vector3.Angle(frame * Vector3.up, Vector3.up), 16f, $"dir {d}: plano do swing quase horizontal");
                        Vector3 mid = frame * new Vector3(Mathf.Cos((start + sweep * 0.5f) * Mathf.Deg2Rad), 0f, Mathf.Sin((start + sweep * 0.5f) * Mathf.Deg2Rad));
                        Assert.Less(Vector3.Angle(VfxGroundAlign.FlatForward(mid), dir), AngTol, $"dir {d}: meio do giro na direção do ataque");
                        Assert.GreaterOrEqual(r, 1.6f, $"dir {d}: raio alcança o alvo");
                    }

                    if (arcMesh == null) continue;
                    runner.TickForTests(0.18f); // meio do golpe
                    MeshRenderer arc = null;
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false))
                        if (mf.sharedMesh == arcMesh) { arc = mf.GetComponent<MeshRenderer>(); break; }
                    Assert.IsNotNull(arc, "malha do slash ativa no meio do golpe");
                    Bounds b = arc.bounds;
                    Assert.Less(b.size.y, Mathf.Max(b.size.x, b.size.z) * 0.45f, $"dir {d}: meia-lua deitada, não em pé (y={b.size.y:0.00})");
                    Vector3 toArc = b.center - caster; toArc.y = 0f;
                    Assert.Greater(Vector3.Dot(toArc.normalized, dir), 0.3f, $"dir {d}: meia-lua à frente do herói");
                    Assert.Less(Mathf.Abs(b.center.y - (caster.y + VfxGroundAlign.ChestHeight)), 0.45f, $"dir {d}: meia-lua na altura do peito");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void RangedSlash_StaysOnTarget()
        {
            var spec = CharacterActionProfileCatalog.GetSkillChoreography("skill_basic_strike");
            Vector3 caster = Vector3.zero, target = new Vector3(0f, 0f, 6f);
            var go = AetherMagicArtEffect3DController.SpawnNow(spec, caster, target);
            try
            {
                var runner = go.GetComponent<MagicArtEffectRunner>();
                Assert.IsTrue(runner.TryGetSlashForTests(0, out var c, out _, out _, out _, out _));
                Assert.Less(VfxMeshBasis.XzDistance(c, target), 0.05f, "longe do alcance da arma o corte fica no alvo");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ===================== Chão =====================

        static GameObject MakeSlope(float tiltDeg, float yaw, Vector3 at)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "SlopeTest";
            g.transform.position = at;
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tiltDeg, 0f, 0f);
            g.transform.localScale = new Vector3(30f, 0.2f, 30f);
            Physics.SyncTransforms();
            return g;
        }

        static Vector3 TopNormal(GameObject slope) => slope.transform.up;

        [Test]
        public void TrySampleGround_OnSlope_ReturnsSurfaceNormal_AndClampsSteep()
        {
            var slope = MakeSlope(20f, 30f, new Vector3(200f, -0.1f, 200f));
            try
            {
                Assert.IsTrue(VfxGroundAlign.TrySampleGround(new Vector3(200f, 0f, 200f), out var p, out var n));
                Assert.Less(Vector3.Angle(n, TopNormal(slope)), 1f);
                Assert.Less(Mathf.Abs(p.y), 0.3f);
                Vector3 area = VfxGroundAlign.SampleAreaNormal(new Vector3(200f, 0f, 200f), 2f);
                Assert.Less(Vector3.Angle(area, TopNormal(slope)), 1.5f);
            }
            finally { Object.DestroyImmediate(slope); }

            Vector3 steep = Quaternion.Euler(60f, 0f, 0f) * Vector3.up;
            Assert.AreEqual(VfxGroundAlign.MaxGroundTiltDeg, Vector3.Angle(Vector3.up, VfxGroundAlign.ClampNormal(steep)), 0.5f);
        }

        [Test]
        public void GroundRotation_In8Directions_IsFlatOnNormal_AndKeepsYaw()
        {
            Vector3 n = (Quaternion.Euler(15f, 40f, 0f) * Vector3.up).normalized;
            foreach (var d in EightDirs)
            {
                Quaternion q = VfxGroundAlign.GroundRotation(n, d);
                Assert.Less(Vector3.Angle(q * Vector3.up, n), 0.5f);
                Vector3 f = VfxGroundAlign.FlatForward(q * Vector3.forward);
                Assert.Less(Vector3.Angle(f, d.normalized), 8f, $"yaw {d}");
            }
            Assert.Less(Quaternion.Angle(VfxGroundAlign.GroundRotation(Vector3.up, Vector3.forward), Quaternion.identity), 0.01f);
        }

        [Test]
        public void GroundAnchor_IgnoresBonePitchRoll_FollowsPivot_OnFlatAndSlope()
        {
            foreach (float tilt in new[] { 0f, 18f })
            {
                var slope = MakeSlope(tilt, 0f, new Vector3(-300f, -0.1f, 50f));
                var hero = new GameObject("HeroPivotTest");
                var fx = new GameObject("AuraTest");
                try
                {
                    var anchor = VfxGroundAnchor.Attach(fx, hero.transform, 0.04f);
                    foreach (var d in EightDirs)
                    {
                        hero.transform.position = new Vector3(-300f, 1f, 50f) + d.normalized * 2f;
                        // bone/animação torta: pitch e roll grandes no alvo
                        hero.transform.rotation = Quaternion.LookRotation(d.normalized) * Quaternion.Euler(35f, 0f, -25f);
                        anchor.Snap();
                        Assert.Less(Vector3.Angle(fx.transform.up, TopNormal(slope)), 1f, $"tilt {tilt} dir {d}: aura plana no chão");
                        Assert.Less(VfxMeshBasis.XzDistance(fx.transform.position, hero.transform.position), 0.12f, $"tilt {tilt} dir {d}: centrada no pivô");
                        Vector3 f = VfxGroundAlign.FlatForward(fx.transform.forward);
                        Assert.Less(Vector3.Angle(f, d.normalized), 10f, $"tilt {tilt} dir {d}: só o yaw do alvo");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(fx); Object.DestroyImmediate(hero); Object.DestroyImmediate(slope);
                }
            }
        }

        [Test]
        public void ConformLineRing_PointsLieOnGroundPlane_AndRibbonFacesNormal()
        {
            var go = new GameObject("RingTest");
            try
            {
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 40;
                Vector3 n = (Quaternion.Euler(-22f, 70f, 0f) * Vector3.up).normalized;
                Vector3 c = new Vector3(3f, 1f, 4f);
                VfxGroundAlign.ConformLineRing(lr, c, 1.25f, n, 0.08f);
                Assert.AreEqual(LineAlignment.TransformZ, lr.alignment);
                Assert.Less(Vector3.Angle(go.transform.forward, n), 0.5f, "fita deitada: Z do transform = normal");
                for (int i = 0; i < lr.positionCount; i++)
                {
                    Vector3 p = lr.GetPosition(i) - c;
                    Assert.AreEqual(0.08f, Vector3.Dot(p, n), 0.01f, "ponto no plano do chão (+folga)");
                    Assert.AreEqual(1.25f, Vector3.ProjectOnPlane(p, n).magnitude, 0.01f, "raio constante");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void GroundDecalAndRings_OnSlope_FollowTerrainNormal()
        {
            var slope = MakeSlope(16f, -45f, new Vector3(0f, -0.1f, -400f));
            try
            {
                var decal = SkillWorldVfx.AcquireGroundDecal(new Vector3(0f, 0.05f, -400f), 1.5f);
                try
                {
                    Assert.Less(Vector3.Angle(decal.transform.up, TopNormal(slope)), 1.5f, "decal deitado na rampa");
                }
                finally { Object.DestroyImmediate(decal.gameObject); }

                // anel de chão do coreógrafo (identity, rente ao solo) segue a rampa
                var spec = CharacterActionProfileCatalog.GetSkillChoreography("skill_basic_strike");
                var go = AetherMagicArtEffect3DController.SpawnNow(spec, new Vector3(1.5f, 0f, -400f), new Vector3(0f, 0f, -400f));
                try
                {
                    var runner = go.GetComponent<MagicArtEffectRunner>();
                    Assert.Less(Vector3.Angle(runner.TargetGroundNormalForTests, TopNormal(slope)), 1.5f);
                }
                finally { Object.DestroyImmediate(go); }
            }
            finally { Object.DestroyImmediate(slope); }
        }

        [Test]
        public void SilenceCross_StandsUpright_FacingForward()
        {
            Quaternion q = Quaternion.Euler(-90f, 0f, 0f) * VfxMeshBasis.CorrectionRotation(VfxMeshKind.SlashDoubleCross);
            Assert.Less(Quaternion.Angle(q, Quaternion.identity), 0.5f, "o X do silêncio fica em pé diante do rosto (malha crua XY)");
        }
    }
}
