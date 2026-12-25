namespace PlanetDiscover.Core.MarDeNevoa
{
    public static class MarDeNevoaDialogueCatalog
    {
        public static string GetDarianIntroTitle(bool en) =>
            en ? "Darian Locke — The Star Corsair" : "Darian Locke — O Corsário Estelar";

        public static string GetDarianIntroBody(bool en) => en
            ? "The calm rift to ANU just opened to port. To starboard, an Imperial Dreadnought is trapping three unarmed civilian freighters. A conqueror slips through clean. A real navigator leaves nobody drowning in their own sea."
            : "A fenda calma para ANU acabou de abrir à esquerda. E à direita um Encouraçado de Malakor está cercando três cargueiros civis desarmados. Um conquistador passaria limpo. Um navegador de verdade não deixa ninguém afogar no próprio mar.";

        public static string GetConvoyDilemmaTitle(bool en) =>
            en ? "Moral Dilemma — 180 Refugees of the South Sector" : "Dilema de Peso Real — 180 Refugiados do Setor Sul";

        public static string GetConvoyDilemmaBody(MarDeNevoaProgress progress, bool en)
        {
            bool thirdWay = progress != null && progress.CanChooseThirdWay;
            if (en)
            {
                return thirdWay
                    ? "The 3 civilian freighters are cornered. Choose: Calm Rift Shortcut (+900 SOB, 180 refugees perish), Full Tide Trial (3.0x Horde, +240 Dust, saves all 180), or Third Way Gravity Sextant (1.6x tactical, saves all 180)."
                    : "The 3 civilian freighters are cornered. Choose: Calm Rift Shortcut (+900 SOB, silence on the radio becomes the heaviest scar of the Memorial) or Full Tide Trial (3.0x Horde, +240 Dust, saves all 180 refugees).";
            }
            return thirdWay
                ? "Os 3 cargueiros civis estão cercados. Escolha: Atalho da Fenda Calma (+900 SOB, 180 refugiados caem no Memorial), Provação da Maré Inteira (Horda 3.0x, +240 Pó, salva os 180) ou Terceira Via Sextante da Maré (1.6x tático, salva os 180)."
                : "Os 3 cargueiros civis estão cercados. Escolha: Atalho da Fenda Calma (+900 SOB, silêncio eterno no canal de rádio) ou Provação da Maré Inteira (Horda 3.0x, +240 Pó, salva os 180 refugiados).";
        }

        public static string GetLifeLessonTeaching(bool en) => en
            ? "Freedom without compassion is not freedom — it is only fast selfishness."
            : "Liberdade sem compaixão não é liberdade — é apenas egoísmo veloz.";
    }
}
