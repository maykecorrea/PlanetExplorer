namespace PlanetDiscover.Core.MiragemDeVidro
{
    /// <summary>
    /// Catálogo puro (zero UnityEngine) de diálogos canônicos, dilema moral do Noviço Cego Elien,
    /// pistas do Xadrez da Causalidade Invertida e falas de batalha da <b>5ª Fase — Miragem de Vidro (Cap. V)</b>.
    /// </summary>
    public static class MiragemDialogueCatalog
    {
        public static string GetLucienIntroTitle(bool en) =>
            en ? "LUCIEN VEY · PSIONIC INQUISITOR" : "LUCIEN VEY · INQUISIDOR PSIÔNICO";

        public static string GetLucienIntroBody(bool en) => en
            ? "\"Every absolute prophecy is merely an algorithm written with vanity. Walk with me to the White Crypt, and let us carve a blind spot right through destiny.\"\n\n" +
              "The Psychic Parasite of Eternal Night has hijacked the Silent Oracle's glass monastery, enslaving Blind Novice Elien as a living amplifier of terror while hoarding Fragment 5/7 — the Future Crystal.\n\n" +
              "• North (Oracle Chessboard): Invert the 3 Causal Chessboard Pieces (Rook · Bishop · Inverted King) to unlock the Synaptic Cut (Third Way).\n" +
              "• West (05b · White Cloister): Speak with Blind Novice Elien.\n" +
              "• East (05c · White Crypt): Vanquish the Mirage Glass Sphinx (Lv. 65).\n" +
              "• Northeast (05d): Unseal the Blind-Spot Gate and destroy the Psychic Parasite!"
            : "«Toda profecia absoluta é apenas um algoritmo escrito com vaidade. Venha comigo à cripta e vamos abrir um ponto cego no destino.»\n\n" +
              "O Parasita Psíquico da Noite Eterna tomou o mosteiro espelhado do Oráculo Silencioso, usando o Noviço Cego Elien como amplificador de pânico enquanto oculta o Fragmento 5/7 — o Cristal do Futuro.\n\n" +
              "• Norte (Tabuleiro do Oráculo): Inverta as 3 Peças do Xadrez da Causalidade (Torre · Bispo · Rei Invertido) para liberar o Corte Sináptico (Terceira Via).\n" +
              "• Oeste (05b · Claustro Branco): Fale com o Noviço Cego Elien.\n" +
              "• Leste (05c · Cripta Branca): Enfrente a Esfinge de Vidro da Miragem (Lv. 65).\n" +
              "• Nordeste (05d): Abra o Selo do Ponto Cego e derrote o Parasita Psíquico!";

        public static string GetElienTitle(bool en) =>
            en ? "BLIND NOVICE ELIEN · GLASS MONASTERY APPRENTICE" : "NOVIÇO CEGO ELIEN · APRENDIZ DO MOSTEIRO DE VIDRO";

        public static string GetElienBody(MiragemProgress progress, bool en)
        {
            bool solved = progress != null && progress.ChessPuzzleSolved;
            int cnt = progress != null ? progress.ChessPiecesInvertedCount : 0;
            if (en)
            {
                string status = solved
                    ? "✦ CAUSAL CHESSBOARD INVERTED (3/3)! The Synaptic Cut (Third Way) is READY — we can sever the parasite's link, save Elien, AND open the Blind-Spot Seal!"
                    : $"Causal Chessboard status: {cnt}/3 prophetic pieces inverted (North, Oracle Chessboard). Invert all 3 pieces first to unlock the Third Way — Synaptic Cut!";
                return "\"The Parasite weaves tomorrow's worst fears straight through my blindfold so every mirror screams what hasn't even happened yet...\"\n\n" +
                       status + "\n\nChoose how to break the Silent Oracle's seal:";
            }
            string statusPt = solved
                ? "✦ XADREZ DA CAUSALIDADE INVERTIDO (3/3)! O Corte Sináptico (Terceira Via) está PRONTO — podemos cortar o vínculo psíquico, salvar Elien E destravar o Selo do Ponto Cego!"
                : $"Xadrez da Causalidade: {cnt}/3 peças invertidas no Tabuleiro do Oráculo (Norte). Inverta as 3 primeiro para liberar a Terceira Via — Corte Sináptico!";
            return "«O Parasita usa minha venda como antena para projetar visões de terror em cada espelho do mosteiro... ele cobra hoje o medo de um amanhã que nem existe!»\n\n" +
                   statusPt + "\n\nEscolha como romper o Selo do Labirinto Psíquico:";
        }

        public static string GetChessPieceInvertedToast(MiragemInteractKind kind, int totalInverted, bool en)
        {
            switch (kind)
            {
                case MiragemInteractKind.ChessRook:
                    return en
                        ? $"✦ Rook of Destiny inverted with Rhea's Static Noise! ({totalInverted}/3)"
                        : $"✦ Torre do Destino invertida com o Ruído de Rhea Voss! ({totalInverted}/3)";
                case MiragemInteractKind.ChessBishop:
                    return en
                        ? $"✦ Mirror Bishop shattered out of line by Dante's Recoil Shot! ({totalInverted}/3)"
                        : $"✦ Bispo do Espelho desviado pelo Recuo Balístico de Dante! ({totalInverted}/3)";
                default:
                    return en
                        ? $"✦ Inverted King unmasked by the Ring's Blind-Spot Pulse! ({totalInverted}/3)"
                        : $"✦ Rei Invertido dessincronizado pelo Ponto Cego do Anel de ANU! ({totalInverted}/3)";
            }
        }

        public static string GetSphinxBattleCry(bool en) => en
            ? "MIRAGE GLASS SPHINX: \"Every reflection already saw your fall — kneel before the White Crypt's verdict!\""
            : "ESFINGE DE VIDRO DA MIRAGEM: «Todos os espelhos já sentenciaram sua queda — ajoelhem-se diante da Cripta Branca!»";

        public static string GetParasiteBattleCry(int phase, bool en)
        {
            switch (phase)
            {
                case 1:
                    return en
                        ? "PSYCHIC PARASITE: \"PSYCHIC PULSE! Why fight a future I already carved into your glass veins?\""
                        : "PARASITA PSÍQUICO: «PULSO PSÍQUICO! Por que lutar contra um futuro que já gravei em seus nervos de vidro?»";
                case 2:
                    return en
                        ? "PSYCHIC PARASITE: \"MIRRORS OF TERROR! Look into a thousand tomorrow-ghosts and freeze in dread!\""
                        : "PARASITA PSÍQUICO: «ESPELHOS DE TERROR! Contemplem mil futuros de ruína e paralisem sob o pânico!»";
                default:
                    return en
                        ? "PSYCHIC PARASITE: \"PROPHETIC COLLAPSE! If the oracle must die, every certainty shatters with me!\""
                        : "PARASITA PSÍQUICO: «COLAPSO PROFÉTICO! Se o oráculo cair, todas as certezas se estilhaçarão comigo!»";
            }
        }

        public static string GetChapterVictoryTitle(bool en) =>
            en ? "FRAGMENT 5/7 CLAIMED · FUTURE CRYSTAL" : "FRAGMENTO 5/7 CONQUISTADO · CRISTAL DO FUTURO";

        public static string GetChapterVictoryBody(MiragemProgress progress, bool en)
        {
            bool saved = progress != null && progress.IsElienSaved;
            if (en)
            {
                string epilogue = saved
                    ? "Blind Novice Elien refused determinism and pledged to become the historian of free choices at ANU's Free Harbor."
                    : "Elien's white blindfold rests upon the marble altar — a quiet reminder of the cost of burning the patient alongside the illness.";
                return "✦ Sword of Destiny Fragment 5/7 — FUTURE CRYSTAL (+10% Crit & Magic Penetration) socketed into your chronicle!\n\n" +
                       epilogue + "\n\n" +
                       "Lucien Vey listens to the Psychic Parasite's final dying echo and traces its biological root straight toward CHAPTER VI — VENOMOUS JUNGLE OF VYR!\n\n" +
                       "Life Lesson (Butterfly Codex): \"Anxiety Is Slavery to Control — paying today's tax for a tomorrow that may never arrive turns anyone into a servant of fear prophets.\"";
            }
            string epiloguePt = saved
                ? "O Noviço Cego Elien recusou o determinismo e tornou-se o historiador das escolhas livres no Porto Livre de ANU."
                : "A faixa branca do Noviço Cego Elien repousa no altar — lembrando o custo de destruir a doença junto com o doente.";
            return "✦ Fragmento 5/7 da Espada do Destino — CRISTAL DO FUTURO (+10% Crítico e Penetração Mágica) conquistado!\n\n" +
                   epiloguePt + "\n\n" +
                   "Lucien Vey escuta o último vestígio do Parasita Psíquico e rastreia sua raiz biológica diretamente até o CAPÍTULO VI — SELVA VENENOSA DE VYR!\n\n" +
                   "Lição do Códice da Borboleta: «Ansiedade É Escravidão Ao Controle — tentar pagar hoje o imposto de um amanhã que talvez nunca chegue transforma quem exige garantias em escravo de profetas de medo.»";
        }
    }
}
