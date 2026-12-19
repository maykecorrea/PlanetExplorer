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
    }
}
