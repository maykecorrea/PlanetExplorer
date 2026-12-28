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
        public const string StoryResetRoute = "/api/story/reset";
        public const string StoryEpilogueMonumentRoute = "/api/story/epilogue/monument";
        public const string StoryCrewSceneWatchRoute = "/api/story/crew-scene/watch";
        public const string QuestsStateRoute = "/api/quests/state";
        public const string QuestsSideAcceptRoute = "/api/quests/side/accept";
        public const string QuestsSideProgressRoute = "/api/quests/side/progress";
        public const string QuestsSideClaimRoute = "/api/quests/side/claim";
        public const string QuestsPioneerProgressRoute = "/api/quests/pioneer/progress";
        public const string QuestsPioneerClaimRoute = "/api/quests/pioneer/claim";
        public const string QuestsPlanetaryProgressRoute = "/api/quests/planetary/progress";
        public const string QuestsPlanetaryClaimRoute = "/api/quests/planetary/claim";
        public const string QuestsAureaAcceptRoute = "/api/quests/aurea/accept";
        public const string QuestsAureaProgressRoute = "/api/quests/aurea/progress";
        public const string QuestsAureaClaimRoute = "/api/quests/aurea/claim";
        public const int MaxSideProgressDelta = 4;
        public const string DailiesTodayRoute = "/api/dailies/today";
        public const string DailiesProgressRoute = "/api/dailies/progress";
        public const string DailiesClaimRoute = "/api/dailies/claim";
        public const string DailiesChestClaimRoute = "/api/dailies/chest/claim";
        public const string SpaceActCompleteRoute = "/api/space/act/complete";
        public const string CosmicActCompleteRoute = "/api/space/act/complete";
        public const string LegacyCosmicActCompleteRoute = "/api/cosmic/act/complete";
        public const string WorldHabitatsRoute = "/api/world/habitats";
        public const string WorldHabitatDiscoverRoute = "/api/world/habitats/discover";
        public const string WorldShrineReadRoute = "/api/world/shrines/read";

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
                int vmDilemma = ResolveChapterStanceInt(session, "anu_02_vael_mora", 2);
                Add("planet_vael_mora", session.VaelMoraProgressSerialized, p.TempleSolved, p.VaelDefeated, vmDilemma, p.Chapter02Completed);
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

        internal static int ResolveChapterStanceInt(GameSession session, string chapterId, int chapterIndex)
        {
            var ms = session?.MainStory;
            if (ms == null) return 0;
            if (ms.SavedAnchorNpcs != null)
            {
                var saved = ms.SavedAnchorNpcs.Find(a => a != null && string.Equals(a.ChapterId, chapterId, StringComparison.OrdinalIgnoreCase));
                if (saved != null && saved.StanceUsed != ChapterConsequenceStance.None)
                    return (int)saved.StanceUsed;
            }
            if (ms.FallenAnchorMemorial != null)
            {
                var fallen = ms.FallenAnchorMemorial.Find(a => a != null && string.Equals(a.ChapterId, chapterId, StringComparison.OrdinalIgnoreCase));
                if (fallen != null && fallen.StanceUsed != ChapterConsequenceStance.None)
                    return (int)fallen.StanceUsed;
            }
            if (ms.CurrentChapterIndex == chapterIndex && ms.SelectedChapterStance != ChapterConsequenceStance.None)
                return (int)ms.SelectedChapterStance;
            return 0;
        }
    }

    [Serializable]
    public sealed class WorldHabitatDiscoverBody
    {
        public string accountId;
        public string planetKey;
        public string habitatId;
        public int xpReward;
        public int dustReward;
    }

    [Serializable]
    public sealed class WorldShrineReadBody
    {
        public string accountId;
        public string planetKey;
        public string shrineId;
    }

    [Serializable]
    public sealed class WorldHabitatRecordDto
    {
        public string planetKey;
        public string habitatId;
        public int xpReward;
        public int dustReward;
        public string discoveredAt;
    }

    [Serializable]
    public sealed class WorldShrineRecordDto
    {
        public string planetKey;
        public string shrineId;
        public string readAt;
    }

    [Serializable]
    public sealed class WorldHabitatsResponseDto
    {
        public bool ok;
        public string error;
        public List<WorldHabitatRecordDto> discoveredHabitats = new List<WorldHabitatRecordDto>();
        public List<WorldShrineRecordDto> readShrines = new List<WorldShrineRecordDto>();
        public int totalHabitatsDiscovered;
        public int totalShrinesRead;
    }

    [Serializable]
    public sealed class WorldHabitatActionResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public bool isFirst;
        public string planetKey;
        public string habitatId;
        public string shrineId;
        public int totalHabitatsDiscovered;
        public int totalShrinesRead;
    }

    [Serializable]
    public sealed class StoryApiAckResponseDto
    {
        public bool ok;
        public string code;
        public string error;
    }

    [Serializable]
    public sealed class StoryCrewSceneWatchBody
    {
        public string accountId;
        public string sceneId;
    }

    [Serializable]
    public sealed class StoryChapterCompleteBody
    {
        public string accountId;
        public string chapterId;
        public int stance;
        public string bearerChoice;
        public bool puzzleSolved;
        public string monumentOptionId;
    }

    [Serializable]
    public sealed class StoryResetBody
    {
        public string accountId;
        public string campaignId;
    }

    [Serializable]
    public sealed class StoryAnchorFateRecordDto
    {
        public string chapter_id;
        public string anchor_npc_id;
        public string anchor_npc_name;
        public int survived;
        public int stance_used;
        public string note_or_epitaph;
        public string recorded_at;
    }

    [Serializable]
    public sealed class StoryLifeLessonDto
    {
        public string chapterId;
        public bool awakenedViaThirdWay;
    }

    [Serializable]
    public sealed class StoryStateSnapshotDto
    {
        public int currentChapterIndex;
        public int currentChapterProgress;
        public bool chapterPuzzleSolved;
        public bool chapterBossDefeated;
        public bool chapterHordeCleared;
        public int selectedStance;
        public int swordFragmentsCollected;
        public bool sovereignSacrificeOccurred;
        public bool playAsAngelicaSolisBearer;
        public string activeBearerName;
        public bool chroniclesCompleted;
        public string epilogueMonumentId;
        public List<string> completedChapterIds = new List<string>();
        public List<string> recruitedLegendaryIds = new List<string>();
        public List<string> unlockedArcanaClassIds = new List<string>();
        public List<StoryLifeLessonDto> unlockedLifeLessons = new List<StoryLifeLessonDto>();
        public List<string> unlockedCosmeticSignatures = new List<string>();
        public int dailyStreakDays;
        public string lastDailyChestDay;
        public int crystalDustEarnedServer;
        public int sovereignsEarnedServer;
        public List<StoryAnchorFateRecordDto> savedAnchors = new List<StoryAnchorFateRecordDto>();
        public List<StoryAnchorFateRecordDto> fallenMemorial = new List<StoryAnchorFateRecordDto>();
        public List<string> completedCosmicActIds = new List<string>();
        public List<string> watchedCrewSceneIds = new List<string>();
    }

    [Serializable]
    public sealed class StoryStateResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string chapterId;
        public int stance;
        public string monumentOptionId;
        public bool firstWatch;
        public StoryRewardsDto rewards;
        public StoryStateSnapshotDto state;
    }

    [Serializable]
    public sealed class StoryResetResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public bool reset;
        public StoryStateSnapshotDto state;
    }

    [Serializable]
    public sealed class StoryPhaseProgressResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string phaseId;
        public bool enigmaSolved;
        public bool bossDefeated;
        public int dilemmaChoice;
        public bool completed;
    }

    [Serializable]
    public sealed class StoryEpilogueMonumentBody
    {
        public string accountId;
        public string monumentOptionId;
    }

    [Serializable]
    public sealed class StoryRewardsDto
    {
        public int gold;
        public int dust;
        public int xp;
        public int jp;
        public string bonusItemId;
    }

    [Serializable]
    public sealed class QuestProgressRecordDto
    {
        public string kind;
        public string questId;
        public string status;
        public int progress;
        public int target;
        public int rewardDust;
        public int rewardGold;
        public string chosenOptionId;
        public string updatedAt;
    }

    [Serializable]
    public sealed class QuestsStateResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public List<QuestProgressRecordDto> quests = new List<QuestProgressRecordDto>();
    }

    [Serializable]
    public sealed class SideQuestAcceptBody
    {
        public string accountId;
        public string questId;
    }

    [Serializable]
    public sealed class SideQuestProgressBody
    {
        public string accountId;
        public string questId;
        public int amount = 1;
    }

    [Serializable]
    public sealed class SideQuestClaimBody
    {
        public string accountId;
        public string questId;
        public int progress;
    }

    [Serializable]
    public sealed class PioneerQuestProgressBody
    {
        public string accountId;
        public string questId;
        public int amount = 1;
        public string chosenOptionId;
    }

    [Serializable]
    public sealed class PioneerQuestClaimBody
    {
        public string accountId;
        public string questId;
        public string chosenOptionId;
    }

    [Serializable]
    public sealed class PlanetaryQuestBody
    {
        public string accountId;
        public string questId;
    }

    [Serializable]
    public sealed class AureaContractIdBody
    {
        public string accountId;
        public string contractId;
    }

    [Serializable]
    public sealed class AureaContractProgressBody
    {
        public string accountId;
        public string contractId;
    }

    [Serializable]
    public sealed class AureaContractClaimBody
    {
        public string accountId;
        public string contractId;
    }

    [Serializable]
    public sealed class QuestActionResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string questId;
        public string planetId;
        public string contractId;
        public string status;
        public bool alreadyAccepted;
        public int progress;
        public int target;
        public string unlockedClassId;
        public string unlockedLegendaryId;
        public StoryRewardsDto rewards;
    }

    [Serializable]
    public sealed class DailyMissionRecordDto
    {
        public string templateId;
        public string title;
        public int progress;
        public int target;
        public bool claimed;
        public int rewardDust;
        public int rewardGold;
        public int rewardJp;
    }

    [Serializable]
    public sealed class DailiesTodayResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string utcDay;
        public int streakDays;
        public float streakMultiplier;
        public int claimedCount;
        public int requiredCount;
        public bool chestClaimed;
        public bool chestReady;
        public List<DailyMissionRecordDto> missions = new List<DailyMissionRecordDto>();
    }

    [Serializable]
    public sealed class DailyProgressBody
    {
        public string accountId;
        public string templateId;
        public int amount = 1;
    }

    [Serializable]
    public sealed class DailyClaimBody
    {
        public string accountId;
        public string templateId;
    }

    [Serializable]
    public sealed class DailyChestClaimBody
    {
        public string accountId;
    }

    [Serializable]
    public sealed class DailyActionResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string utcDay;
        public string templateId;
        public int progress;
        public int target;
        public int streakDays;
        public StoryRewardsDto rewards;
    }

    [Serializable]
    public sealed class CosmicActCompleteBody
    {
        public string accountId;
        public string actId;
        public int enemyShipsDestroyed;
        public int playerKills;
        public float objectiveIntegrity01 = 1f;
        public float durationSeconds;
    }

    [Serializable]
    public sealed class CosmicActCompleteResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string actId;
        public bool firstClear;
        public bool firstTime;
        public string revealedBodyId;
        public string revealedPlanetId;
        public StoryRewardsDto rewards;
    }

    /// <summary>
    /// Cliente HTTP offline-first para sincronização das Crônicas de ANU (/api/story/*),
    /// quests (/api/quests/*), diárias UTC (/api/dailies/*), atos cósmicos (/api/space/act/complete),
    /// progresso de fases (/api/phases/*) e descoberta de habitats/santuários (/api/world/*).
    /// Compartilha <see cref="IVpsHttpTransport"/> e <see cref="BackendEndpointConfig"/>
    /// com os demais clientes da VPS e nunca lança exceção quando o servidor está offline
    /// ou fora de PlayMode.
    /// </summary>
    public sealed class StoryBackendHttpClient
    {
        public const int DefaultTimeoutSeconds = 12;
        public const int MaxPendingQueueSize = 64;
        public const int MaxRetryAttempts = 3;

        private sealed class PendingRetryItem
        {
            public string Key;
            public string Method;
            public string Path;
            public string JsonBody;
            public int Attempts;
        }

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _http;
        private readonly List<PendingRetryItem> _pendingRetries = new List<PendingRetryItem>();
        private readonly object _queueLock = new object();

        public StoryBackendHttpClient()
            : this(BackendEndpointConfig.ResolveApiBaseUrl(), new UnityWebRequestVpsTransport())
        {
        }

        public StoryBackendHttpClient(string baseUrl, IVpsHttpTransport transport = null)
        {
            _baseUrl = NormalizeBaseUrl(baseUrl);
            _http = transport ?? new UnityWebRequestVpsTransport();
        }

        public string BaseUrl => _baseUrl;
        public IVpsHttpTransport Transport => _http;

        public int PendingQueueCount
        {
            get { lock (_queueLock) return _pendingRetries.Count; }
        }

        public void ClearPendingQueue()
        {
            lock (_queueLock) _pendingRetries.Clear();
        }

        public static string BuildWorldHabitatsRoute(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return StoryBackendApiClient.WorldHabitatsRoute;
            return $"{StoryBackendApiClient.WorldHabitatsRoute}?accountId={EscapeQueryValue(accountId)}";
        }

        public void GetStoryState(string token, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb) =>
            Send(Req("GET", StoryBackendApiClient.StoryStateRoute, token), StoryBackendApiClient.StoryStateRoute, blocking, queueOnTransientFailure: false, cb);

        public void GetStoryStateDetailed(string token, bool blocking, Action<VpsResult<StoryStateResponseDto>> cb) =>
            Send(Req("GET", StoryBackendApiClient.StoryStateRoute, token), StoryBackendApiClient.StoryStateRoute, blocking, queueOnTransientFailure: false, cb);

        public void SyncChapter(string token, StoryChapterSyncPayload body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryChapterSyncPayload());
            Send(Req("POST", StoryBackendApiClient.StoryChapterSyncRoute, token, json), StoryBackendApiClient.StoryChapterSyncRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void SyncChapterDetailed(string token, StoryChapterSyncPayload body, bool blocking, Action<VpsResult<StoryStateResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryChapterSyncPayload());
            Send(Req("POST", StoryBackendApiClient.StoryChapterSyncRoute, token, json), StoryBackendApiClient.StoryChapterSyncRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void SelectStance(string token, StoryChapterSyncPayload body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryChapterSyncPayload());
            Send(Req("POST", StoryBackendApiClient.StoryChapterStanceRoute, token, json), StoryBackendApiClient.StoryChapterStanceRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void SelectStanceDetailed(string token, StoryChapterSyncPayload body, bool blocking, Action<VpsResult<StoryStateResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryChapterSyncPayload());
            Send(Req("POST", StoryBackendApiClient.StoryChapterStanceRoute, token, json), StoryBackendApiClient.StoryChapterStanceRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void CompleteChapter(string token, StoryChapterCompleteBody body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryChapterCompleteBody());
            Send(Req("POST", StoryBackendApiClient.StoryChapterCompleteRoute, token, json), StoryBackendApiClient.StoryChapterCompleteRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void CompleteChapterDetailed(string token, StoryChapterCompleteBody body, bool blocking, Action<VpsResult<StoryStateResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryChapterCompleteBody());
            Send(Req("POST", StoryBackendApiClient.StoryChapterCompleteRoute, token, json), StoryBackendApiClient.StoryChapterCompleteRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ResetStoryCampaign(string token, StoryResetBody body, bool blocking, Action<VpsResult<StoryResetResponseDto>> cb)
        {
            ClearPendingQueue();
            string json = JsonUtility.ToJson(body ?? new StoryResetBody());
            Send(Req("POST", StoryBackendApiClient.StoryResetRoute, token, json), StoryBackendApiClient.StoryResetRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void SetEpilogueMonument(string token, StoryEpilogueMonumentBody body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryEpilogueMonumentBody());
            Send(Req("POST", StoryBackendApiClient.StoryEpilogueMonumentRoute, token, json), StoryBackendApiClient.StoryEpilogueMonumentRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void SetEpilogueMonumentDetailed(string token, StoryEpilogueMonumentBody body, bool blocking, Action<VpsResult<StoryStateResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryEpilogueMonumentBody());
            Send(Req("POST", StoryBackendApiClient.StoryEpilogueMonumentRoute, token, json), StoryBackendApiClient.StoryEpilogueMonumentRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void WatchCrewScene(string token, StoryCrewSceneWatchBody body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryCrewSceneWatchBody());
            Send(Req("POST", StoryBackendApiClient.StoryCrewSceneWatchRoute, token, json), StoryBackendApiClient.StoryCrewSceneWatchRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void WatchCrewSceneDetailed(string token, StoryCrewSceneWatchBody body, bool blocking, Action<VpsResult<StoryStateResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new StoryCrewSceneWatchBody());
            Send(Req("POST", StoryBackendApiClient.StoryCrewSceneWatchRoute, token, json), StoryBackendApiClient.StoryCrewSceneWatchRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void GetQuestsState(string token, bool blocking, Action<VpsResult<QuestsStateResponseDto>> cb) =>
            Send(Req("GET", StoryBackendApiClient.QuestsStateRoute, token), StoryBackendApiClient.QuestsStateRoute, blocking, queueOnTransientFailure: false, cb);

        public void AcceptSideQuest(string token, SideQuestAcceptBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new SideQuestAcceptBody());
            Send(Req("POST", StoryBackendApiClient.QuestsSideAcceptRoute, token, json), StoryBackendApiClient.QuestsSideAcceptRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ProgressSideQuest(string token, SideQuestProgressBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new SideQuestProgressBody());
            Send(Req("POST", StoryBackendApiClient.QuestsSideProgressRoute, token, json), StoryBackendApiClient.QuestsSideProgressRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ClaimSideQuest(string token, SideQuestClaimBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new SideQuestClaimBody());
            Send(Req("POST", StoryBackendApiClient.QuestsSideClaimRoute, token, json), StoryBackendApiClient.QuestsSideClaimRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ProgressPioneerQuest(string token, PioneerQuestProgressBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new PioneerQuestProgressBody());
            Send(Req("POST", StoryBackendApiClient.QuestsPioneerProgressRoute, token, json), StoryBackendApiClient.QuestsPioneerProgressRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ClaimPioneerQuest(string token, PioneerQuestClaimBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new PioneerQuestClaimBody());
            Send(Req("POST", StoryBackendApiClient.QuestsPioneerClaimRoute, token, json), StoryBackendApiClient.QuestsPioneerClaimRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ProgressPlanetaryQuest(string token, PlanetaryQuestBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new PlanetaryQuestBody());
            Send(Req("POST", StoryBackendApiClient.QuestsPlanetaryProgressRoute, token, json), StoryBackendApiClient.QuestsPlanetaryProgressRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ClaimPlanetaryQuest(string token, PlanetaryQuestBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new PlanetaryQuestBody());
            Send(Req("POST", StoryBackendApiClient.QuestsPlanetaryClaimRoute, token, json), StoryBackendApiClient.QuestsPlanetaryClaimRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void AcceptAureaContract(string token, AureaContractIdBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new AureaContractIdBody());
            Send(Req("POST", StoryBackendApiClient.QuestsAureaAcceptRoute, token, json), StoryBackendApiClient.QuestsAureaAcceptRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ProgressAureaContract(string token, AureaContractProgressBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new AureaContractProgressBody());
            Send(Req("POST", StoryBackendApiClient.QuestsAureaProgressRoute, token, json), StoryBackendApiClient.QuestsAureaProgressRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ClaimAureaContract(string token, AureaContractClaimBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new AureaContractClaimBody());
            Send(Req("POST", StoryBackendApiClient.QuestsAureaClaimRoute, token, json), StoryBackendApiClient.QuestsAureaClaimRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void GetDailiesToday(string token, bool blocking, Action<VpsResult<DailiesTodayResponseDto>> cb) =>
            Send(Req("GET", StoryBackendApiClient.DailiesTodayRoute, token), StoryBackendApiClient.DailiesTodayRoute, blocking, queueOnTransientFailure: false, cb);

        public void ProgressDaily(string token, DailyProgressBody body, bool blocking, Action<VpsResult<DailyActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new DailyProgressBody());
            Send(Req("POST", StoryBackendApiClient.DailiesProgressRoute, token, json), StoryBackendApiClient.DailiesProgressRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ClaimDaily(string token, DailyClaimBody body, bool blocking, Action<VpsResult<DailyActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new DailyClaimBody());
            Send(Req("POST", StoryBackendApiClient.DailiesClaimRoute, token, json), StoryBackendApiClient.DailiesClaimRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ClaimDailyChest(string token, DailyChestClaimBody body, bool blocking, Action<VpsResult<DailyActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new DailyChestClaimBody());
            Send(Req("POST", StoryBackendApiClient.DailiesChestClaimRoute, token, json), StoryBackendApiClient.DailiesChestClaimRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void CompleteCosmicAct(string token, CosmicActCompleteBody body, bool blocking, Action<VpsResult<CosmicActCompleteResponseDto>> cb)
        {
            var payload = body ?? new CosmicActCompleteBody();
            if (payload.playerKills <= 0 && payload.enemyShipsDestroyed > 0)
                payload.playerKills = payload.enemyShipsDestroyed;
            if (payload.enemyShipsDestroyed <= 0 && payload.playerKills > 0)
                payload.enemyShipsDestroyed = payload.playerKills;
            string json = JsonUtility.ToJson(payload);
            Send(Req("POST", StoryBackendApiClient.SpaceActCompleteRoute, token, json), StoryBackendApiClient.SpaceActCompleteRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void SyncPhaseProgress(string token, StoryPhaseProgressPayload body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb)
        {
            var payload = body ?? new StoryPhaseProgressPayload();
            string route = StoryBackendApiClient.BuildPhaseProgressRoute(payload.phaseId);
            Send(Req("POST", route, token, StoryBackendApiClient.SerializePhasePayloadJson(payload)), route, blocking, queueOnTransientFailure: true, cb);
        }

        public void SyncPhaseProgressDetailed(string token, StoryPhaseProgressPayload body, bool blocking, Action<VpsResult<StoryPhaseProgressResponseDto>> cb)
        {
            var payload = body ?? new StoryPhaseProgressPayload();
            string route = StoryBackendApiClient.BuildPhaseProgressRoute(payload.phaseId);
            Send(Req("POST", route, token, StoryBackendApiClient.SerializePhasePayloadJson(payload)), route, blocking, queueOnTransientFailure: true, cb);
        }

        public void GetWorldHabitats(string accountId, string token, bool blocking, Action<VpsResult<WorldHabitatsResponseDto>> cb)
        {
            string route = BuildWorldHabitatsRoute(accountId);
            Send(Req("GET", route, token), StoryBackendApiClient.WorldHabitatsRoute, blocking, queueOnTransientFailure: false, cb);
        }

        public void DiscoverHabitat(string token, WorldHabitatDiscoverBody body, bool blocking, Action<VpsResult<WorldHabitatActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new WorldHabitatDiscoverBody());
            Send(Req("POST", StoryBackendApiClient.WorldHabitatDiscoverRoute, token, json), StoryBackendApiClient.WorldHabitatDiscoverRoute, blocking, queueOnTransientFailure: true, cb);
        }

        public void ReadLoreShrine(string token, WorldShrineReadBody body, bool blocking, Action<VpsResult<WorldHabitatActionResponseDto>> cb)
        {
            string json = JsonUtility.ToJson(body ?? new WorldShrineReadBody());
            Send(Req("POST", StoryBackendApiClient.WorldShrineReadRoute, token, json), StoryBackendApiClient.WorldShrineReadRoute, blocking, queueOnTransientFailure: true, cb);
        }

        /// <summary>
        /// Reenvia até <paramref name="maxItems"/> mutações pendentes de falhas transitórias (offline/5xx/429)
        /// sem bloquear a UI. Itens com erro 4xx definitivo ou acima de <see cref="MaxRetryAttempts"/> são descartados.
        /// </summary>
        public void FlushPendingQueue(string token, int maxItems = 10, Action<int, int> onDone = null)
        {
            if (string.IsNullOrWhiteSpace(token) || maxItems <= 0)
            {
                onDone?.Invoke(0, PendingQueueCount);
                return;
            }

            List<PendingRetryItem> batch;
            lock (_queueLock)
            {
                int take = Math.Min(maxItems, _pendingRetries.Count);
                batch = new List<PendingRetryItem>(take);
                for (int i = 0; i < take; i++)
                    batch.Add(_pendingRetries[i]);
                if (take > 0)
                    _pendingRetries.RemoveRange(0, take);
            }

            if (batch.Count == 0)
            {
                onDone?.Invoke(0, 0);
                return;
            }

            int sentOk = 0;
            void Step(int index)
            {
                if (index >= batch.Count)
                {
                    onDone?.Invoke(sentOk, PendingQueueCount);
                    return;
                }

                var item = batch[index];
                var req = Req(item.Method, item.Path, token, item.JsonBody);
                Send<StoryApiAckResponseDto>(req, item.Path, blocking: false, queueOnTransientFailure: false, result =>
                {
                    if (result != null && result.Status >= 200 && result.Status < 300)
                    {
                        sentOk++;
                    }
                    else if (IsTransientFailure(result != null ? result.Status : 0) && item.Attempts + 1 < MaxRetryAttempts)
                    {
                        item.Attempts++;
                        EnqueueRetryItem(item);
                    }
                    Step(index + 1);
                });
            }

            Step(0);
        }

        private VpsHttpRequest Req(string method, string path, string token, string jsonBody = null)
        {
            return new VpsHttpRequest
            {
                Method = method,
                Url = _baseUrl + path,
                BearerToken = string.IsNullOrWhiteSpace(token) ? null : token.Trim(),
                JsonBody = jsonBody
            };
        }

        private static VpsResult<T> Parse<T>(VpsHttpResponse response) where T : class
        {
            var result = new VpsResult<T> { Status = response != null ? response.Status : 0 };
            if (response != null && response.Status > 0 && !string.IsNullOrEmpty(response.Body))
            {
                try { result.Body = JsonUtility.FromJson<T>(response.Body); }
                catch { result.Body = null; }
            }
            return result;
        }

        private static bool IsTransientFailure(int status) => status == 0 || status == 429 || status >= 500;

        private static void LogHttpFailureSafe(string method, string safeRoute, int status, string rawBody)
        {
            if (status >= 200 && status < 300) return;
            string codeOrHint = "";
            if (!string.IsNullOrEmpty(rawBody))
            {
                try
                {
                    var ack = JsonUtility.FromJson<StoryApiAckResponseDto>(rawBody);
                    if (ack != null && (!string.IsNullOrEmpty(ack.code) || !string.IsNullOrEmpty(ack.error)))
                        codeOrHint = string.IsNullOrEmpty(ack.code) ? ack.error : ack.code;
                }
                catch
                {
                    codeOrHint = "invalid_json";
                }
            }
            string detail = string.IsNullOrEmpty(codeOrHint) ? "" : $" ({codeOrHint})";
            Debug.LogWarning($"[StoryBackendHttpClient] {method} {safeRoute} falhou com HTTP {status}{detail}");
        }

        private void EnqueueRetryItem(PendingRetryItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.Path)) return;
            lock (_queueLock)
            {
                for (int i = 0; i < _pendingRetries.Count; i++)
                {
                    if (string.Equals(_pendingRetries[i].Key, item.Key, StringComparison.Ordinal))
                        return;
                }
                if (_pendingRetries.Count >= MaxPendingQueueSize)
                    _pendingRetries.RemoveAt(0);
                _pendingRetries.Add(item);
            }
        }

        private void MaybeEnqueueRetry(VpsHttpRequest req, string routePath, int status, bool queueOnTransientFailure)
        {
            if (!queueOnTransientFailure || req == null || !IsTransientFailure(status)) return;
            if (!string.Equals(req.Method, "POST", StringComparison.OrdinalIgnoreCase)) return;
            string key = $"{req.Method}|{routePath}|{req.JsonBody ?? string.Empty}";
            EnqueueRetryItem(new PendingRetryItem
            {
                Key = key,
                Method = req.Method,
                Path = routePath,
                JsonBody = req.JsonBody,
                Attempts = 1
            });
        }

        private void Send<T>(VpsHttpRequest req, string safeRoute, bool blocking, bool queueOnTransientFailure, Action<VpsResult<T>> cb) where T : class
        {
            if (string.IsNullOrEmpty(_baseUrl) || _http == null || req == null || string.IsNullOrEmpty(req.Url))
            {
                cb?.Invoke(new VpsResult<T> { Status = 0, Body = null });
                return;
            }

            if (blocking)
            {
                VpsHttpResponse raw = null;
                VpsResult<T> parsed;
                try
                {
                    raw = _http.SendBlocking(req, DefaultTimeoutSeconds);
                    parsed = Parse<T>(raw);
                }
                catch
                {
                    parsed = new VpsResult<T> { Status = 0, Body = null };
                }
                if (parsed.Status < 200 || parsed.Status >= 300)
                {
                    LogHttpFailureSafe(req.Method, safeRoute, parsed.Status, raw != null ? raw.Body : null);
                    MaybeEnqueueRetry(req, safeRoute, parsed.Status, queueOnTransientFailure);
                }
                cb?.Invoke(parsed);
                return;
            }

            try
            {
                _http.SendAsync(req, DefaultTimeoutSeconds, r =>
                {
                    var parsed = Parse<T>(r);
                    if (parsed.Status < 200 || parsed.Status >= 300)
                    {
                        LogHttpFailureSafe(req.Method, safeRoute, parsed.Status, r != null ? r.Body : null);
                        MaybeEnqueueRetry(req, safeRoute, parsed.Status, queueOnTransientFailure);
                    }
                    cb?.Invoke(parsed);
                });
            }
            catch
            {
                LogHttpFailureSafe(req.Method, safeRoute, 0, null);
                MaybeEnqueueRetry(req, safeRoute, 0, queueOnTransientFailure);
                cb?.Invoke(new VpsResult<T> { Status = 0, Body = null });
            }
        }

        private static string NormalizeBaseUrl(string baseUrl)
        {
            string raw = string.IsNullOrWhiteSpace(baseUrl)
                ? BackendEndpointConfig.DefaultProductionApiUrl
                : baseUrl;
            return raw.Trim().TrimEnd('/');
        }

        private static string EscapeQueryValue(string value) =>
            Uri.EscapeDataString(string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim());
    }
}
