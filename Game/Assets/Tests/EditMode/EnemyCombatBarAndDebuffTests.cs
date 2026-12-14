using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class EnemyCombatBarAndDebuffTests
    {
        [Test]
        public void OverheadBar_IsVisibleWheneverEnemyIsInCombat_EvenWithoutHoverOrTarget()
        {
            Assert.IsTrue(EnemyCombatBarRules.ShouldShowOverheadBar(isInCombat: true, showBarTimer: 0f, isHovered: false, isTargeted: false));
            Assert.IsTrue(EnemyCombatBarRules.ShouldShowOverheadBar(isInCombat: false, showBarTimer: 1.5f, isHovered: false, isTargeted: false));
            Assert.IsTrue(EnemyCombatBarRules.ShouldShowOverheadBar(isInCombat: false, showBarTimer: 0f, isHovered: true, isTargeted: false));
            Assert.IsTrue(EnemyCombatBarRules.ShouldShowOverheadBar(isInCombat: false, showBarTimer: 0f, isHovered: false, isTargeted: true));
            Assert.IsFalse(EnemyCombatBarRules.ShouldShowOverheadBar(isInCombat: false, showBarTimer: 0f, isHovered: false, isTargeted: false));

            Assert.IsTrue(EnemyCombatBarRules.ShouldShowOverheadNameplate(isInCombat: true, isHovered: false, isTargeted: false));
            Assert.IsFalse(EnemyCombatBarRules.ShouldShowOverheadNameplate(isInCombat: false, isHovered: false, isTargeted: false));
        }

        [Test]
        public void PriorityTargetSelection_FollowsLocked_Hovered_Engaged_Damaged_Order()
        {
            Assert.AreEqual(2, EnemyCombatBarRules.SelectPriorityTargetIndex(lockedIdx: 2, hoveredIdx: 5, nearestEngagedIdx: 1, nearestDamagedIdx: 3));
            Assert.AreEqual(5, EnemyCombatBarRules.SelectPriorityTargetIndex(lockedIdx: -1, hoveredIdx: 5, nearestEngagedIdx: 1, nearestDamagedIdx: 3));
            Assert.AreEqual(1, EnemyCombatBarRules.SelectPriorityTargetIndex(lockedIdx: -1, hoveredIdx: -1, nearestEngagedIdx: 1, nearestDamagedIdx: 3));
            Assert.AreEqual(3, EnemyCombatBarRules.SelectPriorityTargetIndex(lockedIdx: -1, hoveredIdx: -1, nearestEngagedIdx: -1, nearestDamagedIdx: 3));
            Assert.AreEqual(-1, EnemyCombatBarRules.SelectPriorityTargetIndex(lockedIdx: -1, hoveredIdx: -1, nearestEngagedIdx: -1, nearestDamagedIdx: -1));
        }

        [Test]
        public void CollectActiveStatuses_Deduplicates_FiltersExpired_SortsHeavyCcFirst_AndRespectsDebuffsOnly()
        {
            var source = new List<ActiveStatusEffect>
            {
                new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 4f },
                new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 0f },   // expirado
                new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 10f }, // buff
                new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 7f }, // duplicado com maior duração
                new ActiveStatusEffect { Type = StatusEffectType.Stun, RemainingSeconds = 2.2f },
                new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 5.4f },
                new ActiveStatusEffect { Type = StatusEffectType.Doom, RemainingSeconds = 11f }
            };

            var dest = new List<ActiveStatusEffect>();
            EnemyCombatBarRules.CollectActiveStatusesForHud(source, dest, maxSlots: 5, debuffsOnly: true);

            Assert.AreEqual(4, dest.Count, "Expirado e buff devem sair; duplicado de Poison deve fundir.");
            Assert.AreEqual(StatusEffectType.Doom, dest[0].Type);
            Assert.AreEqual(StatusEffectType.Stun, dest[1].Type);
            Assert.AreEqual(StatusEffectType.Slow, dest[2].Type);
            Assert.AreEqual(StatusEffectType.Poison, dest[3].Type);
            Assert.AreEqual(7f, dest[3].RemainingSeconds, 0.001f);

            string summaryPt = EnemyCombatBarRules.FormatStatusSummaryRichText(dest, maxEntries: 3, english: false);
            StringAssert.Contains("SENTENÇA", summaryPt);
            StringAssert.Contains("ATORDOADO", summaryPt);
            StringAssert.Contains("LENTIDÃO", summaryPt);
            StringAssert.Contains("+1", summaryPt);

            string summaryEn = EnemyCombatBarRules.FormatStatusSummaryRichText(dest, maxEntries: 4, english: true);
            StringAssert.Contains("DOOM", summaryEn);
            StringAssert.Contains("POISON", summaryEn);
        }

        [Test]
        public void CombatTargetHeaderHud_WorldTarget_ShowsDebuffSummaryAndResolvesInstanceKeyPortraits()
        {
            Assert.IsNotNull(
                CombatTargetHeaderHud.ResolveTargetPortrait("khardun_lava_crab#enemy_07", "Caranguejo de Lava"),
                "Chave de instância speciesId#instanceId deve continuar resolvendo o retrato do Bestiário.");

            var canvasGo = new GameObject("TestCanvas_KharDunTargetDebuffs", typeof(RectTransform), typeof(Canvas));
            var hud = canvasGo.AddComponent<CombatTargetHeaderHud>();
            try
            {
                hud.Initialize(canvasGo.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                var statuses = new List<ActiveStatusEffect>
                {
                    new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 5.2f },
                    new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 3.1f },
                    new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 8.0f }
                };

                hud.RefreshForWorldTarget(
                    "khardun_scout_weak#enemy_01",
                    "Batedor Fraco da Horda",
                    2,
                    42,
                    90,
                    3.4f,
                    isBoss: false,
                    aggroHolderName: "Kael",
                    aggroHolderLevel: 3,
                    aggroHolderHpPct: 0.72f,
                    statuses: statuses,
                    english: false);

                Assert.IsTrue(hud.IsVisible);
                Assert.AreEqual("Batedor Fraco da Horda", hud.DisplayedTargetName);
                Assert.AreEqual(3, hud.ActiveDebuffBadgeCount, "Os 3 debuffs ativos devem aparecer abaixo da barra de vida.");
                StringAssert.Contains("LENTIDÃO", hud.DisplayedStatusSummary);
                StringAssert.Contains("QUEIMADURA", hud.DisplayedStatusSummary);
                StringAssert.Contains("VENENO", hud.DisplayedStatusSummary);

                // Ao limpar debuffs, badges e resumo devem zerar imediatamente
                hud.RefreshForWorldTarget("khardun_scout_weak#enemy_01", "Batedor Fraco da Horda", 2, 42, 90, 3.4f, false, "Kael", 3, 0.72f, null);
                Assert.AreEqual(0, hud.ActiveDebuffBadgeCount);
                Assert.IsEmpty(hud.DisplayedStatusSummary);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
