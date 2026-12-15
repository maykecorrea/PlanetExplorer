using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class UniqueHeroClassCatalogTests
    {
        [Test]
        public void EveryUniqueHeroHasOwnOfficialPortraitAndUniqueKey()
        {
            var keys = new HashSet<string>();
            var portraits = new HashSet<string>();
            foreach (var e in UniqueHeroClassCatalog.All)
            {
                Assert.IsTrue(keys.Add(e.HeroKey), "HeroKey duplicada: " + e.HeroKey);
                Assert.IsNotNull(e.PortraitAssetName, "Sem retrato oficial: " + e.HeroKey);
                Assert.IsTrue(portraits.Add(e.PortraitAssetName), "Retrato repetido: " + e.PortraitAssetName);
            }
            Assert.AreEqual(0, UniqueHeroClassCatalog.EntriesWithoutOwnArt().Count);
        }

        [Test]
        public void ProtagonistLineIsHerdeiroDeAnu_AndLegendariesResolveLore()
        {
            Assert.AreEqual("Herdeiro de ANU", UniqueHeroClassCatalog.Get("kael").ClassName);
            Assert.AreEqual("Herdeiro de ANU", UniqueHeroClassCatalog.Get("aelira").ClassName);
            var valerius = UniqueHeroClassCatalog.Get("valerius_korr");
            Assert.IsFalse(string.IsNullOrEmpty(UniqueHeroClassCatalog.LoreLine(valerius)));
            Assert.IsTrue(UniqueHeroClassCatalog.IsRecruited(valerius, new List<string> { "grao_arquiteto_lamina" }));
            Assert.IsFalse(UniqueHeroClassCatalog.IsRecruited(valerius, new List<string>()));
            Assert.IsTrue(UniqueHeroClassCatalog.IsRecruited(UniqueHeroClassCatalog.Get("noxian_vaelor"), new List<string> { "gemeos_anomalia" }));
        }
    }
}
