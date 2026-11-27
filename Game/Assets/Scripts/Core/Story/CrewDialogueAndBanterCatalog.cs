using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    public enum CrewSceneCategory
    {
        ChapterStoryScene = 0,
        ShipDeckBondScene = 1,
        ConsequenceReaction = 2
    }

    public enum LiveBanterTrigger
    {
        CombatStart = 0,
        BrutalHordeStart = 1,
        AllyHealedOrPotion = 2,
        CriticalOrBigHit = 3,
        LowHpWarning = 4,
        AfterBattleVictory = 5,
        ExplorationIdle = 6
    }

    public sealed class DialogueTurn
    {
        public string Speaker;
        public string Mood; // ex: "irônico", "calmo", "rindo", "sério", "baixo", "provocando"
        public string Text;

        public DialogueTurn(string speaker, string mood, string text)
        {
            Speaker = speaker;
            Mood = mood;
            Text = text;
        }
    }

    public sealed class CrewDialogueScene
    {
        public string SceneId;
        public string Title;
        public CrewSceneCategory Category;
        public int UnlockAtChapterIndex; // 0 = Prólogo, 1 = Cap. I ... 11 = Epílogo
        public string LocationLabel;
        public string[] Participants;
        public string RequiredLegendaryId; // opcional
        public bool RequiresSavedAnchor;
        public bool RequiresFallenAnchor;
        public List<DialogueTurn> Turns = new List<DialogueTurn>();
    }

    public sealed class LiveCrewBanterExchange
    {
        public string BanterId;
        public string TopicTag; // ex: "Briga da Pedra de Amolar", "Cafeteira Hackeada", "Louça do Refeitório"
        public LiveBanterTrigger Trigger;
        public string[] RequiredLegendaryIds; // todos os listados precisam estar recrutados (null/vazio = disponível sempre)
        public List<DialogueTurn> Lines = new List<DialogueTurn>();
    }

    /// <summary>
    /// Catálogo vivo de Diálogos Naturais, Cenas de Convívio no Convés da Nave-Mãe, Reações ao Memorial/Vidas Salvas
    /// e Banter Dinâmico em Combate/Exploração — trazendo o jogador para dentro da tripulação de forma fluida e humana.
    /// </summary>
    public static class CrewDialogueAndBanterCatalog
    {
        private static readonly List<CrewDialogueScene> _scenes = new List<CrewDialogueScene>();
        private static readonly List<LiveCrewBanterExchange> _banters = new List<LiveCrewBanterExchange>();

        static CrewDialogueAndBanterCatalog()
        {
            RegisterShipAndStoryScenes();
            RegisterLiveBanters();
        }

        public static IReadOnlyList<CrewDialogueScene> AllScenes => _scenes;
        public static IReadOnlyList<LiveCrewBanterExchange> AllBanters => _banters;

        public static CrewDialogueScene GetScene(string sceneId)
        {
            if (string.IsNullOrEmpty(sceneId)) return null;
            return _scenes.Find(s => string.Equals(s.SceneId, sceneId, StringComparison.OrdinalIgnoreCase));
        }

        public static List<CrewDialogueScene> GetAvailableScenes(MainStoryChroniclesState state)
        {
            var result = new List<CrewDialogueScene>();
            if (state == null) return result;

            foreach (var scene in _scenes)
            {
                if (state.CurrentChapterIndex < scene.UnlockAtChapterIndex && !state.ChroniclesCompleted)
                    continue;
                if (!string.IsNullOrEmpty(scene.RequiredLegendaryId) &&
                    !state.RecruitedLegendaryIds.Contains(scene.RequiredLegendaryId))
                    continue;
                if (scene.RequiresSavedAnchor && state.SavedAnchorNpcs.Count == 0)
                    continue;
                if (scene.RequiresFallenAnchor && state.FallenAnchorMemorial.Count == 0)
                    continue;
                result.Add(scene);
            }
            return result;
        }

        public static LiveCrewBanterExchange PickBanter(
            LiveBanterTrigger trigger,
            MainStoryChroniclesState state,
            Random rng,
            string avoidBanterId = null)
        {
            var candidates = new List<LiveCrewBanterExchange>();
            foreach (var b in _banters)
            {
                if (b.Trigger != trigger) continue;
                if (b.RequiredLegendaryIds != null && b.RequiredLegendaryIds.Length > 0)
                {
                    if (state == null) continue;
                    bool allPresent = true;
                    for (int i = 0; i < b.RequiredLegendaryIds.Length; i++)
                    {
                        if (!state.RecruitedLegendaryIds.Contains(b.RequiredLegendaryIds[i]))
                        {
                            allPresent = false;
                            break;
                        }
                    }
                    if (!allPresent) continue;
                }
                candidates.Add(b);
            }
            if (candidates.Count == 0) return null;
            if (candidates.Count > 1 && !string.IsNullOrEmpty(avoidBanterId))
                candidates.RemoveAll(c => string.Equals(c.BanterId, avoidBanterId, StringComparison.OrdinalIgnoreCase));
            int idx = rng != null ? rng.Next(candidates.Count) : 0;
            return candidates[idx];
        }

        private static LiveCrewBanterExchange B(string id, string topic, LiveBanterTrigger trigger, string[] reqLegendaries, params DialogueTurn[] lines)
        {
            return new LiveCrewBanterExchange
            {
                BanterId = id,
                TopicTag = topic,
                Trigger = trigger,
                RequiredLegendaryIds = reqLegendaries,
                Lines = new List<DialogueTurn>(lines)
            };
        }

        private static DialogueTurn T(string speaker, string mood, string text) => new DialogueTurn(speaker, mood, text);

        private static void RegisterShipAndStoryScenes()
        {
            // 1. Prólogo — Últimos minutos com o Rei & Aprendiz Toren
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_00_casulo_e_toren",
                Title = "O Peso da Espada Antes da Queda",
                Category = CrewSceneCategory.ChapterStoryScene,
                UnlockAtChapterIndex = 0,
                LocationLabel = "Hangar Real de ANU (Colapso)",
                Participants = new[] { "[Portador]", "Primeiro Ancião", "Aprendiz Toren" },
                Turns = new List<DialogueTurn>
                {
                    T("Aprendiz Toren", "ofegante, limpando graxa do rosto", "Príncipe! As células auxiliares finalmente acenderam — só não prometo que o aquecedor funcione depois do salto!"),
                    T("[Portador]", "segurando a Espada do Destino com as mãos tensas", "Toren, você não precisa ficar aqui embaixo. Sobe na cápsula agora!"),
                    T("Aprendiz Toren", "sorrindo torto mesmo com o teto tremendo", "Se eu soltar essa trava manual antes da descompressão, a cápsula bate na comporta. Relaxa... eu conheço cada parafuso desse corredor."),
                    T("Primeiro Ancião", "pousando a mão firme no ombro de [Portador]", "Olhe nos olhos dele. Guarde esse rosto. É fácil amar um império quando ele brilha nos vitrais; difícil é amar as pessoas de carne que seguram as vigas quando tudo cai."),
                    T("[Portador]", "voz embargada", "Pai... venha comigo. A gente dá um jeito!"),
                    T("Primeiro Ancião", "sorriso sereno", "Você cresceu dentro de um casulo de ouro. O casulo acabou de quebrar. Se quiser honrar ANU, não tente colar os cacos — aprenda a voar primeiro.")
                }
            });

            // 2. Cap. I — Valerius Korr & [Portador] (Chá amargo em Khar-Dûn)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_01_cha_amargo_korr",
                Title = "O Chá de Ferrugem e o 'Luminoso'",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 1,
                RequiredLegendaryId = "grao_arquiteto_lamina",
                LocationLabel = "Acampamento da Cratera — Khar-Dûn",
                Participants = new[] { "Valerius Korr", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Valerius Korr", "estendendo uma caneca de metal amassada", "Bebe. Se não beber, a poeira ferrosa fecha sua garganta até o amanhecer."),
                    T("[Portador]", "cheirando a caneca e fazendo careta", "Isso tem cheiro de bateria queimada com raiz seca."),
                    T("Valerius Korr", "canto da boca subindo quase num sorriso", "E gosto pior ainda. Bem-vindo a Khar-Dûn, luminoso."),
                    T("[Portador]", "dando um gole e tossindo", "Por que você insiste em me chamar de 'luminoso'? Tenho nome."),
                    T("Valerius Korr", "olhando para a fogueira baixa", "Porque você ainda anda como se o chão te devesse desculpas por estar sujo. Quando aprender a cair sem olhar para trás procurando um servo... eu passo a usar seu nome."),
                    T("[Portador]", "segurando a caneca com mais firmeza", "Justo. E quando você aprender que nem todo mundo que veio do céu é seu inimigo... eu paro de dormir com a mão no punho da espada."),
                    T("Valerius Korr", "soltando uma risada curta e seca", "Hah. Não pare, não. Dormir armado é a primeira coisa inteligente que você fez desde que caiu aqui.")
                }
            });

            // 3. Cap. II — Angelica Solis, Valerius Korr & [Portador] (Fogueira de Vael-Mora)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_02_fogueira_vael_mora",
                Title = "Duas Lâminas sob a Chuva de Vidro",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 2,
                RequiredLegendaryId = "paladina_solar",
                LocationLabel = "Margem Espelhada — Vael-Mora",
                Participants = new[] { "Angelica Solis", "Valerius Korr", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Angelica Solis", "tirando as luvas douradas e aquecendo as mãos", "Então deixa eu ver se entendi: você caiu do céu num planeta de ferro, quase perdeu a cabeça para esse armário ambulante de grafite e agora vocês são melhores amigos?"),
                    T("Valerius Korr", "afiando a lâmina sem levantar os olhos", "Não somos amigos. Temos um inimigo em comum e uma nave que mal segura pressão."),
                    T("[Portador]", "rindo baixo pela primeira vez em semanas", "Ele só diz isso porque me deu chá de ferrugem e eu sobrevivi."),
                    T("Angelica Solis", "rindo alto, leve", "Ah! Então você já passou no rito de iniciação de Khar-Dûn! Olha, Korr... obrigada por não deixar ele morrer sozinho lá fora."),
                    T("Valerius Korr", "pausando a pedra de amolar por meio segundo", "Ele se virou melhor do que eu esperava. Só fala demais quando está nervoso."),
                    T("Angelica Solis", "olhar ficando mais profundo, tocando uma gota de orvalho ácido", "Sabe... quando você falou em voltar no tempo para apagar a queda de ANU, meu peito doeu. Porque eu também quis isso toda noite por três meses."),
                    T("[Portador]", "em voz baixa", "E o que te fez parar de querer?"),
                    T("Angelica Solis", "sorriso calmo e forte", "Perceber que congelar uma flor para ela nunca murchar não salva a flor — só fabrica uma estátua triste. A gente não vai salvar o ontem. A gente vai salvar quem ainda está respirando hoje.")
                }
            });

            // 4. Cap. III — Dante Ferros & Valerius Korr (Manutenção na Nave)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_03_palito_de_cobre",
                Title = "O Engenheiro e o Armário de Grafite",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 3,
                RequiredLegendaryId = "engenheiro_balistico",
                LocationLabel = "Oficina da Nave-Mãe — Órbita de Ferrum-IX",
                Participants = new[] { "Dante Ferros", "Valerius Korr", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Dante Ferros", "deitado debaixo do reator, mastigando um palito de cobre", "Quem foi o gênio que tentou soldar o condutor de dobra com fita térmica e esperança?"),
                    T("Valerius Korr", "braços cruzados na porta", "Segurou dois saltos e uma entrada atmosférica."),
                    T("Dante Ferros", "saindo de baixo do painel cheio de fuligem", "Segurou porque o universo estava ocupado rindo de vocês! Se eu não troco essa válvula hoje, a gente ia virar fogos de artifício antes do almoço."),
                    T("[Portador]", "encostado na parede, segurando o riso", "Dante, você reclama da nave há quatro horas, mas está polindo o casco como se fosse seu filho."),
                    T("Dante Ferros", "apontando a chave inglesa", "Respeita! Casco bem cuidado é respeito por quem está lá dentro. Em Ferrum-IX aprendi cedo: quando alguém lá em cima economiza num parafuso, quem morre é o coitado que está embaixo."),
                    T("Valerius Korr", "assentindo devagar", "Você fala demais, engenheiro. Mas pensa direito."),
                    T("Dante Ferros", "abrindo um sorriso largo", "Ei, [Portador]! Anota no diário de bordo: o Grão-Arquiteto acabou de fazer um elogio! Alguém checa se a gravidade inverteu!")
                }
            });

            // 5. Cap. IV — Rhea Voss & Dante Ferros (O Mistério do Café Hackeado)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_04_cafe_hackeado",
                Title = "Quem Hackeou o Termostato e o Café?",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 4,
                RequiredLegendaryId = "quebradora_sistemas",
                LocationLabel = "Ponte de Comando — Rumo a Miragem de Vidro",
                Participants = new[] { "Rhea Voss", "Dante Ferros", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Dante Ferros", "entrando furioso na ponte com uma xícara piscando em neon", "RHEA! Por que a cafeteira da nave está tocando jazz em lá menor e pedindo senha biométrica?!"),
                    T("Rhea Voss", "girando na cadeira do navegador com os pés no console", "Porque você estava tomando café queimado às três da manhã de novo, Dante. Eu só adicionei um pequeno firewall pela sua saúde cardiovascular."),
                    T("Dante Ferros", "incrédulo", "Você colocou um firewall na minha cafeteira?! Eu construí esse circuito com as minhas mãos!"),
                    T("Rhea Voss", "rindo leve", "E eu melhorei ele em onze segundos. Relaxa — se você dormir seis horas seguidas, ela libera expresso duplo."),
                    T("[Portador]", "olhando para os dois com afeto", "Vocês dois percebem que essa é a primeira vez que a nave parece uma casa de verdade e não um abrigo de guerra?"),
                    T("Rhea Voss", "ficando subitamente quieta, o sorriso suavizando", "...Em Nó-Zero, eu vivi dez anos rodeada de milhares de pessoas que repetiam exatamente as mesmas frases a cada onze minutos. Ninguém discutia. Ninguém errava. Era um silêncio disfarçado de barulho."),
                    T("Dante Ferros", "abaixando a xícara, voz muito mais gentil", "...Tá bom. Pode deixar o jazz na cafeteira. Mas se tocar samba quando eu estiver calibrando o canhão, eu desconecto teu visor.")
                }
            });

            // 6. Cap. V — Lucien Vey & Rhea Voss (Passado vs Futuro)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_05_passado_vs_futuro",
                Title = "O Cirurgião e a Quebradora",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 5,
                RequiredLegendaryId = "inquisidor_psionico",
                LocationLabel = "Observatório da Nave-Mãe",
                Participants = new[] { "Lucien Vey", "Rhea Voss", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Rhea Voss", "observando o astrolábio violeta girar atrás da nuca de Lucien", "Fala a verdade, Inquisidor: você já leu o que eu vou dizer daqui a dez segundos?"),
                    T("Lucien Vey", "sem tirar os olhos das estrelas", "Você vai me fazer uma pergunta sarcástica para disfarçar que ainda tem pesadelos com o som do metrônomo de Nó-Zero."),
                    T("Rhea Voss", "congelando por um segundo, depois soprando o ar", "Ok. Oficialmente assustador. Nota dez."),
                    T("Lucien Vey", "virando-se com um meio-sorriso calmo", "Não precisei ler o futuro para isso, Rhea. Só precisei prestar atenção no jeito que seu dedo bate no cinto sempre que o corredor fica silencioso."),
                    T("[Portador]", "sentando no degrau ao lado dos dois", "É curioso... Nó-Zero prendia as pessoas no ontem. Miragem de Vidro prendia no amanhã. E vocês dois fugiram das duas gaiolas opostas."),
                    T("Lucien Vey", "olhando para [Portador]", "E você ainda está aprendendo a viver no único lugar onde ninguém pode te algemar: este segundo exato."),
                    T("Rhea Voss", "cutucando o ombro de Lucien", "Só promete uma coisa: se um dia eu ficar filosófica assim antes do café, me joga pela comporta.")
                }
            });

            // 7. Cap. VI — Nyra Astria, Dante Ferros & Valerius Korr (A Orquídea no Motor)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_06_orquidea_no_motor",
                Title = "A Orquídea no Motor de Dobra",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 6,
                RequiredLegendaryId = "hibrida_draconica",
                LocationLabel = "Corredor de Engenharia — Nave-Mãe",
                Participants = new[] { "Nyra Astria", "Dante Ferros", "Valerius Korr" },
                Turns = new List<DialogueTurn>
                {
                    T("Dante Ferros", "apontando em pânico para o tubo de exaustão", "Nyra! Tem um jardim inteiro nascendo no meu resfriador secundário!"),
                    T("Nyra Astria", "ajoelhada, acariciando uma folha bioluminescente", "Não é um jardim, Dante. É musgo-esponja de Vyr. Ele está filtrando o ozônio tóxico que o seu reator vaza desde Ferrum-IX. Você está dormindo melhor há três dias e nem percebeu por quê."),
                    T("Dante Ferros", "piscando, olhando o medidor de ar no pulso", "...Espera. A qualidade do ar subiu trinta e quatro por cento?! Uma planta fez isso?!"),
                    T("Nyra Astria", "sorrindo serena", "Vocês constroem aço tão rígido que quando racham, explodem. A vida se dobra, limpa o veneno e floresce onde ninguém pediu licença."),
                    T("Valerius Korr", "parado no fundo do corredor, segurando um pequeno regador improvisado", "Não tire o musgo, engenheiro."),
                    T("Dante Ferros", "boquiaberto", "Korr?! Você estava... regando o motor?!"),
                    T("Valerius Korr", "virando de costas sem alterar o tom", "Estava testando a umidade do corredor. Fique quieto e volte ao trabalho.")
                }
            });

            // 8. Cap. VII — Kieran Ashvale, Valerius Korr & Nyra Astria (A Chave Inglesa)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_07_chave_desaparecida",
                Title = "O Ladrão que Ficou Para o Jantar",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 7,
                RequiredLegendaryId = "mercenario_dimensional",
                LocationLabel = "Refeitório da Nave-Mãe",
                Participants = new[] { "Kieran Ashvale", "Valerius Korr", "Nyra Astria", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Kieran Ashvale", "girando uma chave inglesa no dedo indicador", "Alguém perdeu isso? Estava dando sopa no bolso direito do engenheiro."),
                    T("Valerius Korr", "sem sequer olhar", "Devolva antes que eu prenda sua mão na mesa com uma adaga."),
                    T("Kieran Ashvale", "rindo e deslizando a chave de volta pelo ar num microportal", "Calma, grandão! Só estou mantendo os reflexos em dia. É estranho, sabe? Em quinze anos trabalhando nas fendas, nunca fiquei numa nave onde ninguém tranca o próprio quarto."),
                    T("Nyra Astria", "colocando uma tigela quente diante dele", "Você não rouba porque precisa, Kieran. Você rouba para testar se a gente vai te expulsar antes que você se acostume com a mesa."),
                    T("Kieran Ashvale", "o sorriso cínico vacila por dois segundos inteiros", "...Você sempre lê as pessoas assim ou cobra extra pela terapia, dracônica?"),
                    T("[Portador]", "sentando na frente dele", "Ninguém vai te expulsar, Kieran. Mas se sumir o meu Anel de novo, você lava a louça da tripulação por um mês."),
                    T("Kieran Ashvale", "pegando a colher, olhos mais suaves", "Fechado. Só não conta pro Dante que a sopa da Nyra é melhor que a ração militar dele.")
                }
            });

            // 9. Cap. VIII — Selene, Noxian Vaelor & Lucien Vey (Xadrez no Crepúsculo)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_08_xadrez_eclipse",
                Title = "Luz e Sombra na Mesma Mesa",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 8,
                RequiredLegendaryId = "gemeos_anomalia",
                LocationLabel = "Salão de Observação — Nave-Mãe",
                Participants = new[] { "Selene Vaelor", "Noxian Vaelor", "Lucien Vey", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Selene Vaelor", "movendo o cavalo branco sobre o tabuleiro", "Você joga com medo de perder a rainha, Lucien. Assim o tabuleiro inteiro fica congelado."),
                    T("Noxian Vaelor", "apoiando o queixo na mão", "Ele passou tempo demais em Miragem de Vidro. Ainda acha que se calcular vinte lances antes, ninguém se machuca."),
                    T("Lucien Vey", "sorrindo com genuíno divertimento", "E vocês dois continuam terminando as frases um do outro como se dividissem o mesmo pulmão. Não cansam nunca?"),
                    T("Selene Vaelor", "rindo clara", "Já tentamos ficar em salas separadas. Eu começo a brilhar quente demais e queimo as cortinas..."),
                    T("Noxian Vaelor", "completando seco", "...e eu começo a congelar o encanamento e deixo o Dante com mais cabelos brancos."),
                    T("[Portador]", "olhando a Espada do Destino agora com os 7 Fragmentos brilhando juntos", "Malakor achava que a sombra era um defeito que precisava ser arrancado. Olhar vocês dois juntos prova o contrário."),
                    T("Selene Vaelor", "serena", "Sombra sem luz é fome."),
                    T("Noxian Vaelor", "sereno", "Luz sem sombra é tirania. Agora você segura as duas na mesma mão, [Portador]. Não trema quando chegar a ANU.")
                }
            });

            // 10. Cap. IX — Darian Locke, Dante & Kieran (O Brinde no Mar de Névoa)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_09_brinde_tempestade",
                Title = "O Brinde Antes dos Relâmpagos",
                Category = CrewSceneCategory.ShipDeckBondScene,
                UnlockAtChapterIndex = 9,
                RequiredLegendaryId = "corsario_estelar",
                LocationLabel = "Proa da Maré-Sem-Mapa — Mar de Névoa Ômega",
                Participants = new[] { "Darian Locke", "Dante Ferros", "Kieran Ashvale", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Darian Locke", "erguendo um cantil de prata sob o vento azul-elétrico", "Atenção, tripulação de suicidas bem-intencionados! À nossa frente há um muro de relâmpagos do tamanho de luas e uma frota inteira querendo nossa cabeça!"),
                    T("Dante Ferros", "segurando o corrimão", "Por que você fala disso como se fosse um convite de casamento?!"),
                    T("Darian Locke", "gargalhando", "Porque ninguém que cruzou o Mar de Névoa Ômega saiu do outro lado sendo o mesmo! E porque é muito mais divertido morrer rindo do que viver pedindo permissão a um tirano!"),
                    T("Kieran Ashvale", "olhando para [Portador] com um sorriso torto", "A gente realmente foi juntando cada maluco da galáxia nessa nave, né?"),
                    T("[Portador]", "olhando cada rosto no convés", "Nove mundos diferentes. Nenhum de nós pertencia a lugar nenhum... e de repente, estamos todos aqui."),
                    T("Darian Locke", "tocando o Sextante Vivo", "Então ergam o copo! Ao vento que ninguém comprou — e ao céu aberto que vamos devolver a ANU!")
                }
            });

            // 11. Cap. X — A Última Noite Antes de ANU (Todos os 10 Heróis Juntos!)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_10_ultima_noite_dos_dez",
                Title = "A Mesa Cheia — A Última Noite Antes do Coração de ANU",
                Category = CrewSceneCategory.ChapterStoryScene,
                UnlockAtChapterIndex = 10,
                LocationLabel = "Convés Principal — Aproximação de ANU",
                Participants = new[] { "[Portador]", "Valerius Korr", "Dante Ferros", "Rhea Voss", "Lucien Vey", "Nyra Astria", "Kieran Ashvale", "Selene Vaelor", "Noxian Vaelor", "Darian Locke" },
                Turns = new List<DialogueTurn>
                {
                    T("Valerius Korr", "olhando pela janela panorâmica para os fragmentos dourados de ANU flutuando no espaço", "Aí está. A terra de onde você caiu, [Portador]."),
                    T("[Portador]", "percebendo o detalhe com emoção", "Você não me chamou de 'luminoso'."),
                    T("Valerius Korr", "voz baixa e firme", "Porque quem cruzou nove mundos sangrando por desconhecidos não precisa de apelido. Você já provou quem é."),
                    T("Dante Ferros", "limpando a garganta para disfarçar a emoção", "Ótimo, agora todo mundo vai chorar antes do chefe final? Eu calibrei o casco inteiro, ninguém vai riscar minha pintura amanhã!"),
                    T("Rhea Voss", "rindo com os olhos brilhando", "Se a gente sair vivo amanhã, Dante, eu desbloqueio a cafeteira para sempre. Palavra de hacker."),
                    T("Nyra Astria", "segurando uma pequena semente luminosa na palma", "Quando o Trono cair, eu vou plantar isso na rocha mais seca de ANU. Para ninguém esquecer que o que é vivo sempre volta."),
                    T("Lucien Vey", "sereno", "Não vejo nenhuma linha fixa para amanhã. Pela primeira vez na minha vida, não faço ideia de como termina... e nunca me senti tão livre."),
                    T("Kieran Ashvale", "apoiando a Buster Dimensional no ombro", "Se alguém cair no meio da luta, eu puxo pela fenda. E não vou cobrar um centavo."),
                    T("Selene & Noxian Vaelor", "em harmonia serena", "Passado, Presente e Futuro... nenhum deles pertence a Malakor. Pertencem a quem ousa sentir."),
                    T("Darian Locke", "abrindo o mapa estelar em branco", "Prontos para quebrar o último casulo da galáxia?"),
                    T("[Portador]", "erguendo a Espada do Destino com os 7 Fragmentos acesos", "Pelo que perdemos. Por quem salvamos. Vamos acabar com a noite sem apagar as estrelas.")
                }
            });

            // 12A. Reação Viva de Consequência — Quando Você Salvou Personagens-Âncora na Horda Brutal!
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_reacao_vidas_salvas",
                Title = "Cicatrizes que Valeram a Pena (Vidas Salvas)",
                Category = CrewSceneCategory.ConsequenceReaction,
                UnlockAtChapterIndex = 1,
                RequiresSavedAnchor = true,
                LocationLabel = "Enfermaria da Nave-Mãe",
                Participants = new[] { "Valerius Korr", "[Portador]", "Dante Ferros" },
                Turns = new List<DialogueTurn>
                {
                    T("Valerius Korr", "enfaixando um corte fundo no antebraço", "Foi loucura segurar aquela horda inteira. Três vezes mais inimigos só para tirar civis do meio do fogo."),
                    T("[Portador]", "respirando fundo, limpando o suor", "Você teria feito diferente?"),
                    T("Valerius Korr", "olhando para a tela onde chegou uma mensagem de agradecimento dos sobreviventes", "...Não. Mas não vou te dar o gosto de admitir duas vezes. Quando alguém sangra para proteger quem não pode pagar de volta, o aço fica mais leve."),
                    T("Dante Ferros", "entrando com bandagens extras", "Pelo menos da próxima vez toma uma Poção de Aegis antes de virar escudo humano, tá bom?")
                }
            });

            // 12B. Reação Viva de Consequência — O Silêncio Pesado Quando Alguém Foi Para o Memorial!
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_reacao_memorial_cicatriz",
                Title = "O Silêncio Diante da Pedra (Memorial de ANU)",
                Category = CrewSceneCategory.ConsequenceReaction,
                UnlockAtChapterIndex = 1,
                RequiresFallenAnchor = true,
                LocationLabel = "Corredor Silencioso — Placa do Memorial na Nave",
                Participants = new[] { "[Portador]", "Valerius Korr", "Lucien Vey" },
                Turns = new List<DialogueTurn>
                {
                    T("[Portador]", "olhando o nome recém-gravado no registro do Memorial", "Eu achei que precisava ser rápido... que a missão maior valia o atalho."),
                    T("Valerius Korr", "voz grave, sem acusação vazia, mas sem mentira", "Na guerra, ninguém te prende por escolher o atalho. Esse é o problema. O universo te deixa vencer mais rápido — e te obriga a carregar o silêncio de quem ficou para trás."),
                    T("Lucien Vey", "aproximando-se em silêncio", "Não apague o nome deles da sua memória para dormir melhor. A culpa só vira prisão quando te paralisa; quando te acorda, ela vira o juramento de não deixar o próximo morrer sozinho.")
                }
            });

            // 14. Epílogo — Manhã no Porto Livre (Todos os 10 Heróis em Paz)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = "conv_11_manha_porto_livre",
                Title = "Manhã no Porto Livre (Epílogo)",
                Category = CrewSceneCategory.ChapterStoryScene,
                UnlockAtChapterIndex = 11,
                LocationLabel = "Praça Aberta do Porto Livre de ANU",
                Participants = new[] { "Dante Ferros", "Rhea Voss", "Selene Vaelor", "Kieran Ashvale", "Noxian Vaelor", "Darian Locke", "[Portador]" },
                Turns = new List<DialogueTurn>
                {
                    T("Dante Ferros", "correndo atrás de Nyra com um regador", "Eu já disse que o banco de solda NÃO é canteiro de orquídea!"),
                    T("Rhea Voss", "encostada no muro, bebendo café sem senha", "Deixa ela, Dante. Sua oficina nunca cheirou tão bem."),
                    T("Selene Vaelor", "rindo enquanto aponta para o tabuleiro", "Kieran, nós dois vimos sua mão entrar na fenda e roubar o bispo do Lucien!"),
                    T("Kieran Ashvale", "cara de inocente", "Foi turbulência dimensional! A gravidade de ANU ainda tá se acomodando!"),
                    T("Noxian Vaelor", "puxando o bispo de volta pelo ar com um estalar de dedos", "Tente de novo e eu jogo suas botas na lua de obsidiana."),
                    T("Darian Locke", "chegando ao lado de [Portador] no mirante", "Olha para baixo. Sem muros. Sem profecia. Sem coleira. Valeu cada arranhão?"),
                    T("[Portador]", "sorrindo enquanto uma borboleta de poeira estelar pousa na bainha da Espada", "Valeu cada passo. E o melhor... a gente nem começou a explorar de verdade.")
                }
            });

            // 15. Sala de Máquinas — Gratidão do Anão da Cidade do Koor (1ª Conversa na Nave após o resgate)
            _scenes.Add(new CrewDialogueScene
            {
                SceneId = KoorDwarfMerchantSystem.ShipGratitudeSceneId,
                Title = "Sem Juros na Sala de Máquinas (Gratidão do Anão)",
                Category = CrewSceneCategory.ConsequenceReaction,
                UnlockAtChapterIndex = 1,
                RequiresSavedAnchor = true,
                LocationLabel = "Sala de Máquinas da Nave-Mãe",
                Participants = new[] { "O Anão", "[Portador]" },
                Turns = KoorDwarfMerchantSystem.BuildShipEngineRoomGratitudeDialogue("[Portador]")
            });
        }

        private static void RegisterLiveBanters()
        {
            // =========================================================================
            // 1. INÍCIO DE COMBATE — Brigas & Causos do Convés Vazando Para a Luta! (10)
            // =========================================================================
            _banters.Add(B("b_start_pedra_amolar", "A Pedra de Amolar do Korr", LiveBanterTrigger.CombatStart,
                new[] { "grao_arquiteto_lamina", "engenheiro_balistico", "mercenario_dimensional" },
                T("Valerius Korr", "sacando a espada já irritado", "Antes de começar... quem usou a minha pedra de amolar para abrir lata de ração ontem à noite?"),
                T("Dante Ferros", "olhando pro teto", "Olha o tamanho daquela criatura ali, Korr! Foco na missão, né?"),
                T("Kieran Ashvale", "segurando o riso", "Pois é, grandão, também acho suspeito o engenheiro mudar de assunto tão rápido..."),
                T("Dante Ferros", "gritando", "TU ME EMPRESTOU A LATA, SEU TRAÍRA!")));

            _banters.Add(B("b_start_cafe_jazz", "O Firewall da Cafeteira", LiveBanterTrigger.CombatStart,
                new[] { "engenheiro_balistico", "quebradora_sistemas" },
                T("Dante Ferros", "recarregando o rifle", "Só para deixar registrado: eu tô lutando sem café por sua culpa, Rhea!"),
                T("Rhea Voss", "estalando os dedos", "Aposto o jantar que mesmo com sono você derruba menos que eu. E se perder, ouve jazz na oficina amanhã inteira!"),
                T("Dante Ferros", "sorrindo torto", "Ah, agora virou questão de honra — sai da frente!")));

            _banters.Add(B("b_start_cafe_da_manha", "Quem Pulou o Café da Manhã", LiveBanterTrigger.CombatStart,
                new[] { "paladina_solar", "grao_arquiteto_lamina" },
                T("Angelica Solis", "erguendo o escudo solar", "[Portador], fala a verdade — você comeu alguma coisa antes da gente descer da nave ou saiu correndo de novo?"),
                T("[Portador]", "sem graça", "Eu... tomei metade daquele chá do Korr."),
                T("Valerius Korr", "seco", "Então ele tá mais forte que a gente. Chá de ferrugem segura até estômago de realeza."),
                T("Angelica Solis", "rindo", "Pelo amor dos céus, na volta eu faço comida de verdade pros dois!")));

            _banters.Add(B("b_start_previsao_lucien", "A Previsão Furada do Tempo", LiveBanterTrigger.CombatStart,
                new[] { "corsario_estelar", "inquisidor_psionico", "quebradora_sistemas" },
                T("Darian Locke", "balançando o casaco encharcado", "Ei, Inquisidor! Não era você que disse que 'as linhas do futuro indicavam tempo seco' hoje?"),
                T("Lucien Vey", "limpando a gota d'água do rosto com dignidade", "Eu disse baixa probabilidade de chuva, capitão. E também previ que você ia reclamar o caminho inteiro."),
                T("Rhea Voss", "gargalhando", "Um a zero pro oráculo — agora bora acabar com eles antes que enferruje meu visor!")));

            _banters.Add(B("b_start_botas_molhadas", "Botas Sujas no Corredor", LiveBanterTrigger.CombatStart,
                new[] { "engenheiro_balistico", "mercenario_dimensional", "hibrida_draconica" },
                T("Dante Ferros", "mirando", "Kieran, se a gente voltar dessa luta e suas botas cheias de lama ainda tiverem em cima do meu banco de solda..."),
                T("Kieran Ashvale", "girando a espada", "Relaxa, engenheiro! A Nyra disse que aquilo era 'adubo orgânico de alta qualidade'!"),
                T("Nyra Astria", "calma no meio do caos", "Eu disse isso sobre o musgo, Kieran. A sua bota só tá fedendo mesmo.")));

            _banters.Add(B("b_start_briga_gemeos", "Briga de Irmãos na Hora H", LiveBanterTrigger.CombatStart,
                new[] { "gemeos_anomalia" },
                T("Selene Vaelor", "flutuando com os orbes acesos", "Você deixou o corredor congelado de novo ontem, Noxian! Quase caí indo pegar água!"),
                T("Noxian Vaelor", "frio como gelo", "E você deixou a sala parecendo um sol de meio-dia às duas da manhã, Selene."),
                T("[Portador]", "rindo no meio da guarda", "Gente... vocês dois podem brigar DEPOIS de derrubar os monstros na nossa frente?"),
                T("Selene & Noxian Vaelor", "em uníssono imediato", "A gente consegue fazer os dois ao mesmo tempo!")));

            _banters.Add(B("b_start_vigilia_4h", "O Turno da Vigília das 4h", LiveBanterTrigger.CombatStart,
                new[] { "quebradora_sistemas", "grao_arquiteto_lamina" },
                T("Rhea Voss", "bocejando de propósito", "Valeu por trocar de turno comigo às quatro da manhã, Korr. Quase achei que você tinha coração."),
                T("Valerius Korr", "entrando em postura", "Você tava dormindo de olho aberto em cima do radar. Não fiz por gentileza — fiz pra não bater num asteroide."),
                T("Rhea Voss", "sorrindo", "Sei... continua fingindo que eu acredito, grandão.")));

            _banters.Add(B("b_start_chave_14", "A Chave 14 Sumiu de Novo", LiveBanterTrigger.CombatStart,
                new[] { "engenheiro_balistico", "mercenario_dimensional" },
                T("Dante Ferros", "batendo nos bolsos", "Cadê minha chave catorze?! Kieran, juro por Ferrum-IX—"),
                T("Kieran Ashvale", "jogando a chave pela fenda direto na mão dele", "Pega! Tava frouxa no teu cinto desde o pouso. De nada, tá?"),
                T("Dante Ferros", "catando no ar, desconcertado", "...Ah. Valeu. E para de mexer no meu cinto!")));

            _banters.Add(B("b_start_musgo_bota", "Brotou Flor na Cabine", LiveBanterTrigger.CombatStart,
                new[] { "corsario_estelar", "hibrida_draconica" },
                T("Darian Locke", "rindo", "Nyra, nasceu uma florzinha azul dentro do meu tricorne reserva! O que é que você fez no armário?"),
                T("Nyra Astria", "olhos brilhando", "Ela gostou do cheiro de sal estelar do seu chapéu, Darian. Traz sorte em tempestade."),
                T("Darian Locke", "ajeitando o chapéu orgulhoso", "Bom... se dá sorte, então ninguém encosta na minha florzinha hoje!")));

            _banters.Add(B("b_start_korr_respira", "Aço e Silêncio", LiveBanterTrigger.CombatStart,
                new[] { "grao_arquiteto_lamina" },
                T("Valerius Korr", "olhando de lado", "Ombros soltos, luminoso. Ontem no treino você levantou o cotovelo de novo antes do corte."),
                T("[Portador]", "ajeitando a guarda", "Você repara até na minha respiração, né?"),
                T("Valerius Korr", "meio sorriso seco", "Alguém tem que garantir que você volte inteiro pro jantar.")));

            // =========================================================================
            // 2. INÍCIO DE HORDA BRUTAL (2.5x–3.0x) — Quando a Briga Vira Lealdade! (6)
            // =========================================================================
            _banters.Add(B("b_horde_aposta_suspensa", "Aposta Suspensa Pela Horda", LiveBanterTrigger.BrutalHordeStart,
                new[] { "engenheiro_balistico", "quebradora_sistemas", "grao_arquiteto_lamina" },
                T("Dante Ferros", "arregalando os olhos pro enxame", "Ô... tem uns dez deles vindo de uma vez! Rhea, pausa a aposta do café!"),
                T("Rhea Voss", "já ativando os anéis harmônicos", "Que pausa o quê! Dobra a aposta — quem sobreviver paga pizza espacial pra nave inteira!"),
                T("Valerius Korr", "dando um passo à frente da equipe", "Três vezes mais bestas? Finalmente um aquecimento honesto. Fiquem perto da minha lâmina!")));

            _banters.Add(B("b_horde_deve_louca", "Ainda Me Deve a Louça", LiveBanterTrigger.BrutalHordeStart,
                new[] { "mercenario_dimensional", "engenheiro_balistico" },
                T("Kieran Ashvale", "olhando a horda cercar os civis", "Se você morrer agora, Dante, quem é que vai reclamar que eu não lavo a louça?"),
                T("Dante Ferros", "travando o rifle", "Nem pensa em usar uma horda inteira como desculpa pra fugir da pia, ladrão!"),
                T("[Portador]", "erguendo a Espada do Destino", "Ninguém morre hoje! Segura a linha até o último civil sair!")));

            _banters.Add(B("b_horde_nyra_feroz", "A Vida Sabe Morder de Volta", LiveBanterTrigger.BrutalHordeStart,
                new[] { "hibrida_draconica", "grao_arquiteto_lamina" },
                T("Nyra Astria", "abrindo as asas com fúria rara", "Eles vieram em enxame achando que quem protege os fracos é presa fácil..."),
                T("Valerius Korr", "cravando o pé no chão", "Então vamos lembrar a eles por que ninguém mexe com a nossa tripulação."),
                T("[Portador]", "firme", "Lado a lado — ninguém passa daqui!")));

            _banters.Add(B("b_horde_darian_gemeos", "Mar Bravio & Eclipse", LiveBanterTrigger.BrutalHordeStart,
                new[] { "corsario_estelar", "gemeos_anomalia" },
                T("Darian Locke", "gargalhando diante da horda", "Isso sim é festa! Dez contra nós e o céu caindo!"),
                T("Selene Vaelor", "brilhando", "Ele sempre fica mais alegre quando a chance de sobrevivência cai pela metade?"),
                T("Noxian Vaelor", "erguendo a gravidade escura", "Fica. Vamos equilibrar as chances antes que ele faça alguma loucura.")));

            _banters.Add(B("b_horde_angelica_escudo", "Sem Plano B, Só Coragem", LiveBanterTrigger.BrutalHordeStart,
                new[] { "paladina_solar", "grao_arquiteto_lamina" },
                T("Angelica Solis", "batendo a lança no escudo", "Tô vendo o tamanho dessa horda e já aviso: ninguém vai dar um passo pra trás!"),
                T("[Portador]", "determinado", "Eu escolhi ficar por eles, Angelica. Não vou soltar agora!"),
                T("Valerius Korr", "voz grave", "Boa resposta. Então vamos abrir caminho no ferro.")));

            _banters.Add(B("b_horde_lucien_ponto_cego", "Ponto Cego no Enxame", LiveBanterTrigger.BrutalHordeStart,
                new[] { "inquisidor_psionico", "mercenario_dimensional", "quebradora_sistemas" },
                T("Lucien Vey", "calmo no olho do furacão", "Nove alvos se fechando em pinça... excelente. Eles estão tão confiantes que deixaram o flanco esquerdo cego."),
                T("Kieran Ashvale", "sorrindo", "Deixa o flanco cego comigo — adoro entrar onde não fui convidado."),
                T("Rhea Voss", "disparando o pulso", "E eu derrubo a defesa deles antes do teu primeiro corte!")));

            // Fallback base de Horda Brutal (Prólogo / início antes de recrutar Lendários)
            _banters.Add(B("b_horde_base", "Juramento de Compaixão", LiveBanterTrigger.BrutalHordeStart,
                null,
                T("[Portador]", "determinado", "Podem vir todos de uma vez! Se fazer o certo custa sangue, a gente paga aqui — ninguém fica pra trás hoje!")));

            // =========================================================================
            // 3. AO BEBER POÇÃO DE BUFF / CURA — Gosto Horrível & Bronca de Família! (7)
            // =========================================================================
            _banters.Add(B("b_pot_sopa_bateria", "Gosto de Sopa de Bateria", LiveBanterTrigger.AllyHealedOrPotion,
                new[] { "engenheiro_balistico", "hibrida_draconica" },
                T("Dante Ferros", "fazendo careta horrorosa após beber", "ARGH! Nyra, você botou raiz de Vyr nessa poção de novo?! Tem gosto de cabo desencapado com hortelã!"),
                T("Nyra Astria", "imperturbável", "Reclama menos e olha pros seus músculos, Dante. O cansaço sumiu em dois segundos."),
                T("Dante Ferros", "flexionando o braço mecânico", "...Tá, sumiu mesmo. Mas na próxima bota açúcar nisso!")));

            _banters.Add(B("b_pot_bronca_angelica", "Esperou Quase Cair?!", LiveBanterTrigger.AllyHealedOrPotion,
                new[] { "paladina_solar", "grao_arquiteto_lamina" },
                T("Angelica Solis", "aliviada mas brava", "Até que enfim bebeu a poção! Você sempre espera levar três pancadas pra lembrar que tem mochila médica?!"),
                T("[Portador]", "rindo sem jeito", "Eu tava esperando o momento certo!"),
                T("Valerius Korr", "balançando a cabeça", "Momento certo é ANTES de cair no chão, luminoso.")));

            _banters.Add(B("b_pot_brilha_escuro", "Isso Brilha no Escuro!", LiveBanterTrigger.AllyHealedOrPotion,
                new[] { "mercenario_dimensional", "quebradora_sistemas", "engenheiro_balistico" },
                T("Kieran Ashvale", "olhando pro frasco vazio", "Ei, espera... esse negócio que eu acabei de beber tava brilhando roxo no escuro. É seguro mesmo?"),
                T("Rhea Voss", "segurando o riso", "Relaxa, ou te dá reflexo quântico ou teu cabelo acende igual neon. Dos dois jeitos fica estiloso!"),
                T("Dante Ferros", "rindo", "Fica tranquilo, Kieran — eu testei ontem e só fiquei enxergando verde por dez minutos!")));

            _banters.Add(B("b_pot_gole_corsario", "O Gole do Corsário", LiveBanterTrigger.AllyHealedOrPotion,
                new[] { "corsario_estelar", "inquisidor_psionico" },
                T("Darian Locke", "virando o elixir de uma vez", "Desce rasgando igual rum de contrabando! Isso sim acorda o corpo!"),
                T("Lucien Vey", "erguendo a sobrancelha", "É um tônico neural de alta pureza, capitão. Não precisa fazer brinde toda vez que bebe um remédio.")));

            _banters.Add(B("b_pot_temperatura_gemeos", "Quente vs Gelado", LiveBanterTrigger.AllyHealedOrPotion,
                new[] { "gemeos_anomalia" },
                T("Selene Vaelor", "sorrindo", "O soro tá quentinho... que sensação boa!"),
                T("Noxian Vaelor", "secamente", "Eu preferia gelado. Mas se te mantém de pé, não vou discutir com a alquimia.")));

            _banters.Add(B("b_pot_korr_foco", "Sem Desperdiçar Frasco", LiveBanterTrigger.AllyHealedOrPotion,
                new[] { "grao_arquiteto_lamina" },
                T("Valerius Korr", "aceno breve", "Bom uso do soro. Guerreiro orgulhoso que recusa poção vira estátua no cemitério.")));

            _banters.Add(B("b_pot_base", "Pulso de Éter", LiveBanterTrigger.AllyHealedOrPotion,
                null,
                T("[Portador]", "respirando fundo", "O Éter corre limpo de novo! Agora é nossa vez.")));

            // =========================================================================
            // 4. ACERTO CRÍTICO / GOLPE PESADO — Zuação & Cobrança de Aposta! (6)
            // =========================================================================
            _banters.Add(B("b_crit_paga_jantar", "Paga o Jantar, Engenheiro!", LiveBanterTrigger.CriticalOrBigHit,
                new[] { "quebradora_sistemas", "engenheiro_balistico" },
                T("Rhea Voss", "comemorando", "VIU ESSE IMPACTO, DANTE?! Já vai separando a carteira pro jantar!"),
                T("Dante Ferros", "protestando", "Ei! Aquele ali já tava meio tonto do meu último tiro — conta só metade!")));

            _banters.Add(B("b_crit_korr_orgulho", "Anotou Essa, Korr?", LiveBanterTrigger.CriticalOrBigHit,
                new[] { "grao_arquiteto_lamina" },
                T("[Portador]", "sorrindo depois do golpe limpo", "E aí, Korr — o cotovelo ficou no lugar certo dessa vez?"),
                T("Valerius Korr", "quase sorrindo", "Hum. Limpo e sem barulho desnecessário. Agora sim.")));

            _banters.Add(B("b_crit_arrancou_pintura", "Arrancou Até a Pintura", LiveBanterTrigger.CriticalOrBigHit,
                new[] { "mercenario_dimensional", "corsario_estelar" },
                T("Kieran Ashvale", "assobiando", "Uau! Essa pancada aí deu dó até em mim — e olha que eu sou mercenário!"),
                T("Darian Locke", "rindo alto", "Que nada! Manda mais uma que o bicho ainda tá de pé!")));

            _banters.Add(B("b_crit_lucien_quase", "Previsto... Quase", LiveBanterTrigger.CriticalOrBigHit,
                new[] { "inquisidor_psionico", "gemeos_anomalia" },
                T("Selene Vaelor", "empolgada", "Lucien! Você previu um golpe daquele tamanho?!"),
                T("Lucien Vey", "pigarreando com elegância", "...Vamos dizer que o resultado superou minhas estimativas em trinta por cento."),
                T("Noxian Vaelor", "irônico", "Ou seja: ele também tomou um susto.")));

            _banters.Add(B("b_crit_angelica_solar", "Chama Solar Sem Freio", LiveBanterTrigger.CriticalOrBigHit,
                new[] { "paladina_solar", "grao_arquiteto_lamina" },
                T("Angelica Solis", "rindo confiante", "Aprendeu onde é que dói agora, né?!"),
                T("Valerius Korr", "respeitoso", "Se você batesse com metade dessa força no treino, eu já tinha perdido duas espadas.")));

            _banters.Add(B("b_crit_nyra_raiz", "A Flor Bate Mais Forte", LiveBanterTrigger.CriticalOrBigHit,
                new[] { "hibrida_draconica", "engenheiro_balistico" },
                T("Nyra Astria", "serena após golpe devastador", "Viu, Dante? Não precisa de pólvora pra rachar uma rocha."),
                T("Dante Ferros", "boquiaberto", "Anotado: nunca mais xingo uma orquídea na minha vida!")));

            // =========================================================================
            // 5. ALERTA DE HP BAIXO — Cuidado Real Disfarçado de Bronca! (4)
            // =========================================================================
            _banters.Add(B("b_low_cabeca_dura", "Sai Daí, Cabeça-Dura!", LiveBanterTrigger.LowHpWarning,
                new[] { "grao_arquiteto_lamina", "paladina_solar" },
                T("Valerius Korr", "tenso", "Recua dois passos agora! Você tá sangrando demais pra bancar herói sozinho!"),
                T("Angelica Solis", "correndo pra cobrir", "Eu seguro a frente — bebe um soro AGORA, cabeça-dura!")));

            _banters.Add(B("b_low_nao_suja_conves", "Não Suja Minha Nave!", LiveBanterTrigger.LowHpWarning,
                new[] { "engenheiro_balistico", "quebradora_sistemas" },
                T("Dante Ferros", "preocupado disfarçando no humor", "Ei! Se você cair agora, eu juro que coloco senha na sua cama também! Fica de pé!"),
                T("Rhea Voss", "séria", "Cobertura na esquerda — aguenta firme que a cura já tá chegando!")));

            _banters.Add(B("b_low_puxa_fenda", "Segura Que Eu Te Puxo", LiveBanterTrigger.LowHpWarning,
                new[] { "mercenario_dimensional", "hibrida_draconica" },
                T("Kieran Ashvale", "sem nenhum cinismo na voz", "Ei, olha pra mim! Se precisar eu rasgo uma fenda e te tiro daí em meio segundo — não desmaia!"),
                T("Nyra Astria", "firme", "Respira devagar... a gente não vai perder ninguém hoje.")));

            _banters.Add(B("b_low_sem_graca_capitao", "Sem Fazer Graça Agora", LiveBanterTrigger.LowHpWarning,
                new[] { "inquisidor_psionico", "corsario_estelar" },
                T("Lucien Vey", "voz cortante", "Chega de acrobacia, Darian — seu flanco tá aberto e você levou feio!"),
                T("Darian Locke", "ofegante, ainda rindo torto", "Só um arranhão, doutor... mas aceito uma poção se sobrar uma aí!")));

            // =========================================================================
            // 6. APÓS VITÓRIA — Voltando Direto Para a Vida Real na Nave! (7)
            // =========================================================================
            _banters.Add(B("b_win_quem_lava_louca", "Quem Vai Lavar a Louça Hoje?", LiveBanterTrigger.AfterBattleVictory,
                new[] { "engenheiro_balistico", "mercenario_dimensional", "quebradora_sistemas" },
                T("Dante Ferros", "guardando o rifle, suado", "Beleza, sobrevivemos! Agora voltando ao assunto sério: hoje é a vez do Kieran na pia!"),
                T("Kieran Ashvale", "já andando pra trás", "Opa, eu tenho que... calibrar umas fendas no porão..."),
                T("Rhea Voss", "segurando a gola do casaco dele", "Nem pensar, bonitão! Travei a porta do porão por Wi-Fi. Vai lavar prato!")));

            _banters.Add(B("b_win_bispo_roubado", "O Bispo Que Sumiu Ontem", LiveBanterTrigger.AfterBattleVictory,
                new[] { "inquisidor_psionico", "mercenario_dimensional", "gemeos_anomalia" },
                T("Lucien Vey", "limpando a poeira da capa", "Excelente trabalho em equipe. Aliás, Kieran... meu bispo preto apareceu no seu bolso durante o último salto."),
                T("Kieran Ashvale", "fingindo choque", "Nossa, como é que ele foi parar aí?!"),
                T("Selene Vaelor", "rindo", "Ele tá tentando roubar essa peça há três planetas, Lucien — deixa ele ficar de lembrança!")));

            _banters.Add(B("b_win_sopa_queimou", "A Sopa no Fogão!", LiveBanterTrigger.AfterBattleVictory,
                new[] { "hibrida_draconica", "corsario_estelar", "grao_arquiteto_lamina" },
                T("Nyra Astria", "parando de repente", "Gente... quem ficou de desligar o caldo de raízes antes de a gente descer da nave?"),
                T("Darian Locke", "suando frio", "...Eu jurei que tinha pedido pro Korr!"),
                T("Valerius Korr", "caminhando rápido pra rampa da nave", "Se a minha panela de ferro queimou, vocês dois vão comer ração fria até ANU.")));

            _banters.Add(B("b_win_casaco_rasgado", "O Rasgo no Casaco Novo", LiveBanterTrigger.AfterBattleVictory,
                new[] { "mercenario_dimensional", "gemeos_anomalia" },
                T("Kieran Ashvale", "olhando a manga rasgada", "Ah não... aquele bicho rasgou justo o meu casaco bom!"),
                T("Noxian Vaelor", "seco", "Você só tem um casaco, Kieran."),
                T("Selene Vaelor", "gentil", "Deixa comigo na volta, eu costuro com fio lunar — vai ficar até melhor que antes.")));

            _banters.Add(B("b_win_tombo_dante", "Ninguém Vai Falar do Tombo?", LiveBanterTrigger.AfterBattleVictory,
                new[] { "quebradora_sistemas", "engenheiro_balistico" },
                T("Rhea Voss", "quase chorando de rir", "Então ninguém vai comentar que o grande Engenheiro Balístico tropeçou numa pedra no meio do tiro épico?"),
                T("Dante Ferros", "vermelho de vergonha", "Foi um rolamento tático de recuo! Pergunta pro [Portador]!"),
                T("[Portador]", "segurando o riso", "Olha... foi bem acrobático, Dante. Nota oito pelo estilo.")));

            _banters.Add(B("b_win_cha_e_luta", "Sobrevivemos ao Chá e à Luta", LiveBanterTrigger.AfterBattleVictory,
                new[] { "grao_arquiteto_lamina" },
                T("Valerius Korr", "embainhando a lâmina", "Limpo. Sem movimentos desperdiçados. Você tá aprendendo a escutar a luta antes de bater."),
                T("[Portador]", "sorrindo cansado", "Isso significa que hoje eu mereço um chá menos amargo?"),
                T("Valerius Korr", "sério", "Não exagera, luminoso.")));

            _banters.Add(B("b_win_brinde_pendente", "Brinde Pendente no Convés", LiveBanterTrigger.AfterBattleVictory,
                new[] { "corsario_estelar", "paladina_solar", "engenheiro_balistico" },
                T("Darian Locke", "erguendo o cantil", "Mais uma vitória sem deixar ninguém pra trás! Isso pede música no convés!"),
                T("Angelica Solis", "sorrindo", "Só não pede pra Rhea escolher a música, senão o Dante infarta."),
                T("Dante Ferros", "apontando pra ela", "OBRIGADO! Alguém sensato nessa nave!")));

            // =========================================================================
            // 7. EXPLORAÇÃO / DIA A DIA NA BASE & FAZENDA — Conversa Solta de Casa! (6)
            // =========================================================================
            _banters.Add(B("b_idle_quem_ronca", "Quem Ronca Mais Alto na Nave?", LiveBanterTrigger.ExplorationIdle,
                new[] { "engenheiro_balistico", "quebradora_sistemas", "grao_arquiteto_lamina" },
                T("Rhea Voss", "caminhando de braços atrás da cabeça", "Dante, sem ofensa... mas ontem você roncou tão alto que o sensor de proximidade achou que tinha um encouraçado encostando no casco."),
                T("Dante Ferros", "indignado", "EU?! Eu dormi igual um anjo! O barulho vinha do corredor do Korr!"),
                T("Valerius Korr", "passando reto sem nem piscar", "Eu medito de olhos fechados. Quem ronca feito motor a diesel é você, engenheiro.")));

            _banters.Add(B("b_idle_fazenda_selva", "A Fazenda Vai Virar Selva", LiveBanterTrigger.ExplorationIdle,
                new[] { "hibrida_draconica", "engenheiro_balistico" },
                T("Nyra Astria", "olhando as plantações da colônia", "O solo daqui responde muito bem ao carinho, [Portador]. Se você me deixar plantar sementes de Vyr perto da estufa..."),
                T("Dante Ferros", "cortando rápido", "Nem começa, Nyra! Da última vez nasceu uma trepadeira dentro da minha caixa de ferramentas!"),
                T("[Portador]", "rindo", "Combina assim: a estufa é sua, Nyra, e a oficina fica livre de musgo — menos no filtro de ar.")));

            _banters.Add(B("b_idle_terra_molhada", "Cheiro de Terra Molhada", LiveBanterTrigger.ExplorationIdle,
                new[] { "paladina_solar" },
                T("Angelica Solis", "respirando o ar da base", "Sabe o que eu mais sentia falta nos dias de guerra? Cheiro de terra recém-regada e ninguém gritando ordem no rádio."),
                T("[Portador]", "olhando o horizonte", "É por momentos assim que a gente aguenta o resto, né?"),
                T("Angelica Solis", "sorriso caloroso", "Exatamente. Guarda esse cheiro na memória pra quando a noite apertar.")));

            _banters.Add(B("b_idle_pet_aposta", "Aposta Sobre o Pet", LiveBanterTrigger.ExplorationIdle,
                new[] { "mercenario_dimensional", "corsario_estelar", "gemeos_anomalia" },
                T("Kieran Ashvale", "olhando o pet seguir o herói", "Eu juro que esse bichinho gosta mais do [Portador] do que de qualquer um de nós."),
                T("Darian Locke", "rindo", "Claro! Você tentou dar uma engrenagem pra ele ontem, Kieran. Eu dei carne seca — já virei o tio favorito!"),
                T("Selene Vaelor", "rindo doce", "Ele só corre atrás de você porque acha que suas botas brilham, Darian.")));

            _banters.Add(B("b_idle_xicara_lascada", "A Xícara Lascada do Refeitório", LiveBanterTrigger.ExplorationIdle,
                new[] { "gemeos_anomalia", "inquisidor_psionico" },
                T("Noxian Vaelor", "observando", "Alguém lascou a borda da única xícara preta da cozinha."),
                T("Selene Vaelor", "olhando pro lado", "Foi... sem querer. A gravidade deu um tranco quando o Dante acelerou."),
                T("Lucien Vey", "suave", "Curioso... a nave estava estacionada há duas horas, Selene."),
                T("Selene Vaelor", "rindo sem graça", "Ai, ninguém aguenta morar com um telepata!")));

            _banters.Add(B("b_idle_pausa_ceu", "Pausa Pra Olhar o Céu", LiveBanterTrigger.ExplorationIdle,
                new[] { "grao_arquiteto_lamina", "hibrida_draconica" },
                T("Valerius Korr", "olhando as nuvens", "Você nunca tem pressa, né, Nyra?"),
                T("Nyra Astria", "sorrindo calma", "A pressa faz a gente pisar na única flor que podia curar a nossa ferida, Korr. Olha pro céu por cinco segundos."),
                T("[Portador]", "respirando devagar", "Cinco segundos de paz no meio do universo... nada mal.")));
        }
    }
}
