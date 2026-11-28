using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Esquiva: o destino sempre respeita grid/props e, com a direção pedida bloqueada, tenta outras para o herói realmente sair do lugar.</summary>
    public class HudDodgeDisplacementTests
    {
        private const float Step = SkillDeliveryRules.GridProbeStepMeters;
        private const float Max = DodgeRollState.DistanceMeters;

        [Test]
        public void FreePath_GoesFullDistance_InThePreferredDirection()
        {
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(Vector3.zero, Vector3.right, Max, Step, (a, b, c, d) => true, out Vector3 used);
            Assert.AreEqual(Max, end.x, 0.001f);
            Assert.AreEqual(0f, end.z, 0.001f);
            Assert.AreEqual(1f, used.x, 0.001f);
        }

        [Test]
        public void BlockedAhead_FallsBackToAFreeDirection_AndStillMoves()
        {
            // Parede logo à direita (x > 0.3): antes a esquiva virava "gesto parado"
            System.Func<float, float, float, float, bool> noRightWall = (fx, fz, tx, tz) => tx < 0.3f;
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(Vector3.zero, Vector3.right, Max, Step, noRightWall, out Vector3 used);
            float moved = SkillDeliveryRules.FlatDistance(Vector3.zero, end);
            Assert.GreaterOrEqual(moved, SkillDeliveryRules.DodgeMinUsefulMeters, "Saiu do lugar.");
            Assert.Less(end.x, 0.3f, "Nunca atravessa a parede.");
            Assert.Less(used.x, 0.5f, "Direção usada não é a bloqueada.");
        }

        [Test]
        public void FullyBoxedIn_StaysPut_AndKeepsPreferredFacing()
        {
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(Vector3.zero, Vector3.forward, Max, Step, (a, b, c, d) => false, out Vector3 used);
            Assert.AreEqual(0f, SkillDeliveryRules.FlatDistance(Vector3.zero, end), 0.0001f);
            Assert.AreEqual(1f, used.z, 0.001f);
        }

        [Test]
        public void TinyPocket_PicksTheLongestAvailableAndStaysInside()
        {
            System.Func<float, float, float, float, bool> pocket = (fx, fz, tx, tz) => Mathf.Abs(tx) < 0.5f && Mathf.Abs(tz) < 0.5f;
            Vector3 direct = SkillDeliveryRules.ResolveLineEnd(Vector3.zero, Vector3.right, Max, Step, pocket);
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(Vector3.zero, Vector3.right, Max, Step, pocket, out _);
            Assert.GreaterOrEqual(SkillDeliveryRules.FlatDistance(Vector3.zero, end), SkillDeliveryRules.FlatDistance(Vector3.zero, direct) - 0.001f);
            Assert.Less(Mathf.Abs(end.x), 0.5f);
            Assert.Less(Mathf.Abs(end.z), 0.5f);
        }

        [Test]
        public void UsableDirection_IsNeverReplaced()
        {
            // 1,2 m livres à frente (≥ 1 m útil): mantém a direção pedida, mesmo curta
            System.Func<float, float, float, float, bool> wall = (fx, fz, tx, tz) => tx < 1.25f;
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(Vector3.zero, Vector3.right, Max, Step, wall, out Vector3 used);
            Assert.AreEqual(1f, used.x, 0.001f);
            Assert.Greater(end.x, SkillDeliveryRules.DodgeMinUsefulMeters - 0.001f);
            Assert.AreEqual(0f, end.z, 0.001f);
        }

        [Test]
        public void ZeroDirection_DoesNotMove()
        {
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(new Vector3(3f, 0f, 4f), Vector3.zero, Max, Step, (a, b, c, d) => true, out Vector3 used);
            Assert.AreEqual(new Vector3(3f, 0f, 4f), end);
            Assert.AreEqual(Vector3.zero, used);
        }

        [Test]
        public void VerticalComponentOfDirection_IsIgnored()
        {
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(Vector3.zero, new Vector3(1f, 5f, 0f), Max, Step, (a, b, c, d) => true, out Vector3 used);
            Assert.AreEqual(0f, used.y, 0.0001f);
            Assert.AreEqual(0f, end.y, 0.0001f);
        }

        [Test]
        public void OnRealNavGrid_EndIsAlwaysWalkable_NextToAWall()
        {
            const float T = 1.6f;
            var nav = new WalkGridNavGraph(10, 3, T, 0.45f, (x, y) => x != 3, (x, y) => 0);
            var from = new Vector3(nav.CellCenterX(2), 0f, nav.CellCenterZ(1));
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(from, Vector3.right, Max, Step, nav.CanMoveWorld, out _);
            Assert.IsTrue(nav.WorldToCell(end.x, end.z, out int gx, out int gy) && nav.IsWalkable(gx, gy), "Destino dentro da malha andável.");
            Vector3 direct = SkillDeliveryRules.ResolveLineEnd(from, Vector3.right, Max, Step, nav.CanMoveWorld);
            Assert.GreaterOrEqual(SkillDeliveryRules.FlatDistance(from, end), SkillDeliveryRules.FlatDistance(from, direct) - 0.001f);
        }
    }
}
