using NUnit.Framework;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Round 4: trava de apoio com passagem direta no planejador de quadrúpede (rig real da besta_crosta).</summary>
    public class QuadrupedPlannerHandoffTests
    {
        private static GaitVec[] Homes(float dz) => new[]
        {
            new GaitVec(-0.2f, 0f, 0.4f + dz), new GaitVec(0.2f, 0f, 0.4f + dz), new GaitVec(-0.2f, 0f, -0.4f + dz), new GaitVec(0.2f, 0f, -0.4f + dz),
        };

        [Test]
        public void Shove_BeyondReach_StepsInsteadOfDragging()
        {
            var p = new QuadrupedFootPlanner(0.6f) { StepInsteadOfSkid = true };
            p.Reset(Homes(0f));
            // empurrão: corpo anda 0,40 m num quadro (além de 65% da perna = 0,39 m; abaixo do teleporte)
            p.Step(1f / 60f, Homes(0.40f), new GaitVec(0f, 0f, 20f));
            Assert.IsFalse(p.SkidThisFrame, "não arrasta o pé apoiado");
            Assert.Greater(p.SwingingCount, 0, "um par levanta na hora");
        }

        [Test]
        public void Default_StillSkids()
        {
            var p = new QuadrupedFootPlanner(0.6f);
            p.Reset(Homes(0f));
            p.Step(1f / 60f, Homes(0.40f), new GaitVec(0f, 0f, 20f));
            Assert.IsTrue(p.SkidThisFrame, "sem a passagem direta, o pé além do alcance é arrastado (comportamento antigo)");
        }
    }
}
