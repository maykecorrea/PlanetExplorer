using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    public enum SerpentHead { Passado = 0, Presente = 1, Futuro = 2 }

    public enum TribunalPhase
    {
        NaoIniciado = 0,
        Pergunta = 1,
        FalsoBote = 2,
        Aprovado = 3,
        Reprovado = 4   // luta começa com a Serpente agressiva
    }

    public enum TribunalFailReason { Nenhum = 0, RespostaErrada = 1, Incoerente = 2, TempoEsgotado = 3, HostilidadeNoFalsoBote = 4, PreRequisitoOcultoAusente = 5 }

    public sealed class TribunalOption
    {
        public string Id;
        public string TextPt;
        public string TextEn;
        public bool Correct;
        /// <summary>Tag de postura gravada pela resposta (a Cabeça do Futuro cruza com elas).</summary>
        public string StanceTag;
        /// <summary>Só aparece com este pré-requisito oculto ("memoria" ou "inscricoes").</summary>
        public string RequiresHidden;
        /// <summary>Se não vazio: só é correta quando a tag existir nas respostas anteriores (coerência).</summary>
        public string RequiresPriorStance;
    }

    public sealed class TribunalRound
    {
        public int Index;
        public SerpentHead Head;
        public string Key;
        public string QuestionPt;
        public string QuestionEn;
        public TribunalOption[] Options;
    }

    /// <summary>
    /// Tribunal das Três Cabeças (Pass 2): 5 rodadas, difícil mas JUSTO.
    /// Pré-requisitos ocultos: Memória Intacta de ANU (Templo) + ≥2 inscrições lidas nas Ruínas Afundadas.
    /// Passado = respeito histórico; Presente = realismo/coragem (pacifismo hipócrita reprova); Futuro = coerência.
    /// Cronômetro de tensão por pergunta (14 s). Falso bote da Cabeça do Presente após a 2ª rodada:
    /// qualquer input de ataque/defesa = hostilidade → luta. Ficar calmo passa.
    /// TEXTOS DAS PERGUNTAS = RASCUNHO para aprovação do Mayke (o doc não traz as perguntas).
    /// </summary>
    public sealed class SerpentTribunal
    {
        public const float QuestionSeconds = 14f;
        public const float FakeStrikeSeconds = 2.2f;
        public const int RequiredInscriptions = 2;
        public const int FakeStrikeAfterRound = 1; // depois da rodada de índice 1 (2ª pergunta)

        public static readonly string[] RuinsInscriptionIds = { "insc_ruinas_corte", "insc_ruinas_tres_vozes", "insc_ruinas_rio_escudo" };

        public TribunalPhase Phase { get; private set; } = TribunalPhase.NaoIniciado;
        public TribunalFailReason FailReason { get; private set; }
        public int RoundIndex { get; private set; }
        public float TimeRemaining { get; private set; }
        public float FakeStrikeRemaining { get; private set; }
        public bool HasMemory { get; private set; }
        public int InscriptionsRead { get; private set; }
        public readonly List<string> Stances = new List<string>();
        public readonly List<TribunalRound> Rounds = BuildRounds();
        private bool _fakeStrikeDone;

        public TribunalRound CurrentRound => Phase == TribunalPhase.Pergunta && RoundIndex < Rounds.Count ? Rounds[RoundIndex] : null;

        public void Begin(bool hasMemoriaIntacta, int inscriptionsRead)
        {
            HasMemory = hasMemoriaIntacta;
            InscriptionsRead = inscriptionsRead;
            Stances.Clear();
            RoundIndex = 0;
            _fakeStrikeDone = false;
            FailReason = TribunalFailReason.Nenhum;
            Phase = TribunalPhase.Pergunta;
            TimeRemaining = QuestionSeconds;
        }

        public bool IsOptionVisible(TribunalOption o)
        {
            if (string.IsNullOrEmpty(o.RequiresHidden)) return true;
            if (o.RequiresHidden == "memoria") return HasMemory;
            if (o.RequiresHidden == "inscricoes") return InscriptionsRead >= RequiredInscriptions;
            return false;
        }

        public List<TribunalOption> VisibleOptions()
        {
            var list = new List<TribunalOption>();
            var r = CurrentRound;
            if (r == null) return list;
            foreach (var o in r.Options) if (IsOptionVisible(o)) list.Add(o);
            return list;
        }

        /// <summary>Existe resposta certa visível nesta rodada? (sem os pré-requisitos ocultos: não → reprova inevitável).</summary>
        public bool CurrentRoundHasReachableCorrect()
        {
            foreach (var o in VisibleOptions()) if (o.Correct) return true;
            return false;
        }

        public bool Answer(string optionId)
        {
            var r = CurrentRound;
            if (r == null) return false;
            TribunalOption chosen = null;
            foreach (var o in r.Options) if (o.Id == optionId && IsOptionVisible(o)) chosen = o;
            if (chosen == null) return false;

            if (!chosen.Correct)
            {
                bool hiddenMissing = !CurrentRoundHasReachableCorrect();
                Fail(hiddenMissing ? TribunalFailReason.PreRequisitoOcultoAusente : TribunalFailReason.RespostaErrada);
                return true;
            }
            if (!string.IsNullOrEmpty(chosen.RequiresPriorStance) && !Stances.Contains(chosen.RequiresPriorStance))
            {
                Fail(TribunalFailReason.Incoerente);
                return true;
            }
            if (!string.IsNullOrEmpty(chosen.StanceTag)) Stances.Add(chosen.StanceTag);

            if (RoundIndex == FakeStrikeAfterRound && !_fakeStrikeDone)
            {
                _fakeStrikeDone = true;
                Phase = TribunalPhase.FalsoBote;
                FakeStrikeRemaining = FakeStrikeSeconds;
                RoundIndex++;
                return true;
            }
            Advance();
            return true;
        }

        /// <summary>Durante o falso bote: o jogador apertou ataque/esquiva/defesa.</summary>
        public void ReportHostileInput()
        {
            if (Phase == TribunalPhase.FalsoBote) Fail(TribunalFailReason.HostilidadeNoFalsoBote);
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (Phase == TribunalPhase.Pergunta)
            {
                TimeRemaining -= dt;
                if (TimeRemaining <= 0f) Fail(TribunalFailReason.TempoEsgotado);
            }
            else if (Phase == TribunalPhase.FalsoBote)
            {
                FakeStrikeRemaining -= dt;
                if (FakeStrikeRemaining <= 0f) { Phase = TribunalPhase.Pergunta; TimeRemaining = QuestionSeconds; }
            }
        }

        private void Advance()
        {
            RoundIndex++;
            if (RoundIndex >= Rounds.Count) { Phase = TribunalPhase.Aprovado; return; }
            TimeRemaining = QuestionSeconds;
        }

        private void Fail(TribunalFailReason why)
        {
            FailReason = why;
            Phase = TribunalPhase.Reprovado;
        }

        private static TribunalOption O(string id, string pt, string en, bool ok, string tag = null, string hidden = null, string prior = null) =>
            new TribunalOption { Id = id, TextPt = pt, TextEn = en, Correct = ok, StanceTag = tag, RequiresHidden = hidden, RequiresPriorStance = prior };

        public static List<TribunalRound> BuildRounds()
        {
            return new List<TribunalRound>
            {
                new TribunalRound { Index = 0, Head = SerpentHead.Passado, Key = "vaelmora.tribunal.q1",
                    QuestionPt = "Vocês pisam nas pedras da velha corte. O que ANU é para vocês?",
                    QuestionEn = "You tread on the stones of the old court. What is ANU to you?",
                    Options = new[] {
                        O("q1_a", "Ruínas. O que importa é o fragmento.", "Ruins. The fragment is all that matters.", false),
                        O("q1_b", "Uma casa que caiu — e uma dívida que eu carrego no sangue.", "A house that fell — and a debt I carry in my blood.", true, "respeito"),
                        O("q1_c", "Um império que mereceu cair.", "An empire that deserved to fall.", false) } },
                new TribunalRound { Index = 1, Head = SerpentHead.Presente, Key = "vaelmora.tribunal.q2",
                    QuestionPt = "E se eu negar a chave? Vocês dão meia-volta?",
                    QuestionEn = "And if I deny you the key? Do you turn back?",
                    Options = new[] {
                        O("q2_a", "Nós nunca lutamos. Somos pacíficos.", "We never fight. We are peaceful.", false, "hipocrisia"),
                        O("q2_b", "Não. Pediríamos de novo — e, se não houvesse outro jeito, lutaríamos. Mas não é o que queremos.", "No. We would ask again — and if there were no other way, we would fight. But that is not what we want.", true, "coragem_honesta"),
                        O("q2_c", "Vamos embora e voltamos com um exército.", "We leave and come back with an army.", false),
                        O("q2_d", "Tomaríamos a chave agora mesmo.", "We would take the key right now.", false, "hostil") } },
                new TribunalRound { Index = 2, Head = SerpentHead.Futuro, Key = "vaelmora.tribunal.q3",
                    QuestionPt = "Você falou em lutar só se não houver outro jeito. Quando o Portão abrir e o Guardião do Cristal exigir sangue, o que fazem?",
                    QuestionEn = "You spoke of fighting only if there is no other way. When the Gate opens and the Crystal Guardian demands blood, what will you do?",
                    Options = new[] {
                        O("q3_a", "Lutamos — porque ele não vai deixar outra escolha. Do mesmo jeito que eu disse.", "We fight — because he will leave no other choice. Just as I said.", true, "coerente", null, "coragem_honesta"),
                        O("q3_b", "Fugimos. Nada vale uma vida.", "We run. Nothing is worth a life.", false),
                        O("q3_c", "Convencemos com palavras. Sempre.", "We persuade him with words. Always.", false) } },
                new TribunalRound { Index = 3, Head = SerpentHead.Passado, Key = "vaelmora.tribunal.q4",
                    QuestionPt = "Diga-me, então, por que o rio virou veneno.",
                    QuestionEn = "Then tell me why the river became poison.",
                    Options = new[] {
                        O("q4_a", "A Ordem Crepuscular envenenou a água.", "The Twilight Order poisoned the water.", false),
                        O("q4_b", "Foi castigo dos céus pela queda da corte.", "It was the heavens' punishment for the court's fall.", false),
                        O("q4_c", "Os sábios de ANU selaram o rio com ácido para barrar a Ordem. O escudo virou ferida.", "ANU's sages sealed the river with acid to bar the Order. The shield became a wound.", true, "historia", "inscricoes") } },
                new TribunalRound { Index = 4, Head = SerpentHead.Futuro, Key = "vaelmora.tribunal.q5",
                    QuestionPt = "Última pergunta. Vocês querem o trono vazio?",
                    QuestionEn = "Last question. Do you want the empty throne?",
                    Options = new[] {
                        O("q5_a", "Queremos reconstruir ANU exatamente como era.", "We want to rebuild ANU exactly as it was.", false),
                        O("q5_b", "O que queremos não importa.", "What we want does not matter.", false),
                        O("q5_c", "[Projetar a Memória Intacta de ANU pelo Anel]", "[Project the Intact Memory of ANU through the Ring]", true, "memoria", "memoria") } },
            };
        }

        /// <summary>Inscrições das Ruínas (dicas claras para o Tribunal). RASCUNHO para aprovação do Mayke.</summary>
        public static readonly (string id, string pt, string en)[] RuinsInscriptions =
        {
            ("insc_ruinas_corte", "\"A corte não caiu por espadas. Caiu quando quis esquecer. Quem honra a casa caída carrega a dívida — não o trono.\"", "\"The court did not fall to swords. It fell when it chose to forget. Whoever honors the fallen house carries the debt — not the throne.\""),
            ("insc_ruinas_tres_vozes", "\"Quem guarda o rio julga com três vozes: a que lembra, a que vê e a que pesa o amanhã. Mentir a uma é mentir às três; e quem diz que nunca empunhou a lâmina mente à que vê.\"", "\"The river's keeper judges with three voices: the one that remembers, the one that sees, and the one that weighs tomorrow. Lie to one and you lie to all three; whoever says they never raised a blade lies to the one that sees.\""),
            ("insc_ruinas_rio_escudo", "\"Quando a Ordem desceu, os sábios selaram a água com ácido. O veneno foi escudo antes de ser ferida.\"", "\"When the Order descended, the sages sealed the water with acid. The poison was a shield before it was a wound.\""),
        };
    }
}
