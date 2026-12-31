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

        [Serializable]
        private sealed class WsMatchEnvelopeDto
        {
            public MatchDto match;
        }

        private GameSession _session;
        private LocalJsonSaveRepository _saveRepo;
        private PvPWebSocketClient _wsClient;
        private string _wsAuthToken = string.Empty;
        private string _wsBaseUrl = string.Empty;
        private float _pollTimer;
        private bool _waitingForOpponent;
        private bool _balancedRules;
        private int _lastSeq;
        private string _currentLocalPlayerId;
        private string _currentOpponentPlayerId;

        public event Action<List<(string name, int elo, int wins, int losses)>> OnLeaderboardReceived;

        public void Initialize(GameSession session, LocalJsonSaveRepository saveRepo)
        {
            if (_session != null)
            {
                _session.OnLocalPvPActionGenerated -= HandleLocalActionGenerated;
                _session.OnOnlinePvPMatchEnded -= HandleOnlineMatchEnded;
            }

            _session = session;
            _saveRepo = saveRepo;
            if (_session != null)
            {
                _session.OnLocalPvPActionGenerated += HandleLocalActionGenerated;
                _session.OnOnlinePvPMatchEnded += HandleOnlineMatchEnded;
            }
        }

        private void OnDestroy()
        {
            if (_session != null)
            {
                _session.OnLocalPvPActionGenerated -= HandleLocalActionGenerated;
                _session.OnOnlinePvPMatchEnded -= HandleOnlineMatchEnded;
            }

            if (_wsClient != null)
            {
                _wsClient.OnEnvelopeReceived -= HandleWebSocketEnvelope;
                _wsClient.Dispose();
                _wsClient = null;
            }
            _wsAuthToken = string.Empty;
            _wsBaseUrl = string.Empty;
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
            if (_wsClient != null)
            {
                if (_wsClient.IsRunning || (!string.IsNullOrEmpty(CurrentOnlineMatchId) && !_waitingForOpponent))
                {
                    string currentToken = ResolveAuthToken() ?? string.Empty;
                    if (!string.Equals(_wsAuthToken, currentToken, StringComparison.Ordinal))
                    {
                        _wsAuthToken = currentToken;
                        _wsClient.UpdateAuthToken(currentToken);
                    }
                }

                _wsClient.Tick(Time.unscaledDeltaTime);
            }

            if (!IsPolling || _session == null) return;

            if (!_waitingForOpponent && _wsClient != null && _wsClient.IsConnected)
                return;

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
            string matchId = CurrentOnlineMatchId;
            if (string.IsNullOrEmpty(matchId) || payload == null) return;

            string localPlayerId = !string.IsNullOrWhiteSpace(_currentLocalPlayerId)
                ? _currentLocalPlayerId
                : ResolvePlayerId();
            if (!string.IsNullOrWhiteSpace(localPlayerId) && payload.PlayerId != localPlayerId)
            {
                payload = new PvPActionPayload
                {
                    Seq = payload.Seq,
                    PlayerId = localPlayerId,
                    ActionType = payload.ActionType,
                    UnitId = payload.UnitId,
                    SkillId = payload.SkillId,
                    TargetX = payload.TargetX,
                    TargetZ = payload.TargetZ,
                    DeclaredWinnerId = payload.DeclaredWinnerId
                };
            }

            SendMatchAction(matchId, payload);
        }

        private void HandleOnlineMatchEnded(bool localWon)
        {
            string matchId = CurrentOnlineMatchId;
            if (string.IsNullOrEmpty(matchId)) return;

            string localPlayerId = !string.IsNullOrWhiteSpace(_currentLocalPlayerId)
                ? _currentLocalPlayerId
                : ResolvePlayerId();
            string winnerId = localWon ? localPlayerId : _currentOpponentPlayerId;
            if (string.IsNullOrWhiteSpace(winnerId))
                winnerId = null;

            IsPolling = false;
            CurrentOnlineMatchId = null;
            _waitingForOpponent = false;
            _currentOpponentPlayerId = null;
            _currentLocalPlayerId = null;

            if (string.IsNullOrWhiteSpace(localPlayerId))
                return;

            if (string.IsNullOrEmpty(winnerId))
                _session?.Log("Aviso PvP Online: ID do vencedor indisponível; encerramento enviado sem declaredWinnerId.");

            SendMatchAction(matchId, new PvPActionPayload
            {
                PlayerId = localPlayerId,
                ActionType = "finish",
                DeclaredWinnerId = winnerId
            });
        }

        private IEnumerator CoMatchmake(string roomCode)
        {
            if (_session == null) yield break;

            string playerId = ResolvePlayerId();
            if (string.IsNullOrEmpty(playerId))
            {
                _session.Log("Erro matchmaking: playerId inválido ou indisponível.");
                yield break;
            }

            string displayName = _session.PvPProfile != null && !string.IsNullOrWhiteSpace(_session.PvPProfile.DisplayName)
                ? _session.PvPProfile.DisplayName
                : playerId;
            var squadUnits = _session.PlayerSquad != null
                ? new List<CombatUnitState>(_session.PlayerSquad)
                : new List<CombatUnitState>();
            string squadJson = JsonUtility.ToJson(new SquadWrapperDto { Units = squadUnits });
            var reqDto = new MatchmakeRequestDto
            {
                playerId = playerId,
                displayName = displayName,
                squadJson = squadJson,
                roomCode = roomCode ?? ""
            };

            using (var req = PostJson(BuildUrl("/api/pvp/matchmake"), JsonUtility.ToJson(reqDto)))
            {
                yield return req.SendWebRequest();
                if (_session == null) yield break;

                string body = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (req.responseCode == 401)
                    {
                        _session.Log("Matchmaking PvP exige sessão online autenticada (HTTP 401). Entre na sua conta VPS.");
                    }
                    else if (req.responseCode > 0 && TryFromJson(body, out MatchmakeResponseDto errResp) && !string.IsNullOrEmpty(errResp.error))
                    {
                        _session.Log("Erro matchmaking: " + errResp.error);
                    }
                    else
                    {
                        _session.Log($"Servidor PvP offline ({req.error}). Inicie Z:\\Planet Discover\\Server\\server.mjs ou use PvP Local/Bot.");
                    }
                    yield break;
                }

                if (!TryFromJson(body, out MatchmakeResponseDto resp))
                {
                    _session.Log("Erro matchmaking: resposta inválida do servidor.");
                    yield break;
                }
                if (!resp.ok)
                {
                    _session.Log("Erro matchmaking: " + (!string.IsNullOrEmpty(resp.error) ? resp.error : "falha desconhecida."));
                    yield break;
                }

                if (resp.status == "matched")
                {
                    if (resp.match != null && !string.IsNullOrWhiteSpace(resp.match.matchId))
                        BeginOnlineMatchFromDto(resp.match);
                    else
                        _session.Log("Erro matchmaking: partida pareada sem dados válidos.");
                }
                else if (resp.status == "queued" || resp.status == "waiting")
                {
                    _waitingForOpponent = true;
                    IsPolling = true;
                    CurrentOnlineMatchId = resp.match?.matchId;
                    _currentLocalPlayerId = playerId;
                    _currentOpponentPlayerId = null;
                    _session.Log(string.IsNullOrEmpty(roomCode)
                        ? $"Na fila PvP Online (posição {resp.queuePosition})..."
                        : $"Sala privada '{roomCode}' criada! Aguardando oponente...");
                }
                else
                {
                    _session.Log("Erro matchmaking: " + (!string.IsNullOrEmpty(resp.error) ? resp.error : $"status inesperado ({resp.status})."));
                }
            }
        }

        private IEnumerator CoPollQueue()
        {
            string playerId = !string.IsNullOrWhiteSpace(_currentLocalPlayerId)
                ? _currentLocalPlayerId
                : ResolvePlayerId();
            if (string.IsNullOrEmpty(playerId)) yield break;

            string url = BuildUrl($"/api/pvp/player/{UnityWebRequest.EscapeURL(playerId)}");
            using (var req = GetJson(url))
            {
                yield return req.SendWebRequest();
                if (!_waitingForOpponent || _session == null) yield break;
                if (req.result != UnityWebRequest.Result.Success) yield break;

                string body = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (TryFromJson(body, out PollPlayerResponseDto resp)
                    && resp.ok
                    && resp.activeMatch != null
                    && resp.activeMatch.status == "active"
                    && !string.IsNullOrWhiteSpace(resp.activeMatch.matchId))
                {
                    BeginOnlineMatchFromDto(resp.activeMatch);
                }
            }
        }

        private IEnumerator CoPollMatchActions()
        {
            string matchId = CurrentOnlineMatchId;
            if (string.IsNullOrEmpty(matchId)) yield break;

            string url = BuildUrl($"/api/pvp/match/{UnityWebRequest.EscapeURL(matchId)}?sinceSeq={_lastSeq}");
            using (var req = GetJson(url))
            {
                yield return req.SendWebRequest();
                if (!IsPolling || _waitingForOpponent || _session == null || CurrentOnlineMatchId != matchId) yield break;
                if (req.result != UnityWebRequest.Result.Success) yield break;

                string body = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (!TryFromJson(body, out PollMatchResponseDto resp)
                    || !resp.ok
                    || resp.match == null
                    || resp.match.actions == null)
                    yield break;

                ApplyMatchActions(resp.match.actions);
            }
        }

        private void ApplyMatchActions(List<ActionDto> actions)
        {
            if (_session == null || actions == null) return;

            string localPlayerId = !string.IsNullOrWhiteSpace(_currentLocalPlayerId)
                ? _currentLocalPlayerId
                : ResolvePlayerId();
            int prevLastSeq = _lastSeq;
            foreach (var act in actions)
            {
                if (act == null) continue;
                if (act.seq <= prevLastSeq) continue;
                _lastSeq = Math.Max(_lastSeq, act.seq);
                if (!string.IsNullOrWhiteSpace(localPlayerId) && act.playerId == localPlayerId) continue;
                if (string.IsNullOrEmpty(act.actionType)) continue;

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

        private static ActionSendDto CreateActionSendDto(PvPActionPayload payload)
        {
            return new ActionSendDto
            {
                playerId = payload.PlayerId,
                actionType = payload.ActionType,
                unitId = payload.UnitId,
                skillId = payload.SkillId,
                targetX = payload.TargetX,
                targetZ = payload.TargetZ,
                declaredWinnerId = payload.DeclaredWinnerId
            };
        }

        private void SendMatchAction(string matchId, PvPActionPayload payload)
        {
            if (string.IsNullOrEmpty(matchId) || payload == null) return;

            var dto = CreateActionSendDto(payload);
            if (_wsClient != null && _wsClient.IsConnected)
            {
                if (_wsClient.SendAction(matchId, payload.PlayerId, payload.ActionType, JsonUtility.ToJson(dto)))
                    return;
            }

            StartCoroutine(CoSendAction(matchId, payload));
        }

        private void ConnectAndSubscribeWebSocket(string matchId, string playerId, int sinceSeq)
        {
            if (string.IsNullOrWhiteSpace(matchId))
                return;

            string token = ResolveAuthToken() ?? string.Empty;
            string baseUrl = ServerBaseUrl ?? string.Empty;

            if (_wsClient == null)
            {
                _wsClient = new PvPWebSocketClient();
                _wsClient.OnEnvelopeReceived += HandleWebSocketEnvelope;
                _wsBaseUrl = baseUrl;
                _wsAuthToken = token;
                _wsClient.Connect(baseUrl, token);
                _wsClient.Subscribe(matchId, playerId, sinceSeq);
                return;
            }

            bool baseChanged = !string.Equals(_wsBaseUrl, baseUrl, StringComparison.Ordinal);
            bool tokenChanged = !string.Equals(_wsAuthToken, token, StringComparison.Ordinal);

            if (baseChanged)
            {
                _wsBaseUrl = baseUrl;
                _wsAuthToken = token;
                _wsClient.Connect(baseUrl, token);
            }
            else
            {
                if (tokenChanged)
                {
                    _wsAuthToken = token;
                    _wsClient.UpdateAuthToken(token);
                }

                bool loggedOut = tokenChanged && string.IsNullOrEmpty(token);
                if (loggedOut)
                    return;
                if (!_wsClient.IsRunning && !(_wsClient.AuthRejected && !tokenChanged))
                    _wsClient.Connect(baseUrl, token);
            }

            _wsClient.Subscribe(matchId, playerId, sinceSeq);
        }

        private void HandleWebSocketEnvelope(PvPWsServerEnvelope env)
        {
            if (env == null) return;

            PvPWsServerMessageType msgType = PvPRealtimeProtocol.ParseServerEnvelopeType(env.type);
            if (msgType != PvPWsServerMessageType.MatchState
                && msgType != PvPWsServerMessageType.ActionApplied
                && msgType != PvPWsServerMessageType.MatchFinished)
            {
                return;
            }

            TryFromJson(env.rawJson, out WsMatchEnvelopeDto dto);

            string envelopeMatchId = !string.IsNullOrEmpty(env.matchId)
                ? env.matchId
                : (dto != null && dto.match != null ? dto.match.matchId : null);

            if (_session != null
                && !_waitingForOpponent
                && !string.IsNullOrEmpty(CurrentOnlineMatchId)
                && string.Equals(envelopeMatchId, CurrentOnlineMatchId, StringComparison.Ordinal)
                && dto != null
                && dto.match != null
                && dto.match.actions != null)
            {
                ApplyMatchActions(dto.match.actions);
            }

            bool isFinishedState = msgType == PvPWsServerMessageType.MatchFinished
                || (msgType == PvPWsServerMessageType.MatchState
                    && dto != null
                    && dto.match != null
                    && string.Equals(dto.match.status, "finished", StringComparison.OrdinalIgnoreCase));
            if (isFinishedState && !string.IsNullOrEmpty(envelopeMatchId))
            {
                _wsClient?.Unsubscribe(envelopeMatchId);
            }
        }

        private IEnumerator CoSendAction(string matchId, PvPActionPayload payload)
        {
            if (string.IsNullOrEmpty(matchId) || payload == null) yield break;

            string url = BuildUrl($"/api/pvp/match/{UnityWebRequest.EscapeURL(matchId)}/action");
            var dto = CreateActionSendDto(payload);

            using (var req = PostJson(url, JsonUtility.ToJson(dto)))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    string body = req.downloadHandler != null ? req.downloadHandler.text : null;
                    string detail = !string.IsNullOrWhiteSpace(body) ? body : req.error;
                    Debug.LogWarning($"[PvPOnline] Falha ao enviar ação '{payload.ActionType}' na partida {matchId} (HTTP {req.responseCode}): {detail}");
                }
            }
        }

        private IEnumerator CoFetchLeaderboard()
        {
            using (var req = UnityWebRequest.Get(BuildUrl("/api/pvp/leaderboard")))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    _session?.Log("Ranking indisponível (servidor PvP offline).");
                    yield break;
                }

                string body = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (!TryFromJson(body, out LeaderboardResponseDto resp) || !resp.ok)
                {
                    _session?.Log("Ranking indisponível (resposta inválida do servidor).");
                    yield break;
                }

                var list = new List<(string, int, int, int)>();
                if (resp.leaderboard != null)
                {
                    foreach (var e in resp.leaderboard)
                    {
                        if (e == null) continue;
                        list.Add((e.displayName ?? e.playerId ?? "Jogador", e.elo, e.wins, e.losses));
                    }
                }
                OnLeaderboardReceived?.Invoke(list);
                _session?.Log($"Ranking global carregado ({list.Count} jogadores).");
            }
        }

        private IEnumerator CoSaveCloud()
        {
            if (_session == null || _saveRepo == null) yield break;

            string playerId = ResolvePlayerId();
            if (string.IsNullOrEmpty(playerId))
            {
                _session.Log("Falha ao salvar na nuvem: playerId inválido ou indisponível.");
                yield break;
            }

            string rawJson = _saveRepo.SerializeToJson(_session);
            if (string.IsNullOrWhiteSpace(rawJson) || !rawJson.TrimStart().StartsWith("{", StringComparison.Ordinal))
            {
                _session.Log("Falha ao salvar na nuvem: snapshot local inválido.");
                yield break;
            }

            string payload = "{\"snapshot\":" + rawJson + "}";
            string url = BuildUrl($"/api/cloud/save/{UnityWebRequest.EscapeURL(playerId)}");
            using (var req = PostJson(url, payload))
            {
                yield return req.SendWebRequest();
                if (_session == null) yield break;
                if (req.result == UnityWebRequest.Result.Success)
                {
                    _session.Log("Progresso salvo na Nuvem do servidor!");
                }
                else if (req.responseCode == 401)
                {
                    _session.Log("Falha ao salvar na nuvem: sessão online expirada ou não autenticada (HTTP 401).");
                }
                else
                {
                    _session.Log($"Falha ao salvar na nuvem: {req.error}");
                }
            }
        }

        private IEnumerator CoLoadCloud()
        {
            if (_session == null || _saveRepo == null) yield break;

            string playerId = ResolvePlayerId();
            if (string.IsNullOrEmpty(playerId))
            {
                _session.Log("Falha ao carregar da nuvem: playerId inválido ou indisponível.");
                yield break;
            }

            string url = BuildUrl($"/api/cloud/save/{UnityWebRequest.EscapeURL(playerId)}");
            using (var req = GetJson(url))
            {
                yield return req.SendWebRequest();
                if (_session == null || _saveRepo == null) yield break;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    _session.Log(req.responseCode == 401
                        ? "Falha ao carregar da nuvem: sessão online expirada ou não autenticada (HTTP 401)."
                        : "Nenhum save na nuvem encontrado ou servidor offline.");
                    yield break;
                }

                string text = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (!TryExtractCloudSnapshotJson(text, out string snapshotJson))
                {
                    _session.Log("Save na nuvem inválido ou vazio.");
                    yield break;
                }

                try
                {
                    _saveRepo.DeserializeFromJson(_session, snapshotJson);
                    _session.Log("Progresso carregado da Nuvem!");
                }
                catch (Exception ex)
                {
                    _session.Log($"Falha ao aplicar save da nuvem: {ex.Message}");
                }
            }
        }

        private void BeginOnlineMatchFromDto(MatchDto match)
        {
            if (match == null || string.IsNullOrWhiteSpace(match.matchId) || _session == null) return;

            string localPlayerId = ResolvePlayerId();
            bool amP1 = match.player1 != null && !string.IsNullOrWhiteSpace(localPlayerId) && match.player1.playerId == localPlayerId;
            var opp = amP1 ? match.player2 : match.player1;

            _waitingForOpponent = false;
            IsPolling = true;
            CurrentOnlineMatchId = match.matchId;
            _lastSeq = 0;
            _currentLocalPlayerId = localPlayerId;
            _currentOpponentPlayerId = opp != null && !string.IsNullOrWhiteSpace(opp.playerId)
                ? opp.playerId.Trim()
                : null;

            List<CombatUnitState> oppSquad = null;
            if (opp != null && !string.IsNullOrWhiteSpace(opp.squadJson) && opp.squadJson.TrimStart().StartsWith("{", StringComparison.Ordinal))
            {
                if (TryFromJson(opp.squadJson, out SquadWrapperDto wrapper) && wrapper.Units != null && wrapper.Units.Count > 0)
                    oppSquad = wrapper.Units;
            }

            string oppName = opp != null && !string.IsNullOrWhiteSpace(opp.displayName)
                ? opp.displayName
                : "Oponente Online";
            int oppElo = opp != null && opp.elo > 0 ? opp.elo : 1000;

            var res = _session.StartPvPMatch(
                PvPModeType.OnlineMatch,
                _balancedRules,
                oppSquad,
                match.matchId,
                amP1 ? 1 : 2,
                oppName,
                oppElo);
            if (res != null && !res.Ok)
            {
                IsPolling = false;
                CurrentOnlineMatchId = null;
                _currentLocalPlayerId = null;
                _currentOpponentPlayerId = null;
                _wsClient?.Unsubscribe();
                _session.Log(res.Message);
                return;
            }

            ConnectAndSubscribeWebSocket(match.matchId, localPlayerId, _lastSeq);
        }

        private string BuildUrl(string path)
        {
            string baseUrl = (ServerBaseUrl ?? string.Empty).Trim().TrimEnd('/');
            return baseUrl + path;
        }

        private static string ResolveAuthToken()
        {
            var backend = VpsAccountBackend.ActiveBackend;
            if (backend == null || string.IsNullOrWhiteSpace(backend.ActivePlayToken))
                return null;
            return backend.ActivePlayToken.Trim();
        }

        private string ResolvePlayerId()
        {
            var backend = VpsAccountBackend.ActiveBackend;
            if (backend != null && !string.IsNullOrWhiteSpace(backend.ActiveRemoteAccountId))
                return backend.ActiveRemoteAccountId.Trim();
            if (_session != null && _session.PvPProfile != null && !string.IsNullOrWhiteSpace(_session.PvPProfile.PlayerId))
                return _session.PvPProfile.PlayerId.Trim();
            return string.Empty;
        }

        private static void AttachAuthHeader(UnityWebRequest req)
        {
            string token = ResolveAuthToken();
            if (!string.IsNullOrEmpty(token))
                req.SetRequestHeader("Authorization", "Bearer " + token);
        }

        private static UnityWebRequest GetJson(string url)
        {
            var req = UnityWebRequest.Get(url);
            AttachAuthHeader(req);
            return req;
        }

        private static UnityWebRequest PostJson(string url, string json)
        {
            var req = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json ?? "{}");
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            AttachAuthHeader(req);
            return req;
        }

        internal static bool TryFromJson<T>(string json, out T result) where T : class
        {
            result = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                result = JsonUtility.FromJson<T>(json);
                return result != null;
            }
            catch
            {
                result = null;
                return false;
            }
        }

        internal static bool TryExtractCloudSnapshotJson(string responseJson, out string snapshotJson)
        {
            snapshotJson = null;
            if (string.IsNullOrWhiteSpace(responseJson)) return false;

            int i = SkipJsonWhitespace(responseJson, 0);
            if (i >= responseJson.Length || responseJson[i] != '{') return false;
            i++;

            string foundSnapshot = null;
            bool okIsFalse = false;

            while (i < responseJson.Length)
            {
                i = SkipJsonWhitespace(responseJson, i);
                if (i >= responseJson.Length) return false;
                if (responseJson[i] == '}') break;

                if (!TryReadJsonString(responseJson, ref i, out string key)) return false;
                i = SkipJsonWhitespace(responseJson, i);
                if (i >= responseJson.Length || responseJson[i] != ':') return false;
                i = SkipJsonWhitespace(responseJson, i + 1);
                if (i >= responseJson.Length) return false;

                if (key == "ok")
                {
                    if (MatchesLiteral(responseJson, i, "false"))
                    {
                        okIsFalse = true;
                        i += 5;
                    }
                    else if (!SkipJsonValue(responseJson, ref i))
                    {
                        return false;
                    }
                }
                else if (key == "snapshot")
                {
                    if (responseJson[i] == '{')
                    {
                        if (!TryExtractBalancedContainer(responseJson, ref i, '{', '}', out string objJson))
                            return false;
                        foundSnapshot = objJson;
                    }
                    else if (responseJson[i] == '"')
                    {
                        if (!TryReadJsonString(responseJson, ref i, out string inner))
                            return false;
                        string trimmed = inner != null ? inner.Trim() : string.Empty;
                        if (trimmed.StartsWith("{", StringComparison.Ordinal) && trimmed.EndsWith("}", StringComparison.Ordinal))
                            foundSnapshot = trimmed;
                    }
                    else if (!SkipJsonValue(responseJson, ref i))
                    {
                        return false;
                    }
                }
                else if (!SkipJsonValue(responseJson, ref i))
                {
                    return false;
                }

                i = SkipJsonWhitespace(responseJson, i);
                if (i >= responseJson.Length) return false;
                if (responseJson[i] == ',')
                {
                    i++;
                    continue;
                }
                if (responseJson[i] == '}') break;
                return false;
            }

            if (okIsFalse || string.IsNullOrWhiteSpace(foundSnapshot)) return false;
            snapshotJson = foundSnapshot;
            return true;
        }

        private static int SkipJsonWhitespace(string s, int index)
        {
            while (index < s.Length && char.IsWhiteSpace(s[index])) index++;
            return index;
        }

        private static bool MatchesLiteral(string s, int index, string literal)
        {
            if (index + literal.Length > s.Length) return false;
            if (string.Compare(s, index, literal, 0, literal.Length, StringComparison.Ordinal) != 0) return false;
            int end = index + literal.Length;
            if (end >= s.Length) return true;
            char next = s[end];
            return char.IsWhiteSpace(next) || next == ',' || next == '}' || next == ']';
        }

        private static bool TryReadJsonString(string s, ref int index, out string value)
        {
            value = null;
            if (index >= s.Length || s[index] != '"') return false;
            index++;
            var sb = new StringBuilder();

            while (index < s.Length)
            {
                char c = s[index++];
                if (c == '"')
                {
                    value = sb.ToString();
                    return true;
                }
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }
                if (index >= s.Length) return false;
                char esc = s[index++];
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (index + 4 > s.Length) return false;
                        int code = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            char h = s[index + k];
                            int digit;
                            if (h >= '0' && h <= '9') digit = h - '0';
                            else if (h >= 'a' && h <= 'f') digit = 10 + (h - 'a');
                            else if (h >= 'A' && h <= 'F') digit = 10 + (h - 'A');
                            else return false;
                            code = (code << 4) | digit;
                        }
                        index += 4;
                        sb.Append((char)code);
                        break;
                    default:
                        return false;
                }
            }

            return false;
        }

        private static bool TryExtractBalancedContainer(string s, ref int index, char open, char close, out string raw)
        {
            raw = null;
            if (index >= s.Length || s[index] != open) return false;
            int start = index;
            int depth = 0;
            bool inString = false;
            bool escaped = false;

            while (index < s.Length)
            {
                char c = s[index++];
                if (inString)
                {
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"')
                {
                    inString = true;
                }
                else if (c == open)
                {
                    depth++;
                }
                else if (c == close)
                {
                    depth--;
                    if (depth == 0)
                    {
                        raw = s.Substring(start, index - start);
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool SkipJsonValue(string s, ref int index)
        {
            if (index >= s.Length) return false;
            char c = s[index];
            if (c == '"') return TryReadJsonString(s, ref index, out _);
            if (c == '{') return TryExtractBalancedContainer(s, ref index, '{', '}', out _);
            if (c == '[') return TryExtractBalancedContainer(s, ref index, '[', ']', out _);

            int start = index;
            while (index < s.Length)
            {
                char ch = s[index];
                if (char.IsWhiteSpace(ch) || ch == ',' || ch == '}' || ch == ']') break;
                index++;
            }
            return index > start;
        }
    }
}
