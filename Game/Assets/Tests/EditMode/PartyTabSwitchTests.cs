using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;

namespace PlanetDiscover.Tests.EditMode
{
    public class PartyTabSwitchTests
    {
        [Test]
        public void TabSwitch_CyclesLeader_PortraitKey_AndBottomSkillBar_BetweenKaelAndValeriusKorr()
        {
            using (var session = new GameSession())
            {
                session.Chapter01Trilogy.RecruitValeriusKorrAtEastGate();
                session.EnsureValeriusKorrInPlayerSquad();

                Assert.GreaterOrEqual(session.PlayerSquad.Count, 2, "Party precisa ter Protagonista + Valerius Korr.");
                var kael = session.PlayerSquad[0];
                var valerius = session.PlayerSquad[1];
                Assert.IsTrue(PartyLeaderSwitchRules.IsProtagonistUnit(kael));
                Assert.IsFalse(PartyLeaderSwitchRules.IsProtagonistUnit(valerius));

                // Estado inicial: Kael é o líder no topo, barra tem skills do Herdeiro de ANU
                string kaelPortrait = PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(kael, session.HeroPortraitId, false);
                Assert.AreEqual(CharacterPortraitCatalog.SanitizePortraitId(session.HeroPortraitId, false), kaelPortrait);
                var kaelSkills = session.GetActiveHeroSkillBarSlots(session.PlayerSquad[0]);
                Assert.AreEqual("anu_corte_soberano", kaelSkills[0].SkillId);

                // Aperta TAB -> muda para Valerius Korr!
                Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(
                    session.PlayerSquad, out var prev1, out var next1, out _));
                Assert.AreSame(kael, prev1);
                Assert.AreSame(valerius, next1);
                Assert.AreSame(valerius, session.PlayerSquad[0]);
                Assert.AreSame(kael, session.PlayerSquad[1]);

                // Foto do topo muda para Valerius Korr
                string valeriusPortrait = PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(
                    session.PlayerSquad[0], session.HeroPortraitId, false);
                StringAssert.Contains(CharacterPortraitCatalog.ValeriusPortraitId, valeriusPortrait);

                // Barra inferior de habilidades muda para as habilidades de Valerius Korr (Grão-Arquiteto da Lâmina)
                var valeriusSkills = session.GetActiveHeroSkillBarSlots(session.PlayerSquad[0]);
                Assert.AreEqual("grao_arquiteto_lamina", valeriusSkills[0].OwnerClassId);
                Assert.IsTrue(valeriusSkills.Exists(s => s.SkillId == "leg_orl_solar_cleave"),
                    "Barra inferior deve exibir Corte Solar Supremo de Valerius Korr ao trocar com TAB.");

                // Aperta TAB de novo -> volta para Kael!
                Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(
                    session.PlayerSquad, out var prev2, out var next2, out _));
                Assert.AreSame(valerius, prev2);
                Assert.AreSame(kael, next2);
                Assert.AreSame(kael, session.PlayerSquad[0]);
            }
        }

        [Test]
        public void TabSwitch_SkipsDownedCompanions_AndCameraSpiritGlideHasSmoothBellArc()
        {
            var a = new CombatUnitState { UnitId = "hero_lead", Name = "Kael", CurrentHp = 100, BaseMaxHp = 100 };
            var b = new CombatUnitState { UnitId = "party_valerius", Name = "Valerius Korr", CurrentHp = 0, BaseMaxHp = 120, IsDowned = true };
            var c = new CombatUnitState { UnitId = "party_angelica", Name = "Angelica Solis", CurrentHp = 90, BaseMaxHp = 110 };

            var squad = new List<CombatUnitState> { a, b, c };
            Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out var prev, out var next, out _));
            Assert.AreSame(a, prev);
            Assert.AreSame(c, next, "Deve pular aliado caído (Valerius) e assumir o próximo vivo (Angelica).");
            Assert.AreSame(c, squad[0]);

            // Se todos os outros estiverem caídos, não troca
            a.IsDowned = true;
            a.CurrentHp = 0;
            Assert.IsFalse(PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out _, out _, out _));

            // Curva do Espírito da Câmera: início 0, pico suave no meio, chegada exata em 1
            PartyLeaderSwitchRules.EvaluateSpiritGlide(0f, out float e0, out float l0, out float z0);
            PartyLeaderSwitchRules.EvaluateSpiritGlide(0.5f, out float e5, out float l5, out float z5);
            PartyLeaderSwitchRules.EvaluateSpiritGlide(1f, out float e1, out float l1, out float z1);
            Assert.AreEqual(0f, e0, 0.001f);
            Assert.AreEqual(0f, l0, 0.001f);
            Assert.AreEqual(0f, z0, 0.001f);
            Assert.Greater(e5, 0.5f);
            Assert.Greater(l5, 0.5f);
            Assert.Greater(z5, 1.0f);
            Assert.AreEqual(1f, e1, 0.001f);
            Assert.AreEqual(0f, l1, 0.001f);
            Assert.AreEqual(0f, z1, 0.001f);
        }
    }
}
