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

        private enum NoClanTab { Browse = 0, Create = 1, Invites = 2 }
        private enum InClanTab { Overview = 0, Members = 1, Manage = 2 }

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

        // Estado do formulário de criação / edição
        private string _searchQuery = "";
        private string _createName = "";
        private string _createTag = "";
        private string _createDesc = "";
        private string _createEmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        private string _createAccentHex = OnlineChatAndClanRules.BannerAccentPalette[0];
        private ClanRecruitmentMode _createRecruitMode = ClanRecruitmentMode.Open;
        private string _inviteUsername = "";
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
            _service.OnStatusToast += ShowToast;
        }

        private void UnhookServiceEvents()
        {
            if (_service == null) return;
            _service.OnClanStateUpdated -= HandleClanStateUpdated;
            _service.OnClanDirectoryUpdated -= HandleDirectoryUpdated;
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
            _service.SearchClans(_searchQuery);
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

        private void HandleClanStateUpdated(ClanDetailState _)
        {
            if (_isOpen) RebuildView();
        }

        private void HandleDirectoryUpdated(IReadOnlyList<ClanSummary> _)
        {
            if (_isOpen && (_service == null || !_service.CurrentClanState.InClan) && _noClanTab == NoClanTab.Browse)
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
            var titleLbl = new Label(IsPt ? "⚔ QUARTEL-GENERAL DE CLÃS" : "⚔ CLAN HEADQUARTERS");
            titleLbl.AddToClassList("pd-clan-topbar-title");
            _topbarSub = new Label("");
            _topbarSub.AddToClassList("pd-clan-topbar-sub");
            titleCol.Add(titleLbl);
            titleCol.Add(_topbarSub);
            topbar.Add(titleCol);

            var closeBtn = new Button(Close) { text = IsPt ? "✕ FECHAR [ESC]" : "✕ CLOSE [ESC]" };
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
            _topbarSub.text = $"{conn}   •   {(pt ? "Seus Soberanos" : "Your Sovereigns")}: {gold:N0}";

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
                    case InClanTab.Manage: BuildInClanManageBody(state, pt); break;
                }
            }
        }

        // =========================================================================
        // VISÃO SEM CLÃ (EXPLORAR · CRIAR · CONVITES)
        // =========================================================================
        private void BuildNoClanNav(ClanDetailState state, bool pt)
        {
            int invCount = state.MyPendingInvites != null ? state.MyPendingInvites.Count : 0;
            AddNavButton(pt ? "EXPLORAR CLÃS" : "BROWSE CLANS", _noClanTab == NoClanTab.Browse, () =>
            {
                _noClanTab = NoClanTab.Browse;
                _service?.SearchClans(_searchQuery);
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
        }

        private void BuildBrowseClansBody(bool pt)
        {
            var searchRow = new VisualElement();
            searchRow.style.flexDirection = FlexDirection.Row;
            searchRow.style.alignItems = Align.Center;
            searchRow.style.marginBottom = 12;

            var searchField = new TextField { value = _searchQuery };
            searchField.AddToClassList("pd-chat-input");
            searchField.style.maxWidth = 380;
            searchField.RegisterValueChangedCallback(evt => _searchQuery = evt.newValue ?? "");
            searchRow.Add(searchField);

            var searchBtn = new Button(() => _service?.SearchClans(_searchQuery)) { text = pt ? "BUSCAR" : "SEARCH" };
            searchBtn.AddToClassList("pd-btn-cyan");
            searchBtn.style.marginRight = 8;
            searchRow.Add(searchBtn);

            var refreshBtn = new Button(() => { _searchQuery = ""; _service?.SearchClans(""); }) { text = pt ? "ATUALIZAR" : "REFRESH" };
            refreshBtn.AddToClassList("pd-clan-nav-btn");
            searchRow.Add(refreshBtn);
            _body.Add(searchRow);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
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
                var head = new Label($"[{c.Tag}]  {c.Name}   •   NV. {c.Level}");
                head.style.fontSize = 15;
                head.style.unityFontStyleAndWeight = FontStyle.Bold;
                head.style.color = accent;
                info.Add(head);

                var meta = new Label($"{(pt ? "Membros" : "Members")}: {c.MemberCount}/{c.MaxMembers}  ({c.OnlineCount} online)   •   {OnlineChatAndClanRules.GetRecruitmentLabel(c.RecruitmentMode, pt)}");
                meta.style.fontSize = 11;
                meta.style.color = new Color(0.78f, 0.88f, 0.96f);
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
            var left = new ScrollView(ScrollViewMode.Vertical);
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
                _service?.CreateClan(_createName, _createTag, _createEmblemId, _createAccentHex, _createDesc, _createRecruitMode);
            })
            {
                text = pt ? "★ FUNDAR CLÃ" : "★ FOUND CLAN"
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
            var scroll = new ScrollView(ScrollViewMode.Vertical);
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
                card.Add(info);

                var btns = new VisualElement();
                btns.style.flexDirection = FlexDirection.Row;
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
            var nameLbl = new Label($"[{c.Tag}]  {c.Name}");
            nameLbl.style.fontSize = 22;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = accent;
            center.Add(nameLbl);

            var statsLbl = new Label(
                $"{(pt ? "NÍVEL" : "LEVEL")} {c.Level}   •   {(pt ? "MEMBROS" : "MEMBERS")}: {c.MemberCount}/{c.MaxMembers} ({c.OnlineCount} online)   •   {(pt ? "COFRE" : "TREASURY")}: {c.TreasurySovereigns:N0} {(pt ? "Soberanos" : "Sovereigns")}   •   {(pt ? "Sua Patente" : "Your Rank")}: {OnlineChatAndClanRules.GetRoleLabel(state.MyRole, pt)}");
            statsLbl.style.fontSize = 12;
            statsLbl.style.color = new Color(0.86f, 0.93f, 1f);
            statsLbl.style.marginTop = 2;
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

            var xpLbl = new Label($"XP DO CLÃ: {c.Xp:N0}   ({Mathf.RoundToInt(prog01 * 100f)}% → NV. {Math.Min(OnlineChatAndClanRules.MaxClanLevel, c.Level + 1)})");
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
                text = pt ? "💬 CHAT DO CLÃ" : "💬 CLAN CHAT"
            };
            chatBtn.AddToClassList("pd-btn-cyan");
            banner.Add(chatBtn);

            _body.Add(banner);
        }

        private void BuildInClanNav(ClanDetailState state, bool pt)
        {
            int reqCount = state.PendingRequests != null ? state.PendingRequests.Count : 0;
            AddNavButton(pt ? "VISÃO GERAL & COFRE" : "OVERVIEW & TREASURY", _inClanTab == InClanTab.Overview, () => { _inClanTab = InClanTab.Overview; RebuildView(); });
            AddNavButton(pt ? $"MEMBROS ({state.Members.Count}/{state.Clan.MaxMembers})" : $"MEMBERS ({state.Members.Count}/{state.Clan.MaxMembers})", _inClanTab == InClanTab.Members, () => { _inClanTab = InClanTab.Members; RebuildView(); });
            AddNavButton(pt ? $"GESTÃO & RECRUTAMENTO{(reqCount > 0 ? $" ({reqCount})" : "")}" : $"MANAGE & RECRUIT{(reqCount > 0 ? $" ({reqCount})" : "")}", _inClanTab == InClanTab.Manage, () => { _inClanTab = InClanTab.Manage; RebuildView(); });
        }

        private void BuildInClanOverviewBody(ClanDetailState state, bool pt, int gold)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            _body.Add(scroll);

            // MOTD & Descrição
            var motdCard = new VisualElement();
            motdCard.AddToClassList("pd-clan-card");
            var motdTitle = new Label(pt ? "✦ MENSAGEM DO DIA (MOTD)" : "✦ MESSAGE OF THE DAY (MOTD)");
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
            var donateTitle = new Label(pt ? "★ COFRE DO CLÃ & DOAÇÃO DE SOBERANOS (EVOLUI O NÍVEL DO CLÃ)" : "★ CLAN TREASURY & DONATIONS (LEVELS UP CLAN)");
            donateTitle.AddToClassList("pd-clan-card-title");
            donateCard.Add(donateTitle);

            var donateSub = new Label(pt
                ? $"Cada 1 Soberano doado concede +1 XP para o Clã e aumenta sua Contribuição. Seu saldo: {gold:N0} Soberanos."
                : $"Every 1 Sovereign donated grants +1 Clan XP and boosts your Contribution. Your balance: {gold:N0} Sovereigns.");
            donateSub.style.fontSize = 12;
            donateSub.style.color = new Color(0.86f, 0.92f, 0.98f);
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
            var perksTitle = new Label(pt ? "✦ BENEFÍCIOS PASSIVOS DO CLÃ" : "✦ PASSIVE CLAN PERKS");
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
                var t = new Label($"{(unlocked ? "✔" : "🔒")}  [NV. {p.RequiredLevel}]  {(pt ? p.TitlePt : p.TitleEn)}");
                t.style.fontSize = 13;
                t.style.unityFontStyleAndWeight = FontStyle.Bold;
                t.style.color = unlocked ? new Color(0.56f, 1f, 0.78f) : new Color(0.65f, 0.72f, 0.82f);
                var d = new Label(pt ? p.DescriptionPt : p.DescriptionEn);
                d.style.fontSize = 11;
                d.style.color = new Color(0.84f, 0.90f, 0.96f);
                leftCol.Add(t);
                leftCol.Add(d);
                row.Add(leftCol);

                var badge = new Label(p.BonusBadge);
                badge.style.fontSize = 12;
                badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                badge.style.color = unlocked ? new Color(1f, 0.86f, 0.44f) : new Color(0.56f, 0.62f, 0.72f);
                row.Add(badge);

                perksCard.Add(row);
            }
            scroll.Add(perksCard);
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

            var scroll = new ScrollView(ScrollViewMode.Vertical);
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
                string roleGlyph = m.Role == ClanRole.Leader ? "👑" : (m.Role == ClanRole.Officer ? "⚔" : (m.Role == ClanRole.Veteran ? "★" : "•"));
                string onlineTag = m.IsOnline ? "● ONLINE" : "○ OFFLINE";
                var head = new Label($"{roleGlyph}  {m.HeroName}  (Nv. {m.HeroLevel})   [{OnlineChatAndClanRules.GetRoleLabel(m.Role, pt)}]   {onlineTag}");
                head.style.fontSize = 13;
                head.style.unityFontStyleAndWeight = FontStyle.Bold;
                head.style.color = m.IsOnline ? new Color(0.92f, 0.98f, 1f) : new Color(0.62f, 0.68f, 0.78f);
                left.Add(head);

                var sub = new Label($"{(pt ? "Poder" : "Power")}: {m.PowerScore:N0}   •   {(pt ? "Contribuição" : "Contribution")}: {m.ContributionXp:N0} XP   •   {(pt ? "Doou" : "Donated")}: {m.DonatedSovereigns:N0} Sob.");
                sub.style.fontSize = 11;
                sub.style.color = new Color(0.74f, 0.84f, 0.94f);
                left.Add(sub);
                row.Add(left);

                if (!isSelf)
                {
                    var actions = new VisualElement();
                    actions.style.flexDirection = FlexDirection.Row;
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
                        var lead = new Button(() => _service?.SetMemberRole(targetId, ClanRole.Leader)) { text = "👑" };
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
            var scroll = new ScrollView(ScrollViewMode.Vertical);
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

                var saveBtn = new Button(() => _service?.UpdateClanSettings(editDesc, editMotd, editMode, state.Clan.EmblemId, state.Clan.AccentHex))
                { text = pt ? "SALVAR ALTERAÇÕES" : "SAVE CHANGES" };
                saveBtn.AddToClassList("pd-btn-cyan");
                setCard.Add(saveBtn);
                scroll.Add(setCard);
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
