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
        DecisionResolved = 5,
        CavernCollapsingToDoor = 6
    }

    public enum CenarioCDilemmaChoice
    {
        None = 0,
        SaveCidadeDoKoor = 1,      // Opção 1: Salvar todos da Vila de Koor e dar a volta (fala com O Anão -> 02:00 para sair pela entrada -> GANHA LEALDADE DE KORR!)
        AbandonCityGoDirect = 2    // Opção 2: abandono — transição curta + herói na saída da caverna (Cenário A); vídeo da vila caindo; cicatriz futura com Korr
    }

    /// <summary>
    /// Máquina de estados cinematográfica do clímax do Cenário C (Colosso Subterrâneo · Khar-Dûn):
    /// 1. Ao entrar na arena do BOSS -> grava automaticamente um Checkpoint Pré-Boss (sem sobrescrever os 4 slots manuais!).
    /// 2. Ao vencer o Colosso Subterrâneo -> toca o vídeo da derrota do Boss ("cenarioC_colosso_tremor").
    /// 3. Ao terminar o vídeo -> pedras começam a cair do teto da caverna em loop (CavernCollapsingToDoor) e o minimapa guia até a porta de saída.
    /// 4. Ao chegar perto da porta de saída -> abre o dilema em câmera lenta (7,0s reais para decidir):
    ///    - Se passar de 7s sem escolher -> MORRE no desabamento e volta ao Checkpoint da entrada do Boss (precisa matar o Boss de novo!).
    ///    - Opção 1 (Salvar todos da Vila de Koor e dar a volta): saída da frente bloqueia, minimapa guia de volta até O Anão na cidade;
    ///      ao conversar com O Anão inicia contagem regressiva de 2 minutos (02:00) para sair pelo caminho de entrada original (se zerar, morre e enfrenta o Boss de novo!).
    ///    - Opção 2 (Sair o mais rápido possível da caverna sem olhar para trás): transição curta de desabamento
    ///      (flash/tremor + vídeo da queda da Vila de Koor) e o herói é colocado direto na saída da caverna
    ///      (arco do Cenário A), sem atravessar o mapa em evacuação; o fluxo segue como se já tivesse saído.
    /// </summary>
    [Serializable]
    public sealed class KharDunCenarioCBossDilemmaState
    {
        public const float PostBossCollapseDelaySeconds = 5.0f;
        public const float DecisionTimeLimitSeconds = 7.0f;
        public const float EvacuationEscapeTimeLimitSeconds = 120.0f;
        public const float SlowMotionTimeScale = 0.25f;
        public const string TremorVideoCueId = "cenarioC_colosso_tremor";
        public const string KoorFallsVideoCueId = "cenarioC_koor_falls";
        public const string DwarfShipRepairVideoCueId = "cenarioA_dwarf_ship_repair";
        public const string ConsequenceKorrLoyal = "korr_loyal_blood_oath";
        public const string ConsequenceKorrAbandonedFuture = "korr_betrayed_city_scar";

        public CenarioCBossSequencePhase Phase = CenarioCBossSequencePhase.NotEntered;
        public CenarioCDilemmaChoice ChosenOption = CenarioCDilemmaChoice.None;

        public bool BossAutoCheckpointCreated;
        public bool BossDefeated;
        public bool TremorVideoPlayed;
        public bool IsCavernCollapsing;
        public bool KoorFallsVideoPlayed;

        public float RemainingDecisionSeconds = DecisionTimeLimitSeconds;
        public int TimedOutDeathsCount;

        // Consequências imediatas no mapa (Cenário C)
        public bool DirectExitSealed;           // true na Opção 1 -> a saída da frente fecha!
        public bool MustBacktrackThroughEntry;  // true na Opção 1 -> precisa voltar pelo caminho de entrada!
        public bool AwaitingDwarfEvacuationTalk; // true na Opção 1 até conversar com O Anão na cidade!
        public bool DwarfEvacuationTalked;       // true depois de falar com O Anão!
        public bool EvacuationCountdownActive;   // true durante os 2 minutos (120s) de fuga até falar com O Anão e sair pelo portal!
        public float RemainingEvacuationSeconds = EvacuationEscapeTimeLimitSeconds;
        public bool BacktrackEscapeCompleted;

        // Jornada de retorno pelos mapas após escapar da caverna (Cenário C -> Cenário B -> Cenário A -> Nave Acidentada):
        // O timer de 2 minutos serve APENAS para sair da caverna desabando; ao cruzar o portal de entrada do Cenário C,
        // o cronômetro encerra e o herói faz o caminho de volta pelos mapas até a Nave Acidentada (diálogo + vídeo do Anão -> Nave-Mãe).
        public bool PendingReturnToCrashedShip;
        public bool DwarfShipRepairCutsceneCompleted;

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
            IsCavernCollapsing = false;
            AwaitingDwarfEvacuationTalk = false;
            DwarfEvacuationTalked = false;
            EvacuationCountdownActive = false;
            RemainingEvacuationSeconds = EvacuationEscapeTimeLimitSeconds;
            PendingReturnToCrashedShip = false;
            DwarfShipRepairCutsceneCompleted = false;
            Phase = CenarioCBossSequencePhase.BossAutoCheckpointSaved;
            RemainingDecisionSeconds = DecisionTimeLimitSeconds;
        }

        public string OnBossDefeated()
        {
            BossDefeated = true;
            Phase = CenarioCBossSequencePhase.PlayingTremorVideo;
            return TremorVideoCueId;
        }

        /// <summary>
        /// Após 5 segundos da derrota do Boss: ativa o desabamento com pedras caindo do teto da caverna.
        /// </summary>
        public void OnTremorVideoFinishedStartCollapse()
        {
            TremorVideoPlayed = true;
            IsCavernCollapsing = true;
            Phase = CenarioCBossSequencePhase.CavernCollapsingToDoor;
            RemainingDecisionSeconds = DecisionTimeLimitSeconds;
        }

        public void OnTremorVideoFinished()
        {
            TremorVideoPlayed = true;
            IsCavernCollapsing = true;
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
                IsCavernCollapsing = false;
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
                IsCavernCollapsing = true;
                AwaitingDwarfEvacuationTalk = true;
                DwarfEvacuationTalked = false;
                // Inicia o timer de 2 minutos (120s) imediatamente ao fazer a escolha!
                EvacuationCountdownActive = true;
                RemainingEvacuationSeconds = EvacuationEscapeTimeLimitSeconds;
                BacktrackEscapeCompleted = false;
                KorrLoyaltyEarned = true;
                KorrCityAbandoned = false;
                FutureKorrConsequenceTag = ConsequenceKorrLoyal;
                resultBanner = "Você escolheu salvar todos da Vila de Koor! Você tem 2 minutos — corra de volta à cidade, fale com O Anão e saia pela entrada!";
                return true;
            }

            if (choice == CenarioCDilemmaChoice.AbandonCityGoDirect)
            {
                ChosenOption = choice;
                Phase = CenarioCBossSequencePhase.DecisionResolved;
                DirectExitSealed = false;
                MustBacktrackThroughEntry = false;
                IsCavernCollapsing = false;
                AwaitingDwarfEvacuationTalk = false;
                DwarfEvacuationTalked = false;
                EvacuationCountdownActive = false;
                BacktrackEscapeCompleted = true;
                KorrLoyaltyEarned = false;
                KorrCityAbandoned = true;
                FutureKorrConsequenceTag = ConsequenceKorrAbandonedFuture;
                resultBanner = "Você saiu o mais rápido possível da caverna sem olhar para trás. A Vila de Koor sucumbiu ao desabamento...";
                return true;
            }

            resultBanner = "Escolha inválida.";
            return false;
        }

        /// <summary>
        /// Chamado no instante em que o jogador conversa com O Anão durante o desabamento (Opção 1):
        /// inicia a evacuação da vila mantendo ativo o cronômetro de 2 minutos até escapar pela entrada original!
        /// </summary>
        public bool TryStartDwarfEvacuationCountdown(out string message)
        {
            if (ChosenOption != CenarioCDilemmaChoice.SaveCidadeDoKoor || !AwaitingDwarfEvacuationTalk)
            {
                message = "A evacuação com O Anão não está pendente no momento.";
                return false;
            }

            AwaitingDwarfEvacuationTalk = false;
            DwarfEvacuationTalked = true;
            if (!EvacuationCountdownActive || RemainingEvacuationSeconds <= 0f)
                RemainingEvacuationSeconds = EvacuationEscapeTimeLimitSeconds;
            EvacuationCountdownActive = true;
            IsCavernCollapsing = true;
            message = "O Anão começou a evacuar a Vila de Koor! Corra de volta pela entrada original da caverna antes do tempo acabar!";
            return true;
        }

        /// <summary>
        /// Avança a contagem regressiva de 2 minutos (120s) de fuga da caverna.
        /// Retorna true se o tempo zerar (jogador morre no desabamento e precisa matar o Boss de novo!).
        /// </summary>
        public bool TickEvacuationEscape(float deltaSeconds)
        {
            if (!EvacuationCountdownActive || BacktrackEscapeCompleted) return false;
            if (deltaSeconds <= 0f) return false;

            RemainingEvacuationSeconds = Math.Max(0f, RemainingEvacuationSeconds - deltaSeconds);
            if (RemainingEvacuationSeconds <= 0f)
            {
                EvacuationCountdownActive = false;
                IsCavernCollapsing = false;
                AwaitingDwarfEvacuationTalk = false;
                DwarfEvacuationTalked = false;
                Phase = CenarioCBossSequencePhase.TimedOutDeath;
                BossDefeated = false; // Morreu nos 2 minutos -> precisa matar o Boss de novo!
                TimedOutDeathsCount++;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Chamado ao cruzar a saída/portal de entrada do Cenário C dentro do tempo de fuga (2 minutos / 02:00):
        /// encerra o desabamento e o cronômetro imediatamente e inicia a jornada de volta pelos mapas
        /// (Cenário C → Cenário B → Cenário A → Nave Acidentada) antes de embarcar na Nave-Mãe.
        /// </summary>
        public void BeginReturnJourneyToCrashedShip()
        {
            IsCavernCollapsing = false;
            AwaitingDwarfEvacuationTalk = false;
            EvacuationCountdownActive = false;
            PendingReturnToCrashedShip = true;
            DwarfShipRepairCutsceneCompleted = false;
        }

        /// <summary>
        /// Chamado na Nave Acidentada (Cenário A) após o diálogo com O Anão e o vídeo de conserto da nave.
        /// </summary>
        public void CompleteReturnToCrashedShipAndRepair()
        {
            PendingReturnToCrashedShip = false;
            if (!KorrCityAbandoned)
                DwarfShipRepairCutsceneCompleted = true;
            OnCompletedBacktrackToEntry();
        }

        public void OnCompletedBacktrackToEntry()
        {
            if (MustBacktrackThroughEntry)
                BacktrackEscapeCompleted = true;
            IsCavernCollapsing = false;
            AwaitingDwarfEvacuationTalk = false;
            EvacuationCountdownActive = false;
            PendingReturnToCrashedShip = false;
        }

        public void ResetToBossEntryCheckpoint()
        {
            Phase = CenarioCBossSequencePhase.BossAutoCheckpointSaved;
            BossAutoCheckpointCreated = true;
            BossDefeated = false;
            TremorVideoPlayed = false;
            IsCavernCollapsing = false;
            KoorFallsVideoPlayed = false;
            ChosenOption = CenarioCDilemmaChoice.None;
            RemainingDecisionSeconds = DecisionTimeLimitSeconds;
            DirectExitSealed = false;
            MustBacktrackThroughEntry = false;
            AwaitingDwarfEvacuationTalk = false;
            DwarfEvacuationTalked = false;
            EvacuationCountdownActive = false;
            RemainingEvacuationSeconds = EvacuationEscapeTimeLimitSeconds;
            BacktrackEscapeCompleted = false;
            PendingReturnToCrashedShip = false;
            DwarfShipRepairCutsceneCompleted = false;
            KorrLoyaltyEarned = false;
            KorrCityAbandoned = false;
            FutureKorrConsequenceTag = "";
        }
    }
}
