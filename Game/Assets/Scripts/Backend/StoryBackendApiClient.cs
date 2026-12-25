using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    [Serializable]
    public sealed class StoryChapterSyncPayload
    {
        public string chapterId;
        public int chapterIndex;
        public int currentChapterProgress;
        public bool puzzleSolved;
        public bool bossDefeated;
        public bool hordeCleared;
        public int stance;
        public string bearerChoice;
        public string monumentOptionId;
    }

    [Serializable]
    public sealed class StoryPhaseProgressPayload
    {
        public string phaseId;
        public string progressSerialized;
        public bool enigmaSolved;
        public bool bossDefeated;
        public int dilemmaChoice;
        public bool completed;
    }

    /// <summary>
    /// Cliente/adaptador offline-first para sincronização opcional das Crônicas de ANU,
    /// Quests (Secundárias, Pioneiras, 22 Planetárias/Escondidas, Áurea-Nexo), Diárias UTC,
    /// Atos Cósmicos I–X, Cenas da Tripulação e Progresso de Fases com o backend Node.js/SQLite.
    /// </summary>
    public static class StoryBackendApiClient
    {
        public const string CodexStoryRoute = "/api/codex/story";
        public const string StoryStateRoute = "/api/story/state";
        public const string StoryChapterSyncRoute = "/api/story/chapter/sync";
        public const string StoryChapterStanceRoute = "/api/story/chapter/stance";
        public const string StoryChapterCompleteRoute = "/api/story/chapter/complete";
        public const string StoryEpilogueMonumentRoute = "/api/story/epilogue/monument";
        public const string StoryCrewSceneWatchRoute = "/api/story/crew-scene/watch";
        public const string QuestsStateRoute = "/api/quests/state";
        public const string QuestsSideAcceptRoute = "/api/quests/side/accept";
        public const string QuestsSideClaimRoute = "/api/quests/side/claim";
        public const string QuestsPioneerClaimRoute = "/api/quests/pioneer/claim";
        public const string QuestsPlanetaryProgressRoute = "/api/quests/planetary/progress";
        public const string QuestsPlanetaryClaimRoute = "/api/quests/planetary/claim";
        public const string QuestsAureaClaimRoute = "/api/quests/aurea/claim";
        public const string DailiesTodayRoute = "/api/dailies/today";
        public const string DailiesProgressRoute = "/api/dailies/progress";
        public const string DailiesClaimRoute = "/api/dailies/claim";
        public const string DailiesChestClaimRoute = "/api/dailies/chest/claim";
        public const string CosmicActCompleteRoute = "/api/cosmic/act/complete";

        public static string BuildPhaseProgressRoute(string phaseId)
        {
            string clean = string.IsNullOrWhiteSpace(phaseId) ? "unknown" : Uri.EscapeDataString(phaseId.Trim());
            return $"/api/phases/{clean}/progress";
        }

        public static StoryChapterSyncPayload BuildCurrentChapterPayload(GameSession session)
        {
            if (session?.MainStory == null) return new StoryChapterSyncPayload();
            var ch = MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory);
            return new StoryChapterSyncPayload
            {
                chapterId = ch != null ? ch.ChapterId : "anu_11_epilogo",
                chapterIndex = session.MainStory.CurrentChapterIndex,
                currentChapterProgress = session.MainStory.CurrentChapterProgress,
                puzzleSolved = session.MainStory.ChapterPuzzleSolved,
                bossDefeated = session.MainStory.ChapterBossDefeated,
                hordeCleared = session.MainStory.ChapterHordeCleared,
                stance = (int)session.MainStory.SelectedChapterStance,
                bearerChoice = session.MainStory.PlayAsAngelicaSolisBearer ? "bearer_angelica" : "bearer_protagonist",
                monumentOptionId = session.MainStory.EpilogueMonumentId ?? ""
            };
        }

        public static List<StoryPhaseProgressPayload> BuildAllPhasePayloads(GameSession session)
        {
            var list = new List<StoryPhaseProgressPayload>();
            if (session == null) return list;

            void Add(string phaseId, string serialized, bool enigma, bool boss, int dilemma, bool done)
            {
                if (string.IsNullOrWhiteSpace(serialized) && !done) return;
                list.Add(new StoryPhaseProgressPayload
                {
                    phaseId = phaseId,
                    progressSerialized = serialized ?? "",
                    enigmaSolved = enigma,
                    bossDefeated = boss,
                    dilemmaChoice = dilemma,
                    completed = done
                });
            }

            if (!string.IsNullOrWhiteSpace(session.VaelMoraProgressSerialized))
            {
                var p = PlanetDiscover.Core.VaelMora.VaelMoraProgress.FromSaveString(session.VaelMoraProgressSerialized);
                Add("planet_vael_mora", session.VaelMoraProgressSerialized, p.TempleSolved, p.VaelDefeated, 0, p.Chapter02Completed);
            }
            if (!string.IsNullOrWhiteSpace(session.FerrumIXProgressSerialized))
            {
                var p = PlanetDiscover.Core.FerrumIX.FerrumIXProgress.FromSaveString(session.FerrumIXProgressSerialized);
                Add("planet_ferrum_ix", session.FerrumIXProgressSerialized, p.PressureGridSolved, p.KargosDefeated, (int)p.DilemmaChoice, p.Chapter03Completed);
            }
            if (!string.IsNullOrWhiteSpace(session.NoZeroProgressSerialized))
            {
                var p = PlanetDiscover.Core.NoZero.NoZeroProgress.FromSaveString(session.NoZeroProgressSerialized);
                Add("planet_no_zero", session.NoZeroProgressSerialized, p.SymphonySolved, p.SentinelBossDefeated, (int)p.DilemmaChoice, p.Chapter04Completed);
            }
            if (!string.IsNullOrWhiteSpace(session.MiragemProgressSerialized))
            {
                var p = PlanetDiscover.Core.MiragemDeVidro.MiragemProgress.FromSaveString(session.MiragemProgressSerialized);
                Add("planet_miragem_vidro", session.MiragemProgressSerialized, p.ChessPuzzleSolved, p.ParasiteBossDefeated, (int)p.DilemmaChoice, p.Chapter05Completed);
            }
            if (!string.IsNullOrWhiteSpace(session.SelvaVyrProgressSerialized))
            {
                var p = PlanetDiscover.Core.SelvaVyr.SelvaVyrProgress.FromSaveString(session.SelvaVyrProgressSerialized);
                Add("planet_selva_vyr", session.SelvaVyrProgressSerialized, p.CanopyBreathSolved, p.AlchemistBossDefeated, (int)p.DilemmaChoice, p.Chapter06Completed);
            }
            if (!string.IsNullOrWhiteSpace(session.FendaDestrocosProgressSerialized))
            {
                var p = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosProgress.FromSaveString(session.FendaDestrocosProgressSerialized);
                Add("planet_fenda_destrocos", session.FendaDestrocosProgressSerialized, p.RealityAnchorsSolved, p.CommanderBossDefeated, (int)p.DilemmaChoice, p.Chapter07Completed);
            }
            if (!string.IsNullOrWhiteSpace(session.EclipsePerpetuoProgressSerialized))
            {
                var p = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoProgress.FromSaveString(session.EclipsePerpetuoProgressSerialized);
                Add("planet_eclipse_perpetuo", session.EclipsePerpetuoProgressSerialized, p.BalanceEnigmaSolved, p.VanguardBossDefeated, (int)p.DilemmaChoice, p.Chapter08Completed);
            }
            if (!string.IsNullOrWhiteSpace(session.MarDeNevoaProgressSerialized))
            {
                var p = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaProgress.FromSaveString(session.MarDeNevoaProgressSerialized);
                Add("planet_mar_nevoa", session.MarDeNevoaProgressSerialized, p.GravitySextantSolved, p.DreadnoughtBossDefeated, (int)p.DilemmaChoice, p.Chapter09Completed);
            }
            if (!string.IsNullOrWhiteSpace(session.CoracaoAnuProgressSerialized))
            {
                var p = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.FromSaveString(session.CoracaoAnuProgressSerialized);
                Add("planet_coracao_anu", session.CoracaoAnuProgressSerialized, p.ThreeVisionsSolved, p.MalakorDefeated, (int)p.DilemmaChoice, p.EpilogueCompleted || p.Chapter10Completed);
            }

            return list;
        }

        public static string SerializeCurrentChapterJson(GameSession session) =>
            JsonUtility.ToJson(BuildCurrentChapterPayload(session));

        public static string SerializePhasePayloadJson(StoryPhaseProgressPayload payload) =>
            JsonUtility.ToJson(payload ?? new StoryPhaseProgressPayload());
    }
}
