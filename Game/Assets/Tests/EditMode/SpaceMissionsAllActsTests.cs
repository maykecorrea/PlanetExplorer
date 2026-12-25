using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite EditMode (Core puro, zero UnityEngine) para o Pilar 3 — Missões Espaciais:
    /// Atos Cósmicos I-X, regressão anti-derrota frame-1 do Ato IX, mecânicas exclusivas II-X,
    /// contratos/eventos espaciais (SpaceBountyAndEventSystem) e invariantes do Atlas Estelar.
    /// </summary>
    public sealed class SpaceMissionsAllActsTests
    {
        [Test]
        public void CosmicStoryCatalog_PreservesSixBaseActs_AndExposesTenWithExtended()
        {
            var baseActs = CosmicStoryCampaignCatalog.GetAllActs();
            var extendedActs = CosmicStoryCampaignCatalog.GetExtendedActs();
            var allActs = CosmicStoryCampaignCatalog.GetAllActsWithExtended();

            Assert.AreEqual(6, baseActs.Count, "GetAllActs() deve preservar exatamente os 6 atos clássicos (I-VI).");
            Assert.AreEqual(4, extendedActs.Count, "GetExtendedActs() deve conter os 4 atos estendidos (VII-X).");
            Assert.AreEqual(10, allActs.Count, "GetAllActsWithExtended() deve expor todos os 10 Atos Cósmicos (I-X).");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allActs.Count; i++)
            {
                var act = allActs[i];
                Assert.IsNotNull(act);
                Assert.AreEqual(i + 1, act.ActNumber);
                Assert.IsTrue(seenIds.Add(act.ActId), $"ActId duplicado: {act.ActId}");
                Assert.AreSame(act, CosmicStoryCampaignCatalog.GetAct(act.ActId));
                Assert.IsNotNull(act.Waves);
                Assert.GreaterOrEqual(act.Waves.Count, 1, $"{act.CodeLabel} precisa de ao menos 1 onda.");
                Assert.Greater(act.RewardSovereigns, 0, $"{act.CodeLabel} precisa de recompensa positiva em Soberanos.");
                if (i == 0)
                    Assert.IsTrue(string.IsNullOrEmpty(act.RequiredPreviousActId));
                else
                    Assert.AreEqual(allActs[i - 1].ActId, act.RequiredPreviousActId,
                        $"{act.CodeLabel} deve exigir {allActs[i - 1].CodeLabel} como pré-requisito sequencial.");
            }
        }

        [Test]
        public void CosmicActMechanics_HasValidSpecsForAllTenActs_AndPassesFrameOneSafety()
        {
            var specs = CosmicActMechanicsRules.GetAllSpecs();
            var allActs = CosmicStoryCampaignCatalog.GetAllActsWithExtended();

            Assert.AreEqual(10, specs.Count, "CosmicActMechanicsRules deve cobrir todos os 10 Atos Cósmicos (I-X).");
            for (int i = 0; i < allActs.Count; i++)
            {
                var act = allActs[i];
                Assert.IsTrue(CosmicActMechanicsRules.TryGetSpec(act.ActId, out var spec),
                    $"Spec ausente para {act.ActId}");
                Assert.AreEqual(act.ActNumber, spec.ActNumber);
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.BadgeLabelPt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.BadgeLabelEn));
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.SummaryPt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.SummaryEn));
                Assert.IsTrue(CosmicActMechanicsRules.CheckFrameOneSafe(act.ActId),
                    $"Ato {act.ActNumber} ({act.ActId}) falhou na blindagem anti-derrota frame-1!");

                var state = CosmicActMechanicsRules.CreateRuntimeState(act.ActId);
                Assert.IsFalse(state.IsDefeatConditionMet, $"Ato {act.ActNumber} não pode iniciar derrotado.");
                Assert.IsFalse(state.IsVictoryConditionMet, $"Ato {act.ActNumber} não pode iniciar vencido.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(CosmicActMechanicsRules.GetSubObjectiveProgressLabel(state, pt: true)));
            }
        }

        [Test]
        public void Act9Regression_ProtectsThreeFreightersWith12Kills_NeverDefeatsOnFrameOne()
        {
            var act9 = CosmicStoryCampaignCatalog.GetAct(CosmicStoryCampaignCatalog.Act9Id);
            Assert.IsNotNull(act9);
            Assert.IsTrue(act9.ProtectMothershipObjective, "Ato IX deve proteger o comboio de cargueiros.");
            Assert.AreEqual(12, act9.RequiredPlayerKills, "Ato IX exige 12 abates do jogador.");
            Assert.Greater(act9.MothershipMaxHp, 0f);
            Assert.Greater(act9.MothershipMaxShield, 0f);

            var spec = CosmicActMechanicsRules.GetSpec(CosmicStoryCampaignCatalog.Act9Id);
            Assert.AreEqual(CosmicActMechanicKind.CivilianFreightersAndEmpStorm, spec.Kind);
            Assert.IsTrue(spec.ProtectObjective);
            Assert.AreEqual(12, spec.RequiredPlayerKills);
            Assert.Greater(spec.ProtectedObjectiveMaxHp, 0f);
            Assert.Greater(spec.ProtectedObjectiveMaxShield, 0f);
            Assert.AreEqual(3, spec.SubObjectiveCount);
            Assert.AreEqual(180, spec.ProtectedRefugeesCount);
            Assert.IsTrue(CosmicActMechanicsRules.CheckFrameOneSafe(CosmicStoryCampaignCatalog.Act9Id));

            var state = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act9Id);
            Assert.AreEqual(3, state.ProtectedFreightersTotal);
            Assert.AreEqual(3, state.ProtectedFreightersAlive);
            Assert.AreEqual(180, state.RefugeesSaved);
            Assert.AreEqual(12, state.RequiredPlayerKills);
            Assert.Greater(state.ProtectedObjectiveHp, 0f);
            Assert.Greater(state.ProtectedObjectiveShield, 0f);
            Assert.IsFalse(state.IsDefeatConditionMet);

            // Tick inicial pequeno não pode causar derrota nem disparar EMP antes do intervalo
            var firstTick = CosmicActMechanicsRules.AdvanceTimers(state, 0.016f, isPlayerBoosting: false, isFocusFireActive: false, pt: true);
            Assert.IsFalse(state.IsDefeatConditionMet);
            Assert.IsFalse(firstTick.HazardTriggered);

            // Perder 1 cargueiro reduz refugiados para 120 mas mantém combate ativo
            Assert.IsTrue(CosmicActMechanicsRules.RegisterFreighterLost(state, 1));
            Assert.AreEqual(2, state.ProtectedFreightersAlive);
            Assert.AreEqual(120, state.RefugeesSaved);
            Assert.IsFalse(state.IsDefeatConditionMet);

            // Alcançar 12 abates vence o Ato IX
            CosmicActMechanicsRules.RegisterPlayerKill(state, 12);
            Assert.IsTrue(state.IsVictoryConditionMet);
            Assert.IsFalse(state.IsDefeatConditionMet);

            // Em instância separada, perder todos os 3 cargueiros dispara derrota
            var defeatState = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act9Id);
            CosmicActMechanicsRules.RegisterFreighterLost(defeatState, 3);
            Assert.AreEqual(0, defeatState.ProtectedFreightersAlive);
            Assert.AreEqual(0, defeatState.RefugeesSaved);
            Assert.IsTrue(defeatState.IsDefeatConditionMet);
        }

        [Test]
        public void Act2_RelayPylonsReduceDamageBy75PercentUntilAllThreeDestroyed()
        {
            var state = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act2Id);
            Assert.AreEqual(CosmicActMechanicKind.ShieldRelayPylons, state.Kind);
            Assert.AreEqual(3, state.SubObjectivesTotal);
            Assert.AreEqual(0.75f, CosmicActMechanicsRules.GetDamageReductionFactor(state), 0.001f);
            Assert.AreEqual(0.25f, CosmicActMechanicsRules.GetIncomingDamageMultiplier(state), 0.001f);

            CosmicActMechanicsRules.RegisterSubObjectiveDestroyed(state, 1);
            Assert.AreEqual(2, state.SubObjectivesAlive);
            Assert.AreEqual(0.75f, CosmicActMechanicsRules.GetDamageReductionFactor(state), 0.001f);

            CosmicActMechanicsRules.RegisterSubObjectiveDestroyed(state, 2);
            Assert.AreEqual(0, state.SubObjectivesAlive);
            Assert.AreEqual(0f, CosmicActMechanicsRules.GetDamageReductionFactor(state), 0.001f);
            Assert.AreEqual(1f, CosmicActMechanicsRules.GetIncomingDamageMultiplier(state), 0.001f);
        }

        [Test]
        public void Act6AndAct10_TransitionThroughThreeBossPhases_AndAct10CountersStasisWithFocusFire()
        {
            // Ato VI — 3 fases (100% / 65% / 30%) com escudo regenerativo e enxame
            var act6 = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act6Id);
            var spec6 = CosmicActMechanicsRules.GetSpec(CosmicStoryCampaignCatalog.Act6Id);
            Assert.AreEqual(CosmicActMechanicKind.WorldEaterThreePhases, act6.Kind);
            CollectionAssert.AreEqual(new[] { 1.0f, 0.65f, 0.30f }, spec6.BossPhaseThresholds);
            Assert.AreEqual(1, act6.BossPhase);

            Assert.AreEqual(2, CosmicActMechanicsRules.ApplyBossHpRatio(act6, 0.65f));
            Assert.AreEqual(1, act6.SwarmWavesRequested);
            Assert.AreEqual(1f, act6.BossRegenShieldRatio, 0.001f);
            Assert.AreEqual(0.40f, CosmicActMechanicsRules.GetDamageReductionFactor(act6), 0.001f);

            Assert.AreEqual(3, CosmicActMechanicsRules.ApplyBossHpRatio(act6, 0.30f));
            Assert.AreEqual(2, act6.SwarmWavesRequested);

            CosmicActMechanicsRules.ApplyBossHpRatio(act6, 0f);
            Assert.IsTrue(act6.IsVictoryConditionMet);

            // Ato X — 10 esquadrões aliados, 3 fases (100% / 66% / 33% no código atual) e contra-ataque [F1] Focus Fire
            var act10 = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act10Id);
            var spec10 = CosmicActMechanicsRules.GetSpec(CosmicStoryCampaignCatalog.Act10Id);
            Assert.AreEqual(CosmicActMechanicKind.TenHeroesCitadelStasis, act10.Kind);
            Assert.AreEqual(10, spec10.AlliedHeroSquadronCount);
            Assert.IsTrue(spec10.SupportsFocusFireCounter);
            CollectionAssert.AreEqual(new[] { 1.0f, 0.65f, 0.30f }, spec10.BossPhaseThresholds);

            Assert.AreEqual(2, CosmicActMechanicsRules.ApplyBossHpRatio(act10, 0.65f));
            Assert.IsTrue(act10.IsFocusFireCounterWindowOpen, "Transição de fase no Ato X deve abrir janela de [F1] Focus Fire.");
            Assert.Greater(CosmicActMechanicsRules.GetDamageReductionFactor(act10), 0f);

            Assert.IsTrue(CosmicActMechanicsRules.RegisterFocusFireCounter(act10));
            Assert.AreEqual(1, act10.StasisWavesCountered);
            Assert.IsFalse(act10.IsFocusFireCounterWindowOpen);
            Assert.AreEqual(0f, CosmicActMechanicsRules.GetDamageReductionFactor(act10), 0.001f);

            Assert.AreEqual(3, CosmicActMechanicsRules.ApplyBossHpRatio(act10, 0.30f));
            Assert.IsTrue(act10.IsFocusFireCounterWindowOpen);

            CosmicActMechanicsRules.ApplyBossHpRatio(act10, 0f);
            Assert.IsTrue(act10.IsVictoryConditionMet);
        }

        [Test]
        public void Act8_DualPolaritySwapsEvery18Seconds_With60PercentResonantReduction()
        {
            var state = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act8Id);
            Assert.AreEqual(CosmicActMechanicKind.DualPolarityWings, state.Kind);
            Assert.AreEqual(PolarityShieldMode.Solar, state.ActivePolarity);
            Assert.AreEqual(0.60f, CosmicActMechanicsRules.GetDamageReductionFactor(state, PolarityShieldMode.Solar), 0.001f);
            Assert.AreEqual(0f, CosmicActMechanicsRules.GetDamageReductionFactor(state, PolarityShieldMode.Shadow), 0.001f);

            // Antes de 18s não alterna
            var before = CosmicActMechanicsRules.AdvanceTimers(state, 17.5f, pt: true);
            Assert.IsFalse(before.PolaritySwapped);
            Assert.AreEqual(PolarityShieldMode.Solar, state.ActivePolarity);

            // Ao completar 18s alterna para Sombra
            var swap1 = CosmicActMechanicsRules.AdvanceTimers(state, 0.5f, pt: true);
            Assert.IsTrue(swap1.PolaritySwapped);
            Assert.AreEqual(PolarityShieldMode.Shadow, state.ActivePolarity);
            Assert.AreEqual(1, state.PolaritySwapCount);
            Assert.AreEqual(0.60f, CosmicActMechanicsRules.GetDamageReductionFactor(state, PolarityShieldMode.Shadow), 0.001f);
            Assert.AreEqual(0f, CosmicActMechanicsRules.GetDamageReductionFactor(state, PolarityShieldMode.Solar), 0.001f);

            // Mais 18s retorna para Solar
            var swap2 = CosmicActMechanicsRules.AdvanceTimers(state, 18.0f, pt: true);
            Assert.IsTrue(swap2.PolaritySwapped);
            Assert.AreEqual(PolarityShieldMode.Solar, state.ActivePolarity);
            Assert.AreEqual(2, state.PolaritySwapCount);
        }

        [Test]
        public void SpaceBounties_DeterministicFourKinds_LifecycleAntiReplayExpiryAndSectorEvent()
        {
            const int dayKey = 20261225;
            var genA = SpaceBountyAndEventSystem.GenerateSectorBounties(pilotLevel: 25, chapterOrder: 8, seedDayKey: dayKey);
            var genB = SpaceBountyAndEventSystem.GenerateSectorBounties(pilotLevel: 25, chapterOrder: 8, seedDayKey: dayKey);

            Assert.AreEqual(4, genA.Count);
            Assert.AreEqual(4, genB.Count);
            var kinds = new HashSet<SpaceBountyKind>();
            for (int i = 0; i < genA.Count; i++)
            {
                Assert.AreEqual(genA[i].BountyId, genB[i].BountyId, "Geração de bounties deve ser determinística.");
                Assert.AreEqual(genA[i].RewardSovereigns, genB[i].RewardSovereigns);
                Assert.AreEqual(genA[i].SectorPlanetId, genB[i].SectorPlanetId);
                kinds.Add(genA[i].Kind);
            }
            CollectionAssert.AreEquivalent(
                new[]
                {
                    SpaceBountyKind.CorsairHunt,
                    SpaceBountyKind.DistressBeacon,
                    SpaceBountyKind.ConvoyIntercept,
                    SpaceBountyKind.AnomalyScan
                },
                kinds);

            var board = new SpaceBountyBoardState();
            SpaceBountyAndEventSystem.RefreshBoardIfNeeded(board, pilotLevel: 25, chapterOrder: 8, seedDayKey: dayKey);
            Assert.AreEqual(4, board.AvailableBounties.Count);

            // Aceitar -> Reportar progresso -> Bloquear conclusão prematura -> Concluir -> Anti-replay
            string targetId = board.AvailableBounties[0].BountyId;
            int targetCount = Math.Max(1, board.AvailableBounties[0].TargetCount);
            int expectedSob = board.AvailableBounties[0].RewardSovereigns;

            Assert.IsTrue(SpaceBountyAndEventSystem.AcceptBounty(board, targetId, out string accErr), accErr);
            Assert.IsFalse(SpaceBountyAndEventSystem.AcceptBounty(board, targetId, out _), "Não pode aceitar 2x.");
            Assert.IsFalse(SpaceBountyAndEventSystem.CompleteBounty(board, targetId, requireTargetReached: true).Ok,
                "Não pode pagar recompensa antes de cumprir TargetCount.");

            Assert.IsTrue(SpaceBountyAndEventSystem.ReportProgress(board, targetId, targetCount, out var updated));
            Assert.AreEqual(targetCount, updated.CurrentProgress);

            var reward1 = SpaceBountyAndEventSystem.CompleteBounty(board, targetId, requireTargetReached: true);
            Assert.IsTrue(reward1.Ok);
            Assert.IsFalse(reward1.AlreadyClaimed);
            Assert.AreEqual(expectedSob, reward1.SovereignsAwarded);
            Assert.AreEqual(1, board.TotalBountiesCompleted);
            Assert.AreEqual(expectedSob, board.TotalSovereignsEarned);

            // Guarda anti-replay: segunda tentativa não paga novamente
            var reward2 = SpaceBountyAndEventSystem.CompleteBounty(board, targetId, requireTargetReached: false);
            Assert.IsFalse(reward2.Ok);
            Assert.IsTrue(reward2.AlreadyClaimed);
            Assert.AreEqual(0, reward2.SovereignsAwarded);
            Assert.AreEqual(expectedSob, board.TotalSovereignsEarned);
            Assert.IsFalse(SpaceBountyAndEventSystem.AcceptBounty(board, targetId, out _));

            // Expiração
            string expireId = board.AvailableBounties[0].BountyId;
            Assert.IsTrue(SpaceBountyAndEventSystem.AcceptBounty(board, expireId, out _));
            int expiredCount = SpaceBountyAndEventSystem.FailExpiredBounties(board, 9999f);
            Assert.AreEqual(1, expiredCount);
            Assert.IsTrue(board.ExpiredBountyIds.Contains(expireId));
            Assert.AreEqual(0, board.ActiveBounties.Count);

            // Evento ativo do setor
            var evtA = SpaceBountyAndEventSystem.GetActiveSectorEvent(chapterOrder: 8, seedDayKey: dayKey);
            var evtB = SpaceBountyAndEventSystem.GetActiveSectorEvent(chapterOrder: 8, seedDayKey: dayKey);
            Assert.IsNotNull(evtA);
            Assert.AreEqual(evtA.EventId, evtB.EventId);
            Assert.IsFalse(string.IsNullOrWhiteSpace(evtA.TitlePt));
            Assert.IsFalse(string.IsNullOrWhiteSpace(evtA.SectorPlanetId));
            Assert.GreaterOrEqual(evtA.SovereignBonusMultiplier, 1f);
            Assert.GreaterOrEqual(evtA.PilotXpBonusMultiplier, 1f);
        }

        [Test]
        public void StarGalaxyAndAtlas_PreserveElevenPlanets_IncludeChapters7To10AndCampaignWaypoints()
        {
            var galaxy = new StarGalaxySystem(7742);
            Assert.AreEqual(11, galaxy.Planets.Count, "StarGalaxySystem.Planets.Count deve permanecer exatamente 11.");

            var ch7 = StarMapAtlasRules.Describe("planet_fenda", "Fenda", false);
            Assert.AreEqual(StarMapSection.Story, ch7.Section);
            Assert.AreEqual(7, ch7.ChapterOrder);
            Assert.AreEqual("CAP. VII", ch7.ChapterLabel);

            var ch8 = StarMapAtlasRules.Describe("planet_eclipse", "Eclipse", false);
            Assert.AreEqual(StarMapSection.Story, ch8.Section);
            Assert.AreEqual(8, ch8.ChapterOrder);
            Assert.AreEqual("CAP. VIII", ch8.ChapterLabel);

            var ch10 = StarMapAtlasRules.Describe("planet_anu_core", "Coração de ANU (Endgame)", false);
            Assert.AreEqual(StarMapSection.Story, ch10.Section);
            Assert.AreEqual(10, ch10.ChapterOrder);
            Assert.AreEqual("CAP. X", ch10.ChapterLabel);

            var waypoints = StarMapAtlasRules.GetCampaignWaypoints();
            Assert.AreEqual(2, waypoints.Count);

            Assert.IsTrue(StarMapAtlasRules.TryGetCampaignWaypoint("planet_mar_nevoa", out var wp9));
            Assert.AreEqual("planet_eclipse", wp9.AnchorBodyId);
            Assert.AreEqual(CosmicStoryCampaignCatalog.Act9Id, wp9.RequiredActId);
            Assert.AreEqual("CAP. IX", wp9.ChapterLabelPt);
            Assert.IsFalse(wp9.IsEpilogue);

            Assert.IsTrue(StarMapAtlasRules.TryGetCampaignWaypoint("planet_porto_livre", out var wpEpi));
            Assert.AreEqual("planet_anu_core", wpEpi.AnchorBodyId);
            Assert.AreEqual(CosmicStoryCampaignCatalog.Act10Id, wpEpi.RequiredActId);
            Assert.AreEqual("EPÍLOGO", wpEpi.ChapterLabelPt);
            Assert.IsTrue(wpEpi.IsEpilogue);

            var prog = new CosmicStoryCampaignProgressState();
            Assert.IsFalse(StarMapAtlasRules.IsCampaignWaypointUnlocked("planet_mar_nevoa", prog));
            Assert.IsFalse(StarMapAtlasRules.IsCampaignWaypointUnlocked("planet_porto_livre", prog));

            prog.MarkActCompleted(CosmicStoryCampaignCatalog.Act9Id);
            Assert.IsTrue(StarMapAtlasRules.IsCampaignWaypointUnlocked("planet_mar_nevoa", prog));
            Assert.IsFalse(StarMapAtlasRules.IsCampaignWaypointUnlocked("planet_porto_livre", prog));

            prog.MarkActCompleted(CosmicStoryCampaignCatalog.Act10Id);
            Assert.IsTrue(StarMapAtlasRules.IsCampaignWaypointUnlocked("planet_porto_livre", prog));

            // Overload de 3 args alinhado com PlayerJourneyProgressState.IsStoryPlanetUnlockedByCosmicAct:
            var journey = new PlanetDiscover.Core.Story.PlayerJourneyProgressState();
            Assert.IsFalse(StarMapAtlasRules.IsCampaignWaypointUnlocked("planet_porto_livre", prog, journey));
            journey.Chapter10Completed = true;
            Assert.IsTrue(StarMapAtlasRules.IsCampaignWaypointUnlocked("planet_porto_livre", prog, journey));

            // Helpers ISO de seedDayKey
            Assert.AreEqual("2026-12-25", SpaceBountyAndEventSystem.FormatDayKeyIso(20261225));
            Assert.AreEqual(20261225, SpaceBountyAndEventSystem.ParseDayKeyFromIso("2026-12-25"));
            Assert.AreEqual(20261225, SpaceBountyAndEventSystem.ParseDayKeyFromIso("2026-12-25T13:30:00Z"));
            Assert.AreEqual(20261225, SpaceBountyAndEventSystem.ParseDayKeyFromIso("20261225"));

            // RegenerateProtectedObjectiveShield respeita teto e fonte única da verdade
            var act9State = CosmicActMechanicsRules.CreateRuntimeState(CosmicStoryCampaignCatalog.Act9Id);
            CosmicActMechanicsRules.ApplyProtectedObjectiveDamage(act9State, 400f);
            float regened = CosmicActMechanicsRules.RegenerateProtectedObjectiveShield(act9State, 150f);
            Assert.AreEqual(150f, regened, 0.001f);
            Assert.AreEqual(act9State.ProtectedObjectiveMaxShield - 250f, act9State.ProtectedObjectiveShield, 0.001f);
            CosmicActMechanicsRules.RegenerateProtectedObjectiveShield(act9State, 5000f);
            Assert.AreEqual(act9State.ProtectedObjectiveMaxShield, act9State.ProtectedObjectiveShield, 0.001f);
        }
    }
}
