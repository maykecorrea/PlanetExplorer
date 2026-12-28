using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests
{
    public class CharacterVoiceAudioSettingsTests
    {
        private float _prevMusic;
        private float _prevSfx;
        private float _prevVoice;
        private bool _hadVoiceKey;

        [SetUp]
        public void SetUp()
        {
            GameSettingsManager.EnsureLoaded();
            _prevMusic = GameSettingsManager.MusicVolume;
            _prevSfx = GameSettingsManager.SfxVolume;
            _prevVoice = GameSettingsManager.VoiceVolume;
            _hadVoiceKey = PlayerPrefs.HasKey(GameSettingsManager.KeyVoiceVol);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettingsManager.SetMusicVolume(_prevMusic);
            GameSettingsManager.SetSfxVolume(_prevSfx);
            GameSettingsManager.SetVoiceVolume(_prevVoice);
            if (!_hadVoiceKey)
                PlayerPrefs.DeleteKey(GameSettingsManager.KeyVoiceVol);
        }

        [Test]
        public void VoiceVolume_PersistsAppliesOnlyToVoiceService_AndDoesNotTouchSfxPool()
        {
            var voiceGo = new GameObject("TestVoiceService");
            var sfxPoolGo = new GameObject("Voice_00"); // mesmo padrão de nome do pool do SfxMixer
            var bgmGo = new GameObject("BGM_MusicLoop");
            try
            {
                var voiceSvc = voiceGo.AddComponent<VoiceLineService>();
                var voiceSrc = voiceGo.AddComponent<AudioSource>();
                var sfxSrc = sfxPoolGo.AddComponent<AudioSource>();
                var bgmSrc = bgmGo.AddComponent<AudioSource>();
                bgmSrc.loop = true;

                GameSettingsManager.SetMusicVolume(0.50f);
                GameSettingsManager.SetSfxVolume(0.70f);
                GameSettingsManager.SetVoiceVolume(0.35f);

                Assert.AreEqual(0.35f, GameSettingsManager.VoiceVolume, 0.001f);
                Assert.AreEqual(0.35f, PlayerPrefs.GetFloat(GameSettingsManager.KeyVoiceVol, -1f), 0.001f);
                Assert.AreEqual(0.35f, voiceSrc.volume, 0.001f, "VoiceLineService AudioSource deve seguir VoiceVolume.");
                Assert.AreEqual(0.70f, sfxSrc.volume, 0.001f, "Canal Voice_00 do SfxMixer deve continuar seguindo SfxVolume.");
                Assert.AreEqual(0.50f, bgmSrc.volume, 0.001f, "Loop de música deve seguir MusicVolume.");

                // PlayLine (diálogo) usa VoiceVolume (0.35f), mantendo PlayLocalizedOverweightLine em SfxVolume (0.70f)
                bool dlgOk = false;
                voiceSvc.PlayLine("valerius_korr", "Teste de fala", "voice_overweight_pt", (ok, _) => dlgOk = ok);
                Assert.IsTrue(dlgOk);
                Assert.AreEqual("marshal", voiceSvc.LastResolvedCharacterId);
                Assert.AreEqual(0.35f, voiceSvc.LastAppliedVolume, 0.01f);

                voiceSvc.PlayLocalizedOverweightLine(GameLanguage.BR);
                Assert.AreEqual(0.70f, voiceSvc.LastAppliedVolume, 0.01f);

                // ResetToDefaults restaura VoiceVolume para 100%
                GameSettingsManager.ResetToDefaults();
                Assert.AreEqual(VoiceLineService.DefaultVoiceVolume, GameSettingsManager.VoiceVolume, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(voiceGo);
                Object.DestroyImmediate(sfxPoolGo);
                Object.DestroyImmediate(bgmGo);
            }
        }

        [Test]
        public void ResolveCharacterId_MapsAllCampaignSpeakersToDistinctVoiceProfiles()
        {
            Assert.AreEqual("marshal", VoiceLineService.ResolveCharacterId("Valerius Korr", "valerius_korr", false));
            Assert.AreEqual("narrator", VoiceLineService.ResolveCharacterId("Crônicas de ANU", "cronicas_de_anu", false));
            Assert.AreEqual("hero_captain", VoiceLineService.ResolveCharacterId("Kael", "hero", heroIsFemale: false));
            Assert.AreEqual("hero_aria", VoiceLineService.ResolveCharacterId("Aelira", "hero", heroIsFemale: true));
            Assert.AreEqual("hero_aria", VoiceLineService.ResolveCharacterId("Kael", "hero", heroIsFemale: true));
            Assert.AreEqual("merchant", VoiceLineService.ResolveCharacterId("Anão Ferreiro", null, false));
            Assert.AreEqual("enemy_boss", VoiceLineService.ResolveCharacterId("Malakor", "boss", false));
            Assert.AreEqual("syraa_anu_ai", VoiceLineService.ResolveCharacterId("SYRAA", "syraa_anu_ai", false));
            Assert.AreEqual("syraa_anu_ai", VoiceLineService.ResolveCharacterId("SYRAA", null, false));
            Assert.AreEqual("syraa_anu_ai", VoiceLineService.ResolveCharacterId(null, "syraa", false));
            Assert.AreEqual("syraa_anu_ai", VoiceLineService.ResolveCharacterId("SYRON", "syron_anu_ai", false));
            Assert.AreEqual("syraa_anu_ai", VoiceLineService.ResolveCharacterId("SYRON", null, false));
            Assert.AreEqual("syraa_anu_ai", VoiceLineService.ResolveCharacterId(null, "syron", false));
            Assert.AreEqual("syraa_anu_ai", VoiceLineService.ResolveCharacterId(null, "syron_anu_ai", false));
            Assert.AreEqual("syraa_anu_ai", VoiceLineService.ResolveCharacterId(null, "tutorial", false));
        }

        [Test]
        public void SanitizeTextForSpeech_StripsPrefixBracketsReplacesSymbols_AndPreservesAllWords()
        {
            string input = "SYRAA: Aperte [I] \u2192 Aba EQUIP. \u00B7 11 slots";
            string sanitized = VoiceLineService.SanitizeTextForSpeech(input);

            Assert.AreEqual("Aperte I, Aba EQUIP., 11 slots", sanitized);
            Assert.IsFalse(sanitized.StartsWith("SYRAA:", System.StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(sanitized.Contains("["));
            Assert.IsFalse(sanitized.Contains("]"));
            Assert.IsFalse(sanitized.Contains("\u2192"));
            Assert.IsFalse(sanitized.Contains("\u00B7"));
            foreach (string word in new[] { "Aperte", "I", "Aba", "EQUIP.", "11", "slots" })
                Assert.IsTrue(sanitized.Contains(word), $"Palavra perdida na sanitizacao TTS: '{word}' em '{sanitized}'");

            string syronInput = "SYRON: Aperte [I] \u2192 Aba EQUIP. \u00B7 11 slots";
            string syronSanitized = VoiceLineService.SanitizeTextForSpeech(syronInput);
            Assert.AreEqual("Aperte I, Aba EQUIP., 11 slots", syronSanitized);
            Assert.IsFalse(syronSanitized.StartsWith("SYRON:", System.StringComparison.OrdinalIgnoreCase));
        }

        [Test]
        public void SettingsModalPanel_AudioTab_ContainsMusicSfxAndCharacterVoicesSliders()
        {
            var host = new GameObject("TestSettingsAudioHost");
            try
            {
                var ui = host.AddComponent<UIThemeAndPanelManager>();
                var panel = host.AddComponent<SettingsModalPanel>();
                panel.Initialize(ui);
                panel.Open(returnToMainMenu: false, initialTabIndex: 1);

                var root = ui.Root;
                Assert.IsNotNull(root);
                bool hasMusic = false, hasSfx = false, hasVoices = false;
                root.Query<Label>().ForEach(lbl =>
                {
                    if (lbl.text == "Música (BGM)") hasMusic = true;
                    if (lbl.text == "Efeitos de Combate (SFX)") hasSfx = true;
                    if (lbl.text == "Falas dos Personagens (Vozes)") hasVoices = true;
                });

                Assert.IsTrue(hasMusic, "Aba Áudio precisa do slider Música (BGM).");
                Assert.IsTrue(hasSfx, "Aba Áudio precisa do slider Efeitos de Combate (SFX).");
                Assert.IsTrue(hasVoices, "Aba Áudio precisa do slider Falas dos Personagens (Vozes).");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
