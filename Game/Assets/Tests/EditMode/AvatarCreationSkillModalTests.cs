using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.UI.CharacterCreation;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode AAA da Tela de Criação de Avatar (print 11.png / 11.txt):
    /// - Ampliação do Modal Direito e dos Cartões Tarô de Classes (G1) com safe-area calibrada sem corte;
    /// - Remoção do bloco apertado de "Habilidade Inicial" de dentro do card de atributos (mantendo compatibilidade legada);
    /// - Dock / Lista Vertical Externa de Habilidades FORA do modal populada dinamicamente do catálogo real por classe;
    /// - Modal Alert Cósmico 100% Personalizado AAA no hover/foco (moldura 9-slice, medalhão, PlanetDiscoverCosmicTitle,
    ///   pílulas MP/CT/Recarga/Tipo/Elemento/Alcance, descrição tática, escalamento/status e sinergia da classe);
    /// - Clamp inteligente de viewport (720p..21:9) e tradução completa nos 7 idiomas oficiais.
    /// </summary>
    public class AvatarCreationSkillModalTests
    {
        [Test]
        public void EnlargedRightModal_TarotCardsHaveNoInlineSquish_SafeAreaCalibrated_AndCustomArtLoads()
        {
            var host = new GameObject("TestAvatarCreationEnlargedModal");
            try
            {
                var ctrl = host.AddComponent<AvatarCreationScreenController>();
                var root = ctrl.Build(null, null, null);
                Assert.IsNotNull(root);

                var rightModal = root.Q<VisualElement>("cc_right_class_modal");
                Assert.IsNotNull(rightModal, "Modal direito de classes ausente.");
                Assert.IsTrue(rightModal.ClassListContains("cc-side-modal--right"),
                    "Modal direito deve usar o modificador ampliado cc-side-modal--right.");

                // Cartões Tarô não podem ter override inline apertado (height: 186px removido!)
                var cardsRow = root.Q<VisualElement>("cc_class_cards_row");
                Assert.IsNotNull(cardsRow, "Fileira de cartões de classe ausente.");
                Assert.AreEqual(StyleKeyword.Null, cardsRow.style.height.keyword,
                    "cc_class_cards_row não deve fixar style.height inline apertado (deve obedecer ao USS 2:3 ampliado).");
                Assert.AreEqual(StyleKeyword.Null, cardsRow.style.minHeight.keyword,
                    "cc_class_cards_row não deve fixar style.minHeight inline apertado.");

                // Bloco apertado "Habilidade Inicial" removido visualmente do console de atributos
                var statsBox = root.Q<VisualElement>("cc_class_stats_box");
                Assert.IsNotNull(statsBox);
                Assert.IsNull(statsBox.Q<VisualElement>("cc_kit_skill_row"),
                    "O bloco apertado cc_kit_skill_row deve ser removido de dentro do console de atributos.");
                Assert.IsNotNull(statsBox.Q<Label>("cc_stats_skills_pointer"),
                    "Console de atributos deve exibir o apontador discreto ligando à lista externa de habilidades.");

                // Compatibilidade legada preservada oculta para não quebrar testes existentes
                var legacySkillLbl = root.Q<Label>("cc_kit_skill_val");
                Assert.IsNotNull(legacySkillLbl);
                Assert.IsTrue(legacySkillLbl.ClassListContains("cc-class-summary"),
                    "cc_kit_skill_val deve permanecer oculto via cc-class-summary para compatibilidade legada.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(legacySkillLbl.text));

                // Artes exclusivas AAA geradas em Resources/Textures/UI/CharacterCreation/
                var alertFrame = Resources.Load<Texture2D>(AvatarCreationSkillCatalogHelper.AlertFrameResource);
                var medallion = Resources.Load<Texture2D>(AvatarCreationSkillCatalogHelper.AlertMedallionResource);
                var dockFrame = Resources.Load<Texture2D>(AvatarCreationSkillCatalogHelper.SkillsDockFrameResource);
                Assert.IsNotNull(alertFrame, "frame_cc_skill_alert_modal.png ausente em Resources/Textures/UI/CharacterCreation/.");
                Assert.IsNotNull(medallion, "medallion_cc_skill_alert.png ausente em Resources/Textures/UI/CharacterCreation/.");
                Assert.IsNotNull(dockFrame, "frame_cc_skills_dock.png ausente em Resources/Textures/UI/CharacterCreation/.");
                Assert.IsNotNull(Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle"),
                    "Fonte PlanetDiscoverCosmicTitle obrigatória para o título do Modal Alert de Habilidades.");

                // Verifica regras USS ampliadas, safe-area anti-corte e blindagem #AvatarCreationScreenRoot
                string ussPath = Path.Combine(Application.dataPath, "Resources/UI/CharacterCreation/AvatarCreationScreen.uss");
                Assert.IsTrue(File.Exists(ussPath), ussPath);
                string uss = File.ReadAllText(ussPath);
                Assert.IsTrue(uss.Contains("#AvatarCreationScreenRoot .cc-side-modal--right"), "USS deve ampliar o modal direito.");
                Assert.IsTrue(uss.Contains("height: 274px;"), "USS deve ampliar a altura dos cartões Tarô para 274px (proporção 2:3).");
                Assert.IsTrue(uss.Contains("bottom: 14.6%;"), "USS deve posicionar a legenda acima da borda inferior da moldura selecionada.");
                Assert.IsTrue(uss.Contains("top: 16.0%;"), "USS deve descer o selo G1 abaixo do cristal superior da moldura selecionada.");
                Assert.IsTrue(uss.Contains("#AvatarCreationScreenRoot .cc-ext-skills-dock"), "USS deve escopar a Dock Externa sob #AvatarCreationScreenRoot.");
                Assert.IsTrue(uss.Contains("#AvatarCreationScreenRoot .cc-skill-alert-modal"), "USS deve escopar o Modal Alert sob #AvatarCreationScreenRoot.");
                Assert.IsTrue(uss.Contains("Fonts/PlanetDiscoverCosmicTitle"), "USS deve estilizar títulos com PlanetDiscoverCosmicTitle.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ExternalSkillsDock_LivesOutsideRightModal_AndUpdatesLiveForSucateiroAndBioAlquimista()
        {
            var host = new GameObject("TestAvatarCreationExternalSkillsDock");
            try
            {
                var ctrl = host.AddComponent<AvatarCreationScreenController>();
                var root = ctrl.Build(null, null, null);
                var rightModal = root.Q<VisualElement>("cc_right_class_modal");
                var dock = root.Q<VisualElement>("cc_external_skills_dock");

                Assert.IsNotNull(rightModal);
                Assert.IsNotNull(dock, "Dock Externa de Habilidades (cc_external_skills_dock) obrigatória.");
                Assert.IsFalse(rightModal.Contains(dock),
                    "A lista de habilidades DEVE ficar FORA do modal direito de classes (nunca aninhada dentro dele).");
                Assert.AreSame(root, dock.parent, "Dock Externa deve estar montada diretamente na raiz para flutuar fora do modal.");

                var view = ctrl.SkillAlertView;
                Assert.IsNotNull(view);
                Assert.IsTrue(view.HasCustomAlertFrameTexture);
                Assert.IsTrue(view.HasCustomMedallionTexture);
                Assert.IsTrue(view.HasCustomDockFrameTexture);

                // Classe padrão: Sucateiro (6 habilidades reais de AetherChroniclesCatalog)
                var sucCatalog = AetherChroniclesCatalog.GetClass(AvatarCustomizationData.StarterClassSucateiro);
                Assert.IsNotNull(sucCatalog);
                Assert.AreEqual(sucCatalog.ActiveSkills.Count, view.SkillCount,
                    "Dock Externa deve listar todas as habilidades reais de Sucateiro.");
                Assert.GreaterOrEqual(view.SkillCount, 6);

                for (int i = 0; i < view.SkillCount; i++)
                {
                    var itemBtn = root.Q<Button>("cc_ext_skill_item_" + i);
                    var iconImg = root.Q<Image>("cc_ext_skill_icon_" + i);
                    var nameLbl = root.Q<Label>("cc_ext_skill_name_" + i);
                    var elemLbl = root.Q<Label>("cc_ext_skill_elem_" + i);

                    Assert.IsNotNull(itemBtn, $"Item de skill #{i} ausente na Dock Externa.");
                    Assert.IsTrue(itemBtn.ClassListContains("pd-has-art-bg"), "Item deve estar blindado com pd-has-art-bg.");
                    Assert.IsNotNull(iconImg?.image, $"Ícone real ausente para skill #{i} ({view.CurrentSkills[i].SkillId}).");
                    Assert.AreNotEqual("white_mock", iconImg.image.name, $"Skill #{i} caiu em mock branco.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(nameLbl?.text));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(elemLbl?.text));
                }

                string firstSucSkillId = view.CurrentSkills[0].SkillId;
                Assert.AreEqual("suc_rush", firstSucSkillId);

                // Troca para Bio-Alquimista: lista externa atualiza ao vivo para as 6 habilidades de Bio-Alquimista
                ctrl.SelectStarterClass(AvatarCustomizationData.StarterClassBioAlquimista);
                var bioCatalog = AetherChroniclesCatalog.GetClass(AvatarCustomizationData.StarterClassBioAlquimista);
                Assert.IsNotNull(bioCatalog);
                Assert.AreEqual(bioCatalog.ActiveSkills.Count, view.SkillCount,
                    "Dock Externa deve atualizar ao vivo todas as habilidades reais de Bio-Alquimista.");
                Assert.AreEqual("alq_nanosoro", view.CurrentSkills[0].SkillId);
                Assert.AreNotEqual(firstSucSkillId, view.CurrentSkills[0].SkillId);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void CustomSkillDetailAlertModal_OpensOnHoverAndFocus_ShowsCompleteTelemetry_AndClosesCleanly()
        {
            var host = new GameObject("TestAvatarCreationSkillAlertHover");
            try
            {
                var ctrl = host.AddComponent<AvatarCreationScreenController>();
                var root = ctrl.Build(null, null, null);
                var view = ctrl.SkillAlertView;
                var alertModal = root.Q<VisualElement>("cc_skill_detail_alert_modal");

                Assert.IsNotNull(view);
                Assert.IsNotNull(alertModal, "Modal Alert personalizado de detalhes da habilidade ausente.");
                Assert.IsFalse(view.IsAlertVisible, "Modal Alert deve iniciar fechado antes do hover.");
                Assert.AreEqual(DisplayStyle.None, alertModal.style.display.value);
                Assert.AreEqual(PickingMode.Ignore, alertModal.pickingMode,
                    "Modal Alert deve usar PickingMode.Ignore para nunca causar flicker de PointerLeave.");

                // Hover na habilidade #4 (Adaptação de Campo — aplica Protect) de Sucateiro
                view.TriggerHoverEnterForSkill(4);
                Assert.IsTrue(view.IsAlertVisible, "Hover/Focus sobre habilidade da lista externa deve abrir o Modal Alert AAA.");
                Assert.AreEqual(DisplayStyle.Flex, alertModal.style.display.value);
                Assert.AreEqual("suc_adapt_armor", view.ActiveSkillData.SkillId);

                var iconImg = root.Q<Image>("cc_skill_alert_icon");
                var kickerLbl = root.Q<Label>("cc_skill_alert_kicker");
                var titleLbl = root.Q<Label>("cc_skill_alert_title");
                var pillMp = root.Q<Label>("cc_skill_alert_pill_mp");
                var pillCt = root.Q<Label>("cc_skill_alert_pill_ct");
                var pillCd = root.Q<Label>("cc_skill_alert_pill_cd");
                var pillType = root.Q<Label>("cc_skill_alert_pill_type");
                var pillElem = root.Q<Label>("cc_skill_alert_pill_elem");
                var pillRange = root.Q<Label>("cc_skill_alert_pill_range");
                var descLbl = root.Q<Label>("cc_skill_alert_desc_val");
                var scalingLbl = root.Q<Label>("cc_skill_alert_scaling_val");
                var statusLbl = root.Q<Label>("cc_skill_alert_status_val");
                var synergyLbl = root.Q<Label>("cc_skill_alert_synergy_val");

                Assert.IsNotNull(iconImg?.image, "Medalhão do Modal Alert deve exibir o ícone real da habilidade.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(kickerLbl?.text));
                Assert.IsFalse(string.IsNullOrWhiteSpace(titleLbl?.text));
                Assert.IsTrue(pillMp.text.Contains("MP"), pillMp.text);
                Assert.IsTrue(pillCt.text.Contains("CT"), pillCt.text);
                Assert.IsFalse(string.IsNullOrWhiteSpace(pillCd.text));
                Assert.IsFalse(string.IsNullOrWhiteSpace(pillType.text));
                Assert.IsFalse(string.IsNullOrWhiteSpace(pillElem.text));
                Assert.IsFalse(string.IsNullOrWhiteSpace(pillRange.text));
                Assert.IsFalse(pillRange.text.Contains("⌖"), "Glifo não suportado pela fonte SDF na pílula de alcance.");
                Assert.IsFalse(pillCd.text.Contains("↻"), "Glifo não suportado pela fonte SDF na pílula de recarga.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(descLbl.text));
                Assert.IsFalse(string.IsNullOrWhiteSpace(scalingLbl.text));
                Assert.IsTrue(statusLbl.text.IndexOf("Protect", StringComparison.OrdinalIgnoreCase) >= 0
                           || statusLbl.text.IndexOf("Prote", StringComparison.OrdinalIgnoreCase) >= 0
                           || statusLbl.text.IndexOf("Escudo", StringComparison.OrdinalIgnoreCase) >= 0
                           || statusLbl.text.IndexOf("Barreira", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Status da skill suc_adapt_armor deveria descrever Protect: '{statusLbl.text}'");
                Assert.IsFalse(string.IsNullOrWhiteSpace(synergyLbl.text));

                // Navegação teclado/gamepad: avança para Ultimate (#5 Instinto do Ponto Zero)
                view.StepSelectedSkillIndex(+1);
                Assert.IsTrue(view.IsAlertVisible);
                Assert.AreEqual("suc_last_stand", view.ActiveSkillData.SkillId);
                Assert.IsTrue(view.ActiveSkillData.IsUltimate);
                Assert.IsTrue(alertModal.ClassListContains("cc-skill-alert-modal--ultimate"));

                // PointerLeave / saída fecha limpo o Modal Alert
                view.TriggerHoverLeaveForSkill(5);
                Assert.IsFalse(view.IsAlertVisible, "PointerLeave deve fechar o Modal Alert de habilidades.");
                Assert.AreEqual(DisplayStyle.None, alertModal.style.display.value);

                // Foco via Gamepad/Teclado na Dock abre e fechar confirmação oculta limpo
                view.SetDockFocused(true);
                Assert.IsTrue(view.IsAlertVisible, "Focar a Dock Externa via teclado/gamepad deve abrir o Modal Alert.");
                ctrl.SetDisplayName("Orion");
                ctrl.OpenConfirmationModal();
                Assert.IsFalse(view.IsAlertVisible, "Abrir popup de confirmação deve ocultar o Modal Alert de habilidades.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SmartViewportClamping_NeverAllowsAlertModalOutsideScreenBounds()
        {
            var resolutions = new[]
            {
                new Vector2(1280f, 720f),
                new Vector2(1600f, 900f),
                new Vector2(1920f, 1080f),
                new Vector2(2560f, 1080f)
            };

            const float modalW = AvatarCreationSkillAlertView.DefaultAlertWidth;
            const float modalH = AvatarCreationSkillAlertView.DefaultAlertHeight;
            const float margin = 18f;

            foreach (var res in resolutions)
            {
                // 1. Âncora típica na Dock Externa (topo, meio e fundo)
                Rect[] anchors =
                {
                    new Rect(res.x - 710f, 8f, 264f, 52f),               // topo extremo
                    new Rect(res.x - 710f, res.y * 0.5f, 264f, 52f),     // centro vertical
                    new Rect(res.x - 710f, res.y - 40f, 264f, 52f),      // fundo extremo
                    new Rect(20f, res.y * 0.4f, 264f, 52f),              // borda esquerda extrema (deve inverter para direita!)
                    Rect.zero                                             // fallback sem layout ainda
                };

                foreach (var anchor in anchors)
                {
                    Vector2 pos = AvatarCreationSkillCatalogHelper.ComputeClampedAlertPosition(
                        anchor, res.x, res.y, modalW, modalH, gap: 14f, margin: margin);

                    Assert.GreaterOrEqual(pos.x, margin, $"Overflow esquerdo em {res} para âncora {anchor}: x={pos.x}");
                    Assert.LessOrEqual(pos.x + modalW, res.x - margin + 0.5f, $"Overflow direito em {res} para âncora {anchor}: right={pos.x + modalW}");
                    Assert.GreaterOrEqual(pos.y, margin, $"Overflow superior em {res} para âncora {anchor}: y={pos.y}");
                    Assert.LessOrEqual(pos.y + modalH, res.y - margin + 0.5f, $"Overflow inferior em {res} para âncora {anchor}: bottom={pos.y + modalH}");
                }
            }
        }

        [Test]
        public void AllSevenLanguages_TranslateSkillsDockAndModalAlertLabels()
        {
            var prevLang = LocalizationCatalog.ActiveLanguage;
            try
            {
                GameLanguage[] allLangs =
                {
                    GameLanguage.BR,
                    GameLanguage.PT,
                    GameLanguage.EN,
                    GameLanguage.FR,
                    GameLanguage.AL,
                    GameLanguage.CH,
                    GameLanguage.AR
                };

                string[] uiKeys =
                {
                    "dock_title",
                    "dock_hint",
                    "stats_skills_pointer",
                    "kicker_class",
                    "kicker_ultimate",
                    "sec_tactical_desc",
                    "sec_scaling",
                    "sec_status",
                    "sec_synergy",
                    "pill_cd",
                    "pill_range",
                    "ct_instant"
                };

                string brDockTitle = AvatarCreationSkillCatalogHelper.TranslateUi("dock_title", GameLanguage.BR);
                foreach (var lang in allLangs)
                {
                    foreach (var key in uiKeys)
                    {
                        string val = AvatarCreationSkillCatalogHelper.TranslateUi(key, lang);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(val), $"Chave '{key}' vazia em {lang}.");
                        Assert.AreNotEqual(key, val, $"Chave '{key}' não traduzida em {lang}.");
                    }

                    if (lang != GameLanguage.BR && lang != GameLanguage.PT)
                    {
                        Assert.AreNotEqual(brDockTitle, AvatarCreationSkillCatalogHelper.TranslateUi("dock_title", lang),
                            $"dock_title deve ser localizado em {lang}.");
                    }

                    var skills = AvatarCreationSkillCatalogHelper.ResolveClassSkills(AvatarCustomizationData.StarterClassSucateiro, lang);
                    Assert.AreEqual(6, skills.Count, $"Sucateiro deve resolver 6 habilidades em {lang}.");
                    for (int i = 0; i < skills.Count; i++)
                    {
                        Assert.IsFalse(string.IsNullOrWhiteSpace(skills[i].DisplayName));
                        Assert.IsFalse(string.IsNullOrWhiteSpace(skills[i].ElementLabel));
                        Assert.IsFalse(string.IsNullOrWhiteSpace(skills[i].DamageTypeLabel));
                        Assert.IsFalse(string.IsNullOrWhiteSpace(skills[i].ScalingSummary));
                        Assert.IsFalse(string.IsNullOrWhiteSpace(skills[i].SynergyNote));
                    }
                }
            }
            finally
            {
                LocalizationCatalog.ActiveLanguage = prevLang;
            }
        }
    }
}
