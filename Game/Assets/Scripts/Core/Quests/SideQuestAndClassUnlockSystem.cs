using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Quests
{
    public enum SideQuestCategory
    {
        ClassUnlockTrial = 0,
        WorldRewardContract = 1
    }

    public enum SideQuestObjectiveType
    {
        WinCombats = 0,
        CastSkillsOrMagic = 1,
        HarvestCrops = 2,
        MineResources = 3,
        UseOrDrinkPotions = 4,
        CraftItemsOrPotions = 5,
        CompleteTrades = 6,
        VisitPlanets = 7,
        WinOrbitalBattles = 8,
        DefeatMonsters = 9,
        UpgradeBase = 10,
        CompletePvPMatches = 11
    }

    public enum SideQuestStatus
    {
        Locked = 0,
        Available = 1,
        Active = 2,
        ReadyToClaim = 3,
        Completed = 4
    }

    public sealed class SideQuestDefinition
    {
        public string QuestId;
        public string Title;
        public string GiverName;
        public string Description;
        public SideQuestCategory Category;
        public int RequiredStoryChapter; // 0 = disponível desde o início

        public SideQuestObjectiveType ObjectiveType;
        public string ObjectiveSummary;
        public int RequiredCount = 1;
        public int ObjectiveTileX = 3;
        public int ObjectiveTileZ = -3;

        // Desbloqueio de Classe Arcana / Job!
        public string UnlocksArcanaClassId;
        public string UnlocksClassDisplayName;
        public bool HasJobTypeUnlock;
        public JobType UnlocksJobType;

        // Recompensas
        public int RewardGold;
        public int RewardCrystalDust;
        public int RewardXp;
        public int RewardJp;
        public string RewardItemId;
        public int RewardItemQty = 1;
        public string BonusEquipmentRewardItemId; // Equipamento 6 Tiers real concedido ao completar o contrato!
    }

    [Serializable]
    public class ActiveSideQuestEntry
    {
        public string QuestId;
        public int Progress;
        public bool Completed;
    }

    [Serializable]
    public class SideQuestProgressState
    {
        // 2 Classes Arcanas iniciais liberadas desde o início (Sucateiro + Bio-Alquimista)
        public List<string> UnlockedArcanaClassIds = new List<string> { "sucateiro", "bio_alquimista" };
        public List<ActiveSideQuestEntry> AcceptedQuests = new List<ActiveSideQuestEntry>();
        public List<string> CompletedQuestIds = new List<string>();
        public string TrackedSideQuestId = "";

        public bool IsClassUnlocked(string arcanaClassId)
        {
            if (string.IsNullOrEmpty(arcanaClassId)) return false;
            return UnlockedArcanaClassIds.Exists(c => string.Equals(c, arcanaClassId, StringComparison.OrdinalIgnoreCase));
        }

        public bool UnlockClass(string arcanaClassId)
        {
            if (string.IsNullOrEmpty(arcanaClassId) || IsClassUnlocked(arcanaClassId))
                return false;
            UnlockedArcanaClassIds.Add(arcanaClassId);
            return true;
        }
    }

    /// <summary>
    /// Sistema Oficial da 2ª Pilar: Missões Secundárias para Ganhar Recompensas &amp; Desbloquear Classes Arcanas.
    /// Contém:
    /// - 20 Provas de Desbloqueio de Classe (completando todas as 22 Classes Arcanas oficiais + Arma Única T1)
    /// - 6 Contratos Secundários do Mundo (recompensas de Ouro, Pó de Estrela, Poções, Recursos e Mochila)
    /// </summary>
    public static class SideQuestCatalog
    {
        private static readonly List<SideQuestDefinition> _quests = new List<SideQuestDefinition>();
        private static readonly Dictionary<string, SideQuestDefinition> _byId =
            new Dictionary<string, SideQuestDefinition>(StringComparer.OrdinalIgnoreCase);

        static SideQuestCatalog()
        {
            RegisterClassUnlockTrials();
            RegisterWorldRewardContracts();
        }

        public static IReadOnlyList<SideQuestDefinition> AllQuests => _quests;

        public static SideQuestDefinition Get(string questId) =>
            !string.IsNullOrEmpty(questId) && _byId.TryGetValue(questId, out var q) ? q : null;

        private static void Add(SideQuestDefinition q)
        {
            _quests.Add(q);
            _byId[q.QuestId] = q;
        }

        private static void RegisterClassUnlockTrials()
        {
            // 20 Provas Secundárias cobrindo TODAS as 20 Classes Arcanas desbloqueáveis (2 iniciais + 20 = 22!)
            Add(ClassTrial("sq_class_luminar", "Luz Sob as Cinzas", "Irmã Solara",
                "Prove sua sintonia vital usando 2 poções ou magias de cura em campo.",
                0, SideQuestObjectiveType.UseOrDrinkPotions, "Usar ou beber 2 poções", 2,
                "luminar", "Luminar (Arcano II)", true, JobType.BioMage, 180, 45, 90, 120, "pot_vital_regen", 2));

            Add(ClassTrial("sq_class_vanguarda", "Juramento da Muralha", "Capitão Torin",
                "Sustente a linha de frente vencendo 2 combates táticos.",
                0, SideQuestObjectiveType.WinCombats, "Vencer 2 combates táticos", 2,
                "vanguarda", "Vanguarda (Arcano IV)", true, JobType.Vanguard, 220, 50, 110, 130, "pot_iron_t1", 2));

            Add(ClassTrial("sq_class_terraformador", "Raízes do Planeta Vivo", "Geóloga Mira",
                "Extraia 4 recursos na Mina Planetária e entenda o pulso do solo.",
                0, SideQuestObjectiveType.MineResources, "Minerar 4 recursos planetários", 4,
                "terraformador", "Terraformador (Arcano III)", true, JobType.Engineer, 210, 55, 100, 120, "item_fertilizer", 3));

            Add(ClassTrial("sq_class_emissario", "Voz das Rotas Livres", "Mercador Zev",
                "Feche 1 acordo comercial ou venda na Embaixada Galáctica.",
                0, SideQuestObjectiveType.CompleteTrades, "Concluir 1 negociação ou venda", 1,
                "emissario", "Emissário (Arcano V)", false, JobType.Colonist, 260, 55, 110, 130, "pot_xp_boost", 1));

            Add(ClassTrial("sq_class_sintetizador", "Acorde das Esferas", "Maestrina Lyra",
                "Colha 3 plantações aromáticas para afinar os cristais harmônicos.",
                0, SideQuestObjectiveType.HarvestCrops, "Colher 3 plantações na fazenda", 3,
                "sintetizador", "Sintetizador (Arcano VI)", false, JobType.BioMage, 240, 60, 120, 140, "pot_arcane_t1", 2));

            Add(ClassTrial("sq_class_lancador_orbital", "Queda Supersônica", "Comandante Kestrel",
                "Evolua qualquer módulo da Base ou Hangar para suportar saltos orbitais.",
                1, SideQuestObjectiveType.UpgradeBase, "Evoluir 1 módulo da Base", 1,
                "lancador_orbital", "Lançador Orbital (Arcano VII)", true, JobType.Vanguard, 300, 70, 150, 150, "pot_fury_t1", 2));

            Add(ClassTrial("sq_class_cibermonge", "Punho da Gravidade Zero", "Mestre Kaito",
                "Execute 4 habilidades em combate tático dominando ritmo e chi.",
                1, SideQuestObjectiveType.CastSkillsOrMagic, "Usar 4 habilidades em combate", 4,
                "cibermonge", "Cibermonge (Arcano VIII)", true, JobType.Vanguard, 310, 75, 160, 160, "pot_haste_t1", 2));

            Add(ClassTrial("sq_class_psionico", "Fenda na Mente", "Inquisidor Corvus",
                "Derrote 4 monstros em batalha usando táticas de controle.",
                1, SideQuestObjectiveType.DefeatMonsters, "Derrotar 4 monstros", 4,
                "psionico", "Psiônico (Arcano IX)", true, JobType.BioMage, 330, 80, 170, 170, "pot_arcane_t1", 2));

            Add(ClassTrial("sq_class_cronomante", "Relógio de Aetherion", "Cronista Vael",
                "Beba 3 poções ou elixires para calibrar a dilatação temporal.",
                2, SideQuestObjectiveType.UseOrDrinkPotions, "Beber 3 poções de buff ou suporte", 3,
                "cronomante_estelar", "Cronomante Estelar (Arcano X)", true, JobType.VoidChronomancer, 420, 95, 210, 220, "pot_haste_t1", 2));

            Add(ClassTrial("sq_class_ronin_cristal", "Corte de Uma Pétala", "Ronin Takeshi",
                "Vença 3 combates táticos com precisão absoluta.",
                2, SideQuestObjectiveType.WinCombats, "Vencer 3 combates táticos", 3,
                "ronin_cristal", "Ronin de Cristal (Arcano XI)", true, JobType.Vanguard, 440, 100, 230, 220, "pot_crit_t1", 2));

            Add(ClassTrial("sq_class_saqueador", "Mãos da Nebulosa", "Corsária Nix",
                "Conclua 2 negociações comerciais ou contratos interplanetários.",
                1, SideQuestObjectiveType.CompleteTrades, "Concluir 2 negociações comerciais", 2,
                "saqueador", "Saqueador (Arcano XII)", true, JobType.StarRanger, 360, 85, 180, 180, "pot_crystal_luck", 1));

            Add(ClassTrial("sq_class_cavaleiro_vazio", "Pacto do Abismo Escarlate", "Cavaleiro Morvath",
                "Derrote 6 monstros hostis para despertar a armadura do Vazio.",
                3, SideQuestObjectiveType.DefeatMonsters, "Derrotar 6 monstros em combate", 6,
                "cavaleiro_vazio", "Cavaleiro do Vazio (Arcano XIII)", true, JobType.StarPaladin, 580, 130, 300, 280, "pot_fury_t2", 2));

            Add(ClassTrial("sq_class_oraculo_quantico", "Ampulheta do Rollback", "Oráculo Thales",
                "Fabrique 2 itens ou poções na bancada para calibrar o Grimório Quântico e dominar o Tempo e o Rollback.",
                2, SideQuestObjectiveType.CraftItemsOrPotions, "Fabricar 2 itens ou poções", 2,
                "oraculo_quantico", "Oráculo Quântico (Arcano XIV)", true, JobType.VoidChronomancer, 460, 110, 250, 240, "pot_xp_boost", 2));

            Add(ClassTrial("sq_class_arcanista_plasma", "Ignição de Supernova", "Arquimaga Ignis",
                "Conjure 6 habilidades ou magias em combate tático.",
                2, SideQuestObjectiveType.CastSkillsOrMagic, "Conjurar 6 magias/habilidades", 6,
                "arcanista_plasma", "Arcanista de Plasma (Arcano XV)", true, JobType.BioMage, 480, 115, 260, 250, "pot_arcane_t2", 1));

            Add(ClassTrial("sq_class_atirador_fotons", "Mira Além do Horizonte", "Atirador Orion",
                "Visite 1 planeta além de Terra Nova e calibre a mira fotônica.",
                1, SideQuestObjectiveType.VisitPlanets, "Viajar para 1 planeta estelar", 1,
                "atirador_fotons", "Atirador de Fótons (Arcano XVI)", true, JobType.StarRanger, 380, 90, 200, 190, "pot_crit_t1", 2));

            Add(ClassTrial("sq_class_tecela_neon", "Dança das Fitas de Luz", "Bailarina Vera",
                "Complete 1 partida na Arena PvP ou simulação tática.",
                2, SideQuestObjectiveType.CompletePvPMatches, "Concluir 1 combate na Arena PvP", 1,
                "tecela_neon", "Tecelã de Néon (Arcano XVII)", false, JobType.StarRanger, 450, 105, 240, 230, "pot_haste_t1", 2));

            Add(ClassTrial("sq_class_espectro_fase", "Passo Entre Sombras", "Sombra Kaelen",
                "Vença 4 combates táticos explorando flanqueamento.",
                3, SideQuestObjectiveType.WinCombats, "Vencer 4 combates táticos", 4,
                "espectro_fase", "Espectro de Fase (Arcano XVIII)", true, JobType.StarRanger, 540, 125, 280, 270, "pot_reflect_veil", 2));

            Add(ClassTrial("sq_class_invocador_cosmico", "Chamado das Constelações", "Sacerdotisa Astra",
                "Vença 1 Batalha Orbital para abrir portais celestiais.",
                3, SideQuestObjectiveType.WinOrbitalBattles, "Vencer 1 Batalha Orbital", 1,
                "invocador_cosmico", "Invocador Cósmico (Arcano XIX)", true, JobType.VoidChronomancer, 620, 145, 340, 320, "pot_arcane_t2", 2));

            Add(ClassTrial("sq_class_holografico", "Reflexo Perfeito", "Ilusionista Miriel",
                "Fabrique 3 itens/poções e domine a replicação holográfica.",
                4, SideQuestObjectiveType.CraftItemsOrPotions, "Fabricar 3 itens ou poções", 3,
                "holografico", "Holográfico (Arcano XX)", true, JobType.VoidChronomancer, 680, 160, 380, 350, "pot_panacea", 2));

            Add(ClassTrial("sq_class_nucleo_primordial", "Provação do Núcleo Primordial", "Guardião de ANU",
                "Derrote 8 monstros de alto risco e desperte a classe suprema Arcano XXI.",
                5, SideQuestObjectiveType.DefeatMonsters, "Derrotar 8 monstros", 8,
                "nucleo_primordial", "Núcleo Primordial (Arcano XXI)", true, JobType.StarPaladin, 950, 240, 520, 480, "pot_supreme_anu", 2));
        }

        private static void RegisterWorldRewardContracts()
        {
            Add(new SideQuestDefinition
            {
                QuestId = "sq_world_botanical_supply",
                Title = "Abastecimento Botânico da Colônia",
                GiverName = "Agrônoma Clara",
                Description = "Entregue colheitas frescas para abastecer os laboratórios de bio-alquimia.",
                Category = SideQuestCategory.WorldRewardContract,
                RequiredStoryChapter = 0,
                ObjectiveType = SideQuestObjectiveType.HarvestCrops,
                ObjectiveSummary = "Colher 5 plantações na fazenda",
                RequiredCount = 5,
                ObjectiveTileX = -3,
                ObjectiveTileZ = 1,
                RewardGold = 320,
                RewardCrystalDust = 75,
                RewardXp = 140,
                RewardJp = 100,
                RewardItemId = "pot_vital_regen",
                RewardItemQty = 3,
                BonusEquipmentRewardItemId = "eq_t1_md_explorador"
            });

            Add(new SideQuestDefinition
            {
                QuestId = "sq_world_deep_vein_mining",
                Title = "Veio Profundo de Cristais",
                GiverName = "Engenheiro Orin",
                Description = "Extraia minérios brutos da Mina Planetária para refinar Pó de Estrela puro.",
                Category = SideQuestCategory.WorldRewardContract,
                RequiredStoryChapter = 0,
                ObjectiveType = SideQuestObjectiveType.MineResources,
                ObjectiveSummary = "Minerar 6 recursos na Mina Planetária",
                RequiredCount = 6,
                ObjectiveTileX = -12,
                ObjectiveTileZ = 10,
                RewardGold = 380,
                RewardCrystalDust = 110,
                RewardXp = 160,
                RewardJp = 110,
                RewardItemId = "pot_crystal_luck",
                RewardItemQty = 2,
                BonusEquipmentRewardItemId = "ring_prot_t1"
            });

            Add(new SideQuestDefinition
            {
                QuestId = "sq_world_alchemy_mastery",
                Title = "Alquimista das Estrelas",
                GiverName = "Mestra Alquimista Sena",
                Description = "Prepare e teste poções de buff em campo para validar o novo lote de elixires.",
                Category = SideQuestCategory.WorldRewardContract,
                RequiredStoryChapter = 0,
                ObjectiveType = SideQuestObjectiveType.UseOrDrinkPotions,
                ObjectiveSummary = "Beber 3 poções de buff",
                RequiredCount = 3,
                ObjectiveTileX = 2,
                ObjectiveTileZ = -2,
                RewardGold = 350,
                RewardCrystalDust = 90,
                RewardXp = 150,
                RewardJp = 130,
                RewardItemId = "pot_aegis_t2",
                RewardItemQty = 2,
                BonusEquipmentRewardItemId = "eq_t2_lt_plasma"
            });

            Add(new SideQuestDefinition
            {
                QuestId = "sq_world_monster_bounty",
                Title = "Recompensa de Caça: Ninho Hostil",
                GiverName = "Xerife Orbital Rex",
                Description = "Elimine criaturas agressivas ao redor do perímetro da colônia.",
                Category = SideQuestCategory.WorldRewardContract,
                RequiredStoryChapter = 0,
                ObjectiveType = SideQuestObjectiveType.DefeatMonsters,
                ObjectiveSummary = "Derrotar 5 monstros em batalha",
                RequiredCount = 5,
                ObjectiveTileX = 7,
                ObjectiveTileZ = 4,
                RewardGold = 480,
                RewardCrystalDust = 120,
                RewardXp = 220,
                RewardJp = 180,
                RewardItemId = "pot_fury_t2",
                RewardItemQty = 2,
                BonusEquipmentRewardItemId = "eq_t2_hv_colosso"
            });

            Add(new SideQuestDefinition
            {
                QuestId = "sq_world_galactic_merchant",
                Title = "Comboio das Rotas Livres",
                GiverName = "Conselheira Aqua",
                Description = "Realize transações comerciais e expanda a influência da sua colônia.",
                Category = SideQuestCategory.WorldRewardContract,
                RequiredStoryChapter = 1,
                ObjectiveType = SideQuestObjectiveType.CompleteTrades,
                ObjectiveSummary = "Concluir 3 negociações ou vendas",
                RequiredCount = 3,
                ObjectiveTileX = -5,
                ObjectiveTileZ = -4,
                RewardGold = 620,
                RewardCrystalDust = 135,
                RewardXp = 240,
                RewardJp = 160,
                RewardItemId = "pot_crystal_luck",
                RewardItemQty = 2,
                BonusEquipmentRewardItemId = "ring_prot_t3"
            });

            Add(new SideQuestDefinition
            {
                QuestId = "sq_world_orbital_ace",
                Title = "Ás dos Céus de ANU",
                GiverName = "Almirante Darian",
                Description = "Domine a órbita vencendo batalhas espaciais com sua esquadrilha do Hangar.",
                Category = SideQuestCategory.WorldRewardContract,
                RequiredStoryChapter = 1,
                ObjectiveType = SideQuestObjectiveType.WinOrbitalBattles,
                ObjectiveSummary = "Vencer 2 Batalhas Orbitais",
                RequiredCount = 2,
                ObjectiveTileX = 9,
                ObjectiveTileZ = 8,
                RewardGold = 850,
                RewardCrystalDust = 200,
                RewardXp = 380,
                RewardJp = 260,
                RewardItemId = "pot_supreme_anu",
                RewardItemQty = 2,
                BonusEquipmentRewardItemId = "eq_t3_md_arconte"
            });
        }

        private static SideQuestDefinition ClassTrial(
            string id, string title, string giver, string desc,
            int reqChapter, SideQuestObjectiveType objType, string objSum, int reqCount,
            string classId, string classDisplay, bool hasJob, JobType jobType,
            int gold, int dust, int xp, int jp, string itemId, int itemQty)
        {
            return new SideQuestDefinition
            {
                QuestId = id,
                Title = $"[Classe] {title}",
                GiverName = giver,
                Description = desc,
                Category = SideQuestCategory.ClassUnlockTrial,
                RequiredStoryChapter = reqChapter,
                ObjectiveType = objType,
                ObjectiveSummary = objSum,
                RequiredCount = reqCount,
                UnlocksArcanaClassId = classId,
                UnlocksClassDisplayName = classDisplay,
                HasJobTypeUnlock = hasJob,
                UnlocksJobType = jobType,
                RewardGold = gold,
                RewardCrystalDust = dust,
                RewardXp = xp,
                RewardJp = jp,
                RewardItemId = itemId,
                RewardItemQty = itemQty
            };
        }

        public static SideQuestStatus GetStatus(SideQuestProgressState state, string questId, int currentStoryChapter)
        {
            var def = Get(questId);
            if (def == null || state == null) return SideQuestStatus.Locked;
            if (state.CompletedQuestIds.Exists(id => string.Equals(id, questId, StringComparison.OrdinalIgnoreCase))) return SideQuestStatus.Completed;

            var active = state.AcceptedQuests.Find(a => a != null && string.Equals(a.QuestId, questId, StringComparison.OrdinalIgnoreCase));
            if (active != null)
                return active.Progress >= def.RequiredCount ? SideQuestStatus.ReadyToClaim : SideQuestStatus.Active;

            if (currentStoryChapter < def.RequiredStoryChapter)
                return SideQuestStatus.Locked;

            return SideQuestStatus.Available;
        }

        public static bool AcceptQuest(SideQuestProgressState state, string questId, int currentStoryChapter, out string reason)
        {
            var def = Get(questId);
            if (def == null || state == null)
            {
                reason = "Missão secundária não encontrada.";
                return false;
            }

            var st = GetStatus(state, questId, currentStoryChapter);
            if (st == SideQuestStatus.Completed)
            {
                reason = $"A missão '{def.Title}' já foi concluída.";
                return false;
            }
            if (st == SideQuestStatus.Active || st == SideQuestStatus.ReadyToClaim)
            {
                reason = $"A missão '{def.Title}' já está ativa.";
                return false;
            }
            if (st == SideQuestStatus.Locked)
            {
                reason = $"Requer alcançar o Capítulo {def.RequiredStoryChapter} da História Principal.";
                return false;
            }

            state.AcceptedQuests.Add(new ActiveSideQuestEntry { QuestId = questId, Progress = 0, Completed = false });
            if (string.IsNullOrEmpty(state.TrackedSideQuestId))
                state.TrackedSideQuestId = questId;

            reason = $"Missão Secundária aceita: {def.Title} — {def.ObjectiveSummary}!";
            return true;
        }

        public static int NotifyProgress(SideQuestProgressState state, SideQuestObjectiveType type, int amount = 1)
        {
            if (state == null || amount <= 0 || state.AcceptedQuests == null) return 0;
            int newlyReady = 0;
            foreach (var entry in state.AcceptedQuests)
            {
                if (entry.Completed) continue;
                var def = Get(entry.QuestId);
                if (def == null || def.ObjectiveType != type) continue;

                bool wasReady = entry.Progress >= def.RequiredCount;
                entry.Progress = Math.Min(def.RequiredCount, entry.Progress + amount);
                if (!wasReady && entry.Progress >= def.RequiredCount)
                    newlyReady++;
            }
            return newlyReady;
        }
    }
}
