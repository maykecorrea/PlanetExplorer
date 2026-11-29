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
