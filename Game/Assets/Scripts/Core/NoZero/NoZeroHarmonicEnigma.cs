using System;

namespace PlanetDiscover.Core.NoZero
{
    /// <summary>
    /// Enigma multi-etapa da 4ª Fase (Nó-Zero): Sinfonia dos Três Tempos — Frequência Harmônica.
    /// As 3 Torres de Frequência (0 = Passado / Grave 396Hz, 1 = Presente / Média 528Hz, 2 = Futuro / Aguda 639Hz)
    /// devem ser sintonizadas na cadência canônica [0 -> 1 -> 2] para estabilizar o loop de 11 minutos.
    /// </summary>
    public sealed class NoZeroHarmonicEnigma
    {
        public const int TowerCount = 3;
        public const int AttemptsBeforeExplicitHint = 2;
        public const string SolvedFlagId = "enigma_nozero_harmonic";

        private static readonly int[] SolutionOrder = new int[] { 0, 1, 2 };
        private static readonly int[] TowerFreqHz = new int[] { 396, 528, 639 };

        private readonly bool[] _tuned = new bool[TowerCount];

        public bool IsSolved { get; private set; }
        public int CurrentStep { get; private set; }
        public int FailedAttempts { get; private set; }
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

        public string GetHint(int attempts = -1)
        {
            int eff = attempts >= 0 ? attempts : FailedAttempts;
            if (IsSolved)
                return "Sinfonia dos Três Tempos concluída (1563 Hz)! O loop de 11 minutos abriu passagem.";
            if (eff >= AttemptsBeforeExplicitHint)
                return "Pista da Sinfonia: sintonize na ordem Grave (0 · 396 Hz) → Média (1 · 528 Hz) → Aguda (2 · 639 Hz).";
            return "Torres fora de fase (0 Hz). Escute a cadência dos ecos do grave ao harmônico mais alto para quebrar o loop.";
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
                CurrentHint = "Torre de frequência inválida. Selecione a Torre Grave, Média ou Aguda.";
                return false;
            }
            if (_tuned[towerIndex])
            {
                CurrentHint = "Esta torre já está sintonizada na harmonia atual.";
                return false;
            }

            int expected = SolutionOrder[CurrentStep];
            if (towerIndex != expected)
            {
                FailedAttempts++;
                string hint = FailedAttempts >= AttemptsBeforeExplicitHint
                    ? "Dissonância temporal! Pista (2 erros): siga a ordem Grave (0 · 396 Hz) → Média (1 · 528 Hz) → Aguda (2 · 639 Hz)."
                    : "Dissonância temporal! As frequências saíram de fase — tente subir o tom com calma do eco mais profundo ao mais agudo.";
                ResetStateWithHint(hint);
                return false;
            }

            _tuned[towerIndex] = true;
            ResonanceHz += TowerFreqHz[towerIndex];
            CurrentStep++;

            if (CurrentStep == 1)
            {
                CurrentHint = "Torre Grave (396 Hz) ancorada! O pulso busca agora a frequência intermediária.";
            }
            else if (CurrentStep == 2)
            {
                CurrentHint = "Arco harmônico formado (924 Hz)! Resta a última ressonância no topo da escala.";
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
            FailedAttempts = 0;
            ResetStateWithHint(GetHint(0));
        }

        public void RestoreFromProgress(NoZeroProgress progress)
        {
            ResetStateWithHint(GetHint(FailedAttempts));
            if (progress == null) return;
            _tuned[0] = progress.FrequencyLowTuned;
            _tuned[1] = progress.FrequencyMidTuned;
            _tuned[2] = progress.FrequencyHighTuned;

            int hz = 0;
            int count = 0;
            for (int i = 0; i < TowerCount; i++)
            {
                if (_tuned[i]) { hz += TowerFreqHz[i]; count++; }
            }
            ResonanceHz = hz;
            CurrentStep = count;
            IsSolved = progress.SymphonySolved;
            if (IsSolved)
            {
                _tuned[0] = _tuned[1] = _tuned[2] = true;
                ResonanceHz = TowerFreqHz[0] + TowerFreqHz[1] + TowerFreqHz[2];
                CurrentStep = TowerCount;
                CurrentHint = "Sinfonia dos Três Tempos concluída (1563 Hz)! O loop de 11 minutos abriu passagem.";
            }
            else if (CurrentStep == 1)
            {
                CurrentHint = "Uma torre está ancorada! O pulso busca agora a frequência intermediária.";
            }
            else if (CurrentStep == 2)
            {
                CurrentHint = $"Arco harmônico formado ({ResonanceHz} Hz)! Sintonize a última torre restante.";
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
                _tuned[0] ? "1" : "0", _tuned[1] ? "1" : "0", _tuned[2] ? "1" : "0", "|",
                FailedAttempts.ToString());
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

            if (parts.Length >= 6 && int.TryParse(parts[5], out int att) && att > 0)
                e.FailedAttempts = att;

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
                e.CurrentHint = "Torre Grave (396 Hz) ancorada! O pulso busca agora a frequência intermediária.";
            }
            else if (e.CurrentStep == 2)
            {
                e.CurrentHint = "Arco harmônico formado (924 Hz)! Resta a última ressonância no topo da escala.";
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
