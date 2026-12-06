using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Mayke pt499u ("ele nem mexe as pata, ele desliza no chão"): testes automáticos de foot sliding por tipo de ator.
    /// Limite: pé APOIADO a no máximo <see cref="MaxPlantedFootSpeed"/> m/s em relação ao chão.
    /// </summary>
    public class LocomotionFootSlideTests
    {
        private const float MaxPlantedFootSpeed = 0.05f;
        private const float Dt = 1f / 60f;

        // ---------- quadrúpede (planejador puro) ----------
        private static readonly float[,] Hips = { { -0.17f, 0.5f }, { 0.17f, 0.5f }, { -0.17f, -0.25f }, { 0.17f, -0.25f } };

        private static GaitVec[] Homes(float x, float z, float yaw)
        {
            var r = new GaitVec[4];
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            for (int i = 0; i < 4; i++)
            {
                float hx = Hips[i, 0], hz = Hips[i, 1];
                r[i] = new GaitVec(x + hx * c + hz * s, 0f, z - hx * s + hz * c);
            }
            return r;
        }

        /// <param name="mode">0 frente, 1 ré, 2 lado, 3 giro parado, 4 círculo</param>
        private static void RunPlanner(int mode, float speed, out float maxSlip, out float maxReach, out int steps)
        {
            var p = new QuadrupedFootPlanner(0.55f);
            float x = 0, z = 0, yaw = 0, cvx = 0, cvz = 0;
            var prev = new GaitVec[4]; var prevSw = new bool[4];
            maxSlip = 0; maxReach = 0; steps = 0;
            for (int f = 0; f < 360; f++)
            {
                float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw), vx = 0, vz = 0, w = 0;
                switch (mode)
                {
                    case 0: vx = fx * speed; vz = fz * speed; break;
                    case 1: vx = -fx * speed; vz = -fz * speed; break;
                    case 2: vx = fz * speed; vz = -fx * speed; break;
                    case 3: w = speed; break;
                    case 4: w = 1f; vx = fx * speed; vz = fz * speed; break;
                }
                // aceleração do MoveEnemyWithVelocity (20 m/s²)
                float ax = vx - cvx, az = vz - cvz, m = Mathf.Sqrt(ax * ax + az * az), lim = 20f * Dt;
                if (m > lim) { ax *= lim / m; az *= lim / m; }
                cvx += ax; cvz += az;
                x += cvx * Dt; z += cvz * Dt; yaw += w * Dt;
                var homes = Homes(x, z, yaw);
                p.Step(Dt, homes, new GaitVec(cvx, 0, cvz));
                for (int i = 0; i < 4; i++)
                {
                    var ft = p.Foot(i);
                    if (f > 0 && !p.IsSwinging(i) && !prevSw[i]) maxSlip = Mathf.Max(maxSlip, GaitVec.FlatDistance(ft, prev[i]) / Dt);
                    if (p.IsSwinging(i) && !prevSw[i]) steps++;
                    if (f > 30) maxReach = Mathf.Max(maxReach, GaitVec.FlatDistance(ft, homes[i]));
                    prev[i] = ft; prevSw[i] = p.IsSwinging(i);
                }
            }
        }

        [TestCase(0, 5.6f, TestName = "Quadruped_Chase_5_6mps_FeetLocked")]
        [TestCase(1, 2.35f, TestName = "Quadruped_BackStep_2_35mps_FeetLocked")]
        [TestCase(1, 1.0f, TestName = "Quadruped_SlowBackStep_FeetLocked")]
        [TestCase(2, 2.0f, TestName = "Quadruped_Strafe_FeetLocked")]
        [TestCase(3, 3.14159f, TestName = "Quadruped_TurnInPlace_180dps_Steps")]
        [TestCase(4, 3.0f, TestName = "Quadruped_Circle_FeetLocked")]
        public void QuadrupedPlanner_PlantedFeetNeverSlide_AndLegsStepEveryScenario(int mode, float speed)
        {
            RunPlanner(mode, speed, out float slip, out float reach, out int steps);
            Assert.LessOrEqual(slip, MaxPlantedFootSpeed, "pé apoiado deslizou");
            Assert.LessOrEqual(reach, 0.85f * 0.55f + 1e-3f, "perna esticou além do alcance");
            Assert.Greater(steps, 8, "o bicho se moveu sem dar passos (deslizando)");
        }

        [Test]
        public void QuadrupedPlanner_Trot_UsesDiagonalPairs()
        {
            var p = new QuadrupedFootPlanner(0.55f);
            float z = 0;
            for (int f = 0; f < 240; f++)
            {
                z += 2.5f * Dt;
                p.Step(Dt, Homes(0, z, 0), new GaitVec(0, 0, 2.5f));
                if (f < 30) continue;
                Assert.AreEqual(p.IsSwinging(0), p.IsSwinging(3), "dianteira esq. + traseira dir. pisam juntas");
                Assert.AreEqual(p.IsSwinging(1), p.IsSwinging(2), "dianteira dir. + traseira esq. pisam juntas");
            }
        }

        [Test]
        public void QuadrupedPlanner_Standing_DoesNotStepForever()
        {
            var p = new QuadrupedFootPlanner(0.55f);
            int lifts = 0; bool prev = false;
            for (int f = 0; f < 300; f++)
            {
                p.Step(Dt, Homes(0, 0, 0), new GaitVec(0, 0, 0));
                bool sw = p.SwingingCount > 0;
                if (sw && !prev) lifts++;
                prev = sw;
            }
            Assert.AreEqual(0, lifts);
        }

        // ---------- quadrúpede (rig procedural real, malha sintética sem esqueleto) ----------
        private static Mesh BuildSyntheticQuadruped()
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Box(Vector3 min, Vector3 max)
            {
                int b = verts.Count;
                for (int i = 0; i < 8; i++)
                    verts.Add(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z));
                int[] f = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
                foreach (int i in f) tris.Add(b + i);
            }
            // subdivide as pernas em fatias para ter vértices ao longo da altura
            void Leg(float x, float z)
            {
                for (int s = 0; s < 10; s++) Box(new Vector3(x - 0.05f, s * 0.06f, z - 0.05f), new Vector3(x + 0.05f, (s + 1) * 0.06f, z + 0.05f));
            }
            Leg(-0.17f, 0.5f); Leg(0.17f, 0.5f); Leg(-0.17f, -0.25f); Leg(0.17f, -0.25f);
            for (int s = 0; s < 6; s++) Box(new Vector3(-0.22f, 0.55f, -0.45f + s * 0.18f), new Vector3(0.22f, 0.95f, -0.27f + s * 0.18f));
            var m = new Mesh(); m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateBounds(); m.RecalculateNormals();
            return m;
        }

        [Test]
        public void ProceduralQuadrupedRig_SkinnedFeet_DoNotSlide_ChaseBackStepTurn()
        {
            var wrapper = new GameObject("Wolf_Test");
            var body = new GameObject("Body"); body.transform.SetParent(wrapper.transform, false);
            var meshGo = new GameObject("Mesh"); meshGo.transform.SetParent(body.transform, false);
            var src = BuildSyntheticQuadruped();
            meshGo.AddComponent<MeshFilter>().sharedMesh = src;
            meshGo.AddComponent<MeshRenderer>();
            try
            {
                var rig = ProceduralQuadrupedRig.TryBuild(wrapper.transform, body.transform);
                Assert.IsNotNull(rig, "não montou o rig de pernas");
                Assert.IsTrue(rig.Active);
                Assert.IsNotNull(rig.Skin);
                Assert.AreEqual(5, rig.Skin.bones.Length);

                // vértices da sola (y≈0) agrupados por perna mais próxima
                var solesByLeg = new List<int>[4];
                for (int l = 0; l < 4; l++) solesByLeg[l] = new List<int>();
                var v0 = src.vertices;
                Vector2[] legXZ = { new Vector2(-0.17f, 0.5f), new Vector2(0.17f, 0.5f), new Vector2(-0.17f, -0.25f), new Vector2(0.17f, -0.25f) };
                for (int i = 0; i < v0.Length; i++)
                {
                    if (v0[i].y > 0.001f) continue;
                    int best = 0; float bd = 99f;
                    for (int l = 0; l < 4; l++) { float d = (new Vector2(v0[i].x, v0[i].z) - legXZ[l]).sqrMagnitude; if (d < bd) { bd = d; best = l; } }
                    solesByLeg[best].Add(i);
                }

                var baked = new Mesh();
                var prevSole = new Vector3[4]; var prevPlanted = new bool[4];
                float maxSlip = 0f; int steps = 0;
                Vector3 pos = Vector3.zero; float yaw = 0f; Vector3 vel = Vector3.zero;
                for (int f = 0; f < 420; f++)
                {
                    float t = f * Dt;
                    Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                    Vector3 target = t < 2f ? fwd * 4.5f : t < 4f ? -fwd * 2.3f : Vector3.zero; // persegue, recua, para
                    float yawRate = t >= 4.5f && t < 6.5f ? 150f : 0f;                          // vira parado
                    vel = Vector3.MoveTowards(vel, target, 20f * Dt);
                    pos += vel * Dt; yaw += yawRate * Dt;
                    wrapper.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                    rig.Tick(Dt, vel, false);
                    rig.Skin.BakeMesh(baked, true);
                    var bv = baked.vertices;
                    for (int l = 0; l < 4; l++)
                    {
                        Vector3 c = Vector3.zero;
                        foreach (int i in solesByLeg[l]) c += bv[i];
                        c = rig.Skin.transform.TransformPoint(c / Mathf.Max(1, solesByLeg[l].Count));
                        bool planted = rig.IsFootPlanted(l);
                        if (f > 2 && planted && prevPlanted[l])
                        {
                            Vector3 d = c - prevSole[l]; d.y = 0f;
                            maxSlip = Mathf.Max(maxSlip, d.magnitude / Dt);
                        }
                        if (!planted && prevPlanted[l]) steps++;
                        prevSole[l] = c; prevPlanted[l] = planted;
                    }
                }
                Object.DestroyImmediate(baked);
                Assert.Greater(steps, 20, "pernas não deram passos");
                Assert.LessOrEqual(maxSlip, 0.12f, "sola apoiada da malha deslizou (IK sem alcance?)");
            }
            finally
            {
                Object.DestroyImmediate(wrapper);
                Object.DestroyImmediate(src);
            }
        }

        // ---------- bípedes (clips Mixamo medidos) ----------
        [TestCase("Pro_Melee_Axe_Pack_unarmed walk back")]
        [TestCase("Pro_Melee_Axe_Pack_standing walk back")]
        [TestCase("Pro_Melee_Axe_Pack_standing walk left")]
        [TestCase("Pro_Melee_Axe_Pack_standing walk right")]
        [TestCase("ANDARDOHEROI1")]
        public void DirectionalWalkClips_AreMeasured_AndStrideMatchedHasNoSlipAcrossAiSpeeds(string clip)
        {
            Assert.IsTrue(ClipMotionTable.TryGet(clip, out var d), clip + " sem medida de passada");
            Assert.Greater(d.StrideSpeedNorm, 0.5f);
            const float hips = 0.95f;
            float clipV = d.StrideSpeedNorm * hips;
            // velocidades reais de ré/strafe/separação dos inimigos (0,3·v até a passada máxima casável)
            for (float v = clipV * LocomotionGaitRules.MinPlayback; v <= LocomotionGaitRules.MaxSlideFreeSpeed(clipV); v += 0.1f)
            {
                float pb = LocomotionGaitRules.StrideMatchedPlayback(v, clipV);
                Assert.LessOrEqual(LocomotionGaitRules.PlantedFootSlip(v, clipV, pb), MaxPlantedFootSpeed, $"{clip} @ {v:F2} m/s");
            }
        }

        [Test]
        public void DirectionalStates_MapToMeasuredClips_NotForwardWalk()
        {
            Assert.AreEqual("Pro_Melee_Axe_Pack_unarmed walk back", HeroAnimationController.ClipResourceNames[HeroMotionState.WalkBackward]);
            Assert.AreEqual("Pro_Melee_Axe_Pack_standing walk left", HeroAnimationController.ClipResourceNames[HeroMotionState.WalkStrafeLeft]);
            Assert.AreEqual("Pro_Melee_Axe_Pack_standing walk right", HeroAnimationController.ClipResourceNames[HeroMotionState.WalkStrafeRight]);
            Assert.IsTrue(HeroAnimationController.IsCyclicGaitState(HeroMotionState.WalkBackward));
        }

        [Test]
        public void Classify_LocalDirection_FromVelocityAndFacing()
        {
            // rosto +Z
            Assert.AreEqual(LocalMoveDirection.Forward, LocomotionGaitRules.Classify(0, 2, 0, 1));
            Assert.AreEqual(LocalMoveDirection.Backward, LocomotionGaitRules.Classify(0, -2, 0, 1));
            Assert.AreEqual(LocalMoveDirection.Right, LocomotionGaitRules.Classify(2, 0, 0, 1));
            Assert.AreEqual(LocalMoveDirection.Left, LocomotionGaitRules.Classify(-2, 0, 0, 1));
            Assert.AreEqual(LocalMoveDirection.Idle, LocomotionGaitRules.Classify(0.05f, 0, 0, 1));
            // histerese: 50° fora da frente continua "frente" se já era frente
            float a = 47f * Mathf.Deg2Rad;
            Assert.AreEqual(LocalMoveDirection.Forward, LocomotionGaitRules.Classify(Mathf.Sin(a), Mathf.Cos(a), 0, 1, LocalMoveDirection.Forward));
            Assert.AreEqual(LocalMoveDirection.Right, LocomotionGaitRules.Classify(Mathf.Sin(a), Mathf.Cos(a), 0, 1, LocalMoveDirection.Right));
        }

        [Test]
        public void TurnInPlace_And_Retreat_Rules()
        {
            Assert.IsTrue(LocomotionGaitRules.ShouldTurnInPlace(60f, 0f));
            Assert.IsFalse(LocomotionGaitRules.ShouldTurnInPlace(30f, 0f));
            Assert.IsFalse(LocomotionGaitRules.ShouldTurnInPlace(90f, 2f));
            Assert.AreEqual(RetreatStyle.None, LocomotionGaitRules.PlanRetreat(0.1f));
            Assert.AreEqual(RetreatStyle.BackStep, LocomotionGaitRules.PlanRetreat(1.0f));
            Assert.AreEqual(RetreatStyle.TurnAndWalk, LocomotionGaitRules.PlanRetreat(3.0f));
            // ré do lobo: passos curtos bem abaixo da velocidade de corrida
            Assert.Less(KharDunLavaWolfRules.MoveSpeedMetersPerSecond * LocomotionGaitRules.BackStepSpeedFraction, 2.6f);
        }

        [Test]
        public void Crab_SideWalkYaw_FollowsRealStepDirection()
        {
            float side = KharDunCrabClipRules.SideWalkYawDeg;
            Assert.AreEqual(side, KharDunCrabClipRules.SideYawForMove(side, 0f, side), 1e-3f);           // anda para frente: igual a antes
            float back = KharDunCrabClipRules.SideYawForMove(side, 180f, side);
            Assert.AreEqual(0f, Mathf.DeltaAngle(side + 180f, back), 1e-3f);                              // ré: o outro flanco lidera
            Assert.LessOrEqual(Mathf.Abs(back - side), 180f + 1e-3f);                                     // menor giro
            Assert.AreEqual(0f, KharDunCrabClipRules.SideYawForMove(0f, 90f, side));                      // parado/bote encara o alvo
        }

        [Test]
        public void LavaWolf_Lean_BackwardsRaisesChest()
        {
            Assert.Greater(KharDunLavaWolfRules.LocomotionLeanDeg(5.6f, 5.6f), 0f);
            Assert.Less(KharDunLavaWolfRules.LocomotionLeanDeg(-2.3f, 5.6f), 0f);
            Assert.AreEqual(0f, KharDunLavaWolfRules.LocomotionLeanDeg(0f, 5.6f));
        }

        [Test]
        public void SpeedMultiplier_StridePlaybackFollowsRealVelocity_NoSlip()
        {
            // Speed/Fluxo de Movimento (+até 30%), água, buffs: o clip casa com a velocidade MEDIDA, não com a base
            float clipV = 1.05f; // andar para trás medido no herói (calib.csv)
            foreach (float baseV in new[] { 0.6f, 0.9f, 1.2f })
                foreach (float mult in new[] { 1.0f, 1.1f, 1.3f })
                {
                    float v = baseV * mult;
                    if (v > LocomotionGaitRules.MaxSlideFreeSpeed(clipV)) continue;
                    float pb = LocomotionGaitRules.StrideMatchedPlayback(v, clipV);
                    Assert.Less(LocomotionGaitRules.PlantedFootSlip(v, clipV, pb), 1e-4f, $"v={v} mult={mult}");
                    Assert.AreEqual(LocomotionGaitRules.StrideMatchedPlayback(baseV, clipV) * mult, pb, 1e-3f, "playback escala junto com a velocidade");
                }
            // o planner do quadrúpede também: mais rápido → passos mais longos/rápidos, pé apoiado continua travado
            foreach (float mult in new[] { 1.0f, 1.3f })
            {
                RunPlanner(0, 4.3f * mult, out float slip, out _, out int steps);
                Assert.LessOrEqual(slip, MaxPlantedFootSpeed, $"lobo ×{mult}");
                Assert.Greater(steps, 8);
            }
        }
    }
}
