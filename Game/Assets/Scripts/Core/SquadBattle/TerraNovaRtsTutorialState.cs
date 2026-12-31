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
        public bool WasSkipped { get; private set; }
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
                        return ConquestLocalization.T(
                            "tn.tut.step1.title",
                            "PASSO 1/4 - COLOCAR BASE PRINCIPAL",
                            "STEP 1/4 - PLACE MAIN BASE");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return ConquestLocalization.T(
                            "tn.tut.step2.title",
                            "PASSO 2/4 - COLHER RECURSOS",
                            "STEP 2/4 - GATHER RESOURCES");
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return ConquestLocalization.T(
                            "tn.tut.step3.title",
                            "PASSO 3/4 - CRIAR SOLDADOS",
                            "STEP 3/4 - TRAIN SOLDIERS");
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return ConquestLocalization.T(
                            "tn.tut.step4.title",
                            "PASSO 4/4 - COMANDAR E LUTAR COM O HERÓI",
                            "STEP 4/4 - COMMAND AND FIGHT WITH HERO");
                    default:
                        return ConquestLocalization.T(
                            "tn.tut.done.title",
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
                        return ConquestLocalization.Format(
                            "tn.tut.step1.instruction",
                            "Clique em [B] -> Cidadela (ou no botão Colocar Base) para posicionar sua Base Principal com o fantasma de encaixe; seu coletor construirá a estrutura. {0}",
                            "Click [B] -> Citadel (or the Place Base button) to position your Main Base using the ghost preview; your collector will build it. {0}",
                            StepTacticalTip);
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return ConquestLocalization.Format(
                            "tn.tut.step2.instruction",
                            "Colete Cristal, Metal e Matéria Orgânica com os 3 coletores (Minerador, Drone e Golem). Clique direito nos veios, use [.] para coletor ocioso e clique em Minerador. {0}",
                            "Gather Crystal, Metal, and Organic Matter with the 3 collectors (Miner, Drone, and Golem). Right-click veins, press [.] for an idle collector, and click Miner. {0}",
                            StepTacticalTip);
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return ConquestLocalization.Format(
                            "tn.tut.step3.instruction",
                            "Use Quartel, Santuário e Hangar respeitando o limite de Suprimento. Clique em Soldado (ou use a fila do Quartel) para recrutar tropas. {0}",
                            "Use Barracks, Sanctum, and Hangar within your Supply cap. Click Soldier (or use the Barracks queue) to recruit troops. {0}",
                            StepTacticalTip);
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return ConquestLocalization.Format(
                            "tn.tut.step4.instruction",
                            "Use Atacar Base, Defender ou Seguir Herói para suas tropas. No Herói: F1-F3 seleciona, Q/E/R/F ativa skills, [V] alterna movimento livre + câmera e [G] ativa Defesa (+45% DR). {0}",
                            "Use Attack Base, Defend, or Follow Hero for your troops. On Heroes: F1-F3 selects, Q/E/R/F casts skills, [V] toggles free-move + camera follow, and [G] toggles Guard (+45% DR). {0}",
                            StepTacticalTip);
                    default:
                        return ConquestLocalization.Format(
                            "tn.tut.done.instruction",
                            "Destrua a Cidadela Arconde para conquistar Terra Nova e liberar o Modo Colonização! {0}",
                            "Destroy the Archon Citadel to conquer Terra Nova and unlock Colonization Mode! {0}",
                            StepTacticalTip);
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
                        return ConquestLocalization.T(
                            "tn.tut.step1.tip",
                            "Dica: estruturas que não são depósito exigem pelo menos 2,5 células de distância dos veios.",
                            "Tip: non-dropoff structures require at least 2.5 tiles of clearance from resource veins.");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return ConquestLocalization.T(
                            "tn.tut.step2.tip",
                            "Dica: acima de 50 e 80 de suprimento o Upkeep reduz a renda de coleta.",
                            "Tip: above 50 and 80 supply, Upkeep reduces gathering income.");
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return ConquestLocalization.T(
                            "tn.tut.step3.tip",
                            "Dica: combine camadas Ground, Air e Cosmic (Hangar Nv.3+ e Torre Nv.4+) e use [T]/[Y].",
                            "Tip: combine Ground, Air, and Cosmic layers (Hangar Lv.3+ and Tower Lv.4+) and check [T]/[Y].");
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return ConquestLocalization.T(
                            "tn.tut.step4.tip",
                            "Dica: clique direito nas skills para Autocast e use [O] para Ataque Orbital.",
                            "Tip: right-click unit skills for Autocast and use [O] for Orbital Strike.");
                    default:
                        return ConquestLocalization.T(
                            "tn.tut.done.tip",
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
                            ? ConquestLocalization.T("tn.tut.prog.base_ok", "Base Principal [OK]", "Main Base [OK]")
                            : ConquestLocalization.T("tn.tut.prog.base_pending", "Base Principal: 0/1", "Main Base: 0/1");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        string mOk = MinersCompletedInStep >= 1
                            ? ConquestLocalization.T("tn.tut.prog.miner_ok", "Minerador [OK]", "Miner [OK]")
                            : (_pendingQueuedMiners > 0
                                ? ConquestLocalization.Format("tn.tut.prog.miner_queued", "Minerador (fila {0})", "Miner (queued {0})", _pendingQueuedMiners)
                                : ConquestLocalization.Format("tn.tut.prog.miner_count", "Minerador {0}/1", "Miner {0}/1", MinersCompletedInStep));
                        string minOk = MineralsDeliveredInStep > 0
                            ? ConquestLocalization.T("tn.tut.prog.crystal_ok", "Cristal [OK]", "Crystal [OK]")
                            : ConquestLocalization.T("tn.tut.prog.crystal_pending", "Cristal ...", "Crystal ...");
                        string metOk = MetalsDeliveredInStep > 0
                            ? ConquestLocalization.T("tn.tut.prog.metal_ok", "Metal [OK]", "Metal [OK]")
                            : ConquestLocalization.T("tn.tut.prog.metal_pending", "Metal ...", "Metal ...");
                        string orgOk = OrganicDeliveredInStep > 0
                            ? ConquestLocalization.T("tn.tut.prog.organic_ok", "Orgânica [OK]", "Organic [OK]")
                            : ConquestLocalization.T("tn.tut.prog.organic_pending", "Orgânica ...", "Organic ...");
                        return $"{mOk} | {minOk} | {metOk} | {orgOk}";
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return SoldiersTrained >= 1
                            ? ConquestLocalization.T("tn.tut.prog.soldier_ok", "Soldado pronto [OK]", "Soldier ready [OK]")
                            : ConquestLocalization.Format("tn.tut.prog.soldier_count", "Soldados: {0}/1", "Soldiers: {0}/1", SoldiersTrained);
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return AttackCommandIssued
                            ? ConquestLocalization.T("tn.tut.prog.attack_ok", "Ataque enviado [OK]", "Attack sent [OK]")
                            : ConquestLocalization.T("tn.tut.prog.attack_pending", "Aguardando ordem Atacar Base", "Waiting for Attack Base order");
                    default:
                        return ConquestLocalization.T("tn.tut.prog.live_battle", "Batalha RTS ao vivo!", "Live RTS battle!");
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
            else if (_pendingQueuedMiners > _totalPendingQueuedMiners)
            {
                _pendingQueuedMiners = _totalPendingQueuedMiners;
            }
        }

        /// <summary>Reverte um minerador cancelado da fila sem decrementar mineradores já concluídos.</summary>
        public void NotifyMinerCancelled()
        {
            if (Step >= TerraNovaTutorialStep.Completed) return;
            if (_pendingQueuedMiners <= 0 && _totalPendingQueuedMiners <= 0) return;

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
                return;
            }

            if (_totalPendingQueuedMiners > 0) _totalPendingQueuedMiners--;
            if (_pendingQueuedMiners > 0) _pendingQueuedMiners--;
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

        public void NotifyAttackCommandIssued() => NotifyAttackCommandIssued(combatTroopCount: 1);

        /// <summary>Conclui o Passo 4 somente quando a ordem de ataque inclui ao menos uma tropa de combate.</summary>
        public void NotifyAttackCommandIssued(int combatTroopCount)
        {
            if (Step != TerraNovaTutorialStep.Step4_CommandAttack) return;
            if (combatTroopCount <= 0) return;
            AttackCommandIssued = true;
            AdvanceTo(TerraNovaTutorialStep.Completed);
        }

        public void Skip() => SkipAll();

        public void SkipAll()
        {
            if (Step == TerraNovaTutorialStep.Completed) return;
            Skipped = true;
            WasSkipped = true;
            AdvanceTo(TerraNovaTutorialStep.Completed);
        }

        /// <summary>Reinicia o tutorial guiado a partir do passo 1 para replay manual pela UI.</summary>
        public void ResetForReplay()
        {
            Skipped = false;
            WasSkipped = false;
            _justCompleted = false;
            BaseEstablished = false;
            AttackCommandIssued = false;
            SoldiersTrained = 0;
            MinersBuilt = 0;
            _pendingQueuedMiners = 0;
            _totalPendingQueuedMiners = 0;
            MinersQueuedInStep = 0;
            MinersCompletedInStep = 0;
            BaselineMineralsDelivered = MineralsDelivered;
            BaselineMetalsDelivered = MetalsDelivered;
            BaselineOrganicDelivered = OrganicDelivered;
            Step = TerraNovaTutorialStep.Step1_BuildBase;
            OnStepChanged?.Invoke(Step);
        }

        /// <summary>
        /// Verifica se o Passo 2 pode avançar considerando veios esgotados no mapa ou limite de mineradores atingido.
        /// Continua exigindo entrega para todo tipo de recurso que ainda possua veio disponível.
        /// </summary>
        public bool CanAdvanceStep2Fallback(bool hasMineralVeins, bool hasMetalVeins, bool hasOrganicVeins, bool minerCapReached)
        {
            if (Step != TerraNovaTutorialStep.Step2_BuildMinersAndGather) return false;
            bool minerOk = MinersCompletedInStep >= 1 || minerCapReached;
            bool minOk = MineralsDeliveredInStep > 0 || !hasMineralVeins;
            bool metOk = MetalsDeliveredInStep > 0 || !hasMetalVeins;
            bool orgOk = OrganicDeliveredInStep > 0 || !hasOrganicVeins;
            return minerOk && minOk && metOk && orgOk;
        }

        /// <summary>
        /// Avança do Passo 2 para o Passo 3 quando <see cref="CanAdvanceStep2Fallback"/> é verdadeiro,
        /// evitando deadlock caso um tipo de veio se esgote ou o limite de mineradores seja atingido.
        /// </summary>
        public bool TryAdvanceStep2Fallback(bool hasMineralVeins, bool hasMetalVeins, bool hasOrganicVeins, bool minerCapReached)
        {
            if (!CanAdvanceStep2Fallback(hasMineralVeins, hasMetalVeins, hasOrganicVeins, minerCapReached)) return false;
            AdvanceTo(TerraNovaTutorialStep.Step3_TrainSoldiers);
            return true;
        }

        private void CheckStep2Completion()
        {
            if (CanAdvanceStep2Fallback(hasMineralVeins: true, hasMetalVeins: true, hasOrganicVeins: true, minerCapReached: false))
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
                MinersCompletedInStep = 0;
                _pendingQueuedMiners = _totalPendingQueuedMiners;
                MinersQueuedInStep = _totalPendingQueuedMiners;
            }
            else if (next == TerraNovaTutorialStep.Completed)
            {
                _pendingQueuedMiners = 0;
                _totalPendingQueuedMiners = 0;
                if (!Skipped) WasSkipped = false;
                _justCompleted = true;
            }

            OnStepChanged?.Invoke(next);
            if (next == TerraNovaTutorialStep.Completed)
                OnCompletedCallback?.Invoke();
        }
    }
}
