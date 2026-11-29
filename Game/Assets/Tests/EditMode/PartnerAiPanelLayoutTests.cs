using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class PartnerAiPanelLayoutTests
    {
        [TearDown]
        public void TearDown()
        {
            CharacterPortraitCatalog.ResetActiveHeroForTests();
            PartyUiKit.ResetCacheForTests();
            OrnateUiFrames.ResetTextureCacheForTests();
        }

        [Test]
        public void LeaderRow_UsesJourneyHeroNameAndChosenPortraitId()
        {
            var s = new GameSession(8811);
            try
            {
                s.ConfigureNewGameHero("Aelira", true, CharacterPortraitCatalog.DefaultFemalePortraitId);
                var heroine = PartyCompanionDirector.BuildLeaderMemberView(s);
                Assert.AreEqual("Aelira", heroine.Name);
                Assert.AreEqual(CharacterPortraitCatalog.DefaultFemalePortraitId, heroine.PortraitKey);
                Assert.IsTrue(heroine.IsLeader);
                var heroineTex = PartnerAiControlPanel.LoadCatalogPortrait(heroine);
                Assert.IsNotNull(heroineTex, "Retrato da heroína deve resolver pelo HeroPortraitId");
                Assert.IsTrue(heroineTex.name.Contains(CharacterPortraitCatalog.DefaultFemalePortraitId),
                    "Esperado retrato e2557c69, veio " + heroineTex.name);
                Assert.IsFalse(heroineTex.name.Contains(CharacterPortraitCatalog.DefaultMalePortraitId),
                    "Não pode mostrar o retrato do Kael quando a líder é a Aelira");

                s.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var hero = PartyCompanionDirector.BuildLeaderMemberView(s);
                Assert.AreEqual("Kael", hero.Name);
                Assert.AreEqual(CharacterPortraitCatalog.DefaultMalePortraitId, hero.PortraitKey);
                var heroTex = PartnerAiControlPanel.LoadCatalogPortrait(hero);
                Assert.IsNotNull(heroTex);
                Assert.IsTrue(heroTex.name.Contains(CharacterPortraitCatalog.DefaultMalePortraitId),
                    "Esperado retrato bb900844, veio " + heroTex.name);
            }
            finally
            {
                s.Dispose();
            }
        }

        [Test]
        public void GroupPortraits_UseCutoutWithoutFaceFrame_ColumnFits_HintsAreReadable()
        {
            var host = new GameObject("AiPanelLayoutHost");
            try
            {
                var panel = host.AddComponent<PartnerAiControlPanel>();
                panel.Build(host.transform);
                var settings = new PartnerAiSettings { MemberId = "valerius_korr", Mode = PartnerAiMode.Defensive };
                panel.Open(settings, new List<PartyMemberView>
                {
                    new PartyMemberView
                    {
                        MemberId = "hero",
                        Name = "Aelira",
                        Role = "Líder",
                        Hp = 100,
                        MaxHp = 100,
                        IsLeader = true,
                        PortraitKey = CharacterPortraitCatalog.DefaultFemalePortraitId
                    },
                    new PartyMemberView
                    {
                        MemberId = "valerius_korr",
                        Name = "Valerius",
                        Role = "Companheiro",
                        Hp = 80,
                        MaxHp = 80,
                        PortraitKey = "valerius_korr"
                    }
                });
                panel.ApplyAnim(2f);

                Assert.Less(panel.CardRect.sizeDelta.y, 1020f, "A moldura 9-slice deve encolher abaixo dos 1020 px");
                Assert.LessOrEqual(panel.CardRect.sizeDelta.y, 960f, "Altura do painel deve caber no conteúdo (moldura 9-slice, não 1020 fixos)");
                Assert.GreaterOrEqual(panel.CardRect.sizeDelta.y, 640f);

                var reset = FindChild(panel.CardRect, "BtnReset");
                Assert.IsNotNull(reset, "Restaurar padrão deve existir");
                var membersCol = FindChild(panel.CardRect, "Members");
                Assert.IsNotNull(membersCol);
                int memberCount = 0;
                float lastMemberBottom = 0f;
                foreach (Transform c in membersCol)
                {
                    if (c.name.StartsWith("Member"))
                    {
                        memberCount++;
                        var rt = (RectTransform)c;
                        lastMemberBottom = Mathf.Min(lastMemberBottom, rt.anchoredPosition.y - rt.sizeDelta.y);
                    }
                }
                Assert.AreEqual(2, memberCount);
                Assert.LessOrEqual(reset.anchoredPosition.y, lastMemberBottom - PartnerAiControlPanel.Space8 + 1f,
                    "Restaurar padrão deve ficar logo abaixo da lista, não no fundo do poço");
                Assert.Greater(reset.anchoredPosition.y, lastMemberBottom - 80f,
                    "Não deixar um vão enorme entre o último membro e Restaurar padrão");

                foreach (Transform c in membersCol)
                {
                    if (!c.name.StartsWith("Member")) continue;
                    var slot = c.Find("Slot");
                    Assert.IsNotNull(slot, "A linha do membro mantém o slot do retrato");
                    Assert.IsNull(slot.Find("F"), "Sem overlay de moldura no rosto");
                    var raw = slot.GetComponent<RawImage>();
                    Assert.IsNotNull(raw);
                    if (raw.texture != null)
                        Assert.IsTrue(raw.texture.name.EndsWith("_cut") || raw.texture.name.Contains("char_portrait"),
                            "Retrato deve ser o recorte (ou o jpg do catálogo), veio " + raw.texture.name);
                    foreach (var img in slot.GetComponentsInChildren<Image>(true))
                    {
                        if (img.sprite != null && img.sprite.texture != null)
                            Assert.IsFalse((img.sprite.texture.name ?? "").Contains("card_slot")
                                           || (img.sprite.texture.name ?? "").Contains("frame_portrait"),
                                "O rosto não pode ter caixa/anel: " + img.sprite.texture.name);
                    }
                }

                var hints = FindChild(panel.CardRect, "Hints");
                Assert.IsNotNull(hints);
                var hintTexts = new List<string>();
                foreach (var tx in hints.GetComponentsInChildren<Text>(true))
                    if (!string.IsNullOrWhiteSpace(tx.text)) hintTexts.Add(tx.text.Trim());
                CollectionAssert.Contains(hintTexts, "Esc");
                CollectionAssert.Contains(hintTexts, "Fechar");
                CollectionAssert.Contains(hintTexts, "1-4");
                CollectionAssert.Contains(hintTexts, "Modo");
                CollectionAssert.DoesNotContain(hintTexts, "/");
                foreach (var tx in hints.GetComponentsInChildren<Text>(true))
                {
                    if (tx.name != "K") continue;
                    Assert.GreaterOrEqual(tx.fontSize, 11, "Keycap do rodapé deve ser legível (estilo Atalhos)");
                }

                // Botões de opção da mesma fileira: altura igual e espaçamento 8.
                foreach (var hl in panel.CardRect.GetComponentsInChildren<HorizontalLayoutGroup>(true))
                {
                    if (hl.transform.name != "Chips") continue;
                    Assert.AreEqual(PartnerAiControlPanel.ChipSpacing, hl.spacing, 0.01f);
                    float h = -1f;
                    int n = 0;
                    foreach (Transform child in hl.transform)
                    {
                        var le = child.GetComponent<LayoutElement>();
                        if (le != null)
                        {
                            n++;
                            if (h < 0f) h = le.preferredHeight;
                            Assert.AreEqual(h, le.preferredHeight, 0.1f, "Chips da mesma fileira com a mesma altura");
                            Assert.AreEqual(PartnerAiControlPanel.ChipHeight, le.preferredHeight, 0.1f);
                        }
                    }
                    Assert.Greater(n, 1, "Fileira de opções deve ter mais de um botão");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void MemberRow_StacksNameThenSubtitleThenHp_WithGapAndNoOverlap()
        {
            var host = new GameObject("AiPanelRowStackHost");
            try
            {
                var panel = host.AddComponent<PartnerAiControlPanel>();
                panel.Build(host.transform);
                panel.Open(new PartnerAiSettings { MemberId = "valerius_korr" }, new List<PartyMemberView>
                {
                    new PartyMemberView
                    {
                        MemberId = "hero",
                        Name = "Aelira",
                        Role = "Líder · Herdeira de ANU",
                        Hp = 107,
                        MaxHp = 107,
                        IsLeader = true,
                        PortraitKey = CharacterPortraitCatalog.DefaultFemalePortraitId
                    },
                    new PartyMemberView
                    {
                        MemberId = "valerius_korr",
                        Name = "Valerius",
                        Role = "Grão-Arquiteto da Lâmina",
                        Hp = 82,
                        MaxHp = 90,
                        PortraitKey = "valerius_korr"
                    }
                });
                panel.ApplyAnim(2f);
                Canvas.ForceUpdateCanvases();

                int rows = 0;
                foreach (var row in panel.CardRect.GetComponentsInChildren<RectTransform>(true))
                {
                    if (row.name == null || !row.name.StartsWith("Member")) continue;
                    if (row.parent == null || row.parent.name != "Members") continue;
                    rows++;
                    var name = row.Find("Name") as RectTransform;
                    var role = row.Find("Role") as RectTransform;
                    var hp = row.Find("Hp") as RectTransform;
                    Assert.IsNotNull(name);
                    Assert.IsNotNull(role);
                    Assert.IsNotNull(hp);

                    float nameBottom = -name.anchoredPosition.y + name.sizeDelta.y;
                    float roleTop = -role.anchoredPosition.y;
                    float roleBottom = roleTop + role.sizeDelta.y;
                    float hpTop = -hp.anchoredPosition.y;
                    Assert.GreaterOrEqual(roleTop, nameBottom - 0.5f, row.name + ": subtítulo deve ficar abaixo do nome");
                    Assert.GreaterOrEqual(hpTop, roleBottom + 4f - 0.5f, row.name + ": a barra de HP não pode cobrir o subtítulo");
                    Assert.LessOrEqual(hpTop - roleBottom, 6.5f, row.name + ": folga entre subtítulo e barra deve ser 4–6 px");
                    Assert.AreEqual(PartnerAiControlPanel.MemberRoleHeight, role.sizeDelta.y, 0.1f);
                    Assert.AreEqual(PartnerAiControlPanel.MemberHpHeight, hp.sizeDelta.y, 0.1f);
                    Assert.AreEqual(PartnerAiControlPanel.MemberRowHeight, row.sizeDelta.y, 0.1f);

                    var roleTx = role.GetComponent<Text>();
                    Assert.IsNotNull(roleTx);
                    Assert.IsFalse(roleTx.resizeTextForBestFit, "Subtítulo é 1 linha com reticências, não best-fit");
                    Assert.AreEqual(HorizontalWrapMode.Overflow, roleTx.horizontalOverflow);
                    Assert.IsFalse(string.IsNullOrEmpty(roleTx.text));
                    float roleW = role.rect.width > 1f ? role.rect.width : 380f + role.sizeDelta.x;
                    Assert.LessOrEqual(roleTx.preferredWidth, roleW + 0.5f,
                        row.name + ": subtítulo deve caber em 1 linha (reticências se for longo). texto=" + roleTx.text);
                }
                Assert.AreEqual(2, rows);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static RectTransform FindChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t as RectTransform;
            return null;
        }
    }
}
