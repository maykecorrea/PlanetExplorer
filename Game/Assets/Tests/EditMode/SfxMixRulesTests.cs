using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Mixagem AAA: limite de vozes, cooldown anti-spam, variação ±5 % sem repetir, 2D/3D e volume por categoria.</summary>
    public class SfxMixRulesTests
    {
        [Test]
        public void VoiceLimit_AtMostFourIdenticalImpactsAtOnce()
        {
            var lim = new SfxVoiceLimiter();
            int max = SfxCategoryRules.MaxVoicesPerSound(SfxCategory.Skills);
            Assert.AreEqual(4, max);
            for (int i = 0; i < 4; i++)
                Assert.IsTrue(lim.TryAcquire("skills/impact_fire", i * 0.01, 1.0, max, 0.0), "voz " + (i + 1));
            Assert.IsFalse(lim.TryAcquire("skills/impact_fire", 0.05, 1.0, max, 0.0), "5ª voz igual tem que ser recusada");
            Assert.AreEqual(4, lim.ActiveVoices("skills/impact_fire", 0.05));
            // a 1ª voz acaba em t = 1,0: libera uma vaga
            Assert.IsTrue(lim.TryAcquire("skills/impact_fire", 1.001, 1.0, max, 0.0));
        }

        [Test]
        public void VoiceLimit_IsPerSound_OtherSoundsStillPlay()
        {
            var lim = new SfxVoiceLimiter();
            for (int i = 0; i < 4; i++) lim.TryAcquire("skills/impact_fire", 0, 2.0, 4, 0.0);
            Assert.IsTrue(lim.TryAcquire("skills/impact_ice", 0, 2.0, 4, 0.0));
        }

        [Test]
        public void VoiceLimit_ReleaseFreesASlot()
        {
            var lim = new SfxVoiceLimiter();
            for (int i = 0; i < 4; i++) lim.TryAcquire("k", 0, 5.0, 4, 0.0);
            Assert.IsFalse(lim.TryAcquire("k", 0.1, 5.0, 4, 0.0));
            lim.Release("k", 0.1); // voz roubada pelo pool
            Assert.IsTrue(lim.TryAcquire("k", 0.1, 5.0, 4, 0.0));
        }

        [Test]
        public void Cooldown_BlocksSpamOfSameSound()
        {
            var lim = new SfxVoiceLimiter();
            float cd = SfxCategoryRules.CooldownSeconds(SfxCategory.Weapons);
            Assert.Greater(cd, 0f);
            Assert.IsTrue(lim.TryAcquire("weapons/blade_hit", 0.0, 0.3, 4, cd));
            Assert.IsFalse(lim.TryAcquire("weapons/blade_hit", cd * 0.5, 0.3, 4, cd), "mesmo som dentro do cooldown");
            Assert.IsTrue(lim.TryAcquire("weapons/blade_hit", cd + 0.001, 0.3, 4, cd));
        }

        [Test]
        public void Variation_PitchAndVolume_WithinFivePercent_NeverSameTwiceInARow()
        {
            var v = new SfxVariationPicker(12345);
            float prevP = -1f, prevV = -1f, minP = 9f, maxP = 0f;
            for (int i = 0; i < 3000; i++)
            {
                float p = v.NextPitch("skills/impact_fire");
                float vol = v.NextVolume("skills/impact_fire");
                Assert.That(p, Is.InRange(0.95f - 1e-5f, 1.05f + 1e-5f));
                Assert.That(vol, Is.InRange(0.95f - 1e-5f, 1.05f + 1e-5f));
                Assert.AreNotEqual(prevP, p, "pitch repetiu na jogada " + i);
                Assert.AreNotEqual(prevV, vol, "volume repetiu na jogada " + i);
                prevP = p; prevV = vol;
                minP = Mathf.Min(minP, p); maxP = Mathf.Max(maxP, p);
            }
            Assert.AreEqual(0.95f, minP, 1e-4f, "usa a faixa toda (-5 %)");
            Assert.AreEqual(1.05f, maxP, 1e-4f, "usa a faixa toda (+5 %)");
        }

        [Test]
        public void Variation_AntiRepeatIsPerSound()
        {
            var v = new SfxVariationPicker(7);
            // intercalar dois sons não pode fazer um deles repetir a própria variação
            float lastA = -1f, lastB = -1f;
            for (int i = 0; i < 500; i++)
            {
                float a = v.NextPitch("a");
                float b = v.NextPitch("b");
                Assert.AreNotEqual(lastA, a);
                Assert.AreNotEqual(lastB, b);
                lastA = a; lastB = b;
            }
        }

        [Test]
        public void Spatial_UiAndAmbienceAre2D_MonstersWorldBossAre3D()
        {
            Assert.AreEqual(0f, SfxCategoryRules.SpatialBlend(SfxCategory.Ui));
            Assert.AreEqual(0f, SfxCategoryRules.SpatialBlend(SfxCategory.Ambience));
            Assert.AreEqual(1f, SfxCategoryRules.SpatialBlend(SfxCategory.Monsters));
            Assert.AreEqual(1f, SfxCategoryRules.SpatialBlend(SfxCategory.World));
            Assert.AreEqual(1f, SfxCategoryRules.SpatialBlend(SfxCategory.Boss));
            Assert.Less(SfxCategoryRules.MinDistance(SfxCategory.Monsters), SfxCategoryRules.MaxDistance(SfxCategory.Monsters));
            Assert.AreEqual(SfxCategory.Ambience, SfxCategoryRules.FromFolder("world", "amb_cavern_loop"));
            Assert.AreEqual(SfxCategory.World, SfxCategoryRules.FromFolder("world", "chest_open"));
            Assert.AreEqual(SfxCategory.Ui, SfxCategoryRules.FromFolder("ui", "hover"));
        }

        [Test]
        public void CategoryVolume_IsSfxSliderTimesCategoryGain()
        {
            float before = SfxMixer.GetCategoryGain(SfxCategory.Monsters);
            try
            {
                SfxMixer.SetCategoryGain(SfxCategory.Monsters, 0.5f);
                Assert.AreEqual(Mathf.Clamp01(GameSettingsManager.SfxVolume * 0.5f), SfxMixer.EffectiveVolume(SfxCategory.Monsters), 1e-5f);
                SfxMixer.SetCategoryGain(SfxCategory.Monsters, 0f);
                Assert.AreEqual(0f, SfxMixer.EffectiveVolume(SfxCategory.Monsters), 1e-6f);
            }
            finally { SfxMixer.SetCategoryGain(SfxCategory.Monsters, before); }
        }
    }
}
