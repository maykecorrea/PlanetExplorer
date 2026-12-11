namespace PlanetDiscover.Core.Dream
{
    /// <summary>Uma fala bilíngue (BR/EN).</summary>
    public struct DreamLine
    {
        public string Pt; public string En;
        public DreamLine(string pt, string en) { Pt = pt; En = en; }
    }

    /// <summary>
    /// Textos do Mundo dos Sonhos na voz da lore (Espiral da Borboleta, o casulo, ANU, o Anel Dimensional, a Noite Eterna).
    /// Tudo curto: o vaso fala 1 linha por 1.5 s; títulos e dicas cabem no HUD.
    /// </summary>
    public static class DreamLines
    {
        public static readonly DreamLine[] VaseLines =
        {
            new DreamLine("Eu era um planeta. Agora guardo colheres.", "I used to be a planet. Now I keep spoons."),
            new DreamLine("Shh… a Espada do Destino está dormindo dentro de mim.", "Shh… the Sword of Destiny is asleep inside me."),
            new DreamLine("Você chegou amanhã. Volte ontem.", "You arrived tomorrow. Come back yesterday."),
            new DreamLine("O Ancião pediu pra avisar: o chão é opcional.", "The Elder asked me to tell you: the floor is optional."),
            new DreamLine("Toda borboleta já foi uma sopa. Pense nisso.", "Every butterfly was once a soup. Think about it."),
            new DreamLine("Não olhe pra lua. Ela está te olhando primeiro.", "Don't look at the moon. It's looking at you first."),
            new DreamLine("Me rega com silêncio e eu te levo embora.", "Water me with silence and I'll carry you away."),
        };

        public static readonly DreamLine Arrival = new DreamLine(
            "O fogo do acampamento ficou pra trás… e o céu tem um olho.",
            "The campfire is gone… and the sky has an eye.");

        public static readonly DreamLine ArrivalLucid = new DreamLine(
            "Espera… eu estou sonhando. O Anel Dimensional responde. [U]",
            "Wait… I'm dreaming. The Dimensional Ring answers. [U]");

        public static readonly DreamLine ArrivalNightmare = new DreamLine(
            "Sete cristais… e a Noite Eterna achou a porta do meu sonho.",
            "Seven crystals… and the Eternal Night found the door to my dream.");

        public static readonly DreamLine FissureWhisper = new DreamLine(
            "Fissuras violetas rasgam o céu. Algo está do outro lado do sono.",
            "Violet fissures tear the sky. Something waits on the other side of sleep.");

        public static readonly DreamLine RingPulse = new DreamLine(
            "O Anel pulsa: pontes acordam, portais ficam quietos, o sono se alonga.",
            "The Ring pulses: bridges wake, portals hold still, sleep stretches on.");

        public static readonly DreamLine RingSpent = new DreamLine(
            "O Anel ainda brilha, mas o sono já não estica mais.",
            "The Ring still glows, but sleep won't stretch any further.");

        public static readonly DreamLine RingNotLucid = new DreamLine(
            "O Anel não responde. Ainda não sei que estou sonhando.",
            "The Ring is silent. I don't know I'm dreaming yet.");

        public static readonly DreamLine WakeSoon = new DreamLine("O sonho está se desfazendo…", "The dream is coming apart…");
        public static readonly DreamLine FellOut = new DreamLine("Caí do sonho… e o sonho me pegou de volta.", "I fell out of the dream… and the dream caught me again.");
        public static readonly DreamLine NightmareDeath = new DreamLine("O pesadelo te expulsou. Você acorda ofegante, mas inteiro.", "The nightmare cast you out. You wake gasping, but whole.");
        public static readonly DreamLine ChestOpened = new DreamLine("Baú Onírico", "Dream Chest");
        public static readonly DreamLine ChestRare = new DreamLine("Baú do Abismo", "Abyss Chest");
        public static readonly DreamLine EchoName = new DreamLine("Eco de Malakor", "Echo of Malakor");

        public static readonly DreamLine PromptChest = new DreamLine("Abrir Baú Onírico", "Open Dream Chest");
        public static readonly DreamLine PromptVase = new DreamLine("Falar com o Vaso", "Talk to the Vase");
        public static readonly DreamLine PromptCocoon = new DreamLine("Tocar o Casulo", "Touch the Cocoon");
        public static readonly DreamLine CocoonLine = new DreamLine(
            "“O casulo só se rompe quando\na lagarta sente que não basta apenas comer.\nÉ PRECISO VOAR!”",
            "“The cocoon only breaks when\nthe caterpillar feels that merely eating is not enough.\nIT MUST FLY!”");

        public static readonly DreamLine WakeButton = new DreamLine("ACORDAR", "WAKE UP");
        public static readonly DreamLine HudErrante = new DreamLine("SONHO ERRANTE", "WANDERING DREAM");
        public static readonly DreamLine HudLucido = new DreamLine("SONHO LÚCIDO", "LUCID DREAM");
        public static readonly DreamLine HudPesadelo = new DreamLine("PESADELO", "NIGHTMARE");
        public static readonly DreamLine HudHint = new DreamLine("[F] interagir · [Espaço] pular · Shift/Ctrl correr · Botão direito girar câmera", "[F] interact · [Space] jump · Shift/Ctrl run · Right mouse rotate camera");
        public static readonly DreamLine HudHintLucid = new DreamLine("[U] Anel Dimensional", "[U] Dimensional Ring");
        public static readonly DreamLine HudHintNightmare = new DreamLine("[Clique / 1–8] atacar · [Botão dir.] auto-caça", "[Click / 1–8] attack · [Right click] auto-hunt");

        public static readonly DreamLine[] RegionNames =
        {
            new DreamLine("Ilha da Fogueira Que Não Queima", "Isle of the Fire That Doesn't Burn"),
            new DreamLine("Jardim das Ampulhetas ao Contrário", "Garden of Upside-Down Hourglasses"),
            new DreamLine("Biblioteca da Escada Sem Fim", "Library of the Endless Stair"),
            new DreamLine("Salão das Portas Soltas", "Hall of Loose Doors"),
            new DreamLine("Mar Que Cai Para Cima", "Sea That Falls Upward"),
            new DreamLine("Coração do Casulo", "Heart of the Cocoon"),
        };

        public static string T(DreamLine l, bool portuguese) => portuguese ? l.Pt : l.En;
    }
}
