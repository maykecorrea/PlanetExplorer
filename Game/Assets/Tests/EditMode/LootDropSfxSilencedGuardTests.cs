using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente garantindo que sons de drop e coleta no chão de dinheiro (SOB) e itens
    /// permaneçam silenciados, preservando os assets de catálogo e os sons de UI/baús não relacionados.
    /// </summary>
    public sealed class LootDropSfxSilencedGuardTests
    {
        private static string FindRepoRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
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

            Assert.Fail("Nao foi possivel localizar a raiz do repositorio.");
            return null;
        }

        private static string Read(string relPath)
            => File.ReadAllText(Path.Combine(FindRepoRoot(), relPath));

        private static string ExtractMethodBody(string src, string signature)
        {
            int start = src.IndexOf(signature, StringComparison.Ordinal);
            Assert.Greater(start, -1, $"Assinatura nao encontrada: {signature}");
            int braceOpen = src.IndexOf('{', start);
            Assert.Greater(braceOpen, -1, $"Corpo nao encontrado para: {signature}");

            int depth = 0;
            for (int i = braceOpen; i < src.Length; i++)
            {
                if (src[i] == '{') depth++;
                else if (src[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return src.Substring(braceOpen, i - braceOpen + 1);
                }
            }

            Assert.Fail($"Chaves desbalanceadas para: {signature}");
            return string.Empty;
        }

        [Test]
        public void SfxEventRouter_OnLootDrop_IsSilentNoOp()
        {
            string src = Read("Game/Assets/Scripts/Presentation/Audio/SfxEventRouter.cs");
            string body = ExtractMethodBody(src, "private void OnLootDrop(Vector3 pos)");
            string stripped = Regex.Replace(body, @"//.*|/\*[\s\S]*?\*/", string.Empty);

            StringAssert.DoesNotContain("PlayRef(", stripped);
            StringAssert.DoesNotContain("_mx", stripped);
            StringAssert.DoesNotContain("world/loot_drop", stripped);
            Assert.AreEqual("{}", Regex.Replace(stripped, @"\s+", string.Empty),
                "OnLootDrop deve permanecer completamente silencioso.");
        }

        [Test]
        public void WorldLootDropAndGroundControllers_HaveNoDropOrPickupCoinSfx()
        {
            string[] files =
            {
                "Game/Assets/Scripts/Presentation/World/WorldLootDropManager.cs",
                "Game/Assets/Scripts/Presentation/World/WorldLootDrop3D.cs",
                "Game/Assets/Scripts/Presentation/WorldGroundDroppedItemsController.cs"
            };

            foreach (string rel in files)
            {
                string src = Read(rel);
                StringAssert.DoesNotContain("RaiseLootDrop", src, $"{rel} nao deve disparar RaiseLootDrop.");
                StringAssert.DoesNotContain("RaisePickup", src, $"{rel} nao deve disparar RaisePickup.");
                StringAssert.DoesNotContain("UiSovereignsCoin", src, $"{rel} nao deve tocar UiSovereignsCoin.");
                StringAssert.DoesNotContain("PlaySfxGlobal", src, $"{rel} nao deve chamar PlaySfxGlobal.");
                StringAssert.DoesNotContain("PlaySfx(", src, $"{rel} nao deve chamar PlaySfx.");
            }
        }

        [Test]
        public void SpaceFlightKills_DoNotRaiseLootDropSfx()
        {
            string spaceMonsters = Read("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.SpaceMonsters.cs");
            string enemyGuards = Read("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs");

            StringAssert.DoesNotContain("RaiseLootDrop", spaceMonsters);
            StringAssert.DoesNotContain("RaiseLootDrop", enemyGuards);
            StringAssert.Contains("MysticMonsterAction.Death", spaceMonsters,
                "O som de morte do monstro espacial deve permanecer preservado.");
        }

        [Test]
        public void NonDropAudio_AndCatalogAssets_RemainPreserved()
        {
            string router = Read("Game/Assets/Scripts/Presentation/Audio/SfxEventRouter.cs");
            string chest = Read("Game/Assets/Scripts/Presentation/TreasureChestInteractable3D.cs");
            string catalog = Read("Game/Assets/Scripts/Core/Audio/MysticAudioCatalog.cs");

            StringAssert.Contains("private void OnPickup() => _mx?.Play(SfxCategory.Ui, \"world\", \"item_pickup\"", router);
            StringAssert.Contains("SfxBus.RaiseChestOpened", chest);
            StringAssert.Contains("\"world_loot_drop\"", catalog);
            StringAssert.Contains("\"world_item_pickup\"", catalog);
        }
    }
}
