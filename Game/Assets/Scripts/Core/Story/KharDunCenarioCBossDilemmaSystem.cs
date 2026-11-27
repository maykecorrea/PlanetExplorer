using System;

namespace PlanetDiscover.Core.Story
{
    public enum CenarioCBossSequencePhase
    {
        NotEntered = 0,
        BossAutoCheckpointSaved = 1,
        PlayingTremorVideo = 2,
        SlowMoDecisionActive = 3,
        TimedOutDeath = 4,
        DecisionResolved = 5
    }

    public enum CenarioCDilemmaChoice
    {
        None = 0,
        SaveCidadeDoKoor = 1,      // Opção 1: Ajudar Korr a salvar a cidade (saída direta fecha -> volta tudo pela entrada -> GANHA LEALDADE DE KORR!)
        AbandonCityGoDirect = 2    // Opção 2: Não salvar a cidade e ir direto (escape rápido -> SEM lealdade -> efeito futuro com Korr!)
    }

    /// <summary>
    /// Máquina de estados cinematográfica do clímax do Cenário C (Colosso Subterrâneo · Khar-Dûn):
    /// 1. Ao entrar na arena do BOSS -> grava automaticamente um Checkpoint Pré-Boss (sem sobrescrever os 4 slots manuais!).
    /// 2. Ao vencer o Colosso Subterrâneo -> dispara o vídeo do tremor/desabamento ("cenarioC_colosso_tremor").
    /// 3. Ao terminar o vídeo -> volta para o jogador em CÂMERA LENTA (0.25×) com exatamente 7,0 segundos reais para decidir:
    ///    - Se passar de 7s sem escolher -> MORRE no desabamento e volta ao Checkpoint da entrada do Boss (precisa matar o Boss de novo!).
    ///    - Opção 1 (Ajudar Korr a salvar a Cidade do Koor): saída direta fecha, precisa voltar todo o caminho pela mesma entrada, GANHA a Lealdade de Korr!
    ///    - Opção 2 (Não salvar a cidade e ir direto): sai direto, mas grava cicatriz permanente com efeito futuro no game!
    /// </summary>
    [Serializable]
    public sealed class KharDunCenarioCBossDilemmaState
    {
        public const float DecisionTimeLimitSeconds = 7.0f;
        public const float SlowMotionTimeScale = 0.25f;
        public const string TremorVideoCueId = "cenarioC_colosso_tremor";
        public const string ConsequenceKorrLoyal = "korr_loyal_blood_oath";
        public const string ConsequenceKorrAbandonedFuture = "korr_betrayed_city_scar";

        public CenarioCBossSequencePhase Phase = CenarioCBossSequencePhase.NotEntered;
        public CenarioCDilemmaChoice ChosenOption = CenarioCDilemmaChoice.None;

        public bool BossAutoCheckpointCreated;
        public bool BossDefeated;
        public bool TremorVideoPlayed;

        public float RemainingDecisionSeconds = DecisionTimeLimitSeconds;
        public int TimedOutDeathsCount;

        // Consequências imediatas no mapa (Cenário C)
        public bool DirectExitSealed;           // true na Opção 1 -> a saída fecha!
        public bool MustBacktrackThroughEntry;  // true na Opção 1 -> precisa voltar tudo pela mesma entrada!
        public bool BacktrackEscapeCompleted;

        // Consequências permanentes para o futuro do jogo (persistidas nos 4 slots de Save!)
        public bool KorrLoyaltyEarned;
        public bool KorrCityAbandoned;
        public string FutureKorrConsequenceTag = "";

        public bool IsSlowMoActive => Phase == CenarioCBossSequencePhase.SlowMoDecisionActive;

        public void OnEnterBossArena()
        {
            if (Phase == CenarioCBossSequencePhase.DecisionResolved) return;
            BossAutoCheckpointCreated = true;
            BossDefeated = false;
            TremorVideoPlayed = false;
            Phase = CenarioCBossSequencePhase.BossAutoCheckpointSaved;
            RemainingDecisionSeconds = DecisionTimeLimitSeconds;
        }

        public string OnBossDefeated()
        {
            BossDefeated = true;
            Phase = CenarioCBossSequencePhase.PlayingTremorVideo;
            return TremorVideoCueId;
        }

        public void OnTremorVideoFinished()
        {
            TremorVideoPlayed = true;
            Phase = CenarioCBossSequencePhase.SlowMoDecisionActive;
            RemainingDecisionSeconds = DecisionTimeLimitSeconds;
        }

        /// <summary>
        /// Avança o cronômetro de 7 segundos em tempo real (unscaledDeltaSeconds).
        /// Retorna true se o tempo zerou e o jogador MORREU (precisa matar o Boss de novo!).
        /// </summary>
        public bool TickSlowMoDecision(float unscaledDeltaSeconds)
        {
            if (Phase != CenarioCBossSequencePhase.SlowMoDecisionActive) return false;
            if (unscaledDeltaSeconds <= 0f) return false;

            RemainingDecisionSeconds = Math.Max(0f, RemainingDecisionSeconds - unscaledDeltaSeconds);
            if (RemainingDecisionSeconds <= 0f)
            {
                Phase = CenarioCBossSequencePhase.TimedOutDeath;
                BossDefeated = false; // Morreu no desabamento -> precisa matar o Boss de novo!
                TimedOutDeathsCount++;
                return true;
            }
            return false;
        }

        public bool TryChooseOption(CenarioCDilemmaChoice choice, out string resultBanner)
        {
            if (Phase != CenarioCBossSequencePhase.SlowMoDecisionActive || RemainingDecisionSeconds <= 0f)
            {
                resultBanner = "Tempo esgotado! Você morreu no desabamento e precisa enfrentar o Colosso Subterrâneo novamente.";
                return false;
            }

            if (choice == CenarioCDilemmaChoice.SaveCidadeDoKoor)
            {
                ChosenOption = choice;
                Phase = CenarioCBossSequencePhase.DecisionResolved;
                DirectExitSealed = true;
                MustBacktrackThroughEntry = true;
                BacktrackEscapeCompleted = false;
                KorrLoyaltyEarned = true;
                KorrCityAbandoned = false;
                FutureKorrConsequenceTag = ConsequenceKorrLoyal;
                resultBanner = "Você ajudou Korr a salvar a Cidade do Koor! A saída direta desabou — volte tudo pela entrada original. [LEALDADE DE KORR CONQUISTADA]";
                return true;
            }

            if (choice == CenarioCDilemmaChoice.AbandonCityGoDirect)
            {
                ChosenOption = choice;
                Phase = CenarioCBossSequencePhase.DecisionResolved;
                DirectExitSealed = false;
                MustBacktrackThroughEntry = false;
                BacktrackEscapeCompleted = true;
                KorrLoyaltyEarned = false;
                KorrCityAbandoned = true;
                FutureKorrConsequenceTag = ConsequenceKorrAbandonedFuture;
                resultBanner = "Você seguiu direto pela saída sem salvar a Cidade do Koor. Korr jamais esquecerá essa escolha no futuro...";
                return true;
            }

            resultBanner = "Escolha inválida.";
            return false;
        }

        public void OnCompletedBacktrackToEntry()
        {
            if (MustBacktrackThroughEntry)
                BacktrackEscapeCompleted = true;
        }

        public void ResetToBossEntryCheckpoint()
        {
            Phase = CenarioCBossSequencePhase.BossAutoCheckpointSaved;
            BossAutoCheckpointCreated = true;
            BossDefeated = false;
            TremorVideoPlayed = false;
            ChosenOption = CenarioCDilemmaChoice.None;
            RemainingDecisionSeconds = DecisionTimeLimitSeconds;
            DirectExitSealed = false;
            MustBacktrackThroughEntry = false;
            BacktrackEscapeCompleted = false;
        }
    }
}
