using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class ProfessionsConstellationFullscreenTests
    {
        [Test]
        public void ConstellationLayout_22ArcanaAnd40Edges_ZeroOverlap_MinMedallion108px_AcrossResolutions()
        {
            var hero = new CombatUnitState
            {
                UnitId = "hero_constellation_layout",
                Name = "Aelira",
                Level = 5,
                ArcanaClassId = "bio_alquimista"
            };

            var snapshot = ArcanaProfessionConstellationRules.BuildSnapshot(hero, null, 0, false);
            Assert.IsNotNull(snapshot, "Snapshot da Constelação dos 22 Arcanos não pode ser nulo.");
            Assert.AreEqual(22, snapshot.Nodes.Count, "A Constelação deve conter exatamente as 22 classes Arcanas.");
            Assert.AreEqual(40, snapshot.Edges.Count, "A Constelação deve preservar exatamente as 40 conexões reais de pré-requisitos.");

            // Integridade referencial de todas as 40 conexões
            for (int e = 0; e < snapshot.Edges.Count; e++)
            {
                var edge = snapshot.Edges[e];
                Assert.IsNotNull(snapshot.GetNode(edge.FromClassId), $"Aresta {e} aponta para origem inválida: {edge.FromClassId}");
                Assert.IsNotNull(snapshot.GetNode(edge.ToClassId), $"Aresta {e} aponta para destino inválido: {edge.ToClassId}");
            }

            float[] testWidths = { 1220f, 1380f, 1560f, 1840f, 2480f };
            for (int wIdx = 0; wIdx < testWidths.Length; wIdx++)
            {
                float sw = testWidths[wIdx];
                float sh = SplitCharacterModalPanel.ComputeConstellationStageHeight(sw);
                Assert.GreaterOrEqual(sh, 1080f, $"Altura dedicada da constelação deve expandir >= 1080px (W={sw}).");
                Assert.GreaterOrEqual(sh, SplitCharacterModalPanel.ConstellationMinStageHeight, $"Altura mínima monumental esperada (W={sw}).");

                List<SplitCharacterModalPanel.ConstellationNodeLayoutRect> rects =
                    SplitCharacterModalPanel.ComputeMonumentalConstellationLayout(snapshot, sw, sh);
                Assert.AreEqual(22, rects.Count, $"Todas as 22 classes devem ter geometria calculada (W={sw}).");

                bool foundSucateiro = false;
                for (int i = 0; i < rects.Count; i++)
                {
                    var n = rects[i];
                    Assert.GreaterOrEqual(n.RingDiameter, 108f,
                        $"Miniatura/medalhão de '{n.ClassId}' deve ter diâmetro >= 108px em W={sw} (obtido {n.RingDiameter:F1}px).");

                    if (n.IsApex || n.IsStarter)
                    {
                        Assert.GreaterOrEqual(n.RingDiameter, 132f,
                            $"Medalhão de Ápice/Inicial '{n.ClassId}' deve ser monumental (>= 132px) em W={sw} (obtido {n.RingDiameter:F1}px).");
                    }

                    Assert.GreaterOrEqual(n.BoundsTop, SplitCharacterModalPanel.ConstellationPillarHeaderClearance,
                        $"Nó '{n.ClassId}' colidiu com a faixa dos cabeçalhos de pilar em W={sw} (top={n.BoundsTop:F1}).");
                    Assert.LessOrEqual(n.BoundsBottom, sh - 10f,
                        $"Nó '{n.ClassId}' foi cortado na borda inferior do palco em W={sw} (bottom={n.BoundsBottom:F1}, H={sh:F1}).");
                    Assert.GreaterOrEqual(n.BoundsLeft, 4f,
                        $"Nó '{n.ClassId}' extrapolou borda esquerda em W={sw} (left={n.BoundsLeft:F1}).");
                    Assert.LessOrEqual(n.BoundsRight, sw - 4f,
                        $"Nó '{n.ClassId}' extrapolou borda direita em W={sw} (right={n.BoundsRight:F1}, W={sw:F1}).");

                    if (n.ClassId == "sucateiro")
                    {
                        foundSucateiro = true;
                        Assert.LessOrEqual(n.BoundsBottom, sh - 10f,
                            $"G1 · SUCATEIRO deve ficar 100% livre sem corte inferior em W={sw}.");
                    }

                    for (int j = i + 1; j < rects.Count; j++)
                    {
                        var m = rects[j];
                        float dist = Vector2.Distance(new Vector2(n.CenterX, n.CenterY), new Vector2(m.CenterX, m.CenterY));
                        float minCenterDist = (n.RingDiameter + m.RingDiameter) * 0.5f;
                        Assert.Greater(dist, minCenterDist,
                            $"Sobreposição circular entre '{n.ClassId}' e '{m.ClassId}' em W={sw} (dist={dist:F1} <= {minCenterDist:F1}).");

                        float overlapX = Mathf.Min(n.BoundsRight, m.BoundsRight) - Mathf.Max(n.BoundsLeft, m.BoundsLeft);
                        float overlapY = Mathf.Min(n.BoundsBottom, m.BoundsBottom) - Mathf.Max(n.BoundsTop, m.BoundsTop);
                        bool intersects = overlapX > 0f && overlapY > 0f;
                        Assert.IsFalse(intersects,
                            $"Sobreposição de caixa (medalhão + placa) entre '{n.ClassId}' e '{m.ClassId}' em W={sw} (ox={overlapX:F1}, oy={overlapY:F1}).");
                    }
                }

                Assert.IsTrue(foundSucateiro, "G1 · SUCATEIRO deve existir na constelação.");
            }
        }

        [Test]
        public void ConstellationFullscreenUi_ScrollViewOrder_DedicatedLegendOutsideStage_AndUniqueHeroesAtBottom()
        {
            var holder = new GameObject("ProfessionsConstellationFullscreenTestHost");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                var hero = new CombatUnitState
                {
                    UnitId = "hero_main",
                    Name = "Aelira",
                    Level = 4,
                    ArcanaClassId = "bio_alquimista"
                };

                modal.Initialize(uiMgr, starterUnit: hero);
                modal.Open(CharacterModalTab.Professions);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(panel, "Painel fullscreen da ficha deve existir.");

                var muralRoot = panel.Q("professions_mural_root");
                Assert.IsNotNull(muralRoot, "Container raiz do Mural dos 22 Arcanos deve existir.");

                var scroll = muralRoot.Q<ScrollView>("professions_mural_scroll");
                Assert.IsNotNull(scroll, "ScrollView vertical suave deve envolver a Constelação e os blocos inferiores.");
                Assert.AreEqual(ScrollViewMode.Vertical, scroll.mode, "ScrollView da constelação deve rolar na vertical.");
                Assert.AreEqual(ScrollerVisibility.Auto, scroll.verticalScrollerVisibility, "Scrollbar vertical deve estar habilitada.");

                var legendBar = muralRoot.Q("professions_constellation_legend");
                var stage = muralRoot.Q("professions_constellation_stage");
                var footer = muralRoot.Q("professions_mural_footer");
                var uniqueHeroes = muralRoot.Q("professions_unique_heroes_section");

                Assert.IsNotNull(legendBar, "Barra dedicada de legenda/filtros deve existir.");
                Assert.IsNotNull(stage, "Palco monumental da Constelação deve existir.");
                Assert.IsNotNull(footer, "Resumo complementar de classe deve existir abaixo da Constelação.");
                Assert.IsNotNull(uniqueHeroes, "Seção HERÓIS ÚNICOS · CLASSES DE PARTY deve existir no final do scroll.");

                // Legenda dedicada NUNCA pode estar dentro do palco sobrepondo G1 · SUCATEIRO ou outros nós!
                Assert.IsNull(stage.Q("professions_constellation_legend"),
                    "A barra de legenda deve ficar FORA de professions_constellation_stage para jamais sobrepor nós nem conexões.");
                Assert.IsNotNull(legendBar.Q<Button>("professions_filter_all"));
                Assert.IsNotNull(legendBar.Q<Button>("professions_filter_ordem"));
                Assert.IsNotNull(legendBar.Q<Button>("professions_filter_equilibrio"));
                Assert.IsNotNull(legendBar.Q<Button>("professions_filter_caos"));

                // Ordem vertical estrita dentro do ScrollView: Legenda -> Constelação -> Footer -> Heróis Únicos no final de tudo!
                var scrollContent = scroll.contentContainer;
                int legendIdx = scrollContent.IndexOf(legendBar);
                int stageIdx = scrollContent.IndexOf(stage);
                int footerIdx = scrollContent.IndexOf(footer);
                int uniqueIdx = scrollContent.IndexOf(uniqueHeroes);

                Assert.GreaterOrEqual(legendIdx, 0, "Legenda dedicada deve ser filha direta do ScrollView.");
                Assert.Greater(stageIdx, legendIdx, "Constelação deve aparecer logo abaixo da barra dedicada de legenda.");
                Assert.Greater(footerIdx, stageIdx, "Painel complementar de resumo deve ficar abaixo da Constelação.");
                Assert.Greater(uniqueIdx, stageIdx, "HERÓIS ÚNICOS deve ficar abaixo da Constelação.");
                Assert.Greater(uniqueIdx, footerIdx, "HERÓIS ÚNICOS deve ficar no final de tudo no scroll.");

                // Altura monumental do palco e diâmetro mínimo (>= 108px) em todos os 22 medalhões montados
                Assert.GreaterOrEqual(stage.style.minHeight.value.value, 1200f,
                    "Palco da constelação deve ter altura dedicada monumental (>= 1200px).");

                var allProfiles = ArcanaProfessionCatalog.AllProfiles;
                Assert.AreEqual(22, allProfiles.Count);
                for (int i = 0; i < allProfiles.Count; i++)
                {
                    var card = stage.Q("profession_card_" + allProfiles[i].ClassId);
                    Assert.IsNotNull(card, $"Nó visual ausente para {allProfiles[i].ClassId}.");
                    Assert.GreaterOrEqual(card.style.width.value.value, 108f,
                        $"Medalhão visual de '{allProfiles[i].ClassId}' deve ter largura >= 108px (obtido {card.style.width.value.value:F1}px).");
                }

                // Modo Tela Cheia expandido aplica Position.Absolute + Auto sem bloqueio de inline style e restaura com limpeza total
                Assert.IsNotNull(muralRoot.Q<Button>("professions_fullscreen_toggle_btn"));
                modal.SetProfessionsFullscreenExpanded(true);
                Assert.IsTrue(modal.IsProfessionsFullscreenExpanded);
                Assert.IsTrue(muralRoot.ClassListContains("pd-prof-mural--fullscreen"));
                Assert.AreEqual(Position.Absolute, muralRoot.style.position.value, "Em modo Tela Cheia, position deve ser Absolute.");
                Assert.AreEqual(4f, muralRoot.style.left.value.value, 0.01f);
                Assert.AreEqual(4f, muralRoot.style.top.value.value, 0.01f);
                Assert.AreEqual(4f, muralRoot.style.right.value.value, 0.01f);
                Assert.AreEqual(4f, muralRoot.style.bottom.value.value, 0.01f);
                Assert.AreEqual(StyleKeyword.Auto, muralRoot.style.width.keyword, "Width em Tela Cheia deve ser Auto para respeitar left/right.");
                Assert.AreEqual(StyleKeyword.Auto, muralRoot.style.height.keyword, "Height em Tela Cheia deve ser Auto para respeitar top/bottom.");
                Assert.AreSame(panel, muralRoot.parent, "Em modo Tela Cheia, o mural deve expandir diretamente sobre o painel full-screen.");
                Assert.IsNotNull(panel.Q("professions_mural_root"));

                modal.SetProfessionsFullscreenExpanded(false);
                Assert.IsFalse(modal.IsProfessionsFullscreenExpanded);
                Assert.IsFalse(muralRoot.ClassListContains("pd-prof-mural--fullscreen"));
                Assert.AreEqual(Position.Relative, muralRoot.style.position.value);
                Assert.AreEqual(Length.Percent(100), muralRoot.style.width.value);
                Assert.AreEqual(Length.Percent(100), muralRoot.style.height.value);

                // Trocar para outra aba restaura o padding/borda inline do _leftContentContainer (zero vazamento para a ficha!)
                var leftHost = panel.Q("character_sidebar_content");
                Assert.IsNotNull(leftHost);
                modal.Open(CharacterModalTab.Inventory);
                Assert.AreEqual(StyleKeyword.Null, leftHost.style.paddingTop.keyword, "paddingTop inline não pode vazar para outras abas.");
                Assert.AreEqual(StyleKeyword.Null, leftHost.style.paddingBottom.keyword, "paddingBottom inline não pode vazar para outras abas.");
                Assert.AreEqual(StyleKeyword.Null, leftHost.style.paddingLeft.keyword, "paddingLeft inline não pode vazar para outras abas.");
                Assert.AreEqual(StyleKeyword.Null, leftHost.style.paddingRight.keyword, "paddingRight inline não pode vazar para outras abas.");
                Assert.AreEqual(StyleKeyword.Null, leftHost.style.borderRightWidth.keyword, "borderRightWidth inline não pode vazar para outras abas.");

                modal.Close();
            }
            finally
            {
                var stageRoot = GameObject.Find("Hero3DInspectionStageRoot");
                if (stageRoot != null) Object.DestroyImmediate(stageRoot);
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void ProfessionsConstellation_HonestReadinessUi_NeverFalselyHighlightsLockedClassesAndClaimsReadyTrials()
        {
            var holder = new GameObject("ProfessionsReadinessUiTestHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                var hero = new CombatUnitState
                {
                    UnitId = "hero_readiness_ui",
                    Name = "Kael",
                    Level = 12,
                    ArcanaClassId = "sucateiro",
                    ActiveJob = JobType.Colonist
                };
                ExperienceSystem.GrantJobPoints(hero, JobType.Colonist, 150); // Sucateiro Nv.2

                modal.Initialize(uiMgr, starterUnit: hero);
                modal.Open(CharacterModalTab.Professions);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                var stage = panel.Q("professions_constellation_stage");
                Assert.IsNotNull(stage);

                // No Cap. 0, Atirador de Fótons (Cap.1) e Arcanista de Plasma (Cap.2) NÃO podem exibir chip PRONTO/DESBLOQUEAR!
                Assert.IsNull(stage.Q("profession_chip_ready_atirador_fotons"),
                    "Atirador de Fótons bloqueado por Capítulo 1 nunca pode exibir chip pronto/desbloquear.");
                Assert.IsNull(stage.Q("profession_chip_ready_arcanista_plasma"),
                    "Arcanista de Plasma bloqueado por Capítulo 2 nunca pode exibir chip pronto/desbloquear.");
                Assert.IsNull(stage.Q("profession_chip_trial_available_arcanista_plasma"),
                    "Arcanista de Plasma bloqueado por Capítulo 2 não pode exibir chip de provação disponível.");

                // Popup de classe bloqueada por capítulo não exibe botão de aceitar nem resgatar, e mostra bloqueio explícito
                modal.ShowProfessionUnlockModal("arcanista_plasma");
                Assert.IsNull(panel.Q("profession_popup_accept_trial_btn"),
                    "Classe bloqueada por capítulo não pode exibir botão de aceitar provação.");
                Assert.IsNull(panel.Q("profession_popup_claim_unlock_btn"),
                    "Classe bloqueada por capítulo não pode exibir botão de resgatar.");
                Assert.IsNotNull(panel.Q("profession_popup_blocker_pill"),
                    "Popup deve informar explicitamente o motivo do bloqueio.");

                // Vanguarda (Cap. 0 + Sucateiro Nv.2) tem Provação disponível e exibe chip/botão de Provação (não DESBLOQUEAR)
                modal.CloseProfessionUnlockModal();
                Assert.IsNull(stage.Q("profession_chip_ready_vanguarda"),
                    "Vanguarda sem provação concluída não deve exibir chip DESBLOQUEAR.");
                Assert.IsNotNull(stage.Q("profession_chip_trial_available_vanguarda"),
                    "Vanguarda elegível no Cap. 0 deve exibir chip PROVAÇÃO.");

                modal.ShowProfessionUnlockModal("vanguarda");
                Assert.IsNotNull(panel.Q("profession_popup_accept_trial_btn"),
                    "Vanguarda com pré-requisitos e capítulo cumpridos deve exibir botão de aceitar provação.");

                modal.Close();
            }
            finally
            {
                var stageRoot = GameObject.Find("Hero3DInspectionStageRoot");
                if (stageRoot != null) Object.DestroyImmediate(stageRoot);
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }
    }
}
