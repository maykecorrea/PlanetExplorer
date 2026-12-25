namespace PlanetDiscover.Core.CoracaoAnu
{
    public static class CoracaoAnuDialogueCatalog
    {
        public static string GetMalakorOpening(bool en) => en
            ? "With all seven fragments, I will erase pain, war, and death. I will make the universe perfect and still forever."
            : "Com os sete fragmentos, apagarei a dor, a guerra e a morte. Farei o universo perfeito e imóvel para sempre.";

        public static string GetBearerResponse(string bearerName, bool en)
        {
            string b = string.IsNullOrWhiteSpace(bearerName) ? "Kael" : bearerName;
            return en
                ? $"{b}: You never understood why the Great Architect cracked our cocoon. The Divine Gene does not belong to ANU alone. Your perfect peace is just a well-lit tomb."
                : $"{b}: Você nunca entendeu por que o Grande Arquiteto rachou nosso casulo. O Gene Divino não pertence só a ANU. Pertence a tudo o que respira. A sua paz perfeita é só um túmulo bem iluminado.";
        }

        public static string GetMalakorFinalBreath(bool en) => en
            ? "You... managed to hold light and night in the same hand... without going mad."
            : "Vocês... conseguiram segurar a luz e a noite na mesma mão... sem enlouquecer.";

        public static string GetMonumentDescription(string monumentId, bool en)
        {
            switch (monumentId)
            {
                case CoracaoAnuIds.MonumentBridgeCrestId:
                    return en
                        ? "Crest of the Bridge — solar flame and sword honoring the sacrifice of Chapter II."
                        : "O Brasão da Ponte — chama solar e espada em honra ao sacrifício do Cap. II.";
                case CoracaoAnuIds.MonumentVyrFlowerId:
                    return en
                        ? "Flower of Vyr on Stone — a bioluminescent orchid blooming from ancient ANU rock."
                        : "A Flor de Vyr na Pedra — uma orquídea bioluminescente brotando da rocha antiga de ANU.";
                default:
                    return en
                        ? "Circle of the Ten — the emblems of all nine peoples and crafts united in an open ring."
                        : "O Círculo dos Dez — os símbolos das nove raças e ofícios unidos em anel aberto.";
            }
        }

        public static string GetLifeLessonTeaching(bool en) => en
            ? "The highest test of power is holding everything in your hands and opening your fingers so the other may be free."
            : "O auge do poder é segurar tudo nas mãos e abrir os dedos para que o outro seja livre.";

        public static string GetEpilogueClosing(bool en) => en
            ? "No victory is free and no life is disposable. The cocoon is behind you. The journey is finally free."
            : "Nenhuma vitória é de graça e nenhuma vida é descartável. O casulo ficou para trás. A viagem, finalmente, é livre.";
    }
}
