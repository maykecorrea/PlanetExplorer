using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Líder controlado morre: controle passa ao próximo vivo; só é derrota quando todos caíram.</summary>
    public class PartyLeaderDeathHandoffTests
    {
        private static CombatUnitState U(string id, string name) =>
            new CombatUnitState { UnitId = id, Name = name, CurrentHp = 100, BaseMaxHp = 100 };

        private static void Kill(CombatUnitState u) { u.CurrentHp = 0; u.IsDowned = true; }

        [Test]
        public void LeaderDies_ControlGoesToNextAlive_DeadLeaderBecomesDownedCompanion()
        {
            var vespera = U("hero_avatar", "Vespera");
            var korr = U("party_valerius", "Valerius Korr");
            var kael = U("party_kael", "Kael");
            var squad = new List<CombatUnitState> { vespera, korr, kael };
            Kill(vespera);

            Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out var prev, out var next, out _));
            Assert.AreSame(vespera, prev);
            Assert.AreSame(korr, next);
            Assert.AreSame(korr, squad[0]);
            Assert.IsTrue(squad.Contains(vespera), "o morto continua no grupo, caído");
            Assert.IsTrue(vespera.IsDowned);
        }

        [Test]
        public void LeaderDies_NextIsDowned_SkipsToAlive_AndAllDeadMeansDefeat()
        {
            var a = U("a", "A"); var b = U("b", "B"); var c = U("c", "C");
            var squad = new List<CombatUnitState> { a, b, c };
            Kill(a); Kill(b);
            Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out _, out var next, out _));
            Assert.AreSame(c, next);

            Kill(c);
            Assert.IsFalse(PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out _, out _, out _), "todos mortos: derrota");
        }

        [Test]
        public void SwitchingToDeadMember_IsBlocked()
        {
            var a = U("a", "A"); var b = U("b", "B"); var c = U("c", "C");
            var squad = new List<CombatUnitState> { a, b, c };
            Kill(b);
            Assert.IsFalse(PartyLeaderSwitchRules.TryPromoteAliveLeader(squad, b, out _), "card de membro morto não assume");
            Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out _, out var next, out _));
            Assert.AreSame(c, next, "TAB pula o morto");
        }
    }
}
