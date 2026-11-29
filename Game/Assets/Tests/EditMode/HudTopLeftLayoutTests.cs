using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class HudTopLeftLayoutTests
    {
        [Test]
        public void LayoutTokens_UseEightTwelveScale_AndCardIsShorterThanOld440()
        {
            Assert.AreEqual(8f, HudTopLeftLayout.Space8);
            Assert.AreEqual(12f, HudTopLeftLayout.Space12);
            Assert.AreEqual(16f, HudTopLeftLayout.Space16);
            Assert.AreEqual(116f, HudTopLeftLayout.CardHeight);
            Assert.Greater(HudTopLeftLayout.PartyTop, 16f + 112f);
            float hugged = HudTopLeftLayout.WidthForTextColumn(220f);
            Assert.Less(hugged, 440f, "Largura acompanha o texto, não fica presa em 440");
            Assert.GreaterOrEqual(hugged, HudTopLeftLayout.MinCardWidth);
        }

        [Test]
        public void IdentityCard_HugsContent_LevelSitsBesideName_PartyMatchesWidth()
        {
            var canvasGo = new GameObject("IdCardCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new GameSession(9101);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var compact = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
                compact.Initialize(canvasGo.transform, session, showSkillSlots: false);

                var card = canvasGo.transform.Find("CompactHeroIdentityCard") as RectTransform;
                Assert.IsNotNull(card, "Cartão de identidade");
                Assert.Less(card.sizeDelta.x, 430f, "Sem espaço morto à direita de Minerais / Nv.");
                Assert.AreEqual(HudTopLeftLayout.CardHeight, card.sizeDelta.y, 0.01f);

                var name = card.Find("HeroHdr") as RectTransform;
                var level = card.Find("LvTxt") as RectTransform;
                Assert.IsNotNull(name);
                Assert.IsNotNull(level);
                Assert.Greater(level.anchoredPosition.x, name.anchoredPosition.x + 8f, "Nv. logo após o nome");
                Assert.Less(Mathf.Abs(level.anchoredPosition.y - name.anchoredPosition.y), 8f, "Nv. na mesma linha do nome");
                float levelRight = level.anchoredPosition.x + level.sizeDelta.x;
                Assert.Less(levelRight, card.sizeDelta.x - 4f, "Nv. não é empurrado para a borda direita do cartão");

                var party = HudPartyFrame.Build(canvasGo.transform);
                party.Refresh(new PartyMemberView { MemberId = "valerius_korr", Name = "Valerius Korr", Hp = 1, MaxHp = 1 }, PartnerAiMode.Defensive);
                Assert.AreEqual(card.sizeDelta.x, party.Root.sizeDelta.x, 0.51f, "Linhas da party com a mesma largura do cartão");
                Assert.AreEqual(HudTopLeftLayout.Margin, party.Root.anchoredPosition.x, 0.51f, "Party alinhada à esquerda com o cartão");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
