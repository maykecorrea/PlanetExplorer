using System;
using PlanetDiscover.Core.Base;

namespace PlanetDiscover.Core.SquadBattle
{
    public enum TerraNovaTutorialStep
    {
        Step1_BuildBase = 1,
        Step2_BuildMinersAndGather = 2,
        Step3_TrainSoldiers = 3,
        Step4_CommandAttack = 4,
        Completed = 5
    }

    /// <summary>
    /// Máquina de estados pura (sem Unity) do tutorial guiado interativo de Terra Nova.
    /// Cada passo avança automaticamente quando o jogador executa a ação real no campo de batalha.
    /// </summary>
    public sealed class TerraNovaRtsTutorialState
    {
        private bool _justCompleted;
        private int _pendingQueuedMiners;
        private int _totalPendingQueuedMiners;

        public TerraNovaTutorialStep Step { get; private set; } = TerraNovaTutorialStep.Step1_BuildBase;
        public bool Skipped { get; private set; }
        public bool BaseEstablished { get; private set; }
        public int MinersBuilt { get; private set; }
        public int MinersQueuedInStep { get; private set; }
        public int MinersCompletedInStep { get; private set; }
        public int MineralsDelivered { get; private set; }
        public int MetalsDelivered { get; private set; }
        public int OrganicDelivered { get; private set; }
        public int BaselineMineralsDelivered { get; private set; }
        public int BaselineMetalsDelivered { get; private set; }
        public int BaselineOrganicDelivered { get; private set; }
        public int SoldiersTrained { get; private set; }
        public bool AttackCommandIssued { get; private set; }

        public int MineralsDeliveredInStep => Math.Max(0, MineralsDelivered - BaselineMineralsDelivered);
        public int MetalsDeliveredInStep => Math.Max(0, MetalsDelivered - BaselineMetalsDelivered);
        public int OrganicDeliveredInStep => Math.Max(0, OrganicDelivered - BaselineOrganicDelivered);

        public bool IsActive => !Skipped && Step != TerraNovaTutorialStep.Completed;
        public bool IsCompleted => Step == TerraNovaTutorialStep.Completed;

        /// <summary>Segura as ondas automáticas durante os Passos 1-3 para o jogador aprender sem pressão.</summary>
        public bool ShouldHoldEnemyWaves => IsActive && Step < TerraNovaTutorialStep.Step4_CommandAttack;

        public event Action<TerraNovaTutorialStep> OnStepChanged;

        /// <summary>Disparado uma única vez quando o tutorial é concluído ou pulado (persistência).</summary>
        public Action OnCompletedCallback;

        public int StepNumber => Step == TerraNovaTutorialStep.Completed ? 4 : (int)Step;

        public string HighlightedActionKey
        {
            get
            {
                switch (Step)
                {
                    case TerraNovaTutorialStep.Step1_BuildBase: return "base";
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather: return "miner";
                    case TerraNovaTutorialStep.Step3_TrainSoldiers: return "soldier";
                    case TerraNovaTutorialStep.Step4_CommandAttack: return "attack";
                    default: return "";
                }
            }
        }

        public string StepTitle
        {
            get
            {
                switch (Step)
                {
                    case TerraNovaTutorialStep.Step1_BuildBase:
                        return LocalizationCatalog.T(
                            "PASSO 1/4 - COLOCAR BASE PRINCIPAL",
                            "STEP 1/4 - PLACE MAIN BASE");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return LocalizationCatalog.T(
                            "PASSO 2/4 - COLHER RECURSOS",
                            "STEP 2/4 - GATHER RESOURCES");
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return LocalizationCatalog.T(
                            "PASSO 3/4 - CRIAR SOLDADOS",
                            "STEP 3/4 - TRAIN SOLDIERS");
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return LocalizationCatalog.T(
                            "PASSO 4/4 - COMANDAR E LUTAR COM O HERÓI",
                            "STEP 4/4 - COMMAND AND FIGHT WITH HERO");
                    default:
                        return LocalizationCatalog.T(
                            "BATALHA RTS ATIVA - CONQUISTE TERRA NOVA",
                            "RTS BATTLE ACTIVE - CONQUER TERRA NOVA");
                }
            }
        }

        public string StepInstruction
        {
            get
            {
                switch (Step)
                {
                    case TerraNovaTutorialStep.Step1_BuildBase:
                        return LocalizationCatalog.T(
                            "Clique em [B] -> Cidadela (ou no botão Colocar Base) para posicionar sua Base Principal com o fantasma de encaixe; seu coletor construirá a estrutura. " + StepTacticalTip,
                            "Click [B] -> Citadel (or the Place Base button) to position your Main Base using the ghost preview; your collector will build it. " + StepTacticalTip);
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return LocalizationCatalog.T(
                            "Colete Cristal, Metal e Matéria Orgânica com os 3 coletores (Minerador, Drone e Golem). Clique direito nos veios, use [.] para coletor ocioso e clique em Minerador. " + StepTacticalTip,
                            "Gather Crystal, Metal, and Organic Matter with the 3 collectors (Miner, Drone, and Golem). Right-click veins, press [.] for an idle collector, and click Miner. " + StepTacticalTip);
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return LocalizationCatalog.T(
                            "Use Quartel, Santuário e Hangar respeitando o limite de Suprimento. Clique em Soldado (ou use a fila do Quartel) para recrutar tropas. " + StepTacticalTip,
                            "Use Barracks, Sanctum, and Hangar within your Supply cap. Click Soldier (or use the Barracks queue) to recruit troops. " + StepTacticalTip);
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return LocalizationCatalog.T(
                            "Use Atacar Base, Defender ou Seguir Herói para suas tropas. No Herói: F1-F3 seleciona, Q/E/R/F ativa skills, [V] alterna movimento livre + câmera e [G] ativa Defesa (+45% DR). " + StepTacticalTip,
                            "Use Attack Base, Defend, or Follow Hero for your troops. On Heroes: F1-F3 selects, Q/E/R/F casts skills, [V] toggles free-move + camera follow, and [G] toggles Guard (+45% DR). " + StepTacticalTip);
                    default:
                        return LocalizationCatalog.T(
                            "Destrua a Cidadela Arconde para conquistar Terra Nova e liberar o Modo Colonização! " + StepTacticalTip,
                            "Destroy the Archon Citadel to conquer Terra Nova and unlock Colonization Mode! " + StepTacticalTip);
                }
            }
        }

        public string StepTacticalTip
        {
            get
            {
                switch (Step)
                {
                    case TerraNovaTutorialStep.Step1_BuildBase:
                        return LocalizationCatalog.T(
                            "Dica: estruturas que não são depósito exigem pelo menos 2,5 células de distância dos veios.",
                            "Tip: non-dropoff structures require at least 2.5 tiles of clearance from resource veins.");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return LocalizationCatalog.T(
                            "Dica: acima de 50 e 80 de suprimento o Upkeep reduz a renda de coleta.",
                            "Tip: above 50 and 80 supply, Upkeep reduces gathering income.");
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return LocalizationCatalog.T(
                            "Dica: combine camadas Ground, Air e Cosmic (Hangar Nv.3+ e Torre Nv.4+) e use [T]/[Y].",
                            "Tip: combine Ground, Air, and Cosmic layers (Hangar Lv.3+ and Tower Lv.4+) and check [T]/[Y].");
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return LocalizationCatalog.T(
                            "Dica: clique direito nas skills para Autocast e use [O] para Ataque Orbital.",
                            "Tip: right-click unit skills for Autocast and use [O] for Orbital Strike.");
                    default:
                        return LocalizationCatalog.T(
                            "Resumo: [B] Construir, [.] Coletor ocioso, F1-F3 e Q/E/R/F Heróis, [V] WASD e [G] Defesa (+45% DR).",
                            "Summary: [B] Build, [.] Idle collector, F1-F3 and Q/E/R/F Heroes, [V] WASD, and [G] Guard (+45% DR).");
                }
            }
        }

        public string StepProgressText
        {
            get
            {
                switch (Step)
                {
                    case TerraNovaTutorialStep.Step1_BuildBase:
                        return BaseEstablished
                            ? LocalizationCatalog.T("Base Principal [OK]", "Main Base [OK]")
                            : LocalizationCatalog.T("Base Principal: 0/1", "Main Base: 0/1");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        string mOk = MinersCompletedInStep >= 1
                            ? LocalizationCatalog.T("Minerador [OK]", "Miner [OK]")
                            : (_pendingQueuedMiners > 0
                                ? LocalizationCatalog.T($"Minerador (fila {_pendingQueuedMiners})", $"Miner (queued {_pendingQueuedMiners})")
                                : LocalizationCatalog.T($"Minerador {MinersCompletedInStep}/1", $"Miner {MinersCompletedInStep}/1"));
                        string minOk = MineralsDeliveredInStep > 0
                            ? LocalizationCatalog.T("Cristal [OK]", "Crystal [OK]")
                            : LocalizationCatalog.T("Cristal ...", "Crystal ...");
                        string metOk = MetalsDeliveredInStep > 0
                            ? LocalizationCatalog.T("Metal [OK]", "Metal [OK]")
                            : LocalizationCatalog.T("Metal ...", "Metal ...");
                        string orgOk = OrganicDeliveredInStep > 0
                            ? LocalizationCatalog.T("Orgânica [OK]", "Organic [OK]")
                            : LocalizationCatalog.T("Orgânica ...", "Organic ...");
                        return $"{mOk} | {minOk} | {metOk} | {orgOk}";
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return SoldiersTrained >= 1
                            ? LocalizationCatalog.T("Soldado pronto [OK]", "Soldier ready [OK]")
                            : LocalizationCatalog.T($"Soldados: {SoldiersTrained}/1", $"Soldiers: {SoldiersTrained}/1");
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return AttackCommandIssued
                            ? LocalizationCatalog.T("Ataque enviado [OK]", "Attack sent [OK]")
                            : LocalizationCatalog.T("Aguardando ordem Atacar Base", "Waiting for Attack Base order");
                    default:
                        return LocalizationCatalog.T("Batalha RTS ao vivo!", "Live RTS battle!");
                }
            }
        }

        public bool ConsumeJustCompleted()
        {
            if (!_justCompleted) return false;
            _justCompleted = false;
            return true;
        }

        public void NotifyBaseEstablished()
        {
            BaseEstablished = true;
            if (Step == TerraNovaTutorialStep.Step1_BuildBase)
                AdvanceTo(TerraNovaTutorialStep.Step2_BuildMinersAndGather);
        }

        /// <summary>Registra um minerador adicionado à fila sem liberar conclusão do Passo 2 antes de concluir.</summary>
        public void NotifyMinerQueued()
        {
            if (Step >= TerraNovaTutorialStep.Completed) return;
            _totalPendingQueuedMiners++;
            if (Step != TerraNovaTutorialStep.Step2_BuildMinersAndGather) return;
            _pendingQueuedMiners++;
            MinersQueuedInStep++;
        }

        public void NotifyMinerBuilt()
        {
            MinersBuilt++;
            if (_totalPendingQueuedMiners > 0) _totalPendingQueuedMiners--;
            if (Step == TerraNovaTutorialStep.Step2_BuildMinersAndGather)
            {
                MinersCompletedInStep++;
                if (_pendingQueuedMiners > 0) _pendingQueuedMiners--;
                else MinersQueuedInStep++;
                CheckStep2Completion();
            }
        }

        /// <summary>Reverte um minerador cancelado da fila (ou contagem de Passo 2) impedindo bypass por fila+cancelamento.</summary>
        public void NotifyMinerCancelled()
        {
            if (Step == TerraNovaTutorialStep.Step2_BuildMinersAndGather)
            {
                if (_pendingQueuedMiners > 0)
                {
                    _pendingQueuedMiners--;
                    if (_totalPendingQueuedMiners > 0) _totalPendingQueuedMiners--;
                    if (MinersQueuedInStep > 0) MinersQueuedInStep--;
                    return;
                }
                if (_totalPendingQueuedMiners > 0)
                {
                    _totalPendingQueuedMiners--;
                    return;
                }
                if (MinersQueuedInStep > 0) MinersQueuedInStep--;
                if (MinersCompletedInStep > 0) MinersCompletedInStep--;
                MinersBuilt = Math.Max(0, MinersBuilt - 1);
                return;
            }
            if (Step < TerraNovaTutorialStep.Completed)
            {
                if (_totalPendingQueuedMiners > 0) { _totalPendingQueuedMiners--; return; }
                if (_pendingQueuedMiners > 0) { _pendingQueuedMiners--; return; }
                MinersBuilt = Math.Max(0, MinersBuilt - 1);
            }
        }

        public void NotifyResourceDelivered(PlanetResourceType type, int amount)
        {
            if (amount <= 0) return;
            if (type == PlanetResourceType.Minerals) MineralsDelivered += amount;
            else if (type == PlanetResourceType.Metals) MetalsDelivered += amount;
            else if (type == PlanetResourceType.OrganicMatter) OrganicDelivered += amount;
            CheckStep2Completion();
        }

        public void NotifySoldierTrained()
        {
            SoldiersTrained++;
            if (Step == TerraNovaTutorialStep.Step3_TrainSoldiers && SoldiersTrained >= 1)
                AdvanceTo(TerraNovaTutorialStep.Step4_CommandAttack);
        }

        public void NotifyAttackCommandIssued()
        {
            if (Step != TerraNovaTutorialStep.Step4_CommandAttack) return;
            AttackCommandIssued = true;
            AdvanceTo(TerraNovaTutorialStep.Completed);
        }

        public void Skip() => SkipAll();

        public void SkipAll()
        {
            if (Step == TerraNovaTutorialStep.Completed) return;
            Skipped = true;
            AdvanceTo(TerraNovaTutorialStep.Completed);
        }

        private void CheckStep2Completion()
        {
            if (Step != TerraNovaTutorialStep.Step2_BuildMinersAndGather) return;
            if (MinersCompletedInStep >= 1 && MineralsDeliveredInStep > 0 && MetalsDeliveredInStep > 0 && OrganicDeliveredInStep > 0)
                AdvanceTo(TerraNovaTutorialStep.Step3_TrainSoldiers);
        }

        private void AdvanceTo(TerraNovaTutorialStep next)
        {
            if (Step == next) return;
            Step = next;
            if (next == TerraNovaTutorialStep.Step2_BuildMinersAndGather)
            {
                BaselineMineralsDelivered = MineralsDelivered;
                BaselineMetalsDelivered = MetalsDelivered;
                BaselineOrganicDelivered = OrganicDelivered;
                MinersQueuedInStep = 0;
                MinersCompletedInStep = 0;
                _pendingQueuedMiners = 0;
            }
            else if (next == TerraNovaTutorialStep.Completed)
            {
                _justCompleted = true;
            }

            OnStepChanged?.Invoke(next);
            if (next == TerraNovaTutorialStep.Completed)
                OnCompletedCallback?.Invoke();
        }
    }
}
