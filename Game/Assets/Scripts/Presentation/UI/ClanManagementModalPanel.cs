using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Online;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal Full Screen AAA do Sistema de Clãs (Quartel-General do Clã):
    /// - Sem Clã: Explorar/Buscar Clãs, Fundar Clã (Nome, [TAG], 4 Brasões Cósmicos AAA, 6 Cores, Modo de Recrutamento
    ///   e Prévia Ao Vivo do Estandarte) e Convites Recebidos;
    /// - Com Clã: Cabeçalho monumental com Brasão 512px, Nível + Barra de XP, Cofre, Online/Total + 3 sub-abas:
    ///   1) Visão Geral &amp; Cofre (MOTD, Doação de Soberanos +100/+500/+1000/+5000 e 5 Benefícios Passivos do Clã),
    ///   2) Membros (convidar jogador, roster completo com Online/Offline, Cargo, Poder, Contribuição, Promover/Rebaixar/Liderança/Expulsar),
    ///   3) Gestão &amp; Recrutamento (aprovar/recusar solicitações, editar MOTD/Descrição/Recrutamento/Brasão/Cor, Sair ou Dissolver Clã).
    /// </summary>
    public sealed class ClanManagementModalPanel : MonoBehaviour
    {
        public const int ModalSortingOrder = 9952;
        public const string StyleSheetResource = "UI/GlobalOnlineChatAndClans";
        private const string InputBlockerOwner = "ClanManagementModal";

        private enum NoClanTab { Browse = 0, Create = 1, Invites = 2, FactionConflict = 3, Ranking = 4 }
        private enum InClanTab { Overview = 0, Members = 1, FactionWar = 2, Ranking = 3, Manage = 4 }

        private static ClanManagementModalPanel _instance;
        public static ClanManagementModalPanel Instance => _instance;
        public static bool IsAnyOpen => _instance != null && _instance._isOpen;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;
        private VisualElement _scrim;
        private VisualElement _window;
        private VisualElement _navBar;
        private VisualElement _body;
        private Label _topbarSub;
        private Label _toastBar;

        private OnlineSocialService _service;
        private GameSession _session;
        private Action _onOpenClanChatRequested;

        private bool _built;
        private bool _isOpen;
        private int _openedFrame = -1;
        private float _toastTimer;

        private NoClanTab _noClanTab = NoClanTab.Browse;
        private InClanTab _inClanTab = InClanTab.Overview;

        // Estado do formulário de criação / edição / conflito
        private string _searchQuery = "";
        private string _browseFactionFilter = "";
        private string _createName = "";
        private string _createTag = "";
        private string _createDesc = "";
        private string _createEmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        private string _createAccentHex = OnlineChatAndClanRules.BannerAccentPalette[0];
        private string _createFactionId = FactionConflictRules.DefaultFactionId;
        private ClanRecruitmentMode _createRecruitMode = ClanRecruitmentMode.Open;
        private string _inviteUsername = "";
        private string _selectedWarTargetClanId = "";
        private int _selectedWarWager;
        private bool _confirmLeaveArmed;
        private bool _confirmDisbandArmed;

        private readonly Dictionary<string, Texture2D> _emblemTexCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public static ClanManagementModalPanel EnsureInstance(OnlineSocialService service = null)
        {
            if (_instance != null)
            {
                if (service != null) _instance.BindService(service);
                return _instance;
            }
            var host = new GameObject("ClanManagementModal_Host");
            if (Application.isPlaying) DontDestroyOnLoad(host);
            _instance = host.AddComponent<ClanManagementModalPanel>();
            _instance.BindService(service ?? OnlineSocialService.Instance);
            return _instance;
        }

        public void BindService(OnlineSocialService service)
        {
            if (_service == service) return;
            UnhookServiceEvents();
            _service = service ?? OnlineSocialService.Instance;
            HookServiceEvents();
        }

        private void HookServiceEvents()
        {
            if (_service == null) return;
            _service.OnClanStateUpdated += HandleClanStateUpdated;
            _service.OnClanDirectoryUpdated += HandleDirectoryUpdated;
            _service.OnFactionConflictUpdated += HandleFactionConflictUpdated;
            _service.OnClanWarsUpdated += HandleClanWarsUpdated;
            _service.OnClanLeaderboardUpdated += HandleLeaderboardUpdated;
            _service.OnClanActivityUpdated += HandleActivityUpdated;
            _service.OnStatusToast += ShowToast;
        }

        private void UnhookServiceEvents()
        {
            if (_service == null) return;
            _service.OnClanStateUpdated -= HandleClanStateUpdated;
            _service.OnClanDirectoryUpdated -= HandleDirectoryUpdated;
            _service.OnFactionConflictUpdated -= HandleFactionConflictUpdated;
            _service.OnClanWarsUpdated -= HandleClanWarsUpdated;
            _service.OnClanLeaderboardUpdated -= HandleLeaderboardUpdated;
            _service.OnClanActivityUpdated -= HandleActivityUpdated;
            _service.OnStatusToast -= ShowToast;
        }

        private void OnDestroy()
        {
            UnhookServiceEvents();
            UIInputBlocker.SetModalOpen(InputBlockerOwner, false);
            if (_document != null && _document.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_document.rootVisualElement);
            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
            }
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _toastBar != null)
                    _toastBar.style.display = DisplayStyle.None;
            }

            if (!_isOpen || Time.frameCount <= _openedFrame) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                Close();
        }

        public void Open(GameSession session = null, Action onOpenClanChat = null)
        {
            if (session != null) _session = session;
            _onOpenClanChatRequested = onOpenClanChat;
            if (_service == null) BindService(OnlineSocialService.Instance);
            if (_session != null) _service.BindSession(_session);

            EnsureUi();
            _isOpen = true;
            _openedFrame = Time.frameCount;
            _confirmLeaveArmed = false;
            _confirmDisbandArmed = false;
            _scrim.style.display = DisplayStyle.Flex;
            UIInputBlocker.SetModalOpen(InputBlockerOwner, true);

            _service.RefreshMyClan();
            _service.SearchClans(_searchQuery, factionId: _browseFactionFilter);
            _service.RefreshFactionConflict();
            _service.RefreshClanWars();
            _service.RefreshClanLeaderboard();
            _service.RefreshClanActivity();
            RebuildView();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _confirmLeaveArmed = false;
            _confirmDisbandArmed = false;
            if (_scrim != null) _scrim.style.display = DisplayStyle.None;
            UIInputBlocker.SetModalOpen(InputBlockerOwner, false);
        }

        public void Toggle(GameSession session = null, Action onOpenClanChat = null)
        {
            if (_isOpen) Close();
            else Open(session, onOpenClanChat);
        }

        public void OpenFactionConflictTab(GameSession session = null)
        {
            _noClanTab = NoClanTab.FactionConflict;
            _inClanTab = InClanTab.FactionWar;
            Open(session, _onOpenClanChatRequested);
        }

        private void HandleClanStateUpdated(ClanDetailState _)
        {
            if (_isOpen) RebuildView();
        }

        private void HandleDirectoryUpdated(IReadOnlyList<ClanSummary> _)
        {
            if (!_isOpen) return;
            if ((_service == null || !_service.CurrentClanState.InClan) && _noClanTab == NoClanTab.Browse)
                RebuildView();
            else if (_service != null && _service.CurrentClanState.InClan && _inClanTab == InClanTab.FactionWar)
                RebuildView();
        }

        private void HandleFactionConflictUpdated(FactionConflictOverview _)
        {
            if (_isOpen) RebuildView();
        }

        private void HandleClanWarsUpdated(IReadOnlyList<ClanWarInfo> _)
        {
            if (_isOpen && _service != null && _service.CurrentClanState.InClan && _inClanTab == InClanTab.FactionWar)
                RebuildView();
        }

        private void HandleLeaderboardUpdated(IReadOnlyList<ClanSummary> _)
        {
            if (!_isOpen) return;
            bool inClan = _service != null && _service.CurrentClanState.InClan;
            if ((!inClan && _noClanTab == NoClanTab.Ranking) || (inClan && _inClanTab == InClanTab.Ranking))
                RebuildView();
        }

        private void HandleActivityUpdated(IReadOnlyList<ClanActivityEntry> _)
        {
            if (_isOpen && _service != null && _service.CurrentClanState.InClan && _inClanTab == InClanTab.Overview)
                RebuildView();
        }

        private void ShowToast(string message, bool isError)
        {
            if (!_isOpen || _toastBar == null || string.IsNullOrEmpty(message)) return;
            _toastBar.text = message;
            _toastBar.EnableInClassList("pd-toast-bar--error", isError);
            _toastBar.style.display = DisplayStyle.Flex;
            _toastTimer = 4.2f;
        }

        private Texture2D LoadEmblemTexture(string emblemId)
        {
            string id = string.IsNullOrEmpty(emblemId) ? OnlineChatAndClanRules.DefaultEmblemId : emblemId;
            if (_emblemTexCache.TryGetValue(id, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(OnlineChatAndClanRules.GetEmblemResourcePath(id));
            _emblemTexCache[id] = tex;
            return tex;
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }

        private bool IsPt => LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

        private void EnsureUi()
        {
            if (_built && _scrim != null && _docGo != null) return;

            UguiEventSystemBootstrap.Ensure();
            _sheet = Resources.Load<StyleSheet>(StyleSheetResource);

            _docGo = new GameObject("ClanManagementModal_UIDoc");
            if (Application.isPlaying) DontDestroyOnLoad(_docGo);
            else if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(_docGo, gameObject.scene);

            _docGo.SetActive(false);
            _document = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null ? Instantiate(sharedPs) : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var def = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (def != null) _panelSettings.themeStyleSheet = def;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = ModalSortingOrder;
            _document.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("pd-social-root");
            if (_sheet != null) root.styleSheets.Add(_sheet);
            var globalChatSheet = GlobalCosmicChatTheme.LoadStyleSheet();
            if (globalChatSheet != null) root.styleSheets.Add(globalChatSheet);
            UIInputBlocker.RegisterPanelRoot(root);

            _scrim = new VisualElement { name = "ClanModalScrim", pickingMode = PickingMode.Position };
            _scrim.AddToClassList("pd-clan-scrim");
            _scrim.style.display = DisplayStyle.None;
            _scrim.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == _scrim && Time.frameCount > _openedFrame)
                    Close();
            });
            root.Add(_scrim);

            _window = new VisualElement { name = "ClanModalWindow" };
            _window.AddToClassList("pd-clan-window");
            _scrim.Add(_window);

            // Topbar
            var topbar = new VisualElement();
            topbar.AddToClassList("pd-clan-topbar");
            var titleCol = new VisualElement();
            var titleLbl = new Label(IsPt ? "QUARTEL-GENERAL DE CLÃS" : "CLAN HEADQUARTERS");
            titleLbl.AddToClassList("pd-clan-topbar-title");
            _topbarSub = new Label("");
            _topbarSub.AddToClassList("pd-clan-topbar-sub");
            titleCol.Add(titleLbl);
            titleCol.Add(_topbarSub);
            topbar.Add(titleCol);

            var closeBtn = new Button(Close) { text = IsPt ? "× FECHAR [ESC]" : "× CLOSE [ESC]" };
            closeBtn.AddToClassList("pd-btn-danger");
            topbar.Add(closeBtn);
            _window.Add(topbar);

            _navBar = new VisualElement();
            _navBar.AddToClassList("pd-clan-nav");
            _window.Add(_navBar);

            _body = new VisualElement();
            _body.AddToClassList("pd-clan-body");
            _window.Add(_body);

            _toastBar = new Label("");
            _toastBar.AddToClassList("pd-toast-bar");
            _toastBar.style.display = DisplayStyle.None;
            _window.Add(_toastBar);

            _built = true;
        }

        private void RebuildView()
        {
            if (!_built || _navBar == null || _body == null) return;
            bool pt = IsPt;
            var state = _service != null ? _service.CurrentClanState : new ClanDetailState();
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            string conn = (_service != null && _service.IsOnlineConnected)
                ? (pt ? $"ONLINE · {_service.OnlinePlayerCount} exploradores" : $"ONLINE · {_service.OnlinePlayerCount} explorers")
                : (pt ? "MODO LOCAL (sincroniza ao conectar na VPS)" : "LOCAL MODE (syncs when VPS online)");

            var pf = _service?.CurrentFactionOverview?.PlayerProfile;
            string facBadge = (pf != null && pf.HasPledged)
                ? $"   •   {FactionConflictRules.GetFactionDisplayName(pf.FactionId, pt)} ({pf.RankLabel})"
                : "";
            _topbarSub.text = $"{conn}{facBadge}   •   {(pt ? "Seus Soberanos" : "Your Sovereigns")}: {gold:N0}";

            _navBar.Clear();
            _body.Clear();

            if (!state.InClan || state.Clan == null)
            {
                BuildNoClanNav(state, pt);
                switch (_noClanTab)
                {
                    case NoClanTab.Browse: BuildBrowseClansBody(pt); break;
                    case NoClanTab.Create: BuildCreateClanBody(pt, gold); break;
                    case NoClanTab.Invites: BuildInvitesBody(state, pt); break;
                    case NoClanTab.FactionConflict: BuildFactionConflictAndWarsBody(state, pt, gold); break;
                    case NoClanTab.Ranking: BuildRankingBody(pt); break;
                }
            }
            else
            {
                BuildInClanHeroBanner(state, pt);
                BuildInClanNav(state, pt);
                switch (_inClanTab)
                {
                    case InClanTab.Overview: BuildInClanOverviewBody(state, pt, gold); break;
                    case InClanTab.Members: BuildInClanMembersBody(state, pt); break;
                    case InClanTab.FactionWar: BuildFactionConflictAndWarsBody(state, pt, gold); break;
                    case InClanTab.Ranking: BuildRankingBody(pt); break;
                    case InClanTab.Manage: BuildInClanManageBody(state, pt); break;
                }
            }
        }

        // =========================================================================
        // VISÃO SEM CLÃ (EXPLORAR · CRIAR · CONVITES · FACÇÕES · RANKING)
        // =========================================================================
        private void BuildNoClanNav(ClanDetailState state, bool pt)
        {
            int invCount = state.MyPendingInvites != null ? state.MyPendingInvites.Count : 0;
            AddNavButton(pt ? "EXPLORAR CLÃS" : "BROWSE CLANS", _noClanTab == NoClanTab.Browse, () =>
            {
                _noClanTab = NoClanTab.Browse;
                _service?.SearchClans(_searchQuery, factionId: _browseFactionFilter);
                RebuildView();
            });
            AddNavButton(pt ? $"FUNDAR CLÃ ({OnlineChatAndClanRules.ClanCreationCostSovereigns} SOB.)" : $"CREATE CLAN ({OnlineChatAndClanRules.ClanCreationCostSovereigns} SOV.)",
                _noClanTab == NoClanTab.Create, () => { _noClanTab = NoClanTab.Create; RebuildView(); });
            AddNavButton(pt ? $"CONVITES ({invCount})" : $"INVITES ({invCount})", _noClanTab == NoClanTab.Invites, () =>
            {
                _noClanTab = NoClanTab.Invites;
                _service?.RefreshMyClan();
                RebuildView();
            });
            AddNavButton(pt ? "⚔ CONFLITO DE FACÇÕES" : "⚔ FACTION CONFLICT", _noClanTab == NoClanTab.FactionConflict, () =>
            {
                _noClanTab = NoClanTab.FactionConflict;
                _service?.RefreshFactionConflict();
                RebuildView();
            });
            AddNavButton(pt ? "★ RANKING" : "★ RANKING", _noClanTab == NoClanTab.Ranking, () =>
            {
                _noClanTab = NoClanTab.Ranking;
                _service?.RefreshFactionConflict();
                _service?.RefreshClanLeaderboard();
                RebuildView();
            });
        }

        private void BuildBrowseClansBody(bool pt)
        {
            var searchRow = new VisualElement();
            searchRow.style.flexDirection = FlexDirection.Row;
            searchRow.style.alignItems = Align.Center;
            searchRow.style.marginBottom = 8;

            var searchField = new TextField { value = _searchQuery };
            searchField.AddToClassList("pd-chat-input");
            searchField.style.maxWidth = 340;
            searchField.RegisterValueChangedCallback(evt => _searchQuery = evt.newValue ?? "");
            searchRow.Add(searchField);

            var searchBtn = new Button(() => _service?.SearchClans(_searchQuery, factionId: _browseFactionFilter)) { text = pt ? "BUSCAR" : "SEARCH" };
            searchBtn.AddToClassList("pd-btn-cyan");
            searchBtn.style.marginRight = 8;
            searchRow.Add(searchBtn);

            var refreshBtn = new Button(() =>
            {
                _searchQuery = "";
                _browseFactionFilter = "";
                _service?.SearchClans("", factionId: "");
                RebuildView();
            }) { text = pt ? "ATUALIZAR" : "REFRESH" };
            refreshBtn.AddToClassList("pd-clan-nav-btn");
            searchRow.Add(refreshBtn);
            _body.Add(searchRow);

            // Filtro rápido por Facção Galáctica
            var facRow = new VisualElement();
            facRow.style.flexDirection = FlexDirection.Row;
            facRow.style.flexWrap = Wrap.Wrap;
            facRow.style.marginBottom = 10;

            var allBtn = new Button(() =>
            {
                _browseFactionFilter = "";
                _service?.SearchClans(_searchQuery, factionId: "");
                RebuildView();
            }) { text = pt ? "TODAS FACÇÕES" : "ALL FACTIONS" };
            allBtn.AddToClassList("pd-clan-nav-btn");
            if (string.IsNullOrEmpty(_browseFactionFilter)) allBtn.AddToClassList("pd-clan-nav-btn--active");
            allBtn.style.marginBottom = 4;
            facRow.Add(allBtn);

            for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
            {
                var f = FactionConflictRules.Factions[i];
                string capId = f.FactionId;
                var fb = new Button(() =>
                {
                    _browseFactionFilter = capId;
                    _service?.SearchClans(_searchQuery, factionId: capId);
                    RebuildView();
                }) { text = $"[{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}" };
                fb.AddToClassList("pd-clan-nav-btn");
                if (string.Equals(_browseFactionFilter, capId, StringComparison.OrdinalIgnoreCase))
                    fb.AddToClassList("pd-clan-nav-btn--active");
                fb.style.marginBottom = 4;
                facRow.Add(fb);
            }
            _body.Add(facRow);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            _body.Add(scroll);

            var list = _service?.BrowsedClans;
            if (list == null || list.Count == 0)
            {
                var empty = new Label(pt ? "Nenhum Clã encontrado. Seja o primeiro a fundar um Clã na aba FUNDAR CLÃ!" : "No clans found. Found the first clan in CREATE CLAN!");
                empty.style.color = new Color(0.75f, 0.85f, 0.96f);
                empty.style.fontSize = 14;
                empty.style.marginTop = 24;
                scroll.Add(empty);
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                var card = new VisualElement();
                card.AddToClassList("pd-clan-card");
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.justifyContent = Justify.SpaceBetween;
                Color accent = ParseHex(c.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                card.style.borderLeftWidth = 4;
                card.style.borderLeftColor = accent;

                var left = new VisualElement();
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                left.style.flexShrink = 1;

                var crest = new VisualElement();
                crest.style.width = 56;
                crest.style.height = 56;
                crest.style.minWidth = 56;
                crest.style.marginRight = 12;
                crest.style.backgroundImage = new StyleBackground(LoadEmblemTexture(c.EmblemId));
                crest.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                left.Add(crest);

                var info = new VisualElement();
                info.style.flexShrink = 1;

                var headRow = new VisualElement();
                headRow.style.flexDirection = FlexDirection.Row;
                headRow.style.alignItems = Align.Center;
                headRow.style.flexWrap = Wrap.Wrap;

                var head = new Label($"[{c.Tag}]  {c.Name}   •   NV. {c.Level}");
                head.style.fontSize = 15;
                head.style.unityFontStyleAndWeight = FontStyle.Bold;
                head.style.color = accent;
                head.style.marginRight = 8;
                headRow.Add(head);
                headRow.Add(CreateFactionPill(c.FactionId, pt));
                info.Add(headRow);

                var meta = new Label(
                    $"{(pt ? "Membros" : "Members")}: {c.MemberCount}/{c.MaxMembers} ({c.OnlineCount} online)   •   " +
                    $"{OnlineChatAndClanRules.GetRecruitmentLabel(c.RecruitmentMode, pt)}   •   " +
                    $"⚔ {c.WarPoints:N0} pts ({c.WarWins}V/{c.WarLosses}D · {c.TerritoriesHeld} {(pt ? "setor" : "sector")}{(c.TerritoriesHeld == 1 ? "" : "es")})");
                meta.style.fontSize = 11;
                meta.style.color = new Color(0.78f, 0.88f, 0.96f);
                meta.style.whiteSpace = WhiteSpace.Normal;
                info.Add(meta);

                if (!string.IsNullOrEmpty(c.Description))
                {
                    var desc = new Label(c.Description);
                    desc.style.fontSize = 12;
                    desc.style.color = new Color(0.92f, 0.95f, 1f);
                    desc.style.marginTop = 3;
                    desc.style.whiteSpace = WhiteSpace.Normal;
                    info.Add(desc);
                }
                left.Add(info);
                card.Add(left);

                string clanIdCapture = c.ClanId;
                var actionBtn = new Button(() => _service?.JoinClan(clanIdCapture))
                {
                    text = c.RecruitmentMode == ClanRecruitmentMode.Open
                        ? (pt ? "ENTRAR" : "JOIN")
                        : (c.RecruitmentMode == ClanRecruitmentMode.Approval ? (pt ? "SOLICITAR" : "REQUEST") : (pt ? "SÓ CONVITE" : "INVITE ONLY"))
                };
                actionBtn.SetEnabled(c.RecruitmentMode != ClanRecruitmentMode.InviteOnly && c.MemberCount < c.MaxMembers);
                actionBtn.AddToClassList(c.RecruitmentMode == ClanRecruitmentMode.Open ? "pd-btn-primary" : "pd-btn-cyan");
                card.Add(actionBtn);

                scroll.Add(card);
            }
        }

        private void BuildCreateClanBody(bool pt, int gold)
        {
            var split = new VisualElement();
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            _body.Add(split);

            // Coluna esquerda: formulário
            var left = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            left.style.flexGrow = 1;
            left.style.marginRight = 16;
            split.Add(left);

            var formCard = new VisualElement();
            formCard.AddToClassList("pd-clan-card");
            left.Add(formCard);

            // Nome + TAG
            var nameLbl = new Label(pt ? "NOME DO CLÃ (3–28 caracteres)" : "CLAN NAME (3–28 chars)");
            nameLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(nameLbl);
            var nameField = new TextField { value = _createName, maxLength = OnlineChatAndClanRules.MaxClanNameLength };
            nameField.AddToClassList("pd-chat-input");
            nameField.style.marginBottom = 10;
            formCard.Add(nameField);

            var tagLbl = new Label(pt ? "TAG DO CLÃ (2–5 letras/números, ex.: ANU)" : "CLAN TAG (2–5 letters/digits, e.g. ANU)");
            tagLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(tagLbl);
            var tagField = new TextField { value = _createTag, maxLength = OnlineChatAndClanRules.MaxClanTagLength };
            tagField.AddToClassList("pd-chat-input");
            tagField.style.maxWidth = 180;
            tagField.style.marginBottom = 10;
            formCard.Add(tagField);

            var descLbl = new Label(pt ? "DESCRIÇÃO / LEMA DO CLÃ" : "CLAN DESCRIPTION / MOTTO");
            descLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(descLbl);
            var descField = new TextField { value = _createDesc, maxLength = OnlineChatAndClanRules.MaxDescriptionLength };
            descField.AddToClassList("pd-chat-input");
            descField.style.marginBottom = 12;
            formCard.Add(descField);

            // Facção Galáctica do Clã
            var facLbl = new Label(pt ? "FACÇÃO GALÁCTICA DO CLÃ (+25% SINERGIA NO CONFLITO)" : "CLAN GALACTIC FACTION (+25% WAR SYNERGY)");
            facLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(facLbl);
            var facRow = new VisualElement();
            facRow.style.flexDirection = FlexDirection.Row;
            facRow.style.flexWrap = Wrap.Wrap;
            facRow.style.marginBottom = 12;
            for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
            {
                var f = FactionConflictRules.Factions[i];
                string capId = f.FactionId;
                var fb = new Button(() => { _createFactionId = capId; RebuildView(); })
                {
                    text = $"[{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}"
                };
                fb.AddToClassList("pd-clan-nav-btn");
                fb.style.marginBottom = 6;
                if (string.Equals(_createFactionId, capId, StringComparison.OrdinalIgnoreCase))
                {
                    fb.AddToClassList("pd-clan-nav-btn--active");
                    SetBorderColor(fb, ParseHex(f.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan));
                }
                facRow.Add(fb);
            }
            formCard.Add(facRow);

            // Recrutamento
            var recLbl = new Label(pt ? "MODO DE RECRUTAMENTO" : "RECRUITMENT MODE");
            recLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(recLbl);
            var recRow = new VisualElement();
            recRow.style.flexDirection = FlexDirection.Row;
            recRow.style.marginBottom = 12;
            foreach (ClanRecruitmentMode mode in Enum.GetValues(typeof(ClanRecruitmentMode)))
            {
                ClanRecruitmentMode cap = mode;
                var b = new Button(() => { _createRecruitMode = cap; RebuildView(); })
                {
                    text = OnlineChatAndClanRules.GetRecruitmentLabel(mode, pt)
                };
                b.AddToClassList("pd-clan-nav-btn");
                if (_createRecruitMode == mode) b.AddToClassList("pd-clan-nav-btn--active");
                recRow.Add(b);
            }
            formCard.Add(recRow);

            // 4 Brasões Cósmicos AAA
            var embLbl = new Label(pt ? "BRASÃO CÓSMICO DO CLÃ" : "COSMIC CLAN CREST");
            embLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(embLbl);
            var embRow = new VisualElement();
            embRow.style.flexDirection = FlexDirection.Row;
            embRow.style.marginBottom = 12;
            for (int i = 0; i < OnlineChatAndClanRules.EmblemCatalog.Length; i++)
            {
                var opt = OnlineChatAndClanRules.EmblemCatalog[i];
                var btn = new Button(() => { _createEmblemId = opt.Id; RebuildView(); });
                btn.AddToClassList("pd-clan-emblem-choice");
                if (_createEmblemId == opt.Id) btn.AddToClassList("pd-clan-emblem-choice--selected");
                var img = new VisualElement();
                img.style.width = 60;
                img.style.height = 60;
                img.style.backgroundImage = new StyleBackground(LoadEmblemTexture(opt.Id));
                img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                btn.Add(img);
                embRow.Add(btn);
            }
            formCard.Add(embRow);

            // Cores do estandarte
            var colLbl = new Label(pt ? "COR DO ESTANDARTE" : "BANNER ACCENT COLOR");
            colLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(colLbl);
            var colRow = new VisualElement();
            colRow.style.flexDirection = FlexDirection.Row;
            for (int i = 0; i < OnlineChatAndClanRules.BannerAccentPalette.Length; i++)
            {
                string hex = OnlineChatAndClanRules.BannerAccentPalette[i];
                var sw = new Button(() => { _createAccentHex = hex; RebuildView(); });
                sw.AddToClassList("pd-clan-color-swatch");
                if (string.Equals(_createAccentHex, hex, StringComparison.OrdinalIgnoreCase))
                    sw.AddToClassList("pd-clan-color-swatch--selected");
                sw.style.backgroundColor = ParseHex(hex, GlobalCosmicChatTheme.HeroAccentCyan);
                colRow.Add(sw);
            }
            formCard.Add(colRow);

            // Coluna direita: Prévia ao vivo do estandarte + CTA Fundar Clã
            var right = new VisualElement();
            right.style.width = 360;
            right.style.minWidth = 340;
            split.Add(right);

            var previewCard = new VisualElement();
            previewCard.AddToClassList("pd-clan-card");
            previewCard.style.alignItems = Align.Center;
            Color accent = ParseHex(_createAccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
            SetBorderColor(previewCard, accent);
            SetBorderWidth(previewCard, 2f);

            var prevHeader = new Label(pt ? "PRÉVIA DO ESTANDARTE" : "BANNER PREVIEW");
            prevHeader.AddToClassList("pd-clan-card-title");
            previewCard.Add(prevHeader);

            var prevCrest = new VisualElement();
            prevCrest.style.width = 148;
            prevCrest.style.height = 148;
            prevCrest.style.marginTop = 8;
            prevCrest.style.marginBottom = 10;
            prevCrest.style.backgroundImage = new StyleBackground(LoadEmblemTexture(_createEmblemId));
            prevCrest.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            previewCard.Add(prevCrest);

            var prevNameLbl = new Label(FormatPreviewTitle(_createTag, _createName, pt));
            prevNameLbl.style.fontSize = 18;
            prevNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            prevNameLbl.style.color = accent;
            prevNameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            previewCard.Add(prevNameLbl);

            var prevFacPill = CreateFactionPill(_createFactionId, pt);
            prevFacPill.style.marginTop = 6;
            previewCard.Add(prevFacPill);

            var prevDescLbl = new Label(string.IsNullOrWhiteSpace(_createDesc)
                ? (pt ? "Seu lema cósmico aparecerá aqui." : "Your cosmic motto will appear here.")
                : _createDesc);
            prevDescLbl.style.fontSize = 12;
            prevDescLbl.style.color = new Color(0.84f, 0.90f, 0.98f);
            prevDescLbl.style.marginTop = 6;
            prevDescLbl.style.marginBottom = 14;
            prevDescLbl.style.whiteSpace = WhiteSpace.Normal;
            prevDescLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            previewCard.Add(prevDescLbl);

            nameField.RegisterValueChangedCallback(evt =>
            {
                _createName = evt.newValue ?? "";
                prevNameLbl.text = FormatPreviewTitle(_createTag, _createName, pt);
            });
            tagField.RegisterValueChangedCallback(evt =>
            {
                _createTag = (evt.newValue ?? "").ToUpperInvariant();
                prevNameLbl.text = FormatPreviewTitle(_createTag, _createName, pt);
            });
            descField.RegisterValueChangedCallback(evt =>
            {
                _createDesc = evt.newValue ?? "";
                prevDescLbl.text = string.IsNullOrWhiteSpace(_createDesc)
                    ? (pt ? "Seu lema cósmico aparecerá aqui." : "Your cosmic motto will appear here.")
                    : _createDesc;
            });

            var costLbl = new Label(pt
                ? $"Custo de Fundação: {OnlineChatAndClanRules.ClanCreationCostSovereigns} Soberanos"
                : $"Foundation Cost: {OnlineChatAndClanRules.ClanCreationCostSovereigns} Sovereigns");
            costLbl.style.fontSize = 12;
            costLbl.style.color = gold >= OnlineChatAndClanRules.ClanCreationCostSovereigns
                ? new Color(1f, 0.86f, 0.44f)
                : new Color(1f, 0.44f, 0.48f);
            costLbl.style.marginBottom = 12;
            previewCard.Add(costLbl);

            var createBtn = new Button(() =>
            {
                _service?.CreateClan(_createName, _createTag, _createEmblemId, _createAccentHex, _createDesc, _createRecruitMode, null, _createFactionId);
            })
            {
                text = pt ? "FUNDAR CLÃ" : "FOUND CLAN"
            };
            createBtn.AddToClassList("pd-btn-primary");
            createBtn.style.width = Length.Percent(100);
            previewCard.Add(createBtn);

            right.Add(previewCard);
        }

        private static string FormatPreviewTitle(string tag, string name, bool pt)
        {
            string t = string.IsNullOrWhiteSpace(tag) ? "TAG" : tag.Trim().ToUpperInvariant();
            string n = string.IsNullOrWhiteSpace(name) ? (pt ? "Nome do Clã" : "Clan Name") : name.Trim();
            return $"[{t}]  {n}";
        }

        private void BuildInvitesBody(ClanDetailState state, bool pt)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            _body.Add(scroll);

            if (state.MyPendingInvites == null || state.MyPendingInvites.Count == 0)
            {
                var empty = new Label(pt ? "Você não possui convites de Clã pendentes no momento." : "You have no pending clan invites right now.");
                empty.style.color = new Color(0.76f, 0.86f, 0.96f);
                empty.style.fontSize = 14;
                empty.style.marginTop = 24;
                scroll.Add(empty);
                return;
            }

            for (int i = 0; i < state.MyPendingInvites.Count; i++)
            {
                var inv = state.MyPendingInvites[i];
                long invId = inv.InviteId;
                var card = new VisualElement();
                card.AddToClassList("pd-clan-card");
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.justifyContent = Justify.SpaceBetween;

                var info = new Label($"[{inv.ClanTag}] {inv.ClanName} (Nv. {inv.ClanLevel})  •  {(pt ? "Convidado por" : "Invited by")}: {inv.InvitedByName}");
                info.style.color = Color.white;
                info.style.fontSize = 14;
                info.style.whiteSpace = WhiteSpace.Normal;
                info.style.flexShrink = 1;
                card.Add(info);

                var btns = new VisualElement();
                btns.style.flexDirection = FlexDirection.Row;
                btns.style.flexShrink = 0;
                var accept = new Button(() => _service?.RespondInvite(invId, true)) { text = pt ? "ACEITAR" : "ACCEPT" };
                accept.AddToClassList("pd-btn-primary");
                accept.style.marginRight = 8;
                var decline = new Button(() => _service?.RespondInvite(invId, false)) { text = pt ? "RECUSAR" : "DECLINE" };
                decline.AddToClassList("pd-btn-danger");
                btns.Add(accept);
                btns.Add(decline);
                card.Add(btns);
                scroll.Add(card);
            }
        }

        // =========================================================================
        // VISÃO DENTRO DO CLÃ (BANNER · VISÃO GERAL · MEMBROS · GESTÃO)
        // =========================================================================
        private void BuildInClanHeroBanner(ClanDetailState state, bool pt)
        {
            var c = state.Clan;
            Color accent = ParseHex(c.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);

            var banner = new VisualElement();
            banner.AddToClassList("pd-clan-hero-banner");
            SetBorderColor(banner, accent);

            var crestBox = new VisualElement();
            crestBox.AddToClassList("pd-clan-crest-box");
            SetBorderColor(crestBox, accent);
            var crestImg = new VisualElement();
            crestImg.AddToClassList("pd-clan-crest-img");
            crestImg.style.backgroundImage = new StyleBackground(LoadEmblemTexture(c.EmblemId));
            crestBox.Add(crestImg);
            banner.Add(crestBox);

            var center = new VisualElement();
            center.style.flexGrow = 1;
            center.style.flexShrink = 1;

            var nameRow = new VisualElement();
            nameRow.style.flexDirection = FlexDirection.Row;
            nameRow.style.alignItems = Align.Center;
            nameRow.style.flexWrap = Wrap.Wrap;

            var nameLbl = new Label($"[{c.Tag}]  {c.Name}");
            nameLbl.style.fontSize = 22;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = accent;
            nameLbl.style.marginRight = 10;
            nameRow.Add(nameLbl);
            nameRow.Add(CreateFactionPill(c.FactionId, pt));
            center.Add(nameRow);

            var statsLbl = new Label(
                $"{(pt ? "NÍVEL" : "LEVEL")} {c.Level}   •   {(pt ? "MEMBROS" : "MEMBERS")}: {c.MemberCount}/{c.MaxMembers} ({c.OnlineCount} online)   •   " +
                $"{(pt ? "COFRE" : "TREASURY")}: {c.TreasurySovereigns:N0} {(pt ? "Sob." : "Sov.")}   •   " +
                $"⚔ {c.WarPoints:N0} pts ({c.WarWins}V/{c.WarLosses}D · {c.TerritoriesHeld} {(pt ? "setor" : "sector")}{(c.TerritoriesHeld == 1 ? "" : "es")})   •   " +
                $"{(pt ? "Patente" : "Rank")}: {OnlineChatAndClanRules.GetRoleLabel(state.MyRole, pt)}");
            statsLbl.style.fontSize = 11.5f;
            statsLbl.style.color = new Color(0.86f, 0.93f, 1f);
            statsLbl.style.marginTop = 2;
            statsLbl.style.whiteSpace = WhiteSpace.Normal;
            center.Add(statsLbl);

            float prog01 = OnlineChatAndClanRules.ComputeLevelProgress01(c.Level, c.Xp);
            var xpTrack = new VisualElement();
            xpTrack.AddToClassList("pd-clan-xp-track");
            var xpFill = new VisualElement();
            xpFill.AddToClassList("pd-clan-xp-fill");
            xpFill.style.width = Length.Percent(Mathf.Clamp(prog01 * 100f, 2f, 100f));
            xpFill.style.backgroundColor = accent;
            xpTrack.Add(xpFill);
            center.Add(xpTrack);

            var xpLbl = new Label($"XP DO CLÃ: {c.Xp:N0}   ({Mathf.RoundToInt(prog01 * 100f)}% -> NV. {Math.Min(OnlineChatAndClanRules.MaxClanLevel, c.Level + 1)})");
            xpLbl.style.fontSize = 11;
            xpLbl.style.color = new Color(0.72f, 0.88f, 0.98f);
            center.Add(xpLbl);

            banner.Add(center);

            var chatBtn = new Button(() =>
            {
                Close();
                _onOpenClanChatRequested?.Invoke();
            })
            {
                text = pt ? "CHAT DO CLÃ" : "CLAN CHAT"
            };
            chatBtn.AddToClassList("pd-btn-cyan");
            chatBtn.style.flexShrink = 0;
            banner.Add(chatBtn);

            _body.Add(banner);
        }

        private void BuildInClanNav(ClanDetailState state, bool pt)
        {
            int reqCount = state.PendingRequests != null ? state.PendingRequests.Count : 0;
            int openWars = 0;
            if (_service?.ClanWars != null)
            {
                for (int i = 0; i < _service.ClanWars.Count; i++)
                    if (_service.ClanWars[i].Status == ClanWarStatus.Active || _service.ClanWars[i].Status == ClanWarStatus.Pending)
                        openWars++;
            }

            AddNavButton(pt ? "VISÃO GERAL & COFRE" : "OVERVIEW & TREASURY", _inClanTab == InClanTab.Overview, () =>
            {
                _inClanTab = InClanTab.Overview;
                _service?.RefreshClanActivity();
                RebuildView();
            });
            AddNavButton(pt ? $"MEMBROS ({state.Members.Count}/{state.Clan.MaxMembers})" : $"MEMBERS ({state.Members.Count}/{state.Clan.MaxMembers})",
                _inClanTab == InClanTab.Members, () => { _inClanTab = InClanTab.Members; RebuildView(); });
            AddNavButton(pt ? $"⚔ GUERRAS & FACÇÕES{(openWars > 0 ? $" ({openWars})" : "")}" : $"⚔ WARS & FACTIONS{(openWars > 0 ? $" ({openWars})" : "")}",
                _inClanTab == InClanTab.FactionWar, () =>
                {
                    _inClanTab = InClanTab.FactionWar;
                    _service?.RefreshFactionConflict();
                    _service?.RefreshClanWars();
                    _service?.SearchClans("");
                    RebuildView();
                });
            AddNavButton(pt ? "★ RANKING" : "★ RANKING", _inClanTab == InClanTab.Ranking, () =>
            {
                _inClanTab = InClanTab.Ranking;
                _service?.RefreshFactionConflict();
                _service?.RefreshClanLeaderboard();
                RebuildView();
            });
            AddNavButton(pt ? $"GESTÃO{(reqCount > 0 ? $" ({reqCount})" : "")}" : $"MANAGE{(reqCount > 0 ? $" ({reqCount})" : "")}",
                _inClanTab == InClanTab.Manage, () => { _inClanTab = InClanTab.Manage; RebuildView(); });
        }

        private void BuildInClanOverviewBody(ClanDetailState state, bool pt, int gold)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            _body.Add(scroll);

            // MOTD & Descrição
            var motdCard = new VisualElement();
            motdCard.AddToClassList("pd-clan-card");
            var motdTitle = new Label(pt ? "MENSAGEM DO DIA (MOTD)" : "MESSAGE OF THE DAY (MOTD)");
            motdTitle.AddToClassList("pd-clan-card-title");
            motdCard.Add(motdTitle);
            var motdBody = new Label(string.IsNullOrEmpty(state.Clan.Motd) ? (pt ? "Sem aviso definido." : "No announcement set.") : state.Clan.Motd);
            motdBody.style.fontSize = 14;
            motdBody.style.color = new Color(1f, 0.94f, 0.76f);
            motdBody.style.whiteSpace = WhiteSpace.Normal;
            motdCard.Add(motdBody);
            if (!string.IsNullOrEmpty(state.Clan.Description))
            {
                var descLbl = new Label(state.Clan.Description);
                descLbl.style.fontSize = 12;
                descLbl.style.color = new Color(0.82f, 0.89f, 0.97f);
                descLbl.style.marginTop = 6;
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                motdCard.Add(descLbl);
            }
            scroll.Add(motdCard);

            // Cofre & Doação de Soberanos
            var donateCard = new VisualElement();
            donateCard.AddToClassList("pd-clan-card");
            var donateTitle = new Label(pt ? "COFRE DO CLÃ & DOAÇÃO DE SOBERANOS (EVOLUI O NÍVEL DO CLÃ)" : "CLAN TREASURY & DONATIONS (LEVELS UP CLAN)");
            donateTitle.AddToClassList("pd-clan-card-title");
            donateCard.Add(donateTitle);

            var donateSub = new Label(pt
                ? $"Cada 1 Soberano doado concede +1 XP para o Clã e aumenta sua Contribuição. Seu saldo: {gold:N0} Soberanos."
                : $"Every 1 Sovereign donated grants +1 Clan XP and boosts your Contribution. Your balance: {gold:N0} Sovereigns.");
            donateSub.style.fontSize = 12;
            donateSub.style.color = new Color(0.86f, 0.92f, 0.98f);
            donateSub.style.whiteSpace = WhiteSpace.Normal;
            donateSub.style.marginBottom = 8;
            donateCard.Add(donateSub);

            var donateRow = new VisualElement();
            donateRow.style.flexDirection = FlexDirection.Row;
            int[] amounts = { 100, 500, 1000, 5000 };
            for (int i = 0; i < amounts.Length; i++)
            {
                int amt = amounts[i];
                var btn = new Button(() => _service?.DonateToClan(amt)) { text = $"+ {amt:N0} SOB." };
                btn.AddToClassList("pd-btn-primary");
                btn.style.marginRight = 8;
                donateRow.Add(btn);
            }
            donateCard.Add(donateRow);
            scroll.Add(donateCard);

            // Benefícios Passivos do Clã
            var perksCard = new VisualElement();
            perksCard.AddToClassList("pd-clan-card");
            var perksTitle = new Label(pt ? "BENEFÍCIOS PASSIVOS DO CLÃ" : "PASSIVE CLAN PERKS");
            perksTitle.AddToClassList("pd-clan-card-title");
            perksCard.Add(perksTitle);

            for (int i = 0; i < OnlineChatAndClanRules.ClanPerks.Length; i++)
            {
                var p = OnlineChatAndClanRules.ClanPerks[i];
                bool unlocked = state.Clan.Level >= p.RequiredLevel;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.paddingLeft = 10;
                row.style.paddingRight = 10;
                row.style.paddingTop = 6;
                row.style.paddingBottom = 6;
                row.style.marginBottom = 5;
                row.style.borderTopLeftRadius = 6;
                row.style.borderTopRightRadius = 6;
                row.style.borderBottomLeftRadius = 6;
                row.style.borderBottomRightRadius = 6;
                row.style.backgroundColor = unlocked ? new Color(0.06f, 0.22f, 0.18f, 0.72f) : new Color(0.08f, 0.10f, 0.16f, 0.72f);

                var leftCol = new VisualElement();
                leftCol.style.flexShrink = 1;
                string statusTag = unlocked ? (pt ? "[ATIVO]" : "[ACTIVE]") : (pt ? "[BLOQ.]" : "[LOCKED]");
                var t = new Label($"{statusTag}  [NV. {p.RequiredLevel}]  {(pt ? p.TitlePt : p.TitleEn)}");
                t.style.fontSize = 13;
                t.style.unityFontStyleAndWeight = FontStyle.Bold;
                t.style.color = unlocked ? new Color(0.56f, 1f, 0.78f) : new Color(0.65f, 0.72f, 0.82f);
                var d = new Label(pt ? p.DescriptionPt : p.DescriptionEn);
                d.style.fontSize = 11.5f;
                d.style.color = new Color(0.84f, 0.90f, 0.96f);
                d.style.whiteSpace = WhiteSpace.Normal;
                leftCol.Add(t);
                leftCol.Add(d);
                row.Add(leftCol);

                var badge = new Label(p.BonusBadge);
                badge.style.fontSize = 12;
                badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                badge.style.color = unlocked ? new Color(1f, 0.86f, 0.44f) : new Color(0.56f, 0.62f, 0.72f);
                badge.style.flexShrink = 0;
                badge.style.marginLeft = 12;
                row.Add(badge);

                perksCard.Add(row);
            }
            scroll.Add(perksCard);

            // Registro de Atividades Recentes do Clã
            var actCard = new VisualElement();
            actCard.AddToClassList("pd-clan-card");
            var actTitle = new Label(pt ? "ATIVIDADE RECENTE DO CLÃ" : "RECENT CLAN ACTIVITY");
            actTitle.AddToClassList("pd-clan-card-title");
            actCard.Add(actTitle);

            var acts = _service?.ClanActivityLog;
            if (acts == null || acts.Count == 0)
            {
                var none = new Label(pt ? "Nenhuma atividade registrada ainda." : "No recent activity logged yet.");
                none.style.fontSize = 12;
                none.style.color = new Color(0.74f, 0.84f, 0.94f);
                actCard.Add(none);
            }
            else
            {
                int count = Math.Min(10, acts.Count);
                for (int i = 0; i < count; i++)
                {
                    var a = acts[i];
                    var aRow = new VisualElement();
                    aRow.AddToClassList("pd-activity-row");
                    var aTxt = new Label($"{a.ActorName}: {a.Summary}");
                    aTxt.style.fontSize = 11.5f;
                    aTxt.style.color = new Color(0.90f, 0.95f, 1f);
                    aTxt.style.whiteSpace = WhiteSpace.Normal;
                    aTxt.style.flexShrink = 1;
                    var aTime = new Label(OnlineChatAndClanRules.FormatTimestampHm(a.CreatedAtUtc));
                    aTime.style.fontSize = 10.5f;
                    aTime.style.color = new Color(0.62f, 0.76f, 0.90f);
                    aTime.style.flexShrink = 0;
                    aTime.style.marginLeft = 10;
                    aRow.Add(aTxt);
                    aRow.Add(aTime);
                    actCard.Add(aRow);
                }
            }
            scroll.Add(actCard);
        }

        private void BuildInClanMembersBody(ClanDetailState state, bool pt)
        {
            // Convidar jogador (Líder / Oficial)
            if (OnlineChatAndClanRules.CanInvite(state.MyRole))
            {
                var invRow = new VisualElement();
                invRow.style.flexDirection = FlexDirection.Row;
                invRow.style.alignItems = Align.Center;
                invRow.style.marginBottom = 10;

                var invField = new TextField { value = _inviteUsername };
                invField.AddToClassList("pd-chat-input");
                invField.style.maxWidth = 320;
                invField.style.marginRight = 8;
                invField.RegisterValueChangedCallback(evt => _inviteUsername = evt.newValue ?? "");
                invRow.Add(invField);

                var invBtn = new Button(() =>
                {
                    if (!string.IsNullOrWhiteSpace(_inviteUsername))
                    {
                        _service?.InvitePlayer(_inviteUsername);
                        _inviteUsername = "";
                        RebuildView();
                    }
                })
                { text = pt ? "+ CONVIDAR JOGADOR" : "+ INVITE PLAYER" };
                invBtn.AddToClassList("pd-btn-primary");
                invRow.Add(invBtn);
                _body.Add(invRow);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            _body.Add(scroll);

            string selfId = _service != null ? _service.CurrentAccountId : "";
            for (int i = 0; i < state.Members.Count; i++)
            {
                var m = state.Members[i];
                bool isSelf = string.Equals(m.AccountId, selfId, StringComparison.Ordinal);

                var row = new VisualElement();
                row.AddToClassList("pd-clan-card");
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.marginBottom = 6;

                var left = new VisualElement();
                left.style.flexShrink = 1;
                string onlineTag = m.IsOnline ? "● ONLINE" : "○ OFFLINE";
                var head = new Label($"[{OnlineChatAndClanRules.GetRoleLabel(m.Role, pt)}]  {m.HeroName}  (Nv. {m.HeroLevel})   {onlineTag}");
                head.style.fontSize = 13;
                head.style.unityFontStyleAndWeight = FontStyle.Bold;
                head.style.color = m.IsOnline ? new Color(0.92f, 0.98f, 1f) : new Color(0.62f, 0.68f, 0.78f);
                left.Add(head);

                var sub = new Label($"{(pt ? "Poder" : "Power")}: {m.PowerScore:N0}   •   {(pt ? "Contribuição" : "Contribution")}: {m.ContributionXp:N0} XP   •   {(pt ? "Doou" : "Donated")}: {m.DonatedSovereigns:N0} Sob.");
                sub.style.fontSize = 11.5f;
                sub.style.color = new Color(0.74f, 0.84f, 0.94f);
                left.Add(sub);
                row.Add(left);

                if (!isSelf)
                {
                    var actions = new VisualElement();
                    actions.style.flexDirection = FlexDirection.Row;
                    actions.style.flexShrink = 0;
                    string targetId = m.AccountId;

                    if (OnlineChatAndClanRules.CanManageRoles(state.MyRole))
                    {
                        if (m.Role < ClanRole.Officer)
                        {
                            ClanRole nextRole = m.Role == ClanRole.Member ? ClanRole.Veteran : ClanRole.Officer;
                            var prom = new Button(() => _service?.SetMemberRole(targetId, nextRole)) { text = "▲" };
                            prom.AddToClassList("pd-btn-cyan");
                            prom.style.marginRight = 4;
                            actions.Add(prom);
                        }
                        if (m.Role > ClanRole.Member)
                        {
                            ClanRole prevRole = m.Role == ClanRole.Officer ? ClanRole.Veteran : ClanRole.Member;
                            var dem = new Button(() => _service?.SetMemberRole(targetId, prevRole)) { text = "▼" };
                            dem.AddToClassList("pd-clan-nav-btn");
                            dem.style.marginRight = 4;
                            actions.Add(dem);
                        }
                        var lead = new Button(() => _service?.SetMemberRole(targetId, ClanRole.Leader)) { text = pt ? "LÍDER" : "LEAD" };
                        lead.AddToClassList("pd-btn-primary");
                        lead.style.marginRight = 4;
                        actions.Add(lead);
                    }

                    if (OnlineChatAndClanRules.CanKick(state.MyRole, m.Role))
                    {
                        var kick = new Button(() => _service?.KickMember(targetId)) { text = pt ? "EXPULSAR" : "KICK" };
                        kick.AddToClassList("pd-btn-danger");
                        actions.Add(kick);
                    }
                    row.Add(actions);
                }

                scroll.Add(row);
            }
        }

        private void BuildInClanManageBody(ClanDetailState state, bool pt)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            _body.Add(scroll);

            // Solicitações pendentes (Líder / Oficial)
            if (OnlineChatAndClanRules.CanApproveRequests(state.MyRole))
            {
                var reqCard = new VisualElement();
                reqCard.AddToClassList("pd-clan-card");
                var reqTitle = new Label(pt ? $"SOLICITAÇÕES PENDENTES ({state.PendingRequests.Count})" : $"PENDING REQUESTS ({state.PendingRequests.Count})");
                reqTitle.AddToClassList("pd-clan-card-title");
                reqCard.Add(reqTitle);

                if (state.PendingRequests.Count == 0)
                {
                    var none = new Label(pt ? "Nenhuma solicitação de entrada pendente." : "No pending join requests.");
                    none.style.fontSize = 12;
                    none.style.color = new Color(0.75f, 0.84f, 0.94f);
                    reqCard.Add(none);
                }
                else
                {
                    for (int i = 0; i < state.PendingRequests.Count; i++)
                    {
                        var rq = state.PendingRequests[i];
                        long rid = rq.RequestId;
                        var rRow = new VisualElement();
                        rRow.style.flexDirection = FlexDirection.Row;
                        rRow.style.alignItems = Align.Center;
                        rRow.style.justifyContent = Justify.SpaceBetween;
                        rRow.style.marginBottom = 6;
                        var lbl = new Label($"{rq.HeroName} (Nv. {rq.HeroLevel})  {(string.IsNullOrEmpty(rq.Note) ? "" : "— " + rq.Note)}");
                        lbl.style.color = Color.white;
                        rRow.Add(lbl);

                        var bRow = new VisualElement();
                        bRow.style.flexDirection = FlexDirection.Row;
                        var app = new Button(() => _service?.RespondJoinRequest(rid, true)) { text = pt ? "APROVAR" : "APPROVE" };
                        app.AddToClassList("pd-btn-primary");
                        app.style.marginRight = 6;
                        var rej = new Button(() => _service?.RespondJoinRequest(rid, false)) { text = pt ? "RECUSAR" : "REJECT" };
                        rej.AddToClassList("pd-btn-danger");
                        bRow.Add(app);
                        bRow.Add(rej);
                        rRow.Add(bRow);
                        reqCard.Add(rRow);
                    }
                }
                scroll.Add(reqCard);
            }

            // Editar Configurações (Líder / Oficial)
            if (OnlineChatAndClanRules.CanEditSettings(state.MyRole))
            {
                var setCard = new VisualElement();
                setCard.AddToClassList("pd-clan-card");
                var setTitle = new Label(pt ? "EDITAR IDENTIDADE & AVISOS DO CLÃ" : "EDIT CLAN IDENTITY & SETTINGS");
                setTitle.AddToClassList("pd-clan-card-title");
                setCard.Add(setTitle);

                string editMotd = state.Clan.Motd ?? "";
                string editDesc = state.Clan.Description ?? "";
                ClanRecruitmentMode editMode = state.Clan.RecruitmentMode;

                var motdField = new TextField(pt ? "MOTD" : "MOTD") { value = editMotd, maxLength = OnlineChatAndClanRules.MaxMotdLength };
                motdField.AddToClassList("pd-chat-input");
                motdField.style.marginBottom = 8;
                motdField.RegisterValueChangedCallback(evt => editMotd = evt.newValue ?? "");
                setCard.Add(motdField);

                var descField = new TextField(pt ? "Descrição" : "Description") { value = editDesc, maxLength = OnlineChatAndClanRules.MaxDescriptionLength };
                descField.AddToClassList("pd-chat-input");
                descField.style.marginBottom = 8;
                descField.RegisterValueChangedCallback(evt => editDesc = evt.newValue ?? "");
                setCard.Add(descField);

                var recRow = new VisualElement();
                recRow.style.flexDirection = FlexDirection.Row;
                recRow.style.marginBottom = 10;
                var recBtns = new List<(ClanRecruitmentMode mode, Button btn)>();
                foreach (ClanRecruitmentMode mode in Enum.GetValues(typeof(ClanRecruitmentMode)))
                {
                    ClanRecruitmentMode cap = mode;
                    var b = new Button(() =>
                    {
                        editMode = cap;
                        for (int k = 0; k < recBtns.Count; k++)
                            recBtns[k].btn.EnableInClassList("pd-clan-nav-btn--active", recBtns[k].mode == editMode);
                    })
                    {
                        text = OnlineChatAndClanRules.GetRecruitmentLabel(mode, pt)
                    };
                    b.AddToClassList("pd-clan-nav-btn");
                    if (editMode == mode) b.AddToClassList("pd-clan-nav-btn--active");
                    recBtns.Add((mode, b));
                    recRow.Add(b);
                }
                setCard.Add(recRow);

                var saveBtn = new Button(() => _service?.UpdateClanSettings(editDesc, editMotd, editMode, state.Clan.EmblemId, state.Clan.AccentHex))
                { text = pt ? "SALVAR ALTERAÇÕES" : "SAVE CHANGES" };
                saveBtn.AddToClassList("pd-btn-cyan");
                setCard.Add(saveBtn);
                scroll.Add(setCard);
            }

            // Alinhamento de Facção do Clã (Líder)
            if (FactionConflictRules.CanChangeClanFaction(state.MyRole))
            {
                var facCard = new VisualElement();
                facCard.AddToClassList("pd-clan-card");
                var facTitle = new Label(pt ? "ALINHAMENTO DE FACÇÃO DO CLÃ (BÔNUS DE SINERGIA +25%)" : "CLAN FACTION ALIGNMENT (+25% SYNERGY BONUS)");
                facTitle.AddToClassList("pd-clan-card-title");
                facCard.Add(facTitle);

                var facSub = new Label(pt
                    ? "Membros que jurarem lealdade à mesma Facção do Clã recebem +25% de Influência e Mérito nas batalhas por setores."
                    : "Members pledged to the Clan's Faction gain +25% Influence and Merit in sector battles.");
                facSub.style.fontSize = 11.5f;
                facSub.style.color = new Color(0.80f, 0.89f, 0.96f);
                facSub.style.whiteSpace = WhiteSpace.Normal;
                facSub.style.marginBottom = 8;
                facCard.Add(facSub);

                var fRow = new VisualElement();
                fRow.style.flexDirection = FlexDirection.Row;
                fRow.style.flexWrap = Wrap.Wrap;
                for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
                {
                    var f = FactionConflictRules.Factions[i];
                    string capId = f.FactionId;
                    bool current = string.Equals(state.Clan.FactionId, capId, StringComparison.OrdinalIgnoreCase);
                    var fb = new Button(() => _service?.SetClanFaction(capId))
                    {
                        text = current ? $"✓ [{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}" : $"[{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}"
                    };
                    fb.AddToClassList("pd-clan-nav-btn");
                    fb.style.marginBottom = 6;
                    if (current)
                    {
                        fb.AddToClassList("pd-clan-nav-btn--active");
                        SetBorderColor(fb, ParseHex(f.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan));
                    }
                    fRow.Add(fb);
                }
                facCard.Add(fRow);
                scroll.Add(facCard);
            }

            // Zona de Perigo: Sair / Dissolver Clã (confirmação em 2 cliques)
            var dangerCard = new VisualElement();
            dangerCard.AddToClassList("pd-clan-card");
            SetBorderColor(dangerCard, new Color(1f, 0.36f, 0.42f, 0.45f));
            var dangerRow = new VisualElement();
            dangerRow.style.flexDirection = FlexDirection.Row;
            dangerRow.style.alignItems = Align.Center;

            var leaveBtn = new Button(() =>
            {
                if (!_confirmLeaveArmed) { _confirmLeaveArmed = true; RebuildView(); return; }
                _confirmLeaveArmed = false;
                _service?.LeaveClan();
            })
            {
                text = _confirmLeaveArmed
                    ? (pt ? "CONFIRMAR SAÍDA DO CLÃ?" : "CONFIRM LEAVE CLAN?")
                    : (pt ? "SAIR DO CLÃ" : "LEAVE CLAN")
            };
            leaveBtn.AddToClassList("pd-btn-danger");
            leaveBtn.style.marginRight = 10;
            dangerRow.Add(leaveBtn);

            if (OnlineChatAndClanRules.CanDisband(state.MyRole))
            {
                var disbandBtn = new Button(() =>
                {
                    if (!_confirmDisbandArmed) { _confirmDisbandArmed = true; RebuildView(); return; }
                    _confirmDisbandArmed = false;
                    _service?.DisbandClan();
                })
                {
                    text = _confirmDisbandArmed
                        ? (pt ? "CONFIRMAR DISSOLUÇÃO PERMANENTE?" : "CONFIRM PERMANENT DISBAND?")
                        : (pt ? "DISSOLVER CLÃ" : "DISBAND CLAN")
                };
                disbandBtn.AddToClassList("pd-btn-danger");
                dangerRow.Add(disbandBtn);
            }

            dangerCard.Add(dangerRow);
            scroll.Add(dangerCard);
        }

        // =========================================================================
        // CONFLITO DE FACÇÕES GALÁCTICAS (5 FACÇÕES · 6 SETORES) & GUERRAS DE CLÃ
        // =========================================================================
        private void BuildFactionConflictAndWarsBody(ClanDetailState clanState, bool pt, int gold)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            _body.Add(scroll);

            var ov = _service?.CurrentFactionOverview ?? FactionConflictRules.CreateDefaultLocalOverview();
            var profile = ov.PlayerProfile ?? new PlayerFactionProfile();

            // 1. Banner da Temporada & Perfil de Guerra do Jogador
            var seasonCard = new VisualElement();
            seasonCard.AddToClassList("pd-clan-card");
            SetBorderColor(seasonCard, new Color(1f, 0.78f, 0.34f, 0.55f));

            var sHeadRow = new VisualElement();
            sHeadRow.style.flexDirection = FlexDirection.Row;
            sHeadRow.style.alignItems = Align.Center;
            sHeadRow.style.justifyContent = Justify.SpaceBetween;
            sHeadRow.style.marginBottom = 6;

            var sTitle = new Label($"⚔ {(ov.Season != null && !string.IsNullOrEmpty(ov.Season.Title) ? ov.Season.Title : "Temporada I — Guerra do Éter Partido")}");
            sTitle.AddToClassList("pd-clan-card-title");
            sTitle.style.color = new Color(1f, 0.88f, 0.50f);
            sTitle.style.fontSize = 15;
            sTitle.style.marginBottom = 0;
            sHeadRow.Add(sTitle);

            var refreshConflictBtn = new Button(() =>
            {
                _service?.RefreshFactionConflict();
                _service?.RefreshClanWars();
            }) { text = pt ? "ATUALIZAR FRONTE" : "REFRESH FRONT" };
            refreshConflictBtn.AddToClassList("pd-btn-cyan");
            sHeadRow.Add(refreshConflictBtn);
            seasonCard.Add(sHeadRow);

            var pRow = new VisualElement();
            pRow.style.flexDirection = FlexDirection.Row;
            pRow.style.alignItems = Align.Center;
            pRow.style.flexWrap = Wrap.Wrap;
            if (profile.HasPledged)
            {
                pRow.Add(CreateFactionPill(profile.FactionId, pt));
                var pStats = new Label(
                    $"{(pt ? "Patente Bélica" : "War Rank")}: {profile.RankLabel}   •   " +
                    $"{(pt ? "Mérito" : "Merit")}: {profile.SeasonMerit:N0} / {profile.NextRankMerit:N0}   •   " +
                    $"{(pt ? "Conquistas" : "Captures")}: {profile.SectorsCaptured}");
                pStats.style.fontSize = 12;
                pStats.style.color = new Color(0.92f, 0.96f, 1f);
                pStats.style.marginRight = 8;
                pRow.Add(pStats);

                if (profile.HasClanSynergy)
                {
                    var syn = new Label(pt ? "★ SINERGIA CLÃ +25%" : "★ CLAN SYNERGY +25%");
                    syn.AddToClassList("pd-synergy-badge");
                    pRow.Add(syn);
                }
            }
            else
            {
                var noPledge = new Label(pt
                    ? "Escolha uma das 5 Facções Galácticas abaixo para jurar lealdade, conquistar setores e ganhar bônus permanentes!"
                    : "Choose one of the 5 Galactic Factions below to pledge allegiance, capture sectors, and earn permanent buffs!");
                noPledge.style.fontSize = 12.5f;
                noPledge.style.color = new Color(1f, 0.90f, 0.64f);
                noPledge.style.whiteSpace = WhiteSpace.Normal;
                pRow.Add(noPledge);
            }
            seasonCard.Add(pRow);
            scroll.Add(seasonCard);

            // 2. As 5 Facções Galácticas (Domínio + Bônus + Juramento)
            var factionsCard = new VisualElement();
            factionsCard.AddToClassList("pd-clan-card");
            var fHeader = new Label(pt ? "AS 5 FACÇÕES GALÁCTICAS & DOMÍNIO DA TEMPORADA" : "THE 5 GALACTIC FACTIONS & SEASON DOMINANCE");
            fHeader.AddToClassList("pd-clan-card-title");
            factionsCard.Add(fHeader);

            for (int i = 0; i < ov.Factions.Count; i++)
            {
                var f = ov.Factions[i];
                Color fCol = ParseHex(f.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                bool isMine = profile.HasPledged && string.Equals(profile.FactionId, f.FactionId, StringComparison.OrdinalIgnoreCase);

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.paddingLeft = 10;
                row.style.paddingRight = 10;
                row.style.paddingTop = 8;
                row.style.paddingBottom = 8;
                row.style.marginBottom = 6;
                row.style.borderTopLeftRadius = 7;
                row.style.borderTopRightRadius = 7;
                row.style.borderBottomLeftRadius = 7;
                row.style.borderBottomRightRadius = 7;
                row.style.backgroundColor = isMine ? new Color(0.08f, 0.20f, 0.28f, 0.86f) : new Color(0.06f, 0.10f, 0.19f, 0.84f);
                row.style.borderLeftWidth = 4;
                row.style.borderLeftColor = fCol;

                var left = new VisualElement();
                left.style.flexGrow = 1;
                left.style.flexShrink = 1;
                left.style.marginRight = 12;

                var fTitle = new Label($"[{f.ShortTag}]  {(pt ? f.Name : (string.IsNullOrEmpty(f.NameEn) ? f.Name : f.NameEn))}   •   {f.PerkBadge}");
                fTitle.style.fontSize = 13;
                fTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                fTitle.style.color = fCol;
                left.Add(fTitle);

                var fMeta = new Label(
                    $"{(pt ? "Setores" : "Sectors")}: {f.ControlledSectors}   •   {(pt ? "Influência" : "Influence")}: {f.TotalInfluence:N0} ({f.DominancePercent:0.#}%)   •   " +
                    $"{(pt ? "Clãs" : "Clans")}: {f.ClanCount}   •   {f.PerkDescription}");
                fMeta.style.fontSize = 11;
                fMeta.style.color = new Color(0.82f, 0.90f, 0.98f);
                fMeta.style.whiteSpace = WhiteSpace.Normal;
                left.Add(fMeta);

                var track = new VisualElement();
                track.AddToClassList("pd-faction-bar-track");
                var fill = new VisualElement();
                fill.AddToClassList("pd-faction-bar-fill");
                fill.style.width = Length.Percent(Mathf.Clamp(f.DominancePercent, 2f, 100f));
                fill.style.backgroundColor = fCol;
                track.Add(fill);
                left.Add(track);
                row.Add(left);

                string capFaction = f.FactionId;
                var pledgeBtn = new Button(() => _service?.PledgeFaction(capFaction))
                {
                    text = isMine ? (pt ? "✓ SUA FACÇÃO" : "✓ PLEDGED") : (profile.HasPledged ? (pt ? "TROCAR" : "SWITCH") : (pt ? "JURAR LEALDADE" : "PLEDGE"))
                };
                pledgeBtn.AddToClassList(isMine ? "pd-clan-nav-btn" : "pd-btn-primary");
                pledgeBtn.SetEnabled(!isMine);
                pledgeBtn.style.flexShrink = 0;
                row.Add(pledgeBtn);

                factionsCard.Add(row);
            }
            scroll.Add(factionsCard);

            // 3. Setores Galácticos em Disputa (6 frentes de batalha)
            var sectorsCard = new VisualElement();
            sectorsCard.AddToClassList("pd-clan-card");
            var secHeader = new Label(pt ? "SETORES GALÁCTICOS EM DISPUTA (CONQUISTE PARA LIBERAR BÔNUS)" : "CONTESTED GALACTIC SECTORS (CAPTURE FOR FACTION BUFFS)");
            secHeader.AddToClassList("pd-clan-card-title");
            sectorsCard.Add(secHeader);

            for (int i = 0; i < ov.Sectors.Count; i++)
            {
                var s = ov.Sectors[i];
                Color ctrlCol = ParseHex(s.ControllingFactionHex, new Color(0.56f, 0.65f, 0.72f));

                var sCard = new VisualElement();
                sCard.style.paddingLeft = 10;
                sCard.style.paddingRight = 10;
                sCard.style.paddingTop = 8;
                sCard.style.paddingBottom = 8;
                sCard.style.marginBottom = 8;
                sCard.style.borderTopLeftRadius = 8;
                sCard.style.borderTopRightRadius = 8;
                sCard.style.borderBottomLeftRadius = 8;
                sCard.style.borderBottomRightRadius = 8;
                sCard.style.backgroundColor = new Color(0.07f, 0.11f, 0.21f, 0.90f);
                sCard.style.borderLeftWidth = 4;
                sCard.style.borderLeftColor = ctrlCol;

                var topRow = new VisualElement();
                topRow.style.flexDirection = FlexDirection.Row;
                topRow.style.alignItems = Align.Center;
                topRow.style.justifyContent = Justify.SpaceBetween;

                var titleGroup = new VisualElement();
                titleGroup.style.flexDirection = FlexDirection.Row;
                titleGroup.style.alignItems = Align.Center;
                titleGroup.style.flexWrap = Wrap.Wrap;
                titleGroup.style.flexShrink = 1;

                var sName = new Label($"[TIER {s.Tier}]  {s.Name}  —  {s.RegionLabel}");
                sName.style.fontSize = 13.5f;
                sName.style.unityFontStyleAndWeight = FontStyle.Bold;
                sName.style.color = Color.white;
                sName.style.marginRight = 8;
                titleGroup.Add(sName);
                titleGroup.Add(CreateFactionPill(s.ControllingFactionId, pt));
                if (s.IsContested)
                {
                    var cont = new Label(pt ? "⚔ EM DISPUTA" : "⚔ CONTESTED");
                    cont.AddToClassList("pd-contested-badge");
                    titleGroup.Add(cont);
                }
                topRow.Add(titleGroup);

                var buffLbl = new Label(s.BonusLabel);
                buffLbl.style.fontSize = 11.5f;
                buffLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                buffLbl.style.color = new Color(1f, 0.86f, 0.44f);
                buffLbl.style.flexShrink = 0;
                topRow.Add(buffLbl);
                sCard.Add(topRow);

                string clanHolder = !string.IsNullOrEmpty(s.ControllingClanTag)
                    ? $"   •   {(pt ? "Clã Guardião" : "Holding Clan")}: [{s.ControllingClanTag}] {s.ControllingClanName}"
                    : "";
                int topPts = s.Influences != null && s.Influences.Count > 0 ? s.Influences[0].Points : 0;
                string topFacName = s.Influences != null && s.Influences.Count > 0 && topPts > 0 ? s.Influences[0].FactionName : (pt ? "Nenhuma" : "None");

                var sMeta = new Label(
                    $"{(pt ? "Líder de Influência" : "Influence Leader")}: {topFacName} ({topPts:N0} / {s.CaptureThreshold:N0} {(pt ? "meta" : "goal")}){clanHolder}");
                sMeta.style.fontSize = 11;
                sMeta.style.color = new Color(0.80f, 0.88f, 0.96f);
                sMeta.style.marginTop = 3;
                sMeta.style.whiteSpace = WhiteSpace.Normal;
                sCard.Add(sMeta);

                var barTrack = new VisualElement();
                barTrack.AddToClassList("pd-faction-bar-track");
                float pct = s.CaptureThreshold > 0 ? Mathf.Clamp01(topPts / (float)s.CaptureThreshold) * 100f : 0f;
                var barFill = new VisualElement();
                barFill.AddToClassList("pd-faction-bar-fill");
                barFill.style.width = Length.Percent(Mathf.Max(2f, pct));
                barFill.style.backgroundColor = s.Influences != null && s.Influences.Count > 0 && topPts > 0
                    ? ParseHex(s.Influences[0].AccentHex, ctrlCol)
                    : ctrlCol;
                barTrack.Add(barFill);
                sCard.Add(barTrack);

                var actRow = new VisualElement();
                actRow.style.flexDirection = FlexDirection.Row;
                actRow.style.alignItems = Align.Center;
                actRow.style.marginTop = 6;

                string capSecId = s.SectorId;
                var assaultBtn = new Button(() => _service?.ContributeToSector(capSecId, FactionContributionActionType.Skirmish))
                { text = pt ? "⚔ ASSALTO (+60 INF.)" : "⚔ ASSAULT (+60 INF.)" };
                assaultBtn.AddToClassList("pd-btn-cyan");
                assaultBtn.style.marginRight = 8;
                actRow.Add(assaultBtn);

                var supplyBtn = new Button(() => _service?.ContributeToSector(capSecId, FactionContributionActionType.SupplyDrop, 500))
                { text = pt ? "📦 SUPRIMENTOS (500 SOB.)" : "📦 SUPPLIES (500 SOV.)" };
                supplyBtn.AddToClassList("pd-btn-primary");
                supplyBtn.SetEnabled(gold >= 500 || _session == null);
                actRow.Add(supplyBtn);

                sCard.Add(actRow);
                sectorsCard.Add(sCard);
            }
            scroll.Add(sectorsCard);

            // 4. Guerras de Clã (se o jogador pertencer a um Clã)
            if (clanState != null && clanState.InClan && clanState.Clan != null)
            {
                BuildClanWarsSection(scroll, clanState, pt);
            }
        }

        private void BuildClanWarsSection(ScrollView scroll, ClanDetailState state, bool pt)
        {
            var warsCard = new VisualElement();
            warsCard.AddToClassList("pd-clan-card");
            SetBorderColor(warsCard, new Color(1f, 0.48f, 0.32f, 0.55f));
            var wHeader = new Label(pt ? "⚔ GUERRAS DE CLÃ (DESAFIOS · ESCROW DE COFRE · PLACAR AO VIVO)" : "⚔ CLAN WARS (CHALLENGES · TREASURY ESCROW · LIVE SCORE)");
            wHeader.AddToClassList("pd-clan-card-title");
            wHeader.style.color = new Color(1f, 0.72f, 0.56f);
            warsCard.Add(wHeader);

            var wars = _service?.ClanWars;
            if (wars == null || wars.Count == 0)
            {
                var none = new Label(pt ? "Nenhuma Guerra de Clã registrada ainda. Líderes e Oficiais podem desafiar um Clã rival abaixo." : "No Clan Wars yet. Leaders and Officers can challenge a rival clan below.");
                none.style.fontSize = 12;
                none.style.color = new Color(0.82f, 0.88f, 0.96f);
                none.style.marginBottom = 10;
                none.style.whiteSpace = WhiteSpace.Normal;
                warsCard.Add(none);
            }
            else
            {
                for (int i = 0; i < wars.Count; i++)
                {
                    var w = wars[i];
                    long wid = w.WarId;
                    var wc = new VisualElement();
                    wc.AddToClassList("pd-war-card");

                    var wTop = new Label(
                        $"[{FactionConflictRules.GetWarStatusLabel(w.Status, pt)}]   [{w.AttackerTag}] {w.AttackerName}   ({w.AttackerScore})   ×   ({w.DefenderScore})   [{w.DefenderTag}] {w.DefenderName}");
                    wTop.style.fontSize = 13.5f;
                    wTop.style.unityFontStyleAndWeight = FontStyle.Bold;
                    wTop.style.color = Color.white;
                    wTop.style.whiteSpace = WhiteSpace.Normal;
                    wc.Add(wTop);

                    var wSub = new Label(
                        $"{(pt ? "Meta" : "Target")}: {w.TargetScore} pts   •   {(pt ? "Aposta" : "Wager")}: {w.WagerSovereigns:N0} {(pt ? "Sob." : "Sov.")}   •   " +
                        $"{w.AttackerFactionName}  vs  {w.DefenderFactionName}");
                    wSub.style.fontSize = 11;
                    wSub.style.color = new Color(0.86f, 0.88f, 0.96f);
                    wSub.style.marginTop = 2;
                    wc.Add(wSub);

                    // Barra de progresso dupla
                    int totalTarget = Math.Max(1, w.TargetScore);
                    var aBar = new VisualElement();
                    aBar.AddToClassList("pd-faction-bar-track");
                    var aFill = new VisualElement();
                    aFill.AddToClassList("pd-faction-bar-fill");
                    aFill.style.width = Length.Percent(Mathf.Clamp((w.AttackerScore / (float)totalTarget) * 100f, 2f, 100f));
                    aFill.style.backgroundColor = ParseHex(FactionConflictRules.GetFactionAccentHex(w.AttackerFactionId), GlobalCosmicChatTheme.HeroAccentCyan);
                    aBar.Add(aFill);
                    wc.Add(aBar);

                    var btnRow = new VisualElement();
                    btnRow.style.flexDirection = FlexDirection.Row;
                    btnRow.style.marginTop = 6;

                    bool isDefender = string.Equals(w.DefenderClanId, state.Clan.ClanId, StringComparison.Ordinal);
                    if (w.Status == ClanWarStatus.Pending && isDefender && FactionConflictRules.CanDeclareOrRespondWar(state.MyRole))
                    {
                        var acc = new Button(() => _service?.RespondClanWar(wid, true)) { text = pt ? "⚔ ACEITAR GUERRA" : "⚔ ACCEPT WAR" };
                        acc.AddToClassList("pd-btn-primary");
                        acc.style.marginRight = 8;
                        var dec = new Button(() => _service?.RespondClanWar(wid, false)) { text = pt ? "RECUSAR" : "DECLINE" };
                        dec.AddToClassList("pd-btn-danger");
                        btnRow.Add(acc);
                        btnRow.Add(dec);
                    }
                    else if (w.Status == ClanWarStatus.Active)
                    {
                        var skBtn = new Button(() => _service?.SubmitClanWarScore(wid, FactionContributionActionType.Skirmish)) { text = pt ? "⚔ ESCARAMUÇA (+35)" : "⚔ SKIRMISH (+35)" };
                        skBtn.AddToClassList("pd-btn-cyan");
                        skBtn.style.marginRight = 8;
                        var rdBtn = new Button(() => _service?.SubmitClanWarScore(wid, FactionContributionActionType.Raid)) { text = pt ? "★ INCURSÃO DE CLÃ (+85)" : "★ CLAN RAID (+85)" };
                        rdBtn.AddToClassList("pd-btn-primary");
                        btnRow.Add(skBtn);
                        btnRow.Add(rdBtn);
                    }
                    else if (w.Status == ClanWarStatus.Finished)
                    {
                        string winTxt = string.IsNullOrEmpty(w.WinnerClanId)
                            ? (pt ? "Empate — Apostas devolvidas aos cofres." : "Draw — Wagers refunded.")
                            : (w.WinnerClanId == state.Clan.ClanId ? (pt ? "★ VITÓRIA DO SEU CLÃ!" : "★ YOUR CLAN WON!") : (pt ? "Derrota nesta guerra." : "Defeat in this war."));
                        var wl = new Label(winTxt);
                        wl.style.fontSize = 11.5f;
                        wl.style.unityFontStyleAndWeight = FontStyle.Bold;
                        wl.style.color = w.WinnerClanId == state.Clan.ClanId ? new Color(0.56f, 1f, 0.78f) : new Color(1f, 0.68f, 0.68f);
                        btnRow.Add(wl);
                    }

                    wc.Add(btnRow);
                    warsCard.Add(wc);
                }
            }

            // Declarar Guerra contra Clã Rival (Líder / Oficial)
            if (FactionConflictRules.CanDeclareOrRespondWar(state.MyRole))
            {
                var declTitle = new Label(pt ? "DECLARAR NOVA GUERRA CONTRA CLÃ RIVAL" : "DECLARE NEW WAR AGAINST RIVAL CLAN");
                declTitle.AddToClassList("pd-clan-card-title");
                declTitle.style.marginTop = 10;
                warsCard.Add(declTitle);

                var rivals = new List<ClanSummary>();
                if (_service?.BrowsedClans != null)
                {
                    for (int i = 0; i < _service.BrowsedClans.Count; i++)
                    {
                        var rc = _service.BrowsedClans[i];
                        if (rc != null && !string.Equals(rc.ClanId, state.Clan.ClanId, StringComparison.Ordinal))
                            rivals.Add(rc);
                    }
                }

                if (rivals.Count == 0)
                {
                    var noRival = new Label(pt ? "Nenhum outro Clã encontrado no diretório ainda." : "No rival clans found in directory yet.");
                    noRival.style.fontSize = 11.5f;
                    noRival.style.color = new Color(0.76f, 0.84f, 0.94f);
                    warsCard.Add(noRival);
                }
                else
                {
                    if (string.IsNullOrEmpty(_selectedWarTargetClanId) || !rivals.Exists(r => r.ClanId == _selectedWarTargetClanId))
                        _selectedWarTargetClanId = rivals[0].ClanId;

                    var rivalRow = new VisualElement();
                    rivalRow.style.flexDirection = FlexDirection.Row;
                    rivalRow.style.flexWrap = Wrap.Wrap;
                    rivalRow.style.marginBottom = 8;
                    for (int i = 0; i < Math.Min(8, rivals.Count); i++)
                    {
                        var r = rivals[i];
                        string capId = r.ClanId;
                        var rb = new Button(() => { _selectedWarTargetClanId = capId; RebuildView(); })
                        { text = $"[{r.Tag}] {r.Name}" };
                        rb.AddToClassList("pd-clan-nav-btn");
                        rb.style.marginBottom = 4;
                        if (string.Equals(_selectedWarTargetClanId, capId, StringComparison.Ordinal))
                            rb.AddToClassList("pd-clan-nav-btn--active");
                        rivalRow.Add(rb);
                    }
                    warsCard.Add(rivalRow);

                    var wagerRow = new VisualElement();
                    wagerRow.style.flexDirection = FlexDirection.Row;
                    wagerRow.style.alignItems = Align.Center;
                    int[] wagers = { 0, 500, 1500 };
                    for (int i = 0; i < wagers.Length; i++)
                    {
                        int wAmt = wagers[i];
                        var wb = new Button(() => { _selectedWarWager = wAmt; RebuildView(); })
                        { text = wAmt == 0 ? (pt ? "Sem Aposta" : "No Wager") : $"{wAmt:N0} Sob." };
                        wb.AddToClassList("pd-clan-nav-btn");
                        if (_selectedWarWager == wAmt) wb.AddToClassList("pd-clan-nav-btn--active");
                        wagerRow.Add(wb);
                    }

                    var declBtn = new Button(() =>
                    {
                        _service?.DeclareClanWar(_selectedWarTargetClanId, _selectedWarWager, 300, 24);
                    }) { text = pt ? "⚔ DECLARAR GUERRA" : "⚔ DECLARE WAR" };
                    declBtn.AddToClassList("pd-btn-danger");
                    declBtn.style.marginLeft = 8;
                    wagerRow.Add(declBtn);
                    warsCard.Add(wagerRow);
                }
            }

            scroll.Add(warsCard);
        }

        // =========================================================================
        // RANKING GLOBAL (FACÇÕES & CLÃS EM CONFLITO)
        // =========================================================================
        private void BuildRankingBody(bool pt)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            _body.Add(scroll);

            var lbCard = new VisualElement();
            lbCard.AddToClassList("pd-clan-card");
            var lbTitle = new Label(pt ? "★ RANKING GALÁCTICO DE CLÃS (PONTOS DE GUERRA & SETORES)" : "★ GALACTIC CLAN LEADERBOARD (WAR POINTS & SECTORS)");
            lbTitle.AddToClassList("pd-clan-card-title");
            lbCard.Add(lbTitle);

            var clans = _service?.ClanLeaderboard;
            if (clans == null || clans.Count == 0)
                clans = _service?.CurrentFactionOverview?.TopClans;

            if (clans == null || clans.Count == 0)
            {
                var empty = new Label(pt ? "Nenhum Clã ranqueado ainda." : "No ranked clans yet.");
                empty.style.color = new Color(0.76f, 0.84f, 0.94f);
                lbCard.Add(empty);
            }
            else
            {
                for (int i = 0; i < clans.Count; i++)
                {
                    var c = clans[i];
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    row.style.justifyContent = Justify.SpaceBetween;
                    row.style.paddingLeft = 10;
                    row.style.paddingRight = 10;
                    row.style.paddingTop = 7;
                    row.style.paddingBottom = 7;
                    row.style.marginBottom = 5;
                    row.style.borderTopLeftRadius = 6;
                    row.style.borderTopRightRadius = 6;
                    row.style.borderBottomLeftRadius = 6;
                    row.style.borderBottomRightRadius = 6;
                    row.style.backgroundColor = i == 0 ? new Color(0.18f, 0.14f, 0.06f, 0.88f) : new Color(0.07f, 0.11f, 0.21f, 0.84f);
                    row.style.borderLeftWidth = 3;
                    row.style.borderLeftColor = ParseHex(c.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);

                    var left = new VisualElement();
                    left.style.flexDirection = FlexDirection.Row;
                    left.style.alignItems = Align.Center;
                    left.style.flexShrink = 1;

                    var rankLbl = new Label($"#{i + 1}");
                    rankLbl.style.fontSize = 14;
                    rankLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    rankLbl.style.color = i == 0 ? new Color(1f, 0.84f, 0.36f) : new Color(0.68f, 0.84f, 0.98f);
                    rankLbl.style.width = 34;
                    left.Add(rankLbl);

                    var nameLbl = new Label($"[{c.Tag}] {c.Name}  (Nv. {c.Level})");
                    nameLbl.style.fontSize = 13;
                    nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    nameLbl.style.color = Color.white;
                    nameLbl.style.marginRight = 8;
                    left.Add(nameLbl);
                    left.Add(CreateFactionPill(c.FactionId, pt));
                    row.Add(left);

                    var scoreLbl = new Label($"⚔ {c.WarPoints:N0} pts  •  {c.WarWins}V/{c.WarLosses}D  •  ⚑ {c.TerritoriesHeld}");
                    scoreLbl.style.fontSize = 12;
                    scoreLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    scoreLbl.style.color = new Color(1f, 0.88f, 0.50f);
                    scoreLbl.style.flexShrink = 0;
                    row.Add(scoreLbl);

                    lbCard.Add(row);
                }
            }
            scroll.Add(lbCard);
        }

        private VisualElement CreateFactionPill(string factionId, bool pt)
        {
            string name = FactionConflictRules.GetFactionDisplayName(factionId, pt);
            Color col = ParseHex(FactionConflictRules.GetFactionAccentHex(factionId), GlobalCosmicChatTheme.HeroAccentCyan);
            var pill = new Label(name);
            pill.AddToClassList("pd-faction-pill");
            pill.style.color = col;
            SetBorderColor(pill, new Color(col.r, col.g, col.b, 0.72f));
            return pill;
        }

        private void AddNavButton(string text, bool active, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.AddToClassList("pd-clan-nav-btn");
            if (active) btn.AddToClassList("pd-clan-nav-btn--active");
            _navBar.Add(btn);
        }

        private static void SetBorderColor(VisualElement el, Color color)
        {
            if (el == null) return;
            el.style.borderTopColor = color;
            el.style.borderRightColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
        }

        private static void SetBorderWidth(VisualElement el, float width)
        {
            if (el == null) return;
            el.style.borderTopWidth = width;
            el.style.borderRightWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
        }
    }
}
