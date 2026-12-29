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
        /// <summary>Chave legada global descontinuada — NUNCA lida nem herdada por contas novas ou existentes.</summary>
        private const string LegacyGlobalStatePrefsKey = "PD_OnlineSocial_LocalFallback_v1";
        /// <summary>Prefixo oficial particionado por identidade única de conta no PlayerPrefs.</summary>
        public const string ScopedLocalStatePrefsPrefix = "PD_OnlineSocial_AccountState_v2_";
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
                        ResolveGlobalActiveAccountIdentity);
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
        private readonly List<ClanSummary> _clanLeaderboard = new List<ClanSummary>(32);
        private readonly List<ClanWarInfo> _clanWars = new List<ClanWarInfo>(16);
        private readonly List<ClanActivityEntry> _clanActivity = new List<ClanActivityEntry>(40);
        private FactionConflictOverview _factionOverview = FactionConflictRules.CreateDefaultLocalOverview();
        private ClanDetailState _clanState = new ClanDetailState();
        private OnlineChatChannel _activeChannel = OnlineChatChannel.Chat;
        private GameSession _session;
        private bool _pollInFlight;
        private bool _localSeeded;
        private long _localNextMsgId = 100;
        private long _localNextWarId = 1;
        private long _localNextActivityId = 1;

        // Isolamento estrito de estado em memória + PlayerPrefs por identidade única de conta
        private string _activeAccountContextKey = "";
        private string _lastObservedAmbientAccountKey = "";
        private bool _accountContextInitialized;
        private bool _explicitAccountOverride;

        [Serializable]
        private sealed class LocalSocialSnapshot
        {
            public string AccountKey = "";
            public ClanDetailState ClanState;
            public List<ClanSummary> Directory = new List<ClanSummary>();
            public List<OnlineChatMessage> ChatMessages = new List<OnlineChatMessage>();
            public List<OnlineChatMessage> TradeMessages = new List<OnlineChatMessage>();
            public List<OnlineChatMessage> ClanMessages = new List<OnlineChatMessage>();
            public FactionConflictOverview FactionOverview;
            public List<ClanWarInfo> ClanWars = new List<ClanWarInfo>();
            public List<ClanActivityEntry> ClanActivity = new List<ClanActivityEntry>();
            public long NextMsgId = 100;
            public long NextWarId = 1;
            public long NextActivityId = 1;
        }

        public OnlineSocialService(
            OnlineSocialApiClient api,
            Func<string> tokenProvider,
            Func<string> accountIdProvider,
            bool blockingForTests = false)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _tokenProvider = tokenProvider ?? (() => null);
            _accountIdProvider = accountIdProvider ?? ResolveGlobalActiveAccountIdentity;
            _blockingForTests = blockingForTests;
            _lastObservedAmbientAccountKey = ResolveAmbientAccountKey();
            _activeAccountContextKey = _lastObservedAmbientAccountKey;
            _accountContextInitialized = true;
        }

        public bool IsOnlineConnected { get; private set; }
        public int OnlinePlayerCount { get; private set; } = 1;
        public OnlineChatChannel ActiveChannel => _activeChannel;
        public ClanDetailState CurrentClanState => _clanState;
        /// <summary>Clã ativo da conta autenticada atual, ou <c>null</c> se não pertencer a nenhum Clã.</summary>
        public ClanSummary CurrentClan => (_clanState != null && _clanState.InClan) ? _clanState.Clan : null;
        public IReadOnlyList<ClanSummary> BrowsedClans => _browsedClans;
        public IReadOnlyList<ClanSummary> ClanLeaderboard => _clanLeaderboard;
        public IReadOnlyList<ClanWarInfo> ClanWars => _clanWars;
        public IReadOnlyList<ClanActivityEntry> ClanActivityLog => _clanActivity;
        public FactionConflictOverview CurrentFactionOverview => _factionOverview;
        public string ActiveAccountContextKey => ResolveEffectiveAccountKey();
        public string ActiveScopedPrefsKey => BuildScopedLocalStatePrefsKey(ResolveEffectiveAccountKey());
        public string CurrentAccountId
        {
            get
            {
                string key = ResolveEffectiveAccountKey();
                return string.IsNullOrEmpty(key) ? "guest_unauthenticated" : key;
            }
        }

        /// <summary>Habilita persistência real em <c>PlayerPrefs</c> também em testes EditMode (em runtime é sempre ativa).</summary>
        public bool PersistLocalStateInEditModeForTests { get; set; }
        private bool ShouldUsePlayerPrefs => Application.isPlaying || PersistLocalStateInEditModeForTests;

        public event Action<OnlineChatChannel> OnChatMessagesUpdated;
        public event Action<ClanDetailState> OnClanStateUpdated;
        public event Action<IReadOnlyList<ClanSummary>> OnClanDirectoryUpdated;
        public event Action<FactionConflictOverview> OnFactionConflictUpdated;
        public event Action<IReadOnlyList<ClanWarInfo>> OnClanWarsUpdated;
        public event Action<IReadOnlyList<ClanSummary>> OnClanLeaderboardUpdated;
        public event Action<IReadOnlyList<ClanActivityEntry>> OnClanActivityUpdated;
        public event Action<string, bool> OnStatusToast;

        /// <summary>Normaliza o identificador da conta para uso determinístico como escopo de isolamento.</summary>
        public static string NormalizeAccountContextKey(string rawAccountKey)
        {
            if (string.IsNullOrWhiteSpace(rawAccountKey)) return "";
            string trimmed = rawAccountKey.Trim().ToLowerInvariant();
            if (trimmed == "local_player" || trimmed == "default" || trimmed == "default_acc" || trimmed == "guest")
                return "";
            return trimmed;
        }

        /// <summary>Constrói a chave de <c>PlayerPrefs</c> 100% escopada à conta (com hash FNV-1a anticolisão).</summary>
        public static string BuildScopedLocalStatePrefsKey(string rawAccountKey)
        {
            string norm = NormalizeAccountContextKey(rawAccountKey);
            if (string.IsNullOrEmpty(norm)) return "";

            var slug = new System.Text.StringBuilder(Math.Min(32, norm.Length));
            for (int i = 0; i < norm.Length && slug.Length < 32; i++)
            {
                char c = norm[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                    slug.Append(c);
                else
                    slug.Append('_');
            }
            string cleanSlug = slug.ToString().Trim('_');
            if (string.IsNullOrEmpty(cleanSlug)) cleanSlug = "acc";

            uint hash = 2166136261u;
            for (int i = 0; i < norm.Length; i++)
            {
                hash ^= norm[i];
                hash *= 16777619u;
            }
            return $"{ScopedLocalStatePrefsPrefix}{cleanSlug}_{hash:x8}";
        }

        /// <summary>Remove do <c>PlayerPrefs</c> o estado local persistido apenas da conta especificada.</summary>
        public static void ClearLocalStateForAccount(string accountKey)
        {
            string key = BuildScopedLocalStatePrefsKey(accountKey);
            if (!string.IsNullOrEmpty(key))
                PlayerPrefs.DeleteKey(key);
        }

        /// <summary>Resolve a identidade da conta logada a partir do backend VPS ou do banco local autenticado.</summary>
        public static string ResolveGlobalActiveAccountIdentity()
        {
            if (VpsAccountBackend.ActiveBackend != null && !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId))
                return VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId.Trim();

            var localAcc = LocalAccountDatabaseService.ActiveLoggedInAccount;
            if (localAcc != null)
            {
                if (!string.IsNullOrWhiteSpace(localAcc.RemoteAccountId)) return localAcc.RemoteAccountId.Trim();
                if (!string.IsNullOrWhiteSpace(localAcc.AccountId)) return localAcc.AccountId.Trim();
                if (!string.IsNullOrWhiteSpace(localAcc.Email)) return localAcc.Email.Trim().ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(localAcc.NormalizedUsername)) return localAcc.NormalizedUsername.Trim();
                if (!string.IsNullOrWhiteSpace(localAcc.Username)) return localAcc.Username.Trim().ToLowerInvariant();
            }
            return "";
        }

        private string ResolveAmbientAccountKey()
        {
            string fromProvider = _accountIdProvider != null ? _accountIdProvider() : "";
            string norm = NormalizeAccountContextKey(fromProvider);
            if (!string.IsNullOrEmpty(norm)) return norm;

            string fromGlobal = NormalizeAccountContextKey(ResolveGlobalActiveAccountIdentity());
            if (!string.IsNullOrEmpty(fromGlobal)) return fromGlobal;

            if (_session != null && !string.IsNullOrWhiteSpace(_session.ActiveAccountId))
            {
                string fromSession = NormalizeAccountContextKey(_session.ActiveAccountId);
                if (!string.IsNullOrEmpty(fromSession)) return fromSession;
            }

            return "";
        }

        private string ResolveEffectiveAccountKey()
        {
            if (_explicitAccountOverride)
                return _activeAccountContextKey ?? "";
            string ambient = ResolveAmbientAccountKey();
            return !string.IsNullOrEmpty(ambient) ? ambient : (_activeAccountContextKey ?? "");
        }

        /// <summary>
        /// Verifica automaticamente se a conta autenticada mudou (login, cadastro, troca de conta ou logout).
        /// Quando detecta mudança, reseta memória/caches e carrega exclusivamente o escopo da nova conta.
        /// Retorna <c>true</c> se houve troca de contexto de conta.
        /// </summary>
        public bool EnsureAccountContextCurrent()
        {
            string ambient = ResolveAmbientAccountKey();
            if (!_accountContextInitialized)
            {
                _accountContextInitialized = true;
                _lastObservedAmbientAccountKey = ambient;
                _activeAccountContextKey = ambient;
                return false;
            }

            if (_explicitAccountOverride)
            {
                // Se a sessão ambiente realmente mudou para outra conta após um override explícito, acompanha a nova conta.
                if (!string.Equals(ambient, _lastObservedAmbientAccountKey, StringComparison.Ordinal))
                {
                    _explicitAccountOverride = false;
                    _lastObservedAmbientAccountKey = ambient;
                    if (!string.Equals(ambient, _activeAccountContextKey, StringComparison.Ordinal))
                    {
                        ResetOrSwitchAccountContextInternal(ambient, explicitOverride: false);
                        return true;
                    }
                }
                return false;
            }

            _lastObservedAmbientAccountKey = ambient;
            if (!string.Equals(ambient, _activeAccountContextKey, StringComparison.Ordinal))
            {
                ResetOrSwitchAccountContextInternal(ambient, explicitOverride: false);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Limpa completamente o estado em memória, caches de chat, diretório e clã ativo e troca o escopo
        /// para <paramref name="accountKey"/> (passe <c>null</c> ou vazio em logout), disparando eventos imediatos para a UI.
        /// Nunca herda nem migra a chave global legada para novas contas.
        /// </summary>
        public void ResetOrSwitchAccountContext(string accountKey)
        {
            string norm = NormalizeAccountContextKey(accountKey);
            _lastObservedAmbientAccountKey = ResolveAmbientAccountKey();
            ResetOrSwitchAccountContextInternal(norm, explicitOverride: true);
        }

        private void ResetOrSwitchAccountContextInternal(string normalizedAccountKey, bool explicitOverride)
        {
            if (_inContextSwitch) return;
            _inContextSwitch = true;
            try
            {
                _explicitAccountOverride = explicitOverride;
                _accountContextInitialized = true;
                _activeAccountContextKey = normalizedAccountKey ?? "";

                // Zera 100% do estado em memória para impedir qualquer vazamento entre contas
                _pollInFlight = false;
                _localSeeded = false;
                IsOnlineConnected = false;
                OnlinePlayerCount = 1;
                _clanState = new ClanDetailState { InClan = false, GlobalOnlineCount = 1 };
                _messages[OnlineChatChannel.Chat].Clear();
                _messages[OnlineChatChannel.Trade].Clear();
                _messages[OnlineChatChannel.Clan].Clear();
                _lastIds[OnlineChatChannel.Chat] = 0L;
                _lastIds[OnlineChatChannel.Trade] = 0L;
                _lastIds[OnlineChatChannel.Clan] = 0L;
                _unread[OnlineChatChannel.Chat] = 0;
                _unread[OnlineChatChannel.Trade] = 0;
                _unread[OnlineChatChannel.Clan] = 0;
                _browsedClans.Clear();
                _clanLeaderboard.Clear();
                _clanWars.Clear();
                _clanActivity.Clear();
                _factionOverview = FactionConflictRules.CreateDefaultLocalOverview();
                _localNextMsgId = 100;
                _localNextWarId = 1;
                _localNextActivityId = 1;

                // Se há conta válida em modo local/offline, carrega SOMENTE o snapshot escopado dela (ou inicia limpo se for conta nova)
                if (!string.IsNullOrEmpty(_activeAccountContextKey) && !HasLiveOnlineToken)
                    EnsureLocalFallbackInitialized();
            }
            finally
            {
                _inContextSwitch = false;
            }

            // Notifica toda a UI imediatamente (Chat Global, Aba CLÃ, Modal de Clã)
            OnClanStateUpdated?.Invoke(_clanState);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Chat);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Trade);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
            OnClanDirectoryUpdated?.Invoke(_browsedClans);
            OnFactionConflictUpdated?.Invoke(_factionOverview);
            OnClanWarsUpdated?.Invoke(_clanWars);
            OnClanLeaderboardUpdated?.Invoke(_clanLeaderboard);
            OnClanActivityUpdated?.Invoke(_clanActivity);
        }

        public void BindSession(GameSession session)
        {
            _session = session;
            EnsureAccountContextCurrent();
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

        private bool _inContextSwitch;

        private string ResolveToken()
        {
            if (!_inContextSwitch)
                EnsureAccountContextCurrent();
            return _tokenProvider != null ? _tokenProvider() : null;
        }

        private bool HasLiveOnlineToken => !string.IsNullOrEmpty(_tokenProvider != null ? _tokenProvider() : null);

        /// <summary>
        /// Determina se a resposta HTTP deve acionar fallback local seguro:
        /// - Status 0 (offline/timeout) ou 5xx (servidor indisponível);
        /// - Status 404 genérico sem código de domínio (ex.: VPS ainda sem as rotas sociais/facções publicadas
        ///   respondendo "Rota não encontrada" ou 404 HTML do nginx).
        /// Erros reais de domínio (ex.: <c>clan_not_found</c>, <c>sector_not_found</c>) continuam exibindo feedback real.
        /// </summary>
        private static bool ShouldFallbackSocialRoute(int status, string code)
        {
            if (status == 0 || status >= 500) return true;
            if (status == 404 && (string.IsNullOrEmpty(code) || string.Equals(code, "not_found", StringComparison.OrdinalIgnoreCase)))
                return true;
            return false;
        }

        private static bool IsLocalPlaceholderClanId(string clanId) =>
            !string.IsNullOrEmpty(clanId) && clanId.StartsWith("local_clan_", StringComparison.OrdinalIgnoreCase);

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

                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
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

                    if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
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
        // SISTEMA DE CLÃS (ONLINE + FALLBACK LOCAL RESILIENTE A 404/OFFLINE)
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
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                }
                OnClanStateUpdated?.Invoke(_clanState);
                done?.Invoke(_clanState);
            });
        }

        public void SearchClans(string query = "", Action<IReadOnlyList<ClanSummary>> done = null, string factionId = "")
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                var filtered = FilterLocalDirectory(query, factionId);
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
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                    var filtered = FilterLocalDirectory(query, factionId);
                    OnClanDirectoryUpdated?.Invoke(filtered);
                    done?.Invoke(filtered);
                    return;
                }
                done?.Invoke(_browsedClans);
            }, factionId);
        }

        public void CreateClan(
            string name,
            string tag,
            string emblemId,
            string accentHex,
            string description,
            ClanRecruitmentMode recruitmentMode,
            Action<bool, string> done = null,
            string factionId = FactionConflictRules.DefaultFactionId)
        {
            string nameErr = OnlineChatAndClanRules.ValidateClanName(name);
            if (nameErr != null) { OnStatusToast?.Invoke(nameErr, true); done?.Invoke(false, nameErr); return; }
            string tagErr = OnlineChatAndClanRules.ValidateClanTag(tag);
            if (tagErr != null) { OnStatusToast?.Invoke(tagErr, true); done?.Invoke(false, tagErr); return; }

            if (_session?.Inventory != null && _session.Inventory.Gold < OnlineChatAndClanRules.ClanCreationCostSovereigns)
            {
                string err = $"São necessários {OnlineChatAndClanRules.ClanCreationCostSovereigns} SOB para fundar um Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }

            string cleanName = OnlineChatAndClanRules.SanitizeText(name, OnlineChatAndClanRules.MaxClanNameLength);
            string cleanTag = OnlineChatAndClanRules.SanitizeText(tag, OnlineChatAndClanRules.MaxClanTagLength).ToUpperInvariant();
            string cleanDesc = OnlineChatAndClanRules.SanitizeText(description, OnlineChatAndClanRules.MaxDescriptionLength);
            string normFaction = FactionConflictRules.NormalizeFactionId(factionId);

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                CreateClanLocalFallback(cleanName, cleanTag, emblemId, accentHex, cleanDesc, recruitmentMode, normFaction, done);
                return;
            }

            _api.CreateClan(
                token, cleanName, cleanTag, emblemId, accentHex, cleanDesc, recruitmentMode,
                ResolveHeroName(), ResolveHeroLevel(), ResolveHeroPowerScore(), _blockingForTests, res =>
                {
                    if (res.Ok && res.Body != null && res.Body.ok)
                    {
                        IsOnlineConnected = true;
                        bool goldDeducted = false;
                        string goldWarning = null;
                        if (_session?.Inventory != null)
                        {
                            int cost = OnlineChatAndClanRules.ClanCreationCostSovereigns;
                            if (_session.Inventory.Gold < cost)
                            {
                                goldWarning = $"Aviso: saldo local insuficiente ({_session.Inventory.Gold} < {cost} SOB) após resposta do servidor — saldo local não foi zerado.";
                                Debug.LogWarning($"[OnlineSocialService] {goldWarning}");
                            }
                            else
                            {
                                _session.Inventory.Gold -= cost;
                                goldDeducted = true;
                            }
                        }
                        _clanState = res.Body.ToModel();
                        _lastIds[OnlineChatChannel.Clan] = 0L;
                        _messages[OnlineChatChannel.Clan].Clear();
                        OnClanStateUpdated?.Invoke(_clanState);
                        if (goldDeducted)
                            _session.NotifyStateChanged();
                        PollChannel(OnlineChatChannel.Clan);
                        if (goldWarning != null)
                        {
                            OnStatusToast?.Invoke(goldWarning, true);
                            done?.Invoke(false, goldWarning);
                            return;
                        }
                        OnStatusToast?.Invoke($"Clã [{cleanTag}] {cleanName} fundado com sucesso!", false);
                        done?.Invoke(true, "");
                        return;
                    }
                    if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                    {
                        IsOnlineConnected = false;
                        CreateClanLocalFallback(cleanName, cleanTag, emblemId, accentHex, cleanDesc, recruitmentMode, normFaction, done);
                        return;
                    }
                    string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível criar o Clã.";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                }, normFaction);
        }

        public void JoinClan(string clanId, string note = "", Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token) || (IsLocalPlaceholderClanId(clanId) && !IsOnlineConnected))
            {
                JoinClanLocalFallback(clanId, done);
                return;
            }

            if (IsLocalPlaceholderClanId(clanId) && IsOnlineConnected)
            {
                SearchClans("");
                const string refreshMsg = "Lista de Clãs online atualizada. Selecione um Clã da rede para entrar.";
                OnStatusToast?.Invoke(refreshMsg, false);
                done?.Invoke(false, refreshMsg);
                return;
            }

            _api.JoinClan(token, clanId, ResolveHeroName(), ResolveHeroLevel(), ResolveHeroPowerScore(), note, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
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
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    JoinClanLocalFallback(clanId, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível entrar no Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void LeaveClan(Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token) || (_clanState.Clan != null && IsLocalPlaceholderClanId(_clanState.Clan.ClanId) && !IsOnlineConnected))
            {
                LeaveOrDisbandLocalFallback(disband: false, done);
                return;
            }

            _api.LeaveClan(token, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    _clanState = new ClanDetailState { InClan = false, GlobalOnlineCount = OnlinePlayerCount };
                    _messages[OnlineChatChannel.Clan].Clear();
                    _lastIds[OnlineChatChannel.Clan] = 0L;
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
                    OnStatusToast?.Invoke("Você saiu do Clã.", false);
                    done?.Invoke(true, "");
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    LeaveOrDisbandLocalFallback(disband: false, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Erro ao sair do Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void DisbandClan(Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token) || (_clanState.Clan != null && IsLocalPlaceholderClanId(_clanState.Clan.ClanId) && !IsOnlineConnected))
            {
                LeaveOrDisbandLocalFallback(disband: true, done);
                return;
            }

            _api.DisbandClan(token, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    _clanState = new ClanDetailState { InClan = false, GlobalOnlineCount = OnlinePlayerCount };
                    _messages[OnlineChatChannel.Clan].Clear();
                    _lastIds[OnlineChatChannel.Clan] = 0L;
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
                    OnStatusToast?.Invoke("Clã dissolvido.", false);
                    done?.Invoke(true, "");
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    LeaveOrDisbandLocalFallback(disband: true, done);
                    return;
                }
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
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    string msg = $"Convite local registrado para {clean} (modo local ativo).";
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
                SetMemberRoleLocalFallback(targetAccountId, role, done);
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
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    SetMemberRoleLocalFallback(targetAccountId, role, done);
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
                KickMemberLocalFallback(targetAccountId, done);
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
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    KickMemberLocalFallback(targetAccountId, done);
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
                UpdateSettingsLocalFallback(cleanDesc, cleanMotd, mode, emblemId, accentHex, done);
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
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    UpdateSettingsLocalFallback(cleanDesc, cleanMotd, mode, emblemId, accentHex, done);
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
                string err = $"Doe entre {OnlineChatAndClanRules.MinDonationSovereigns} e {OnlineChatAndClanRules.MaxDonationSovereigns} SOB.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }
            if (_session?.Inventory != null && _session.Inventory.Gold < amount)
            {
                string err = $"SOB insuficientes (você tem {_session.Inventory.Gold}).";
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
                    IsOnlineConnected = true;
                    bool goldDeducted = false;
                    string goldWarning = null;
                    if (_session?.Inventory != null)
                    {
                        if (_session.Inventory.Gold < amount)
                        {
                            goldWarning = $"Aviso: saldo local insuficiente ({_session.Inventory.Gold} < {amount} SOB) após resposta do servidor — saldo local não foi zerado.";
                            Debug.LogWarning($"[OnlineSocialService] {goldWarning}");
                        }
                        else
                        {
                            _session.Inventory.Gold -= amount;
                            goldDeducted = true;
                        }
                    }
                    _clanState = res.Body.ToModel();
                    OnClanStateUpdated?.Invoke(_clanState);
                    if (goldDeducted)
                        _session.NotifyStateChanged();
                    PollChannel(OnlineChatChannel.Clan);
                    if (goldWarning != null)
                    {
                        OnStatusToast?.Invoke(goldWarning, true);
                        done?.Invoke(false, goldWarning);
                        return;
                    }
                    string msg = res.Body.leveledUp
                        ? $"★ Clã subiu para Nível {res.Body.newLevel}! (+{amount} XP)"
                        : $"Doação de {amount} SOB concluída (+{amount} XP do Clã)!";
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    DonateLocalFallback(amount, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível concluir a doação.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        // =========================================================================
        // CONFLITO DE FACÇÕES, ALINHAMENTO DE CLÃ, GUERRAS & RANKINGS
        // =========================================================================
        public void SetClanFaction(string factionId, Action<bool, string> done = null)
        {
            string norm = FactionConflictRules.NormalizeFactionId(factionId, "");
            if (string.IsNullOrEmpty(norm))
            {
                const string err = "Facção inválida.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                SetClanFactionLocalFallback(norm, done);
                return;
            }

            _api.SetClanFaction(token, norm, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    if (_clanState.Clan != null) _clanState.Clan.FactionId = norm;
                    if (_factionOverview?.PlayerProfile != null)
                    {
                        _factionOverview.PlayerProfile.ClanFactionId = norm;
                        _factionOverview.PlayerProfile.HasClanSynergy = _factionOverview.PlayerProfile.HasPledged && _factionOverview.PlayerProfile.FactionId == norm;
                    }
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnFactionConflictUpdated?.Invoke(_factionOverview);
                    string msg = !string.IsNullOrEmpty(res.Body.message) ? res.Body.message : $"Facção do Clã atualizada para {FactionConflictRules.GetFactionDisplayName(norm)}!";
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    SetClanFactionLocalFallback(norm, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível alterar a Facção do Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void RefreshFactionConflict(Action<FactionConflictOverview> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                OnFactionConflictUpdated?.Invoke(_factionOverview);
                done?.Invoke(_factionOverview);
                return;
            }

            _api.GetFactionOverview(token, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    _factionOverview = res.Body.ToModel();
                    OnFactionConflictUpdated?.Invoke(_factionOverview);
                    done?.Invoke(_factionOverview);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                }
                OnFactionConflictUpdated?.Invoke(_factionOverview);
                done?.Invoke(_factionOverview);
            });
        }

        public void PledgeFaction(string factionId, Action<bool, string> done = null)
        {
            string norm = FactionConflictRules.NormalizeFactionId(factionId, "");
            if (string.IsNullOrEmpty(norm))
            {
                const string err = "Escolha uma das 5 Facções Galácticas.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                PledgeFactionLocalFallback(norm, done);
                return;
            }

            _api.PledgeFaction(token, norm, ResolveHeroName(), _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    _factionOverview = res.Body.ToModel();
                    OnFactionConflictUpdated?.Invoke(_factionOverview);
                    string msg = !string.IsNullOrEmpty(res.Body.message) ? res.Body.message : $"Lealdade jurada à {FactionConflictRules.GetFactionDisplayName(norm)}!";
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    PledgeFactionLocalFallback(norm, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível jurar lealdade à Facção.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void ContributeToSector(string sectorId, FactionContributionActionType actionType, int sovereignsAmount = 0, Action<bool, string> done = null)
        {
            if (actionType == FactionContributionActionType.SupplyDrop)
            {
                if (sovereignsAmount < FactionConflictRules.MinSupplySovereigns || sovereignsAmount > FactionConflictRules.MaxSupplySovereigns)
                {
                    string err = $"Envio de suprimentos deve ser entre {FactionConflictRules.MinSupplySovereigns} e {FactionConflictRules.MaxSupplySovereigns} SOB.";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                    return;
                }
                if (_session?.Inventory != null && _session.Inventory.Gold < sovereignsAmount)
                {
                    string err = $"SOB insuficientes (você tem {_session.Inventory.Gold}).";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                    return;
                }
            }

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                ContributeToSectorLocalFallback(sectorId, actionType, sovereignsAmount, done);
                return;
            }

            string fallbackFac = _factionOverview?.PlayerProfile?.HasPledged == true
                ? _factionOverview.PlayerProfile.FactionId
                : (_clanState.InClan && _clanState.Clan != null ? _clanState.Clan.FactionId : "");

            _api.ContributeToSector(token, sectorId, actionType, sovereignsAmount, ResolveHeroName(), fallbackFac, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    bool goldDeducted = false;
                    string goldWarning = null;
                    if (actionType == FactionContributionActionType.SupplyDrop && _session?.Inventory != null)
                    {
                        if (_session.Inventory.Gold < sovereignsAmount)
                        {
                            goldWarning = $"Aviso: saldo local insuficiente ({_session.Inventory.Gold} < {sovereignsAmount} SOB) após resposta do servidor — saldo local não foi zerado.";
                            Debug.LogWarning($"[OnlineSocialService] {goldWarning}");
                        }
                        else
                        {
                            _session.Inventory.Gold -= sovereignsAmount;
                            goldDeducted = true;
                        }
                    }
                    _factionOverview = res.Body.ToModel();
                    OnFactionConflictUpdated?.Invoke(_factionOverview);
                    if (goldDeducted)
                        _session.NotifyStateChanged();
                    if (goldWarning != null)
                    {
                        OnStatusToast?.Invoke(goldWarning, true);
                        done?.Invoke(false, goldWarning);
                        return;
                    }
                    string msg = !string.IsNullOrEmpty(res.Body.message) ? res.Body.message : "Contribuição de guerra registrada!";
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    ContributeToSectorLocalFallback(sectorId, actionType, sovereignsAmount, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível registrar contribuição no setor.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        /// <summary>
        /// Integração direta com o gameplay: ao derrotar um chefe planetário, limpar uma frota orbital ou vencer PvP,
        /// reporta contribuição automática para o setor do planeta atual se o jogador já jurou facção ou pertence a um Clã.
        /// </summary>
        public void ReportGameplayWarContribution(FactionContributionActionType actionType, string planetId = "")
        {
            if (_factionOverview == null) EnsureLocalFallbackInitialized();
            bool hasFaction = (_factionOverview?.PlayerProfile?.HasPledged == true) || (_clanState.InClan && _clanState.Clan != null);
            if (!hasFaction) return;

            string targetSectorId = "sector_aether_citadel";
            if (!string.IsNullOrWhiteSpace(planetId) && _factionOverview?.Sectors != null)
            {
                for (int i = 0; i < _factionOverview.Sectors.Count; i++)
                {
                    if (string.Equals(_factionOverview.Sectors[i].PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    {
                        targetSectorId = _factionOverview.Sectors[i].SectorId;
                        break;
                    }
                }
            }
            ContributeToSector(targetSectorId, actionType, 0, null);
        }

        public void RefreshClanLeaderboard(string factionId = "", Action<IReadOnlyList<ClanSummary>> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                RebuildLocalLeaderboard(factionId);
                OnClanLeaderboardUpdated?.Invoke(_clanLeaderboard);
                done?.Invoke(_clanLeaderboard);
                return;
            }

            _api.GetClanLeaderboard(token, factionId, 30, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    _clanLeaderboard.Clear();
                    if (res.Body.clans != null)
                        for (int i = 0; i < res.Body.clans.Count; i++)
                            if (res.Body.clans[i] != null) _clanLeaderboard.Add(res.Body.clans[i].ToModel());
                    OnClanLeaderboardUpdated?.Invoke(_clanLeaderboard);
                    done?.Invoke(_clanLeaderboard);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                    RebuildLocalLeaderboard(factionId);
                    OnClanLeaderboardUpdated?.Invoke(_clanLeaderboard);
                    done?.Invoke(_clanLeaderboard);
                    return;
                }
                done?.Invoke(_clanLeaderboard);
            });
        }

        public void RefreshClanActivity(Action<IReadOnlyList<ClanActivityEntry>> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                OnClanActivityUpdated?.Invoke(_clanActivity);
                done?.Invoke(_clanActivity);
                return;
            }

            _api.GetClanActivity(token, 40, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    _clanActivity.Clear();
                    if (res.Body.activities != null)
                        for (int i = 0; i < res.Body.activities.Count; i++)
                            if (res.Body.activities[i] != null) _clanActivity.Add(res.Body.activities[i].ToModel());
                    OnClanActivityUpdated?.Invoke(_clanActivity);
                    done?.Invoke(_clanActivity);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                }
                OnClanActivityUpdated?.Invoke(_clanActivity);
                done?.Invoke(_clanActivity);
            });
        }

        public void RefreshClanWars(string scope = "mine", Action<IReadOnlyList<ClanWarInfo>> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                EnsureLocalFallbackInitialized();
                OnClanWarsUpdated?.Invoke(_clanWars);
                done?.Invoke(_clanWars);
                return;
            }

            _api.GetClanWars(token, scope, 30, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    _clanWars.Clear();
                    if (res.Body.wars != null)
                        for (int i = 0; i < res.Body.wars.Count; i++)
                            if (res.Body.wars[i] != null) _clanWars.Add(res.Body.wars[i].ToModel());
                    OnClanWarsUpdated?.Invoke(_clanWars);
                    done?.Invoke(_clanWars);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    EnsureLocalFallbackInitialized();
                    IsOnlineConnected = false;
                }
                OnClanWarsUpdated?.Invoke(_clanWars);
                done?.Invoke(_clanWars);
            });
        }

        public void DeclareClanWar(string defenderClanId, int wagerSovereigns = 0, int targetScore = 500, int durationHours = 24, Action<bool, string> done = null)
        {
            if (!_clanState.InClan || _clanState.Clan == null)
            {
                const string err = "Você precisa pertencer a um Clã para declarar guerra.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }
            if (!FactionConflictRules.CanDeclareOrRespondWar(_clanState.MyRole))
            {
                const string err = "Apenas Líderes e Oficiais podem declarar Guerra de Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }

            string token = ResolveToken();
            if (string.IsNullOrEmpty(token) || (IsLocalPlaceholderClanId(defenderClanId) && !IsOnlineConnected))
            {
                DeclareClanWarLocalFallback(defenderClanId, wagerSovereigns, targetScore, durationHours, done);
                return;
            }

            _api.DeclareClanWar(token, defenderClanId, wagerSovereigns, targetScore, durationHours, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    if (res.Body.war != null) _clanWars.Insert(0, res.Body.war.ToModel());
                    OnClanWarsUpdated?.Invoke(_clanWars);
                    string msg = !string.IsNullOrEmpty(res.Body.message) ? res.Body.message : "Desafio de Guerra enviado!";
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    DeclareClanWarLocalFallback(defenderClanId, wagerSovereigns, targetScore, durationHours, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Não foi possível declarar guerra.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void RespondClanWar(long warId, bool accept, Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                RespondClanWarLocalFallback(warId, accept, done);
                return;
            }

            _api.RespondClanWar(token, warId, accept, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    RefreshClanWars();
                    RefreshMyClan();
                    string msg = !string.IsNullOrEmpty(res.Body.message) ? res.Body.message : (accept ? "Guerra iniciada!" : "Desafio recusado.");
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    RespondClanWarLocalFallback(warId, accept, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Erro ao responder desafio de guerra.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        public void SubmitClanWarScore(long warId, FactionContributionActionType actionType, Action<bool, string> done = null)
        {
            string token = ResolveToken();
            if (string.IsNullOrEmpty(token))
            {
                SubmitClanWarScoreLocalFallback(warId, actionType, done);
                return;
            }

            _api.SubmitClanWarScore(token, warId, actionType, _blockingForTests, res =>
            {
                if (res.Ok && res.Body != null && res.Body.ok)
                {
                    IsOnlineConnected = true;
                    if (res.Body.war != null) UpsertLocalWar(res.Body.war.ToModel());
                    OnClanWarsUpdated?.Invoke(_clanWars);
                    if (res.Body.warFinished) RefreshMyClan();
                    string msg = !string.IsNullOrEmpty(res.Body.message) ? res.Body.message : $"+{res.Body.pointsAdded} pts registrados na Guerra!";
                    OnStatusToast?.Invoke(msg, false);
                    done?.Invoke(true, msg);
                    return;
                }
                if (ShouldFallbackSocialRoute(res.Status, res.Body?.code))
                {
                    IsOnlineConnected = false;
                    SubmitClanWarScoreLocalFallback(warId, actionType, done);
                    return;
                }
                string err = !string.IsNullOrEmpty(res.Body?.error) ? res.Body.error : "Erro ao registrar pontos na guerra.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
            });
        }

        // =========================================================================
        // FALLBACK LOCAL / OFFLINE (100% ISOLADO POR CONTA — ZERO VAZAMENTO GLOBAL)
        // =========================================================================
        private void EnsureLocalFallbackInitialized()
        {
            if (!_inContextSwitch)
                EnsureAccountContextCurrent();
            if (_localSeeded) return;
            _localSeeded = true;

            // Lê EXCLUSIVAMENTE a chave particionada pela conta autenticada atual.
            // A chave legada global (PD_OnlineSocial_LocalFallback_v1) NUNCA é lida nem migrada!
            string effectiveAccount = ResolveEffectiveAccountKey();
            string scopedKey = BuildScopedLocalStatePrefsKey(effectiveAccount);
            string raw = (ShouldUsePlayerPrefs && !string.IsNullOrEmpty(scopedKey))
                ? PlayerPrefs.GetString(scopedKey, "")
                : "";
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    var snap = JsonUtility.FromJson<LocalSocialSnapshot>(raw);
                    bool accountMatches = snap != null && (
                        string.IsNullOrEmpty(snap.AccountKey)
                        || string.Equals(NormalizeAccountContextKey(snap.AccountKey), effectiveAccount, StringComparison.Ordinal));
                    if (accountMatches)
                    {
                        _clanState = snap.ClanState ?? new ClanDetailState { InClan = false, GlobalOnlineCount = 1 };
                        _browsedClans.Clear();
                        if (snap.Directory != null) _browsedClans.AddRange(snap.Directory);
                        if (snap.ChatMessages != null) _messages[OnlineChatChannel.Chat] = snap.ChatMessages;
                        if (snap.TradeMessages != null) _messages[OnlineChatChannel.Trade] = snap.TradeMessages;
                        if (snap.ClanMessages != null) _messages[OnlineChatChannel.Clan] = snap.ClanMessages;
                        if (snap.FactionOverview != null && snap.FactionOverview.Sectors != null && snap.FactionOverview.Sectors.Count > 0)
                            _factionOverview = snap.FactionOverview;
                        if (snap.ClanWars != null)
                        {
                            _clanWars.Clear();
                            _clanWars.AddRange(snap.ClanWars);
                        }
                        if (snap.ClanActivity != null)
                        {
                            _clanActivity.Clear();
                            _clanActivity.AddRange(snap.ClanActivity);
                        }
                        _localNextMsgId = Math.Max(100, snap.NextMsgId);
                        _localNextWarId = Math.Max(1, snap.NextWarId);
                        _localNextActivityId = Math.Max(1, snap.NextActivityId);
                        if (_browsedClans.Count > 0)
                        {
                            SyncLocalProfileClanSynergy();
                            RebuildLocalLeaderboard("");
                            return;
                        }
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
                    FactionId = "terran_union",
                    Description = "Guardiões antigos explorando Khar-Dûn e defendendo Terra Nova.",
                    Motd = "Bem-vindos! Raids na Caverna da Serpente e defesa do Setor Terra Nova!",
                    RecruitmentMode = ClanRecruitmentMode.Open,
                    Level = 4,
                    Xp = 15200,
                    NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(4),
                    TreasurySovereigns = 18500,
                    WarPoints = 940,
                    WarWins = 3,
                    TerritoriesHeld = 1,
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
                    FactionId = "crystal_conclave",
                    Description = "Caçadores de chefes cósmicos e defensores do Prisma de Aetherion.",
                    Motd = "Foco em equipamentos Tier 4+, fusão de gemas e domínio cristalino.",
                    RecruitmentMode = ClanRecruitmentMode.Open,
                    Level = 3,
                    Xp = 6400,
                    NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(3),
                    TreasurySovereigns = 9200,
                    WarPoints = 720,
                    WarWins = 2,
                    TerritoriesHeld = 1,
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
                    FactionId = "aqua_guild",
                    Description = "Esquadrão de combate espacial 6-DOF e patrulha de Vael-Mora.",
                    Motd = "Nave-Mãe pronta para dobra quântica!",
                    RecruitmentMode = ClanRecruitmentMode.Open,
                    Level = 2,
                    Xp = 1850,
                    NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(2),
                    TreasurySovereigns = 4300,
                    WarPoints = 480,
                    WarWins = 1,
                    TerritoriesHeld = 1,
                    MaxMembers = OnlineChatAndClanRules.MaxMembersForLevel(2),
                    MemberCount = 7,
                    OnlineCount = 2
                });
                _browsedClans.Add(new ClanSummary
                {
                    ClanId = "local_clan_pyro",
                    Name = "Forja Estelar",
                    Tag = "PYRO",
                    EmblemId = "crest_clan_aether_shield",
                    AccentHex = "#FF6B35",
                    FactionId = "pyro_forge",
                    Description = "Ferreiros de guerra e vanguarda blindada da Caldeira de Pyros IV.",
                    Motd = "Aço e plasma pela supremacia da Forja Vulcânica!",
                    RecruitmentMode = ClanRecruitmentMode.Open,
                    Level = 3,
                    Xp = 5600,
                    NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(3),
                    TreasurySovereigns = 7800,
                    WarPoints = 650,
                    WarWins = 2,
                    TerritoriesHeld = 1,
                    MaxMembers = OnlineChatAndClanRules.MaxMembersForLevel(3),
                    MemberCount = 10,
                    OnlineCount = 3
                });
                _browsedClans.Add(new ClanSummary
                {
                    ClanId = "local_clan_duna",
                    Name = "Corsários das Dunas",
                    Tag = "DUNA",
                    EmblemId = "crest_clan_void_wolf",
                    AccentHex = "#FF9E44",
                    FactionId = "nomad_freefolk",
                    Description = "Exploradores livres de Khar-Dûn e contrabandistas das rotas de dobra.",
                    Motd = "Nenhuma fronteira segura os Nômades das Dunas!",
                    RecruitmentMode = ClanRecruitmentMode.Open,
                    Level = 2,
                    Xp = 2100,
                    NextLevelXp = OnlineChatAndClanRules.XpRequiredForNextLevel(2),
                    TreasurySovereigns = 5100,
                    WarPoints = 510,
                    WarWins = 1,
                    TerritoriesHeld = 1,
                    MaxMembers = OnlineChatAndClanRules.MaxMembersForLevel(2),
                    MemberCount = 8,
                    OnlineCount = 2
                });
            }

            if (_factionOverview == null || _factionOverview.Sectors == null || _factionOverview.Sectors.Count == 0)
                _factionOverview = FactionConflictRules.CreateDefaultLocalOverview();
            RebuildLocalLeaderboard("");
            _factionOverview.TopClans = new List<ClanSummary>(_clanLeaderboard);
            SyncLocalProfileClanSynergy();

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
            if (!ShouldUsePlayerPrefs) return;
            string effectiveAccount = ResolveEffectiveAccountKey();
            string scopedKey = BuildScopedLocalStatePrefsKey(effectiveAccount);
            if (string.IsNullOrEmpty(scopedKey)) return;

            try
            {
                var snap = new LocalSocialSnapshot
                {
                    AccountKey = effectiveAccount,
                    ClanState = _clanState,
                    Directory = new List<ClanSummary>(_browsedClans),
                    ChatMessages = new List<OnlineChatMessage>(_messages[OnlineChatChannel.Chat]),
                    TradeMessages = new List<OnlineChatMessage>(_messages[OnlineChatChannel.Trade]),
                    ClanMessages = new List<OnlineChatMessage>(_messages[OnlineChatChannel.Clan]),
                    FactionOverview = _factionOverview,
                    ClanWars = new List<ClanWarInfo>(_clanWars),
                    ClanActivity = new List<ClanActivityEntry>(_clanActivity),
                    NextMsgId = _localNextMsgId,
                    NextWarId = _localNextWarId,
                    NextActivityId = _localNextActivityId
                };
                PlayerPrefs.SetString(scopedKey, JsonUtility.ToJson(snap));
                PlayerPrefs.Save();
            }
            catch { /* ignore */ }
        }

        private List<ClanSummary> FilterLocalDirectory(string query, string factionId = "")
        {
            string q = string.IsNullOrWhiteSpace(query) ? "" : query.Trim();
            string fac = string.IsNullOrWhiteSpace(factionId) ? "" : FactionConflictRules.NormalizeFactionId(factionId, "");
            var list = new List<ClanSummary>();
            for (int i = 0; i < _browsedClans.Count; i++)
            {
                var c = _browsedClans[i];
                if (!string.IsNullOrEmpty(fac) && !string.Equals(c.FactionId, fac, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.IsNullOrEmpty(q) &&
                    c.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    c.Tag.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                list.Add(c);
            }
            return list;
        }

        private void RebuildLocalLeaderboard(string factionId = "")
        {
            var list = FilterLocalDirectory("", factionId);
            list.Sort((a, b) =>
            {
                int cmp = b.WarPoints.CompareTo(a.WarPoints);
                if (cmp != 0) return cmp;
                cmp = b.TerritoriesHeld.CompareTo(a.TerritoriesHeld);
                if (cmp != 0) return cmp;
                cmp = b.Level.CompareTo(a.Level);
                return cmp != 0 ? cmp : b.Xp.CompareTo(a.Xp);
            });
            _clanLeaderboard.Clear();
            _clanLeaderboard.AddRange(list);
            if (_factionOverview != null)
            {
                _factionOverview.TopClans.Clear();
                for (int i = 0; i < Math.Min(10, _clanLeaderboard.Count); i++)
                    _factionOverview.TopClans.Add(_clanLeaderboard[i]);
            }
        }

        private void SyncLocalProfileClanSynergy()
        {
            if (_factionOverview?.PlayerProfile == null) return;
            string clanFac = (_clanState.InClan && _clanState.Clan != null) ? FactionConflictRules.NormalizeFactionId(_clanState.Clan.FactionId) : "";
            _factionOverview.PlayerProfile.ClanFactionId = clanFac;
            _factionOverview.PlayerProfile.HasClanSynergy =
                _factionOverview.PlayerProfile.HasPledged &&
                !string.IsNullOrEmpty(clanFac) &&
                string.Equals(_factionOverview.PlayerProfile.FactionId, clanFac, StringComparison.OrdinalIgnoreCase);
        }

        private void AppendLocalActivity(string eventType, string actorName, string summary)
        {
            _clanActivity.Insert(0, new ClanActivityEntry
            {
                Id = ++_localNextActivityId,
                EventType = eventType,
                ActorName = actorName,
                Summary = summary,
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            });
            if (_clanActivity.Count > 40) _clanActivity.RemoveRange(40, _clanActivity.Count - 40);
            OnClanActivityUpdated?.Invoke(_clanActivity);
        }

        private void UpsertLocalWar(ClanWarInfo war)
        {
            if (war == null) return;
            for (int i = 0; i < _clanWars.Count; i++)
            {
                if (_clanWars[i].WarId == war.WarId)
                {
                    _clanWars[i] = war;
                    return;
                }
            }
            _clanWars.Insert(0, war);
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

        private void CreateClanLocalFallback(string name, string tag, string emblemId, string accentHex, string desc, ClanRecruitmentMode mode, string factionId, Action<bool, string> done)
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
            bool goldDeducted = false;
            if (_session?.Inventory != null)
            {
                int cost = OnlineChatAndClanRules.ClanCreationCostSovereigns;
                if (_session.Inventory.Gold < cost)
                {
                    string err = $"São necessários {cost} SOB para fundar um Clã.";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                    return;
                }
                _session.Inventory.Gold -= cost;
                goldDeducted = true;
            }

            string normFaction = FactionConflictRules.NormalizeFactionId(factionId);
            var clan = new ClanSummary
            {
                ClanId = "local_clan_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = name,
                Tag = tag,
                EmblemId = string.IsNullOrEmpty(emblemId) ? OnlineChatAndClanRules.DefaultEmblemId : emblemId,
                AccentHex = string.IsNullOrEmpty(accentHex) ? "#38E8FF" : accentHex,
                FactionId = normFaction,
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
                Message = $"Clã [{tag}] {name} fundado por {ResolveHeroName()} pela {FactionConflictRules.GetFactionDisplayName(normFaction)}!",
                IsSystem = true,
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            });
            _clanActivity.Clear();
            AppendLocalActivity("clan_founded", ResolveHeroName(), $"Fundou [{tag}] {name} ({FactionConflictRules.GetFactionDisplayName(normFaction)}).");
            SyncLocalProfileClanSynergy();
            RebuildLocalLeaderboard("");
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnClanDirectoryUpdated?.Invoke(_browsedClans);
            OnFactionConflictUpdated?.Invoke(_factionOverview);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
            if (goldDeducted)
                _session.NotifyStateChanged();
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
                MyRole = ClanRole.Officer, // Em modo local permite testar recrutamento e declaração de guerras!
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
                Role = ClanRole.Officer,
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
            _clanActivity.Clear();
            AppendLocalActivity("member_joined", ResolveHeroName(), $"Entrou no Clã [{found.Tag}] {found.Name}.");
            SyncLocalProfileClanSynergy();
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnFactionConflictUpdated?.Invoke(_factionOverview);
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
            _clanActivity.Clear();
            SyncLocalProfileClanSynergy();
            RebuildLocalLeaderboard("");
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnClanDirectoryUpdated?.Invoke(_browsedClans);
            OnFactionConflictUpdated?.Invoke(_factionOverview);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
            OnStatusToast?.Invoke(disband ? "Clã dissolvido." : "Você saiu do Clã.", false);
            done?.Invoke(true, "");
        }

        private void SetMemberRoleLocalFallback(string targetAccountId, ClanRole role, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (_clanState.InClan)
            {
                var m = _clanState.Members.Find(x => x.AccountId == targetAccountId);
                if (m != null)
                {
                    m.Role = role;
                    AppendLocalActivity("role_changed", ResolveHeroName(), $"Alterou patente de {m.HeroName} para {OnlineChatAndClanRules.GetRoleLabel(role, true)}.");
                    SaveLocalFallback();
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnStatusToast?.Invoke($"Patente de {m.HeroName} atualizada para {OnlineChatAndClanRules.GetRoleLabel(role, true)}.", false);
                    done?.Invoke(true, "");
                    return;
                }
            }
            done?.Invoke(false, "Membro não encontrado.");
        }

        private void KickMemberLocalFallback(string targetAccountId, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (_clanState.InClan)
            {
                int removed = _clanState.Members.RemoveAll(x => x.AccountId == targetAccountId && x.AccountId != CurrentAccountId);
                if (removed > 0)
                {
                    if (_clanState.Clan != null) _clanState.Clan.MemberCount = _clanState.Members.Count;
                    AppendLocalActivity("member_kicked", ResolveHeroName(), "Removeu um membro do Clã.");
                    SaveLocalFallback();
                    OnClanStateUpdated?.Invoke(_clanState);
                    OnStatusToast?.Invoke("Membro removido do Clã.", false);
                    done?.Invoke(true, "");
                    return;
                }
            }
            done?.Invoke(false, "Não foi possível remover.");
        }

        private void UpdateSettingsLocalFallback(string cleanDesc, string cleanMotd, ClanRecruitmentMode mode, string emblemId, string accentHex, Action<bool, string> done)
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
        }

        private void DonateLocalFallback(int amount, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (!_clanState.InClan || _clanState.Clan == null) { done?.Invoke(false, "Você não está em um Clã."); return; }
            bool goldDeducted = false;
            if (_session?.Inventory != null)
            {
                if (_session.Inventory.Gold < amount)
                {
                    string err = $"SOB insuficientes (você tem {_session.Inventory.Gold}).";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                    return;
                }
                _session.Inventory.Gold -= amount;
                goldDeducted = true;
            }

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
                    ? $"★ CLÃ SUBIU PARA O NÍVEL {_clanState.Clan.Level}! ({ResolveHeroName()} doou {amount} SOB)"
                    : $"{ResolveHeroName()} doou {amount} SOB ao Cofre do Clã (+{amount} XP).",
                IsSystem = true,
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            });
            AppendLocalActivity(leveledUp ? "level_up" : "donation", ResolveHeroName(),
                leveledUp ? $"Evoluiu o Clã para Nv. {_clanState.Clan.Level} (+{amount} SOB)." : $"Doou {amount} SOB (+{amount} XP).");
            RebuildLocalLeaderboard("");
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Clan);
            if (goldDeducted)
                _session.NotifyStateChanged();
            OnStatusToast?.Invoke(leveledUp ? $"★ Clã subiu para Nível {_clanState.Clan.Level}!" : $"Doação de {amount} SOB registrada!", false);
            done?.Invoke(true, "");
        }

        private void SetClanFactionLocalFallback(string factionId, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (!_clanState.InClan || _clanState.Clan == null) { done?.Invoke(false, "Você não está em um Clã."); return; }
            if (!FactionConflictRules.CanChangeClanFaction(_clanState.MyRole))
            {
                const string err = "Apenas o Líder pode alterar a Facção do Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }
            _clanState.Clan.FactionId = factionId;
            string facName = FactionConflictRules.GetFactionDisplayName(factionId);
            AppendLocalActivity("faction_aligned", ResolveHeroName(), $"Alinhou o Clã à {facName}.");
            SyncLocalProfileClanSynergy();
            RebuildLocalLeaderboard("");
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnFactionConflictUpdated?.Invoke(_factionOverview);
            OnStatusToast?.Invoke($"Clã [{_clanState.Clan.Tag}] alinhado à {facName}!", false);
            done?.Invoke(true, "");
        }

        private void PledgeFactionLocalFallback(string factionId, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            var fac = FactionConflictRules.GetFaction(factionId);
            _factionOverview.PlayerProfile.HasPledged = true;
            _factionOverview.PlayerProfile.FactionId = fac.FactionId;
            _factionOverview.PlayerProfile.FactionName = fac.NamePt;
            SyncLocalProfileClanSynergy();
            SaveLocalFallback();
            OnFactionConflictUpdated?.Invoke(_factionOverview);
            string msg = $"Lealdade jurada à {fac.NamePt}! ({fac.PerkBadge})";
            OnStatusToast?.Invoke(msg, false);
            done?.Invoke(true, msg);
        }

        private void ContributeToSectorLocalFallback(string sectorId, FactionContributionActionType actionType, int sovereignsAmount, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            var sec = _factionOverview.Sectors.Find(s => s.SectorId == sectorId);
            if (sec == null)
            {
                const string err = "Setor galáctico não encontrado.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }

            if (!_factionOverview.PlayerProfile.HasPledged)
            {
                if (_clanState.InClan && _clanState.Clan != null)
                {
                    var autoFac = FactionConflictRules.GetFaction(_clanState.Clan.FactionId);
                    _factionOverview.PlayerProfile.HasPledged = true;
                    _factionOverview.PlayerProfile.FactionId = autoFac.FactionId;
                    _factionOverview.PlayerProfile.FactionName = autoFac.NamePt;
                }
                else
                {
                    const string err = "Jure lealdade a uma das 5 Facções antes de atacar ou reforçar um setor.";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                    return;
                }
            }

            bool goldDeducted = false;
            if (actionType == FactionContributionActionType.SupplyDrop && _session?.Inventory != null)
            {
                if (_session.Inventory.Gold < sovereignsAmount)
                {
                    string err = $"SOB insuficientes (você tem {_session.Inventory.Gold}).";
                    OnStatusToast?.Invoke(err, true);
                    done?.Invoke(false, err);
                    return;
                }
                _session.Inventory.Gold -= sovereignsAmount;
                goldDeducted = true;
            }

            SyncLocalProfileClanSynergy();
            bool synergy = _factionOverview.PlayerProfile.HasClanSynergy;
            FactionConflictRules.ComputeContributionRewards(actionType, sovereignsAmount, synergy, out int infDelta, out int meritAwarded, out _);

            string pFac = _factionOverview.PlayerProfile.FactionId;
            var infEntry = sec.Influences.Find(x => x.FactionId == pFac);
            if (infEntry == null)
            {
                var def = FactionConflictRules.GetFaction(pFac);
                infEntry = new SectorFactionInfluenceEntry { FactionId = def.FactionId, FactionName = def.NamePt, ShortTag = def.ShortTag, AccentHex = def.AccentHex };
                sec.Influences.Add(infEntry);
            }
            infEntry.Points += infDelta;
            sec.Influences.Sort((a, b) => b.Points.CompareTo(a.Points));

            bool captured = false;
            var ctrlEntry = sec.Influences.Find(x => x.FactionId == sec.ControllingFactionId);
            int ctrlPts = ctrlEntry != null ? ctrlEntry.Points : 0;
            int marginNeeded = string.Equals(sec.ControllingFactionId, "neutral", StringComparison.OrdinalIgnoreCase) ? 0 : FactionConflictRules.SectorCaptureLeadMargin;
            if (sec.Influences.Count > 0 && sec.Influences[0].FactionId == pFac && pFac != sec.ControllingFactionId &&
                sec.Influences[0].Points >= sec.CaptureThreshold && sec.Influences[0].Points >= ctrlPts + marginNeeded)
            {
                captured = true;
                meritAwarded += FactionConflictRules.SectorCaptureBonusMerit;
                var facDef = FactionConflictRules.GetFaction(pFac);
                sec.ControllingFactionId = pFac;
                sec.ControllingFactionName = facDef.NamePt;
                sec.ControllingFactionHex = facDef.AccentHex;
                sec.IsContested = false;
                sec.LastCapturedAtUtc = DateTime.UtcNow.ToString("o");
                if (synergy && _clanState.InClan && _clanState.Clan != null)
                {
                    sec.ControllingClanId = _clanState.Clan.ClanId;
                    sec.ControllingClanTag = _clanState.Clan.Tag;
                    sec.ControllingClanName = _clanState.Clan.Name;
                    _clanState.Clan.TerritoriesHeld++;
                    _clanState.Clan.WarPoints += FactionConflictRules.SectorCaptureBonusClanWarPoints;
                    _clanState.Clan.Xp += FactionConflictRules.SectorCaptureBonusClanXp;
                    _clanState.Clan.Level = OnlineChatAndClanRules.ComputeClanLevelFromXp(_clanState.Clan.Xp);
                    AppendLocalActivity("sector_captured", ResolveHeroName(), $"Conquistou {sec.Name} para {facDef.NamePt}!");
                }
                AppendUniqueMessage(OnlineChatChannel.Chat, new OnlineChatMessage
                {
                    Id = ++_localNextMsgId,
                    Channel = OnlineChatChannel.Chat,
                    SenderName = "SISTEMA",
                    Message = $"SETOR CONQUISTADO! {facDef.NamePt} dominou {sec.Name} ({sec.BonusLabel})!",
                    IsSystem = true,
                    CreatedAtUtc = DateTime.UtcNow.ToString("o")
                });
                OnChatMessagesUpdated?.Invoke(OnlineChatChannel.Chat);
            }
            else if (sec.Influences.Count > 1)
            {
                sec.IsContested = string.Equals(sec.ControllingFactionId, "neutral", StringComparison.OrdinalIgnoreCase)
                    || sec.Influences[1].Points >= Math.Max(150, sec.Influences[0].Points - 250);
            }

            _factionOverview.PlayerProfile.SeasonMerit += meritAwarded;
            _factionOverview.PlayerProfile.LifetimeMerit += meritAwarded;
            _factionOverview.PlayerProfile.ContributionsCount++;
            if (captured) _factionOverview.PlayerProfile.SectorsCaptured++;
            var rk = FactionConflictRules.ComputeWarRank(_factionOverview.PlayerProfile.SeasonMerit, out int nextMerit);
            _factionOverview.PlayerProfile.RankId = rk.RankId;
            _factionOverview.PlayerProfile.RankLabel = rk.LabelPt;
            _factionOverview.PlayerProfile.NextRankMerit = nextMerit;

            if (_clanState.InClan && _clanState.Clan != null)
            {
                _clanState.Clan.WarPoints += Math.Max(10, infDelta / 2);
                _clanState.Clan.Xp += Math.Max(15, meritAwarded / 2);
                _clanState.Clan.Level = OnlineChatAndClanRules.ComputeClanLevelFromXp(_clanState.Clan.Xp);
                OnClanStateUpdated?.Invoke(_clanState);
            }

            FactionConflictRules.RecalculateOverviewStandings(_factionOverview);
            RebuildLocalLeaderboard("");
            SaveLocalFallback();
            OnFactionConflictUpdated?.Invoke(_factionOverview);
            if (goldDeducted)
                _session.NotifyStateChanged();

            string msg = captured
                ? $"VITÓRIA! {sec.Name} foi conquistado para sua facção! (+{infDelta} Inf. · +{meritAwarded} Mérito)"
                : $"Contribuição em {sec.Name}: +{infDelta} Influência · +{meritAwarded} Mérito{(synergy ? " (Sinergia Clã +25%)" : "")}!";
            OnStatusToast?.Invoke(msg, false);
            done?.Invoke(true, msg);
        }

        private void DeclareClanWarLocalFallback(string defenderClanId, int wagerSovereigns, int targetScore, int durationHours, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            if (!_clanState.InClan || _clanState.Clan == null) { done?.Invoke(false, "Você não está em um Clã."); return; }
            var defClan = _browsedClans.Find(c => c.ClanId == defenderClanId);
            if (defClan == null || defClan.ClanId == _clanState.Clan.ClanId)
            {
                const string err = "Selecione um Clã rival válido.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }
            int wager = Math.Max(0, Math.Min(FactionConflictRules.MaxWarWagerSovereigns, wagerSovereigns));
            if (wager > _clanState.Clan.TreasurySovereigns)
            {
                string err = $"Cofre do Clã insuficiente para aposta de {wager} SOB.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }
            if (_clanWars.Exists(w => (w.Status == ClanWarStatus.Active || w.Status == ClanWarStatus.Pending) &&
                ((w.AttackerClanId == _clanState.Clan.ClanId && w.DefenderClanId == defClan.ClanId) ||
                 (w.AttackerClanId == defClan.ClanId && w.DefenderClanId == _clanState.Clan.ClanId))))
            {
                const string err = "Já existe uma Guerra ativa ou pendente contra este Clã.";
                OnStatusToast?.Invoke(err, true);
                done?.Invoke(false, err);
                return;
            }

            // Em modo local, o clã rival NPC aceita imediatamente para permitir o combate de guerra!
            _clanState.Clan.TreasurySovereigns -= wager;
            defClan.TreasurySovereigns = Math.Max(0, defClan.TreasurySovereigns - wager);
            var war = new ClanWarInfo
            {
                WarId = ++_localNextWarId,
                SeasonId = _factionOverview?.Season?.SeasonId ?? "season_1_aether_war",
                Status = ClanWarStatus.Active,
                AttackerClanId = _clanState.Clan.ClanId,
                AttackerName = _clanState.Clan.Name,
                AttackerTag = _clanState.Clan.Tag,
                AttackerEmblemId = _clanState.Clan.EmblemId,
                AttackerFactionId = _clanState.Clan.FactionId,
                AttackerFactionName = FactionConflictRules.GetFactionDisplayName(_clanState.Clan.FactionId),
                DefenderClanId = defClan.ClanId,
                DefenderName = defClan.Name,
                DefenderTag = defClan.Tag,
                DefenderEmblemId = defClan.EmblemId,
                DefenderFactionId = defClan.FactionId,
                DefenderFactionName = FactionConflictRules.GetFactionDisplayName(defClan.FactionId),
                WagerSovereigns = wager,
                TargetScore = Math.Max(FactionConflictRules.MinWarTargetScore, Math.Min(FactionConflictRules.MaxWarTargetScore, targetScore)),
                StartsAtUtc = DateTime.UtcNow.ToString("o"),
                EndsAtUtc = DateTime.UtcNow.AddHours(Math.Max(1, Math.Min(72, durationHours))).ToString("o"),
                CreatedAtUtc = DateTime.UtcNow.ToString("o")
            };
            _clanWars.Insert(0, war);
            AppendLocalActivity("war_started", ResolveHeroName(), $"Guerra iniciada contra [{defClan.Tag}] {defClan.Name} (Meta: {war.TargetScore} pts).");
            SaveLocalFallback();
            OnClanStateUpdated?.Invoke(_clanState);
            OnClanWarsUpdated?.Invoke(_clanWars);
            string msg = $"Guerra iniciada contra [{defClan.Tag}] {defClan.Name}!";
            OnStatusToast?.Invoke(msg, false);
            done?.Invoke(true, msg);
        }

        private void RespondClanWarLocalFallback(long warId, bool accept, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            var war = _clanWars.Find(w => w.WarId == warId && w.Status == ClanWarStatus.Pending);
            if (war == null) { done?.Invoke(false, "Desafio de guerra não encontrado."); return; }
            war.Status = accept ? ClanWarStatus.Active : ClanWarStatus.Declined;
            if (accept) war.StartsAtUtc = DateTime.UtcNow.ToString("o");
            else war.FinishedAtUtc = DateTime.UtcNow.ToString("o");
            SaveLocalFallback();
            OnClanWarsUpdated?.Invoke(_clanWars);
            OnStatusToast?.Invoke(accept ? "Guerra aceita!" : "Desafio de Guerra recusado.", false);
            done?.Invoke(true, "");
        }

        private void SubmitClanWarScoreLocalFallback(long warId, FactionContributionActionType actionType, Action<bool, string> done)
        {
            EnsureLocalFallbackInitialized();
            var war = _clanWars.Find(w => w.WarId == warId && w.Status == ClanWarStatus.Active);
            if (war == null || !_clanState.InClan || _clanState.Clan == null)
            {
                done?.Invoke(false, "Guerra ativa não encontrada.");
                return;
            }
            FactionConflictRules.ComputeContributionRewards(actionType, 0, false, out _, out _, out int pts);
            bool isAttacker = war.AttackerClanId == _clanState.Clan.ClanId;
            if (isAttacker) war.AttackerScore += pts;
            else war.DefenderScore += pts;

            // Simula contra-ataque moderado do rival em modo local
            int rivalPts = Math.Max(15, pts / 2);
            if (isAttacker && war.AttackerScore < war.TargetScore) war.DefenderScore += rivalPts;
            else if (!isAttacker && war.DefenderScore < war.TargetScore) war.AttackerScore += rivalPts;

            bool finished = war.AttackerScore >= war.TargetScore || war.DefenderScore >= war.TargetScore;
            if (finished)
            {
                war.Status = ClanWarStatus.Finished;
                war.FinishedAtUtc = DateTime.UtcNow.ToString("o");
                bool won = isAttacker ? war.AttackerScore >= war.DefenderScore : war.DefenderScore >= war.AttackerScore;
                war.WinnerClanId = won ? _clanState.Clan.ClanId : (isAttacker ? war.DefenderClanId : war.AttackerClanId);
                if (won)
                {
                    _clanState.Clan.WarWins++;
                    _clanState.Clan.WarPoints += FactionConflictRules.WarWinPointsReward;
                    _clanState.Clan.Xp += FactionConflictRules.WarWinXpReward;
                    _clanState.Clan.TreasurySovereigns += war.WagerSovereigns * 2;
                    _clanState.Clan.Level = OnlineChatAndClanRules.ComputeClanLevelFromXp(_clanState.Clan.Xp);
                    AppendLocalActivity("war_won", ResolveHeroName(), $"Vitória na Guerra ({war.AttackerScore} × {war.DefenderScore})!");
                }
                else
                {
                    _clanState.Clan.WarLosses++;
                    _clanState.Clan.WarPoints += FactionConflictRules.WarLossPointsReward;
                    _clanState.Clan.Xp += FactionConflictRules.WarLossXpReward;
                    AppendLocalActivity("war_lost", ResolveHeroName(), $"Derrota na Guerra ({war.AttackerScore} × {war.DefenderScore}).");
                }
                RebuildLocalLeaderboard("");
                OnClanStateUpdated?.Invoke(_clanState);
            }

            SaveLocalFallback();
            OnClanWarsUpdated?.Invoke(_clanWars);
            string msg = finished
                ? (war.WinnerClanId == _clanState.Clan.ClanId ? $"★ VITÓRIA NA GUERRA! ({war.AttackerScore} × {war.DefenderScore})" : $"Guerra encerrada ({war.AttackerScore} × {war.DefenderScore}).")
                : $"+{pts} pts na Guerra! Placar: {war.AttackerScore} × {war.DefenderScore}";
            OnStatusToast?.Invoke(msg, false);
            done?.Invoke(true, msg);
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
