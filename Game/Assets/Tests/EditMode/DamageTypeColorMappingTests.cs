using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class DamageTypeColorMappingTests
    {
        [Test]
        public void SharedPalette_MatchesResistancePanelLiterals_AndCosmicThemeMagenta()
        {
            Assert.AreEqual(ElementalColorPalette.Hex(0xFF6B35), ElementalColorPalette.Fire);
            Assert.AreEqual(ElementalColorPalette.Hex(0x52D6FF), ElementalColorPalette.Ice);
            Assert.AreEqual(ElementalColorPalette.Hex(0x7AE552), ElementalColorPalette.Poison);
            Assert.AreEqual(ElementalColorPalette.Hex(0xA77BFF), ElementalColorPalette.Lightning);
            Assert.AreEqual(ElementalColorPalette.Hex(0xE255FF), ElementalColorPalette.Cosmic);
            Assert.AreEqual(CosmicTheme.Magenta, ElementalColorPalette.Cosmic);
            Assert.AreEqual(CosmicTheme.Mana, ElementalColorPalette.Mana);
            Assert.AreEqual(ElementalColorPalette.Fire, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Fire));
            Assert.AreEqual(ElementalColorPalette.Ice, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Ice));
            Assert.AreEqual(ElementalColorPalette.Poison, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Poison));
            Assert.AreEqual(ElementalColorPalette.Lightning, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Lightning));
            Assert.AreEqual(ElementalColorPalette.Cosmic, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Cosmic));
        }

        [Test]
        public void DamagePopupColors_MapEachTypeToSharedPalette_PhysicalIsWhiteOnly()
        {
            Assert.AreEqual(ElementalColorPalette.Physical, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Physical));
            Assert.AreEqual(Color.white, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Physical));
            Assert.AreEqual(ElementalColorPalette.Fire, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Fire));
            Assert.AreEqual(ElementalColorPalette.Ice, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Ice));
            Assert.AreEqual(ElementalColorPalette.Poison, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Poison));
            Assert.AreEqual(ElementalColorPalette.Lightning, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Lightning));
            Assert.AreEqual(ElementalColorPalette.Cosmic, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Cosmic));
            Assert.AreEqual(ElementalColorPalette.Heal, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Heal));
            Assert.AreEqual(ElementalColorPalette.Mana, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Mana));

            Assert.AreEqual(ElementalColorPalette.Fire, FloatingDamageNumberSystem.ResolveColor(FloatingDamageNumberSystem.ResolveKindFromElement(ElementType.Fire)));
            Assert.AreEqual(ElementalColorPalette.Ice, FloatingDamageNumberSystem.ResolveColor(FloatingDamageNumberSystem.ResolveKindFromElement(ElementType.Ice)));
            Assert.AreEqual(ElementalColorPalette.Lightning, FloatingDamageNumberSystem.ResolveColor(FloatingDamageNumberSystem.ResolveKindFromElement(ElementType.Lightning)));
            Assert.AreEqual(ElementalColorPalette.Cosmic, FloatingDamageNumberSystem.ResolveColor(FloatingDamageNumberSystem.ResolveKindFromElement(ElementType.Cosmic)));
            Assert.AreEqual(Color.white, FloatingDamageNumberSystem.ResolveColor(FloatingDamageNumberSystem.ResolveKindFromElement(ElementType.Physical)));

            // Branco só no físico: nenhum outro tipo principal é branco puro
            var others = new[]
            {
                DamagePopupKind.Fire, DamagePopupKind.Ice, DamagePopupKind.Poison, DamagePopupKind.Lightning,
                DamagePopupKind.Cosmic, DamagePopupKind.Heal, DamagePopupKind.Mana, DamagePopupKind.Water,
                DamagePopupKind.Earth, DamagePopupKind.Wind, DamagePopupKind.Light, DamagePopupKind.Dark
            };
            foreach (var kind in others)
            {
                Color c = FloatingDamageNumberSystem.ResolveColor(kind);
                bool isWhite = c.r >= 0.98f && c.g >= 0.98f && c.b >= 0.98f;
                Assert.IsFalse(isWhite, $"{kind} não pode usar branco (reservado ao dano físico).");
            }
        }

        [Test]
        public void StatusLabels_UseElementColor_BurnIsFire_PoisonIsPoison()
        {
            Assert.AreEqual(DamagePopupKind.Fire, FloatingDamageNumberSystem.ResolveKindFromStatus(StatusEffectType.Burn));
            Assert.AreEqual(DamagePopupKind.Poison, FloatingDamageNumberSystem.ResolveKindFromStatus(StatusEffectType.Poison));
            Assert.AreEqual(DamagePopupKind.Heal, FloatingDamageNumberSystem.ResolveKindFromStatus(StatusEffectType.Regen));

            var burn = FloatingDamageNumberSystem.Spawn(Vector3.up, 0, FloatingDamageNumberSystem.ResolveKindFromStatus(StatusEffectType.Burn), false, false, "QUEIMADURA!");
            var tick = FloatingDamageNumberSystem.Spawn(Vector3.zero, 1, DamagePopupKind.Fire);
            var heal = FloatingDamageNumberSystem.Spawn(Vector3.right, 12, DamagePopupKind.Heal);
            var mana = FloatingDamageNumberSystem.Spawn(Vector3.left, 8, DamagePopupKind.Mana);
            try
            {
                Assert.AreEqual(ElementalColorPalette.Fire, burn.MainColor);
                Assert.AreEqual("QUEIMADURA!", burn.DisplayedText);
                Assert.AreEqual(ElementalColorPalette.Fire, tick.MainColor);
                Assert.AreEqual("1", tick.DisplayedText);
                Assert.AreEqual("+12", heal.DisplayedText);
                Assert.AreEqual(ElementalColorPalette.Heal, heal.MainColor);
                Assert.AreEqual("+8", mana.DisplayedText);
                Assert.AreEqual(ElementalColorPalette.Mana, mana.MainColor);
            }
            finally
            {
                Object.DestroyImmediate(burn.gameObject);
                Object.DestroyImmediate(tick.gameObject);
                Object.DestroyImmediate(heal.gameObject);
                Object.DestroyImmediate(mana.gameObject);
            }
        }

        [Test]
        public void RapidTinyTicks_MergeIntoSingleNumber_SameKindAndTarget()
        {
            var a = FloatingDamageNumberSystem.Spawn(Vector3.zero, 1, DamagePopupKind.Fire, mergeTicks: true);
            var b = FloatingDamageNumberSystem.Spawn(Vector3.zero, 1, DamagePopupKind.Fire, mergeTicks: true);
            var c = FloatingDamageNumberSystem.Spawn(new Vector3(0.1f, 0f, 0f), 1, DamagePopupKind.Fire, mergeTicks: true);
            try
            {
                Assert.AreSame(a, b);
                Assert.AreSame(a, c);
                Assert.AreEqual(3, a.Amount);
                Assert.AreEqual("3", a.DisplayedText);
                Assert.AreEqual(ElementalColorPalette.Fire, a.MainColor);
            }
            finally
            {
                if (a != null) Object.DestroyImmediate(a.gameObject);
            }
        }

        [Test]
        public void PoisonAndPhysicalTicks_DoNotMergeTogether()
        {
            var fire = FloatingDamageNumberSystem.Spawn(Vector3.zero, 1, DamagePopupKind.Fire, mergeTicks: true);
            var phys = FloatingDamageNumberSystem.Spawn(Vector3.zero, 1, DamagePopupKind.Physical, mergeTicks: true);
            try
            {
                Assert.AreNotSame(fire, phys);
                Assert.AreEqual("1", fire.DisplayedText);
                Assert.AreEqual("1", phys.DisplayedText);
                Assert.AreEqual(Color.white, phys.MainColor);
            }
            finally
            {
                Object.DestroyImmediate(fire.gameObject);
                Object.DestroyImmediate(phys.gameObject);
            }
        }
    }
}
