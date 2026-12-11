using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    public enum HudQuestKind
    {
        Main = 0,
        Secondary = 1,
        Collection = 2
    }

    public struct HudQuestEntry
    {
        public HudQuestKind Kind;
        public string Title;
        public string Objective;
        public int Current;
        public int Required;
        public bool Ready;
        public string SourceId;

        public bool HasProgress => Required > 0;
        public string ProgressLabel => !HasProgress ? "" : (Ready ? $"{Current}/{Required} [PRONTO!]" : $"{Current}/{Required}");
    }

    /// <summary>
    /// Paleta do rastreador: principal dourado, secundária azul-neon escuro, coleta/loot verde.
    /// Cores sóbrias, legíveis no cartão escuro, com brilho discreto (sem neon gritante).
    /// </summary>
    public static class HudQuestChrome
    {
        public static readonly Color MainTitle = new Color(1.00f, 0.86f, 0.48f, 1f);
        public static readonly Color MainAccent = new Color(0.86f, 0.68f, 0.26f, 1f);
        public static readonly Color MainGlow = new Color(0.92f, 0.74f, 0.28f, 0.42f);

        public static readonly Color SecondaryTitle = new Color(0.52f, 0.78f, 0.98f, 1f);
        public static readonly Color SecondaryAccent = new Color(0.16f, 0.38f, 0.72f, 1f);
        public static readonly Color SecondaryGlow = new Color(0.28f, 0.52f, 0.95f, 0.38f);

        public static readonly Color CollectionTitle = new Color(0.52f, 0.88f, 0.60f, 1f);
        public static readonly Color CollectionAccent = new Color(0.18f, 0.55f, 0.34f, 1f);
        public static readonly Color CollectionGlow = new Color(0.30f, 0.78f, 0.46f, 0.36f);

        public static readonly Color BodyText = new Color(0.90f, 0.91f, 0.94f, 1f);
        public static readonly Color MutedText = new Color(0.62f, 0.68f, 0.76f, 1f);
        public static readonly Color HeaderText = new Color(0.98f, 0.90f, 0.62f, 1f);

        public const string MainIcon = "◆";
        public const string SecondaryIcon = "◇";
        public const string CollectionIcon = "◎";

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
    /// Monta as entradas do rastreador só com dados já existentes (Crônicas, Fase 1 Khar-Dûn,
    /// missões secundárias aceitas e diárias do dia). Não inventa missões.
    /// </summary>
    public static class HudQuestTrackerModel
    {
        public static List<HudQuestEntry> Build(GameSession session)
        {
            var list = new List<HudQuestEntry>(8);
            if (session == null) return list;

            var main = BuildMain(session);
            if (!string.IsNullOrWhiteSpace(main.Title) || !string.IsNullOrWhiteSpace(main.Objective))
                list.Add(main);

            AppendSideQuests(session, list);
            AppendDailies(session, list);
            return list;
        }

        public static HudQuestEntry BuildMain(GameSession session)
        {
            var entry = new HudQuestEntry { Kind = HudQuestKind.Main };
            if (session == null) return entry;

            var trilogy = session.Chapter01Trilogy;
            if (trilogy != null && !trilogy.Phase1Completed && !string.IsNullOrWhiteSpace(trilogy.ActiveObjectiveText))
            {
                var cap1 = ChapterOneDefinition();
                entry.Title = cap1 != null
                    ? $"{cap1.ActLabel}: {cap1.Title}"
                    : "Khar-Dûn";
                entry.Objective = trilogy.ActiveObjectiveText;
                entry.SourceId = "chapter01_trilogy";
                return entry;
            }

            if (session.Journey != null && session.Journey.IsDwarfForgeMissionActive)
            {
                session.Journey.EnsureDwarfForgeMissionStartedAfterChapter02();
                entry.SourceId = "post_ch2_dwarf_shop_forge";
                entry.Required = 3;
                switch (session.Journey.DwarfForgeMission)
                {
                    case DwarfForgeMissionStage.OpenDwarfItemShop:
                        entry.Title = "MISSÃO · OFICINA DO ANÃO";
                        entry.Objective = "No menu do Anão, clique em '1º · VENDA & COMPRA DE ITENS' para conhecer o Shopping de Itens.";
                        entry.Current = 1;
                        return entry;
                    case DwarfForgeMissionStage.GoToForgeAndLearn:
                        entry.Title = "MISSÃO · FORJA DO ANÃO";
                        entry.Objective = "Avance para a FORJA (+0 → +11) do Anão para aprender como encantar armas, runas e desmontar.";
                        entry.Current = 2;
                        return entry;
                    default:
                        entry.Title = "MISSÃO · OFICINA DO ANÃO";
                        entry.Objective = "Na Nave-Mãe (Deck 2 — Sala de Máquinas), fale com o Anão [F] e clique no Shopping de Itens.";
                        entry.Current = 0;
                        return entry;
                }
            }

            var ch = session.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory) : null;
            if (ch == null) return entry;

            entry.Title = $"{ch.ActLabel}: {ch.Title}";
            entry.Objective = string.IsNullOrWhiteSpace(ch.ObjectiveSummary) ? ch.WorldName : ch.ObjectiveSummary;
            entry.SourceId = ch.ChapterId;
            var (curr, req, ready) = MainStoryChroniclesCatalog.GetChapterProgress(
                session.MainStory,
                session.GetHighestBaseUpgradeLevel(),
                session.Story != null ? session.Story.VisitedPlanetIds : null);
            entry.Current = curr;
            entry.Required = req;
            entry.Ready = ready;
            return entry;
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
                list.Add(new HudQuestEntry
                {
                    Kind = collection ? HudQuestKind.Collection : HudQuestKind.Secondary,
                    Title = def.Title,
                    Objective = def.ObjectiveSummary,
                    Current = acc.Progress,
                    Required = def.RequiredCount,
                    Ready = acc.Progress >= def.RequiredCount,
                    SourceId = def.QuestId
                });
            }
        }

        private static void AppendDailies(GameSession session, List<HudQuestEntry> list)
        {
            var board = session.DailyMissions;
            if (board == null || board.TodayMissions == null) return;
            for (int i = 0; i < board.TodayMissions.Count; i++)
            {
                var d = board.TodayMissions[i];
                if (d == null || d.Claimed) continue;
                bool collection = HudQuestChrome.IsCollectionDaily(d.TaskType);
                list.Add(new HudQuestEntry
                {
                    Kind = collection ? HudQuestKind.Collection : HudQuestKind.Secondary,
                    Title = d.Title,
                    Objective = d.Description,
                    Current = d.CurrentCount,
                    Required = d.TargetCount,
                    Ready = d.IsReadyToClaim,
                    SourceId = string.IsNullOrEmpty(d.TemplateId) ? d.Title : d.TemplateId
                });
            }
        }
    }
}
