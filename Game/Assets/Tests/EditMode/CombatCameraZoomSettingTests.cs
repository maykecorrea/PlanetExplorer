using NUnit.Framework;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests
{
    /// <summary>Mini zoom de combate (FOV punch) segue a opção "Balanço da Tela ao Bater (Screen Shake)".</summary>
    public class CombatCameraZoomSettingTests
    {
        private bool _prevAllow;
        private bool _prevShake;

        [SetUp]
        public void SetUp()
        {
            _prevAllow = CombatCameraFeel.AllowEditModeForTests;
            _prevShake = GameSettingsManager.ScreenShakeEnabled;
            CombatCameraFeel.AllowEditModeForTests = true;
            CombatCameraFeel.ResetAll();
        }

        [TearDown]
        public void TearDown()
        {
            CombatCameraFeel.ResetAll();
            CombatCameraFeel.AllowEditModeForTests = _prevAllow;
            GameSettingsManager.SetScreenShakeEnabled(_prevShake);
        }

        [Test]
        public void Rule_FovPunchOnlyWhenScreenShakeOn()
        {
            Assert.IsTrue(CombatCameraFeel.AllowsCombatFovPunch(true));
            Assert.IsFalse(CombatCameraFeel.AllowsCombatFovPunch(false));
        }

        [Test]
        public void FovPunch_IgnoredWhenScreenShakeOff()
        {
            GameSettingsManager.SetScreenShakeEnabled(false);
            CombatCameraFeel.TriggerFovPunch(3.2f, 0.26f);
            for (int i = 0; i < 10; i++) CombatCameraFeel.Tick(0.016f);
            Assert.AreEqual(0f, CombatCameraFeel.CurrentFovPunchDelta, 1e-5f);
        }

        [Test]
        public void FovPunch_WorksWhenScreenShakeOn_AndClearsWhenTurnedOff()
        {
            GameSettingsManager.SetScreenShakeEnabled(true);
            CombatCameraFeel.TriggerFovPunch(3.2f, 0.26f);
            CombatCameraFeel.Tick(0.05f);
            Assert.Greater(CombatCameraFeel.CurrentFovPunchDelta, 0.5f);

            GameSettingsManager.SetScreenShakeEnabled(false);
            CombatCameraFeel.Tick(0.016f);
            Assert.AreEqual(0f, CombatCameraFeel.CurrentFovPunchDelta, 1e-5f);
        }
    }
}
