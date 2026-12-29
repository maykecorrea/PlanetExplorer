using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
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

        [Test]
        public void PlayableShipCatalog_All13Ships_ResolveDistinctCalibratedLaserStyles_WithAll7Patterns_AndSafeFallback()
        {
            var ships = PlayableShipCatalog.GetAll();
            Assert.IsNotNull(ships);
            Assert.AreEqual(13, ships.Count, "Catálogo deve conter exatamente 13 naves pilotáveis.");

            var allStyles = PlayableShipCatalog.GetAllLaserStyles();
            Assert.IsNotNull(allStyles);
            Assert.AreEqual(13, allStyles.Count, "GetAllLaserStyles deve retornar exatamente 13 estilos.");

            var seenStyleCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenPatterns = new HashSet<ShipPrimaryLaserPattern>();
            var resolved = new List<PlayableShipLaserStyle>(ships.Count);

            for (int i = 0; i < ships.Count; i++)
            {
                PlayableShipDefinition ship = ships[i];
                Assert.IsNotNull(ship);
                Assert.IsFalse(string.IsNullOrWhiteSpace(ship.ShipId), $"ShipId vazio no índice {i}.");

                PlayableShipLaserStyle style = PlayableShipCatalog.ResolveLaserStyle(ship.ShipId);
                Assert.IsNotNull(style, $"ResolveLaserStyle retornou null para '{ship.ShipId}'.");
                Assert.AreEqual(ship.ShipId, style.ShipId, $"ShipId divergente em ResolveLaserStyle('{ship.ShipId}').");
                Assert.AreEqual(ship.ShipId, allStyles[i].ShipId, $"Ordem de GetAllLaserStyles deve acompanhar GetAll() no índice {i}.");
                Assert.AreSame(style, allStyles[i], $"ResolveLaserStyle e GetAllLaserStyles[{i}] devem retornar a mesma instância.");

                PlayableShipLaserStyle normalizedLookup = PlayableShipCatalog.ResolveLaserStyle("  " + ship.ShipId.ToUpperInvariant() + "  ");
                Assert.AreSame(style, normalizedLookup, $"ResolveLaserStyle deve aceitar caixa/espaços para '{ship.ShipId}'.");

                Assert.IsFalse(string.IsNullOrWhiteSpace(style.StyleCode), $"StyleCode vazio para '{ship.ShipId}'.");
                Assert.IsTrue(seenStyleCodes.Add(style.StyleCode), $"StyleCode duplicado '{style.StyleCode}' em '{ship.ShipId}'.");

                AssertChannel01(style.CoreR, ship.ShipId, "CoreR");
                AssertChannel01(style.CoreG, ship.ShipId, "CoreG");
                AssertChannel01(style.CoreB, ship.ShipId, "CoreB");
                AssertChannel01(style.PrimaryR, ship.ShipId, "PrimaryR");
                AssertChannel01(style.PrimaryG, ship.ShipId, "PrimaryG");
                AssertChannel01(style.PrimaryB, ship.ShipId, "PrimaryB");
                AssertChannel01(style.SecondaryR, ship.ShipId, "SecondaryR");
                AssertChannel01(style.SecondaryG, ship.ShipId, "SecondaryG");
                AssertChannel01(style.SecondaryB, ship.ShipId, "SecondaryB");
                AssertChannel01(style.ArcR, ship.ShipId, "ArcR");
                AssertChannel01(style.ArcG, ship.ShipId, "ArcG");
                AssertChannel01(style.ArcB, ship.ShipId, "ArcB");
                AssertChannel01(style.CritR, ship.ShipId, "CritR");
                AssertChannel01(style.CritG, ship.ShipId, "CritG");
                AssertChannel01(style.CritB, ship.ShipId, "CritB");

                Assert.Greater(style.CoreIntensity, 0f, $"CoreIntensity deve ser > 0 em '{ship.ShipId}'.");
                Assert.Greater(style.PrimaryIntensity, 0f, $"PrimaryIntensity deve ser > 0 em '{ship.ShipId}'.");
                Assert.Greater(style.SecondaryIntensity, 0f, $"SecondaryIntensity deve ser > 0 em '{ship.ShipId}'.");

                Assert.GreaterOrEqual(style.MaxRangeMeters, 1450f, $"MaxRangeMeters abaixo de 1450m em '{ship.ShipId}'.");
                Assert.LessOrEqual(style.MaxRangeMeters, 1800f, $"MaxRangeMeters acima de 1800m em '{ship.ShipId}'.");

                Assert.Greater(style.CoreWidth, 0f, $"CoreWidth deve ser > 0 em '{ship.ShipId}'.");
                Assert.Greater(style.SheathWidth, style.CoreWidth, $"SheathWidth deve exceder CoreWidth em '{ship.ShipId}'.");
                Assert.Greater(style.ArcWidth, 0f, $"ArcWidth deve ser > 0 em '{ship.ShipId}'.");
                Assert.Greater(style.ArcRadius, 0f, $"ArcRadius deve ser > 0 em '{ship.ShipId}'.");
                Assert.GreaterOrEqual(style.BridgeArcWidth, 0f, $"BridgeArcWidth não pode ser negativo em '{ship.ShipId}'.");

                Assert.Greater(style.BeamSharpness, 0f, $"BeamSharpness deve ser > 0 em '{ship.ShipId}'.");
                Assert.GreaterOrEqual(style.Turbulence, 0f, $"Turbulence não pode ser negativa em '{ship.ShipId}'.");
                Assert.Greater(style.MachRingFrequency, 0f, $"MachRingFrequency deve ser > 0 em '{ship.ShipId}'.");

                Assert.Greater(style.MuzzleXNorm, 0.1f, $"MuzzleXNorm deve ser > 0.1f em '{ship.ShipId}'.");
                Assert.LessOrEqual(style.MuzzleXNorm, 1.0f, $"MuzzleXNorm deve ser <= 1.0f em '{ship.ShipId}'.");
                Assert.GreaterOrEqual(style.MuzzleYNorm, -0.5f, $"MuzzleYNorm fora da faixa esperada em '{ship.ShipId}'.");
                Assert.LessOrEqual(style.MuzzleYNorm, 0.5f, $"MuzzleYNorm fora da faixa esperada em '{ship.ShipId}'.");
                Assert.Greater(style.MuzzleZNorm, 0.05f, $"MuzzleZNorm deve ser > 0.05f em '{ship.ShipId}'.");
                Assert.LessOrEqual(style.MuzzleZNorm, 1.0f, $"MuzzleZNorm deve ser <= 1.0f em '{ship.ShipId}'.");

                Assert.Greater(style.MuzzleFlareScale, 0.1f, $"MuzzleFlareScale deve ser > 0.1f em '{ship.ShipId}'.");
                Assert.LessOrEqual(style.MuzzleFlareScale, 0.85f, $"MuzzleFlareScale deve ser <= 0.85f (sem clarão excessivo) em '{ship.ShipId}'.");

                seenPatterns.Add(style.Pattern);
                resolved.Add(style);
            }

            // Todas as 13 naves devem possuir cores primárias visivelmente distintas (distância RGB² > 0.015f)
            const float minPrimaryRgbSqDist = 0.015f;
            for (int i = 0; i < resolved.Count; i++)
            {
                for (int j = i + 1; j < resolved.Count; j++)
                {
                    PlayableShipLaserStyle a = resolved[i];
                    PlayableShipLaserStyle b = resolved[j];
                    float dr = a.PrimaryR - b.PrimaryR;
                    float dg = a.PrimaryG - b.PrimaryG;
                    float db = a.PrimaryB - b.PrimaryB;
                    float sqDist = dr * dr + dg * dg + db * db;
                    Assert.Greater(sqDist, minPrimaryRgbSqDist,
                        $"Naves '{a.ShipId}' e '{b.ShipId}' têm Primary RGB idêntica ou próxima demais (sqDist={sqDist:0.0000} <= {minPrimaryRgbSqDist:0.0000}).");
                }
            }

            // Todos os 7 padrões de ShipPrimaryLaserPattern precisam estar representados
            Array patternValues = Enum.GetValues(typeof(ShipPrimaryLaserPattern));
            Assert.AreEqual(7, patternValues.Length, "ShipPrimaryLaserPattern deve possuir exatamente 7 valores (0..6).");
            foreach (object val in patternValues)
            {
                var pattern = (ShipPrimaryLaserPattern)val;
                Assert.IsTrue(seenPatterns.Contains(pattern),
                    $"Padrão '{pattern}' ({(int)pattern}) não está representado em nenhuma das 13 naves.");
            }

            // Fallback seguro para nulo / vazio / desconhecido retorna DefaultShipId (ship_sovereign_cosmic)
            Assert.AreEqual("ship_sovereign_cosmic", PlayableShipCatalog.DefaultShipId);
            PlayableShipLaserStyle defaultStyle = PlayableShipCatalog.ResolveLaserStyle(PlayableShipCatalog.DefaultShipId);
            Assert.IsNotNull(defaultStyle);
            Assert.AreEqual(PlayableShipCatalog.DefaultShipId, defaultStyle.ShipId);

            string[] invalidInputs = { null, "", "   ", "ship_unknown_does_not_exist" };
            for (int i = 0; i < invalidInputs.Length; i++)
            {
                PlayableShipLaserStyle fallback = PlayableShipCatalog.ResolveLaserStyle(invalidInputs[i]);
                Assert.IsNotNull(fallback, $"ResolveLaserStyle retornou null para entrada '{invalidInputs[i] ?? "<null>"}'.");
                Assert.AreEqual(PlayableShipCatalog.DefaultShipId, fallback.ShipId);
                Assert.AreSame(defaultStyle, fallback);
            }
        }

        [Test]
        public void CosmicLaserBeamShader_DeclaresAll5NewUniforms_InsideSingleUnityPerMaterialCbuffer()
        {
            string shaderRaw = ReadAssetsFile("Resources/Shaders/PD_CosmicLaserBeamHDR.shader");
            string shaderCode = StripComments(shaderRaw);

            int subShaderIdx = shaderCode.IndexOf("SubShader", StringComparison.Ordinal);
            Assert.Greater(subShaderIdx, 0, "PD_CosmicLaserBeamHDR.shader precisa conter bloco SubShader.");
            string propertiesBlock = shaderCode.Substring(0, subShaderIdx);

            MatchCollection cbufferStarts = Regex.Matches(shaderCode, @"\bCBUFFER_START\s*\(\s*UnityPerMaterial\s*\)");
            Assert.AreEqual(1, cbufferStarts.Count,
                "PD_CosmicLaserBeamHDR.shader deve declarar exatamente 1 bloco CBUFFER_START(UnityPerMaterial) para compatibilidade SRP Batcher.");

            MatchCollection cbufferEnds = Regex.Matches(shaderCode, @"\bCBUFFER_END\b");
            Assert.AreEqual(1, cbufferEnds.Count,
                "PD_CosmicLaserBeamHDR.shader deve declarar exatamente 1 CBUFFER_END.");

            int startIdx = cbufferStarts[0].Index + cbufferStarts[0].Length;
            int endIdx = cbufferEnds[0].Index;
            Assert.Greater(endIdx, startIdx, "CBUFFER_END deve aparecer após CBUFFER_START(UnityPerMaterial).");
            string cbufferBody = shaderCode.Substring(startIdx, endIdx - startIdx);

            string[] newUniforms = { "_BeamPattern", "_SegmentFreq", "_HelixFreq", "_PulseSpeed", "_MissTipFade" };
            for (int i = 0; i < newUniforms.Length; i++)
            {
                string prop = newUniforms[i];
                Assert.IsTrue(
                    Regex.IsMatch(propertiesBlock, @"(?m)^\s*" + Regex.Escape(prop) + @"\s*\("),
                    $"Propriedade '{prop}' precisa existir no bloco Properties de PD_CosmicLaserBeamHDR.shader.");
                Assert.IsTrue(
                    Regex.IsMatch(cbufferBody, @"\bfloat\s+" + Regex.Escape(prop) + @"\s*;"),
                    $"Uniform '{prop}' precisa estar declarado dentro do único bloco CBUFFER_START(UnityPerMaterial) de PD_CosmicLaserBeamHDR.shader.");
            }

            string[] preservedUniforms =
            {
                "_CoreColor", "_GlowColor", "_OuterColor",
                "_CritCoreColor", "_CritGlowColor", "_CritOuterColor",
                "_BeamMode", "_BeamLengthMeters", "_UseMainTex",
                "_CoreSharpness", "_AuraFalloff", "_ScrollSpeed",
                "_Turbulence", "_InternalArcIntensity", "_InternalArcFreq",
                "_CritBlend", "_ChargePulse"
            };
            for (int i = 0; i < preservedUniforms.Length; i++)
            {
                string prop = preservedUniforms[i];
                Assert.IsTrue(
                    Regex.IsMatch(cbufferBody, @"\b(?:float4|float)\s+" + Regex.Escape(prop) + @"\s*;"),
                    $"Uniform legado '{prop}' precisa permanecer dentro de CBUFFER_START(UnityPerMaterial).");
            }

            StringAssert.Contains("round(_BeamPattern)", shaderCode,
                "PD_CosmicLaserBeamHDR.shader deve selecionar o estilo a partir de _BeamPattern.");
            StringAssert.Contains("_MissTipFade", shaderCode.Substring(endIdx),
                "Fragment shader de PD_CosmicLaserBeamHDR.shader deve aplicar _MissTipFade para suavizar a ponta no vácuo.");
        }

        [Test]
        public void DualLaserVfxController_SourceContract_ExposesStyleApi_GatesApexOnHit_PassesMissFade_AndForbidsLegacyKeywords()
        {
            string rawSrc = ReadAssetsFile("Scripts/Presentation/Vfx/MotherShipDualLaserVfxController.cs");
            string code = StripComments(rawSrc);

            // API pública exigida pelos controladores de voo e catálogo de naves
            Assert.IsTrue(Regex.IsMatch(code, @"\bpublic\s+float\s+MaxRange\b"),
                "MotherShipDualLaserVfxController.cs deve expor public float MaxRange.");
            Assert.IsTrue(Regex.IsMatch(code, @"\bpublic\s+PlayableShipLaserStyle\s+ActiveStyle\b"),
                "MotherShipDualLaserVfxController.cs deve expor public PlayableShipLaserStyle ActiveStyle.");
            Assert.IsTrue(Regex.IsMatch(code, @"\bpublic\s+void\s+ApplyShipLaserStyle\s*\(\s*PlayableShipLaserStyle\s+style\s*\)"),
                "MotherShipDualLaserVfxController.cs deve expor public void ApplyShipLaserStyle(PlayableShipLaserStyle style).");

            // Trava contra retorno do limite curto 420f como padrão de maxRange ou anéis Mach presos em 92m
            Assert.IsFalse(Regex.IsMatch(code, @"private\s+float\s+maxRange\s*=\s*420f\s*;"),
                "maxRange serializado padrão não deve mais ser 420f.");
            StringAssert.DoesNotContain("Mathf.Min(92f", code,
                "UpdateMachCompressionRings não pode mais limitar os anéis Mach a 92f.");

            // Trava da singularidade de convergência (_apexRoot): só aparece quando hasHit == true!
            string apexBody = ExtractMethodBody(code, "private void UpdateConvergenceApex(");
            Assert.IsTrue(Regex.IsMatch(apexBody, @"\bbool\s+hasHit\s*=\s*false\s*;"),
                "UpdateConvergenceApex deve iniciar hasHit = false.");
            Assert.IsTrue(Regex.IsMatch(apexBody, @"\bLastHit\.DidHit\b"),
                "UpdateConvergenceApex deve avaliar LastHit.DidHit nos canhões.");
            Assert.IsTrue(Regex.IsMatch(apexBody, @"\bbool\s+show\s*=\s*hasHit\s*&&"),
                "UpdateConvergenceApex deve travar 'show' em 'hasHit && ...' para nunca exibir orbe flutuando no espaço aberto.");
            StringAssert.Contains("_apexRoot.SetActive(show);", apexBody,
                "UpdateConvergenceApex deve controlar _apexRoot.SetActive(show).");

            // Passa _MissTipFade via MaterialPropertyBlock e materiais quando erra no espaço aberto
            Assert.IsTrue(Regex.IsMatch(code, @"Shader\.PropertyToID\s*\(\s*""_MissTipFade""\s*\)"),
                "MotherShipDualLaserVfxController.cs deve resolver Shader.PropertyToID(\"_MissTipFade\").");
            string mpbBody = ExtractMethodBody(code, "private static void ApplyBeamMpb(");
            StringAssert.Contains("MissTipFadePropId", mpbBody,
                "ApplyBeamMpb deve aplicar MissTipFadePropId no MaterialPropertyBlock do feixe.");
            string activeBeamBody = ExtractMethodBody(code, "private void UpdateActiveBeam(");
            StringAssert.Contains("hit.DidHit ? 0f : 1f", activeBeamBody,
                "UpdateActiveBeam deve calcular missTipFade = hit.DidHit ? 0f : 1f.");

            // Configura _SURFACE_TYPE_TRANSPARENT nos quads aditivos e partículas, e NUNCA usa keywords/shaders legados
            string quadBody = ExtractMethodBody(code, "private (Transform, Material) CreateAdditiveQuad(");
            StringAssert.Contains("EnableKeyword(\"_SURFACE_TYPE_TRANSPARENT\")", quadBody,
                "CreateAdditiveQuad deve habilitar _SURFACE_TYPE_TRANSPARENT.");
            StringAssert.Contains("SetOverrideTag(\"RenderType\", \"Transparent\")", quadBody,
                "CreateAdditiveQuad deve configurar RenderType=Transparent.");

            string sparkMatBody = ExtractMethodBody(code, "private static Material CreateSparkMaterial(");
            StringAssert.Contains("EnableKeyword(\"_SURFACE_TYPE_TRANSPARENT\")", sparkMatBody,
                "CreateSparkMaterial deve habilitar _SURFACE_TYPE_TRANSPARENT.");

            string[] forbiddenKeywords =
            {
                "Unlit/Transparent",
                "Unlit/Color",
                "Particles/Standard Unlit",
                "_BLENDMODE_ADD"
            };
            for (int i = 0; i < forbiddenKeywords.Length; i++)
            {
                string forbidden = forbiddenKeywords[i];
                StringAssert.DoesNotContain(forbidden, rawSrc,
                    $"MotherShipDualLaserVfxController.cs não deve conter keyword/shader proibido '{forbidden}'.");
            }
        }

        [Test]
        public void SpaceFlightControllers_SourceContract_Remove420mAnd560mLaserClamps_AndSyncShipLaserStyles()
        {
            string guardsRaw = ReadAssetsFile("Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs");
            string guardsCode = StripComments(guardsRaw);
            string convergeBody = ExtractMethodBody(guardsCode, "private Vector3 ResolveSpaceLaserConvergeAimPoint()");

            StringAssert.DoesNotContain("const float beamRange = 420f", convergeBody,
                "ResolveSpaceLaserConvergeAimPoint não pode mais fixar const float beamRange = 420f.");
            Assert.IsFalse(Regex.IsMatch(convergeBody, @"\b420f\b"),
                "ResolveSpaceLaserConvergeAimPoint não deve conter nenhuma trava hardcoded de 420f.");
            StringAssert.Contains("_dualLaserVfx.MaxRange", convergeBody,
                "ResolveSpaceLaserConvergeAimPoint deve consultar _dualLaserVfx.MaxRange.");
            StringAssert.Contains("ResolveAnalyticalSpaceLaserHit(rayOrigin, aimDir, beamRange)", convergeBody,
                "ResolveSpaceLaserConvergeAimPoint deve testar o hit analítico até beamRange completo.");

            int activeTargetIdx = convergeBody.IndexOf("ResolveUnifiedActiveTargetWorldPos(beamRange", StringComparison.Ordinal);
            int aiAssistIdx = convergeBody.IndexOf("TryFindAiAimAssistTarget(", StringComparison.Ordinal);
            Assert.Greater(activeTargetIdx, 0,
                "ResolveSpaceLaserConvergeAimPoint deve consultar ResolveUnifiedActiveTargetWorldPos(beamRange, ...).");
            Assert.Greater(aiAssistIdx, activeTargetIdx,
                "Alvo ativo unificado deve ter prioridade sobre AiAimAssist próximo para não sequestrar alvos distantes.");

            string actRaw = ReadAssetsFile("Scripts/Presentation/SpaceFlightWorld3DController.CosmicActMechanics.cs");
            string actCode = StripComments(actRaw);
            string tickSubBody = ExtractMethodBody(actCode, "private void TickSubObjectiveNodes(");
            StringAssert.DoesNotContain("proj <= 560f", tickSubBody,
                "TickSubObjectiveNodes não deve limitar acertos do laser em sub-objetivos de Ato a 560f.");
            StringAssert.Contains("_dualLaserVfx.MaxRange", tickSubBody,
                "TickSubObjectiveNodes deve acompanhar _dualLaserVfx.MaxRange.");

            string flightMainRaw = ReadAssetsFile("Scripts/Presentation/SpaceFlightWorld3DController.cs");
            string flightMainCode = StripComments(flightMainRaw);
            string ensureShipBody = ExtractMethodBody(flightMainCode, "public void EnsureActivePlayerShipVisualSynced()");
            StringAssert.Contains("ApplyShipLaserStyle(", ensureShipBody,
                "EnsureActivePlayerShipVisualSynced deve aplicar o estilo de laser da nave ativa no controlador 3D.");
            string recalibrateBody = ExtractMethodBody(flightMainCode, "private void RecalibrateShipMuzzlesAndThrustersToBounds()");
            StringAssert.Contains("MuzzleXNorm", recalibrateBody,
                "RecalibrateShipMuzzlesAndThrustersToBounds deve calibrar os canhões usando MuzzleXNorm.");
            StringAssert.Contains("MuzzleZNorm", recalibrateBody,
                "RecalibrateShipMuzzlesAndThrustersToBounds deve calibrar os canhões usando MuzzleZNorm.");
        }

        private static void AssertChannel01(float value, string shipId, string channelName)
        {
            Assert.IsFalse(float.IsNaN(value) || float.IsInfinity(value),
                $"Canal '{channelName}' inválido (NaN/Inf) em '{shipId}'.");
            Assert.GreaterOrEqual(value, 0f, $"Canal '{channelName}' deve ser >= 0f em '{shipId}'.");
            Assert.LessOrEqual(value, 1f, $"Canal '{channelName}' deve ser <= 1f em '{shipId}'.");
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                    return candidate;

                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    return direct;

                dir = Directory.GetParent(dir)?.FullName;
            }

            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ReadAssetsFile(string relativeFromAssets)
        {
            string full = Path.Combine(
                ResolveGameAssetsRoot(),
                relativeFromAssets.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Arquivo esperado do repositório não encontrado: {relativeFromAssets} ({full})");
            return File.ReadAllText(full);
        }

        private static string StripComments(string source)
        {
            char[] chars = source.ToCharArray();
            int len = chars.Length;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = 0; i < len; i++)
            {
                char c = chars[i];
                char next = i + 1 < len ? chars[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n' || c == '\r') inLineComment = false;
                    else chars[i] = ' ';
                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        chars[i] = ' ';
                        chars[i + 1] = ' ';
                        i++;
                        inBlockComment = false;
                    }
                    else if (c != '\n' && c != '\r')
                    {
                        chars[i] = ' ';
                    }
                    continue;
                }

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') i++;
                        else if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') i++;
                        else if (c == '"') inString = false;
                    }
                    continue;
                }

                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    chars[i] = ' ';
                    chars[i + 1] = ' ';
                    i++;
                    inLineComment = true;
                }
                else if (c == '/' && next == '*')
                {
                    chars[i] = ' ';
                    chars[i + 1] = ' ';
                    i++;
                    inBlockComment = true;
                }
                else if (c == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                }
                else if (((c == '$' && next == '@') || (c == '@' && next == '$')) && i + 2 < len && chars[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '"')
                {
                    inString = true;
                    inVerbatim = false;
                }
                else if (c == '\'' && i + 2 < len && (next == '\\' || chars[i + 2] == '\''))
                {
                    inChar = true;
                }
            }

            return new string(chars);
        }

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIdx = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Assinatura de método não encontrada: {signatureMarker}");

            int openBrace = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openBrace, 0, $"Chave de abertura '{{' não encontrada para: {signatureMarker}");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBrace; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') i++;
                        else if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') i++;
                        else if (c == '"') inString = false;
                    }
                    continue;
                }

                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                }
                else if (((c == '$' && next == '@') || (c == '@' && next == '$')) && i + 2 < source.Length && source[i + 2] == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i += 2;
                }
                else if (c == '"')
                {
                    inString = true;
                    inVerbatim = false;
                }
                else if (c == '\'' && i + 2 < source.Length && (next == '\\' || source[i + 2] == '\''))
                {
                    inChar = true;
                }
                else if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace, i - openBrace + 1);
                }
            }

            Assert.Fail($"Chave de fechamento '}}' não encontrada para: {signatureMarker}");
            return string.Empty;
        }
    }
}
