using NUnit.Framework;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class HeroStagePanelVisibilityTests
    {
        [Test]
        public void HeroCreation_KeepsTheHeroStageCameraOn_SoTheIdleAnimates()
        {
            Assert.IsTrue(ExclusiveUISuiteController.PanelUsesHeroStage(ExclusivePanelId.HeroCreation), "criação precisa manter a câmera do palco ligada");
            Assert.IsTrue(ExclusiveUISuiteController.PanelUsesHeroStage(ExclusivePanelId.SplitCharacterModal));
            Assert.IsTrue(ExclusiveUISuiteController.PanelUsesHeroStage(ExclusivePanelId.EquipmentAndGearSwap));
            Assert.IsFalse(ExclusiveUISuiteController.PanelUsesHeroStage(ExclusivePanelId.MainMenu));
            Assert.IsFalse(ExclusiveUISuiteController.PanelUsesHeroStage(ExclusivePanelId.Settings));
        }
    }
}
