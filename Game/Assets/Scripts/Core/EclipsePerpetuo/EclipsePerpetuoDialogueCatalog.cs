namespace PlanetDiscover.Core.EclipsePerpetuo
{
    public static class EclipsePerpetuoDialogueCatalog
    {
        public static string GetTwinsIntroTitle(bool en) =>
            en ? "Selene & Noxian Vaelor — The Twins of the Anomaly" : "Selene & Noxian Vaelor — Os Gêmeos da Anomalia";

        public static string GetTwinsIntroBody(bool en) => en
            ? "Noxian: After six worlds, do you finally understand why the Great Expedition went mad?\nSelene & Noxian: Light without shadow blinds; shadow without light consumes. Create the Stable Penumbra with us."
            : "Noxian: Depois de seis mundos, vocês finalmente entenderam por que os heróis da Grande Expedição enlouqueceram?\nSelene & Noxian: Luz sem sombra cega; sombra sem luz consome. Crie a Penumbra Estável conosco.";

        public static string GetOrlaDilemmaTitle(bool en) =>
            en ? "Moral Dilemma — Guardian Sister Orla" : "Dilema de Peso Real — Guardiã Irmã Orla";

        public static string GetOrlaDilemmaBody(EclipsePerpetuoProgress progress, bool en)
        {
            bool thirdWay = progress != null && progress.CanChooseThirdWay;
            if (en)
            {
                return thirdWay
                    ? "Malakor's elite targets the outer pillar where blind Guardian Sister Orla guards the Eclipse archives. Choose: Pure Polarity Shortcut (+380 XP, Orla falls), Full Eclipse Trial (3.0x Horde, +200 Dust, saves Orla), or Third Way Stable Penumbra (1.6x tactical, saves Orla)."
                    : "Malakor's elite targets the outer pillar where blind Guardian Sister Orla guards the Eclipse archives. Choose: Pure Polarity Shortcut (+380 XP, Orla falls to the Memorial) or Full Eclipse Trial (3.0x Horde, +200 Dust, saves Orla).";
            }
            return thirdWay
                ? "A vanguarda de Malakor ataca o pilar externo onde a Guardiã Irmã Orla protege os arquivos do Eclipse. Escolha: Atalho da Polaridade Pura (+380 XP, Orla morre), Provação do Eclipse Inteiro (Horda 3.0x, +200 Pó, salva Orla) ou Terceira Via Penumbra Estável (1.6x tático, salva Orla)."
                : "A vanguarda de Malakor ataca o pilar externo onde a Guardiã Irmã Orla protege os arquivos do Eclipse. Escolha: Atalho da Polaridade Pura (+380 XP, Orla vai ao Memorial) ou Provação do Eclipse Inteiro (Horda 3.0x, +200 Pó, salva Orla).";
        }

        public static string GetLifeLessonTeaching(bool en) => en
            ? "Maturity is not killing your own shadow — it is integrating it consciously beside the light until both walk together."
            : "Maturidade não é matar a própria sombra — é integrá-la sob consciência junto à luz até que ambas caminhem juntas.";
    }
}
