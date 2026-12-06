using System.Collections;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetDiscover.Tests.VaelMora.PlayMode
{
    /// <summary>
    /// Smoke da fatia vertical em Play Mode: a cena real roda o loop (Update) sem exceções,
    /// o herói anda no chão, o Anel desperta no pórtico e troca de camada, e o mergulho leva ao labirinto 2.5D com nado.
    /// Qualquer Debug.LogError/exceção durante o teste o reprova (LogAssert padrão do Test Framework).
    /// </summary>
    public sealed class VaelMoraPlayModeSmokeTests
    {
        private static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        [UnityTest, Timeout(240000)]
        public IEnumerator VerticalSlice_SurfaceTempleDiveSwim()
        {
            SceneManager.LoadScene("Scene_VaelMora", LoadSceneMode.Single);
            yield return Frames(3);
            var ctrl = Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
            Assert.IsNotNull(ctrl, "controlador na cena");
            for (int i = 0; i < 200 && !ctrl.Initialized; i++) yield return null;
            Assert.IsTrue(ctrl.Initialized, "InitializeRuntime rodou no Start");
            Assert.IsNotNull(ctrl.Hero, "herói instanciado");
            ctrl.DebugSkipDialogue();
            Assert.AreEqual(VmMode.Surface, ctrl.Mode, "Cena 1 encerrada → superfície");

            // 1) andar ~1 s na Margem: herói se move e continua sobre o chão
            var p0 = ctrl.Hero.position;
            ctrl.DebugMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.0f);
            ctrl.DebugMove = Vector2.zero;
            yield return Frames(5);
            var p1 = ctrl.Hero.position;
            Assert.Greater(Vector3.Distance(new Vector3(p0.x, 0f, p0.z), new Vector3(p1.x, 0f, p1.z)), 1.0f, "herói andou");
            Assert.Greater(p1.y, -2f, "não atravessou o chão");
            Assert.AreEqual(VmMode.Surface, ctrl.Mode);

            // 2) pórtico do Templo: Anel desperta; troca de camada dentro do salão
            var portico = VaelMoraLayout.TemplePortico;
            ctrl.DebugTeleport(new Vector3(portico.X, 2f, portico.Z));
            yield return Frames(10);
            ctrl.DebugSkipDialogue();
            Assert.IsTrue(ctrl.Temple.Time.Awakened, "Anel desperto no pórtico");
            var inside = VaelMoraLayout.TempleHallCenter;
            ctrl.DebugTeleport(new Vector3(inside.X - 14f, 2f, inside.Z - 14f));
            yield return Frames(10);
            ctrl.DebugSkipDialogue();
            var before = ctrl.Temple.Time.Current;
            ctrl.RequestTimeShift();
            yield return Frames(3);
            ctrl.DebugSkipDialogue(); // Cena 2 na primeira troca
            Assert.AreNotEqual(before, ctrl.Temple.Time.Current, "troca Passado/Presente aplicada");
            Assert.AreEqual(ctrl.Temple.IsPast, ctrl.World.LayerPassado.gameObject.activeSelf, "Layer_Passado segue a camada");
            Assert.AreEqual(!ctrl.Temple.IsPast, ctrl.World.LayerPresente.gameObject.activeSelf, "Layer_Presente segue a camada");

            // 3) mergulho: sem imunidade mataria; com a Pele de Névoa entra no labirinto 2.5D
            ctrl.Progress.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
            Assert.IsTrue(ctrl.Progress.CanDiveIntoAbyss);
            var d = VaelMoraLayout.AbyssDivePoint;
            ctrl.DebugTeleport(new Vector3(d.X, 2f, d.Z));
            yield return Frames(2);
            ctrl.DebugDive();
            Assert.AreEqual(VmMode.DiveTransition, ctrl.Mode);
            yield return new WaitForSeconds(1.4f);
            ctrl.DebugSkipDialogue();
            Assert.AreEqual(VmMode.Abyss, ctrl.Mode, "entrou no Abismo");
            float x0 = ctrl.SwimX;
            ctrl.DebugMove = new Vector2(1f, 0f);
            yield return new WaitForSeconds(1.0f);
            ctrl.DebugMove = Vector2.zero;
            Assert.Greater(ctrl.SwimX, x0 + 1f, "nadou para a direita");
            Assert.That(ctrl.Hero.position.z, Is.EqualTo(ctrl.World.LabyrinthOrigin.z).Within(0.6f), "eixo Z travado no plano jogável");
            Assert.Greater(ctrl.HeroHp, 0f);
        }
    }
}
