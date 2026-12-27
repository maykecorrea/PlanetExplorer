using System;
using NUnit.Framework;
using PlanetDiscover.Core.Dream;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite 100% pura C# 9.0 (zero UnityEngine/Backend/Presentation) auto-descoberta pelo runner offline T1-A14-03.
    /// Valida as regras de ticket de retorno do Mundo dos Sonhos (correção do bug de override Deck 3) e o
    /// rastreador de combo básico de 3 passos (0 -> 1 -> 2 -> 0) com janela de reinício.
    /// </summary>
    public sealed class DreamWorldTicketAndComboCoreTests
    {
        [SetUp]
        public void SetUp()
        {
            DreamWorldState.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            DreamWorldState.ResetForTests();
        }

        [Test]
        public void DreamWorldState_End_PreservesTicket_ForNormalWake()
        {
            var ticket = DreamWorldRules.MakeTicket("Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 12.5f, 4.0f, -8.25f, 180f);
            Assert.IsTrue(ticket.IsValid);

            DreamWorldState.Begin(ticket, crystals: 4);
            Assert.IsTrue(DreamWorldState.IsDreaming);
            Assert.AreEqual(DreamTier.Lucido, DreamWorldState.Tier);
            Assert.IsTrue(DreamWorldState.Ticket.IsValid);

            DreamWorldState.End();
            Assert.IsFalse(DreamWorldState.IsDreaming);
            Assert.IsTrue(DreamWorldState.Ticket.IsValid, "End() deve preservar Ticket para o despertar normal (Wake).");
            Assert.AreEqual("Socket_L3_CaptainCabin", DreamWorldState.Ticket.CampSocketName);
            Assert.AreEqual(12.5f, DreamWorldState.Ticket.X, 0.001f);
        }

        [Test]
        public void DreamWorldState_EndAndClearTicket_InvalidatesDeck3Ticket_WithoutFiringForcedAwake()
        {
            bool forcedAwakeFired = false;
            DreamWorldState.ForcedAwake += () => forcedAwakeFired = true;

            var ticket = DreamWorldRules.MakeTicket("Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 3f, 2f, 9f, 90f);
            DreamWorldState.Begin(ticket, crystals: 7);
            Assert.IsTrue(DreamWorldState.IsDreaming);
            Assert.AreEqual(DreamTier.Pesadelo, DreamWorldState.Tier);
            Assert.IsTrue(DreamWorldState.Ticket.IsValid);

            DreamWorldState.EndAndClearTicket();
            Assert.IsFalse(DreamWorldState.IsDreaming);
            Assert.IsFalse(DreamWorldState.Ticket.IsValid, "Teletransporte direto para a Nave-Mãe precisa invalidar Ticket de Deck 3.");
            Assert.IsNull(DreamWorldState.Ticket.SceneName);
            Assert.IsNull(DreamWorldState.Ticket.CampSocketName);
            Assert.IsFalse(forcedAwakeFired, "EndAndClearTicket() não pode disparar ForcedAwake (reservado a Load de save).");
        }

        [Test]
        public void DreamWorldState_ClearTicket_WorksEvenAfterEnd_UnlikeForceAwake()
        {
            bool forcedAwakeFired = false;
            DreamWorldState.ForcedAwake += () => forcedAwakeFired = true;

            var ticket = DreamWorldRules.MakeTicket("Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 1f, 2f, 3f, 45f);
            DreamWorldState.Begin(ticket, crystals: 2);
            DreamWorldState.End();
            Assert.IsFalse(DreamWorldState.IsDreaming);
            Assert.IsTrue(DreamWorldState.Ticket.IsValid);

            // ForceAwake retorna cedo quando !IsDreaming; ClearTicket() limpa incondicionalmente.
            DreamWorldState.ForceAwake();
            Assert.IsTrue(DreamWorldState.Ticket.IsValid);

            DreamWorldState.ClearTicket();
            Assert.IsFalse(DreamWorldState.Ticket.IsValid);
            Assert.IsFalse(forcedAwakeFired);
        }

        [Test]
        public void DreamBasicComboTracker_CyclesThreeSteps_AndWrapsCleanly()
        {
            var tracker = new DreamBasicComboTracker();
            Assert.IsFalse(tracker.HasActiveCombo);
            Assert.AreEqual(0, tracker.CurrentStep);
            Assert.AreEqual(-1, tracker.LastStep);

            int s0 = tracker.Advance();
            Assert.AreEqual(0, s0);
            Assert.IsTrue(tracker.HasActiveCombo);
            Assert.AreEqual(0, tracker.CurrentStep);

            tracker.Tick(1.33f);
            int s1 = tracker.Advance();
            Assert.AreEqual(1, s1);

            tracker.Tick(1.33f);
            int s2 = tracker.Advance();
            Assert.AreEqual(2, s2);

            tracker.Tick(1.33f);
            int s3 = tracker.Advance();
            Assert.AreEqual(3, s3, "O 4º golpe deve retornar o índice 3 (Finisher).");

            tracker.Tick(1.33f);
            int s4 = tracker.Advance();
            Assert.AreEqual(0, s4, "Após o 4º golpe (índice 3), o combo básico deve voltar para o passo 0.");

            tracker.Tick(0.50f);
            Assert.AreEqual(1, tracker.Advance());
        }

        [Test]
        public void DreamBasicComboTracker_ResetsToStepZero_WhenPauseExceedsResetWindow()
        {
            var tracker = new DreamBasicComboTracker();
            Assert.AreEqual(0, tracker.Advance(2.0f));
            tracker.Tick(1.2f);
            Assert.AreEqual(1, tracker.Advance(2.0f));

            // Pausa maior que a janela de 2.0s reinicia o combo para o passo 0.
            tracker.Tick(2.05f);
            Assert.AreEqual(0, tracker.Advance(2.0f));
            Assert.AreEqual(0f, tracker.ElapsedSinceLastAttack, 0.0001f);
        }

        [Test]
        public void DreamBasicComboTracker_ResetAndEdgeCases_AreSafeAndDeterministic()
        {
            var tracker = new DreamBasicComboTracker();
            Assert.AreEqual(0, tracker.Advance());
            tracker.Tick(0.5f);
            Assert.AreEqual(1, tracker.Advance());

            tracker.Reset();
            Assert.IsFalse(tracker.HasActiveCombo);
            Assert.AreEqual(-1, tracker.LastStep);
            Assert.IsTrue(float.IsPositiveInfinity(tracker.ElapsedSinceLastAttack));

            // Tick antes de iniciar ou com dt inválido não corrompe estado
            tracker.Tick(float.NaN);
            tracker.Tick(-2.0f);
            tracker.Tick(0.5f);
            Assert.AreEqual(0, tracker.Advance());

            // Regra pura estática com entradas extremas
            Assert.AreEqual(0, DreamBasicComboTracker.ResolveNextStep(-1, 0.2f));
            Assert.AreEqual(0, DreamBasicComboTracker.ResolveNextStep(1, float.NaN));
            Assert.AreEqual(0, DreamBasicComboTracker.ResolveNextStep(1, float.PositiveInfinity));
            Assert.AreEqual(0, DreamBasicComboTracker.ResolveNextStep(1, -0.1f));
            Assert.AreEqual(0, DreamBasicComboTracker.ResolveNextStep(1, 0.5f, 2.0f, stepCount: 1));
            Assert.AreEqual(2, DreamBasicComboTracker.ResolveNextStep(1, 0.5f, resetWindowSeconds: -1f));
            Assert.AreEqual(2, DreamBasicComboTracker.ResolveNextStep(1, 0.5f, resetWindowSeconds: float.NaN));
        }

        [Test]
        public void DreamWorldRules_TierBoundaries_AndInvalidDreamInsideDreamTicket()
        {
            Assert.AreEqual(DreamTier.Errante, DreamWorldRules.TierForCrystals(0));
            Assert.AreEqual(DreamTier.Errante, DreamWorldRules.TierForCrystals(2));
            Assert.AreEqual(DreamTier.Lucido, DreamWorldRules.TierForCrystals(3));
            Assert.AreEqual(DreamTier.Lucido, DreamWorldRules.TierForCrystals(6));
            Assert.AreEqual(DreamTier.Pesadelo, DreamWorldRules.TierForCrystals(7));
            Assert.IsTrue(DreamWorldRules.ShowsNightmareFissures(6));
            Assert.IsFalse(DreamWorldRules.ShowsNightmareFissures(5));
            Assert.IsTrue(DreamWorldRules.CombatEnabled(DreamTier.Pesadelo));
            Assert.IsFalse(DreamWorldRules.CombatEnabled(DreamTier.Lucido));

            var selfTicket = DreamWorldRules.MakeTicket(DreamWorldRules.SceneName, "dream_errante", "Camp", 0f, 0f, 0f, 0f);
            Assert.IsFalse(selfTicket.IsValid, "Não é permitido abrir sonho dentro de Scene_DreamWorld.");
        }
    }
}
