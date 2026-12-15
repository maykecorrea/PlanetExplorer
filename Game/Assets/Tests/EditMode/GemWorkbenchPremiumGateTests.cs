using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Regra Premium do engaste (Dez/2026): engastar/remover/fundir gemas pelo menu em qualquer lugar é só
    /// para Premium; jogadores normais fazem isso apenas no Anão. Espelho no servidor (gem_sockets.mjs).
    /// </summary>
    public class GemWorkbenchPremiumGateTests
    {
        [SetUp]
        public void SetUp()
        {
            PlayerEntitlements.Clear("test");
            GemWorkbenchAccess.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerEntitlements.Clear("test");
            GemWorkbenchAccess.ResetForTests();
        }

        [Test]
        public void NonPremium_AtDwarf_CanSocketUnsocketAndFuse()
        {
            foreach (GemWorkbenchOperation op in Enum.GetValues(typeof(GemWorkbenchOperation)))
            {
                var d = GemWorkbenchAccess.Evaluate(false, GemWorkbenchVenue.DwarfWorkshop, op);
                Assert.IsTrue(d.Allowed, $"No Anão a operação {op} é livre para todos.");
                Assert.AreEqual(GemWorkbenchAccess.CodeOk, d.Code);
            }
        }

        [Test]
        public void NonPremium_FromMenu_IsBlockedWithPremiumCodeAndDwarfHint()
        {
            foreach (GemWorkbenchOperation op in Enum.GetValues(typeof(GemWorkbenchOperation)))
            {
                var d = GemWorkbenchAccess.Evaluate(false, GemWorkbenchVenue.MenuAnywhere, op);
                Assert.IsFalse(d.Allowed, $"Pelo menu, {op} exige Premium.");
                Assert.AreEqual(GemWorkbenchAccess.CodePremiumRequired, d.Code);
                StringAssert.Contains("Premium", d.MessagePt);
                StringAssert.Contains("Anão", d.MessagePt);
                StringAssert.Contains("Deck 02", d.MessagePt);
                StringAssert.Contains("Dwarf", d.MessageEn);
            }
        }

        [Test]
        public void Premium_FromMenuAnywhere_IsAllowed()
        {
            foreach (GemWorkbenchOperation op in Enum.GetValues(typeof(GemWorkbenchOperation)))
                Assert.IsTrue(GemWorkbenchAccess.Evaluate(true, GemWorkbenchVenue.MenuAnywhere, op).Allowed);
        }

        [Test]
        public void Check_UsesAccountEntitlement_AndExpiredPremiumLocksAgain()
        {
            Assert.IsTrue(GemWorkbenchAccess.IsMenuLocked(), "Sem login/offline = sem Premium.");
            Assert.IsFalse(GemWorkbenchAccess.Check(GemWorkbenchVenue.MenuAnywhere, GemWorkbenchOperation.Fuse).Allowed);

            var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
            PlayerEntitlements.Apply(true, "2027-01-15T00:00:00Z", "test", now);
            Assert.IsTrue(PlayerEntitlements.IsPremium);
            Assert.IsTrue(GemWorkbenchAccess.Check(GemWorkbenchVenue.MenuAnywhere, GemWorkbenchOperation.Socket).Allowed);

            PlayerEntitlements.Apply(true, "2026-12-01T00:00:00Z", "test", now);
            Assert.IsFalse(PlayerEntitlements.IsPremium, "Premium vencido não libera o menu.");
            Assert.IsFalse(GemWorkbenchAccess.Check(GemWorkbenchVenue.MenuAnywhere, GemWorkbenchOperation.Socket).Allowed);

            PlayerEntitlements.Apply(true, "", "test", now);
            Assert.IsTrue(PlayerEntitlements.IsPremium, "Premium sem validade fica ativo.");
            PlayerEntitlements.Clear();
            Assert.IsFalse(PlayerEntitlements.IsPremium, "Logout limpa o Premium.");
        }

        [Test]
        public void Entitlements_ChangedEvent_FiresOnlyOnRealChange()
        {
            int fired = 0;
            Action h = () => fired++;
            PlayerEntitlements.Changed += h;
            try
            {
                PlayerEntitlements.Apply(true, "", "test");
                PlayerEntitlements.Apply(true, "", "test");
                PlayerEntitlements.Clear();
                Assert.AreEqual(2, fired);
            }
            finally { PlayerEntitlements.Changed -= h; }
        }

        [Test]
        public void VenueIds_MatchServerContract_AndMutationIsRecorded()
        {
            Assert.AreEqual("dwarf_workshop", GemWorkbenchAccess.VenueId(GemWorkbenchVenue.DwarfWorkshop));
            Assert.AreEqual("menu", GemWorkbenchAccess.VenueId(GemWorkbenchVenue.MenuAnywhere));
            Assert.AreEqual(GemWorkbenchVenue.DwarfWorkshop, GemWorkbenchAccess.LastMutationVenue);
            GemWorkbenchAccess.RecordMutation(GemWorkbenchVenue.MenuAnywhere);
            Assert.AreEqual(GemWorkbenchVenue.MenuAnywhere, GemWorkbenchAccess.LastMutationVenue);
        }

        [Test]
        public void ServerMirror_DeclaresSamePremiumRule()
        {
            string dir = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "Server"));
            string js = Path.Combine(dir, "gem_sockets.mjs");
            if (!File.Exists(js)) Assert.Ignore("Pasta Server ausente neste checkout.");
            string src = File.ReadAllText(js);
            StringAssert.Contains("evaluateGemWorkbenchAccess", src);
            StringAssert.Contains("'dwarf_workshop'", src);
            StringAssert.Contains("'premium_required'", src);
            string schema = File.ReadAllText(Path.Combine(dir, "database_schema.sql"));
            StringAssert.Contains("is_premium", schema);
        }
    }
}
