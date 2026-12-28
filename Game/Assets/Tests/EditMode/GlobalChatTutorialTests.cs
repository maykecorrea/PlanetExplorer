using NUnit.Framework;
using PlanetDiscover.Core.Online;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests
{
    /// <summary>Guia interativo do Chat: conteúdo fiel ao comportamento real, comando /ajuda e flag de 1ª vez.</summary>
    public sealed class GlobalChatTutorialTests
    {
        [Test]
        public void Content_HasEveryStepWithTextAndNoRichTextBreakers()
        {
            Assert.AreEqual(13, GlobalChatTutorialContent.StepCount);
            for (int i = 0; i < GlobalChatTutorialContent.StepCount; i++)
            {
                var s = GlobalChatTutorialContent.Get(i);
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Title), "titulo " + i);
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Body), "corpo " + i);
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Tip), "dica " + i);
                // o efeito de fala usa <color> para esconder o resto do texto: o conteúdo não pode ter '<'
                Assert.IsFalse(s.Body.Contains("<"), "corpo " + i + " contém '<'");
            }
        }

        [Test]
        public void Content_DocumentedCommandsAreRealChannelCommands()
        {
            foreach (string cmd in GlobalChatTutorialContent.DocumentedChannelCommands)
                Assert.IsTrue(OnlineChatAndClanRules.TryParseChannelSlashCommand(cmd + " oi", out _, out string rest) && rest == "oi", cmd);
        }

        [Test]
        public void Content_TradeAndClanStepsShowTheirChannels()
        {
            Assert.AreEqual(OnlineChatChannel.Trade, GlobalChatTutorialContent.Get(3).Channel);
            Assert.AreEqual(ChatTutorialTarget.TradeBar, GlobalChatTutorialContent.Get(3).Target);
            Assert.AreEqual(OnlineChatChannel.Clan, GlobalChatTutorialContent.Get(4).Channel);
        }

        [Test]
        public void HelpCommand_IsRecognizedAndNotAChannelCommand()
        {
            Assert.IsTrue(GlobalChatTutorialContent.IsHelpCommand("/ajuda"));
            Assert.IsTrue(GlobalChatTutorialContent.IsHelpCommand("  /AJUDA "));
            Assert.IsTrue(GlobalChatTutorialContent.IsHelpCommand("/help"));
            Assert.IsTrue(GlobalChatTutorialContent.IsHelpCommand("/tutorial"));
            Assert.IsFalse(GlobalChatTutorialContent.IsHelpCommand("/ajuda me por favor"));
            Assert.IsFalse(GlobalChatTutorialContent.IsHelpCommand("ajuda"));
            Assert.IsFalse(GlobalChatTutorialContent.IsHelpCommand(""));
            Assert.IsFalse(OnlineChatAndClanRules.TryParseChannelSlashCommand("/ajuda", out _, out _));
        }

        [Test]
        public void SeenFlag_PersistsInPrefs()
        {
            bool had = GlobalChatTutorial.Seen;
            try
            {
                GlobalChatTutorial.ClearSeenForTests();
                Assert.IsFalse(GlobalChatTutorial.Seen);
                GlobalChatTutorial.MarkSeen();
                Assert.IsTrue(GlobalChatTutorial.Seen);
            }
            finally
            {
                if (had) GlobalChatTutorial.MarkSeen(); else GlobalChatTutorial.ClearSeenForTests();
            }
        }

        [Test]
        public void Content_DoesNotPromiseEnterToOpenOrWakeChat_PreservesEnterToSend()
        {
            var step7 = GlobalChatTutorialContent.Get(7);
            var step8 = GlobalChatTutorialContent.Get(8);
            var step10 = GlobalChatTutorialContent.Get(10);

            Assert.IsFalse(step7.Body.Contains("[ENTER]"), "Passo 7 não deve prometer acordar o chat com [ENTER].");
            Assert.IsFalse(step8.Body.Contains("[ENTER]"), "Passo 8 não deve citar atalho [ENTER] para digitar.");
            Assert.IsFalse(step10.Tip.Contains("[ENTER] digitar") || step10.Tip.Contains("[ENTER] type"),
                "Passo 10 não deve instruir abrir/focar o campo com [ENTER].");
            Assert.IsTrue(step10.Tip.Contains("[ENTER]"), "Passo 10 deve preservar [ENTER] para enviar.");
        }
    }
}
