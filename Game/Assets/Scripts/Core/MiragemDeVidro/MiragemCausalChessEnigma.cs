using System;

namespace PlanetDiscover.Core.MiragemDeVidro
{
    /// <summary>
    /// Enigma multi-etapa da 5ª Fase (Miragem de Vidro): Xadrez da Causalidade Invertida.
    /// As 3 peças monumentais (0 = Torre de Espelho, 1 = Bispo do Eco, 2 = Rei Invertido) devem ser
    /// movidas na ordem canônica dos marcadores [0 -> 1 -> 2] para espelhar o xeque-mate do Oráculo Silencioso.
    /// </summary>
    public sealed class MiragemCausalChessEnigma
    {
        public const int PieceCount = 3;
        public const int AttemptsBeforeExplicitHint = 2;
        public const string SolvedFlagId = "enigma_miragem_causal_chess";

        private static readonly int[] SolutionOrder = new int[] { 0, 1, 2 };

        private readonly bool[] _placed = new bool[PieceCount];

        public bool IsSolved { get; private set; }
        public int CurrentStep { get; private set; }
        public int FailedAttempts { get; private set; }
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

        public string GetHint(int attempts = -1)
        {
            int eff = attempts >= 0 ? attempts : FailedAttempts;
            if (IsSolved)
                return "Xeque-Mate da Causalidade Invertida completo! A passagem para o Oráculo Silencioso abriu.";
            if (eff >= AttemptsBeforeExplicitHint)
                return "Pista do Xadrez Causal: mova na ordem Torre de Espelho (0) → Bispo do Eco (1) → Rei Invertido (2).";
            return "Tabuleiro da Causalidade Invertida (entropia 3). Observe os ecos no mármore e arme o cerco antes de derrubar a coroa.";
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
                CurrentHint = "Peça inválida. Escolha Torre de Espelho, Bispo do Eco ou Rei Invertido.";
                return false;
            }
            if (_placed[pieceIndex])
            {
                CurrentHint = "Esta peça já está cravada no tabuleiro invertido.";
                return false;
            }

            int expected = SolutionOrder[CurrentStep];
            if (pieceIndex != expected)
            {
                FailedAttempts++;
                string hint = FailedAttempts >= AttemptsBeforeExplicitHint
                    ? "Paradoxo causal! Pista (2 erros): siga a ordem Torre de Espelho (0) → Bispo do Eco (1) → Rei Invertido (2)."
                    : "Paradoxo causal! O reflexo desfez a jogada — feche primeiro as colunas e diagonais antes de alcançar o trono.";
                ResetStateWithHint(hint);
                return false;
            }

            _placed[pieceIndex] = true;
            CurrentStep++;
            BoardEntropy = PieceCount - CurrentStep;

            if (CurrentStep == 1)
            {
                CurrentHint = "Torre de Espelho travou a coluna! Agora procure a diagonal espelhada.";
            }
            else if (CurrentStep == 2)
            {
                CurrentHint = "Bispo do Eco selou a diagonal! Restam apenas o ponto cego e o Rei Invertido.";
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
            FailedAttempts = 0;
            ResetStateWithHint(GetHint(0));
        }

        public void RestoreFromProgress(MiragemProgress progress)
        {
            ResetStateWithHint(GetHint(FailedAttempts));
            if (progress == null) return;
            _placed[0] = progress.ChessRookInverted;
            _placed[1] = progress.ChessBishopInverted;
            _placed[2] = progress.ChessKingInverted;

            int count = (_placed[0] ? 1 : 0) + (_placed[1] ? 1 : 0) + (_placed[2] ? 1 : 0);
            CurrentStep = count;
            BoardEntropy = PieceCount - count;
            IsSolved = progress.ChessPuzzleSolved;
            if (IsSolved)
            {
                _placed[0] = _placed[1] = _placed[2] = true;
                CurrentStep = PieceCount;
                BoardEntropy = 0;
                CurrentHint = "Xeque-Mate da Causalidade Invertida completo! A passagem para o Oráculo Silencioso abriu.";
            }
            else if (CurrentStep == 1)
            {
                CurrentHint = "Uma peça foi invertida! Mantenha o cerco pelas colunas e diagonais.";
            }
            else if (CurrentStep == 2)
            {
                CurrentHint = "Duas peças seladas! Restam apenas o ponto cego e a última peça do tabuleiro.";
            }
            else
            {
                CurrentHint = GetHint(FailedAttempts);
            }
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
                _placed[0] ? "1" : "0", _placed[1] ? "1" : "0", _placed[2] ? "1" : "0", "|",
                FailedAttempts.ToString());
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

            if (parts.Length >= 6 && int.TryParse(parts[5], out int att) && att > 0)
                e.FailedAttempts = att;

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
                e.CurrentHint = "Torre de Espelho travou a coluna! Agora procure a diagonal espelhada.";
            }
            else if (e.CurrentStep == 2)
            {
                e.CurrentHint = "Bispo do Eco selou a diagonal! Restam apenas o ponto cego e o Rei Invertido.";
            }
            else
            {
                int savedAttempts = e.FailedAttempts;
                e.ResetStateWithHint(e.GetHint(savedAttempts));
            }
            return e;
        }
    }
}
