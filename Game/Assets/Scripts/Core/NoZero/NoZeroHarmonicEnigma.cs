using System;

namespace PlanetDiscover.Core.NoZero
{
    /// <summary>
    /// Enigma multi-etapa da 4ª Fase (Nó-Zero): Sinfonia dos Três Tempos — Frequência Harmônica.
    /// As 3 Torres de Frequência (0 = Passado 396Hz, 1 = Presente 528Hz, 2 = Futuro 639Hz) devem ser
    /// sintonizadas na cadência temporal [0 -> 2 -> 1] para estabilizar a ponte do loop de 11 minutos.
    /// </summary>
    public sealed class NoZeroHarmonicEnigma
    {
        public const int TowerCount = 3;
        public const string SolvedFlagId = "enigma_nozero_harmonic";

        private static readonly int[] SolutionOrder = new int[] { 0, 2, 1 };
        private static readonly int[] TowerFreqHz = new int[] { 396, 528, 639 };

        private readonly bool[] _tuned = new bool[TowerCount];

        public bool IsSolved { get; private set; }
        public int CurrentStep { get; private set; }
        public int ResonanceHz { get; private set; }
        public string CurrentHint { get; private set; }

        public int[] ExpectedSequence => new int[] { SolutionOrder[0], SolutionOrder[1], SolutionOrder[2] };
        public int NextExpectedStep => IsSolved || CurrentStep >= SolutionOrder.Length ? -1 : SolutionOrder[CurrentStep];

        public NoZeroHarmonicEnigma()
        {
            Reset();
        }

        public bool IsTowerTuned(int towerIndex)
        {
            return towerIndex >= 0 && towerIndex < TowerCount && _tuned[towerIndex];
        }

        public bool TryTuneTower(int towerIndex)
        {
            if (IsSolved)
            {
                CurrentHint = "Sinfonia dos Três Tempos em ressonância plena (1563 Hz) — Torre do Metrônomo aberta.";
                return false;
            }
            if (towerIndex < 0 || towerIndex >= TowerCount)
            {
                CurrentHint = "Torre de frequência inválida. Selecione 0 (Passado), 1 (Presente) ou 2 (Futuro).";
                return false;
            }
            if (_tuned[towerIndex])
            {
                CurrentHint = $"Torre {towerIndex} já está sintonizada na harmonia atual.";
                return false;
            }

            int expected = SolutionOrder[CurrentStep];
            if (towerIndex != expected)
            {
                ResetStateWithHint(
                    $"Dissonância temporal na Torre {towerIndex}! A partitura exige Passado (0) -> Futuro (2) -> Presente (1).");
                return false;
            }

            _tuned[towerIndex] = true;
            ResonanceHz += TowerFreqHz[towerIndex];
            CurrentStep++;

            if (CurrentStep == 1)
            {
                CurrentHint = "Torre do Passado (0 · 396 Hz) ancorada! Projete a harmonia na Torre do Futuro (2).";
            }
            else if (CurrentStep == 2)
            {
                CurrentHint = "Arco Passado-Futuro (1035 Hz) formado! Converja a onda na Torre do Presente (1).";
            }
            else
            {
                IsSolved = true;
                CurrentHint = "Sinfonia dos Três Tempos concluída (1563 Hz)! O loop de 11 minutos abriu passagem.";
            }

            return true;
        }

        public void Reset()
        {
            ResetStateWithHint(
                "Torres fora de fase (0 Hz). Inicie a Sinfonia dos Três Tempos pela Torre do Passado (0 · 396 Hz).");
        }

        private void ResetStateWithHint(string hint)
        {
            IsSolved = false;
            CurrentStep = 0;
            ResonanceHz = 0;
            for (int i = 0; i < TowerCount; i++) _tuned[i] = false;
            CurrentHint = hint;
        }

        public string ToSaveString()
        {
            return string.Concat(
                "NZH1|",
                IsSolved ? "1" : "0", "|",
                CurrentStep.ToString(), "|",
                ResonanceHz.ToString(), "|",
                _tuned[0] ? "1" : "0", _tuned[1] ? "1" : "0", _tuned[2] ? "1" : "0");
        }

        public static NoZeroHarmonicEnigma FromSaveString(string raw)
        {
            var e = new NoZeroHarmonicEnigma();
            if (string.IsNullOrWhiteSpace(raw)) return e;
            string[] parts = raw.Trim().Split('|');
            if (parts.Length < 5 || !string.Equals(parts[0], "NZH1", StringComparison.Ordinal))
                return e;

            bool solved = parts[1] == "1";
            int step;
            int hz;
            if (!int.TryParse(parts[2], out step)) step = 0;
            if (!int.TryParse(parts[3], out hz)) hz = 0;
            if (step < 0) step = 0;
            if (step > TowerCount) step = TowerCount;

            string flags = parts[4];
            for (int i = 0; i < TowerCount && i < flags.Length; i++)
                e._tuned[i] = flags[i] == '1';

            e.CurrentStep = solved ? TowerCount : step;
            e.ResonanceHz = solved ? (TowerFreqHz[0] + TowerFreqHz[1] + TowerFreqHz[2]) : hz;
            e.IsSolved = solved;

            if (e.IsSolved)
            {
                e._tuned[0] = e._tuned[1] = e._tuned[2] = true;
                e.CurrentHint = "Sinfonia dos Três Tempos concluída (1563 Hz)! O loop de 11 minutos abriu passagem.";
            }
            else if (e.CurrentStep == 1)
            {
                e.CurrentHint = "Torre do Passado (0 · 396 Hz) ancorada! Projete a harmonia na Torre do Futuro (2).";
            }
            else if (e.CurrentStep == 2)
            {
                e.CurrentHint = "Arco Passado-Futuro (1035 Hz) formado! Converja a onda na Torre do Presente (1).";
            }
            else
            {
                e.Reset();
            }
            return e;
        }
    }
}
