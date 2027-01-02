using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente garantindo que o som automatico de deposito/coleta de recursos
    /// pelos trabalhadores RTS permaneca silenciado, preservando o popup +N, os assets
    /// de catalogo (53 cq_*.ogg) e os sons nao relacionados.
    /// </summary>
    public sealed class ResourceGatherSfxSilencedGuardTests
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
        public void SquadRtsAudioRouter_PlayResourceDeposit_IsSilentNoOp()
        {
            string src = Read("Game/Assets/Scripts/Presentation/SquadBattle/SquadRtsAudioRouter.cs");
            string body = ExtractMethodBody(src, "public void PlayResourceDeposit()");
            string stripped = Regex.Replace(body, @"//.*|/\*[\s\S]*?\*/", string.Empty);

            StringAssert.DoesNotContain("PlayThrottled", stripped);
            StringAssert.DoesNotContain("ResourceDepositPath", stripped);
            StringAssert.DoesNotContain("_lastResourceDepositTime", stripped);
            StringAssert.DoesNotContain("PlayOneShot", stripped);
            Assert.AreEqual("{}", Regex.Replace(stripped, @"\s+", string.Empty),
                "PlayResourceDeposit deve permanecer completamente silencioso.");
        }

        [Test]
        public void SquadRtsAudioRouter_RemovesUnusedDepositCooldownState()
        {
            string src = Read("Game/Assets/Scripts/Presentation/SquadBattle/SquadRtsAudioRouter.cs");

            StringAssert.DoesNotContain("CooldownResourceDeposit", src,
                "CooldownResourceDeposit nao deve permanecer como estado morto.");
            StringAssert.DoesNotContain("_lastResourceDepositTime", src,
                "_lastResourceDepositTime nao deve permanecer como estado morto.");
        }

        [Test]
        public void ResourceGatherSimulationAndViews_PreservePopupWithoutDepositOrMiningAudio()
        {
            string simTick = Read("Game/Assets/Scripts/Core/SquadBattle/SquadBattleSim.Tick.cs");
            string tickWorkerBody = ExtractMethodBody(simTick, "private void TickWorker(SquadEntity w, float dt)");

            StringAssert.DoesNotContain("_audio", tickWorkerBody);
            StringAssert.DoesNotContain("PlayOneShot", tickWorkerBody);
            StringAssert.DoesNotContain("PlayResourceDeposit", tickWorkerBody);
            StringAssert.DoesNotContain("cq_resource_deposit", tickWorkerBody);

            string entityView = Read("Game/Assets/Scripts/Presentation/SquadBattle/SquadEntityView.cs");
            StringAssert.DoesNotContain("PlayResourceDeposit", entityView);
            StringAssert.DoesNotContain("cq_resource_deposit", entityView);
            StringAssert.DoesNotContain("PlayOneShot", entityView);

            string controller = Read("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleController.cs");
            string deliveredCase = ExtractMethodBody(controller, "case SquadEventType.ResourceDelivered:");
            StringAssert.Contains("SpawnFloatingPopup(", deliveredCase,
                "O popup visual +N deve permanecer preservado ao entregar recursos.");
            StringAssert.Contains("_audio?.PlayResourceDeposit();", deliveredCase,
                "O gancho para PlayResourceDeposit (agora no-op silencioso) deve permanecer preservado.");
        }

        [Test]
        public void ConquestCatalogAssets_AndNonGatherAudio_RemainPreserved()
        {
            string conquestDir = Path.Combine(FindRepoRoot(), "Game", "Assets", "Resources", "Audio", "SFX", "conquest");
            Assert.IsTrue(Directory.Exists(conquestDir), $"Pasta de SFX de conquista nao encontrada: {conquestDir}");

            string[] clips = Directory.GetFiles(conquestDir, "cq_*.ogg", SearchOption.TopDirectoryOnly);
            Assert.AreEqual(53, clips.Length, "O catalogo conquest deve preservar exatamente 53 arquivos cq_*.ogg.");
            Assert.IsTrue(File.Exists(Path.Combine(conquestDir, "cq_resource_deposit.ogg")),
                "cq_resource_deposit.ogg deve permanecer preservado no catalogo.");
            Assert.IsTrue(File.Exists(Path.Combine(conquestDir, "cq_order_gather.ogg")),
                "cq_order_gather.ogg deve permanecer preservado no catalogo.");

            string router = Read("Game/Assets/Scripts/Presentation/SquadBattle/SquadRtsAudioRouter.cs");
            StringAssert.Contains("ResourceDepositPath", router);
            StringAssert.Contains("OrderAckGatherPath", router);
            StringAssert.Contains("PlayBuildComplete", router);
            StringAssert.Contains("PlayUnitReady", router);
        }
    }
}
