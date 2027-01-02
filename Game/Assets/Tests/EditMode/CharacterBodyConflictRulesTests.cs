using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes puros do motor global de conflito físico de corpo entre personagens
    /// (Herói, Valerius Korr, companheiros, NPCs, monstros e pets).
    /// </summary>
    public sealed class CharacterBodyConflictRulesTests
    {
        [Test]
        public void HeadOnStepIntoValerius_IsBlockedAtCombinedBodyRadius_AndExitingIsAlwaysFree()
        {
            float heroR = CharacterBodyConflictRules.HeroBodyRadius;
            float valR = CharacterBodyConflictRules.ArmoredCompanionBodyRadius;
            float combined = heroR + valR; // 0.94m

            var bodies = new List<SolidBodyCircle>
            {
                new SolidBodyCircle(0f, 0f, valR, movable: true)
            };

            // Aproximar de fora para dentro do raio combinado é bloqueado
            Assert.IsTrue(
                CharacterBodyConflictRules.StepPenetratesAny(-1.2f, 0f, -0.5f, 0f, heroR, bodies),
                "Herói não pode entrar no corpo do Valerius.");

            // Parar fora do raio combinado é permitido
            Assert.IsFalse(
                CharacterBodyConflictRules.StepPenetratesAny(-1.2f, 0f, -(combined + 0.02f), 0f, heroR, bodies),
                "Chegar até a borda externa do corpo deve ser permitido.");

            // Já dentro do raio: afastar é sempre livre; afundar mais é bloqueado
            Assert.IsFalse(
                CharacterBodyConflictRules.StepPenetratesAny(-0.4f, 0f, -0.65f, 0f, heroR, bodies),
                "Sair de uma sobreposição nunca pode travar o personagem.");
            Assert.IsTrue(
                CharacterBodyConflictRules.StepPenetratesAny(-0.4f, 0f, -0.2f, 0f, heroR, bodies),
                "Afundar mais dentro do corpo de outro personagem deve ser bloqueado.");
        }

        [Test]
        public void AngledWalkAgainstCompanion_SlidesSmoothlyAroundShoulderWithoutPenetration()
        {
            float heroR = CharacterBodyConflictRules.HeroBodyRadius;
            float valR = CharacterBodyConflictRules.ArmoredCompanionBodyRadius;
            float combined = heroR + valR;

            var bodies = new List<SolidBodyCircle>
            {
                new SolidBodyCircle(0f, 0f, valR, movable: true)
            };

            // Herói caminha em diagonal encostando no ombro do Valerius
            bool touched = CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -0.96f, 0.25f,
                -0.65f, 0.45f,
                heroR,
                bodies,
                out float rx, out float rz);

            Assert.IsTrue(touched, "Contato lateral deve acionar deslize tangencial.");
            float dist = (float)Math.Sqrt(rx * rx + rz * rz);
            Assert.GreaterOrEqual(dist, combined - 1e-4f, "Posição deslizada não pode penetrar o corpo do Valerius.");
            Assert.Greater(rz, 0.25f, "Componente tangencial (Z) deve avançar contornando o ombro.");
        }

        [Test]
        public void MutualSeparation_ResolvesExactStackedOverlap_AndRespectsImmovableNpc()
        {
            // Caso 1: Herói e Valerius exatamente na mesma coordenada (0, 0)
            var stacked = new List<SolidBodyCircle>
            {
                new SolidBodyCircle(0f, 0f, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.35f),
                new SolidBodyCircle(0f, 0f, CharacterBodyConflictRules.ArmoredCompanionBodyRadius, movable: true, weight: 1.0f)
            };
            var dx = new float[2];
            var dz = new float[2];
            bool hadOverlap = CharacterBodyConflictRules.ComputeMutualSeparationPass(stacked, dx, dz, maxPushPerActor: 1.2f, iterations: 4);

            Assert.IsTrue(hadOverlap);
            float ax = stacked[0].X + dx[0], az = stacked[0].Z + dz[0];
            float bx = stacked[1].X + dx[1], bz = stacked[1].Z + dz[1];
            float sep = (float)Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
            Assert.GreaterOrEqual(sep, CharacterBodyConflictRules.HeroBodyRadius + CharacterBodyConflictRules.ArmoredCompanionBodyRadius - 1e-3f,
                "Separação mútua deve afastar os dois corpos para fora do raio somado.");

            // Caso 2: Herói sobreposto a um NPC fixo (Anão Koor) -> NPC fica parado, Herói recebe 100% do empurrão
            var npcPair = new List<SolidBodyCircle>
            {
                new SolidBodyCircle(0.15f, 0f, CharacterBodyConflictRules.HeroBodyRadius, movable: true, weight: 1.35f),
                new SolidBodyCircle(0f, 0f, CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f)
            };
            Assert.IsTrue(CharacterBodyConflictRules.ComputeMutualSeparationPass(npcPair, dx, dz, maxPushPerActor: 1.2f, iterations: 4));
            Assert.AreEqual(0f, dx[1], 1e-6f, "NPC imóvel não deve ser empurrado.");
            Assert.AreEqual(0f, dz[1], 1e-6f, "NPC imóvel não deve ser empurrado.");
            float heroDist = Math.Abs((npcPair[0].X + dx[0]) - npcPair[1].X);
            Assert.GreaterOrEqual(heroDist, CharacterBodyConflictRules.HeroBodyRadius + CharacterBodyConflictRules.NpcBodyRadius - 1e-3f);
        }

        [Test]
        public void TryPickClearDisplacement_SidestepsAroundPillarBehindCompanion()
        {
            // Simula o cenário exato do print: um pilar/parede em X > 0.15 logo atrás do Valerius (em 0,0),
            // bloqueando o empurrão reto (+1, 0), mas deixando as laterais (Z != 0) livres.
            bool CanStand(float x, float z) => !(x > 0.15f && Math.Abs(z) < 0.30f);

            bool ok = CharacterBodyConflictRules.TryPickClearDisplacement(
                0f, 0f,
                0.70f, 0f,
                CanStand,
                out float rx, out float rz);

            Assert.IsTrue(ok, "Deve contornar o pilar lateralmente em vez de desistir e ficar sobreposto.");
            Assert.IsTrue(CanStand(rx, rz), "Ponto escolhido deve estar em área caminhável livre.");
            Assert.Greater(Math.Abs(rz), 0.25f, "Desvio angular deve abrir espaço lateral contornando o pilar.");
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        [Test]
        public void ResolveMoveWithCircularSlide_NonFiniteInputs_NeverPropagateNaN()
        {
            var bodies = new List<SolidBodyCircle>
            {
                new SolidBodyCircle(float.NaN, 0f, 0.5f, movable: true),
                new SolidBodyCircle(0f, float.PositiveInfinity, 0.5f, movable: true),
                new SolidBodyCircle(0f, 0f, float.NaN, movable: true),
                new SolidBodyCircle(0f, 0f, CharacterBodyConflictRules.ArmoredCompanionBodyRadius, movable: true, weight: float.NaN)
            };

            Assert.IsFalse(CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                float.NaN, 1f, 2f, 3f, CharacterBodyConflictRules.HeroBodyRadius, bodies, out float rx1, out float rz1));
            Assert.IsTrue(IsFinite(rx1) && IsFinite(rz1));
            Assert.AreEqual(0f, rx1, 1e-6f);
            Assert.AreEqual(0f, rz1, 1e-6f);

            Assert.IsFalse(CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                1f, float.PositiveInfinity, 2f, 3f, CharacterBodyConflictRules.HeroBodyRadius, bodies, out float rx2, out float rz2));
            Assert.IsTrue(IsFinite(rx2) && IsFinite(rz2));
            Assert.AreEqual(0f, rx2, 1e-6f);
            Assert.AreEqual(0f, rz2, 1e-6f);

            Assert.IsTrue(CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -1f, 0.5f, float.NaN, 0f, CharacterBodyConflictRules.HeroBodyRadius, bodies, out float rx3, out float rz3));
            Assert.AreEqual(-1f, rx3, 1e-6f);
            Assert.AreEqual(0.5f, rz3, 1e-6f);

            Assert.IsTrue(CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -1f, 0.5f, 0f, float.NegativeInfinity, CharacterBodyConflictRules.HeroBodyRadius, bodies, out float rx4, out float rz4));
            Assert.AreEqual(-1f, rx4, 1e-6f);
            Assert.AreEqual(0.5f, rz4, 1e-6f);

            Assert.IsTrue(CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -1f, 0.5f, 0f, 0.5f, float.NaN, bodies, out float rx5, out float rz5));
            Assert.AreEqual(-1f, rx5, 1e-6f);
            Assert.AreEqual(0.5f, rz5, 1e-6f);

            float combined = CharacterBodyConflictRules.HeroBodyRadius + CharacterBodyConflictRules.ArmoredCompanionBodyRadius;
            Assert.IsTrue(CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -1.1f, 0f, -0.5f, 0f, CharacterBodyConflictRules.HeroBodyRadius, bodies, out float rx6, out float rz6));
            Assert.IsTrue(IsFinite(rx6) && IsFinite(rz6), "Corpos corrompidos com NaN/Infinity não devem contaminar o resultado.");
            float dist6 = (float)Math.Sqrt(rx6 * rx6 + rz6 * rz6);
            Assert.GreaterOrEqual(dist6, combined - 1e-4f, "Corpo saudável ainda deve impedir penetração mesmo com entradas corrompidas na lista.");
        }

        [Test]
        public void ResolveMoveWithCircularSlide_HeadOnApproach_SlidesWithDeterministicShoulderBias()
        {
            float heroR = CharacterBodyConflictRules.HeroBodyRadius;
            float valR = CharacterBodyConflictRules.ArmoredCompanionBodyRadius;
            float combined = heroR + valR;

            var bodies = new List<SolidBodyCircle>
            {
                new SolidBodyCircle(0f, 0f, valR, movable: true)
            };

            // Abordagem frontal exata deve acionar viés lateral determinístico em vez de travar na linha central.
            bool touched1 = CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -1.2f, 0f, -0.6f, 0f, heroR, bodies, out float rx1, out float rz1);
            bool touched2 = CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -1.2f, 0f, -0.6f, 0f, heroR, bodies, out float rx2, out float rz2);

            Assert.IsTrue(touched1);
            Assert.IsTrue(touched2);
            Assert.AreEqual(rx1, rx2, 1e-6f, "Viés de ombro frontal deve ser determinístico.");
            Assert.AreEqual(rz1, rz2, 1e-6f, "Viés de ombro frontal deve ser determinístico.");
            Assert.Greater(Math.Abs(rz1), 0.05f, "Abordagem frontal deve deslizar lateralmente pelo ombro.");
            Assert.Greater(rx1, -1.2f, "Deslize frontal ainda deve avançar até a borda do corpo.");
            float dist1 = (float)Math.Sqrt(rx1 * rx1 + rz1 * rz1);
            Assert.GreaterOrEqual(dist1, combined - 1e-4f, "Deslize frontal não pode penetrar o corpo.");

            // Leve inclinação no eixo Z deve preservar o sinal tangencial positivo em vez de inverter lado.
            bool touchedOffset = CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -1.2f, 0f, -0.6f, 0.02f, heroR, bodies, out float rxOffset, out float rzOffset);
            Assert.IsTrue(touchedOffset);
            Assert.Greater(rzOffset, 0.05f, "Deslize deve respeitar o lado da componente tangencial inicial.");
            float distOffset = (float)Math.Sqrt(rxOffset * rxOffset + rzOffset * rzOffset);
            Assert.GreaterOrEqual(distOffset, combined - 1e-4f);
        }

        [Test]
        public void SegmentPenetratesBody_BlocksTunnelingAndAllowsOutwardExit()
        {
            float heroR = CharacterBodyConflictRules.HeroBodyRadius;
            var body = new SolidBodyCircle(0f, 0f, CharacterBodyConflictRules.DefaultEnemyBodyRadius, movable: true);

            // Passo longo/dash cujas pontas estão fora, mas cujo segmento atravessa o corpo.
            Assert.IsFalse(
                CharacterBodyConflictRules.StepPenetratesBody(-2f, 0f, 2f, 0f, body.X, body.Z, heroR + body.Radius));
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-2f, 0f, 2f, 0f, body, heroR),
                "Teste varrido deve bloquear tunelamento pelo centro do corpo.");

            // Passagem rasante dentro do raio combinado + margem também é bloqueada.
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-2f, 0.70f, 2f, 0.70f, body, heroR),
                "Segmento que invade o raio combinado deve ser bloqueado.");

            // Passagem completamente fora do raio combinado + margem é permitida.
            Assert.IsFalse(
                CharacterBodyConflictRules.SegmentPenetratesBody(-2f, 0.95f, 2f, 0.95f, body, heroR),
                "Segmento totalmente fora do raio combinado deve ser permitido.");

            // Já sobreposto: sair para fora é sempre livre.
            Assert.IsFalse(
                CharacterBodyConflictRules.SegmentPenetratesBody(-0.4f, 0f, -0.8f, 0f, body, heroR),
                "Sair de sobreposição para fora não pode travar o ator.");

            // Já sobreposto: afundar ou atravessar o centro rumo ao lado oposto é bloqueado.
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-0.4f, 0f, -0.1f, 0f, body, heroR),
                "Afundar mais dentro do corpo deve ser bloqueado.");
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(-0.4f, 0f, 0.8f, 0f, body, heroR),
                "Cruzar o centro do corpo mesmo terminando mais longe deve ser bloqueado.");

            // Entradas não finitas falham fechadas (bloqueiam tunelamento).
            Assert.IsTrue(
                CharacterBodyConflictRules.SegmentPenetratesBody(float.NaN, 0f, 1f, 0f, body, heroR));
        }

        [Test]
        public void TryPickClearDisplacement_RespectsPreferredSideOrder()
        {
            // Bloqueia apenas a frente (+X, |Z| < 0.35), deixando tanto +35° quanto -35° livres.
            bool CanStandBothSides(float x, float z) => !(x > 0.3f && Math.Abs(z) < 0.35f);
            float expectedCos35 = (float)Math.Cos(35.0 * Math.PI / 180.0);

            bool okPos = CharacterBodyConflictRules.TryPickClearDisplacement(
                0f, 0f, 1f, 0f, CanStandBothSides, out float posX, out float posZ, preferredSide: 1);
            bool okNeg = CharacterBodyConflictRules.TryPickClearDisplacement(
                0f, 0f, 1f, 0f, CanStandBothSides, out float negX, out float negZ, preferredSide: -1);

            Assert.IsTrue(okPos);
            Assert.IsTrue(okNeg);
            Assert.AreEqual(expectedCos35, posX, 1e-3f);
            Assert.AreEqual(expectedCos35, negX, 1e-3f);
            Assert.Greater(posZ, 0.5f, "preferredSide = 1 deve testar ângulos positivos antes dos negativos.");
            Assert.Less(negZ, -0.5f, "preferredSide = -1 deve testar ângulos negativos antes dos positivos.");
            Assert.AreEqual(posZ, -negZ, 1e-5f, "Os desvios simétricos +35° e -35° devem ter mesma magnitude.");

            // Se o lado preferido estiver bloqueado, ainda deve encontrar o lado oposto.
            bool CanStandOnlyNegative(float x, float z) => !(x > 0.3f && z > -0.35f);
            bool okFallback = CharacterBodyConflictRules.TryPickClearDisplacement(
                0f, 0f, 1f, 0f, CanStandOnlyNegative, out float fbX, out float fbZ, preferredSide: 1);
            Assert.IsTrue(okFallback);
            Assert.AreEqual(expectedCos35, fbX, 1e-3f);
            Assert.Less(fbZ, -0.5f, "Quando o lado preferido estiver bloqueado, deve recuar para o ângulo negativo livre.");
        }

        [Test]
        public void ResolveMoveWithCircularSlide_PostClamp_ReprojectsOutOfBody()
        {
            float heroR = CharacterBodyConflictRules.HeroBodyRadius;
            float valR = CharacterBodyConflictRules.ArmoredCompanionBodyRadius;
            float combined = heroR + valR; // 0.94m

            // Dois corpos em (0, 0) e (0, 1) deixam o vão estreito bloqueado; ao projetar (0, 0.5),
            // o deslocamento supera maxAllowed (1.08m) e o clamp linear recuaria para dentro de ambos os corpos.
            var bodies = new List<SolidBodyCircle>
            {
                new SolidBodyCircle(0f, 0f, valR, movable: true),
                new SolidBodyCircle(0f, 1f, valR, movable: true)
            };

            bool touched = CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                -1f, 0.5f,
                0f, 0.5f,
                heroR,
                bodies,
                out float rx, out float rz);

            Assert.IsTrue(touched);
            Assert.IsTrue(IsFinite(rx) && IsFinite(rz));

            float distBody0 = (float)Math.Sqrt(rx * rx + rz * rz);
            float distBody1 = (float)Math.Sqrt(rx * rx + (rz - 1f) * (rz - 1f));
            Assert.GreaterOrEqual(distBody0, combined - 1e-4f, "Reprojeção pós-clamp não pode deixar o ator dentro do corpo 0.");
            Assert.GreaterOrEqual(distBody1, combined - 1e-4f, "Reprojeção pós-clamp não pode deixar o ator dentro do corpo 1.");

            float stepFromStart = (float)Math.Sqrt((rx + 1f) * (rx + 1f) + (rz - 0.5f) * (rz - 0.5f));
            Assert.LessOrEqual(stepFromStart, 1.08f * 1.15f + 1e-4f, "Deslocamento reprojetado deve respeitar o limite pós-clamp.");
        }
    }
}
