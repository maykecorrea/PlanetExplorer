using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o sistema de Carga Percentual (0% -> 100%) e Sobrecarga Térmica das armas da Nave-Mãe:
    /// - [1] LASER: disparo direto contínuo — 10,0s seguidos sem itens; recarga normal 12,5%/s se parar > 0%;
    ///   forçar até 0% aciona SOBRECARGA com aviso + recarga lenta (5,5%/s até 100%).
    /// - [2] MÍSSEIS: 5 mísseis seguidos (20% cada) · recarga normal exata 10,0%/s;
    ///   forçar o 5º até 0% aciona SOBRECARGA com aviso + recarga lenta (5,0%/s até 100%).
    /// - [7] MINA CÓSMICA: 7 minas seguidas (~14,29% cada) · recarga normal 8,0%/s;
    ///   forçar a 7ª até 0% aciona SOBRECARGA com aviso + recarga lenta (4,0%/s até 100%).
    /// - Sinergia de equipamentos (autonomia maior no Laser) e Pulso IA Regenerativa [5] (1,65× recarga).
    /// </summary>
    public sealed class SpaceWeaponChargeAndOverloadTests
    {
        [Test]
        public void Laser_ZeroGear_Continuous10Seconds_NormalRechargeEarlyStop_SlowOverloadAtZero()
        {
            var baseStats = MothershipLoadoutSystem.ComputeStats(null);
            var combat = new MothershipCombatState();
            combat.SyncCaps(baseStats, refillAll: true);

            // Sem itens: drenagem contínua exata de 10,0%/s (10,0s seguidos)
            Assert.AreEqual(10.0f, SpaceWeaponChargeBank.ComputeLaserDrainPerSec(baseStats), 0.001f);
            Assert.IsTrue(combat.TryBeginContinuousLaser(out _));

            // Segura o dedo por 9,5s -> sobra ~5%, SEM sobrecarga
            for (int i = 0; i < 95; i++)
            {
                bool ok = combat.TickContinuousLaser(0.10f, baseStats, out bool ov, out _);
                Assert.IsTrue(ok, $"Laser deve sustentar disparo contínuo em {(i + 1) * 0.1f:0.0}s.");
                Assert.IsFalse(ov, "Não deve sobrecarregar antes de 0%.");
                combat.Tick(0.10f, baseStats);
            }
            Assert.AreEqual(5.0f, combat.WeaponCharges.Laser.ChargePercent, 0.2f);
            Assert.IsFalse(combat.WeaponCharges.Laser.IsOverloaded);

            // Solta o dedo antes de 0% -> recarrega em velocidade NORMAL (12,5%/s após 0,30s) e continua pronto
            combat.WeaponCharges.SetLaserFiringState(false);
            combat.Tick(0.30f, baseStats); // pausa pós-disparo
            combat.Tick(2.00f, baseStats); // +25,0%
            Assert.AreEqual(30.0f, combat.WeaponCharges.Laser.ChargePercent, 0.25f,
                "Parar antes de 0% deve recarregar o Laser em velocidade normal (12,5%/s).");
            Assert.IsTrue(combat.TryBeginContinuousLaser(out _), "Laser sem sobrecarga deve voltar a disparar imediatamente.");

            // Agora volta a 100% e força o dedo até o fim (10,0s seguidos -> 0% SOBRECARGA!)
            combat.SyncCaps(baseStats, refillAll: true);
            Assert.IsTrue(combat.TryBeginContinuousLaser(out _));
            for (int i = 0; i < 99; i++)
            {
                bool ok = combat.TickContinuousLaser(0.10f, baseStats, out bool ov, out _);
                Assert.IsTrue(ok, $"Laser deve aguentar até 9,9s sem item nenhum (passo {i + 1}).");
                Assert.IsFalse(ov);
                combat.Tick(0.10f, baseStats);
            }
            Assert.AreEqual(1.0f, combat.WeaponCharges.Laser.ChargePercent, 0.15f);

            // Passa de 10,0s -> bate em 0% e dispara SOBRECARGA com aviso claro!
            bool stillFiring = combat.TickContinuousLaser(0.15f, baseStats, out bool hitOverload, out string overloadMsg);
            Assert.IsFalse(stillFiring, "Ao chegar em 0%, o Laser deve cortar o feixe.");
            Assert.IsTrue(hitOverload, "Forçar o Laser até 0% deve acionar SOBRECARGA.");
            Assert.IsTrue(combat.WeaponCharges.Laser.IsOverloaded);
            Assert.AreEqual(0f, combat.WeaponCharges.Laser.ChargePercent, 0.001f);
            Assert.IsTrue(overloadMsg.ToUpperInvariant().Contains("SOBRECARGA") || overloadMsg.ToUpperInvariant().Contains("OVERLOAD"),
                $"Aviso de sobrecarga precisa mencionar SOBRECARGA/OVERLOAD. Recebido: '{overloadMsg}'");

            // Enquanto em sobrecarga, não permite disparar e recarrega MAIS LENTO (5,5%/s vs 12,5%/s)
            Assert.IsFalse(combat.TryBeginContinuousLaser(out string lockedMsg));
            Assert.IsFalse(string.IsNullOrEmpty(lockedMsg));

            combat.Tick(4.0f, baseStats);
            Assert.AreEqual(22.0f, combat.WeaponCharges.Laser.ChargePercent, 0.3f,
                "Laser em sobrecarga deve recarregar mais lento (5,5%/s -> 22% em 4s).");
            Assert.IsTrue(combat.WeaponCharges.Laser.IsOverloaded, "Trava de sobrecarga permanece até resfriar a 100%.");

            // Conclui resfriamento até 100% -> destrava!
            combat.Tick(15.0f, baseStats);
            Assert.AreEqual(100.0f, combat.WeaponCharges.Laser.ChargePercent, 0.01f);
            Assert.IsFalse(combat.WeaponCharges.Laser.IsOverloaded);
            Assert.IsTrue(combat.TryBeginContinuousLaser(out _));
        }

        [Test]
        public void Missiles_5ShotsAt20Percent_Exact10PercentPerSecNormalRecharge_SlowOverloadOn5thShot()
        {
            var baseStats = MothershipLoadoutSystem.ComputeStats(null);
            var combat = new MothershipCombatState();
            combat.SyncCaps(baseStats, refillAll: true);

            Assert.AreEqual(5, combat.WeaponCharges.Missiles.ReadyShots);

            // Dispara 4 mísseis seguidos (20% cada -> sobra 20%, SEM sobrecarga)
            for (int m = 1; m <= 4; m++)
            {
                Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.MissileSalvo, baseStats, out _), $"Míssil #{m} deve disparar.");
                Assert.AreEqual(100f - m * 20f, combat.WeaponCharges.Missiles.ChargePercent, 0.05f);
                Assert.IsFalse(combat.WeaponCharges.Missiles.IsOverloaded, $"Míssil #{m} não deve sobrecarregar antes de 0%.");
                combat.Tick(SpaceWeaponChargeBank.MissileFireCadenceSeconds + 0.02f, baseStats);
            }
            Assert.AreEqual(20.0f, combat.WeaponCharges.Missiles.ChargePercent, 0.1f);
            Assert.AreEqual(1, combat.WeaponCharges.Missiles.ReadyShots);

            // Para no 4º míssil -> recarrega exatamente 10%/s (após pausa pós-disparo) => +20% em 2,0s = +1 míssil pronto!
            combat.Tick(0.45f, baseStats); // limpa pausa pós-disparo (já haviam passado 0,24s)
            float pctBefore = combat.WeaponCharges.Missiles.ChargePercent;
            combat.Tick(2.00f, baseStats);
            Assert.AreEqual(pctBefore + 20.0f, combat.WeaponCharges.Missiles.ChargePercent, 0.15f,
                "Recarga normal dos Mísseis sem itens deve ser exatamente 10%/s (+20% em 2,0s).");

            // Reinicia em 100% e dispara todos os 5 seguidos até 0% -> SOBRECARGA!
            combat.SyncCaps(baseStats, refillAll: true);
            string fifthMsg = "";
            for (int m = 1; m <= 5; m++)
            {
                Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.MissileSalvo, baseStats, out fifthMsg), $"Míssil #{m}/5 deve disparar.");
                if (m < 5)
                    combat.Tick(SpaceWeaponChargeBank.MissileFireCadenceSeconds + 0.02f, baseStats);
            }

            Assert.IsTrue(combat.WeaponCharges.Missiles.IsOverloaded, "Forçar o 5º míssil até 0% deve acionar SOBRECARGA.");
            Assert.AreEqual(0f, combat.WeaponCharges.Missiles.ChargePercent, 0.01f);
            Assert.IsTrue(fifthMsg.ToUpperInvariant().Contains("SOBRECARGA") || fifthMsg.ToUpperInvariant().Contains("OVERLOAD"),
                $"Aviso do 5º míssil deve informar SOBRECARGA. Recebido: '{fifthMsg}'");
            Assert.IsFalse(combat.TryConsumeSkill(MothershipSkillId.MissileSalvo, baseStats, out _),
                "Mísseis em sobrecarga não podem disparar.");

            // Recarga lenta em sobrecarga = 5,0%/s (metade da normal de 10%/s!) -> 20% em 4,0s
            combat.Tick(4.0f, baseStats);
            Assert.AreEqual(20.0f, combat.WeaponCharges.Missiles.ChargePercent, 0.25f,
                "Mísseis em sobrecarga devem recarregar mais devagar (5,0%/s).");
            Assert.IsTrue(combat.WeaponCharges.Missiles.IsOverloaded, "Mesmo com 20%, continua travado em sobrecarga até 100%.");
            Assert.IsFalse(combat.TryConsumeSkill(MothershipSkillId.MissileSalvo, baseStats, out _));

            // Completa 100% -> volta a 5/5 pronto!
            combat.Tick(16.5f, baseStats);
            Assert.AreEqual(100.0f, combat.WeaponCharges.Missiles.ChargePercent, 0.01f);
            Assert.IsFalse(combat.WeaponCharges.Missiles.IsOverloaded);
            Assert.AreEqual(5, combat.WeaponCharges.Missiles.ReadyShots);
        }

        [Test]
        public void Mines_7ConsecutiveDropsAt100Percent_SlowOverloadOn7thMine()
        {
            var baseStats = MothershipLoadoutSystem.ComputeStats(null);
            var combat = new MothershipCombatState();
            combat.SyncCaps(baseStats, refillAll: true);

            Assert.AreEqual(7, SpaceWeaponChargeBank.MineMaxConsecutiveShots);
            Assert.AreEqual(7, combat.WeaponCharges.Mines.ReadyShots);

            // Solta 6 minas seguidas -> sobra 1/7 (~14,29%), SEM sobrecarga
            for (int k = 1; k <= 6; k++)
            {
                Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.CosmicMine, baseStats, out _), $"Mina #{k}/7 deve soltar.");
                Assert.IsFalse(combat.WeaponCharges.Mines.IsOverloaded, $"Mina #{k}/7 não pode acionar sobrecarga antes de 0%.");
                combat.Tick(SpaceWeaponChargeBank.MineFireCadenceSeconds + 0.02f, baseStats);
            }
            Assert.AreEqual(1, combat.WeaponCharges.Mines.ReadyShots);
            Assert.AreEqual(100f / 7f, combat.WeaponCharges.Mines.ChargePercent, 0.2f);

            // Solta a 7ª mina -> atinge 0% e dispara SOBRECARGA com recarga lenta (4,0%/s vs 8,0%/s)
            Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.CosmicMine, baseStats, out string seventhMsg));
            Assert.IsTrue(combat.WeaponCharges.Mines.IsOverloaded, "7ª mina levando a 0% deve acionar SOBRECARGA.");
            Assert.AreEqual(0f, combat.WeaponCharges.Mines.ChargePercent, 0.01f);
            Assert.IsTrue(seventhMsg.ToUpperInvariant().Contains("SOBRECARGA") || seventhMsg.ToUpperInvariant().Contains("OVERLOAD"));

            combat.Tick(5.0f, baseStats);
            Assert.AreEqual(20.0f, combat.WeaponCharges.Mines.ChargePercent, 0.25f,
                "Minas em sobrecarga devem recarregar mais devagar (4,0%/s -> 20% em 5s).");
            Assert.IsTrue(combat.WeaponCharges.Mines.IsOverloaded);

            combat.Tick(20.5f, baseStats);
            Assert.AreEqual(100.0f, combat.WeaponCharges.Mines.ChargePercent, 0.01f);
            Assert.IsFalse(combat.WeaponCharges.Mines.IsOverloaded);
            Assert.AreEqual(7, combat.WeaponCharges.Mines.ReadyShots);
        }

        [Test]
        public void GearAndRegenAiPulse_ExtendLaserDurationAndAccelerateCooling()
        {
            var baseStats = MothershipLoadoutSystem.ComputeStats(null);
            var loadout = new MothershipLoadoutState
            {
                WeaponItemId = "ship_wpn_nova_plasma_cannon",
                RegenAiItemId = "ship_ai_sovereign_singularity"
            };
            var gearedStats = MothershipLoadoutSystem.ComputeStats(loadout);

            float baseDrain = SpaceWeaponChargeBank.ComputeLaserDrainPerSec(baseStats);
            float gearedDrain = SpaceWeaponChargeBank.ComputeLaserDrainPerSec(gearedStats);
            Assert.Less(gearedDrain, baseDrain, "Equipamentos de Arma/Energia devem aumentar a autonomia contínua do Laser (> 10s).");

            // Pulso IA Regenerativa [5] acelera a recarga / resfriamento de armas em 1,65×
            var combatNormal = new MothershipCombatState();
            combatNormal.SyncCaps(baseStats, refillAll: true);
            Assert.IsTrue(combatNormal.TryConsumeSkill(MothershipSkillId.MissileSalvo, baseStats, out _));
            combatNormal.Tick(0.45f, baseStats);
            combatNormal.Tick(1.00f, baseStats);

            var combatBoosted = new MothershipCombatState();
            combatBoosted.SyncCaps(baseStats, refillAll: true);
            Assert.IsTrue(combatBoosted.TryConsumeSkill(MothershipSkillId.MissileSalvo, baseStats, out _));
            Assert.IsTrue(combatBoosted.TryConsumeSkill(MothershipSkillId.RegenAiPulse, baseStats, out _));
            combatBoosted.Tick(0.45f, baseStats);
            combatBoosted.Tick(1.00f, baseStats);

            Assert.Greater(combatBoosted.WeaponCharges.Missiles.ChargePercent, combatNormal.WeaponCharges.Missiles.ChargePercent + 5.0f,
                "Pulso IA Regenerativa [5] deve acelerar a recarga percentual das armas em 1,65×.");
        }
    }
}
