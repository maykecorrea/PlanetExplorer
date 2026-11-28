using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class PerformanceProfileAndTestLoginTests
    {
        // ---------------- Modo leve ----------------

        [TestCase("llvmpipe (LLVM 19.1.7, 256 bits)")]
        [TestCase("softpipe")]
        [TestCase("Google SwiftShader Device")]
        [TestCase("LLVMPIPE")]
        public void SoftwareRenderers_AreDetectedAutomatically(string gpu)
        {
            Assert.IsTrue(PerformanceProfile.Detect(null, new[] { "game" }, gpu, out string reason));
            StringAssert.Contains("software", reason);
        }

        [TestCase("NVIDIA GeForce RTX 4070")]
        [TestCase("AMD Radeon RX 7800 XT")]
        [TestCase("Intel(R) Iris(R) Xe Graphics")]
        [TestCase("Apple M2")]
        [TestCase("")]
        [TestCase(null)]
        public void RealGpus_DoNotTriggerLowSpec(string gpu)
        {
            Assert.IsFalse(PerformanceProfile.Detect(null, new[] { "game" }, gpu, out _));
        }

        [Test]
        public void EnvAndArgument_ForceLowSpecEvenWithGpu()
        {
            Assert.IsTrue(PerformanceProfile.Detect("1", null, "NVIDIA GeForce RTX 4070", out string r1));
            StringAssert.Contains("PD_LOWSPEC", r1);
            Assert.IsTrue(PerformanceProfile.Detect(null, new[] { "x", "-pd-lowspec" }, "NVIDIA GeForce RTX 4070", out string r2));
            StringAssert.Contains("-pd-lowspec", r2);
            Assert.IsFalse(PerformanceProfile.Detect("0", new[] { "x" }, "NVIDIA GeForce RTX 4070", out _));
        }

        [Test]
        public void FrameRate_LowSpecIs30_MenuWithGpuIs60_GameplayWithGpuUnchanged()
        {
            Assert.AreEqual(30, PerformanceProfile.ComputeTargetFrameRate(true, true, true, 120, out bool v1));
            Assert.IsFalse(v1);
            Assert.AreEqual(30, PerformanceProfile.ComputeTargetFrameRate(true, false, false, 240, out _));
            Assert.AreEqual(60, PerformanceProfile.ComputeTargetFrameRate(false, true, true, 120, out bool v2));
            Assert.IsFalse(v2);
            // Gameplay com GPU: idêntico ao comportamento anterior.
            Assert.AreEqual(-1, PerformanceProfile.ComputeTargetFrameRate(false, false, true, 120, out bool v3));
            Assert.IsTrue(v3);
            Assert.AreEqual(144, PerformanceProfile.ComputeTargetFrameRate(false, false, false, 144, out bool v4));
            Assert.IsFalse(v4);
        }

        [Test]
        public void EditMode_NeverReportsLowSpec_SoUrpAssetIsNotDirtied()
        {
            Assert.IsFalse(PerformanceProfile.IsLowSpec);
        }

        [Test]
        public void MenuFrontendPanels_AreCapped_GameplayPanelsAreNot()
        {
            Assert.IsTrue(UIThemeAndPanelManager.IsMenuFrontendPanel(ExclusivePanelId.Login));
            Assert.IsTrue(UIThemeAndPanelManager.IsMenuFrontendPanel(ExclusivePanelId.MainMenu));
            Assert.IsTrue(UIThemeAndPanelManager.IsMenuFrontendPanel(ExclusivePanelId.HeroCreation));
            Assert.IsTrue(UIThemeAndPanelManager.IsMenuFrontendPanel(ExclusivePanelId.PrologueIntro));
            Assert.IsFalse(UIThemeAndPanelManager.IsMenuFrontendPanel(ExclusivePanelId.FFXICombatHUD));
            Assert.IsFalse(UIThemeAndPanelManager.IsMenuFrontendPanel(ExclusivePanelId.Settings));
            Assert.IsFalse(UIThemeAndPanelManager.IsMenuFrontendPanel(ExclusivePanelId.None));
        }

        // ---------------- Login automático de teste ----------------

        [TestCase("http://127.0.0.1:4185", true)]
        [TestCase("http://localhost:4185/", true)]
        [TestCase("http://LOCALHOST:4180", true)]
        [TestCase("http://167.172.205.195:4180", false)]
        [TestCase("http://localhost.evil.com:4180", false)]
        [TestCase("http://127.0.0.1.evil.com", false)]
        [TestCase("http://evil.com/?h=127.0.0.1", false)]
        [TestCase("ftp://127.0.0.1", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        [TestCase("127.0.0.1:4185", false)]
        public void IsLocalApiUrl_OnlyExactLoopbackHosts(string url, bool expected)
        {
            Assert.AreEqual(expected, TestAutoLogin.IsLocalApiUrl(url));
        }

        [Test]
        public void AutoLogin_NeverEnablesAgainstProduction_EvenWithCredentials()
        {
            bool ok = TestAutoLogin.TryGetCredentials(
                BackendEndpointConfig.DefaultProductionApiUrl, "bot", "/tmp/pass", _ => "segredo",
                out string user, out string pass, out string reason);
            Assert.IsFalse(ok);
            Assert.IsNull(user);
            Assert.IsNull(pass);
            StringAssert.Contains("bloqueado", reason);

            Assert.IsFalse(TestAutoLogin.TryGetCredentials(null, "bot", "/tmp/pass", _ => "x", out _, out _, out _));
        }

        [Test]
        public void AutoLogin_Disabled_WhenNoTestVariables()
        {
            bool ok = TestAutoLogin.TryGetCredentials("http://127.0.0.1:4185", null, null, _ => "x", out _, out _, out string reason);
            Assert.IsFalse(ok);
            Assert.AreEqual("disabled", reason);
        }

        [Test]
        public void AutoLogin_ReadsPasswordFile_TrimsNewline_AndNeverLeaksPasswordInReason()
        {
            bool ok = TestAutoLogin.TryGetCredentials("http://localhost:4185", " tester ", "/tmp/p", _ => "s3nha-teste\n", out string user, out string pass, out string reason);
            Assert.IsTrue(ok);
            Assert.AreEqual("tester", user);
            Assert.AreEqual("s3nha-teste", pass);
            StringAssert.DoesNotContain("s3nha-teste", reason);

            bool bad = TestAutoLogin.TryGetCredentials("http://localhost:4185", "tester", "/tmp/p", _ => throw new System.Exception("falha com s3nha-teste"), out _, out _, out string r2);
            Assert.IsFalse(bad);
            StringAssert.DoesNotContain("s3nha-teste", r2);

            Assert.IsFalse(TestAutoLogin.TryGetCredentials("http://localhost:4185", "tester", "/tmp/p", _ => "\n", out _, out _, out _));
            Assert.IsFalse(TestAutoLogin.TryGetCredentials("http://localhost:4185", "tester", null, _ => "x", out _, out _, out _));
        }

        [Test]
        public void PasswordMismatch_MessageIsStable_AndMatchingPasswordsRegister()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_test_acc_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var svc = new LocalAccountDatabaseService(dir);
                Assert.IsFalse(svc.RegisterAccount("tester1", "abcd1234", "abcd1235", out _, out string msg));
                Assert.AreEqual(LocalAccountDatabaseService.PasswordMismatchMessage, msg);
                Assert.IsTrue(svc.RegisterAccount("tester1", "abcd1234", "abcd1234", out var acc, out string ok));
                Assert.IsNotNull(acc);
                StringAssert.DoesNotContain("não conferem", ok);
            }
            finally
            {
                try { System.IO.Directory.Delete(dir, true); } catch { }
            }
        }
    }
}
