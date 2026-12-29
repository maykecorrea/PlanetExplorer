using System;
using System.IO;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Source-guard EditMode tests ensuring the overlapping top-right Space Mode shortcuts bar
    /// (<c>SpaceShortcutsBar</c> and its 8 buttons) stays removed from <c>SpaceFlightHudOverlay.cs</c>
    /// while preserving the minimap card, drawers, keyboard shortcuts, and required UI textures.
    /// </summary>
    public sealed class SpaceShortcutsBarRemovedTests
    {
        private static readonly string[] SpaceFlightHudRelativePath =
        {
            "Game", "Assets", "Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs"
        };

        private static string FindRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Could not locate repository root from AppContext.BaseDirectory or current directory.");
            return null;
        }

        private static string ReadSpaceFlightHudSource()
        {
            string repoRoot = FindRepoRoot();
            string fullPath = repoRoot;
            for (int i = 0; i < SpaceFlightHudRelativePath.Length; i++)
                fullPath = Path.Combine(fullPath, SpaceFlightHudRelativePath[i]);

            Assert.IsTrue(File.Exists(fullPath), $"SpaceFlightHudOverlay.cs not found at '{fullPath}'.");
            return File.ReadAllText(fullPath);
        }

        [Test]
        public void SpaceFlightHudOverlay_TopShortcutsBar_CompletelyRemoved()
        {
            string src = ReadSpaceFlightHudSource();
            string[] forbiddenTokens =
            {
                "SpaceShortcutsBar",
                "SpaceBtnShipMenu",
                "SpaceBtnCosmicStory",
                "SpaceBtnBounties",
                "SpaceBtnQuickShipSwap",
                "SpaceBtnToggleRadar",
                "SpaceBtnFlightTutorial",
                "SpaceBtnSettings",
                "SpaceBtnReturnInterior"
            };

            foreach (string token in forbiddenTokens)
            {
                StringAssert.DoesNotContain(
                    token,
                    src,
                    $"SpaceFlightHudOverlay.cs must not contain removed top shortcuts bar token '{token}'.");
            }
        }

        [Test]
        public void SpaceFlightHudOverlay_PreservesMinimapDrawersAndShortcuts()
        {
            string src = ReadSpaceFlightHudSource();
            string[] requiredTokens =
            {
                "SpaceRadarCard",
                "ToggleBountiesDrawer",
                "ToggleShipSwapDrawer",
                "OpenCosmicStoryModal",
                "kb.jKey",
                "frame_space_bounties_drawer",
                "icon_space_ship_swap",
                "bg_cosmic_story_result"
            };

            foreach (string token in requiredTokens)
            {
                StringAssert.Contains(
                    token,
                    src,
                    $"SpaceFlightHudOverlay.cs must preserve '{token}'.");
            }
        }
    }
}
