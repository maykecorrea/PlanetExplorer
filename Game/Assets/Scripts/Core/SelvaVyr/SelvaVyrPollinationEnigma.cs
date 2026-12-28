using System;

namespace PlanetDiscover.Core.SelvaVyr
{
    /// <summary>
    /// Enigma multi-etapa da 6ª Fase (Selva Venenosa de Vyr): Polinização de Esporos — Respiração da Copa-Mãe.
    /// As 3 Flores-Mãe (0 = Flor Solar, 1 = Flor Raiz-Mãe, 2 = Flor Lumina) devem ser polinizadas
    /// seguindo a corrente de vento bioluminescente [0 -> 1 -> 2] para purificar a névoa venenosa.
    /// </summary>
    public sealed class SelvaVyrPollinationEnigma
    {
        public const int FlowerCount = 3;
        public const int AttemptsBeforeExplicitHint = 2;
        public const string SolvedFlagId = "enigma_selva_vyr_pollination";

        private static readonly int[] SolutionOrder = new int[] { 0, 1, 2 };

        private readonly bool[] _pollinated = new bool[FlowerCount];

        public bool IsSolved { get; private set; }
        public int CurrentStep { get; private set; }
        public int FailedAttempts { get; private set; }
        public int CanopyPurityPercent { get; private set; }
        public string CurrentHint { get; private set; }

        public int[] ExpectedSequence => new int[] { SolutionOrder[0], SolutionOrder[1], SolutionOrder[2] };
        public int NextExpectedStep => IsSolved || CurrentStep >= SolutionOrder.Length ? -1 : SolutionOrder[CurrentStep];

        public SelvaVyrPollinationEnigma()
        {
            Reset();
        }

        public bool IsFlowerPollinated(int flowerIndex)
        {
            return flowerIndex >= 0 && flowerIndex < FlowerCount && _pollinated[flowerIndex];
        }

        public string GetHint(int attempts = -1)
        {
            int eff = attempts >= 0 ? attempts : FailedAttempts;
            if (IsSolved)
                return "Respiração da Copa-Mãe restaurada (100%)! A barreira venenosa do Santuário dissipou.";
            if (eff >= AttemptsBeforeExplicitHint)
                return "Pista da Copa-Mãe: siga o vento na ordem Flor Solar (0) → Flor Raiz-Mãe (1) → Flor Lumina (2).";
            return "Névoa tóxica na Copa-Mãe (pureza 0%). Observe o curso da luz e dos esporos do delta até as raízes mais altas.";
        }

        public bool TryPollinateFlower(int flowerIndex)
        {
            if (IsSolved)
            {
                CurrentHint = "Respiração da Copa-Mãe purificada (100%) — caminho ao Santuário da Draga aberto.";
                return false;
            }
            if (flowerIndex < 0 || flowerIndex >= FlowerCount)
            {
                CurrentHint = "Flor-Mãe inválida. Escolha Flor Solar, Flor Raiz-Mãe ou Flor Lumina.";
                return false;
            }
            if (_pollinated[flowerIndex])
            {
                CurrentHint = "Esta Flor-Mãe já liberou sua nuvem de esporos puros.";
                return false;
            }

            int expected = SolutionOrder[CurrentStep];
            if (flowerIndex != expected)
            {
                FailedAttempts++;
                string hint = FailedAttempts >= AttemptsBeforeExplicitHint
                    ? "Corrente tóxica dispersou os esporos! Pista (2 erros): siga Flor Solar (0) → Flor Raiz-Mãe (1) → Flor Lumina (2)."
                    : "Corrente tóxica dispersou os esporos! Tente seguir o sopro natural do vento bioluminescente.";
                ResetStateWithHint(hint);
                return false;
            }

            _pollinated[flowerIndex] = true;
            CurrentStep++;

            if (CurrentStep == 1)
            {
                CanopyPurityPercent = 33;
                CurrentHint = "Flor Solar semeou pólen dourado (33%)! O vento carrega o pólen até as raízes da copa.";
            }
            else if (CurrentStep == 2)
            {
                CanopyPurityPercent = 66;
                CurrentHint = "Flor Raiz-Mãe catalisou o néctar (66%)! Purifique a última flor para dissipar a névoa.";
            }
            else
            {
                CanopyPurityPercent = 100;
                IsSolved = true;
                CurrentHint = "Respiração da Copa-Mãe restaurada (100%)! A barreira venenosa do Santuário dissipou.";
            }

            return true;
        }

        public void Reset()
        {
            FailedAttempts = 0;
            ResetStateWithHint(GetHint(0));
        }

        public void RestoreFromProgress(SelvaVyrProgress progress)
        {
            ResetStateWithHint(GetHint(FailedAttempts));
            if (progress == null) return;
            _pollinated[0] = progress.MotherFlowerAlphaPollinated;
            _pollinated[1] = progress.MotherFlowerBetaPollinated;
            _pollinated[2] = progress.MotherFlowerGammaPollinated;

            int count = (_pollinated[0] ? 1 : 0) + (_pollinated[1] ? 1 : 0) + (_pollinated[2] ? 1 : 0);
            CurrentStep = count;
            CanopyPurityPercent = count == 0 ? 0 : (count == 1 ? 33 : (count == 2 ? 66 : 100));
            IsSolved = progress.CanopyBreathSolved;
            if (IsSolved)
            {
                _pollinated[0] = _pollinated[1] = _pollinated[2] = true;
                CurrentStep = FlowerCount;
                CanopyPurityPercent = 100;
                CurrentHint = "Respiração da Copa-Mãe restaurada (100%)! A barreira venenosa do Santuário dissipou.";
            }
            else if (CurrentStep == 1)
            {
                CurrentHint = "Uma Flor-Mãe semeou pólen dourado (33%)! O vento carrega o pólen até as raízes da copa.";
            }
            else if (CurrentStep == 2)
            {
                CurrentHint = "Duas Flores-Mãe purificadas (66%)! Desperte a última flor restante.";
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
            CanopyPurityPercent = 0;
            for (int i = 0; i < FlowerCount; i++) _pollinated[i] = false;
            CurrentHint = hint;
        }

        public string ToSaveString()
        {
            return string.Concat(
                "SVP1|",
                IsSolved ? "1" : "0", "|",
                CurrentStep.ToString(), "|",
                CanopyPurityPercent.ToString(), "|",
                _pollinated[0] ? "1" : "0", _pollinated[1] ? "1" : "0", _pollinated[2] ? "1" : "0", "|",
                FailedAttempts.ToString());
        }

        public static SelvaVyrPollinationEnigma FromSaveString(string raw)
        {
            var e = new SelvaVyrPollinationEnigma();
            if (string.IsNullOrWhiteSpace(raw)) return e;
            string[] parts = raw.Trim().Split('|');
            if (parts.Length < 5 || !string.Equals(parts[0], "SVP1", StringComparison.Ordinal))
                return e;

            bool solved = parts[1] == "1";
            int step;
            int purity;
            if (!int.TryParse(parts[2], out step)) step = 0;
            if (!int.TryParse(parts[3], out purity)) purity = 0;
            if (step < 0) step = 0;
            if (step > FlowerCount) step = FlowerCount;

            string flags = parts[4];
            for (int i = 0; i < FlowerCount && i < flags.Length; i++)
                e._pollinated[i] = flags[i] == '1';

            if (parts.Length >= 6 && int.TryParse(parts[5], out int att) && att > 0)
                e.FailedAttempts = att;

            e.CurrentStep = solved ? FlowerCount : step;
            e.CanopyPurityPercent = solved ? 100 : purity;
            e.IsSolved = solved;

            if (e.IsSolved)
            {
                e._pollinated[0] = e._pollinated[1] = e._pollinated[2] = true;
                e.CurrentHint = "Respiração da Copa-Mãe restaurada (100%)! A barreira venenosa do Santuário dissipou.";
            }
            else if (e.CurrentStep == 1)
            {
                e.CurrentHint = "Flor Solar semeou pólen dourado (33%)! O vento carrega o pólen até as raízes da copa.";
            }
            else if (e.CurrentStep == 2)
            {
                e.CurrentHint = "Flor Raiz-Mãe catalisou o néctar (66%)! Purifique a última flor para dissipar a névoa.";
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
