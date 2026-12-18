using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Tipo lógico de cada casa no tabuleiro 4×8 do Minigame "Caminho do Mapa Cósmico".
    /// </summary>
    public enum CosmicMapCellKind
    {
        Safe = 0,
        Trap = 1
    }

    /// <summary>
    /// Resultado da última jogada executada em uma sessão do Minigame do Mapa Cósmico.
    /// </summary>
    public enum CosmicMapStepOutcome
    {
        Invalid = 0,
        SafeAdvance = 1,
        TrapHit = 2,
        BoardWon = 3,
        BoardDefeated = 4
    }

    /// <summary>
    /// Estado observável de uma casa (row, col) no tabuleiro 4×8.
    /// </summary>
    [Serializable]
    public sealed class CosmicMapCellState
    {
        public int Row;
        public int Col;
        public CosmicMapCellKind Kind;
        public bool IsSafe => Kind == CosmicMapCellKind.Safe;
        public bool IsTrap => Kind == CosmicMapCellKind.Trap;
        public bool IsRevealed;
        public bool IsSelected;
    }

    /// <summary>
    /// Sessão isolada (zero estado estático mutável) do Minigame "Caminho do Mapa Cósmico":
    /// - Tabuleiro 8 fileiras (0 = base .. 7 = topo) × 4 colunas;
    /// - Exatamente 2 casas seguras e 2 casas armadilha por fileira (100% solucionável);
    /// - Avança de baixo para cima; erro consome 1 tentativa e revela TODAS as armadilhas da fileira atual;
    /// - Vitória na fileira 7 concede +1 Pedaço do Mapa Cósmico; ao atingir 5/5 desbloqueia <c>planet_secret_aether</c>.
    /// </summary>
    [Serializable]
    public sealed class CosmicMapPathMinigameSession
    {
        private readonly CosmicMapCellState[,] _cells = new CosmicMapCellState[CosmicMapPathMinigameSystem.Rows, CosmicMapPathMinigameSystem.Cols];
        private readonly bool[] _rowTrapsRevealed = new bool[CosmicMapPathMinigameSystem.Rows];

        public int Seed { get; private set; }
        public int CurrentRow { get; private set; }
        public int MaxAttempts { get; private set; }
        public int RemainingAttempts { get; private set; }
        public int PiecesCollected { get; private set; }
        public bool PieceAwarded { get; private set; }
        public bool IsWon { get; private set; }
        public bool IsCompleted => IsWon;
        public bool IsFailed { get; private set; }
        public bool IsDefeated => IsFailed;
        public bool IsFinished => IsWon || IsFailed;
        public bool IsActive => !IsFinished;
        public bool RevealedRowTraps { get; private set; }
        public bool SecretPlanetAetherUnlocked => PiecesCollected >= CosmicMapPathMinigameSystem.PiecesRequired;
        public string UnlockedPlanetId => SecretPlanetAetherUnlocked ? CosmicMapPathMinigameSystem.SecretPlanetId : string.Empty;
        public CosmicMapStepOutcome LastStepOutcome { get; private set; }

        internal CosmicMapPathMinigameSession(int seed, int initialPiecesCollected, int maxAttempts)
        {
            MaxAttempts = Math.Max(1, maxAttempts);
            PiecesCollected = Math.Max(0, Math.Min(CosmicMapPathMinigameSystem.PiecesRequired, initialPiecesCollected));
            GenerateBoard(seed);
        }

        public bool IsSafeCell(int row, int col)
        {
            if (row < 0 || row >= CosmicMapPathMinigameSystem.Rows || col < 0 || col >= CosmicMapPathMinigameSystem.Cols)
                return false;
            return _cells[row, col] != null && _cells[row, col].Kind == CosmicMapCellKind.Safe;
        }

        public bool IsTrapCell(int row, int col)
        {
            if (row < 0 || row >= CosmicMapPathMinigameSystem.Rows || col < 0 || col >= CosmicMapPathMinigameSystem.Cols)
                return false;
            return _cells[row, col] != null && _cells[row, col].Kind == CosmicMapCellKind.Trap;
        }

        public bool IsRowRevealed(int row)
        {
            if (row < 0 || row >= CosmicMapPathMinigameSystem.Rows)
                return false;
            return _rowTrapsRevealed[row] || row < CurrentRow;
        }

        public CosmicMapCellState GetCell(int row, int col)
        {
            if (row < 0 || row >= CosmicMapPathMinigameSystem.Rows || col < 0 || col >= CosmicMapPathMinigameSystem.Cols)
                return null;
            return _cells[row, col];
        }

        /// <summary>
        /// Seleciona uma casa na fileira ativa (<see cref="CurrentRow"/>).
        /// Cliques fora dos limites, fora de ordem ou após término retornam <c>false</c> sem mutação.
        /// </summary>
        public bool SelectCell(int row, int col)
        {
            if (IsFinished)
                return false;

            if (row != CurrentRow
                || row < 0 || row >= CosmicMapPathMinigameSystem.Rows
                || col < 0 || col >= CosmicMapPathMinigameSystem.Cols)
            {
                LastStepOutcome = CosmicMapStepOutcome.Invalid;
                return false;
            }

            CosmicMapCellState cell = _cells[row, col];
            if (cell == null)
            {
                LastStepOutcome = CosmicMapStepOutcome.Invalid;
                return false;
            }

            if (cell.Kind == CosmicMapCellKind.Safe)
            {
                cell.IsRevealed = true;
                cell.IsSelected = true;
                CurrentRow++;
                RevealedRowTraps = false;

                if (CurrentRow >= CosmicMapPathMinigameSystem.Rows)
                {
                    IsWon = true;
                    bool awardedNewPiece = PiecesCollected < CosmicMapPathMinigameSystem.PiecesRequired;
                    PieceAwarded = awardedNewPiece;
                    if (awardedNewPiece)
                        PiecesCollected++;
                    LastStepOutcome = CosmicMapStepOutcome.BoardWon;
                }
                else
                {
                    LastStepOutcome = CosmicMapStepOutcome.SafeAdvance;
                }
                return true;
            }

            // Casa armadilha: consome 1 tentativa e revela TODAS as armadilhas da fileira atual
            RemainingAttempts = Math.Max(0, RemainingAttempts - 1);
            _rowTrapsRevealed[row] = true;
            RevealedRowTraps = true;
            for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
            {
                CosmicMapCellState rowCell = _cells[row, c];
                if (rowCell != null && rowCell.Kind == CosmicMapCellKind.Trap)
                    rowCell.IsRevealed = true;
            }

            if (RemainingAttempts <= 0)
            {
                IsFailed = true;
                LastStepOutcome = CosmicMapStepOutcome.BoardDefeated;
            }
            else
            {
                LastStepOutcome = CosmicMapStepOutcome.TrapHit;
            }
            return true;
        }

        /// <summary>
        /// Inicia um novo tabuleiro 4×8 preservando os pedaços já coletados nesta sessão.
        /// </summary>
        public void StartNextBoard(int nextSeed)
        {
            GenerateBoard(nextSeed);
        }

        private void GenerateBoard(int seed)
        {
            Seed = seed;
            CurrentRow = 0;
            RemainingAttempts = MaxAttempts;
            PieceAwarded = false;
            IsWon = false;
            IsFailed = false;
            RevealedRowTraps = false;
            LastStepOutcome = CosmicMapStepOutcome.Invalid;

            var rng = new Random(seed);
            int[] colOrder = new int[CosmicMapPathMinigameSystem.Cols];

            for (int r = 0; r < CosmicMapPathMinigameSystem.Rows; r++)
            {
                _rowTrapsRevealed[r] = false;
                for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                    colOrder[c] = c;

                // Embaralhamento Fisher-Yates determinístico para sortear exatamente 2 seguras + 2 armadilhas
                for (int c = CosmicMapPathMinigameSystem.Cols - 1; c > 0; c--)
                {
                    int swapIdx = rng.Next(c + 1);
                    int tmp = colOrder[c];
                    colOrder[c] = colOrder[swapIdx];
                    colOrder[swapIdx] = tmp;
                }

                for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                {
                    bool isSafe = c == colOrder[0] || c == colOrder[1];
                    _cells[r, c] = new CosmicMapCellState
                    {
                        Row = r,
                        Col = c,
                        Kind = isSafe ? CosmicMapCellKind.Safe : CosmicMapCellKind.Trap,
                        IsRevealed = false,
                        IsSelected = false
                    };
                }
            }
        }
    }

    /// <summary>
    /// Regras puras (Core, C# 9.0, zero UnityEngine, zero estado estático mutável) do Minigame
    /// "Caminho do Mapa Cósmico" (evento especial de 5% em Baús do Tesouro que desbloqueia o Planeta Secreto
    /// <c>planet_secret_aether</c> ao juntar 5/5 pedaços).
    /// </summary>
    public static class CosmicMapPathMinigameSystem
    {
        public const double ChestTriggerChance = 0.05;
        public const int Rows = 8;
        public const int Cols = 4;
        public const int SafeCellsPerRow = 2;
        public const int TrapCellsPerRow = 2;
        public const int DefaultMaxAttempts = 5;
        public const int PiecesRequired = 5;
        public const string SecretPlanetId = SecretPlanetBiomeRegistry.SecretPlanetId;

        /// <summary>
        /// Avalia de forma determinística se a abertura de um Baú do Tesouro dispara o minigame (5% enquanto &lt; 5 pedaços).
        /// </summary>
        public static bool ShouldTriggerOnChestOpen(int piecesCollected, double roll01)
        {
            if (piecesCollected >= PiecesRequired)
                return false;
            if (double.IsNaN(roll01) || double.IsInfinity(roll01))
                return false;
            if (roll01 < 0.0 || roll01 >= ChestTriggerChance)
                return false;
            return true;
        }

        /// <summary>
        /// Sobrecarga para gameplay em tempo real usando <see cref="Random"/> (5% enquanto &lt; 5 pedaços).
        /// </summary>
        public static bool ShouldTriggerOnChestOpen(int piecesCollected, Random rng)
        {
            if (piecesCollected >= PiecesRequired)
                return false;
            double roll = (rng ?? new Random()).NextDouble();
            return ShouldTriggerOnChestOpen(piecesCollected, roll);
        }

        /// <summary>
        /// Retorna <c>true</c> quando o jogador reuniu todos os 5/5 pedaços do Mapa Cósmico.
        /// </summary>
        public static bool IsSecretPlanetUnlocked(int piecesCollected)
        {
            return piecesCollected >= PiecesRequired;
        }

        public static CosmicMapPathMinigameSession StartSession(int seed)
        {
            return new CosmicMapPathMinigameSession(seed, initialPiecesCollected: 0, maxAttempts: DefaultMaxAttempts);
        }

        public static CosmicMapPathMinigameSession StartSession(int seed, int initialPiecesCollected, int maxAttempts = DefaultMaxAttempts)
        {
            return new CosmicMapPathMinigameSession(seed, initialPiecesCollected, maxAttempts);
        }

        public static CosmicMapPathMinigameSession StartSession()
        {
            return StartSession(Environment.TickCount, 0, DefaultMaxAttempts);
        }

        /// <summary>
        /// Verificação BFS explícita da base (fileira 0) ao topo (fileira <see cref="Rows"/> - 1),
        /// comprovando que o tabuleiro gerado possui ao menos um caminho seguro completo.
        /// </summary>
        public static bool HasSolvablePath(CosmicMapPathMinigameSession session)
        {
            if (session == null)
                return false;

            var visited = new bool[Rows, Cols];
            var queue = new Queue<int>(Rows * Cols);

            for (int c = 0; c < Cols; c++)
            {
                if (session.IsSafeCell(0, c))
                {
                    visited[0, c] = true;
                    queue.Enqueue(c);
                }
            }

            while (queue.Count > 0)
            {
                int packed = queue.Dequeue();
                int r = packed / Cols;
                if (r == Rows - 1)
                    return true;

                int nextRow = r + 1;
                for (int nc = 0; nc < Cols; nc++)
                {
                    if (!visited[nextRow, nc] && session.IsSafeCell(nextRow, nc))
                    {
                        visited[nextRow, nc] = true;
                        queue.Enqueue(nextRow * Cols + nc);
                    }
                }
            }

            return false;
        }
    }
}
