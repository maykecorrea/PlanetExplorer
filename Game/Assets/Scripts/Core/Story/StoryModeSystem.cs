using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Story
{
    public enum StoryObjectiveType
    {
        HarvestCrops = 0,
        WinCombats = 1,
        VisitPlanet = 2,
        CompleteTradesOrContracts = 3,
        UpgradeAnyBaseModule = 4,
        DefeatStoryBoss = 5
    }

    public class StoryChoiceOption
    {
        public string ChoiceId;
        public string Label;
        public int BonusGold;
        public int BonusXp;
        public int BonusJp;
        public int BonusReputation;
        public string ResultNarrative;
    }

    public class StoryQuestDefinition
    {
        public string QuestId;
        public int ChapterNumber;
        public string ChapterTitle;
        public string SpeakerName;
        public string DialogueText;
        public string ObjectiveSummary;
        public StoryObjectiveType ObjectiveType;
        public string TargetId;
        public int RequiredCount = 1;
        public int RewardGold;
        public int RewardXp;
        public int RewardJp;
        public string RewardItemId;
        public int RewardItemQty;
        public List<StoryChoiceOption> Choices = new List<StoryChoiceOption>();
    }

    [Serializable]
    public class StoryProgressState
    {
        public int CurrentQuestIndex;
        public int TotalHarvests;
        public int TotalCombatsWon;
        public int TotalTradesCompleted;
        public int BossesDefeated;
        public bool CampaignCompleted;
        public List<string> VisitedPlanetIds = new List<string> { "planet_terra_verde" };
        public List<string> CompletedQuestIds = new List<string>();
        public List<string> ChosenOptionIds = new List<string>();
    }

    /// <summary>
    /// Campanha do Modo História conectando Fazenda, Combate Tático FFT,
    /// Exploração Cósmica e Negociação ao longo de 4 Capítulos com escolhas narrativas.
    /// </summary>
    public static class StoryCampaignCatalog
    {
        public static readonly List<StoryQuestDefinition> Quests = new List<StoryQuestDefinition>
        {
            new StoryQuestDefinition
            {
                QuestId = "ch1_first_harvest",
                ChapterNumber = 1,
                ChapterTitle = "Cap. 1: Sementes de Terra Nova",
                SpeakerName = "Comandante Vance",
                DialogueText = "Colono, nossa colônia precisa de suprimentos. Colha ao menos 1 plantação na fazenda para abastecer o setor.",
                ObjectiveSummary = "Colher 1 plantação na fazenda",
                ObjectiveType = StoryObjectiveType.HarvestCrops,
                RequiredCount = 1,
                RewardGold = 150,
                RewardXp = 60,
                RewardJp = 60,
                RewardItemId = "seed_moonwheat",
                RewardItemQty = 2
            },
            new StoryQuestDefinition
            {
                QuestId = "ch1_first_defense",
                ChapterNumber = 1,
                ChapterTitle = "Cap. 1: Fronteira Hostil",
                SpeakerName = "Aria (Bio-Maga)",
                DialogueText = "Detectei criaturas se aproximando da base! Assuma o comando tático e vença seu primeiro combate.",
                ObjectiveSummary = "Vencer 1 combate tático",
                ObjectiveType = StoryObjectiveType.WinCombats,
                RequiredCount = 1,
                RewardGold = 220,
                RewardXp = 80,
                RewardJp = 90,
                RewardItemId = "eq_plasmablade",
                RewardItemQty = 1
            },
            new StoryQuestDefinition
            {
                QuestId = "ch2_oceania_trade",
                ChapterNumber = 2,
                ChapterTitle = "Cap. 2: Rotas de Oceania Prime",
                SpeakerName = "Conselheira Aqua",
                DialogueText = "Abra o Mapa Estelar (M) e voe até Oceania Prime. Precisamos estreitar laços comerciais com a Guilda Aquática.",
                ObjectiveSummary = "Visitar Oceania Prime (planet_oceania)",
                ObjectiveType = StoryObjectiveType.VisitPlanet,
                TargetId = "planet_oceania",
                RequiredCount = 1,
                RewardGold = 350,
                RewardXp = 100,
                RewardJp = 100,
                RewardItemId = "eq_aetherstaff",
                RewardItemQty = 1,
                Choices = new List<StoryChoiceOption>
                {
                    new StoryChoiceOption
                    {
                        ChoiceId = "ch2_pact_trade",
                        Label = "Firmar Tratado Comercial (+200 Soberanos e +15 Rep)",
                        BonusGold = 200,
                        BonusReputation = 15,
                        ResultNarrative = "AquaGuild abriu rotas prioritárias para sua colônia!"
                    },
                    new StoryChoiceOption
                    {
                        ChoiceId = "ch2_pact_training",
                        Label = "Treinamento Tático Conjunto (+100 XP / +120 JP)",
                        BonusXp = 100,
                        BonusJp = 120,
                        ResultNarrative = "Seu esquadrão dominou novas técnicas de combate em altura!"
                    }
                }
            },
            new StoryQuestDefinition
            {
                QuestId = "ch3_crystal_upgrade",
                ChapterNumber = 3,
                ChapterTitle = "Cap. 3: Os Cristais de Aetherion",
                SpeakerName = "Engenheiro Orin",
                DialogueText = "Para cruzar a nebulosa vulcânica de Pyros IV, evolua sua Doca Espacial ou Escudo Planetário para Nível 2.",
                ObjectiveSummary = "Evoluir Doca Espacial ou Escudo para Nv.2+",
                ObjectiveType = StoryObjectiveType.UpgradeAnyBaseModule,
                RequiredCount = 2,
                RewardGold = 500,
                RewardXp = 140,
                RewardJp = 140,
                RewardItemId = "ore_meteor",
                RewardItemQty = 2
            },
            new StoryQuestDefinition
            {
                QuestId = "ch4_pyros_titan",
                ChapterNumber = 4,
                ChapterTitle = "Cap. 4: Coração de Pyros IV (Chefe Final)",
                SpeakerName = "Líder Ignis",
                DialogueText = "O Titã Ígneo despertou nas placas vulcânicas! Enfrente o Chefe da História para selar a paz no setor.",
                ObjectiveSummary = "Derrotar o Chefe Titã Ígneo em batalha",
                ObjectiveType = StoryObjectiveType.DefeatStoryBoss,
                RequiredCount = 1,
                RewardGold = 1200,
                RewardXp = 250,
                RewardJp = 250,
                RewardItemId = "eq_exoarmor",
                RewardItemQty = 1,
                Choices = new List<StoryChoiceOption>
                {
                    new StoryChoiceOption
                    {
                        ChoiceId = "ch4_alliance",
                        Label = "Aliança Cósmica com PyroForge (+25 Reputação)",
                        BonusReputation = 25,
                        ResultNarrative = "Pyros IV e Terra Nova formaram a Federação Estelar!"
                    },
                    new StoryChoiceOption
                    {
                        ChoiceId = "ch4_sovereignty",
                        Label = "Reivindicar Tesouro do Núcleo (+600 Soberanos)",
                        BonusGold = 600,
                        ResultNarrative = "Você reivindicou os cofres vulcânicos para expandir seu império!"
                    }
                }
            }
        };

        public static StoryQuestDefinition GetCurrentQuest(StoryProgressState state)
        {
            if (state == null || state.CampaignCompleted || state.CurrentQuestIndex >= Quests.Count)
                return null;
            return Quests[state.CurrentQuestIndex];
        }

        public static (int current, int target, bool readyToClaim) GetObjectiveProgress(
            StoryProgressState state,
            int highestUpgradeLevel)
        {
            var q = GetCurrentQuest(state);
            if (q == null) return (0, 0, false);

            int curr = 0;
            switch (q.ObjectiveType)
            {
                case StoryObjectiveType.HarvestCrops:
                    curr = state.TotalHarvests;
                    break;
                case StoryObjectiveType.WinCombats:
                    curr = state.TotalCombatsWon;
                    break;
                case StoryObjectiveType.VisitPlanet:
                    curr = state.VisitedPlanetIds.Contains(q.TargetId) ? 1 : 0;
                    break;
                case StoryObjectiveType.CompleteTradesOrContracts:
                    curr = state.TotalTradesCompleted;
                    break;
                case StoryObjectiveType.UpgradeAnyBaseModule:
                    curr = highestUpgradeLevel;
                    break;
                case StoryObjectiveType.DefeatStoryBoss:
                    curr = state.BossesDefeated;
                    break;
            }

            return (Math.Min(curr, q.RequiredCount), q.RequiredCount, curr >= q.RequiredCount);
        }
    }
}
