using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes Core (Zero UnityEngine) para o contrato oficial do Ato I do Cosmos ("Proteger a Nave-Mãe"):
    /// meta de 10 abates pessoais do jogador, vida/escudo reais da Nave-Mãe e esquadrão hostil de 10 naves.
    /// </summary>
    public sealed class CosmicAct1MothershipDefenseCoreTests
    {
        [Test]
        public void Act1_IsConfiguredForMothershipDefense_With10KillsAndRealStats()
        {
            var act1 = CosmicStoryCampaignCatalog.GetAct(CosmicStoryCampaignCatalog.Act1Id);
            Assert.IsNotNull(act1);
            Assert.IsTrue(act1.ProtectMothershipObjective, "Ato I deve ativar objetivo de defesa da Nave-Mãe.");
            Assert.AreEqual(10, act1.RequiredPlayerKills, "Ato I deve exigir 10 abates pessoais do jogador.");
            Assert.Greater(act1.MothershipMaxHp, 1000f, "Nave-Mãe deve ter casco/vida real durante a defesa.");
            Assert.Greater(act1.MothershipMaxShield, 500f, "Nave-Mãe deve ter escudo real durante a defesa.");
            Assert.AreEqual(10, CosmicStoryCampaignCatalog.GetTotalHostileShipsInAct(act1), "Onda inicial do Ato I deve somar 10 naves hostis.");
            Assert.IsNotNull(act1.Waves);
            Assert.GreaterOrEqual(act1.Waves.Count, 1);
            Assert.GreaterOrEqual(act1.InitialAlliedTeam.Count, 1);
        }

        [Test]
        public void Acts2To6_KeepNonMothershipDefenseFlag()
        {
            var acts = CosmicStoryCampaignCatalog.GetAllActs();
            Assert.AreEqual(6, acts.Count);
            for (int i = 1; i < acts.Count; i++)
            {
                Assert.IsFalse(acts[i].ProtectMothershipObjective, $"Ato {acts[i].ActNumber} não deve herdar o objetivo exclusivo do Ato I.");
            }
        }
    }
}
