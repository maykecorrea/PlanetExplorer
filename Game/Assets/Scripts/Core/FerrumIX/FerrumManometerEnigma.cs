using System;

namespace PlanetDiscover.Core.FerrumIX
{
    /// <summary>
    /// Enigma multi-etapa da 3ª Fase (Ferrum-IX): Equalização de Pressão dos 3 Manômetros.
    /// As válvulas (0 = Caldeira Sul / Alfa, 1 = Conduto Central / Beta, 2 = Turbina Norte / Gama) devem ser
    /// equalizadas na ordem canônica dos marcadores [0 -> 1 -> 2] para atingir (60, 60, 60) bar sem estourar o reator.
    /// 100% C# puro, determinístico, com Reset limpo, dica progressiva (ordem explícita só após 2 erros) e serialização completa.
    /// </summary>
    public sealed class FerrumManometerEnigma
    {
        public const int ValveCount = 3;
        public const int TargetBar = 60;
        public const int AttemptsBeforeExplicitHint = 2;
        public const string SolvedFlagId = "enigma_ferrum_manometer";

        private static readonly int[] SolutionOrder = new int[] { 0, 1, 2 };
        private static readonly int[] InitialPressures = new int[] { 20, 30, 10 };

        private readonly int[] _pressures = new int[ValveCount];
        private readonly bool[] _locked = new bool[ValveCount];

        public bool IsSolved { get; private set; }
        public int CurrentStep { get; private set; }
        public int FailedAttempts { get; private set; }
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

        public string GetHint(int attempts = -1)
        {
            int eff = attempts >= 0 ? attempts : FailedAttempts;
            if (IsSolved)
                return "Pressão equalizada em 60/60/60 bar! O selo hidráulico da Refinaria foi aberto.";
            if (eff >= AttemptsBeforeExplicitHint)
                return "Pista da Malha de Pressão: equalizar na ordem Alfa (0 · Caldeira Sul) → Beta (1 · Conduto Central) → Gama (2 · Turbina Norte).";
            return "Os manômetros estão fora de equilíbrio (20/30/10 bar). Escute a pressão da fundição e alivie o circuito da entrada ao núcleo.";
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
                CurrentHint = "Válvula inválida. Escolha entre Alfa (Caldeira Sul), Beta (Conduto Central) ou Gama (Turbina Norte).";
                return false;
            }
            if (_locked[valveIndex])
            {
                CurrentHint = "Esta válvula já está travada em equilíbrio. Avance para a próxima câmara.";
                return false;
            }

            int expected = SolutionOrder[CurrentStep];
            if (valveIndex != expected)
            {
                FailedAttempts++;
                string hint = FailedAttempts >= AttemptsBeforeExplicitHint
                    ? "Sobrepressão! Pista (2 erros): siga a ordem Alfa (0 · Caldeira Sul) → Beta (1 · Conduto Central) → Gama (2 · Turbina Norte)."
                    : "Sobrepressão! A válvula rompeu o ciclo da refinaria — tente novamente observando o fluxo da caldeira até a turbina.";
                ResetStateKeepCustomHint(hint);
                return false;
            }

            _locked[valveIndex] = true;
            CurrentStep++;

            if (CurrentStep == 1)
            {
                _pressures[0] = TargetBar;
                _pressures[1] = 40;
                _pressures[2] = 30;
                CurrentHint = "Manômetro Alfa equalizado em 60 bar! A pressão fluiu para o Conduto Central.";
            }
            else if (CurrentStep == 2)
            {
                _pressures[0] = TargetBar;
                _pressures[1] = TargetBar;
                _pressures[2] = 50;
                CurrentHint = "Manômetro Beta estabilizado em 60 bar! Restam apenas os dutos finais da Turbina Norte.";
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
            FailedAttempts = 0;
            ResetStateKeepCustomHint(GetHint(0));
        }

        public void RestoreFromProgress(FerrumIXProgress progress)
        {
            ResetStateKeepCustomHint(GetHint(FailedAttempts));
            if (progress == null) return;
            _locked[0] = progress.ManometerAlphaEqualized;
            _locked[1] = progress.ManometerBetaEqualized;
            _locked[2] = progress.ManometerGammaEqualized;

            int count = (_locked[0] ? 1 : 0) + (_locked[1] ? 1 : 0) + (_locked[2] ? 1 : 0);
            CurrentStep = count;
            IsSolved = progress.PressureGridSolved;
            if (IsSolved)
            {
                _pressures[0] = TargetBar;
                _pressures[1] = TargetBar;
                _pressures[2] = TargetBar;
                _locked[0] = _locked[1] = _locked[2] = true;
                CurrentStep = ValveCount;
                CurrentHint = "Pressão equalizada em 60/60/60 bar! O selo hidráulico da Refinaria foi aberto.";
            }
            else if (CurrentStep == 1)
            {
                _pressures[0] = _locked[0] ? TargetBar : InitialPressures[0];
                _pressures[1] = _locked[1] ? TargetBar : 40;
                _pressures[2] = _locked[2] ? TargetBar : 30;
                CurrentHint = "Manômetro Alfa equalizado em 60 bar! A pressão fluiu para o Conduto Central.";
            }
            else if (CurrentStep == 2)
            {
                _pressures[0] = _locked[0] ? TargetBar : 30;
                _pressures[1] = _locked[1] ? TargetBar : 50;
                _pressures[2] = _locked[2] ? TargetBar : 50;
                CurrentHint = "Dois manômetros estabilizados em 60 bar! Feche o último duto da Malha de Pressão.";
            }
            else
            {
                CurrentHint = GetHint(FailedAttempts);
            }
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
                _locked[0] ? "1" : "0", _locked[1] ? "1" : "0", _locked[2] ? "1" : "0", "|",
                FailedAttempts.ToString());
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

            if (parts.Length >= 6 && int.TryParse(parts[5], out int att) && att > 0)
                e.FailedAttempts = att;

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
                e.CurrentHint = "Manômetro Alfa equalizado em 60 bar! A pressão fluiu para o Conduto Central.";
            }
            else if (e.CurrentStep == 2)
            {
                e.CurrentHint = "Manômetro Beta estabilizado em 60 bar! Restam apenas os dutos finais da Turbina Norte.";
            }
            else
            {
                int savedAttempts = e.FailedAttempts;
                e.ResetStateKeepCustomHint(e.GetHint(savedAttempts));
            }
            return e;
        }
    }
}
