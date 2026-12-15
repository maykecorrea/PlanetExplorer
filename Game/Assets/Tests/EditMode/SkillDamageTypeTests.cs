using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>Tipo de dano das skills (Físico/Mágico/Misto/Cura/Suporte), dano base do painel e cores dos números.</summary>
    public class SkillDamageTypeTests
    {
        private static SkillTreeNodeDefinition Node(string id)
        {
            var n = SkillTreeSystem.GetNode(id);
            Assert.IsNotNull(n, id);
            return n;
        }

        [Test]
        public void Classification_KnownSkills()
        {
            Assert.AreEqual(SkillDamageType.Physical, Node("skill_basic_strike").DamageType);
            Assert.AreEqual(SkillDamageType.Physical, Node("anu_corte_soberano").DamageType);
            Assert.AreEqual(SkillDamageType.Magical, Node("arc_fire").DamageType);
            Assert.AreEqual(SkillDamageType.Magical, Node("lum_holy").DamageType);
            Assert.AreEqual(SkillDamageType.Mixed, Node("leg_orl_solar_cleave").DamageType, "Corte Solar Supremo: golpe de lâmina com elemento");
            Assert.AreEqual(SkillDamageType.Mixed, Node("nuc_omni_strike").DamageType);
            Assert.AreEqual(SkillDamageType.Heal, Node("lum_restore").DamageType);
            Assert.AreEqual(SkillDamageType.Support, Node("lum_protect").DamageType);
            Assert.AreEqual(SkillDamageType.Support, Node("cro_haste").DamageType);
        }

        [Test]
        public void Classification_EveryNodeHasCoherentType()
        {
            foreach (var n in SkillTreeSystem.AllNodes)
            {
                if (n.Kind == SkillKind.Passive)
                {
                    Assert.AreEqual(SkillDamageType.Support, n.DamageType, n.SkillId);
                    continue;
                }
                // O combate no mundo usa ATK para elemento Físico: nunca pode ser Mágico/Misto.
                if (n.Element == ElementType.Physical && n.DamageType.DealsDamage())
                    Assert.AreEqual(SkillDamageType.Physical, n.DamageType, n.SkillId);
            }
            int dmg = SkillTreeSystem.AllNodes.Count(n => n.DamageType.DealsDamage());
            Assert.Greater(dmg, 80, "a maioria das skills ativas causa dano");
            Assert.IsTrue(SkillTreeSystem.AllNodes.Any(n => n.DamageType == SkillDamageType.Physical));
            Assert.IsTrue(SkillTreeSystem.AllNodes.Any(n => n.DamageType == SkillDamageType.Magical));
            Assert.IsTrue(SkillTreeSystem.AllNodes.Any(n => n.DamageType == SkillDamageType.Mixed));
        }

        [Test]
        public void SkillBarSlots_CarryTreeTypeAndCombatPower()
        {
            var hero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(40);
            var slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(hero, ClassSkillBarAndCooldownSystem.ProtagonistClassId);
            int checkedSlots = 0;
            foreach (var s in slots)
            {
                if (!s.HasSkill || s.IsBasicFreeSkill) continue;
                Assert.AreEqual(ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier(s.SkillId), s.PowerMultiplier, 0.001f, s.SkillId);
                var node = SkillTreeSystem.GetNode(s.SkillId);
                if (node != null) Assert.AreEqual(node.DamageType, s.DamageType, s.SkillId);
                checkedSlots++;
            }
            Assert.Greater(checkedSlots, 0);
        }

        [Test]
        public void PreviewBaseDamage_UsesRealCombatFormulaAndGrowsWithRank()
        {
            var hero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(25);
            hero.BaseAtk = 120; hero.BaseMag = 200;
            string id = "leg_orl_solar_cleave";
            var node = Node(id);
            int r1 = SkillDamageTypeRules.PreviewBaseDamage(hero, id, node.Element, 1);
            int r4 = SkillDamageTypeRules.PreviewBaseDamage(hero, id, node.Element, 4);
            int r5 = SkillDamageTypeRules.PreviewBaseDamage(hero, id, node.Element, 5);

            float power = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier(id);
            int offense = WeaponBasicAttackDynamics.ResolveOffenseStat(hero, node.Element); // elemento ≠ Físico: maior entre ATK e MAG
            int expected = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, hero.Level, offense, 0, false, 1f,
                power * SkillTreeSystem.GetRankPowerMultiplier(1));
            Assert.AreEqual(expected, r1);
            Assert.Greater(r4, r1);
            Assert.Greater(r5, r4);
            Assert.AreEqual(1.45f, SkillTreeSystem.GetRankPowerMultiplier(4), 0.001f, "mesmo x1,45 do chip 'Próximo nível (4)'");
            Assert.AreEqual(0, SkillDamageTypeRules.PreviewBaseDamage(null, id, node.Element, 1));
        }

        [Test]
        public void DamageValueText_ShowsLabelForNonDamageSkills()
        {
            Assert.AreEqual("124", SkillDamageTypeRules.DamageValueText(SkillDamageType.Magical, 124));
            Assert.AreEqual("Cura", SkillDamageTypeRules.DamageValueText(SkillDamageType.Heal, 999));
            Assert.AreEqual("Suporte", SkillDamageTypeRules.DamageValueText(SkillDamageType.Support, 999));
            Assert.AreEqual("Misto", SkillDamageTypeRules.LabelPt(SkillDamageType.Mixed));
            Assert.AreEqual("Physical", SkillDamageTypeRules.LabelEn(SkillDamageType.Physical));
        }

        [Test]
        public void Palette_TypeColorsAreDistinctTokens()
        {
            Color p = PDDesignSystem.DamageTypeColor(SkillDamageType.Physical);
            Color m = PDDesignSystem.DamageTypeColor(SkillDamageType.Magical);
            Color x = PDDesignSystem.DamageTypeColor(SkillDamageType.Mixed);
            Color h = PDDesignSystem.DamageTypeColor(SkillDamageType.Heal);
            var hexes = new[] { p, m, x, h, PDDesignSystem.DamageSupport }.Select(c => ColorUtility.ToHtmlStringRGB(c)).ToArray();
            Assert.AreEqual(hexes.Length, hexes.Distinct().Count());
            Assert.AreEqual(p, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.TypePhysical));
            Assert.AreEqual(m, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.TypeMagical));
            Assert.AreEqual(x, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.TypeMixed));
            Assert.AreEqual(ElementalColorPalette.Heal, FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Heal), "cura segue separada");
        }

        [Test]
        public void DamagePopups_TakeTypeColor_AndCritKeepsHueButIsBigger()
        {
            Assert.AreEqual(DamagePopupKind.TypePhysical, FloatingDamageNumberSystem.ResolveKindFromHit(null, ElementType.Physical));
            Assert.AreEqual(DamagePopupKind.TypeMagical, FloatingDamageNumberSystem.ResolveKindFromHit(null, ElementType.Fire));
            Assert.AreEqual(DamagePopupKind.TypeMixed, FloatingDamageNumberSystem.ResolveKindFromHit("leg_orl_solar_cleave", ElementType.Lightning));
            Assert.AreEqual(DamagePopupKind.TypeMagical, FloatingDamageNumberSystem.ResolveKindFromHit("arc_fire", ElementType.Fire));
            Assert.AreEqual(DamagePopupKind.TypeMixed, FloatingDamageNumberSystem.ResolveKindFromHit(null, ElementType.Physical, forceMagicStat: true));
            Assert.AreEqual(DamagePopupKind.Heal, FloatingDamageNumberSystem.ResolveKindFromDamageType(SkillDamageType.Heal));

            var normal = DamagePopupStyleCatalog.Resolve(DamagePopupKind.TypeMagical, false, false, cheap: false);
            var crit = DamagePopupStyleCatalog.Resolve(DamagePopupKind.TypeMagical, true, false, cheap: false);
            Assert.Greater(crit.Scale, normal.Scale);
            Assert.Greater(crit.CritBrighten, 0f);
        }

        [Test]
        public void Tooltip_DamageTypeLine_ColoredAndLabelled()
        {
            var d = new ClassSkillBarSlotData { HasSkill = true, DamageType = SkillDamageType.Mixed };
            string line = SkillTooltipFormatter.DamageTypeLine(d, 124);
            StringAssert.Contains("Misto", line);
            StringAssert.Contains("Dano base 124", line);
            StringAssert.Contains(ColorUtility.ToHtmlStringRGB(PDDesignSystem.DamageMixed), line);
            StringAssert.Contains("Base damage 124", SkillTooltipFormatter.DamageTypeLine(d, 124, english: true));

            d.DamageType = SkillDamageType.Heal;
            string heal = SkillTooltipFormatter.DamageTypeLine(d, 124);
            StringAssert.Contains("Cura", heal);
            StringAssert.DoesNotContain("124", heal);
            Assert.AreEqual("", SkillTooltipFormatter.DamageTypeLine(new ClassSkillBarSlotData(), 5));
        }

        [Test]
        public void Localization_TypeLabelsAndChipTexts()
        {
            Assert.AreEqual("Misto", LocalizationCatalog.Get("skills.dmgtype.mixed", GameLanguage.BR));
            Assert.AreEqual("Mixed", LocalizationCatalog.Get("skills.dmgtype.mixed", GameLanguage.EN));
            Assert.AreEqual("Dano base 124 · Físico  →  Nv.4: 150",
                LocalizationCatalog.Format("skills.dmg.chip_next", GameLanguage.BR, "124", "Físico", 4, "150"));
            Assert.AreEqual("Base damage 124 · Physical  →  Lv.4: 150",
                LocalizationCatalog.Format("skills.dmg.chip_next", GameLanguage.EN, "124", "Physical", 4, "150"));
            foreach (SkillDamageType t in System.Enum.GetValues(typeof(SkillDamageType)))
                Assert.AreNotEqual(SkillDamageTypeRules.LocalizationKey(t), LocalizationCatalog.Get(SkillDamageTypeRules.LocalizationKey(t), GameLanguage.BR));
        }
    }
}
