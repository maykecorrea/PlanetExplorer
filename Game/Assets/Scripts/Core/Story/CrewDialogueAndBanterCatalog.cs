using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    public enum CrewSceneUnlockRule
    {
        AlwaysAvailable = 0,
        ChapterCompleted = 1,
        AnyAnchorSaved = 2,
        AnyAnchorFallen = 3,
        EpilogueCompleted = 4
    }

    public enum CrewBanterCategory
    {
        CombatStart = 0,
        BrutalHorde = 1,
        PotionUse = 2,
        CriticalHit = 3,
        LowHp = 4,
        Victory = 5,
        Exploration = 6
    }

    public sealed class CrewDialogueLine
    {
        public string Speaker;
        public string StageNote;
        public string Text;

        public CrewDialogueLine(string speaker, string text, string stageNote = "")
        {
            Speaker = speaker;
            Text = text;
            StageNote = stageNote;
        }
    }

    public sealed class CrewDialogueSceneDefinition
    {
        public string SceneId;
        public int OrderNumber; // 1..14
        public string Title;
        public string LocationLabel;
        public string[] Participants;
        public CrewSceneUnlockRule UnlockRule;
        public int RequiredChapterIndex; // Para ChapterCompleted (0 = Prólogo, 1..10 = Cap. I..X, 11 = Epílogo)
        public int RewardCrystalDust = 15;
        public int RewardJp = 40;
        public List<CrewDialogueLine> Lines = new List<CrewDialogueLine>();
    }

    public sealed class CrewBanterExchange
    {
        public string BanterId;
        public CrewBanterCategory Category;
        public string Title;
        public string[] RequiredLegendaryIds; // vazio = sempre elegível
        public List<CrewDialogueLine> Lines = new List<CrewDialogueLine>();
    }

    /// <summary>
    /// Catálogo oficial do Livro II-B de <c>CODEX_OFICIAL_PLANET_DISCOVER.md</c> (Core puro, zero UnityEngine):
    /// - 14 Cenas completas de interação no convés da Nave-Mãe (+15 Pó de Cristal e +40 JP na 1a visualização)
    /// - 47 Banters dinâmicos em tempo real (combate, horda brutal, poção, crítico, HP baixo, vitória, exploração)
    /// </summary>
    public static class CrewDialogueAndBanterCatalog
    {
        public const int FirstWatchCrystalDustReward = 15;
        public const int FirstWatchJpReward = 40;

        public static readonly IReadOnlyList<CrewDialogueSceneDefinition> Scenes = BuildScenes();
        public static readonly IReadOnlyList<CrewBanterExchange> Banters = BuildBanters();

        public static string FormatLineForBearer(string rawText, string bearerShortName)
        {
            if (string.IsNullOrEmpty(rawText)) return string.Empty;
            string safe = string.IsNullOrWhiteSpace(bearerShortName) ? "Kael" : bearerShortName.Trim();
            return rawText.Replace("[Portador]", safe).Replace("[Nome]", safe);
        }

        public static CrewDialogueSceneDefinition GetScene(string sceneId)
        {
            if (string.IsNullOrWhiteSpace(sceneId)) return null;
            for (int i = 0; i < Scenes.Count; i++)
            {
                if (string.Equals(Scenes[i].SceneId, sceneId.Trim(), StringComparison.OrdinalIgnoreCase))
                    return Scenes[i];
            }
            return null;
        }

        public static bool IsSceneUnlocked(CrewDialogueSceneDefinition scene, MainStoryChroniclesState state)
        {
            if (scene == null) return false;
            if (scene.UnlockRule == CrewSceneUnlockRule.AlwaysAvailable) return true;
            if (state == null) return false;
            MainStoryChroniclesCatalog.EnsureStateLists(state);

            switch (scene.UnlockRule)
            {
                case CrewSceneUnlockRule.ChapterCompleted:
                    if (scene.RequiredChapterIndex < 0) return true;
                    if (scene.RequiredChapterIndex == 0 && state.CompletedChapterIds.Count == 0) return true;
                    if (state.CurrentChapterIndex > scene.RequiredChapterIndex) return true;
                    if (scene.RequiredChapterIndex < MainStoryChroniclesCatalog.Chapters.Count)
                    {
                        string id = MainStoryChroniclesCatalog.Chapters[scene.RequiredChapterIndex].ChapterId;
                        return state.CompletedChapterIds.Contains(id);
                    }
                    return false;
                case CrewSceneUnlockRule.AnyAnchorSaved:
                    return state.SavedAnchorNpcs.Count > 0;
                case CrewSceneUnlockRule.AnyAnchorFallen:
                    return state.FallenAnchorMemorial.Count > 0;
                case CrewSceneUnlockRule.EpilogueCompleted:
                    return state.ChroniclesCompleted || state.CompletedChapterIds.Contains("anu_11_epilogo");
                default:
                    return false;
            }
        }

        public static bool HasWatchedScene(MainStoryChroniclesState state, string sceneId)
        {
            if (state == null || state.WatchedCrewSceneIds == null || string.IsNullOrWhiteSpace(sceneId)) return false;
            for (int i = 0; i < state.WatchedCrewSceneIds.Count; i++)
                if (string.Equals(state.WatchedCrewSceneIds[i], sceneId.Trim(), StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static CrewBanterExchange PickBanter(
            CrewBanterCategory category,
            ICollection<string> recruitedLegendaryIds,
            ICollection<string> recentlyPlayedIds,
            int seed = 0)
        {
            var eligible = new List<CrewBanterExchange>();
            var fallback = new List<CrewBanterExchange>();

            for (int i = 0; i < Banters.Count; i++)
            {
                var b = Banters[i];
                if (b.Category != category) continue;
                bool reqMet = true;
                if (b.RequiredLegendaryIds != null && b.RequiredLegendaryIds.Length > 0)
                {
                    if (recruitedLegendaryIds == null)
                    {
                        reqMet = false;
                    }
                    else
                    {
                        for (int r = 0; r < b.RequiredLegendaryIds.Length; r++)
                        {
                            if (!recruitedLegendaryIds.Contains(b.RequiredLegendaryIds[r]))
                            {
                                reqMet = false;
                                break;
                            }
                        }
                    }
                }
                if (!reqMet) continue;
                fallback.Add(b);
                if (recentlyPlayedIds == null || !recentlyPlayedIds.Contains(b.BanterId))
                    eligible.Add(b);
            }

            var pool = eligible.Count > 0 ? eligible : fallback;
            if (pool.Count == 0) return null;
            int idx = Math.Abs(seed) % pool.Count;
            return pool[idx];
        }

        private static List<CrewDialogueSceneDefinition> BuildScenes()
        {
            return new List<CrewDialogueSceneDefinition>
            {
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_01_hangar_anu", OrderNumber = 1,
                    Title = "O Peso da Espada Antes da Queda", LocationLabel = "Prólogo · Hangar Real de ANU",
                    Participants = new[] { "[Portador]", "Primeiro Ancião", "Aprendiz Toren" },
                    UnlockRule = CrewSceneUnlockRule.AlwaysAvailable, RequiredChapterIndex = 0,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Aprendiz Toren", "Príncipe! As células auxiliares finalmente acenderam — só não prometo que o aquecedor funcione depois do salto!", "ofegante, limpando graxa do rosto"),
                        new CrewDialogueLine("[Portador]", "Toren, você não precisa ficar aqui embaixo. Sobe na cápsula agora!", "segurando a Espada do Destino"),
                        new CrewDialogueLine("Aprendiz Toren", "Se eu soltar essa trava manual antes da descompressão, a cápsula bate na comporta. Relaxa... eu conheço cada parafuso desse corredor.", "sorrindo torto"),
                        new CrewDialogueLine("Primeiro Ancião", "Olhe nos olhos dele. Guarde esse rosto. É fácil amar um império quando ele brilha nos vitrais; difícil é amar as pessoas de carne que seguram as vigas quando tudo cai.", "mão firme no ombro"),
                        new CrewDialogueLine("[Portador]", "Pai... venha comigo. A gente dá um jeito!", "voz embargada"),
                        new CrewDialogueLine("Primeiro Ancião", "Você cresceu dentro de um casulo de ouro. O casulo acabou de quebrar. Se quiser honrar ANU, não tente colar os cacos — aprenda a voar primeiro.", "sorriso sereno")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_02_cha_ferrugem", OrderNumber = 2,
                    Title = "O Chá de Ferrugem e o Luminoso", LocationLabel = "Cap. I · Acampamento em Khar-Dûn",
                    Participants = new[] { "Valerius Korr", "[Portador]" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 1,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Valerius Korr", "Bebe. Se não beber, a poeira ferrosa fecha sua garganta até o amanhecer.", "estendendo uma caneca amassada"),
                        new CrewDialogueLine("[Portador]", "Isso tem cheiro de bateria queimada com raiz seca.", "fazendo careta"),
                        new CrewDialogueLine("Valerius Korr", "E gosto pior ainda. Bem-vindo a Khar-Dûn, luminoso.", "quase um sorriso"),
                        new CrewDialogueLine("[Portador]", "Por que você insiste em me chamar de 'luminoso'? Tenho nome.", "dando um gole"),
                        new CrewDialogueLine("Valerius Korr", "Porque você ainda anda como se o chão te devesse desculpas por estar sujo. Quando aprender a cair sem olhar para trás procurando um servo... eu passo a usar seu nome.", "olhando a fogueira"),
                        new CrewDialogueLine("[Portador]", "Justo. E quando você aprender que nem todo mundo que veio do céu é seu inimigo... eu paro de dormir com a mão no punho da espada."),
                        new CrewDialogueLine("Valerius Korr", "Hah. Não pare, não. Dormir armado é a primeira coisa inteligente que você fez desde que caiu aqui.", "risada curta e seca")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_03_duas_laminas_vael", OrderNumber = 3,
                    Title = "Duas Lâminas Sob a Chuva de Vidro", LocationLabel = "Cap. II · Margem Espelhada de Vael-Mora",
                    Participants = new[] { "Angelica Solis", "Valerius Korr", "[Portador]" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 2,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Angelica Solis", "Então você caiu do céu num planeta de ferro, quase perdeu a cabeça para esse armário ambulante de grafite e agora vocês são melhores amigos?", "aquecendo as mãos"),
                        new CrewDialogueLine("Valerius Korr", "Não somos amigos. Temos um inimigo em comum e uma nave que mal segura pressão.", "afiando a lâmina"),
                        new CrewDialogueLine("[Portador]", "Ele só diz isso porque me deu chá de ferrugem e eu sobrevivi.", "rindo baixo"),
                        new CrewDialogueLine("Angelica Solis", "Ah! Então você já passou no rito de iniciação de Khar-Dûn! Obrigada, Korr, por não deixar ele morrer sozinho lá fora."),
                        new CrewDialogueLine("[Portador]", "E o que te fez parar de querer voltar no tempo?", "em voz baixa"),
                        new CrewDialogueLine("Angelica Solis", "Perceber que congelar uma flor para ela nunca murchar não salva a flor — só fabrica uma estátua triste. A gente vai salvar quem ainda está respirando hoje.", "sorriso calmo e forte")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_04_engenheiro_armario", OrderNumber = 4,
                    Title = "O Engenheiro e o Armário de Grafite", LocationLabel = "Cap. III · Oficina da Nave-Mãe",
                    Participants = new[] { "Dante Ferros", "Valerius Korr", "[Portador]" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 3,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Dante Ferros", "Quem foi o gênio que tentou soldar o condutor de dobra com fita térmica e esperança?", "debaixo do reator"),
                        new CrewDialogueLine("Valerius Korr", "Segurou dois saltos e uma entrada atmosférica.", "braços cruzados"),
                        new CrewDialogueLine("Dante Ferros", "Segurou porque o universo estava ocupado rindo de vocês! Em Ferrum-IX aprendi cedo: quando alguém lá em cima economiza num parafuso, quem morre é o coitado que está embaixo."),
                        new CrewDialogueLine("Valerius Korr", "Você fala demais, engenheiro. Mas pensa direito.", "assentindo devagar"),
                        new CrewDialogueLine("Dante Ferros", "Ei, [Portador]! Anota no diário de bordo: o Grão-Arquiteto acabou de fazer um elogio! Alguém checa se a gravidade inverteu!", "sorriso largo")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_05_firewall_cafe", OrderNumber = 5,
                    Title = "Quem Hackeou o Termostato e o Café?", LocationLabel = "Cap. IV · Ponte de Comando",
                    Participants = new[] { "Rhea Voss", "Dante Ferros", "[Portador]" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 4,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Dante Ferros", "RHEA! Por que a cafeteira da nave está tocando jazz em lá menor e pedindo senha biométrica?!", "xícara piscando em neon"),
                        new CrewDialogueLine("Rhea Voss", "Porque você estava tomando café queimado às três da manhã de novo. Se dormir seis horas seguidas, ela libera expresso duplo.", "pés no console"),
                        new CrewDialogueLine("[Portador]", "Vocês dois percebem que essa é a primeira vez que a nave parece uma casa de verdade?"),
                        new CrewDialogueLine("Rhea Voss", "...Em Nó-Zero, vivi dez anos rodeada de gente repetindo as mesmas frases a cada onze minutos. Era um silêncio disfarçado de barulho.", "sorriso suavizando"),
                        new CrewDialogueLine("Dante Ferros", "...Tá bom. Pode deixar o jazz na cafeteira. Mas se tocar samba quando eu calibrar o canhão, eu desconecto teu visor.")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_06_cirurgiao_quebradora", OrderNumber = 6,
                    Title = "O Cirurgião e a Quebradora", LocationLabel = "Cap. V · Observatório da Nave-Mãe",
                    Participants = new[] { "Lucien Vey", "Rhea Voss", "[Portador]" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 5,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Rhea Voss", "Fala a verdade, Inquisidor: você já leu o que eu vou dizer daqui a dez segundos?"),
                        new CrewDialogueLine("Lucien Vey", "Você vai fazer uma pergunta sarcástica para disfarçar que ainda tem pesadelos com o metrônomo de Nó-Zero.", "olhando as estrelas"),
                        new CrewDialogueLine("Rhea Voss", "Ok. Oficialmente assustador. Nota dez."),
                        new CrewDialogueLine("Lucien Vey", "Não precisei ler o futuro — só prestei atenção no seu dedo batendo no cinto quando o corredor fica silencioso. E você, [Portador], ainda aprende a viver no único lugar onde ninguém te algema: este segundo exato.")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_07_orquidea_motor", OrderNumber = 7,
                    Title = "A Orquídea no Motor de Dobra", LocationLabel = "Cap. VI · Corredor de Engenharia",
                    Participants = new[] { "Nyra Astria", "Dante Ferros", "Valerius Korr" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 6,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Dante Ferros", "Nyra! Tem um jardim inteiro nascendo no meu resfriador secundário!"),
                        new CrewDialogueLine("Nyra Astria", "É musgo-esponja de Vyr. Ele está filtrando o ozônio tóxico que o seu reator vaza desde Ferrum-IX. A qualidade do ar subiu trinta e quatro por cento.", "sorrindo serena"),
                        new CrewDialogueLine("Valerius Korr", "Não tire o musgo, engenheiro.", "segurando um regador improvisado"),
                        new CrewDialogueLine("Dante Ferros", "Korr?! Você estava... regando o motor?!"),
                        new CrewDialogueLine("Valerius Korr", "Estava testando a umidade do corredor. Volte ao trabalho.", "virando de costas")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_08_ladrao_jantar", OrderNumber = 8,
                    Title = "O Ladrão que Ficou Para o Jantar", LocationLabel = "Cap. VII · Refeitório da Nave-Mãe",
                    Participants = new[] { "Kieran Ashvale", "Valerius Korr", "Nyra Astria", "[Portador]" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 7,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Kieran Ashvale", "Alguém perdeu isso? Estava dando sopa no bolso direito do engenheiro.", "girando a chave inglesa"),
                        new CrewDialogueLine("Valerius Korr", "Devolva antes que eu prenda sua mão na mesa com uma adaga."),
                        new CrewDialogueLine("Nyra Astria", "Você não rouba porque precisa, Kieran. Você rouba para testar se a gente vai te expulsar antes que você se acostume com a mesa.", "servindo uma tigela quente"),
                        new CrewDialogueLine("[Portador]", "Ninguém vai te expulsar, Kieran. Mas se sumir meu Anel de novo, você lava a louça por um mês."),
                        new CrewDialogueLine("Kieran Ashvale", "Fechado. Só não conta pro Dante que a sopa da Nyra é melhor que a ração militar dele.", "olhos mais suaves")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_09_luz_sombra_mesa", OrderNumber = 9,
                    Title = "Luz e Sombra na Mesma Mesa", LocationLabel = "Cap. VIII · Salão de Observação",
                    Participants = new[] { "Selene Vaelor", "Noxian Vaelor", "Lucien Vey", "[Portador]" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 8,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Selene Vaelor", "Você joga com medo de perder a rainha, Lucien. Assim o tabuleiro inteiro fica congelado."),
                        new CrewDialogueLine("Noxian Vaelor", "Ele ainda acha que se calcular vinte lances antes, ninguém se machuca."),
                        new CrewDialogueLine("[Portador]", "Malakor achava que a sombra era um defeito. Olhar vocês dois juntos prova o contrário."),
                        new CrewDialogueLine("Selene Vaelor", "Sombra sem luz é fome."),
                        new CrewDialogueLine("Noxian Vaelor", "Luz sem sombra é tirania. Agora você segura as duas na mesma mão, [Portador]. Não trema quando chegar a ANU.")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_10_brinde_relampagos", OrderNumber = 10,
                    Title = "O Brinde Antes dos Relâmpagos", LocationLabel = "Cap. IX · Proa da Maré-Sem-Mapa",
                    Participants = new[] { "Darian Locke", "Dante Ferros", "Kieran Ashvale", "[Portador]" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 9,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Darian Locke", "Atenção, tripulação de suicidas bem-intencionados! À nossa frente há um muro de relâmpagos do tamanho de luas!", "erguendo cantil de prata"),
                        new CrewDialogueLine("Dante Ferros", "Por que você fala disso como se fosse um convite de casamento?!"),
                        new CrewDialogueLine("Darian Locke", "Porque é muito mais divertido morrer rindo do que viver pedindo permissão a um tirano! Ao vento que ninguém comprou — e ao céu aberto de ANU!")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_11_ultima_noite_anu", OrderNumber = 11,
                    Title = "A Mesa Cheia: A Última Noite Antes de ANU", LocationLabel = "Cap. X · Convés Principal",
                    Participants = new[] { "Os 10 Heróis Unidos" },
                    UnlockRule = CrewSceneUnlockRule.ChapterCompleted, RequiredChapterIndex = 9,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Valerius Korr", "Aí está. A terra de onde você caiu, [Portador].", "olhando os fragmentos de ANU"),
                        new CrewDialogueLine("[Portador]", "Você não me chamou de 'luminoso'."),
                        new CrewDialogueLine("Valerius Korr", "Porque quem cruzou nove mundos sangrando por desconhecidos não precisa de apelido. Você já provou quem é."),
                        new CrewDialogueLine("Rhea Voss", "Se a gente sair vivo amanhã, Dante, eu desbloqueio a cafeteira para sempre."),
                        new CrewDialogueLine("Lucien Vey", "Pela primeira vez na minha vida, não faço ideia de como termina... e nunca me senti tão livre."),
                        new CrewDialogueLine("[Portador]", "Pelo que perdemos. Por quem salvamos. Vamos acabar com a noite sem apagar as estrelas.")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_12_cicatrizes_horda", OrderNumber = 12,
                    Title = "Cicatrizes que Valeram a Pena", LocationLabel = "Convés Médico (Após Salvar um Âncora)",
                    Participants = new[] { "Valerius Korr", "[Portador]", "Dante Ferros" },
                    UnlockRule = CrewSceneUnlockRule.AnyAnchorSaved, RequiredChapterIndex = 0,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Valerius Korr", "Foi loucura segurar aquela horda inteira. Três vezes mais inimigos só para tirar civis do meio do fogo.", "enfaixando o antebraço"),
                        new CrewDialogueLine("[Portador]", "Você teria feito diferente?"),
                        new CrewDialogueLine("Valerius Korr", "...Não. Quando alguém sangra para proteger quem não pode pagar de volta, o aço fica mais leve."),
                        new CrewDialogueLine("Dante Ferros", "Pelo menos da próxima vez toma uma Poção de Aegis antes de virar escudo humano, tá bom?")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_13_silencio_pedra", OrderNumber = 13,
                    Title = "O Silêncio Diante da Pedra", LocationLabel = "Memorial de ANU (Após um Atalho)",
                    Participants = new[] { "[Portador]", "Valerius Korr", "Lucien Vey" },
                    UnlockRule = CrewSceneUnlockRule.AnyAnchorFallen, RequiredChapterIndex = 0,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("[Portador]", "Eu achei que precisava ser rápido... que a missão maior valia o atalho.", "olhando o Memorial"),
                        new CrewDialogueLine("Valerius Korr", "Na guerra, ninguém te prende por escolher o atalho. Esse é o problema — o universo te obriga a carregar o silêncio de quem ficou para trás."),
                        new CrewDialogueLine("Lucien Vey", "A culpa só vira prisão quando te paralisa; quando te acorda, vira juramento de não deixar o próximo morrer sozinho.")
                    }
                },
                new CrewDialogueSceneDefinition
                {
                    SceneId = "scene_14_manha_porto_livre", OrderNumber = 14,
                    Title = "Manhã no Porto Livre", LocationLabel = "Epílogo · Praça Aberta de ANU",
                    Participants = new[] { "Toda a Tripulação Reunida" },
                    UnlockRule = CrewSceneUnlockRule.EpilogueCompleted, RequiredChapterIndex = 11,
                    Lines = new List<CrewDialogueLine>
                    {
                        new CrewDialogueLine("Dante Ferros", "Eu já disse que o banco de solda NÃO é canteiro de orquídea!"),
                        new CrewDialogueLine("Rhea Voss", "Deixa ela, Dante. Sua oficina nunca cheirou tão bem.", "café sem senha"),
                        new CrewDialogueLine("Selene Vaelor", "Kieran, nós dois vimos sua mão entrar na fenda e roubar o bispo do Lucien!"),
                        new CrewDialogueLine("Kieran Ashvale", "Foi turbulência dimensional! A gravidade de ANU ainda tá se acomodando!"),
                        new CrewDialogueLine("Darian Locke", "Olha para baixo. Sem muros. Sem profecia. Sem coleira. Valeu cada arranhão?"),
                        new CrewDialogueLine("[Portador]", "Valeu cada passo. E o melhor... a gente nem começou a explorar de verdade.")
                    }
                }
            };
        }

        private static CrewBanterExchange B(string id, CrewBanterCategory cat, string title, string[] req, params CrewDialogueLine[] lines)
        {
            return new CrewBanterExchange
            {
                BanterId = id,
                Category = cat,
                Title = title,
                RequiredLegendaryIds = req ?? Array.Empty<string>(),
                Lines = new List<CrewDialogueLine>(lines)
            };
        }

        private static List<CrewBanterExchange> BuildBanters()
        {
            return new List<CrewBanterExchange>
            {
                // A) CombatStart (10)
                B("b_cs_01", CrewBanterCategory.CombatStart, "A Pedra de Amolar do Korr", new[] { "grao_arquiteto_lamina", "engenheiro_balistico", "mercenario_dimensional" },
                    new CrewDialogueLine("Valerius Korr", "Antes de começar... quem usou a minha pedra de amolar para abrir lata de ração ontem à noite?"),
                    new CrewDialogueLine("Dante Ferros", "Olha o tamanho daquela criatura ali, Korr! Foco na missão, né?"),
                    new CrewDialogueLine("Kieran Ashvale", "Também acho suspeito o engenheiro mudar de assunto tão rápido..."),
                    new CrewDialogueLine("Dante Ferros", "TU ME EMPRESTOU A LATA, SEU TRAÍRA!")),
                B("b_cs_02", CrewBanterCategory.CombatStart, "O Firewall da Cafeteira", new[] { "engenheiro_balistico", "quebradora_sistemas" },
                    new CrewDialogueLine("Dante Ferros", "Só para deixar registrado: eu tô lutando sem café por sua culpa, Rhea!"),
                    new CrewDialogueLine("Rhea Voss", "Aposto o jantar que você derruba menos que eu. Se perder, ouve jazz na oficina!"),
                    new CrewDialogueLine("Dante Ferros", "Ah, agora virou questão de honra — sai da frente!")),
                B("b_cs_03", CrewBanterCategory.CombatStart, "Quem Pulou o Café da Manhã", new[] { "paladina_solar", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Angelica Solis", "[Portador], você comeu alguma coisa antes da gente descer da nave?"),
                    new CrewDialogueLine("[Portador]", "Eu... tomei metade daquele chá do Korr."),
                    new CrewDialogueLine("Valerius Korr", "Chá de ferrugem segura até estômago de realeza."),
                    new CrewDialogueLine("Angelica Solis", "Na volta eu faço comida de verdade pros dois!")),
                B("b_cs_04", CrewBanterCategory.CombatStart, "A Previsão Furada do Tempo", new[] { "corsario_estelar", "inquisidor_psionico", "quebradora_sistemas" },
                    new CrewDialogueLine("Darian Locke", "Ei, Inquisidor! Não era você que disse 'tempo seco' hoje?"),
                    new CrewDialogueLine("Lucien Vey", "Eu disse baixa probabilidade de chuva, capitão. E também previ sua reclamação."),
                    new CrewDialogueLine("Rhea Voss", "Um a zero pro oráculo!")),
                B("b_cs_05", CrewBanterCategory.CombatStart, "Botas Sujas no Corredor", new[] { "engenheiro_balistico", "mercenario_dimensional", "hibrida_draconica" },
                    new CrewDialogueLine("Dante Ferros", "Kieran, se suas botas cheias de lama continuarem no meu banco de solda..."),
                    new CrewDialogueLine("Kieran Ashvale", "A Nyra disse que aquilo era adubo orgânico!"),
                    new CrewDialogueLine("Nyra Astria", "Eu disse isso sobre o musgo. A sua bota só tá fedendo mesmo.")),
                B("b_cs_06", CrewBanterCategory.CombatStart, "Briga de Irmãos na Hora H", new[] { "gemeos_anomalia" },
                    new CrewDialogueLine("Selene Vaelor", "Você deixou o corredor congelado de novo ontem, Noxian!"),
                    new CrewDialogueLine("Noxian Vaelor", "E você deixou a sala parecendo sol de meio-dia às duas da manhã!"),
                    new CrewDialogueLine("Selene & Noxian", "A gente consegue brigar e derrubar eles ao mesmo tempo!")),
                B("b_cs_07", CrewBanterCategory.CombatStart, "O Turno da Vigília das 4h", new[] { "quebradora_sistemas", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Rhea Voss", "Valeu por trocar de turno às quatro da manhã, Korr."),
                    new CrewDialogueLine("Valerius Korr", "Você tava dormindo de olho aberto em cima do radar. Fiz pra não bater num asteroide.")),
                B("b_cs_08", CrewBanterCategory.CombatStart, "A Chave 14 Sumiu de Novo", new[] { "engenheiro_balistico", "mercenario_dimensional" },
                    new CrewDialogueLine("Dante Ferros", "Cadê minha chave catorze?!"),
                    new CrewDialogueLine("Kieran Ashvale", "Pega! Tava frouxa no teu cinto desde o pouso. De nada!"),
                    new CrewDialogueLine("Dante Ferros", "...Ah. Valeu. E para de mexer no meu cinto!")),
                B("b_cs_09", CrewBanterCategory.CombatStart, "Brotou Flor na Cabine", new[] { "corsario_estelar", "hibrida_draconica" },
                    new CrewDialogueLine("Darian Locke", "Nyra, nasceu uma florzinha azul dentro do meu tricorne reserva!"),
                    new CrewDialogueLine("Nyra Astria", "Ela gostou do cheiro de sal estelar. Traz sorte em tempestade.")),
                B("b_cs_10", CrewBanterCategory.CombatStart, "Aço e Silêncio", new[] { "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Valerius Korr", "Ombros soltos, luminoso. Ontem no treino você levantou o cotovelo de novo."),
                    new CrewDialogueLine("[Portador]", "Você repara até na minha respiração, né?"),
                    new CrewDialogueLine("Valerius Korr", "Alguém tem que garantir que você volte inteiro pro jantar.")),

                // B) BrutalHorde (7)
                B("b_bh_01", CrewBanterCategory.BrutalHorde, "Aposta Suspensa Pela Horda", new[] { "engenheiro_balistico", "quebradora_sistemas", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Dante Ferros", "Tem uns dez vindo de uma vez! Pausa a aposta do café!"),
                    new CrewDialogueLine("Rhea Voss", "Dobra a aposta — quem sobreviver paga pizza espacial!"),
                    new CrewDialogueLine("Valerius Korr", "Finalmente um aquecimento honesto.")),
                B("b_bh_02", CrewBanterCategory.BrutalHorde, "Ainda Me Deve a Louça", new[] { "mercenario_dimensional", "engenheiro_balistico" },
                    new CrewDialogueLine("Kieran Ashvale", "Se você morrer agora, Dante, quem reclama da louça?"),
                    new CrewDialogueLine("Dante Ferros", "Nem usa uma horda como desculpa pra fugir da pia, ladrão!")),
                B("b_bh_03", CrewBanterCategory.BrutalHorde, "A Vida Sabe Morder de Volta", new[] { "hibrida_draconica", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Nyra Astria", "Eles acham que quem protege os fracos é presa fácil."),
                    new CrewDialogueLine("Valerius Korr", "Então vamos lembrar por que ninguém mexe com a nossa tripulação.")),
                B("b_bh_04", CrewBanterCategory.BrutalHorde, "Mar Bravio e Eclipse", new[] { "corsario_estelar", "gemeos_anomalia" },
                    new CrewDialogueLine("Darian Locke", "Isso sim é festa! Dez contra nós e o céu caindo!"),
                    new CrewDialogueLine("Noxian Vaelor", "Vamos equilibrar as chances antes que ele faça loucura.")),
                B("b_bh_05", CrewBanterCategory.BrutalHorde, "Sem Plano B, Só Coragem", new[] { "paladina_solar", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Angelica Solis", "Ninguém dá um passo pra trás!"),
                    new CrewDialogueLine("Valerius Korr", "Então vamos abrir caminho no ferro.")),
                B("b_bh_06", CrewBanterCategory.BrutalHorde, "Ponto Cego no Enxame", new[] { "inquisidor_psionico", "mercenario_dimensional", "quebradora_sistemas" },
                    new CrewDialogueLine("Lucien Vey", "Deixaram o flanco esquerdo cego."),
                    new CrewDialogueLine("Kieran Ashvale", "Adoro entrar onde não fui convidado."),
                    new CrewDialogueLine("Rhea Voss", "Eu derrubo a defesa antes do teu primeiro corte!")),
                B("b_bh_07", CrewBanterCategory.BrutalHorde, "Juramento de Compaixão", Array.Empty<string>(),
                    new CrewDialogueLine("[Portador]", "Podem vir todos de uma vez! Se fazer o certo custa sangue, a gente paga aqui — ninguém fica pra trás hoje!")),

                // C) PotionUse (7)
                B("b_pt_01", CrewBanterCategory.PotionUse, "Gosto de Sopa de Bateria", new[] { "engenheiro_balistico", "hibrida_draconica" },
                    new CrewDialogueLine("Dante Ferros", "ARGH! Tem gosto de cabo desencapado com hortelã!"),
                    new CrewDialogueLine("Nyra Astria", "Reclama menos e olha pros seus músculos. Na próxima bota açúcar.")),
                B("b_pt_02", CrewBanterCategory.PotionUse, "Esperou Quase Cair?!", new[] { "paladina_solar", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Angelica Solis", "Você sempre espera levar três pancadas pra lembrar da mochila médica?!"),
                    new CrewDialogueLine("Valerius Korr", "Momento certo é ANTES de cair no chão, luminoso.")),
                B("b_pt_03", CrewBanterCategory.PotionUse, "Isso Brilha no Escuro!", new[] { "mercenario_dimensional", "quebradora_sistemas" },
                    new CrewDialogueLine("Kieran Ashvale", "Esse negócio tava brilhando roxo no escuro. É seguro mesmo?"),
                    new CrewDialogueLine("Rhea Voss", "Ou te dá reflexo quântico ou teu cabelo acende igual neon!")),
                B("b_pt_04", CrewBanterCategory.PotionUse, "O Gole do Corsário", new[] { "corsario_estelar", "inquisidor_psionico" },
                    new CrewDialogueLine("Darian Locke", "Desce rasgando igual rum de contrabando!"),
                    new CrewDialogueLine("Lucien Vey", "Não precisa fazer brinde toda vez que bebe um remédio, capitão.")),
                B("b_pt_05", CrewBanterCategory.PotionUse, "Quente vs Gelado", new[] { "gemeos_anomalia" },
                    new CrewDialogueLine("Selene Vaelor", "O soro tá quentinho... que sensação boa!"),
                    new CrewDialogueLine("Noxian Vaelor", "Eu preferia gelado. Mas se te mantém de pé, aceito.")),
                B("b_pt_06", CrewBanterCategory.PotionUse, "Sem Desperdiçar Frasco", new[] { "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Valerius Korr", "Guerreiro orgulhoso que recusa poção vira estátua no cemitério.")),
                B("b_pt_07", CrewBanterCategory.PotionUse, "Pulso de Éter", Array.Empty<string>(),
                    new CrewDialogueLine("[Portador]", "O Éter corre limpo de novo! Agora é nossa vez.")),

                // D) CriticalHit (6)
                B("b_cr_01", CrewBanterCategory.CriticalHit, "Paga o Jantar, Engenheiro!", new[] { "quebradora_sistemas", "engenheiro_balistico" },
                    new CrewDialogueLine("Rhea Voss", "VIU ESSE IMPACTO, DANTE?! Separa a carteira pro jantar!"),
                    new CrewDialogueLine("Dante Ferros", "Aquele já tava tonto do meu tiro — conta metade!")),
                B("b_cr_02", CrewBanterCategory.CriticalHit, "Anotou Essa, Korr?", new[] { "grao_arquiteto_lamina" },
                    new CrewDialogueLine("[Portador]", "E aí, Korr — o cotovelo ficou no lugar certo dessa vez?"),
                    new CrewDialogueLine("Valerius Korr", "Limpo e sem barulho desnecessário. Agora sim.")),
                B("b_cr_03", CrewBanterCategory.CriticalHit, "Arrancou Até a Pintura", new[] { "mercenario_dimensional", "corsario_estelar" },
                    new CrewDialogueLine("Kieran Ashvale", "Essa pancada deu dó até em mim!"),
                    new CrewDialogueLine("Darian Locke", "Manda mais uma que ainda tá de pé!")),
                B("b_cr_04", CrewBanterCategory.CriticalHit, "Previsto... Quase", new[] { "gemeos_anomalia", "inquisidor_psionico" },
                    new CrewDialogueLine("Selene Vaelor", "Lucien! Você previu um golpe daquele tamanho?!"),
                    new CrewDialogueLine("Lucien Vey", "...Superou minhas estimativas em trinta por cento.")),
                B("b_cr_05", CrewBanterCategory.CriticalHit, "Chama Solar Sem Freio", new[] { "paladina_solar", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Angelica Solis", "Aprendeu onde é que dói agora, né?!"),
                    new CrewDialogueLine("Valerius Korr", "Se batesse assim no treino eu tinha perdido duas espadas.")),
                B("b_cr_06", CrewBanterCategory.CriticalHit, "A Flor Bate Mais Forte", new[] { "hibrida_draconica", "engenheiro_balistico" },
                    new CrewDialogueLine("Nyra Astria", "Não precisa de pólvora pra rachar uma rocha."),
                    new CrewDialogueLine("Dante Ferros", "Nunca mais xingo uma orquídea!")),

                // E) LowHp (4)
                B("b_lh_01", CrewBanterCategory.LowHp, "Sai Daí, Cabeça-Dura!", new[] { "grao_arquiteto_lamina", "paladina_solar" },
                    new CrewDialogueLine("Valerius Korr", "Recua dois passos agora!"),
                    new CrewDialogueLine("Angelica Solis", "Eu seguro a frente — bebe um soro AGORA, cabeça-dura!")),
                B("b_lh_02", CrewBanterCategory.LowHp, "Não Suja Minha Nave!", new[] { "engenheiro_balistico", "quebradora_sistemas" },
                    new CrewDialogueLine("Dante Ferros", "Se você cair agora eu coloco senha na sua cama! Fica de pé!"),
                    new CrewDialogueLine("Rhea Voss", "Cobertura na esquerda — a cura já tá chegando!")),
                B("b_lh_03", CrewBanterCategory.LowHp, "Segura Que Eu Te Puxo", new[] { "mercenario_dimensional", "hibrida_draconica" },
                    new CrewDialogueLine("Kieran Ashvale", "Se precisar rasgo uma fenda e te tiro daí em meio segundo!"),
                    new CrewDialogueLine("Nyra Astria", "Respira devagar... não vamos perder ninguém hoje.")),
                B("b_lh_04", CrewBanterCategory.LowHp, "Sem Fazer Graça Agora", new[] { "inquisidor_psionico", "corsario_estelar" },
                    new CrewDialogueLine("Lucien Vey", "Chega de acrobacia, Darian — seu flanco tá aberto!"),
                    new CrewDialogueLine("Darian Locke", "Só um arranhão, doutor... aceito uma poção!")),

                // F) Victory (7)
                B("b_vc_01", CrewBanterCategory.Victory, "Quem Vai Lavar a Louça Hoje?", new[] { "engenheiro_balistico", "mercenario_dimensional", "quebradora_sistemas" },
                    new CrewDialogueLine("Dante Ferros", "Sobrevivemos! Agora voltando ao assunto sério: hoje é a vez do Kieran na pia!"),
                    new CrewDialogueLine("Rhea Voss", "Travei a porta do porão por Wi-Fi. Vai lavar prato!")),
                B("b_vc_02", CrewBanterCategory.Victory, "O Bispo Que Sumiu Ontem", new[] { "inquisidor_psionico", "mercenario_dimensional", "gemeos_anomalia" },
                    new CrewDialogueLine("Lucien Vey", "Aliás, Kieran... meu bispo preto apareceu no seu bolso."),
                    new CrewDialogueLine("Selene Vaelor", "Deixa ele ficar de lembrança!")),
                B("b_vc_03", CrewBanterCategory.Victory, "A Sopa no Fogão!", new[] { "hibrida_draconica", "corsario_estelar", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Nyra Astria", "Quem ficou de desligar o caldo de raízes?"),
                    new CrewDialogueLine("Valerius Korr", "Se a minha panela queimou, comem ração fria até ANU.")),
                B("b_vc_04", CrewBanterCategory.Victory, "O Rasgo no Casaco Novo", new[] { "mercenario_dimensional", "gemeos_anomalia" },
                    new CrewDialogueLine("Kieran Ashvale", "Aquele bicho rasgou meu casaco bom!"),
                    new CrewDialogueLine("Noxian Vaelor", "Você só tem um casaco, Kieran."),
                    new CrewDialogueLine("Selene Vaelor", "Deixa comigo, eu costuro com fio lunar.")),
                B("b_vc_05", CrewBanterCategory.Victory, "Ninguém Vai Falar do Tombo?", new[] { "quebradora_sistemas", "engenheiro_balistico" },
                    new CrewDialogueLine("Rhea Voss", "Ninguém comenta que o Engenheiro tropeçou numa pedra no meio do tiro?"),
                    new CrewDialogueLine("Dante Ferros", "Foi rolamento tático de recuo!")),
                B("b_vc_06", CrewBanterCategory.Victory, "Sobrevivemos ao Chá e à Luta", new[] { "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Valerius Korr", "Limpo. Você tá aprendendo a escutar a luta antes de bater."),
                    new CrewDialogueLine("[Portador]", "Mereço um chá menos amargo hoje?"),
                    new CrewDialogueLine("Valerius Korr", "Não exagera, luminoso.")),
                B("b_vc_07", CrewBanterCategory.Victory, "Brinde Pendente no Convés", new[] { "corsario_estelar", "paladina_solar", "engenheiro_balistico" },
                    new CrewDialogueLine("Darian Locke", "Mais uma vitória sem deixar ninguém pra trás! Música no convés!"),
                    new CrewDialogueLine("Angelica Solis", "Só não pede pra Rhea escolher a música, senão o Dante infarta.")),

                // G) Exploration (6)
                B("b_ex_01", CrewBanterCategory.Exploration, "Quem Ronca Mais Alto?", new[] { "quebradora_sistemas", "engenheiro_balistico", "grao_arquiteto_lamina" },
                    new CrewDialogueLine("Rhea Voss", "Dante, ontem você roncou tão alto que o sensor achou um encouraçado."),
                    new CrewDialogueLine("Valerius Korr", "Eu medito de olhos fechados. Quem ronca feito motor é você, engenheiro.")),
                B("b_ex_02", CrewBanterCategory.Exploration, "A Fazenda Vai Virar Selva", new[] { "hibrida_draconica", "engenheiro_balistico" },
                    new CrewDialogueLine("Dante Ferros", "Da última vez nasceu uma trepadeira dentro da minha caixa de ferramentas!"),
                    new CrewDialogueLine("[Portador]", "A estufa é sua, Nyra, e a oficina fica livre de musgo — menos no filtro de ar.")),
                B("b_ex_03", CrewBanterCategory.Exploration, "Cheiro de Terra Molhada", new[] { "paladina_solar" },
                    new CrewDialogueLine("Angelica Solis", "O que eu mais sentia falta nos dias de guerra? Cheiro de terra recém-regada e ninguém gritando ordem no rádio.")),
                B("b_ex_04", CrewBanterCategory.Exploration, "Aposta Sobre o Pet", new[] { "mercenario_dimensional", "corsario_estelar", "gemeos_anomalia" },
                    new CrewDialogueLine("Kieran Ashvale", "Esse bichinho gosta mais do [Portador]."),
                    new CrewDialogueLine("Darian Locke", "Você deu engrenagem pra ele ontem; eu dei carne seca!")),
                B("b_ex_05", CrewBanterCategory.Exploration, "A Xícara Lascada do Refeitório", new[] { "gemeos_anomalia", "inquisidor_psionico" },
                    new CrewDialogueLine("Noxian Vaelor", "Alguém lascou a borda da única xícara preta."),
                    new CrewDialogueLine("Selene Vaelor", "A gravidade deu um tranco quando o Dante acelerou."),
                    new CrewDialogueLine("Lucien Vey", "A nave estava estacionada há duas horas, Selene.")),
                B("b_ex_06", CrewBanterCategory.Exploration, "Pausa Pra Olhar o Céu", new[] { "grao_arquiteto_lamina", "hibrida_draconica" },
                    new CrewDialogueLine("Nyra Astria", "A pressa faz a gente pisar na única flor que podia curar a nossa ferida, Korr. Olha pro céu por cinco segundos."),
                    new CrewDialogueLine("[Portador]", "Cinco segundos de paz no meio do universo... nada mal."))
            };
        }
    }
}
