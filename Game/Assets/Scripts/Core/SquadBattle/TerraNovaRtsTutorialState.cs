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
                        return LocalizationCatalog.T(
                            "PASSO 1/4 - MONTAR A BASE",
                            "STEP 1/4 - ESTABLISH BASE");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return LocalizationCatalog.T(
                            "PASSO 2/4 - ROBOS MINERADORES E RECURSOS",
                            "STEP 2/4 - MINER ROBOTS AND RESOURCES");
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return LocalizationCatalog.T(
                            "PASSO 3/4 - CRIAR SOLDADOS",
                            "STEP 3/4 - TRAIN SOLDIERS");
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return LocalizationCatalog.T(
                            "PASSO 4/4 - ATACAR A BASE INIMIGA",
                            "STEP 4/4 - ATTACK ENEMY BASE");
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
                            "Clique em [UP] Base+ para ativar seu Centro de Comando. " + StepTacticalTip,
                            "Click [UP] Base+ to activate your Command Center. " + StepTacticalTip);
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return LocalizationCatalog.T(
                            "Clique em [MINA] Minerador para construir 1 Robo e aguarde Minerais e Organica. " + StepTacticalTip,
                            "Click [MINA] Miner to build 1 Robot and wait for Minerals and Organic Matter. " + StepTacticalTip);
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return LocalizationCatalog.T(
                            "Clique em [ATQ] Soldado para recrutar tropas no Quartel. " + StepTacticalTip,
                            "Click [ATQ] Soldier to recruit troops at the Barracks. " + StepTacticalTip);
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return LocalizationCatalog.T(
                            "Clique em [ATQ] Atacar Base! Herois mantem movimento livre (WASD). " + StepTacticalTip,
                            "Click [ATQ] Attack Base! Heroes keep free movement (WASD). " + StepTacticalTip);
                    default:
                        return LocalizationCatalog.T(
                            "Destrua a Cidadela Arconde para conquistar Terra Nova! " + StepTacticalTip,
                            "Destroy the Archon Citadel to conquer Terra Nova! " + StepTacticalTip);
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
                            "Dica: acima de 50 e 80 de suprimento o Upkeep reduz a renda de coleta.",
                            "Tip: above 50 and 80 supply, Upkeep reduces gathering income.");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        return LocalizationCatalog.T(
                            "Dica: use Detector/Reveal para revelar unidades em Cloak (furtivas).",
                            "Tip: use Detector/Reveal to expose Cloaked (stealth) units.");
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return LocalizationCatalog.T(
                            "Dica: combine camadas Ground, Air e Cosmic (Hangar Nv.3+ e Torre Nv.4+).",
                            "Tip: combine Ground, Air, and Cosmic layers (Hangar Lv.3+ and Tower Lv.4+).");
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return LocalizationCatalog.T(
                            "Dica: clique direito nas skills para alternar Autocast (ex.: cura, rede, pulso).",
                            "Tip: right-click unit skills to toggle Autocast (e.g. heal, ensnare, reveal).");
                    default:
                        return LocalizationCatalog.T(
                            "Resumo: gerencie Upkeep (50/80), camadas Air/Cosmic, Detector vs Cloak e Autocast.",
                            "Summary: manage Upkeep (50/80), Air/Cosmic layers, Detector vs Cloak, and Autocast.");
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
                            ? LocalizationCatalog.T("Base pronta [OK]", "Base ready [OK]")
                            : LocalizationCatalog.T("Base: 0/1", "Base: 0/1");
                    case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                        string mOk = MinersBuilt >= 1
                            ? LocalizationCatalog.T("Robo [OK]", "Robot [OK]")
                            : LocalizationCatalog.T($"Robo {MinersBuilt}/1", $"Robot {MinersBuilt}/1");
                        string minOk = MineralsDelivered > 0
                            ? LocalizationCatalog.T("Minerais [OK]", "Minerals [OK]")
                            : LocalizationCatalog.T("Minerais ...", "Minerals ...");
                        string orgOk = OrganicDelivered > 0
                            ? LocalizationCatalog.T("Organica [OK]", "Organic [OK]")
                            : LocalizationCatalog.T("Organica ...", "Organic ...");
                        return $"{mOk} | {minOk} | {orgOk}";
                    case TerraNovaTutorialStep.Step3_TrainSoldiers:
                        return SoldiersTrained >= 1
                            ? LocalizationCatalog.T("Soldado pronto [OK]", "Soldier ready [OK]")
                            : LocalizationCatalog.T($"Soldados: {SoldiersTrained}/1", $"Soldiers: {SoldiersTrained}/1");
                    case TerraNovaTutorialStep.Step4_CommandAttack:
                        return AttackCommandIssued
                            ? LocalizationCatalog.T("Ataque enviado [OK]", "Attack sent [OK]")
                            : LocalizationCatalog.T("Aguardando ordem de ataque", "Waiting for attack order");
                    default:
                        return LocalizationCatalog.T("Batalha RTS ao vivo!", "Live RTS battle!");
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
