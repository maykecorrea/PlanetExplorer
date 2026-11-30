using NUnit.Framework;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class PartyRowCosmicThemeTests
    {
        [Test]
        public void RoleAccents_AreDistinct_ForTankDpsHealerMagic()
        {
            var roles = new[] { TrustAiRole.Tank, TrustAiRole.DamageDealer, TrustAiRole.Healer, TrustAiRole.MagicBurster };
            for (int a = 0; a < roles.Length; a++)
                for (int b = a + 1; b < roles.Length; b++)
                    Assert.AreNotEqual(RpgPreBattlePanels.RoleAccent(roles[a]), RpgPreBattlePanels.RoleAccent(roles[b]), roles[a] + " x " + roles[b]);
            Assert.AreEqual("DPS", RpgPreBattlePanels.RoleDisplayName(TrustAiRole.DamageDealer));
        }

        [Test]
        public void MemberRow_IsNeonGlass_NoArtBlocks_NoPortraitFrame_ThemedButtons()
        {
            int cycled = 0, removed = 0;
            var row = RpgPreBattlePanels.BuildPartyMemberRow("SLOT 2", "Valerius Korr", TrustAiRole.Tank, 21f,
                null, () => cycled++, () => removed++);

            var skin = CosmicSkin.Get(row);
            Assert.IsNotNull(skin, "Linha com pele neon");
            Assert.AreEqual(CosmicSurface.Badge, skin.Surface);
            Assert.AreEqual(RpgPreBattlePanels.RoleAccent(TrustAiRole.Tank), skin.Accent, "Borda na cor do papel");
            var bi = row.style.backgroundImage;
            Assert.IsTrue(bi.keyword != StyleKeyword.Undefined || (bi.value.texture == null && bi.value.sprite == null), "Sem arte frame_card_slot (blocos brancos)");
            Assert.IsFalse(row.ClassListContains("pd-card"));
            Assert.AreEqual(8f, row.style.paddingTop.value.value);
            Assert.AreEqual(12f, row.style.paddingLeft.value.value);

            var portrait = row.Q(CharacterPortraitView.FrameObjectName);
            Assert.IsNotNull(portrait);
            Assert.AreEqual(0f, portrait.style.borderTopWidth.value, "Retrato sem moldura");
            Assert.AreEqual(RpgPreBattlePanels.PartyRowPortraitSize, portrait.style.width.value.value);

            var cycle = row.Q<Button>("PartyCycleRole");
            var rem = row.Q<Button>("PartyRemove");
            Assert.IsNotNull(CosmicSkin.Get(cycle), "TROCAR PAPEL no tema");
            Assert.IsNotNull(CosmicSkin.Get(rem), "REMOVER no tema");
            Assert.AreEqual("TROCAR PAPEL", cycle.text);
            Assert.AreEqual("REMOVER", rem.text);
            Assert.AreEqual("TANK", row.Q("PartyMemberRole").Q<Label>("BadgeText").text);
        }

        [Test]
        public void LeaderRow_HasNoActionButtons()
        {
            var row = RpgPreBattlePanels.BuildPartyMemberRow("★ LÍDER", "Herói", TrustAiRole.PlayerControlled, 21f, null, null, null);
            Assert.IsNull(row.Q<Button>("PartyCycleRole"));
            Assert.IsNull(row.Q<Button>("PartyRemove"));
            Assert.AreEqual(CosmicTheme.Gold, CosmicSkin.Get(row).Accent);
        }
    }
}
