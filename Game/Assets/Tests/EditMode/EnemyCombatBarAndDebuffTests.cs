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

        [Test]
        public void SkillStageAndCombatFlowHud_RemovedWidgets_NeverActivateOrRender()
        {
            Assert.IsTrue(SkillStageAndCombatFlowHud.WidgetsRemoved, "Widgets de estágio da skill e combo/esquiva-cancel devem estar permanentemente removidos.");
            Assert.IsNull(SkillStageAndCombatFlowHud.EnsureActive(), "EnsureActive não deve instanciar o HUD removido.");
            Assert.IsFalse(SkillStageAndCombatFlowHud.IsActive, "SkillStageAndCombatFlowHud nunca deve ficar ativo.");

            SkillStageAndCombatFlowHud.PublishCombatFlow(new CombatFlowHudSnapshot
            {
                Visible = true,
                Flow01 = 1f,
                RankLabel = "ANU",
                ComboChain = 9,
                PerfectDodgeCounterActive = true,
                BufferedActionLabel = "FILA: ESQUIVA [SHIFT]"
            });
            SkillStageAndCombatFlowHud.NotifyPerfectDodgeFlash();
            Assert.IsFalse(SkillStageAndCombatFlowHud.IsActive, "Publicar fluxo/combo ou esquiva perfeita não pode reativar o widget removido.");
            Assert.IsNull(GameObject.Find("_PlanetDiscover_SkillStageAndCombatFlowHud"), "Nenhum GameObject persistente do HUD removido pode existir.");

            var host = new GameObject("TestRemovedSkillStageHudHost");
            try
            {
                var hud = host.AddComponent<SkillStageAndCombatFlowHud>();
                hud.BuildUi();
                Assert.IsFalse(hud.enabled, "Componente anexado manualmente deve se desabilitar.");
                Assert.IsNull(hud.RootVisualElementForTests, "Nenhum VisualElement de estágio ou combo deve ser construído.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void EpicBossBarRules_CompactDimensionsFitSafeCorridor_AndFormatCleanSeparatedTexts()
        {
            // Dimensões compactas AAA (muito menores que 1080×262 e contidas no corredor central <= 340px de meia-largura)
            Assert.LessOrEqual(EnemyCombatBarRules.EpicBossRootWidth * 0.5f, EnemyCombatBarRules.MaxSafeTopCorridorHalfWidth,
                "Barra de Chefe deve caber no corredor superior central sem encostar na Party nem no Minimapa.");
            Assert.LessOrEqual(EnemyCombatBarRules.EpicBossRootWidth, 680f);
            Assert.LessOrEqual(EnemyCombatBarRules.EpicBossRootHeight, 140f);
            Assert.LessOrEqual(EnemyCombatBarRules.EpicBossPostureWidth, 400f);

            // Cavidade precisa terminar na borda interna real (y=235) sem vazar no trilho inferior (y=268 era o bug!)
            Assert.AreEqual(235f, EnemyCombatBarRules.EpicBossCavityBottom, 0.5f);
            Assert.Greater(EnemyCombatBarRules.EpicBossCavityBottom, EnemyCombatBarRules.EpicBossCavityTop);

            // Posição Y da barra de postura deve ser positiva em relação à âncora inferior do root (encaixada logo abaixo da ponta visível)
            float postureY = EnemyCombatBarRules.ComputeEpicBossPostureTopOffsetY();
            Assert.Greater(postureY, 0f, "Postura deve encaixar logo abaixo da ponta visível da moldura, sem vão negativo enorme.");

            // Formatação determinística PT-BR e EN dos textos separados (Nome / Cabeçalho / HP)
            Assert.AreEqual("4.492 / 4.492 (100%)", EnemyCombatBarRules.FormatBossHpText(4492, 4492, english: false));
            Assert.AreEqual("4,492 / 4,492 (100%)", EnemyCombatBarRules.FormatBossHpText(4492, 4492, english: true));
            Assert.AreEqual("0 / 4.492 (0%)", EnemyCombatBarRules.FormatBossHpText(-50, 4492, english: false));
            Assert.AreEqual("12.345 / 25.000 (49%)", EnemyCombatBarRules.FormatBossHpText(12345, 25000, english: false));

            Assert.AreEqual("✦  CHEFE  ·  Nv. 10  ·  Fase I  ✦", EnemyCombatBarRules.FormatBossHeaderText(10, "Fase I", english: false));
            Assert.AreEqual("✦  BOSS  ·  Lv. 10  ·  Phase I  ✦", EnemyCombatBarRules.FormatBossHeaderText(10, "Phase I", english: true));
            Assert.AreEqual("✦  CHEFE  ·  Nv. 10  ✦", EnemyCombatBarRules.FormatBossHeaderText(10, null, english: false));

            // Nome do chefe preservado integralmente sem sufixos legados colidindo, com reticências apenas se exceder o teto
            Assert.AreEqual("Colosso Caranguejo Cósmico das Espadas",
                EnemyCombatBarRules.FormatBossDisplayName("Colosso Caranguejo Cósmico das Espadas"));
            Assert.AreEqual("Colosso Caranguejo Cósmico das Espadas",
                EnemyCombatBarRules.FormatBossDisplayName("Colosso Caranguejo Cósmico das Espadas · Nv.10 · 4492/4492"));
            string longName = EnemyCombatBarRules.FormatBossDisplayName("Colosso Caranguejo Cósmico das Espadas Ancestrais do Abismo Infinito", maxChars: 40);
            Assert.LessOrEqual(longName.Length, 40);
            Assert.IsTrue(longName.EndsWith("…"));
        }

        [Test]
        public void CombatTargetHeaderHud_LongBossNameAndHp_HaveZeroOverlapAndCompactDimensions()
        {
            var canvasGo = new GameObject("TestCanvas_CompactBossTargetHeader", typeof(RectTransform), typeof(Canvas));
            var hud = canvasGo.AddComponent<CombatTargetHeaderHud>();
            try
            {
                hud.Initialize(canvasGo.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                hud.RefreshForWorldTarget(
                    "khardun_crust_devourer#boss_01",
                    "Colosso Caranguejo Cósmico das Espadas",
                    10,
                    4492,
                    4492,
                    8.5f,
                    isBoss: true,
                    aggroHolderName: "Herói",
                    aggroHolderLevel: 10,
                    aggroHolderHpPct: 1f,
                    statuses: null,
                    english: false);

                Assert.IsTrue(hud.IsVisible);
                Assert.AreEqual("Colosso Caranguejo Cósmico das Espadas", hud.DisplayedTargetName);
                Assert.AreEqual("4.492 / 4.492 (100%)", hud.DisplayedHpText);
                Assert.IsFalse(hud.HasNameDistanceOverlap, "Nome do alvo e distância nunca podem se sobrepor.");
                Assert.GreaterOrEqual(hud.BarFrameHeight, 40f, "Mantém altura mínima moderna (>= 40px).");
                Assert.LessOrEqual(hud.BarFrameHeight, 46f, "Barra de alvo/chefe deve permanecer compacta (<= 46px).");
                Assert.LessOrEqual(hud.BarFrameWidth, 480f, "Largura da barra deve permanecer compacta.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
