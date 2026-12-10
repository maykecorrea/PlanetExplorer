using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Regressão da unificação de combate e interface da Fase 2 (Vael-Mora) ao Padrão Global da Fase 1 (Khar-Dûn):
    /// 1) VaelMoraCombatRules.MobUnit mantém BaseMaxHp == MaxHp == CurrentHp == MobMaxHp(d) (sem divergência ao escalar);
    /// 2) Ofensa física/mágica (ATK/MAG) e crítico real (22% frente, 32% costas + bônus de equipamentos) batem 1:1 com a Fase 1;
    /// 3) Alcance de skill (SlotRangeMeters) segue a mesma regra de tiles de Khar-Dûn;
    /// 4) CombatTargetHeaderHud.RefreshForWorldTarget exibe badges de debuffs aplicados nos inimigos do mundo.
    /// </summary>
    public sealed class VaelMoraGlobalStandardParityTests
    {
        [Test]
        public void MobUnit_MaxHpMatchesCurrentHpAndScaledRoleCurve()
        {
            foreach (var def in VaelMoraMobCatalog.All)
            {
                var unit = VaelMoraCombatRules.MobUnit(def);
                int expected = VaelMoraCombatRules.MobMaxHp(def);
                Assert.AreEqual(expected, unit.MaxHp, $"MaxHp de {def.Kind} deve bater com MobMaxHp");
                Assert.AreEqual(expected, unit.CurrentHp, $"CurrentHp inicial de {def.Kind} deve bater com MobMaxHp");
            }

            // Escalado para nível 8 (ex.: Slime Bruto contra herói Lv.7): MaxHp precisa ser proporcional, não 1213 de Lv.16!
            var brute = VaelMoraMobCatalog.Get(VaelMoraMobKind.SlimeBruto);
            var scaledBruteDef = new VaelMoraMobDef
            {
                Kind = brute.Kind, NamePt = brute.NamePt, NameEn = brute.NameEn,
                Level = 8, MaxHp = brute.MaxHp, Atk = brute.Atk, Def = brute.Def,
                MoveSpeed = brute.MoveSpeed, IsElite = brute.IsElite
            };
            var scaledUnit = VaelMoraCombatRules.MobUnit(scaledBruteDef);
            Assert.AreEqual(scaledUnit.MaxHp, scaledUnit.CurrentHp);
            Assert.Less(scaledUnit.MaxHp, VaelMoraCombatRules.MobMaxHp(brute));
            Assert.Less(scaledUnit.MaxHp, 700, "Slime Bruto escalado para Lv.8 não pode ser esponja de 1213 HP contra herói Lv.7");
        }

        [Test]
        public void HeroOffenseAndCritChance_MatchPhase1GlobalRules()
        {
            var mage = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            mage.BaseAtk = 40;
            mage.BaseMag = 95;
            mage.Dexterity = CombatUnitState.BaseAttributeBaseline + 30; // +0.15f BonusCritChance

            Assert.AreEqual(mage.EffectiveAtk, VaelMoraSceneRuntimeController.ResolveHeroOffenseStat(mage, ElementType.Physical));
            Assert.AreEqual(mage.EffectiveMag, VaelMoraSceneRuntimeController.ResolveHeroOffenseStat(mage, ElementType.Fire),
                "Skills elementais/mágicas devem usar MAG efetivo, igual à Fase 1");
            Assert.GreaterOrEqual(mage.BonusCritChance, 0.15f);

            Assert.AreEqual(0.22f + mage.BonusCritChance, VaelMoraSceneRuntimeController.ResolveHeroCritChance(mage, RelativeArc.Front), 0.001f);
            Assert.AreEqual(0.32f + mage.BonusCritChance, VaelMoraSceneRuntimeController.ResolveHeroCritChance(mage, RelativeArc.Back), 0.001f);
        }

        [Test]
        public void SkillSlotRangeMeters_MatchesKharDunTileDeliveryScale()
        {
            var melee = new ClassSkillBarSlotData { RangeMax = 1 };
            var ranged = new ClassSkillBarSlotData { RangeMax = 5 };

            Assert.AreEqual(2.4f, VaelMoraSceneRuntimeController.SlotRangeMeters(melee), 0.001f);
            Assert.AreEqual(5 * SkillDeliveryRules.TileMeters, VaelMoraSceneRuntimeController.SlotRangeMeters(ranged), 0.001f);
        }

        [Test]
        public void CombatTargetHeaderHud_WorldTarget_ShowsActiveDebuffBadges()
        {
            var canvasGo = new GameObject("TestCanvas_VMTargetHeader");
            canvasGo.AddComponent<Canvas>();
            var hud = canvasGo.AddComponent<CombatTargetHeaderHud>();
            try
            {
                hud.Initialize(canvasGo.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                var statuses = new List<ActiveStatusEffect>
                {
                    new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 6f },
                    new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 4f }
                };

                hud.RefreshForWorldTarget("mob_bruto_1", "Slime Bruto", 8, 320, 460, 4.2f, false, "Aelira", 7, 0.85f, statuses);

                Assert.IsTrue(hud.IsVisible);
                Assert.AreEqual("Slime Bruto", hud.DisplayedTargetName);
                Assert.AreEqual("Aelira", hud.DisplayedAggroHolderName);
                Assert.AreEqual(2, hud.ActiveDebuffBadgeCount, "Debuffs aplicados no mob devem aparecer na barra de alvo do topo");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
