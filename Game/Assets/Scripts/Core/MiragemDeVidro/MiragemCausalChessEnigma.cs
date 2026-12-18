using System;

namespace PlanetDiscover.Core.MiragemDeVidro
{
    /// <summary>
    /// Enigma multi-etapa da 5ª Fase (Miragem de Vidro): Xadrez da Causalidade Invertida.
    /// As 3 peças monumentais (0 = Torre de Espelho, 1 = Bispo do Eco, 2 = Rainha de Vidro) devem ser
    /// movidas na ordem causal reversa [1 -> 0 -> 2] para espelhar o xeque-mate do Oráculo Silencioso.
    /// </summary>
    public sealed class MiragemCausalChessEnigma
    {
        public const int PieceCount = 3;
        public const string SolvedFlagId = "enigma_miragem_causal_chess";

        private static readonly int[] SolutionOrder = new int[] { 1, 0, 2 };

        private readonly bool[] _placed = new bool[PieceCount];

        public bool IsSolved { get; private set; }
        public int CurrentStep { get; private set; }
        public int BoardEntropy { get; private set; }
        public string CurrentHint { get; private set; }

        public int[] ExpectedSequence => new int[] { SolutionOrder[0], SolutionOrder[1], SolutionOrder[2] };
        public int NextExpectedStep => IsSolved || CurrentStep >= SolutionOrder.Length ? -1 : SolutionOrder[CurrentStep];

        public MiragemCausalChessEnigma()
        {
            Reset();
        }

        public bool IsPiecePlaced(int pieceIndex)
        {
            return pieceIndex >= 0 && pieceIndex < PieceCount && _placed[pieceIndex];
        }

        public bool TryMovePiece(int pieceIndex)
        {
            if (IsSolved)
            {
                CurrentHint = "Xeque-Mate Retroativo concluído — o Portal Espelhado do Labirinto está destrancado.";
                return false;
            }
            if (pieceIndex < 0 || pieceIndex >= PieceCount)
            {
                CurrentHint = "Peça inválida. Escolha 0 (Torre de Espelho), 1 (Bispo do Eco) ou 2 (Rainha de Vidro).";
                return false;
            }
            if (_placed[pieceIndex])
            {
                CurrentHint = $"A peça {pieceIndex} já está cravada no tabuleiro invertido.";
                return false;
            }

            int expected = SolutionOrder[CurrentStep];
            if (pieceIndex != expected)
            {
                ResetStateWithHint(
                    $"Paradoxo causal na peça {pieceIndex}! Inverta a jogada: Bispo do Eco (1) -> Torre de Espelho (0) -> Rainha de Vidro (2).");
                return false;
            }

            _placed[pieceIndex] = true;
            CurrentStep++;
            BoardEntropy = PieceCount - CurrentStep;

            if (CurrentStep == 1)
            {
                CurrentHint = "Bispo do Eco (1) selou a diagonal espelhada! Agora trave a coluna com a Torre de Espelho (0).";
            }
            else if (CurrentStep == 2)
            {
                CurrentHint = "Torre de Espelho (0) posicionada! Execute o Xeque-Mate Retroativo com a Rainha de Vidro (2).";
            }
            else
            {
                IsSolved = true;
                CurrentHint = "Xeque-Mate da Causalidade Invertida completo! A passagem para o Oráculo Silencioso abriu.";
            }

            return true;
        }

        public void Reset()
        {
            ResetStateWithHint(
                "Tabuleiro da Causalidade Invertida (entropia 3). Inicie o xeque-mate reverso movendo o Bispo do Eco (1).");
        }

        private void ResetStateWithHint(string hint)
        {
            IsSolved = false;
            CurrentStep = 0;
            BoardEntropy = PieceCount;
            for (int i = 0; i < PieceCount; i++) _placed[i] = false;
            CurrentHint = hint;
        }

        public string ToSaveString()
        {
            return string.Concat(
                "MCC1|",
                IsSolved ? "1" : "0", "|",
                CurrentStep.ToString(), "|",
                BoardEntropy.ToString(), "|",
                _placed[0] ? "1" : "0", _placed[1] ? "1" : "0", _placed[2] ? "1" : "0");
        }

        public static MiragemCausalChessEnigma FromSaveString(string raw)
        {
            var e = new MiragemCausalChessEnigma();
            if (string.IsNullOrWhiteSpace(raw)) return e;
            string[] parts = raw.Trim().Split('|');
            if (parts.Length < 5 || !string.Equals(parts[0], "MCC1", StringComparison.Ordinal))
                return e;

            bool solved = parts[1] == "1";
            int step;
            int entropy;
            if (!int.TryParse(parts[2], out step)) step = 0;
            if (!int.TryParse(parts[3], out entropy)) entropy = PieceCount;
            if (step < 0) step = 0;
            if (step > PieceCount) step = PieceCount;

            string flags = parts[4];
            for (int i = 0; i < PieceCount && i < flags.Length; i++)
                e._placed[i] = flags[i] == '1';

            e.CurrentStep = solved ? PieceCount : step;
            e.BoardEntropy = solved ? 0 : entropy;
            e.IsSolved = solved;

            if (e.IsSolved)
            {
                e._placed[0] = e._placed[1] = e._placed[2] = true;
                e.CurrentHint = "Xeque-Mate da Causalidade Invertida completo! A passagem para o Oráculo Silencioso abriu.";
            }
            else if (e.CurrentStep == 1)
            {
                e.CurrentHint = "Bispo do Eco (1) selou a diagonal espelhada! Agora trave a coluna com a Torre de Espelho (0).";
            }
            else if (e.CurrentStep == 2)
            {
                e.CurrentHint = "Torre de Espelho (0) posicionada! Execute o Xeque-Mate Retroativo com a Rainha de Vidro (2).";
            }
            else
            {
                e.Reset();
            }
            return e;
        }
    }
}
