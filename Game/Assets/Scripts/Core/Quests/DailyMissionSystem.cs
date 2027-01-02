using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Quests
{
    public enum DailyTaskType
    {
        HarvestCrops = 0,
        MineResources = 1,
        WinTacticalBattles = 2,
        DrinkOrUsePotions = 3,
        CareForFarmOrAnimals = 4,
        CompleteTrade = 5,
        CastMagicOrSkills = 6,
        DefeatMonsters = 7,
        CraftItemOrPotion = 8,
        PlayPvPOrTraining = 9,
        VisitAnyPlanet = 10,
        CollectBaseProduction = 11
    }

    public sealed class DailyMissionTemplate
    {
        public string TemplateId;
        public string Title;
        public string Description;
        public DailyTaskType TaskType;
        public int TargetCount;
        public int RewardCrystalDust;
        public int RewardGold;
        public int RewardJp;
        public string RewardItemId;
        public int RewardItemQty = 1;
    }

    [Serializable]
    public class DailyMissionInstance
    {
        public string TemplateId;
        public string Title;
        public string Description;
        public DailyTaskType TaskType;
        public int CurrentCount;
        public int TargetCount;
        public int RewardCrystalDust;
        public int RewardGold;
        public int RewardJp;
        public string RewardItemId;
        public int RewardItemQty;
        public bool Claimed;

        public bool IsReadyToClaim => !Claimed && CurrentCount >= TargetCount;
    }

    [Serializable]
    public class DailyMissionBoardState
    {
        public int ActiveDayNumber = -1;
        public int DailyStreakDays;
        public bool FullCompletionChestClaimed;
        public int TotalDailiesCompletedEver;
        public List<DailyMissionInstance> TodayMissions = new List<DailyMissionInstance>();

        public int ClaimedCountToday
        {
            get
            {
                if (TodayMissions == null) return 0;
                int c = 0;
                foreach (var m in TodayMissions)
                {
                    if (m == null) continue;
                    if (m.Claimed) c++;
                }
                return c;
            }
        }

        public bool IsFullChestReady =>
            TodayMissions != null && TodayMissions.Count > 0 && !FullCompletionChestClaimed && ClaimedCountToday >= TodayMissions.Count;

        /// <summary>Bônus de sequência diária: +10% Pó de Estrela por dia consecutivo (até +50%).</summary>
        public float StreakCrystalDustMultiplier => 1.0f + Math.Min(0.50f, Math.Max(0, DailyStreakDays) * 0.10f);
    }

    /// <summary>
    /// Sistema Oficial do 3º Pilar: Missões Diárias com Recompensa em Pó de Estrela e Coisas do Dia a Dia.
    /// - Gera 5 tarefas diárias variadas toda virada de dia (sincronizado ao GalacticClock / 24h)
    /// - Recompensa principal em Pó de Estrela (para evoluir Armas Tier 1..5!), Ouro, JP e Poções/Recursos
    /// - Baú Cósmico Diário 5/5 (+150 Pó de Estrela + 500G + Elixir Supremo) + Sequência Diária (Streak até +50%)!
    /// </summary>
    public static class DailyMissionSystem
    {
        public const int MissionsPerDay = 5;
        public const int DailyChestBaseCrystalDust = 150;
        public const int DailyChestBaseGold = 500;
        public const string DailyChestBonusItemId = "pot_supreme_anu";

        private static readonly List<DailyMissionTemplate> _pool = new List<DailyMissionTemplate>
        {
            new DailyMissionTemplate
            {
                TemplateId = "daily_harvest",
                Title = "Colheita Matinal",
                Description = "Colha 3 plantações frescas na sua fazenda.",
                TaskType = DailyTaskType.HarvestCrops,
                TargetCount = 3,
                RewardCrystalDust = 35,
                RewardGold = 120,
                RewardJp = 30,
                RewardItemId = "pot_vital_regen",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_mine",
                Title = "Extração de Cristais",
                Description = "Extraia 4 recursos na Mina Planetária.",
                TaskType = DailyTaskType.MineResources,
                TargetCount = 4,
                RewardCrystalDust = 45,
                RewardGold = 140,
                RewardJp = 35,
                RewardItemId = "res_minerals",
                RewardItemQty = 4
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_combat",
                Title = "Patrulha Tática Diária",
                Description = "Vença 2 combates táticos em qualquer planeta.",
                TaskType = DailyTaskType.WinTacticalBattles,
                TargetCount = 2,
                RewardCrystalDust = 55,
                RewardGold = 180,
                RewardJp = 60,
                RewardItemId = "pot_fury_t1",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_potion",
                Title = "Ritual Alquímico",
                Description = "Beba ou utilize 2 poções (cura ou buff).",
                TaskType = DailyTaskType.DrinkOrUsePotions,
                TargetCount = 2,
                RewardCrystalDust = 35,
                RewardGold = 110,
                RewardJp = 30,
                RewardItemId = "pot_arcane_t1",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_farm_care",
                Title = "Cuidado com a Colônia",
                Description = "Regue/are 3 tiles ou alimente animais no celeiro.",
                TaskType = DailyTaskType.CareForFarmOrAnimals,
                TargetCount = 3,
                RewardCrystalDust = 30,
                RewardGold = 100,
                RewardJp = 25,
                RewardItemId = "item_animal_feed",
                RewardItemQty = 3
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_trade",
                Title = "Rota Comercial do Dia",
                Description = "Realize 1 venda ou contrato comercial na Embaixada.",
                TaskType = DailyTaskType.CompleteTrade,
                TargetCount = 1,
                RewardCrystalDust = 45,
                RewardGold = 200,
                RewardJp = 35,
                RewardItemId = "item_warp_fuel",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_magic",
                Title = "Treino de Magias & Art Effects",
                Description = "Conjure 4 habilidades ou magias em combate.",
                TaskType = DailyTaskType.CastMagicOrSkills,
                TargetCount = 4,
                RewardCrystalDust = 50,
                RewardGold = 150,
                RewardJp = 75,
                RewardItemId = "pot_haste_t1",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_monsters",
                Title = "Caça aos Hostis",
                Description = "Derrote 4 monstros durante suas expedições.",
                TaskType = DailyTaskType.DefeatMonsters,
                TargetCount = 4,
                RewardCrystalDust = 60,
                RewardGold = 170,
                RewardJp = 60,
                RewardItemId = "pot_iron_t1",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_craft",
                Title = "Oficina do Dia a Dia",
                Description = "Fabrique 1 item, comida ou poção na bancada.",
                TaskType = DailyTaskType.CraftItemOrPotion,
                TargetCount = 1,
                RewardCrystalDust = 40,
                RewardGold = 130,
                RewardJp = 40,
                RewardItemId = "pot_crit_t1",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_pvp",
                Title = "Desafio da Arena",
                Description = "Complete 1 duelo na Arena PvP ou simulação tática.",
                TaskType = DailyTaskType.PlayPvPOrTraining,
                TargetCount = 1,
                RewardCrystalDust = 65,
                RewardGold = 220,
                RewardJp = 70,
                RewardItemId = "pot_panacea",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_explore",
                Title = "Salto Estelar",
                Description = "Viaje para 1 planeta no Mapa Estelar.",
                TaskType = DailyTaskType.VisitAnyPlanet,
                TargetCount = 1,
                RewardCrystalDust = 40,
                RewardGold = 150,
                RewardJp = 40,
                RewardItemId = "item_warp_fuel",
                RewardItemQty = 1
            },
            new DailyMissionTemplate
            {
                TemplateId = "daily_base",
                Title = "Logística da Base",
                Description = "Colete ou inicie 1 produção/upgrade na Base ou Quartel.",
                TaskType = DailyTaskType.CollectBaseProduction,
                TargetCount = 1,
                RewardCrystalDust = 45,
                RewardGold = 140,
                RewardJp = 40,
                RewardItemId = "res_metals",
                RewardItemQty = 4
            }
        };

        public static IReadOnlyList<DailyMissionTemplate> AllTemplates => _pool;

        /// <summary>
        /// Garante que o quadro de 5 missões diárias está sincronizado com o dia atual.
        /// Ao virar o dia, atualiza o Streak (mantém/incrementa se completou o dia anterior) e sorteia 5 novas tarefas.
        /// </summary>
        public static bool EnsureBoardForDay(DailyMissionBoardState state, int currentDay, int seedSalt = 7742)
        {
            if (state == null) return false;
            if (state.TodayMissions == null)
                state.TodayMissions = new List<DailyMissionInstance>();
            if (state.ActiveDayNumber == currentDay && state.TodayMissions.Count == MissionsPerDay)
                return false;

            // Atualiza streak se o jogador não completou o baú do dia anterior ou pulou mais de 1 dia
            if (state.ActiveDayNumber >= 0 &&
                (!state.FullCompletionChestClaimed || (currentDay - state.ActiveDayNumber) > 1))
            {
                state.DailyStreakDays = 0;
            }

            state.ActiveDayNumber = currentDay;
            state.FullCompletionChestClaimed = false;
            state.TodayMissions.Clear();

            // Sorteio determinístico de 5 tarefas distintas do dia a dia (sempre inclui ao menos 1 tarefa de fazenda/mina e 1 de combate/poção!)
            var rng = new Random(seedSalt * 31 + currentDay * 997);
            var available = new List<DailyMissionTemplate>(_pool);

            // Garante equilíbrio entre tarefas cotidianas (fazenda/mina) e combate/alquimia
            PickFromRange(available, state.TodayMissions, rng, 0, 5); // Dia-a-dia (colheita/mina/cuidado/poção)
            PickFromRange(available, state.TodayMissions, rng, 0, available.Count);
            while (state.TodayMissions.Count < MissionsPerDay && available.Count > 0)
            {
                int idx = rng.Next(available.Count);
                state.TodayMissions.Add(Instantiate(available[idx]));
                available.RemoveAt(idx);
            }

            return true;
        }

        private static void PickFromRange(List<DailyMissionTemplate> available, List<DailyMissionInstance> dest, Random rng, int start, int endExcl)
        {
            int hi = Math.Min(available.Count, endExcl);
            if (hi <= start) return;
            int idx = rng.Next(start, hi);
            dest.Add(Instantiate(available[idx]));
            available.RemoveAt(idx);
        }

        private static DailyMissionInstance Instantiate(DailyMissionTemplate t)
        {
            return new DailyMissionInstance
            {
                TemplateId = t.TemplateId,
                Title = t.Title,
                Description = t.Description,
                TaskType = t.TaskType,
                CurrentCount = 0,
                TargetCount = t.TargetCount,
                RewardCrystalDust = t.RewardCrystalDust,
                RewardGold = t.RewardGold,
                RewardJp = t.RewardJp,
                RewardItemId = t.RewardItemId,
                RewardItemQty = t.RewardItemQty,
                Claimed = false
            };
        }

        public static int NotifyProgress(DailyMissionBoardState state, DailyTaskType type, int amount = 1)
        {
            if (state == null || amount <= 0 || state.TodayMissions == null) return 0;
            int newlyReady = 0;
            foreach (var m in state.TodayMissions)
            {
                if (m == null) continue;
                if (m.Claimed || m.TaskType != type) continue;
                bool wasReady = m.CurrentCount >= m.TargetCount;
                m.CurrentCount = Math.Min(m.TargetCount, m.CurrentCount + amount);
                if (!wasReady && m.CurrentCount >= m.TargetCount)
                    newlyReady++;
            }
            return newlyReady;
        }
    }
}
