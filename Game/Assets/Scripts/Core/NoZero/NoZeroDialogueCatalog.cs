namespace PlanetDiscover.Core.NoZero
{
    /// <summary>
    /// Catálogo puro (zero UnityEngine) de diálogos canônicos, dilema moral da Violinista Solenne,
    /// pistas da Sinfonia dos Três Tempos e falas de batalha da <b>4ª Fase — Nó-Zero (Cap. IV)</b>.
    /// </summary>
    public static class NoZeroDialogueCatalog
    {
        public static string GetRheaIntroTitle(bool en) =>
            en ? "RHEA VOSS · SYSTEM BREAKER" : "RHEA VOSS · QUEBRADORA DE SISTEMAS";

        public static string GetRheaIntroBody(bool en) => en
            ? "\"Nothing is more violent than people defending a comfortable lie. Yesterday is not home — it's just the ground behind your step.\"\n\n" +
              "The Sentinel of Yesterday locked the entire Node-Zero megastructure into an 11-minute nostalgic loop to hoard the 4th Fragment — the Crystal of the Past.\n\n" +
              "• West (04b · Avenue of Reflections): Tune the Low & Mid Frequency Towers and speak with Violinist Solenne.\n" +
              "• East (04c · Server Bastion): Tune the High Frequency Tower and break the Winged Abyssal Paladin (Lv. 42).\n" +
              "• North (04d · Metronome Tower): Cross the Phase Barrier and shatter the Sentinel of Yesterday (Lv. 44)!"
            : "«Nada é mais violento do que gente defendendo uma mentira confortável. O ontem não é casa — é só chão que ficou atrás do passo.»\n\n" +
              "A Sentinela do Ontem congelou toda a megaestrutura de Nó-Zero num loop nostálgico de 11 minutos para aprisionar o 4º Fragmento — o Cristal do Passado.\n\n" +
              "• Oeste (04b · Avenida dos Reflexos): Sintonize as Torres de Frequência Grave e Média e fale com a Violinista Solenne.\n" +
              "• Leste (04c · Bastilha dos Servidores): Sintonize a Torre Aguda e derrote o Paladino Abissal Alado (Lv. 42).\n" +
              "• Norte (04d · Torre do Metrônomo): Atravesse a Barreira de Fase e destrua a Sentinela do Ontem (Lv. 44)!";

        public static string GetSolenneTitle(bool en) =>
            en ? "VIOLINIST SOLENNE · LAST AWAKE MIND" : "VIOLINISTA SOLENNE · ÚLTIMA MENTE DESPERTA";

        public static string GetSolenneBody(NoZeroProgress progress, bool en)
        {
            bool solved = progress != null && progress.SymphonySolved;
            int cnt = progress != null ? progress.FrequenciesTunedCount : 0;
            if (en)
            {
                string status = solved
                    ? "✦ SYMPHONY OF THREE TIMES TUNED (3/3)! Surgical Dissonance (Third Way) is READY — we can decouple Solenne safely AND open the Metronome Phase Barrier!"
                    : $"⚠ Frequency Towers tuned: {cnt}/3 (Low & Mid in 04b West, High in 04c East). Tune all 3 first to unlock the Third Way — Surgical Dissonance!";
                return "\"I kept everyone's real memories alive by playing half a beat off the Metronome... until the neural grid wove my spine into its crystal relays.\"\n\n" +
                       status + "\n\nChoose how to breach the Metronome Phase Barrier:";
            }
            string statusPt = solved
                ? "✦ SINFONIA DOS TRÊS TEMPOS COMPLETA (3/3)! A Dissonância Cirúrgica (Terceira Via) está PRONTA — podemos desconectar Solenne viva E abrir a Barreira do Metrônomo!"
                : $"⚠ Torres de Frequência sintonizadas: {cnt}/3 (Grave e Média em 04b Oeste, Aguda em 04c Leste). Sintonize as 3 primeiro para liberar a Terceira Via — Dissonância Cirúrgica!";
            return "«Mantive as memórias reais vivas tocando meio compasso fora do Metrônomo... mas fiquei presa na malha neural da Torre.»\n\n" +
                   statusPt + "\n\nEscolha como romper a Barreira de Fase do Metrônomo:";
        }

        public static string GetFrequencySuccessToast(NoZeroInteractKind kind, int totalTuned, bool en)
        {
            switch (kind)
            {
                case NoZeroInteractKind.FrequencyTowerLow:
                    return en
                        ? $"✦ Low Frequency Tower tuned — sub-harmonic bass cracks the 11-minute mirror! ({totalTuned}/3)"
                        : $"✦ Torre de Frequência Grave sintonizada — pulso sub-harmônico racha o loop de 11 minutos! ({totalTuned}/3)";
                case NoZeroInteractKind.FrequencyTowerMid:
                    return en
                        ? $"✦ Mid Frequency Tower tuned — optical reflections aligned out of phase! ({totalTuned}/3)"
                        : $"✦ Torre de Frequência Média sintonizada — reflexos ópticos desalinhados do loop! ({totalTuned}/3)";
                default:
                    return en
                        ? $"✦ High Frequency Tower tuned — quantum servers desynchronized from the Metronome! ({totalTuned}/3)"
                        : $"✦ Torre de Frequência Aguda sintonizada — servidores quânticos dessincronizados do Metrônomo! ({totalTuned}/3)";
            }
        }

        public static string GetSentinelBattleCry(int phase, bool en)
        {
            switch (phase)
            {
                case 1:
                    return en
                        ? "SENTINEL OF YESTERDAY: \"Eleven minutes of perfection — why choose tomorrow when memory never bleeds?\""
                        : "SENTINELA DO ONTEM: «Onze minutos perfeitos — por que escolher o amanhã quando a memória nunca sangra?»";
                case 2:
                    return en
                        ? "SENTINEL OF YESTERDAY: \"GRAVITATIONAL CLOCK ENGAGED! Rewind their wounds into obsidian glass!\""
                        : "SENTINELA DO ONTEM: «RELÓGIO GRAVITACIONAL ATIVADO! Rebobinem seus passos até virarem vidro de obsidiana!»";
                default:
                    return en
                        ? "SENTINEL OF YESTERDAY: \"PRISMATIC BARRAGE! The Crystal of the Past stays sealed inside Minute Eleven!\""
                        : "SENTINELA DO ONTEM: «RAJADA PRISMÁTICA! O Cristal do Passado jamais sairá do Minuto Onze!»";
            }
        }

        public static string GetChapterVictoryTitle(bool en) =>
            en ? "FRAGMENT 4/7 CLAIMED · CRYSTAL OF THE PAST" : "FRAGMENTO 4/7 CONQUISTADO · CRISTAL DO PASSADO";

        public static string GetChapterVictoryBody(NoZeroProgress progress, bool en)
        {
            bool saved = progress != null && progress.IsSolenneSaved;
            if (en)
            {
                string epilogue = saved
                    ? "Violinist Solenne broke free from the neural grid — she now plays the waking melody every dawn at ANU's Free Harbor."
                    : "Solenne's silent violin remains on the Avenue of Reflections: shutting down an illusion without care also hurts those who dreamed inside it.";
                return "✦ Sword of Destiny Fragment 4/7 — CRYSTAL OF THE PAST (Cooldown Reduction & Temporal Clarity) socketed into your chronicle!\n\n" +
                       epilogue + "\n\n" +
                       "Rhea Voss pulls encrypted astral coordinates from Node-Zero's servers: the next trail points straight to CHAPTER V — GLASS MIRAGE!\n\n" +
                       "Life Lesson (Butterfly Codex): \"Nostalgia Is a Cage Locked From the Inside — yesterday is only the ground behind your step.\"";
            }
            string epiloguePt = saved
                ? "Violinista Solenne foi liberta da malha neural — ela agora toca a melodia de abertura de cada manhã no Porto Livre de ANU."
                : "O violino calado de Solenne lembra na Avenida dos Reflexos: desligar uma ilusão sem cuidado também fere quem sonhava dentro dela.";
            return "✦ Fragmento 4/7 da Espada do Destino — CRISTAL DO PASSADO (Redução de Recarga & Clareza Temporal) conquistado!\n\n" +
                   epiloguePt + "\n\n" +
                   "Rhea Voss extrai dos servidores de Nó-Zero as coordenadas do mosteiro oposto: o próximo sinal aponta para o CAPÍTULO V — MIRAGEM DE VIDRO!\n\n" +
                   "Lição do Códice da Borboleta: «Nostalgia É Gaiola Trancada Por Dentro — viver preso ao ontem é morrer antes do coração parar.»";
        }
    }
}
