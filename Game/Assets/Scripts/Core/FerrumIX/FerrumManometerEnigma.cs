using System;

namespace PlanetDiscover.Core.FerrumIX
{
    /// <summary>
    /// Enigma multi-etapa da 3ª Fase (Ferrum-IX): Equalização de Pressão dos 3 Manômetros.
    /// As válvulas (0 = Caldeira Sul, 1 = Conduto Central, 2 = Turbina Norte) devem ser equalizadas
    /// de jusante para montante [2 -> 0 -> 1] para atingir (60, 60, 60) bar sem estourar o reator.
    /// 100% C# puro, determinístico, com Reset limpo e serialização completa.
    /// </summary>
    public sealed class FerrumManometerEnigma
    {
        public const int ValveCount = 3;
        public const int TargetBar = 60;
        public const string SolvedFlagId = "enigma_ferrum_manometer";

        private static readonly int[] SolutionOrder = new int[] { 2, 0, 1 };
        private static readonly int[] InitialPressures = new int[] { 20, 30, 10 };

        private readonly int[] _pressures = new int[ValveCount];
        private readonly bool[] _locked = new bool[ValveCount];

        public bool IsSolved { get; private set; }
        public int CurrentStep { get; private set; }
        public int GaugeABar => _pressures[0];
        public int GaugeBBar => _pressures[1];
        public int GaugeCBar => _pressures[2];
        public string CurrentHint { get; private set; }

        public int[] ExpectedSequence => new int[] { SolutionOrder[0], SolutionOrder[1], SolutionOrder[2] };
        public int NextExpectedStep => IsSolved || CurrentStep >= SolutionOrder.Length ? -1 : SolutionOrder[CurrentStep];

        public FerrumManometerEnigma()
        {
            Reset();
        }

        public bool IsValveLocked(int valveIndex)
        {
            return valveIndex >= 0 && valveIndex < ValveCount && _locked[valveIndex];
        }

        public bool TryApplyValveStep(int valveIndex)
        {
            if (IsSolved)
            {
                CurrentHint = "Manômetros já equalizados em 60/60/60 bar — Portão Blindado liberado.";
                return false;
            }
            if (valveIndex < 0 || valveIndex >= ValveCount)
            {
                CurrentHint = "Válvula inválida. Escolha entre 0 (Caldeira Sul), 1 (Conduto Central) ou 2 (Turbina Norte).";
                return false;
            }
            if (_locked[valveIndex])
            {
                CurrentHint = $"Válvula {valveIndex} já está travada em equilíbrio. Equalize a próxima câmara.";
                return false;
            }

            int expected = SolutionOrder[CurrentStep];
            if (valveIndex != expected)
            {
                ResetStateKeepCustomHint(
                    $"Sobrepressão! A válvula {valveIndex} rompeu o ciclo — alivie primeiro a Turbina Norte (2), depois Caldeira Sul (0) e por fim Conduto Central (1).");
                return false;
            }

            _locked[valveIndex] = true;
            CurrentStep++;

            if (CurrentStep == 1)
            {
                _pressures[0] = 30;
                _pressures[1] = 40;
                _pressures[2] = TargetBar;
                CurrentHint = "Turbina Norte (2) equalizada em 60 bar! Agora pressurize a Caldeira Sul (0).";
            }
            else if (CurrentStep == 2)
            {
                _pressures[0] = TargetBar;
                _pressures[1] = 50;
                _pressures[2] = TargetBar;
                CurrentHint = "Caldeira Sul (0) estabilizada em 60 bar! Feche o circuito no Conduto Central (1).";
            }
            else
            {
                _pressures[0] = TargetBar;
                _pressures[1] = TargetBar;
                _pressures[2] = TargetBar;
                IsSolved = true;
                CurrentHint = "Pressão equalizada em 60/60/60 bar! O selo hidráulico da Refinaria foi aberto.";
            }

            return true;
        }

        public void Reset()
        {
            ResetStateKeepCustomHint(
                "Manômetros desequilibrados (20/30/10 bar). Equalize de jusante para montante: comece pela Turbina Norte (2).");
        }

        private void ResetStateKeepCustomHint(string hint)
        {
            IsSolved = false;
            CurrentStep = 0;
            for (int i = 0; i < ValveCount; i++)
            {
                _pressures[i] = InitialPressures[i];
                _locked[i] = false;
            }
            CurrentHint = hint;
        }

        public string ToSaveString()
        {
            return string.Concat(
                "FM1|",
                IsSolved ? "1" : "0", "|",
                CurrentStep.ToString(), "|",
                _pressures[0].ToString(), ",", _pressures[1].ToString(), ",", _pressures[2].ToString(), "|",
                _locked[0] ? "1" : "0", _locked[1] ? "1" : "0", _locked[2] ? "1" : "0");
        }

        public static FerrumManometerEnigma FromSaveString(string raw)
        {
            var e = new FerrumManometerEnigma();
            if (string.IsNullOrWhiteSpace(raw)) return e;
            string[] parts = raw.Trim().Split('|');
            if (parts.Length < 5 || !string.Equals(parts[0], "FM1", StringComparison.Ordinal))
                return e;

            bool solved = parts[1] == "1";
            int step;
            if (!int.TryParse(parts[2], out step)) step = 0;
            if (step < 0) step = 0;
            if (step > ValveCount) step = ValveCount;

            string[] pStr = parts[3].Split(',');
            if (pStr.Length == ValveCount)
            {
                for (int i = 0; i < ValveCount; i++)
                {
                    int v;
                    e._pressures[i] = int.TryParse(pStr[i], out v) ? v : InitialPressures[i];
                }
            }
            string lockStr = parts[4];
            for (int i = 0; i < ValveCount && i < lockStr.Length; i++)
                e._locked[i] = lockStr[i] == '1';

            e.CurrentStep = solved ? ValveCount : step;
            e.IsSolved = solved;
            if (e.IsSolved)
            {
                e._pressures[0] = TargetBar;
                e._pressures[1] = TargetBar;
                e._pressures[2] = TargetBar;
                e._locked[0] = e._locked[1] = e._locked[2] = true;
                e.CurrentHint = "Pressão equalizada em 60/60/60 bar! O selo hidráulico da Refinaria foi aberto.";
            }
            else if (e.CurrentStep == 1)
            {
                e.CurrentHint = "Turbina Norte (2) equalizada em 60 bar! Agora pressurize a Caldeira Sul (0).";
            }
            else if (e.CurrentStep == 2)
            {
                e.CurrentHint = "Caldeira Sul (0) estabilizada em 60 bar! Feche o circuito no Conduto Central (1).";
            }
            else
            {
                e.Reset();
            }
            return e;
        }
    }
}
