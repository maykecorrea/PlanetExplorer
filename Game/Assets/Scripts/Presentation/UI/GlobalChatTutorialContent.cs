using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Online;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Qual parte REAL da janela do chat cada passo do guia destaca.</summary>
    public enum ChatTutorialTarget
    {
        Dock = 0,
        DragHandle = 1,
        Tabs = 2,
        TradeBar = 3,
        ClanTab = 4,
        ClanButton = 5,
        OnlinePill = 6,
        SizeButtons = 7,
        ChannelStrip = 8,
        Feed = 9,
        InputBar = 10,
        Commands = 11,
        HelpButton = 12
    }

    public struct ChatTutorialStep
    {
        public ChatTutorialTarget Target;
        /// <summary>Canal que o chat mostra durante o passo (TRADE/CLAN para exibir a barra de item / o convite de Clã).</summary>
        public OnlineChatChannel Channel;
        public Color Accent;
        public string Title;
        public string Body;
        public string Tip;
    }

    /// <summary>
    /// Conteúdo (PT-BR + EN, demais idiomas via LocalizationCatalog.T) do guia interativo do Chat.
    /// Cada frase foi conferida contra o comportamento real de <see cref="GlobalOnlineChatOverlay"/> e de
    /// <see cref="OnlineChatAndClanRules.TryParseChannelSlashCommand"/>; nada aqui promete função que o chat não tem.
    /// Evite o caractere '&lt;' nos textos: o efeito de digitação usa rich text para esconder o restante da fala.
    /// </summary>
    public static class GlobalChatTutorialContent
    {
        public const int StepCount = 13;

        /// <summary>Comandos de troca de canal citados no guia (todos precisam existir em TryParseChannelSlashCommand).</summary>
        public static readonly string[] DocumentedChannelCommands =
        {
            "/chat", "/global", "/all", "/trade", "/t", "/comercio", "/clan", "/cla", "/c", "/g"
        };

        /// <summary>Comandos que reabrem o guia (tratados pelo overlay antes de enviar a mensagem).</summary>
        public static readonly string[] HelpCommands = { "/ajuda", "/help", "/tutorial" };

        public static bool IsHelpCommand(string rawInput)
        {
            if (string.IsNullOrWhiteSpace(rawInput)) return false;
            string trimmed = rawInput.Trim();
            for (int i = 0; i < HelpCommands.Length; i++)
                if (string.Equals(trimmed, HelpCommands[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en);

        public static ChatTutorialStep Get(int index)
        {
            Color gold = CosmicTheme.Gold;
            Color cyan = CosmicTheme.Cyan;
            Color violet = CosmicTheme.Violet;
            Color ember = CosmicTheme.Ember;

            switch (index)
            {
                case 0:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.Dock, Channel = OnlineChatChannel.Chat, Accent = gold,
                        Title = T("Seu rádio com a galáxia", "Your radio to the galaxy"),
                        Body = T(
                            "Esta é a janela de chat do jogo. Aqui você conversa com outros exploradores, anuncia itens para vender e fala só com o seu Clã. Vou mostrar cada parte dela, uma por vez.",
                            "This is the in-game chat window. Talk to other explorers, advertise items for sale and speak privately with your Clan. I'll walk you through each part, one at a time."),
                        Tip = T("Vamos começar! Dá para pular o guia a qualquer momento.", "Let's begin! You can skip this guide at any time.")
                    };
                case 1:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.DragHandle, Channel = OnlineChatChannel.Chat, Accent = cyan,
                        Title = T("Mover a janela", "Moving the window"),
                        Body = T(
                            "Segure e arraste a alça de pontinhos, ou as áreas vazias do cabeçalho e da faixa de título, para colocar o chat onde quiser na tela. A posição fica salva. Dois cliques rápidos nessas áreas devolvem o chat ao canto original.",
                            "Hold and drag the dotted handle, or the empty areas of the header and title strip, to put the chat anywhere on screen. The position is saved. Double-clicking those areas sends the chat back to its original corner."),
                        Tip = T("Arrastar = mover  ·  2 cliques = restaurar posição", "Drag = move  ·  Double-click = reset position")
                    };
                case 2:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.Tabs, Channel = OnlineChatChannel.Chat, Accent = cyan,
                        Title = T("Três canais: CHAT, TRADE e CLAN", "Three channels: CHAT, TRADE and CLAN"),
                        Body = T(
                            "Clique numa aba para trocar de canal. CHAT é o canal global, que todos os exploradores veem. TRADE é o mercado. CLAN é o canal privado do seu Clã. Quando chega mensagem num canal que você não está olhando, o número aparece ao lado da aba, por exemplo CLAN (2).",
                            "Click a tab to change channel. CHAT is the global channel everyone sees. TRADE is the market. CLAN is your Clan's private channel. When a message arrives in a channel you're not viewing, a number appears next to its tab, like CLAN (2)."),
                        Tip = T("Clicar numa aba também reabre o chat se estiver minimizado.", "Clicking a tab also reopens the chat if it is minimized.")
                    };
                case 3:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.TradeBar, Channel = OnlineChatChannel.Trade, Accent = ember,
                        Title = T("TRADE: o mercado cósmico", "TRADE: the cosmic market"),
                        Body = T(
                            "Use este canal para comprar, vender e trocar. Só na aba TRADE aparece esta barra: o botão + ITEM escolhe um item da sua mochila (cada clique passa para o próximo item), ao lado você define o preço em SOB (Soberanos) e o × limpa a escolha. Ao enviar, a mensagem leva o item e o preço anexados. É um anúncio: o chat não entrega o item sozinho, o acerto você combina com o outro jogador.",
                            "Use this channel to buy, sell and swap. This bar only shows on the TRADE tab: the + ITEM button picks an item from your bag (each click moves to the next item), next to it you set the price in SOB (Sovereigns) and the × clears your choice. When you send, the message carries the item and price. It is an advert: the chat does not hand over the item by itself, you arrange the deal with the other player."),
                        Tip = T("+ ITEM  →  preço em SOB  →  ENVIAR", "+ ITEM  →  price in SOB  →  SEND")
                    };
                case 4:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.ClanTab, Channel = OnlineChatChannel.Clan, Accent = violet,
                        Title = T("CLAN: conversa só do Clã", "CLAN: Clan-only talk"),
                        Body = T(
                            "Este canal é privado: só os membros do seu Clã leem e escrevem aqui. Se você ainda não tem Clã, no lugar das mensagens aparece o botão ABRIR QUARTEL DE CLÃS, para fundar um Clã ou entrar em um.",
                            "This channel is private: only your Clan members can read and write here. If you don't have a Clan yet, the messages are replaced by an OPEN CLAN HQ button so you can found or join one."),
                        Tip = T("Com Clã, o título do canal mostra [TAG] e o nome do Clã.", "With a Clan, the channel title shows its [TAG] and name.")
                    };
                case 5:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.ClanButton, Channel = OnlineChatChannel.Chat, Accent = violet,
                        Title = T("Botão CLÃ", "CLAN button"),
                        Body = T(
                            "Abre o Quartel de Clãs: procurar e entrar num Clã, fundar o seu, ver convites e, quem já tem Clã, acompanhar membros e o resto da gestão. Com Clã, o botão mostra o emblema e a [TAG] dele; sem Clã, mostra só CLÃ.",
                            "Opens the Clan HQ: search for and join a Clan, found your own, see invitations and, if you're already in one, follow its members and management. With a Clan, the button shows its emblem and [TAG]; without one it just reads CLAN."),
                        Tip = T("O Quartel fecha com [ESC] ou no botão FECHAR.", "The HQ closes with [ESC] or the CLOSE button.")
                    };
                case 6:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.OnlinePill, Channel = OnlineChatChannel.Chat, Accent = cyan,
                        Title = T("Online ou LOCAL?", "Online or LOCAL?"),
                        Body = T(
                            "Esta etiqueta mostra a conexão. N ON com ponto verde quer dizer que você está ligado ao servidor e N jogadores estão online. LOCAL com ponto dourado quer dizer que não há conexão com o servidor: o chat funciona só neste computador e suas mensagens não chegam aos outros jogadores.",
                            "This tag shows your connection. N ON with a green dot means you are connected to the server and N players are online. LOCAL with a gold dot means there is no server connection: the chat only works on this computer and your messages do not reach other players."),
                        Tip = T("O chat tenta reconectar sozinho enquanto o jogo roda.", "The chat keeps retrying the connection while you play.")
                    };
                case 7:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.SizeButtons, Channel = OnlineChatChannel.Chat, Accent = gold,
                        Title = T("Ampliar, esconder e fade-out", "Enlarge, hide and auto-fade"),
                        Body = T(
                            "O primeiro botão alterna entre o tamanho padrão e a janela ampliada. O segundo botão esconde o chat completamente, deixando apenas o pequeno ícone móvel: clique nele para abrir ou arraste para mover. Quando aberto e sem uso, o chat sem fundo faz fade-out automático e volta ao passar o mouse ou apertar [ENTER].",
                            "The first button toggles between default and enlarged window size. The second button hides the chat completely, leaving only the small movable icon: click it to open or drag to reposition. When open and idle, the frameless chat automatically fades out and wakes on hover or [ENTER]."),
                        Tip = T("Ampliar · Esconder no ícone móvel · Auto fade-out", "Enlarge · Hide to movable icon · Auto fade-out")
                    };
                case 8:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.ChannelStrip, Channel = OnlineChatChannel.Chat, Accent = cyan,
                        Title = T("Em que canal você está", "Which channel you're on"),
                        Body = T(
                            "A faixa de título diz o canal atual, por exemplo CHAT GLOBAL · Exploradores da galáxia, e lembra o atalho [ENTER] Digitar. Ela também pode ser arrastada para mover a janela.",
                            "The title strip names the current channel, for example GLOBAL CHAT · Explorers across the galaxy, and reminds you of the [ENTER] Type shortcut. You can also drag it to move the window."),
                        Tip = T("Na aba TRADE a dica vira: Anexe item abaixo.", "On the TRADE tab the hint becomes: Attach item below.")
                    };
                case 9:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.Feed, Channel = OnlineChatChannel.Chat, Accent = gold,
                        Title = T("Lendo as mensagens", "Reading messages"),
                        Body = T(
                            "Cada mensagem mostra [hora], a [TAG] do Clã de quem escreveu e o nome do autor. Mensagens do SISTEMA são avisos do próprio jogo, como o Canal Global conectado. No TRADE, o item anunciado aparece numa etiqueta ITEM com o preço em SOB. Use a roda do mouse para rolar o histórico; quando chega mensagem nova, a lista volta para o final.",
                            "Each message shows [time], the writer's Clan [TAG] and their name. SYSTEM messages are notices from the game itself, such as Global Channel connected. On TRADE, the advertised item appears in an ITEM tag with its price in SOB. Use the mouse wheel to scroll the history; when a new message arrives, the list jumps back to the bottom."),
                        Tip = T("Roda do mouse = rolar o histórico", "Mouse wheel = scroll history")
                    };
                case 10:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.InputBar, Channel = OnlineChatChannel.Chat, Accent = cyan,
                        Title = T("Escrevendo e enviando", "Writing and sending"),
                        Body = T(
                            "Aperte [ENTER] (ou clique no campo), digite e aperte [ENTER] de novo, ou clique em ENVIAR, para mandar. O limite é de 280 caracteres. [ESC] sai do campo sem enviar. Enquanto você digita, os atalhos do jogo ficam travados para não disparar nada sem querer.",
                            "Press [ENTER] (or click the field), type, then press [ENTER] again, or click SEND, to post. The limit is 280 characters. [ESC] leaves the field without sending. While you type, game shortcuts are locked so nothing fires by accident."),
                        Tip = T("[ENTER] digitar  →  [ENTER] enviar  ·  [ESC] sair do campo", "[ENTER] type  →  [ENTER] send  ·  [ESC] leave the field")
                    };
                case 11:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.Commands, Channel = OnlineChatChannel.Chat, Accent = ember,
                        Title = T("Comandos rápidos", "Quick commands"),
                        Body = T(
                            "No campo de texto, digite /chat, /trade ou /clan para trocar de canal sem usar o mouse. Se escrever a mensagem logo depois, ela é enviada direto naquele canal, por exemplo: /trade Vendo Katana. Também valem /global, /all, /t, /comercio, /cla, /c e /g. Digite /ajuda para rever este guia.",
                            "In the text field, type /chat, /trade or /clan to switch channel without the mouse. If you write the message right after, it is sent straight to that channel, for example: /trade Selling Katana. /global, /all, /t, /comercio, /cla, /c and /g work too. Type /ajuda to replay this guide."),
                        Tip = T("/chat  ·  /trade  ·  /clan  ·  /ajuda", "/chat  ·  /trade  ·  /clan  ·  /ajuda")
                    };
                default:
                    return new ChatTutorialStep
                    {
                        Target = ChatTutorialTarget.HelpButton, Channel = OnlineChatChannel.Chat, Accent = gold,
                        Title = T("Rever quando quiser", "Replay any time"),
                        Body = T(
                            "Este botão ? e o comando /ajuda abrem este guia de novo sempre que você precisar. Bom papo, explorador!",
                            "This ? button and the /ajuda command open this guide again whenever you need it. Happy chatting, explorer!"),
                        Tip = T("Botão ?  ·  /ajuda", "? button  ·  /ajuda")
                    };
            }
        }
    }
}
