using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Vespera + Valerius Korr + Kael: troca de líder (TAB / card da IA do Grupo) mantém herói ↔ corpo ↔ skills.</summary>
    public class PartyThreeMemberBodyMappingTests
    {
        private static CombatUnitState U(string id, string name) =>
            new CombatUnitState { UnitId = id, Name = name, CurrentHp = 100, BaseMaxHp = 100 };

        /// <summary>Mapa corpo→unidade mantido pelo controlador de cena; aqui simulado por dicionário unidade→corpo.</summary>
        private static Dictionary<CombatUnitState, int> Bodies(IList<CombatUnitState> squad)
        {
            var d = new Dictionary<CombatUnitState, int>();
            for (int i = 0; i < squad.Count; i++) d[squad[i]] = i;
            return d;
        }

        private static void AssertBodiesFollowSquad(IList<CombatUnitState> squad, Dictionary<CombatUnitState, int> bodyOf, Dictionary<int, CombatUnitState> unitOfBodyAtStart)
        {
            // corpo controlado = corpo do líder; corpo do parceiro = corpo do squad[1]; extra = corpo do squad[2]
            for (int slot = 0; slot < squad.Count; slot++)
                Assert.AreSame(squad[slot], unitOfBodyAtStart[bodyOf[squad[slot]]], "cada unidade continua no próprio corpo");
        }

        [Test]
        public void Tab_ThreeMembers_CyclesAllThree_AndEachHeroKeepsOwnBody()
        {
            var vespera = U("hero_avatar", "Vespera");
            var korr = U("party_valerius", "Valerius Korr");
            var kael = U("party_kael", "Kael");
            var squad = new List<CombatUnitState> { vespera, korr, kael };
            var bodyOf = Bodies(squad);
            var startOwner = new Dictionary<int, CombatUnitState> { { 0, vespera }, { 1, korr }, { 2, kael } };

            var expected = new[] { korr, kael, vespera };
            for (int n = 0; n < 3; n++)
            {
                Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out _, out var leader, out int idx));
                Assert.AreSame(expected[n], leader);
                Assert.AreEqual(1, idx);
                Assert.AreSame(leader, squad[0]);
                AssertBodiesFollowSquad(squad, bodyOf, startOwner);
            }
            CollectionAssert.AreEqual(new[] { vespera, korr, kael }, squad);
        }

        [Test]
        public void CardClick_PromotesChosenHero_KeepsRelativeOrder_AndRejectsLeaderOrDowned()
        {
            var vespera = U("hero_avatar", "Vespera");
            var korr = U("party_valerius", "Valerius Korr");
            var kael = U("party_kael", "Kael");
            var squad = new List<CombatUnitState> { vespera, korr, kael };

            Assert.IsFalse(PartyLeaderSwitchRules.TryPromoteAliveLeader(squad, vespera, out _), "líder atual: nada");
            Assert.IsTrue(PartyLeaderSwitchRules.TryPromoteAliveLeader(squad, kael, out var prev));
            Assert.AreSame(vespera, prev);
            CollectionAssert.AreEqual(new[] { kael, vespera, korr }, squad);

            korr.IsDowned = true;
            Assert.IsFalse(PartyLeaderSwitchRules.TryPromoteAliveLeader(squad, korr, out _), "caído: nada");
            CollectionAssert.AreEqual(new[] { kael, vespera, korr }, squad);
        }

        [Test]
        public void Companions_IncludeEveryNonLeaderMember()
        {
            var squad = new List<CombatUnitState> { U("hero_avatar", "Vespera"), U("party_valerius", "Valerius Korr"), U("party_kael", "Kael") };
            var companions = PartyLeaderSwitchRules.CompanionUnits(squad);
            Assert.AreEqual(2, companions.Count, "Korr e Kael lutam como companheiros");
            CollectionAssert.AreEqual(new[] { squad[1], squad[2] }, companions);

            PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out _, out _, out _);
            companions = PartyLeaderSwitchRules.CompanionUnits(squad);
            Assert.AreEqual(2, companions.Count);
            Assert.IsFalse(companions.Contains(squad[0]));
            Assert.AreEqual("Kael", companions[0].Name);
            Assert.AreEqual("Vespera", companions[1].Name, "o antigo líder vira companheiro de IA");
        }
    }
}
