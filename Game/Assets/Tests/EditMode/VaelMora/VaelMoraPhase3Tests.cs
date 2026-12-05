using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Fase 3 — Vael-Mora: lógica pura (Core) + peças de apresentação testáveis em EditMode.</summary>
    public class VaelMoraPhase3Tests
    {
        private static readonly VmVec3[] Party = { new VmVec3(0, 0, 0), new VmVec3(1, 0, 0), new VmVec3(-1, 0, 0) };

        // ------------------------------------------------------------ Alternância Temporal
        [Test]
        public void TimeShift_DormantUntilPortico_ThenTogglesWithCooldown()
        {
            var p = new TemplePendulumPuzzle();
            Assert.AreEqual(TimeShiftVerdict.AnelDormente, p.TryShift(Party, (l, v) => true).Verdict);
            Assert.IsTrue(p.EnterPortico());
            Assert.IsTrue(p.Events.Any(e => e.Kind == TempleEventKind.RingAwakened));
            var r = p.TryShift(Party, (l, v) => true);
            Assert.IsTrue(r.Succeeded);
            Assert.AreEqual(TimeLayer.Passado, p.Layer);
            Assert.IsTrue(p.MainBridgeIntact); Assert.IsFalse(p.AcidOnLowFloor); Assert.IsTrue(p.SentinelsActive); Assert.IsFalse(p.CeilingOpenSunbeam);
            Assert.AreEqual(TimeShiftVerdict.EmRecarga, p.TryShift(Party, (l, v) => true).Verdict);
            p.Tick(TimeShiftManagerLogic.DefaultCooldown + 0.01f);
            Assert.IsTrue(p.TryShift(Party, (l, v) => true).Succeeded);
            Assert.AreEqual(TimeLayer.Presente, p.Layer);
            Assert.IsTrue(p.CeilingOpenSunbeam); Assert.IsTrue(p.AcidOnLowFloor); Assert.IsFalse(p.SentinelsActive);
        }

        [Test]
        public void TimeShift_AntiStuck_DeniesWhenNoFreeSpot_AndNudgesWhenNearby()
        {
            var t = new TimeShiftManagerLogic(); t.Awaken();
            var denied = t.TryShift(Party, (l, v) => false);
            Assert.AreEqual(TimeShiftVerdict.Negado, denied.Verdict);
            Assert.AreEqual(TimeLayer.Presente, t.Current, "negado: ninguém troca");
            Assert.AreEqual(0, denied.BlockedMemberIndex);
            // parede ocupando x<1.2 só para o herói (membro 0); há chão livre a 1.2+ m
            var res = t.TryShift(new[] { new VmVec3(0, 0, 0) }, (l, v) => v.X >= 1.19f);
            Assert.AreEqual(TimeShiftVerdict.PermitidoComEmpurrao, res.Verdict);
            Assert.GreaterOrEqual(res.FinalPositions[0].X, 1.19f);
            var dx = res.FinalPositions[0].X; var dz = res.FinalPositions[0].Z;
            Assert.LessOrEqual(Mathf.Sqrt(dx * dx + dz * dz), TimeShiftManagerLogic.NudgeMaxRadius + 0.01f);
        }

        [Test]
        public void TimeShift_RapidShiftBanter_AfterFourShiftsInEightSeconds()
        {
            var t = new TimeShiftManagerLogic(); t.Awaken();
            for (int i = 0; i < 4; i++) { Assert.IsTrue(t.TryShift(Party, (l, v) => true).Succeeded); t.Tick(0.7f); }
            Assert.IsTrue(t.IsRapidShifting);
            t.Tick(9f);
            Assert.IsFalse(t.IsRapidShifting);
        }

        // ------------------------------------------------------------ 3 travas
        private static TemplePendulumPuzzle AwakePuzzle() { var p = new TemplePendulumPuzzle(); p.EnterPortico(); return p; }

        [Test]
        public void Lock1_ValeriusOnlyInPast()
        {
            var p = AwakePuzzle();
            Assert.IsFalse(p.TryValeriusHeavyStrikeOnChain(true), "no Presente a corrente não existe");
            p.TryShift(Party, (l, v) => true);
            Assert.IsFalse(p.TryValeriusHeavyStrikeOnChain(false), "Valerius fora de alcance");
            Assert.IsTrue(p.TryValeriusHeavyStrikeOnChain(true));
            Assert.IsTrue(p.Lock1Broken);
            Assert.IsTrue(p.Events.Any(e => e.Kind == TempleEventKind.SentinelAttracted));
        }

        [Test]
        public void Lock2_AureliaChannelsInPresentOnHighSlabs_ShiftInterrupts()
        {
            var p = AwakePuzzle();
            Assert.IsTrue(p.BeginAureliaChannel(true));
            p.Tick(2f, true);
            Assert.That(p.Lock2Progress, Is.EqualTo(2f).Within(0.01f));
            p.Tick(1f, false); // alguém desceu ao fosso
            Assert.IsFalse(p.AureliaChanneling);
            Assert.IsTrue(p.BeginAureliaChannel(true));
            p.TryShift(Party, (l, v) => true); // Passado: teto fechado → interrompe
            Assert.IsFalse(p.AureliaChanneling);
            p.Tick(0.7f); p.TryShift(Party, (l, v) => true);
            Assert.IsTrue(p.BeginAureliaChannel(true));
            for (int i = 0; i < 50; i++) p.Tick(0.1f, true);
            Assert.IsTrue(p.Lock2Broken);
        }

        private static TemplePendulumPuzzle PuzzleAtLock3()
        {
            var p = AwakePuzzle();
            p.TryShift(Party, (l, v) => true);
            p.TryValeriusHeavyStrikeOnChain(true);
            p.Tick(0.7f); p.TryShift(Party, (l, v) => true);
            p.BeginAureliaChannel(true);
            for (int i = 0; i < 80 && !p.Lock2Broken; i++) p.Tick(0.1f, true);
            Assert.IsTrue(p.DefenseActive);
            p.ClearEvents();
            return p;
        }

        [Test]
        public void Lock3_DodgeInWindowExposes_StrikeSolvesAndRaisesConsequences()
        {
            var p = PuzzleAtLock3();
            p.Tick(1.3f); // descanso → telegrafia
            Assert.AreNotEqual(TempleHazardKind.Nenhum, p.PendingHazard);
            Assert.AreEqual(TempleHazardKind.OndaDeAcido, p.PendingHazard, "no Presente: onda de ácido");
            p.Tick(TemplePendulumPuzzle.DefenseTelegraphSeconds - 0.3f); // dentro da janela de 0,6 s
            var r = p.TryShift(Party, (l, v) => true);
            Assert.IsTrue(r.Succeeded);
            Assert.IsTrue(p.Events.Any(e => e.Kind == TempleEventKind.DodgeSuccess));
            Assert.Greater(p.Lock3ExposedRemaining, 0f);
            Assert.IsTrue(p.TryPortadorStrikeLock3());
            Assert.IsTrue(p.Solved);
            var kinds = p.Events.Select(e => e.Kind).ToList();
            CollectionAssert.IsSubsetOf(new[] { TempleEventKind.DomeDissolved, TempleEventKind.PendulumStabilized, TempleEventKind.MemoryAbsorbed, TempleEventKind.EastBridgeOpened, TempleEventKind.GoldenPathsLit }, kinds);
            Assert.IsFalse(p.IsBarrierActive("ponte_saida"));
        }

        [Test]
        public void Lock3_EarlyShiftRetargets_NoShiftGetsHit()
        {
            var p = PuzzleAtLock3();
            p.Tick(1.3f);
            p.Tick(0.2f);
            p.Tick(0.3f); // 0,5 s de aviso: cedo demais (janela abre em 0,8 s)
            p.TryShift(Party, (l, v) => true);
            Assert.IsTrue(p.Events.Any(e => e.Kind == TempleEventKind.DefenseRetarget));
            Assert.AreEqual(TempleHazardKind.AnelDeChoque, p.PendingHazard, "re-mira na nova realidade (Passado = anel de choque)");
            p.ClearEvents();
            p.Tick(TemplePendulumPuzzle.DefenseTelegraphSeconds + 0.05f); // ficou parado
            Assert.IsTrue(p.Events.Any(e => e.Kind == TempleEventKind.PlayerHitByDefense));
            Assert.IsFalse(p.TryPortadorStrikeLock3());
        }

        // ------------------------------------------------------------ imunidade / portão ácido
        [Test]
        public void AcidImmunityGate_KillsWithout_AllowsDiveWith()
        {
            var pr = new VaelMoraProgress();
            Assert.AreEqual(AcidContactResult.Seguro, pr.EvaluateAcidContact(false));
            Assert.AreEqual(AcidContactResult.MorteInstantanea, pr.EvaluateAcidContact(true));
            Assert.IsFalse(pr.CanDiveIntoAbyss);
            Assert.IsTrue(pr.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz));
            Assert.AreEqual(AcidContactResult.ImuneAoAcido, pr.EvaluateAcidContact(true));
            Assert.IsTrue(pr.CanDiveIntoAbyss);
        }

        [Test]
        public void AcidImmunity_AlsoGrantedOnCombatWin()
        {
            var pr = new VaelMoraProgress();
            pr.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.VencidoEmCombate);
            Assert.IsTrue(pr.HasAcidImmunity);
            CollectionAssert.Contains(pr.GrantedItemIds, VaelMoraIds.EscamaTrifasicaItemId);
        }

        [Test]
        public void Layout_RiverIsAcid_BridgesAndIslandAreNot_ChasmOnlyCrossedByRoots()
        {
            Assert.IsTrue(VaelMoraLayout.IsAcidWater(new VmVec2(250f, 280f)) == false, "ponte norte");
            Assert.IsTrue(VaelMoraLayout.IsAcidWater(new VmVec2(270f, 270f)), "lago central");
            Assert.IsFalse(VaelMoraLayout.IsAcidWater(VaelMoraLayout.Center), "ilha do portão");
            Assert.IsTrue(VaelMoraLayout.IsAcidWater(VaelMoraLayout.AbyssDivePoint), "ponto de mergulho fica na lagoa");
            Assert.IsTrue(VaelMoraLayout.IsChasm(new VmVec2(100f, 150f)));
            Assert.IsFalse(VaelMoraLayout.IsChasm(new VmVec2(100f, 258f)), "ponte de raízes");
            Assert.IsFalse(VaelMoraLayout.IsAcidWater(new VmVec2(VaelMoraLayout.PlayerSpawn.X, VaelMoraLayout.PlayerSpawn.Z)));
        }

        // ------------------------------------------------------------ guardiões / consequências
        [Test]
        public void GiantTree_PeaceNeedsGenesisCrystal_AndThreePockets()
        {
            var t = new GiantTreeEncounter();
            Assert.IsTrue(t.Approach(true));
            t.AcceptPeaceQuest();
            Assert.IsFalse(t.ReturnToTree());
            for (int i = 0; i < 3; i++) { Assert.IsFalse(t.ChannelPurify(i, 1f)); Assert.IsTrue(t.ChannelPurify(i, 1.6f)); }
            Assert.IsTrue(t.ReturnToTree());
            Assert.AreEqual(GuardianOutcome.ConvencidoEmPaz, t.Outcome);
            var pr = new VaelMoraProgress();
            Assert.IsTrue(t.CommitTo(pr));
            Assert.AreEqual(GuardianOutcome.ConvencidoEmPaz, pr.GiganteArvore);
            CollectionAssert.Contains(pr.GrantedItemIds, VaelMoraIds.ChaveGiganteArvoreItemId);
            CollectionAssert.DoesNotContain(pr.GrantedItemIds, VaelMoraIds.NucleoCascaDeVidroItemId);
            Assert.IsFalse(t.CommitTo(pr), "idempotente");
        }

        [Test]
        public void GiantTree_NoCrystalMeansCombat_HitDuringPeaceBreaksTruce()
        {
            var a = new GiantTreeEncounter();
            Assert.IsFalse(a.Approach(false));
            Assert.AreEqual(GuardianPhase.Combate, a.Phase);
            var b = new GiantTreeEncounter(100);
            b.Approach(true); b.AcceptPeaceQuest();
            b.ApplyDamageToBody(10);
            Assert.AreEqual(GuardianPhase.Combate, b.Phase);
            b.ApplyDamageToBody(1000);
            Assert.AreEqual(GuardianOutcome.VencidoEmCombate, b.Outcome);
            var pr = new VaelMoraProgress(); b.CommitTo(pr);
            CollectionAssert.Contains(pr.GrantedItemIds, VaelMoraIds.NucleoCascaDeVidroItemId);
        }

        [Test]
        public void CosmicSlime_CrystalsOnlyInStableWindow()
        {
            var s = new CosmicSlimeEncounter();
            s.Tick(1.0f);
            Assert.IsFalse(s.StrikeCrystal(0), "fora da janela");
            var s2 = new CosmicSlimeEncounter();
            for (int i = 0; i < 4; i++) { Assert.IsTrue(s2.InStableWindow); Assert.IsTrue(s2.StrikeCrystal(i)); s2.Tick(CosmicSlimeEncounter.PulsePeriod); }
            Assert.AreEqual(GuardianOutcome.ConvencidoEmPaz, s2.Outcome);
        }

        [Test]
        public void Consequences_CrystalGuardianModifiers()
        {
            var pr = new VaelMoraProgress();
            pr.ResolveGuardian(VaelMoraGuardian.GiganteArvore, GuardianOutcome.ConvencidoEmPaz);
            pr.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
            pr.ResolveGuardian(VaelMoraGuardian.SlimeCosmico, GuardianOutcome.VencidoEmCombate);
            var m = pr.BuildCrystalGuardianModifiers();
            Assert.IsTrue(m.LivingRootCoverAndHealPulses);
            Assert.That(m.RingTemporalCooldownMultiplier, Is.EqualTo(0.7f).Within(1e-4));
            Assert.IsFalse(m.PeriodicAcidWaveDissolvesShield);
            CollectionAssert.Contains(m.CombatDropItemIds, VaelMoraIds.AmostraPlasmaEstelarItemId);
            Assert.AreEqual(3, pr.KeysOwned);
            foreach (var g in new[] { VaelMoraGuardian.GiganteArvore, VaelMoraGuardian.SerpenteTresCabecas, VaelMoraGuardian.SlimeCosmico }) Assert.IsTrue(pr.TryInsertKey(g));
            Assert.IsTrue(pr.TryOpenGate());
        }

        [Test]
        public void SerpentFight_HydraHeadsReviveUnlessAllDown()
        {
            var f = new SerpentBossFight(100);
            f.BeginFight(false);
            f.DamageHead(SerpentHead.Passado, 100);
            Assert.IsTrue(f.Heads[0].Down);
            f.Tick(SerpentBossFight.HeadReviveSeconds + 0.1f, 0, 0, 0, 0, 0, 0);
            Assert.IsFalse(f.Heads[0].Down, "renasce");
            f.DamageHead(SerpentHead.Passado, 100); f.DamageHead(SerpentHead.Presente, 100); f.DamageHead(SerpentHead.Futuro, 100);
            Assert.AreEqual(GuardianOutcome.VencidoEmCombate, f.Outcome);
            Assert.AreEqual(0, f.ApplyDamageToBody(500), "corpo é imune");
        }

        // ------------------------------------------------------------ Tribunal
        private static readonly string[] PassAnswers = { "q1_b", "q2_b", "q3_a", "q4_c", "q5_c" };

        private static void Answer(SerpentTribunal t, string id)
        {
            if (t.Phase == TribunalPhase.FalsoBote) t.Tick(SerpentTribunal.FakeStrikeSeconds + 0.01f);
            Assert.IsTrue(t.Answer(id), id);
        }

        [Test]
        public void Tribunal_FiveRounds_PassWithPrerequisitesAndCalmFakeStrike()
        {
            var t = new SerpentTribunal();
            Assert.AreEqual(5, t.Rounds.Count);
            t.Begin(true, 2);
            Answer(t, PassAnswers[0]);
            Answer(t, PassAnswers[1]);
            Assert.AreEqual(TribunalPhase.FalsoBote, t.Phase);
            t.Tick(SerpentTribunal.FakeStrikeSeconds + 0.01f);
            Assert.AreEqual(TribunalPhase.Pergunta, t.Phase);
            for (int i = 2; i < 5; i++) Answer(t, PassAnswers[i]);
            Assert.AreEqual(TribunalPhase.Aprovado, t.Phase);
        }

        [Test]
        public void Tribunal_HostileInputDuringFakeStrike_Fails()
        {
            var t = new SerpentTribunal(); t.Begin(true, 2);
            Answer(t, "q1_b"); Answer(t, "q2_b");
            t.ReportHostileInput();
            Assert.AreEqual(TribunalPhase.Reprovado, t.Phase);
            Assert.AreEqual(TribunalFailReason.HostilidadeNoFalsoBote, t.FailReason);
        }

        [Test]
        public void Tribunal_HiddenPrerequisites_TimerAndHypocrisy()
        {
            var noReq = new SerpentTribunal(); noReq.Begin(false, 1);
            Answer(noReq, "q1_b"); Answer(noReq, "q2_b"); noReq.Tick(SerpentTribunal.FakeStrikeSeconds + 0.01f); Answer(noReq, "q3_a");
            Assert.IsFalse(noReq.CurrentRoundHasReachableCorrect(), "sem 2 inscrições a resposta certa da q4 não aparece");
            noReq.Answer(noReq.VisibleOptions()[0].Id);
            Assert.AreEqual(TribunalFailReason.PreRequisitoOcultoAusente, noReq.FailReason);

            var slow = new SerpentTribunal(); slow.Begin(true, 3);
            Assert.That(SerpentTribunal.QuestionSeconds, Is.InRange(12f, 15f));
            slow.Tick(SerpentTribunal.QuestionSeconds + 0.1f);
            Assert.AreEqual(TribunalFailReason.TempoEsgotado, slow.FailReason);

            var hyp = new SerpentTribunal(); hyp.Begin(true, 3);
            Answer(hyp, "q1_b"); Answer(hyp, "q2_a");
            Assert.AreEqual(TribunalPhase.Reprovado, hyp.Phase, "\"nunca lutamos\" = hipocrisia");
        }

        // ------------------------------------------------------------ nado (Aquatic2D)
        [Test]
        public void Swim_AccelCapDragSink()
        {
            var s = new Aquatic2DLocomotion();
            for (int i = 0; i < 120; i++) s.Tick(1f / 60f, 1f, 0f, false);
            Assert.That(s.Speed, Is.LessThanOrEqualTo(Aquatic2DParams.MaxSpeed + 0.01f));
            Assert.That(s.VelX, Is.GreaterThan(Aquatic2DParams.MaxSpeed * 0.9f));
            float v0 = s.VelX;
            for (int i = 0; i < 15; i++) s.Tick(1f / 60f, 0f, 0f, false); // 0,25 s de deslize
            Assert.That(s.VelX, Is.LessThan(v0 * 0.5f)); Assert.That(s.VelX, Is.GreaterThan(0f));
            for (int i = 0; i < 300; i++) s.Tick(1f / 60f, 0f, 0f, false);
            Assert.That(s.VelY, Is.EqualTo(Aquatic2DParams.SinkSpeed).Within(0.05f), "afunda suave");
            Assert.That(s.YawDegrees, Is.EqualTo(90f).Within(0.5f));
            for (int i = 0; i < 30; i++) s.Tick(1f / 60f, -1f, 0f, false);
            Assert.That(s.YawDegrees, Is.EqualTo(-90f).Within(1f), "giro ±90° com lerp ~0,12 s");
        }

        [Test]
        public void Swim_ImpulsePauseRestoreThermalKnockback()
        {
            var s = new Aquatic2DLocomotion();
            s.Tick(0.016f, 0f, 0f, true);
            Assert.AreEqual(1, s.StrokeCount);
            Assert.That(s.VelY, Is.GreaterThan(Aquatic2DParams.SwimImpulse * 0.9f));
            s.Tick(0.016f, 0f, 0f, true);
            Assert.AreEqual(1, s.StrokeCount, "recarga da braçada");
            s.VelX = 6f; s.VelY = 2f;
            s.Pause();
            Assert.AreEqual(0f, s.Speed);
            s.Tick(1f, 1f, 1f, true);
            Assert.AreEqual(0f, s.Speed, "pausado não move");
            s.Resume();
            Assert.That(s.VelX, Is.EqualTo(6f * 0.3f).Within(1e-4)); Assert.That(s.VelY, Is.EqualTo(2f * 0.3f).Within(1e-4));
            var c = new Aquatic2DLocomotion();
            for (int i = 0; i < 90; i++) c.Tick(1f / 60f, 0f, 1f, false, 0f, Aquatic2DParams.ThermalForce);
            Assert.That(c.VelY, Is.GreaterThan(Aquatic2DParams.MaxSpeed), "nadando junto da corrente termal passa do limite de nado");
            Assert.That(c.Speed, Is.LessThanOrEqualTo(Aquatic2DParams.CurrentSpeedCap + 0.01f));
            var k = new Aquatic2DLocomotion(); k.OnHeavyHitLanded();
            Assert.That(k.VelX, Is.EqualTo(-Aquatic2DParams.HeavyHitRecoil).Within(1e-4), "olhando para a direita, recua para a esquerda");
        }

        [Test]
        public void Swim_BreadcrumbsDelayAllies()
        {
            var trail = new AquaticBreadcrumbTrail();
            for (int i = 0; i <= 100; i++) trail.Record(0.01f, i * 0.1f, 0f);
            Assert.IsTrue(trail.Sample(0.4f, out float ax, out _));
            Assert.IsTrue(trail.Sample(0.8f, out float vx, out _));
            Assert.That(ax, Is.EqualTo(6f).Within(0.15f)); Assert.That(vx, Is.EqualTo(2f).Within(0.15f));
        }

        // ------------------------------------------------------------ labirinto / slimes / parede
        [Test]
        public void Labyrinth_BossReachable_SecretNeedsWall_FourChestsUniqueIds()
        {
            int er = 1, ec = 2;
            Assert.IsTrue(VaelMoraAbyssLabyrinth.IsReachable(ec, er, 58, 12, false), "boss alcançável sem quebrar a parede");
            var markers = VaelMoraAbyssLabyrinth.Markers();
            var chests = markers.Where(m => m.Kind == AbyssMarkerKind.BauDeReliquia).ToList();
            Assert.AreEqual(4, chests.Count);
            Assert.AreEqual(4, chests.Select(c => c.Id).Distinct().Count());
            var secret = chests.First(c => c.Id == VaelMoraAbyssLabyrinth.Chests[2].Id);
            Assert.IsFalse(VaelMoraAbyssLabyrinth.IsReachable(ec, er, secret.Col, secret.Row, false));
            Assert.IsTrue(VaelMoraAbyssLabyrinth.IsReachable(ec, er, secret.Col, secret.Row, true));
            Assert.AreEqual(1, markers.Count(m => m.Kind == AbyssMarkerKind.AncoraDeLuz));
            Assert.That(markers.Count(m => m.Kind == AbyssMarkerKind.SlimeDivisorMeduso), Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Slimes_DivisorSplitsAtHalf_AcidCloudOnDeath_SpineFires()
        {
            var d = Slime2DBrain.Create(VaelMoraMobKind.SlimeDivisorMeduso, 0, 0);
            d.TakeDamage(d.MaxHp / 2 + 1);
            Assert.IsTrue(d.Invulnerable);
            Assert.AreEqual(0, d.TakeDamage(50), "0,4 s invulnerável");
            d.Tick(Slime2DBrain.SplitContractSeconds + 0.01f, 50, 50, null, null, null);
            Assert.AreEqual(2, d.SpawnedMinis.Count);
            Assert.That(d.SpawnedMinis[0].Vx, Is.EqualTo(-Slime2DBrain.SplitPushSpeed)); Assert.That(d.SpawnedMinis[1].Vx, Is.EqualTo(Slime2DBrain.SplitPushSpeed));
            var a = Slime2DBrain.Create(VaelMoraMobKind.SlimeAcidoComum, 0, 0);
            a.TakeDamage(10000);
            Assert.That(a.AcidCloudRemaining, Is.EqualTo(Slime2DBrain.AcidCloudSeconds).Within(1e-4));
            var s = Slime2DBrain.Create(VaelMoraMobKind.SlimeEspinhoCristal, 0, 0);
            s.Tick(0.1f, 5, 0, (x0, y0, x1, y1) => true, null, null);
            Assert.AreEqual(SlimeAiState.Telegrafando, s.State);
            s.Tick(Slime2DBrain.SpineTelegraph + 0.01f, 5, 0, (x0, y0, x1, y1) => true, null, null);
            Assert.That(s.Shards.Count, Is.InRange(1, 3));
            var common = Slime2DBrain.Create(VaelMoraMobKind.SlimeAcidoComum, 0, 0);
            common.Tick(0.1f, 5, 0, (x0, y0, x1, y1) => false, null, null);
            Assert.AreNotEqual(SlimeAiState.Telegrafando, common.State, "sem linha de visão não investe");
            common.Tick(0.1f, 5, 0, (x0, y0, x1, y1) => true, null, (x, y) => true);
            Assert.AreNotEqual(SlimeAiState.Telegrafando, common.State, "na aura da Âncora o slime não ataca");
        }

        [Test]
        public void Wall_OnlyHeavyStaggerExplosionCount()
        {
            var w = new BreakableCrystalWall();
            Assert.IsFalse(w.Hit(BreakableCrystalWall.HitKind.Leve));
            Assert.AreEqual(0, w.Hits, "golpe leve não conta");
            Assert.IsFalse(w.Hit(BreakableCrystalWall.HitKind.Pesado));
            Assert.AreEqual(1, w.Hits);
            Assert.IsTrue(w.Hit(BreakableCrystalWall.HitKind.Explosao), "explosão vale 2 → 3 golpes = quebra");
            Assert.IsTrue(w.Broken);
            var w2 = new BreakableCrystalWall();
            w2.Hit(BreakableCrystalWall.HitKind.Pesado); w2.Hit(BreakableCrystalWall.HitKind.Stagger);
            Assert.IsTrue(w2.Hit(BreakableCrystalWall.HitKind.Pesado), "3 golpes pesados/stagger quebram");
        }

        [Test]
        public void TreeMobs_ShieldFlankOrHeavy_BrotoFuse()
        {
            int heavy = 0; bool broken = false;
            Assert.AreEqual(15, TreeMobRules.ApplyShieldTrunkDamage(100, 10f, false, ref heavy, ref broken));
            Assert.AreEqual(100, TreeMobRules.ApplyShieldTrunkDamage(100, 120f, false, ref heavy, ref broken), "flanco");
            TreeMobRules.ApplyShieldTrunkDamage(100, 0f, true, ref heavy, ref broken);
            TreeMobRules.ApplyShieldTrunkDamage(100, 0f, true, ref heavy, ref broken);
            Assert.IsTrue(broken);
            float fuse = 0f;
            Assert.IsFalse(TreeMobRules.TickBrotoFuse(ref fuse, 1f, true, false));
            Assert.IsFalse(TreeMobRules.TickBrotoFuse(ref fuse, 0.1f, true, true), "interrompido");
            Assert.AreEqual(0f, fuse);
        }

        // ------------------------------------------------------------ banter / prismas / save / catálogo
        [Test]
        public void Banter_NonBlocking_GlobalCooldown_IdleTrigger()
        {
            var b = new VaelMoraBanterDirector();
            Assert.IsTrue(b.Fire(BanterTrigger.BosqueDeVidro));
            Assert.IsNotNull(b.Current);
            Assert.IsFalse(b.Fire(BanterTrigger.RuinasAfundadas), "uma conversa por vez");
            for (int i = 0; i < 400; i++) b.Tick(0.1f, VaelMoraZone.None, true, false, false);
            Assert.IsNull(b.Current);
            int groups = VaelMoraDialogueCatalog.Banters.Count(x => x.Trigger == BanterTrigger.BosqueDeVidro);
            for (int g = 1; g < groups; g++) // cada grupo do Bosque toca uma única vez
            {
                Assert.IsTrue(b.Fire(BanterTrigger.BosqueDeVidro), "próximo grupo do Bosque");
                for (int i = 0; i < 400; i++) b.Tick(0.1f, VaelMoraZone.None, true, false, false);
            }
            Assert.IsFalse(b.Fire(BanterTrigger.BosqueDeVidro), "não repete");
            b.Suspended = true; Assert.IsFalse(b.Fire(BanterTrigger.RuinasAfundadas)); b.Suspended = false;
            for (int i = 0; i < 500; i++) b.Tick(0.1f, VaelMoraZone.None, false, false, false);
            Assert.IsTrue(b.HasPlayed(VaelMoraDialogueCatalog.Banters.First(x => x.Trigger == BanterTrigger.ParadoTempoDemais).Id));
        }

        [Test]
        public void RuinsPrisms_SolutionSolves()
        {
            var p = new RuinsPrismPuzzle();
            for (int i = 0; i < 3; i++) for (int k = 0; k < RuinsPrismPuzzle.Solution[i]; k++) p.Rotate(i);
            Assert.IsTrue(p.Solved);
        }

        [Test]
        public void Progress_SaveRoundTrip()
        {
            var pr = new VaelMoraProgress();
            pr.ActivateScanner(); pr.ApplyTempleSolved();
            pr.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.VencidoEmCombate);
            pr.InscriptionsRead.Add("insc_ruinas_corte"); pr.MarkChestOpened("vm_abyss_chest_secreto"); pr.LastAnchorId = "vm_abyss_anchor";
            var back = VaelMoraProgress.FromSaveString(pr.ToSaveString());
            Assert.IsTrue(back.ScannerOutpostActivated && back.TempleSolved && back.HasMemoriaIntactaAnu && back.EastBridgeShortcutOpen && back.HasAcidImmunity);
            Assert.AreEqual(GuardianOutcome.VencidoEmCombate, back.Serpente);
            Assert.IsTrue(back.InscriptionsRead.Contains("insc_ruinas_corte"));
            Assert.IsTrue(back.IsChestOpened("vm_abyss_chest_secreto"));
            Assert.AreEqual("vm_abyss_anchor", back.LastAnchorId);
        }

        [Test]
        public void Items_RegisteredInCatalog_GenesisCrystalIsHookOnly()
        {
            foreach (var id in new[] { VaelMoraIds.AnelDimensionalItemId, VaelMoraIds.MemoriaIntactaAnuItemId, VaelMoraIds.ChaveGiganteArvoreItemId, VaelMoraIds.ChaveSerpenteItemId,
                         VaelMoraIds.ChaveSlimeItemId, VaelMoraIds.NucleoCascaDeVidroItemId, VaelMoraIds.EscamaTrifasicaItemId, VaelMoraIds.AmostraPlasmaEstelarItemId,
                         VaelMoraIds.CristalCianoItemId, VaelMoraIds.AmuletoCorrenteAbissalItemId })
                Assert.IsNotNull(ItemCatalog.Get(id), id);
            foreach (var c in VaelMoraAbyssLabyrinth.Chests) foreach (var r in c.RewardItemIds) Assert.IsNotNull(ItemCatalog.Get(r), r);
            foreach (var r in VaelMoraSceneRuntimeController.ChestRewards("vm_chest_ruinas_prisma")) Assert.IsNotNull(ItemCatalog.Get(r), r);
        }

        [Test]
        public void Dialogue_AllLinesHavePtAndEn_UiKeysResolve()
        {
            foreach (var l in VaelMoraDialogueCatalog.AllLines())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(l.TextPt), l.Key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(l.TextEn), l.Key);
            }
            Assert.AreEqual("Mergulhar", VaelMoraDialogueCatalog.UiText("vaelmora.ui.dive", GameLanguage.BR));
            Assert.AreEqual("Dive", VaelMoraDialogueCatalog.UiText("vaelmora.ui.dive", GameLanguage.EN));
        }

        [Test]
        public void AssetSlots_FallbacksExistInRepo_MarkdownListsAll()
        {
            string assets = Application.dataPath;
            foreach (var s in VaelMoraAssetSlots.All)
            {
                if (s.Fallback == VaelMoraAssetSlots.Procedural) continue;
                bool ok = Directory.GetFiles(Path.Combine(assets, "Resources", Path.GetDirectoryName(s.Fallback)), Path.GetFileName(s.Fallback) + ".*").Any(f => !f.EndsWith(".meta"));
                Assert.IsTrue(ok, s.Id + " → " + s.Fallback);
            }
            var md = VaelMoraAssetSlots.ToMarkdown();
            foreach (var s in VaelMoraAssetSlots.All) StringAssert.Contains(s.Id, md);
        }

        // ------------------------------------------------------------ apresentação (sem Play)
        [Test]
        public void World_BuildsAllZonesLayersAndLabyrinth()
        {
            var root = new GameObject("VM_Test_Root");
            try
            {
                var w = VaelMoraWorldBuilder.Build(root.transform);
                Assert.IsNotNull(w.LayerPassado); Assert.IsNotNull(w.LayerPresente);
                Assert.AreEqual("Layer_Passado", w.LayerPassado.name); Assert.AreEqual("Layer_Presente", w.LayerPresente.name);
                Assert.IsFalse(w.LayerPassado.gameObject.activeSelf, "começa no Presente");
                Assert.AreEqual(3, w.KeySocketGlows.Count);
                Assert.AreEqual(4, w.SlimeChamberCrystals.Count);
                Assert.Greater(w.AbyssWallPieces.Count, 0);
                Assert.IsFalse(w.EastBridge.gameObject.activeSelf, "atalho leste só depois do Templo");
                Assert.Greater(w.PastSolids.Count, 0); Assert.Greater(w.PresentFloors.Count, 0);
                var rig = w.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                Assert.IsNotNull(rig); Assert.AreEqual(3, rig.Heads.Length);
                // Covil: ZERO mobs no caminho/arena da Serpente
                Assert.AreEqual(0, w.SerpentRoot.parent.GetComponentsInChildren<VaelMoraMobSpawn>(true).Length);
                // Labirinto: só colisores de caixa no plano médio jogável
                var mid = w.LabyrinthRoot.Find("Midground_Playable_BoxColliders");
                Assert.IsTrue(mid.GetComponentsInChildren<Collider>(true).All(c => c is BoxCollider));
                Assert.AreEqual(0, w.LabyrinthRoot.Find("Foreground_NoCollision").GetComponentsInChildren<Collider>(true).Length);
                var mobs = w.GetComponentsInChildren<VaelMoraMobSpawn>(true);
                Assert.AreEqual(3, new[] { VaelMoraMobKind.SlimeAcidoComum, VaelMoraMobKind.SlimeEspinhoCristal, VaelMoraMobKind.SlimeDivisorMeduso }.Count(k => mobs.Any(m => m.Kind == k)), "3 variantes de slime");
                Assert.AreEqual(3, new[] { VaelMoraMobKind.BrotoDeVidro, VaelMoraMobKind.TroncoEscudo, VaelMoraMobKind.FlorEsporoTecelaDeRaiz }.Count(k => mobs.Any(m => m.Kind == k)), "3 variantes de árvore");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void VoronoiCookie_IsTileableTexture()
        {
            var t = VaelMoraSceneRuntimeController.VoronoiCookie(1, 2.4f);
            Assert.AreEqual(TextureWrapMode.Repeat, t.wrapMode);
            Assert.AreEqual(128, t.width);
            Object.DestroyImmediate(t);
        }
    }
}
