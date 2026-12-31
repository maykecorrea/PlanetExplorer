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
    /// Quartel-General de Clãs Full-Screen AAA (Cosmologia ANU):
    /// - Tela cheia 100% com fundos arquitetônicos contextuais por aba (Cidadela, Sala de Guerra,
    ///   Salão das Lendas e Câmara do Chanceler) + moldura perimetral esculpida 9-slice;
    /// - Sem Clã: Explorar Clãs (grade 2 colunas + filtros), Fundar Clã (formulário + prévia imperial),
    ///   Convites, Conflito de Facções e Ranking Galáctico;
    /// - Com Clã: Banner Monumental com Medalhão Octogonal Coroado + 5 abas em layout multi-coluna AAA:
    ///   1) Visão Geral &amp; Cofre (MOTD + Cofre Imperial com doação rápida/personalizada + Crônica + Altar de 5 Benefícios),
    ///   2) Membros (KPIs + busca ao vivo + filtros/ordenação + grade 2 colunas com ações rotuladas),
    ///   3) Guerras &amp; Facções (Sala de Guerra dividida: 5 Facções &amp; Guerras de Clã + Grade Tática 2x3 de Setores),
    ///   4) Ranking Galáctico (Pódio Top-3 Monumental + filtro por facção + tabela completa),
    ///   5) Gestão (Solicitações + Editor completo de MOTD/Descrição/Recrutamento/Brasão/Cor + Prévia ao vivo + Facção + Zona Crítica).
    /// </summary>
    public sealed class ClanManagementModalPanel : MonoBehaviour
    {
        public const int ModalSortingOrder = 9952;
        public const string StyleSheetResource = "UI/GlobalOnlineChatAndClans";
        private const string InputBlockerOwner = "ClanManagementModal";

        // Suíte visual AAA do Quartel-General de Clãs
        public const string BgCitadelResource = "Textures/UI/Clans/bg_clan_citadel_sanctuary";
        public const string BgWarRoomResource = "Textures/UI/Clans/bg_clan_war_room";
        public const string BgHallOfLegendsResource = "Textures/UI/Clans/bg_clan_hall_of_legends";
        public const string BgChancellorVaultResource = "Textures/UI/Clans/bg_clan_chancellor_vault";
        public const string FrameShellBorderResource = "Textures/UI/Clans/frame_clan_shell_border";
        public const string FrameTabActiveResource = "Textures/UI/Clans/frame_clan_tab_active";
        public const string FrameBannerHeaderResource = "Textures/UI/Clans/frame_clan_banner_header";
        public const string FrameCardOrnateResource = "Textures/UI/Clans/frame_clan_card_ornate";
        public const string FramePodiumGoldResource = "Textures/UI/Clans/frame_clan_podium_gold";
        public const string FrameMedallionResource = "Textures/UI/Clans/frame_clan_crest_medallion";
        public const string StarOrnamentIconPath = "Textures/UI/Common/icon_ui_star_ornament";

        private static void ApplyClanStarButtonIcon(
            Button btn, string labelText, Color textColor, float fontSize, float letterSpacing = 0.8f,
            float iconSize = 12f, float gap = 5f)
        {
            CosmicUi.SetButtonIconAndText(btn, StarOrnamentIconPath, labelText, iconSize, gap);
            var lbl = btn.Q<Label>("pd_btn_png_label");
            if (lbl == null) return;
            lbl.style.color = textColor;
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.letterSpacing = letterSpacing;
        }

        private static VisualElement CreateClanStarRow(VisualElement label, float iconSize = 12f, float gap = 5f, bool center = false)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            if (center) row.style.justifyContent = Justify.Center;
            var icon = CosmicUi.CreateInlineImageIcon(StarOrnamentIconPath, iconSize, "clan_star_icon");
            if (icon != null) { icon.style.marginRight = gap; row.Add(icon); }
            row.Add(label);
            return row;
        }

        private static void AttachLeadingLabelStar(Label lbl, float iconSize = 11f, float leftPx = 7f, float topPx = 4f)
        {
            var icon = CosmicUi.CreateInlineImageIcon(StarOrnamentIconPath, iconSize, "clan_badge_star_icon");
            if (icon == null) return;
            lbl.style.paddingLeft = leftPx + iconSize + 5f;
            icon.style.position = Position.Absolute;
            icon.style.left = leftPx;
            icon.style.top = topPx;
            lbl.Add(icon);
        }

        private enum NoClanTab { Browse = 0, Create = 1, Invites = 2, FactionConflict = 3, Ranking = 4 }
        private enum InClanTab { Overview = 0, Members = 1, FactionWar = 2, Ranking = 3, Manage = 4 }
        private enum MemberFilterMode { All = 0, OnlineOnly = 1, LeadershipOnly = 2 }
        private enum MemberSortMode { Role = 0, Power = 1, Contribution = 2 }

        private static ClanManagementModalPanel _instance;
        public static ClanManagementModalPanel Instance => _instance;
        public static bool IsAnyOpen => _instance != null && _instance._isOpen;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;
        private VisualElement _scrim;
        private VisualElement _window;
        private VisualElement _bgArtEl;
        private VisualElement _shellBorderEl;
        private VisualElement _navBar;
        private VisualElement _body;
        private Label _topbarSub;
        private Label _walletPill;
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

        // Filtros e formulários persistentes entre refreshes
        private string _searchQuery = "";
        private string _browseFactionFilter = "";
        private string _rankFactionFilter = "";
        private string _memberSearchQuery = "";
        private MemberFilterMode _memberFilter = MemberFilterMode.All;
        private MemberSortMode _memberSort = MemberSortMode.Role;
        private string _customDonateText = "";

        private string _createName = "";
        private string _createTag = "";
        private string _createDesc = "";
        private string _createEmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        private string _createAccentHex = OnlineChatAndClanRules.BannerAccentPalette[0];
        private string _createFactionId = FactionConflictRules.DefaultFactionId;
        private ClanRecruitmentMode _createRecruitMode = ClanRecruitmentMode.Open;

        private string _editSyncedClanId = "";
        private string _editMotd = "";
        private string _editDesc = "";
        private string _editEmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        private string _editAccentHex = OnlineChatAndClanRules.BannerAccentPalette[0];
        private ClanRecruitmentMode _editMode = ClanRecruitmentMode.Open;

        private string _inviteUsername = "";
        private string _selectedWarTargetClanId = "";
        private int _selectedWarWager;
        private bool _confirmLeaveArmed;
        private bool _confirmDisbandArmed;

        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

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

            RefreshAllRemoteData();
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

        private void RefreshAllRemoteData()
        {
            if (_service == null) return;
            _service.RefreshMyClan();
            _service.SearchClans(_searchQuery, factionId: _browseFactionFilter);
            _service.RefreshFactionConflict();
            _service.RefreshClanWars();
            _service.RefreshClanLeaderboard(_rankFactionFilter);
            _service.RefreshClanActivity();
        }

        private bool IsTypingInTextField() =>
            _document != null && _document.rootVisualElement?.panel?.focusController?.focusedElement is TextField;

        private void HandleClanStateUpdated(ClanDetailState _)
        {
            if (_isOpen) RebuildView();
        }

        private void HandleDirectoryUpdated(IReadOnlyList<ClanSummary> _)
        {
            if (!_isOpen || IsTypingInTextField()) return;
            if ((_service == null || !_service.CurrentClanState.InClan) && _noClanTab == NoClanTab.Browse)
                RebuildView();
            else if (_service != null && _service.CurrentClanState.InClan && _inClanTab == InClanTab.FactionWar)
                RebuildView();
        }

        private void HandleFactionConflictUpdated(FactionConflictOverview _)
        {
            if (_isOpen && !IsTypingInTextField()) RebuildView();
        }

        private void HandleClanWarsUpdated(IReadOnlyList<ClanWarInfo> _)
        {
            if (_isOpen && !IsTypingInTextField() && _service != null && _service.CurrentClanState.InClan && _inClanTab == InClanTab.FactionWar)
                RebuildView();
        }

        private void HandleLeaderboardUpdated(IReadOnlyList<ClanSummary> _)
        {
            if (!_isOpen || IsTypingInTextField()) return;
            bool inClan = _service != null && _service.CurrentClanState.InClan;
            if ((!inClan && _noClanTab == NoClanTab.Ranking) || (inClan && _inClanTab == InClanTab.Ranking))
                RebuildView();
        }

        private void HandleActivityUpdated(IReadOnlyList<ClanActivityEntry> _)
        {
            if (_isOpen && !IsTypingInTextField() && _service != null && _service.CurrentClanState.InClan && _inClanTab == InClanTab.Overview)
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

        private Texture2D LoadTex(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_texCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            _texCache[resourcePath] = tex;
            return tex;
        }

        private Texture2D LoadEmblemTexture(string emblemId)
        {
            string id = string.IsNullOrEmpty(emblemId) ? OnlineChatAndClanRules.DefaultEmblemId : emblemId;
            return LoadTex(OnlineChatAndClanRules.GetEmblemResourcePath(id));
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
            root.Add(_scrim);

            _window = new VisualElement { name = "ClanModalWindow" };
            _window.AddToClassList("pd-clan-window");
            _scrim.Add(_window);

            // Camada 0: Fundo cênico contextual AAA (troca harmoniosamente por aba)
            _bgArtEl = new VisualElement { name = "ClanBackdropArt", pickingMode = PickingMode.Ignore };
            _bgArtEl.AddToClassList("pd-clan-bg-art");
            _window.Add(_bgArtEl);

            // Camada 1: Véu atmosférico obsidiana calibrado para leitura nítida
            var veil = new VisualElement { name = "ClanBackdropVeil", pickingMode = PickingMode.Ignore };
            veil.AddToClassList("pd-clan-bg-veil");
            _window.Add(veil);

            // Camada 2: Moldura arquitetônica perimetral full-screen 9-slice (ouro ANU + cristais ciano)
            _shellBorderEl = new VisualElement { name = "ClanShellBorder", pickingMode = PickingMode.Ignore };
            _shellBorderEl.AddToClassList("pd-clan-shell-border");
            var shellTex = LoadTex(FrameShellBorderResource);
            if (shellTex != null) _shellBorderEl.style.backgroundImage = new StyleBackground(shellTex);
            _window.Add(_shellBorderEl);

            // Camada 3: Área útil responsiva full-screen
            var safeArea = new VisualElement { name = "ClanSafeArea" };
            safeArea.AddToClassList("pd-clan-safe-area");
            _window.Add(safeArea);

            // Cabeçalho Soberano
            var topbar = new VisualElement();
            topbar.AddToClassList("pd-clan-topbar");

            var titleCol = new VisualElement();
            titleCol.AddToClassList("pd-clan-topbar-left");
            var eyebrow = new Label(IsPt ? "CHANCELARIA ESTELAR DE ANU" : "ANU STELLAR CHANCELLERY");
            eyebrow.AddToClassList("pd-clan-topbar-eyebrow");
            var titleLbl = new Label(IsPt ? "QUARTEL-GENERAL DE CLÃS" : "CLAN HEADQUARTERS");
            titleLbl.AddToClassList("pd-clan-topbar-title");
            titleCol.Add(CreateClanStarRow(eyebrow, 11f, 5f));
            titleCol.Add(titleLbl);
            topbar.Add(titleCol);

            var topRight = new VisualElement();
            topRight.AddToClassList("pd-clan-topbar-right");

            _topbarSub = new Label("");
            _topbarSub.AddToClassList("pd-clan-topbar-sub");
            topRight.Add(_topbarSub);

            _walletPill = new Label("0 SOB");
            _walletPill.AddToClassList("pd-clan-wallet-pill");
            AttachLeadingLabelStar(_walletPill, 12f, 9f, 8f);
            topRight.Add(_walletPill);

            var syncBtn = new Button(() =>
            {
                RefreshAllRemoteData();
                ShowToast(IsPt ? "Dados do Quartel-General sincronizados." : "Clan Headquarters data synced.", false);
            });
            syncBtn.AddToClassList("pd-btn-cyan");
            ApplyClanStarButtonIcon(syncBtn, IsPt ? "SINCRONIZAR" : "SYNC", new Color(232f / 255f, 253f / 255f, 1f), 11f, 0.8f);
            syncBtn.style.marginRight = 8;
            topRight.Add(syncBtn);

            var closeBtn = new Button(Close) { text = IsPt ? "✕ FECHAR [ESC]" : "✕ CLOSE [ESC]" };
            closeBtn.AddToClassList("pd-btn-danger");
            topRight.Add(closeBtn);
            topbar.Add(topRight);
            safeArea.Add(topbar);

            _navBar = new VisualElement { name = "ClanNavBar" };
            _navBar.AddToClassList("pd-clan-nav");
            safeArea.Add(_navBar);

            _body = new VisualElement { name = "ClanBody" };
            _body.AddToClassList("pd-clan-body");
            safeArea.Add(_body);

            _toastBar = new Label("");
            _toastBar.AddToClassList("pd-toast-bar");
            _toastBar.style.display = DisplayStyle.None;
            safeArea.Add(_toastBar);

            _built = true;
        }

        private void ApplyContextualBackdrop(bool inClan)
        {
            if (_bgArtEl == null) return;
            string resPath;
            if (!inClan)
            {
                switch (_noClanTab)
                {
                    case NoClanTab.FactionConflict: resPath = BgWarRoomResource; break;
                    case NoClanTab.Ranking: resPath = BgHallOfLegendsResource; break;
                    case NoClanTab.Create: resPath = BgChancellorVaultResource; break;
                    default: resPath = BgCitadelResource; break;
                }
            }
            else
            {
                switch (_inClanTab)
                {
                    case InClanTab.FactionWar: resPath = BgWarRoomResource; break;
                    case InClanTab.Members:
                    case InClanTab.Ranking: resPath = BgHallOfLegendsResource; break;
                    case InClanTab.Manage: resPath = BgChancellorVaultResource; break;
                    default: resPath = BgCitadelResource; break;
                }
            }
            var tex = LoadTex(resPath) ?? LoadTex(BgCitadelResource);
            if (tex != null) _bgArtEl.style.backgroundImage = new StyleBackground(tex);
        }

        private void RebuildView()
        {
            if (!_built || _navBar == null || _body == null) return;
            bool pt = IsPt;
            var state = _service != null ? _service.CurrentClanState : new ClanDetailState();
            bool inClan = state.InClan && state.Clan != null;
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;

            if (inClan && !string.Equals(_editSyncedClanId, state.Clan.ClanId, StringComparison.Ordinal))
            {
                _editSyncedClanId = state.Clan.ClanId ?? "";
                _editMotd = state.Clan.Motd ?? "";
                _editDesc = state.Clan.Description ?? "";
                _editEmblemId = string.IsNullOrEmpty(state.Clan.EmblemId) ? OnlineChatAndClanRules.DefaultEmblemId : state.Clan.EmblemId;
                _editAccentHex = string.IsNullOrEmpty(state.Clan.AccentHex) ? OnlineChatAndClanRules.BannerAccentPalette[0] : state.Clan.AccentHex;
                _editMode = state.Clan.RecruitmentMode;
            }

            string conn = (_service != null && _service.IsOnlineConnected)
                ? (pt ? $"• ONLINE · {_service.OnlinePlayerCount} exploradores" : $"• ONLINE · {_service.OnlinePlayerCount} explorers")
                : (pt ? "◆ MODO LOCAL (sincroniza na VPS)" : "◆ LOCAL MODE (syncs on VPS)");

            var pf = _service?.CurrentFactionOverview?.PlayerProfile;
            string facBadge = (pf != null && pf.HasPledged)
                ? $"  ·  {FactionConflictRules.GetFactionDisplayName(pf.FactionId, pt)} ({pf.RankLabel})"
                : "";
            _topbarSub.text = conn + facBadge;
            if (_walletPill != null) _walletPill.text = $"{gold:N0} SOB";

            ApplyContextualBackdrop(inClan);
            _navBar.Clear();
            _body.Clear();

            if (!inClan)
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
        // HELPERS VISUAIS AAA (CARDS 9-SLICE, MEDALHÕES, CHIPS, SCROLL)
        // =========================================================================
        private VisualElement CreateOrnateCard(string title, string rightTag = null, bool featuredGold = false, bool useStarIcon = false)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-clan-card");
            if (featuredGold)
            {
                card.AddToClassList("pd-clan-card--featured");
                var tex = LoadTex(FramePodiumGoldResource) ?? LoadTex(FrameCardOrnateResource);
                if (tex != null) card.style.backgroundImage = new StyleBackground(tex);
            }
            else
            {
                card.AddToClassList("pd-clan-card--ornate");
                var tex = LoadTex(FrameCardOrnateResource);
                if (tex != null) card.style.backgroundImage = new StyleBackground(tex);
            }

            if (!string.IsNullOrEmpty(title))
            {
                var head = new VisualElement();
                head.AddToClassList("pd-clan-card-head");
                var tLbl = new Label(title);
                tLbl.AddToClassList("pd-clan-card-title");
                head.Add(useStarIcon ? CreateClanStarRow(tLbl, 13f, 6f) : (VisualElement)tLbl);
                if (!string.IsNullOrEmpty(rightTag))
                {
                    var tag = new Label(rightTag);
                    tag.AddToClassList("pd-clan-card-tag");
                    head.Add(tag);
                }
                card.Add(head);
            }
            return card;
        }

        private VisualElement CreateMedallionCrest(string emblemId, float outerSize, float innerSize)
        {
            var box = new VisualElement();
            box.style.width = outerSize;
            box.style.height = outerSize;
            box.style.minWidth = outerSize;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.flexShrink = 0;

            var img = new VisualElement();
            img.style.width = innerSize;
            img.style.height = innerSize;
            img.style.backgroundImage = new StyleBackground(LoadEmblemTexture(emblemId));
            img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            box.Add(img);

            var frameTex = LoadTex(FrameMedallionResource);
            if (frameTex != null)
            {
                var frame = new VisualElement { pickingMode = PickingMode.Ignore };
                frame.AddToClassList("pd-clan-crest-frame");
                frame.style.backgroundImage = new StyleBackground(frameTex);
                box.Add(frame);
            }
            return box;
        }

        private static ScrollView CreateCleanScroll()
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("pd-clan-scroll");
            return scroll;
        }

        private static Label CreateRoleBadge(ClanRole role, bool pt)
        {
            var lbl = new Label(OnlineChatAndClanRules.GetRoleLabel(role, pt).ToUpperInvariant());
            lbl.AddToClassList("pd-clan-role-badge");
            switch (role)
            {
                case ClanRole.Leader: lbl.AddToClassList("pd-clan-role-badge--leader"); break;
                case ClanRole.Officer: lbl.AddToClassList("pd-clan-role-badge--officer"); break;
                case ClanRole.Veteran: lbl.AddToClassList("pd-clan-role-badge--veteran"); break;
                default: lbl.AddToClassList("pd-clan-role-badge--member"); break;
            }
            return lbl;
        }

        private static Button CreateChip(string label, bool active, Action onClick, Color? activeBorder = null)
        {
            var btn = new Button(onClick) { text = label };
            btn.AddToClassList("pd-clan-chip");
            if (active)
            {
                btn.AddToClassList("pd-clan-chip--active");
                if (activeBorder.HasValue) SetBorderColor(btn, activeBorder.Value);
            }
            return btn;
        }

        // =========================================================================
        // VISÃO SEM CLÃ (EXPLORAR · CRIAR · CONVITES · FACÇÕES · RANKING)
        // =========================================================================
        private void BuildNoClanNav(ClanDetailState state, bool pt)
        {
            int invCount = state.MyPendingInvites != null ? state.MyPendingInvites.Count : 0;
            AddNavButton(pt ? "◆ EXPLORAR CLÃS" : "◆ BROWSE CLANS", _noClanTab == NoClanTab.Browse, () =>
            {
                _noClanTab = NoClanTab.Browse;
                _service?.SearchClans(_searchQuery, factionId: _browseFactionFilter);
                RebuildView();
            });
            AddNavButton(pt ? $"FUNDAR CLÃ ({OnlineChatAndClanRules.ClanCreationCostSovereigns} SOB)" : $"FOUND CLAN ({OnlineChatAndClanRules.ClanCreationCostSovereigns} SOB)",
                _noClanTab == NoClanTab.Create, () => { _noClanTab = NoClanTab.Create; RebuildView(); }, useStarIcon: true);
            AddNavButton(pt ? $"CONVITES ({invCount})" : $"INVITES ({invCount})", _noClanTab == NoClanTab.Invites, () =>
            {
                _noClanTab = NoClanTab.Invites;
                _service?.RefreshMyClan();
                RebuildView();
            });
            AddNavButton(pt ? "CONFLITO DE FACÇÕES" : "FACTION CONFLICT", _noClanTab == NoClanTab.FactionConflict, () =>
            {
                _noClanTab = NoClanTab.FactionConflict;
                _service?.RefreshFactionConflict();
                RebuildView();
            }, useStarIcon: true);
            AddNavButton(pt ? "★ RANKING" : "★ RANKING", _noClanTab == NoClanTab.Ranking, () =>
            {
                _noClanTab = NoClanTab.Ranking;
                _service?.RefreshFactionConflict();
                _service?.RefreshClanLeaderboard(_rankFactionFilter);
                RebuildView();
            });
        }

        private void BuildBrowseClansBody(bool pt)
        {
            var filterCard = CreateOrnateCard(null);
            filterCard.style.paddingTop = 12;
            filterCard.style.paddingBottom = 10;
            filterCard.style.marginBottom = 10;

            var searchRow = new VisualElement();
            searchRow.style.flexDirection = FlexDirection.Row;
            searchRow.style.alignItems = Align.Center;
            searchRow.style.marginBottom = 8;

            var searchField = new TextField { value = _searchQuery };
            searchField.AddToClassList("pd-chat-input");
            searchField.style.maxWidth = 380;
            searchField.style.marginRight = 8;
            searchField.RegisterValueChangedCallback(evt => _searchQuery = evt.newValue ?? "");
            searchRow.Add(searchField);

            var searchBtn = new Button(() => _service?.SearchClans(_searchQuery, factionId: _browseFactionFilter)) { text = pt ? "▸ BUSCAR" : "▸ SEARCH" };
            searchBtn.AddToClassList("pd-btn-cyan");
            searchBtn.style.marginRight = 8;
            searchRow.Add(searchBtn);

            var clearBtn = new Button(() =>
            {
                _searchQuery = "";
                _browseFactionFilter = "";
                _service?.SearchClans("", factionId: "");
                RebuildView();
            }) { text = pt ? "LIMPAR FILTROS" : "RESET FILTERS" };
            clearBtn.AddToClassList("pd-clan-chip");
            clearBtn.style.marginBottom = 0;
            searchRow.Add(clearBtn);
            filterCard.Add(searchRow);

            var facRow = new VisualElement();
            facRow.style.flexDirection = FlexDirection.Row;
            facRow.style.flexWrap = Wrap.Wrap;
            facRow.Add(CreateChip(pt ? "TODAS AS FACÇÕES" : "ALL FACTIONS", string.IsNullOrEmpty(_browseFactionFilter), () =>
            {
                _browseFactionFilter = "";
                _service?.SearchClans(_searchQuery, factionId: "");
                RebuildView();
            }));
            for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
            {
                var f = FactionConflictRules.Factions[i];
                string capId = f.FactionId;
                Color fCol = ParseHex(f.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                facRow.Add(CreateChip($"[{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}",
                    string.Equals(_browseFactionFilter, capId, StringComparison.OrdinalIgnoreCase), () =>
                    {
                        _browseFactionFilter = capId;
                        _service?.SearchClans(_searchQuery, factionId: capId);
                        RebuildView();
                    }, fCol));
            }
            filterCard.Add(facRow);
            _body.Add(filterCard);

            var scroll = CreateCleanScroll();
            _body.Add(scroll);

            var list = _service?.BrowsedClans;
            if (list == null || list.Count == 0)
            {
                var emptyCard = CreateOrnateCard(pt ? "DIRETÓRIO DE CLÃS" : "CLAN DIRECTORY", null, featuredGold: true);
                emptyCard.style.alignItems = Align.Center;
                var empty = new Label(pt ? "Nenhum Clã encontrado com os filtros atuais. Funde o seu próprio Clã e lidere sua facção!" : "No clans match these filters. Found your own clan and lead your faction!");
                empty.style.color = new Color(0.84f, 0.90f, 0.98f);
                empty.style.fontSize = 14;
                empty.style.marginBottom = 14;
                empty.style.whiteSpace = WhiteSpace.Normal;
                emptyCard.Add(empty);
                var goCreate = new Button(() => { _noClanTab = NoClanTab.Create; RebuildView(); });
                goCreate.AddToClassList("pd-btn-primary");
                ApplyClanStarButtonIcon(goCreate, pt ? "FUNDAR MEU CLÃ" : "FOUND MY CLAN", new Color(1f, 246f / 255f, 218f / 255f), 11.5f, 0.9f);
                emptyCard.Add(goCreate);
                scroll.Add(emptyCard);
                return;
            }

            var grid = new VisualElement();
            grid.AddToClassList("pd-clan-grid-2");
            scroll.Add(grid);

            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                Color accent = ParseHex(c.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                var card = CreateOrnateCard(null);
                card.AddToClassList("pd-clan-grid-2-item");
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.justifyContent = Justify.SpaceBetween;
                card.style.marginBottom = 10;

                var left = new VisualElement();
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                left.style.flexShrink = 1;
                left.style.marginRight = 10;

                var med = CreateMedallionCrest(c.EmblemId, 68f, 48f);
                med.style.marginRight = 12;
                left.Add(med);

                var info = new VisualElement();
                info.style.flexShrink = 1;

                var headRow = new VisualElement();
                headRow.style.flexDirection = FlexDirection.Row;
                headRow.style.alignItems = Align.Center;
                headRow.style.flexWrap = Wrap.Wrap;

                var head = new Label($"[{c.Tag}] {c.Name}");
                head.style.fontSize = 15.5f;
                head.style.unityFontStyleAndWeight = FontStyle.Bold;
                head.style.color = accent;
                head.style.marginRight = 8;
                headRow.Add(head);
                headRow.Add(CreateFactionPill(c.FactionId, pt));
                info.Add(headRow);

                var kpi = new Label(
                    $"NV. {c.Level}  ·  {c.MemberCount}/{c.MaxMembers} ({c.OnlineCount} online)  ·  " +
                    $"{OnlineChatAndClanRules.GetRecruitmentLabel(c.RecruitmentMode, pt)}  ·  " +
                    $"{c.WarPoints:N0} pts ({c.WarWins}V/{c.WarLosses}D)");
                kpi.style.fontSize = 11;
                kpi.style.color = new Color(0.78f, 0.88f, 0.96f);
                kpi.style.marginTop = 3;
                kpi.style.whiteSpace = WhiteSpace.Normal;
                info.Add(kpi);

                if (!string.IsNullOrEmpty(c.Description))
                {
                    var desc = new Label(c.Description);
                    desc.style.fontSize = 11.5f;
                    desc.style.color = new Color(0.90f, 0.94f, 0.99f);
                    desc.style.marginTop = 4;
                    desc.style.whiteSpace = WhiteSpace.Normal;
                    info.Add(desc);
                }
                left.Add(info);
                card.Add(left);

                string clanIdCapture = c.ClanId;
                var actionBtn = new Button(() => _service?.JoinClan(clanIdCapture))
                {
                    text = c.RecruitmentMode == ClanRecruitmentMode.Open
                        ? (pt ? "▸ ENTRAR" : "▸ JOIN")
                        : (c.RecruitmentMode == ClanRecruitmentMode.Approval ? (pt ? "SOLICITAR" : "REQUEST") : (pt ? "SÓ CONVITE" : "INVITE ONLY"))
                };
                actionBtn.SetEnabled(c.RecruitmentMode != ClanRecruitmentMode.InviteOnly && c.MemberCount < c.MaxMembers);
                actionBtn.AddToClassList(c.RecruitmentMode == ClanRecruitmentMode.Open ? "pd-btn-primary" : "pd-btn-cyan");
                actionBtn.style.flexShrink = 0;
                card.Add(actionBtn);

                grid.Add(card);
            }
        }

        private void BuildCreateClanBody(bool pt, int gold)
        {
            var split = new VisualElement();
            split.AddToClassList("pd-clan-split");
            _body.Add(split);

            var leftCol = new VisualElement();
            leftCol.AddToClassList("pd-clan-col-left");
            var leftScroll = CreateCleanScroll();
            leftCol.Add(leftScroll);
            split.Add(leftCol);

            var formCard = CreateOrnateCard(pt ? "FORJA DE ESTANDARTE & IDENTIDADE" : "BANNER FORGE & IDENTITY", pt ? "FUNDAÇÃO OFICIAL" : "OFFICIAL CHARTER");
            leftScroll.Add(formCard);

            var topInputs = new VisualElement();
            topInputs.style.flexDirection = FlexDirection.Row;
            topInputs.style.marginBottom = 10;

            var nameCol = new VisualElement();
            nameCol.style.flexGrow = 1.6f;
            nameCol.style.marginRight = 12;
            var nameLbl = new Label(pt ? "NOME DO CLÃ (3–28 caracteres)" : "CLAN NAME (3–28 chars)");
            nameLbl.AddToClassList("pd-clan-card-title");
            nameCol.Add(nameLbl);
            var nameField = new TextField { value = _createName, maxLength = OnlineChatAndClanRules.MaxClanNameLength };
            nameField.AddToClassList("pd-chat-input");
            nameCol.Add(nameField);
            topInputs.Add(nameCol);

            var tagCol = new VisualElement();
            tagCol.style.flexGrow = 0.7f;
            var tagLbl = new Label(pt ? "TAG (2–5 chars)" : "TAG (2–5 chars)");
            tagLbl.AddToClassList("pd-clan-card-title");
            tagCol.Add(tagLbl);
            var tagField = new TextField { value = _createTag, maxLength = OnlineChatAndClanRules.MaxClanTagLength };
            tagField.AddToClassList("pd-chat-input");
            tagCol.Add(tagField);
            topInputs.Add(tagCol);
            formCard.Add(topInputs);

            var descLbl = new Label(pt ? "LEMA / DESCRIÇÃO DO CLÃ" : "CLAN MOTTO / DESCRIPTION");
            descLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(descLbl);
            var descField = new TextField { value = _createDesc, maxLength = OnlineChatAndClanRules.MaxDescriptionLength };
            descField.AddToClassList("pd-chat-input");
            descField.style.marginBottom = 12;
            formCard.Add(descField);

            var facLbl = new Label(pt ? "FACÇÃO GALÁCTICA (+25% SINERGIA NO CONFLITO)" : "GALACTIC FACTION (+25% CONFLICT SYNERGY)");
            facLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(facLbl);
            var facRow = new VisualElement();
            facRow.style.flexDirection = FlexDirection.Row;
            facRow.style.flexWrap = Wrap.Wrap;
            facRow.style.marginBottom = 10;
            for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
            {
                var f = FactionConflictRules.Factions[i];
                string capId = f.FactionId;
                Color fCol = ParseHex(f.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                facRow.Add(CreateChip($"[{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}",
                    string.Equals(_createFactionId, capId, StringComparison.OrdinalIgnoreCase),
                    () => { _createFactionId = capId; RebuildView(); }, fCol));
            }
            formCard.Add(facRow);

            var recLbl = new Label(pt ? "MODO DE RECRUTAMENTO" : "RECRUITMENT MODE");
            recLbl.AddToClassList("pd-clan-card-title");
            formCard.Add(recLbl);
            var recRow = new VisualElement();
            recRow.style.flexDirection = FlexDirection.Row;
            recRow.style.flexWrap = Wrap.Wrap;
            recRow.style.marginBottom = 12;
            foreach (ClanRecruitmentMode mode in Enum.GetValues(typeof(ClanRecruitmentMode)))
            {
                ClanRecruitmentMode cap = mode;
                recRow.Add(CreateChip(OnlineChatAndClanRules.GetRecruitmentLabel(mode, pt), _createRecruitMode == mode,
                    () => { _createRecruitMode = cap; RebuildView(); }));
            }
            formCard.Add(recRow);

            var embLbl = new Label(pt ? "BRASÃO HERÁLDICO CÓSMICO" : "COSMIC HERALDIC CREST");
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
                img.style.width = 62;
                img.style.height = 62;
                img.style.backgroundImage = new StyleBackground(LoadEmblemTexture(opt.Id));
                img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                btn.Add(img);
                embRow.Add(btn);
            }
            formCard.Add(embRow);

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

            // Coluna Direita: Prévia Monumental Imperial
            var rightCol = new VisualElement();
            rightCol.AddToClassList("pd-clan-col-right");
            split.Add(rightCol);

            Color accent = ParseHex(_createAccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
            var previewCard = CreateOrnateCard(pt ? "★ PRÉVIA DO ESTANDARTE" : "★ LIVE BANNER PREVIEW", pt ? "SELO IMPERIAL" : "IMPERIAL SEAL", featuredGold: true);
            previewCard.style.alignItems = Align.Center;

            var medPrev = CreateMedallionCrest(_createEmblemId, 162f, 114f);
            medPrev.style.marginTop = 8;
            medPrev.style.marginBottom = 12;
            previewCard.Add(medPrev);

            var prevNameLbl = new Label(FormatPreviewTitle(_createTag, _createName, pt));
            prevNameLbl.AddToClassList("pd-clan-banner-name");
            prevNameLbl.style.fontSize = 21;
            prevNameLbl.style.color = accent;
            prevNameLbl.style.marginRight = 0;
            prevNameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            previewCard.Add(prevNameLbl);

            var prevFacPill = CreateFactionPill(_createFactionId, pt);
            prevFacPill.style.marginTop = 8;
            prevFacPill.style.marginRight = 0;
            previewCard.Add(prevFacPill);

            var prevDescLbl = new Label(string.IsNullOrWhiteSpace(_createDesc)
                ? (pt ? "Seu lema cósmico aparecerá gravado aqui." : "Your cosmic motto will be engraved here.")
                : _createDesc);
            prevDescLbl.style.fontSize = 12.5f;
            prevDescLbl.style.color = new Color(0.86f, 0.92f, 0.98f);
            prevDescLbl.style.marginTop = 10;
            prevDescLbl.style.marginBottom = 16;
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
                    ? (pt ? "Seu lema cósmico aparecerá gravado aqui." : "Your cosmic motto will be engraved here.")
                    : _createDesc;
            });

            bool canAfford = gold >= OnlineChatAndClanRules.ClanCreationCostSovereigns || _session == null;
            var costLbl = new Label(pt
                ? $"Taxa da Chancelaria: {OnlineChatAndClanRules.ClanCreationCostSovereigns:N0} SOB  ·  Seu saldo: {gold:N0} SOB"
                : $"Chancellery Fee: {OnlineChatAndClanRules.ClanCreationCostSovereigns:N0} SOB  ·  Balance: {gold:N0} SOB");
            costLbl.style.fontSize = 12;
            costLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            costLbl.style.color = canAfford ? new Color(1f, 0.88f, 0.48f) : new Color(1f, 0.46f, 0.50f);
            costLbl.style.marginBottom = 12;
            previewCard.Add(costLbl);

            var createBtn = new Button(() =>
            {
                _service?.CreateClan(_createName, _createTag, _createEmblemId, _createAccentHex, _createDesc, _createRecruitMode, null, _createFactionId);
            });
            createBtn.AddToClassList("pd-btn-primary");
            ApplyClanStarButtonIcon(createBtn, pt ? "FUNDAR CLÃ OFICIALMENTE" : "FOUND CLAN OFFICIALLY", new Color(1f, 246f / 255f, 218f / 255f), 11.5f, 0.9f);
            createBtn.style.width = Length.Percent(100);
            createBtn.style.height = 40;
            previewCard.Add(createBtn);
            rightCol.Add(previewCard);
        }

        private static string FormatPreviewTitle(string tag, string name, bool pt)
        {
            string t = string.IsNullOrWhiteSpace(tag) ? "TAG" : tag.Trim().ToUpperInvariant();
            string n = string.IsNullOrWhiteSpace(name) ? (pt ? "Nome do Clã" : "Clan Name") : name.Trim();
            return $"[{t}]  {n}";
        }

        private void BuildInvitesBody(ClanDetailState state, bool pt)
        {
            var scroll = CreateCleanScroll();
            _body.Add(scroll);

            if (state.MyPendingInvites == null || state.MyPendingInvites.Count == 0)
            {
                var emptyCard = CreateOrnateCard(pt ? "CONVITES DA CHANCELARIA" : "CHANCELLERY INVITES", "0");
                emptyCard.style.alignItems = Align.Center;
                var empty = new Label(pt ? "Você não possui convites de Clã pendentes no momento." : "You have no pending clan invites right now.");
                empty.style.color = new Color(0.80f, 0.88f, 0.96f);
                empty.style.fontSize = 14;
                empty.style.marginBottom = 14;
                emptyCard.Add(empty);

                var browseBtn = new Button(() => { _noClanTab = NoClanTab.Browse; RebuildView(); }) { text = pt ? "◆ EXPLORAR CLÃS ABERTOS" : "◆ BROWSE OPEN CLANS" };
                browseBtn.AddToClassList("pd-btn-cyan");
                emptyCard.Add(browseBtn);
                scroll.Add(emptyCard);
                return;
            }

            for (int i = 0; i < state.MyPendingInvites.Count; i++)
            {
                var inv = state.MyPendingInvites[i];
                long invId = inv.InviteId;
                var card = CreateOrnateCard(null);
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.justifyContent = Justify.SpaceBetween;

                var info = new Label($"[{inv.ClanTag}] {inv.ClanName}  (Nv. {inv.ClanLevel})   ·   {(pt ? "Convidado por" : "Invited by")}: {inv.InvitedByName}");
                info.style.color = Color.white;
                info.style.fontSize = 14;
                info.style.unityFontStyleAndWeight = FontStyle.Bold;
                info.style.whiteSpace = WhiteSpace.Normal;
                info.style.flexShrink = 1;
                card.Add(info);

                var btns = new VisualElement();
                btns.style.flexDirection = FlexDirection.Row;
                btns.style.flexShrink = 0;
                var accept = new Button(() => _service?.RespondInvite(invId, true)) { text = pt ? "✓ ACEITAR" : "✓ ACCEPT" };
                accept.AddToClassList("pd-btn-primary");
                accept.style.marginRight = 8;
                var decline = new Button(() => _service?.RespondInvite(invId, false)) { text = pt ? "✕ RECUSAR" : "✕ DECLINE" };
                decline.AddToClassList("pd-btn-danger");
                btns.Add(accept);
                btns.Add(decline);
                card.Add(btns);
                scroll.Add(card);
            }
        }

        // =========================================================================
        // VISÃO DENTRO DO CLÃ (BANNER MONUMENTAL + 5 ABAS FULL-SCREEN AAA)
        // =========================================================================
        private void BuildInClanHeroBanner(ClanDetailState state, bool pt)
        {
            var c = state.Clan;
            Color accent = ParseHex(c.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);

            var banner = new VisualElement { name = "ClanHeroBanner" };
            banner.AddToClassList("pd-clan-hero-banner");
            var bannerTex = LoadTex(FrameBannerHeaderResource);
            if (bannerTex != null) banner.style.backgroundImage = new StyleBackground(bannerTex);

            var leftGroup = new VisualElement();
            leftGroup.style.flexDirection = FlexDirection.Row;
            leftGroup.style.alignItems = Align.Center;
            leftGroup.style.flexGrow = 1;
            leftGroup.style.flexShrink = 1;
            leftGroup.style.minWidth = 0;

            var crestMed = CreateMedallionCrest(c.EmblemId, 86f, 60f);
            crestMed.style.marginRight = 18;
            leftGroup.Add(crestMed);

            var center = new VisualElement();
            center.style.flexGrow = 1;
            center.style.flexShrink = 1;
            center.style.minWidth = 0;

            var nameRow = new VisualElement();
            nameRow.style.flexDirection = FlexDirection.Row;
            nameRow.style.alignItems = Align.Center;
            nameRow.style.flexWrap = Wrap.Wrap;

            var tagSeal = new Label($"[{c.Tag}]");
            tagSeal.AddToClassList("pd-clan-tag-seal");
            tagSeal.style.backgroundColor = accent;
            nameRow.Add(tagSeal);

            var nameLbl = new Label(c.Name);
            nameLbl.AddToClassList("pd-clan-banner-name");
            nameRow.Add(nameLbl);

            nameRow.Add(CreateFactionPill(c.FactionId, pt));
            nameRow.Add(CreateRoleBadge(state.MyRole, pt));
            center.Add(nameRow);

            var kpiRow = new VisualElement();
            kpiRow.AddToClassList("pd-clan-kpi-row");

            var kLv = new Label($"{(pt ? "NÍVEL" : "LEVEL")} {c.Level}");
            kLv.AddToClassList("pd-clan-kpi-chip");
            kLv.AddToClassList("pd-clan-kpi-chip--gold");
            kpiRow.Add(kLv);

            var kMem = new Label($"{(pt ? "MEMBROS" : "MEMBERS")}: {c.MemberCount}/{c.MaxMembers} ({c.OnlineCount} online)");
            kMem.AddToClassList("pd-clan-kpi-chip");
            kpiRow.Add(kMem);

            var kVault = new Label($"{(pt ? "COFRE" : "TREASURY")}: {c.TreasurySovereigns:N0} SOB");
            kVault.AddToClassList("pd-clan-kpi-chip");
            kVault.AddToClassList("pd-clan-kpi-chip--gold");
            kpiRow.Add(kVault);

            var kWar = new Label($"{c.WarPoints:N0} pts  ·  {c.WarWins}V/{c.WarLosses}D  ·  {c.TerritoriesHeld} {(pt ? "setor" : "sector")}{(c.TerritoriesHeld == 1 ? "" : "es")}");
            kWar.AddToClassList("pd-clan-kpi-chip");
            kWar.AddToClassList("pd-clan-kpi-chip--cyan");
            AttachLeadingLabelStar(kWar, 11f, 8f, 4f);
            kpiRow.Add(kWar);
            center.Add(kpiRow);

            float prog01 = OnlineChatAndClanRules.ComputeLevelProgress01(c.Level, c.Xp);
            var xpRow = new VisualElement();
            xpRow.AddToClassList("pd-clan-xp-row");
            var xpTrack = new VisualElement();
            xpTrack.AddToClassList("pd-clan-xp-track");
            var xpFill = new VisualElement();
            xpFill.AddToClassList("pd-clan-xp-fill");
            xpFill.style.width = Length.Percent(Mathf.Clamp(prog01 * 100f, 2f, 100f));
            xpFill.style.backgroundColor = accent;
            xpTrack.Add(xpFill);
            xpRow.Add(xpTrack);

            var xpLbl = new Label($"XP DO CLÃ: {c.Xp:N0}  ({Mathf.RoundToInt(prog01 * 100f)}%  ▸  NV. {Math.Min(OnlineChatAndClanRules.MaxClanLevel, c.Level + 1)})");
            xpLbl.style.fontSize = 11;
            xpLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            xpLbl.style.color = new Color(0.76f, 0.90f, 0.98f);
            xpRow.Add(xpLbl);
            center.Add(xpRow);

            leftGroup.Add(center);
            banner.Add(leftGroup);

            var chatBtn = new Button(() =>
            {
                Close();
                _onOpenClanChatRequested?.Invoke();
            });
            chatBtn.AddToClassList("pd-btn-cyan");
            ApplyClanStarButtonIcon(chatBtn, pt ? "CHAT DO CLÃ" : "CLAN CHAT", new Color(232f / 255f, 253f / 255f, 1f), 11f, 0.8f);
            chatBtn.style.height = 36;
            chatBtn.style.flexShrink = 0;
            chatBtn.style.marginLeft = 14;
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

            AddNavButton(pt ? "◆ VISÃO GERAL & COFRE" : "◆ OVERVIEW & TREASURY", _inClanTab == InClanTab.Overview, () =>
            {
                _inClanTab = InClanTab.Overview;
                _service?.RefreshClanActivity();
                RebuildView();
            });
            AddNavButton(pt ? $"MEMBROS ({state.Members.Count}/{state.Clan.MaxMembers})" : $"MEMBERS ({state.Members.Count}/{state.Clan.MaxMembers})",
                _inClanTab == InClanTab.Members, () => { _inClanTab = InClanTab.Members; RebuildView(); });
            AddNavButton(pt ? $"GUERRAS & FACÇÕES{(openWars > 0 ? $" ({openWars})" : "")}" : $"WARS & FACTIONS{(openWars > 0 ? $" ({openWars})" : "")}",
                _inClanTab == InClanTab.FactionWar, () =>
                {
                    _inClanTab = InClanTab.FactionWar;
                    _service?.RefreshFactionConflict();
                    _service?.RefreshClanWars();
                    _service?.SearchClans("");
                    RebuildView();
                }, useStarIcon: true);
            AddNavButton(pt ? "★ RANKING" : "★ RANKING", _inClanTab == InClanTab.Ranking, () =>
            {
                _inClanTab = InClanTab.Ranking;
                _service?.RefreshFactionConflict();
                _service?.RefreshClanLeaderboard(_rankFactionFilter);
                RebuildView();
            });
            AddNavButton(pt ? $"GESTÃO{(reqCount > 0 ? $" ({reqCount})" : "")}" : $"MANAGE{(reqCount > 0 ? $" ({reqCount})" : "")}",
                _inClanTab == InClanTab.Manage, () => { _inClanTab = InClanTab.Manage; RebuildView(); });
        }

        // --- ABA 1: VISÃO GERAL & COFRE (DASHBOARD 2 COLUNAS) ---
        private void BuildInClanOverviewBody(ClanDetailState state, bool pt, int gold)
        {
            var split = new VisualElement();
            split.AddToClassList("pd-clan-split");
            _body.Add(split);

            // Coluna Esquerda (56%): MOTD + Cofre Imperial + Crônica de Atividades
            var leftCol = new VisualElement();
            leftCol.AddToClassList("pd-clan-col-left");
            var leftScroll = CreateCleanScroll();
            leftCol.Add(leftScroll);
            split.Add(leftCol);

            // 1) MOTD & Lema
            var motdCard = CreateOrnateCard(pt ? "◆ MENSAGEM DO DIA (MOTD)" : "◆ MESSAGE OF THE DAY", pt ? "EDITO DA ORDEM" : "ORDER EDICT");
            var motdBody = new Label(string.IsNullOrEmpty(state.Clan.Motd)
                ? (pt ? "Sem aviso definido pela liderança." : "No announcement set by leadership.")
                : state.Clan.Motd);
            motdBody.style.fontSize = 15;
            motdBody.style.unityFontStyleAndWeight = FontStyle.Bold;
            motdBody.style.color = new Color(1f, 0.94f, 0.76f);
            motdBody.style.whiteSpace = WhiteSpace.Normal;
            motdCard.Add(motdBody);

            if (!string.IsNullOrEmpty(state.Clan.Description))
            {
                var descLbl = new Label(state.Clan.Description);
                descLbl.style.fontSize = 12.5f;
                descLbl.style.color = new Color(0.80f, 0.88f, 0.96f);
                descLbl.style.marginTop = 6;
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                motdCard.Add(descLbl);
            }

            if (OnlineChatAndClanRules.CanEditSettings(state.MyRole))
            {
                var editShortcut = new Button(() => { _inClanTab = InClanTab.Manage; RebuildView(); })
                { text = pt ? "▸ EDITAR AVISO NA GESTÃO" : "▸ EDIT IN MANAGE" };
                editShortcut.AddToClassList("pd-clan-chip");
                editShortcut.style.alignSelf = Align.FlexStart;
                editShortcut.style.marginTop = 10;
                editShortcut.style.marginBottom = 0;
                motdCard.Add(editShortcut);
            }
            leftScroll.Add(motdCard);

            // 2) Cofre Imperial & Doação (card destacado ouro!)
            var donateCard = CreateOrnateCard(
                pt ? "COFRE DO CLÃ & DOAÇÃO DE SOBERANOS" : "CLAN TREASURY & DONATIONS",
                $"{state.Clan.TreasurySovereigns:N0} SOB",
                featuredGold: true,
                useStarIcon: true);

            var donateSub = new Label(pt
                ? $"Cada 1 SOB doado gera +1 XP para evoluir o Clã e soma na sua Contribuição. Seu saldo atual: {gold:N0} SOB."
                : $"Every 1 SOB donated grants +1 Clan XP and increases your Contribution. Your balance: {gold:N0} SOB.");
            donateSub.style.fontSize = 12;
            donateSub.style.color = new Color(0.86f, 0.92f, 0.98f);
            donateSub.style.whiteSpace = WhiteSpace.Normal;
            donateSub.style.marginBottom = 10;
            donateCard.Add(donateSub);

            var donateRow = new VisualElement();
            donateRow.style.flexDirection = FlexDirection.Row;
            donateRow.style.flexWrap = Wrap.Wrap;
            donateRow.style.alignItems = Align.Center;
            int[] amounts = { 100, 500, 1000, 5000 };
            for (int i = 0; i < amounts.Length; i++)
            {
                int amt = amounts[i];
                var btn = new Button(() => _service?.DonateToClan(amt)) { text = $"+ {amt:N0} SOB" };
                btn.AddToClassList("pd-btn-primary");
                btn.style.marginRight = 8;
                btn.style.marginBottom = 6;
                btn.SetEnabled(gold >= amt || _session == null);
                donateRow.Add(btn);
            }
            donateCard.Add(donateRow);

            // Doação personalizada para usabilidade rápida
            var customRow = new VisualElement();
            customRow.style.flexDirection = FlexDirection.Row;
            customRow.style.alignItems = Align.Center;
            customRow.style.marginTop = 4;
            var customField = new TextField { value = _customDonateText, maxLength = 7 };
            customField.AddToClassList("pd-chat-input");
            customField.style.maxWidth = 160;
            customField.style.marginRight = 8;
            customField.RegisterValueChangedCallback(evt => _customDonateText = evt.newValue ?? "");
            customRow.Add(customField);

            var customBtn = new Button(() =>
            {
                if (int.TryParse(_customDonateText.Trim(), out int val) && val > 0)
                {
                    _customDonateText = "";
                    _service?.DonateToClan(val);
                }
                else
                {
                    ShowToast(pt ? "Informe um valor numérico válido de SOB para doar." : "Enter a valid numeric SOB amount.", true);
                }
            }) { text = pt ? "DOAR VALOR" : "CUSTOM DONATE" };
            customBtn.AddToClassList("pd-btn-cyan");
            customRow.Add(customBtn);
            donateCard.Add(customRow);
            leftScroll.Add(donateCard);

            // 3) Crônica de Atividades Recentes
            var actCard = CreateOrnateCard(pt ? "CRÔNICA DE ATIVIDADES DO CLÃ" : "RECENT CLAN CHRONICLE", pt ? "AO VIVO" : "LIVE");
            var acts = _service?.ClanActivityLog;
            if (acts == null || acts.Count == 0)
            {
                var none = new Label(pt ? "Nenhuma atividade registrada nesta sessão ainda." : "No recent activity logged yet.");
                none.style.fontSize = 12;
                none.style.color = new Color(0.74f, 0.84f, 0.94f);
                actCard.Add(none);
            }
            else
            {
                int count = Math.Min(12, acts.Count);
                for (int i = 0; i < count; i++)
                {
                    var a = acts[i];
                    var aRow = new VisualElement();
                    aRow.AddToClassList("pd-activity-row");
                    var aTxt = new Label($"{a.ActorName}: {a.Summary}");
                    aTxt.style.fontSize = 12;
                    aTxt.style.color = new Color(0.92f, 0.96f, 1f);
                    aTxt.style.whiteSpace = WhiteSpace.Normal;
                    aTxt.style.flexShrink = 1;
                    var aTime = new Label(OnlineChatAndClanRules.FormatTimestampHm(a.CreatedAtUtc));
                    aTime.style.fontSize = 10.5f;
                    aTime.style.color = new Color(0.84f, 0.76f, 0.54f);
                    aTime.style.flexShrink = 0;
                    aTime.style.marginLeft = 10;
                    aRow.Add(aTxt);
                    aRow.Add(aTime);
                    actCard.Add(aRow);
                }
            }
            leftScroll.Add(actCard);

            // Coluna Direita (44%): Altar dos 5 Benefícios Passivos do Clã (tudo visível sem scroll!)
            var rightCol = new VisualElement();
            rightCol.AddToClassList("pd-clan-col-right");
            var rightScroll = CreateCleanScroll();
            rightCol.Add(rightScroll);
            split.Add(rightCol);

            int unlockedCount = 0;
            for (int i = 0; i < OnlineChatAndClanRules.ClanPerks.Length; i++)
                if (state.Clan.Level >= OnlineChatAndClanRules.ClanPerks[i].RequiredLevel) unlockedCount++;

            var perksCard = CreateOrnateCard(
                pt ? "★ BENEFÍCIOS PASSIVOS DO CLÃ" : "★ PASSIVE CLAN PERKS",
                $"{unlockedCount}/{OnlineChatAndClanRules.ClanPerks.Length} {(pt ? "ATIVOS" : "ACTIVE")}");

            for (int i = 0; i < OnlineChatAndClanRules.ClanPerks.Length; i++)
            {
                var p = OnlineChatAndClanRules.ClanPerks[i];
                bool unlocked = state.Clan.Level >= p.RequiredLevel;
                var row = new VisualElement();
                row.AddToClassList("pd-clan-perk-row");
                if (unlocked) row.AddToClassList("pd-clan-perk-row--unlocked");

                var lCol = new VisualElement();
                lCol.style.flexShrink = 1;
                string statusGlyph = unlocked ? "✓" : "◇";
                var t = new Label($"{statusGlyph}  [NV. {p.RequiredLevel}]  {(pt ? p.TitlePt : p.TitleEn)}");
                t.style.fontSize = 13;
                t.style.unityFontStyleAndWeight = FontStyle.Bold;
                t.style.color = unlocked ? new Color(0.58f, 1f, 0.78f) : new Color(0.68f, 0.74f, 0.84f);
                var d = new Label(pt ? p.DescriptionPt : p.DescriptionEn);
                d.style.fontSize = 11.5f;
                d.style.color = new Color(0.86f, 0.92f, 0.97f);
                d.style.marginTop = 2;
                d.style.whiteSpace = WhiteSpace.Normal;
                lCol.Add(t);
                lCol.Add(d);
                row.Add(lCol);

                var badge = new Label(p.BonusBadge);
                badge.AddToClassList("pd-clan-kpi-chip");
                if (unlocked) badge.AddToClassList("pd-clan-kpi-chip--gold");
                badge.style.flexShrink = 0;
                badge.style.marginLeft = 10;
                badge.style.marginRight = 0;
                row.Add(badge);

                perksCard.Add(row);
            }
            rightScroll.Add(perksCard);
        }

        // --- ABA 2: MEMBROS (ROSTER FULL-SCREEN COM BUSCA, FILTROS, ORDENAÇÃO & GRADE 2 COLUNAS) ---
        private void BuildInClanMembersBody(ClanDetailState state, bool pt)
        {
            long totalPower = 0;
            long totalDonated = 0;
            int onlineTotal = 0;
            for (int i = 0; i < state.Members.Count; i++)
            {
                totalPower += state.Members[i].PowerScore;
                totalDonated += state.Members[i].DonatedSovereigns;
                if (state.Members[i].IsOnline) onlineTotal++;
            }

            // Barra de Comando do Roster (KPIs + Filtros + Convite inline)
            var toolbar = CreateOrnateCard(null);
            toolbar.style.paddingTop = 12;
            toolbar.style.paddingBottom = 10;
            toolbar.style.marginBottom = 10;

            var topStrip = new VisualElement();
            topStrip.style.flexDirection = FlexDirection.Row;
            topStrip.style.alignItems = Align.Center;
            topStrip.style.justifyContent = Justify.SpaceBetween;
            topStrip.style.flexWrap = Wrap.Wrap;
            topStrip.style.marginBottom = 8;

            var kpis = new VisualElement();
            kpis.style.flexDirection = FlexDirection.Row;
            kpis.style.flexWrap = Wrap.Wrap;
            var k1 = new Label($"{(pt ? "REGISTRADOS" : "ROSTER")}: {state.Members.Count}/{state.Clan.MaxMembers}");
            k1.AddToClassList("pd-clan-kpi-chip");
            var k2 = new Label($"• ONLINE: {onlineTotal}");
            k2.AddToClassList("pd-clan-kpi-chip");
            k2.AddToClassList("pd-clan-kpi-chip--cyan");
            var k3 = new Label($"{(pt ? "PODER TOTAL" : "TOTAL POWER")}: {totalPower:N0}");
            k3.AddToClassList("pd-clan-kpi-chip");
            k3.AddToClassList("pd-clan-kpi-chip--gold");
            var k4 = new Label($"{(pt ? "DOADO AO COFRE" : "DONATED")}: {totalDonated:N0} SOB");
            k4.AddToClassList("pd-clan-kpi-chip");
            kpis.Add(k1); kpis.Add(k2); kpis.Add(k3); kpis.Add(k4);
            topStrip.Add(kpis);

            if (OnlineChatAndClanRules.CanInvite(state.MyRole))
            {
                var invRow = new VisualElement();
                invRow.style.flexDirection = FlexDirection.Row;
                invRow.style.alignItems = Align.Center;

                var invField = new TextField { value = _inviteUsername };
                invField.AddToClassList("pd-chat-input");
                invField.style.width = 230;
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
                    else ShowToast(pt ? "Digite o nome do explorador para convidar." : "Enter explorer username to invite.", true);
                }) { text = pt ? "+ CONVIDAR JOGADOR" : "+ INVITE PLAYER" };
                invBtn.AddToClassList("pd-btn-primary");
                invRow.Add(invBtn);
                topStrip.Add(invRow);
            }
            toolbar.Add(topStrip);

            // Busca local + filtros + ordenação (sem perder foco ao digitar!)
            var filterRow = new VisualElement();
            filterRow.style.flexDirection = FlexDirection.Row;
            filterRow.style.alignItems = Align.Center;
            filterRow.style.flexWrap = Wrap.Wrap;

            var scroll = CreateCleanScroll();
            var grid = new VisualElement();
            grid.AddToClassList("pd-clan-grid-2");
            scroll.Add(grid);

            void PopulateMemberGrid()
            {
                grid.Clear();

                var filtered = new List<ClanMemberInfo>(state.Members.Count);
                string q = (_memberSearchQuery ?? "").Trim();
                for (int i = 0; i < state.Members.Count; i++)
                {
                    var m = state.Members[i];
                    if (_memberFilter == MemberFilterMode.OnlineOnly && !m.IsOnline) continue;
                    if (_memberFilter == MemberFilterMode.LeadershipOnly && m.Role < ClanRole.Officer) continue;
                    if (!string.IsNullOrEmpty(q) &&
                        (m.HeroName == null || m.HeroName.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0))
                        continue;
                    filtered.Add(m);
                }
                filtered.Sort((a, b) =>
                {
                    if (_memberSort == MemberSortMode.Power) return b.PowerScore.CompareTo(a.PowerScore);
                    if (_memberSort == MemberSortMode.Contribution) return b.ContributionXp.CompareTo(a.ContributionXp);
                    int rc = b.Role.CompareTo(a.Role);
                    return rc != 0 ? rc : b.IsOnline.CompareTo(a.IsOnline);
                });

                if (filtered.Count == 0)
                {
                    var emptyCard = CreateOrnateCard(pt ? "NENHUM MEMBRO ENCONTRADO" : "NO MEMBERS MATCHED", "0");
                    emptyCard.style.width = Length.Percent(100);
                    var emptyMsg = new Label(pt
                        ? "Nenhum membro corresponde ao filtro ou nome pesquisado."
                        : "No clan members match the current filter or search text.");
                    emptyMsg.style.fontSize = 12.5f;
                    emptyMsg.style.color = new Color(0.78f, 0.86f, 0.96f);
                    emptyCard.Add(emptyMsg);
                    grid.Add(emptyCard);
                    return;
                }

                string selfId = _service != null ? _service.CurrentAccountId : "";
                for (int i = 0; i < filtered.Count; i++)
                {
                    var m = filtered[i];
                    bool isSelf = string.Equals(m.AccountId, selfId, StringComparison.Ordinal);

                    var card = new VisualElement();
                    card.AddToClassList("pd-clan-member-card");
                    card.AddToClassList("pd-clan-grid-2-item");
                    card.style.borderLeftColor = m.Role == ClanRole.Leader
                        ? new Color(0.96f, 0.80f, 0.38f)
                        : (m.Role == ClanRole.Officer ? new Color(0.74f, 0.56f, 1f) : (m.IsOnline ? new Color(0.32f, 0.90f, 0.72f) : new Color(0.45f, 0.54f, 0.66f)));

                    var topLine = new VisualElement();
                    topLine.style.flexDirection = FlexDirection.Row;
                    topLine.style.alignItems = Align.Center;
                    topLine.style.justifyContent = Justify.SpaceBetween;
                    topLine.style.marginBottom = 6;

                    var identity = new VisualElement();
                    identity.style.flexDirection = FlexDirection.Row;
                    identity.style.alignItems = Align.Center;
                    identity.style.flexShrink = 1;

                    identity.Add(CreateRoleBadge(m.Role, pt));
                    var nameL = new Label($"{m.HeroName}  ·  Nv. {m.HeroLevel}");
                    nameL.style.fontSize = 14;
                    nameL.style.unityFontStyleAndWeight = FontStyle.Bold;
                    nameL.style.color = m.IsOnline ? Color.white : new Color(0.68f, 0.74f, 0.84f);
                    identity.Add(nameL);
                    topLine.Add(identity);

                    var statusL = new Label(m.IsOnline ? "• ONLINE" : "◇ OFFLINE");
                    statusL.style.fontSize = 10.5f;
                    statusL.style.unityFontStyleAndWeight = FontStyle.Bold;
                    statusL.style.color = m.IsOnline ? new Color(0.42f, 0.96f, 0.68f) : new Color(0.56f, 0.64f, 0.76f);
                    topLine.Add(statusL);
                    card.Add(topLine);

                    var metrics = new VisualElement();
                    metrics.style.flexDirection = FlexDirection.Row;
                    metrics.style.flexWrap = Wrap.Wrap;
                    metrics.style.alignItems = Align.Center;
                    var m1 = new Label($"{(pt ? "PODER" : "POWER")}: {m.PowerScore:N0}");
                    m1.AddToClassList("pd-clan-kpi-chip");
                    var m2 = new Label($"XP: {m.ContributionXp:N0}");
                    m2.AddToClassList("pd-clan-kpi-chip");
                    m2.AddToClassList("pd-clan-kpi-chip--cyan");
                    var m3 = new Label($"{(pt ? "DOOU" : "DONATED")}: {m.DonatedSovereigns:N0} SOB");
                    m3.AddToClassList("pd-clan-kpi-chip");
                    m3.AddToClassList("pd-clan-kpi-chip--gold");
                    metrics.Add(m1); metrics.Add(m2); metrics.Add(m3);
                    card.Add(metrics);

                    if (!isSelf && (OnlineChatAndClanRules.CanManageRoles(state.MyRole) || OnlineChatAndClanRules.CanKick(state.MyRole, m.Role)))
                    {
                        var actions = new VisualElement();
                        actions.style.flexDirection = FlexDirection.Row;
                        actions.style.flexWrap = Wrap.Wrap;
                        actions.style.marginTop = 8;
                        string targetId = m.AccountId;

                        if (OnlineChatAndClanRules.CanManageRoles(state.MyRole))
                        {
                            if (m.Role < ClanRole.Officer)
                            {
                                ClanRole nextRole = m.Role == ClanRole.Member ? ClanRole.Veteran : ClanRole.Officer;
                                var prom = new Button(() => _service?.SetMemberRole(targetId, nextRole)) { text = pt ? "▸ PROMOVER" : "▸ PROMOTE" };
                                prom.AddToClassList("pd-btn-cyan");
                                prom.AddToClassList("pd-btn-sm");
                                prom.style.marginRight = 6;
                                actions.Add(prom);
                            }
                            if (m.Role > ClanRole.Member)
                            {
                                ClanRole prevRole = m.Role == ClanRole.Officer ? ClanRole.Veteran : ClanRole.Member;
                                var dem = new Button(() => _service?.SetMemberRole(targetId, prevRole)) { text = pt ? "REBAIXAR" : "DEMOTE" };
                                dem.AddToClassList("pd-clan-chip");
                                dem.style.marginBottom = 0;
                                actions.Add(dem);
                            }
                            var lead = new Button(() => _service?.SetMemberRole(targetId, ClanRole.Leader)) { text = pt ? "★ LÍDER" : "★ LEADER" };
                            lead.AddToClassList("pd-btn-primary");
                            lead.AddToClassList("pd-btn-sm");
                            lead.style.marginRight = 6;
                            actions.Add(lead);
                        }

                        if (OnlineChatAndClanRules.CanKick(state.MyRole, m.Role))
                        {
                            var kick = new Button(() => _service?.KickMember(targetId)) { text = pt ? "✕ EXPULSAR" : "✕ KICK" };
                            kick.AddToClassList("pd-btn-danger");
                            kick.AddToClassList("pd-btn-sm");
                            actions.Add(kick);
                        }
                        card.Add(actions);
                    }

                    grid.Add(card);
                }
            }

            var mSearch = new TextField { value = _memberSearchQuery };
            mSearch.AddToClassList("pd-chat-input");
            mSearch.style.width = 220;
            mSearch.style.marginRight = 10;
            mSearch.RegisterValueChangedCallback(evt =>
            {
                _memberSearchQuery = evt.newValue ?? "";
                PopulateMemberGrid();
            });
            filterRow.Add(mSearch);

            filterRow.Add(CreateChip(pt ? "TODOS" : "ALL", _memberFilter == MemberFilterMode.All, () => { _memberFilter = MemberFilterMode.All; RebuildView(); }));
            filterRow.Add(CreateChip(pt ? "• ONLINE" : "• ONLINE", _memberFilter == MemberFilterMode.OnlineOnly, () => { _memberFilter = MemberFilterMode.OnlineOnly; RebuildView(); }));
            filterRow.Add(CreateChip(pt ? "★ LIDERANÇA" : "★ OFFICERS", _memberFilter == MemberFilterMode.LeadershipOnly, () => { _memberFilter = MemberFilterMode.LeadershipOnly; RebuildView(); }));

            var sortLbl = new Label(pt ? "ORDENAR:" : "SORT:");
            sortLbl.style.fontSize = 10.5f;
            sortLbl.style.color = new Color(0.76f, 0.84f, 0.94f);
            sortLbl.style.marginLeft = 10;
            sortLbl.style.marginRight = 6;
            filterRow.Add(sortLbl);

            filterRow.Add(CreateChip(pt ? "PATENTE" : "RANK", _memberSort == MemberSortMode.Role, () => { _memberSort = MemberSortMode.Role; RebuildView(); }));
            filterRow.Add(CreateChip(pt ? "PODER" : "POWER", _memberSort == MemberSortMode.Power, () => { _memberSort = MemberSortMode.Power; RebuildView(); }));
            filterRow.Add(CreateChip(pt ? "CONTRIBUIÇÃO" : "CONTRIB.", _memberSort == MemberSortMode.Contribution, () => { _memberSort = MemberSortMode.Contribution; RebuildView(); }));
            toolbar.Add(filterRow);
            _body.Add(toolbar);
            _body.Add(scroll);

            PopulateMemberGrid();
        }

        // --- ABA 3: GUERRAS & FACÇÕES (SALA DE GUERRA FULL-SCREEN 2 COLUNAS) ---
        private void BuildFactionConflictAndWarsBody(ClanDetailState clanState, bool pt, int gold)
        {
            var ov = _service?.CurrentFactionOverview ?? FactionConflictRules.CreateDefaultLocalOverview();
            var profile = ov.PlayerProfile ?? new PlayerFactionProfile();

            // Banner de Temporada no topo
            var seasonBar = CreateOrnateCard(null);
            seasonBar.style.paddingTop = 10;
            seasonBar.style.paddingBottom = 10;
            seasonBar.style.marginBottom = 10;
            seasonBar.style.flexDirection = FlexDirection.Row;
            seasonBar.style.alignItems = Align.Center;
            seasonBar.style.justifyContent = Justify.SpaceBetween;
            seasonBar.style.flexWrap = Wrap.Wrap;

            var sLeft = new VisualElement();
            sLeft.style.flexShrink = 1;
            var sTitle = new Label($"{(ov.Season != null && !string.IsNullOrEmpty(ov.Season.Title) ? ov.Season.Title : "Temporada I — Guerra do Éter Partido")}");
            sTitle.AddToClassList("pd-clan-card-title");
            sTitle.style.fontSize = 15;
            sTitle.style.marginBottom = 0;
            var sTitleRow = CreateClanStarRow(sTitle, 13f, 6f);
            sTitleRow.style.marginBottom = 4;
            sLeft.Add(sTitleRow);

            var pRow = new VisualElement();
            pRow.style.flexDirection = FlexDirection.Row;
            pRow.style.alignItems = Align.Center;
            pRow.style.flexWrap = Wrap.Wrap;
            if (profile.HasPledged)
            {
                pRow.Add(CreateFactionPill(profile.FactionId, pt));
                var pStats = new Label(
                    $"{(pt ? "Patente Bélica" : "War Rank")}: {profile.RankLabel}   ·   " +
                    $"{(pt ? "Mérito" : "Merit")}: {profile.SeasonMerit:N0} / {profile.NextRankMerit:N0}   ·   " +
                    $"{(pt ? "Conquistas" : "Captures")}: {profile.SectorsCaptured}");
                pStats.style.fontSize = 11.5f;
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
                    ? "Jure lealdade a uma das 5 Facções Galácticas ao lado para conquistar setores e liberar bônus permanentes!"
                    : "Pledge allegiance to one of the 5 Galactic Factions to capture sectors and earn permanent buffs!");
                noPledge.style.fontSize = 12;
                noPledge.style.color = new Color(1f, 0.90f, 0.64f);
                noPledge.style.whiteSpace = WhiteSpace.Normal;
                pRow.Add(noPledge);
            }
            sLeft.Add(pRow);
            seasonBar.Add(sLeft);

            var refreshBtn = new Button(() =>
            {
                _service?.RefreshFactionConflict();
                _service?.RefreshClanWars();
            });
            refreshBtn.AddToClassList("pd-btn-cyan");
            ApplyClanStarButtonIcon(refreshBtn, pt ? "ATUALIZAR FRONTE" : "REFRESH FRONT", new Color(232f / 255f, 253f / 255f, 1f), 11f, 0.8f);
            refreshBtn.style.flexShrink = 0;
            seasonBar.Add(refreshBtn);
            _body.Add(seasonBar);

            // Split Sala de Guerra: Esquerda (5 Facções + Guerras de Clã) | Direita (Grade Tática 2x3 de Setores)
            var split = new VisualElement();
            split.AddToClassList("pd-clan-split");
            _body.Add(split);

            var leftCol = new VisualElement();
            leftCol.AddToClassList("pd-clan-col-right"); // 45%
            leftCol.style.marginRight = 14;
            var leftScroll = CreateCleanScroll();
            leftCol.Add(leftScroll);
            split.Add(leftCol);

            var rightCol = new VisualElement();
            rightCol.AddToClassList("pd-clan-col-left"); // 55%
            rightCol.style.marginRight = 0;
            var rightScroll = CreateCleanScroll();
            rightCol.Add(rightScroll);
            split.Add(rightCol);

            // Esquerda 1: As 5 Facções Galácticas
            var factionsCard = CreateOrnateCard(pt ? "AS 5 FACÇÕES GALÁCTICAS" : "THE 5 GALACTIC FACTIONS", pt ? "DOMÍNIO" : "DOMINANCE");
            for (int i = 0; i < ov.Factions.Count; i++)
            {
                var f = ov.Factions[i];
                Color fCol = ParseHex(f.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                bool isMine = profile.HasPledged && string.Equals(profile.FactionId, f.FactionId, StringComparison.OrdinalIgnoreCase);

                var row = new VisualElement();
                row.AddToClassList("pd-sector-card");
                row.style.marginBottom = 8;
                row.style.borderLeftColor = fCol;
                if (isMine) row.style.backgroundColor = new Color(0.08f, 0.20f, 0.28f, 0.88f);

                var rTop = new VisualElement();
                rTop.style.flexDirection = FlexDirection.Row;
                rTop.style.alignItems = Align.Center;
                rTop.style.justifyContent = Justify.SpaceBetween;

                var fTitle = new Label($"[{f.ShortTag}] {(pt ? f.Name : (string.IsNullOrEmpty(f.NameEn) ? f.Name : f.NameEn))}  ·  {f.PerkBadge}");
                fTitle.style.fontSize = 12.5f;
                fTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                fTitle.style.color = fCol;
                fTitle.style.flexShrink = 1;
                fTitle.style.whiteSpace = WhiteSpace.Normal;
                rTop.Add(fTitle);

                string capFaction = f.FactionId;
                var pledgeBtn = new Button(() => _service?.PledgeFaction(capFaction))
                {
                    text = isMine ? (pt ? "✓ SUA FACÇÃO" : "✓ PLEDGED") : (profile.HasPledged ? (pt ? "TROCAR" : "SWITCH") : (pt ? "JURAR" : "PLEDGE"))
                };
                pledgeBtn.AddToClassList(isMine ? "pd-clan-chip" : "pd-btn-primary");
                pledgeBtn.AddToClassList("pd-btn-sm");
                pledgeBtn.style.marginBottom = 0;
                pledgeBtn.style.marginLeft = 8;
                pledgeBtn.SetEnabled(!isMine);
                rTop.Add(pledgeBtn);
                row.Add(rTop);

                var fMeta = new Label($"{(pt ? "Setores" : "Sectors")}: {f.ControlledSectors}  ·  {(pt ? "Influência" : "Influence")}: {f.TotalInfluence:N0} ({f.DominancePercent:0.#}%)  ·  {(pt ? "Clãs" : "Clans")}: {f.ClanCount}");
                fMeta.style.fontSize = 10.5f;
                fMeta.style.color = new Color(0.80f, 0.88f, 0.96f);
                fMeta.style.marginTop = 2;
                row.Add(fMeta);

                var track = new VisualElement();
                track.AddToClassList("pd-faction-bar-track");
                var fill = new VisualElement();
                fill.AddToClassList("pd-faction-bar-fill");
                fill.style.width = Length.Percent(Mathf.Clamp(f.DominancePercent, 2f, 100f));
                fill.style.backgroundColor = fCol;
                track.Add(fill);
                row.Add(track);

                factionsCard.Add(row);
            }
            leftScroll.Add(factionsCard);

            // Esquerda 2: Guerras de Clã (se em Clã)
            if (clanState != null && clanState.InClan && clanState.Clan != null)
                BuildClanWarsSection(leftScroll, clanState, pt);

            // Direita: Grade Tática 2x3 dos 6 Setores Galácticos em Disputa
            var sectorsCard = CreateOrnateCard(pt ? "MAPA TÁTICO — SETORES EM DISPUTA" : "TACTICAL MAP — CONTESTED SECTORS", $"{ov.Sectors.Count} {(pt ? "FRENTES" : "FRONTS")}");
            var sGrid = new VisualElement();
            sGrid.AddToClassList("pd-clan-grid-2");
            sectorsCard.Add(sGrid);

            for (int i = 0; i < ov.Sectors.Count; i++)
            {
                var s = ov.Sectors[i];
                Color ctrlCol = ParseHex(s.ControllingFactionHex, new Color(0.56f, 0.65f, 0.72f));

                var sCard = new VisualElement();
                sCard.AddToClassList("pd-sector-card");
                sCard.AddToClassList("pd-clan-grid-2-item");
                sCard.style.borderLeftColor = ctrlCol;

                var headRow = new VisualElement();
                headRow.style.flexDirection = FlexDirection.Row;
                headRow.style.alignItems = Align.Center;
                headRow.style.justifyContent = Justify.SpaceBetween;
                headRow.style.marginBottom = 4;

                var sName = new Label($"[T{s.Tier}] {s.Name}");
                sName.style.fontSize = 13.5f;
                sName.style.unityFontStyleAndWeight = FontStyle.Bold;
                sName.style.color = Color.white;
                headRow.Add(sName);

                var buffLbl = new Label(s.BonusLabel);
                buffLbl.style.fontSize = 10.5f;
                buffLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                buffLbl.style.color = new Color(1f, 0.86f, 0.44f);
                headRow.Add(buffLbl);
                sCard.Add(headRow);

                var tagRow = new VisualElement();
                tagRow.style.flexDirection = FlexDirection.Row;
                tagRow.style.alignItems = Align.Center;
                tagRow.style.flexWrap = Wrap.Wrap;
                tagRow.style.marginBottom = 4;
                tagRow.Add(CreateFactionPill(s.ControllingFactionId, pt));
                if (s.IsContested)
                {
                    var cont = new Label(pt ? "EM DISPUTA" : "CONTESTED");
                    cont.AddToClassList("pd-contested-badge");
                    AttachLeadingLabelStar(cont, 10f, 6f, 3.5f);
                    tagRow.Add(cont);
                }
                sCard.Add(tagRow);

                int topPts = s.Influences != null && s.Influences.Count > 0 ? s.Influences[0].Points : 0;
                string topFacName = s.Influences != null && s.Influences.Count > 0 && topPts > 0 ? s.Influences[0].FactionName : (pt ? "Nenhuma" : "None");
                string clanHolder = !string.IsNullOrEmpty(s.ControllingClanTag) ? $" · [{s.ControllingClanTag}]" : "";

                var sMeta = new Label($"{s.RegionLabel}{clanHolder}\n{(pt ? "Líder" : "Leader")}: {topFacName} ({topPts:N0}/{s.CaptureThreshold:N0})");
                sMeta.style.fontSize = 10.5f;
                sMeta.style.color = new Color(0.80f, 0.88f, 0.96f);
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
                actRow.style.flexWrap = Wrap.Wrap;
                actRow.style.marginTop = 6;

                string capSecId = s.SectorId;
                var assaultBtn = new Button(() => _service?.ContributeToSector(capSecId, FactionContributionActionType.Skirmish));
                assaultBtn.AddToClassList("pd-btn-cyan");
                assaultBtn.AddToClassList("pd-btn-sm");
                ApplyClanStarButtonIcon(assaultBtn, pt ? "ASSALTO (+60)" : "ASSAULT (+60)", new Color(232f / 255f, 253f / 255f, 1f), 10.5f, 0.8f, iconSize: 11f, gap: 4f);
                assaultBtn.style.marginRight = 6;
                actRow.Add(assaultBtn);

                var supplyBtn = new Button(() => _service?.ContributeToSector(capSecId, FactionContributionActionType.SupplyDrop, 500))
                { text = pt ? "◆ SUPRIMENTOS (500)" : "◆ SUPPLIES (500)" };
                supplyBtn.AddToClassList("pd-btn-primary");
                supplyBtn.AddToClassList("pd-btn-sm");
                supplyBtn.SetEnabled(gold >= 500 || _session == null);
                actRow.Add(supplyBtn);

                sCard.Add(actRow);
                sGrid.Add(sCard);
            }
            rightScroll.Add(sectorsCard);
        }

        private void BuildClanWarsSection(ScrollView container, ClanDetailState state, bool pt)
        {
            var warsCard = CreateOrnateCard(pt ? "GUERRAS DE CLÃ & DESAFIOS" : "CLAN WARS & CHALLENGES", pt ? "ESCROW" : "ESCROW", useStarIcon: true);
            var wars = _service?.ClanWars;
            if (wars == null || wars.Count == 0)
            {
                var none = new Label(pt ? "Nenhuma Guerra ativa. Desafie um Clã rival abaixo." : "No active Clan Wars. Challenge a rival clan below.");
                none.style.fontSize = 11.5f;
                none.style.color = new Color(0.80f, 0.88f, 0.96f);
                none.style.marginBottom = 8;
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

                    var wTop = new Label($"[{FactionConflictRules.GetWarStatusLabel(w.Status, pt)}]  [{w.AttackerTag}] {w.AttackerScore}  ×  {w.DefenderScore} [{w.DefenderTag}]");
                    wTop.style.fontSize = 13;
                    wTop.style.unityFontStyleAndWeight = FontStyle.Bold;
                    wTop.style.color = Color.white;
                    wTop.style.whiteSpace = WhiteSpace.Normal;
                    wc.Add(wTop);

                    var wSub = new Label($"{(pt ? "Meta" : "Target")}: {w.TargetScore} pts  ·  {(pt ? "Aposta" : "Wager")}: {w.WagerSovereigns:N0} SOB");
                    wSub.style.fontSize = 10.5f;
                    wSub.style.color = new Color(0.88f, 0.88f, 0.96f);
                    wSub.style.marginTop = 2;
                    wc.Add(wSub);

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
                    btnRow.style.flexWrap = Wrap.Wrap;
                    btnRow.style.marginTop = 6;

                    bool isDefender = string.Equals(w.DefenderClanId, state.Clan.ClanId, StringComparison.Ordinal);
                    if (w.Status == ClanWarStatus.Pending && isDefender && FactionConflictRules.CanDeclareOrRespondWar(state.MyRole))
                    {
                        var acc = new Button(() => _service?.RespondClanWar(wid, true)) { text = pt ? "✓ ACEITAR" : "✓ ACCEPT" };
                        acc.AddToClassList("pd-btn-primary"); acc.AddToClassList("pd-btn-sm"); acc.style.marginRight = 6;
                        var dec = new Button(() => _service?.RespondClanWar(wid, false)) { text = pt ? "✕ RECUSAR" : "✕ DECLINE" };
                        dec.AddToClassList("pd-btn-danger"); dec.AddToClassList("pd-btn-sm");
                        btnRow.Add(acc); btnRow.Add(dec);
                    }
                    else if (w.Status == ClanWarStatus.Active)
                    {
                        var skBtn = new Button(() => _service?.SubmitClanWarScore(wid, FactionContributionActionType.Skirmish));
                        skBtn.AddToClassList("pd-btn-cyan"); skBtn.AddToClassList("pd-btn-sm"); skBtn.style.marginRight = 6;
                        ApplyClanStarButtonIcon(skBtn, pt ? "ESCARAMUÇA (+35)" : "SKIRMISH (+35)", new Color(232f / 255f, 253f / 255f, 1f), 10.5f, 0.8f, iconSize: 11f, gap: 4f);
                        var rdBtn = new Button(() => _service?.SubmitClanWarScore(wid, FactionContributionActionType.Raid)) { text = pt ? "★ INCURSÃO (+85)" : "★ RAID (+85)" };
                        rdBtn.AddToClassList("pd-btn-primary"); rdBtn.AddToClassList("pd-btn-sm");
                        btnRow.Add(skBtn); btnRow.Add(rdBtn);
                    }
                    else if (w.Status == ClanWarStatus.Finished)
                    {
                        string winTxt = string.IsNullOrEmpty(w.WinnerClanId)
                            ? (pt ? "Empate — Apostas devolvidas." : "Draw — Wagers refunded.")
                            : (w.WinnerClanId == state.Clan.ClanId ? (pt ? "★ VITÓRIA DO SEU CLÃ!" : "★ VICTORY!") : (pt ? "Derrota nesta guerra." : "Defeat."));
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

            if (FactionConflictRules.CanDeclareOrRespondWar(state.MyRole))
            {
                var declTitle = new Label(pt ? "DECLARAR NOVA GUERRA" : "DECLARE NEW WAR");
                declTitle.AddToClassList("pd-clan-card-title");
                declTitle.style.marginTop = 8;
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
                    var noRival = new Label(pt ? "Nenhum Clã rival encontrado no diretório ainda." : "No rival clans in directory yet.");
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
                    rivalRow.style.marginBottom = 6;
                    for (int i = 0; i < Math.Min(8, rivals.Count); i++)
                    {
                        var r = rivals[i];
                        string capId = r.ClanId;
                        rivalRow.Add(CreateChip($"[{r.Tag}] {r.Name}", string.Equals(_selectedWarTargetClanId, capId, StringComparison.Ordinal),
                            () => { _selectedWarTargetClanId = capId; RebuildView(); }));
                    }
                    warsCard.Add(rivalRow);

                    var wagerRow = new VisualElement();
                    wagerRow.style.flexDirection = FlexDirection.Row;
                    wagerRow.style.flexWrap = Wrap.Wrap;
                    wagerRow.style.alignItems = Align.Center;
                    int[] wagers = { 0, 500, 1500 };
                    for (int i = 0; i < wagers.Length; i++)
                    {
                        int wAmt = wagers[i];
                        wagerRow.Add(CreateChip(wAmt == 0 ? (pt ? "Sem Aposta" : "No Wager") : $"{wAmt:N0} SOB", _selectedWarWager == wAmt,
                            () => { _selectedWarWager = wAmt; RebuildView(); }));
                    }
                    var declBtn = new Button(() => _service?.DeclareClanWar(_selectedWarTargetClanId, _selectedWarWager, 300, 24));
                    declBtn.AddToClassList("pd-btn-danger");
                    ApplyClanStarButtonIcon(declBtn, pt ? "DECLARAR GUERRA" : "DECLARE WAR", new Color(1f, 224f / 255f, 228f / 255f), 11f, 0.8f);
                    declBtn.style.marginLeft = 4;
                    wagerRow.Add(declBtn);
                    warsCard.Add(wagerRow);
                }
            }
            container.Add(warsCard);
        }

        // --- ABA 4: RANKING GALÁCTICO (SALÃO DAS LENDAS + PÓDIO TOP-3 MONUMENTAL) ---
        private void BuildRankingBody(bool pt)
        {
            var filterCard = CreateOrnateCard(null);
            filterCard.style.paddingTop = 10;
            filterCard.style.paddingBottom = 8;
            filterCard.style.marginBottom = 10;
            var fRow = new VisualElement();
            fRow.style.flexDirection = FlexDirection.Row;
            fRow.style.flexWrap = Wrap.Wrap;
            fRow.style.alignItems = Align.Center;

            fRow.Add(CreateChip(pt ? "★ TODAS AS FACÇÕES" : "★ ALL FACTIONS", string.IsNullOrEmpty(_rankFactionFilter), () =>
            {
                _rankFactionFilter = "";
                _service?.RefreshClanLeaderboard("");
                RebuildView();
            }));
            for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
            {
                var f = FactionConflictRules.Factions[i];
                string capId = f.FactionId;
                Color fCol = ParseHex(f.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                fRow.Add(CreateChip($"[{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}",
                    string.Equals(_rankFactionFilter, capId, StringComparison.OrdinalIgnoreCase), () =>
                    {
                        _rankFactionFilter = capId;
                        _service?.RefreshClanLeaderboard(capId);
                        RebuildView();
                    }, fCol));
            }
            filterCard.Add(fRow);
            _body.Add(filterCard);

            var scroll = CreateCleanScroll();
            _body.Add(scroll);

            var clans = _service?.ClanLeaderboard;
            if (clans == null || clans.Count == 0)
                clans = _service?.CurrentFactionOverview?.TopClans;

            if (clans == null || clans.Count == 0)
            {
                var emptyCard = CreateOrnateCard(pt ? "★ SALÃO DAS LENDAS" : "★ HALL OF LEGENDS", "TOP 0");
                var empty = new Label(pt ? "Nenhum Clã ranqueado nesta categoria ainda." : "No ranked clans yet.");
                empty.style.color = new Color(0.76f, 0.84f, 0.94f);
                emptyCard.Add(empty);
                scroll.Add(emptyCard);
                return;
            }

            // Pódio Top-3 Monumental!
            int podiumCount = Math.Min(3, clans.Count);
            var podiumRow = new VisualElement();
            podiumRow.AddToClassList("pd-clan-podium-row");
            for (int i = 0; i < podiumCount; i++)
            {
                var c = clans[i];
                Color accent = ParseHex(c.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                var pCard = new VisualElement();
                pCard.AddToClassList("pd-clan-podium-card");
                if (i == 0)
                {
                    pCard.AddToClassList("pd-clan-podium-card--first");
                    var podTex = LoadTex(FramePodiumGoldResource);
                    if (podTex != null) pCard.style.backgroundImage = new StyleBackground(podTex);
                }
                else if (i == 1) pCard.AddToClassList("pd-clan-podium-card--silver");
                else pCard.AddToClassList("pd-clan-podium-card--bronze");

                var rankTag = new Label(i == 0 ? "★ #1 CAMPEÃO" : (i == 1 ? "◆ #2 VICE-LÍDER" : "◆ #3 PÓDIO"));
                rankTag.style.fontSize = 11.5f;
                rankTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                rankTag.style.letterSpacing = 1.4f;
                rankTag.style.color = i == 0 ? new Color(1f, 0.86f, 0.40f) : (i == 1 ? new Color(0.76f, 0.90f, 1f) : new Color(0.92f, 0.66f, 0.44f));
                rankTag.style.marginBottom = 8;
                pCard.Add(rankTag);

                var med = CreateMedallionCrest(c.EmblemId, i == 0 ? 94f : 78f, i == 0 ? 66f : 54f);
                med.style.marginBottom = 8;
                pCard.Add(med);

                var nLbl = new Label($"[{c.Tag}] {c.Name}");
                nLbl.AddToClassList("pd-clan-banner-name");
                nLbl.style.fontSize = i == 0 ? 17 : 15;
                nLbl.style.color = accent;
                nLbl.style.marginRight = 0;
                nLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                pCard.Add(nLbl);

                var fPill = CreateFactionPill(c.FactionId, pt);
                fPill.style.marginTop = 5;
                fPill.style.marginRight = 0;
                pCard.Add(fPill);

                var ptsLbl = new Label($"{c.WarPoints:N0} pts  ·  {c.WarWins}V/{c.WarLosses}D  ·  ◆ {c.TerritoriesHeld} {(pt ? "setor" : "sec")}{(c.TerritoriesHeld == 1 ? "" : "es")}");
                ptsLbl.style.fontSize = 11.5f;
                ptsLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                ptsLbl.style.color = new Color(1f, 0.90f, 0.56f);
                ptsLbl.style.marginTop = 8;
                pCard.Add(ptsLbl);

                podiumRow.Add(pCard);
            }
            scroll.Add(podiumRow);

            // Tabela completa do Ranking
            var lbCard = CreateOrnateCard(pt ? "★ CLASSIFICAÇÃO GALÁCTICA COMPLETA" : "★ FULL GALACTIC LEADERBOARD", $"TOP {clans.Count}");
            for (int i = 0; i < clans.Count; i++)
            {
                var c = clans[i];
                var row = new VisualElement();
                row.AddToClassList("pd-sector-card");
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.marginBottom = 6;
                row.style.borderLeftColor = ParseHex(c.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                if (i == 0) row.style.backgroundColor = new Color(0.16f, 0.12f, 0.05f, 0.88f);

                var left = new VisualElement();
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                left.style.flexShrink = 1;

                var rankLbl = new Label($"#{i + 1}");
                rankLbl.style.fontSize = 15;
                rankLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                rankLbl.style.color = i == 0 ? new Color(1f, 0.84f, 0.36f) : new Color(0.72f, 0.86f, 0.98f);
                rankLbl.style.width = 36;
                left.Add(rankLbl);

                var miniCrest = new VisualElement();
                miniCrest.style.width = 28;
                miniCrest.style.height = 28;
                miniCrest.style.marginRight = 10;
                miniCrest.style.backgroundImage = new StyleBackground(LoadEmblemTexture(c.EmblemId));
                miniCrest.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                left.Add(miniCrest);

                var nameLbl = new Label($"[{c.Tag}] {c.Name}  ·  Nv. {c.Level}");
                nameLbl.style.fontSize = 13.5f;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = Color.white;
                nameLbl.style.marginRight = 10;
                left.Add(nameLbl);
                left.Add(CreateFactionPill(c.FactionId, pt));
                row.Add(left);

                var scoreLbl = new Label($"{c.WarPoints:N0} pts   ·   {c.WarWins}V/{c.WarLosses}D   ·   ◆ {c.TerritoriesHeld} {(pt ? "setor" : "sec")}{(c.TerritoriesHeld == 1 ? "" : "es")}");
                scoreLbl.style.fontSize = 12;
                scoreLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                scoreLbl.style.color = new Color(1f, 0.88f, 0.50f);
                scoreLbl.style.flexShrink = 0;
                row.Add(scoreLbl);

                lbCard.Add(row);
            }
            scroll.Add(lbCard);
        }

        // --- ABA 5: GESTÃO (CÂMARA DO CHANCELER 2 COLUNAS) ---
        private void BuildInClanManageBody(ClanDetailState state, bool pt)
        {
            var split = new VisualElement();
            split.AddToClassList("pd-clan-split");
            _body.Add(split);

            var leftCol = new VisualElement();
            leftCol.AddToClassList("pd-clan-col-left");
            var leftScroll = CreateCleanScroll();
            leftCol.Add(leftScroll);
            split.Add(leftCol);

            var rightCol = new VisualElement();
            rightCol.AddToClassList("pd-clan-col-right");
            var rightScroll = CreateCleanScroll();
            rightCol.Add(rightScroll);
            split.Add(rightCol);

            // Esquerda 1: Solicitações Pendentes
            if (OnlineChatAndClanRules.CanApproveRequests(state.MyRole))
            {
                var reqCard = CreateOrnateCard(pt ? "SOLICITAÇÕES DE ENTRADA" : "PENDING JOIN REQUESTS", state.PendingRequests.Count.ToString());
                if (state.PendingRequests.Count == 0)
                {
                    var none = new Label(pt ? "Nenhuma solicitação pendente na fila da Chancelaria." : "No pending join requests.");
                    none.style.fontSize = 12;
                    none.style.color = new Color(0.76f, 0.84f, 0.94f);
                    reqCard.Add(none);
                }
                else
                {
                    for (int i = 0; i < state.PendingRequests.Count; i++)
                    {
                        var rq = state.PendingRequests[i];
                        long rid = rq.RequestId;
                        var rRow = new VisualElement();
                        rRow.AddToClassList("pd-activity-row");
                        var lbl = new Label($"{rq.HeroName} (Nv. {rq.HeroLevel})  {(string.IsNullOrEmpty(rq.Note) ? "" : "— " + rq.Note)}");
                        lbl.style.color = Color.white;
                        lbl.style.fontSize = 12.5f;
                        lbl.style.flexShrink = 1;
                        rRow.Add(lbl);

                        var bRow = new VisualElement();
                        bRow.style.flexDirection = FlexDirection.Row;
                        bRow.style.flexShrink = 0;
                        var app = new Button(() => _service?.RespondJoinRequest(rid, true)) { text = pt ? "✓ APROVAR" : "✓ APPROVE" };
                        app.AddToClassList("pd-btn-primary"); app.AddToClassList("pd-btn-sm"); app.style.marginRight = 6;
                        var rej = new Button(() => _service?.RespondJoinRequest(rid, false)) { text = pt ? "✕ RECUSAR" : "✕ REJECT" };
                        rej.AddToClassList("pd-btn-danger"); rej.AddToClassList("pd-btn-sm");
                        bRow.Add(app); bRow.Add(rej);
                        rRow.Add(bRow);
                        reqCard.Add(rRow);
                    }
                }
                leftScroll.Add(reqCard);
            }

            // Esquerda 2: Editor Completo de Identidade, Avisos, Brasão e Cor
            if (OnlineChatAndClanRules.CanEditSettings(state.MyRole))
            {
                var setCard = CreateOrnateCard(pt ? "IDENTIDADE, AVISOS & HERÁLDICA" : "IDENTITY, EDICT & HERALDRY", pt ? "OFICIAL" : "OFFICER");

                var motdField = new TextField("MOTD") { value = _editMotd, maxLength = OnlineChatAndClanRules.MaxMotdLength };
                motdField.AddToClassList("pd-chat-input");
                motdField.style.marginBottom = 8;
                motdField.RegisterValueChangedCallback(evt => _editMotd = evt.newValue ?? "");
                setCard.Add(motdField);

                var descField = new TextField(pt ? "Descrição" : "Description") { value = _editDesc, maxLength = OnlineChatAndClanRules.MaxDescriptionLength };
                descField.AddToClassList("pd-chat-input");
                descField.style.marginBottom = 10;
                descField.RegisterValueChangedCallback(evt => _editDesc = evt.newValue ?? "");
                setCard.Add(descField);

                var recRow = new VisualElement();
                recRow.style.flexDirection = FlexDirection.Row;
                recRow.style.flexWrap = Wrap.Wrap;
                recRow.style.marginBottom = 10;
                foreach (ClanRecruitmentMode mode in Enum.GetValues(typeof(ClanRecruitmentMode)))
                {
                    ClanRecruitmentMode cap = mode;
                    recRow.Add(CreateChip(OnlineChatAndClanRules.GetRecruitmentLabel(mode, pt), _editMode == mode,
                        () => { _editMode = cap; RebuildView(); }));
                }
                setCard.Add(recRow);

                var embRow = new VisualElement();
                embRow.style.flexDirection = FlexDirection.Row;
                embRow.style.marginBottom = 10;
                for (int i = 0; i < OnlineChatAndClanRules.EmblemCatalog.Length; i++)
                {
                    var opt = OnlineChatAndClanRules.EmblemCatalog[i];
                    var btn = new Button(() => { _editEmblemId = opt.Id; RebuildView(); });
                    btn.AddToClassList("pd-clan-emblem-choice");
                    btn.style.width = 64; btn.style.height = 64;
                    if (_editEmblemId == opt.Id) btn.AddToClassList("pd-clan-emblem-choice--selected");
                    var img = new VisualElement();
                    img.style.width = 48; img.style.height = 48;
                    img.style.backgroundImage = new StyleBackground(LoadEmblemTexture(opt.Id));
                    img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    btn.Add(img);
                    embRow.Add(btn);
                }
                setCard.Add(embRow);

                var colRow = new VisualElement();
                colRow.style.flexDirection = FlexDirection.Row;
                colRow.style.marginBottom = 12;
                for (int i = 0; i < OnlineChatAndClanRules.BannerAccentPalette.Length; i++)
                {
                    string hex = OnlineChatAndClanRules.BannerAccentPalette[i];
                    var sw = new Button(() => { _editAccentHex = hex; RebuildView(); });
                    sw.AddToClassList("pd-clan-color-swatch");
                    if (string.Equals(_editAccentHex, hex, StringComparison.OrdinalIgnoreCase))
                        sw.AddToClassList("pd-clan-color-swatch--selected");
                    sw.style.backgroundColor = ParseHex(hex, GlobalCosmicChatTheme.HeroAccentCyan);
                    colRow.Add(sw);
                }
                setCard.Add(colRow);

                var saveBtn = new Button(() => _service?.UpdateClanSettings(_editDesc, _editMotd, _editMode, _editEmblemId, _editAccentHex))
                { text = pt ? "✓ SALVAR ALTERAÇÕES DO CLÃ" : "✓ SAVE CLAN SETTINGS" };
                saveBtn.AddToClassList("pd-btn-primary");
                setCard.Add(saveBtn);
                leftScroll.Add(setCard);
            }

            // Direita 1: Prévia Viva do Estandarte
            var liveCard = CreateOrnateCard(pt ? "★ ESTANDARTE OFICIAL" : "★ OFFICIAL BANNER", $"[{state.Clan.Tag}]", featuredGold: true);
            liveCard.style.alignItems = Align.Center;
            var liveMed = CreateMedallionCrest(_editEmblemId, 120f, 84f);
            liveMed.style.marginBottom = 8;
            liveCard.Add(liveMed);
            var liveName = new Label($"[{state.Clan.Tag}] {state.Clan.Name}");
            liveName.AddToClassList("pd-clan-banner-name");
            liveName.style.fontSize = 18;
            liveName.style.color = ParseHex(_editAccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
            liveName.style.marginRight = 0;
            liveCard.Add(liveName);
            var liveFac = CreateFactionPill(state.Clan.FactionId, pt);
            liveFac.style.marginTop = 6; liveFac.style.marginRight = 0;
            liveCard.Add(liveFac);
            rightScroll.Add(liveCard);

            // Direita 2: Alinhamento de Facção do Clã (Líder)
            if (FactionConflictRules.CanChangeClanFaction(state.MyRole))
            {
                var facCard = CreateOrnateCard(pt ? "ALINHAMENTO DE FACÇÃO" : "CLAN FACTION ALIGNMENT", "+25%");
                var facSub = new Label(pt
                    ? "Membros da mesma Facção do Clã recebem +25% de Influência e Mérito em todos os setores."
                    : "Members aligned with the Clan's Faction gain +25% Influence and Merit in every sector.");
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
                    Color fCol = ParseHex(f.AccentHex, GlobalCosmicChatTheme.HeroAccentCyan);
                    fRow.Add(CreateChip(current ? $"✓ [{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}" : $"[{f.ShortTag}] {(pt ? f.NamePt : f.NameEn)}",
                        current, () => _service?.SetClanFaction(capId), fCol));
                }
                facCard.Add(fRow);
                rightScroll.Add(facCard);
            }

            // Direita 3: Zona Crítica (Confirmação em 2 cliques + Cancelar)
            var dangerCard = CreateOrnateCard(pt ? "◆ ZONA CRÍTICA" : "◆ DANGER ZONE", pt ? "2 CLIQUES" : "2-STEP");
            var dangerRow = new VisualElement();
            dangerRow.style.flexDirection = FlexDirection.Row;
            dangerRow.style.flexWrap = Wrap.Wrap;
            dangerRow.style.alignItems = Align.Center;

            var leaveBtn = new Button(() =>
            {
                if (!_confirmLeaveArmed) { _confirmLeaveArmed = true; _confirmDisbandArmed = false; RebuildView(); return; }
                _confirmLeaveArmed = false;
                _service?.LeaveClan();
            })
            {
                text = _confirmLeaveArmed
                    ? (pt ? "✕ CONFIRMAR SAÍDA?" : "✕ CONFIRM LEAVE?")
                    : (pt ? "SAIR DO CLÃ" : "LEAVE CLAN")
            };
            leaveBtn.AddToClassList("pd-btn-danger");
            leaveBtn.style.marginRight = 8;
            dangerRow.Add(leaveBtn);

            if (OnlineChatAndClanRules.CanDisband(state.MyRole))
            {
                var disbandBtn = new Button(() =>
                {
                    if (!_confirmDisbandArmed) { _confirmDisbandArmed = true; _confirmLeaveArmed = false; RebuildView(); return; }
                    _confirmDisbandArmed = false;
                    _service?.DisbandClan();
                })
                {
                    text = _confirmDisbandArmed
                        ? (pt ? "✕ CONFIRMAR DISSOLUÇÃO?" : "✕ CONFIRM DISBAND?")
                        : (pt ? "DISSOLVER CLÃ" : "DISBAND CLAN")
                };
                disbandBtn.AddToClassList("pd-btn-danger");
                disbandBtn.style.marginRight = 8;
                dangerRow.Add(disbandBtn);
            }

            if (_confirmLeaveArmed || _confirmDisbandArmed)
            {
                var cancelBtn = new Button(() => { _confirmLeaveArmed = false; _confirmDisbandArmed = false; RebuildView(); })
                { text = pt ? "CANCELAR" : "CANCEL" };
                cancelBtn.AddToClassList("pd-clan-chip");
                cancelBtn.style.marginBottom = 0;
                dangerRow.Add(cancelBtn);
            }

            dangerCard.Add(dangerRow);
            rightScroll.Add(dangerCard);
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

        private void AddNavButton(string text, bool active, Action onClick, bool useStarIcon = false)
        {
            var btn = new Button(onClick) { text = text };
            btn.AddToClassList("pd-clan-nav-btn");
            if (active)
            {
                btn.AddToClassList("pd-clan-nav-btn--active");
                var activeTex = LoadTex(FrameTabActiveResource);
                if (activeTex != null) btn.style.backgroundImage = new StyleBackground(activeTex);
            }
            if (useStarIcon)
            {
                Color navCol = active ? new Color(1f, 244f / 255f, 204f / 255f) : new Color(206f / 255f, 220f / 255f, 238f / 255f, 0.88f);
                ApplyClanStarButtonIcon(btn, text, navCol, 12f, 1.1f, iconSize: 12f, gap: 5f);
            }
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
    }
}
