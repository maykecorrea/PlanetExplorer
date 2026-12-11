using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Online;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Serviço cliente unificado do Chat Global Online (Chat · Trade · Clan) e do Sistema de Clãs.
    /// - Quando há sessão online ativa na VPS (<see cref="VpsAccountBackend.ActiveBackend"/>), comunica-se
    ///   assincronamente com <c>/api/chat/*</c> e <c>/api/clans/*</c> com polling incremental (<c>sinceId</c>).
    /// - Quando o jogador está em modo local/offline ou a VPS está inacessível, cai suavemente para
    ///   um modo local persistido em <c>PlayerPrefs</c> (com diretório inicial de clãs de exemplo),
    ///   garantindo que todas as abas e gestão de clã funcionem 100% sem travamentos.
    /// </summary>
    public sealed class OnlineSocialService
    {
        private const string LocalStatePrefsKey = "PD_OnlineSocial_LocalFallback_v1";
        private const int MaxCachedMessagesPerChannel = 120;

        private static OnlineSocialService _instance;
        public static OnlineSocialService Instance
        {
            get
            {
                if (_instance == null)
                {
                    string baseUrl = VpsAccountBackend.ActiveBackend != null
                        ? VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl
                        : BackendEndpointConfig.ResolveApiBaseUrl();
                    _instance = new OnlineSocialService(
                        new OnlineSocialApiClient(baseUrl, new UnityWebRequestVpsTransport()),
                        () => VpsAccountBackend.ActiveBackend != null ? VpsAccountBackend.ActiveBackend.ActivePlayToken : null,
                        () => VpsAccountBackend.ActiveBackend != null ? VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId : "local_player");
                }
                return _instance;
            }
        }

        private readonly OnlineSocialApiClient _api;
        private readonly Func<string> _tokenProvider;
        private readonly Func<string> _accountIdProvider;
        private readonly bool _blockingForTests;

        private readonly Dictionary<OnlineChatChannel, List<OnlineChatMessage>> _messages = new Dictionary<OnlineChatChannel, List<OnlineChatMessage>>
        {
            { OnlineChatChannel.Chat, new List<OnlineChatMessage>(64) },
            { OnlineChatChannel.Trade, new List<OnlineChatMessage>(64) },
            { OnlineChatChannel.Clan, new List<OnlineChatMessage>(64) },
        };
        private readonly Dictionary<OnlineChatChannel, long> _lastIds = new Dictionary<OnlineChatChannel, long>
        {
            { OnlineChatChannel.Chat, 0L },
            { OnlineChatChannel.Trade, 0L },
            { OnlineChatChannel.Clan, 0L },
        };
        private readonly Dictionary<OnlineChatChannel, int> _unread = new Dictionary<OnlineChatChannel, int>
        {
            { OnlineChatChannel.Chat, 0 },
            { OnlineChatChannel.Trade, 0 },
            { OnlineChatChannel.Clan, 0 },
        };

        private readonly List<ClanSummary> _browsedClans = new List<ClanSummary>(32);
        private ClanDetailState _clanState = new ClanDetailState();
        private OnlineChatChannel _activeChannel = OnlineChatChannel.Chat;
        private GameSession _session;
        private bool _pollInFlight;
        private bool _localSeeded;
        private long _localNextMsgId = 100;

        [Serializable]
        private sealed class LocalSocialSnapshot
        {
            public ClanDetailState ClanState;
            public List<ClanSummary> Directory = new List<ClanSummary>();
            public List<OnlineChatMessage> ChatMessages = new List<OnlineChatMessage>();
            public List<OnlineChatMessage> TradeMessages = new List<OnlineChatMessage>();
            public List<OnlineChatMessage> ClanMessages = new List<OnlineChatMessage>();
            public long NextMsgId = 100;
        }

        public OnlineSocialService(
            OnlineSocialApiClient api,
            Func<string> tokenProvider,
            Func<string> accountIdProvider,
            bool blockingForTests = false)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _tokenProvider = tokenProvider ?? (() => null);
            _accountIdProvider = accountIdProvider ?? (() => "local_player");
            _blockingForTests = blockingForTests;
        }

        public bool IsOnlineConnected { get; private set; }
        public int OnlinePlayerCount { get; private set; } = 1;
        public OnlineChatChannel ActiveChannel => _activeChannel;
        public ClanDetailState CurrentClanState => _clanState;
        public IReadOnlyList<ClanSummary> BrowsedClans => _browsedClans;
        public string CurrentAccountId => string.IsNullOrEmpty(_accountIdProvider()) ? "local_player" : _accountIdProvider();

        public event Action<OnlineChatChannel> OnChatMessagesUpdated;
        public event Action<ClanDetailState> OnClanStateUpdated;
        public event Action<IReadOnlyList<ClanSummary>> OnClanDirectoryUpdated;
        public event Action<string, bool> OnStatusToast;

        public void BindSession(GameSession session)
        {
            _session = session;
        }

        public void SetActiveChannel(OnlineChatChannel channel)
        {
            _activeChannel = channel;
            _unread[channel] = 0;
        }

        public IReadOnlyList<OnlineChatMessage> GetMessages(OnlineChatChannel channel) => _messages[channel];
        public int GetUnreadCount(OnlineChatChannel channel) => _unread[channel];
        public int TotalUnreadCount => _unread[OnlineChatChannel.Chat] + _unread[OnlineChatChannel.Trade] + _unread[OnlineChatChannel.Clan];
        public void ClearUnread(OnlineChatChannel channel) => _unread[channel] = 0;

        public string ResolveHeroName()
        {
            if (_session?.Journey != null && !string.IsNullOrWhiteSpace(_session.Journey.HeroName))
                return _session.Journey.HeroName.Trim();
            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && !string.IsNullOrWhiteSpace(_session.PlayerSquad[0]?.Name))
                return _session.PlayerSquad[0].Name.Trim();
            return "Portador";
        }

        public int ResolveHeroLevel()
        {
            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                return Math.Max(1, _session.PlayerSquad[0].Level);
            return 1;
        }

        public int ResolveHeroPowerScore()
        {
            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                var u = _session.PlayerSquad[0];
                return Math.Max(100, u.Level * 35 + u.MaxHp / 4 + u.EffectiveAtk * 4 + u.EffectiveMag * 4);
            }
            return 150;
        }

        public string ResolveLocationLabel()
        {
            if (_session != null && !string.IsNullOrWhiteSpace(_session.CurrentSaveLocationLabel))
                return _session.CurrentSaveLocationLabel;
            return "Khar-Dûn";
        }

        private string ResolveToken() => _tokenProvider != null ? _tokenProvider() : null;

        private bool HasLiveOnlineToken => !string.IsNullOrEmpty(ResolveToken());

        // =========================================================================
        // POLLING & SINCRONIZAÇÃO DE CHAT
        // =========================================================================
        public void PollChannel(OnlineChatChannel channel)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                IsOnlineConnected = false;
                OnChatMessagesUpdated?.Invoke(channel);
                return;
            }

            if (_pollInFlight && !_blockingForTests) return;
            _pollInFlight = true;

            long sinceId = _lastIds[channel];
            _api.GetMessages(token, channel, sinceId, 60, ResolveHeroName(), ResolveLocationLabel(), _blockingForTests, res =>
            {
                _pollInFlight = false;
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    OnlinePlayerCount = Math.Max(1, res.Body.onlineCount);
                    if (res.Body.messages != null && res.Body.messages.Count > 0)
                    {
                        bool firstLoad = sinceId == 0L;
                        var list = _messages[channel];
                        int added = 0;
                        for (int i = 0; i < res.Body.messages.Count; i++)
                        {
                            var m = res.Body.messages[i]?.ToModel();
                            if (m == null) continue;
                            if (m.Id <= _lastIds[channel]) continue;
                            _lastIds[channel] = m.Id;
                            list.Add(m);
                            added++;
                        }
                        TrimMessageBuffer(list);
                        if (added > 0 && !firstLoad && channel != _activeChannel)
                            _unread[channel] += added;
                    }
                    OnChatMessagesUpdated?.Invoke(channel);
                    return;
                }

                if (res.ShouldFallbackOffline)
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                    OnChatMessagesUpdated?.Invoke(channel);
                }
            });
        }

        public void SendChatMessage(
            OnlineChatChannel channel,
            string rawText,
            string tradeItemId = "",
            string tradeItemName = "",
            int tradePrice = 0,
            Action<bool, string> done = null)
        {
            if (OnlineChatAndClanRules.TryParseChannelSlashCommand(rawText, out var parsedCh, out string rest))
            {
                SetActiveChannel(parsedCh);
                channel = parsedCh;
                rawText = rest;
                if (string.IsNullOrWhiteSpace(rawText))
                {
                    OnChatMessagesUpdated?.Invoke(channel);
                    done?.Invoke(true, "");
                    return;
                }
            }

            string clean = OnlineChatAndClanRules.SanitizeText(rawText, OnlineChatAndClanRules.MaxMessageLength);
            if (string.IsNullOrEmpty(clean))
            {
                done?.Invoke(false, "Digite uma mensagem.");
                return;
            }

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                SendChatLocalFallback(channel, clean, tradeItemId, tradeItemName, tradePrice, done);
                return;
            }

            _api.SendMessage(
                token, channel, clean, ResolveHeroName(), ResolveHeroLevel(), ResolveLocationLabel(),
                tradeItemId, tradeItemName, tradePrice, _blockingForTests, res =>
                {
                    if (res.Ok && res.Body != null && res.Body.ok && res.Body.message != null)
                    {
                        IsOnlineConnected = true;
                        OnlinePlayerCount = Math.Max(1, res.Body.onlineCount);
                        var m = res.Body.message.ToModel();
                        AppendUniqueMessage(channel, m);
                        OnChatMessagesUpdated?.Invoke(channel);
                        done?.Invoke(true, "");
                        return;
                    }

                    if (res.ShouldFallbackOffline)
                    {
                        IsOnlineConnected = false;
                        SendChatLocalFallback(channel, clean, tradeItemId, tradeItemName, tradePrice, done);
                        return;
                    }

                    string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Falha ao enviar mensagem.";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                });
        }

        // =========================================================================
        // SISTEMA DE CLÃS (ONLINE + FALLBACK LOCAL)
        // =========================================================================
        public void RefreshMyClan(Action<ClanDetailState> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                IsOnlineConnected = false;
                OnClanStateUpdated?.Invoke(_clanState);
                done?.Invoke(_clanState);
                return;
            }

            _api.GetMyClan(token, ResolveHeroName(), ResolveHeroLevel(), ResolveHeroPowerScore(), _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    _clanState = res.Body.ToModel();
                    OnlinePlayerCount = Math.Max(1, _clanState.GlobalOnlineCount);
                    OnClanStateUpdated?.Invoke(_clanState);
                    done?.Invoke(_clanState);
                    return;
                }
                if (res.ShouldFallbackOffline)
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                }
                OnClanStateUpdated?.Invoke(_clanState);
                done?.Invoke(_clanState);
            });
        }

        public void SearchClans(string query = "", Action<IReadOnlyList<ClanSummary>> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                var filtered = FilterLocalDirectory(query);
                OnClanDirectoryUpdated?.Invoke(filtered);
                done?.Invoke(filtered);
                return;
            }

            _api.ListClans(token, query, 30, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    OnlinePlayerCount = Math.Max(1, res.Body.onlineCount);
                    _browsedClans.Clear();
                    if (res.Body.clans != null)
                        for (int i = 0; i < res.Body.clans.Count; i++)
                            if (res.Body.clans[i] != null) _browsedClans.Add(res.Body.clans[i].ToModel());
                    OnClanDirectoryUpdated?.Invoke(_browsedClans);
                    done?.Invoke(_browsedClans);
                    return;
                }
                if (res.ShouldFallbackOffline)
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                    var filtered = FilterLocalDirectory(query);
                    OnClanDirectoryUpdated?.Invoke(filtered);
                    done?.Invoke(filtered);
                    return;
                }
                done?.Invoke(_browsedClans);
            });
        }

        public void CreateClan(
            string name,
            string tag,
            string emblemId,
            string accentHex,
            string description,
            ClanRecruitmentMode recruitmentMode,
            Action<bool, string> done = null)
        {
            string nameErr = OnlineChatAndClanRules.ValidateClanName(name);
            if (nameErr != null) { OnStatusToast?.Invoke(nameErr, true); done?.Invoke(false, nameErr); return; }
            string tagErr = OnlineChatAndClanRules.ValidateClanTag(tag);
            if (tagErr != null) { OnStatusToast?.Invoke(tagErr, true); done?.Invoke(false, tagErr); return; }

            if (_session?.Inventory != null && _session.Inventory.Gold < OnlineChatAndClanRules.ClanCreationCostSovereigns)
            {
                string err = $"São necessários {OnlineChatAndClanRules.ClanCreationCostSovereigns} Soberanos para fundar um Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }

            string cleanName = OnlineChatAndClanRules.SanitizeText(name, OnlineChatAndClanRules.MaxClanNameLength);
            string cleanTag = OnlineChatAndClanRules.SanitizeText(tag, OnlineChatAndClanRules.MaxClanTagLength).ToUpperInvariant();
            string cleanDesc = OnlineChatAndClanRules.SanitizeText(description, OnlineChatAndClanRules.MaxDescriptionLength);

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                CreateClanLocalFallback(cleanName, cleanTag, emblemId, accentHex, cleanDesc, recruitmentMode, done);
                return;
            }

            _api.CreateClan(
                token, cleanName, cleanTag, emblemId, accentHex, cleanDesc, recruitmentMode,
                ResolveHeroName(), ResolveHeroLevel(), ResolveHeroPowerScore(), _blockingForTests, res =>
                {
                    if (res.Ok && res.Body != null && res.Body.ok)
                    {
                        if (_session?.Inventory != null)
                            _session.Inventory.Gold = Math.Max(0, _session.Inventory.Gold - OnlineChatAndClanRules.ClanCreationCostSovereigns);
                        _clanState = res.Body.ToModel();
                        _lastIds[OnlineChatChannel.Clan] = 0L;
                        _messages[OnlineChatChannel.Clan].Clear();
                        OnClanStateUpdated?.Invoke(_clanState);
                        PollChannel(OnlineChatChannel.Clan);
                        OnStatusToast?.Invoke($"Clã [{cleanTag}] {cleanName} fundado com sucesso!", false);
                        done?.Invoke(true, "");
                        return;
                    }
                    if (res.ShouldFallbackOffline)
                    {
                        CreateClanLocalFallback(cleanName, cleanTag, emblemId, accentHex, cleanDesc, recruitmentMode, done);
                        return;
                    }
                    string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível criar o Clã.";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                });
        }

        public void JoinClan(string clanId, string note = "", Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                JoinClanLocalFallback(clanId, done);
                return;
            }

            _api.JoinClan(token, clanId, ResolveHeroName(), ResolveHeroLevel(), ResolveHeroPowerScore(), note, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    if (string.Equals(res.Body.status, "requested", StringComparison.OrdinalIgnoreCase))
                    {
                        string msg = !string.IsNullOrEmpty(res.Body.message) ? res.Body.message : "Solicitação enviada ao Clã!";
                        OnStatusToast?.Invoke(msg, false);
                        done?.Invoke(true, msg);
                        return;
                    }
                    _clanState = res.Body.ToModel();
                    _lastIds[OnlineChatChannel.Clan] = 0L;
                    _messages[OnlineChatChannel.Clan].Clear();
                    OnClanStateUpdated?.Invoke(_clanState);
                    PollChannel(OnlineChatChannel.Clan);
                    OnStatusToast?.Invoke($"Você entrou no Clã [{_clanState.Clan?.Tag}] {_clanState.Clan?.Name}!", false);
                    done?.Invoke(true, "");
                    return;
                }
                if (res.ShouldFallbackOffline) { JoinClanLocalFallback(clanId, done); return; }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível entrar no Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void LeaveClan(Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                LeaveOrDisbandLocalFallback(disband: false, done);
                return;
            }

            _api.LeaveClan(token, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    _clanState = new ClanDetailState { InClan = false, GlobalOnlineCount = OnlinePlayerCount };
                    _messages[OnlineChatChannel.Clan].Clear();
                    _lastIds[OnlineChatChannel.Clan] = 0L;
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
                    OnStatusToast?.Invoke("Você saiu do Clã.", false);
                    done?.Invoke(true, "");
                    return;
                }
                if (res.ShouldFallbackOffline) { LeaveOrDisbandLocalFallback(disband: false, done); return; }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Erro ao sair do Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void DisbandClan(Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                LeaveOrDisbandLocalFallback(disband: true, done);
                return;
            }

            _api.DisbandClan(token, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    _clanState = new ClanDetailState { InClan = false, GlobalOnlineCount = OnlinePlayerCount };
                    _messages[OnlineChatChannel.Clan].Clear();
                    _lastIds[OnlineChatChannel.Clan] = 0L;
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
                    OnStatusToast?.Invoke("Clã dissolvido.", false);
                    done?.Invoke(true, "");
                    return;
                }
                if (res.ShouldFallbackOffline) { LeaveOrDisbandLocalFallback(disband: true, done); return; }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Erro ao dissolver o Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void InvitePlayer(string targetUsername, Action<bool, string> done = null)
        {
            string clean = OnlineChatAndClanRules.SanitizeText(targetUsername, 32);
            if (string.IsNullOrEmpty(clean)) { done?.Invoke(false, "Informe o nome do jogador."); return; }

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                string msg = $"Convite local registrado para {clean} (conecte-se online para envio em rede).";
                OnStatusToast?.Invoke(msg, false);
                done?.Invoke(true, msg);
                return;
            }

            _api.InvitePlayer(token, clean, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    string msg = !string.IsNullOrEmpty(res.Body.message) ? res.Body.message : $"Convite enviado para {clean}!";
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível convidar este jogador.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void RespondInvite(long inviteId, bool accept, Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token)) { done?.Invoke(false, "Disponível online."); return; }
            _api.RespondInvite(token, inviteId, accept, ResolveHeroName(), ResolveHeroLevel(), ResolveHeroPowerScore(), _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    if (accept)
                    {
                        _clanState = res.Body.ToModel();
                        _lastIds[OnlineChatChannel.Clan] = 0L;
                        _messages[OnlineChatChannel.Clan].Clear();
                        OnClanStateUpdated?.Invoke(_clanState);
                        PollChannel(OnlineChatChannel.Clan);
                        OnStatusToast?.Invoke("Convite aceito! Bem-vindo ao Clã.", false);
                    }
                    else
                    {
                        RefreshMyClan();
                        OnStatusToast?.Invoke("Convite recusado.", false);
                    }
                    done?.Invoke(true, "");
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Erro ao responder convite.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void RespondJoinRequest(long requestId, bool approve, Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token)) { done?.Invoke(false, "Disponível online."); return; }
            _api.RespondJoinRequest(token, requestId, approve, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    RefreshMyClan();
                    OnStatusToast?.Invoke(approve ? "Jogador aprovado no Clã!" : "Solicitação recusada.", false);
                    done?.Invoke(true, "");
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Erro ao processar solicitação.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void SetMemberRole(string targetAccountId, ClanRole role, Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                if (_clanState.InClan)
                {
                    var m = _clanState.Members.Find(x => x.AccountId == targetAccountId);
                    if (m != null)
                    {
                        m.Role = role;
                        SaveLocalFallback();
                        OnClanStateUpdated?.Invoke(_clanState);
                        OnStatusToast?.Invoke($"Patente de {m.HeroName} atualizada para {OnlineChatAndClanRules.GetRoleLabel(role, true)}.", false);
                        done?.Invoke(true, "");
                        return;
                    }
                }
                done?.Invoke(false, "Membro não encontrado.");
                return;
            }

            _api.SetMemberRole(token, targetAccountId, role, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    _clanState = res.Body.ToModel();
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnStatusToast?.Invoke("Cargo atualizado com sucesso!", false);
                    done?.Invoke(true, "");
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível alterar o cargo.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void KickMember(string targetAccountId, Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                if (_clanState.InClan)
                {
                    int removed = _clanState.Members.RemoveAll(x => x.AccountId == targetAccountId && x.AccountId != CurrentAccountId);
                    if (removed > 0)
                    {
                        if (_clanState.Clan != null) _clanState.Clan.MemberCount = _clanState.Members.Count;
                        SaveLocalFallback();
                        OnClanStateUpdated?.Invoke(_clanState);
                        OnStatusToast?.Invoke("Membro removido do Clã.", false);
                        done?.Invoke(true, "");
                        return;
                    }
                }
                done?.Invoke(false, "Não foi possível remover.");
                return;
            }

            _api.KickMember(token, targetAccountId, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    _clanState = res.Body.ToModel();
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnStatusToast?.Invoke("Membro removido do Clã.", false);
                    done?.Invoke(true, "");
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Sem permissão para expulsar.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void UpdateClanSettings(string description, string motd, ClanRecruitmentMode mode, string emblemId, string accentHex, Action<bool, string> done = null)
        {
            string cleanDesc = OnlineChatAndClanRules.SanitizeText(description, OnlineChatAndClanRules.MaxDescriptionLength);
            string cleanMotd = OnlineChatAndClanRules.SanitizeText(motd, OnlineChatAndClanRules.MaxMotdLength);

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                if (_clanState.InClan && _clanState.Clan != null)
                {
                    _clanState.Clan.Description = cleanDesc;
                    _clanState.Clan.Motd = cleanMotd;
                    _clanState.Clan.RecruitmentMode = mode;
                    if (!string.IsNullOrEmpty(emblemId)) _clanState.Clan.EmblemId = emblemId;
                    if (!string.IsNullOrEmpty(accentHex)) _clanState.Clan.AccentHex = accentHex;
                    SaveLocalFallback();
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnStatusToast?.Invoke("Configurações do Clã salvas!", false);
                    done?.Invoke(true, "");
                    return;
                }
                done?.Invoke(false, "Você não está em um Clã.");
                return;
            }

            _api.UpdateSettings(token, cleanDesc, cleanMotd, mode, emblemId, accentHex, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    _clanState = res.Body.ToModel();
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnStatusToast?.Invoke("Configurações do Clã atualizadas!", false);
                    done?.Invoke(true, "");
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Erro ao salvar configurações.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void DonateToClan(int amount, Action<bool, string> done = null)
        {
            if (amount < OnlineChatAndClanRules.MinDonationSovereigns || amount > OnlineChatAndClanRules.MaxDonationSovereigns)
            {
                string err = $"Doe entre {OnlineChatAndClanRules.MinDonationSovereigns} e {OnlineChatAndClanRules.MaxDonationSovereigns} Soberanos.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }
            if (_session?.Inventory != null && _session.Inventory.Gold < amount)
            {
                string err = $"Soberanos insuficientes (você tem {_session.Inventory.Gold}).";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                DonateLocalFallback(amount, done);
                return;
            }

            _api.DonateToTreasury(token, amount, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    if (_session?.Inventory != null)
                        _session.Inventory.Gold = Math.Max(0, _session.Inventory.Gold - amount);
                    _clanState = res.Body.ToModel();
                    OnClanStateUpdated?.Invoke(_clanState);
                    PollChannel(OnlineChatChannel.Clan);
                    string msg = res.Body.leveledUp
                        ? $"★ Clã subiu para Nível {res.Body.newLevel}! (+{amount} XP)"
                        : $"Doação de {amount} Soberanos concluída (+{amount} XP do Clã)!";
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                if (res.ShouldFallbackOffline) { DonateLocalFallback(amount, done); return; }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível concluir a doação.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        // =========================================================================
        // FALLBACK LOCAL / OFFLINE (100% FUNCIONAL PARA TESTE E JOGO LOCAL)
        // =========================================================================
        private void EnsureLocalFallbackInitialized()
        {
            if (_localSeeded) return;
            _localSeeded = true;

            string raw = Application.isPlaying ? PlayerPrefs.GetString(LocalStatePrefsKey, "") : "";
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    var snap = JsonUtility.FromJson<LocalSocialSnapshot>(raw);
                    if (snap != null)
                    {
                        _clanState = snap.ClanState ?? new ClanDetailState();
                        _browsedClans.Clear();
                        if (snap.Directory != null) _browsedClans.AddRange(snap.Directory);
                        if (snap.ChatMessages != null) _messages[OnlineChatChannel.Chat] = snap.ChatMessages;
                        if (snap.TradeMessages != null) _messages[OnlineChatChannel.Trade] = snap.TradeMessages;
                        if (snap.ClanMessages != null) _messages[OnlineChatChannel.Clan] = snap.ClanMessages;
                        _localNextMsgId = Math.Max(100, snap.NextMsgId);
                        if (_browsedClans.Count > 0) return;
                    }
                }
                catch { /* re-seed below */ }
            }

            if (_browsedClans.Count == 0)
            {
                _browsedClans.Add(new ClanSummary
                {
                    ClanId = "local_clan_anu",
                    Name = "Ordem de Anu",
                    Tag = "ANU",
                    EmblemId = "crest_clan_solar_crown",
                    AccentHex = "#FFD166",
                    Description = "Guardiões antigos explorando Khar-Dûn e Vael-Mora.",
                    Motd = "Bem-vindos! Raids na Caverna da Serpente toda noite.",
                    RecruitmentMode = ClanRecruitmentMode.Open,
                    Level = 4,
                    Xp = 15200,
                    NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(4),
                    TreasurySovereigns = 18500,
                    MaxMembers = OnlineChatAndClanRules.MaxMembersForLevel(4),
                    MemberCount = 12,
                    OnlineCount = 4
                });
                _browsedClans.Add(new ClanSummary
                {
                    ClanId = "local_clan_void",
                    Name = "Lobos do Vazio",
                    Tag = "VOID",
                    EmblemId = "crest_clan_void_wolf",
                    AccentHex = "#B983FF",
                    Description = "Caçadores de chefes cósmicos e comércio estelar.",
                    Motd = "Foco em equipamentos Tier 4+ e fusão de gemas.",
                    RecruitmentMode = ClanRecruitmentMode.Open,
                    Level = 3,
                    Xp = 6400,
                    NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(3),
                    TreasurySovereigns = 9200,
                    MaxMembers = OnlineChatAndClanRules.MaxMembersForLevel(3),
                    MemberCount = 9,
                    OnlineCount = 3
                });
                _browsedClans.Add(new ClanSummary
                {
                    ClanId = "local_clan_nova",
                    Name = "Fênix Nebulosa",
                    Tag = "NOVA",
                    EmblemId = "crest_clan_nebula_phoenix",
                    AccentHex = "#38E8FF",
                    Description = "Esquadrão de combate espacial 6-DOF e conquista planetária.",
                    Motd = "Nave-Mãe pronta para dobra quântica!",
                    RecruitmentMode = ClanRecruitmentMode.Open,
                    Level = 2,
                    Xp = 1850,
                    NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(2),
                    TreasurySovereigns = 4300,
                    MaxMembers = OnlineChatAndClanRules.MaxMembersForLevel(2),
                    MemberCount = 7,
                    OnlineCount = 2
                });
            }

            if (_messages[OnlineChatChannel.Chat].Count == 0)
            {
                AppendUniqueMessage(OnlineChatChannel.Chat, new OnlineChatMessage
                {
                    Id = ++_localNextMsgId,
                    Channel = OnlineChatChannel.Chat,
                    SenderName = "SISTEMA",
                    Message = "Canal Global conectado. Use /chat, /trade ou /clan para alternar rapidamente.",
                    IsSystem = true,
                    CreatedAtUtc = DateTime.UtcNow.ToString("o")
                });
            }
            if (_messages[OnlineChatChannel.Trade].Count == 0)
            {
                AppendUniqueMessage(OnlineChatChannel.Trade, new OnlineChatMessage
                {
                    Id = ++_localNextMsgId,
                    Channel = OnlineChatChannel.Trade,
                    SenderName = "SISTEMA",
                    Message = "Canal de Comércio ativo! Clique em [LINKAR ITEM] para anunciar equipamentos da mochila.",
                    IsSystem = true,
                    CreatedAtUtc = DateTime.UtcNow.ToString("o")
                });
            }
        }

        private void SaveLocalFallback()
        {
            if (!Application.isPlaying) return;
            try
            {
                var snap = new LocalSocialSnapshot
                {
                    ClanState = _clanState,
                    Directory = new List<ClanSummary>(_browsedClans),
                    ChatMessages = new List<OnlineChatMessage>(_messages[OnlineChatChannel.Chat]),
                    TradeMessages = new List<OnlineChatMessage>(_messages[OnlineChatChannel.Trade]),
                    ClanMessages = new List<OnlineChatMessage>(_messages[OnlineChatChannel.Clan]),
                    NextMsgId = _localNextMsgId
                };
                PlayerPrefs.SetString(LocalStatePrefsKey, JsonUtility.ToJson(snap));
            }
            catch { /* ignore */ }
        }

        private List<ClanSummary> FilterLocalDirectory(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return new List<ClanSummary>(_browsedClans);
            string q = query.Trim();
            var list = new List<ClanSummary>();
            for (int i = 0; i < _browsedClans.Count; i++)
            {
                var c = _browsedClans[i];
                if (c.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || c.Tag.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                    list.Add(c);
            }
            return list;
        }

        private void SendChatLocalFallback(OnlineChatChannel channel, string text, string tradeItemId, string tradeItemName, int tradePrice, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (channel == OnlineChatChannel.Clan && !_clanState.InClan)
            {
                string err = "Entre ou funde um Clã primeiro para usar o canal CLAN.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }
            var msg = new OnlineChatMessage
            {
                Id = ++_localNextMsgId,
                Channel = channel,
                ClanId = _clanState.InClan && _clanState.Clan != null ? _clanState.Clan.ClanId : "",
                SenderAccountId = CurrentAccountId,
                SenderName = ResolveHeroName(),
                SenderClanTag = _clanState.InClan && _clanState.Clan != null ? _clanState.Clan.Tag : "",
                SenderClanRole = _clanState.InClan ? _clanState.MyRole : ClanRole.Member,
                SenderLevel = ResolveHeroLevel(),
                Message = text,
                TradeItemId = channel == OnlineChatChannel.Trade ? (tradeItemId ?? "") : "",
                TradeItemName = channel == OnlineChatChannel.Trade ? (tradeItemName ?? "") : "",
                TradePrice = channel == OnlineChatChannel.Trade ? Math.Max(0, tradePrice) : 0,
                IsSystem = false,
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            };
            AppendUniqueMessage(channel, msg);
            SaveLocalFallback();
            OnChatMessagesUpdated?.Invoke(channel);
            done?.Invoke(true, "");
        }

        private void CreateClanLocalFallback(string name, string tag, string emblemId, string accentHex, string desc, ClanRecruitmentMode mode, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (_clanState.InClan) { done?.Invoke(false, "Você já está em um Clã."); return; }
            for (int i = 0; i < _browsedClans.Count; i++)
            {
                if (string.Equals(_browsedClans[i].Tag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    OnStatusToast?.Invoke("Esta TAG já está em uso.", true);
                    done?.Invoke(false, "TAG já está em uso.");
                    return;
                }
            }
            if (_session?.Inventory != null)
                _session.Inventory.Gold = Math.Max(0, _session.Inventory.Gold - OnlineChatAndClanRules.ClanCreationCostSovereigns);

            var clan = new ClanSummary
            {
                ClanId = "local_clan_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = name,
                Tag = tag,
                EmblemId = string.IsNullOrEmpty(emblemId) ? OnlineChatAndClanRules.DefaultEmblemId : emblemId,
                AccentHex = string.IsNullOrEmpty(accentHex) ? "#38E8FF" : accentHex,
                Description = desc,
                Motd = $"Bem-vindos ao clã [{tag}] {name}!",
                RecruitmentMode = mode,
                Level = 1,
                Xp = 0,
                NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(1),
                TreasurySovereigns = 0,
                MaxMembers = OnlineChatAndClanRules.MaxMembersForLevel(1),
                MemberCount = 1,
                OnlineCount = 1,
                LeaderAccountId = CurrentAccountId,
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            };
            _browsedClans.Insert(0, clan);
            _clanState = new ClanDetailState
            {
                InClan = true,
                MyRole = ClanRole.Leader,
                Clan = clan,
                GlobalOnlineCount = OnlinePlayerCount
            };
            _clanState.Members.Add(new ClanMemberInfo
            {
                AccountId = CurrentAccountId,
                Username = ResolveHeroName(),
                HeroName = ResolveHeroName(),
                Role = ClanRole.Leader,
                HeroLevel = ResolveHeroLevel(),
                PowerScore = ResolveHeroPowerScore(),
                IsOnline = true,
                LocationLabel = ResolveLocationLabel(),
                JoinedAtUtc = DateTime.UtcNow.ToString("o")
            });
            _messages[OnlineChatChannel.Clan].Clear();
            AppendUniqueMessage(OnlineChatChannel.Clan, new OnlineChatMessage
            {
                Id = ++_localNextMsgId,
                Channel = OnlineChatChannel.Clan,
                ClanId = clan.ClanId,
                SenderName = "SISTEMA",
                Message = $"Clã [{tag}] {name} fundado por {ResolveHeroName()}!",
                IsSystem = true,
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            });
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnClanDirectoryUpdated?.Invoke(_browsedClans);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
            OnStatusToast?.Invoke($"Clã [{tag}] {name} fundado!", false);
            done?.Invoke(true, "");
        }

        private void JoinClanLocalFallback(string clanId, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (_clanState.InClan) { done?.Invoke(false, "Saia do Clã atual primeiro."); return; }
            var found = _browsedClans.Find(c => c.ClanId == clanId);
            if (found == null) { done?.Invoke(false, "Clã não encontrado."); return; }
            found.MemberCount++;
            found.OnlineCount++;
            _clanState = new ClanDetailState
            {
                InClan = true,
                MyRole = ClanRole.Member,
                Clan = found,
                GlobalOnlineCount = OnlinePlayerCount
            };
            _clanState.Members.Add(new ClanMemberInfo
            {
                AccountId = "npc_leader_" + found.Tag,
                Username = "Comandante_" + found.Tag,
                HeroName = "Comandante " + found.Tag,
                Role = ClanRole.Leader,
                HeroLevel = 42,
                PowerScore = 3200,
                ContributionXp = 5400,
                DonatedSovereigns = 4500,
                IsOnline = true,
                LocationLabel = "Nave-Mãe · Ponte"
            });
            _clanState.Members.Add(new ClanMemberInfo
            {
                AccountId = CurrentAccountId,
                Username = ResolveHeroName(),
                HeroName = ResolveHeroName(),
                Role = ClanRole.Member,
                HeroLevel = ResolveHeroLevel(),
                PowerScore = ResolveHeroPowerScore(),
                IsOnline = true,
                LocationLabel = ResolveLocationLabel(),
                JoinedAtUtc = DateTime.UtcNow.ToString("o")
            });
            _messages[OnlineChatChannel.Clan].Clear();
            AppendUniqueMessage(OnlineChatChannel.Clan, new OnlineChatMessage
            {
                Id = ++_localNextMsgId,
                Channel = OnlineChatChannel.Clan,
                ClanId = found.ClanId,
                SenderName = "SISTEMA",
                Message = $"{ResolveHeroName()} entrou no Clã [{found.Tag}] {found.Name}!",
                IsSystem = true,
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            });
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
            OnStatusToast?.Invoke($"Bem-vindo ao Clã [{found.Tag}] {found.Name}!", false);
            done?.Invoke(true, "");
        }

        private void LeaveOrDisbandLocalFallback(bool disband, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (_clanState.InClan && _clanState.Clan != null && disband)
                _browsedClans.RemoveAll(c => c.ClanId == _clanState.Clan.ClanId);
            _clanState = new ClanDetailState { InClan = false, GlobalOnlineCount = OnlinePlayerCount };
            _messages[OnlineChatChannel.Clan].Clear();
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnClanDirectoryUpdated?.Invoke(_browsedClans);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
            OnStatusToast?.Invoke(disband ? "Clã dissolvido." : "Você saiu do Clã.", false);
            done?.Invoke(true, "");
        }

        private void DonateLocalFallback(int amount, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (!_clanState.InClan || _clanState.Clan == null) { done?.Invoke(false, "Você não está em um Clã."); return; }
            if (_session?.Inventory != null)
                _session.Inventory.Gold = Math.Max(0, _session.Inventory.Gold - amount);

            int prevLv = _clanState.Clan.Level;
            _clanState.Clan.TreasurySovereigns += amount;
            _clanState.Clan.Xp += amount;
            _clanState.Clan.Level = OnlineChatAndClanRules.ComputeClanLevelFromXp(_clanState.Clan.Xp);
            _clanState.Clan.NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(_clanState.Clan.Level);
            _clanState.Clan.MaxMembers = OnlineChatAndClanRules.MaxMembersForLevel(_clanState.Clan.Level);

            var self = _clanState.Members.Find(m => m.AccountId == CurrentAccountId);
            if (self != null)
            {
                self.DonatedSovereigns += amount;
                self.ContributionXp += amount;
            }
            bool leveledUp = _clanState.Clan.Level > prevLv;
            AppendUniqueMessage(OnlineChatChannel.Clan, new OnlineChatMessage
            {
                Id = ++_localNextMsgId,
                Channel = OnlineChatChannel.Clan,
                ClanId = _clanState.Clan.ClanId,
                SenderName = "SISTEMA",
                Message = leveledUp
                    ? $"★ CLÃ SUBIU PARA O NÍVEL {_clanState.Clan.Level}! ({ResolveHeroName()} doou {amount} Soberanos)"
                    : $"{ResolveHeroName()} doou {amount} Soberanos ao Cofre do Clã (+{amount} XP).",
                IsSystem = true,
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            });
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
            OnStatusToast?.Invoke(leveledUp ? $"★ Clã subiu para Nível {_clanState.Clan.Level}!" : $"Doação de {amount} Soberanos registrada!", false);
            done?.Invoke(true, "");
        }

        private void AppendUniqueMessage(OnlineChatChannel channel, OnlineChatMessage msg)
        {
            var list = _messages[channel];
            for (int i = list.Count - 1; i >= Math.Max(0, list.Count - 15); i--)
                if (list[i].Id == msg.Id) return;
            list.Add(msg);
            if (msg.Id > _lastIds[channel]) _lastIds[channel] = msg.Id;
            TrimMessageBuffer(list);
        }

        private static void TrimMessageBuffer(List<OnlineChatMessage> list)
        {
            if (list.Count > MaxCachedMessagesPerChannel)
                list.RemoveRange(0, list.Count - MaxCachedMessagesPerChannel);
        }
    }
}
