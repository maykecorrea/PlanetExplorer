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
    public sealed class SideQuestClaimBody
    {
        public string accountId;
        public string questId;
        public int progress;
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
    }

    [Serializable]
    public sealed class CosmicActCompleteResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string actId;
        public bool firstClear;
        public string revealedBodyId;
        public StoryRewardsDto rewards;
    }

    /// <summary>
    /// Cliente HTTP offline-first para sincronização das Crônicas de ANU (/api/story/*),
    /// quests (/api/quests/*), diárias UTC (/api/dailies/*), atos cósmicos (/api/cosmic/*),
    /// progresso de fases (/api/phases/*) e descoberta de habitats/santuários (/api/world/*).
    /// Compartilha <see cref="IVpsHttpTransport"/> e <see cref="BackendEndpointConfig"/>
    /// com os demais clientes da VPS e nunca lança exceção quando o servidor está offline
    /// ou fora de PlayMode.
    /// </summary>
    public sealed class StoryBackendHttpClient
    {
        public const int DefaultTimeoutSeconds = 12;

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _http;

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

        public static string BuildWorldHabitatsRoute(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return StoryBackendApiClient.WorldHabitatsRoute;
            return $"{StoryBackendApiClient.WorldHabitatsRoute}?accountId={EscapeQueryValue(accountId)}";
        }

        public void GetStoryState(string token, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb) =>
            Send(Req("GET", StoryBackendApiClient.StoryStateRoute, token), blocking, cb);

        public void SyncChapter(string token, StoryChapterSyncPayload body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.StoryChapterSyncRoute, token, JsonUtility.ToJson(body ?? new StoryChapterSyncPayload())), blocking, cb);

        public void SelectStance(string token, StoryChapterSyncPayload body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.StoryChapterStanceRoute, token, JsonUtility.ToJson(body ?? new StoryChapterSyncPayload())), blocking, cb);

        public void CompleteChapter(string token, StoryChapterCompleteBody body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.StoryChapterCompleteRoute, token, JsonUtility.ToJson(body ?? new StoryChapterCompleteBody())), blocking, cb);

        public void SetEpilogueMonument(string token, StoryEpilogueMonumentBody body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.StoryEpilogueMonumentRoute, token, JsonUtility.ToJson(body ?? new StoryEpilogueMonumentBody())), blocking, cb);

        public void WatchCrewScene(string token, StoryCrewSceneWatchBody body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.StoryCrewSceneWatchRoute, token, JsonUtility.ToJson(body ?? new StoryCrewSceneWatchBody())), blocking, cb);

        public void GetQuestsState(string token, bool blocking, Action<VpsResult<QuestsStateResponseDto>> cb) =>
            Send(Req("GET", StoryBackendApiClient.QuestsStateRoute, token), blocking, cb);

        public void AcceptSideQuest(string token, SideQuestAcceptBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.QuestsSideAcceptRoute, token, JsonUtility.ToJson(body ?? new SideQuestAcceptBody())), blocking, cb);

        public void ClaimSideQuest(string token, SideQuestClaimBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.QuestsSideClaimRoute, token, JsonUtility.ToJson(body ?? new SideQuestClaimBody())), blocking, cb);

        public void ClaimPioneerQuest(string token, PioneerQuestClaimBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.QuestsPioneerClaimRoute, token, JsonUtility.ToJson(body ?? new PioneerQuestClaimBody())), blocking, cb);

        public void ProgressPlanetaryQuest(string token, PlanetaryQuestBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.QuestsPlanetaryProgressRoute, token, JsonUtility.ToJson(body ?? new PlanetaryQuestBody())), blocking, cb);

        public void ClaimPlanetaryQuest(string token, PlanetaryQuestBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.QuestsPlanetaryClaimRoute, token, JsonUtility.ToJson(body ?? new PlanetaryQuestBody())), blocking, cb);

        public void ClaimAureaContract(string token, AureaContractClaimBody body, bool blocking, Action<VpsResult<QuestActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.QuestsAureaClaimRoute, token, JsonUtility.ToJson(body ?? new AureaContractClaimBody())), blocking, cb);

        public void GetDailiesToday(string token, bool blocking, Action<VpsResult<DailiesTodayResponseDto>> cb) =>
            Send(Req("GET", StoryBackendApiClient.DailiesTodayRoute, token), blocking, cb);

        public void ProgressDaily(string token, DailyProgressBody body, bool blocking, Action<VpsResult<DailyActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.DailiesProgressRoute, token, JsonUtility.ToJson(body ?? new DailyProgressBody())), blocking, cb);

        public void ClaimDaily(string token, DailyClaimBody body, bool blocking, Action<VpsResult<DailyActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.DailiesClaimRoute, token, JsonUtility.ToJson(body ?? new DailyClaimBody())), blocking, cb);

        public void ClaimDailyChest(string token, DailyChestClaimBody body, bool blocking, Action<VpsResult<DailyActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.DailiesChestClaimRoute, token, JsonUtility.ToJson(body ?? new DailyChestClaimBody())), blocking, cb);

        public void CompleteCosmicAct(string token, CosmicActCompleteBody body, bool blocking, Action<VpsResult<CosmicActCompleteResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.CosmicActCompleteRoute, token, JsonUtility.ToJson(body ?? new CosmicActCompleteBody())), blocking, cb);

        public void SyncPhaseProgress(string token, StoryPhaseProgressPayload body, bool blocking, Action<VpsResult<StoryApiAckResponseDto>> cb)
        {
            var payload = body ?? new StoryPhaseProgressPayload();
            string route = StoryBackendApiClient.BuildPhaseProgressRoute(payload.phaseId);
            Send(Req("POST", route, token, StoryBackendApiClient.SerializePhasePayloadJson(payload)), blocking, cb);
        }

        public void GetWorldHabitats(string accountId, string token, bool blocking, Action<VpsResult<WorldHabitatsResponseDto>> cb) =>
            Send(Req("GET", BuildWorldHabitatsRoute(accountId), token), blocking, cb);

        public void DiscoverHabitat(string token, WorldHabitatDiscoverBody body, bool blocking, Action<VpsResult<WorldHabitatActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.WorldHabitatDiscoverRoute, token, JsonUtility.ToJson(body ?? new WorldHabitatDiscoverBody())), blocking, cb);

        public void ReadLoreShrine(string token, WorldShrineReadBody body, bool blocking, Action<VpsResult<WorldHabitatActionResponseDto>> cb) =>
            Send(Req("POST", StoryBackendApiClient.WorldShrineReadRoute, token, JsonUtility.ToJson(body ?? new WorldShrineReadBody())), blocking, cb);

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

        private void Send<T>(VpsHttpRequest req, bool blocking, Action<VpsResult<T>> cb) where T : class
        {
            if (string.IsNullOrEmpty(_baseUrl) || _http == null || req == null || string.IsNullOrEmpty(req.Url))
            {
                cb?.Invoke(new VpsResult<T> { Status = 0, Body = null });
                return;
            }

            if (blocking)
            {
                VpsResult<T> parsed;
                try
                {
                    parsed = Parse<T>(_http.SendBlocking(req, DefaultTimeoutSeconds));
                }
                catch
                {
                    parsed = new VpsResult<T> { Status = 0, Body = null };
                }
                cb?.Invoke(parsed);
                return;
            }

            try
            {
                _http.SendAsync(req, DefaultTimeoutSeconds, r => cb?.Invoke(Parse<T>(r)));
            }
            catch
            {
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
