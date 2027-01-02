using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    public enum HudQuestKind
    {
        Main = 0,
        Secondary = 1,
        Collection = 2
    }

    public enum HudQuestCategory
    {
        MainStory = 0,
        SideQuest = 1,
        DailyMission = 2,
        DailyChest = 3
    }

    public struct HudQuestEntry
    {
        public HudQuestKind Kind;
        public HudQuestCategory Category;
        public string CategoryTag;
        public string Title;
        public string Objective;
        public string RewardHint;
        public int Current;
        public int Required;
        public bool Ready;
        public bool CanDirectClaim;
        public string SourceId;

        public bool HasProgress => Required > 0;
        public float ProgressRatio => Required <= 0 ? (Ready ? 1f : 0f) : Mathf.Clamp01(Current / (float)Required);
        public string ProgressLabel => !HasProgress ? "" : (Ready ? $"{Current}/{Required} [PRONTO!]" : $"{Current}/{Required}");
        public string CompactCounter => !HasProgress ? (Ready ? "PRONTO" : "") : $"{Mathf.Min(Current, Required)}/{Required}";
    }

    /// <summary>
    /// Paleta AAA do rastreador Crônicas de ANU:
    /// - Obsidiana profunda + ouro envelhecido (História Principal), azul-ciano estelar (Secundárias/Combate),
    ///   esmeralda limpa (Coleta/Diárias) e destaque radiante esmeralda-ouro para missões prontas para resgate.
    /// - Alto contraste sem contornos neon borrados.
    /// </summary>
    public static class HudQuestChrome
    {
        public static readonly Color MainTitle = new Color(1.00f, 0.89f, 0.56f, 1f);
        public static readonly Color MainAccent = new Color(0.92f, 0.74f, 0.30f, 1f);
        public static readonly Color MainGlow = new Color(0.92f, 0.74f, 0.28f, 0.32f);

        public static readonly Color SecondaryTitle = new Color(0.62f, 0.87f, 1.00f, 1f);
        public static readonly Color SecondaryAccent = new Color(0.24f, 0.64f, 0.96f, 1f);
        public static readonly Color SecondaryGlow = new Color(0.24f, 0.64f, 0.96f, 0.28f);

        public static readonly Color CollectionTitle = new Color(0.56f, 0.94f, 0.72f, 1f);
        public static readonly Color CollectionAccent = new Color(0.22f, 0.78f, 0.52f, 1f);
        public static readonly Color CollectionGlow = new Color(0.22f, 0.78f, 0.52f, 0.28f);

        public static readonly Color ReadyTitle = new Color(0.66f, 1.00f, 0.84f, 1f);
        public static readonly Color ReadyAccent = new Color(0.26f, 0.95f, 0.68f, 1f);
        public static readonly Color ReadyCardBg = new Color(0.045f, 0.055f, 0.048f, 0.88f);
        public static readonly Color ReadyCardBorder = new Color(0.32f, 0.96f, 0.72f, 0.78f);

        public static readonly Color MainCardBg = new Color(0.024f, 0.024f, 0.024f, 0.92f);
        public static readonly Color MainCardBorder = new Color(0.94f, 0.76f, 0.34f, 0.58f);
        public static readonly Color NormalCardBg = new Color(0.016f, 0.016f, 0.016f, 0.88f);
        public static readonly Color NormalCardBorder = new Color(0.34f, 0.62f, 0.86f, 0.36f);

        public static readonly Color BodyText = new Color(0.84f, 0.90f, 0.97f, 0.98f);
        public static readonly Color MutedText = new Color(0.58f, 0.68f, 0.78f, 0.92f);
        public static readonly Color RewardText = new Color(0.96f, 0.84f, 0.48f, 0.94f);
        public static readonly Color HeaderText = new Color(0.99f, 0.92f, 0.68f, 1f);
        public static readonly Color ProgressRailBg = new Color(0f, 0f, 0f, 0.92f);

        public const string MainIcon = "◆";
        public const string SecondaryIcon = "◇";
        public const string CollectionIcon = "●";

        public static Color Title(HudQuestKind kind)
        {
            switch (kind)
            {
                case HudQuestKind.Main: return MainTitle;
                case HudQuestKind.Collection: return CollectionTitle;
                default: return SecondaryTitle;
            }
        }

        public static Color Accent(HudQuestKind kind)
        {
            switch (kind)
            {
                case HudQuestKind.Main: return MainAccent;
                case HudQuestKind.Collection: return CollectionAccent;
                default: return SecondaryAccent;
            }
        }

        public static Color Glow(HudQuestKind kind)
        {
            switch (kind)
            {
                case HudQuestKind.Main: return MainGlow;
                case HudQuestKind.Collection: return CollectionGlow;
                default: return SecondaryGlow;
            }
        }

        public static string Icon(HudQuestKind kind)
        {
            switch (kind)
            {
                case HudQuestKind.Main: return MainIcon;
                case HudQuestKind.Collection: return CollectionIcon;
                default: return SecondaryIcon;
            }
        }

        public static bool IsCollectionObjective(SideQuestObjectiveType type)
        {
            return type == SideQuestObjectiveType.HarvestCrops
                || type == SideQuestObjectiveType.MineResources
                || type == SideQuestObjectiveType.CraftItemsOrPotions
                || type == SideQuestObjectiveType.CompleteTrades;
        }

        public static bool IsCollectionDaily(DailyTaskType type)
        {
            return type == DailyTaskType.HarvestCrops
                || type == DailyTaskType.MineResources
                || type == DailyTaskType.CraftItemOrPotion
                || type == DailyTaskType.CompleteTrade
                || type == DailyTaskType.CollectBaseProduction
                || type == DailyTaskType.CareForFarmOrAnimals;
        }
    }

    /// <summary>
    /// Monta as entradas do rastreador só com dados reais do backend (Crônicas de ANU, Fase 1 Khar-Dûn,
    /// Oficina do Anão, Missões Secundárias aceitas, Missões Diárias do dia e Baú Cósmico 5/5) e executa
    /// resgates diretos sincronizados com <see cref="GameSession"/>.
    /// </summary>
    public static class HudQuestTrackerModel
    {
        public const string DailyChestSourceId = "daily_completion_chest_5_5";

        public static List<HudQuestEntry> Build(GameSession session) =>
            Build(session, sceneFallbackObjective: null, sceneObjectiveTag: null, sceneObjectiveTitle: null);

        public static List<HudQuestEntry> Build(
            GameSession session,
            string sceneFallbackObjective,
            string sceneObjectiveTag = null,
            string sceneObjectiveTitle = null)
        {
            var list = new List<HudQuestEntry>(10);
            if (session == null)
            {
                if (!string.IsNullOrWhiteSpace(sceneFallbackObjective))
                {
                    list.Add(new HudQuestEntry
                    {
                        Kind = HudQuestKind.Main,
                        Category = HudQuestCategory.MainStory,
                        CategoryTag = string.IsNullOrWhiteSpace(sceneObjectiveTag) ? "OBJETIVO" : sceneObjectiveTag,
                        Title = string.IsNullOrWhiteSpace(sceneObjectiveTitle) ? "Expedição Ativa" : sceneObjectiveTitle,
                        Objective = sceneFallbackObjective.Trim(),
                        SourceId = "scene_live_objective"
                    });
                }
                return list;
            }

            if (session.DailyMissions != null && session.Clock != null && session.Galaxy != null
                && session.DailyMissions.ActiveDayNumber != session.Clock.Day)
            {
                session.EnsureDailyBoardUpToDate();
            }

            if (!string.IsNullOrWhiteSpace(sceneObjectiveTitle) && !string.IsNullOrWhiteSpace(sceneFallbackObjective))
            {
                list.Add(new HudQuestEntry
                {
                    Kind = HudQuestKind.Main,
                    Category = HudQuestCategory.MainStory,
                    CategoryTag = string.IsNullOrWhiteSpace(sceneObjectiveTag) ? "MISSÃO DA ZONA" : sceneObjectiveTag,
                    Title = sceneObjectiveTitle.Trim(),
                    Objective = sceneFallbackObjective.Trim(),
                    SourceId = "scene_zone_objective"
                });
            }

            var main = BuildMain(session, string.IsNullOrWhiteSpace(sceneObjectiveTitle) ? sceneFallbackObjective : null);
            if (!string.IsNullOrWhiteSpace(main.Title) || !string.IsNullOrWhiteSpace(main.Objective))
                list.Add(main);

            AppendDailyChestIfReady(session, list);
            AppendSideQuests(session, list);
            AppendDailies(session, list);
            return list;
        }

        public static int CountReadyToClaim(List<HudQuestEntry> entries)
        {
            if (entries == null) return 0;
            int n = 0;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Ready) n++;
            return n;
        }

        /// <summary>
        /// Resgata diretamente pelo HUD (clique no botão "RESGATAR" da linha pronta).
        /// Para capítulos da História com Dilema de Peso Real ainda não escolhido, retorna false e sinaliza
        /// <paramref name="requiresJournalModal"/> = true para abrir o Diário completo das Crônicas.
        /// </summary>
        public static bool TryClaimEntry(GameSession session, HudQuestEntry entry, out string message, out bool requiresJournalModal)
        {
            message = string.Empty;
            requiresJournalModal = false;
            if (session == null || !entry.Ready)
                return false;

            switch (entry.Category)
            {
                case HudQuestCategory.DailyMission:
                {
                    var res = session.ClaimDailyMission(entry.SourceId);
                    message = res != null ? res.Message : string.Empty;
                    return res != null && res.Ok;
                }
                case HudQuestCategory.DailyChest:
                {
                    var res = session.ClaimDailyCompletionChest();
                    message = res != null ? res.Message : string.Empty;
                    return res != null && res.Ok;
                }
                case HudQuestCategory.SideQuest:
                {
                    var res = session.ClaimSideQuest(entry.SourceId);
                    message = res != null ? res.Message : string.Empty;
                    return res != null && res.Ok;
                }
                case HudQuestCategory.MainStory:
                {
                    var ch = session.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory) : null;
                    if (ch != null && ch.AnchorSpec != null && session.MainStory.SelectedChapterStance == ChapterConsequenceStance.None)
                    {
                        requiresJournalModal = true;
                        message = $"Abra as Crônicas de ANU [J] para escolher sua postura no dilema de {ch.AnchorSpec.AnchorNpcName}!";
                        return false;
                    }
                    var res = session.ClaimCurrentMainStoryChapter();
                    message = res != null ? res.Message : string.Empty;
                    return res != null && res.Ok;
                }
                default:
                    return false;
            }
        }

        public static HudQuestEntry BuildMain(GameSession session) => BuildMain(session, null);

        public static HudQuestEntry BuildMain(GameSession session, string sceneFallbackObjective)
        {
            var entry = new HudQuestEntry
            {
                Kind = HudQuestKind.Main,
                Category = HudQuestCategory.MainStory,
                CategoryTag = "HISTÓRIA"
            };
            if (session == null) return entry;

            var trilogy = session.Chapter01Trilogy;
            bool phase1Completed = (session.Journey != null && session.Journey.Chapter01Completed)
                || (trilogy != null && trilogy.Phase1Completed);
            if (trilogy != null && !phase1Completed && !string.IsNullOrWhiteSpace(trilogy.ActiveObjectiveText))
            {
                var cap1 = ChapterOneDefinition();
                entry.Title = cap1 != null
                    ? $"{cap1.ActLabel}: {cap1.Title}"
                    : "Khar-Dûn";
                entry.Objective = trilogy.ActiveObjectiveText;
                entry.SourceId = "chapter01_trilogy";
                entry.CategoryTag = "HISTÓRIA · CAP. I";
                return entry;
            }

            // Ato 1 do Cosmos (Passo 2): Chegar até a Nave-Mãe
            if (phase1Completed && session.Journey != null && session.Journey.IsCosmicAct01Pending)
            {
                entry.SourceId = "cosmic_act01_reach_mothership";
                entry.CategoryTag = "HISTÓRIA · ATO I COSMOS";
                entry.Title = "Ato 1 do Cosmos: Chegar até a Nave-Mãe";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Destrua o bloqueio inimigo com seu Caça ANU-00 e acople na Nave-Mãe Planetária.";
                return entry;
            }

            // Missão Principal da Nave-Mãe (Passo 4): Tutorial dos 4 Módulos (5 etapas -> sair da nave inicia Ato II)
            if (phase1Completed && session.Journey != null && session.Journey.IsMotherShipExploreQuestActive)
            {
                entry.SourceId = "mothership_explore_4_modules";
                entry.CategoryTag = "HISTÓRIA · NAVE-MÃE";
                entry.Title = "Nave-Mãe: Tutorial dos Módulos";
                entry.Current = session.Journey.MotherShipExploreCompletedCount;
                entry.Required = 5;
                entry.Objective = session.Journey.GetMotherShipExploreQuestObjectivePt();
                return entry;
            }

            // Ato II do Cosmos (após sair da Nave-Mãe, antes de revelar o Planeta 2: Vael-Mora)
            bool chapter02Completed = session.Journey != null && session.Journey.Chapter02Completed;
            if (phase1Completed && !chapter02Completed && session.Journey != null && session.Journey.IsCosmicAct02Pending)
            {
                entry.SourceId = "cosmic_act02_cathedral_blockade";
                entry.CategoryTag = "HISTÓRIA · ATO II COSMOS";
                entry.Title = "Ato II do Cosmos: Catedral Relâmpago";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Vença o Ato II no Espaço 3D ([K] Campanha Cósmica) para revelar o Planeta 2 (Vael-Mora) no Atlas Estelar!";
                return entry;
            }

            // Passo 5: Ato II concluído -> Chegar ao 2º Planeta (Vael-Mora)
            if (phase1Completed && !chapter02Completed && session.Journey != null && session.Journey.IsStoryPlanetUnlockedByCosmicAct(PlayerJourneyProgressState.Planet2VaelMoraId)
                && string.IsNullOrWhiteSpace(session.VaelMoraProgressSerialized))
            {
                entry.SourceId = "travel_to_planet2_vaelmora";
                entry.CategoryTag = "HISTÓRIA · CAP. II";
                entry.Title = "Chegar ao 2o Planeta: Vael-Mora";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Vael-Mora foi revelado no Atlas Estelar! Pouse para iniciar imediatamente a missão do 2o Cristal do Destino.";
                return entry;
            }

            // Passo 6 -> Pós-Cap. II: Oficina do Anão tem prioridade sobre o aviso geral de Terra Nova
            bool korrAbandoned = session.CenarioCBossDilemma != null && session.CenarioCBossDilemma.KorrCityAbandoned;
            if (session.Journey != null)
                session.Journey.EnsureDwarfForgeMissionStartedAfterChapter02(korrAbandoned);
            if (session.Journey != null && session.Journey.IsDwarfForgeMissionActive)
            {
                entry.SourceId = "post_ch2_dwarf_shop_forge";
                entry.CategoryTag = "MISSÃO DA NAVE";
                entry.Required = 3;
                switch (session.Journey.DwarfForgeMission)
                {
                    case DwarfForgeMissionStage.OpenDwarfItemShop:
                        entry.Title = "OFICINA DO ANÃO";
                        entry.Objective = "No menu do Anão, clique em '1o · VENDA & COMPRA DE ITENS' para conhecer o Shopping.";
                        entry.Current = 1;
                        return entry;
                    case DwarfForgeMissionStage.GoToForgeAndLearn:
                        entry.Title = "FORJA DO ANÃO";
                        entry.Objective = "Avance para a FORJA (+0 -> +11) do Anão para encantar armas, runas e desmontar.";
                        entry.Current = 2;
                        return entry;
                    default:
                        entry.Title = "OFICINA DO ANÃO";
                        entry.Objective = "Na Nave-Mãe (Deck 2 — Sala de Máquinas), fale com o Anão [F] e abra o Shopping.";
                        entry.Current = 0;
                        return entry;
                }
            }

            if (!chapter02Completed && !string.IsNullOrWhiteSpace(session.VaelMoraProgressSerialized))
            {
                var vm = VaelMoraProgress.FromSaveString(session.VaelMoraProgressSerialized);
                if (vm != null && !vm.Chapter02Completed && !vm.VaelDefeated)
                {
                    entry.SourceId = "chapter02_vaelmora";
                    entry.CategoryTag = "HISTÓRIA · CAP. II";
                    entry.Title = "Vael-Mora: O Portão de Luz";
                    entry.Current = vm.KeysOwned;
                    entry.Required = 3;
                    entry.Objective = vm.GetChronologicalObjectiveSummaryPt();
                    return entry;
                }
            }

            // Passo 6 -> Passo 7: 2o Cristal do Destino obtido -> Missão Terra Nova (Batalha de Esquadrão)
            if (chapter02Completed && session.Journey != null && session.Journey.TerraNovaMissionUnlocked
                && !session.Journey.FirstPlanetConquered && !session.Journey.IsCosmicAct03Pending)
            {
                entry.SourceId = "terra_nova_squad_mission";
                entry.CategoryTag = "HISTÓRIA · TERRA NOVA";
                entry.Title = "Terra Nova: Batalha de Esquadrão";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "2o Cristal obtido! Terra Nova está no Atlas Estelar — pouse para defender a colônia!";
                return entry;
            }

            bool chapter03Completed = session.Journey != null && session.Journey.Chapter03Completed;
            if (!chapter03Completed && !string.IsNullOrWhiteSpace(session.FerrumIXProgressSerialized))
            {
                var fx = PlanetDiscover.Core.FerrumIX.FerrumIXProgress.FromSaveString(session.FerrumIXProgressSerialized);
                if (fx != null && !fx.Chapter03Completed && !fx.KineticCrystalClaimed)
                {
                    entry.SourceId = "chapter03_ferrumix";
                    entry.CategoryTag = "HISTÓRIA · CAP. III";
                    entry.Title = "Ferrum-IX: Fornalha Industrial";
                    entry.Current = fx.ProgressStepCount;
                    entry.Required = PlanetDiscover.Core.FerrumIX.FerrumIXProgress.TotalProgressSteps;
                    entry.Objective = fx.GetChronologicalObjectiveSummaryPt();
                    return entry;
                }
            }
            if (chapter02Completed && !chapter03Completed && session.Journey != null && session.Journey.IsCosmicAct03Pending)
            {
                entry.SourceId = "cosmic_act03_aetherion_siege";
                entry.CategoryTag = "HISTÓRIA · ATO III COSMOS";
                entry.Title = "Ato III do Cosmos: Assalto a Aetherion";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Saia da Nave-Mãe (ou abra [K] no espaço) e vença o Ato III para revelar Ferrum-IX (Cap. III)!";
                return entry;
            }
            if (chapter02Completed && !chapter03Completed && session.Journey != null && session.Journey.CosmicAct03Completed)
            {
                entry.SourceId = "travel_to_planet3_ferrum";
                entry.CategoryTag = "HISTÓRIA · CAP. III";
                entry.Title = "Chegar ao 3o Planeta: Ferrum-IX";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Ferrum-IX foi revelado no Atlas Estelar! Pouse para iniciar a missão do 3o Cristal.";
                return entry;
            }

            bool chapter04Completed = session.Journey != null && session.Journey.Chapter04Completed;
            if (!chapter04Completed && !string.IsNullOrWhiteSpace(session.NoZeroProgressSerialized))
            {
                var nz = PlanetDiscover.Core.NoZero.NoZeroProgress.FromSaveString(session.NoZeroProgressSerialized);
                if (nz != null && !nz.Chapter04Completed && !nz.CrystalClaimed)
                {
                    entry.SourceId = "chapter04_nozero";
                    entry.CategoryTag = "HISTÓRIA · CAP. IV";
                    entry.Title = "Nó-Zero: Megaestrutura dos Loops";
                    entry.Current = nz.ProgressStepCount;
                    entry.Required = PlanetDiscover.Core.NoZero.NoZeroProgress.TotalProgressSteps;
                    entry.Objective = nz.GetChronologicalObjectiveSummaryPt();
                    return entry;
                }
            }
            if (chapter03Completed && !chapter04Completed && session.Journey != null && session.Journey.IsCosmicAct04Pending)
            {
                entry.SourceId = "cosmic_act04_leviathan_horizon";
                entry.CategoryTag = "HISTÓRIA · ATO IV COSMOS";
                entry.Title = "Ato IV do Cosmos: Horizonte do Leviatã";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Saia da Nave-Mãe (ou abra [K] no espaço) e vença o Ato IV para revelar Nó-Zero (Cap. IV)!";
                return entry;
            }
            if (chapter03Completed && !chapter04Completed && session.Journey != null && session.Journey.CosmicAct04Completed)
            {
                entry.SourceId = "travel_to_planet4_nozero";
                entry.CategoryTag = "HISTÓRIA · CAP. IV";
                entry.Title = "Chegar ao 4o Planeta: Nó-Zero";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Nó-Zero foi revelado no Atlas Estelar! Pouse para iniciar a missão do 4o Cristal.";
                return entry;
            }

            bool chapter05Completed = session.Journey != null && session.Journey.Chapter05Completed;
            if (!chapter05Completed && !string.IsNullOrWhiteSpace(session.MiragemProgressSerialized))
            {
                var mg = PlanetDiscover.Core.MiragemDeVidro.MiragemProgress.FromSaveString(session.MiragemProgressSerialized);
                if (mg != null && !mg.Chapter05Completed && !mg.CrystalClaimed)
                {
                    entry.SourceId = "chapter05_miragem";
                    entry.CategoryTag = "HISTÓRIA · CAP. V";
                    entry.Title = "Miragem de Vidro: Oráculo Silencioso";
                    entry.Current = mg.ProgressStepCount;
                    entry.Required = PlanetDiscover.Core.MiragemDeVidro.MiragemProgress.TotalProgressSteps;
                    entry.Objective = mg.GetChronologicalObjectiveSummaryPt();
                    return entry;
                }
            }
            if (chapter04Completed && !chapter05Completed && session.Journey != null && session.Journey.IsCosmicAct05Pending)
            {
                entry.SourceId = "cosmic_act05_planetary_ark_defense";
                entry.CategoryTag = "HISTÓRIA · ATO V COSMOS";
                entry.Title = "Ato V do Cosmos: Defesa da Arca";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Saia da Nave-Mãe (ou abra [K] no espaço) e vença o Ato V para revelar Miragem de Vidro (Cap. V)!";
                return entry;
            }
            if (chapter04Completed && !chapter05Completed && session.Journey != null && session.Journey.CosmicAct05Completed)
            {
                entry.SourceId = "travel_to_planet5_miragem";
                entry.CategoryTag = "HISTÓRIA · CAP. V";
                entry.Title = "Chegar ao 5o Planeta: Miragem de Vidro";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Miragem de Vidro foi revelada no Atlas Estelar! Pouse para iniciar a missão do 5o Cristal.";
                return entry;
            }

            bool chapter06Completed = session.Journey != null && session.Journey.Chapter06Completed;
            if (!chapter06Completed && !string.IsNullOrWhiteSpace(session.SelvaVyrProgressSerialized))
            {
                var sv = PlanetDiscover.Core.SelvaVyr.SelvaVyrProgress.FromSaveString(session.SelvaVyrProgressSerialized);
                if (sv != null && !sv.Chapter06Completed && !sv.CrystalClaimed)
                {
                    entry.SourceId = "chapter06_selvavyr";
                    entry.CategoryTag = "HISTÓRIA · CAP. VI";
                    entry.Title = "Selva de Vyr: Copa-Mãe";
                    entry.Current = sv.ProgressStepCount;
                    entry.Required = PlanetDiscover.Core.SelvaVyr.SelvaVyrProgress.TotalProgressSteps;
                    entry.Objective = sv.GetChronologicalObjectiveSummaryPt();
                    return entry;
                }
            }
            if (chapter05Completed && !chapter06Completed && session.Journey != null && session.Journey.IsCosmicAct06Pending)
            {
                entry.SourceId = "cosmic_act06_world_eater_twilight";
                entry.CategoryTag = "HISTÓRIA · ATO VI COSMOS";
                entry.Title = "Ato VI do Cosmos: Devorador de Mundos";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Saia da Nave-Mãe (ou abra [K] no espaço) e vença o Ato VI para revelar Selva de Vyr (Cap. VI)!";
                return entry;
            }
            if (chapter05Completed && !chapter06Completed && session.Journey != null && session.Journey.CosmicAct06Completed)
            {
                entry.SourceId = "travel_to_planet6_selvavyr";
                entry.CategoryTag = "HISTÓRIA · CAP. VI";
                entry.Title = "Chegar ao 6o Planeta: Selva de Vyr";
                entry.Current = 0;
                entry.Required = 1;
                entry.Objective = "Selva de Vyr foi revelada no Atlas Estelar! Pouse para iniciar a missão do 6o Cristal.";
                return entry;
            }

            // Capítulos VII–XI & Atos Cósmicos VII–X
            bool ch07Done = session.Journey != null && session.Journey.Chapter07Completed;
            if (!ch07Done && !string.IsNullOrWhiteSpace(session.FendaDestrocosProgressSerialized))
            {
                var fd = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosProgress.FromSaveString(session.FendaDestrocosProgressSerialized);
                if (fd != null && !fd.Chapter07Completed)
                {
                    entry.SourceId = "chapter07_fenda";
                    entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · CAP. VII", "STORY · CH. VII");
                    entry.Title = LocalizationCatalog.T("Fenda dos Destroços: Kieran", "Debris Rift: Kieran");
                    entry.Current = fd.ProgressStepCount;
                    entry.Required = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosProgress.TotalProgressSteps;
                    entry.Objective = LocalizationCatalog.T(fd.GetChronologicalObjectiveSummaryPt(), fd.GetChronologicalObjectiveSummaryEn());
                    return entry;
                }
            }
            if (chapter06Completed && !ch07Done && session.Journey != null && session.Journey.IsCosmicAct07Pending)
            {
                entry.SourceId = "cosmic_act07_debris_rift_ambush";
                entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · ATO VII COSMOS", "STORY · COSMIC ACT VII");
                entry.Title = LocalizationCatalog.T("Ato VII do Cosmos: Fenda dos Destroços", "Cosmic Act VII: Debris Rift");
                entry.Current = 0; entry.Required = 1;
                entry.Objective = LocalizationCatalog.T(
                    "Vença o Ato VII no espaço para liberar a Fenda dos Destroços (Cap. VII)!",
                    "Win Act VII in space to unlock the Debris Rift (Ch. VII)!");
                return entry;
            }
            if (chapter06Completed && !ch07Done && session.Journey != null && session.Journey.CosmicAct07Completed)
            {
                entry.SourceId = "travel_to_planet7_fenda";
                entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · CAP. VII", "STORY · CH. VII");
                entry.Title = LocalizationCatalog.T("Chegar ao 7o Planeta: Fenda dos Destroços", "Reach Planet 7: Debris Rift");
                entry.Current = 0; entry.Required = 1;
                entry.Objective = LocalizationCatalog.T(
                    "A Fenda dos Destroços foi revelada no Atlas Estelar! Pouse para iniciar a missão do Cap. VII.",
                    "Debris Rift has been revealed on the Star Atlas! Land to begin Ch. VII.");
                return entry;
            }

            bool ch08Done = session.Journey != null && session.Journey.Chapter08Completed;
            if (!ch08Done && !string.IsNullOrWhiteSpace(session.EclipsePerpetuoProgressSerialized))
            {
                var ec = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoProgress.FromSaveString(session.EclipsePerpetuoProgressSerialized);
                if (ec != null && !ec.Chapter08Completed)
                {
                    entry.SourceId = "chapter08_eclipse";
                    entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · CAP. VIII", "STORY · CH. VIII");
                    entry.Title = LocalizationCatalog.T("Santuário do Eclipse: Polaridade 7/7", "Eclipse Sanctuary: Polarity 7/7");
                    entry.Current = ec.ProgressStepCount;
                    entry.Required = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoProgress.TotalProgressSteps;
                    entry.Objective = LocalizationCatalog.T(ec.GetChronologicalObjectiveSummaryPt(), ec.GetChronologicalObjectiveSummaryEn());
                    return entry;
                }
            }
            if (ch07Done && !ch08Done && session.Journey != null && session.Journey.IsCosmicAct08Pending)
            {
                entry.SourceId = "cosmic_act08_eclipse_fleet_clash";
                entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · ATO VIII COSMOS", "STORY · COSMIC ACT VIII");
                entry.Title = LocalizationCatalog.T("Ato VIII do Cosmos: Asas do Eclipse", "Cosmic Act VIII: Wings of Eclipse");
                entry.Current = 0; entry.Required = 1;
                entry.Objective = LocalizationCatalog.T(
                    "Vença o Ato VIII no espaço para liberar o Santuário do Eclipse (Cap. VIII)!",
                    "Win Act VIII in space to unlock the Eclipse Sanctuary (Ch. VIII)!");
                return entry;
            }
            if (ch07Done && !ch08Done && session.Journey != null && session.Journey.CosmicAct08Completed)
            {
                entry.SourceId = "travel_to_planet8_eclipse";
                entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · CAP. VIII", "STORY · CH. VIII");
                entry.Title = LocalizationCatalog.T("Chegar ao 8o Planeta: Santuário do Eclipse", "Reach Planet 8: Eclipse Sanctuary");
                entry.Current = 0; entry.Required = 1;
                entry.Objective = LocalizationCatalog.T(
                    "O Santuário do Eclipse foi revelado no Atlas Estelar! Pouse para iniciar a missão do Cap. VIII.",
                    "Eclipse Sanctuary has been revealed on the Star Atlas! Land to begin Ch. VIII.");
                return entry;
            }

            bool ch09Done = session.Journey != null && session.Journey.Chapter09Completed;
            if (!ch09Done && !string.IsNullOrWhiteSpace(session.MarDeNevoaProgressSerialized))
            {
                var mn = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaProgress.FromSaveString(session.MarDeNevoaProgressSerialized);
                if (mn != null && !mn.Chapter09Completed)
                {
                    entry.SourceId = "chapter09_mar_nevoa";
                    entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · CAP. IX", "STORY · CH. IX");
                    entry.Title = LocalizationCatalog.T("Mar de Névoa Ômega: Darian", "Omega Mist Sea: Darian");
                    entry.Current = mn.ProgressStepCount;
                    entry.Required = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaProgress.TotalProgressSteps;
                    entry.Objective = LocalizationCatalog.T(mn.GetChronologicalObjectiveSummaryPt(), mn.GetChronologicalObjectiveSummaryEn());
                    return entry;
                }
            }
            if (ch08Done && !ch09Done && session.Journey != null && session.Journey.IsCosmicAct09Pending)
            {
                entry.SourceId = "cosmic_act09_omega_storm_convoy";
                entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · ATO IX COSMOS", "STORY · COSMIC ACT IX");
                entry.Title = LocalizationCatalog.T("Ato IX do Cosmos: Tempestade Ômega", "Cosmic Act IX: Omega Storm");
                entry.Current = 0; entry.Required = 1;
                entry.Objective = LocalizationCatalog.T(
                    "Proteja os 3 cargueiros civis no Ato IX para liberar o Mar de Névoa Ômega (Cap. IX)!",
                    "Escort the 3 civilian freighters in Act IX to unlock the Omega Mist Sea (Ch. IX)!");
                return entry;
            }
            if (ch08Done && !ch09Done && session.Journey != null && session.Journey.CosmicAct09Completed)
            {
                entry.SourceId = "travel_to_planet9_mar_nevoa";
                entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · CAP. IX", "STORY · CH. IX");
                entry.Title = LocalizationCatalog.T("Chegar ao 9o Planeta: Mar de Névoa Ômega", "Reach Planet 9: Omega Mist Sea");
                entry.Current = 0; entry.Required = 1;
                entry.Objective = LocalizationCatalog.T(
                    "O Mar de Névoa Ômega foi revelado no Atlas Estelar! Pouse para iniciar a missão do Cap. IX.",
                    "Omega Mist Sea has been revealed on the Star Atlas! Land to begin Ch. IX.");
                return entry;
            }

            bool ch10Done = session.Journey != null && session.Journey.Chapter10Completed;
            if (!ch10Done && !string.IsNullOrWhiteSpace(session.CoracaoAnuProgressSerialized))
            {
                var ca = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.FromSaveString(session.CoracaoAnuProgressSerialized);
                if (ca != null && !ca.Chapter10Completed)
                {
                    entry.SourceId = "chapter10_coracao_anu";
                    entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · CAP. X", "STORY · CH. X");
                    entry.Title = LocalizationCatalog.T("Coração de ANU: Malakor", "Heart of ANU: Malakor");
                    entry.Current = ca.ProgressStepCount;
                    entry.Required = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.TotalProgressSteps;
                    entry.Objective = LocalizationCatalog.T(ca.GetChronologicalObjectiveSummaryPt(), ca.GetChronologicalObjectiveSummaryEn());
                    return entry;
                }
            }
            if (ch09Done && !ch10Done && session.Journey != null && session.Journey.IsCosmicAct10Pending)
            {
                entry.SourceId = "cosmic_act10_anu_core_convergence";
                entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · ATO X COSMOS", "STORY · COSMIC ACT X");
                entry.Title = LocalizationCatalog.T("Ato X do Cosmos: Convergência de ANU", "Cosmic Act X: Convergence of ANU");
                entry.Current = 0; entry.Required = 1;
                entry.Objective = LocalizationCatalog.T(
                    "Abra caminho até o Coração Estilhaçado de ANU (Cap. X)!",
                    "Break through to the Shattered Heart of ANU (Ch. X)!");
                return entry;
            }
            if (ch09Done && !ch10Done && session.Journey != null && session.Journey.CosmicAct10Completed)
            {
                entry.SourceId = "travel_to_planet10_coracao_anu";
                entry.CategoryTag = LocalizationCatalog.T("HISTÓRIA · CAP. X", "STORY · CH. X");
                entry.Title = LocalizationCatalog.T("Chegar ao 10o Planeta: Coração de ANU", "Reach Planet 10: Heart of ANU");
                entry.Current = 0; entry.Required = 1;
                entry.Objective = LocalizationCatalog.T(
                    "O Coração de ANU foi revelado no Atlas Estelar! Pouse para iniciar a missão do Cap. X.",
                    "Heart of ANU has been revealed on the Star Atlas! Land to begin Ch. X.");
                return entry;
            }

            bool epilogueDone = session.Journey != null && session.Journey.EpilogueCompleted;
            if (ch10Done && !epilogueDone)
            {
                var ca = !string.IsNullOrWhiteSpace(session.CoracaoAnuProgressSerialized)
                    ? PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.FromSaveString(session.CoracaoAnuProgressSerialized)
                    : null;
                if (ca == null || !ca.EpilogueCompleted)
                {
                    entry.SourceId = "epilogue_porto_livre";
                    entry.CategoryTag = LocalizationCatalog.T("EPÍLOGO · PORTO LIVRE", "EPILOGUE · FREE PORT");
                    entry.Title = LocalizationCatalog.T("Porto Livre de ANU: Memorial", "Free Port of ANU: Memorial");
                    entry.Current = ca != null
                        ? ca.ProgressStepCount
                        : Math.Max(0, PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.TotalProgressSteps - 1);
                    entry.Required = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.TotalProgressSteps;
                    entry.Objective = LocalizationCatalog.T(
                        "Visite o Memorial de Pedra e consagre as Crônicas no Portal das 22 Divindades.",
                        "Visit the Stone Memorial and consecrate the Chronicles at the Portal of the 22 Deities.");
                    return entry;
                }
            }

            var ch = session.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory) : null;
            if (ch == null)
            {
                if (!string.IsNullOrWhiteSpace(sceneFallbackObjective))
                {
                    entry.CategoryTag = LocalizationCatalog.T("OBJETIVO ATIVO", "ACTIVE OBJECTIVE");
                    entry.Title = LocalizationCatalog.T("Expedição em Curso", "Ongoing Expedition");
                    entry.Objective = sceneFallbackObjective.Trim();
                    entry.SourceId = "scene_live_objective";
                }
                return entry;
            }

            entry.Title = $"{ch.ActLabel}: {ch.Title}";
            entry.Objective = string.IsNullOrWhiteSpace(ch.ObjectiveSummary) ? ch.WorldName : ch.ObjectiveSummary;
            entry.SourceId = ch.ChapterId;
            entry.CategoryTag = string.IsNullOrWhiteSpace(ch.ActLabel) ? "HISTÓRIA" : $"HISTÓRIA · {ch.ActLabel}";
            var (curr, req, ready) = MainStoryChroniclesCatalog.GetChapterProgress(
                session.MainStory,
                session.GetHighestBaseUpgradeLevel(),
                session.Story != null ? session.Story.VisitedPlanetIds : null);
            entry.Current = curr;
            entry.Required = req;
            entry.Ready = ready;
            bool needsDilemma = ch.AnchorSpec != null && session.MainStory.SelectedChapterStance == ChapterConsequenceStance.None;
            entry.CanDirectClaim = ready && !needsDilemma;
            entry.RewardHint = FormatRewardHint(ch.RewardCrystalDust, ch.RewardGold, ch.RewardJp);
            return entry;
        }

        public static string FormatCompactRewardHint(string fullHint)
        {
            if (string.IsNullOrWhiteSpace(fullHint)) return string.Empty;
            return fullHint.Replace("Pó de Estrela", "Pó");
        }

        public static ChronicleChapterDefinition ChapterOneDefinition()
        {
            var chapters = MainStoryChroniclesCatalog.Chapters;
            if (chapters == null) return null;
            for (int i = 0; i < chapters.Count; i++)
            {
                if (chapters[i] != null && chapters[i].ChapterIndex == 1)
                    return chapters[i];
            }
            return null;
        }

        private static void AppendDailyChestIfReady(GameSession session, List<HudQuestEntry> list)
        {
            var board = session.DailyMissions;
            if (board == null || !board.IsFullChestReady) return;
            // GameSession.ClaimDailyCompletionChest() increments DailyStreakDays before applying StreakCrystalDustMultiplier.
            int nextStreakDays = Math.Max(0, board.DailyStreakDays) + 1;
            float streakMult = 1.0f + Math.Min(0.50f, nextStreakDays * 0.10f);
            var leader = session.PlayerSquad != null && session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : null;
            float potionMult = leader != null ? leader.PotionCrystalDustMultiplier : 1.0f;
            float dustMult = streakMult * potionMult;
            int dust = Math.Max(1, (int)Math.Round(DailyMissionSystem.DailyChestBaseCrystalDust * dustMult));
            list.Add(new HudQuestEntry
            {
                Kind = HudQuestKind.Main,
                Category = HudQuestCategory.DailyChest,
                CategoryTag = "BAÚ DIÁRIO 5/5",
                Title = "Baú Cósmico Diário Pronto!",
                Objective = "Todas as 5 diárias de hoje foram concluídas. Resgate seu grande prêmio!",
                RewardHint = $"+{dust} Pó de Estrela · +{DailyMissionSystem.DailyChestBaseGold} SOB · Elixir",
                Current = board.TodayMissions.Count,
                Required = board.TodayMissions.Count,
                Ready = true,
                CanDirectClaim = true,
                SourceId = DailyChestSourceId
            });
        }

        private static void AppendSideQuests(GameSession session, List<HudQuestEntry> list)
        {
            var state = session.SideQuests;
            if (state == null || state.AcceptedQuests == null) return;
            for (int i = 0; i < state.AcceptedQuests.Count; i++)
            {
                var acc = state.AcceptedQuests[i];
                if (acc == null || acc.Completed || string.IsNullOrEmpty(acc.QuestId)) continue;
                var def = SideQuestCatalog.Get(acc.QuestId);
                if (def == null) continue;
                bool collection = HudQuestChrome.IsCollectionObjective(def.ObjectiveType);
                bool ready = acc.Progress >= def.RequiredCount;
                list.Add(new HudQuestEntry
                {
                    Kind = collection ? HudQuestKind.Collection : HudQuestKind.Secondary,
                    Category = HudQuestCategory.SideQuest,
                    CategoryTag = collection ? "SECUNDÁRIA · COLETA" : "SECUNDÁRIA",
                    Title = def.Title,
                    Objective = def.ObjectiveSummary,
                    RewardHint = FormatRewardHint(def.RewardCrystalDust, def.RewardGold, def.RewardJp),
                    Current = acc.Progress,
                    Required = def.RequiredCount,
                    Ready = ready,
                    CanDirectClaim = ready,
                    SourceId = def.QuestId
                });
            }
        }

        private static void AppendDailies(GameSession session, List<HudQuestEntry> list)
        {
            var board = session.DailyMissions;
            if (board == null || board.TodayMissions == null) return;

            // Prontas para resgate primeiro (visibilidade imediata no topo), depois em andamento
            for (int pass = 0; pass < 2; pass++)
            {
                bool wantReady = pass == 0;
                for (int i = 0; i < board.TodayMissions.Count; i++)
                {
                    var d = board.TodayMissions[i];
                    if (d == null || d.Claimed || string.IsNullOrWhiteSpace(d.TemplateId)) continue;
                    if (d.IsReadyToClaim != wantReady) continue;

                    bool collection = HudQuestChrome.IsCollectionDaily(d.TaskType);
                    int dust = Math.Max(1, (int)Math.Round(d.RewardCrystalDust * board.StreakCrystalDustMultiplier));
                    list.Add(new HudQuestEntry
                    {
                        Kind = collection ? HudQuestKind.Collection : HudQuestKind.Secondary,
                        Category = HudQuestCategory.DailyMission,
                        CategoryTag = collection ? "DIÁRIA · COLETA" : "DIÁRIA",
                        Title = d.Title,
                        Objective = d.Description,
                        RewardHint = FormatRewardHint(dust, d.RewardGold, d.RewardJp),
                        Current = d.CurrentCount,
                        Required = d.TargetCount,
                        Ready = d.IsReadyToClaim,
                        CanDirectClaim = d.IsReadyToClaim,
                        SourceId = d.TemplateId
                    });
                }
            }
        }

        public static string FormatRewardHint(int crystalDust, int gold, int jp)
        {
            var parts = new List<string>(3);
            if (crystalDust > 0) parts.Add($"+{crystalDust} Pó de Estrela");
            if (gold > 0) parts.Add($"+{gold} SOB");
            if (jp > 0 && parts.Count < 2) parts.Add($"+{jp} JP");
            return parts.Count > 0 ? string.Join(" · ", parts) : string.Empty;
        }
    }
}
