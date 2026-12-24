using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.VaelMora
{
    public sealed class VaelMoraLine
    {
        /// <summary>Chave i18n estável: vaelmora.&lt;cena|banter&gt;.&lt;nn&gt;.</summary>
        public string Key;
        /// <summary>ID de áudio oficial para dublagem/VoiceLineService (ex.: VO_Arvore_01_Abertura).</summary>
        public string AudioId;
        public string Speaker;      // "Aurelia" | "Valerius" | "[Portador]" | "Árvore Ancestral" | "Cabeça Central" …
        public string DirectionPt;  // rubrica entre parênteses (texto do doc), pode ser vazia
        public string DirectionEn;  // rubrica traduzida para EN
        /// <summary>Se true, DirectionPt já está localizada para o idioma ativo (ex.: rubrica de cena injetada).</summary>
        public bool AlreadyLocalizedDirection;
        public string TextPt;       // VERBATIM do roteiro oficial
        public string TextEn;
        public float Seconds;       // duração sugerida no banter (não bloqueante)

        public string Text(GameLanguage lang)
        {
            if (lang == GameLanguage.BR) return TextPt;
            if (lang == GameLanguage.EN) return string.IsNullOrEmpty(TextEn) ? TextPt : TextEn;
            if (!string.IsNullOrEmpty(Key) && VaelMoraDialogueTranslations.TryGet(Key, lang, out var translated))
                return translated;
            return LocalizationCatalog.T(TextPt, TextEn, lang);
        }

        public string Direction(GameLanguage lang, string heroName = null)
        {
            if (string.IsNullOrEmpty(DirectionPt) && string.IsNullOrEmpty(DirectionEn)) return "";
            if (AlreadyLocalizedDirection) return ReplaceBearerToken(DirectionPt ?? DirectionEn, heroName, lang);
            if (lang == GameLanguage.BR) return ReplaceBearerToken(DirectionPt, heroName, lang);
            if (lang == GameLanguage.EN)
                return ReplaceBearerToken(string.IsNullOrEmpty(DirectionEn) ? LocalizationCatalog.T(DirectionPt, DirectionPt, lang) : DirectionEn, heroName, lang);
            if (!string.IsNullOrEmpty(Key) && VaelMoraDialogueTranslations.TryGet("dir:" + Key, lang, out var translated))
                return ReplaceBearerToken(translated, heroName, lang);
            return ReplaceBearerToken(LocalizationCatalog.T(DirectionPt, string.IsNullOrEmpty(DirectionEn) ? DirectionPt : DirectionEn, lang), heroName, lang);
        }

        public string SpeakerName(string heroName) => SpeakerName(heroName, GameLanguage.BR);

        public string SpeakerName(string heroName, GameLanguage lang)
        {
            if (Speaker == "[Portador]")
            {
                if (!string.IsNullOrWhiteSpace(heroName)) return heroName;
                if (lang == GameLanguage.BR) return "Portador";
                if (lang == GameLanguage.EN) return "Bearer";
                if (VaelMoraDialogueTranslations.TryGet("speaker:Portador", lang, out var bearerTr)) return bearerTr;
                return "Bearer";
            }
            if (lang == GameLanguage.BR || string.IsNullOrEmpty(Speaker)) return Speaker;
            if (lang == GameLanguage.EN)
            {
                if (Speaker == "Árvore Ancestral") return "Ancestral Tree";
                if (Speaker == "Gigante Árvore") return "Giant Tree";
                if (Speaker == "Serpente Cósmica") return "Cosmic Serpent";
                if (Speaker == "Cabeça Esquerda") return "Left Head";
                if (Speaker == "Cabeça Central") return "Central Head";
                if (Speaker == "Cabeça Direita") return "Right Head";
                if (Speaker == "Cabeça do Passado") return "Head of the Past";
                if (Speaker == "Cabeça do Presente") return "Head of the Present";
                if (Speaker == "Cabeça do Futuro") return "Head of the Future";
                if (Speaker == "Glob, o Grande Comedor") return "Glob, the Great Devourer";
                if (Speaker == "Devorador de Crosta") return "Crust Devourer";
                return Speaker;
            }
            if (VaelMoraDialogueTranslations.TryGet("speaker:" + Speaker, lang, out var spTr)) return spTr;
            return Speaker;
        }

        internal static string ReplaceBearerToken(string text, string heroName, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string bearer = !string.IsNullOrWhiteSpace(heroName)
                ? heroName
                : (lang == GameLanguage.BR ? "Portador"
                    : lang == GameLanguage.EN ? "Bearer"
                    : (VaelMoraDialogueTranslations.TryGet("speaker:Portador", lang, out var b) ? b : "Bearer"));
            return text.Replace("[Portador]", bearer).Replace("[Bearer]", bearer);
        }
    }

    public sealed class VaelMoraScene
    {
        public string Id;
        public string TitlePt, TitleEn;
        public string StagePt;      // abertura entre parênteses
        public string StageEn;
        public List<VaelMoraLine> Lines = new List<VaelMoraLine>();
        /// <summary>Rubrica de fechamento (ex.: a Árvore Ancestral entrega a 1ª Chave e seus frutos).</summary>
        public string OutroStagePt;
        public string OutroStageEn;
        public List<VaelMoraLine> OutroLines = new List<VaelMoraLine>();

        public string Stage(GameLanguage lang, string heroName = null)
        {
            if (string.IsNullOrEmpty(StagePt) && string.IsNullOrEmpty(StageEn)) return "";
            if (lang == GameLanguage.BR) return VaelMoraLine.ReplaceBearerToken(StagePt, heroName, lang);
            if (lang == GameLanguage.EN) return VaelMoraLine.ReplaceBearerToken(string.IsNullOrEmpty(StageEn) ? StagePt : StageEn, heroName, lang);
            if (!string.IsNullOrEmpty(Id) && VaelMoraDialogueTranslations.TryGet("stage:" + Id, lang, out var tr))
                return VaelMoraLine.ReplaceBearerToken(tr, heroName, lang);
            return VaelMoraLine.ReplaceBearerToken(LocalizationCatalog.T(StagePt, StageEn, lang), heroName, lang);
        }

        public string OutroStage(GameLanguage lang, string heroName = null)
        {
            if (string.IsNullOrEmpty(OutroStagePt) && string.IsNullOrEmpty(OutroStageEn)) return "";
            if (lang == GameLanguage.BR) return VaelMoraLine.ReplaceBearerToken(OutroStagePt, heroName, lang);
            if (lang == GameLanguage.EN) return VaelMoraLine.ReplaceBearerToken(string.IsNullOrEmpty(OutroStageEn) ? OutroStagePt : OutroStageEn, heroName, lang);
            if (!string.IsNullOrEmpty(Id) && VaelMoraDialogueTranslations.TryGet("outro:" + Id, lang, out var tr))
                return VaelMoraLine.ReplaceBearerToken(tr, heroName, lang);
            return VaelMoraLine.ReplaceBearerToken(LocalizationCatalog.T(OutroStagePt, string.IsNullOrEmpty(OutroStageEn) ? OutroStagePt : OutroStageEn, lang), heroName, lang);
        }
    }

    public enum BanterTrigger { BosqueDeVidro = 0, PontesSobreORio = 1, RuinasAfundadas = 2, TrocasDeTempoSeguidas = 3, EntrouNoAcidoImune = 4, ParadoTempoDemais = 5 }

    public sealed class VaelMoraBanter
    {
        public string Id;
        public BanterTrigger Trigger;
        public List<VaelMoraLine> Lines = new List<VaelMoraLine>();
    }

    /// <summary>Todos os diálogos de Vael-Mora (§3 e §4 do doc + Roteiro Oficial Unificado dos Bosses), PT verbatim + EN. Chaves seguem o padrão do LocalizationCatalog.T(pt, en).</summary>
    public static class VaelMoraDialogueCatalog
    {
        public const string Aurelia = "Aurelia";
        public const string Valerius = "Valerius";
        public const string Portador = "[Portador]";

        private static VaelMoraLine L(string key, string who, string dirPt, string pt, string en, float sec = 4.5f, string dirEn = "", string audioId = null) =>
            new VaelMoraLine { Key = key, AudioId = audioId ?? "", Speaker = who, DirectionPt = dirPt ?? "", DirectionEn = dirEn ?? "", TextPt = pt, TextEn = en, Seconds = sec };

        private static VaelMoraLine BossL(string key, string audioId, float sec = 5.2f)
        {
            var e = BossDialogueCatalog.Get(audioId);
            return new VaelMoraLine
            {
                Key = key,
                AudioId = e != null ? e.PrimaryAudioId : audioId,
                Speaker = e != null ? e.SpeakerPt : string.Empty,
                DirectionPt = e != null ? e.DirectionPt : string.Empty,
                DirectionEn = e != null ? e.DirectionEn : string.Empty,
                TextPt = e != null ? e.TextPt : string.Empty,
                TextEn = e != null ? e.TextEn : string.Empty,
                Seconds = sec
            };
        }

        public static readonly VaelMoraScene Cena1Chegada = new VaelMoraScene
        {
            Id = "vaelmora.cena1", TitlePt = "Chegada na Margem dos Destroços", TitleEn = "Arrival at the Wreckage Shore",
            StagePt = "A rampa da nave desce. Vapor verde sobe do rio à frente; o Portão de Luz ao longe parece um arco de pedra morto no meio das pontes, enquanto um brilho solar distante pulsa antes da Ponte Sul.",
            StageEn = "The ship's ramp lowers. Green vapor rises from the river ahead; in the distance the Gate of Light looks like a dead stone arch in the middle of the bridges, while a distant solar glow pulses before the South Bridge.",
            Lines = {
                L("vaelmora.cena1.01", Valerius, "já com a mão perto do punho da espada, olhando o horizonte", "O ácido não é natural daqui. Olhe os pilares no meio do rio — as marcas de corrosão começam na altura do joelho. Esse lugar era seco.", "The acid isn't native here. Look at the pillars in the river — the corrosion marks start at knee height. This place used to be dry.", dirEn: "hand already near his sword hilt, scanning the horizon"),
                L("vaelmora.cena1.02", Portador, "aponta o arco apagado no cruzamento das pontes", "E aquilo no centro não é ruína comum. O Anel está esquentando só de olhar pra lá… e tem um sinal de luz viva vindo do norte, antes da ponte.", "And that thing in the center is no ordinary ruin. The Ring heats up just from looking at it… and there is a living light signal coming from the north, before the bridge.", dirEn: "points at the dark arch where the bridges cross"),
                L("vaelmora.cena1.03", Valerius, "observa o posto de escaneamento e a estrada de colunas rumo ao norte", "Três encaixes vazios no arco… e alguém ainda resistindo lá na frente. Vamos ativar o posto de escaneamento aqui na margem e avançar até a Ponte Sul para descobrir quem está lá.", "Three empty sockets in the arch… and someone still holding out up ahead. Let's activate the scanning post here on the shore and push north to the South Bridge to find out who is there.", dirEn: "observes the scanning post and the colonnaded road leading north"),
            }
        };

        public static readonly VaelMoraScene CenaEncontroAurelia = new VaelMoraScene
        {
            Id = "vaelmora.encontro_aurelia", TitlePt = "Encontro Antes da Ponte Sul — Aurelia Solis", TitleEn = "Encounter Before the South Bridge — Aurelia Solis",
            StagePt = "Entre as colunas partidas antes da Ponte Sul, uma guerreira de armadura dourada mantém uma barreira solar contra a névoa ácida, estudando o Portão de Luz ao longe.",
            StageEn = "Between the broken columns before the South Bridge, a warrior in golden armor holds a solar barrier against the acid mist, studying the Gate of Light in the distance.",
            Lines = {
                L("vaelmora.aurelia.01", Aurelia, "vira-se em guarda com a lança solar, depois abaixa a arma ao notar o brilho do Anel", "Esperem… esse pulso no Anel é de ANU. Vocês não são dos invasores! Achei que fosse passar mais uma semana sozinha segurando essa margem.", "Hold on… that pulse on the Ring belongs to ANU. You're not with the invaders! I thought I'd spend another week holding this bank alone.", dirEn: "turns on guard with her solar spear, then lowers the weapon upon noticing the Ring's glow"),
                L("vaelmora.aurelia.02", Valerius, "mantém a postura firme, avaliando a armadura solar", "Valerius Korr. E este é o Portador. Detectamos sua assinatura solar desde a praia. O que faz isolada em Vael-Mora?", "Valerius Korr. And this is the Bearer. We picked up your solar signature from the shore. What are you doing stranded on Vael-Mora?", dirEn: "holds a steady stance, sizing up the solar armor"),
                L("vaelmora.aurelia.03", Aurelia, "aponta o Portão de Luz sobre o rio ácido", "Sou Aurelia Solis. Vim rastreando o sinal real de ANU, mas o ácido cortou os caminhos e aquele Portão exige três chaves guardadas por colossos. Sozinha eu não atravesso nem as pontes nem o Templo ao norte.", "I'm Aurelia Solis. I came tracking ANU's royal signal, but the acid cut off the roads and that Gate demands three keys held by colossi. Alone, I can't get past the bridges or the Temple to the north.", dirEn: "points toward the Gate of Light over the acid river"),
                L("vaelmora.aurelia.04", Portador, "estende a mão em aliança", "Então não atravesse sozinha. Viemos abrir o Portão de Luz — e a sua luz solar vai fazer diferença lá dentro.", "Then don't cross alone. We came to open the Gate of Light — and your solar light will make all the difference in there.", dirEn: "extends a hand in alliance"),
                L("vaelmora.aurelia.05", Aurelia, "sorriso confiante, girando a lança dourada", "Feito! Prometo manter vocês dois inteiros enquanto o chão não derreter. Vamos mostrar a Vael-Mora o que a luz solar faz com esse veneno.", "Deal! I promise to keep you two in one piece as long as the floor doesn't melt. Let's show Vael-Mora what solar light does to this poison.", dirEn: "confident smile, spinning her golden spear"),
            }
        };

        public static readonly VaelMoraScene CenaChegadaPortao = new VaelMoraScene
        {
            Id = "vaelmora.chegada_portao", TitlePt = "O Portão de Luz — As Três Chaves dos Guardiões", TitleEn = "The Gate of Light — The Three Guardian Keys",
            StagePt = "O grupo alcança o Portão de Luz no coração do rio ácido. Diante do arco monumental de mármore branco, três pedestais selados pulsam em silêncio — cada um marcado pelo emblema de um Guardião Colossal.",
            StageEn = "The party reaches the Gate of Light at the heart of the acid river. Before the monumental white marble arch, three sealed pedestals pulse in silence — each bearing the emblem of a Colossal Guardian.",
            Lines = {
                L("vaelmora.portao_chegada.01", Aurelia, "examina os três pedestais selados diante do arco do Portão de Luz", "Aqui está o Portão de Luz… os três selos continuam fechados. Para despertar o portal e alcançar o Cristal, precisamos conquistar as três Chaves Elementais guardadas pelos Colossos de Vael-Mora.", "Here is the Gate of Light… all three seals remain locked. To awaken the portal and reach the Crystal, we must claim the three Elemental Keys guarded by Vael-Mora's Colossi.", dirEn: "inspects the three sealed pedestals before the Gate of Light arch"),
                L("vaelmora.portao_chegada.02", Valerius, "projeta o rastreamento do Scanner no holomapa tático", "Dois Guardiões podem ser alcançados agora mesmo pela superfície: a Árvore Ancestral a oeste, na Clareira de Vidro, e a Serpente Cósmica a nordeste, na Falésia.", "Two Guardians can be reached on the surface right now: the Ancestral Tree to the west in the Glass Glade, and the Cosmic Serpent to the northeast on the Cliff.", dirEn: "projects the Scanner telemetry onto the tactical holomap"),
                L("vaelmora.portao_chegada.03", Portador, "observa o terceiro pedestal brilhando em verde abissal rumo ao sudeste", "E a terceira chave? O sinal dela desce direto para o fundo do rio ácido, no Abismo ao sudeste…", "And the third key? Its signal drops straight down beneath the acid river, into the Abyss to the southeast…", dirEn: "watches the third pedestal glowing abyssal green toward the southeast"),
                L("vaelmora.portao_chegada.04", Aurelia, "marca as rotas dos dois primeiros chefes no mapa do grupo", "Sem proteção, o ácido nos dissolve em segundos. Vençam primeiro a Árvore Ancestral e a Serpente Cósmica — a Serpente concede a Pele de Névoa contra o ácido. Só depois desceremos ao Abismo atrás do Slime Colossal, Glob. Marquei os dois primeiros chefes no mapa!", "Without protection, the acid melts us in seconds. Face the Ancestral Tree and the Cosmic Serpent first — the Serpent grants Mist Skin against the acid. Only then can we dive into the Abyss after the Colossal Slime, Glob. I've marked the first two bosses on the map!", dirEn: "marks both first boss routes on the squad's map"),
            }
        };

        public static readonly VaelMoraScene Cena2PrimeiraTroca = new VaelMoraScene
        {
            Id = "vaelmora.cena2", TitlePt = "Primeira Troca de Tempo no Templo do Pêndulo", TitleEn = "First Time Shift in the Temple of the Pendulum",
            StagePt = "O [Portador] aciona o Anel pela primeira vez dentro do Salão Octogonal. Num estalo seco, o ácido some, o teto de mármore se fecha acima deles e a luz muda para ouro limpo.",
            StageEn = "The [Bearer] triggers the Ring for the first time inside the Octagonal Hall. With a dry snap the acid vanishes, the marble ceiling closes above them and the light turns to clean gold.",
            Lines = {
                L("vaelmora.cena2.01", Aurelia, "dá um passo atrás, quase tropeçando, olhando pro teto fechado", "Espera… eu estava sentindo o sol na nuca há meio segundo! Cadê o buraco no teto?!", "Wait… I could feel the sun on my neck half a second ago! Where's the hole in the ceiling?!", dirEn: "takes a step back, nearly tripping, staring at the sealed ceiling"),
                L("vaelmora.cena2.02", Valerius, "olha para o próprio pé, onde antes havia uma poça verde, agora mármore polido", "Chão seco. Ponte inteira. (ergue a espada devagar) E companhia vindo pelo corredor.", "Dry floor. Whole bridge. (slowly raises his sword) And company coming down the corridor.", dirEn: "looks down at his foot, where a green puddle stood moments ago — now polished marble"),
                L("vaelmora.cena2.03", Portador, "", "Não é ilusão. A gente tá andando em cima de dois dias diferentes ao mesmo tempo. Se alguma coisa estiver fechada aqui, tenta ver se já caiu no Presente.", "It's not an illusion. We're walking on two different days at once. If something's locked here, check whether it has already fallen in the Present."),
                L("vaelmora.cena2.04", Aurelia, "sorriso nervoso", "Genial. Se eu desaparecer metade do corpo numa parede de mil anos atrás, eu juro que volto pra assombrar vocês dois.", "Brilliant. If half my body disappears into a wall from a thousand years ago, I swear I'll come back to haunt you both.", dirEn: "nervous smile"),
            }
        };

        // ============================================================ BOSS 2 — ÁRVORE ANCESTRAL (ROTEIRO OFICIAL)

        public static readonly VaelMoraScene Cena3GiganteArvore = new VaelMoraScene
        {
            Id = "vaelmora.cena3", TitlePt = "Árvore Ancestral — Clareira de Vidro (1ª Chave)", TitleEn = "Ancestral Tree — Glass Glade (1st Key)",
            StagePt = "Na Clareira de Vidro, a Árvore Ancestral ergue sua copa cristalina enquanto a seiva antiga pulsa debaixo da terra.",
            StageEn = "In the Glass Glade, the Ancestral Tree raises its crystalline canopy as ancient sap pulses beneath the earth.",
            Lines = {
                BossL("vaelmora.cena3.01", BossDialogueCatalog.VoArvore01Abertura, 5.2f),
                BossL("vaelmora.cena3.02", BossDialogueCatalog.VoArvore02Centelha, 6.0f),
                BossL("vaelmora.cena3.03", BossDialogueCatalog.VoArvore03Escolha, 6.2f),
            },
            OutroStagePt = "Diante da troca justa e das raízes purificadas sem agressão, a Árvore Ancestral entrega a 1ª Chave e seus frutos.",
            OutroStageEn = "Honoring the fair exchange and purified roots without aggression, the Ancestral Tree grants the 1st Key and its fruits.",
            OutroLines = {
                BossL("vaelmora.cena3.04", BossDialogueCatalog.VoArvore04Pacto, 6.2f),
            }
        };

        public static readonly List<VaelMoraLine> Cena3ArvoreAberturaLines = new List<VaelMoraLine>
        {
            BossL("vaelmora.cena3.01", BossDialogueCatalog.VoArvore01Abertura, 5.2f),
            BossL("vaelmora.cena3.02", BossDialogueCatalog.VoArvore02Centelha, 6.0f),
        };

        public static readonly VaelMoraLine Cena3ArvoreEscolhaLine =
            BossL("vaelmora.cena3.03", BossDialogueCatalog.VoArvore03Escolha, 6.2f);

        public static readonly VaelMoraLine Cena3ArvoreCombateInicioLine =
            BossL("vaelmora.cena3.05", BossDialogueCatalog.VoArvore05CombateInicio, 5.0f);

        public static readonly VaelMoraLine Cena3ArvoreCombateGolpeLine =
            BossL("vaelmora.cena3.06", BossDialogueCatalog.VoArvore06CombateGolpe, 3.8f);

        public static readonly List<VaelMoraLine> Cena3ArvoreDerrotaLines = new List<VaelMoraLine>
        {
            BossL("vaelmora.cena3.07", BossDialogueCatalog.VoArvore07Derrota, 6.0f),
        };

        // ============================================================ BOSS 3 — SERPENTE CÓSMICA (ROTEIRO OFICIAL)

        public static readonly VaelMoraScene Cena4Serpente = new VaelMoraScene
        {
            Id = "vaelmora.cena4", TitlePt = "Serpente Cósmica — Falésia da Serpente (2ª Chave)", TitleEn = "Cosmic Serpent — Serpent's Cliff (2nd Key)",
            StagePt = "Três cabeças colossais descem da Falésia da Serpente em timbres sobrepostos e sibilantes — Esquerda irônica, Central fria e inquisidora, Direita impaciente e agressiva.",
            StageEn = "Three colossal heads descend from the Serpent's Cliff in overlapping hissing timbres — Left ironic, Central cold and inquisitive, Right impatient and aggressive.",
            Lines = {
                BossL("vaelmora.cena4.01", BossDialogueCatalog.VoSerpente01Abertura, 5.8f),
                BossL("vaelmora.cena4.02", BossDialogueCatalog.VoSerpente02TribunalCentral, 4.6f),
                BossL("vaelmora.cena4.03", BossDialogueCatalog.VoSerpente02TribunalEsquerda, 5.4f),
                BossL("vaelmora.cena4.04", BossDialogueCatalog.VoSerpente02TribunalDireita, 4.8f),
            },
            OutroStagePt = "Aprovado no Tribunal Psicológico — a Serpente reconhece a verdade absoluta no seu pulso.",
            OutroStageEn = "Cleared by the Psychological Tribunal — the Serpent recognizes absolute truth in your pulse.",
            OutroLines = {
                BossL("vaelmora.cena4.05", BossDialogueCatalog.VoSerpente03VerdadeCentral1, 4.2f),
                BossL("vaelmora.cena4.06", BossDialogueCatalog.VoSerpente03VerdadeEsquerda, 4.6f),
                BossL("vaelmora.cena4.07", BossDialogueCatalog.VoSerpente03VerdadeCentral2, 6.0f),
            }
        };

        public static List<VaelMoraLine> BuildCena4SerpenteOpeningLines(bool partyReunited) => new List<VaelMoraLine>
        {
            BossL("vaelmora.cena4.01", partyReunited ? BossDialogueCatalog.VoSerpente01Abertura : BossDialogueCatalog.VoSerpente01AberturaSolo, 5.8f),
            BossL("vaelmora.cena4.02", BossDialogueCatalog.VoSerpente02TribunalCentral, 4.6f),
            BossL("vaelmora.cena4.03", BossDialogueCatalog.VoSerpente02TribunalEsquerda, 5.4f),
            BossL("vaelmora.cena4.04", BossDialogueCatalog.VoSerpente02TribunalDireita, 4.8f),
        };

        public static readonly List<VaelMoraLine> Cena4SerpenteMentiraCombateLines = new List<VaelMoraLine>
        {
            BossL("vaelmora.cena4.08", BossDialogueCatalog.VoSerpente04MentiraCombateDireita, 4.4f),
            BossL("vaelmora.cena4.09", BossDialogueCatalog.VoSerpente04MentiraCombateCentral, 5.0f),
        };

        public static readonly VaelMoraLine Cena4SerpenteCombateAcidoLine =
            BossL("vaelmora.cena4.10", BossDialogueCatalog.VoSerpente05CombateAcido, 3.8f);

        public static readonly List<VaelMoraLine> Cena4SerpenteDerrotaLines = new List<VaelMoraLine>
        {
            BossL("vaelmora.cena4.11", BossDialogueCatalog.VoSerpente06Derrota, 6.0f),
        };

        // ============================================================ BOSS 4 — GLOB, O GRANDE COMEDOR (ROTEIRO OFICIAL)

        public static readonly VaelMoraScene Cena5Slime = new VaelMoraScene
        {
            Id = "vaelmora.cena5", TitlePt = "Glob, o Grande Comedor — Abismo do Glob (3ª Chave)", TitleEn = "Glob, the Great Devourer — Glob's Abyss (3rd Key)",
            StagePt = "Sob a bolha de luz no fundo do Abismo do Glob, uma massa titânica gelatinosa se agita e ecoa com voz cavernosa e estrondosa.",
            StageEn = "Beneath the bubble of light at the bottom of Glob's Abyss, a titanic gelatinous mass stirs and booms with a cavernous, thunderous voice.",
            Lines = {
                BossL("vaelmora.cena5.01", BossDialogueCatalog.VoGlob01Abertura, 4.5f),
                BossL("vaelmora.cena5.02", BossDialogueCatalog.VoGlob02Exigencia, 6.8f),
            },
            OutroStagePt = "Saciedade e festa no Abismo — Glob libera a 3ª Chave em meio a bolhas luminosas.",
            OutroStageEn = "Sated by the feast in the Abyss — Glob releases the 3rd Key amidst glowing bubbles.",
            OutroLines = {
                BossL("vaelmora.cena5.03", BossDialogueCatalog.VoGlob03Banquete, 6.4f),
            }
        };

        public static readonly VaelMoraLine Cena5GlobGanancia12xLine =
            BossL("vaelmora.cena5.04", BossDialogueCatalog.VoGlob04GananciaForma12x, 6.0f);

        public static readonly VaelMoraLine Cena5GlobCombateEsmagarLine =
            BossL("vaelmora.cena5.05", BossDialogueCatalog.VoGlob05CombateEsmagar, 3.8f);

        public static readonly VaelMoraLine Cena5GlobCombateFomeLine =
            BossL("vaelmora.cena5.06", BossDialogueCatalog.VoGlob06CombateFome, 4.0f);

        public static readonly List<VaelMoraLine> Cena5GlobDerrotaLines = new List<VaelMoraLine>
        {
            BossL("vaelmora.cena5.07", BossDialogueCatalog.VoGlob07Derrota, 5.8f),
        };

        // ============================================================ BOSS 5 — VAEL (DESPEDIDA DE DERROTA)

        public static readonly List<VaelMoraLine> CenaVaelDerrotaLines = new List<VaelMoraLine>
        {
            BossL("vaelmora.vael.derrota", BossDialogueCatalog.VoVael07Derrota, 5.5f),
        };

        public static readonly VaelMoraScene Cena6Portao = new VaelMoraScene
        {
            Id = "vaelmora.cena6", TitlePt = "Abertura do Portão de Luz", TitleEn = "Opening the Gate of Light",
            StagePt = "As três chaves encaixam. As linhas douradas percorrem as quatro pontes e o arco central explode em luz calma, sem fúria.",
            StageEn = "The three keys lock in. Golden lines run across the four bridges and the central arch bursts into calm light, without fury.",
            Lines = {
                L("vaelmora.cena6.01", Valerius, "ajusta a empunhadura, voz baixa e firme", "Sem mapa do lado de lá. Respirem fundo antes de sacar.", "No map on the other side. Take a deep breath before you draw.", dirEn: "adjusts his grip, voice low and steady"),
                L("vaelmora.cena6.02", Aurelia, "", "Se o Guardião do Cristal for metade do tamanho dos três que a gente acabou de conhecer, eu voto por negociar primeiro dessa vez.", "If the Crystal Guardian is half the size of the three we just met, I vote we negotiate first this time."),
                L("vaelmora.cena6.03", Portador, "olha uma última vez para a Clareira, o Covil e o Rio", "Ele não vai negociar. Mas a gente não entrou sozinho nesse planeta. Vamos.", "He won't negotiate. But we didn't come to this planet alone. Let's go.", dirEn: "casts one last glance toward the Glade, the Lair, and the River"),
            }
        };

        public static readonly VaelMoraScene Cena7VitoriaVael = new VaelMoraScene
        {
            Id = "vaelmora.cena7", TitlePt = "Libertação de Vael — Fragmento da Chama Solar", TitleEn = "Liberation of Vael — Solar Flame Fragment",
            StagePt = "Os anéis da mandala silenciam sob o céu cósmico aberto. A armadura temporal de Vael se desfaz em centelhas douradas, revelando o Fragmento 2/7 — Cristal da Chama Solar — pulsando no centro do estrado.",
            StageEn = "The mandala rings fall quiet beneath the open cosmic sky. Vael's temporal armor dissolves into golden embers, revealing Fragment 2/7 — Solar Flame Crystal — pulsing at the center of the dais.",
            Lines = {
                L("vaelmora.cena7.01", Aurelia, "abaixa a lança solar, respirando fundo diante do cristal flamejante", "Ele não lutava por malícia… ele estava preso no próprio juramento, repetindo o último dia de ANU há milênios.", "He wasn't fighting out of malice… he was trapped in his own oath, replaying ANU's final day for millennia.", dirEn: "lowers her solar spear, catching her breath before the blazing crystal"),
                L("vaelmora.cena7.02", Valerius, "embainha a espada em saudação silenciosa ao guardião caído", "Que o tempo dele finalmente descanse. O segundo fragmento respondeu à Espada do Destino — Vael-Mora está livre do bloqueio temporal.", "May his time finally rest. The second fragment has answered the Sword of Destiny — Vael-Mora is free of the temporal lock.", dirEn: "sheathes his blade in silent salute to the fallen guardian"),
                L("vaelmora.cena7.03", Portador, "ergue o Cristal da Chama Solar enquanto um portal dourado se abre para a Nave-Mãe", "Dois de sete. O cristal está conosco e o sinal real aponta para além de Vael-Mora. Vamos voltar à Nave-Mãe e traçar o próximo salto.", "Two of seven. The crystal is ours and the royal signal points beyond Vael-Mora. Let's return to the MotherShip and chart our next jump.", dirEn: "raises the Solar Flame Crystal as a golden portal opens toward the MotherShip"),
            }
        };

        public static readonly VaelMoraBanter[] Banters =
        {
            new VaelMoraBanter { Id = "vaelmora.banter.bosque_a", Trigger = BanterTrigger.BosqueDeVidro, Lines = {
                L("vaelmora.banter.bosque.01", Aurelia, "", "Já repararam que quando o vento passa nessas árvores parece um monte de taça batendo? Dá vontade de andar na ponta do pé.", "Have you noticed that when the wind blows through these trees it sounds like a bunch of glasses clinking? Makes me want to tiptoe."),
                L("vaelmora.banter.bosque.02", Valerius, "", "Ande mesmo. Vidro quebrado entrega nossa posição a cem metros.", "Then do. Broken glass gives away our position from a hundred meters.") } },
            new VaelMoraBanter { Id = "vaelmora.banter.bosque_b", Trigger = BanterTrigger.BosqueDeVidro, Lines = {
                L("vaelmora.banter.bosque.03", Valerius, "", "Cuidado com as raízes lá em cima. Excelente ponto de emboscada… pra nós ou pra eles.", "Watch the roots up there. Excellent ambush spot… for us or for them."),
                L("vaelmora.banter.bosque.04", Portador, "", "Se a gente subir primeiro, o problema muda de lado.", "If we climb first, the problem switches sides.") } },
            new VaelMoraBanter { Id = "vaelmora.banter.pontes_a", Trigger = BanterTrigger.PontesSobreORio, Lines = {
                L("vaelmora.banter.pontes.01", Valerius, "", "Uma gota desse vapor já tirou o verniz da minha greva esquerda. Levei três semanas polindo isso.", "A single drop of this vapor already stripped the varnish off my left greave. I spent three weeks polishing that."),
                L("vaelmora.banter.pontes.02", Aurelia, "", "Relaxa, Valerius. Ácido verde dá um toque moderno. Ninguém usa aço polido nessa estação.", "Relax, Valerius. Green acid gives it a modern touch. Nobody wears polished steel this season.") } },
            new VaelMoraBanter { Id = "vaelmora.banter.pontes_b", Trigger = BanterTrigger.PontesSobreORio, Lines = {
                L("vaelmora.banter.pontes.03", Aurelia, "", "Curiosidade mórbida: se alguém cair aí, quanto tempo dura?", "Morbid curiosity: if someone falls in there, how long do they last?"),
                L("vaelmora.banter.pontes.04", Valerius, "", "Menos tempo do que você levou pra fazer a pergunta. Continue andando no meio da ponte.", "Less time than it took you to ask. Keep walking in the middle of the bridge.") } },
            new VaelMoraBanter { Id = "vaelmora.banter.ruinas", Trigger = BanterTrigger.RuinasAfundadas, Lines = {
                L("vaelmora.banter.ruinas.01", Aurelia, "", "Olha o tamanho dessas colunas… eu cresci ouvindo histórias de ANU, mas ver pedra de verdade no chão bate diferente.", "Look at the size of these columns… I grew up hearing stories about ANU, but seeing real stone on the ground hits different."),
                L("vaelmora.banter.ruinas.02", Portador, "", "Pedra não mente. O que quer que tenha derrubado isso veio de cima — e veio rápido.", "Stone doesn't lie. Whatever brought this down came from above — and it came fast."),
                L("vaelmora.banter.ruinas.03", Valerius, "", "Alguém já revirou esses escombros antes de nós. Pegadas de bota pesada, padrão militar… mas sem marca de combate. Estavam procurando algo específico.", "Someone already went through this rubble before us. Heavy boot prints, military pattern… but no sign of combat. They were looking for something specific.", 5.5f) } },
            new VaelMoraBanter { Id = "vaelmora.banter.tempo", Trigger = BanterTrigger.TrocasDeTempoSeguidas, Lines = {
                L("vaelmora.banter.tempo.01", Aurelia, "", "Tá, tá, chega de piscar no tempo por dois segundos! Meu estômago ficou no Passado e meu café da manhã ficou no Presente.", "Okay, okay, enough blinking through time for two seconds! My stomach stayed in the Past and my breakfast stayed in the Present."),
                L("vaelmora.banter.tempo.02", Portador, "", "Aguenta mais um salto que a gente sai daqui.", "Hang on for one more jump and we're out of here."),
                L("vaelmora.banter.tempo.03", Valerius, "pausa seca", "Eu prefiro enfrentar dez drones do que essa sensação de cair parado.", "I'd rather face ten drones than this feeling of falling while standing still.", dirEn: "dry pause") } },
            new VaelMoraBanter { Id = "vaelmora.banter.acido_imune", Trigger = BanterTrigger.EntrouNoAcidoImune, Lines = {
                L("vaelmora.banter.acido.01", Aurelia, "", "Olha minha bota! Eu tô literalmente pisando em ácido fervendo e tá só… morno? Tipo banho de rio?", "Look at my boot! I'm literally standing in boiling acid and it's just… lukewarm? Like a river bath?"),
                L("vaelmora.banter.acido.02", Valerius, "", "Não confie cegamente em bênção de serpente. Se começar a formigar, a gente sai correndo.", "Don't blindly trust a serpent's blessing. If it starts tingling, we run."),
                L("vaelmora.banter.acido.03", Aurelia, "", "Você é a alma da festa, sabia?", "You're the life of the party, you know that?", 3f) } },
            new VaelMoraBanter { Id = "vaelmora.banter.idle_a", Trigger = BanterTrigger.ParadoTempoDemais, Lines = {
                L("vaelmora.banter.idle.01", Aurelia, "", "A gente tá apreciando a paisagem tóxica ou você esqueceu onde estacionou a nave?", "Are we admiring the toxic scenery or did you forget where you parked the ship?") } },
            new VaelMoraBanter { Id = "vaelmora.banter.idle_b", Trigger = BanterTrigger.ParadoTempoDemais, Lines = {
                L("vaelmora.banter.idle.02", Valerius, "", "Silêncio bom. Mas patrulha inimiga não costuma respeitar pausa pro descanso.", "Nice silence. But enemy patrols don't usually respect a rest break.") } },
        };

        public static IEnumerable<VaelMoraScene> AllScenes()
        {
            yield return Cena1Chegada; yield return CenaEncontroAurelia; yield return CenaChegadaPortao; yield return Cena2PrimeiraTroca; yield return Cena3GiganteArvore;
            yield return Cena4Serpente; yield return Cena5Slime; yield return Cena6Portao; yield return Cena7VitoriaVael;
        }

        public static IEnumerable<VaelMoraLine> AllLines()
        {
            foreach (var s in AllScenes()) { foreach (var l in s.Lines) yield return l; foreach (var l in s.OutroLines) yield return l; }
            foreach (var b in Banters) foreach (var l in b.Lines) yield return l;
        }

        // Falas de sistema/HUD (PT + EN) usadas pela apresentação
        public static readonly Dictionary<string, (string pt, string en)> Ui = new Dictionary<string, (string, string)>
        {
            ["vaelmora.ui.scanner"] = ("Ativar Scanner Outpost", "Activate Scanner Outpost"),
            ["vaelmora.ui.scanner_done"] = ("Scanner ativo: marcadores e rotas ocultas revelados no mapa.", "Scanner online: markers and hidden routes revealed on the map."),
            ["vaelmora.ui.rest"] = ("Descansar / ajustar equipamento", "Rest / adjust equipment"),
            ["vaelmora.ui.checkpoint"] = ("Ativar Checkpoint", "Activate Checkpoint"),
            ["vaelmora.ui.checkpoint_saved"] = ("Ponto de Controle ativado · Save & HP/MP restaurados!", "Checkpoint activated · Saved & HP/MP restored!"),
            ["vaelmora.ui.crystal"] = ("Coletar Cristal Ciano", "Collect Cyan Crystal"),
            ["vaelmora.ui.ring_awake"] = ("O Anel Dimensional entrou em ressonância. [U] Alternância Temporal liberada.", "The Dimensional Ring resonates. [U] Time Shift unlocked."),
            ["vaelmora.ui.shift_denied"] = ("A outra realidade está ocupada aqui — mova-se um pouco.", "The other reality is occupied here — move a little."),
            ["vaelmora.ui.acid_death"] = ("O ácido de Vael-Mora dissolve tudo. Sem a Pele de Névoa da Serpente, não há como atravessar.", "Vael-Mora's acid dissolves everything. Without the Serpent's Mist Skin, there's no way across."),
            ["vaelmora.ui.dive"] = ("Mergulhar", "Dive"),
            ["vaelmora.ui.dive_locked"] = ("O rio mata em segundos. Fale com a Serpente de 3 Cabeças primeiro.", "The river kills in seconds. Deal with the Three-Headed Serpent first."),
            ["vaelmora.ui.anchor"] = ("Âncora de Luz: grupo curado e ponto de retorno salvo.", "Light Anchor: party healed and respawn point saved."),
            ["vaelmora.ui.chest"] = ("Abrir Baú de Relíquia", "Open Relic Chest"),
            ["vaelmora.ui.skill_locked"] = ("Habilidade ainda bloqueada.", "Skill still locked."),
            ["vaelmora.ui.no_mp"] = ("Mana insuficiente.", "Not enough mana."),
            ["vaelmora.ui.guardian_stage2"] = ("O Guardião se fragmenta — fúria cristalina!", "The Guardian fractures — crystalline fury!"),
            ["vaelmora.ui.guardian_shield_broken"] = ("Escudo do Guardião rompido — ataque agora!", "Guardian's shield broken — strike now!"),
            ["vaelmora.ui.guardian_defeated"] = ("O Guardião do Cristal cai em silêncio.", "The Crystal Guardian falls silent."),
            ["vaelmora.ui.ring_cooldown"] = ("O Anel ainda está recarregando.", "The Ring is still recharging."),
            ["vaelmora.ui.ring_slow"] = ("Anel: o tempo do Guardião desacelera (recarga {0}s).", "Ring: the Guardian's time slows (cooldown {0}s)."),
            ["vaelmora.ui.amulet_equipped"] = ("Amuleto da Corrente Abissal equipado: nado +15%, recarga do Anel −10%.", "Abyssal Current Amulet equipped: swim +15%, Ring cooldown −10%."),
            ["vaelmora.ui.amulet_in_bag"] = ("Amuleto guardado na bolsa — equipe no slot de Colar para nado +15% e recarga do Anel −10%.", "Amulet stored in your bag — equip it in the Necklace slot for +15% swim and −10% Ring cooldown."),
            ["vaelmora.ui.wall"] = ("Parede de cristal rachada — só cede a golpes pesados.", "Cracked crystal wall — only heavy blows break it."),
            ["vaelmora.ui.key_insert"] = ("Encaixar chave", "Insert key"),
            ["vaelmora.ui.key_examine"] = ("Examinar Fechadura do Portão ({0}/3 Chaves)", "Inspect Gate Lock ({0}/3 Keys)"),
            ["vaelmora.ui.gate_sealed_toast"] = ("Portão de Luz selado ({0}/3 Chaves) — conquiste as Chaves dos Guardiões marcados no mapa!", "Gate of Light sealed ({0}/3 Keys) — claim the Keys from the Guardians marked on the map!"),
            ["vaelmora.ui.gate_bosses_marked"] = ("OBJETIVO ATUALIZADO · Árvore Ancestral (Oeste) e Serpente Cósmica (Nordeste) marcados no mapa!", "OBJECTIVE UPDATED · Ancestral Tree (West) and Cosmic Serpent (Northeast) marked on the map!"),
            ["vaelmora.ui.gate_open"] = ("Entrar no Portão de Luz", "Enter the Gate of Light"),
            ["vaelmora.ui.inscription"] = ("Ler inscrição", "Read inscription"),
            ["vaelmora.ui.purify"] = ("Purificar bolsa de ácido (segure [F])", "Purify acid pocket (hold [F])"),
            ["vaelmora.ui.talk_tree"] = ("Falar com a Árvore Ancestral", "Speak with the Ancestral Tree"),
            ["vaelmora.ui.talk_serpent"] = ("Aproximar-se do altar de julgamento", "Approach the judgment altar"),
            ["vaelmora.ui.chain"] = ("Valerius: golpe de postura na Corrente", "Valerius: posture strike on the Chain"),
            ["vaelmora.ui.prism"] = ("Aurelia: canalizar o feixe solar", "Aurelia: channel the sunbeam"),
            ["vaelmora.ui.lock3"] = ("Golpe final na terceira trava!", "Final strike on the third lock!"),
            ["vaelmora.ui.fake_strike"] = ("Fique calmo.", "Stay calm."),
            ["vaelmora.ui.tribunal_fail"] = ("A Serpente perdeu a paciência!", "The Serpent has lost its patience!"),
            // --- sistema / HUD (Presentation) ---
            ["vaelmora.ui.tactical_pause"] = ("PAUSA TÁTICA  [Z]", "TACTICAL PAUSE  [Z]"),
            ["vaelmora.ui.fall_death"] = ("A ravina não perdoa.", "The ravine shows no mercy."),
            ["vaelmora.ui.party_down"] = ("O grupo caiu. Voltando ao último ponto seguro…", "The party fell. Returning to the last safe point…"),
            ["vaelmora.ui.rested"] = ("Grupo descansado. Ponto de retorno salvo.", "Party rested. Respawn point saved."),
            ["vaelmora.ui.potion"] = ("Poção usada. Restam {0}.", "Potion used. {0} left."),
            ["vaelmora.ui.potions"] = ("Poções:", "Potions:"),
            ["vaelmora.ui.keys"] = ("Chaves:", "Keys:"),
            ["vaelmora.ui.inserted"] = ("no Portão", "in the Gate"),
            ["vaelmora.ui.layer_past"] = ("Passado", "Past"),
            ["vaelmora.ui.layer_present"] = ("Presente", "Present"),
            ["vaelmora.ui.immunity"] = ("Pele de Névoa (imune ao ácido)", "Mist Skin (acid immune)"),
            ["vaelmora.ui.memory"] = ("Memória Intacta de ANU", "Intact Memory of ANU"),
            ["vaelmora.ui.inscription_speaker"] = ("Inscrição de ANU", "ANU Inscription"),
            ["vaelmora.ui.prism_rotate"] = ("Girar prisma", "Rotate prism"),
            ["vaelmora.ui.prism_progress"] = ("Feixe alinhado em {0}/3 prismas.", "Beam aligned on {0}/3 prisms."),
            ["vaelmora.ui.prism_solved"] = ("O feixe atravessa os três prismas — o selo do baú se abre.", "The beam crosses all three prisms — the chest seal opens."),
            ["vaelmora.ui.chest_sealed_prism"] = ("Selado por luz. Alinhe os prismas.", "Sealed by light. Align the prisms."),
            ["vaelmora.ui.chest_hidden"] = ("Algo brilha dentro do tronco… o Scanner ajudaria a achar a abertura.", "Something glows inside the trunk… the Scanner would help find the opening."),
            ["vaelmora.ui.anchor_use"] = ("Tocar a Âncora de Luz", "Touch the Light Anchor"),
            ["vaelmora.ui.surface_return"] = ("Voltar à superfície", "Return to the surface"),
            ["vaelmora.ui.ring_dormant"] = ("O Anel está frio. Talvez desperte perto do Templo.", "The Ring is cold. Maybe it wakes near the Temple."),
            ["vaelmora.ui.ring_outside"] = ("O Anel só ressoa dentro da Sala dos Dois Tempos.", "The Ring only resonates inside the Hall of Two Times."),
            ["vaelmora.ui.shift_nudged"] = ("Alguém foi deslocado para o ponto firme mais próximo.", "Someone was nudged to the nearest solid spot."),
            ["vaelmora.ui.barrier"] = ("Barreira de energia ativa no Passado. No Presente ela está morta…", "Energy barrier active in the Past. In the Present it's dead…"),
            ["vaelmora.ui.chain_go"] = ("Valerius vai até a Corrente.", "Valerius heads to the Chain."),
            ["vaelmora.ui.prism_go"] = ("Aurelia vai até o pedestal do prisma. Fiquem nas lajes altas!", "Aurelia heads to the prism pedestal. Stay on the high slabs!"),
            ["vaelmora.ui.prism_channel"] = ("Aurelia canalizando o feixe solar", "Aurelia channeling the sunbeam"),
            ["vaelmora.ui.lock1_done"] = ("Trava 1 quebrada — a Corrente cede no Passado.", "Lock 1 broken — the Chain gives way in the Past."),
            ["vaelmora.ui.lock2_done"] = ("Trava 2 sobrecarregada pelo sol do Presente.", "Lock 2 overloaded by the Present's sun."),
            ["vaelmora.ui.lock2_interrupted"] = ("A canalização foi interrompida.", "The channel was interrupted."),
            ["vaelmora.ui.wave_incoming"] = ("Onda de ácido! Troque de tempo NO ÚLTIMO INSTANTE [U]", "Acid wave! Shift time AT THE LAST MOMENT [U]"),
            ["vaelmora.ui.ring_incoming"] = ("Anel de choque! Troque de tempo NO ÚLTIMO INSTANTE [U]", "Shock ring! Shift time AT THE LAST MOMENT [U]"),
            ["vaelmora.ui.dodge_ok"] = ("Esquiva temporal perfeita!", "Perfect time dodge!"),
            ["vaelmora.ui.lock3_exposed"] = ("A terceira trava está exposta — ATAQUE!", "The third lock is exposed — STRIKE!"),
            ["vaelmora.ui.memory_absorbed"] = ("Memória Intacta de ANU absorvida pelo Anel", "Intact Memory of ANU absorbed by the Ring"),
            ["vaelmora.ui.east_bridge"] = ("Uma ponte de pedra antiga desliza do muro leste: atalho para o Covil.", "An ancient stone bridge slides out of the east wall: shortcut to the Lair."),
            ["vaelmora.ui.sentinels"] = ("O estrondo atraiu as Sentinelas de Cristal!", "The crash drew the Crystal Sentinels!"),
            ["vaelmora.ui.snared"] = ("Raízes prenderam suas pernas!", "Roots snared your legs!"),
            ["vaelmora.ui.tree_angry"] = ("Você golpeou a Árvore Ancestral — a trégua acabou!", "You struck the Ancestral Tree — the truce is over!"),
            ["vaelmora.ui.tree_no_crystal"] = ("Sem o Cristal da Gênese Viva, a Árvore Ancestral não reconhece a centelha.", "Without the Living Genesis Crystal, the Ancestral Tree does not recognize the spark."),
            ["vaelmora.ui.tree_quest"] = ("Purifique os 3 focos de ácido nas raízes — sem golpear a Árvore Ancestral.", "Purify the 3 acid pockets in the roots — without striking the Ancestral Tree."),
            ["vaelmora.ui.tree_pockets_left"] = ("Faltam {0} focos de ácido.", "{0} acid pockets left."),
            ["vaelmora.ui.tree_return"] = ("Os 3 focos estão limpos. Volte à Árvore Ancestral.", "All 3 pockets are clean. Return to the Ancestral Tree."),
            ["vaelmora.ui.purifying"] = ("Purificando…", "Purifying…"),
            ["vaelmora.ui.key1"] = ("Chave 1 obtida", "Key 1 obtained"),
            ["vaelmora.ui.key2_immunity"] = ("Chave 2 + Pele de Névoa (imunidade ácida)", "Key 2 + Mist Skin (acid immunity)"),
            ["vaelmora.ui.key3"] = ("Chave 3 obtida", "Key 3 obtained"),
            ["vaelmora.ui.serpent_fight"] = ("A Serpente Cósmica desperta para a luta!", "The Cosmic Serpent rises to fight!"),
            ["vaelmora.ui.tribunal_round"] = ("Tribunal das Três Cabeças — rodada {0}/{1}", "Tribunal of the Three Heads — round {0}/{1}"),
            ["vaelmora.ui.fail.nenhum"] = ("", ""),
            ["vaelmora.ui.fail.respostaerrada"] = ("Resposta errada.", "Wrong answer."),
            ["vaelmora.ui.fail.incoerente"] = ("Incoerente com o que você disse antes.", "Inconsistent with what you said before."),
            ["vaelmora.ui.fail.tempoesgotado"] = ("O silêncio também é resposta.", "Silence is an answer too."),
            ["vaelmora.ui.fail.hostilidadenofalsobote"] = ("Você ergueu a arma no falso bote.", "You raised your weapon at the feint."),
            ["vaelmora.ui.fail.prerequisitoocultoausente"] = ("Faltava conhecimento: a Memória do Templo e as inscrições das Ruínas.", "You lacked knowledge: the Temple's Memory and the Ruins' inscriptions."),
            ["vaelmora.ui.diving"] = ("Mergulhando…", "Diving…"),
            ["vaelmora.ui.abyss_title"] = ("Labirinto do Abismo Ácido", "Acid Abyss Labyrinth"),
            ["vaelmora.ui.abyss_controls"] = ("WASD: Nadar | Shift/Alt: Braçada (esquiva) | Espaço/Clique: Atacar | F: Interagir | Ctrl/Botão Dir.: Câmera", "WASD: Swim | Shift/Alt: Stroke (dodge) | Space/Click: Attack | F: Interact | Ctrl/Right-Drag: Camera"),
            ["vaelmora.ui.wall_hit"] = ("A parede racha ({0}/{1}).", "The wall cracks ({0}/{1})."),
            ["vaelmora.ui.wall_broken"] = ("A parede de cristal desaba — um bolsão secreto!", "The crystal wall collapses — a secret pocket!"),
            ["vaelmora.ui.slime_hint"] = ("Golpeie ou pressione [F] em cada cristal no VALE do pulso (quando Glob encolhe) para acalmá-lo, ou ataque seu núcleo para lutar.", "Strike or press [F] on each crystal in the pulse's TROUGH (when Glob shrinks) to soothe him, or attack his core to fight."),
            ["vaelmora.ui.slime_crystal_prompt"] = ("[Espaço/F] perto de um cristal, no vale do pulso", "[Space/F] near a crystal, in the pulse trough"),
            ["vaelmora.ui.crystal_stable"] = ("Cristal estabilizado!", "Crystal stabilized!"),
            ["vaelmora.ui.crystal_offphase"] = ("Fora de fase — espere o vale do pulso.", "Out of phase — wait for the pulse trough."),
            ["vaelmora.ui.crystals_stable"] = ("Cristais estabilizados", "Crystals stabilized"),
            ["vaelmora.ui.slime_angry"] = ("Você provocou Glob — o Grande Comedor ataca!", "You provoked Glob — the Great Devourer attacks!"),
            ["vaelmora.ui.bubble_return"] = ("A bolha de pressão leva o grupo de volta à superfície…", "The pressure bubble carries the party back to the surface…"),
            ["vaelmora.ui.gate_opened"] = ("O Portão de Luz está aberto", "The Gate of Light is open"),
            ["vaelmora.ui.crystal_guardian"] = ("VAEL — O MESTRE DO TEMPO", "VAEL — MASTER OF TIME"),
            ["vaelmora.ui.mod_roots"] = ("Raízes da Árvore Ancestral: cobertura e cura", "Ancestral Tree's roots: cover and healing"),
            ["vaelmora.ui.mod_ring"] = ("Anel Temporal recarrega 30% mais rápido", "Time Ring recharges 30% faster"),
            ["vaelmora.ui.mod_acid_wave"] = ("Onda ácida de Glob dissolve o escudo do Guardião", "Glob's acid wave dissolves the Guardian's shield"),
            ["vaelmora.ui.talk_aurelia"] = ("Falar com Aurelia Solis", "Speak with Aurelia Solis"),
            ["vaelmora.ui.aurelia_joined"] = ("Aurelia Solis juntou-se ao grupo!", "Aurelia Solis joined the party!"),
            ["vaelmora.ui.need_aurelia_prism"] = ("Este prisma exige luz solar — encontre Aurelia Solis antes da Ponte Sul.", "This prism requires solar light — find Aurelia Solis before the South Bridge."),
            ["vaelmora.obj.scanner"] = ("Ative o Scanner Outpost na Margem dos Destroços.", "Activate the Scanner Outpost at the Wreckage Shore."),
            ["vaelmora.obj.find_aurelia"] = ("• Avance para o norte até antes da Ponte Sul: investigue o sinal solar (Aurelia Solis)", "• Head north before the South Bridge: investigate the solar signal (Aurelia Solis)"),
            ["vaelmora.obj.reach_gate"] = ("• Atravesse a Ponte Sul até o Portão de Luz (centro do mapa) para examinar os 3 selos", "• Cross the South Bridge to the Gate of Light (map center) to inspect the 3 seals"),
            ["vaelmora.obj.temple"] = ("• Templo do Pêndulo (norte): resolva a Sala dos Dois Tempos", "• Temple of the Pendulum (north): solve the Hall of Two Times"),
            ["vaelmora.obj.tree"] = ("• [BOSS 1] Clareira de Vidro (oeste): Árvore Ancestral (1ª Chave)", "• [BOSS 1] Glass Glade (west): Ancestral Tree (1st Key)"),
            ["vaelmora.obj.serpent"] = ("• [BOSS 2] Falésia da Serpente (nordeste): Serpente Cósmica (2ª Chave + Pele de Névoa)", "• [BOSS 2] Serpent's Cliff (northeast): Cosmic Serpent (2nd Key + Mist Skin)"),
            ["vaelmora.obj.abyss"] = ("• [BOSS 3] Abismo do Glob (sudeste): mergulhe — Glob, o Grande Comedor (3ª Chave)", "• [BOSS 3] Glob's Abyss (southeast): dive — Glob, the Great Devourer (3rd Key)"),
            ["vaelmora.obj.insert_keys"] = ("Encaixe as 3 chaves no Portão de Luz (centro).", "Insert the 3 keys into the Gate of Light (center)."),
            ["vaelmora.obj.enter_gate"] = ("Entre no Portão de Luz.", "Enter the Gate of Light."),
            ["vaelmora.obj.slime"] = ("Atravesse o labirinto até a câmara de Glob, o Grande Comedor (à direita).", "Cross the labyrinth to Glob, the Great Devourer's chamber (to the right)."),
            ["vaelmora.obj.return_surface"] = ("A bolha de pressão vai levá-los de volta.", "The pressure bubble will take you back."),
            ["vaelmora.ui.board_ship"] = ("Voltar para a Nave-Mãe", "Return to the MotherShip"),
            ["vaelmora.ui.arena_return_portal"] = ("Retornar à Nave-Mãe (Capítulo II Concluído)", "Return to MotherShip (Chapter II Complete)"),
            ["vaelmora.ui.chapter2_complete"] = ("CAPÍTULO II CONCLUÍDO · FRAGMENTO 2/7 — CRISTAL DA CHAMA SOLAR", "CHAPTER II COMPLETE · FRAGMENT 2/7 — SOLAR FLAME CRYSTAL"),
            ["vaelmora.ui.returning_mothership"] = ("Embarcando na Nave-Mãe… progresso salvo.", "Boarding the MotherShip… progress saved."),
            ["vaelmora.obj.vael_defeated"] = ("Vael libertado! Retorne à Nave-Mãe (Portal de Extração ou Nave na Margem) — Nova Missão: Falar com o Anão (Deck 2), abrir o Shopping de Itens e aprender a Forja.", "Vael liberated! Return to the MotherShip (Extraction Portal or Ship at the Shore) — New Mission: Talk to the Dwarf (Deck 2), open the Item Shop and learn the Forge."),
        };

        public static string UiText(string key, GameLanguage lang) => Ui.TryGetValue(key, out var v) ? LocalizationCatalog.T(v.pt, v.en, lang) : key;
    }
}
