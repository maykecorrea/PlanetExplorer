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
        public TerraNovaTutorialStep Step { get; private set; } = TerraNovaTutorialStep.Step1_BuildBase;
        public bool Skipped { get; private set; }
        public bool BaseEstablished { get; private set; }
        public int MinersBuilt { get; private set; }
        public int MineralsDelivered { get; private set; }
        public int OrganicDelivered { get; private set; }
        public int SoldiersTrained { get; private set; }
        public bool AttackCommandIssued { get; private set; }

        public bool IsActive => !Skipped && Step != TerraNovaTutorialStep.Completed;
        public bool IsCompleted => Step == TerraNovaTutorialStep.Completed;

        /// <summary>Segura as ondas automáticas inimigas durante os Passos 1–3 para o jogador aprender sem pressão.</summary>
        public bool ShouldHoldEnemyWaves => IsActive && Step < TerraNovaTutorialStep.Step4_CommandAttack;

        public event Action<TerraNovaTutorialStep> OnStepChanged;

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
                        return "PASSO 1/4 · MONTAR A BASE";
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return "PASSO 2/4 · ROBÔS MINERADORES & RECURSOS";
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return "PASSO 3/4 · CRIAR SOLDADOS";
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return "PASSO 4/4 · ATACAR A BASE INIMIGA";
                    default:
                        return "BATALHA RTS ATIVA · CONQUISTE TERRA NOVA";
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
                        return "Clique em [Montar / Evoluir Base] para ativar seu Centro de Comando e liberar a produção.";
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return "Construa 1 Robô Minerador e aguarde a entrega de Minerais e Matéria Orgânica na Base.";
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return "Clique em [Treinar Soldado] para recrutar tropas de linha de frente no Quartel.";
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return "Clique em [Atacar Base Inimiga] para enviar suas tropas! Seus Heróis mantêm movimento livre (WASD).";
                    default:
                        return "Destrua a Base Inimiga (Cidadela Arconde) para conquistar Terra Nova e liberar renda/hora!";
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
                        return BaseEstablished ? "Base pronta ✓" : "Base: 0/1";
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        string mOk = MinersBuilt >= 1 ? "Robô ✓" : $"Robô {MinersBuilt}/1";
                        string minOk = MineralsDelivered > 0 ? "Minerais ✓" : "Minerais …";
                        string orgOk = OrganicDelivered > 0 ? "Orgânica ✓" : "Orgânica …";
                        return $"{mOk}  ·  {minOk}  ·  {orgOk}";
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return SoldiersTrained >= 1 ? "Soldado pronto ✓" : $"Soldados: {SoldiersTrained}/1";
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return AttackCommandIssued ? "Ataque enviado ✓" : "Aguardando ordem de ataque";
                    default:
                        return "Batalha RTS ao vivo!";
                }
            }
        }

        public void NotifyBaseEstablished()
        {
            BaseEstablished = true;
            if (Step == TerraNovaTutorialStep.Step1_BuildBase)
                AdvanceTo(TerraNovaTutorialStep.Step2_BuildMinersAndGather);
        }

        public void NotifyMinerBuilt()
        {
            MinersBuilt++;
            CheckStep2Completion();
        }

        public void NotifyResourceDelivered(PlanetResourceType type, int amount)
        {
            if (amount <= 0) return;
            if (type == PlanetResourceType.Minerals) MineralsDelivered += amount;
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
            AttackCommandIssued = true;
            if (Step == TerraNovaTutorialStep.Step4_CommandAttack)
                AdvanceTo(TerraNovaTutorialStep.Completed);
        }

        public void Skip()
        {
            if (Step == TerraNovaTutorialStep.Completed) return;
            Skipped = true;
            AdvanceTo(TerraNovaTutorialStep.Completed);
        }

        private void CheckStep2Completion()
        {
            if (Step != TerraNovaTutorialStep.Step2_BuildMinersAndGather) return;
            if (MinersBuilt >= 1 && MineralsDelivered > 0 && OrganicDelivered > 0)
                AdvanceTo(TerraNovaTutorialStep.Step3_TrainSoldiers);
        }

        private void AdvanceTo(TerraNovaTutorialStep next)
        {
            if (Step == next) return;
            Step = next;
            OnStepChanged?.Invoke(next);
        }
    }
}
