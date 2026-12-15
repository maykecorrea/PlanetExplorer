using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class DwarfHubModalResponsiveTests
    {
        // Painel do jogo: ScaleWithScreenSize, referência 1920x1080, match 0.5 (UIThemeAndPanelManager).
        private static Vector2 PanelUnits(float w, float h)
        {
            float scale = Mathf.Pow(2f, Mathf.Log(w / 1920f, 2f) * 0.5f + Mathf.Log(h / 1080f, 2f) * 0.5f);
            return new Vector2(w / scale, h / scale);
        }

        [TestCase(1280, 720)]
        [TestCase(1366, 768)]
        [TestCase(1600, 900)]
        [TestCase(1920, 1080)]
        [TestCase(2560, 1440)]
        [TestCase(2560, 1080)]
        [TestCase(3440, 1440)]
        [TestCase(5120, 1440)]
        [TestCase(1024, 768)]
        [TestCase(1280, 600)]
        public void HubShellAlwaysFitsInsideScreen(int w, int h)
        {
            var p = PanelUnits(w, h);
            float s = DwarfMerchantAndBlacksmithModal.ComputeHubFitScale(p.x, p.y);
            Assert.LessOrEqual(DwarfMerchantAndBlacksmithModal.HubDesignWidth * s, p.x + 0.01f, "largura do hub passa da tela");
            Assert.LessOrEqual(DwarfMerchantAndBlacksmithModal.HubDesignHeight * s, p.y + 0.01f, "altura do hub passa da tela");
            Assert.Greater(s, 0.3f);
        }
    }
}
