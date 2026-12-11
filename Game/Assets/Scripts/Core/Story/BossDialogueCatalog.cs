using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Entrada oficial de diálogo ou vocalização de chefe (Fase 1 Khar-Dûn e Fase 2 Vael-Mora).
    /// Mapeia 1:1 o ID de áudio oficial (VO_*) ao falante, direção vocal e texto verbatizado PT-BR + EN.
    /// </summary>
    public sealed class BossDialogueEntry
    {
        public string AudioId;
        public string PrimaryAudioId;
        public string BossId;
        public string SpeakerPt;
        public string SpeakerEn;
        public string DirectionPt;
        public string DirectionEn;
        public string TextPt;
        public string TextEn;
        public bool IsSfxOnly;
        public bool IsBaseConfirmed;

        public string GetSpeaker(GameLanguage lang) =>
            LocalizationCatalog.T(SpeakerPt ?? string.Empty, string.IsNullOrEmpty(SpeakerEn) ? (SpeakerPt ?? string.Empty) : SpeakerEn, lang);

        public string GetDirection(GameLanguage lang) =>
            LocalizationCatalog.T(DirectionPt ?? string.Empty, string.IsNullOrEmpty(DirectionEn) ? (DirectionPt ?? string.Empty) : DirectionEn, lang);

        public string GetText(GameLanguage lang)
        {
            if (lang == GameLanguage.BR) return TextPt ?? string.Empty;
            if (lang == GameLanguage.EN) return string.IsNullOrEmpty(TextEn) ? (TextPt ?? string.Empty) : TextEn;
            return LocalizationCatalog.T(TextPt ?? string.Empty, string.IsNullOrEmpty(TextEn) ? (TextPt ?? string.Empty) : TextEn, lang);
        }
    }

    /// <summary>
    /// Roteiro oficial unificado de falas e IDs de áudio (VO_*) de todos os 5 Chefes definidos
    /// na Fase 1 (Khar-Dûn) e Fase 2 (Vael-Mora). Fonte única de verdade para diálogo, legendas de combate e dublagem.
    /// </summary>
    public static class BossDialogueCatalog
    {
        // ============================================================ IDs de Áudio Oficiais (VO_*)

        // Fase 1 — Khar-Dûn — Devorador de Crosta
        public const string VoKharDunCrab01Emergencia = "VO_KharDun_Crab_01_Emergencia";
        public const string VoKharDunCrab02Laminas = "VO_KharDun_Crab_02_Laminas";
        public const string VoKharDunCrab03Furia50 = "VO_KharDun_Crab_03_Furia50";
        public const string VoKharDunCrab04Colapso = "VO_KharDun_Crab_04_Colapso";

        // Fase 2 — Vael-Mora — Árvore Ancestral
        public const string VoArvore01Abertura = "VO_Arvore_01_Abertura";
        public const string VoArvore02Centelha = "VO_Arvore_02_Centelha";
        public const string VoArvore03Escolha = "VO_Arvore_03_Escolha";
        public const string VoArvore04Pacto = "VO_Arvore_04_Pacto";
        public const string VoArvore05CombateInicio = "VO_Arvore_05_CombateInicio";
        public const string VoArvore06CombateGolpe = "VO_Arvore_06_CombateGolpe";
        public const string VoArvore07Derrota = "VO_Arvore_07_Derrota";

        // Fase 2 — Vael-Mora — Serpente Cósmica (3 Cabeças)
        public const string VoSerpente01Abertura = "VO_Serpente_01_Abertura";
        public const string VoSerpente01AberturaSolo = "VO_Serpente_01_Abertura_Solo";
        public const string VoSerpente02TribunalCentral = "VO_Serpente_02_Tribunal";
        public const string VoSerpente02TribunalEsquerda = "VO_Serpente_02_Tribunal_Esquerda";
        public const string VoSerpente02TribunalDireita = "VO_Serpente_02_Tribunal_Direita";
        public const string VoSerpente03VerdadeCentral1 = "VO_Serpente_03_Verdade";
        public const string VoSerpente03VerdadeEsquerda = "VO_Serpente_03_Verdade_Esquerda";
        public const string VoSerpente03VerdadeCentral2 = "VO_Serpente_03_Verdade_Central2";
        public const string VoSerpente04MentiraCombateDireita = "VO_Serpente_04_MentiraCombate";
        public const string VoSerpente04MentiraCombateCentral = "VO_Serpente_04_MentiraCombate_Central";
        public const string VoSerpente05CombateAcido = "VO_Serpente_05_CombateAcido";
        public const string VoSerpente06Derrota = "VO_Serpente_06_Derrota";

        // Fase 2 — Vael-Mora — Glob, o Grande Comedor
        public const string VoGlob01Abertura = "VO_Glob_01_Abertura";
        public const string VoGlob02Exigencia = "VO_Glob_02_Exigencia";
        public const string VoGlob03Banquete = "VO_Glob_03_Banquete";
        public const string VoGlob04GananciaForma12x = "VO_Glob_04_GananciaForma12x";
        public const string VoGlob05CombateEsmagar = "VO_Glob_05_CombateEsmagar";
        public const string VoGlob06CombateFome = "VO_Glob_06_CombateFome";
        public const string VoGlob07Derrota = "VO_Glob_07_Derrota";

        // Fase 2 — Vael-Mora — Vael, o Mestre do Tempo
        public const string VoVael01Abertura = "VO_Vael_01_Abertura";
        public const string VoVael02Malakor = "VO_Vael_02_Malakor";
        public const string VoVael03CombatePassado = "VO_Vael_03_CombatePassado";
        public const string VoVael04CombateFuturo = "VO_Vael_04_CombateFuturo";
        public const string VoVael05EstaseCostelas = "VO_Vael_05_EstaseCostelas";
        public const string VoVael06FaseFinal = "VO_Vael_06_FaseFinal";
        public const string VoVael07Derrota = "VO_Vael_07_Derrota";

        private static BossDialogueEntry E(
            string audioId,
            string bossId,
            string speakerPt,
            string speakerEn,
            string dirPt,
            string dirEn,
            string pt,
            string en,
            bool isSfxOnly = false,
            bool baseConfirmed = false,
            string primaryAudioId = null) =>
            new BossDialogueEntry
            {
                AudioId = audioId,
                PrimaryAudioId = string.IsNullOrEmpty(primaryAudioId) ? audioId : primaryAudioId,
                BossId = bossId,
                SpeakerPt = speakerPt,
                SpeakerEn = speakerEn,
                DirectionPt = dirPt ?? string.Empty,
                DirectionEn = dirEn ?? string.Empty,
                TextPt = pt ?? string.Empty,
                TextEn = en ?? string.Empty,
                IsSfxOnly = isSfxOnly,
                IsBaseConfirmed = baseConfirmed
            };

        private static readonly BossDialogueEntry[] Entries =
        {
            // ---- 1. FASE 1 — KHAR-DÛN — DEVORADOR DE CROSTA ----
            E(VoKharDunCrab01Emergencia, "khardun_crab",
                "Devorador de Crosta", "Crust Devourer",
                "rugido subgrave de rocha partindo misturado ao retinir agudo de lâminas de ferro se abrindo",
                "sub-bass roar of splitting rock blended with the sharp ring of unfolding iron blades",
                "Ferro estranho... carne fraca... a crosta devora tudo o que cai do céu.",
                "Strange iron... weak flesh... the crust devours everything that falls from the sky.",
                isSfxOnly: false),
            E(VoKharDunCrab02Laminas, "khardun_crab",
                "Devorador de Crosta", "Crust Devourer",
                "estalo seco de carapaça seguido de guincho metálico rasgando o ar",
                "dry crack of carapace followed by a metallic screech tearing through the air",
                string.Empty, string.Empty, isSfxOnly: true),
            E(VoKharDunCrab03Furia50, "khardun_crab",
                "Devorador de Crosta", "Crust Devourer",
                "grito gutural distorcido com chiado de vapor superaquecido saindo das juntas",
                "distorted guttural shriek with superheated steam hissing from the joints",
                string.Empty, string.Empty, isSfxOnly: true),
            E(VoKharDunCrab04Colapso, "khardun_crab",
                "Devorador de Crosta", "Crust Devourer",
                "uivo longo descendente que morre em um estrondo sísmico, iniciando o desabamento da caverna",
                "long descending howl dying in a seismic thunderclap as the cavern begins to collapse",
                string.Empty, string.Empty, isSfxOnly: true),

            // ---- 2. FASE 2 — VAEL-MORA — ÁRVORE ANCESTRAL ----
            E(VoArvore01Abertura, "arvore_ancestral",
                "Árvore Ancestral", "Ancestral Tree",
                "voz grave, calma, em coro sutil de folhas e ressonância profunda",
                "deep, calm voice in a subtle chorus of leaves and earthen resonance",
                "Antes de abrir a boca, pare. Escute o que está correndo debaixo das suas botas.",
                "Before you open your mouth, stop. Listen to what is running beneath your boots.",
                baseConfirmed: true),
            E(VoArvore02Centelha, "arvore_ancestral",
                "Árvore Ancestral", "Ancestral Tree",
                "reconhecendo a centelha do Anel e da Espada",
                "recognizing the ancient spark of the Ring and Blade",
                "O mundo respira em ciclos... o que sobe cai, o que se parte volta à raiz. E você carrega uma centelha antiga demais para mãos tão apressadas.",
                "The world breathes in cycles... what rises falls, what breaks returns to the root. And you carry a spark far too ancient for such hurried hands."),
            E(VoArvore03Escolha, "arvore_ancestral",
                "Árvore Ancestral", "Ancestral Tree",
                "teste de intenção — curvar-se ou atacar",
                "test of intent — bow or attack",
                "Toda energia tomada exige retorno. Se veio apenas arrancar o que brilha, erga sua lâmina e prove que suporta o peso da terra. Se veio compreender, curve-se e escute.",
                "All energy taken demands return. If you came only to tear out what shines, raise your blade and prove you can bear the weight of the earth. If you came to understand, bow and listen."),
            E(VoArvore04Pacto, "arvore_ancestral",
                "Árvore Ancestral", "Ancestral Tree",
                "pacto da clareira — troca justa",
                "pact of the glade — fair exchange",
                "Poucos ainda sabem ouvir antes de cortar. Leve a primeira chave... e leve meus frutos. Mais adiante, uma fome antiga vai testar se você prefere alimentar ou destruir.",
                "Few still know how to listen before cutting. Take the first key... and take my fruits. Further ahead, an ancient hunger will test whether you prefer to feed or to destroy."),
            E(VoArvore05CombateInicio, "arvore_ancestral",
                "Árvore Ancestral", "Ancestral Tree",
                "raízes se erguendo em fúria contida",
                "roots rising in measured wrath",
                "Então é aço que você oferece à raiz. Que a clareira cobre o preço da sua pressa.",
                "So it is steel you offer to the root. May the glade collect the price of your haste."),
            E(VoArvore06CombateGolpe, "arvore_ancestral",
                "Árvore Ancestral", "Ancestral Tree",
                "ondas de raiz rompendo o solo",
                "root waves tearing through the ground",
                "A terra lembra cada passo arrogante!",
                "The earth remembers every arrogant step!"),
            E(VoArvore07Derrota, "arvore_ancestral",
                "Árvore Ancestral", "Ancestral Tree",
                "galhos de vidro cedendo em silêncio profundo",
                "glass branches yielding in deep silence",
                "Você cortou o galho... mas não a raiz. Tome a chave. O tempo à frente não será tão paciente quanto eu.",
                "You cut the branch... but not the root. Take the key. The time ahead will not be as patient as I."),

            // ---- 3. FASE 2 — VAEL-MORA — SERPENTE CÓSMICA ----
            E(VoSerpente01Abertura, "serpente_cosmica",
                "Serpente Cósmica", "Cosmic Serpent",
                "três timbres sobrepostos e sibilantes descendo da falésia",
                "three overlapping hissing voices descending from the cliff",
                "Olhem só o que se arrastou até a minha pedra. Três mortais… e cheiro insuportável de mentira bem ensaiada.",
                "Look what has crawled onto my stone. Three mortals… and an unbearable stench of well-rehearsed lies.",
                baseConfirmed: true),
            E(VoSerpente01AberturaSolo, "serpente_cosmica",
                "Serpente Cósmica", "Cosmic Serpent",
                "três timbres sobrepostos e sibilantes descendo da falésia",
                "three overlapping hissing voices descending from the cliff",
                "Olhem só o que se arrastou até a minha pedra. Mais um mortal… e cheiro insuportável de mentira bem ensaiada.",
                "Look what has crawled onto my stone. Yet another mortal… and an unbearable stench of well-rehearsed lies.",
                baseConfirmed: true,
                primaryAudioId: VoSerpente01Abertura),
            E(VoSerpente02TribunalCentral, "serpente_cosmica",
                "Cabeça Central", "Central Head",
                "fria e inquisidora", "cold and inquisitive",
                "Antes de tocar na minha chave, responda sem enfeite.",
                "Before you touch my key, answer without embellishment."),
            E(VoSerpente02TribunalEsquerda, "serpente_cosmica",
                "Cabeça Esquerda", "Left Head",
                "irônica e sibilante", "ironic and hissing",
                "Diga o que realmente o trouxe até Vael-Mora — dever... ou medo do que deixou para trás?",
                "Tell me what truly brought you to Vael-Mora — duty... or fear of what you left behind?",
                primaryAudioId: VoSerpente02TribunalCentral),
            E(VoSerpente02TribunalDireita, "serpente_cosmica",
                "Cabeça Direita", "Right Head",
                "impaciente e agressiva", "impatient and aggressive",
                "Minta uma única sílaba e o ácido dissolve até o seu nome.",
                "Lie a single syllable and the acid dissolves even your name.",
                primaryAudioId: VoSerpente02TribunalCentral),
            E(VoSerpente03VerdadeCentral1, "serpente_cosmica",
                "Cabeça Central", "Central Head",
                "fria, avaliando o pulso", "cold, reading your pulse",
                "Raro... o pulso não vacilou.",
                "Rare... your pulse did not falter."),
            E(VoSerpente03VerdadeEsquerda, "serpente_cosmica",
                "Cabeça Esquerda", "Left Head",
                "irônica", "ironic",
                "Honestidade crua tem um gosto amargo, mas limpo.",
                "Raw honesty has a bitter taste, yet clean.",
                primaryAudioId: VoSerpente03VerdadeCentral1),
            E(VoSerpente03VerdadeCentral2, "serpente_cosmica",
                "Cabeça Central", "Central Head",
                "estendendo a proteção ácida e uma gota de veneno",
                "extending the acid protection and a drop of venom",
                "Leve a chave, a proteção contra o meu ácido e uma gota do meu veneno. O glutão do abismo reconhecerá o sabor.",
                "Take the key, protection against my acid, and a drop of my venom. The glutton of the abyss will recognize the flavor.",
                primaryAudioId: VoSerpente03VerdadeCentral1),
            E(VoSerpente04MentiraCombateDireita, "serpente_cosmica",
                "Cabeça Direita", "Right Head",
                "explodindo em fúria agressiva", "erupting in aggressive fury",
                "MENTIRA! Eu senti o cheiro antes de você respirar!",
                "LIE! I smelled it before you even drew breath!"),
            E(VoSerpente04MentiraCombateCentral, "serpente_cosmica",
                "Cabeça Central", "Central Head",
                "fria e implacável", "cold and implacable",
                "Julgamento encerrado. Que o ácido mostre o que sobra de você sem disfarce.",
                "Judgment closed. Let the acid reveal what remains of you without disguise.",
                primaryAudioId: VoSerpente04MentiraCombateDireita),
            E(VoSerpente05CombateAcido, "serpente_cosmica",
                "Cabeça Esquerda", "Left Head",
                "irônica, cercando com as três cabeças", "ironic, closing in with all three heads",
                "Para onde olha agora? Três olhos, nenhuma saída!",
                "Where do you look now? Three eyes, no way out!"),
            E(VoSerpente06Derrota, "serpente_cosmica",
                "Cabeça Central", "Central Head",
                "recuando sob o peso da derrota", "receding beneath defeat",
                "Forte o bastante para sobreviver à própria mentira... Leve a chave e o veneno. Vael vai enxergar o que você tentou esconder de nós.",
                "Strong enough to survive your own lie... Take the key and the venom. Vael will see what you tried to hide from us."),

            // ---- 4. FASE 2 — VAEL-MORA — GLOB, O GRANDE COMEDOR ----
            E(VoGlob01Abertura, "glob_grande_comedor",
                "Glob, o Grande Comedor", "Glob, the Great Devourer",
                "voz cavernosa e estrondosa ecoando pelo abismo",
                "cavernous, thunderous voice echoing across the abyss",
                "QUEM?! QUEM TÁ PISANDO NO MEU FUNDO?!",
                "WHO?! WHO IS STEPPING ON MY BOTTOM?!",
                baseConfirmed: true),
            E(VoGlob02Exigencia, "glob_grande_comedor",
                "Glob, o Grande Comedor", "Glob, the Great Devourer",
                "gula teatral e reverberação úmida",
                "theatrical gluttony with wet cavernous reverberation",
                "Pequeno... magro... não dá nem para um gole! Quer a chave que brilha no meu bucho? Então pague o banquete! Traga os frutos doces da Árvore e o veneno quente da Serpente — ou vire o prato principal!",
                "Small... scrawny... not even enough for a gulp! Want the key shining in my belly? Then pay the feast! Bring the sweet fruits of the Tree and the hot venom of the Serpent — or become the main course!"),
            E(VoGlob03Banquete, "glob_grande_comedor",
                "Glob, o Grande Comedor", "Glob, the Great Devourer",
                "satisfeito com o banquete, soltando a 3ª chave",
                "delighted by the feast, releasing the 3rd key",
                "Haaaah... doce da raiz... e o ardor da cobra! Isso sim acorda o abismo! Pegue sua maldita chave antes que eu mude de ideia... e suma da minha mesa!",
                "Haaaah... sweet from the root... and the sting of the serpent! Now THAT wakes the abyss! Take your damned key before I change my mind... and get off my table!"),
            E(VoGlob04GananciaForma12x, "glob_grande_comedor",
                "Glob, o Grande Comedor", "Glob, the Great Devourer",
                "fúria explosiva na Transformação Titânica 12x",
                "explosive fury during the 12x Titanic Transformation",
                "VEIO DE MÃOS VAZIAS E OLHO GRANDE?! ENTÃO OLHE PARA CIMA! EU VOU CRESCER ATÉ ENGOLIR ESSE ABISMO INTEIRO COM VOCÊ DENTRO!",
                "CAME EMPTY-HANDED AND GREEDY-EYED?! THEN LOOK UP! I WILL GROW UNTIL I SWALLOW THIS ENTIRE ABYSS WITH YOU INSIDE!"),
            E(VoGlob05CombateEsmagar, "glob_grande_comedor",
                "Glob, o Grande Comedor", "Glob, the Great Devourer",
                "impacto sísmico abalando o abismo",
                "seismic slam shaking the abyss",
                "NÃO CORRE, PETISCO! VAI VIRAR POEIRA NO MEU CHÃO!",
                "DON'T RUN, SNACK! YOU'RE TURNING TO DUST ON MY FLOOR!"),
            E(VoGlob06CombateFome, "glob_grande_comedor",
                "Glob, o Grande Comedor", "Glob, the Great Devourer",
                "50% de HP — fúria abissal",
                "50% HP — abyssal fury",
                "AINDA DE PÉ?! EU NÃO MASTIGO DUAS VEZES!",
                "STILL STANDING?! I DON'T CHEW TWICE!"),
            E(VoGlob07Derrota, "glob_grande_comedor",
                "Glob, o Grande Comedor", "Glob, the Great Devourer",
                "voz se apagando ao fim da Forma 12x",
                "voice fading at the end of the 12x Form",
                "Argh... finalmente... o estômago... calou... Pegue a chave... devorador...",
                "Argh... at last... the stomach... went quiet... Take the key... devourer..."),

            // ---- 5. FASE 2 — VAEL-MORA — VAEL, O MESTRE DO TEMPO ----
            E(VoVael01Abertura, "vael_mestre_tempo",
                "VAEL", "VAEL",
                "voz solene, serena e cansada por éons de vigília, com eco temporal",
                "solemn, serene voice worn by eons of vigil, with temporal echo",
                "Sejam bem-vindos ao meu reino, eu sou Vael. Aqueles que aqui entrarem não retornarão. O tempo de vocês agora é meu.",
                "Welcome to my realm, I am Vael. Those who enter here shall not return. Your time is now mine.",
                baseConfirmed: true),
            E(VoVael02Malakor, "vael_mestre_tempo",
                "VAEL", "VAEL",
                "peso da vigília sobre a espiral corrompida",
                "weight of the vigil over the corrupted spiral",
                "Eons vigiando um relógio quebrado... Malakor corrompeu a própria espiral enquanto eu tentava congelar o erro. Se vieram atravessar meu domínio, provem que habitam o instante — e não a sombra dele.",
                "Eons watching over a broken clock... Malakor corrupted the very spiral while I tried to freeze the mistake. If you came to cross my domain, prove that you inhabit the instant — and not its shadow."),
            E(VoVael03CombatePassado, "vael_mestre_tempo",
                "VAEL", "VAEL",
                "ecos temporais do passado",
                "temporal echoes of the past",
                "Você ainda está PRESO AO QUE já acabou.",
                "You are still BOUND TO WHAT has already ended.",
                baseConfirmed: true),
            E(VoVael04CombateFuturo, "vael_mestre_tempo",
                "VAEL", "VAEL",
                "pêndulo da mandala / antecipação",
                "mandala pendulum / anticipation",
                "Não corra antes da hora.",
                "Do not run before your time.",
                baseConfirmed: true),
            E(VoVael05EstaseCostelas, "vael_mestre_tempo",
                "VAEL", "VAEL",
                "Estase das Costelas",
                "Stasis of the Ribs",
                "Fique imóvel. Sinta o peso de um segundo que nunca termina.",
                "Stay still. Feel the weight of a second that never ends."),
            E(VoVael06FaseFinal, "vael_mestre_tempo",
                "VAEL", "VAEL",
                "últimos 30% de HP — colapso da mandala",
                "final 30% HP — mandala collapse",
                "O pêndulo racha... finalmente alguém caminha no ritmo do presente. Mostrem-me se conseguem romper o ciclo!",
                "The pendulum cracks... at last someone walks to the rhythm of the present. Show me if you can break the cycle!"),
            E(VoVael07Derrota, "vael_mestre_tempo",
                "VAEL", "VAEL",
                "queda serena e libertação do tempo",
                "serene fall and liberation of time",
                "Enfim, poderei seguir no tempo... Estava preso há eons... Adeus...",
                "At last, I may move forward in time... I was trapped for eons... Farewell...",
                baseConfirmed: true)
        };

        private static readonly Dictionary<string, BossDialogueEntry> ById = BuildIndex();

        private static Dictionary<string, BossDialogueEntry> BuildIndex()
        {
            var map = new Dictionary<string, BossDialogueEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Entries.Length; i++)
                map[Entries[i].AudioId] = Entries[i];
            return map;
        }

        public static IReadOnlyList<BossDialogueEntry> All => Entries;

        public static BossDialogueEntry Get(string audioId)
        {
            if (string.IsNullOrEmpty(audioId)) return null;
            return ById.TryGetValue(audioId, out var entry) ? entry : null;
        }

        public static string GetText(string audioId, GameLanguage lang)
        {
            var entry = Get(audioId);
            return entry != null ? entry.GetText(lang) : string.Empty;
        }

        public static string GetSpeaker(string audioId, GameLanguage lang)
        {
            var entry = Get(audioId);
            return entry != null ? entry.GetSpeaker(lang) : string.Empty;
        }
    }
}
