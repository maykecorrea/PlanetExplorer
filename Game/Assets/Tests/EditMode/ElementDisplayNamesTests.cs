using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class ElementDisplayNamesTests
    {
        [TestCase(ElementType.Water, "Água")]
        [TestCase(ElementType.Fire, "Fogo")]
        [TestCase(ElementType.Earth, "Terra")]
        [TestCase(ElementType.Wind, "Ar")]
        [TestCase(ElementType.Light, "Luz")]
        [TestCase(ElementType.Dark, "Trevas")]
        [TestCase(ElementType.Lightning, "Raio")]
        [TestCase(ElementType.Ice, "Gelo")]
        [TestCase(ElementType.Cosmic, "Cósmico")]
        [TestCase(ElementType.Physical, "Físico")]
        public void Enum_ShowsPtBr(ElementType e, string expected)
        {
            Assert.AreEqual(expected, ElementDisplayNames.Pt(e));
            Assert.AreEqual(expected, SkillTooltipFormatter.ElementName(e), "tooltip usa o mesmo mapa");
        }

        [Test]
        public void EveryElementType_HasPtBrName_AndIdStaysEnglish()
        {
            foreach (ElementType e in Enum.GetValues(typeof(ElementType)))
            {
                Assert.AreNotEqual(e.ToString(), ElementDisplayNames.Pt(e), "sem tradução: " + e);
                Assert.IsTrue(Enum.TryParse(e.ToString(), out ElementType back) && back == e, "ID interno inalterado");
            }
        }

        [Test]
        public void StringIds_AreCaseInsensitive_AndUnknownPassesThrough()
        {
            Assert.AreEqual("Ar", ElementDisplayNames.Pt("air"));
            Assert.AreEqual("Veneno", ElementDisplayNames.Pt("Poison"));
            Assert.AreEqual("Éter", ElementDisplayNames.Pt("AETHER"));
            Assert.AreEqual("Raio", ElementDisplayNames.Pt("Thunder"));
            Assert.AreEqual("xyz", ElementDisplayNames.Pt("xyz"));
            Assert.AreEqual("", ElementDisplayNames.Pt((string)null));
        }

        [Test]
        public void Bestiary_TextsHaveNoEnglishElementNames()
        {
            MonsterBestiaryCodex.EnsureInitialized();
            foreach (var m in MonsterBestiaryCodex.AllMonsters)
            {
                StringAssert.StartsWith("Nv. ", m.LevelRangeLabel);
                string strong = ElementDisplayNames.Pt(m.StrongElement), weak = ElementDisplayNames.Pt(m.WeakElement);
                Assert.AreNotEqual(m.StrongElement.ToString(), strong);
                Assert.AreNotEqual(m.WeakElement.ToString(), weak);
            }
        }
    }
}
