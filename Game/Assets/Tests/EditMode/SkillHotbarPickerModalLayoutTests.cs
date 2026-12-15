using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    public class SkillHotbarPickerModalLayoutTests
    {
        [Test]
        public void Columns_GrowWithWidth_AndNeverBelowOne()
        {
            Assert.AreEqual(1, SkillHotbarPickerModal.ColumnsFor(100f));
            Assert.AreEqual(1, SkillHotbarPickerModal.ColumnsFor(400f));
            Assert.AreEqual(2, SkillHotbarPickerModal.ColumnsFor(720f));
            Assert.AreEqual(3, SkillHotbarPickerModal.ColumnsFor(1060f));
        }

        [Test]
        public void Tier_FollowsRequiredLevel()
        {
            Assert.AreEqual(0, SkillHotbarPickerModal.TierOf(new ClassSkillBarSlotData { RequiredLevel = 1 }));
            Assert.AreEqual(1, SkillHotbarPickerModal.TierOf(new ClassSkillBarSlotData { RequiredLevel = 5 }));
            Assert.AreEqual(2, SkillHotbarPickerModal.TierOf(new ClassSkillBarSlotData { RequiredLevel = 15 }));
            Assert.AreEqual(3, SkillHotbarPickerModal.TierOf(new ClassSkillBarSlotData { RequiredLevel = 40 }));
            Assert.AreEqual(0, SkillHotbarPickerModal.TierOf(null));
        }

        [Test]
        public void ProceduralFrame_HasNineSliceBorder()
        {
            PdProceduralUiSprites.ResetForTests();
            var sp = PdProceduralUiSprites.OrnateFrame;
            Assert.IsNotNull(sp);
            Assert.AreEqual(PdProceduralUiSprites.OrnateFrameBorder, sp.border.x, 0.01f);
            Assert.IsNotNull(PdProceduralUiSprites.PlateFill);
            Assert.IsNotNull(PdProceduralUiSprites.PlateBorderSprite);
            Assert.IsNotNull(PdProceduralUiSprites.SoftGlow);
        }
    }
}
