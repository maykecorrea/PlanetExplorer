using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class CosmicTacticalCombatTests
    {
        [Test]
        public void Permadeath_And_SurvivingHpPersistence_StrictlyEnforcedWithoutRevival()
        {
            var session = new GameSession(7742);
            var oceania = session.Galaxy.GetPlanet("planet_oceania");
            Assert.IsTrue(session.StartOrbitalCombatFromSpace(oceania.PlanetId).Ok);
            var battle = session.ActiveOrbitalBattle;
            Assert.IsTrue(battle.StartSimulation());

            // Simula: Caça sobrevive com 42 HP, Bombardeiro MORRE (0 HP), Artilharia sobrevive intacta
            var fighterActor = battle.Actors.Find(a => a.IsPlayerFleet && !a.IsFlagship && a.Role == CombatShipRole.InfantryFighter);
            var bomberActor = battle.Actors.Find(a => a.IsPlayerFleet && !a.IsFlagship && a.Role == CombatShipRole.TankBomber);
            Assert.IsNotNull(fighterActor);
            Assert.IsNotNull(bomberActor);

            fighterActor.CurrentHp = 42;
            bomberActor.CurrentHp = 0;

            // Elimina inimigos para fechar vitória e aplicar consequências
            foreach (var e in battle.Actors)
                if (!e.IsPlayerFleet) e.CurrentHp = 0;

            session.Tick(0.1f);
            Assert.AreEqual(OrbitalBattlePhase.Finished, battle.Phase);
            Assert.IsTrue(battle.PlayerVictory);

            var hFighter = session.Hangar.CombatShips.Find(s => s.ShipId == fighterActor.SourceShipId);
            var hBomber = session.Hangar.CombatShips.Find(s => s.ShipId == bomberActor.SourceShipId);

            // REGRA PERMADEATH: Bombardeiro morreu -> IsDestroyed = true PARA SEMPRE!
            Assert.IsTrue(hBomber.IsDestroyed, "Nave destruída deve ser perdida permanentemente!");
            Assert.AreEqual(0, hBomber.EffectiveCurrentHp);

            // REGRA HP SOBREVIVENTE: Caça sobreviveu com 42 HP -> próxima batalha começa com EXATAMENTE 42 HP + Veterania Nv.1!
            Assert.IsFalse(hFighter.IsDestroyed);
            Assert.AreEqual(42, hFighter.EffectiveCurrentHp);
            Assert.AreEqual(1, hFighter.VeterancyRank);

            // Próxima batalha comprova que o bombardeiro morto NÃO aparece e o caça entra com 42 HP!
            var aetherion = session.Galaxy.GetPlanet("planet_cristal");
            var nextBattle = new OrbitalBattleSimulation(new System.Random(11));
            nextBattle.PrepareBriefing(aetherion, session.Hangar.CombatShips, 0);
            Assert.IsNull(nextBattle.Actors.Find(a => a.SourceShipId == hBomber.ShipId), "Nave destruída jamais volta!");
            var nextFighter = nextBattle.Actors.Find(a => a.SourceShipId == hFighter.ShipId);
            Assert.IsNotNull(nextFighter);
            Assert.AreEqual(42, nextFighter.CurrentHp, "Nave sobrevivente deve iniciar próxima batalha com a vida exata que sobreviveu!");
        }

        [Test]
        public void SlowMo_LineCoverage_SkillsCombo_And_ValeriusPassive_WorkCorrectly()
        {
            var galaxy = new StarGalaxySystem(7742);
            var hangar = new HangarFleetManager();
            var aetherion = galaxy.GetPlanet("planet_cristal");
            var sim = new OrbitalBattleSimulation(new System.Random(42));
            sim.SetPlayerFormation(OrbitalFleetFormation.Phalanx);
            sim.PrepareBriefing(aetherion, hangar.CombatShips, 0, valeriusCommanderRank: 3);

            // Passiva de Valerius Korr (Nv.3): +23 Energia Quântica inicial (25 + 23 = 48)
            Assert.AreEqual(48f, sim.QuantumEnergy, 0.1f);
            Assert.IsTrue(sim.StartSimulation());

            // 1. Câmera Lenta Tática (0.25x)
            sim.ToggleTacticalSlowMo();
            Assert.IsTrue(sim.TacticalSlowMoActive);
            Assert.AreEqual(0.25f, sim.EffectiveTimeScale, 0.001f);
            sim.Tick(2.0f);
            Assert.AreEqual(0.50f, sim.ElapsedSeconds, 0.02f, "Em Câmera Lenta 0.25x, 2s reais devem avançar 0.5s táticos.");
            sim.SetTacticalSlowMo(false);

            // 2. Regra Física de Cobertura: Vanguarda > 30% protege Artilharia contra Lança/Muralha, mas FLANCO quebra!
            Assert.IsTrue(sim.IsRearguardProtected(forPlayerFleet: true, OrbitalFleetFormation.Phalanx));
            Assert.IsFalse(sim.IsRearguardProtected(forPlayerFleet: true, OrbitalFleetFormation.Flank));

            // 3. Combo [3] Pulso PEM -> [1] Canhão Solar (+35% dano)
            var boss = sim.EnemyBoss;
            Assert.IsNotNull(boss, "Planeta Raro deve gerar Boss Orbital com 3 partes destrutíveis.");
            Assert.IsTrue(boss.BossParts.IsShieldGenAlive);
            sim.SetFocusTarget(boss.ActorId);

            // Enche energia para disparar [3] e [1]
            for (int i = 0; i < 40; i++) sim.Tick(0.25f);
            Assert.IsTrue(sim.TryActivateSkill(OrbitalFlagshipSkillId.EmpGravityPulse, out string empMsg), empMsg);
            Assert.Greater(boss.PemDebuffTimer, 0f);

            int hpAndShieldBefore = boss.CurrentHp + boss.CurrentShield;
            Assert.IsTrue(sim.TryActivateSkill(OrbitalFlagshipSkillId.SolarCannonAnu, out string solarMsg), solarMsg);
            Assert.IsTrue(solarMsg.Contains("COMBO +35%"), "Canhão Solar em alvo sob PEM deve disparar bônus COMBO +35%!");
            Assert.Less(boss.CurrentHp + boss.CurrentShield, hpAndShieldBefore);
        }

        [Test]
        public void FourDynamicEvents_Siphon_PhaseMirror_GravityWell_Blackout_And_Counterplays_Work()
        {
            var galaxy = new StarGalaxySystem(7742);
            var hangar = new HangarFleetManager();
            var aetherion = galaxy.GetPlanet("planet_cristal");
            var sim = new OrbitalBattleSimulation(new System.Random(100));
            sim.PrepareBriefing(aetherion, hangar.CombatShips, 0, valeriusCommanderRank: 5);
            Assert.IsTrue(sim.StartSimulation());

            // 1. Nuvem de Espelho de Fase: telegrafia 3.5s -> ativa -> [1] reflete 120% na Nave-Mãe -> [3] PEM quebra na hora!
            sim.EventDirector.BeginTelegraph(OrbitalDynamicEventKind.PhaseMirrorCloud, new System.Random(1));
            Assert.AreEqual(OrbitalEventStage.Telegraphing, sim.EventDirector.CurrentEvent.Stage);
            Assert.AreEqual(3.5f, sim.EventDirector.CurrentEvent.TelegraphDuration, 0.01f);
            sim.Tick(3.6f); // ativa
            Assert.IsTrue(sim.IsPhaseMirrorCloudActive);

            var flagship = sim.PlayerFlagship;
            int fsPoolBefore = flagship.CurrentHp + flagship.CurrentShield;
            Assert.IsTrue(sim.TryActivateSkill(OrbitalFlagshipSkillId.SolarCannonAnu, out string mirrorMsg), mirrorMsg);
            Assert.IsTrue(mirrorMsg.Contains("ESPELHO DE FASE"), "Disparar [1] no Espelho de Fase deve refletir contra a Nave-Mãe!");
            Assert.Less(flagship.CurrentHp + flagship.CurrentShield, fsPoolBefore);

            // Counter humano: [3] Pulso PEM estilhaça a membrana imediatamente!
            sim.Tick(12f); // regenera energia se precisar; força evento novamente para validar counter limpo
            sim.EventDirector.BeginTelegraph(OrbitalDynamicEventKind.PhaseMirrorCloud, new System.Random(2));
            sim.Tick(3.6f);
            Assert.IsTrue(sim.IsPhaseMirrorCloudActive);
            Assert.IsTrue(sim.TryActivateSkill(OrbitalFlagshipSkillId.EmpGravityPulse, out string shatterMsg), shatterMsg);
            Assert.IsFalse(sim.IsPhaseMirrorCloudActive, "[3] Pulso PEM deve destruir a Nuvem de Espelho de Fase imediatamente!");

            // 2. Poço Gravitacional Errático: quebra cobertura da Vanguarda -> [4] Sobrecarga dos Motores resgata Artilharia!
            sim.EventDirector.BeginTelegraph(OrbitalDynamicEventKind.ErraticGravityWell, new System.Random(3));
            sim.Tick(3.6f);
            Assert.IsTrue(sim.IsGravityWellBreakingScreen);
            Assert.IsFalse(sim.IsRearguardProtected(forPlayerFleet: true, OrbitalFleetFormation.Phalanx),
                "Poço Gravitacional deve quebrar a cobertura da Vanguarda!");
            // Garante energia suficiente para [4]
            for (int i = 0; i < 60 && sim.QuantumEnergy < 30f; i++) sim.Tick(0.25f);
            if (sim.IsGravityWellBreakingScreen)
            {
                Assert.IsTrue(sim.TryActivateSkill(OrbitalFlagshipSkillId.EngineOverdrive, out string ovMsg), ovMsg);
                Assert.IsFalse(sim.IsGravityWellBreakingScreen, "[4] Sobrecarga deve cancelar o Poço Gravitacional e puxar a Artilharia!");
            }

            // 3. Sifão Quântico: drena 50% Energia Quântica ao usar skill enquanto vivo!
            sim.EventDirector.BeginTelegraph(OrbitalDynamicEventKind.QuantumSiphon, new System.Random(4));
            sim.Tick(3.6f);
            Assert.IsNotNull(sim.ActiveQuantumSiphon);
            float qeBeforeSiphon = sim.QuantumEnergy;
            if (qeBeforeSiphon >= 25f)
            {
                sim.TryActivateSkill(OrbitalFlagshipSkillId.QuantumShieldDome, out _);
                Assert.Less(sim.QuantumEnergy, qeBeforeSiphon - 25f, "Sifão Quântico deve absorver metade da Energia Quântica restante!");
            }

            // 4. Apagão Iônico de Telemetria ativa flag que oculta sensores inimigos na HUD e no 3D
            sim.EventDirector.EndCurrentEvent(true, new System.Random(5));
            sim.EventDirector.BeginTelegraph(OrbitalDynamicEventKind.IonicTelemetryBlackout, new System.Random(5));
            sim.Tick(3.6f);
            Assert.IsTrue(sim.IsTelemetryBlackoutActive);
        }

        [Test]
        public void ManualRetreat_HasZeroStructuralPenalty_And_HudHasStrictlyNoSkipButton()
        {
            var session = new GameSession(7742);
            var oceania = session.Galaxy.GetPlanet("planet_oceania");
            Assert.IsTrue(session.StartOrbitalCombatFromSpace(oceania.PlanetId).Ok);
            var battle = session.ActiveOrbitalBattle;
            Assert.IsTrue(battle.StartSimulation());

            // Retirada Manual (3.0s) termina sem dano estrutural na Nave-Mãe
            Assert.IsTrue(battle.StartManualRetreat(out _));
            session.Tick(3.1f);
            Assert.AreEqual(OrbitalBattlePhase.Finished, battle.Phase);
            Assert.IsTrue(battle.RetreatedManually);
            Assert.IsFalse(battle.TriggeredEmergencyJump);
            Assert.AreEqual(0, session.Hangar.FlagshipStructuralDamagePercent);

            // Verifica que o CosmicCombatHudOverlay NÃO contém nenhum botão de "Resolver Rápido" ou "Pular"!
            var host = new GameObject("CosmicHudNoSkipTest");
            try
            {
                var hud = host.AddComponent<CosmicCombatHudOverlay>();
                hud.Initialize(session, null, null);
                hud.SetVisible(true);
                var doc = host.GetComponent<UIDocument>();
                Assert.IsNotNull(doc);
                foreach (var btn in doc.rootVisualElement.Query<Button>().ToList())
                {
                    string txt = (btn.text ?? "").ToUpperInvariant();
                    Assert.IsFalse(txt.Contains("RESOLVER RÁPIDO") || txt.Contains("PULAR"),
                        $"HUD de Combate Cósmico NÃO pode ter botão Resolver Rápido/Pular (encontrado: '{btn.text}')!");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
