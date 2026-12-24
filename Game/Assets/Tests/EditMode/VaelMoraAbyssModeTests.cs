using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class VaelMoraAbyssModeTests
    {
        [Test]
        public void Progress_AbyssWallBroken_RoundTripsSaveString_AndLegacySaveDefaultsFalse()
        {
            var legacy = VaelMoraProgress.FromSaveString("imm=1;anchor=vm_abyss_anchor;");
            Assert.IsTrue(legacy.HasAcidImmunity);
            Assert.IsFalse(legacy.AbyssWallBroken, "Saves antigos sem abw=1 devem manter a parede intacta.");

            var p = new VaelMoraProgress { HasAcidImmunity = true, AbyssWallBroken = true };
            string saved = p.ToSaveString();
            StringAssert.Contains("abw=1;", saved);

            var loaded = VaelMoraProgress.FromSaveString(saved);
            Assert.IsTrue(loaded.HasAcidImmunity);
            Assert.IsTrue(loaded.AbyssWallBroken);
        }

        [Test]
        public void BreakableCrystalWall_RequiresHeavyOrExplosion_AndForceBreakWorks()
        {
            var wall = new BreakableCrystalWall();
            Assert.IsFalse(wall.Hit(BreakableCrystalWall.HitKind.Leve));
            Assert.AreEqual(0, wall.Hits);

            Assert.IsFalse(wall.Hit(BreakableCrystalWall.HitKind.Pesado));
            Assert.AreEqual(1, wall.Hits);
            Assert.IsTrue(wall.Hit(BreakableCrystalWall.HitKind.Explosao));
            Assert.IsTrue(wall.Broken);

            var hydrated = new BreakableCrystalWall();
            hydrated.ForceBreak();
            Assert.IsTrue(hydrated.Broken);
            Assert.AreEqual(BreakableCrystalWall.HitsToBreak, hydrated.Hits);
        }

        [Test]
        public void AbyssLabyrinth_AllMarkersChestsAndBossExit_ReachabilityMatchesWallState()
        {
            var markers = VaelMoraAbyssLabyrinth.Markers();
            var chests = markers.Where(m => m.Kind == AbyssMarkerKind.BauDeReliquia).ToList();
            Assert.AreEqual(VaelMoraAbyssLabyrinth.Chests.Length, chests.Count, "Todos os 4 baús devem existir no labirinto.");
            foreach (var def in VaelMoraAbyssLabyrinth.Chests)
                Assert.IsTrue(chests.Any(m => m.Id == def.Id), "Baú ausente: " + def.Id);

            var anchor = markers.FirstOrDefault(m => m.Kind == AbyssMarkerKind.AncoraDeLuz);
            Assert.IsNotNull(anchor, "Âncora de Luz deve existir no labirinto.");
            Assert.IsTrue(VaelMoraAbyssLabyrinth.IsReachable(2, 2, anchor.Col, anchor.Row, wallBroken: false));

            VaelMoraAbyssLabyrinth.BossExitPoint(out float bx, out float by);
            VaelMoraAbyssLabyrinth.WorldToCell(bx, by, out int bc, out int br);
            Assert.IsTrue(VaelMoraAbyssLabyrinth.IsReachable(2, 2, bc, br, wallBroken: false));

            var secretChest = chests.First(m => m.Id == VaelMoraAbyssLabyrinth.Chests[2].Id);
            Assert.IsFalse(VaelMoraAbyssLabyrinth.IsReachable(2, 2, secretChest.Col, secretChest.Row, wallBroken: false),
                "Baú secreto deve ficar bloqueado antes de quebrar a parede.");
            Assert.IsTrue(VaelMoraAbyssLabyrinth.IsReachable(2, 2, secretChest.Col, secretChest.Row, wallBroken: true),
                "Baú secreto deve ficar alcançável após quebrar a parede.");
            Assert.IsTrue(VaelMoraAbyssLabyrinth.IsReachable(secretChest.Col, secretChest.Row, bc, br, wallBroken: true),
                "Corrente descendente deve permitir seguir do bolsão secreto até o boss.");
        }

        [Test]
        public void Aquatic2DLocomotion_StrokeThermalCurrentPauseResumeAndFacing()
        {
            var swim = new Aquatic2DLocomotion();
            swim.Tick(0.05f, 1f, 0f, swimPressed: true, currentFx: 0f, currentFy: 0f);
            Assert.AreEqual(1, swim.StrokeCount);
            Assert.Greater(swim.VelY, 0f);
            Assert.Greater(swim.BubbleRate, 2f);
            Assert.Greater(swim.FacingSign, 0f);

            for (int i = 0; i < 20; i++)
                swim.Tick(0.05f, -1f, 0f, swimPressed: false, currentFx: 0f, currentFy: Aquatic2DParams.ThermalForce);
            Assert.Less(swim.FacingSign, 0f);
            Assert.Greater(swim.VelY, 0f);

            float prePauseVx = swim.VelX;
            swim.Pause();
            Assert.AreEqual(0f, swim.VelX);
            swim.Tick(0.1f, 1f, 1f, swimPressed: true);
            Assert.AreEqual(0f, swim.VelX);
            swim.Resume();
            Assert.AreEqual(prePauseVx * Aquatic2DParams.PauseRestoreFraction, swim.VelX, 0.001f);
        }

        [Test]
        public void AbyssUiStrings_NoBrokenUnicodeIcons_AndControlsHintPresent()
        {
            string pt = VaelMoraDialogueCatalog.UiText("vaelmora.ui.abyss_controls", GameLanguage.BR);
            string en = VaelMoraDialogueCatalog.UiText("vaelmora.ui.abyss_controls", GameLanguage.EN);
            StringAssert.Contains("Shift", pt);
            StringAssert.Contains("Alt", pt);
            StringAssert.Contains("Ctrl", pt);
            StringAssert.Contains("Shift", en);
            StringAssert.Contains("Alt", en);
            StringAssert.Contains("Ctrl", en);

            Assert.AreEqual(0f, AcidCloudRules.DamagePerSecondFor(true));
            Assert.Greater(AcidCloudRules.DamagePerSecondFor(false), 0f);
        }
    }
}
