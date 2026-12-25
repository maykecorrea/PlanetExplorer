namespace PlanetDiscover.Core.FendaDestrocos
{
    /// <summary>
    /// Diálogos canônicos do Capítulo VII — Fenda dos Destroços (Codex &amp; Livro Crônicas de ANU).
    /// </summary>
    public static class FendaDestrocosDialogueCatalog
    {
        public static string GetKieranIntroTitle(bool en) =>
            en ? "Kieran Ashvale — The Dimensional Mercenary" : "Kieran Ashvale — O Mercenário Dimensional";

        public static string GetKieranIntroBody(bool en) => en
            ? "Malakor paid me half up front to steal your Ring — and just decided to save the second half by crushing us both together. For the next twenty minutes, I am your most loyal employee."
            : "Malakor me pagou metade adiantado para roubar seu Anel — e acabou de decidir economizar a segunda metade esmagando nós dois juntos. Pelos próximos vinte minutos, sou seu funcionário mais leal.";

        public static string GetVexDilemmaTitle(bool en) =>
            en ? "Moral Dilemma — Scout Pilot Vex" : "Dilema de Peso Real — Piloto-Batedora Vex";

        public static string GetVexDilemmaBody(FendaDestrocosProgress progress, bool en)
        {
            bool thirdWay = progress != null && progress.CanChooseThirdWay;
            if (en)
            {
                return thirdWay
                    ? "The Dark Cruiser snapped the outer catwalk. Scout Pilot Vex's tug is drifting into the void. Because all 3 Jump Beacons are anchored, you can either take the Pragmatic Shortcut (+550 SOB, Vex falls), hold the Rift in a 2.8x Brutal Horde (+175 Dust, saves Vex), or trigger the Third Way Phase Anchors (1.6x tactical, saves Vex)."
                    : "The Dark Cruiser snapped the outer catwalk. Scout Pilot Vex's tug is slipping into the void. Take the Pragmatic Shortcut (+550 SOB, Vex falls to the Memorial) or hold the bubble open against a 2.8x Brutal Horde (+175 Crystal Dust, saves Vex).";
            }
            return thirdWay
                ? "O Cruzador Sombrio partiu a passarela externa e o rebocador da Piloto-Batedora Vex desliza para o abismo. Como os 3 Faróis de Salto estão ancorados, escolha: Atalho Pragmático (+550 SOB, Vex morre), Provação da Mão Estendida (Horda 2.8x, +175 Pó, salva Vex) ou Terceira Via (1.6x tático, salva Vex com maestria)."
                : "O Cruzador Sombrio partiu a passarela externa e o rebocador da Piloto-Batedora Vex desliza para o abismo. Escolha: Atalho Pragmático (+550 SOB, Vex vai ao Memorial) ou Provação da Mão Estendida (Horda 2.8x, +175 Pó, salva Vex).";
        }

        public static string GetLifeLessonTeaching(bool en) => en
            ? "Cynicism looks like cleverness, but it is just fear in disguise. Extending a hand without guarantee of return is the only gesture able to disarm someone used to betrayal."
            : "Cinismo parece inteligência, mas é só medo fantasiado de esperteza. Estender a mão sem garantia de retorno é o único gesto capaz de desarmar um coração acostumado a ser traído.";

        public static string GetVictoryLine(bool en) => en
            ? "First debt I ever paid with honor instead of gold. The Eclipse Sanctuary coordinates are yours."
            : "Primeira dívida que pago com honra, não com ouro. As coordenadas do Santuário do Eclipse são suas.";
    }
}
