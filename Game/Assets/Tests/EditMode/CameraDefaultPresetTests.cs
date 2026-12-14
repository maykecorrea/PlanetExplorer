using NUnit.Framework;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Preset padrão da câmera de campo (t666u): atrás do herói, levemente acima, horizonte à vista.</summary>
    public sealed class CameraDefaultPresetTests
    {
        [Test]
        public void Preset_IsLowThirdPerson_InsideSafeOrbitAndSceneZoomRange()
        {
            Assert.GreaterOrEqual(CameraDefaultPreset.PitchDegrees, 35f);
            Assert.LessOrEqual(CameraDefaultPreset.PitchDegrees, 40f);
            Assert.GreaterOrEqual(CameraDefaultPreset.PitchDegrees, CameraOrbitRules.MinPitchDegrees);
            Assert.LessOrEqual(CameraDefaultPreset.PitchDegrees, CameraOrbitRules.MaxPitchDegrees);
            // As cenas Khar-Dûn serializam zoom 12–40 m: o preset não pode ser clampado no primeiro scroll.
            Assert.GreaterOrEqual(CameraDefaultPreset.Distance, 12f);
            Assert.LessOrEqual(CameraDefaultPreset.Distance, 40f);
        }

        [Test]
        public void LegacyMigration_OnlyTouchesTheOldIsometricDefault()
        {
            Assert.IsTrue(CameraDefaultPreset.IsLegacyDefault(38f, 24f));
            Assert.IsFalse(CameraDefaultPreset.IsLegacyDefault(CameraDefaultPreset.PitchDegrees, CameraDefaultPreset.Distance), "Já no preset: nada a migrar.");
            Assert.IsFalse(CameraDefaultPreset.IsLegacyDefault(38f, 30f), "Zoom customizado é preservado.");
            Assert.IsFalse(CameraDefaultPreset.IsLegacyDefault(45f, 24f), "Pitch customizado é preservado.");
        }

        [Test]
        public void YawBehindHero_TakesShortestPath_AndKeepsAccumulatedYaw()
        {
            Assert.AreEqual(90f, CameraDefaultPreset.YawBehindHero(80f, 90f), 1e-3f);
            Assert.AreEqual(370f, CameraDefaultPreset.YawBehindHero(350f, 10f), 1e-3f, "Passa por 360° em vez de girar 340° ao contrário.");
            Assert.AreEqual(-10f, CameraDefaultPreset.YawBehindHero(10f, 350f), 1e-3f);
            Assert.AreEqual(-35f, CameraDefaultPreset.YawBehindHero(-35f, 325f), 1e-3f);
        }

        [Test]
        public void ResetCameraAction_IsRebindableInTheCatalog_WithHomeAsDefault()
        {
            var info = InputBindingMap.InfoOf(GameInputAction.CameraReset);
            Assert.AreEqual(GameInputAction.CameraReset, info.Action);
            Assert.AreEqual(Key.Home, info.DefaultKey);
            Assert.AreEqual("Câmera", info.Group);
            Assert.IsFalse(string.IsNullOrEmpty(info.Description));
            var map = new InputBindingMap();
            Assert.AreEqual("Home", map.KeycapOf(GameInputAction.CameraReset));
            Assert.AreEqual(0, InputBindingMap.CountDefaultContextConflicts());
            Assert.AreEqual(44, (int)GameInputAction.CameraReset);
        }
    }
}
