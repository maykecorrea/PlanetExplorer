using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.PvP;
using UnityEngine;
using UnityEngine.Networking;

namespace PlanetDiscover.Backend
{
    [Serializable]
    internal class SquadWrapperDto
    {
        public List<CombatUnitState> Units = new List<CombatUnitState>();
    }

    [Serializable]
    internal class MatchmakeRequestDto
    {
        public string playerId;
        public string displayName;
        public string squadJson;
        public string roomCode;
    }

    [Serializable]
    internal class PlayerSlotDto
    {
        public string playerId;
        public string displayName;
        public int elo;
        public string squadJson;
    }

    [Serializable]
    internal class ActionDto
    {
        public int seq;
        public string playerId;
        public string actionType;
        public string unitId;
        public string skillId;
        public int targetX;
        public int targetZ;
    }

    [Serializable]
    internal class MatchDto
    {
        public string matchId;
        public int seed;
        public string status;
        public PlayerSlotDto player1;
        public PlayerSlotDto player2;
        public List<ActionDto> actions = new List<ActionDto>();
        public string winnerId;
    }

    [Serializable]
    internal class MatchmakeResponseDto
    {
        public bool ok;
        public string status;
        public int queuePosition;
        public MatchDto match;
        public string error;
    }

    [Serializable]
    internal class PollPlayerResponseDto
    {
        public bool ok;
        public MatchDto activeMatch;
    }

    [Serializable]
    internal class PollMatchResponseDto
    {
        public bool ok;
        public MatchDto match;
    }

    [Serializable]
    internal class ActionSendDto
    {
        public string playerId;
        public string actionType;
        public string unitId;
        public string skillId;
        public int targetX;
        public int targetZ;
        public string declaredWinnerId;
    }

    [Serializable]
    internal class LeaderboardEntryDto
    {
        public string playerId;
        public string displayName;
        public int elo;
        public int wins;
        public int losses;
    }

    [Serializable]
    internal class LeaderboardResponseDto
    {
        public bool ok;
        public List<LeaderboardEntryDto> leaderboard = new List<LeaderboardEntryDto>();
    }

    [Serializable]
    internal class CloudSaveGetDto
    {
        public bool ok;
        public string savedAt;
        public string snapshot;
    }

    /// <summary>
    /// Cliente HTTP/JSON compatível com Unity WebGL e Desktop para conectar ao servidor
    /// Node.js de Matchmaking PvP, Ranking ELO e Cloud Save (Z:\Planet Discover\Server).
    /// </summary>
    public class PvPOnlineClient : MonoBehaviour
    {
        public string ServerBaseUrl = BackendEndpointConfig.DefaultProductionApiUrl;
        public bool IsPolling { get; private set; }
        public string CurrentOnlineMatchId { get; private set; }

        private void Awake()
        {
            if (string.IsNullOrWhiteSpace(ServerBaseUrl) || ServerBaseUrl == BackendEndpointConfig.DefaultProductionApiUrl)
                ServerBaseUrl = BackendEndpointConfig.ResolveApiBaseUrl();
        }

        private GameSession _session;
        private LocalJsonSaveRepository _saveRepo;
        private float _pollTimer;
        private bool _waitingForOpponent;
        private bool _balancedRules;
        private int _lastSeq;

        public event Action<List<(string name, int elo, int wins, int losses)>> OnLeaderboardReceived;

        public void Initialize(GameSession session, LocalJsonSaveRepository saveRepo)
        {
            _session = session;
            _saveRepo = saveRepo;
            _session.OnLocalPvPActionGenerated += HandleLocalActionGenerated;
            _session.OnOnlinePvPMatchEnded += HandleOnlineMatchEnded;
        }

        public void JoinMatchmaking(string roomCode, bool balancedLevel10)
        {
            if (_session == null) return;
            _balancedRules = balancedLevel10;
            StartCoroutine(CoMatchmake(roomCode));
        }

        public void FetchLeaderboard()
        {
            StartCoroutine(CoFetchLeaderboard());
        }

        public void SaveToCloud()
        {
            if (_session == null || _saveRepo == null) return;
            StartCoroutine(CoSaveCloud());
        }

        public void LoadFromCloud()
        {
            if (_session == null || _saveRepo == null) return;
            StartCoroutine(CoLoadCloud());
        }

        private void Update()
        {
            if (!IsPolling || _session == null) return;

            _pollTimer -= Time.unscaledDeltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = 0.65f;

            if (_waitingForOpponent)
                StartCoroutine(CoPollQueue());
            else if (!string.IsNullOrEmpty(CurrentOnlineMatchId))
                StartCoroutine(CoPollMatchActions());
        }

        private void HandleLocalActionGenerated(PvPActionPayload payload)
        {
            if (string.IsNullOrEmpty(CurrentOnlineMatchId)) return;
            StartCoroutine(CoSendAction(payload));
        }

        private void HandleOnlineMatchEnded(bool localWon)
        {
            if (string.IsNullOrEmpty(CurrentOnlineMatchId)) return;
            string winnerId = localWon ? _session.PvPProfile.PlayerId : "opponent";
            StartCoroutine(CoSendAction(new PvPActionPayload
            {
                PlayerId = _session.PvPProfile.PlayerId,
                ActionType = "finish",
                DeclaredWinnerId = winnerId
            }));
            IsPolling = false;
            CurrentOnlineMatchId = null;
        }

        private IEnumerator CoMatchmake(string roomCode)
        {
            string squadJson = JsonUtility.ToJson(new SquadWrapperDto { Units = new List<CombatUnitState>(_session.PlayerSquad) });
            var reqDto = new MatchmakeRequestDto
            {
                playerId = _session.PvPProfile.PlayerId,
                displayName = _session.PvPProfile.DisplayName,
                squadJson = squadJson,
                roomCode = roomCode ?? ""
            };

            using (var req = PostJson($"{ServerBaseUrl}/api/pvp/matchmake", JsonUtility.ToJson(reqDto)))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    _session.Log($"Servidor PvP offline ({req.error}). Inicie Z:\\Planet Discover\\Server\\server.mjs ou use PvP Local/Bot.");
                    yield break;
                }

                var resp = JsonUtility.FromJson<MatchmakeResponseDto>(req.downloadHandler.text);
                if (!resp.ok)
                {
                    _session.Log("Erro matchmaking: " + resp.error);
                    yield break;
                }

                if (resp.status == "matched" && resp.match != null)
                {
                    BeginOnlineMatchFromDto(resp.match);
                }
                else
                {
                    _waitingForOpponent = true;
                    IsPolling = true;
                    CurrentOnlineMatchId = resp.match?.matchId;
                    _session.Log(string.IsNullOrEmpty(roomCode)
                        ? $"Na fila PvP Online (posição {resp.queuePosition})..."
                        : $"Sala privada '{roomCode}' criada! Aguardando oponente...");
                }
            }
        }

        private IEnumerator CoPollQueue()
        {
            string url = $"{ServerBaseUrl}/api/pvp/player/{UnityWebRequest.EscapeURL(_session.PvPProfile.PlayerId)}";
            using (var req = UnityWebRequest.Get(url))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) yield break;

                var resp = JsonUtility.FromJson<PollPlayerResponseDto>(req.downloadHandler.text);
                if (resp.ok && resp.activeMatch != null && resp.activeMatch.status == "active")
                {
                    BeginOnlineMatchFromDto(resp.activeMatch);
                }
            }
        }

        private IEnumerator CoPollMatchActions()
        {
            string url = $"{ServerBaseUrl}/api/pvp/match/{UnityWebRequest.EscapeURL(CurrentOnlineMatchId)}?sinceSeq={_lastSeq}";
            using (var req = UnityWebRequest.Get(url))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) yield break;

                var resp = JsonUtility.FromJson<PollMatchResponseDto>(req.downloadHandler.text);
                if (!resp.ok || resp.match == null) yield break;

                foreach (var act in resp.match.actions)
                {
                    _lastSeq = Math.Max(_lastSeq, act.seq);
                    _session.ApplyRemotePvPAction(new PvPActionPayload
                    {
                        Seq = act.seq,
                        PlayerId = act.playerId,
                        ActionType = act.actionType,
                        UnitId = act.unitId,
                        SkillId = act.skillId,
                        TargetX = act.targetX,
                        TargetZ = act.targetZ
                    });
                }
            }
        }

        private IEnumerator CoSendAction(PvPActionPayload payload)
        {
            string url = $"{ServerBaseUrl}/api/pvp/match/{UnityWebRequest.EscapeURL(CurrentOnlineMatchId)}/action";
            var dto = new ActionSendDto
            {
                playerId = payload.PlayerId,
                actionType = payload.ActionType,
                unitId = payload.UnitId,
                skillId = payload.SkillId,
                targetX = payload.TargetX,
                targetZ = payload.TargetZ,
                declaredWinnerId = payload.DeclaredWinnerId
            };

            using (var req = PostJson(url, JsonUtility.ToJson(dto)))
            {
                yield return req.SendWebRequest();
            }
        }

        private IEnumerator CoFetchLeaderboard()
        {
            using (var req = UnityWebRequest.Get($"{ServerBaseUrl}/api/pvp/leaderboard"))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    _session.Log("Ranking indisponível (servidor PvP offline).");
                    yield break;
                }

                var resp = JsonUtility.FromJson<LeaderboardResponseDto>(req.downloadHandler.text);
                if (!resp.ok) yield break;

                var list = new List<(string, int, int, int)>();
                foreach (var e in resp.leaderboard)
                    list.Add((e.displayName, e.elo, e.wins, e.losses));
                OnLeaderboardReceived?.Invoke(list);
                _session.Log($"Ranking global carregado ({list.Count} jogadores).");
            }
        }

        private IEnumerator CoSaveCloud()
        {
            string rawJson = _saveRepo.SerializeToJson(_session);
            // Envia como snapshot serializado em string escapada simples
            string payload = "{\"snapshot\":" + rawJson + "}";
            string url = $"{ServerBaseUrl}/api/cloud/save/{UnityWebRequest.EscapeURL(_session.PvPProfile.PlayerId)}";
            using (var req = PostJson(url, payload))
            {
                yield return req.SendWebRequest();
                _session.Log(req.result == UnityWebRequest.Result.Success
                    ? "Progresso salvo na Nuvem do servidor!"
                    : $"Falha ao salvar na nuvem: {req.error}");
            }
        }

        private IEnumerator CoLoadCloud()
        {
            string url = $"{ServerBaseUrl}/api/cloud/save/{UnityWebRequest.EscapeURL(_session.PvPProfile.PlayerId)}";
            using (var req = UnityWebRequest.Get(url))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    _session.Log("Nenhum save na nuvem encontrado ou servidor offline.");
                    yield break;
                }

                // Extrai o objeto snapshot JSON retornado pelo servidor
                string text = req.downloadHandler.text;
                int idx = text.IndexOf("\"snapshot\":", StringComparison.Ordinal);
                if (idx >= 0)
                {
                    string sub = text.Substring(idx + 11).Trim();
                    if (sub.EndsWith("}")) sub = sub.Substring(0, sub.Length - 1);
                    _saveRepo.DeserializeFromJson(_session, sub);
                    _session.Log("Progresso carregado da Nuvem!");
                }
            }
        }

        private void BeginOnlineMatchFromDto(MatchDto match)
        {
            _waitingForOpponent = false;
            IsPolling = true;
            CurrentOnlineMatchId = match.matchId;
            _lastSeq = 0;

            bool amP1 = match.player1 != null && match.player1.playerId == _session.PvPProfile.PlayerId;
            var opp = amP1 ? match.player2 : match.player1;
            List<CombatUnitState> oppSquad = null;
            if (opp != null && !string.IsNullOrEmpty(opp.squadJson))
            {
                var wrapper = JsonUtility.FromJson<SquadWrapperDto>(opp.squadJson);
                if (wrapper != null && wrapper.Units.Count > 0) oppSquad = wrapper.Units;
            }

            _session.StartPvPMatch(
                PvPModeType.OnlineMatch,
                _balancedRules,
                oppSquad,
                match.matchId,
                amP1 ? 1 : 2,
                opp?.displayName ?? "Oponente Online",
                opp?.elo ?? 1000);
        }

        private static UnityWebRequest PostJson(string url, string json)
        {
            var req = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            return req;
        }
    }
}
