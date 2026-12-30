using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes unitarios puros (Core) de <see cref="SpaceCosmicMineRules"/> e da estimativa
    /// de recarga em sobrecarga de <see cref="MothershipCombatState.GetCooldownRemaining"/>.
    /// </summary>
    public sealed class SpaceCosmicMineRulesTests
    {
        [Test]
        public void ShouldMineProximityDetonate_RespectsArmDelayTriggerAndSafeRadius()
        {
            float armDelay = SpaceCosmicMineRules.ArmDelay;
            float trig = SpaceCosmicMineRules.TriggerRadius;
            float safe = SpaceCosmicMineRules.PlayerSafeRadius;

            Assert.Greater(armDelay, 0f);
            Assert.AreEqual(0.55f, armDelay, 0.0001f);

            // Antes do atraso de armamento, permanece desarmada e nao detona.
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(false, 4f, safe + 10f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(0.54f >= armDelay, 4f, safe + 10f));

            // 5 casos de contrato equivalentes ao teste de fisica espacial.
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 4f, 5.2f),
                "Mina recem-ejetada junto a popa nao pode detonar com inimigo perto.");
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 4f, safe - 0.01f),
                "Dentro do raio de seguranca da Nave-Mae nao pode detonar.");
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(false, 4f, safe + 10f),
                "Mina desarmada nao pode detonar mesmo com inimigo perto e nave distante.");
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, trig + 0.5f, safe + 10f),
                "Inimigo fora do raio de gatilho nao pode acionar detonacao.");
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 4f, safe),
                "Mina armada com inimigo no alcance e nave exatamente no raio seguro deve detonar.");

            // Fronteiras exatas do gatilho e armamento.
            float elapsed = armDelay;
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonate(elapsed >= armDelay, trig, safe));

            // Blindagem contra NaN, infinito e distancias negativas.
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, float.NaN, safe + 10f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, float.PositiveInfinity, safe + 10f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, float.NegativeInfinity, safe + 10f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, -1f, safe + 10f));

            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 4f, float.NaN));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 4f, float.PositiveInfinity));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 4f, float.NegativeInfinity));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 4f, -0.01f));
        }

        [Test]
        public void ComputeMineBlastVisualRadius_NeverEngulfsShipAndHandlesInvalidValues()
        {
            for (float d = 6f; d <= 80f; d += 0.5f)
            {
                float r = SpaceCosmicMineRules.ComputeMineBlastVisualRadius(d);
                Assert.IsFalse(float.IsNaN(r) || float.IsInfinity(r), $"Raio visual invalido para d={d:0.0}.");
                Assert.GreaterOrEqual(r, SpaceCosmicMineRules.VisualMinRadius,
                    $"Raio visual abaixo do minimo para d={d:0.0}.");
                Assert.LessOrEqual(r, SpaceCosmicMineRules.VisualMaxRadius,
                    $"Raio visual acima do maximo para d={d:0.0}.");
                Assert.Less(r * SpaceCosmicMineRules.VisualOuterShellFactor, d,
                    $"Casca externa da explosao a {d:0.0} m nao pode envolver a Nave-Mae (raio {r:0.0}).");
            }

            Assert.AreEqual(SpaceCosmicMineRules.VisualMaxRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadius(500f), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMinRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadius(0f), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMinRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadius(-5f), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMinRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadius(float.NaN), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMinRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadius(float.NegativeInfinity), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMaxRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadius(float.PositiveInfinity), 0.001f);
        }

        [Test]
        public void ComputeEdgeDistance_AccountsForLargeMonsterAndCapitalHitRadii()
        {
            float safe = SpaceCosmicMineRules.PlayerSafeRadius;

            // Monstro espacial grande (raio 46m) com centro a 60m -> borda a 14m <= 22m (detona!).
            float monsterEdge = SpaceCosmicMineRules.ComputeEdgeDistance(60f, 46f);
            Assert.AreEqual(14f, monsterEdge, 0.001f);
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, monsterEdge, safe + 10f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 60f, safe + 10f),
                "Sem descontar HitRadius, monstro a 60m falharia o gatilho de 22m.");

            // Nave capital (raio 22m) com centro a 40m -> borda a 18m <= 22m (detona!).
            float capitalEdge = SpaceCosmicMineRules.ComputeEdgeDistance(40f, 22f);
            Assert.AreEqual(18f, capitalEdge, 0.001f);
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, capitalEdge, safe + 10f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 40f, safe + 10f),
                "Sem descontar raio da nave capital, 40m falharia o gatilho de 22m.");

            // Sobreposicao interna satura em zero.
            Assert.AreEqual(0f, SpaceCosmicMineRules.ComputeEdgeDistance(10f, 46f), 0.001f);

            // Raio zero, negativo e entradas invalidas.
            Assert.AreEqual(25f, SpaceCosmicMineRules.ComputeEdgeDistance(25f, 0f), 0.001f);
            Assert.AreEqual(25f, SpaceCosmicMineRules.ComputeEdgeDistance(25f, -12f), 0.001f);
            Assert.AreEqual(0f, SpaceCosmicMineRules.ComputeEdgeDistance(-5f, 0f), 0.001f);
            Assert.AreEqual(25f, SpaceCosmicMineRules.ComputeEdgeDistance(25f, float.NaN), 0.001f);
            Assert.AreEqual(25f, SpaceCosmicMineRules.ComputeEdgeDistance(25f, float.NegativeInfinity), 0.001f);
            Assert.AreEqual(25f, SpaceCosmicMineRules.ComputeEdgeDistance(25f, float.PositiveInfinity), 0.001f);

            Assert.IsTrue(float.IsPositiveInfinity(SpaceCosmicMineRules.ComputeEdgeDistance(float.NaN, 10f)));
            Assert.IsTrue(float.IsPositiveInfinity(SpaceCosmicMineRules.ComputeEdgeDistance(float.PositiveInfinity, 10f)));
            Assert.IsTrue(float.IsPositiveInfinity(SpaceCosmicMineRules.ComputeEdgeDistance(float.NegativeInfinity, 10f)));
        }

        [Test]
        public void EvaluateMineDamageFalloff_ScalesLinearlyWithCritCore()
        {
            float blastR = SpaceCosmicMineRules.BlastRadius;
            float minFalloff = SpaceCosmicMineRules.MinDamageFalloff;

            float f0 = SpaceCosmicMineRules.EvaluateMineDamageFalloff(0f, blastR, out bool crit0);
            Assert.AreEqual(1.0f, f0, 0.0001f);
            Assert.IsTrue(crit0);

            float fCritBorder = SpaceCosmicMineRules.EvaluateMineDamageFalloff(0.48f * blastR, blastR, out bool critBorder);
            Assert.AreEqual(1f + (minFalloff - 1f) * 0.48f, fCritBorder, 0.0001f);
            Assert.IsTrue(critBorder);

            float fNoCrit = SpaceCosmicMineRules.EvaluateMineDamageFalloff(0.50f * blastR, blastR, out bool critAfter);
            Assert.AreEqual(1f + (minFalloff - 1f) * 0.50f, fNoCrit, 0.0001f);
            Assert.IsFalse(critAfter);

            float fEdge = SpaceCosmicMineRules.EvaluateMineDamageFalloff(blastR, blastR, out bool critEdge);
            Assert.AreEqual(minFalloff, fEdge, 0.0001f);
            Assert.IsFalse(critEdge);

            float fBeyond = SpaceCosmicMineRules.EvaluateMineDamageFalloff(blastR * 1.5f, blastR, out bool critBeyond);
            Assert.AreEqual(minFalloff, fBeyond, 0.0001f);
            Assert.IsFalse(critBeyond);

            // Valores extremos/invalidos nao geram NaN ou infinito.
            float fNeg = SpaceCosmicMineRules.EvaluateMineDamageFalloff(-10f, blastR, out bool critNeg);
            Assert.AreEqual(1.0f, fNeg, 0.0001f);
            Assert.IsTrue(critNeg);

            float fNan = SpaceCosmicMineRules.EvaluateMineDamageFalloff(float.NaN, blastR, out bool critNan);
            Assert.AreEqual(minFalloff, fNan, 0.0001f);
            Assert.IsFalse(critNan);

            float fBadRadius = SpaceCosmicMineRules.EvaluateMineDamageFalloff(0f, 0f, out bool critBadRadius);
            Assert.AreEqual(1.0f, fBadRadius, 0.0001f);
            Assert.IsTrue(critBadRadius);

            float fNanRadius = SpaceCosmicMineRules.EvaluateMineDamageFalloff(blastR, float.NaN, out bool critNanRadius);
            Assert.AreEqual(minFalloff, fNanRadius, 0.0001f);
            Assert.IsFalse(critNanRadius);
        }

        [Test]
        public void ComputeSafeRepulsionSpeed_PushesOutwardInsideSafeRadiusOnly()
        {
            float outer = SpaceCosmicMineRules.PlayerSafeRadius + 2f;
            Assert.AreEqual(18f, outer, 0.001f);

            // Fora ou exatamente na borda da zona de repulsao: velocidade 0.
            Assert.AreEqual(0f, SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(outer), 0.0001f);
            Assert.AreEqual(0f, SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(outer + 0.01f), 0.0001f);
            Assert.AreEqual(0f, SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(45f), 0.0001f);
            Assert.AreEqual(0f, SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(float.PositiveInfinity), 0.0001f);
            Assert.AreEqual(0f, SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(float.NaN), 0.0001f);

            // Dentro da zona segura: rampa positiva e estritamente crescente conforme d -> 0.
            float[] samples = { 17.5f, 15f, 12f, 9f, 6f, 3f, 0f };
            float prev = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float speed = SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(samples[i]);
                Assert.IsFalse(float.IsNaN(speed) || float.IsInfinity(speed));
                Assert.Greater(speed, prev,
                    $"Velocidade de repulsao deve crescer ao aproximar do casco (d={samples[i]:0.0}).");
                prev = speed;
            }

            Assert.AreEqual(14f, SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(0f), 0.001f);
            Assert.AreEqual(14f, SpaceCosmicMineRules.ComputeSafeRepulsionSpeed(-4f), 0.001f);
        }

        [Test]
        public void MothershipLoadout_OverloadCooldownReflectsRechargeMultiplier()
        {
            var baseStats = MothershipLoadoutSystem.ComputeStats(null);
            var gearedLoadout = new MothershipLoadoutState
            {
                WeaponItemId = "ship_wpn_nova_plasma_cannon",
                RegenAiItemId = "ship_ai_sovereign_singularity"
            };
            var gearedStats = MothershipLoadoutSystem.ComputeStats(gearedLoadout);

            float baseMult = SpaceWeaponChargeBank.ComputeRechargeMultiplier(baseStats, false);
            float gearMult = SpaceWeaponChargeBank.ComputeRechargeMultiplier(gearedStats, false);
            float gearPulseMult = SpaceWeaponChargeBank.ComputeRechargeMultiplier(gearedStats, true);
            Assert.AreEqual(1.0f, baseMult, 0.0001f);
            Assert.Greater(gearMult, baseMult, "Equipamento de IA/energia deve elevar o multiplicador de recarga.");
            Assert.AreEqual(gearMult * SpaceWeaponChargeBank.RegenAiRechargeMultiplier, gearPulseMult, 0.0001f);

            var baseCombat = TriggerMineOverload(baseStats);
            float baseCd = baseCombat.GetCooldownRemaining(MothershipSkillId.CosmicMine);
            float expectedBaseCd = 100f / SpaceWeaponChargeBank.MineOverloadRechargePerSec;
            Assert.AreEqual(expectedBaseCd, baseCd, 0.05f);

            var gearedCombat = TriggerMineOverload(gearedStats);
            float gearedCd = gearedCombat.GetCooldownRemaining(MothershipSkillId.CosmicMine);
            float expectedGearedCd = 100f / (SpaceWeaponChargeBank.MineOverloadRechargePerSec * gearMult);
            Assert.AreEqual(expectedGearedCd, gearedCd, 0.05f);
            Assert.Less(gearedCd, baseCd,
                "Cooldown exibido em sobrecarga deve refletir bonus de recarga de equipamentos.");

            // Pulso IA Regenerativa [5] deve acelerar o cooldown restante em 1,65x imediatamente.
            Assert.IsTrue(gearedCombat.TryConsumeSkill(MothershipSkillId.RegenAiPulse, gearedStats, out _));
            float pulsedCd = gearedCombat.GetCooldownRemaining(MothershipSkillId.CosmicMine);
            float expectedPulsedCd = 100f / (SpaceWeaponChargeBank.MineOverloadRechargePerSec * gearPulseMult);
            Assert.AreEqual(expectedPulsedCd, pulsedCd, 0.05f);
            Assert.Less(pulsedCd, gearedCd / 1.5f,
                "Cooldown em sobrecarga com Pulso IA ativo deve cair conforme multiplicador 1,65x.");

            // Apos 2s de resfriamento com pulso ativo, a estimativa segue (100 - ChargePercent) / taxa efetiva.
            gearedCombat.Tick(2.0f, gearedStats);
            float pctAfter = gearedCombat.WeaponCharges.Mines.ChargePercent;
            Assert.Greater(pctAfter, 0f);
            Assert.IsTrue(gearedCombat.WeaponCharges.Mines.IsOverloaded);
            float remAfter = gearedCombat.GetCooldownRemaining(MothershipSkillId.CosmicMine);
            float expectedAfter = (100f - pctAfter) / (SpaceWeaponChargeBank.MineOverloadRechargePerSec * gearPulseMult);
            Assert.AreEqual(expectedAfter, remAfter, 0.05f);
        }

        [Test]
        public void EjectSpeed_Is48AndClearsPlayerSafeRadiusByArmDelay()
        {
            Assert.AreEqual(48f, SpaceCosmicMineRules.EjectSpeed, 0.0001f);
            Assert.AreEqual(16f, SpaceCosmicMineRules.PlayerSafeRadius, 0.0001f);
            Assert.AreEqual(0.55f, SpaceCosmicMineRules.ArmDelay, 0.0001f);

            // Simulate TickCosmicMinesAndExplosions damping (velDamp = 1 - exp(-1.25 * dt)) at 60 Hz from 0 m.
            const float dampingRate = 1.25f;
            const int steps = 33;
            float dt = SpaceCosmicMineRules.ArmDelay / steps;
            float velDamp = 1f - (float)System.Math.Exp(-dampingRate * dt);
            float vel = SpaceCosmicMineRules.EjectSpeed;
            float distFromOrigin = 0f;
            for (int i = 0; i < steps; i++)
            {
                vel += (0f - vel) * velDamp;
                distFromOrigin += vel * dt;
            }

            Assert.Greater(distFromOrigin, SpaceCosmicMineRules.PlayerSafeRadius,
                "EjectSpeed=48 m/s com amortecimento 1.25/s deve ultrapassar PlayerSafeRadius (16 m) ate 0.55 s.");

            // Confere tambem a integral continua exata v0/k * (1 - exp(-k * t)).
            float continuousDist = (SpaceCosmicMineRules.EjectSpeed / dampingRate) *
                                   (1f - (float)System.Math.Exp(-dampingRate * SpaceCosmicMineRules.ArmDelay));
            Assert.Greater(continuousDist, SpaceCosmicMineRules.PlayerSafeRadius);
        }

        [Test]
        public void ShouldMineProximityDetonateLive_RespectsLiveRadiusAndOwnerClearance()
        {
            float trig = SpaceCosmicMineRules.LiveTriggerRadius;
            Assert.AreEqual(36f, trig, 0.0001f);

            // Desarmada nunca detona.
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(false, 4f, 25f));

            // Armada: respeita LiveTriggerRadius = 36 m e folga padrao de 9.5 m da Nave-Mae.
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, trig, 9.5f));
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, 12f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, trig + 0.01f, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, 9.49f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, 5.2f));

            // Folga customizada valida, negativa (clamp 0) e invalida (fallback 9.5 m).
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, 15.99f, minOwnerClearance: 16f));
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, 16f, minOwnerClearance: 16f));
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, 0f, minOwnerClearance: -5f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, 9.49f, minOwnerClearance: float.NaN));
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, 9.5f, minOwnerClearance: float.PositiveInfinity));

            // Blindagem contra NaN, infinito e distancias negativas.
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, float.NaN, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, float.PositiveInfinity, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, float.NegativeInfinity, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, -0.01f, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, float.NaN));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, float.PositiveInfinity));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, float.NegativeInfinity));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonateLive(true, 10f, -0.01f));
        }

        [Test]
        public void ShouldMineMagneticLatch_RespectsMagneticRadiusAndHullClearance()
        {
            float mag = SpaceCosmicMineRules.MagneticTriggerRadius;
            Assert.AreEqual(60f, mag, 0.0001f);

            // Desarmada nao atraca magneticamente.
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(false, 10f, 25f));

            // Invariante anti-deadlock: atracao magnetica nao pode travar dentro da folga minima de detonacao ao vivo.
            Assert.GreaterOrEqual(
                SpaceCosmicMineRules.MagneticOwnerClearance,
                SpaceCosmicMineRules.DefaultLiveOwnerClearance,
                "MagneticOwnerClearance deve ser >= DefaultLiveOwnerClearance para eliminar zona morta.");

            // Armada: permite atracao dentro de 60 m mesmo abaixo de PlayerSafeRadius (16 m), desde que >= 9.5 m.
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, mag, 9.5f));
            Assert.IsTrue(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, 45f, 12f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, mag + 0.01f, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, 20f, 9.49f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, 20f, 5.2f));

            // Blindagem contra NaN, infinito e distancias negativas.
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, float.NaN, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, float.PositiveInfinity, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, float.NegativeInfinity, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, -1f, 25f));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, 20f, float.NaN));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, 20f, float.PositiveInfinity));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, 20f, float.NegativeInfinity));
            Assert.IsFalse(SpaceCosmicMineRules.ShouldMineMagneticLatch(true, 20f, -0.01f));
        }

        [Test]
        public void ComputeMineBlastVisualRadiusLive_StaysBoundedAndClearsShipHull()
        {
            const float liveClearance = 2.0f;
            const float liveOuterShellFactor = 1.15f;

            for (float d = 6f; d <= 80f; d += 0.5f)
            {
                float r = SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(d);
                Assert.IsFalse(float.IsNaN(r) || float.IsInfinity(r), $"Raio visual live invalido para d={d:0.0}.");
                Assert.GreaterOrEqual(r, SpaceCosmicMineRules.VisualMinRadius,
                    $"Raio visual live abaixo do minimo para d={d:0.0}.");
                Assert.LessOrEqual(r, SpaceCosmicMineRules.VisualMaxRadius,
                    $"Raio visual live acima do maximo para d={d:0.0}.");

                if (r > SpaceCosmicMineRules.VisualMinRadius)
                {
                    float maxSafe = (d - liveClearance) / liveOuterShellFactor;
                    Assert.Less(r, maxSafe,
                        $"Raio visual live a {d:0.0} m deve ficar abaixo de (d - 2.0) / 1.15.");
                }
            }

            // Atinge >= 11.5 m a partir de ~15.24 m e supera a curva legada em media distancia.
            Assert.GreaterOrEqual(SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(15.25f), 11.5f);
            Assert.Greater(
                SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(20f),
                SpaceCosmicMineRules.ComputeMineBlastVisualRadius(20f));

            Assert.AreEqual(SpaceCosmicMineRules.VisualMaxRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(500f), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMinRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(0f), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMinRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(-5f), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMinRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(float.NaN), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMinRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(float.NegativeInfinity), 0.001f);
            Assert.AreEqual(SpaceCosmicMineRules.VisualMaxRadius,
                SpaceCosmicMineRules.ComputeMineBlastVisualRadiusLive(float.PositiveInfinity), 0.001f);
        }

        [Test]
        public void CritDamageMultiplier_Is145AndAppliesToCoreCritOnly()
        {
            Assert.AreEqual(1.45f, SpaceCosmicMineRules.CritDamageMultiplier, 0.0001f);

            const float baseDamage = 100f;
            float coreFalloff = SpaceCosmicMineRules.EvaluateMineDamageFalloff(0f, SpaceCosmicMineRules.BlastRadius, out bool coreCrit);
            Assert.IsTrue(coreCrit);
            float coreFinal = baseDamage * coreFalloff * (coreCrit ? SpaceCosmicMineRules.CritDamageMultiplier : 1f);
            Assert.AreEqual(145f, coreFinal, 0.001f);

            float edgeFalloff = SpaceCosmicMineRules.EvaluateMineDamageFalloff(
                SpaceCosmicMineRules.BlastRadius, SpaceCosmicMineRules.BlastRadius, out bool edgeCrit);
            Assert.IsFalse(edgeCrit);
            float edgeFinal = baseDamage * edgeFalloff * (edgeCrit ? SpaceCosmicMineRules.CritDamageMultiplier : 1f);
            Assert.AreEqual(baseDamage * SpaceCosmicMineRules.MinDamageFalloff, edgeFinal, 0.001f);
        }

        private static MothershipCombatState TriggerMineOverload(MothershipComputedStats stats)
        {
            var combat = new MothershipCombatState();
            combat.SyncCaps(stats, refillAll: true);
            for (int i = 0; i < SpaceWeaponChargeBank.MineMaxConsecutiveShots; i++)
            {
                bool fired = combat.TryConsumeSkill(MothershipSkillId.CosmicMine, stats, out _);
                Assert.IsTrue(fired, $"Mina #{i + 1} deveria disparar.");
                if (i < SpaceWeaponChargeBank.MineMaxConsecutiveShots - 1)
                    combat.Tick(SpaceWeaponChargeBank.MineFireCadenceSeconds + 0.02f, stats);
            }
            Assert.IsTrue(combat.WeaponCharges.Mines.IsOverloaded, "7a mina deveria acionar sobrecarga.");
            return combat;
        }
    }
}
