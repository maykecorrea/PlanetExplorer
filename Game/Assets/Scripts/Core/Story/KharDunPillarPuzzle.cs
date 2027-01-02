using System;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Story
{
    /// <summary>Como cada pilar deve brilhar (a partir do estado salvo).</summary>
    public enum PillarGlowState
    {
        Dormant = 0,     // apagado (nenhum símbolo)
        Activated = 1,   // símbolo escolhido: cristal/emblema ciano-branco aceso
        Wrong = 2,       // combinação errada: tudo VERMELHO (guerra)
        Correct = 3,     // combinação certa: VERDE (transitório antes do final)
        Solved = 4       // final: ROXO + AZUL, caminho liberado
    }

    public enum PillarChoiceOutcome
    {
        Rejected = 0,            // pilar inválido, enigma resolvido ou guerra em andamento
        PillarSet = 1,           // ainda falta pilar
        WrongCombination = 2,    // 4 pilares e errado → vermelho + guerra
        CorrectCombination = 3,  // 4 pilares e certo → verde → roxo+azul
        PartnerTakesOver = 4     // 2º erro → vermelho, Valerius "Deixa que eu resolvo" e resolve
    }

    /// <summary>
    /// Dados do Enigma dos 4 Pilares (Cenário B · "A Caverna dos 4 Pilares"). A solução vem da lore já gravada no projeto:
    /// Chapter01KharDunState.SolutionRightToLeft / Placa "SÍMBOLOS DOS PILARES" — NE → SE → NW → SW = [C] → [◇] → [^^] → [C*].
    /// </summary>
    public static class KharDunPillarPuzzleData
    {
        public static readonly string[] PillarSocketNames =
        {
            "Socket_PuzzlePillar_NE", "Socket_PuzzlePillar_SE", "Socket_PuzzlePillar_NW", "Socket_PuzzlePillar_SW"
        };

        /// <summary>Solução canônica (mesma da Placa e do Chapter01KharDunState.SolutionRightToLeft).</summary>
        public static CavernPillarSymbol[] Solution => Chapter01KharDunState.SolutionRightToLeft;

        public const int AttemptsBeforePartnerSolves = 2;
        public const int WarMonsterCount = 20;
        public const int WarMinLevel = MapDepthLevelRules.CenarioBMinLevel; // 8
        public const int WarMaxLevel = MapDepthLevelRules.CenarioBMaxLevel; // 13
        public const string PartnerLine = "Deixa que eu resolvo.";
        public const string PartnerName = "Valerius Korr";
        public const string ModalQuestion = "Qual você quer ativar?";
        public const string TabletOrderInstruction = "Ative na ordem para desbloquear o caminho.";

        public static string SymbolGlyph(CavernPillarSymbol s)
        {
            switch (s)
            {
                case CavernPillarSymbol.ArcC: return "C";
                case CavernPillarSymbol.DiamondPrism: return "◇";
                case CavernPillarSymbol.DestinyArrow: return "^^";
                default: return "C*";
            }
        }

        public static string SymbolName(CavernPillarSymbol s) => SymbolName(s, english: false);

        public static string SymbolName(CavernPillarSymbol s, bool english)
        {
            switch (s)
            {
                case CavernPillarSymbol.ArcC: return english ? "Crescent Moon" : "Lua Crescente";
                case CavernPillarSymbol.DiamondPrism: return english ? "Prism" : "Prisma";
                case CavernPillarSymbol.DestinyArrow: return english ? "Double Arrow" : "Dupla Seta";
                default: return english ? "Jagged C" : "C Espinhoso";
            }
        }

        /// <summary>Chave do símbolo nos nomes de arte (feat/hud-art): arc_c, diamond_prism, destiny_arrow, jagged_c.</summary>
        public static string SymbolArtKey(CavernPillarSymbol s)
        {
            switch (s)
            {
                case CavernPillarSymbol.ArcC: return "arc_c";
                case CavernPillarSymbol.DiamondPrism: return "diamond_prism";
                case CavernPillarSymbol.DestinyArrow: return "destiny_arrow";
                default: return "jagged_c";
            }
        }

        /// <summary>Ícone do modal (glifo ciano em emblema dourado, 256²) — Resources/Textures/UI/Puzzle/icon_pillar_{key}.png.</summary>
        public static string SymbolIconResourcePath(CavernPillarSymbol s) => "Textures/UI/Puzzle/icon_pillar_" + SymbolArtKey(s);

        /// <summary>Só o glifo branco, para tingir (vermelho / verde / roxo+azul) no pilar — icon_pillar_{key}_glyph.png.</summary>
        public static string SymbolGlyphResourcePath(CavernPillarSymbol s) => SymbolIconResourcePath(s) + "_glyph";

        public static int PillarIndexOfSocket(string socketName)
        {
            if (string.IsNullOrEmpty(socketName)) return -1;
            for (int i = 0; i < PillarSocketNames.Length; i++)
                if (socketName == PillarSocketNames[i]) return i;
            // Nome antigo do Chapter01KharDunSceneController ("Socket_Pillar_NE" etc.)
            if (socketName.StartsWith("Socket_Pillar_", StringComparison.Ordinal))
            {
                if (socketName.EndsWith("NE")) return 0;
                if (socketName.EndsWith("SE")) return 1;
                if (socketName.EndsWith("NW")) return 2;
                if (socketName.EndsWith("SW")) return 3;
            }
            return -1;
        }
    }

    /// <summary>Máquina de estados pura do enigma. Tudo fica no Chapter01TrilogyProgressState (vai no save).</summary>
    public static class KharDunPillarPuzzle
    {
        public static void Normalize(Chapter01TrilogyProgressState s)
        {
            if (s == null) return;
            if (s.CenarioBPillarChosenSymbols == null || s.CenarioBPillarChosenSymbols.Length != 4)
                s.CenarioBPillarChosenSymbols = new[] { -1, -1, -1, -1 };
            for (int i = 0; i < 4; i++)
                if (s.CenarioBPillarChosenSymbols[i] < -1 || s.CenarioBPillarChosenSymbols[i] > 3) s.CenarioBPillarChosenSymbols[i] = -1;
            if (s.CenarioBPillarWrongAttempts < 0) s.CenarioBPillarWrongAttempts = 0;
            // Save antigo que já tinha a ponte pelo enigma antigo (girar faces) = resolvido.
            if (!s.CenarioBPillarPuzzleSolved && s.CenarioBCrystalBridgeMaterialized) s.CenarioBPillarPuzzleSolved = true;
            if (s.CenarioBPillarPuzzleSolved)
            {
                s.CenarioBPillarWarActive = false;
                var sol = KharDunPillarPuzzleData.Solution;
                for (int i = 0; i < 4; i++) s.CenarioBPillarChosenSymbols[i] = (int)sol[i];
            }
        }

        public static bool AllSet(Chapter01TrilogyProgressState s)
        {
            Normalize(s);
            for (int i = 0; i < 4; i++) if (s.CenarioBPillarChosenSymbols[i] < 0) return false;
            return true;
        }

        public static bool IsCorrect(Chapter01TrilogyProgressState s)
        {
            Normalize(s);
            var sol = KharDunPillarPuzzleData.Solution;
            for (int i = 0; i < 4; i++) if (s.CenarioBPillarChosenSymbols[i] != (int)sol[i]) return false;
            return true;
        }

        /// <summary>O jogador pode abrir o modal deste pilar agora?</summary>
        public static bool CanChoose(Chapter01TrilogyProgressState s, int pillarIndex)
        {
            if (s == null || pillarIndex < 0 || pillarIndex > 3) return false;
            Normalize(s);
            return !s.CenarioBPillarPuzzleSolved && !s.CenarioBPillarWarActive;
        }

        public static int CountActivated(Chapter01TrilogyProgressState s)
        {
            if (s == null) return 0;
            Normalize(s);
            int n = 0;
            for (int i = 0; i < 4; i++) if (s.CenarioBPillarChosenSymbols[i] >= 0) n++;
            return n;
        }

        /// <summary>Índice (0=NE, 1=SE, 2=NW, 3=SW) do próximo pilar ainda apagado na ordem canônica; -1 se todos estão acesos.</summary>
        public static int NextUnactivatedPillarIndex(Chapter01TrilogyProgressState s)
        {
            if (s == null) return 0;
            Normalize(s);
            for (int i = 0; i < 4; i++) if (s.CenarioBPillarChosenSymbols[i] < 0) return i;
            return -1;
        }

        public static string PillarCompassCode(int pillarIndex)
        {
            switch (pillarIndex)
            {
                case 0: return "NE";
                case 1: return "SE";
                case 2: return "NW";
                default: return "SW";
            }
        }

        public static string PillarOrderLabel(int pillarIndex) => PillarOrderLabel(pillarIndex, english: false);

        public static string PillarOrderLabel(int pillarIndex, bool english)
        {
            switch (pillarIndex)
            {
                case 0: return english ? "1st Northeast (NE)" : "1º Nordeste (NE)";
                case 1: return english ? "2nd Southeast (SE)" : "2º Sudeste (SE)";
                case 2: return english ? "3rd Northwest (NW)" : "3º Noroeste (NW)";
                default: return english ? "4th Southwest (SW)" : "4º Sudoeste (SW)";
            }
        }

        public static string FormatNextPillarObjective(Chapter01TrilogyProgressState s) =>
            FormatNextPillarObjective(s, english: false);

        public static string FormatNextPillarObjective(Chapter01TrilogyProgressState s, bool english)
        {
            int next = NextUnactivatedPillarIndex(s);
            int done = CountActivated(s);
            if (next < 0)
                return english ? "All 4 pillars have been activated." : "Todos os 4 pilares foram ativados.";
            bool revealHint = s != null && s.CenarioBPillarWrongAttempts >= KharDunPillarPuzzleData.AttemptsBeforePartnerSolves;
            if (!revealHint)
            {
                return english
                    ? $"Pillars {done}/4 activated. Next: {PillarOrderLabel(next, true)} — consult the floor tablet symbols."
                    : $"Pilares {done}/4 ativados. Próximo: {PillarOrderLabel(next, false)} — observe os símbolos da Placa no chão.";
            }
            var sol = KharDunPillarPuzzleData.Solution;
            string symName = KharDunPillarPuzzleData.SymbolName(sol[next], english);
            return english
                ? $"Pillars {done}/4 activated. Hint (2 errors) — Next: {PillarOrderLabel(next, true)} — {symName}."
                : $"Pilares {done}/4 ativados. Pista (2 erros) — Próximo: {PillarOrderLabel(next, false)} — {symName}.";
        }

        /// <summary>Escolha no modal. Pode trocar o símbolo de um pilar enquanto faltam pilares; no 4º, avalia.</summary>
        public static PillarChoiceOutcome Choose(Chapter01TrilogyProgressState s, int pillarIndex, CavernPillarSymbol symbol)
        {
            if (!CanChoose(s, pillarIndex)) return PillarChoiceOutcome.Rejected;
            s.CenarioBPillarChosenSymbols[pillarIndex] = (int)symbol;
            SyncLegacyFaces(s);
            if (!AllSet(s))
            {
                s.ActiveObjectiveText = FormatNextPillarObjective(s);
                return PillarChoiceOutcome.PillarSet;
            }

            if (IsCorrect(s))
            {
                MarkSolved(s, byPartner: false);
                return PillarChoiceOutcome.CorrectCombination;
            }

            s.CenarioBPillarWrongAttempts++;
            s.CenarioBStoneAmbushCount++;
            if (s.CenarioBPillarWrongAttempts >= KharDunPillarPuzzleData.AttemptsBeforePartnerSolves)
            {
                s.ActiveObjectiveText = "Valerius Korr: \"" + KharDunPillarPuzzleData.PartnerLine + "\"";
                return PillarChoiceOutcome.PartnerTakesOver;
            }
            s.CenarioBPillarWarActive = true;
            s.ActiveObjectiveText = $"Combinação errada! Os pilares ficaram vermelhos — sobreviva aos {KharDunPillarPuzzleData.WarMonsterCount} monstros das trevas. (Tentativa {s.CenarioBPillarWrongAttempts}/{KharDunPillarPuzzleData.AttemptsBeforePartnerSolves})";
            return PillarChoiceOutcome.WrongCombination;
        }

        /// <summary>Valerius resolve (depois do 2º erro).</summary>
        public static void ApplyPartnerSolve(Chapter01TrilogyProgressState s)
        {
            if (s == null) return;
            Normalize(s);
            var sol = KharDunPillarPuzzleData.Solution;
            for (int i = 0; i < 4; i++) s.CenarioBPillarChosenSymbols[i] = (int)sol[i];
            MarkSolved(s, byPartner: true);
        }

        private static void MarkSolved(Chapter01TrilogyProgressState s, bool byPartner)
        {
            s.CenarioBPillarPuzzleSolved = true;
            s.CenarioBPillarSolvedByPartner = byPartner;
            s.CenarioBPillarWarActive = false;
            s.CenarioBCrystalBridgeMaterialized = true;
            SyncLegacyFaces(s);
            s.ActiveObjectiveText = byPartner
                ? "Valerius alinhou os 4 Pilares! A Ponte de Cristal se materializou — pegue o Cristal Flutuante."
                : "ENIGMA RESOLVIDO! Os 4 Pilares brilham em roxo e azul — a Ponte de Cristal se materializou.";
        }

        /// <summary>Todos os monstros da guerra morreram: pilares apagam para tentar de novo (as tentativas ficam).</summary>
        public static void OnWarCleared(Chapter01TrilogyProgressState s)
        {
            if (s == null) return;
            Normalize(s);
            if (s.CenarioBPillarPuzzleSolved) return;
            s.CenarioBPillarWarActive = false;
            ResetChoices(s);
            s.ActiveObjectiveText = "Os monstros caíram. Os pilares apagaram — tente outra combinação (leia a Placa!).";
        }

        /// <summary>
        /// Morte do herói: o rewind recarrega o snapshot do checkpoint; aqui a guerra acaba, os pilares resetam e os erros
        /// acumulados NÃO voltam (para o Valerius ajudar no 2º). Chame DEPOIS do rewind com o número guardado antes.
        /// </summary>
        public static void OnHeroDeathReset(Chapter01TrilogyProgressState s, int attemptsBeforeRewind)
        {
            if (s == null) return;
            Normalize(s);
            if (attemptsBeforeRewind > s.CenarioBPillarWrongAttempts) s.CenarioBPillarWrongAttempts = attemptsBeforeRewind;
            if (s.CenarioBPillarPuzzleSolved) return;
            s.CenarioBPillarWarActive = false;
            ResetChoices(s);
            s.ActiveObjectiveText = "Você voltou ao checkpoint. Os 4 pilares apagaram — tente de novo.";
        }

        private static void ResetChoices(Chapter01TrilogyProgressState s)
        {
            for (int i = 0; i < 4; i++) s.CenarioBPillarChosenSymbols[i] = -1;
            SyncLegacyFaces(s);
        }

        public static PillarGlowState GlowStateOf(Chapter01TrilogyProgressState s, int pillarIndex)
        {
            if (s == null || pillarIndex < 0 || pillarIndex > 3) return PillarGlowState.Dormant;
            Normalize(s);
            if (s.CenarioBPillarPuzzleSolved) return PillarGlowState.Solved;
            if (s.CenarioBPillarWarActive) return PillarGlowState.Wrong;
            return s.CenarioBPillarChosenSymbols[pillarIndex] >= 0 ? PillarGlowState.Activated : PillarGlowState.Dormant;
        }

        /// <summary>Mantém o campo antigo (faces) coerente para os testes/sistemas que ainda leem CenarioBPillarFaces.</summary>
        private static void SyncLegacyFaces(Chapter01TrilogyProgressState s)
        {
            if (s.CenarioBPillarFaces == null || s.CenarioBPillarFaces.Length != 4) s.CenarioBPillarFaces = new[] { 2, 0, 3, 1 };
            for (int i = 0; i < 4; i++)
                if (s.CenarioBPillarChosenSymbols[i] >= 0) s.CenarioBPillarFaces[i] = s.CenarioBPillarChosenSymbols[i];
        }
    }

    /// <summary>
    /// Máquina de estados pura para hover, pressão, símbolo atualmente gravado no pilar e confirmação por clique
    /// dos 4 cartões do modal do Pilar do Enigma. Garante que passar o mouse jamais deixe cartões presos acesos.
    /// </summary>
    public sealed class PillarCardSelectionState
    {
        public const int CardCount = 4;
        public const float ConfirmBurstSeconds = 0.24f;
        private const float HoverFadeInSpeed = 10.5f;
        private const float HoverFadeOutSpeed = 8.5f;
        private const float PressLerpSpeed = 18f;

        private readonly float[] _hoverIntensity = new float[CardCount];
        private readonly float[] _pressIntensity = new float[CardCount];

        public int CurrentSymbolIndex { get; private set; } = -1;
        public int HoveredIndex { get; private set; } = -1;
        public int PressedIndex { get; private set; } = -1;
        public int ConfirmingIndex { get; private set; } = -1;
        public float ConfirmProgress { get; private set; }
        public bool IsConfirming => ConfirmingIndex >= 0;

        public void Reset(int currentSymbolIndex)
        {
            CurrentSymbolIndex = IsValidIndex(currentSymbolIndex) ? currentSymbolIndex : -1;
            HoveredIndex = -1;
            PressedIndex = -1;
            ConfirmingIndex = -1;
            ConfirmProgress = 0f;
            for (int i = 0; i < CardCount; i++)
            {
                _hoverIntensity[i] = 0f;
                _pressIntensity[i] = 0f;
            }
        }

        public bool OnPointerEnter(int index)
        {
            if (IsConfirming || !IsValidIndex(index)) return false;
            if (HoveredIndex == index) return false;
            HoveredIndex = index;
            return true;
        }

        public void OnPointerExit(int index)
        {
            if (HoveredIndex == index) HoveredIndex = -1;
            if (PressedIndex == index) PressedIndex = -1;
        }

        public void ClearHoverIfOutside(int index)
        {
            if (IsConfirming) return;
            OnPointerExit(index);
        }

        public void OnPointerDown(int index)
        {
            if (IsConfirming || !IsValidIndex(index)) return;
            HoveredIndex = index;
            PressedIndex = index;
        }

        public void OnPointerUp(int index)
        {
            if (PressedIndex == index) PressedIndex = -1;
        }

        public bool TryBeginConfirm(int index)
        {
            if (IsConfirming || !IsValidIndex(index)) return false;
            ConfirmingIndex = index;
            HoveredIndex = index;
            PressedIndex = -1;
            ConfirmProgress = 0f;
            _hoverIntensity[index] = 1f;
            _pressIntensity[index] = 0f;
            return true;
        }

        /// <summary>
        /// Avança as curvas de hover/pressão e o pulso cósmico de confirmação.
        /// Retorna true no frame em que a confirmação termina e informa o índice escolhido em <paramref name="completedIndex"/>.
        /// </summary>
        public bool Tick(float dt, out int completedIndex)
        {
            completedIndex = -1;
            float clampedDt = dt < 0f ? 0f : (dt > 0.1f ? 0.1f : dt);

            for (int i = 0; i < CardCount; i++)
            {
                bool activeHover = IsConfirming ? (ConfirmingIndex == i) : (HoveredIndex == i);
                float targetHover = activeHover ? 1f : 0f;
                float speed = activeHover ? HoverFadeInSpeed : HoverFadeOutSpeed;
                _hoverIntensity[i] = MoveTowards(_hoverIntensity[i], targetHover, clampedDt * speed);

                float targetPress = (!IsConfirming && PressedIndex == i) ? 1f : 0f;
                _pressIntensity[i] = MoveTowards(_pressIntensity[i], targetPress, clampedDt * PressLerpSpeed);
            }

            if (IsConfirming)
            {
                ConfirmProgress += clampedDt / ConfirmBurstSeconds;
                if (ConfirmProgress >= 1f)
                {
                    ConfirmProgress = 1f;
                    completedIndex = ConfirmingIndex;
                    ConfirmingIndex = -1;
                    return true;
                }
            }

            return false;
        }

        public float GetHoverIntensity(int index) => IsValidIndex(index) ? _hoverIntensity[index] : 0f;
        public float GetPressIntensity(int index) => IsValidIndex(index) ? _pressIntensity[index] : 0f;
        public bool IsCurrentActiveSymbol(int index) => IsValidIndex(index) && index == CurrentSymbolIndex;

        private static bool IsValidIndex(int index) => index >= 0 && index < CardCount;

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }
    }
}
