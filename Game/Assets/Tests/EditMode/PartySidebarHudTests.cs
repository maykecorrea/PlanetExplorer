using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class PartySidebarHudTests
    {
        [Test]
        public void Sidebar_ShowsLevelBadge_AndBuffIconsWithTimerBelowPortrait()
        {
            var canvas = new GameObject("SidebarBuffTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var f = HudPartyFrame.Build(canvas.transform);
                var buffs = new List<PlanetDiscover.Presentation.UI.HeroActiveEffectViewData>
                {
                    new PlanetDiscover.Presentation.UI.HeroActiveEffectViewData
                    {
                        Key = "st:Haste", Kind = PlanetDiscover.Presentation.UI.HeroEffectKind.Buff, Title = "Pressa",
                        StatusType = PlanetDiscover.Core.Combat.StatusEffectType.Haste, RemainingSeconds = 18f, Accent = Color.cyan
                    }
                };
                f.Refresh(new PartyMemberView { MemberId = "valerius_korr", Name = "Valerius Korr", Hp = 10, MaxHp = 10, Level = 7, Buffs = buffs }, PartnerAiMode.Defensive);

                var row = f.Root.Find("PartyRow0");
                Assert.IsNotNull(row);
                var badge = row.Find("Body/LevelBadge");
                Assert.IsNotNull(badge);
                Assert.IsTrue(badge.gameObject.activeSelf, "Selo de nível sempre visível.");
                Assert.AreEqual("Nv. 7", badge.GetComponentInChildren<UnityEngine.UI.Text>().text);
                var strip = row.Find("BuffStrip");
                Assert.IsTrue(strip.gameObject.activeSelf, "Faixa de buffs aparece com buffs ativos.");
                Assert.AreEqual("18s", strip.Find("Buff0/Timer").GetComponent<UnityEngine.UI.Text>().text);
                Assert.AreEqual(HudPartyFrame.RowHeight + HudPartyFrame.BuffStripHeight, f.Root.sizeDelta.y, 0.01f);

                f.Refresh(new PartyMemberView { MemberId = "valerius_korr", Name = "Valerius Korr", Hp = 10, MaxHp = 10, Level = 7 }, PartnerAiMode.Defensive);
                Assert.IsFalse(strip.gameObject.activeSelf);
                Assert.AreEqual(HudPartyFrame.RowHeight, f.Root.sizeDelta.y, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void Sidebar_StacksOneRowPerPartner_BelowIdentityCard_WithCutoutFaces()
        {
            var canvas = new GameObject("SidebarTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var f = HudPartyFrame.Build(canvas.transform);
                f.Refresh(new List<PartyMemberView>
                {
                    new PartyMemberView { MemberId = "valerius_korr", Name = "Valerius Korr", Hp = 600, MaxHp = 640, Mp = 90, MaxMp = 120 },
                    new PartyMemberView { MemberId = "koor_dwarf", Name = "Koor", Hp = 300, MaxHp = 520 },
                    new PartyMemberView { MemberId = "aria", Name = "Aria", Hp = 0, MaxHp = 410, IsDowned = true }
                }, PartnerAiMode.Defensive);

                Assert.AreEqual(3, f.VisibleRows);
                Assert.GreaterOrEqual(HudPartyFrame.Top, 16f + 112f, "A barra lateral não pode cobrir o cartão de identidade / retrato do herói.");
                Assert.AreEqual(3 * HudPartyFrame.RowHeight + 2 * HudPartyFrame.RowGap, f.Root.sizeDelta.y, 0.01f);
                Assert.IsNotNull(HudPartyFrame.LoadCutout("valerius_korr"), "Busto recortado (alpha) do Valerius.");
                Assert.AreEqual("tank", HudPartyFrame.RoleKey(new PartyMemberView { MemberId = "valerius_korr" }));
                Assert.IsNull(f.Root.GetComponent<UnityEngine.UI.Image>(), "Sem caixa/moldura atrás da lista.");

                f.Refresh(new PartyMemberView { MemberId = "valerius_korr", Name = "Valerius Korr", Hp = 1, MaxHp = 1 }, PartnerAiMode.Follow);
                Assert.AreEqual(1, f.VisibleRows);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
