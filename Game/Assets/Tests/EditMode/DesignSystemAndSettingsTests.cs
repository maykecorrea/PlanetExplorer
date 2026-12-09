using System.IO;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class DesignSystemAndSettingsTests
    {
        [Test]
        public void GlobalTailwindStyleDesignSystemUssExistsWithCoreClasses()
        {
            string ussPath = Path.Combine(Application.dataPath, "Resources/UI/PlanetDiscoverDesignSystem.uss");
            Assert.IsTrue(File.Exists(ussPath), $"Biblioteca CSS global ausente: {ussPath}");

            string css = File.ReadAllText(ussPath);
            StringAssert.Contains(".pd-glass", css);
            StringAssert.Contains(".pd-modal-backdrop", css);
            StringAssert.Contains(".pd-btn-gold", css);
            StringAssert.Contains(".pd-btn-sapphire", css);
            StringAssert.Contains(".pd-btn-neutral", css);
            StringAssert.Contains(".pd-tw-btn", css);
            StringAssert.Contains(".pd-tw-btn-gold", css);
            StringAssert.Contains(".pd-tw-btn-forge", css);
            StringAssert.Contains(".pd-tw-btn-cyan", css);
            StringAssert.Contains(".pd-tw-btn-crimson", css);
            StringAssert.Contains(".pd-tw-tab", css);
            StringAssert.Contains(".pd-tab-pill-active", css);
            StringAssert.Contains(".flex-row", css);
            StringAssert.Contains(".text-gold", css);
        }

        [Test]
        public void HarmonizePanelTreeFixesRawBlackInputsAndButtons()
        {
            var root = new VisualElement();
            var rawField = new TextField("Login") { value = "Kael" };
            var rawBtn = new Button { text = "Confirmar" };
            var twGoldBtn = new Button { text = "Desmontar" };
            twGoldBtn.AddToClassList("pd-tw-btn");
            twGoldBtn.AddToClassList("pd-tw-btn-gold");
            var rawLbl = new Label("Texto cru");
            root.Add(rawField);
            root.Add(rawBtn);
            root.Add(twGoldBtn);
            root.Add(rawLbl);

            PDDesignSystem.HarmonizePanelTree(root);

            Assert.AreEqual(PDDesignSystem.TextPrimary, rawBtn.style.color.value);
            Assert.AreEqual(StyleKeyword.Null, twGoldBtn.style.color.keyword, "Botões .pd-tw-btn devem manter controle total de cor via USS (:hover/:active).");
            Assert.AreEqual(PDDesignSystem.TextPrimary, rawLbl.style.color.value);
            Assert.AreEqual(PDDesignSystem.TextMuted, rawField.labelElement.style.color.value);
        }

        [Test]
        public void SettingsManagerPersistsHarmonizedBloomAndGamepadRumble()
        {
            float origBloom = GameSettingsManager.BloomIntensityScale;
            bool origRumble = GameSettingsManager.GamepadRumbleEnabled;
            bool origAura = GameSettingsManager.CursorManaAuraEnabled;
            try
            {
                GameSettingsManager.ResetToDefaults();
                Assert.AreEqual(0.55f, GameSettingsManager.BloomIntensityScale, 0.001f);
                Assert.IsTrue(GameSettingsManager.GamepadRumbleEnabled);
                Assert.IsTrue(GameSettingsManager.CursorManaAuraEnabled);

                GameSettingsManager.SetBloomIntensityScale(0.35f);
                GameSettingsManager.SetGamepadRumbleEnabled(false);
                GameSettingsManager.SetCursorManaAuraEnabled(false);
                Assert.AreEqual(0.35f, GameSettingsManager.BloomIntensityScale, 0.001f);
                Assert.IsFalse(GameSettingsManager.GamepadRumbleEnabled);
                Assert.IsFalse(GameSettingsManager.CursorManaAuraEnabled);
            }
            finally
            {
                GameSettingsManager.SetBloomIntensityScale(origBloom);
                GameSettingsManager.SetGamepadRumbleEnabled(origRumble);
                GameSettingsManager.SetCursorManaAuraEnabled(origAura);
            }
        }

        [Test]
        public void HarmonizeActiveSceneVolumesClampsBlownOutBloomAndForcesAces()
        {
            float origBloom = GameSettingsManager.BloomIntensityScale;
            var go = new GameObject("TestBlownOutVolume");
            try
            {
                GameSettingsManager.SetBloomIntensityScale(0.55f);
                var vol = go.AddComponent<UnityEngine.Rendering.Volume>();
                vol.isGlobal = true;
                var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
                bloom.intensity.Override(0.95f);
                bloom.threshold.Override(0.80f);
                bloom.scatter.Override(0.75f);
                vol.sharedProfile = profile;

                HD2DEnvironmentController.HarmonizeActiveSceneVolumes(forceDarkCavern: false);

                // Volume.profile instancia uma cópia do sharedProfile (o asset da cena não é sujado);
                // a harmonização é aplicada nessa cópia viva, então é ela que o teste verifica.
                var live = vol.HasInstantiatedProfile() ? vol.profile : profile;
                Assert.IsTrue(live.TryGet(out UnityEngine.Rendering.Universal.Bloom liveBloom));
                bloom = liveBloom;
                Assert.IsTrue(live.TryGet(out UnityEngine.Rendering.Universal.Tonemapping tm));
                Assert.AreEqual(UnityEngine.Rendering.Universal.TonemappingMode.ACES, tm.mode.value);
                Assert.GreaterOrEqual(bloom.threshold.value, 1.40f);
                Assert.LessOrEqual(bloom.intensity.value, 0.20f);
                Assert.LessOrEqual(bloom.scatter.value, 0.46f);
            }
            finally
            {
                GameSettingsManager.SetBloomIntensityScale(origBloom);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
